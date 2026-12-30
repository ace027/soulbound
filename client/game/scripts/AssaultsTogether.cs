using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Attacks on the people of the town in a world that a server decides. Everybody sees who fights whom, and the dead are dead for all. The server says when the guards come and when one asks for a fine.</summary>
public partial class Main
{
    private int _attacks = -1, _bends = -1;
    /// <summary>The people who have been in a fight, so that they are themselves again afterwards.</summary>
    private readonly HashSet<Person> _inFight = [];

    private Person? InPost(string post) => _folk.All.FirstOrDefault(p => p.Def.Id == post);

    /// <summary>Whoever stands in for somebody of the town looks like them.</summary>
    private void LooksLike(Creature c, Seen b) { if (b.Came!.What == Errand.Person && _folk.Of(b.Came.Mark, _fight.Life) is { } who) { c.StandsFor(who, b.Foe); c.Lingers = (float)AttackRules.DyingSeconds; } }

    /// <summary>Nobody is in two places: while they fight or lie there, their day goes on without them.</summary>
    private void StepAssaultsTogether()
    {
        foreach (var p in _inFight) p.Away = false; _inFight.Clear();
        foreach (var b in _link!.Beasts) if (b is { InSight: true, Came: { What: Errand.Person, Mark: var post }, View.Mood: not Mood.Gone } && InPost(post) is { } who) { who.Away = true; who.Visible = false; _inFight.Add(who); }
        Renew(tell: true);
    }

    private void OnAssaultNews(Event e)
    {
        var who = InPost(e.Text); var called = who?.Called ?? (_content.People.ById.ContainsKey(e.Text) ? People.Name(_content, People.Now(_fight.Life, e.Text), _world.Seed) : "");
        switch ((AssaultNews)e.Who)
        {
            case AssaultNews.Begins: _hud.Notice(e.A > 0 ? "attack.begins" : "attack.runs", called); GD.Print($"{e.Text} is attacked, and {(e.A > 0 ? "fights" : "runs")}."); break;
            case AssaultNews.Told: _hud.Notice("attack.told", called); GD.Print($"{e.Text} told a guard."); break;
            case AssaultNews.Alarm: if (_talk?.Fined == true) CloseTalk(); _hud.Notice("attack.alarm"); GD.Print("The guards know."); break;
            case AssaultNews.Calm: _hud.Notice("attack.calm"); GD.Print("The guards have lost the player."); break;
            case AssaultNews.Shut: _hud.Notice("attack.shut"); break;
            case AssaultNews.Killed: _hud.Notice("attack.killed", called); GD.Print($"{e.Text} was killed{(e.A > 0 ? " by this player" : "")}."); break;
            case AssaultNews.Knows: _hud.Notice("guard.hunted"); GD.Print("The guards know a hunted face."); break;
            case AssaultNews.Asks when who is not null:
                if (_talk is not null) CloseTalk(); who.Face(_player.Position); var to = who.Position - _player.Position; if ((to with { Y = 0 }).Length() > 0.1f) _player.Place(_player.Position, Mathf.Atan2(to.X, to.Z));
                OpenCard(t => t.SetupFine(_content, _fight, who.Def, called, e.A > 0), always: true, speaker: Chest(who)); _talk!.Leaves += CloseTalk; GD.Print($"{e.Text} asks for {_fight.Fine} coin."); break;
        }
    }

    /// <summary>The body was put somewhere else by those who run the town.</summary>
    private void OnLedOut() { if (_talk is not null) CloseTalk(); _player.Yaw = _towns.Outside(_fight.Life.Towns.Here)?.Yaw ?? Mathf.Pi; _hud.Notice("standing.outside"); GD.Print("Out of the gate for a day."); }

    /// <summary>What came of an attack or of bending down to somebody.</summary>
    private bool AnswersAttack(Event e)
    {
        var done = Played.Townsfolk.Read(e).Done; if (e.Who == _attacks) { _attacks = -1; if (!done) _hud.Notice("bag.not_now"); return true; }
        if (e.Who != _bends) return false; _bends = -1; if (done) _heardOut?.Invoke(); _heardOut = null; return true;
    }
    private System.Action? _heardOut;
}
