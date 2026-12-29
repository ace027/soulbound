using System.Numerics;

namespace Soulbound.World;

/// <summary>
/// The way of a spell or an arrow through the air. It flies straight, bends a little toward the one it was meant for, and stops at the first body it meets.
/// The game played alone and a server fly it with the same sums. Walls and what a hit does are up to the caller.
/// </summary>
public sealed class Flight(Vector3 at, Vector3 way, float left)
{
    /// <summary>Meters of give around a body, and how sharply it can turn, in radians a second.</summary>
    public const float Thick = 0.22f, Bend = 2.2f;

    public Vector3 At { get; set; } = at;
    /// <summary>One meter the way it flies.</summary>
    public Vector3 Way { get; set; } = way;
    /// <summary>Meters it still has.</summary>
    public float Left { get; set; } = left;

    /// <summary>Turn toward whoever it was meant for, if they are still ahead of it.</summary>
    public void Turn(Vector3 toward, float dt)
    {
        var want = Space.Unit(toward - At); if (Space.Dot(Way, want) > 0.5f) Way = Space.Unit(Space.Slerp(Way, want, Math.Clamp(Bend * dt / MathF.Max(Space.Angle(Way, want), 0.001f), 0, 1)));
    }

    /// <summary>How far it comes in this time.</summary>
    public float Meters(float speed, float dt) => MathF.Min(speed * dt, Left);

    /// <summary>Whether a body stands between two points, and how far along: it is an upright pillar around its middle. Returns null, or the share of the way.</summary>
    /// <param name="stands">Where its feet are.</param>
    /// <param name="middle">How high its middle is, in the world.</param>
    /// <param name="tall">Meters from its middle to its top.</param>
    public static float? Meets(Vector3 from, Vector3 to, Vector3 stands, float bulk, float middle, float tall)
    {
        float x = to.X - from.X, z = to.Z - from.Z, length = x * x + z * z, ox = stands.X - from.X, oz = stands.Z - from.Z;
        var share = length < 1e-8f ? 0 : Math.Clamp((ox * x + oz * z) / length, 0, 1); var y = from.Y + (to.Y - from.Y) * share; ox -= x * share; oz -= z * share;
        return MathF.Sqrt(ox * ox + oz * oz) > MathF.Min(bulk, 0.7f) + Thick || MathF.Abs(y - middle) > tall + Thick ? null : share;
    }
}
