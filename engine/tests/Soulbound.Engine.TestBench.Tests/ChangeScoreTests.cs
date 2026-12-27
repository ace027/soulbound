using System.Globalization;

namespace Soulbound.Engine.TestBench.Tests;

/// <summary>The pass rule of the changing-world test, fed with made-up reports.</summary>
public sealed class ChangeScoreTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("change-score-test").FullName;
    public void Dispose() => Directory.Delete(_folder, true);

    private const string Fight = "In the fight", Pulled = "Pulled back", War = "War view";

    /// <summary>One line of a report. The tests change what they are about.</summary>
    private sealed class Line
    {
        public string Scenario = "", Shot = "", List = "", World = "";
        public int Run, Problems;
        public double Seconds, Slow, Longest, Change99 = 20, ChangeMax = 30, Before, After;
        public bool LostFocus;

        public string Csv(string program) => string.Join(',', new object[] { program, Scenario, Shot, Run, Seconds * 100, 100, Slow, Longest, 10, 10, Change99, ChangeMax, 1, 1, 1, 1, 1000, 1, 1, 1, Before, After, 100, 100, List, World, Problems, LostFocus }
            .Select(v => Convert.ToString(v, CultureInfo.InvariantCulture)));
    }

    /// <summary>A program that keeps up: 4 ms when still, and the given cost on top in the worst case.</summary>
    private static List<Line> Lines(double cost, double longest = 12, int? camera = null)
    {
        List<Line> lines = [];
        string[] shots = [Fight, Pulled, War];
        for (int run = 1; run <= 5; run++)
        {
            foreach (string scenario in (string[])["Still", "Normal", "WorstCase"])
                foreach (string shot in shots) Add(scenario, shot, run, 15);
            Add("AllAtOnce", Pulled, run, 5);
        }
        if (camera is { } c) return [.. lines.Where(l => l.Shot == shots[c])];
        foreach (string shot in shots) Add("StatsOnly", shot, 1, 15);
        Add("BuildAndBreak", Pulled, 1, 30.5);
        Add("Arrival", Pulled, 1, 5);
        return lines;

        // The runs differ by a hundredth of a millisecond.
        void Add(string scenario, string shot, int run, double seconds) => lines.Add(new Line
        {
            Scenario = scenario, Shot = shot, Run = run, Seconds = seconds, List = "list-" + scenario, World = "world-" + scenario,
            Slow = 4 + (scenario == "Still" ? 0 : cost + run * 0.01), Longest = scenario == "Still" ? 8 : longest,
            Before = scenario == "BuildAndBreak" ? 1000 : 0, After = scenario == "BuildAndBreak" ? 1040 : 0,
        });
    }

    private static ChangeResult Result(string program, List<Line> lines, string second = "Every shot ended with the right world.") =>
        ChangeResult.Parse(program, ChangeReport.CsvHeader + "\n" + string.Concat(lines.Select(l => l.Csv(program) + "\n")), $"TITLE\n{second}\n\nGraphics card: Test card\n");

    private static ChangeScore Score(List<Line> godot, List<Line> engine) => new(Result("godot", godot), Result("engine", engine), new Dictionary<int, (ChangeResult, ChangeResult)>());

    private static List<Line> With(List<Line> lines, Func<Line, bool> which, Action<Line> change)
    {
        var hit = lines.Where(which).ToList();
        Assert.NotEmpty(hit);
        hit.ForEach(change);
        return lines;
    }

    private static List<Line> TooSlow(double cost = 4) => With(Lines(cost), l => l.Scenario == "WorstCase" && l.Shot == War, l => l.Slow = 20);

    [Fact]
    public void EveryResultInThePlanCanBeReached()
    {
        Assert.StartsWith("ONLY THE ENGINE", Score(TooSlow(), Lines(1)).Verdict().Answer);
        Assert.Equal("BOTH KEEP UP, AND THE ENGINE IS CLEARLY BETTER", Score(Lines(4, longest: 20), Lines(2, longest: 12)).Verdict().Answer);
        Assert.Equal("BOTH KEEP UP, AND THE ENGINE IS NOT CLEARLY BETTER", Score(Lines(2), Lines(2)).Verdict().Answer);
        Assert.StartsWith("ONLY GODOT", Score(Lines(2), TooSlow()).Verdict().Answer);
        Assert.StartsWith("NEITHER", Score(TooSlow(), TooSlow()).Verdict().Answer);
    }

    [Fact]
    public void EachPointOfThePassRuleCounts()
    {
        Assert.True(Score(Lines(2), Lines(2)).GodotKeepsUp);
        void Fails(Func<Line, bool> which, Action<Line> change) => Assert.False(Score(With(Lines(2), which, change), Lines(2)).GodotKeepsUp);
        void Holds(Func<Line, bool> which, Action<Line> change) => Assert.True(Score(With(Lines(2), which, change), Lines(2)).GodotKeepsUp);
        static Func<Line, bool> In(string scenario, string shot, int runs = 5) => l => l.Scenario == scenario && l.Shot == shot && l.Run <= runs;

        Fails(In("WorstCase", Fight), l => l.Slow = 16.8);
        Fails(In("WorstCase", War), l => l.Longest = 33.1);
        Holds(In("WorstCase", War), l => l.Longest = 33);
        Fails(In("AllAtOnce", Pulled), l => l.Longest = 33.1);
        Fails(In("WorstCase", Pulled), l => l.Change99 = 101);
        // The fall has its own limit, on the last change instead of 99% of them.
        Holds(In("AllAtOnce", Pulled), l => (l.Change99, l.ChangeMax) = (1900, 1999));
        Fails(In("AllAtOnce", Pulled), l => l.ChangeMax = 2001);
        Fails(In("BuildAndBreak", Pulled), l => l.After = 1051);
        Holds(In("BuildAndBreak", Pulled), l => l.After = 1050);
        Fails(In("StatsOnly", Fight), l => l.Problems = 1);
        // The median of five runs decides, and the other scenarios don't.
        Holds(In("WorstCase", Fight, runs: 2), l => (l.Slow, l.Longest) = (50, 90));
        Fails(In("WorstCase", Fight, runs: 3), l => l.Slow = 50);
        Holds(In("Normal", Fight), l => (l.Slow, l.Longest, l.Change99) = (50, 90, 500));
    }

    [Fact]
    public void ClearlyBetterNeedsAllThreePointsInEveryShot()
    {
        List<Line> Godot() => Lines(4, longest: 20);
        Assert.True(Score(Godot(), Lines(2.9, longest: 15)).EngineClearlyBetter);
        // 25% lower, but less than 1 ms saved.
        Assert.False(Score(Lines(2, longest: 20), Lines(1.1, longest: 15)).EngineClearlyBetter);
        // 1 ms saved, but less than 25% lower.
        Assert.False(Score(Lines(8, longest: 20), Lines(6.5, longest: 15)).EngineClearlyBetter);
        Assert.False(Score(Godot(), Lines(2, longest: 15.5)).EngineClearlyBetter);
        // One bad engine run is worse than Godot's best.
        Assert.False(Score(Godot(), With(Lines(2), l => l is { Scenario: "WorstCase", Shot: Pulled, Run: 2 }, l => l.Slow = 9)).EngineClearlyBetter);
        // One long frame in one run doesn't matter: medians only.
        Assert.True(Score(Godot(), With(Lines(2), l => l is { Scenario: "WorstCase", Shot: Pulled, Run: 2 }, l => l.Longest = 90)).EngineClearlyBetter);
        Assert.False(Score(Godot(), With(Lines(2), l => l is { Scenario: "WorstCase", Shot: War }, l => l.Slow = 8)).EngineClearlyBetter);
    }

    [Fact]
    public void CostIsTakenFromTheStillRunOfTheSameRound()
    {
        // The PC gets slower round by round, equally for still and changing, so the cost stays 2 ms.
        var drifting = With(Lines(2), l => l.Scenario is "Still" or "WorstCase", l => l.Slow = l.Run + (l.Scenario == "Still" ? 0 : 2));
        Assert.Contains("In the fight: cost of change 2.00 [2.00 to 2.00] ms against Godot's 4.03 [4.01 to 4.05] ms, 2.03 ms saved. Yes", Score(Lines(4), drifting).Text());
    }

    [Fact]
    public void ARunThatCantAnswerIsNotScored()
    {
        void Not(string why, ChangeResult godot, ChangeResult engine)
        {
            var score = new ChangeScore(godot, engine, new Dictionary<int, (ChangeResult, ChangeResult)>());
            Assert.StartsWith("NOT VALID: ", score.Verdict().Answer);
            Assert.Contains(why, score.Verdict().Answer);
            Assert.Empty(score.Repeat);
            Assert.DoesNotContain("[PASS]", score.Text());
        }
        var good = Result("engine", Lines(2));
        Not("Godot: no graphics card", Result("godot", Lines(2), "NOT VALID: no graphics card"), good);
        Not("the engine: only some of the shots ran", Result("godot", Lines(2)), Result("engine", Lines(2), "NOT VALID: only some of the shots ran. Every shot ended with the right world."));
        Not("another window", Result("godot", With(Lines(2), l => l.Run == 3, l => l.LostFocus = true)), good);
        Not("0 time(s)", Result("godot", [.. Lines(2).Where(l => l.Scenario != "Arrival")]), good);
        Not("4 time(s)", Result("godot", [.. Lines(2).Where(l => l.Run < 5)]), good);
        Not("less than 15 s", Result("godot", With(Lines(2), l => l.Scenario == "Normal", l => l.Seconds = 8)), good);
        Not("how much memory", Result("godot", With(Lines(2), l => l.Scenario == "BuildAndBreak", l => l.Before = l.After = 0)), good);
        Not("different changes", Result("godot", With(Lines(2), l => l.Scenario == "Normal", l => l.List = "other")), good);
        Not("different worlds", Result("godot", With(Lines(2), l => l.Scenario == "Arrival", l => l.World = "other")), good);
        Assert.Throws<ArgumentException>(() => ChangeResult.Parse("godot", "mode,shot\n", ""));
        Assert.Throws<ArgumentException>(() => ChangeResult.Parse("engine", ChangeReport.CsvHeader + "\n" + Lines(1)[0].Csv("godot"), ""));
    }

    private void Save(string at, string program, List<Line> lines, string second)
    {
        string folder = Directory.CreateDirectory(Path.Combine(_folder, at, program)).FullName;
        File.WriteAllText(Path.Combine(folder, $"{program}-changes-1.csv"), ChangeReport.CsvHeader + "\n" + string.Concat(lines.Select(l => l.Csv(program) + "\n")));
        File.WriteAllText(Path.Combine(folder, $"{program}-changes-1-frames.csv"), "frames");
        File.WriteAllText(Path.Combine(folder, $"{program}-changes-1.txt"), $"TITLE\n{second}\n");
    }

    [Fact]
    public void AHiccupInAStillRunRepeatsThatCameraInBothPrograms()
    {
        string Repeat() => File.ReadAllText(Path.Combine(_folder, ChangeScorer.RepeatFile)).Trim();
        string Answer() => File.ReadAllText(Path.Combine(_folder, ChangeScorer.AnswerFile));
        // Godot hiccups once while still, and the engine looks too slow in that shot. The other shots must stay as they were.
        Save("", "godot", With(Lines(2), l => l is { Scenario: "Still", Shot: Pulled, Run: 4 }, l => l.Longest = 33.5), "Right");
        Save("", "engine", With(Lines(2), l => l is { Scenario: "WorstCase", Shot: Pulled }, l => l.Slow = 30), "Right");
        Assert.Equal(0, ChangeScorer.Run(_folder));
        Assert.Equal("1", Repeat());
        Assert.Contains("NOT FINISHED", Answer());

        Save("repeat-1", "godot", Lines(2, camera: 1), "Right");
        Save("repeat-1", "engine", Lines(2, camera: 1), "NOT VALID: only some of the shots ran. Every shot ended with the right world.");
        ChangeScorer.Run(_folder);
        Assert.Equal("", Repeat());
        Assert.Contains("BOTH KEEP UP", Answer());
        Assert.Contains("NOTE Pulled back: a still run had a frame over 33 ms (longest: Godot 33.5, engine 8.0)", Answer());
        Assert.Contains("30.00 ms for the engine", Answer());

        // A second hiccup is told, but nothing is played a third time.
        Save("repeat-1", "godot", With(Lines(2, camera: 1), l => l is { Scenario: "Still", Run: 1 }, l => l.Longest = 50), "Right");
        ChangeScorer.Run(_folder);
        Assert.Equal("", Repeat());
        Assert.Contains("the second set had such a frame too", Answer());

        // A repeat with a second reason against it doesn't count.
        Save("repeat-1", "engine", Lines(2, camera: 1), "NOT VALID: only some of the shots ran; another window took over during the test. Every shot ended with the right world.");
        ChangeScorer.Run(_folder);
        Assert.Contains("NOT VALID: the engine's repeat", Answer());
    }

    [Fact]
    public void AFolderWithoutReportsIsRefused() => Assert.Throws<ArgumentException>(() => ChangeScorer.Run(_folder));
}
