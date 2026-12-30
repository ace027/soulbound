using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// The named people of the Sunfields, and those of the seed's towns while the player is near. They work by day, meet in the evening and go home at night. Where someone is follows from the world's hour alone, so nothing about it has to be saved, and everyone on a server would see the same.
/// <see cref="PersonDef"/> says who they are and <see cref="LiveCombat"/> what comes of talking to them.
/// </summary>
public sealed partial class Folk : Node3D
{
    private const float Reach = 2.0f;
    private readonly List<Person> _all = [], _own = [];
    private World _world = null!;
    private ContentSet _content = null!;
    private bool _set;
    /// <summary>Everybody who is there now.</summary>
    public IReadOnlyList<Person> All => _all;
    /// <summary>The people of Dawnwick and its farms, who are always there.</summary>
    public IReadOnlyList<Person> Own => _own;
    /// <summary>Who has died in this world. Nobody sees them again.</summary>
    public Func<string, bool> Dead { get; set; } = _ => false;

    /// <summary>The places data/people.json names, and which way someone there looks, in degrees: 0 is south, toward the temple. Those in the town are counted from its middle.</summary>
    private static readonly Dictionary<string, (Vector2 At, float Facing)> Spots = new()
    {
        ["hall"] = In(-13.4f, -13.4f, 45), ["temple"] = In(0, 27.6f, 180), ["temple_steps"] = In(3.6f, 27, 200), ["temple_garden"] = In(12.5f, 26.5f, 210), ["herb_garden"] = In(-11.5f, 25.5f, 150),
        ["north_gate"] = In(1.9f, -54.5f, 200), ["north_gate_post"] = In(-3.3f, -59, 180), ["east_gate_post"] = In(59, 3, 90), ["west_gate_post"] = In(-59, -3, 270), ["gate_stall"] = In(4.4f, -71.5f, 200),
        ["healer"] = In(4, -38.6f, 270), ["inn"] = In(14.6f, -13.8f, 315), ["inn_table"] = In(18.4f, -11.4f, 250), ["smith"] = In(4.2f, -32.4f, 270), ["bakery"] = In(-4.3f, -32.4f, 90), ["shop_east"] = In(51, -3.4f, 0),
        ["market"] = In(8.4f, -12, 340), ["board"] = In(-4.4f, -14.6f, 20), ["square"] = In(1.5f, 11.5f, 180), ["square_corner"] = In(-7.4f, 7.6f, 135), ["bench"] = In(6.3f, 5.6f, 225), ["shrine"] = In(-4.6f, 0, 90), ["fountain"] = In(-9.4f, -6, 120), ["cart"] = In(-35, 3, 200),
        ["west_farm"] = (Land.Farm + new Vector2(5, 4), 60), ["west_field"] = (Land.Farm + new Vector2(-1, 11), 0), ["east_farm"] = (Land.EastFarm + new Vector2(-1.5f, -1), 250), ["mill_hill"] = (new(-121, 248), 200), ["meadow"] = (new(66, 188), 160), ["bridge"] = (new(15.4f, 143), 160),
    };
    /// <summary>Where guests of the inn stand in threes and fours in the evening, between its door and the main street.</summary>
    private static readonly Vector2[] Tables = [.. new Vector2[] { new(10.8f, -17.6f), new(6.2f, -21.8f), new(10.6f, -23) }.Select(t => Land.Town + t)];
    private static (Vector2, float) In(float x, float z, float facing) => (Land.Town + new Vector2(x, z), facing);

    /// <summary>Doors people live behind, a step in front of each.</summary>
    private static readonly Vector2[] Doors = [.. new Vector2[] { new(-4.2f, -40.8f), new(-3.8f, -50.6f), new(4.2f, -50.6f), new(-31, -3.4f), new(-41.2f, -2.8f), new(-51.4f, -3.6f), new(-31, 3.4f), new(-41.2f, 3.6f), new(-51.4f, 3.6f), new(31, -3.4f), new(41.2f, -3.6f), new(31, 3.6f), new(41.2f, 2.8f), new(51.4f, 3.6f), new(-15.2f, -15.2f), new(-16.2f, 16.2f) }.Select(d => Land.Town + d)];
    private static readonly Dictionary<string, Vector2> OwnDoors = new() { ["hollis_furrow"] = Land.Farm + new Vector2(5.5f, -1.5f), ["greta_furrow"] = Land.Farm + new Vector2(5.5f, -1.5f), ["percival_stook"] = Land.EastFarm + new Vector2(-5.5f, 1.5f), ["agna_grist"] = new(-122.5f, 249.5f) };

