using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Soulbound.Played;

/// <summary>How a player's body moves, and how far their blows reach.</summary>
public sealed record BodyNumbers(float Run, float Sprint, float Gravity, float JumpSpeed, float SwingReach, float SwingHalfAngle, float StrikeFrom, float Shuffle, float DodgeFast, float DodgeSlow, float[] HitAt, Dictionary<string, float[]> Strikes, int TrainedLevel)
{
    /// <summary>For how long the blade of a skill's strike is raised, and when it lands. Most strikes are alike, and stand under "other".</summary>
    public (float Wind, float At) Strike(string skill) { var s = Strikes.GetValueOrDefault(skill) ?? Strikes["other"]; return (s[0], s[0] + s[1]); }
}

public sealed record Home(string Kind, Vector2 At);
/// <summary>Three places of one of the named people (x, z and which way they look, in degrees), and the ways between them.</summary>
public sealed record Daily(string Id, Vector3 Day, Vector3 Evening, Vector3 Night, Vector2[][] Ways);

/// <summary>One of the foes a quest needs, and where it stands while somebody needs it.</summary>
/// <param name="Group">Which foes of the quest it belongs to, and which of them it is.</param>
/// <param name="Waits">It minds its own business until it is struck.</param>
public sealed record QuestFoe(string Quest, string Group, int Number, string Kind, Vector2 At, float Yaw, bool Waits)
{
    /// <summary>As <see cref="Rules.Foe.ForQuest"/> has it.</summary>
    public string Mark => $"{Quest}:{Group}:{Number}";
}

/// <summary>A place that quests name, on free ground.</summary>
public sealed record Spotted(string Id, Vector3 At);

/// <summary>Angles and directions on the ground, as the game has them: x and z, and a yaw of 0 looks along z.</summary>
public static class Flat
{
    /// <summary>The same place in space, for sums that only look at the map.</summary>
    public static Vector3 Up(this Vector2 v) => new(v.X, 0, v.Y);
    public static Vector2 Down(this Vector3 v) => new(v.X, v.Z);
    /// <summary>Whether a blow from here, facing this way, reaches a body that stands there.</summary>
    public static bool Reaches(this Move move, Vector2 from, float yaw, Vector2 body) => move.Reaches(from.Up(), yaw, body.Up());

    public static Vector2 Facing(float yaw) => new(MathF.Sin(yaw), MathF.Cos(yaw));
    public static float YawTo(Vector2 way) => MathF.Atan2(way.X, way.Y);
    /// <summary>The way from one angle to another, the short way around.</summary>
    public static float Between(float from, float to) => MathF.IEEERemainder(to - from, MathF.Tau);
    public static float Turn(float yaw, float to, float rate, float dt) => yaw + Math.Clamp(Between(yaw, to), -rate * dt, rate * dt);
    /// <summary>How many degrees off the way it faces something lies.</summary>
    /// <summary>How many degrees around from the way it faces something lies, as <see cref="Space.Around"/>.</summary>
    public static double Around(float yaw, Vector2 way) => way.LengthSquared() < 1e-6f ? 0 : Between(yaw, YawTo(way)) * 180 / MathF.PI;
    public static double Off(float yaw, Vector2 way) => way.LengthSquared() < 1e-6f ? 0 : MathF.Abs(Between(yaw, YawTo(way))) * 180 / MathF.PI;
    public static Vector2 Unit(Vector2 v) => v.LengthSquared() < 1e-8f ? Vector2.Zero : Vector2.Normalize(v);
    public static float Toward(float from, float to, float by) => MathF.Abs(to - from) <= by ? to : from + MathF.Sign(to - from) * by;
}

/// <summary>The open Sunfields as the server knows them: where creatures live, what is around, and the <see cref="Land"/> itself. The game writes the file ("--map=FILE"), so its numbers have one home. Tests can change who lives here and where players start, <c>with</c> the rest as it is.</summary>
public sealed record Map
{
    private const float Square = 8;
    private Dictionary<(int, int), List<Vector3>> _near = [];

