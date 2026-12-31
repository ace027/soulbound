using System.Numerics;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>A night in the game played alone (Numbers tab, "Sleeping"), and the two oaths that need one.</summary>
public class SleepTests
{
    private static readonly double Day = Spec.Time.InGameDayRealMinutes;
    private static readonly Vector2 Spot = new(400, 300);
    private static readonly LiveWorldAssumed World = Config.Assumed.LiveWorld;

    private static LiveCombat Start(string race = "human", ulong seed = 1)
    {
        var l = NewLife(race); l.World = new LifeWorld(seed, WorldGround.Version); l.CurrentRegion = "sunfields"; l.Belongings = new Belongings { Coin = 100 }; l.Belongings.Goods["oak"] = 9; l.PlayMinutes = l.ClockMinutes = 100; foreach (var s in l.Standings.Values) s.Now = 0;
        var f = new LiveCombat(Content, l, Areas.Region(Content, "sunfields"), new SavedLuck(3)) { HereAt = Spot }; l.Hp = LifeEngine.Derive(l).MaxHp; return f;
    }
    private static void Wait(LiveCombat f, double seconds) { for (; seconds > 0; seconds -= 1) f.Advance(Math.Min(1, seconds)); }
    private static void Awake(LifeState l, double minutes) { l.PlayMinutes += minutes; l.ClockMinutes += minutes; }
    private static LiveCombat Camping(string race = "human") { var f = Start(race); f.Pitch(Spot, 0); Wait(f, 6); Assert.NotNull(f.Camp); return f; }
    private static SleepUse Night(LiveCombat f, string land = "sunfields", double hours = 11.5) { f.Life.CurrentRegion = land; return f.Sleep(SleepPlace.Inn, hours / 24 * Day, People.TownHome); }

    // ---- where, when and for how much ----

    [Fact]
    public void AnInnTakesFiveCoinAndACampNothing()
    {
        var f = Camping(); Assert.Equal(SleepUse.Done, f.Sleep(SleepPlace.Camp, 10)); Assert.Equal(100, f.Life.Belongings!.Coin); Awake(f.Life, 20); Assert.Equal(SleepUse.Done, f.Sleep(SleepPlace.Inn, 10, People.TownHome)); Assert.Equal(95, f.Life.Belongings.Coin);
        Awake(f.Life, 20); f.Life.Belongings.Coin = 4; Assert.Equal(SleepUse.TooPoor, f.Sleep(SleepPlace.Inn, 10, People.TownHome)); Assert.Equal(4, f.Life.Belongings.Coin);
        f.HereAt = Spot + new Vector2(30, 0); Assert.Equal(SleepUse.NoBed, f.MaySleep(SleepPlace.Camp)); Assert.Equal(SleepUse.NoBed, f.MaySleep(SleepPlace.House)); f.HereAt = null; Assert.Equal(SleepUse.NoBed, f.MaySleep(SleepPlace.Camp));
        f.Life.OutsideUntil = f.Life.WorldMinutes + 5; Assert.Equal(SleepUse.Shut, f.MaySleep(SleepPlace.Inn, People.TownHome));
    }

    [Fact]
    public void AHouseIsABedWhileItsUpkeepIsPaid()
    {
        var f = Start(); foreach (var (id, n) in new[] { ("claim_stone", 1), ("fieldstone", 20), ("iron", 1) }) f.Life.Belongings!.Goods[id] = n; f.PlantStone(Spot); f.Raise(f.SetSite("house", Spot + new Vector2(10, 0), 0)!); Wait(f, 27 / 5.0 * 60 + 1); Assert.NotNull(f.House);
        f.HereAt = f.House!.At; Assert.Equal(SleepUse.Done, f.MaySleep(SleepPlace.House)); Awake(f.Life, 1.5 * Day); f.Advance(0.1); Assert.Equal(SleepUse.Unpaid, f.MaySleep(SleepPlace.House));
    }

