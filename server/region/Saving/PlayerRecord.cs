using Soulbound.Rules;

namespace Soulbound.Regions.Saving;

/// <summary>Everything a region knows about one player, as bytes: their life, their Will and where they stand. This is what is saved and what crosses a border. Not safe to use from two threads.</summary>
public sealed class PlayerRecord
{
    private readonly MemoryStream _room = new();
    private readonly BinaryWriter _writer;

    public PlayerRecord() => _writer = new BinaryWriter(_room);

    /// <param name="update">The first update that hasn't been played yet.</param>
    public byte[] Write(Player p, int update)
    {
        _room.SetLength(0); var w = _writer;
        w.Write(p.X); w.Write(p.Z); w.Write(p.MoveX); w.Write(p.MoveZ); w.Write(p.Will); w.Write(p.Falls); w.Write(p.Deaths); w.Write(p.Actions); w.Write(p.LastAction); w.Write(p.MaySkip); w.Write(p.Crossings);
        w.Write(update - p.ActedAt);   // every region counts its own updates
        SavedLife.Write(p.Life, w); w.Flush();
        return _room.ToArray();
    }

    /// <param name="update">The update the player comes in with.</param>
    public void Read(ContentSet content, byte[] record, Player p, int update)
    {
        using var r = new BinaryReader(new MemoryStream(record));
        p.X = r.ReadSingle(); p.Z = r.ReadSingle(); p.MoveX = r.ReadSingle(); p.MoveZ = r.ReadSingle(); p.Will = r.ReadDouble(); p.Falls = r.ReadInt32(); p.Deaths = r.ReadInt32(); p.Actions = r.ReadInt32(); p.LastAction = r.ReadInt32(); p.MaySkip = r.ReadBoolean(); p.Crossings = r.ReadInt32();
        p.ActedAt = update - r.ReadInt32();
        p.Life = SavedLife.Read(content, r);
        if (r.BaseStream.Position != record.Length) throw new InvalidDataException($"player {p.Id}'s record has {record.Length - r.BaseStream.Position} bytes too many");
    }
}
