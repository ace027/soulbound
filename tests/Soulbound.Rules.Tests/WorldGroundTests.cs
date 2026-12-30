using System.Security.Cryptography;
using System.Text;
using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The map of a seed as ground to walk on, and what lives and grows there. Set SOULBOUND_ALL_WORLDS to try 400 seeds in place of 12, or to "1-100" and so on to try them in parts, because all of them at once take more than 10 GB of memory.</summary>
public class WorldGroundTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private sealed record Made(ulong Seed, SeededWorld World, WorldGround Ground, WorldLife Life);
    private static readonly int[] Seeds = Environment.GetEnvironmentVariable("SOULBOUND_ALL_WORLDS") is not { } said ? [1, 12] : said.Split('-') is [var from, var to] ? [int.Parse(from), int.Parse(to)] : [1, 400];
    private static readonly Lazy<List<Made>> All = new(() => [.. Enumerable.Range(Seeds[0], Seeds[1] - Seeds[0] + 1).AsParallel().AsOrdered().Select(s => Make((ulong)s))]);
    private static Made Make(ulong seed) { var w = WorldGenerator.Build(Content.Lands, seed); var g = WorldGround.Of(Content.Lands, w); return new(seed, w, g, new(Content, g)); }
    private static double Off(double x, double z) => Math.Sqrt(x * x + z * z);
    private static FillRules Fill => Content.Areas.Rules.Fill;

    /// <summary>Points along a way, about four meters apart.</summary>
    private static IEnumerable<(double X, double Z)> Along(WorldWay way)
    {
        for (var i = 1; i < way.Line.Count; i++) { var (a, b) = (way.Line[i - 1], way.Line[i]); var n = (int)(Off(b.X - a.X, b.Z - a.Z) / 4) + 1; for (var k = 0; k < n; k++) yield return (a.X + (b.X - a.X) * k / n, a.Z + (b.Z - a.Z) * k / n); }
    }

    /// <summary>The groups on the hand-made ground come from no seed. HomeGroundTests looks at them.</summary>
    private static bool AtHome(WorldGroup b) => b.Number is >= WorldLife.HomeNumbers and < WorldLife.DeepNumbers;

    /// <summary>A seed with ferries and with a lair in the sea. The first seed has neither.</summary>
    private const ulong Sailors = 3;

    /// <summary>A saved life names only its seed, so the ground, the creatures and the finds of a seed must stay as they are, on every machine. If this fails after a change on purpose, players' worlds change too: raise WorldGround.Version, say so in the pull request, and write both new values here.</summary>
    [Fact]
    public void ASeedAlwaysGivesTheSameGround()
    {
        var text = new StringBuilder(); foreach (var seed in new ulong[] { 1, Sailors })
        {
            var (_, _, g, life) = Make(seed);
            for (var z = 0.0; z < g.Depth; z += 97) for (var x = 0.0; x < g.Width; x += 97) text.Append((long)Math.Round(g.Height(x, z) * 100)).Append(g.Water(x, z) is null ? ' ' : '~');
            foreach (var b in life.Groups.Where(b => !AtHome(b))) text.Append(b.Number).Append(b.Creature).Append(b.Level).Append(b.Count).Append((long)b.X).Append((long)b.Z); foreach (var f in life.Finds) text.Append(f.Number).Append(f.Material).Append((long)f.X).Append((long)f.Z);
            foreach (var b in g.Boats) text.Append(b.Id).Append((long)b.A.X).Append((long)b.A.Z).Append((long)b.B.X).Append((long)b.B.Z).Append((long)b.Meters);
        }
        Assert.Equal((4, "50A70AF0B0D9F9E8"), (WorldGround.Version, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..16]));
    }

    [Fact]
    public void AMinuteOfTheMapIsAMinuteOnFoot()
    {
        foreach (var w in All.Value) { var size = w.Ground.Cell / (w.World.MinutesPerCell * 312); Assert.InRange(size, .7, 1 + 1e-9); Assert.InRange(w.Ground.LongestWalk, 5, 50); if (size < 1) Assert.InRange(w.Ground.LongestWalk, 44, 50); Assert.InRange(w.Ground.Width, 5000, 13000); Assert.InRange(w.Ground.Depth, 7000, 16000); }
    }

    /// <summary>In world 31 the walk from Emberforge to Gravemoor would take 58 minutes, so that world is smaller.</summary>
    [Fact]
    public void AWorldWithTooLongAWalkIsSmaller()
    {
        var w = Make(31); Assert.InRange(w.Ground.LongestWalk, 45, 50); Assert.InRange(w.Ground.Cell / (w.World.MinutesPerCell * 312), .8, .9);
    }

    /// <summary>One boss in the middle of each lair, with nobody else near, and it stays away far longer than others: 36 days, and the old dragon 6. A day takes 40 minutes.</summary>
    [Fact]
    public void EveryLairHasItsBoss()
    {
        foreach (var (seed, _, g, life) in All.Value)
        {
            var lairs = g.Places.Where(p => p.Kind == PlaceKind.Boss).ToList(); var bosses = life.Groups.Where(b => Content.Bosses.ById.ContainsKey(b.Creature)).ToList(); Assert.True(lairs.Count >= 6, $"{seed}: {lairs.Count} lairs"); Assert.Equal(bosses.Count, bosses.DistinctBy(b => b.Creature).Count()); Assert.Equal(life.Groups.Count, life.Groups.DistinctBy(b => b.Number).Count());
            Assert.Equal(lairs.Select(p => (p.Id, p.X, p.Z)).Order(), bosses.Where(b => b.Creature != "old_dragon").Select(b => (b.Area, b.X, b.Z)).Order());
            if (bosses.Find(b => b.Creature == "old_dragon") is { } nest)
            {
                var lair = Content.Bosses.ById["old_dragon"].Lair; var ground = Enumerable.Range(0, 36).Select(i => (X: nest.X + lair * Math.Cos(i * Math.PI / 18), Z: nest.Z + lair * Math.Sin(i * Math.PI / 18))).ToList();
                Assert.All(ground, p => Assert.True(g.Water(p.X, p.Z) is null, $"{seed}: the nest is wet")); Assert.InRange(ground.Max(p => g.Height(p.X, p.Z)) - ground.Min(p => g.Height(p.X, p.Z)), 0, 15);
            }
            foreach (var b in bosses) { Assert.Equal(1, b.Count); Assert.DoesNotContain(life.Groups, o => o != b && Off(o.X - b.X, o.Z - b.Z) < Content.Bosses.ById[b.Creature].Lair + 10); Assert.Equal((b.Creature == "old_dragon" ? 6 : 36) * 40, WorldLife.ReturnsAfterMinutes(Content, b.Creature)); }
        }
    }

    /// <summary>Trees, bushes and rocks: the same for a seed whoever asks first, never on a way, in water, inside a place or on the hand-made patch, and more trees in the woods than in the desert.</summary>
    [Fact]
    public void WhatGrowsKeepsOutOfTheWay()
    {
        foreach (var (seed, _, g, _) in All.Value.Take(4))
        {
            var trees = new Dictionary<string, int>(); var squares = new Dictionary<string, int>();
            for (var row = -40; row <= 40; row += 3) for (var column = -40; column <= 40; column += 3)
                {
                    var things = WorldScenery.In(g, column, row); double x0 = g.Patch.X + column * WorldScenery.Square, z0 = g.Patch.Z + row * WorldScenery.Square;
                    var land = g.LandAt(x0 + 64, z0 + 64); squares[land] = squares.GetValueOrDefault(land) + 1; trees[land] = trees.GetValueOrDefault(land) + things.Count(t => t.Kind is ThingKind.Tree or ThingKind.GoldTree);
                    foreach (var t in things)
                    {
                        Assert.InRange(t.X, x0, x0 + WorldScenery.Square); Assert.InRange(t.Z, z0, z0 + WorldScenery.Square); Assert.Null(g.Water(t.X, t.Z)); Assert.True((g.WayGap(t.X, t.Z) ?? 99) >= 5, $"world {seed}: on a way at {t.X:0}, {t.Z:0}");
                        Assert.True(Off(t.X - g.Patch.X, t.Z - g.Patch.Z) >= g.Patch.Radius); Assert.DoesNotContain(g.Places, p => Off(p.X - t.X, p.Z - t.Z) < p.Radius);
                    }
                    if (row == column) Assert.Equal(things, WorldScenery.In(g, column, row));
                }
            if (squares.GetValueOrDefault("shardwastes") > 5 && squares.GetValueOrDefault("verdant_deep") > 5) Assert.True(trees["verdant_deep"] / squares["verdant_deep"] > 5 + trees["shardwastes"] / squares["shardwastes"]);
        }
    }

    /// <summary>Everyone can walk to every area of a land from its town, and a road goes where the map has one. Only the Leviathan's lair lies in the sea.</summary>
    [Fact]
    public void WaysLeadToEveryPlace()
    {
        foreach (var (seed, world, g, _) in All.Value)
        {
            var above = g.Places.Where(p => !g.IsDeep(p.Z)).ToList();   // UnderdeepTests has the others
            foreach (var p in above) if (p.Kind is not (PlaceKind.Haven or PlaceKind.Wellspring) && !Content.Lands[p.Land].Dens.Contains(p.Id) && world.LandOf[g.SpotAt(p.X, p.Z).Y * world.Width + g.SpotAt(p.X, p.Z).X] != SeededWorld.NoLand) Assert.True(g.Ways.Any(w => w.To == p.Id && Off(w.Line[^1].X - p.X, w.Line[^1].Z - p.Z) < 1), $"{seed}: no way to {p.Id}");
            foreach (var p in above.Where(p => p.Kind != PlaceKind.Boss)) Assert.NotEqual(SeededWorld.NoLand, world.LandOf[g.SpotAt(p.X, p.Z).Y * world.Width + g.SpotAt(p.X, p.Z).X]);
            Assert.True(g.Ways.Count(w => w.Road) >= world.Lands.Count(l => !l.Below) - 1 - world.Roads.Count(r => r.Ferry));
        }
    }

    /// <summary>Not steeper than 20 degrees, apart from the few steps down into a ford.</summary>
    [Fact]
    public void NoWayIsSteepAndNobodyHasToSwim()
    {
        foreach (var (seed, _, g, _) in All.Value) foreach (var way in g.Ways)
            {
                (double X, double Z, double H)? last = null;
                foreach (var (x, z) in Along(way))
                {
                    var h = g.Height(x, z); var deep = (g.Water(x, z) ?? h) - h; Assert.True(deep < 1, $"{seed}: {deep:0.0} m of water on the way to {way.To}");
                    if (g.RiverGap(x, z) < 14) { last = null; continue; }
                    if (last is { } l && Off(x - l.X, z - l.Z) is var d && d > 2) Assert.True(Math.Abs(h - l.H) / d < Content.Lands.Rules.Ground.SteepestWay + .01, $"{seed}: a slope of {Math.Abs(h - l.H) / d:0.00} on the way to {way.To}");
                    last = (x, z, h);
                }
            }
    }

    [Fact]
    public void RiversRunDownToTheSeaOrToAnotherRiver()
    {
        foreach (var (seed, _, g, _) in All.Value)
        {
            Assert.NotEmpty(g.Rivers);
            foreach (var r in g.Rivers)
            {
                for (var i = 1; i < r.Count; i++) Assert.True(r[i].Height <= r[i - 1].Height + 1e-9, $"{seed}: a river runs up");
                var end = r[^1]; Assert.True(end.Height == 0 || g.Rivers.Any(o => o != r && o.Any(p => Off(p.X - end.X, p.Z - end.Z) < g.Cell)), $"{seed}: a river ends on land");
                var mid = r[r.Count / 2]; if (mid.Height > .1) Assert.InRange(g.Water(mid.X, mid.Z)!.Value - g.Height(mid.X, mid.Z), .5, 1);   // deep enough to see, and nobody has to swim
            }
            Assert.All(g.Fords, f => Assert.True(f.Height >= f.Water));
        }
    }

    /// <summary>The patch around Dawnwick was made by hand. The seed leaves it alone and stands level around it.</summary>
    [Fact]
    public void ThePatchHasRoomInTheMiddleOfTheSunfields()
    {
        foreach (var (seed, _, g, life) in All.Value)
        {
            var p = g.Patch; Assert.True(p.Height >= Content.Lands.Rules.Ground.Patch.LeastHeight); foreach (var other in g.Places.Where(o => o.Id != "dawnwick")) Assert.True(Off(other.X - p.X, other.Z - p.Z) > p.Radius + other.Radius, $"{seed}: {other.Id} lies in the patch");
            foreach (var (dx, dz) in ((double, double)[])[(300, 200), (-430, 0), (0, 430), (0, -430), (200, 150)]) if (g.RiverGap(p.X + dx, p.Z + dz) is null) Assert.InRange(g.Height(p.X + dx, p.Z + dz) - p.Height, -6, 6);
            Assert.All(g.Ways, w => Assert.All(w.Line, q => Assert.True(Off(q.X - p.X, q.Z - p.Z) >= p.Radius - .1))); Assert.Contains(g.Ways, w => w.From == "dawnwick" || w.To == "dawnwick");
            Assert.All(life.Groups.Where(b => !AtHome(b)), b => Assert.True(Off(b.X - p.X, b.Z - p.Z) > p.Radius)); Assert.Equal(p.Height, g.Places.First(o => o.Id == "dawnwick").Height, 6);
            // its river leaves it here and goes on to the sea
            var rule = Content.Lands.Rules.Ground.Patch; var goes = Assert.Single(g.Rivers, r => Off(r[0].X - p.X - rule.RiverOut[0], r[0].Z - p.Z - rule.RiverOut[1]) < 1); Assert.True(goes[0].Height <= p.Height - rule.RiverDrop + .01); Assert.All(goes, q => Assert.True(Off(q.X - p.X, q.Z - p.Z) > p.Radius - 30));
        }
    }

    [Fact]
    public void PlacesStandLevelAndDry()
    {
        foreach (var (seed, world, g, _) in All.Value) foreach (var p in g.Places.Where(p => p.Kind is PlaceKind.Haven or PlaceKind.Works or PlaceKind.Outpost or PlaceKind.Boss && p.Id != "dawnwick" && (p.Kind != PlaceKind.Boss || g.LairRocks.Count == 0 || p.Id != g.Boats.Single(b => b.Lair).To)))   // the lair in the sea has WorldBoatsTests
            {
                var h = g.Height(p.X, p.Z); Assert.True(h > .5, $"{seed}: {p.Id} lies at {h:0.0} m"); var here = 0; var level = 0;
                for (var i = -4; i <= 4; i++) for (var j = -4; j <= 4; j++) if (i * i + j * j <= 16) { here++; if (Math.Abs(g.Height(p.X + i * p.Radius / 5, p.Z + j * p.Radius / 5) - h) < 3) level++; }
                Assert.True(level > here * .8, $"{seed}: {p.Id} is level in {level} of {here} spots");
            }
    }

    // ---- who and what is there -------------------------------------------------

    [Fact]
    public void EveryKindOfAnAreaIsInIt()
    {
        foreach (var (seed, world, g, life) in All.Value)
        {
            Assert.Equal(life.Groups.Count, life.Groups.Select(b => b.Number).Distinct().Count()); Assert.Equal(life.Finds.Count, life.Finds.Select(f => f.Number).Distinct().Count());
            foreach (var land in world.Lands.Where(l => !l.Below)) foreach (var a in land.Areas.Where(a => a.Id != "dawnwick"))
                {
                    var area = Areas.Of(Content, a.Id); foreach (var d in Areas.Living(Content, area).Where(d => !d.Creature.IsBoss)) Assert.True(life.Groups.Any(b => b.Area == a.Id && b.Creature == d.Creature.Id && b.Level >= d.Lowest && b.Level <= d.Highest), $"{seed}: no {d.Creature.Id} in {a.Id}");
                    foreach (var (what, one) in Areas.Growing(Content, area)) { var n = life.Finds.Count(f => f.Area == a.Id && f.Material == what.Id); Assert.True(one ? n == 1 : n > 0, $"{seed}: {n} spots of {what.Id} in {a.Id}"); }
                }
            foreach (var p in g.Places.Where(p => p.Kind == PlaceKind.Outpost)) Assert.Equal(Areas.Living(Content, Content.Lands.Outposts.First(o => o.Id == p.Id)).Select(d => d.Creature.Id).Order(), life.Groups.Where(b => b.Area == p.Id).Select(b => b.Creature).Order());
            Assert.All(life.Groups.Where(b => Content.Creatures[b.Creature].IsBoss), b => Assert.Contains(g.Places, p => p.Kind == PlaceKind.Boss && p.Id == b.Area));
        }
    }

    [Fact]
    public void WhoeverStaysOnTheWayMeetsNobodyBySurprise()
    {
        foreach (var (seed, _, g, life) in All.Value)
        {
            var towns = g.Places.Where(p => p.Kind is PlaceKind.Haven or PlaceKind.Wellspring).ToList(); var posts = g.Places.Where(p => p.Kind == PlaceKind.Outpost).Select(p => p.Id).ToHashSet();
            foreach (var b in life.Groups.Where(b => !AtHome(b) && !posts.Contains(b.Area) && !Content.Bosses.ById.ContainsKey(b.Creature)))   // a way leads into every lair
            {
                var strong = Content.Creatures[b.Creature].Tier is not ("lesser" or "common"); Assert.True(g.WayGap(b.X, b.Z, 90) is not { } gap || gap >= (strong ? Fill.StrongFromWay : Fill.FromWay), $"{seed}: {b.Creature} by the way");
                Assert.True(g.Standable(b.X, b.Z)); Assert.All(towns, t => Assert.True(Off(t.X - b.X, t.Z - b.Z) >= t.Radius + Fill.FromWalls)); Assert.InRange(b.Count, 1, strong ? 1 : 4);
            }
        }
    }

    /// <summary>Measured over all worlds: a share of the squares, the shares of the tiers, and stronger creatures farther out.</summary>
    [Fact]
    public void TheLandIsFilledAsTheRulesSay()
    {
        var groups = All.Value.SelectMany(w => w.Life.Groups.Select(b => (w, b))).Where(x => x.b.Number < 1_000_000).ToList(); double Share(string kind) => groups.Count(x => Areas.Of(Content, x.b.Area).Kind == AreaKind.Wilds && Content.Creatures[x.b.Creature].Tier == kind);
        Assert.InRange(Share("common") / Share("lesser"), .75, 1.35); Assert.InRange(Share("elite") / Share("lesser"), .25, .65); Assert.InRange(Share("champion") / Share("lesser"), .02, .2);
        foreach (var w in All.Value) { var cells = w.World.LandOf.Count(l => l < w.World.Heart) * w.Ground.Cell * w.Ground.Cell; Assert.InRange(w.Life.Groups.Count(b => b.Number < WorldLife.DeepNumbers) / (cells / (Fill.GroupSquare * Fill.GroupSquare)), .35, .8); Assert.InRange(w.Life.Finds.Count(f => f.Number < WorldLife.DeepNumbers) / (cells / (Fill.FindSquare * Fill.FindSquare)), .7, 1.1); }
        var far = groups.Where(x => Areas.Of(Content, x.b.Area).Kind == AreaKind.Works).GroupBy(x => WorldGenerator.Far(x.w.World[x.b.Land].Haven, x.w.Ground.SpotAt(x.b.X, x.b.Z)) * x.w.World.MinutesPerCell > 6).ToDictionary(k => k.Key, k => k.Average(x => x.b.Level - Areas.Living(Content, Areas.Of(Content, x.b.Area))[0].Lowest)); Assert.True(far[true] > far[false] + 1);
    }

    [Fact]
    public void APeacefulLifeCanGatherAroundHavensAndWorks()
    {
        foreach (var (seed, _, g, life) in All.Value)
        {
            foreach (var area in life.Finds.GroupBy(f => f.Area).Where(a => Areas.Of(Content, a.Key).Kind is AreaKind.Haven or AreaKind.Works)) Assert.True(area.Count(f => life.Peaceful(f.X, f.Z)) * 2 >= area.Count(), $"{seed}: {area.Key}");
            foreach (var f in life.Finds) { var fish = Content.Materials[f.Material].Gather == "fish"; Assert.Equal(fish, !g.Standable(f.X, f.Z)); if (fish) Assert.True(Fill.SeaFish.Contains(f.Material) ? g.Height(f.X, f.Z) < 0 : g.RiverGap(f.X, f.Z) < 1); if (f.OneSpot) Assert.True(life.Reachable(f.X, f.Z)); }
        }
    }

    [Fact]
    public void RaidersCampsHaveSnaresAroundThem()
    {
        var r = Fill.Snares; var camps = 0; var most = 0; var least = int.MaxValue; var hidden = 0;
        foreach (var (seed, _, g, life) in All.Value)
        {
            var by = life.Snares.ToLookup(s => s.Group); var here = life.Groups.Where(b => b.Creature == r.Creature && b.Count >= r.Least && !AtHome(b)).ToList(); camps += here.Count; (least, most) = (Math.Min(least, here.Count), Math.Max(most, here.Count)); Assert.Equal(here.Sum(c => by[c.Number].Count()), life.Snares.Count);
            foreach (var c in here)
            {
                var laid = by[c.Number].ToList(); Assert.Equal(Enumerable.Range(0, laid.Count), laid.Select(s => s.Nth)); if (laid.Count < r.Count[0]) hidden++; Assert.True(laid.Count <= r.Count[1]);
                foreach (var s in laid)
                {
                    Assert.InRange(Off(s.X - c.X, s.Z - c.Z), r.Around[0], r.Around[1]); Assert.True(g.Standable(s.X, s.Z)); Assert.False(g.WayGap(s.X, s.Z) < r.FromWay, $"seed {seed}: a snare on a way");
                    Assert.DoesNotContain(laid, o => o != s && Off(o.X - s.X, o.Z - s.Z) < r.Apart); Assert.DoesNotContain(g.Places, p => Off(p.X - s.X, p.Z - s.Z) < p.Radius + r.FromWay); Assert.True(Off(s.X - g.Home.X, s.Z - g.Home.Z) > g.Home.Radius + 100);
                }
            }
        }
        output.WriteLine($"{camps / (double)All.Value.Count:0.0} camps in a world, {least} to {most}; {hidden} of {camps} with too little room for their snares"); Assert.True(least > 0); Assert.True(hidden <= camps / 50);
        var one = All.Value[0]; Assert.Equal(one.Life.Snares, new WorldLife(Content, one.Ground).Snares);
    }

    /// <summary>A Sea Serpent never lives anywhere but by the sea. A Reef Crab does where the coast is near, and it stays there.</summary>
    [Fact]
    public void WhatLivesByTheSeaStaysByTheSea()
    {
        var r = Content.Areas.Rules.Fill.Shore; (double X, double Z)[] ways = [.. Enumerable.Range(0, 32).Select(i => (Math.Sin(i * Math.PI / 16), Math.Cos(i * Math.PI / 16)))]; var (serpents, crabs, inland, worlds) = (0, 0, 0, 0);
        foreach (var (seed, _, g, life) in All.Value)
        {
            var here = life.Groups.Where(b => r.Always.Contains(b.Creature) || r.Near.Contains(b.Creature)).ToList(); if (here.Count > 0) worlds++; Assert.All(here.Where(b => r.Always.Contains(b.Creature)), b => Assert.True(b.Shore, $"{seed}: {b}")); Assert.All(life.Groups.Where(b => b.Shore), b => Assert.Contains(b, here));
            Assert.All(here.Where(b => b.Shore), b => Assert.True(ways.Any(w => Enumerable.Range(1, 16).Any(k => g.Height(b.X + w.X * r.Home * k / 16, b.Z + w.Z * r.Home * k / 16) < 0)), $"{seed}: {b}"));
            serpents += here.Count(b => r.Always.Contains(b.Creature)); crabs += here.Count(b => b.Shore && r.Near.Contains(b.Creature)); inland += here.Count(b => !b.Shore);
        }
        output.WriteLine($"{serpents} serpents, {crabs} groups of crabs by the sea and {inland} inland in {worlds} worlds"); Assert.True(serpents >= worlds && crabs > worlds);
    }

    [Fact] public void StrongerCreaturesStayAwayLonger() => Assert.Equal([10, 10, 20, 40], ((string[])["forest_wolf", "dire_boar", "shadow_panther", "roc"]).Select(c => WorldLife.ReturnsAfterMinutes(Content, c)));

    [Fact]
    public void LeylinesRunStraightFromShrineToShrine()
    {
        var m = Make(5); var line = m.World.Leylines.MaxBy(l => { var (ax, az) = m.Ground.Middle(l.From); var (bx, bz) = m.Ground.Middle(l.To); return Math.Pow(ax - bx, 2) + Math.Pow(az - bz, 2); })!; var (fx, fz) = m.Ground.Middle(line.From); var (tx, tz) = m.Ground.Middle(line.To);
        foreach (var share in new[] { 0.0, 0.3, 0.5, 1.0 }) Assert.True(m.Ground.OnLeyline(fx + (tx - fx) * share, fz + (tz - fz) * share, 5));
        var off = 0; for (var i = 0; i < 400; i++) if (!m.Ground.OnLeyline(fx + (i % 20 - 10) * 400, fz + (i / 20 - 10) * 400, 5)) off++; Assert.True(off > 380, $"{off}");
    }
}
