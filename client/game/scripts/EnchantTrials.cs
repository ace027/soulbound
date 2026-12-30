using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--enchanting": sets a spell into a sword at a forge, puts it on the skill bar, casts it in the real world until it is empty and fills it again. It prints what worked. "--enchanting-shots=FOLDER" saves pictures of the pages; "--only=NAME,NAME" for some of them.</summary>
public partial class Main
{
    private bool _tryEnchanting;
    private string? _enchantingShots;

    private async void TryEnchanting() { try { Closing.Quit(GetTree(), await PlayEnchanting()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlayEnchanting()
    {
        var bad = 0; var skipped = 0; var shots = _enchantingShots; var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(','); const string main = LiveCombat.MainCharge;
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) break; if (shots is null || seconds - t < 0.3f || ++skipped % 12 == 0) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); } }
        async Task Once(Intent what, float seconds, Func<bool>? until = null) { var first = true; await Run(seconds, () => { var want = first ? what : new Intent(); first = false; return want; }, until); }
        void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Save(string name)
        {
            if (shots is null || only is not null && !only.Contains(name)) return;
            Directory.CreateDirectory(shots); GetViewport().Disable3D = _skills is not null || _bag is not null || _enchant is not null || _craft is not null; RenderingServer.RenderLoopEnabled = true;
            for (var i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(shots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false; GetViewport().Disable3D = false;
        }
        static void Press(Button b) => b.EmitSignal(BaseButton.SignalName.Pressed);
        bool Fits(Node page, params Button[] all) { var screen = GetViewport().GetVisibleRect(); return all.All(b => screen.Encloses(b.GetGlobalRect())) && Ui.Spilling(page).Count == 0; }
        if (shots is not null) RenderingServer.RenderLoopEnabled = false;
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); await Run(0.3f); var life = _fight.Life; var own = life.Belongings!; var sword = own.Main!; int Slot(string id) => _fight.SkillBar.ToList().IndexOf(id) + 1;
        void Calm() { foreach (var c in _creatures) c.Forget(); _fight.Advance(10); _fight.Advance(40); life.Hp = LifeEngine.Derive(life).MaxHp; }
        void At(string station) { var at = _stations.All.First(s => s.Id == station); Stand(at.At + at.Look.GlobalBasis.Z.Normalized() * 1.6f, 0); }

        // Without a spell there is nothing to do here, with one there is.
        foreach (var id in life.Skills.Keys.Where(id => _content.WeaveOf(id) is not null).ToList()) life.Skills.Remove(id);
        Calm(); At(Crafting.Forge); await Run(0.3f); OpenCraft(StationHere(Crafting.Forge)); Check("who knows no spell isn't offered it", _craft!.Enchant is null); CloseCraft();
        Teach(life, ["ember_bolt", "flame_burst", "light_flare"]); own.Goods["shard"] = 2; own.Goods["crystal"] = 1; OpenCraft(StationHere(Crafting.Forge)); Check("who knows one is", _craft!.Enchant is { } b && Fits(_craft, b)); await Run(0.3f); await Save("forge"); Press(_craft.Enchant!); Check("the page opens", _enchant is not null && _craft is null);
        _enchant!.Open["spell:ember_bolt"].EmitSignal(BaseButton.SignalName.Pressed); Press(_enchant.Open["crystal:shard"]); Check($"it says what comes of it: {_enchant.Told}", _enchant.Told.Contains("3 charges") && _enchant.Told.Contains("twice") && !_enchant.Begin.Disabled && _enchant.Item == sword);
        await Run(0.4f); await Save("page"); Check("every button is on the screen, and no words spill", Fits(_enchant, [.. _enchant.Open.Values, _enchant.Begin, _enchant.Back]));
        Press(_enchant.Open["crystal:crystal"]); Check($"a better crystal needs the skill: {_enchant.Told}", _enchant.Begin.Disabled && _enchant.Told.Contains("only for somebody who knows"));
        Press(_enchant.Open["crystal:heart"]); Check("what isn't there can't be used", _enchant.Begin.Disabled); Press(_enchant.Open["crystal:shard"]); Press(_enchant.Open["spell:flame_burst"]); Check($"and a strong spell a bigger one: {_enchant.Told}", _enchant.Begin.Disabled);

        // The work: walking off ends it, and the crystal stays.
        Press(_enchant.Open["spell:ember_bolt"]); Press(_enchant.Begin); await Run(1); Check("the work goes on", _fight.Enchanting == sword && own.Goods["shard"] == 2); await Save("work"); CloseEnchanting(); await Run(0.2f); await Save("work-bar");
        await Run(6, () => new Intent { Move = Vector3.Back }, () => _fight.Enchanting is null); Check("walking away ends it, and costs nothing", _fight.Enchanting is null && own.Goods["shard"] == 2 && sword.In?.Weave is null);
        Calm(); At(Crafting.Forge); await Run(0.3f); OpenCraft(StationHere(Crafting.Forge)); Press(_craft!.Enchant!); Press(_enchant!.Open["spell:ember_bolt"]); Press(_enchant.Open["crystal:shard"]); Press(_enchant.Begin); _fight.Advance(_content.Imbuing.Enchanting.Minutes * 60 - 1); await Run(2); CloseEnchanting();
        Check($"three minutes later the sword holds it: {Things.State(_content, sword)}", sword.In?.Weave is { Skill: "ember_bolt", Most: 3 } && own.Goods["shard"] == 1);

        // It is on the bar only where the player puts it.
        var bar = _fight.SkillBar.ToList(); Check("it pushed nothing off the bar, and isn't on it", Slot(main) == 0 && Slot("ember_bolt") > 0);
        OpenSkills(); Check("the Skills page shows it among what is in the hands", _skills!.Open.ContainsKey(main)); _skills.Open[main].GrabFocus(); Check($"and explains it: {_skills.Told}", _skills.Told.Contains("charge")); await Run(0.4f); await Save("skills"); Check("every button is on the screen there, and no words spill", Fits(_skills, [.. _skills.Open.Values, _skills.Rest, _skills.Back])); _skills.Close();
        OpenSkills(); _skills!.Open[main].GrabFocus(); Press(_skills.Rest); Check($"the button puts it on the next free place, {Slot(main)}", Slot(main) == bar.Count + 1); Press(_skills.Rest); Check("and takes it off again", Slot(main) == 0); Press(_skills.Open["ember_bolt"]); Press(_skills.Open[main]); Check("or it changes places with a skill", Slot(main) == bar.IndexOf("ember_bolt") + 1 && Slot("ember_bolt") > 0); if (Slot(main) != 1) { Press(_skills.Open[main]); Press(_skills.Open[_fight.SkillBar[0]]); } _skills.Close(); await Run(0.2f); await Save("bar");

        // The spell comes out of the sword, not out of the player.
        var boar = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0); var field = boar.Position; void Fresh() { Calm(); boar.Reset(); boar.MoveTo(field); boar.Foe.Hp = 4000; Stand(field + new Vector3(0, 0, -7), 0); }
        Fresh(); life.Motes = 0; var set = sword.In!.Weave!; await Once(new Intent { Skill = 1 }, 4, () => boar.Foe.Hp < 4000); Check($"it hits for {4000 - boar.Foe.Hp:0.0} without a single mote, and {set.Charges:0} charges are left", boar.Foe.Hp < 4000 && Math.Abs(set.Charges - 2) < 1e-6);
        await Run(0.5f); await Once(new Intent { Skill = 1 }, 1); Check($"then it waits {_fight.ChargeWait:0} s", Math.Abs(set.Charges - 2) < 1e-6 && _fight.ChargeWait > 20); await Save("wait");
        for (var i = 0; i < 2; i++) { Fresh(); await Once(new Intent { Skill = 1 }, 4, () => boar.Foe.Hp < 4000); } Fresh(); await Once(new Intent { Skill = 1 }, 1.5f); Check("empty, it does nothing", set.Charges < 1 && boar.Foe.Hp >= 4000);

