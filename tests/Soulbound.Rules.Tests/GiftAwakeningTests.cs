using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Awakening of birthrights: the mastery that days give, the deeds, and the stronger forms. Rules only, nothing in the game uses them yet. Set SOULBOUND_ALL_WORLDS to look for the highest places of 400 seeds in place of 12.</summary>
public class GiftAwakeningTests
{
    private static readonly ContentSet C = Content;
    private static readonly double Day = SoulQuests.DayMinutes(Content);
    private static (LifeState Life, GiftAwakening Gift) With(string birthright, string race = "human") { var l = NewLife(race); l.Birthright = new BirthrightState { Id = birthright }; return (l, new(l, new())); }
    private static void Master(LifeState l) { l.Birthright!.Points = 320; l.Birthright.Level = 10; }
    /// <summary>A life whose birthright has awakened.</summary>
    private static (LifeState Life, GiftAwakening Gift) Awake(string birthright, string race = "human") { var (l, g) = With(birthright, race); Master(l); g.Record.Done = 1e6; for (var i = 0; i < 1000; i++) g.Record.Different.Add($"{i}"); Assert.True(g.Awakens()); return (l, g); }

    // ---- mastery by days ---------------------------------------------------------------------------------

    [Fact]
    public void ABirthrightGrowsWithEveryDayInWhichItDidSomething()
    {
        var (l, g) = With("rewind"); g.Stirred(); g.Stirred(); Assert.Equal(25, l.Birthright!.Points); l.PlayMinutes = Day - 1; g.Stirred(); g.Pass(); Assert.Equal(25, l.Birthright.Points);   // once a day
        l.PlayMinutes = 5 * Day; g.Stirred(); Assert.Equal(50, l.Birthright.Points);   // days without it give nothing
        for (var d = 6; d < 16; d++) { l.PlayMinutes = d * Day; g.Stirred(); } Assert.Equal((300, 9), (l.Birthright.Points, l.Birthright.Level)); l.PlayMinutes = 16 * Day; g.Stirred(); Assert.Equal(10, l.Birthright.Level);   // thirteen days in all
        var deep = With("rewind"); var soul = new SoulRecord { Depth = 5 }; var old = LifeEngine.Create(C, C.Races["human"], 0, soul); old.Birthright = new BirthrightState { Id = "rewind" }; new GiftAwakening(old, new()).Stirred(); Assert.Equal(25 * old.DepthMultiplier, old.Birthright.Points, 9); Assert.True(old.DepthMultiplier > 1);
    }

    [Theory, InlineData("borrowed_time"), InlineData("stubborn_heart")]
    public void OneThatCantShowItselfEveryDayGrowsWithEveryFullDay(string id)
    {
        var (l, g) = With(id); g.Stirred(); g.Pass(); Assert.Equal(0, l.Birthright!.Points); l.PlayMinutes = Day; g.Pass(); g.Pass(); g.Stirred(); Assert.Equal(25, l.Birthright.Points); l.PlayMinutes = 12.5 * Day; g.Pass(); Assert.Equal((300, 9), (l.Birthright.Points, l.Birthright.Level)); l.PlayMinutes = 13 * Day; g.Pass(); Assert.Equal(10, l.Birthright.Level);
        Assert.Equal(["borrowed_time", "stubborn_heart"], C.Birthrights.Values.Where(b => b.EveryDay).Select(b => b.Id).Order());
    }

    // ---- when it happens -----------------------------------------------------------------------------------

    [Fact]
    public void ItAwakensOnceWhenBothAreThereInWhateverOrder()
    {
        var (l, g) = With("deep_lungs"); Assert.False(g.Awakens()); g.Did(much: 1999); Master(l); Assert.False(g.Awakens()); g.Did(much: 1); Assert.True(g.Awakens()); Assert.False(g.Awakens()); Assert.True(g.Record.Awakened); Assert.False(g.Did(much: 5));
        var (m, first) = With("deep_lungs"); first.Did(much: 2000); m.Birthright!.Level = 9; Assert.False(first.Awakens()); Assert.False(first.BreathesWater); Master(m); Assert.True(first.Awakens()); Assert.True(first.BreathesWater);
        var none = new GiftAwakening(NewLife(), new()); none.Stirred(); none.Pass(); Assert.False(none.Did() || none.FightWon(new(99)) || none.Awakens() || none.DeedDone);   // a life without a birthright
    }

