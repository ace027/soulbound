using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.World.Tests;

/// <summary>Tracks that bodies leave, and following them to the end.</summary>
public class TracksTests
{
    private static Vector3 On(double x, double z = 0) => new((float)x, 0, (float)z);
    /// <summary>Something runs 3 m a second along X, from 0 to so many meters.</summary>
    private static Tracks Ran(object who, double meters, bool flees = true) { var t = new Tracks(100, 2); for (var s = 0.0; s * 3 <= meters; s += 0.1) t.Walks(who, On(s * 3), s, flees); t.Ends(who); return t; }
    private static Trail? Follow(Tracks t, Tracker by, double from, double to, double aside = 0, Func<Trail, bool>? sees = null) { Trail? got = null; for (var x = from; from < to ? x <= to : x >= to; x += from < to ? 0.5 : -0.5) got = by.Step(t, On(x, aside), sees ?? (_ => true)) ?? got; return got; }

    [Fact]
    public void WhoeverFollowsToTheEndHasFollowedATrailOnce()
    {
        var t = Ran("boar", 60); var by = new Tracker(30, 3, 15); Assert.Null(Follow(t, by, 0, 55)); Assert.Equal("boar", Follow(t, by, 55, 62)?.Of); Assert.Null(Follow(t, by, 0, 62));
        Assert.Equal("boar", Follow(t, new Tracker(30, 3, 15), 25, 62)?.Of);   // joined on the way, 35 m are enough
    }

    [Fact]
    public void TooShortTooFarAsideBackwardsOrUnseenIsNone()
    {
        var t = Ran("boar", 60); Assert.Null(Follow(t, new(30, 3, 15), 40, 62)); Assert.Null(Follow(t, new(30, 3, 15), 0, 62, 4)); Assert.Null(Follow(t, new(30, 3, 15), 60, 0)); Assert.Null(Follow(t, new(30, 3, 15), 0, 62, 0, _ => false));
        var by = new Tracker(30, 3, 15); Follow(t, by, 0, 20); Assert.Null(Follow(t, by, 45, 62));   // cut across
    }

    [Fact]
    public void ATrailThatStillGoesOnHasNoEndYet()
    {
        var t = new Tracks(100, 2); for (var s = 0.0; s < 20; s += 0.1) t.Walks("boar", On(s * 3), s); var by = new Tracker(30, 3, 15); Assert.Null(Follow(t, by, 0, 62)); t.Ends("boar"); Assert.Equal("boar", by.Step(t, On(59), _ => true)?.Of);
    }

    [Fact]
    public void OnlyANoseFollowsWhatDidNotFlee()
    {
        var t = new Tracks(100, 2); for (var s = 0.0; s < 20; s += 0.1) t.Walks("deer", On(s * 3), s); for (var s = 20.0; s < 40; s += 0.1) t.Walks("wolf", On((s - 20) * 3, 5), s); List<object> Seen(double x, Func<Trail, bool> nose) => [.. t.Seen(On(x), 15, (of, _) => nose(of), 100).Select(m => m.Of.Of).Distinct()];
        Assert.Empty(Seen(0, _ => false)); Assert.Equal(["wolf"], Seen(0, _ => true)); Assert.Equal(["deer"], Seen(0, of => (string)of.Of == "deer")); Assert.Empty(Seen(-40, _ => true));
        var all = t.Seen(On(0), 15, (_, _) => true, 100).ToList(); Assert.Contains(all, m => m.Mark.At.X > 50);   // once found, it leads far
        var fled = Ran("boar", 60); Assert.All(fled.Seen(On(0), 15, (_, _) => false, 100), m => Assert.True(m.Mark.At.X <= 15)); Assert.Equal(8, fled.Seen(On(0), 15, (_, _) => false, 100).Count()); Assert.True(fled.Seen(On(0), 15, (_, _) => true, 100).Count() > 25);
    }

    [Fact]
    public void MarksFadeFromTheOldestOn()
    {
        var t = Ran("boar", 60); var trail = t.All.Single(); Assert.True(trail.Fled); Assert.Equal(0, trail.First); t.Step(110); Assert.True(trail.First > 0); Assert.All(trail.Marks, m => Assert.True(m.Time >= 10)); t.Step(200); Assert.Empty(t.All);
    }

    [Fact]
    public void FadingBehindSomebodyDoesntLoseTheirPlace()
    {
        var t = Ran("boar", 90); var by = new Tracker(30, 3, 15); Follow(t, by, 0, 40); t.Step(110); Assert.True(by.Followed(t.All.Single()) > 30); Assert.Equal("boar", Follow(t, by, 40, 92)?.Of);
    }