    public void Setup(World world, ContentSet content)
    {
        _world = world; _content = content; var taken = new Dictionary<string, List<Vector2>>(); var door = 0; var guests = 0;
        // The closest free ground to where they mean to stand, a little apart from whoever is there at the same time.
        Vector2 Near(Vector2 at, params string[] when)
        {
            foreach (var w in when) taken.TryAdd(w, []); var others = when.SelectMany(w => taken[w]).ToList();
            for (var i = 0; i < 900; i++) { var p = at + Vector2.FromAngle(i * 2.4f) * 0.22f * Mathf.Sqrt(i); if (world.Free(p, Way.Gap) && others.TrueForAll(o => o.DistanceTo(p) > 1.5f)) { foreach (var w in when) taken[w].Add(p); return p; } }
            throw new InvalidOperationException($"Nobody can stand near {at}.");
        }
        foreach (var def in content.People.People)
        {
            var home = OwnDoors.TryGetValue(def.Id, out var own) ? own : def.Home == People.TownHome ? Doors[door++ % Doors.Length] : Spots[def.Night == "home" ? def.Evening : def.Night].At;
            (Vector2, float) Guest() { var n = guests++; var table = Tables[n % Tables.Length]; var at = Near(table + Vector2.FromAngle(n / Tables.Length * Mathf.Tau / 4 + n % Tables.Length) * 1.2f, "evening"); var to = table - at; return (at, Mathf.RadToDeg(Mathf.Atan2(to.X, to.Y))); }
            (Vector2, float) Place(string id, params string[] when) => id == "home" ? (Near(home, "door"), 0) : (Near(Spots[id].At, when), Spots[id].Facing);
            var day = Place(def.Work, def.Evening != def.Work ? ["day"] : def.Night != def.Evening ? ["day", "evening"] : ["day", "evening", "night"]); var evening = def.Evening == def.Work ? day : def.Evening == "inn" ? Guest() : Place(def.Evening, "evening"); var night = def.Night == def.Evening ? evening : Place(def.Night, "night");
            var p = new Person(); AddChild(p); p.Setup(world, def, People.Name(content, def, world.Seed), day, evening, night, _all.Count); _all.Add(p); _own.Add(p);
        }
    }

    public void Step(float dt, Vector3 player, bool below, bool sneaks = false)
    {
        Visible = !below; if (below) return;
        // The physics engine only knows the paving after its first steps.
        if (!_set) { if (Engine.GetPhysicsFrames() <= 2) return; _set = true; }
        var hour = _world.Sky.Hour; foreach (var p in _all) if (Dead(p.Def.Id)) p.Visible = false; else p.Step(dt, hour, player, sneaks);
    }

    // ---- the towns of the seed ---------------------------------------------------------------------

    /// <summary>From how far off the people of a town are there, and how far behind the player they are gone.</summary>
    private const float Comes = 160, Goes = 230;
    /// <summary>The longest one frame spent on them, in milliseconds.</summary>
    public double Longest { get; set; }

    /// <summary>Whether they live in this world.</summary>
    public bool In(World world) => _world == world;
    /// <summary>Another world: Dawnwick is the same in it, the other towns aren't.</summary>
    public void MoveTo(World world) { _world = world; _set = false; foreach (var p in _all.Except(_own).ToList()) Remove(p); foreach (var p in _own) p.Into(world); }
    private void Remove(Person p) { _all.Remove(p); p.QueueFree(); }

