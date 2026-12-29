using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>A spirit's spells cost as much Resonance as anyone else pays motes (Magic tab). In the simulator they were free until run 36.</summary>
public class SpiritCostTests
{
    private static readonly double Cost = Formulas.MoteCost(Spec, Config.Assumed, Content.Skills["ember_touch"].Power!.Value);
    private static ContentSet With(bool free) { var c = ContentSet.Load(DataDir); c.Config.Assumed.Trials.SpiritsCastFree = free; return c; }   // a fresh copy, so no other test sees the change
    private static LifeState Wisp(ContentSet c) { var l = LifeEngine.Create(c, c.Races["wisp"], 0); l.Skills["ember_touch"] = new SkillState { Id = "ember_touch" }; l.Hp = LifeEngine.Derive(l).MaxHp; return l; }

    [Fact]
    public void ASpiritPaysForEachSpellWithResonance()
    {
        (FightResult Res, LifeState Life) Fight(bool free)
        {
            var c = With(free); var l = Wisp(c);
            return (Combat.Fight(c, l, [Combat.MakeFoe(c, c.Creatures["dire_boar"], 1)], new FightOptions { Region = c.Regions["sunfields"], FleeBelowHp = 0 }, new Random(3)), l);
        }
        var (free, light) = Fight(true); var (paid, spent) = Fight(false); var casts = paid.SkillUses["ember_touch"];
        Assert.True(casts > 0); Assert.Equal(free.SkillUses["ember_touch"], casts); Assert.Equal(light.Hp - casts * Cost, spent.Hp, 6);
    }

    [Fact]
    public void ItCantSpendTheLastOfItAndABotStopsWhereItWouldRun()
    {
        var c = With(false); var power = c.Skills["ember_touch"].Power!.Value;
        Assert.False(Combat.SpiritPays(c, power, Cost, 90, 0)); Assert.True(Combat.SpiritPays(c, power, Cost + 0.1, 90, 0));
        Assert.False(Combat.SpiritPays(c, power, 18 + Cost, 90, 0.2)); Assert.True(Combat.SpiritPays(c, power, 18.1 + Cost, 90, 0.2));
        Assert.True(Combat.SpiritPays(c, power, Cost + 0.1, 90, 1));   // whoever only wants to get away
        Assert.True(Combat.SpiritPays(With(true), power, 0.1, 90, 0.2));
    }

    [Fact]
    public void ABotCountsTheCostWhenItJudgesAFight()
    {
        double Left(bool free, string race) { var c = With(free); var l = LifeEngine.Create(c, c.Races[race], 0); l.Skills["ember_touch"] = new SkillState { Id = "ember_touch" }; return Combat.PredictHpFraction(c, l, c.Creatures["dire_boar"], 1, 1); }
        Assert.True(Left(false, "wisp") < Left(true, "wisp")); Assert.Equal(Left(true, "human"), Left(false, "human"));
    }

    [Fact]
    public void BetweenPlayersItPaysToo()
    {
        double Left(bool free)
        {
            var c = With(free); var a = Wisp(c); var d = LifeEngine.Create(c, c.Races["human"], 0); a.LifeLevel = d.LifeLevel = 5; a.Hp = LifeEngine.Derive(a).MaxHp; d.Hp = LifeEngine.Derive(d).MaxHp;
            Pvp.Fight(c, new DuelSide { Life = a, FleeBelowHp = 0 }, new DuelSide { Life = d, WillNotHarm = true, FleeBelowHp = 0 }, new Random(4)); return a.Hp;
        }
        Assert.True(Left(false) < Left(true));
    }
}
