using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Soulbound.Regions;

namespace Soulbound.RegionServer;

/// <summary>One packet from a player, or one of the actions in it (then ActionId is above 0).</summary>
public readonly record struct Received(int Player, uint Sequence, int MessagesReceived, int UpdateSeen, float MoveX, float MoveZ, int ActionId, ActionKind Action, bool ChangesWorld, float X, float Z, long At);

/// <summary>The server's socket. One thread reads it and notes when each packet came in; the update thread picks them up and sends.</summary>
public sealed class Connections : IDisposable
{
    private readonly Socket _socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
    private readonly SocketAddress?[] _addresses;
    private readonly uint[] _keys;
    private readonly Lock _lock = new();
    private List<Received> _in = [], _out = [];
    private int _joined;
    private volatile bool _closed;

    public int Joined => Volatile.Read(ref _joined);
    /// <summary>Whether this player has said hello.</summary>
    public bool Knows(int player) => Volatile.Read(ref _addresses[player]) is not null;
    public uint KeyOf(int player) => _keys[player];
    public long BadPackets { get; private set; }

    public Connections(int port, int players)
    {
        _addresses = new SocketAddress[players]; _keys = new uint[players];
        for (var i = 0; i < players; i++) _keys[i] = (uint)Random.Shared.NextInt64(1, uint.MaxValue);
        _socket.ReceiveBufferSize = _socket.SendBufferSize = 8 << 20;
        _socket.Bind(new IPEndPoint(IPAddress.Loopback, port));
        new Thread(Listen) { IsBackground = true, Name = "receive" }.Start();
    }

    private void Listen()
    {
        var buffer = new byte[2048]; var from = new SocketAddress(AddressFamily.InterNetwork);
        while (!_closed)
        {
            int n;
            try { n = _socket.ReceiveFrom(buffer, SocketFlags.None, from); }
            catch (SocketException) when (!_closed) { continue; }   // a player's port closed
            catch (Exception) when (_closed) { return; }
            if (!Read(buffer.AsSpan(0, n), from, Stopwatch.GetTimestamp())) BadPackets++;
        }
    }

    private bool Read(ReadOnlySpan<byte> packet, SocketAddress from, long at)
    {
        var r = new PacketReader(packet); var kind = (PacketKind)r.Get<byte>(); int player = r.Get<ushort>();
        if (r.Bad || player >= _keys.Length) return false;
        if (kind == PacketKind.Hello)
        {
            if (_addresses[player] is null)
            {
                var copy = new SocketAddress(from.Family, from.Size); from.Buffer.Span[..from.Size].CopyTo(copy.Buffer.Span);
                Volatile.Write(ref _addresses[player], copy); Interlocked.Increment(ref _joined);
            }
            else if (!_addresses[player]!.Equals(from)) return false;   // the place is taken
            Span<byte> hello = stackalloc byte[8]; var w = new PacketWriter(hello); w.Put((byte)PacketKind.Welcome); w.Put(_keys[player]);
            Send(player, hello[..w.Length]);
            return true;
        }
        if (kind != PacketKind.Play || r.Get<uint>() != _keys[player]) return false;
        var p = new Received(player, r.Get<uint>(), r.Get<int>(), r.Get<int>(), r.Get<sbyte>() / 100f, r.Get<sbyte>() / 100f, 0, 0, false, 0, 0, at);
        int count = r.Get<byte>();
        if (r.Bad || count > Packets.MostActions) return false;
        lock (_lock)
        {
            _in.Add(p);
            for (var i = 0; i < count; i++)
            {
                var action = p with { ActionId = r.Get<int>(), Action = (ActionKind)r.Get<byte>(), ChangesWorld = r.Get<byte>() != 0, X = r.Get<float>(), Z = r.Get<float>() };
                if (r.Bad || action.ActionId <= 0 || action.Action is not (ActionKind.Strike or ActionKind.Burst) || !float.IsFinite(action.X) || !float.IsFinite(action.Z)) return false;
                _in.Add(action);
            }
        }
        return true;
    }

    /// <summary>Everything that arrived since the last call. The list is reused by the next call.</summary>
    public List<Received> Take()
    {
        _out.Clear();
        lock (_lock) (_in, _out) = (_out, _in);
        return _out;
    }

    /// <summary>Returns false for a player who hasn't said hello yet, such as one who crosses the border to a server that has just started again.</summary>
    public bool Send(int player, ReadOnlySpan<byte> packet)
    {
        if (Volatile.Read(ref _addresses[player]) is not { } to) return false;
        try { _socket.SendTo(packet, SocketFlags.None, to); }
        catch (SocketException) { }   // the same as a lost packet
        return true;
    }

    public void Dispose() { _closed = true; _socket.Dispose(); }
}
