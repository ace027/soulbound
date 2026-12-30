namespace Soulbound.Rules;

public enum ThingKind { Tree, GoldTree, Bush, Rock, Glow }

/// <summary>Something that grows or lies on the land. A glow is a crystal of the Underdeep that gives light.</summary>
/// <param name="Solid">How thick it is for whoever runs into it. 0 for what gives way.</param>
public readonly record struct WorldThing(ThingKind Kind, double X, double Z, double Size, double Solid);

/// <summary>
/// Trees, bushes and rocks, worked out for one square of the land at a time, so whoever needs a place asks only for the squares around it. The same seed puts them in the same spots on every machine.
/// Squares are counted from the middle of the hand-made patch, which has its own.
/// </summary>
public static class WorldScenery
{
    public const double Square = 128;
    private const int Rows = 18;   // one try about every 7 meters

    /// <summary>How much of a land's ground is wooded, bushy and stony, and how many of its trees are golden.</summary>
    private static readonly Dictionary<string, (double Trees, double Bushes, double Rocks, double Gold)> Kinds = new()
    {
        ["sunfields"] = (.05, .02, .006, .45), ["verdant_deep"] = (.34, .10, .010, .03), ["saltmarch"] = (.03, .07, .010, .05), ["spire_peaks"] = (.05, .02, .050, .02), ["gloamfen"] = (.16, .11, .008, 0), ["hollow_barrows"] = (.05, .05, .030, .10),
        ["frostreach"] = (.05, 0, .035, 0), ["shardwastes"] = (0, .010, .045, 0), ["ashlands"] = (0, 0, .060, 0), ["underdeep"] = (0, .016, .040, 0), ["riftlands"] = (.008, .010, .060, 0), ["stormcrown"] = (.02, .04, .045, .15), [LandSet.Wellspring] = (.03, .05, .010, .50),
    };

    public static List<WorldThing> In(WorldGround g, int column, int row)
    {
        var found = new List<WorldThing>(); double x0 = g.Patch.X + column * Square, z0 = g.Patch.Z + row * Square; if (x0 + Square < 0 || z0 + Square < 0 || x0 > g.Width || z0 > g.Depth && (!g.IsDeep(z0) || z0 > g.DeepFrom + g.Depth)) return found;
        var seed = g.World.Facts.Seed; var places = g.Places.Where(p => Off(p.X - x0 - Square / 2, p.Z - z0 - Square / 2) < p.Radius + 110).ToList(); var step = Square / Rows; var square = ((long)(row + 5000) * 10000 + column + 5000) * Rows * Rows;
        for (var i = 0; i < Rows * Rows; i++)
        {
            double Draw(string what) => SeedDraw.Share(seed, what, square + i); var roll = Draw("thing.kind"); if (roll > .8) continue;   // no land is fuller than that
            double x = x0 + (i % Rows + Draw("thing.x")) * step, z = z0 + (i / Rows + Draw("thing.z")) * step; if (Off(x - g.Patch.X, z - g.Patch.Z) < g.Patch.Radius || !Kinds.TryGetValue(g.LandAt(x, z), out var k)) continue;
            var thick = k.Trees * Math.Clamp(.55 + 1.6 * g.Clump(x, z), .04, 2.2); var kind = roll < thick ? Draw("thing.gold") < k.Gold ? ThingKind.GoldTree : ThingKind.Tree : roll < thick + k.Bushes ? g.IsDeep(z) ? ThingKind.Glow : ThingKind.Bush : roll < thick + k.Bushes + k.Rocks ? ThingKind.Rock : (ThingKind?)null; if (kind is not { } what) continue;
            if (g.WayGap(x, z) < 5 || g.RiverGap(x, z) < 3 || places.Exists(p => Off(p.X - x, p.Z - z) < p.Radius + 5) || !g.Standable(x, z)) continue;
            var size = Draw("thing.size"); found.Add(what switch { ThingKind.Bush or ThingKind.Glow => new(what, x, z, .8 + .8 * size, 0), ThingKind.Rock => new(what, x, z, .6 + 1.3 * size, .8 * (.6 + 1.3 * size)), _ => new(what, x, z, .9 + .8 * size, .42 * (.9 + .8 * size)) });
        }
        return found;
    }

    private static double Off(double x, double z) => Math.Sqrt(x * x + z * z);
}
