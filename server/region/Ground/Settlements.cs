using System.Globalization;
using Soulbound.WorldChanges;

namespace Soulbound.Regions.Ground;

/// <summary>
/// Every fight happens before a settlement that players break, rebuild and dig up: 20,000 pieces for a battle and 6,000 for a small group. The rest is the open field.
/// Squads find their way around what stands, and look for a new way when it changes. All sizes, rates and rules here are assumptions for the load test, not game rules.
/// </summary>
public sealed class Settlements : IGround
{
    /// <summary>Points that may be looked at in one update before the other squads must wait for the next. One search may go over it.</summary>
    public const int PointsPerUpdate = 12_000;
    /// <summary>A way is searched again when the goal has moved 3 m, and at the earliest half a second later if something blocks it.</summary>
    private const float GoalMoved = 3, AtCorner = 0.7f, StandsClose = 1.5f;
    private const int RetryAfter = 10, LookAgainAfter = 100, LookAgainIfStopped = 20;

    private sealed class Route
    {
        public readonly List<int> Corners = [];
        public int Next, MadeAt = -LookAgainAfter, CheckedVersion, MadeVersion, AskedAt;
        public bool Made, Reaches, Waiting;
        public Place? Place;
        public float FromX, FromZ, GoalX, GoalZ, MadeForX, MadeForZ;
    }

    private readonly OpenField _field;
    private readonly PathFinder _finder = new();
    private readonly Route[] _routes;
    private readonly Queue<int> _asked = new();
    private readonly List<PlaceChange> _changed = [];
    private int _update, _longestWait, _mostPoints, _mostWaiting;
    private long _searches, _unreached, _points, _piecesChanged, _groundChanged;

    public IReadOnlyList<Place> Places { get; }
    public IReadOnlyList<PlaceChange> Changed => _changed;

    private static readonly Lazy<Town> Small = new(() => new Town(TownSize.Normal)), Large = new(() => new Town(TownSize.Large));
    /// <summary>The settlement before a fight, as it was built. Servers and players both know it, so only what changed is saved and sent.</summary>
    public static Town TownOf(Fight f) => (f.Battle ? Large : Small).Value;

    /// <param name="saved">The places that had changed when an earlier server of this region stopped.</param>
    public Settlements(Scenario scenario, int seed, IReadOnlyList<SavedPlace>? saved = null)
    {
        var places = scenario.Fights.Select((f, i) => new Place(i, f.X, f.Z, TownOf(f), seed, saved?.FirstOrDefault(s => s.Place == i))).ToArray();
        _field = new OpenField(seed, (x, z) => places.Any(p => p.World.Town.Bounds is var b && x - p.X > b.MinX / 100f - 3 && x - p.X < b.MaxX / 100f + 3 && z - p.Z > b.MinZ / 100f - 3 && z - p.Z < b.MaxZ / 100f + 3));
        foreach (var o in _field.Obstacles) foreach (var p in places) p.AddTree(o.X - p.X, o.Z - p.Z, o.Radius);
        Places = places;
        _routes = Enumerable.Range(0, scenario.Squads).Select(_ => new Route()).ToArray();
    }

    public int PlaceAt(float x, float z)
    {
        for (var i = 0; i < Places.Count; i++) if (Places[i].Holds(x, z)) return i;
        return -1;
    }

    public void Update(int update) { _update = update; _changed.Clear(); }

    public int Change(int player, float x, float z)
    {
        var at = PlaceAt(x, z);
        if (at < 0) return 0;
        var change = Places[at].Change(x, z);
        _changed.Add(change); _piecesChanged += change.Pieces.Length; _groundChanged += change.Ground.Length;
        return change.Pieces.Length + change.Ground.Length;
    }

    public int ChangesOf(int place) => Places[place].Changes;
    public PlaceState StateOf(int place) => Places[place].State();

    /// <summary>Squads are ten people who walk in a column where it is narrow, so solid things only see that much of them.</summary>
    public void PushOut(ref float x, ref float z, float radius)
    {
        var at = PlaceAt(x, z);
        if (at >= 0) Places[at].PushOut(ref x, ref z, MathF.Min(radius, WalkMap.Narrow));
        _field.PushOut(ref x, ref z, MathF.Min(radius, WalkMap.Narrow));
    }

    // ---- ways ------------------------------------------------------------------------

