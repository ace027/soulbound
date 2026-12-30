namespace Soulbound.Rules.Tests;

/// <summary>Birthrights that grow and awaken in the played game: every deed is done here the way a player does it, and every stronger form is asked for in a fight. The rules themselves are in GiftAwakeningTests.</summary>
public class GiftsInPlayTests
{
    private static ContentSet Content => TestData.Content;
    private static AwakeningRules Rules => Content.GiftRules;
    private static double Day => TestData.Spec.Time.InGameDayRealMinutes;
    private static LifeState Life(string gift, bool awake = false)
    {
        var l = TestData.NewLife(); l.CurrentRegion = "sunfields"; l.LifeLevel = 5; l.Birthright = new BirthrightState { Id = gift }; if (awake) { l.Birthright.Points = 400; l.Birthright.Level = 10; l.GiftRecord.Awakened = true; }
        l.Hp = LifeEngine.Derive(l).MaxHp; return l;
    }
    private static LiveCombat Play(LifeState l, int seed = 1) => new(Content, l, Content.Regions["sunfields"], new Random(seed));
    private static LiveCombat Play(string gift, bool awake = false, int seed = 1) => Play(Life(gift, awake), seed);
    private static Foe Foe(string kind = "dire_boar", int level = 5, double hp = 1e6) { var f = Combat.MakeFoe(Content, Content.Creatures[kind], level); return new Foe { Def = f.Def, Level = level, Lf = f.Lf, Hp = hp, MaxHp = hp, Armor = f.Armor }; }
    private static double MaxHp(LiveCombat f) => LifeEngine.Derive(f.Life).MaxHp;
    private static Blow Struck(LiveCombat f, Foe by, bool reaches = true, bool guard = false)
    {
        f.Engage(by); while (f.Time < by.NextAttack - 0.05) f.Advance(0.05); f.LowerGuard(); if (guard) { f.Advance(0.6); f.RaiseGuard(); f.Advance(0.01); } else if (f.Time < by.NextAttack) f.Advance(0.05);
        by.NextAttack = Math.Min(by.NextAttack, f.Time); return f.FoeStrikes(by, reaches)!.Value;
    }
    private static double Hit(LiveCombat f, Foe on, double offFace = 0) { var swing = f.StartSwing()!; var did = f.SwingLands(on, offFace); f.Advance(swing.Seconds + 1e-6); return did; }
    /// <summary>Beat it and let the fight end.</summary>
    private static void Beat(LiveCombat f, Foe foe) { foe.Hp = Math.Min(foe.Hp, 0.01); f.Engage(foe); while (f.InFight) { if (foe.Alive) Hit(f, foe); f.Advance(0.1); } }
    private static double Done(LiveCombat f) => f.Awakening.Done;

    // ---- growing ----

    [Fact]
    public void EachDayOfUseGivesMasteryAndBothTogetherAwakenItOnce()
    {
        var f = Play("momentum"); var told = new List<string>(); f.GiftAwoke += told.Add; var b = f.Life.Birthright!; var use = TestData.Config.Assumed.SkillEffects.MasteryPointsPerUse;
        f.PracticeGift(); f.PracticeGift(); Assert.Equal(Rules.PointsPerDay + 2 * use, b.Points, 6); f.Life.PlayMinutes += Day; f.PracticeGift(); Assert.Equal(2 * Rules.PointsPerDay + 3 * use, b.Points, 6);
        f.Life.GiftRecord.Done = 10; for (var day = 0; day < 9; day++) { f.Life.PlayMinutes += Day; f.PracticeGift(); } Assert.Empty(told); Assert.False(f.GiftAwake);
        for (var day = 0; day < 3; day++) { f.Life.PlayMinutes += Day; f.PracticeGift(); } Assert.Equal(["momentum"], told); Assert.True(f.GiftAwake); f.PracticeGift(); f.Advance(1); Assert.Single(told);
    }

