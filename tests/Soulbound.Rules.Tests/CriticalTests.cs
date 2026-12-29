using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Critical hits by chance: how often, how hard, whose, and that nothing else falls differently because of them.</summary>
public class CriticalTests
{
    private sealed class Even : Random { public override double NextDouble() => 0.5; protected override double Sample() => 0.5; }
    private sealed class Fixed(double roll) : Random { public int Rolls; public override double NextDouble() { Rolls++; return roll; } }

    private static LiveCombat Start(SavedLuck? dice, params string[] skills)
    {
        var life = NewLife(); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id }; life.CurrentRegion = "sunfields"; return new LiveCombat(Content, life, Content.Regions["sunfields"], new Even(), dice);
    }
    private static Foe Endless() => new() { Def = Content.Creatures["dire_boar"], Level = 1, Lf = 1, Hp = 1e9, MaxHp = 1e9, Armor = 0 };
    private static double Hits(LiveCombat f, Foe foe, double offFace = 0) { var swing = f.StartSwing()!; var damage = f.SwingLands(foe, offFace); f.Advance(swing.Seconds + 1e-9); f.Advance(3); return damage; }   // a rest, so it is always the first swing of the chain

    [Fact]
    public void OneBlowInTwentyIsHalfAgainAsHardAndTheAverageStays()
    {
        var plain = Hits(Start(null), Endless()); var f = Start(new SavedLuck(5)); var foe = Endless(); var sum = 0.0; var criticals = 0; const int blows = 40000;
        for (var i = 0; i < blows; i++)
        {
            var damage = Hits(f, foe); sum += damage; if (f.CriticalBlow) criticals++;
            Assert.Equal(plain * (f.CriticalBlow ? 1.5 : 1) / 1.025, damage, 6);
        }
        Assert.InRange(criticals / (double)blows, 0.047, 0.053); Assert.InRange(sum / blows / plain, 0.998, 1.002);
    }

    [Fact]
    public void ASureCriticalHitKeepsItsFullWorthAndNeverRolls()
    {
        double Backstab(SavedLuck? dice) { var f = Start(dice, "backstab"); var foe = Endless(); f.Engage(foe); f.FillWill(); Assert.Equal(SkillUse.Started, f.StartSkill("backstab", [foe])); var damage = f.TechniqueLands(foe, 180); Assert.True(f.CriticalBlow); return damage; }
        var dice = new SavedLuck(1); Assert.Equal(Backstab(null), Backstab(dice), 9); Assert.Equal(1UL, dice.State);
        double Hidden(SavedLuck? luck) { var f = Start(luck); var foe = Endless(); f.Sneak(true); f.Watches(foe, 0.1, 5, 7.5, 180, false, true); var damage = Hits(f, foe); Assert.True(f.CriticalBlow); return damage; }
        Assert.Equal(Hidden(null), Hidden(dice), 9); Assert.Equal(1UL, dice.State);
    }

    [Fact]
    public void BleedingBurningAndCreaturesNeverRoll()
    {
        var dice = new SavedLuck(1); var f = Start(dice); var foe = Endless(); f.Engage(foe); f.Inflict(foe, "bleed", 5); f.Inflict(foe, "burn", 5); f.FoeStrikes(foe, true); f.Advance(5); Assert.True(foe.Hp < 1e9); Assert.Equal(1UL, dice.State);
    }

    [Fact]
    public void TheDiceAreSavedWithTheFight()
    {
        var f = Start(new SavedLuck(9)); for (var i = 0; i < 7; i++) Hits(f, Endless());
        var g = Start(new SavedLuck(0)); Keeper.Load(Content, Keeper.Save(Content, SavedGame.PlayFormat, f.Keep), SavedGame.PlayFormat, g.Keep);
        for (var i = 0; i < 100; i++) Assert.Equal(Hits(f, Endless()), Hits(g, Endless()));
    }

    /// <summary>The simulator's fight, with one blow per roll and nothing else changed.</summary>
    [Fact]
    public void InTheSimulatorOnlyThePlayersBlowsRollAndNothingElseFallsDifferently()
    {
        FightResult Fight(Random? dice) { var life = NewLife(); return Combat.Fight(Content, life, [new Foe { Def = Content.Creatures["dire_boar"], Level = 1, Lf = 1, Hp = 1e9, MaxHp = 1e9, Armor = 0 }], new FightOptions { Region = Content.Regions["sunfields"], CriticalDice = dice, FleeBelowHp = 0 }, new Random(3)); }
        var none = new Fixed(0.5); var all = new Fixed(0.01); var (plain, never, always) = (Fight(null), Fight(none), Fight(all));
        Assert.True(none.Rolls > 3); Assert.Equal(none.Rolls, all.Rolls); Assert.Equal(plain.DamageTaken, always.DamageTaken); Assert.Equal(plain.Seconds, always.Seconds);
        Assert.Equal(plain.PlayerDamage / 1.025, never.PlayerDamage, 6); Assert.Equal(plain.PlayerDamage * 1.5 / 1.025, always.PlayerDamage, 6);
    }

    [Fact]
    public void BetweenPlayersTheSameRuleHolds()
    {
        LifeState Life() { var l = NewLife(); l.CurrentRegion = "sunfields"; return l; }
        double Seconds(Random? dice) => Enumerable.Range(0, 200).Average(i => Pvp.Fight(Content, new DuelSide { Life = Life() }, new DuelSide { Life = Life() }, new Random(i), dice).Seconds);
        Assert.True(Seconds(new Fixed(0.01)) < Seconds(null)); Assert.True(Seconds(new Fixed(0.5)) > Seconds(null));
    }
}
