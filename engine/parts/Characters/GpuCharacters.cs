using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SDL;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.Characters;

/// <summary>
/// Everyone in the battle. The processor only sends each character's state and picks who gets a full body.
/// The graphics card blends the clips, places the bones, and chooses who is drawn in each view and how finely.
/// </summary>
[EnginePart(PartSlot.Characters)]
public sealed class GpuCharacters : IRenderFeature
{
    private const int Views = 1 + StepFormats.Cascades, Kinds = 2, BodyCount = 3;
    /// <summary>
    /// A lighter mesh is used once its surface is off by less than this many pixels. Godot's default is 1, but it measures
    /// more strictly: at 1 this drew a third of Godot's triangles. At a quarter the nearest shot draws about as many.
    /// </summary>
    private const float PixelError = 0.25f;

    /// <summary>Matches Person in crowd.hlsli.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct Person { public uint Kind, FirstBone, FirstLook, _pad; }

    /// <summary>Matches the Pose block in pose.comp.hlsl.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct PoseConstants
    {
        public uint Depth, _pad0, _pad1, _pad2;
        public RigList Rigs;
        [InlineArray(Kinds)] public struct RigList { private Rig _first; }
        [StructLayout(LayoutKind.Sequential)] public struct Rig { public uint FirstBone, Bones, _pad0, _pad1; public ClipList Clips; }
        [InlineArray(Contracts.Clips.Count)] public struct ClipList { private Vector4 _first; }
    }

    /// <summary>Matches the Cull block in cull.comp.hlsl.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct CullConstants
    {
        public uint Count, Batches, Views;
        /// <summary>How many pixels one metre covers, one metre away, divided by the pixels a surface may be off.</summary>
        public float Sharpness;
        public PlaneList Planes;
        public BodyList Bodies;
        [InlineArray(GpuCharacters.Views * 6)] public struct PlaneList { private Vector4 _first; }
        [InlineArray(BodyCount)] public struct BodyList { private Shape _first; }
        [StructLayout(LayoutKind.Sequential)]
        public struct Shape { public uint FirstBatch, Levels; public float Middle, Reach; public float RestReach; private readonly float _pad0, _pad1, _pad2; public ErrorList Errors; }
        [InlineArray(MeshDetail.MaxLevels)] public struct ErrorList { private float _first; }
    }

    /// <summary>Matches the List block in body.hlsli.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct ListConstants { public uint First, _pad0, _pad1, _pad2; }

    private GpuBuffer _vertices = null!, _indices = null!, _people = null!, _looks = null!, _bones = null!, _keys = null!;
    private GpuBuffer _states = null!, _bodies = null!, _placed = null!, _visible = null!, _commands = null!;
    private GpuPipeline _shadow = null!, _full = null!, _standIn = null!, _outline = null!;
    private GpuComputePipeline _pose = null!, _cull = null!;
    private TextureBinding _details;
    private Banners _banners = null!;
    private BodyChooser _chooser = null!;
    private Body[] _chosen = [];
    private SDL_GPUIndexedIndirectDrawCommand[] _empty = [];
    private Batch[] _batches = [];
    private PoseConstants _poseConstants;
    private CullConstants _cullConstants;
    private int _count, _players, _fullBodies;

    /// <summary>Three rows for each bone, for the tests.</summary>
    internal GpuBuffer PlacedBones => _placed;

