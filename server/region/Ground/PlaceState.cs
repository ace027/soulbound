using System.IO.Compression;
using System.Runtime.InteropServices;
using Soulbound.WorldChanges;

namespace Soulbound.Regions.Ground;

/// <summary>
/// One place as it is after a number of changes: every piece and every bit of ground that isn't as it was built. Its size depends on how much of the place looks different,
/// not on how often it changed. It is what is saved now and then, and what players who arrive are sent.
/// </summary>
/// <param name="Changes">How many changes it holds.</param>
/// <param name="Bytes">Compressed.</param>
public sealed record PlaceState(int Place, int Changes, byte[] Bytes)
{
    public const ulong EmptyTrail = 14695981039346656037;
    private const int ChunkBytes = WorldChanges.Ground.ChunkSamples * WorldChanges.Ground.ChunkSamples * WorldChanges.Ground.ChunkSamples;

    /// <summary>The check number of a place's changes after one more.</summary>
    public static ulong Follow(ulong trail, PlaceChange change)
    {
        Span<byte> room = stackalloc byte[Packets.MostMessageBytes]; var w = new PacketWriter(room); w.Put(change);
        foreach (var b in room[..w.Length]) trail = (trail ^ b) * 1099511628211;
        return trail;
    }

    public static PlaceState Of(Place place)
    {
        var world = place.World; var raw = new MemoryStream(1 << 16); using var w = new BinaryWriter(raw);
        w.Write(place.Changes); w.Write(place.Trail);
        var pieces = world.Pieces; var town = world.Town.Pieces; var changed = new List<int>();
        for (var id = 0; id < pieces.Length; id++) if (pieces[id] != (id < town.Count ? town[id] : default)) changed.Add(id);
        w.Write((ushort)changed.Count);
        foreach (var id in changed) { var p = pieces[id]; w.Write((ushort)id); w.Write((byte)p.Kind); w.Write((byte)((int)p.State << 4 | p.Turn)); w.Write((short)p.X); w.Write((short)p.Y); w.Write((short)p.Z); }
        // The ground is written as its difference from flat ground, and each sample as its difference from the one before, so that most bytes are 0.
        w.Write((ushort)world.Ground.Changed.Count); Span<byte> room = stackalloc byte[ChunkBytes];
        foreach (var key in world.Ground.Changed)
        {
            w.Write((sbyte)key.X); w.Write((sbyte)key.Y); w.Write((sbyte)key.Z); var samples = world.Ground.Samples(key); var before = 0;
            for (var i = 0; i < ChunkBytes; i++) { var now = samples[i] - WorldChanges.Ground.FlatSample(key, i); room[i] = (byte)(now - before); before = now; }
            w.Write(room);
        }
        w.Write(MemoryMarshal.AsBytes(world.Ground.Look)); w.Flush();
        var packed = new MemoryStream();
        using (var zip = new DeflateStream(packed, CompressionLevel.Fastest)) zip.Write(raw.GetBuffer(), 0, (int)raw.Length);
        return new PlaceState(place.Number, place.Changes, packed.ToArray());
    }

    /// <summary>Only how many changes it holds and their check number.</summary>
    public static (int Changes, ulong Trail) ReadHead(byte[] bytes)
    {
        using var r = new BinaryReader(new DeflateStream(new MemoryStream(bytes), CompressionMode.Decompress));
        return (r.ReadInt32(), r.ReadUInt64());
    }

    /// <param name="town">The place as it was built.</param>
    public static (World World, int Changes, ulong Trail) Read(byte[] bytes, Town town)
    {
        using var r = new BinaryReader(new DeflateStream(new MemoryStream(bytes), CompressionMode.Decompress));
        var changes = r.ReadInt32(); var trail = r.ReadUInt64();
        var pieces = new PieceChange[r.ReadUInt16()];
        for (var i = 0; i < pieces.Length; i++)
        {
            int id = r.ReadUInt16(); var kind = (PieceKind)r.ReadByte(); int state = r.ReadByte();
            pieces[i] = new PieceChange(id, new Piece(kind, (PieceState)(state >> 4), r.ReadInt16(), r.ReadInt16(), r.ReadInt16(), (byte)(state & 15)));
        }
        var chunks = new (ChunkKey, sbyte[])[r.ReadUInt16()];
        for (var c = 0; c < chunks.Length; c++)
        {
            var key = new ChunkKey(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()); var samples = new sbyte[ChunkBytes]; r.BaseStream.ReadExactly(MemoryMarshal.AsBytes(samples.AsSpan())); var now = 0;
            for (var i = 0; i < ChunkBytes; i++) { now += samples[i]; samples[i] = (sbyte)(now + WorldChanges.Ground.FlatSample(key, i)); }
            chunks[c] = (key, samples);
        }
        var look = new sbyte[WorldChanges.Ground.LookSize * WorldChanges.Ground.LookSize]; r.BaseStream.ReadExactly(MemoryMarshal.AsBytes(look.AsSpan()));
        if (r.BaseStream.ReadByte() != -1) throw new InvalidDataException("a saved place is longer than it should be");
        var world = new World(town); world.Apply(new WorldUpdate(0, pieces, [], [], [])); world.Ground.Load(chunks, look);
        return (world, changes, trail);
    }
}

/// <summary>What is saved of a place: how it was at some moment, and every change since then.</summary>
/// <param name="State">Null if it was never saved whole. Then the changes start with the first.</param>
public sealed record SavedPlace(int Place, byte[]? State, IReadOnlyList<PlaceChange> Since)
{
    public (World World, int Changes, ulong Trail) Restore(Town town)
    {
        var (world, changes, trail) = State is null ? (new World(town), 0, PlaceState.EmptyTrail) : PlaceState.Read(State, town);
        foreach (var c in Since)
        {
            if (c.Number != ++changes) throw new InvalidDataException($"place {Place}: change {changes} is missing");
            world.Apply(new WorldUpdate(0, c.Pieces, c.Ground, [], [])); trail = PlaceState.Follow(trail, c);
        }
        return (world, changes, trail);
    }

    /// <summary>The check number after each change that is saved one by one, and before the first of them. For a test that compares them with what players were shown.</summary>
    public (int First, string[] Trails) Trails()
    {
        var (first, trail) = State is null ? (0, PlaceState.EmptyTrail) : PlaceState.ReadHead(State);
        return (first, [trail.ToString("x16"), .. Since.Select(c => (trail = PlaceState.Follow(trail, c)).ToString("x16"))]);
    }
}
