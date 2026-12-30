using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// Traps on the ground: the player's own, and the snares goblin raiders lay around their places. This file knows where they are and who stands on one; <see cref="LiveCombat"/> decides what that does.
/// A companion, a friend and townspeople never set one off.
/// </summary>
public partial class Main
{
    /// <summary>A place where raiders keep a snare. They lay it again when one of them comes back, but one that was taken from them only after a day of the world. Otherwise their snares would be worth more than any craft.</summary>
    private sealed class RaidersSnare(LaidTrap trap, Creature[] owners) { public readonly LaidTrap Trap = trap; public readonly Creature[] Owners = owners; public bool Set = true, Due; public double Back; public int Up = owners.Length; public int Now => Owners.Count(c => c.Foe.Alive); }

    private const string Snare = "snare";
    private const float TrapReach = 1.9f, TrapsSeen = 60;
    /// <summary>Around the raiders' camp, where people come up to it, and on the way from the dungeon's door to its first raiders.</summary>
    private static readonly Vector2[] CampSnares = [new(-143, 78), new(-150, 73.5f), new(-141.5f, 88)], DoorSnares = [new(-0.8f, 6.6f), new(1.1f, 9.4f)];

    private readonly List<RaidersSnare> _snares = [];
    private readonly Dictionary<LaidTrap, Node3D> _trapLooks = [];
    private Vector3 _trapAt;
    /// <summary>For the dungeon measure: the raiders lay nothing.</summary>
    private bool _noSnares;

    private static Vector3 Spot(LaidTrap t) => new((float)t.X, (float)t.Y, (float)t.Z);
    private bool IsTrap(string id) => _content.Materials[id].Use is { Trap: true };
    private float TrapMeters => (float)_content.Config.Spec.Traps.Meters;
    internal IEnumerable<(LaidTrap Trap, bool Set)> RaidersTraps => _snares.Select(s => (s.Trap, s.Set));

    /// <summary>Somebody else's: the raiders', or in a shared world another player's.</summary>
    private IEnumerable<LaidTrap> Theirs => _link is { } link ? link.Traps.Values.Where(t => t.Owner != link.You).Select(t => t.Trap) : _snares.Where(s => s.Set).Select(s => s.Trap);

    private void BeginTraps()
    {
        foreach (var old in _trapLooks.Values) old.QueueFree(); _trapLooks.Clear(); _snares.Clear(); LooseTies(all: true);
        if (!_noSnares)
        {
            var camp = new Vector2(Wilds[0].X, Wilds[0].Z); var there = _creatures.Where(c => c.Kind == Kind.Raider && c.Room < 0 && new Vector2(c.Position.X, c.Position.Z).DistanceTo(camp) < 30).ToArray(); var inside = _dungeon.All.Where(c => c.Kind == Kind.Raider).ToArray();
            foreach (var at in CampSnares) { var on = _world.Clear(_world.On(at.X, at.Y), 0.8f); on.Y = _world.Height(on.X, on.Z); Keep(on, there); }
            foreach (var at in DoorSnares) Keep(_dungeon.GlobalPosition + new Vector3(at.X, 0, at.Y), inside);
        }
        void Keep(Vector3 at, Creature[] owners) => _snares.Add(new RaidersSnare(new LaidTrap(Snare, at.X, at.Y, at.Z), owners));
        _player.Lays = LayTrapHere;
        _fight.TrapLaid += OnLaid;
        _fight.TrapTaken += (t, left) =>
        {
            if (_snares.Find(s => s.Trap == t) is { } theirs) { _fight.FindsTrap(theirs.Owners.FirstOrDefault()?.Room is >= 0 ? "den" : "camp"); theirs.Set = theirs.Due = false; theirs.Back = _world.Age + _world.Days.DayMinutes * 60; } var got = new Find(); got.Add(t.Material, 1);
            if (left.Empty) _hud.Found(Things.Lines(_content, got)); else { _hud.Found([Ui.Word(_content, "found.left", Things.Listed(_content, left))]); _piles.Lay(left, AtFeet()); }
        };
    }

