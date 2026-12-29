using System;
using System.Collections.Generic;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The player's spells in the air. They fly straight, bend a little toward the one they were meant for, and stop at the first thing they meet. <see cref="LiveCombat"/> decides what a hit does.</summary>
public sealed partial class Bolts : Node3D
{
    private const float Thick = 0.22f, Bend = 2.2f;   // meters of give around a body, and how sharply a bolt can turn, in radians a second

    private sealed class Flight(Bolt bolt, MeshInstance3D orb, Vector3 way, Creature? to, float left) { public readonly Bolt Bolt = bolt; public readonly MeshInstance3D Orb = orb; public Vector3 Way = way; public readonly Creature? To = to; public float Left = left, Trail; }

    private readonly List<Flight> _flying = [];
    private LiveCombat _fight = null!;
    private Effects _effects = null!;
    private IReadOnlyList<Creature> _creatures = [];

    /// <summary>A bolt struck someone, for this much damage.</summary>
    public event Action<Creature, SkillDef, double, Vector3>? Hit;
    /// <summary>A bolt met someone who couldn't have answered, so it did nothing.</summary>
    public event Action<Creature, Vector3>? Wasted;
    public int Flying => _flying.Count;
    /// <summary>Where they are, for the tests.</summary>
    internal IEnumerable<Vector3> Places => _flying.ConvertAll(f => f.Orb.GlobalPosition);

    public void Setup(LiveCombat fight, Effects effects, IReadOnlyList<Creature> creatures) { _fight = fight; _effects = effects; _creatures = creatures; }

    public void Throw(Bolt bolt, Vector3 from, Vector3 way, Creature? to)
    {
        var tint = Aspects.Tint(bolt.Spell.Aspect);
        var orb = new MeshInstance3D { Mesh = Meshes.Diamond(0.2f, Look.Of("toon", ("base_color", tint.Lightened(0.05f)), ("glow", 1.4f))), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(orb); orb.GlobalPosition = from;
        _flying.Add(new Flight(bolt, orb, way.Normalized(), to, (float)_fight.Life.Content.Config.Assumed.LiveCombat.BoltMeters));
        _effects.Ring(from, 0.9f, tint, 0.25f);
    }

    public void Keep(Keeper k)
    {
        var n = k.It(_flying.Count);
        for (var i = 0; i < n; i++)
        {
            var f = k.Loading ? null : _flying[i];
            var bolt = LiveCombat.Keep(k, f?.Bolt); var at = k.It(f?.Orb.GlobalPosition ?? default); var way = k.It(f?.Way ?? default); var to = k.One(_creatures, f?.To); var left = k.It(f?.Left ?? 0); var trail = k.It(f?.Trail ?? 0);
            if (!k.Loading) continue;
            Throw(bolt, at, way, to); f = _flying[^1]; f.Way = way; f.Left = left; f.Trail = trail;
        }
    }

    public void Step(float dt)
    {
        var speed = (float)_fight.Life.Content.Config.Assumed.LiveCombat.BoltMetersPerSecond;
        for (var i = _flying.Count - 1; i >= 0; i--)
        {
            var f = _flying[i]; var tint = Aspects.Tint(f.Bolt.Spell.Aspect); var from = f.Orb.GlobalPosition;
            if (f.To is { Solid: true } aim && (aim.Middle - from).Normalized() is var want && f.Way.Dot(want) > 0.5f) f.Way = f.Way.Slerp(want, Mathf.Clamp(Bend * dt / Mathf.Max(f.Way.AngleTo(want), 0.001f), 0, 1)).Normalized();
            var by = Mathf.Min(speed * dt, f.Left); var to = from + f.Way * by; var wall = Met(from, to);
            var end = wall ?? to; var struck = First(from, end);
            if (struck is { } hit)
            {
                Gone(i, f);
                if (!hit.Who.CanAnswer) { _effects.Ring(hit.At, 0.7f, tint, 0.25f, 0); Wasted?.Invoke(hit.Who, hit.At); }
                else if (_fight.BoltLands(f.Bolt, hit.Who.Foe) is > 0 and var damage) Hit?.Invoke(hit.Who, f.Bolt.Spell, damage, hit.At);
                continue;
            }
            f.Left -= by; f.Orb.GlobalPosition = end;
            if (wall is not null || f.Left <= 0.01f) { Gone(i, f); _effects.Ring(end, 0.8f, tint, 0.3f); if (wall is not null) _effects.Sparks(end, -f.Way, tint, 10, 4); continue; }
            f.Orb.RotateY(dt * 14); f.Orb.RotateX(dt * 9);
            if ((f.Trail += by) > 0.9f) { f.Trail = 0; _effects.Ring(end, 0.42f, tint, 0.28f); }
        }
    }

    private void Gone(int i, Flight f) { _flying.RemoveAt(i); f.Orb.QueueFree(); }

    private Vector3? Met(Vector3 from, Vector3 to)
    {
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, to, Feet.Ground)); return hit.Count == 0 ? null : (Vector3)hit["position"];
    }

    /// <summary>The first body between two points: each is an upright pillar around its middle.</summary>
    private (Creature Who, Vector3 At)? First(Vector3 from, Vector3 to)
    {
        (Creature, Vector3)? best = null; var near = float.MaxValue; var flat = new Vector2(to.X - from.X, to.Z - from.Z); var length = flat.LengthSquared();
        foreach (var c in _creatures)
        {
            if (!c.Solid || !c.Visible) continue;
            var off = new Vector2(c.Position.X - from.X, c.Position.Z - from.Z); var t = length < 1e-8f ? 0 : Mathf.Clamp(off.Dot(flat) / length, 0, 1); var at = from.Lerp(to, t);
            if ((off - flat * t).Length() > Math.Min(c.Bulk, 0.7f) + Thick || Mathf.Abs(at.Y - c.Middle.Y) > c.Kind.Middle + Thick || t >= near) continue;
            near = t; best = (c, at);
        }
        return best;
    }
}
