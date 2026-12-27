using System.Runtime.InteropServices;
using Soulbound.Bots;
using Soulbound.Regions;
using Soulbound.Regions.Ground;
using Soulbound.Regions.Saving;
using Soulbound.Rules;

namespace Soulbound.Region.Tests;

public class CrossingTests
{
    [Fact]
    public void ALifeThatIsSavedAndLoadedGoesOnTheSame()
    {
        static string Play(bool reload)
        {
            var region = new Regions.Region(Content.Set, Scenario.Make("battle") with { NearEvolution = true }, 3); var records = new PlayerRecord();
            var minds = region.Players.Select(p => new BotMind(region.Scenario, p.Id, 3)).ToArray(); var inputs = new List<Input>();
            for (var u = 0; u < 600; u++)
            {
                if (reload && u % 20 == 10) foreach (var p in region.Players) records.Read(Content.Set, records.Write(p, u), p, u);
                inputs.Clear();
                foreach (var p in region.Players) { var action = minds[p.Id].Step(p.X, p.Z, p.Id, out var x, out var z); inputs.Add(Input.Walk(p.Id, x / 100f, z / 100f)); if (action is { } a) inputs.Add(a); }
                region.Update(CollectionsMarshal.AsSpan(inputs));
            }
            Assert.True(region.Totals.Skills > 100 && region.Totals.Evolutions > 0);
            return region.Fingerprint();
        }
        Assert.Equal(Play(reload: false), Play(reload: true));
    }

    [Fact]
    public void APlayerCrossesWithEverythingTheyHave()
    {
        var (log0, log1) = (new ActionLog(), new ActionLog()); const int seed = 4;
        Regions.Region Make(int r, ActionLog? log = null) => new(Content.Set, WorldMap.Region(r), seed, log: log);
        var (west, east) = (Make(0, log0), Make(1, log1)); var id = WorldMap.AllBorders.First(b => (b.From, b.To) == (0, 1)).FirstPlayer;
        var p = west.Players[id]; Assert.True(p.Present); Assert.False(east.Players[id].Present);
        p.Z = 100; var walk = Input.Walk(id, 1, 0); var updates = 0; var skills = 0;
        west = Make(0, log0); p = west.Players[id];   // untouched, so that the log starts from the same place
        for (; p.Present; updates++)
        {
            Assert.True(updates < 200, "never got there");
            west.Update(updates == 0 ? [walk] : updates % 20 == 5 ? [new Input(id, ActionKind.Strike, updates / 20 + 1, false, p.X, p.Z)] : []); skills = p.Life.Skills.Count;
        }
        var left = Assert.Single(west.Departures); Assert.Equal((id, 1), (left.Player, left.To));
        Assert.DoesNotContain(west.Squads.Cast<Fighter>().Concat(west.Creatures), f => f is Creature { Target: { } t } && t == p);

        east.Update([]); east.Update([], [new Arrival(id, left.Record)]); var there = east.Players[id];
        Assert.True(there.Present); Assert.Equal(1, there.Crossings); Assert.Equal(p.LastAction, there.LastAction); Assert.Equal(skills, there.Life.Skills.Count); Assert.Equal(p.Life.XpEarned, there.Life.XpEarned);
        Assert.InRange(there.X, -Scenario.Size / 2 + 1, -Scenario.Size / 2 + 2);   // just inside, and still walking
        for (var i = 0; i < 20; i++) east.Update([]);
        Assert.InRange(there.X, -Scenario.Size / 2 + 5, -Scenario.Size / 2 + 9);

        foreach (var (region, log, r) in new[] { (west, log0, 0), (east, log1, 1) })
        {
            Assert.Equal(region.Fingerprint(), LogCheck.Replay(Content.Set, region.Scenario, seed, new OpenField(seed), log.Read(), region.Updates).Fingerprint());
            Assert.Empty(LogCheck.Recount(Make(r), region, log.Read()));
        }
        Assert.Throws<InvalidOperationException>(() => east.Update([], [new Arrival(id, left.Record)]));   // nobody can be in a region twice
        Assert.Throws<ArgumentException>(() => west.Update([walk]));
    }

    [Fact]
    public void APlayerWhoseActionsACrashUndidMaySkipNumbersAlsoInTheNextRegion()
    {
        var before = new Regions.Region(Content.Set, WorldMap.Region(0), 1); var records = new PlayerRecord(); var log = new ActionLog();
        var west = new Regions.Region(Content.Set, WorldMap.Region(0), 1, log: log, empty: true); Assert.False(before.Players[0].MaySkip);
        west.Update([], [new Arrival(0, records.Write(before.Players[0], 0))]); var p = west.Players[0]; Assert.True(p.MaySkip);
        p.X = Scenario.Size / 2; west.Update([]); var left = Assert.Single(west.Departures);
        var east = new Regions.Region(Content.Set, WorldMap.Region(1), 1); east.Update([]); east.Update([], [new Arrival(0, left.Record)]); p = east.Players[0]; Assert.True(p.MaySkip);
        east.Update([new Input(0, ActionKind.Strike, 9, false, p.X, p.Z)]); Assert.False(p.MaySkip); Assert.Equal(9, p.LastAction);
    }

    [Fact]
    public void ALostStatIsNoticedWhenAPlayerLeaves()
    {
        var log = new ActionLog(); var region = new Regions.Region(Content.Set, WorldMap.Region(0), 1, log: log); var p = region.Players[0];
        p.Will += 5; p.X = Scenario.Size / 2; region.Update([]);
        Assert.Single(region.Departures);
        Assert.Contains(LogCheck.Recount(new Regions.Region(Content.Set, WorldMap.Region(0), 1), region, log.Read()), w => w.Contains("Will"));
    }

