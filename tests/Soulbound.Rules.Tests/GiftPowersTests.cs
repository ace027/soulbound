using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The birthrights that only their rules know, before and after they awaken. Nothing in the game uses them yet.</summary>
public partial class GiftPowersTests
{
    private static readonly ContentSet C = Content;
    private static readonly double Day = SoulQuests.DayMinutes(Content);
    private sealed record One(LifeState Life, GiftRecord Record, GiftPowers Now);

    private static One Born(string birthright, bool awake, string race, params string[] skills)
    {
        var l = NewLife(race); l.Birthright = new BirthrightState { Id = birthright }; foreach (var id in skills) l.Skills[id] = new SkillState { Id = id, LastUsedMinute = 0 };
        var record = new GiftRecord { Awakened = awake }; return new(l, record, new GiftPowers(l, new(l, record), new GeneralPowers(l, new(), new RacePowers(l, new()))));
    }
    private static One With(string birthright, params string[] skills) => Born(birthright, false, "human", skills);
    private static One Awake(string birthright, params string[] skills) => Born(birthright, true, "human", skills);
    /// <summary>One whose birthright has nothing to do with it.</summary>
    private static One Other(params string[] skills) => Awake("rewind", skills);

    // ---- which are dealt ---------------------------------------------------------------------------------

    /// <summary>Those whose form from birth needs something that doesn't exist, with what it is.</summary>
    private static readonly string[] Waiting = ["aspect_born", "bound_thread", "echo_reader", "fair_winds", "glimpse", "green_thumb", "hearthkeeper", "pathless", "teachers_gift", "truthtaste"];
    /// <summary>Those that this has rules for. They are dealt once they are connected.</summary>
    private static readonly string[] RulesOnly = ["appraisers_eye", "backlash_ward", "brewers_instinct", "commanders_voice", "crossroads", "danger_sense", "echo_hearing", "familiar_face", "fault_line", "gentle_hands", "hollow_core", "kindred_spirit", "leyline_child", "living_workshop", "masterwork_spark", "mender", "mote_sight", "old_soul", "second_chance", "silver_tongue", "spell_thief", "spirit_speaker", "steady_forge", "threshold", "thrifty_weave", "treasure_nose", "unbroken"];

    [Fact]
    public void WhatWaitsIsNeverDealt()
    {
        Assert.Equal(Waiting, C.Birthrights.Values.Where(b => b.Waits is not null).Select(b => b.Id).Order()); Assert.All(Waiting.Concat(RulesOnly), id => Assert.False(C.Birthrights[id].Playable));
        var soul = new SoulRecord(); var past = NewLife(); past.PlayMinutes = 600; var dealt = new HashSet<string>();
        for (var seed = 0; seed < 3000; seed++) foreach (var o in Birthrights.Deal(C, soul, C.Races["human"], new PastLife(past, "forest_wolf", []), new Random(seed)).Options) dealt.Add(o.Birthright.Id);
        Assert.True(dealt.Count >= 20); Assert.Empty(dealt.Intersect(Waiting.Concat(RulesOnly)));
        var other = ContentSet.Load(DataDir); other.Birthrights["glimpse"].Playable = true; other.Birthrights["pathless"].Values["x"] = 1; var wrong = ContentValidator.Validate(other); Assert.Contains(wrong, e => e.StartsWith("birthright glimpse: it waits", StringComparison.Ordinal)); Assert.Contains(wrong, e => e.StartsWith("birthright pathless: it waits", StringComparison.Ordinal));
    }