    [Fact]
    public void OneThatCantShowItselfEveryDayGrowsByLiving()
    {
        var f = Play("borrowed_time"); f.Life.GiftRecord.Done = 10; var told = 0; f.GiftAwoke += _ => told++; f.Advance(1); Assert.Equal(0, f.Life.Birthright!.Points); f.Life.PlayMinutes += 13 * Day; f.Advance(1); Assert.Equal(13 * Rules.PointsPerDay, f.Life.Birthright.Points, 6); Assert.Equal(1, told);
    }

    [Fact]
    public void ALifeSavedWithBothAwakensWhenItGoesOn()
    {
        var l = Life("momentum", true); l.GiftRecord.Awakened = false; l.GiftRecord.Done = 10; var f = Play(l); var told = new List<string>(); f.GiftAwoke += told.Add; f.Advance(0.1); Assert.Equal(["momentum"], told);
    }

    [Fact]
    public void AMirrorNeverAwakensAnything()
    {
        var l = Life("momentum", true); l.GiftRecord.Awakened = false; l.GiftRecord.Done = 10; var f = new LiveCombat(Content, l, Content.Regions["sunfields"], new Random(1)) { Shared = new SharedFight { Mirror = true } }; f.Advance(0.1); f.PracticeGift(); Assert.False(l.GiftRecord.Awakened);
        var told = new List<string>(); f.GiftAwoke += told.Add; f.Say(Said.Awoke, "momentum", 0, null); Assert.Equal(["momentum"], told);
    }

    // ---- deeds in a fight ----

    [Fact]
    public void AWonFightInWhichItCaughtOneCountsForSecondBreath()
    {
        var f = Play("second_wind"); var foe = Foe(); f.Life.Hp = MaxHp(f) * 0.31; for (var i = 0; i < 20 && f.Life.Hp > MaxHp(f) * 0.3; i++) Struck(f, foe); Beat(f, foe); Assert.Equal(1, Done(f)); Beat(f, Foe()); Assert.Equal(1, Done(f));   // the second fight did without it
        f.Life.PlayMinutes += Day; f.Life.LifeLevel = 40; f.Life.Hp = MaxHp(f) * 0.29; var weak = Foe(level: 1); Struck(f, weak); Beat(f, weak); Assert.Equal(1, Done(f));   // far below oneself nothing counts
    }

    [Fact]
    public void FiveParriesInARowWithinTheFlash()
    {
        var f = Play("read_the_blade"); var foe = Foe(); for (var i = 0; i < 4; i++) Assert.Equal(BlowOutcome.Parried, Struck(f, foe, guard: true).Outcome); f.Life.Hp = MaxHp(f); Struck(f, foe); for (var i = 0; i < 4; i++) Struck(f, foe, guard: true); Beat(f, foe); Assert.Equal(0, Done(f));
        foe = Foe(); f.Life.Hp = MaxHp(f); for (var i = 0; i < 5; i++) Struck(f, foe, guard: true); Beat(f, foe); Assert.Equal(1, Done(f));
    }

    [Fact]
    public void AGrudgeIsAgainstWhoeverBeatOrChasedOne()
    {
        var f = Play("grudgebearer"); var wolf = Foe(); Struck(f, wolf); for (var i = 0; i < 400 && f.InFight; i++) f.Advance(0.1); Assert.Equal(["dire_boar"], f.Life.GiftRecord.Grudges);   // got away hurt
        var foe = Foe(); Struck(f, foe); Assert.Equal(GiftUse.Mark, f.UseGift(null)); Beat(f, foe); Assert.Equal(1, Done(f)); Assert.Empty(f.Life.GiftRecord.Grudges);
        foe = Foe(); Struck(f, foe); f.Advance(2); f.UseGift(null); Beat(f, foe); Assert.Equal(1, Done(f));   // nothing left to pay back
        var last = Foe(); f.Life.Hp = 0.01; Struck(f, last); Assert.True(f.Fallen); while (f.InFight) f.Advance(0.1); Assert.Equal(["dire_boar"], f.Life.GiftRecord.Grudges);
    }