    [Fact]
    public void FleeingBeginsATrailOfItsOwn()
    {
        var t = new Tracks(100, 2); for (var s = 0.0; s < 5; s += 0.1) t.Walks("boar", On(s * 3), s); for (var s = 5.0; s < 10; s += 0.1) t.Walks("boar", On(s * 3), s, true); var trail = Assert.Single(t.All); Assert.True(trail.Fled); Assert.True(trail.Marks[0].At.X >= 15);
    }

    /// <summary>A creature chases somebody who runs along X until it gives up, and walks home. They watch from where they are.</summary>
    private static (Tracks Tracks, Mind Mind, Somebody Who) Chased(string kind)
    {
        var land = new Meadow(); var p = land.Join(6, 0); p.Fight.Life.LifeLevel = 1; var (it, _) = land.Put(kind, 0, 0); var tracks = new Tracks(100, 2); it.Provoke(p); var gaveUp = false;
        for (var i = 0; i < 1200 && !(gaveUp && it.Mood != Mood.Home); i++) { land.Pass(0.1); p.Fight.Life.Hp = 100; if (it.Mood == Mood.Home) gaveUp = true; else if (!gaveUp) p.At = new(Math.Max(p.At.X, it.At.X + 7), 0, 0); tracks.Watch(it, land.Time); }
        Assert.True(gaveUp); Assert.True(Space.Length(it.At) < 2); for (var i = 0; i < 20; i++) { land.Pass(0.1); tracks.Watch(it, land.Time); }   // it is home and stays about
        return (tracks, it, p);
    }

    [Fact]
    public void ABeastThatGivesUpAChaseLeadsHomeOnce()
    {
        var (tracks, boar, p) = Chased("dire_boar"); var trail = Assert.Single(tracks.All); Assert.True(trail is { Fled: true, Ended: true }); Assert.Same(boar.Foe, trail.Of); Assert.InRange(trail.Marks[0].At.X - trail.Marks[^1].At.X, 20, 99); Assert.True(trail.Home); Assert.InRange(Space.Length(trail.Marks[^1].At), 0, 4);
        Assert.NotEmpty(tracks.Seen(trail.Marks[0].At, 15, (_, _) => false, 100));   // without a nose
        var by = new Tracker(30, 3, 15); Assert.Same(boar.Foe, Follow(tracks, by, trail.Marks[0].At.X, 0, 0, t => t.Fled)?.Of);
        for (var s = 0.0; s < 15; s += 0.1) tracks.Walks(boar.Foe, On(40 - s * 3), 500 + s, true); tracks.Ends(boar.Foe); Assert.Null(Follow(tracks, by, 40, -5, 0, t => t.Fled));   // the same one again
        boar.Reset(); for (var s = 0.0; s < 15; s += 0.1) tracks.Walks(boar.Foe, On(40 - s * 3), 900 + s, true); tracks.Ends(boar.Foe); tracks.Step(915); Assert.Same(boar.Foe, Follow(tracks, by, 40, -5, 0, t => t.Fled)?.Of);   // beaten, and back
    }

    [Fact]
    public void WhoeverThinksLeavesNoSuchTracks() => Assert.DoesNotContain(Chased("goblin_raider").Tracks.All, t => t.Fled);

    [Theory, InlineData(4UL), InlineData(9UL)]
    public void PathfindingShowsPlacesThatAreNotFoundYetAndNeverALair(ulong seed)
    {
        var c = new Meadow().Content; var g = WorldGround.Of(c.Lands, WorldGenerator.Build(c.Lands, seed)); var where = new Whereabouts(c, g); var life = LifeEngine.Create(c, c.Races["human"], 0); life.CurrentRegion = "sunfields"; life.VisitedRegions.Add("sunfields"); var f = new LiveCombat(c, life, Areas.Region(c, "sunfields"), new Random(1));
        Assert.Empty(where.Around(life, g.Patch.X, g.Patch.Z, 0)); var shown = 0;
        foreach (var p in g.Places)
        {
            var points = where.Around(life, p.X, p.Z, 300).ToList(); var mine = points.Contains((p.X, p.Z)); if (mine) shown++;
            if (p.Kind is PlaceKind.Boss or PlaceKind.Caves or PlaceKind.CaveMouth) Assert.False(mine);
            foreach (var (x, z) in points) { Assert.True(Math.Sqrt(Math.Pow(x - p.X, 2) + Math.Pow(z - p.Z, 2)) <= 300); Assert.DoesNotContain(g.Places, q => q.Kind == PlaceKind.Boss && q.X == x && q.Z == z); }
        }
        Assert.True(shown > 10);
        foreach (var p in g.Places) life.ContextsSeen[Formulas.Context("discover", p.Id, p.Land)] = 1; Assert.All(g.Places, p => Assert.Empty(where.Around(life, p.X, p.Z, 300)));
    }
}
