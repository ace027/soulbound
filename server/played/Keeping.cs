using System.Numerics;
using Soulbound.Accounts;
using Soulbound.Rules;

namespace Soulbound.Played;

/// <summary>
/// Where somebody's body is and how it is: its place, the waits, its Will, what it suffers from, how long it has lain fallen, and the traps it left in the ground. The life itself has none of that.
/// What they were fighting isn't kept. Whoever comes back after the server was stopped stands where they stood, as hurt as they were, and the creatures are at home again.
/// </summary>
public sealed record Stay(string Place, float X, float Z, float Height, float Yaw, DateTime At, ulong Luck, byte[] Fight, byte[]? Holds = null)
{
    /// <summary>Raise this when the layout changes, and keep reading the older ones.</summary>
    private const byte Format = 2;

    internal static byte[] Write(string place, Fighter f, DateTime now)
    {
        var room = new MemoryStream(); using var w = new BinaryWriter(room);
        w.Write(Format); w.Write(place); var (at, yaw) = f.Rests; w.Write(at.X); w.Write(at.Z); w.Write(at.Y); w.Write(yaw); w.Write(now.Ticks); w.Write(f.Luck.State);
        var fight = Keeper.Save(f.Life.Content, SavedGame.PlayFormat, f.Fight.Keep); w.Write(fight.Length); w.Write(fight); var holds = Keeper.Save(f.Life.Content, SavedGame.PlayFormat, k => Keep(k, f.Holds, f.Clock)); w.Write(holds.Length); w.Write(holds); w.Flush(); return room.ToArray();
    }

    public static Stay Read(byte[] saved)
    {
        using var r = new BinaryReader(new MemoryStream(saved)); var format = r.ReadByte(); if (format > Format) throw new NewerSaveException();
        var stay = new Stay(r.ReadString(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), new(r.ReadInt64(), DateTimeKind.Utc), r.ReadUInt64(), r.ReadBytes(r.ReadInt32()));
        if (format >= 2) stay = stay with { Holds = r.ReadBytes(r.ReadInt32()) };
        return float.IsFinite(stay.X + stay.Z + stay.Height + stay.Yaw) ? stay : throw new InvalidDataException("a body stands nowhere");
    }

    /// <summary>Piles and picked places go on in real time while their player is away, so they are kept by the seconds that are left.</summary>
    private static void Keep(Keeper k, Holdings h, double now)
    {
        var n = k.It(h.Piles.Count); for (var i = 0; i < n; i++) { var p = k.Loading ? null : h.Piles[i]; var number = k.It(p?.Number ?? 0); Vector3 at = new(k.It(p?.At.X ?? 0), k.It(p?.At.Y ?? 0), k.It(p?.At.Z ?? 0)); var left = k.It((p?.Until ?? 0) - now); var what = LiveCombat.Keep(k, p?.What); if (k.Loading && left > 0) h.Piles.Add(new(number, at, now + left, what)); }
        var picked = h.Picked.ToList(); n = k.It(picked.Count); for (var i = 0; i < n; i++) { var key = k.Text(k.Loading ? "" : picked[i].Key); var left = k.It(k.Loading ? 0 : picked[i].Value - now); if (k.Loading && left > 0) h.Picked[key] = now + left; }
    }
    internal void Hold(ContentSet content, Holdings h, double now, DateTime today) { if (Holds is not null) Keeper.Load(content, Holds, SavedGame.PlayFormat, k => Keep(k, h, now - Math.Max(0, (today - At).TotalSeconds))); foreach (var p in h.Piles.Where(p => p.Until <= now).ToList()) h.Piles.Remove(p); }
}

/// <summary>What a player is proud of. Once their game has shown it, it may never be lost, so when any of this changes, the life is written down before the player hears of it.</summary>
internal readonly record struct Proud(int LifeLevel, int FormLevel, int Stage, string Form, int Skills, int SkillLevels, int Grown, int Birthright, bool Awakened, int Titles, int Earned, int Fine)
{
    private static readonly string[] Rare = ["rare", "epic", "legendary", "heart"], Masters = ["masterwork", "legendary"];
    
    public static Proud Of(LifeState l)
    {
        var c = l.Content; var own = l.Belongings; var fine = 0;
        if (own is not null) { foreach (var (id, count) in own.Goods) if (Rare.Contains(c.Materials[id].Grade)) fine += count; foreach (var g in own.All) if (Masters.Contains(g.Quality) || Rare.Contains(c.Materials[g.Material].Grade)) fine++; }
        return new(l.LifeLevel, l.FormLevel, l.Stage, l.FormId, l.Skills.Count, l.Skills.Values.Sum(s => s.Level), l.Growth.UsedUp.Count, l.Birthright?.Level ?? 0, l.GiftRecord.Awakened, l.TitlesEarned.Count, l.EarnedThisLife.Count, fine);
    }
}

/// <summary>
/// Writes one soul or one world down, always as it is newest and never two at once. The update thread only hands over bytes and looks whether they have arrived.
/// While the database is away it tries again and again, and <see cref="Behind"/> says for how long something has been waiting.
/// </summary>
internal sealed class Book<T>(Func<T, Task<bool>> keep, TimeProvider time) where T : class
{
    private const double TryAgainAfter = 0.1;
    private T? _next, _now;
    private Task<bool>? _writing;
    private int _asked, _number;
    private double _nextSince, _nowSince, _again;

    /// <summary>How many of the versions handed over are safe.</summary>
    public int Written { get; private set; }
    public bool Done => Written == _asked;
    /// <summary>Somebody else has taken it, or the account is gone. Nothing from here counts any more.</summary>
    public bool Lost { get; private set; }
    /// <summary>Seconds the oldest change has been waiting.</summary>
    public double Behind => Done || Lost ? 0 : time.Clock() - (_writing is null ? _nextSince : _nowSince);