    [Fact]
    public void NotAgainForTwentyMinutesNorWithAnEnemyNear()
    {
        var f = Camping(); Assert.Equal(SleepUse.Done, f.Sleep(SleepPlace.Camp, 10)); Assert.Equal(SleepUse.TooSoon, f.Sleep(SleepPlace.Camp, 10)); Assert.Equal(20, f.SleepIn, 6); Awake(f.Life, 19.9); Assert.Equal(SleepUse.TooSoon, f.MaySleep(SleepPlace.Camp)); Awake(f.Life, 0.1); Assert.Equal(SleepUse.Done, f.MaySleep(SleepPlace.Camp));
        AroundBed around = new(); f.AroundBed = () => around; around = new(Noticed: true); Assert.Equal(SleepUse.Noticed, f.MaySleep(SleepPlace.Camp)); around = new(Enemy: 39); Assert.Equal(SleepUse.EnemyNear, f.MaySleep(SleepPlace.Camp)); around = new(Enemy: 40); Assert.Equal(SleepUse.Done, f.MaySleep(SleepPlace.Camp)); around = new(Bell: true); Assert.Equal(SleepUse.Bell, f.MaySleep(SleepPlace.Camp)); around = new();
        var run = Content.Quests.Quests.First(q => q.Steps[0].Ways.Exists(w => w.Minutes > 0)); var held = new HeldQuest { Id = run.Id, Since = f.Life.PlayMinutes }; f.Life.Quests.Held.Add(held); Assert.Equal(SleepUse.Clock, f.MaySleep(SleepPlace.Camp)); f.Life.Quests.Held.Clear();
        f.Engage(new Foe { Def = Content.Creatures["dire_boar"], Level = 1, Lf = 1, Hp = 9, MaxHp = 9 }); Assert.Equal(SleepUse.Fighting, f.MaySleep(SleepPlace.Camp));
        var shared = new LiveCombat(Content, Start().Life, Areas.Region(Content, "sunfields"), new SavedLuck(3)) { Shared = new SharedFight() }; Assert.Equal(SleepUse.NotNow, shared.MaySleep(SleepPlace.Inn, People.TownHome));
    }

    [Fact]
    public void OneWakesInTheMorningOrAtDusk()
    {
        double Hours(double from, WakeAt to) => Sleeping.Minutes(Content, from, to) / Day * 24; Assert.Equal(8, Hours(22, WakeAt.Morning), 6); Assert.Equal(4.5, Hours(14, WakeAt.Dusk), 6); Assert.Equal(24, Hours(6, WakeAt.Morning), 6); Assert.Equal(0.5, Hours(5.5, WakeAt.Morning), 6);
    }

    // ---- what a night does, and what it doesn't ----

    [Fact]
    public void ANightFillsHealthAndCoreAndCuresNothing()
    {
        var f = Camping(); var stats = LifeEngine.Derive(f.Life); f.Life.Hp = 5; f.Life.Motes = 0; f.Sleep(SleepPlace.Camp, 10); Assert.Equal((stats.MaxHp, stats.MaxMotes), (f.Life.Hp, f.Life.Motes));
        // What a rest doesn't heal, a night doesn't either.
        Awake(f.Life, 20); f.Life.Hp = 5; f.Life.LingeringDamage = 0.02; Assert.Equal(SleepUse.Done, f.Sleep(SleepPlace.Camp, 10)); Assert.Equal(5, f.Life.Hp); Assert.Equal(0.02, f.Life.LingeringDamage);
    }

