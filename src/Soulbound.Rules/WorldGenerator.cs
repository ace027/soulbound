using static Soulbound.Rules.MapGrid;

namespace Soulbound.Rules;

/// <summary>
/// Builds a world's map from its seed: The Great Range, one continent with a mountain range down its length (World tab, How the map is arranged).
/// A layout that breaks a rule is thrown away and the seed draws the next one, so what comes out always keeps to them all.
/// The numbers in here only shape the picture. The rules are in data/lands.json.
/// </summary>
public static class WorldGenerator
{
    private const int W = 300, H = 390, MostTries = 400, Layouts = 12;
    /// <summary>How much of the range's full height counts as its high part.</summary>
    internal const double HighRange = .45;
    /// <summary>Cells, about a minute on foot.</summary>
    internal const double AwayFromTown = 9;
    internal static double Far(MapSpot a, MapSpot b) { double x = a.X - b.X, y = a.Y - b.Y; return Math.Sqrt(x * x + y * y); }

    public static SeededWorld Build(LandSet set, ulong seed) => Build(set, set.Facts(seed));

    public static SeededWorld Build(LandSet set, WorldFacts facts) => Build(set, facts, out _);

    internal static SeededWorld Build(LandSet set, WorldFacts facts, out int tries)
    {
        if (!set.Allows(facts.Lands)) throw new ArgumentException($"no world has the lands {string.Join(", ", facts.Lands)}");
        for (tries = 1; tries <= MostTries; tries++) if (new Draft(set, facts, SeedDraw.Bits(facts.Seed, "map", tries)).Draw() is { } map) return map;
        throw new InvalidOperationException($"seed {facts.Seed} finds no map for {string.Join(", ", facts.Lands)}");
    }

    /// <summary>One try at a map. Each step returns false when the layout breaks a rule.</summary>
    private sealed class Draft(LandSet set, WorldFacts facts, ulong seed)
    {
        private readonly MapGrid _grid = new(W, H);
        private readonly LandRules _rules = set.Rules;
        private readonly LandDef[] _surface = [.. facts.Lands.Select(id => set[id]).Where(l => !l.Below)];
        private readonly LandDef? _below = facts.Lands.Select(id => set[id]).FirstOrDefault(l => l.Below);
        private int N => _surface.Length;

        private double[] _shape = [], _hollows = [], _range = [], _ground = [], _slope = [], _toSea = [], _spreading = [];
        private bool[] _land = [], _sea = [], _river = [], _under = [], _core = [];
        private int[] _of = [];      // the land of each cell: 0 to N - 1, N for the Wellspring, -1 for water
        private int[] _area = [], _cavern = [];
        private int[][] _main = [];  // the largest patch of each surface land. All that matters is on it, so nothing needs a ship
        private readonly int[] _all = [.. Enumerable.Range(0, W * H)];
        private int[][] _spots = []; // the five area spots of each surface land, then of the Underdeep
        private int _well, _volcano; private double _minutes;
        private readonly List<int[]> _rivers = []; private readonly List<MapRoad> _roads = []; private readonly List<int> _passes = [];

        private Dice Draws(string stream) => new(seed, stream);
        private static MapSpot Spot(int i) => new(i % W, i / W);

        public SeededWorld? Draw()
        {
            if (!Coast()) return null;
            var laid = 0; while (!Spread(laid) || !Borders()) if (++laid == Layouts) return null;   // a coast is dearer to draw than the lands on it
            Raise(); Water();
            var (patch, size) = _grid.Patches(_of); var main = Mains(patch, size); _main = [.. Enumerable.Range(0, N).Select(n => CellsWhere(i => patch[i] == main[n]))]; var river = _grid.Distance(i => _river[i]);
            for (var i = 0; i < N; i++) if (PlaceAreas(i, river) is { } spots) _spots = [.. _spots, spots]; else return null;
            if (!Roads()) return null;
            var mouths = new List<CaveSystem>(); if (_below is not null && !Underdeep(mouths)) return null;
            if (Caves() is not { } caves || Outposts(caves) is not { } outposts) return null;
            Ferries();
            return Finish(caves, mouths, outposts);
        }

