using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.World.Tests;

/// <summary>Which land counts where, what is found there, and where people stand to gather.</summary>
public class WhereaboutsTests
{
    private static readonly ContentSet C = new Meadow().Content;
    private static readonly WorldGround G = WorldGround.Of(C.Lands, WorldGenerator.Build(C.Lands, 4));
    private static readonly Whereabouts Where = new(C, G);
    private static IEnumerable<string> From(WorldPlace p, double off = 0) => Where.FoundFrom(p.X + off, p.Z).Select(f => f.Id);
    private static LiveCombat Start(string race = "human") { var life = LifeEngine.Create(C, C.Races[race], 0); life.CurrentRegion = "sunfields"; life.VisitedRegions.Add("sunfields"); return new(C, life, Areas.Region(C, "sunfields"), new Random(1)); }

    [Theory, InlineData(4UL), InlineData(9UL), InlineData(17UL), InlineData(30UL)]
    public void EveryAreaTownDungeonAndOutpostCanBeFound(ulong seed)
    {
        var g = WorldGround.Of(C.Lands, WorldGenerator.Build(C.Lands, seed)); var where = new Whereabouts(C, g); var patch = C.Lands.Rules.Ground.Patch;
        foreach (var p in g.Places.Where(p => p.Kind is not (PlaceKind.CaveMouth or PlaceKind.Caves or PlaceKind.Jetty or PlaceKind.Knot)))
        {
            var (x, z) = p.Id == "dawnwick" ? (g.Patch.X + patch.Town[0], g.Patch.Z + patch.Town[1]) : (p.X, p.Z); Assert.Contains(new Findable(p.Id, p.Land), where.FoundFrom(x, z));
            var r = where.At(x, z); Assert.Equal((p.Land, p.Kind == PlaceKind.Haven), (r.Id, r.HasTown)); Assert.Equal(p.Kind == PlaceKind.Haven, where.InTown(x, z)); if (p.Kind != PlaceKind.Outpost) Assert.Equal(p.Tier, r.DangerTier); Assert.Same(r, where.At(x, z));
        }
    }

    [Fact]
    public void ATownIsFoundFromSixtyMetersOffItsEdge()
    {
        var town = G.Places.First(p => p.Kind == PlaceKind.Haven && p.Land != "sunfields"); Assert.Contains(town.Id, From(town, town.Radius + 59)); Assert.DoesNotContain(town.Id, From(town, town.Radius + 61));
    }

    [Fact]
    public void CavesAndTheBossesLairsAreNotGivenAway()
    {
        foreach (var p in G.Places) Assert.DoesNotContain(From(p), id => id.StartsWith("cave"));
    }

    [Fact]
    public void ALandCountsOnceAndItsPlacesForIt()
    {
        var f = Start(); var works = G.Places.First(p => p.Kind == PlaceKind.Works && p.Land == "verdant_deep"); f.Enter(Where.At(works.X, works.Z)); f.Enter(Areas.Region(C, "sunfields")); f.Enter(Where.At(works.X, works.Z));
        Assert.Equal(("verdant_deep", 1.0), (f.Life.CurrentRegion, f.Life.Counters[Counters.RegionsVisited])); Assert.Equal(works.Tier, f.Region.DangerTier); Assert.Equal(G.World["verdant_deep"].Aether["life"], f.Region.Aether["life"]);
        // From just over the border it still counts for its own land.
        var place = new Findable("the_old_ruin", "sunfields"); Assert.NotNull(f.Discover(place)); Assert.True(f.Life.HasFound(place)); Assert.False(f.Found("the_old_ruin")); Assert.Null(f.Discover(place)); Assert.Equal(1, f.Life.SitesFound["sunfields"]);
    }

    [Fact]
    public void ALifeCanBeSavedInAnyLand()
    {
        foreach (var id in C.Lands.Lands.Select(l => l.Id).Append(LandSet.Wellspring))
        {
            var f = Start(); f.Enter(Areas.Region(C, id)); var back = SavedGame.Read(C, new SavedGame { Soul = new SoulRecord(), Life = f.Life }.Write(C)).Life!; Assert.Equal(id, back.CurrentRegion); Assert.Contains(id, back.VisitedRegions); Assert.NotEmpty(Areas.NameOf(C, id));
        }
        var lost = Start(); lost.Life.CurrentRegion = "nowhere"; Assert.Throws<UnknownContentException>(() => SavedGame.Read(C, new SavedGame { Soul = new SoulRecord(), Life = lost.Life }.Write(C)));
    }

    [Fact]
    public void TimeInTheColdLandCountsWithTheAetherOfItsWorld()
    {
        var race = C.Races.Values.First(r => r.CountsTimeInPlaces); var f = Start(race.Id); f.Enter(Where.At(G.Places.First(p => p.Land == "frostreach").X, G.Places.First(p => p.Land == "frostreach").Z)); Assert.Equal("frostreach", f.Region.Id);
        LifeEngine.Advance(f.Life, 5, true); Assert.Equal(5, f.Life.Counters.GetValueOrDefault(Counters.MinutesInTundra));
    }

    [Fact]
    public void WildCreaturesKeepOutOfTheTownsAndNotOfTheFieldBeforeDawnwick()
    {
        var foot = new Footing(G, (_, _) => null); foreach (var p in G.Places.Where(p => p.Kind is PlaceKind.Haven or PlaceKind.Wellspring && p.Id != "dawnwick")) Assert.True(foot.Safe(p.X, p.Z));
        var (x, z, radius) = G.Home; Assert.True(foot.Safe(x, z)); Assert.True(foot.Safe(x, z - radius)); Assert.False(foot.Safe(x, z - radius - 5)); Assert.False(foot.Safe(G.Patch.X, G.Patch.Z));
        Assert.Equal((G.Patch.X, G.Patch.Z), foot.Clear(G.Patch.X, G.Patch.Z, 1)); Assert.True(foot.Clear(x, z + radius, 1).Z >= z + radius + 4 - .001);
    }

    [Fact]
    public void WhatGrowsStandsWhereSomebodyCanWork()
    {
        var foot = new Footing(G, (_, _) => null); var finds = new WorldLife(C, G).Finds; var steep = 0;
        foreach (var f in finds)
        {
            var fish = C.Materials[f.Material].Gather == "fish"; var (x, z) = foot.Level(f.X, f.Z, fish); Assert.True(Math.Abs(x - f.X) <= 24 && Math.Abs(z - f.Z) <= 24); Assert.Equal((x, z), foot.Level(f.X, f.Z, fish));
            Assert.Equal(fish, G.Water(x, z) is not null); if (fish) Assert.InRange(G.Water(x, z)!.Value - G.Height(x, z), 0, 1.6); if (Math.Abs(G.Height(x + 1.5, z) - G.Height(x - 1.5, z)) > 1.05) steep++;
        }
        Assert.InRange(steep, 0, finds.Count / 12);   // in the mountains some stay on a slope, where people can still stand
    }
}
