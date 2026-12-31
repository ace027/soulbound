using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// Raids on Dawnwick and the other towns, in the played game. Only the town the player is in rings its bell and is played out. Then they come down a road, and four guards meet them outside the gate. The guards win without help, so the player may join, dress wounds, or stay away.
/// <see cref="LiveCombat"/> decides what every blow does and who defended the town.
/// </summary>
public partial class Main
{
    private const float FarFromRaid = 85, GuardReach = 2.8f, AwaySeconds = 45, AloneSeconds = 20;
    private const double GuardSwing = 1.5;
    private static readonly Vector2[] Posts = [.. new Vector2[] { new(-4.5f, -77), new(-1.6f, -78.5f), new(1.6f, -78.5f), new(4.5f, -77) }.Select(p => Land.Town + p)];
    private static readonly Vector2 RaidFrom = new(19, 112);
    /// <summary>Where a raid is met: the guards' places, where the raiders begin, and the way from the one to the other.</summary>
    private sealed record RaidPlace(string Town, Vector2[] Posts, Vector2 From, Vector2 Out) { public Vector2 Side => new(-Out.Y, Out.X); public float Yaw => Mathf.Atan2(Out.X, Out.Y); }
    private static readonly RaidPlace AtDawnwick = new(People.TownHome, Posts, RaidFrom, new(0, -1));
    private RaidPlace _field = AtDawnwick;
    /// <summary>The town whose bell the player would hear, and for how many seconds they have been there.</summary>
    private string? _bellTown;
    private double _bellFor;
    /// <summary>The last bell of a town of the seed.</summary>
    private (string Town, int Day) _rung = ("", -1);
    /// <summary>Whoever of those towns has been called to a gate and isn't back yet.</summary>
    private readonly HashSet<string> _mustered = [];
    /// <summary>Room for <see cref="SendGuardsBack"/>, which is asked in every frame.</summary>
    private readonly List<string> _toSend = [];
    private Person? Known(string id) { for (var i = 0; i < _folk.All.Count; i++) if (_folk.All[i].Def.Id == id) return _folk.All[i]; return null; }
    private double _raidStrikesAt, _guardsStrikeAt, _awayFor, _aloneFor, _unmetFor;
    /// <summary>The day the bell last rang, and the day whose raid is over. Both belong to the world, not to a life.</summary>
    private int _bellRungOn = -1, _raidOver = -1;

    private RaidRules RaidRules => _content.Quests.Rules.Raids;
    private IEnumerable<Creature> Raiders => _creatures.Where(c => c.Foe.Raids);
    private string[] Defenders => _fight.Life.Quests.Raid?.Defenders ?? Raids.Defenders(_fight.Life, _field.Town);
    private Person Guard(int i) => _folk.Of(Defenders[i], _fight.Life);
    /// <summary>Whether this one is a guard whom the raids call away and send back.</summary>
    private bool Answers(PersonDef p) => RaidRules.Guards.Contains(p.Id) || _mustered.Contains(p.Id);

    /// <summary>As far from a town as its bell carries: where its people can be seen from, and a little farther than Dawnwick's farms.</summary>
    private const float BellMeters = 160;
    private string? Hears() => _world.Below is not null ? null : new Vector2(_player.Position.X, _player.Position.Z).DistanceTo(Land.Town) < Land.TownRadius + BellMeters ? People.TownHome : _world.Wide is null ? null : _world.Towns?.Close(_player.Position, BellMeters);
    private RaidPlace? FieldOf(string town, bool wait = false)
    {
        if (town == People.TownHome) return AtDawnwick; if (_field.Town == town) return _field; if (_world.Towns?.Day(town, wait)?.Raid is not { } f) return null;
        return new(town, [.. f.Posts.Select(p => _world.Wide!.Here(p.X, p.Z))], _world.Wide!.Here(f.From.X, f.From.Z), new((float)f.OutX, (float)f.OutZ));
    }
    private int LastRaidOn(string town) => town == People.TownHome ? _raidOver : _fight.Life.Towns.Raided.GetValueOrDefault(town, -1);
    private bool Rang(string town, int day) => town == People.TownHome ? _bellRungOn == day : _rung == (town, day);
    /// <summary>Which way from the town its raiders come.</summary>
    private string RaidSide => Compass(new Vector3(_field.Out.X, 0, _field.Out.Y));
    private string RaidWord(string id, params object[] with) => _field.Town == People.TownHome ? Ui.Word(_content, id, with) : Ui.Word(_content, id + ".town", [.. with, Areas.PlaceName(_content, _field.Town), Ui.Word(_content, $"way.{RaidSide}")]);

