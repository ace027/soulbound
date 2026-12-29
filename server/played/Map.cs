using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Soulbound.Played;

public enum Shape : byte { Lane, Cone, Circle }

/// <summary>One attack of a kind of creature. What each number means is explained in the game: client/game/scripts/Kinds.cs.</summary>
public sealed record Move(Shape Shape, float Length, float Width, float WindUp, float Impact, float Seconds, float From, float TooNear, float Lunge, float Open, bool Melee)
{
    /// <summary>Whether a blow from here, facing this way, reaches a body that stands there. The same shape as the mark the game draws (Mark.cs).</summary>
    public bool Reaches(Vector2 from, float yaw, Vector2 body)
    {
        const float give = 0.25f; var to = body - from; var f = Flat.Facing(yaw); float x = to.X * f.Y - to.Y * f.X, z = Vector2.Dot(to, f), r = to.Length();
        return Shape switch
        {
            Shape.Lane => MathF.Abs(x) < Width / 2 + give && z > -0.3f && z < Length + give,
            Shape.Cone => r < Length + give && (r < 0.6f || MathF.Abs(MathF.Atan2(x, z)) * 180 / MathF.PI < Width + give / r * 180 / MathF.PI),
            _ => r < Length + give,
        };
    }
}

/// <summary>How a kind of creature moves and attacks.</summary>
public sealed record Kind(string Id, float Scale, float Bulk, float Walk, float Run, float Turn, float Notice, float GiveUp, float Warns, float Returns, float Roams, bool FourLegs, Move[] Moves);

/// <summary>How a player's body moves, and how far their blows reach.</summary>
public sealed record BodyNumbers(float Run, float Sprint, float Gravity, float JumpSpeed, float SwingReach, float SwingHalfAngle, float StrikeFrom, float Shuffle, float DodgeFast, float DodgeSlow, float[] HitAt, float StrikeWind, float StrikeFall, int TrainedLevel)
{
    [JsonIgnore] public float StrikeAt => StrikeWind + StrikeFall;
}

public sealed record Home(string Kind, Vector2 At);

/// <summary>Angles and directions on the ground, as the game has them: x and z, and a yaw of 0 looks along z.</summary>
public static class Flat
{
    public static Vector2 Facing(float yaw) => new(MathF.Sin(yaw), MathF.Cos(yaw));
    public static float YawTo(Vector2 way) => MathF.Atan2(way.X, way.Y);
    /// <summary>The way from one angle to another, the short way around.</summary>
    public static float Between(float from, float to) => MathF.IEEERemainder(to - from, MathF.Tau);
    public static float Turn(float yaw, float to, float rate, float dt) => yaw + Math.Clamp(Between(yaw, to), -rate * dt, rate * dt);
    /// <summary>How many degrees off the way it faces something lies.</summary>
    public static double Off(float yaw, Vector2 way) => way.LengthSquared() < 1e-6f ? 0 : MathF.Abs(Between(yaw, YawTo(way))) * 180 / MathF.PI;
    public static Vector2 Unit(Vector2 v) => v.LengthSquared() < 1e-8f ? Vector2.Zero : Vector2.Normalize(v);
    public static float Toward(float from, float to, float by) => MathF.Abs(to - from) <= by ? to : from + MathF.Sign(to - from) * by;
}

/// <summary>The open Sunfields as the server knows them: flat, with what is solid, and where creatures live. The game writes the file ("--map=FILE"), so its numbers have one home. Tests can change who lives here and where players start, <c>with</c> the rest as it is.</summary>
public sealed record Map
{
    private const float Square = 8;
    private readonly Dictionary<(int, int), List<Vector3>> _near = [];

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
    public Kind[] Kinds { get; init; } = [];
    /// <summary>x, z and radius of everything solid.</summary>
    public Vector3[] Solid { get; init; } = [];

    public Kind Kind(string id) => Array.Find(Kinds, k => k.Id == id) ?? throw new ArgumentException($"no {id} lives here");

    public static Map Load(string file) => Read(File.ReadAllText(file));
    public static Map Load() { using var r = new StreamReader(typeof(Map).Assembly.GetManifestResourceStream("sunfields.json")!); return Read(r.ReadToEnd()); }

    public static Map Read(string json)
    {
        var map = JsonSerializer.Deserialize<Map>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(), new Pair(), new Triple() } })!;
        foreach (var s in map.Solid)
            for (var x = Cell(s.X - s.Z - 1); x <= Cell(s.X + s.Z + 1); x++) for (var y = Cell(s.Y - s.Z - 1); y <= Cell(s.Y + s.Z + 1); y++)
                { if (!map._near.TryGetValue((x, y), out var here)) map._near[(x, y)] = here = []; here.Add(s); }
        return map;
    }

    private static int Cell(float v) => (int)MathF.Floor(v / Square);

    /// <summary>Ground wild creatures don't enter: the town, and a circle around the shrine.</summary>
    public bool Safe(Vector2 p) => Vector2.Distance(p, Town) < TownRadius + 3 || p.Length() < ShrineRadius;

    /// <summary>Keep a body out of trees, rocks and buildings, and inside the region.</summary>
    /// <param name="radius">At most 1 m.</param>
    public Vector2 Around(Vector2 at, float radius)
    {
        if (_near.TryGetValue((Cell(at.X), Cell(at.Y)), out var here)) foreach (var s in here) at = Out(at, new(s.X, s.Y), s.Z + radius);
        return Within(at);
    }

    /// <summary>Keep a creature out of what is solid, the deep water and safe ground.</summary>
    public Vector2 Clear(Vector2 at, float radius)
    {
        at = Around(at, radius);
        if (Deep.Length > 0 && Vector2.Distance(at, Deep[Deep.Length / 2]) < 70) foreach (var p in Deep) at = Out(at, p, DeepRadius + radius);
        return Within(Out(Out(at, Town, TownRadius + 3 + radius), Vector2.Zero, ShrineRadius + radius));
    }

    public Vector2 Within(Vector2 at) { var off = at - Middle; return off.Length() <= PlayRadius ? at : Middle + Vector2.Normalize(off) * PlayRadius; }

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
}
