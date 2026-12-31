using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Oaths in a played fight: what holds a player back, what breaks an oath, and what counts toward its skill.</summary>
public class LiveOathTests
{
    private static readonly OathSet Set = Content.Oaths;
    private sealed class Place : IWhereabouts { public (double X, double Y, double Z) Me { get; set; } public (double X, double Y, double Z) At(Foe foe) => default; public IEnumerable<Foe> Near((double X, double Y, double Z) place, double meters) => []; }
    private sealed record Told(List<string> Warned, List<string> Broken, List<string> Learned);
    /// <summary>Treating a wound costs Will, so it is a technique, and what a potion does besides counts too.</summary>
    [Fact]
    public void AWeaversHandAndAMixedPotionBreakAnOath()
    {
        var (f, told) = Play(["weavers_oath"], ["first_aid"]); var foe = new Foe { Def = Content.Creatures["dire_boar"], Level = 1, Lf = 1, Hp = 1e9, MaxHp = 1e9, NextAttack = 1e9 }; f.Engage(foe); f.FillWill(); f.Life.Hp = 5; Assert.Equal(SkillUse.Oath, f.StartSkill("first_aid", [])); Assert.Null(f.Treating); Assert.Equal(["weavers_oath"], told.Warned);
        var (body, warned) = Play(["iron_body"]); var mix = Crafting.Mix(Content, "swiftness", "healing_draught")!.Makes; var first = Content.Materials[mix].Mixed!.Value.One; body.Life.Belongings!.Goods[mix] = 1; body.Life.Hp = 5; Assert.Equal(ItemUse.Oath, body.Use(mix)); Assert.Single(warned.Warned); Assert.NotNull(first);
        var both = Crafting.Mix(Content, "swiftness", "iron_skin_tonic")!.Makes; body.Life.Belongings.Goods[both] = 1; Assert.Equal(ItemUse.Done, body.Use(both));
    }

    private static (LiveCombat F, Told Told) Play(string[] oaths, string[]? skills = null, string? chosen = null, SharedFight? shared = null, Gear? main = null)
    {
        var l = NewLife(); l.CurrentRegion = "sunfields"; l.Belongings = new Belongings { Main = main }; foreach (var id in skills ?? []) l.Skills[id] = new SkillState { Id = id };
        if (chosen is not null && Content.Creatures.ContainsKey(chosen)) { var soul = new SoulRecord(); SoulQuests.Note(soul.Story, SoulTally.KilledBy, chosen); l.BelongTo(soul); }
        foreach (var o in oaths) Assert.Equal(OathRefusal.None, l.Vows.Swear(o, true, Set.ById[o].Chooses is null ? null : chosen));
        var f = new LiveCombat(Content, l, Content.Regions["sunfields"], new Random(1)) { Shared = shared }; l.Hp = LifeEngine.Derive(l).MaxHp; l.Motes = LifeEngine.Derive(l).MaxMotes;
        var told = new Told([], [], []); f.OathWarned += told.Warned.Add; f.OathBroken += told.Broken.Add; f.Learned += told.Learned.AddRange; return (f, told);
    }
    private static Gear Sword => new() { Kind = "sword", Material = "iron" };
    private static Foe Foe(string id = "dire_boar", double hp = 1e9) => new() { Def = Content.Creatures[id], Level = 1, Lf = 1, Hp = hp, MaxHp = hp, Armor = 0, Who = id };
    private static void Wait(LiveCombat f, double seconds) { for (var t = 0.0; t < seconds - 1e-9; t += 0.1) f.Advance(0.1); }

