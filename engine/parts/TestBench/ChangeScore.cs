using System.Globalization;
using System.Text;
using Soulbound.WorldChanges;

namespace Soulbound.Engine.TestBench;

/// <summary>
/// Judges tuned Godot and the engine in the changing-world test by the plan's pass rule, which was fixed before either was built:
/// https://claude.ai/artifact/FdDxqZAjwYC4DqVbCokQ7o. A person still has to compare the pictures.
/// </summary>
internal sealed class ChangeScore
{
    public const double SlowestMs = 1000 / 60.0, LongestMs = 33, ChangeMs = 100, FallMs = 2000, MoreMemory = 1.05;
    /// <summary>How much lower than Godot's the engine's cost and longest frame must be, and the least that cost must save.</summary>
    public const double Share = 0.75, SavedMs = 1;
    private const int Runs = 5;
    private const float Seconds = 15;
    private const string Still = nameof(Scenario.Still), Normal = nameof(Scenario.Normal), Worst = nameof(Scenario.WorstCase), Fall = nameof(Scenario.AllAtOnce),
        OnlyStats = nameof(Scenario.StatsOnly), Memory = nameof(Scenario.BuildAndBreak), Arrival = "Arrival";
    private static readonly string[] Shots = TestBench.Shots;
    private static readonly string PulledBack = Shots[ChangeBench.PulledBack];

    /// <summary>One program's lines that count, after any repeat.</summary>
    private readonly IReadOnlyList<ChangeRow> _godot, _engine;
    private readonly IReadOnlyList<string> _facts;
    private readonly List<string> _notes = [];

    /// <summary>Why this can't answer the question. Null if it can.</summary>
    public string? Invalid { get; }
    /// <summary>False if there aren't even numbers to show.</summary>
    public bool Complete { get; }
    /// <summary>Cameras whose still run had a hiccup, so both programs must play their whole set again.</summary>
    public IReadOnlyList<int> Repeat { get; } = [];

    /// <param name="repeats">Sets that were played again, by camera.</param>
    public ChangeScore(ChangeResult godot, ChangeResult engine, IReadOnlyDictionary<int, (ChangeResult Godot, ChangeResult Engine)> repeats)
    {
        _facts = [.. godot.Facts.Select(f => "Godot said: " + f), .. engine.Facts.Select(f => "Engine said: " + f)];
        _godot = godot.Rows;
        _engine = engine.Rows;
        Invalid = WhyInvalid("Godot", godot, null) ?? WhyInvalid("the engine", engine, null);
        foreach (var (camera, again) in repeats.OrderBy(r => r.Key))
        {
            Invalid ??= WhyInvalid("Godot's repeat", again.Godot, camera) ?? WhyInvalid("the engine's repeat", again.Engine, camera);
            if (Invalid != null) break;
            _notes.Add($"{Shots[camera]}: a still run had a frame over {LongestMs} ms (longest: Godot {F(Longest(_godot, camera), 1)}, engine {F(Longest(_engine, camera), 1)}), so both programs played the whole set again. Only the second set counts."
                + $" In the first, the slowest 1% in the worst case was {F(Mid(_godot, Worst, Shots[camera], r => r.SlowMs), 2)} ms for Godot and {F(Mid(_engine, Worst, Shots[camera], r => r.SlowMs), 2)} ms for the engine.");
            _godot = Replace(_godot, again.Godot.Rows, camera);
            _engine = Replace(_engine, again.Engine.Rows, camera);
            if (Hiccup(camera)) _notes.Add($"{Shots[camera]}: the second set had such a frame too. It counts all the same, but trust this shot less.");
        }
        Complete = Wanted(null).All(w => Rows(_godot, w.Scenario, w.Shot).Any() && Rows(_engine, w.Scenario, w.Shot).Any());
        Invalid ??= Mismatch();
        if (Invalid == null) Repeat = [.. Enumerable.Range(0, Shots.Length).Where(c => !repeats.ContainsKey(c) && Hiccup(c))];
    }

    private bool Hiccup(int camera) => Longest(_godot, camera) > LongestMs || Longest(_engine, camera) > LongestMs;
    private static double Longest(IReadOnlyList<ChangeRow> rows, int camera) => Rows(rows, Still, Shots[camera]).Select(r => r.LongestMs).DefaultIfEmpty(0).Max();

    /// <summary>Whether a line belongs to what one camera plays again.</summary>
    private static bool InSet(string scenario, string shot, int camera) => shot == Shots[camera] && scenario is Still or Normal or Worst or Fall;
    private static IReadOnlyList<ChangeRow> Replace(IReadOnlyList<ChangeRow> rows, IReadOnlyList<ChangeRow> again, int camera) =>
        [.. rows.Where(r => !InSet(r.Scenario, r.Shot, camera)), .. again.Where(r => InSet(r.Scenario, r.Shot, camera))];

