using System.Numerics;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.PlayedBots;

/// <summary>What a test player wants this frame.</summary>
public struct Want
{
    public Vector2 Move;
    public bool Sprint, Attack, Guard, Dodge, Gift;
    /// <summary>The button for heavy attacks is down.</summary>
    public bool Heavy;
    /// <summary>Whom the birthright is meant for. Null for the nearest.</summary>
    public Seen? GiftOn;
    /// <summary>Drink something that heals.</summary>
    public bool Take;
    public string? Skill;
    /// <summary>The number of a fallen player to help up, or -1.</summary>
    public int Help;
    /// <summary>A creature that kneels, to let it go.</summary>
    public Seen? Spare;
    /// <summary>Or to strike it down.</summary>
    public Seen? Betray;
}

/// <summary>A test player's body: it runs, swings and dodges like the one in client/game/scripts/Player.cs, on flat ground and without looks. It answers at once, and tells the server what it did.</summary>
public sealed class Body(Link link, Map map)
{
    private readonly BodyNumbers _n = map.Player;
    private float _dodge, _shove, _wantSwing, _wantSkill;
    private Vector2 _dodgeWay, _shoveWay, _velocity;
    private string _skill = "";
    private (Swing Swing, float Age)? _swing;
    private (Seen At, float Age, float Seconds, float Wind, float Lands)? _strike;
    private bool _shot;
    private float _leap;
    private Vector2 _leapWay;
    private readonly List<(double At, Vector2 Place)> _path = [];
    private Vector2 _anchor;
    private double _helpUntil, _sparedAt = -1;
    private Seen? _betrays;

    public Vector2 At { get; private set; }
    public float Yaw { get; private set; }
    public LiveCombat Fight => link.Fight!;
    public bool Down => link.Me is not { Health: > 0 };
    private float Dodging => (float)Fight.Life.Content.Config.Assumed.LiveCombat.DodgeSeconds;

    /// <summary>The server has put the body somewhere.</summary>
    public void Place(Vector2 at) => At = at;

    public Seen? Nearest(float within)
    {
        Seen? best = null;
        foreach (var b in link.Beasts) if (b.Solid && (b == _betrays || !b.GaveUp && (b.Angry || b.Foe.Def.AttacksFirst(Fight.Life))) && Vector2.Distance(b.At, At) < within) { within = Vector2.Distance(b.At, At); best = b; }
        return best;
    }

    /// <summary>A creature's blow, as the server settled it.</summary>
    public void Take(BlowOutcome came, Vector2 from) { _shoveWay = Flat.Unit(At - from); _shove = came switch { BlowOutcome.Parried => 1.5f, BlowOutcome.Blocked => 4, BlowOutcome.Slipped => 5, BlowOutcome.Hit => 6, _ => _shove }; }