    /// <summary>A new life, or one that was picked up again: nobody comes at once.</summary>
    private void BeginRaids() { _bellTown = null; _bellFor = 0; _rung = ("", -1); _mustered.Clear(); _field = _fight.Life.Quests.Raid is { } raid ? FieldOf(raid.Town, wait: true) ?? AtDawnwick : AtDawnwick; }

    private void PutRaiders()
    {
        var raid = _fight.Life.Quests.Raid!;
        for (var i = 0; i < raid.Foes.Count; i++)
        {
            var at = _field.From + _field.Side * ((i % 3 - 1) * 1.8f) + _field.Out * (i / 3 * 2.4f); var c = Spawn(Kind.Of(raid.Foes[i]), _world.Clear(_world.On(at.X, at.Y), 0.8f)); c.Serve(foe => foe.Raids = true, waits: false);
        }
        InOrder();
    }

    private void StepRaid(float dt)
    {
        var life = _fight.Life; var day = WorldDay; var hour = _world.Sky.Hour;
        if (life.Quests.Raid is not { } raid)
        {
            foreach (var c in Raiders.Where(c => !c.Angry).ToList()) Dismiss([c]);
            var near = Hears(); if (near != _bellTown) { _bellTown = near; _bellFor = 0; } else _bellFor += dt;
            // Where the player isn't, or came too late to hear the bell, the guards hold the gate and nobody has to watch.
            GoesBy(People.TownHome); GoesBy(_rung.Town); if (near is not null) GoesBy(near);
            void GoesBy(string town) { if (town != "" && Raids.On(_content, _world.Seed, town, day) && LastRaidOn(town) < day && hour >= Raids.Hour(_content, _world.Seed, town, day) && !(town == near && Rang(town, day))) WentBy(town, day); }
            if (near is null || !Raids.On(_content, _world.Seed, near, day) || LastRaidOn(near) >= day || FieldOf(near) is not { } field) { SendGuardsBack(); return; }
            var comes = Raids.Hour(_content, _world.Seed, near, day); if (_field.Town != near) { SendGuardsBack(); _field = field; }
            if (!Rang(near, day))
            {
                if (hour < Raids.BellHour(_content, _world.Seed, near, day)) { SendGuardsBack(); return; } if (near == People.TownHome) _bellRungOn = day; else _rung = (near, day);
                _hud.Notice("raid.bell"); _hud.Found([RaidWord("raid.bell.more", RaidIn(comes - hour))]); GD.Print($"The bell rings in {near}.");
            }
            Man();
            if (hour >= comes && _bellFor >= RaidRules.AfterArrival && !_fight.Alarmed && !Turned.Any(c => c.Foe.Alive)) { raid = _fight.BeginRaid(_world.Seed, near, day); _awayFor = _aloneFor = 0; PutRaiders(); _hud.Tell(RaidWord(raid.ByAChampion ? "raid.begins.champion" : "raid.begins")); GD.Print($"A raid: {string.Join(", ", raid.Foes)}."); if (Playing) Save(Now(), wait: false); }
            return;
        }
        Man(); var foes = Raiders.ToList(); var here = _world.Below is null && !_player.Down && new Vector2(_player.Position.X, _player.Position.Z).DistanceTo(_field.Posts[1]) < FarFromRaid;
        if (!here)
        {
            // Nobody sees it, so it isn't played out. It goes the way it always goes.
            _fight.AwayFromRaid(); _awayFor += dt; if (_awayFor >= AwaySeconds && !_fight.InFight) EndRaid(foes); return;
        }
        March(foes, raid); _fight.FarFromGate(new Vector2(_player.Position.X, _player.Position.Z).DistanceTo(_field.Posts[1]));
        // A leader whose host is beaten turns back, unless the player has a fight with them. The guards alone would need half an hour for a champion.
        var lead = foes.Where(c => c.Solid).ToList(); if (raid.Foes.Count < 2 || raid.Foes[^1] == raid.Foes[0] || lead is not [{ Angry: false, Foe.GaveUp: false } last] || last.Kind.Id != raid.Foes[^1]) _aloneFor = 0;
        else if ((_aloneFor += dt) >= AloneSeconds) { last.SendOff(); _hud.Notice("raid.turns_back", _content.Name("creature", last.Kind.Id)); GD.Print($"The {last.Kind.Id} turns back."); }
        // With nobody left to stand in their way they take what they came for and go.
        if (raid.Guards.All(g => g < 0) && !_fight.InFight && foes.Exists(c => c.Solid)) { if ((_unmetFor += dt) >= AwaySeconds) foreach (var c in foes) c.SendOff(); } else _unmetFor = 0;
        if (foes.TrueForAll(c => !c.Solid) && !_fight.InFight) EndRaid(foes);
    }

