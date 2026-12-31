using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played;

/// <summary>What a player hears of a fight with the people of the town, see <see cref="EventKind.Assault"/>. The text names a post.</summary>
public enum AssaultNews : byte
{
    /// <summary>They attack somebody. A is 1 if that person fights, and 0 if they run.</summary>
    Begins = 1,
    /// <summary>Somebody who was struck has told a guard.</summary>
    Told,
    /// <summary>The guards come, have lost the player, or have shut the gate without having seen them.</summary>
    Alarm, Calm, Shut,
    /// <summary>Somebody has died. A is 1 if this player has done it, alone or with others.</summary>
    Killed,
    /// <summary>A guard asks for a fine. A is 1 if whoever was struck is still there, and the player could go on.</summary>
    Asks,
    /// <summary>The guards know the face of somebody who is hunted.</summary>
    Knows,
}

/// <summary>Somebody of the town who isn't where their day has them: a guard on the way to a player, or whoever goes back to their day.</summary>
public sealed class Afoot
{
    public required PersonDef Who { get; init; }
    public required Route By { get; init; }
    public required float Pace { get; init; }
    /// <summary>The player a guard runs to. Null on the way back.</summary>
    public Fighter? After { get; init; }
    internal float Gone;
    public Vector3 At { get; internal set; }
    public float Yaw { get; internal set; }
    public bool Walks => Gone < By.Length;
}

/// <summary>
/// Attacks on the people of a town. A <see cref="Beast"/> stands in for whoever is in a fight, for everybody to see, and they are themselves again when it is over. <see cref="LiveCombat"/> decides for each player what a blow costs and when the guards come for them.
/// Whoever dies here is dead for everybody: the world remembers who, and which of the written people comes next.
/// </summary>
public sealed class Assaults
{
    /// <summary>As in the game played alone: how near a guard runs up before the fight begins, how fast, and how far from the player nobody follows somebody who runs.</summary>
    private const float GuardMeets = 9, GuardRuns = 5.6f, Strolls = 1.4f, OutOfSight = 45, Told = 2.5f, Bends = 2.2f, Leeway = 0.3f, DawnHour = 6;
    /// <summary>From how far somebody sees that a person has died.</summary>
    private const float Seen = 70;
    /// <summary>How long a guard waits for an answer, and how far whoever is asked may be pushed before it counts as going on. Nobody who is asked is struck meanwhile.</summary>
    public const double AnswerSeconds = 30;
    private const float Stays = 8;

    /// <summary>What the guards make of one player.</summary>
    private sealed class Heat { public bool Told, Chased; public double MarchAgain, ShutTold; public Asked? Asks; }
    private sealed record Asked(PersonDef Guard, double Until, Vector2 At);
    /// <summary>One of the dead of this world.</summary>
    private sealed record Lost(string Key, Death Death);

    private readonly PlayedRegion _region;
    private readonly Dictionary<Beast, PersonDef> _turned = [];
    private readonly Dictionary<string, Afoot> _afoot = [];
    private readonly Dictionary<Fighter, Heat> _heat = [];
    private readonly List<Lost> _lost = [];
    /// <summary>What has to be done for the others once somebody has died: who had struck them as well.</summary>
    private readonly Queue<(PersonDef Who, Lost Lost, Fighter By, List<(Fighter Who, bool Came)> Struck)> _fell = new();

    internal Paths Paths { get; }
    /// <summary>The share of their health that people who are attacked have, to try what comes of a death.</summary>
    public double Frail { get; set; } = 1;

    internal Assaults(PlayedRegion region)
    {
        _region = region; var town = region.Map.Town; Paths = new(region.Map, region.Content, town + new Vector2(0, -58), town + new Vector2(0, -71));
    }

    private ContentSet Content => _region.Content;
    private FactionRules Factions => Content.Factions.Rules;
    private AttackRules Rules => Factions.Attacks;
    private Heat Of(Fighter f) => _heat.TryGetValue(f, out var h) ? h : _heat[f] = new();