    [Fact]
    public void SomeDoNothingForSomeBodies()
    {
        // What the data says of each race is what the rules of its body say.
        foreach (var race in C.Races.Values)
        {
            var body = RaceSkills.BodyOf(NewLife(race.Id)); var nothing = new List<string>(); if (!Water.NeedsAir(race)) nothing.Add("deep_lungs"); if (race.Category == "spirit") nothing.AddRange(["hollow_core", "leyline_child"]);
            if (C.Config.Spec.Food.NeverHungry.Contains(race.Category)) nothing.Add("iron_gut"); if (body.Immune.Contains("bleed") && body.Immune.Contains("poison")) nothing.Add("thick_blood"); Assert.Equal(nothing.Order(), C.Birthrights.Values.Where(b => !b.Suits(race)).Select(b => b.Id).Order());
        }
        Assert.True(C.Birthrights["deep_lungs"].Suits(C.Races["homunculus"])); Assert.False(C.Birthrights["deep_lungs"].Suits(C.Races["clay_golem"]));   // the only construct that breathes
        // The deal skips them, and the odds it tells are those of the rest. For every other body nothing changes.
        var plain = ContentSet.Load(DataDir); foreach (var b in plain.Birthrights.Values) b.NothingFor = []; var skipped = 0;
        foreach (var race in C.Races.Values) for (var seed = 0; seed < 300; seed++)
        {
            var past = NewLife(); past.PlayMinutes = 600; BirthrightDeal Deal(ContentSet c) => Birthrights.Deal(c, new SoulRecord { Lives = 1 }, race, new PastLife(past, null, [], DeathCause.Drowning), new Random(seed)); var now = Deal(C); var was = Deal(plain);
            Assert.Equal(3, now.Options.Count); Assert.All(now.Options, o => Assert.True(o.Birthright.Suits(race))); Assert.Equal(1, now.GroupOdds.Sum(o => o.Chance), 9);
            if (C.Birthrights.Values.Where(b => b.Playable).All(b => b.Suits(race))) Assert.Equal(was.Options.Select(o => o.Birthright.Id), now.Options.Select(o => o.Birthright.Id)); else if (was.Options.Any(o => !o.Birthright.NothingFor.SequenceEqual(C.Birthrights[o.Birthright.Id].NothingFor))) skipped++;
        }
        Assert.True(skipped > 100);
        var other = ContentSet.Load(DataDir); other.Birthrights["iron_gut"].NothingFor = ["cloud"]; Assert.Contains(ContentValidator.Validate(other), e => e.StartsWith("birthright iron_gut: no body", StringComparison.Ordinal));
    }

    [Fact]
    public void TheChecksKnowThoseWithRules()
    {
        Assert.All(RulesOnly, id => Assert.NotNull(Traits.Of(C, C.Birthrights[id]))); Assert.All(Waiting, id => Assert.Null(Traits.Of(C, C.Birthrights[id])));
        // One that the checks would refuse for a generated skill has to be seen by a person first.
        Assert.All(RulesOnly, id => Assert.DoesNotContain(Interactions.Alone(C, Traits.Of(C, C.Birthrights[id])!), b => b.Always));
    }

    // ---- fights ------------------------------------------------------------------------------------------

    [Fact]
    public void SteadyHandsAimWhileMoving()
    {
        double Of(One one, bool ranged = true, double still = 0, bool first = false, double anyone = .05) => Math.Round(one.Now.CritChance(anyone, ranged, first, still), 9);
        var hands = With("steady_hands"); Assert.Equal((.15, .15, .05), (Of(hands), Of(hands, still: 5), Of(hands, false)));
        var both = With("steady_hands", "steady_aim"); Assert.Equal((.25, .25, .05), (Of(both), Of(both, still: 5), Of(both, false)));   // all of it, and not on top
        var aim = Other("steady_aim"); Assert.Equal((.05, .25), (Of(aim), Of(aim, still: 1))); Assert.Equal(C.GeneralSkills.Caps.CriticalChance, Of(hands, anyone: C.GeneralSkills.Caps.CriticalChance - .01)); Assert.Equal(1, Of(With("steady_hands", "quick_draw"), first: true));
        var awake = Awake("steady_hands").Now; Assert.True(awake.ShotIgnoresArmor(1, true)); Assert.False(awake.ShotIgnoresArmor(.9, true) || awake.ShotIgnoresArmor(5, false) || hands.Now.ShotIgnoresArmor(5, true) || aim.Now.ShotIgnoresArmor(5, true));
    }

    [Fact]
    public void UnbrokenStandsFirmAboveHalfItsWill()
    {
        var one = With("unbroken").Now; Assert.False(one.Staggered(.51, true)); Assert.True(one.Staggered(.5, true)); Assert.True(one.Staggered(1, true, guardBroken: true)); Assert.True(one.Staggered(1, true, parried: true)); Assert.True(Other().Now.Staggered(1, true));
        Assert.Equal((Pressed.Hesitates, 0), one.Feels(Pressed.Hesitates, "a")); var awake = Awake("unbroken").Now;
        Assert.Equal((Pressed.Nothing, 0), awake.Feels(Pressed.Nothing, "a")); Assert.Equal((Pressed.Nothing, 10), awake.Feels(Pressed.Hesitates, "a")); Assert.Equal((Pressed.Nothing, 0), awake.Feels(Pressed.Hesitates, "a")); Assert.Equal((Pressed.Flees, 10), awake.Feels(Pressed.Flees, "b"));
        awake.BeginFight(); Assert.Equal((Pressed.Nothing, 10), awake.Feels(Pressed.Hesitates, "a"));
    }

