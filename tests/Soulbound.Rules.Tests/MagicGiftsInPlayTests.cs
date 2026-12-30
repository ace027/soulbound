namespace Soulbound.Rules.Tests;

/// <summary>Thrifty Weave, Backlash Ward, Leyline Child, Mote Sight and Spell Thief in the played game, from birth and awake.</summary>
public class MagicGiftsInPlayTests
{
    private static ContentSet Content => TestData.Content;
    private static LifeState Life(string? gift, bool awake = false, params string[] spells)
    {
        var l = TestData.NewLife(); l.CurrentRegion = "sunfields"; l.LifeLevel = 5; l.Belongings = new(); foreach (var s in spells) l.Skills[s] = new SkillState { Id = s };
        if (gift is not null) { l.Birthright = new BirthrightState { Id = gift }; if (awake) { l.Birthright.Points = 400; l.Birthright.Level = 10; l.GiftRecord.Awakened = true; } }
        l.Hp = LifeEngine.Derive(l).MaxHp; l.Motes = LifeEngine.Derive(l).MaxMotes; return l;
    }
    private static LiveCombat Play(LifeState l, int seed = 1) => new(Content, l, Content.Regions["sunfields"], new Random(seed));
    private static LiveCombat Play(string? gift, bool awake = false, params string[] spells) => Play(Life(gift, awake, spells));
    private static Foe Foe(string kind = "dire_boar", int level = 5, double hp = 1e6) { var f = Combat.MakeFoe(Content, Content.Creatures[kind], level); return new Foe { Def = f.Def, Level = level, Lf = f.Lf, Hp = hp, MaxHp = hp, Armor = 0 }; }
    private static string Caster => Content.Creatures.Values.First(c => c.Power == "magic" && c.Tier == "common" && !c.GameOnly).Id;
    private static Bolt? Cast(LiveCombat f, string id) { Assert.Equal(SkillUse.Started, f.StartSkill(id, [])); return Lets(f); }
    private static Bolt? Lets(LiveCombat f) { Bolt? b = null; for (var i = 0; i < 100 && f.Casting; i++) { f.Advance(0.05); b ??= f.Release(); } f.Advance(1.5); return b; }
    private static void End(LiveCombat f) { while (f.InFight) f.Advance(0.1); }
    private static double Done(LiveCombat f) => f.Awakening.Done;

    // ---- Thrifty Weave ----

    [Fact]
    public void SmallWeavesCostAMoteLess()
    {
        var f = Play("thrifty_weave", false, "ember_bolt"); var g = Play(null, false, "ember_bolt"); Assert.Equal(g.MoteCost("ember_bolt") - 1, f.MoteCost("ember_bolt"));
        foreach (var id in Content.Skills.Values.Where(s => s.System == "magic" && s.Category == "active").Select(s => s.Id)) { var cost = Content.WeaveOf(id)?.Cost ?? 99; Assert.Equal(cost <= 5 ? Math.Max(1, g.MoteCost(id) - 1) : g.MoteCost(id), f.MoteCost(id)); }
        var had = f.Life.Motes; f.StartSkill("ember_bolt", []); while (f.Release() is null) f.Advance(0.01); Assert.InRange(had - f.Life.Motes, f.MoteCost("ember_bolt") - 0.01, f.MoteCost("ember_bolt") + 0.01);
    }

    [Fact]
    public void AwakenedItSteadiesThem()
    {
        LiveCombat Heavy(string? gift, bool awake) { var l = Life(gift, awake, "ember_bolt"); l.Belongings!.Suit = new Gear { Kind = "plate", Material = "iron", Condition = 1 }; return Play(l); }
        var plain = Heavy(null, false).StabilityOf("ember_bolt"); Assert.True(plain < 0.9); Assert.Equal(plain, Heavy("thrifty_weave", false).StabilityOf("ember_bolt"), 9); Assert.Equal(plain + 0.1, Heavy("thrifty_weave", true).StabilityOf("ember_bolt"), 9);
    }

    [Fact]
    public void AFightCountsThatWasWonWithSmallWeavesOnly()
    {
        var f = Play("thrifty_weave", false, "ember_bolt"); void Fight(bool swings) { var foe = Foe(); f.Engage(foe); f.Life.Motes = 40; f.BoltLands(Cast(f, "ember_bolt")!, foe); if (swings) { f.StartSwing(); f.SwingLands(foe); f.Advance(1); } foe.Hp = 0.01; f.BoltLands(Cast(f, "ember_bolt")!, foe); Assert.False(foe.Alive); End(f); }
        Fight(false); Assert.Equal(1, Done(f)); Fight(true); Assert.Equal(1, Done(f)); Fight(false); Assert.Equal(2, Done(f));
    }