    public void Step(float dt, Want want)
    {
        _dodge -= dt; _wantSwing -= dt; _wantSkill -= dt; _shove = Flat.Toward(_shove, 0, dt * 14);
        if (Down) { _swing = null; _strike = null; _dodge = 0; _velocity = Vector2.Zero; link.Stand(At, Yaw); return; }
        var move = want.Move; var hurry = false; _betrays = want.Betray;
        if (want.Spare is { } kneels && link.Time > _sparedAt) { link.Press(Press.Spare, kneels.View.Number); _sparedAt = link.Time + 0.5; }
        if (want.Attack) _wantSwing = 0.28f;   // a press just before the last swing ends still counts
        if (want.Skill is { } skill) { _wantSkill = 0.28f; _skill = skill; }
        if (want.Help >= 0 && link.Time > _helpUntil) { link.Press(Press.Help, want.Help); _helpUntil = link.Time + Fighter.HelpSeconds + 0.5; }
        if (want.Dodge && Fight.StartDodge()) { _dodge = Dodging; _swing = null; _strike = null; _wantSwing = 0; _dodgeWay = move.LengthSquared() > 0.01f ? Flat.Unit(move) : Flat.Facing(Yaw); Yaw = Flat.YawTo(_dodgeWay); link.Press(Press.Dodge); }
        else if (_wantSkill > 0 && _dodge <= 0 && Skill()) { }
        else if (_wantSwing > 0 && _dodge <= 0 && Fight.StartSwing() is { } swing) Begin(swing, move);
        else if (Fight.HeavyHeld) { var full = Fight.HeavyCharge >= 1; if (!want.Heavy && !want.Guard && Fight.LetHeavyGo() is { } heavy) Begin(heavy, move, full); }
        else if (want.Heavy && !want.Guard && _dodge <= 0 && _leap <= 0 && Fight.StartHeavy() == SkillUse.Started) { _swing = null; link.Press(Press.HeavyUp); }
        if (want.Take && _dodge <= 0 && _swing is null && _strike is null && !Fight.Casting && Fight.Belt.FirstOrDefault(id => Fight.Life.Content.Materials[id].Use is { Health: > 0, Trap: false, Potion: true }) is { } drink && Fight.Use(drink) == ItemUse.Done) link.Press(Press.Take, 0, drink);
        if (want.Gift) Gift(move, want.GiftOn);
        if (want.Guard && _dodge <= 0) { if (!Fight.Guarding) { Fight.RaiseGuard(); if (Fight.Guarding) link.Press(Press.GuardUp); } }
        else if (Fight.Guarding) { Fight.LowerGuard(); link.Press(Press.GuardDown); }

        var speed = Vector2.Zero;
        if (_leap > 0) { var by = MathF.Min(_leap, (float)(Fight.LeapMeters(_skill) / Fight.LeapSeconds(_skill)) * dt); _leap -= by; speed = _velocity = _leapWay * by / dt; if (_leap <= 0) _velocity = Vector2.Zero; }
        else if (_dodge > 0) speed = _dodgeWay * float.Lerp(_n.DodgeSlow, _n.DodgeFast, Math.Clamp(_dodge / Dodging, 0, 1));
        else if (_swing is { } s) speed = Swinging(s.Swing, s.Age + dt, dt, ref hurry);
        else if (_strike is { } k) speed = Striking(k, dt, ref hurry);
        else if (Fight.HeavyHeld) { speed = move * _n.Shuffle; if (Nearest(5.5f) is { } foe) Yaw = Flat.Turn(Yaw, Flat.YawTo(foe.At - At), 12, dt); }
        else if (Fight.Casting) { speed = move * _n.Shuffle; Casts(); }
        else if (Fight.Guarding) { speed = move * _n.Shuffle; if (Nearest(7) is { } foe) Yaw = Flat.Turn(Yaw, Flat.YawTo(foe.At - At), 14, dt); }
        else if (move.LengthSquared() > 0.01f) { speed = move * (want.Sprint && Fight.Sprint(dt) ? _n.Sprint : _n.Run) * (float)Fight.MoveMultiplier; Yaw = Flat.Turn(Yaw, Flat.YawTo(move), 13, dt); }
        _velocity = Vector2.Lerp(_velocity, speed, 1 - MathF.Exp(-(_dodge > 0 || _swing is not null || _strike is not null || Fight.Casting || Fight.HeavyHeld ? 40 : 14) * dt));
        var at = At + (_velocity + _shoveWay * _shove) * dt;
        foreach (var b in link.Beasts) if (b.Solid) { var off = at - b.At; var min = b.Kind.Bulk + 0.32f - 0.15f; if (off.Length() < min) at = b.At + (off.LengthSquared() < 1e-4f ? Flat.Facing(Yaw) : Vector2.Normalize(off)) * min; }
        At = map.Around(at, 0.32f); link.Stand(At, Yaw, hurry); _path.Add((link.Time, At)); if (_path.Count > 1200) _path.RemoveRange(0, 600);
    }

    /// <summary>The birthright's button, as in client/game/scripts/Gifts.cs.</summary>
    private void Gift(Vector2 way, Seen? on)
    {
        var target = on ?? Nearest(15); var use = Fight.NextGift(target?.Foe); if (use is GiftUse.None or GiftUse.NotReady or GiftUse.NoTarget) return; var from = At; var ago = use == GiftUse.Rewind ? link.Time - Fight.Value("seconds") : 0;
        var to = use switch { GiftUse.Blink => At + (way.LengthSquared() > 0.01f ? Flat.Unit(way) : Flat.Facing(Yaw)) * (float)Fight.Value("metres"), GiftUse.Swap => target!.At, GiftUse.ReturnToAnchor => _anchor, GiftUse.Rewind => _path.FindLast(p => p.At <= ago) is { At: > 0 } then ? then.Place : _path[0].Place, _ => At };
        if (use is GiftUse.Blink) to = map.Around(to, 0.32f); if (use == GiftUse.Swap && map.Safe(from)) return; if (use == GiftUse.SetAnchor) _anchor = At;
        link.Press(Press.Gift, target?.View.Number ?? Input.Nobody, to: to); if (use == GiftUse.Swap) link.Put(target!.View.Number, from); Fight.UseGift(target?.Foe); if (to != At) { At = to; _swing = null; _strike = null; _dodge = _leap = 0; _path.Clear(); }
    }

    private void Begin(Swing swing, Vector2 move, bool full = false)
    {
        _swing = (swing, 0); _wantSwing = 0; var foe = Nearest(5.5f);
        if (foe is not null && (move.LengthSquared() < 0.01f || Vector2.Dot(Flat.Unit(move), Flat.Unit(foe.At - At)) > 0.1f)) Yaw = Flat.YawTo(foe.At - At); else if (move.LengthSquared() > 0.01f) Yaw = Flat.YawTo(move);
        if (swing.Heavy) link.Press(Press.HeavyGo, full ? 1 : 0); else link.Press(Press.Swing, Input.Of(swing)); _shot = swing.Shot;
    }

