using System.Numerics;
using System.Runtime.InteropServices;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.StandIns;

/// <summary>Bolts and bursts as glowing dots, ground warnings as rings, and a bar on the HUD that fills with the frame's length.</summary>
[EnginePart(PartSlot.Effects)]
public sealed class StandInEffects : IRenderFeature
{
    private const int Most = 1024;

    /// <summary>Matches Sprite in sprite.vert.hlsl.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Sprite
    {
        public Vector3 Position; public float Size;
        public Vector3 Color; public float Alpha;
        /// <summary>1 lies on the ground as a warning ring, filled up to Progress. 0 faces the camera.</summary>
        public float Ring, Progress; private readonly float _pad0, _pad1;
    }

    private GpuBuffer _sprites = null!;
    private GpuPipeline _sprite = null!, _bar = null!;
    private int _count;

    public void Load(ILoadContext load)
    {
        _sprites = load.Gpu.CreateBuffer("sprites", BufferUse.DrawRead, Most * Marshal.SizeOf<Sprite>());
        _sprite = load.Gpu.CreatePipeline(new PipelineDesc("sprite", DrawStep.SeeThrough, load.Shader("sprite.vert"))
            { Fragment = load.Shader("sprite.frag"), Blend = Blend.Premultiplied, Cull = SDL.SDL_GPUCullMode.SDL_GPU_CULLMODE_NONE });
        _bar = load.Gpu.CreatePipeline(new PipelineDesc("bar", DrawStep.Overlay, load.Shader("bar.vert")) { Fragment = load.Shader("bar.frag"), Blend = Blend.Alpha });
    }

    public void Update(IUpdateContext u)
    {
        _count = 0;
        if (!u.Frame.Settings.Spells) return;
        float time = u.Frame.Time;
        var spells = u.Frame.Spells.Span;
        u.Count(Counter.Spells, spells.Length);
        // Upload memory is slow to read, so each sprite is built first and copied in once.
        var to = u.Uploads.Write<Sprite>(_sprites, Math.Min(Most, spells.Length * 9));
        foreach (var s in spells)
        {
            var color = Aspects.Color(s.Aspect);
            if (time < s.LandsAt)
            {
                Add(to, new Sprite { Position = s.BoltAt(time), Size = 0.45f, Color = color * 3 });
                if (s.Area) Add(to, new Sprite { Position = s.To + new Vector3(0, 0.12f, 0), Size = SpellEvent.WarningRadius, Color = color * 1.5f, Alpha = 1, Ring = 1, Progress = s.Progress(time) });
                continue;
            }
            float age = time - s.LandsAt, fade = 1 - age / SpellEvent.BurstTime;
            for (int i = 0; i < 8; i++)
            {
                float a = i * MathF.Tau / 8 + s.Id;
                var way = new Vector3(MathF.Cos(a) * 3, 4 + i % 3, MathF.Sin(a) * 3);
                Add(to, new Sprite { Position = s.To + way * age + new Vector3(0, 0.4f - 4.5f * age * age, 0), Size = 0.3f, Color = color * 2 * fade });
            }
        }
        // The space was a guess, so blank out what was not used.
        for (int i = _count; i < to.Length; i++) to[i] = default;
    }

    private void Add(Span<Sprite> to, in Sprite s) { if (_count < to.Length) to[_count++] = s; }

    public void Compute(IComputeContext c) { }

    public void Draw(IDrawContext d)
    {
        if (d.Step == DrawStep.SeeThrough && _count > 0)
        {
            d.SetPipeline(_sprite);
            d.BindBuffers(Stage.Vertex, 0, _sprites);
            d.Draw(6, _count);
        }
        if (d.Step != DrawStep.Overlay) return;
        d.SetPipeline(_bar);
        d.SetConstants(Stage.Vertex, 2, new Vector4(24, 24, 240 * Math.Clamp(d.Frame.Delta * 60, 0, 2), 10));
        d.Draw(6);
    }

    public void Dispose() { }
}
