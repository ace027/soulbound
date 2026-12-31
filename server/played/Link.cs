using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.Played;

/// <summary>A creature as this player's screen shows it: where it is by now, a moment after the server spoke of it.</summary>
public sealed class Seen(Kind kind, Foe foe)
{
    public Kind Kind { get; } = kind;
    /// <summary>The quest it stands there for. Such a one is only there while the server speaks of it.</summary>
    public QuestFoe? Quest { get; init; }
    /// <summary>Its room in the dungeon, or -1.</summary>
    public int Room { get; init; } = -1;
    /// <summary>What it came for, if it is only here for a while. Another one can have its place after it.</summary>
    public Visit? Came { get; init; }
    /// <summary>For one that came: how many had its place, so that nobody takes the next one for it.</summary>
    internal byte Turn { get; init; }
    /// <summary>A stand-in with the real one's health, for this player's own fight to look at.</summary>
    public Foe Foe { get; internal set; } = foe;
    public BeastView View { get; internal set; }
    public Vector2 At { get; internal set; }
    /// <summary>The server speaks of it now. If not, it is too far away to be seen, and this is what was last known of it.</summary>
    public bool InSight { get; internal set; }
    public Move Move => Kind.Moves[View.Move];
    /// <summary>A birthright put it somewhere, and the server hasn't heard of that press yet.</summary>
    internal (Vector2 At, int Press)? Put { get; set; }
    public bool Solid => View.Mood is not (Mood.Dead or Mood.Gone);
    public bool Angry => View.Mood is not (Mood.Rest or Mood.Roam or Mood.Home or Mood.Dead or Mood.Yield or Mood.Flee or Mood.Gone);
    /// <summary>It fights no more: it kneels or runs.</summary>
    public bool GaveUp => View.Mood is Mood.Yield or Mood.Flee or Mood.Gone;
}

/// <summary>
/// The player's side of the talking. It keeps what the server said, says what the player pressed, and tells the time.
/// The clock here is the server's as it was when the newest message left, so creatures are drawn as they were a moment ago, and a blow lands on the screen when its mark says so. Every press carries that time.
/// <see cref="Fight"/> is this player's own fight as a mirror: it says at once whether a swing, a guard or a skill can start. What comes of them, the server says.
/// </summary>
public sealed class Link(ContentSet content, Map map, ulong ticket, string name, string race)
{
    /// <summary>At least this many packets a second.</summary>
    private const double SendEvery = 0.05, HelloEvery = 0.2;
    /// <summary>How much faster or slower the clock may run to come right. A larger error than Jump is put right at once.</summary>
    private const double Drift = 0.05, Jump = 0.25;
    private readonly List<Input> _unheard = [];
    private readonly Queue<double> _offsets = new();
    private readonly SortedDictionary<int, Event> _early = [];
    private uint _key, _packets;
    private int _lastEvent, _lastPress, _moved;
    private double _here, _sentAt = double.NegativeInfinity;
    private bool _firm = true;
    private bool _hurry, _first = true, _anew;
    private int _hurryOn;
    private Spot _spot;
    private byte[]?[] _life = [];
    private readonly Dictionary<EventKind, List<byte>> _things = [];
    private LifeState? _newLife;

