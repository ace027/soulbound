using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Oaths: swearing, keeping, breaking, and what they give. Rules only, nothing in the game uses them yet.</summary>
public class OathTests
{
    private static readonly ContentSet C = Content;
    private static (LifeState Life, Oaths Now) Life(string race = "human", SoulSkills? soul = null) { var l = NewLife(race); return (l, new Oaths(l, new(), soul)); }
    /// <summary>A life whose soul has something to avenge.</summary>
    private static void Slain(LifeState l, string by) { var soul = new SoulRecord(); SoulQuests.Note(soul.Story, SoulTally.KilledBy, by); l.BelongTo(soul); }
    private static (LifeState Life, Oaths Now) With(string oath, string? chosen = null, bool atBirth = true, string race = "human") { var (l, now) = Life(race); if (!atBirth) l.Skills["ember_bolt"] = new() { Id = "ember_bolt" }; if (chosen is not null && C.Creatures.ContainsKey(chosen)) Slain(l, chosen); if (chosen is not null && l.Standings.TryGetValue(chosen, out var s)) s.Now = 95; Assert.Equal(OathRefusal.None, now.Swear(oath, atBirth, chosen)); return (l, now); }

    // ---- swearing ----------------------------------------------------------------------------------------

    [Fact]
    public void ALifeHoldsTwoOathsAndNoOneTwice()
    {
        var (_, now) = Life(); Assert.Equal(OathRefusal.FirstLife, now.CanSwear("open_hand", atBirth: true, firstLife: true)); Assert.Equal(OathRefusal.None, now.CanSwear("open_hand", atBirth: false, firstLife: true));
        Assert.Equal(OathRefusal.None, now.Swear("open_hand", true)); Assert.Equal(OathRefusal.Sworn, now.Swear("open_hand", false)); Assert.Equal(OathRefusal.None, now.Swear("true_word", false)); Assert.Equal(OathRefusal.Full, now.Swear("iron_body", false));
        now.Fails("true_word"); Assert.Equal(OathRefusal.None, now.Swear("iron_body", false));   // one that is over makes room
    }

    [Fact]
    public void AnOathThatCostsTheBodyNothingIsRefused()
    {
        OathRefusal On(string race, string oath, string? chosen = null) => Life(race).Now.CanSwear(oath, true, chosen);
        Assert.Equal([OathRefusal.CostsNothing, OathRefusal.CostsNothing, OathRefusal.CostsNothing], new[] { On("wolf", "open_hand"), On("wolf", "true_word"), On("wolf", "iron_body") }); Assert.Equal(OathRefusal.CostsNothing, On("wisp", "weavers_oath")); Assert.Equal(OathRefusal.CostsNothing, On("clay_golem", "iron_body")); Assert.Equal(OathRefusal.CostsNothing, On("skeleton", "hunters_oath"));
        Assert.All(C.Oaths.Oaths.Where(o => o.Chooses is null), o => Assert.Equal(OathRefusal.None, On("human", o.Id)));
    }

    [Fact]
    public void SomeOathsCantStandTogether()
    {
        foreach (var (one, other) in (ReadOnlySpan<(string, string)>)[("null_oath", "weavers_oath"), ("null_oath", "one_flame"), ("lone_road", "shield_oath"), ("lone_road", "sworn_service")])
            foreach (var (first, second) in (ReadOnlySpan<(string, string)>)[(one, other), (other, one)])
            {
                string? Name(string id) => C.Oaths.ById[id].Chooses switch { "aspect" => "fire", "faction" => "the_crown", _ => null };
                var (l, now) = Life(); l.Standings["the_crown"].Now = 95; Assert.Equal(OathRefusal.None, now.Swear(first, true, Name(first))); Assert.Equal(OathRefusal.NotWithAnother, now.Swear(second, true, Name(second)));
            }
        Assert.Equal(OathRefusal.NotFree, Life().Now.CanSwear("lone_road", false, free: false));
    }

