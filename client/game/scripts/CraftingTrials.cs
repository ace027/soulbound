using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// "--crafting": gathers at every spot, works at every station, eats, takes gear apart, mends it and uses the new potions in the real world, and prints what worked. "--crafting-shots=FOLDER" saves pictures of it instead; "--only=NAME,NAME" for some of them.
/// "--gather-hours=2": walks from spot to spot for that many hours of play, with nobody in the way, and prints how much came of it.
/// </summary>
public partial class Main
{
    private bool _tryCrafting;
    private string? _craftingShots;

    private async void TryCrafting() { try { Closing.Quit(GetTree(), Asked("--gather-hours") is { } hours ? await GatherFor(double.Parse(hours, System.Globalization.CultureInfo.InvariantCulture)) : await PlayCrafting()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    /// <summary>Someone who does nothing but gather, always at the nearest thing that is there, and waits by the next one to grow back when nothing is.</summary>
    private async Task<int> GatherFor(double hours)
    {
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        _world.SetProcess(false); foreach (var c in _creatures) c.QueueFree(); _creatures.Clear(); var life = _fight.Life; var own = life.Belongings!; var got = new Dictionary<string, int>(); var picks = 0; double value = 0, walked = 0, waited = 0; var steps = 0; var stuck = 0;
        if (Asked("--with") is { } skills) foreach (var id in skills.Split(',')) life.Skills[id] = new SkillState { Id = id };
        _fight.Gathered += (id, find, _, _) => { picks++; foreach (var (what, n) in find.Goods) { got[what] = got.GetValueOrDefault(what) + n; value += Merchant.Pays(_content, _content.Materials[what]) * n; } own.Goods.Clear(); };
        var from = _fight.Time; var said = 1; var begun = _world.Age; double Now() => _world.Age - begun;
        async Task Step(Intent want) { WatchWork(want); _player.Step(Beat, want); _fight.Advance(Beat); _world.Age += Beat; if (++steps % 240 == 0) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); if (Now() >= said * 1800) { GD.Print($"after {said * 30} minutes: {picks} times, {got.Values.Sum()} units, worth {value:0} coin, {walked / 60:0.0} minutes walking, {waited / 60:0.0} waiting"); said++; } }
        var open = _growing.All.Where(s => !Dungeon.Under(s.At)).ToList();
        while (Now() < hours * 3600)
        {
            // The soonest to be had: the walk, or what is left until it is back.
            float Far(Growing.Spot s) => Growing.Gap(s, _player.Position); var next = open.MinBy(s => Math.Max(Far(s) / 5.2, s.Back - _world.Age))!; var last = _player.Position; var turn = 0f; var tries = 0; var since = 0f;
            while (Far(next) > next.Reach - 0.4f && Now() < hours * 3600)
            {
                var way = (next.At - _player.Position) with { Y = 0 }; way = way.Normalized().Rotated(Vector3.Up, turn); await Step(new Intent { Move = way, Sprint = Asked("--sprint") is not null }); walked += Beat; since += Beat;
                if (since > 0.7f) { since = 0; if (_player.Position.DistanceTo(last) < 1.2f) { tries++; turn = (tries % 2 == 0 ? 1 : -1) * Math.Min(2.6f, 0.7f + tries * 0.25f); } else turn = 0; last = _player.Position; }
                if (tries > 40) { stuck++; GD.Print($"stuck on the way to {next.Key} at {_player.Position}"); _player.Place(next.At + new Vector3(1.2f, 0.2f, 0), 0); break; }
            }
            while (!_growing.Here(next) && Now() < hours * 3600) { await Step(new Intent()); waited += Beat; }
            if (Now() >= hours * 3600) break;
            Pick(next); for (var i = 0; i < 400 && _fight.Gathering is not null; i++) await Step(new Intent()); if (_growing.Here(next)) { GD.Print($"could not pick {next.Key} from {_player.Position}, {Far(next):0.0} m away"); next.Back = _world.Age + 4800; stuck++; }
        }
        GD.Print($"GATHERED in {hours} hours: {picks} times, {got.Values.Sum()} units ({hours * 60 / Math.Max(1, got.Values.Sum()):0.00} minutes each), worth {value / hours:0} coin an hour at a stall; {walked / 60:0} minutes walking, {waited / 60:0} waiting; {string.Join(", ", got.OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Value}"))}");
        return stuck;
    }