    public Map Map => map;
    /// <summary>The seed of the world that the server keeps, or 0 for the hand-made ground alone. Whoever draws it has to work it out first.</summary>
    public ulong World { get; private set; }
    public bool Welcomed => _key != 0;
    /// <summary>Which player this is.</summary>
    public int You { get; private set; } = -1;
    /// <summary>The time on this player's screen, in the region's time.</summary>
    public double Time { get; private set; }
    /// <summary>How old the world was when the region's time began.</summary>
    public double Age { get; private set; }
    /// <summary>The server signs this player out, because nothing was pressed for so long.</summary>
    public bool SentOut { get; private set; }
    /// <summary>The server waits for this soul to say what it wants to be, see <see cref="Wish"/>.</summary>
    public bool Unborn { get; private set; }
    /// <summary>The worlds the next life can begin in, or null where there is only one. They come with what was dealt or drawn.</summary>
    public IReadOnlyList<WorldOffer>? Worlds { get; private set; }
    /// <summary>This soul lives in another world now, and the gate knows where that is.</summary>
    public bool Elsewhere { get; private set; }
    /// <summary>When this world ends, in the region's time, once the server has said so.</summary>
    public double? WorldEnds { get; private set; }
    /// <summary>The server can't read this soul, because its data is older than the soul, for example. Nothing is lost.</summary>
    public bool Unreadable { get; private set; }
    /// <summary>What the server has dealt for the first birth.</summary>
    public Dealt? Dealt { get; private set; }
    /// <summary>What the player of a soul without a life has chosen so far. It goes along with every greeting.</summary>
    public Wish Wish { get; set; } = Wish.None;
    public LiveCombat? Fight { get; private set; }
    public Sight? Sight { get; private set; }
    public Own Own { get; private set; }
    public List<Seen> Beasts { get; } = [];
    public FighterView? Me => Sight is null ? null : Array.Find(Sight.Fighters, f => f.Number == You) is { Name: not null } me ? me : null;
    /// <summary>Everything can be shown and played: the server has said where, who and what.</summary>
    public bool Ready => Fight is not null && Me is not null;
    /// <summary>What happened to this player since the last look, in order.</summary>
    public Queue<Event> Happened { get; } = new();
    /// <summary>The traps in the ground, by their numbers, and whose they are.</summary>
    public SortedDictionary<int, (LaidTrap Trap, int Owner)> Traps { get; } = [];
    /// <summary>What lies around for this player, by the piles' numbers.</summary>
    public SortedDictionary<int, (Vector3 At, Find What)> Piles { get; } = [];
    /// <summary>How the bosses in sight and their lairs stand, by the number of their bodies.</summary>
    public Dictionary<int, (int Update, Seen Of, LairSeen How)> Lairs { get; } = [];
    private BossDef? Great(int number, byte turn) => number < Beasts.Count && Beasts[number] is { Came: not null } b && b.Turn == turn ? content.Bosses.ById.GetValueOrDefault(b.Kind.Id) : null;
    /// <summary>What isn't there to be picked now, by its place in <see cref="Map.Growing"/>.</summary>
    public SortedSet<int> Picked { get; } = [];
    /// <summary>The soul as the server last told it.</summary>
    public byte[]? Soul { get; private set; }
    /// <summary>The life is over and the soul is in the Drift, until the next one begins. There is no <see cref="Fight"/> meanwhile. A new one here means that the server knows of nothing that was chosen before.</summary>
    public Ended? Over { get; private set; }
    /// <summary>The next life, once the server has drawn it.</summary>
    public Drawn? Drawn { get; private set; }
    /// <summary>The whole life as the server last told it.</summary>
    public byte[]? Life { get; private set; }
    /// <summary>The world the server spoke of last, for the tests.</summary>
    public event Action<Sight>? Looked;
    public long BadPackets { get; private set; }

    // ---- what comes ---------------------------------------------------------------------