    [Fact]
    public void WhatAnOathNamesHasToFit()
    {
        var (l, now) = Life(); Assert.Equal(OathRefusal.Choose, now.CanSwear("one_flame", true)); Assert.Equal(OathRefusal.Choose, now.CanSwear("one_flame", true, "ice")); Assert.Equal(OathRefusal.None, now.CanSwear("one_flame", true, "water"));
        // At a shrine it is one of a spell the life knows.
        Assert.Equal(8, now.Aspects(atBirth: true).Count()); Assert.Empty(now.Aspects(atBirth: false)); l.Skills["ember_bolt"] = new() { Id = "ember_bolt" }; Assert.Equal(["fire"], now.Aspects(atBirth: false)); Assert.Equal(OathRefusal.Choose, now.CanSwear("one_flame", false, "water")); Assert.Equal(OathRefusal.None, now.CanSwear("one_flame", false, "fire"));
        Assert.Equal(OathRefusal.Choose, now.CanSwear("vengeance_oath", true, "fire_drake")); Slain(l, "fire_drake"); Assert.Equal(OathRefusal.Choose, now.CanSwear("vengeance_oath", true, "forest_wolf")); Assert.Equal(OathRefusal.None, now.CanSwear("vengeance_oath", true, "fire_drake")); Assert.Equal(OathRefusal.Choose, now.CanSwear("sworn_service", true, "the_crown")); l.Standings["the_crown"].Now = 90; Assert.Equal(OathRefusal.None, now.CanSwear("sworn_service", true, "the_crown"));
    }

    // ---- breaking ----------------------------------------------------------------------------------------

    [Fact]
    public void ADeliberateActIsHeldBackOnceAndThenBreaksTheOath()
    {
        var (l, now) = With("null_oath"); l.Standings["temple_of_the_dawn"].Now = 40; l.Standings["dwarf_holds"].Now = -45; var crown = l.Standings["the_crown"].Now;
        Assert.Equal(["null_oath"], now.Against(OathAct.Weave, "fire")); var first = now.Does(OathAct.Weave, "fire"); Assert.True(first.HeldBack); Assert.False(first.Broke); Assert.False(l.Oathbreaker);
        var second = now.Does(OathAct.Weave, "fire"); Assert.True(second.Broke); Assert.Equal(["null_oath"], second.Oaths); Assert.Equal((true, 5), (l.Oathbreaker, l.Cruelty)); Assert.Equal("oathbreaker", Titles.Shown(l));
        Assert.Equal((-20, -45, crown), (l.Standings["temple_of_the_dawn"].Now, l.Standings["dwarf_holds"].Now, l.Standings["the_crown"].Now)); Assert.Equal(1, now.Mastery(["crush"])); Assert.Equal(OathRefusal.Oathbreaker, now.CanSwear("open_hand", false));
        Reputation.Deed(l, "temple_of_the_dawn", 30); Oaths.HoldDown(l); Assert.Equal(-20, l.Standings["temple_of_the_dawn"].Now); Assert.False(now.Does(OathAct.Weave, "fire").Broke);
    }

    [Fact]
    public void ASecondOathGoesOnAfterTheFirstIsBroken()
    {
        var (l, now) = With("true_word"); now.Swear("open_hand", true); now.Does(OathAct.Lie); now.Does(OathAct.Lie); Assert.Equal(["open_hand"], now.Kept.Select(o => o.Id)); Assert.Equal(1.5, now.Affinity("unarmed")); l.PlayMinutes = 120; Assert.Equal(["open_hand"], now.Complete(new()));
    }

    [Fact]
    public void EachOathIsBrokenByItsOwnActOnly()
    {
        foreach (var def in C.Oaths.Oaths.Where(o => o.Chooses is null && o.AfterSeconds is null && o.Id != "wanderers_oath"))
        {
            foreach (var act in OathAct.All.Where(a => a != def.BrokenBy)) { var (l, now) = With(def.Id); now.Does(act, "earth"); now.Does(act, "earth"); Assert.False(l.Oathbreaker); }
            var (life, mine) = With(def.Id); mine.Does(def.BrokenBy, "earth"); Assert.True(mine.Does(def.BrokenBy, "earth").Broke); Assert.True(life.Oathbreaker);
        }
    }

    [Fact]
    public void OneFlameAllowsItsOwnAspectAndNoCompound()
    {
        var (_, now) = With("one_flame", "fire"); Assert.Empty(now.Does(OathAct.Weave, "fire").Oaths); Assert.Empty(now.Against(OathAct.Weave, "fire", "fire")); Assert.True(now.Does(OathAct.Weave, "fire", "earth").HeldBack); Assert.True(now.Does(OathAct.Weave, "fire", "earth").Broke);
    }

    [Fact]
    public void AKillCountsWithoutAskingAndOnlyOfThoseWhoThink()
    {
        var (l, now) = With("gentle_path"); foreach (var id in (string[])["forest_wolf", "skeleton", "stone_sentinel", "poltergeist", "void_husk"]) Assert.False(now.Killed(C.Creatures[id]).Broke); Assert.False(now.Killed(C.Creatures["bandit"], own: false).Broke); Assert.False(l.Oathbreaker);
        Assert.True(now.Killed(C.Creatures["goblin_raider"]).Broke); Assert.True(l.Oathbreaker); Assert.True(With("gentle_path").Now.KilledAPlayer().Broke); Assert.True(With("true_word").Now.Happened(OathAct.Lie).Broke);
        // The Bestiary's list: all humanoids, and these.
        string[] speak = ["goblin_raider", "hobgoblin_captain", "lamia", "ogre", "wight", "banshee", "death_knight", "fae_trickster", "winter_fae_knight", "young_dragon"]; Assert.Equal(speak.Order(), C.Creatures.Values.Where(x => Oaths.Thinks(x) && !x.Tags.Contains("humanoid")).Select(x => x.Id).Order());
    }

