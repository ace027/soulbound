namespace Soulbound.Regions.Ground;

/// <summary>The stand-in: a field with 2,000 round trees and rocks that never change. Squads walk straight at their goal and slide around what they meet.</summary>
public sealed class OpenField : IGround
{
    private const int Obstacles = 2000;
    private const float Cell = 10, MaxRadius = 1.5f, MaxBody = 3;
    private static readonly int Side = (int)(Scenario.Size / Cell) + 1;
    private readonly List<(float X, float Z, float Radius)>?[] _cells = new List<(float, float, float)>?[Side * Side];

    public OpenField(int seed)
    {
        var rng = new Random(seed);
        for (var i = 0; i < Obstacles; i++)
        {
            var x = (rng.NextSingle() - 0.5f) * Scenario.Size; var z = (rng.NextSingle() - 0.5f) * Scenario.Size;
            (_cells[Along(z) * Side + Along(x)] ??= []).Add((x, z, 0.4f + rng.NextSingle() * (MaxRadius - 0.4f)));
        }
    }

    private static int Along(float v) => Math.Clamp((int)((v + Scenario.Size / 2) / Cell), 0, Side - 1);

    public void Update(int update) { }

    public void PushOut(ref float x, ref float z, float radius)
    {
        const float reach = MaxRadius + MaxBody;
        int x0 = Along(x - reach), x1 = Along(x + reach), z0 = Along(z - reach), z1 = Along(z + reach);
        for (var cz = z0; cz <= z1; cz++)
            for (var cx = x0; cx <= x1; cx++)
            {
                if (_cells[cz * Side + cx] is not { } here) continue;
                foreach (var o in here)
                {
                    float dx = x - o.X, dz = z - o.Z, apart = o.Radius + radius, d2 = dx * dx + dz * dz;
                    if (d2 >= apart * apart) continue;
                    var d = MathF.Sqrt(d2);
                    if (d < 1e-4f) { x = o.X + apart; continue; }
                    x = o.X + dx / d * apart; z = o.Z + dz / d * apart;
                }
            }
    }

    public (float X, float Z) Way(int squad, float x, float z, float goalX, float goalZ)
    {
        float dx = goalX - x, dz = goalZ - z; var d = MathF.Sqrt(dx * dx + dz * dz);
        return d < 0.1f ? (0, 0) : (dx / d, dz / d);
    }

    public int Change(int player, float x, float z) => 0;
    public ulong Fingerprint() => 0;
}