    private void OnLaid(LaidTrap t, LaidTrap? old)
    {
        _effects.Ring(Spot(t) + Vector3.Up * 0.15f, TrapMeters, Hud.Gold, 0.4f, 0);
        _hud.Found([old is null ? Ui.Word(_content, "trap.laid", _content.Name("material", t.Material)) : Ui.Word(_content, "trap.oldest", _content.Name("material", t.Material), _content.Name("material", old.Material))]);
    }

    /// <summary>Lay a trap one step ahead of the player, or at their feet if something stands there.</summary>
    private ItemUse LayTrapHere(string id)
    {
        if (_fight.Riding) _fight.GetOff();
        var ahead = _player.Position + _player.Facing * 0.9f; var under = Dungeon.Under(ahead); var good = under ? _den?.Holds(ahead) ?? _dungeon.Holds(ahead) : _world.Free(new Vector2(ahead.X, ahead.Z), 0.3f); var at = good ? ahead : _player.Position; at.Y = _world.Floor(at + Vector3.Up * 0.3f);
        if (!_player.Grounded || _fight.Deep || Mathf.Abs(at.Y - _player.Position.Y) > 0.7f) return ItemUse.NotNow;
        var came = _fight.LayTrap(id, at.X, at.Y, at.Z); _trapAt = _player.Position; if (came == ItemUse.Done) _link?.Press(Press.Lay, skill: id, to: new(at.X, at.Z)); return came;
    }

    /// <summary>One within reach that can be taken up: the player's own, or one of the raiders'.</summary>
    private (string Word, Action Use)? OfferTrap()
    {
        if (!_fight.AtPeace || _fight.Life.Belongings is null || _fight.Handling is not null) return null;
        var theirs = _link is { } link ? link.Traps.Values.Where(t => t.Owner == Trapped.Raiders).Select(t => t.Trap) : Theirs; if (_fight.Traps.Concat(theirs).Where(t => Gap(t, _player.Position) < TrapReach && Mathf.Abs(Spot(t).Y - _player.Position.Y) < 1.5f).MinBy(t => Gap(t, _player.Position)) is not { } near) return null;
        _offered = _content.Name("material", near.Material);
        return (_fight.Traps.Contains(near) ? "trap.take" : "trap.take_theirs", () =>
        {
            if (_fight.TakeTrap(near) != ItemUse.Done) return; if (_link is { } line) line.Press(Press.Lift, line.Traps.First(t => t.Value.Trap == near).Key); var to = Spot(near) - _player.Position; if ((to with { Y = 0 }).Length() > 0.1f) _player.Place(_player.Position, Mathf.Atan2(to.X, to.Z)); _trapAt = _player.Position;
        });
    }

    private static float Gap(LaidTrap t, Vector3 at) => ((Spot(t) - at) with { Y = 0 }).Length();
    private bool On(LaidTrap t, Vector3 feet) => Gap(t, feet) < TrapMeters && Mathf.Abs(Spot(t).Y - feet.Y) < 0.5f;

    /// <summary>Walking off, or a blow, takes the hands off the trap. Called with <see cref="WatchWork"/>, before anything moves.</summary>
    private void WatchTraps(Intent want)
    {
        if (_fight.Handling is not null && (want.Move.LengthSquared() > 0.01f || _player.Position.DistanceTo(_trapAt) > 0.6f || _player.Attacking || _player.Down)) _fight.StopHandling();
    }

    /// <summary>Who stands on what, once everyone has moved.</summary>
    private void StepTraps()
    {
        foreach (var t in _fight.Traps.ToList())
            foreach (var c in _creatures) if (c.Solid && !c.Hidden && On(t, c.Position) && _fight.StepsOn(t, c.Foe) is { } damage) { Caught(c, t, damage); break; }
        if (!_player.Down) foreach (var s in _snares) if (s.Set && On(s.Trap, _player.Position)) StepIn(s);
        // One of them is back, and so are their snares.
        foreach (var s in _snares) { var up = s.Now; s.Due |= up > s.Up; s.Up = up; if (!s.Set && s.Due && up > 0 && _world.Age >= s.Back && Gap(s.Trap, _player.Position) > TrapReach * 4) s.Set = true; }
        LooseTies(); ShowTraps();
    }

    private void Caught(Creature c, LaidTrap t, double damage) { Closes(c, t, damage); if (c.Foe.Fights && !c.Angry) c.Provoke(); }

