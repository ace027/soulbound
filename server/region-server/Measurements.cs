using System.Diagnostics;
using Soulbound.Regions;
using Soulbound.Regions.Saving;
using Soulbound.Server;

namespace Soulbound.RegionServer;

public sealed record Spread(double Median, double P99, double Worst);
public sealed record SlowUpdate(int Update, double Milliseconds, Dictionary<string, double> Steps, double MemoryCleanupMs);

/// <summary>Collects the numbers of the measured part of a run. Everything is set aside beforehand, so measuring leaves no memory to clean up.</summary>
public sealed class Measurements(int updates, int players)
{
    private const int UpdatesPerMinute = 60 * Scenario.UpdatesPerSecond;
    private readonly double[] _ms = new double[updates], _late = new double[updates], _pause = new double[updates];
    private readonly double[,] _steps = new double[StepTimes.Count, updates];
    private readonly List<float> _answers = new((int)(updates / 20.0 * players * 6));
    private readonly List<float> _gainAnswers = new(updates * 4), _crossings = new(updates * 2), _changeAnswers = new(updates * players / 2);
    private readonly List<double> _placeKilobytes = [], _placeMs = [];
    private readonly long[] _bytes = new long[players];
    private readonly int[,] _gains = new int[Enum.GetValues<GainKind>().Length, (updates + UpdatesPerMinute - 1) / UpdatesPerMinute];
    private readonly int[] _collections = new int[3];
    private Totals? _totals;
    private Func<double>? _others;
    private TimeSpan _processor, _gcPause;
    private long _started, _allocated, _packets, _workingSet;
    private int _n;
    private bool _on;

    public double Seconds { get; private set; }
    public double Cores { get; private set; }
    public double OthersShare { get; private set; }

    public void Begin(Totals totals)
    {
        _totals = totals; _others = Machine.StolenShare(); _processor = Environment.CpuUsage.TotalTime; _gcPause = GC.GetTotalPauseDuration();
        _allocated = GC.GetTotalAllocatedBytes(); for (var g = 0; g < 3; g++) _collections[g] = GC.CollectionCount(g);
        _started = Stopwatch.GetTimestamp(); _on = true;
    }

    public void Update(long lateBy, long took, StepTimes steps)
    {
        _ms[_n] = took * 1000.0 / Stopwatch.Frequency; _late[_n] = lateBy * 1000.0 / Stopwatch.Frequency;
        for (var s = 0; s < StepTimes.Count; s++) _steps[s, _n] = steps.Milliseconds((Step)s);
        _pause[_n] = GC.GetTotalPauseDuration().TotalMilliseconds;   // the total so far; the report takes differences
        _n++;
    }

    /// <summary>Counts what an update's players gained for good. Call it before <see cref="Update"/>.</summary>
    public void Gained(IReadOnlyList<Gain> gains) { if (_on) foreach (var g in gains) _gains[(int)g.Kind - 1, _n / UpdatesPerMinute]++; }
    public void Sent(int player, int bytes) { if (!_on) return; _bytes[player] += bytes; _packets++; }
    /// <summary>A message went out for the first time. Changes to the world are kept apart, because everyone in the place gets each one and they would drown the players' own results.</summary>
    public void Answered(long took, MessageKind kind)
    {
        if (!_on) return;
        var ms = (float)(took * 1000.0 / Stopwatch.Frequency);
        if (kind == MessageKind.WorldChange) { _changeAnswers.Add(ms); return; }
        _answers.Add(ms); if (kind == MessageKind.Gain) _gainAnswers.Add(ms);
    }
    /// <summary>Someone came into a place and is sent how it is now.</summary>
    /// <param name="made">How long it took to make, or 0 if another player had just been sent the same.</param>
    public void PlaceSent(int bytes, long made) { if (!_on) return; _placeKilobytes.Add(bytes / 1000.0); if (made > 0) _placeMs.Add(made * 1000.0 / Stopwatch.Frequency); }
    /// <summary>A player who came over a border was sent their first update here.</summary>
    /// <param name="took">Since they left the old region, at the end of the update in which they reached the border.</param>
    public void Paused(long ticks) => PausedSeconds += ticks / (double)Stopwatch.Frequency;
    /// <summary>How many players went on with a higher action number than their next one, because a crash had undone the ones between. In the whole run.</summary>
    public int Skipped { get; set; }
    /// <summary>How long the world stood still because saving was behind, in the whole run.</summary>
    public double PausedSeconds { get; private set; }
    public void Crossed(long took) { if (_on) _crossings.Add((float)(took * 1000.0 / Stopwatch.Frequency)); }

