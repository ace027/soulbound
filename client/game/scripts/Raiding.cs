using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// Raids on Dawnwick, in the played game. The bell rings first, then they come down the north road, and four guards meet them outside the gate. The guards win without help, so the player may join, dress wounds, or stay away.
/// <see cref="LiveCombat"/> decides what every blow does and who defended the town.
/// </summary>
public partial class Main
{
    private const float FarFromRaid = 85, GuardReach = 2.8f, AwaySeconds = 45, AloneSeconds = 20;
    private const double GuardSwing = 1.5;
    private static readonly Vector2[] Posts = [.. new Vector2[] { new(-4.5f, -77), new(-1.6f, -78.5f), new(1.6f, -78.5f), new(4.5f, -77) }.Select(p => Land.Town + p)];
    private static readonly Vector2 RaidFrom = new(19, 112);
    private double _raidStrikesAt, _guardsStrikeAt, _awayFor, _aloneFor, _unmetFor;
    /// <summary>The day the bell last rang, and the day whose raid is over. Both belong to the world, not to a life.</summary>
    private int _bellRungOn = -1, _raidOver = -1;

    private RaidRules RaidRules => _content.Quests.Rules.Raids;
    private IEnumerable<Creature> Raiders => _creatures.Where(c => c.Foe.Raids);
    private Person Guard(int i) => _folk.All.First(p => p.Def.Id == RaidRules.Guards[i]);

    private void PutRaiders()
    {
        var raid = _fight.Life.Quests.Raid!;
        for (var i = 0; i < raid.Foes.Count; i++)
        {
            var at = RaidFrom + new Vector2((i % 3 - 1) * 1.8f, -(i / 3) * 2.4f); var c = Spawn(Kind.Of(raid.Foes[i]), _world.Clear(_world.On(at.X, at.Y), 0.8f)); c.Serve(foe => foe.Raids = true, waits: false);
        }
        InOrder();
    }

    private void StepRaid(float dt)
    {
        var life = _fight.Life; var day = WorldDay; var hour = _world.Sky.Hour;
        if (life.Quests.Raid is not { } raid)
        {
            foreach (var c in Raiders.Where(c => !c.Angry).ToList()) Dismiss([c]);
            if (!Raids.On(_content, day) || _raidOver >= day) { SendGuardsBack(); if (_raidOver < day && hour >= 23) _raidOver = day; return; }
            var comes = Raids.Hour(_content, _world.Seed, day);
            if (_bellRungOn != day && hour >= Raids.BellHour(_content, _world.Seed, day) && hour < comes)
            {
                _bellRungOn = day; _hud.Notice("raid.bell"); _hud.Found([Ui.Word(_content, "raid.bell.more", Math.Ceiling((comes - hour) / WorldClock.Hours * _world.Days.DayMinutes))]); GD.Print("The bell rings.");
            }
            if (_bellRungOn != day) return;
            Man();
            if (hour >= comes && !_fight.Alarmed && !Turned.Any(c => c.Foe.Alive)) { raid = _fight.BeginRaid(_world.Seed, day); _awayFor = _aloneFor = 0; PutRaiders(); _hud.Notice(raid.ByAChampion ? "raid.begins.champion" : "raid.begins"); GD.Print($"A raid: {string.Join(", ", raid.Foes)}."); if (Playing) Save(Now(), wait: false); }
            return;
        }
        Man(); var foes = Raiders.ToList(); var here = _world.Below is null && !_player.Down && new Vector2(_player.Position.X, _player.Position.Z).DistanceTo(Posts[1]) < FarFromRaid;
        if (!here)
        {
            // Nobody sees it, so it isn't played out. It goes the way it always goes.
            _fight.AwayFromRaid(); _awayFor += dt; if (_awayFor >= AwaySeconds && !_fight.InFight) EndRaid(foes); return;
        }
        March(foes, raid); _fight.FarFromGate(new Vector2(_player.Position.X, _player.Position.Z).DistanceTo(Posts[1]));
        // A leader whose host is beaten turns back, unless the player has a fight with them. The guards alone would need half an hour for a champion.
        var lead = foes.Where(c => c.Solid).ToList(); if (lead is not [{ Angry: false, Foe.GaveUp: false } last] || last.Kind.Id != RaidRules.Leader && last.Kind.Id != RaidRules.Champion) _aloneFor = 0;
        else if ((_aloneFor += dt) >= AloneSeconds) { last.SendOff(); _hud.Notice("raid.turns_back", _content.Name("creature", last.Kind.Id)); GD.Print($"The {last.Kind.Id} turns back."); }
        // With nobody left to stand in their way they take what they came for and go.
        if (raid.Guards.All(g => g < 0) && !_fight.InFight && foes.Exists(c => c.Solid)) { if ((_unmetFor += dt) >= AwaySeconds) foreach (var c in foes) c.SendOff(); } else _unmetFor = 0;
        if (foes.TrueForAll(c => !c.Solid) && !_fight.InFight) EndRaid(foes);
    }

