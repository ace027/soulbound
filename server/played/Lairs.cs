using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played;

/// <summary>
/// The lairs of the great ones that are awake. How a boss fights is decided by its <see cref="BossFight"/>, the same as in the game played alone, with everybody who stands in the lair. This gives it bodies for those it calls and for what can be broken, and tells players how the fight stands.
/// Each is a wild group of one, so <see cref="Wilds"/> says when it is there and when it comes back. However many fight here, that is never sooner.
/// </summary>
public sealed class Lairs
{
    /// <summary>From how far players are told of a boss and its lair.</summary>
    public const float SeenFrom = 250;
    /// <summary>How often they are told how a fight stands, in updates, and how often while nobody fights.</summary>
    private const int TellsEvery = 2, RestsEvery = 20;

    private readonly PlayedRegion _region;
    private readonly List<Lair> _all = [];
    /// <summary>When a group last gave its coin and body, as the age of this world. Only for those that come back sooner than they pay.</summary>
    private readonly SortedDictionary<int, double> _paidAt = [];

    internal Lairs(PlayedRegion region) => _region = region;

    public IEnumerable<(Beast Boss, BossFight Fight)> All => _all.Select(l => (l.Boss, l.Fight));
    /// <summary>Whether a boss put out all light there.</summary>
    internal bool Dark(Vector3 at) { foreach (var l in _all) if (l.Fight.Dark && l.Boss.Foe.Alive && l.Fight.Within(at)) return true; return false; }

    /// <summary>Whoever fights as a boss gets a lair around the place where it lives.</summary>
    internal void Put(Beast boss)
    {
        if (!_region.Content.Bosses.ById.ContainsKey(boss.Kind.Id)) return;
        boss.Foe.Spent = _paidAt.TryGetValue(boss.Mind.Herd, out var at) && _region.Age + _region.Now < at + WorldLife.PaysAgainAfterMinutes(_region.Content, boss.Kind.Id) * 60; _all.Add(new(_region, boss));
    }
    /// <summary>The body of a boss is about to be looted.</summary>
    internal void Paid(Beast boss) { if (!boss.Foe.Spent && _all.Exists(l => l.Boss == boss) && WorldLife.PaysAgainAfterMinutes(_region.Content, boss.Kind.Id) > 0) _paidAt[boss.Mind.Herd] = _region.Age + _region.Now; }

    internal void Step()
    {
        for (var i = _all.Count - 1; i >= 0; i--) { _all[i].Step(); if (_region.Beasts[_all[i].Boss.Number] != _all[i].Boss || _all[i].Boss.Absent) { _all[i].Clear(); _all.RemoveAt(i); } }
    }

    /// <summary>What this player is told now, one packet for each lair near them.</summary>
    internal IEnumerable<(Beast Boss, LairSeen How)> Look(Fighter f)
    {
        foreach (var l in _all) if (_region.Steps % (l.Fight.Fighting ? TellsEvery : RestsEvery) == 0 && !l.Boss.Absent && Vector2.Distance(l.Fight.Middle.Down(), f.At) < SeenFrom) yield return (l.Boss, l.Seen());
    }

    internal void Write(BinaryWriter w) { w.Write(_paidAt.Count); foreach (var (group, at) in _paidAt) { w.Write(group); w.Write(at); } }
    internal void Read(BinaryReader r) { for (var n = r.ReadInt32(); n > 0; n--) _paidAt[r.ReadInt32()] = r.ReadDouble(); }

    private sealed class Lair : ILair
    {
        private readonly PlayedRegion _region;
        private readonly List<Beast> _called = [];
        private readonly Dictionary<LairThing, Beast> _bodies = [];
        private readonly Dictionary<object, byte> _numbers = []; private byte _next;

        public Lair(PlayedRegion region, Beast boss) { _region = region; Boss = boss; Fight = BossFight.For(boss.Mind, this); }

        public Beast Boss { get; }
        public BossFight Fight { get; }
        Around ILair.Around => _region.Ground;
        public Vector3 Middle => Boss.Mind.Home;
        IReadOnlyList<(Vector3 At, float Radius)>? ILair.Has(string kind) => LairLand.Has(_region.Map.Wide, Boss.Kind.Id, Boss.Mind.Home, kind);

        Mind? ILair.Call(string kind, Foe foe, Vector3 at)
        {
            if (_region.Comes(Visit.Called(kind), at.Down(), Space.YawTo(Middle - at), new(Errand.Helps, foe.Level, Visit.Of(foe))) is not { } b) return null; b.Mind.Becomes(foe); _called.Add(b); return b.Mind;
        }
        void ILair.Dismiss(Mind helper) { if (_called.Find(b => b.Mind == helper) is { } b) { _called.Remove(b); Leaves(b); } }
        void ILair.Happens(string what, Vector3 at) { foreach (var f in _region.Fighters) if (f.Here && Vector2.Distance(f.At, Middle.Down()) < SeenFrom) _region.Tell(f, new Event(EventKind.Lair, Boss.Number, at.X, at.Z, Text: what)); }

