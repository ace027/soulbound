using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--growth": a skill grows after a fight, the Skills page says so beforehand, and the four grown spells are used in the real world. It prints what worked. "--growth-shots=FOLDER" saves pictures instead; "--only=NAME,NAME" for some of them.</summary>
public partial class Main
{
    private bool _tryGrowth;
    private string? _growthShots;

    private async void TryGrowth() { try { Closing.Quit(GetTree(), await PlayGrowth()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlayGrowth()
    {
        var bad = 0; var skipped = 0; var shots = _growthShots; var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) break; if (shots is null || seconds - t < 0.3f || ++skipped % 12 == 0) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); } }
        async Task Once(Intent what, float seconds, Func<bool>? until = null) { var first = true; await Run(seconds, () => { var want = first ? what : new Intent(); first = false; return want; }, until); }
        void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Save(string name)
        {
            if (shots is null || only is not null && !only.Contains(name)) return;
            Directory.CreateDirectory(shots); GetViewport().Disable3D = _skills is not null; RenderingServer.RenderLoopEnabled = true;
            for (var i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(shots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false; GetViewport().Disable3D = false;
        }
        if (shots is not null) RenderingServer.RenderLoopEnabled = false;
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); await Run(0.3f); var life = _fight.Life; int Slot(string id) => _fight.SkillBar.ToList().IndexOf(id) + 1;
        var field = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0).Position; Creature[] boars = [.. _creatures.Where(c => c.Kind == Kind.Boar && c.Room < 0).OrderBy(c => c.Position.DistanceTo(field)).Take(3)];
        // Two boars stand one behind the other, the third beside the second.
        void Fresh(float gap) { foreach (var c in _creatures) c.Forget(); _fight.Advance(10); _fight.Advance(40); life.Hp = LifeEngine.Derive(life).MaxHp; life.Motes = _fight.MaxMotes; for (var i = 0; i < 3; i++) { boars[i].Reset(); boars[i].MoveTo(field + new Vector3(i == 2 ? -2 : 0, 0, i == 0 ? 0 : 3)); boars[i].Foe.Hp = 4000; } Stand(field + new Vector3(0, 0, -gap), 0); }
        double Lost(int i) => 4000 - boars[i].Foe.Hp;

        // What the page says before a skill grows, and what it becomes.
        Teach(life, ["ember_touch", "light_flare", "endurance", "ember_bolt"]); var touch = life.Skills["ember_touch"]; touch.UsesGroup = 9; touch.UsesSingle = 2; touch.Level = 4;
        Fresh(30); OpenSkills(); _skills!.At("ember_touch").GrabFocus(); Check($"the page says what is missing: {_skills.Told}", _skills.Told.Contains("Flame Burst at mastery 10") && _skills.Told.Contains("groups")); await Run(0.4f); await Save("page"); _skills.Close();
        touch.Points = 1e6; touch.Level = 9; OpenSkills(); _skills!.At("ember_touch").GrabFocus(); touch.Level = 10; life.Skills["light_flare"].Level = 1; _skills.Close(); OpenSkills(); _skills!.At("ember_touch").GrabFocus(); Check($"or which rank: {_skills.Told}", _skills.Told.Contains("magic reaches rank 2")); _skills.Close();
        life.Skills["ember_bolt"].Level = 10; var place = Slot("ember_touch"); Fresh(1.8f); boars[0].Foe.Hp = 0.5; await Run(3, () => new Intent { Skill = Slot("ember_touch") }, () => !boars[0].Solid); Stand(field + new Vector3(0, 0, -45), 0); foreach (var c in _creatures) if (c != boars[0]) c.Forget(); Check("not in the middle of the fight", life.Skills.ContainsKey("ember_touch")); await Run(12, until: () => life.Skills.ContainsKey("flame_burst"));
        Check($"after the fight it has grown, and sits in place {Slot("flame_burst")}", life.Skills.ContainsKey("flame_burst") && !life.Skills.ContainsKey("ember_touch") && Slot("flame_burst") == place); await Run(0.6f); await Save("grew");

