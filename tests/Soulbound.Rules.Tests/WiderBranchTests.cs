using Soulbound.Rules;
using Soulbound.Sim;
using Xunit;

namespace Soulbound.Rules.Tests;

/// <summary>Races tab, 2026-12-25: Enlightened takes exploration, Rootnet takes social, and Greater and Elder Slime can absorb plants, ores or objects instead of foes. Crystal Slime takes 100 ore or gems, or magic or a magic aspect.</summary>
public class WiderBranchTests
{
    private static List<Clause> RuleOf(string race, string form) => TestData.Content.Races[race].Forms.Single(f => f.Id == form).Rule!;

    private static bool HoldsWithTop(string race, string form, string tag)
    {
        var l = TestData.NewLife(race);
        l.Form[tag] = 10;
        return LifeEngine.RuleHolds(l, RuleOf(race, form));
    }

    [Theory]
    [InlineData("human", "enlightened", "mercy", true)]
    [InlineData("human", "enlightened", "meditation", true)]
    [InlineData("human", "enlightened", "exploration", true)]
    [InlineData("human", "enlightened", "combat", false)]
    [InlineData("slime", "crystal_slime", "magic", true)]
    [InlineData("slime", "crystal_slime", "fire", true)]
    [InlineData("slime", "crystal_slime", "null", true)]
    [InlineData("slime", "crystal_slime", "lightning", false)]   // a compound, not one of the eight aspects
    [InlineData("mycelium", "rootnet", "earth", true)]
    [InlineData("mycelium", "rootnet", "exploration", true)]
    [InlineData("mycelium", "rootnet", "social", true)]
    [InlineData("mycelium", "rootnet", "combat", false)]
    public void TheWiderAffinityBranches(string race, string form, string tag, bool expected) => Assert.Equal(expected, HoldsWithTop(race, form, tag));

    [Theory]
    [InlineData(50, 0, true)]
    [InlineData(0, 50, true)]
    [InlineData(49, 49, false)]   // the two ways do not add up
    public void GreaterSlimeTakesFoesOrKinds(int foes, int kinds, bool expected)
    {
        var l = TestData.NewLife("slime");
        l.Bump(Counters.Absorbs, foes);
        for (var i = 0; i < kinds; i++) LifeEngine.AbsorbMaterial(l, $"kind{i}", 1);
        Assert.Equal(expected, LifeEngine.RuleHolds(l, RuleOf("slime", "greater_slime")));
    }

    [Theory]
    [InlineData(10, 0, true)]
    [InlineData(0, 10, true)]
    [InlineData(9, 9, false)]
    public void ElderSlimeTakesEliteFoesOrRareMaterials(int elites, int rare, bool expected)
    {
        var l = TestData.NewLife("slime");
        l.Bump(Counters.EliteKills, elites);
        for (var i = 0; i < rare; i++) LifeEngine.AbsorbMaterial(l, "ore", TestData.Config.Assumed.World.RareMaterialMinTier);
        Assert.Equal(expected, LifeEngine.RuleHolds(l, RuleOf("slime", "elder_slime")));
    }

    [Theory]
    [InlineData(100, 0, true)]
    [InlineData(99, 50, false)]   // plants and objects are not ore
    public void CrystalSlimeTakesAHundredOreOrGems(int ore, int other, bool expected)
    {
        var l = TestData.NewLife("slime");
        for (var i = 0; i < ore; i++) LifeEngine.AbsorbMaterial(l, "ore", 1, ore: true);
        for (var i = 0; i < other; i++) LifeEngine.AbsorbMaterial(l, "herb", 1);
        Assert.Equal(expected, LifeEngine.RuleHolds(l, RuleOf("slime", "crystal_slime")));
    }

    [Fact]
    public void TheSocialPersonalityIsOnlyForDiagnosticBatches()
    {
        Assert.DoesNotContain(BotFactory.Build(TestData.Content, 1, 80), b => b.Personality == "social");
        Assert.All(BotFactory.Build(TestData.Content, 1, 80, onlyPersonality: "social"), b => Assert.Equal("social", b.Personality));
    }

    [Fact]
    public void ABatchOfOnePersonalityStillMakesAReport()
    {
        var bots = BotFactory.Build(TestData.Content, 1, 4, "slime", "social");
        foreach (var b in bots) new Simulator(TestData.Content, 2).Run(b);
        var run = new RunInfo(1, 4, 2, new() { ["social"] = 4 }, bots.GroupBy(b => b.Schedule).ToDictionary(g => g.Key, g => g.Count()));
        Assert.NotEmpty(ReportBuilder.Build(TestData.Content, run, bots).Markdown);
    }