    [Fact]
    public void AnEchoStartsAnew()
    {
        var (l, g) = Awake("blink"); Assert.Equal(2, g.BlinkCharges); var next = NewLife(); next.Birthright = new BirthrightState { Id = l.Birthright!.Id, Echo = true }; var echo = new GiftAwakening(next, new());
        Assert.Equal((1, 0.0, false), (echo.BlinkCharges, echo.Done, echo.Awakens())); Master(next); for (var i = 0; i < 30; i++) echo.Did(foeLevel: 1); Assert.True(echo.Awakens());
    }

    // ---- the deeds -----------------------------------------------------------------------------------------

    /// <summary>For each birthright whose deed is a won fight: one that counts, and one that doesn't.</summary>
    public static TheoryData<string, GiftFight, GiftFight> Fights => new()
    {
        { "read_the_blade", new(10) { InARow = 5 }, new(10) { InARow = 4, Stirred = true } }, { "momentum", new(10) { Stacks = 5 }, new(10) { Stacks = 4 } }, { "duelists_call", new(10) { DuelWon = true }, new(10) }, { "lucky_break", new(10) { Stirred = true }, new(10) },
        { "borrowed_time", new(10, .24), new(10, .25) }, { "anchor_point", new(10) { WentBackAt = .24 }, new(10, .1) }, { "rewind", new(10) { GaveBack = .25 }, new(10) { GaveBack = .24 } }, { "second_wind", new(10) { Stirred = true }, new(10) }, { "grudgebearer", new(10) { Marked = "cave_bear" }, new(10) { Marked = "wight" } },
    };

    [Theory, MemberData(nameof(Fights))]
    public void AWonFightCountsOnlyWithTheBirthright(string id, GiftFight good, GiftFight bad)
    {
        var (l, g) = With(id); l.LifeLevel = 15; g.Lost("cave_bear"); Assert.False(g.FightWon(bad)); Assert.False(g.Did(foeLevel: 99)); Assert.True(g.FightWon(good)); Assert.Equal(1, g.Done);
        l.PlayMinutes += Day; g.Lost("cave_bear"); Assert.False(g.FightWon(good with { FoeLevel = 9 })); Assert.True(g.FightWon(good)); Assert.Equal(2, g.Done);   // five levels below is the least
        l.PlayMinutes += Day; g.Lost("cave_bear"); g.Lost("ann"); GiftFight Ann() => id == "grudgebearer" ? good with { Player = "ann", Marked = "ann" } : good with { Player = "ann" };
        Assert.True(g.FightWon(Ann())); l.PlayMinutes += Day; g.Lost("ann"); Assert.False(g.FightWon(Ann())); Assert.Equal(3, g.Done);   // another player counts once in a life
    }

    [Fact]
    public void AGrudgeIsPaidBackOnceAndACatchCountsOnceADay()
    {
        var (_, g) = With("grudgebearer"); g.Lost("wight"); g.Lost("wight"); Assert.True(g.FightWon(new(1) { Marked = "wight" })); Assert.False(g.FightWon(new(1) { Marked = "wight" })); g.Lost("wight"); Assert.True(g.FightWon(new(1) { Marked = "wight" }));
        var (l, w) = With("second_wind"); Assert.True(w.FightWon(new(1) { Stirred = true })); Assert.False(w.FightWon(new(1) { Stirred = true })); l.PlayMinutes = Day; Assert.True(w.FightWon(new(1) { Stirred = true }));
        var (m, h) = With("stubborn_heart"); Assert.True(h.Did()); Assert.False(h.Did()); m.PlayMinutes = Day; Assert.True(h.Did()); m.PlayMinutes = 2 * Day; h.Did(); Assert.True(h.DeedDone);
    }

