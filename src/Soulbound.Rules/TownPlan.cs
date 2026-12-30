namespace Soulbound.Rules;

/// <summary>One thing that people built in a town of the seed.</summary>
/// <param name="What">A house, "wall", "tower", "arch", "lamp", "shrine", or the id of a place to work at.</param>
/// <param name="FaceX">Which way its front looks, east, with <paramref name="FaceZ"/> south. Together they are one long.</param>
/// <param name="Reach">How far from its middle nothing else may stand.</param>
public sealed record TownThing(string What, double X, double Z, double FaceX, double FaceZ, double Reach);

/// <summary>
/// Where everything stands in a town that nobody made by hand: a wall with a gate wherever a road or trail comes in, the places to work at around the square, and houses along the ways. The shrine stands before the gate with a second forge, workbench and brewing table, because whoever a town keeps out needs them most.
/// It follows from the seed alone and uses only + - * / and square roots, like the ground it stands on.
/// </summary>
public sealed class TownPlan
{
    public const string Shrine = "shrine", Lamp = "lamp", Fountain = "fountain", Wall = "wall", Tower = "tower", Arch = "arch";
    /// <summary>From the middle to the wall. The ground is level up to a little beyond it.</summary>
    public const double WallAt = 58.5;
    private const double Piece = 8, TowerOff = 5.7, TowerRoom = 4.6, OpenFrom = 8, Square = 13;
    /// <summary>From the shrine to the gate, so that guards who stand there leave everybody at the shrine alone.</summary>
    private const double FromGate = 20;
    /// <summary>How much higher one side may lie than the other, for each meter from the middle to the side.</summary>
    private const double Level = .28;
    private static readonly string[] Homes = ["house_a", "house_b", "house_c", "shop"];

    private readonly WorldGround _g;
    private readonly List<TownThing> _all = [];
    private readonly List<(double X, double Z)> _gates = [];

    public WorldPlace Place { get; }
    /// <summary>Everything that stands here. Walls and gates first, then from the shrine outward.</summary>
    public IReadOnlyList<TownThing> Things => _all;
    /// <summary>The middle of each gate.</summary>
    public IReadOnlyList<(double X, double Z)> Gates => _gates;
    public TownThing TheShrine { get; }
    public int Houses => _all.Count(t => IsHome(t) || t.What == "inn");
    public static bool IsHome(TownThing t) => Homes.Contains(t.What);

    /// <summary>The towns of a world that the seed lays out: all but the one that stands on the hand-made patch.</summary>
    public static IEnumerable<WorldPlace> In(WorldGround ground) => ground.Places.Where(p => p.Kind == PlaceKind.Haven && !Handmade(ground, p) || p.Kind == PlaceKind.Wellspring);
    private static bool Handmade(WorldGround g, WorldPlace p) => Off(p.X - g.Patch.X, p.Z - g.Patch.Z) < 1;

    /// <param name="place">One of <see cref="In"/>. At the Wellspring nobody has built anything but the shrine.</param>
    public TownPlan(WorldGround ground, WorldPlace place)
    {
        _g = ground; Place = place; var town = place.Kind == PlaceKind.Haven; if (town) Ring();
        TheShrine = (town ? Before(Shrine, 3.8, FromGate) : Best(Shrine, 3.8, [9, 12, 15, 18, 22], 0, 99)) ?? throw new InvalidOperationException($"{place.Id} has no room for its shrine."); if (!town) return;
        Best(Fountain, 2.8, [8, 11, 14], 0, 99);
        foreach (var what in new[] { Crafting.Forge, Crafting.BrewingTable, Crafting.Workbench, Crafting.CookingFire }) _ = Best(what, 2, [14, 17, 20, 24, 28, 33, 38], 3.4, 12) ?? throw new InvalidOperationException($"{place.Id} has no room for a {what}.");
        Street(); Lamps(); foreach (var what in new[] { Crafting.Forge, Crafting.Workbench, Crafting.BrewingTable }) Before(what, 2, 8);
    }

