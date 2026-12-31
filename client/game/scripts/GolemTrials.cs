using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--golem-work": makes Golem Craft out of two skills, builds a golem at the forge, fights beside it, looks after it, rides one, saves and comes back, and prints what worked. "--golem-shots=FOLDER" saves pictures of it; "--only=NAME,NAME" for some of them.</summary>
public partial class Main
{
    private bool _tryGolems;
    private string? _golemShots;

    private async void TryGolems() { try { Closing.Quit(GetTree(), await PlayGolems()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlayGolems()
    {
        var bad = 0; var skipped = 0; var shots = _golemShots; var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) break; if (shots is null || seconds - t < 0.3f || ++skipped % 12 == 0) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); } }
        async Task Once(Intent want) { await Run(Beat, () => want); await Run(0.1f); }
        void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Save(string name)
        {
            if (shots is null || only is not null && !only.Contains(name)) return;
            Directory.CreateDirectory(shots); GetViewport().Disable3D = _skills is not null || _craft is not null; RenderingServer.RenderLoopEnabled = true;
            for (var i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(shots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false; GetViewport().Disable3D = false;
        }
        static void Press(Button b) { if (b.Disabled) throw new InvalidOperationException($"can't be pressed: {b.Text}"); b.EmitSignal(BaseButton.SignalName.Pressed); }
        bool Fits(Node page, params Button[] all) { var screen = GetViewport().GetVisibleRect(); return all.All(b => screen.Encloses(b.GetGlobalRect())) && Ui.Spilling(page).Count == 0; }
        async Task Tend(string id) { if (_tending is null) await Once(new Intent { Beasts = true }); await Run(0.1f); Press(_tending!.Choices[id]); await Run(0.1f); }
        if (shots is not null) RenderingServer.RenderLoopEnabled = false;
        _chance = new SavedLuck(3); BeginLife(Holding(null)); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); await Run(0.3f); var life = _fight.Life; var own = life.Belongings!; _world.Hold = new SkyNow(12, Weather.Clear, Weather.Clear, 1); int Has(string id) => own.Goods.GetValueOrDefault(id);
        void Calm() { foreach (var c in _creatures) c.Forget(); _fight.Advance(10); _fight.Advance(40); life.Hp = LifeEngine.Derive(life).MaxHp; }
        void At(string station) { var at = _stations.All.First(s => s.Id == station); Stand(at.At + at.Look.GlobalBasis.Z.Normalized() * 1.6f, 0); }
        async Task<Golem?> Build(string recipe) { Calm(); At(_content.Recipes[recipe].Station); await Run(0.3f); var had = life.GolemRecord.All.Count; var use = _fight.StartWork(recipe); if (use is not WorkUse.Ready) { GD.Print($"{recipe}: {use}"); return null; } FindStation(); _fight.Advance(_content.Recipes[recipe].Minutes * 60 - 1); await Run(2); return life.GolemRecord.All.Count > had ? life.GolemRecord.All[^1] : null; }

        // Without the skill no recipe is there. Two skills become it, and only after the player said yes twice.
        foreach (var (id, n) in new[] { ("iron", 60), ("oak", 60), ("crystal", 9), ("shard", 9), ("repair_kit", 9) }) own.Goods[id] = n; await Once(new Intent { Beasts = true }); Check($"nobody to look after yet", _tending is null);
        life.Skills["smithing"] = new SkillState { Id = "smithing", Level = 12, LastUsedMinute = life.ClockMinutes }; life.Skills["enchanting"] = new SkillState { Id = "enchanting", LastUsedMinute = life.ClockMinutes }; Calm(); At(Crafting.Forge); await Run(0.3f); OpenCraft(StationHere(Crafting.Forge)); Check("without Golem Craft the forge says nothing of golems", !_craft!.Open.Any(o => Golems.Makes(o.What))); CloseCraft();
        OpenSkills(); var fuse = _skills!.Open["fuse:golem_craft"]; Press(fuse); Check($"the Skills page says what two of them could do: {_skills.Told}", _skills.Told.Contains("Smithing") && _skills.Told.Contains("Enchanting") && _skills.Told.Contains("can't learn them again") && !_skills.Told.Contains("Golem")); await Run(0.4f); await Save("fusion");
        _skills.Close(); await Run(0.2f); var first = _soul.Codex.Add("golem_craft"); OpenSkills(); fuse = _skills!.Open["fuse:golem_craft"]; Press(fuse); Check($"a soul that has found it before reads its name: {_skills.Told}", first && _skills.Told.Contains(_content.Name("skill", "golem_craft"))); _skills.Close(); await Run(0.2f); _soul.Codex.Remove("golem_craft"); OpenSkills(); fuse = _skills!.Open["fuse:golem_craft"]; Press(fuse);
        Check("every button is on the screen, and no words spill", Fits(_skills, [fuse, _skills.Rest, _skills.Back])); Press(_skills.Rest); Check($"once is not enough: {_skills.Rest.Text}", life.Skills.ContainsKey("smithing")); await Save("fusion-sure"); Press(_skills.Rest); Check("twice is", !life.Skills.ContainsKey("smithing") && !life.Skills.ContainsKey("enchanting") && life.Skills.ContainsKey("golem_craft") && !_skills.Open.ContainsKey("fuse:golem_craft")); _skills.Close(); await Run(0.2f);

        // The work at the forge.
        OpenCraft(StationHere(Crafting.Forge)); var one = _craft!.Open.Find(o => o.What.Id == "golem:iron"); Check("now the forge has them", one.On is not null); if (one.On is null) return 1; Press(one.On); await Run(0.4f); await Save("forge"); Check($"it says what comes of it: {_craft.Parts} || {_craft.Ways} || {_craft.Rank.Replace("\n", " | ")}", _craft.Actions.ContainsKey("one") && _craft.Ways.Contains("health") && !_craft.Actions.ContainsKey("all") && Fits(_craft, [.. _craft.Actions.Values])); CloseCraft();
        var g = await Build("golem:iron"); Check($"an hour of play later it stands: {_hud.Finds.LastOrDefault()}", g is not null && _beasts.Count == 1 && Has("iron") == 60 - _content.Recipes["golem:iron"].Takes[0].Count); if (g is null) return 1; await Save("stands");
        OpenCraft(StationHere(Crafting.Forge)); Press(_craft!.Open.Find(o => o.What.Id == "golem:iron").On); await Run(0.2f); Check($"there is no room for another: {_craft.Told}", _craft.Actions.Count == 0 && _craft.Told.Contains("place") && Fits(_craft)); await Save("no-room"); CloseCraft();

        // It walks along, strikes, and is struck.
        var mine = _beasts[0]; var boar = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0); var field = boar.Position; Stand(field + new Vector3(0, 0, -12), 0); await Run(1.5f); await Run(4, () => new Intent { Move = Vector3.Left }); await Run(3); Check($"it follows: {mine.Position.DistanceTo(_player.Position):0.0} m away", mine.Position.DistanceTo(_player.Position) < 6); await Save("follows");
        foreach (var c in _creatures) if (c != boar && c.Room < 0 && c.Position.DistanceTo(_player.Position) < 80) c.MoveTo(c.Position + new Vector3(180, 0, 0)); boar.Reset(); boar.MoveTo(_world.On(_player.Position.X, _player.Position.Z + 7)); boar.Foe.Hp = 4000; boar.Provoke(); await Run(14, () => { life.Hp = LifeEngine.Derive(life).MaxHp; return new Intent { Guard = true }; }); Check($"it strikes what fights the player: {4000 - boar.Foe.Hp:0}", boar.Foe.Hp < 3990); await Save("fights");
        Calm(); while (g.Health < 0.9) if (_fight.Mend(g) is not GolemUse.Ready) break; own.Goods["repair_kit"] = 9; _fight.Pack.Hurt(g, _fight.Pack.Golems.MaxHp(g) * 0.5); Stand(field + new Vector3(0, 0, -30), 0); await Run(1); mine = _beasts[0]; var was = g.Health; await Run(20); Check($"rest doesn't mend it: {g.Health:P0}", Math.Abs(g.Health - was) < 1e-9);
        await Tend("mend.0"); Check($"a kit does: {g.Health:P0}", g.Health > was && _tending is not null); await Save("page"); Check("every button is on the screen there, and no words spill", Fits(_tending!, [.. _tending!.Choices.Values])); _tending!.Close(); life.PlayMinutes += 30; await Run(0.2f); var fuel = g.Fuel; await Tend("feed.0"); Check($"and a Mana Shard fuels it: {fuel:0} to {g.Fuel:0} minutes", g.Fuel > fuel + 25); _tending?.Close();
        life.PlayMinutes += 50; await Run(0.5f); Check("without fuel it waits", !_fight.Pack.Fights(g) && g.Fuel <= 0); await Save("empty"); await Tend("feed.0"); _tending?.Close(); await Run(0.2f); Check("with a shard it goes on", _fight.Pack.Fights(g));