    // ---- Backlash Ward ----

    /// <summary>Casts in heavy armor until many went wrong. Returns how often it was hurt, how many came to nothing, and what they gave back.</summary>
    private static (int Hurt, int Nothing, double Back) GoesWrong(string? gift, bool awake)
    {
        var l = Life(gift, awake, "ember_bolt"); l.Belongings!.Suit = new Gear { Kind = "plate", Material = "iron", Condition = 1 }; var f = Play(l, 3); int hurt = 0, nothing = 0; var back = 0.0; var failed = false; f.Backlashed += _ => hurt++; f.Fizzled += () => { nothing++; failed = true; };
        for (var i = 0; i < 400; i++)
        {
            l.Hp = LifeEngine.Derive(l).MaxHp; l.Motes = 20; failed = false; f.StartSkill("ember_bolt", []); while (f.Casting) { f.Advance(0.01); l.Motes = 20; f.Release(); }
            if (failed) back += l.Motes - (20 - f.MoteCost("ember_bolt")); f.Advance(2);
        }
        return (hurt, nothing, back / Math.Max(1, nothing));
    }

    [Fact]
    public void WhatGoesWrongOnlyFizzles()
    {
        var plain = GoesWrong(null, false); Assert.True(plain.Hurt > 0); var ward = GoesWrong("backlash_ward", false); Assert.Equal(0, ward.Hurt); Assert.True(ward.Nothing >= plain.Nothing); Assert.Equal(0, ward.Back, 6);
        var awake = GoesWrong("backlash_ward", true); Assert.Equal(0, awake.Hurt); Assert.Equal(Play(null, false, "ember_bolt").MoteCost("ember_bolt") / 2, awake.Back, 6);
    }

    [Fact]
    public void FizzlesCountOnceTheFightIsWon()
    {
        var l = Life("backlash_ward", false, "ember_bolt"); l.Belongings!.Suit = new Gear { Kind = "plate", Material = "iron", Condition = 1 }; var f = Play(l, 3); var foe = Foe(); f.Engage(foe); var nothing = 0; f.Fizzled += () => nothing++;
        for (var i = 0; i < 60 && nothing < 3; i++) { l.Motes = 40; l.Hp = LifeEngine.Derive(l).MaxHp; f.StartSwing(); f.SwingLands(foe); f.Advance(1); Cast(f, "ember_bolt"); } Assert.Equal(3, nothing); Assert.Equal(0, Done(f)); foe.Hp = 0.01; f.StartSwing(); f.SwingLands(foe); End(f); Assert.Equal(3, Done(f));
    }

    // ---- Leyline Child ----

    [Fact]
    public void OnALeylineMotesComeBackTwiceAsFast()
    {
        var f = Play("leyline_child"); var plain = f.Flow; f.OnLeyline = true; Assert.Equal(2 * plain, f.Flow, 9); f.Life.Motes = 0; f.Advance(2); Assert.Equal(4 * plain, f.Life.Motes, 6); var other = Play((string?)null); other.OnLeyline = true; Assert.Equal(plain, other.Flow, 9);
    }

    [Fact]
    public void AwakenedALeylineFillsTheWholeCoreOnceADay()
    {
        var f = Play("leyline_child", true); var filled = 0; f.GiftStirred += id => { if (id == "leyline_child") filled++; }; f.OnLeyline = true; f.Life.Motes = f.MaxMotes * 0.8; f.Advance(0.1); Assert.Equal(0, filled);
        f.Life.Motes = 1; f.Advance(0.1); Assert.Equal((1, f.MaxMotes), (filled, f.Life.Motes)); f.Life.Motes = 1; f.Advance(0.1); Assert.Equal(1, filled); f.Life.PlayMinutes += SoulQuests.DayMinutes(Content); f.Life.Motes = 1; f.Advance(0.1); Assert.Equal(2, filled);
        var fights = Play("leyline_child", true); fights.OnLeyline = true; fights.Engage(Foe()); fights.Life.Motes = 1; fights.Advance(0.1); Assert.True(fights.Life.Motes < fights.MaxMotes / 2);
    }

    // ---- Mote Sight ----

