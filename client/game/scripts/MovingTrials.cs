using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--moving": sprints in a fight, falls from heights, sneaks up on creatures by day and night, and strikes from hiding in the real world, and prints what worked. "--moving-shots=FOLDER" saves pictures of it.</summary>
public partial class Main
{
    private bool _tryMoving;
    private string? _movingShots;

    private async void TryMoving() { try { Closing.Quit(GetTree(), await PlayMoving()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlayMoving()
    {
        var bad = 0; var shots = _movingShots; void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) break; await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); } }
        async Task Once(Intent what, float seconds) { var first = true; await Run(seconds, () => { var want = first ? what : new Intent(); first = false; return want; }); }
        async Task Save(string name)
        {
            if (shots is null) return;
            Directory.CreateDirectory(shots); RenderingServer.RenderLoopEnabled = true; for (var i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(shots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false;
        }
        if (shots is not null) RenderingServer.RenderLoopEnabled = false;
        void Hour(double at) => _world.Hold = new SkyNow(at, Weather.Clear, Weather.Clear, 1);
        double Full() => LifeEngine.Derive(_fight.Life).MaxHp;
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); Hour(12); await Run(0.3f);
        var boar = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0); var field = boar.Position;
        // The boar faces away from south, so from the north it is seen from behind.
        void Fresh(float x, float z) { _fight.Sneak(false); _fight.Advance(20); _fight.Advance(20); _fight.Life.Hp = Full(); foreach (var c in _creatures.Where(c => c.Room < 0 && c != boar && c.Position.DistanceTo(field) < 60)) c.MoveTo(c.Position + new Vector3(120, 0, 0)); boar.Reset(); boar.MoveTo(field); boar.Yaw = 0; Stand(field + new Vector3(x, 0, z), 0); }
        Vector3 To() => ((boar.Position - _player.Position) with { Y = 0 }).Normalized();

        // Stamina.
        Fresh(0, -30); await Run(6, () => new Intent { Move = Vector3.Left, Sprint = true }); Check($"sprinting in peace costs nothing: {_fight.Effort.Stamina:0}, {_player.Speed:0.0} m/s", _fight.Effort.Stamina >= 100 && _player.Speed > 7.8f);
        Fresh(0, -12); _fight.Engage(boar.Foe); var ran = 0f; var round = 0f; Intent Circle() { round += Beat; return new Intent { Move = Vector3.Left.Rotated(Vector3.Up, round * 1.2f), Sprint = true }; }
        await Run(14, () => { _fight.Engage(boar.Foe); boar.Provoke(); _fight.Life.Hp = Full(); if (!_fight.Effort.Exhausted) ran += Beat; return Circle(); }, () => _fight.Effort.Exhausted); Check($"in a fight it lasts {ran:0.0} s, then: {_hud.Tired}", ran is > 9.5f and < 10.6f); await Run(0.3f, Circle); Check($"and the body only runs: {_player.Speed:0.0} m/s, \"{_hud.Tired}\"", _player.Speed < 5.6f && _hud.Tired == "Exhausted"); await Save("exhausted");
        var rested = 0f; await Run(6, () => { rested += Beat; _fight.Life.Hp = Full(); return new Intent { Move = Vector3.Left }; }, () => !_fight.Effort.Exhausted); Check($"it can sprint again after {rested:0.0} s", rested is > 1.8f and < 2.8f);