    [Fact]
    public void DifferentOnesAndFoesNearOnesOwnLevel()
    {
        var (_, g) = With("weatherborn"); Assert.True(g.Did("frostreach")); Assert.False(g.Did("frostreach")); Assert.False(g.Did()); foreach (var land in (string[])["ashlands", "saltmarch"]) g.Did(land); Assert.False(g.DeedDone); g.Did("stormcrown"); Assert.True(g.DeedDone);
        var (l, f) = With("fleetfoot"); l.LifeLevel = 20; Assert.False(f.Did()); Assert.False(f.Did(foeLevel: 14)); Assert.True(f.Did(foeLevel: 15));
        Assert.Equal(["hearthkeeper", "mender", "teachers_gift", "threshold"], C.Birthrights.Values.Where(b => b.Deed.Each == "person").Select(b => b.Id).Order());
    }

    // ---- what a world has ----------------------------------------------------------------------------------

    [Fact]
    public void EveryDeedCanBeDoneInEveryWorld()
    {
        Assert.Equal(64, C.Birthrights.Count); var least = GiftAwakening.Limits.Keys.ToDictionary(k => k, _ => int.MaxValue); var used = C.Birthrights.Values.Select(b => b.Deed.Of).OfType<string>().ToHashSet(); Assert.Equal(least.Keys.Order(), used.Order());
        for (ulong seed = 1; seed <= 400; seed++)
        {
            var world = C.Lands.Facts(seed); foreach (var of in least.Keys) least[of] = Math.Min(least[of], GiftAwakening.Limits[of](C, world));
            foreach (var b in C.Birthrights.Values) if (b.Deed.Of is { } of) Assert.True(GiftAwakening.Limits[of](C, world) >= GiftAwakening.Needs(C, world, b.Deed), $"seed {seed}, {b.Id}: asks for {GiftAwakening.Needs(C, world, b.Deed)} {of}, and there are {GiftAwakening.Limits[of](C, world)}");
            // Foes that some deeds name: an Elite and a Champion, somebody who casts, spirits or undead to speak with.
            var living = WorldDeeds.Creatures(C, world); Assert.Contains(living, x => x.Tier == "elite"); Assert.Contains(living, x => x.Tier == "champion"); Assert.Contains(living, x => x.Tags.Intersect(["spirit", "undead", "magic", "fire", "water", "lightning", "dark"]).Any()); Assert.Contains(living, x => x.Tags.Intersect(["spirit", "undead"]).Any());
        }
        Assert.All(least, x => Assert.True(x.Value >= 1, x.Key)); Assert.True(least["lands"] >= 6 && least["factions"] >= 2);
        Assert.Equal((6, 1, 1, 6, 4, 4, 11, 9), (least["lands"], least["weatherLands"], least["roughLands"], least["damageTypes"], least["beasts"], least["meats"], least["potions"], least["factions"]));   // the poorest worlds, so "all that this world has" is needed
    }

    [Fact]
    public void ALifeInAWorldIsAskedForNoMoreThanItHas()
    {
        var few = Enumerable.Range(1, 400).Select(s => C.Lands.Facts((ulong)s)).First(w => GiftAwakening.Limits["weatherLands"](C, w) < 4); var (l, g) = With("weatherborn"); Assert.Equal(4, g.Needed);
        l.World = new LifeWorld(few.Seed, WorldGround.Version); var there = few.Lands.Where(x => C.Config.Spec.Hazards.Regions[x] is var h && (C.Config.Spec.Hazards.Kinds[h.Sudden].Weather || C.Config.Spec.Hazards.Kinds[h.Creeping].Weather)).ToList(); Assert.Equal(there.Count, g.Needed); foreach (var land in there) g.Did(land); Assert.True(g.DeedDone);
    }

