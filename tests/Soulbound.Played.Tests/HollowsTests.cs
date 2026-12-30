using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played.Tests;

/// <summary>The dungeons and caves of a whole world on a server, each once for everybody.</summary>
public class HollowsTests
{
    private static ContentSet C => Given.Content;
    private static readonly SeedLand Seed = new(C, 7);
    private static readonly Map World = Given.Whole.In(Seed);
    private static Dens Dens => World.Dens!;
    private static int First(Func<DungeonPlan, bool> what) => Enumerable.Range(0, Dens.Count).First(d => what(Dens.Plan(d)));
    private static readonly int Dungeon = First(p => p.Core is not null), Cave = First(p => p.Core is null && !p.Tunnel && p.Rooms.Count > 1), Tunnel = First(p => p.Tunnel);

    private sealed class Test
    {
        public readonly PlayedRegion Region = new(C, World, 1); public readonly List<(Fighter Who, Event What)> Heard = []; public readonly List<Fighter> All = [];
        public Test(int players = 1) { Region.Told += (f, e) => Heard.Add((f, e)); for (var i = 0; i < players; i++) { var f = Region.Join($"Player{i}", Region.NewLife("human"), default); f.Life.Hp = 1e6; All.Add(f); } Run(0.3); }
        public Fighter Ada => All[0];
        public void Run(double seconds, Func<bool>? until = null) { for (var i = 0; i < seconds / PlayedRegion.Seconds && until?.Invoke() != true; i++) { Region.Step(); foreach (var f in Region.Fighters) f.Stands(Region.Now); } }
        public bool Does(Fighter f, Delving what) => Region.Hollows!.Do(f, what);
        public void Goes(Fighter f, Vector3 at) { f.Led(at.Down(), 0, height: at.Y); }
        public void Enters(Fighter f, int den, bool far = false) { Goes(f, Dens.Door(den, far).Front); Assert.True(Does(f, Delving.Through)); }
        public DepthsNews News(Fighter f) => DepthsNews.Read(Heard.Last(h => h.Who == f && h.What.Kind == EventKind.Depths).What);
        /// <summary>Everybody in a room is beaten by these.</summary>
        public void Clears(int den, int room, params Fighter[] by) { foreach (var b in Region.Hollows!.In(den).Where(b => b.Mind.Room == room).ToList()) foreach (var f in by) { if (b.Foe.Alive) { b.Foe.Hp = f == by[^1] ? 1 : b.Foe.Hp; Region.Wounded(b, f, 10); if (f == by[^1]) { b.Foe.Hp = 0; Region.Wounded(b, f, 10); } } } }
    }

    [Fact]
    public void EveryDenHasAPlaceOfItsOwnBesideTheLand()
    {
        Assert.InRange(Dens.Count, 10, 200); var doors = Dens.Doors.Select(d => Dens.Behind(d)).Distinct().Count(); Assert.Equal(Dens.Count, doors);
        for (var den = 0; den < Dens.Count; den++)
        {
            var g = Dens[den]; foreach (var r in g.Plan.Rooms)
            {
                var at = g.Middle(r.Number); foreach (var corner in new[] { new Vector3((float)r.Wide / 2, 0, (float)r.Deep / 2), new Vector3((float)-r.Wide / 2, 0, (float)-r.Deep / 2) }) Assert.Equal(den, Dens.At(at.X + corner.X, at.Z + corner.Z));
                Assert.Equal(at.Y, World.Land.Height(at.X, at.Z)); Assert.True(Map.Under(at.Down())); Assert.InRange(World.Land.Water(at.X, at.Z), -2000, -900); Assert.Equal(r.Number, g.Room(at));
            }
        }
        Assert.Equal(-1, Dens.At(0, 0)); Assert.False(Map.Under(default)); Assert.Null(World.Below(default)); Assert.Same(Map.Ruin, World.Below(Map.Ruin.Landing.Down()));
    }