        // Falls. The place is flat and open.
        foreach (var (meters, share) in new[] { (4f, 0.0), (8f, 0.3), (10f, 0.5) })
        {
            Fresh(0, -40); var ground = _player.Position; _player.Carry(ground + Vector3.Up * meters); await Run(3, until: () => _player.Lift < 0.01f && _player.Speed < 0.1f && _fight.Life.Hp < Full() || _player.Lift < 0.01f);
            var took = 1 - _fight.Life.Hp / Full(); Check($"a fall of {meters:0} m takes {took:P0}", Math.Abs(took - share) < 0.02); if (share > 0.4) await Save("fell");
        }
        // Walking over an edge, without a jump: a block of stone in the open, 8 m high.
        Fresh(0, -40); var foot = _player.Position; var block = new StaticBody3D { CollisionLayer = Feet.Ground, CollisionMask = 0, Position = foot + Vector3.Up * 4 }; block.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(4, 8, 4) } }); _world.AddChild(block);
        _player.Carry(foot + Vector3.Up * 8.5f); await Run(1); var stood = _player.Position.Y - foot.Y; var whole = _fight.Life.Hp >= Full(); var aloft = 0f; var over = false;
        await Run(4, () => { over |= Mathf.Abs(_player.Position.X - foot.X) > 2.2f; if (_player.Position.Y - foot.Y is > 0.3f and < 7.7f) aloft += Beat; return new Intent { Move = over ? Vector3.Zero : Vector3.Right }; }, () => over && _fight.Life.Hp < Full());
        var hurts = 1 - _fight.Life.Hp / Full(); Check($"whoever walks over an edge of {stood:0.0} m falls for {aloft:0.0} s, which takes {hurts:P0}", whole && Mathf.Abs(stood - 8) < 0.1f && aloft > 0.6f && Math.Abs(hurts - 0.3) < 0.04); block.QueueFree(); await Run(0.2f);
        Fresh(0, -40); await Once(new Intent { Jump = true }, 1.5f); Check("a jump hurts nobody", _fight.Life.Hp >= Full());
        Fresh(0, -40); _player.Carry(_player.Position + Vector3.Up * 16); await Run(4, until: () => _fallen is not null); Check("a fall of 16 m is the last one", _fight.Fallen && _fallen is not null && _fight.KilledBy is null && _fight.EndedBy == DeathCause.Fall); _fight.Revive(); Rescue(); await Run(2);

        // Sneaking up.
        Fresh(0, 6); await Run(0.2f); Check("upright at 6 m it comes at once", boar.Angry);
        Fresh(0, 12); await Once(new Intent { Sneak = true }, 0.2f); var from = _player.Position; await Run(1, () => new Intent { Move = Vector3.Right }); Check($"sneaking covers {_player.Position.DistanceTo(from):0.0} m in a second", _player.Position.DistanceTo(from) is > 2.2f and < 2.8f); await Save("sneaking");
        Fresh(0, 5); boar.Yaw = 0; await Once(new Intent { Sneak = true }, 1); Check($"sneaking 5 m in front of it: noticed {boar.Angry}", !boar.Angry && !boar.Wary && _fight.Sneaking);
        await Run(2, () => new Intent { Move = To() }, () => boar.Wary); Check($"nearer than {boar.Position.DistanceTo(_player.Position):0.0} m it hears something", boar.Wary && boar.Position.DistanceTo(_player.Position) is > 3.3f and < 3.9f); await Run(0.15f); await Save("wary");
        await Run(0.6f, () => new Intent { Move = -To() }); Check("a step back in time calms it", !boar.Wary && !boar.Angry && !_fight.InFight);
        await Run(3, () => new Intent { Move = To() }, () => boar.Angry); Check("going on wakes it, and ends the sneaking", boar.Angry && !_fight.Sneaking); await Once(new Intent { Sneak = true }, 0.1f); Check("nobody can sneak in a fight", !_fight.Sneaking);

        // Out of hiding.
        async Task<double> Blow(bool hidden)
        {
            Fresh(0, -30); await Run(0.4f); Fresh(0, -4); if (hidden) await Once(new Intent { Sneak = true }, 0.1f); boar.Yaw = 0;
            if (hidden) await Run(4, () => { boar.Yaw = 0; return new Intent { Move = To() }; }, () => boar.Position.DistanceTo(_player.Position) < 2.5f);
            var before = boar.Foe.Hp; var crits = _criticals; await Run(2, () => new Intent { Attack = true, Move = To() }, () => boar.Foe.Hp < before); var dealt = before - boar.Foe.Hp; await Run(0.05f);
            Check($"a blow {(hidden ? "from behind, sneaking" : "upright")}: {dealt:0.0}, critical {_criticals - crits}", dealt > 0 && _criticals - crits == (hidden ? 1 : 0)); if (hidden) await Save("from-hiding"); return dealt;
        }
        var plain = await Blow(false); var sly = await Blow(true); Check($"from hiding it is {sly / plain:0.00} times as hard", sly / plain is > 1.2 and < 1.85);

        // Dark and light.
        Fresh(0, -30); await Run(0.2f); var noon = _fight.Dim; Hour(23); await Run(0.2f); var night = _fight.Dim; Stand(_world.Shrines[0] + new Vector3(1.5f, 0, 1.5f), 0); await Run(0.2f); var shrine = _fight.Dim; Check($"dim at noon {noon}, at night {night}, by the shrine at night {shrine}", !noon && night && !shrine);
        Fresh(0, 3); boar.Yaw = 0; await Once(new Intent { Sneak = true }, 1.4f); Check("in the dark it doesn't hear a sneaker 3 m in front of it", !boar.Angry && !boar.Wary); await Save("in-the-dark"); Hour(12); await Run(0.4f); Check("in the light it does", boar.Wary || boar.Angry);
        Descend(); await Run(0.3f); var lamps = 0; var dark = 0; for (var x = -10; x <= 10; x += 2) for (var z = 0; z < 60; z += 2) { var at = _dungeon.Landing + new Vector3(x, 0, z); if (_dungeon.Room(at) < 0) continue; if (_dungeon.Dim(at)) dark++; else lamps++; } Check($"under the ruin {dark} of {dark + lamps} places are dim", dark > 0 && lamps > dark);

        GD.Print(bad == 0 ? "All of the moving works." : $"{bad} things went wrong."); return bad == 0 ? 0 : 1;
    }
}
