using System;

namespace Soulbound.Game;

/// <summary>
/// Has the garbage collector clear away what is new, often and in small helpings. Left alone it waits for a hundred megabytes and then stops the picture for more than a tenth of a second.
/// </summary>
public static class Tidy
{
    private const long Helping = 6 << 20;
    private static long _at; private static TimeSpan _was;

    /// <summary>The longest stop in one frame, in milliseconds, whoever asked for it.</summary>
    public static double Longest { get; set; }

    /// <summary>Once a frame.</summary>
    public static void Up()
    {
        var stops = GC.GetTotalPauseDuration(); Longest = Math.Max(Longest, (stops - _was).TotalMilliseconds); _was = stops;
        var made = GC.GetTotalAllocatedBytes(); if (made - _at < Helping) return;
        GC.Collect(0, GCCollectionMode.Forced, blocking: true, compacting: false); _at = made;
    }
}
