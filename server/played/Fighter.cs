using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.Played;

public enum Press : byte { Swing = 1, GuardUp, GuardDown, Dodge, Jump, Skill, Help, Sneak, Stand }

/// <summary>Something a player began, at the moment they saw on their own screen.</summary>
/// <param name="Other">The creature a strike is meant for, or the player to help up.</param>
/// <param name="Skill">Which skill, for <see cref="Press.Skill"/>.</param>
public readonly record struct Input(int Number, Press What, double At, byte Other = 0, string Skill = "");

/// <summary>Where a player's own game says they stand.</summary>
public readonly record struct Spot(double At, Vector2 Place, float Yaw);

public enum Doing : byte { Nothing, Guard, Dodge, Swing, Strike, Cry, Jump, Help, Down }

/// <summary>
/// One player in the region. Their own game moves their body and says when each press was made; everything that counts is decided here, with the rules the game played alone uses.
/// Each player lives a little behind the server, by as much as their messages need. Their presses, the blows of creatures and their own blows are settled in the order of the player's own time, so a guard raised in time counts even if the message was on its way when the blow landed.
/// </summary>
public sealed class Fighter : IRival
{
    /// <summary>The longest the server waits for a player's side of things. A press that arrives later counts from this long before it arrived.</summary>
    public const double Patience = 0.2;
    /// <summary>Meters a body may be ahead of what its speed allows, for uneven steps, and the most that swings, dodges and shoves can add.</summary>
    private const float Slack = 0.6f, MostSlack = 4;
    public const float HelpMeters = 2;
    public const double HelpSeconds = 1;

    private readonly PlayedRegion _region;
    private readonly double _began;
    private readonly Queue<Spot> _steps = new();
    private readonly List<(double At, Input Press)> _presses = [];
    private readonly List<Falling> _coming = [];
    private readonly List<Spot> _been = [];
    private double _heardUntil, _lastPress, _jumpedAt = double.NegativeInfinity;
    private float _free = Slack;
    private (Swing Swing, double HitAt)? _swing;
    private (Beast At, double HitAt, string Skill)? _strike;
    private (Fighter Who, double Until)? _helping;

    public int Number { get; }
    public string Name { get; }
    public LiveCombat Fight { get; }
    public LifeState Life => Fight.Life;
    /// <summary>How far this player's time has been settled, in the region's time.</summary>
    public double Known { get; private set; }
    public Vector2 At { get; private set; }
    public float Yaw { get; private set; }
    public Vector2 Velocity { get; private set; }
    public bool Still => Velocity.Length() < 0.3f;
    /// <summary>Whether their body is in the world. Someone whose connection is lost stays until the fight is over.</summary>
    public bool Here { get; private set; } = true;
    /// <summary>The connection is lost, and nobody holds the body.</summary>
    public bool Adrift { get; private set; }
    private double _adriftSince, _goneSince;
    /// <summary>How often the server put the body back. Steps from before the player heard of it are ignored.</summary>
    public int Moved { get; private set; }
    public int LastInput { get; private set; }
    /// <summary>Things that would bring somebody back.</summary>
    public int Potions => Life.Belongings?.Goods.Where(g => Life.Content.Materials[g.Key].Use?.Revives > 0).Sum(g => g.Value) ?? 0;
    public Doing Doing { get; private set; }
    /// <summary>Which swing of the chain, while it swings.</summary>
    public int Step => _swing?.Swing.Step ?? 0;
    public double DoingSince { get; private set; }
    public float Lift(double at) { var t = (float)(at - _jumpedAt); return t < 0 || t > 5 ? 0 : MathF.Max(0, _region.Map.Player.JumpSpeed * t - _region.Map.Player.Gravity * t * t / 2); }

    internal Fighter(PlayedRegion region, int number, string name, LiveCombat fight, Vector2 at)
    {
        _region = region; Number = number; Name = name; Fight = fight; At = at; Known = _lastPress = _heardUntil = _began = region.Now; _been.Add(new(Known, at, 0));
    }

