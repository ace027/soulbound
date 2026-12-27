using System.Numerics;
using System.Runtime.InteropServices;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.TestBench.Tests;

/// <summary>The rounds, the recording and the report, with no graphics card involved.</summary>
public sealed class TestBenchTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("bench-test").FullName;
    public void Dispose() => Directory.Delete(_folder, true);

    private sealed record Seen(long Frame, float Time, CameraView Camera, RenderSettings Settings, string Hud, bool Restarted, string? Picture, int Spells);

    /// <summary>Plays the bench as the host would: numbers arrive two frames late, and all of them at the end.</summary>
    private List<Seen> Play(string args, float step = 1 / 60f, string[]? facts = null, bool software = false, double? frameMs = null, Action<FrameView>? look = null, int most = int.MaxValue, Func<long, bool>? focusLost = null)
    {
        using var bench = new TestBench();
        bench.Load(new FrameSourceSetup([.. args.Split(' ', StringSplitOptions.RemoveEmptyEntries), $"--out={_folder}"], facts ?? ["Parts: TestBench, A, B, C"], software, 1920, 1080));
        var seen = new List<Seen>();
        void Report(long frame) => bench.OnStats(new FrameStats
        {
            Frame = frame, FrameMs = frameMs ?? step * 1000, ScriptMs = 0.1, CodeAndAnimationMs = 0.5, DrawCpuMs = 1, GpuMs = 3, DrawCalls = 100, Triangles = 1000,
            FullBodies = 180, StandIns = 380, Spells = seen[(int)frame].Spells, LostFocus = focusLost?.Invoke(frame) ?? false, CpuParts = [("Characters update", 0.2)], GpuPasses = [("Scene", 2)],
        });
        long n = 0;
        for (; n < most && bench.Next(new FrameInput(n, n == 0 ? 0 : step, true)) is { } f; n++)
        {
            seen.Add(new Seen(n, f.Time, f.Camera, f.Settings, f.Hud, f.Restarted, f.SavePictureTo, f.Spells.Length));
            look?.Invoke(f);
            if (n >= 2) Report(n - 2);
        }
        for (long late = Math.Max(0, n - 2); late < n; late++) Report(late);
        return seen;
    }

    private string Saved(string end) => File.ReadAllText(Directory.GetFiles(_folder, "engine-test-*").Single(f => f.EndsWith(end) && (end != ".csv" || !f.EndsWith("-frames.csv"))));

    [Fact]
    public void TheWholeTestPlaysEveryRoundLikeGodot()
    {
        // 100 frames a second instead of 60, so there are fewer rounding surprises at the edges.
        var seen = Play("--quit", step: 0.01f);
        string[] rows = Saved(".csv").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(FrameStats.CsvHeader, rows[0]);
        Assert.Equal((5 * 2 + 4) * 3 + 1, rows.Length);
        Assert.StartsWith("\"As designed\",In the fight,1,", rows[1]);
        Assert.StartsWith("\"Worst case\",In the fight,1,", rows[4]);
        Assert.StartsWith("\"Empty battlefield\",War view,1,", rows[^1]);
        Assert.All(rows.Skip(1), r => Assert.InRange(int.Parse(r.Split('"')[2].Split(',')[3]), 799, 801));
        Assert.Contains("BOTH SPEED TESTS PASSED", Saved(".txt"));

        // Every round starts the same battle again, and only then.
        var measured = seen.Where(s => s.Hud.Contains(", run ")).ToList();
        Assert.Equal(5 * 2 + 4 + 2 * 3, measured.Count(s => s.Restarted));
        Assert.All(measured.Where(s => s.Restarted && s.Hud.Contains("In the fight") && s.Picture == null).Take(14), s => Assert.InRange(s.Time, 13.95f, 13.97f));
        Assert.All(seen.Where(s => s.Hud.StartsWith("Worst case")), s => Assert.True(s.Settings.EveryoneAnimated));
        Assert.All(seen.Where(s => s.Hud.StartsWith("Empty")), s => Assert.True(!s.Settings.People && !s.Settings.Spells));

        // Pictures come last, one for each shot in both modes, and never in a measured frame.
        var pictures = seen.Where(s => s.Picture != null).ToList();
        Assert.Equal(6, pictures.Count);
        Assert.EndsWith("As-designed-In-the-fight.png", pictures[0].Picture);
        Assert.Equal(6, pictures.Select(p => p.Picture).Distinct().Count());
        Assert.True(pictures[0].Frame > seen.Last(s => s.Hud.StartsWith("Empty")).Frame);
        // The same moment of the battle that the Godot test pictures: 5.5 s into each 9.5 s shot, shown one update late.
        for (int i = 0; i < 6; i++) Assert.Equal(14 - 0.05f + i % 3 * 9.5f + 5.5f, pictures[i].Time, 0.05f);
    }

    [Fact]
    public void AsManySpellsFlyAsInGodot()
    {
        Play("--quit --mode=designed --runs=1");
        var godot = GodotReport.BuiltIn().Runs.Where(r => r.Mode == Report.Designed).GroupBy(r => r.Shot).ToDictionary(g => g.Key, g => g.Average(r => r.Spells));
        foreach (string row in Saved(".csv").Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(1))
        {
            string[] v = row.Split('"')[2].Split(',');
            Assert.Equal(godot[v[1]], double.Parse(v[15], System.Globalization.CultureInfo.InvariantCulture), 1.0);
        }
    }

    [Fact]
    public void TheSameClockGivesTheSameFrames()
    {
        List<byte[]> Record()
        {
            var frames = new List<byte[]>();
            Play("--shot=1", look: f => frames.Add([.. MemoryMarshal.AsBytes(f.Characters.Span), .. MemoryMarshal.AsBytes(f.Squads.Span),
                .. System.Text.Encoding.UTF8.GetBytes($"{string.Join(';', f.Spells.ToArray())} {f.Camera}")]), most: 200);
            return frames;
        }
        Assert.Equal(Record(), Record());
    }

    [Fact]
    public void FramesKeepTheContract()
    {
        int lastId = -1, bodies = 0;
        FrameView? before = null;
        Vector3 was = default;
        Play("--shot=0", most: 1500, look: f =>
        {
            var spells = f.Spells.Span;
            for (int i = 0; i < spells.Length; i++)
            {
                Assert.True(spells[i].LaunchedAt <= f.Time + 1e-4f && spells[i].EndsAt > f.Time, "A spell shows outside its life.");
                if (i > 0) Assert.True(spells[i].Id > spells[i - 1].Id && spells[i].LaunchedAt >= spells[i - 1].LaunchedAt, "Spells are not oldest first.");
            }
            if (spells.Length > 0 && spells[^1].Id > lastId)
            {
                // A new spell is seen from its start, not halfway through.
                if (before != null) Assert.All(spells.ToArray().Where(s => s.Id > lastId), s => Assert.InRange(f.Time - s.LaunchedAt, -1e-4f, 1 / 60f + 1e-3f));
                lastId = spells[^1].Id;
            }
            var c = f.Characters.Span;
            // Nobody jumps: six metres a second at most.
            if (before != null) Assert.True(Vector3.Distance(was, c[0].Position) < 6 / 60f + 1e-3f);
            was = c[0].Position;
            foreach (var one in c)
            {
                Assert.InRange(one.Run, 0, 1);
                if (one.Action != Clip.Fall || one.ActionEnd <= f.Time) continue;
                Assert.Equal(3.2f, one.ActionEnd - one.ActionStart, 3);
                bodies++;
            }
            before = f;
        });
        Assert.True(lastId > 500 && bodies > 0);
    }

    [Theory]
    [InlineData("", true, null, null, "without a graphics card")]
    [InlineData("", false, "Parts: TestBench, StandInRenderer", null, "stand-ins")]
    [InlineData("--players=40", false, null, null, "crowd")]
    [InlineData("--runs=1", false, null, null, "short run")]
    [InlineData("", false, null, 50.0, "real clock")]
    public void ARunThatCantAnswerSaysSo(string args, bool software, string? parts, double? frameMs, string why)
    {
        Play($"--quit --mode=designed --no-warmup --runs=3 --seconds=5 {args}", facts: parts == null ? null : [parts], software: software, frameMs: frameMs);
        string verdict = Saved(".txt").Split('\n')[1];
        Assert.StartsWith("NOT VALID", verdict);
        Assert.Contains(why, verdict);
    }

    [Fact]
    public void LosingFocusInAMeasuredFrameSpoilsTheRun()
    {
        Play("--quit --mode=designed --no-warmup --runs=3 --seconds=5", focusLost: frame => frame == 200);
        Assert.Contains("another window", Saved(".txt").Split('\n')[1]);
    }

    [Theory]
    [InlineData("--shot=3")]
    [InlineData("--mode=fast")]
    [InlineData("--runs=0")]
    [InlineData("--seconds=soon")]
    [InlineData("--godot=missing.csv")]
    [InlineData("--sound")]
    public void WrongOptionsAreRefused(string option) => Assert.Throws<ArgumentException>(() => Play(option));

    private static List<RunSummary> Runs(string mode, double fps, double low, int runs = 5) =>
        [.. TestBench.Shots.SelectMany(shot => Enumerable.Range(1, runs).Select(r => new RunSummary(mode, shot, r, fps + r, low + r, 180, 380, 53, false)))];

    [Fact]
    public void ThePassRuleIsThePlansRule()
    {
        // Medians are the third run, so each number below ends up 3 higher. Best run: 5 higher, worst: 1 higher.
        var godot = new GodotReport("slow", [.. Runs(Report.Designed, 80, 57), .. Runs(Report.Everyone, 40, 30)]);                       // median 60, best 62
        var tuned = new GodotReport("tuned", [.. Runs(Report.Designed, 90, 77), .. Runs(Report.Everyone, 50, 40)]);                      // median 80, best 82
        string Judge(double everyoneLow, double designedLow, params GodotReport[] against) =>
            Report.Verdict([.. Runs(Report.Everyone, 70, everyoneLow), .. Runs(Report.Designed, 120, designedLow)], against, null);
        Assert.StartsWith("BOTH SPEED TESTS PASSED", Judge(57, 72, godot));   // exactly 60, and exactly 25% faster than 60
        Assert.Contains("everyone animated is too slow", Judge(56.9, 72, godot));
        Assert.Contains("not far enough ahead", Judge(57, 71.9, godot));
        Assert.Contains("not far enough ahead", Judge(57, 72, godot, tuned)); // The better Godot counts.
        Assert.StartsWith("BOTH SPEED TESTS PASSED", Judge(57, 97, godot, tuned));

        // One lucky Godot run above the engine's worst is enough to miss.
        var lucky = godot with { Runs = [.. godot.Runs.Select(r => r is { Run: 5, Mode: Report.Designed, Shot: "War view" } ? r with { LowFps = 90 } : r)] };
        Assert.Contains("not far enough ahead", Judge(57, 72, lucky));
        Assert.StartsWith("NO VERDICT", Report.Verdict(Runs(Report.Designed, 100, 100), [godot], null));
    }

    [Fact]
    public void BothGodotVersionsInOneFileAreRivals()
    {
        // As the tuned test saves it: the original keeps its mode names, the tuned one gets a prefix.
        string Rows(string prefix, double fps, double low, IEnumerable<string> modes) => string.Concat(modes.SelectMany(mode => TestBench.Shots.Select(shot =>
            FormattableString.Invariant($"\"{prefix}{mode}\",{shot},1,600,{fps},{low},0.01,0.5,5,4,3,2000,5000000,180,380,53.0,False\n"))));
        string[] main = [Report.Designed, Report.Everyone];
        string file = Path.Combine(_folder, "both.csv");
        File.WriteAllText(file, $"{FrameStats.CsvHeader}\n{Rows("", 70, 50, main)}{Rows("Tuned: ", 150, 90, [.. main, "As designed, no spells"])}");
        var versions = GodotReport.Load(file);
        Assert.Equal(["both", "both, tuned"], versions.Select(v => v.Name));
        Assert.All(versions[1].Runs, r => Assert.DoesNotContain("Tuned", r.Mode));
        Assert.Equal(["both, tuned"], Report.GodotHoldsEveryone(versions));

        string Judge(double low) => Report.Verdict([.. Runs(Report.Everyone, 70, 60), .. Runs(Report.Designed, 200, low)], versions, null);
        Assert.Contains("not far enough ahead", Judge(100));       // Beats the original by far, but not the tuned one.
        Assert.StartsWith("BOTH SPEED TESTS PASSED", Judge(110)); // Median 113, and 90 x 1.25 is 112.5.

        File.WriteAllText(file, $"{FrameStats.CsvHeader}\n{Rows("Tuned: ", 150, 90, main)}");
        Assert.Equal("both, tuned", Assert.Single(GodotReport.Load(file)).Name);
        File.WriteAllText(file, $"{FrameStats.CsvHeader}\n{Rows("Tuned: ", 150, 90, [Report.Designed])}");
        Assert.Throws<ArgumentException>(() => GodotReport.Load(file));
    }

    [Fact]
    public void GodotsOwnReportIsReadRight()
    {
        var runs = GodotReport.BuiltIn().Runs;
        void Middle(double plan, string shot, string mode, Func<RunSummary, double> pick) => Assert.Equal(plan, Stats.Median(runs.Where(r => r.Shot == shot && r.Mode == mode).Select(pick)), 0.06);
        // The numbers in the plan. The file is rounded, so the last digit may differ.
        Middle(79.5, "In the fight", Report.Designed, r => r.Fps);
        Middle(61.7, "In the fight", Report.Designed, r => r.LowFps);
        Middle(43.6, "In the fight", Report.Everyone, r => r.Fps);
        Middle(54.7, "Pulled back", Report.Designed, r => r.LowFps);
        Middle(35.5, "War view", Report.Everyone, r => r.Fps);
        Assert.Throws<ArgumentException>(() => GodotReport.Parse("other", "a,b\n1,2"));
    }

    [Fact]
    public void OneRunIsWorkedOutAsInTheGodotTest()
    {
        var random = new Random(3);
        var ours = new Sample("As designed", "War view", 2);
        var theirs = new StressTest.Sample { Mode = "As designed", Shot = "War view", Run = 2, DrawCalls = 7, Triangles = 9, FullBodies = 80, StandIns = 480, Spells = 51.5 };
        for (int i = 0; i < 777; i++)
        {
            double[] ms = [.. Enumerable.Range(0, 5).Select(_ => 5 + random.NextDouble() * 15)];
            ours.Add(new FrameStats { Frame = i, FrameMs = ms[0], ScriptMs = ms[1], CodeAndAnimationMs = ms[2], DrawCpuMs = ms[3], GpuMs = ms[4], DrawCalls = 7, Triangles = 9, FullBodies = 80, StandIns = 480, Spells = 51.5 });
            theirs.FrameMs.Add(ms[0]); theirs.ScriptMs.Add(ms[1]); theirs.LogicMs.Add(ms[2]); theirs.DrawCpuMs.Add(ms[3]); theirs.GpuMs.Add(ms[4]);
        }
        Assert.Equal(StressTest.Results.Csv([theirs]).ReplaceLineEndings("\n"), Report.Csv([ours]));
    }
}