    [Fact]
    public void ANamedFoeFulfillsItsOathWhenItFalls()
    {
        var (l, now) = With("vengeance_oath", "fire_drake"); Assert.Equal((1.5, 1), (now.Affinity("fire"), now.Affinity("water"))); l.PlayMinutes = 200; Assert.Empty(now.Complete(new())); Assert.True(now.Does(OathAct.Sleep, "sunfields").HeldBack);
        now.Killed(C.Creatures["fire_drake"], own: false); Assert.False(now.Does(OathAct.Sleep, "sunfields").Broke); Assert.Equal(1, now.Affinity("fire")); Assert.Equal(["vengeance_oath:fire_drake"], now.Complete(new()));
    }

    [Fact]
    public void AWandererSleepsOnceInEachLand()
    {
        var (_, now) = With("wanderers_oath"); Assert.Empty(now.Does(OathAct.Sleep, "sunfields").Oaths); Assert.Empty(now.Does(OathAct.Sleep, "frostreach").Oaths); Assert.True(now.Does(OathAct.Sleep, "sunfields").HeldBack); Assert.True(now.Does(OathAct.Sleep, "sunfields").Broke);
        var (_, later) = Life(); later.Does(OathAct.Sleep, "sunfields"); later.Swear("wanderers_oath", false); Assert.True(later.Does(OathAct.Sleep, "sunfields").HeldBack);   // what came before counts too
    }

    [Fact]
    public void DaylightAndALeftAllyCountInARow()
    {
        var (l, now) = With("night_oath"); Assert.Equal(("night_oath", 10), now.Pass(50, daylight: true).Single()); Assert.Empty(now.Pass(1)); Assert.Equal(1, now.Pass(59, daylight: true).Single().SecondsLeft); Assert.False(l.Oathbreaker); Assert.Empty(now.Pass(2, daylight: true)); Assert.True(l.Oathbreaker);
        var (guard, shield) = With("shield_oath"); Assert.True(shield.LeavesAlly(41, 0.29, true)); Assert.True(shield.LeavesAlly(41, 0, true)); Assert.False(shield.LeavesAlly(40, 0, true) || shield.LeavesAlly(41, 0.3, true) || shield.LeavesAlly(41, 0, false)); shield.Pass(100, daylight: true); shield.Pass(10, allyLeft: true); Assert.False(guard.Oathbreaker);
        shield.Pass(1, allyLeft: true); Assert.True(guard.Oathbreaker); var (kept, sad) = With("shield_oath"); sad.Fails("shield_oath"); Assert.Empty(sad.Kept); Assert.Equal((false, 0), (kept.Oathbreaker, kept.Cruelty)); kept.PlayMinutes = 400; Assert.Empty(sad.Complete(new()));
    }

    [Fact]
    public void ABeggarIsWarnedOnTheFirstEvening()
    {
        var (l, now) = With("beggars_oath"); Assert.Empty(now.DayEnds(50, false).Oaths); Assert.True(now.DayEnds(51, false).HeldBack); Assert.Empty(now.DayEnds(10, false).Oaths); Assert.True(now.DayEnds(0, true).Broke); Assert.True(l.Oathbreaker); Assert.Empty(With("open_hand").Now.DayEnds(900, true).Oaths);
    }

    // ---- what it gives -----------------------------------------------------------------------------------

    [Fact]
    public void ABoostIsHalfForAnOathSwornLaterAndNeverAddsUp()
    {
        double At(string oath, string tag, bool birth, string? chosen = null) => With(oath, chosen, birth).Now.Affinity(tag);
        Assert.Equal([1.5, 1.25, 2, 1.5, 1.25, 1.125], new[] { At("gentle_path", "mercy", true), At("gentle_path", "mercy", false), At("one_flame", "fire", true, "fire"), At("one_flame", "fire", false, "fire"), At("lone_road", "melee", true), At("lone_road", "melee", false) });
        Assert.Equal(1, At("one_flame", "water", true, "fire")); Assert.Equal([1.5, 1.5, 1], new[] { "null", "ice", "melee" }.Select(t => At("weavers_oath", t, true)));
        var (_, now) = With("lone_road"); now.Swear("gentle_path", true); Assert.Equal([1.5, 1.25], new[] { now.Affinity("mercy"), now.Affinity("fire") }); Assert.Equal(1, now.Mastery(["swift"]));
        var (_, will) = With("null_oath"); Assert.Equal((1.5, 1), (will.Mastery([]), will.Affinity("melee"))); var (_, hand) = With("open_hand"); Assert.Equal((1.5, 1), (hand.Mastery(["swift", "pierce"]), hand.Mastery(["pierce"])));
        var (_, serves) = With("sworn_service", "the_crown"); Assert.Equal((1.25, 1), (serves.Standing("the_crown"), serves.Standing("dwarf_holds")));
    }

