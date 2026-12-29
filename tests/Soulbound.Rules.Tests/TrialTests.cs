using Soulbound.Rules;
using Soulbound.Sim;

namespace Soulbound.Rules.Tests;

/// <summary>Rules under test (assumed.trials) and the switch for the peaceful tier rule: off by default, and doing what they say when on.</summary>
public class TrialTests
{
    private static List<LifeRecord> Play(string personality, int days, Action<GameConfig> change, int count = 12)
    {
        var content = ContentSet.Load(TestData.DataDir);   // a fresh copy, so no other test sees the change
        change(content.Config);
        var bots = BotFactory.Build(content, 5, count, onlyPersonality: personality);
        var sim = new Simulator(content, days);
        foreach (var b in bots) sim.Run(b);
        return bots.SelectMany(b => b.Lives).ToList();
    }

    private static void HitOnce(GameConfig c) => c.Spec.EnvironmentalDangers.UnpreparedRepeatMinutes = 0;

    [Fact]
    public void ShippedConfigHasEveryTrialOff()
    {
        var t = TestData.Config.Assumed.Trials;
        Assert.False(t.WorkTierCoversWords); Assert.Equal(0, t.LethalHazardShare); Assert.Equal(0, t.PressOnChance); Assert.Equal(0, t.SuddenHazardsDodged); Assert.Equal(20, t.EliteReturnMinutes); Assert.Equal(40, t.ChampionReturnMinutes); Assert.False(t.SpiritsCastFree); Assert.False(t.SpiritsHaveNoAnchor);
        Assert.True(TestData.Spec.Affinity.PeacefulTierByWork);
    }

    [Fact]
    public void PassingEndsALifeOnceTheIdleHoursAreUpAndIsNotADeath()
    {
        var lives = Play("peaceful", 20, c => c.Assumed.Bots.PassAfterIdleHours = [5, 5]);
        var passed = lives.Where(l => l.End == LifeRecord.Passed).ToList();
        Assert.NotEmpty(passed);
        Assert.All(passed, l =>
        {
            Assert.False(l.Died); Assert.False(l.TurningEnded); Assert.Null(l.DeathImprint);
            Assert.True(l.PlayHours - l.StageHours.Where(h => !double.IsNaN(h)).Max() >= 5 - 1e-6);
        });
    }

    [Fact]
    public void WithoutTheShrineEndingNobodyPasses() => Assert.DoesNotContain(Play("peaceful", 20, c => c.Assumed.Bots.PassAfterIdleHours = [0, 0]), l => l.End == LifeRecord.Passed);

    [Fact]
    public void LethalHazardsCanEndAPeacefulLife() => Assert.Contains(Play("peaceful", 40, c => c.Assumed.Trials.LethalHazardShare = 1), l => l.Died && l.End == "died to hazard");

    [Fact]
    public void HazardsThatHitOnceDoNotKillABotThatRests() => Assert.DoesNotContain(Play("peaceful", 40, HitOnce), l => l.End == "died to hazard");

    [Fact]
    public void ALethalHazardShareStaysInsideItsDangerTiers() => Assert.DoesNotContain(Play("peaceful", 40, c => { HitOnce(c); c.Assumed.Trials.LethalHazardShare = 1; c.Assumed.Trials.LethalHazardMinTier = 6; }), l => l.End == "died to hazard");

    [Fact]
    public void ADodgedHazardHurtsNobodyAndOneThatCreepsInCannotBeDodged()
    {
        void Deadly(GameConfig c, double sudden) { c.Assumed.Trials.LethalHazardShare = 1; c.Assumed.Trials.LethalHazardMinTier = 1; c.Assumed.Trials.SuddenHazardsDodged = 1; c.Spec.Hazards.SuddenShare = sudden; }
        Assert.DoesNotContain(Play("peaceful", 40, c => Deadly(c, 1)), l => l.End == "died to hazard"); Assert.Contains(Play("peaceful", 40, c => Deadly(c, 0)), l => l.End == "died to hazard");
    }

    [Fact]
    public void LingeringHazardsCanEndAPeacefulLife() => Assert.Contains(Play("peaceful", 40, c => c.Spec.EnvironmentalDangers.UnpreparedRepeatMinutes = 5), l => l.End == "died to hazard");

    /// <summary>About one life in eight ends this way, so 60 bots: 12 can all come through by luck.</summary>
    [Fact]
    public void HazardsThatHitOnceCanKillABotThatNeverRests() => Assert.Contains(Play("peaceful", 40, c => { HitOnce(c); c.Assumed.Trials.PressOnChance = 1; c.Assumed.Trials.PressOnMinutes = 1e6; c.Assumed.Bots.PassAfterIdleHours = [0, 0]; }, 60), l => l.End == "died to hazard");

    [Fact]
    public void SwitchingThePeacefulTierRuleOffChangesPeacefulXp()
    {
        double Essence(bool byWork) => Play("peaceful", 5, c => c.Spec.Affinity.PeacefulTierByWork = byWork).Sum(l => l.Essence);
        Assert.NotEqual(Essence(true), Essence(false));
    }
}
