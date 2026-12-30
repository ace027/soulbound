using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.World;

/// <summary>A board that carries or stops somebody: where its middle is, how it is turned, and how wide, high and long it is.</summary>
public readonly record struct Board(Vector3 At, Matrix4x4 Turn, Vector3 Size, bool Dark)
{
    public Matrix4x4 Stands => Matrix4x4.CreateScale(Size) * Turn * Matrix4x4.CreateTranslation(At);
    /// <summary>One meter each way, around its middle.</summary>
    public static Hull Cube { get; } = Make();
    private static Hull Make()
    {
        var p = new Vector3[8]; for (var i = 0; i < 8; i++) p[i] = new((i & 1) == 0 ? -.5f : .5f, (i & 2) == 0 ? -.5f : .5f, (i & 4) == 0 ? -.5f : .5f); var corners = new List<int>();
        foreach (var (a, b, c, d) in new[] { (0, 1, 3, 2), (4, 5, 7, 6), (0, 1, 5, 4), (2, 3, 7, 6), (0, 2, 6, 4), (1, 3, 7, 5) }) { var inward = Vector3.Dot(Vector3.Cross(p[b] - p[a], p[c] - p[a]), -p[a]) > 0; corners.AddRange(inward ? [a, b, c, a, c, d] : [a, c, b, a, d, c]); }   // from outside they run clockwise
        return new(p, [.. corners]);
    }
}

/// <summary>What the boats of a seed need: the jetties where they land, the boats themselves, and the wrecks around the lair in the sea.</summary>
public static class Moorings
{
    public const float Wide = 3, Thick = 0.3f, Deck = (float)BoatLanding.Deck;

    /// <summary>A spot on the planks of a landing.</summary>
    public static Vector3 On(BoatLanding at, double along, SeedLand land) { var (x, z) = at.On(along); var here = land.Here(x, z); return new(here.X, land.Up((float)at.Planks(along)), here.Y); }
    public static float Out(BoatLanding at) => MathF.Atan2((float)at.FaceX, (float)at.FaceZ);

    /// <summary>The planks, from the shore down to the boat, and the box that takes the fare.</summary>
    public static IEnumerable<Board> Jetty(BoatLanding at, SeedLand land)
    {
        var end = at.Length; yield return Planks(-3, at.Level); yield return Planks(at.Level, end - 4); yield return Planks(end - 4, end);
        var turn = Matrix4x4.CreateRotationY(Out(at)); yield return new(On(at, end - 1, land) + Vector3.Transform(new(-Wide / 2 + 0.35f, 0.5f, 0), turn), turn, new(0.5f, 1, 0.5f), true);
        Board Planks(double from, double to)
        {
            Vector3 a = On(at, from, land), b = On(at, to, land), way = b - a, z = Space.Unit(way), x = Space.Unit(Space.Cross(Vector3.UnitY, z)), y = Space.Cross(z, x);
            return new((a + b) / 2 - y * (Thick / 2), new(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1), new(Wide, Thick, Space.Length(way) + 0.1f), false);
        }
    }
    /// <summary>Where the lamp over the box stands.</summary>
    public static Vector3 Lamp(BoatLanding at, SeedLand land) => On(at, at.Length - 5, land) + Vector3.Transform(new(Wide / 2 - 0.3f, 0, 0), Matrix4x4.CreateRotationY(Out(at)));

    /// <summary>A flat boat, 9 m long, with its bow along z. A wreck has no mast left.</summary>
    public static IEnumerable<Board> Boat(bool whole)
    {
        var up = Matrix4x4.Identity; yield return new(new(0, Deck - 0.15f, 0), up, new(3.2f, 0.3f, 9), false);
        foreach (var side in new[] { -1, 1 }) yield return new(new(side * 1.6f, Deck + 0.35f, whole ? 0 : -2), up, new(0.14f, 0.7f, whole ? 9 : 5), true);
        if (whole) yield return new(new(0, Deck + 2.8f, 1.6f), up, new(0.22f, 5.6f, 0.22f), true);
    }

    /// <summary>Where a boat lies at one of its landings, with its bow this way.</summary>
    public static (Vector3 At, float Yaw) Berth(BoatLanding at, SeedLand land) { var (x, z) = at.Berth; var here = land.Here(x, z); return (new(here.X, land.Sea, here.Y), Out(at) + MathF.PI / 2); }

    /// <summary>The wrecks in the lair's ring, on their side.</summary>
    public static IEnumerable<(Vector3 At, Vector3 Turn)> Wrecks(SeedLand land)
    {
        var earth = land.Earth; if (earth.LairWrecks.Count == 0) yield break; var lair = earth.Places.First(p => p.Id == earth.Boats[^1].To); var mid = land.Here(lair.X, lair.Z);
        foreach (var w in earth.LairWrecks) { var at = land.Here(w.X, w.Z); yield return (new(at.X, land.Up(-0.9f), at.Y), new(0.10f, MathF.Atan2(at.X - mid.X, at.Y - mid.Y) + MathF.PI / 2, 0.32f)); }
    }

    /// <summary>All of it that stops somebody. A boat lies at both ends of its way, because everybody sees it where they are.</summary>
    public static IEnumerable<(Hull Hull, Matrix4x4 Stands)> Raise(SeedLand land, TownKit kit)
    {
        foreach (var way in land.Earth.Boats) foreach (var at in new[] { way.A, way.B })
            {
                foreach (var b in Jetty(at, land)) yield return (Board.Cube, b.Stands); foreach (var p in kit.Parts(TownPlan.Lamp, Lamp(at, land), 0)) yield return p;
                var (lies, yaw) = Berth(at, land); var there = Matrix4x4.CreateRotationY(yaw) * Matrix4x4.CreateTranslation(lies); foreach (var b in Boat(true)) yield return (Board.Cube, b.Stands * there);
            }
        foreach (var (at, turn) in Wrecks(land)) { var there = Matrix4x4.CreateRotationZ(turn.Z) * Matrix4x4.CreateRotationX(turn.X) * Matrix4x4.CreateRotationY(turn.Y) * Matrix4x4.CreateTranslation(at); foreach (var b in Boat(false)) yield return (Board.Cube, b.Stands * there); }
    }
}
