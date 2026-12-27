using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Soulbound.Regions.Ground;
using Soulbound.Regions.Saving;
using Soulbound.WorldChanges;

namespace Soulbound.Regions;

// The test's own packet format, over UDP. Anything that must arrive is numbered and sent again until the other side says it has it.
// Player to server: Hello, then Play 20 times a second. Server to player: Welcome, then State every update, then Bye.
// After a player goes to another region, the old server sends Left until the player has the last messages. It looks like State, but only its messages count.
// State and Left start with the player's key, so that nobody takes the numbers of a server that started again for those of the one before it.
// Then comes how often the player crossed a border. The server with the highest number is the one the player is on.
public enum PacketKind : byte { Hello = 1, Play, Welcome, State, Bye, Left }
public enum MessageKind : byte { Result = 1, Gain, WorldChange, PlacePart }

/// <summary>A part of a <see cref="PlaceState"/>, which is too long for one packet.</summary>
public sealed record PlacePart(int Place, int Part, int Parts, ReadOnlyMemory<byte> Bytes)
{
    /// <summary>With the server's own numbers and the number, kind and length of the message, this fills a packet.</summary>
    public const int MostBytes = 1100;
    public const int HeaderBytes = 12;

    public static PlacePart[] Cut(PlaceState state)
    {
        var parts = new PlacePart[(state.Bytes.Length + MostBytes - 1) / MostBytes];
        for (var i = 0; i < parts.Length; i++) parts[i] = new PlacePart(state.Place, i, parts.Length, state.Bytes.AsMemory(i * MostBytes, Math.Min(MostBytes, state.Bytes.Length - i * MostBytes)));
        return parts;
    }
}

/// <summary>What the server must get across: the result of an action, something gained for good, a change to the place the player is in, or a part of that place as it is now.</summary>
public readonly record struct Message(MessageKind Kind, int ActionId, int Hits, float Damage, GainKind Gain, int Value, string? What, PlaceChange? Change = null, PlacePart? Part = null)
{
    public static Message Of(PlacePart part) => new(MessageKind.PlacePart, 0, 0, 0, 0, 0, null, null, part);
    /// <summary>The most room it can need in a packet.</summary>
    public int MostBytes => Part is { } p ? PlacePart.HeaderBytes + p.Bytes.Length : Packets.MostMessageBytes;
    public static Message Of(PlaceChange change) => new(MessageKind.WorldChange, 0, 0, 0, 0, 0, null, change);
}

public static class Packets
{
    /// <summary>The most bytes in one packet, so that no network on the way has to split it.</summary>
    public const int MostBytes = 1200;
    /// <summary>What IPv4 and UDP add to every packet.</summary>
    public const int HeaderBytes = 28;
    public const int MostActions = 16;
    /// <summary>The largest message that isn't a part of a place: a gain with a 60-character id.</summary>
    public const int MostMessageBytes = 80;
}

