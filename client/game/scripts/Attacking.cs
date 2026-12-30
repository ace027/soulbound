using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>What attacking somebody adds to a talk: the last choice, what it will cost, and one more question.</summary>
public partial class TalkScreen
{
    /// <summary>The player means it.</summary>
    public event Action? Attacks;
    /// <summary>They stand in a temple or beside a shrine, where nobody is attacked.</summary>
    public bool Sacred { get; init; }

    /// <summary>The trader at the gate still risks one small job with those who have a price on their head.</summary>
    private bool Hunted => _who.Role == "gate_trader" && Reputation.TierOf(Life, Reputation.RulerOf(_content, _who.Home)) == Tier.Hunted;

    private IEnumerable<(string, string, string?, bool, Action)> AttackLines()
    {
        if (_fight.MayAttack(_who, Sacred) == AttackUse.Done) yield return ("attack", Say("attack"), Say("attack.means"), true, AskOnceMore);
    }

    private void AskOnceMore()
    {
        _backTo = Start; var deeds = _content.Factions.Rules.Deeds; string Cost(string deed) => Soulbound.Game.Main.Standing.Number(Math.Abs(deeds[deed]));
        Tell(Say("attack.sure", _called, Cost("struck"), _content.Name("faction", _who.Faction)) + "\n" + Say("attack.death", Cost(Rules.Attacks.IsGuard(_who) ? "guard_killed" : "member_killed"))); _head.Text = "";
        Offer(("no", Say("attack.no"), null, true, Start), ("yes", Say("attack.yes"), Say(Rules.Attacks.FightsBack(_content, _who) ? "attack.yes.fights" : "attack.yes.runs"), true, () => Attacks?.Invoke())); _card.OffsetTop -= 44;   // four lines need more room
    }
}

/// <summary>
/// Attacks on the people of the town, in the played game. A <see cref="Creature"/> stands in for whoever is in a fight, and they are themselves again when it is over.
/// <see cref="LiveCombat"/> decides what a blow costs and when the guards come.
/// </summary>
public partial class Main
{
    /// <summary>How near a guard runs up before the fight begins, how fast, and how far from the player nobody follows somebody who runs.</summary>
    private const float GuardMeets = 9, GuardRuns = 5.6f, OutOfSight = 45, DawnHour = 6;
    private static readonly Vector2 DawnwicksStall = Land.Town + new Vector2(4.4f, -71.5f);
    /// <summary>The town the player is at. Everything about gates, guards and traders asks for it.</summary>
    private string TownHere => _fight.Life.Towns.Here;
    private bool AtHome => TownHere == People.TownHome;
    private Vector2 GateStall => AtHome ? DawnwicksStall : _towns.Stall(TownHere) ?? new Vector2(1e6f, 1e6f);
    private double _marchAgain, _shutTold;
    private bool _chased, _alarmTold;
    private string _dying = "";

    private AttackRules AttackRules => _content.Factions.Rules.Attacks;
    /// <summary>The people who are in a fight, or lie there after one.</summary>
    private IEnumerable<Creature> Turned => _creatures.Where(c => c.Foe.Person is not null);
    private Person PersonOf(Creature c) => _folk.All.First(p => p.Def.Id == c.Foe.Person);
    private string GateTrader => AtHome ? _folk.Own.First(p => p.Def.Role == "gate_trader").Def.Id : Soulbound.Rules.Townsfolk.Id(TownHere, "gate_trader");
    private float FromPlayer(Vector3 at) => Dungeon.Under(_player.Position) ? 999 : at.DistanceTo(_player.Position);

    private void BeginAttacks()
    {
        _chased = _alarmTold = false; _marchAgain = _shutTold = 0; foreach (var p in _folk.All) p.Away = false; Renew(tell: false);
        _fight.Witnesses = who => _folk.All.Where(p => p.Visible && p.Def.Id != who.Id && p.Position.DistanceTo(_player.Position) < _content.Factions.Rules.WitnessMeters).Select(p => p.Def.Id);
        _fight.UntilMorning = () => ((DawnHour - _world.Sky.Hour + WorldClock.Hours) % WorldClock.Hours) / WorldClock.Hours * _content.Config.Spec.Time.InGameDayRealMinutes; _fight.WorldSeed = () => _world.Seed;
        _fight.PersonFell += (p, foe) => { _hud.Notice("attack.killed", People.Name(_content, p, _world.Seed)); GD.Print($"{p.Id} was killed."); };
        _fight.AlarmRaised += () => { _alarmTold = _chased = false; _marchAgain = 0; GD.Print("The guards know."); };
    }

