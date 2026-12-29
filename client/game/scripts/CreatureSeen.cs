using System;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>With "--join" a creature has no mind of its own here: it shows what the server says about it.</summary>
public sealed partial class Creature
{
    private Mood _told;
    private double _blowTold = -1;
    private int _turnTold = -1;
    private double _hpTold;

    /// <summary>The server spoke of the player's life again.</summary>
    internal void Take(LiveCombat fight) => _fight = fight;

    /// <summary>Stand and look as this player's end of the line says. Moods have the same places in both lists.</summary>
    /// <param name="time">The time on this player's screen.</param>
    internal void Follow(Seen seen, double time, float dt)
    {
        var v = seen.View; var fresh = v.Turn != _turnTold; Foe = seen.Foe; _mood = (Mood)(int)v.Mood; _angered = seen.Angry;
        var at = World.On(seen.At.X, seen.At.Y); var off = Flat(at - Position).Length();
        if (fresh) { _turnTold = v.Turn; _hpTold = v.Health; _told = Mood.Rest; _sink = _dead = 0; Model.Position = Vector3.Zero; _mark.Visible = false; Thaw(); Show(Kind.Rests[0], 0); }
        var gap = Flat(_player.Position - at).Length(); Visible = gap <= Asleep * 1.2f || Angry;
        Position = fresh || off > 3 ? at : World.On(Mathf.Lerp(Position.X, at.X, 1 - Mathf.Exp(-22 * dt)), Mathf.Lerp(Position.Z, at.Z, 1 - Mathf.Exp(-22 * dt)));
        if (fresh) Yaw = v.Yaw; else TurnToward(v.Yaw, 12, dt);
        var fast = (float)v.Velocity.Length(); var began = _mood != _told; _told = _mood; if (v.Health < _hpTold - 0.01) Flash(Colors.White, 0.45f); _hpTold = v.Health;
        if (v.Marked) { var m = Kind.Moves[v.Move]; if (v.BlowAt != _blowTold && _mood == Mood.WindUp) { _blowTold = v.BlowAt; _move = m; _impact = m.Impact; Show(m.WindClip, 0.08f, m.WindSpeed); Flash(m.Tint, 0.35f); _mark.Visible = true; } }
        switch (_mood)
        {
            case Mood.WindUp:
                var under = new Vector3(v.MarkAt.X, 0, v.MarkAt.Y); if (_mark.Lies is var (lies, yaw) && (Flat(lies - under).Length() > 0.02f || Mathf.Abs(Mathf.AngleDifference(yaw, v.MarkYaw)) > 0.01f)) Lay(under, v.MarkYaw);
                _timer = (float)(v.BlowAt - time) - _impact; _mark.Visible = true; _mark.Fill(Mathf.Clamp(1 - (float)(v.BlowAt - time) / (_move.WindUp + _impact), 0, 1));
                break;
            case Mood.Strike:
                if (began) Strikes();
                var after = (float)(time - v.BlowAt); _struck = after >= 0; _timer = _move.Seconds - _impact - after; _mark.Fill(1, Mathf.Clamp(1 - after * 6, 0, 1)); if (after > 0.17f) _mark.Visible = false;
                break;
            case Mood.Dead:
                if (began) { Show("down", 0.06f); _dead = 0; }
                _dead += dt; if (_dead > 1.8f) { _sink += dt * 0.35f; Model.Position = new Vector3(0, -_sink, 0); }
                if (_dead > 4) Visible = false;
                break;
            case Mood.Hurt: if (began) Show("hurt", 0.03f); break;
            case Mood.Stagger: if (began) Show(Kind.Daze, 0.03f, Kind.DazeSeconds / (float)_fight.Life.Content.Config.Assumed.LiveCombat.StaggerSeconds); break;
            default:
                if (fast < 0.25f) Show(_mood is Mood.Rest or Mood.Roam ? Kind.Rests[0] : Kind.Stand, 0.25f);
                else if (_mood == Mood.Roam || fast < 2) Show(WalkClip, 0.25f, Kind.FourLegs ? 1.1f : 0.85f);
                else Show(Kind.FourLegs && fast < 4.6f ? "walk" : Kind.RunClip, 0.15f, Kind.Floats ? 1 : Kind.FourLegs && fast < 4.6f ? 2.4f : fast / Kind.RunPace);
                break;
        }
        if (_mood is not (Mood.WindUp or Mood.Strike)) _mark.Visible = false;
        Settle(dt); if (Kind.FourLegs) { var up = World.Normal(Position.X, Position.Z); var f = Facing; f = (f - up * f.Dot(up)).Normalized(); Basis = new Basis(up.Cross(f).Normalized(), up, f); }
        Hang(dt);
    }

    /// <summary>What a blow looks like as it is let go.</summary>
    private void Strikes()
    {
        if (_move.StrikeClip is { } clip) Show(clip, 0.03f); else Pace(1);
        if (_move.Slash is { } step) _effects.Slash(this, step, Kind.Scale);
        if (_move.Lunge > 0 && !Kind.Floats) _effects.Dust(Position - Facing * Bulk, 8);
    }
}
