using System.Numerics;
using System.Runtime.InteropServices;
using SDL;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.StandIns;

/// <summary>
/// Everyone as box figures. The graphics card decides who is visible in each view and poses them from baked clips,
/// so this also shows how compute, indirect draws and the shadow slices fit together.
/// </summary>
[EnginePart(PartSlot.Characters)]
public sealed class StandInCharacters : IRenderFeature
{
    private const int Views = 1 + StepFormats.Cascades;

    [StructLayout(LayoutKind.Sequential)]
    private struct Look { public Vector4 Skin, Clothes; }

    /// <summary>Matches the Cull block in cull.comp.hlsl.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct CullConstants { public uint Count, Indices, _pad0, _pad1; public PlaneList Planes; }

    [System.Runtime.CompilerServices.InlineArray(Views * 6)]
    private struct PlaneList { private Vector4 _first; }

    /// <summary>Matches the Body block in body.hlsli.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct BodyConstants { public uint Count, Bones, _pad0, _pad1; public ClipList Clips; }

    [System.Runtime.CompilerServices.InlineArray(Clips.Count)]
    private struct ClipList { private Vector4 _first; }

    private GpuBuffer _vertices = null!, _indices = null!, _states = null!, _looks = null!, _poses = null!, _visible = null!, _commands = null!;
    private GpuPipeline _shadow = null!, _solid = null!, _outline = null!;
    private GpuComputePipeline _cull = null!;
    private BodyConstants _body;
    private int _indexCount, _count;

    public void Load(ILoadContext load)
    {
        var gpu = load.Gpu;
        var body = load.Scene.SoldierBody;
        _count = load.Scene.Characters.Count;

        // Both parts go into one mesh. The part number picks the color.
        var vertices = new List<BodyVertex>();
        var indices = new List<uint>();
        for (int p = 0; p < body.Parts.Count; p++)
        {
            uint first = (uint)vertices.Count;
            foreach (var v in body.Parts[p].Vertices) vertices.Add(v with { Uv = new Vector2(p, 0) });
            indices.AddRange(body.Parts[p].Indices.Select(i => i + first));
        }
        _indexCount = indices.Count;
        _vertices = Filled(BufferUse.Vertex, "figure vertices", CollectionsMarshal.AsSpan(vertices));
        _indices = Filled(BufferUse.Index, "figure indices", CollectionsMarshal.AsSpan(indices));
        _looks = Filled(BufferUse.DrawRead, "looks", load.Scene.Characters.Select(c => new Look { Skin = new(c.PartColors[0], 1), Clothes = new(c.PartColors[1], 1) }).ToArray());
        _poses = Filled(BufferUse.DrawRead, "poses", Bake(body));
        _states = gpu.CreateBuffer("character states", BufferUse.DrawRead | BufferUse.ComputeRead, _count * Marshal.SizeOf<CharacterState>());
        _visible = gpu.CreateBuffer("visible characters", BufferUse.DrawRead | BufferUse.ComputeWrite, _count * Views * sizeof(uint));
        _commands = gpu.CreateBuffer("character draws", BufferUse.Indirect | BufferUse.ComputeWrite, Views * Marshal.SizeOf<SDL_GPUIndexedIndirectDrawCommand>());

        var f3 = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT3;
        var layout = new VertexBufferDesc(Marshal.SizeOf<BodyVertex>(), false, new(0, f3, 0), new(1, f3, 12),
            new(2, SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT2, 24), new(3, SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_UINT, 32));
        var color = load.Shader("figure.frag");
        _shadow = gpu.CreatePipeline(new PipelineDesc("figure shadow", DrawStep.Shadow, load.Shader("figure.vert")) { VertexBuffers = [layout] });
        _solid = gpu.CreatePipeline(new PipelineDesc("figure", DrawStep.Solid, load.Shader("figure.vert")) { Fragment = color, VertexBuffers = [layout] });
        _outline = gpu.CreatePipeline(new PipelineDesc("figure outline", DrawStep.Outline, load.Shader("figureoutline.vert"))
            { Fragment = load.Shader("figureoutline.frag"), VertexBuffers = [layout], Cull = SDL_GPUCullMode.SDL_GPU_CULLMODE_FRONT });
        _cull = gpu.CreateComputePipeline(load.Shader("cull.comp"));

        GpuBuffer Filled<T>(BufferUse use, string name, ReadOnlySpan<T> data) where T : unmanaged
        {
            var b = gpu.CreateBuffer(name, use, data.Length * Marshal.SizeOf<T>());
            load.Uploads.Write(b, data);
            return b;
        }
    }

