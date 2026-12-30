using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.World.Tests;

/// <summary>What is on the map of a life, and what never is.</summary>
public class LifeMapTests
{
    private static readonly ContentSet C = new Meadow().Content;
    private static readonly WorldGround G = WorldGround.Of(C.Lands, WorldGenerator.Build(C.Lands, 4));
    private static readonly LifeMap Map = new(C, G, new Whereabouts(C, G));
    private static LiveCombat Start(string race = "human") { var life = LifeEngine.Create(C, C.Races[race], 0); life.CurrentRegion = "sunfields"; life.VisitedRegions.Add("sunfields"); return new(C, life, Areas.Region(C, "sunfields"), new Random(1)); }
    private static IEnumerable<int> Shown(LifeState l, WorldWay w) => Enumerable.Range(0, w.Line.Count - 1).Where(i => Map.Shows(l, w, i));

    [Fact]
    public void ANewLifeKnowsItsOwnLandAndTheNextTownsByName()
    {
        var l = Start().Life; Assert.Equal(["sunfields"], G.World.Lands.Select(x => x.Id).Where(x => Map.Knows(l, x))); Assert.Equal(["dawnwick"], Map.Marks(l).Select(m => m.Id));
        var signs = Map.Signs(l).ToList(); var next = G.Ways.Where(w => w.Road && (w.From == "dawnwick" || w.To == "dawnwick")).Select(w => w.From == "dawnwick" ? w.To : w.From).Concat(G.Places.Where(p => p.Kind == PlaceKind.CaveMouth && p.Land == "sunfields" && !G.IsDeep(p.Z)).Select(_ => "deephold")); Assert.Equal(next.Order(), signs.Where(s => !s.Past).Select(s => s.To).Order());
        Assert.All(signs, s => { Assert.InRange(s.Minutes, 1, 60); Assert.Equal(1, s.East * s.East + s.South * s.South, 6); });
    }

    [Fact]
    public void WalkingIntoALandPutsItOnTheMapAndATownTellsOfTheNext()
    {
        var f = Start(); var first = Map.Signs(f.Life).First(s => s.Land != LandSet.Wellspring && G.Ways.Count(w => w.Road && (w.From == s.To || w.To == s.To)) > 1); f.Enter(Areas.Region(C, first.Land)); Assert.True(Map.Knows(f.Life, first.Land)); Assert.DoesNotContain(Map.Marks(f.Life), m => m.Id == first.To);
        Assert.NotNull(f.Discover(new Findable(first.To, first.Land))); Assert.Contains(Map.Marks(f.Life), m => m.Id == first.To && m.Kind == MarkKind.Town); var signs = Map.Signs(f.Life).ToList(); Assert.DoesNotContain(signs, s => s.To == first.To); Assert.Contains(signs, s => s.From.Id == first.To);
        // The road shows where it crosses the ground of a town that was reached, and not yet in what lies between.
        var road = G.Ways.First(w => w.Road && (w.From == first.To || w.To == first.To)); Assert.InRange(Shown(f.Life, road).Count(), 1, road.Line.Count - 2);
    }

    [Theory, InlineData(4UL), InlineData(9UL), InlineData(17UL), InlineData(30UL), InlineData(31UL)]
    public void EveryTownNamesAnotherTown(ulong seed)
    {
        var g = WorldGround.Of(C.Lands, WorldGenerator.Build(C.Lands, seed)); var map = new LifeMap(C, g, new Whereabouts(C, g)); var l = Start().Life; Assert.Contains(map.Signs(l), s => s.Land != LandSet.Wellspring);
        foreach (var town in g.Places.Where(p => p.Kind == PlaceKind.Haven && p.Land != "sunfields" && !g.IsDeep(p.Z))) { var other = Start(); Assert.NotNull(other.Discover(new Findable(town.Id, town.Land))); var roads = g.Ways.Where(w => w.Road && (w.From == town.Id || w.To == town.Id)).ToList(); Assert.NotEmpty(roads); if (roads.Exists(w => w.From != "dawnwick" && w.To != "dawnwick")) Assert.Contains(map.Signs(other.Life), s => s.From.Id == town.Id); }
    }

    [Fact]
    public void TheTownsAtBothEndsOfAWayDownKnowOfEachOther()
    {
        var g = Enumerable.Range(1, 40).Select(n => WorldGround.Of(C.Lands, WorldGenerator.Build(C.Lands, (ulong)n))).First(g => g.Deep is not null); var map = new LifeMap(C, g, new Whereabouts(C, g)); var deep = g.Places.Single(p => p.Id == "deephold");
        var l = Start(); l.Discover(new Findable(deep.Id, deep.Land)); var signs = map.Signs(l.Life).Where(s => s.From.Id == deep.Id).ToList(); var lands = g.Places.Where(p => p.Kind == PlaceKind.CaveMouth && !g.IsDeep(p.Z)).Select(p => p.Land).ToList();
        Assert.Equal(lands.Where(x => x != "sunfields").Order(), signs.Select(s => s.Land).Order()); Assert.All(signs, s => Assert.InRange(s.Minutes, 1.5, 40));
        foreach (var land in lands.Where(x => x != "sunfields")) { var town = g.Places.First(p => p.Kind == PlaceKind.Haven && p.Land == land); var other = Start(); other.Discover(new Findable(town.Id, land)); Assert.Contains(map.Signs(other.Life), s => s.From.Id == town.Id && s.To == deep.Id); }
    }

    [Fact]
    public void AMyceliumKnowsEveryLandButNoPlaceInIt()
    {
        var l = Start("mycelium").Life; Assert.All(G.World.Lands, x => Assert.True(Map.Knows(l, x.Id))); Assert.Single(Map.Marks(l));
    }

    [Fact]
    public void LairsAndCavesAreNeverOnIt()
    {
        var f = Start(); foreach (var p in G.Places) { f.Enter(Areas.Region(C, p.Land)); f.Life.ContextsSeen[Formulas.Context("discover", p.Id, p.Land)] = 1; }
        var hidden = G.Places.Where(p => p.Kind is PlaceKind.Boss or PlaceKind.Caves or PlaceKind.CaveMouth).Select(p => p.Id).ToHashSet(); Assert.DoesNotContain(Map.Marks(f.Life), m => hidden.Contains(m.Id)); Assert.Empty(Map.Signs(f.Life));
        foreach (var w in G.Ways) if (hidden.Contains(w.To)) Assert.Empty(Shown(f.Life, w)); else if (w.Road) Assert.Equal(w.Line.Count - 1, Shown(f.Life, w).Count());
    }

    [Theory, InlineData(0, -1, "n"), InlineData(1, 0, "e"), InlineData(0, 1, "s"), InlineData(-1, 0, "w"), InlineData(-.7, -.7, "nw"), InlineData(.7, .7, "se")]
    public void NorthIsTheTopOfTheMap(double east, double south, string point) => Assert.Equal(point, LifeMap.Compass(east, south));
}