    /// <summary>The temple with its garden, and the ground around a shrine.</summary>
    private bool Sacred(Vector3 at)
    {
        var off = new Vector2(at.X, at.Z) - Land.Town; return off.Y >= 20 && off.Y < Land.TownRadius && off.X is > -16 and < 18 || _world.Shrines.Exists(s => s.DistanceTo(at) < AttackRules.ShrineMeters) || _world.Wide is { } land && land.Shrines.Any(s => s.DistanceTo(new Vector2(at.X, at.Z)) < AttackRules.ShrineMeters);
    }

    /// <summary>Beside the trader outside the gate nobody touches the Hunted, or they would never find a way back. That doesn't help whoever has just struck somebody.</summary>
    private bool Haven(Vector3 at) => World.Shelter(at) && !World.InTown(at) || _world.AtShrine(at) || !_fight.Alarmed && new Vector2(at.X, at.Z).DistanceTo(GateStall) < _content.Factions.Rules.Patrols.NeutralMeters;

    private void Strike(Person who)
    {
        if (_link is not null) { _attacks = _link.Press(new Say(SayKind.Attack, who.Def.Id)); return; }
        if (_fight.Attack(who.Def, Sacred(who.Position)) is not { } foe) return;
        var c = TurnInto(who, foe); var fights = Attacks.FightsBack(_content, who.Def); _hud.Notice(fights ? "attack.begins" : "attack.runs", who.Called); GD.Print($"{who.Def.Id} is attacked, and {(fights ? "fights" : "runs")}."); if (fights) c.Provoke(); else SendForHelp(c);
    }

    private Creature TurnInto(Person who, Foe foe)
    {
        var c = Spawn(Kind.Of(foe.Def.Id), who.Position, who.Yaw); c.StandsFor(who, foe); c.Haven = Haven; c.Lingers = (float)AttackRules.DyingSeconds; who.Away = true; who.Visible = false; return c;
    }

    /// <summary>They are themselves again, where they are now, and walk back to their day.</summary>
    private void TurnBack(Creature c)
    {
        var who = PersonOf(c); _fight.Leaves(c.Foe); _creatures.Remove(c); c.Vanish(); _leaving.Add(c); who.Away = false; if (c.Foe.Hp <= 0) return;
        who.Led = c.Position; who.LedYaw = c.Yaw; who.March(who.At(_world.Sky.Hour).At, 1.4f); who.Back = true;
    }

    private Person? NearestGuard(Vector3 to) => _folk.All.Where(p => Guards(p.Def) && !p.Away && Losses.Lives(_fight.Life, p.Def.Id) && (p.Led is not null || !p.At(_world.Sky.Hour).Indoors)).MinBy(p => p.Position.DistanceTo(to));

    /// <summary>To the nearest guard, or home if there is none.</summary>
    private void SendForHelp(Creature c) { var to = NearestGuard(c.Position)?.Position is { } at ? new Vector2(at.X, at.Z) : PersonOf(c).Bed; c.RunAlong(Way.ThroughGate(_world, new Vector2(c.Position.X, c.Position.Z), to)); }

    private void StepAttacks(float dt)
    {
        Renew(tell: true);
        foreach (var c in Turned.ToList())
        {
            if (c.Foe.Hp <= 0) { if (c.Buried) TurnBack(c); continue; }
            if (c.Foe.Spared || _fight.Fallen) { TurnBack(c); continue; }
            if (Attacks.FightsBack(_content, PersonOf(c).Def)) { if (!c.Angry && !c.Yields) TurnBack(c); continue; }
            if (c.Foe.GaveUp) continue;
            // They run until somebody hears them, or until the player has lost them.
            if (!c.Runs || c.Stuck) SendForHelp(c); var guard = NearestGuard(c.Position); if (!c.RanThere && FromPlayer(c.Position) < OutOfSight && !(guard?.Position.DistanceTo(c.Position) < 2.5f)) continue;
            if (guard is not null && _fight.TellsAGuard(c.Foe)) { if (!_fight.Alarmed) _hud.Notice("attack.told", c.Named!); GD.Print($"{c.Foe.Person} told a guard."); } TurnBack(c);
        }
        foreach (var p in _folk.All) if (p is { Back: true, Marches: false, Away: false } && !RaidRules.Guards.Contains(p.Def.Id)) { p.Led = null; p.Back = false; }
        StepAlarm(); StepHunted();
    }