    /// <summary>The people of a town come one in each frame while the player walks up to it, and go when it is far behind.</summary>
    public void StepTowns(Vector3 at, LifeState life)
    {
        if (_world.Towns is not { } towns || _world.Wide is null) return; var begun = Time.GetTicksUsec();
        if (_all.Count > _own.Count && towns.Close(at, Goes) is var near && _all.FindLast(p => p.Def.Home != near && !p.Away && !_own.Contains(p)) is { } gone) Remove(gone);
        else if (towns.Close(at, Comes) is { } town && towns.Day(town) is { } day && day.All.FirstOrDefault(d => _all.TrueForAll(p => p.Def.Id != Townsfolk.Id(town, d.Post.Id))) is { } next) Put(town, day, next, life);
        else return; Longest = Math.Max(Longest, (Time.GetTicksUsec() - begun) / 1e3);
    }

    /// <summary>Whether everybody who belongs around this spot is there.</summary>
    public bool Stands(Vector3 at) => _world.Towns?.Close(at, 120) is not { } town || _all.Count(p => p.Def.Home == town) == _content.People.Towns.Posts.Count;

    /// <summary>Somebody by their post. Whoever belongs to a town of the seed is fetched if they aren't there yet.</summary>
    public Person Of(string post, LifeState life)
    {
        if (_all.Find(p => p.Def.Id == post) is { } there) return there; var town = _content.People.ById[post].Home; var day = _world.Towns!.Day(town, wait: true)!; return Put(town, day, day.All.First(d => Townsfolk.Id(town, d.Post.Id) == post), life);
    }

    private Person Put(string town, TownDay day, PostDay of, LifeState life)
    {
        var towns = _world.Towns!; (Vector2, float) At(Stand s) => (towns.Here(s), Mathf.RadToDeg(Mathf.Atan2((float)s.FaceX, (float)s.FaceZ))); var def = People.Now(life, Townsfolk.Id(town, of.Post.Id)); var p = new Person(); AddChild(p);
        p.Setup(_world, def, People.Name(_content, def, _world.Seed), At(of.Day), At(of.Evening), At(of.Night), day.All.ToList().IndexOf(of), [.. of.Walks.Select(w => Way.Along(w.Select(q => _world.Wide!.Here(q.X, q.Z))))]); _all.Add(p); return p;
    }

    /// <summary>Who the player could talk to from here.</summary>
    public Person? Near(Vector3 at) => Dungeon.Under(at) ? null : _all.Where(p => p.Visible && p.Position.DistanceTo(at) < Reach).MinBy(p => p.Position.DistanceTo(at));
}

/// <summary>One person of the town or the farms. While they are in a fight, a <see cref="Creature"/> stands in for them.</summary>
public sealed partial class Person : Actor
{
    /// <summary>How far off they are drawn, and how far their hair and face are.</summary>
    private const float Seen = 60, Fine = 26, Stride = 1.35f;
    /// <summary>When people leave for work, for the evening and for bed, in hours. Each is up to an hour later, so the street never empties at once.</summary>
    private const double Rises = 6, Rests = 17.8, Sleeps = 21.6;
    private (Vector2 At, float Facing) _day, _evening, _night;
    private (double Leaves, Way By)[] _walks = [];
    private double _late, _secondsPerHour;
    private float _still;

    /// <summary>Where they are while something else than their day leads them: the player, or the bell. Null when they go about their day.</summary>
    public Vector3? Led { get; set; }
    public float LedYaw { get; set; }
    public bool LedWalks { get; set; }
    /// <summary>Meters a second while they walk along.</summary>
    public float LedPace { get; set; } = Stride;
    private Way? _march;
    private float _gone, _pace, _swinging;
    /// <summary>On the way to where they were sent.</summary>
    public bool Marches => _march is not null;
    /// <summary>On the way back to their day.</summary>
    public bool Back { get; set; }
    /// <summary>Hurt, and sitting it out.</summary>
    public bool Lies { get; set; }
    /// <summary>They are in a fight, where a creature takes their place, or haven't come back from it.</summary>
    public bool Away { get; set; }
    /// <summary>Where they sleep, or stand at night.</summary>
    public Vector2 Bed => _night.At;
    /// <summary>In the middle of a blow.</summary>
    public bool Busy => _swinging > 0;