    private void Snaps(LaidTrap t) => _effects.Ring(Spot(t) + Vector3.Up * 0.3f, 1.4f, Marks.Tint("bind"), 0.35f, 0);

    private void Closes(Creature c, LaidTrap t, double damage)
    {
        Snaps(t); _effects.Sparks(Spot(t) + Vector3.Up * 0.2f, Vector3.Up, new Color("e6d3a8"), 14, 5); _effects.Word(c.Middle + Vector3.Up * (c.Bulk + 0.9f), _hud.Word("trap.caught"), Hud.Gold, 0.45f);
        if (damage > 0) { c.Hurt(Spot(t), 0); _effects.Number(c.Middle + Vector3.Up * 0.5f, $"{Math.Max(1, damage):0}", Colors.White, 0.9f); }
        if (_fight.Moves(c.Foe) <= 0) Tie(c, () => c.Foe.Alive && _fight.Moves(c.Foe) <= 0, Spot(t));
    }

    private void StepIn(RaidersSnare s)
    {
        s.Set = s.Due = false; if (_fight.Riding) _fight.GetOff(); if (!_fight.StepInto(s.Trap.Material)) return; Closes(s.Trap);
        foreach (var c in s.Owners) if (c.Solid && !c.Angry && c.Hostile && c.Position.DistanceTo(_player.Position) < 25) c.Provoke();
    }
    /// <summary>It closes around the player.</summary>
    private void Closes(LaidTrap t) { Snaps(t); _effects.Shake = Math.Max(_effects.Shake, 0.4f); _hud.Notice("trap.mine"); _trapped++; Tie(_player, () => _fight.Rooted, Spot(t)); }
    private int _trapped;

    // ---- what is seen ------------------------------------------------------------------------

    /// <summary>The rope pulled tight around whoever is caught, for as long as it holds. It says "you can't leave" at the very feet, without a word or a color.</summary>
    private readonly List<(Node3D Rope, Func<bool> Holds)> _ties = [];
    private void Tie(Actor who, Func<bool> holds, Vector3 at) { var rope = new Node3D(); AddChild(rope); rope.GlobalPosition = who.Position; Shapes.Tie(rope, who is Creature c ? c.Bulk * 0.8f : 0.42f, at - who.Position); _ties.Add((rope, holds)); }
    private void LooseTies(bool all = false) { for (var i = _ties.Count - 1; i >= 0; i--) if (all || !_ties[i].Holds()) { _ties[i].Rope.QueueFree(); _ties.RemoveAt(i); } }

    private void ShowTraps()
    {
        var seen = (float)_content.Config.Spec.Traps.SeenMeters; var all = _fight.Traps.Select(t => (Trap: t, Theirs: false)).Concat(Theirs.Select(t => (Trap: t, Theirs: true))).ToList();
        foreach (var gone in _trapLooks.Keys.Where(k => !all.Exists(a => a.Trap == k)).ToList()) { _trapLooks[gone].QueueFree(); _trapLooks.Remove(gone); }
        foreach (var (t, theirs) in all)
        {
            if (!_trapLooks.TryGetValue(t, out var look)) { look = new Node3D(); AddChild(look); look.GlobalPosition = Spot(t); look.Rotation = new Vector3(0, (float)(t.X * 7 % 6.28), 0); Shapes.Trap(look, _content.Materials[t.Material].Plain ?? t.Material, TrapMeters, theirs); _trapLooks[t] = look; }
            look.Visible = _player.Position.DistanceTo(Spot(t)) < (theirs ? seen : TrapsSeen);
        }
    }

    private void KeepTraps(Keeper k)
    {
        var n = k.It(_snares.Count); for (var i = 0; i < n; i++) { var set = k.It(i < _snares.Count && _snares[i].Set); var due = k.It(i < _snares.Count && _snares[i].Due); var back = k.It(i < _snares.Count ? _snares[i].Back : 0); if (k.Loading && i < _snares.Count) (_snares[i].Set, _snares[i].Due, _snares[i].Back) = (set, due, back); }
        _trapAt = k.It(_trapAt); if (k.Loading) foreach (var s in _snares) s.Up = s.Now;
    }
}
