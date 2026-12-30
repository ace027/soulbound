using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Staged shots of what the rooms of a dungeon do: gauntlets ("gate-"), puzzles ("plates-", "stones-") and rooms of the core's aspect ("room-"). See <see cref="Film"/>.</summary>
public partial class Main
{
    private Vector3 InRoom(DenRoom r, double x, double z) => _den!.Middle(r.Number) + new Vector3((float)(x - r.X), 0, (float)(z - r.Z));

    /// <summary>In a dungeon of the first world, with nobody else in it unless a room is named whose creatures stay.</summary>
    private async Task Below(Doors.Door door, bool torch = false, int keep = -1)
    {
        await Before(door, 2); await Inside(door, torch); foreach (var c in _den!.All.Where(c => c.Room != keep).ToList()) { c.Foe.Hp = 0; c.MoveTo(c.Position + new Vector3(0, 0, 400)); }
    }

    // ---- gauntlets -------------------------------------------------------------------------------

    private DenGauntlet _hallway = null!;
    private Vector3 GateWay => new((float)_hallway.VX, 0, (float)_hallway.VZ);
    private Vector3 GateFrom => InRoom(_hallway.Room, _hallway.X, _hallway.Z);
    private double Gone => (_player.Position - GateFrom).Dot(GateWay);
    private GauntletRules GateRules => _content.Areas.Rules.Dungeon.Gauntlet;

    /// <summary>Into the longest gauntlet with three lines.</summary>
    private async Task AtGate(double along)
    {
        In(FirstWorld); Quiet(); var (door, gate) = DoorsTo(PlaceKind.Dungeon).SelectMany(d => _doors.Plan(d.Place).Gauntlets.Select(g => (d, g))).OrderByDescending(a => a.g.Along.Count).ThenByDescending(a => a.g.Along[^1]).First(); await Below(door); _hallway = gate;
        GD.Print($"{door.Place.Id}, {_den!.Plan.Core} of {_den.Plan.Aspect}, room {gate.Room.Wide:0.0} by {gate.Room.Deep:0.0}, lines at {string.Join(" ", gate.Along.Select(a => $"{a:0.0}"))}, {gate.Width:0.0} wide"); Stand(GateFrom + GateWay * (float)along, YawOf(GateWay)); await Prepare(0.3f); _camera.Distance = 4.8f; _camera.Pitch = -0.24f; _camera.Yaw = _player.Yaw + 0.22f; _camera.Snap(_player.Position, _world);
    }
    private double Far => _hallway.Along[^1] + _hallway.Along[0];
    private bool BurstsAt(int line, double seconds) => _hallway.At(GateRules, line, _den!.Time + seconds).Phase == BurstPhase.Bursts;

    /// <summary>The lines burst one after the other, and the hero looks at them from the near side.</summary>
    private async Task GateLines(float seconds) { await AtGate(0.6); _camera.Pitch = -0.36f; _camera.Yaw = YawOf(GateWay) + 0.08f; _camera.Snap(_player.Position, _world); await Film(seconds, _ => { Follow(YawOf(GateWay), 0.08f); _camera.Fov = Lens(62); }, show: true); }

    /// <summary>Straight on, at the worst moment there is.</summary>
    private async Task GateRun(float seconds)
    {
        await AtGate(0.5); var goes = false; var t = 0f; var hp = _fight.Life.Hp; await Film(seconds, _ => { Follow(YawOf(GateWay), 0.3f); _camera.Fov = Lens(62); if (Gone > _hallway.Along[^1]) _camera.Distance = Mathf.MoveToward(_camera.Distance, 3.2f, Step() * 2.5f); }, () =>
        {
            t += Step(); if (_fight.Life.Hp < hp - 1) GD.Print($"{t:0.0}: hit, {hp:0} to {_fight.Life.Hp:0}"); hp = _fight.Life.Hp; var pace = 5f;
            if (!goes && t > 0.8f) goes = Enumerable.Range(0, _hallway.Along.Count).Count(i => BurstsAt(i, (_hallway.Along[i] - Gone) / pace + 0.1)) >= (t > 3 ? 1 : 2); return goes && Gone < Far - 0.2 ? new Intent { Move = GateWay } : new Intent();
        }, show: true, heal: false); GD.Print($"at {Gone:0.0} of {Far:0.0}");
    }