    /// <summary>Whether a body of this size would stand inside something here. Nobody walks into an arch, which is high above the road.</summary>
    public bool Blocks(double x, double z, double radius = .5) => _all.Exists(t =>
    {
        if (t.What == Arch) return false; double dx = x - t.X, dz = z - t.Z, front = Math.Abs(dx * t.FaceX + dz * t.FaceZ), side = Math.Abs(dx * t.FaceZ - dz * t.FaceX); var (wide, deep) = Half(t);
        return Off(Math.Max(0, side - wide), Math.Max(0, front - deep)) < radius;
    });
    /// <summary>Half as wide and half as deep as the thing is, seen from its front.</summary>
    internal static (double Wide, double Deep) Half(TownThing t) => t.What switch { Wall => (4.1, .6), Tower => (2.2, 2.2), Lamp => (.2, .2), "inn" => (6, 6.8), Shrine or Fountain => (2.4, 2.4), Crafting.CookingFire => (.6, .6), Crafting.Forge or Crafting.Workbench or Crafting.BrewingTable => (1, .6), _ => (5.2, 4.6) };

    // ---- the wall ---------------------------------------------------------------

    private void Ring()
    {
        // Every way that comes through the ring, by the degree of the circle where it does.
        var hits = new List<double>();
        foreach (var way in _g.Ways) for (var i = 0; i + 1 < way.Line.Count; i++)
            {
                double ax = way.Line[i].X - Place.X, az = way.Line[i].Z - Place.Z, bx = way.Line[i + 1].X - Place.X, bz = way.Line[i + 1].Z - Place.Z, a = Off(ax, az), b = Off(bx, bz); if (a < WallAt == b < WallAt) continue;
                var t = (WallAt - a) / (b - a); hits.Add(Turn(ax + (bx - ax) * t, az + (bz - az) * t));
            }
        hits.Sort(); var doors = new List<(double Mid, double Half)>();   // in degrees
        if (hits.Count > 0)
        {
            const double degree = WallAt * Math.PI / 180; const double together = 2 * (OpenFrom + 2) / degree;   // two gates that would touch are one
            // Begin after the widest gap, so that no gate lies on the seam.
            var first = Enumerable.Range(0, hits.Count).MaxBy(i => (hits[i] - hits[(i + hits.Count - 1) % hits.Count] + 360) % 360 is var gap && hits.Count == 1 ? 360 : gap); double from = hits[first], to = from;
            for (var n = 1; n <= hits.Count; n++)
            {
                var next = n == hits.Count ? double.MaxValue : hits[(first + n) % hits.Count]; if (next < to) next += 360; if (next - to < together) { to = next; continue; }
                doors.Add(((from + to) / 2, (to - from) / 2)); from = to = next;
            }
            for (var i = 0; i < doors.Count; i++)
            {
                var (mid, half) = doors[i]; var (dx, dz) = At(mid); _gates.Add((Place.X + dx * WallAt, Place.Z + dz * WallAt)); 
                // A way that comes in at a slant needs more room between the towers, and then no arch reaches from one to the other.
                var moved = 0.0; foreach (var side in new[] { -1, 1 })
                {
                    var off = half + TowerOff / degree; var most = off + 6 / degree; while (off < most && Reach(At(mid + side * off)) < TowerRoom) { off += .5 / degree; moved += .5; } if (off < most) Set(Tower, mid + side * off, 3);
                    double Reach((double X, double Z) p) => this.Reach(Place.X + p.X * WallAt, Place.Z + p.Z * WallAt);
                }
                if (half * degree < 1.2 && moved == 0) Set(Arch, mid, 4);
                var (nextMid, nextHalf) = doors[(i + 1) % doors.Count]; if (i == doors.Count - 1) nextMid += 360; Fill(mid + half + OpenFrom / degree, nextMid - nextHalf - OpenFrom / degree);
            }
            return;
        }
        Fill(0, 360);

        void Set(string what, double turn, double reach) { var (dx, dz) = At(turn); double x = Place.X + dx * WallAt, z = Place.Z + dz * WallAt; if (what == Wall && Slants(x, z, dx, dz)) return; if (what == Arch || Dry(x, z, 1.5)) _all.Add(new(what, x, z, dx, dz, reach)); }
        // A way that runs along the ring for a while before it goes through needs a wider gap there.
        bool Slants(double x, double z, double dx, double dz) { for (var along = -4; along <= 4; along += 2) if (Reach(x - dz * along, z + dx * along) < 1.7) return true; return false; }
        void Fill(double a, double b)
        {
            var arc = (b - a) * WallAt * Math.PI / 180; var pieces = (int)Math.Ceiling(arc / Piece - .05); for (var i = 0; i < pieces; i++) Set(Wall, a + (b - a) * (i + .5) / pieces, 4);   // a river keeps its way through, and nobody comes in by it unseen
        }
    }

