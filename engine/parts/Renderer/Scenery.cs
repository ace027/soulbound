using System.Numerics;
using System.Runtime.InteropServices;
using SDL;
using Soulbound.Engine.Contracts;
using Soulbound.WorldChanges;

namespace Soulbound.Engine.Renderer;

/// <summary>Draws the ground, grass, trees and rocks. Where players change the world, also the town and the dug ground.</summary>
internal sealed class Scenery
{
    private const int Views = 1 + StepFormats.Cascades;
    /// <summary>Grass squares whose middle is further away than this aren't drawn, as in the Godot test.</summary>
    private const float GrassReach = 90;

    /// <summary>Everything that shares one mesh and one color.</summary>
    private sealed record Kind(Shape Shape, Vector3 Color, Prop[] Props)
    {
        public int FirstProp, FirstIndex, FirstVertex;
        /// <summary>For each view, where its list of visible props starts, and how long it is.</summary>
        public readonly (int First, int Count)[] Visible = new (int, int)[Views];
    }

    private readonly Kind[] _kinds;
    private readonly Field _field = new();
    private readonly uint[] _visible;
    private readonly List<(float Distance, int Square)> _grass = [];

    private GpuBuffer _blades = null!, _bladeIndices = null!, _props = null!, _visibleProps = null!, _vertices = null!, _indices = null!;
    private GpuPipeline _ground = null!, _grassPipeline = null!, _prop = null!, _propShadow = null!;
    private TextureBinding _details;

    // Only in a changing world.
    private GpuPipeline _dugGrass = null!;
    private TownPieces? _pieces;
    private DugGround? _dug;
    /// <summary>This frame has a world, so its ground is drawn instead of the plain one.</summary>
    private bool _changing;

    public Scenery()
    {
        _kinds =
        [
            new(Shape.Trunk(0.2f, 0.35f, 5, 10), Colors.Linear(new Vector3(0.35f, 0.25f, 0.18f)), _field.Trunks),
            new(Shape.Ball(2.2f, 4, 20, 10), Colors.Linear(new Vector3(0.3f, 0.5f, 0.2f)), _field.Crowns),
            new(Shape.Ball(1, 1.3f, 12, 6), Colors.Linear(new Vector3(0.5f, 0.48f, 0.45f)), _field.Stones),
        ];
        _visible = new uint[Views * _kinds.Sum(k => k.Props.Length)];
    }

    public void Load(ILoadContext load)
    {
        var gpu = load.Gpu;
        _details = new TextureBinding(load.Details, gpu.Samplers.Surface);
        _blades = Filled<Vector4>(BufferUse.DrawRead, "grass blades", _field.Blades);
        // Every square uses the same corner numbers, shifted by the square's first corner.
        var corners = new ushort[Field.BladesPerSquare * 6];
        for (int i = 0; i < corners.Length; i++) corners[i] = (ushort)(i / 6 * 4 + (i % 6) switch { 0 => 0, 1 or 3 => 1, 2 or 5 => 2, _ => 3 });
        _bladeIndices = Filled<ushort>(BufferUse.Index, "grass indices", corners);

        var vertices = new List<PropVertex>();
        var indices = new List<ushort>();
        var props = new List<Prop>();
        foreach (var kind in _kinds)
        {
            (kind.FirstVertex, kind.FirstIndex, kind.FirstProp) = (vertices.Count, indices.Count, props.Count);
            vertices.AddRange(kind.Shape.Vertices);
            indices.AddRange(kind.Shape.Indices);
            props.AddRange(kind.Props);
        }
        _vertices = Filled<PropVertex>(BufferUse.Vertex, "prop vertices", CollectionsMarshal.AsSpan(vertices));
        _indices = Filled<ushort>(BufferUse.Index, "prop indices", CollectionsMarshal.AsSpan(indices));
        _props = Filled<Prop>(BufferUse.DrawRead, "props", CollectionsMarshal.AsSpan(props));
        _visibleProps = gpu.CreateBuffer("visible props", BufferUse.DrawRead, _visible.Length * sizeof(uint));

        var f3 = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT3;
        var layout = new VertexBufferDesc(Marshal.SizeOf<PropVertex>(), false, new(0, f3, 0), new(1, f3, 12));
        _ground = gpu.CreatePipeline(new PipelineDesc("ground", DrawStep.Solid, load.Shader("ground.vert")) { Fragment = load.Shader("ground.frag") });
        _grassPipeline = gpu.CreatePipeline(new PipelineDesc("grass", DrawStep.Solid, load.Shader("grass.vert"))
            { Fragment = load.Shader("grass.frag"), Cull = SDL_GPUCullMode.SDL_GPU_CULLMODE_NONE });
        _prop = gpu.CreatePipeline(new PipelineDesc("prop", DrawStep.Solid, load.Shader("prop.vert")) { Fragment = load.Shader("prop.frag"), VertexBuffers = [layout] });
        _propShadow = gpu.CreatePipeline(new PipelineDesc("prop shadow", DrawStep.Shadow, load.Shader("propshadow.vert")) { VertexBuffers = [layout] });

        if (load.Scene.MostPieces > 0)
        {
            _pieces = new TownPieces(load);
            _dug = new DugGround(load);
            _dugGrass = gpu.CreatePipeline(new PipelineDesc("grass on dug ground", DrawStep.Solid, load.Shader("grassdug.vert"))
                { Fragment = load.Shader("grass.frag"), Cull = SDL_GPUCullMode.SDL_GPU_CULLMODE_NONE });
        }

        GpuBuffer Filled<T>(BufferUse use, string name, ReadOnlySpan<T> data) where T : unmanaged
        {
            var b = gpu.CreateBuffer(name, use, data.Length * Marshal.SizeOf<T>());
            load.Uploads.Write(b, data);
            return b;
        }
    }

