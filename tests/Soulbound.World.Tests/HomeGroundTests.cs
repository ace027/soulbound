using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.World.Tests;

/// <summary>The small groups on the hand-made ground around Dawnwick: a new life finds somebody it can beat, and nobody by surprise on the road.</summary>
public class HomeGroundTests
{
    private static readonly ContentSet C = new Meadow().Content;
    private static readonly FillRules Fill = C.Areas.Rules.Fill;
    private static readonly SeedLand Land = new(C, 4);
    private static readonly WorldLife Life = new(C, Land.Earth);
    private static List<(WorldGroup Group, Vector2 At)> Around(WorldLife life, SeedLand land) => [.. life.Groups.Where(g => g.Number is >= WorldLife.HomeNumbers and < WorldLife.DeepNumbers).Select(g => (g, land.Here(g.X, g.Z)))];

    [Fact]
    public void TheyAreTheSameInEveryWorldAndTheSeedPutsNobodyThere()
    {
        var here = Around(Life, Land); Assert.Equal(Fill.AroundHome.Count, here.Count); var other = new SeedLand(C, 9); var there = Around(new WorldLife(C, other.Earth), other);
        Assert.Equal(here.Select(h => (h.Group.Creature, h.Group.Level, h.Group.Count, h.At)), there.Select(h => (h.Group.Creature, h.Group.Level, h.Group.Count, h.At)));
        var patch = Land.Earth.Patch; Assert.All(Life.Groups.Where(g => g.Number < WorldLife.HomeNumbers), g => Assert.True(Math.Sqrt(Math.Pow(g.X - patch.X, 2) + Math.Pow(g.Z - patch.Z, 2)) >= patch.Radius + 20)); Assert.DoesNotContain(Life.Snares, s => s.Group is >= WorldLife.HomeNumbers and < WorldLife.DeepNumbers);
    }

    [Fact]
    public void ANewLifeCanBeatThemAndTheyGetStrongerFartherOut()
    {
        var kinds = C.Areas["sunfields"]!.Creatures; var here = Around(Life, Land); Assert.All(here, h => { Assert.Contains(h.Group.Creature, kinds); Assert.True(C.Creatures[h.Group.Creature].Tier is "lesser" or "common"); Assert.InRange(h.Group.Count, 1, C.Creatures[h.Group.Creature].Tier == "common" ? 1 : Fill.Pack[1]); });
        Assert.All(here, h => Assert.InRange(h.Group.Level, 1, h.At.Length() < 200 ? 1 : h.At.Length() < 260 ? 2 : h.At.Length() < 360 ? 3 : 4)); Assert.True(here.Count(h => h.Group.Level <= 2) >= 5);
    }

    /// <summary>Whoever else stands on this ground: the boars, raiders, bandits, the Knight and the Slayer of Main.cs, and the raiders' snares.</summary>
    private static readonly Vector2[] Made = [new(0, 20), new(-24, -30), new(22, -34), new(-150, 83), new(130, 152), new(150, 244), new(-95, 420), new(-143, 78)];

    [Fact]
    public void TheyStandOffTheRoadsTheRiverAndTheTown()
    {
        var here = Around(Life, Land); var river = new Patch().River; foreach (var (g, at) in here)
        {
            Assert.True(Patch.Roads.Min(r => r.Zip(r.Skip(1)).Min(s => Gap(at, s.First, s.Second))) >= Fill.FromWay, $"{g.Creature} at {at} is on a road"); Assert.True(river.Min(r => Vector2.Distance(r, at)) > 20, $"{at} is at the river");
            Assert.True(Vector2.Distance(at, Patch.Town) > Patch.TownRadius + 50); Assert.True(at.Length() > 130, "in sight of the first shrine"); Assert.True(Vector2.Distance(at, Patch.Middle) < Patch.PlayRadius - 40); Assert.All(Made, o => Assert.True(Vector2.Distance(o, at) > 90, $"{g.Creature} at {at} is beside {o}")); Assert.All(here.Where(o => o.Group != g), o => Assert.True(Vector2.Distance(o.At, at) > 100));
        }
    }

    /// <summary>The rim of this ground turns into the land of the seed, so it isn't the same in every world. SOULBOUND_ALL_WORLDS=1 looks at 400 of them.</summary>
    [Fact]
    public void InEveryWorldTheyStandOnDryLevelGround()
    {
        var bad = new System.Collections.Concurrent.ConcurrentBag<string>(); var worlds = Environment.GetEnvironmentVariable("SOULBOUND_ALL_WORLDS") == "1" ? 400 : 4;
        Parallel.For(1, worlds + 1, new ParallelOptions { MaxDegreeOfParallelism = 4 }, n =>
        {
            var seed = new SeedLand(C, (ulong)n); var land = new Terrain(new Patch(seed), seed, new([], [], [], []));
            foreach (var h in Fill.AroundHome) for (var i = 0; i < 9; i++)
                {
                    var at = Patch.Middle + new Vector2((float)h.X, (float)h.Z) + (i == 0 ? default : new Vector2(MathF.Cos(i * MathF.PI / 4), MathF.Sin(i * MathF.PI / 4)) * 5); var up = land.Normal(at.X, at.Y).Y;
                    if (up < .8f || land.Water(at.X, at.Y) > land.Height(at.X, at.Y) - .3f) bad.Add($"world {n}: {h.Creature} at {at}, slope {up:0.00}, {land.Height(at.X, at.Y) - land.Water(at.X, at.Y):0.0} m above water");
                }
        });
        Assert.True(bad.IsEmpty, $"{bad.Count}\n" + string.Join("\n", bad.Order().Take(20)));
    }

    private static float Gap(Vector2 p, Vector2 a, Vector2 b) { var t = Math.Clamp(Vector2.Dot(p - a, b - a) / (b - a).LengthSquared(), 0, 1); return Vector2.Distance(p, a + (b - a) * t); }
}
