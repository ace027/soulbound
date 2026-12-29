namespace Soulbound.Rules;

/// <summary>
/// The tools a world map is drawn with: noise, distances, patches of like cells and cheapest ways over a grid of cells.
/// Only + - * / and square roots, which every machine works out alike. Sine, exponent and power may differ in the last digit, and then the same seed could give two worlds.
/// </summary>
internal sealed class MapGrid(int width, int height)
{
    public readonly int W = width, H = height, Cells = width * height;
    private static readonly double Diagonal = Math.Sqrt(2);
    private static readonly (int X, int Y, double Far)[] Around = [(1, 0, 1), (-1, 0, 1), (0, 1, 1), (0, -1, 1), (1, 1, Diagonal), (1, -1, Diagonal), (-1, 1, Diagonal), (-1, -1, Diagonal)];

    /// <summary>A stream of draws for one part of the map.</summary>
    public sealed class Dice(ulong seed, string stream)
    {
        private long _n;
        public double Next() => SeedDraw.Share(seed, stream, _n++);
        public double Between(double from, double to) => from + (to - from) * Next();
        public int Below(int count) => (int)(Next() * count);
        /// <summary>Close to a bell curve around 0 with a spread of 1.</summary>
        public double Bell() => (Next() + Next() + Next() + Next() - 2) * 1.7320508075688772;
        /// <summary>A direction of length 1.</summary>
        public (double X, double Y) Direction()
        {
            while (true) { double x = Between(-1, 1), y = Between(-1, 1), d = x * x + y * y; if (d is > .01 and < 1) { d = Math.Sqrt(d); return (x / d, y / d); } }
        }
    }

    /// <summary>1 at 0 and close to 0 from 2 on, like exp(-x²).</summary>
    public static double Fade(double x) { var q = 1 - x * x / 5; if (q <= 0) return 0; var s = q * q; return s * s * q; }

    /// <summary>Hills and hollows around 0, mostly between -1.5 and 1.5. A higher frequency gives smaller ones.</summary>
    public double[] Noise(Dice dice, double frequency, int octaves = 5, double gain = .5)
    {
        var sum = new double[Cells]; double size = 1, total = 0;
        for (var o = 0; o < octaves; o++, size *= gain)
        {
            var f = frequency * (1 << o); int gw = (int)f + 4, gh = (int)(f * H / W) + 4;
            var dots = new double[gw * gh]; for (var i = 0; i < dots.Length; i++) dots[i] = dice.Bell();
            // first along the rows of dots, then down the columns
            var rows = new double[gh * W];
            for (var x = 0; x < W; x++) { Spline(1 + f * x / (W - 1), gw, out var at, out var a, out var b, out var c, out var d); for (var g = 0; g < gh; g++) { var r = g * gw + at; rows[g * W + x] = a * dots[r - 1] + b * dots[r] + c * dots[r + 1] + d * dots[r + 2]; } }
            for (var y = 0; y < H; y++) { Spline(1 + f * H / W * y / (H - 1), gh, out var at, out var a, out var b, out var c, out var d); int r = at * W, to = y * W; for (var x = 0; x < W; x++, r++) sum[to + x] += size * (a * rows[r - W] + b * rows[r] + c * rows[r + W] + d * rows[r + 2 * W]); }
            total += size * size;
        }
        var scale = 1 / (Math.Sqrt(total) * .75); for (var i = 0; i < Cells; i++) sum[i] *= scale;
        return sum;
    }

    private static void Spline(double at, int count, out int cell, out double a, out double b, out double c, out double d)
    {
        cell = Math.Min((int)at, count - 3); double t = at - cell, t2 = t * t, t3 = t2 * t;
        a = (-t3 + 2 * t2 - t) / 2; b = (3 * t3 - 5 * t2 + 2) / 2; c = (-3 * t3 + 4 * t2 + t) / 2; d = (t3 - t2) / 2;
    }

