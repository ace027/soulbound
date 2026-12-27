using System.Globalization;
using System.Text;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.TestBench;

/// <summary>Turns the recorded frames into the report, and scores them by the experiment plan's pass rule.</summary>
internal static class Report
{
    /// <summary>The Godot test's names for the two modes that count.</summary>
    public const string Designed = "As designed", Everyone = "Worst case";
    private const double Target = 60, FasterThanGodot = 1.25;

    /// <param name="Lines">One line for each shot.</param>
    public sealed record Check(string Rule, bool Passed, IReadOnlyList<string> Lines);

    /// <summary>The two speed tests of the plan. The third one, the same picture, needs a person.</summary>
    public static IReadOnlyList<Check> Score(IReadOnlyList<RunSummary> engine, IReadOnlyList<GodotReport> godot)
    {
        bool everyone = true, designed = true;
        List<string> everyoneLines = [], designedLines = [];
        foreach (string shot in TestBench.Shots)
        {
            var all = Runs(engine, Everyone, shot);
            double fps = Stats.Median(all.Select(r => r.Fps)), low = Stats.Median(all.Select(r => r.LowFps));
            bool ok = Holds(all);
            everyone &= ok;
            everyoneLines.Add($"{shot}: average {F(fps, 1)}, slowest 1% {F(low, 1)}. {(ok ? "Yes" : "No")}");

            // The best Godot version may differ from shot to shot, which only makes the test harder.
            var mine = Runs(engine, Designed, shot);
            var best = godot.MaxBy(g => Stats.Median(Runs(g.Runs, Designed, shot).Select(r => r.LowFps)))!;
            var theirs = Runs(best.Runs, Designed, shot);
            double myLow = Stats.Median(mine.Select(r => r.LowFps)), theirLow = Stats.Median(theirs.Select(r => r.LowFps));
            double myWorst = mine.Min(r => r.LowFps), theirBest = theirs.Max(r => r.LowFps);
            ok = myLow >= theirLow * FasterThanGodot && myWorst > theirBest;
            designed &= ok;
            designedLines.Add($"{shot}: slowest 1% {F(myLow, 1)} against {F(theirLow, 1)} ({F((myLow / theirLow - 1) * 100, 0)}% faster). Worst run {F(myWorst, 1)} against Godot's best {F(theirBest, 1)} ({best.Name}). {(ok ? "Yes" : "No")}");
        }
        return
        [
            new Check("Everyone animated: average and slowest 1% both at 60 FPS or more in every shot", everyone, everyoneLines),
            new Check("As designed: slowest 1% at least 25% faster than the best Godot, and the worst run beats Godot's best run", designed, designedLines),
        ];
    }

    private static bool Holds(IReadOnlyList<RunSummary> runs) =>
        Stats.Median(runs.Select(r => r.Fps)) >= Target && Stats.Median(runs.Select(r => r.LowFps)) >= Target;

    /// <summary>Godot versions that pass the first test themselves. The plan says to stop then, whatever the engine does.</summary>
    public static IEnumerable<string> GodotHoldsEveryone(IReadOnlyList<GodotReport> godot) =>
        godot.Where(g => TestBench.Shots.All(shot => Holds(Runs(g.Runs, Everyone, shot)))).Select(g => g.Name);

    private static List<RunSummary> Runs(IEnumerable<RunSummary> runs, string mode, string shot) => [.. runs.Where(r => r.Mode == mode && r.Shot == shot)];

    /// <summary>True if both modes were played in every shot.</summary>
    public static bool CanScore(IReadOnlyList<RunSummary> engine) =>
        TestBench.Shots.All(shot => Runs(engine, Designed, shot).Count > 0 && Runs(engine, Everyone, shot).Count > 0);

