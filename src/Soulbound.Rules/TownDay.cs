namespace Soulbound.Rules;

/// <summary>A place to stand, and which way whoever stands there looks, as one long.</summary>
public readonly record struct Stand(double X, double Z, double FaceX, double FaceZ);

/// <summary>Where one of the town's people is by day, in the evening and at night, and the three ways between: to work, to the evening and home.</summary>
public sealed record PostDay(PostDef Post, Stand Day, Stand Evening, Stand Night, IReadOnlyList<(double X, double Z)>[] Walks);

/// <summary>Where a raid on a town is met: the guards' places in a row, the way they look, which is where the raiders come from, and where those begin.</summary>
public sealed record RaidField(IReadOnlyList<(double X, double Z)> Posts, double OutX, double OutZ, (double X, double Z) From);

/// <summary>
/// Where the people of a town that the seed laid out spend their day, and the ways they walk around everything that stands there. It follows from the plan of the town alone, with nothing but + - * / and square roots, so everybody sees the same people in the same places.
/// It takes some hundredths of a second, so the game works it out beside the picture.
/// </summary>
public sealed class TownDay
{
    /// <summary>How much room somebody needs who walks here.</summary>
    public const double Room = .45;
    private const double Cell = .75, Apart = 1.5;
    private const int Half = 170, Side = 2 * Half + 1;   // the ways are looked for as far as 127 m from the middle

    private readonly WorldGround _g;
    private readonly TownPlan _plan;
    private readonly byte[] _free = new byte[Side * Side];   // 0 is not looked at yet, 1 free, 2 not
    private readonly List<TownThing>[] _near = new List<TownThing>[Coarse * Coarse];
    private const int Coarse = 36;   // squares of 8 m, for the things that stand there
    private readonly Dictionary<(int, int), List<WorldThing>> _trees = [];
    private readonly object _lock = new();

    public TownPlan Plan => _plan;
    public IReadOnlyList<PostDay> All { get; }
    /// <summary>Where the trader stands who sells to those the town keeps out.</summary>
    public Stand Stall { get; }

    /// <summary>What a town's goods and boxes can stand beside.</summary>
    internal static readonly string[] WaresBy = ["market", "stall", "forge", "inn", "healer", "workbench", "hall", "clerk"];
    /// <summary>Where the goods and the boxes stand that somebody could take from: near whoever they belong to, but not under their nose.</summary>
    public IReadOnlyList<(TheftPlace Place, double X, double Z)> Wares { get; }
    /// <summary>Where a raid is met, or null where no road leads to the gates over open ground. Nobody raids such a town.</summary>
    public RaidField? Raid { get; }

    public TownDay(WorldGround ground, TownPlan plan, TownFolkSet set, IReadOnlyList<TheftPlace>? wares = null)
    {
        _g = ground; _plan = plan;
        for (var i = 0; i < _near.Length; i++) _near[i] = [];
        foreach (var t in plan.Things) if (t.What != TownPlan.Arch) for (var j = Wide(t.Z - plan.Place.Z - 9); j <= Wide(t.Z - plan.Place.Z + 9); j++) for (var i = Wide(t.X - plan.Place.X - 9); i <= Wide(t.X - plan.Place.X + 9); i++) _near[j * Coarse + i].Add(t);
        All = Places(set); Stall = All.FirstOrDefault(p => p.Post.Work == "gate_stall")?.Day ?? default;
        Wares = [.. Put(wares ?? [])]; Raid = Field();
    }

    private static int Wide(double off) => Math.Clamp((int)Math.Floor(off / 8 + Coarse / 2.0), 0, Coarse - 1);

    // ---- who stands where -------------------------------------------------------------------------