    /// <summary>From beside the first line: the posts come up, and then it bursts.</summary>
    private async Task GatePosts(float seconds)
    {
        await AtGate(0.4); var aside = GateWay.Cross(Vector3.Up); Stand(GateFrom + GateWay * (float)(_hallway.Along[0] - 1.7) - aside * 0.9f, YawOf(GateWay)); await Prepare(0.2f); var line = GateFrom + GateWay * (float)_hallway.Along[0]; var t = 0f; var was = BurstPhase.Rests; await Film(seconds, k =>
        {
            t += Step(); var now = _hallway.At(GateRules, 0, _den!.Time).Phase; if (now != was) GD.Print($"{t:0.0}: {now}"); was = now;
            _camera.Look(line - GateWay * Mathf.Lerp(5.2f, 4.9f, k) + aside * 0.6f + Vector3.Up * 1.9f, line - aside * 0.25f + Vector3.Up * 0.7f, Lens(56));
        }, show: true);
    }

    /// <summary>Each line is waited for, and nothing hits.</summary>
    /// <param name="idle">How long the hero only looks.</param>
    private async Task GateWait(float seconds, float idle, float pace)
    {
        await AtGate(0.5); var first = (_hallway.Along[0] - _hallway.Width / 2 - 0.6 - Gone) / (5 * pace); if (seconds < 12) for (var i = 0; i < 80 && !(BurstsAt(0, idle + first) && !BurstsAt(0, idle + first - 0.4)); i++) await Prepare(0.1f); var t = 0f; var hp = _fight.Life.Hp; var over = false; var goes = false; var walk = 0.0; await Film(seconds, _ => { Follow(YawOf(GateWay), 0.3f); _camera.Fov = Lens(62); }, () =>
        {
            t += Step(); if (_fight.Life.Hp < hp - 1) GD.PrintErr($"{t:0.0}: hit!"); var at = Gone; walk = (_hallway.Along[0] - _hallway.Width / 2 - 0.6 - at) / (5 * pace); if (!goes && !(t > idle && BurstsAt(0, walk) && !BurstsAt(0, walk - 0.5))) return new Intent(); if (!goes) GD.Print($"{t:0.0}: goes"); goes = true; if (at > Far - 0.3) { if (!over) GD.Print($"{t:0.0}: through"); over = true; return new Intent(); }
            var next = _hallway.Along.ToList().FindIndex(a => a + _hallway.Width / 2 + 0.25 > at); if (next < 0) return new Intent { Move = GateWay * pace }; var edge = _hallway.Along[next] - _hallway.Width / 2 - 0.25; var (phase, share, _) = _hallway.At(GateRules, next, _den!.Time);
            var calm = phase switch { BurstPhase.Rests => (1 - share) * GateRules.Rest + GateRules.Warning, BurstPhase.Warns => (1 - share) * GateRules.Warning, _ => 0 }; return at < edge && edge - at < 0.7 && calm < (edge - at + _hallway.Width + 0.6) / (5 * pace) + 0.3 ? new Intent() : new Intent { Move = GateWay * pace };
        }, show: true, heal: false);
    }

    /// <summary>On the far side the hero turns around, and the lines go on behind.</summary>
    private async Task GateBack(float seconds)
    {
        await AtGate(0); Stand(GateFrom + GateWay * (float)(Far - 1.4), YawOf(GateWay)); var t = 0f; _camera.Distance = 4.2f; _camera.Pitch = -0.16f; _camera.Yaw = YawOf(-GateWay) + 0.42f; _camera.Snap(_player.Position, _world);
        await Film(seconds, _ => { Follow(YawOf(-GateWay), 0.42f); _camera.Fov = Lens(60); }, () => { t += Step(); return t < 0.9f ? new Intent { Move = GateWay * 0.4f } : t < 1.15f ? new Intent { Move = -GateWay * 0.25f } : new Intent(); }, show: true);
    }

