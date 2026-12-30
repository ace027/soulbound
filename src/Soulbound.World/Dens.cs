using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.World;

/// <summary>
/// The rooms behind a door of the seed, as a place in space: a dungeon, a cave or a way down. <see cref="DungeonPlan"/> says where they are, seen from the entrance. This says where the entrance itself lies, and has the walls.
/// </summary>
public sealed partial class DenGround : IDen
{
    public const float High = 4.8f, CoreHigh = 7.5f, HallHigh = 3.4f, Thick = 0.6f, Half = (float)DenHall.Width / 2;
    /// <summary>The stand of a core, and how high above the floor the core floats.</summary>
    public const float StandRadius = 1.4f, StandHigh = 1.1f, CoreFloats = 2.6f;
    /// <summary>How far a hall reaches into the rooms at its ends, for whoever walks from one into the other.</summary>
    private const float Into = 1.2f;

    public DungeonPlan Plan { get; }
    /// <summary>The middle of the first room, on its floor.</summary>
    public Vector3 Origin { get; }

    public DenGround(DungeonPlan plan, Vector3 origin) { Plan = plan; Origin = origin; }

    public Vector3 At(double x, double z, double down, float up = 0) => Origin + new Vector3((float)x, up - (float)down, (float)z);
    public Vector3 Middle(int room) { var r = Plan.Rooms[room]; return At(r.X, r.Z, r.Down); }
    public (double X, double Z) Spot(Vector3 p) => (p.X - Origin.X, p.Z - Origin.Z);

    /// <summary>In front of the way out.</summary>
    public Vector3 Landing => Middle(0) - new Vector3(0, 0, (float)Plan.Rooms[0].Deep / 2 - 2.2f);
    /// <summary>The far end of a way down, which leads out as well.</summary>
    public Vector3? FarEnd => Plan.Tunnel ? Middle(Plan.Rooms.Count - 1) + new Vector3(0, 0, (float)Plan.Rooms[^1].Deep / 2 - 2.2f) : null;
    public Vector3? Shrine => Plan.Rooms.FirstOrDefault(r => r.Kind == DenRoomKind.Shrine) is { } r ? At(r.X - r.Wide / 2 + 2.4, r.Z + r.Deep / 2 - 2.4, r.Down) : null;
    /// <summary>The shrines below are smaller than those of the towns.</summary>
    public const float ShrineSize = 0.8f;
    public Vector3? Chest => Plan.Treasury is { } r ? At(r.X - 2.4, r.Z + 2, r.Down) : null;
    /// <summary>The core itself, in the air above its stand.</summary>
    public Vector3? Core => Plan.CoreRoom is { } r ? At(r.X, r.Z, r.Down, CoreFloats) : null;
    /// <summary>What grows in here, under names of their own.</summary>
    public IEnumerable<(string Key, string Material, Vector3 At)> Finds => Plan.Finds.Select((f, i) => ($"{Plan.Id}/{i}", f.Material, At(f.X, f.Z, Plan.Rooms[f.Room].Down)));

    // ---- who lives here ------------------------------------------------------------------------

    /// <summary>One who lives here, and the room it belongs to.</summary>
    public readonly record struct Dweller(Kind Kind, int Room, int Level, Vector3 At, float Yaw);

    /// <summary>Everybody in their place. They look at the opening one comes in through.</summary>
    public IEnumerable<Dweller> Dwellers(ContentSet c)
    {
        foreach (var g in Plan.Groups)
        {
            var room = Plan.Rooms[g.Room]; var kind = KindOf(c, g.Creature, Plan.Aspect ?? ""); if (room.Kind == DenRoomKind.Core && !Alike(c, g.Creature)) kind = kind with { KeepsRoom = true, Roams = 0 };
            var yaw = MathF.PI; if (room.Before >= 0) { var h = Plan.Between(room.Before, room.Number); yaw = MathF.Atan2((float)(h.BX - room.X), (float)(h.BZ - room.Z)); }
            foreach (var (x, z) in g.Spots) yield return new(kind, g.Room, g.Level, At(x, z, room.Down), yaw);
        }
    }

