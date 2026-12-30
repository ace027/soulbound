using System.Text;
using Soulbound.Rules;
using Xunit.Abstractions;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The land beneath the map. Set SOULBOUND_ALL_WORLDS to try 400 seeds in place of 12 and three that once had a short river or a low roof.</summary>
public class UnderdeepTests(ITestOutputHelper print)
{
    private sealed record Made(ulong Seed, WorldGround Ground, WorldLife Life);
    private static readonly int Count = Environment.GetEnvironmentVariable("SOULBOUND_ALL_WORLDS") is null ? 12 : 400;
    private static readonly Lazy<List<Made>> All = new(() => [.. Enumerable.Range(1, Count).Union([18, 214, 305]).AsParallel().AsOrdered().Select(s => { var g = WorldGround.Of(Content.Lands, WorldGenerator.Build(Content.Lands, (ulong)s)); return new Made((ulong)s, g, new(Content, g)); }).Where(m => m.Ground.Deep is not null)]);
    private static double Off(double x, double z) => Math.Sqrt(x * x + z * z);
    /// <summary>Its areas and the ends of the ways down. The spots where dungeons grow have their own tests.</summary>
    private static List<WorldPlace> PlacesOf(WorldGround g) => [.. g.Places.Where(p => g.IsDeep(p.Z) && !Content.Lands["underdeep"].Dens.Contains(p.Id))];

    [Fact]
    public void ItIsThereWhereTheSeedSaysSoAndNowhereElse()
    {
        Assert.NotEmpty(All.Value);
        foreach (var (seed, g, _) in All.Value)
        {
            var places = PlacesOf(g); Assert.Equal(["abyssal_hollow", "cave_foot.1", "cave_foot.2", "cave_foot.3", "crystal_warren", "deephold", "gloamcaverns", "the_titans_vault"], places.Select(p => p.Id).Order()); Assert.All(places, p => Assert.Equal("underdeep", p.Land));
            foreach (var foot in places.Where(p => p.Kind == PlaceKind.CaveMouth)) Assert.Contains(g.Places, p => p.Id == foot.Id.Replace(WorldGround.Foot, WorldGround.Mouth) && !g.IsDeep(p.Z) && p.Kind == PlaceKind.CaveMouth);
            foreach (var p in places) { Assert.Equal("underdeep", g.LandAt(p.X, p.Z)); Assert.True(g.World.UnderdeepBelow(g.SpotAt(p.X, g.Flat(p.Z))), $"{seed}: {p.Id} isn't in the caverns"); }
            foreach (var a in places) foreach (var b in places) if (a != b) Assert.True(Off(a.X - b.X, a.Z - b.Z) > a.Radius + b.Radius + 60, $"{seed}: {a.Id} and {b.Id} are {Off(a.X - b.X, a.Z - b.Z):0} m apart");
        }
        var without = Enumerable.Range(1, 40).Select(s => WorldGenerator.Build(Content.Lands, (ulong)s)).First(w => !w.Facts.Has("underdeep")); Assert.Null(WorldGround.Of(Content.Lands, without).Deep);
    }

    [Fact]
    public void EveryPlaceCanBeWalkedToFromTheTown()
    {
        foreach (var (seed, g, _) in All.Value) foreach (var p in PlacesOf(g).Where(p => p.Kind != PlaceKind.Haven))
            {
                var way = Assert.Single(g.Ways, w => w.To == p.Id); Assert.Equal("deephold", way.From); (double X, double Z, double H)? last = null;
                for (var i = 1; i < way.Line.Count; i++) for (var k = 0; k < 8; k++)
                    {
                        double x = way.Line[i - 1].X + (way.Line[i].X - way.Line[i - 1].X) * k / 8, z = way.Line[i - 1].Z + (way.Line[i].Z - way.Line[i - 1].Z) * k / 8, h = g.Height(x, z); if (g.RiverGap(x, z) < 8) { last = null; continue; }
                        Assert.True(g.Roof(x, z) - h > 9, $"{seed}: the roof is {g.Roof(x, z) - h:0.0} m over the way to {p.Id}"); if (last is { } l && Off(x - l.X, z - l.Z) is var far && far > .5) Assert.True(Math.Abs(h - l.H) < .62 * far + .1, $"{seed}: the way to {p.Id} rises {h - l.H:0.0} m in {far:0.0}"); last = (x, z, h);
                    }
            }
    }

    /// <summary>Around the caverns the rock goes up through the roof, so nobody walks out of the map.</summary>
    [Fact]
    public void TheRockClosesItIn()
    {
        foreach (var (seed, g, _) in All.Value)
        {
            var w = g.World; int open = 0, held = 0; for (var y = 0; y < w.Height; y++) for (var x = 0; x < w.Width; x++)
                {
                    var (mx, mz) = g.Middle(new MapSpot(x, y)); mz += g.DeepFrom; var room = g.Roof(mx, mz)!.Value - g.Height(mx, mz); var near = false; for (var i = -2; i <= 2; i++) for (var j = -2; j <= 2; j++) near |= w.UnderdeepBelow(new MapSpot(x + i, y + j));
                    if (!near) Assert.True(room < 0, $"{seed}: open rock at {x}, {y}"); else if (w.UnderdeepBelow(new MapSpot(x, y))) { open++; if (room < 0) held++; }
                }
            Assert.InRange(held / (double)open, .03, .30);
        }
    }

