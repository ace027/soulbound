using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.World;

/// <summary>What is done to a creature: blows, surrender, death, and what a quest or a raid wants of it.</summary>
public sealed partial class Mind
{
    /// <summary>What marks it for its quest or raid, now and whenever it is made anew. One that waits minds its own business until someone strikes it.</summary>
    public void Serve(Action<Foe> mark, bool waits) { _serves = mark; _waits = waits; mark(Foe); }
    /// <summary>It is this foe from now on: a person of the town, or one with more health.</summary>
    public void Becomes(Foe foe) => Foe = foe;
    /// <summary>It is gone already, and nobody saw it go.</summary>
    public void Vanish() { Leave(); _dead = LeavesFor; _body.Shown = false; }
    /// <summary>It goes away, without a fight.</summary>
    public void SendOff() { if (Mood is Mood.Dead or Mood.Gone) return; Orders = null; Leave(); }
    /// <summary>It goes along with a player. Out in the open another takes its place, as after a kill.</summary>
    public void Follow() { foreach (var r in _around.Rivals) r.Fight.Forgets(Foe); Foe.Hp = 0; Mood = Mood.Dead; _dead = 4.1f; Marked = false; _body.Shown = false; }
    /// <summary>The player it fought is gone: it is whole again and at peace.</summary>
    public void Forget() { if (!Solid) return; Foe.Hp = Foe.MaxHp; Foe.GaveUp = false; _body.Arm(true); if (_body.Feels) At = _home; Calm(); }

    /// <summary>A blow at somebody other than the player.</summary>
    public void Swing(Vector3 at) { Yaw = Space.YawTo(at - At); _swinging = 0.55f; foreach (var r in _around.Rivals) if (r.Here && Space.LengthSquared(r.At - At) < 40 * 40) r.Fight.AimsAt(Foe, false); _body.Show(Kind.Moves[0].StrikeClip ?? Kind.Moves[0].WindClip, 0.05f); }

    /// <summary>Someone reached for the chest.</summary>
    public void Wake(IRival by)
    {
        if (!_hidden) return;
        _hidden = false; _angered = true; GoesFor(by); _body.Notices(); Yaw = Space.YawTo(by.At - At); Hunt();
    }

    /// <summary>Make it angry, as a blow would.</summary>
    public void Provoke(IRival by) { if (!Solid) return; _angered = true; GoesFor(by); Hunt(); }

    /// <summary>Swapped to another place by a birthright. A blow on its way still comes, from there and the way it was facing.</summary>
    public void MoveTo(Vector3 at)
    {
        At = at; _shove = 0; _body.Fresh(false);
        if (Mood == Mood.Roam) _goal = at;
        if (Mood == Mood.WindUp || Mood == Mood.Strike && !_struck) Lay();
    }

    /// <summary>Let it live somewhere else.</summary>
    public void Settle(Vector3 at) { _home = at; MoveTo(at); }

    // ---- blows ------------------------------------------------------------------------

    /// <summary>What a player did to it. It remembers that for a while, to choose whom it goes for.</summary>
    public void Dealt(IRival by, double damage) { _hurtBy.Add((_around.Time, by, damage)); if (Boss is { Fighting: true } b && damage > 0) b.Hurt(by, damage); }

