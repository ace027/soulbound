using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Soulbound.StressTest.Changing;

/// <summary>Every frame and every change of one shot.</summary>
public sealed class ChangingSample
{
    public required string Mode { get; init; }
    /// <summary>The name both programs use in their files.</summary>
    public required string Scenario { get; init; }
    public required string Shot { get; init; }
    public required int Run { get; init; }
    public readonly List<double> FrameMs = new(16384), ScriptMs = new(16384), LogicMs = new(16384), DrawCpuMs = new(16384), GpuMs = new(16384), CollisionMs = new(16384), SweepMs = new(16384);
    /// <summary>For each change, from the moment it was due to handing over the frame that shows it.</summary>
    public readonly List<double> ChangeMs = new(32768);
    public int NeverShown, Hits;
    public double DrawCalls, Triangles, FullBodies, StandIns, Pieces;
    /// <summary>Bytes before the first change and after the last, in BuildAndBreak only.</summary>
    public (long Private, long Video)? MemoryBefore, MemoryAfter;
    public string ListPrint = "", WorldPrint = "";
    /// <summary>Whatever is drawn wrong at the end.</summary>
    public List<string> Problems = [];
    public bool LostFocus;

    public double Fps => 1000 / FrameMs.Average();
    /// <summary>Frame time of the slowest 1% of frames.</summary>
    public double SlowMs => Stats.Percentile(FrameMs, 0.99);
    public double LongestMs => FrameMs.Max();
}

/// <summary>Writes down what was measured. Judging it against the pass rule is another step.</summary>
public static class ChangingResults
{
    public static string Report(List<ChangingSample> samples, string? invalid, IEnumerable<string> facts)
    {
        var o = new StringBuilder();
        o.AppendLine("SOULBOUND CHANGING-WORLD TEST, TUNED GODOT");
        if (invalid != null) o.AppendLine("NOT VALID: " + invalid);
        int wrong = samples.Count(s => s.Problems.Count > 0 || s.NeverShown > 0);
        o.AppendLine(wrong == 0 ? $"All {samples.Count} shots ended with the right world" : $"WRONG WORLD at the end of {wrong} of {samples.Count} shots");
        o.AppendLine();
        foreach (string f in facts) o.AppendLine(f);
        o.AppendLine();
        o.AppendLine("Numbers are the median of the runs, with the lowest and highest run in brackets. Times are milliseconds.");
        o.AppendLine("A change is timed from when it is due to handing over the frame that shows it, nearby collision included.");
        foreach (var mode in samples.GroupBy(s => s.Mode))
        {
            o.AppendLine();
            o.AppendLine($"{mode.Key}, {mode.Max(s => s.Run)} run(s)");
            o.AppendLine($"  {"Shot",-14}{"Average FPS",-26}{"Slowest 1% of frames",-26}{"Longest frame",-26}{"99% of changes in",-26}{"All changes in",-26}{"Code",-8}{"Draw CPU",-10}{"GPU",-8}{"Collision",-11}{"Draws",-8}{"Triangles",-11}Pieces");
            foreach (var g in mode.GroupBy(s => s.Shot))
                o.AppendLine($"  {g.Key,-14}{Range(g.Select(s => s.Fps)),-26}{Range(g.Select(s => s.SlowMs)),-26}{Range(g.Select(s => s.LongestMs)),-26}"
                    + $"{Changes(g, 0.99),-26}{Changes(g, 1),-26}{Mid(g, s => s.ScriptMs),-8}{Mid(g, s => s.DrawCpuMs),-10}{Mid(g, s => s.GpuMs),-8}{Mid(g, s => s.CollisionMs),-11}"
                    + $"{F(g.Average(s => s.DrawCalls), 0),-8}{F(g.Average(s => s.Triangles) / 1e6, 2) + "M",-11}{F(g.Average(s => s.Pieces), 0)}");
            foreach (var s in mode.Where(s => s.MemoryBefore != null && s.MemoryAfter != null))
                o.AppendLine($"  Memory: {Megabytes(s.MemoryBefore!.Value.Private)} before, {Megabytes(s.MemoryAfter!.Value.Private)} after. Graphics memory: {Megabytes(s.MemoryBefore!.Value.Video)} before, {Megabytes(s.MemoryAfter!.Value.Video)} after.");
            foreach (string prints in mode.Select(s => $"List {s.ListPrint}, world {s.WorldPrint}").Distinct()) o.AppendLine("  " + prints);
        }
        foreach (var s in samples)
        {
            if (s.NeverShown > 0) o.AppendLine($"{s.Mode}, {s.Shot}, run {s.Run}: {s.NeverShown} changes were never shown.");
            foreach (string p in s.Problems.Take(20)) o.AppendLine($"{s.Mode}, {s.Shot}, run {s.Run}: {p}");
        }
        return o.ToString();
    }