    /// <summary>Everything that must have been played, or only one camera's set.</summary>
    private static IEnumerable<(string Scenario, string Shot, int Runs, float Seconds)> Wanted(int? camera)
    {
        (string Scenario, string Shot, int Runs, float Seconds)[] all =
        [
            .. from scenario in (string[])[Still, Normal, Worst] from shot in Shots select (scenario, shot, Runs, Seconds),
            (Fall, PulledBack, Runs, ChangeBench.FallSeconds),
            .. Shots.Select(shot => (OnlyStats, shot, 1, Seconds)),
            (Memory, PulledBack, 1, ChangeBench.CollapseSeconds),
            (Arrival, PulledBack, 1, ChangeBench.ArrivalSeconds),
        ];
        return camera is { } c ? all.Where(w => InSet(w.Scenario, w.Shot, c)) : all;
    }

    private static string? WhyInvalid(string name, ChangeResult result, int? camera)
    {
        // A repeat plays one camera on purpose. The engine names every reason, so this one must stand alone.
        if (result.Invalid is { } why && !(camera != null && why.StartsWith(ChangeResult.OnlySome + "."))) return $"{name}: {why}";
        foreach (var w in Wanted(camera))
        {
            var rows = Rows(result.Rows, w.Scenario, w.Shot).ToList();
            if (rows.Count != w.Runs) return $"{name}: {w.Scenario}, {w.Shot} was played {rows.Count} time(s) instead of {w.Runs}";
            if (w.Scenario == Memory && rows.Any(r => r.MemoryBefore <= 0 || r.MemoryAfter <= 0)) return $"{name}: the system didn't say how much memory it used";
            if (rows.Any(r => r.Seconds < w.Seconds * 0.95)) return $"{name}: {w.Scenario}, {w.Shot} was measured for less than {w.Seconds} s";
        }
        return null;
    }

    /// <summary>Why the two programs can't be compared.</summary>
    private string? Mismatch()
    {
        foreach (var scenario in Wanted(null).Select(w => w.Scenario).Distinct())
        {
            // Nothing is played on arrival, so there is no list.
            if (scenario != Arrival && _godot.Concat(_engine).Where(r => r.Scenario == scenario).Select(r => r.List).Distinct().Count() > 1) return $"the programs played different changes in {scenario}";
            if (_godot.Concat(_engine).Where(r => r.Scenario == scenario && r.Problems == 0).Select(r => r.World).Distinct().Count() > 1) return $"the programs ended {scenario} with different worlds, and neither noticed";
        }
        return null;
    }

    /// <summary>The five points of the pass rule for one program. The fifth also needs a person to compare the pictures.</summary>
    private static IReadOnlyList<Report.Check> KeepsUp(IReadOnlyList<ChangeRow> rows) =>
    [
        .. AtRate(rows, Worst),
        MemoryCheck(rows),
        WorldCheck(rows),
    ];

    /// <summary>The points that depend on how much changes.</summary>
    private static IReadOnlyList<Report.Check> AtRate(IReadOnlyList<ChangeRow> rows, string scenario)
    {
        (string, string)[] fall = scenario == Worst ? [(Fall, PulledBack)] : [];
        var shots = Shots.Select(s => (Scenario: scenario, Shot: s)).ToArray();
        return
        [
            Limit("The slowest 1% of frames stay at 60 FPS or more (16.7 ms or less)", shots, r => r.SlowMs, _ => SlowestMs, 2),
            Limit($"The longest frame is {LongestMs} ms or less", [.. shots, .. fall], r => r.LongestMs, _ => LongestMs, 1),
            Limit($"99% of changes show within {ChangeMs} ms" + (fall.Length > 0 ? ", and the whole fall within 2 s" : ""), [.. shots, .. fall], r => r.Scenario == Fall ? r.ChangeMaxMs : r.ChangeP99Ms, s => s == Fall ? FallMs : ChangeMs, 1),
        ];

        Report.Check Limit(string rule, (string Scenario, string Shot)[] where, Func<ChangeRow, double> pick, Func<string, double> most, int digits)
        {
            var found = where.Select(w => (w.Scenario, w.Shot, Values: Rows(rows, w.Scenario, w.Shot).Select(pick).ToList())).ToList();
            return new Report.Check(rule, found.All(f => Median(f.Values) <= most(f.Scenario)),
                [.. found.Select(f => $"{(f.Scenario == Fall ? "Everything falls" : f.Shot)}: {Range(f.Values, digits)} ms. {(Median(f.Values) <= most(f.Scenario) ? "Yes" : "No")}")]);
        }
    }

