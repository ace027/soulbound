using System.Numerics;
using Soulbound.Accounts;
using Soulbound.World;

namespace Soulbound.Played;

/// <summary>
/// What is kept of a region while no server runs it: which creatures are away and for how long, and which snares the raiders have lost. Its hour, moon and weather follow from its age, so nothing has to be kept of them. What was taken of the things that are there once is kept beside this, see <see cref="HeldWorld.Finds"/>.
/// All of it goes on in real time. Creatures that aren't away are at home and well when the region wakes.
/// </summary>
internal static class Worlds
{
    /// <summary>Raise this when the layout changes, and keep reading the older ones.</summary>
    private const byte Format = 8;   // 2 added the names of beasts, 3 the raids, 4 the dead, 5 the dungeon, 6 the wild groups, 7 the dens of a whole world, 8 who of the great ones has paid lately
    /// <summary>A creature or a snare is known by its place on the map, so that a map with others in it doesn't mix them up.</summary>
    private const float SamePlace = 0.5f;

    public static byte[] Write(PlayedRegion region, DateTime now)
    {
        var room = new MemoryStream(); using var w = new BinaryWriter(room); w.Write(Format); w.Write(now.Ticks);
        var away = region.Beasts.Where(b => b.Mind.BackIn is not null && !b.Dwells).ToList(); w.Write(away.Count);
        foreach (var b in away) { w.Write(b.Kind.Id); w.Write(b.Mind.Home.X); w.Write(b.Mind.Home.Z); w.Write(b.Mood == Mood.Gone); w.Write(b.Mind.BackIn!.Value); }
        var lost = region.Snares.Lost().ToList(); w.Write(lost.Count);
        foreach (var s in lost) { w.Write(s.At.X); w.Write(s.At.Y); w.Write(s.BackIn); w.Write(s.Due); w.Write((byte)s.Up); }
        // Players know their friends by name.
        w.Write(region.Names); var named = region.Beasts.Where(b => b.Foe.Who is not null && b.Mind.BackIn is null).ToList(); w.Write(named.Count);
        foreach (var b in named) { w.Write(b.Kind.Id); w.Write(b.Mind.Home.X); w.Write(b.Mind.Home.Z); w.Write(b.Foe.Who!); }
        region.Raids.Write(w); region.Assaults.Write(w); region.Depths.Write(w); var wild = region.Wilds?.Kept() ?? []; w.Write(wild.Length); w.Write(wild); region.Snares.WriteCamps(w); if (region.Hollows is { } dens) dens.Write(w); else { w.Write(0); w.Write(0); } region.Lairs.Write(w); w.Flush(); return room.ToArray();
    }

    /// <summary>The region goes on from there, as if it had never stopped.</summary>
    public static void Read(PlayedRegion region, byte[] saved, DateTime now)
    {
        using var r = new BinaryReader(new MemoryStream(saved)); var format = r.ReadByte(); if (format > Format) throw new Rules.NewerSaveException(); var passed = Math.Max(0, (now - new DateTime(r.ReadInt64(), DateTimeKind.Utc)).TotalSeconds);
        for (var n = r.ReadInt32(); n > 0; n--)
        {
            var kind = r.ReadString(); var home = new Vector2(r.ReadSingle(), r.ReadSingle()); var gone = r.ReadBoolean(); var left = r.ReadDouble() - passed;
            if (left > 0) region.Beasts.Find(b => b.Kind.Id == kind && Vector2.Distance(b.Mind.Home.Down(), home) < SamePlace)?.Mind.Miss(gone, left);
        }
        // After the creatures, because raiders who are back by now have laid their snares again.
        for (var n = r.ReadInt32(); n > 0; n--) { var at = new Vector2(r.ReadSingle(), r.ReadSingle()); var (left, due, up) = (r.ReadDouble() - passed, r.ReadBoolean(), r.ReadByte()); region.Snares.Miss(at, SamePlace, left, due, up); }
        if (format < 2) return; region.Names += r.ReadInt64();   // whoever stands up anew must not get a name from before
        for (var n = r.ReadInt32(); n > 0; n--) { var kind = r.ReadString(); var home = new Vector2(r.ReadSingle(), r.ReadSingle()); var who = r.ReadString(); if (region.Beasts.Find(b => b.Kind.Id == kind && Vector2.Distance(b.Mind.Home.Down(), home) < SamePlace) is { } b) b.Foe.Who = who; }
        if (format >= 3) region.Raids.Read(r); if (format >= 4) region.Assaults.Read(r); if (format >= 5) region.Depths.Read(r); 
        if (format < 6) return; var wild = r.ReadBytes(r.ReadInt32()); if (wild.Length > 0) region.Wilds?.Wake(wild); region.Snares.ReadCamps(r, passed); if (format >= 7) Hollows.Read(r, region.Hollows, region); if (format >= 8) region.Lairs.Read(r);
    }
}