    /// <param name="here">The time on this machine's own clock.</param>
    public void Receive(ReadOnlyMemory<byte> packet, double here)
    {
        if (!Packets.Read(packet, (kind, r) =>
        {
            if (kind == PacketKind.Unborn) { var (fine, dealt, worlds) = Packets.ReadUnborn(r, content); if (Welcomed) return; Worlds = worlds; Unborn = fine; Unreadable = !fine; Dealt = dealt ?? Dealt; return; }
            if (kind == PacketKind.Elsewhere) { Elsewhere = true; return; }
            if (kind == PacketKind.Welcome) { Unborn = Unreadable = false; var key = r.ReadUInt32(); You = r.ReadByte(); var age = r.ReadDouble(); Age = double.IsFinite(age) ? Math.Max(0, age) : 0; World = r.ReadUInt64(); if (key != _key) Begin(key); return; }
            if (kind == PacketKind.Unknown) { if (r.ReadUInt32() == _key) _key = 0; return; }   // say hello again
            if (kind is not (PacketKind.State or PacketKind.Told or PacketKind.Lair) || r.ReadUInt32() != _key) return;
            if (kind == PacketKind.Told) { Hear(Packets.ReadTold(r)); return; }
            if (kind == PacketKind.Lair) { var update = r.ReadInt32(); if (LairPacket.Read(r, update * PlayedRegion.Seconds, Great) is var (boss, how) && (!Lairs.TryGetValue(boss, out var older) || older.Update < update || older.Of != Beasts[boss])) Lairs[boss] = (update, Beasts[boss], how); return; }
            var (sight, own, events) = Packets.ReadState(r); Hear(events);
            _offsets.Enqueue(sight.At - here); if (_offsets.Count > 40) _offsets.Dequeue();
            if (Sight is null || _anew || sight.Update > Sight.Update) { _anew = false; Looked?.Invoke(sight); Look(sight, own); }
        })) BadPackets++;
    }

    private void Hear(List<(int Number, Event Event)> events)
    {
        foreach (var (number, e) in events)
            if (number > _lastEvent && _early.TryAdd(number, e)) { if (e.Kind == EventKind.Met) { var (who, came, race, name) = Eyes.Read(e); _met[(who, came)] = (name, race); } else if (Urgent(e)) Happened.Enqueue(e); }
        while (_early.Remove(_lastEvent + 1, out var next)) { _lastEvent++; if (!Urgent(next)) Happen(next); }
    }

    /// <summary>Everybody this game has been told of, by number and by when they came.</summary>
    private readonly Dictionary<(byte Number, byte Came), (string Name, string Race)> _met = [];
    /// <summary>The players in sight, without this one.</summary>
    public IEnumerable<FighterView> Others => Sight is null ? [] : Sight.Fighters.Where(f => f.Number != You);
    /// <summary>The name of whoever has this number, or nothing for somebody out of sight.</summary>
    public string NameOf(int number) => Sight is null ? "" : Array.Find(Sight.Fighters, f => f.Number == number).Name ?? "";

    /// <summary>A connection begins. If there was one before, the server may have been started again since, and then its time and everything it counts begin anew.</summary>
    private void Begin(uint key)
    {
        _key = key; _packets = 0; _lastEvent = 0; _lastPress = 0; _unheard.Clear(); _early.Clear(); _met.Clear(); _names.Clear(); if (Beasts.Count > Living) Beasts.RemoveRange(Living, Beasts.Count - Living); Traps.Clear(); Piles.Clear(); Picked.Clear(); Lairs.Clear(); _things.Clear(); _life = []; Over = null; Drawn = null; Worlds = null; _fell = null; _offsets.Clear(); SentOut = false; _first = _anew = true; foreach (var b in Beasts) b.Put = null;
    }

    /// <summary>Blows are shown as soon as they are heard of. Everything else waits for its turn, and a lost part of a life can take a while to come again.</summary>
    private static bool Urgent(Event e) => e.Kind is EventKind.Hit or EventKind.Blow or EventKind.Met or EventKind.Thrown;

    /// <summary>As many creatures as have a place for good.</summary>
    private int Living => map.Creatures.Length + map.QuestFoes.Length + (map.Door is null ? 0 : Ruin.Dwellers.Count);

