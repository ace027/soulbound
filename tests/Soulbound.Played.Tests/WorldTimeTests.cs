using System.Numerics;
using Soulbound.Accounts;
using Soulbound.Played;
using Soulbound.PlayedBots;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played.Tests;

/// <summary>The time of the world, which goes on whether anybody is there or not, and even while no server runs.</summary>
public class WorldTimeTests
{
    private static ContentSet C => Given.Content;
    private static readonly DateTime Day = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly Entered Ada = new(1, new Guid(1, 0, 0, new byte[8]), "Ada", new byte[32], 1), Eve = new(2, new Guid(2, 0, 0, new byte[8]), "Eve", new byte[32], 2);
    private static (Table Table, KeptSouls Souls) Set(Map map, ulong seed = 1) { var souls = new KeptSouls(); var t = new Table(C, map, Network.Usual, seed, souls); souls.Table = t; return (t, souls); }
    private static bool Run(Table t, KeptSouls s, double seconds, Func<bool>? until = null) => t.Run(seconds, () => { s.Pass(); return until?.Invoke() == true; });
    private static Seat Enter(Table t, KeptSouls s, Entered who, ulong seed = 5) { var seat = t.Sit("x", "human", seed, true, who); seat.Bot.Idle = true; Assert.True(Run(t, s, 5, () => seat.Link.Ready)); return seat; }
    private static void Pass(PlayedRegion r, double seconds) { for (var end = r.Now + seconds - 1e-6; r.Now < end;) { foreach (var f in r.Fighters) f.Stands(r.Now); r.Step(); } }

    [Fact]
    public void ACrowdBringsCreaturesBackSoonerButNeverTooSoon()
    {
        double Minutes(string creature, int players) => WorldLife.ReturnsAfterMinutes(C, creature) / WorldLife.ReturnsFaster(C, creature, players); string Of(string tier) => C.Creatures.Values.First(d => d.Tier == tier).Id;
        foreach (var (tier, alone, least) in new[] { ("lesser", 10.0, 3.0), ("common", 10, 3), ("elite", 20, 6), ("champion", 40, 12) })
        {
            var id = Of(tier); foreach (var few in new[] { 0, 1, 4 }) Assert.Equal(alone, Minutes(id, few)); Assert.Equal(alone / 2, Minutes(id, 8), 6); Assert.Equal(least, Minutes(id, 14), 6); Assert.Equal(least, Minutes(id, 200), 6);
        }
    }

    [Fact]
    public void ABossTakesItsTimeHoweverManyWait()
    {
        var bosses = C.Creatures.Values.Where(d => d.Tier == "calamity").ToList(); Assert.NotEmpty(bosses); Assert.All(bosses, b => { foreach (var players in new[] { 0, 1, 8, 200 }) Assert.Equal(1, WorldLife.ReturnsFaster(C, b.Id, players)); });
        Assert.All(C.Creatures.Values, d => Assert.True(WorldLife.ReturnsAfterMinutes(C, d.Id) > 0 && WorldLife.ReturnsFaster(C, d.Id, 200) >= 1));   // nobody on a server is without a time
    }

    [Theory]
    [InlineData(1, 600)]
    [InlineData(8, 300)]
    public void ABeatenCreatureStaysAwayForMinutes(int players, double seconds)
    {
        var region = new PlayedRegion(C, Given.Boar.On(Given.Map), 1) { RealReturns = true }; var b = region.Beasts[0]; for (var i = 0; i < players; i++) region.Join($"P{i}", region.NewLife("human"), b.At + new Vector2(40, i));
        region.Hurts(region.Fighters[0], b, 1000); Assert.Equal(604, b.Mind.BackIn!.Value, 1); Pass(region, seconds - 5); Assert.False(b.Foe.Alive); Pass(region, 15); Assert.True(b.Foe.Alive); Assert.Null(b.Mind.BackIn);
    }