    /// <summary>Every bone's matrix at every frame of every clip, as three rows of four numbers.</summary>
    private Vector4[] Bake(BodyAsset body)
    {
        var s = body.Skeleton;
        var rows = new List<Vector4>();
        var world = new Matrix4x4[s.Count];
        _body = new BodyConstants { Count = (uint)_count, Bones = (uint)s.Count };
        foreach (var clip in body.Clips)
        {
            _body.Clips[(int)clip.Clip] = new Vector4(rows.Count / 3 / s.Count, clip.Frames, clip.Fps, clip.Length);
            for (int f = 0; f < clip.Frames; f++)
                for (int b = 0; b < s.Count; b++)
                {
                    int parent = s.Parents[b];
                    var offset = parent < 0 ? s.Joints[b] + clip.RootOffsets[f] : s.Joints[b] - s.Joints[parent];
                    world[b] = Matrix4x4.CreateFromQuaternion(clip.Rotations[f * s.Count + b]) * Matrix4x4.CreateTranslation(offset);
                    if (parent >= 0) world[b] *= world[parent];
                    var m = Matrix4x4.CreateTranslation(-s.Joints[b]) * world[b];
                    rows.Add(new(m.M11, m.M21, m.M31, m.M41));
                    rows.Add(new(m.M12, m.M22, m.M32, m.M42));
                    rows.Add(new(m.M13, m.M23, m.M33, m.M43));
                }
        }
        return [.. rows];
    }

    public void Update(IUpdateContext u)
    {
        if (!u.Frame.Settings.People) return;
        u.Uploads.Write(_states, u.Frame.Characters.Span);
        u.Count(Counter.FullBodies, _count);
    }

    public void Compute(IComputeContext c)
    {
        if (!c.Frame.Settings.People) return;
        var cull = new CullConstants { Count = (uint)_count, Indices = (uint)_indexCount };
        Span<Vector4> planes = cull.Planes;
        Projection.Planes(c.Constants.ViewProjection, planes);
        for (int i = 0; i < StepFormats.Cascades; i++)
        {
            Projection.Planes(c.Constants.ShadowViewProjection[i], planes[((i + 1) * 6)..]);
            // Things nearer to the sun than the slice still cast shadows into it, so that side stays open.
            planes[(i + 1) * 6 + 5] = new Vector4(0, 0, 0, 1);
        }

        using var pass = c.Begin("Character culling", new BufferWrite(_visible, WriteMode.Replace), new BufferWrite(_commands, WriteMode.Replace));
        pass.SetPipeline(_cull);
        pass.BindBuffers(0, _states);
        pass.SetConstants(1, cull);
        pass.Dispatch(Views);
    }

    public void Draw(IDrawContext d)
    {
        if (!d.Frame.Settings.People) return;
        var pipeline = d.Step switch { DrawStep.Shadow => _shadow, DrawStep.Solid => _solid, DrawStep.Outline => _outline, _ => null };
        if (pipeline == null) return;
        d.SetPipeline(pipeline);
        d.BindVertexBuffers(0, _vertices);
        d.BindIndexBuffer(_indices);
        d.BindBuffers(Stage.Vertex, 0, _states, _visible, _poses, _looks);
        d.SetConstants(Stage.Vertex, 2, _body);
        d.DrawIndexedIndirect(_commands, d.View * Marshal.SizeOf<SDL_GPUIndexedIndirectDrawCommand>());
    }

    public void Dispose() { }
}
