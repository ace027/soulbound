using System.Security.Cryptography;
using System.Text;

namespace Soulbound.Rules;

/// <summary>
/// Everything one save holds: the soul (<see cref="SavedSoul"/>), the life it is living (<see cref="SavedLife"/>, the same bytes a region server keeps), and named parts the game adds about the place, the fight and the dice.
/// A server that takes over a save needs only the first two; the parts belong to a world played alone.
/// </summary>
public sealed class SavedGame
{
    /// <summary>Raise this with any change an older version of the game must not touch, a new part included, because it would write the save again without it.</summary>
    public const ushort Format = 14;   // 2 came with the last killer in the soul, 3 with things to carry, 4 with status effects and drinks, 5 with the people a life has met, 6 with stamina and hiding, 7 with reputation, legacy and karma from deeds, 8 with gathering, crafting and food, 9 with quests, 10 with beasts, 11 with wrongs to make right and the dead, 12 with those who take their places and bounty patrols, 14 with a world for every life
    /// <summary>The version of the running play: the fight, the dungeon, and where everyone in the game's world is. They point to the same creatures, so they are saved as one part. Raise it when any of them saves something new, and read that only <c>if (k.Since(...))</c>.</summary>
    public const byte PlayFormat = 38;   // 2 added arrows, what a swing is worth, and what lies on the ground, 3 status effects, healing and the belt, 4 stamina and falls, 5 the dice critical hits fall by, 6 the dangers of the land, 7 deep water, 8 who in the fight serves a faction, was struck or gave up, 9 what ended a life when no creature did, 10 gathering, work and potion effects, 11 quests, those who come along, and raids, 12 what companions are doing, 13 people of the town in a fight, and those who come for a bounty, 14 traps, 15 a hand in something that isn't theirs, 16 the marks of spells and what reactions leave on the ground, 17 a trail being laid, and spells that go through or burst, 18 what general skills are doing, 19 weaves in items and the work of setting them, 20 what the senses have counted, 21 how the birthright grows, 22 a rune being carved, 23 what Battle Will does right now, 24 what was found, read and met on the way, 25 what more birthrights count, 26 a spell on a technique that is on its way, 27 a heavy attack, 28 what those of weaving do, 29 trades, requests and words in a fight, 30 what golems are doing, 31 what the birthrights of the senses have noticed, 32 when an oath last held something back, 33 what the deeds of forms need, 34 what the techniques of the catalog are doing, 35 what skills of the race count in a fight, 36 a wound being treated, bolts in traps, and what a dish lends, 37 hiding, pools and spells sent back by them
    private const int HashBytes = 32;
    private static readonly byte[] Magic = "SOULBOUND"u8.ToArray();

    public DateTime SavedAtUtc { get; set; }
    public required SoulRecord Soul { get; init; }
    /// <summary>The life being lived, or the one that has just ended while its soul is in the Drift. Null before the first birth.</summary>
    public LifeState? Life { get; init; }
    public Dictionary<string, byte[]> Parts { get; init; } = [];

    /// <summary>What the life did to the towns of its world. It has a part of its own, so that a life from before there were any needs nothing.</summary>
    private const string TownsPart = "towns";
    /// <summary>When the life last did what the people of those towns asked for.</summary>
    private const string ErrandsPart = "errands";
    /// <summary>The raids on those towns: the last one of each, and the one that is on.</summary>
    private const string RaidsPart = "raids";
    /// <summary>What the life took on from the bounty boards.</summary>
    private const string BountiesPart = "bounties";