    /// <summary>What the Ascetic and the Still Master ask for.</summary>
    [Fact]
    public void AnOathCountsOnceItWasKeptForItsDaysAndOnlyOnce()
    {
        var day = SoulQuests.DayMinutes(Content); var (f, _) = Play(["open_hand"]); var l = f.Life; double Of(string deed) { f.Advance(0.1); return l.Counter(deed); }
        l.PlayMinutes = Set.KeptDays * day - 1; Assert.Equal(0, Of(Counters.OathsFulfilled)); Assert.Equal(Set.KeptDays - 1, Of(FormDeeds.OathDays));
        l.PlayMinutes += 1; Assert.Equal(1, Of(Counters.OathsFulfilled)); Assert.Equal(Set.KeptDays, Of(FormDeeds.OathDays));
        var saved = SavedLifeTests.Again(SavedLifeTests.Bytes(l)); Assert.True(Assert.Single(saved.OathRecord.Sworn).Counted);
        l.PlayMinutes = 6 * day; Assert.Equal(1, Of(Counters.OathsFulfilled)); Assert.Equal(6, Of(FormDeeds.OathDays));
        // A second one that is younger adds to the first count and not to the days.
        Assert.Equal(OathRefusal.None, l.Vows.Swear("unbowed_oath", false)); l.PlayMinutes += Set.KeptDays * day; Assert.Equal(2, Of(Counters.OathsFulfilled)); Assert.Equal(6 + Set.KeptDays, Of(FormDeeds.OathDays));
        // One that is over counts no more days, and what was counted stays.
        foreach (var o in l.Vows.Kept.ToList()) l.Vows.Fails(o.Id); l.PlayMinutes += 9 * day; Assert.Equal(6 + Set.KeptDays, Of(FormDeeds.OathDays)); Assert.Equal(2, Of(Counters.OathsFulfilled));
    }

    /// <summary>An oath against a named foe also needs its fall.</summary>
    [Fact]
    public void AnOathAgainstAFoeCountsOnlyWhenTheFoeHasFallen()
    {
        var def = Set.Oaths.First(o => o.Chooses == "foe"); var (f, _) = Play([def.Id], chosen: "fire_drake"); f.Life.PlayMinutes = 9 * SoulQuests.DayMinutes(Content); f.Advance(0.1);
        Assert.Equal(0, f.Life.Counter(Counters.OathsFulfilled)); f.Life.Vows.Killed(Content.Creatures["fire_drake"]); f.Advance(0.1); Assert.Equal(1, f.Life.Counter(Counters.OathsFulfilled));
    }

    [Fact]
    public void ABlowIsHeldBackOnceAndASecondPressTooSoonDoesNothing()
    {
        var (f, told) = Play(["open_hand"], main: Sword); Assert.Null(f.StartSwing()); Assert.Equal(["open_hand"], told.Warned); f.Advance(0.5); Assert.Null(f.StartSwing()); Assert.Empty(told.Broken); Assert.False(f.Life.Oathbreaker);
        Wait(f, Set.AgainAfterSeconds); Assert.NotNull(f.StartSwing()); Assert.Equal(["open_hand"], told.Broken); Assert.True(f.Life.Oathbreaker); Assert.Single(told.Warned);
        var (bare, quiet) = Play(["open_hand"]); Assert.NotNull(bare.StartSwing()); Assert.Empty(quiet.Warned);
        var (shield, held) = Play(["open_hand"]); shield.Life.Belongings!.Off = new Gear { Kind = "shield", Material = "iron" }; Assert.Null(shield.StartSwing()); Assert.Single(held.Warned);
    }

    [Fact]
    public void AHeavyAttackIsHeldBackWhenItIsDrawnAndOnlyTheBlowBreaksTheOath()
    {
        var (f, told) = Play(["open_hand"], main: Sword); Assert.Equal(SkillUse.Oath, f.StartHeavy()); Assert.False(f.HeavyHeld); Assert.Equal(["open_hand"], told.Warned);
        Wait(f, 2); Assert.Equal(SkillUse.Started, f.StartHeavy()); Wait(f, 0.5); f.LowerHeavy(); Assert.Empty(told.Broken); Wait(f, 2); Assert.Equal(SkillUse.Started, f.StartHeavy()); Assert.NotNull(f.LetHeavyGo()); Assert.Equal(["open_hand"], told.Broken);
        var (bare, quiet) = Play(["open_hand"]); Assert.Equal(SkillUse.Started, bare.StartHeavy()); Assert.NotNull(bare.LetHeavyGo()); Assert.Empty(quiet.Warned); Assert.Empty(quiet.Broken);
    }

    /// <summary>Spells count for the forms that ask for them, with an oath or without, however they are cast.</summary>
    [Fact]
    public void EverySpellOfOnesOwnCountsAmongTheDeeds()
    {
        var (f, _) = Play([], ["ember_bolt", "gust_step", "mana_shield", "ember_touch"]); var cast = 0;
        void Counts() => Assert.Equal(++cast, f.Life.Counter(FormDeeds.SpellsCast)); void Ready() { Wait(f, 40); f.Life.Motes = f.MaxMotes; }
        Assert.Equal(SkillUse.Started, f.StartSkill("ember_bolt", [])); Wait(f, 1); Assert.NotNull(f.Release()); Counts(); Ready();
        Assert.Equal(SkillUse.Started, f.StartSkill("gust_step", [])); Counts(); Ready();
        Assert.Equal(SkillUse.Started, f.StartSkill("mana_shield", [])); Counts(); Ready();
        Assert.Equal(SkillUse.Started, f.StartSkill("ember_touch", [Foe()])); Counts();
        Assert.True(f.Life.DistinctItems(FormDeeds.AspectsCast)!.Count > 1);
    }

