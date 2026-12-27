using System.Globalization;
using System.Text;

namespace Soulbound.Engine.TestBench;

/// <summary>
/// The numbers of the changing-world test. It doesn't score them: that takes the Godot version's report too.
/// </summary>
internal static class ChangeReport
{
    /// <summary>
    /// Both programs write these columns, so one tool can score both. sweep_ms and collision_total_ms are sums over the measured
    /// part, and the second includes the first. touches counts frames here and physics steps in Godot, so don't compare it.
    /// </summary>
    public const string CsvHeader = "program,scenario,shot,run,frames,fps,p99_ms,longest_ms,changes,change_p50_ms,change_p99_ms,change_max_ms,"
        + "code_ms,draw_cpu_ms,gpu_ms,draw_calls,triangles,sweep_ms,collision_total_ms,touches,"
        + "memory_before_mb,memory_after_mb,gpu_memory_before_mb,gpu_memory_after_mb,list_fingerprint,world_fingerprint,problems,lost_focus";

    public static string Csv(IEnumerable<ChangeRun> runs)
    {
        var o = new StringBuilder(CsvHeader + "\n");
        foreach (var r in runs)
        {
            var f = r.Frames;
            o.Append(string.Join(',', "engine", r.Scenario, r.Shot, r.Run, f.Frames, F(f.Summary.Fps, 2), F(r.SlowMs, 3), F(r.LongestMs, 3),
                r.Changes, F(r.LagOf(0.5), 2), F(r.LagOf(0.99), 2), F(r.LagOf(1), 2), F(Stats.Median(f.LogicMs), 3), F(Stats.Median(f.DrawCpuMs), 3), F(Stats.Median(f.GpuMs), 3),
                F(f.DrawCalls, 0), F(f.Triangles, 0), F(r.SweepMs.Sum(), 2), F(r.CollisionMs, 1), r.Touches,
                Mb(r.MemoryBefore), Mb(r.MemoryAfter), Mb(r.GpuBefore), Mb(r.GpuAfter), r.ListFingerprint, r.WorldFingerprint, r.Problems?.Count ?? -1, f.LostFocus)).Append('\n');
        }
        return o.ToString();
    }

    public static string FramesCsv(IEnumerable<ChangeRun> runs) => Report.FramesCsv(runs.Select(r => r.Frames));

    public static string Text(IReadOnlyList<ChangeRun> runs, string? invalid, IEnumerable<string> facts)
    {
        var o = new StringBuilder();
        o.AppendLine("SOULBOUND ENGINE, CHANGING-WORLD TEST");
        o.AppendLine(Verdict(runs, invalid));
        o.AppendLine();
        foreach (string f in facts) o.AppendLine(f);
        o.AppendLine();
        o.AppendLine("Median of the runs, with the lowest and highest run in brackets. Times are milliseconds.");
        o.AppendLine("A change's time runs from the moment it is due to the moment the frame that shows it is handed over.");
        foreach (var scenario in runs.GroupBy(r => r.Scenario))
        {
            o.AppendLine();
            o.AppendLine($"{scenario.Key}, {scenario.Max(r => r.Run)} run(s)");
            o.AppendLine($"  {"Shot",-14}{"Average FPS",-26}{"Slowest 1% ms",-30}{"Longest ms",-30}{"99% of changes in",-30}{"Last change in",-30}{"Changes",-9}{"GPU ms",-8}{"Triangles",-11}");
            foreach (var g in scenario.GroupBy(r => r.Shot))
                o.AppendLine($"  {g.Key,-14}{Range(g, r => r.Frames.Summary.Fps, 1),-26}{Range(g, r => r.SlowMs, 2),-30}{Range(g, r => r.LongestMs, 2),-30}{Range(g, r => r.LagOf(0.99), 1),-30}{Range(g, r => r.LagOf(1), 1),-30}"
                    + $"{F(Stats.Median(g.Select(r => (double)r.Changes)), 0),-9}{F(Stats.Median(g.Select(r => Stats.Median(r.Frames.GpuMs))), 2),-8}{F(g.Average(r => r.Frames.Triangles) / 1e6, 2) + "M",-11}");
            foreach (var g in scenario.GroupBy(r => r.Shot))
            {
                o.AppendLine($"  {g.Key}, processor: {Report.Parts(g.Select(r => r.Frames), s => s.CpuParts)}");
                o.AppendLine($"  {g.Key}, graphics card: {Report.Parts(g.Select(r => r.Frames), s => s.GpuPasses)}");
                o.AppendLine($"  {g.Key}, collision: {F(Stats.Median(g.Select(r => Stats.Median(r.SweepMs))), 4)} ms in each frame, {F(Stats.Median(g.Select(r => r.CollisionMs)), 1)} ms in the whole run with the world's thread");
            }
            foreach (var r in scenario.Where(r => r.MemoryBefore > 0))
                o.AppendLine($"  Memory: {Mb(r.MemoryBefore)} MB before, {Mb(r.MemoryAfter)} MB after ({F((r.MemoryAfter / (double)r.MemoryBefore - 1) * 100, 1)}% more). Graphics memory: {Mb(r.GpuBefore)} MB, then {Mb(r.GpuAfter)} MB");
        }
        o.AppendLine();
        o.AppendLine("Changes played, and the world at the end. The Godot version must show the same.");
        foreach (var r in runs.DistinctBy(r => (r.Scenario, r.ListFingerprint, r.WorldFingerprint)))
            o.AppendLine($"  {r.Scenario,-14} list {r.ListFingerprint}, world {r.WorldFingerprint}");
        foreach (var r in runs.Where(r => r.Problems is not { Count: 0 }))
        {
            o.AppendLine($"  WRONG in {r.Scenario}, {r.Shot}, run {r.Run}:");
            foreach (string p in r.Problems ?? ["It was never checked."]) o.AppendLine("    " + p);
        }
        return o.ToString();
    }

    public static string Verdict(IReadOnlyList<ChangeRun> runs, string? invalid)
    {
        int wrong = runs.Count(r => r.Problems is not { Count: 0 });
        string world = wrong == 0 ? "Every shot ended with the right world" : $"{wrong} of {runs.Count} shots ended with a WRONG world";
        return invalid == null ? $"{world}. Not scored: that needs Godot's report too." : $"NOT VALID: {invalid}. {world}.";
    }

    private static string Range(IEnumerable<ChangeRun> runs, Func<ChangeRun, double> pick, int digits)
    {
        var v = runs.Select(pick).ToList();
        return $"{F(Stats.Median(v), digits)} [{F(v.Min(), digits)} to {F(v.Max(), digits)}]";
    }

    private static string Mb(long bytes) => F(bytes / 1048576.0, 1);
    private static string F(double v, int digits) => v.ToString("F" + digits, CultureInfo.InvariantCulture);
}
