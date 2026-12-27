using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.TestBench;

/// <summary>Every frame of one camera shot in one run.</summary>
/// <param name="room">Frames to make room for, so lists don't grow while the clock runs. Eight seconds at 500 frames a second unless given.</param>
internal sealed class Sample(string mode, string shot, int run, int room = 4096)
{
    public string Mode { get; } = mode;
    public string Shot { get; } = shot;
    public int Run { get; } = run;
    public readonly List<double> FrameMs = new(room), ScriptMs = new(room), LogicMs = new(room), DrawCpuMs = new(room), SubmitMs = new(room), WaitMs = new(room), GpuMs = new(room);
    /// <summary>Processor time of each part, and graphics card time of each pass, for every frame that had them.</summary>
    public readonly Dictionary<string, List<double>> CpuParts = [], GpuPasses = [];
    private double _drawCalls, _triangles, _fullBodies, _standIns, _spells;

    public bool LostFocus { get; private set; }
    /// <summary>What the frame clock said these frames took. Differs from the real time if the clock was made up.</summary>
    public double ClockMs;

    public int Frames => FrameMs.Count;
    public double DrawCalls => _drawCalls / Frames;
    public double Triangles => _triangles / Frames;
    public double SlowShare => FrameMs.Count(f => f > 1000.0 / 60) / (double)Frames;

    public RunSummary Summary => new(Mode, Shot, Run, 1000 / FrameMs.Average(), 1000 / Stats.Percentile(FrameMs, 0.99),
        _fullBodies / Frames, _standIns / Frames, _spells / Frames, LostFocus);

    public void Add(FrameStats s)
    {
        FrameMs.Add(s.FrameMs);
        ScriptMs.Add(s.ScriptMs);
        LogicMs.Add(s.CodeAndAnimationMs);
        DrawCpuMs.Add(s.DrawCpuMs);
        SubmitMs.Add(s.SubmitMs);
        WaitMs.Add(s.WaitMs);
        GpuMs.Add(s.GpuMs);
        foreach (var (name, ms) in s.CpuParts) AddTo(CpuParts, name, ms);
        foreach (var (name, ms) in s.GpuPasses) AddTo(GpuPasses, name, ms);
        _drawCalls += s.DrawCalls;
        _triangles += s.Triangles;
        _fullBodies += s.FullBodies;
        _standIns += s.StandIns;
        _spells += s.Spells;
        LostFocus |= s.LostFocus;
    }

    private void AddTo(Dictionary<string, List<double>> times, string name, double ms)
    {
        if (!times.TryGetValue(name, out var list)) times[name] = list = new List<double>(room);
        list.Add(ms);
    }
}

/// <summary>One run of one shot in a few numbers. Both the engine's and Godot's reports can be read as these.</summary>
/// <param name="LowFps">Frame rate of the slowest 1% of frames (the 99th percentile frame time).</param>
internal sealed record RunSummary(string Mode, string Shot, int Run, double Fps, double LowFps, double FullBodies, double StandIns, double Spells, bool LostFocus);

internal static class Stats
{
    public static double Percentile(IEnumerable<double> values, double p)
    {
        double[] v = [.. values.Order()];
        double at = p * (v.Length - 1);
        int low = (int)at;
        return low + 1 < v.Length ? v[low] + (v[low + 1] - v[low]) * (at - low) : v[low];
    }

    public static double Median(IEnumerable<double> values) => Percentile(values, 0.5);
}
