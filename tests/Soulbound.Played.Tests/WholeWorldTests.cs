using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played.Tests;

/// <summary>Dawnwick in the middle of a whole world, as a server keeps it.</summary>
public class WholeWorldTests
{
    private static readonly SeedLand Seed = new(Given.Content, 7);
    private static readonly Map World = Given.Whole.In(Seed);

    [Fact]
    public void TheTownStandsWhereItStoodAndTheWoodsAreTheWorldsOwn()
    {
        Assert.Equal(Given.Whole.Land.On(Given.Whole.Town), World.Land.On(World.Town)); Assert.NotEqual(Given.Whole.Land.On(new(300, 400)), World.Land.On(new(300, 400)));
        // As the game wrote them down in this world with "--world=7 --map=FILE". Whoever changes the woods on purpose writes the new places here.
        Vector3 Grows(string key) => World.Growing.First(g => g.Key == key).At;
        foreach (var (key, at) in new[] { ("sunwort", new Vector3(34, 14.008f, 44)), ("bitterroot", new(79.904f, 9.071f, -107.299f)), ("stonecress", new(167.116f, -2.632f, 203.591f)), ("wheelflower", new(-100, 5.113f, 430)), ("iron.1", new(-75.839f, 13.978f, -55.009f)), ("oak.2", new(154.53f, 7.578f, -9.09f)) })
            Assert.InRange(Vector3.Distance(Grows(key), at), 0, 0.002f);
        Assert.Equal(Given.Whole.Growing.First(g => g.Key == "veilcap"), World.Growing.First(g => g.Key == "veilcap")); Assert.Equal(Given.Whole.Growing.Length, World.Growing.Length);
    }

    [Fact]
    public void ACreatureKeepsOutOfTreesTownsAndDeepWaterEverywhere()
    {
        var luck = new Random(3); var stepped = 0;
        for (var i = 0; i < 2000; i++)
        {
            var at = new Vector2(luck.Next(-2500, 2500), luck.Next(-2500, 2500)); if (World.Within(at) != at) continue; var clear = World.Clear(at, 1); if (clear != at) stepped++;
            if (Vector2.Distance(at, World.Middle) > World.PlayRadius + 20) Assert.False(World.Safe(clear) && !World.Safe(at) && Vector2.Distance(clear, at) < 0.01f);
        }
        Assert.InRange(stepped, 20, 1000);
        var haven = Seed.Earth.Places.First(p => p.Kind == PlaceKind.Haven && p.Land != Seed.Earth.Patch.Land); var there = Seed.Here(haven.X, haven.Z); Assert.True(World.Safe(there)); Assert.False(Given.Whole.Safe(there)); Assert.False(World.Safe(World.Clear(there + new Vector2(3, 0), 1) + new Vector2(2, 0)) && World.Safe(World.Clear(there + new Vector2(3, 0), 1)));
        // A body of a test player goes around a trunk.
        var wood = Enumerable.Range(5, 20).SelectMany(x => World.Land.Beyond!.In((x, 2)).Solid.Trunks).First(); var foot = new Vector2(wood.Foot.X, wood.Foot.Z); Assert.False(World.Free(foot, 0.3f)); Assert.InRange(Vector2.Distance(World.Around(foot + new Vector2(0.1f, 0), 0.32f), foot), wood.Radius + 0.3f, wood.Radius + 3);
    }

    /// <summary>Along the roads and trails of the world, over its bridges, with all the ground there is under honest feet.</summary>
    [Fact]
    public void NobodyWhoWalksTheRoadsIsPutBack()
    {
        var walked = 0f; var bad = new List<string>(); var land = World.Land;
        foreach (var way in Seed.Earth.Ways.Take(24))
        {
            var line = way.Line.Select(p => Seed.Here(p.X, p.Z)).ToArray(); var region = new PlayedRegion(Given.Content, World.Above with { Creatures = [], QuestFoes = [], Camps = [], Posts = [] }, 1); var who = region.Join("Walker", region.NewLife("human"), line[0]); region.Step(); who.Stands(region.Now);
            var end = Math.Min(line.Length, 60);
            for (var i = 1; i < end && region.RefusedSteps == 0; i++)
                for (var n = 0; n < 400 && Vector2.Distance(who.At, line[i]) > 0.05f && region.RefusedSteps == 0; n++)
                {
                    region.Step(); var step = Flat.Unit(line[i] - who.At) * MathF.Min(0.25f, Vector2.Distance(who.At, line[i])); var at = World.Around(who.At + step, 0.32f); if (Vector2.Distance(at, who.At) < 0.02f) break;
                    if (!land.Passes(who.Feet, new(at.X, land.Under(new(at.X, who.Height, at.Y)), at.Y), 1) || land.Water(at.X, at.Y) > land.Under(new(at.X, who.Height, at.Y)) + 0.5f) { n = 400; i = end; break; }   // into a house of the patch, or into a river without a bridge
                    walked += Vector2.Distance(at, who.At); who.Hear(region.Now, new Spot(region.Now, at, 0, land.Under(new(at.X, who.Height, at.Y))), who.Moved, []);
                }
            if (region.RefusedSteps > 0) bad.Add($"{way.From} to {way.To} at {who.At}: {string.Join(", ", region.RefusedWhy.Keys)}");
        }
        Assert.Equal("", string.Join("; ", bad)); Assert.True(walked > 8000, $"only {walked:0} m");
    }

    [Fact]
    public void AGameThatJoinsHearsWhichWorldItIs()
    {
        foreach (var (map, seed) in new[] { (World, 7ul), (Given.Whole, 0ul) })
        {
            var link = new Link(Given.Content, Given.Whole, 1, "Ada", "human"); link.Receive(Packets.Welcome(5, 0, 12, map.Wide?.Seed ?? 0), 0); Assert.Equal(seed, link.World); Assert.Equal(seed == 0 ? PlayedRegion.FirstSeed : seed, new PlayedRegion(Given.Content, map, 3).WorldSeed);
        }
    }

    [Fact]
    public void AskingForSomethingKilometersAwayTakesNoTime()
    {
        // A changed game can name any creature and any place. The server may not work out half a world for it.
        var region = new PlayedRegion(Given.Content, World, 1); var ada = region.Join("Ada", region.NewLife("human"), default); var known = World.Land.Beyond!.Known; var far = new Vector3(0, 300, 9000); var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.False(World.Land.Clear(ada.Feet + Vector3.UnitY, far)); Assert.False(World.Land.Passes(ada.Feet, far, 1)); Assert.False(World.Land.Sees(ada.Feet, 1, far, 1)); Assert.False(World.Land.Clear(ada.Feet, new(float.NaN, 0, 0)));
        Assert.Equal(known, World.Land.Beyond.Known); Assert.True(watch.Elapsed.TotalSeconds < 1, $"{watch.Elapsed.TotalSeconds:0.0} s");
    }
}