    private static (LiveCombat F, Told Told, HeldQuest Quest) Promising(string id, bool promise)
    {
        var (f, told) = Play(["true_word"]); foreach (var s in f.Life.Standings.Values) s.Now = 30; f.Life.Quests.Board.Add(id); Assert.Equal(QuestUse.Done, f.Take(Content.Quests.ById[id], promise)); return (f, told, Quests.Holds(f.Life, id)!);
    }

    [Fact]
    public void ALieIsHeldBackOnceAndTheNextOneBreaksTheTrueWord()
    {
        var (f, told) = Play(["true_word"]); var who = Content.People.ById["posy_millard"]; var asked = new RequestDef { Id = "a_favor", Size = "great" }; var lie = Content.People.Manners.Single(m => m.Kind == "lie"); var plain = Content.People.Manners.First(m => m.Kind is null);
        Assert.Equal(TalkUse.Oath, f.Ask(who, asked, lie).Use); Assert.Equal(["true_word"], told.Warned); Assert.False(f.Asked(who, asked)); Assert.Empty(f.Life.Wrongs);   // nothing was said, so the day's try is still there
        Assert.Equal(TalkUse.Done, f.Ask(who, asked, plain).Use); Assert.Empty(told.Broken);
        Assert.Equal(TalkUse.Done, f.Ask(who, new RequestDef { Id = "another", Size = "great" }, lie).Use); Assert.Equal(["true_word"], told.Broken); Assert.True(f.Life.Oathbreaker);   // while they talk the clock of a fight stands still
        var (free, quiet) = Play(["open_hand"]); Assert.Equal(TalkUse.Done, free.Ask(who, asked, lie).Use); Assert.Empty(quiet.Warned);
    }

    [Fact]
    public void ABrokenPromiseBreaksTheTrueWordAndAnOrdinaryQuestMayBeGivenUp()
    {
        var (f, told, quest) = Promising("fence", promise: true); f.GiveUp(quest); Assert.Equal(["true_word"], told.Broken); Assert.Empty(told.Warned);
        var (kept, quiet, other) = Promising("fence", promise: false); kept.GiveUp(other); Assert.Empty(quiet.Broken); Assert.False(kept.Life.Oathbreaker);
    }

    [Fact]
    public void OnlyAKeptPromiseCountsTowardOathkeeper()
    {
        foreach (var promise in new[] { true, false })
        {
            var (f, _, quest) = Promising("fence", promise); var def = Content.Quests.ById["fence"]; Assert.Equal(QuestUse.Done, f.Use(quest, def.Steps[quest.Step].Ways.Single(w => w.Id == "turnips"), "far_meadow_edge")); Assert.NotNull(f.Choose(quest, def.Endings.Single(e => e.Id == "hide")));
            Assert.Equal(promise ? 1 : 0, f.Life.Vows.Kept.Single().Count);
        }
    }

    [Fact]
    public void ASpellOnATechniqueIsAWeaveAsWell()
    {
        var (f, told) = Play(["null_oath"], ["ember_bolt", "power_strike"], main: Sword); WillArts.Train(f.Life, 3); WillArts.Train(f.Life, 3, "magic"); f.Life.Skills["spellblade"] = new SkillState { Id = "spellblade" }; Assert.True(f.Carry("power_strike", "ember_bolt"));
        var foe = Foe(); f.Engage(foe); f.FillWill(); var motes = f.Life.Motes; Assert.Equal(SkillUse.Oath, f.StartSkill("power_strike", [foe])); Assert.Equal(["null_oath"], told.Warned); Assert.Equal(motes, f.Life.Motes);
        Wait(f, 2); f.FillWill(); Assert.Equal(SkillUse.Started, f.StartSkill("power_strike", [foe])); Assert.Empty(told.Broken); f.Advance(0.3); f.TechniqueLands(foe); Assert.Equal(["null_oath"], told.Broken);
    }