    /// <summary>The kinds that every dungeon has.</summary>
    private static bool Alike(ContentSet c, string id) { var rules = c.Areas.Rules.Dungeon; return id == rules.Warden || id == rules.Mimic || id == rules.DoorKeeper; }
    /// <summary>How a creature is that lives in a den.</summary>
    /// <param name="aspect">Of the core, for whoever guards it.</param>
    public static Kind KindOf(ContentSet c, string id, string aspect) => id == c.Areas.Rules.Dungeon.Warden ? Kind.Warden(aspect) : Alike(c, id) ? Kind.Of(id) : Kind.InTheWild(id);

    // ---- light -----------------------------------------------------------------------------------

    public bool Cave => Plan.Core is null;
    /// <summary>A lamp for each room: where it hangs, and how far it reaches.</summary>
    public IEnumerable<(Vector3 At, float Reach)> Lamps => Plan.Rooms.Select(r => (At(r.X, r.Z, r.Down, r.Kind == DenRoomKind.Core ? 5.2f : 3.3f), (float)Math.Max(r.Wide, r.Deep) * (Cave ? 0.6f : 0.75f)));
    /// <summary>How far the core shines, and how high above it its light hangs.</summary>
    public const float CoreShines = 17, CoreLight = 0.6f;

    /// <summary>Between the lamps it is dim, more so once the core is gone, and in a cave everywhere.</summary>
    /// <param name="power">How much light the core still gives, 0 to 1.</param>
    /// <param name="dark">The core is broken, so its aspect does nothing to the rooms any more.</param>
    public bool Dim(Vector3 at, float power, bool dark = false)
    {
        if (Cave) return true; var sight = dark ? null : SightAt(at); if (sight == DenSight.Unlit) return true; if (sight == DenSight.Bright) return false; foreach (var (lamp, reach) in Lamps) if (Vector3.Distance(lamp, at) < reach * (0.4f + 0.4f * power)) return false;
        return Core is not { } core || Vector3.Distance(core + new Vector3(0, CoreLight, 0), at) > CoreShines * 0.7f * power;
    }

    // ---- finding the way ---------------------------------------------------------------------

    public int Room(Vector3 p) { var (x, z) = Spot(p); return Plan.RoomAt(x, z); }
    public bool Holds(Vector3 p) { var (x, z) = Spot(p); return Plan.Holds(x, z); }
    public Vector3 Inside(int room, Vector3 p, float margin)
    {
        var r = Plan.Rooms[room]; var (x, z) = Spot(p); double w = Math.Max(0, r.Wide / 2 - margin), d = Math.Max(0, r.Deep / 2 - margin); return new(Origin.X + (float)Math.Clamp(x, r.X - w, r.X + w), p.Y, Origin.Z + (float)Math.Clamp(z, r.Z - d, r.Z + d));
    }
    public Vector3 Way(Vector3 from, Vector3 to) { var (ax, az) = Spot(from); var (bx, bz) = Spot(to); var (x, z) = Plan.Way(ax, az, bx, bz); return new(Origin.X + (float)x, from.Y, Origin.Z + (float)z); }

    /// <summary>The floor under a place on the map.</summary>
    public float Floor(float x, float z) => Origin.Y - (float)Plan.Down(x - Origin.X, z - Origin.Z);

    private Solids.Trunk[]? _posts;
    /// <summary>The nearest point where a body of this size fits between the walls.</summary>
    public Vector2 Fits(Vector2 to, float radius)
    {
        double x = to.X - Origin.X, z = to.Y - Origin.Z; double bestX = x, bestZ = z, near = double.MaxValue;
        void Try(double tx, double tz) { var gap = (tx - x) * (tx - x) + (tz - z) * (tz - z); if (gap < near) (near, bestX, bestZ) = (gap, tx, tz); }
        foreach (var r in Plan.Rooms) { double w = r.Wide / 2 - radius, d = r.Deep / 2 - radius; Try(Math.Clamp(x, r.X - w, r.X + w), Math.Clamp(z, r.Z - d, r.Z + d)); }
        foreach (var h in Plan.Halls)
        {
            double l = h.Length, vx = (h.BX - h.AX) / l, vz = (h.BZ - h.AZ) / l, along = Math.Clamp((x - h.AX) * vx + (z - h.AZ) * vz, -Into, l + Into), aside = Math.Clamp((x - h.AX) * vz - (z - h.AZ) * vx, radius - Half, Half - radius); Try(h.AX + vx * along + vz * aside, h.AZ + vz * along - vx * aside);
        }
        foreach (var post in _posts ??= [.. Posts()]) { double px = post.Foot.X - Origin.X, pz = post.Foot.Z - Origin.Z, dx = bestX - px, dz = bestZ - pz, off = Math.Sqrt(dx * dx + dz * dz), least = post.Radius + radius; if (off < least) { if (off < 1e-4) (dx, dz, off) = (0, -1, 1); (near, bestX, bestZ) = (1, px + dx / off * least, pz + dz / off * least); } }
        return near < 1e-8 ? to : new((float)(Origin.X + bestX), (float)(Origin.Z + bestZ));
    }

