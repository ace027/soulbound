using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Takes pictures of the region at chosen places, hours and weathers, so its look can be checked without walking there. "--tour=FOLDER", and "--only=name,name" for some of them.</summary>
public static class Tour
{
    /// <summary>Eye and target are x, height above the ground, z. Hero is where the player stands, if the picture needs one, and Facing the way they look, in degrees.</summary>
    private sealed record View(string Name, Vector3 Eye, Vector3 At, float Fov, double Hour = 10, Weather Sky = Weather.Clear, bool Under = false, Vector2? Hero = null, float Facing = 0);

    private static readonly View[] Views =
    [
        new("valley", new(-7, 5.0f, -14), new(12, -4, 120), 52), new("town", new(62, 34, 158), new(14, 4, 268), 50), new("bridge", new(3, 3.2f, 136), new(22, 4, 215), 55), new("gate", new(20, 1.9f, 178), new(20, 5, 215), 55),
        new("street", new(18.5f, 1.8f, 213), new(20, 4.2f, 280), 58), new("plaza", new(26, 2.4f, 247), new(15, 4.5f, 288), 62), new("temple", new(20, 1.8f, 268), new(20, 10, 306), 62), new("wheat", new(24, 2.6f, 122), new(80, 1.5f, 118), 52),
        new("mill", new(-92, 3.5f, 226), new(-132, 6, 252), 52), new("farm", new(-88, 3.2f, 84), new(-112, 2, 100), 58), new("ruin", new(-200, 3.4f, 56), new(-224, 2, 64), 55), new("river", new(-34, 3.5f, 150), new(40, 0, 172), 55), new("blooms", new(34, 1.7f, 58), new(62, 1.2f, 68), 52),
        new("sunset", new(62, 26, 158), new(-20, 6, 262), 55, 18.2), new("night", new(18.5f, 1.8f, 213), new(20, 4.2f, 280), 58, 22.5), new("valley_night", new(-7, 5.0f, -14), new(12, 2, 120), 52, 23), new("dawn", new(-7, 5.0f, -14), new(12, -1, 120), 52, 6.3),
        new("rain", new(26, 2.4f, 247), new(15, 4.5f, 288), 62, 13, Weather.Rain), new("storm", new(-7, 5.0f, -14), new(12, 2, 120), 52, 15, Weather.Storm), new("door", new(-217, 2.4f, 64.6f), new(-226, 2.4f, 59.8f), 58),
        new("den_entry", new(0.6f, 2.3f, 1.2f), new(0, 1.7f, 20), 66, Under: true), new("den_hall", new(-8.4f, 3.2f, 21.6f), new(6, 1.2f, 35), 66, Under: true), new("den_boars", new(-17, 2.6f, 27.6f), new(-29, 0.8f, 29.5f), 68, Under: true), new("den_treasury", new(17.2f, 2.4f, 28), new(29, 0.9f, 29), 60, Under: true), new("den_core", new(0, 2.6f, 43), new(0, 3.2f, 60), 62, Under: true), new("den_core_dark", new(-8, 3, 48), new(2, 1.8f, 58), 62, Under: true),
        new("square", new(27.5f, 2.3f, 248), new(17.5f, 4.4f, 288), 58, Hero: new(27.7f, 254.4f), Facing: 205), new("square_close", new(27.6f, 1.6f, 251.4f), new(30.4f, 1.45f, 257), 50, Hero: new(29.0f, 255.0f), Facing: 215), new("square_cloudy", new(27.6f, 1.6f, 251.4f), new(30.4f, 1.45f, 257), 50, 13, Weather.Cloudy, Hero: new(29.0f, 255.0f), Facing: 215), new("square_dawn", new(27.6f, 1.6f, 251.4f), new(30.4f, 1.45f, 257), 50, 6, Hero: new(29.0f, 255.0f), Facing: 215), new("square_dusk", new(27.6f, 1.6f, 251.4f), new(30.4f, 1.45f, 257), 50, 19, Hero: new(29.0f, 255.0f), Facing: 215), new("square_evening", new(27.5f, 2.3f, 248), new(17.5f, 4.4f, 288), 58, 17.6, Hero: new(27.7f, 254.4f), Facing: 205),
        new("high", new(20, 210, -120), new(20, 0, 170), 50),
    ];

