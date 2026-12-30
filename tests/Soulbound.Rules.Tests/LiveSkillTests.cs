using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>The active skills used by hand: what they cost, what they do, and how they are earned in play.</summary>
public class LiveSkillTests
{
    private static LiveCombatAssumed Live => TestData.Config.Assumed.LiveCombat;
    private static LiveCombat Start(params string[] skills)
    {
        var life = TestData.NewLife(); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id };
        return new LiveCombat(TestData.Content, life, TestData.Content.Regions["sunfields"], new Random(3));
    }
    private static Foe Foe(string id = "dire_boar", double toughness = 1)
    {
        var foe = Combat.MakeFoe(TestData.Content, TestData.Content.Creatures[id], 1);
        return toughness == 1 ? foe : new Foe { Def = foe.Def, Level = 1, Lf = foe.Lf, Hp = foe.Hp * toughness, MaxHp = foe.MaxHp * toughness, Armor = foe.Armor };
    }

    /// <summary>Swing at a foe until there is this much Will.</summary>
    private static void BuildWill(LiveCombat f, Foe on, double will) { while (f.Will < will) { var s = f.StartSwing()!; f.SwingLands(on); f.Advance(s.Seconds + 1e-6); } }

    [Fact]
    public void TheBarHoldsUsableSkillsInTheOrderTheyWereEarned()
    {
        Assert.Empty(Start("parry", "stone_skin", "endurance").SkillBar);
        Assert.Equal(["battle_cry", "power_strike"], Start("parry", "battle_cry", "power_strike").SkillBar);
        Assert.Equal(SkillUse.NotKnown, Start().StartSkill("power_strike", [Foe()]));
        Assert.Equal(SkillUse.NotKnown, Start("parry").StartSkill("parry", [Foe()]));
    }

    [Fact]
    public void PowerStrikeCostsTheFormulasWillAndNothingWithoutATarget()
    {
        var f = Start("power_strike"); var boar = Foe(toughness: 100); f.Engage(boar);
        Assert.Equal(11.6, f.WillCost("power_strike"), 9);
        Assert.Equal(SkillUse.NotEnoughWill, f.StartSkill("power_strike", [boar]));
        BuildWill(f, boar, 12); var before = f.Will;
        Assert.Equal(SkillUse.NoTarget, f.StartSkill("power_strike", [])); Assert.Equal(before, f.Will);
        Assert.Equal(SkillUse.Started, f.StartSkill("power_strike", [boar])); Assert.Equal(before - 11.6, f.Will, 9);
        Assert.Null(f.StartSwing()); Assert.Equal(SkillUse.Busy, f.StartSkill("power_strike", [boar]));
        Assert.Equal(TestData.Config.Assumed.Combat.PlayerAttackIntervalSeconds, f.CurrentTechnique!.Seconds);
    }

    [Fact]
    public void PowerStrikeHitsOnceAsHardAsItsPowerSaysAndStaggers()
    {
        double total = 0; const int strikes = 300;
        for (var i = 0; i < strikes; i++)
        {
            var life = TestData.NewLife(); life.Skills["power_strike"] = new SkillState { Id = "power_strike" };
            var f = new LiveCombat(TestData.Content, life, TestData.Content.Regions["sunfields"], new Random(i)); var boar = Foe(toughness: 100); f.Engage(boar);
            BuildWill(f, boar, 12); f.StartSkill("power_strike", [boar]); f.Advance(0.5);
            total += f.TechniqueLands(boar); Assert.Equal(0, f.TechniqueLands(boar));
            Assert.True(boar.NextAttack >= f.Time + Live.StaggerSeconds - 1e-9); Assert.Null(f.FoeStrikes(boar, true));
        }
        var expected = Formulas.Damage(TestData.Spec.Combat, 8, 1, Formulas.Mitigation(TestData.Spec.Combat, 10, 1));
        Assert.InRange(total / strikes / expected, 0.98, 1.02);
    }

    /// <summary>One Power Strike. Returns for how long it threw the foe.</summary>
    private static double Throws(LiveCombat f, Foe foe)
    {
        f.Life.Hp = LifeEngine.Derive(f.Life).MaxHp; f.FillWill(); foe.NextAttack = f.Time; Assert.Equal(SkillUse.Started, f.StartSkill("power_strike", [foe])); f.Advance(0.4); foe.NextAttack = f.Time; Assert.True(f.TechniqueLands(foe) > 0);
        Assert.Equal(f.StrikeThrew, foe.NextAttack - f.Time, 6); var threw = f.StrikeThrew; f.Advance(f.CurrentTechnique!.Seconds); return threw;
    }

    [Fact]
    public void EveryFurtherStaggerHoldsShorterUntilNoneDoes()
    {
        var f = Start("power_strike"); var boar = Foe(toughness: 1000); f.Engage(boar); var whole = Live.StaggerSeconds;
        Assert.Equal([whole, whole / 2, whole / 4, 0, 0], Enumerable.Range(0, 5).Select(_ => Math.Round(Throws(f, boar), 9)));
        var other = Foe(toughness: 1000); f.Engage(other); Assert.Equal(whole, Throws(f, other), 9);   // each foe has its own timer
        while (f.Time < boar.Ailing!.ControlEnds + TestData.Spec.Status.ControlClearsSeconds - 2) { f.StartSwing(); f.SwingLands(boar); f.Advance(0.05); }
        f.Advance(1); Assert.Equal(0, Throws(f, boar)); Assert.Equal(whole, Throws(f, boar), 9);   // one that did nothing doesn't start the wait over
    }

    [Fact]
    public void StaggersAndStunsShareOneTimer()
    {
        var f = Start("power_strike"); var boar = Foe(toughness: 1000); f.Engage(boar); Assert.True(f.Inflict(boar, "stun")); f.Advance(1.1); Assert.Equal(Live.StaggerSeconds / 2, Throws(f, boar), 9);
        f.Engage(boar); Assert.True(f.Inflict(boar, "stun")); Assert.Equal(TestData.Spec.Status.Effects["stun"].Seconds / 4, f.HelplessFor(boar), 6); f.Advance(0.5); Assert.Equal(0, Throws(f, boar)); Assert.False(f.Inflict(boar, "fear"));
    }

    /// <summary>What is earned by a guard at the right moment always works, and takes nothing from the skills.</summary>
    [Fact]
    public void AParryIsNoControl()
    {
        var f = Start("parry", "power_strike"); var boar = Foe(toughness: 1000); f.Engage(boar);
        for (var i = 0; i < 6; i++) { f.Advance(3); boar.NextAttack = f.Time; f.RaiseGuard(); f.Advance(0.05); var blow = f.FoeStrikes(boar, true)!.Value; f.LowerGuard(); Assert.True(blow.Staggers, $"{i}: {blow.Outcome}"); }
        Assert.Equal(0, boar.Ailing?.Controls ?? 0); f.Advance(1); Assert.Equal(Live.StaggerSeconds, Throws(f, boar), 9);
    }

    [Fact]
    public void AFoeThatFallsOrGivesUpIsNotThrown()
    {
        var f = Start("power_strike"); var boar = Foe(toughness: 0.001); f.Engage(boar); f.FillWill(); f.StartSkill("power_strike", [boar]); f.Advance(0.4); Assert.True(f.TechniqueLands(boar) > 0); Assert.False(boar.Alive); Assert.Equal(0, f.StrikeThrew);
    }

    /// <summary>The review's condition: striking with everything there is can't keep a strong foe from ever striking back.</summary>
    [Theory]
    [InlineData("knight")]
    [InlineData("slayer")]
    [InlineData("rune_guardian")]
    public void StaggersCannotBeChained(string id)
    {
        var f = Start("power_strike", "battle_cry"); var foe = Foe(id, 100); f.Engage(foe); int blows = 0, strikes = 0; double quiet = 0, longest = 0;
        for (var t = 0.0; t < 120; t += 1 / 60.0)
        {
            f.Life.Hp = LifeEngine.Derive(f.Life).MaxHp;   // only the rhythm matters here; blows taken feed Will, which helps the player most
            if (f.StartSkill("power_strike", [foe]) == SkillUse.Started) strikes++; else f.StartSwing();
            if (f.CurrentTechnique is not null) f.TechniqueLands(foe); else f.SwingLands(foe);
            if (f.FoeStrikes(foe, true) is not null) { blows++; quiet = 0; } else longest = Math.Max(longest, quiet += 1 / 60.0);
            f.Advance(1 / 60.0);
        }
        Assert.True(strikes > 10, $"{strikes} strikes"); Assert.True(blows > 30, $"{blows} blows"); Assert.True(longest < 4, $"{longest} s without a blow");
    }

    [Fact]
    public void ABattleCryShakesOnlyThoseFightingAndRenewsItself()
    {
        var f = Start("battle_cry"); Foe near = Foe(toughness: 100), late = Foe(toughness: 100), resting = Foe(); f.Engage(near); f.Engage(late); BuildWill(f, near, 13);
        Assert.Equal(SkillUse.NoTarget, f.StartSkill("battle_cry", [resting])); Assert.Equal(2, f.Foes.Count);
        var before = f.Will; Assert.Equal(SkillUse.Started, f.StartSkill("battle_cry", [near, resting])); Assert.Equal(before - 6, f.Will, 9);
        Assert.True(f.Shaken(near)); Assert.False(f.Shaken(late)); Assert.False(f.Shaken(resting)); Assert.Equal(2, f.Foes.Count);
        f.Advance(3); BuildWill(f, near, 6); var left = f.CrySecondsLeft; Assert.True(left < 5.01);
        Assert.Equal(SkillUse.Started, f.StartSkill("battle_cry", [near, late])); Assert.Equal(Live.BattleCryLastsSeconds, f.CrySecondsLeft, 9);
        f.Advance(Live.BattleCryLastsSeconds + 0.01); Assert.False(f.Shaken(near)); Assert.Equal(0, f.CrySecondsLeft);
    }

    [Fact]
    public void ACryChangesWhatBothSidesDealByTheTestValues()
    {
        // The same rolls with and without the cry, so the only difference is the cry.
        (double Dealt, double Taken) Trade(bool cry)
        {
            var life = TestData.NewLife(); life.Skills["battle_cry"] = new SkillState { Id = "battle_cry" };
            var f = new LiveCombat(TestData.Content, life, TestData.Content.Regions["sunfields"], new Random(5)); var boar = Foe(toughness: 100); f.Engage(boar); BuildWill(f, boar, 6);
            if (cry) f.StartSkill("battle_cry", [boar]);
            f.Advance(Live.BattleCrySeconds + 0.01); f.StartSwing(); var dealt = f.SwingLands(boar); f.Advance(1);
            return (dealt, f.FoeStrikes(boar, true)!.Value.Damage);
        }
        var plain = Trade(false); var roused = Trade(true);
        Assert.Equal(1.1, roused.Dealt / plain.Dealt, 6); Assert.Equal(0.8, roused.Taken / plain.Taken, 6);
    }

    [Fact]
    public void UsingASkillTeachesItOnceTheFightEnds()
    {
        var f = Start("power_strike"); var boar = Foe(); f.Engage(boar); BuildWill(f, boar, 12); f.StartSkill("power_strike", [boar]); f.TechniqueLands(boar);
        Assert.Equal(1, f.Life.Skills["power_strike"].UsesSingle);
        EncounterSummary? end = null; for (var i = 0; i < 600 && end is null; i++) { f.StartSwing(); f.SwingLands(boar); end = f.Advance(0.1); }
        Assert.NotNull(end); Assert.True(f.Life.Skills["power_strike"].Points > 0);
    }

    [Fact]
    public void HeavyAttacksThatLandCountOnceForEachFoeAndEarnPowerStrike()
    {
        var f = Start(); var skill = TestData.Content.Skills["power_strike"]; Foe a = Foe(toughness: 1000), b = Foe("bandit", 1000);
        for (var i = 0; i < 3; i++) { var s = f.StartSwing()!; f.SwingLands(a); f.SwingLands(b); f.Advance(s.Seconds + 1e-6); }   // no blow of a chain is a heavy one
        f.StartHeavy(); var heavy = f.LetHeavyGo()!; f.SwingLands(a); f.SwingLands(a); f.SwingLands(b); f.Advance(heavy.Seconds + 1e-6);
        Assert.Equal(2, f.Life.Counter(LiveCounters.HeavyHits)); Assert.Equal(2, f.Life.DistinctCount(LiveCounters.HeavyTargets));
        Assert.Equal((2, 50), f.Toward(skill));
        f.Life.Counters[LiveCounters.HeavyHits] = 50; Assert.Equal((2, 5), f.Toward(skill)); Assert.False(LifeEngine.RuleHolds(f.Life, skill.Unlock, skill));
        foreach (var id in new[] { "goblin_raider", "mimic", "wisp_swarm" }) f.Life.AddDistinct(LiveCounters.HeavyTargets, id);
        Assert.Contains("power_strike", LifeEngine.CheckUnlocks(f.Life));
    }

    [Fact]
    public void ASimulatedLifeNeverSeesTheNewCounters()
    {
        var life = TestData.NewLife(); var boar = Foe();
        var result = Combat.Fight(TestData.Content, life, [boar], new FightOptions { Region = TestData.Content.Regions["sunfields"] }, new Random(1));
        Encounters.Apply(TestData.Content, life, result, [boar], new FightOptions { Region = TestData.Content.Regions["sunfields"] }, 1, new Random(1));
        Assert.Equal(0, life.Counter(LiveCounters.HeavyHits)); Assert.Equal(0, life.DistinctCount(LiveCounters.HeavyTargets));
    }

    /// <summary>The player is shown their progress as it happens: before the fight ends the count already reads what will be banked.</summary>
    [Theory]
    [InlineData("stone_skin", "dire_boar", 500)]       // damage taken
    [InlineData("battle_cry", "bandit", 10)]           // two foes at once
    [InlineData("danger_sense", "mimic", 10)]          // an ambusher
    [InlineData("parry", "dire_boar", 50)]             // blocks
    public void ProgressMovesDuringTheFight(string skill, string foe, double need)
    {
        var f = Start(); var def = TestData.Content.Skills[skill]; Foe a = Foe(foe, 1000), b = Foe(foe, 1000);
        Assert.Equal((0, need), f.Toward(def));
        f.Engage(a); f.Engage(b); f.Advance(2); if (skill == "parry") f.RaiseGuard(); f.Advance(1); f.FoeStrikes(a, true);
        var during = f.Toward(def); Assert.True(during.Have > 0); Assert.True(f.InFight);
        var counter = def.Unlock![0].Counter!; Assert.Equal(0, f.Life.Counter(counter));   // nothing is banked yet
        EncounterSummary? end = null; for (var i = 0; i < 200 && end is null; i++) end = f.Advance(0.1);
        Assert.NotNull(end); Assert.Equal(during, f.Toward(def)); Assert.Equal(during.Have, f.Life.Counter(counter));
    }

    [Fact]
    public void KillsAndNewKindsShowBeforeTheFightEndsAndNeverTwice()
    {
        var f = new LiveCombat(TestData.Content, TestData.NewLife("slime"), TestData.Content.Regions["sunfields"], new Random(3));
        SkillDef devourer = TestData.Content.Skills["devourer"], strike = TestData.Content.Skills["power_strike"]; Foe weak = Foe("bandit", 0.01), other = Foe(toughness: 1000);
        f.Engage(weak); f.Engage(other); f.StartSwing(); f.SwingLands(weak);
        Assert.False(weak.Alive); Assert.True(f.InFight); Assert.Equal(0, f.Life.Counter(Counters.Absorbs));
        Assert.Equal((1, 50), f.Toward(devourer)); Assert.Equal((1, 50), f.Toward(strike));
        f.Life.Counters[Counters.Kills] = 60; Assert.Equal((1, 5), f.Toward(strike));   // now the kinds are behind
        f.Life.AddDistinct("species", "bandit"); Assert.Equal((1, 5), f.Toward(strike));   // a kind met before adds nothing
        while (f.InFight) f.Advance(0.1);
        Assert.Equal((1, 50), f.Toward(devourer)); Assert.Equal(1, f.Life.Counter(Counters.Absorbs));
    }

    [Fact]
    public void TheNearestSkillsComeFirstAndOnlyAFew()
    {
        var f = Start("parry"); Assert.Empty(f.NearlyEarned(3)); var l = f.Life;
        l.Counters[Counters.DamageTaken] = 250; l.Counters[Counters.Ambushes] = 9; l.Counters[Counters.NearDeathFights] = 2; l.Counters[Counters.TerrorFoesFaced] = 7; l.Counters[Counters.BlocksMade] = 49; l.Counters[Counters.RangedHits] = 5;
        Assert.Equal(["danger_sense", "fear_resistance", "stone_skin"], f.NearlyEarned(3).Select(n => n.Skill.Id));
        Assert.Equal(["danger_sense", "fear_resistance", "stone_skin", "endurance"], f.NearlyEarned(9).Select(n => n.Skill.Id));   // parry is owned, and ranged hits are under a tenth
    }

    /// <summary>A Slime heals from what it absorbs once the fight is over. If it fell in that fight, it stays fallen.</summary>
    [Fact]
    public void AbsorbingNeverRaisesTheFallen()
    {
        var f = new LiveCombat(TestData.Content, TestData.NewLife("slime"), TestData.Content.Regions["sunfields"], new Random(3)); Foe weak = Foe("bandit", 0.01), strong = Foe();
        f.Engage(weak); f.Engage(strong); f.StartSwing(); f.SwingLands(weak); Assert.False(weak.Alive); f.Advance(3); f.Life.Hp = 1;
        f.FoeStrikes(strong, true); Assert.True(f.Fallen); var end = f.Advance(0.1);
        Assert.Equal(1, end!.Kills); Assert.True(f.Fallen); Assert.True(f.RevivalSecondsLeft > 0);
    }
}
