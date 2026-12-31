using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Soulbound.Accounts;

namespace Soulbound.Played;

/// <summary>Random numbers nobody can guess, for the keys of connections.</summary>
public sealed class Unguessable : Random
{
    public override void NextBytes(byte[] buffer) => RandomNumberGenerator.Fill(buffer);
    public override void NextBytes(Span<byte> buffer) => RandomNumberGenerator.Fill(buffer);
    public override long NextInt64(long minValue, long maxValue) { var range = (ulong)(maxValue - minValue); return minValue + (long)(BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(8)) % range); }
    public override int Next() => RandomNumberGenerator.GetInt32(int.MaxValue);
    public override int Next(int minValue, int maxValue) => RandomNumberGenerator.GetInt32(minValue, maxValue);
    protected override double Sample() => (RandomNumberGenerator.GetInt32(int.MaxValue) + 0.0) / int.MaxValue;
}

/// <summary>How long updates took, and how late they came.</summary>
public sealed record Timing(int Updates, double Median, double P99, double Worst, double P99Late, double WorstLate, double KilobytesEach)
{
    /// <summary>The three slowest updates: when, how much of that was the program compiling something it did for the first time or clearing its memory, and what the players were told.</summary>
    public IReadOnlyList<(double Ms, double At, double Compiling, double Collecting, string Told)> Slow { get; init; } = [];
}

/// <summary>
/// The played region on this machine's own network, in real time. It listens on the loopback address only, so nobody outside this machine can reach it. Anything else needs Dyllan's word first, and somebody who knows security to look at the encryption.
/// With <see cref="Doors{T}"/> only players who signed in at the gate can enter, and everything they say and hear is encrypted. Without them it is the open two-player test.
/// One thread only notes when each packet came. Everything else happens on the thread that calls <see cref="Run"/>.
/// </summary>
public sealed class UdpServer : IDisposable
{
    /// <summary>More than two honest players send in a second. What comes on top is dropped.</summary>
    private const int MostWaiting = 1024;
    private readonly Socket _socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
    private readonly ConcurrentQueue<(IPEndPoint From, byte[] Bytes, long At)> _in = new();
    private readonly Doors<IPEndPoint>? _doors;
    private volatile bool _closed;

    /// <summary>How many seconds a server that stops waits for the database.</summary>
    private const int LastWrites = 10;
    /// <summary>The region waits for the database. Nobody can do anything meanwhile.</summary>
    public bool StandsStill { get; private set; }
    /// <summary>How often that has happened.</summary>
    public int Halted { get; private set; }
    /// <summary>The server stopped before everything was safe.</summary>
    public bool Unkept { get; private set; }

    public PlayedRegion Region { get; }
    public Host<IPEndPoint> Host { get; }
    public IPAddress Address => ((IPEndPoint)_socket.LocalEndPoint!).Address;
    public int Port => ((IPEndPoint)_socket.LocalEndPoint!).Port;

    /// <param name="port">0 takes any free one.</param>
    /// <param name="souls">Who has an entry from the gate, and their souls. Null lets everybody in, unencrypted, with a new life that nobody keeps.</param>
    /// <param name="world">The world this region is, see <see cref="Host{T}"/>.</param>
    public UdpServer(PlayedRegion region, int port, ISouls? souls = null, HeldWorld? world = null, double faster = 1)
    {
        _doors = souls is null ? null : new(souls.Look); Region = region; Quiet(_socket); _socket.Bind(new IPEndPoint(IPAddress.Loopback, port));
        Host = new Host<IPEndPoint>(region, Send, new Unguessable(), souls: souls, world: world, at: $"{Address}:{Port}", faster: faster); new Thread(Listen) { IsBackground = true, Name = "receive" }.Start();
    }

    /// <summary>On Windows a closed port on the other side would otherwise make the next receive fail.</summary>
    internal static void Quiet(Socket s) { if (OperatingSystem.IsWindows()) s.IOControl(-1744830452, [0], null); }

    private void Send(IPEndPoint to, byte[] bytes) { if (_doors is null) Go(to, bytes); else if (_doors.Seal(to, bytes) is { } packet) Go(to, packet); }
    private void Go(IPEndPoint to, byte[] bytes) { try { _socket.SendTo(bytes, to); } catch (SocketException) { } }   // like a lost packet

