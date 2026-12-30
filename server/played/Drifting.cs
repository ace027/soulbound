using Soulbound.Accounts;
using Soulbound.Rules;

namespace Soulbound.Played;

/// <summary>A life that has ended, as it travels to the player's game: the soul as it was before the Drift counted that life, and the life itself. The game works out from it what the page shows, by the same rules as the server.</summary>
public sealed record Ended(byte[] Soul, byte[] Life, string? KilledBy, string? EndedBy)
{
    internal byte[] Bytes() { var room = new MemoryStream(); using var w = new BinaryWriter(room); w.Write(Soul.Length); w.Write(Soul); w.Write(Life.Length); w.Write(Life); w.Write(KilledBy ?? ""); w.Write(EndedBy ?? ""); w.Flush(); return room.ToArray(); }
    internal static Ended Read(byte[] bytes) { using var r = new BinaryReader(new MemoryStream(bytes)); return new(r.ReadBytes(r.ReadInt32()), r.ReadBytes(r.ReadInt32()), Or(r.ReadString()), Or(r.ReadString())); }
    private static string? Or(string s) => s == "" ? null : s;

    public SoulInTheDrift Enter(ContentSet c) { using var r = new BinaryReader(new MemoryStream(Life)); return new(c, SavedSoul.Read(c, Soul), SavedLife.Read(c, r), KilledBy, EndedBy) { Others = true }; }
}

/// <summary>The next life as it was drawn, before anything is chosen for it. A soul with Wanderer's Soul is shown <see cref="Bodies"/> first, and there is no life yet.</summary>
/// <param name="Dealt">The birthrights to choose from, or null when an echo keeps the last one.</param>
/// <param name="LetGo">The birthright an echo kept that does nothing for the new body, or null: its Essence came back.</param>
/// <param name="Bodies">The races to choose from. Empty once a life is drawn.</param>
public sealed record Drawn(byte[] Life, Dealt? Dealt, string? LetGo, string[] Bodies)
{
    internal byte[] Bytes() { var room = new MemoryStream(); using var w = new BinaryWriter(room); w.Write(Life.Length); w.Write(Life); w.Write(Dealt is not null); Dealt?.Put(w); w.Write(LetGo ?? ""); w.Write((byte)Bodies.Length); foreach (var b in Bodies) w.Write(b); w.Flush(); return room.ToArray(); }
    internal static Drawn Read(byte[] bytes) { using var r = new BinaryReader(new MemoryStream(bytes)); return new(r.ReadBytes(r.ReadInt32()), r.ReadBoolean() ? Played.Dealt.Read(r) : null, r.ReadString() is { Length: > 0 } gone ? gone : null, Names(r)); }
    private static string[] Names(BinaryReader r) { var names = new string[r.ReadByte()]; for (var i = 0; i < names.Length; i++) names[i] = r.ReadString(); return names; }
    public LifeState Next(ContentSet c) { using var r = new BinaryReader(new MemoryStream(Life)); return SavedLife.Read(c, r); }
}

/// <summary>
/// A soul between two lives. It has no body in the region, and what its player presses comes here. The dice are the server's and are thrown once: what they gave is written down before the player sees it, so neither leaving nor a server that is killed throws them again.
/// Until then what is kept is the life as it ended, and imprints that were only looked at are forgotten.
/// </summary>
internal sealed class Drifting
{
    private readonly ContentSet _content;
    private readonly SoulInTheDrift _drift;
    private readonly SavedLuck _luck;
    private readonly Ended _ended;
    private LifeState? _next;

    /// <param name="kept">The soul, the life and the body as they were when it ended, and what was drawn if the server was here before.</param>
    public Drifting(ContentSet content, KeptSoul kept, string? killedBy, string? endedBy, ulong luck)
    {
        _content = content; Kept = kept; _luck = new(luck); _ended = new(kept.Soul!, kept.Life!, killedBy, endedBy); _drift = _ended.Enter(content);
        if (kept.Draw is not null) _next = SavedDraw.Again(content, kept.Draw, _drift, _luck, _drift.Life.ClockMinutes);
    }

    /// <summary>What the database has to know. The Drift counts a life once, so the soul stays as it was before until the next life begins.</summary>
    public KeptSoul Kept { get; private set; }
    /// <summary>What the next body is, once it is drawn.</summary>
    public RaceDef? Next => _next?.Race;

    /// <summary>What a game that has just come has to be told.</summary>
    public IEnumerable<Event> Tells() => [.. new Event(EventKind.Over, 0).InParts(_ended.Bytes()), .. Shows()];
    /// <summary>The next life, once it is drawn. Only for a player when <see cref="Kept"/> is safe.</summary>
    public IEnumerable<Event> Shows() => _next is null && _drift.Bodies is null ? [] : new Event(EventKind.Drawn, 0).InParts((_next is null ? new Drawn([], null, null, [.. _drift.Bodies!.Select(b => b.Id)])
        : new Drawn(Host<int>.LifeBytes(_next), _drift.Deal is { } deal ? Dealt.Of(_next.Race, deal) : null, _drift.LetGo, [])).Bytes());

    /// <summary>Start choosing again, for a game that has just come and knows of nothing that was chosen.</summary>
    public Drifting Anew(ulong luck) => new(_content, Kept, _ended.KilledBy, _ended.EndedBy, luck);

    /// <summary>Choose an imprint, or put it back.</summary>
    public void Carry(Input p) { if (_next is null && _drift.Bodies is null) _drift.Toggle(new((ImprintKind)p.Other, p.Skill)); }

    /// <summary>Draw the next body, or take one of those that were drawn. Returns whether there is something new to write down.</summary>
    public bool Draw(string body = "")
    {
        if (_next is not null || _drift.Bodies is { } bodies && !bodies.Any(b => b.Id == body)) return false;
        if (_drift.Bodies is null) { Kept = Kept with { Draw = SavedDraw.Rebirth(_content, _drift, _luck) }; _next = _drift.Draw(_luck, _drift.Life.ClockMinutes); }
        else { Kept = Kept with { Draw = SavedDraw.Chosen(_content, Kept.Draw!, body) }; _next = _drift.Draw(_luck, _drift.Life.ClockMinutes, body); }
        return true;
    }

    /// <summary>The next life begins, with a birthright and the oaths it swears, "omen|open_hand|one_flame:fire", or null if nothing is drawn yet, this birthright wasn't dealt or that is no first weapon.</summary>
    public (SoulRecord Soul, LifeState Life)? BeBorn(Input p)
    {
        var said = p.Skill.Split('|'); if (_next is not { } life || _drift.Deal is { } deal && !deal.Options.Any(o => o.Birthright.Id == said[0])) return null;
        var weapon = Outfit.FirstWeapons(_content).ElementAtOrDefault(p.Other); if (weapon is null && Outfit.CanHold(life)) return null;
        if (_drift.Deal is not null) _drift.Hold(said[0]); life.Vows.SwearAtBirth(said[1..], others: true); Outfit.Begin(life, weapon); return (_drift.Soul, life);
    }
}
