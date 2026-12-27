using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.WorldChanges;

namespace Soulbound.StressTest.Changing;

/// <summary>
/// Draws the ground: one mesh of flat tiles, and every changed chunk in a single draw on top. A chunk's corners go into its
/// own layer of a texture that exists from the start, so a change never creates a mesh.
/// </summary>
public sealed partial class GroundField : Node3D
{
    /// <summary>A chunk that is drawn, or would be if it held any surface.</summary>
    public sealed class Chunk
    {
        public required ChunkMesh Mesh { get; init; }
        public required int[] Layers { get; init; }
    }

    // Tiles reach 300 m from the middle. Those within 64 m have extra corners along their edges, so changed chunks meet them exactly.
    private const int Tiles = 76, FirstTile = -38, FineTiles = 8;
    private const int LayerCount = 512, SquaresInBlock = 64, BlocksInLayer = GroundWorker.SquaresInLayer / SquaresInBlock;
    private const float ShadowReach = 8;

    private GpuTable _corners = null!, _origins = null!, _hidden = null!, _look = null!;
    private DrawList _list = null!;
    private DrawList.Group _group = null!;
    private readonly byte[] _hiddenTiles = new byte[Tiles * Tiles];
    private readonly Vector4[] _layerOrigins = new Vector4[LayerCount];
    private readonly Stack<int> _free = new(Enumerable.Range(0, LayerCount));
    private readonly Dictionary<ChunkKey, Chunk> _chunks = [];
    /// <summary>The look map as sent. Godot's shaders can't read signed bytes, so 100 is untouched.</summary>
    private readonly byte[] _lookSent = new byte[Ground.LookSize * Ground.LookSize];
    // Feet heights by column of 8 m, 256 m to each side. Null is flat.
    private const int Columns = 64;
    private readonly float[]?[] _heights = new float[Columns * Columns][];

    public IReadOnlyDictionary<ChunkKey, Chunk> Chunks => _chunks;

    public void Build(RenderingDevice rd, Texture2D detail)
    {
        _corners = new GpuTable(rd, RenderingDevice.DataFormat.R16G16B16A16Unorm, 64, 64, LayerCount);
        _origins = new GpuTable(rd, RenderingDevice.DataFormat.R32G32B32A32Sfloat, LayerCount, 1);
        _hidden = new GpuTable(rd, RenderingDevice.DataFormat.R8Unorm, Tiles, Tiles);
        _look = new GpuTable(rd, RenderingDevice.DataFormat.R8Unorm, Ground.LookSize, Ground.LookSize);
        _list = new DrawList(rd, LayerCount * BlocksInLayer);

        var tiles = Material("res://shaders/ground_tiles.gdshader", detail);
        tiles.SetShaderParameter("hidden_tex", _hidden.Texture);
        AddChild(new MeshInstance3D { Mesh = FlatTiles(), MaterialOverride = tiles, CustomAabb = new Aabb(new Vector3(-310, -1, -310), new Vector3(620, 2, 620)) });

        var chunks = Material("res://shaders/ground_chunks.gdshader", detail);
        chunks.SetShaderParameter("corner_tex", _corners.Texture);
        chunks.SetShaderParameter("origin_tex", _origins.Texture);
        chunks.SetShaderParameter("list_tex", _list.Texture);
        _group = _list.Add(this, Meshes.Blank(SquaresInBlock), chunks, LayerCount * BlocksInLayer, GeometryInstance3D.ShadowCastingSetting.On);
    }