        // In a world whose draw left out everything it could become, it is as far as it goes, and the page names nothing.
        var draws = _content.Lands.Rules.DrawCounts; var home = life.World; _content.Lands.Rules.DrawCounts = true; var ways = _content.Growth.Evolutions.Where(e => e.From == "ember_touch").Select(e => e.To).ToList(); Teach(life, ["ember_touch"]); life.Skills["ember_touch"].Level = 10;
        for (var seed = 1ul; ; seed++) { life.World = LifeWorld.New(_content, seed); if (!ways.Exists(id => life.CanLearn(id))) break; } foreach (var id in ways) life.Skills.Remove(id);
        Fresh(30); OpenSkills(); _skills!.At("ember_touch").GrabFocus(); Check($"what this world doesn't know is never named: {_skills.Told}", _skills.Told.Contains(_hud.Word("skills.no_further")) && !ways.Exists(id => _skills.Told.Contains(_content.Name("skill", id)))); _skills.Close(); life.Skills.Remove("ember_touch"); life.World = home; _content.Lands.Rules.DrawCounts = draws;

        // A skill that would leave the bar asks first.
        Teach(life, ["power_strike"]); life.Skills["power_strike"].Level = 10; life.Growth.Finishers["power_strike"] = 3; Fresh(1.8f); boars[0].Foe.Hp = 0.5; await Run(3, () => new Intent { Attack = true }, () => !boars[0].Solid); Stand(field + new Vector3(0, 0, -45), 0); foreach (var c in _creatures) if (c != boars[0]) c.Forget(); await Run(12, until: () => _fight.AtPeace);
        Check("a skill that would leave the bar waits after the fight", life.Skills.ContainsKey("power_strike") && Slot("power_strike") > 0 && life.Counter(LiveCounters.Offered("executioner")) == 1); await Run(4.6f); await Save("ready");
        Fresh(30); OpenSkills(); _skills!.At("power_strike").GrabFocus(); Check($"its card says so: {_skills.Told}", _skills.Told.Contains("Executioner") && _skills.Told.Contains("say yes")); var offer = _skills.At("grow:power_strike"); Push(offer); Check($"the offer says what it costs: {_skills.Told}", _skills.Told.Contains("leaves the bar for good")); await Run(0.4f); await Save("offer");
        var all = GetViewport().GetVisibleRect(); Check("it is on the screen, and no words spill", all.Encloses(offer.GetGlobalRect()) && all.Encloses(_skills.Rest.GetGlobalRect()) && Ui.Spilling(_skills).Count == 0); Push(_skills.Rest); Check($"once is not enough: {_skills.Rest.Text}", life.Skills.ContainsKey("power_strike")); await Save("offer-sure"); Push(_skills.Rest); Check("twice is", !life.Skills.ContainsKey("power_strike") && life.Skills.ContainsKey("executioner") && Slot("power_strike") == 0 && !_skills.Open.ContainsKey("grow:power_strike")); await Run(0.2f); await Save("offer-done"); _skills.Close(); life.Skills.Remove("executioner"); life.Growth.UsedUp.Remove("power_strike");

        // Asleep, and awake again.
        Fresh(30); OpenSkills(); _skills!.At("light_flare").GrabFocus(); _skills.Rest.EmitSignal(BaseButton.SignalName.Pressed); Check($"a skill can be put to sleep there: {_skills.Told}", _fight.Asleep("light_flare") && Slot("light_flare") == 0 && _skills.Open.ContainsKey("light_flare") && _skills.Told.Contains("Asleep")); await Run(0.4f); await Save("asleep");
        _skills.Rest.EmitSignal(BaseButton.SignalName.Pressed); Check("and woken", !_fight.Asleep("light_flare") && Slot("light_flare") > 0); await Run(0.05f); var screen = GetViewport().GetVisibleRect(); Check("every button is on the screen, and no words spill", _skills.Open.Values.Append(_skills.Rest).Append(_skills.Back).All(b => screen.Encloses(b.GetGlobalRect())) && Ui.Spilling(_skills).Count == 0); _skills.Close();