    // ---- puzzles ---------------------------------------------------------------------------------

    private DenPuzzle _riddle = null!;
    private Vector3 RiddleWay => new((float)_riddle.VX, 0, (float)_riddle.VZ);
    private Vector3 RiddleSpot(int i) => InRoom(_riddle.Room, _riddle.Spots[i].X, _riddle.Spots[i].Z);
    private Vector3 RiddleChest => InRoom(_riddle.Room, _riddle.Chest.X, _riddle.Chest.Z);
    private PuzzleTry RiddleTry => _den!.TryIn(_riddle.Room.Number)!;

    private async Task AtRiddle(PuzzleKind kind)
    {
        In(FirstWorld); Quiet(); var (door, plan, riddle) = DoorsTo(PlaceKind.Dungeon).SelectMany(d => _doors.Plan(d.Place).Puzzles.Where(p => p.Kind == kind).Select(p => (d, _doors.Plan(d.Place), p))).First(); await Below(door); _riddle = riddle; var hall = plan.Between(riddle.Room.Before, riddle.Room.Number);
        Stand(InRoom(riddle.Room, hall.BX, hall.BZ) + RiddleWay * 0.6f, YawOf(RiddleWay)); await Prepare(0.3f); _camera.Distance = 4.8f; _camera.Pitch = -0.32f; _camera.Yaw = _player.Yaw + 0.2f; _camera.Snap(_player.Position, _world);
        GD.Print($"{door.Place.Id}, room {riddle.Room.Wide:0.0} by {riddle.Room.Deep:0.0}, {riddle.Spots.Count} pieces, the chest {(RiddleChest - _player.Position).Length():0.0} m away");
    }

    /// <summary>One place after another, straight to each.</summary>
    private Func<Intent> Steps(IReadOnlyList<Vector3> goals, float pace, float close = 0.15f)
    {
        var n = 0; return () => { while (n < goals.Count && ((goals[n] - _player.Position) with { Y = 0 }).Length() < close) n++; return n >= goals.Count ? new Intent() : new Intent { Move = Toward(goals[n]) * Mathf.Min(pace, Mathf.Max(0.12f, ((goals[n] - _player.Position) with { Y = 0 }).Length() * 2)) }; };
    }

    /// <summary>So many plates are lit already, without a picture of it.</summary>
    private async Task Lit(int count)
    {
        Stand(RiddleSpot(_riddle.Order[0]) - RiddleWay * 1.3f, YawOf(RiddleWay)); var walk = Steps([.. _riddle.Order.Take(count).Select(RiddleSpot)], 1); for (var i = 0; i < 60 && RiddleTry.Lit.Count < count; i++) await Prepare(0.25f, walk); if (RiddleTry.Lit.Count != count) GD.PrintErr($"{RiddleTry.Lit.Count} plates are lit and not {count}!"); await Prepare(0.25f, walk);
    }

    /// <summary>The room with its closed chest, from the door on.</summary>
    private async Task PlatesRoom(float seconds) { await AtRiddle(PuzzleKind.Plates); var side = RiddleWay.Cross(Vector3.Up); var at = _player.Position; Stand(at + RiddleWay * 1.9f - side * (GetWindow().Size.X < GetWindow().Size.Y ? 0.35f : 1.1f), _player.Yaw); await Prepare(0.2f); await Film(seconds, k => { var s = Mathf.SmoothStep(0, 1, k); _camera.Look(at - RiddleWay * Mathf.Lerp(2.6f, 1.7f, s) + side * 0.7f + Vector3.Up * Mathf.Lerp(2.0f, 2.8f, s), at.Lerp(RiddleChest, 0.62f) + side * 0.2f + Vector3.Up * 0.3f, Lens(62)); }, show: true); }

