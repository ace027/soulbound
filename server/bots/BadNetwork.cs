using System.Diagnostics;

namespace Soulbound.Bots;

/// <summary>The internet between a bot and the server: every packet, each way, is delayed by a different amount or lost. Packets can overtake each other.</summary>
public sealed class BadNetwork(double delayMs, double jitterMs, double lossPercent, int seed)
{
    private readonly Random _rng = new(seed);
    public long Lost { get; private set; }
    public long Passed { get; private set; }

    /// <summary>When a packet handed over now comes out at the other end, or null if it is lost.</summary>
    public long? Arrival(long now)
    {
        var delay = delayMs + (_rng.NextDouble() * 2 - 1) * jitterMs;
        if (_rng.NextDouble() * 100 < lossPercent) { Lost++; return null; }
        Passed++;
        return now + (long)(Math.Max(0, delay) * Stopwatch.Frequency / 1000);
    }
}
