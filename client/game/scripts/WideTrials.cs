using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--world=4 --wide": walks the roads and trails of a seed's world and says what went wrong, if anything. "--wide-shots=FOLDER" takes pictures of it.</summary>
public partial class Main
{
    private bool _tryWide;

    private async void TryWide()
    {
        var land = _world.Wide ?? throw new ArgumentException("Say which world: --world=4"); var far = _world.Far!; var earth = land.Earth; var bad = 0; void Check(bool fine, string what) { if (!fine) bad++; GD.Print($"{(fine ? "ok  " : "FAIL")} {what}"); }
        foreach (var c in _creatures) { c.ProcessMode = ProcessModeEnum.Disabled; c.Position += Vector3.Up * 500; }
        async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                for (var i = 0; i < 4; i++) await Frame();
        if (Asked("--wide-shots") is { } folder) { await WideShots(folder); Closing.Quit(GetTree(), 0); return; }

        // Solid ground counts from the engine's next step on, so it waits a little longer.
        async Task Go(Vector2 to, bool wait = true) { _player.Place(_world.On(to.X, to.Y), 0); _camera.Snap(_player.Position, _world); var since = 0; while (since < 4) { since = !wait || far.Ready(_player.Position) ? since + 1 : 0; await Frame(); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); } _player.Place(_world.On(to.X, to.Y), 0); }
        // Walks a line as somebody would who keeps to the road. Says how long that took, the worst that happened, and how far it got.
        async Task<(bool Arrived, double Minutes, float Deep, float Sunk, float Gone)> Walk(IReadOnlyList<Vector2> line)
        {
            const float dt = 1 / 60f; Vector2 Here() => new(_player.Position.X, _player.Position.Z); await Go(line[0]); double time = 0; float deep = 0, sunk = 0, gone = 0; var steps = 0;
            for (var i = 1; i < line.Count; i++)
            {
                if (line[i].DistanceTo(line[i - 1]) < 0.05f) continue; var left = Here().DistanceTo(line[i]) / Player.Run * 1.6f + 3;
                while (Here().DistanceTo(line[i]) > 1.6f)
                {
                    if ((left -= dt) < 0) { Ahead(line[i]); GD.Print($"     stuck at {Here()}, ground {_world.Height(Here().X, Here().Y):0.0}, feet {_player.Position.Y:0.0}, on the way to {line[i]}"); return (false, time / 60, deep, sunk, gone); }
                    var way = (line[i] - Here()).Normalized(); var before = Here(); _player.Step(dt, new Intent { Move = new Vector3(way.X, 0, way.Y) }); time += dt; gone += Here().DistanceTo(before);
                    deep = Math.Max(deep, _world.Water(_player.Position) - _player.Position.Y); sunk = Math.Max(sunk, _world.Height(Here().X, Here().Y) - _player.Position.Y); if (sunk > 2) { GD.Print($"     fell through at {Here()}, piece {far.Ready(_player.Position)}, step {steps}"); return (false, time / 60, deep, sunk, gone); }
                    if (++steps % 8 != 0) continue; _camera.Snap(_player.Position, _world); await Frame(); while (!far.Ready(_player.Position + new Vector3(way.X, 0, way.Y) * 24)) await Frame(); if (steps % 32 == 0) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                }
            }
            return (true, time / 60, deep, sunk, gone);
        }
        // What a foot would meet on the next two meters: how high it is, and 1 for level.
        void Ahead(Vector2 to)
        {
            var from = new Vector2(_player.Position.X, _player.Position.Z); for (var u = -0.6f; u <= 2; u += 0.2f) { var q = from + (to - from).Normalized() * u; var hit = Rays.Hit(_player, new Vector3(q.X, _player.Position.Y + 3, q.Y), new Vector3(q.X, _player.Position.Y - 3, q.Y), out var at, out var n); GD.Print($"     {u:0.0} m on: land {_world.Height(q.X, q.Y):0.00}, underfoot {(hit ? $"{at.Y:0.00}, level {n.Y:0.00}" : "nothing")}"); }
            var ask = new PhysicsShapeQueryParameters3D { Shape = new SphereShape3D { Radius = 1.2f }, Transform = new Transform3D(Basis.Identity, _player.Position + Vector3.Up * 1.4f), CollisionMask = Feet.Ground };
            foreach (var hit in _player.GetWorld3D().DirectSpaceState.IntersectShape(ask)) { var body = (CollisionObject3D)hit["collider"]; var part = (CollisionShape3D)body.ShapeOwnerGetOwner(body.ShapeFindOwner((int)hit["shape"])); GD.Print($"     beside {body.GetParent().Name}: {part.Shape.GetType().Name} at {part.GlobalPosition}"); }
        }
        async Task Try(string name, IReadOnlyList<Vector2> line, double most = 60)
        {
            far.Forget(); Tidy.Longest = 0; var (arrived, minutes, deep, sunk, gone) = await Walk(line);
            Check(arrived && deep < 1.1f && sunk < 0.6f && minutes < most, $"{name}: {(arrived ? "arrived" : "did not arrive")}, {minutes:0.0} min for {gone:0} m, water {deep:0.0} m, {sunk:0.0} m under the ground at worst, longest frame for the land {far.Longest:0.0} ms, for memory {Tidy.Longest:0.0} ms, made at once {far.AtOnce} [{string.Join(' ', far.Worst.Select(w => $"{w.Key} {w.Value:0.0}"))}]");
        }
        Vector2[] Line(WorldWay w) => [.. w.Line.Select(p => land.Here(p.X, p.Z))];

