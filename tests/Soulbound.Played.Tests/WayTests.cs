using System.Numerics;
using Soulbound.Played;
using Soulbound.PlayedBots;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played.Tests;

/// <summary>The senses for the way with several players: hidden things, tracks, things that are read, food and the weather. The region counts, and each player for themselves.</summary>
public class WayTests
{
    private static ContentSet C => Given.Content;
    private static WaysAssumed Rules => C.Config.Assumed.Ways;

    private sealed class Land
    {
        public readonly PlayedRegion Region; public readonly Fighter[] Who; public readonly List<(Fighter To, Event Heard)> Heard = []; private readonly int[] _presses;
        public Land(Map map, int players, params string[] knows)
        {
            Region = new PlayedRegion(C, map, 1) { Also = knows }; Region.Told += (f, e) => Heard.Add((f, e)); _presses = new int[players];
            Who = [.. Enumerable.Range(0, players).Select(i => Region.Join($"P{i}", Region.NewLife("human"), map.Start + new Vector2(i * 0.5f, 0)))]; Pass(0.3); Heard.Clear();
        }
        public void Pass(double seconds) { for (var end = Region.Now + seconds; Region.Now < end - 1e-6;) { Region.Step(); foreach (var f in Who) { f.Stands(Region.Now); f.Life.Hp = Math.Max(f.Life.Hp, f.Most() / 2); } } }
        public ItemUse Says(int who, Press what, int other = 0, string thing = "", Vector2 to = default)
        {
            var number = ++_presses[who]; Who[who].Stands(Region.Now, new Input(number, what, Region.Now, (ushort)other, thing, to)); Pass(0.1);
            return (ItemUse)(Heard.Where(h => h.To == Who[who] && h.Heard.Kind == EventKind.Answer).Select(h => h.Heard).LastOrDefault(e => e.Who == number) is { Kind: EventKind.Answer } e ? e.A : -1);
        }
        public ItemUse Reads(int who, string id, bool stall = false) { var c = Chore.Look(id, stall); return Says(who, Press.Chore, (int)c.What, c.Id, new(c.Count, c.Place)); }
        public void Walks(int who, Vector2 to) { var f = Who[who]; for (var i = 0; i < 4000 && Vector2.Distance(f.At, to) > 0.01f; i++) { Region.Step(); foreach (var g in Who) if (g != f) g.Stands(Region.Now); f.Hear(Region.Now, new Spot(Region.Now, f.At + Flat.Unit(to - f.At) * Math.Min(0.2f, Vector2.Distance(f.At, to)), 0), f.Moved, []); } Pass(0.1); }
        public double Has(int who, string counter) => Who[who].Life.Counter(counter);
        public int Goods(int who, string what) => Who[who].Life.Belongings!.Goods.GetValueOrDefault(what);
    }

    private static Map Empty => Given.Map with { Creatures = [], Camps = [] };
    private static Vector2 Beside(Vector2 at, float gap) => Enumerable.Range(0, 200).Select(i => at + (gap + i * 0.005f) * new Vector2(MathF.Cos(i), MathF.Sin(i))).First(p => Vector2.Distance(Given.Map.Around(p, 0.6f), p) < 0.001f);
    private static Land Field(int players, params string[] knows) => new(Empty with { Start = Given.Map.Clear(new(-60, 60), 1) }, players, knows);

    [Fact]
    public void ARareSpotIsAHiddenThingOnceForWhoeverPicksIt()
    {
        var place = Array.FindIndex(Given.Map.Growing, g => LiveCombat.Hides(C.Materials[g.Material])); Assert.True(place >= 0); var spot = Given.Map.Growing[place];
        var t = new Land(Empty with { Start = Beside(spot.At.Down(), 1) }, 2); foreach (var f in t.Who) f.Life.Belongings!.Goods.Clear();
        Assert.Equal(ItemUse.Done, t.Says(0, Press.Gather, place)); t.Pass(20); Assert.True(t.Goods(0, spot.Material) > 0);
        Assert.Equal((1, 0), (t.Has(0, LiveCounters.HiddenItemsFound), t.Has(1, LiveCounters.HiddenItemsFound))); Assert.Equal(ItemUse.NotHere, t.Says(1, Press.Gather, place));   // it is gone for both
        t.Who[0].Fight.FindsHidden(spot.Key); Assert.Equal(1, t.Has(0, LiveCounters.HiddenItemsFound));
    }

