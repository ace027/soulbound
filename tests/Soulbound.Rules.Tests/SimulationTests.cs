using Soulbound.Rules;
using Soulbound.Sim;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

public class SimulationTests
{
    private static string RunReport(int seed, int bots, int days)
    {
        var list = BotFactory.Build(Content, seed, bots);
        var sim = new Simulator(Content, days);
        foreach (var b in list) sim.Run(b);
        var run = new RunInfo(seed, bots, days, list.GroupBy(b => b.Personality).ToDictionary(g => g.Key, g => g.Count()), list.GroupBy(b => b.Schedule).ToDictionary(g => g.Key, g => g.Count()));
        return ReportBuilder.Build(Content, run, list).Markdown;
    }

    [Fact]
    public void TheSameSeedReplaysTheSameReportExactly() => Assert.Equal(RunReport(5, 12, 6), RunReport(5, 12, 6));

    [Fact]
    public void WatchingWhenBirthrightsAwakenChangesNoLifeAndRepeatsExactly()
    {
        var file = Path.GetTempFileName(); File.WriteAllText(file, "{\"momentum\": {\"deedsPerFight\": [0.5], \"usesPerFight\": [1]}}");
        try
        {
            var told = Awakenings.Report(Content, file, 2, 6, 12); Assert.Equal(told, Awakenings.Report(Content, file, 2, 6, 12)); Assert.Equal(Awakenings.Playable(Content).Length, told.Split('\n').Count(l => l.StartsWith("| ")) - 1);
            var watch = new Awakenings(Content, [], 1); var seen = new Simulator(Content, 6) { Onlooker = watch }; var alone = new Simulator(Content, 6); var a = BotFactory.Build(Content, 4, 6); var b = BotFactory.Build(Content, 4, 6); a.ForEach(seen.Run); b.ForEach(alone.Run);
            Assert.Equal(b.SelectMany(x => x.Lives).Select(l => (l.BotId, l.LifeLevel, l.Essence)), a.SelectMany(x => x.Lives).Select(l => (l.BotId, l.LifeLevel, l.Essence))); Assert.Equal(a.Sum(x => x.Lives.Count), watch.Seen.Count);
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void ADifferentSeedPlaysDifferently() => Assert.NotEqual(RunReport(5, 12, 6), RunReport(6, 12, 6));

    [Fact]
    public void ParallelAndSequentialRunsAgree()
    {
        var a = BotFactory.Build(Content, 3, 16); var b = BotFactory.Build(Content, 3, 16);
        var sim = new Simulator(Content, 5);
        foreach (var bot in a) sim.Run(bot);
        Parallel.ForEach(b, bot => sim.Run(bot));
        Assert.Equal(a.SelectMany(x => x.Lives).Select(l => (l.BotId, l.LifeLevel, l.Essence)), b.SelectMany(x => x.Lives).Select(l => (l.BotId, l.LifeLevel, l.Essence)));
    }

    [Fact]
    public void BotMixIsTheSpecSharesRenormalisedOverFivePersonalities()
    {
        var bots = BotFactory.Build(Content, 1, 160);
        Assert.Equal(50, bots.Count(b => b.Personality == "fighter"));
        Assert.Equal(30, bots.Count(b => b.Personality == "explorer"));
        Assert.Equal(30, bots.Count(b => b.Personality == "crafter"));
        Assert.Equal(20, bots.Count(b => b.Personality == "peaceful"));
        Assert.Equal(30, bots.Count(b => b.Personality == "casual"));
        Assert.All(bots.Where(b => b.Personality == "casual"), b => Assert.Equal(1.0, b.HoursPerDay));
    }

    [Fact]
    public void EveryBotPlaysEveryDayOfTheTurningWithinItsSchedule()
    {
        var bots = BotFactory.Build(Content, 2, 10); var sim = new Simulator(Content, 4);
        foreach (var bot in bots) sim.Run(bot);
        foreach (var bot in bots)
        {
            var played = bot.Lives.Sum(l => l.PlayHours);
            Assert.InRange(played, 0.5 * bot.HoursPerDay * 4, 1.3 * bot.HoursPerDay * 4 + 1);
        }
    }

    [Fact]
    public void EveryLifeIsDistilledIncludingThoseStillAliveWhenTheTurningCloses()
    {
        var bots = BotFactory.Build(Content, 4, 12); var sim = new Simulator(Content, 6);
        foreach (var bot in bots) sim.Run(bot);
        foreach (var bot in bots)
        {
            Assert.Equal(bot.Lives.Count, bot.Soul.Lives);                    // one distillation per recorded life
            Assert.True(bot.Lives[^1].TurningEnded);                          // the last life ends with the turning
            Assert.All(bot.Lives.Take(bot.Lives.Count - 1), l => Assert.False(l.TurningEnded));
            Assert.Null(bot.Lives[^1].DeathImprint);                          // a peaceful passing earns none
            Assert.True(bot.Lives[^1].Essence > 0);
        }
    }

    [Fact]
    public void NoLifeEverPassesTheLevelCap()
    {
        var bots = BotFactory.Build(Content, 8, 12); var sim = new Simulator(Content, 30);
        foreach (var bot in bots) sim.Run(bot);
        Assert.All(bots.SelectMany(b => b.Lives), l => Assert.True(l.LifeLevel <= 124));
    }

    [Fact]
    public void EveryLifeRecordIsInternallyConsistent()
    {
        var bots = BotFactory.Build(Content, 4, 20); var sim = new Simulator(Content, 12);
        foreach (var bot in bots) sim.Run(bot);
        foreach (var life in bots.SelectMany(b => b.Lives))
        {
            Assert.InRange(life.MaxStage, 1, 7);
            Assert.True(life.LifeLevel >= 1);
            Assert.True(life.EndDay >= life.BornDay);
            for (var s = 2; s <= life.MaxStage; s++) Assert.False(double.IsNaN(life.StageHours[s]), $"stage {s} has no time");
            for (var s = 3; s <= life.MaxStage; s++) Assert.True(life.StageHours[s] >= life.StageHours[s - 1]);
        }
    }
}