    // ---- what creatures see of them ----

    Vector3 IRival.At => At.Up();
    bool IRival.Down => Fight.Fallen;
    bool IRival.Attacking => Doing is Doing.Swing or Doing.Strike or Doing.Cry;
    float IRival.Lift => Lift(Known);
    bool IRival.Fights(Foe foe) => Fight.Foes.Contains(foe);
    void IRival.Engage(Foe foe) => Do(() => Fight.Engage(foe));
    void IRival.Provoked(Foe foe) => Do(() => Fight.Engage(foe));

    private LiveCombatAssumed Live => Life.Content.Config.Assumed.LiveCombat;

    /// <summary>
    /// Call into this player's fight. Creatures are shared, but each fight thinks they are its own: it sets when they may strike next, and wounds them. So the creatures' own waits are lent to it and put back, and what it did to them is written down. What they suffer from is their own, by the region's time.
    /// </summary>
    internal void Do(Action what)
    {
        Span<double> health = stackalloc double[_region.Beasts.Count]; Span<bool> fought = stackalloc bool[_region.Beasts.Count]; var toOwn = Fight.Shared!.Ahead = Fight.Time - Known;
        foreach (var b in _region.Beasts) { health[b.Number] = b.Foe.Hp; fought[b.Number] = b.Fought; b.Foe.NextAttack = b.NextAttack + toOwn; }
        what();
        foreach (var b in _region.Beasts)
        {
            // The first to fight it gives it the usual moment before its first blow. Nobody who joins later does.
            if (!fought[b.Number] && b.Foe.NextAttack != b.NextAttack + toOwn) b.NextAttack = b.Foe.NextAttack - toOwn;
            if (Fight.Shared.Woken.Remove(b.Foe)) b.NextAttack = Math.Min(b.NextAttack, Known);   // it acts again at once
            b.Held(Known);
            if (b.Foe.Hp < health[b.Number]) _region.Wounded(b, this, health[b.Number] - Math.Max(0, b.Foe.Hp));
        }
    }

    // ---- what arrives -----------------------------------------------------------------

    /// <summary>A message from the player's game: where it stands at a moment of its own time, and what was pressed until then. Every message repeats what the server hasn't confirmed, so one that is newer has everything an older one had.</summary>
    internal void Hear(double arrived, Spot now, int moved, IEnumerable<Input> presses)
    {
        double Fair(double at) => Math.Clamp(double.IsFinite(at) ? at : arrived, arrived - Patience, arrived);
        // An honest message has every press until the moment it speaks of, so nothing new can be older than the message before.
        _lastPress = Math.Max(_lastPress, _heardUntil);
        foreach (var p in presses) if (p.Number == LastInput + 1) { LastInput++; _lastPress = Math.Max(_lastPress, Fair(p.At)); _presses.Add((_lastPress, p with { At = _lastPress })); }
        _heardUntil = Math.Max(_heardUntil, Fair(now.At)); if (moved == Moved && float.IsFinite(now.Place.X + now.Place.Y + now.Yaw)) _steps.Enqueue(now with { At = _heardUntil });
    }

    /// <summary>Someone holds the body again, or for the first time.</summary>
    /// <param name="anew">With a game that has just started and counts its presses from 1.</param>
    internal void Hold(bool anew)
    {
        if (anew) { _presses.Clear(); _steps.Clear(); LastInput = 0; Moved++; }
        Adrift = false; if (Here) return;
        if (Fight.Fallen) Fight.PassedWhileAway(_region.Now - _goneSince);   // a fallen body keeps its real hour, and nobody heals by going away
        Known = _heardUntil = _lastPress = _region.Now; Here = true; _been.Clear(); _been.Add(new(Known, At, Yaw));
    }

    /// <summary>The connection is lost.</summary>
    internal void LetGo() { if (Adrift) return; Adrift = true; _adriftSince = _region.Now; _presses.Add((_region.Now, new Input(0, Press.GuardDown, _region.Now))); Velocity = Vector2.Zero; }