    private void Fill()
    {
        while (Beasts.Count < Living)
        {
            var n = Beasts.Count - map.Creatures.Length; var quest = n >= 0 && n < map.QuestFoes.Length ? map.QuestFoes[n] : null; var deep = n >= map.QuestFoes.Length ? Ruin.Dwellers[n - map.QuestFoes.Length] : default;
            var home = deep.Kind is { } dweller ? new(dweller.Id, Map.Ruin.At(deep.At.X, deep.At.Z).Down()) : quest is null ? map.Creatures[Beasts.Count] : new(quest.Kind, quest.At); var kind = Kind.Of(home.Kind); var foe = Combat.MakeFoe(content, content.Creatures[kind.Id], 1); foe.ForQuest = quest?.Mark;
            Beasts.Add(new Seen(kind, foe) { Quest = quest, Room = deep.Kind is null ? -1 : deep.Room, View = new((ushort)Beasts.Count, byte.MaxValue, quest is null ? Mood.Rest : Mood.Gone, home.At, default, deep.Yaw * MathF.PI / 180, (float)foe.Hp, -1), At = home.At });
        }
    }

    /// <summary>Somebody comes who doesn't live here.</summary>
    private void Comes(Event e)
    {
        var (turn, id, why) = Eyes.Guest(e); if (e.Who < Living || e.Who >= PlayedRegion.MostBeasts) return; var great = Beasts.Find(b => b.Came is not null && b.InSight && content.Bosses.ById.ContainsKey(b.Kind.Id))?.Foe; if (!content.Creatures.TryGetValue(id, out var def)) return; var kind = why.Belongs(content, id, great)?.Kind ?? (why.What == Errand.Wild ? Kind.InTheWild(id) : why.What == Errand.Dwells ? DenGround.KindOf(content, id, why.Mark) : Kind.Of(id));
        if (Beasts.Count < Living) Fill(); while (Beasts.Count < e.Who) Beasts.Add(Guest(Beasts.Count));
        if (e.Who == Beasts.Count) Beasts.Add(Guest(e.Who)); else Beasts[e.Who] = Guest(e.Who);
        Seen Guest(int number) { var foe = why.Belongs(content, id, great)?.Foe ?? Combat.MakeFoe(content, def, why.Level); why.Put(foe); if (foe.Person is { } post) foe.Side = content.People.ById[post].Faction; return new Seen(kind, foe) { Came = why, Turn = turn, View = new((ushort)number, turn, Mood.Gone, default, default, 0, (float)foe.Hp, -1) }; }
    }

    private void Look(Sight sight, Own own)
    {
        Sight = sight = sight with { Fighters = [.. sight.Fighters.Where(f => _met.ContainsKey((f.Number, f.Came))).Select(f => _met[(f.Number, f.Came)] is var (name, race) ? f with { Name = name, Race = race } : f)] }; Own = own; _unheard.RemoveAll(p => p.Number <= own.LastInput);
        // Whatever the server doesn't speak of rests where it lives, as far as this game knows.
        Fill();
        foreach (var b in Beasts) if (b.InSight && !Array.Exists(sight.Beasts, v => v.Number == b.View.Number)) { b.InSight = false; b.View = b.View with { Mood = b.Quest is not null || b.Came is not null ? Mood.Gone : b.Solid && !b.GaveUp ? Mood.Rest : b.View.Mood, Velocity = default, Target = -1, Ails = 0, Aspect = 0 }; LiveCombat.Show(b.Foe, [], false); }
        foreach (var v in sight.Beasts)
        {
            if (v.Number >= Beasts.Count) continue;
            var b = Beasts[v.Number]; if (b.Came is not null && b.Turn != v.Turn) continue;   // the one who has this place now hasn't been announced yet
            b.InSight = true; if (b.View.Turn != v.Turn && b.Came is null) b.Foe = Combat.MakeFoe(content, b.Foe.Def, 1); b.View = v; b.Foe.ForQuest = b.Quest?.Mark; b.Foe.Who = _names.TryGetValue(v.Number, out var known) && known.Turn == v.Turn ? known.Who : null; b.Foe.Hp = v.Health; b.Foe.GaveUp = b.GaveUp; b.Foe.Spared = v.Mood == Mood.Gone; var (ails, shaken) = Suffering.Read(content, v.Ails); LiveCombat.Show(b.Foe, ails, shaken);
        }
        // Will that was just spent here is only gone there once the server has heard of it.
        if (Me is { } me && Fight is { } fight) { fight.Shared!.Answers.Clear(); fight.Shared.After.Clear(); foreach (var number in own.After ?? []) if (number < Beasts.Count) fight.Shared.After.Add(Beasts[number].Foe); foreach (var b in Beasts) if (own.Answers?.Contains(b.View.Number) == true) fight.Shared.Answers.Add(b.Foe); fight.Show(Beasts.Where(b => own.Fighting.Contains(b.View.Number)).Select(b => b.Foe), Now(me, own), own.LastInput >= _lastPress); Beside(fight, sight, own); }
        if (Fight is not { } shows) return;
        foreach (var b in Beasts) { var (aspect, left) = Magic.Read(b.View.Aspect); shows.Show(b.Foe, aspect, left); }
        shows.Show(sight.Patches.Where(p => Magic.Named(content, p.Reaction) is not null).Select(p => (Magic.Named(content, p.Reaction)!, (double)p.X, (double)p.Y, (double)p.Z, p.Left / 10.0)));
    }