    /// <summary>Those who are in a fight or lie there after one, by the post they hold.</summary>
    public IReadOnlyDictionary<Beast, PersonDef> InFights => _turned;
    /// <summary>Those on the way to a fight or back from one.</summary>
    public IReadOnlyCollection<Afoot> OnFoot => _afoot.Values;
    internal bool Turned(string post) => _turned.Count > 0 && _turned.Values.Any(p => p.Id == post);
    internal Vector3? On(string post) => _afoot.GetValueOrDefault(post)?.At;

    /// <summary>Whether somebody holds this post now, in this world.</summary>
    public bool Lives(string post) => _lost.FindLast(d => Losses.Post(d.Key) == post) is not { } d || _region.Minutes >= d.Death.Followed;
    /// <summary>Whether they are there for the town, and not in a fight of their own.</summary>
    internal bool Free(string post) => Lives(post) && !Turned(post);

    private void Tell(Fighter f, AssaultNews what, string post = "", float a = 0) => _region.Tell(f, new Event(EventKind.Assault, (int)what, a, Text: post));

    /// <summary>The temple with its garden, and the ground around the shrine.</summary>
    private bool Sacred(Vector3 at) { var off = at.Down() - _region.Map.Town; return off.Y >= 20 && off.Y < _region.Map.TownRadius && off.X is > -16 and < 18 || at.Down().Length() < Rules.ShrineMeters || _region.Country?.AtShrine(at.Down(), (float)Rules.ShrineMeters) == true; }
    /// <summary>The town whose gate this player has to do with, or null for Dawnwick.</summary>
    private Township? TownOf(Fighter f) => Array.Find(_region.Map.Towns, t => t.Id == f.Life.Towns.Here);
    /// <summary>Beside the trader outside its gate.</summary>
    private Vector2 Stall(Fighter f) => TownOf(f)?.Stall(Content) ?? _region.Map.Town + new Vector2(4.4f, -71.5f);

    /// <summary>At the shrine, and beside the trader outside the gate, nobody touches a player. That doesn't help whoever has just struck somebody.</summary>
    private bool Haven(Fighter f) => _region.Map.Shelter(f.At) && !_region.Map.InTown(f.At) || _region.Country?.AtShrine(f.At, _region.Map.ShrineRadius) == true || !f.Fight.Alarmed && Vector2.Distance(f.At, Stall(f)) < Factions.Patrols.NeutralMeters;

    internal void Joined(Fighter f)
    {
        var fight = f.Fight; _heat.Remove(f);
        fight.UntilMorning = () => (DawnHour - _region.Hour + WorldClock.Hours) % WorldClock.Hours / WorldClock.Hours * Content.Config.Spec.Time.InGameDayRealMinutes;
        fight.GuardSees = who => Guards(f.At).Any(p => p.Who != who && Vector3.Distance(p.At, f.Feet) < Factions.WitnessMeters);
        fight.AlarmRaised += () => { var h = Of(f); h.Told = h.Chased = false; h.MarchAgain = 0; h.Asks = null; };
        fight.PersonFell += (p, foe) =>
        {
            if (Losses.LastOf(f.Life, p.Id) is not { } last) return; var lost = new Lost(last.Key, last.Death); _lost.Add(lost);
            _fell.Enqueue((p, lost, f, [.. _region.Fighters.Where(o => o != f && !o.Gone).Select(o => (Who: o, Did: o.Fight.Did(foe))).Where(o => o.Did.Struck).Select(o => (o.Who, o.Did.Came))]));
        };
        Learns(f);
    }

    // ---- the dead ------------------------------------------------------------------------------------

    /// <summary>A life hears of those who died in this world while it wasn't there. Whom it has lost and the world doesn't know of, the world has lost now.</summary>
    private void Learns(Fighter f)
    {
        if (f.Gone || f.Over || f.Fight.LifeOver || _lost.Count == 0 && f.Life.Dead.Count == 0) return;
        foreach (var (key, d) in f.Life.Dead) if (!_lost.Exists(l => l.Key == key)) _lost.Add(new(key, d));
        var any = false; foreach (var (key, d) in _lost) if (!f.Life.Dead.ContainsKey(key)) { f.Fight.DiedAmongOthers(People.Now(f.Life, Losses.Post(key)), d, struck: false, came: false); any |= f.Life.Dead.ContainsKey(key); }
        if (any) _region.Tell(f, new Event(EventKind.Life, 0));
    }

