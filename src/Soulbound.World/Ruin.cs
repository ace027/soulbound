using System.Numerics;

namespace Soulbound.World;

/// <summary>
/// The rooms of the wild dungeon under the old ruin, for the game and for a server: five of them around a living core, the halls between, and who lives where. Its shape comes from art/town.py. Room 1 is the middle, and every way leads through it.
/// </summary>
/// <param name="at">The middle of its entrance.</param>
public sealed class Ruin(Vector3 at) : IDen
{
    private readonly record struct Plan(float Left, float Near, float Right, float Far)
    {
        public Vector2 Clamp(Vector2 p) => new(Math.Clamp(p.X, Left, Right), Math.Clamp(p.Y, Near, Far));
        public Plan Grow(float by) => new(Left - by, Near - by, Right + by, Far + by);
        public bool Holds(Vector2 p) => p.X >= Left && p.Y >= Near && p.X < Right && p.Y < Far;
    }

    // Floor plans as (left, near, right, far) from the entrance, rooms first, then the halls between them.
    private static readonly Plan[] Rooms = [new(-8, 0, 8, 14), new(-10, 20, 10, 38), new(-32, 20, -16, 38), new(16, 22, 30, 36), new(-12, 44, 12, 68)];
    private static readonly (int From, int To, Vector2 Near, Vector2 Far)[] Halls = [(0, 1, new(0, 13.2f), new(0, 20.8f)), (1, 2, new(-9.2f, 29), new(-16.8f, 29)), (1, 3, new(9.2f, 29), new(16.8f, 29)), (1, 4, new(0, 37.2f), new(0, 44.8f))];
    /// <summary>Where the lamps hang, from the entrance.</summary>
    public static IReadOnlyList<Vector2> Lamps { get; } = [new(-3, 1.4f), new(3, 1.4f), new(-6.8f, 7.2f), new(6.8f, 7.2f), new(-8.8f, 24.4f), new(8.8f, 33.6f), new(-3.4f, 36.8f), new(3.4f, 36.8f), new(-18, 25), new(-24, 36.8f), new(24.4f, 25), new(24.4f, 33), new(-5, 45.2f), new(5, 45.2f), new(-5, 66.6f), new(5, 66.6f)];
    public const float LampsHang = 2.5f, LampReach = 8.5f, CoreShines = 3.2f, CoreReach = 15;
    /// <summary>The last room, with the core in it, and the middle of that core.</summary>
    public const int Last = 4;
    public static Vector2 Heart { get; } = new(0, 56);
    /// <summary>The floor of the chest's room lies a little higher.</summary>
    private const float Raised = 0.24f;
    public static Vector3 ChestAt { get; } = new(27.2f, Raised, 27);

    /// <summary>Who lives where: the kind, the place and the way it faces, in degrees.</summary>
    public static IReadOnlyList<(Kind Kind, int Room, Vector3 At, float Yaw)> Dwellers { get; } =
    [
        In(Kind.Raider, 0, -2.6f, 11.8f, 180), In(Kind.Raider, 0, 2.4f, 12.4f, 190), In(Kind.Bandit, 1, -4.5f, 30.5f, 170), In(Kind.Bandit, 1, 4.5f, 31.5f, 190), In(Kind.Boar, 2, -25, 26, 90), In(Kind.Boar, 2, -24.5f, 32.5f, 70),
        In(Kind.Mimic, 3, 27.2f, 31, -90), In(Kind.Wisps, 4, -6, 53, 150), In(Kind.Wisps, 4, 6, 57, 200), In(Kind.Guardian, 4, 0, 61, 180),
    ];
    private static (Kind, int, Vector3, float) In(Kind kind, int room, float x, float z, float yaw) => (kind, room, new(x, room == 3 ? Raised : 0, z), yaw);

    public int Count => Rooms.Length;
    public Vector3 At(float x, float z, float y = 0) => at + new Vector3(x, y, z);
    public Vector3 Landing => at + new Vector3(0, 0, 2.2f);
    public Vector3 Core => At(Heart.X, Heart.Y, 2.6f);
    public Vector3 Chest => at + ChestAt;
    /// <summary>A free place in the middle of a room.</summary>
    public Vector3 Middle(int room) { var r = Rooms[room]; return At((r.Left + r.Right) / 2, (r.Near + r.Far) / 2 - (room == Last ? 6 : 0)); }

    private Vector2 From(Vector3 p) => new(p.X - at.X, p.Z - at.Z);