    private void EndRaid(List<Creature> foes)
    {
        var away = _fight.Life.Quests.Raid!.Missed; var end = _fight.EndRaid(foes.ConvertAll(c => c.Foe))!; _raidOver = WorldDay; Dismiss(foes);
        _hud.Notice(end.Defended ? "raid.defended" : "raid.held"); GD.Print($"The raid is over: defended {end.Defended}, share {end.Share:0.00}{(away ? ", away for some of it" : "")}{(_fight.Fallen ? ", fallen" : "")}."); if (end.Earned is { } earned) OnGained(earned);
        // Nobody can fight or get ready for one that is over.
        foreach (var q in _fight.Life.Quests.Held.Where(q => Quests.Def(_fight.Life, q).Raid && !Quests.Choosing(_fight.Life, q)).ToList()) _fight.NoLongerPossible(q);
        if (Playing) Save(Now(), wait: true);
    }

    /// <summary>The guards go to their places outside the gate, and stay there.</summary>
    private void Man() { for (var i = 0; i < RaidRules.Guards.Length; i++) { var p = Guard(i); if (p.Away || _fight.Life.Quests.Raid?.Guards[i] < 0 || RaidThere is { Coming: false } raid && raid.Guards.ElementAtOrDefault(i) == RaidView.Nobody) continue; if (!p.Marches && (p.Led is not { } at || new Vector2(at.X, at.Z).DistanceTo(Posts[i]) > 0.6f) && !p.Busy) p.March(Posts[i], 3.6f); p.LedYaw = p.Marches ? p.LedYaw : Mathf.Pi; } }

    /// <summary>After it they walk back to where they would be now, and go on with their day.</summary>
    private void SendGuardsBack() { if (_link is null && _fight.Alarmed) return; var gone = true; for (var i = 0; i < RaidRules.Guards.Length; i++) { var p = Guard(i); p.Lies = false; if (p.Away) continue; if (p.Led is not null && !p.Marches) if (p.Back) { p.Led = null; p.Back = false; } else { p.March(p.At(_world.Sky.Hour).At, 1.4f); p.Back = true; } } }