    [Fact]
    public void ACastIsWarnedOfWhenItBeginsAndBreaksTheOathWhenItIsFinished()
    {
        var (f, told) = Play(["null_oath"], ["ember_bolt"]); var motes = f.Life.Motes; Assert.Equal(SkillUse.Oath, f.StartSkill("ember_bolt", [])); Assert.Equal(["null_oath"], told.Warned); Assert.Equal(motes, f.Life.Motes); Assert.False(f.Casting);
        Wait(f, 2); Assert.Equal(SkillUse.Started, f.StartSkill("ember_bolt", [])); Assert.Empty(told.Broken); f.StartDodge(); Assert.False(f.Casting); Wait(f, 2); Assert.Null(f.Release()); Assert.Empty(told.Broken);   // let go
        Assert.Equal(SkillUse.Started, f.StartSkill("ember_bolt", [])); Wait(f, 1); Assert.NotNull(f.Release()); Assert.Equal(["null_oath"], told.Broken);
        var (one, fine) = Play(["one_flame"], ["ember_bolt", "gust_step"], "fire"); Assert.Equal(SkillUse.Started, one.StartSkill("ember_bolt", [])); Wait(one, 1); Assert.NotNull(one.Release()); Wait(one, 2); Assert.Empty(fine.Warned); Assert.Equal(1, one.Vows.Kept.Single().Count);
        Assert.Equal(SkillUse.Oath, one.StartSkill("gust_step", [])); Wait(one, 2); Assert.Equal(SkillUse.Started, one.StartSkill("gust_step", [])); Assert.Equal(["one_flame"], fine.Broken);
    }

    [Fact]
    public void WhatCostsWillIsATechniqueAndASpellIsNot()
    {
        var (f, told) = Play(["weavers_oath"], ["battle_cry", "ember_bolt"], main: Sword); var foe = Foe(); f.Engage(foe); f.FillWill(); Assert.NotNull(f.StartSwing()); Wait(f, 2); f.FillWill(); Assert.Equal(SkillUse.Oath, f.StartSkill("battle_cry", [foe])); Assert.Equal(["weavers_oath"], told.Warned);
        Wait(f, 2); Assert.Equal(SkillUse.Started, f.StartSkill("ember_bolt", [])); Wait(f, 1); f.Release(); Assert.Equal(1, f.Vows.Kept.Single().Count); Wait(f, 2); f.FillWill(); Assert.Equal(SkillUse.Started, f.StartSkill("battle_cry", [foe])); Assert.Equal(["weavers_oath"], told.Broken);
    }

    [Fact]
    public void NobodyIsWarnedOfWhatCouldNotHappenAnyway()
    {
        var (f, told) = Play(["weavers_oath"], ["battle_cry"]); Assert.Equal(SkillUse.NoTarget, f.StartSkill("battle_cry", [])); f.Engage(Foe()); f.Advance(0.1);
        var (magic, quiet) = Play(["null_oath"], ["ember_bolt"]); magic.Life.Motes = 0; Assert.Equal(SkillUse.NotEnoughMotes, magic.StartSkill("ember_bolt", [])); Assert.Empty(told.Warned); Assert.Empty(quiet.Warned);
    }

    [Fact]
    public void DraughtsAndBandagesAreHeldBackButFoodIsNot()
    {
        var (f, told) = Play(["iron_body"]); var own = f.Life.Belongings!.Goods; own["bandage"] = 2; own["mana_draught"] = 1; Assert.Equal(ItemUse.NoNeed, f.Use("bandage")); f.Life.Hp = 5; f.Life.Motes = 0; Assert.Equal(ItemUse.Done, f.Use("mana_draught")); Wait(f, 5); Assert.Empty(told.Warned);
        f.Life.Hp = 5; Assert.Equal(ItemUse.Oath, f.Use("bandage")); Assert.Equal(2, own["bandage"]); Wait(f, 2); f.Life.Hp = 5; Assert.Equal(ItemUse.Done, f.Use("bandage")); Assert.Equal(["iron_body"], told.Broken);
    }

