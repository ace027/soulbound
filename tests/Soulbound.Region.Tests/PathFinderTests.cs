using Soulbound.Regions.Ground;
using Soulbound.WorldChanges;
using Scenario = Soulbound.Regions.Scenario;

namespace Soulbound.Region.Tests;

public class PathFinderTests
{
    private static Place Large(int seed = 1) => new(0, 0, 0, new Town(TownSize.Large), seed);

    /// <summary>Compares with a search that has no guess and no limit, on fields of random blocks and rough ground.</summary>
    [Fact]
    public void WaysAreTheShortestAndTouchNothing()
    {
        var rng = new Random(5); var finder = new PathFinder(); var corners = new List<int>(); int reached = 0, not = 0;
        for (var field = 0; field < 40; field++)
        {
            var place = Large(field); var map = place.Map;
            for (var i = 0; i < 100; i++) map.Add(new Block(rng.Next(-30, 30), rng.Next(-30, 10), 0.2f + rng.NextSingle() * 3, 0.2f + rng.NextSingle() * 3), 1);
            for (var i = 0; i < 20; i++) map.GroundChanged(place.World.Ground, Applied(place, new GroundChange(GroundKind.Crater, rng.Next(-1900, 1900), 30, rng.Next(-1900, 600), 0, 0, 0, 140)));
            int from = map.NearestOpen(rng.Next(-30, 30), rng.Next(-30, 10)), to = map.NearestOpen(rng.Next(-30, 30), rng.Next(-30, 10));
            if (from < 0 || to < 0) continue;
            var least = Slowly(map, from); var found = finder.Find(map, from, to, corners);
            Assert.Equal(least.TryGetValue(to, out var cost), found);
            if (!found) { not++; continue; }
            reached++; Assert.Equal(cost, finder.LastCost);
            var at = from;
            foreach (var next in corners)
            {
                var (ax, az) = WalkMap.At(at); var (bx, bz) = WalkMap.At(next);
                Assert.True(map.Clear(ax, az, bx, bz, smooth: false)); at = next;
            }
            Assert.Equal(to, at);
        }
        Assert.True(reached > 15 && not > 0, $"{reached} reached, {not} not");
    }

    private static GroundChange Applied(Place p, GroundChange c) { c = c with { ToX = c.X, ToY = c.Y, ToZ = c.Z }; p.World.Ground.Apply(c); return c; }

    private static Dictionary<int, int> Slowly(WalkMap map, int from)
    {
        var least = new Dictionary<int, int> { [from] = 0 }; var open = new PriorityQueue<int, int>(); open.Enqueue(from, 0);
        while (open.TryDequeue(out var here, out var cost))
        {
            if (cost > least[here]) continue;
            var (x, z) = WalkMap.At(here);
            for (var dz = -1; dz <= 1; dz++)
                for (var dx = -1; dx <= 1; dx++)
                {
                    if ((dx == 0 && dz == 0) || !WalkMap.Inside(x + dx, z + dz)) continue;
                    var next = WalkMap.Index(x + dx, z + dz);
                    if (map.Blocked(next) || map.Blocked(WalkMap.Index(x + dx, z)) || map.Blocked(WalkMap.Index(x, z + dz))) continue;
                    var total = cost + (dx != 0 && dz != 0 ? 14 : 10) * (map.Rough(next) ? 4 : 1);
                    if (least.TryGetValue(next, out var known) && known <= total) continue;
                    least[next] = total; open.Enqueue(next, total);
                }
        }
        return least;
    }

    [Fact]
    public void AClosedTownStopsASearchEarly()
    {
        var map = Large().Map; var finder = new PathFinder(); var corners = new List<int>();
        Assert.False(finder.Find(map, map.NearestOpen(0, 0), map.NearestOpen(1, 22), corners));
        Assert.Equal(PathFinder.MostPoints, finder.Points);
        var (x, z) = WalkMap.At(corners[^1]); Assert.InRange(x, -2, 4); Assert.InRange(z, 15, 17);   // as near as it can get: at the wall
    }

    /// <summary>One squad alone before the battle town. First the wall stops it, then a breach lets it in.</summary>
    [Fact]
    public void ASquadWaitsAtTheWallAndGoesInThroughABreach()
    {
        var scenario = Scenario.Make("battle"); var ground = new Settlements(scenario, 1); var town = ground.Places[0]; float x = 3, z = 0;
        void Walk(int from, int updates)
        {
            for (var u = from; u < from + updates; u++)
            {
                ground.Update(u); ground.FindWays(); var (dx, dz) = ground.Way(0, x, z, 3, 21.5f);
                x += dx * 0.2f; z += dz * 0.2f; ground.PushOut(ref x, ref z, 1.5f);
            }
        }
        Walk(0, 400);
        Assert.InRange(z, 14, 17.5f);
        for (var i = 0; i < 400 && !Breached(); i++) town.Change(-25, 12);
        Assert.True(Breached());
        Walk(400, 1200);
        Assert.InRange(x, 2, 4); Assert.InRange(z, 20.5f, 22);

        bool Breached() => new PathFinder().Find(town.Map, town.Map.NearestOpen(0, 0), town.Map.NearestOpen(3, 21.5f), []);
    }
}
