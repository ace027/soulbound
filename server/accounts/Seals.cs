using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Soulbound.Accounts;

// Every message between a game and a region is encrypted and can't be changed or played again. .NET has no ready-made way to do this for messages that may get lost, so this puts its own AES-GCM and HKDF together:
//   Knock  1 | entry 8 | game's run 16 | mark 16                 the game shows that it has the key
//   Open   2 | game's run, first 4 | region's run 16 | mark 16   and the region that it has it too
//   Up     3 | entry 8 | game's run, first 4 | count 4 | message | mark 16
//   Down   4 | game's run, first 4 | count 4 | message | mark 16
// A game draws a random run when it starts, and the region draws one for each run of a game that knocks. The keys of Up and Down follow from both. So no key is ever used with the same count twice, and nothing recorded earlier can be read by a server that has started again.
// The mark covers everything before it as well.

/// <summary>One direction of a connection: seals messages with a count, or opens them.</summary>
internal sealed class OneWay(byte[] key) : IDisposable
{
    public const int Mark = 16;
    private readonly AesGcm _aes = new(key, Mark);
    private uint _count, _newest;
    private ulong _seen;

    /// <summary>A key for one use, from the entry's key and what both sides drew.</summary>
    public static byte[] KeyFor(string use, byte[] key, ReadOnlySpan<byte> gameRun, ReadOnlySpan<byte> regionRun) { byte[] salt = [.. gameRun, .. regionRun]; return HKDF.DeriveKey(HashAlgorithmName.SHA256, key, 32, salt, Encoding.ASCII.GetBytes("soulbound " + use)); }

    private static byte[] Once(uint count) { var once = new byte[12]; BinaryPrimitives.WriteUInt32LittleEndian(once, count); return once; }

    /// <param name="head">What goes in front, unencrypted. The count is added to it.</param>
    public byte[] Seal(ReadOnlySpan<byte> head, ReadOnlySpan<byte> message)
    {
        if (_count == uint.MaxValue) throw new InvalidOperationException("this key has been used up");   // after two years of play
        var n = head.Length + 4; var packet = new byte[n + message.Length + Mark]; head.CopyTo(packet); BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(head.Length), ++_count);
        _aes.Encrypt(Once(_count), message, packet.AsSpan(n, message.Length), packet.AsSpan(n + message.Length), packet.AsSpan(0, n)); return packet;
    }

    /// <summary>The message, or null if it isn't genuine or came before.</summary>
    public byte[]? Open(ReadOnlySpan<byte> packet, int head)
    {
        var n = head + 4; if (packet.Length < n + Mark) return null; var count = BinaryPrimitives.ReadUInt32LittleEndian(packet[head..]);
        if (count == 0 || count <= _newest && (_newest - count >= 64 || (_seen >> (int)(_newest - count) & 1) != 0)) return null;
        var message = new byte[packet.Length - n - Mark];
        try { _aes.Decrypt(Once(count), packet[n..^Mark], packet[^Mark..], message, packet[..n]); } catch (AuthenticationTagMismatchException) { return null; }
        // Only a genuine message may move the window.
        if (count > _newest) { var by = count - _newest; _seen = by >= 64 ? 1 : _seen << (int)by | 1; _newest = count; } else _seen |= 1UL << (int)(_newest - count);
        return message;
    }

    /// <summary>A mark over something that isn't secret. The key must be for this use alone, and the same key must always mark the same thing.</summary>
    public static byte[] Sign(byte[] key, ReadOnlySpan<byte> what) { using var aes = new AesGcm(key, Mark); var packet = new byte[what.Length + Mark]; what.CopyTo(packet); aes.Encrypt(new byte[12], [], [], packet.AsSpan(what.Length), what); return packet; }
    public static bool Signed(byte[] key, ReadOnlySpan<byte> packet) { using var aes = new AesGcm(key, Mark); try { aes.Decrypt(new byte[12], [], packet[^Mark..], [], packet[..^Mark]); return true; } catch (AuthenticationTagMismatchException) { return false; } }

    public void Dispose() => _aes.Dispose();
}