    /// <summary>The answer in one line.</summary>
    public static string Verdict(IReadOnlyList<RunSummary> engine, IReadOnlyList<GodotReport> godot, string? invalid)
    {
        if (invalid != null) return "NOT VALID: " + invalid;
        if (!CanScore(engine)) return "NO VERDICT: both modes are needed, so run it with --mode=all";
        var checks = Score(engine, godot);
        if (checks.All(c => c.Passed)) return "BOTH SPEED TESTS PASSED: now compare the pictures with Godot's";
        return "MISS: " + string.Join(" and ", checks.Select((c, i) => (c, i)).Where(x => !x.c.Passed).Select(x => x.i == 0 ? "everyone animated is too slow" : "as designed is not far enough ahead of Godot"));
    }

    public static string Text(IReadOnlyList<Sample> samples, IReadOnlyList<GodotReport> godot, string? invalid, IEnumerable<string> facts)
    {
        var o = new StringBuilder();
        var runs = samples.Select(s => s.Summary).ToList();
        o.AppendLine("SOULBOUND ENGINE TEST");
        o.AppendLine(Verdict(runs, godot, invalid));
        o.AppendLine();
        if (CanScore(runs))
        {
            foreach (var c in Score(runs, godot))
            {
                o.AppendLine($"[{(invalid != null ? "NOT VALID" : c.Passed ? "PASS" : "MISS")}] {c.Rule}");
                foreach (string line in c.Lines) o.AppendLine("    " + line);
            }
            foreach (string name in GodotHoldsEveryone(godot)) o.AppendLine($"[NOTE] {name} also holds 60 FPS with everyone animated. By the plan, the engine has then lost its main reason to exist.");
            o.AppendLine("[TO JUDGE] Same picture: compare the pictures side by side with Godot's");
            o.AppendLine("Compared with: " + string.Join("; ", godot.Select(g => g.Name)));
            o.AppendLine();
        }
        foreach (string f in facts) o.AppendLine(f);
        o.AppendLine();
        o.Append(Tables(samples));
        if (CanScore(runs))
        {
            o.AppendLine();
            o.AppendLine("The same work? As designed, engine and then Godot. Large differences make the comparison unfair.");
            foreach (string shot in TestBench.Shots)
                o.AppendLine($"  {shot,-14}{Work(Runs(runs, Designed, shot)),-50}{Work(Runs(godot[0].Runs, Designed, shot))}");
        }
        return o.ToString();

        static string Work(List<RunSummary> r) => $"{F(r.Average(s => s.FullBodies), 0)} full, {F(r.Average(s => s.StandIns), 0)} stand-ins, {F(r.Average(s => s.Spells), 1)} spells";
    }

    public static string Tables(IReadOnlyList<Sample> samples)
    {
        var o = new StringBuilder();
        o.AppendLine("Numbers are the median of the runs, with the lowest and highest run in brackets.");
        o.AppendLine("Times are the median milliseconds per frame. 60 FPS leaves 16.7 ms for a frame.");
        foreach (var mode in samples.GroupBy(s => s.Mode))
        {
            o.AppendLine();
            o.AppendLine($"{mode.Key}, {mode.Max(s => s.Run)} run(s)");
            o.AppendLine($"  {"Shot",-14}{"Average FPS",-26}{"Slowest 1% FPS",-26}{"Frames over",-13}{"Battle",-9}{"Code and",-11}{"Draw CPU",-10}{"Submit",-8}{"Wait",-8}{"GPU",-8}{"Draws",-8}{"Triangles",-11}{"Full/stand-in",-15}Spells");
            o.AppendLine($"  {"",-14}{"",-26}{"",-26}{"16.7 ms",-13}{"code ms",-9}{"anim. ms",-11}{"ms",-10}{"ms",-8}{"ms",-8}{"ms",-8}");
            foreach (var g in mode.GroupBy(s => s.Shot))
            {
                var r = g.Select(s => s.Summary).ToList();
                o.AppendLine($"  {g.Key,-14}{Range(r.Select(s => s.Fps)),-26}{Range(r.Select(s => s.LowFps)),-26}{F(Stats.Median(g.Select(s => s.SlowShare)) * 100, 1) + "%",-13}"
                    + $"{Mid(g, s => s.ScriptMs),-9}{Mid(g, s => s.LogicMs),-11}{Mid(g, s => s.DrawCpuMs),-10}{Mid(g, s => s.SubmitMs),-8}{Mid(g, s => s.WaitMs),-8}{Mid(g, s => s.GpuMs),-8}"
                    + $"{F(g.Average(s => s.DrawCalls), 0),-8}{F(g.Average(s => s.Triangles) / 1e6, 2) + "M",-11}{F(r.Average(s => s.FullBodies), 0) + "/" + F(r.Average(s => s.StandIns), 0),-15}{F(r.Average(s => s.Spells), 0)}");
            }
            foreach (var g in mode.GroupBy(s => s.Shot))
            {
                o.AppendLine($"  {g.Key}, processor: {Parts(g, s => s.CpuParts)}");
                o.AppendLine($"  {g.Key}, graphics card: {Parts(g, s => s.GpuPasses)}");
            }
        }
        return o.ToString();
    }