        // The four of them.
        Teach(life, ["flame_burst", "searing_lance", "ember_trail", "radiant_burst"]);
        Fresh(10); await Once(new Intent { Skill = Slot("flame_burst") }, 3, () => _bolts.Flying > 0); await Run(0.12f); for (var i = 0; i < 3; i++) { boars[i].MoveTo(field + new Vector3(i == 2 ? -2 : 0, 0, i == 0 ? 0 : 2)); boars[i].Foe.Hp = 4000; boars[i].Provoke(); } await Save("burst-flight"); await Run(2, until: () => Lost(0) > 0); await Run(0.05f); await Save("burst"); Check($"Flame Burst hurts {string.Join(", ", boars.Select((_, i) => $"{Lost(i):0.0}"))}, and all burn", boars.All(b => _fight.Ails(b.Foe).Contains("burn") && b.Angry));
        Fresh(10); foreach (var b in boars) b.MoveTo(field + new Vector3(0, 0, 60)); var used = life.Skills["flame_burst"]; var many = _fight.Life.Motes; await Once(new Intent { Skill = Slot("flame_burst"), Aim = Vector3.Back }, 4, () => _cast > 0 && _bolts.Flying == 0); Check("at nobody it flies on and hurts nobody", boars.All(b => b.Foe.Hp >= 4000));
        Fresh(10); await Once(new Intent { Skill = Slot("searing_lance") }, 3, () => _bolts.Flying > 0); await Run(0.12f); await Save("lance-flight"); await Run(2, until: () => _bolts.Flying == 0); Check($"Searing Lance goes through: {Lost(0):0.0} and {Lost(1):0.0}, and {Lost(2):0.0} beside it", Lost(0) > 0 && Lost(1) > 0 && Lost(1) < Lost(0) * 0.8 && Lost(2) == 0);
        Fresh(0); boars[0].MoveTo(field + new Vector3(3, 0, 0)); boars[1].MoveTo(field + new Vector3(-3, 0, 0)); boars[2].MoveTo(field + new Vector3(0, 0, 5)); foreach (var b in boars) b.Provoke(); await Once(new Intent { Skill = Slot("radiant_burst") }, 0.15f); Check($"Radiant Burst blinds {boars.Count(b => _fight.Ails(b.Foe).Contains("blind"))} of three", boars.All(b => _fight.Ails(b.Foe).Contains("blind") && b.Foe.Hp < 4000)); await Save("radiant");
        Fresh(3); boars[0].Provoke(); await Once(new Intent { Skill = Slot("ember_trail") }, 0.2f); await Run(2.5f, () => new Intent { Move = Vector3.Forward }, () => { life.Hp = LifeEngine.Derive(life).MaxHp; return false; }); await Save("trail");
        Check($"Ember Trail lies in {_fight.Patches.Count(_fight.IsTrail)} pieces, {_patchesSeen.Count} are seen, and the boar behind burns", _fight.Patches.Count(_fight.IsTrail) > 5 && _patchesSeen.Count == _fight.Patches.Count && _fight.Ails(boars[0].Foe).Contains("burn")); await Run(7, until: () => { life.Hp = LifeEngine.Derive(life).MaxHp; return false; }); Check("and goes out", _fight.Patches.Count == 0 && _patchesSeen.Count == 0);
        // Light against dark.
        foreach (var id in life.Skills.Keys.ToList()) life.Skills.Remove(id); Teach(life, ["ember_bolt", "radiant_bolt", "tide_bolt"]); life.Skills["ember_bolt"].Level = life.Skills["tide_bolt"].Level = 10; Fresh(30); _clashes = false; OpenWeaving(); _weaving!.Pieces["umbra_bolt"].GrabFocus(); await Run(0.4f); Check($"the Weaving page warns before Umbra is taken up", _weaving.Told.Contains("weaken each other") && Ui.Spilling(_weaving).Count == 0); await Save("dark-page");
        _weaving.Pieces["tide_bolt"].GrabFocus(); Check("and says nothing of the kind for others", !_weaving.Told.Contains("weaken each other")); _weaving.Close();
        life.Skills["umbra_bolt"] = new SkillState { Id = "umbra_bolt" }; SayClash(); Check($"with both awake each has half its strength: {_fight.StrengthOf("umbra_bolt")}", _clashes && _fight.StrengthOf("umbra_bolt") == 0.5); await Run(0.5f); await Save("dark-said");
        Fresh(30); OpenSkills(); _skills!.At("radiant_bolt").GrabFocus(); _skills.Rest.EmitSignal(BaseButton.SignalName.Pressed); _skills.Close(); Check("until one side sleeps", !_clashes && _fight.StrengthOf("umbra_bolt") == 1);
        GD.Print(bad == 0 ? "Growth: all good" : $"Growth: {bad} went wrong"); return bad == 0 ? 0 : 1;
    }
}
