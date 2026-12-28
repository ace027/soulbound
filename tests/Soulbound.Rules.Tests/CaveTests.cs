using Soulbound.Rules;
using Soulbound.Sim;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Races tab: a Deep Delver has explored 20 caves. The caves are marked per region in regions.json.</summary>
public class CaveTests
{
    private static int CavesFound(LifeState l) => l.SitesFound.Sum(kv => Math.Min(kv.Value, Content.Regions[kv.Key].Caves));

    [Fact]
    public void OnlyTheFiveCavernRegionsHaveCaves()
    {
        var marked = Content.Regions.Values.Where(r => r.Caves > 0).ToDictionary(r => r.Id, r => r.Caves);
        Assert.Equal(["abyssal_hollow", "blackroot_depths", "crystal_warren", "gloamcaverns", "underdeep"], marked.Keys.Order(StringComparer.Ordinal));
        Assert.All(marked.Values, n => Assert.Equal(Content.Config.Assumed.World.DiscoverySitesPerRegion, n));
    }

    [Fact]
    public void TwentyCavesMakeADeepDelverAndOtherDiscoveriesDoNot()
    {
        var rule = Content.Races["dwarf"].Forms.Single(f => f.Id == "deep_delver").Rule;
        var l = NewLife("dwarf");
        l.Bump(Counters.Discoveries, 100); l.Bump(Counters.CavesExplored, 19);
        Assert.False(LifeEngine.RuleHolds(l, rule));
        l.Bump(Counters.CavesExplored);
        Assert.True(LifeEngine.RuleHolds(l, rule));
    }

    /// <summary>However often a bot comes back, the count never passes the cave sites it has found.</summary>
    [Fact]
    public void EachCaveCountsOncePerLife()
    {
        var bots = BotFactory.Build(Content, 5, 80); var sim = new Simulator(Content, 6);
        foreach (var bot in bots)
        {
            sim.Run(bot);
            Assert.Equal(CavesFound(bot.Life), bot.Life.Counter(Counters.CavesExplored));
        }
        Assert.Contains(bots, b => b.Life.Counter(Counters.CavesExplored) > 0);
    }
}
