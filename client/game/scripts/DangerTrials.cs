using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--dangers": lets the Sunfields' hazards come in the real world, steps out of one and stands in the next, and prints what worked. "--dangers-shots=FOLDER" saves pictures of it.</summary>
public partial class Main
{
    private bool _tryDangers;
    private string? _dangerShots;

    private async void TryDangers() { try { Closing.Quit(GetTree(), await PlayDangers()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlayDangers()
    {
        var bad = 0; var shots = _dangerShots; void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) break; await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); } }
        async Task Save(string name)
        {
            if (shots is null || OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',') is { } only && !only.Contains(name)) return;
            Directory.CreateDirectory(shots); RenderingServer.RenderLoopEnabled = true; for (var i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(shots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false;
        }
        if (shots is not null) RenderingServer.RenderLoopEnabled = false;
        double Full() => LifeEngine.Derive(_fight.Life).MaxHp; var land = _fight.Dangers!; var outside = new Surroundings("sunfields", 1);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); _world.Hold = new SkyNow(12, Weather.Clear, Weather.Clear, 1); await Run(0.3f);
        var boar = _creatures.Find(c => c.Kind == Kind.Boar && c.Room < 0)!; var field = boar.Position; foreach (var c in _creatures) if (c.Room < 0 && c.Position.DistanceTo(field) < 60) c.MoveTo(c.Position + new Vector3(150, 0, 0));
        void Fresh() { _fight.Life.LingeringDamage = 0; _fight.Advance(20); _fight.Life.Hp = Full(); _player.Place(field with { Y = _world.Height(field.X, field.Z) }, 0); }
        // The land only sends one every fifty hours, so let many hours pass at once until it is the one that is wanted.
        void Comes(string id) { Fresh(); for (var i = 0; i < 500 && land.Coming?.Id != id; i++) { land.Clear(); land.Advance(1e7, outside); } }

        Comes("lightning_strike"); await Run(1); Check($"lightning marks a spot: {_hud.Land}", _spot.Visible && _spot.Reaches(_player.Position)); await Save("lightning-marked");
        await Run(3, () => new Intent { Move = Vector3.Left }, () => land.Coming is null); Check("leaving it is enough", land.Coming is null && _fight.Life.Hp >= Full() && !_fight.Lingers); await Save("lightning-missed");
        Comes("lightning_strike"); await Run(4, until: () => land.Coming is null); var took = 1 - _fight.Life.Hp / Full(); Check($"standing in it takes {took:P0}: {_hud.Land}", Math.Abs(took - 0.1) < 0.005 && _fight.Lingers); await Save("lightning-hit");
        await Run(12); Check("and nobody can rest it off", 1 - _fight.Life.Hp / Full() > 0.095); _fight.Advance(19 * 60 + 55); land.Clear(); await Run(0.1f); Check($"after twenty minutes it hurts again: {1 - _fight.Life.Hp / Full():P0}", Math.Abs(1 - _fight.Life.Hp / Full() - 0.2) < 0.005);
        _player.Place(_world.On(Land.Town.X + 1.5f, Land.Town.Y + 11), 0); await Run(0.2f); Check($"the town ends it: {_fight.Sheltered}, {_hud.Land}", !_fight.Lingers && _hud.Land == ""); await Run(14); Check("and there the body rests", _fight.Life.Hp > Full() * 0.8);