    /// <summary>What the server says of this player's own beasts.</summary>
    private void Beside(LiveCombat fight, Sight sight, Own own)
    {
        if (own.LastInput >= _lastPress) { var (beast, share) = own.Courts ?? ((short)-1, 0); fight.ShowBeasts(beast >= 0 && beast < Beasts.Count ? Beasts[beast].Foe : null, share, own.Mount == Own.Rides, own.Mount is > 0 and var soon ? soon : 0); }
        foreach (var p in sight.Pets) if (p.Owner == You && p.Stands && fight.Pack.Followers.ElementAtOrDefault(p.Place) is { } one) fight.ShowBeast(one, p.Health / 255.0, p.Mends);
    }

    private Within Now(FighterView me, Own own)
    {
        Foe? Number(short n) => n >= 0 && n < Beasts.Count ? Beasts[n].Foe : null;
        return new(me.Health, own.Will, own.Motes, own.Cry, own.Shield, own.Ward, own.Borrowed, own.Momentum, Number(own.Striker), [.. (own.Ails ?? []).Select(a => (Suffering.Named(content, a.Effect)!, (double)a.Seconds, Number(a.By))).Where(a => a.Item1 is not null)], own.Surge, own.Imbued, own.Stance == "" ? null : own.Stance);
    }

    /// <summary>What the wild beasts are called, and which of those that have stood in that place. Players know their friends by it.</summary>
    private readonly Dictionary<int, (byte Turn, string Who)> _names = [];

    private void Lies() => Fight?.Lies(Traps.Values.Where(t => t.Owner == You).Select(t => t.Trap));

    private Event? _fell;
    private void Falls() { if (_fell is { } e && Fight is { } fight && e.Text.Split('|') is [var by, var cause]) { fight.ShowFall(e.A, by == "" ? null : by, cause == "" ? null : cause); _fell = null; } }