    /// <summary>Go somewhere on foot, around whatever stands in the way.</summary>
    public void March(Vector2 to, float pace) { var from = Led ?? Position; _march = Way.ThroughGate(World, new Vector2(from.X, from.Z), to); _gone = 0; _pace = pace; Led = from; Back = false; }
    /// <summary>A new life begins: whatever they were on their way to is forgotten, and they are where the hour has them.</summary>
    public void Settled() { _march = null; Led = null; LedWalks = Back = Lies = Away = false; }
    /// <summary>A blow at somebody.</summary>
    public void Swing(Vector3 at) { LedYaw = YawTo(at - Position); Yaw = LedYaw; _swinging = 0.55f; Show("swing1", 0.05f); }

    public PersonDef Def { get; private set; } = null!;
    public string Called { get; private set; } = "";
    public float Tall { get; private set; } = 1;
    public Vector3 Head => Position + Vector3.Up * 1.55f * Tall;

    private int _turn;
    /// <summary>Somebody else has the post now, or the same person is back in a new life.</summary>
    public void Becomes(PersonDef def, string called) { Def = def; Called = called; Clothe(); }

    /// <summary>The Human's body in the color of their faction, until people get bodies of their own.</summary>
    internal static Color Tint(string faction) => faction switch { "the_crown" => new("6f87c9"), "temple_of_the_dawn" => new("e6c878"), "merchant_league" => new("6fa58c"), "elven_courts" => new("7fae5f"), "dwarf_holds" => new("b07b4a"), "beast_clans" => new("9a8a6c"), "slayers_lodge" => new("8a4a55"), _ => new("a86a5a") };

    public void Setup(World world, PersonDef def, string called, (Vector2, float) day, (Vector2, float) evening, (Vector2, float) night, int turn, Way[]? ways = null)
    {
        Def = def; Called = called; Name = def.Id; _turn = turn; (_day, _evening, _night) = (day, evening, night); _late = turn * 0.37 % 1 * 0.9; _secondsPerHour = world.Days.DayMinutes * 60 / WorldClock.Hours;
        _walks = [(Rises + _late, ways?[0] ?? Way.Between(world, _night.At, _day.At)), (Rests + _late, ways?[1] ?? Way.Between(world, _day.At, _evening.At)), (Sleeps + _late, ways?[2] ?? Way.Between(world, _evening.At, _night.At))];
        Load(world, "human", "idle", "walk", "run"); Clothe(); Show("idle"); Visible = false;
    }

    /// <summary>The same person in another world.</summary>
    internal void Into(World world) { World = world; Settled(); }

    private void Clothe() { var turn = _turn + Def.Written * 3; Tall = Def.Child ? 0.68f : 0.94f + turn * 7 % 10 * 0.012f; Model.Scale = Vector3.One * Tall; Dress(Parts, Def, turn); }
    /// <summary>The same clothes and size for whoever stands in for them.</summary>
    internal void Lend(IReadOnlyList<MeshInstance3D> parts, Node3D model) { model.Scale = Vector3.One * Tall; Dress(parts, Def, _turn + Def.Written * 3); }
    /// <summary>Whether they carry a blade: those whose work it is.</summary>
    internal static bool Armed(PersonDef d) => d.Role is "guard" or "guard_captain" or "road_warden";

    private static void Dress(IReadOnlyList<MeshInstance3D> parts, PersonDef def, int turn)
    {
        var tint = Tint(def.Faction).Lightened(turn * 3 % 5 * 0.05f); Material main = Look.Alive(Look.Plain(tint)), dark = Look.Alive(Look.Plain(tint.Darkened(0.35f))), pale = Look.Alive(Look.Plain(new Color("f0d9c8")));
        foreach (var part in parts)
        {
            var name = part.Name.ToString(); if (name.StartsWith("sword") && !Armed(def)) { part.Visible = false; continue; }
            if (name.StartsWith("sword")) continue;
            if (name.StartsWith("hair") || name.StartsWith("face")) part.VisibilityRangeEnd = Fine;
            if (name.StartsWith("face")) { part.Visible = true; continue; }
            for (var i = 0; i < part.Mesh.GetSurfaceCount(); i++) { var made = part.Mesh.SurfaceGetMaterial(i).ResourceName; part.SetSurfaceOverrideMaterial(i, name.StartsWith("hair") ? dark : made.EndsWith("skin") ? pale : made.EndsWith("trousers") || made.EndsWith("boots") ? dark : main); }
        }
    }

