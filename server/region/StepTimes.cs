using System.Diagnostics;

namespace Soulbound.Regions;

/// <summary>The parts of one update that are timed apart, so that the report can say which one is slow.</summary>
public enum Step { Receive, Creatures, Squads, Move, Combat, Stats, WorldChanges, Saving, Nearby, Sending, Log }

/// <summary>Time spent in each step since the last <see cref="Clear"/>. Timing never affects what happens in the region.</summary>
public sealed class StepTimes
{
    public static readonly int Count = Enum.GetValues<Step>().Length;
    private readonly long[] _ticks = new long[Count];

    public void Clear() => Array.Clear(_ticks);
    /// <summary>Adds the time since <paramref name="since"/> to a step, and returns the time now for the next one.</summary>
    public long Add(Step step, long since) { var now = Stopwatch.GetTimestamp(); _ticks[(int)step] += now - since; return now; }
    /// <summary>Counts time that one step spent inside another only once.</summary>
    public void Take(Step from, long ticks) => _ticks[(int)from] -= ticks;
    public double Milliseconds(Step step) => _ticks[(int)step] * 1000.0 / Stopwatch.Frequency;
}