    // ---- the walls -----------------------------------------------------------------------------

    /// <summary>A box somewhere, turned.</summary>
    /// <param name="At">Its middle, seen from the entrance.</param>
    public readonly record struct Block(bool Floor, Vector3 At, Vector3 Size, Quaternion Turn);

    /// <summary>Floors, walls and ceilings are boxes.</summary>
    public IEnumerable<Block> Blocks()
    {
        static Block Straight(bool floor, Vector3 at, Vector3 size) => new(floor, at, size, Quaternion.Identity);
        foreach (var r in Plan.Rooms)
        {
            float x = (float)r.X, z = (float)r.Z, y = -(float)r.Down, w = (float)r.Wide, d = (float)r.Deep, high = r.Kind == DenRoomKind.Core ? CoreHigh : High;
            yield return Straight(true, new(x, y - Thick / 2, z), new(w + 2 * Thick, Thick, d + 2 * Thick)); yield return Straight(false, new(x, y + high + Thick / 2, z), new(w + 2 * Thick, Thick, d + 2 * Thick));
            foreach (var side in (Vector3[])[-Vector3.UnitX, Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitZ])
            {
                var along = side.X != 0 ? Vector3.UnitZ : Vector3.UnitX; var deep = side.X != 0 ? w : d; var wide = side.X != 0 ? d : w; var mid = new Vector3(x, y, z) + side * (deep / 2 + Thick / 2); var door = mid - side * Thick / 2;
                Vector3 Size(float length, float tall) => along * length + Vector3.UnitY * tall + Vector3.Abs(side) * Thick;
                var open = Plan.Halls.Any(h => h.From == r.Number && Near(h.AX, h.AZ) || h.To == r.Number && Near(h.BX, h.BZ)); bool Near(double hx, double hz) => Math.Abs(hx - door.X) < 0.1 && Math.Abs(hz - door.Z) < 0.1;
                if (!open) { yield return Straight(false, mid + Vector3.UnitY * high / 2, Size(wide + 2 * Thick, high)); continue; }
                var rest = wide / 2 + Thick - Half; foreach (var s in (int[])[-1, 1]) yield return Straight(false, mid + Vector3.UnitY * high / 2 + along * s * (Half + rest / 2), Size(rest, high)); yield return Straight(false, mid + Vector3.UnitY * (HallHigh + high) / 2, Size(2 * Half, high - HallHigh));
            }
        }
        foreach (var h in Plan.Halls)
        {
            Vector3 a = new((float)h.AX, -(float)h.DownA, (float)h.AZ), b = new((float)h.BX, -(float)h.DownB, (float)h.BZ); var way = b - a; var ahead = Vector3.Normalize(way); var flat = Vector3.Normalize(way with { Y = 0 }); var right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, ahead)); var up = Vector3.Cross(ahead, right);
            var turn = Quaternion.CreateFromRotationMatrix(new(right.X, right.Y, right.Z, 0, up.X, up.Y, up.Z, 0, ahead.X, ahead.Y, ahead.Z, 0, 0, 0, 0, 1)); var mid = (a + b) / 2; var fall = Math.Abs(way.Y);
            yield return new(true, mid - up * Thick / 2, new(2 * Half, Thick, way.Length()), turn); yield return new(false, mid + up * (HallHigh * up.Y + Thick / 2), new(2 * Half + 2 * Thick, Thick, way.Length() + fall * 0.4f), turn);
            var side = new Vector3(flat.Z, 0, -flat.X); foreach (var s in (int[])[-1, 1]) yield return Straight(false, mid + side * s * (Half + Thick / 2) + Vector3.UnitY * HallHigh / 2, Vector3.Abs(side) * Thick + Vector3.UnitY * (HallHigh + fall + 2 * Thick) + Vector3.Abs(flat) * Vector3.Dot(way, flat));
        }
    }

    private static readonly Hull Cube = Box();
    /// <summary>A box of one meter. Seen from outside, the corners of its faces run clockwise.</summary>
    private static Hull Box()
    {
        var points = new Vector3[8]; for (var i = 0; i < 8; i++) points[i] = new((i & 1) - 0.5f, (i >> 1 & 1) - 0.5f, (i >> 2 & 1) - 0.5f); var corners = new List<int>();
        foreach (var n in (Vector3[])[Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ])
        {
            var u = n.Y != 0 ? Vector3.UnitX : Vector3.UnitY; var v = Vector3.Cross(n, u); int P(int a, int b) => Array.FindIndex(points, p => Vector3.Distance(p, (n + u * a + v * b) / 2) < 0.01f);
            corners.AddRange([P(-1, -1), P(1, 1), P(1, -1), P(-1, -1), P(-1, 1), P(1, 1)]);
        }
        return new(points, [.. corners]);
    }

    /// <summary>Everything in here that stops somebody, with the floors.</summary>
    /// <param name="more">What else stands in it: its chest and its shrine.</param>
    public Solids Solid(IEnumerable<(Hull Hull, Matrix4x4 Stands)>? more = null)
    {
        var hulls = new List<Hull> { Cube }; var built = Blocks().Select(b => new Solids.Built(0, Matrix4x4.CreateScale(b.Size) * Matrix4x4.CreateFromQuaternion(b.Turn) * Matrix4x4.CreateTranslation(b.At + Origin))).ToList();
        foreach (var (hull, stands) in more ?? []) { built.Add(new(hulls.Count, stands)); hulls.Add(hull); }
        return new(hulls, built, [.. Posts()], []);
    }
}