    private Vector2 Swinging(Swing swing, float age, float dt, ref bool hurry)
    {
        var hit = (float)((swing.LandsAt ?? _n.HitAt[swing.Step]) * swing.Seconds); _swing = age >= swing.Seconds ? null : (swing, age); if (age >= hit && age - dt < hit) hurry = true;
        if (swing.Shot) { if (_shot && age >= hit) { _shot = false; Looses(); } return Vector2.Zero; }
        if (age > hit) return Vector2.Zero;
        // Close the gap before the blade arrives, but never push into the foe.
        var foe = Nearest(5.5f); var room = foe is null ? 1.1f : Math.Clamp(Vector2.Distance(foe.At, At) - foe.Kind.Bulk - 0.75f - (float)Fight.Reach, 0, 2.4f);
        return Flat.Facing(Yaw) * MathF.Min(room / MathF.Max(MathF.Max(hit - age, 0.05f), dt), 11 * (float)Fight.Quicker);
    }

    private bool Skill()
    {
        if (WillPlaces.All.Contains(_skill) || Fight.IsStance(Fight.SkillOf(_skill)))   // no blow, so it breaks nothing off
        {
            var stood = Fight.StartSkill(_skill, []); if (stood == SkillUse.Busy) return false; _wantSkill = 0; if (stood != SkillUse.Started) return false;
            link.Press(Press.Skill, Input.Nobody, _skill); return true;
        }
        if (Fight.ReachOf(_skill) > 0)
        {
            var flare = Fight.IsFlare(_skill); var heard = link.Beasts.Where(b => b.Solid && (b.Angry || flare && b.Foe.Def.AttacksFirst(Fight.Life)) && Vector2.Distance(b.At, At) - (flare ? b.Kind.Bulk : 0) < Fight.ReachOf(_skill)).Select(b => b.Foe).ToList(); var use = Fight.StartSkill(_skill, heard); if (use == SkillUse.Busy) return false;
            _wantSkill = 0; if (use != SkillUse.Started) return false;
            _swing = null; link.Press(Press.Skill, Input.Nobody, _skill); return true;
        }
        if (Fight.LeapMeters(_skill) is > 0 and var far)
        {
            var from = Nearest(12); if (Fight.StartSkill(_skill, []) is var leapt && leapt == SkillUse.Busy) return false; _wantSkill = 0; if (leapt != SkillUse.Started) return false;
            var back = _skill == "tactical_retreat"; _leapWay = from is null ? Flat.Facing(Yaw) : Flat.Unit(back ? At - from.At : from.At - At); _leap = (float)far; _swing = null; _strike = null; link.Press(Press.Skill, Input.Nobody, _skill); return true;
        }
        if (Fight.IsWoven(_skill) || Fight.LeavesTrail(_skill) || _skill is "mana_shield" or "shadow_meld")
        {
            if (Fight.StartSkill(_skill, []) is var cast && cast == SkillUse.Busy) return false; _wantSkill = 0; if (cast != SkillUse.Started) return false;
            _swing = null; link.Press(Press.Skill, Input.Nobody, _skill); return true;
        }
        if (Nearest(_n.StrikeFrom + (float)(Fight.StartsFarther(_skill) + (Fight.IsWave(_skill) ? Fight.ReachesFarther(_skill) : 0))) is not { } target) { _wantSkill = 0; return false; }
        var began = Fight.StartSkill(_skill, [target.Foe]); if (began == SkillUse.Busy) return false;
        _wantSkill = 0; if (began != SkillUse.Started) return false;
        _swing = null; _wantSwing = 0; var lands = _n.Strike(_skill); var by = (float)Fight.CurrentTechnique!.Sooner; _strike = (target, 0, (float)Fight.CurrentTechnique.Seconds, lands.Wind * by, lands.At * by); Yaw = Flat.YawTo(target.At - At); link.Press(Press.Skill, target.View.Number, _skill);
        return true;
    }

    /// <summary>A spell leaves the hand as soon as this player's own fight says it is ready.</summary>
    private void Casts() { var mends = Fight.Mends(Fight.CurrentTechnique!.Id); if (Fight.Release() is not null || mends && !Fight.Casting) Looses(); }
    private void Looses() { var to = Nearest(30); if (to is not null) Yaw = Flat.YawTo(to.At - At); link.Press(Press.Loose, to?.View.Number ?? Input.Nobody, "", to is null ? Flat.Facing(Yaw) : to.At - At); }

    private Vector2 Striking((Seen At, float Age, float Seconds, float Wind, float Lands) strike, float dt, ref bool hurry)
    {
        var (foe, before, seconds, wind, hit) = strike; var age = before + dt; _strike = age >= seconds ? null : strike with { Age = age }; if (age >= hit && before < hit) hurry = true;
        if (age < wind && foe.Solid) Yaw = Flat.Turn(Yaw, Flat.YawTo(foe.At - At), 9, dt);
        if (!foe.Solid || age < wind - 0.12f || age > hit || Fight.CurrentTechnique is { } own && Fight.IsWave(own.Id)) return Vector2.Zero;
        return Flat.Facing(Yaw) * MathF.Min(MathF.Max(0, Vector2.Distance(foe.At, At) - foe.Kind.Bulk - 0.75f) / MathF.Max(MathF.Max(hit - age, 0.03f), dt), 22);   // a slow frame never carries the body past the foe
    }
}