    /// <summary>In how many minutes they come, if that is in so many hours of the world. Whoever has only just arrived has a moment longer.</summary>
    private double RaidIn(double hours) => Math.Max(1, Math.Ceiling(Math.Max(hours / WorldClock.Hours * _world.Days.DayMinutes, (RaidRules.AfterArrival - _bellFor) / 60)));

    private void EndRaid(List<Creature> foes)
    {
        var (away, town) = (_fight.Life.Quests.Raid!.Missed, _fight.Life.Quests.Raid.Town); var end = _fight.EndRaid(foes.ConvertAll(c => c.Foe))!; if (town == People.TownHome) _raidOver = WorldDay; Dismiss(foes);
        _hud.Tell(end.Defended ? RaidWord("raid.defended") : Ui.Word(_content, "raid.held")); GD.Print($"The raid is over: defended {end.Defended}, share {end.Share:0.00}{(away ? ", away for some of it" : "")}{(_fight.Fallen ? ", fallen" : "")}."); if (end.Earned is { } earned) OnGained(earned);
        if (town == People.TownHome) TooLate();
        if (Playing) Save(Now(), wait: true);
    }

    /// <summary>A raid that the player wasn't there for.</summary>
    private void WentBy(string town, int day) { _fight.RaidWentBy(town, day); if (town != People.TownHome) return; _raidOver = day; TooLate(); }

    /// <summary>Nobody can fight or get ready for one that is over.</summary>
    private void TooLate()
    {
        foreach (var q in _fight.Life.Quests.Held.Where(q => Quests.Def(_fight.Life, q).Raid && !Quests.Choosing(_fight.Life, q)).ToList()) _fight.NoLongerPossible(q);
    }

    /// <summary>The guards go to their places outside the gate, and stay there.</summary>
    private void Man() { var who = Defenders; for (var i = 0; i < who.Length; i++) { if (_folk.All.FirstOrDefault(x => x.Def.Id == who[i]) is not { } p) continue; if (_field.Town != People.TownHome) _mustered.Add(who[i]); if (p.Away || _fight.Life.Quests.Raid?.Guards[i] < 0 || RaidThere is { Coming: false } raid && raid.Guards.ElementAtOrDefault(i) == RaidView.Nobody) continue; if (!p.Marches && (p.Led is not { } at || new Vector2(at.X, at.Z).DistanceTo(_field.Posts[i]) > 0.6f) && !p.Busy) p.March(_field.Posts[i], 3.6f); p.LedYaw = p.Marches ? p.LedYaw : _field.Yaw; } }

    /// <summary>After it they walk back to where they would be now, and go on with their day.</summary>
    private void SendGuardsBack() { if (_link is null && _fight.Alarmed) return; _toSend.Clear(); _toSend.AddRange(RaidRules.Guards); foreach (var id in _mustered) _toSend.Add(id); foreach (var id in _toSend) { if (Known(id) is not { } p) { _mustered.Remove(id); continue; } p.Lies = false; if (p.Away) continue; if (p.Led is null) _mustered.Remove(id); else if (!p.Marches) if (p.Back) { p.Led = null; p.Back = false; } else { p.March(p.At(_world.Sky.Hour).At, 1.4f); p.Back = true; } } }

    private void March(List<Creature> foes, Raid raid)
    {
        var standing = Enumerable.Range(0, raid.Guards.Length).Where(i => raid.Guards[i] > 0).ToList(); for (var i = 0; i < raid.Guards.Length; i++) Guard(i).Lies = raid.Guards[i] is <= 0 and >= 0;
        // Each goes for the guard next to it. Whoever the player keeps busy, or who comes near the player, minds the player.
        foreach (var c in foes) c.Orders = c.Foe.Fights && standing.Count > 0 ? Guard(standing.MinBy(i => Guard(i).Position.DistanceTo(c.Position))).Position : standing.Count == 0 && c.Foe.Fights ? _world.On(_field.Posts[1].X, _field.Posts[1].Y) : null;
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
        for (var n = 0; n < wounds.Length; n++)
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
        if (_fight.Life.Quests.Raid is not { } raid) { return _bellTown is { } town && _field.Town == town && Rang(town, WorldDay) && LastRaidOn(town) < WorldDay ? (RaidWord("raid.name"), RaidWord("raid.comes", RaidIn(Raids.Hour(_content, _world.Seed, town, WorldDay) - _world.Sky.Hour))) : null; }
        var share = _fight.RaidShare(Raiders.Select(c => c.Foe)); return (RaidWord("raid.name"), Ui.Word(_content, "raid.left", Raiders.Count(c => c.Foe.Alive)) + "  ·  " + (raid.Missed ? Ui.Word(_content, "raid.missed") : Ui.Word(_content, "raid.share", Math.Min(100, Math.Floor(share / RaidRules.Share * 100)))));
    }
}