    [Fact]
    public void TheHighestPlaceOfALandIsOneThatAPathLeadsTo()
    {
        var count = Environment.GetEnvironmentVariable("SOULBOUND_ALL_WORLDS") is null ? 12 : 400; var (_, g) = With("featherstep");
        Parallel.For(1, count + 1, seed =>
        {
            var world = WorldGenerator.Build(C.Lands, (ulong)seed); var ground = WorldGround.Of(C.Lands, world);
            foreach (var land in world.Facts.Lands)
            {
                // Somebody who walks along every path of the land gets there, and hardly anywhere higher.
                var top = GiftAwakening.Highest(ground, land); var walked = ground.Ways.SelectMany(w => w.Line.Zip(w.Line.Skip(1), (a, b) => ((a.X + b.X) / 2, (a.Z + b.Z) / 2)).Concat(w.Line.Select(p => (p.X, p.Z)))).Where(p => ground.LandAt(p.Item1, p.Item2) == land && ground.Standable(p.Item1, p.Item2)).Select(p => ground.Height(p.Item1, p.Item2)).ToList();
                Assert.True(walked.Any(h => g.OnTop(h, top)) && walked.Max() < top + 25, $"seed {seed}, {land}: the top is at {top:0} m, and the paths reach {walked.Max():0} m");
            }
        });
        Assert.False(g.OnTop(96.9, 100)); Assert.True(g.OnTop(97, 100)); Assert.True(g.OnTop(140, 100)); Assert.False(With("blink").Gift.OnTop(140, 100));
    }

    // ---- the stronger forms --------------------------------------------------------------------------------

    [Fact]
    public void NothingIsStrongerBeforeItAwakens()
    {
        foreach (var b in C.Birthrights.Values.Where(b => b.Playable))
        {
            var (_, g) = With(b.Id); g.Stacks(5); g.GrowsHard("fire");
            Assert.False(g.BreathEndsStagger || g.Tracks("a", "a") || g.FreeSwift() || g.DuelRestores(99, false) || g.BreathesWater || g.UsesWhileDown("healing_draught") || g.LivesOn() || g.SmellsFear(.1, 1) || g.FromAnyShrine || g.BringsAlly(true) || g.SwapsWithAlly(true) || g.RewindsAll);
            Assert.Equal((1, 0.0, 0.0, 0.0, 0.0, 0.0), (g.BreathsPerFight, g.HoldsBackSeconds(C.Creatures["bandit"]), g.WeatherHeals(10, true, false), g.Resists("fire"), g.CrawlSpeed, g.WallSeconds)); Assert.Equal((10, 5, 20, 1, .05, 0), (g.LeyPrice(10), g.LeySeconds(5), g.MarkSeconds, g.BlinkCharges, g.GlanceChance, g.GlanceWill)); Assert.Null(g.Wave(9, 0)); Assert.Null(g.GlideFalls); Assert.Null(g.Joins("sunfields", true));
        }
    }