    /// <summary>Where they are at an hour, which way they look, whether they are walking there, and whether they are indoors.</summary>
    public (Vector2 At, float Yaw, bool Walks, bool Indoors) At(double hour)
    {
        var at = _night; var inside = Def.Night == "home";
        for (var i = _walks.Length - 1; i >= 0; i--)
        {
            var (leaves, by) = _walks[i]; if (hour < leaves) continue;
            var gone = (float)((hour - leaves) * _secondsPerHour) * Stride; at = i switch { 0 => _day, 1 => _evening, _ => _night };
            if (gone < by.Length) { var (p, way) = by.After(gone); return (p, Mathf.Atan2(way.X, way.Y), true, false); }
            inside = i == 2 && Def.Night == "home"; break;
        }
        return (at.At, Mathf.DegToRad(at.Facing), false, inside);
    }

    public void Step(float dt, double hour, Vector3 player, bool sneaks = false)
    {
        if (Away) { Visible = false; return; }
        var (at, yaw, walks, indoors) = At(hour); var pace = Stride; _swinging = Math.Max(0, _swinging - dt);
        if (_march is { } by)
        {
            _gone += _pace * dt; var (p, way) = by.After(_gone); Led = World.On(p.X, p.Y); LedYaw = Mathf.Atan2(way.X, way.Y); LedWalks = true; pace = _pace; if (_gone >= by.Length) { _march = null; LedWalks = false; }
        }
        if (Led is { } led) { (at, yaw, walks, indoors) = (new Vector2(led.X, led.Z), LedYaw, LedWalks, false); if (_march is null) pace = LedPace; }
        var gap = at.DistanceTo(new Vector2(player.X, player.Z));
        if (indoors || gap > Seen) { Visible = false; Position = World.On(at.X, at.Y); return; }
        var fresh = !Visible; Visible = true; var land = World.On(at.X, at.Y); Position = land with { Y = World.Floor(land + Vector3.Up * 0.5f) };
        // Whoever stands still looks up when someone comes close, unless they sneak up from behind.
        if (!walks && !Busy && !Lies && gap < 3.5f && !(sneaks && Mathf.RadToDeg(Facing.AngleTo((player - Position) with { Y = 0 })) >= Behind)) { yaw = YawTo(player - Position); _still = 1; } else _still = Mathf.MoveToward(_still, 0, dt);
        if (fresh) Yaw = yaw; else TurnToward(yaw, 4, dt);
        if (Lies) { if (Clip != "down") Show("down", 0.1f); } else if (!Busy) { var runs = walks && pace > 2.4f; Show(runs ? "run" : walks ? "walk" : "idle", 0.25f, runs ? pace / 5 / Tall : walks ? pace / 1.3f / Tall : 1); } Settle(dt);
    }

    /// <summary>So far from the way they look, in degrees, nobody hears a sneaking player come.</summary>
    private const float Behind = 75;
    /// <summary>Look at whoever is talking, at once.</summary>
    public void Face(Vector3 player) { Yaw = YawTo(player - Position); Show("idle", 0.2f); Settle(0); }
}

/// <summary>A way on foot around everything that was built, found once when the world is made.</summary>
public sealed class Way : Soulbound.World.IWay
{
    System.Numerics.Vector2 Soulbound.World.IWay.After(float meters) { var at = After(meters).At; return new(at.X, at.Y); }
    public const float Gap = 0.45f;
    private const float Cell = 0.75f;
    private static (World World, AStarGrid2D Grid)? _town;
    private readonly Vector2[] _points;
    public float Length { get; }
    /// <summary>False if there was no way around, and it goes straight.</summary>
    public bool Found { get; private init; } = true;
    public IReadOnlyList<Vector2> Points => _points;

