using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Soulbound.Regions;
using Soulbound.Regions.Saving;
using Soulbound.Regions.Ground;
using Soulbound.Regions.Nearby;

namespace Soulbound.Bots;

/// <summary>Everything a player has been shown that they keep for good. A gain shown twice is a mistake.</summary>
public sealed class Shown
{
    private readonly HashSet<(GainKind, int, string?)> _all = [];
    public int Level { get; private set; } = 0;
    public int Stage { get; private set; } = 1;
    public int Deaths { get; private set; }
    public List<string> Skills { get; } = [];

    public bool Add(in Message gain)
    {
        if (!_all.Add((gain.Gain, gain.Value, gain.What))) return false;
        switch (gain.Gain)
        {
            case GainKind.Level: Level = Math.Max(Level, gain.Value); break;
            case GainKind.Evolution: Stage = Math.Max(Stage, gain.Value); break;
            case GainKind.Death: Deaths = Math.Max(Deaths, gain.Value); break;
            case GainKind.Skill: Skills.Add(gain.What!); break;
        }
        return true;
    }

    /// <summary>For the report. Level 0 means that none was shown.</summary>
    public object Copy() => new { Level, Stage, Deaths, Skills = Skills.ToArray() };
}

/// <summary>
/// One player with their own socket. Everything but <see cref="Listen"/> runs on the bots' one main thread.
/// The bot says hello to every region server at the start, as a real client would to the regions near it, so a crossing needs no new introduction.
/// </summary>
public sealed class Bot
{
    public const int BufferBytes = 1500;
    /// <summary>A server that is silent this long may have started again, so the bot says hello once more. One that the player isn't on is silent anyway, so it gets a hello this often.</summary>
    private const double SilentSeconds = 1;

    /// <summary>The connection to one region server.</summary>
    private sealed class Link(int region, SocketAddress to, float middleX, float middleZ, Func<PlacePicture> untold)
    {
        public readonly int Region = region;
        public readonly SocketAddress To = to; public readonly float MiddleX = middleX, MiddleZ = middleZ;
        public readonly HashSet<int> Early = [];
        public uint Key, Sequence; public int MessagesReceived, UpdateSeen = -1; public bool Playing, Finished; public long LastHeard, LastHello;
        public NearbyView View = new();
        public PlacePicture Place = untold();
        /// <summary>World messages that came before one with a lower number.</summary>
        public readonly SortedDictionary<int, Message> Later = [];
        /// <summary>When the player came into the region, until they have been sent the place they are in.</summary>
        public long CameAt;

        /// <summary>Another server has taken over. It numbers everything from the start.</summary>
        public void StartOver() { Sequence = 0; MessagesReceived = 0; UpdateSeen = -1; Early.Clear(); Later.Clear(); View = new(); Place = untold(); CameAt = 0; }
    }

    private readonly Socket _socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
    private readonly IBotMind _mind;
    private readonly int _player, _firstPort;
    private readonly BadNetwork _toServer, _fromServer;
    private readonly Link[] _links;
    private readonly List<(Input Action, long AskedAt)> _unconfirmed = [];   // the server doesn't have these yet; places are the world's
    private readonly Dictionary<int, long> _unanswered = [];                 // their results haven't come
    private readonly SocketAddress _from = new(AddressFamily.InterNetwork);
    private Link _here;
    private float _x, _z;
    private int _crossings;
    private long _lastState;
    private long _endedAt = long.MaxValue;   // when the region the player is in said goodbye; the others may go on a little longer
    private bool _restarting;
    private int _optionalThrough;   // actions up to this one may have been answered by a server that stopped