    /// <summary>One line for each run, with the Godot report's columns.</summary>
    public static string Csv(IEnumerable<Sample> samples)
    {
        var o = new StringBuilder(FrameStats.CsvHeader + "\n");
        foreach (var s in samples)
        {
            var r = s.Summary;
            o.Append(string.Join(',', $"\"{s.Mode}\"", s.Shot, s.Run, s.Frames, F(r.Fps, 2), F(r.LowFps, 2), F(s.SlowShare, 4),
                F(Stats.Median(s.ScriptMs), 3), F(Stats.Median(s.LogicMs), 3), F(Stats.Median(s.DrawCpuMs), 3), F(Stats.Median(s.GpuMs), 3),
                F(s.DrawCalls, 0), F(s.Triangles, 0), F(r.FullBodies, 0), F(r.StandIns, 0), F(r.Spells, 1), s.LostFocus)).Append('\n');
        }
        return o.ToString();
    }

    /// <summary>One line for each frame, to find out what made a slow one slow.</summary>
    public static string FramesCsv(IEnumerable<Sample> samples)
    {
        var o = new StringBuilder("mode,shot,run,frame,frame_ms,script_ms,code_and_animation_ms,draw_cpu_ms,submit_ms,wait_ms,gpu_ms\n");
        foreach (var s in samples)
            for (int i = 0; i < s.Frames; i++)
                o.Append(string.Join(',', $"\"{s.Mode}\"", s.Shot, s.Run, i, F(s.FrameMs[i], 3), F(s.ScriptMs[i], 3), F(s.LogicMs[i], 3),
                    F(s.DrawCpuMs[i], 3), F(s.SubmitMs[i], 3), F(s.WaitMs[i], 3), F(s.GpuMs[i], 3))).Append('\n');
        return o.ToString();
    }

    private static string Parts(IEnumerable<Sample> shot, Func<Sample, Dictionary<string, List<double>>> pick)
    {
        var names = shot.SelectMany(s => pick(s).Keys).Distinct();
        return string.Join(", ", names.Select(n => $"{n} {F(Stats.Median(shot.Where(s => pick(s).ContainsKey(n)).Select(s => Stats.Median(pick(s)[n]))), 2)}"));
    }

    private static string Range(IEnumerable<double> values)
    {
        var v = values.ToList();
        return $"{F(Stats.Median(v), 1)} [{F(v.Min(), 1)} to {F(v.Max(), 1)}]";
    }

    private static string Mid(IEnumerable<Sample> g, Func<Sample, List<double>> pick) => F(Stats.Median(g.Select(s => Stats.Median(pick(s)))), 2);
    private static string F(double v, int digits) => v.ToString("F" + digits, CultureInfo.InvariantCulture);
}
