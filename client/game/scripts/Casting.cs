using System;
using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Resting at calm places, and what is seen when the magic skills of the catalog do something: the chain, the barrier, and the step from one shadow to another. <see cref="LiveCombat"/> decides all of it; here is what only the ground knows.</summary>
public partial class Main
{
    private const float ShrineReach = 3.4f, StoodStill = 1.5f;
    private static readonly Color Calm = new("8fe9ff"), Gloom = new("a58bff");
    /// <summary>How many chains, barriers and steps were seen, for the tests.</summary>
    private int _chains, _barriers, _shadowSteps;

    private void BeginCasting()
    {
        _shade?.QueueFree(); AddChild(_shade = new Mark()); _stoodFor = 0; _fight.ShadowAt = null; _sparkFrom = null;
        _fight.Rested += counts => { _hud.Notice(counts ? "rest.counted" : "rest.only"); _effects.Ring(_player.Position + Vector3.Up * 0.3f, 2, Calm, 0.8f, 0); GD.Print($"Rested, it {(counts ? "counts" : "doesn't count")}."); };
        _fight.Barred += (holds, meters) =>
        {
            _barriers++; _effects.Wave(_player.Position, (float)meters, Mana, 0.6f); _effects.Shake = Math.Max(_effects.Shake, 0.2f);
            foreach (var b in _beasts) if (b.Stands && b.Position.DistanceTo(_player.Position) <= meters + b.Bulk) { _fight.Cover(b.Beast, holds); Dome(b.Middle, b.Bulk + 0.8f); }
            foreach (var q in _fight.Life.Quests.Held) if (Leads(q) is { Away: false } who && (who.Led ?? who.Position).DistanceTo(_player.Position) <= meters) { _fight.Cover(q, holds); Dome((who.Led ?? who.Position) + Vector3.Up, 1.5f); }
        };
        _fight.Warded += () => { Dome(_player.Position + Vector3.Up * _player.Tall, 1.7f); _player.Flash(Mana, 0.5f); };
        _fight.Stepped += to =>
        {
            _shadowSteps++; var from = _player.Position; Dusks(from); _player.Carry(new Vector3((float)to.X, (float)to.Y, (float)to.Z)); _gifts.Forget(); Dusks(_player.Position); _shade!.Visible = false;
            foreach (var b in _beasts) if (b.Position.DistanceTo(_player.Position) > 25) b.Stand(from, _player.Yaw);
        };
    }

    private void Dome(Vector3 at, float size) => _effects.Ring(at, size, Mana, 0.6f, 0);
    private void Dusks(Vector3 at) { _effects.Ring(at + Vector3.Up, 1.5f, Gloom, 0.45f, 0); _effects.Sparks(at + Vector3.Up, Vector3.Up, Gloom, 14, 3); }

    // ---- the chain ------------------------------------------------------------------------------------

    /// <summary>Whom a chain struck last.</summary>
    private Creature? _sparkFrom;

    /// <summary>It jumped to somebody else.</summary>
    private void Jumps(Creature on, double damage)
    {
        _chains++; var tint = Aspects.Tint("lightning"); if (_sparkFrom is { } from && from != on && IsInstanceValid(from)) for (var i = 0; i <= 6; i++) _effects.Ring(from.Middle.Lerp(on.Middle, i / 6f), 0.4f, tint, 0.3f);
        _effects.Number(on.Middle + Vector3.Up * (on.Bulk + 0.3f), $"{Math.Max(1, damage):0}", tint, 0.85f); _effects.Sparks(on.Middle, Vector3.Up, tint, 14, 5); if (!on.Told) on.Hurt(_player.Position, 0); _sparkFrom = on;
    }

    // ---- rest -----------------------------------------------------------------------------------------

    private float _stoodFor;
    private Vector3 _satAt;

    /// <summary>The shrine in whose light the player stands: a wayshrine, one of a town, or one in a hall of the deep.</summary>
    private string? ShrineToRest()
    {
        var at = _player.Position; if (_den is { } den) return den.Shrine is { } rest && at.DistanceTo(rest) < ShrineReach ? _denDoor!.Place.Id : null;
        return ShrineHere() ?? (!Dungeon.Under(at) && _world.Shrines.Any(s => new Vector2(s.X - at.X, s.Z - at.Z).Length() < _content.Config.Spec.Leylines.VisitMeters) ? LiveCombat.Wayshrine : null);
    }

    /// <summary>On a leyline, by the fire of a camp or at home, for whoever has stood still for a moment. Where a shrine offers a journey, its page offers this too. A companion that lies fallen comes first; one that is well can be looked after once the player sits.</summary>
    private (string Word, Action Use)? OfferRest() => _stoodFor >= StoodStill && _fight.MayRest && !_beasts.Exists(b => !b.Stands && b.Position.DistanceTo(_player.Position) < TendReach + b.Bulk) ? ("rest.key", SitDown) : null;

    private void SitDown()
    {
        if (!_fight.Rest()) { _hud.Notice("ley.not_now"); return; }
        _satAt = _player.Position; _effects.Ring(_player.Position + Vector3.Up * 0.2f, 1.6f, Calm, 0.6f, 0);
    }

    /// <summary>Whatever the body begins ends a rest. A blow does that in the rules.</summary>
    private void WatchRest(Intent want)
    {
        var stirs = want.Move.LengthSquared() > 0.01f || want.Attack || want.Heavy || want.Guard || want.Dodge || want.Jump || want.Skill > 0 || want.Take || want.Ride || want.Gift || _player.Down; _stoodFor = stirs || _player.Speed > 0.1f ? 0 : _stoodFor + (float)GetProcessDeltaTime();
        if (!_fight.Resting() || !stirs && _player.Position.DistanceTo(_satAt) < 0.6f) return; _fight.StopResting();
    }

    // ---- from one shadow to another ---------------------------------------------------------------------

    private const float ShadeEvery = 0.06f, NearestShade = 2, ShadeSteps = 0.5f;
    private Mark? _shade;
    private float _shadeIn;

    /// <summary>While Shadow Step is ready, the dim place the player looks at is marked. That is where a press leads.</summary>
    private void LookForShade(float dt)
    {
        if ((_shadeIn -= dt) > 0) return; _shadeIn = ShadeEvery; var to = _fight.StepsNow && _player.Grounded && !_player.Down && _fight.SkillBar.Any(p => _fight.SkillOf(p) == "shadow_step") ? Shade() : null;
        _fight.ShadowAt = to is { } at ? (at.X, at.Y, at.Z) : null; if (to is null) { _shade!.Visible = false; return; }
        if (_shade!.Visible && _shadeWas.DistanceTo(to.Value) < 0.05f) return;
        _shadeWas = to.Value; _shade.Lay(Soulbound.World.Shape.Circle, to.Value, 0, 0.7f, 0, Gloom, false, (x, z) => _world.Floor(new Vector3(x, to.Value.Y + 0.6f, z)), Gloom.Lightened(0.4f)); _shade.Visible = true;
    }
    private Vector3 _shadeWas;

    /// <summary>Along the way the player looks, the place nearest to what lies in the middle of the picture where a body can stand, sees plainly and finds no light.</summary>
    internal Vector3? Shade()
    {
        var (eye, focus) = _camera.Pose; var look = (focus - eye).Normalized(); var me = _player.Position; var most = (float)_fight.StepMeters; if (look == Vector3.Zero) return null;
        var flat = _camera.Forward; Rays.Hit(this, focus, focus + look * 40, out var seen, out _); var far = Mathf.Clamp(((seen - me) with { Y = 0 }).Dot(flat), NearestShade, most);
        for (var d = far; d >= NearestShade; d -= ShadeSteps) if (Stands(me, me + flat * d) is { } at) return at;
        return null;
    }

    /// <summary>The ground there, if a body has room on it, sees it from where it stands, and nothing shut lies between.</summary>
    private Vector3? Stands(Vector3 me, Vector3 there)
    {
        var tall = _player.Tall; var eye = me + Vector3.Up * 1.4f * tall; there = _world.Inside(there); if (Rays.Hit(this, there with { Y = eye.Y }, there with { Y = me.Y - 8 }, out var floor, out var up) is false || up.Y < 0.75f) return null;
        if (floor.DistanceTo(me) > _fight.StepMeters || _world.Water(floor) - floor.Y > 1.2f * tall || !DimAt(floor)) return null;
        if (_den is { } den && (!den.Holds(floor) || den.Room(floor) != den.Room(me)) || _den is null && _world.Below is not null && (!_dungeon.Holds(floor) || _dungeon.Room(floor) != _dungeon.Room(me))) return null;
        if (_lairs.Exists(l => l.Fight.Fighting && l.Boss.Foe.Alive && l.Fight.Within(me.Plain()) != l.Fight.Within(floor.Plain()))) return null;   // nobody slips out of a fight with a boss, or into one
        if (!Rays.Clear(this, eye, floor + Vector3.Up * 0.25f) || !Rays.Clear(this, eye, floor + Vector3.Up * 1.4f * tall)) return null;
        var middle = floor + Vector3.Up * 0.9f * tall; if (!Rays.Clear(this, floor + Vector3.Up * 0.2f, floor + Vector3.Up * 1.8f * tall)) return null;
        for (var i = 0; i < 8; i++) { var way = Vector3.Forward.Rotated(Vector3.Up, i * Mathf.Pi / 4); if (!Rays.Clear(this, middle, middle + way * 0.45f)) return null; }
        foreach (var c in _creatures) if (c.Solid && !c.Hidden && c.Position.DistanceTo(floor) < c.Bulk + 0.45f) return null;
        return floor;
    }

    private bool DimAt(Vector3 at) => _den?.Dim(at) ?? (_world.Below is not null ? _dungeon.Dim(at) : _world.Dim(at));
}