    [Fact]
    public void EverythingThatBelongsThereLivesAndGrowsThere()
    {
        foreach (var (seed, g, life) in All.Value)
        {
            var groups = life.Groups.Where(b => g.IsDeep(b.Z)).ToList(); var finds = life.Finds.Where(f => g.IsDeep(f.Z)).ToList(); Assert.All(groups, b => Assert.True(b.Number >= WorldLife.DeepNumbers && b.Land == "underdeep")); Assert.Equal(life.Groups.Count, life.Groups.Select(b => b.Number).Distinct().Count()); Assert.Equal(life.Finds.Count, life.Finds.Select(f => f.Number).Distinct().Count());
            Assert.All(life.Groups.Where(b => !g.IsDeep(b.Z)), b => Assert.True(b.Number < WorldLife.DeepNumbers && b.Land != "underdeep"));
            foreach (var kind in new[] { AreaKind.Haven, AreaKind.Works, AreaKind.Wilds })
            {
                var area = Areas.Of(Content, "underdeep", kind); foreach (var d in Areas.Living(Content, area).Where(d => d.Creature.Tier != "calamity")) Assert.True(groups.Exists(b => b.Area == area.Id && b.Creature == d.Creature.Id), $"{seed}: no {d.Creature.Id} in {area.Id}");
                foreach (var what in Areas.Growing(Content, area)) Assert.True(finds.Exists(f => f.Area == area.Id && f.Material == what.What.Id), $"{seed}: no {what.What.Id} in {area.Id}");
            }
            foreach (var b in groups) { Assert.True(g.Standable(b.X, b.Z)); Assert.True(g.Roof(b.X, b.Z) - g.Height(b.X, b.Z) > 6, $"{seed}: {b.Creature} has no room"); }
            Assert.InRange(groups.Count, 60, 900); print.WriteLine($"{seed}: {groups.Count} groups, {finds.Count} finds");
        }
    }

    [Fact]
    public void ItsRiverRunsFromWallToWall()
    {
        foreach (var (seed, g, _) in All.Value)
        {
            var river = Assert.Single(g.Rivers, r => g.IsDeep(r[0].Z)); var length = river.Zip(river.Skip(1), (a, b) => Off(a.X - b.X, a.Z - b.Z)).Sum(); Assert.True(length > 800, $"{seed}: the river is {length:0} m long"); for (var i = 1; i < river.Count; i++) Assert.True(river[i].Height <= river[i - 1].Height + 1e-9);
            foreach (var p in PlacesOf(g)) Assert.True(!(g.RiverGap(p.X, p.Z) < p.Radius * .6), $"{seed}: the river runs through {p.Id}");
        }
    }

    [Fact]
    public void WhoeverStandsThereIsInTheUnderdeep()
    {
        var (_, g, _) = All.Value[0]; var where = new Whereabouts(Content, g); foreach (var p in PlacesOf(g).Where(p => p.Kind is not PlaceKind.CaveMouth)) { Assert.Equal(p.Id, where.AreaAt(p.X, p.Z)); var region = where.At(p.X, p.Z); Assert.Equal("underdeep", region.Id); Assert.False(region.Sunlit); Assert.Contains(new Findable(p.Id, "underdeep"), where.FoundFrom(p.X, p.Z)); }
        var town = PlacesOf(g).First(p => p.Kind == PlaceKind.Haven); Assert.True(where.InTown(town.X, town.Z)); Assert.Contains(TownPlan.In(g), p => p.Id == "deephold");
    }

    /// <summary>A look at it, for whoever changes it: with SOULBOUND_DRAW=1 it prints one.</summary>
    [Fact]
    public void Draw()
    {
        if (Environment.GetEnvironmentVariable("SOULBOUND_DRAW") is null) return; var (seed, g, life) = All.Value[0]; var text = new StringBuilder().AppendLine($"seed {seed}, cell {g.Cell:0.0} m, {g.Width:0} by {g.Depth:0} m"); var places = PlacesOf(g); double x0 = places.Min(p => p.X) - 900, x1 = places.Max(p => p.X) + 900, z0 = places.Min(p => p.Z) - 900, z1 = places.Max(p => p.Z) + 900;
        for (var z = z0; z < z1; z += 60) { for (var x = x0; x < x1; x += 30) { var p = places.Find(p => Math.Abs(p.X - x) < 16 && Math.Abs(p.Z - z) < 31); var h = g.Height(x, z); text.Append(p is not null ? char.ToUpper(p.Id[p.Id.StartsWith("the_") ? 4 : 0]) : g.Water(x, z) is not null ? '~' : g.WayGap(x, z) < 16 ? '+' : h > g.Roof(x, z) ? '#' : (char)('0' + Math.Clamp((int)(h / 6), 0, 9))); } text.AppendLine(); }
        print.WriteLine(text.ToString());
    }
}
