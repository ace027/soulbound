using System.Numerics;
using System.Runtime.InteropServices;
using SDL;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.Effects;

/// <summary>
/// Bolts, trails, ground warnings and bursts. The graphics card works out every spark from the spell's age,
/// so nothing is remembered between frames and the same clock always gives the same picture.
/// </summary>
internal sealed class Spells
{
    // These match the shaders that use them.
    public const int TrailCount = 32, BurstCount = 64, BoltVertices = 16 * 9 * 6;

    /// <summary>Matches Spell in spells.hlsli.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct Spell
    {
        public Vector3 From; public float Age;
        public Vector3 To; public float Flight;
        /// <summary>As seen on screen.</summary>
        public Vector3 Color; public uint Seed;
    }

    private readonly GpuPipeline _bolt, _warning, _trail, _burst;
    private readonly Vector3[] _colors = [.. Enumerable.Range(0, Aspects.Count).Select(a => Srgb(Aspects.Color((Aspect)a)))];
    private GpuBuffer _buffer;
    private int _capacity = 256;
    /// <summary>The buffer holds flying area spells, then other flying ones, then those that have landed.</summary>
    private int _areas, _flying, _landed;

    public Spells(ILoadContext load)
    {
        _buffer = Buffer(load.Gpu);
        var glow = load.Shader("glow.frag");
        _bolt = load.Gpu.CreatePipeline(new PipelineDesc("bolt", DrawStep.Solid, load.Shader("bolt.vert")) { Fragment = load.Shader("bolt.frag") });
        _warning = load.Gpu.CreatePipeline(new PipelineDesc("ground warning", DrawStep.SeeThrough, load.Shader("warning.vert"))
            { Fragment = load.Shader("warning.frag"), Blend = Blend.Alpha, Cull = SDL_GPUCullMode.SDL_GPU_CULLMODE_NONE });
        _trail = load.Gpu.CreatePipeline(new PipelineDesc("trail", DrawStep.SeeThrough, load.Shader("trail.vert")) { Fragment = glow, Blend = Blend.Add });
        _burst = load.Gpu.CreatePipeline(new PipelineDesc("burst", DrawStep.SeeThrough, load.Shader("burst.vert")) { Fragment = glow, Blend = Blend.Add });
    }

    private GpuBuffer Buffer(IGpu gpu) => gpu.CreateBuffer("spells", BufferUse.DrawRead, _capacity * Marshal.SizeOf<Spell>());

    /// <summary>The reverse of <see cref="Colors.Linear"/>.</summary>
    internal static Vector3 Srgb(Vector3 c)
    {
        return new(One(c.X), One(c.Y), One(c.Z));
        static float One(float v) => v <= 0.0031308f ? v * 12.92f : 1.055f * MathF.Pow(v, 1 / 2.4f) - 0.055f;
    }

    public void Update(IUpdateContext u)
    {
        _areas = _flying = _landed = 0;
        if (!u.Frame.Settings.Spells) return;
        var spells = u.Frame.Spells.Span;
        u.Count(Counter.Spells, spells.Length);
        if (spells.Length > _capacity)
        {
            u.Gpu.Release(_buffer);
            _capacity = (int)BitOperations.RoundUpToPowerOf2((uint)spells.Length);
            _buffer = Buffer(u.Gpu);
        }

        float time = u.Frame.Time;
        foreach (ref readonly var s in spells)
            if (time >= s.LandsAt) _landed++;
            else if (s.Area) _areas++;
            else _flying++;
        var to = u.Uploads.Write<Spell>(_buffer, spells.Length);
        int area = 0, fly = _areas, land = _areas + _flying;
        foreach (ref readonly var s in spells)
        {
            int at = time >= s.LandsAt ? land++ : s.Area ? area++ : fly++;
            to[at] = new Spell { From = s.From, Age = time - s.LaunchedAt, To = s.To, Flight = s.Flight, Color = _colors[(int)s.Aspect], Seed = (uint)s.Id };
        }
    }

    public void DrawBolts(IDrawContext d) => Draw(d, _bolt, BoltVertices, 0, _areas + _flying);
    public void DrawWarnings(IDrawContext d) => Draw(d, _warning, 6, 0, _areas);

    public void DrawSparks(IDrawContext d)
    {
        Draw(d, _trail, TrailCount * 6, 0, _areas + _flying);
        Draw(d, _burst, BurstCount * 6, _areas + _flying, _landed);
    }

    private void Draw(IDrawContext d, GpuPipeline pipeline, int vertices, int first, int count)
    {
        if (count == 0) return;
        d.SetPipeline(pipeline);
        d.BindBuffers(Stage.Vertex, 0, _buffer);
        d.SetConstants(Stage.Vertex, 2, new Vector4(BitConverter.Int32BitsToSingle(first), 0, 0, 0));
        d.Draw(vertices, count);
    }
}
