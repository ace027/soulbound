using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The rooms under the dungeons and behind the cave mouths of a seed. Set SOULBOUND_ALL_WORLDS to try 400 seeds in place of 12.</summary>
public class DungeonPlanTests
{
    private static readonly int Count = Environment.GetEnvironmentVariable("SOULBOUND_ALL_WORLDS") is null ? 12 : 400;
    private static WorldGround Ground(int seed) => WorldGround.Of(Content.Lands, WorldGenerator.Build(Content.Lands, (ulong)seed));
    private static double Off(double x, double z) => Math.Sqrt(x * x + z * z);
    private static readonly DungeonRules Rules = Content.Areas.Rules.Dungeon;

    private static readonly Lazy<List<(string Where, WorldPlace Place, DungeonPlan Plan)>> All = new(() => [.. Enumerable.Range(1, Count).AsParallel().AsOrdered().SelectMany(seed => { var g = Ground(seed); return g.Places.Where(DungeonPlan.Under).Select(p => ($"seed {seed}, {p.Id}", p, DungeonPlan.Of(Content, g, p))); })]);
    private static void Everywhere(Action<string, WorldPlace, DungeonPlan> look) => Parallel.ForEach(All.Value, d => look(d.Where, d.Place, d.Plan));

    [Fact]
    public void TheSameSeedDigsTheSameRooms()
    {
        var one = Ground(7); var two = Ground(7);
        foreach (var p in one.Places.Where(DungeonPlan.Under))
        {
            DungeonPlan a = DungeonPlan.Of(Content, one, p), b = DungeonPlan.Of(Content, two, two.Places.Single(q => q.Id == p.Id)); Assert.Equal(a.Rooms, b.Rooms); Assert.Equal(a.Halls, b.Halls); Assert.Equal(a.Finds, b.Finds);
            Assert.Equal(a.Groups.Select(g => (g.Room, g.Creature, g.Level, g.Spots.Count)), b.Groups.Select(g => (g.Room, g.Creature, g.Level, g.Spots.Count))); Assert.Equal(a.Aspect, b.Aspect);
        }
        var ruins = All.Value.Where(d => d.Place.Id == "the_old_ruin").Take(12).ToList(); var shapes = ruins.Select(d => string.Join(" ", d.Plan.Rooms.Select(r => $"{r.X:0},{r.Z:0}"))).Distinct().Count(); Assert.True(shapes >= 6, $"{shapes} shapes in {ruins.Count} worlds");
    }

    [Fact]
    public void AWayDownIsTheSameFromBothEndsAndNobodyLivesInIt()
    {
        var some = 0;
        foreach (var g in Enumerable.Range(1, Count).AsParallel().Select(Ground).Where(g => g.Deep is not null).ToList())
        {
            var mouths = g.Places.Where(p => p.Kind == PlaceKind.CaveMouth && !g.IsDeep(p.Z)).ToList(); Assert.Equal(3, mouths.Count); some++;
            foreach (var m in mouths)
            {
                var foot = DungeonPlan.OtherEnd(g, m); Assert.True(g.IsDeep(foot.Z)); Assert.Equal(m, DungeonPlan.OtherEnd(g, foot)); Assert.True(DungeonPlan.HasDoor(m) && DungeonPlan.HasDoor(foot) && !DungeonPlan.Under(m));
                DungeonPlan a = DungeonPlan.Of(Content, g, m), b = DungeonPlan.Of(Content, g, foot); Assert.Equal(a.Id, b.Id); Assert.Equal(a.Rooms, b.Rooms); Assert.Equal(a.Halls, b.Halls);
                Assert.True(a.Tunnel); Assert.Empty(a.Groups); Assert.Empty(a.Finds); Assert.InRange(a.Length, 170, 230); Assert.Equal(18, Math.Abs(a.Rooms[^1].Down - a.Rooms[0].Down), 0.01);
            }
        }
        Assert.True(some > 0);
    }