    /// <summary>The room a point is in, or the nearer end of the hall it is in.</summary>
    public int Room(Vector3 p)
    {
        var here = From(p); var best = 0; var near = float.MaxValue;
        for (var i = 0; i < Rooms.Length; i++) { var gap = Vector2.Distance(here, Rooms[i].Clamp(here)); if (gap < near) { near = gap; best = i; } }
        return best;
    }

    /// <summary>The nearest point inside a room, this far from its walls.</summary>
    public Vector3 Inside(int room, Vector3 p, float margin) { var to = Rooms[room].Grow(-margin).Clamp(From(p)); return new(at.X + to.X, p.Y, at.Z + to.Y); }

    /// <summary>The nearest point where a body of this size fits between the walls.</summary>
    public Vector2 Fits(Vector2 to, float radius)
    {
        var here = to - new Vector2(at.X, at.Z); var best = here; var near = float.MaxValue;
        void Try(Vector2 p) { var gap = Vector2.DistanceSquared(here, p); if (gap < near) { near = gap; best = p; } }
        foreach (var r in Rooms) Try(r.Grow(-radius).Clamp(here));
        foreach (var h in Halls) { var way = h.Far - h.Near; var on = h.Near + way * Math.Clamp(Vector2.Dot(here - h.Near, way) / way.LengthSquared(), 0, 1); var off = here - on; var most = HallHalf - radius; Try(off.Length() <= most ? here : on + Vector2.Normalize(off) * most); }
        return near < 1e-8f ? to : best + new Vector2(at.X, at.Z);
    }
    private const float HallHalf = 1.9f;

    /// <summary>Whether a place on the map lies over or beside these rooms, for a land that keeps them apart from everything else.</summary>
    public bool Spans(float x, float z) => x > at.X - 40 && x < at.X + 38 && z > at.Z - 8 && z < at.Z + 76;
    public float Floor => at.Y;

    /// <summary>Whether a point is inside a room or a hall.</summary>
    public bool Holds(Vector3 p)
    {
        var here = From(p); return Array.Exists(Rooms, r => r.Grow(0.1f).Holds(here)) || Array.Exists(Halls, h => { var way = h.Far - h.Near; var t = Math.Clamp(Vector2.Dot(here - h.Near, way) / way.LengthSquared(), 0, 1); return Vector2.Distance(here, h.Near + way * t) < 2.2f; });
    }

    /// <summary>Where to walk next to get from one place to another through the halls.</summary>
    public Vector3 Way(Vector3 from, Vector3 to)
    {
        int a = Room(from), b = Room(to); if (a == b) return Around(from, to, a); var here = From(from);
        var next = a == 1 ? b : 1; var hall = Array.Find(Halls, h => h.From == a && h.To == next || h.To == a && h.From == next); var (near, far) = hall.From == a ? (hall.Near, hall.Far) : (hall.Far, hall.Near);
        // Line up with the opening first, then go through.
        var along = Vector2.Normalize(far - near); var off = here - near; var aside = Math.Abs(off.X * along.Y - off.Y * along.X);
        var goal = aside > 1.1f && Vector2.Dot(off, along) < -0.2f ? near - along * 1.0f : far;
        return goal == far || Vector2.Distance(here, goal) < 0.7f ? At(far.X, far.Y) with { Y = from.Y } : Around(from, At(goal.X, goal.Y), a);
    }

    /// <summary>Step around the core's stand when it is between two places in the last room.</summary>
    private Vector3 Around(Vector3 from, Vector3 to, int room)
    {
        if (room != Last) return to;
        var c = At(Heart.X, Heart.Y); var a = new Vector2(from.X - c.X, from.Z - c.Z); var b = new Vector2(to.X - c.X, to.Z - c.Z); var way = b - a; if (way.LengthSquared() < 0.01f) return to;
        var t = Math.Clamp(Vector2.Dot(-a, way) / way.LengthSquared(), 0, 1); var close = a + way * t; if (close.Length() > 1.9f || b.Length() < 2.4f) return to;
        var side = close.Length() < 0.05f ? Vector2.Normalize(new Vector2(-way.Y, way.X)) : Vector2.Normalize(close); return new Vector3(c.X + side.X * 3.2f, to.Y, c.Z + side.Y * 3.2f);
    }

    /// <summary>Between the lamps it is dim, and more so once the core is gone and they burn low.</summary>
    /// <param name="power">How much light the core still gives, 0 to 1.</param>
    public bool Dim(Vector3 p, float power)
    {
        var lamps = LampReach * (0.4f + 0.4f * power); foreach (var l in Lamps) if (Vector3.Distance(At(l.X, l.Y, LampsHang), p) < lamps) return false; return Vector3.Distance(At(Heart.X, Heart.Y, CoreShines), p) > CoreReach * 0.7f * power;
    }
}