    private List<PostDay> Places(TownFolkSet set)
    {
        var p = _plan; double mx = p.Place.X, mz = p.Place.Z; var taken = new Dictionary<string, List<(double X, double Z)>> { ["day"] = [], ["evening"] = [], ["night"] = [], ["door"] = [] };
        var inn = p.Things.First(t => t.What == "inn"); var homes = p.Things.Where(TownPlan.IsHome).ToList(); var middle = p.Things.FirstOrDefault(t => t.What == TownPlan.Fountain) ?? new TownThing("", mx, mz, 1, 0, 2.8); _square = (middle.X, middle.Z + middle.Reach + 1);
        (double X, double Z)[] gates = [.. p.Gates.OrderBy(g => TownPlan.Off(g.X - p.TheShrine.X, g.Z - p.TheShrine.Z))];   // the one before the shrine first
        if (gates.Length == 0) gates = [(mx + TownPlan.WallAt, mz)]; var door = 0; var guests = 0; var all = new List<PostDay>();
        foreach (var post in set.Posts)
        {
            var home = Front(homes.Count == 0 ? inn : homes[door % homes.Count], 0, 1); if (post.Night == "home") door++;
            string[] when = post.Evening != post.Work ? ["day"] : post.Night != post.Evening ? ["day", "evening"] : ["day", "evening", "night"];
            var day = Spot(post.Work, when); var evening = post.Evening == post.Work ? day : Spot(post.Evening, "evening"); var night = post.Night == post.Evening ? evening : post.Night == post.Work ? day : Spot(post.Night, post.Night == "home" ? "door" : "night");
            all.Add(new(post, day, evening, night, [Way(night, day), Way(day, evening), Way(evening, night)]));

            Stand Spot(string id, params string[] at) => id switch
            {
                "home" => Free(home, at),
                "inn" => Free(Front(inn, -2.4, 1.2), at),
                "inn_door" => Free(Front(inn, 2.6, 1.2), at),
                "inn_table" => Table(at),
                "hall" => Free(Front(homes.Count == 0 ? inn : homes[0], 1.6, 1.4), at),   // the house next to the square belongs to whoever leads the town
                "forge" => Work(Crafting.Forge, at), "healer" => Work(Crafting.BrewingTable, at), "workbench" => Work(Crafting.Workbench, at), "fire" => Work(Crafting.CookingFire, at),
                "gate" => Gate(gates[0], 7, 2.6, false, at),
                "road" => Gate(gates[^1], 12, 2.8, false, at),   // by the gate farthest from the shrine, where the land's work begins
                "gate_stall" => Before(p.TheShrine, 6.5, at),
                "shrine" => Round(p.TheShrine, 4.4, at),
                "market" => Round(middle, 7.5, at),
                "square" => Round(middle, 4.6, at),
                "bench" => Round(middle, 3.6, at),
                _ when id.StartsWith("gate_") => Guard(int.Parse(id[5..]) - 1, at),
                _ => throw new InvalidOperationException($"Nobody knows where '{id}' is in a town."),
            };
            Stand Work(string what, string[] at) { var t = p.Things.First(x => x.What == what); return Free(Front(t, 1.5, .9), at); }
// One before each gate, then a second on the other side of its way, then two inside of it. Whoever is left walks the square.
            Stand Guard(int n, string[] at) => n / gates.Length is var k && k < 4 ? Gate(gates[n % gates.Length], k < 2 ? -1.6 : 4, 3, k % 2 == 1, at) : Round(middle, 9.5, at);
        }
        return all;

        // So far before the front of something, and to the side of its middle, with the back to it.
        Stand Front(TownThing t, double side, double before) { var deep = TownPlan.Half(t).Deep + before; return new(t.X + t.FaceX * deep - t.FaceZ * side, t.Z + t.FaceZ * deep + t.FaceX * side, t.FaceX, t.FaceZ); }
        // Inside or before a gate, beside the way that comes through.
        Stand Gate((double X, double Z) g, double inside, double side, bool other, string[] at)
        {
            double dx = g.X - mx, dz = g.Z - mz, l = TownPlan.Off(dx, dz); dx /= l; dz /= l; if (other) side = -side; double x = g.X - dx * inside - dz * side, z = g.Z - dz * inside + dx * side; return Free(new(x, z, inside > 0 ? -dx : dx, inside > 0 ? -dz : dz), at);
        }
// Beside the shrine, on the side of the gate, and far enough from the guards for those they are after.
        Stand Before(TownThing t, double far, string[] at)
        {
            Stand? best = null; var near = double.MaxValue;
            for (var n = 0; n < 72; n++) { var (dx, dz) = TownPlan.At(n * 5); double x = t.X + dx * far, z = t.Z + dz * far, gap = gates.Min(g => TownPlan.Off(g.X - x, g.Z - z)); if (gap < 13 || gap >= near || !Clear(x, z, 1)) continue; near = gap; best = new(x, z, -dx, -dz); }
            return Free(best ?? new(t.X + t.FaceX * far, t.Z + t.FaceZ * far, -t.FaceX, -t.FaceZ), at);
        }
        // Around something, looking outward, with the most room to the others who are there.
        Stand Round(TownThing t, double far, string[] at)
        {
            (double X, double Z, double Dx, double Dz) best = default; var most = -1.0;
            for (var n = 0; n < 24; n++) { var (dx, dz) = TownPlan.At(n * 15); double x = t.X + dx * far, z = t.Z + dz * far; if (!Clear(x, z)) continue; var gap = Math.Min(12, at.SelectMany(w => taken[w]).Select(o => TownPlan.Off(o.X - x, o.Z - z)).DefaultIfEmpty(12).Min()); if (gap > most) (most, best) = (gap, (x, z, dx, dz)); }
            return Free(most < 0 ? new(t.X + far, t.Z, 1, 0) : new(best.X, best.Z, best.Dx, best.Dz), at);
        }
        // The guests of the inn stand together in fours before it.
        Stand Table(string[] at)
        {
            var n = guests++; var table = Front(inn, n % 8 < 4 ? -5.4 : 5.4, 2.6); var (dx, dz) = TownPlan.At(n % 4 * 90 + 45); var s = Free(new(table.X + dx * 1.2, table.Z + dz * 1.2, -dx, -dz), at);
            double fx = table.X - s.X, fz = table.Z - s.Z, l = TownPlan.Off(fx, fz); return l < .1 ? s : s with { FaceX = fx / l, FaceZ = fz / l };
        }
        // The closest free ground to where they mean to stand, a little apart from whoever is there at the same time, and where the square can be reached.
        Stand Free(Stand at, params string[] when)
        {
            for (var i = 0; i < 1200; i++)
            {
                var (dx, dz) = TownPlan.At(i * 137.5 % 360); var far = .22 * Math.Sqrt(i); double x = at.X + dx * far, z = at.Z + dz * far; if (!Clear(x, z) || when.Any(w => taken[w].Exists(o => TownPlan.Off(o.X - x, o.Z - z) < Apart)) || !Reached(x, z)) continue;
                foreach (var w in when) taken[w].Add((x, z)); return at with { X = x, Z = z };
            }
            throw new InvalidOperationException($"Nobody can stand near {at.X:0}, {at.Z:0} in {p.Place.Id}.");
        }
        IReadOnlyList<(double X, double Z)> Way(Stand a, Stand b) => TownPlan.Off(a.X - b.X, a.Z - b.Z) < .1 ? [(a.X, a.Z)] : Path(a.X, a.Z, b.X, b.Z) ?? throw new InvalidOperationException($"No way on foot in {p.Place.Id} from {a} to {b}.");
    }

