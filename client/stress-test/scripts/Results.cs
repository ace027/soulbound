using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Soulbound.StressTest;

/// <summary>Every frame of one camera shot in one run.</summary>
public sealed class Sample
{
    public required string Mode { get; init; }
    public required string Shot { get; init; }
    public required int Run { get; init; }
    public readonly List<double> FrameMs = new(), ScriptMs = new(), LogicMs = new(), DrawCpuMs = new(), GpuMs = new();
    public double DrawCalls, Triangles, FullBodies, StandIns, Spells;
    public bool LostFocus;

    public double Fps => 1000.0 / FrameMs.Average();
    /// <summary>Frame rate of the slowest 1% of frames (the 99th percentile frame time).</summary>
    public double LowFps => 1000.0 / Stats.Percentile(FrameMs, 0.99);
    public double SlowShare => FrameMs.Count(f => f > 1000.0 / 60) / (double)FrameMs.Count;
}

public static class Stats
{
    public static double Percentile(IEnumerable<double> values, double p)
    {
        var v = values.OrderBy(x => x).ToArray();
        double at = p * (v.Length - 1);
        int low = (int)at;
        return low + 1 < v.Length ? v[low] + (v[low + 1] - v[low]) * (at - low) : v[low];
    }

    public static double Median(IEnumerable<double> values) => Percentile(values, 0.5);
}

public static class Results
{
    public const string Designed = "As designed", Worst = "Worst case";

    /// <summary>The original version's modes keep the names they had before there was a tuned one.</summary>
    public static string Name(string mode, bool tuned) => tuned ? "Tuned: " + mode : mode;

    /// <summary>The answer in one line for each version and mode that ran.</summary>
    public static string Verdict(List<Sample> samples, string? invalid)
    {
        if (invalid != null) return "NOT VALID: " + invalid;
        var lines = new[] { Name(Designed, false), Name(Designed, true), Name(Worst, false), Name(Worst, true) }
            .Where(m => samples.Any(s => s.Mode == m)).Select(m => $"{m}: {Judge(samples, m)}").ToList();
        return lines.Count > 0 ? string.Join("\n", lines) : "NO VERDICT: neither main mode was run";
    }

    private static string Judge(List<Sample> samples, string mode)
    {
        var shots = samples.Where(s => s.Mode == mode).GroupBy(s => s.Shot).ToList();
        bool average = shots.All(g => Stats.Median(g.Select(s => s.Fps)) >= 60);
        bool lows = shots.All(g => Stats.Median(g.Select(s => s.LowFps)) >= 60);
        if (average && lows) return "PASS: 60 FPS held in every shot, including the slowest 1% of frames";
        if (average) return "PASS ON AVERAGE, WITH DIPS: every shot averages 60 FPS, but its slowest 1% of frames fall below";
        return "MISS: at least one shot averages below 60 FPS";
    }

    public static string Report(List<Sample> samples, string? invalid, IEnumerable<string> facts)
    {
        var o = new StringBuilder();
        o.AppendLine("SOULBOUND GODOT STRESS TEST");
        o.AppendLine(Verdict(samples, invalid));
        o.AppendLine();
        foreach (string f in facts) o.AppendLine(f);
        o.AppendLine();
        o.AppendLine("Numbers are the median of the runs, with the lowest and highest run in brackets.");
        o.AppendLine("Times are the median milliseconds per frame. 60 FPS leaves 16.7 ms for a frame.");
        foreach (var mode in samples.GroupBy(s => s.Mode))
        {
            o.AppendLine();
            o.AppendLine($"{mode.Key}, {mode.Max(s => s.Run)} run(s)");
            o.AppendLine($"  {"Shot",-14}{"Average FPS",-24}{"Slowest 1% FPS",-24}{"Frames over",-13}{"Client",-9}{"Code and",-11}{"Draw CPU",-10}{"GPU",-8}{"Draws",-8}{"Triangles",-11}{"Full/stand-in",-15}Spells");
            o.AppendLine($"  {"",-14}{"",-24}{"",-24}{"16.7 ms",-13}{"code ms",-9}{"anim. ms",-11}{"ms",-10}{"ms",-8}");
            foreach (var g in mode.GroupBy(s => s.Shot))
                o.AppendLine($"  {g.Key,-14}{Range(g.Select(s => s.Fps)),-24}{Range(g.Select(s => s.LowFps)),-24}"
                    + $"{F(Stats.Median(g.Select(s => s.SlowShare)) * 100, 1) + "%",-13}{Mid(g, s => s.ScriptMs),-9}{Mid(g, s => s.LogicMs),-11}{Mid(g, s => s.DrawCpuMs),-10}{Mid(g, s => s.GpuMs),-8}"
                    + $"{F(g.Average(s => s.DrawCalls), 0),-8}{F(g.Average(s => s.Triangles) / 1e6, 2) + "M",-11}{F(g.Average(s => s.FullBodies), 0) + "/" + F(g.Average(s => s.StandIns), 0),-15}{F(g.Average(s => s.Spells), 0)}");
        }
        return o.ToString();
    }

    public static string Csv(List<Sample> samples)
    {
        var o = new StringBuilder("mode,shot,run,frames,fps,low_fps,slow_share,script_ms,code_and_animation_ms,draw_cpu_ms,gpu_ms,draw_calls,triangles,full_bodies,stand_ins,spells,lost_focus\n");
        foreach (var s in samples)
            o.AppendLine(string.Join(',', $"\"{s.Mode}\"", s.Shot, s.Run, s.FrameMs.Count, F(s.Fps, 2), F(s.LowFps, 2), F(s.SlowShare, 4),
                F(Stats.Median(s.ScriptMs), 3), F(Stats.Median(s.LogicMs), 3), F(Stats.Median(s.DrawCpuMs), 3), F(Stats.Median(s.GpuMs), 3),
                F(s.DrawCalls, 0), F(s.Triangles, 0), F(s.FullBodies, 0), F(s.StandIns, 0), F(s.Spells, 1), s.LostFocus));
        return o.ToString();
    }

    private static string Range(IEnumerable<double> values)
    {
        var v = values.ToList();
        return $"{F(Stats.Median(v), 1)} [{F(v.Min(), 1)} to {F(v.Max(), 1)}]";
    }

    private static string Mid(IEnumerable<Sample> g, Func<Sample, List<double>> pick) => F(Stats.Median(g.Select(s => Stats.Median(pick(s)))), 2);
    private static string F(double v, int digits) => v.ToString("F" + digits, CultureInfo.InvariantCulture);
}