    /// <param name="lit">How many plates shine at the start, and up to which one the hero goes on.</param>
    /// <param name="twice">Then back onto the one before.</param>
    private async Task PlatesSteps(float seconds, int lit, int upTo, float pace, bool twice = false)
    {
        await AtRiddle(PuzzleKind.Plates); lit = Math.Min(lit, _riddle.Order.Count - 2); await Lit(lit); upTo = Math.Min(upTo, _riddle.Order.Count); var way = _riddle.Order.Skip(lit).Take(upTo - lit).Select(RiddleSpot).ToList(); if (twice) way.Add(RiddleSpot(_riddle.Order[upTo - 2])); var wrong = -1f; _camera.Distance = 5; _camera.Pitch = -0.52f; _camera.Yaw = YawOf(RiddleWay) + 0.2f; _camera.Snap(_player.Position, _world);
        var walk = Steps(way, pace); var t = 0f; var was = RiddleTry.Lit.Count; var solved = -1f; await Film(seconds, _ => { Follow(YawOf(RiddleWay), 0.2f); _camera.Fov = Lens(62); }, () =>
        {
            t += Step(); if (RiddleTry.Lit.Count != was) GD.Print($"{t:0.0}: {was = RiddleTry.Lit.Count} lit"); if (twice && wrong < 0 && t > 1 && was == 0) wrong = t; if (wrong > 0) return t < wrong + 1.6f ? new Intent() : WalkTo(RiddleSpot(_riddle.Order[0]), 0.4f); if (!RiddleTry.Solved) return walk(); if (solved < 0) { solved = t; GD.Print($"{t:0.0}: solved, chest {((RiddleChest - _player.Position) with { Y = 0 }).Length():0.0} m away"); }
            if (t < solved + 0.25f) return new Intent(); if (((RiddleChest - _player.Position) with { Y = 0 }).Length() > 1.6f) return WalkTo(RiddleChest, 0.9f, 1.5f); if (_lidUp) return new Intent(); _lidUp = true; GD.Print($"{t:0.0}: opens"); return new Intent { Use = true };
        }, show: true);
    }
    private bool _lidUp;

    /// <summary>Four stones, in the order that the far wall shows.</summary>
    /// <param name="touched">How many shine already.</param>
    private async Task StonesRoom(float seconds, int touched, float idle)
    {
        await AtRiddle(PuzzleKind.Stones); var n = 0; Vector3 By(int i) { var s = RiddleSpot(_riddle.Order[i]); var back = ((_player.Position - s) with { Y = 0 }).Normalized(); return s + back * 0.95f; }
        var used = false; Intent Go(float pace) { if (n >= _riddle.Order.Count) return new Intent(); if (RiddleTry.Lit.Count > n) { n++; used = false; return new Intent(); } var s = RiddleSpot(_riddle.Order[n]); if (((s - _player.Position) with { Y = 0 }).Length() > 1.05f) return new Intent { Move = Toward(Around(s)) * pace }; if (used) { used = false; return new Intent(); } used = true; return new Intent { Use = true, Aim = Toward(s) }; }
        // Past a stone that stands in the way.
        Vector3 Around(Vector3 goal) { var to = Toward(goal); foreach (var i in Enumerable.Range(0, _riddle.Spots.Count)) { var s = RiddleSpot(i); if (s.DistanceTo(goal) < 0.2f) continue; var d = (s - _player.Position) with { Y = 0 }; if (d.Length() < 1.6f && d.Dot(to) > 0 && Mathf.Abs(d.Cross(to).Y) < 0.75f) { var side = new Vector3(to.Z, 0, -to.X); return _player.Position + to * 0.5f + side * (d.Dot(side) > 0 ? -1 : 1); } } return goal; }
        if (touched > 0) for (var i = 0; i < 200 && RiddleTry.Lit.Count < touched; i++) await Prepare(0.1f, () => Go(1)); var t = 0f; var was = RiddleTry.Lit.Count; _camera.Distance = 5.2f; _camera.Pitch = -0.16f; _camera.Yaw = YawOf(RiddleWay) + 0.12f; _camera.Snap(_player.Position, _world);
        await Film(seconds, _ => { Follow(YawOf(RiddleWay), 0.12f); _camera.Fov = Lens(64); }, () => { t += Step(); if (RiddleTry.Lit.Count != was) GD.Print($"{t:0.0}: {was = RiddleTry.Lit.Count} lit"); if (RiddleTry.Solved) { if (_lidUp) return new Intent(); var front = RiddleChest - RiddleWay * 1.4f; if (((front - _player.Position) with { Y = 0 }).Length() > 0.35f) return new Intent { Move = Toward(Around(front)) * 0.9f }; _lidUp = true; GD.Print($"{t:0.0}: opens"); return new Intent { Use = true, Aim = RiddleWay }; } return t < idle ? new Intent() : Go(0.9f); }, show: true);
    }

