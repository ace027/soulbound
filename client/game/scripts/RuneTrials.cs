using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--runes": carves runes into a sword and armor at their stations, checks each in the real world, replaces one, and practices. It prints what worked. "--runes-shots=FOLDER" saves pictures of the pages; "--only=NAME,NAME" for some of them.</summary>
public partial class Main
{
    private bool _tryRunes;
    private string? _runeShots;

    private async void TryRunes() { try { Closing.Quit(GetTree(), await PlayRunes()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlayRunes()
    {
        var bad = 0; var skipped = 0; var shots = _runeShots; var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) break; if (shots is null || seconds - t < 0.3f || ++skipped % 12 == 0) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); } }
        async Task Once(Intent what, float seconds, Func<bool>? until = null) { var first = true; await Run(seconds, () => { var want = first ? what : new Intent(); first = false; return want; }, until); }
        void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Save(string name)
        {
            if (shots is null || only is not null && !only.Contains(name)) return;
            Directory.CreateDirectory(shots); GetViewport().Disable3D = _skills is not null || _bag is not null || _carve is not null || _craft is not null; RenderingServer.RenderLoopEnabled = true;
            for (var i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(shots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false; GetViewport().Disable3D = false;
        }
        static void Press(Button b) => b.EmitSignal(BaseButton.SignalName.Pressed);
        bool Fits(Node page, params Button[] all) { var screen = GetViewport().GetVisibleRect(); return all.All(b => screen.Encloses(b.GetGlobalRect())) && Ui.Spilling(page).Count == 0; }
        if (shots is not null) RenderingServer.RenderLoopEnabled = false;
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); await Run(0.3f); var life = _fight.Life; var own = life.Belongings!; var sword = own.Main!;
        void Calm() { foreach (var c in _creatures) c.Forget(); _fight.Advance(10); _fight.Advance(40); life.Hp = LifeEngine.Derive(life).MaxHp; }
        void At(string station) { var at = _stations.All.First(s => s.Id == station); Stand(at.At + at.Look.GlobalBasis.Z.Normalized() * 1.6f, 0); }

        void Open(string station) { Calm(); At(station); OpenCraft(StationHere(station)); Press(_craft!.Carve!); }
        void Work() { _fight.Advance(_content.Imbuing.Runes.Minutes * 60 - 1); }

        // A plain sword takes none, a good one does, and only a Runesmith can carve it.
        Calm(); At(Crafting.Forge); await Run(0.3f); OpenCraft(StationHere(Crafting.Forge)); Check("a Standard sword takes no rune, so it isn't offered", _craft!.Carve is null); CloseCraft();
        var fine = own.Main = new Gear { Kind = "sword", Material = sword.Material, Quality = "masterwork" }; own.Suit = new Gear { Kind = "mail", Material = sword.Material, Quality = "fine" }; own.Goods["crystal"] = 9; own.Goods["shard"] = 2;
        OpenCraft(StationHere(Crafting.Forge)); Check("a Masterwork one does", _craft!.Carve is { } b && Fits(_craft, b)); await Run(0.4f); await Save("forge"); Press(_craft.Carve!); Check("the page opens", _carve is not null && _craft is null);
        Check($"who can't carve is told what it waits for: {_carve!.Told}", _carve.Begin.Disabled && _carve.Told.Contains("Runesmith") && _carve.Told.Contains("books")); await Run(0.4f); await Save("cant"); Check("every button is on the screen, and no words spill", Fits(_carve, [_carve.Begin, _carve.Back])); CloseCarving();
        life.FormsTaken.Add("runesmith"); Open(Crafting.Forge); await Run(0.4f); Check($"a Runesmith can: {_carve!.Told}", !_carve.Begin.Disabled && _carve.Item == fine && _carve.Open.Keys.Count(k => k.StartsWith("rune:")) == 8); Press(_carve.Open["rune:rune_of_winds"]); Check($"it says what the rune does: {_carve.Told}", _carve.Told.Contains("5% faster")); await Save("page");
        Press(_carve.Begin); await Run(1); Check("the work goes on, and nothing is spent", _fight.Carving == "rune_of_winds" && own.Goods["crystal"] == 9); await Save("work"); CloseCarving(); await Run(0.2f); await Run(6, () => new Intent { Move = Vector3.Back }, () => _fight.Carving is null); Check("walking away ends it", _fight.Carving is null && own.Goods["crystal"] == 9 && fine.In is null);

        // Two places, then one takes another's.
        var walk = _fight.MoveMultiplier; Open(Crafting.Forge); Press(_carve!.Open["rune:rune_of_winds"]); Press(_carve.Begin); Work(); await Run(2); Check($"three minutes later it is on: {string.Join(", ", fine.In?.Runes ?? [])}", fine.In?.Runes.Contains("rune_of_winds") == true && own.Goods["crystal"] == 8); Check($"and its wearer is {_fight.MoveMultiplier / walk:0.000} times as fast", Math.Abs(_fight.MoveMultiplier / walk - 1.05) < 1e-6);
        Press(_carve.Open["rune:rune_of_life"]); Press(_carve.Begin); Work(); await Run(2); var full = LifeEngine.Derive(life).MaxHp; fine.Condition = 0; full /= LifeEngine.Derive(life).MaxHp; fine.Condition = 1; Check($"a second gives {full:0.000} times the health", Math.Abs(full - 1.05) < 1e-6);
        Check("the item is full, so the page asks which is lost", _carve.Open.ContainsKey("instead:rune_of_winds") && _carve.Open.ContainsKey("instead:rune_of_life")); Press(_carve.Open["rune:rune_of_embers"]); Press(_carve.Open["instead:rune_of_winds"]); Check($"and says it: {_carve.Told}", _carve.Told.Contains("Rune of Winds is lost")); await Run(0.4f); await Save("full"); Check("every button is on the screen, and no words spill", Fits(_carve, [_carve.Begin, _carve.Back]));
        Press(_carve.Begin); Work(); await Run(2); Check($"then: {string.Join(", ", fine.In!.Runes)}", fine.In.Runes.Count == 2 && !fine.In.Runes.Contains("rune_of_winds") && fine.In.Runes.Contains("rune_of_embers")); CloseCarving();

        // On what is carried it can be read, and a practice rune is only work.
        OpenBag(); Press(_bag!.Open.First(o => o.Name == Things.Name(_content, fine)).On); var told = Things.Tell(life, fine).What; Check($"the page of things lists them: {told}", told.Contains("Rune of Embers") && told.Contains("Rune of Life")); await Run(0.4f); await Save("bag"); Check("and no words spill", Ui.Spilling(_bag).Count == 0); CloseBag();
        var plain = _content.Materials.Values.First(m => m.Kind == "wood" && m.Grade == "common").Id; own.Goods[plain] = 1; Open(Crafting.For("wood").Station); Check("at the workbench there is a plain piece to practice on", _carve!.Open.ContainsKey($"plain:{plain}")); Press(_carve.Open[$"plain:{plain}"]); Check($"which does nothing: {_carve.Told}", _carve.Told.Contains("does nothing") && !_carve.Begin.Disabled); await Run(0.4f); await Save("practice"); Press(_carve.Begin); Work(); await Run(2);
        Check("it counts as a practice rune", life.Counter(LiveCounters.RunesPracticed) == 1 && !own.Goods.ContainsKey(plain) && own.Goods["shard"] == 1); CloseCarving();
        GD.Print(bad == 0 ? "Runes: all good" : $"Runes: {bad} went wrong"); return bad == 0 ? 0 : 1;
    }
}