    // ---- what stands inside --------------------------------------------------------

    /// <summary>The place on one of these circles that lies best: as far from the ways as wanted, and clear of everything that stands already.</summary>
    private TownThing? Best(string what, double reach, double[] circles, double least, double most)
    {
        foreach (var far in circles)
        {
            TownThing? best = null; var room = 0.0;
            for (var n = 0; n < 72; n++)
            {
                var (dx, dz) = At(n * 5); double x = Place.X + dx * far, z = Place.Z + dz * far, gap = Math.Min(Reach(x, z), 30); if (gap < reach + Math.Max(least, .8) || gap > most + reach || gap <= room || !Clear(x, z, reach)) continue;
                room = gap; best = new(what, x, z, -dx, -dz, reach);
            }
            if (best is not null) { _all.Add(best); return best; }
        }
        return null;
    }

    private double Reach(double x, double z) => _g.WayGap(x, z) ?? 99;
    private bool Dry(double x, double z, double gap) => !(_g.RiverGap(x, z) < gap);
    /// <summary>Room for something this wide: nothing else there, dry, and level.</summary>
    private bool Clear(double x, double z, double reach, double tilt = Level)
    {
        foreach (var t in _all) if (Off(t.X - x, t.Z - z) < t.Reach + reach) return false; if (!Dry(x, z, reach + 1.5)) return false;
        foreach (var f in _g.Fords) if (Off(f.X - x, f.Z - z) < f.RiverWidth + 14 + reach) return false;
        double low = double.MaxValue, high = double.MinValue; foreach (var (dx, dz) in ((double, double)[])[(0, 0), (reach, 0), (-reach, 0), (0, reach), (0, -reach)]) { var h = _g.Height(x + dx, z + dz); low = Math.Min(low, h); high = Math.Max(high, h); } return high - low < tilt * reach;
    }

    /// <summary>Houses with their fronts to the ways first, then behind them with their fronts to the square.</summary>
    private void Street()
    {
        var seed = _g.World.Facts.Seed; var here = (long)(Place.X * 7) * 100_000 + (long)(Place.Z * 7); double Draw(string what, int n) => SeedDraw.Share(seed, what, here + n); var wanted = 14 + (int)(Draw("town.houses", 0) * 9); var spots = new List<(double X, double Z, double FaceX, double FaceZ)>();
        foreach (var way in _g.Ways) for (var i = 0; i + 1 < way.Line.Count; i++)
            {
                double ax = way.Line[i].X, az = way.Line[i].Z, vx = way.Line[i + 1].X - ax, vz = way.Line[i + 1].Z - az, length = Off(vx, vz); if (length < .01 || Off(ax - Place.X, az - Place.Z) > WallAt + length) continue; vx /= length; vz /= length;
                for (var at = 0.0; at < length; at += 1.5) foreach (var side in new[] { -1, 1 }) spots.Add((ax + vx * at - vz * side * 10, az + vz * at + vx * side * 10, vz * side, -vx * side));
            }
        spots = [.. spots.OrderBy(s => Off(s.X - Place.X, s.Z - Place.Z))]; foreach (var far in new[] { 25.0, 36, 47 }) for (var n = 0; n < 72; n++) { var (dx, dz) = At(n * 5); spots.Add((Place.X + dx * far, Place.Z + dz * far, -dx, -dz)); }
        var built = 0;
        foreach (var s in spots)
        {
            if (built == wanted) break; var far = Off(s.X - Place.X, s.Z - Place.Z); var what = built == 0 ? "inn" : Homes[(int)(Draw("town.house", built) * Homes.Length)]; var reach = built == 0 ? 7.5 : 6.2;
            if (far < Square + reach || far > WallAt - 8.5 || Reach(s.X, s.Z) < (built == 0 ? 10.5 : 9) || !Clear(s.X, s.Z, reach)) continue; _all.Add(new(what, s.X, s.Z, s.FaceX, s.FaceZ, reach)); built++;
        }
    }