    private static Report.Check MemoryCheck(IReadOnlyList<ChangeRow> rows)
    {
        var r = Rows(rows, Memory, PulledBack).First();
        bool ok = r.MemoryAfter <= r.MemoryBefore * MoreMemory;
        return new Report.Check("Building and breaking the settlement five times adds no more than 5% memory", ok,
            [$"{F(r.MemoryBefore, 0)} MB, then {F(r.MemoryAfter, 0)} MB ({Percent(r.MemoryAfter, r.MemoryBefore)}). {(ok ? "Yes" : "No")}. Graphics memory, not judged: {F(r.GpuBefore, 0)} MB, then {F(r.GpuAfter, 0)} MB"]);
    }

    private static Report.Check WorldCheck(IReadOnlyList<ChangeRow> rows)
    {
        var wrong = rows.Where(r => r.Problems != 0).ToList();
        return new Report.Check("The final world is correct in every shot", wrong.Count == 0,
            wrong.Count == 0 ? [$"All {rows.Count} shots. Yes"] : [.. wrong.Select(r => $"{r.Scenario}, {r.Shot}, run {r.Run}: wrong. No")]);
    }

    /// <summary>For each run: its slowest 1% frame time minus the still run's of the same round. Both were played within a minute or so.</summary>
    private static List<double> Cost(IReadOnlyList<ChangeRow> rows, string shot, string scenario = Worst) =>
        [.. from changing in Rows(rows, scenario, shot) join still in Rows(rows, Still, shot) on changing.Run equals still.Run select changing.SlowMs - still.SlowMs];

    /// <summary>The three points that make the engine clearly better, if it also keeps up.</summary>
    private Report.Check ClearlyBetter()
    {
        bool all = true;
        List<string> lines = [];
        foreach (string shot in Shots)
        {
            List<double> theirs = Cost(_godot, shot), mine = Cost(_engine, shot);
            double godot = Median(theirs), engine = Median(mine);
            double godotLongest = Mid(_godot, Worst, shot, r => r.LongestMs), engineLongest = Mid(_engine, Worst, shot, r => r.LongestMs);
            bool lower = engine <= godot * Share && godot - engine >= SavedMs, worst = mine.Max() < theirs.Min(), shorter = engineLongest <= godotLongest * Share;
            all &= lower && worst && shorter;
            lines.Add($"{shot}: cost of change {Range(mine, 2)} ms against Godot's {Range(theirs, 2)} ms, {F(godot - engine, 2)} ms saved. {(lower ? "Yes" : "No")}");
            lines.Add($"{shot}: the engine's worst run {F(mine.Max(), 2)} ms, Godot's best {F(theirs.Min(), 2)} ms. {(worst ? "Yes" : "No")}");
            lines.Add($"{shot}: longest frame {F(engineLongest, 1)} ms against {F(godotLongest, 1)} ms. {(shorter ? "Yes" : "No")}");
        }
        return new Report.Check("In every shot the cost of change is at least 25% and 1 ms lower, the engine's worst run beats Godot's best, and the longest frame is 25% shorter", all, lines);
    }

    public bool GodotKeepsUp => KeepsUp(_godot).All(c => c.Passed);
    public bool EngineKeepsUp => KeepsUp(_engine).All(c => c.Passed);
    public bool EngineClearlyBetter => EngineKeepsUp && ClearlyBetter().Passed;

    /// <summary>The answer in one line, and what the plan says it means.</summary>
    public (string Answer, string Meaning) Verdict()
    {
        if (Invalid != null) return ("NOT VALID: " + Invalid, "This run can't answer the question.");
        if (Repeat.Count > 0) return ("NOT FINISHED: a still run had a frame over 33 ms", $"Both programs must play this again: {string.Join(", ", Repeat.Select(c => Shots[c]))}.");
        return (GodotKeepsUp, EngineKeepsUp) switch
        {
            (false, true) => ("ONLY THE ENGINE KEEPS UP", "A changing world is a real reason for a custom engine. Plan its next stage."),
            (true, true) when EngineClearlyBetter => ("BOTH KEEP UP, AND THE ENGINE IS CLEARLY BETTER", "The engine has more room to spare, but Godot can carry this design."),
            (true, true) => ("BOTH KEEP UP, AND THE ENGINE IS NOT CLEARLY BETTER", "A changing world alone is no reason to move the game off Godot. The engine still continues alongside."),
            (true, false) => ("ONLY GODOT KEEPS UP", "The engine needs work here first."),
            _ => ("NEITHER KEEPS UP", "Look at the normal rate. If that passes, propose a limit on changes. If not, rethink how the world is stored."),
        };
    }