        /// <summary>The bare continent: a broken oval with three deep bays, a few islets, and the Great Range from north to south with two arms.</summary>
        private bool Coast()
        {
            double[] bendX = _grid.Noise(Draws("bend.x"), 3), bendY = _grid.Noise(Draws("bend.y"), 3), fineX = _grid.Noise(Draws("fine.x"), 11), fineY = _grid.Noise(Draws("fine.y"), 11);
            _hollows = _grid.Noise(Draws("hollows"), 4, 6, .55); var dice = Draws("coast"); var mirror = dice.Next() < .5;
            var bays = new List<(double, double, double, double)>(); var islets = new List<(double X, double Y, double R)>();
            for (var i = 0; i < 3; i++) { var (x, y) = dice.Direction(); double tx = x * .8775825618903728 - y * .479425538604203, ty = x * .479425538604203 + y * .8775825618903728; bays.Add((.5 + .46 * x, .65 + .6 * y, .5 + .2 * tx, .65 + .26 * ty)); }
            for (var i = 0; i < 5; i++) { var (x, y) = dice.Direction(); islets.Add((.5 + .47 * x, .65 + .6 * y, dice.Between(.05, .09))); }
            double k0 = dice.Between(-.06, .06), k1 = dice.Between(-.06, .06), k2 = dice.Between(-.06, .06), k3 = dice.Between(-.06, .06), side = dice.Next() < .5 ? -1 : 1;
            (double, double)[][] crests = [[(.27 + k0, .12), (.36, .32), (.53 + k1, .5), (.47, .68), (.6 + k2, .86), (.72 + k3, 1.13)], [(.5, .66), (.5 + side * .16, .74 + k1), (.5 + side * .3, .7 + k0)], [(.36, .32), (.36 - side * .13, .42 + k2)]];
            double[] low = [dice.Between(.18, .82), dice.Between(.18, .82), dice.Between(.18, .82)]; var crags = _grid.Noise(Draws("crags"), 16, 3);
            _shape = new double[_grid.Cells]; _range = new double[_grid.Cells];
            for (var i = 0; i < _grid.Cells; i++)
            {
                double x = (i % W + .5) / W, y = (i / W + .5) / W, wx = x + .045 * bendX[i] + .012 * fineX[i], wy = y + .045 * bendY[i] + .012 * fineY[i], n = _hollows[i]; if (mirror) wx = 1 - wx;
                double ox = (wx - .5) / .44, oy = (wy - .65) / .6, r2 = ox * ox + oy * oy, s = 1 - r2 * (.8 + .2 * Math.Sqrt(r2)) + .33 * n;
                foreach (var (ax, ay, bx, by) in bays) { var (d, t) = ToLine(wx, wy, ax, ay, bx, by); s -= 1.25 * Fade(d / (.075 - .045 * t)); }
                foreach (var (ix, iy, r) in islets) { double dx = wx - ix, dy = wy - iy; s = Math.Max(s, .55 - Math.Sqrt(dx * dx + dy * dy) / r + .25 * n); }
                var edge = Math.Clamp(1 - Math.Min(Math.Min(x, 1 - x), Math.Min(y, (double)H / W - y)) / .05, 0, 1); _shape[i] = s - 2.2 * edge * edge;
                double ridge = 0, along = 0;
                foreach (var crest in crests)
                {
                    double best = 9, at = 0, run = 0; for (var q = 1; q < crest.Length; q++) { var ((ax, ay), (bx, by)) = (crest[q - 1], crest[q]); var (d, t) = ToLine(wx, wy, ax, ay, bx, by); var length = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay)); if (d < best) { best = d; at = run + t * length; } run += length; }
                    at /= run; var e = Fade(best / .044) * Math.Clamp(Math.Min(at, 1 - at) * 9, 0, 1); if (e > ridge) { ridge = e; along = at; }
                }
                foreach (var pass in low) ridge *= 1 - .85 * Fade((along - pass) / .035);
                _range[i] = ridge * Math.Clamp(1 + .35 * crags[i], .3, 1.4);
            }
            _well = (int)(.6 * W) * W + W / 2;
            _land = [.. _shape.Select(s => s > 0)];
            var (lands, size) = _grid.Patches(i => _land[i]); for (var i = 0; i < _grid.Cells; i++) if (_land[i] && size[lands[i]] < 26) _land[i] = false;
            var (waters, wide) = _grid.Patches(i => !_land[i]); for (var i = 0; i < _grid.Cells; i++) if (!_land[i] && wide[waters[i]] < 60) _land[i] = true;
            var open = waters[0]; _sea = [.. waters.Select((w, i) => !_land[i] && w == open)];
            _toSea = _grid.Distance(i => !_land[i]); _core = new bool[_grid.Cells]; var cells = 0; for (var i = 0; i < _grid.Cells; i++) if (_land[i] && _grid.Between(i, _well) < 15 + 3 * _hollows[i]) { _core[i] = true; cells++; }
            var rough = _grid.Noise(Draws("spread"), 9, 4); _spreading = new double[_grid.Cells]; var offshore = _grid.Distance(i => _land[i]);
            for (var i = 0; i < _spreading.Length; i++) _spreading[i] = _core[i] || !_land[i] && offshore[i] > 4 ? 0 : !_land[i] ? 14 : Math.Max(.35, 1 + .55 * Math.Clamp(rough[i], -1.2, 2) + 4.5 * _range[i]);
            return cells is >= 250 and <= 2600;
        }

        private static (double Far, double Along) ToLine(double x, double y, double ax, double ay, double bx, double by)
        {
            double lx = bx - ax, ly = by - ay, t = Math.Clamp(((x - ax) * lx + (y - ay) * ly) / (lx * lx + ly * ly), 0, 1), dx = x - ax - t * lx, dy = y - ay - t * ly; return (Math.Sqrt(dx * dx + dy * dy), t);
        }

        /// <summary>Gives every land its place: hearts far from each other, cold lands north and hot ones south, borders along mountains and water.</summary>
        private bool Spread(int layout)
        {
            var room = CellsWhere(i => _land[i] && _toSea[i] > 5 && _grid.Between(i, _well) > 30); if (room.Length < 400) return false;
            var dice = Draws("hearts." + layout); var hearts = new int[N]; var widest = -1.0;
            for (var trial = 0; trial < 40; trial++)
            {
                var now = new int[N]; now[0] = room[dice.Below(room.Length)]; var least = double.MaxValue;
                for (var k = 1; k < N; k++)
                {
                    double best = -1; for (var c = 0; c < 30; c++) { var at = room[dice.Below(room.Length)]; var d = double.MaxValue; for (var q = 0; q < k; q++) d = Math.Min(d, _grid.Between(at, now[q])); d *= dice.Between(.55, 1); if (d > best) { best = d; now[k] = at; } }
                    for (var q = 0; q < k; q++) least = Math.Min(least, _grid.Between(now[k], now[q]));
                }
                if (least > widest) { widest = least; hearts = now; }
            }
            hearts = Seat(hearts, layout);
            // tried out on a map of half the size first: a land that takes far too much room is slowed down a little and all spread again
            var rate = _surface.Select(l => 1 / l.Size).ToArray(); var fair = _surface.Average(l => l.Size); var small = new MapGrid(W / 2, H / 2); var rough = new double[small.Cells];
            for (var i = 0; i < rough.Length; i++) rough[i] = _spreading[i / small.W * 2 * W + i % small.W * 2]; int[] from = [.. hearts.Select(h => h / W / 2 * small.W + h % W / 2)];
            for (var round = 1; ; round++)
            {
                var took = new int[N]; var first = small.Cheapest(rough, from, rate).Owner; for (var i = 0; i < rough.Length; i++) if (first[i] < N && _land[i / small.W * 2 * W + i % small.W * 2]) took[first[i]]++;
                if (took.Max() <= .92 * _rules.LargestToSmallest * took.Min()) break; if (round == 8) return false;
                var mean = took.Average() / fair; for (var n = 0; n < N; n++) rate[n] *= Math.Sqrt(Math.Sqrt(Math.Max(took[n], 1) / (mean * _surface[n].Size)));
            }
            var owner = _grid.Cheapest(_spreading, hearts, rate).Owner;
            _of = new int[_grid.Cells]; for (var i = 0; i < _of.Length; i++) _of[i] = _core[i] ? N : _land[i] && owner[i] < N ? owner[i] : -1;
            // an islet that no land reached goes to the nearest one
            var (rocks, islets) = _grid.Patches(i => _land[i] && _of[i] < 0);
            if (islets.Count > 1)
            {
                var near = new int[islets.Count]; Array.Fill(near, -1);
                foreach (var i in _all) if (rocks[i] is var r and > 0 && near[r] < 0) { var best = double.MaxValue; foreach (var j in _all) if (_of[j] >= 0 && _of[j] < N && _grid.Between(i, j) is var d && d < best) { best = d; near[r] = _of[j]; } }
                foreach (var i in _all) if (rocks[i] > 0) _of[i] = near[rocks[i]];
            }
            // stray scraps join the land around them
            var (of, size) = _grid.Patches(_of); var main = Mains(of, size); var next = new int[size.Count][];
            for (var i = 0; i < _of.Length; i++) if (_of[i] is var n && n >= 0 && n < N && of[i] is var p && p != main[n] && size[p] < 500) foreach (var j in Sides(i)) if (_of[j] >= 0 && _of[j] < N && _of[j] != n && of[j] == main[_of[j]]) (next[p] ??= new int[N])[_of[j]]++;
            for (var i = 0; i < of.Length; i++) if (next[of[i]] is { } votes) _of[i] = Array.IndexOf(votes, votes.Max());
            return true;
        }

        /// <summary>The largest patch of each land.</summary>
        private int[] Mains(int[] of, List<int> size) { var main = new int[N]; for (var i = 0; i < of.Length; i++) if (_of[i] is var n && n >= 0 && n < N && size[of[i]] > size[main[n]]) main[n] = of[i]; return main; }

        /// <summary>Which land takes which heart: the best fit of all orders for climate, mountains and water.</summary>
        private int[] Seat(int[] hearts, int layout)
        {
            var dice = Draws("seats." + layout); var fit = new double[N, N];
            for (var p = 0; p < N; p++)
            {
                double range = 0, coast = 0, count = 0; int px = hearts[p] % W, py = hearts[p] / W;
                for (var y = Math.Max(0, py - 14); y <= Math.Min(H - 1, py + 14); y++) for (var x = Math.Max(0, px - 14); x <= Math.Min(W - 1, px + 14); x++) { var i = y * W + x; range += _range[i]; coast += _land[i] ? 0 : 1; count++; }
                range /= count; coast /= count; var north = 1 - (double)py / H;
                for (var l = 0; l < N; l++) { var t = _surface[l].Terrain; var off = Math.Abs(north - _surface[l].Cold); fit[p, l] = 2.6 * off * Math.Sqrt(Math.Sqrt(off)) - t.Range * range - t.Water * coast - t.Far * _grid.Between(hearts[p], _well) / 150 + .16 * dice.Bell(); }
            }
            var best = new double[1 << N]; var from = new int[1 << N]; Array.Fill(best, double.MaxValue); best[0] = 0;
            for (var taken = 0; taken < 1 << N; taken++) { var p = System.Numerics.BitOperations.PopCount((uint)taken); if (p == N) break; for (var l = 0; l < N; l++) { var with = taken | 1 << l; if (with != taken && best[taken] + fit[p, l] < best[with]) { best[with] = best[taken] + fit[p, l]; from[with] = l; } } }
            var seats = new int[N]; for (int taken = (1 << N) - 1, p = N - 1; p >= 0; p--) { var l = from[taken]; seats[l] = hearts[p]; taken ^= 1 << l; }
            return seats;
        }

        private bool Borders()
        {
            _area = new int[N]; var coast = new int[N];
            for (var i = 0; i < _of.Length; i++) if (_of[i] is var n && n >= 0 && n < N) { _area[n]++; if (Sides(i).Any(j => _sea[j])) coast[n]++; }
            if (_area.Min() < 900 || _area.Max() > _area.Min() * _rules.LargestToSmallest || coast.Min() < 14) return false;
            var apart = _rules.Apart.Select(p => (A: Array.FindIndex(_surface, l => l.Id == p[0]), B: Array.FindIndex(_surface, l => l.Id == p[1]))).Where(p => p.A >= 0 && p.B >= 0).ToList();
            // two cells off as well, so a brook between them doesn't count as a gap
            for (var y = 0; y < H - 2; y++) for (var x = 2; x < W - 2; x++)
                {
                    int i = y * W + x, a = _of[i]; if (a < 0 || a == N) continue;
                    foreach (var j in (int[])[i + 1, i + 2, i + W, i + 2 * W, i + W + 1, i + W - 1]) if (_of[j] is var b && b >= 0 && b != a && apart.Exists(p => p.A == a && p.B == b || p.A == b && p.B == a)) return false;
                }
            var mean = _area.Average(); _minutes = _rules.MinutesAcross / (2 * Math.Sqrt(mean / 3.141592653589793)); return true;
        }

        /// <summary>The height of the ground, shaped by what each land is like.</summary>
        private void Raise()
        {
            double[] hills = _grid.Noise(Draws("hills"), 12, 4), rough = _grid.Noise(Draws("rough"), 13, 4); _ground = new double[_grid.Cells];
            for (var i = 0; i < _ground.Length; i++) _ground[i] = .05 + .16 * Math.Clamp(_toSea[i] / 30, 0, 1) + .05 * hills[i] + .62 * _range[i];
            for (var n = 0; n < N; n++)
            {
                var t = _surface[n].Terrain; if (t is { Hills: 0, Peaks: 0, Plateau: 0, Flat: 0 }) continue; var here = _grid.Soft(i => _of[i] == n);
                for (var i = 0; i < _ground.Length; i++) { if (here[i] <= 0) continue; var crest = 1 - Math.Clamp(Math.Abs(rough[i]), 0, 1); _ground[i] = (_ground[i] + here[i] * (t.Hills + t.Peaks * crest * crest)) * (1 - here[i] * t.Flat) + here[i] * t.Flat * .04; if (here[i] > .62) _ground[i] = Math.Max(_ground[i], t.Plateau + .05 * crest); }
            }
            _volcano = -1; var fire = Array.FindIndex(_surface, l => l.Terrain.Lair == "volcano");
            if (fire >= 0) { var d0 = _grid.Distance(i => _of[i] != fire); _volcano = Middle(_all, d0).At; for (var i = 0; i < _ground.Length; i++) { var d = _grid.Between(i, _volcano); if (d < 20) { var q = 1 - d / 20; _ground[i] += .75 * q * Math.Sqrt(Math.Sqrt(q)) - .5 * Math.Max(0, 1 - d / 5); } } }
            for (var i = 0; i < _ground.Length; i++) { if (_of[i] == N) _ground[i] += .12 * Math.Clamp(_grid.Between(i, _well) / 13, 0, 1); _ground[i] = _land[i] ? Math.Clamp(_ground[i], .02, 1.15) : 0; }
            _slope = new double[_grid.Cells];
            for (var i = 0; i < _slope.Length; i++) { int x = i % W, y = i / W; double dx = (_ground[x < W - 1 ? i + 1 : i] - _ground[x > 0 ? i - 1 : i]) / 2, dy = (_ground[y < H - 1 ? i + W : i] - _ground[y > 0 ? i - W : i]) / 2; _slope[i] = Math.Sqrt(dx * dx + dy * dy); }
        }

        private void Water()
        {
            var dice = Draws("rain"); var (down, upward) = _grid.Downhill([.. _ground.Select(g => g + .012 * dice.Next())], _land);
            var water = new double[_grid.Cells]; for (var i = 0; i < water.Length; i++) water[i] = !_land[i] ? 0 : _of[i] < N && _surface[_of[i]].Terrain.Dry ? .15 : 1;
            for (var k = upward.Count - 1; k >= 0; k--) if (down[upward[k]] is var to and >= 0 && _land[to]) water[to] += water[upward[k]];
            _river = new bool[_grid.Cells]; var fed = new bool[_grid.Cells]; foreach (var i in upward) if (water[i] > 330 && down[i] >= 0) fed[down[i]] = true;
            var used = new bool[_grid.Cells];
            for (var k = upward.Count - 1; k >= 0; k--)
            {
                var i = upward[k]; if (water[i] <= 330 || fed[i]) continue; var line = new List<int>();
                while (i >= 0) { line.Add(i); if (used[i] || !_land[i]) break; used[i] = true; i = down[i]; }
                if (line.Count < 14) continue; _rivers.Add([.. line]); foreach (var c in line) if (_land[c]) _river[c] = true;
            }
        }

        /// <summary>The five spots of a surface land: a town on good ground, the boss far from it, the leyline node between, and room for work and hunting.</summary>
        private int[]? PlaceAreas(int n, double[] river)
        {
            var t = _surface[n].Terrain; var here = _main[n]; var inside = new bool[_grid.Cells]; foreach (var i in here) inside[i] = true;
            var deep = _grid.Distance(i => !inside[i]); var (middle, wide) = Middle(here, deep); var harbor = t.Lair == "sea";
            var haven = Best(here, i => deep[i] > (harbor ? 2.5 : Math.Min(6, wide * .4)), i => -3 * _ground[i] - .010 * _grid.Between(i, middle) - .02 * Math.Min(river[i], 20) + (deep[i] > 8 ? .05 : 0) - (harbor ? .12 * Math.Min(_toSea[i], 20) : 0)); if (haven < 0) return null;
            bool Clear(int i) => i % W is > 20 and < W - 20 && i / W is > 34 and < H - 20;
            int boss;
            if (t.Lair == "volcano") boss = _volcano;
            else if (harbor) { var out_ = _grid.Distance(i => _land[i]); boss = Best(_all, i => _sea[i] && out_[i] > 7 && i % W is > 14 and < W - 14 && i / W is > 12 and < H - 12, i => -_grid.Between(i, haven)); }
            else boss = Best(here, i => deep[i] > Math.Min(9, wide * .5) && Clear(i), i => .02 * Math.Min(_grid.Between(i, haven), 60) + .004 * _grid.Between(i, _well) + (t.Lair == "high" ? .6 * _ground[i] : 0));
            if (boss < 0 || !harbor && _grid.Between(boss, haven) < 18) return null;
            return Rest(here, haven, boss, i => deep[i] > Math.Min(7, wide * .4), i => deep[i] > 3);
        }

        /// <summary>The dungeon between town and boss, then the works nearer to the town and the wilds wherever there is most room left.</summary>
        private int[]? Rest(int[] here, int haven, int boss, Func<int, bool> deep, Func<int, bool> open)
        {
            var dungeon = Best(here, deep, i => .03 * Math.Min(_grid.Between(i, haven), 30) + .03 * Math.Min(_grid.Between(i, boss), 30) - .003 * _grid.Between(i, _well)); if (dungeon < 0) return null;
            double Room(int i, params ReadOnlySpan<int> others) { var d = 1e9; foreach (var o in others) d = Math.Min(d, _grid.Between(i, o)); return d; }
            var works = Best(here, open, i => Math.Min(24, Room(i, haven, boss, dungeon)) - .15 * _grid.Between(i, haven)); if (works < 0) return null;
            var wilds = Best(here, open, i => Room(i, haven, boss, dungeon, works)); if (wilds < 0) return null;
            int[] spots = [haven, works, wilds, dungeon, boss]; for (var a = 0; a < 5; a++) for (var b = 0; b < a; b++) if (_grid.Between(spots[a], spots[b]) < 6) return null;
            return spots;
        }

        /// <summary>Roads take the easiest way between towns, so they cross the range at its passes. Every town and the Wellspring must be reached over land.</summary>
        private bool Roads()
        {
            var ends = _spots.Take(N).Select(s => s[0]).Append(_well).ToArray(); var cost = new double[_grid.Cells];
            for (var i = 0; i < cost.Length; i++) cost[i] = _land[i] ? 1 + 34 * _slope[i] + 9 * Math.Max(0, _ground[i] - .42) + (_river[i] ? .5 : 0) : 0;
            var dry = _grid.Distance(i => _land[i]); for (var i = 0; i < cost.Length; i++) if (!_land[i] && dry[i] < 2) cost[i] = 25;   // straits narrow enough for a bridge
            var links = new List<(double Cost, int A, int B, int[] Way)>();
            for (var a = 1; a <= N; a++)
            {
                var ways = _grid.Cheapest(cost, [ends[a]], until: ends[..a]);
                for (var b = 0; b < a; b++) if (double.IsFinite(ways.Far[ends[b]]) && ways.To(ends[b]) is var way && Bridges(way)) links.Add((ways.Far[ends[b]], a, b, way));
            }
            links = [.. links.OrderBy(l => l.Cost).ThenBy(l => l.A).ThenBy(l => l.B)]; var group = Enumerable.Range(0, N + 1).ToArray(); var built = new List<(int A, int B, double Far, int[] Way)>(); var count = new int[N + 1];
            void Build((double, int A, int B, int[] Way) l) { built.Add((l.A, l.B, _grid.Length(l.Way), l.Way)); count[l.A]++; count[l.B]++; }
            foreach (var l in links) if (group[l.A] != group[l.B]) { var (old, now) = (group[l.A], group[l.B]); for (var g = 0; g <= N; g++) if (group[g] == old) group[g] = now; Build(l); }
            if (group.Distinct().Count() > 1) return false;
            foreach (var l in links) if (!built.Exists(b => b.A == l.A && b.B == l.B) && count[l.A] < (l.A == N ? 5 : 4) && count[l.B] < 4 && Walk(built, l.A, l.B) > 1.9 * _grid.Length(l.Way)) Build(l);
            foreach (var (a, b, far, way) in built)
            {
                _roads.Add(new(Name(a), Name(b), false, far * _minutes, [.. way.Select(Spot)]));
                var top = way.MaxBy(i => _range[i]); if (_range[top] > .22 && _ground[top] > .3 && _passes.TrueForAll(p => _grid.Between(p, top) > 22)) _passes.Add(top);
            }
            return true;
        }

        private string Name(int end) => end == N ? LandSet.Wellspring : _surface[end].Id;
        private bool Bridges(int[] way) { var wet = 0; foreach (var i in way) if (_land[i]) wet = 0; else if (++wet > _rules.BridgeCells) return false; return true; }

        private double Walk(List<(int A, int B, double Far, int[] Way)> roads, int from, int to)
        {
            var far = Enumerable.Repeat(double.PositiveInfinity, N + 1).ToArray(); far[from] = 0;
            for (var round = 0; round <= N; round++) foreach (var r in roads) { far[r.A] = Math.Min(far[r.A], far[r.B] + r.Far); far[r.B] = Math.Min(far[r.B], far[r.A] + r.Far); }
            return far[to];
        }

        /// <summary>Up to three crossings where a ship saves a long walk.</summary>
        private void Ferries()
        {
            var walks = _roads.Where(r => r.To != _below?.Id).Select(r => (A: End(r.From), B: End(r.To), Far: r.Minutes / _minutes, Way: Array.Empty<int>())).ToList(); int End(string id) => id == LandSet.Wellspring ? N : Array.FindIndex(_surface, l => l.Id == id);
            var cost = new double[_grid.Cells]; for (var i = 0; i < cost.Length; i++) cost[i] = _land[i] ? 1.5 + 34 * _slope[i] + 9 * Math.Max(0, _ground[i] - .42) : _sea[i] ? .7 : 0; var made = 0;
            var pairs = from a in Enumerable.Range(0, N) from b in Enumerable.Range(0, a) let walk = Walk(walks, a, b) let near = _grid.Between(_spots[a][0], _spots[b][0]) where walk > 2 * near && walk * _minutes > _rules.MinutesAcross orderby walk / near descending, a, b select (a, b, walk);
            foreach (var (a, b, walk) in pairs.Take(5))
            {
                var way = _grid.Cheapest(cost, [_spots[a][0]], until: [_spots[b][0]]).To(_spots[b][0]); var wet = way.Count(i => !_land[i]);
                if (wet <= 2 * _rules.BridgeCells || wet * 2 < way.Length || _grid.Length(way) > walk * .65) continue;
                _roads.Add(new(Name(a), Name(b), true, 1, [.. way.Select(Spot)])); if (++made == 3) break;
            }
        }

        /// <summary>The Underdeep: a cavern land as large as the others, under the range beside the Wellspring, with ways down in different surface lands.</summary>
        private bool Underdeep(List<CaveSystem> mouths)
        {
            var dice = Draws("underdeep"); var rough = _grid.Noise(Draws("caverns"), 8, 4); var (patch, _) = _grid.Patches(i => _land[i]); var main = patch[_well];
            var start = Best(_all, i => patch[i] == main && _toSea[i] > 10 && _grid.Between(i, _well) is > 20 and < 90, i => _range[i] + .3 * dice.Next()); if (start < 0) return false;
            var cost = new double[_grid.Cells]; for (var i = 0; i < cost.Length; i++) cost[i] = patch[i] == main && _toSea[i] > 3 ? Math.Max(.3, 1 + .6 * rough[i] - .4 * _range[i]) : 0;
            var far = _grid.Cheapest(cost, [start]).Far; var cells = Enumerable.Range(0, far.Length).Where(i => double.IsFinite(far[i])).OrderBy(i => far[i]).ThenBy(i => i).Take((int)_area.Average()).ToArray();
            _under = new bool[_grid.Cells]; foreach (var i in cells) _under[i] = true;
            var (caverns, _) = _grid.Patches(i => _under[i]); cells = CellsWhere(i => caverns[i] == caverns[start]); _under = [.. caverns.Select(c => c == caverns[start])]; _cavern = cells;   // no corner that only a slanted step reaches
            var deep = _grid.Distance(i => !_under[i]); var (middle, wide) = Middle(cells, deep);
            var haven = Best(cells, i => deep[i] > Math.Min(6, wide * .4), i => -_grid.Between(i, middle)); if (haven < 0) return false;
            var boss = Best(cells, i => deep[i] > Math.Min(6, wide * .4), i => _grid.Between(i, haven) + .3 * _grid.Between(i, _well)); if (boss < 0 || _grid.Between(boss, haven) < 18) return false;
            if (Rest(cells, haven, boss, i => deep[i] > Math.Min(6, wide * .4), i => deep[i] > 3) is not { } spots) return false; _spots = [.. _spots, spots];
            // the ways down: in three lands, away from towns and lairs, on steep ground near the caverns
            var under = _grid.Distance(i => _under[i]); var taken = _spots.Take(N).SelectMany(s => s).Append(_well).ToArray();
            var ways = Enumerable.Range(0, N).Select(n => Best(_main[n], i => patch[i] == main && _toSea[i] > 4 && taken.All(s => _grid.Between(s, i) > 9), i => 5 * Math.Min(_slope[i], .1) - .01 * under[i])).Select((at, n) => (At: at, n)).Where(m => m.At >= 0)
                .OrderBy(m => Math.Floor(under[m.At] / 25)).ThenBy(m => SeedDraw.Share(seed, "mouths", m.n)).Take(_rules.CaveMouths).ToList(); if (ways.Count < _rules.CaveMouths) return false;
            var walk = new double[_grid.Cells]; for (var i = 0; i < walk.Length; i++) walk[i] = _land[i] ? 1 + 34 * _slope[i] : 0;
            var down = new double[_grid.Cells]; for (var i = 0; i < down.Length; i++) down[i] = _under[i] ? 1 : patch[i] == main ? 3 : 0;
            foreach (var (at, n) in ways)
            {
                mouths.Add(new(Spot(at), _surface[n].Id, 1)); int[] above = _grid.Cheapest(walk, [_spots[n][0]], until: [at]).To(at), beneath = _grid.Cheapest(down, [at], until: [haven]).To(haven);
                if (above[0] != _spots[n][0] || beneath[0] != at) return false; int[] way = [.. above, .. beneath[1..]]; _roads.Add(new(_surface[n].Id, _below!.Id, false, _grid.Length(way) * _minutes, [.. way.Select(Spot)]));
            }
            return true;
        }

        /// <summary>Cave systems along the range, spread out. Every world has them, for the deeds that count caves.</summary>
        private List<CaveSystem>? Caves()
        {
            var dice = Draws("caves"); var (patch, _) = _grid.Patches(i => _land[i]); var spots = _spots.Take(N).SelectMany(s => s).Append(_well).ToArray(); var found = new List<int>();
            var room = CellsWhere(i => patch[i] == patch[_well] && _of[i] < N && _range[i] is > .25 and < .8 && spots.All(s => _grid.Between(s, i) > 6)); if (room.Length < 100) return null;
            while (found.Count < _rules.CaveSystems)
            {
                double best = -1; var at = -1; for (var c = 0; c < 60; c++) { var i = room[dice.Below(room.Length)]; var d = found.Count == 0 ? 1 : found.Min(f => _grid.Between(f, i)); if (d > best) { best = d; at = i; } }
                if (best < 1 || found.Count > 0 && best < 6) return null; found.Add(at);
            }
            return [.. found.Select(i => new CaveSystem(Spot(i), _surface[_of[i]].Id, _rules.CavesInSystem[0] + dice.Below(_rules.CavesInSystem[1] - _rules.CavesInSystem[0] + 1)))];
        }

        /// <summary>Small pieces of missing lands, all on the Great Range, away from towns and lairs and from each other.</summary>
        private List<MapOutpost>? Outposts(List<CaveSystem> caves)
        {
            var (patch, _) = _grid.Patches(i => _land[i]); var taken = _spots.Take(N).SelectMany(s => (int[])[s[0], s[4]]).Append(_well).ToList(); var mouths = caves.Select(c => c.Mouth.Y * W + c.Mouth.X).ToHashSet(); var found = new List<MapOutpost>(); var range = CellsWhere(i => _range[i] > .06 && patch[i] == patch[_well] && _of[i] < N);
            foreach (var o in set.OutpostsOf(facts.Lands))
            {
                var dice = Draws("outpost." + o.Id); double North(int i) => 1 - (double)(i / W) / H; bool Free(int i) => taken.All(s => _grid.Between(s, i) > 12);
                var at = o.Where switch
                {
                    "peak" => Best(range, i => _range[i] > HighRange && Free(i), i => _ground[i] + 1.2 * North(i) + .1 * dice.Next()),
                    "root" => Best(range, i => _range[i] is > .06 and < .35 && Free(i), i => -1.2 * North(i) - _ground[i] + .1 * dice.Next()),
                    "cliff" => Best(range, i => _range[i] > .2 && Free(i), i => 4 * _slope[i] + .2 * dice.Next()),
                    "cave" => Best(range, i => mouths.Contains(i) && Free(i), i => dice.Next()),
                    _ => Best(range, i => _range[i] > HighRange && Free(i), i => .01 * taken.Min(s => _grid.Between(s, i)) + .2 * dice.Next()),
                };
                if (at < 0) return null; taken.Add(at); found.Add(new(o.Id, o.Copies, _surface[_of[at]].Id, Spot(at)));
            }
            return found;
        }

        /// <summary>Where dungeon cores can grow: the dungeon area first, then as far from it, the town and the lair as the land allows.</summary>
        private List<int> Nodes(int n, IEnumerable<int> inside)
        {
            var s = _spots[n]; var nodes = new List<int> { s[3] }; var room = inside.Where(i => _grid.Between(i, s[0]) > AwayFromTown).ToArray(); var dice = Draws("nodes." + n);
            while (nodes.Count < _rules.DungeonsAtMost)
            {
                double best = -1; var at = room[0]; for (var c = 0; c < 80; c++) { var i = room[dice.Below(room.Length)]; var d = Math.Min(nodes.Min(k => _grid.Between(k, i)), Math.Min(_grid.Between(i, s[0]), _grid.Between(i, s[4]))); if (d > best) { best = d; at = i; } }
                nodes.Add(at);
            }
            return nodes;
        }

        private SeededWorld Finish(List<CaveSystem> caves, List<CaveSystem> mouths, List<MapOutpost> outposts)
        {
            var lands = new List<MapLand>(); var lines = new List<Leyline>(); var mean = _area.Average(); var all = _surface.Concat(_below is null ? [] : [_below]).ToArray(); var nodesOf = new List<List<int>>(); var density = new List<double>();
            for (var n = 0; n < all.Length; n++)
            {
                var def = all[n]; var nodes = Nodes(n, def.Below ? _cavern : _main[n].Where(i => _toSea[i] > 3)); nodesOf.Add(nodes);
                var aether = set.AetherOf(facts, def.Id);
                density.Add(aether.Values.Sum()); var dice = Draws("cores." + def.Id); var cells = def.Below ? _cavern.Length : _area[n];
                lands.Add(new()
                {
                    Id = def.Id, Below = def.Below, Cells = cells, Size = cells / mean, Aether = aether, Boss = def.Boss,
                    Areas = [.. _spots[n].Select((s, i) => new MapArea(def.Areas[i], (AreaKind)i, def.Tiers[i], Spot(s)))],
                    Dungeons = [.. nodes.Select(i => new DungeonSite(Spot(i), Aspect(aether, dice.Next())))],
                });
                // one trunk from the heart of the world, then always the shortest stretch to a place that has no line yet: the town, whose shrine needs one, and every node
                var left = nodes.Append(_spots[n][0]).ToList(); var joined = new List<int>();
                while (left.Count > 0)
                {
                    var (from, to) = joined.Count == 0 ? (_well, left.MinBy(i => _grid.Between(i, _well))) : joined.SelectMany(j => left, (j, i) => (j, i)).MinBy(x => _grid.Between(x.j, x.i));
                    lines.Add(new(def.Id, Spot(from), Spot(to))); left.Remove(to); joined.Add(to);
                }
            }
            // the three lands with the densest aether are joined to each other as well
            var dense = Enumerable.Range(0, all.Length).OrderByDescending(n => density[n]).ThenBy(n => n).Take(3).ToArray(); for (var i = 0; i < dense.Length; i++) { var (a, b) = (dense[i], dense[(i + 1) % dense.Length]); lines.Add(new(all[a].Id, Spot(nodesOf[a][0]), Spot(nodesOf[b][0]))); }
            return new()
            {
                Facts = facts, Width = W, Height = H, MinutesPerCell = _minutes, Lands = lands, Wellspring = Spot(_well), Roads = _roads, Passes = [.. _passes.Select(Spot)], Rivers = [.. _rivers.Select(r => (IReadOnlyList<MapSpot>)[.. r.Select(Spot)])], Leylines = lines,
                Caves = caves, Mouths = mouths, Outposts = outposts, Factions = [.. set.FactionsOf(facts)], Titan = set.TitanOf(facts.Lands),
                LandOf = [.. _of.Select(o => o < 0 ? (byte)SeededWorld.NoLand : (byte)o)], Under = _under.Length > 0 ? _under : new bool[_grid.Cells], Ground = [.. _ground.Select(g => (float)g)], Range = [.. _range.Select((r, i) => _land[i] ? (float)r : 0)],
            };
        }

        private static string Aspect(Dictionary<string, double> aether, double share)
        {
            // rich aspects count for much more than the rest, so a core mostly fits its land
            var weights = aether.Select(a => (a.Key, W: a.Value * a.Value * a.Value)).ToList(); var at = share * weights.Sum(w => w.W); foreach (var (id, w) in weights) if ((at -= w) < 0) return id; return weights[^1].Key;
        }

        /// <summary>The cell with the highest score, the first of equals. -1 when none will do.</summary>
        private static int Best(int[] cells, Func<int, bool> may, Func<int, double> score) { var at = -1; var best = double.NegativeInfinity; foreach (var i in cells) if (may(i) && score(i) is var s && s > best) { best = s; at = i; } return at; }

        private int[] CellsWhere(Func<int, bool> may) { var found = new List<int>(); foreach (var i in _all) if (may(i)) found.Add(i); return [.. found]; }

        /// <summary>The cell farthest from the edge, and how far that is.</summary>
        private static (int At, double Wide) Middle(int[] cells, double[] toEdge) { var at = cells[0]; foreach (var i in cells) if (toEdge[i] > toEdge[at]) at = i; return (at, toEdge[at]); }

        private static IEnumerable<int> Sides(int i) { int x = i % W, y = i / W; if (x > 0) yield return i - 1; if (x < W - 1) yield return i + 1; if (y > 0) yield return i - W; if (y < H - 1) yield return i + W; }
    }
}