    public int Layout { get; init; }
    public Vector2 Middle { get; init; }
    public float PlayRadius { get; init; }
    public Vector2 Town { get; init; }
    public float TownRadius { get; init; }
    public float ShrineRadius { get; init; }
    public Vector2 Start { get; init; }
    public Vector2[] Deep { get; init; } = [];
    public float DeepRadius { get; init; }
    public required BodyNumbers Player { get; init; }
    public Home[] Creatures { get; init; } = [];
    /// <summary>Those who only stand here for a quest. They come after all that live here.</summary>
    public QuestFoe[] QuestFoes { get; init; } = [];
    /// <summary>What quests are about, and the board they hang on.</summary>
    public Spotted[] Spots { get; init; } = [];
    /// <summary>Where raiders lay snares.</summary>
    public Camp[] Camps { get; init; } = [];
    /// <summary>What can be gathered here, where people work and where they trade.</summary>
    public Growth[] Growing { get; init; } = [];
    public Workplace[] Stations { get; init; } = [];
    public Stall[] Stalls { get; init; } = [];
    /// <summary>Where things lie about that belong to somebody.</summary>
    public Ware[] Wares { get; init; } = [];
    /// <summary>The named people, in the order of their turns, and where each of them is by day, in the evening and at night.</summary>
    public Daily[] People { get; init; } = [];
    /// <summary>Where the guards stand when the town is raided, and where the raiders come from.</summary>
    public Vector2[] Posts { get; init; } = [];
    public Vector2 RaidFrom { get; init; }
    /// <summary>In front of the ruin's door (x, height, z), and which way somebody looks who comes out of it, in radians. Null for a land without the dungeon.</summary>
    public Vector4? Door { get; init; }
    /// <summary>The same land without the dungeon: for bouts and tests that are over when nothing stands any more.</summary>
    public Map Above => this with { Door = null, Camps = [.. Camps.Where(c => !Under(c.At))] };
    /// <summary>
    /// The rooms under the old ruin. In the game played alone they lie deep below it. On a server they lie far to the side as well, so that whoever only looks at the map never takes somebody down there for somebody in the fields above. No world is that wide.
    /// </summary>
    public static Ruin Ruin { get; } = new(new(-20000, -70, 0));
    /// <summary>Whether a place is down there.</summary>
    public static bool Under(Vector2 p) => Ruin.Spans(p.X, p.Y) || Soulbound.World.Dens.Beside(p.X);
    /// <summary>What lies behind the doors of that world: its dungeons, its caves and the ways down.</summary>
    public Dens? Dens => Land.Dens;
    /// <summary>The rooms that a place below belongs to, those under the old ruin or one of the world's own. Null above.</summary>
    public IDen? Below(Vector2 p) => Ruin.Spans(p.X, p.Y) ? Ruin : Dens?.At(p.X, p.Y) is >= 0 and var den ? Dens[den] : null;
    private Vector2 Fits(Vector2 p, float radius) => Dens?.At(p.X, p.Y) is >= 0 and var den ? Dens[den].Fits(p, radius) : Ruin.Fits(p, radius);
    /// <summary>x, z and radius of everything solid.</summary>
    public Vector3[] Solid { get; init; } = [];

    /// <summary>Lamps that burn at night: where they hang, and how far away somebody still stands in their light.</summary>
    public Vector4[] Lamps { get; init; } = [];
    /// <summary>What was built, exactly as it is: x, z and radius. The dice that plant the woods around it ask for this.</summary>
    public Vector3[] Built { get; init; } = [];
    /// <summary>The ground, the walls and the water. Nothing changes them but a dungeon that grows, see <see cref="Raises"/>.</summary>
    public Terrain Land { get => _land ?? Known.Value; private init => _land = value; }
    private readonly Terrain? _land;
    /// <summary>The world around the hand-made ground, or null for that ground alone.</summary>
    public SeedLand? Wide { get; private init; }
    private Footing? Footing { get; init; }
    /// <summary>Its other towns, and the Wellspring with its shrine.</summary>
    public Township[] Towns { get; private init; } = [];