    [Fact]
    public void TheWallsStopABodyAndTheHallsLetItThrough()
    {
        foreach (var den in Enumerable.Range(0, Dens.Count).Where(d => Dens.Plan(d) is { Tunnel: true } or { Core: not null }).Take(6))
        {
            var g = Dens[den];
            foreach (var h in g.Plan.Halls)
            {
                // On foot from room to room, as creatures go, and nothing is in the way.
                var at = g.Middle(h.From) + new Vector3(3, 0, 0); var to = g.Middle(h.To) + new Vector3(3, 0, 0); var steps = 0;
                while (Space.Length(Space.Flat(to - at)) > 1 && steps++ < 400) { var way = Space.Flat(g.Way(at, to) - at); var next = World.Around((at + way / Math.Max(way.Length(), 0.01f) * 0.4f).Down(), 0.5f); var on = new Vector3(next.X, World.Land.Under(new(next.X, at.Y, next.Y)), next.Y); Assert.True(World.Land.Passes(at, on, 1), $"{den} {h.From}-{h.To} at {at - g.Origin}"); Assert.True(MathF.Abs(on.Y - at.Y) < 0.42f); at = on; }
                Assert.InRange(steps, 1, 399);
            }
            foreach (var r in g.Plan.Rooms) for (var turn = 0; turn < 16; turn++) { var from = g.Middle(r.Number) + new Vector3(0, 1.5f, 0); if (r.Kind == DenRoomKind.Core) from.Y += 2.5f; var way = Space.Facing(turn * MathF.Tau / 16 + 0.1f); if (World.Land.Hit(from, from + way * 60, out var stop)) Assert.True(g.Holds(stop - way * 0.2f), $"{den} room {r.Number} turn {turn}: {stop - g.Origin}"); else Assert.Fail($"{den} room {r.Number} has a hole"); }
        }
    }

    [Fact]
    public void TheDoorLeadsInAndOutAndEverybodyLivesThereOnlyMeanwhile()
    {
        var t = new Test(2); var door = Dens.Door(Dungeon); Assert.False(t.Region.Hollows!.Concerns(t.Ada)); t.Enters(t.Ada, Dungeon); var g = Dens[Dungeon]; Assert.InRange(Vector3.Distance(t.Ada.Feet, g.Landing), 0, 1.5f);
        var lives = t.Region.Hollows.In(Dungeon).ToList(); Assert.Equal(g.Plan.Groups.Sum(p => p.Spots.Count), lives.Count); Assert.All(lives, b => { Assert.InRange(Vector3.Distance(b.Feet, g.Dwellers(C).First(d => Vector3.Distance(d.At, b.Feet) < 0.1f).At), 0, 0.1f); Assert.InRange(b.Foe.Level, g.Plan.Levels.Least, g.Plan.Levels.Most); });
        t.Run(0.5); Assert.Equal(new DepthsNews(0, false, -1, Dungeon), t.News(t.Ada)); Assert.DoesNotContain(t.Heard, h => h.Who == t.All[1] && h.What.Kind == EventKind.Depths && h.What.C > 0); var place = Dens.Place(Dungeon); Assert.Equal(g.Plan.Region(C, t.Region.Country!.Where.At(place.X, place.Z), false).Aether.OrderBy(d => d.Key), t.Ada.Fight.Region.Aether.OrderBy(d => d.Key));
        // Somebody else comes to the same ones.
        t.Enters(t.All[1], Dungeon); Assert.Equal(lives, t.Region.Hollows.In(Dungeon)); t.Run(0.2); Assert.InRange(Vector2.Distance(t.Ada.At, t.All[1].At), 0, 3);
        t.Goes(t.Ada, g.Landing); t.Goes(t.All[1], g.Landing); foreach (var f in t.All) { Assert.True(t.Does(f, Delving.Through)); Assert.InRange(Vector2.Distance(f.At, door.Front.Down()), 0, 1.1f); } t.Run(5); Assert.Single(t.Region.Hollows.Open); t.Run(20); Assert.Empty(t.Region.Hollows.Open); Assert.All(lives, b => Assert.True(b.Absent)); Assert.Equal(C.Regions.Count > 0, t.Ada.Fight.Region.Id.Length > 0);
    }

