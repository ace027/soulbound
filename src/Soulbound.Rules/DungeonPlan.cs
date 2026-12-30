namespace Soulbound.Rules;

/// <summary>How the dungeons of a seed are laid out, in data/areas.json.</summary>
public sealed class DungeonRules
{
    /// <summary>How many rooms each floor has, by the core.</summary>
    public Dictionary<string, int[]> Floors { get; set; } = new();
    /// <summary>The aether of the core's aspect inside, times that of the land, and the most it can be. Its opposite has the inverse.</summary>
    public double Density { get; set; }
    public double DensityAtMost { get; set; }
    /// <summary>Who guards a Crystal or Heart core, who holds the door of the last floor, and who waits by the treasure.</summary>
    public string Warden { get; set; } = "";
    public string DoorKeeper { get; set; } = "";
    public string Mimic { get; set; } = "";
}

public enum DenRoomKind { Entrance, Chamber, Hall, Ambush, Shrine, Treasury, Guard, Core }

/// <summary>A room of a dungeon or a cave. Its middle is in meters from the entrance, with the way in along +Z. Its floor lies lower on each floor.</summary>
/// <param name="Before">The room one comes from, or -1.</param>
/// <param name="Depth">How far in it is, from 0 at the entrance to 1 at the core.</param>
public sealed record DenRoom(int Number, DenRoomKind Kind, int Floor, int Before, double X, double Z, double Wide, double Deep, double Down, double Depth)
{
    public bool Holds(double x, double z, double margin = 0) => Math.Abs(x - X) <= Wide / 2 - margin && Math.Abs(z - Z) <= Deep / 2 - margin;
    internal double Gap(double x, double z) { double a = Math.Max(0, Math.Abs(x - X) - Wide / 2), b = Math.Max(0, Math.Abs(z - Z) - Deep / 2); return Math.Sqrt(a * a + b * b); }
}

/// <summary>The straight way from one room into the next. Between two floors it leads down.</summary>
public sealed record DenHall(int From, int To, double AX, double AZ, double BX, double BZ, double DownA, double DownB)
{
    public const double Width = 3.6;
    public double Length => Math.Sqrt((BX - AX) * (BX - AX) + (BZ - AZ) * (BZ - AZ));
    /// <summary>How far along it a spot is, from 0 to 1, and how far beside its middle.</summary>
    public (double Along, double Aside) At(double x, double z) { double l = Length, vx = (BX - AX) / l, vz = (BZ - AZ) / l; return (((x - AX) * vx + (z - AZ) * vz) / l, Math.Abs((x - AX) * vz - (z - AZ) * vx)); }
}

/// <summary>Creatures of one kind in a room.</summary>
public sealed record DenGroup(int Room, string Creature, int Level, IReadOnlyList<(double X, double Z)> Spots);

/// <summary>
/// The dungeon of a land, a cave behind its mouth, or a way down to the Underdeep: rooms, the halls between them, who is in them and what they hold. It follows from the seed alone.
/// The rooms lie on a grid and never touch. One way leads from the entrance to the core, and some rooms lie beside it, so there is only ever one way from one room to another.
/// </summary>
public sealed class DungeonPlan
{
    private const double Cell = 30, Fall = 6;

    private readonly ulong _seed; private readonly long _place;
    private readonly List<DenRoom> _rooms = []; private readonly List<DenHall> _halls = []; private readonly List<DenGroup> _groups = []; private readonly List<(int Room, string Material, double X, double Z)> _finds = [];

    /// <summary>The area of the dungeon, or the cave's own id.</summary>
    public string Id { get; }
    /// <summary>"shard", "crystal" or "heart", or null in a cave.</summary>
    public string? Core { get; }
    /// <summary>The aspect that is dense inside, or null in a cave.</summary>
    public string? Aspect { get; }
    public IReadOnlyList<DenRoom> Rooms => _rooms;
    public IReadOnlyList<DenHall> Halls => _halls;
    public IReadOnlyList<DenGroup> Groups => _groups;
    public IReadOnlyList<(int Room, string Material, double X, double Z)> Finds => _finds;
    public DenRoom? CoreRoom => Core is null ? null : _rooms.Find(r => r.Kind == DenRoomKind.Core);
    public DenRoom? Treasury => _rooms.Find(r => r.Kind == DenRoomKind.Treasury);
    public (int Least, int Most) Levels => (_groups.Min(g => g.Level), _groups.Max(g => g.Level));