    /// <summary>Whether a body nobody holds goes away now: when its fight is over, or after a minute.</summary>
    internal bool Leaves(double after) => Here && Adrift && (_region.Now - _adriftSince >= after || !Fight.InFight && !_region.Beasts.Exists(b => b.Target == this) && _coming.Count == 0);
    internal void Leave() { Here = false; _goneSince = _region.Now; _coming.Clear(); _swing = null; _strike = null; _helping = null; }

    internal void Await(Falling blow) { if (Here && !Fight.Fallen && (blow.Aimed == this || Vector2.Distance(At, blow.From) < 25)) _coming.Add(blow); }

    // ---- the player's own time ------------------------------------------------------------

    /// <summary>Settle everything up to the moment the player's messages cover, but never stay behind by more than <see cref="Patience"/>.</summary>
    internal void Catch(double now)
    {
        if (!Here) return;
        var to = Math.Max(Known, Math.Max(Math.Min(_heardUntil, now), now - Patience));
        while (Next() is var (at, what) && at <= to) { Pass(at); what(); }
        Pass(to);
        if (Doing is Doing.Dodge && !Fight.Dodging || Doing is Doing.Swing && _swing is null && Fight.CurrentSwing is null || Doing is Doing.Strike && Fight.CurrentTechnique is null || Doing is Doing.Cry && Known > DoingSince + Live.BattleCrySeconds || Doing is Doing.Guard && !Fight.Guarding || Doing is Doing.Jump && Lift(Known) <= 0) Shows(Doing.Nothing);
    }

    private (double, Action)? Next()
    {
        (double At, Action What)? first = null;
        void Or(double at, Action what) { if (first is null || at < first.Value.At) first = (at, what); }   // of two at the same moment the first one asked for comes first
        if (_steps.TryPeek(out var step)) Or(step.At, () => StepTo(_steps.Dequeue()));
        if (_presses.Count > 0) Or(_presses[0].At, () => { var p = _presses[0].Press; _presses.RemoveAt(0); Begin(p); });
        if (_swing is { } s) Or(s.HitAt, SwingHits);
        if (_strike is { } k) Or(k.HitAt, StrikeHits);
        foreach (var b in _coming) Or(b.At, () => { _coming.Remove(b); Meet(b); });
        if (_helping is { } h) Or(h.Until, HelpUp);
        return first;
    }

    private void Pass(double to)
    {
        var dt = to - Known; if (dt <= 0) return;
        EncounterSummary? end = null; Do(() => { end = Fight.Advance(dt); Known = to; }); if (end is not null) _region.Over(this, end);
    }

    private void Shows(Doing what) { Doing = what; DoingSince = Known; }

    // ---- moving ----------------------------------------------------------------------------

    private void StepTo(Spot s)
    {
        var last = _been[^1]; var dt = (float)(s.At - last.At); var body = _region.Map.Player; var far = Vector2.Distance(s.Place, last.Place);
        if (Fight.Fallen) return;
        var speed = far > dt * body.Run * 1.1f + 0.05f && _free <= Slack && dt > 0 && !Fight.Sprint(dt) ? body.Run : body.Sprint * (float)Fight.SprintMultiplier;
        if (Fight.CurrentSwing is not null || Fight.CurrentTechnique is not null) speed = body.Shuffle;   // the lunge has its own meters
        var may = _free + speed * (float)Fight.MoveMultiplier * dt;
        if (far > may || _region.Map.Within(s.Place) != s.Place) { _been.Add(last with { At = Math.Max(s.At, last.At) }); Moved++; _region.Refused(this); return; }   // it stood there meanwhile, so refused steps don't save up for a leap
        _free = Math.Min(may - far, Math.Max(Slack, _free));
        if (dt > 1e-4f) Velocity = (s.Place - last.Place) / dt;
        At = s.Place; Yaw = s.Yaw; if (dt <= 0) _been[^1] = s; else _been.Add(s); if (_been.Count > 64) _been.RemoveRange(0, 32);
    }

