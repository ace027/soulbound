using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Quests in a world that a server decides. The places, the foes and the people are the same on every screen, and each player has their own quests. The game asks, and the server says what came of it.</summary>
public partial class Main
{
    private int _asksQuest, _dresses = -1;
    /// <summary>The place that was used last, to show that something was done there.</summary>
    private string? _usedAt;
    /// <summary>Who is on the road with a player now.</summary>
    private readonly HashSet<Person> _onRoad = [];

    /// <summary>What the player does for a quest, on its way to the server.</summary>
    private void AsksQuest(QuestAsk what) { if (what.What != QuestAct.Use) _usedAt = null; _dresses = -1; _asksQuest = _link!.Do(what); }

    private void OnQuestReply(Event e)
    {
        if (e.Who != _asksQuest) return; var came = QuestGround.Read(e); if (_dresses >= 0 && came.Done) { var guard = Guard(_dresses); _effects.Ring(guard.Position + Vector3.Up, 1.4f, new Color("8ff0c8"), 0.5f, 0); _hud.Notice("raid.dressed", guard.Called); } _dresses = -1; var page = _quests is not null || _talk is not null; _quests?.Answered(); _talk?.Answered(came);
        if (!page && !came.Done) _hud.Notice($"talk.quest.{TalkScreen.Word(came.Use)}"); if (came.Done && _usedAt is { } at) _effects.Ring(SpotAt(at) + Vector3.Up * 0.6f, 1.4f, new Color("ffe08a"), 0.6f); _usedAt = null;
    }

    private void OnQuestNews(Event e)
    {
        Person? Who() => _folk.All.FirstOrDefault(p => p.Def.Id == e.Text);
        switch ((QuestNews)e.Who)
        {
            case QuestNews.Moved: if (_talk is null && Quests.Holds(_fight.Life, e.Text) is { } q) TellQuest(q); break;
            case QuestNews.Over: if (QuestGround.Read(_content, e) is { } end) { _talk?.Ended(end); OnQuestOver(end); } break;
            case QuestNews.ComesAlong when Who() is { } who: _hud.Notice("quest.comes_along", who.Called); break;
            case QuestNews.WentHome when Who() is { } who: _hud.Notice("quest.went_home", who.Called); break;
            case QuestNews.Struck when Who() is { } who:
                _effects.Number(who.Head, $"-{Math.Max(1, e.A):0}", new Color("ff9d7a"), 0.8f); if (e.B > 0 && _fight.Life.Quests.Held.Find(q => q.Health > 0 && Quests.Open(_fight.Life, q).Any(w => w.With == e.Text)) is { } mine) _fight.ShowCompanion(mine, e.B); break;
        }
    }

    /// <summary>Quest foes that are too far away to be seen: where they stand, while the player still seeks them.</summary>
    private IEnumerable<Vector3> FoesFar(HeldQuest q) { foreach (var b in _link!.Beasts) if (!b.InSight && b.Quest is { } foe && foe.Quest == q.Id && _fight.Seeks(foe.Mark)) yield return _world.On(foe.At.X, foe.At.Y); }

    private void StepQuestsTogether(float dt)
    {
        // Whoever is on the road is where the server says. When that is over they go on with their day, once nobody looks.
        var seen = new HashSet<Person>();
        foreach (var w in _link!.Sight?.Walks ?? [])
        {
            if (w.Named(_content) is not { } def || _folk.All.FirstOrDefault(p => p.Def.Id == def.Id) is not { } who) continue; seen.Add(who);
            var at = new Vector3(w.At.X, w.Height, w.At.Y) + Vector3.Back.Rotated(Vector3.Up, w.Yaw) * w.Speed * (float)Math.Clamp(_link.Time - _link.Sight!.At, 0, 0.25); who.Led = who.Led is { } was && was.DistanceTo(at) < 4 ? was.Lerp(at, 1 - Mathf.Exp(-16 * dt)) : at; who.LedYaw = w.Yaw; who.LedWalks = w.Pace > 0; who.LedPace = Math.Max(w.Speed, 0.5f);
        }
        foreach (var p in _onRoad) if (!seen.Contains(p)) { p.Led = null; p.LedWalks = false; } _onRoad.Clear(); _onRoad.UnionWith(seen);
        StepAssaultsTogether(); StepRaidTogether(); StepMarks(dt); if (!_fight.AtPeace || _player.Down) { if (_quests is not null) CloseQuests(); if (_talk is { Fined: false } && _speaker is null) CloseTalk(); }
    }
}