    public static async void Take(Node3D host, World world, Player player, CameraRig camera, CanvasLayer hud, Dungeon den, string folder)
    {
        Directory.CreateDirectory(folder); hud.Visible = false;
        var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        var pace = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--pace="))?[7..]; var seconds = pace is null ? 0 : double.Parse(pace, System.Globalization.CultureInfo.InvariantCulture);
        var port = host.GetViewport().GetViewportRid(); if (seconds > 0) RenderingServer.ViewportSetMeasureRenderTime(port, true);
        foreach (var v in Views)
        {
            if (only is not null && !only.Contains(v.Name)) continue;
            den.Visible = v.Under; world.Below = v.Under ? 1 : null; if (v.Name.EndsWith("_dark")) { den.State.Shatter(); for (var i = 0; i < 240; i++) den.Step(1 / 60f, 0, den.Core); world.Below = 0; }
            if (v.Under) foreach (var d in den.All) d.Visible = true;
            Vector3 Up(Vector3 p) => v.Under ? den.GlobalPosition + p : p with { Y = world.Height(p.X, p.Z) + p.Y };
            world.Hold = new SkyNow(v.Hour, v.Sky, v.Sky, 1); camera.Look(Up(v.Eye), Up(v.At), v.Fov);
            if (v.Hero is { } spot)
            {
                await host.ToSignal(host.GetTree(), SceneTree.SignalName.PhysicsFrame); player.Place(world.On(spot.X, spot.Y), Mathf.DegToRad(v.Facing)); RenderingServer.GlobalShaderParameterSet("walker", player.Position);
                RenderingServer.RenderLoopEnabled = false;   // nobody needs to see them settle
                for (var i = 0; i < 30; i++) { player.Step(1 / 60f, new Intent()); await host.ToSignal(host.GetTree(), SceneTree.SignalName.ProcessFrame); }
                RenderingServer.RenderLoopEnabled = true;
            }
            for (var i = 0; i < 3; i++) await host.ToSignal(host.GetTree(), SceneTree.SignalName.ProcessFrame);
            await host.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            host.GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(folder, v.Name + ".jpg"), 0.92f);
            GD.Print($"{v.Name}: {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1e6:0.0} million triangles, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} draws");
            if (seconds > 0) await Pace(host, port, v.Name, seconds);
        }
        Closing.Quit(host.GetTree());
    }

    /// <summary>How fast one view is drawn: real time between frames, and the time the graphics card itself worked on each.</summary>
    private static async System.Threading.Tasks.Task Pace(Node3D host, Rid port, string name, double seconds)
    {
        for (var i = 0; i < 60; i++) await host.ToSignal(host.GetTree(), SceneTree.SignalName.ProcessFrame);
        var (frames, card) = (new List<double>(), new List<double>()); var all = System.Diagnostics.Stopwatch.StartNew(); var last = 0.0;
        while (all.Elapsed.TotalSeconds < seconds)
        {
            await host.ToSignal(host.GetTree(), SceneTree.SignalName.ProcessFrame);
            var now = all.Elapsed.TotalMilliseconds; frames.Add(now - last); last = now; card.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(port));
        }
        frames.Sort(); card.Sort(); double At(List<double> l, double share) => l[(int)Math.Min(l.Count - 1, l.Count * share)];
        GD.Print($"PACE {name}: {frames.Count / seconds:0} frames a second, median {At(frames, 0.5):0.00} ms, slowest 1% {At(frames, 0.99):0.00} ms, graphics card median {At(card, 0.5):0.00} ms, at {host.GetViewport().GetVisibleRect().Size}, window {DisplayServer.WindowGetSize()}");
    }

    /// <summary>"--walk" sends the player along routes that cross every kind of ground, and into things that must stop them. It needs no window and says what went wrong, if anything.</summary>
    public static async void Walk(Node3D host, World world, Player player, IReadOnlyList<Creature> creatures, LiveCombat fight)
    {
        for (var i = 0; i < 3; i++) await host.ToSignal(host.GetTree(), SceneTree.SignalName.PhysicsFrame);
        var bad = 0; const float dt = 1 / 60f; Vector2 Here() => new(player.Position.X, player.Position.Z); void Say(bool fine, string what) { if (!fine) bad++; GD.Print($"{(fine ? "ok  " : "FAIL")} {what}"); }

        // Runs toward each point in turn. A route fails if a point is not reached in time.
        (bool Arrived, float Low, float High, float Jump) Route(params Vector2[] points)
        {
            var (low, high, jump) = (float.MaxValue, float.MinValue, 0f);
            foreach (var p in points)
            {
                var left = Here().DistanceTo(p) / 5.2f * 1.35f + 2;
                while (Here().DistanceTo(p) > 0.8f)
                {
                    if ((left -= dt) < 0) return (false, low, high, jump);
                    var before = player.Position; var way = (p - Here()).Normalized(); player.Step(dt, new Intent { Move = new Vector3(way.X, 0, way.Y) });
                    low = Math.Min(low, player.Position.Y - world.Height(player.Position.X, player.Position.Z)); high = Math.Max(high, player.Position.Y - world.Height(player.Position.X, player.Position.Z)); jump = Math.Max(jump, Math.Abs(player.Position.Y - before.Y));
                }
            }
            return (true, low, high, jump);
        }
        void Go(string name, Vector2 from, params Vector2[] points) { player.Place(new Vector3(from.X, world.Height(from.X, from.Y), from.Y), 0); var (arrived, low, high, jump) = Route(points); Say(arrived && low > -0.25f && jump < 0.25f, $"{name}: {(arrived ? "arrived" : $"stopped at {Here()}")}, {low:0.00} to {high:0.00} m above the ground, largest step in a frame {jump:0.00} m"); }
        void Stop(string name, Vector2 from, Vector2 toward, float least) { player.Place(new Vector3(from.X, world.Height(from.X, from.Y), from.Y), 0); var way = (toward - from).Normalized(); for (var i = 0; i < 360; i++) player.Step(dt, new Intent { Move = new Vector3(way.X, 0, way.Y), Sprint = true }); var gap = (toward - from).Length() - (Here() - from).Dot(way); Say(gap > least, $"{name}: stopped {gap:0.0} m short of its middle, at {Here()}"); }

        // Round walls turn a runner aside, so what counts is how near it ever came to the middle.
        void Outside(string name, Vector2 from, Vector2 middle, float wall) { player.Place(new Vector3(from.X, world.Height(from.X, from.Y), from.Y), 0); var near = float.MaxValue; for (var i = 0; i < 1200; i++) { var way = (middle - Here()).Normalized(); player.Step(dt, new Intent { Move = new Vector3(way.X, 0, way.Y), Sprint = true }); near = Math.Min(near, Here().DistanceTo(middle)); } Say(near > wall, $"{name}: never nearer than {near:0.00} m to its middle, its wall is {wall:0.0} m from it"); }
        // Pushing on for half a minute must not press anyone into a wall bit by bit.
        void Firm(string name, Vector2 from, Vector2 toward) { player.Place(new Vector3(from.X, world.Height(from.X, from.Y), from.Y), 0); var way = (toward - from).Normalized(); var early = from; for (var i = 0; i < 1800; i++) { player.Step(dt, new Intent { Move = new Vector3(way.X, 0, way.Y), Sprint = true }); if (i == 180) early = Here(); } Say(Here().DistanceTo(early) < 0.05f, $"{name}: moved {Here().DistanceTo(early):0.00} m between 3 and 30 s of pushing, at {Here()}"); }

        Go("wayshrine to the plaza, over the bridge", new Vector2(1, 9), [.. Land.Roads[0].Skip(2), new Vector2(20, 252)]);
        Go("up the temple steps", new Vector2(20, 280), new Vector2(20, 288), new Vector2(20, 294.5f));
        Go("around the temple's steps", new Vector2(20, 288), new Vector2(29, 293), new Vector2(29.5f, 316));
        Go("cross street to the west gate and the mill", new Vector2(6, 262), new Vector2(-40, 262), new Vector2(-46, 262), new Vector2(-84, 256), new Vector2(-112, 256), new Vector2(-122, 251));
        Go("east gate to the east farm", new Vector2(34, 262), new Vector2(86, 262), new Vector2(130, 258), new Vector2(172, 262));
        Go("to the old ruin and up on its floor", new Vector2(-140, 104), new Vector2(-180, 84), new Vector2(-216, 64), new Vector2(-220.5f, 62.5f));
        Go("wading the river", new Vector2(-60, 150), new Vector2(-60, 190));
        Go("through the wheat", new Vector2(66, 139), new Vector2(66, 104));
        Stop("a house", new(20, 231), Land.Town + new Vector2(-9.6f, -31), 3);  Outside("a windmill", Land.Mill + new Vector2(0, 14), Land.Mill, 3.5f); Stop("the fountain", new(9.2f, 250), new(9.2f, 261), 3); Stop("the shrine's arch", new(26, 262), new(22.13f, 262), 0.2f); Firm("the shrine's arch, pushed for longer", new(26, 262), new(22.13f, 262));
        Stop("along the town wall", new(66, 190), new(66, 217), -99); Say(Here().DistanceTo(Land.Town) > Land.TownRadius - 1.5f, $"the wall kept the player outside, at {Here()}");
        Stop("the edge of the region", Land.Middle + new Vector2(0, -385), Land.Middle + new Vector2(0, -410), 9.5f);
        var boar = world.Clear(new Vector3(20, 0, 240), 0.7f); Say(!world.Safe(boar), "creatures are kept out of the town");
        var b = creatures[0]; var home = b.Position; player.Place(home + new Vector3(4, 0, 0), 0); for (var i = 0; i < 90; i++) b.Step(dt);
        var chased = b.Angry; b.Foe.Hp = b.Foe.MaxHp * 0.4; player.Place(new Vector3(1, 0, 6), 0); for (var i = 0; i < 1500; i++) b.Step(dt);
        Say(chased && !b.Angry && b.Foe.Hp >= b.Foe.MaxHp && b.Position.DistanceTo(home) < 12, $"a boar chases, gives up at the shrine, walks home and heals: {b.Position.DistanceTo(home):0.0} m from home, {b.Foe.Hp / b.Foe.MaxHp:P0} health");
        // Those a new soul can't beat must let it get away, even after a first blow.
        foreach (var (kind, toward) in new[] { (Kind.Knight, new Vector2(0, 1)), (Kind.Slayer, new Vector2(1, 0)), (Kind.Battlemage, new Vector2(1, -0.9f)) })
        {
            fight.Advance(30); fight.Life.Hp = LifeEngine.Derive(fight.Life).MaxHp; var foe = creatures.First(c => c.Kind == kind); var way = new Vector3(toward.X, 0, toward.Y).Normalized();
            player.Place(foe.Position + way * 3, 0); foe.Provoke(); var hits = 0; foe.Attacked += (_, blow) => hits += blow.Outcome == BlowOutcome.Hit ? 1 : 0; var seconds = 0f;
            while (seconds < 25 && foe.Angry && !fight.Fallen) { player.Step(dt, new Intent { Move = way, Sprint = true }); foe.Step(dt); fight.Advance(dt); seconds += dt; }
            Say(!foe.Angry && !fight.Fallen, $"running from a {kind.Id}: it gave up after {seconds:0.0} s, {hits} hits taken, {fight.Life.Hp:0} health left"); foe.Forget();
        }
        GD.Print(bad == 0 ? "Every walk went as it should." : $"{bad} walks went wrong."); Closing.Quit(host.GetTree(), bad);
    }
}
