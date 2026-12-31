using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played;

/// <summary>Ways on foot around what is solid, on a fine grid, and straightened afterwards. As the game finds them for its people.</summary>
/// <param name="map">Where they walk.</param>
/// <param name="gate">A place just inside the north gate and one just outside it. The walls themselves are not on the map the ways are found with.</param>
internal sealed class Paths(Map map, ContentSet content, Vector2 inside, Vector2 outside)
{
    private const float Cell = 0.75f, Gap = 0.45f, Around = 16, Outskirts = 60;
    private Grid? _town;

    private sealed class Grid
    {
        private readonly int _x, _y, _wide, _high;
        private readonly bool[] _free;

        public Grid(Map map, Vector2 low, Vector2 high)
        {
            _x = (int)MathF.Floor(low.X / Cell); _y = (int)MathF.Floor(low.Y / Cell); _wide = (int)MathF.Ceiling(high.X / Cell) - _x + 1; _high = (int)MathF.Ceiling(high.Y / Cell) - _y + 1; _free = new bool[_wide * _high];
            for (var i = 0; i < _free.Length; i++) _free[i] = map.Free(At(i), Gap);
        }

        public Vector2 At(int i) => new((_x + i % _wide) * Cell, (_y + i / _wide) * Cell);

        /// <summary>The free point next to a place, or -1.</summary>
        private int Near(Vector2 p)
        {
            var (px, py) = ((int)MathF.Round(p.X / Cell) - _x, (int)MathF.Round(p.Y / Cell) - _y);
            for (var r = 0; r < 4; r++) for (var x = px - r; x <= px + r; x++) for (var y = py - r; y <= py + r; y++) if (x >= 0 && y >= 0 && x < _wide && y < _high && _free[y * _wide + x]) return y * _wide + x;
            return -1;
        }

        /// <summary>From one place to another over free points, or null if there is no way.</summary>
        public List<Vector2>? Way(Vector2 a, Vector2 b)
        {
            var (from, to) = (Near(a), Near(b)); if (from < 0 || to < 0) return null;
            var cost = new Dictionary<int, float> { [from] = 0 }; var before = new Dictionary<int, int>(); var open = new PriorityQueue<int, (float, int)>(); var done = new HashSet<int>(); open.Enqueue(from, (0, from)); var goal = At(to);
            while (open.TryDequeue(out var i, out _))
            {
                if (i == to) { List<Vector2> way = [At(i)]; while (before.TryGetValue(i, out var last)) way.Add(At(i = last)); way.Reverse(); return way; }
                if (!done.Add(i)) continue; var (x, y) = (i % _wide, i / _wide);
                bool Open(int nx, int ny) => nx >= 0 && ny >= 0 && nx < _wide && ny < _high && _free[ny * _wide + nx];
                for (var dx = -1; dx <= 1; dx++) for (var dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0 || !Open(x + dx, y + dy) || dx != 0 && dy != 0 && !(Open(x + dx, y) && Open(x, y + dy))) continue;
                    var n = (y + dy) * _wide + x + dx; var c = cost[i] + (dx != 0 && dy != 0 ? 1.41421356f : 1) * Cell; if (cost.TryGetValue(n, out var known) && known <= c) continue;
                    cost[n] = c; before[n] = i; open.Enqueue(n, (c + Vector2.Distance(At(n), goal), n));
                }
            }
            return null;
        }
    }

    /// <summary>From a place in the town to one outside its walls or back, through the north gate, or between two on the same side. Straight if there is no way around.</summary>
    public Route Through(Vector2 a, Vector2 b)
    {
        if (map.Towns.Where(t => t.Haven && t.Gap(a) < Outskirts).MinBy(t => t.Gap(a)) is { } town) return town.Way(content, a, b);
        bool In(Vector2 p) => Vector2.Distance(p, map.Town) < map.TownRadius; if (In(a) == In(b)) return new(Between(a, b));
        var (first, then) = In(a) ? (inside, outside) : (outside, inside); return new([.. Between(a, first), .. Between(then, b)]);
    }

    private List<Vector2> Between(Vector2 a, Vector2 b)
    {
        if (Vector2.Distance(a, b) < 0.1f) return [a]; if (Clear(a, b)) return [a, b];
        var within = map.TownRadius - 3; Grid grid;
        if (Vector2.Distance(a, map.Town) < within && Vector2.Distance(b, map.Town) < within) grid = _town ??= new(map, map.Town - new Vector2(within), map.Town + new Vector2(within));
        else grid = new(map, Vector2.Min(a, b) - new Vector2(Around), Vector2.Max(a, b) + new Vector2(Around));
        if (grid.Way(a, b) is not { } found) return [a, b];
        // Straightened: from each point on to the last one that can be reached in a line.
        List<Vector2> all = [a, .. found, b], way = [a]; var at = 0;
        while (at < all.Count - 1) { var next = at + 1; for (var j = all.Count - 1; j > next; j--) if (Clear(all[at], all[j])) { next = j; break; } way.Add(all[next]); at = next; }
        return way;
    }

    private bool Clear(Vector2 a, Vector2 b) { var n = (int)MathF.Ceiling(Vector2.Distance(a, b) / 0.3f); for (var i = 1; i < n; i++) if (!map.Free(Vector2.Lerp(a, b, i / (float)n), Gap)) return false; return true; }
}