internal enum Sealed : byte { Knock = 1, Open, Up, Down }

/// <summary>The game's end of the encryption. Until the region has answered a knock, there is nothing but knocking.</summary>
public sealed class GameSeal(Entry entry) : IDisposable
{
    private const int Run = 16;
    /// <summary>What encryption adds to each message.</summary>
    public const int Bytes = 33;
    private readonly byte[] _run = RandomNumberGenerator.GetBytes(Run);
    private readonly Lock _one = new();
    /// <summary>The keys for every region run that has answered, with their counts. An answer that comes again, however old, finds its own keys here, so no count ever begins anew with a key that was used.</summary>
    private readonly Dictionary<string, (OneWay Up, OneWay Down)> _ways = [];
    private const int MostWays = 64;
    private OneWay? _up, _down;
    private bool _asking;

    public bool Open => _down is not null;

    /// <summary>Ask the region to open. Asking again does no harm, and is the way back after the region has started anew.</summary>
    public byte[] Knock() { _asking = true; var head = new byte[9 + Run]; head[0] = (byte)Sealed.Knock; BinaryPrimitives.WriteUInt64LittleEndian(head.AsSpan(1), entry.Id); _run.CopyTo(head, 9); return OneWay.Sign(OneWay.KeyFor("knock", entry.Key, _run, []), head); }

    /// <summary>A message for the region, sealed. A knock while it isn't open.</summary>
    public byte[] Seal(ReadOnlySpan<byte> message)
    {
        lock (_one)
        {
            if (_up is null) return Knock();
            Span<byte> head = stackalloc byte[13]; head[0] = (byte)Sealed.Up; BinaryPrimitives.WriteUInt64LittleEndian(head[1..], entry.Id); _run.AsSpan(0, 4).CopyTo(head[9..]); return _up.Seal(head, message);
        }
    }

    /// <summary>The message in a packet, or null if there is none for the game in it.</summary>
    public byte[]? Read(ReadOnlySpan<byte> packet)
    {
        lock (_one)
        {
            if (packet.Length < 5 || !packet.Slice(1, 4).SequenceEqual(_run.AsSpan(0, 4))) return null;
            if (packet[0] == (byte)Sealed.Down) { var message = _down?.Open(packet, 5); if (message is not null) _asking = false; return message; }
            // While the region is heard, nobody can turn the game to another one with an answer they recorded.
            if (!_asking || packet[0] != (byte)Sealed.Open || packet.Length != 5 + Run + OneWay.Mark) return null;
            var region = packet.Slice(5, Run).ToArray(); if (!OneWay.Signed(OneWay.KeyFor("open", entry.Key, _run, region), packet)) return null;
            var name = Convert.ToHexString(region); if (!_ways.TryGetValue(name, out var way)) { if (_ways.Count >= MostWays) return null; _ways[name] = way = (new(OneWay.KeyFor("up", entry.Key, _run, region)), new(OneWay.KeyFor("down", entry.Key, _run, region))); }
            (_up, _down) = way; return null;
        }
    }

    public void Dispose() { foreach (var (up, down) in _ways.Values) { up.Dispose(); down.Dispose(); } }
}

/// <summary>Who an entry belongs to, as the servers know it.</summary>
/// <param name="Made">Counts up with every entry of an account. Only the newest is good.</param>
public sealed record Entered(ulong Id, Guid Account, string Name, byte[] Key, long Made);