    private ShaderMaterial Material(string shader, Texture2D detail)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>(shader) };
        m.SetShaderParameter("detail_tex", detail);
        m.SetShaderParameter("look_tex", _look.Texture);
        return m;
    }

    public override void _ExitTree()
    {
        foreach (var c in _chunks.Values) c.Mesh.Free();
        _corners.Dispose();
        _origins.Dispose();
        _hidden.Dispose();
        _look.Dispose();
        _list.Dispose();
    }

    private static ArrayMesh FlatTiles()
    {
        var corners = new List<Vector3>();
        var owners = new List<Vector2>();
        for (int tz = 0; tz < Tiles; tz++)
            for (int tx = 0; tx < Tiles; tx++)
            {
                int x = tx + FirstTile, z = tz + FirstTile;
                // The chunk meshes start a quarter metre before their chunk's corner.
                var at = new Vector3(x * 8 - 0.25f, 0, z * 8 - 0.25f);
                int steps = x is >= -FineTiles and < FineTiles && z is >= -FineTiles and < FineTiles ? 16 : 1;
                Vector3 Edge(int i)
                {
                    int side = i / steps % 4;
                    float t = i % steps * 8f / steps;
                    return at + side switch { 0 => new Vector3(t, 0, 0), 1 => new Vector3(8, 0, t), 2 => new Vector3(8 - t, 0, 8), _ => new Vector3(0, 0, 8 - t) };
                }
                if (steps == 1) corners.AddRange([Edge(0), Edge(1), Edge(2), Edge(0), Edge(2), Edge(3)]);
                else
                    for (int i = 0; i < steps * 4; i++) corners.AddRange([at + new Vector3(4, 0, 4), Edge(i), Edge(i + 1)]);
                while (owners.Count < corners.Count) owners.Add(new Vector2(tx, tz));
            }
        var a = new Godot.Collections.Array();
        a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = corners.ToArray();
        a[(int)Mesh.ArrayType.Normal] = Enumerable.Repeat(Vector3.Up, corners.Count).ToArray();
        a[(int)Mesh.ArrayType.TexUV2] = owners.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        return mesh;
    }

    /// <summary>Flat, untouched ground.</summary>
    public void Clear()
    {
        foreach (var c in _chunks.Values) Release(c);
        _chunks.Clear();
        Array.Clear(_heights);
        Array.Clear(_hiddenTiles);
        _hidden.Send<byte>(_hiddenTiles);
    }

    public void Apply(GroundPatch patch)
    {
        if (patch.Look != null)
        {
            for (int i = 0; i < _lookSent.Length; i++) _lookSent[i] = (byte)(patch.Look[i] + 100);
            _look.Send<byte>(_lookSent);
        }
        foreach (var (x, z, heights) in patch.Heights) _heights[(z + Columns / 2) * Columns + x + Columns / 2] = heights;
        if (patch.Chunks.Length == 0) return;
        foreach (var mesh in patch.Chunks) Swap(mesh);
        _origins.Send<Vector4>(_layerOrigins);
        _hidden.Send<byte>(_hiddenTiles);
    }

    private void Release(Chunk chunk)
    {
        foreach (int layer in chunk.Layers) _free.Push(layer);
        chunk.Mesh.Free();
    }

    private void Swap(ChunkMesh mesh)
    {
        var key = mesh.Key;
        if (_chunks.Remove(key, out var old)) Release(old);
        // Flat ground's surface belongs to the chunks that start at height 0.
        if (key.Y == 0) _hiddenTiles[(key.Z - FirstTile) * Tiles + key.X - FirstTile] = (byte)(mesh.Flat ? 0 : 255);
        if (mesh.Flat) return;
        var layers = new int[mesh.Corners.Length / GroundWorker.NumbersInLayer];
        for (int i = 0; i < layers.Length; i++)
        {
            layers[i] = _free.Pop();
            _corners.Send<ushort>(mesh.Corners.AsSpan(i * GroundWorker.NumbersInLayer, GroundWorker.NumbersInLayer), layers[i]);
            _layerOrigins[layers[i]] = new Vector4(key.X * 8 - 1, key.Y * 8 - 1, key.Z * 8 - 1, 0);
        }
        _chunks[key] = new Chunk { Mesh = mesh, Layers = layers };
    }

    /// <summary>The same as the shared library's, from what is shown now.</summary>
    public float StandHeight(float x, float z)
    {
        float gx = x * 2, gz = z * 2;
        int ix = (int)MathF.Floor(gx), iz = (int)MathF.Floor(gz);
        if (Column(ix, iz) == null && Column(ix + 1, iz) == null && Column(ix, iz + 1) == null && Column(ix + 1, iz + 1) == null) return 0;
        float fx = gx - ix, fz = gz - iz;
        return (Top(ix, iz) * (1 - fx) + Top(ix + 1, iz) * fx) * (1 - fz) + (Top(ix, iz + 1) * (1 - fx) + Top(ix + 1, iz + 1) * fx) * fz;
    }

    private float[]? Column(int x, int z)
    {
        int cx = (x >> 4) + Columns / 2, cz = (z >> 4) + Columns / 2;
        return cx is < 0 or >= Columns || cz is < 0 or >= Columns ? null : _heights[cz * Columns + cx];
    }

    private float Top(int x, int z) => Column(x, z)?[(z & 15) * 16 + (x & 15)] ?? 0;

    public void Advance(in View view)
    {
        _group.Empty();
        foreach (var (key, chunk) in _chunks)
        {
            if (chunk.Layers.Length == 0) continue;
            var low = new Vector3(key.X, key.Y, key.Z) * 8 - new Vector3(0.5f, 0.5f, 0.5f);
            if (view.Outside(low + new Vector3(4, 4, 4)) > ShadowReach + 7) continue;
            int blocks = (chunk.Mesh.Squares + SquaresInBlock - 1) / SquaresInBlock;
            for (int b = 0; b < blocks; b++) _group.Add(chunk.Layers[b / BlocksInLayer] * BlocksInLayer + b % BlocksInLayer);
            _group.Reach(low, low + new Vector3(8.5f, 8.5f, 8.5f));
        }
        _list.Send();
    }

    /// <summary>Tells the check what is drawn. The corners are read back and compared with the mesh they came from.</summary>
    public void Report(ShownWorld shown, List<string> problems)
    {
        foreach (var (key, chunk) in _chunks)
        {
            shown.Chunk(key, chunk.Mesh.Samples);
            for (int i = 0; i < chunk.Layers.Length; i++)
                if (!_corners.Read<ushort>(chunk.Layers[i]).AsSpan().SequenceEqual(chunk.Mesh.Corners.AsSpan(i * GroundWorker.NumbersInLayer, GroundWorker.NumbersInLayer)))
                    problems.Add($"Ground chunk {key} is drawn from the wrong corners.");
            if (key.Y == 0 && _hiddenTiles[(key.Z - FirstTile) * Tiles + key.X - FirstTile] == 0) problems.Add($"The flat tile under ground chunk {key} still shows.");
        }
        shown.Look(_look.Read<byte>().Select(b => (sbyte)(b - 100)).ToArray());
    }
}