    /// <summary>How many cells away the nearest cell is where <paramref name="from"/> holds. Diagonal steps count 1.41, so slanted ways come out up to 8% long.</summary>
    public double[] Distance(Func<int, bool> from)
    {
        var d = new double[Cells]; for (var i = 0; i < Cells; i++) d[i] = from(i) ? 0 : 1e9;
        for (int y = 0, i = 0; y < H; y++) for (var x = 0; x < W; x++, i++)
            {
                var v = d[i]; if (x > 0) v = Math.Min(v, d[i - 1] + 1);
                if (y > 0) { v = Math.Min(v, d[i - W] + 1); if (x > 0) v = Math.Min(v, d[i - W - 1] + Diagonal); if (x < W - 1) v = Math.Min(v, d[i - W + 1] + Diagonal); }
                d[i] = v;
            }
        for (int y = H - 1, i = Cells - 1; y >= 0; y--) for (var x = W - 1; x >= 0; x--, i--)
            {
                var v = d[i]; if (x < W - 1) v = Math.Min(v, d[i + 1] + 1);
                if (y < H - 1) { v = Math.Min(v, d[i + W] + 1); if (x < W - 1) v = Math.Min(v, d[i + W + 1] + Diagonal); if (x > 0) v = Math.Min(v, d[i + W - 1] + Diagonal); }
                d[i] = v;
            }
        return d;
    }

    /// <summary>Soft edges: 1 well inside, 0 well outside.</summary>
    public double[] Soft(Func<int, bool> inside, int reach = 3)
    {
        var a = new double[Cells]; for (var i = 0; i < Cells; i++) a[i] = inside(i) ? 1 : 0;
        var b = new double[Cells];
        for (var pass = 0; pass < 2; pass++) { Slide(a, b, H, W, W, 1, reach); Slide(b, a, W, H, 1, W, reach); }
        return a;
    }

    private static void Slide(double[] from, double[] to, int lines, int length, int nextLine, int step, int reach)
    {
        // a running sum would carry small errors along the line, so every cell adds up its own neighbours
        for (var l = 0; l < lines; l++) for (var k = 0; k < length; k++)
            {
                var sum = 0.0; for (var q = -reach; q <= reach; q++) sum += from[l * nextLine + Math.Clamp(k + q, 0, length - 1) * step];
                to[l * nextLine + k * step] = sum / (2 * reach + 1);
            }
    }

    /// <summary>Numbers every patch of touching cells (sides only) from 1 on, and says how large each is. 0 is outside.</summary>
    public (int[] Of, List<int> Size) Patches(Func<int, bool> inside) { var kind = new int[Cells]; for (var i = 0; i < Cells; i++) kind[i] = inside(i) ? 0 : -1; return Patches(kind); }

    /// <summary>The same for patches of one kind each. Cells below 0 are outside.</summary>
    public (int[] Of, List<int> Size) Patches(int[] kind)
    {
        var of = new int[Cells]; var size = new List<int> { 0 }; var stack = new Stack<int>();
        for (var s = 0; s < Cells; s++)
        {
            if (of[s] != 0 || kind[s] < 0) continue;
            var id = size.Count; var n = 0; var k = kind[s]; of[s] = id; stack.Push(s);
            while (stack.TryPop(out var i))
            {
                n++; var x = i % W;
                if (x > 0) Try(i - 1); if (x < W - 1) Try(i + 1); if (i >= W) Try(i - W); if (i < Cells - W) Try(i + W);
            }
            size.Add(n);
            void Try(int j) { if (of[j] == 0 && kind[j] == k) { of[j] = id; stack.Push(j); } }
        }
        return (of, size);
    }

