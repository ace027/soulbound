using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>The great ones in a world that a server decides. It says how each fight stands, a few times each second, and here the same lairs show it as in the game played alone.</summary>
public partial class Main
{
    /// <summary>A lair of which nothing was heard for so long isn't there any more, or is far away.</summary>
    private const double LairSilent = 5;
    private readonly Dictionary<Creature, int> _lairHeard = [];

    private Lair? LairOf(int number) => number >= 0 && number < _creatures.Count ? _lairs.Find(l => l.Boss == _creatures[number]) : null;

    private void StepLairsTogether(float dt)
    {
        var link = _link!; var near = new HashSet<Creature>();
        foreach (var (number, (update, of, how)) in link.Lairs.ToList())
        {
            if (number >= link.Beasts.Count || link.Beasts[number] != of || link.Time - update * PlayedRegion.Seconds > LairSilent) { link.Lairs.Remove(number); continue; }
            var boss = _creatures[number]; near.Add(boss); var lair = LairOf(number);
            if (lair is null) { var made = lair = new Lair(); AddChild(lair); lair.Setup(_world, _effects, boss, how.Middle, n => n < _creatures.Count && link.Beasts[n].Came?.What == Errand.Thing ? _creatures[n] : null); lair.Told = (what, _) => TellBoss(made, what); _lairs.Add(lair); _lairHeard.Remove(boss); }
            var fight = (SeenFight)lair.Fight; if (_lairHeard.GetValueOrDefault(boss, -1) != update) { _lairHeard[boss] = update; fight.Hears(how, link.Time); }
        }
        foreach (var l in _lairs) if (!near.Contains(l.Boss)) { l.Clear(); _lairHeard.Remove(l.Boss); }
        _lairs.RemoveAll(l => l.IsQueuedForDeletion());
        foreach (var l in _lairs) { ((SeenFight)l.Fight).Passes(link.Time, dt, l.PlayerSeen); l.Step(dt); }
        _world.Blackout = Battle is { Dark: true } dark && dark.Within(_player.Position.Plain());
    }
}
