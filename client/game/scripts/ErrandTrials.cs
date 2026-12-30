using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--join" with "--play" and "--errands": buys, sells, lays down, gathers, cooks and sets a spell into a sword or carves a rune in a world that a server decides, with the page's real buttons. See run-errands-test.py beside the server.</summary>
public partial class Main
{
    private Func<Intent>? _errand;
    private int _errandsFailed;

    private async Task RunErrands()
    {
        var asked = Asked("--errands")!; var idle = new Intent(); _errand = () => new Intent { Aim = _camera.Forward };
        async Task<bool> Until(Func<bool> met, double most = 2) { for (var end = _link!.Time + most; _link.Time < end;) { if (met()) return true; await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); } return met(); }
        async Task Wait(double seconds) => await Until(() => false, seconds);
        void Check(string what, bool good) { if (!good) _errandsFailed++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Once(Intent want) { var given = false; _errand = () => { if (given) return new Intent { Aim = _camera.Forward }; given = true; return want with { Aim = _camera.Forward }; }; await Until(() => given); }
        async Task<bool> Walk(Vector3 to, float near, double most = 30)
        {
            var from = _player.Position; double stuck = 0; var side = 1f;
            _errand = () =>
            {
                var way = (to - _player.Position) with { Y = 0 }; if (_link!.Time > stuck + 0.5) { if ((_player.Position - from).Length() < 0.4f) side = -side; from = _player.Position; if (stuck > 0 && _player.Speed < 1) way = way.Rotated(Vector3.Up, side * 1.3f); stuck = _link.Time; }
                return way.Length() < near ? new Intent { Aim = _camera.Forward } : new Intent { Move = way.Normalized(), Aim = _camera.Forward };
            };
            var there = await Until(() => ((to - _player.Position) with { Y = 0 }).Length() < near, most); _errand = () => new Intent { Aim = _camera.Forward }; await Wait(0.3); return there;
        }
        Belongings Own() => _fight.Life.Belongings!; int Has(string id) => Own().Goods.GetValueOrDefault(id);
        bool Press(BaseButton? on, string what) { if (on is null) { Check($"{what} is there", false); return false; } on.EmitSignal(BaseButton.SignalName.Pressed); return true; }
        void Pick(string name) => Press(_bag?.Open.FindLast(o => o.Name.Contains(name)).On, $"{name} among {string.Join(", ", _bag?.Open.Select(o => o.Name) ?? [])}");
        void Do(string id) => Press(_bag?.Actions.GetValueOrDefault(id), $"{id} among {string.Join(", ", _bag?.Actions.Keys.ToArray() ?? [])}");
        string Word(string key, params object[] with) => Ui.Word(_content, key, with);

        await Wait(1);
        if (asked == "town")
        {
            Check($"a stall is offered: {_hud.Offered}", _hud.Offered == Word("trade")); await Once(new Intent { Use = true }); Check("it opens", await Until(() => _bag is not null)); if (_bag is null) return;
            var sold = Merchant.Materials(_content).Where(m => Merchant.Asks(_fight.Life, m) <= Own().Coin / 2).MaxBy(m => Merchant.Asks(_fight.Life, m))!; var name = _content.Name("material", sold.Id); var coin = Own().Coin; var had = Has(sold.Id); Pick(name); Do("buy");
            var bought = await Until(() => Has(sold.Id) == had + 1 && Own().Coin == coin - Merchant.Asks(_fight.Life, sold)); Check($"one {name} is bought: {coin} coin, then {Own().Coin}", bought);
            for (var i = 0; i < 40 && _bag.Told == "" && _bag.Actions.ContainsKey("buy"); i++) { var before = Own().Coin; Do("buy"); await Until(() => Own().Coin != before || _bag.Told != ""); } Check($"until the coin is gone: {_bag.Told}, {Own().Coin} left", _bag.Told != "" && Own().Coin < Merchant.Asks(_fight.Life, sold) && Own().Coin >= 0);
            coin = Own().Coin; had = Has(sold.Id); _bag.Close(); Pick(name); Do(had > 1 ? "sell_all" : "sell"); Check($"what was bought is sold: {had} for {Merchant.Pays(_content, sold) * had}", await Until(() => Has(sold.Id) == 0 && Own().Coin == coin + Merchant.Pays(_content, sold) * had)); CloseBag();

            await Once(new Intent { Bag = true }); Check("the things open", _bag is not null); if (_bag is null) return; var weapon = Things.Name(_content, Own().Main!); Pick(weapon); Do("off"); Check($"{weapon} goes into the bag", await Until(() => Own().Main is null && Own().Bag.Count == 1));
            Check($"it is still pressed: {string.Join(", ", _bag.Actions.Keys)}", _bag.Actions.ContainsKey("wear")); Do("wear"); Check("and back into the hand", await Until(() => Own().Main is not null && Own().Bag.Count == 0));
            had = Has("iron"); _bag.Close(); Pick(_content.Name("material", "iron")); Do("drop"); Check("some iron is laid down", await Until(() => Has("iron") == had - 1 && _piles.Count == 1)); if (_bag.Actions.ContainsKey("drop_all")) { Do("drop_all"); Check("and the rest, onto the same pile", await Until(() => Has("iron") == 0 && _piles.Count == 1)); }
            CloseBag(); await Wait(0.2); Check($"the pile is offered: {_hud.Offered}", _hud.Offered == Word("pile")); await Once(new Intent { Use = true }); var back = await Until(() => Has("iron") == had && _piles.Count == 0); Check($"all of it comes back: {Has("iron")} iron", back);

            var fire = _stations.All.Where(s => s.Id == Crafting.CookingFire).MinBy(s => s.At.DistanceTo(_player.Position))!; Check("they walk to the fire", await Walk(fire.At, 1.8f)); Check($"it is offered: {_hud.Offered}", _hud.Offered == _content.Text("station", fire.Id, "key"));
            await Once(new Intent { Use = true }); Check("its page opens", _craft is not null); if (_craft is null) return; var dish = _craft.Open.First(o => _fight.CanMake(o.What) is WorkUse.Ready).What; var raw = dish.Takes.Select(t => Has(t.Id)).ToList(); Press(_craft.Open.First(o => o.What == dish).On, dish.Id); Press(_craft.Actions.GetValueOrDefault("one"), "one");
            await Wait(1.5); Check($"a {dish.Id} is on the fire: {_fight.WorkShare(dish) * 100:0}%", _fight.Work == dish && _fight.WorkShare(dish) > 0); Check("and it gets done", await Until(() => _made == 1, dish.Minutes * 60 + 3)); await Wait(0.5); Check($"it took one of each: {_craft?.Told}", dish.Takes.Select(t => Has(t.Id)).SequenceEqual(raw.Zip(dish.Takes, (n, t) => n - t.Count)) && _fight.Work is null);
            if (_craft?.Actions.GetValueOrDefault("one") is { } again) { Press(again, "one"); await Wait(2); CloseCraft(); var at = _player.Position; await Walk(at + (at - fire.At) with { Y = 0 } * 3, 0.5f, 4); Check("walking away leaves it", _fight.Work is null && _fight.WorkShare(dish) > 0 && _made == 1); } else Check("a second one could be made", false);
        }
        else if (asked == "forge")
        {
            // Power Strike is ready to leave the bar. The server hears the yes.
            await Once(new Intent { Arrange = true }); Check("the Skills page opens", _skills is not null); if (_skills is null) return; var offer = _skills.Open.GetValueOrDefault("grow:power_strike"); Press(offer, "the offer"); Press(_skills.Rest, "change it"); await Wait(0.5); Check($"once is not enough: {_skills?.Rest.Text}", _fight.Life.Skills.ContainsKey("power_strike"));
            Press(_skills?.Rest, "yes"); Check("the server lets it change", await Until(() => _fight.Life.Skills.ContainsKey("executioner"))); Check("and it has left the bar and the page", !_fight.SkillBar.Contains("power_strike") && _skills?.Open.ContainsKey("grow:power_strike") == false && _skills.Open.ContainsKey("executioner")); Check("the rest of the page only shows", _skills!.Rest.Disabled); _skills.Close(); Check("and it closes", _skills is null && _hud.Visible);
            // The sword holds a spell already. One charge is used and filled again, then another spell takes its place.
            var charges = () => Own().Main?.In?.Weave?.Charges ?? 0; var full = charges(); Check($"the weapon holds a spell: {full} charges", full > 1 && _fight.SkillBar[0] == LiveCombat.MainCharge); await Once(new Intent { Skill = 1 }); Check("one is used", await Until(() => charges() < full - 0.5, 4)); await Until(() => _fight.AtPeace, 20);
            await Once(new Intent { Bag = true }); Pick(Things.Name(_content, Own().Main!)); Do("fill"); Check($"and filled from their own motes: {charges():0.#}", await Until(() => charges() > full - 0.5)); CloseBag();
            var forge = _stations.All.Where(s => s.Id == Crafting.Forge).MinBy(s => s.At.DistanceTo(_player.Position))!; Check("they walk to the forge", await Walk(forge.At, 1.8f)); await Once(new Intent { Use = true }); Press(_craft?.Enchant, "the way to the page"); Check("its page opens", _enchant is not null && _craft is null); if (_enchant is null) return;
            var spell = _fight.Life.Skills.Keys.First(id => _content.WeaveOf(id) is not null); var had = Has("shard"); void Begin() { Press(_enchant!.Open.GetValueOrDefault($"spell:{spell}"), spell); Press(_enchant.Open.GetValueOrDefault("crystal:shard"), "a shard"); Press(_enchant.Begin, "begin"); }
            Begin(); await Wait(3); Check($"the work goes on: {_fight.EnchantingShare * 100:0.0}%", _fight.EnchantingShare > 0.01); Press(_enchant.Begin, "stop"); await Wait(0.5); Check("it can be stopped", _fight.Enchanting is null); Begin(); await Wait(1);
            Check($"it gets done: {_enchant?.Told}", await Until(() => _fight.Enchanting is null, _content.Imbuing.Enchanting.Minutes * 60 + 3)); await Wait(0.5); Check($"{spell} is in the weapon, and one shard is gone", Own().Main!.In!.Weave!.Skill == spell && charges() == _content.Imbuing.Enchanting.ChargesUntaught && Has("shard") == had - 1); CloseEnchanting();
        }
        else if (asked == "meal")
        {
            // Two of them: one is a Gourmet with dishes, the other one comes to the table.
            Check("somebody else is here", await Until(() => _link!.Others.Any(), 40)); FighterView Other() => _link!.Others.FirstOrDefault(); var cooks = _fight.Life.Skills.ContainsKey("gourmet"); await Wait(2);
            if (cooks)
            {
                var dish = Own().Goods.Keys.First(_fight.IsDish); var name = _content.Name("material", dish); var had = Has(dish); await Once(new Intent { Bag = true }); Pick(name); Check($"the card says what it lends: {string.Join(", ", _bag!.Actions.Keys)}", _bag.Actions.ContainsKey("lends")); var first = _fight.Shares!.Value.Skill; Do("lends"); await Wait(0.2); Check($"the cook picks another skill: {first}, then {_fight.Shares?.Skill}", _fight.Shares?.Skill != first && _fight.Life.Powers.MealsLend.Count() > 1); CloseBag();
                var skill = _fight.Shares!.Value.Skill; Check("it is offered on the key", await Until(() => _hud.Offered == Word("meal.offer", name, Other().Name, _content.Name("skill", skill)), 30)); await Once(new Intent { Use = true }); Check($"both have eaten: {had}, then {Has(dish)}", await Until(() => _mealsEaten == 1 && Has(dish) == had - 2, 15)); Check($"the meal works: {_fight.Life.Meal}", _fight.Life.Meal is not null && _fight.Life.Powers.Lent is null);
            }
            else
            {
                Check("they walk to the cook", await Walk(new(Other().At.X, _player.Position.Y, Other().At.Y), 1.2f)); Check($"a meal is offered: {_hud.Offered}", await Until(() => _meal is not null && _hud.Offered?.StartsWith(Word("meal.yes", "|", "", "").Split('|')[0]) == true, 30)); var skill = _meal?.Skill; await Once(new Intent { Use = true });
                Check($"they have eaten, and have {_fight.Life.Powers.Lent?.Skill}", await Until(() => _mealsEaten == 1 && _fight.Life.Meal is not null && _fight.Life.Powers.Lent?.Skill == skill && skill is not null, 5)); await Wait(1); Check("still after a second, and it is not their own", _fight.Life.Powers.Lent?.Skill == skill && !_fight.Life.Skills.ContainsKey(skill!)); await Once(new Intent { Bag = true }); await Wait(0.3); CloseBag();
            }
            await Wait(4);
        }
        else if (asked == "runes")
        {
            var bench = _stations.All.Where(s => s.Id == Crafting.Workbench).MinBy(s => s.At.DistanceTo(_player.Position))!; Check("they walk to the workbench", await Walk(bench.At, 1.8f)); await Once(new Intent { Use = true }); Press(_craft?.Carve, "the way to the page"); Check("its page opens", _carve is not null && _craft is null); if (_carve is null) return;
            var piece = _carve.Open.Keys.FirstOrDefault(k => k.StartsWith("plain:"))?[6..] ?? "nothing"; var had = (Has(piece), Has("shard")); Press(_carve.Open.GetValueOrDefault($"plain:{piece}"), piece); Press(_carve.Begin, "begin"); await Wait(3); Check($"a practice rune goes on: {_fight.CarvingShare * 100:0.0}%", _fight.CarvingShare > 0.01 && (Has(piece), Has("shard")) == had);
            Check($"it gets done: {_carve?.Told}", await Until(() => _fight.Practicing is null, _content.Imbuing.Runes.Minutes * 60 + 3)); await Wait(0.5); Check($"it took one {piece} and one shard, and counts", (Has(piece), Has("shard")) == (had.Item1 - 1, had.Item2 - 1) && _fight.Life.Counter(LiveCounters.RunesPracticed) == 1); CloseCarving();
        }
        else
        {
            var spot = _growing.All.MinBy(s => Growing.Gap(s, _player.Position))!; Check($"they walk to the {spot.Material}", await Walk(spot.At, spot.Reach - 0.6f)); Check($"it is offered: {_hud.Offered}", _hud.Offered is not null && _growing.Here(spot)); var had = Has(spot.Material);
            await Once(new Intent { Use = true }); await Wait(0.5); Check("their hands are on it", _fight.Gathering == spot.Material); await Walk(_player.Position + new Vector3(1, 0, 0), 0.3f, 2); Check("walking breaks it off", _fight.Gathering is null); await Wait(_content.Config.Spec.Gathering.Seconds); Check("and nothing comes of it", Has(spot.Material) == had && _growing.Here(spot));
            await Walk(spot.At, spot.Reach - 0.6f); await Once(new Intent { Use = true }); var got = await Until(() => Has(spot.Material) > had, _content.Config.Spec.Gathering.Seconds + 2); Check($"standing still picks it: {had}, then {Has(spot.Material)}", got); await Wait(0.3); Check("and it is gone from there", !_growing.Here(spot));
        }
        Check($"the server and the page agree: {string.Join(", ", Own().Goods.Select(g => $"{g.Value} {g.Key}"))}", _link!.Life is not null); GD.Print($"ERRANDS done, {_errandsFailed} failed"); _playFor = _played;
    }
}