    public byte[] Write(ContentSet c)
    {
        using var room = new MemoryStream(); using var w = new BinaryWriter(room);
        w.Write(Magic); w.Write(Format); w.Write(SavedAtUtc.Ticks);
        Part(w, SavedSoul.Write(c, Soul)); w.Write(Life is not null); if (Life is not null) Part(w, LifeBytes(Life));
        var parts = new Dictionary<string, byte[]>(Parts); parts.Remove(TownsPart); parts.Remove(ErrandsPart); parts.Remove(RaidsPart); parts.Remove(BountiesPart); if (Life is { Towns.Bounties.Count: > 0 }) parts[BountiesPart] = Keeper.Save(c, PlayFormat, Life.Towns.KeepBounties); if (Life is { } l && (l.Towns.Raided.Count > 0 || l.Quests.Raid is { } raid && raid.Town != People.TownHome)) parts[RaidsPart] = Keeper.Save(c, PlayFormat, k => l.Towns.KeepRaids(k, l)); if (Life is { Towns.Done.Count: > 0 }) parts[ErrandsPart] = Keeper.Save(c, PlayFormat, Life.Towns.KeepDone); if (Life is { Towns.Empty: false }) parts[TownsPart] = Keeper.Save(c, PlayFormat, Life.Towns.Keep);
        w.Write(parts.Count); foreach (var (name, bytes) in parts.OrderBy(p => p.Key, StringComparer.Ordinal)) { w.Write(name); Part(w, bytes); }
        w.Flush(); w.Write(SHA256.HashData(room.GetBuffer().AsSpan(0, (int)room.Length))); w.Flush();
        return room.ToArray();
    }

    /// <summary>Read a save. Throws <see cref="InvalidDataException"/> if it is damaged, <see cref="NewerSaveException"/> if a newer game made it, and <see cref="UnknownContentException"/> if the game's data has lost something it names.</summary>
    public static SavedGame Read(ContentSet c, byte[] saved)
    {
        // Whole first, then what made it: a damaged version number must not pass for a newer one.
        if (saved.Length < Magic.Length + 2 + HashBytes || !saved.AsSpan(0, Magic.Length).SequenceEqual(Magic)) throw new InvalidDataException("this is no saved soul");
        if (!SHA256.HashData(saved.AsSpan(0, saved.Length - HashBytes)).AsSpan().SequenceEqual(saved.AsSpan(saved.Length - HashBytes))) throw new InvalidDataException("the saved soul is damaged");
        using var room = new MemoryStream(saved, 0, saved.Length - HashBytes); using var r = new BinaryReader(room); room.Position = Magic.Length;
        if (r.ReadUInt16() > Format) throw new NewerSaveException();
        try
        {
            var at = new DateTime(r.ReadInt64(), DateTimeKind.Utc); var soul = SavedSoul.Read(c, Part(r)); var life = r.ReadBoolean() ? LifeFrom(c, Part(r)) : null;
            var parts = new Dictionary<string, byte[]>(); for (var n = r.ReadInt32(); n > 0; n--) { var name = r.ReadString(); parts[name] = Part(r); if (parts[name] is [var made, ..] && made > Newest(name)) throw new NewerSaveException(); }
            if (life is not null && parts.TryGetValue(TownsPart, out var towns)) Keeper.Load(c, towns, PlayFormat, life.Towns.Keep);
            if (life is not null && parts.TryGetValue(ErrandsPart, out var errands)) Keeper.Load(c, errands, PlayFormat, life.Towns.KeepDone);
            if (life is not null && parts.TryGetValue(RaidsPart, out var raids)) Keeper.Load(c, raids, PlayFormat, k => life.Towns.KeepRaids(k, life));
            if (life is not null && parts.TryGetValue(BountiesPart, out var bounties)) Keeper.Load(c, bounties, PlayFormat, life.Towns.KeepBounties);
            Known(c, soul, life); life?.BelongTo(soul);
            return new SavedGame { SavedAtUtc = at, Soul = soul, Life = life, Parts = parts };
        }
        catch (Exception e) when (e is EndOfStreamException or ArgumentException or FormatException or DecoderFallbackException) { throw new InvalidDataException("the saved soul makes no sense", e); }
    }

    private static byte[] LifeBytes(LifeState l) { using var room = new MemoryStream(); using var w = new BinaryWriter(room); SavedLife.Write(l, w); w.Flush(); return room.ToArray(); }
    /// <summary>A life alone, as <see cref="SavedLife"/> wrote it. It throws like <see cref="Read"/>.</summary>
    public static LifeState LifeFrom(ContentSet c, byte[] bytes)
    {
        if (bytes[0] > SavedLife.Format) throw new NewerSaveException();
        using var r = new BinaryReader(new MemoryStream(bytes)); r.ReadByte(); if (r.ReadString() is var race && !c.Races.ContainsKey(race)) throw new UnknownContentException(race);
        r.BaseStream.Position = 0; return SavedLife.Read(c, r);
    }