        /// <summary>Nobody beat it: it goes with whoever called or made it.</summary>
        private void Leaves(Beast b) { if (b.Foe.Alive) foreach (var f in _region.Fighters) f.Fight.Vanishes(b.Foe); if (b.Absent) return; b.PutAway(); }

        /// <summary>After everybody has made their step.</summary>
        public void Step()
        {
            foreach (var (t, b) in _bodies) if (!Fight.Things.Contains(t) || t.Gone || !b.Foe.Alive) { Leaves(b); _bodies.Remove(t); }
            foreach (var t in Fight.Things) if (t is { Gone: false, Foe: { Alive: true } foe } && !_bodies.ContainsKey(t) && _region.Comes(Kind.Thing(t.Radius), t.At.Down(), 0, new(Errand.Thing, foe.Level, Visit.Of(t.Kind, t.Radius, foe))) is { } b) { b.Mind.Becomes(foe); _bodies[t] = b; }
            _called.RemoveAll(b => b.Absent);
        }
        public void Clear() { foreach (var b in _called) Leaves(b); foreach (var b in _bodies.Values) Leaves(b); _called.Clear(); _bodies.Clear(); }

        private byte Number(object of) { if (!_numbers.TryGetValue(of, out var n)) { do n = _next++; while (_numbers.ContainsValue(n)); _numbers[of] = n; } return n; }

        public LairSeen Seen()
        {
            var now = _region.Now; foreach (var of in _numbers.Keys.Where(o => o switch { BossMark k => !Fight.Marks.Contains(k), BadGround g => !Fight.Grounds.Contains(g), LairThing t => !Fight.Things.Contains(t) || t.Gone, _ => true }).ToList()) _numbers.Remove(of);
            return new(Fight.Middle, Fight.Part, Fight.Fighting, Fight.Dark, Boss.Foe.OutOfReach, Boss.Foe.Aloft, Fight.OpenFor, Fight.SignFor, Fight.Wind,
                [.. Fight.Marks.Take(LairPacket.MostMarks).Select(k => new MarkSeen(Number(k), (byte)Fight.Def.Moves.IndexOf(k.Move), k.FromBody, k.False, k.At, k.Yaw, now + k.ShowsIn, now + k.LandsIn, k.Warns, k.Whole, k.UpTo, k.Safe))],
                [.. Fight.Grounds.OrderByDescending(g => g.Left).Take(LairPacket.MostGrounds).Select(g => new GroundSeen(Number(g), g.What, g.Shape, g.At, g.Yaw, g.Length, g.Width, g.Left, g.Pulls))],
                [.. Fight.Things.Where(t => !t.Gone && (t.Foe is null || _bodies.ContainsKey(t))).Take(LairPacket.MostThings).Select(t => new LairThingSeen(Number(t), t.Kind, t.At, t.Radius, t.Glows, _bodies.TryGetValue(t, out var b) ? b.Number : -1))]);
        }
    }
}

/// <summary>How a lair stands, in one packet. It says everything anew each time, so a lost one costs nothing.</summary>
public static class LairPacket
{
    /// <summary>More than any boss needs. The things that stand there are told of first of all in number, and then what lies on the ground.</summary>
    internal const int MostMarks = 20, MostGrounds = 24, MostThings = 24;
    private static readonly string[] Kinds = ["pillar", "grave", "wreck", "rock", "stone", "spur", "lantern", "light", "tear", "banner", "chest", "bud", "false"];
    /// <summary>Bad ground that no move leaves behind by itself.</summary>
    private static readonly string[] Made = ["blight", "glass", "heat"];
    /// <summary>Distances from the middle of the lair, in steps of a centimeter.</summary>
    private const float Steps = 100;