    /// <summary>The cheapest ways from some cells to every other. A cell that costs 0 can't be crossed.</summary>
    /// <param name="rate">How dear each start's ways are next to the others', so a land that needs more room spreads faster.</param>
    public Ways Cheapest(double[] cost, IReadOnlyList<int> starts, double[]? rate = null, IReadOnlyCollection<int>? until = null)
    {
        var far = new double[Cells]; Array.Fill(far, double.PositiveInfinity); var back = new int[Cells]; Array.Fill(back, -1); var owner = new byte[Cells]; Array.Fill(owner, (byte)255);
        var heap = new Heap(Cells); var open = until is null ? int.MaxValue : until.Distinct().Count(); var wanted = until?.ToHashSet();
        for (var s = 0; s < starts.Count; s++) { far[starts[s]] = 0; owner[starts[s]] = (byte)s; heap.Push(0, starts[s]); }
        while (open > 0 && heap.Pop(out var d, out var i))
        {
            if (d > far[i]) continue;
            if (wanted is not null && wanted.Contains(i)) open--;
            var x = i % W; var o = owner[i]; double r = (rate is null ? 1 : rate[o]) * .5, slant = r * Diagonal, here = cost[i]; bool west = x > 0, east = x < W - 1;
            if (east) Try(i + 1, r); if (west) Try(i - 1, r);
            if (i + W < Cells) { Try(i + W, r); if (east) Try(i + W + 1, slant); if (west) Try(i + W - 1, slant); }
            if (i >= W) { Try(i - W, r); if (east) Try(i - W + 1, slant); if (west) Try(i - W - 1, slant); }
            void Try(int j, double step) { var c = cost[j]; if (c <= 0) return; var e = d + (here + c) * step; if (e < far[j]) { far[j] = e; back[j] = i; owner[j] = o; heap.Push(e, j); } }
        }
        return new(far, back, owner);
    }

    public readonly record struct Ways(double[] Far, int[] Back, byte[] Owner)
    {
        /// <summary>The cells from the start to this one.</summary>
        public int[] To(int cell) { var way = new List<int>(); for (var i = cell; i >= 0; i = Back[i]) way.Add(i); way.Reverse(); return [.. way]; }
    }

    /// <summary>Where water runs: every land cell leads to a neighbour, down to the sea, and hollows fill until they spill over. Also the cells from the shore up.</summary>
    public (int[] Down, List<int> Upward) Downhill(double[] ground, bool[] land)
    {
        var down = new int[Cells]; Array.Fill(down, -1); var level = new double[Cells]; var seen = new bool[Cells]; var up = new List<int>(); var heap = new Heap(Cells);
        for (var i = 0; i < Cells; i++) if (!land[i]) { seen[i] = true; heap.Push(0, i); }
        while (heap.Pop(out _, out var i))
        {
            if (land[i]) up.Add(i); int x = i % W, y = i / W;
            foreach (var (dx, dy, _) in Around)
            {
                int nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue; var j = ny * W + nx; if (seen[j]) continue;
                seen[j] = true; down[j] = i; level[j] = Math.Max(level[i] + 1e-5, ground[j]); heap.Push(level[j], j);
            }
        }
        return (down, up);
    }

    public double Between(int a, int b) { double x = a % W - b % W, y = a / W - b / W; return Math.Sqrt(x * x + y * y); }
    public double Length(IReadOnlyList<int> way) { var sum = 0.0; for (var i = 1; i < way.Count; i++) sum += Between(way[i - 1], way[i]); return sum; }

    /// <summary>The smallest comes first, and of two alike the lower cell, so the order never depends on the machine.</summary>
    private sealed class Heap(int room)
    {
        private double[] _keys = new double[room]; private int[] _cells = new int[room]; private int _count;
        public void Push(double key, int cell)
        {
            if (_count == _keys.Length) { Array.Resize(ref _keys, _count * 2); Array.Resize(ref _cells, _count * 2); }
            var i = _count++; double[] keys = _keys; int[] cells = _cells;
            while (i > 0) { var p = (i - 1) >> 2; if (keys[p] < key || keys[p] == key && cells[p] < cell) break; keys[i] = keys[p]; cells[i] = cells[p]; i = p; }
            keys[i] = key; cells[i] = cell;
        }
        public bool Pop(out double key, out int cell)
        {
            if (_count == 0) { key = 0; cell = -1; return false; }
            double[] keys = _keys; int[] cells = _cells; key = keys[0]; cell = cells[0]; var n = --_count; double last = keys[n]; int lastCell = cells[n], i = 0;
            while (true)
            {
                var c = 4 * i + 1; if (c >= n) break; var end = Math.Min(c + 4, n);
                for (var q = c + 1; q < end; q++) if (keys[q] < keys[c] || keys[q] == keys[c] && cells[q] < cells[c]) c = q;
                if (last < keys[c] || last == keys[c] && lastCell < cells[c]) break; keys[i] = keys[c]; cells[i] = cells[c]; i = c;
            }
            keys[i] = last; cells[i] = lastCell; return true;
        }
    }
}
