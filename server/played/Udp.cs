using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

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
public sealed record Timing(int Updates, double Median, double P99, double Worst, double P99Late, double WorstLate, double KilobytesEach);

/// <summary>
/// The played region on this machine's own network, in real time. It listens on the loopback address only, so nobody outside this machine can reach it. Anything else needs Dyllan's word first, and accounts, encryption and limits that this test doesn't have.
/// One thread only notes when each packet came. Everything else happens on the thread that calls <see cref="Run"/>.
/// </summary>
public sealed class UdpServer : IDisposable
{
    /// <summary>More than two honest players send in a second. What comes on top is dropped.</summary>
    private const int MostWaiting = 1024;
    private readonly Socket _socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
    private readonly ConcurrentQueue<(IPEndPoint From, byte[] Bytes, long At)> _in = new();
    private volatile bool _closed;

    public PlayedRegion Region { get; }
    public Host<IPEndPoint> Host { get; }
    public IPAddress Address => ((IPEndPoint)_socket.LocalEndPoint!).Address;
    public int Port => ((IPEndPoint)_socket.LocalEndPoint!).Port;

    /// <param name="port">0 takes any free one.</param>
    public UdpServer(PlayedRegion region, int port)
    {
        Region = region; Host = new Host<IPEndPoint>(region, Send, new Unguessable()); Quiet(_socket);
        _socket.Bind(new IPEndPoint(IPAddress.Loopback, port)); new Thread(Listen) { IsBackground = true, Name = "receive" }.Start();
    }

    /// <summary>On Windows a closed port on the other side would otherwise make the next receive fail.</summary>
    internal static void Quiet(Socket s) { if (OperatingSystem.IsWindows()) s.IOControl(-1744830452, [0], null); }

    private void Send(IPEndPoint to, byte[] bytes) { try { _socket.SendTo(bytes, to); } catch (SocketException) { } }   // like a lost packet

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
        double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency; double Time(long at) => (at - start) / (double)Stopwatch.Frequency;
        while (goOn())
        {
            var due = start + (long)((Region.Steps + 1) * length); for (long wait; (wait = due - Stopwatch.GetTimestamp()) > 0;) if (Ms(wait) > 2) Thread.Sleep((int)Ms(wait) - 1); else Thread.SpinWait(50);
            var began = Stopwatch.GetTimestamp(); if (Ms(began - due) > 1000) start += began - due;   // the machine slept: the region's time stood still meanwhile
            while (_in.TryPeek(out var p) && p.At <= began && _in.TryDequeue(out p)) Host.Receive(p.From, p.Bytes, Time(p.At));
            Host.Step(); var ended = Stopwatch.GetTimestamp(); if (Time(began) < 0) continue;
            if (Region.Now >= warmup) { if (took.Count == 0) { sent = Host.SentBytes; since = Region.Steps; } took.Add(Ms(ended - began)); late.Add(Math.Max(0, Ms(began - due))); }
            after?.Invoke();
        }
        double At(List<double> v, double share) { if (v.Count == 0) return 0; var o = v.Order().ToList(); return o[(int)Math.Min(o.Count - 1, Math.Ceiling(share * o.Count) - 1)]; }
        return new(took.Count, At(took, 0.5), At(took, 0.99), At(took, 1), At(late, 0.99), At(late, 1), (Host.SentBytes - sent) / 1000.0 / Math.Max(1, (Region.Steps - since) * PlayedRegion.Seconds) / Math.Max(1, Region.Fighters.Count));
    }

    public void Dispose() { _closed = true; _socket.Dispose(); }
}

/// <summary>A player's end of the real network. Call <see cref="Hear"/> and <see cref="Talk"/> once a frame.</summary>
public sealed class UdpLine : IDisposable
{
    private readonly Link _link;
    private readonly Socket _socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
    private readonly byte[] _room = new byte[2048];
    private readonly double _delay, _jitter, _loss;
    private readonly PriorityQueue<byte[], double> _air = new();
    private volatile bool _closed;

    /// <param name="delay">Seconds every packet is under way, each way, give or take <paramref name="jitter"/>, to play as if the server were far away. For tests.</param>
    /// <param name="loss">The share of packets that never arrive, for tests.</param>
    public UdpLine(Link link, IPEndPoint server, double delay = 0, double jitter = 0, double loss = 0)
    {
        _link = link; _delay = delay; _jitter = jitter; _loss = loss; UdpServer.Quiet(_socket); _socket.Connect(server); if (Far) new Thread(Fly) { IsBackground = true, Name = "far away" }.Start(); else _socket.Blocking = false;
    }

    /// <summary>This machine's own clock, in seconds.</summary>
    public static double Here => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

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
        if (Far) { lock (_air) while (_air.TryPeek(out var packet, out var at) && at <= Here) { _air.Dequeue(); _link.Receive(packet, at); } return; }
        while (true) try { if (_socket.Available == 0) return; var n = _socket.Receive(_room); _link.Receive(_room.AsMemory(0, n), Here); } catch (SocketException) { return; }
    }

    /// <summary>Send the next message, if it is time.</summary>
    public void Talk() { if (_link.Send(Here) is { } packet) Send(packet); }
    public void Send(byte[] packet) { if (Far) { if (!Lost) Task.Delay(TimeSpan.FromSeconds(Way)).ContinueWith(_ => Go(packet)); } else Go(packet); }
    private void Go(byte[] packet) { if (!_closed) try { _socket.Send(packet); } catch (Exception e) when (e is SocketException or ObjectDisposedException) { } }   // nobody there: like a lost packet

    public void Dispose() { _closed = true; _socket.Dispose(); }
}