    [Fact]
    public void TheWorldGoesOnWhileNoServerRuns()
    {
        var (t, s) = Set(Given.Map); var ada = Enter(t, s, Ada); var region = t.Region; var f = region.Fighters[0]; Assert.Equal(0, region.Age); var beasts = region.Beasts.Where(b => b.Kind.Returns < 100).Take(3).ToList();
        region.Hurts(f, beasts[0], 1000); region.Hurts(f, beasts[1], 0.1); beasts[1].Foe.GaveUp = true; region.Release(beasts[1], f); Run(t, s, 0.1); Assert.Equal(Mood.Gone, beasts[1].Mood); var alive = region.Beasts.Count(b => b.Foe.Alive); var snares = region.Snares.All.Count;
        Run(t, s, 6); var left = beasts[1].Mind.BackIn!.Value; Assert.True(s.WorldWrites > 0); t.Time.Skipped += 2; t.Restart(); region = t.Region; Assert.InRange(region.Age, 8, 15);
        Assert.False(region.Beasts[beasts[0].Number].Foe.Alive); Assert.Equal(alive, region.Beasts.Count(b => b.Foe.Alive)); Assert.Equal(snares, region.Snares.All.Count); Assert.InRange(left - region.Beasts[beasts[1].Number].Mind.BackIn!.Value, 1, 8); Assert.Equal(Mood.Gone, region.Beasts[beasts[1].Number].Mood);
        // The game finds the new server and shows the same hour.
        Assert.True(Run(t, s, 5, () => ada.Link.Ready && ada.Link.Age > 0)); Assert.Equal(region.Age, ada.Link.Age); Assert.False(ada.Link.Beasts[beasts[0].Number].Foe.Alive);
        // A day later everybody is home, and it is another hour of the same world.
        t.Time.Skipped += C.Config.Spec.Sparing.StaysAwayDays * C.Config.Assumed.LiveWorld.DayMinutes * 60; t.Restart(); Assert.All(t.Region.Beasts, b => Assert.True(b.Foe.Alive)); Assert.True(t.Region.Age > C.Config.Spec.Sparing.StaysAwayDays * C.Config.Assumed.LiveWorld.DayMinutes * 60);
        var clock = new WorldClock(C.Config.Assumed.LiveWorld, PlayedRegion.FirstSeed); Assert.Equal(clock.At(t.Region.Age).Night, t.Region.Night);
    }

    [Fact]
    public void WhileSomebodyIsAwayTheWorldsDaysPassAndTheBodysDont()
    {
        var day = C.Config.Spec.Time.InGameDayRealMinutes; var (t, s) = Set(Given.Map); var ada = Enter(t, s, Ada); Enter(t, s, Eve, 6); var f = t.Region.Fighters[0]; var life = f.Life;
        // For both it is the same day, however long each of them has been here.
        Run(t, s, 5); Assert.Equal(life.WorldMinutes, t.Region.Fighters[1].Life.WorldMinutes, 0.02); Assert.Equal((t.Region.Age + t.Region.Now) / 60, life.WorldMinutes, 0.02);
        // Shut out of town for a day, in mourning, robbed a pocket, learned nothing yet and hungry later.
        life.OutsideUntil = life.WorldMinutes + day; var mourner = C.People.ById.Values.First(p => p.Close.Length > 0); life.Dead[mourner.Close[0]] = new Death { Mine = false, Follower = 0, Minute = life.WorldMinutes, Followed = life.WorldMinutes + 100 * day }; life.Lesson = new Lesson { Skill = "parry", Until = life.ClockMinutes + day }; var ate = life.AteAtMinute; life.DriftTouchedUntilMinute = life.ClockMinutes + 1;
        Assert.False(Reputation.TownOpen(life)); Assert.True(Losses.Mourns(life, mourner)); var body = life.ClockMinutes; var today = People.DayOf(life);
        t.Leave(ada); Assert.True(Run(t, s, 15, () => f.Gone)); t.Time.Skipped += 60 * (Losses.MourningMinutes(life) + day); t.Restart();
        var back = t.Sit("x", "human", 7, true, Ada); back.Bot.Idle = true; Assert.True(Run(t, s, 5, () => back.Link.Ready)); var now = t.Region.Fighters.Single(x => x.Name == "Ada" && x.Here).Life; Assert.NotSame(life, now);
        Assert.InRange(now.ClockMinutes - body, 0, 0.5); Assert.Equal(ate, now.AteAtMinute); Assert.True(LifeEngine.IsDriftTouched(now)); Assert.NotNull(now.Lesson); Assert.True(now.ClockMinutes < now.Lesson!.Until);
        Assert.True(Reputation.TownOpen(now)); Assert.False(Losses.Mourns(now, mourner)); Assert.True(People.DayOf(now) > today + 1); Assert.Equal((t.Region.Age + t.Region.Now) / 60, now.WorldMinutes, 0.05);
        // Their own game counts the same.
        Assert.Equal(now.WorldMinutes, back.Link.Fight!.Life.WorldMinutes, 0.05);
    }

    [Fact]
    public void NightComesEvenIfTheServerIsAlwaysNew()
    {
        var (t, s) = Set(Given.Map with { Creatures = [], Camps = [] }); var nights = 0; for (var i = 0; i < 24; i++) { t.Time.Skipped += C.Config.Assumed.LiveWorld.DayMinutes * 60 / 24; t.Restart(); if (t.Region.Night) nights++; } Assert.InRange(nights, 10, 14);
    }