    public string Text()
    {
        var o = new StringBuilder();
        var (answer, meaning) = Verdict();
        o.AppendLine("CHANGING-WORLD TEST: TUNED GODOT AND THE CUSTOM ENGINE");
        o.AppendLine(answer);
        o.AppendLine(meaning);
        if (Invalid == null && Repeat.Count == 0) o.AppendLine("This holds only if the pictures show that nothing was dropped to gain speed. A person has to compare them.");
        o.AppendLine();
        foreach (string n in _notes) o.AppendLine("NOTE " + n);
        foreach (string f in _facts) o.AppendLine(f);
        if (!Complete) return o.ToString();

        o.AppendLine();
        o.AppendLine("Numbers are the median of the runs, with the lowest and highest run in brackets.");
        foreach (var (name, rows) in Both)
            Section($"{name}: does it keep up in the worst case?", KeepsUp(rows));
        Section("Is the engine clearly better? It must keep up too.", [ClearlyBetter()]);
        o.AppendLine("    Cost of change is the slowest 1% frame time in the worst case minus the same number in the still run of the same round.");
        foreach (var (name, rows) in Both)
            Section($"{name} at the normal rate. This only matters if neither keeps up in the worst case.", AtRate(rows, Normal));

        o.AppendLine();
        o.AppendLine("Reported, not scored");
        foreach (var (name, rows) in Both)
        {
            var a = Rows(rows, Arrival, PulledBack).First();
            o.AppendLine($"  {name}, arriving at a changed settlement: complete after {F(a.ChangeMaxMs, 0)} ms, longest frame {F(a.LongestMs, 1)} ms. One run.");
            o.AppendLine($"  {name}, only stats change: slowest 1% {string.Join(", ", Shots.Select(s => $"{s} {F(Mid(rows, OnlyStats, s, r => r.SlowMs), 2)} ms (still {F(Mid(rows, Still, s, r => r.SlowMs), 2)})"))}. One run.");
        }

        o.AppendLine();
        o.AppendLine("Every shot");
        o.AppendLine($"  {"",-38}{"Average FPS",-22}{"Slowest 1% ms",-26}{"Longest ms",-26}{"99% of changes in ms",-26}{"GPU ms",-9}Triangles");
        foreach (var w in Wanted(null))
            foreach (var (name, rows) in Both)
            {
                var r = Rows(rows, w.Scenario, w.Shot).ToList();
                string Col(Func<ChangeRow, double> pick, int digits) => Range(r.Select(pick), digits);
                o.AppendLine($"  {$"{name}, {w.Scenario}, {w.Shot}",-38}{Col(x => x.Fps, 0),-22}{Col(x => x.SlowMs, 2),-26}{Col(x => x.LongestMs, 1),-26}{(w.Scenario == Still ? "-" : Col(x => x.ChangeP99Ms, 1)),-26}{F(Median(r.Select(x => x.GpuMs)), 2),-9}{F(r.Average(x => x.Triangles) / 1e6, 2)}M");
            }
        o.AppendLine("  Triangles can't be compared: each program picks its own detail levels for characters.");

        o.AppendLine();
        o.AppendLine("Collision in the worst case, processor time for the whole run. DON'T COMPARE the two: the engine counts all of it, Godot only its main thread.");
        foreach (var (name, rows) in Both)
            o.AppendLine($"  {name}: {string.Join(", ", Shots.Select(s => $"{s} {F(Mid(rows, Worst, s, r => r.CollisionMs), 1)} ms"))}");
        return o.ToString();

        void Section(string title, IReadOnlyList<Report.Check> checks)
        {
            o.AppendLine();
            o.AppendLine(title);
            foreach (var c in checks)
            {
                o.AppendLine($"  [{(Invalid != null ? "NOT VALID" : c.Passed ? "PASS" : "MISS")}] {c.Rule}");
                foreach (string line in c.Lines) o.AppendLine("    " + line);
            }
        }
    }

    private (string Name, IReadOnlyList<ChangeRow> Rows)[] Both => [("Godot", _godot), ("Engine", _engine)];

    private static IEnumerable<ChangeRow> Rows(IReadOnlyList<ChangeRow> rows, string scenario, string shot) => rows.Where(r => r.Scenario == scenario && r.Shot == shot).OrderBy(r => r.Run);
    private static double Mid(IReadOnlyList<ChangeRow> rows, string scenario, string shot, Func<ChangeRow, double> pick) => Median(Rows(rows, scenario, shot).Select(pick));
    private static double Median(IEnumerable<double> values) => Stats.Median(values);
    private static string Range(IEnumerable<double> values, int digits)
    {
        var v = values.ToList();
        return v.Count == 1 ? F(v[0], digits) : $"{F(Median(v), digits)} [{F(v.Min(), digits)} to {F(v.Max(), digits)}]";
    }
    private static string Percent(double now, double before) => (now / before - 1).ToString("+0.0%;-0.0%", CultureInfo.InvariantCulture);
    private static string F(double v, int digits) => v.ToString("F" + digits, CultureInfo.InvariantCulture);
}