    public void Load(ILoadContext load)
    {
        var gpu = load.Gpu;
        var scene = load.Scene;
        var library = new BodyLibrary(scene);
        _count = scene.Characters.Count;
        _players = scene.Characters.Count(c => c.Kind == CharacterKind.Player);
        _batches = [.. library.Batches];
        _chooser = new BodyChooser(scene.Characters.Select(c => c.Kind));
        _chosen = new Body[_count];
        FillConstants(library);

        var people = new Person[_count];
        var looks = new List<Vector4>();
        uint bones = 0;
        for (int i = 0; i < _count; i++)
        {
            var c = scene.Characters[i];
            int parts = (c.Kind == CharacterKind.Player ? scene.PlayerBody : scene.SoldierBody).Parts.Count;
            if (c.PartColors.Count < parts || c.PartDetails.Count < parts) throw new ArgumentException($"Character {i} needs a color and a detail for each of its {parts} parts.");
            people[i] = new Person { Kind = (uint)c.Kind, FirstBone = bones, FirstLook = (uint)looks.Count };
            bones += (uint)library.Rigs[(int)c.Kind].Bones;
            for (int p = 0; p < parts; p++) looks.Add(new Vector4(c.PartColors[p], c.PartDetails[p]));
        }

        _vertices = Filled("body vertices", BufferUse.Vertex, CollectionsMarshal.AsSpan(library.Vertices));
        _indices = Filled("body indices", BufferUse.Index, CollectionsMarshal.AsSpan(library.Indices));
        _bones = Filled("bones", BufferUse.ComputeRead, CollectionsMarshal.AsSpan(library.Bones));
        _keys = Filled("animation keys", BufferUse.ComputeRead, CollectionsMarshal.AsSpan(library.Keys));
        _people = Filled<Person>("people", BufferUse.ComputeRead, people);
        _looks = Filled("looks", BufferUse.DrawRead, CollectionsMarshal.AsSpan(looks));
        _states = gpu.CreateBuffer("character states", BufferUse.ComputeRead, _count * Unsafe.SizeOf<CharacterState>());
        _bodies = gpu.CreateBuffer("chosen bodies", BufferUse.ComputeRead, _count * sizeof(uint));
        _placed = gpu.CreateBuffer("placed bones", BufferUse.ComputeWrite | BufferUse.DrawRead, (int)bones * 3 * Unsafe.SizeOf<Vector4>());
        _visible = gpu.CreateBuffer("visible characters", BufferUse.ComputeWrite | BufferUse.DrawRead, Views * _batches.Length * _count * 2 * sizeof(uint));
        _commands = gpu.CreateBuffer("character draws", BufferUse.ComputeWrite | BufferUse.Indirect, Views * _batches.Length * Unsafe.SizeOf<SDL_GPUIndexedIndirectDrawCommand>());
        _empty = [.. Enumerable.Range(0, Views).SelectMany(_ => _batches).Select(b => new SDL_GPUIndexedIndirectDrawCommand { num_indices = (uint)b.Indices, first_index = (uint)b.FirstIndex })];

        _pose = gpu.CreateComputePipeline(load.Shader("pose.comp"));
        _cull = gpu.CreateComputePipeline(load.Shader("cull.comp"));
        var layout = new VertexBufferDesc(Unsafe.SizeOf<PackedVertex>(), false,
            new(0, SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT3, 0), new(1, SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_SHORT4_NORM, 12),
            new(2, SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_HALF2, 20), new(3, SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_UBYTE4, 24),
            new(4, SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_UBYTE4_NORM, 28));
        PipelineDesc Pipeline(string name, DrawStep step, string vertex) => new(name, step, load.Shader(vertex)) { VertexBuffers = [layout] };
        _shadow = gpu.CreatePipeline(Pipeline("body shadow", DrawStep.Shadow, "bodyshadow.vert"));
        _full = gpu.CreatePipeline(Pipeline("body", DrawStep.Solid, "body.vert") with { Fragment = load.Shader("body.frag") });
        _standIn = gpu.CreatePipeline(Pipeline("stand-in", DrawStep.Solid, "body.vert") with { Fragment = load.Shader("flat.frag") });
        _outline = gpu.CreatePipeline(Pipeline("body outline", DrawStep.Outline, "bodyoutline.vert") with
            { Fragment = load.Shader("bodyoutline.frag"), Cull = SDL_GPUCullMode.SDL_GPU_CULLMODE_FRONT });
        _details = new TextureBinding(load.Details, gpu.Samplers.Surface);
        _banners = new Banners(load);

        GpuBuffer Filled<T>(string name, BufferUse use, ReadOnlySpan<T> data) where T : unmanaged
        {
            var b = gpu.CreateBuffer(name, use, data.Length * Unsafe.SizeOf<T>());
            load.Uploads.Write(b, data);
            return b;
        }
    }

    private void FillConstants(BodyLibrary library)
    {
        _poseConstants.Depth = (uint)library.Rigs.Max(r => r.Depth);
        for (int k = 0; k < Kinds; k++)
        {
            ref var rig = ref _poseConstants.Rigs[k];
            (rig.FirstBone, rig.Bones) = ((uint)library.Rigs[k].FirstBone, (uint)library.Rigs[k].Bones);
            library.Rigs[k].Clips.CopyTo(rig.Clips);
        }
        (_cullConstants.Count, _cullConstants.Batches) = ((uint)_count, (uint)_batches.Length);
        for (int b = 0; b < BodyCount; b++)
        {
            var from = library.Bodies[b];
            ref var to = ref _cullConstants.Bodies[b];
            (to.FirstBatch, to.Levels, to.Middle, to.Reach, to.RestReach) = ((uint)from.FirstBatch, (uint)from.Levels, from.Middle, from.Reach, from.RestReach);
            for (int l = 0; l < from.Levels; l++) to.Errors[l] = _batches[from.FirstBatch + l].Error;
        }
    }