    /// <summary>The same place in the middle of a whole world. The town and its people stand where they stood, but woods, roads and hills are that world's own. It takes a second or two.</summary>
    public Map In(SeedLand wide)
    {
        var patch = new Patch(wide, painted: false); var groves = new Groves(patch, Built.Select(b => (new Vector2(b.X, b.Y), b.Z))); var (trunks, rocks) = groves.Shapes(); var known = Known.Value.Solid; var towns = Township.Of(wide); var kit = Kit.Value;
        var raised = towns.Select(t => kit.Raise(t.Plan, wide)).ToList();
        float Ground(float x, float z) => Patch.Holds(x, z) ? patch.Height(x, z) : wide.Height(x, z); var dens = new Dens(wide.Content, wide, Ground, den => Stands(den, known, kit)); var doors = Doors(dens, kit, Ground);
        var land = new Terrain(patch, wide, new(known.Hulls, known.Houses, trunks, rocks), Ruin, [.. Raised(towns, wide, known), .. raised.SelectMany(r => r.Parts), .. Moorings.Raise(wide, kit), .. doors.Parts], raised.SelectMany(r => r.Posts), doors.Rocks, dens); var squares = land.Beyond!;
        var solid = groves.Solid.Where(s => Vector2.Distance(s.At, Middle) < PlayRadius + 8).Select(s => new Vector3(s.At, s.Radius)).ToArray();
        return this with
        {
            Wide = wide, Land = land, Towns = towns, Stations = [.. Stations, .. towns.SelectMany(t => t.Works)], Lamps = [.. Lamps, .. towns.SelectMany(t => t.Lamps(kit))],
            Footing = new(wide.Earth, (i, j) => squares.In((i, j)).Things),
            Solid = solid, _near = Squares(solid), Growing = [.. Growing.Select(g => HandPicked.Places.FirstOrDefault(p => p.Id == g.Key) is { On: not HandPicked.On.Below } p ? g with { At = HandPicked.Ground(p, patch, groves) } : g)],
        };
    }

    /// <summary>Where something of that world grows. The game puts it there in the same way.</summary>
    internal Growth Grows(Rules.WorldFind f, bool fish)
    {
        var (x, z) = Footing!.Level(f.X, f.Z, fish); var at = Wide!.Here(x, z); if (!fish) at = Clear(at, 0.5f); var on = Land.On(at); if (fish) on.Y = (Wide.Water(at.X, at.Y) is > -900 and var level ? level : Wide.Sea) + 0.02f;
        return new($"w{f.Number}", f.Material, on, fish ? 3.4f : 2.1f);
    }

    /// <summary>A shrine for each town of that world, like the old wayshrine.</summary>
    private static IEnumerable<(Hull, Matrix4x4)> Raised(Township[] towns, SeedLand wide, Solids known)
    {
        foreach (var town in towns) foreach (var part in Shrine(known, new(town.Shrine.X, wide.Height(town.Shrine.X, town.Shrine.Y), town.Shrine.Y), 1)) yield return part;
    }
    /// <summary>The old wayshrine, put somewhere else and maybe smaller.</summary>
    private static IEnumerable<(Hull, Matrix4x4)> Shrine(Solids known, Vector3 at, float size)
    {
        var foot = Known.Value.Height(0, 0); var there = Matrix4x4.CreateTranslation(0, -foot, 0) * Matrix4x4.CreateScale(size) * Matrix4x4.CreateTranslation(at);
        return known.Houses.Where(h => MathF.Abs(h.Stands.M41) < 0.01f && MathF.Abs(h.Stands.M43) < 0.01f).Select(h => (known.Hulls[h.Hull], h.Stands * there));
    }

    /// <summary>What stands in the rooms of a den.</summary>
    private static IEnumerable<(Hull, Matrix4x4)> Stands(DenGround den, Solids known, TownKit kit)
    {
        if (den.Shrine is { } shrine) foreach (var part in Shrine(known, shrine, DenGround.ShrineSize)) yield return part; if (den.Chest is { } chest) foreach (var part in kit.Parts(TownKit.Chest, chest, MathF.PI)) yield return part; foreach (var (at, yaw) in den.Riddles) foreach (var part in kit.Parts(TownKit.Chest, at, yaw)) yield return part;
    }