        Fresh(); await Run(1.2f); Comes("heat"); await Run(6); Check($"heat creeps in: {_hud.Land}", land.Coming is { Sudden: false } && !_spot.Visible); await Save("heat");   // where the player is, the game asks only now and then
        boar.Reset(); boar.MoveTo(_player.Position + new Vector3(0, 0, 3)); boar.Provoke(); _fight.Engage(boar.Foe); await Run(0.2f); var left = land.SecondsLeft; await Run(4, () => { _fight.Life.Hp = Full(); return new Intent { Guard = true }; });
        Check($"a fight holds it back: {_hud.Land}", land.Waiting && land.SecondsLeft == left); await Save("heat-waits"); boar.Forget(); boar.MoveTo(field + new Vector3(150, 0, 0));
        await Run(20, until: () => !_fight.InFight); await Run(0.1f); Check($"then it goes on: {_hud.Land}", !land.Waiting && land.SecondsLeft < left);
        _player.Place(_world.On(Land.Town.X + 1.5f, Land.Town.Y + 11), 0); await Run(0.1f); Check("the town stops it in time", land.Coming is null && !_fight.Lingers && _fight.Life.Hp > Full() * 0.5);
        Fresh(); await Run(1.2f); Comes("heat"); await Run(31, () => new Intent { Move = new Vector3(Mathf.Sin((float)_fight.Time), 0, Mathf.Cos((float)_fight.Time)) }, () => land.Coming is null); took = 1 - _fight.Life.Hp / Full(); Check($"nobody sidesteps the heat: {took:P0}", Math.Abs(took - 0.1) < 0.005);

        Comes("lightning_strike"); _fight.Life.Hp = Full() * 0.01; await Run(4, until: () => _fallen is not null); Check("a hazard can end a life", _fight.Fallen && _fallen is not null && _fight.KilledBy is null && _fight.EndedBy == "lightning_strike" && land.Coming is null); _fight.Revive(); Rescue(); await Run(0.2f); Check("a revival ends what lingers", !_fight.Lingers);
        _fight.Life.LingeringDamage = 1; Fresh(); _fight.Life.LingeringDamage = 1; await Run(0.2f); var field2 = _fight.Lingers; Stand(_world.Shrines[0] + new Vector3(1.5f, 0, 3), 0); await Run(0.2f); Check("the old wayshrine ends it too", field2 && !_fight.Lingers);
        await Run(0.2f); Descend(); await Run(1); land.Clear(); land.Advance(1e7, outside with { Safe = true }); await Run(3); Check("nothing comes underground", land.Coming is null);

        // The test start that brings one soon.
        Surface(_world.On(field.X, field.Z), 0); await Run(0.2f); foreach (var id in new[] { "lightning", "heat" }) { Fresh(); land.Clear(); _bring = id; await Run(BringEvery + 1, until: () => land.Coming is not null); Check($"--danger={id} brings {land.Coming?.Id}", land.Coming?.Id.StartsWith(id) == true); }
        _bring = null; land.Clear();

        // Closing the game while one is on its way, and coming back.
        _chance = new SavedLuck(3); BeginLife(Holding(null)); land = _fight.Dangers!; await Run(0.3f); foreach (var c in _creatures) if (c.Room < 0 && c.Position.DistanceTo(field) < 60) c.MoveTo(c.Position + new Vector3(150, 0, 0));
        foreach (var id in new[] { "lightning_strike", "heat" })
        {
            Comes(id); await Run(id == "heat" ? 10 : 1.5f); var (before, secs, age) = (Told(), land.SecondsLeft, _world.Age); var bytes = Now().Write(_content); _away = 0; PickUpFrom(SavedGame.Read(_content, bytes));
            for (var i = 0; i < 30 && _resuming is not null; i++) { await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
            land = _fight.Dangers!; _world.Age = age; Check($"closed and opened again, {id} is still {land.SecondsLeft:0.0} s away", _resuming is null && Told() == before && land.Coming?.Id == id && land.SecondsLeft == secs && _spot.Visible == (id != "heat") && (id == "heat" || _spot.Reaches(_player.Position))); if (id != "heat") await Save("lightning-again");
            await Run((float)secs - 0.2f); var waits = land.Coming is not null && _fight.Life.Hp >= Full(); await Run(0.5f); took = 1 - _fight.Life.Hp / Full(); Check($"and it comes when it would have: {took:P0}", waits && Math.Abs(took - 0.1) < 0.005 && _fight.Lingers);
        }
        GD.Print(bad == 0 ? "Everything worked." : $"{bad} failed."); return bad == 0 ? 0 : 1;
    }
}