    private void Happen(Event e)
    {
        if (e.Kind == EventKind.Named) { _names[e.Who] = ((byte)e.A, e.Text); if (e.Who < Beasts.Count && Beasts[e.Who].View.Turn == (byte)e.A) Beasts[e.Who].Foe.Who = e.Text; return; }
        if (e.Kind == EventKind.Comes) { Comes(e); return; }
        if (e.Kind == EventKind.Trap) { var (number, owner, _, trap) = Snares.Read(e); Traps[number] = (trap, owner); Lies(); }
        if (e.Kind == EventKind.Sprung) { Traps.Remove(e.Who); Lies(); }
        if (e.Kind == EventKind.Moved) { _moved = e.Who; _spot = _spot with { Place = new(e.A, e.B), Height = e.C }; }
        if (e.Parts > 0)
        {
            // Things come in parts, one after the other. Only the last one is passed on, with all of them.
            if (e.Part == 0 || !_things.ContainsKey(e.Kind)) _things[e.Kind] = []; _things[e.Kind].AddRange(e.Bytes.Span); if (e.Part < e.Parts - 1) return; e = e with { Bytes = _things[e.Kind].ToArray() }; _things.Remove(e.Kind);
        }
        if (e.Kind == EventKind.Idle) { SentOut = true; return; }
        if (e.Kind == EventKind.Soul) { Soul = e.Bytes.ToArray(); return; }
        if (e.Kind == EventKind.Over) { Over = Ended.Read(e.Bytes.ToArray()); Drawn = null; Worlds = null; Fight = null; _newLife = null; Life = null; return; }
        if (e.Kind == EventKind.Worlds) { Worlds = Offers.Read(content, e.Bytes.ToArray()); return; }
        if (e.Kind == EventKind.Ending) WorldEnds = Time + e.A;
        if (e.Kind == EventKind.Drawn) { Drawn = Played.Drawn.Read(e.Bytes.ToArray()); return; }
        if (e.Kind == EventKind.Fell) { _fell = e; Falls(); }
        if (e.Kind == EventKind.Pile) { if (e.Parts == 0) Piles.Remove(e.Who); else Piles[e.Who] = (new(e.A, e.C, e.B), Grounds.Read(content, e.Bytes.ToArray())); }
        if (e.Kind == EventKind.Grown) { if (e.A > 0) Picked.Add(e.Who); else Picked.Remove(e.Who); }
        if (e.Kind == EventKind.Found && (Finding)e.Who is Finding.Made or Finding.Ruined) Fight?.ShowMade();
        if (e.Kind == EventKind.Answer && e.B == (float)Played.Press.Work && (WorkUse)e.A != WorkUse.Ready) Fight?.StopWork();
        if (e.Kind == EventKind.Answer && e.B == (float)Played.Press.Gather && (ItemUse)e.A != ItemUse.Done) Fight?.StopGathering();
        if (e.Kind == EventKind.Stopped) { if (e.Who == (int)Halt.Gathering) Fight?.StopGathering(); else if (e.Who == (int)Halt.Theft) Fight?.StopStealing(); else Fight?.StopWork(); }
        if (e.Kind == EventKind.Answer && e.B == (float)Played.Press.Steal && (TheftUse)e.A != TheftUse.Done) Fight?.StopStealing();
        if (e.Kind != EventKind.Life) { Happened.Enqueue(e); return; }   // what comes of these is for whoever shows the fight
        if (e.A == 0) _life = new byte[(int)e.B][];
        if (e.A < _life.Length) _life[(int)e.A] = e.Bytes.ToArray(); if (_life.Length == 0 || _life.Any(p => p is null)) return;
        Life = [.. _life.SelectMany(p => p!)]; _life = []; using var r = new BinaryReader(new MemoryStream(Life)); _newLife = SavedLife.Read(content, r); if (Soul is not null) _newLife.BelongTo(SavedSoul.Read(content, Soul));
    }

    // ---- the player's own time ---------------------------------------------------------------

    /// <summary>Time passes on this machine. Returns how much of it passed on the screen.</summary>
    public double Pass(double here)
    {
        var dt = _first ? 0 : here - _here; _here = here; if (_offsets.Count == 0) return 0;
        var right = here + _offsets.Order().ElementAt(_offsets.Count / 2); if (_first) { Time = right; _first = false; }
        var off = right - (Time + dt); dt += Math.Abs(off) > Jump ? off : Math.Clamp(off, -dt * Drift, dt * Drift); if (dt < 0) dt = 0;
        Time += dt;
        if (Sight is { } s) foreach (var b in Beasts) { if (b.Put is { } put && Own.LastInput < put.Press) { b.At = put.At; continue; } b.Put = null; b.At = b.View.At + b.View.Velocity * (float)Math.Clamp(Time - s.At, 0, 0.25); }
        if (_newLife is { } life && (Fight is null || Fight is { CurrentSwing: null, CurrentTechnique: null, Guarding: false, Dodging: false }))
        {
            // What was earned comes with the next quiet moment, so it never cuts a swing short.
            Fight = Renew(content, life, Fight); _newLife = null;
            Lies(); Falls(); if (Sight is not null) Look(Sight, Own);
        }
        if (dt > 0) Fight?.Advance(dt);
        // The same question the server asks when the blow lands there, see Fighter.Meet.
        if (Fight is { Guarding: true } guard && Beasts.Exists(b => b.View is { Marked: true } v && v.BlowAt <= Time && v.BlowAt > Time - dt && b.Move.Melee && b.Move.Reaches(v.MarkAt, v.MarkYaw, _spot.Place))) guard.MeetsGuard();
        return dt;
    }