    /// <summary>A soul that names things the game no longer has would fail later, in the middle of play. Better to say so now.</summary>
    public static void Known(ContentSet c, SoulRecord soul, LifeState? life)
    {
        void Has(bool known, string id) { if (!known) throw new UnknownContentException(id); }
        foreach (var id in soul.PendingEchoes) Has(c.Skills.ContainsKey(id), id);
        if (soul.PendingBirthright is { } echo) Has(c.Birthrights.ContainsKey(echo), echo); if (soul.PendingTitle is { } title) Has(c.Titles.ContainsKey(title), title); foreach (var id in soul.Story.Kept) Has(c.RaceSkills.ById.ContainsKey(id), id);
        if (life is null) return;
        Has(Areas.Knows(c, life.CurrentRegion), life.CurrentRegion);
        foreach (var form in life.FormsTaken.Append(life.FormId)) Has(form == life.Race.Id || life.Race.Forms.Exists(f => f.Id == form), form);
        foreach (var id in life.Skills.Keys.Concat(life.Growth.UsedUp.Keys).Concat(life.Growth.UsedUp.Values.Select(u => u.Into)).Concat(life.Growth.Finishers.Keys).Concat(life.Growth.Asleep).Concat(life.Will.Trying is { } t ? [t] : [])) Has(c.Skills.ContainsKey(id), id); if (life.Learning is { } spell) Has(c.Skills.ContainsKey(spell), spell);
        foreach (var g in life.Belongings?.All ?? []) { Has(c.Gear.ContainsKey(g.Kind), g.Kind); Has(c.Materials.ContainsKey(g.Material), g.Material); Has(c.Config.Spec.Items.Quality.ContainsKey(g.Quality), g.Quality); g.In?.Known(c); }
        foreach (var id in life.Belongings?.Goods.Keys ?? Enumerable.Empty<string>()) Has(c.Materials.ContainsKey(id), id);
        foreach (var id in life.Begun.Keys) Has(c.Recipes.ContainsKey(id), id);
        foreach (var id in life.People.Keys.Concat(life.Dead.Keys.Select(Losses.Post)).Concat(life.Wrongs.Select(w => w.Person)).Concat(life.Quests.Held.Select(q => q.For).OfType<string>())) Has(c.People.ById.ContainsKey(id), id);
        foreach (var id in life.Quests.Held.Select(q => q.Id).Concat(life.Quests.Board)) Has(Quests.Find(life, id) is not null, id);
        if (life.Lesson is { } lesson) Has(c.Skills.ContainsKey(lesson.Skill), lesson.Skill); foreach (var id in life.Quests.Raid?.Foes ?? []) Has(c.Creatures.ContainsKey(id), id);
        foreach (var id in life.Standings.Keys.Concat(life.Patrol is { } hunt ? [hunt.Faction] : Array.Empty<string>())) Has(c.Factions.ById.ContainsKey(id), id);
        if (life.Birthright is { } born) Has(c.Birthrights.ContainsKey(born.Id), born.Id); foreach (var id in life.Titles.Concat(life.TitlesEarned)) Has(c.Titles.ContainsKey(id), id);
    }

    /// <summary>Every part begins with its version. The two draws have their own.</summary>
    private static byte Newest(string part) => part is "draw" or "first" ? SavedDraw.Format : PlayFormat;

    private static void Part(BinaryWriter w, byte[] bytes) { w.Write(bytes.Length); w.Write(bytes); }
    private static byte[] Part(BinaryReader r) { var n = r.ReadInt32(); var bytes = n >= 0 ? r.ReadBytes(n) : []; return bytes.Length == n ? bytes : throw new InvalidDataException("the saved soul is cut short"); }
}
