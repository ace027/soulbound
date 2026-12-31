using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>The player's spells in the air. They fly straight, bend a little toward the one they were meant for, and stop at the first thing they meet. <see cref="LiveCombat"/> decides what a hit does.</summary>
public sealed partial class Bolts : Node3D
{
    /// <summary>A spell, or an arrow and the swing that let it go. The way it flies is the same on a server.</summary>
    private sealed class Shown(Bolt? bolt, Swing? shot, Color tint, MeshInstance3D orb, Vector3 way, Creature? to, float left)
    {
        public readonly Bolt? Bolt = bolt; public readonly Swing? Shot = shot; public readonly Color Tint = tint; public readonly MeshInstance3D Orb = orb; public readonly Flight Flight = new(orb.GlobalPosition.Plain(), way.Plain(), left); public readonly Creature? To = to; public float Trail;
        public Vector3 Way => Flight.Way.Seen();
        /// <summary>It is only a picture: a server flies the real one. This is what the server knows it by, or 0 for another player's.</summary>
        public int? Number { get; init; }
        public bool Arrow { get; init; } = shot is not null;
        public bool Tossed { get; init; }
    }

    private static readonly Color Wood = new("e9dcc0");
    private readonly List<Shown> _flying = [];
    private LiveCombat _fight = null!;
    private Effects _effects = null!;
    private IReadOnlyList<Creature> _creatures = [];

    /// <summary>A bolt struck someone, for this much damage.</summary>
    public event Action<Creature, SkillDef, double, Vector3>? Hit;
    /// <summary>An arrow struck someone.</summary>
    public event Action<Creature, Swing, double, Vector3>? Struck;
    /// <summary>A spell with an area burst here, whether or not it met someone.</summary>
    public event Action<Bolt, Vector3>? Burst;
    /// <summary>A bolt met someone who couldn't have answered, so it did nothing.</summary>
    public event Action<Creature, Vector3>? Wasted;
    public int Flying => _flying.Count;
    /// <summary>Where they are, for the tests.</summary>
    internal IEnumerable<Vector3> Places => _flying.ConvertAll(f => f.Orb.GlobalPosition);

    public void Setup(LiveCombat fight, Effects effects, IReadOnlyList<Creature> creatures) { _fight = fight; _effects = effects; _creatures = creatures; }

