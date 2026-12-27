using System.Collections.Generic;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Plays the game through the same controls a person has, so the slice can be tested end to end. It guards with human-like timing: usually early, sometimes sharp, sometimes late. A careless one never guards, to test falling.</summary>
public sealed class Bot(ulong seed, bool careless = false)
{
    private readonly RandomNumberGenerator _rng = new() { Seed = seed };
    private float _lead = 0.3f;
    private Creature? _seen;
    private bool _dodges;

    /// <summary>Where to find a way through walls, when there are any.</summary>
    public Dungeon? Den { get; set; }

    /// <summary>Go somewhere, or stand still once there.</summary>
    public Intent Go(Player me, Vector3 to) { var way = (Den?.Way(me.Position, to) ?? to) - me.Position; way.Y = 0; return new Intent { Move = way.Length() < 0.3f ? Vector3.Zero : way.Normalized() }; }

    public Intent Think(Player me, IReadOnlyList<Creature> creatures, LiveCombat fight)
    {
        var want = new Intent(); Creature? foe = null; var best = 999f;
        foreach (var b in creatures) { if (!b.Solid || !b.Visible || b.Hidden || !b.Angry && !b.Hostile || Mathf.Abs(b.Position.Y - me.Position.Y) > 6) continue; var d = b.Position.DistanceTo(me.Position) - (b.Angry ? 50 : 0); if (d < best) { best = d; foe = b; } }
        if (foe is null || me.Down) return want;
        var life = fight.Life;
        if (!careless && !fight.InFight && life.Hp < LifeEngine.Derive(life).MaxHp * 0.8) return want;   // catch a breath first
        var to = foe.Position - me.Position; to.Y = 0; var gap = to.Length();
        if (!careless && foe.BlowIn is { } blow && gap < Mathf.Max(5, foe.Reach + 1))
        {
            if (_seen != foe) { _seen = foe; _lead = _rng.RandfRange(0.05f, 0.5f); _dodges = _rng.Randf() < 0.12f; }
            if (_dodges) want.Dodge = blow < 0.15f; else want.Guard = blow < _lead + 0.1f;
            if (want.Dodge) want.Move = to.Normalized().Rotated(Vector3.Up, 1.4f);
            if (blow > _lead + 0.75f) want.Attack = true;
            return want;
        }
        _seen = null;
        if (gap > 1.55f + foe.Bulk) { want.Move = Den is null ? to.Normalized() : Go(me, foe.Position).Move; want.Sprint = gap > 12; } else want.Attack = true;
        return want;
    }
}