    [Fact]
    public void AllFiveStacksAndCalledDuels()
    {
        var f = Play("momentum"); var foe = Foe(); for (var i = 0; i < 5; i++) Hit(f, foe); Beat(f, foe); Assert.Equal(1, Done(f)); Beat(f, Foe()); Assert.Equal(1, Done(f));
        f = Play("duelists_call"); foe = Foe(); Assert.Equal(GiftUse.Duel, f.UseGift(foe)); Beat(f, foe); Assert.Equal(1, Done(f)); f.Advance(70); foe = Foe(); f.UseGift(foe); for (var i = 0; i < 25; i++) { f.Engage(foe); Hit(f, foe); f.Advance(1); } Beat(f, foe); Assert.Equal(1, Done(f));   // too late
    }

    [Fact]
    public void WhoeverIsLetGoIsBeatenToo()
    {
        var f = Play("duelists_call"); var foe = Foe(); f.UseGift(foe); Hit(f, foe); foe.GaveUp = true; for (var i = 0; i < 20; i++) f.Advance(1);
        Assert.True(foe.Spared); Assert.Equal(1, Done(f));
    }

    [Fact]
    public void WonWithLittleHealthOrAfterGoingBack()
    {
        var f = Play("borrowed_time"); f.Life.Hp = MaxHp(f) * 0.2; Beat(f, Foe()); Assert.Equal(1, Done(f)); f.Life.Hp = MaxHp(f); Beat(f, Foe()); Assert.Equal(1, Done(f));
        f = Play("anchor_point"); var foe = Foe(); f.Engage(foe); f.UseGift(null); f.Life.Hp = MaxHp(f) * 0.2; Assert.Equal(GiftUse.ReturnToAnchor, f.UseGift(null)); Beat(f, foe); Assert.Equal(1, Done(f)); f.Advance(40); f.UseGift(null); f.Life.Hp = MaxHp(f) * 0.2; f.UseGift(null); f.Life.Hp = MaxHp(f); Beat(f, Foe()); Assert.Equal(1, Done(f));   // it went back before that fight
        f = Play("rewind"); foe = Foe(); f.Engage(foe); for (var i = 0; i < 30; i++) f.Advance(0.1); f.Life.Hp *= 0.5; Assert.Equal(GiftUse.Rewind, f.UseGift(null)); Assert.Equal(MaxHp(f), f.Life.Hp, 6); Beat(f, foe); Assert.Equal(1, Done(f));
    }

    [Fact]
    public void AGlanceCountsOnceTheFightIsWon()
    {
        var f = Play("lucky_break", seed: 3); var foe = Foe(); var glanced = 0; f.GiftStirred += _ => glanced++; for (var i = 0; i < 300 && glanced == 0; i++) { f.Life.Hp = MaxHp(f); Struck(f, foe); } Assert.True(glanced > 0); Assert.Equal(0, Done(f)); f.Life.Hp = MaxHp(f); Beat(f, foe); Assert.Equal(1, Done(f));
    }

    // ---- deeds of moves and of the body ----

    [Fact]
    public void ThroughAFoeAndThenFromBehind()
    {
        var f = Play("blink"); var foe = Foe(); f.Engage(foe); f.UseGift(null); f.BlinkedThrough(foe); Hit(f, foe); Assert.Equal(0, Done(f)); Hit(f, foe, 180); Assert.Equal(1, Done(f)); Hit(f, foe, 180); Assert.Equal(1, Done(f));
        f.BlinkedThrough(foe); f.Advance(4); Hit(f, foe, 180); Assert.Equal(1, Done(f));   // too late
    }

    [Fact]
    public void ABlowThatFindsSomebodyElse()
    {
        var f = Play("swap"); var (near, far) = (Foe(), Foe("bandit")); f.Engage(near); f.Engage(far); while (f.Time < far.NextAttack) f.Advance(0.05); f.UseGift(near); Assert.Equal(BlowOutcome.Missed, f.FoeStrikes(near, false)!.Value.Outcome); Assert.Equal(0, Done(f)); Assert.Equal(BlowOutcome.Missed, f.FoeStrikes(far, false)!.Value.Outcome); Assert.Equal(1, Done(f));
        f.Advance(3); f.Engage(far); far.NextAttack = 0; f.FoeStrikes(far, false); Assert.Equal(1, Done(f));
    }