    [Fact]
    public void OnlyTheDeathOfSomebodyWhoSpeaksBreaksTheGentlePath()
    {
        var (f, told) = Play(["gentle_path"]); void Kill(Foe foe) { f.Engage(foe); Wait(f, 2); foe.Hp = 0.001; f.StartSwing(); f.SwingLands(foe); Assert.False(foe.Alive); Wait(f, 2); }
        Kill(Foe()); Assert.Empty(told.Broken); Kill(Foe("bandit")); Assert.Equal(["gentle_path"], told.Broken); Assert.Empty(told.Warned); Assert.True(f.Life.Oathbreaker);
    }

    /// <summary>A burn that already runs would otherwise break the oath of whoever wanted to spare them.</summary>
    [Fact]
    public void NothingGoesOnHurtingWhoeverHasKnelt()
    {
        var (f, told) = Play(["gentle_path"]); var foe = Foe("bandit", 1000); foe.ForQuest = "any";   // one that always kneels
        f.Engage(foe); f.Inflict(foe, "bleed", 4); f.Inflict(foe, "burn", 4); foe.Hp = 1000 * Content.Config.Spec.Sparing.BelowHp + 1; for (var i = 0; i < 100 && !foe.GaveUp && foe.Alive; i++) { Wait(f, 0.5); f.StartSwing(); f.SwingLands(foe); }
        Assert.True(foe.GaveUp); Assert.True(foe.Alive); var left = foe.Hp; Wait(f, 20); Assert.True(foe.Spared); Assert.Equal(left, foe.Hp); Assert.Empty(told.Broken);
    }

    [Fact]
    public void ARetreatIsForgivenOnceAndAFoeThatTurnsBackIsNone()
    {
        var there = new Place(); var (f, told) = Play(["unbowed_oath"]); f.Ground = there; void Leave(double meters, bool came = true) { var foe = Foe(); there.Me = default; if (came) f.Engage(foe); else { f.StartSwing(); f.SwingLands(foe); } Wait(f, 1); if (came) f.FoeStrikes(foe, true); Wait(f, 0.2); there.Me = (meters, 0, 0); f.Life.Hp = LifeEngine.Derive(f.Life).MaxHp; Wait(f, 60); Assert.False(f.InFight); }
        Leave(3); Leave(40, came: false); Assert.Empty(told.Warned); f.Away = true; Leave(40); f.Away = false; Assert.Empty(told.Warned); Leave(40); Assert.Equal(["unbowed_oath"], told.Warned); Assert.Empty(told.Broken); Leave(40); Assert.Equal(["unbowed_oath"], told.Broken);
    }

    [Fact]
    public void AMinuteOfSunIsTooMuchAndAMomentOfShadeDoesNotHelp()
    {
        var night = false; var (f, told) = Play(["night_oath"]); f.AtNight = () => night; f.UnderSky(Weather.Rain); Wait(f, 50); Assert.InRange(Assert.Single(f.OathsInDanger).SecondsLeft, 9, 11); f.Roofed = true; Wait(f, 3); Assert.InRange(Assert.Single(f.OathsInDanger).SecondsLeft, 9, 11);
        f.Roofed = false; Wait(f, 5); Assert.InRange(Assert.Single(f.OathsInDanger).SecondsLeft, 4, 6); f.Roofed = true; Wait(f, 6); Assert.Empty(f.OathsInDanger); f.Roofed = false; night = true; Wait(f, 90); Assert.Empty(f.OathsInDanger); night = false; f.UnderSky(null); Wait(f, 90); Assert.Empty(told.Broken);
        f.UnderSky(Weather.Clear); Wait(f, 61); Assert.Equal(["night_oath"], told.Broken); Assert.Empty(f.OathsInDanger);
    }

    [Fact]
    public void TheDeedOfAnOathOpensItsSkill()
    {
        var (f, told) = Play(["open_hand"]); f.Vows.Kept.Single().Count = 99; var foe = Foe(); f.Engage(foe); Wait(f, 2); foe.Hp = 0.001; f.StartSwing(); f.SwingLands(foe); Assert.Equal(["empty_hand"], told.Learned); Assert.True(f.Life.Skills.ContainsKey("empty_hand")); Assert.True(f.Powers.FavorsAll("unarmed"));
        var (weaver, learned) = Play(["weavers_oath"], ["ember_bolt"]); weaver.Vows.Kept.Single().Count = 499; weaver.StartSkill("ember_bolt", []); Wait(weaver, 1); weaver.Release(); Assert.Equal(["pure_weaver"], learned.Learned); weaver.Life.Belongings!.Suit = new Gear { Kind = "plate", Material = "iron" }; Assert.True(weaver.StabilityOf("ember_bolt") >= 0.9);
        var (flame, none) = Play(["one_flame"], ["ember_bolt"], "fire"); flame.Vows.Kept.Single().Count = 999; flame.StartSkill("ember_bolt", []); Wait(flame, 1); flame.Release(); Assert.Equal(["purity"], none.Learned);
    }

