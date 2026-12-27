namespace Soulbound.Engine.TestBench;

/// <summary>Everything measured in one shot of the changing-world test.</summary>
internal sealed class ChangeRun(string scenario, string shot, int run, int room)
{
    public string Scenario { get; } = scenario;
    public string Shot { get; } = shot;
    public int Run { get; } = run;
    public Sample Frames { get; } = new(scenario, shot, run, room);

    /// <summary>For each step of the world: milliseconds from being due to the frame that shows it being handed over, and how many changes it held.</summary>
    public readonly List<(double Ms, int Changes)> Lags = new(1024);
    /// <summary>Processor time each frame spent on asking what the player touches, and how often there was something.</summary>
    public readonly List<double> SweepMs = new(room);
    public int Touches;
    /// <summary>Processor time spent on collision over the whole measured part: the world's own thread and the frames' asking together.</summary>
    public double CollisionMs;

    /// <summary>What the program shows that is wrong. Null until it was checked.</summary>
    public IReadOnlyList<string>? Problems;
    public string ListFingerprint = "", WorldFingerprint = "";

    /// <summary>Bytes after collecting garbage, early in the shot and at its end. Only in the build and break run.</summary>
    public long MemoryBefore, MemoryAfter, GpuBefore, GpuAfter;

    public double LongestMs => Frames.FrameMs.Max();
    public double SlowMs => Stats.Percentile(Frames.FrameMs, 0.99);
    public int Changes => Lags.Sum(l => l.Changes);

    /// <summary>The time within which this share of all changes was shown. 0 if nothing changed.</summary>
    public double LagOf(double share)
    {
        long need = (long)Math.Ceiling(share * Changes), seen = 0;
        foreach (var (ms, changes) in Lags.OrderBy(l => l.Ms))
            if ((seen += changes) >= need) return ms;
        return 0;
    }
}