        // Broken, and dark.
        _fight.Pack.Hurt(g, 1e9); await Run(0.5f); Check("it can break", !mine.Stands); await Save("broken"); await Tend("mend.0"); Check("a kit puts it together again", mine.Stands && !g.Down); _tending?.Close(); _fight.Pack.Hurt(g, 1e9); life.PlayMinutes += _content.Golems.DarkAfterMinutes + 1; await Run(0.5f); Check("left broken, its core goes dark and it lies where it was", g.Dark && _beasts.Count == 0); await Once(new Intent { Beasts = true }); await Save("dark"); await Tend("relight.0"); _tending?.Close(); await Run(0.3f); Check("a new Crystal lights it", !g.Dark && _beasts.Count == 1);

        // One to ride on.
        var mount = await Build("golem_mount:iron"); Check("one to ride on is built too, and doesn't walk along", mount is { Mount: true } && _beasts.Count == 1); if (mount is null) return 1; Calm(); Stand(field + new Vector3(0, 0, -30), 0); await Run(0.5f); await Once(new Intent { Ride = true }); await Run(5, until: () => _fight.Riding); await Run(1.5f, () => new Intent { Move = Vector3.Left }); Check($"it carries the player at {_player.Speed:0.0} m/s", _fight.Riding && _player.Speed > 8); await Save("rides");
        var kept = Now(); var before = Told(); var age = _world.Age; var bytes = kept.Write(_content); _away = 0; PickUpFrom(SavedGame.Read(_content, bytes)); for (var i = 0; i < 8; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        for (var i = 0; i < 8 && _resuming is not null; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); _world.Age = age; Check("a saved game comes back exactly, on its back and with the other", _resuming is null && Told() == before && _fight.Riding && _beasts.Count == 1); life = _fight.Life; own = life.Belongings!; await Run(0.5f); Check("and goes on", _steed is not null && _fight.Riding);
        await Once(new Intent { Ride = true }); await Run(4); Descend(); await Run(1); Check("the other comes along underground", _beasts.Count == 1 && Dungeon.Under(_beasts[0].Position) && _beasts[0].Position.DistanceTo(_player.Position) < 8); Surface(_dungeon.Door + new Vector3(0, 0, 3), 0); await Run(0.5f);

        Calm(); Stand(field + new Vector3(0, 0, -30), 0); await Run(1); await Tend("release.0"); Check("taking one apart is asked twice", life.GolemRecord.All.Count == 2); await Save("apart"); await Tend("release.0"); _tending?.Close(); await Run(0.2f); Check("then it is gone", life.GolemRecord.All.Count == 1 && _beasts.Count == 0);
        GD.Print(bad == 0 ? "Golems work as they should." : $"{bad} things went wrong."); return bad == 0 ? 0 : 1;
    }
}
