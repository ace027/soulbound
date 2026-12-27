using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Soulbound.Regions;

/// <summary>What a player asks for in one update: a new direction to walk in, or an action. The only thing besides the seed that decides what happens in a region.</summary>
public readonly record struct Input(int Player, ActionKind Action, int ActionId, bool ChangesWorld, float X, float Z)
{
    public static Input Walk(int player, float x, float z) => new(player, ActionKind.None, 0, false, x, z);
}

/// <summary>None is a change of direction. Strike hits one target and Burst up to five, both near the point the player aims at.</summary>
public enum ActionKind : byte { None, Strike, Burst }

/// <summary>
/// Input: see <see cref="ActionLog.Add(int, in Input)"/>. Hit: Who hit Other for A damage; Other gained B Will (a squad lost B morale) and Who gained C Will.
/// BackUp: Who fell and is back with A health and no Will. Xp: Who earned A XP. Evolved: Who reached stage A and has B health.
/// Arrived and Left: Who came in or went to region A. Other is the length of their record, which stands before it in Record entries of up to 24 bytes, held in A, B and C.
/// </summary>
public enum EntryKind : byte { Input, Hit, BackUp, Xp, Evolved, Record, Arrived, Left }

/// <summary>One line of the log. What Who, Other, A, B and C mean depends on the <see cref="EntryKind"/>.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct LogEntry
{
    public int Update; public EntryKind Kind; public ActionKind Action; public bool ChangesWorld; private byte _unused;
    public int Who, Other; public double A, B, C;
}

/// <summary>Every input and every stat change of a run, in order. Inputs are enough to play the run again; the stat changes let every total be added up a second way.</summary>
public sealed class ActionLog : IDisposable
{
    private const int ChunkSize = 4096;
    private readonly string? _path;
    private readonly List<LogEntry[]> _kept = [];
    private readonly BlockingCollection<(LogEntry[] Chunk, int Count)>? _toWrite;
    private readonly ConcurrentBag<LogEntry[]> _free = [];
    private readonly Thread? _writer;
    private Exception? _failed;
    private LogEntry[] _chunk = new LogEntry[ChunkSize];
    private int _count;

    /// <param name="path">A file, written by its own thread so the disk can't hold up an update. Null keeps the log in memory.</param>
    public ActionLog(string? path = null)
    {
        if ((_path = path) is null) return;
        _toWrite = [];
        var file = File.Create(path!);
        _writer = new Thread(() =>
        {
            using (file)
                foreach (var (chunk, count) in _toWrite.GetConsumingEnumerable())
                {
                    try { if (_failed is null) file.Write(MemoryMarshal.AsBytes(chunk.AsSpan(0, count))); } catch (IOException e) { _failed = e; }
                    _free.Add(chunk);
                }
        }) { IsBackground = true, Name = "action log" };
        _writer.Start();
    }

    public void Add(int update, in Input i) => Add(new LogEntry { Update = update, Kind = EntryKind.Input, Action = i.Action, ChangesWorld = i.ChangesWorld, Who = i.Player, Other = i.ActionId, A = i.X, B = i.Z });

    /// <summary>A player who arrived or left, with everything about them.</summary>
    public void Add(int update, EntryKind kind, int player, ReadOnlySpan<byte> record, int to = 0)
    {
        Span<double> piece = stackalloc double[3];
        for (var at = 0; at < record.Length; at += 24)
        {
            piece.Clear(); record[at..Math.Min(at + 24, record.Length)].CopyTo(MemoryMarshal.AsBytes(piece));
            Add(new LogEntry { Update = update, Kind = EntryKind.Record, Who = player, Other = at, A = piece[0], B = piece[1], C = piece[2] });
        }
        Add(new LogEntry { Update = update, Kind = kind, Who = player, Other = record.Length, A = to });
    }

    public void Add(in LogEntry entry)
    {
        _chunk[_count++] = entry;
        if (_count < ChunkSize) return;
        if (_toWrite is null) { _kept.Add(_chunk); _chunk = new LogEntry[ChunkSize]; }
        else { _toWrite.Add((_chunk, _count)); _chunk = _free.TryTake(out var used) ? used : new LogEntry[ChunkSize]; }
        _count = 0;
    }

    /// <summary>Finishes writing. Call it before <see cref="Read"/> when the log is a file.</summary>
    public void Dispose()
    {
        if (_toWrite is null || _toWrite.IsAddingCompleted) return;
        _toWrite.Add((_chunk, _count)); _toWrite.CompleteAdding(); _writer!.Join();
        if (_failed is not null) throw new IOException("the action log could not be written", _failed);
    }

    public IEnumerable<LogEntry> Read()
    {
        if (_path is not null) { foreach (var e in ReadFile(_path)) yield return e; yield break; }
        foreach (var chunk in _kept) foreach (var e in chunk) yield return e;
        for (var i = 0; i < _count; i++) yield return _chunk[i];
    }

    public static IEnumerable<LogEntry> ReadFile(string path)
    {
        using var file = File.OpenRead(path); var chunk = new LogEntry[ChunkSize];
        while (true)
        {
            var bytes = file.ReadAtLeast(MemoryMarshal.AsBytes(chunk.AsSpan()), ChunkSize * Unsafe.SizeOf<LogEntry>(), throwOnEndOfStream: false);
            for (var i = 0; i < bytes / Unsafe.SizeOf<LogEntry>(); i++) yield return chunk[i];
            if (bytes < ChunkSize * Unsafe.SizeOf<LogEntry>()) yield break;
        }
    }
}

/// <summary>Puts the pieces of a player's record together again while a log is read.</summary>
public sealed class RecordPieces
{
    private readonly List<double> _pieces = [];

    public void Add(in LogEntry e)
    {
        if (e.Other == 0) _pieces.Clear();
        _pieces.Add(e.A); _pieces.Add(e.B); _pieces.Add(e.C);
    }

    /// <param name="end">The Arrived or Left entry after the pieces.</param>
    public byte[] Take(in LogEntry end) => MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(_pieces))[..end.Other].ToArray();
}