    [Fact]
    public void TheFormsThatFight()
    {
        var breath = Awake("second_wind").Gift; Assert.True(breath.BreathsPerFight == 2 && breath.BreathEndsStagger); var blade = Awake("read_the_blade").Gift; Assert.Equal((1, 1, 0), (blade.HoldsBackSeconds(C.Creatures["bandit"]), blade.HoldsBackSeconds(C.Creatures["knight"]), blade.HoldsBackSeconds(C.Creatures["slayer"])));
        var grudge = Awake("grudgebearer").Gift; Assert.True(grudge.Tracks("sunfields", "sunfields")); Assert.False(grudge.Tracks("ashlands", "sunfields"));
        var run = Awake("momentum").Gift; run.Stacks(4); Assert.False(run.FreeSwift()); run.Stacks(5); run.Stacks(5); Assert.True(run.FreeSwift()); run.Stacks(5); Assert.False(run.FreeSwift()); run.Stacks(0); run.Stacks(5); Assert.True(run.FreeSwift());
        var (l, duel) = Awake("duelists_call"); l.LifeLevel = 10; Assert.True(duel.DuelRestores(10, false)); Assert.False(duel.DuelRestores(9, false)); Assert.False(duel.DuelRestores(30, true));
        var cat = Awake("cats_fall").Gift; Assert.Null(cat.Wave(4.9, 0)); Assert.Equal((12, 4), cat.Wave(5, 0)); Assert.Null(cat.Wave(20, 9.9)); Assert.NotNull(cat.Wave(20, 10));
        var luck = Awake("lucky_break").Gift; Assert.Equal((.1, 5), (luck.GlanceChance, luck.GlanceWill)); var nose = Awake("keen_nose").Gift; Assert.True(nose.SmellsFear(.49, 20)); Assert.False(nose.SmellsFear(.5, 5) || nose.SmellsFear(.1, 20.1)); Assert.True(Awake("rewind").Gift.RewindsAll);
        var (m, skin) = Awake("second_skin"); skin.GrowsHard("fire"); Assert.Equal((.3, 0), (skin.Resists("fire"), skin.Resists("ice"))); m.PlayMinutes = Day - 1; skin.GrowsHard("ice"); Assert.Equal((0, .3), (skin.Resists("fire"), skin.Resists("ice"))); m.PlayMinutes = 2 * Day - 1; Assert.Equal(0, skin.Resists("ice"));
    }

    [Fact]
    public void TheFormsThatSaveALife()
    {
        var (l, minute) = Awake("borrowed_time"); l.Hp = 0; Assert.True(minute.LivesOn()); Assert.True(LifeEngine.IsDriftTouched(l)); Assert.Equal(.25 * LifeEngine.Derive(l).MaxHp, l.Hp, 9);
        var heart = Awake("stubborn_heart").Gift; Assert.Equal(1, heart.CrawlSpeed); Assert.False(heart.UsesWhileDown("revival_potion") || heart.UsesWhileDown("oak") || heart.UsesWhileDown("no_such_thing")); Assert.True(heart.UsesWhileDown("healing_draught")); Assert.False(heart.UsesWhileDown("smoke_bomb")); heart.Fell(); Assert.True(heart.UsesWhileDown("smoke_bomb"));
        var born = Awake("weatherborn").Gift; Assert.Equal(.01, born.WeatherHeals(10, true, false), 9); Assert.Equal(0, born.WeatherHeals(10, false, false) + born.WeatherHeals(10, true, true));
    }

    [Fact]
    public void TheFormsThatMoveAndBefriend()
    {
        var way = Awake("wayfinder").Gift; Assert.Equal((0, 1, true), (way.LeyPrice(10), way.LeySeconds(5), way.FromAnyShrine)); Assert.Equal(3, Awake("featherstep").Gift.GlideFalls); Assert.Equal(1.5, Awake("fleetfoot").Gift.WallSeconds); Assert.Equal(2, Awake("blink").Gift.BlinkCharges);
        var mark = Awake("anchor_point").Gift; Assert.Equal(120, mark.MarkSeconds); Assert.False(mark.BringsAlly(false)); Assert.True(mark.BringsAlly(true)); Assert.False(mark.BringsAlly(true)); mark.Marks(); Assert.True(mark.BringsAlly(true)); var swap = Awake("swap").Gift; Assert.True(swap.SwapsWithAlly(true)); Assert.False(swap.SwapsWithAlly(false));
        var (l, friend) = Awake("beast_friend"); Assert.Equal("dire_boar", friend.Joins("verdant_deep", true)?.Id); Assert.Null(friend.Joins("verdant_deep", false)); friend.CompanionFell(); l.PlayMinutes = Day - 1; Assert.Null(friend.Joins("verdant_deep", true)); l.PlayMinutes = Day; Assert.NotNull(friend.Joins("verdant_deep", true));
        Assert.Equal(["gloamfen", "hollow_barrows", "riftlands"], C.Lands.Lands.Where(x => friend.Joins(x.Id, true) is null).Select(x => x.Id)); Assert.Equal("forest_wolf", friend.Joins("frostreach", true)?.Id);   // three lands have no such beast
    }
}