/// <summary>A door of the seed's dungeons and caves, or one end of a way down, up in the land.</summary>
/// <param name="At">In space, on the ground.</param>
/// <param name="Front">Where one stands before it.</param>
/// <param name="Yaw">Facing away from it.</param>
public sealed record DenDoor(WorldPlace Place, Vector3 At, Vector3 Front, float Yaw)
{
    /// <summary>Within how many meters of the front somebody can use it.</summary>
    public const float Reach = 2.6f;
    public bool Dungeon => Ruined(Place);
    /// <summary>Nobody sees a ruin come out of the ground: it waits until everybody is this far away.</summary>
    public const float Unseen = 160;
    private static bool Ruined(WorldPlace p) => p.Kind is PlaceKind.Dungeon or PlaceKind.Knot;

    /// <summary>Every door of a world, those of cores that have yet to grow among them.</summary>
    /// <param name="height">The bare ground at a place of the game.</param>
    public static List<DenDoor> Of(SeedLand land, Func<float, float, float> height)
    {
        var all = new List<DenDoor>();
        foreach (var p in land.Earth.Places.Where(DungeonPlan.HasDoor))
        {
            var (fx, fz) = DungeonPlan.Faces(land.Earth, p); var at = land.Here(p.X, p.Z); var front = at + new Vector2((float)fx, (float)fz) * (Ruined(p) ? -2.4f : 2.2f);   // the ruin's door stands at its far end, and one walks between the columns to it
            all.Add(new(p, new(at.X, height(at.X, at.Y), at.Y), new(front.X, height(front.X, front.Y) + (Ruined(p) ? 0.4f : 0), front.Y), MathF.Atan2((float)fx, (float)fz)));
        }
        return all;
    }

