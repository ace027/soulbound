using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using Soulbound.Engine.Contracts;
using Soulbound.WorldChanges;

namespace Soulbound.Engine.TestBench.Tests;

/// <summary>The changing-world test: its rounds, clock, recording and report, with no graphics card involved.</summary>
public sealed class ChangeBenchTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("change-bench-test").FullName;
    public void Dispose() => Directory.Delete(_folder, true);

    private sealed record Seen(string Hud, float Time, bool Restarted, bool WorldStarted, int Changes, string? Picture, CameraView Camera, float LowestFeet, float Biggest);

    /// <summary>Shows only what the news says, as the drawing parts do. So the check at the end proves that the news is enough.</summary>
    private sealed class Shower
    {
        private readonly Dictionary<int, Piece> _pieces = [];
        private readonly Dictionary<ChunkKey, sbyte[]> _chunks = [];
        private readonly CharacterStats[] _stats = new CharacterStats[560];
        private sbyte[] _look = [];

        public void Show(FrameView f, bool forget)
        {
            var w = f.World!;
            if (w.Started)
            {
                _pieces.Clear();
                _chunks.Clear();
                _look = new sbyte[WorldView.Size * WorldView.Size];
                for (int i = 0; i < _stats.Length; i++) _stats[i] = CharacterStats.Start(i, WorldChanges.World.Players);
            }
            foreach (var n in w.News)
            {
                foreach (var p in n.Pieces) _pieces[p.Id] = p.Now;
                foreach (var c in n.Chunks) _chunks[c.Key] = c.Samples;
                foreach (var s in n.Stats) _stats[s.Character] = s.Now;
                _look = n.Look ?? _look;
            }
            if (f.Check is not { } check) return;
            foreach (var (id, p) in _pieces) if (p.State != PieceState.Empty && !(forget && id == 7)) check.Piece(id, p.Kind, p.State == PieceState.Rubble, p.Transform);
            foreach (var (key, samples) in _chunks) check.Chunk(key, samples);
            check.Look(_look);
            for (int i = 0; i < _stats.Length; i++) check.Character(i, _stats[i]);
        }
    }

    /// <summary>Plays the bench as the host would: numbers arrive two frames late, and all of them at the end.</summary>
    private List<Seen> Play(string args, float step = 1 / 20f, bool forget = false, bool software = false, Func<long, float>? steps = null, int most = int.MaxValue)
    {
        using var bench = new TestBench();
        var assets = bench.Load(new FrameSourceSetup(["--changes", .. args.Split(' ', StringSplitOptions.RemoveEmptyEntries), $"--out={_folder}"], ["Parts: TestBench, A, B, C"], software, 1920, 1080));
        Assert.True(assets.MostPieces > 20_000);
        var seen = new List<Seen>();
        var shower = new Shower();
        float Step(long frame) => steps?.Invoke(frame) ?? step;
        void Report(long frame) => bench.OnStats(new FrameStats { Frame = frame, FrameMs = Step(frame + 1) * 1000, WaitMs = 1, CodeAndAnimationMs = 2, DrawCpuMs = 3, SubmitMs = 4, GpuMs = 5, GpuBytes = 1 << 20, CpuParts = [], GpuPasses = [] });
        long n = 0;
        for (; n < most && bench.Next(new FrameInput(n, n == 0 ? 0 : Step(n), true)) is { } f; n++)
        {
            shower.Show(f, forget);
            var c = f.Characters.ToArray();
            seen.Add(new Seen(f.Hud, f.Time, f.Restarted, f.World!.Started, f.World.News.Sum(x => x.Pieces.Count + x.Chunks.Count + x.Stats.Count), f.SavePictureTo, f.Camera, c.Min(x => x.Position.Y), c.Max(x => x.Growth)));
            if (n >= 2) Report(n - 2);
        }
        for (long late = Math.Max(0, n - 2); late < n; late++) Report(late);
        return seen;
    }

    private string Text() => File.ReadAllText(Directory.GetFiles(_folder, "engine-changes-*.txt").Single());
    private List<Dictionary<string, string>> Rows()
    {
        string[] lines = File.ReadAllLines(Directory.GetFiles(_folder, "engine-changes-*.csv").Single(f => !f.EndsWith("-frames.csv")));
        Assert.Equal(ChangeReport.CsvHeader, lines[0]);
        string[] names = lines[0].Split(',');
        return [.. lines.Skip(1).Select(l => names.Zip(l.Split(',')).ToDictionary(p => p.First, p => p.Second))];
    }
    private static double Number(string text) => double.Parse(text, CultureInfo.InvariantCulture);

    [Fact]
    public void EveryRoundPlaysAndEndsWithTheRightWorld()
    {
        var seen = Play("--quit --runs=2 --seconds=2 --mode=all");
        var rows = Rows();
        string[] round = [.. from s in (string[])["Still", "Normal", "WorstCase"] from shot in TestBench.Shots select $"{s}/{shot}", "AllAtOnce/Pulled back"];
        string[] extra = [.. TestBench.Shots.Select(s => $"StatsOnly/{s}"), "BuildAndBreak/Pulled back", "Arrival/Pulled back"];
        Assert.Equal([.. round, .. round, .. extra], rows.Select(r => $"{r["scenario"]}/{r["shot"]}"));
        Assert.All(rows, r => Assert.Equal("0", r["problems"]));
        Assert.All(rows.GroupBy(r => r["scenario"]), g => Assert.Single(g.Select(r => (r["list_fingerprint"], r["world_fingerprint"])).Distinct()));
        Assert.All(rows, r => Assert.Equal(r["scenario"] == "Still", r["changes"] == "0"));
        Assert.True(int.Parse(rows.Single(r => r["scenario"] == "Arrival")["changes"]) > 1000);
        Assert.All(rows.Where(r => r["scenario"] == "AllAtOnce"), r => Assert.True(int.Parse(r["changes"]) >= 20_000 - 48));
        Assert.All(rows, r => Assert.Equal(r["scenario"] == "BuildAndBreak", Number(r["memory_before_mb"]) > 0));
        Assert.Contains("Every shot ended with the right world", Text());

        // Every shot starts the same battle beside an untouched town. Only an arrival starts another world halfway.
        Assert.All(seen.Where(s => s.Restarted), s => Assert.True(s.WorldStarted));
        // Every piece and character, and perhaps the first few changes already.
        Assert.Equal([0, 6, 20], seen.Where(s => s.Restarted && s.Picture == null).Select(s => s.Changes / 1000).Distinct().Order());
        Assert.All(seen.Where(s => s.Restarted && s.Picture == null), s => Assert.InRange(s.Time, 13.94f, 14.01f));
        Assert.Equal(1, seen.Count(s => s.WorldStarted && !s.Restarted));

        // Pictures come last, never in a measured shot.
        var pictures = seen.Where(s => s.Picture != null).ToList();
        Assert.Equal(6, pictures.Select(p => p.Picture).Distinct().Count());
        Assert.EndsWith("WorstCase-In-the-fight-9s.png", pictures[0].Picture);
        Assert.DoesNotContain(seen.Skip(seen.FindIndex(s => s.Picture != null)), s => s.Hud.Contains(", run "));
    }

    [Fact]
    public void AWrongWorldIsReported()
    {
        Play("--quit --runs=1 --seconds=1 --no-warmup --mode=scored --scenario=normal --shot=0", forget: true);
        Assert.Contains("1 of 1 shots ended with a WRONG world", Text());
        Assert.Contains("Piece 7 is missing", Text());
        Assert.Equal("1", Rows().Single()["problems"]);
    }

    [Fact]
    public void AChangeIsTimedFromBeingDueToBeingHandedOver()
    {
        // The town falls 2 s in, at the start of a frame. That frame or a later one shows it, whenever the world's thread is done, and takes 10 ms to hand over.
        Play("--quit --runs=1 --no-warmup --mode=scored --scenario=allatonce", step: 0.1f);
        var row = Rows().Single();
        double all = Number(row["change_max_ms"]);
        Assert.InRange(all % 100, 9.5, 10.5);
        Assert.True(all > 9);
        Assert.Equal(row["change_p50_ms"], row["change_max_ms"]);
    }

    [Fact]
    public void AFrozenFrameCountsInFullForAWaitingChange()
    {
        // The frame in which the town falls comes a whole second late, though the battle only moves on by a tenth.
        Play("--quit --runs=1 --no-warmup --mode=scored --scenario=allatonce", steps: n => n == 20 ? 1 : 0.1f);
        Assert.True(Number(Rows().Single()["change_max_ms"]) >= 900);
    }

    [Fact]
    public void SizesAndGroundReachTheCharacters()
    {
        var seen = Play("--shot=1 --at=15", most: 3);
        Assert.All(seen, s => Assert.True(s.LowestFeet < -0.3f && s.Biggest > 0));
        Assert.Equal(seen[0].Camera, Play("--shot=1 --at=15", most: 1)[0].Camera);
    }

    [Theory]
    [InlineData("", true, "without a graphics card")]
    [InlineData("--scenario=still", false, "only some of the shots")]
    [InlineData("--shot=0", false, "only some of the shots")]
    [InlineData("--seconds=1", false, "short run")]
    public void ARunThatCantAnswerSaysSo(string args, bool software, string why)
    {
        Play($"--quit --no-warmup --mode=scored --runs=1 --seconds=0.5 {args}", software: software, step: 0.1f);
        Assert.StartsWith("NOT VALID", Text().Split('\n')[1]);
        Assert.Contains(why, Text().Split('\n')[1]);
    }

    [Theory]
    [InlineData("--players=40")]
    [InlineData("--scenario=flood")]
    [InlineData("--shot=3")]
    [InlineData("--mode=scored --scenario=arrival")]
    public void WrongOptionsAreRefused(string args) => Assert.Throws<ArgumentException>(() => Play(args, most: 1));

    [Fact]
    public void LateChangesWeighAsMuchAsTheyHold()
    {
        var run = new ChangeRun("WorstCase", "War view", 1, 16);
        Assert.Equal(0, run.LagOf(0.99));
        run.Lags.AddRange([(20, 98), (500, 1), (90, 1)]);
        Assert.Equal((20, 90, 500), (run.LagOf(0.5), run.LagOf(0.99), run.LagOf(1)));
    }
}
