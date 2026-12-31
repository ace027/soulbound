using Soulbound.Rules;

namespace Soulbound.World;

/// <summary>
/// The wild groups of a whole world: which of them are awake because somebody is near, and which have lost someone. Hundreds of them live in a world, so only the few around a player stand in it as creatures.
/// It has no creatures itself. Whoever runs the world wakes them when asked to, and says what became of them.
/// </summary>
public sealed class Herds
{
    /// <summary>A group stands in the world while somebody is this near, and is put away beyond the second.</summary>
    public const double Wakes = 160, Sleeps = 200;
    private const double Square = 160;

    private readonly Dictionary<(int, int), List<WorldGroup>> _squares = [];
    private readonly Dictionary<int, WorldGroup> _all;
    private readonly SortedDictionary<int, (int Left, double Full)> _losses = [];
    private readonly SortedSet<int> _awake = [];
    private readonly List<int> _due = [];
    private readonly double _unseen;
    private readonly Func<WorldGroup, double> _returns;

    public Herds(ContentSet content, WorldLife life)
    {
        _all = life.Groups.ToDictionary(g => g.Number); _unseen = content.Areas.Rules.Fill.ReturnsUnseen; _returns = g => WorldLife.ReturnsAfterMinutes(content, g.Creature) * 60;
        foreach (var g in life.Groups) { var k = Of(g.X, g.Z); if (!_squares.TryGetValue(k, out var here)) _squares[k] = here = []; here.Add(g); }
    }

    public IReadOnlyCollection<int> Awake => _awake;
    public WorldGroup this[int number] => _all[number];
    /// <summary>Whether this world has such a group. One that a test stages has a number of its own.</summary>
    public bool Has(int number) => _all.ContainsKey(number);
    /// <summary>Told when a beaten group is whole again, just before it is woken.</summary>
    public Action<WorldGroup>? Returned { get; set; }
    /// <summary>How many of a group are left.</summary>
    public int Left(int number) => _losses.TryGetValue(number, out var lost) ? lost.Left : _all[number].Count;
    /// <summary>When it is whole again, in seconds of the world. Null if it is.</summary>
    public double? FullAt(int number) => _losses.TryGetValue(number, out var lost) ? lost.Full : null;

    private static (int, int) Of(double x, double z) => ((int)Math.Floor(x / Square), (int)Math.Floor(z / Square));
    private static double Off(WorldGroup g, double x, double z) => Math.Sqrt((g.X - x) * (g.X - x) + (g.Z - z) * (g.Z - z));
    private static double Nearest(WorldGroup g, IReadOnlyList<(double X, double Z)> players) { var near = double.MaxValue; foreach (var p in players) near = Math.Min(near, Off(g, p.X, p.Z)); return near; }

    /// <summary>One of a group fell, or went away for good. The whole group is back a while after the last of these.</summary>
    /// <param name="seconds">How long it takes, where that isn't up to the kind.</param>
    public void Loses(int number, double now, double? seconds = null)
    {
        var full = now + (seconds ?? _returns(_all[number])); _losses[number] = (Math.Max(0, Left(number) - 1), Math.Max(full, FullAt(number) ?? 0));
    }

    /// <summary>Look around. A group that is <paramref name="busy"/> stays, however far off everybody is.</summary>
    public void Look(double now, IReadOnlyList<(double X, double Z)> players, Func<int, bool> busy, Action<WorldGroup, int> wake, Action<WorldGroup> sleep)
    {
        _due.Clear(); foreach (var n in _awake) { var near = Nearest(_all[n], players); if ((near > Sleeps || near > _unseen && FullAt(n) <= now) && !busy(n)) _due.Add(n); }
        foreach (var n in _due) { _awake.Remove(n); sleep(_all[n]); }
        foreach (var p in players)
        {
            var (x, z) = Of(p.X, p.Z);
            for (var i = x - 1; i <= x + 1; i++) for (var j = z - 1; j <= z + 1; j++) if (_squares.TryGetValue((i, j), out var here)) foreach (var g in here)
                    {
                        if (_awake.Contains(g.Number) || Off(g, p.X, p.Z) > Wakes) continue;
                        if (FullAt(g.Number) <= now && Nearest(g, players) > _unseen && _losses.Remove(g.Number)) Returned?.Invoke(g);
                        _awake.Add(g.Number); wake(g, Left(g.Number));
                    }
        }
    }

    /// <summary>What a save has to know. The creatures of the groups that are awake are saved by whoever runs them.</summary>
    public void Keep(Keeper k)
    {
        List<(int Number, int Left, double Full)> lost = [.. _losses.Select(l => (l.Key, l.Value.Left, l.Value.Full))]; k.All(lost, l => (k.It(l.Number), k.It(l.Left), k.It(l.Full))); List<int> awake = [.. _awake]; k.All(awake, k.It);
        if (!k.Loading) return;
        if (lost.Exists(l => !_all.TryGetValue(l.Number, out var g) || l.Left < 0 || l.Left > g.Count) || awake.Exists(n => !_all.ContainsKey(n))) throw new InvalidDataException("a saved group doesn't live in this world");
        _losses.Clear(); foreach (var l in lost) _losses[l.Number] = (l.Left, l.Full); _awake.Clear(); _awake.UnionWith(awake);
    }
}