    /// <summary>The stones around the doors of its dungeons, and the boulders at its caves.</summary>
    private static (List<(Hull, Matrix4x4)> Parts, List<Solids.Rock> Rocks) Doors(Dens dens, TownKit kit, Func<float, float, float> height)
    {
        var parts = new List<(Hull, Matrix4x4)>(); var rocks = new List<Solids.Rock>();
        foreach (var d in dens.Doors)
        {
            if (d.Place.Kind == Rules.PlaceKind.Knot) continue; if (d.Dungeon) { parts.AddRange(Stones(kit, d)); continue; }
            var foot = d.At with { Y = TownKit.Lowest(height, d.At.Down(), DenDoor.MouthReach) }; var turn = Matrix4x4.CreateRotationY(d.Yaw); foreach (var (at, r) in DenDoor.Boulders) rocks.Add(new(foot + Vector3.Transform(at, turn), r * DenDoor.Firm));
        }
        return (parts, rocks);
    }
    private static IEnumerable<(Hull, Matrix4x4)> Stones(TownKit kit, DenDoor d) => kit.Parts(TownKit.Ruin, d.At + new Vector3(0, DenDoor.RuinSits, 0), d.Yaw);
    /// <summary>The same map for a world of its own, whose dungeons grow in their own time.</summary>
    internal Map Own() => Wide is null ? this : this with { Land = Land.Own() };
    /// <summary>The ruin of a dungeon that has grown stands there from now on.</summary>
    internal void Raises(DenDoor d) => Land.Beyond!.Raise([.. Stones(Kit.Value, d)]);
    private static readonly Lazy<TownKit> Kit = new(() => { using var file = typeof(Map).Assembly.GetManifestResourceStream("towns.solid")!; return new(Solids.Read(file)); });
    private static readonly Lazy<Terrain> Known = new(() => { using var walls = typeof(Map).Assembly.GetManifestResourceStream("sunfields.solid")!; return new Terrain(new Patch(painted: false), null, Solids.Read(walls), Ruin); });

    public static Map Load(string file) => Read(File.ReadAllText(file));
    public static Map Load() { using var r = new StreamReader(typeof(Map).Assembly.GetManifestResourceStream("sunfields.json")!); return Read(r.ReadToEnd()); }

