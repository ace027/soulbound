using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--casting": uses the magic skills of the catalog in the real world, rests at a calm place, and prints what worked. "--cast-shots=FOLDER" saves pictures; "--only=ID,ID" for some of them.</summary>
public partial class Main
{
    private bool _tryCasting;
    private string? _castShots;

    private async void TryCasting() { try { Closing.Quit(GetTree(), await PlayCasting()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlayCasting()
    {
        var bad = 0; var skipped = 0; var shots = _castShots; var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) break; if (shots is null || seconds - t < 0.3f || ++skipped % 12 == 0) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); } }
        async Task Once(Intent what, float seconds, Func<bool>? until = null) { var first = true; await Run(seconds, () => { var want = first ? what : new Intent(); first = false; return want; }, until); }
        void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Save(string name)
        {
            if (shots is null) return; Directory.CreateDirectory(shots); RenderingServer.RenderLoopEnabled = true;
            for (var i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(shots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false;
        }
        bool Tries(string id) => only is null || only.Contains(id);
        void Hour(double at) => _world.Hold = new SkyNow(at, Weather.Clear, Weather.Clear, 1);
        if (shots is not null) RenderingServer.RenderLoopEnabled = false;
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); await Run(0.3f); var life = _fight.Life; Hour(12);
        void Full() { life.Hp = LifeEngine.Derive(life).MaxHp; life.Motes = _fight.MaxMotes; }
        void Keep(params string[] ids) { foreach (var x in life.Skills.Keys.Where(x => _content.Skills[x].Category == "active" || x == "quick_cast").ToList()) life.Skills.Remove(x); life.BarOrder.Clear(); Teach(life, ids); }
        var boars = _creatures.Where(c => c.Kind == Kind.Boar && c.Room < 0).ToList(); boars = [.. boars.OrderBy(b => b.Position.DistanceTo(boars[0].Position)).Take(3)]; var field = boars[0].Position; var hits = new List<Creature>(); _bolts.Hit += (c, _, _, _) => hits.Add(c);
        async Task Before(bool angry, double hp, params Vector3[] at)
        {
            foreach (var c in _creatures) c.Forget(); _fight.Advance(10); _fight.Advance(40); Stand(field, 0); await Run(0.4f);
            foreach (var (b, i) in boars.Select((b, i) => (b, i))) { b.Reset(); b.MoveTo(i < at.Length ? _world.On(field.X + at[i].X, field.Z + at[i].Z) : _world.On(field.X + 60, field.Z + 60 + i * 5)); if (i < at.Length) { if (hp > 0) b.Foe.Hp = hp; if (angry) b.Provoke(); } }
            Full(); hits.Clear(); await Run(Beat * 2); foreach (var b in boars.Take(at.Length)) b.Foe.NextAttack = _fight.Time + 6;
        }
        double Lost(int i) => 4000 - boars[i].Foe.Hp;

        if (Tries("chain_lightning"))
        {
            Keep("chain_lightning"); await Before(true, 4000, new(0, 0, 9), new(3, 0, 11), new(3, 0, 26)); _chains = 0; await Once(new Intent { Skill = 1, Aim = Vector3.Back }, 3, () => _chains > 0); await Save("chain_lightning"); await Run(0.5f);
            Check($"Chain Lightning strikes one for {Lost(0):0.0}, jumps to the next for {Lost(1):0.0}, and not to one far off: {boars[2].Foe.Hp >= boars[2].Foe.MaxHp}", Lost(0) > 0 && Lost(1) > 0 && Lost(1) < Lost(0) && boars[2].Foe.Hp >= boars[2].Foe.MaxHp && _chains == 1);
        }
        if (Tries("glacial_prison"))
        {
            Keep("glacial_prison"); await Before(true, 4000, new Vector3(0, 0, 8)); await Once(new Intent { Skill = 1, Aim = Vector3.Back }, 3, () => hits.Count > 0); await Save("glacial_prison"); var held = _fight.HelplessFor(boars[0].Foe); var at = boars[0].Position; await Run(1.5f); Check($"Glacial Prison holds a boar for {held:0.0} s and it stays where it is: {boars[0].Position.DistanceTo(at):0.0} m", held > 1.9 && boars[0].Position.DistanceTo(at) < 0.6f);
            await Before(true, 4000, new Vector3(0, 0, 18)); foreach (var b in boars) b.Foe.NextAttack = _fight.Time + 20; await Once(new Intent { Skill = 1, Aim = Vector3.Back }, 0.9f); Check($"it flies no farther than 10 m: {_bolts.Flying} in the air", hits.Count == 0);
        }
        if (Tries("mana_barrier"))
        {
            Keep("mana_barrier"); Teach(life, ["animal_taming", "beast_master"]); if (_fight.Pack.Companions.Count == 0) _fight.Pack.Tame("barrier", _content.Creatures[Kind.Boar.Id], 1, new SavedLuck(1)); await Before(true, 4000, new Vector3(0, 0, 14)); await Run(0.6f); _barriers = 0; await Once(new Intent { Skill = 1 }, 0.3f, () => _barriers > 0); await Save("mana_barrier");
            Check($"Mana Barrier holds {_fight.WardLeft:0.0} back; {_beasts.Count} beast beside the player", _barriers == 1 && _fight.WardLeft > 5 && _beasts.Count > 0); var beast = _beasts[0].Beast; var had = beast.Health; var hurt = _fight.Bitten(boars[0].Foe, beast); Check($"the beast loses {hurt:0.0} of a bite, and {had - beast.Health:0.0} health", had - beast.Health < 1);
            foreach (var b in _fight.Pack.Companions.ToList()) _fight.Release(b); await Run(0.2f);
        }
        if (Tries("wind_walker"))
        {
            Keep("wind_walker"); await Before(false, 4000); var from = _player.Position; await Once(new Intent { Skill = 1, Move = Vector3.Back }, 0.8f); var ground = _player.Position.DistanceTo(from); Check($"Wind Walker crosses {ground:0.0} m on the ground", ground is > 5 and < 9);
            // From a height, over the same field: dash, glide, and a second dash that doesn't come.
            async Task<(float Down, float Far)> Falls(bool dash) { Full(); await Run(1.2f); var top = _world.On(field.X, field.Z) + Vector3.Up * 14; _player.Place(top, 0); _player.Carry(top); await Run(0.05f); var at = _player.Position; var first = true; for (var t = 0f; t < (dash ? 1.7f : 1); t += Beat) { Tick(Beat, new Intent { Skill = dash && (first || t is > 0.8f and < 0.82f) ? 1 : 0, Holds = true, Move = Vector3.Back }); first = false; await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); if (dash && t is > 0.9f and < 0.92f) await Save("wind_walker"); } return (at.Y - _player.Position.Y, ((_player.Position - at) with { Y = 0 }).Length()); }
            var (fell, _) = await Falls(false); _player.Place(field, 0); var motes = life.Motes; var (glid, far) = await Falls(true); Check($"from 14 m up: {fell:0.0} m down without it, {glid:0.0} m down and {far:0.0} m ahead with it, for {_fight.MaxMotes - life.Motes:0.0} motes", glid < 6 && fell > 9 && far is > 8 and < 16); _player.Place(field, 0); Full(); await Run(0.5f); Check("and back on the ground", _player.Grounded && !_player.Down);
        }
        if (Tries("shadow_step"))
        {
            Keep("shadow_step"); await Before(false, 4000); Full(); await Run(0.2f); Check("no mark by day", _fight.ShadowAt is null); await Once(new Intent { Skill = 1 }, 0.3f); Check("and no step", _shadowSteps == 0);
            Hour(23); await Run(0.6f); _camera.Yaw = 0; _camera.Pitch = -0.12f; await Run(0.4f); var seen = _fight.ShadowAt; Check($"at night a mark {(seen is { } s ? new Vector3((float)s.X, (float)s.Y, (float)s.Z).DistanceTo(_player.Position) : -1):0.0} m away", seen is not null && _shade!.Visible); await Save("shadow_step_mark");
            var from = _player.Position; var had = life.Motes; await Once(new Intent { Skill = 1 }, 0.1f); await Save("shadow_step"); var went = _player.Position.DistanceTo(from); Check($"the step leads {went:0.0} m for {had - life.Motes:0.0} motes, to where the mark was", went is > 5 and < 10.3f && seen is { } g && new Vector2((float)g.X - _player.Position.X, (float)g.Z - _player.Position.Z).Length() < 0.6f);
            from = _player.Position; await Run(0.4f); await Once(new Intent { Skill = 1 }, 0.3f); Check("not again at once", _player.Position.DistanceTo(from) < 0.5f); await Run(3); Full(); await Run(0.3f); await Once(new Intent { Skill = 1 }, 0.3f); Check("but after three seconds", _player.Position.DistanceTo(from) > 1.5f); Hour(12);
        }
        if (Tries("quick_cast"))
        {
            async Task<float> Walks() { await Before(true, 4000, new Vector3(0, 0, 14)); var from = _player.Position; var first = true; var far = 0f; await Run(3, () => { var want = new Intent { Skill = first ? 1 : 0, Aim = Vector3.Back, Move = Vector3.Right, Sprint = true }; first = false; if (_fight.Casting) far = _player.Position.DistanceTo(from); return want; }, () => _bolts.Flying > 0); if (far < 0.2f) GD.Print($"      hp {life.Hp:0}, down {_player.Down}, at {_player.Position} from {from}, grounded {_player.Grounded}, motes {life.Motes:0.0}, bar {string.Join(",", _fight.SkillBar)}, fight {_fight.InFight}, time {_fight.Time:0.0}, change {_change is not null}, map {_map is not null}"); return far; }
            Keep("ember_bolt"); var slow = await Walks(); Teach(life, "quick_cast"); var quick = await Walks(); await Save("quick_cast"); Check($"while an Ember Bolt takes shape the feet go {slow:0.0} m, and {quick:0.0} m with Quick Cast", quick > slow * 1.8f && quick < slow * 4);
        }
        if (Tries("rest"))
        {
            Keep("ember_bolt"); await Before(false, 4000); var shrine = _world.Shrines[0]; Stand(shrine + new Vector3(1, 0, 2.2f), 0); await Run(0.3f); foreach (var c in _creatures) c.Forget(); _fight.Advance(40); await Run(0.1f); Check($"a wayshrine is a calm place: peace {_fight.AtPeace}, riding {_fight.Riding}, guard {_fight.Guarding}, hands {_fight.Taking} {_fight.Handling} {_fight.CurrentTechnique} {_fight.CurrentSwing}", _fight.CalmPlace && _fight.Shrine == LiveCombat.Wayshrine && _fight.MayRest); life.Hp = 5; life.Motes = 1; life.Counters.Remove("meditations"); life.Counters.Remove("shrines_meditated"); var began = life.Motes; await Run(2); var slow = life.Motes - began;
            if (_world.Wide is not null) { OpenShrine(LiveCombat.Wayshrine); for (var i = 0; i < 200 && _map is null; i++) { await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); OpenShrine(LiveCombat.Wayshrine); } await Save("rest_page"); Check("the shrine's page offers a rest", _map?.RestHere is not null); _map?.RestHere?.EmitSignal(BaseButton.SignalName.Pressed); }
            else SitDown();
            Check("the player rests", _fight.Resting() && _map is null); began = life.Motes; await Run(2); await Save("rest"); Check($"motes come back faster: {slow:0.00} in two seconds before, {life.Motes - began:0.00} now", life.Motes - began > slow * 1.6); await Run(0.1f, () => new Intent { Move = Vector3.Back }); Check("a step ends it, and it didn't count", !_fight.Resting() && life.Counter("meditations") == 0);
            await Run(0.4f); SitDown(); await Run(20.3f); Check($"twenty seconds count: \"{_hud.Noticed}\", {life.Counter("meditations"):0} and {life.Counter("shrines_meditated"):0} at a shrine", life.Counter(LiveCounters.CalmRests) == 1 && life.Counter("shrines_meditated") == 1); _fight.StopResting(); await Run(0.2f); SitDown(); await Run(20.3f); Check($"the same place not twice a day: \"{_hud.Noticed}\", though a form counts it: {life.Counter("meditations"):0}", life.Counter(LiveCounters.CalmRests) == 1 && life.Counter("meditations") == 2 && life.Counter("shrines_meditated") == 1); _fight.StopResting();
            await Before(false, 4000); await Run(2); Check("the open field is no calm place", !_fight.CalmPlace && !_fight.MayRest);
            if (_fight.CanBuild)
            {
                life.Belongings!.Goods["oak"] = 1; _buildAt = _player.Position; var camp = _player.Position + new Vector3(4, 0, 0); var use = _fight.Pitch(new(camp.X, camp.Z), 0); await Run(5.3f); await Run(2); Check($"but the fire of a camp makes it one ({use}, {_fight.RestTimes} times, peace {_fight.AtPeace}, stands {_fight.Camp is not null}): \"{_hud.Offered}\"", _fight.MayRest && _hud.Offered == Ui.Word(_content, "rest.key"));
                await Once(new Intent { Use = true }, 0.2f); Check("and the key sits the player down", _fight.Resting()); await Save("rest_camp"); _fight.StopResting();
            }
        }
        if (Tries("weaving")) { Keep("ember_bolt"); Teach(life, "elemental_affinity"); foreach (var c in _creatures) c.Forget(); _fight.Advance(60); OpenWeaving(); await Save("weaving"); Check("the Weaving page opens", _weaving is not null); if (_weaving is not null) Check($"no words spill: {string.Join(", ", Ui.Spilling(_weaving))}", Ui.Spilling(_weaving).Count == 0); _weaving?.Close(); }
        foreach (var id in new[] { "spell_focus", "mana_recovery", "meditation", "quick_cast", "mana_well", "elemental_affinity", "glacial_prison", "chain_lightning", "wind_walker", "mana_barrier", "shadow_step" }) { var says = Hud.Now(_content, id); Check($"{id}: {says}", !says.Contains('{') && says.Length > 20); }
        GD.Print(bad == 0 ? "RESULT the magic skills of the catalog: all good" : $"RESULT the magic skills of the catalog: {bad} went wrong"); return bad == 0 ? 0 : 1;
    }
}