    [Fact]
    public void BordersCanCloseAndTheWorldHasAnEdge()
    {
        var region = new Regions.Region(Content.Set, WorldMap.Region(0, bordersCloseAt: 0), 1); region.Players[0].X = 5000; region.Update([]);
        Assert.True(region.Players[0].Present); Assert.Equal(Scenario.Size / 2, region.Players[0].X);
        region = new Regions.Region(Content.Set, WorldMap.Region(0), 1); region.Players[0].X = -5000; region.Update([]);
        Assert.True(region.Players[0].Present); Assert.Equal(-Scenario.Size / 2, region.Players[0].X);
    }

    [Fact]
    public void EveryoneInTheWorldStartsInOneRegion()
    {
        var regions = Enumerable.Range(0, WorldMap.Regions).Select(r => new Regions.Region(Content.Set, WorldMap.Region(r), 1)).ToList();
        for (var id = 0; id < WorldMap.Players; id++) Assert.Equal([WorldMap.BorderOf(id).From], Enumerable.Range(0, WorldMap.Regions).Where(r => regions[r].Players[id].Present));
        Assert.All(regions, r => Assert.Equal(200, r.Creatures.Count));
        // Each neighbour knows the way back.
        for (var r = 0; r < WorldMap.Regions; r++)
        {
            var b = regions[r].Scenario.Borders!;
            if (b.East >= 0) Assert.Equal(r, regions[b.East].Scenario.Borders!.West);
            if (b.South >= 0) Assert.Equal(r, regions[b.South].Scenario.Borders!.North);
        }
        Assert.Equal(12, WorldMap.AllBorders.Count);
    }

    [Fact]
    public void ARegionThatStartsAgainReplaysAndAddsUp()
    {
        var before = new Regions.Region(Content.Set, Scenario.Make("battle"), 2); OfflineRun.Play(before, 2, 200);
        var records = new PlayerRecord(); var saved = before.Players.Select(p => new Arrival(p.Id, records.Write(p, before.Updates))).ToList();
        var log = new ActionLog(); var after = new Regions.Region(Content.Set, Scenario.Make("battle"), 2, log: log, empty: true);
        Assert.All(after.Players, p => Assert.False(p.Present));
        after.Update([], saved);
        Assert.Equal(before.Players.Select(p => p.Life.XpEarned), after.Players.Select(p => p.Life.XpEarned));
        OfflineRun.Play(after, 9, 200);
        Assert.Equal(after.Fingerprint(), LogCheck.Replay(Content.Set, after.Scenario, 2, new OpenField(2), log.Read(), after.Updates, empty: true).Fingerprint());
        Assert.Empty(LogCheck.Recount(new Regions.Region(Content.Set, after.Scenario, 2, empty: true), after, log.Read()));
    }

    [Fact]
    public void PlayersEvolveAndTheLogStillAddsUp()
    {
        var scenario = Scenario.Make("battle") with { NearEvolution = true }; var log = new ActionLog(); var region = new Regions.Region(Content.Set, scenario, 1, log: log);
        Assert.All(region.Players, p => Assert.False(LifeEngine.AtGate(p.Life)));
        OfflineRun.Play(region, 1, 60 * Scenario.UpdatesPerSecond);
        Assert.InRange(region.Totals.Evolutions, 10, region.Players.Count); Assert.Equal(region.Totals.Evolutions, region.Players.Sum(p => p.Life.Stage - 1));
        Assert.Equal(region.Fingerprint(), LogCheck.Replay(Content.Set, scenario, 1, new OpenField(1), log.Read(), region.Updates).Fingerprint());
        Assert.Empty(LogCheck.Recount(new Regions.Region(Content.Set, scenario, 1), region, log.Read()));
    }

    [Fact]
    public void PlannedGainsComeAtThePlannedRate()
    {
        var scenario = Scenario.Make("battle") with { PlannedGains = new GainRates(240, 120, 0, 60) }; var log = new ActionLog(); var region = new Regions.Region(Content.Set, scenario, 1, log: log);
        const int seconds = 60; var counts = new int[4]; var players = region.Players.Count;
        for (var u = 0; u < seconds * Scenario.UpdatesPerSecond; u++) { region.Update([]); foreach (var g in region.Gains) counts[(int)g.Kind - 1]++; }
        Assert.InRange(counts[0], players * 4 - 1, players * 4); Assert.InRange(counts[1], players * 2 - 1, players * 2); Assert.Equal(0, counts[2]); Assert.InRange(counts[3], players - 1, players);
        Assert.Equal(counts[3], region.Players.Sum(p => p.Deaths)); Assert.Equal(counts[1], region.Players.Sum(p => p.Life.Skills.Count));
        Assert.Empty(LogCheck.Recount(new Regions.Region(Content.Set, scenario, 1), region, log.Read()));
    }

    [Fact]
    public void PlannedEvolutionsComeWithTheNextAction()
    {
        var scenario = Scenario.Make("battle") with { PlannedGains = new GainRates(0, 0, 6, 0) }; var region = new Regions.Region(Content.Set, scenario, 1);
        OfflineRun.Play(region, 1, 60 * Scenario.UpdatesPerSecond);
        var planned = region.Players.Count * 6 / 60;
        Assert.InRange(region.Totals.Evolutions, planned * 0.7, planned);   // the last ones haven't acted yet
    }
}