    [Fact]
    public void OathboundMakesTheNextOathsALittleStronger()
    {
        var (l, now) = With("gentle_path"); l.Titles.Add("oathbound"); l.ChosenTitle = "oathbound"; Assert.Equal(1.55, now.Affinity("mercy"), 9);
    }

    [Fact]
    public void AnOathOpensItsSkillWhileItIsKept()
    {
        var (_, now) = With("open_hand"); for (var i = 0; i < 99; i++) now.Counts(OathCount.UnarmedKill); now.Counts(OathCount.SpellCast); Assert.Empty(now.Opened()); now.Counts(OathCount.UnarmedKill); Assert.Equal(["empty_hand"], now.Opened()); now.Does(OathAct.ArmedBlow); now.Does(OathAct.ArmedBlow); Assert.Empty(now.Opened());
        var (l, iron) = With("iron_body"); l.PlayMinutes = 399; Assert.Empty(iron.Opened()); l.PlayMinutes = 400; Assert.Equal(["iron_ascetic"], iron.Opened());
        var (_, brave) = With("unbowed_oath"); Assert.Equal((3, 50), (brave.Needs("last_stand", 5), brave.Needs("pacifists_grace", 50))); Assert.Equal(25, With("gentle_path").Now.Needs("pacifists_grace", 50));
        Assert.Equal([482, 483, 484, 485, 486, 487], C.Oaths.Oaths.Select(o => o.Opens?.Number ?? 0).Where(n => n >= 482).Order());
    }

    // ---- the end -----------------------------------------------------------------------------------------

    [Fact]
    public void ThreeDaysMakeACompletedOath()
    {
        var (l, now) = Life(); l.PlayMinutes = 100; l.Skills["ember_bolt"] = new() { Id = "ember_bolt" }; now.Swear("one_flame", false, "fire"); l.PlayMinutes = 219; Assert.Empty(now.Complete(new())); Assert.Empty(l.TitlesEarned); l.PlayMinutes = 220; Assert.Equal(["one_flame:fire"], now.Complete(new())); Assert.Contains("oathbound", l.TitlesEarned);
        var soul = new SoulRecord(); soul.Legacy["temple_of_the_dawn"] = 45; var (beggar, poor) = With("beggars_oath"); beggar.PlayMinutes = 120; poor.Complete(soul); Assert.Equal(50, soul.Legacy["temple_of_the_dawn"]);
    }

    [Fact]
    public void UnbrokenOathCarriesTheBoostIntoOneLifeForEachOath()
    {
        var soul = new SoulRecord(); var story = new SoulStory(); story.Skills.Add("unbroken_oath"); SoulSkills Now() => new(C, story);
        (LifeState, Oaths) Born() { var l = LifeEngine.Create(C, C.Races["human"], 0, soul); Now().Begin(l, soul); return (l, new Oaths(l, new(), Now())); }
        void Live(params (string Id, string? Chosen)[] oaths) { var (l, now) = Born(); foreach (var (id, chosen) in oaths) now.Swear(id, true, chosen); l.PlayMinutes = 400; var done = now.Complete(soul); SoulEngine.EndLife(C, soul, l, null); SoulQuests.End(soul, story, l, new(OathsCompleted: done)); }
        Live(("one_flame", "fire"), ("lone_road", null)); var (_, next) = Born(); Assert.Equal([1.25, 1.125], new[] { next.Affinity("fire"), next.Affinity("water") }); Assert.Empty(next.Kept); Assert.Empty(next.Opened());
        Live(("one_flame", "water")); var (_, after) = Born(); Assert.Equal(1, after.Affinity("water")); Assert.Equal(1, after.Affinity("fire"));   // the same oath is never carried twice, whatever it named
        Assert.Equal(2, SoulQuests.Progress(C, story, C.Soul.Quests.Single(q => q.Id == "unbroken")));
    }

    [Fact]
    public void WhatWaitsSaysForWhat() => Assert.Equal(["lone_road", "sworn_service"], C.Oaths.Oaths.Where(o => o.Waits is not null).Select(o => o.Id).Order());
}
