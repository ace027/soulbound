using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Soulbound.Regions;
using Soulbound.Regions.Ground;
using Soulbound.Regions.Nearby;

namespace Soulbound.Bots;

/// <summary>One player with their own socket. Everything but <see cref="Listen"/> runs on the bots' one main thread.</summary>
public sealed class Bot
{
    public const int BufferBytes = 1500;
    private readonly Socket _socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
    private readonly BotMind _mind;
    private readonly int _player;
    private readonly BadNetwork _toServer, _fromServer;
    private readonly List<(Input Action, long AskedAt)> _unconfirmed = [];   // the server doesn't have these yet
    private readonly Dictionary<int, long> _unanswered = [];                 // their results haven't come
    private readonly HashSet<int> _early = [];
    private uint _key, _sequence;
    private int _messagesReceived, _updateSeen = -1;
    private float _x, _z;

    public bool Playing { get; private set; }
    public bool Finished { get; private set; }
    public long LastHeard { get; private set; }
    public long BytesReceived { get; private set; }
    public int ActionsAsked { get; private set; }
    public int Results { get; private set; }
    public int Gains { get; private set; }
    /// <summary>What the player sees around them. Empty if the server sends no nearby updates.</summary>
    public NearbyView View { get; } = new();
    public int WorldChanges { get; private set; }
    /// <summary>Set this to keep every world change with its number. Changes can arrive out of order; the numbers put them right.</summary>
    public List<(int Number, PlaceChange Change)>? KeptChanges { get; set; }
    public List<string> Problems { get; } = [];
    public List<float> AnswerMs { get; } = [];
    public long PacketsLost => _toServer.Lost + _fromServer.Lost;
    public long PacketsPassed => _toServer.Passed + _fromServer.Passed;

    public Bot(Scenario scenario, int player, int seed, IPEndPoint server, double delayMs, double jitterMs, double lossPercent)
    {
        _player = player; _mind = new BotMind(scenario, player, seed);
        _toServer = new BadNetwork(delayMs, jitterMs, lossPercent, seed * 100_003 + player * 2); _fromServer = new BadNetwork(delayMs, jitterMs, lossPercent, seed * 100_003 + player * 2 + 1);
        _socket.ReceiveBufferSize = 1 << 18; _socket.Connect(server);
    }

    /// <summary>Hands every packet that isn't lost to the main thread, with the time it should arrive.</summary>
    public async Task Listen(ConcurrentQueue<(Bot, byte[], int, long)> arrivals, ConcurrentBag<byte[]> free, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            if (!free.TryTake(out var buffer)) buffer = new byte[BufferBytes];
            int n;
            try { n = await _socket.ReceiveAsync(buffer, SocketFlags.None, stop); }
            catch (SocketException) { await Task.Delay(50, CancellationToken.None); continue; }   // the server isn't up yet
            catch (OperationCanceledException) { return; }
            if (_fromServer.Arrival(Stopwatch.GetTimestamp()) is { } at) arrivals.Enqueue((this, buffer, n, at)); else free.Add(buffer);
        }
    }

    public void Put(ReadOnlySpan<byte> packet) { try { _socket.Send(packet); } catch (SocketException) { } }

    /// <summary>Called 20 times a second. Writes the bot's next packet; returns its length and when it reaches the server (null if it is lost).</summary>
    public (int Length, long? Arrives) Next(Span<byte> room, long now)
    {
        var w = new PacketWriter(room);
        if (!Playing) { w.Put((byte)PacketKind.Hello); w.Put((ushort)_player); return (w.Length, _toServer.Arrival(now)); }
        sbyte moveX = 0, moveZ = 0;
        if (_updateSeen >= 0 && _mind.Step(_x, _z, _player, out moveX, out moveZ) is { } action) { _unconfirmed.Add((action, now)); _unanswered.Add(action.ActionId, now); ActionsAsked++; }
        w.Put((byte)PacketKind.Play); w.Put((ushort)_player); w.Put(_key); w.Put(++_sequence); w.Put(_messagesReceived); w.Put(View.Newest); w.Put(moveX); w.Put(moveZ);
        var count = Math.Min(_unconfirmed.Count, Packets.MostActions); w.Put((byte)count);
        for (var i = 0; i < count; i++) { var a = _unconfirmed[i].Action; w.Put(a.ActionId); w.Put((byte)a.Action); w.Put((byte)(a.ChangesWorld ? 1 : 0)); w.Put(a.X); w.Put(a.Z); }
        return (w.Length, _toServer.Arrival(now));
    }

    public void Read(ReadOnlySpan<byte> packet, long now)
    {
        LastHeard = now; BytesReceived += packet.Length + Packets.HeaderBytes;
        var r = new PacketReader(packet);
        switch ((PacketKind)r.Get<byte>())
        {
            case PacketKind.Welcome: _key = r.Get<uint>(); Playing = true; return;
            case PacketKind.Bye: Finished = true; return;
            case PacketKind.State: break;
            default: Problems.Add("unknown packet"); return;
        }
        var update = r.Get<int>(); r.Get<byte>(); var confirmed = r.Get<int>(); float x = r.Get<float>(), z = r.Get<float>(); r.Get<float>(); r.Get<float>(); int count = r.Get<byte>();
        if (update > _updateSeen) { _updateSeen = update; _x = x; _z = z; }
        _unconfirmed.RemoveAll(a => a.Action.ActionId <= confirmed);
        for (var i = 0; i < count && !r.Bad; i++)
        {
            var m = r.GetMessage(out var number);
            if (number <= _messagesReceived || !_early.Add(number)) continue;   // had it already
            while (_early.Remove(_messagesReceived + 1)) _messagesReceived++;
            if (m.Kind == MessageKind.Gain) { Gains++; continue; }
            if (m.Kind == MessageKind.WorldChange) { WorldChanges++; KeptChanges?.Add((number, m.Change!)); continue; }
            Results++;
            if (_unanswered.Remove(m.ActionId, out var asked)) AnswerMs.Add((float)((now - asked) * 1000.0 / Stopwatch.Frequency));
            else Problems.Add($"a second result for action {m.ActionId}, or a result nobody asked for");
        }
        if (r.Bad) { Problems.Add("a packet that ends too early"); return; }
        if (r.Left > 0 && View.Read(update, packet[^r.Left..]) is { } wrong) Problems.Add(wrong);
    }

    /// <summary>Actions asked for more than two seconds ago that never got a result.</summary>
    public int Forgotten(long now) => _unanswered.Values.Count(at => now - at > 2 * Stopwatch.Frequency);
}
