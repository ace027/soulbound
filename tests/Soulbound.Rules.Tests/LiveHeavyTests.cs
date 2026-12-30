using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The heavy attack: drawn back, charged and let go. What it is worth, what it costs, what breaks it and what it teaches.</summary>
public class LiveHeavyTests
{
    private sealed class Even : Random { public override double NextDouble() => 0.5; protected override double Sample() => 0.5; }

    private static HeavyAttackAssumed Heavy => Config.Assumed.LiveCombat.Heavy;
    private static LiveCombat With(string? weapon = "sword", bool mirror = false, params string[] skills)
    {
        var life = NewLife(); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id }; life.CurrentRegion = "sunfields";
        life.Belongings = new Belongings { Main = weapon is null ? null : new Gear { Kind = weapon, Material = weapon is "bow" or "staff" or "wand" ? "oak" : weapon == "wraps" ? "leather" : "iron", Quality = "standard" } };
        return new LiveCombat(Content, life, Content.Regions["sunfields"], new Even()) { Shared = mirror ? new SharedFight { Mirror = true } : null };
    }
    private static Foe Endless(string id = "bandit") => new() { Def = Content.Creatures[id], Level = 1, Lf = 1, Hp = 1e9, MaxHp = 1e9, Armor = 10 };
    private static void Pass(LiveCombat f, double seconds) { for (var left = seconds; left > 1e-9; left -= 0.01) f.Advance(Math.Min(0.01, left)); }

    /// <summary>Hold for this share of a full charge, let go, land it and wait until the blow is over.</summary>
    private static (Swing Swing, double Damage) Blow(LiveCombat f, Foe foe, double charge)
    {
        Assert.Equal(SkillUse.Started, f.StartHeavy()); if (charge >= 1) while (f.HeavyCharge < 1) f.Advance(0.01); else Pass(f, charge * Heavy.ChargeSeconds * (f.Life.Belongings is null ? 1 : f.Weapon.Seconds));
        var swing = f.LetHeavyGo()!; var damage = swing.Shot ? f.ArrowLands(swing, foe) : f.SwingLands(foe); f.Advance(swing.Seconds + 1e-6); return (swing, damage);
    }

    // ---- what it is worth ----------------------------------------------------------

    [Theory]
    [InlineData("sword")] [InlineData("warhammer")] [InlineData("spear")] [InlineData("bow")] [InlineData("wraps")] [InlineData("staff")] [InlineData("wand")] [InlineData(null)]
    public void EveryWeaponHasOneAndItFollowsItsPaceAndPower(string? weapon)
    {
        var f = With(weapon); var foe = Endless(); var (quick, _) = Blow(f, foe, 0); f.Effort.Recover(); var (full, _) = Blow(f, foe, 1); var w = f.Weapon;
        Assert.Equal(w.Power * Heavy.Power, quick.Power, 6); Assert.Equal(w.Power * Heavy.ChargedPower, full.Power, 6); Assert.Equal(0, quick.Charge); Assert.Equal(1, full.Charge);
        Assert.Equal(Heavy.Seconds * w.Seconds, quick.Seconds, 6); Assert.Equal(quick.Seconds, full.Seconds, 6); Assert.Equal(Heavy.ChargeSeconds * w.Seconds, full.Drawn, 6);
        Assert.Equal(weapon != "bow", full.Staggers); Assert.False(quick.Staggers); Assert.Equal(weapon == "bow", full.Shot);
    }

    [Fact]
    public void ChargedOrNotItDealsAQuarterMoreThanLightsInTheSameTime()
    {
        var foe = Endless(); var f = With("spear"); var s = f.StartSwing()!; var perSecond = f.SwingLands(foe) / s.Seconds; f.Advance(s.Seconds + 1e-6);
        foreach (var charge in new[] { 0, 0.5, 1 }) { f.Effort.Recover(); var (swing, damage) = Blow(f, foe, charge); Assert.Equal(1.25, damage / (swing.Seconds + swing.Drawn) / perSecond, 2); }
    }

    [Fact]
    public void ItEarnsWillByTheTimeItTookAndNoMore()
    {
        var foe = Endless(); double PerSecond(bool heavy)
        {
            var f = With(); f.Engage(foe); var had = f.Will; if (heavy) { var (s, _) = Blow(f, foe, 1); return (f.Will - had) / (s.Seconds + s.Drawn); }
            var light = f.StartSwing()!; f.SwingLands(foe); return (f.Will - had) / light.Seconds;
        }
        Assert.Equal(PerSecond(false), PerSecond(true), 2);
    }

    [Fact]
    public void ItWearsTheWeaponByTheTimeItTook()
    {
        var foe = Endless(); double Worn(Action<LiveCombat> blow) { var f = With(); blow(f); return 1 - f.Life.Belongings!.Main!.Condition; }
        var light = Worn(f => { f.StartSwing(); f.SwingLands(foe); }) / Config.Assumed.LiveCombat.SwingSeconds[0]; Assert.Equal(light * (Heavy.Seconds + Heavy.ChargeSeconds), Worn(f => Blow(f, foe, 1)), 5);
    }

    [Fact]
    public void ItHurtsNobodyUntilItIsLetGoAndThenEachFoeOnce()
    {
        var f = With(); Foe a = Endless(), b = Endless(); f.StartHeavy(); Pass(f, 0.5); Assert.Equal(0, f.SwingLands(a)); Assert.Null(f.StartSwing()); Assert.Equal(SkillUse.Busy, f.StartHeavy());
        Assert.NotNull(f.LetHeavyGo()); Assert.Null(f.LetHeavyGo()); Assert.True(f.SwingLands(a) > 0); Assert.Equal(0, f.SwingLands(a)); Assert.True(f.SwingLands(b) > 0);
    }

    [Fact]
    public void ItCanBeHeldAsLongAsOneLikesAndTheChainBeginsAnewAfterIt()
    {
        var f = With(); var foe = Endless(); var s = f.StartSwing()!; f.Advance(s.Seconds + 1e-6); f.StartHeavy(); Pass(f, 20); Assert.True(f.HeavyHeld); Assert.Equal(1, f.HeavyCharge);
        var swing = f.LetHeavyGo()!; Assert.Equal(Heavy.ChargeSeconds, swing.Drawn, 6); f.SwingLands(foe); f.Advance(swing.Seconds + 1e-6); Assert.Equal(0, f.StartSwing()!.Step);
    }

    // ---- stamina -------------------------------------------------------------------

    [Fact]
    public void FourInARowTireTheBodyAndNothingComesBackWhileCharging()
    {
        var f = With(); var foe = Endless(); f.Engage(foe);
        for (var i = 1; i <= 4; i++) { Blow(f, foe, 1); Assert.Equal(100 - i * Heavy.Stamina, f.Effort.Stamina, 6); }
        Assert.True(f.Effort.Exhausted); Assert.Equal(SkillUse.OutOfBreath, f.StartHeavy()); Assert.False(f.Sprint(0.1)); Assert.NotNull(f.StartSwing());   // lights cost nothing
        Pass(f, 4); Assert.False(f.Effort.Exhausted); Assert.Equal(SkillUse.Started, f.StartHeavy());
    }

    [Fact]
    public void ItCostsNothingUntilItIsLetGo()
    {
        var f = With(); f.StartHeavy(); Pass(f, 1); f.LowerHeavy(); Assert.Equal(100, f.Effort.Stamina); Assert.Null(f.CurrentSwing); Assert.NotNull(f.StartSwing());
        Assert.False(f.Effort.Exhausted);
    }

    // ---- what ends a charge ----------------------------------------------------------

    [Fact]
    public void ABlowThatGetsThroughBreaksItAndOneThatMissesDoesNot()
    {
        var f = With(); var foe = Endless(); f.Engage(foe); f.StartHeavy(); while (f.Time < foe.NextAttack) f.Advance(0.01);
        Assert.Equal(BlowOutcome.Missed, f.FoeStrikes(foe, reaches: false)!.Value.Outcome); Assert.True(f.HeavyHeld);
        while (f.Time < foe.NextAttack) f.Advance(0.01); Assert.Equal(BlowOutcome.Hit, f.FoeStrikes(foe, reaches: true)!.Value.Outcome); Assert.False(f.HeavyHeld); Assert.Null(f.LetHeavyGo()); Assert.Equal(100, f.Effort.Stamina);
    }

    [Fact]
    public void WhateverElseTheBodyBeginsEndsIt()
    {
        void Ends(Action<LiveCombat> what, params string[] skills) { var f = With("sword", false, skills); f.Engage(Endless()); f.FillWill(); Assert.Equal(SkillUse.Started, f.StartHeavy()); Pass(f, 0.3); what(f); Assert.False(f.HeavyHeld); Assert.Null(f.LetHeavyGo()); Assert.Equal(100, f.Effort.Stamina); }
        Ends(f => Assert.True(f.StartDodge())); Ends(f => { f.RaiseGuard(); Assert.True(f.Guarding); }); Ends(f => f.Wade(true, false)); Ends(f => f.Suffer("stun")); Ends(f => f.Land(100));
        Ends(f => Assert.Equal(SkillUse.Started, f.StartSkill("power_strike", [f.Foes[0]])), "power_strike"); Ends(f => f.Land(8));
    }

    [Fact]
    public void ItCannotBeginWhereALightCannotEither()
    {
        var f = With(); f.StartSwing(); Assert.Equal(SkillUse.Busy, f.StartHeavy()); f = With(); f.StartDodge(); Assert.Equal(SkillUse.Busy, f.StartHeavy());
        f = With(); f.Engage(Endless()); f.Suffer("stun"); Assert.Equal(SkillUse.Busy, f.StartHeavy()); f = With(); f.Wade(true, false); Assert.Equal(SkillUse.InWater, f.StartHeavy());
    }

    // ---- what it does to a foe ---------------------------------------------------------

    [Fact]
    public void OnlyAFullChargeStaggersAndNobodyIsHeldForever()
    {
        var f = With(); var foe = Endless(); f.Engage(foe); Blow(f, foe, 0.95); Assert.False(f.SwingThrew || f.SwingWithstood);
        List<double> threw = []; for (var i = 0; i < 4; i++) { f.Effort.Recover(); Blow(f, foe, 1); threw.Add(f.SwingThrewFor); }
        Assert.Equal([1.2, 0.6, 0.3, 0], threw.Select(t => Math.Round(t, 6))); Assert.True(f.SwingWithstood);
    }

    [Theory]
    [InlineData("dire_boar", 2)] [InlineData("death_knight", 3)]
    public void ABruiserStandsFirmAsItDoesAgainstTheLastBlowOfAChain(string id, int every)
    {
        var f = With(); var foe = Endless(id); f.Engage(foe); List<bool> threw = []; for (var i = 0; i < every; i++) { f.Effort.Recover(); Blow(f, foe, 1); threw.Add(f.SwingThrew); }
        Assert.Equal(Enumerable.Range(1, every).Select(i => i == every), threw);
    }

    [Fact]
    public void ALightChainStaysAsItWas()
    {
        var f = With("warhammer"); var foe = Endless(); f.Engage(foe);
        for (var i = 0; i < 6; i++) { var s = f.StartSwing()!; f.SwingLands(foe); Assert.False(s.Heavy); Assert.Equal(i % 3 == 2, f.SwingThrew); if (f.SwingThrew) Assert.Equal(Config.Assumed.LiveCombat.StaggerSeconds, f.SwingThrewFor); f.Advance(s.Seconds + 1e-6); }
        Assert.Equal(0, foe.Ailing?.Controls ?? 0); f = With(); Assert.Equal([0, 0, 1], Enumerable.Range(0, 3).Select(_ => { var s = f.StartSwing()!; f.Advance(s.Seconds + 1e-6); return s.Bleeds; }));
    }

    // ---- what it teaches -----------------------------------------------------------------

    [Fact]
    public void OnlyHeavyAttacksCountTowardPowerStrike()
    {
        var f = With(); Foe a = Endless(), b = Endless("dire_boar"); for (var i = 0; i < 6; i++) { var s = f.StartSwing()!; f.SwingLands(a); f.Advance(s.Seconds + 1e-6); }
        Assert.Equal(0, f.Life.Counter(LiveCounters.HeavyHits)); f.StartHeavy(); var h = f.LetHeavyGo()!; f.SwingLands(a); f.SwingLands(b); f.Advance(h.Seconds + 1e-6); Blow(f, a, 1);
        Assert.Equal(3, f.Life.Counter(LiveCounters.HeavyHits)); Assert.Equal(2, f.Life.DistinctCount(LiveCounters.HeavyTargets));
    }

    // ---- on a shared server ------------------------------------------------------------

    [Fact]
    public void AServerCountsTheChargeItselfAndForgivesOnlyAHair()
    {
        double Charge(double held, bool says) { var f = With(); f.StartHeavy(); f.Advance(held); return f.LetHeavyGo(says)!.Charge; }
        Assert.Equal(1, Charge(0.97, true)); Assert.Equal(0.97, Charge(0.97, false), 6); Assert.Equal(0.5, Charge(0.5, true), 6); Assert.Equal(1, Charge(1.5, false));
    }

    [Fact]
    public void AChargeBegunAfterABlowLandedThereGoesOn()
    {
        var blow = new Blow(BlowOutcome.Hit, 3, false); var f = With(mirror: true); f.StartHeavy(); f.Advance(0.05); f.ShowBlow(blow, 0.1); Assert.True(f.HeavyHeld); f.ShowBlow(blow, 0.02); Assert.False(f.HeavyHeld);
    }

    [Fact]
    public void AChargeIsSavedAndGoesOn()
    {
        var f = With(); f.StartHeavy(); f.Advance(0.6); var saved = Keeper.Save(Content, SavedGame.PlayFormat, f.Keep); var g = With(); Keeper.Load(Content, saved, SavedGame.PlayFormat, g.Keep);
        Assert.True(g.HeavyHeld); Assert.Equal(f.HeavyCharge, g.HeavyCharge, 9); g.Advance(0.5); var s = g.LetHeavyGo()!; Assert.True(s.Staggers); saved = Keeper.Save(Content, SavedGame.PlayFormat, g.Keep);
        var h = With(); Keeper.Load(Content, saved, SavedGame.PlayFormat, h.Keep); Assert.Equal((s.Heavy, s.Held, s.Charge, s.Drawn, s.LandsAt, s.Power, s.Staggers), (h.CurrentSwing!.Heavy, h.CurrentSwing.Held, h.CurrentSwing.Charge, h.CurrentSwing.Drawn, h.CurrentSwing.LandsAt, h.CurrentSwing.Power, h.CurrentSwing.Staggers));
    }
}
