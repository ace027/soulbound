using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SDL;
using Soulbound.Engine.Contracts;
using Soulbound.WorldChanges;

namespace Soulbound.Engine.Renderer;

/// <summary>
/// The ground that players change: meshes where it was dug, flat tiles everywhere else, and the maps that tell where it is
/// withered or regrown and where grass still stands.
/// </summary>
internal sealed class DugGround
{
    private const int Views = 1 + StepFormats.Cascades, Columns = GroundHeights.Columns, Side = GroundHeights.Side, Size = WorldView.Size;
    private const int MostVertices = 1 << 19, MostIndices = 3 << 20, MostChunks = 1024;
    /// <summary>The flat plane reaches this far, as without a changing world.</summary>
    private const float Reach = 300;
    /// <summary>A mesh covers its chunk moved by half a sample towards the low side.</summary>
    private const float Shift = -GroundHeights.Spacing / 2;

    /// <summary>A chunk on the graphics card.</summary>
    private sealed record Placed(GroundChunk Chunk, int FirstVertex, int FirstIndex, Vector3 Middle, Vector3 Half);

    private readonly Dictionary<ChunkKey, Placed> _placed = [];
    private readonly Dictionary<ChunkKey, GroundChunk> _newest = [];
    private readonly Dictionary<int, GroundHeights> _newHeights = [];
    private readonly Space _vertexSpace = new("ground vertices", MostVertices, 64), _indexSpace = new("ground indices", MostIndices, 256);
    private readonly SDL_GPUIndexedIndirectDrawCommand[] _commands = new SDL_GPUIndexedIndirectDrawCommand[Views * MostChunks];
    private readonly (int First, int Count)[] _draws = new (int, int)[Views];
    private readonly List<Vector4> _tiles = [];
    private readonly GpuBuffer _vertices, _indices, _commandBuffer, _tileBuffer, _heights, _covered;
    private readonly GpuTexture _look;
    private readonly GpuPipeline _mesh, _meshShadow, _flat;
    private readonly TextureBinding _details, _lookBinding;
    private sbyte[] _lookNow = new sbyte[Size * Size];
    private Town? _town;
    private bool _started;

    /// <summary>For the grass: how high the ground is, which squares have a building, and how withered they are.</summary>
    public GpuBuffer Heights => _heights;
    public GpuBuffer Covered => _covered;
    public TextureBinding Look => _lookBinding;

    public DugGround(ILoadContext load)
    {
        var gpu = load.Gpu;
        _vertices = gpu.CreateBuffer("ground vertices", BufferUse.Vertex, MostVertices * Unsafe.SizeOf<GroundVertex>());
        _indices = gpu.CreateBuffer("ground indices", BufferUse.Index, MostIndices * sizeof(ushort));
        _commandBuffer = gpu.CreateBuffer("ground draws", BufferUse.Indirect, _commands.Length * Unsafe.SizeOf<SDL_GPUIndexedIndirectDrawCommand>());
        _tileBuffer = gpu.CreateBuffer("ground tiles", BufferUse.DrawRead, (Columns * Columns + 4) * Unsafe.SizeOf<Vector4>());
        _heights = gpu.CreateBuffer("ground heights", BufferUse.DrawRead, Columns * Columns * Side * Side * sizeof(float));
        _covered = gpu.CreateBuffer("covered squares", BufferUse.DrawRead, Size * Size / 8);
        _look = gpu.CreateTexture(new TextureDesc("ground look", Size, Size, SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_R8_SNORM, TextureUse.Sample));
        _lookBinding = new TextureBinding(_look, gpu.Samplers.Smooth);
        _details = new TextureBinding(load.Details, gpu.Samplers.Surface);

        var f3 = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT3;
        var layout = new VertexBufferDesc(Unsafe.SizeOf<GroundVertex>(), false, new(0, f3, 0), new(1, f3, 12));
        var paint = load.Shader("dugground.frag");
        _mesh = gpu.CreatePipeline(new PipelineDesc("dug ground", DrawStep.Solid, load.Shader("dugground.vert")) { Fragment = paint, VertexBuffers = [layout] });
        _meshShadow = gpu.CreatePipeline(new PipelineDesc("dug ground shadow", DrawStep.Shadow, load.Shader("duggroundshadow.vert")) { VertexBuffers = [layout] });
        _flat = gpu.CreatePipeline(new PipelineDesc("flat ground", DrawStep.Solid, load.Shader("groundtile.vert")) { Fragment = paint });
    }

