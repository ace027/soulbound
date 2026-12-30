using System.Numerics;

namespace Soulbound.World;

/// <summary>
/// Angles and directions as the game has them: y is up, and a yaw of 0 looks along z.
/// Every sum is written out in one order, because the same seed must give the same play in the game and on a server, and the processor's own vector commands may add up in another.
/// </summary>
public static class Space
{
    public const float Tau = MathF.PI * 2;
    public static Vector3 Up => Vector3.UnitY;

    public static Vector3 Flat(Vector3 v) => v with { Y = 0 };
    public static float LengthSquared(Vector3 v) => v.X * v.X + v.Y * v.Y + v.Z * v.Z;
    public static float Length(Vector3 v) => MathF.Sqrt(LengthSquared(v));
    public static float Distance(Vector3 a, Vector3 b) => Length(b - a);
    /// <summary>One meter that way, or nothing if there is no way.</summary>
    public static Vector3 Unit(Vector3 v) { var far = LengthSquared(v); if (far == 0) return Vector3.Zero; far = MathF.Sqrt(far); return new(v.X / far, v.Y / far, v.Z / far); }

    public static float Dot(Vector3 a, Vector3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    public static Vector3 Cross(Vector3 a, Vector3 b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
    /// <summary>The angle between two ways.</summary>
    public static float Angle(Vector3 a, Vector3 b) => MathF.Atan2(Length(Cross(a, b)), Dot(a, b));
    /// <summary>Part of the way from one direction to another, along the arc between them.</summary>
    public static Vector3 Slerp(Vector3 a, Vector3 b, float share)
    {
        var axis = Cross(a, b); var far = Length(axis); if (far == 0) return a + (b - a) * share; axis = new(axis.X / far, axis.Y / far, axis.Z / far);
        var angle = Angle(a, b) * share; var (sin, cos) = MathF.SinCos(angle); var side = Cross(axis, a); return new(a.X * cos + side.X * sin, a.Y * cos + side.Y * sin, a.Z * cos + side.Z * sin);
    }

    public static Vector3 Facing(float yaw) => new(MathF.Sin(yaw), 0, MathF.Cos(yaw));
    public static float YawTo(Vector3 way) => MathF.Atan2(way.X, way.Z);
    /// <summary>The way from one angle to another, the short way around.</summary>
    public static float Between(float from, float to) { var off = (to - from) % Tau; return 2 * off % Tau - off; }
    public static float Turn(float yaw, float to, float rate, float dt) => yaw + Math.Clamp(Between(yaw, to), -rate * dt, rate * dt);
    /// <summary>How many degrees off the way it faces something lies: 0 is right in front, 180 right behind.</summary>
    public static float Off(float yaw, Vector3 way) => MathF.Abs(Around(yaw, way));
    /// <summary>The same, and to which side: above 0 where angles grow, below 0 on the other.</summary>
    public static float Around(float yaw, Vector3 way)
    {
        way = Flat(way); if (LengthSquared(way) < 1e-6f) return 0;
        var f = Facing(yaw); return MathF.Atan2(f.Z * way.X - f.X * way.Z, f.X * way.X + f.Z * way.Z) * (180 / MathF.PI);
    }

    public static float Toward(float from, float to, float by) => MathF.Abs(to - from) <= by ? to : from + MathF.Sign(to - from) * by;
    /// <summary>Come closer to something, quickly at first. <paramref name="rate"/> says how quickly.</summary>
    public static float Ease(float from, float to, float rate, float dt) => from + (to - from) * (1 - MathF.Exp(-rate * dt));
}
