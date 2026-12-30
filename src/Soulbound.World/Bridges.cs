using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.World;

/// <summary>
/// A plain deck from bank to bank with a ramp down to the way at both ends. The game builds it out of planks and a server only needs to know where a foot stands.
/// </summary>
/// <param name="At">The middle of the river. All heights are measured from here.</param>
/// <param name="Yaw">Which way it runs, in radians.</param>
/// <param name="Half">Half its width.</param>
/// <param name="Line">How far along and how high: the foot of one ramp, the two ends of the deck, and the foot of the other ramp.</param>
public sealed record Bridge(Vector3 At, float Yaw, float Half, (float Z, float Y)[] Line)
{
    /// <summary>How far down the planks go on carrying.</summary>
    public const float Thick = 0.6f;

    /// <param name="height">The ground a foot stands on, at a place of the game.</param>
    public static Bridge Over(Ford f, SeedLand land, Func<float, float, float> height)
    {
        var at = land.Here(f.X, f.Z); var half = (f.Road ? 4.6f : 2.6f) / 2; var way = new Vector2((float)f.AlongX, (float)f.AlongZ); var least = land.Up(f.Height) + 0.25f;
        var wet = (land.Water(at.X, at.Y) ?? least - 1.2f) - least; float Up(float along, float aside = 0) => height(at.X + way.X * along - way.Y * aside, at.Y + way.Y * along + way.X * aside) - least;   // the ground along the bridge, seen from its middle
        ((float, float) Foot, (float, float) End) Reach(float side)
        {
            // It reaches out until the bank ends on both of its sides and is no longer steep, farther where the way crosses the river at a slant.
            float[] sides = [-half - 0.2f, 0, half + 0.2f]; bool Bank(float far, float x) => land.Earth.RiverGap(f.X + f.AlongX * side * far - f.AlongZ * x, f.Z + f.AlongZ * side * far + f.AlongX * x) < 2.6 || Up(side * (far + 1.5f), x) - Up(side * far, x) > 0.7f;
            var far = 2f; while (far < 26 && sides.Any(x => Bank(far, x))) far += 0.5f; far += 0.5f;
            // Where the bank is higher, so is this end, so that nobody stands before a step.
            var y = wet + 0.5f; for (var k = -1f; k <= 4; k += 0.25f) y = Math.Max(y, sides.Max(x => Up(side * (far + k), x)) - 0.36f * Math.Max(0, k) + 0.12f);
            // The ramp is as long as it takes to come down gently. Its end lies in the ground, or a foot would catch on the edge.
            var length = 4f; while (length < 14 && y - Up(side * (far + length)) + 0.2f > 0.45f * length) length += 1;
            return ((side * (far + length), Up(side * (far + length)) - 0.2f), (side * far, y));
        }
        var (backFoot, back) = Reach(-1); var (foreFoot, fore) = Reach(1); return new(new(at.X, least, at.Y), MathF.Atan2(way.X, way.Y), half, [backFoot, back, fore, foreFoot]);
    }

    /// <summary>What carries, as shapes with upright ends and sides. Looking down onto a leaning one, a foot would take it for a slope too steep to climb.</summary>
    public IEnumerable<Hull> Decks()
    {
        for (var i = 1; i < Line.Length; i++)
        {
            var (a, b) = (Line[i - 1], Line[i]); Vector3 P(float x, (float Z, float Y) p, float down) => new(x, p.Y - down, p.Z);
            // Along z from a to b: upper left, upper right, lower right, lower left, first at one end and then at the other.
            Vector3[] p = [P(-Half, a, 0), P(Half, a, 0), P(Half, a, Thick), P(-Half, a, Thick), P(-Half, b, 0), P(Half, b, 0), P(Half, b, Thick), P(-Half, b, Thick)]; var heart = p.Aggregate(Vector3.Zero, (s, v) => s + v) / 8; var corners = new List<int>();
            foreach (var (q, r, s, t) in new[] { (0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (3, 2, 6, 7), (0, 3, 7, 4), (1, 2, 6, 5) })
            {
                // From outside its corners run clockwise, so what they turn around points inward.
                var inward = Vector3.Dot(Vector3.Cross(p[r] - p[q], p[s] - p[q]), heart - p[q]) > 0; corners.AddRange(inward ? [q, r, s, q, s, t] : [q, s, r, q, t, s]);
            }
            yield return new Hull(p, [.. corners]);
        }
    }

    public Matrix4x4 Stands => Matrix4x4.CreateRotationY(Yaw) * Matrix4x4.CreateTranslation(At);
}