    public void Update(IUpdateContext u, WorldView world)
    {
        // Everything is sent once in a frame, because the card may do two copies to one place in any order.
        bool fresh = world.Started || !_started, tiles = fresh;
        sbyte[]? look = null;
        if (fresh)
        {
            _started = true;
            foreach (var p in _placed.Values) Release(p);
            _placed.Clear();
            look = new sbyte[Size * Size];
            Cover(u, world.Town);
        }

        // Two changes to one chunk may arrive in one frame. Only the last one is sent.
        _newest.Clear();
        foreach (var news in world.News)
        {
            foreach (var chunk in news.Chunks) _newest[chunk.Key] = chunk;
            look = news.Look ?? look;
        }
        foreach (var chunk in _newest.Values) tiles |= Place(u, chunk);
        SendHeights(u, world, fresh);
        if (look != null)
        {
            _lookNow = look;
            u.Uploads.WriteTexture(_look, MemoryMarshal.AsBytes(look.AsSpan()));
        }
        if (tiles) LayTiles(u);
        Choose(u);
    }

    /// <returns>True if the flat tile there has to go.</returns>
    private bool Place(IUpdateContext u, GroundChunk chunk)
    {
        bool known = _placed.Remove(chunk.Key, out var old);
        if (known) Release(old!);
        int vertices = chunk.Vertices.Length, indices = chunk.Indices.Length;
        if (indices == 0) _placed[chunk.Key] = new Placed(chunk, 0, 0, default, default);
        else
        {
            if (_placed.Count == MostChunks) throw new InvalidOperationException($"The ground changed in more than {MostChunks} chunks.");
            int firstVertex = _vertexSpace.Take(vertices), firstIndex = _indexSpace.Take(indices);
            u.Uploads.Write<GroundVertex>(_vertices, chunk.Vertices, firstVertex, WriteMode.Keep);
            u.Uploads.Write<ushort>(_indices, chunk.Indices, firstIndex, WriteMode.Keep);
            Vector3 low = new(float.MaxValue), high = new(float.MinValue);
            foreach (var v in chunk.Vertices) (low, high) = (Vector3.Min(low, v.Position), Vector3.Max(high, v.Position));
            _placed[chunk.Key] = new Placed(chunk, firstVertex, firstIndex, (low + high) / 2, (high - low) / 2);
        }
        return !known && chunk.Key.Y == 0;
    }

    private void Release(Placed p)
    {
        if (p.Chunk.Indices.Length == 0) return;
        _vertexSpace.Give(p.FirstVertex, p.Chunk.Vertices.Length);
        _indexSpace.Give(p.FirstIndex, p.Chunk.Indices.Length);
    }

    private void SendHeights(IUpdateContext u, WorldView world, bool all)
    {
        _newHeights.Clear();
        foreach (var news in world.News)
            foreach (var column in news.Heights) _newHeights[GroundHeights.Place(column.X, column.Z)] = column;
        if (all)
        {
            var flat = new float[Columns * Columns * Side * Side];
            foreach (var (place, column) in _newHeights) column.Metres.CopyTo(flat, place * Side * Side);
            u.Uploads.Write<float>(_heights, flat);
        }
        else foreach (var (place, column) in _newHeights) u.Uploads.Write<float>(_heights, column.Metres, place * Side * Side, WriteMode.Keep);
    }

    /// <summary>Marks the squares where buildings stood from the start. No grass grows there, also not between the ruins.</summary>
    private void Cover(IUpdateContext u, Town? town)
    {
        _town = town;
        var bits = u.Uploads.Write<uint>(_covered, Size * Size / 32);
        var marks = new uint[Size * Size / 32];
        if (town != null)
            foreach (var s in town.Structures)
                for (int z = Square(s.MinZ, WorldView.MinZ); z < Square(s.MaxZ, WorldView.MinZ); z++)
                    for (int x = Square(s.MinX, WorldView.MinX); x < Square(s.MaxX, WorldView.MinX); x++)
                        marks[(z * Size + x) / 32] |= 1u << (x % 32);
        marks.CopyTo(bits);
        // Buildings stand on whole metres. If that ever changes, a map of squares isn't exact any more.
        static int Square(int centimetres, int corner) => centimetres % 100 == 0 && centimetres / 100 - corner is >= 0 and <= Size and var square
            ? square : throw new ArgumentException($"A building ends at {centimetres} cm, which isn't a whole metre on the map.");
    }