/// <summary>
/// The region's end of the encryption, for everybody who comes. It has to be called from one thread.
/// </summary>
/// <param name="look">Finds an entry in the database, or null. It may take its time: whoever knocks does so again.</param>
public sealed class Doors<TAddress>(Func<ulong, Task<Entered?>> look, TimeSpan? again = null) : IDisposable where TAddress : class
{
    private const int Run = 16, MostRuns = 64, MostLooks = 8, MostStrangers = 1024;
    private static readonly TimeSpan ForgetAfter = TimeSpan.FromSeconds(5);
    /// <summary>How often each entry is looked up again, so that somebody whose account is gone or whose soul was taken over doesn't stay.</summary>
    private readonly TimeSpan _again = again ?? TimeSpan.FromSeconds(10);

    /// <summary>The keys for one run of a game. The region draws its own run for each of these, so the same keys can't be made twice, whatever is forgotten in between.</summary>
    private sealed class Way : IDisposable
    {
        public readonly byte[] Run, Mine = RandomNumberGenerator.GetBytes(Doors<TAddress>.Run);
        public readonly OneWay Up, Down;
        public Way(byte[] run, byte[] key) { Run = run; Up = new(OneWay.KeyFor("up", key, run, Mine)); Down = new(OneWay.KeyFor("down", key, run, Mine)); }
        public void Dispose() { Up.Dispose(); Down.Dispose(); }
    }

    private sealed class Guest(Entered who)
    {
        public readonly Entered Who = who;
        public Way? Now;
        public TAddress? At;
        public long LookedAt = Environment.TickCount64;
        public Task<Entered?>? Looking;
        /// <summary>Runs that have knocked but not yet spoken. Several, so that an old knock played again can't push out the real one.</summary>
        public readonly List<Way> Waiting = [];
        public readonly List<byte[]> Over = [];
    }

    private readonly Dictionary<ulong, Guest> _guests = [];
    private readonly Dictionary<Guid, Guest> _newest = [];
    private readonly Dictionary<TAddress, Guest> _byAddress = [];
    private readonly Dictionary<ulong, (Task<Entered?> Look, long Since)> _looking = [];
    private readonly Dictionary<ulong, long> _strangers = [];

    /// <summary>Packets that weren't genuine.</summary>
    public long Refused { get; private set; }

    /// <summary>A packet came. Gives whose it is and what it says, or null if there is nothing in it for the region.</summary>
    /// <param name="answer">Sends something back to where it came from.</param>
    public (Entered Who, byte[] Message)? Hear(TAddress from, ReadOnlySpan<byte> packet, Action<byte[]> answer)
    {
        if (packet.Length < 13 || (Sealed)packet[0] is not (Sealed.Knock or Sealed.Up)) { Refused++; return null; }
        if (Known(BinaryPrimitives.ReadUInt64LittleEndian(packet[1..])) is not { } g) return null;
        if (packet[0] == (byte)Sealed.Up)
        {
            var start = packet.Slice(9, 4).ToArray(); var spoke = Is(g.Now, start) ? g.Now : g.Waiting.Find(w => Is(w, start)); if (spoke?.Up.Open(packet, 13) is not { } message) { Refused++; return null; }
            if (spoke != g.Now) { if (g.Now is { } old) { g.Over.Add(old.Run); old.Dispose(); } g.Waiting.Remove(spoke); g.Now = spoke; }
            if (g.At is null || !g.At.Equals(from)) { if (g.At is not null) _byAddress.Remove(g.At); if (_byAddress.TryGetValue(from, out var before) && before != g) before.At = default; g.At = from; _byAddress[from] = g; }
            return (g.Who, message);
        }
        if (packet.Length != 9 + Run + OneWay.Mark) { Refused++; return null; }
        var run = packet.Slice(9, Run).ToArray(); if (!OneWay.Signed(OneWay.KeyFor("knock", g.Who.Key, run, []), packet) || g.Over.Exists(o => o.AsSpan().SequenceEqual(run)) || g.Over.Count >= MostRuns) { Refused++; return null; }
        var way = g.Now is { } now && now.Run.AsSpan().SequenceEqual(run) ? now : g.Waiting.Find(w => w.Run.AsSpan().SequenceEqual(run));
        if (way is null) { g.Waiting.Add(way = new Way(run, g.Who.Key)); if (g.Waiting.Count > 4) { g.Waiting[0].Dispose(); g.Waiting.RemoveAt(0); } }
        byte[] open = [(byte)Sealed.Open, .. run.AsSpan(0, 4), .. way.Mine]; answer(OneWay.Sign(OneWay.KeyFor("open", g.Who.Key, run, way.Mine), open)); return null;
    }