    /// <summary>The boulders around the mouth of a cave: where they lie, seen from it with the way out along +Z, and how big they are.</summary>
    public static IReadOnlyList<(Vector3 At, float Radius)> Boulders { get; } = [(new(-2.3f, 0.8f, 0.4f), 1.7f), (new(2.3f, 0.8f, 0.4f), 1.7f), (new(0, 3.3f, 0.2f), 1.7f), (new(-1.3f, 2.4f, -0.4f), 1.7f), (new(1.3f, 2.4f, -0.4f), 1.7f), (new(0, 1.2f, -2.2f), 2.6f)];
    /// <summary>How much of a boulder stops somebody. Its looks are a little flatter than a ball.</summary>
    public const float Firm = 0.92f;
    /// <summary>The old ruin's stones stand this much above the ground, and the boulders on the lowest ground within this far.</summary>
    public const float RuinSits = 0.05f, MouthReach = 3;
}

/// <summary>
/// All that lies behind the doors of a world, in the order of its places. In a world with others each has a place of its own far beside the land, so that whoever only looks at the map never takes somebody down there for somebody above. A server and every game know where from the seed alone.
/// </summary>
public sealed class Dens
{
    private const float West = -21000, Across = 500, Along = 800, Before = 100, Deep = -700;
    private const int Columns = 8;
    private readonly DungeonPlan?[] _plans; private readonly DenGround?[] _grounds; private readonly Solids?[] _solids;
    private readonly WorldPlace[] _places; private readonly Dictionary<string, int> _numbers = [];
    private readonly ContentSet _content; private readonly WorldGround _earth; private readonly Func<DenGround, IEnumerable<(Hull, Matrix4x4)>>? _stands;

    /// <param name="height">The bare ground at a place of the game.</param>
    /// <param name="stands">What else is solid in one, its chest and its shrine, if the shapes are known here.</param>
    public Dens(ContentSet content, SeedLand land, Func<float, float, float> height, Func<DenGround, IEnumerable<(Hull, Matrix4x4)>>? stands = null)
    {
        _content = content; _earth = land.Earth; _stands = stands; Doors = DenDoor.Of(land, height); var all = new List<WorldPlace>();
        foreach (var d in Doors) if (!IsFoot(d)) { _numbers[d.Place.Id] = all.Count; all.Add(d.Place); }
        foreach (var d in Doors) if (IsFoot(d)) _numbers[d.Place.Id] = _numbers[DungeonPlan.OtherEnd(_earth, d.Place).Id];
        _places = [.. all]; _plans = new DungeonPlan?[all.Count]; _grounds = new DenGround?[all.Count]; _solids = new Solids?[all.Count];
    }

    public IReadOnlyList<DenDoor> Doors { get; }
    public int Count => _places.Length;
    public WorldPlace Place(int den) => _places[den];
    /// <summary>The lower end of a way down.</summary>
    public bool IsFoot(DenDoor d) => d.Place.Kind == PlaceKind.CaveMouth && _earth.IsDeep(d.Place.Z);
    /// <summary>Which one lies behind a door. Both ends of a way down lead into the same.</summary>
    public int Behind(DenDoor door) => Behind(door.Place.Id);
    public int Behind(string place) => _numbers[place];
    /// <summary>Its door, or the one at the far end.</summary>
    public DenDoor Door(int den, bool far = false) => Doors.First(d => Behind(d) == den && IsFoot(d) == far);
    public DungeonPlan Plan(int den) => _plans[den] ??= DungeonPlan.Of(_content, _earth, _places[den]);
    /// <summary>One of them, where it lies beside the land.</summary>
    public DenGround this[int den] => _grounds[den] ??= new(Plan(den), new(West - Across * (den % Columns), Deep, Along * (den / Columns)));
    public Solids Solid(int den) => _solids[den] ??= this[den].Solid(_stands?.Invoke(this[den]));

    /// <summary>Whether a place on the map is so far beside the land that it can only be below.</summary>
    public static bool Beside(float x) => x < West + Across / 2;
    /// <summary>Which of them has this place on the map, or -1.</summary>
    public int At(float x, float z)
    {
        if (!Beside(x)) return -1; var column = (int)MathF.Round((West - x) / Across); var row = (int)MathF.Floor((z + Before) / Along); var den = row * Columns + column; return column < Columns && row >= 0 && den < Count ? den : -1;
    }
}