    /// <summary>The land's own dungeon, or one that grew elsewhere in it.</summary>
    public DungeonPlan(ContentSet c, WorldGround ground, WorldPlace place)
    {
        _seed = ground.World.Facts.Seed; _place = Number(place); Id = place.Id; var area = Areas.Of(c, place.Land, AreaKind.Dungeon); Core = Areas.CoreOf(c, place); var rules = c.Areas.Rules.Dungeon;
        Aspect = area.Land.Rich[(int)(Draw("den.aspect", 0) * area.Land.Rich.Length)]; Build(rules.Floors[Core]); var living = Areas.Lairs(c, place);
        foreach (var room in _rooms)
        {
            if (room.Kind is DenRoomKind.Entrance or DenRoomKind.Shrine) continue; var warden = Core != "shard" && (Core == "crystal" ? room.Kind == DenRoomKind.Core : room.Number == CoreRoom!.Before);
            var who = room.Kind == DenRoomKind.Treasury ? One(rules.Mimic) : room.Kind == DenRoomKind.Guard ? One(rules.DoorKeeper) : warden ? new Dweller(c.Creatures[rules.Warden], living[0].Highest, living[0].Highest) : null;
            if (who is not null) { Put(room, who, 1); continue; }
            // At a Heart, the strongest kind of the land stands before the core itself.
            var kinds = room.Kind == DenRoomKind.Core && Core == "heart" ? living.Where(d => d.Creature.Tier == "champion").ToList() is { Count: > 0 } mighty ? mighty : [living[^1]] : living.Where(d => d.Creature.Tier != "champion" || Core == "heart").ToList();
            var chosen = Pick(c, kinds, Draw("den.kind", room.Number)); Put(room, chosen, WorldLife.HowMany(c, chosen.Creature, Draw("den.count", room.Number)));
        }
        Grow([.. Areas.Growing(c, area).Where(g => !g.OneSpot && g.What.Gather != "fish").Select(g => g.What.Id)]);   // what is there only once has its spot in the land above
        Dweller One(string id) => new(c.Creatures[id], living[0].Lowest, living[0].Highest);
    }

    /// <summary>The cave behind a mouth: a few chambers in a row, with somebody of the land in the last.</summary>
    public DungeonPlan(ContentSet c, WorldGround ground, WorldPlace mouth, int chambers)
    {
        _seed = ground.World.Facts.Seed; _place = Number(mouth); Id = mouth.Id;
        for (var i = 0; i < chambers; i++) Room(DenRoomKind.Chamber, 0, i - 1, 0, i, chambers == 1 ? 1 : i / (chambers - 1.0));
        var works = Areas.Of(c, mouth.Land, AreaKind.Works); var who = Pick(c, Areas.Living(c, works).ToList(), Draw("den.kind", 0)); Put(_rooms[^1], who, WorldLife.HowMany(c, who.Creature, Draw("den.count", 0)));
        var stone = Areas.Growing(c, works).Select(g => g.What).Where(m => m.Gather == "ore").Select(m => m.Id).ToList(); if (stone.Count > 0) Grow([stone[(int)(Draw("den.find", 99) * stone.Count)]]);
    }

    /// <summary>A way down to the Underdeep: a row of small chambers, each lower than the last. Nobody lives in it. It is the same from both ends.</summary>
    private DungeonPlan(WorldGround ground, WorldPlace mouth)
    {
        _seed = ground.World.Facts.Seed; _place = Number(mouth); Id = mouth.Id; Tunnel = true; for (var i = 0; i < TunnelRooms; i++) Room(DenRoomKind.Ambush, 0, i - 1, 0, i, i / (TunnelRooms - 1.0), i * TunnelFall);
    }
    private const int TunnelRooms = 7; private const double TunnelFall = 3;   // about 190 m, and 18 of them down

    /// <summary>It only leads from the land to the Underdeep. The first room lies behind the mouth, the last behind the door below.</summary>
    public bool Tunnel { get; }
    /// <summary>How long the way through it is, in meters.</summary>
    public double Length => _rooms[^1].Z + _rooms[^1].Deep / 2 + _rooms[0].Deep / 2;