    /// <summary>Guards on duty nearby run up and fight, until the player is far from them all.</summary>
    private void StepAlarm()
    {
        if (!_fight.Alarmed) return; var here = _player.Position; var again = _fight.Time >= _marchAgain; if (again) _marchAgain = _fight.Time + 1.5;
        foreach (var c in _creatures) if (c.Kind == Kind.Battlemage && c.Solid && !c.Angry && !c.Foe.GaveUp && World.InTown(here) && FromPlayer(c.Position) < AttackRules.GuardsMeters) c.Provoke();
        foreach (var p in _folk.All) if (Guards(p.Def) && p.Visible && !p.Away && FromPlayer(p.Position) is var gap && gap < (p.Marches && !p.Back ? AttackRules.LoseMeters : AttackRules.GuardsMeters))
            if (gap < GuardMeets) Joins(p); else if (again) p.March(new Vector2(here.X, here.Z), GuardRuns);
        var after = _folk.All.Where(p => Guards(p.Def) && !p.Away && p.Marches && !p.Back).Select(p => p.Position).Concat(_creatures.Where(c => c.Foe.Alive && !c.Foe.Spared && (c.Foe.Person is not null && Guards(PersonOf(c).Def) || c.Kind == Kind.Battlemage && c.Angry)).Select(c => c.Position)).ToList();
        if (after.Count > 0 && !_alarmTold) { _hud.Notice("attack.alarm"); _alarmTold = true; } _chased |= after.Count > 0;
        if (after.Exists(at => FromPlayer(at) < AttackRules.LoseMeters)) return;
        _fight.CalmDown(); if (_chased && after.Count > 0) _hud.Notice("attack.calm"); else if (_fight.Time > _shutTold) _hud.Notice("attack.shut"); _shutTold = _fight.Time + 60;
        GD.Print("The guards have lost the player."); foreach (var c in Turned.Where(c => c.Foe.Alive && Guards(PersonOf(c).Def) && FromPlayer(c.Position) >= AttackRules.LoseMeters).ToList()) TurnBack(c); if (Playing) Save(Now(), wait: false);
    }

    private void Joins(Person guard) { var c = TurnInto(guard, _fight.GuardTurns(guard.Def)); c.Provoke(); GD.Print($"{guard.Def.Id} comes for the player."); }

    /// <summary>Guards at their posts go for whoever is hunted by those who run their town.</summary>
    private void StepHunted()
    {
        if (_fight.Alarmed || _fight.Fallen || _player.Down || Patrols.Sheltered(_fight.Life) || _fight.Life.Quests.Raid is not null || _world.Below is not null || Haven(_player.Position) || Reputation.TierOf(_fight.Life, Reputation.RulerHere(_fight.Life)) != Tier.Hunted) return;
        foreach (var p in _folk.All) if (Guards(p.Def) && p.Visible && !p.Away && FromPlayer(p.Position) < _content.Factions.Rules.Patrols.GuardMeters) { if (!_fight.InFight) _hud.Notice("guard.hunted"); Joins(p); }
    }

    // ---- the dying, and who comes after them ------------------------------------------------------

    /// <summary>Somebody who is dying has a word for those they loved.</summary>
    private (string Word, Action Use)? OfferDying()
    {
        if (_bot is not null && _errand is null || _fight.InFight || _bends >= 0) return null; var life = _fight.Life;
        foreach (var c in Turned)
        {
            if (c.Foe.Hp > 0 || c.Buried || c.Position.DistanceTo(_player.Position) > 2.2f || Losses.Unheard(life, c.Foe.Person!) is not { } dead || _folk.All.FirstOrDefault(p => Losses.Hears(life, p.Def, dead)) is not { } listener) continue;
            _dying = c.Named!; return ("dying.key", () => { void Hears() { _hud.Notice($"dying.{_folk.All.ToList().IndexOf(PersonOf(c)) % 4 + 1}", listener.Called); _hud.Found([Ui.Word(_content, "dying.heard", listener.Called)]); GD.Print($"Heard the last words of {dead}."); }
                if (_link is not null) { _bends = _link.Press(new Say(SayKind.LastWord, c.Foe.Person!)); _heardOut = Hears; return; }
                _fight.HearLastWords(PersonOf(c).Def); Hears(); if (Playing) Save(Now(), wait: true); });
        }
        return null;
    }

    /// <summary>Whoever took a post while nobody was looking stands there from now on.</summary>
    private void Renew(bool tell)
    {
        foreach (var p in _folk.All)
        {
            var now = People.Now(_fight.Life, p.Def.Id); if (now == p.Def || p.Away) continue;
            p.Becomes(now, People.Name(_content, now, _world.Seed)); p.Led = null; p.Back = false; if (tell && now.Came > 0) { _hud.Found([Ui.Word(_content, "newcomer.came", p.Called, _content.Name("role", now.Role).ToLowerInvariant())]); GD.Print($"{p.Called} is the new {now.Role}."); }
        }
    }

    /// <summary>Who is in a fight or lies there. This is read before everything else, so that they are all in their places.</summary>
    private void KeepTurned(Keeper k)
    {
        List<string> ids = k.Loading ? [] : [.. Turned.Select(c => c.Foe.Person!)]; k.All(ids); if (!k.Loading) return;
        foreach (var id in ids) { var who = _folk.Of(id, _fight.Life); TurnInto(who, Attacks.Foe(_content, who.Def)); }
        if (_herds is not null) InOrder();
    }
}
