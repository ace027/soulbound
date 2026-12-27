using System.Numerics;

namespace Soulbound.Engine.Renderer;

/// <summary>Tests against six planes that face inwards, from Projection.Planes.</summary>
public static class Culling
{
    public static bool Sees(ReadOnlySpan<Vector4> planes, Vector3 center, float radius)
    {
        var point = new Vector4(center, 1);
        foreach (var p in planes)
            if (Vector4.Dot(p, point) < -radius) return false;
        return true;
    }

    /// <summary>For a box, given its center and half its size.</summary>
    public static bool Sees(ReadOnlySpan<Vector4> planes, Vector3 center, Vector3 half)
    {
        var point = new Vector4(center, 1);
        foreach (var p in planes)
            if (Vector4.Dot(p, point) < -Vector3.Dot(Vector3.Abs(new Vector3(p.X, p.Y, p.Z)), half)) return false;
        return true;
    }

    /// <summary>
    /// Planes of a shadow slice. Things nearer to the sun than the slice still cast shadows into it,
    /// so the side towards the sun stays open.
    /// </summary>
    public static void SlicePlanes(in Matrix4x4 viewProjection, Span<Vector4> six)
    {
        Contracts.Projection.Planes(viewProjection, six);
        six[5] = new Vector4(0, 0, 0, 1);
    }
}