    /// <summary>Whether somebody lives behind the door of a place.</summary>
    public static bool Under(WorldPlace p) => p.Kind is PlaceKind.Dungeon or PlaceKind.Knot or PlaceKind.Caves;
    /// <summary>Whether there is a door at all, in a knot only once a core has grown there (<see cref="Cores.Stands"/>): also the ways down to the Underdeep have one, at each end.</summary>
    public static bool HasDoor(WorldPlace p) => Under(p) || p.Kind == PlaceKind.CaveMouth;
    /// <summary>The other end of a way down.</summary>
    public static WorldPlace OtherEnd(WorldGround g, WorldPlace p) { var up = p.Id.StartsWith(WorldGround.Foot, StringComparison.Ordinal); var id = up ? WorldGround.Mouth + p.Id[WorldGround.Foot.Length..] : WorldGround.Foot + p.Id[WorldGround.Mouth.Length..]; return g.Places.First(q => q.Id == id); }
    /// <summary>What lies behind the door of a dungeon, a cave or a way down.</summary>
    public static DungeonPlan Of(ContentSet c, WorldGround g, WorldPlace p) => p.Kind == PlaceKind.CaveMouth ? new(g, g.IsDeep(p.Z) ? OtherEnd(g, p) : p) : p.Kind is PlaceKind.Dungeon or PlaceKind.Knot ? new(c, g, p) : new(c, g, p, g.World.Caves[int.Parse(p.Id.AsSpan(p.Id.IndexOf('.') + 1), System.Globalization.CultureInfo.InvariantCulture) - 1].Caves);

    private static long Number(WorldPlace p) => (long)(p.X * 7) * 100_000 + (long)(p.Z * 7);
    private double Draw(string what, int n) => SeedDraw.Share(_seed, what, _place * 1000 + n);

    // ---- the rooms ----------------------------------------------------------------

    /// <summary>Each floor is a walk over the grid that never turns back, with side rooms. The way down leaves from its farthest row.</summary>
    private void Build(int[] floors)
    {
        var all = floors.Sum(); int column = 0, row = 0, turns = 0, before = -1, made = 0; double main = 0; var length = 0;
        // How long the main way is decides how strong everybody is, so the walk is worked out first.
        var kinds = new List<(DenRoomKind Kind, int Floor, bool Side)>();
        for (var f = 0; f < floors.Length; f++)
        {
            var last = f == floors.Length - 1; var side = last ? 1 : floors[f] > 3 && Draw("den.side", f) < .6 ? 1 : 0; var n = floors[f] - side;
            for (var i = 0; i < n; i++)
            {
                var kind = last && i == n - 1 ? DenRoomKind.Core : f == 0 && i == 0 ? DenRoomKind.Entrance : i == 0 && (last || f % 2 == 1) ? DenRoomKind.Shrine : f == floors.Length - 2 && i == n - 1 ? DenRoomKind.Guard : Plain(made); kinds.Add((kind, f, false)); made++; length++;
                // The treasury lies beside the room before the core, any other side room beside a room in the middle of its floor.
                if (side == 1 && i == Math.Max(0, n - 2)) { kinds.Add((last ? DenRoomKind.Treasury : Plain(made), f, true)); made++; }
            }
        }
        if (made != all) throw new InvalidOperationException($"{Id}: {made} rooms in place of {all}.");
        var taken = new HashSet<(int, int)>(); var floor = 0;
        for (var i = 0; i < kinds.Count; i++)
        {
            var (kind, f, side) = kinds[i];
            if (side) { var at = Free(column, row, i, false); taken.Add(at); Room(kind, f, before, at.Column, at.Row, main / (length - 1)); continue; }
            if (i > 0) { if (f != floor) { floor = f; row += 2; } else (column, row) = Free(column, row, i, true); main++; }
            taken.Add((column, row)); var from = before; before = _rooms.Count; Room(kind, f, from, column, row, main / (length - 1));
        }
        (int Column, int Row) Free(int c, int r, int n, bool way)
        {
            // Sideways or onward. A side room keeps off the cell that the way needs next, and a floor's last room lies in its farthest row by itself.
            List<(int Column, int Row)> open = [.. new[] { (Column: c - 1, Row: r), (Column: c + 1, Row: r), (Column: c, Row: r + 1) }.Where(s => !taken.Contains(s) && Math.Abs(s.Column) <= (way ? 2 : 3) && (way || s.Row == r))]; turns++; return open[(int)(Draw("den.turn", turns) * open.Count)];
        }
        DenRoomKind Plain(int n) => (int)(Draw("den.room", n) * 3) switch { 0 => DenRoomKind.Chamber, 1 => DenRoomKind.Hall, _ => DenRoomKind.Ambush };
    }