    [Fact]
    public void EachKindOfCasterCountsOnceWhenItIsSeenWeaving()
    {
        var f = Play("mote_sight"); var foe = Foe(Caster); f.SpellGoesOff(foe, 16); Assert.Equal(0, Done(f)); f.SpellGoesOff(foe, 14); f.SpellGoesOff(foe, 14); f.SpellGoesOff(Foe(Caster), 3); Assert.Equal(1, Done(f));
        var other = Content.Creatures.Values.First(c => c.Power == "magic" && c.Id != Caster).Id; f.SpellGoesOff(Foe(other), 3); Assert.Equal(2, Done(f)); Assert.True(f.Gifts.SeesMagic(15) && f.Gifts.SeesDensity);
    }

    // ---- Spell Thief ----

    private static LiveCombat Struck(bool awake, out Foe foe, params string[] spells)
    {
        var f = Play("spell_thief", awake, spells); foe = Foe(Caster); f.Engage(foe); Hits(f, foe); return f;
    }
    private static void Hits(LiveCombat f, Foe foe) { f.Life.Hp = LifeEngine.Derive(f.Life).MaxHp; while (f.Time < foe.NextAttack) f.Advance(0.05); Assert.True(f.FoeStrikes(foe, true, melee: false)!.Value.Damage > 0); }

    [Fact]
    public void ASpellThatHitCanBeGivenBackOnceWithinTenSeconds()
    {
        var none = Play("spell_thief", false, "ember_bolt"); Assert.Equal(GiftUse.NoTarget, none.NextGift(null)); var f = Struck(false, out var foe, "ember_bolt"); Assert.Equal("ember_bolt", f.StolenSpell?.Id); Assert.InRange(f.StolenSecondsLeft, 9.9, 10);
        var motes = f.Life.Motes; var casts = f.CastsOf("ember_bolt"); Assert.Equal(GiftUse.GiveBack, f.UseGift(null)); var bolt = Lets(f); Assert.True(bolt is { Stolen: true }); Assert.True(f.Life.Motes < motes); Assert.Equal(casts, f.CastsOf("ember_bolt")); Assert.True(f.BoltLands(bolt!, foe) > 0); Assert.Equal(GiftUse.NoTarget, f.NextGift(null));
        var late = Struck(false, out _, "ember_bolt"); late.Advance(10.1); Assert.Null(late.StolenSpell);
    }

    [Fact]
    public void ItGivesBackAnAspectThatItKnowsAndOnlyAPlainBolt()
    {
        Assert.Equal("tide_bolt", Struck(false, out _, "frost_bolt").StolenSpell?.Id); Assert.Null(Struck(false, out _, "mend").StolenSpell); Assert.Null(Struck(false, out _).StolenSpell);   // no plain bolt of life is in the game
        var blade = Play("spell_thief", false, "ember_bolt"); var boar = Foe(); blade.Engage(boar); while (blade.Time < boar.NextAttack) blade.Advance(0.05); blade.FoeStrikes(boar, true); Assert.Null(blade.StolenSpell);
    }

    [Fact]
    public void AwakenedItKeepsOneForTheRestOfTheDay()
    {
        var f = Struck(true, out _, "ember_bolt"); f.Advance(5); for (var i = 0; i < 100; i++) f.Advance(0.1); Assert.Equal(0, f.StolenSecondsLeft); Assert.Equal("ember_bolt", f.StolenSpell?.Id); f.Life.Motes = 40; Assert.Equal(GiftUse.GiveBack, f.UseGift(null)); Assert.NotNull(Lets(f)); Assert.Null(f.StolenSpell);
        var next = Struck(true, out _, "ember_bolt"); for (var i = 0; i < 110; i++) next.Advance(0.1); next.Life.PlayMinutes += SoulQuests.DayMinutes(Content); Assert.Null(next.StolenSpell);
    }

    [Fact]
    public void ACasterCountsThatFallsToItsOwnSpell()
    {
        var f = Struck(false, out var foe, "ember_bolt"); f.UseGift(null); var back = Lets(f)!; foe.Hp = 0.01; f.BoltLands(back, foe); End(f); Assert.Equal(1, Done(f));
        var g = Struck(false, out var other, "ember_bolt"); g.Life.Motes = 40; var own = Cast(g, "ember_bolt")!; other.Hp = 0.01; g.BoltLands(own, other); End(g); Assert.Equal(0, Done(g));
    }

    // ---- Hollow Core ----

    private sealed class Places : IWhereabouts { public (double X, double Y, double Z) Me { get; set; } public Dictionary<Foe, (double, double, double)> Foes { get; } = []; public (double X, double Y, double Z) At(Foe foe) => Foes.GetValueOrDefault(foe); public IEnumerable<Foe> Near((double X, double Y, double Z) place, double meters) => []; }
    private static LiveCombat Hollow(bool awake, out Places at) { at = new Places(); var f = Play("hollow_core", awake, "ember_bolt"); f.Ground = at; f.Advance(0.01); return f; }