    // ---- what the core does to the rooms -------------------------------------------------------------

    private (Doors.Door Door, DungeonPlan Plan, DenTheme Of) Themed(DenSight sight, bool lived = false) => DoorsTo(PlaceKind.Dungeon).Select(d => (Door: d, Plan: _doors.Plan(d.Place))).SelectMany(d => d.Plan.Themes.Where(t => t.Sight == sight).Select(t => (d.Door, d.Plan, Of: t))).Where(f => !lived || f.Plan.Groups.Any(g => g.Room == f.Of.Room && Kin(f.Plan, g.Creature))).MaxBy(f => f.Of.Spots.Count * 100 + f.Plan.Rooms[f.Of.Room].Deep);
    private bool Kin(DungeonPlan plan, string creature) => _content.Areas.Rules.Dungeon.Theme.Creatures.GetValueOrDefault(plan.Aspect ?? "", []).Contains(creature);

    /// <summary>Through a room that shows the aspect of the core, from its door to the other side.</summary>
    private async Task RoomOf(float seconds, DenSight sight, float pace, bool torch = false)
    {
        In(FirstWorld); Quiet(); var (door, plan, theme) = Themed(sight); await Below(door); if (torch) TakeTorch(); var side = sight is DenSight.Lava ? 0.7f : 0.25f; var room = plan.Rooms[theme.Room]; var hall = plan.Between(room.Before, room.Number); var from = InRoom(room, hall.BX, hall.BZ); var next = plan.Rooms.FirstOrDefault(r => r.Before == room.Number); var mid = _den!.Middle(room.Number); var goal = mid;
        if (next is not null) { var on = plan.Between(room.Number, next.Number); goal = InRoom(room, on.AX, on.AZ); } var way = ((goal - from) with { Y = 0 }).Normalized(); Stand(from + way * 0.8f, YawOf(way)); await Prepare(0.4f); GD.Print($"{door.Place.Id}: {plan.Core} of {plan.Aspect}, room {room.Wide:0} by {room.Deep:0}, {theme.Spots.Count} spots, {((goal - from) with { Y = 0 }).Length():0.0} m through");
        if (sight == DenSight.Gusts) { Stand(mid - way * 1.5f, YawOf(way)); for (var i = 0; i < 80 && !(_den.GustAt(_player.Position) is { Left: < 1.3 and > 1.1 }); i++) await Prepare(0.1f); } _camera.Distance = 5; _camera.Pitch = -0.26f; _camera.Yaw = YawOf(way) + side; _camera.Snap(_player.Position, _world); var was = _player.Position; var t = 0f; var took = !torch; var push = _den.GustAt(was)?.Way ?? Vector3.Zero; var across = push.Cross(Vector3.Up);
        await Film(seconds, _ => { t += Step(); if (sight == DenSight.Gusts) { _camera.Look(was + push + across * 5.4f + Vector3.Up * 2.3f, was + push * 1.2f + Vector3.Up * 1.0f, Lens(56)); return; } Follow(YawOf(way), side); _camera.Fov = Lens(64); }, () => !took && t > 1.4f ? new Intent { Take = took = true } : pace > 0 ? WalkTo(goal, pace, 0.5f) : new Intent(), show: true); GD.Print($"{(_player.Position - was).Length():0.0} m");
    }