    /// <summary>All servers know the bot.</summary>
    public bool Playing => _links.All(l => l.Playing);
    /// <summary>How often the player had crossed a border in the last update the bot got.</summary>
    public int Crossings => _crossings;
    public bool Finished => _links.All(l => l.Finished);
    public long LastHeard { get; private set; }
    public long BytesReceived { get; private set; }
    public int ActionsAsked { get; private set; }
    public int Results { get; private set; }
    public int Gains { get; private set; }
    public Shown Shown { get; } = new();
    /// <summary>What had been shown when a server that had stopped was back, when the bot got its first update from the new one, and the last update it had from the old one.</summary>
    public object? ShownBeforeRestart { get; private set; }
    public object? PlaceBeforeRestart { get; private set; }
    public long RestartedAt { get; private set; }
    public int LastUpdateBeforeRestart { get; private set; }
    /// <summary>From the last update of one region to the first of the next, as the player sees it.</summary>
    public List<(long At, float Ms)> CrossingMs { get; } = [];
    /// <summary>When the first update came, or 0.</summary>
    public long FirstState { get; private set; }
    /// <summary>What the player sees around them in the region they are in. Empty if the server sends no nearby updates.</summary>
    public NearbyView View => _here.View;
    /// <summary>One for each region. A player who comes back goes on from the picture they had, if it isn't too old.</summary>
    public IEnumerable<NearbyView> Views => _links.Select(l => l.View);
    public int WorldChanges { get; private set; }
    /// <summary>The place the player is in, as far as they were told.</summary>
    public PlacePicture Place => _here.Place;
    /// <summary>For the report: every place the player was sent, one for each region at most, and whether they are still in that region.</summary>
    public IEnumerable<object> Places => _links.Where(l => l.Place.Place >= 0).Select(l => l.Place.Copy(l.Region));
    public int Region => _here.Region;
    /// <summary>From the first update in a region until the player has the whole place they came into, and how large it was.</summary>
    public List<(long At, float Ms, int Bytes)> PlaceMs { get; } = [];
    public List<string> Problems { get; } = [];
    public List<float> AnswerMs { get; } = [];
    public long PacketsLost => _toServer.Lost + _fromServer.Lost;
    public long PacketsPassed => _toServer.Passed + _fromServer.Passed;

    /// <param name="server">The first region's address. The others have the ports after it.</param>
    /// <param name="keepsWorld">See <see cref="PlacePicture"/>.</param>
    public Bot(Scenario scenario, int player, int seed, IPEndPoint server, double delayMs, double jitterMs, double lossPercent, int regions = 1, bool keepsWorld = false)
    {
        _player = player; _firstPort = server.Port; _mind = regions > 1 ? new WorldMind(player, seed) : new BotMind(scenario, player, seed);
        _toServer = new BadNetwork(delayMs, jitterMs, lossPercent, seed * 100_003 + player * 2); _fromServer = new BadNetwork(delayMs, jitterMs, lossPercent, seed * 100_003 + player * 2 + 1);
        _socket.ReceiveBufferSize = 1 << 18; _socket.Bind(new IPEndPoint(IPAddress.Any, 0));
        _links = Enumerable.Range(0, regions).Select(r => { var (x, z) = WorldMap.Middle(r); var there = regions > 1 ? WorldMap.AllRegions[r] : scenario; return new Link(r, new IPEndPoint(server.Address, server.Port + r).Serialize(), x, z, () => new PlacePicture(there, keepsWorld)); }).ToArray();
        _here = _links[0];
    }