    /// <summary>Hand over what it is like now. Returns what <see cref="Written"/> has to reach for it to be safe.</summary>
    public int Write(T now) { if (_next is null) _nextSince = time.Clock(); _next = now; _asked++; Tend(); return _asked; }

    public void Tend()
    {
        if (_writing is { IsCompleted: true } done)
        {
            _writing = null;
            if (!done.IsCompletedSuccessfully) { _ = done.Exception; _again = time.Clock() + TryAgainAfter; _next ??= _now; _nextSince = _nowSince; }   // a newer version takes its place, but it has been waiting since then
            else if (done.Result) Written = _number; else Lost = true;
        }
        if (_writing is not null || _next is null || Lost || time.Clock() < _again) return;
        _now = _next; _next = null; _number = _asked; _nowSince = _nextSince; _writing = keep(_now);
    }
}

/// <summary>A soul as it is to be written down, together with everything it has taken from the world that isn't safe yet.</summary>
internal sealed record Page(KeptSoul Soul, IReadOnlyList<TakenThing> Taken);

internal static class Clocks
{
    /// <summary>Seconds since some moment, never set back.</summary>
    public static double Clock(this TimeProvider time) => time.GetTimestamp() / (double)time.TimestampFrequency;
}

/// <summary>What the player of a soul that has never lived wants to be, as far as they have said.</summary>
/// <param name="Answers">To the Chronicle's questions.</param>
/// <param name="Race">Empty until everything is answered. Then the birthrights are dealt, and neither can be changed.</param>
/// <param name="Birthright">One of those dealt, or empty.</param>
/// <param name="Weapon">Which of the first weapons, counted from 0, or -1. A body without hands may say any.</param>
/// <param name="World">The number of the world to be born in, or 0 to leave that to the Drift. Where there is only one, it counts for nothing.</param>
public sealed record Wish(IReadOnlyDictionary<string, string> Answers, string Race = "", string Birthright = "", int Weapon = -1, int World = 0)
{
    public static readonly Wish None = new(new Dictionary<string, string>());
}

/// <summary>The birthrights a server has dealt, and the odds behind them, as they travel to the player's game.</summary>
/// <param name="Options">Whether the soul never held it, and whether its last life drew it.</param>
public sealed record Dealt(string Race, (string Id, bool New, bool Drawn)[] Options, (string Group, double Chance)[] Odds)
{
    internal static Dealt Of(RaceDef race, BirthrightDeal deal) => new(race.Id, [.. deal.Options.Select(o => (o.Birthright.Id, o.NeverHeld, o.DrawnByLastLife))], [.. deal.GroupOdds]);
    public BirthrightDeal For(ContentSet content) => new([.. Options.Select(o => new BirthrightOption(content.Birthrights[o.Id], o.New, o.Drawn))], Odds);

    internal void Put(BinaryWriter w)
    {
        w.Write(Race); w.Write((byte)Options.Length); foreach (var (id, fresh, drawn) in Options) { w.Write(id); w.Write(fresh); w.Write(drawn); }
        w.Write((byte)Odds.Length); foreach (var (group, chance) in Odds) { w.Write(group); w.Write((float)chance); }
    }
    internal static Dealt Read(BinaryReader r)
    {
        var race = r.ReadString(); var options = new (string, bool, bool)[r.ReadByte()]; for (var i = 0; i < options.Length; i++) options[i] = (r.ReadString(), r.ReadBoolean(), r.ReadBoolean());
        var odds = new (string, double)[r.ReadByte()]; for (var i = 0; i < odds.Length; i++) odds[i] = (r.ReadString(), r.ReadSingle()); return new(race, options, odds);
    }
}

/// <summary>A soul before its first birth. The dice are the server's, and what they dealt is written down before the player sees it.</summary>
internal sealed class Newborn
{
    private readonly ContentSet _content;
    private readonly SoulRecord _soul;
    private readonly FirstBirth _birth;
    private readonly SavedLuck _luck;

    public Newborn(ContentSet content, SoulRecord soul, ulong luck, byte[]? drawn) { _content = content; _soul = soul; _birth = new(content, soul) { Others = true }; _luck = new(luck); if (drawn is not null) SavedDraw.Again(content, drawn, _birth, _luck); }

    public Dealt? Dealt => _birth.Deal is { } deal ? Played.Dealt.Of(_birth.Race!, deal) : null;

    /// <summary>Deal the birthrights, once. Returns the soul to write down first, or null if the wish isn't whole or can't be.</summary>
    public KeptSoul? Deal(Wish w)
    {
        if (_birth.Deal is not null || !_birth.Races.Any(r => r.Id == w.Race) || w.Answers.Count != _birth.Questions.Count || !_birth.Questions.All(q => w.Answers.TryGetValue(q.Id, out var a) && q.Answers.Any(o => o.Id == a))) return null;
        foreach (var (question, answer) in w.Answers) _birth.Answer(question, answer);
        var soul = SavedSoul.Write(_content, _soul); var draw = SavedDraw.First(_content, _birth, w.Race, _luck); _birth.ChooseRace(w.Race, _luck); return new(soul, Draw: draw);
    }

    /// <summary>The first life, or null if this birthright wasn't dealt or that is no first weapon.</summary>
    public (SoulRecord Soul, LifeState Life)? BeBorn(Wish w)
    {
        if (_birth.Deal is not { } deal || !deal.Options.Any(o => o.Birthright.Id == w.Birthright) || Outfit.FirstWeapons(_content).ElementAtOrDefault(w.Weapon) is not { } weapon) return null;
        var life = _birth.BeBorn(w.Birthright, 0); Outfit.Begin(life, weapon); return (_soul, life);
    }
}