    // ---- goods and boxes ------------------------------------------------------------------------------

    private IEnumerable<(TheftPlace, double, double)> Put(IReadOnlyList<TheftPlace> wares)
    {
        var homes = _plan.Things.Where(TownPlan.IsHome).ToList(); var inn = _plan.Things.First(t => t.What == "inn"); var taken = All.SelectMany(p => new[] { p.Day, p.Evening, p.Night }).Select(s => (s.X, s.Z)).ToList(); var benches = _plan.Things.Where(t => t.What is Crafting.Forge or Crafting.Workbench or Crafting.BrewingTable or Crafting.CookingFire).ToList();
        foreach (var w in wares)
        {
            // Goods lie at the side of what they belong to, a box stands behind it.
            var (x, z) = w.By switch
            {
                "market" => Beside(All.First(p => p.Post.Id == "trader").Day), "stall" => Beside(Stall), "forge" => Around(Thing(Crafting.Forge)), "healer" => Around(Thing(Crafting.BrewingTable)), "workbench" => Around(Thing(Crafting.Workbench)), "inn" => Around(inn),
                "hall" => Around(homes.Count == 0 ? inn : homes[0]), "clerk" => Around(homes.Count < 2 ? inn : homes[1]), _ => throw new InvalidOperationException($"Nobody knows where '{w.By}' is in a town."),
            };
            // Far enough from people and from places to work at that nobody means one and gets the other.
            for (var i = 0; ; i++)
            {
                var apart = i < 1000 ? 2.7 : 1.4; if (i == 2500) throw new InvalidOperationException($"No room for {w.Id} near {x:0}, {z:0}."); var (dx, dz) = TownPlan.At(i * 137.5 % 360); var far = .2 * Math.Sqrt(i); double ax = x + dx * far, az = z + dz * far; if (!Clear(ax, az, .6) || taken.Exists(o => TownPlan.Off(o.X - ax, o.Z - az) < apart) || benches.Exists(t => TownPlan.Off(t.X - ax, t.Z - az) < 3.3) || !Reached(ax, az)) continue;
                taken.Add((ax, az)); yield return (w, ax, az); break;
            }
            TownThing Thing(string what) => _plan.Things.First(t => t.What == what);
            (double, double) Beside(Stand s) => (s.X - s.FaceX * .8 - s.FaceZ * 1.9, s.Z - s.FaceZ * .8 + s.FaceX * 1.9);
            (double, double) Around(TownThing t) { var (wide, deep) = TownPlan.Half(t); double side = w.Locked ? wide * .5 : wide + 1, front = w.Locked ? -deep - 1 : deep * .3; return (t.X + t.FaceX * front - t.FaceZ * side, t.Z + t.FaceZ * front + t.FaceX * side); }
        }
    }

