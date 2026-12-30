using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Things in the played game: the first weapon, what is found and what stays behind, the page for them, and the market stalls. <see cref="LiveCombat"/> and <see cref="Outfit"/> decide what they do.</summary>
public partial class Main
{
    private Piles _piles = null!;
    private BagScreen? _bag;
    private ArmScreen? _arming;
    private double _fizzledAt = double.NegativeInfinity;

    private void BeginThings(LifeState life)
    {
        Outfit.Begin(life, Given());   // only for a life that was never asked: the test bot, the test starts, and bodies that can't hold anything
        if (Asked("--outfit") is { } good && life.Belongings is { Main: { } first } worn)
        {
            worn.Main = new Gear { Kind = first.Kind, Material = first.Material, Aspect = first.Aspect, Quality = good }; worn.Suit = new Gear { Kind = "jerkin", Material = worn.Suit?.Material ?? "leather", Quality = good }; if (_content.Gear[first.Kind].Hands == 1) worn.Off = new Gear { Kind = "shield", Material = "iron", Quality = good };
            foreach (var rune in Asked("--carved")?.Split(',') ?? []) { var on = worn.Worn.First(g => (g.In?.Runes.Count ?? 0) < _fight.RuneSlots(g)); Imbued.Carve(_content, on, rune); }
        }
        if (life.Belongings is { } bag) foreach (var thing in Asked("--carry")?.Split(',') ?? []) { var (id, count) = (thing.Split(':')[0], thing.Contains(':') ? int.Parse(thing.Split(':')[1]) : 1); bag.Goods[_content.Materials[id].Id] = bag.Goods.GetValueOrDefault(id) + count; }
        if (Asked("--held")?.Split(':') is { } held && life.Belongings?.Main is { } arm) { Imbued.Give(arm, _content.Skills[held[0]].Id, "crystal", held.Length > 1 ? int.Parse(held[1]) : _content.Imbuing.Enchanting.Charges); life.BarOrder.Insert(0, LiveCombat.MainCharge); }
        _piles?.QueueFree(); AddChild(_piles = new Piles()); _piles.Setup(_world, _fight);
        BeginBreaking();
        _player.Loosed += (shot, from, way, to) => _bolts.Shoot(shot, from, way, to, _player.Told); _bolts.Struck += (by, shot, damage, at) => OnArrow(by, shot.Step, shot.Counter, damage, at);
    }

    private void BeginBreaking()
    {
        _fight.Broke += g => { _hud.Notice("broke", Things.Name(_content, g)); GD.Print($"The {g.Kind} broke after {_fight.Time:0} seconds."); };
        _fight.Fizzled += () => { _fizzledAt = _fight.Time; _effects.Number(_player.Position + Vector3.Up * 1.9f * _player.Tall, _hud.Word("skill.came_apart"), new Color("d5def2"), 0.45f); };
    }

    // ---- the first weapon ----------------------------------------------------------------

    /// <summary>Ask a life for its weapon, unless it has things already or can't hold any, and then go on with it.</summary>
    /// <param name="old">It was saved before there were things.</param>
    private void Arm(LifeState life, bool old, Action then)
    {
        if (life.Belongings is not null || _bot is not null || !Outfit.CanHold(life)) { then(); return; }
        GetViewport().Disable3D = true; AddChild(_arming = new ArmScreen()); _arming.Setup(_content, old); Hold(false);
        _arming.Taken += gear => { _arming!.QueueFree(); _arming = null; GetViewport().Disable3D = false; Outfit.Begin(life, gear); then(); };
    }

    /// <summary>For the tests: begin with the first weapon, if one is being asked for.</summary>
    private void TakeAny() { if (_arming is null) return; _arming.Choices[0].EmitSignal(BaseButton.SignalName.Pressed); _arming.Take.EmitSignal(BaseButton.SignalName.Pressed); }

    // ---- what is found ---------------------------------------------------------------------

    /// <summary>Say what came along, and lay down what was too heavy. Coin always comes along.</summary>
    private void OnLoot(Find found, Find tooHeavy, Vector3 at)
    {
        if (found.Empty) return;
        _hud.Found(Things.Lines(_content, found)); if (tooHeavy.Empty) return;
        _hud.Found([Ui.Word(_content, "found.left", Things.Listed(_content, tooHeavy))]); _piles.Lay(tooHeavy, at);
    }

    private void OnFound(string what)
    {
        if (what == "core") Unties(); else _hud.Notice("chest"); var (found, left) = _fight.Plunder(what == "core", _den?.Plan.Core, _den?.Plan.Id ?? "old ruin"); OnLoot(found, left, AtFeet());
    }

    private Vector3 AtFeet() => _player.Position with { Y = _player.Position.Y - Math.Max(0, _player.Lift) };

    private (string Word, Action Use)? OfferPile(bool fits)
    {
        if (_fight.InFight || _piles.Near(_player.Position) is not { } near || near.Fits != fits) return null;
        if (_link is { } link && fits) { var number = _piles.Number(near.What); if (_fight.Gifts.Appraises) _offered = Things.Coin(Things.Worth(_content, near.What)); return (_fight.Gifts.Appraises ? "pile.worth" : "pile", () => { link.Press(Press.PickUp, number); }); }
        if (fits && _fight.Gifts.Appraises) _offered = Things.Coin(Things.Worth(_content, near.What));
        return fits ? (_fight.Gifts.Appraises ? "pile.worth" : "pile", () => _hud.Found(Things.Lines(_content, _piles.PickUp(near.What)))) : ("pile.still", () => { });
    }