        if (Asked("--way") is { } one) { foreach (var way in earth.Ways.Where(w => w.To == one)) await Try($"from {way.From} to {way.To}", Line(way)); Closing.Quit(GetTree(), bad == 0 ? 0 : 1); return; }
        if (Array.Exists(OS.GetCmdlineUserArgs(), a => a == "--bridges"))
        {
            bool Wet(Vector2 p) => land.Water(p.X, p.Y) > _world.Height(p.X, p.Y);   // nobody starts under another bridge
            // Every bridge from both sides, and no more of the way than that.
            var over = new HashSet<string>(); foreach (var way in earth.Ways) foreach (var f in earth.Fords)
                {
                    var line = Line(way); var at = land.Here(f.X, f.Z); var i = Array.FindIndex(line, p => p.DistanceTo(at) < 8); if (i < 0) continue; int a = i, b = i; while (a > 0 && line[a].DistanceTo(at) < 45) a--; while (b < line.Length - 1 && line[b].DistanceTo(at) < 45) b++; while (a < i && Wet(line[a])) a++; while (b > i && Wet(line[b])) b--; if (!over.Add($"{at.Round()} {line[a].Round()} {line[b].Round()}")) continue;
                    await Try($"bridge at {at.Round()}, on the way to {way.To}", line[a..(b + 1)]); await Try($"bridge at {at.Round()}, back from {way.To}", [.. line[a..(b + 1)].Reverse()]);
                }
            GD.Print(bad == 0 ? "Every bridge carries." : $"{bad} went wrong."); Closing.Quit(GetTree(), bad == 0 ? 0 : 1); return;
        }
        foreach (var road in land.Shape.Join(Soulbound.World.Patch.Roads, 432, _world.Land.Shape.Shape).Where(r => r.Length == 13).Select(r => Array.ConvertAll(r, p => p.Seen()))) await Try($"from Dawnwick's own road out at {road[0]}", [.. road.Reverse()]);
        var all = Array.Exists(OS.GetCmdlineUserArgs(), a => a == "--every-way"); var trails = earth.Ways.Where(w => !w.Road).GroupBy(w => w.From).Select(g => g.MaxBy(w => w.Line.Count)!).Take(5).ToList(); var longest = earth.Ways.Where(w => w.Road).MaxBy(w => w.Line.Zip(w.Line.Skip(1), (a, b) => Math.Abs(a.X - b.X) + Math.Abs(a.Z - b.Z)).Sum())!;
        if (Array.Exists(OS.GetCmdlineUserArgs(), a => a == "--only-joins")) { Closing.Quit(GetTree(), bad == 0 ? 0 : 1); return; }
        foreach (var way in all ? earth.Ways : [longest, .. trails]) await Try($"{(way.Road ? "road" : "trail")} from {way.From} to {way.To}", Line(way), way.Road ? 50 : 60);
        // Away from the way nobody falls through the land either.
        foreach (var p in earth.Places.Where(p => p.Kind is PlaceKind.Haven or PlaceKind.Boss)) { var at = land.Here(p.X, p.Z); await Go(at); for (var i = 0; i < 90; i++) { _player.Step(1 / 60f, new Intent { Move = Vector3.Right.Rotated(Vector3.Up, i * 0.05f), Sprint = true }); if (i % 8 != 0) continue; await Frame(); while (new[] { Vector3.Left, Vector3.Right, Vector3.Forward, Vector3.Back }.Any(w => !far.Ready(_player.Position + w * 6))) await Frame(); } var gap = Math.Abs(_player.Position.Y - _world.Height(_player.Position.X, _player.Position.Z)); Check(gap < 0.8f, $"stands on the ground at {p.Id}, {gap:0.00} m off"); }
        GD.Print($"{far.Count} pieces, {far.Spent / Math.Max(1, far.Count):0.0} ms for each beside the game. {(bad == 0 ? "Everything works." : $"{bad} went wrong.")}"); Closing.Quit(GetTree(), bad == 0 ? 0 : 1);
    }

    private async Task WideShots(string folder)
    {
        Directory.CreateDirectory(folder); _hud.Visible = false; var land = _world.Wide!; var only = Asked("--only")?.Split(','); _player.Visible = false;
        async Task Shot(string name, Vector3 eye, Vector3 at, float fov = 55, double hour = 10)
        {
            if (only is not null && !only.Contains(name)) return; _world.Hold = new SkyNow(hour, Weather.Clear, Weather.Clear, 1); _camera.Look(eye, at, fov); var watch = System.Diagnostics.Stopwatch.StartNew(); var still = 0; var count = -1;
            while (still < 6 && watch.Elapsed.TotalSeconds < 90) { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); if (_world.Far!.Count == count) { still++; await Task.Delay(60); } else { still = 0; count = _world.Far.Count; } }
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(folder, name + ".jpg"), 0.92f); GD.Print($"{name}: {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1e6:0.0} million triangles, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} draw calls");
        }
        var middle = _world.On(Land.Middle.X, Land.Middle.Y); await Shot("patch_high", middle + new Vector3(-500, 420, 700), middle, 60); await Shot("patch_rim", _world.On(-20, 470) + Vector3.Up * 4, _world.On(20, 262) + Vector3.Up * 10); await Shot("valley", _world.On(-7, -14) + Vector3.Up * 5, _world.On(12, 120) + Vector3.Up * 6);
        foreach (var p in land.Earth.Places.Where(p => p.Kind is PlaceKind.Haven or PlaceKind.Boss or PlaceKind.Wellspring && p.Id != "dawnwick"))
        {
            var at = land.Here(p.X, p.Z); var foot = _world.On(at.X, at.Y); await Shot(p.Id, foot + new Vector3(-90, 45, 110), foot, 55); await Shot(p.Id + "_foot", _world.On(at.X - 12, at.Y + 30) + Vector3.Up * 2.2f, foot + Vector3.Up * 3);
        }
        for (var i = 0; i < land.Earth.Fords.Count; i++) { var f = land.Earth.Fords[i]; var at = land.Here(f.X, f.Z); var way = new Vector2((float)f.AlongX, (float)f.AlongZ); var from = at - way * 16 + new Vector2(-way.Y, way.X) * 7; await Shot($"bridge{i + 1}", _world.On(from.X, from.Y) + Vector3.Up * 3, new Vector3(at.X, land.Up(f.Height) + 0.5f, at.Y)); }
    }
}