    public void Update(IUpdateContext u)
    {
        if (!u.Frame.Settings.People) return;
        var people = u.Frame.Characters.Span;
        _fullBodies = _chooser.Choose(people, u.Frame.Camera.Position, u.Frame.Settings, u.Frame.Restarted, _chosen);
        u.Uploads.Write(_states, people);
        u.Uploads.Write<Body>(_bodies, _chosen);
        u.Uploads.Write<SDL_GPUIndexedIndirectDrawCommand>(_commands, _empty);
        _banners.Update(u);
        u.Count(Counter.FullBodies, _fullBodies);
        u.Count(Counter.StandIns, _count - _fullBodies);
    }

    public void Compute(IComputeContext c)
    {
        if (!c.Frame.Settings.People) return;
        using (var pass = c.Begin("Character animation", new BufferWrite(_placed, WriteMode.Replace)))
        {
            pass.SetPipeline(_pose);
            pass.BindBuffers(0, _states, _people, _bones, _keys);
            pass.SetConstants(1, _poseConstants);
            pass.Dispatch(_count);
        }

        _cullConstants.Views = c.Frame.Settings.Shadows ? Views : 1u;
        _cullConstants.Sharpness = c.Constants.Picture.Y / 2 / MathF.Tan(c.Frame.Camera.FieldOfView * MathF.PI / 360) / PixelError;
        Span<Vector4> planes = _cullConstants.Planes;
        Projection.Planes(c.Constants.ViewProjection, planes);
        for (int i = 0; i < StepFormats.Cascades; i++)
        {
            Projection.Planes(c.Constants.ShadowViewProjection[i], planes[((i + 1) * 6)..]);
            // Things nearer to the sun than the slice still cast shadows into it, so that side stays open.
            planes[(i + 1) * 6 + 5] = new Vector4(0, 0, 0, 1);
        }
        using (var pass = c.Begin("Character culling", new BufferWrite(_visible, WriteMode.Replace), new BufferWrite(_commands, WriteMode.Keep)))
        {
            pass.SetPipeline(_cull);
            pass.BindBuffers(0, _states, _people, _bodies);
            pass.SetConstants(1, _cullConstants);
            pass.Dispatch((_count + 63) / 64);
        }
    }

    public void Draw(IDrawContext d)
    {
        if (!d.Frame.Settings.People || d.Step > DrawStep.Outline) return;
        GpuPipeline? now = null;
        for (int b = 0; b < _batches.Length; b++)
        {
            var body = _batches[b].Body;
            if (HowMany(body) == 0) continue;
            // Stand-ins have no outline, as in the Godot test.
            if (d.Step == DrawStep.Outline && body == Body.StandIn) continue;
            var pipeline = d.Step switch { DrawStep.Shadow => _shadow, DrawStep.Outline => _outline, _ => body == Body.StandIn ? _standIn : _full };
            if (pipeline != now)
            {
                now = pipeline;
                d.SetPipeline(pipeline);
                d.BindVertexBuffers(0, _vertices);
                d.BindIndexBuffer(_indices);
                if (d.Step == DrawStep.Solid) d.BindBuffers(Stage.Vertex, 0, _visible, _placed, _looks);
                else d.BindBuffers(Stage.Vertex, 0, _visible, _placed);
                if (pipeline == _full) d.BindTextures(Stage.Fragment, 1, _details);
            }
            int draw = d.View * _batches.Length + b;
            d.SetConstants(Stage.Vertex, 2, new ListConstants { First = (uint)(draw * _count) });
            d.DrawIndexedIndirect(_commands, draw * Unsafe.SizeOf<SDL_GPUIndexedIndirectDrawCommand>());
        }
        _banners.Draw(d);
    }

    private int HowMany(Body body) => body switch { Body.Player => _players, Body.Soldier => _fullBodies - _players, _ => _count - _fullBodies };

    public void Dispose() { }
}
