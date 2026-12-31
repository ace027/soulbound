using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--crafts": treats the player's own wound and a companion's, brews two potions as one, puts a bolt into a trap, eats a Gourmet's dish and works as a Master Smith, by the same keys and pages a player uses, and prints what worked.</summary>
public partial class Main
{
    private bool _tryCrafts;

    private async void TryCrafts() { try { Closing.Quit(GetTree(), await PlayCrafts()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlayCrafts()
    {
        var bad = 0; var beats = 0; void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) break; if (seconds < 20 || ++beats % 8 == 0) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); } }   // most of a long work goes by without a frame of its own
        async Task Once(Intent want, float after = 0.1f) { await Run(Beat, () => want); await Run(after); }
        void Push(Button? b, string what) { if (b is null) Check($"there is a button for {what}", false); else b.EmitSignal(BaseButton.SignalName.Pressed); }
        _chance = new SavedLuck(3); BeginLife(Holding(null)); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); _world.Hold = new SkyNow(12, Weather.Clear, Weather.Clear, 1); await Run(0.3f);
        var life = _fight.Life; var own = life.Belongings!; double Full() => LifeEngine.Derive(life).MaxHp; int Slot(string id) => _fight.SkillBar.ToList().IndexOf(id) + 1;
        void Grow(string from, string into, int level = 1) { life.Skills.Remove(from); life.Growth.UsedUp[from] = new(10, into); life.Skills[into] = new SkillState { Id = into, Level = level, LastUsedMinute = life.ClockMinutes }; }
        var boar = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0); var field = boar.Position; var away = field + new Vector3(180, 0, 0); foreach (var c in _creatures) if (c.Room < 0 && c.Position.DistanceTo(field) < 80) c.MoveTo(c.Position + new Vector3(180, 0, 0));
        void Fresh(Vector3 where, float yaw = 0) { _fight.Sneak(false); _fight.Advance(60); life.Hp = Full(); _fight.Dangers?.Clear(); _player.Place(_world.On(where.X, where.Z), yaw); _camera.Yaw = yaw; }
        async Task Calm() { boar.Forget(); boar.MoveTo(away); await Run(25, until: () => !_fight.InFight); }

        // The deed, with bandages, and then First Aid on oneself.
        double before;
        life.Bump(LiveCounters.WoundsTreated, 3); own.Goods.Clear(); own.Goods["bandage"] = 2; Fresh(field); boar.Reset(); boar.MoveTo(field + new Vector3(0, 0, 2)); boar.Provoke(); await Run(10, until: () => life.Hp < Full() - 2); await Calm(); life.Hp = Full() * 0.4; before = life.Hp; var treated = life.Counter(LiveCounters.WoundsTreated);
        await Once(new Intent { Take = true }, 6); Check($"a bandage on a real wound counts: {before:0} to {life.Hp:0} health, {own.Goods.GetValueOrDefault("bandage")} left, {treated} to {life.Counter(LiveCounters.WoundsTreated)}", life.Counter(LiveCounters.WoundsTreated) == treated + 1);
        Teach(life, "first_aid"); Fresh(field); _fight.FillWill(); await Run(0.1f); Check("First Aid is on the bar", Slot("first_aid") > 0); await Once(new Intent { Skill = Slot("first_aid") }); Check("without a wound nothing begins", _fight.Treating is null);
        life.Hp = Full() * 0.4; _fight.FillWill(); before = life.Hp; await Once(new Intent { Skill = Slot("first_aid") }, 0.3f); Check($"the hands are on the wound: {_hud.Doing}", _fight.Treating == "first_aid" && _hud.Doing.Contains("First Aid")); await Run(5); Check($"it gives health: {before:0} to {life.Hp:0} of {Full():0}", life.Hp > before + Full() * 0.05);

        // On a companion.
        Teach(life, "animal_taming"); var luck = new SavedLuck(1); for (var i = 0; _fight.Pack.Companions.Count == 0 && i < 60; i++) _fight.Pack.Tame($"trial {i}", _content.Creatures["dire_boar"], 1, luck); await Run(0.3f); Check("a companion is there", _beasts.Count == 1); if (_beasts.Count == 0) return 1;
        Fresh(field); var mine = _beasts[0]; mine.Stand(_player.Position + _player.Facing * 1.6f, 0); mine.Beast.Health = 0.4; _fight.FillWill(); await Once(new Intent { Skill = Slot("first_aid") }, 0.2f); Check("the hands are on the companion", _fight.Treating == "first_aid"); await Run(5); Check($"it is better: 40% to {mine.Beast.Health:P0}", mine.Beast.Health > 0.45);
        Grow("first_aid", "healer"); Fresh(field + new Vector3(12, 0, 0)); life.Hp = Full() * 0.4; mine.Beast.Health = 1; before = life.Hp; _fight.FillWill(); await Run(0.1f); await Once(new Intent { Skill = Slot("healer") }, 0.3f); var began = _fight.Treating == "healer"; await Run(8); Check($"Healer: {before:0} to {life.Hp:0} of {Full():0}", began && life.Hp > before + Full() * 0.05); foreach (var b in _fight.Pack.Companions.ToList()) _fight.Pack.Release(b); await Run(0.2f);

        // Two potions as one, on the page.
        Grow("alchemy", "grand_alchemist", 10); own.Goods.Clear(); own.Goods["sunwort"] = 1; own.Goods["swiftgrass"] = 1; own.Goods["shard"] = 2; var table = _stations.All.First(s => s.Id == Crafting.BrewingTable); var front = table.At + table.Look.GlobalBasis.Z.Normalized() * 1.6f; Fresh(front); Stand(front, Mathf.Atan2(table.At.X - front.X, table.At.Z - front.Z)); await Run(0.3f); await Once(new Intent { Use = true }, 0.4f); Check("the brewing table opens", _craft is not null); if (_craft is null) return 1;
        Push(_craft.Open.Find(o => o.What.Id == "healing_draught").On, "Healing Draught"); Push(_craft.Actions.GetValueOrDefault("with"), "brewing it with another"); var mix = Crafting.Mix(_content, "healing_draught", "swiftness")!; Push(_craft.Open.Find(o => o.What.Id == mix.Id).On, _content.Name("material", mix.Makes)); Push(_craft.Actions.GetValueOrDefault("one"), "one"); await Run(0.2f); Check($"it is being brewed: {_hud.Doing}", _fight.Work?.Id == mix.Id); await Run((float)mix.Minutes * 60 + 5, until: () => _fight.Work is null); if (_craft is not null) CloseCraft();
        var potion = own.Goods.Keys.FirstOrDefault(k => _content.Materials[k].Mixed is not null); Check($"one potion out of two: {(potion is null ? "none" : _content.Name("material", potion))}", potion is not null); if (potion is not null) { own.Goods.Clear(); own.Goods[potion] = 1; Fresh(field); life.Hp = Full() * 0.3; before = life.Hp; await Run(0.1f); await Once(new Intent { Take = true }, 1.5f); Check($"it does both: {before:0} to {life.Hp:0} health, {_hud.State}", life.Hp > before && _fight.MoveMultiplier > 1); }

        // A bolt in a trap.
        Grow("trap_making", "trap_master"); Teach(life, "ember_bolt"); own.Goods.Clear(); own.Goods["spike_trap"] = 1; own.Goods["shard"] = 2; Fresh(field); await Once(new Intent { Bag = true }, 0.3f); Push(_bag!.Open.LastOrDefault(o => o.Name.Contains("Spike Trap")).On, "the trap"); Check($"the bag says which bolt it takes: {_bag.What}", _bag.What.Contains("Ember Bolt")); CloseBag();
        await Run(0.2f); await Once(new Intent { Take = true }, 3.3f); Check($"it lies there with its bolt, for a shard: {own.Goods.GetValueOrDefault("shard")} left", _fight.Traps.Count == 1 && _fight.Traps[0].Bolt == "ember_bolt" && own.Goods.GetValueOrDefault("shard") == 1); boar.Reset(); boar.MoveTo(_player.Position + _player.Facing * 9); boar.Foe.Hp = boar.Foe.MaxHp; boar.Provoke(); var hp = boar.Foe.Hp; await Run(6, until: () => _fight.Traps.Count == 0); await Run(0.1f); Check($"it strikes and holds: {hp - boar.Foe.Hp:0} of {hp:0}", _fight.Traps.Count == 0 && boar.Foe.Hp < hp); await Calm();

        // A Gourmet's dish, on the bag's page.
        Grow("cooking", "gourmet"); const string dish = "dish+boar_meat+apple"; own.Goods.Clear(); own.Goods[dish] = 3; life.Counters.Remove(LiveCounters.WoundsTreated); async Task Open() { if (_bag is not null) CloseBag(); await Once(new Intent { Bag = true }, 0.3f); Push(_bag!.Open.LastOrDefault(o => o.Name.Contains("Boar and")).On, "the dish"); }
        Fresh(field); await Open(); var first = _fight.Lending; Check($"the dish says what it lends: {_bag!.What}", first is null ? _bag.What.Contains("There is none") : _bag.What.Contains(_content.Name("skill", first)));
        foreach (var s in new[] { "sprint", "night_vision" }.Where(s => !LifeEngine.Knows(life, s))) if (_content.Skills[s].Unlock is [{ Counter: { } n }, ..]) life.Bump(n, 1); await Open(); Check($"what can be lent: {string.Join(", ", _fight.Lendable)}", _fight.Lendable.Count > 1); first = _fight.Lending; Push(_bag!.Actions.GetValueOrDefault("lends"), "another skill"); var second = _fight.Lending; Check($"another one can be picked: {first}, then {second}", second is not null && second != first);
        await Open(); Push(_bag!.Actions.GetValueOrDefault("use"), "eating"); await Run(0.2f); Check($"and eating lends it: {_fight.Powers.Lent?.Skill}", _fight.Powers.Lent?.Skill == second && life.Meal is not null && !life.Skills.ContainsKey(second!)); if (_bag is not null) CloseBag();

        // Saved and opened again.
        async Task Again() { var bytes = Now().Write(_content); var age = _world.Age; _away = 0; PickUpFrom(SavedGame.Read(_content, bytes)); for (var i = 0; i < 8; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); for (var i = 0; i < 8 && _resuming is not null; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); _world.Age = age; }
        await Again(); Check($"a saved game keeps the plate: {_fight.Powers.Lent?.Skill}, next {_fight.Lending}", _fight.Powers.Lent?.Skill == second); life = _fight.Life; own = life.Belongings!;

        // A Master Smith.
        Grow("smithing", "master_smith", 10); foreach (var id in new[] { "tailoring", "carpentry", "herbalism", "mining" }) life.Skills[id] = new SkillState { Id = id, Level = 10, LastUsedMinute = life.ClockMinutes }; var rare = _content.Materials.Values.First(m => m is { Kind: "metal", Grade: "rare" }).Id; var sword = _content.Recipes[$"sword:{rare}"]; own.Goods.Clear(); own.Bag.Clear(); foreach (var (id, n) in sword.Takes) own.Goods[id] = n; if (sword.Learn is { } learn) life.AddDistinct(Crafting.Learned, learn);
        var forge = _stations.All.First(s => s.Id == Crafting.Forge); front = forge.At + forge.Look.GlobalBasis.Z.Normalized() * 1.6f; Fresh(front); Stand(front, Mathf.Atan2(forge.At.X - front.X, forge.At.Z - front.Z)); await Run(0.3f); await Once(new Intent { Use = true }, 0.4f); Check("the forge opens", _craft is not null); if (_craft is null) return 1;
        Push(_craft.Open.Find(o => o.What.Id == sword.Id).On, sword.Id); Check($"its page: {_craft.Ways}", _craft.Ways.Contains("asterwork")); Push(_craft.Actions.GetValueOrDefault("one"), "one"); await Run((float)sword.Minutes * 60 + 5, until: () => _fight.Work is null); Check($"made: {string.Join(", ", own.Bag.Select(g => $"{g.Quality} {g.Kind} of {g.Material}"))}", own.Bag.Count == 1 && own.Bag[0].Quality is "masterwork" or "fine");
        GD.Print(bad == 0 ? "Healing and crafts work as they should." : $"{bad} things went wrong."); return bad == 0 ? 0 : 1;
    }
}