    private void StepDead()
    {
        while (_fell.TryDequeue(out var it))
        {
            foreach (var (o, came) in it.Struck) o.Do(() => o.Fight.DiedAmongOthers(it.Who, it.Lost.Death, struck: true, came));
            foreach (var o in _region.Fighters)
            {
                if (o.Gone || !o.Here) continue; var did = o == it.By || it.Struck.Exists(s => s.Who == o); _region.Tell(o, new Event(EventKind.Life, 0));
                if (did || !o.Adrift && _turned.FirstOrDefault(t => t.Value.Id == it.Who.Id).Key is { } body && Vector3.Distance(body.Feet, o.Feet) < Seen) Tell(o, AssaultNews.Killed, it.Who.Id, did ? 1 : 0);
            }
        }
        foreach (var f in _region.Fighters) Learns(f);
    }

    // ---- one update ----------------------------------------------------------------------------------

    internal void Step()
    {
        StepDead();
        foreach (var b in _turned.Keys.ToList()) Step(b);
        foreach (var a in _afoot.Values.ToList()) Step(a);
        StepGuards();
        foreach (var f in _region.Fighters) { if (f.Gone || !f.Here || f.Over) { _heat.Remove(f); if (!f.Gone) f.Fight.CalmDown(); continue; } StepAlarm(f); StepHunted(f); StepFine(f); }
    }

    private bool Has(Fighter f, Beast b) => f.Here && !f.Gone && !f.Fight.Fallen && f.Fight.Shared!.After.Contains(b.Foe);

    private void Step(Beast b)
    {
        if (b.Foe.Hp <= 0) { if (b.Mind.Buried) _turned.Remove(b); return; }
        var with = _region.Fighters.Where(f => Has(f, b)).ToList(); if (b.Foe.Spared || with.Count == 0) { TurnBack(b); return; }
        if (Attacks.FightsBack(Content, _turned[b])) { if (!b.Angry && !b.Foe.GaveUp) TurnBack(b); return; }
        if (b.Foe.GaveUp) return;
        // They run until somebody hears them, or until the players have lost them.
        if (!b.Mind.RunsForHelp || b.Mind.Stuck) SendForHelp(b); var guard = NearestGuard(b.Feet);
        if (!b.Mind.RanThere && with.Exists(f => Vector3.Distance(f.Feet, b.Feet) < OutOfSight) && !(guard is { } g && Vector3.Distance(g.At, b.Feet) < Told)) return;
        if (guard is not null) foreach (var f in with) { var heard = false; f.Do(() => heard = f.Fight.TellsAGuard(b.Foe)); if (heard && !f.Fight.Alarmed) Tell(f, AssaultNews.Told, _turned[b].Id); }
        TurnBack(b);
    }

    /// <summary>A creature takes their place.</summary>
    private Beast? TurnInto(PersonDef p, Vector3 at, float yaw)
    {
        if (_region.Comes(Kind.Of(Attacks.Fighter(Content, p).Id), at.Down(), yaw, new(Errand.Person, p.Level, p.Id, p.Faction)) is not { } b) return null;
        b.Mind.Haven = r => r is Fighter f && Haven(f); b.Mind.Lingers = (float)Rules.DyingSeconds; _turned[b] = p; _afoot.Remove(p.Id); return b;
    }

    /// <summary>They are themselves again, where they are now, and walk back to their day.</summary>
    private void TurnBack(Beast b)
    {
        var p = _turned[b]; _turned.Remove(b); foreach (var f in _region.Fighters) { f.Fight.Leaves(b.Foe); f.Fight.Shared!.After.Remove(b.Foe); }
        b.Foe.Spared = true; b.Mind.Vanish(); _region.Healed(b); Walks(p, b.Feet, null);
    }

