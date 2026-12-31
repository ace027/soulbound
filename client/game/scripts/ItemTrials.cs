using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// "--items": finds, wears, sells, lays down and breaks things in the real world, with every kind of weapon, and prints what worked. "--item-shots=FOLDER" saves pictures of the pages and the weapons instead; "--only=NAME,NAME" for some of them.
/// "--weapon=KIND": a test start holds this weapon instead of a sword, so the test bot can play with it.
/// "--carry=iron:20,oak:5": and it has these in its bag.
/// </summary>
public partial class Main
{
    private bool _tryItems;
    private string? _itemShots;

    /// <summary>The weapon a life that is never asked begins with, or null for the first one.</summary>
    private Gear? Given() => Asked("--weapon") is { } kind ? Outfit.FirstWeapons(_content).Find(g => g.Kind == kind) ?? throw new ArgumentException($"No life begins with a {kind}.") : null;

    private async void TryItems() { try { Closing.Quit(GetTree(), await PlayItems()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlayItems()
    {
        const float beat = 1 / 60f; var bad = 0; var skipped = 0; var shots = _itemShots; var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        async Task<bool> Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null)
        {
            for (var t = 0f; t < seconds - 1e-4f; t += beat) { Tick(beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) return true; if (shots is null || seconds - t < 0.3f || ++skipped % 12 == 0) await Frame(); }   // every frame is slow without a graphics card, so for pictures most steps share one
            return until is null;
        }
        void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        bool Wanted(string name) => shots is null || only is null || only.Contains(name);   // pictures skip what they don't show, because every step is slow without a graphics card
        async Task Save(string name)
        {
            if (shots is null || only is not null && !only.Contains(name)) return;
            Directory.CreateDirectory(shots); GetViewport().Disable3D = _bag is not null || _arming is not null; RenderingServer.RenderLoopEnabled = true;   // a page covers the world, which is slow to draw without a graphics card
            for (var i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(shots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false;
        }
        Belongings Own() => _fight.Life.Belongings!; void Heal() => _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp;
        void Calm() { foreach (var c in _creatures) c.Forget(); _fight.Advance(10); _fight.Advance(30); Heal(); }   // twice: whatever still bled has stopped by then
        Gear Piece(string kind, string? material = null, string quality = "standard", string? aspect = null) => new() { Kind = kind, Material = material ?? Outfit.FirstWeapons(_content).Find(g => g.Kind == kind)?.Material ?? "iron", Quality = quality, Aspect = aspect };
        void Take(Gear g) { Own().Bag.Add(g); if (_fight.Wear(g) != ItemUse.Done) Check($"{g.Kind} can be used", false); }
        async Task Press(Intent once, Func<bool> until, float most = 1) { var first = true; await Run(most, () => { var want = first ? once : new Intent(); first = false; return want; }, until); }
        void Pick(string name) { var b = _bag!.Open.FindLast(o => o.Name == name).On; if (b is null) Check($"{name} is on the page: {string.Join(", ", _bag.Open.Select(o => o.Name))}", false); else b.EmitSignal(BaseButton.SignalName.Pressed); }
        void Do(string id) { if (_bag!.Actions.GetValueOrDefault(id) is { } b) b.EmitSignal(BaseButton.SignalName.Pressed); else Check($"{id} can be done, not only {string.Join(", ", _bag.Actions.Keys)}", false); }
        if (shots is not null) RenderingServer.RenderLoopEnabled = false;
        await Frame(); await Frame(); await Run(0.3f); var boar = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0); var field = boar.Position;

        // The first weapon.
        Creature Fresh(float gap, double hp = 4000) { Calm(); boar.MoveTo(field); boar.Reset(); boar.MoveTo(field); boar.Foe.Hp = hp; Stand(field + new Vector3(0, 0, -gap), 0); return boar; }
        var life = Holding(null); Gear? got = null; Arm(life, false, () => got = life.Belongings!.Main); Check($"a new life is asked for one of {_arming?.Choices.Count} weapons, and can't go on without one", _arming is { Take.Disabled: true, Choices.Count: 17 }); Check("the button that takes it is on the screen", _arming!.Take.GetGlobalRect().End.Y < GetViewport().GetVisibleRect().Size.Y); await Run(0.6f); Check("every card holds its words", Ui.Spilling(_arming!).Count == 0); await Save("first-weapon");
        _arming!.Choices[2].EmitSignal(BaseButton.SignalName.Pressed); await Run(beat); _arming.Take.EmitSignal(BaseButton.SignalName.Pressed); await Run(beat); Check($"it wakes with a {got?.Kind} and a {life.Belongings?.Suit?.Kind}", _arming is null && got?.Kind == "spear" && life.Belongings!.Suit!.Kind == "jerkin");
        var slime = LifeEngine.Create(_content, _content.Races["slime"], 0); var went = false; Arm(slime, false, () => went = true); Check("a Slime isn't asked", _arming is null && went);

        // From the side, because the player's own back hides what is in the hand.
        async Task Aside(string name) { var at = _player.Position + Vector3.Up * 1.0f * _player.Tall; _camera.Look(at + _player.GlobalBasis.X * -3.0f + _player.GlobalBasis.Z * 1.2f + Vector3.Up * 0.3f, at, 42); await Save(name); _camera.Release(); }

        // A fight with each kind of weapon.
        foreach (var kind in new[] { "sword", "warhammer", "spear", "bow", "wraps", "staff", "wand" })
        {
            if (!Wanted(kind)) continue;
            Fresh(kind == "bow" ? 15 : 2.6f); Take(Piece(kind, aspect: _content.Gear[kind].Focus ? "fire" : null)); var hits = 0; var steps = 0; var staggered = false; var gone = 0f; var last = boar.Foe.Hp; var began = _fight.Time;
            if (shots is not null) { await Run(2, () => new Intent { Attack = true }, () => _fight.CurrentSwing is { Step: 0 } s && _fight.Time - began > 0.18); await Aside(kind); continue; }
            await Run(kind == "bow" ? 1.0f : 6, () => new Intent { Attack = true }, () => { Heal(); if (_fight.CurrentSwing is { } s) steps = Math.Max(steps, s.Step); if (boar.Foe.Hp < last) { hits++; last = boar.Foe.Hp; gone = Math.Max(gone, boar.Position.DistanceTo(_player.Position)); } staggered |= boar.Dazed; return false; });
            if (kind == "bow") { Check($"an arrow is under way or has landed: {hits} hits at {gone:0.0} m", hits > 0 && gone > 9); await Run(4, () => new Intent { Attack = true }, () => { Heal(); return false; }); }
            else Check($"{kind}: {hits} hits in 6 s for {4000 - boar.Foe.Hp:0}, whole chains {steps == 2}, throws it off balance {staggered}", hits >= 3 && steps == 2 && staggered == (kind == "warhammer"));
        }
        Calm(); Take(Piece("sword")); Take(Piece("shield", "oak")); Fresh(3); boar.Provoke(); await Run(0.7f, () => new Intent { Guard = true }); Check("sword and shield", Own().Main!.Kind == "sword" && Own().Off!.Kind == "shield" && _fight.Guarding); if (Wanted("shield")) await Aside("shield"); Calm(); _fight.TakeOff(Own().Off!);

        // Nothing passes a wall, and an arrow at someone who can't answer does nothing.
        Fresh(12); boar.Foe.Hp = boar.Foe.MaxHp; Take(Piece("bow", "oak")); boar.MoveTo(_world.On(0, 14)); Stand(_world.On(0, 5), 0); await Run(1.5f, () => new Intent { Attack = _bolts.Flying == 0, Aim = Vector3.Back }); await Run(1, until: () => _bolts.Flying == 0); Check("no arrow hurts a boar from the shrine", boar.Foe.Hp >= boar.Foe.MaxHp);

        // What a fight leaves.
        Fresh(2.4f, 0.1); Take(Piece("sword")); Own().Goods.Clear(); Own().Bag.Clear(); var coin = Own().Coin; await Run(3, () => new Intent { Attack = boar.Solid }, () => Own().Coin > coin); Check($"a boar leaves {Own().Coin - coin} coin, and it is said: {string.Join("; ", _hud.Finds)}", Math.Abs(Own().Coin - coin - _content.Config.Spec.Economy.CreatureCoin["common"]) < 1 && _hud.Finds.Count > 0); await Run(0.4f); await Save("loot");

        // Too heavy: it stays, can be seen, waits a day of the world, and can be picked up.
        Calm(); Stand(_world.On(60, 40), 0); await Run(0.2f); Own().Goods["iron"] = 73; var heavy = new Find { Coin = 5 }; heavy.Add("oak", 3); heavy.Gear.Add(Piece("plate")); OnLoot(heavy, _fight.Take(heavy), AtFeet());
        Check($"what is too heavy lies here: {_hud.Finds[^1]}", _piles.Count == 1 && _piles.All.First().What is { Coin: 0, Gear.Count: 1 }); await Run(0.2f); Check("and it says so where it lies", _hud.Offered == _hud.Word("pile.still"));
        var from = _player.Position; await Run(1.5f, () => new Intent { Move = Vector3.Right, Sprint = true }); var slow = _player.Position.DistanceTo(from); await Press(new Intent { Dodge = true, Move = Vector3.Right }, () => _fight.Dodging, 0.3f); Check($"overloaded, no sprint ({slow:0.0} m in 1.5 s) and no dodge", slow < 5.6f && !_fight.Dodging); Check($"and the screen says so: {_hud.Heavy}", _hud.Heavy.Contains("can't sprint or dodge")); await Save("heavy");
        Own().Goods["iron"] = 2; Stand(from, 0); await Run(0.2f); Check($"lighter, it can be picked up: {_hud.Offered}", _hud.Offered == _hud.Word("pile")); Check("nothing is said about the weight any more", _hud.Heavy == ""); await Save("pile"); await Press(new Intent { Use = true }, () => _piles.Count == 0); Check("and it comes along", Own().Bag.Exists(g => g.Kind == "plate") && _piles.Count == 0);

        // The page.
        await Press(new Intent { Bag = true }, () => _bag is not null); Check("the page opens", _bag is not null); if (_bag is null) return 1;
        var age = _world.Age; await Run(0.4f); Check("the world waits while it is open", _world.Age == age); await Save("belongings"); Pick("Iron Plate"); Check($"it can be worn, taken apart or laid down: {string.Join(", ", _bag.Actions.Keys)}", _bag.Actions.Keys.SequenceEqual(["wear", "salvage", "drop"])); await Save("belongings-picked"); var jerkin = Own().Suit; Do("wear"); Check("plate goes on and what was worn into the bag", Own().Suit!.Kind == "plate" && (jerkin is null || Own().Bag.Contains(jerkin))); Pick("Iron Plate"); Do("off"); Check("and off again", Own().Suit is null && Own().Bag.Exists(g => g.Kind == "plate"));
        Pick("Iron Plate"); Do("drop"); Pick("Iron"); Do("drop"); Do("drop"); Check("things are laid down in one place", _piles.Count == 1 && _piles.All.First().What is { Gear.Count: 1 } down && down.Goods["iron"] == 2 && !Own().Goods.ContainsKey("iron")); _bag.Close(); if (_bag is not null) _bag.Close(); Check("back steps out", _bag is null);
        _world.Age += _world.Days.DayMinutes * 60 - 5; await Run(0.2f); var still = _piles.Count; _world.Age += 10; await Run(0.2f); Check($"they lie there for a whole day ({still}), and then are gone ({_piles.Count})", still == 1 && _piles.Count == 0);

        // A foe near keeps the page shut.
        Fresh(4); boar.Provoke(); await Run(0.1f); await Press(new Intent { Bag = true }, () => _bag is not null, 0.2f); Check("not with a foe after them", _bag is null); Calm();

        // A market stall.
        foreach (var c in _creatures) if (c.Kind == Kind.Battlemage) c.MoveTo(_world.On(Land.Town.X, Land.Town.Y + 40)); var spot = Town.Stalls[1]; var front = Vector2.FromAngle(Mathf.DegToRad(-Town.StallTurns[1] + 90)); Vector3 At(float far) { var p = spot + front * far; var land = _world.On(p.X, p.Y); return land with { Y = _world.Floor(land + Vector3.Up) }; }
        _fight.Life.Standings["the_crown"].Now = 20;   // from Trusted on, the listed price
        Stand(At(2.6f), Mathf.Atan2(-front.X, -front.Y)); await Run(0.3f); Check($"a stall offers: {_hud.Offered}", _hud.Offered == _hud.Word("trade")); await Save("stall-in-town"); Own().Coin = 180; Own().Goods["beast_hide"] = 3; Own().Bag.Clear(); Own().Bag.Add(Piece("jerkin", "iron")); Own().Bag[0].Condition = 0.5; Own().Main!.Condition = 0;
        await Press(new Intent { Use = true }, () => _bag is not null); if (_bag is null) { Check("the stall opens", false); return 1; } await Run(0.4f); await Save("stall");
        Pick("Oak Bow"); await Save("stall-buying"); Do("buy"); Check($"a bow for 100: {Own().Coin} coin left", Own().Coin == 80 && Own().Bag.Exists(g => g.Kind == "bow")); Do("buy"); Check($"a second one can't be paid: {_bag.Told}", Own().Coin == 80 && _bag.Told.Contains("20")); _bag.Close();
        Pick("Beast Hide"); Do("sell"); Do("sell_all"); Check($"hides are sold for {Own().Coin - 80}", !Own().Goods.ContainsKey("beast_hide") && Own().Coin == 80 + 3 * Merchant.Pays(_content, _content.Materials["beast_hide"])); coin = Own().Coin; Pick("Iron Jerkin"); Do("sell"); Check($"a half worn jerkin for {Own().Coin - coin}", Own().Coin - coin == 20);
        coin = Own().Coin; Pick("Iron Sword"); Check($"a worn sword is only repaired here: {string.Join(", ", _bag.Actions.Keys)}", _bag.Actions.Keys.SequenceEqual(["repair"])); Do("repair"); Check($"a broken sword is whole for {coin - Own().Coin}", Own().Main!.Condition == 1 && coin - Own().Coin == 25); while (_bag is not null) _bag.Close();

        // A blade gives out, but can still be used.
        if (Wanted("broken")) {
        Fresh(2.4f); Take(Piece("sword")); Own().Main!.Condition = 0.0001; var broke = false; _fight.Broke += _ => broke = true; await Run(2, () => new Intent { Attack = true }, () => broke); var was = boar.Foe.Hp; await Run(3, () => new Intent { Attack = true }, () => { Heal(); return boar.Foe.Hp < was; }); Own().Suit = Piece("jerkin", "leather"); Own().Suit!.Condition = 0; await Run(0.1f); Check($"a worn blade breaks and still cuts, and what is broken stays on the screen: {_hud.Broken.Replace('\n', ';')}", broke && boar.Foe.Hp < was && _hud.Broken.Contains("Iron Sword") && _hud.Broken.Split('\n').Length == 2); await Save("broken");
        }

        // Spells come apart in plate.
        if (shots is null) {
        Calm(); TrainSpells(_fight.Life); Stand(_world.On(60, 40), 0); Take(Piece("plate")); var lost = 0; var off = 0; _fight.Fizzled += () => lost++; _player.BrokeOff += () => off++; var thrown = _cast; for (var i = 0; i < 60 && lost == 0; i++) { _fight.Life.Motes = _fight.MaxMotes; await Run(0.6f, () => new Intent { Skill = _fight.Casting ? 0 : 1 }); } Check($"in plate a spell comes apart after {_cast - thrown} good ones", lost == 1 && _cast > thrown);
        }

        // A Goblin is turned away, and told why.
        _race = "goblin"; BeginLife(Holding(null)); await Frame(); await Run(0.2f); foreach (var c in _creatures) if (c.Kind == Kind.Battlemage) c.MoveTo(_world.On(Land.Town.X, Land.Town.Y + 400)); Stand(At(2.6f), 0); await Run(0.2f); await Press(new Intent { Use = true }, () => _bag is not null); Check($"a Goblin is told: {_bag?.Refused}", _bag?.Refused?.Length > 20); await Run(0.4f); await Save("refused"); _bag?.Close();
        _race = "slime"; BeginLife(Holding(null)); await Run(0.2f); await Press(new Intent { Bag = true }, () => _bag is not null); await Run(0.4f); await Save("slime"); Check("a Slime has a page too, and holds nothing", _bag is not null && !Own().All.Any()); _bag?.Close();
        GD.Print(bad == 0 ? "All of the items work." : $"{bad} things went wrong."); return bad == 0 ? 0 : 1;
    }
}
