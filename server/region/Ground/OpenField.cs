namespace Soulbound.Regions.Ground;

/// <summary>The stand-in: a field with 2,000 round trees and rocks that never change. Squads walk straight at their goal and slide around what they meet.</summary>
public sealed class OpenField : IGround
{
    private const int Count = 2000;
    private const float Cell = 10, MaxRadius = 1.5f, MaxBody = 3;
    private static readonly int Side = (int)(Scenario.Size / Cell) + 1;
    private readonly List<(float X, float Z, float Radius)>?[] _cells = new List<(float, float, float)>?[Side * Side];

    /// <param name="keepClear">Where no tree or rock may stand. The others stay where they were.</param>
    public OpenField(int seed, Func<float, float, bool>? keepClear = null)
    {
        var rng = new Random(seed);
        for (var i = 0; i < Count; i++)
        {
            var x = (rng.NextSingle() - 0.5f) * Scenario.Size; var z = (rng.NextSingle() - 0.5f) * Scenario.Size;
            var radius = 0.4f + rng.NextSingle() * (MaxRadius - 0.4f);
            if (keepClear is null || !keepClear(x, z)) (_cells[Along(z) * Side + Along(x)] ??= []).Add((x, z, radius));
        }
    }

    public IEnumerable<(float X, float Z, float Radius)> Obstacles => _cells.Where(c => c is not null).SelectMany(c => c!);

    private static int Along(float v) => Math.Clamp((int)((v + Scenario.Size / 2) / Cell), 0, Side - 1);

    public void Update(int update) { }
    public void FindWays() { }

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
    public IReadOnlyList<PlaceChange> Changed => [];
    public int PlaceAt(float x, float z) => -1;
    public int ChangesOf(int place) => 0;
    public PlaceState StateOf(int place) => throw new NotSupportedException("the open field has no places");
    public object? Report() => null;
    public ulong Fingerprint() => 0;
}
