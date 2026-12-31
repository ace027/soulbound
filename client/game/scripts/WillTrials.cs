using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--will": builds techniques on their page, uses every form in the real world, and tries stances, a Surge, imbuing, pressure and cutting a spell. It prints what worked. "--will-shots=FOLDER" saves pictures; "--only=NAME,NAME" for some of them.</summary>
public partial class Main
{
    private bool _tryWill;
    private string? _willShots;

    private async void TryWill() { try { Closing.Quit(GetTree(), await PlayWill()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlayWill()
    {
        var bad = 0; var skipped = 0; var shots = _willShots; var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) break; if (shots is null || seconds - t < 0.3f || ++skipped % 12 == 0) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); } }
        async Task Once(Intent what, float seconds, Func<bool>? until = null) { var first = true; await Run(seconds, () => { var want = first ? what : new Intent(); first = false; return want; }, until); }
        void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); if (shots is not null) GD.Print($"loop {RenderingServer.RenderLoopEnabled} frames {Engine.GetFramesDrawn()} {Engine.GetPhysicsFrames()}"); }
        async Task Save(string name)
        {
            if (shots is null || only is not null && !only.Contains(name)) return;
            Directory.CreateDirectory(shots); GetViewport().Disable3D = _skills is not null || _techniques is not null || _weaving is not null; RenderingServer.RenderLoopEnabled = true;
            for (var i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(shots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false; GetViewport().Disable3D = false;
        }
        static void Press(Button b) => b.EmitSignal(BaseButton.SignalName.Pressed);
        bool Fits(Node page, params Button[] all) { var screen = GetViewport().GetVisibleRect(); return all.All(b => screen.Encloses(b.GetGlobalRect())) && Ui.Spilling(page).Count == 0; }
        static string Id(string form, params string[] intents) => new WillTechnique { Form = form, Intents = intents }.Id;
        if (shots is not null) RenderingServer.RenderLoopEnabled = false;
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); await Run(0.3f); var life = _fight.Life; int Slot(string id) => _fight.SkillBar.ToList().IndexOf(id) + 1;
        string[] catalog = ["power_strike", "counterblow", "backstab", "feint", "battle_cry", "tactical_retreat", "parry", "unarmed_mastery", "berserker", "adrenaline"];
        void Calm() { foreach (var c in _creatures) c.Forget(); _fight.Advance(10); _fight.Advance(40); life.Hp = LifeEngine.Derive(life).MaxHp; }
        // Will rank n, by mastering as many skills as it takes.
        void Rank(int n) { foreach (var id in life.Skills.Keys.Where(id => _content.Skills[id].System == "will").ToList()) life.Skills[id].Level = 1; foreach (var id in catalog) { if (_fight.Arts.Rank >= n) break; Teach(life, [id]); life.Skills[id].Points = 1e6; while (life.Skills[id].Level < 10 && _fight.Arts.Rank < n) life.Skills[id].Level++; } }
        void Keep(params string[] ids) { foreach (var id in life.Skills.Keys.Where(WillTechnique.IsBuilt).ToList()) life.Skills.Remove(id); life.BarOrder.Clear(); Teach(life, ids); life.BarOrder.AddRange(ids); }
        var boars = _creatures.Where(c => c.Kind == Kind.Boar && c.Room < 0).ToList(); boars = [.. boars.OrderBy(b => b.Position.DistanceTo(boars[0].Position)).Take(3)];   // near each other, or one would walk home
        var field = boars[0].Position; var log = new List<(Foe Foe, double Damage, double Threw)>(); _fight.AlsoHit += (foe, _, d, threw) => log.Add((foe, d, threw));
        // The player to the south of the field, and boars where the test wants them, awake and hard to kill.
        async Task Before(params Vector3[] at)
        {
            Calm(); Stand(field, 0); await Run(0.4f); foreach (var (b, i) in boars.Select((b, i) => (b, i))) { b.Reset(); b.MoveTo(i < at.Length ? _world.On(field.X + at[i].X, field.Z + at[i].Z) : _world.On(field.X + 60, field.Z + 60 + i * 5)); if (i < at.Length) { b.Foe.Hp = 4000; b.Provoke(); } }
            life.Hp = LifeEngine.Derive(life).MaxHp; _fight.FillWill(); log.Clear(); await Run(Beat * 2); foreach (var b in boars.Take(at.Length)) b.Foe.NextAttack = _fight.Time + 6;
        }

        // The page: beside the one for weaving, with what is out of reach said in words.
        life.Skills.Clear(); Rank(1); Calm(); await Once(new Intent { Weave = true }, 0.2f); Check("the key for weaving opens the page for spells first", _weaving is not null); Press(_weaving!.Other); Check("and from there the page for techniques opens", _weaving is null && _techniques is not null);
        Press(_techniques!.Open["form:sweep"]); Check($"it says what a Crushing Sweep does and costs: {_techniques.Told}", _techniques.Told.Contains("Crushing Sweep") && _techniques.Told.Contains("60%") && _techniques.Told.Contains("Cost") && !_techniques.Take.Disabled);
        await Run(0.4f); await Save("page"); Check("every button is on the screen, and no words spill", Fits(_techniques, [.. _techniques.Open.Values, _techniques.Take, _techniques.Back, _techniques.Other]));
        Press(_techniques.Open["intent:sever"]); Check($"two intents take rank 2: {_techniques.Told}", _techniques.Take.Disabled && _techniques.Told.Contains("Needs Will rank 2")); Press(_techniques.Open["intent:pierce"]); Check($"what three do is not told before: {_techniques.Told}", _techniques.Take.Disabled && _techniques.Told.Contains("once you have used them") && !_techniques.Told.Contains("bleeds"));
        Press(_techniques.Open["form:projection"]); await Run(0.2f); await Save("three"); Check("the longest name fits as well", Fits(_techniques, [.. _techniques.Open.Values, _techniques.Take])); Press(_techniques.Open["intent:sever"]); Press(_techniques.Open["intent:pierce"]); Press(_techniques.Open["form:sweep"]); Press(_techniques.Take);
        var sweep = Id("sweep", "crush"); Check($"taking it closes the page and gives it the last place, {Slot(sweep)}", _techniques is null && _fight.Trying == sweep && Slot(sweep) == _fight.SkillBar.Count); await Once(new Intent { Weave = true }, 0.2f); Check("the key now opens the page read last", _techniques is not null); _techniques?.Close();

        // A Sweep: two in front, one behind.
        await Before(new(-0.9f, 0, 1.9f), new(0.9f, 0, 1.9f), new(0, 0, -3.8f)); await Once(new Intent { Skill = Slot(sweep) }, 1.2f); Check($"a Sweep hits both in front and not the one behind: {4000 - boars[0].Foe.Hp:0}, {4000 - boars[1].Foe.Hp:0}, {4000 - boars[2].Foe.Hp:0}", boars[0].Foe.Hp < 4000 && boars[1].Foe.Hp < 4000 && boars[2].Foe.Hp == 4000 && log.Count == 1); await Save("sweep");
        for (var i = 0; i < 8 && !life.Skills.ContainsKey(sweep); i++) { await Before(new Vector3(0, 0, 1.9f)); await Once(new Intent { Skill = Slot(sweep) }, 1.2f); }
        Check($"after {_fight.TimesLanded(sweep)} uses it is a skill of its own", life.Skills.ContainsKey(sweep) && _fight.Trying is null && _fight.TimesLanded(sweep) == _content.Will.SavedAfter); await Before(); Calm(); await Run(0.5f); await Save("kept");
        OpenSkills(); _skills!.Open[sweep].GrabFocus(); Check($"and the Skills page explains it: {_skills.Told}", _skills.Told.Contains("half a circle") && _skills.Told.Contains("5 times")); Check($"with its mastery: {_skills.Mastery}", _skills.Mastery.Contains("Mastery 1 of 10")); await Run(0.4f); await Save("skills"); Check("no words spill there", Fits(_skills, [.. _skills.Open.Values])); _skills.Close();

        // The other forms.
        string flurry = Id("flurry", "swift"), lunge = Id("lunge", "pierce"), counter = Id("counter", "ward"), steel = Id("stance", "steel"), wave = Id("projection", "sever"); Keep(flurry, lunge, counter, steel);
        await Before(new Vector3(0, 0, 1.9f)); await Once(new Intent { Skill = 1 }, 1.4f); Check($"a Flurry hits three times: {log.Count + 1}", log.Count == 2 && log.All(l => l.Foe == boars[0].Foe));
        await Before(new Vector3(0, 0, 9.5f)); await Once(new Intent { Skill = 2 }, 0.9f, () => boars[0].Foe.Hp < 4000); Check($"a Lunge reaches a foe 9.5 m away: {4000 - boars[0].Foe.Hp:0}", boars[0].Foe.Hp < 4000);
        await Before(new Vector3(0, 0, 1.9f)); await Run(0.3f); await Save("counter-off"); await Once(new Intent { Skill = 3 }, 0.5f); Check("a Counter does nothing without a block", boars[0].Foe.Hp == 4000);
        boars[0].Foe.NextAttack = _fight.Time; var blocked = false; void Saw(BlowOutcome o) { if (o is BlowOutcome.Parried or BlowOutcome.Blocked) blocked = true; } var had = _blows.GetValueOrDefault(BlowOutcome.Parried) + _blows.GetValueOrDefault(BlowOutcome.Blocked);
        await Run(6, () => new Intent { Guard = true }, () => _blows.GetValueOrDefault(BlowOutcome.Parried) + _blows.GetValueOrDefault(BlowOutcome.Blocked) > had); Saw(BlowOutcome.Blocked); await Save("counter-on"); await Once(new Intent { Skill = 3 }, 1); Check($"after one it does: {4000 - boars[0].Foe.Hp:0}", blocked && boars[0].Foe.Hp < 4000);
        await Before(new Vector3(0, 0, 1.9f)); var will = _fight.Will; await Once(new Intent { Skill = 4 }, 2); Check($"a stance costs {will - _fight.Will:0.0} Will in 2 seconds, and the screen says so: {_hud.State}", _fight.Stance == steel && will - _fight.Will is > 1.8 and < 4.4 && _hud.State.Contains("Steel Stance") && _hud.State.Contains("2 Will a second")); await Save("stance");
        await Once(new Intent { Skill = 4 }, 0.2f); Check("the same key ends it", _fight.Stance is null); await Once(new Intent { Skill = 4 }, 0.2f); Calm(); await Run(0.2f); Check("and so does the end of the fight", _fight.Stance is null);

        // Rank 2 offers Will in the weapon, rank 3 the Surge and the Projection.
        Keep(wave); Rank(2); await Before(new Vector3(0, 0, 1.9f)); await Before(); Calm(); await Run(0.3f); Check($"rank 2 offers imbuing, on place {Slot(WillPlaces.Imbue)}", Slot(WillPlaces.Imbue) > 0); await Run(0.4f); await Save("offer");
        await Before(new Vector3(0, 0, 1.9f)); await Once(new Intent { Skill = Slot(WillPlaces.Imbue) }, 0.5f); Check($"then the weapon holds Will: {_hud.State}", _fight.WeaponImbued && _hud.State.Contains("Will in your weapon")); await Save("imbued");
        Keep(wave); Rank(3); life.Will.Told.Clear(); await Before(new Vector3(0, 0, 1.9f)); await Before(); Calm(); await Run(0.3f); Check($"rank 3 offers the Surge, on place {Slot(WillPlaces.Surge)}", Slot(WillPlaces.Surge) > 0);
        await Before(new(0, 0, 4.5f), new(0.4f, 0, 7), new(5, 0, 5)); await Once(new Intent { Skill = Slot(wave) }, 0.55f); await Save("wave"); await Run(0.8f); Check($"a Projection hits all in its way and nobody beside it: {4000 - boars[0].Foe.Hp:0}, {4000 - boars[1].Foe.Hp:0}, {4000 - boars[2].Foe.Hp:0}", boars[0].Foe.Hp < 4000 && boars[1].Foe.Hp < 4000 && boars[2].Foe.Hp == 4000 && _wavesSeen == 1);
        await Before(new Vector3(0, 0, 1.9f)); await Once(new Intent { Skill = Slot(WillPlaces.Surge) }, 0.4f); Check($"a Surge spends the meter, and the screen says: {_hud.Surge}", _fight.Surging && _fight.Will < 10 && _hud.Surge.Contains("SURGE")); await Save("surge"); await Once(new Intent { Skill = Slot("power_strike") }, 1); Check($"a technique costs nothing in it: {4000 - boars[0].Foe.Hp:0}", boars[0].Foe.Hp < 4000);
        await Run(6); await Once(new Intent { Skill = Slot(WillPlaces.Surge) }, 0.2f); Check("and it rests afterward", !_fight.Surging && _hud.Surge == "");

        // A battlemage's spell, cut while it winds up. By now the life has earned a full bar, so imbuing is laid on it by hand: an offer never pushes a skill off.
        var cut = Id("strike", "sever"); Keep(cut); Rank(3); life.BarOrder.Add(WillPlaces.Imbue); var mage = _creatures.First(c => c.Kind == Kind.Battlemage); var stood = mage.Position; var strike = false; _cutsSeen = 0; await Before(); mage.Reset(); Stand(stood + new Vector3(0, 0, -4), 0); mage.Foe.Hp = 4000; mage.Provoke(); _fight.Advance(0); _fight.Life.Will.Told.Clear();
        for (var i = 0; i < 6 && _cutsSeen == 0; i++) { life.Hp = LifeEngine.Derive(life).MaxHp; _fight.FillWill(); await Run(8, () => { strike = mage.Foe.Casting; if (_fight.Will < 60) _fight.FillWill(); return new Intent { Skill = _fight.WeaponImbued ? strike ? Slot(cut) : 0 : Slot(WillPlaces.Imbue), Move = new Vector3(0, 0, mage.Position.DistanceTo(_player.Position) > 3.5f ? 1 : 0) }; }, () => _cutsSeen > 0); if (_cutsSeen == 0) { Calm(); mage.Reset(); mage.Foe.Hp = 4000; Stand(stood + new Vector3(0, 0, -4), 0); mage.Provoke(); } }
        await Save("cut"); Check("a severing Strike cuts a battlemage's spell while it is being cast", _cutsSeen > 0 && !mage.Foe.Casting); mage.Reset(); mage.MoveTo(stood);

        // Spellblade: a spell set onto a technique on the Skills page, and both land.
        Calm(); Stand(field, 0); Keep("power_strike", "ember_bolt", "ember_touch"); Rank(3); await Run(0.3f); OpenSkills(); _skills!.Open["power_strike"].GrabFocus(); Check("without Spellblade nothing is said of carrying", !_skills.Carry.Visible); CloseSkills();
        Teach(life, ["spellblade"]); OpenSkills(); _skills!.Open["ember_bolt"].GrabFocus(); Check("a spell carries nothing", !_skills.Carry.Visible); _skills.Open["power_strike"].GrabFocus(); Check($"a technique does: {_skills.Carry.Text}", _skills.Carry.Visible && _skills.Carry.Text == "Carries: nothing"); Press(_skills.Carry);
        await Run(0.4f); await Save("carry"); Check($"one press sets a spell onto it: {_skills.Carry.Text}", _fight.CarriedBy("power_strike") is not null); Check("every button is on the screen, and no words spill", Fits(_skills, [_skills.Carry, _skills.Rest, _skills.Back])); for (var i = 0; i < 3 && _fight.CarriedBy("power_strike") != "ember_bolt"; i++) Press(_skills.Carry); Check("and the next ones go through all of them", _fight.CarriedBy("power_strike") == "ember_bolt"); CloseSkills();
        await Before(new Vector3(0, 0, 1.9f)); life.Motes = _fight.MaxMotes; await Run(Beat * 2); var motes = life.Motes; _carriedSeen = 0; await Save("carry-bar"); await Once(new Intent { Skill = Slot("power_strike") }, 0.7f); await Save("carry-lands"); await Run(0.3f); Check($"blow and spell land together: {4000 - boars[0].Foe.Hp:0}, {_carriedSeen} seen, motes {motes:0} to {life.Motes:0}", _carriedSeen == 1 && life.Motes < motes && boars[0].Foe.Hp < 4000 && _fight.MarkOn(boars[0].Foe) == "fire");
        await Before(new Vector3(0, 0, 1.9f)); life.Motes = 0.5; await Once(new Intent { Skill = Slot("power_strike") }, 1); Check($"without motes the blow lands alone: {4000 - boars[0].Foe.Hp:0}", _carriedSeen == 1 && boars[0].Foe.Hp < 4000);
        GD.Print(bad == 0 ? "Will: all good" : $"Will: {bad} went wrong"); return bad == 0 ? 0 : 1;
    }
}
