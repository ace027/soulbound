using System.Numerics;

namespace Soulbound.World.Tests;

/// <summary>Trunks, rocks and bridges in the world of a seed, for whoever has no physics engine.</summary>
public class WideSolidsTests
{
    private static readonly SeedLand Seed = new(new Meadow().Content, 7);
    private static readonly Terrain Land = new(new Patch(Seed), Seed, new([], [], [], []));

    /// <summary>Every bridge of the world is walked from one end to the other, on its middle and near both of its edges.</summary>
    [Fact]
    public void AFootWalksOverEveryBridgeDry()
    {
        var walked = 0;
        foreach (var f in Seed.Earth.Fords)
        {
            var at = Seed.Here(f.X, f.Z); if (Vector2.Distance(at, Patch.Middle) < Seed.Earth.Patch.Radius) continue; var bridge = Bridge.Over(f, Seed, Seed.Height); walked++;
            foreach (var aside in new[] { 0, 0.3f - bridge.Half, bridge.Half - 0.3f })
            {
                Vector3 On(float along) => Vector3.Transform(new Vector3(aside, 0, along), bridge.Stands); var (from, to) = (bridge.Line[0].Z - 1, bridge.Line[^1].Z + 1); var start = On(from); var foot = start with { Y = Land.Height(start.X, start.Z) }; 
                for (var z = from; z <= to; z += 0.2f)
                {
                    var next = On(z); next.Y = foot.Y; next.Y = Land.Under(next); Assert.True(next.Y - foot.Y <= Terrain.StepUp, $"ford at {at}, aside {aside}, along {z}: a step of {next.Y - foot.Y}");
                    if (z > bridge.Line[1].Z && z < bridge.Line[2].Z) { Assert.True(next.Y > Land.Water(next.X, next.Z), $"ford at {at} is wet at {z}"); Land.Floor(next with { Y = next.Y + 0.5f }, out var up); Assert.True(up.Y > Terrain.Steepest); }
                    foot = next;
                }
            }
        }
        Assert.True(walked > 5, $"only {walked} bridges");
    }

    [Fact]
    public void ATrunkAndARockStopAWalkFarFromTown()
    {
        int trunks = 0, rocks = 0;
        for (var x = 4; x < 12; x++)
            for (var z = -4; z < 4; z++)
            {
                var here = Land.Beyond!.In((x, z)).Solid;
                foreach (var t in here.Trunks) { var a = t.Foot + new Vector3(-t.Radius - 0.3f, 2, 0); Assert.True(Land.Beyond.Hit(a, a + new Vector3(2 * t.Radius + 0.6f, 0, 0), out _, out _)); trunks++; }
                foreach (var r in here.Rocks) { var top = r.At + new Vector3(0, r.Radius + 0.2f, 0); Assert.True(Land.Floor(top, out _) >= r.At.Y + r.Radius - 0.01f); rocks++; }
            }
        Assert.True(trunks > 20 && rocks > 20, $"{trunks} trunks, {rocks} rocks"); Assert.True(Land.Beyond!.Known < 400);
    }

    /// <summary>Many players ask at once, and nobody may see a square that is only half worked out.</summary>
    [Fact]
    public void ManyMayAskAtOnce()
    {
        var alone = new WideSolids(Seed, Seed.Height, []); var many = new WideSolids(Seed, Seed.Height, []); var luck = new Random(5); var ways = Enumerable.Range(0, 400).Select(_ => { var p = new Vector2(luck.Next(600, 1600), luck.Next(-600, 600)); var y = Seed.Height(p.X, p.Y) + 1; return (From: new Vector3(p.X, y, p.Y), To: new Vector3(p.X + 40, y, p.Y + 25)); }).ToArray();
        var said = new (bool, float)[ways.Length]; Parallel.For(0, ways.Length, i => said[i] = (many.Hit(ways[i].From, ways[i].To, out var share, out _), share)); for (var i = 0; i < ways.Length; i++) Assert.Equal((alone.Hit(ways[i].From, ways[i].To, out var share, out _), share), said[i]);
        Assert.Contains(said, s => s.Item1); Assert.Contains(said, s => !s.Item1);
    }
}