    /// <summary>Something pushed the body, or let it leap.</summary>
    private void Loose(float meters) => _free = Math.Min(MostSlack, _free + meters);

    /// <summary>Where the player stood at a moment, by the steps the server accepted.</summary>
    public Spot Where(double at)
    {
        for (var i = _been.Count - 1; i >= 0; i--)
        {
            if (_been[i].At > at) continue; if (i == _been.Count - 1) return _been[i];
            var (a, b) = (_been[i], _been[i + 1]); var share = (float)((at - a.At) / (b.At - a.At)); return new(at, Vector2.Lerp(a.Place, b.Place, share), b.Yaw);
        }
        return _been[0];
    }

    // ---- presses ------------------------------------------------------------------------------

    private void Begin(Input p)
    {
        if (p.What != Press.Stand) _helping = null;
        bool worked = true, busy = p.What is Press.Swing or Press.GuardUp or Press.Dodge;
        switch (p.What)
        {
            case Press.Swing:
                Swing? swing = null; Do(() => swing = Fight.StartSwing()); if (swing is null) { worked = false; break; }
                _swing = (swing, Known + _region.Map.Player.HitAt[swing.Step] * swing.Seconds); _strike = null; Loose(2.4f); Shows(Doing.Swing);
                break;
            case Press.GuardUp: Do(Fight.RaiseGuard); if (worked = Fight.Guarding) Shows(Doing.Guard); break;
            case Press.GuardDown: Do(Fight.LowerGuard); break;
            case Press.Dodge: Do(() => worked = Fight.StartDodge()); if (worked) { _swing = null; _strike = null; Loose(0.8f); Shows(Doing.Dodge); } break;
            case Press.Jump: worked = !Fight.Fallen && !Fight.Guarding && !Fight.Dodging && _swing is null && _strike is null && Lift(Known) <= 0; if (worked) { _jumpedAt = Known; Shows(Doing.Jump); } break;
            case Press.Sneak or Press.Stand: Do(() => Fight.Sneak(p.What == Press.Sneak)); break;
            case Press.Skill: var use = UseSkill(p); worked = use == SkillUse.Started; busy = use == SkillUse.Busy; break;
            case Press.Help:
                var who = _region.Fighters.Find(f => f.Number == p.Other); worked = who is not null && Reaches(who); if (worked) { _helping = (who!, Known + HelpSeconds); Shows(Doing.Help); }
                break;
            default: worked = false; break;
        }
        if (worked) return;
        // The player's clock and this one can differ by a hair, so a press just before the last thing ended is tried again for a moment.
        if (busy && Known - p.At < 0.1 && !Fight.Fallen) { _presses.Insert(0, (Known + 0.01, p)); return; }
        _region.Tell(this, new Event(EventKind.Refused, p.Number)); _region.Count(this, p.What);
    }

    private SkillUse UseSkill(Input p)
    {
        var use = SkillUse.NotKnown;
        if (p.Skill == "battle_cry")
        {
            var heard = _region.Beasts.Where(b => b.Solid && b.Angry && Vector2.Distance(b.At, At) < Live.BattleCryMeters).Select(b => b.Foe).ToList();
            Do(() => use = Fight.StartSkill(p.Skill, heard)); if (use == SkillUse.Started) Shows(Doing.Cry);
        }
        else if (p.Skill == "power_strike" && _region.Beasts.Find(b => b.Number == p.Other) is { Solid: true } target && Vector2.Distance(target.At, At) < _region.Map.Player.StrikeFrom + 1)
        {
            Do(() => use = Fight.StartSkill(p.Skill, [target.Foe]));
            if (use == SkillUse.Started) { _strike = (target, Known + _region.Map.Player.StrikeAt, p.Skill); Loose(3); Shows(Doing.Strike); }
        }
        if (use == SkillUse.Started) _swing = null;
        return use;
    }