    public (float X, float Z) Way(int squad, float x, float z, float goalX, float goalZ)
    {
        var at = PlaceAt(x, z); var r = _routes[squad];
        if (at < 0 || !Places[at].Holds(goalX, goalZ)) { r.Made = false; return Towards(x, z, goalX, goalZ); }   // the open field
        var place = Places[at]; var map = place.Map;
        float px = x - place.X, pz = z - place.Z, gx = goalX - place.X, gz = goalZ - place.Z;
        if (map.Clear(px, pz, gx, gz, smooth: true, skip: StandsClose)) { r.Made = false; return Towards(px, pz, gx, gz); }

        var known = r.Made && r.Place == place;
        if (known && r.CheckedVersion != map.Version)
        {
            if (StillOpen(map, r)) r.CheckedVersion = map.Version; else r.Made = known = false;
        }
        var age = _update - r.MadeAt;
        var moved = !known || (gx - r.MadeForX) * (gx - r.MadeForX) + (gz - r.MadeForZ) * (gz - r.MadeForZ) > GoalMoved * GoalMoved;
        // Walls that fell may have opened a better way, or the only one.
        var better = known && r.MadeVersion != map.Version && age >= (r.Reaches ? LookAgainAfter : LookAgainIfStopped);
        if ((moved && age >= RetryAfter) || better) Ask(squad, r, place, px, pz, gx, gz);
        if (!known) return (0, 0);

        while (r.Next < r.Corners.Count)
        {
            var (cx, cz) = WalkMap.At(r.Corners[r.Next]); float dx = cx - px, dz = cz - pz;
            if (dx * dx + dz * dz <= AtCorner * AtCorner) { r.Next++; continue; }
            // The crowd may have pushed it to the wrong side of something.
            if (age >= LookAgainIfStopped && !map.Clear(px, pz, cx, cz, smooth: false, skip: StandsClose)) Ask(squad, r, place, px, pz, gx, gz);
            return Towards(px, pz, cx, cz);
        }
        return r.Reaches ? Towards(px, pz, gx, gz) : (0, 0);
    }

    private static (float X, float Z) Towards(float x, float z, float toX, float toZ)
    {
        float dx = toX - x, dz = toZ - z; var d = MathF.Sqrt(dx * dx + dz * dz);
        return d < 0.1f ? (0, 0) : (dx / d, dz / d);
    }

    /// <summary>Whether nothing was built across the rest of the way. The part the squad is on counts from its last corner.</summary>
    private static bool StillOpen(WalkMap map, Route r)
    {
        for (var i = Math.Max(1, r.Next); i < r.Corners.Count; i++)
        {
            var (ax, az) = WalkMap.At(r.Corners[i - 1]); var (bx, bz) = WalkMap.At(r.Corners[i]);
            if (!map.Clear(ax, az, bx, bz, smooth: false)) return false;
        }
        return true;
    }

    private void Ask(int squad, Route r, Place place, float x, float z, float goalX, float goalZ)
    {
        (r.Place, r.FromX, r.FromZ, r.GoalX, r.GoalZ) = (place, x, z, goalX, goalZ);   // a squad that already waits asks for its newest goal
        if (r.Waiting) return;
        r.Waiting = true; r.AskedAt = _update; _asked.Enqueue(squad); _mostWaiting = Math.Max(_mostWaiting, _asked.Count);
    }

    /// <summary>First come, first served, so no squad waits forever.</summary>
    public void FindWays()
    {
        var points = 0;
        while (points < PointsPerUpdate && _asked.TryDequeue(out var squad))
        {
            var r = _routes[squad]; var map = r.Place!.Map; r.Waiting = false; _longestWait = Math.Max(_longestWait, _update - r.AskedAt);
            (r.MadeForX, r.MadeForZ, r.MadeAt, r.Next, r.Made) = (r.GoalX, r.GoalZ, _update, 0, true); r.MadeVersion = r.CheckedVersion = map.Version;
            int from = map.NearestOpen(r.FromX, r.FromZ), to = map.NearestOpen(r.GoalX, r.GoalZ);
            if (from < 0 || to < 0) { r.Corners.Clear(); r.Reaches = false; continue; }
            r.Reaches = _finder.Find(map, from, to, r.Corners);
            // It may stand a step from where the search began, on the wrong side of a corner.
            r.Corners.Insert(0, from);
            points += _finder.Points; _searches++; if (!r.Reaches) _unreached++;
        }
        _points += points; _mostPoints = Math.Max(_mostPoints, points);
    }

    // ---- checking ---------------------------------------------------------------------

    public object Report() => new
    {
        places = Places.Count, pieces = Places.Sum(p => p.World.Town.Pieces.Count), updates = _update + 1, piecesChanged = _piecesChanged, groundChanged = _groundChanged,
        searches = _searches, searchesThatStoppedShort = _unreached, pointsPerSearch = _searches == 0 ? 0 : _points / (double)_searches, mostPointsInAnUpdate = _mostPoints,
        mostSquadsWaiting = _mostWaiting, longestWaitUpdates = _longestWait,
    };

    public ulong Fingerprint()
    {
        var sum = 14695981039346656037UL;
        foreach (var p in Places) sum = (sum ^ ulong.Parse(p.World.Fingerprint(), NumberStyles.HexNumber)) * 1099511628211;
        return sum;
    }
}