    /// <summary>A blow landed on it.</summary>
    /// <param name="push">Meters it is thrown back. 0 is only the jolt of the blow.</param>
    public void Hurt(IRival by, Vector3 from, int step, float push = 0)
    {
        _shoveWay = Space.Unit(Flat(At - from)); _shove = push > 0 ? MathF.Sqrt(2 * Slowing * push) : (step == 2 ? 4.5f : 1.8f) * (Bulk < 0.5f ? 1.2f : 1);
        _body.Flinch(0.45f);
        if (Boss is { Fighting: true } && Foe.Alive) return;   // nothing it does stops for a blow
        if (!Foe.Alive) { Dies(false); _body.Falls(); if (Foe.GaveUp && Foe.Def.Surrenders) _body.Betrayed(); return; }
        if (Foe.GaveUp) return;   // it only flinches
        if (_farShot is null && by.Fight.Powers.RangedMeters(0) > 0 && LostTo(by) && !OutOfReach(by)) { _farShot = by; _farUntil = _around.Time + _around.Content.Config.Assumed.LiveCombat.FarShotSeconds; }
        if (!Angry || Mood == Mood.Warn) { _hidden = false; _angered = true; Target = by; by.Provoked(Foe); Hunt(); }
        // It only flinches between attacks: a swing never cancels a blow that is already marked.
        if (_held && Held <= 0) _held = false;   // this blow woke it
        else if (Mood is Mood.WindUp or Mood.Strike or Mood.Stagger) return;
        Mood = Mood.Hurt; _timer = push > 0 ? _shove / Slowing : 0.28f; _body.Show("hurt", 0.03f);
    }

    /// <summary>Somebody other than a player struck it.</summary>
    public void StruckByAnother(Vector3 from)
    {
        if (Mood is Mood.Dead or Mood.Gone) return; _body.Flinch(0.35f); if (Foe.Alive) return;
        _shoveWay = Space.Unit(Flat(At - from)); _shove = 3; Dies(); _body.Show("down", 0.06f);
    }

    /// <summary>It lies down for good. A body that is struck again still goes on lying as long as it would have.</summary>
    public void Dies(bool anew = true) { Boss?.Ends(); Mood = Mood.Dead; if (anew) _dead = 0; _timer = 0; Marked = false; Target = null; }

    /// <summary>A guard at the right moment throws its blade back.</summary>
    public void ThrownBack(bool far) { _shove = far ? 6 : 3; _shoveWay = -Facing; }

    /// <summary>Knocked off balance: whatever it was about to do doesn't happen. A spell already in the air still arrives.</summary>
    /// <param name="ago">Seconds since it was.</param>
    /// <param name="seconds">For how long in all. A skill's gets shorter the more often it is used, any other always holds the whole time.</param>
    public void Stagger(float ago = 0, float? seconds = null)
    {
        if (Boss is { Fighting: true } b) { b.Hold((seconds ?? (float)_around.Content.Config.Assumed.LiveCombat.StaggerSeconds) * (float)Status.ControlOnTier.GetValueOrDefault(Foe.Def.Tier, 1)); return; }
        if (!Solid || Foe.GaveUp || Mood == Mood.Strike && !_struck && !_move.Melee) return;
        var left = Math.Max(0.05f, (seconds ?? (float)_around.Content.Config.Assumed.LiveCombat.StaggerSeconds) - ago); if (Mood == Mood.Stagger && !_held) left = Math.Max(left, _timer);   // a short one never ends a longer one early
        _held = false; Mood = Mood.Stagger; _timer = left; Marked = false; _body.Show(Kind.Daze, 0.03f, Kind.DazeSeconds / _timer);
    }

    /// <summary>Stunned, asleep or afraid: it does nothing, or runs from the player. The blow it was making doesn't come, but a spell already in the air still arrives.</summary>
    private void StepHelpless(float dt, float held, Vector3 to)
    {
        if (Mood == Mood.Strike && !_struck && !_move.Melee) { if (_move.Seconds - _timer >= _impact) { _struck = true; _around.Lands(this, _move.Seconds - _timer - _impact); } }
        if (Mood != Mood.Stagger) { Marked = false; if (Mood != Mood.Strike || _struck || _move.Melee) { if (!Angry) { _angered = true; Target ??= Doer; } Mood = Mood.Stagger; _body.Show(Kind.Daze, 0.05f, 0.5f); } }
        if (Mood == Mood.Stagger) { _timer = held; _held = true; }
        var flees = Runs; if (flees) { TurnToward(-to, Kind.Turn, dt); _body.Show(Kind.RunClip, 0.15f); }
        _speed = Space.Ease(_speed, flees ? Kind.Run * Moves : 0, 10, dt); Walk((Facing * _speed + _shoveWay * _shove) * dt); Ghost(dt); _body.Settle(dt);
    }