        // Filling it: from the player's own motes, or on a leyline.
        Calm(); Stand(field + new Vector3(0, 0, -45), 0); life.Motes = 0; OpenBag(); void Take() => Press(_bag!.Open.First(o => o.Name == Things.Name(_content, sword)).On); Take(); Press(_bag!.Actions["fill"]); Check($"without motes it says so: {_bag.Told}", _bag.Told.Contains("motes") && set.Charges < 1); life.Motes = _fight.MaxMotes; var motes = life.Motes; if (!_bag.Actions.ContainsKey("fill")) Take(); Press(_bag.Actions["fill"]);
        Check($"{motes - life.Motes:0} motes fill one", Math.Abs(motes - life.Motes - _content.WeaveOf("ember_bolt")!.Cost) < 1e-6 && set.Charges >= 1); await Run(0.4f); await Save("bag"); CloseBag();
        Stand(_world.Shrines[0] + new Vector3(1, 0, 3), 0); await Run(0.2f); Check("a wayshrine of this land stands on a leyline", _fight.OnLeyline); await Save("leyline"); _fight.Advance(110); Check($"which fills it: {set.Charges:0.0}", set.Charges >= set.Most - 1e-6); Stand(field + new Vector3(0, 0, -45), 0); await Run(0.2f); Check("and away from it nothing does", !_fight.OnLeyline);
        GD.Print(bad == 0 ? "Enchanting: all good" : $"Enchanting: {bad} went wrong"); return bad == 0 ? 0 : 1;
    }
}