    [Fact]
    public void HundredHandsRepeatEachTechnique()
    {
        var plan = new TechniquePlan(new() { Form = "arc" }, 30, 0, 40, 10, 3, 10) { Staggers = true, BreaksGuard = true, CutsSpells = true, IgnoresArmor = .5, Everyone = true, Meters = 3 };
        var one = With("hundred_hands").Now; Assert.Null(one.Repeats(plan, 0)); Assert.Equal(6, one.ManyHands(10)); var again = one.Repeats(plan, 15.9)!;
        Assert.Equal((0, 20, 5, 3, 5), (again.Plan.Will, again.Plan.Power, again.Plan.PerHit, again.Plan.Hits, again.Plan.Bleeds)); Assert.False(again.Plan.Staggers || again.Plan.BreaksGuard || again.Plan.CutsSpells); Assert.True(again.Plan.Everyone && again.Plan.IgnoresArmor == .5 && again.Share == .5);
        Assert.Equal((.5, 0), (one.RepeatShare(12), one.RepeatShare(16))); Assert.Null(one.Repeats(plan, 16)); Assert.Null(one.Repeats(plan with { WillPerSecond = 5 }, 12)); Assert.Null(one.Repeats(plan with { Power = 0 }, 12));
        one.BeginFight(); Assert.Equal((0, 6), (one.ManyHands(99.9), one.ManyHands(100)));   // a new fight doesn't make it ready
        var awake = Awake("hundred_hands").Now; awake.BeginFight(); awake.ManyHands(0); Assert.Equal((1, 40), (awake.RepeatShare(1), awake.Repeats(plan, 1)!.Plan.Power)); awake.ManyHands(90); Assert.Equal(.5, awake.RepeatShare(91)); awake.BeginFight(); awake.ManyHands(180); Assert.Equal(1, awake.RepeatShare(181));
        Assert.Equal(0, Other().Now.ManyHands(0));
    }

    // ---- body --------------------------------------------------------------------------------------------

    [Fact]
    public void ThickBloodBleedsSlower()
    {
        var one = With("thick_blood", "clotting"); Assert.Equal((6, 6, 10), (one.Now.Suffers("bleed", 10, 100), one.Now.Suffers("poison", 10, 1), one.Now.Suffers("burn", 10, 100))); Assert.Equal(.5, one.Now.Lasts("bleed", []));   // Clotting's shorter time comes on top
        var awake = Awake("thick_blood").Now; Assert.Equal((6, 2, 0, 0), (awake.Suffers("bleed", 10, 100), awake.Suffers("bleed", 10, 3), awake.Suffers("bleed", 10, 1), awake.Suffers("bleed", 10, .5))); Assert.Equal(6, awake.Suffers("poison", 10, 3)); Assert.Equal(10, Other().Now.Suffers("bleed", 10, 3));
    }

    [Fact]
    public void IronGutEatsMonsters()
    {
        var one = With("iron_gut"); var hp = LifeEngine.Derive(one.Life).MaxHp; Assert.Null(one.Now.Eats(C.Materials["scorpion_meat"])); Assert.Equal(1.05 * hp, LifeEngine.Derive(one.Life).MaxHp, 6); Assert.Equal(0, one.Now.Resists("poison"));
        Assert.True(C.Materials.Values.Count(one.Now.EatsRaw) >= 12); Assert.All(C.Materials.Values.Where(one.Now.EatsRaw), m => Assert.Equal("meat", m.Kind)); Assert.False(Other().Now.EatsRaw(C.Materials["wolf_meat"]) || Born("iron_gut", true, "clay_golem").Now.EatsRaw(C.Materials["wolf_meat"]));
        var awake = Awake("iron_gut"); Assert.Equal("poison", awake.Now.Eats(C.Materials["scorpion_meat"])); Assert.Equal((.25, 0), (awake.Now.Resists("poison"), awake.Now.Resists("water"))); awake.Life.PlayMinutes = 9.9; Assert.Equal("water", awake.Now.Eats(C.Materials["serpent_meat"]));
        Assert.Equal((0, .25), (awake.Now.Resists("poison"), awake.Now.Resists("water"))); awake.Life.PlayMinutes = 19.9; Assert.Equal(0, awake.Now.Resists("water"));
        foreach (var meat in C.Materials.Values.Where(m => m.Kind == "meat")) Assert.Single(C.Creatures.Values, x => (x.Meat ?? x.PlayedMeat) == meat.Id);   // so a meat says which monster it was
    }

    // ---- fate --------------------------------------------------------------------------------------------

    [Fact]
    public void SlowHourglassStretchesTheGoodAndCutsTheBad()
    {
        var one = With("slow_hourglass", "clotting").Now; Assert.Equal((.85, .85, .5), (one.Lasts("stun", []), one.Lasts("burn", []), one.Lasts("bleed", []))); Assert.Equal((13, 10), (one.Keeps(10), one.Gives(10))); var other = Other().Now; Assert.Equal((1, 10, 10), (other.Lasts("stun", []), other.Keeps(10), other.Gives(10)));
        var awake = Awake("slow_hourglass").Now; Assert.Equal((13, 13, 13), (awake.Keeps(10), other.Keeps(10, awake.Gives(10)), one.Keeps(10, awake.Gives(10))));   // never longer twice
        Assert.Equal(0, Born("slow_hourglass", false, "clay_golem", "clotting").Now.Lasts("bleed", []));   // what never begins stays that way
    }

