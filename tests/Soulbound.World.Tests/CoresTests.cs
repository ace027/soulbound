using Soulbound.Rules;

namespace Soulbound.World.Tests;

/// <summary>Dungeon cores grow every week, and a broken one gives its aspect to the land.</summary>
public class CoresTests
{
    private static readonly ContentSet C = new Meadow().Content;
    private static readonly WorldGround G = WorldGround.Of(C.Lands, WorldGenerator.Build(C.Lands, 4));
    private static readonly Whereabouts Where = new(C, G);
    private const double Day = 40 * 60;
    private static Cores New() => new(C, G, 40);
    private static List<WorldPlace> Of(string land) => [.. G.Places.Where(p => p.Land == land && p.Kind is PlaceKind.Dungeon or PlaceKind.Knot && p.Land == land)];

    [Theory, InlineData(0, 3), InlineData(6.99, 3), InlineData(7, 4), InlineData(13.99, 4), InlineData(14, 5), InlineData(21, 6), InlineData(28, 6), InlineData(400, 6)]
    public void AnotherOneGrowsEverySevenDaysAndNeverASeventh(double days, int there)
    {
        var cores = New(); Assert.Equal(there, cores.Grown(days * Day)); foreach (var land in G.World.Lands) Assert.Equal(there, Of(land.Id).Count(p => cores.Stands(p, days * Day)));
        Assert.All(G.Places.Where(p => p.Kind != PlaceKind.Knot), p => Assert.True(cores.Stands(p, 0)));
    }

    [Fact]
    public void WhatHasNotGrownCannotBeFound()
    {
        var cores = New(); foreach (var land in G.World.Lands)
        {
            var next = Of(land.Id)[3]; var it = new Findable(next.Id, land.Id); Assert.DoesNotContain(it, Where.FoundFrom(next.X, next.Z)); Assert.DoesNotContain(it, Where.FoundFrom(next.X, next.Z, cores, 7 * Day - 1)); Assert.Contains(it, Where.FoundFrom(next.X, next.Z, cores, 7 * Day));
            var life = LifeEngine.Create(C, C.Races["human"], 0); var map = new LifeMap(C, G, Where); Assert.DoesNotContain(map.Marks(life), m => m.Id == next.Id); life.ContextsSeen[Formulas.Context("discover", it.Id, it.Land)] = 1; Assert.Contains(map.Marks(life), m => m.Id == next.Id && m.Kind == MarkKind.Dungeon);
        }
    }

    [Fact]
    public void EachBrokenCoreGivesTheWholeLandFivePercentMoreUpToTheMostThereCanBe()
    {
        var cores = New(); var land = G.World.Lands[0].Id; var town = G.Places.First(p => p.Kind == PlaceKind.Haven && p.Land == land); var far = G.Places.First(p => p.Kind == PlaceKind.Wilds && p.Land == land); var here = Where.At(town.X, town.Z); Assert.Same(here, cores.Lifted(here));
        var dens = Of(land); var aspect = DungeonPlan.Of(C, G, dens[0]).Aspect!; var was = here.Aether[aspect]; Assert.True(was > 1); Assert.True(cores.Broke(dens[0], aspect, here)); var now = cores.Lifted(here);
        Assert.Equal(Math.Min(1.8, was * 1.05), now.Aether[aspect], 9); Assert.Same(now, cores.Lifted(here)); Assert.Equal((here.Id, here.HasTown, here.DangerTier), (now.Id, now.HasTown, now.DangerTier)); Assert.Equal(was, here.Aether[aspect]);
        Assert.All(here.Aether.Where(a => a.Key != aspect), a => Assert.Equal(a.Value, now.Aether[a.Key])); var wild = Where.At(far.X, far.Z); Assert.Equal(now.Aether[aspect], cores.Lifted(wild).Aether[aspect]);
        var other = G.Places.First(p => p.Kind == PlaceKind.Wilds && p.Land != land); var elsewhere = Where.At(other.X, other.Z); Assert.Equal(elsewhere.Aether, cores.Lifted(elsewhere).Aether);
        // The same one never counts twice, and more of them add up until there can't be more.
        cores.Broke(dens[0], aspect, here); Assert.Equal(now.Aether[aspect], cores.Lifted(here).Aether[aspect]); foreach (var d in dens.Skip(1)) cores.Broke(d, aspect, here); Assert.Equal(1.8, cores.Lifted(here).Aether[aspect], 9); Assert.False(cores.Broke(town, aspect, here)); cores.Whole(); Assert.Same(here, cores.Lifted(here));
    }
}