    [Fact]
    public void EveryCoreHasItsRoomsAndThoseWhoGuardIt() => Everywhere((where, place, d) =>
    {
        if (place.Kind == PlaceKind.Caves) { Assert.InRange(d.Rooms.Count, Content.Lands.Rules.CavesInSystem[0], Content.Lands.Rules.CavesInSystem[1]); Assert.Equal(d.Rooms.Count - 1, Assert.Single(d.Groups).Room); Assert.True(d.Finds.Count <= 1 && d.Core is null && d.Aspect is null, where); return; }
        var floors = Rules.Floors[d.Core!]; for (var f = 0; f < floors.Length; f++) Assert.True(d.Rooms.Count(r => r.Floor == f) == floors[f], where); Assert.Equal(floors.Sum(), d.Rooms.Count);
        List<string> In(DenRoom? r) => [.. d.Groups.Where(g => g.Room == r!.Number).Select(g => g.Creature)]; string? Tier(DenRoom r) => Content.Creatures[In(r)[0]].Tier;
        Assert.True(d.Rooms.Count(r => r.Kind == DenRoomKind.Core) == 1 && d.Rooms.Count(r => r.Kind == DenRoomKind.Treasury) == 1 && d.Rooms[0].Kind == DenRoomKind.Entrance && In(d.Rooms[0]).Count == 0, where); Assert.Equal([Rules.Mimic], In(d.Treasury));
        foreach (var r in d.Rooms) Assert.True(r.Kind is DenRoomKind.Entrance or DenRoomKind.Shrine || d.GauntletIn(r.Number) is not null || r.Kind == DenRoomKind.Puzzle ? In(r).Count == 0 : In(r).Count == 1, $"{where}: {r}");
        Assert.Equal(d.Core == "shard" ? 0 : 1, d.Groups.Count(g => g.Creature == Rules.Warden)); Assert.Equal(d.Core == "shard" ? 0 : 1, d.Groups.Count(g => g.Creature == Rules.DoorKeeper)); Assert.True(d.Core == "shard" || d.Rooms.Any(r => r.Kind == DenRoomKind.Shrine), where);
        if (d.Core == "crystal") Assert.Equal([Rules.Warden], In(d.CoreRoom)); if (d.Core == "heart") { Assert.Equal("champion", Tier(d.CoreRoom!)); Assert.Equal([Rules.Warden], In(d.Rooms[d.CoreRoom!.Before])); }
        if (d.Core != "shard") Assert.Contains(d.Rooms, r => r.Kind == DenRoomKind.Guard && d.Rooms.Any(n => n.Before == r.Number && n.Floor == floors.Length - 1 && n.Floor == r.Floor + 1));
        // Whoever is farther in is never weaker, and all of them fit the land.
        var way = new List<int>(); for (var at = d.CoreRoom!.Number; at >= 0; at = d.Rooms[at].Before) way.Add(at); way.Reverse(); var levels = way.SelectMany(r => d.Groups.Where(g => g.Room == r && g.Creature != Rules.Warden).Select(g => g.Level)).ToList(); Assert.Equal(levels.Order(), levels);
        var (least, most) = (Areas.Lairs(Content, place)[0].Lowest, Areas.Lairs(Content, place)[0].Highest); Assert.All(d.Groups, g => Assert.InRange(g.Level, least, most));
    });

    [Fact]
    public void RoomsAndHallsNeverMeetExceptAtTheirDoors() => Everywhere((where, _, d) =>
    {
        foreach (var a in d.Rooms) foreach (var b in d.Rooms) if (a.Number < b.Number) Assert.True(Math.Abs(a.X - b.X) - (a.Wide + b.Wide) / 2 >= 3 || Math.Abs(a.Z - b.Z) - (a.Deep + b.Deep) / 2 >= 3, $"{where}: rooms {a.Number} and {b.Number}");
        Assert.Equal(d.Rooms.Count - 1, d.Halls.Count);
        foreach (var h in d.Halls)
        {
            Assert.True(h.Length >= 3 && Math.Abs(h.DownB - h.DownA) / h.Length <= .5, $"{where}: a hall of {h.Length:0} m that falls {h.DownB - h.DownA:0}");
            for (var t = 0.0; t <= 1; t += .05) { double x = h.AX + (h.BX - h.AX) * t, z = h.AZ + (h.BZ - h.AZ) * t; foreach (var r in d.Rooms) if (r.Number != h.From && r.Number != h.To) Assert.False(r.Holds(x, z, -2.4), $"{where}: the hall from {h.From} to {h.To} meets room {r.Number}"); foreach (var o in d.Halls) if (o != h && o.At(x, z) is var (along, aside) && along is > -.05 and < 1.05) Assert.True(aside > DenHall.Width + 1, $"{where}: two halls meet"); }
        }
        foreach (var g in d.Groups) foreach (var s in g.Spots) Assert.True(d.Rooms[g.Room].Holds(s.X, s.Z, 1.4), $"{where}: {g.Creature} stands in a wall"); foreach (var f in d.Finds) Assert.True(d.Rooms[f.Room].Holds(f.X, f.Z, 1), $"{where}: {f.Material} in a wall");
    });

    /// <summary>Whoever follows the way gets from each room to every other one, and never into a wall.</summary>
    [Fact]
    public void TheWayLeadsFromEveryRoomToEveryOther() => Everywhere((where, _, d) =>
    {
        foreach (var from in d.Rooms) foreach (var to in d.Rooms)
            {
                double x = from.X + from.Wide / 2 - 1, z = from.Z - from.Deep / 2 + 1; var goal = (X: to.X - to.Wide / 2 + 1, Z: to.Z + to.Deep / 2 - 1); var steps = 0;
                while (Off(goal.X - x, goal.Z - z) > .5) { var (nx, nz) = d.Way(x, z, goal.X, goal.Z); double vx = nx - x, vz = nz - z, far = Off(vx, vz), step = Math.Min(.4, far); if (far > 0) { x += vx / far * step; z += vz / far * step; } Assert.True(d.Holds(x, z) && ++steps < 4000, $"{where}: from room {from.Number} to {to.Number}, stuck at {x:0.0} {z:0.0}"); }
            }
    });

    [Fact]
    public void TheAspectOfTheCoreIsDenseInside() => Everywhere((where, place, d) =>
    {
        var land = Content.Lands.Lands.First(l => l.Id == place.Land); var out_ = LandSet.Aspects.ToDictionary(a => a, a => land.Rich.Contains(a) ? 1.4 : 1.0); var inside = d.Aether(Content, out_);
        if (d.Aspect is null) { Assert.Equal(out_, inside); return; } Assert.Contains(d.Aspect, land.Rich); Assert.Equal(Rules.DensityAtMost, inside[d.Aspect], 6); if (Weave.OppositeOf(d.Aspect) is { } other) Assert.Equal(out_[other] / Rules.Density, inside[other], 6);
    });
}