    /// <summary>Trees and rocks don't stand in the town.</summary>
    public bool InTown(Vector3 at) => _town?.Bounds is { } b && at.X * 100 >= b.MinX && at.X * 100 <= b.MaxX && at.Z * 100 >= b.MinZ && at.Z * 100 <= b.MaxZ;

    /// <summary>Covers everything that has no mesh with flat rectangles, one for each run of tiles, and four around the outside.</summary>
    private void LayTiles(IUpdateContext u)
    {
        _tiles.Clear();
        Vector2 low = GroundHeights.Corner(0) + new Vector2(Shift), high = low + new Vector2(Size);
        _tiles.Add(new Vector4(-Reach, -Reach, Reach, low.Y));
        _tiles.Add(new Vector4(-Reach, high.Y, Reach, Reach));
        _tiles.Add(new Vector4(-Reach, low.Y, low.X, high.Y));
        _tiles.Add(new Vector4(high.X, low.Y, Reach, high.Y));
        const float tile = Side * GroundHeights.Spacing;
        int firstX = WorldView.MinX * Columns / Size, firstZ = WorldView.MinZ * Columns / Size;
        for (int z = 0; z < Columns; z++)
            for (int x = 0; x < Columns; x++)
            {
                int from = x;
                while (x < Columns && !_placed.ContainsKey(new ChunkKey(x + firstX, 0, z + firstZ))) x++;
                if (x > from) _tiles.Add(new Vector4(low.X + from * tile, low.Y + z * tile, low.X + x * tile, low.Y + (z + 1) * tile));
            }
        u.Uploads.Write<Vector4>(_tileBuffer, CollectionsMarshal.AsSpan(_tiles));
    }

    /// <summary>Decides which meshes each view sees.</summary>
    private void Choose(IUpdateContext u)
    {
        Span<Vector4> planes = stackalloc Vector4[6];
        ref readonly var c = ref u.Constants;
        int written = 0;
        for (int view = 0; view < Views; view++)
        {
            int first = written;
            if (view == 0) Projection.Planes(c.ViewProjection, planes);
            else Culling.SlicePlanes(c.ShadowViewProjection[view - 1], planes);
            if (view == 0 || u.Frame.Settings.Shadows)
                foreach (var p in _placed.Values)
                    if (p.Chunk.Indices.Length > 0 && Culling.Sees(planes, p.Middle, p.Half))
                        _commands[written++] = new SDL_GPUIndexedIndirectDrawCommand { num_indices = (uint)p.Chunk.Indices.Length, num_instances = 1, first_index = (uint)p.FirstIndex, vertex_offset = p.FirstVertex };
            _draws[view] = (first, written - first);
        }
        if (written > 0) u.Uploads.Write<SDL_GPUIndexedIndirectDrawCommand>(_commandBuffer, _commands.AsSpan(0, written));
    }

    public void DrawMeshes(IDrawContext d)
    {
        var (first, count) = _draws[d.View];
        if (count == 0) return;
        d.SetPipeline(d.Step == DrawStep.Shadow ? _meshShadow : _mesh);
        d.BindVertexBuffers(0, _vertices);
        d.BindIndexBuffer(_indices, wide: false);
        if (d.Step == DrawStep.Solid) d.BindTextures(Stage.Fragment, 1, _details, _lookBinding);
        d.DrawIndexedIndirect(_commandBuffer, first * Unsafe.SizeOf<SDL_GPUIndexedIndirectDrawCommand>(), count);
    }

    public void DrawFlat(IDrawContext d)
    {
        d.SetPipeline(_flat);
        d.BindBuffers(Stage.Vertex, 0, _tileBuffer);
        d.BindTextures(Stage.Fragment, 1, _details, _lookBinding);
        d.Draw(6, _tiles.Count);
    }

    /// <summary>Reads every mesh back and reports a chunk only with the samples that give exactly that mesh.</summary>
    public void Show(ShownWorld shown, IReadback read)
    {
        var mesher = new GroundMesher();
        foreach (var (key, p) in _placed)
        {
            mesher.Build(key, p.Chunk.Samples);
            var vertices = read.Read<GroundVertex>(_vertices, p.Chunk.Vertices.Length, p.FirstVertex);
            var indices = read.Read<ushort>(_indices, p.Chunk.Indices.Length, p.FirstIndex);
            bool same = mesher.Vertices.SequenceEqual(vertices) && mesher.Indices.SequenceEqual(indices.Select(i => (int)i));
            shown.Chunk(key, same ? p.Chunk.Samples : new sbyte[GroundMesher.CopySize]);
        }
        shown.Look(_lookNow);
    }
}
