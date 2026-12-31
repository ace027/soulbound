using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>What wrongs and losses add to a talk: how to make something right, the last words of somebody they loved, and a guard who asks for a fine.</summary>
public partial class TalkScreen
{
    private bool _fined;
    /// <summary>A guard asks for a fine, and there is no walking away from it.</summary>
    internal bool Fined => _fined;
    /// <summary>The player won't pay, and goes outside the gate.</summary>
    public event Action? Leaves;

    /// <summary>The seed that says which of the written people holds a post, and which job makes up for a wrong.</summary>
    public ulong World { get; init; }

    private string Named(string dead) => People.Name(_content, People.Was(Life, dead), World);
    private string Holder(string post) => People.Name(_content, People.Now(Life, post), World);

    /// <summary>A guard has seen it. There is no walking away from this one, only the two answers.</summary>
    /// <param name="fighting">The one who was struck is still there, and the player could go on.</param>
    public void SetupFine(ContentSet content, LiveCombat fight, PersonDef guard, string called, bool fighting)
    {
        _fined = true; Lay(content, fight, guard, called); Refresh(); var fine = fight.Fine; Tell(Say(Amends.Caught(Life).Any(w => w.Kind == Theft.Robbed) ? "fine.robbed" : $"fine.{Turn(2)}")); _head.Text = Say("fine.means");
        List<(string, string, string?, bool, Action)> may = [("pay", Say("fine.pay", fine), fight.CanPayFine ? Say("fine.pay.means") : Say("quest.nocoin"), fight.CanPayFine, () => Does(new(SayKind.PayFine, _who.Id), a => { if (!a.Done) return; Decided?.Invoke(); Closed?.Invoke(); })),
            ("outside", Say("fine.outside"), Say("fine.outside.means"), true, () => Does(new(SayKind.RefuseFine, _who.Id), _ => Leaves?.Invoke()))];
        if (fighting) may.Add(("on", Say("fine.on"), Say("fine.on.means"), true, () => { if (Elsewhere is not null) { Does(new(SayKind.GoOn, _who.Id), _ => Closed?.Invoke()); return; } _fight.RaiseAlarm(); Closed?.Invoke(); }));
        Offer([.. may]);
        Step(0);
    }

    /// <summary>What comes before everything else that can be said. Even those who say nothing else to the player listen to this.</summary>
    private IEnumerable<(string, string, string?, bool, Action)> DebtLines()
    {
        if (_fight.CarriesWordsFor(_who) is { } dead) yield return ("words", Say("words", Named(dead)), Say("words.means"), true, () => Words(dead));
        if (Amends.Owed(Life, _who) is not { } w) yield break;
        var use = _fight.MayAmend(w); yield return ("amends", Say("amends"), use switch { AmendUse.Done => null, AmendUse.AtIt => Say("amends.atit", Quest(w.Job!, "name")), _ => Say($"amends.{use.ToString().ToLowerInvariant()}") }, use == AmendUse.Done, () => MakeRight(w));
    }

    private void MakeRight(Wrong w)
    {
        _backTo = Start; var price = Amends.Price(_content, w); var pay = _fight.MayPay(w); var work = _fight.MayWorkFor(w, World); var job = Amends.Job(Life, World, w);
        Tell(Say($"amends.{w.Kind}")); _head.Text = Say(w.Returned ? "amends.means.settled" : w.Cost.Count == 0 ? "amends.means.unseen" : "amends.means");
        List<(string, string, string?, bool, Action)> may = [("pay", Say("amends.pay", price), pay == AmendUse.Done ? null : Say($"amends.{pay.ToString().ToLowerInvariant()}"), pay == AmendUse.Done, () => Settle(w))];
        may.Add(("work", job is null ? Say("amends.work.none") : Say("amends.work", Holder(job.Giver)), work == AmendUse.Done ? Quest(job!.Id, "name") : Say($"amends.{work.ToString().ToLowerInvariant()}"), work == AmendUse.Done, () => Work(w, job!)));
        may.Add(("back", Say("back"), null, true, Start)); Offer([.. may]);
    }

    private void Settle(Wrong w)
    {
        var before = Then(); Does(new(SayKind.Pay, _who.Id), a => { if (!a.Done) { Start(); return; } Decided?.Invoke(); Tell(Say($"amends.thanks.{Turn(2)}")); After(before); _note.Text = Forgives(_content, _called) + (Reputation.Of(Life, _who.Faction) - before.Standing is not 0 and var by ? "  ·  " + Soulbound.Game.Main.Standing.Changed(_content, _who.Faction, by) : ""); Start(); });
    }