    private void Hear(IPEndPoint from, byte[] packet, double at)
    {
        if (_doors is null) Host.Receive(from, packet, at);
        else if (_doors.Hear(from, packet, answer => Go(from, answer)) is var (who, message)) Host.Receive(from, message, at, new(who));
    }

    private void Listen()
    {
        var room = new byte[2048];
        while (!_closed)
        {
            EndPoint from = new IPEndPoint(IPAddress.Loopback, 0);
            try { var n = _socket.ReceiveFrom(room, ref from); if (_in.Count < MostWaiting) _in.Enqueue(((IPEndPoint)from, room[..n], Stopwatch.GetTimestamp())); }
            catch (SocketException) when (!_closed) { }
            catch (Exception) when (_closed) { return; }
        }
    }

    /// <summary>Let the region live until told to stop.</summary>
    /// <param name="after">After every update.</param>
    /// <param name="warmup">Seconds before measuring begins.</param>
    public Timing Run(Func<bool> goOn, Action? after = null, double warmup = 5)
    {
        var took = new List<double>(); var late = new List<double>(); var length = Stopwatch.Frequency * PlayedRegion.Seconds; var start = Stopwatch.GetTimestamp() - (long)(Region.Steps * length); var sent = 0L; var since = 0;
        var slow = new List<(double Ms, double At, double Compiling, double Collecting, string Told)>(); var told = new List<Event>(); Region.Told += (_, e) => told.Add(e);
        double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency; double Time(long at) => (at - start) / (double)Stopwatch.Frequency;
        while (goOn() && !Host.WorldLost && !Host.Finished)
        {
            // The database is away, or too slow. What happens now could be lost, so nothing does.
            if (Host.Behind > Host<IPEndPoint>.MostBehind) { var stands = Stopwatch.GetTimestamp(); if (!StandsStill) Halted++; StandsStill = true; Host.Rest(); _doors?.Tend(); Thread.Sleep(10); start += Stopwatch.GetTimestamp() - stands; continue; }
            StandsStill = false;
            var due = start + (long)((Region.Steps + 1) * length); for (long wait; (wait = due - Stopwatch.GetTimestamp()) > 0;) if (Ms(wait) > 2) Thread.Sleep((int)Ms(wait) - 1); else Thread.SpinWait(50);
            var began = Stopwatch.GetTimestamp(); var compiled = System.Runtime.JitInfo.GetCompilationTime(currentThread: true); var cleared = GC.GetTotalPauseDuration(); told.Clear(); if (Ms(began - due) > 1000) start += began - due;   // the machine slept: the region's time stood still meanwhile
            while (_in.TryPeek(out var p) && p.At <= began && _in.TryDequeue(out p)) Hear(p.From, p.Bytes, Time(p.At));
            _doors?.Tend(); Host.Step(); var ended = Stopwatch.GetTimestamp(); if (Time(began) < 0) continue;
            if (Region.Now >= warmup) { if (took.Count == 0) { sent = Host.SentBytes; since = Region.Steps; } took.Add(Ms(ended - began)); late.Add(Math.Max(0, Ms(began - due)));
                if (slow.Count < 3 || slow[^1].Ms < took[^1]) { slow.Add((took[^1], Region.Now, (System.Runtime.JitInfo.GetCompilationTime(currentThread: true) - compiled).TotalMilliseconds, (GC.GetTotalPauseDuration() - cleared).TotalMilliseconds, string.Join(", ", told.Select(e => $"{e.Kind} {e.Text}".Trim()).Distinct()))); slow.Sort((a, b) => b.Ms.CompareTo(a.Ms)); if (slow.Count > 3) slow.RemoveAt(3); }
            }
            after?.Invoke();
        }
        Host.KeepEverybody(); for (var until = Stopwatch.GetTimestamp() + LastWrites * Stopwatch.Frequency; !Host.Rest() && Stopwatch.GetTimestamp() < until;) Thread.Sleep(5); Unkept = !Host.Rest();
        double At(List<double> v, double share) { if (v.Count == 0) return 0; var o = v.Order().ToList(); return o[(int)Math.Min(o.Count - 1, Math.Ceiling(share * o.Count) - 1)]; }
        return new(took.Count, At(took, 0.5), At(took, 0.99), At(took, 1), At(late, 0.99), At(late, 1), (Host.SentBytes - sent) / 1000.0 / Math.Max(1, (Region.Steps - since) * PlayedRegion.Seconds) / Math.Max(1, Region.Fighters.Count)) { Slow = slow };
    }

