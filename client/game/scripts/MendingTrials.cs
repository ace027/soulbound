using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--mending": puts status effects on a boar and on the player, drinks, bandages and mends in the real world, and prints what worked. "--mending-shots=FOLDER" saves pictures of them instead; "--only=NAME,NAME" for some of them.</summary>
public partial class Main
{
    private bool _tryMending;
    private string? _mendingShots;

    private async void TryMending() { try { Closing.Quit(GetTree(), await PlayMending()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlayMending()
    {
        var bad = 0; var skipped = 0; var shots = _mendingShots; var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) break; if (!Skips(ref skipped, seconds - t)) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); } if (shots is not null) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
        // Every frame is slow without a graphics card, even one that isn't drawn. So for pictures most steps share a frame, but for the last ones, whose movement a picture may show.
        bool Skips(ref int many, float left) => shots is not null && left > 0.3f && ++many % 12 != 0;
        async Task Once(Intent what, float seconds, Func<bool>? until = null) { var first = true; await Run(seconds, () => { var want = first ? what : new Intent(); first = false; return want; }, until); }
        void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        bool Wanted(string name) => shots is null || only is null || only.Contains(name);
        async Task Save(string name)
        {
            if (shots is null || !Wanted(name)) return;
            Directory.CreateDirectory(shots); GetViewport().Disable3D = _bag is not null || _weaving is not null; RenderingServer.RenderLoopEnabled = true;   // a page covers the world, which is slow to draw without a graphics card
            for (var i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(shots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false; GetViewport().Disable3D = false;
        }
        if (shots is not null) RenderingServer.RenderLoopEnabled = false;
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); await Run(0.3f); var life = _fight.Life; var own = life.Belongings!; double Full() => LifeEngine.Derive(life).MaxHp;
        _content.Skills["mend"].Offered = true;   // built, but not in play yet
        Teach(life, ["ember_bolt", "tide_bolt", "radiant_bolt", "mend", "ember_touch", "frost_grip", "light_flare"]); int Slot(string id) => _fight.SkillBar.ToList().IndexOf(id) + 1;
        Creature[] boars = [.. _creatures.Where(c => c.Kind == Kind.Boar && c.Room < 0).Take(3)]; var boar = boars[0]; var field = boar.Position;
        void Fresh(float gap) { foreach (var c in _creatures) c.Forget(); _fight.Advance(10); _fight.Advance(40); life.Hp = Full(); life.Motes = _fight.MaxMotes; boar.Reset(); boar.MoveTo(field); boar.Foe.Hp = 4000; Stand(field + new Vector3(0, 0, -gap), 0); }

        // Touches and the flare.
        Fresh(2.4f); await Once(new Intent { Skill = Slot("frost_grip") }, 1.2f, () => _fight.Ails(boar.Foe).Count > 0); await Run(0.1f); Check($"Frost Grip: {_hud.FoeAils}", _hud.FoeAils.Contains("Slowed")); await Save("foe-slowed");
        var before = boar.Position; Stand(boar.Position + new Vector3(0, 0, -16), 0); boar.Provoke(); await Run(0.8f); before = boar.Position; await Run(1); var slow = boar.Position.DistanceTo(before); Fresh(16); boar.Provoke(); await Run(0.8f); before = boar.Position; await Run(1); var free = boar.Position.DistanceTo(before); Check($"it comes {slow:0.0} m in a second instead of {free:0.0}", slow < free * 0.85f && slow > 0.5f);
        Fresh(2.4f); var ticks = 0; void Count(Foe? f, string id, double d) => ticks++; _fight.Harmed += Count; await Once(new Intent { Skill = Slot("ember_touch") }, 1.2f, () => _fight.Ails(boar.Foe).Count > 0); await Run(0.1f); Check($"Ember Touch: {_hud.FoeAils}", _hud.FoeAils.Contains("Burning")); life.Hp = Full(); await Run(4.2f, until: () => { life.Hp = Full(); return false; }); Check($"it burned {ticks} times", ticks == 4); _fight.Harmed -= Count;
        Fresh(3); for (var i = 1; i < 3; i++) { boars[i].Reset(); boars[i].MoveTo(field + new Vector3(i == 1 ? -3 : 3, 0, -1)); boars[i].Foe.Hp = 4000; } foreach (var b in boars) b.Provoke();
        await Once(new Intent { Skill = Slot("light_flare") }, 0.2f); Check($"Light Flare blinds {boars.Count(b => _fight.Ails(b.Foe).Contains("blind"))} of three: {_hud.FoeAils}", boars.All(b => _fight.Ails(b.Foe).Contains("blind") && b.Foe.Hp < 4000)); await Save("flare"); await Once(new Intent { Skill = Slot("light_flare") }, 0.05f); foreach (var b in boars.Skip(1)) { b.Forget(); b.MoveTo(field + new Vector3(0, 0, 60)); }

        // The third blow of a sword.
        Fresh(2.4f); await Run(4, () => new Intent { Attack = true }, () => { life.Hp = Full(); return _fight.Ails(boar.Foe).Contains("bleed"); }); await Run(0.1f); Check($"a sword's last blow: {_hud.FoeAils}", _hud.FoeAils.Contains("Bleeding"));

        // A boar that is held, asleep or afraid.
        Fresh(5); boar.Provoke(); await Run(0.2f); _fight.Inflict(boar.Foe, "stun"); before = boar.Position; await Run(0.8f); Check($"a stunned boar stands still ({boar.Position.DistanceTo(before):0.0} m) and strikes nobody", boar.Position.DistanceTo(before) < 0.6f && boar.BlowIn is null && boar.Dazed); await Run(1); Check("and then goes on", !boar.Dazed);
        Fresh(5); boar.Provoke(); await Run(0.2f); _fight.Inflict(boar.Foe, "fear"); await Run(1.6f); var fled = boar.Position.DistanceTo(_player.Position); Check($"a frightened one runs {fled:0.0} m off", fled > 7);
        Fresh(12); boar.Provoke(); await Run(0.2f); _fight.Inflict(boar.Foe, "bind"); await Run(0.5f); before = boar.Position; await Run(1); Check("a bound one can't come nearer", boar.Position.DistanceTo(before) < 0.3f);

        // The same on the player.
        async Task<float> Walked(string? effect, float seconds = 1) { Fresh(30); _fight.Engage(boar.Foe); if (effect is not null) _fight.Suffer(effect, by: boar.Foe); await Run(0.3f, () => new Intent { Move = Vector3.Right }); var at = _player.Position; await Run(seconds, () => new Intent { Move = Vector3.Right }); return _player.Position.DistanceTo(at); }
        var plain = await Walked(null); foreach (var (id, least, most) in new[] { ("slow", 0.6f, 0.8f), ("heavy_slow", 0.3f, 0.5f), ("bind", 0f, 0.05f) }) { var went = await Walked(id); Check($"{_hud.Ails}: {went / plain:0.00} of the way", went / plain >= least && went / plain <= most && _hud.Ails.Contains(_content.Name("effect", id))); }
        Fresh(6); boar.Provoke(); _fight.Suffer("slow", by: boar.Foe); _fight.Suffer("burn", 1, by: boar.Foe); await Run(0.4f); await Save("player-slowed"); Fresh(1.6f); boar.Provoke(); _fight.Suffer("slow", by: boar.Foe); _fight.Suffer("poison", 1, by: boar.Foe); _fight.Inflict(boar.Foe, "burn"); _fight.Inflict(boar.Foe, "slow"); await Run(0.3f); await Save("words");
        Fresh(30); _fight.Engage(boar.Foe); _fight.Suffer("stun"); await Run(0.5f, () => new Intent { Move = Vector3.Right, Attack = true, Dodge = true }); Check($"{_hud.Ails}: no blow and no dodge", _fight.CurrentSwing is null && !_fight.Dodging && _player.Speed < 0.2f); await Run(1, () => new Intent { Attack = true }); Check("and then a blow again", _player.Attacking);
        Fresh(5); _fight.Engage(boar.Foe); _fight.Suffer("fear", by: boar.Foe); var afraid = _player.Position; await Run(1.5f, () => new Intent { Move = Vector3.Back }); fled = _player.Position.DistanceTo(afraid); Check($"{_hud.Ails}: it runs {fled:0.0} m, though the player pushes the other way", fled > 5 && _player.Position.Z < afraid.Z);

        // The belt.
        own.Goods.Clear(); own.Goods["healing_draught"] = 2; own.Goods["mana_draught"] = 1; own.Goods["bandage"] = 2; Fresh(30); _fight.Engage(boar.Foe); await Run(0.1f); Check($"the belt says: {_hud.Belt}", _hud.Belt.StartsWith("Healing Draught × 2")); await Once(new Intent { Take = true }, 0.2f); Check("nobody drinks when nothing is missing", _fight.Taking is null && own.Goods["healing_draught"] == 2);
        life.Hp = 10; await Once(new Intent { Take = true }, 0.5f); Check("a drink begins", _fight.Taking == "healing_draught"); await Save("drinking"); var from = _player.Position; await Run(0.3f, () => new Intent { Move = Vector3.Right, Sprint = true }); Check($"at a slow walk, {_player.Position.DistanceTo(from):0.0} m in 0.3 s", _player.Position.DistanceTo(from) < 0.8f); await Run(0.4f); Check($"and gives {life.Hp - 10:0} health: {_hud.Belt}", Math.Abs(life.Hp - 10 - 0.3 * Full()) < 0.1 && _hud.Belt.StartsWith("Healing Draught × 1") && _hud.Belt.Contains(" s")); await Save("belt-waits");
        await Once(new Intent { Take = true }, 0.2f); Check("a second one has to wait", _fight.Taking is null && own.Goods["healing_draught"] == 1); Fresh(30); _fight.Engage(boar.Foe); life.Hp = 10; await Once(new Intent { Take = true }, 0.5f); await Once(new Intent { Dodge = true, Move = Vector3.Right }, 1); Check("a dodge breaks it off for free", life.Hp < 11 && own.Goods["healing_draught"] == 1 && _fight.PotionReadyIn <= 0);
        await Once(new Intent { Other = true }, 0.1f); Check($"the next thing on the belt: {_hud.Belt}", _hud.Belt.StartsWith("Mana Draught")); life.Motes = 0; await Once(new Intent { Take = true }, 1.1f); Check($"it gives {life.Motes:0.0} motes", life.Motes >= 0.3 * _fight.MaxMotes);
        await Run(0.1f); Check("what is used up leaves the belt", !own.Goods.ContainsKey("mana_draught")); while (_fight.AtHand != "bandage") _fight.NextAtHand(); await Once(new Intent { Take = true }, 0.2f); Check($"no bandage in a fight: {_hud.Belt}", !_fight.Mending && own.Goods["bandage"] == 2); Fresh(30); life.Hp = 10; await Once(new Intent { Take = true }, 1); Check("but in peace", _fight.Mending && life.Hp > 10); _fight.Engage(boar.Foe); await Run(0.1f); Check("a fight breaks it off", !_fight.Mending);

        // Mend, and the page it is learned on.
        Fresh(30); life.Hp = 20; var casts = _fight.CastsOf("mend"); await Once(new Intent { Skill = Slot("mend") }, 1, () => life.Hp > 21); Check($"Mend gives {life.Hp - 20:0} health and is counted", Math.Abs(life.Hp - 20 - _fight.HealingOf(8)) < 1 && _fight.CastsOf("mend") == casts + 1); await Run(0.1f); await Save("mend");
        life.Skills.Remove("mend"); Fresh(30); await Once(new Intent { Weave = true }, 0.6f); Check("Mend can be taken up on the page, and every card holds its words", _weaving!.Open.ContainsKey("mend") && Ui.Spilling(_weaving).Count == 0 && _weaving.Open["mend"].GetGlobalRect().End.X < GetViewport().GetVisibleRect().Size.X); await Save("weaving"); _weaving.Close();

        // What the page for belongings says.
        own.Goods["healing_draught"] = 2; Fresh(30); life.Hp = 10; await Once(new Intent { Bag = true }, 0.4f); _bag!.Open.Find(o => o.Name == "Healing Draught").On.EmitSignal(BaseButton.SignalName.Pressed); Check($"a drink can be used from the page: {string.Join(", ", _bag.Actions.Keys)}", _bag.Actions.ContainsKey("use")); await Save("bag-drink"); _bag.Actions["use"].EmitSignal(BaseButton.SignalName.Pressed); _bag.Close(); _bag?.Close(); await Run(1.1f); Check($"and is drunk once the page is closed: {life.Hp:0} health", life.Hp > 0.3 * Full());
        await Once(new Intent { Bag = true }, 0.4f); _bag!.Open.First().On.EmitSignal(BaseButton.SignalName.Pressed); var told = Things.Tell(life, own.Main!).Facts; Check($"a weapon's card: {told}", told.Contains("Power 3 every 1 s")); await Save("bag-weapon"); _bag.Close(); _bag?.Close();
        GD.Print(bad == 0 ? "All of the mending works." : $"{bad} things went wrong."); return bad == 0 ? 0 : 1;
    }
}
