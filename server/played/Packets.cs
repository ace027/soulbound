using System.Numerics;

namespace Soulbound.Played;

// The test's own packet format. The player's game sends Hello until it hears Welcome, then Play at least 20 times a second. The server answers with State after every update.
// State holds everything in sight as it is, so a lost one costs nothing. What happened only once comes as an Event, which is numbered and sent again until the player's game says it has it.
public enum PacketKind : byte { Hello = 1, Play, Bye, Welcome, State }

/// <summary>A creature as players see it.</summary>
public readonly record struct BeastView(byte Number, byte Turn, Mood Mood, Vector2 At, Vector2 Velocity, float Yaw, float Health, sbyte Target, byte Move = 0, double BlowAt = 0, Vector2 MarkAt = default, float MarkYaw = 0)
{
    public bool Marked => Mood is Mood.WindUp or Mood.Strike;
    public static BeastView Of(Beast b)
    {
        var view = new BeastView((byte)b.Number, (byte)b.Turn, b.Mood, b.At, b.Velocity, b.Yaw, (float)b.Foe.Hp, (sbyte)(b.Target?.Number ?? -1));
        return view.Marked ? view with { Move = (byte)b.MoveIndex, BlowAt = b.BlowAt, MarkAt = b.MarkAt, MarkYaw = b.MarkYaw } : view;
    }
}

/// <summary>A player as the other one sees them.</summary>
public readonly record struct FighterView(byte Number, string Name, string Race, byte Stage, byte Level, Doing Doing, byte Step, double Since, Vector2 At, Vector2 Velocity, float Yaw, float Lift, float Health, float MostHealth, bool Sneaking, bool Adrift)
{
    public static FighterView Of(Fighter f) => new((byte)f.Number, f.Name, f.Life.Race.Id, (byte)f.Life.Stage, (byte)f.Life.LifeLevel, f.Doing, (byte)f.Step, f.DoingSince, f.At, f.Velocity, f.Yaw, f.Lift(f.Known), (float)f.Life.Hp, (float)Rules.LifeEngine.Derive(f.Life).MaxHp, f.Fight.Sneaking, f.Adrift);
}

/// <summary>The world after an update, the same for everyone.</summary>
public sealed record Sight(int Update, FighterView[] Fighters, BeastView[] Beasts)
{
    public double At => Update * PlayedRegion.Seconds;
    public static Sight Of(PlayedRegion r) => new(r.Steps, [.. r.Fighters.Where(f => f.Here).Select(FighterView.Of)], [.. r.Beasts.Select(BeastView.Of)]);
    public bool Same(Sight o) => Update == o.Update && Fighters.SequenceEqual(o.Fighters) && Beasts.SequenceEqual(o.Beasts);
}

/// <summary>What only this player is told in every packet: the last press the server has dealt with, and what their own fight knows.</summary>
/// <param name="Fighting">One bit for each creature of the player's fight.</param>
public readonly record struct Own(int LastInput, float Will, byte Potions, uint Fighting);

public static class Packets
{
    /// <summary>A server and a game of different versions don't play together.</summary>
    public const byte Format = 1;
    /// <summary>The most bytes in one packet, so that no network on the way has to split it.</summary>
    public const int MostBytes = 1200;
    /// <summary>What IPv4 and UDP add to every packet.</summary>
    public const int HeaderBytes = 28;
    public const int LifePartBytes = 400;
    private const int MostPresses = 32;

    private static byte[] Make(PacketKind kind, Action<BinaryWriter> what) { var room = new MemoryStream(256); using var w = new BinaryWriter(room); w.Write((byte)kind); what(w); return room.ToArray(); }

    /// <summary>Read a packet that may be damaged or made up. False if it makes no sense.</summary>
    public static bool Read(ReadOnlyMemory<byte> packet, Action<PacketKind, BinaryReader> what)
    {
        if (packet.Length is 0 or > MostBytes) return false;
        try { using var r = new BinaryReader(new MemoryStream(packet.ToArray())); what((PacketKind)r.ReadByte(), r); return true; }
        catch (Exception e) when (e is IOException or FormatException or ArgumentException or OverflowException) { return false; }
    }

    // ---- from a player ----------------------------------------------------------------

    /// <param name="ticket">Chosen by the player's game and kept to itself. Whoever has it can take the body back after losing the connection.</param>
    public static byte[] Hello(ulong ticket, string name, string race) => Make(PacketKind.Hello, w => { w.Write(Format); w.Write(ticket); w.Write(name); w.Write(race); });
    public static byte[] Bye(uint key) => Make(PacketKind.Bye, w => w.Write(key));

    public static byte[] Play(uint key, uint number, int lastEvent, int moved, Spot now, IReadOnlyList<Input> presses) => Make(PacketKind.Play, w =>
    {
        w.Write(key); w.Write(number); w.Write(lastEvent); w.Write(moved); w.Write(now.At); Put(w, now.Place); w.Write(now.Yaw); var n = Math.Min(MostPresses, presses.Count); w.Write((byte)n);
        for (var i = 0; i < n; i++) { var p = presses[i]; w.Write(p.Number); w.Write((byte)p.What); w.Write(p.At); w.Write(p.Other); if (p.What == Press.Skill) w.Write(p.Skill); }
    });
    public static (uint Number, int LastEvent, int Moved, Spot Now, Input[] Presses) ReadPlay(BinaryReader r)
    {
        var number = r.ReadUInt32(); var last = r.ReadInt32(); var moved = r.ReadInt32(); var now = new Spot(r.ReadDouble(), Pair(r), r.ReadSingle()); int n = r.ReadByte(); if (n > MostPresses) throw new FormatException();
        var presses = new Input[n];
        for (var i = 0; i < n; i++) { var p = new Input(r.ReadInt32(), (Press)r.ReadByte(), r.ReadDouble(), r.ReadByte()); presses[i] = p.What == Press.Skill ? p with { Skill = r.ReadString() } : p; }
        return (number, last, moved, now, presses);
    }

