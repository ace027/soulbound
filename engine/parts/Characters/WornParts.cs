using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SDL;
using Soulbound.Engine.Contracts;
using Soulbound.WorldChanges;

namespace Soulbound.Engine.Characters;

/// <summary>
/// The horns, plates and wings that evolving adds. Each follows one bone, so it uses the places the animation has already worked
/// out. Every character has a few fixed slots, and the graphics card picks what is seen and how finely.
/// </summary>
internal sealed class WornParts
{
    private const int Views = 1 + StepFormats.Cascades, Levels = PartModels.Levels;
    /// <summary>Head, both shoulders and back.</summary>
    private const int Slots = 4;
    /// <summary>Each model is fixed to one bone, so left and right are two models.</summary>
    private static readonly Enum[] Parts = [HeadPart.Horns, HeadPart.Crown, ShoulderPart.Plates, ShoulderPart.Spikes, BackPart.FeatherWings, BackPart.LeatherWings];

    /// <summary>Matches Worn in worn.hlsli.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Worn { public uint Model, Character, Bone; private readonly uint _pad0; public Vector3 Color; private readonly float _pad1; }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Vertex(Vector3 Position, Vector3 Normal, float Shade);

    /// <summary>Matches the Cull block in worncull.comp.hlsl.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct CullConstants
    {
        public uint Count, Models, Views; public float NearEnd;
        public Vector3 Middle; public float Reach;
        public PlaneList Planes;
        [InlineArray(WornParts.Views * 6)] public struct PlaneList { private Vector4 _first; }
    }

    private readonly (string Bone, Enum Part, int Which)[] _models;
    private readonly int _characters;
    private readonly SceneAssets _scene;
    private readonly uint[] _firstBone;
    private readonly Worn[] _worn;
    private readonly SDL_GPUIndexedIndirectDrawCommand[] _commands;
    private readonly GpuBuffer _wornBuffer, _visible, _commandBuffer, _vertices, _indices;
    private readonly GpuComputePipeline _cull;
    private readonly GpuPipeline _solid, _shadow;
    private readonly Vector3 _middle;
    private readonly float _reach;
    private int _count;

    /// <param name="firstBone">Where each character's placed bones start.</param>
    public WornParts(ILoadContext load, IEnumerable<uint> firstBone)
    {
        var gpu = load.Gpu;
        _scene = load.Scene;
        _characters = _scene.Characters.Count;
        _firstBone = [.. firstBone];
        _models = [.. Parts.SelectMany(p => PartModels.Of(p, 0).Select((m, which) => (m.Bone, p, which)))];
        _worn = new Worn[_characters * Slots];
        _commands = new SDL_GPUIndexedIndirectDrawCommand[Views * Levels * _models.Length];

        var vertices = new List<Vertex>();
        var indices = new List<ushort>();
        _middle = new Vector3(0, 1.2f, 0);
        for (int level = 0; level < Levels; level++)
            for (int m = 0; m < _models.Length; m++)
            {
                var model = PartModels.Of(_models[m].Part, level)[_models[m].Which].Model;
                for (int view = 0; view < Views; view++)
                {
                    int draw = (view * Levels + level) * _models.Length + m;
                    // A character wears a model at most once, so this much room is always enough.
                    _commands[draw] = new SDL_GPUIndexedIndirectDrawCommand
                        { first_index = (uint)indices.Count, num_indices = (uint)model.Indices.Length, vertex_offset = vertices.Count, first_instance = (uint)(draw * _characters) };
                }
                foreach (int i in model.Indices) indices.Add(checked((ushort)i));
                // The shared library shades parts in greys, so one number is enough.
                foreach (var v in model.Vertices) vertices.Add(new Vertex(v.Position, v.Normal, Colors.Linear(v.Color).X));
                // Bones swing the parts about, so twice the resting distance is safe. A test checks it.
                _reach = MathF.Max(_reach, 2 * model.Vertices.Max(v => Vector3.Distance(v.Position, _middle)));
            }

        _vertices = Filled<Vertex>("part vertices", BufferUse.Vertex, CollectionsMarshal.AsSpan(vertices));
        _indices = Filled<ushort>("part indices", BufferUse.Index, CollectionsMarshal.AsSpan(indices));
        _wornBuffer = gpu.CreateBuffer("worn parts", BufferUse.ComputeRead | BufferUse.DrawRead, _worn.Length * Unsafe.SizeOf<Worn>());
        load.Uploads.Write<Worn>(_wornBuffer, _worn);
        _visible = gpu.CreateBuffer("visible parts", BufferUse.ComputeWrite | BufferUse.DrawRead, _commands.Length * _characters * sizeof(uint));
        _commandBuffer = gpu.CreateBuffer("part draws", BufferUse.ComputeWrite | BufferUse.Indirect, _commands.Length * Unsafe.SizeOf<SDL_GPUIndexedIndirectDrawCommand>());

        _cull = gpu.CreateComputePipeline(load.Shader("worncull.comp"));
        var layout = new VertexBufferDesc(Unsafe.SizeOf<Vertex>(), false, new(0, SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT3, 0),
            new(1, SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT3, 12), new(2, SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT, 24));
        _solid = gpu.CreatePipeline(new PipelineDesc("worn part", DrawStep.Solid, load.Shader("worn.vert")) { Fragment = load.Shader("worn.frag"), VertexBuffers = [layout] });
        _shadow = gpu.CreatePipeline(new PipelineDesc("worn part shadow", DrawStep.Shadow, load.Shader("wornshadow.vert")) { VertexBuffers = [layout] });

        GpuBuffer Filled<T>(string name, BufferUse use, ReadOnlySpan<T> data) where T : unmanaged
        {
            var b = gpu.CreateBuffer(name, use, data.Length * Unsafe.SizeOf<T>());
            load.Uploads.Write(b, data);
            return b;
        }
    }