/// <summary>Writes numbers into a packet, one after another.</summary>
public ref struct PacketWriter(Span<byte> room)
{
    private readonly Span<byte> _room = room;
    public int Length { get; private set; }
    public readonly Span<byte> Rest => _room[Length..];
    public void Skip(int bytes) => Length += bytes;
    public void Put<T>(T value) where T : unmanaged { MemoryMarshal.Write(_room[Length..], in value); Length += Unsafe.SizeOf<T>(); }
    public void PutAt(int at, byte value) => _room[at] = value;

    public void Put(int number, in Message m)
    {
        Put(number); Put((byte)m.Kind);
        if (m.Kind == MessageKind.Result) { Put(m.ActionId); Put((byte)m.Hits); Put(m.Damage); return; }
        if (m.Kind == MessageKind.WorldChange) { Put(m.Change!); return; }
        if (m.Kind == MessageKind.PlacePart) { Put(m.Part!); return; }
        Put((byte)m.Gain); Put(m.Value);
        var at = Length++; _room[at] = (byte)Encoding.UTF8.GetBytes(m.What ?? "", _room.Slice(Length, 60)); Length += _room[at];
    }

    /// <summary>At most four pieces or one change to the ground, so it always fits. Centimetres and 1/64 metres fit in two bytes, because a place is 256 m wide.</summary>
    public void Put(PlaceChange c)
    {
        Put((byte)c.Place); Put((byte)c.Pieces.Length); Put((byte)c.Ground.Length);
        foreach (var (id, p) in c.Pieces) { Put(checked((ushort)id)); Put((byte)p.Kind); Put((byte)((int)p.State << 4 | p.Turn)); PutShort(p.X); PutShort(p.Y); PutShort(p.Z); }
        foreach (var g in c.Ground) { Put((byte)g.Kind); PutShort(g.X); PutShort(g.Y); PutShort(g.Z); PutShort(g.ToX); PutShort(g.ToY); PutShort(g.ToZ); PutShort(g.Radius); }
    }
    private void Put(PlacePart p)
    {
        Put((byte)p.Place); Put(checked((ushort)p.Part)); Put(checked((ushort)p.Parts)); Put((ushort)p.Bytes.Length);
        p.Bytes.Span.CopyTo(Rest); Length += p.Bytes.Length;
    }
    private void PutShort(int value) => Put(checked((short)value));
}

/// <summary>Reads them back. A packet that is too short sets <see cref="Bad"/> and reads as zeros.</summary>
public ref struct PacketReader(ReadOnlySpan<byte> packet)
{
    private ReadOnlySpan<byte> _rest = packet;
    public bool Bad { get; private set; }
    public readonly int Left => _rest.Length;

    public T Get<T>() where T : unmanaged
    {
        var size = Unsafe.SizeOf<T>();
        if (_rest.Length < size) { Bad = true; return default; }
        var value = MemoryMarshal.Read<T>(_rest); _rest = _rest[size..];
        return value;
    }

    public Message GetMessage(out int number)
    {
        number = Get<int>(); var kind = (MessageKind)Get<byte>();
        if (kind == MessageKind.Result) return new Message(kind, Get<int>(), Get<byte>(), Get<float>(), 0, 0, null);
        if (kind == MessageKind.WorldChange) return Message.Of(GetChange());
        if (kind == MessageKind.PlacePart) return Message.Of(GetPart());
        if (kind != MessageKind.Gain) Bad = true;
        var gain = (GainKind)Get<byte>(); var value = Get<int>(); int length = Get<byte>();
        if (length > _rest.Length) { Bad = true; return default; }
        var what = length == 0 ? null : Encoding.UTF8.GetString(_rest[..length]); _rest = _rest[length..];
        return new Message(kind, 0, 0, 0, gain, value, what);
    }

    private PlacePart GetPart()
    {
        int place = Get<byte>(), part = Get<ushort>(), parts = Get<ushort>(), length = Get<ushort>();
        if (length > _rest.Length) { Bad = true; length = 0; }
        var bytes = _rest[..length].ToArray(); _rest = _rest[length..];
        return new PlacePart(place, part, parts, bytes);
    }

    public PlaceChange GetChange()
    {
        int place = Get<byte>(), pieces = Get<byte>(), ground = Get<byte>();
        if (pieces * 10 + ground * 15 > _rest.Length) { Bad = true; return new PlaceChange(place, [], []); }
        var change = new PlaceChange(place, new PieceChange[pieces], new GroundChange[ground]);
        for (var i = 0; i < pieces; i++)
        {
            int id = Get<ushort>(); var kind = (PieceKind)Get<byte>(); int state = Get<byte>();
            change.Pieces[i] = new PieceChange(id, new Piece(kind, (PieceState)(state >> 4), Get<short>(), Get<short>(), Get<short>(), (byte)(state & 15)));
        }
        for (var i = 0; i < ground; i++) change.Ground[i] = new GroundChange((GroundKind)Get<byte>(), Get<short>(), Get<short>(), Get<short>(), Get<short>(), Get<short>(), Get<short>(), Get<short>());
        return change;
    }
}
