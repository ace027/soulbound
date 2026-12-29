using Soulbound.Sim;

namespace Soulbound.Rules.Tests;

/// <summary>In the simulator a spirit without Resonance disperses and comes back at its Anchor (Magic and Numbers tabs), instead of being dead.</summary>
public class SimulatorAnchorTests
{
    private static (Simulator Sim, BotAgent Bot) Living(string race, bool none = false)
    {
        var c = ContentSet.Load(TestData.DataDir); c.Config.Assumed.Trials.SpiritsHaveNoAnchor = none; c.Config.Assumed.Revival.AllyRevivalChance = 0;   // a fresh copy, so no other test sees the change
        var bot = BotFactory.Build(c, 5, 1, onlyPersonality: "fighter").Single(); var sim = new Simulator(c, 90); sim.StartLife(bot); bot.Life = LifeEngine.Create(c, c.Races[race], 0); bot.Region = "ashlands"; return (sim, bot);
    }

    [Fact]
    public void ASpiritComesBackAndTheThirdDayWithoutHarmMendsItsAnchor()
    {
        var (sim, bot) = Living("wisp"); var life = bot.Life; var day = TestData.Spec.Time.InGameDayRealMinutes; void Pass(double days) { life.ClockMinutes += days * day; bot.Clock += days * day; }
        life.Hp = 0; Assert.Equal(0, sim.Fall(bot, "hazard")); Assert.Same(life, bot.Life); Assert.Equal((1, "sunfields", "sunfields", day), (bot.DispersedThisLife, bot.Region, life.CurrentRegion, life.ClockMinutes)); Assert.Equal(0.5 * LifeEngine.Derive(life).MaxHp, life.Hp, 9);
        Pass(3); sim.Fall(bot, "hazard"); Assert.Same(life, bot.Life);   // whole again, so it holds once more
        Pass(2.9); sim.Fall(bot, "hazard"); Assert.NotSame(life, bot.Life); Assert.Equal((0, 0), (bot.DispersedThisLife, bot.RevivedTotal)); Assert.Equal("died to hazard", bot.Lives[^1].End);
    }

    [Fact]
    public void OthersDieAsBeforeAndSoDoSpiritsWithTheRuleOff()
    {
        foreach (var (race, off) in new[] { ("human", false), ("wisp", true) }) { var (sim, bot) = Living(race, off); var life = bot.Life; sim.Fall(bot, "hazard"); Assert.NotSame(life, bot.Life); Assert.Equal(0, bot.DispersedTotal); }
    }
}
