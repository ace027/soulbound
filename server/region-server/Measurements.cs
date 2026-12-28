using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Soulbound.Regions;
using Soulbound.Regions.Saving;
using Soulbound.Server;

namespace Soulbound.RegionServer;

public sealed record Spread(double Median, double P99, double Worst);
public sealed record SlowUpdate(int Update, double Milliseconds, Dictionary<string, double> Steps, double MemoryCleanupMs);

/// <summary>
/// Collects the numbers of the measured part of a run. Everything is set aside and written to beforehand, so measuring leaves no memory to clean up,
/// and a long run doesn't seem to need more and more memory only because its notes fill up.
/// </summary>
public sealed class Measurements
{
    private const int UpdatesPerMinute = 60 * Scenario.UpdatesPerSecond, UpdatesPerLook = 10 * Scenario.UpdatesPerSecond;
    private readonly int updates;
    private readonly double[] _ms, _late, _pause, _workingSets, _live;
    private readonly double[,] _steps;
    private readonly List<float> _answers, _gainAnswers, _crossings, _changeAnswers;
    private readonly List<double> _placeKilobytes, _placeMs;
    private readonly long[] _bytes;
    private readonly int[,] _gains;
    private readonly int[] _collections = new int[3];
    private Totals? _totals;
    private Func<double>? _others;
    private TimeSpan _processor, _gcPause;
    private long _started, _allocated, _packets, _workingSet;
    private int _n;
    private bool _on;
    private readonly StreamWriter? _memoryLog;

    /// <param name="memoryLog">A file that gets a line every ten seconds with what .NET's memory is made of, so that a run that is cut off still leaves its notes.</param>
    /// <param name="changesShown">World changes shown to players a second, at most. More only means that the notes have to grow.</param>
    public Measurements(int updates, int players, int changesShown = 0, string? memoryLog = null)
    {
        this.updates = updates; _memoryLog = memoryLog is null ? null : new StreamWriter(memoryLog) { AutoFlush = true };
        _ms = Set(updates); _late = Set(updates); _pause = Set(updates); _workingSets = Set(updates / UpdatesPerLook); _live = Set(updates / UpdatesPerLook);
        _steps = new double[StepTimes.Count, updates]; Array.Clear(_steps);
        _answers = Room<float>((int)(updates / 20.0 * players * 6)); _gainAnswers = Room<float>(updates * 4); _crossings = Room<float>(updates * 2); _changeAnswers = Room<float>(Math.Max(updates * players / 2, updates / Scenario.UpdatesPerSecond * changesShown));
        _placeKilobytes = Room<double>(updates); _placeMs = Room<double>(updates);
        _bytes = new long[players]; _gains = new int[Enum.GetValues<GainKind>().Length, (updates + UpdatesPerMinute - 1) / UpdatesPerMinute];

        // The system only hands out memory once something is written to it.
        static double[] Set(int count) { var a = new double[count]; Array.Clear(a); return a; }
        static List<T> Room<T>(int count) where T : struct { var l = new List<T>(count); CollectionsMarshal.SetCount(l, count); CollectionsMarshal.AsSpan(l).Clear(); CollectionsMarshal.SetCount(l, 0); return l; }
    }

    /// <summary>How much memory the notes take. The game's server would not have them.</summary>
    private long NotesBytes => 8L * (_ms.Length + _late.Length + _pause.Length + _steps.Length) + 4L * (_answers.Capacity + _gainAnswers.Capacity + _crossings.Capacity + _changeAnswers.Capacity) + 8L * (_placeKilobytes.Capacity + _placeMs.Capacity);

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

    /// <summary>Between two updates: every ten seconds, notes how much memory the server has, without the notes of the test.</summary>
    /// <param name="keeperNotes">See <see cref="IKeeper.NotesBytes"/>.</param>
    public void Look(long keeperNotes)
    {
        if (!_on || _n == 0 || _n % UpdatesPerLook != 0) return;
        var notes = NotesBytes + keeperNotes; var at = _n / UpdatesPerLook - 1;
        _workingSets[at] = (Environment.WorkingSet - notes) / 1048576.0; _live[at] = (GC.GetTotalMemory(false) - notes) / 1048576.0;
        if (_memoryLog is null) return;
        // The newest clean-up of any kind says what .NET holds now. The newest full one says how much of it was still in use.
        var (now, full) = (GC.GetGCMemoryInfo(GCKind.Any), GC.GetGCMemoryInfo(GCKind.Background)); if (GC.GetGCMemoryInfo(GCKind.FullBlocking) is var blocking && blocking.Index > full.Index) full = blocking;
        double Mb(long bytes) => bytes / 1048576.0;
        _memoryLog.WriteLine(JsonSerializer.Serialize(new
        {
            second = _n / Scenario.UpdatesPerSecond, notes = Mb(notes), workingSet = _workingSets[at], committed = Mb(now.TotalCommittedBytes - notes), heap = Mb(now.HeapSizeBytes - notes), gaps = Mb(now.FragmentedBytes),
            fullCleanUps = GC.CollectionCount(2), inUseAfterFull = Mb(full.HeapSizeBytes - full.FragmentedBytes - notes), gapsAfterFull = Mb(full.FragmentedBytes),
            generations = now.GenerationInfo.ToArray().Select(g => Mb(g.SizeAfterBytes)),   // 0, 1, 2, large and pinned objects; the notes are large objects
        }));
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
            notesMb = NotesBytes / 1048576.0,
            // The average of each whole measured minute, without the notes of the test: all of the server's memory, and the part .NET keeps the game's data in.
            memoryPerMinute = new { workingSetMb = PerMinute(_workingSets), dataMb = PerMinute(_live) },
            memory = new { allocatedMbPerSecond = _allocated / 1048576.0 / Seconds, collections = _collections, pauseMs = _gcPause.TotalMilliseconds },
            perSecond = new { actions = t.Actions / Seconds, playerHits = t.PlayerHits / Seconds, squadHits = t.SquadHits / Seconds, creatureHits = t.CreatureHits / Seconds, statChanges = t.StatChanges / Seconds, worldChangeActions = t.WorldChangeActions / Seconds, falls = t.Falls / Seconds, permanentGains = (t.Levels + t.Skills + t.Evolutions + t.Deaths) / Seconds },
            // How many permanent gains of each kind in each measured minute (the last one can be shorter).
            gainsPerMinute = Enum.GetValues<GainKind>().ToDictionary(k => k.ToString(), k => Enumerable.Range(0, _gains.GetLength(1)).Select(minute => _gains[(int)k - 1, minute])),
            othersShare = OthersShare,
        };
    }

    private static double[] PerMinute(double[] looks) => looks.Chunk(UpdatesPerMinute / UpdatesPerLook).Where(c => c.Length == UpdatesPerMinute / UpdatesPerLook).Select(c => c.Average()).ToArray();

    private static Spread Of(IEnumerable<double> values)
    {
        var v = values.Order().ToArray();
        return v.Length == 0 ? new(0, 0, 0) : new(v[v.Length / 2], v[Math.Min(v.Length - 1, (int)(v.Length * 0.99))], v[^1]);
    }
}