    private bool Reaches(Fighter who) => who != this && who.Here && who.Fight.Fallen && !who.Fight.LifeOver && !Fight.Fallen && Potions > 0 && Vector2.Distance(who.At, At) <= HelpMeters;

    private void HelpUp()
    {
        var who = _helping!.Value.Who; _helping = null; Shows(Doing.Nothing); if (!Reaches(who)) return;
        var up = false; who.Do(() => up = who.Fight.Revive()); if (!up) return;
        var bag = Life.Belongings!.Goods; var used = bag.Keys.First(id => Life.Content.Materials[id].Use?.Revives > 0); if (--bag[used] == 0) bag.Remove(used); _region.Tell(this, new Event(EventKind.Life, 0));
        who.Shows(Doing.Nothing); who._free = Slack; _region.Raised(who, this);
    }

    // ---- blows ----------------------------------------------------------------------------------

    private (Vector2 Place, float Yaw) Now() { var s = Where(Known); return (s.Place, s.Yaw); }

    private bool Hits(Beast b, Vector2 place, float yaw, float reach) { var to = b.Where(Known) - place; return b.Solid && to.Length() - b.Kind.Bulk <= reach && Flat.Off(yaw, to) <= _region.Map.Player.SwingHalfAngle; }

    private void SwingHits()
    {
        var swing = _swing!.Value.Swing; _swing = null; var (place, yaw) = Now();
        foreach (var b in _region.Beasts.Where(b => Hits(b, place, yaw, _region.Map.Player.SwingReach + (float)Fight.Reach - 0.6f)).ToList())
        {
            var damage = 0.0; Do(() => damage = Fight.SwingLands(b.Foe, Flat.Off(b.Yaw, place - b.At))); if (damage <= 0) continue;
            _region.Tell(this, new Event(EventKind.Hit, b.Number, (float)damage, swing.Step, Fight.CriticalBlow ? 1 : 0)); b.Hurt(this, place, swing.Step); if (swing.Staggers) b.Thrown(Known);
        }
    }

    private void StrikeHits()
    {
        var (b, _, skill) = _strike!.Value; _strike = null; var (place, yaw) = Now(); if (!Hits(b, place, yaw, _region.Map.Player.SwingReach + (float)Fight.Reach)) return;
        var damage = 0.0; Do(() => damage = Fight.TechniqueLands(b.Foe, Flat.Off(b.Yaw, place - b.At))); if (damage <= 0) return;
        _region.Tell(this, new Event(EventKind.Hit, b.Number, (float)damage, 3, Fight.CriticalBlow ? 1 : 0)); b.Hurt(this, place, 2); if (Fight.Staggers(skill)) b.Thrown(Known);
    }

    /// <summary>A creature's blow lands, and what the player was doing at that moment decides what comes of it.</summary>
    private void Meet(Falling blow)
    {
        var foe = blow.By.Foe; var place = Where(blow.At).Place; var reaches = blow.Move.Reaches(blow.From, blow.Yaw, place) && Lift(blow.At) < 1.1f;
        if (blow.Stopped || Fight.Fallen || !reaches && blow.Aimed != this) return;
        Blow? came = null; Do(() => { Fight.Engage(foe); foe.NextAttack = double.NegativeInfinity; came = Fight.FoeStrikes(foe, reaches, blow.Move.Melee); });
        if (came is not { } b) return;
        _region.Struck(this, blow, b);
        if (b.Outcome == BlowOutcome.Parried && blow.Move.Melee) blow.By.Parried(b.Staggers, blow.At);
        if (b.Outcome is BlowOutcome.Parried or BlowOutcome.Blocked or BlowOutcome.Hit) Loose(1.3f);
        if (b.Outcome is BlowOutcome.Hit or BlowOutcome.Blocked) _helping = null;
        if (Fight.Fallen) { _swing = null; _strike = null; _presses.Clear(); _coming.Clear(); Velocity = Vector2.Zero; Shows(Doing.Down); }
    }
}