    /// <summary>The review thread's rule: nothing that gives the player something, or takes a trouble off them, comes sooner through sleep.</summary>
    [Fact]
    public void OnlyNewsAndMourningGoOnOverNight()
    {
        var f = Start(); var l = f.Life; var people = Content.People; var mourner = people.ById.Values.First(p => p.Close.Length > 0); l.Dead[mourner.Close[0]] = new Death { Mine = false, Minute = l.WorldMinutes, Followed = l.WorldMinutes + Day, Follower = 0 };
        l.OutsideUntil = l.WorldMinutes + Day / 2; l.Meal = new("rest", 0.5, l.PlayMinutes + Day); l.AteAtMinute = l.PlayMinutes; l.Thefts["stall"] = new() { Minute = l.WorldMinutes, Back = l.WorldMinutes + Day };
        (double, double, double, int, double, double, bool, bool, double) Still() => (l.PlayMinutes, l.ClockMinutes, l.WorldMinutes, People.DayOf(l), Food.HungryIn(l), SoulQuests.DaysLived(l), Reputation.TownOpen(l), Losses.Lives(l, mourner.Close[0]), f.HomeDay);
        var before = Still(); var counted = string.Join(",", l.Counters.Concat(l.Lifetime)); Assert.True(Losses.Mourns(l, mourner)); l.Nights.Add(new(l.WorldMinutes, 30 * Day)); l.SleptMinutes += 30 * Day; Assert.False(Losses.Mourns(l, mourner)); Assert.Equal(before, Still()); Assert.Equal(1.5, Food.Rest(l));
        l.OutsideUntil = 0; l.Dead.Clear(); l.Nights.Clear(); Assert.Equal(SleepUse.Done, Night(f)); Assert.Equal(counted, string.Join(",", l.Counters.Concat(l.Lifetime))); Assert.Equal(before.Item3, l.WorldMinutes);
        // Word of a lie reaches the neighbors a day later, slept or not.
        var from = people.ById["posy_millard"]; var to = people.ById.Values.First(p => p != from && p.Home == from.Home); var night = Start().Life; People.Remember(night, from, "struck"); Assert.Equal(0, People.Regard(night, to)); night.Nights.Add(new(night.WorldMinutes, Day)); Assert.True(People.Regard(night, to) < 0);
        night = Start().Life; night.Nights.Add(new(night.WorldMinutes - 1, Day)); People.Remember(night, from, "struck"); Assert.Equal(0, People.Regard(night, to));   // a night before it doesn't count
    }

    [Fact]
    public void ANightSleptThroughIsNoNightOutside()
    {
        var f = Start(); var l = f.Life; var night = false; f.AtNight = () => night; f.Outside = new Surroundings("sunfields", 1); void Clock(bool dark, Weather sky) { night = dark; f.UnderSky(sky); f.Advance(1); f.Advance(1); } int Nights() => (int)(l.Counter(LiveCounters.NightsWithoutLight) + l.Counter(FormDeeds.NightsUnderMoon));
        Clock(false, Weather.Clear); Clock(true, Weather.Clear); Clock(false, Weather.Clear); Assert.Equal(2, Nights());
        Clock(true, Weather.Clear); f.Walked(3000, 600); Assert.Equal(SleepUse.Done, Night(f)); var met = l.Counter(LiveCounters.WeatherShiftsMet); Clock(false, Weather.Rain); Assert.Equal(2, Nights()); Assert.Equal(met, l.Counter(LiveCounters.WeatherShiftsMet));
        Awake(l, 20); Assert.Equal(SleepUse.Done, Night(f)); Clock(true, Weather.Rain); Clock(false, Weather.Rain); Assert.Equal(4, Nights());   // one that was slept toward counts like any other
    }

    // ---- raids ----

