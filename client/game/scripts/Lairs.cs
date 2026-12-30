using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>The Calamities of the wide world, each in its lair. They are wild groups of one, so <see cref="Herds"/> says when one is there and when it comes back; here it gets its lair, and the fight its words.</summary>
public partial class Main
{
    private readonly List<Lair> _lairs = [];
    /// <summary>When a group last gave its coin and body, by its number, as the age of this world. Only for those that come back sooner than they pay.</summary>
    private readonly Dictionary<int, double> _paidAt = [];

    /// <summary>The boss fight that is going on, if the player is in one.</summary>
    private BossFight? Battle => _lairs.Find(l => l.Fight.Fighting && l.Boss.Foe.Alive)?.Fight;

    /// <summary>Whoever fights as a boss gets a lair around the place where it lives.</summary>
    private void PutLair(Creature boss)
    {
        if (!_content.Bosses.ById.ContainsKey(boss.Kind.Id)) return;
        boss.Foe.Spent = PaidLately(boss);
        Creature Joins(Kind kind, Vector3 at, Foe foe) { var c = Spawn(kind, at, YawAt(_player.Position - at), level: foe.Level, seed: (ulong)_chance.Next(1 << 30)); c.Mind.Becomes(foe); return c; }
        var lair = new Lair(); AddChild(lair); lair.Setup(_world, _effects, boss, Joins, c => { if (c.Foe.Alive) _fight.Vanishes(c.Foe); _creatures.Remove(c); c.QueueFree(); }); lair.Told = (what, _) => TellBoss(lair, what); _lairs.Add(lair);
    }
    private bool PaidLately(Creature boss) => _paidAt.TryGetValue(boss.Mind.Herd, out var at) && _world.Age < at + WorldLife.PaysAgainAfterMinutes(_content, boss.Kind.Id) * 60;
    private static float YawAt(Vector3 way) => Mathf.Atan2(way.X, way.Z);

    /// <summary>After a boss has gone, however it went.</summary>
    private void DropLairs() { foreach (var l in _lairs) if (!IsInstanceValid(l.Boss) || !_creatures.Contains(l.Boss)) l.Clear(); _lairs.RemoveAll(l => l.IsQueuedForDeletion()); }

    private void StepLairs(float dt)
    {
        if (_lairs.Count == 0) { _world.Blackout = false; return; } DropLairs(); foreach (var l in _lairs) l.Step(dt);
        foreach (var l in _lairs) if (l.Boss.Foe is { Alive: false, Spent: false } && WorldLife.PaysAgainAfterMinutes(_content, l.Boss.Kind.Id) > 0 && !PaidLately(l.Boss)) _paidAt[l.Boss.Mind.Herd] = _world.Age;
        _world.Blackout = Battle is { Dark: true } dark && dark.Within(_player.Position.Plain());
    }

    /// <summary>Words for what one has to know at once. Marks on the ground say the rest.</summary>
    private void TellBoss(Lair lair, string what)
    {
        var name = _content.Name("creature", lair.Boss.Kind.Id);
        switch (what)
        {
            case "part": _hud.Notice($"boss.part.{lair.Fight.Part}", name); break;
            case "open": _hud.Notice("boss.open", name); break;
            case "calls" or "core" or "buds" or "false" or "falls" or "wind" or "tears": _hud.Notice($"boss.{what}"); break;
            case "dive" or "up": _hud.Notice("boss.away", name); break;
        }
        if (_link is null && what is ("through" or "falls")) _camera.Snap(_player.Position, _world);
    }

    // ---- saving ------------------------------------------------------------------------------

    /// <summary>What a boss called or made isn't kept, only how far its fight is. So the places of all others in their list stay the same.</summary>
    private void WithoutHelpers(Action then) { if (_lairs.Count == 0) { then(); return; } var all = _creatures.ToList(); _creatures.RemoveAll(c => c.Foe.CalledBy is not null); try { then(); } finally { _creatures.Clear(); _creatures.AddRange(all); } }

    /// <summary>How far each fight is, and who has paid. A part of the save of its own, read after everybody is back in place.</summary>
    private void KeepLairs(Keeper k)
    {
        List<int> of = [.. _lairs.Select(l => l.Boss.Mind.Herd)]; k.All(of, k.It); 
        foreach (var n in of) { var l = _lairs.Find(l => l.Boss.Mind.Herd == n) ?? throw new System.IO.InvalidDataException("a saved fight has no boss"); l.Boss.Foe.Spent = k.It(l.Boss.Foe.Spent); l.Fight.Keep(k); }
        k.All(_paidAt, k.It, k.It);
    }
}
