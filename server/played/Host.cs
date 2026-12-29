using Soulbound.Rules;

namespace Soulbound.Played;

/// <summary>Somebody who signed in at the gate.</summary>
public sealed record Visitor(Guid Account, string Name)
{
    /// <summary>The same number every time this soul comes.</summary>
    public ulong Soul => BitConverter.ToUInt64(Account.ToByteArray());
}

/// <summary>
/// The server's side of the talking: who is connected, what each player still has to hear of, and one packet for everyone after every update. The caller brings packets and sends them, over a real network or a pretended one.
/// </summary>
/// <param name="send">Sends a packet to an address. What an address is, only the caller knows.</param>
public sealed class Host<TAddress> where TAddress : notnull
{
    /// <summary>Someone who hasn't been heard for this long has lost the connection.</summary>
    public const double SilentSeconds = 1;
    /// <summary>A large event, such as a part of a life, is sent again after this many updates without an answer. Small ones go with every update until the answer comes, so that a lost packet costs a blow only one update.</summary>
    private const int Patience = 4, Large = 100;
    public const int MostPlayers = 2, MostName = 24;

    private sealed class Guest
    {
        public required Fighter Fighter { get; init; }
        public required ulong Ticket { get; init; }
        public required Guid Account { get; init; }
        public TAddress Address = default!;
        public uint Key, LastPacket;
        public double HeardAt;
        public int LastEvent;
        public readonly List<(int Number, byte[] Bytes, int SentIn)> Waiting = [];
    }

    private readonly PlayedRegion _region;
    private readonly Action<TAddress, byte[]> _send;
    private readonly List<Guest> _guests = [];
    private readonly Random _keys;
    private readonly Func<string, LifeState> _born;

    public long BadPackets { get; private set; }
    public long SentBytes { get; private set; }
    public long HeardBytes { get; private set; }
    /// <summary>The world after the last update.</summary>
    public Sight? Last { get; private set; }

    /// <param name="keys">Where the keys of connections come from. A real server must use one nobody can guess.</param>
    public Host(PlayedRegion region, Action<TAddress, byte[]> send, Random keys, Func<string, LifeState>? born = null)
    {
        _region = region; _send = send; _keys = keys; _born = born ?? region.NewLife;
        region.Told += (f, e) => { if (_guests.Find(g => g.Fighter == f) is { } guest) if (e.Kind == EventKind.Life) TellLife(guest); else Tell(guest, e); };
    }

    /// <param name="at">When it arrived, in the region's time.</param>
    /// <param name="who">Whose it is, if the player signed in. What the packet itself says about that then counts for nothing.</param>
    public void Receive(TAddress from, ReadOnlyMemory<byte> packet, double at, Visitor? who = null)
    {
        HeardBytes += packet.Length + Packets.HeaderBytes;
        var fine = false;
        var read = Packets.Read(packet, (kind, r) => fine = kind switch
        {
            PacketKind.Hello => r.ReadByte() == Packets.Format && (r.ReadUInt64(), r.ReadString(), r.ReadString()) is var (ticket, name, race) && Greet(from, who?.Soul ?? ticket, who?.Name ?? name, race, at, who?.Account ?? default),
            PacketKind.Play => Known(from, r.ReadUInt32(), who) is { } g && Hear(g, Packets.ReadPlay(r), at),
            PacketKind.Bye => Known(from, r.ReadUInt32(), who) is { } g && Lose(g),
            _ => false,
        });
        if (!read || !fine) BadPackets++;
    }

    private Guest? Known(TAddress from, uint key, Visitor? who)
    {
        if (who is null) return _guests.Find(g => g.Key == key && g.Address.Equals(from));
        // Encryption has shown who it is, so they may come from another address than before, as happens when their router starts anew.
        if (_guests.Find(g => g.Key == key && g.Ticket == who.Soul) is not { } guest) return null; guest.Address = from; return guest;
    }