    private void Walks(PersonDef p, Vector3 from, Fighter? after)
    {
        if (_region.Folk.Day(p.Id) is not { } day) return; var to = after?.At ?? day.At(_region.Hour).At;
        _afoot[p.Id] = new() { Who = p, By = Paths.Through(from.Down(), to), Pace = after is null ? Strolls : GuardRuns, After = after, At = from, Yaw = _afoot.GetValueOrDefault(p.Id)?.Yaw ?? 0 };
    }

    private void Step(Afoot a)
    {
        if (_region.Raids.On(a.Who.Id) is not null || _region.Quests.On(a.Who.Id) is not null) { _afoot.Remove(a.Who.Id); return; }
        if (a.After is { } f && (!f.Here || f.Gone || !f.Fight.Alarmed)) { Walks(a.Who, a.At, null); return; }
        a.Gone += a.Pace * (float)PlayedRegion.Seconds; var (at, way) = a.By.After(a.Gone); var land = _region.Map.Land; a.At = land.On(at) with { Y = land.Under(land.On(at)) }; a.Yaw = Flat.YawTo(way); if (!a.Walks && a.After is null) _afoot.Remove(a.Who.Id);
    }

    // ---- the guards ----------------------------------------------------------------------------------

    /// <summary>Nobody runs farther than this for help.</summary>
    private const float FarHelp = 500;
    /// <summary>The guards of Dawnwick, and of the town that lies here, who are on their feet and have no fight and no raid on their hands.</summary>
    private IEnumerable<(PersonDef Who, Vector3 At)> Guards(Vector2 at) => _region.Folk.Close(at).Where(p => Attacks.IsGuard(p) && Free(p.Id) && _region.Raids.On(p.Id) is null).Select(p => (Who: p, At: _region.Folk.At(p))).Where(p => p.At is not null).Select(p => (p.Who, p.At!.Value));
    private (PersonDef Who, Vector3 At)? NearestGuard(Vector3 to) { (PersonDef, Vector3)? best = null; var near = FarHelp; foreach (var g in Guards(to.Down())) if (Vector3.Distance(g.At, to) is var gap && gap < near) { near = gap; best = g; } return best; }

    /// <summary>To the nearest guard, or home if there is none.</summary>
    private void SendForHelp(Beast b) => b.Mind.RunAlong(Paths.Through(b.At, NearestGuard(b.Feet)?.At.Down() ?? _region.Folk.Day(_turned[b].Id)?.Night.At ?? _region.Map.Town));

    private void Comes(PersonDef guard, Vector3 at, Fighter f)
    {
        if (TurnInto(guard, at, Flat.YawTo(f.At - at.Down())) is not { } b) return; f.Fight.Shared!.After.Add(b.Foe); b.Mind.Provoke(f);
    }

    /// <summary>Guards on duty nearby run up and fight. Each goes for whoever is nearest.</summary>
    private void StepGuards()
    {
        var wanted = _region.Fighters.Where(f => f.Here && !f.Gone && f.Fight.Alarmed && !f.Fight.Fallen).ToList(); if (wanted.Count == 0) return;
        foreach (var (p, at) in wanted.SelectMany(f => Guards(f.At)).DistinctBy(g => g.Who.Id).ToList())
        {
            var f = wanted.MinBy(f => Vector3.Distance(f.Feet, at))!; var gap = Vector3.Distance(f.Feet, at); var runs = _afoot.GetValueOrDefault(p.Id)?.After is not null;
            if (gap >= (runs ? Rules.LoseMeters : Rules.GuardsMeters)) { if (runs) Walks(p, at, null); }
            else if (gap < GuardMeets) Comes(p, at, f); else if (!runs || _region.Now >= Of(f).MarchAgain) Walks(p, at, f);
        }
        foreach (var f in wanted) if (_region.Now >= Of(f).MarchAgain) Of(f).MarchAgain = _region.Now + 1.5;
        // One who already fights somebody else minds everybody the guards are after.
        foreach (var (b, p) in _turned) if (b.Solid && Attacks.IsGuard(p)) foreach (var f in wanted) if (Vector3.Distance(f.Feet, b.Feet) < Factions.Patrols.GuardMeters) f.Fight.Shared!.After.Add(b.Foe);
        foreach (var b in _region.Beasts) if (b.Kind == Kind.Battlemage && b.Solid && !b.Angry && !b.Foe.GaveUp && wanted.Find(f => Vector2.Distance(f.At, _region.Map.Town) < _region.Map.TownRadius - 3 && Vector3.Distance(f.Feet, b.Feet) < Rules.GuardsMeters) is { } near) b.Mind.Provoke(near);
    }

