using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The second to sixth spot of each land where a dungeon can grow, on the ground.</summary>
public class KnotTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static readonly int Count = Environment.GetEnvironmentVariable("SOULBOUND_ALL_WORLDS") is null ? 12 : 400;
    private static readonly Lazy<List<WorldGround>> All = new(() => [.. Enumerable.Range(1, Count).AsParallel().AsOrdered().Select(s => WorldGround.Of(Content.Lands, WorldGenerator.Build(Content.Lands, (ulong)s)))]);
    private static double Off(double x, double z) => Math.Sqrt(x * x + z * z);
    private static bool Grown(WorldPlace p) => Content.Lands[p.Land].Dens.Contains(p.Id);

    [Fact]
    public void EveryLandHasThreeDungeonsAndRoomForThreeMore()
    {
        var far = new List<double>(); var tiers = new List<int>(); var alone = 0; var lands = 0; var few = new List<string>();
        foreach (var g in All.Value)
        {
            var dens = g.Places.Where(p => p.Kind != PlaceKind.Wellspring && Content.Lands.Lands.Exists(l => l.Id == p.Land) && Grown(p)).ToList(); Assert.Equal(dens.Count, dens.Select(p => p.Id).Distinct().Count());
            foreach (var land in g.World.Lands)
            {
                var here = dens.Where(p => p.Land == land.Id).ToList(); var where = $"seed {g.World.Facts.Seed}, {land.Id}"; var rules = Content.Lands.Rules; lands++;
                if (here.Count != rules.DungeonsAtMost - 1) { few.Add($"{where}: {here.Count} spots"); continue; } Assert.True(g.Places.Count(p => p.Land == land.Id && p.Kind == PlaceKind.Dungeon) == rules.DungeonsAtStart, where);
                if (here.Any(p => p.Kind == PlaceKind.Dungeon && Areas.CoreOf(Content, p) == "shard")) alone++;
                for (var n = 0; n < here.Count; n++)
                {
                    var p = here[n]; Assert.Equal(land.Id, g.LandAt(p.X, p.Z)); Assert.Equal(g.AreaAt(p.X, p.Z)!.Tier, p.Tier); Assert.InRange(g.Height(p.X, p.Z), 1, 1000); if (p.Kind == PlaceKind.Dungeon) tiers.Add(p.Tier);
                    var (x, z) = g.Middle(land.Dungeons[n + 1].At); far.Add(Off(p.X - x, g.Flat(p.Z) - z)); if (far[^1] > 1500) output.WriteLine($"{where}: {p.Id} moved {far[^1]:0} m");
                    // Level, dry and open, with room to walk around the ruin.
                    for (var i = 0; i < 24; i++) { var (dx, dz) = (Math.Cos(i * Math.PI / 12), Math.Sin(i * Math.PI / 12)); foreach (var r in new[] { 5.0, 12, 20 }) Assert.True(g.Standable(p.X + dx * r, p.Z + dz * r), $"{where}: {p.Id}, {r} m off"); }
                    Assert.Null(g.WayGap(p.X, p.Z)); Assert.All(g.Places.Where(q => q != p), q => Assert.True(Off(q.X - p.X, q.Z - p.Z) > q.Radius + p.Radius + 60, $"{where}: {p.Id} beside {q.Id}"));
                }
            }
        }
        far.Sort(); output.WriteLine($"moved {far[far.Count / 2]:0} m in the middle, {far[^1]:0} m at most; tiers {string.Join(", ", tiers.GroupBy(t => t).OrderBy(t => t.Key).Select(t => $"{t.Key}: {100.0 * t.Count() / tiers.Count:0}%"))}; {100.0 * alone / lands:0}% of the lands have a Shard among the two");
        Assert.Empty(few); Assert.True(far[far.Count / 2] < 200);
    }

    /// <summary>No path leads there, but whoever leaves the nearest one gets there on foot, without climbing or swimming.</summary>
    [Fact]
    public void EachCanBeWalkedToFromARoadOrATrail()
    {
        var longest = new System.Collections.Concurrent.ConcurrentBag<double>(); var closed = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.ForEach(All.Value, g =>
        {
            foreach (var p in g.Places.Where(p => p.Kind == PlaceKind.Knot || p.Kind == PlaceKind.Dungeon && Grown(p)))
            {
                // Long strides first. Where they miss a narrow pass, short ones look again.
                var goal = g.Ways.SelectMany(w => w.Line).Where(l => g.IsDeep(l.Z) == g.IsDeep(p.Z)).MinBy(l => Off(l.X - p.X, l.Z - p.Z)); var (there, around) = Walk(8); if (there < 0) (there, around) = Walk(4);
                if (there < 0) closed.Add($"seed {g.World.Facts.Seed}, {p.Land}: {p.Id}, {around} steps around it"); else longest.Add(there);

                (double Far, int Around) Walk(double step)
                {
                    var seen = new HashSet<(int, int)> { (0, 0) }; var open = new PriorityQueue<(int X, int Z, int Far), double>(); open.Enqueue((0, 0, 0), 0);
                    while (open.TryDequeue(out var at, out _))
                        foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                        {
                            var to = (X: at.X + dx, Z: at.Z + dz); if (!seen.Add(to)) continue; double x = p.X + to.X * step, z = p.Z + to.Z * step; if (!g.Standable(x, z) || !g.Standable(x - dx * step / 2, z - dz * step / 2)) continue;
                            if (g.WayGap(x, z) < 6) return (at.Far * step, seen.Count); open.Enqueue((to.X, to.Z, at.Far + 1), Off(goal.X - x, goal.Z - z) + .5 * step * at.Far);
                        }
                    return (-1, seen.Count);
                }
            }
        });
        output.WriteLine($"{closed.Count} of {closed.Count + longest.Count} closed in; {longest.Max():0} m from a way at most, {longest.Order().ElementAt(longest.Count / 2):0} m in the middle"); foreach (var c in closed.Order().Take(20)) output.WriteLine(c); Assert.Empty(closed);
    }
}