    [Fact]
    public void AHollowCorePaysWithWhatLiesAroundIt()
    {
        var f = Hollow(false, out var at); var here = f.Life.Motes; Assert.Equal(0.6 * f.MaxMotes, here, 6); f.Advance(20); Assert.Equal(here, f.Life.Motes, 6); Assert.Equal(0, f.Flow);
        Cast(f, "ember_bolt"); var dense = Content.Regions["sunfields"].Aether.GetValueOrDefault("fire", 1); var full = 0.6 * f.MaxMotes * dense; Assert.Equal(full - f.MoteCost("ember_bolt"), f.Life.Motes, 6); f.Advance(20); Assert.Equal(full - f.MoteCost("ember_bolt"), f.Life.Motes, 6);
        at.Me = (10.5, 0, 0); f.Advance(0.01); Assert.Equal(full, f.Life.Motes, 6); at.Me = (0, 0, 0); f.Advance(0.01); Assert.True(f.Life.Motes < full); f.Advance(60); Assert.Equal(full, f.Life.Motes, 6);
        for (var i = 0; i < 100 && f.CanPay("ember_bolt"); i++) Cast(f, "ember_bolt"); Assert.Equal(SkillUse.NotEnoughMotes, f.StartSkill("ember_bolt", []));
    }

    [Fact]
    public void AManaDraughtDoesNothingForAHollowCore()
    {
        var f = Hollow(false, out _); f.Life.Belongings!.Goods["mana_draught"] = 1; Cast(f, "ember_bolt"); Assert.Equal(ItemUse.NoNeed, f.Use("mana_draught")); var other = Play(null, false, "ember_bolt"); other.Life.Belongings!.Goods["mana_draught"] = 1; other.Life.Motes = 1; Assert.Equal(ItemUse.Done, other.Use("mana_draught"));
    }

    [Fact]
    public void AwakenedItWeakensSpellsFromWhereTheAetherIsThin()
    {
        double Hurt(bool awake, double far) { var f = Hollow(awake, out var at); Cast(f, "ember_bolt"); f.Advance(0.01); var foe = Foe(Caster); at.Foes[foe] = (far, 0, 0); f.Engage(foe); f.Life.Hp = LifeEngine.Derive(f.Life).MaxHp; while (f.Time < foe.NextAttack) f.Advance(0.05); return f.FoeStrikes(foe, true, melee: false)!.Value.Damage; }
        Assert.Equal(0.75, Hurt(true, 9) / Hurt(true, 11), 6); Assert.Equal(1, Hurt(false, 9) / Hurt(false, 11), 6);
    }

    [Fact]
    public void ACasterCountsThatFallsWhereTheAetherIsThin()
    {
        var f = Hollow(false, out var at); void Beats(double far, string kind) { var foe = Foe(kind); at.Foes[foe] = (far, 0, 0); f.Engage(foe); var bolt = Cast(f, "ember_bolt")!; f.Advance(0.01); foe.Hp = 0.01; f.BoltLands(bolt, foe); End(f); }
        Beats(9, Caster); Assert.Equal(1, Done(f)); Beats(11, Caster); Assert.Equal(1, Done(f)); Beats(9, "dire_boar"); Assert.Equal(1, Done(f)); Beats(3, Caster); Assert.Equal(2, Done(f));
    }

    /// <summary>Play formats 26 and 27 belong to others and know no stolen spell. A fight that was left in the middle of a technique has to be read as they wrote it.</summary>
    [Fact]
    public void ASaveFromBeforeStolenSpellsIsReadInTheMiddleOfATechnique()
    {
        var f = Struck(false, out _, "ember_bolt"); Assert.Equal(GiftUse.GiveBack, f.UseGift(null)); Assert.True(f.CurrentTechnique is { Stolen: true, Landed: false });
        Technique Back(byte format) { var back = SavedGameTests.New(SavedGameTests.Again(f.Life), new Random(1)); Keeper.Load(Content, Keeper.Save(Content, format, f.Keep), SavedGame.PlayFormat, back.Keep); Assert.Equal(f.Time, back.Time); return back.CurrentTechnique!; }
        Assert.True(Back(28).Stolen); foreach (var format in (byte[])[25, 26, 27]) { var t = Back(format); Assert.Equal(("ember_bolt", f.CurrentTechnique!.ReadyAt, false), (t.Id, t.ReadyAt, t.Stolen)); }
    }
}