    /// <summary>Whether the guards are still after a player, until that player is far from them all.</summary>
    private void StepAlarm(Fighter f)
    {
        if (!f.Fight.Alarmed) return; var h = Of(f); if (f.Fight.Fallen) { f.Fight.CalmDown(); return; }
        var after = _afoot.Values.Where(a => a.After == f).Select(a => a.At).Concat(_turned.Where(t => t.Key.Foe.Alive && Attacks.IsGuard(t.Value) && Has(f, t.Key)).Select(t => t.Key.Feet)).Concat(_region.Beasts.Where(b => b.Kind == Kind.Battlemage && b.Angry && b.Target == f).Select(b => b.Feet)).ToList();
        if (after.Count > 0 && !h.Told) { Tell(f, AssaultNews.Alarm); h.Told = true; } h.Chased |= after.Count > 0;
        if (after.Exists(at => Vector3.Distance(at, f.Feet) < Rules.LoseMeters)) return;
        f.Fight.CalmDown(); _region.Tell(f, new Event(EventKind.Life, 0)); if (h.Chased && after.Count > 0) Tell(f, AssaultNews.Calm); else if (_region.Now > h.ShutTold) Tell(f, AssaultNews.Shut); h.ShutTold = _region.Now + 60;
        foreach (var (b, p) in _turned) if (b.Foe.Alive && Attacks.IsGuard(p) && Vector3.Distance(b.Feet, f.Feet) >= Rules.LoseMeters) f.Fight.Leaves(b.Foe);
    }

    /// <summary>Guards at their posts go for whoever is hunted by those who run their town.</summary>
    private void StepHunted(Fighter f)
    {
        if (f.Fight.Alarmed || f.Fight.Fallen || Soulbound.Rules.Patrols.Sheltered(f.Life) || _region.Raids.Stops(f) || Reputation.TierOf(f.Life, Reputation.RulerHere(f.Life)) != Tier.Hunted || Haven(f)) return;
        foreach (var (p, at) in Guards(f.At).ToList()) if (Vector3.Distance(at, f.Feet) < Factions.Patrols.GuardMeters) { if (!f.Fight.InFight) Tell(f, AssaultNews.Knows); Comes(p, at, f); }
    }

    // ---- a fine ----------------------------------------------------------------------------------------

    /// <summary>A guard who has seen something asks for a fine. Whoever is asked has some time to answer.</summary>
    private void StepFine(Fighter f)
    {
        var h = Of(f); if (f.Fight.Fine == 0 || f.Fight.Fallen || f.Fight.Alarmed) { h.Asks = null; return; }
        var foes = _turned.Keys.Where(b => b.Foe.Fights && Has(f, b)).ToList();
        if (h.Asks is null)
        {
            var fighting = f.Fight.InFight && foes.Count > 0; if (f.Adrift || !fighting && !f.Quiet || NearestGuard(f.Feet) is not { } guard || Vector3.Distance(guard.At, f.Feet) > 2 * Factions.WitnessMeters) return;
            h.Asks = new(guard.Who, _region.Now + AnswerSeconds, f.At); if (f.Fight.Riding) f.Do(f.Fight.GetOff); _region.Tell(f, new Event(EventKind.Life, 0)); Tell(f, AssaultNews.Asks, guard.Who.Id, fighting ? 1 : 0);
        }
        foreach (var b in foes) if (b.Target == f || b.Target is null) b.NextAttack = Math.Max(b.NextAttack, _region.Now + 1);
        if (Vector2.Distance(f.At, h.Asks.At) > Stays) { f.Do(f.Fight.RaiseAlarm); _region.Tell(f, new Event(EventKind.Life, 0)); }
        else if (_region.Now >= h.Asks.Until) { f.Do(() => f.Fight.Do(new(SayKind.RefuseFine, h.Asks.Guard.Id), h.Asks.Guard, _region.WorldSeed)); LeadsOut(f); _region.Tell(f, new Event(EventKind.Life, 0)); }
    }