    /// <summary>Hands every packet that isn't lost to the main thread, with the server it is from and the time it should arrive.</summary>
    public async Task Listen(ConcurrentQueue<Packet> arrivals, ConcurrentBag<byte[]> free, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            if (!free.TryTake(out var buffer)) buffer = new byte[BufferBytes];
            int n;
            try { n = await _socket.ReceiveFromAsync(buffer, SocketFlags.None, _from, stop); }
            catch (SocketException) { await Task.Delay(50, CancellationToken.None); continue; }   // the server isn't up yet
            catch (OperationCanceledException) { return; }
            var link = (_from[2] << 8 | _from[3]) - _firstPort;
            if (link >= 0 && link < _links.Length && _fromServer.Arrival(Stopwatch.GetTimestamp()) is { } at) arrivals.Enqueue(new Packet(this, link, buffer, n, false, at)); else free.Add(buffer);
        }
    }

    public void Put(int link, ReadOnlySpan<byte> packet) { try { _socket.SendTo(packet, SocketFlags.None, _links[link].To); } catch (SocketException) { } }

    /// <summary>Called 20 times a second. Hands over the bot's next packets with the time each reaches its server; lost ones are left out.</summary>
    public void Turn(long now, ConcurrentBag<byte[]> free, Action<Packet> send)
    {
        if (_here.Playing && now - _here.LastHeard > SilentSeconds * Stopwatch.Frequency) _here.Playing = false;
        sbyte moveX = 0, moveZ = 0;
        if (_here.Playing && !_here.Finished && _here.UpdateSeen >= 0 && _mind.Step(_x, _z, _player, out moveX, out moveZ) is { } action) { _unconfirmed.Add((action, now)); _unanswered.Add(action.ActionId, now); ActionsAsked++; }
        for (var i = 0; i < _links.Length; i++)
        {
            var l = _links[i];
            if (l.Finished) continue;
            // A region left long ago only gets a hello now and then, to find out whether another server has taken over.
            var greets = !l.Playing;
            if (l.Playing && l != _here && now - l.LastHeard > SilentSeconds * Stopwatch.Frequency)
            {
                if (now - l.LastHello < SilentSeconds * Stopwatch.Frequency) continue;
                l.LastHello = now; greets = true;
            }
            if (_toServer.Arrival(now) is not { } arrives) continue;
            if (!free.TryTake(out var buffer)) buffer = new byte[BufferBytes];
            var w = new PacketWriter(buffer);
            if (greets) { w.Put((byte)PacketKind.Hello); w.Put((ushort)_player); }
            else
            {
                w.Put((byte)PacketKind.Play); w.Put((ushort)_player); w.Put(l.Key); w.Put(++l.Sequence); w.Put(l.MessagesReceived); w.Put(l.View.Newest); w.Put(moveX); w.Put(moveZ);
                var count = l == _here ? Math.Min(_unconfirmed.Count, Packets.MostActions) : 0; w.Put((byte)count);
                for (var k = 0; k < count; k++) { var a = _unconfirmed[k].Action; w.Put(a.ActionId); w.Put((byte)a.Action); w.Put((byte)(a.ChangesWorld ? 1 : 0)); w.Put(a.X - l.MiddleX); w.Put(a.Z - l.MiddleZ); }
            }
            send(new Packet(this, i, buffer, w.Length, true, arrives));
        }
    }

    public void Read(int link, ReadOnlySpan<byte> packet, long now)
    {
        var l = _links[link]; LastHeard = now; BytesReceived += packet.Length + Packets.HeaderBytes;
        var r = new PacketReader(packet); var kind = (PacketKind)r.Get<byte>();
        if (kind != PacketKind.Welcome || !l.Playing) l.LastHeard = now;   // a welcome that only answers a hello now and then is no sign that the region has something to say
        switch (kind)
        {
            case PacketKind.Welcome: Welcome(l, r.Get<uint>()); return;
            case PacketKind.Bye: if (l == _here && !l.Finished) _endedAt = now; l.Finished = true; return;
            case PacketKind.State or PacketKind.Left: break;
            default: Problems.Add("unknown packet"); return;
        }
        if (!l.Playing) return;   // from before the server started again, or its welcome is still on the way
        if (r.Get<uint>() != l.Key) { l.Playing = false; return; }   // another server has taken over, or this is a late packet of the one before: a hello will tell
        var crossings = r.Get<int>(); var update = r.Get<int>(); r.Get<byte>(); var confirmed = r.Get<int>(); float x = r.Get<float>(), z = r.Get<float>(); r.Get<float>(); r.Get<float>(); int count = r.Get<byte>();
        if (kind == PacketKind.State && crossings >= _crossings)
        {
            if (crossings > _crossings) { CrossingMs.Add((now, (float)((now - _lastState) * 1000.0 / Stopwatch.Frequency))); _crossings = crossings; l.UpdateSeen = -1; l.CameAt = now; }
            if (_restarting) { _restarting = false; RestartedAt = l.CameAt = now; }
            _here = l; _lastState = now; if (FirstState == 0) FirstState = l.CameAt = now;
            if (update > l.UpdateSeen) { l.UpdateSeen = update; _x = x + l.MiddleX; _z = z + l.MiddleZ; }
            _unconfirmed.RemoveAll(a => a.Action.ActionId <= confirmed);
        }
        for (var i = 0; i < count && !r.Bad; i++)
        {
            var m = r.GetMessage(out var number);
            if (number <= l.MessagesReceived || !l.Early.Add(number)) continue;   // had it already
            while (l.Early.Remove(l.MessagesReceived + 1)) l.MessagesReceived++;
            if (m.Kind == MessageKind.Gain) { Gains++; if (!Shown.Add(m)) Problems.Add($"player {_player} was shown {m.Gain} {m.Value} {m.What} twice"); continue; }
            if (m.Kind is MessageKind.WorldChange or MessageKind.PlacePart) { l.Later.Add(number, m); continue; }
            Results++;
            if (_unanswered.Remove(m.ActionId, out var asked)) AnswerMs.Add((float)((now - asked) * 1000.0 / Stopwatch.Frequency));
            else Problems.Add($"a second result for action {m.ActionId}, or a result nobody asked for");
        }
        if (r.Bad) { Problems.Add("a packet that ends too early"); return; }
        See(l, now);
        if (kind == PacketKind.State && r.Left > 0 && l.View.Read(update, packet[^r.Left..]) is { } wrong) Problems.Add(wrong);
    }

    /// <summary>Takes in the world messages that have no number missing before them.</summary>
    private void See(Link l, long now)
    {
        while (l.Later.Count > 0 && l.Later.First() is var (number, m) && number <= l.MessagesReceived)
        {
            l.Later.Remove(number);
            if (m.Change is { } change) { WorldChanges++; if (l.Place.Add(change) is { } wrong) Problems.Add($"player {_player}: {wrong}"); continue; }
            if (!l.Place.Add(m.Part!) || l.CameAt == 0) continue;
            PlaceMs.Add((now, (float)((now - l.CameAt) * 1000.0 / Stopwatch.Frequency), l.Place.BytesOfParts)); l.CameAt = 0;
        }
    }

    private void Welcome(Link l, uint key)
    {
        l.Playing = true;
        if (l.Key == key) return;
        if (l.Key != 0)
        {
            // Another server has taken over. It may have undone the newest actions, and can't answer for what the old one did. So nothing asked for until now has to be answered.
            ShownBeforeRestart = Shown.Copy(); _optionalThrough = ActionsAsked;
            if (l == _here) { LastUpdateBeforeRestart = l.UpdateSeen; PlaceBeforeRestart = l.Place.Place < 0 ? null : l.Place.Copy(l.Region); _restarting = true; }
            l.StartOver();
        }
        l.Key = key;
    }

    /// <summary>Says where a player with forgotten actions stands, for finding out why.</summary>
    public string Stuck(long now) => $"player {_player}, in region {_here.Region} after {_crossings} crossings, never heard of {Forgotten(now)} actions, the first {_unanswered.Keys.Where(id => id > _optionalThrough).DefaultIfEmpty().Min()}; {_unconfirmed.Count} aren't confirmed, and those up to {_optionalThrough} may have been undone";

    /// <summary>Actions asked for more than two seconds ago that never got a result.</summary>
    public int Forgotten(long now) => _unanswered.Count(a => a.Key > _optionalThrough && Math.Min(now, _endedAt) - a.Value > 2 * Stopwatch.Frequency);
}

/// <param name="Link">Which region server it goes to or comes from.</param>
/// <param name="Arrives">When it comes out of the network at the other end.</param>
public readonly record struct Packet(Bot Bot, int Link, byte[] Bytes, int Length, bool ToServer, long Arrives);
