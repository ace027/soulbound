using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The ferries of a seed, and the lair in the sea with the boat that goes there. Set SOULBOUND_ALL_WORLDS to try 400 seeds in place of 60 and those that were once wrong.</summary>
public class WorldBoatsTests
{
    private static readonly int Count = Environment.GetEnvironmentVariable("SOULBOUND_ALL_WORLDS") is null ? 60 : 400;
    /// <summary>A jetty once stood on a cliff here, or a boat ran onto a river mouth, the ground of a place, or the rocks of the lair.</summary>
    private static readonly int[] OnceWrong = [91, 118, 141, 142, 178, 214, 225, 227, 238, 256, 272, 297, 302, 315, 347, 358];
    private static double Off(double x, double z) => Math.Sqrt(x * x + z * z);
    private static readonly Lazy<List<(int Seed, WorldGround G)>> All = new(() => [.. Enumerable.Range(1, Count).Union(OnceWrong).AsParallel().AsOrdered().Select(seed => (seed, WorldGround.Of(Content.Lands, WorldGenerator.Build(Content.Lands, (ulong)seed))))]);
    private static void Everywhere(Action<string, WorldGround> look) { var wrong = new System.Collections.Concurrent.ConcurrentBag<string>(); Parallel.ForEach(All.Value, w => { try { look($"seed {w.Seed}", w.G); } catch (Exception e) { wrong.Add($"seed {w.Seed}: {e.Message.ReplaceLineEndings(" ")}"); } }); Assert.True(wrong.IsEmpty, $"{wrong.Count} of {Count}\n{string.Join("\n", wrong.Order().Take(12))}"); }

    [Fact]
    public void EveryFerryOfTheMapHasABoatAndSoHasTheLairInTheSea() => Everywhere((where, g) =>
    {
        var ferries = g.World.Roads.Where(r => r.Ferry).Select(r => (r.From, r.To)).ToList(); string Town(string land) => g.Places.First(p => p.Kind == PlaceKind.Haven && p.Land == land).Id;
        Assert.Equal(ferries.Select(f => (Town(f.From), Town(f.To))).Order(), g.Boats.Where(b => !b.Lair).Select(b => (b.From, b.To)).Order());
        var sea = g.Places.Any(p => p.Id == "the_drowned_deep"); Assert.Equal(sea ? 1 : 0, g.Boats.Count(b => b.Lair)); if (sea) Assert.Equal(("gullhaven", "the_drowned_deep"), g.Boats.Where(b => b.Lair).Select(b => (b.From, b.To)).Single());
    });

    [Fact]
    public void AJettyLeadsFromATrailToDeepWater() => Everywhere((where, g) =>
    {
        foreach (var boat in g.Boats) foreach (var at in new[] { boat.A, boat.B })
        {
            var what = $"{where}, {boat.Id}, {at.Place} "; var (bx, bz) = at.Berth; Assert.True(g.Height(bx, bz) < -1.8, $"{what}the boat lies in {-g.Height(bx, bz):0.0} m"); Assert.True(at.Height is >= 1.2 and < 12, $"{what}its planks lie {at.Height:0.0} m high, its ground {g.Height(at.X, at.Z):0.0}, its place {g.Places.First(p => p.Id == at.Place).Height:0.0}"); Assert.True(at.Length < 70, $"{what}is {at.Length:0} m long");
            for (var d = 0.0; d <= at.Length; d++) { var (x, z) = at.On(d); Assert.True(g.Height(x, z) < at.Planks(d) + .45, $"{what}the ground is {g.Height(x, z) - at.Planks(d):0.0} m above the planks after {d:0} m"); }
            Assert.True(g.Standable(at.X, at.Z), $"{what}nobody can stand there"); if (at.Place == boat.To && boat.Lair) continue;
            Assert.True(g.WayGap(at.X, at.Z) < 2, $"{what}no trail"); Assert.True(g.Places.Where(p => p.Id != at.Place).All(p => Off(p.X - at.X, p.Z - at.Z) > p.Radius + 20), $"{what}is too near to a place");
        }
    });

    [Fact]
    public void ABoatStaysOnTheWater() => Everywhere((where, g) =>
    {
        foreach (var boat in g.Boats)
        {
            Assert.Equal(boat.A.Berth, boat.Line[0]); Assert.Equal(boat.B.Berth, boat.Line[^1]); Assert.True(boat.Meters > 30, $"{where}, {boat.Id}: {boat.Meters:0} m");
            for (var i = 1; i < boat.Line.Count; i++) for (var t = 0.0; t < 1; t += .25) { var (a, b) = (boat.Line[i - 1], boat.Line[i]); double x = a.X + (b.X - a.X) * t, z = a.Z + (b.Z - a.Z) * t; Assert.True(g.Height(x, z) < -.4, $"{where}, {boat.Id}: {-g.Height(x, z):0.0} m of water after {i * 100 / boat.Line.Count}% of {boat.Meters:0} m"); }
        }
    });

    [Fact]
    public void TheLairIsARingOfRocksThatOneCanWalkAround() => Everywhere((where, g) =>
    {
        if (g.LairRocks.Count == 0) { Assert.DoesNotContain(g.Boats, b => b.Lair); return; }
        var lair = g.Places.First(p => p.Id == "the_drowned_deep"); Assert.InRange(g.Height(lair.X, lair.Z), -8, -6); Assert.Equal((9, 3), (g.LairRocks.Count, g.LairWrecks.Count)); Assert.All(g.LairRocks, r => Assert.True(g.Standable(r.X, r.Z), $"{where}: nobody can stand on a rock"));
        for (var i = 0; i < 9; i++) { var (a, b) = (g.LairRocks[i], g.LairRocks[(i + 1) % 9]); for (var t = 0.0; t <= 1; t += .02) { double x = a.X + (b.X - a.X) * t, z = a.Z + (b.Z - a.Z) * t; Assert.True(g.Height(x, z) > -.9, $"{where}: {-g.Height(x, z):0.0} m deep between rocks {i} and {i + 1}"); } }
        Assert.True(Off(g.Boats.Single(b => b.Lair).B.X - lair.X, g.Boats.Single(b => b.Lair).B.Z - lair.Z) is > 30 and < 40, where);
    });
}
