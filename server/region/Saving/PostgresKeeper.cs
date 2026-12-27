using System.Collections.Concurrent;
using System.Data.Common;
using System.Diagnostics;

namespace Soulbound.Regions.Saving;

/// <summary>
/// Saves players in PostgreSQL. A player's whole record is saved with each of their permanent gains, and everyone's at least every five seconds.
/// The update thread only turns players into bytes. A second thread writes: everything that piled up during one commit goes into the next. A third one listens for players who come over a border.
/// While the database can't be reached gains stay hidden and nobody finishes a crossing. The region goes on for a few seconds and then stands still: see <see cref="Behind"/>.
/// </summary>
public sealed class PostgresKeeper : IKeeper
{
    /// <summary>Everyone is saved once in this many updates, a few in each. The plan allows health, motes and Will to go back up to 10 seconds; half of that leaves room for a slow disk.</summary>
    public const int SaveEvery = 5 * Scenario.UpdatesPerSecond;
    private static readonly TimeSpan TryAgainAfter = TimeSpan.FromMilliseconds(100);

    private readonly record struct Work(long SavedThrough, SavedPlayer[] Players, long At);

    private readonly string _where;
    private readonly int _region;
    private readonly long _epoch;
    private readonly BlockingCollection<Work> _work = [];
    private readonly ConcurrentQueue<SavedPlayer> _arriving = new();
    private readonly Dictionary<int, long> _leftAt = [];        // the newest crossing of each player, by when they left
    private readonly HashSet<int> _toSave = [];
    private readonly List<int> _arrived = [];
    private readonly PlayerRecord _records = new();
    private readonly Lock _counting = new();
    private readonly List<double> _commitMs = [], _waitMs = [];
    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _more = new(0);
    private readonly Thread _writer, _listener;
    private Database? _first;
    private Exception? _failed;
    private long _oldestWaiting, _savedThrough, _recordCount, _bytes, _reconnects, _logBytes;
    private readonly long _started = Stopwatch.GetTimestamp();

    public long SavedThrough => Volatile.Read(ref _savedThrough);
    public TimeSpan Behind { get { ThrowIfFailed(); return Volatile.Read(ref _oldestWaiting) is var at and not 0 ? Stopwatch.GetElapsedTime(at) : TimeSpan.Zero; } }
    private void ThrowIfFailed() { if (Volatile.Read(ref _failed) is { } failed) throw new InvalidOperationException("saving has stopped", failed); }

    public PostgresKeeper(string where, int region)
    {
        _where = where; _region = region; _first = new Database(where); _epoch = _first.TakeOver(region); _logBytes = _first.LogBytes();
        _writer = new Thread(Write) { IsBackground = true, Name = "saving" }; _listener = new Thread(Listen) { IsBackground = true, Name = "arrivals" };
    }

    // ---- on the update thread ----------------------------------------------------

    public IReadOnlyList<SavedPlayer> Recovered { get; private set; } = [];

    public IReadOnlyList<Arrival>? Recover()
    {
        if (_epoch == 1) return null;
        var players = _first!.Load(_region); Recovered = players;
        foreach (var p in players) { _leftAt[p.Player] = p.At; _arrived.Add(p.Player); }
        Start();
        return players.Select(p => new Arrival(p.Player, p.Record)).ToList();
    }

    public void Begin(Region region)
    {
        _first!.AddNew(_region, region.Players.Where(p => p.Present).Select(p => new SavedPlayer(p.Id, _region, Stopwatch.GetTimestamp(), region.Updates, _records.Write(p, region.Updates))).ToList());
        Start();
    }

    private void Start() { _first!.Dispose(); _first = null; _writer.Start(); _listener.Start(); }

    public IReadOnlyList<Arrival> Arrivals()
    {
        List<Arrival>? all = null;
        while (_arriving.TryDequeue(out var p))
        {
            if (_leftAt.TryGetValue(p.Player, out var known) && known >= p.At) continue;   // the listener found them twice
            _leftAt[p.Player] = p.At; _arrived.Add(p.Player); (all ??= []).Add(new Arrival(p.Player, p.Record));
        }
        return all ?? (IReadOnlyList<Arrival>)[];
    }

    public long LeftAt(int player) => _leftAt[player];

    public void Keep(Region region, IReadOnlyList<Gain> gains)
    {
        ThrowIfFailed();
        _toSave.Clear();
        foreach (var g in gains) _toSave.Add(g.Player);
        foreach (var p in _arrived) _toSave.Add(p);   // at once, so that they no longer count as on their way
        for (var p = region.Updates % SaveEvery; p < region.Players.Count; p += SaveEvery) _toSave.Add(p);
        _arrived.Clear();
        Hand(region, gains.Count > 0 ? gains[^1].Number : 0);
    }