    /// <summary>For the same time awake there are as many raids with and without sleep, at their usual hours, and never one twice.</summary>
    [Theory, InlineData(0.0), InlineData(0.33), InlineData(0.48), InlineData(0.97)]
    public void SleepBringsNoMoreRaids(double share)
    {
        var day = World.DayMinutes * 60;
        foreach (var town in new[] { People.TownHome, Content.People.Towns.Towns[0].Id }) for (var seed = 1UL; seed < 6; seed++)
        {
            (int Raids, List<int> Days) Live(bool sleeps)
            {
                double awake = 0, slept = 0, woke = 0; var last = -1; var days = new List<int>(); var hours = Content.Quests.Rules.Raids.Hours; var clock = new WorldClock(World, seed);
                for (; awake < 60 * day; awake += 20)
                {
                    if (sleeps && awake - woke >= 1200 + share * 900) { var night = share == 0 ? Sleeping.Minutes(Content, clock.At(awake + slept).Hour, days.Count % 2 == 0 ? WakeAt.Morning : WakeAt.Dusk) * 60 : share * day; slept += Raids.NextBell(Content, World, seed, town, awake, slept, night, last) ?? night; woke = awake; }
                    var today = Raids.DayAt(World, awake, slept); var hour = clock.At(awake + slept).Hour; if (!Raids.On(Content, seed, town, today) || today <= last || hour < Raids.Hour(Content, seed, town, today)) continue; Assert.InRange(hour, hours[0], 24); days.Add(last = today);
                }
                return (days.Count, days);
            }
            var plain = Live(false); var rested = Live(true); Assert.InRange(rested.Raids - plain.Raids, -1, 1); Assert.Equal(rested.Days.Distinct(), rested.Days); Assert.Equal(rested.Days.Order(), rested.Days);
        }
    }

    [Fact]
    public void WithoutSleepTheDayIsThatOfTheWorld() { for (var s = 0.0; s < 2e5; s += 97) Assert.Equal(WorldClock.DayAt(World, s), Raids.DayAt(World, s, 0)); }

    [Fact]
    public void WhoeverSleepsBesideATownWakesAtItsBell()
    {
        var day = World.DayMinutes * 60; var on = Enumerable.Range(0, 9).First(d => Raids.On(Content, d)); var bell = Raids.BellHour(Content, 5, on); var clock = new WorldClock(World, 5); double At(double hour) => (on + (hour - World.StartHour) / 24) * day;
        var lies = At(bell - 2); var sleeps = Raids.NextBell(Content, World, 5, People.TownHome, lies, 0, day / 2, -1); Assert.Equal(bell, clock.At(lies + sleeps!.Value).Hour, 6); Assert.Equal(on, Raids.DayAt(World, lies, sleeps.Value));
        Assert.Null(Raids.NextBell(Content, World, 5, People.TownHome, lies, 0, day / 24, -1)); Assert.Null(Raids.NextBell(Content, World, 5, People.TownHome, lies, 0, day / 2, on)); Assert.Null(Raids.NextBell(Content, World, 5, People.TownHome, At(bell + 0.01), 0, day / 2, -1));
    }

    // ---- who doesn't sleep ----

    [Fact]
    public void SomeBodiesOnlyWaitAndCantSwearByIt()
    {
        foreach (var race in Content.Races.Values) { var l = NewLife(race.Id); Assert.Equal(race.Category is not ("undead" or "spirit" or "construct"), Sleeping.Sleeps(l)); if (!Sleeping.Sleeps(l)) Assert.Equal(OathRefusal.CostsNothing, l.Vows.CanSwear("wanderers_oath", true)); }
        var f = Start("skeleton"); Assert.Equal(SleepUse.Done, Night(f)); Assert.Empty(f.Life.OathRecord.SleptIn);
    }

    // ---- The Wanderer's Oath ----