    /// <summary>Call this now and then, such as after every update. While the database is away, everybody stays.</summary>
    public void Tend()
    {
        foreach (var g in _guests.Values.ToList())
        {
            if (g.Looking is { IsCompleted: true } done) { g.Looking = null; g.LookedAt = Environment.TickCount64; if (done.IsCompletedSuccessfully && done.Result is null) { Forget(g); Stranger(g.Who.Id); } else _ = done.Exception; }
            else if (g.Looking is null && Environment.TickCount64 - g.LookedAt >= _again.TotalMilliseconds) g.Looking = look(g.Who.Id);
        }
    }

    private void Stranger(ulong id) { if (_strangers.Count >= MostStrangers) _strangers.Clear(); _strangers[id] = Environment.TickCount64; }

    private static bool Is(Way? w, byte[] start) => w is not null && w.Run.AsSpan(0, 4).SequenceEqual(start);

    /// <summary>A message for whoever last spoke from there, sealed, or null if nobody has.</summary>
    public byte[]? Seal(TAddress to, ReadOnlySpan<byte> message)
    {
        if (!_byAddress.TryGetValue(to, out var g) || g.Now is not { } way) return null;
        Span<byte> head = stackalloc byte[5]; head[0] = (byte)Sealed.Down; way.Run.AsSpan(0, 4).CopyTo(head[1..]); return way.Down.Seal(head, message);
    }

    private Guest? Known(ulong id)
    {
        if (_guests.TryGetValue(id, out var g)) return g;
        if (_strangers.TryGetValue(id, out var since)) { if (Environment.TickCount64 - since < ForgetAfter.TotalMilliseconds) { Refused++; return null; } _strangers.Remove(id); }
        if (!_looking.TryGetValue(id, out var asked))
        {
            // An answer waits for the next knock. It is only thrown away when none has come for a while: two who knock in turns must not throw away each other's.
            if (_looking.Values.Count(l => !l.Look.IsCompleted) >= MostLooks) return null; foreach (var done in _looking.Where(l => l.Value.Look.IsCompleted && Environment.TickCount64 - l.Value.Since >= ForgetAfter.TotalMilliseconds).Select(l => l.Key).ToList()) _looking.Remove(done);
            if (_looking.Count >= MostStrangers) _looking.Remove(_looking.Where(l => l.Value.Look.IsCompleted).MinBy(l => l.Value.Since).Key); _looking[id] = (look(id), Environment.TickCount64); return null;
        }
        var task = asked.Look;
        if (!task.IsCompleted) return null;
        _looking.Remove(id); if (!task.IsCompletedSuccessfully) { _ = task.Exception; return null; }   // the database is away: the next knock asks again
        if (task.Result is not { } who || _newest.TryGetValue(who.Account, out var other) && other.Who.Made > who.Made) { Stranger(id); Refused++; return null; }
        // Whoever signed in last has the soul. The entry before it is worth nothing from now on.
        if (_newest.TryGetValue(who.Account, out var before)) Forget(before);
        return _guests[id] = _newest[who.Account] = new Guest(who);
    }

    private void Forget(Guest g) { _guests.Remove(g.Who.Id); if (_newest.GetValueOrDefault(g.Who.Account) == g) _newest.Remove(g.Who.Account); if (g.At is not null && _byAddress.GetValueOrDefault(g.At) == g) _byAddress.Remove(g.At); g.Now?.Dispose(); foreach (var w in g.Waiting) w.Dispose(); }

    public void Dispose() { foreach (var g in _guests.Values.ToList()) Forget(g); }
}