    // ---- raids ----------------------------------------------------------------------------------------

    /// <summary>So far outside of a gate the guards stand, on ground that raiders can walk on, and so much farther out the raid begins.</summary>
    private static readonly double[] PostsOut = [19, 15, 24, 11], RaidsFrom = [72, 62, 52, 42, 33], Turned = [0, 8, -8, 16, -16, 24, -24, 32, -32, 40, -40, 50, -50], Row = [-4.5, -1.6, 1.6, 4.5];

    /// <summary>The gate farthest from the shrine whose way out crosses open ground: the raiders come straight at it, and the guards stand in a row before it.</summary>
    private RaidField? Field()
    {
        double mx = _plan.Place.X, mz = _plan.Place.Z; var gates = _plan.Gates.OrderByDescending(g => TownPlan.Off(g.X - _plan.TheShrine.X, g.Z - _plan.TheShrine.Z)).ToList(); if (gates.Count == 0) gates = [(mx + TownPlan.WallAt, mz)];
        foreach (var (trees, row, shrine) in ((bool, double[], double)[])[(true, Row, 17), (false, Row, 17), (true, Row, 11), (false, [0], 11)]) foreach (var far in RaidsFrom) foreach (var g in gates) foreach (var post in PostsOut) foreach (var turn in Turned)
                    {
                        // The way out through the gate, and the raiders' way in, which may come at a slant.
                        double ox = (g.X - mx) / TownPlan.WallAt, oz = (g.Z - mz) / TownPlan.WallAt; var (c, s) = TownPlan.At(turn); double dx = ox * c - oz * s, dz = ox * s + oz * c, px = g.X + ox * post, pz = g.Z + oz * post;
                        if (TownPlan.Off(px - _plan.TheShrine.X, pz - _plan.TheShrine.Z) < shrine) continue; var posts = Row.Select((side, i) => (X: px + dx * (i is 1 or 2 ? 1.5 : 0) - dz * side, Z: pz + dz * (i is 1 or 2 ? 1.5 : 0) + dx * side)).ToList(); if (!posts.TrueForAll(p => Clear(p.X, p.Z) && TownPlan.Off(p.X - mx, p.Z - mz) > _plan.Place.Radius + 3 && TownPlan.Off(p.X - _plan.TheShrine.X, p.Z - _plan.TheShrine.Z) > 8) || !Reached(px, pz)) continue;
                        double fx = px + dx * far, fz = pz + dz * far; if (!row.All(side => Clear(fx - dz * side, fz + dx * side) && Walks(px - dz * side, pz + dx * side, fx - dz * side, fz + dx * side, trees))) continue;
                        return new(posts, dx, dz, (fx, fz));
                    }
        return null;

        bool Walks(double ax, double az, double bx, double bz, bool trees)
        {
            var n = (int)Math.Ceiling(TownPlan.Off(bx - ax, bz - az) / .5); for (var i = 0; i <= n; i++) { double t = i / (double)n, x = ax + (bx - ax) * t, z = az + (bz - az) * t; if (trees ? !Clear(x, z) : TownPlan.Off(x - _plan.TheShrine.X, z - _plan.TheShrine.Z) < 12 || !(_g.WayGap(x, z) < 1.4) && (_g.RiverGap(x, z) < 1.5 || !_g.Standable(x, z, Room))) return false; }
            return true;
        }
    }