    [Fact]
    public void AFallThatWouldHaveHurtAndAWayUnderWater()
    {
        var safe = TestData.Spec.Moving.Falls.SafeMeters; var f = Play("cats_fall"); f.Land(safe - 1); Assert.Equal(0, Done(f)); f.Land(safe + 2); Assert.Equal(1, Done(f)); f.Land(safe * TestData.Spec.Moving.Falls.CatsFallMultiplier + 3); Assert.Equal(1, Done(f));   // that one hurt
        f = Play("deep_lungs"); f.Wade(true, false); f.Swam(30); Assert.Equal(0, Done(f)); f.Wade(true, true); f.Swam(30); Assert.Equal(30, Done(f));
    }

    [Fact]
    public void NoOtherBirthrightCountsWhatIsntItsOwn()
    {
        foreach (var id in (string[])["cats_fall", "deep_lungs", "blink", "swap", "fleetfoot", "keen_nose"])
        {
            var f = Play(id); f.Life.Hp = 0; f.Revive(); f.Visit("anywhere"); Assert.Equal(0, Done(f)); if (id != "deep_lungs") { f.Wade(true, true); f.Swam(50); f.Wade(false, false); } if (id != "cats_fall") f.Land(TestData.Spec.Moving.Falls.SafeMeters + 1); Assert.Equal(0, Done(f));
        }
    }

    [Fact]
    public void KindsOfDamageLandsOfShrinesAndRevivals()
    {
        var f = Play("second_skin"); var foe = Foe(); for (var i = 0; i < 6; i++) { f.Life.Hp = MaxHp(f); Struck(f, foe); } Assert.Equal([Birthrights.DamageType(foe.Def)], f.Life.GiftRecord.Different);
        f = Play("wayfinder"); f.Visit(LiveCombat.Wayshrine); f.Visit("another"); Assert.Equal(["sunfields"], f.Life.GiftRecord.Different); f.Enter(Content.Regions["frostreach"]); f.Visit("far"); Assert.Equal(2, Done(f)); Assert.Equal(Rules.PointsPerDay, f.Life.Birthright!.Points, 6);
        f = Play("stubborn_heart"); f.Life.Hp = 0; Assert.Equal(0, Done(f)); Assert.True(f.Revive()); Assert.Equal(1, Done(f));
        f = Play("featherstep"); f.StandsAt("sunfields", 20, 30); Assert.Equal(0, Done(f)); f.StandsAt("sunfields", 28, 30); f.StandsAt("sunfields", 30, 30); Assert.Equal(1, Done(f));
    }

    [Fact]
    public void OneThatHuntedAndWasOutrun()
    {
        var f = Play("fleetfoot"); void Away() { for (var i = 0; i < 400 && f.InFight; i++) f.Advance(0.1); }
        f.Engage(Foe()); f.Sprint(1); Away(); Assert.Equal(1, Done(f)); f.Engage(Foe()); Away(); Assert.Equal(1, Done(f)); var calm = Foe(); Hit(f, calm); f.Sprint(1); Away(); Assert.Equal(1, Done(f));   // it has to run, and to have been hunted
    }

    [Fact]
    public void ATrailIsFollowedToItsEnd()
    {
        var f = Play("keen_nose"); var foe = Foe(); f.TrailEnds(foe); f.OnTrail(foe, 1); f.TrailEnds(foe); Assert.Equal(0, Done(f)); f.OnTrail(foe, 30); f.Advance(20); f.TrailEnds(foe); f.TrailEnds(foe); Assert.Equal(1, Done(f)); f.OnTrail(foe, 500); f.TrailEnds(foe); Assert.Equal(1, Done(f));
    }

    // ---- the stronger forms ----