    private async Task<int> PlayCrafting()
    {
        var bad = 0; var skipped = 0; var shots = _craftingShots; var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) break; if (shots is null || seconds - t < 0.3f || ++skipped % 12 == 0) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); } }
        async Task Once(Intent what, float seconds, Func<bool>? until = null) { var first = true; await Run(seconds, () => { var want = first ? what : new Intent(); first = false; return want; }, until); }
        void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        bool Wanted(string name) => shots is null || only is null || only.Contains(name) || name.EndsWith("-far") && only.Contains(name[..^4]);
        async Task Save(string name)
        {
            if (shots is null || !Wanted(name)) return;
            Directory.CreateDirectory(shots); GetViewport().Disable3D = _bag is not null; RenderingServer.RenderLoopEnabled = true;
            for (var i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(shots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false; GetViewport().Disable3D = false;
        }
        if (shots is not null) RenderingServer.RenderLoopEnabled = false;
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); await Run(0.3f); var life = _fight.Life; var own = life.Belongings!; double Full() => LifeEngine.Derive(life).MaxHp; var tick = _content.Config.Spec.Gathering.Seconds;
        void Quiet() { if (_craft is not null) CloseCraft(); if (_bag is not null) CloseBag(); foreach (var c in _creatures) c.Forget(); _fight.Advance(10); _fight.Advance(40); life.Hp = Full(); }
        void Push(Button? b, string what) { if (b is null) Check($"there is a button for {what}", false); else b.EmitSignal(BaseButton.SignalName.Pressed); }

        // Every spot: something stands there, a person can stand beside it, it is offered by name, and it can be taken.
        var names = new List<string>();
        foreach (var spot in _growing.All)
        {
            if (shots is not null && !Wanted(spot.Material)) continue;
            var side = Enumerable.Range(0, 16).Select(i => spot.At + Vector3.Right.Rotated(Vector3.Up, i * Mathf.Tau / 16) * (spot.Reach - 0.7f)).FirstOrDefault(p => Dungeon.Under(p) || _world.Free(new Vector2(p.X, p.Z), 0.35f) && (spot.Moves is null || _world.Land.NearRiver(new Vector2(p.X, p.Z)).Gap > Land.RiverWidth)); if (side == default) { Check($"{spot.Key} at {spot.At} can be reached", false); continue; }
            Quiet(); foreach (var c in _creatures) if (c.Position.DistanceTo(spot.At) < 45) c.MoveTo(Dungeon.Under(spot.At) ? _dungeon.Middle(0) : c.Position + new Vector3(0, 0, 60)); own.Goods.Clear();
            if (Dungeon.Under(spot.At)) { _dungeon.Visible = true; _world.Below = 1; } else { _dungeon.Visible = false; _world.Below = null; }
            Stand(side, Mathf.Atan2(spot.At.X - side.X, spot.At.Z - side.Z)); await Run(0.1f); var word = _hud.Offered; if (shots is not null) { await Run(0.4f); await Save(spot.Material); var off = side - spot.At; var from = _world.On(spot.At.X + off.X * 2.5f, spot.At.Z + off.Z * 2.5f); if (!Dungeon.Under(spot.At)) { Stand(from, Mathf.Atan2(spot.At.X - from.X, spot.At.Z - from.Z) + 0.5f); await Run(0.4f); await Save(spot.Material + "-far"); } continue; }
            Pick(spot); await Run(0.5f); var doing = _hud.Doing; await Run((float)tick, until: () => own.Goods.Count > 0); await Run(0.1f);
            if (word is null || !word.Contains(_offered) || own.Goods.GetValueOrDefault(spot.Material) != 1 || _growing.Here(spot) || spot.Look.Visible) Check($"{spot.Key} at {spot.At}: \"{word}\", {doing}, got {string.Join(", ", own.Goods)}, gone {!_growing.Here(spot)}, in peace {_fight.AtPeace}", false); else names.Add($"{word} ({spot.At.X:0}, {spot.At.Z:0})");
        }
        if (shots is null) Check($"all {_growing.All.Count} spots: {string.Join("; ", names)}", names.Count == _growing.All.Count); _world.Below = null; _dungeon.Visible = false;
        var wort = _growing.All.First(s => s.Material == "sunwort"); Vector3 By(Growing.Spot s) => s.At + new Vector3(1.2f, 0, 0);
        if (shots is null)
        {
            Quiet(); Stand(By(wort), 0); await Run(0.2f); Check($"what was taken isn't offered: {_hud.Offered ?? "nothing"}", _hud.Offered is null); var age = _world.Age; _world.Age += _content.Config.Spec.Gathering.GrowsBackDays * _world.Days.DayMinutes * 60 - 300; await Run(0.1f); Check("not before its time", !_growing.Here(wort)); _world.Age += 400; await Run(0.1f); Check("then it is back", _growing.Here(wort) && wort.Look.Visible);
            own.Goods.Clear(); await Once(new Intent { Use = true }, 0.1f); await Run(1); await Run(0.3f, () => new Intent { Move = Vector3.Right }); await Run(3); Check("walking off breaks it off, and the spot stays", own.Goods.Count == 0 && _growing.Here(wort) && _fight.Gathering is null);
            Stand(By(wort), 0); var boar = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0); await Run(0.1f); await Once(new Intent { Use = true }, 0.1f); _fight.Engage(boar.Foe); await Run(1.2f); _fight.FoeStrikes(boar.Foe, true); await Run(3); Check($"a blow breaks it off ({life.Hp:0} of {Full():0} health)", life.Hp < Full() && own.Goods.Count == 0 && _growing.Here(wort)); Check($"nothing is picked in a fight: {_hud.Offered ?? "nothing"}", _hud.Offered is null); Quiet();
        }

        if (shots is not null && Wanted("outside")) { Quiet(); var there = _stations.All.Where(s => s.Id == Crafting.Workbench).MaxBy(s => s.At.DistanceTo(_world.On(Land.Town.X, Land.Town.Y)))!.At; var from = _world.On(there.X - 2, there.Z - 8); Stand(from, Mathf.Atan2(there.X - from.X, there.Z - from.Z)); await Run(3); await Save("outside"); }

        if (shots is not null && (Wanted("deep-forge") || Wanted("deep-forge-bag"))) { var was = _race; _race = "dwarf"; BeginLife(Holding(null)); foreach (var c in _creatures) c.Forget(); _fight.Life.Belongings!.Goods["iron"] = 6; Stand(_world.On(60, 40), 0); await Run(0.3f); await Once(new Intent { Bag = true }, 0.4f); await Save("deep-forge-bag"); _bag!.Forge!.EmitSignal(BaseButton.SignalName.Pressed); await Run(0.4f); await Save("deep-forge"); CloseCraft(); _race = was; BeginLife(Holding(null)); life = _fight.Life; own = life.Belongings!; await Run(0.2f); }

        // Every station, by its key.
        foreach (var (id, goods, make) in new[] { (Crafting.Forge, "iron", "sword:iron"), (Crafting.Workbench, "oak", "oak_spoon"), (Crafting.BrewingTable, "sunwort", "healing_draught"), (Crafting.CookingFire, "boar_meat", "dish+boar_meat+apple") })
        {
            if (!Wanted(id) && !Wanted(id + "-page")) continue;
            var at = _stations.All.First(s => s.Id == id); Quiet(); own.Goods.Clear(); own.Goods[goods] = 9; own.Goods["shard"] = 2; own.Goods["apple"] = 3; own.Goods["linen"] = 4; own.Goods["wild_onion"] = 1; var front = at.At + at.Look.GlobalBasis.Z.Normalized() * 1.6f; Stand(front, Mathf.Atan2(at.At.X - front.X, at.At.Z - front.Z)); await Run(0.3f);
            Check($"{id} at {at.At} is offered: {_hud.Offered}", _hud.Offered == _content.Text("station", id, "key")); await Save(id); await Once(new Intent { Use = true }, 0.4f); if (_craft is null) { Check($"{id} opens", false); continue; }
            var one = _craft.Open.Find(o => o.What.Id == make); Push(one.On, make); await Run(0.1f); Check($"{one.What?.Id}: {_craft.Parts} || {_craft.Ways} || {string.Join(", ", _craft.Actions.Keys)}", _craft.Actions.ContainsKey("one") && _craft.Ways.Length > 20); Check($"how far along: {_craft.Rank.Replace("\n", " | ")}", _craft.Rank.Contains("rank 1"));
            Check($"every choice has its words in the button {string.Join(" | ", Ui.Spilling(_craft).SelectMany(b => b.FindChildren("*", "Label", true, false).Cast<Label>()).Select(l => l.Text))}", Ui.Spilling(_craft).Count == 0); await Save(id + "-page"); if (shots is not null) continue;
            var bag = own.Bag.Count; var goodsBefore = own.Goods.ToDictionary(); var time = _fight.Time; Push(_craft.Actions.GetValueOrDefault("one"), "one"); await Run(0.5f); Check($"the work has begun, and its materials are spent: {string.Join(", ", own.Goods)}", _fight.Work?.Id == make && own.Goods.GetValueOrDefault(goods) < 9); _craft.Close(); Check("the page can be left, and the work goes on", _craft is null && _fight.Work is not null);
            await Run(1); Check($"it is said over the bars: {_hud.Doing}", _hud.Doing != ""); await Run(700, until: () => _fight.Work is null); var made = own.Bag.Count - bag + own.Goods.Where(g => !goodsBefore.ContainsKey(g.Key)).Sum(g => g.Value); Check($"made after {_fight.Time - time:0} s of {one.What!.Minutes * 60:0}: {string.Join("; ", _hud.Finds)}", made == one.What.Count && Math.Abs(_fight.Time - time - one.What.Minutes * 60) < 2);
        }
        if (shots is not null && only is null) Check("pictures only", true);
        if (shots is null)
        {
            // Leaving the station, and coming back to what was begun.
            var bench = _stations.All.First(s => s.Id == Crafting.Workbench); var before = bench.At + bench.Look.GlobalBasis.Z.Normalized() * 1.6f; Quiet(); own.Goods.Clear(); own.Goods["linen"] = 1; Stand(before, 0); _station = bench; _fight.StartWork("bandage"); await Run(20); await Run(2, () => new Intent { Move = bench.Look.GlobalBasis.Z.Normalized() }); Check($"walking off stops the work: {_hud.Finds.LastOrDefault()}", _fight.Work is null && life.Begun.GetValueOrDefault("bandage") is > 18 and < 24);
            Stand(before, 0); await Run(0.2f); await Once(new Intent { Use = true }, 0.3f); var left = _craft?.Open.Find(o => o.What.Id == "bandage").On; Push(left, "bandage"); Push(_craft?.Actions.GetValueOrDefault("one"), "go on"); var since = _fight.Time; await Run(90, until: () => own.Goods.ContainsKey("bandage")); Check($"and it goes on where it was: {_fight.Time - since:0} s more for {own.Goods.GetValueOrDefault("bandage")} bandages, {_craft?.Told}", own.Goods.GetValueOrDefault("bandage") == 3 && _fight.Time - since < 42); if (_craft is not null) CloseCraft();

            // In the bag: eat, take apart, mend.
            Quiet(); own.Goods.Clear(); own.Bag.Clear(); own.Goods["dish+boar_meat+apple~crude"] = 1; own.Goods["repair_kit"] = 1; own.Bag.Add(new Gear { Kind = "sword", Material = "iron", Quality = "crude", Condition = 0.3 }); await Once(new Intent { Bag = true }, 0.3f); var full = Full();
            void Take(string part) => Push(_bag!.Open.LastOrDefault(o => o.Name.Contains(part)).On, part); void Do(string id) => Push(_bag!.Actions.GetValueOrDefault(id), id);
            Take("Boar and"); Do("use"); Check($"a dish: {full:0} to {Full():0} health", Full() / full is > 1.04 and < 1.06); Take("Iron Sword"); Check($"a worn sword in the bag: {string.Join(", ", _bag!.Actions.Keys)}", _bag.Actions.ContainsKey("salvage") && _bag.Actions.ContainsKey("kit")); Do("kit"); await Run(5); Check($"the page closes and the mending is shown: {_hud.Doing}", _bag is null && _hud.Doing.Contains("Iron Sword")); await Run(60); Check("a minute later the sword is whole and the kit gone", own.Bag[0].Condition == 1 && !own.Goods.ContainsKey("repair_kit"));
            await Once(new Intent { Bag = true }, 0.3f); Take("Iron Sword"); Do("salvage"); Check($"taken apart: {string.Join(", ", own.Goods)}", own.Bag.Count == 0 && own.Goods.GetValueOrDefault("iron") == 2); CloseBag();
            life.AteAtMinute = life.PlayMinutes - 500; await Run(0.1f); Check($"hunger is said: {_hud.State}", _hud.State.Contains("ungry")); life.AteAtMinute = life.PlayMinutes;

            // The new potions, by the belt's key.
            var foe = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0); var field = _world.On(-15, 25); async Task Drink(string id, float gap) { Quiet(); own.Goods.Clear(); own.Goods[id] = 1; foe.Reset(); foe.MoveTo(field); foe.Foe.Hp = foe.Foe.MaxHp; Stand(field + new Vector3(0, 0, -gap), 0); foe.Provoke(); await Run(0.3f); await Once(new Intent { Take = true }, 1.2f); }
            await Drink("swiftness", 20); Check($"Swiftness: {_hud.State}", _hud.State.Contains("Swift")); var start = _player.Position; await Run(1, () => new Intent { Move = Vector3.Left }); var fast = _player.Position.DistanceTo(start); Quiet(); _fight.Advance(40); Stand(start, 0); await Run(1, () => new Intent { Move = Vector3.Left }); Check($"{fast:0.0} m in a second instead of {_player.Position.DistanceTo(start):0.0}", fast / _player.Position.DistanceTo(start) is > 1.1f and < 1.25f);
            await Drink("smoke_bomb", 3); var spots = foe.Position; var hp = life.Hp; Check("a smoke bomb is gone at once", own.Goods.Count == 0 && !_fight.Sees(foe.Foe)); await Run(2, () => new Intent { Move = Vector3.Forward }); Check($"the boar stands in the smoke ({foe.Position.DistanceTo(spots):0.0} m) and hurts nobody", foe.Position.DistanceTo(spots) < 1.5f && life.Hp >= hp && _fight.InFight); await Run(4, until: () => foe.Position.DistanceTo(spots) > 1.5f); Check("then it comes on", foe.Position.DistanceTo(spots) > 1.5f);
            await Drink("unseen", 12); Check($"Unseen: {_hud.State}", _hud.State.Contains("Unseen")); spots = foe.Position; await Run(3); Check("no creature comes", foe.Position.DistanceTo(spots) < 1.5f && _fight.InFight); await Run(12, until: () => foe.Position.DistanceTo(spots) > 1.5f); Check("until it wears off", foe.Position.DistanceTo(spots) > 1.5f);
            await Drink("sleep_pollen", 3); Check($"Sleep Pollen: {_hud.FoeAils}", _hud.FoeAils.Contains("sleep", StringComparison.OrdinalIgnoreCase)); await Drink("iron_skin_tonic", 20); Check($"Iron-skin Tonic: {_hud.State}", _hud.State.Contains("Iron skin"));
            _fight.Advance(60); await Drink("cooling_draught", 20); Quiet(); foe.Reset(); Stand(before, 0); await Run(0.3f); await Once(new Intent { Bag = true }, 0.3f); Check($"Cooling Draught: {_bag?.Intro}", _fight.PreparedFor is > 39 and <= 40 && (_bag?.Intro.Contains("40 more minutes") ?? false)); CloseBag();
        }
        GD.Print(bad == 0 ? "Gathering and crafting work as they should." : $"{bad} things went wrong."); return bad;
    }
}
