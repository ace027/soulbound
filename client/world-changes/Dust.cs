using System.Numerics;

namespace Soulbound.WorldChanges;

/// <summary>Dust where something broke. Position in centimetres.</summary>
/// <param name="Spread">How far from the middle puffs start, in centimetres.</param>
public readonly record struct DustCloud(int X, int Y, int Z, int Spread)
{
    /// <summary>Puffs in a cloud, and seconds until the last one is gone.</summary>
    public const int Puffs = 12;
    public const float Life = 1.4f;

    /// <summary>One puff: a soft round spot that faces the camera, sRGB (0.62, 0.55, 0.46). It doesn't cast a shadow.</summary>
    /// <param name="age">Seconds since the update arrived.</param>
    public (Vector3 Position, float Radius, float Opacity) Puff(int puff, float age)
    {
        float t = Math.Clamp(age / Life, 0, 1);
        // Steps around the golden angle spread the puffs evenly.
        float angle = puff * 2.39996f, far = MathF.Sqrt((puff + 0.5f) / Puffs) * (Spread / 100f + 1.2f * t);
        var middle = new Vector3(X, Y, Z) / 100;
        var position = middle + new Vector3(MathF.Cos(angle) * far, 0.3f + (0.4f + 0.1f * (puff % 5)) * 2 * t, MathF.Sin(angle) * far);
        return (position, 0.5f + 1.1f * t, 0.55f * (1 - t) * MathF.Min(1, t * 12));
    }
}