    public static Map Read(string json)
    {
        var map = JsonSerializer.Deserialize<Map>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(), new Pair(), new Triple(), new Four() } })!;
        map._near = Squares(map.Solid); return map;
    }

    private static Dictionary<(int, int), List<Vector3>> Squares(Vector3[] solid)
    {
        var near = new Dictionary<(int, int), List<Vector3>>();
        foreach (var s in solid)
            for (var x = Cell(s.X - s.Z - 1); x <= Cell(s.X + s.Z + 1); x++) for (var y = Cell(s.Y - s.Z - 1); y <= Cell(s.Y + s.Z + 1); y++)
                { if (!near.TryGetValue((x, y), out var here)) near[(x, y)] = here = []; here.Add(s); }
        return near;
    }

    private static int Cell(float v) => (int)MathF.Floor(v / Square);

    /// <summary>Ground wild creatures don't enter: the town, and a circle around the shrine.</summary>
    public bool Safe(Vector2 p) => Vector2.Distance(p, Town) < TownRadius + 3 || p.Length() < ShrineRadius || Array.Exists(Towns, t => Vector2.Distance(t.Shrine, p) < ShrineRadius) || Footing is not null && Wide!.There(p.X, p.Y) is var (x, z) && Footing.Safe(x, z);

    /// <summary>Within the walls of Dawnwick.</summary>
    public bool InTown(Vector2 p) => Vector2.Distance(p, Town) < TownRadius - 3;
    /// <summary>The town and the shrine as a shelter from what the land does.</summary>
    public bool Shelter(Vector2 p) => InTown(p) || p.Length() < ShrineRadius;

    /// <summary>Keep a body out of trees, rocks and buildings, and inside the region.</summary>
    /// <param name="radius">At most 1 m.</param>
    public Vector2 Around(Vector2 at, float radius)
    {
        if (Under(at)) return Fits(at, radius); if (_near.TryGetValue((Cell(at.X), Cell(at.Y)), out var here)) foreach (var s in here) at = Out(at, new(s.X, s.Y), s.Z + radius);
        if (Far(at)) foreach (var t in Things(at)) at = Out(at, Wide!.Here(t.X, t.Z), (float)t.Solid + radius);
        return Within(at);
    }

    /// <summary>Whether somebody has this much room there on all sides.</summary>
    /// <param name="gap">At most 1 m.</param>
    public bool Free(Vector2 at, float gap) { if (Under(at)) return Fits(at, gap) == at; if (_near.TryGetValue((Cell(at.X), Cell(at.Y)), out var here)) foreach (var s in here) if (Vector2.DistanceSquared(at, new(s.X, s.Y)) < (s.Z + gap) * (s.Z + gap)) return false; if (Far(at)) foreach (var t in Things(at)) if (Vector2.Distance(at, Wide!.Here(t.X, t.Z)) < t.Solid + gap) return false; return true; }

    /// <summary>Whether a place lies beyond the hand-made ground, where the seed has put the trees.</summary>
    private bool Far(Vector2 at) => Wide is not null && Vector2.Distance(at, Middle) > PlayRadius;
    /// <summary>The trunks and rocks of the squares around a place out there.</summary>
    private IEnumerable<Rules.WorldThing> Things(Vector2 at) => Land.Beyond!.Around(at, 4).SelectMany(s => s.Things).Where(t => t.Solid > 0);

    /// <summary>Keep a creature out of what is solid, the deep water and safe ground.</summary>
    public Vector2 Clear(Vector2 at, float radius)
    {
        if (Far(at) && !Under(at)) { var (x, z) = Wide!.There(at.X, at.Y); (x, z) = Footing!.Clear(x, z, radius); return Wide.Here(x, z); }
        at = Around(at, radius); if (Under(at)) return at;
        if (Deep.Length > 0 && Vector2.Distance(at, Deep[Deep.Length / 2]) < 70) foreach (var p in Deep) at = Out(at, p, DeepRadius + radius);
        return Within(Out(Out(at, Town, TownRadius + 3 + radius), Vector2.Zero, ShrineRadius + radius));
    }

    public Vector2 Within(Vector2 at) { if (Under(at)) return at; if (Wide is not null) return Wide.Inside(at.Up()).Down(); var off = at - Middle; return off.Length() <= PlayRadius ? at : Middle + Vector2.Normalize(off) * PlayRadius; }

    private static Vector2 Out(Vector2 at, Vector2 from, float min) { var off = at - from; return off.LengthSquared() >= min * min ? at : from + (off.LengthSquared() < 1e-6f ? Vector2.UnitX : Vector2.Normalize(off)) * min; }

    private sealed class Pair : JsonConverter<Vector2>
    {
        public override Vector2 Read(ref Utf8JsonReader r, Type type, JsonSerializerOptions options) { var v = JsonSerializer.Deserialize<float[]>(ref r)!; return new(v[0], v[1]); }
        public override void Write(Utf8JsonWriter w, Vector2 v, JsonSerializerOptions options) => throw new NotSupportedException();
    }
    private sealed class Triple : JsonConverter<Vector3>
    {
        public override Vector3 Read(ref Utf8JsonReader r, Type type, JsonSerializerOptions options) { var v = JsonSerializer.Deserialize<float[]>(ref r)!; return new(v[0], v[1], v[2]); }
        public override void Write(Utf8JsonWriter w, Vector3 v, JsonSerializerOptions options) => throw new NotSupportedException();
    }
    private sealed class Four : JsonConverter<Vector4>
    {
        public override Vector4 Read(ref Utf8JsonReader r, Type type, JsonSerializerOptions options) { var v = JsonSerializer.Deserialize<float[]>(ref r)!; return new(v[0], v[1], v[2], v[3]); }
        public override void Write(Utf8JsonWriter w, Vector4 v, JsonSerializerOptions options) => throw new NotSupportedException();
    }
}