    /// <summary>A lamp by the ways about every fourteen meters.</summary>
    private void Lamps()
    {
        foreach (var way in _g.Ways) for (var i = 0; i + 1 < way.Line.Count; i++)
            {
                double ax = way.Line[i].X, az = way.Line[i].Z, vx = way.Line[i + 1].X - ax, vz = way.Line[i + 1].Z - az, length = Off(vx, vz); if (length < .01) continue; vx /= length; vz /= length; if (Off(ax - Place.X, az - Place.Z) > WallAt + length) continue;
                for (var at = 0.0; at < length; at += 1.5) foreach (var side in new[] { -1, 1 })
                    {
                        double x = ax + vx * at - vz * side * 3.4, z = az + vz * at + vx * side * 3.4; if (Off(x - Place.X, z - Place.Z) > WallAt - 3 || Reach(x, z) < 3 || !Clear(x, z, .5) || _all.Exists(t => t.What == Lamp && Off(t.X - x, t.Z - z) < 14)) continue; _all.Add(new(Lamp, x, z, 1, 0, .5));
                    }
            }
    }

    /// <summary>The place nearest to a gate, outside of it, that is level and open and this far from every gate. Whatever comes after the shrine goes to its gate.</summary>
    private TownThing? Before(string what, double reach, double fromGate)
    {
        bool Open(double x, double z)
        {
            int c = (int)Math.Floor((x - _g.Patch.X) / WorldScenery.Square), r = (int)Math.Floor((z - _g.Patch.Z) / WorldScenery.Square);
            for (var j = r - 1; j <= r + 1; j++) for (var i = c - 1; i <= c + 1; i++) { if (!_trees.TryGetValue((i, j), out var here)) _trees[(i, j)] = here = WorldScenery.In(_g, i, j); if (here.Exists(t => t.Solid > 0 && Off(t.X - x, t.Z - z) < reach + 1 + t.Solid)) return false; }
            return true;
        }
        TownThing? best = null; var near = double.MaxValue; var shrine = _all.Find(t => t.What == Shrine); double Gap((double X, double Z) g, double x, double z) => Off(g.X - x, g.Z - z);
        List<(double X, double Z)> gates = _gates.Count == 0 ? [(Place.X + WallAt, Place.Z)] : shrine is null ? _gates : [_gates.MinBy(g => Gap(g, shrine.X, shrine.Z))];
        // A town in the mountains may have no level ground so near. Then its shrine leans a little.
        foreach (var tilt in what == Shrine ? new[] { Level, .4, .55 } : [Level]) if (best is null) for (var far = WallAt + 3 + reach; far < WallAt + 44; far += 3) for (var n = 0; n < 180; n++)
            {
                var (dx, dz) = At(n * 2); double x = Place.X + dx * far, z = Place.Z + dz * far, off = gates.Min(g => Gap(g, x, z)); if (off >= near || off < fromGate || Reach(x, z) < reach + 3 || !Clear(x, z, reach, tilt) || !_g.Standable(x, z, reach) || !Open(x, z)) continue; near = off; best = new(what, x, z, dx, dz, reach);
            }
        if (best is not null) _all.Add(best); return best;
    }
    private readonly Dictionary<(int, int), List<WorldThing>> _trees = [];

    // ---- a circle without an angle's functions, which differ from machine to machine ------------------------

    private static readonly (double X, double Z)[] Degrees = Circle();
    private static (double X, double Z)[] Circle()
    {
        const double c = 0.9998476951563913, s = 0.01745240643728351; var all = new (double X, double Z)[360]; double x = 1, z = 0;
        for (var i = 0; i < 360; i++) { if (i % 90 == 0) (x, z) = i switch { 0 => (1, 0), 90 => (0, 1), 180 => (-1, 0), _ => (0d, -1d) }; all[i] = (x, z); (x, z) = (x * c - z * s, x * s + z * c); }
        return all;
    }

    /// <summary>The direction at so many degrees, from east by way of south.</summary>
    internal static (double X, double Z) At(double degrees)
    {
        while (degrees < 0) degrees += 360; while (degrees >= 360) degrees -= 360; var i = Math.Min(359, (int)degrees); var t = degrees - i; var (a, b) = Degrees[i]; var (c, d) = Degrees[(i + 1) % 360]; double x = a + (c - a) * t, z = b + (d - b) * t, l = Off(x, z); return (x / l, z / l);
    }

    private static double Turn(double x, double z)
    {
        var best = 0; var most = double.MinValue; for (var i = 0; i < 360; i++) { var dot = Degrees[i].X * x + Degrees[i].Z * z; if (dot > most) (most, best) = (dot, i); }
        var across = Degrees[best].X * z - Degrees[best].Z * x; return (best + across / most / (Math.PI / 180) + 360) % 360;
    }

    internal static double Off(double x, double z) => Math.Sqrt(x * x + z * z);
}