    /// <summary>The core in its room, and the hero comes closer.</summary>
    private async Task RoomCore(float seconds)
    {
        In(FirstWorld); Quiet(); var (door, plan, _) = Themed(DenSight.Lava); await Below(door); Stand(_den!.Middle(plan.CoreRoom!.Number) + new Vector3(0, 0, -7), 0); await Prepare(0.4f); _camera.Distance = 5; _camera.Pitch = -0.1f; _camera.Yaw = 0.3f; _camera.Snap(_player.Position, _world); await Film(seconds, _ => { Follow(0, 0.3f); _camera.Fov = Lens(62); }, () => WalkTo(_den!.Core!.Value, 0.45f, 3.6f), show: true, heal: false);
    }

    /// <summary>A fight against creatures of what the core is made of.</summary>
    private async Task RoomKin(float seconds)
    {
        In(FirstWorld); Quiet(); var (door, plan, theme) = Themed(DenSight.Lava, lived: true); await Below(door, keep: theme.Room); var room = _den!.Middle(theme.Room); var foes = _den.All.Where(c => c.Room == theme.Room && c.Foe.Alive).ToList(); foreach (var f in foes.Skip(2)) { f.Foe.Hp = 0; f.MoveTo(f.Position + new Vector3(0, 0, 400)); } foes = [.. foes.Take(2)]; GD.Print($"{door.Place.Id}: {string.Join(", ", foes.Select(f => $"{f.Kind.Id} {f.Foe.Level}"))}"); foreach (var f in foes) f.Toughen(5);
        var foe = foes[0]; Stand(foe.Position + ((room - foe.Position) with { Y = 0 }).Normalized() * 5, 0); await Prepare(0.3f); _camera.Distance = 5; _camera.Pitch = -0.22f; _camera.Yaw = YawOf(Toward(foe.Position)) + 0.35f; _camera.Snap(_player.Position, _world); var bot = new Bot(7) { Deep = _den }; var t = 0f;
        await Film(seconds, _ => { t += Step(); var near = foes.Where(f => f.Foe.Alive).MinBy(f => f.Position.DistanceTo(_player.Position)); if (near is not null) Follow(YawOf(Toward(near.Position)), 0.35f); _camera.Fov = Lens(62); }, () => t < 1.6f ? new Intent() : bot.Think(_player, _creatures, _fight), show: true);
    }

    /// <summary>In the lava room while somebody breaks the core: the lava goes out.</summary>
    private async Task RoomOut(float seconds)
    {
        In(FirstWorld); Quiet(); var (door, plan, theme) = Themed(DenSight.Lava); await Below(door); var room = plan.Rooms[theme.Room]; var hall = plan.Between(room.Before, room.Number); var from = InRoom(room, hall.BX, hall.BZ); var way = ((_den!.Middle(room.Number) - from) with { Y = 0 }).Normalized(); Stand(from + way * 0.8f, YawOf(way)); await Prepare(0.4f); _camera.Distance = 5; _camera.Pitch = -0.3f; _camera.Yaw = YawOf(way) + 0.55f; _camera.Snap(_player.Position, _world); var t = 0f;
        await Film(seconds, _ => { Follow(YawOf(way), 0.55f); _camera.Fov = Lens(64); }, () => { t += Step(); if (t > 1.6f && !_den.State.Dark) { _den.State.Shatter(false); GD.Print($"{t:0.0}: the lava goes out"); } return t > 2.6f ? new Intent { Move = way * 0.5f } : new Intent(); }, show: true);
    }
}