    // ---- arrows -------------------------------------------------------------------------------

    private void OnArrow(Creature by, int step, bool counter, double damage, Vector3 at)
    {
        var heavy = step == 2; by.Hurt(_player.Position, step); _effects.Sparks(at, (by.Position - _player.Position).Normalized(), heavy ? new Color("ffd98a") : new Color("e9dcc0"), heavy ? 16 : 9, heavy ? 7 : 5); _effects.Ring(at, heavy ? 0.9f : 0.5f, heavy ? new Color("ffcf6a") : new Color("e9dcc0"), 0.22f);
        _effects.Number(at + Vector3.Up * 0.5f, $"{Math.Max(1, damage):0}", heavy ? new Color("ffd56b") : Colors.White, heavy ? 1.15f : 0.9f); Critical(by); Freeze(heavy ? Freezes.Heavy : Freezes.Light, by, null);
        if (counter) Countered(by);
    }

    // ---- the page and the stalls -----------------------------------------------------------------

    private const float StallReach = 3.4f;
    /// <summary>Somebody minds the stall outside the gate until a new trader comes. They sell, and say nothing.</summary>
    private (string Word, Action Use)? OfferGateStall() => _fight.InFight || _link is null && Losses.Lives(_fight.Life, GateTrader) || new Vector2(_player.Position.X, _player.Position.Z).DistanceTo(GateStall) > StallReach || !Merchant.Serves(_fight.Life, outside: true) ? null : ("trade", () => OpenBag(shop: true, outside: true));
    private (string Word, Action Use)? OfferStall() => OfferGateStall() ?? (_fight.InFight || Dungeon.Under(_player.Position) || !Town.Stalls.Any(s => s.DistanceTo(new Vector2(_player.Position.X, _player.Position.Z)) < StallReach) ? null : ("trade", () => OpenBag(shop: true)));

    /// <param name="outside">The trader is the one outside the gate, who serves almost anyone.</param>
    private void OpenBag(bool shop = false, bool outside = false)
    {
        if (_bag is not null || _skills is not null || _weaving is not null || _techniques is not null || _tree is not null || _change is not null || _player.Down || _fight.Life.Belongings is null) return;
        if (!MayEvolve) { _hud.Notice("bag.not_now"); return; }
        if (_link is null) Pause(true); else _hud.Visible = false; AddChild(_bag = new BagScreen()); _bag.Does = _link is null ? DoHere : DoThere; _bag.Looks = LookAt; _bag.Uses = UseHere; _bag.Throws = ThrowHere; _bag.Setup(_content, _fight, shop, outside); _bag.Closed += CloseBag; _bag.ToForge += OpenForge; _bag.Lays = LayTrapHere; _bag.AsksQuests += () => { if (_link is not null) { ShowSoul(); return; } CloseBag(); OpenQuests(QuestScreen.Shows.Held); }; if (_link is not null && _bag.Quests is { } none) { none.Visible = SoulPage.Any(_content, _soul); none.Text = Ui.Word(_content, "soul.open"); }   // there are no quests to hold there yet, so the button leads to the page of the soul
        if (_bot is null) Hold(false);
    }

    /// <summary>What the page asks for, in a game played alone.</summary>
    private ItemUse? DoHere(Chore what) { var came = _fight.Do(what, out var laid); if (laid is not null) _piles.Lay(laid, AtFeet()); return came; }
    /// <summary>A card was opened. Nothing waits for the answer.</summary>
    private void LookAt(Chore at) { if (_link is { } link) link.Press(at); else _fight.Do(at, out _); }
    /// <summary>Put something on the belt to be thrown, or take it off again.</summary>
    private ItemUse ThrowHere(string id) { var on = _fight.ToThrow != id; if (!_fight.PutToThrow(on ? id : null)) return ItemUse.NotNow; _link?.Press(Press.Take, Soulbound.Played.Input.Nobody, on ? id : "", Soulbound.Played.Input.Thrown); return ItemUse.Done; }
    private ItemUse UseHere(string id) { var came = _fight.Use(id); if (came == ItemUse.Done) _link?.Press(Press.Take, skill: id); return came; }

    /// <summary>The page of the soul over the bag, in a shared world. It goes with the bag when something strikes.</summary>
    private void ShowSoul() { if (_bag is null || _bag.GetChildren().OfType<SoulPage>().Any()) return; var page = new SoulPage(); _bag.AddChild(page); page.Setup(_content, _soul, _fight.Life); page.Closed += () => { page.QueueFree(); _bag?.Quests?.GrabFocus(); }; }

    private void CloseBag() { _bag?.QueueFree(); _bag = null; if (_link is null) Pause(false); else _hud.Visible = true; if (_bot is null && !_tryGifts) Hold(true); }

    /// <summary>The page takes its own keys, so nothing pressed there reaches the game.</summary>
    private void BagInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape or Key.I } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.B or JoyButton.Back }) _bag!.Close();
    }
}