    // ---- where somebody can walk ----------------------------------------------------------------------

    /// <summary>Whether somebody can stand here: clear of everything that was built and grew, dry, and not on a steep slope.</summary>
    public bool Clear(double x, double z, double room = Room)
    {
        foreach (var t in _near[Wide(z - _plan.Place.Z) * Coarse + Wide(x - _plan.Place.X)])
        {
            double dx = x - t.X, dz = z - t.Z, front = Math.Abs(dx * t.FaceX + dz * t.FaceZ), side = Math.Abs(dx * t.FaceZ - dz * t.FaceX); var (wide, deep) = TownPlan.Half(t); double a = Math.Max(0, side - wide), b = Math.Max(0, front - deep); if (a * a + b * b < room * room) return false;
        }
        if (TownPlan.Off(x - _plan.Place.X, z - _plan.Place.Z) < TownPlan.WallAt - 2) return !(_g.RiverGap(x, z) < 1.5) || _g.WayGap(x, z) < 1.4;   // nothing grows inside, the ground is level, and a way over the river is a bridge or a ford
        if (_g.WayGap(x, z) < 1.4) return true; if (_g.RiverGap(x, z) < 1.5 || !_g.Standable(x, z, room)) return false; int c = (int)Math.Floor((x - _g.Patch.X) / WorldScenery.Square), r = (int)Math.Floor((z - _g.Patch.Z) / WorldScenery.Square);
        for (var j = r - 1; j <= r + 1; j++) for (var i = c - 1; i <= c + 1; i++) { if (!_trees.TryGetValue((i, j), out var here)) _trees[(i, j)] = here = [.. WorldScenery.In(_g, i, j).Where(t => t.Solid > 0)]; foreach (var t in here) if (TownPlan.Off(t.X - x, t.Z - z) < room + t.Solid) return false; }
        return true;
    }

    /// <summary>A way on foot around everything between two places near this town, or null if there is none.</summary>
    public IReadOnlyList<(double X, double Z)>? Path(double ax, double az, double bx, double bz) { lock (_lock) return Find(ax, az, bx, bz); }

    private readonly int[] _came = new int[Side * Side], _seen = new int[Side * Side];
    private readonly float[] _cost = new float[Side * Side];
    private readonly PriorityQueue<int, (float, int)> _open = new();
    private int _search;
    /// <summary>1 for ground that is joined to the square, 2 for ground that isn't.</summary>
    private readonly byte[] _joined = new byte[Side * Side];
    private readonly List<int> _marked = [];
    private (double X, double Z) _square;

    /// <summary>Whether a way on foot leads from here to the square. Whatever the search has seen counts for the next one.</summary>
    private bool Reached(double x, double z)
    {
        if (Next(x, z) is not { } at) return false; if (_joined[at] != 0) return _joined[at] == 1;
        var found = Find(x, z, _square.X, _square.Z, always: true) is not null; foreach (var n in _marked) _joined[n] = found ? (byte)1 : (byte)2; return found;
    }