    public static void Put(BinaryWriter w, int boss, byte turn, BossDef def, LairSeen s)
    {
        var middle = s.Middle;         void At(Vector3 at) { w.Write((short)Math.Clamp(MathF.Round((at.X - middle.X) * Steps), short.MinValue, short.MaxValue)); w.Write((short)Math.Clamp(MathF.Round((at.Z - middle.Z) * Steps), short.MinValue, short.MaxValue)); } void Small(float v) => w.Write((Half)v);
        w.Write((ushort)boss); w.Write(turn); w.Write(middle.X); w.Write(middle.Z); w.Write((byte)s.Part); w.Write((byte)((s.Fighting ? 1 : 0) | (s.Dark ? 2 : 0) | (s.OutOfReach ? 4 : 0) | (s.Aloft ? 8 : 0))); Small(s.OpenFor); Small(s.SignFor); Small(s.Wind.X); Small(s.Wind.Z);
        w.Write((byte)s.Marks.Count); foreach (var k in s.Marks) { w.Write(k.Number); w.Write(k.Move); w.Write((byte)((k.FromBody ? 1 : 0) | (k.False ? 2 : 0) | (k.Whole ? 4 : 0))); At(k.At); w.Write(Rough.Bytes(k.Yaw)); w.Write(Event.Moment(k.ShowsAt)); w.Write(Event.Moment(k.LandsAt)); Small(k.Warns); if (!k.Whole) continue; Small(Math.Min(k.UpTo, 1000)); w.Write((byte)(k.Safe?.Count ?? 0)); foreach (var p in k.Safe ?? []) { w.Write((byte)p.Shape); At(p.At); w.Write(Rough.Bytes(p.Yaw)); Small(p.Length); Small(p.Width); } }
        w.Write((byte)s.Grounds.Count); foreach (var g in s.Grounds) { w.Write(g.Number); var made = Array.IndexOf(Made, g.What); w.Write((byte)(made >= 0 ? 255 - made : def.Moves.FindIndex(m => m.Id == g.What))); w.Write((byte)g.Shape); At(g.At); w.Write(Rough.Bytes(g.Yaw)); Small(g.Length); Small(g.Width); Small(g.Left); Small(g.Pulls); }
        w.Write((byte)s.Things.Count); foreach (var t in s.Things) { w.Write(t.Number); w.Write((byte)(Array.IndexOf(Kinds, t.Kind) | (t.Glows ? 64 : 0) | (t.Body >= 0 ? 128 : 0))); At(t.At); Small(t.Radius); if (t.Body >= 0) w.Write((ushort)t.Body); }
    }

    /// <param name="who">The boss with that number and turn, or null if this game doesn't know it yet.</param>
    public static (int Boss, LairSeen How)? Read(BinaryReader r, double now, Func<int, byte, BossDef?> who)
    {
        int boss = r.ReadUInt16(); var turn = r.ReadByte(); var middle = new Vector3(r.ReadSingle(), 0, r.ReadSingle()); if (who(boss, turn) is not { } def) return null;
        Vector3 At() => new(middle.X + r.ReadInt16() / Steps, 0, middle.Z + r.ReadInt16() / Steps); float Small() => (float)r.ReadHalf(); double When() => now + Event.Until(r.ReadSingle(), now); Shape Form() => r.ReadByte() is var n && n <= (byte)Enum.GetValues<Shape>().Max() ? (Shape)n : throw new FormatException();
        var part = r.ReadByte(); var flags = r.ReadByte(); if (part is < 1 or > 3) throw new FormatException(); var (open, sign, wind) = (Small(), Small(), new Vector3(Small(), 0, Small()));
        var marks = new MarkSeen[r.ReadByte()]; for (var i = 0; i < marks.Length; i++)
        {
            var (number, move, what) = (r.ReadByte(), r.ReadByte(), r.ReadByte()); if (move >= def.Moves.Count) throw new FormatException(); var k = new MarkSeen(number, move, (what & 1) != 0, (what & 2) != 0, At(), Rough.Yaw(r.ReadUInt16()), When(), When(), Small()); if ((what & 4) == 0) { marks[i] = k; continue; }
            var upTo = Small(); var safe = new Soulbound.World.Spot[r.ReadByte()]; for (var n = 0; n < safe.Length; n++) safe[n] = new(Form(), At(), Rough.Yaw(r.ReadUInt16()), Small(), Small()); marks[i] = k with { Whole = true, UpTo = upTo, Safe = safe };
        }
        var grounds = new GroundSeen[r.ReadByte()]; for (var i = 0; i < grounds.Length; i++) { var number = r.ReadByte(); int what = r.ReadByte(); grounds[i] = new(number, 255 - what < Made.Length ? Made[255 - what] : what < def.Moves.Count ? def.Moves[what].Id : throw new FormatException(), Form(), At(), Rough.Yaw(r.ReadUInt16()), Small(), Small(), Small(), Small()); }
        var things = new LairThingSeen[r.ReadByte()]; for (var i = 0; i < things.Length; i++) { var number = r.ReadByte(); int kind = r.ReadByte(); if ((kind & 63) >= Kinds.Length) throw new FormatException(); things[i] = new(number, Kinds[kind & 63], At(), Small(), (kind & 64) != 0, -1); if ((kind & 128) != 0) things[i] = things[i] with { Body = r.ReadUInt16() }; }
        return (boss, new(middle, part, (flags & 1) != 0, (flags & 2) != 0, (flags & 4) != 0, (flags & 8) != 0, open, sign, wind, marks, grounds, things));
    }
}