    private void Room(DenRoomKind kind, int floor, int before, int column, int row, double depth, double? down = null)
    {
        var n = _rooms.Count; var (wide, deep) = kind switch { DenRoomKind.Entrance => (14.0, 12.0), DenRoomKind.Hall => (12, 22), DenRoomKind.Ambush => (14, 14), DenRoomKind.Shrine => (12, 12), DenRoomKind.Treasury => (12, 12), DenRoomKind.Guard => (20, 18), DenRoomKind.Core => (24, 24), _ => (18, 18) };
        if (kind is DenRoomKind.Chamber or DenRoomKind.Ambush) { wide -= Math.Floor(Draw("den.wide", n) * 5); deep -= Math.Floor(Draw("den.deep", n) * 5); }
        var room = new DenRoom(n, kind, floor, before, column * Cell, row * Cell, wide, deep, down ?? floor * Fall, depth); _rooms.Add(room); if (before < 0) return;
        var a = _rooms[before]; double vx = Math.Sign(room.X - a.X), vz = vx == 0 ? 1 : 0; _halls.Add(new(before, n, a.X + vx * a.Wide / 2, a.Z + vz * a.Deep / 2, room.X - vx * wide / 2, room.Z - vz * deep / 2, a.Down, room.Down));
    }

    // ---- who and what is in them ---------------------------------------------------

    private static Dweller Pick(ContentSet c, List<Dweller> kinds, double draw)
    {
        double Weight(Dweller d) => c.Areas.Rules.Fill.Weights.GetValueOrDefault(d.Creature.Tier) / kinds.Count(k => k.Creature.Tier == d.Creature.Tier); draw *= kinds.Sum(Weight); foreach (var d in kinds) if ((draw -= Weight(d)) < 0) return d; return kinds[^1];
    }

    /// <summary>They stand in the far half of the room, apart from one another, and from whatever is in its middle.</summary>
    private void Put(DenRoom room, Dweller who, int count)
    {
        var spots = new List<(double, double)>(); var back = room.Kind == DenRoomKind.Core ? room.Deep / 2 - 4 : room.Kind == DenRoomKind.Treasury ? 2 : room.Deep * .22; var apart = count > 1 ? Math.Min(2.8, (room.Wide - 3.4) / (count - 1)) : 0; for (var i = 0; i < count; i++) spots.Add((room.X + (i - (count - 1) / 2.0) * apart + (room.Kind == DenRoomKind.Treasury ? 2.4 : 0), room.Z + back - i % 2 * 1.6)); _groups.Add(new(room.Number, who.Creature.Id, who.LevelAt(room.Depth), spots));
    }

    /// <summary>One spot of each, in a corner of a room that is no shrine and no treasury.</summary>
    private void Grow(List<string> what)
    {
        var rooms = _rooms.Where(r => r.Kind is DenRoomKind.Chamber or DenRoomKind.Hall or DenRoomKind.Ambush).ToList(); if (rooms.Count == 0) return;
        for (var i = 0; i < what.Count; i++) { var r = _rooms.Count < 5 ? rooms[^1] : rooms[(int)(Draw("den.find", i) * rooms.Count)]; var side = Draw("den.corner", i) < .5 ? -1 : 1; _finds.Add((r.Number, what[i], r.X + side * (r.Wide / 2 - 1.6), r.Z + r.Deep / 2 - 1.6 - i * 1.8)); }
    }

    /// <summary>What the rules of a fight have to know inside: the aether of the core for as long as it lives, and nothing of a town.</summary>
    /// <param name="land">The same for the ground above.</param>
    public RegionDef Region(ContentSet c, RegionDef land, bool dark) => new() { Id = land.Id, DangerTier = land.DangerTier, Terrain = land.Terrain, Sunlit = land.Sunlit, Aether = new(dark ? land.Aether : Aether(c, land.Aether)) };

    /// <summary>Which way the door looks: toward the road or trail that is nearest.</summary>
    public static (double X, double Z) Faces(WorldGround g, WorldPlace p)
    {
        double best = double.MaxValue, x = 0, z = -1; foreach (var way in g.Ways) foreach (var at in way.Line) { double dx = at.X - p.X, dz = at.Z - p.Z, off = dx * dx + dz * dz; if (off > 64 && off < best) (best, x, z) = (off, dx, dz); }
        var far = Math.Sqrt(x * x + z * z); return (x / far, z / far);
    }

    // ---- finding the way ------------------------------------------------------------

    /// <summary>The room a spot is in, or the nearest one.</summary>
    public int RoomAt(double x, double z) { var best = 0; var near = double.MaxValue; foreach (var r in _rooms) if (r.Gap(x, z) is var gap && gap < near) { near = gap; best = r.Number; } return best; }
    /// <summary>Whether somebody can stand there: in a room or a hall.</summary>
    public bool Holds(double x, double z) => _rooms.Exists(r => r.Holds(x, z)) || _halls.Exists(h => h.At(x, z) is var (along, aside) && along is >= 0 and <= 1 && aside <= DenHall.Width / 2);
    /// <summary>How far below the entrance the ground is.</summary>
    public double Down(double x, double z)
    {
        foreach (var r in _rooms) if (r.Holds(x, z)) return r.Down; foreach (var h in _halls) if (h.At(x, z) is var (along, aside) && along is >= 0 and <= 1 && aside <= DenHall.Width / 2 + 1) return h.DownA + (h.DownB - h.DownA) * along; return _rooms[RoomAt(x, z)].Down;
    }

