using System.Numerics;

namespace Soulbound.World.Tests;

/// <summary>The ground that the game and a server share.</summary>
public class TerrainTests
{
    private static readonly Patch Alone = new();

    /// <summary>The Sunfields as they are. Whoever changes the land on purpose writes the new heights here, and the server's map again.</summary>
    [Fact]
    public void TheLandIsWhereItWas()
    {
        static string Heights(Patch p) => string.Join(" ", new[] { (0f, 0f), (20, 262), (-150, 171), (-222, 62), (212, 88), (300, 400), (-380, 60) }.Select(a => p.Height(a.Item1, a.Item2).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)));
        Assert.Equal("23.11 7.40 0.28 21.63 18.24 12.51 28.75", Heights(Alone)); Assert.Equal("23.11 7.40 0.28 21.63 18.24 6.65 8.29", Heights(new Patch(new SeedLand(new Meadow().Content, 7))));
    }

    [Fact]
    public void AWorldGoesOnPastThePatchWithoutAStep()
    {
        var seed = new SeedLand(new Meadow().Content, 7); var land = new Terrain(new Patch(seed), seed, new([], [], [], []));
        for (var a = 0f; a < 6.28f; a += 0.1f) { var way = new Vector2(MathF.Sin(a), MathF.Cos(a)); var rim = Patch.Middle + way * (Patch.Half - 0.02f) / MathF.Max(MathF.Abs(way.X), MathF.Abs(way.Y)); var on = rim + way * 0.1f; Assert.InRange(MathF.Abs(land.Height(on.X, on.Y) - land.Height(rim.X, rim.Y)), 0, 0.5f); }
        Assert.False(Patch.Holds(5000, 0)); Assert.True(float.IsFinite(land.Height(2000, 900)));
    }

    /// <summary>A table two meters wide and one high, whose faces look outward.</summary>
    private static Hull Box(float half, float high)
    {
        Vector3[] p = [.. Enumerable.Range(0, 8).Select(i => new Vector3((i & 1) == 0 ? -half : half, (i & 2) == 0 ? 0 : high, (i & 4) == 0 ? -half : half))];
        int[] c = [0, 1, 2, 1, 3, 2, 5, 4, 7, 4, 6, 7, 4, 0, 6, 0, 2, 6, 1, 5, 3, 5, 7, 3, 2, 3, 6, 3, 7, 6, 4, 5, 0, 5, 1, 0]; return new(p, c);
    }

    /// <summary>A foot finds its way around a wall and over a shallow river, but not into a closed room or through the deep stretch.</summary>
    [Fact]
    public void ABodyWalksAroundAWallButNotIntoAClosedRoom()
    {
        var start = new Vector2(60, 60); Vector3 On(Terrain t, Vector2 by) { var p = start + by; return new(p.X, t.Height(p.X, p.Y), p.Y); } var ground = Alone.Height(start.X, start.Y);
        // Walls ten meters long, five high and one thick, turned as asked.
        var wall = new Hull([.. Enumerable.Range(0, 8).Select(i => new Vector3((i & 1) == 0 ? -5.5f : 5.5f, (i & 2) == 0 ? -5 : 5, (i & 4) == 0 ? -0.5f : 0.5f))], [.. Box(1, 1).Corners]);
        Terrain With(params (float X, float Z, bool Turned)[] walls) => new(Alone, null, new([wall], [.. walls.Select(w => new Solids.Built(0, Matrix4x4.CreateRotationY(w.Turned ? MathF.PI / 2 : 0) * Matrix4x4.CreateTranslation(start.X + w.X, ground, start.Y + w.Z)))], [], []));
        var one = With((0, 5, false)); Assert.False(one.Passes(On(one, default), On(one, new(0, 10)), 1)); Assert.True(one.CanWalk(On(one, default), On(one, new(0, 10)), 1));
        var room = With((0, 5, false), (0, 15, false), (-5, 10, true), (5, 10, true)); Assert.False(room.CanWalk(On(room, default), On(room, new(0, 10)), 1)); Assert.True(room.CanWalk(On(room, default), On(room, new(0, 20)), 1));
        var open = With((0, 5, false), (-5, 10, true), (5, 10, true)); Assert.True(open.CanWalk(On(open, default), On(open, new(0, 10)), 1));
        var free = With(); var deep = free.On(Patch.Deep); var shore = free.On(Patch.Deep + new Vector2(0, -25)); Assert.False(free.CanWalk(shore, deep, 1)); Assert.True(free.CanWalk(shore, deep, 1, sinks: true));
    }

    private static readonly Solids Things = new([Box(1, 1)], [new(0, Matrix4x4.CreateRotationY(MathF.PI / 4) * Matrix4x4.CreateTranslation(10, 0, 0))], [new(new(20, 0, 0), 0.5f, 6)], [new(new(30, 0, 0), 2)]);

    [Fact]
    public void AHouseATrunkAndARockAreInTheWay()
    {
        var all = Things; using (var file = new MemoryStream()) { all.Write(file); file.Position = 0; Again(Solids.Read(file)); } Again(all);
        static void Again(Solids s)
        {
            void Met(Vector3 from, Vector3 to, float x) { Assert.True(s.Hit(from, to, out var share, out var normal)); Assert.Equal(x, from.X + (to.X - from.X) * share, 2); Assert.True(Vector3.Dot(normal, to - from) < 0); }
            Met(new(5, 0.5f, 0), new(15, 0.5f, 0), 10 - MathF.Sqrt(2)); Met(new(15, 0.5f, 0), new(5, 0.5f, 0), 10 + MathF.Sqrt(2)); Met(new(15, 1, 0), new(25, 1, 0), 19.5f); Met(new(25, 1, 0), new(35, 1, 0), 30 - MathF.Sqrt(3));
            Assert.True(s.Clear(new(5, 1.2f, 0), new(15, 1.2f, 0))); Assert.True(s.Clear(new(15, 7, 0), new(25, 7, 0))); Assert.True(s.Clear(new(25, 0, 3), new(35, 0, 3))); Assert.True(s.Clear(new(5, 0.5f, 0), new(8, 0.5f, 0)));
            Assert.True(s.Hit(new(20, 9, 0), new(20, 0, 0), out var down, out var up)); Assert.Equal(6, 9 - 9 * down, 3); Assert.Equal(1, up.Y, 3); Assert.True(s.Clear(new(10, 0.5f, 0), new(10.2f, 0.9f, 0)));   // from inside nothing is in the way
        }
    }

    [Fact]
    public void AFootStandsOnWhatIsUnderIt()
    {
        var land = new Terrain(Alone, null, Things); var hill = land.Height(10, 0); Assert.Equal(hill, land.Under(new(60, hill, 0)) - land.Height(60, 0) + hill, 3);
        var deck = new Terrain(Alone, null, new([Box(1, 0.2f)], [new(0, Matrix4x4.CreateTranslation(60, land.Height(60, 0) + 3, 0))], [], [])); var ground = deck.Height(60, 0);
        Assert.Equal(ground, deck.Under(new(60, ground, 0)), 3); Assert.Equal(ground + 3.2f, deck.Under(new(60, ground + 3.2f, 0)), 2); Assert.Equal(ground + 3.2f, deck.Under(new(60, ground + 9, 0)), 2);   // under a bridge and on it
        Assert.True(deck.Hit(new(60, ground + 9, 0), new(75, ground - 9, 0), out _)); Assert.True(deck.Clear(new(60, ground + 1, 0), new(60, ground + 2, 0)));
    }

    [Fact]
    public void TheRiverIsDeepInOnePlaceOnly()
    {
        var land = new Terrain(Alone, null, new([], [], [], [])); float Deep(Vector2 p) => land.Water(p.X, p.Y) - land.Height(p.X, p.Y);
        var line = Alone.River.Where(p => Vector2.Distance(p, Patch.Middle) < Patch.PlayRadius).ToList(); Assert.InRange(line.Where(p => Vector2.Distance(p, Patch.Deep) < 20).Max(Deep), 2, 4); Assert.True(line.Where(p => Vector2.Distance(p, Patch.Deep) > 60).All(p => Deep(p) < 1.3f)); Assert.True(land.Water(0, 0) < -900);
    }
}
