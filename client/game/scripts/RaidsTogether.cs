using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Raids in a world that a server decides. It says who comes, how the guards are and who has defended the town. This rings the bell, sends the guards to their posts and shows the blows between them and the raiders.</summary>
public partial class Main
{
    private RaidView? RaidThere => _link?.Sight?.Raid;
    private bool _raidManned;

    /// <summary>Somebody came who doesn't live here, or another has their place now.</summary>
    private void MeetGuests()
    {
        for (var i = 0; i < _link!.Beasts.Count; i++)
        {
            var b = _link.Beasts[i]; if (b.Came is null || i < _creatures.Count && _guests.GetValueOrDefault(i) == b) continue; _guests[i] = b;
            var c = new Creature { Others = _creatures, Told = true }; AddChild(c); c.Setup(b.Kind, _world, _fight, _effects, _player, _world.On(b.View.At.X, b.View.At.Y), b.View.Yaw, 1, level: b.Came.Level, herd: b.Came.What == Errand.Wild ? i : -1); if (b.Came.What == Errand.Patrol) c.Wears(Person.Tint(b.Came.Mark).Darkened(0.25f)); LooksLike(c, b);
            if (i < _creatures.Count) { _creatures[i].QueueFree(); _creatures[i] = c; } else _creatures.Add(c); _suffers.Remove(i);
        }
        while (_creatures.Count > _link.Beasts.Count) { _creatures[^1].QueueFree(); _creatures.RemoveAt(_creatures.Count - 1); _guests.Remove(_creatures.Count); }   // the server began anew
    }
    private readonly Dictionary<int, Seen> _guests = [];

    private void OnRaidNews(Event e)
    {
        var by = e.B >= 0 && e.B < _creatures.Count ? _creatures[(int)e.B] : null; var guard = e.C >= 0 && e.C < RaidRules.Guards.Length ? Guard((int)e.C) : null;
        switch ((RaidNews)e.Who)
        {
            case RaidNews.Bell: _hud.Notice("raid.bell"); _hud.Found([Ui.Word(_content, "raid.bell.more", Math.Ceiling(e.A))]); GD.Print("The bell rings."); break;
            case RaidNews.Begins: _hud.Notice(e.A > 0 ? "raid.begins.champion" : "raid.begins"); GD.Print("A raid."); break;
            case RaidNews.StrikesGuard when by is not null && guard is not null: by.Swing(guard.Position); _effects.Number(guard.Head, $"{Math.Max(1, e.A):0}", new Color("ff9d7a"), 0.6f); break;
            case RaidNews.GuardStrikes when by is not null && guard is not null: guard.Swing(by.Position); _effects.Number(by.Middle + Vector3.Up * 0.5f, $"{Math.Max(1, e.A):0}", new Color("cfe0ff"), 0.6f); break;
            case RaidNews.TurnsBack: _hud.Notice("raid.turns_back", _content.Name("creature", e.Text)); GD.Print($"The {e.Text} turns back."); break;
            case RaidNews.Over: _hud.Notice(e.A > 0 ? "raid.defended" : "raid.held"); GD.Print($"The raid is over: defended {e.A > 0}."); break;
        }
    }

    private void StepRaidTogether()
    {
        if (RaidThere is not { } raid) { if (_raidManned) { SendGuardsBack(); _raidManned = Enumerable.Range(0, RaidRules.Guards.Length).Any(i => Guard(i).Led is not null); } return; }
        var first = !_raidManned; _raidManned = true;
        for (var i = 0; i < RaidRules.Guards.Length; i++)
        {
            var p = Guard(i); if (p.Away || !raid.Coming && raid.Guards.ElementAtOrDefault(i) == RaidView.Nobody) continue;
            if (first && !raid.Coming) { p.Led = _world.On(Posts[i].X, Posts[i].Y); p.LedYaw = Mathf.Pi; }   // it was going on already when this game came
            p.Lies = !raid.Coming && raid.Guards.ElementAtOrDefault(i) == 0;
        }
        Man();
    }

    /// <summary>For the corner of the screen.</summary>
    private (string Name, string What)? RaidNoteTogether()
    {
        if (RaidThere is not { } raid) return null; var name = Ui.Word(_content, "raid.name");
        if (raid.Coming) return (name, Ui.Word(_content, "raid.comes", Math.Max(1, Math.Ceiling((Raids.Hour(_content, _world.Seed, WorldDay) - _world.Sky.Hour) / WorldClock.Hours * _world.Days.DayMinutes))));
        return (name, Ui.Word(_content, "raid.left", raid.Left) + "  ·  " + Ui.Word(_content, "raid.share", raid.Share));
    }
}