    public void Throw(Bolt bolt, Vector3 from, Vector3 way, Creature? to, int? number = null)
    {
        var tint = Aspects.Tint(bolt.Spell.Aspect);
        var orb = new MeshInstance3D { Mesh = Meshes.Diamond(bolt.AreaMeters > 0 ? 0.32f : 0.2f, Look.Of("toon", ("base_color", tint.Lightened(0.05f)), ("glow", 1.4f))), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(orb); orb.GlobalPosition = from; if (bolt.Through) { orb.Scale = new Vector3(0.7f, 0.7f, 5); Point(orb, way.Normalized()); }   // a lance looks long
        _flying.Add(new Shown(bolt, null, tint, orb, way.Normalized(), to, (float)_fight.Life.Content.Config.Assumed.LiveCombat.BoltMeters) { Number = number });
        _effects.Ring(from, 0.9f, tint, 0.25f);
    }

    /// <summary>Let an arrow go. How far it flies is up to the bow.</summary>
    public void Shoot(Swing? shot, Vector3 from, Vector3 way, Creature? to, int? number = null, float? meters = null)
    {
        var arrow = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.035f, 0.035f, 0.75f), Material = Look.Of("toon", ("base_color", Wood), ("glow", 0.6f)) }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(arrow); arrow.GlobalPosition = from; Point(arrow, way.Normalized()); _flying.Add(new Shown(null, shot, Wood, arrow, way.Normalized(), to, meters ?? (float)_fight.Range) { Number = number, Arrow = true });
    }

    /// <summary>Something thrown by hand flies there. The rules know when it lands, so this only shows it.</summary>
    public void Toss(Vector3 from, Vector3 way, Creature? to, float meters)
    {
        var thing = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.09f, Height = 0.16f, RadialSegments = 8, Rings = 4, Material = Look.Plain(Wood) } };
        AddChild(thing); thing.GlobalPosition = from; _flying.Add(new Shown(null, null, Wood, thing, way.Normalized(), to, meters) { Number = 0, Tossed = true });
    }

    private static void Point(Node3D arrow, Vector3 way) => arrow.LookAt(arrow.GlobalPosition + way, Mathf.Abs(way.Y) > 0.98f ? Vector3.Right : Vector3.Up);

    public void Keep(Keeper k)
    {
        var spells = k.Loading ? [] : _flying.Where(f => f.Bolt is not null).ToList(); var arrows = k.Loading ? [] : _flying.Where(f => f.Shot is not null).ToList(); var n = k.It(spells.Count);
        for (var i = 0; i < n; i++)
        {
            var f = k.Loading ? null : spells[i];
            var bolt = LiveCombat.Keep(k, f?.Bolt); var at = k.It(f?.Orb.GlobalPosition ?? default); var way = k.It(f?.Way ?? default); var to = k.One(_creatures, f?.To); var left = k.It(f?.Flight.Left ?? 0); var trail = k.It(f?.Trail ?? 0);
            if (!k.Loading) continue;
            Throw(bolt, at, way, to); f = _flying[^1]; f.Flight.Way = way.Plain(); f.Flight.Left = left; f.Trail = trail;
        }
        if (!k.Since(2)) return;
        n = k.It(arrows.Count);
        for (var i = 0; i < n; i++)
        {
            var f = k.Loading ? null : arrows[i]; var shot = _fight.Shown(k, f?.Shot); var at = k.It(f?.Orb.GlobalPosition ?? default); var way = k.It(f?.Way ?? default); var to = k.One(_creatures, f?.To); var left = k.It(f?.Flight.Left ?? 0);
            if (!k.Loading) continue;
            Shoot(shot!, at, way, to); f = _flying[^1]; f.Flight.Way = way.Plain(); f.Flight.Left = left;
        }
    }

    public void Step(float dt)
    {
        var live = _fight.Life.Content.Config.Assumed.LiveCombat;
        for (var i = _flying.Count - 1; i >= 0; i--)
        {
            var f = _flying[i]; var tint = f.Tint; var speed = (float)(f.Tossed ? live.ThrownMetersPerSecond : f.Arrow ? live.ArrowMetersPerSecond : live.BoltMetersPerSecond); var from = f.Orb.GlobalPosition;
            if (f.To is { Solid: true } aim) f.Flight.Turn(aim.Middle.Plain(), dt);
            var by = f.Flight.Meters(speed, dt); var to = from + f.Way * by; var wall = Met(from, to);
            var end = wall ?? to; var struck = First(from, end, f.Bolt);
            // A lance goes on through. Whoever it meets in this step is hit in turn, the nearest first.
            for (; f.Bolt is { Through: true } lance && f.Number is null && struck is { } next; struck = First(from, end, lance))
            {
                if (!next.Who.CanAnswer) { _effects.Ring(next.At, 0.7f, tint, 0.25f, 0); Wasted?.Invoke(next.Who, next.At); break; }
                if (_fight.BoltLands(lance, next.Who.Foe) is > 0 and var through) Hit?.Invoke(next.Who, lance.Spell, through, next.At); else if (!lance.Passed(next.Who.Foe)) break;
            }
            if (f.Number is not null && f.Bolt is { Through: true }) struck = null;   // the picture of a lance goes on, and the server says whom it met
            if (struck is { } hit)
            {
                if (f.Bolt is { Through: true } && f.Number is null && hit.Who.CanAnswer) { Gone(i, f); continue; }
                Gone(i, f);
                if (f.Number is not null) { if (f.Bolt is { AreaMeters: > 0 } shown) Burst?.Invoke(shown, hit.At); }   // the server says what comes of it
                else if (!hit.Who.CanAnswer) { _effects.Ring(hit.At, 0.7f, tint, 0.25f, 0); Wasted?.Invoke(hit.Who, hit.At); }
                else if (f.Bolt is { } bolt) { if (_fight.BoltLands(bolt, hit.Who.Foe) is > 0 and var damage) Hit?.Invoke(hit.Who, bolt.Spell, damage, hit.At); if (bolt.AreaMeters > 0) Burst?.Invoke(bolt, hit.At); }
                else if (_fight.ArrowLands(f.Shot!, hit.Who.Foe, hit.Who.AroundFace(from)) is > 0 and var dealt) Struck?.Invoke(hit.Who, f.Shot!, dealt, hit.At);
                continue;
            }
            f.Flight.Left -= by; f.Orb.GlobalPosition = end; f.Flight.At = end.Plain();
            if (wall is not null || f.Flight.Left <= 0.01f) { Gone(i, f); if (f.Bolt is { } ends && (f.Number is null ? _fight.BoltEnds(ends, (end.X, end.Y, end.Z)) : ends.AreaMeters > 0)) Burst?.Invoke(ends, end); if (f.Bolt is not null) _effects.Ring(end, 0.8f, tint, 0.3f); if (wall is not null) _effects.Sparks(end, -f.Way, tint, 10, 4); continue; }
            if (f.Arrow) { Point(f.Orb, f.Way); continue; }
            if (f.Tossed) { f.Orb.RotateX(dt * 12); continue; }
            if (f.Bolt!.Through) Point(f.Orb, f.Way); else { f.Orb.RotateY(dt * 14); f.Orb.RotateX(dt * 9); }
            if ((f.Trail += by) > 0.9f) { f.Trail = 0; _effects.Ring(end, 0.42f, tint, 0.28f); }
        }
    }

    private void Gone(int i, Shown f) { _flying.RemoveAt(i); f.Orb.QueueFree(); }

    private Vector3? Met(Vector3 from, Vector3 to)
    {
        return Rays.Hit(this, from, to, out var at, out _) ? at : null;
    }

    /// <summary>The first body between two points: each is an upright pillar around its middle.</summary>
    private (Creature Who, Vector3 At)? First(Vector3 from, Vector3 to, Bolt? bolt = null)
    {
        (Creature, Vector3)? best = null; var near = float.MaxValue;
        foreach (var c in _creatures)
        {
            if (!c.Solid || !c.Visible || bolt?.Passed(c.Foe) == true || Flight.Meets(from.Plain(), to.Plain(), c.Position.Plain(), c.Bulk, c.Middle.Y, c.Kind.Middle) is not { } t || t >= near) continue;
            near = t; best = (c, from.Lerp(to, t));
        }
        return best;
    }
}