    [Fact]
    public void AWayDownHasTwoEnds()
    {
        var t = new Test(); t.Enters(t.Ada, Tunnel); var g = Dens[Tunnel]; Assert.InRange(Vector3.Distance(t.Ada.Feet, g.Landing), 0, 1.5f); Assert.False(t.Does(t.Ada, Delving.Through) && Seed.IsDeep(t.Ada.At.Y)); Assert.Empty(t.Region.Hollows!.In(Tunnel));
        t.Goes(t.Ada, g.FarEnd!.Value); Assert.True(t.Does(t.Ada, Delving.Through)); Assert.True(Seed.IsDeep(t.Ada.At.Y)); t.Run(1); Assert.Equal("underdeep", t.Ada.Fight.Region.Id);
        Assert.True(t.Does(t.Ada, Delving.Through)); Assert.InRange(Vector3.Distance(t.Ada.Feet, g.FarEnd.Value), 0, 1.5f); t.Goes(t.Ada, g.Landing); Assert.True(t.Does(t.Ada, Delving.Through)); Assert.False(Seed.IsDeep(t.Ada.At.Y));
    }

    [Fact]
    public void TheChestIsForEachAndTheCoreForAll()
    {
        var t = new Test(2); var (ada, ben) = (t.Ada, t.All[1]); foreach (var f in t.All) t.Enters(f, Dungeon); var g = Dens[Dungeon]; var heart = g.Plan.CoreRoom!.Number; Assert.False(t.Does(ada, Delving.Chest));
        foreach (var r in g.Plan.Rooms) t.Clears(Dungeon, r.Number, ada, ben); t.Run(0.2); foreach (var f in t.All) { f.Fight.Alone(); f.Life.Hp = 1e6; }
        t.Goes(ada, g.Chest!.Value + new Vector3(0, 0, 1)); Assert.True(t.Does(ada, Delving.Chest)); Assert.False(t.Does(ada, Delving.Chest)); t.Run(0.2); Assert.True(t.News(ada).Open); Assert.False(t.News(ben).Open); t.Goes(ben, g.Chest.Value + new Vector3(0, 0, 1)); Assert.True(t.Does(ben, Delving.Chest));
        var before = t.All.Select(f => f.Life.Belongings!.Goods.Values.Sum()).ToList(); t.Goes(ada, g.Middle(heart) + new Vector3(0, 0, -2.5f)); t.Goes(ben, g.Middle(heart) + new Vector3(2.5f, 0, 0)); Assert.True(t.Does(ada, Delving.Core)); Assert.False(t.Does(ben, Delving.Core)); Assert.True(t.Region.Hollows!.Dark(Dungeon)); Assert.InRange(t.All.Select((f, i) => f.Life.Belongings!.Goods.Values.Sum() - before[i]).Sum(), 1, 100);
        foreach (var f in t.All) { Assert.Equal(new DepthsNews(7, true, ada.Number, Dungeon), t.News(f)); }
        // Nobody comes back, not even after a day, until the core has grown again.
        var day = t.Region.DayMinutes * 60; foreach (var f in t.All) { t.Goes(f, g.Landing); Assert.True(t.Does(f, Delving.Through)); } t.Run(21); t.Region.Age += day; t.Enters(ada, Dungeon); Assert.Empty(t.Region.Hollows.In(Dungeon));
    }

    [Fact]
    public void RoomsFillAgainOnceADayAndNeverAroundSomebody()
    {
        var t = new Test(); t.Enters(t.Ada, Dungeon); var g = Dens[Dungeon]; var first = g.Plan.Groups[0].Room; var many = t.Region.Hollows!.In(Dungeon).Count(b => b.Mind.Room == first); int Stand() => t.Region.Hollows.In(Dungeon).Count(b => b.Mind.Room == first && b.Foe.Alive); t.Clears(Dungeon, first, t.Ada); t.Run(0.2); Assert.Equal(0, Stand());
        t.Goes(t.Ada, g.Landing); Assert.True(t.Does(t.Ada, Delving.Through)); t.Run(21); t.Enters(t.Ada, Dungeon); Assert.Equal(0, Stand()); t.Run(0.2);
        // The next day somebody still stands there.
        t.Goes(t.Ada, g.Middle(first)); t.Ada.Fight.Alone(); t.Region.Age += t.Region.DayMinutes * 60; t.Run(0.3); Assert.Equal(0, Stand()); var far = g.Plan.Rooms.First(r => !g.Plan.Beside(first, r.Number)); t.Goes(t.Ada, g.Middle(far.Number)); t.Run(0.3); Assert.Equal(many, Stand());
    }