    [Fact]
    public void AWandererIsDrivenOnByNewLands()
    {
        var f = Start(); var l = f.Life; Assert.Equal(OathRefusal.None, f.Swear("wanderers_oath")); var o = l.Vows.Kept.Single(); var warned = new List<string>(); var broken = new List<string>(); f.OathWarned += warned.Add; f.OathBroken += broken.Add; Assert.False(l.Vows.Drives(o)); Assert.Equal(1, l.Vows.Affinity("exploration")); Assert.Equal(1, l.Vows.Share("ranger"));
        Assert.Equal(SleepUse.Done, Night(f)); Assert.Equal(1.25, l.Vows.Affinity("exploration")); Assert.Equal(0.5, l.Vows.Share("ranger")); Assert.Equal(3, l.Vows.NewLandLeft(o)); Awake(l, 3 * Day); Assert.Equal(1, l.Vows.Affinity("exploration")); Assert.Equal(1, l.Vows.Share("ranger")); Assert.False(l.Vows.Completed(o));
        // A second night here is held back once. It costs nothing, and the next press breaks the oath.
        Assert.Equal(["wanderers_oath"], f.OathsAgainstSleep); var coin = l.Belongings!.Coin; Assert.Equal(SleepUse.Oath, Night(f)); Assert.Equal(["wanderers_oath"], warned); Assert.Equal((coin, 0), (l.Belongings.Coin, f.SleepIn));
        Assert.Equal(SleepUse.Done, Night(f, "frostreach")); Assert.True(l.Vows.Drives(o)); Assert.True(l.Vows.Completed(o)); Assert.Equal(["wanderers_oath"], l.Vows.Complete(new())); Awake(l, 20); Assert.Equal(SleepUse.Done, Night(f, "frostreach")); Assert.Equal(["wanderers_oath"], broken); Assert.True(l.Oathbreaker);
    }

    [Fact]
    public void WhoeverNeverSleepsHasWanderedNowhere()
    {
        var f = Start(); Night(f); Awake(f.Life, 20); Night(f, "frostreach"); Awake(f.Life, 20); f.Swear("wanderers_oath"); var o = f.Life.Vows.Kept.Single(); Awake(f.Life, 9 * Day); Assert.False(f.Life.Vows.Completed(o));   // the nights before it can break it, and don't complete it
        Assert.Equal(SleepUse.Oath, Night(f)); Night(f, "ashlands"); Awake(f.Life, 20); Assert.False(f.Life.Vows.Completed(o)); Night(f, "gloamfen"); Assert.True(f.Life.Vows.Completed(o));
    }

    // ---- The Vengeance Oath ----

    private static (LiveCombat F, SwornOath Oath) Avenging(string foe = "fire_drake")
    {
        var f = Start(); f.Life.AddDistinct(Counters.BossesMet, foe); var soul = new SoulRecord(); SoulQuests.Note(soul.Story, SoulTally.KilledBy, foe); f.Life.BelongTo(soul); f.Life.World = null; Assert.Equal(OathRefusal.None, f.Swear("vengeance_oath", foe)); return (f, f.Life.Vows.Kept.Single());
    }

    [Fact]
    public void OnlyAWorthyFoeOfOnesOwnCanBeNamed()
    {
        var f = Start(); var l = f.Life; l.World = null; IReadOnlyList<string> Foes() => l.Vows.Foes("vengeance_oath"); Assert.Empty(Foes()); Assert.Equal(OathRefusal.Choose, f.Swear("vengeance_oath", "fire_drake"));
        var soul = new SoulRecord(); SoulQuests.Note(soul.Story, SoulTally.KilledBy, "fire_drake"); SoulQuests.Note(soul.Story, SoulTally.KilledBy, "dire_boar"); l.BelongTo(soul); Assert.Equal(["fire_drake"], Foes());   // a boar is too small for a vow
        var boss = Content.Lands.Lands.First(x => x.Boss is not null).Boss!; f.Engage(new Foe { Def = Content.Creatures[boss], Level = 20, Lf = 1, Hp = 1e9, MaxHp = 1e9 }); Assert.Equal(new[] { boss, "fire_drake" }.Order(StringComparer.Ordinal), Foes());
        var most = Areas.HighestLevels(Content, null)["fire_drake"]; l.LifeLevel = most + 5; Assert.Contains("fire_drake", Foes()); l.LifeLevel++; Assert.DoesNotContain("fire_drake", Foes());
        // Only what is at home in this world.
        l.LifeLevel = 1; for (var seed = 1UL; seed < 40; seed++) { l.World = new LifeWorld(seed, WorldGround.Version); var there = Areas.HighestLevels(Content, seed); Assert.All(Foes(), id => Assert.Contains(id, there.Keys)); }
    }