    [Fact]
    public void ASnareTakenFromRaidersIsStillTaken()
    {
        var camp = Given.Map.Camps[0]; var (t, s) = Set(Given.Map with { Camps = [camp] }); Enter(t, s, Ada); var region = t.Region; var f = region.Fighters[0]; var all = region.Snares.All.Count; Assert.True(all > 1); var one = region.Snares.All[0];
        region.Snares.Took(f, one.Trap); Assert.Equal(all - 1, region.Snares.All.Count); Run(t, s, 6); t.Restart(); Assert.Equal(all - 1, t.Region.Snares.All.Count); Assert.DoesNotContain(t.Region.Snares.All, x => x.At == one.At);
        // The next day a raider who comes back lays it again, and not before.
        Run(t, s, 6); t.Time.Skipped += C.Config.Assumed.LiveWorld.DayMinutes * 60; t.Restart(); Run(t, s, 1); Assert.Equal(all - 1, t.Region.Snares.All.Count);
        var raider = t.Region.Beasts.First(b => b.Kind == Kind.Raider && Vector2.Distance(b.Mind.Home.Down(), camp.At) < 30); raider.Mind.Miss(false, 1); Assert.True(Run(t, s, 5, () => t.Region.Snares.All.Count == all));
    }

    /// <summary>What is there once is there once, whatever moment the server is killed at: in the world or with whoever took it, and never in both or in neither.</summary>
    [Fact]
    public void ARareThingIsNeverThereTwiceNorLost()
    {
        var place = Array.FindIndex(Given.Map.Growing, g => C.Materials[g.Material].Grade is not ("common" or "fine")); Assert.True(place >= 0); var g = Given.Map.Growing[place]; var luck = new SavedLuck(3); var (had, there) = (0, 0);
        for (var i = 0ul; i < 40; i++)
        {
            var (t, s) = Set(Given.Map with { Creatures = [], Camps = [], Start = g.At.Down() }, i); s.Takes = 0.05 + luck.NextDouble() * 0.3; var ada = Enter(t, s, Ada, i); Run(t, s, 0.5); var f = t.Region.Fighters[0]; var before = f.Life.Belongings!.Goods.GetValueOrDefault(g.Material);
            ada.Link.Press(Press.Gather, place); if (!Run(t, s, 20, () => f.Life.Belongings.Goods.GetValueOrDefault(g.Material) > before)) { Assert.Fail($"nothing came of it: {f.Fight.Gathering}"); }
            if (i % 5 == 0) s.Away = true; Run(t, s, luck.NextDouble() * 0.6); t.Restart(); s.Away = false;
            var kept = s.Life(Ada)!.Belongings!.Goods.GetValueOrDefault(g.Material) > before; var gone = s.World!.Finds.Any(x => x.Place == g.Key); Assert.Equal(kept, gone); if (kept) had++; else there++;
            Assert.True(Run(t, s, 5, () => t.Region.Fighters.Count == 1 && ada.Link.Ready && ada.Link.Sight!.Update <= t.Region.Steps)); Run(t, s, 0.5); Assert.Equal(gone, ada.Link.Picked.Contains(place)); Assert.Equal(kept, t.Region.Fighters[0].Life.Belongings!.Goods.GetValueOrDefault(g.Material) > before);
        }
        Assert.True(had > 5 && there > 5, $"{had} had it and {there} times it was still there");
    }

    [Fact]
    public void AServerWhoseWorldAnotherHasTakenKnowsIt()
    {
        var (t, s) = Set(Given.Map with { Creatures = [], Camps = [] }); Enter(t, s, Ada); Run(t, s, 6); Assert.False(t.Host.WorldLost); _ = s.TakeWorld("sunfields"); Run(t, s, 6); Assert.True(t.Host.WorldLost);
    }

    [Fact]
    public void WhoeverPressesNothingForAnHourIsSignedOut()
    {
        var region = new PlayedRegion(C, Given.Map with { Creatures = [], Camps = [], Start = Vector2.Zero }, 1) { IdleSeconds = 20 }; var sent = new List<(int To, byte[] Bytes)>(); var host = new Host<int>(region, (to, b) => sent.Add((to, b)), new Random(1));
        var links = new[] { new Link(C, region.Map, 1, "One", "human"), new Link(C, region.Map, 2, "Two", "human") }; var last = 0.0;
        void Go(double seconds, int speaks = 2) { for (var end = region.Now + seconds - 1e-6; region.Now < end;) { host.Step(); foreach (var (to, b) in sent) links[to].Receive(b, region.Now); sent.Clear(); for (var i = 0; i < speaks; i++) { links[i].Pass(region.Now); if (links[i].Send(region.Now) is { } p) host.Receive(i, p, region.Now); } if (region.Now - last > 5) { last = region.Now; links[0].Press(Press.Awake); } } }
        Go(18); Assert.False(links[1].SentOut); Go(4); Assert.True(links[1].SentOut); Assert.False(links[0].SentOut); Assert.False(region.Fighters[1].Adrift); Assert.True(region.Fighters[1].Here);
        // Its game goes on talking, so after a moment nobody listens any more. The other one is still there.
        Go(12, speaks: 1); Assert.False(region.Fighters[1].Here); Assert.True(region.Fighters[0].Here); Assert.False(region.Fighters[0].Adrift); Assert.Empty(region.RefusedPresses);
        // Greeting again is a sign of life.
        links[1] = new Link(C, region.Map, 2, "Two", "human"); Go(15); Assert.True(region.Fighters[1].Here); Assert.False(links[1].SentOut);
    }
}
