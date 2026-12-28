using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Numbers tab: defense affinity comes only from active blocking, base weight 1. A blow taken without blocking earns none.</summary>
public class DefenseAffinityTests
{
    private static LifeState After(int blocks, double damageTaken = 0, string race = "human", bool died = false)
    {
        var l = NewLife(race); var foe = Combat.MakeFoe(Content, Content.Creatures["dire_boar"], 1);
        var res = new FightResult { FinalHp = died ? 0 : l.Hp, DamageTaken = damageTaken, Died = died, Fled = !died };
        for (var i = 0; i < blocks; i++) res.Blocked.Add(foe);
        Encounters.Apply(Content, l, res, [foe], new FightOptions { Region = Content.Regions["sunfields"] }, 1, new Random(1));
        return l;
    }

    [Fact]
    public void ABlockEarnsWeightOneAndLessEachTimeItIsRepeated()
    {
        var novelty = 1 + Content.Races["human"].NoveltyBonus;
        Assert.Equal(1 * novelty, After(1).Lifetime["defense"], 9);
        Assert.Equal((1 + 1 / 2.0 + 1 / 3.0) * novelty, After(3).Lifetime["defense"], 9);
        Assert.Equal(3, After(3).Counter(Counters.BlocksMade));
    }

    [Fact]
    public void ABlockAlsoGrantsTheXpOfItsWeight() => Assert.True(After(1).XpEarned > After(0).XpEarned);

    [Fact]
    public void TakingBlowsEarnsNone() => Assert.False(After(0, damageTaken: 50).Lifetime.ContainsKey("defense"));

    [Fact]
    public void ADwarfWhoBlocksCanBecomeAShieldbearer()
    {
        var rule = Content.Races["dwarf"].Forms.Single(f => f.Id == "shieldbearer").Rule;
        Assert.True(LifeEngine.RuleHolds(After(5, race: "dwarf"), rule));
        Assert.False(LifeEngine.RuleHolds(After(0, race: "dwarf"), rule));
    }
}
