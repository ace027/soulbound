namespace Soulbound.Regions.Ground;

/// <summary>Finds the shortest way over a <see cref="WalkMap"/> (A*). It counts its work in points looked at, not in time, so it always gives the same answer.</summary>
public sealed class PathFinder
{
    /// <summary>A search gives up after this many points and leads as near as it got. A goal in a closed town would otherwise cost a search of everything outside.</summary>
    public const int MostPoints = 12_000;
    private const int Straight = 10, Diagonal = 14, RoughTimes = 4;
    private static readonly (int X, int Z)[] Ways = [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)];

    private readonly int[] _cost = new int[WalkMap.Size * WalkMap.Size], _from = new int[WalkMap.Size * WalkMap.Size], _seenIn = new int[WalkMap.Size * WalkMap.Size];
    private readonly bool[] _done = new bool[WalkMap.Size * WalkMap.Size];
    private readonly PriorityQueue<int, long> _open = new(4096);
    private readonly List<int> _turns = [];
    private int _search;

    /// <summary>What the last way costs: 10 a metre, 14 a diagonal, four times that on rough ground.</summary>
    public int LastCost { get; private set; }
    /// <summary>Points looked at by the last search.</summary>
    public int Points { get; private set; }

    private static int Guess(int x, int z, int toX, int toZ)
    {
        int dx = Math.Abs(toX - x), dz = Math.Abs(toZ - z);
        return Straight * Math.Max(dx, dz) + (Diagonal - Straight) * Math.Min(dx, dz);
    }

    /// <summary>Writes the corners of the way, the start left out. Returns false if the goal can't be reached or is too much work; the way then leads to the nearest point found.</summary>
    public bool Find(WalkMap map, int from, int to, List<int> corners)
    {
        corners.Clear(); _open.Clear(); _search++; Points = 0;
        var (toX, toZ) = WalkMap.At(to); var (fromX, fromZ) = WalkMap.At(from);
        int best = from, bestGuess = Guess(fromX, fromZ, toX, toZ);
        _cost[from] = 0; _from[from] = -1; _seenIn[from] = _search; _done[from] = false;
        _open.Enqueue(from, Order(bestGuess, from));
        while (_open.TryDequeue(out var here, out _))
        {
            if (_done[here]) continue;   // a cheaper way to it was found after it was queued
            _done[here] = true;
            var (x, z) = WalkMap.At(here); var guess = Guess(x, z, toX, toZ);
            if (guess < bestGuess) { best = here; bestGuess = guess; }
            if (here == to || ++Points >= MostPoints) break;
            for (var w = 0; w < Ways.Length; w++)
            {
                int nx = x + Ways[w].X, nz = z + Ways[w].Z;
                if (!WalkMap.Inside(nx, nz)) continue;
                var next = WalkMap.Index(nx, nz);
                if (map.Blocked(next)) continue;
                if (w >= 4 && (map.Blocked(WalkMap.Index(nx, z)) || map.Blocked(WalkMap.Index(x, nz)))) continue;   // don't cut a corner
                var cost = _cost[here] + (w < 4 ? Straight : Diagonal) * (map.Rough(next) ? RoughTimes : 1);
                if (_seenIn[next] == _search && _cost[next] <= cost) continue;
                _seenIn[next] = _search; _done[next] = false; _cost[next] = cost; _from[next] = here;
                _open.Enqueue(next, Order(cost + Guess(nx, nz, toX, toZ), next));
            }
        }
        LastCost = _cost[best];
        Corners(map, best, corners);
        return best == to;
    }

    /// <summary>The lower total first, and the lower point in a tie, so the order never depends on the queue.</summary>
    private static long Order(int total, int point) => (long)total << 32 | (uint)point;

    /// <summary>Keeps only the points where the way must turn: from each one it goes straight to the last it can reach over smooth ground.</summary>
    private void Corners(WalkMap map, int end, List<int> corners)
    {
        _turns.Clear();
        for (int p = end, step = 0; p >= 0; p = _from[p])
        {
            var before = _from[p];
            if (before < 0 || p == end || before - p != step) _turns.Add(p);
            step = before - p;
        }
        _turns.Reverse();
        for (var at = 0; at < _turns.Count - 1;)
        {
            var next = at + 1; var (x, z) = WalkMap.At(_turns[at]);
            while (next + 1 < _turns.Count && WalkMap.At(_turns[next + 1]) is var (tx, tz) && map.Clear(x, z, tx, tz, smooth: true)) next++;
            corners.Add(_turns[next]); at = next;
        }
    }
}
