using System;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>With "--join" a creature has no mind of its own here: it shows what the server says about it.</summary>
public sealed partial class Creature
{
    private Mood _told;
    private double _blowTold = -1;
    private int _turnTold = -1;
    private double _hpTold;
    private bool _sprang;
    private Move _move = null!;
    private float _deadFor;
    private const float LongGone = 60;
    private bool _wasInSight;
    /// <summary>For how long it still strikes at a guard.</summary>
    private float _swings;

    /// <summary>A server decides everything about it, so nothing that happens here changes it.</summary>
    internal bool Told { get; init; }

    /// <summary>The server spoke of the player's life again.</summary>
    internal void Take(LiveCombat fight) => _fight = fight;

    /// <summary>Stand and look as this player's end of the line says.</summary>
    /// <param name="time">The time on this player's screen.</param>
    internal void Follow(Seen seen, double time, float dt)
    {
        var v = seen.View; var fresh = v.Turn != _turnTold || seen.InSight && !_wasInSight; _wasInSight = seen.InSight; var mood = v.Mood; _move ??= Kind.Moves[0]; var after = (float)(time - v.BlowAt); Mind.Mirror(seen.Foe, mood, seen.Angry, Array.IndexOf(Kind.Moves, _move), mood == Mood.Strike ? _move.Seconds - _move.Impact - after : -after - _move.Impact, after >= 0);
        var at = World.On(seen.At.X, seen.At.Y); var off = Flat(at - Position).Length();
        if (fresh) { _turnTold = v.Turn; _hpTold = v.Health; _told = Mood.Rest; _deadFor = 0; _sprang = false; ((IBody)this).Arm(true); Model.Position = Vector3.Zero; _mark.Visible = false; Thaw(); Show(Kind.Rests[0], 0); if (mood is Mood.Dead or Mood.Gone) { _told = mood; _deadFor = mood == Mood.Dead && Lingers > 0 ? 1 : LongGone; } }   // it was away before this game came
        var gap = Flat(_player.Position - at).Length(); Visible = seen.InSight && (gap <= Mind.SeenFrom || Angry) && !seen.Foe.OutOfReach && !(_shaped && mood is Mood.Dead or Mood.Gone);
        Position = fresh || off > 3 ? at : World.On(Mathf.Lerp(Position.X, at.X, 1 - Mathf.Exp(-22 * dt)), Mathf.Lerp(Position.Z, at.Z, 1 - Mathf.Exp(-22 * dt)));
        if (fresh) Yaw = v.Yaw; else TurnToward(v.Yaw, 12, dt);
        var fast = (float)v.Velocity.Length(); var began = mood != _told; if (began && _told is Mood.Yield && mood is not (Mood.Dead or Mood.Gone)) ((IBody)this).Arm(true); _told = mood; if (v.Health < _hpTold - 0.01) Flash(Colors.White, 0.45f); _hpTold = v.Health;
        if (v.Marked && Mind.Boss is null) { var m = Kind.Moves[v.Move]; if (v.BlowAt != _blowTold && mood == Mood.WindUp) { _blowTold = v.BlowAt; _move = m; Mind.Mirror(seen.Foe, mood, seen.Angry, v.Move, -after - m.Impact, after >= 0); if (Foe.Def.Behavior == "ambusher" && !_sprang) { _sprang = true; ((IBody)this).Springs(_me); } Begins(m); _mark.Visible = true; } }
        _swings = Math.Max(0, _swings - dt);
        switch (mood)
        {
            case Mood.WindUp or Mood.Strike when Mind.Boss is not null: break;   // its lair shows its marks, and what it does
            case Mood.Open: if (began) Show(Kind.Daze, 0.1f, 0.5f); break;
            case Mood.WindUp:
                var under = new Vector3(v.MarkAt.X, 0, v.MarkAt.Y); if (_mark.Lies is var (lies, yaw) && (Flat(lies - under).Length() > 0.02f || Mathf.Abs(Mathf.AngleDifference(yaw, v.MarkYaw)) > 0.01f)) Lay(_move, under, v.MarkYaw);
                _mark.Visible = true; _mark.Fill(Mathf.Clamp(1 - (float)(v.BlowAt - time) / (_move.WindUp + _move.Impact), 0, 1));
                break;
            case Mood.Strike:
                if (began) ((IBody)this).Strikes(_move, at.Plain());
                _mark.Fill(1, Mathf.Clamp(1 - after * 6, 0, 1)); if (after > 0.17f) _mark.Visible = false;
                break;
            case Mood.Dead:
                if (began) { Show("down", 0.06f); _deadFor = 0; }
                _deadFor += dt; if (_deadFor > 1.8f + Lingers) Model.Position = new Vector3(0, -(_deadFor - Lingers - 1.8f) * 0.35f, 0);
                if (_deadFor > 4 + Lingers) Visible = false;
                break;
            case Mood.Yield:
                if (began) { ((IBody)this).Arm(false); Show("down", 0.1f); _deadFor = 0; }
                _deadFor += dt; if (_deadFor > 0.42f) ((IBody)this).Pace(0);   // it stays on its knees
                break;
            case Mood.Gone:
                if (began) _deadFor = v.Health > 0 ? 0 : LongGone; _deadFor += dt; if (_deadFor > 6.5f) Visible = false; Show(fast < 0.25f ? Kind.Stand : Kind.RunClip, 0.15f, Kind.Floats || fast < 0.25f ? 1 : fast / Kind.RunPace);
                break;
            case Mood.Hurt: if (began) Show("hurt", 0.03f); break;
            case Mood.Stagger: if (began) Show(Kind.Daze, 0.03f, Kind.DazeSeconds / (float)_fight.Life.Content.Config.Assumed.LiveCombat.StaggerSeconds); break;
            default:
                if (_swings > 0) break;   // in the middle of a blow at a guard
                if (fast < 0.25f) Show(mood is Mood.Rest or Mood.Roam ? Kind.Rests[0] : Kind.Stand, 0.25f);
                else if ((mood == Mood.Roam || fast < 2) && (Kind.Floats || Kind.FourLegs || Kind.Roams > 0 || Kind.Stand == "ready" && !Kind.Hides)) Show(Kind.Floats ? "drift" : "walk", 0.25f, Kind.FourLegs ? 1.1f : 0.85f);
                else Show(Kind.FourLegs && fast < 4.6f ? "walk" : Kind.RunClip, 0.15f, Kind.Floats ? 1 : Kind.FourLegs && fast < 4.6f ? 2.4f : fast / Kind.RunPace);
                break;
        }
        if (mood is not (Mood.WindUp or Mood.Strike)) _mark.Visible = false;
        ((IBody)this).Settle(dt, Kind.FourLegs);
    }
}