    public void Dispose() { _closed = true; _socket.Dispose(); _doors?.Dispose(); }
}

/// <summary>A player's end of the real network. Call <see cref="Hear"/> and <see cref="Talk"/> once a frame.</summary>
public sealed class UdpLine : IDisposable
{
    private readonly Link _link;
    private readonly Socket _socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
    private readonly byte[] _room = new byte[2048];
    private readonly double _delay, _jitter, _loss;
    private readonly PriorityQueue<byte[], double> _air = new();
    private readonly GameSeal? _seal;
    private double _heardAt, _knockedAt;
    private volatile bool _closed;

    /// <param name="delay">Seconds every packet is under way, each way, give or take <paramref name="jitter"/>, to play as if the server were far away. For tests.</param>
    /// <param name="loss">The share of packets that never arrive, for tests.</param>
    /// <param name="entry">The right to enter, from the gate. Everything is then encrypted with its key. Null for a server that lets everybody in.</param>
    public UdpLine(Link link, IPEndPoint server, double delay = 0, double jitter = 0, double loss = 0, Entry? entry = null)
    {
        _seal = entry is null ? null : new(entry); _heardAt = Here; _link = link; _delay = delay; _jitter = jitter; _loss = loss; UdpServer.Quiet(_socket); _socket.Connect(server); if (Far) new Thread(Fly) { IsBackground = true, Name = "far away" }.Start(); else _socket.Blocking = false;
    }

    /// <summary>This machine's own clock, in seconds.</summary>
    public static double Here => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    /// <summary>Seconds since the server was last heard. It may stand still for a while to wait for its database.</summary>
    public double Silent => Here - _heardAt;

    private bool Far => _delay > 0;
    private double Way => Math.Max(0, _delay + (Random.Shared.NextDouble() * 2 - 1) * _jitter);
    private bool Lost => _loss > 0 && Random.Shared.NextDouble() < _loss;

    /// <summary>The far server's packets come in on their own thread, so that waiting for the next picture isn't counted as part of the way.</summary>
    private void Fly()
    {
        var room = new byte[2048];
        while (!_closed)
            try { var n = _socket.Receive(room); if (!Lost) lock (_air) _air.Enqueue(room[..n], Here + Way); }
            catch (SocketException) when (!_closed) { }
            catch (Exception) when (_closed) { return; }
    }

    /// <summary>Hand over everything that has come.</summary>
    public void Hear()
    {
        if (Far) { lock (_air) while (_air.TryPeek(out var packet, out var at) && at <= Here) { _air.Dequeue(); Open(packet, at); } return; }
        while (true) try { if (_socket.Available == 0) return; var n = _socket.Receive(_room); Open(_room.AsMemory(0, n), Here); } catch (SocketException) { return; }
    }

    private void Open(ReadOnlyMemory<byte> packet, double at)
    {
        if (_seal is not null) { if (_seal.Read(packet.Span) is not { } message) return; packet = message; }
        _heardAt = at; _link.Receive(packet, at);
    }

    /// <summary>Send the next message, if it is time.</summary>
    public void Talk()
    {
        // A server that has started again knows the entry, but not the keys that were agreed on with the one before.
        if (_seal is { Open: true } && Here - _heardAt > 1 && Here - _knockedAt > 1) { _knockedAt = Here; Out(_seal.Knock()); }
        if (_link.Send(Here) is { } packet) Send(packet);
    }

    public void Send(byte[] packet) => Out(_seal?.Seal(packet) ?? packet);
    private void Out(byte[] packet) { if (Far) { if (!Lost) Task.Delay(TimeSpan.FromSeconds(Way)).ContinueWith(_ => Go(packet)); } else Go(packet); }
    private void Go(byte[] packet) { if (!_closed) try { _socket.Send(packet); } catch (Exception e) when (e is SocketException or ObjectDisposedException) { } }   // nobody there: like a lost packet

    public void Dispose() { _closed = true; _socket.Dispose(); _seal?.Dispose(); }
}
