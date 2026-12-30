using System.Numerics;

namespace Soulbound.Played;

/// <summary>What a step of a player's body brought with it.</summary>
/// <param name="Why">Why no body can have gone there, or null if one can.</param>
/// <param name="Fell">The meters it came down, if it just landed from more than a step.</param>
/// <param name="Water">How deep the water is where it is now.</param>
internal readonly record struct Tread(string? Why, float Fell = 0, float Water = 0);

/// <summary>
/// Where a player's body is between the ground and the sky. Their own game says how high it stands. This knows the ground, and says whether a body can be there: nobody walks through a wall, climbs a cliff, stays in the air or reaches the ground without having fallen.
/// Each rule leaves a little room, because the game eases a body over uneven ground and messages come only twenty or thirty times a second.
/// </summary>
internal sealed class Legs(Terrain land, BodyNumbers body, float tall)
{
    /// <summary>A body this close to what is under it stands on it.</summary>
    private const float Near = 0.6f;
    /// <summary>How far a slope may rise for each meter, a little more than the steepest one that can be stood on.</summary>
    private const float Rise = 1.35f;
    /// <summary>How much lower than the ground the game may draw a body that runs uphill.</summary>
    private const float Eased = 0.35f;
    /// <summary>Half as wide as a body is.</summary>
    private const float Wide = 0.35f;
    /// <summary>For so many seconds after a jump the server can still learn what it left from.</summary>
    private const float Fresh = 0.1f;
    private float _climbs = Near;
    private (double At, float From, float Speed, float Early)? _air;

    /// <summary>Where the feet are.</summary>
    public float Height { get; private set; }
    /// <summary>What is under them.</summary>
    public float Floor { get; private set; }
    public bool Aloft { get; private set; }
    /// <summary>It jumped and is still on the way up, even if the ground is near.</summary>
    public bool Rises => _air is { Speed: > 0 };
    /// <summary>The highest place since it last stood.</summary>
    public float Top { get; private set; }
    public bool Deep { get; private set; }
    public bool Under { get; private set; }
    public float Lift => Deep ? 0 : MathF.Max(0, Height - Floor);
    /// <summary>In deep water a body floats with its head out.</summary>
    private float Shoulders => 1.4f * tall;

    /// <summary>It stands here now, whatever was before.</summary>
    public void Stand(Vector2 at, float? height = null)
    {
        Floor = land.Under(new(at.X, height ?? land.Height(at.X, at.Y), at.Y)); Height = Top = Math.Max(Floor, height ?? Floor); Aloft = Height > Floor + Near; _climbs = Near; _air = null; _held = null; _clung = 0; Wade(at, true); if (Deep) Aloft = false;
    }

    /// <summary>What it leaves the ground from. A body that stands counts from the ground itself, or the room left for uneven steps would lift it twice.</summary>
    private float From => Aloft || Deep ? Height : MathF.Min(Height, Floor + 0.1f);

    /// <summary>It jumps, from the ground or in the air.</summary>
    /// <param name="early">Seconds by which it may have begun before that: a game that draws a long frame moves the body for all of it and speaks of the press at its end.</param>
    public void Jump(double at, double early = 0) => _air = (at, From, body.JumpSpeed, (float)Math.Clamp(early, 0, 0.25));

    /// <summary>
    /// Whoever comes down may have landed on the rim of something and jumped off it in the next frame, before their game said where they were. If there is such a rim under the feet, they stand on it now.
    /// </summary>
    /// <returns>How far it came down, or null if there is nothing to land on.</returns>
    public float? Touch(Vector2 at, double when)
    {
        if (!Aloft || Deep || Climbs(when) || Edge(at, Height) is not { } rim) return null;
        var fell = Math.Max(0, Top - rim); Floor = rim; Top = Height; Aloft = _spared = false; _air = null; _climbs = Near; return fell;
    }

    /// <summary>
    /// The last step was refused, so its game puts the body back where it was. Its fall starts anew there, once the game has heard of it, and no higher than it is. That works once in each flight: whoever is refused again comes down at once, so nobody glides from one refusal to the next.
    /// </summary>
    /// <returns>How far it came down.</returns>
    public float Refused(double at)
    {
        if (!Aloft) return 0; if (!_spared) { _spared = true; if (_held is not null) _held = (at + 0.3, Height - Near); _air = (at + 0.3, Height - Near, 0, 0); return 0; }
        var fell = Top - Floor; Height = Top = Floor; Aloft = _spared = false; _air = null; _climbs = Near; return fell;
    }
    private bool _spared;

    /// <summary>How fast this body glides down, in meters a second, or null if it only falls. For a birthright that has awakened.</summary>
    public double? Glides { get; set; }
    /// <summary>For how many seconds of a flight it can run along a wall.</summary>
    public double Clings { get; set; }
    /// <summary>What a glide or a wall can have held the body up from: where it was, and never higher than it can have been. A glide may begin at any moment, so this follows every fall.</summary>
    private (double At, float From)? _held;
    private double _clung, _then;
    /// <summary>A body this close to a wall can run along it.</summary>
    private const float Beside = 0.9f;

    private bool AtWall(Vector2 at, float height)
    {
        var middle = new Vector3(at.X, height + 0.9f * tall, at.Y); for (var i = 0; i < 8; i++) { var (z, x) = MathF.SinCos(i * MathF.PI / 4); if (!land.Clear(middle, middle + new Vector3(x, 0, z) * Beside)) return true; }
        return false;
    }