    /// <summary>Decides what each view sees. There are few enough things that the processor is quick at it.</summary>
    public void Update(IUpdateContext u)
    {
        _changing = u.Frame.World != null;
        if (u.Frame.World is { } world)
        {
            if (_pieces == null || _dug == null) throw new InvalidOperationException("A frame has a world, but SceneAssets.MostPieces said there would be none.");
            _pieces.Update(u, world);
            _dug.Update(u, world);
        }
        Span<Vector4> planes = stackalloc Vector4[6];
        ref readonly var c = ref u.Constants;
        int written = 0;
        for (int view = 0; view < Views; view++)
        {
            if (view == 0) Projection.Planes(c.ViewProjection, planes);
            else if (u.Frame.Settings.Shadows) Culling.SlicePlanes(c.ShadowViewProjection[view - 1], planes);
            else break;
            foreach (var kind in _kinds)
            {
                int first = written;
                for (int i = 0; i < kind.Props.Length; i++)
                    if (Culling.Sees(planes, kind.Props[i].Position, kind.Shape.Radius * kind.Props[i].Scale) && !(_changing && _dug!.InTown(kind.Props[i].Position))) _visible[written++] = (uint)(kind.FirstProp + i);
                kind.Visible[view] = (first, written - first);
            }
        }
        if (written > 0) u.Uploads.Write(_visibleProps, _visible.AsSpan(0, written));

        Projection.Planes(c.ViewProjection, planes);
        _grass.Clear();
        // Blades sway and stand a little over the edge of their square.
        const float tallest = Field.BladeHeight * 1.3f, over = 0.15f;
        var half = new Vector3(Field.SquareSize / 2 + over, tallest / 2, Field.SquareSize / 2 + over);
        for (int s = 0; s < Field.GrassSquares; s++)
        {
            var middle = new Vector3(_field.Corners[s].X + Field.SquareSize / 2, tallest / 2, _field.Corners[s].Y + Field.SquareSize / 2);
            float distance = Vector3.Distance(middle, c.CameraPosition);
            if (distance < GrassReach && Culling.Sees(planes, middle, half)) _grass.Add((distance, s));
        }
        // Near squares first, so they hide what is behind them before it costs anything.
        _grass.Sort();
    }

    public void Compute(IComputeContext c) { if (_changing) _pieces!.Compute(c); }

    public void DrawShadows(IDrawContext d)
    {
        DrawProps(d, _propShadow);
        if (!_changing) return;
        _pieces!.Draw(d);
        _dug!.DrawMeshes(d);
    }

    public void DrawSolid(IDrawContext d)
    {
        if (_changing) _pieces!.Draw(d);
        DrawProps(d, _prop);
        if (_changing) _dug!.DrawMeshes(d);

        d.SetPipeline(_changing ? _dugGrass : _grassPipeline);
        d.BindIndexBuffer(_bladeIndices, wide: false);
        if (_changing)
        {
            d.BindTextures(Stage.Vertex, 0, _dug!.Look);
            d.BindBuffers(Stage.Vertex, 0, _blades, _dug.Heights, _dug.Covered);
        }
        else d.BindBuffers(Stage.Vertex, 0, _blades);
        foreach (var (_, square) in _grass)
            d.DrawIndexed(Field.BladesPerSquare * 6, vertexOffset: square * Field.BladesPerSquare * 4);

        // The ground comes last, because most of it is hidden by now.
        if (_changing)
        {
            _dug!.DrawFlat(d);
            return;
        }
        d.SetPipeline(_ground);
        d.BindTextures(Stage.Fragment, 1, _details);
        d.Draw(6);
    }

    public void Show(ShownWorld shown, IReadback read)
    {
        if (!_changing) return;
        _pieces!.Show(shown, read);
        _dug!.Show(shown, read);
    }

    private void DrawProps(IDrawContext d, GpuPipeline pipeline)
    {
        bool ready = false;
        foreach (var kind in _kinds)
        {
            var (first, count) = kind.Visible[d.View];
            if (count == 0) continue;
            if (!ready)
            {
                d.SetPipeline(pipeline);
                d.BindVertexBuffers(0, _vertices);
                d.BindIndexBuffer(_indices, wide: false);
                d.BindBuffers(Stage.Vertex, 0, _props, _visibleProps);
                ready = true;
            }
            if (d.Step == DrawStep.Solid) d.SetConstants(Stage.Fragment, 2, new Vector4(kind.Color, 1));
            d.DrawIndexed(kind.Shape.Indices.Length, count, kind.FirstIndex, kind.FirstVertex, first);
        }
    }
}
