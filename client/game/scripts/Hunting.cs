using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Those who come for a bounty, in the played game: they set out far away, go to where the player was last seen, look around there, and give up when nobody sees them for a while. <see cref="Patrols"/> says who comes and when.</summary>
public partial class Main
{
    private const float LooksAround = 14;
    private Vector3 _lastSeen;
    private double _unseenFor, _lookAgain;
    private int _looks;

    private PatrolRules PatrolRules => _content.Factions.Rules.Patrols;
    private IEnumerable<Creature> Hunters => _creatures.Where(c => c.Foe.Patrol);
    private static float FromTown(Vector3 at) => new Vector2(at.X, at.Z).DistanceTo(Land.Town);

    private void BeginPatrols()
    {
        _unseenFor = _lookAgain = 0; _looks = 0; _lastSeen = _player.Position; if (_fight.Life.Patrol is { } patrol) PutHunters(patrol, _player.Position + Vector3.Forward * (float)PatrolRules.FromMeters);
        _fight.BountyPaid += faction => { _hud.Notice("patrol.paid", _content.Name("faction", faction)); GD.Print($"{faction} has paid the bounty."); };
    }

    private void PutHunters(Patrol patrol, Vector3 at)
    {
        for (var i = 0; i < patrol.Soldiers + (patrol.Led ? 1 : 0); i++)
        {
            var kind = Kind.Of(i == patrol.Soldiers ? PatrolRules.Leader : PatrolRules.Soldier); var spot = at + new Vector3((i % 2 * 2 - 1) * 1.4f, 0, i / 2 * 2.2f);
            var c = Spawn(kind, _world.Clear(_world.On(spot.X, spot.Z), 0.8f)); c.Serve(foe => LiveCombat.Hunts(foe, patrol), waits: false); c.Wears(Person.Tint(patrol.Faction).Darkened(0.25f));
        }
        InOrder();
    }

    /// <summary>Open ground as far off as they appear, behind the player's back if there is any, and never in the town.</summary>
    private Vector3? WhereFrom()
    {
        var here = _player.Position; var back = _camera.Yaw + Mathf.Pi;
        for (var i = 0; i < 16; i++)
        {
            var turn = back + (i % 2 * 2 - 1) * ((i + 1) / 2) * Mathf.Tau / 16; var at = here + new Vector3(Mathf.Sin(turn), 0, Mathf.Cos(turn)) * (float)PatrolRules.FromMeters; var flat = new Vector2(at.X, at.Z);
            if (_fight.Home is { } home && new Vector2(home.Stone.X, home.Stone.Y).DistanceTo(flat) < _content.Settlements.Tiers[0].ClaimMeters + 5) continue;   // nobody is sent into somebody's yard
            if (World.Within(at) == at && !_world.Safe(at) && _world.Free(flat, 1.5f) && _world.Water(at) < -900) return _world.On(at.X, at.Z);
        }
        return null;
    }

    private void StepPatrol(float dt)
    {
        if (_fight.Life.Patrol is not { } patrol)
        {
            if (Hunters.Any()) Dismiss(Hunters);
            if (_world.Below is not null || FromTown(_player.Position) < PatrolRules.TownMeters || _world.Safe(_player.Position) || !MayEvolve || !Patrols.Due(_fight.Life, _world.Seed, WorldDay, _world.Sky.Hour)) return;
            if (WhereFrom() is not { } from || _fight.BeginPatrol(_world.Seed, WorldDay, _world.Sky.Hour) is not { } comes) return;
            PutHunters(comes, from); _lastSeen = _player.Position; _unseenFor = _lookAgain = 0; _looks = 0; _hud.Notice("patrol.comes", _content.Name("faction", comes.Faction), Ui.Word(_content, $"way.{Compass(from - _player.Position)}"), comes.Soldiers + (comes.Led ? 1 : 0)); GD.Print($"{comes.Faction} sends {comes.Soldiers} soldiers{(comes.Led ? " and a leader" : "")}."); if (Playing) Save(Now(), wait: true);
            return;
        }
        var foes = Hunters.ToList(); if (_fight.Fallen) { Over(null); return; }
        if (foes.TrueForAll(c => !c.Solid) && !_fight.InFight) { Over("patrol.beaten"); return; }
        if (_world.Below is not null || _world.Safe(_player.Position) || Haven(_player.Position)) { Over("patrol.gone"); return; }
        // Whoever sees the player tells the others.
        if (foes.Exists(c => c.Angry && _fight.Sees(c.Foe))) { _lastSeen = _player.Position; _unseenFor = _lookAgain = 0; _looks = 0; foreach (var c in foes) if (c.Foe.Fights && !c.Angry && c.Position.DistanceTo(_player.Position) < 30) c.Provoke(); }
        else if ((_unseenFor += dt) >= PatrolRules.GiveUpSeconds * _fight.HuntedFor) { Over("patrol.gone"); return; }
        else if (_unseenFor >= _lookAgain && foes.Exists(c => c.Foe.Fights && c.Position.DistanceTo(_lastSeen) < LooksAround + 6)) { _lookAgain = _unseenFor + 9; _looks++; }
        var around = _looks == 0 ? _lastSeen : _lastSeen + new Vector3(Mathf.Sin(_looks * 2.4f), 0, Mathf.Cos(_looks * 2.4f)) * LooksAround; foreach (var c in foes) c.Orders = c.Foe.Fights ? around : null;

        void Over(string? why) { _fight.EndPatrol(); Dismiss(foes); if (why is not null) _hud.Notice(why); GD.Print($"The patrol is over: {why ?? "the player fell"}."); if (Playing) Save(Now(), wait: false); }
    }

    /// <summary>How the hunt stands, for the corner of the screen.</summary>
    private (string Name, string What)? PatrolNote()
    {
        if (_link is not null) return PatrolNoteTogether();
        if (_fight.Life.Patrol is not { } patrol) return null; var left = Hunters.Count(c => c.Foe.Fights);
        return (Ui.Word(_content, "patrol.name", _content.Name("faction", patrol.Faction)), _unseenFor <= 0 ? Ui.Word(_content, "patrol.seen", left) : Ui.Word(_content, "patrol.looking", left, Math.Max(1, Math.Ceiling(PatrolRules.GiveUpSeconds * _fight.HuntedFor - _unseenFor))));
    }

    private void KeepPatrol(Keeper k) { _lastSeen = k.It(_lastSeen); _unseenFor = k.It(_unseenFor); _lookAgain = k.It(_lookAgain); _looks = k.It(_looks); }
}