    [Fact]
    public void SecondBreathCatchesTwice()
    {
        int Caught(bool awake) { var f = Play("second_wind", awake); var n = 0; f.GiftStirred += _ => n++; var foe = Foe(); for (var i = 0; i < 6; i++) { f.Life.Hp = MaxHp(f) * 0.25; if (awake) f.Suffer("stun"); f.Life.Hp = MaxHp(f) * 0.25; Struck(f, foe); if (awake && i == 0) Assert.False(f.Helpless); } return n; }
        Assert.Equal(1, Caught(false)); Assert.Equal(2, Caught(true));
    }

    [Fact]
    public void AParriedFoeHesitatesAndAChampionDoesNot()
    {
        double Waits(string kind, bool awake) { var f = Play("read_the_blade", awake); var foe = Foe(kind); var blow = Struck(f, foe, guard: true); Assert.Equal(BlowOutcome.Parried, blow.Outcome); Assert.Equal(blow.HoldsBack, foe.NextAttack - f.Time - TestData.Config.Assumed.Combat.CreatureAttackIntervalSeconds, 6); return blow.HoldsBack; }
        Assert.Equal(0, Waits("dire_boar", false)); Assert.Equal(1, Waits("dire_boar", true)); var champion = Content.Creatures.Values.First(c => c.Tier == "champion").Id; Assert.Equal(0, Waits(champion, true));
    }

    [Fact]
    public void FiveStacksMakeTheNextTechniqueSwift()
    {
        double Took(bool awake) { var l = Life("momentum", awake); l.Skills["power_strike"] = new SkillState { Id = "power_strike" }; var f = Play(l); var foe = Foe(); for (var i = 0; i < 5; i++) Hit(f, foe); f.FillWill(); Assert.Equal(SkillUse.Started, f.StartSkill("power_strike", [foe])); var first = f.CurrentTechnique!; f.Advance(3); f.FillWill(); f.StartSkill("power_strike", [foe]); Assert.Equal(1, f.CurrentTechnique!.Sooner); return first.Seconds / f.CurrentTechnique.Seconds; }
        Assert.Equal(1, Took(false), 6); Assert.Equal(1 - Content.Will.Intents["swift"].Sooner, Took(true), 6);
    }

    [Fact]
    public void AWonDuelRestoresAndABorrowedMinuteIsPaidBack()
    {
        var f = Play("duelists_call", true); f.Life.Hp = 10; var foe = Foe(); f.UseGift(foe); foe.Hp = 0.01; Hit(f, foe); Assert.True(f.Life.Hp > MaxHp(f) * 0.9); f.Advance(70); f.Life.Hp = 10; var weak = Foe(level: 1); f.UseGift(weak); weak.Hp = 0.01; Hit(f, weak); Assert.True(f.Life.Hp < MaxHp(f) / 2);
        f = Play("borrowed_time", true); foe = Foe(); f.Life.Hp = 0.01; Struck(f, foe); Assert.True(f.Borrowing); foe.Hp = 0.01; Hit(f, foe); Assert.False(f.Borrowing); Assert.InRange(f.Life.Hp, MaxHp(f) * 0.2, MaxHp(f) * 0.35); Assert.True(LifeEngine.IsDriftTouched(f.Life)); f.Advance(90); Assert.False(f.Fallen);
        f = Play("borrowed_time"); foe = Foe(); f.Life.Hp = 0.01; Struck(f, foe); foe.Hp = 0.01; Hit(f, foe); f.Advance(61); Assert.True(f.Fallen);
    }

    [Fact]
    public void ALandingSendsOutAWave()
    {
        var f = Play("cats_fall", true); var foe = Foe(hp: 1000); f.Around = m => m == 4 ? [foe] : []; f.Land(4); Assert.Equal(1000, foe.Hp); f.Land(6); Assert.True(foe.Hp < 1000); var hp = foe.Hp; f.Land(6); Assert.Equal(hp, foe.Hp);   // not again so soon
        f = Play("cats_fall"); foe = Foe(hp: 1000); f.Around = _ => [foe]; f.Land(6); Assert.Equal(1000, foe.Hp);
    }