    [Fact]
    public void AVengeanceThatWaitsLeavesNoRest()
    {
        var (f, o) = Avenging(); var l = f.Life; l.AteAtMinute = l.PlayMinutes; Assert.Equal(1.25, l.Vows.Affinity("fire")); Assert.Equal(1, Food.Rest(l)); Awake(l, Day); Assert.Equal(0.5, Food.Rest(l)); l.AteAtMinute = -1e6; Assert.True(Food.Hungry(l)); Assert.Equal(0.5, Food.Rest(l));   // hunger isn't added
        l.AteAtMinute = l.PlayMinutes; Assert.Equal(SleepUse.Oath, Night(f)); l.LifeLevel = 20; l.Vows.Killed(Content.Creatures["fire_drake"], level: 14); Assert.False(o.Fulfilled); l.Vows.Killed(Content.Creatures["fire_drake"], level: 15); Assert.True(o.Fulfilled);
        Assert.Equal((1, 1), (Food.Rest(l), l.Vows.Affinity("fire"))); Assert.Equal(SleepUse.Done, Night(f)); Assert.False(l.Oathbreaker); Assert.False(l.Vows.Completed(o)); Awake(l, 2 * Day); Assert.True(l.Vows.Completed(o));
    }

    [Fact]
    public void SleepingBeforeItBreaksIt() { var (f, _) = Avenging(); Assert.Equal(SleepUse.Oath, Night(f)); Assert.Equal(SleepUse.Done, Night(f)); Assert.True(f.Life.Oathbreaker); Assert.Equal(1, Food.Rest(f.Life)); }

    [Fact]
    public void EachLifeIsAvengedOnce()
    {
        var soul = new SoulRecord(); void Ends(string? by, params string[] kept) { soul.Lives++; SoulQuests.End(soul, soul.Story, NewLife(), new EndedLife(by, OathsCompleted: kept)); }
        int Of(string what) => soul.Story.Tally.GetValueOrDefault(what)?.GetValueOrDefault("fire_drake") ?? 0; Ends("fire_drake"); Ends("dire_boar"); Assert.Equal((1, 0, 1), (Of(SoulTally.KilledBy), Of(SoulTally.Avenged), SoulQuests.ToAvenge(soul.Story, "fire_drake")));
        Ends("fire_drake", "vengeance_oath:fire_drake"); Assert.Equal((2, 1), (Of(SoulTally.KilledBy), Of(SoulTally.Avenged))); Ends(null, "vengeance_oath:fire_drake"); Ends(null, "vengeance_oath:fire_drake", "one_flame:fire"); Assert.Equal((2, 2), (Of(SoulTally.KilledBy), Of(SoulTally.Avenged)));
    }

    /// <summary>A soul from before this counted knows only what ended its last life.</summary>
    [Fact]
    public void AnOlderSoulKnowsItsLastKiller()
    {
        var soul = new SoulRecord { Lives = 3, LastKiller = "fire_drake" }; soul.Story.CountedLives = 3; var back = SavedSoul.Read(Content, SavedSoul.Write(Content, soul)); Assert.Equal(1, back.Story.Tally[SoulTally.KilledBy]["fire_drake"]); back = SavedSoul.Read(Content, SavedSoul.Write(Content, back)); Assert.Equal(1, back.Story.Tally[SoulTally.KilledBy]["fire_drake"]);
    }

    // ---- saving ----

    [Fact]
    public void NightsAreKeptWithTheLife()
    {
        var f = Start(); Night(f); Awake(f.Life, 20); Night(f, "frostreach"); var l = f.Life; var back = SavedLifeTests.Again(SavedLifeTests.Bytes(l)); Assert.Equal((l.SleptMinutes, l.WokeAt, l.OathRecord.NewLandAt), (back.SleptMinutes, back.WokeAt, back.OathRecord.NewLandAt)); Assert.Equal(l.Nights, back.Nights); Assert.Equal(2, back.Nights.Count); Assert.Equal(SavedLifeTests.Bytes(l), SavedLifeTests.Bytes(back));
    }
}