    private void Hand(Region region, long savedThrough)
    {
        var now = Stopwatch.GetTimestamp(); var players = new List<SavedPlayer>(_toSave.Count + region.Departures.Count);
        foreach (var id in _toSave) if (region.Players[id] is { Present: true } p) players.Add(new SavedPlayer(id, _region, now, region.Updates, _records.Write(p, region.Updates)));
        foreach (var d in region.Departures) players.Add(new SavedPlayer(d.Player, d.To, now, region.Updates, d.Record));   // what they gained in this update is in the record
        if (players.Count > 0) _work.Add(new Work(savedThrough, [.. players], now));
    }

    public void WaitForMore(TimeSpan most)
    {
        if (most < TimeSpan.FromMilliseconds(1)) { Thread.Sleep(most); return; }
        if (_more.Wait(most)) while (_more.Wait(0)) { }
    }

    public void Finish(Region region)
    {
        // The last update's departures were handed over by Keep, so only those who are here are left.
        var now = Stopwatch.GetTimestamp();
        _work.Add(new Work(0, region.Players.Where(p => p.Present).Select(p => new SavedPlayer(p.Id, _region, now, region.Updates, _records.Write(p, region.Updates))).ToArray(), now));
        _work.CompleteAdding(); _writer.Join();
        ThrowIfFailed();
    }

    // ---- on their own threads ------------------------------------------------------

    private void Write()
    {
        Database? db = null; long batch = 0; var latest = new Dictionary<int, SavedPlayer>();
        try
        {
            while (_work.TryTake(out var work, Timeout.Infinite, _stop.Token))
            {
                latest.Clear(); long through = 0, oldest = work.At;
                do { through = Math.Max(through, work.SavedThrough); foreach (var p in work.Players) latest[p.Player] = p; } while (_work.TryTake(out work));
                Volatile.Write(ref _oldestWaiting, oldest);
                batch++; var players = latest.Values.ToArray(); var began = Stopwatch.GetTimestamp();
                for (var tries = 0; ; tries++)
                {
                    try
                    {
                        db ??= new Database(_where);
                        if (tries > 0 && db.LastBatch(_region, _epoch) >= batch) break;   // the connection was lost, but the commit counted
                        db.Save(_region, _epoch, batch, players);
                        break;
                    }
                    catch (Exception e) when (IsConnection(e)) { db?.Dispose(); db = null; Interlocked.Increment(ref _reconnects); if (_stop.Token.WaitHandle.WaitOne(TryAgainAfter)) return; }
                }
                Volatile.Write(ref _oldestWaiting, 0);
                if (through > 0) Volatile.Write(ref _savedThrough, through);
                _more.Release();
                lock (_counting) { _commitMs.Add(Stopwatch.GetElapsedTime(began).TotalMilliseconds); _waitMs.Add(Stopwatch.GetElapsedTime(oldest).TotalMilliseconds); _recordCount += players.Length; _bytes += players.Sum(p => (long)p.Record.Length); }
            }
            if (db is not null) _logBytes = db.LogBytes() - _logBytes;
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { Volatile.Write(ref _failed, e); }
        finally { db?.Dispose(); }
    }

    private void Listen()
    {
        Database? db = null;
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                if (db is null) { db = new Database(_where); db.Listen(_region); }
                foreach (var p in db.Load(_region, onlyMoving: true)) _arriving.Enqueue(p);
                db.Wait(TimeSpan.FromSeconds(1));
            }
            catch (Exception e) when (IsConnection(e)) { db?.Dispose(); db = null; _stop.Token.WaitHandle.WaitOne(TryAgainAfter); }
            catch (Exception e) { Volatile.Write(ref _failed, e); break; }
        }
        db?.Dispose();
    }

    /// <summary>The database went away or is still starting. Anything else is a mistake in this program and must be seen.</summary>
    private static bool IsConnection(Exception e) => e is TimeoutException or IOException or System.Net.Sockets.SocketException || (e is Npgsql.PostgresException p ? p.SqlState.StartsWith("57P") || p.SqlState.StartsWith("08") : e is DbException);

    public object Report()
    {
        lock (_counting)
        {
            var seconds = Stopwatch.GetElapsedTime(_started).TotalSeconds;
            return new { commits = _commitMs.Count, commitMs = At(_commitMs), waitMs = At(_waitMs), recordsPerSecond = _recordCount / seconds, recordKilobytes = _bytes / 1000.0 / Math.Max(1, _recordCount), savedKilobytesPerSecond = _bytes / 1000.0 / seconds, databaseLogKilobytesPerSecond = _logBytes / 1000.0 / seconds, reconnects = _reconnects };
        }
        static object At(List<double> ms) { var v = ms.Order().ToArray(); return v.Length == 0 ? new { median = 0.0, p99 = 0.0, worst = 0.0 } : new { median = v[v.Length / 2], p99 = v[(int)(v.Length * 0.99)], worst = v[^1] }; }
    }

    public void Dispose() { _stop.Cancel(); if (_writer.IsAlive) _writer.Join(); if (_listener.IsAlive) _listener.Join(); _first?.Dispose(); }
}