    [Fact]
    public void WhatGlintsCountsForWhoeverTakesItWithATreasureNose()
    {
        var place = Array.FindIndex(Given.Map.Growing, g => C.Materials[g.Material].Grade is "rare" or "epic"); Assert.True(place >= 0); var spot = Given.Map.Growing[place];
        foreach (var gift in new[] { "treasure_nose", "momentum" })
        {
            var t = new Land(Empty with { Start = Beside(spot.At.Down(), 1) }, 1); var life = t.Who[0].Life; life.Birthright = new BirthrightState { Id = gift }; life.Belongings!.Goods.Clear(); t.Pass(1); Assert.Equal(ItemUse.Done, t.Says(0, Press.Gather, place)); t.Pass(20);
            Assert.True(t.Goods(0, spot.Material) > 0); Assert.Equal(gift == "treasure_nose" ? 1 : 0, t.Who[0].Fight.Awakening.Done);
        }
    }

    [Fact]
    public void ReadingCountsOnlyWhatIsReallyThere()
    {
        var t = Field(2); t.Who[0].Life.Belongings!.Goods.Clear(); t.Who[0].Life.Belongings!.Goods["iron"] = 2; t.Heard.Clear();
        Assert.Equal(ItemUse.Done, t.Reads(0, "iron")); Assert.Equal(ItemUse.Done, t.Reads(0, "iron")); Assert.Equal(1, t.Has(0, LiveCounters.ItemsInspected));   // the same kind once a day
        foreach (var odd in new[] { "heartsteel", "nothing", "", "sword/heartsteel/legendary/x", "////" }) Assert.Equal(ItemUse.NotHere, t.Reads(0, odd));
        Assert.Equal(ItemUse.NotHere, t.Reads(0, Merchant.Materials(C).First().Id, stall: true)); Assert.Equal((1, 0), (t.Has(0, LiveCounters.ItemsInspected), t.Has(1, LiveCounters.ItemsInspected)));
        Assert.All(t.Heard, h => Assert.Equal(EventKind.Answer, h.Heard.Kind));   // the answer is a yes or a no, and nothing about the thing
    }

    [Fact]
    public void AtAStallItsWaresCanBeRead()
    {
        var t = new Land(Empty with { Start = Beside(Given.Map.Stalls[0].At, 2) }, 1); var ware = Merchant.Materials(C).First(m => t.Goods(0, m.Id) == 0).Id;
        Assert.Equal(ItemUse.Done, t.Reads(0, ware, stall: true)); Assert.Equal(ItemUse.NotHere, t.Reads(0, ware)); Assert.Equal(ItemUse.NotHere, t.Reads(0, C.Materials.Values.First(m => !m.Sold).Id, stall: true)); Assert.Equal(1, t.Has(0, LiveCounters.ItemsInspected));
    }

    [Fact]
    public void WhoeverForagesStandsStillAndFindsOneMealADay()
    {
        var t = Field(2, "foraging"); t.Who[1].Life.Skills.Remove("foraging"); foreach (var f in t.Who) f.Life.Belongings!.Goods.Clear();
        Assert.Equal(ItemUse.NotHere, t.Says(1, Press.Gather, Grounds.Food));
        Assert.Equal(ItemUse.Done, t.Says(0, Press.Gather, Grounds.Food)); t.Pass(2); Assert.True(t.Who[0].Fight.Foraging); t.Walks(0, t.Who[0].At + new Vector2(2, 0)); Assert.False(t.Who[0].Fight.Foraging); t.Pass(15); Assert.Equal(0, t.Goods(0, LiveCombat.WildFood));
        Assert.Equal(ItemUse.Done, t.Says(0, Press.Gather, Grounds.Food)); t.Pass(12); Assert.Equal((1, 0), (t.Goods(0, LiveCombat.WildFood), t.Goods(1, LiveCombat.WildFood)));
        Assert.Contains(t.Heard, h => h.To == t.Who[0] && h.Heard.Kind == EventKind.Found); Assert.DoesNotContain(t.Heard, h => h.To == t.Who[1] && h.Heard.Kind == EventKind.Found);
        Assert.Equal(ItemUse.NotHere, t.Says(0, Press.Gather, Grounds.Food));   // tomorrow again
    }

