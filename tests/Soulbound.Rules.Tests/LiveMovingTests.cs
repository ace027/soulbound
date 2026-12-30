using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Stamina, falls and sneaking in a played life: when the rules of <see cref="Exertion"/>, <see cref="Falls"/> and <see cref="Stealth"/> apply, and what they do to a fight.</summary>
public class LiveMovingTests
{
    private sealed class Even : Random { public override double NextDouble() => 0.5; protected override double Sample() => 0.5; }

    private sealed class Set : Random { public double Rolls = 0.5; public override double NextDouble() => Rolls; }

    private static LiveCombat Start(string? birthright = null, params string[] skills) => Start(new Even(), birthright, skills);
    private static LiveCombat Start(Random luck, string? birthright = null, params string[] skills)
    {
        var life = NewLife(); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id }; life.CurrentRegion = "sunfields"; if (birthright is not null) life.Birthright = new BirthrightState { Id = birthright };
        var f = new LiveCombat(Content, life, Content.Regions["sunfields"], luck); life.Motes = f.MaxMotes; return f;
    }
    private static Foe Endless(string id = "dire_boar") => new() { Def = Content.Creatures[id], Level = 1, Lf = 1, Hp = 1e9, MaxHp = 1e9, Armor = 0 };
    private static double Full(LiveCombat f) => LifeEngine.Derive(f.Life).MaxHp;
    private static double Hits(LiveCombat f, Foe foe, double offFace = 0) { var swing = f.StartSwing()!; var damage = f.SwingLands(foe, offFace); f.Advance(swing.Seconds + 1e-9); return damage; }
    /// <summary>The player, 5 m in front of a creature that notices at 7.5 m.</summary>
    private static Awareness Near(LiveCombat f, Foe foe, double seconds, double meters = 5, double offFace = 0, bool still = false, bool hostile = true)
    {
        var now = Awareness.Calm; for (var t = 0.0; t < seconds - 1e-9; t += 0.1) { now = f.Watches(foe, 0.1, meters, 7.5, offFace, still, hostile); f.Advance(0.1); }
        return now;
    }

    /// <summary>Sprint in a fight until nothing is left. Its blows keep the fight going.</summary>
    private static double Tire(LiveCombat f, Foe foe) { f.Engage(foe); var ran = 0.0; while (ran < 30 && f.Sprint(0.1)) { ran += 0.1; f.FoeStrikes(foe, true); f.Life.Hp = Full(f); f.Advance(0.1); } return ran; }

    // ---- stamina ---------------------------------------------------------------------

    [Fact]
    public void SprintingIsFreeUntilSomethingFights()
    {
        var f = Start(); for (var i = 0; i < 600; i++) { Assert.True(f.Sprint(0.1)); f.Advance(0.1); }
        Assert.Equal(f.Effort.MostStamina, f.Effort.Stamina); Assert.Equal(60, f.Life.Counter(LiveCounters.SprintSeconds), 6);
        var foe = Endless(); f.Engage(foe); var ran = Tire(f, foe);
        Assert.Equal(10, ran, 6); Assert.True(f.Effort.Exhausted); Assert.True(f.InFight);
        var rest = 0.0; while (rest < 9 && !f.Sprint(0.1)) { rest += 0.1; f.Advance(0.1); }
        Assert.InRange(rest, 2.4, 2.7);   // a second to begin, and 30 at 20 a second
    }

    [Fact]
    public void NobodyHeldFastSprints()
    {
        var f = Start(); var foe = Endless(); f.Engage(foe); f.Suffer("bind", by: foe); Assert.False(f.Sprint(1)); Assert.Equal(100, f.Effort.Stamina);
    }

    [Fact]
    public void ARevivalBringsTheBreathBack()
    {
        var f = Start(); Tire(f, Endless()); f.Land(30); Assert.True(f.Fallen); f.Advance(5); Assert.True(f.Effort.Exhausted);
        Assert.True(f.Revive()); Assert.False(f.Effort.Exhausted); Assert.Equal(100, f.Effort.Stamina);
    }

    // ---- falls ------------------------------------------------------------------------

    [Theory]
    [InlineData(5, 0)]
    [InlineData(8, 0.3)]
    [InlineData(10, 0.5)]
    public void AFallCostsAShareOfHealth(double meters, double share)
    {
        var f = Start(); Assert.Equal(share * Full(f), f.Land(meters), 6); Assert.Equal((1 - share) * Full(f), f.Life.Hp, 6); Assert.False(f.InFight);
    }

    [Fact]
    public void AFallTheServerOrdersLeavesOneHealth()
    {
        var f = Start(); f.Land(30, kills: false); Assert.False(f.Fallen); Assert.Equal(1, f.Life.Hp, 6); Assert.Equal(0, f.Land(30, kills: false)); Assert.False(f.Fallen); f = Start(); Assert.Equal(f.Land(6), Start().Land(6, kills: false), 6);
    }

    [Fact]
    public void ADeadlyFallNamesNoKiller()
    {
        var f = Start(); f.Land(15); Assert.True(f.Fallen); Assert.Null(f.KilledBy); Assert.InRange(f.RevivalSecondsLeft, 3599, 3600); Assert.Equal(0, f.Land(15));
        f = Start(); f.Engage(Endless()); f.Land(15); var end = f.Advance(0.1); Assert.NotNull(end); Assert.True(f.Fallen); Assert.Null(f.KilledBy);
    }

    [Fact]
    public void BorrowedTimeCoversAFallToo()
    {
        var f = Start("borrowed_time"); f.Land(15); Assert.False(f.Fallen); Assert.True(f.Borrowing); for (var i = 0; i < 61; i++) f.Advance(1);
        Assert.True(f.Fallen); Assert.Null(f.KilledBy);
    }

    // ---- sneaking ----------------------------------------------------------------------

    [Fact]
    public void WhoeverWalksUprightIsNoticedAtOnce() { var f = Start(); var foe = Endless(); Assert.Equal(Awareness.Noticed, Near(f, foe, 0.1)); Assert.Equal(Awareness.Calm, Near(f, Endless(), 5, meters: 8)); }

    [Fact]
    public void OneThatGaveUpDoesNotFindThePlayerFromAfar() { var f = Start(); var foe = Endless(); f.Engage(foe); Assert.Equal(Awareness.Calm, f.Watches(foe, 0.1, 40, 7.5, 0, false, true)); Assert.Equal(Awareness.Noticed, f.Watches(foe, 0.1, 5, 7.5, 0, false, true)); }

    [Fact]
    public void WhoeverSneaksIsNoticedLaterAndNearer()
    {
        var f = Start(); var foe = Endless(); Assert.True(f.Sneak(true)); Assert.Equal(Awareness.Calm, Near(f, foe, 5));
        Assert.Equal(Awareness.Wary, Near(f, foe, 0.5, meters: 3)); Assert.Equal(Awareness.Calm, Near(f, foe, 0.1)); Assert.Equal(Awareness.Wary, Near(f, foe, 0.9, meters: 3)); Assert.Equal(Awareness.Noticed, Near(f, foe, 0.2, meters: 3));
        f.Forgets(foe); Assert.Equal(Awareness.Calm, Near(f, foe, 5, meters: 3, offFace: 180));   // behind it
    }

    [Fact]
    public void ABlowOutOfHidingIsCriticalOnce()
    {
        var f = Start(); var foe = Endless(); f.Sneak(true); Near(f, foe, 1); Assert.True(f.Unaware(foe));
        var first = Hits(f, foe); Assert.True(f.CriticalBlow); Assert.False(f.Sneaking); Assert.False(f.Sneak(true)); f.Advance(2);
        var second = Hits(f, foe); Assert.False(f.CriticalBlow); Assert.Equal(1.5, first / second, 6);
    }

    [Fact]
    public void TheLastStepOfABlowWarnsNobodyInTime()
    {
        var f = Start(); var foe = Endless(); f.Sneak(true); Near(f, foe, 1); f.StartSwing(); f.Advance(0.2); Assert.Equal(Awareness.Wary, f.Watches(foe, 0.2, 1.6, 7.5, 180, false, true)); f.SwingLands(foe); Assert.True(f.CriticalBlow);
    }

    [Fact]
    public void OnlyThoseWhoHideStrikeFromHiding()
    {
        // calm, but the player walks upright: an arrow from far off is no blow out of hiding
        var f = Start(); var foe = Endless(); Near(f, foe, 1, meters: 12); Assert.False(f.Unaware(foe)); Hits(f, foe); Assert.False(f.CriticalBlow);
        // wary
        f = Start(); foe = Endless(); f.Sneak(true); Assert.Equal(Awareness.Wary, Near(f, foe, 0.5, meters: 3)); Hits(f, foe); Assert.False(f.CriticalBlow);
        // it came by itself, as when its pack was struck
        f = Start(); foe = Endless(); f.Sneak(true); Near(f, foe, 1); f.Engage(foe); Hits(f, foe); Assert.False(f.CriticalBlow);
    }

    [Fact]
    public void TwoReasonsNeverMakeADoubleCritical()
    {
        double Strike(bool sneaks) { var f = Start((string?)null, "backstab"); var foe = Endless(); if (sneaks) f.Sneak(true); Near(f, foe, 0.5, 5, 180); f.FillWill(); Assert.Equal(SkillUse.Started, f.StartSkill("backstab", [foe])); var damage = f.TechniqueLands(foe, 180); Assert.True(f.CurrentTechnique!.Critical); return damage; }
        Assert.Equal(Strike(false), Strike(true), 9);
    }

    [Fact]
    public void ABlowThatWentWideIsNoCriticalLater()
    {
        var luck = new Set(); var f = Start(luck); var foe = Endless(); f.Sneak(true); Near(f, foe, 1); f.Suffer("blind"); luck.Rolls = 0; f.StartSwing(); var damage = f.SwingLands(foe); f.Advance(3); luck.Rolls = 0.5;
        Assert.Equal(0, damage); Assert.True(Hits(f, foe) > 0); Assert.False(f.CriticalBlow);
    }

    [Fact]
    public void SprintingDodgingAndFallingEndIt()
    {
        var f = Start(); f.Sneak(true); f.Sprint(0.1); Assert.False(f.Sneaking); f.Sneak(true); f.StartDodge(); Assert.False(f.Sneaking); f.Advance(3); f.Sneak(true); f.Land(6); Assert.False(f.Sneaking);
    }

    [Fact]
    public void AMinuteAmongThreeIsStillAMinute()
    {
        var f = Start(); Foe[] three = [Endless(), Endless(), Endless()]; f.Sneak(true);
        for (var i = 0; i < 600; i++) { foreach (var foe in three) f.Watches(foe, 0.1, 5, 7.5, 0, false, true); f.Advance(0.1); }
        Assert.Equal(1, f.Life.Counter(LiveCounters.UnseenMinutes), 6); Near(f, three[0], 60); Assert.Equal(1, f.Life.Counter(LiveCounters.UnseenMinutes), 6);
        f.Sneak(true); Near(f, Endless(), 30, hostile: false); Assert.Equal(1, f.Life.Counter(LiveCounters.UnseenMinutes), 6);   // one that wouldn't mind
    }

    [Fact]
    public void TenUnseenMinutesTeachShadowMeld()
    {
        var f = Start(); IReadOnlyList<string> got = []; f.EarnedInPeace += s => got = s; f.Sneak(true); for (var i = 0; i < 9; i++) Near(f, Endless(), 60); Assert.Empty(got); Near(f, Endless(), 60); Near(f, Endless(), 2); Assert.Equal(["shadow_meld"], got);
    }

    [Fact]
    public void AnAmbusherGivesASignFirst()
    {
        var f = Start(); var mimic = Endless("mimic"); f.Engage(mimic); f.Advance(0.95); Assert.Null(f.FoeStrikes(mimic, true)); f.Advance(0.06); Assert.NotNull(f.FoeStrikes(mimic, true));
        f = Start((string?)null, "danger_sense"); f.Engage(mimic); f.Advance(1.9); Assert.Null(f.FoeStrikes(mimic, true)); f.Advance(0.2); Assert.NotNull(f.FoeStrikes(mimic, true));
    }

    /// <summary>What counts is that it was meant for the player, not that it hit.</summary>
    [Theory]
    [InlineData(null, 0)]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    public void AnAmbushCountsOnceTheBlowIsAimedAtThePlayer(bool? reaches, double count)
    {
        var f = Start(); var mimic = Endless("mimic"); f.Engage(mimic); f.Advance(1.1); if (reaches is { } hit) Assert.NotNull(f.FoeStrikes(mimic, hit)); for (var i = 0; i < 200 && f.InFight; i++) f.Advance(0.1);
        Assert.False(f.InFight); Assert.Equal(count, f.Life.Counter(Counters.Ambushes));
    }

    // ---- Shadow Meld ---------------------------------------------------------------------

    [Fact]
    public void ShadowMeldNeedsTheDarkAndPeace()
    {
        var f = Start((string?)null, "shadow_meld"); Assert.Contains("shadow_meld", f.SkillBar); Assert.True(f.TakesMotes("shadow_meld")); Assert.Equal(8, f.Price("shadow_meld"));
        Assert.Equal(SkillUse.TooBright, f.StartSkill("shadow_meld", [])); f.Dim = true; var motes = f.Life.Motes; Assert.Equal(SkillUse.Started, f.StartSkill("shadow_meld", [])); Assert.Equal(motes - 8, f.Life.Motes, 6); Assert.Equal(20, f.MeldSecondsLeft, 6);
        f.Dim = false; f.Advance(0.1); Assert.False(f.Melded);
        f.Dim = true; f.Advance(1); f.Life.Motes = f.MaxMotes; f.Engage(Endless()); Assert.Equal(SkillUse.InFight, f.StartSkill("shadow_meld", []));
        Assert.DoesNotContain("{", TechniqueCards.Text(Content, "shadow_meld")); Assert.Contains("20 seconds", TechniqueCards.Text(Content, "shadow_meld"));
    }

    [Fact]
    public void AMeldedBodyIsHiddenOnlyWhileStillOrSneaking()
    {
        LiveCombat Melded() { var f = Start((string?)null, "shadow_meld"); f.Dim = true; f.StartSkill("shadow_meld", []); f.Advance(0.5); return f; }
        var f = Melded(); var foe = Endless(); Assert.Equal(Awareness.Calm, Near(f, foe, 3, meters: 2, still: true)); Assert.True(f.Unaware(foe)); Hits(f, foe); Assert.True(f.CriticalBlow); Assert.False(f.Melded);
        f = Melded(); Assert.Equal(Awareness.Noticed, Near(f, Endless(), 0.1, meters: 2)); f = Melded(); f.Sneak(true); Assert.Equal(Awareness.Calm, Near(f, Endless(), 3, meters: 2));
        f = Melded(); f.Land(6); Assert.False(f.Melded); f = Melded(); f.Advance(20); Assert.False(f.Melded);
    }

    // ---- closing the game -------------------------------------------------------------------

    /// <summary>Whoever was forgotten before the game closed leaves no gap behind that later creatures fill in another order.</summary>
    [Fact]
    public void AClosedGameGoesOnWatchedByTheSameEyes()
    {
        var foes = Enumerable.Range(0, 4).Select(_ => Endless()).ToList(); var f = Start(); f.Sneak(true); foreach (var foe in foes.Take(3)) f.Watches(foe, 0.1, 5, 7.5, 0, false, true); f.Forgets(foes[0]);
        byte[] Saved(LiveCombat x, List<Foe> all) => Keeper.Save(Content, SavedGame.PlayFormat, k => { x.Keep(k); k.All(all, k.Who); });
        var g = new LiveCombat(Content, f.Life, f.Region, new Even()); var again = new List<Foe>(); Keeper.Load(Content, Saved(f, foes), SavedGame.PlayFormat, k => { g.Keep(k); k.All(again, k.Who); });
        f.Watches(foes[3], 0.1, 5, 7.5, 0, false, true); g.Watches(again[3], 0.1, 5, 7.5, 0, false, true); Assert.Equal(Saved(f, foes), Saved(g, again));
    }
}