    [Fact]
    public void WaterWeatherAndAHardSkin()
    {
        var f = Play("deep_lungs", true); f.Wade(true, true); f.Advance(600); Assert.Equal(MaxHp(f), f.Life.Hp, 6);
        double Healed(bool awake, bool shelter) { var g = Play("weatherborn", awake); g.Sheltered = shelter; g.Outside = new("sunfields", 1, Safe: shelter); g.Life.Hp = MaxHp(g) * 0.3; var before = g.Life.Hp; g.Advance(10); return (g.Life.Hp - before) / MaxHp(g); }
        Assert.Equal(0.01, Healed(true, false) - Healed(false, false), 6); Assert.Equal(Healed(false, true), Healed(true, true), 6);
        double Next(bool awake) { var g = Play("second_skin", awake); var foe = Foe(); for (var i = 0; i < 6; i++) { g.Life.Hp = MaxHp(g); Struck(g, foe); } g.Life.Hp = MaxHp(g); Beat(g, foe); g.Life.Hp = MaxHp(g); var rng = Struck(g, Foe()); return rng.Damage; }
        Assert.InRange(Next(true) / Next(false), 0.55, 0.9);
    }

    [Fact]
    public void AFallenHeartCrawlsAndUsesOneThing()
    {
        var smoke = Content.Materials.Values.First(m => m.Use?.Boost == "smoke").Id; var draught = Content.Materials.Values.First(m => m.Use is { Potion: true, Health: > 0 }).Id;
        var f = Play("stubborn_heart", true); f.Life.Belongings = new Belongings(); f.Life.Belongings.Goods[smoke] = 3; f.Life.Belongings.Goods[draught] = 3; var foe = Foe(); Assert.Equal(0, f.CrawlSpeed); f.Life.Hp = 0.01; Struck(f, foe); Assert.True(f.Fallen); Assert.Equal(1, f.CrawlSpeed);
        Assert.Equal(ItemUse.NoHelp, f.Use(draught)); Assert.Equal(ItemUse.Done, f.Use(smoke, _ => [foe])); Assert.Equal(ItemUse.NotYet, f.Use(smoke, _ => [foe])); Assert.Equal(2, f.Life.Belongings.Goods[smoke]); Assert.True(f.Fallen);
        f = Play("stubborn_heart"); f.Life.Belongings = new Belongings(); f.Life.Belongings.Goods[smoke] = 1; f.Life.Hp = 0; Assert.Equal(ItemUse.NotNow, f.Use(smoke, _ => [foe])); Assert.Equal(0, f.CrawlSpeed);
    }

    [Fact]
    public void TwoBlinksALongMarkAndAFreeWay()
    {
        var f = Play("blink", true); f.UseGift(null); Assert.Equal(1, f.GiftChargesReady); Assert.Equal(GiftUse.Blink, f.UseGift(null)); Assert.Equal(GiftUse.NotReady, f.UseGift(null)); f.Advance(12.1); Assert.Equal(2, f.GiftChargesReady); f = Play("blink"); f.UseGift(null); Assert.Equal(GiftUse.NotReady, f.UseGift(null));
        f = Play("anchor_point", true); f.UseGift(null); f.Advance(100); Assert.Equal(GiftUse.ReturnToAnchor, f.NextGift(null)); Assert.Equal(120, f.GiftRemembers);
        f = Play("wayfinder", true); f.Visit("there"); f.Life.Motes = 0; var to = ""; f.LeyTaken += x => to = x; Assert.Equal(LeyUse.Started, f.StartTravel("there")); f.Advance(0.9); Assert.Equal("", to); f.Advance(0.2); Assert.Equal("there", to); f = Play("wayfinder"); f.Visit("there"); f.Life.Motes = 0; Assert.Equal(LeyUse.NoMotes, f.StartTravel("there"));
    }

    [Fact]
    public void ARewindGivesBackWillAndMotesAndNeverTakesAny()
    {
        var f = Play("rewind", true); f.FillWill(); f.Life.Motes = 30; f.Engage(Foe()); f.Advance(0.1); var will = f.Will; for (var i = 0; i < 20; i++) f.Advance(0.1); f.Life.Motes = 1; f.UseGift(null); Assert.Equal(30, f.Life.Motes, 1); Assert.True(f.Will >= will - 1);
        f = Play("rewind"); f.Life.Motes = 30; f.Engage(Foe()); for (var i = 0; i < 20; i++) f.Advance(0.1); f.Life.Motes = 1; f.UseGift(null); Assert.InRange(f.Life.Motes, 0, 10);
    }

