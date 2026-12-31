using System;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Those who come for a bounty, and what the factions think, in a world that a server decides. It says who comes, when they give up and what a deed costs.</summary>
public partial class Main
{
    /// <summary>In which life, counted from the first one here, the standings on the screen were last looked up.</summary>
    private int _tiersOf;

    private void OnPatrolNews(Event e)
    {
        switch ((PatrolNews)e.Who)
        {
            case PatrolNews.Comes: _hud.Notice("patrol.comes", _content.Name("faction", e.Text), Ui.Word(_content, $"way.{Compass(new(e.B, 0, e.C))}"), (int)e.A); GD.Print($"{e.Text} sends {e.A} people."); break;
            case PatrolNews.Beaten: _hud.Notice("patrol.beaten"); GD.Print("The patrol is beaten."); break;
            case PatrolNews.Gone: _hud.Notice("patrol.gone"); GD.Print("The patrol gives up."); break;
            case PatrolNews.Paid: _hud.Notice("patrol.paid", _content.Name("faction", e.Text)); GD.Print($"{e.Text} has paid the bounty."); break;
        }
    }

    private int _warnings;

    /// <summary>A blow at somebody who came for another did nothing yet.</summary>
    private void OnWarned(Event e)
    {
        if (e.Who >= _creatures.Count) return; _warnings++; var who = _creatures[e.Who]; var after = (Errand)(int)e.A == Errand.Patrol; _hud.Notice(after ? "warned.patrol" : "warned.person", NameOf(who)); GD.Print($"Warned about {who.Kind.Id}.");
    }

    private (string Name, string What)? PatrolNoteTogether() => _link?.Sight?.Hunted is not { } hunt || _fight.Life.Patrol is not { } patrol ? null
        : (Ui.Word(_content, "patrol.name", _content.Name("faction", patrol.Faction)), hunt.GiveUpIn == 0 ? Ui.Word(_content, "patrol.seen", hunt.Left) : Ui.Word(_content, "patrol.looking", hunt.Left, hunt.GiveUpIn));
}