    public void End(Totals totals)
    {
        _on = false; Seconds = Stopwatch.GetElapsedTime(_started).TotalSeconds; _totals = totals - _totals!; OthersShare = _others!();
        Cores = (Environment.CpuUsage.TotalTime - _processor).TotalSeconds / Seconds; _gcPause = GC.GetTotalPauseDuration() - _gcPause;
        _allocated = GC.GetTotalAllocatedBytes() - _allocated; for (var g = 0; g < 3; g++) _collections[g] = GC.CollectionCount(g) - _collections[g];
        _workingSet = Environment.WorkingSet;
    }

    public object Report()
    {
        var before = Enumerable.Range(0, updates).Select(u => u == 0 ? 0 : _pause[u] - _pause[u - 1]).ToArray();
        var slowest = Enumerable.Range(0, updates).OrderByDescending(u => _ms[u]).Take(5).Select(u => new SlowUpdate(u, _ms[u], Enum.GetValues<Step>().ToDictionary(s => s.ToString(), s => _steps[(int)s, u]), before[u]));
        var t = _totals!;
        return new
        {
            seconds = Seconds, updates, pausedSeconds = PausedSeconds, skipped = Skipped,
            updateMs = Of(_ms), lateMs = Of(_late), answerMs = Of(_answers.Select(a => (double)a)), answers = _answers.Count, answersOver100Ms = _answers.Count(a => a > 100),
            gainAnswerMs = Of(_gainAnswers.Select(a => (double)a)), gainAnswers = _gainAnswers.Count, worldChangeMs = Of(_changeAnswers.Select(a => (double)a)), worldChangesShown = _changeAnswers.Count,
            placesSent = _placeKilobytes.Count, placeKilobytes = Of(_placeKilobytes), placeMakingMs = Of(_placeMs), crossingMs = Of(_crossings.Select(a => (double)a)), crossings = _crossings.Count, crossingsOver250Ms = _crossings.Count(c => c > 250),
            updatesOver25Ms = _ms.Count(m => m > 25), updatesOver50Ms = _ms.Count(m => m > 50), updatesOver100Ms = _ms.Count(m => m > 100),
            stepMs = Enum.GetValues<Step>().ToDictionary(s => s.ToString(), s => Of(Enumerable.Range(0, updates).Select(u => _steps[(int)s, u]))),
            slowest,
            kilobytesPerPlayerPerSecond = new { mean = _bytes.Average() / 1000.0 / Seconds, most = _bytes.Max() / 1000.0 / Seconds }, kilobytesPerSecond = _bytes.Sum() / 1000.0 / Seconds, packetsPerSecond = _packets / Seconds,
            coresUsed = Cores, workingSetMb = _workingSet / 1048576.0,
            memory = new { allocatedMbPerSecond = _allocated / 1048576.0 / Seconds, collections = _collections, pauseMs = _gcPause.TotalMilliseconds },
            perSecond = new { actions = t.Actions / Seconds, playerHits = t.PlayerHits / Seconds, squadHits = t.SquadHits / Seconds, creatureHits = t.CreatureHits / Seconds, statChanges = t.StatChanges / Seconds, worldChangeActions = t.WorldChangeActions / Seconds, falls = t.Falls / Seconds, permanentGains = (t.Levels + t.Skills + t.Evolutions + t.Deaths) / Seconds },
            // How many permanent gains of each kind in each measured minute (the last one can be shorter).
            gainsPerMinute = Enum.GetValues<GainKind>().ToDictionary(k => k.ToString(), k => Enumerable.Range(0, _gains.GetLength(1)).Select(minute => _gains[(int)k - 1, minute])),
            othersShare = OthersShare,
        };
    }

    private static Spread Of(IEnumerable<double> values)
    {
        var v = values.Order().ToArray();
        return v.Length == 0 ? new(0, 0, 0) : new(v[v.Length / 2], v[Math.Min(v.Length - 1, (int)(v.Length * 0.99))], v[^1]);
    }
}