    private void Work(Wrong w, QuestDef job)
    {
        Does(new(SayKind.WorkOff, _who.Id), a => { if (!a.Done) { Start(); return; } Decided?.Invoke(); Tell(People.Now(Life, job.Giver).Id == _who.Id ? Quest(job.Id, "ask") : Say("amends.sends", Holder(job.Giver))); QuestTouched?.Invoke(); Start(); _head.Text = Say("amends.asks", Holder(job.Giver)); _note.Text = Say("quest.where", Quest(job.Id, "name")); });
    }

    private void Words(string dead)
    {
        var before = Then(); Does(new(SayKind.LastWords, _who.Id, dead), a => { if (!a.Done) { Start(); return; } Decided?.Invoke(); Tell(Say(_who.Close.Contains(dead) ? $"words.thanks.{Turn(2)}" : "words.kept", Named(dead))); After(before); Start(); });
    }

    internal static string Forgives(ContentSet c, string called) => Ui.Word(c, "talk.amends.forgives", called);

    /// <summary>All that can be said, or only this much where the town is closed to the player.</summary>
    private void Start()
    {
        if (People.Speaks(Life, _who)) { Main(); return; }
        _backTo = null; _head.Text = ""; Refresh(); Offer([.. DebtLines(), ("leave", Say("leave"), null, true, () => Closed?.Invoke()), .. AttackLines()]);
    }

    /// <summary>What weighs on them comes before any other hello.</summary>
    private string? Sorrow()
    {
        if (Losses.Blamed(Life, _who) > 0) return Say("hello.kin", Named(Life.Dead.First(d => d.Value.Mine && _who.Close.Contains(d.Key)).Key));
        return Losses.Mourns(Life, _who) ? Say($"hello.mourns.{Turn(2)}", Named(Life.Dead.Where(d => _who.Close.Contains(d.Key)).MaxBy(d => d.Value.Minute).Key)) : null;
    }
}

/// <summary>Wrongs in the played game: who sees them, the guard who comes for a fine, and the way out of the gate.</summary>
public partial class Main
{
    private static readonly Vector2 OutsideGate = Land.Town + new Vector2(2.4f, -74);
    private static bool Guards(PersonDef p) => Attacks.IsGuard(p);

    private void BeginAmends()
    {
        _folk.Dead = id => !Losses.Lives(_fight.Life, id);
        _fight.GuardSees = who => _folk.All.Any(p => p.Visible && p.Def != who && Guards(p.Def) && p.Position.DistanceTo(_player.Position) < _content.Factions.Rules.WitnessMeters);
        _fight.Forgiven += p => { if (_talk is null) _hud.Found([TalkScreen.Forgives(_content, People.Name(_content, p, _world.Seed))]); GD.Print($"{p.Id} forgives."); };
    }

    /// <summary>A guard who has seen something comes as soon as the talk is over. Who closed the game before answering is asked again.</summary>
    private void StepFine()
    {
        if (_talk is not null || _bot is not null || _fight.Fallen || _fight.Fine == 0) return;
        var fighting = _fight.InFight && !_fight.Alarmed && !_player.Attacking && Turned.Any(c => c.Foe is { Alive: true, Spared: false }); if (!fighting && !MayEvolve) return;
        if (_folk.All.Where(p => Guards(p.Def) && p.Visible).MinBy(p => p.Position.DistanceTo(_player.Position)) is not { } guard || guard.Position.DistanceTo(_player.Position) > 2 * _content.Factions.Rules.WitnessMeters) return;
        var to = guard.Position - _player.Position; guard.Face(_player.Position); if ((to with { Y = 0 }).Length() > 0.1f) _player.Place(_player.Position, Mathf.Atan2(to.X, to.Z));
        if (_fight.Riding) _fight.GetOff();
        OpenCard(t => t.SetupFine(_content, _fight, guard.Def, guard.Called, fighting), always: fighting, speaker: Chest(guard)); _talk!.Leaves += Banish;
    }

    /// <summary>Out of the gate, which stays shut for a day. The trader beside it still deals with everyone.</summary>
    private void Banish()
    {
        CloseTalk(); var (at, yaw) = AtHome ? (OutsideGate, Mathf.Pi) : _towns.Outside(TownHere)!.Value; var spot = _world.On(at.X, at.Y); _player.Place(AtHome ? _world.Clear(spot, 0.6f) : spot, yaw); _hud.Notice("standing.outside"); if (Playing) Save(Now(), wait: true); GD.Print("Out of the gate for a day.");
    }
}