    private void March(List<Creature> foes, Raid raid)
    {
        var standing = Enumerable.Range(0, RaidRules.Guards.Length).Where(i => raid.Guards[i] > 0).ToList(); for (var i = 0; i < RaidRules.Guards.Length; i++) Guard(i).Lies = raid.Guards[i] is <= 0 and >= 0;
        // Each goes for the guard next to it. Whoever the player keeps busy, or who comes near the player, minds the player.
        foreach (var c in foes) c.Orders = c.Foe.Fights && standing.Count > 0 ? Guard(standing.MinBy(i => Guard(i).Position.DistanceTo(c.Position))).Position : standing.Count == 0 && c.Foe.Fights ? _world.On(Posts[1].X, Posts[1].Y) : null;
        if (_raidStrikesAt <= _fight.Time)
        {
            _raidStrikesAt = _fight.Time + _content.Config.Assumed.Combat.CreatureAttackIntervalSeconds;
            foreach (var c in foes) if (c.Free) foreach (var i in standing) if (Guard(i).Position.DistanceTo(c.Position) < GuardReach) { c.Swing(Guard(i).Position); Told(Guard(i).Head, _fight.StrikesGuard(c.Foe, i), "ff9d7a"); break; }
        }
        if (_guardsStrikeAt <= _fight.Time)
        {
            _guardsStrikeAt = _fight.Time + GuardSwing;
            foreach (var i in standing) if (foes.Where(c => c.Foe.Fights && c.Position.DistanceTo(Guard(i).Position) < GuardReach).MinBy(c => c.Foe.Hp) is { } foe) { Guard(i).Swing(foe.Position); Told(foe.Middle + Vector3.Up * 0.5f, _fight.GuardStrikes(i, foe.Foe), "cfe0ff"); foe.StruckByAnother(Guard(i).Position); }
        }
        void Told(Vector3 at, double harm, string color) { if (harm > 0) _effects.Number(at, $"{Math.Max(1, harm):0}", new Color(color), 0.6f); }
    }

    /// <summary>A guard who is hurt, and the bandage for it.</summary>
    private (string Word, Action Use)? OfferDressing()
    {
        double[] wounds = _link is null ? _fight.Life.Quests.Raid?.Guards ?? [] : RaidThere is { Coming: false } there ? [.. there.Guards.Select(g => g == RaidView.Nobody ? -1 : g / 100.0)] : []; if (wounds.Length == 0 || _bot is not null && _errand is null) return null;
        for (var n = 0; n < RaidRules.Guards.Length; n++)
        {
            var i = n; if (wounds[i] is > 0.75 or < 0 || Guard(i).Position.DistanceTo(_player.Position) > 2) continue;
            _questOffer = Ui.Word(_content, "raid.dress", Guard(i).Called, Math.Ceiling(wounds[i] * 100));
            return ("quest.key", () => { if (_link is not null) { AsksQuest(new(QuestAct.Dress, "", At: RaidRules.Guards[i])); _dresses = i; } else if (_fight.DressWounds(i) is var use && use == QuestUse.Done) { _effects.Ring(Guard(i).Position + Vector3.Up, 1.4f, new Color("8ff0c8"), 0.5f, 0); _hud.Notice("raid.dressed", Guard(i).Called); } else _hud.Notice($"talk.quest.{TalkScreen.Word(use)}"); });
        }
        return null;
    }

    /// <summary>How the raid stands, for the corner of the screen: how many are left, and whether the player's part is enough to have defended the town.</summary>
    private (string Name, string What)? RaidNote()
    {
        if (_link is not null) return RaidNoteTogether();
        if (_fight.Life.Quests.Raid is not { } raid) { var hour = _world.Sky.Hour; return _bellRungOn == WorldDay && _raidOver < WorldDay && Raids.Hour(_content, _world.Seed, WorldDay) is var comes && hour < comes ? (Ui.Word(_content, "raid.name"), Ui.Word(_content, "raid.comes", Math.Ceiling((comes - hour) / WorldClock.Hours * _world.Days.DayMinutes))) : null; }
        var share = _fight.RaidShare(Raiders.Select(c => c.Foe)); return (Ui.Word(_content, "raid.name"), Ui.Word(_content, "raid.left", Raiders.Count(c => c.Foe.Alive)) + "  ·  " + (raid.Missed ? Ui.Word(_content, "raid.missed") : Ui.Word(_content, "raid.share", Math.Min(100, Math.Floor(share / RaidRules.Share * 100)))));
    }
}
