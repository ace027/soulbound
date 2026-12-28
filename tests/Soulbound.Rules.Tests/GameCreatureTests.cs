using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>The creatures and the dungeon only the played game has.</summary>
public class GameCreatureTests
{
    private static ContentSet Content => TestData.Content;
    private static LiveCombat Start() => new(Content, TestData.NewLife(), Content.Regions["sunfields"], new Random(1));
    private static Foe Endless(string id) => new() { Def = Content.Creatures[id], Level = 1, Lf = 1, Hp = 1e9, MaxHp = 1e9 };

    [Fact]
    public void TheGameFindsItsOwnCreaturesButTheSimulatorNeverMeetsThem()
    {
        foreach (var id in new[] { "bandit", "knight", "battlemage", "slayer", "mimic", "rune_guardian" })
        {
            Assert.True(Content.Creatures[id].GameOnly);
            Assert.DoesNotContain(Content.SimulatedCreatures, c => c.Id == id);
        }
        Assert.Equal(23, Content.SimulatedCreatures.Count());
        Assert.False(Content.Creatures["dire_boar"].GameOnly);
    }

    [Fact]
    public void ASlayerHuntsMonstersAndLeavesOthersAlone()
    {
        var slayer = Content.Creatures["slayer"];
        Assert.True(slayer.AttacksFirst(Content.Races["slime"]));
        Assert.False(slayer.AttacksFirst(Content.Races["human"]));
        Assert.False(Content.Creatures["battlemage"].AttacksFirst(Content.Races["slime"]));
        Assert.True(Content.Creatures["bandit"].AttacksFirst(Content.Races["human"]));
    }

    [Theory]
    [InlineData(20, 0)]
    [InlineData(30, 0.5)]
    [InlineData(60, 0.8)]
    [InlineData(100, 1)]
    public void ASwordHurtsASpiritByHowManifestedItIs(double manifestation, double share)
    {
        double Dealt(double at)
        {
            var f = Start(); var wisps = Endless("wisp_swarm"); wisps.Manifestation = at;
            f.StartSwing(); return f.SwingLands(wisps);
        }
        Assert.Equal(share, Dealt(manifestation) / Dealt(100), 6);
    }

    [Fact]
    public void ManifestationMovesAtTheSpecsPaceAndStopsAtItsTarget()
    {
        var f = Start(); var wisps = Endless("wisp_swarm"); wisps.Manifestation = 30;
        f.Manifest(wisps, 60, 1); Assert.Equal(50, wisps.Manifestation, 6);
        f.Manifest(wisps, 60, 1); Assert.Equal(60, wisps.Manifestation, 6);
        f.Manifest(wisps, 30, 0.5); Assert.Equal(50, wisps.Manifestation, 6);
    }

    [Fact]
    public void AGuardStopsSpellsButOnlyMeleeTeachesParry()
    {
        Blow Guarded(LiveCombat f, bool melee, double lead)
        {
            var foe = Endless("battlemage"); f.Engage(foe); f.Advance(foe.NextAttack - f.Time + 0.01 - lead);
            f.RaiseGuard(); f.Advance(lead);
            return f.FoeStrikes(foe, true, melee)!.Value;
        }
        var late = Start(); Assert.Equal(BlowOutcome.Blocked, Guarded(late, false, 0.6).Outcome); Assert.Equal(0, late.BlocksThisFight);
        var timed = Start(); var blow = Guarded(timed, false, 0.1); Assert.Equal((BlowOutcome.Parried, 0d), (blow.Outcome, blow.Damage)); Assert.Equal(0, timed.BlocksThisFight);
        var sword = Start(); Guarded(sword, true, 0.1); Assert.Equal(1, sword.BlocksThisFight);

        var skilled = Start(); skilled.Life.Skills["parry"] = new SkillState { Id = "parry" };
        Assert.False(Guarded(skilled, false, 0.1).Staggers);   // a bolt from across the field can't throw its caster off balance
    }

    [Fact]
    public void ADungeonRefillsOnceADayUntilItsCoreIsShattered()
    {
        var d = new WildDungeon(new LiveCreaturesAssumed { ChestCrystals = 1, CoreCrystals = 1 }, dayMinutes: 40);
        d.Cleared(1, 100);
        Assert.False(d.Refills(1, 2399, occupied: false));
        Assert.False(d.Refills(1, 2401, occupied: true));    // never around someone
        Assert.True(d.Refills(1, 2401, occupied: false));
        Assert.False(d.Refills(1, 2402, occupied: false));   // once
        d.Cleared(2, 2500);
        Assert.Equal(1, d.Shatter()); Assert.Equal(0, d.Shatter());
        Assert.True(d.Dark);
        Assert.False(d.Refills(2, 1e6, occupied: false));
    }

    [Fact]
    public void TheChestGivesItsCrystalOnce()
    {
        var d = new WildDungeon(new LiveCreaturesAssumed { ChestCrystals = 1 }, 40);
        Assert.Equal(1, d.OpenChest()); Assert.Equal(0, d.OpenChest()); Assert.Equal(1, d.Crystals);
    }

    [Fact]
    public void TheCoreWaitsForItsGuardian()
    {
        var d = new WildDungeon(new LiveCreaturesAssumed { CoreCrystals = 1 }, 40);
        Assert.Equal(0, d.Shatter(guarded: true)); Assert.False(d.Dark);
        Assert.Equal(1, d.Shatter(guarded: false)); Assert.False(d.CanShatter(guarded: false));
    }

    /// <summary>The guardian hits twice as hard as an Elite, and nobody else does. No single blow of it fells a level 6 life at full health.</summary>
    [Theory]
    [InlineData("human")]
    [InlineData("goblin")]
    [InlineData("slime")]
    public void TheGuardianHitsTwiceAsHardAndNeverFellsInOneBlow(string race)
    {
        (double Average, double Most) Blows(string id, int level)
        {
            var all = new List<double>();
            for (var i = 0; i < 400; i++)
            {
                var life = TestData.NewLife(race); LifeEngine.GainXp(life, Formulas.XpToReachFormLevel(TestData.Spec.Levels, 6) - life.FormXp); life.Hp = LifeEngine.Derive(life).MaxHp; Assert.Equal(6, life.LifeLevel);
                var f = new LiveCombat(Content, life, Content.Regions["sunfields"], new Random(i)); var foe = Combat.MakeFoe(Content, Content.Creatures[id], level); f.Engage(foe); f.Advance(2);
                all.Add(f.FoeStrikes(foe, true)!.Value.Damage / LifeEngine.Derive(life).MaxHp);
            }
            return (all.Average(), all.Max());
        }
        var guardian = Blows("rune_guardian", Content.Config.Assumed.LiveCreatures.GuardianLevel); var knight = Blows("knight", Content.Config.Assumed.LiveCreatures.GuardianLevel);
        Assert.Equal(2, guardian.Average / knight.Average, 6); Assert.InRange(guardian.Most, 0.01, 0.5);
    }
}
