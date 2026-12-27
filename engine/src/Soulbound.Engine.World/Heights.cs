using System.Numerics;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.World;

/// <summary>How high feet stand, for the frame's thread. It follows the news, so it always fits the ground that is drawn.</summary>
internal sealed class Heights
{
    private const int Side = GroundHeights.Side, Columns = GroundHeights.Columns;
    private const float Spacing = GroundHeights.Spacing;
    private readonly float[] _metres = new float[Columns * Columns * Side * Side];

    public void Clear() => Array.Clear(_metres);

    public void Take(GroundHeights column) => column.Metres.CopyTo(_metres, GroundHeights.Place(column.X, column.Z) * Side * Side);

    /// <summary>The same number as <see cref="WorldChanges.Ground.StandHeight"/>.</summary>
    public float At(float x, float z)
    {
        float gx = x / Spacing, gz = z / Spacing;
        int ix = (int)MathF.Floor(gx), iz = (int)MathF.Floor(gz);
        float fx = gx - ix, fz = gz - iz;
        float near = Sample(ix, iz) * (1 - fx) + Sample(ix + 1, iz) * fx, far = Sample(ix, iz + 1) * (1 - fx) + Sample(ix + 1, iz + 1) * fx;
        return near * (1 - fz) + far * fz;
    }

    private float Sample(int x, int z)
    {
        int cx = x >> 4, cz = z >> 4, place = GroundHeights.Place(cx, cz);
        return place < 0 ? 0 : _metres[(place * Side + z - (cz << 4)) * Side + x - (cx << 4)];
    }
}