    private bool Free(int n) { if (_free[n] == 0) _free[n] = Clear(_plan.Place.X + (n % Side - Half) * Cell, _plan.Place.Z + (n / Side - Half) * Cell) ? (byte)1 : (byte)2; return _free[n] == 1; }
    private int? Next(double x, double z)
    {
        int c = (int)Math.Floor((x - _plan.Place.X) / Cell + .5) + Half, r = (int)Math.Floor((z - _plan.Place.Z) / Cell + .5) + Half;
        for (var far = 0; far < 4; far++) for (var j = -far; j <= far; j++) for (var i = -far; i <= far; i++) if (Math.Max(Math.Abs(i), Math.Abs(j)) == far && c + i is > 0 and < Side - 1 && r + j is > 0 and < Side - 1 && Free((r + j) * Side + c + i) && Straight((r + j) * Side + c + i)) return (r + j) * Side + c + i; return null;
        // Whoever stands inside of something, pushed there in a fight, steps out of it first.
        bool Straight(int n) => !Clear(x, z) || Line(x, z, _plan.Place.X + (n % Side - Half) * Cell, _plan.Place.Z + (n / Side - Half) * Cell);
    }

    private List<(double X, double Z)>? Find(double ax, double az, double bx, double bz, bool always = false)
    {
        if (!always && Line(ax, az, bx, bz)) return [(ax, az), (bx, bz)]; if (Next(ax, az) is not { } from || Next(bx, bz) is not { } to) return null;
        _open.Clear(); _marked.Clear(); _marked.Add(from); _search++; _seen[from] = _search; _came[from] = from; _cost[from] = 0; _open.Enqueue(from, (0, from)); const float across = 1.41421356f;
        while (_open.TryDequeue(out var n, out var rank))
        {
            if (n == to) break; if (rank.Item1 > _cost[n] + Guess(n) + .001f) continue; int c = n % Side, r = n / Side;
            for (var j = -1; j <= 1; j++) for (var i = -1; i <= 1; i++)
                {
                    if (i == 0 && j == 0 || c + i is <= 0 or >= Side - 1 || r + j is <= 0 or >= Side - 1) continue; var m = n + j * Side + i; if (!Free(m) || i != 0 && j != 0 && (!Free(n + i) || !Free(n + j * Side))) continue;
                    var cost = _cost[n] + (i != 0 && j != 0 ? across : 1); if (_seen[m] == _search && cost >= _cost[m]) continue; if (_seen[m] != _search) _marked.Add(m); _seen[m] = _search; _cost[m] = cost; _came[m] = n; _open.Enqueue(m, (cost + Guess(m), m));
                }
        }
        if (_seen[to] != _search) return null; if (always) return []; var cells = new List<(double X, double Z)> { (bx, bz) }; for (var n = to; ; n = _came[n]) { cells.Add((_plan.Place.X + (n % Side - Half) * Cell, _plan.Place.Z + (n / Side - Half) * Cell)); if (n == from) break; }
        cells.Add((ax, az)); cells.Reverse(); var way = new List<(double X, double Z)> { cells[0] };
        // Straighten it: from each point, go on to the last one that can be reached in a line.
        for (var at = 0; at < cells.Count - 1;) { var next = at + 1; for (var j = Math.Min(cells.Count - 1, at + 60); j > next; j--) if (Line(cells[at].X, cells[at].Z, cells[j].X, cells[j].Z)) { next = j; break; } way.Add(cells[next]); at = next; }
        return way;

        float Guess(int n) { int dx = Math.Abs(n % Side - to % Side), dz = Math.Abs(n / Side - to / Side); return Math.Max(dx, dz) + (across - 1) * Math.Min(dx, dz); }
    }

    private bool Line(double ax, double az, double bx, double bz) { var n = (int)Math.Ceiling(TownPlan.Off(ax - bx, az - bz) / .3); for (var i = 0; i <= n; i++) { var t = n == 0 ? 0 : i / (double)n; if (!Open(ax + (bx - ax) * t, az + (bz - az) * t)) return false; } return true; }
    /// <summary>The same as <see cref="Clear"/>, quicker where the four points of the grid around it are free. Nothing that stands here is so small that it fits between them.</summary>
    private bool Open(double x, double z)
    {
        int c = (int)Math.Floor((x - _plan.Place.X) / Cell) + Half, r = (int)Math.Floor((z - _plan.Place.Z) / Cell) + Half; if (c is < 0 or >= Side - 1 || r is < 0 or >= Side - 1) return false; var n = r * Side + c;
        return Free(n) && Free(n + 1) && Free(n + Side) && Free(n + Side + 1) || Clear(x, z);
    }
}