    // ---- giving up -----------------------------------------------------------------------

    /// <summary>Nearly beaten. A thinking foe drops its blade, kneels and waits for the player's word. A beast runs.</summary>
    public void GiveUp()
    {
        Marked = false; _angered = false; Wary = false;
        if (!Foe.Def.Surrenders) { Mood = Mood.Flee; _timer = 0; return; }
        Mood = Mood.Yield; _timer = KneelAt; _body.Arm(false); _body.Show("down", 0.1f);
    }

    private void StepGivenUp(float dt, Vector3 to, float gap)
    {
        _body.Shown = true;
        if (Mood == Mood.Yield) { if (_timer <= 0) _body.Pace(0); _speed = 0; TurnToward(to, 3, dt); Walk(_shoveWay * _shove * dt); }
        else { Run(-to, dt); if (gap > Kind.GiveUp) _around.GotAway(this); }
        _body.Settle(dt);
    }

    private void Leave() { Mood = Mood.Gone; _dead = 0; Marked = false; }

    private double StaysAway => _around.Content.Config.Spec.Sparing.StaysAwayDays * _around.DayMinutes * 60;

    /// <summary>Seconds until it stands here again, if nobody hurries it. Null if it is here, or never comes back by itself.</summary>
    public double? BackIn => Once ? null : Mood switch { Mood.Dead => 4 + _around.Returns(Kind) - _dead, Mood.Gone => StaysAway - _dead, _ => null };

    /// <summary>It was beaten or let go before this world was woken, and nothing of it is left to see.</summary>
    public void Miss(bool gone, double backIn)
    {
        Mood = gone ? Mood.Gone : Mood.Dead; if (gone) Foe.Spared = true; else Foe.Hp = 0;
        _dead = (float)Math.Max(gone ? LeavesFor : 4 + Lingers, (gone ? StaysAway : 4 + _around.Returns(Kind)) - backIn); Marked = false; Target = null; _body.Shown = false;
    }

    /// <summary>It runs, out of the ruin or away from the player, is lost from sight, and stays away for a while. In the dungeon it comes back when its room fills again.</summary>
    private void StepGone(float dt, Vector3 to, float gap)
    {
        _dead += dt; _body.Shown = _dead < LeavesFor && gap < Asleep;
        if (_body.Shown) { Run(_den is null ? -to : Flat(_den.Way(At, _den.Landing) - At), dt); _body.Settle(dt); }
        if (_den is null && !Once && Herd < 0 && _dead > StaysAway) Reset();
    }

    private void Run(Vector3 way, float dt)
    {
        if (Space.LengthSquared(way) > 0.04f) TurnToward(way, Kind.Turn, dt);
        _body.Show(Kind.RunClip, 0.2f, Kind.Floats ? 1 : Kind.Run / Kind.RunPace); _speed = Space.Ease(_speed, Kind.Run, 6, dt); Walk((Facing * _speed + _shoveWay * _shove) * dt);
    }

    private void StepDead(float dt)
    {
        _dead += Buried ? dt * _around.Haste(Kind) : dt; _shove = Space.Toward(_shove, 0, dt * 6);
        if (_dead < 1) Walk(_shoveWay * _shove * dt);
        if (Spirit) { Foe.Manifestation = Math.Max(0, Foe.Manifestation - dt * 90); Ghost(dt); if (_dead > 0.9f) _body.Shown = false; }
        if (_dead > 1.8f + Lingers) { _sink += dt * 0.35f; _body.Sink(_sink); }
        if (_dead > 4 + Lingers) _body.Shown = false;
        if (_den is null && !Once && Herd < 0 && _dead > 4 + _around.Returns(Kind)) Reset();   // rooms refill on the dungeon's own terms
        else _body.Settle(dt);
    }
}