    [Fact]
    public void WhoIsMissingStaysMissingWhenAnotherServerGoesOn()
    {
        var t = new Test(); t.Enters(t.Ada, Dungeon); var g = Dens[Dungeon]; var first = g.Plan.Groups[0]; t.Clears(Dungeon, first.Room, t.Ada); t.Run(0.2); var now = DateTime.UnixEpoch.AddDays(3); var kept = t.Region.Kept(now);
        var u = new Test(); Worlds.Read(u.Region, kept, now); u.Enters(u.Ada, Dungeon); Assert.Equal(g.Plan.Groups.Sum(p => p.Spots.Count) - first.Spots.Count, u.Region.Hollows!.In(Dungeon).Count());
    }

    [Fact]
    public void AChamberOfACaveIsFoundAndWhatGrowsThereCanBePicked()
    {
        var t = new Test(); var xp = t.Ada.Life.FormXp + t.Ada.Life.FormLevel * 1e6; t.Enters(t.Ada, Cave); var g = Dens[Cave]; t.Run(0.6); Assert.True(t.Ada.Life.FormXp + t.Ada.Life.FormLevel * 1e6 > xp); Assert.True(t.Region.Dim(t.Ada.Feet));
        var den = First(p => p.Finds.Count > 0); if (den != Cave) { t.Goes(t.Ada, g.Landing); Assert.True(t.Does(t.Ada, Delving.Through)); t.Enters(t.Ada, den); g = Dens[den]; } var find = g.Finds.First(); t.Goes(t.Ada, find.At + new Vector3(0.5f, 0, 0)); foreach (var r in g.Plan.Rooms) t.Clears(den, r.Number, t.Ada); t.Ada.Fight.Alone(); t.Ada.Life.Hp = 1e6;
        var place = Growth.Below + den * Growth.EachDen; Assert.Equal(ItemUse.NotHere, t.Region.Grounds.Gather(t.Ada, place + 900)); var use = t.Region.Grounds.Gather(t.Ada, place); Assert.NotEqual(ItemUse.NotHere, use);
    }

    [Fact]
    public void WhoeverRestsAtTheShrineBelowCanLeaveByIt()
    {
        var den = Enumerable.Range(0, Dens.Count).FirstOrDefault(d => Dens[d].Shrine is not null, -1); Assert.True(den >= 0); var t = new Test(); t.Ada.Fight.Visit(LiveCombat.Wayshrine); t.Enters(t.Ada, den); t.Goes(t.Ada, Dens[den].Shrine!.Value + new Vector3(2, 0, -2)); t.Run(0.2); t.Ada.Life.Motes = 100;
        t.Region.Passages.Do(t.Ada, new Input(1, Press.Travel, t.Region.Now, Skill: Passages.Ley + LiveCombat.Wayshrine)); Assert.Equal((int)WayNews.Follows, t.Heard.Last(h => h.What.Kind == EventKind.Way).What.Who); t.Run(C.Config.Spec.Leylines.Seconds + 1); Assert.InRange(t.Ada.At.Length(), 0, 5);
    }

    private const double RealDay = 86400;

