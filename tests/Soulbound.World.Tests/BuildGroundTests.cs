using System.Collections.Concurrent;
using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.World.Tests;

/// <summary>Where in a world a home can stand.</summary>
public class BuildGroundTests
{
    private static readonly ContentSet C = new Meadow().Content;
    /// <summary>The Knight and the Slayer of the hand-made ground.</summary>
    private static readonly Vector2[] Others = [new(150, 244), new(-95, 420)];
    private static (BuildGround Ground, SeedLand Land, WorldLife Life, Terrain Terrain) World(ulong seed)
    {
        var land = new SeedLand(C, seed); var life = new WorldLife(C, land.Earth); var terrain = new Terrain(new Patch(land, painted: false), land, new([], [], [], [])); return (new BuildGround(C, terrain, life, Others), land, life, terrain);
    }
    private static readonly Lazy<(BuildGround Ground, SeedLand Land, WorldLife Life, Terrain Terrain)> One = new(() => World(4));

    private static IEnumerable<Vector2> Grid(float around, float step) { for (var x = -around; x <= around; x += step) for (var y = -around; y <= around; y += step) yield return Patch.Town + new Vector2(x, y); }

    [Fact]
    public void EveryReasonIsFoundSomewhereAndMeansWhatItSays()
    {
        var (ground, land, life, terrain) = One.Value; Assert.Equal(NoGround.Town, ground.Claim(Patch.Town)); Assert.Equal(NoGround.Core, ground.Claim(Patch.Ruins + new Vector2(60, 0))); Assert.Equal(NoGround.Node, ground.Claim(new(200, 0))); var all = Grid(1500, 41).Select(at => (At: at, No: ground.Claim(at))).ToList();
        Assert.Equal([NoGround.None, NoGround.Town, NoGround.Place, NoGround.Core, NoGround.Node, NoGround.Water, NoGround.Way, NoGround.Steep, NoGround.Creatures], all.Select(a => a.No).Distinct().Order());
        foreach (var (at, _) in all.Where(a => a.No == NoGround.None))
        {
            Assert.All(Others.Concat(life.Groups.Select(g => land.Here(g.X, g.Z))), g => Assert.True(Vector2.Distance(g, at) >= 60)); Assert.True(at.Length() >= 300); Assert.True(Vector2.Distance(at, Patch.Ruins) >= 300);
            for (var i = 0; i < 24; i++) { var p = at + new Vector2(MathF.Cos(i * MathF.Tau / 24), MathF.Sin(i * MathF.Tau / 24)) * (i % 3 + 1) * 6; Assert.True(terrain.Water(p.X, p.Y) <= terrain.Height(p.X, p.Y), $"water at {p}"); Assert.True(Math.Abs(terrain.Height(p.X, p.Y) - terrain.Height(at.X, at.Y)) < 5); }
        }
        if (land.Earth.Deep is not null) Assert.Equal(NoGround.Deep, ground.Claim(land.Here(land.Earth.Width / 2, land.Earth.DeepFrom + land.Earth.Depth / 2)));
    }

    [Fact]
    public void TheSameSeedGivesTheSameSpots() { var again = World(4).Ground; Assert.All(Grid(900, 67), at => { Assert.Equal(One.Value.Ground.Claim(at), again.Claim(at)); Assert.Equal(One.Value.Ground.Camp(at), again.Camp(at)); }); }

    /// <summary>SOULBOUND_ALL_WORLDS=1 looks at 100 of them.</summary>
    [Fact]
    public void EveryWorldHasRoomForAHomeNotFarFromDawnwick()
    {
        var far = new ConcurrentBag<(ulong Seed, float Meters, int Spots)>(); Parallel.For(1, Environment.GetEnvironmentVariable("SOULBOUND_ALL_WORLDS") == "1" ? 101 : 5, new ParallelOptions { MaxDegreeOfParallelism = 3 }, n =>
        {
            var ground = World((ulong)n).Ground; var good = Grid(1000, 40).Where(at => ground.Claim(at) == NoGround.None).Select(at => Vector2.Distance(at, Patch.Town)).ToList(); far.Add(((ulong)n, good.Count == 0 ? 9999 : good.Min(), good.Count));
        });
        Assert.All(far, f => Assert.True(f is { Meters: < 700, Spots: >= 20 }, $"world {f.Seed}: {f.Spots} spots, the nearest {f.Meters:0} m from Dawnwick")); Console.WriteLine(string.Join("; ", far.OrderBy(f => f.Seed).Select(f => $"{f.Seed}: {f.Spots} spots, {f.Meters:0} m")));
    }

    [Fact]
    public void ACampStandsWhereAHomeCannot()
    {
        var ground = One.Value.Ground; Assert.Equal(NoGround.Town, ground.Camp(Patch.Town)); Assert.Equal(NoGround.None, ground.Camp(new(14, 30))); var all = Grid(900, 53).ToList(); Assert.True(all.Count(at => ground.Camp(at) == NoGround.None) > all.Count(at => ground.Claim(at) == NoGround.None) * 1.5); Assert.Contains(all, at => ground.Camp(at) == NoGround.Water);
    }

    /// <summary>The patch by itself has no wide land around it.</summary>
    [Fact]
    public void ItKnowsThePatchAlone() { var ground = new BuildGround(C, new Terrain(new Patch(null, painted: false), null, new([], [], [], [])), null, []); Assert.Equal(NoGround.Node, ground.Claim(new(100, 60))); Assert.Contains(Grid(380, 20), at => ground.Claim(at) == NoGround.None); }
}