    [Fact]
    public void TheSameKindCountsOnceAndCommonMaterialsAreNotRare()
    {
        var l = TestData.NewLife("slime");
        LifeEngine.AbsorbMaterial(l, "herb", 2); LifeEngine.AbsorbMaterial(l, "herb", 2);
        Assert.Equal(1, l.DistinctCount("materials"));
        Assert.Equal(0, l.Counter(Counters.RareMaterials));
    }

    [Fact]
    public void OnlySlimesAbsorbWhatTheyGather()
    {
        var l = TestData.NewLife("human");
        LifeEngine.AbsorbMaterial(l, "ore", 5);
        Assert.Equal(0, l.DistinctCount("materials"));
        Assert.Equal(0, l.Counter(Counters.RareMaterials));
    }

    [Fact]
    public void TheValidatorLooksInsideAnyOf()
    {
        var c = ContentSet.Load(TestData.DataDir);
        c.Races["slime"].Forms.Single(f => f.Id == "greater_slime").Rule![0].AnyOf![1].Distinct = "no_such_set";
        Assert.Contains(ContentValidator.Validate(c), e => e.Contains("no_such_set"));
    }

    [Fact]
    public void AFirstRaceBatchStartsEveryBotAsThatRaceAndChangesNothingElse()
    {
        var plain = BotFactory.Build(TestData.Content, 1, 20); var forced = BotFactory.Build(TestData.Content, 1, 20, "mycelium");
        Assert.Equal(plain.Select(b => (b.Personality, b.Schedule)), forced.Select(b => (b.Personality, b.Schedule)));
        new Simulator(TestData.Content, 1).Run(forced[0]);
        Assert.Equal("mycelium", forced[0].Lives[0].RaceId);
    }

    [Fact]
    public void AFirstLifeBatchStopsAfterOneLifeAndNotesItsXpAtEqualAges()
    {
        var bots = BotFactory.Build(TestData.Content, 3, 24, "slime");
        foreach (var b in bots) new Simulator(TestData.Content, 90, firstLifeHours: 13).Run(b);
        Assert.All(bots, b =>
        {
            var life = Assert.Single(b.Lives);
            Assert.True(life.XpAtHours[0] <= life.XpAtHours[1] && life.XpAtHours[1] <= life.XpAtHours[2]);
            if (life.TurningEnded) Assert.InRange(life.PlayHours, 13, 16); else Assert.True(life.PlayHours < 16);
        });
        Assert.Contains(bots, b => b.Lives[0].XpAtHours[0] < b.Lives[0].XpAtHours[1]);
    }

    [Fact]
    public void NotingXpDoesNotChangeHowALifePlays()
    {
        var full = BotFactory.Build(TestData.Content, 3, 12, "human"); var first = BotFactory.Build(TestData.Content, 3, 12, "human");
        foreach (var b in full) new Simulator(TestData.Content, 30).Run(b);
        foreach (var b in first) new Simulator(TestData.Content, 30, firstLifeHours: 12).Run(b);
        Assert.Equal(full.Select(b => b.Lives[0].XpAtHours[1]), first.Select(b => b.Lives[0].XpAtHours[1]));
    }

    [Fact]
    public void ASlimeThatNeverHuntsCanBecomeAGreaterSlime()
    {
        var content = ContentSet.Load(TestData.DataDir);
        content.Config.Assumed.Bots.PassAfterIdleHours = [0, 0];   // stay in the first life, so its counters can be read at the end
        var bot = new BotAgent { Id = 0, Personality = "peaceful", Schedule = "regular", HoursPerDay = 6, Rng = new Random(1), P = TestData.Config.Assumed.Bots.Personalities["peaceful"], ForceFirstRace = "slime" };
        new Simulator(content, 8).Run(bot);
        Assert.Equal(("slime", 1), (bot.Life.Race.Id, bot.Soul.Lives));   // still the first life, which the turning's end closed
        Assert.Equal("greater_slime", bot.TargetBranch);
        Assert.Equal(0, bot.Life.Counter(Counters.Kills));
        Assert.True(bot.Life.Stage >= 2);
    }
}
