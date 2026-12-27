namespace Soulbound.Regions;

/// <summary>Finds who is near a point without looking at everyone. Rebuilt once every update.</summary>
public sealed class Grid
{
    public const float CellSize = 8;
    private readonly int _side;
    private readonly float _half;
    private readonly Fighter?[] _first;

    public Grid(float size) { _side = (int)MathF.Ceiling(size / CellSize) + 2; _half = _side * CellSize / 2; _first = new Fighter?[_side * _side]; }

    private int Along(float v) => Math.Clamp((int)((v + _half) / CellSize), 0, _side - 1);

    public void Rebuild(ReadOnlySpan<Fighter> all)
    {
        Array.Clear(_first);
        for (var i = all.Length - 1; i >= 0; i--)   // backwards, so each cell lists the lowest id first
        {
            var f = all[i];
            if (!f.Present) continue;
            f.Cell = Along(f.Z) * _side + Along(f.X);
            f.NextInCell = _first[f.Cell]; _first[f.Cell] = f;
        }
    }

    /// <summary>Everyone in the cells that a circle touches, some of them outside the circle. Returns how many were written; stops when <paramref name="into"/> is full.</summary>
    public int Around(float x, float z, float radius, Span<Fighter> into)
    {
        int x0 = Along(x - radius), x1 = Along(x + radius), z0 = Along(z - radius), z1 = Along(z + radius), n = 0;
        for (var cz = z0; cz <= z1; cz++)
            for (var cx = x0; cx <= x1; cx++)
                for (var f = _first[cz * _side + cx]; f is not null; f = f.NextInCell) { if (n == into.Length) return n; into[n++] = f; }
        return n;
    }

    /// <summary>The nearest fighters of another side within <paramref name="radius"/>, nearest first; the lower id wins a tie.</summary>
    /// <param name="onlyPlayers">Creatures hunt players only.</param>
    public int Nearest(float x, float z, float radius, int notSide, bool onlyPlayers, Span<Fighter> into)
    {
        Span<float> far = stackalloc float[into.Length]; var n = 0;
        int x0 = Along(x - radius), x1 = Along(x + radius), z0 = Along(z - radius), z1 = Along(z + radius);
        for (var cz = z0; cz <= z1; cz++)
            for (var cx = x0; cx <= x1; cx++)
                for (var f = _first[cz * _side + cx]; f is not null; f = f.NextInCell)
                {
                    if (f.Side == notSide || (onlyPlayers && f is not Player)) continue;
                    var d = (f.X - x) * (f.X - x) + (f.Z - z) * (f.Z - z);
                    if (d > radius * radius) continue;
                    var at = n;
                    while (at > 0 && (d < far[at - 1] || (d == far[at - 1] && f.Id < into[at - 1].Id))) at--;
                    if (at == into.Length) continue;
                    if (n < into.Length) n++;
                    for (var k = n - 1; k > at; k--) { into[k] = into[k - 1]; far[k] = far[k - 1]; }
                    into[at] = f; far[at] = d;
                }
        return n;
    }
}