    /// <summary>One line for each shot. The custom engine writes the same columns.</summary>
    public static string Csv(List<ChangingSample> samples)
    {
        var o = new StringBuilder("program,scenario,shot,run,frames,fps,p99_ms,longest_ms,changes,change_p50_ms,change_p99_ms,change_max_ms,code_ms,draw_cpu_ms,gpu_ms,draw_calls,triangles,sweep_ms,collision_total_ms,touches,memory_before_mb,memory_after_mb,gpu_memory_before_mb,gpu_memory_after_mb,list_fingerprint,world_fingerprint,problems,lost_focus\n");
        foreach (var s in samples)
        {
            string Change(double share) => s.ChangeMs.Count == 0 ? "" : F(Stats.Percentile(s.ChangeMs, share), 3);
            string Mb(long? bytes) => F((bytes ?? 0) / 1048576.0, 1);
            o.AppendLine(string.Join(',', "godot", s.Scenario, s.Shot, s.Run, s.FrameMs.Count, F(s.Fps, 2), F(s.SlowMs, 3), F(s.LongestMs, 3),
                s.ChangeMs.Count, Change(0.5), Change(0.99), Change(1), F(Stats.Median(s.LogicMs), 3), F(Stats.Median(s.DrawCpuMs), 3), F(Stats.Median(s.GpuMs), 3),
                F(s.DrawCalls, 0), F(s.Triangles, 0), F(s.SweepMs.Sum(), 3), F(s.CollisionMs.Sum(), 3), s.Hits,
                Mb(s.MemoryBefore?.Private), Mb(s.MemoryAfter?.Private), Mb(s.MemoryBefore?.Video), Mb(s.MemoryAfter?.Video),
                s.ListPrint, s.WorldPrint, s.Problems.Count + s.NeverShown, s.LostFocus));
        }
        return o.ToString();
    }

    /// <summary>One line for each frame, to find out what made a slow one slow.</summary>
    public static string FramesCsv(List<ChangingSample> samples)
    {
        var o = new StringBuilder("mode,shot,run,frame,frame_ms,script_ms,code_and_physics_ms,draw_cpu_ms,gpu_ms,collision_ms\n");
        foreach (var s in samples)
            for (int i = 0; i < s.FrameMs.Count; i++)
                o.AppendLine(string.Join(',', $"\"{s.Mode}\"", s.Shot, s.Run, i, F(s.FrameMs[i], 3), F(s.ScriptMs[i], 3), F(s.LogicMs[i], 3), F(s.DrawCpuMs[i], 3), F(s.GpuMs[i], 3), F(s.CollisionMs[i], 3)));
        return o.ToString();
    }

    private static string Changes(IEnumerable<ChangingSample> g, double share)
    {
        var any = g.Where(s => s.ChangeMs.Count > 0).Select(s => Stats.Percentile(s.ChangeMs, share)).ToList();
        return any.Count == 0 ? "-" : Range(any);
    }

    private static string Megabytes(long bytes) => F(bytes / 1048576.0, 1) + " MB";

    private static string Range(IEnumerable<double> values)
    {
        var v = values.ToList();
        return $"{F(Stats.Median(v), 2)} [{F(v.Min(), 2)} to {F(v.Max(), 2)}]";
    }

    private static string Mid(IEnumerable<ChangingSample> g, Func<ChangingSample, List<double>> pick) => F(Stats.Median(g.Select(s => Stats.Median(pick(s)))), 2);
    private static string F(double v, int digits) => v.ToString("F" + digits, CultureInfo.InvariantCulture);
}