    [Fact]
    public void LoadedDiceChooseADrop()
    {
        var one = With("loaded_dice"); CreatureDef Of(string id) => C.Creatures[id];
        Assert.Equal(["beast_hide"], one.Now.MayDrop(Of("dire_boar"))); Assert.Equal(["drake_scale", "crystal"], one.Now.MayDrop(Of("fire_drake"))); Assert.Equal(["gear", "crystal"], one.Now.MayDrop(Of("battlemage"))); Assert.Equal(["gear"], one.Now.MayDrop(Of("knight"))); Assert.Empty(one.Now.MayDrop(Of("wyvern"))); Assert.Empty(one.Now.MayDrop(Of("slayer")));   // a Champion's gear is a masterwork, and stays luck
        Assert.All(C.Creatures.Values, x => Assert.All(one.Now.MayDrop(x), what => Assert.True(x.Tier != "calamity" && (what == GiftPowers.WornGear || C.Materials[what].Grade is not ("epic" or "legendary" or "heart"))))); Assert.Empty(Other().Now.MayDrop(Of("dire_boar")));
        Assert.Null(one.Now.Drops(Of("wyvern"), "dragonbone", new Random(1))); Assert.Null(one.Now.Drops(Of("dire_boar"), "dragonbone", new Random(1))); Assert.Equal(1, one.Now.UsesLeft);   // what can't be chosen costs nothing
        for (var seed = 0; seed < 200; seed++)
        {
            var day = With("loaded_dice"); var find = day.Now.Drops(Of("dire_boar"), "beast_hide", new Random(seed))!; Assert.Equal((1, 1), (find.Goods["beast_hide"], find.Goods["boar_meat"])); Assert.Null(day.Now.Drops(Of("dire_boar"), "beast_hide", new Random(seed)));   // in place of the roll, never on top
            Assert.Single(With("loaded_dice").Now.Drops(Of("knight"), "gear", new Random(seed))!.Gear); var mage = With("loaded_dice").Now.Drops(Of("battlemage"), "crystal", new Random(seed))!; Assert.True(mage.Goods["crystal"] == 1 && mage.Gear.Count <= 1);
        }
    }

    [Fact]
    public void LoadedDiceWorkOnceADayAndTwiceAwakened()
    {
        var one = With("loaded_dice"); one.Life.PlayMinutes = .9 * Day; Assert.True(one.Now.ChoosesCritical()); Assert.False(one.Now.ChoosesCritical() || one.Now.ChoosesTame(C.Creatures["dire_boar"], TamingBar.None)); one.Life.PlayMinutes = Day; Assert.True(one.Now.ChoosesTame(C.Creatures["dire_boar"], TamingBar.None)); Assert.Equal(0, one.Now.UsesLeft);
        var drops = Awake("loaded_dice"); Find? Hide() => drops.Now.Drops(C.Creatures["dire_boar"], "beast_hide", new Random(1)); Assert.NotNull(Hide()); Assert.Equal((1, false), (drops.Now.UsesLeft, drops.Now.DropLeft)); Assert.Null(Hide()); Assert.True(drops.Now.ChoosesCritical()); drops.Life.PlayMinutes += Day; Assert.NotNull(Hide());   // one drop a day
        var awake = Awake("loaded_dice"); Assert.Equal(2, awake.Now.UsesLeft); Assert.False(awake.Now.ChoosesTame(C.Creatures["roc"], TamingBar.None) || awake.Now.ChoosesTame(C.Creatures["dire_boar"], TamingBar.NeedsBeastMaster));   // one that can only be befriended, and one it couldn't tame
        Assert.True(awake.Now.ChoosesCritical()); Assert.True(awake.Now.ChoosesTame(C.Creatures["dire_boar"], TamingBar.None)); Assert.False(awake.Now.ChoosesCritical()); Assert.False(Other().Now.ChoosesCritical()); awake.Life.PlayMinutes = 3 * Day; Assert.Equal(2, awake.Now.UsesLeft);
        awake.Life.ClockMinutes += 5 * Day; awake.Now.ChoosesCritical(); awake.Now.ChoosesCritical(); awake.Life.ClockMinutes += 5 * Day; Assert.Equal(0, awake.Now.UsesLeft);   // the world's clock runs on while a player is away
    }
}
