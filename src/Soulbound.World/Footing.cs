using Soulbound.Rules;

namespace Soulbound.World;

/// <summary>Where wild creatures may walk on the land of a seed: not through trees and rocks, into deep water, or into a haven.</summary>
/// <param name="things">What stands in one square of <see cref="WorldScenery"/>, or null where nobody has worked that out yet.</param>
public sealed class Footing(WorldGround ground, Func<int, int, IReadOnlyList<WorldThing>?> things)
{
    /// <summary>A creature wades this deep, and no deeper.</summary>
    public const double Wades = 0.7;
    /// <summary>How far outside of a haven's walls its safe ground goes.</summary>
    private const double Outside = 3;
    private readonly (double X, double Z, double Radius)[] _safe = [.. ground.Places.Where(p => p.Kind is PlaceKind.Haven or PlaceKind.Wellspring).Select(p => p.Kind == PlaceKind.Haven && p.Land == ground.Patch.Land ? ground.Home : (p.X, p.Z, p.Radius))];

    /// <summary>Ground that wild creatures don't enter.</summary>
    public bool Safe(double x, double z) { foreach (var p in _safe) if (Off(x - p.X, z - p.Z) < p.Radius + Outside) return true; return false; }

    public bool TooDeep(double x, double z) => ground.Water(x, z) is { } water && water - ground.Height(x, z) > Wades;

    /// <summary>The nearest place where a body of this size stands clear.</summary>
    public (double X, double Z) Clear(double x, double z, double radius)
    {
        void Out(double fromX, double fromZ, double least)
        {
            double dx = x - fromX, dz = z - fromZ, off = Off(dx, dz); if (off >= least) return; if (off < .001) (dx, dz, off) = (1, 0, 1); (x, z) = (fromX + dx / off * least, fromZ + dz / off * least);
        }
        int column = Square(x - ground.Patch.X), row = Square(z - ground.Patch.Z);
        for (var j = row - 1; j <= row + 1; j++) for (var i = column - 1; i <= column + 1; i++)
            {
                double left = ground.Patch.X + i * WorldScenery.Square, top = ground.Patch.Z + j * WorldScenery.Square, near = radius + 3; if (x < left - near || z < top - near || x > left + WorldScenery.Square + near || z > top + WorldScenery.Square + near) continue;
                if (things(i, j) is { } here) for (var n = 0; n < here.Count; n++) if (here[n] is { Solid: > 0 } t) Out(t.X, t.Z, t.Solid + radius);
            }
        foreach (var p in _safe) Out(p.X, p.Z, p.Radius + Outside + radius);
        if (!TooDeep(x, z)) return (x, z);
        for (var far = 1.0; far <= 16; far *= 2) for (var n = 0; n < 8; n++) { var (dx, dz) = Ways[n]; if (!TooDeep(x + dx * far, z + dz * far)) return (x + dx * far, z + dz * far); }
        return (x, z);
    }

    /// <summary>
    /// The nearest place where people can stand to work: it falls so little that nobody slides away, and in <paramref name="water"/> it is shallow. Where there is none, it is the place itself.
    /// </summary>
    public (double X, double Z) Level(double x, double z, bool water = false)
    {
        bool Good(double a, double b) => Math.Max(Math.Abs(ground.Height(a + 1.5, b) - ground.Height(a - 1.5, b)), Math.Abs(ground.Height(a, b + 1.5) - ground.Height(a, b - 1.5))) < 3 * Gentle && ground.Water(a, b) is var level && (water ? level - ground.Height(a, b) is > .2 and < Wades : level is null);
        if (Good(x, z)) return (x, z); for (var far = 1.5; far <= 24; far += 1.5) foreach (var (dx, dz) in Ways) if (Good(x + dx * far, z + dz * far)) return (x + dx * far, z + dz * far); return (x, z);
    }

    /// <summary>How much ground may fall per meter where people stand to work, about 19 degrees each way.</summary>
    private const double Gentle = .35;
    private const double Half = 0.70710678118654752;
    private static readonly (double, double)[] Ways = [(1, 0), (0, 1), (-1, 0), (0, -1), (Half, Half), (-Half, Half), (-Half, -Half), (Half, -Half)];
    private static int Square(double at) => (int)Math.Floor(at / WorldScenery.Square);
    private static double Off(double x, double z) => Math.Sqrt(x * x + z * z);
}
