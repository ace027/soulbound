using Soulbound.Bots;
using Soulbound.Regions;
using Soulbound.Regions.Ground;

namespace Soulbound.Region.Tests;

public class RegionTests
{
    private static Regions.Region Played(string crowd, int seed, int updates, ActionLog? log = null)
    {
        var region = new Regions.Region(Content.Set, Scenario.Make(crowd), seed, log: log);
        OfflineRun.Play(region, seed, updates);
        return region;
    }

    [Theory]
    [InlineData("normal", 65, 0)]
    [InlineData("battle", 145, 48)]
    [InlineData("dusk", 400, 240)]
    public void CrowdsHaveTheSizeAndTheHitsOfThePlan(string crowd, int players, int squads)
    {
        const int seconds = 20;
        var region = new Regions.Region(Content.Set, Scenario.Make(crowd), 1);
        Assert.Equal((players, squads, 200), (region.Players.Count, region.Squads.Count, region.Creatures.Count));
        OfflineRun.Play(region, 1, seconds * Scenario.UpdatesPerSecond);
        var s = region.Scenario; var t = region.Totals;
        Assert.InRange(t.PlayerHits / (double)seconds, 0.95 * s.PlayerHitsPerSecond, 1.01 * s.PlayerHitsPerSecond);
        Assert.InRange(t.SquadHits / (double)seconds, 0.95 * s.SquadHitsPerSecond, 1.06 * s.SquadHitsPerSecond);   // the first hit comes at the start
        Assert.InRange(t.CreatureHits / (double)seconds, 0.85 * s.CreatureHitsPerSecond, 1.08 * s.CreatureHitsPerSecond);
        Assert.InRange(t.WorldChangeActions / (double)seconds, 0.6 * s.WorldChangesPerSecond, 1.4 * s.WorldChangesPerSecond);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(403)]
    [InlineData(700)]
    public void TheDuskWarCanGrow(int players)
    {
        var s = Scenario.Make("dusk", players);
        Assert.Equal(players, s.Fights.Sum(f => f.Players));
        Assert.Equal(players, s.Fights[^1].FirstPlayer + s.Fights[^1].Players);
    }

    [Fact]
    public void TheSameSeedEndsWithTheSameWorld()
    {
        Assert.Equal(Played("battle", 3, 300).Fingerprint(), Played("battle", 3, 300).Fingerprint());
        Assert.NotEqual(Played("battle", 3, 300).Fingerprint(), Played("battle", 4, 300).Fingerprint());
    }

    [Theory]
    [InlineData("normal")]
    [InlineData("battle")]
    [InlineData("dusk")]
    public void TheLogReplaysAndAddsUp(string crowd)
    {
        var log = new ActionLog(); var region = Played(crowd, 5, 400, log);
        var replayed = LogCheck.Replay(Content.Set, region.Scenario, 5, new OpenField(5), log.Read(), region.Updates);
        Assert.Equal(region.Fingerprint(), replayed.Fingerprint());
        Assert.Empty(LogCheck.Recount(new Regions.Region(Content.Set, region.Scenario, 5), region, log.Read()));
    }

    [Fact]
    public void ChecksNoticeAChangeThatIsNotInTheLog()
    {
        var log = new ActionLog(); var region = Played("battle", 5, 200, log);
        region.Players[7].Will += 0.01; region.Players[8].Life.LifeLevel++; region.Squads[2].Hp -= 1;
        var wrong = LogCheck.Recount(new Regions.Region(Content.Set, region.Scenario, 5), region, log.Read());
        Assert.Equal(3, wrong.Count);

        var action = log.Read().First(e => e.Kind == EntryKind.Input && e.Action != ActionKind.None);
        var without = LogCheck.Replay(Content.Set, region.Scenario, 5, new OpenField(5), log.Read().Where(e => !e.Equals(action)), region.Updates);
        Assert.NotEqual(Played("battle", 5, 200).Fingerprint(), without.Fingerprint());
    }

    [Fact]
    public void ALogFileReadsBackTheSame()
    {
        var path = Path.GetTempFileName();
        try
        {
            using var file = new ActionLog(path); var memory = new ActionLog();
            Played("battle", 2, 200, file); Played("battle", 2, 200, memory);
            file.Dispose();
            Assert.True(memory.Read().Count() > 4096);   // more than one block
            Assert.Equal(memory.Read(), file.Read());
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void NobodyRunsTooFastLeavesOrStandsInsideATree()
    {
        var region = new Regions.Region(Content.Set, Scenario.Make("normal"), 1); var p = region.Players[0];
        p.X = Scenario.Size / 2 - 1; p.Z = 0;
        region.Update([Input.Walk(0, 50, 0)]);
        Assert.InRange(p.X, Scenario.Size / 2 - 1, Scenario.Size / 2 - 1 + 0.31f);   // 6 m/s for 50 ms, however hard they push
        for (var i = 0; i < 40; i++) region.Update([]);
        Assert.Equal(Scenario.Size / 2, p.X);

        OfflineRun.Play(region, 1, 200);
        foreach (var f in region.Everyone)
        {
            float x = f.X, z = f.Z; region.Ground.PushOut(ref x, ref z, f.Radius);
            Assert.True(MathF.Abs(x - f.X) + MathF.Abs(z - f.Z) < 0.5f, $"fighter {f.Id} stands inside something");
        }
    }

    [Fact]
    public void BodiesPushEachOtherApart()
    {
        var region = new Regions.Region(Content.Set, Scenario.Make("normal"), 1); var (a, b) = (region.Players[0], region.Players[1]);
        (a.X, a.Z) = (300, 300); (b.X, b.Z) = (300, 300);
        for (var i = 0; i < 20; i++) region.Update([]);
        Assert.True(MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z)) > 0.95f);
    }

    [Fact]
    public void TheGridFindsTheSameTargetsAsLookingAtEveryone()
    {
        var region = Played("dusk", 9, 50); region.Grid.Rebuild(region.Everyone.ToArray());
        var found = new Fighter[5]; var rng = new Random(1);
        for (var i = 0; i < 300; i++)
        {
            var near = region.Everyone[rng.Next(region.Everyone.Count)]; float x = near.X + rng.NextSingle() * 10 - 5, z = near.Z + rng.NextSingle() * 10 - 5, radius = 1 + rng.NextSingle() * 30; int side = rng.Next(3); var players = rng.Next(2) == 0;
            float Far(Fighter f) => (f.X - x) * (f.X - x) + (f.Z - z) * (f.Z - z);
            var expected = region.Everyone.Where(f => f.Side != side && (!players || f is Player) && Far(f) <= radius * radius).OrderBy(Far).ThenBy(f => f.Id).Take(5).Select(f => f.Id);
            var n = region.Grid.Nearest(x, z, radius, side, players, found);
            Assert.Equal(expected, found[..n].Select(f => f.Id));
        }
    }
}