    [Fact]
    public void ANewDungeonGrowsEveryRealWeekWhileNobodyIsNear()
    {
        var land = Seed.Earth.World.Lands[0].Id; var next = Dens.Doors.First(d => d.Place.Kind == PlaceKind.Knot && d.Place.Land == land); var den = Dens.Behind(next); var above = next.At with { Y = next.At.Y + 14 }; bool Ruin(PlayedRegion r) { for (var turn = 0; turn < 24; turn++) for (var far = 1f; far < 6; far += 0.5f) { var at = above + Space.Facing(turn * MathF.Tau / 24) * far; if (r.Map.Land.Floor(at, out _) > r.Map.Land.Height(at.X, at.Z) + 0.2f) return true; } return false; }
        var t = new Test(2); var (ada, ben) = (t.Ada, t.All[1]); t.Goes(ada, next.Front); t.Goes(ben, next.At + new Vector3(100, 0, 0)); t.Run(0.6); Assert.False(t.Does(ada, Delving.Through)); Assert.False(Ruin(t.Region));
        // Its time has come, but its stones wait until nobody can see them rise.
        t.Region.Age = 7 * RealDay; t.Goes(ada, new(0, World.Land.Height(0, 0), 0)); t.Run(1); Assert.False(Ruin(t.Region)); t.Goes(ben, new(3, World.Land.Height(3, 0), 0)); t.Run(1); Assert.True(Ruin(t.Region)); Assert.False(Ruin(new PlayedRegion(C, World, 1))); Assert.False(Ruin(new Test().Region));
        var later = Dens.Doors.Where(d => d.Place.Kind == PlaceKind.Knot && d.Place.Land == land).Skip(1).First(); t.Goes(ben, later.Front); Assert.False(t.Does(ben, Delving.Through)); t.Enters(ada, den); Assert.NotEmpty(t.Region.Hollows!.In(den)); Assert.Equal(6, t.Region.Hollows.Cores.Grown(21 * RealDay)); Assert.Equal(3, t.Region.Hollows.Cores.Grown(6.9 * RealDay));
        // Where a server goes on, whatever has grown is simply there.
        var u = new Test(0); u.Region.Age = 7 * RealDay; u.Run(0.5); Assert.True(Ruin(u.Region));
    }

    [Fact]
    public void ABrokenCoreGivesItsAspectToTheLandOnceForAsLongAsTheWorldLives()
    {
        var t = new Test(2); var (ada, ben) = (t.Ada, t.All[1]); var g = Dens[Dungeon]; var aspect = g.Plan.Aspect!; var place = Dens.Place(Dungeon); var plain = t.Region.Country!.Where.At(place.X, place.Z).Aether[aspect]; t.Goes(ben, Dens.Door(Dungeon).Front); t.Run(0.6); Assert.Equal(plain, ben.Fight.Region.Aether[aspect]);
        void Breaks(Test r, Fighter f) { r.Enters(f, Dungeon); foreach (var room in g.Plan.Rooms) r.Clears(Dungeon, room.Number, f); r.Run(0.2); f.Fight.Alone(); f.Life.Hp = 1e6; r.Goes(f, g.Middle(g.Plan.CoreRoom!.Number) + new Vector3(0, 0, -2.5f)); Assert.True(r.Does(f, Delving.Core)); }
        Breaks(t, ada); t.Run(0.6); var more = ben.Fight.Region.Aether[aspect]; Assert.Equal(Math.Max(plain, Math.Min(C.Areas.Rules.Dungeon.DensityAtMost, plain * 1.05)), more, 9); foreach (var f in t.All) Assert.Equal($"{Dungeon}", t.Heard.Last(h => h.Who == f && h.What.Kind == EventKind.Cores).What.Text);
        // Another server goes on with that world, and whoever comes hears of it.
        var now = DateTime.UnixEpoch.AddDays(3); var u = new Test(0); Worlds.Read(u.Region, t.Region.Kept(now), now); var cid = u.Region.Join("Cid", u.Region.NewLife("human"), default); cid.Life.Hp = 1e6; Assert.Equal($"{Dungeon}", u.Heard.Last(h => h.What.Kind == EventKind.Cores).What.Text); u.Goes(cid, Dens.Door(Dungeon).Front); u.Run(0.6); Assert.Equal(more, cid.Fight.Region.Aether[aspect], 9);
        // It has grown back after a week, and gives nothing more when it breaks again.
        var w = new Test(0); Worlds.Read(w.Region, u.Region.Kept(now), now.AddDays(Depths.DarkDays + 1)); var dan = w.Region.Join("Dan", w.Region.NewLife("human"), default); dan.Life.Hp = 1e6; w.Run(0.2); Assert.False(w.Region.Hollows!.Dark(Dungeon)); Breaks(w, dan); Assert.True(w.Region.Hollows.Dark(Dungeon)); Assert.Equal($"{Dungeon}", w.Heard.Last(h => h.What.Kind == EventKind.Cores).What.Text);
        w.Goes(dan, g.Landing); Assert.True(w.Does(dan, Delving.Through)); w.Run(0.6); Assert.Equal(more, dan.Fight.Region.Aether[aspect], 9);
    }
}
