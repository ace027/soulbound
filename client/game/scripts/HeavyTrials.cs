using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--heavy": holds, charges and lets go heavy attacks with every kind of weapon in the real world, breaks them off in every way there is, and prints what worked. "--heavy-shots=FOLDER" saves pictures.</summary>
public partial class Main
{
    private bool _tryHeavy;
    private string? _heavyShots;

    private async void TryHeavy() { try { Closing.Quit(GetTree(), await PlayHeavy()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlayHeavy()
    {
        var bad = 0; var shots = _heavyShots; var h = _content.Config.Assumed.LiveCombat.Heavy;
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) break; await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); } }
        async Task Once(Intent what, float seconds, Func<bool>? until = null) { var first = true; await Run(seconds, () => { var want = first ? what : new Intent(); first = false; return want; }, until); }
        void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Save(string name)
        {
            if (shots is null) return; Directory.CreateDirectory(shots); RenderingServer.RenderLoopEnabled = true;
            for (var i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(shots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false;
        }
        if (shots is not null) RenderingServer.RenderLoopEnabled = false;
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); await Run(0.3f); var life = _fight.Life; var heard = 0; _player.Charged += () => heard++; var broke = 0; _player.BrokeOff += () => broke++; var refused = new List<SkillUse>(); _player.Refused += refused.Add; var landed = new List<double>(); _player.Struck += (_, d, _) => landed.Add(d);
        var boar = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0); var field = boar.Position; foreach (var c in _creatures) if (c != boar && c.Position.DistanceTo(field) < 40) c.MoveTo(_world.On(field.X + 70, field.Z + 70));
        // The player stands to the south of an awake boar that is hard to kill and doesn't strike for a while.
        async Task Before(float gap = 2.1f, double strikesIn = 20)
        {
            foreach (var c in _creatures) c.Forget(); _fight.Advance(50); life.Hp = LifeEngine.Derive(life).MaxHp; _fight.Effort.Recover(); Stand(field, 0); await Run(0.3f); boar.Reset(); boar.MoveTo(_world.On(field.X, field.Z + gap)); boar.Foe.Hp = 4000; boar.Provoke(); await Run(Beat * 2); boar.Foe.NextAttack = _fight.Time + strikesIn; landed.Clear(); refused.Clear(); heard = broke = 0;
        }
        var held = new Intent { Heavy = true };

        // Its own button, and the attack button kept down.
        await Before(); await Once(held, 1.2f, () => landed.Count > 0); var quick = landed.Sum(); Check($"a tap of the heavy button strikes at once: {quick:0} damage, {heard} bells", quick > 0 && heard == 0);
        await Before(); await Run(0.5f, () => held); Check($"held, it charges: {_fight.HeavyCharge:P0}, and the screen says so: {_hud.Doing}", _fight.HeavyCharge is > 0.3 and < 0.7 && landed.Count == 0 && _hud.Doing == Ui.Word(_content, "heavy.charging")); await Save("charging");
        await Run(1.5f, () => held, () => heard > 0); await Run(0.1f, () => held); Check($"a full charge is heard once and said in words: {_hud.Doing}", heard == 1 && _fight.HeavyCharge >= 1 && _hud.Doing == Ui.Word(_content, "heavy.full")); await Save("full");
        var stamina = _fight.Effort.Stamina; await Run(0.6f, null, () => landed.Count > 0); var full = landed.Sum(); Check($"let go it lands: {full:0} damage against {quick:0}, and takes {stamina - _fight.Effort.Stamina:0} stamina", full > quick * 1.6 && Math.Abs(stamina - _fight.Effort.Stamina - h.Stamina) < 0.01); Check("a full charge staggers the boar or it stands firm", _fight.SwingThrew || _fight.SwingWithstood); await Save("lands");
        await Before(); var steps = new List<int>(); var frames = 0; await Run(1.0f, () => { frames++; if (_fight.CurrentSwing is { } s && (steps.Count == 0 || steps[^1] != (s.Held ? 9 : s.Step))) steps.Add(s.Held ? 9 : s.Step); return new Intent { Attack = frames == 1, Hold = true }; }); Check($"the attack button strikes lightly at once, and kept down it goes over into a heavy one: {string.Join(", ", steps)}", steps.SequenceEqual([0, 9]) && landed.Count == 1);
        await Run(1, null, () => landed.Count > 1); Check($"which lands when it is let go: {string.Join(", ", landed.Select(d => $"{d:0}"))}", landed.Count == 2 && landed[1] > landed[0]);
        await Before(); frames = 0; await Run(1.6f, () => { frames++; return new Intent { Attack = frames % 24 == 1, Hold = frames % 24 is >= 1 and < 8 }; }); Check($"quick clicks stay light: {landed.Count} blows, {_fight.Effort.Stamina:0} stamina", landed.Count >= 3 && _fight.Effort.Stamina >= 100);

