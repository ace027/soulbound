using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>The melee and defense skills only the played game has: for each, the deed that earns it and what it does. Then the rules all of them share.</summary>
public class LiveTechniqueTests
{
    private static ContentSet Content => TestData.Content;
    private static LiveCombat Start(params string[] skills) => Seeded(3, skills);
    private static LiveCombat Seeded(int seed, params string[] skills)
    {
        var life = TestData.NewLife(); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id };
        return new LiveCombat(Content, life, Content.Regions["sunfields"], new Random(seed));
    }
    private static Foe Endless(string id = "dire_boar", double armor = 0) => new() { Def = Content.Creatures[id], Level = 1, Lf = 1, Hp = 1e9, MaxHp = 1e9, Armor = armor };
    private static double Number(string skill, string name) => TestData.Config.Assumed.LiveTechniques.Skills[skill][name];
    private static double MaxHp(LiveCombat f) => LifeEngine.Derive(f.Life).MaxHp;
    private static void SetHp(LiveCombat f, double share) => f.Life.Hp = share * MaxHp(f);
    private static void Forget(LiveCombat f, string skill) => f.Life.Skills[skill].LastUsedMinute = f.Life.ClockMinutes - LifeEngine.DormancyMinutes(f.Life) - 1;
    private static void WaitForPeace(LiveCombat f) { for (var i = 0; i < 400 && f.InFight; i++) f.Advance(0.1); Assert.False(f.InFight); }

    /// <summary>Wait until this foe may strike, then let it.</summary>
    private static Blow Struck(LiveCombat f, Foe by, bool reaches = true, bool melee = true) { f.Engage(by); while (f.Time < by.NextAttack) f.Advance(0.05); return f.FoeStrikes(by, reaches, melee)!.Value; }
    private static Blow Blocked(LiveCombat f, Foe by, bool melee = true) { f.Engage(by); f.Advance(0.6); f.RaiseGuard(); var blow = Struck(f, by, melee: melee); Assert.True(blow.Outcome is BlowOutcome.Blocked or BlowOutcome.Parried); return blow; }
    private static double Land(LiveCombat f, Foe on) { var swing = f.StartSwing()!; var damage = f.SwingLands(on); f.Advance(swing.Seconds + 1e-6); return damage; }

    // ---- Counterblow -------------------------------------------------------------

    [Fact]
    public void ASwingRightAfterABlockCountsOnceForEachBlock()
    {
        var f = Start(); Foe a = Endless(), b = Endless(); f.Engage(b);
        double Count() => f.Life.Counter(LiveCounters.BlocksAnswered);
        Blocked(f, a); f.StartSwing(); f.SwingLands(a); f.SwingLands(b); Assert.Equal(1, Count());   // one block, however many it hits
        f.Advance(0.5); Land(f, a); Assert.Equal(1, Count());                                         // the next swing answers nothing
        Blocked(f, a); f.Advance(Number("counterblow", "windowSeconds") + 0.01); Land(f, a); Assert.Equal(1, Count());   // too late
        Blocked(f, a, melee: false); Land(f, a); Assert.Equal(1, Count());                             // a spell can't be answered
        Blocked(f, a); f.StartSwing(); f.Advance(1); Land(f, a); Assert.Equal(1, Count());            // it has to land
        f.Life.Counters[LiveCounters.BlocksAnswered] = 29; Blocked(f, a); Land(f, a); WaitForPeace(f);
        Assert.Contains("counterblow", f.Life.Skills.Keys);
    }

    [Fact]
    public void ACounterIsQuickWorthAFullAttackAndEarnsNoWill()
    {
        double plain = 0, counters = 0; const int rolls = 400;
        for (var i = 0; i < rolls; i++)
        {
            var f = Seeded(i, "counterblow"); var boar = Endless(); Blocked(f, boar); var will = f.Will;
            var swing = f.StartSwing()!; Assert.True(swing.Counter); Assert.Equal(Number("counterblow", "swingSeconds"), swing.Seconds); counters += f.SwingLands(boar);
            Assert.Equal(will, f.Will, 9); Assert.Equal(0, f.SwingLands(boar));
            f.Advance(2); swing = f.StartSwing()!; Assert.False(swing.Counter); plain += f.SwingLands(boar) / swing.Share;
        }
        Assert.InRange(counters / plain, 0.98, 1.02);
    }

    [Fact]
    public void CountersKeepTheirDistanceAndOnlyAnswerBlocks()
    {
        var f = Start("counterblow"); Foe a = Endless(), b = Endless(); Assert.False(f.StartSwing()!.Counter); f.Advance(1);
        // Two foes strike at once. The second block falls inside the gap, so the swing after it is an ordinary one.
        f.Engage(a); f.Engage(b); f.Advance(2); f.RaiseGuard(); f.FoeStrikes(a, true); Assert.True(f.StartSwing()!.Counter);
        f.Advance(Number("counterblow", "swingSeconds") + 0.01); f.RaiseGuard(); f.FoeStrikes(b, true); Assert.False(f.StartSwing()!.Counter);
    }

    [Fact]
    public void ACounterSetsOffNoOtherSkillAndIsNoHeavySwing()
    {
        var f = Start("counterblow"); f.Life.Birthright = new BirthrightState { Id = "momentum" }; var boar = Endless();
        for (var i = 0; i < 12; i++) { Blocked(f, boar); Assert.True(f.StartSwing()!.Counter); f.SwingLands(boar); }
        f.Advance(3); Assert.Equal(TestData.Config.Assumed.LiveCombat.SwingSeconds[0], f.StartSwing()!.Seconds, 9);   // Momentum never sped up
        Assert.Equal(0, f.Life.Counter(LiveCounters.HeavyHits));
    }

    // ---- Second Wind -------------------------------------------------------------

    [Fact]
    public void ComingBackFromAFoesBlowCountsAndIsEarnedWhileResting()
    {
        var f = Start(); var weak = Endless("bandit"); var told = new List<string>(); f.EarnedInPeace += told.AddRange; f.Life.Counters[LiveCounters.Recoveries] = 3;
        double Count() => f.Life.Counter(LiveCounters.Recoveries);
        SetHp(f, 0.05); f.Advance(0.01); SetHp(f, 1); f.Advance(0.1); Assert.Equal(3, Count());   // no foe did that
        void Gasp() { SetHp(f, 0.1); Struck(f, weak); Assert.True(!f.Fallen && f.Life.Hp < 0.1 * MaxHp(f)); }
        Gasp(); SetHp(f, 0.49); f.Advance(0.01); Assert.Equal(3, Count()); SetHp(f, 0.5); f.Advance(0.01); Assert.Equal(4, Count());
        SetHp(f, 1); f.Advance(0.1); Assert.Equal(4, Count());   // once for each time
        Gasp(); WaitForPeace(f); while (Count() < 5) f.Advance(0.5);
        Assert.Equal(["second_wind"], told); Assert.Contains("second_wind", f.Life.Skills.Keys);
    }

    [Fact]
    public void WhoeverFallsHasNotRecovered()
    {
        var f = Start(); var boar = Endless(); SetHp(f, 0.1); Struck(f, boar); f.Life.Hp = 0.001; Struck(f, boar); Assert.True(f.Fallen);
        f.Advance(0.1); Assert.True(f.Revive()); SetHp(f, 1); f.Advance(0.1); Assert.Equal(0, f.Life.Counter(LiveCounters.Recoveries));
    }

    [Fact]
    public void SecondWindHealsOnceInAFightAndAgainInTheNext()
    {
        var f = Start("second_wind"); var boar = Endless(); var stirred = 0; f.SkillStirred += id => { if (id == "second_wind") stirred++; };
        SetHp(f, 0.9); Struck(f, boar); Assert.Equal(0, stirred);
        SetHp(f, 0.25); var before = f.Life.Hp; var blow = Struck(f, boar); Assert.Equal(1, stirred); Assert.Equal(before - blow.Damage + 0.10 * MaxHp(f), f.Life.Hp, 6);
        SetHp(f, 0.25); Struck(f, boar); Assert.Equal(1, stirred);
        WaitForPeace(f); SetHp(f, 0.25); Struck(f, boar); Assert.Equal(2, stirred);
    }

    [Fact]
    public void TheBirthrightOfTheSameNameWinsAndTheTwoNeverStack()
    {
        var f = Start("second_wind"); f.Life.Birthright = new BirthrightState { Id = "second_wind" }; var boar = Endless(); var stirred = 0; f.SkillStirred += _ => stirred++;
        SetHp(f, 0.2); var before = f.Life.Hp; var blow = Struck(f, boar); Assert.Equal(before - blow.Damage + 0.10 * MaxHp(f), f.Life.Hp, 6);
        before = f.Life.Hp; blow = Struck(f, boar); Assert.Equal(before - blow.Damage, f.Life.Hp, 6); Assert.Equal(0, stirred);
    }

    // ---- Feint -------------------------------------------------------------------

    [Fact]
    public void BladesThatFindNothingCountOnceEach()
    {
        var f = Start(); var bandit = Endless("bandit"); double Count() => f.Life.Counter(LiveCounters.BlowsBaited);
        Assert.Equal(BlowOutcome.Missed, Struck(f, bandit, reaches: false).Outcome); Assert.Equal(1, Count());
        Assert.Null(f.FoeStrikes(bandit, false)); Assert.Equal(1, Count());   // the same swing can't be counted again
        while (f.Time < bandit.NextAttack) f.Advance(0.05); Assert.True(f.StartDodge()); Assert.Equal(BlowOutcome.PerfectDodge, f.FoeStrikes(bandit, true)!.Value.Outcome); Assert.Equal(2, Count());
        f.Advance(1); Struck(f, bandit, reaches: false, melee: false); Assert.Equal(2, Count());   // a spell isn't baited
        Struck(f, bandit); Blocked(f, bandit); Assert.Equal(2, Count());
        f.Life.Counters[LiveCounters.BlowsBaited] = 20; WaitForPeace(f); Assert.Contains("feint", f.Life.Skills.Keys);
    }

    [Fact]
    public void AFeintIgnoresArmorAndDoesNotStagger()
    {
        double bare = 0, armored = 0; const int rolls = 300;
        for (var i = 0; i < rolls; i++)
            foreach (var armor in new[] { 0, 100 })
            {
                var f = Seeded(i, "feint"); var foe = Endless(armor: armor); f.Engage(foe); f.FillWill(); var before = f.Will;
                Assert.Equal(SkillUse.Started, f.StartSkill("feint", [foe])); Assert.Equal(before - 10.2, f.Will, 9); Assert.Equal(0.9, f.CurrentTechnique!.Seconds);
                f.Advance(0.5); var next = foe.NextAttack; var dealt = f.TechniqueLands(foe); Assert.Equal(next, foe.NextAttack); if (armor == 0) bare += dealt; else armored += dealt;
            }
        Assert.Equal(1, armored / bare, 9); Assert.InRange(bare / rolls / Formulas.Damage(TestData.Spec.Combat, 6, 1, 0), 0.98, 1.02);
        Assert.False(Start().Staggers("feint")); Assert.True(Start().Staggers("power_strike")); Assert.False(Start().Staggers("ember_touch"));
    }

    // ---- Adrenaline ----------------------------------------------------------------

    [Fact]
    public void HitsCountOnlyWhileHealthIsLow()
    {
        var f = Start(); var foe = Endless(); double Count() => f.Life.Counter(LiveCounters.HitsNearDeath);
        SetHp(f, 0.25); Land(f, foe); Assert.Equal(0, Count()); SetHp(f, 0.24); Land(f, foe); Assert.Equal(1, Count());
        f.StartSwing(); SetHp(f, 0.24); Assert.Equal(1, Count());   // a swing that meets nothing
        f.Life.Counters[LiveCounters.HitsNearDeath] = 50; WaitForPeace(f); Assert.Contains("adrenaline", f.Life.Skills.Keys);
    }

    [Fact]
    public void AdrenalineQuickensStepAndSwingWhileHealthIsLow()
    {
        var f = Start("adrenaline"); var stirred = 0; f.SkillStirred += _ => stirred++; var usual = TestData.Config.Assumed.LiveCombat.SwingSeconds[0];
        f.Advance(0.1); Assert.Equal(1, f.MoveMultiplier); SetHp(f, 0.24); f.Advance(0.01); Assert.Equal(1.1, f.MoveMultiplier, 9); Assert.Equal(1, stirred);
        var swing = f.StartSwing()!; Assert.Equal(usual / 1.1, swing.Seconds, 9); Assert.Equal(usual, swing.Share, 9);   // quicker, and worth as much
        f.Advance(0.01); Assert.Equal(1, stirred); SetHp(f, 0.3); f.Advance(0.01); Assert.Equal(1, f.MoveMultiplier);
        var plain = Start(); SetHp(plain, 0.1); plain.Advance(0.01); Assert.Equal(1, plain.MoveMultiplier);
        SetHp(f, 0); f.Advance(0.01); Assert.Equal(1, f.MoveMultiplier);
    }

    // ---- Tactical Retreat ------------------------------------------------------------

    [Fact]
    public void OnlyALosingFightLeftAliveCountsAsEscaped()
    {
        double Escaped(double hp, bool struck, bool kill = false) { var f = Start(); var foe = Endless("bandit"); if (struck) Struck(f, foe); else f.Engage(foe); SetHp(f, hp); if (kill) { foe.Hp = 0.01; Land(f, foe); } WaitForPeace(f); return f.Life.Counter(LiveCounters.LosingFightsEscaped); }
        Assert.Equal(1, Escaped(0.34, true)); Assert.Equal(0, Escaped(0.35, true)); Assert.Equal(0, Escaped(0.34, false)); Assert.Equal(0, Escaped(0.34, true, kill: true));
        var fell = Start(); fell.Life.Hp = 0.01; Struck(fell, Endless()); fell.Advance(0.1); Assert.Equal(0, fell.Life.Counter(LiveCounters.LosingFightsEscaped));
        var f = Start(); f.Life.Counters[LiveCounters.LosingFightsEscaped] = 9; Struck(f, Endless("bandit")); SetHp(f, 0.3); WaitForPeace(f); Assert.Contains("tactical_retreat", f.Life.Skills.Keys);   // earned the moment the tenth is over
    }

    [Fact]
    public void ARetreatBreaksOffASwingAndNothingHitsForAMoment()
    {
        var f = Start("tactical_retreat"); var boar = Endless(); Assert.Equal(SkillUse.NoTarget, f.StartSkill("tactical_retreat", []));   // only in a fight
        f.Engage(boar); f.FillWill(); f.Advance(0.1); f.Advance(2); var will = f.Will; f.StartSwing(); Assert.Equal(SkillUse.Started, f.StartSkill("tactical_retreat", [])); Assert.Equal(will - 6, f.Will, 9); Assert.Null(f.CurrentSwing); Assert.Null(f.StartSwing());
        f.Advance(0.59); var hp = f.Life.Hp; Assert.Equal(BlowOutcome.Missed, f.FoeStrikes(boar, true)!.Value.Outcome); Assert.Equal(hp, f.Life.Hp); Assert.Equal(0, f.Life.Counter(LiveCounters.BlowsBaited));   // and it baits nothing
        will = f.Will; Assert.Equal(SkillUse.NotReady, f.StartSkill("tactical_retreat", [])); Assert.Equal(will, f.Will); Assert.Equal(BlowOutcome.Hit, Struck(f, boar).Outcome);
        while (f.RetreatReadyIn > 0) f.Advance(0.05); f.FillWill(); Assert.Equal(SkillUse.Started, f.StartSkill("tactical_retreat", []));
    }

    [Fact]
    public void ARetreatCannotBreakOffAStrike()
    {
        var f = Start("tactical_retreat", "power_strike"); var boar = Endless(); f.Engage(boar); f.FillWill(); Assert.Equal(SkillUse.Started, f.StartSkill("power_strike", [boar])); Assert.Equal(SkillUse.Busy, f.StartSkill("tactical_retreat", []));
    }

    // ---- Backstab ------------------------------------------------------------------

    [Fact]
    public void OnlyAKillFromTheBackThirdCounts()
    {
        double Kill(double from, bool strike = false)
        {
            var f = Start("feint"); var foe = Endless("bandit"); foe.Hp = 0.01; f.Engage(foe); f.FillWill();
            if (strike) { f.StartSkill("feint", [foe]); f.TechniqueLands(foe, from); } else { f.StartSwing(); f.SwingLands(foe, from); }
            return f.Life.Counter(LiveCounters.KillsFromBehind);
        }
        Assert.Equal(1, Kill(180)); Assert.Equal(1, Kill(120)); Assert.Equal(1, Kill(150, strike: true)); Assert.Equal(0, Kill(119)); Assert.Equal(0, Kill(0));
        var alive = Start(); alive.StartSwing(); alive.SwingLands(Endless(), 180); Assert.Equal(0, alive.Life.Counter(LiveCounters.KillsFromBehind));
        alive.Life.Counters[LiveCounters.KillsFromBehind] = 10; WaitForPeace(alive); Assert.Contains("backstab", alive.Life.Skills.Keys);
    }

    [Fact]
    public void ABackstabIsACriticalHitOnlyFromBehindAndNothingElseIs()
    {
        double Strike(string id, double from) { var f = Seeded(5, id); var foe = Endless(); f.Engage(foe); f.FillWill(); Assert.Equal(SkillUse.Started, f.StartSkill(id, [foe])); f.Advance(0.3); return f.TechniqueLands(foe, from); }
        Assert.Equal(1.5, Strike("backstab", 180) / Strike("backstab", 0), 9); Assert.Equal(1, Strike("feint", 180) / Strike("feint", 0), 9);
        Assert.True(Content.Skills["backstab"].Power * Number("backstab", "critical") <= 8); Assert.False(Start().Staggers("backstab")); Assert.Equal(9.5, Start("backstab").Price("backstab"), 9);
    }

    // ---- Unarmed Mastery and Berserker -------------------------------------------------

    private static LiveCombat Slime(params string[] skills) { var life = LifeEngine.Create(Content, Content.Races["slime"], 0); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id }; return new LiveCombat(Content, life, Content.Regions["sunfields"], new Random(3)); }

    [Fact]
    public void UnarmedMasteryIsForThoseWhoFightWithoutAWeapon()
    {
        LiveCombat with = Slime("unarmed_mastery"), without = Slime(); Assert.True(with.Unarmed); Assert.Equal(1.1, Land(with, Endless()) / Land(without, Endless()), 9);
        Assert.False(Start().Unarmed); Assert.Equal(1, Land(Start("unarmed_mastery"), Endless()) / Land(Start(), Endless()), 9);
        var foe = Endless("bandit"); foe.Hp = 0.01; Land(without, foe); Assert.Equal(1, without.Life.Counter(LiveCounters.UnarmedKills));
        var armed = Start(); foe = Endless("bandit"); foe.Hp = 0.01; Land(armed, foe); Assert.Equal(0, armed.Life.Counter(LiveCounters.UnarmedKills));
        without = Slime(); without.Life.Counters[LiveCounters.UnarmedKills] = 30; without.Engage(Endless()); WaitForPeace(without); Assert.Contains("unarmed_mastery", without.Life.Skills.Keys);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(0.5, 1)]
    [InlineData(0.25, 1.1)]
    [InlineData(0.05, 1.18)]
    public void BerserkerHitsHarderTheLowerItsHealth(double hp, double times)
    {
        LiveCombat with = Start("berserker"), without = Start(); SetHp(with, hp); SetHp(without, hp); Assert.Equal(times, Land(with, Endless()) / Land(without, Endless()), 9);
    }

    [Fact]
    public void KillsNearDeathTeachBerserkerWhateverDealtThem()
    {
        var f = Start(); void Kill(double hp) { var foe = Endless("bandit"); foe.Hp = 0.01; SetHp(f, hp); Land(f, foe); }
        Kill(0.25); Assert.Equal(0, f.Life.Counter(LiveCounters.KillsNearDeath)); Kill(0.24); Assert.Equal(1, f.Life.Counter(LiveCounters.KillsNearDeath));
        f.Life.Counters[LiveCounters.KillsNearDeath] = 30; f.Engage(Endless()); WaitForPeace(f); Assert.Contains("berserker", f.Life.Skills.Keys);
    }

    [Fact]
    public void SkillBonusesAddUpAndABattleCryMultiplies()
    {
        LiveCombat with = Slime("berserker", "unarmed_mastery", "battle_cry"), without = Slime(); var foe = Endless(); with.Engage(foe); with.FillWill(); SetHp(with, 0.25); SetHp(without, 0.25);
        Assert.Equal(SkillUse.Started, with.StartSkill("battle_cry", [foe])); with.Advance(1); without.Advance(1); SetHp(with, 0.25);
        Assert.Equal((1 + 0.1 + 0.1) * TestData.Config.Assumed.LiveCombat.BattleCryOwnDamage, Land(with, foe) / Land(without, Endless()), 9);
        // A spell is no blow by hand.
        double Touch(LiveCombat f) { f.Life.Skills["ember_touch"] = new SkillState { Id = "ember_touch" }; var on = Endless(); f.Engage(on); f.Life.Motes = 30; SetHp(f, 0.2); Assert.Equal(SkillUse.Started, f.StartSkill("ember_touch", [on])); return f.TechniqueLands(on); }
        Assert.Equal(1, Touch(Slime("berserker", "unarmed_mastery")) / Touch(Slime()), 9);
    }

    // ---- Gust Step -------------------------------------------------------------------

    [Fact]
    public void OnlyADodgeCountsAsDodging()
    {
        var f = Start("gust_step"); var bandit = Endless("bandit"); double Count() => f.Life.Counter(LiveCounters.AttacksDodged);
        void Dodge(bool melee) { f.Engage(bandit); while (f.Time < bandit.NextAttack) f.Advance(0.05); Assert.True(f.StartDodge()); Assert.Equal(BlowOutcome.PerfectDodge, f.FoeStrikes(bandit, true, melee)!.Value.Outcome); f.Advance(1); }
        Dodge(true); Dodge(false); Assert.Equal(2, Count()); Struck(f, bandit, reaches: false); Assert.Equal(2, Count());
        while (f.Time < bandit.NextAttack) f.Advance(0.05); f.Life.Motes = 30; Assert.Equal(SkillUse.Started, f.StartSkill("gust_step", [])); Assert.Equal(BlowOutcome.Hit, f.FoeStrikes(bandit, true)!.Value.Outcome); Assert.Equal(2, Count());   // it keeps nothing off, and teaches nothing
        var g = Start(); g.Life.Counters[LiveCounters.AttacksDodged] = 30; g.Engage(bandit); WaitForPeace(g); Assert.Contains("gust_step", g.Life.Skills.Keys);
    }

    [Fact]
    public void AGustStepCostsFourMotesAndWaitsLikeADodge()
    {
        var f = Start("gust_step"); var wait = TestData.Config.Assumed.LiveCombat.DodgeCooldownSeconds; f.Life.Motes = 10; Assert.Equal(4, f.Price("gust_step"));
        Assert.Equal(SkillUse.Started, f.StartSkill("gust_step", [])); Assert.Equal(6, f.Life.Motes, 9); Assert.Equal(6, f.LeapMeters("gust_step")); Assert.Equal(SkillUse.Busy, f.StartSkill("gust_step", []));
        f.Advance(wait - 0.05); Assert.Equal(SkillUse.NotReady, f.StartSkill("gust_step", [])); f.Advance(0.06); Assert.Equal(SkillUse.Started, f.StartSkill("gust_step", []));
        f.Advance(1); f.Life.Motes = 3.9; Assert.Equal(SkillUse.NotEnoughMotes, f.StartSkill("gust_step", [])); f.Life.Motes = 10; f.StartSwing(); Assert.Equal(SkillUse.Busy, f.StartSkill("gust_step", []));   // it breaks off nothing
    }

    // ---- Mana Shield -------------------------------------------------------------------

    /// <summary>The same blow, from the same seed, with the shield up and without it.</summary>
    private static (LiveCombat With, LiveCombat Without, Blow Shielded, Blow Bare) Shields(double motes, double hp = 1, bool guard = false, params string[] skills)
    {
        (LiveCombat, Blow) Take(bool up)
        {
            var f = Start(["mana_shield", .. skills]); var boar = Endless(); f.Engage(boar); f.Advance(0.5); f.Life.Motes = 30; if (up) Assert.Equal(SkillUse.Started, f.StartSkill("mana_shield", []));
            f.Advance(0.4); if (guard) { f.RaiseGuard(); f.Advance(0.3); } while (f.Time < boar.NextAttack) f.Advance(0.05); f.Life.Motes = motes; SetHp(f, hp); return (f, f.FoeStrikes(boar, true)!.Value);
        }
        var (a, shielded) = Take(true); var (b, bare) = Take(false); return (a, b, shielded, bare);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MotesTakeHalfOfWhatGetsThrough(bool guard)
    {
        var (f, bare, blow, plain) = Shields(30, guard: guard); Assert.Equal(plain.Outcome, blow.Outcome); Assert.True(plain.Damage > 1); Assert.Equal(plain.Damage / 2, blow.Damage, 9); Assert.Equal(MaxHp(f) - blow.Damage, f.Life.Hp, 9);
        Assert.Equal(30 - blow.Damage / (0.01 * MaxHp(f)), f.Life.Motes, 9); Assert.True(f.ShieldSecondsLeft > 0); Assert.True(f.Will < bare.Will);   // only what reaches health earns Will
    }

    [Fact]
    public void WithoutMotesTheShieldBreaksAndTheRestLands()
    {
        var (f, _, blow, plain) = Shields(1); Assert.Equal(0, f.Life.Motes); Assert.Equal(0, f.ShieldSecondsLeft); Assert.Equal(plain.Damage - 0.01 * MaxHp(f), blow.Damage, 9);
        (f, _, blow, plain) = Shields(0); Assert.Equal(plain.Damage, blow.Damage, 9); Assert.Equal(0, f.ShieldSecondsLeft);
        f = Start("mana_shield"); f.Life.Motes = 3.9; Assert.Equal(SkillUse.NotEnoughMotes, f.StartSkill("mana_shield", []));
    }

    [Fact]
    public void AShieldLastsItsTimeIsRenewedAndEndsWithAFall()
    {
        var f = Start("mana_shield"); f.Life.Motes = 30; f.StartSkill("mana_shield", []); Assert.Equal(26, f.Life.Motes, 9); Assert.Equal(8, f.ShieldSecondsLeft, 9); f.Advance(5); f.StartSkill("mana_shield", []); Assert.Equal(8, f.ShieldSecondsLeft, 9);
        f.Advance(8.01); Assert.Equal(0, f.ShieldSecondsLeft); f.Life.Motes = 30; f.StartSkill("mana_shield", []); f.Life.Hp = 0.1; Struck(f, Endless()); Assert.True(f.Fallen); Assert.Equal(0, f.ShieldSecondsLeft);
    }

    [Fact]
    public void SecondWindLooksAtTheHealthThatIsReallyLeft()
    {
        var hurt = Shields(30).Bare.Damage / MaxHp(Start()); var (f, bare, blow, plain) = Shields(30, 0.25 + hurt * 0.75, skills: "second_wind");
        Assert.Equal((0.25 + hurt * 0.75) * MaxHp(f) - blow.Damage, f.Life.Hp, 9); Assert.Equal((0.25 + hurt * 0.75 + 0.10) * MaxHp(f) - plain.Damage, bare.Life.Hp, 9);
    }

    [Fact]
    public void SpellsThatHurtTeachManaShield()
    {
        var f = Start(); var mage = Endless("bandit"); double Count() => f.Life.Counter(LiveCounters.SpellsTaken);
        Struck(f, mage); Assert.Equal(0, Count()); Struck(f, mage, melee: false); Assert.Equal(1, Count()); Struck(f, mage, reaches: false, melee: false); Assert.Equal(1, Count());
        f.Life.Hp = MaxHp(f); Blocked(f, mage, melee: false); Assert.InRange(Count(), 1, 2); f.Life.Counters[LiveCounters.SpellsTaken] = 30; WaitForPeace(f); Assert.Contains("mana_shield", f.Life.Skills.Keys);
    }

    // ---- the bar ---------------------------------------------------------------------

    private static readonly string[] Nine = ["power_strike", "battle_cry", "feint", "backstab", "tactical_retreat", "gust_step", "mana_shield", "ember_bolt", "tide_bolt"];

    [Fact]
    public void ThePlayerChoosesWhichEightAreOnTheBar()
    {
        var f = Start(Nine); Assert.Equal(Nine[..8], f.SkillBar); Assert.Equal(Nine, f.Usable);
        Assert.True(f.Arrange("tide_bolt", 0)); Assert.Equal("tide_bolt", f.SkillBar[0]); Assert.DoesNotContain("power_strike", f.SkillBar); Assert.Equal(8, f.SkillBar.Count); Assert.Equal(9, f.Usable.Count);
        Assert.True(f.Arrange("feint", 1)); Assert.Equal(["tide_bolt", "feint", "battle_cry"], f.SkillBar.Take(3)); Assert.False(f.Arrange("feint", 8)); Assert.False(f.Arrange("parry", 0)); Assert.False(f.Arrange("counterblow", 0));
        f.Life.Skills["radiant_bolt"] = new SkillState { Id = "radiant_bolt" }; Assert.Equal("radiant_bolt", f.Usable[^1]);   // what is earned later comes after
        f.Engage(Endless()); Assert.False(f.Arrange("feint", 0));
    }

    [Fact]
    public void ASpellBeingLearnedKeepsTheLastPlace()
    {
        var f = Start(Nine[..8]); Assert.True(f.Weave("radiant_bolt")); Assert.Equal(8, f.SkillBar.Count); Assert.Equal("radiant_bolt", f.SkillBar[7]); Assert.False(f.Arrange("feint", 7)); Assert.True(f.Arrange("ember_bolt", 0)); Assert.Equal("radiant_bolt", f.SkillBar[7]);
    }

    [Fact]
    public void TheBarIsSavedAndOlderSavesStillLoad()
    {
        var f = Start(Nine); f.Arrange("tide_bolt", 0); var bytes = new MemoryStream(); SavedLife.Write(f.Life, new BinaryWriter(bytes)); var saved = bytes.ToArray();
        LiveCombat Load(byte[] from) => new(Content, SavedLife.Read(Content, new BinaryReader(new MemoryStream(from))), f.Region, new Random(1)); Assert.Equal(f.SkillBar, Load(saved).SkillBar);
        f.Life.BarOrder.Clear(); bytes = new MemoryStream(); SavedLife.Write(f.Life, new BinaryWriter(bytes)); var old = bytes.ToArray()[..^4]; old[0] = 4; Assert.Equal(Nine[..8], Load(old).SkillBar);   // format 4 ended before the order
    }

    // ---- what all of them share ---------------------------------------------------

    public static IEnumerable<object[]> Skills => TestData.Config.Assumed.LiveTechniques.Skills.Keys.Where(id => id != "shadow_meld").Select(id => new object[] { id });   // that one the simulator knows too, so LiveMovingTests looks at it

    /// <summary>Each skill has a deed only a played fight counts, so the simulator can never earn it, and a card that says what it does here.</summary>
    [Theory]
    [MemberData(nameof(Skills))]
    public void EverySkillIsGameOnlyEarnedByADeedAndExplained(string id)
    {
        var skill = Content.Skills[id]; Assert.True(skill.GameOnly); Assert.DoesNotContain(skill, Content.SimulatedSkills); Assert.NotNull(skill.Number);
        if (skill.Unlock is null) Assert.Contains(Content.Skills.Values, s => s.GameOnly && s.Evolves.Any(e => e.To == id));   // it grows out of another
        else Assert.All(skill.Unlock, c => Assert.True(c.Owns is { } first ? Content.Skills[first].GameOnly : LiveCounters.All.Contains(c.Counter!) || c.Counter == Counters.TheftsUnseen, id));
        foreach (var field in new[] { "name", "effect", "unlock", "now" }) Assert.True(Content.Strings.ContainsKey($"skill.{id}.{field}"), $"{id} has no {field}");
        Assert.InRange(skill.Power ?? 0, 0, skill.Tier == "basic" ? 8 : 14); foreach (var bonus in new[] { "damage", "faster" }) Assert.InRange(TestData.Config.Assumed.LiveTechniques.Skills[id].GetValueOrDefault(bonus), 0, skill.Tier == "basic" ? 0.1 : 0.2);   // the tier's caps
        Assert.DoesNotContain('{', TechniqueCards.Text(Content, id)!);
        if (skill.Unlock is null) return; var f = Start(); foreach (var c in skill.Unlock) if (c.Owns is { } first) f.Life.Skills[first] = new SkillState { Id = first, LastUsedMinute = f.Life.ClockMinutes }; else f.Life.Counters[c.Counter!] = c.Gte!.Value - 1; Assert.Contains(f.NearlyEarned(99), n => n.Skill.Id == id);   // and it shows as nearly earned
    }

    [Fact]
    public void CardsShowTheNumbersInTheData()
    {
        Assert.Equal("Once per fight, when a blow leaves you below 25% health, you regain 10% of your full health.", TechniqueCards.Text(Content, "second_wind"));
        Assert.Contains("Costs 11 Will", TechniqueCards.Text(Content, "feint")); Assert.Null(TechniqueCards.Text(Content, "power_strike"));
    }

    /// <summary>A dormant passive does nothing when its moment comes, but that wakes it.</summary>
    [Fact]
    public void DormantPassivesSleepThroughOneMoment()
    {
        var f = Start("counterblow", "second_wind"); var boar = Endless(); f.Engage(boar);
        Forget(f, "counterblow"); Blocked(f, boar); Assert.False(f.StartSwing()!.Counter); f.Advance(1); Blocked(f, boar); Assert.True(f.StartSwing()!.Counter); f.Advance(1);
        var g = Start("adrenaline"); Forget(g, "adrenaline"); SetHp(g, 0.2); g.Advance(0.01); Assert.Equal(1, g.MoveMultiplier); SetHp(g, 1); g.Advance(0.01); SetHp(g, 0.2); g.Advance(0.01); Assert.Equal(1.1, g.MoveMultiplier, 9);
        LiveCombat h = Start("berserker"), plain = Start(); Forget(h, "berserker"); SetHp(h, 0.25); SetHp(plain, 0.25); Assert.Equal(1, Land(h, boar) / Land(plain, boar), 9); Assert.Equal(1.1, Land(h, boar) / Land(plain, boar), 9);
        h = Slime("unarmed_mastery"); plain = Slime(); Forget(h, "unarmed_mastery"); Assert.Equal(1, Land(h, boar) / Land(plain, boar), 9); Assert.Equal(1.1, Land(h, boar) / Land(plain, boar), 9);
        Forget(f, "second_wind"); SetHp(f, 0.2); var before = f.Life.Hp; var blow = Struck(f, boar); Assert.Equal(before - blow.Damage, f.Life.Hp, 6);
        SetHp(f, 0.2); before = f.Life.Hp; blow = Struck(f, boar); Assert.Equal(before - blow.Damage + 0.10 * MaxHp(f), f.Life.Hp, 6);
    }

    [Fact]
    public void ASimulatedFightCountsNoneOfTheseDeeds()
    {
        var life = TestData.NewLife(); var o = new FightOptions { Region = Content.Regions["sunfields"] };
        for (var i = 0; i < 20; i++) { var boar = Combat.MakeFoe(Content, Content.Creatures["dire_boar"], 1); Encounters.Apply(Content, life, Combat.Fight(Content, life, [boar], o, new Random(i)), [boar], o, 1, new Random(i)); life.Hp = LifeEngine.Derive(life).MaxHp; }
        Assert.True(life.Counter(Counters.BlocksMade) > 0); Assert.DoesNotContain(life.Counters.Keys, LiveCounters.All.Contains);
    }

    [Fact]
    public void UsesTeachMasteryOnceTheFightEnds()
    {
        var f = Start("counterblow", "second_wind"); var boar = Endless(); Blocked(f, boar); f.StartSwing(); f.SwingLands(boar); f.Advance(1); SetHp(f, 0.2); Struck(f, boar); WaitForPeace(f);
        Assert.True(f.Life.Skills["counterblow"].Points > 0); Assert.True(f.Life.Skills["second_wind"].Points > 0);
    }
}
