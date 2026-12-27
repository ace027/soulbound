using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SDL;
using Soulbound.Engine.Contracts;
using Soulbound.WorldChanges;

namespace Soulbound.Engine.Renderer;

/// <summary>
/// Every building piece, whole or as rubble. The graphics card holds one short record for each piece, and picks for itself which
/// ones each view sees and how finely. So a piece that changes costs 16 bytes, and nothing else has to be rebuilt.
/// </summary>
internal sealed class TownPieces
{
    private const int Views = 1 + StepFormats.Cascades, Levels = PieceModels.Levels;
    private static readonly int Models = Enum.GetValues<PieceKind>().Length * 2;

    /// <summary>Matches Piece in pieces.hlsli. The piece's id is its place in the buffer.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Record
    {
        private const uint Nothing = uint.MaxValue;
        public Vector3 Position;
        /// <summary>The model's number, plus 256 for each quarter turn.</summary>
        public uint ModelAndTurn;

        public static Record Of(in Piece p) => p.State == PieceState.Empty
            ? new Record { ModelAndTurn = Nothing }
            : new Record { Position = p.Position, ModelAndTurn = (uint)ModelOf(p.Kind, p.State) | (uint)p.Turn << 8 };

        public readonly bool Empty => ModelAndTurn == Nothing;
        public readonly int Model => (int)(ModelAndTurn & 255);

        /// <summary>The same matrix that pieces.hlsli makes.</summary>
        public readonly Matrix4x4 Transform
        {
            get
            {
                var (sin, cos) = (ModelAndTurn >> 8) switch { 0 => (0f, 1f), 1 => (1f, 0f), 2 => (0f, -1f), _ => (-1f, 0f) };
                return new Matrix4x4(cos, 0, -sin, 0, 0, 1, 0, 0, sin, 0, cos, 0, Position.X, Position.Y, Position.Z, 1);
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Vertex { public Vector3 Position; public short NormalX, NormalY, NormalZ, _pad; public Half U, V; public Half Red, Green, Blue, _pad1; }

    /// <summary>Matches Model in piececull.comp.hlsl.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct ModelInfo { public Vector3 Middle; public float Radius; public uint FirstPlace; private readonly uint _pad0, _pad1, _pad2; }

    /// <summary>Matches the Cull block in piececull.comp.hlsl.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct CullConstants
    {
        public uint Count, Models, Views; private readonly uint _pad;
        public Vector4 LevelEnds;
        public PlaneList Planes;
        [InlineArray(TownPieces.Views * 6)] public struct PlaneList { private Vector4 _first; }
    }

    private readonly int _capacity;
    private readonly Record[] _records;
    private readonly HashSet<int> _dirty = [];
    private readonly List<int> _order = [];
    private readonly int[] _count = new int[Models];
    private readonly ModelInfo[] _models = new ModelInfo[Models];
    private readonly SDL_GPUIndexedIndirectDrawCommand[] _commands = new SDL_GPUIndexedIndirectDrawCommand[Views * Levels * Models];
    private readonly GpuBuffer _recordBuffer, _modelBuffer, _visible, _commandBuffer, _vertices, _indices;
    private readonly GpuComputePipeline _cull;
    private readonly GpuPipeline _solid, _shadow;
    private readonly TextureBinding _details;
    private bool _any, _recount;

    private static int ModelOf(PieceKind kind, PieceState state) => (int)kind * 2 + (state == PieceState.Rubble ? 1 : 0);

    public TownPieces(ILoadContext load)
    {
        var gpu = load.Gpu;
        _capacity = load.Scene.MostPieces;
        _records = new Record[_capacity];
        Array.Fill(_records, Record.Of(default));

        var vertices = new List<Vertex>();
        var indices = new List<ushort>();
        for (int level = 0; level < Levels; level++)
            for (int m = 0; m < Models; m++)
            {
                var model = PieceModels.Of((PieceKind)(m / 2), m % 2 == 0 ? PieceState.Whole : PieceState.Rubble, level);
                for (int view = 0; view < Views; view++)
                    _commands[Command(view, level, m)] = new SDL_GPUIndexedIndirectDrawCommand { first_index = (uint)indices.Count, num_indices = (uint)model.Indices.Length, vertex_offset = vertices.Count };
                foreach (int i in model.Indices) indices.Add(checked((ushort)i));
                foreach (var v in model.Vertices) vertices.Add(Pack(v));
                // One ball holds all three levels, so a piece never disappears when its level changes.
                var points = Enumerable.Range(0, Levels).SelectMany(l => PieceModels.Of((PieceKind)(m / 2), m % 2 == 0 ? PieceState.Whole : PieceState.Rubble, l).Vertices).Select(v => v.Position).ToList();
                Vector3 low = points.Aggregate(Vector3.Min), high = points.Aggregate(Vector3.Max), middle = (low + high) / 2;
                (_models[m].Middle, _models[m].Radius) = (middle, points.Max(p => Vector3.Distance(p, middle)));
            }

        _vertices = gpu.CreateBuffer("piece vertices", BufferUse.Vertex, vertices.Count * Unsafe.SizeOf<Vertex>());
        _indices = gpu.CreateBuffer("piece indices", BufferUse.Index, indices.Count * sizeof(ushort));
        load.Uploads.Write<Vertex>(_vertices, CollectionsMarshal.AsSpan(vertices));
        load.Uploads.Write<ushort>(_indices, CollectionsMarshal.AsSpan(indices));
        _recordBuffer = gpu.CreateBuffer("pieces", BufferUse.ComputeRead | BufferUse.DrawRead, _capacity * Unsafe.SizeOf<Record>());
        _modelBuffer = gpu.CreateBuffer("piece models", BufferUse.ComputeRead, Models * Unsafe.SizeOf<ModelInfo>());
        _visible = gpu.CreateBuffer("visible pieces", BufferUse.ComputeWrite | BufferUse.DrawRead, Views * Levels * _capacity * sizeof(uint));
        _commandBuffer = gpu.CreateBuffer("piece draws", BufferUse.ComputeWrite | BufferUse.Indirect, _commands.Length * Unsafe.SizeOf<SDL_GPUIndexedIndirectDrawCommand>());
        load.Uploads.Write<Record>(_recordBuffer, _records);

        _cull = gpu.CreateComputePipeline(load.Shader("piececull.comp"));
        var layout = new VertexBufferDesc(Unsafe.SizeOf<Vertex>(), false,
            new(0, SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT3, 0), new(1, SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_SHORT4_NORM, 12),
            new(2, SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_HALF2, 20), new(3, SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_HALF4, 24));
        _solid = gpu.CreatePipeline(new PipelineDesc("piece", DrawStep.Solid, load.Shader("piece.vert")) { Fragment = load.Shader("piece.frag"), VertexBuffers = [layout] });
        _shadow = gpu.CreatePipeline(new PipelineDesc("piece shadow", DrawStep.Shadow, load.Shader("pieceshadow.vert")) { VertexBuffers = [layout] });
        _details = new TextureBinding(load.Details, gpu.Samplers.Surface);
    }

    /// <summary>Near levels come first, so close walls hide what is behind them.</summary>
    private static int Command(int view, int level, int model) => (view * Levels + level) * Models + model;

    private static Vertex Pack(in ModelVertex v)
    {
        static short Short(float f) => (short)MathF.Round(Math.Clamp(f, -1, 1) * short.MaxValue);
        var color = Colors.Linear(v.Color);
        return new Vertex
        {
            Position = v.Position, NormalX = Short(v.Normal.X), NormalY = Short(v.Normal.Y), NormalZ = Short(v.Normal.Z), U = (Half)v.Uv.X, V = (Half)v.Uv.Y,
            Red = (Half)color.X, Green = (Half)color.Y, Blue = (Half)color.Z,
        };
    }

    public void Update(IUpdateContext u, WorldView world)
    {
        if (world.Started)
        {
            for (int id = 0; id < _capacity; id++) if (!_records[id].Empty) Set(id, default);
        }
        foreach (var news in world.News)
            foreach (var c in news.Pieces) Set(c.Id, c.Now);
        if (_dirty.Count > 0) Send(u);
        if (_recount)
        {
            // Every model gets room for all its pieces in each level's list, so no list can overflow.
            uint place = 0;
            for (int m = 0; m < Models; m++)
            {
                _models[m].FirstPlace = place;
                for (int view = 0; view < Views; view++)
                    for (int level = 0; level < Levels; level++) _commands[Command(view, level, m)].first_instance = (uint)((view * Levels + level) * _capacity) + place;
                place += (uint)_count[m];
            }
            u.Uploads.Write<ModelInfo>(_modelBuffer, _models);
            _any = place > 0;
            _recount = false;
        }
        if (_any) u.Uploads.Write<SDL_GPUIndexedIndirectDrawCommand>(_commandBuffer, _commands);
    }

    private void Set(int id, in Piece now)
    {
        ref var record = ref _records[id];
        var next = Record.Of(now);
        int was = record.Empty ? -1 : record.Model, becomes = next.Empty ? -1 : next.Model;
        if (was != becomes)
        {
            if (was >= 0) _count[was]--;
            if (becomes >= 0) _count[becomes]++;
            _recount = true;
        }
        record = next;
        _dirty.Add(id);
    }

    /// <summary>Sends the changed records, with neighbours in one piece.</summary>
    private void Send(IUpdateContext u)
    {
        _order.Clear();
        _order.AddRange(_dirty);
        _order.Sort();
        _dirty.Clear();
        for (int i = 0; i < _order.Count;)
        {
            int end = i + 1;
            while (end < _order.Count && _order[end] == _order[end - 1] + 1) end++;
            u.Uploads.Write<Record>(_recordBuffer, _records.AsSpan(_order[i], end - i), _order[i], WriteMode.Keep);
            i = end;
        }
    }

    public void Compute(IComputeContext c)
    {
        if (!_any) return;
        var constants = new CullConstants
        {
            Count = (uint)_capacity, Models = (uint)Models, Views = c.Frame.Settings.Shadows ? Views : 1u, LevelEnds = new Vector4(PieceModels.NearEnd, PieceModels.MiddleEnd, 0, 0),
        };
        Span<Vector4> planes = constants.Planes;
        Projection.Planes(c.Constants.ViewProjection, planes);
        for (int i = 0; i < StepFormats.Cascades; i++) Culling.SlicePlanes(c.Constants.ShadowViewProjection[i], planes[((i + 1) * 6)..]);
        using var pass = c.Begin("Piece culling", new BufferWrite(_visible, WriteMode.Replace), new BufferWrite(_commandBuffer, WriteMode.Keep));
        pass.SetPipeline(_cull);
        pass.BindBuffers(0, _recordBuffer, _modelBuffer);
        pass.SetConstants(1, constants);
        pass.Dispatch((_capacity + 63) / 64);
    }

    /// <summary>One call draws every model at every level, for the camera or for a shadow slice.</summary>
    public void Draw(IDrawContext d)
    {
        if (!_any) return;
        d.SetPipeline(d.Step == DrawStep.Shadow ? _shadow : _solid);
        d.BindVertexBuffers(0, _vertices);
        d.BindIndexBuffer(_indices, wide: false);
        d.BindBuffers(Stage.Vertex, 0, _recordBuffer, _visible);
        if (d.Step == DrawStep.Solid) d.BindTextures(Stage.Fragment, 1, _details);
        d.DrawIndexedIndirect(_commandBuffer, Command(d.View, 0, 0) * Unsafe.SizeOf<SDL_GPUIndexedIndirectDrawCommand>(), Levels * Models);
    }

    public void Show(ShownWorld shown, IReadback read)
    {
        var records = read.Read<Record>(_recordBuffer, _capacity);
        for (int id = 0; id < records.Length; id++)
            if (!records[id].Empty) shown.Piece(id, (PieceKind)(records[id].Model / 2), records[id].Model % 2 == 1, records[id].Transform);
    }
}