    /// <summary>The next room on the way from one to another.</summary>
    public int Next(int from, int to) { for (var at = to; at >= 0; at = _rooms[at].Before) if (_rooms[at].Before == from) return at; return _rooms[from].Before; }
    public DenHall Between(int a, int b) => _halls.Find(h => h.From == a && h.To == b || h.From == b && h.To == a)!;
    /// <summary>The rooms one door away, and the room itself. While somebody is in one of them, nothing comes back there.</summary>
    public bool Beside(int a, int b) => a == b || _rooms[a].Before == b || _rooms[b].Before == a;

    /// <summary>Where to walk next to get from one spot to another: across the room, up to the opening, through the hall.</summary>
    public (double X, double Z) Way(double x, double z, double toX, double toZ)
    {
        int a = RoomAt(x, z), b = RoomAt(toX, toZ); var hall = a == b ? null : Between(a, Next(a, b)); var r = _rooms[a];
        // Whoever is still between two rooms goes all the way in first, or they would cut the corner through the wall.
        if (!r.Holds(x, z) && _halls.Find(h => h != hall && (h.From == a || h.To == a) && h.At(x, z) is var (t, off) && t is >= 0 and <= 1 && off <= DenHall.Width) is { } last)
        {
            var (ix, iz) = last.From == a ? (last.AX, last.AZ) : (last.BX, last.BZ); var (ox, oz) = last.From == a ? (last.BX, last.BZ) : (last.AX, last.AZ); if (!(a == b && last.At(toX, toZ) is var (t2, off2) && t2 is >= 0 and <= 1 && off2 <= DenHall.Width / 2)) return (ix + (ix - ox) / last.Length * .8, iz + (iz - oz) / last.Length * .8);
        }
        if (hall is null) return Around(a, x, z, toX, toZ); var (nx, nz, fx, fz) = hall.From == a ? (hall.AX, hall.AZ, hall.BX, hall.BZ) : (hall.BX, hall.BZ, hall.AX, hall.AZ);
        double l = hall.Length, vx = (fx - nx) / l, vz = (fz - nz) / l, along = (x - nx) * vx + (z - nz) * vz, aside = Math.Abs((x - nx) * vz - (z - nz) * vx);
        // Line up with the opening first, then go through.
        if (aside <= 1.1) return (fx + vx * .8, fz + vz * .8); return along > 0 ? (nx + vx * (along + 1), nz + vz * (along + 1)) : Around(a, x, z, nx - vx, nz - vz);
    }

    /// <summary>The core's stand is in the way of whoever walks through its room.</summary>
    private (double X, double Z) Around(int room, double x, double z, double toX, double toZ)
    {
        var r = _rooms[room]; if (r.Kind != DenRoomKind.Core) return (toX, toZ); double ax = x - r.X, az = z - r.Z, bx = toX - r.X, bz = toZ - r.Z, vx = bx - ax, vz = bz - az, far = vx * vx + vz * vz; if (far < .01) return (toX, toZ);
        double t = Math.Clamp(-(ax * vx + az * vz) / far, 0, 1), cx = ax + vx * t, cz = az + vz * t, near = Math.Sqrt(cx * cx + cz * cz); if (near > 1.9 || bx * bx + bz * bz < 5.8) return (toX, toZ);
        if (near < .05) { near = Math.Sqrt(far); (cx, cz) = (-vz, vx); } return (r.X + cx / near * 3.2, r.Z + cz / near * 3.2);
    }

    /// <summary>The aether inside: dense in the core's aspect and thin in its opposite. A cave has that of its land.</summary>
    public IReadOnlyDictionary<string, double> Aether(ContentSet c, IReadOnlyDictionary<string, double> land)
    {
        var inside = new Dictionary<string, double>(land); if (Aspect is null) return inside; var r = c.Areas.Rules.Dungeon; inside[Aspect] = Math.Max(land[Aspect], Math.Min(r.DensityAtMost, land[Aspect] * r.Density)); if (Weave.OppositeOf(Aspect) is { } other && inside.ContainsKey(other)) inside[other] /= r.Density; return inside;
    }
}