    private bool Greet(TAddress from, ulong ticket, string name, string race, double at, Guid account)
    {
        var guest = _guests.Find(g => g.Ticket == ticket);
        if (guest is not null && guest.Address.Equals(from) && !guest.Fighter.Adrift) { Send(guest, Packets.Welcome(guest.Key, (byte)guest.Fighter.Number)); return true; }   // the first answer got lost
        if (guest is null)
        {
            if (_guests.Count >= MostPlayers || name.Length is 0 or > MostName || !_region.Content.Config.Assumed.Slice.Races.Contains(race)) return false;
            _guests.Add(guest = new Guest { Ticket = ticket, Account = account, Fighter = _region.Join(name, _born(race)) });
        }
        // Whoever brings the same ticket takes over the same body, hurt as it is. Their game starts empty, so it hears everything again from the beginning.
        guest.Address = from; guest.Key = (uint)_keys.NextInt64(1, uint.MaxValue); guest.LastPacket = 0; guest.HeardAt = at; guest.LastEvent = 0; guest.Waiting.Clear(); guest.Fighter.Hold(anew: true);
        Send(guest, Packets.Welcome(guest.Key, (byte)guest.Fighter.Number)); TellLife(guest); Tell(guest, new Event(EventKind.Moved, guest.Fighter.Moved, guest.Fighter.At.X, guest.Fighter.At.Y));
        return true;
    }

    private static bool Lose(Guest g) { g.Fighter.LetGo(); g.HeardAt = double.NegativeInfinity; return true; }

    private static bool Hear(Guest g, (uint Number, int LastEvent, int Moved, Spot Now, Input[] Presses) p, double at)
    {
        g.Waiting.RemoveAll(e => e.Number <= p.LastEvent); if (p.Number <= g.LastPacket) return true;   // overtaken by a newer one, which had everything in it
        g.LastPacket = p.Number; g.HeardAt = at; if (g.Fighter.Adrift) g.Fighter.Hold(anew: false);
        g.Fighter.Hear(at, p.Now, p.Moved, p.Presses); return true;
    }

    private static void Tell(Guest g, Event e) { var number = ++g.LastEvent; g.Waiting.Add((number, Packets.Bytes(number, e), -1)); }

    /// <summary>The whole life, as it would be saved. The player's own game then knows exactly what the server knows.</summary>
    private static void TellLife(Guest g)
    {
        var bytes = LifeBytes(g.Fighter.Life); var parts = (bytes.Length + Packets.LifePartBytes - 1) / Packets.LifePartBytes;
        for (var i = 0; i < parts; i++) Tell(g, new Event(EventKind.Life, bytes.Length, i, parts, Bytes: bytes.AsMemory(i * Packets.LifePartBytes, Math.Min(Packets.LifePartBytes, bytes.Length - i * Packets.LifePartBytes))));
    }

    /// <summary>One update of the region, and a packet for everyone.</summary>
    public void Step()
    {
        foreach (var g in _guests) if (!g.Fighter.Adrift && g.HeardAt < _region.Now - SilentSeconds) g.Fighter.LetGo();
        _region.Step(); Last = Sight.Of(_region);
        foreach (var g in _guests)
        {
            if (g.Fighter.Adrift) continue;
            var due = g.Waiting.Where(e => e.SentIn < 0 || _region.Steps - e.SentIn >= (e.Bytes.Length > Large ? Patience : 1)).ToList(); var own = new Own(g.Fighter.LastInput, (float)g.Fighter.Fight.Will, (byte)g.Fighter.Potions, Fighting(g.Fighter));
            Send(g, Packets.State(g.Key, Last, own, due.Select(e => e.Bytes), out var sent));
            foreach (var i in sent) { var at = g.Waiting.FindIndex(e => e.Number == due[i].Number); g.Waiting[at] = g.Waiting[at] with { SentIn = _region.Steps }; }
        }
    }

    /// <summary>Who is here and where, of those who signed in and whose connection holds.</summary>
    public (Guid Account, float X, float Z)[] Places() => [.. _guests.Where(g => g.Account != default && !g.Fighter.Adrift).Select(g => (g.Account, g.Fighter.At.X, g.Fighter.At.Y))];

    private uint Fighting(Fighter f) { var mask = 0u; foreach (var b in _region.Beasts) if (f.Fight.Foes.Contains(b.Foe)) mask |= 1u << b.Number; return mask; }
    private void Send(Guest g, byte[] packet) { SentBytes += packet.Length + Packets.HeaderBytes; _send(g.Address, packet); }

    public static byte[] LifeBytes(LifeState l) { var room = new MemoryStream(); using var w = new BinaryWriter(room); SavedLife.Write(l, w); w.Flush(); return room.ToArray(); }
}