    [Fact]
    public void ABeastJoinsAndComesBackADayAfterItFell()
    {
        var f = Play("beast_friend", true); f.Advance(1); var mine = Assert.Single(f.Pack.Companions); Assert.True(Pack.Bound(mine)); Assert.True(f.Pack.Fights(mine) && f.Pack.MaxHp > 0 && f.Pack.Power > 0); f.Advance(5); Assert.Single(f.Pack.Companions);
        f.Life.PlayMinutes += 30 * Day; f.Advance(1); Assert.Same(mine, Assert.Single(f.Pack.Companions));   // it never leaves
        f.Release(mine); f.Advance(5); Assert.Empty(f.Pack.Companions); f.Life.PlayMinutes += Day; f.Advance(2); Assert.Single(f.Pack.Companions);
        var again = SavedLifeTests.Again(SavedLifeTests.Bytes(f.Life)); Assert.True(Pack.Bound(Assert.Single(again.Pack.Companions)));
        f = Play("beast_friend"); f.Advance(5); Assert.Empty(f.Pack.Companions);
    }

    /// <summary>A golem and the beast that comes by itself share the places: whoever makes one golem has no room for it, a Golem Lord does.</summary>
    [Theory, InlineData("golem_craft", 0), InlineData("golem_lord", 1)]
    public void TheBeastThatJoinsSharesPlacesWithGolems(string skill, int comes)
    {
        var l = Life("beast_friend", true); l.Skills[skill] = new SkillState { Id = skill }; l.GolemRecord.All.Add(new Golem { Who = "golem 1", Material = "oak", Quality = "common", Mount = false, Health = 1, Fuel = 1 });
        var f = Play(l); f.Advance(5); Assert.Equal(comes, f.Pack.Companions.Count);
        if (comes > 0) { Assert.True(f.Pack.Fights(f.Pack.Companions[0])); Assert.Equal(1.2, f.Pack.Power); }
    }

    [Fact]
    public void FearCanBeSmelledAndAGrudgeFollowed()
    {
        var f = Play("keen_nose", true); var foe = Foe(hp: 100); Assert.False(f.SmellsFear(foe, 5)); foe.Hp = 40; Assert.True(f.SmellsFear(foe, 5)); Assert.False(f.SmellsFear(foe, 25)); Assert.False(Play("keen_nose").SmellsFear(foe, 5));
        f = Play("grudgebearer", true); Assert.False(f.TracksGrudge); Struck(f, foe); f.UseGift(null); Assert.True(f.TracksGrudge); f = Play("grudgebearer"); Struck(f, foe); f.UseGift(null); Assert.False(f.TracksGrudge);
    }

    [Fact]
    public void TheNoseFollowsATrailOnlyIfItIsOldAndTheEndIsFarOff()
    {
        // The creature walks 40 m east. Whoever comes behind it a while later and reaches it has followed its trail.
        double Follows(double waits, bool along)
        {
            var f = Play("keen_nose"); var boar = Foe(); var x = 0.0; (Foe, double, double)[] Around() => [(boar, x, 0)];
            for (; x < 40; x += 0.5) { f.Sniffs(Around(), -20, 30); f.Advance(0.25); } for (var t = 0.0; t < waits; t += 0.25) { f.Sniffs(Around(), -20, 30); f.Advance(0.25); }
            for (var at = 0.0; at < 38; at += 0.6) { f.Sniffs(Around(), at, along || at > 37 ? 0 : 12); f.Advance(0.25); } return Done(f);
        }
        Assert.Equal(1, Follows(0, true)); Assert.Equal(0, Follows(0, false)); Assert.Equal(0, Follows(Content.Birthrights["keen_nose"].Values["seconds"] + 20, true));
    }
}