    // ---- from the server ------------------------------------------------------------------

    public static byte[] Welcome(uint key, byte you) => Make(PacketKind.Welcome, w => { w.Write(key); w.Write(you); });

    /// <param name="events">The events that wait, oldest first, already as bytes. As many as fit go along.</param>
    public static byte[] State(uint key, Sight s, Own own, IEnumerable<byte[]> events, out List<int> sent)
    {
        var put = new List<int>();
        var packet = Make(PacketKind.State, w =>
        {
            w.Write(key); w.Write(s.Update); w.Write(own.LastInput); w.Write(own.Will); w.Write(own.Potions); w.Write(own.Fighting);
            w.Write((byte)s.Fighters.Length); foreach (var f in s.Fighters) Put(w, f);
            w.Write((byte)s.Beasts.Length); foreach (var b in s.Beasts) Put(w, b);
            var i = 0; foreach (var e in events) { if (w.BaseStream.Length + e.Length <= MostBytes) { w.Write(e); put.Add(i); } i++; }   // a blow still fits beside a part of a life
        });
        sent = put; return packet;
    }
    public static (Sight Sight, Own Own, List<(int Number, Event Event)> Events) ReadState(BinaryReader r)
    {
        var update = r.ReadInt32(); var own = new Own(r.ReadInt32(), r.ReadSingle(), r.ReadByte(), r.ReadUInt32());
        var fighters = new FighterView[r.ReadByte()]; for (var i = 0; i < fighters.Length; i++) fighters[i] = ReadFighter(r);
        var beasts = new BeastView[r.ReadByte()]; for (var i = 0; i < beasts.Length; i++) beasts[i] = ReadBeast(r);
        var events = new List<(int, Event)>(); while (r.BaseStream.Position < r.BaseStream.Length) events.Add(ReadEvent(r));
        return (new Sight(update, fighters, beasts), own, events);
    }

    /// <summary>An event with its number.</summary>
    public static byte[] Bytes(int number, Event e)
    {
        var room = new MemoryStream(32); using var w = new BinaryWriter(room);
        w.Write(number); w.Write((byte)e.Kind); w.Write(e.Who); w.Write(e.A); w.Write(e.B); w.Write(e.C); w.Write(e.Text); w.Write((ushort)e.Bytes.Length); w.Write(e.Bytes.Span);
        return room.ToArray();
    }
    private static (int, Event) ReadEvent(BinaryReader r)
    {
        var number = r.ReadInt32(); var e = new Event((EventKind)r.ReadByte(), r.ReadInt32(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadString()); int n = r.ReadUInt16(); var bytes = r.ReadBytes(n); if (bytes.Length < n) throw new EndOfStreamException();
        return (number, e with { Bytes = bytes });
    }

    private static void Put(BinaryWriter w, Vector2 v) { w.Write(v.X); w.Write(v.Y); }
    private static Vector2 Pair(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle());

    private static void Put(BinaryWriter w, BeastView b)
    {
        w.Write(b.Number); w.Write(b.Turn); w.Write((byte)b.Mood); Put(w, b.At); Put(w, b.Velocity); w.Write(b.Yaw); w.Write(b.Health); w.Write(b.Target);
        if (b.Marked) { w.Write(b.Move); w.Write(b.BlowAt); Put(w, b.MarkAt); w.Write(b.MarkYaw); }
    }
    private static BeastView ReadBeast(BinaryReader r)
    {
        var b = new BeastView(r.ReadByte(), r.ReadByte(), (Mood)r.ReadByte(), Pair(r), Pair(r), r.ReadSingle(), r.ReadSingle(), r.ReadSByte());
        return b.Marked ? b with { Move = r.ReadByte(), BlowAt = r.ReadDouble(), MarkAt = Pair(r), MarkYaw = r.ReadSingle() } : b;
    }

    private static void Put(BinaryWriter w, FighterView f)
    {
        w.Write(f.Number); w.Write(f.Name); w.Write(f.Race); w.Write(f.Stage); w.Write(f.Level); w.Write((byte)f.Doing); w.Write(f.Step); w.Write(f.Since); Put(w, f.At); Put(w, f.Velocity); w.Write(f.Yaw); w.Write(f.Lift); w.Write(f.Health); w.Write(f.MostHealth); w.Write(f.Sneaking); w.Write(f.Adrift);
    }
    private static FighterView ReadFighter(BinaryReader r) => new(r.ReadByte(), r.ReadString(), r.ReadString(), r.ReadByte(), r.ReadByte(), (Doing)r.ReadByte(), r.ReadByte(), r.ReadDouble(), Pair(r), Pair(r), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadBoolean(), r.ReadBoolean());
}
