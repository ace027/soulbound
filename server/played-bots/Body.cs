using System.Numerics;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.PlayedBots;

/// <summary>What a test player wants this frame.</summary>
public struct Want
{
    public Vector2 Move;
    public bool Sprint, Attack, Guard, Dodge;
    public string? Skill;
    /// <summary>The number of a fallen player to help up, or -1.</summary>
    public int Help;
}

/// <summary>A test player's body: it runs, swings and dodges like the one in client/game/scripts/Player.cs, on flat ground and without looks. It answers at once, and tells the server what it did.</summary>
public sealed class Body(Link link, Map map)
{
    private readonly BodyNumbers _n = map.Player;
    private float _dodge, _shove, _wantSwing, _wantSkill;
    private Vector2 _dodgeWay, _shoveWay, _velocity;
    private string _skill = "";
    private (Swing Swing, float Age)? _swing;
    private (Seen At, float Age, float Seconds)? _strike;
    private double _helpUntil;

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
        foreach (var b in link.Beasts) if (b.Solid && (b.Angry || b.Foe.Def.AttacksFirst(Fight.Life)) && Vector2.Distance(b.At, At) < within) { within = Vector2.Distance(b.At, At); best = b; }
        return best;
    }

    /// <summary>A creature's blow, as the server settled it.</summary>
    public void Take(BlowOutcome came, Vector2 from) { _shoveWay = Flat.Unit(At - from); _shove = came switch { BlowOutcome.Parried => 1.5f, BlowOutcome.Blocked => 4, BlowOutcome.Slipped => 5, BlowOutcome.Hit => 6, _ => _shove }; }

    public void Step(float dt, Want want)
    {
        _dodge -= dt; _wantSwing -= dt; _wantSkill -= dt; _shove = Flat.Toward(_shove, 0, dt * 14);
        if (Down) { _swing = null; _strike = null; _dodge = 0; _velocity = Vector2.Zero; link.Stand(At, Yaw); return; }
        var move = want.Move; var hurry = false;
        if (want.Attack) _wantSwing = 0.28f;   // a press just before the last swing ends still counts
        if (want.Skill is { } skill) { _wantSkill = 0.28f; _skill = skill; }
        if (want.Help >= 0 && link.Time > _helpUntil) { link.Press(Press.Help, want.Help); _helpUntil = link.Time + Fighter.HelpSeconds + 0.5; }
        if (want.Dodge && Fight.StartDodge()) { _dodge = Dodging; _swing = null; _strike = null; _wantSwing = 0; _dodgeWay = move.LengthSquared() > 0.01f ? Flat.Unit(move) : Flat.Facing(Yaw); Yaw = Flat.YawTo(_dodgeWay); link.Press(Press.Dodge); }
        else if (_wantSkill > 0 && _dodge <= 0 && Skill()) { }
        else if (_wantSwing > 0 && _dodge <= 0 && Fight.StartSwing() is { } swing) Begin(swing, move);
        if (want.Guard && _dodge <= 0) { if (!Fight.Guarding) { Fight.RaiseGuard(); if (Fight.Guarding) link.Press(Press.GuardUp); } }
        else if (Fight.Guarding) { Fight.LowerGuard(); link.Press(Press.GuardDown); }

        var speed = Vector2.Zero;
        if (_dodge > 0) speed = _dodgeWay * float.Lerp(_n.DodgeSlow, _n.DodgeFast, Math.Clamp(_dodge / Dodging, 0, 1));
        else if (_swing is { } s) speed = Swinging(s.Swing, s.Age + dt, dt, ref hurry);
        else if (_strike is { } k) speed = Striking(k.At, k.Age + dt, k.Seconds, dt, ref hurry);
        else if (Fight.Guarding) { speed = move * _n.Shuffle; if (Nearest(7) is { } foe) Yaw = Flat.Turn(Yaw, Flat.YawTo(foe.At - At), 14, dt); }
        else if (move.LengthSquared() > 0.01f) { speed = move * (want.Sprint && Fight.Sprint(dt) ? _n.Sprint : _n.Run) * (float)Fight.MoveMultiplier; Yaw = Flat.Turn(Yaw, Flat.YawTo(move), 13, dt); }
        _velocity = Vector2.Lerp(_velocity, speed, 1 - MathF.Exp(-(_dodge > 0 || _swing is not null || _strike is not null ? 40 : 14) * dt));
        var at = At + (_velocity + _shoveWay * _shove) * dt;
        foreach (var b in link.Beasts) if (b.Solid) { var off = at - b.At; var min = b.Kind.Bulk + 0.32f - 0.15f; if (off.Length() < min) at = b.At + (off.LengthSquared() < 1e-4f ? Flat.Facing(Yaw) : Vector2.Normalize(off)) * min; }
        At = map.Around(at, 0.32f); link.Stand(At, Yaw, hurry);
    }

    private void Begin(Swing swing, Vector2 move)
    {
        _swing = (swing, 0); _wantSwing = 0; var foe = Nearest(5.5f);
        if (foe is not null && (move.LengthSquared() < 0.01f || Vector2.Dot(Flat.Unit(move), Flat.Unit(foe.At - At)) > 0.1f)) Yaw = Flat.YawTo(foe.At - At); else if (move.LengthSquared() > 0.01f) Yaw = Flat.YawTo(move);
        link.Press(Press.Swing);
    }

    private Vector2 Swinging(Swing swing, float age, float dt, ref bool hurry)
    {
        var hit = _n.HitAt[swing.Step] * (float)swing.Seconds; _swing = age >= swing.Seconds ? null : (swing, age); if (age >= hit && age - dt < hit) hurry = true;
        if (age > hit) return Vector2.Zero;
        // Close the gap before the blade arrives, but never push into the foe.
        var foe = Nearest(5.5f); var room = foe is null ? 1.1f : Math.Clamp(Vector2.Distance(foe.At, At) - foe.Kind.Bulk - 0.75f - (float)Fight.Reach, 0, 2.4f);
        return Flat.Facing(Yaw) * MathF.Min(room / MathF.Max(hit - age, 0.05f), 11 * (float)Fight.Quicker);
    }

    private bool Skill()
    {
        if (_skill == "battle_cry")
        {
            var heard = link.Beasts.Where(b => b.Solid && b.Angry && Vector2.Distance(b.At, At) < Fight.ReachOf(_skill)).Select(b => b.Foe).ToList(); var use = Fight.StartSkill(_skill, heard); if (use == SkillUse.Busy) return false;
            _wantSkill = 0; if (use != SkillUse.Started) return false;
            _swing = null; link.Press(Press.Skill, 0, _skill); return true;
        }
        if (Nearest(_n.StrikeFrom) is not { } target) { _wantSkill = 0; return false; }
        var began = Fight.StartSkill(_skill, [target.Foe]); if (began == SkillUse.Busy) return false;
        _wantSkill = 0; if (began != SkillUse.Started) return false;
        _swing = null; _wantSwing = 0; _strike = (target, 0, (float)Fight.CurrentTechnique!.Seconds); Yaw = Flat.YawTo(target.At - At); link.Press(Press.Skill, target.View.Number, _skill);
        return true;
    }

    private Vector2 Striking(Seen foe, float age, float seconds, float dt, ref bool hurry)
    {
        var hit = _n.StrikeAt; _strike = age >= seconds ? null : (foe, age, seconds); if (age >= hit && age - dt < hit) hurry = true;
        if (age < _n.StrikeWind && foe.Solid) Yaw = Flat.Turn(Yaw, Flat.YawTo(foe.At - At), 9, dt);
        if (!foe.Solid || age < _n.StrikeWind - 0.12f || age > hit) return Vector2.Zero;
        return Flat.Facing(Yaw) * MathF.Min(MathF.Max(0, Vector2.Distance(foe.At, At) - foe.Kind.Bulk - 0.75f) / MathF.Max(hit - age, 0.03f), 22);
    }
}
