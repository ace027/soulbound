using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--rooms": one goes through a few gauntlets of a world, straight on and waiting for each line, and stands in a room of each aspect. A broken core ends all of it. Then it solves a puzzle of each kind. "--rooms=N" does so in another world. "--room-shots=FOLDER" takes pictures of them.</summary>
public partial class Main
{
    private bool _tryRooms;
    private ulong _roomLuck = 7;
    private string? _roomShots;
    private async void TryRooms() { try { await PlayRooms(); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task PlayRooms()
    {
        if (_roomShots is not null) RenderingServer.RenderLoopEnabled = false;   // nothing is drawn between two pictures, so start it with --fixed-fps 60
        var bad = 0; var beats = 0; void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Frame() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
        async Task<bool> Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) return true; if (++beats % 4 == 0) await Frame(); } return until is null; }
        double Most() => LifeEngine.Derive(_fight.Life).MaxHp;
        void Quiet() { foreach (var c in _creatures) c.Forget(); _fight.Advance(10); _fight.Advance(40); _fight.Life.Hp = Most(); }
        async Task Shoot(string name) { if (_roomShots is null) return; RenderingServer.RenderLoopEnabled = true; System.IO.Directory.CreateDirectory(_roomShots); _camera.Snap(_player.Position, _world); for (var i = 0; i < 5; i++) { _camera.Follow(1, _world, _player.Position, null, 0); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); } GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_roomShots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false; }

        _chance = new SavedLuck(_roomLuck); BeginLife(Holding(null)); await Frame(); await Run(0.6f); var life = _fight.Life; var rules = _content.Areas.Rules.Dungeon; var g = rules.Gauntlet; var doors = _doors.All.Where(d => d.Place.Kind == PlaceKind.Dungeon).ToList();
        // Inside without the way there: this is about the rooms.
        async Task In(Doors.Door door) { LeaveDen(); _world.Below = null; var at = door.Front + new Vector3(0, 0, 0.8f).Rotated(Vector3.Up, door.Yaw); Stand(at, door.Yaw + Mathf.Pi); for (var i = 0; i < 8 || !_world.Far!.Solid(_player.Position); i++) await Frame(); Stand(at, door.Yaw + Mathf.Pi); await Run(0.4f); Quiet(); await Run(Beat, () => new Intent { Use = true }); await Run(0.6f); for (var i = 0; i < 4; i++) await Frame(); await Run(0.8f); foreach (var c in _den!.All.ToList()) c.Follow(); await Run(0.4f); Quiet(); }
        Vector3 In3(DenRoom r, double x, double z) => _den!.Middle(r.Number) + new Vector3((float)(x - r.X), 0, (float)(z - r.Z));

        // Four gauntlets, straight on and waiting. The rules try all of them in many worlds, so this is about the steps of the body.
        var hasty = new List<double>(); var patient = new List<double>(); var took = new List<double>(); var stuck = new List<string>(); var hit = new List<string>(); var all = doors.SelectMany(d => _doors.Plan(d.Place).Gauntlets.Select(q => (Door: d, Of: q))).ToList(); Check($"{all.Count} gauntlets in {doors.Count} dungeons, {all.Count(a => a.Of.Along.Count == 2)} of them with two lines", all.Count > doors.Count / 3);
        var some = all.OrderBy(a => a.Of.Along.Count).ThenBy(a => a.Of.Along[0]).ToList(); some = [some[0], some[1], some[some.Count / 2], some[^1]]; foreach (var here in some.GroupBy(a => a.Door))
        {
            await In(here.Key); var name = here.Key.Place.Id; if (_den is null) { stuck.Add(name + " (no way in)"); continue; }
            foreach (var (_, q) in here)
            {
                var far = q.Along[^1] + q.Along[0]; var way = new Vector3((float)q.VX, 0, (float)q.VZ); var from = In3(q.Room, q.X, q.Z); double Along() => (_player.Position - from).Dot(way); if (_roomShots is not null && hasty.Count < 4) { Stand(from + way * 0.3f, Mathf.Atan2(way.X, way.Z)); await Run(6, null, () => _den!.Lines.Any(l => l.Room == q.Room.Number && l.Bursts)); await Shoot($"gauntlet-{name}"); }
                async Task<double> Cross(bool waits, float later)
                {
                    Stand(from + way * 0.3f, Mathf.Atan2(-way.X, -way.Z)); await Run(later); life.Hp = Most(); var since = 0f; var pace = 4.0; var was = life.Hp;
                    var there = await Run(40, () =>
                    {
                        since += Beat; life.Hp = Math.Max(life.Hp, 1); var at = Along(); if (life.Hp < was - Most() * 0.05) hit.Add($"{name} at {at:0.0}, lines at {string.Join(" ", q.Along.Select(a => $"{a:0.0}"))}, {q.Width:0.0} wide{(waits ? "" : " straight on")}"); was = life.Hp; var next = q.Along.ToList().FindIndex(a => a + q.Width / 2 + 0.25 > at); if (waits && next >= 0)
                        {
                            var edge = q.Along[next] - q.Width / 2 - 0.25; var (phase, share, _) = q.At(g, next, _den!.Time); var calm = phase switch { BurstPhase.Rests => (1 - share) * g.Rest + g.Warning, BurstPhase.Warns => (1 - share) * g.Warning, _ => 0 };
                            if (at < edge && edge - at < 0.7 && calm < (edge - at + q.Width + 0.6) / pace + 0.3) return new Intent();
                        }
                        return new Intent { Move = way };
                    }, () => Along() > far - 0.3);
                    if (!there) stuck.Add($"{name}, room {q.Room.Number}, {(waits ? "waiting" : "straight on")}, {Along():0.0} of {far:0.0} m"); if (waits) took.Add(since); return 1 - life.Hp / Most();
                }
                for (var i = 0; i < 3 && _roomShots is null; i++) { hasty.Add(await Cross(false, 0.9f + i * 1.2f)); patient.Add(await Cross(true, 0.9f + i * 1.2f)); }
            }
        }
        if (_roomShots is not null) { hasty = took = [0.1, 0.1, 0.1]; patient = [0]; }   // only pictures
        Check($"nobody gets stuck: {string.Join("; ", stuck.Take(5))}", stuck.Count == 0); hasty.Sort(); GD.Print($"     straight on: {hasty.Average():P1} of the health on average, {hasty[^1]:P0} at most, nothing in {hasty.Count(h => h <= 0)} of {hasty.Count} tries; waiting takes {took.Average():0.0} s, {took.Max():0.0} at most");
        Check($"whoever waits loses nothing: {patient.Count(p => p > 1e-6)} of {patient.Count} tries were hit {string.Join("; ", hit.Where(h => !h.EndsWith("on")).Take(4))}", patient.All(p => p <= 1e-6)); Check($"whoever runs straight on is hit in {hasty.Count(h => h > 0)} of {hasty.Count}", hasty.Count(h => h > 0) > 2);

        // One line: what it takes, that a dodge gets past it, that it can kill, and that Foresight shows it sooner.
        var one = all[0]; await In(one.Door); var line = one.Of; var middle = In3(line.Room, line.X, line.Z) + new Vector3((float)line.VX, 0, (float)line.VZ) * (float)line.Along[0]; bool Bursts() => line.At(g, 0, _den!.Time).Phase == BurstPhase.Bursts;
        Stand(middle, 0); await Run(6, null, () => !Bursts()); await Run(6, null, () => line.At(g, 0, _den!.Time).Phase == BurstPhase.Rests); life.Hp = Most(); await Run(0.05f); var before = life.Hp; await Run(6, null, Bursts); await Run(0.7f); var once = (before - life.Hp) / Most(); Check($"a burst takes {once:P1}, once for each burst", once > 0.05 && once <= g.Share + 0.001);
        async Task<double> Seen() { await Run(8, null, () => !_den!.Lines.First(l => l.Room == line.Room.Number && l.Line == 0).Shows); var t = 0.0; Stand(_den!.Landing, 0); await Run(8, null, () => _den!.Lines.First(l => l.Room == line.Room.Number && l.Line == 0).Shows); await Run(8, () => { t += Beat; return new Intent(); }, Bursts); return t; }
        var usual = await Seen(); Teach(life, ["foresight"]); await Run(0.2f); Quiet(); var sooner = await Seen(); Check($"it is seen {usual:0.00} s before it bursts, with Foresight {sooner:0.00}", Math.Abs(usual - g.Warning) < 0.06 && sooner > usual + 0.3); life.Skills.Remove("foresight");
        Stand(middle, 0); await Run(6, null, () => line.At(g, 0, _den!.Time).Phase == BurstPhase.Rests); life.Hp = Most() * 0.02; await Run(6, null, () => _fight.Fallen || _fallen is not null); Check("it can kill", _fight.Fallen || _fallen is not null); BeginLife(Holding(null)); await Frame(); await Run(0.5f); life = _fight.Life;

        // A room of each aspect.
        foreach (var sight in Enum.GetValues<DenSight>())
        {
            var found = doors.Select(d => (Door: d, Plan: _doors.Plan(d.Place))).SelectMany(d => d.Plan.Themes.Where(t => t.Sight == sight).Select(t => (d.Door, d.Plan, Of: t))).ToList(); if (found.Count == 0) { GD.Print($"     no room with {sight} in this world"); continue; }
            var (door, plan, theme) = found.MaxBy(f => f.Of.Spots.Count); await In(door); var den = _den!; var room = plan.Rooms[theme.Room]; Vector3 Spot(DenSpot s, double x = 0) => In3(room, s.X + x, s.Z); var center = den.Middle(room.Number); var most = Most(); var what = $"{sight} in {door.Place.Id}, room {room.Number}, {found.Count} such rooms: ";
            if (_roomShots is not null) { Stand(center - new Vector3(0, 0, (float)room.Deep / 2 - 1.5f), 0); await Run(5, null, () => sight != DenSight.Gusts || den.GustAt(_player.Position) is { Left: < 0.2 }); await Shoot($"{sight}"); }
            async Task<double> Loses(Vector3 at, float seconds) { Stand(at, 0); await Run(0.2f); var lost = 0.0; var last = life.Hp = most; await Run(seconds, () => { lost += Math.Max(0, last - life.Hp); last = life.Hp; return new Intent(); }); return lost / most; }
            switch (sight)
            {
                case DenSight.Lava or DenSight.Spores:
                    var s = theme.Spots[0]; var lost = await Loses(Spot(s), 2); var dry = await Loses(center, 2); Check($"{what}{lost / 2:P1} of the health a second inside, {dry:P1} beside it", lost / 2 > (sight == DenSight.Lava ? 0.1 : 0.008) && dry <= 0 && den.InSpot(Spot(s))); break;
                case DenSight.Shallows:
                    async Task<double> Pace(Vector3 at, bool sprints) { Stand(at, 0); await Run(0.3f); var a = _player.Position; await Run(0.4f, () => new Intent { Move = Vector3.Right, Sprint = sprints }); return (_player.Position - a).Length() / 0.4; }
                    var pool = theme.Spots[0]; var wet = await Pace(Spot(pool, -1.6), true); var land = await Pace(center - new Vector3(1.6f, 0, 0), false); Check($"{what}{wet:0.0} m/s in it, {land:0.0} walking on dry ground", wet < land * 0.85 && wet > land * 0.55); break;
                case DenSight.Pillars:
                    var pillar = Spot(theme.Spots[0]); Stand(pillar + new Vector3(0, 0, 1.8f), 0); await Run(1.5f, () => new Intent { Move = Vector3.Forward }); var off = ((_player.Position - pillar) with { Y = 0 }).Length(); Check($"{what}one stops {off:0.0} m from its middle", off > theme.Spots[0].Radius && off < 2); break;
                case DenSight.Gusts:
                    Stand(center, 0); var a = _player.Position; await Run(0.3f); await Run(9, null, () => den.GustAt(_player.Position) is { Left: < 0.05 }); var way = den.GustAt(_player.Position)!.Value.Way; a = _player.Position; var hp = life.Hp; await Run(1); var by = (_player.Position - a).Dot(way); Check($"{what}pushed {by:0.0} m, the way it blew, and it doesn't hurt", by > 1.2 && by < rules.Theme.GustMeters + 0.4 && life.Hp >= hp - 1e-6); break;
                case DenSight.Bright or DenSight.Unlit: Stand(center, 0); await Run(0.2f); Check($"{what}dim {den.Dim(center)}", den.Dim(center) == (sight == DenSight.Unlit)); break;
                case DenSight.Still:
                    async Task<double> Flows(Vector3 at) { Stand(at, 0); await Run(0.3f); Quiet(); life.Motes = 0; await Run(3); return life.Motes; }
                    var still = await Flows(center); var flows = await Flows(den.Landing); Check($"{what}{still:0.00} motes in 3 s, {flows:0.00} at the way in", still < flows * 0.65 && still > 0); break;
            }
            // Once the core is broken, all of it ends. Only the pillars stay.
            Stand(den.Middle(plan.CoreRoom!.Number) + new Vector3(0, 0, -3), 0); await Run(0.3f); Quiet(); await Run(Beat, () => new Intent { Use = true }); await Run(2.5f); Check($"{what}the core is broken, {den.SightAt(center)?.ToString() ?? "nothing"} is left, {den.Lines.Count(l => l.Shows || l.Bursts)} lines", den.State.Dark && den.SightAt(center) is null && !den.Lines.Any(l => l.Shows || l.Bursts));
            if (sight == DenSight.Lava) { var after = await Loses(Spot(theme.Spots[0]), 1); Check($"{what}and where the lava was, one loses {after:P0}", after <= 0); }
        }
        // A side room of each kind: a mistake costs nothing, the chest only opens for whoever solved it, and only once a day.
        foreach (var kind in Enum.GetValues<PuzzleKind>())
        {
            var (door, plan, p) = doors.Select(d => (Door: d, Plan: _doors.Plan(d.Place))).SelectMany(d => d.Plan.Puzzles.Where(q => q.Kind == kind).Select(q => (d.Door, d.Plan, q))).First(); await In(door); var den = _den!; var room = p.Room; var what = $"{kind} in {door.Place.Id}, room {room.Number}: "; PuzzleTry Try() => den.TryIn(room.Number)!;
            var chest = In3(room, p.Chest.X, p.Chest.Z); var way = new Vector3((float)p.VX, 0, (float)p.VZ); var hall = plan.Between(room.Before, room.Number); var enter = In3(room, hall.BX, hall.BZ) + way * 0.6f; Vector3 Before() => chest - way * 1.4f; Vector3 Of(int i) => In3(room, p.Spots[i].X, p.Spots[i].Z); async Task Use() { await Run(Beat, () => new Intent { Use = true }); await Run(0.7f); }
            async Task<bool> To(Vector3 to, float close = 0.12f) => await Run(8, () => new Intent { Move = ((to - _player.Position) with { Y = 0 }).Normalized() * Mathf.Min(1, ((to - _player.Position) with { Y = 0 }).Length() * 2) }, () => ((to - _player.Position) with { Y = 0 }).Length() < close);
            async Task Solve(int steps) { if (kind == PuzzleKind.Stones) foreach (var i in p.Order.Take(steps)) { Stand(Of(i) - way, 0); await Run(0.2f); await Use(); } else { Stand(In3(room, p.Spots[0].X, p.Spots[0].Z) - way * 1.3f, 0); await Run(0.2f); foreach (var i in p.Order.Take(steps)) if (!await To(Of(i))) { Check($"{what}no way onto plate {i}", false); return; } } }
            Stand(enter, Mathf.Atan2(way.X, way.Z)); await Run(0.3f); await Shoot($"puzzle-{kind}"); Stand(Before(), 0); await Run(0.2f); var hp = life.Hp; Check($"{what}\"{_hud.Offered}\" at the chest", _hud.Offered?.Contains("lid") == true); await Use(); Check($"{what}and it stays shut", !den.State.Taken(room.Number, _world.Age));
            await Solve(2); var two = Try().Lit.Count; await Shoot($"puzzle-{kind}-begun"); if (kind == PuzzleKind.Stones) { Stand(Of(p.Order[3]) - way, 0); await Run(0.2f); await Use(); } else await To(Of(0)); Check($"{what}{two} lit, {Try().Lit.Count} after a mistake, and it doesn't hurt", two == 2 && Try().Lit.Count == 0 && life.Hp >= hp);
            Stand(enter, 0); await Run(0.2f); await Solve(99); if (_roomShots is not null) Stand(enter, Mathf.Atan2(way.X, way.Z)); await Shoot($"puzzle-{kind}-solved"); Check($"{what}solved, {Try().Lit.Count} of {p.Spots.Count} lit", Try().Solved); var coin = life.Belongings!.Coin; var goods = life.Belongings.Goods.Values.Sum(); Stand(Before(), 0); await Run(0.2f); var open = _hud.Offered; await Use(); Check($"{what}\"{open}\", {life.Belongings.Coin - coin} coin and {life.Belongings.Goods.Values.Sum() - goods} things", open?.Contains("Open") == true && life.Belongings.Coin > coin); await Run(0.5f); Check($"{what}nothing more today, \"{_hud.Offered}\"", _hud.Offered?.Contains("Open") != true && _hud.Offered?.Contains("lid") != true);
            _away = 0; PickUpFrom(SavedGame.Read(_content, Now().Write(_content))); for (var i = 0; i < 400 && _resuming is not null; i++) await Frame(); Hold(false); for (var i = 0; i < 4; i++) await Frame(); den = _den!; life = _fight.Life; await Run(0.5f); Check($"{what}the same after coming back", den.State.Taken(room.Number, _world.Age) && Try().Solved);
            _world.Age += _world.Days.DayMinutes * 60; Stand(den.Landing, 0); await Run(1); Quiet(); Stand(Before(), 0); await Run(0.2f); Check($"{what}the next day \"{_hud.Offered}\", {Try().Lit.Count} lit", _hud.Offered?.Contains("lid") == true && !Try().Solved);
        }
        LeaveDen(); Check("outside the usual pace and flow", _fight.Wading == 1 && _fight.Stillness == 1);
        foreach (var c in _creatures) c.Forget(); GD.Print(bad == 0 ? "Every room does what it shows." : $"{bad} went wrong."); Closing.Quit(GetTree(), bad == 0 ? 0 : 1);
    }
}