    /// <summary>A mirror around a new life that goes on where the one before was: in the middle of a chain of swings, out of breath, sneaking. Without that it would show another swing than the server counts.</summary>
    public static LiveCombat Renew(ContentSet content, LifeState life, LiveCombat? before)
    {
        life.Towns.HasGround = QuestGround.OfOtherTowns; var fight = new LiveCombat(content, life, content.Regions["sunfields"], new Random(0), hazardDice: new SavedLuck(0)) { Shared = new SharedFight { Mirror = true } };
        if (before is not null) Keeper.Load(content, Keeper.Save(content, SavedGame.PlayFormat, before.Keep), SavedGame.PlayFormat, fight.Keep); if (before is not null) fight.Replace(before);
        return fight;
    }

    /// <summary>The player began something, right now.</summary>
    public int Press(Press what, int other = 0, string skill = "", Vector2 to = default) { _unheard.Add(new Input(++_lastPress, what, Time, (ushort)other, skill, to)); _hurry = true; return _lastPress; }

    /// <summary>The player does something with their things. What comes of it, <see cref="EventKind.Answer"/> says, with the number of this press.</summary>
    public int Press(Chore c) => Press(Played.Press.Chore, (int)c.What, c.Id, new(c.Count, c.Place));

    /// <summary>The player does something for a quest. <see cref="EventKind.QuestReply"/> tells what came of it.</summary>
    public int Do(QuestAsk a) { var (what, words) = QuestGround.Put(a); return Press(Played.Press.Quest, what, words); }
    /// <summary>The player says something to somebody. <see cref="EventKind.Reply"/> tells what came of it.</summary>
    public int Press(Say s) { var (what, words, which) = Townsfolk.Put(s); return Press(Played.Press.Say, what, words, which); }
    /// <summary>The last press moved a creature. It stands there until the server says so too.</summary>
    public void Put(int beast, Vector2 at) { var b = Beasts[beast]; b.Put = (at, _lastPress); b.At = at; }

    /// <summary>Where the player's body stands now.</summary>
    /// <param name="hurry">Something is being decided right now, such as a swing that lands, so tell the server at once. And with the next two frames: the game counts the frame of the press as part of the swing, so its blade is up to a frame ahead of the server's, frames aren't all as long, and a message can get lost.</param>
    /// <param name="firm">Its feet are on something. The server hears at once when that changes, because whoever lands on a rock may jump off it again in the next frame.</param>
    public void Stand(Vector2 at, float yaw, bool hurry = false, float height = float.NaN, bool firm = true) { _spot = new Spot(Time, at, yaw, height); if (firm != _firm) { _firm = firm; _hurry = true; } if (hurry) _hurryOn = 3; if (_hurryOn > 0) { _hurryOn--; _hurry = true; } }

    /// <summary>Where the server put this player's body, when it did.</summary>
    public Vector2 Placed => _spot.Place;

    /// <summary>The next packet for the server, or null when it isn't time yet.</summary>
    public byte[]? Send(double here)
    {
        if (here - _sentAt < (Welcomed ? _hurry ? 0 : SendEvery - 1e-6 : HelloEvery)) return null;
        _sentAt = here; _hurry = false;
        return Welcomed ? Packets.Play(_key, ++_packets, _lastEvent, _moved, _spot with { At = Time }, _unheard) : Packets.Hello(ticket, name, race, Wish);
    }

    public byte[] Bye() => Packets.Bye(_key);
}