    private Way(IEnumerable<Vector2> points) { _points = [.. points]; for (var i = 1; i < _points.Length; i++) Length += _points[i - 1].DistanceTo(_points[i]); }

    /// <summary>A way that is known already.</summary>
    public static Way Along(IEnumerable<Vector2> points) => new(points);

    public static Way Between(World world, Vector2 a, Vector2 b)
    {
        if (a.DistanceTo(b) < 0.1f) return new Way([a]); if (world.Towns?.Way(a, b) is { } there) return new Way(there);
        const float inside = Land.TownRadius - 3; AStarGrid2D grid;
        if (a.DistanceTo(Land.Town) < inside && b.DistanceTo(Land.Town) < inside)
        {
            if (_town?.World != world) _town = (world, Lay(world, new Rect2(Land.Town - Vector2.One * inside, Vector2.One * inside * 2)));
            grid = _town.Value.Grid;
        }
        else grid = Lay(world, new Rect2(a, Vector2.Zero).Expand(b).Grow(16));
        Vector2I In(Vector2 p) { var c = (Vector2I)(p / Cell).Round(); for (var r = 0; r < 4; r++) for (var x = -r; x <= r; x++) for (var y = -r; y <= r; y++) if (c + new Vector2I(x, y) is var n && grid.IsInBoundsv(n) && !grid.IsPointSolid(n)) return n; return c; }
        var found = grid.GetPointPath(In(a), In(b)); if (found.Length == 0) return new Way([a, b]) { Found = false };
        // Straighten it: from each point, go on to the last one that can be reached in a line.
        List<Vector2> all = [a, .. found, b], way = [a]; var at = 0;
        while (at < all.Count - 1) { var next = at + 1; for (var j = all.Count - 1; j > next; j--) if (Clear(world, all[at], all[j])) { next = j; break; } way.Add(all[next]); at = next; }
        return new Way(way);
    }

    /// <summary>From a place in the town to one outside its walls, or back: through the north gate. The walls themselves are not on the map the ways are found with.</summary>
    public static Way ThroughGate(World world, Vector2 a, Vector2 b)
    {
        Vector2 inside = Land.Town + new Vector2(0, -58), outside = Land.Town + new Vector2(0, -71); bool In(Vector2 p) => p.DistanceTo(Land.Town) < Land.TownRadius;
        if (In(a) == In(b)) return Between(world, a, b); var (first, then) = In(a) ? (inside, outside) : (outside, inside);
        return new Way([.. Between(world, a, first)._points, .. Between(world, then, b)._points]);
    }

    private static AStarGrid2D Lay(World world, Rect2 over)
    {
        var from = (Vector2I)(over.Position / Cell).Floor(); var size = (Vector2I)(over.Size / Cell).Ceil() + Vector2I.One;
        var grid = new AStarGrid2D { Region = new Rect2I(from, size), CellSize = Vector2.One * Cell, DiagonalMode = AStarGrid2D.DiagonalModeEnum.OnlyIfNoObstacles }; grid.Update();
        for (var x = 0; x < size.X; x++) for (var y = 0; y < size.Y; y++) { var c = from + new Vector2I(x, y); if (!world.Free((Vector2)c * Cell, Gap)) grid.SetPointSolid(c); }
        return grid;
    }

    private static bool Clear(World world, Vector2 a, Vector2 b) { var n = Mathf.CeilToInt(a.DistanceTo(b) / 0.3f); for (var i = 1; i < n; i++) if (!world.Free(a.Lerp(b, i / (float)n), Gap)) return false; return true; }

    /// <summary>Where someone is after so many meters, and which way they go.</summary>
    public (Vector2 At, Vector2 Way) After(float meters)
    {
        for (var i = 1; i < _points.Length; i++) { var part = _points[i - 1].DistanceTo(_points[i]); if (meters <= part && part > 1e-4f) return (_points[i - 1].Lerp(_points[i], meters / part), _points[i] - _points[i - 1]); meters -= part; }
        return (_points[^1], Vector2.Down);
    }
}