    [Fact]
    public void AnOathMakesAffinityGrowAndNoExperience()
    {
        double Gain(string? oath, string tag, out double xp) { var l = NewLife(); if (oath is not null) l.Vows.Swear(oath, true); xp = LifeEngine.AddEvent(l, [tag], 10, 1, "x", 1, 1).Xp; return l.Current[tag]; }
        Assert.Equal(1.5, Gain("night_oath", "stealth", out var with) / Gain(null, "stealth", out var without), 9); Assert.Equal(without, with); Assert.Equal(Gain(null, "fire", out _), Gain("night_oath", "fire", out _));
        double Learns(string? oath, string skill) { var l = NewLife(); if (oath is not null) l.Vows.Swear(oath, true); l.Skills[skill] = new SkillState { Id = skill }; LifeEngine.Practice(l, skill, 10); return l.Skills[skill].Points; }
        Assert.Equal(1.5, Learns("null_oath", "battle_cry") / Learns(null, "battle_cry"), 9); Assert.Equal(1, Learns("null_oath", "ember_bolt") / Learns(null, "ember_bolt"), 9); Assert.Equal(1, Learns("open_hand", "battle_cry") / Learns(null, "battle_cry"), 9);
    }

    [Fact]
    public void AnOathMayHalveADeed()
    {
        bool Earned(bool sworn) { var l = NewLife(); l.Counters["unseen_minutes"] = 5; LifeEngine.CheckUnlocks(l); Assert.False(l.Skills.ContainsKey("shadow_meld")); var f = new LiveCombat(Content, l, Content.Regions["sunfields"], new Random(1)); if (sworn) Assert.Equal(OathRefusal.None, f.Swear("night_oath")); else LifeEngine.CheckUnlocks(l); return l.Skills.ContainsKey("shadow_meld"); }
        Assert.True(Earned(true)); Assert.False(Earned(false));
    }

    [Fact]
    public void PurityGivesASpellAQuarterMoreAtMost()
    {
        double Hit(string id, params string[] more) { var (f, _) = Play([], [id, .. more]); var foe = Foe(); f.Engage(foe); Assert.Equal(SkillUse.Started, f.StartSkill(id, [foe])); Wait(f, 0.5); return f.BoltLands(f.Release()!, foe); }
        Assert.Equal(1.25, Hit("tide_bolt", "purity") / Hit("tide_bolt"), 6); Assert.Equal(1, Hit("ember_bolt", "purity") / Hit("ember_bolt"), 6);   // a third would be too much, and a Basic spell at its limit gains nothing
    }

    [Fact]
    public void WhatWaitsCanNotBeSworn()
    {
        var (f, _) = Play([]); Assert.Equal(OathRefusal.Waits, f.Swear("lone_road")); Assert.Equal(OathRefusal.Waits, f.Swear("shield_oath")); Assert.Equal(OathRefusal.None, Play([], shared: new SharedFight()).F.Swear("shield_oath")); Assert.Equal(OathRefusal.Waits, Play([], shared: new SharedFight()).F.Swear("beggars_oath")); Assert.Equal(OathRefusal.Choose, f.Swear("one_flame")); Assert.Equal(OathRefusal.Choose, f.Swear("one_flame", "water")); Assert.Equal(OathRefusal.None, Play([], ["tide_bolt"]).F.Swear("one_flame", "water"));
        var (busy, _) = Play([]); busy.Engage(Foe()); Assert.Equal(OathRefusal.NotFree, busy.Swear("open_hand")); Assert.Equal((13, 10), (Oaths.Offered(Content, false).Count(), Oaths.Offered(Content, true).Count()));
    }

    [Fact]
    public void AMirrorHoldsBackAndBreaksNothing()
    {
        var (f, told) = Play(["open_hand"], shared: new SharedFight { Mirror = true }, main: Sword); Assert.Null(f.StartSwing()); Assert.Equal(["open_hand"], told.Warned); Wait(f, 2); Assert.NotNull(f.StartSwing()); Assert.Empty(told.Broken); Assert.False(f.Life.Oathbreaker);
        f.Say(Said.OathBroken, "open_hand", 0, null); Assert.Equal(["open_hand"], told.Broken); f.ShowOaths([("night_oath", 12)]); f.Advance(0.1); Assert.Equal(12, f.OathsInDanger[0].SecondsLeft);
    }

