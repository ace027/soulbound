using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--actives": uses the techniques of the catalog in the real world and prints what worked. "--active-shots=FOLDER" saves pictures; "--only=ID,ID" for some of them.</summary>
public partial class Main
{
    private bool _tryActives;
    private string? _activeShots;

    private async void TryActives() { try { Closing.Quit(GetTree(), await PlayActives()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlayActives()
    {
        var bad = 0; var skipped = 0; var shots = _activeShots; var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) break; if (shots is null || seconds - t < 0.3f || ++skipped % 12 == 0) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); } }
        async Task Once(Intent what, float seconds, Func<bool>? until = null) { var first = true; await Run(seconds, () => { var want = first ? what : new Intent(); first = false; return want; }, until); }
        void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Save(string name)
        {
            if (shots is null) return; Directory.CreateDirectory(shots); RenderingServer.RenderLoopEnabled = true;
            for (var i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(shots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false;
        }
        bool Tries(string id) => only is null || only.Contains(id);
        if (shots is not null) RenderingServer.RenderLoopEnabled = false;
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); await Run(0.3f); var life = _fight.Life; var own = life.Belongings ??= new Belongings();
        Gear Piece(string kind) => new() { Kind = kind, Material = _content.Gear[kind].MadeOf.Contains("wood") ? "oak" : "iron", Quality = "standard" };
        void Hold(string main, string? off = null) { own.Main = Piece(main); own.Off = off is null ? null : Piece(off); }
        void Keep(string id) { foreach (var x in life.Skills.Keys.Where(x => _content.Skills[x].Category == "active").ToList()) life.Skills.Remove(x); life.BarOrder.Clear(); Teach(life, id); }
        var boars = _creatures.Where(c => c.Kind == Kind.Boar && c.Room < 0).ToList(); boars = [.. boars.OrderBy(b => b.Position.DistanceTo(boars[0].Position)).Take(3)]; var field = boars[0].Position; var also = new List<(Foe Foe, double Damage)>(); _fight.AlsoHit += (foe, _, d, _) => also.Add((foe, d));
        // The player to the south of the field, and boars where the test wants them.
        async Task Before(bool angry, double hp, params Vector3[] at)
        {
            foreach (var c in _creatures) c.Forget(); _fight.Advance(10); _fight.Advance(40); Stand(field, 0); await Run(0.4f);
            foreach (var (b, i) in boars.Select((b, i) => (b, i))) { b.Reset(); b.MoveTo(i < at.Length ? _world.On(field.X + at[i].X, field.Z + at[i].Z) : _world.On(field.X + 60, field.Z + 60 + i * 5)); if (i < at.Length) { if (hp > 0) b.Foe.Hp = hp; if (angry) b.Provoke(); } }
            life.Hp = LifeEngine.Derive(life).MaxHp; _fight.FillWill(); also.Clear(); await Run(Beat * 2); foreach (var b in boars.Take(at.Length)) b.Foe.NextAttack = _fight.Time + 6;
        }
        double Lost(int i) => 4000 - boars[i].Foe.Hp;

        if (Tries("shield_bash"))
        {
            Hold("sword"); Keep("shield_bash"); await Before(true, 4000, new Vector3(0, 0, 1.9f)); await Once(new Intent { Skill = 1 }, 1); Check("Shield Bash does nothing without a shield", Lost(0) == 0);
            Hold("sword", "shield"); await Before(true, 4000, new Vector3(0, 0, 1.9f)); var stunned = 0.0; await Once(new Intent { Skill = 1 }, 1.2f, () => { stunned = Math.Max(stunned, _fight.HelplessFor(boars[0].Foe)); return stunned > 0; }); await Save("shield_bash"); Check($"with one it hurts for {Lost(0):0.0} and stuns for {stunned:0.0} s", Lost(0) > 0 && stunned > 0.8);
        }
        if (Tries("earthshaker"))
        {
            Hold("warhammer"); Keep("earthshaker"); await Before(true, 4000, new(0, 0, 1.9f), new(0.5f, 0, -3.4f), new(0, 0, 20)); await Once(new Intent { Skill = 1 }, 1.4f, () => Lost(0) > 0); await Save("earthshaker"); Check($"Earthshaker hits in front and behind, and not 20 m away: {Lost(0):0}, {Lost(1):0}, {Lost(2):0}", Lost(0) > 0 && Lost(1) > 0 && Lost(2) == 0);
        }
        if (Tries("blade_dance"))
        {
            Hold("sword"); Keep("blade_dance"); await Before(true, 4000, new(0, 0, 1.6f), new(0.3f, 0, -2.2f)); await Once(new Intent { Skill = 1 }, 1.0f, () => also.Count >= 2); await Save("blade_dance"); await Run(0.8f); Check($"Blade Dance hits each of two three times: {also.Count + 1}", also.Count == 5); Check("and they bleed", _fight.Ails(boars[1].Foe).Contains("bleed"));
        }
        if (Tries("rapid_fire"))
        {
            Hold("sword"); Keep("rapid_fire"); await Before(true, 4000, new Vector3(0, 0, 14)); _arrowsSeen = 0; await Once(new Intent { Skill = 1 }, 1); Check("Rapid Fire needs a bow", _arrowsSeen == 0);
            Hold("bow"); await Before(true, 4000, new Vector3(0, 0, 14)); var from = _player.Position; await Once(new Intent { Skill = 1 }, 1.5f, () => _arrowsSeen >= 4); await Save("rapid_fire"); await Run(1.2f); Check($"with one five arrows leave and {also.Count} hit, for {Lost(0):0.0}, and the archer stays: {_player.Position.DistanceTo(from):0.0} m", _arrowsSeen == 5 && also.Count == 5 && _player.Position.DistanceTo(from) < 0.5f);
        }
        if (Tries("assassinate"))
        {
            Hold("sword"); Keep("assassinate"); await Before(true, 4000, new Vector3(0, 0, 1.9f)); await Once(new Intent { Skill = 1 }, 1.2f); Check($"Assassinate in a fight is a strong blow: {Lost(0):0.0}", Lost(0) > 0 && boars[0].Foe.Alive);
            life.LifeLevel = Math.Max(life.LifeLevel, boars[0].Foe.Level); await Before(false, 0, new Vector3(0, 0, 9)); boars[0].Foe.Hp = boars[0].Foe.MaxHp; foreach (var c in _creatures) c.Forget(); _fight.Advance(10); _fight.Advance(40); await Once(new Intent { Sneak = true }, 0.1f); boars[0].Yaw = 0; Stand(boars[0].Position + new Vector3(0, 0, -5), 0); await Run(12, () => { boars[0].Yaw = 0; return new Intent { Move = ((boars[0].Position - _player.Position) with { Y = 0 }).Normalized() }; }, () => _player.Position.DistanceTo(boars[0].Position) < 2.4f || boars[0].Angry);
            Check($"behind a boar that suspects nothing, {_player.Position.DistanceTo(boars[0].Position):0.0} m, sneaking {_fight.Sneaking}, angry {boars[0].Angry}, wary {boars[0].Wary}, in a fight {_fight.InFight}, foes {_fight.Foes.Count}, yaw {boars[0].Yaw:0.0}", _fight.Sneaking && _fight.Unaware(boars[0].Foe)); _fight.FillWill(); await Once(new Intent { Skill = 1 }, 1.2f, () => !boars[0].Foe.Alive); await Save("assassinate"); Check("from there it ends at once", !boars[0].Foe.Alive);
        }
        if (Tries("war_cry"))
        {
            Hold("sword"); Keep("war_cry"); await Before(true, 4000, new(0, 0, 3), new(1, 0, 5), new(0, 0, 16)); var gap = boars[0].Position.DistanceTo(_player.Position); await Once(new Intent { Skill = 1 }, 0.4f); await Save("war_cry"); Check($"those near run, and the one 16 m away doesn't: {_fight.Flees(boars[0].Foe)}, {_fight.Flees(boars[1].Foe)}, {_fight.Flees(boars[2].Foe)}", _fight.Flees(boars[0].Foe) && _fight.Flees(boars[1].Foe) && !_fight.Flees(boars[2].Foe));
            Check($"the screen says how long it lifts the player: {_hud.State}", _hud.State.Contains('8') || _hud.State.Contains('7')); await Run(1.5f); Check($"it ran from {gap:0.0} m to {boars[0].Position.DistanceTo(_player.Position):0.0} m", boars[0].Position.DistanceTo(_player.Position) > gap + 2);
        }
        if (Tries("pin_down"))
        {
            Hold("bow"); Keep("pin_down"); await Before(true, 4000, new Vector3(0, 0, 16)); await Once(new Intent { Skill = 1 }, 2, () => Lost(0) > 0); await Save("pin_down"); var at = boars[0].Position; await Run(1.5f); Check($"Pin Down hurts for {Lost(0):0.0}, and the boar gets {boars[0].Position.DistanceTo(at):0.0} m far in 1.5 s", Lost(0) > 0 && boars[0].Position.DistanceTo(at) < 0.6f); await Run(1.5f); Check("then it comes on", boars[0].Position.DistanceTo(at) > 1);
        }
        if (Tries("throwing"))
        {
            Hold("sword"); Keep("throwing"); own.Goods.Clear(); own.Goods["iron"] = 3; var lay = _piles.Count; await Before(true, 4000, new Vector3(0, 0, 13)); _tossedSeen = 0; await Once(new Intent { Skill = 1 }, 2, () => Lost(0) > 0); await Save("throwing"); await Run(0.2f); var spot = _piles.All.Last().At;
            Check($"Throwing hurts for {Lost(0):0.0}, and the iron lies {spot.DistanceTo(boars[0].Position):0.0} m from the boar", Lost(0) > 0 && _tossedSeen == 1 && own.Goods["iron"] == 2 && _piles.Count == lay + 1 && spot.DistanceTo(boars[0].Position) < 4);
            life.Skills.Remove("throwing"); Check("iron goes on the belt", _fight.PutToThrow("iron") && _fight.AtHand == "iron"); await Before(true, 4000, new Vector3(0, 0, 8)); await Run(0.1f); Check($"the belt says: {_hud.Belt}", _hud.Belt.Contains("throw")); await Once(new Intent { Take = true }, 1.2f, () => Lost(0) > 0); Check($"by hand it hurts for {Lost(0):0.0}", Lost(0) > 0 && own.Goods["iron"] == 1);
            await Before(true, 4000, new Vector3(0, 0, 14)); await Once(new Intent { Take = true }, 0.8f); Check("and goes no farther than 10 m", own.Goods["iron"] == 1); var pile = _piles.All.Last().At; Stand(pile, 0); foreach (var c in _creatures) c.Forget(); foreach (var b in boars) b.MoveTo(_world.On(field.X + 60, field.Z + 60)); _fight.Advance(10); _fight.Advance(40); await Run(0.3f); await Once(new Intent { Use = true }, 0.5f); Check($"what was thrown can be picked up again: {own.Goods.GetValueOrDefault("iron")}", own.Goods.GetValueOrDefault("iron") >= 2); _fight.PutToThrow(null); own.Goods.Clear();
        }
        if (Tries("perfect_parry"))
        {
            Hold("sword"); Keep("perfect_parry"); await Before(true, 4000, new Vector3(0, 0, 1.9f)); boars[0].Foe.NextAttack = 0; await Run(6, () => new Intent { Guard = boars[0].BlowIn is < 0.12f }, () => also.Count > 0); await Save("perfect_parry"); Check($"Perfect Parry sends {Lost(0):0.0} back, and the player lost {LifeEngine.Derive(life).MaxHp - life.Hp:0.0}", also.Count == 1 && Lost(0) > 0 && life.Hp >= LifeEngine.Derive(life).MaxHp - 0.01);
        }
        if (Tries("fortress"))
        {
            Hold("sword", "shield"); Keep("fortress"); await Before(true, 4000, new Vector3(0, 0, 1.9f)); boars[0].Foe.NextAttack = 0; await Once(new Intent { Skill = 1 }, 0.3f); Check("Fortress begins", _fight.Planted); var from = _player.Position; await Run(5, () => new Intent { Move = Vector3.Back, Sprint = true }, () => life.Hp < LifeEngine.Derive(life).MaxHp - 0.5); await Save("fortress"); await Run(0.3f, () => new Intent { Move = Vector3.Back });
            Check($"the feet stay where they are, through a blow of {LifeEngine.Derive(life).MaxHp - life.Hp:0.0}: {_player.Position.DistanceTo(from):0.00} m", _fight.Planted && _player.Position.DistanceTo(from) < 0.35f && life.Hp < LifeEngine.Derive(life).MaxHp); await Once(new Intent { Jump = true }, 0.3f); Check("a jump ends it", _fight.Stance is null && !_player.Grounded || _fight.Stance is null);
        }
        if (Tries("eagle_eye"))
        {
            Hold("bow"); Keep("throwing"); life.Skills.Remove("throwing"); await Before(false, 4000, new Vector3(0, 0, 36)); await Once(new Intent { Attack = true, Aim = Vector3.Back }, 1.6f); Check("a bow doesn't reach 36 m", Lost(0) == 0); Teach(life, "eagle_eye"); await Before(false, 4000, new Vector3(0, 0, 36)); await Run(0.6f, () => new Intent { Guard = true, Aim = Vector3.Back }); Check("the guard button looks closer", _player.Closer && !_fight.Guarding); await Save("eagle_eye");
            await Once(new Intent { Attack = true, Aim = Vector3.Back }, 2.5f, () => Lost(0) > 0); Check($"with Eagle Eye it does: {Lost(0):0.0}", Lost(0) > 0); await Run(1); Check("the boar comes for the archer", boars[0].Angry); var began = _fight.Time; await Run(12, () => { if (boars[0].Angry) Stand(_world.On(boars[0].Position.X, boars[0].Position.Z - 34), 0); return new Intent(); }, () => !boars[0].Angry); Check($"out of reach it gives up after {_fight.Time - began + 1:0} s", _fight.Time - began is > 5 and < 9.5);
            await Before(true, 4000, new Vector3(0, 0, 9)); await Run(4, () => new Intent { Guard = true, Aim = Vector3.Back }, () => _fight.Guarding); Check($"with a foe {boars[0].Position.DistanceTo(_player.Position):0.0} m away the same button guards", _fight.Guarding && !_player.Closer && boars[0].Position.DistanceTo(_player.Position) > 3.5f);
        }
        if (Tries("taunt"))
        {
            Hold("sword"); Keep("taunt"); await Before(true, 4000, new(0, 0, 4), new(0, 0, 14)); await Once(new Intent { Skill = 1 }, 0.4f); await Save("taunt"); Check($"Taunt reaches the boar 4 m away and not the one 14 m away: {_fight.Taunts(boars[0].Foe)}, {_fight.Taunts(boars[1].Foe)}", _fight.Taunts(boars[0].Foe) && !_fight.Taunts(boars[1].Foe));
        }
        foreach (var id in new[] { "shield_bash", "earthshaker", "blade_dance", "rapid_fire", "assassinate", "war_cry", "pin_down", "throwing", "perfect_parry", "fortress", "taunt" }) { var says = Hud.Now(_content, id); Check($"{id}: {says}", !says.Contains('{') && says.Contains("Will")); }
        GD.Print(bad == 0 ? "RESULT the techniques of the catalog: all good" : $"RESULT the techniques of the catalog: {bad} went wrong"); return bad == 0 ? 0 : 1;
    }
}
