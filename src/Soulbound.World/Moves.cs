using System.Numerics;

namespace Soulbound.World;

public enum Shape : byte { Lane, Cone, Circle }

/// <summary>One attack. The mark shows for WindUp seconds, then the blow lands Impact seconds into the strike.</summary>
public sealed record Move(string WindClip, string? StrikeClip, Shape Shape, float Length, float Width, float WindUp, float Impact, float Seconds)
{
    /// <summary>How near the player must be to start it, and how near is too near.</summary>
    public float From { get; init; } = 2.9f;
    public float TooNear { get; init; }
    public float WindSpeed { get; init; } = 1;
    /// <summary>Meters a second it rushes forward while striking.</summary>
    public float Lunge { get; init; }
    /// <summary>Seconds it stands open afterwards.</summary>
    public float Open { get; init; }
    /// <summary>A blade or a body. Anything else can be guarded against, but not parried.</summary>
    public bool Melee { get; init; } = true;
    /// <summary>A dragon's breath. Some resist that and nothing else.</summary>
    public bool Breath { get; init; }
    /// <summary>The mark lies under the player, not in front of the creature.</summary>
    public bool Under { get; init; }
    public bool Bolt { get; init; }
    public bool Star { get; init; }
    public int? Slash { get; init; }
    /// <summary>The color of its mark: red, green and blue as six digits.</summary>
    public string Tint { get; init; } = "ff5c38";

    /// <summary>Whether a blow laid down here, facing this way, reaches a body that stands there, with a little give for the width of the body. The game draws the same shape as a warning, so the two can't disagree.</summary>
    public bool Reaches(Vector3 from, float yaw, Vector3 body) => Reaches(Shape, Length, Width, from, yaw, body);

    /// <summary>Width is meters across for a lane and degrees to each side for a cone. A circle lies around the point, the others run forward from it.</summary>
    public static bool Reaches(Shape shape, float length, float width, Vector3 from, float yaw, Vector3 body)
    {
        const float give = 0.25f, degrees = 180 / MathF.PI; var to = body - from; var f = Space.Facing(yaw); float x = to.X * f.Z - to.Z * f.X, z = to.X * f.X + to.Z * f.Z, r = MathF.Sqrt(x * x + z * z);
        return shape switch
        {
            Shape.Lane => MathF.Abs(x) < width / 2 + give && z > -0.3f && z < length + give,
            Shape.Cone => r < length + give && (r < 0.6f || MathF.Abs(MathF.Atan2(x, z) * degrees) < width + give / r * degrees),
            _ => r < length + give,
        };
    }
}
