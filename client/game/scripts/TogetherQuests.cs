using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Two games filmed at once: one quest for both, the same person on the road, and an ending for each. See <see cref="Pair"/>.</summary>
public partial class Main
{
    private const string Road = "whole_road", Walker = "osric_vane";

    /// <summary>The quest hangs on the board for both of them.</summary>
    private static Staging OnBoth() => (r, t) => { Well(r); foreach (var b in r.Beasts) if (b.Angry) b.Foe.Hp = 0; foreach (var f in r.Fighters) f.Life.Standings["the_crown"].Now = Math.Max(f.Life.Standings["the_crown"].Now, 20); foreach (var f in r.Fighters) if (Quests.Holds(f.Life, Road) is null && !f.Life.Quests.Board.Contains(Road)) f.Life.Quests.Board.Insert(0, Road); return r.Now > 3; };
    /// <summary>So many seconds after they have set out.</summary>
    private Staging SetOut(double after) { var since = -1.0; return (r, t) => { Well(r); if (since < 0 && r.Quests.Walking.Count > 0) since = r.Now; return since >= 0 && r.Now > since + after; }; }
    private Staging AtTheEnd() => (r, t) => { Well(r); return _ready; };

    /// <summary>To the board, each from their own side, and to take the same quest.</summary>
    private Func<Intent> TakesQuest()
    {
        var opened = -1f; var step = 0; var used = false; return () =>
        {
            var trust = _fight.Life.Standings["the_crown"]; trust.Now = Math.Max(trust.Now, 20); var board = _fight.Life.Quests.Board; if (Quests.Holds(_fight.Life, Road) is null && !board.Contains(Road)) board.Insert(0, Road); if (_filmed < 0.3f) return new Intent();
            var to = _world.On(BoardAt.X + (_pair!.Seat == 1 ? -0.9f : 1.0f), BoardAt.Y + 1.9f); if (_quests is null && opened < 0) { if (((to - _player.Position) with { Y = 0 }).Length() > 0.4f) return WalkTo(to, 0.8f); used = !used; return new Intent { Use = used, Aim = Toward(_world.On(BoardAt.X, BoardAt.Y)) }; }
            if (opened < 0) opened = _filmed; var t = _filmed - opened; if (step == 0 && t > 0.6f) { step = 1; PushQuest(Road); } else if (step == 1 && t > (_pair!.Seat == 1 ? 2.8f : 3.6f)) { step = 2; PushQuest("take"); } else if (step == 2 && Quests.Holds(_fight.Life, Road) is not null && t > 5.6f) { step = 3; GD.Print($"{_filmed:0.0}: has it"); CloseQuests(); } return new Intent();
        };
    }

    /// <summary>The first player asks Osric to come and goes ahead, past the mill and to the end of the road. The second one walks beside them.</summary>
    private Func<Intent> BringsHome()
    {
        var way = new Queue<Vector2>(); var laid = false; var used = 0.0; var opened = -1.0; var ended = false; var leads = _pair!.Seat == 1; return () =>
        {
            var now = _link!.Time; var who = _folk.All.First(p => p.Def.Id == Walker); var seen = _link.Sight?.Walks.Where(w => _content.People.People[w.Who].Id == Walker).Select(w => (Vector3?)new Vector3(w.At.X, w.Height, w.At.Y)).FirstOrDefault(); var mine = Quests.Holds(_fight.Life, Road);
            Intent Use(Vector3 at) { if (now < used + 0.6) return new Intent { Aim = Toward(at) }; used = now; return new Intent { Use = true, Aim = Toward(at) }; }
            if (mine is { Step: 0 } && seen is null)
            {
                if (!leads) return WalkTo(who.Position + new Vector3(2.4f, 0, 1.6f), 0.6f, 0.5f); if (_talk is not null) { if (now > used + 0.6) { used = now; PushTalk($"quest.{Road}"); } return new Intent(); }
                return ((who.Position - _player.Position) with { Y = 0 }).Length() > 1.7f ? WalkTo(who.Position, 0.7f) : Use(who.Position);
            }
            if (mine is { Step: 0 } && seen is { } at)
            {
                if (_talk is not null) CloseTalk(); var gap = ((at - _player.Position) with { Y = 0 }).Length();
                if (!laid) { laid = true; var from = new Vector2(_player.Position.X, _player.Position.Z); foreach (var spot in new[] { "mill_path", "west_road_end" }) { var goal = SpotAt(spot); foreach (var p in Way.ThroughGate(_world, from, new(goal.X, goal.Z)).Points.Skip(1)) way.Enqueue(p); from = new(goal.X, goal.Z); } }
                while (way.Count > 1 && way.Peek().DistanceTo(new(_player.Position.X, _player.Position.Z)) < 1.3f) way.Dequeue(); var next = _world.On(way.Peek().X, way.Peek().Y); var on = Toward(next);
                // The second one keeps beside whoever is brought home, on the open side of the way.
                if (!leads) { _faces = YawOf(on) + 0.25f; var before = (_player.Position - at).Dot(on); var aside = new Vector3(on.Z, 0, -on.X); var off = (_player.Position - at).Dot(aside); return new Intent { Move = (on + aside * (gap < 8 && way.Count > 1 ? Mathf.Clamp(-1.5f - off, -0.5f, 0.5f) : 0)).Normalized() * (before > 0.2f ? 0.3f : before < -3 ? 1 : 0.62f) }; }
                // Seen from the front, with those who follow behind.
                _faces = _player.Yaw + Mathf.Pi - 0.45f; return new Intent { Move = on * (gap > 5 ? 0.35f : 0.62f) };
            }
            var end = SpotAt("west_road_end"); _faces = null; if (ended) return new Intent(); if (_talk is null) { if (opened >= 0) return new Intent(); var by = end + new Vector3(leads ? -0.9f : 0.9f, 0, 0.6f); return ((by - _player.Position) with { Y = 0 }).Length() > 0.5f ? WalkTo(by, 0.7f, 0.4f) : Use(end); }
            if (opened < 0) { opened = now; GD.Print($"The choice is open at {now:0.0}: {string.Join(", ", _talk.Choices.Keys)}"); } if (now > opened + 5) _ready = true; if (_filmed > (leads ? 3 : 4.4f)) { ended = true; PushTalk(leads ? "end.on" : "end.back"); GD.Print($"{_filmed:0.0}: ends it"); } return new Intent();
        };
    }

    /// <summary>In half a picture the pages get larger letters.</summary>
    private void FitHalf()
    {
        var window = GetWindow(); if (window.Size.X >= window.Size.Y * 1.3f) return; var across = _quests is not null || _talk is not null ? 680 : 1000; if (window.ContentScaleSize.X != across) window.ContentScaleSize = new(across, across);
        if (_quests is { Upright: false }) _quests.MakeUpright(half: true); if (_talk is { Upright: false }) _talk.MakeUpright(half: true); _talk?.Shrink();
    }
}
