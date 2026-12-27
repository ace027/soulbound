using System.Numerics;
using System.Runtime.InteropServices;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.Effects;

/// <summary>
/// Battle Will auras. Each owner gives off a spark thirty times a second, and the spark stays where it was born.
/// So the only thing to remember is where every owner stood at the last 24 births, and that is kept on the graphics card.
/// </summary>
internal sealed class Auras
{
    // These match aura.vert.hlsl.
    public const int Count = 24;
    public const float Life = 0.8f, Every = Life / Count;

    [StructLayout(LayoutKind.Sequential)]
    private struct Now { public uint Owners; public int Newest; public uint NewestRow; public float NewestAge; }

    private readonly int[] _owners;
    private readonly Vector3[] _before;
    private readonly GpuBuffer _colors = null!, _births = null!;
    private readonly GpuPipeline _aura = null!;
    private Now _now;
    private float _timeBefore;
    private bool _started;

    public Auras(ILoadContext load)
    {
        var people = load.Scene.Characters;
        _owners = [.. Enumerable.Range(0, people.Count).Where(i => people[i].Aura != null)];
        _before = new Vector3[_owners.Length];
        if (_owners.Length == 0) return;
        _colors = load.Gpu.CreateBuffer("aura owners", BufferUse.DrawRead, _owners.Length * 16);
        _births = load.Gpu.CreateBuffer("aura births", BufferUse.DrawRead, _owners.Length * Count * 16);
        load.Uploads.Write<Vector4>(_colors, [.. _owners.Select(i => new Vector4(Spells.Srgb(Aspects.Color(people[i].Aura!.Value)), 0))]);
        _aura = load.Gpu.CreatePipeline(new PipelineDesc("aura", DrawStep.SeeThrough, load.Shader("aura.vert")) { Fragment = load.Shader("glow.frag"), Blend = Blend.Add });
    }

    /// <summary>The births since the last frame, first and last number included. At most the last <see cref="Count"/>.</summary>
    internal static (int First, int Last) BirthsBetween(float before, float now)
    {
        int last = (int)MathF.Floor(now / Every);
        return (Math.Max((int)MathF.Floor(before / Every), last - Count) + 1, last);
    }

    internal static int Row(int birth) => (birth % Count + Count) % Count;

    /// <summary>Runs even while people are hidden, so auras are right again as soon as they show.</summary>
    public void Update(IUpdateContext u)
    {
        if (_owners.Length == 0) return;
        float time = u.Frame.Time;
        var people = u.Frame.Characters.Span;
        // At the start there is no past, so everyone is taken to have stood still.
        bool fresh = !_started || u.Frame.Restarted || time < _timeBefore;
        if (fresh) _timeBefore = time - 2 * Life;
        var (first, last) = BirthsBetween(_timeBefore, time);
        for (int birth = first; birth <= last; birth++)
        {
            float t = fresh ? 1 : Math.Clamp((birth * Every - _timeBefore) / (time - _timeBefore), 0, 1);
            var row = u.Uploads.Write<Vector4>(_births, _owners.Length, Row(birth) * _owners.Length, WriteMode.Keep);
            for (int i = 0; i < row.Length; i++)
            {
                ref readonly var who = ref people[_owners[i]];
                // A spark keeps the size its aura had when it was born.
                row[i] = new Vector4(Vector3.Lerp(fresh ? who.Position : _before[i], who.Position, t), 1 + who.AuraGrowth);
            }
        }
        for (int i = 0; i < _owners.Length; i++) _before[i] = people[_owners[i]].Position;
        _timeBefore = time;
        _started = true;
        _now = new Now { Owners = (uint)_owners.Length, Newest = last, NewestRow = (uint)Row(last), NewestAge = MathF.Max(0, time - last * Every) };
    }

    public void Draw(IDrawContext d)
    {
        if (_owners.Length == 0 || !d.Frame.Settings.People) return;
        d.SetPipeline(_aura);
        d.BindBuffers(Stage.Vertex, 0, _colors, _births);
        d.SetConstants(Stage.Vertex, 2, _now);
        d.Draw(Count * 6, _owners.Length);
    }
}