    [Fact]
    public void NobodyWhoHatesAnOathbreakerThinksBetterOfThem()
    {
        var (f, _) = Play(["open_hand"], main: Sword); var l = f.Life; l.Standings["temple_of_the_dawn"].Now = 40; f.StartSwing(); Wait(f, 2); f.StartSwing(); Assert.Equal(-20, l.Standings["temple_of_the_dawn"].Now);
        Assert.DoesNotContain(Reputation.Deed(l, "temple_of_the_dawn", 5), c => c.Faction == "temple_of_the_dawn"); Assert.Equal(-20, l.Standings["temple_of_the_dawn"].Now); Assert.Contains(Reputation.Deed(l, "temple_of_the_dawn", -5), c => c.Faction == "temple_of_the_dawn" && c.By < 0);
    }

    [Fact]
    public void AGuardianTakesTheBlowThatWouldEndAnAlly()
    {
        var foe = Foe("bandit"); var (ally, _) = Play([], shared: new SharedFight()); var (guard, _) = Play([], ["guardians_vow"], shared: new SharedFight()); var stirred = new List<string>(); guard.SkillStirred += stirred.Add; ally.StoodInFor = (by, bare) => guard.StandsIn(by, bare, 8);
        BlowOutcome Struck(LiveCombat f, double hp) { f.Life.Hp = hp; Wait(f, 3); f.Life.Hp = hp; f.Engage(foe); foe.NextAttack = 0; var blow = f.FoeStrikes(foe, true); Assert.NotNull(blow); return blow.Value.Outcome; }
        Struck(ally, 0.5); Assert.True(ally.Fallen); Assert.Empty(stirred);   // nobody has vowed anything

        (ally, _) = Play([], shared: new SharedFight()); ally.StoodInFor = (by, bare) => guard.StandsIn(by, bare, 8); var motes = guard.Life.Motes; Assert.Equal(SkillUse.Started, guard.StartSkill("guardians_vow", [])); Assert.True(guard.Vowing); Assert.Equal(motes, guard.Life.Motes);
        var most = guard.Life.Hp; Struck(ally, most); Assert.Equal(most, guard.Life.Hp); Assert.True(guard.Vowing);   // a blow that doesn't end the ally is theirs
        Struck(ally, 0.5); Assert.False(ally.Fallen); Assert.Equal(0.5, ally.Life.Hp, 9); Assert.InRange(guard.Life.Hp, 0.01, most - 0.01); Assert.False(guard.Vowing); Assert.Equal(["guardians_vow"], stirred); Assert.True(guard.InFight);
        Assert.Equal(SkillUse.Busy, guard.StartSkill("guardians_vow", [])); Struck(ally, 0.5); Assert.True(ally.Fallen);   // once in a fight
    }

    [Fact]
    public void ADeathSaveOfTheAllysOwnComesFirstAndTheVowSurvivesASave()
    {
        var foe = Foe("bandit"); var (guard, _) = Play([], ["guardians_vow"], shared: new SharedFight()); guard.StartSkill("guardians_vow", []); var bytes = Keeper.Save(Content, SavedGame.PlayFormat, guard.Keep); var (again, _) = Play([], ["guardians_vow"], shared: new SharedFight()); Assert.False(again.Vowing); Keeper.Load(Content, bytes, SavedGame.PlayFormat, again.Keep); Assert.True(again.Vowing);
        Assert.False(again.StandsIn(foe, 10, 11)); Assert.True(again.Vowing); again.Life.Hp = 3; Assert.True(again.StandsIn(foe, 1e6, 10)); Assert.Equal(1, again.Life.Hp); Assert.False(again.Fallen);
        var (ally, _) = Play([], ["undying_will"], shared: new SharedFight()); var asked = 0; ally.StoodInFor = (_, _) => { asked++; return true; }; ally.Life.Hp = 0.5; Wait(ally, 1); ally.Life.Hp = 0.5; ally.Engage(foe); foe.NextAttack = 0; Assert.NotNull(ally.FoeStrikes(foe, true)); Assert.False(ally.Fallen); Assert.Equal(0, asked);
    }
}