    /// <summary>From one place to the next.</summary>
    /// <param name="height">How high the feet are, or not a number for somebody who says no more than that they are on the ground.</param>
    /// <param name="sinks">In water this body walks on the bottom.</param>
    /// <param name="carried">Something put it there at once. It may be anywhere, if it can stand there.</param>
    public Tread Step(Vector2 from, Vector2 to, float height, double at, bool sinks, bool carried = false)
    {
        var far = Vector2.Distance(from, to); var said = !float.IsNaN(height); var floor = land.Under(new(to.X, (said ? height : Height) + Eased, to.Y)); if (!said) height = floor; if (!float.IsFinite(height) || height < floor - Near - far * Rise / 2) return new("under the ground");
        var level = land.Water(to.X, to.Y); var swims = !sinks && level - floor > Shoulders - 0.05f && height <= level - Shoulders + (Deep ? Near : 0.15f);
        var up = height - Height; var climbs = _climbs + far * Rise; var air = _air;
        if (!carried && !swims)
        {
            // Off the ground a body rises and falls as gravity has it, from where it left or last jumped.
            // Whoever still stands may leave an edge now, or be on the way up from a jump that began a moment ago.
            var stands = height <= floor + Near;
            // It may have landed on something higher and jumped again from there since its game last spoke. Then it left from what is under it here, as far as its height now allows.
            if (air is { Speed: > 0 } left && (float)(at - left.At) is >= 0 and < Fresh and var since && (stands ? floor : Edge(to, height)) is { } off) air = left with { From = MathF.Max(left.From, MathF.Min(off, height - left.Speed * since + body.Gravity * since * since / 2)) };
            if (!stands && !Aloft) { var edge = (At: at, From, Speed: 0f, Early: 0f); if (air is not { } jump || Risen(edge, 0) > Risen(jump, (float)(at - jump.At))) air = edge; }
            var most = air is { } a ? Risen(a, (float)Math.Max(0, at - a.At)) : float.NegativeInfinity;
            if (!stands && (Glides is not null || Clings > 0))
            {
                // It comes down no faster than a glide would, so it glides or runs along a wall, and a fall begins anew from here.
                var dt = Math.Max(0, at - _then); var from1 = _held ??= Aloft ? (_then, Height) : (air?.At ?? _then, From); var held = float.NegativeInfinity; var slow = Height - height <= (Glides ?? 0) * 1.3 * dt + 0.02 && !Climbs(at);
                if (Glides is { } falls) held = from1.From - (float)(falls * Math.Max(0, at - from1.At)); else if (slow && AtWall(to, height) && (_clung += dt) <= Clings + Fresh) held = from1.From;
                var real = Math.Max(held, most - Near); most = Math.Max(most, held + Near);
                if (height <= most) { _held = (at, Math.Min(height, real)); if (slow && held > float.NegativeInfinity) { air = (at, _held.Value.From, -(float)(Glides ?? 0), 0); Top = height; } }
            }
            if (!stands && height > most && Edge(to, height) is { } edges) { floor = edges; stands = true; }
            if (stands) { if (up > climbs && height > Math.Max(most, Deep ? Height + 1 : most)) return new("too steep"); } else if (height > most) return new("in the air");
        }
        if (!carried && !land.Passes(new(from.X, Height, from.Y), new(to.X, height, to.Y), tall)) return new("a wall");

        _then = at; var top = Math.Max(Top, height); var stood = !Aloft && !Deep; var fell = 0f; _climbs = up > climbs ? Near : Math.Min(Near, climbs - Math.Max(0, up)); Height = height; Floor = floor;
        if (swims) { if (Aloft && !Deep) fell = top - level; Aloft = _spared = false; _air = null; Top = height; }
        else if (height > floor + Near) { Aloft = true; _air = air; Top = top; }
        else
        {
            // Whoever walks down a slope hasn't fallen. Whoever is suddenly far below has, even if they never spoke of the air between.
            if (carried) fell = 0; else if (!stood && Aloft || stood && -up > Near + far * Rise) fell = top - Math.Max(floor, level);
            Aloft = _spared = false; Top = height; if (air is { Speed: > 0 }) _air = air; if (!Climbs(at)) _air = null;   // on the way up a slope can rise as fast as the body does
        }
        if (!Aloft) { _held = null; _clung = 0; }
        return new(null, Math.Max(0, fell), Math.Max(0, Wade(to, false)));
    }

    /// <summary>A body is round and has some width, so it can rest on the rim of something, a railing for instance, while its middle is already past it. The height of that rim, if there is one.</summary>
    private float? Edge(Vector2 at, float height)
    {
        for (var i = 0; i < 16; i++) { var (z, x) = MathF.SinCos(i * MathF.PI / 4); var wide = i < 8 ? Wide : Wide / 2; if (land.Under(new(at.X + x * wide, height, at.Y + z * wide)) is var rim && height <= rim + Near) return rim; }
        return null;
    }

    /// <summary>A jump still carries it up. One that may have begun earlier may be over earlier too.</summary>
    private bool Climbs(double at) => _air is { Speed: > 0 } up && at - up.At + up.Early < up.Speed / body.Gravity;

    /// <summary>The highest it can be after this long.</summary>
    private float Risen((double At, float From, float Speed, float Early) air, float t) { t = Math.Clamp(air.Speed / body.Gravity, t, t + air.Early); return air.From + air.Speed * t - body.Gravity * t * t / 2 + Near; }

    /// <summary>How deep the water is here, and whether it carries the body and closes over its head. As the game has it.</summary>
    private float Wade(Vector2 at, bool first)
    {
        var level = land.Water(at.X, at.Y); var depth = level - Floor; var rest = level - Shoulders;
        Deep = depth > Shoulders + (Deep && !first ? -0.02f : 0.05f) && Height <= rest + (Deep || first ? Near : 0.15f); Under = depth > 0 && level > Height + 1.55f * tall; return depth;
    }
}