        // What ends it.
        await Before(); await Run(0.5f, () => held); await Run(0.2f, () => held with { Guard = true }); Check($"a guard ends it at no cost: {_fight.Effort.Stamina:0} stamina", _fight.Guarding && !_fight.HeavyHeld && landed.Count == 0 && _fight.Effort.Stamina >= 100); await Run(0.3f, () => held); Check("and with the guard down it begins again", _fight.HeavyHeld); _player.LowerHeavy(); await Run(0.5f); Check("lowered, as by a page, it doesn't strike", landed.Count == 0 && !_player.Attacking);
        await Before(); await Run(0.5f, () => held); await Once(new Intent { Dodge = true, Move = Vector3.Left }, 0.7f); Check("so does a dodge", landed.Count == 0 && !_fight.HeavyHeld && _fight.Effort.Stamina >= 100);
        await Before(2.1f, 0.6); var hurt = life.Hp; await Run(2.5f, () => held, () => life.Hp < hurt); Check($"a blow that gets through breaks it, and the screen says so: {broke}", life.Hp < hurt && broke == 1 && landed.Count == 0 && _fight.Effort.Stamina >= 100); await Save("broken");
        await Before(8); var from = _player.Position; await Run(1, () => held with { Move = Vector3.Left, Sprint = true }); var far = _player.Position.DistanceTo(from); await Run(1); await Before(8); from = _player.Position; await Run(1, () => new Intent { Guard = true, Move = Vector3.Left }); var guards = _player.Position.DistanceTo(from); Check($"meanwhile the body only shuffles, as behind a guard: {far:0.0} and {guards:0.0} m in a second", Math.Abs(far - guards) < 0.15f && far < 2); await Run(0.5f);
        await Before(8); await Run(0.4f, () => held); _player.Place(_player.Position + Vector3.Up * 0.01f, 0); await Run(0.3f); Check("being put elsewhere ends it", !_fight.HeavyHeld && landed.Count == 0);

        // Stamina.
        await Before(); var blows = 0; for (var i = 0; i < 4; i++) { boar.Foe.NextAttack = _fight.Time + 20; await Once(held, 1); blows++; } Check($"four in a row tire the body out: {_fight.Effort.Stamina:0} stamina", _fight.Effort.Exhausted || _fight.Effort.Stamina < 10); _fight.Effort.Recover(); while (_fight.Effort.Exert(20)) { } refused.Clear(); await Run(0.5f, () => held); Check($"then it won't begin, and says so once: {string.Join(", ", refused)}", refused.SequenceEqual([SkillUse.OutOfBreath]) && !_fight.HeavyHeld);

        // Every kind of weapon.
        foreach (var kind in _content.Gear.Where(k => k.Value.Slot == "weapon").Select(k => k.Key).Append(""))
        {
            life.Belongings!.Main = kind == "" ? null : new Gear { Kind = kind, Material = kind switch { "bow" or "staff" or "wand" => "oak", "wraps" => "leather", _ => "iron" }, Quality = "standard" }; await Before(_fight.Range > 0 ? 9 : 2.1f); await Once(held, 2.5f, () => boar.Foe.Hp < 4000); var small = 4000 - boar.Foe.Hp; await Run(1); await Before(_fight.Range > 0 ? 9 : 2.1f); heard = 0; await Run(3, () => held, () => heard > 0); if (shots is not null && kind is "bow" or "warhammer") await Save($"full-{kind}"); await Run(2.5f, null, () => boar.Foe.Hp < 4000); var big = 4000 - boar.Foe.Hp;
            Check($"{(kind == "" ? "bare hands" : kind)}: {small:0} and, fully charged, {big:0}, staggered {_fight.SwingThrew}", small > 0 && big > small * 1.6 && (_fight.Range > 0) == !(_fight.SwingThrew || _fight.SwingWithstood)); await Run(1);
        }
        GD.Print(bad == 0 ? "ALL GOOD" : $"{bad} FAILED"); return bad == 0 ? 0 : 1;
    }
}