    /// <summary>Dresses one character. Call it at most once a frame for each.</summary>
    public void Dress(IUpdateContext u, int character, in CharacterStats stats)
    {
        var slots = _worn.AsSpan(character * Slots, Slots);
        for (int s = 0; s < Slots; s++) if (slots[s].Model != 0) _count--;
        slots.Clear();
        if (stats.Color is { } color)
        {
            var info = _scene.Characters[character];
            var names = (info.Kind == CharacterKind.Player ? _scene.PlayerBody : _scene.SoldierBody).Skeleton.Names;
            int used = 0;
            for (int m = 0; m < _models.Length; m++)
            {
                var part = _models[m].Part;
                if (!part.Equals(stats.Head) && !part.Equals(stats.Shoulders) && !part.Equals(stats.Back)) continue;
                int bone = Array.IndexOf(names, _models[m].Bone);
                if (bone < 0) throw new InvalidOperationException($"A {info.Kind} has no bone called {_models[m].Bone}.");
                slots[used++] = new Worn { Model = (uint)m + 1, Character = (uint)character, Bone = (_firstBone[character] + (uint)bone) * 3, Color = Colors.Linear(color) };
                _count++;
            }
        }
        u.Uploads.Write<Worn>(_wornBuffer, slots, character * Slots, WriteMode.Keep);
    }

    /// <summary>What the card holds for one character: the parts and their color.</summary>
    public IEnumerable<(Enum Part, Vector3 Color)> Read(Array worn, int character) =>
        ((Worn[])worn).Skip(character * Slots).Take(Slots).Where(w => w.Model != 0).Select(w => (_models[w.Model - 1].Part, w.Color));

    public Array ReadAll(IReadback read) => read.Read<Worn>(_wornBuffer, _worn.Length);

    public void Update(IUpdateContext u) { if (_count > 0) u.Uploads.Write<SDL_GPUIndexedIndirectDrawCommand>(_commandBuffer, _commands); }

    public void Compute(IComputeContext c, ReadOnlySpan<Vector4> planes, GpuBuffer states, GpuBuffer bodies)
    {
        if (_count == 0) return;
        var constants = new CullConstants
        {
            Count = (uint)_worn.Length, Models = (uint)_models.Length, Views = c.Frame.Settings.Shadows ? Views : 1u, NearEnd = PieceModels.NearEnd, Middle = _middle, Reach = _reach,
        };
        planes.CopyTo(constants.Planes);
        using var pass = c.Begin("Worn part culling", new BufferWrite(_visible, WriteMode.Replace), new BufferWrite(_commandBuffer, WriteMode.Keep));
        pass.SetPipeline(_cull);
        pass.BindBuffers(0, _wornBuffer, states, bodies);
        pass.SetConstants(1, constants);
        pass.Dispatch((_worn.Length + 63) / 64);
    }

    public void Draw(IDrawContext d, GpuBuffer placed)
    {
        if (_count == 0 || d.Step is not (DrawStep.Shadow or DrawStep.Solid)) return;
        d.SetPipeline(d.Step == DrawStep.Shadow ? _shadow : _solid);
        d.BindVertexBuffers(0, _vertices);
        d.BindIndexBuffer(_indices, wide: false);
        d.BindBuffers(Stage.Vertex, 0, _wornBuffer, _visible, placed);
        int draws = Levels * _models.Length;
        d.DrawIndexedIndirect(_commandBuffer, d.View * draws * Unsafe.SizeOf<SDL_GPUIndexedIndirectDrawCommand>(), draws);
    }
}