    [Fact]
    public void ABeastThatRanAwayIsFollowedByWhoeverWalksItsTracks()
    {
        var map = Given.Boar.On(Given.Map); var t = new Land(map with { Start = map.Creatures[0].At + new Vector2(0, -2) }, 2); var boar = t.Region.Beasts[0]; boar.Foe.ForQuest = "fence:boar:0"; var f = t.Who[0]; f.Do(() => { f.Fight.Engage(boar.Foe); boar.Foe.Hp = boar.Foe.MaxHp * 0.201; });
        for (var i = 0; i < 20 && !boar.Foe.GaveUp; i++) f.Do(() => { f.Fight.Advance(2); if (f.Fight.StartSwing() is { } swing) f.Fight.SwingLands(boar.Foe); }); Assert.Equal(Mood.Flee, boar.Mood);
        for (var i = 0; i < 1200 && t.Region.Ways.Tracks.All.FirstOrDefault(x => x is { Fled: true, Ended: true }) is null; i++) t.Pass(0.1);
        var trail = Assert.Single(t.Region.Ways.Tracks.All, x => x is { Fled: true, Ended: true }); Assert.Same(boar.Foe, trail.Of); Assert.True(Space.Distance(trail.Marks[0].At, trail.Marks[^1].At) > Rules.FollowMeters);
        foreach (var m in trail.Marks.ToList()) t.Walks(1, m.At.Down()); t.Pass(0.5);
        Assert.Equal((0, 1), (t.Has(0, Counters.TrailsFollowed), t.Has(1, Counters.TrailsFollowed)));
    }

    [Fact]
    public void ABeastThatGaveUpAChaseIsFollowedHome()
    {
        var map = Given.Boar.On(Given.Map); var t = new Land(map with { Start = map.Creatures[0].At + new Vector2(0, -2) }, 2); var boar = t.Region.Beasts[0]; var f = t.Who[0]; f.Do(() => f.Fight.Engage(boar.Foe)); var home = boar.At;
        bool Ended() => t.Region.Ways.Tracks.All.Any(x => x is { Fled: true, Ended: true });
        for (var i = 0; i < 900 && boar.Mood != Mood.Home; i++) { var away = home + new Vector2(60, 0); if (Vector2.Distance(f.At, boar.At) < 8) t.Walks(0, f.At + Flat.Unit(away - f.At) * 1); else t.Pass(0.1); }
        Assert.Equal(Mood.Home, boar.Mood); for (var i = 0; i < 400 && !Ended(); i++) t.Pass(0.1); var trail = Assert.Single(t.Region.Ways.Tracks.All, x => x.Fled); Assert.True(trail is { Ended: true, Home: true }); Assert.InRange(Space.Distance(trail.Marks[0].At, trail.Marks[^1].At), Rules.FollowHomeMeters, 60); boar.Mind.Reset(); boar.NextAttack = 1e9;   // another one stands there now, and leaves them in peace
        foreach (var m in trail.Marks.ToList()) t.Walks(1, m.At.Down()); t.Pass(0.5); Assert.Equal((0, 1), (t.Has(0, Counters.TrailsFollowed), t.Has(1, Counters.TrailsFollowed)));
    }

    /// <summary>Nobody has to take a step first: whoever comes, or comes back, is where they stand from the beginning.</summary>
    [Fact]
    public void TheLandIsKnownBeforeTheFirstStep() { var r = Field(1).Region; var f = r.Join("New", r.NewLife("human"), new Vector2(-60, 60)); Assert.False(f.Fight.Outside.Safe); Assert.Equal("sunfields", f.Fight.Outside.Region); }

    [Fact]
    public void AChangeOfTheWeatherCountsForWhoeverWalkedThroughTheLand()
    {
        var t = Field(2); var first = t.Region.Sky; var a = t.Who[0].At; var there = false;
        for (var i = 0; i < 400 && t.Has(0, LiveCounters.WeatherShiftsMet) == 0; i++) { there = !there; t.Walks(0, there ? a + new Vector2(0, 12) : a); }
        Assert.NotEqual(first, t.Region.Sky); Assert.Equal((1, 0), (t.Has(0, LiveCounters.WeatherShiftsMet), t.Has(1, LiveCounters.WeatherShiftsMet)));
    }
}