    private void LeadsOut(Fighter f) { Of(f).Asks = null; var (at, yaw) = TownOf(f)?.Outside ?? (_region.Map.Town + new Vector2(2.4f, -74), MathF.PI); f.Led(at, yaw); }

    // ---- what a player says ----------------------------------------------------------------------------

    /// <summary>What has to do with attacks. Null for everything else.</summary>
    internal Reply? Hears(Fighter f, Say s)
    {
        switch (s.What)
        {
            case SayKind.Attack: return Begin(f, s.Person) ? Reply.Yes : Reply.No;
            case SayKind.LastWord: return LastWords(f, s.Person) ? Reply.Yes : Reply.No;
            case SayKind.PayFine or SayKind.RefuseFine or SayKind.GoOn:
                var h = Of(f); if (h.Asks is not { } asked || asked.Guard.Id != s.Person) return Reply.No;
                if (s.What == SayKind.GoOn) { f.Do(f.Fight.RaiseAlarm); return Reply.Yes; }
                var reply = Reply.No; f.Do(() => reply = f.Fight.Do(s, asked.Guard, _region.WorldSeed)); if (reply.Done) h.Asks = null; if (reply.Done && s.What == SayKind.RefuseFine) LeadsOut(f); return reply;
            default: return null;
        }
    }

    private bool Begin(Fighter f, string post)
    {
        if (!Content.People.ById.ContainsKey(post) || !Free(post) || _region.Raids.Stops(f) || _region.Quests.On(post) is not null || !_region.Folk.Hears(f, post)) return false;
        var p = People.Now(f.Life, post); if (_region.Folk.At(p) is not { } at || f.Fight.MayAttack(p, Sacred(at)) != AttackUse.Done) return false;
        if (TurnInto(p, at, Flat.YawTo(f.At - at.Down())) is not { } b) return false; f.Fight.Shared!.After.Add(b.Foe); f.Do(() => f.Fight.Attack(p, Sacred(at), b.Foe)); b.Foe.Hp *= Frail;
        var fights = Attacks.FightsBack(Content, p); Tell(f, AssaultNews.Begins, post, fights ? 1 : 0); if (fights) b.Mind.Provoke(f); else SendForHelp(b); return true;
    }

    /// <summary>A player bends down to somebody who is dying. Each player hears it for themselves.</summary>
    private bool LastWords(Fighter f, string post)
    {
        if (!f.Fight.AtPeace || _turned.FirstOrDefault(t => t.Value.Id == post) is not { Key: { Foe.Hp: <= 0 } b, Value: { } p } || b.Mind.Buried || Vector3.Distance(b.Feet, f.Feet) > Bends + Leeway) return false;
        if (Losses.Unheard(f.Life, post) is not { } dead || !_region.Folk.Close(f.At).Any(o => Losses.Hears(f.Life, o, dead))) return false; f.Fight.HearLastWords(p); return true;
    }

    // ---- kept with the world ------------------------------------------------------------------------------

    internal void Write(BinaryWriter w) { w.Write(_lost.Count); foreach (var (key, d) in _lost) { w.Write(key); w.Write(d.Minute); w.Write(d.Followed); w.Write(d.Follower); } }
    internal void Read(BinaryReader r) { for (var n = r.ReadInt32(); n > 0; n--) _lost.Add(new(r.ReadString(), new Death { Minute = r.ReadDouble(), Mine = false, Followed = r.ReadDouble(), Follower = r.ReadInt32() })); }
}
