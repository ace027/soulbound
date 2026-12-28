using System;
using System.IO;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--skill-shots=FOLDER": pictures of each skill at its telling moments, of the bar, and of the card when one is earned. Needs "--fixed-fps 60"; "--only=2-land" picks some.</summary>
public partial class Main
{
    private async void TakeSkillShots()
    {
        Directory.CreateDirectory(_skillShots!); var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        async System.Threading.Tasks.Task Run(float seconds, Intent want = default) { for (var t = 0f; t < seconds - 1e-4f; t += 1 / 60f) { Tick(1 / 60f, want); want.Skill = 0; await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); } }
        async System.Threading.Tasks.Task Save(string name)
        {
            if (only is not null && !only.Contains(name)) return;
            RenderingServer.RenderLoopEnabled = true; Engine.TimeScale = 0; for (var i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_skillShots!, name + ".png")); Engine.TimeScale = 1; RenderingServer.RenderLoopEnabled = false;
        }
        var pack = _creatures.Where(c => c.Kind == Kind.Raider && c.Room < 0).Append(_creatures[1]).ToList(); var boar = _creatures[1];
        async System.Threading.Tasks.Task Face(Creature foe, Vector3 from)
        {
            foreach (var c in pack) c.Forget();
            await Run(0.2f); _fight.Advance(30); _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp;
            Stand(foe.Position + from, Mathf.Atan2(-from.X, -from.Z)); _camera.Yaw = Mathf.Atan2(-from.X, -from.Z) + 0.6f; _camera.Snap(_player.Position); foe.Provoke(); _fight.FillWill();
        }
        RenderingServer.RenderLoopEnabled = false; await Run(0.5f);
        bool Wants(params string[] names) => only is null || names.Any(only.Contains);
        if (Wants("1-charge", "2-fall", "3-land", "4-staggered"))
        {
            await Face(boar, new Vector3(0, 0, -3.4f)); await Run(0.3f);
            await Run(0.36f, new Intent { Skill = _fight.SkillBar.ToList().IndexOf("power_strike") + 1 }); await Save("1-charge"); await Run(0.12f); await Save("2-fall"); await Run(0.14f); await Save("3-land"); await Run(0.35f); await Save("4-staggered");
        }
        if (only?.Contains("door") == true)
        {
            Stand(_dungeon.Door + new Vector3(0, 0, 1.6f).Rotated(Vector3.Up, _dungeon.DoorYaw), _dungeon.DoorYaw + Mathf.Pi); await Run(0.3f); await Save("door");
        }
        if (Wants("nearly"))
        {
            foreach (var (deed, by) in new[] { (Counters.DamageTaken, 430), (Counters.NearDeathFights, 14), (Counters.Ambushes, 6) }) _fight.Life.Counters[deed] = by;
            _hud.Crystals(2); await Face(boar, new Vector3(0, 0, -3.4f)); await Run(0.6f); await Save("nearly"); foreach (var deed in new[] { Counters.DamageTaken, Counters.NearDeathFights, Counters.Ambushes }) _fight.Life.Counters[deed] = 0;
        }
        if (Wants("5-cry", "6-shaken"))
        {
            var first = pack[0]; await Face(first, new Vector3(0, 0, -3.2f)); foreach (var c in pack.Take(3)) c.Provoke(); await Run(0.7f); _fight.FillWill();
            await Run(0.14f, new Intent { Skill = _fight.SkillBar.ToList().IndexOf("battle_cry") + 1 }); await Save("5-cry"); await Run(0.25f); await Save("6-shaken");
        }
        _hud.Earned("power_strike"); _hud.Earned("battle_cry"); foreach (var c in pack) c.Forget(); _fight.Advance(10); Stand(_world.Shrines[0] + new Vector3(1, 0, 8.6f), 0.1f); for (var i = 0; i < 9; i++) _hud.Refresh(1, _fight, null); await Run(0.6f); await Save("7-card");
        Closing.Quit(GetTree());
    }
}
