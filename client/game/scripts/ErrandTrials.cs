using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;
using Space = Soulbound.World.Space;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>"--join" with "--play" and "--errands": buys, sells, lays down, gathers, cooks and sets a spell into a sword or carves a rune in a world that a server decides, with the page's real buttons. See run-errands-test.py beside the server.</summary>
public partial class Main
{
    private Func<Intent>? _errand;
    private int _errandsFailed;
    private Action<Event>? _onGreat;

    private async Task RunErrands()
    {
        var asked = Asked("--errands")!; var idle = new Intent(); _errand = () => new Intent { Aim = _camera.Forward };
        var stillAt = Vector3.Zero; double stillFrom = 0;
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
        // Farther off they go around whatever stands in the way.
        async Task<bool> Hike(Vector3 to, float near, double most) { var end = _link!.Time + most; foreach (var p in Soulbound.Game.Way.ThroughGate(_world, new(_player.Position.X, _player.Position.Z), new(to.X, to.Z)).Points.Skip(1).SkipLast(1)) if (!await Walk(new(p.X, 0, p.Y), 1.2f, end - _link.Time)) { GD.Print($"    stuck at {_player.Position} on the way to {p}"); return false; } return await Walk(to, near, end - _link.Time); }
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
        else if (asked == "swears")
        {
            Check($"the wayshrine offers it: {_hud.Offered}", _hud.Offered == Word("oath.key")); await Once(new Intent { Use = true }); Check("its page opens", await Until(() => _vowing is not null)); if (_vowing is null) return;
            Check($"others play here, so an ally can be left alone: {string.Join(", ", _vowing.Choices.Keys)}", _vowing.Choices.ContainsKey("shield_oath"));
            foreach (var id in new[] { "null_oath", "night_oath" }) { Press(_vowing.Choices.GetValueOrDefault(id), id); await Wait(0.1); Press(_vowing.Choices.GetValueOrDefault(id), $"{id}, sure"); Check($"the server heard of it: {string.Join(", ", _fight.Vows.Named)}", await Until(() => _fight.Vows.Kept.Any(o => o.Id == id))); await Wait(0.2); }
            Check($"the page says so, and that is all: {_vowing.Rows[0]}", _vowing.Choices.Count == 0); _vowing.Close(); Check("it closes", _vowing is null); Check($"a clock runs in the sun: {string.Join(", ", _fight.OathsInDanger)}", await Until(() => _fight.OathsInDanger.Any(o => o.Oath == "night_oath" && o.SecondsLeft < 57), 6));
            var said = new List<string>(); _fight.OathWarned += id => said.Add($"warned {id}"); _fight.OathBroken += id => said.Add($"broken {id}"); var bolt = _fight.SkillBar.ToList().IndexOf("ember_bolt") + 1; await Once(new Intent { Skill = bolt }); await Wait(0.4); Check($"a weave is held back: {string.Join(", ", said)}, \"{_hud.Noticed}\"", said.SequenceEqual(["warned null_oath"]) && !_fight.Casting);
            await Wait(0.3); await Once(new Intent { Skill = bolt }); await Wait(0.3); Check("too soon does nothing", said.Count == 1 && !_fight.Casting); await Wait(1.3); await Once(new Intent { Skill = bolt }); Check($"the next one breaks it: {string.Join(", ", said)}", await Until(() => said.Contains("broken null_oath"), 4)); Check("and everybody can see it in the life", await Until(() => _fight.Life.Oathbreaker && !_fight.Vows.Kept.Any(o => o.Id == "null_oath")));
            Check($"the server warned nobody twice: {string.Join(", ", said)}", said.Count == 2); await Walk(new Vector3(9, 0, 9), 1); Check("away from the shrine nothing is offered", _hud.Offered != Word("oath.key"));
        }
        else if (asked == "forge")
        {
            // Power Strike is ready to leave the bar. The server hears the yes.
            await Once(new Intent { Arrange = true }); Check("the Skills page opens", _skills is not null); if (_skills is null) return; var offer = _skills.Open.GetValueOrDefault("grow:power_strike"); Press(offer, "the offer"); Press(_skills.Rest, "change it"); await Wait(0.5); Check($"once is not enough: {_skills?.Rest.Text}", _fight.Life.Skills.ContainsKey("power_strike"));
            Press(_skills?.Rest, "yes"); Check("the server lets it change", await Until(() => _fight.Life.Skills.ContainsKey("executioner"))); Check("and it has left the bar and the page", !_fight.SkillBar.Contains("power_strike") && _skills?.Open.ContainsKey("grow:power_strike") == false && _fight.Life.Skills.ContainsKey("executioner"));
            // The bar in a shared world: another one of the four, a change on it, and a skill that sleeps.
            Button On(string id) => _skills!.At(id); var bar = _fight.SkillBar.ToList(); Press(_skills!.Fixed["bar:1"], "the second bar"); Check("the server takes the second bar", await Until(() => _fight.Life.Bars.Now == 1)); Press(On(bar[1]), bar[1]); Press(On(bar[2]), bar[2]); Check($"two on it change places: {string.Join(", ", _fight.SkillBar)}", await Until(() => _fight.SkillBar[1] == bar[2] && _fight.SkillBar[2] == bar[1]));
            Press(_skills.Fixed["bar:0"], "the first bar"); Check("the first is as it was", await Until(() => _fight.Life.Bars.Now == 0 && _fight.SkillBar.SequenceEqual(bar))); On(bar[^1]).GrabFocus(); Press(_skills.Rest, "sleep"); Check($"{bar[^1]} falls asleep", await Until(() => _fight.Asleep(bar[^1]) && !_fight.SkillBar.Contains(bar[^1]))); Press(_skills.Rest, "wake"); Check("and wakes", await Until(() => !_fight.Asleep(bar[^1])));
            _skills.Close(); Check("what was looked at is known there", await Until(() => _fight.Life.Bars.Looked.Contains(bar[1]))); Check("and it closes", _skills is null && _hud.Visible);
            // The sword holds a spell already. One charge is used and filled again, then another spell takes its place.
            var charges = () => Own().Main?.In?.Weave?.Charges ?? 0; var full = charges(); Check($"the weapon holds a spell: {full} charges", full > 1 && _fight.SkillBar[0] == LiveCombat.MainCharge); await Once(new Intent { Skill = 1 }); Check("one is used", await Until(() => charges() < full - 0.5, 4)); await Until(() => _fight.AtPeace, 20);
            await Once(new Intent { Bag = true }); Pick(Things.Name(_content, Own().Main!)); Do("fill"); Check($"and filled from their own motes: {charges():0.#}", await Until(() => charges() > full - 0.5)); CloseBag();
            var forge = _stations.All.Where(s => s.Id == Crafting.Forge).MinBy(s => s.At.DistanceTo(_player.Position))!; Check("they walk to the forge", await Walk(forge.At, 1.8f)); await Once(new Intent { Use = true }); Press(_craft?.Enchant, "the way to the page"); Check("its page opens", _enchant is not null && _craft is null); if (_enchant is null) return;
            var spell = _fight.Life.Skills.Keys.First(id => _content.WeaveOf(id) is not null); var had = Has("shard"); void Begin() { Press(_enchant!.Open.GetValueOrDefault($"spell:{spell}"), spell); Press(_enchant.Open.GetValueOrDefault("crystal:shard"), "a shard"); Press(_enchant.Begin, "begin"); }
            Begin(); await Wait(3); Check($"the work goes on: {_fight.EnchantingShare * 100:0.0}%", _fight.EnchantingShare > 0.01); Press(_enchant.Begin, "stop"); await Wait(0.5); Check("it can be stopped", _fight.Enchanting is null); Begin(); await Wait(1);
            Check($"it gets done: {_enchant?.Told}", await Until(() => _fight.Enchanting is null, _content.Imbuing.Enchanting.Minutes * 60 + 3)); await Wait(0.5); Check($"{spell} is in the weapon, and one shard is gone", Own().Main!.In!.Weave!.Skill == spell && charges() == _content.Imbuing.Enchanting.ChargesUntaught && Has("shard") == had - 1); CloseEnchanting();
        }
        else if (asked == "talk")
        {
            // Two talk to the same person at once. Neither is told what the other hears.
            var who = _folk.All.Where(p => p.Visible && !p.Def.Child && !p.At(_world.Sky.Hour).Walks && !Attacks.IsGuard(p.Def)).MinBy(p => p.Position.DistanceTo(_player.Position))!; var id = who.Def.Id; Acquaintance? Known() => _fight.Life.People.GetValueOrDefault(id);
            Check($"they walk to {who.Called}", await Walk(who.Position, 1.7f)); Check($"it is offered: {_hud.Offered}", _hud.Offered == Word("talk.key", who.Called)); await Once(new Intent { Use = true }); Check("a talk begins", await Until(() => _talk is not null)); if (_talk is null) return; await Wait(0.3);
            for (var i = 0; i < 3; i++) { var lines = Known()?.Lines ?? 0; Press(_talk.Choices.GetValueOrDefault("chat"), "chat"); Check($"they say something: {_talk.Says}", await Until(() => Known()?.Lines == lines + 1) && _talk.Says != ""); await Wait(0.3); }
            Check($"it is remembered: {_talk.Note}", Known()!.Memories.Exists(m => m.Kind == "talk")); Press(_talk.Choices.GetValueOrDefault("gift"), "gift"); await Wait(0.1); var had = Has("iron"); Press(_talk.Choices.GetValueOrDefault("give.iron"), "iron as a gift");
            Check("a gift is taken", await Until(() => Has("iron") < had && Known()!.Memories.Exists(m => m.Kind == "gift"))); await Wait(0.3); Check($"and thanked for: {_talk.Says} {_talk.Note}", _talk.Note != ""); Check("one a day", _talk.Choices["gift"].Disabled);
            var asks = _content.People.Requests[0]; Press(_talk.Choices.GetValueOrDefault($"ask.{asks.Id}"), asks.Id); await Wait(0.1); Press(_talk.Choices.GetValueOrDefault("plain"), "plain"); Check("a question is answered", await Until(() => _talk.Choices.ContainsKey("chat"))); Check($"with: {_talk.Says}", _fight.MayAsk(who.Def, asks) != TalkUse.Done); CloseTalk(); Check("they part", _talk is null); await Wait(0.3);

            await Once(new Intent { Arrange = true }); Check("the skills open", await Until(() => _skills is not null)); if (_skills is null) return; var bar = _fight.Usable.ToList(); Check($"there is something to move: {string.Join(", ", bar)}", bar.Count > 1); if (bar.Count < 2) return;
            Press(_skills.Open.GetValueOrDefault(bar[1]), bar[1]); Press(_skills.Open.GetValueOrDefault(bar[0]), bar[0]); Check("two change places", await Until(() => _fight.Usable.First() == bar[1])); await Wait(0.2);
            _skills.Open[bar[0]].GrabFocus(); await Wait(0.1); Press(_skills.Rest, "sleep"); Check($"{bar[0]} is put to sleep", await Until(() => _fight.Asleep(bar[0]))); await Wait(0.2); _skills.Open[bar[0]].GrabFocus(); await Wait(0.1); Press(_skills.Rest, "wake"); Check("and wakes", await Until(() => !_fight.Asleep(bar[0]))); CloseSkills(); await Wait(0.3);

            await Once(new Intent { Weave = true }); Check("weaving opens", await Until(() => _weaving is not null)); if (_weaving is null) return; var spell = _weaving.Open.First(o => !o.Value.Disabled && !_fight.Life.Skills.ContainsKey(o.Key)).Key; Press(_weaving.Open[spell], spell); await Wait(0.1); if (_weaving is not null && _fight.Learning != spell) Press(_weaving.Open.GetValueOrDefault(spell), spell);
            Check($"{spell} is taken up", await Until(() => _fight.Learning == spell)); await Wait(0.3); Check("and the page closes", _weaving is null); CloseWeaving();
            await Once(new Intent { Weave = true }); await Until(() => _weaving is not null); _weaving?.Turn(); Check("it turns to the techniques", _techniques is not null && _weaving is null); if (_techniques is null) return; var made = _techniques.Made.Id; Press(_techniques.Take, made);
            Check($"{made} is tried out", await Until(() => _fight.Trying == made)); await Wait(0.3); Check("and that page closes too", _techniques is null); CloseTechniques();
        }
        else if (asked is "opens" or "follows" or "calls" or "comes")
        {
            // Two players with the same birthright. One uses it, and the other does what it is for.
            var stirred = 0; _fight.GiftStirred += id => { if (id == _fight.Life.Birthright?.Id) stirred++; }; var put = _putBack; Vector3 There(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z); Check("they see one another", await Until(() => _partners.Count == 1, 20)); if (_partners.Count == 0) return; var other = _partners.Values.First(); var began = _player.Position;
            async Task Into(System.Numerics.Vector3 door) { var went = _wentThrough; _errand = () => new Intent { Move = ((There(door) - _player.Position) with { Y = 0 }).Normalized(), Aim = _camera.Forward }; await Until(() => _wentThrough > went, 8); _errand = () => new Intent { Aim = _camera.Forward }; await Wait(0.5); }
            if (asked is "opens" or "follows")
            {
                if (asked == "opens") { await Wait(3); foreach (var turn in Enumerable.Range(0, 16).Select(i => i * Mathf.Pi / 8).OrderByDescending(yaw => _player.Spot(new(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)), 28).DistanceTo(_player.Position)).Take(5)) { if (_doorways.Count > 0) break; _camera.Yaw = _player.Yaw = turn; await Once(new Intent { Gift = true }); await Until(() => _doorways.Count > 0, 1); } }
                Check("two doors open", await Until(() => _doorways.Count == 1, 30)); if (_doorways.Count == 0) return; var (pair, _) = _doorways[0]; var apart = There(pair.A).DistanceTo(There(pair.B)); Check($"{apart:0.0} m apart, for {pair.Until - _link!.Time:0.0} s", apart is > 10 and < 31 && pair.Until - _link.Time is > 13 and <= 15.1);
                if (asked == "opens") Check($"the birthright rests: {_hud.GiftKey}", _fight.NextGift(null) == GiftUse.NotReady); await Into(pair.A); Check($"through one and out of the other: {_player.Position.DistanceTo(There(pair.B)):0.0} m from it, {_wentThrough} times", _wentThrough == 1 && _player.Position.DistanceTo(There(pair.B)) < 4);
                await Into(pair.B); Check($"and back: {_player.Position.DistanceTo(There(pair.A)):0.0} m from the first", _wentThrough == 2 && _player.Position.DistanceTo(There(pair.A)) < 4); Check("they close", await Until(() => _doorways.Count == 0, 16));
            }
            else if (asked == "calls")
            {
                await Until(() => other.Position.DistanceTo(_player.Position) > 6.5f, 20); await Wait(1.5); await Once(new Intent { Gift = true, Skill = 2 }); Check($"the voice rests: {_hud.GiftKey}", await Until(() => _fight.NextGift(null) == GiftUse.NotReady, 1)); Check("the other one comes, and the voice did it", await Until(() => stirred > 0, 6)); Check($"they stand {other.Position.DistanceTo(_player.Position):0.0} m away", other.Position.DistanceTo(_player.Position) < 4);
            }
            else
            {
                Check("they go away", await Walk(began + new Vector3(0, 0, -7.4f), 0.4f)); var usual = _fight.MoveMultiplier; Check("somebody calls", await Until(() => _called > 0, 20)); Check($"and the way is faster: {_fight.MoveMultiplier / usual:0.00}", Math.Abs(_fight.MoveMultiplier / usual - 1.2) < 0.001); await Walk(other.Position, 2, 5); Check($"they stand beside them, {other.Position.DistanceTo(_player.Position):0.0} m", other.Position.DistanceTo(_player.Position) < 3); await Wait(6); Check("and are as slow as before", Math.Abs(_fight.MoveMultiplier / usual - 1) < 0.001);
            }
            Check($"put back {_putBack - put} times", _putBack == put);
        }
        else if (asked == "board")
        {
            Check($"the board is offered: {_hud.Offered}", _hud.Offered == Word("quest.board")); await Once(new Intent { Use = true }); Check("it opens", await Until(() => _quests is not null)); if (_quests is null) return; var book = _fight.Life.Quests; Check($"it shows {string.Join(", ", book.Board)}", book.Board.Count > 3 && book.Board.TrueForAll(_quests.Choices.ContainsKey));
            var id = book.Board.First(q => Quests.MayTake(_fight.Life, _content.Quests.ById[q]) == QuestUse.Done); Press(_quests.Choices[id], id); Press(_quests.Choices.GetValueOrDefault("take"), "take"); Check($"{id} is taken", await Until(() => Quests.Holds(_fight.Life, id) is not null)); await Wait(0.3); Check("and can't be taken twice", !_quests.Choices.ContainsKey("take")); await Wait(0.4);
            CloseQuests(); Check($"the corner tells of it: {string.Join(" ", QuestNotes().Select(n => n.What))}", QuestNotes().Any(n => n.Name == _content.Text("quest", id, "name"))); await Once(new Intent { Bag = true }); if (_bag is null) { Check("the things open", false); return; } Press(_bag.Quests, "the page of quests"); Check("the bag leads to it", await Until(() => _quests is not null)); if (_quests is null) return;
            Press(_quests.Choices.GetValueOrDefault("give_up"), "give up"); Press(_quests.Choices.GetValueOrDefault("really"), "really"); Check("it is given up", await Until(() => Quests.Holds(_fight.Life, id) is null)); await Wait(0.3); CloseQuests();
        }
        else if (asked is "band" or "beside")
        {
            // Both hold the same quest. One pays the raiders off, and the step is done for both. Then each ends it in a way of their own.
            const string id = "her_name"; var pays = asked == "band"; HeldQuest? Mine() => Quests.Holds(_fight.Life, id); var coin = Own().Coin; Check("the raiders stand there", await Until(() => FoesOf(id).Count(c => c.Solid && c.Visible) == 2, 5)); Check($"the corner says where: {string.Join(" ", QuestNotes().Select(n => n.What))}", QuestNotes().Any());
            if (pays) { await Wait(3); var fire = SpotAt("ruin_fire"); Check("they walk to the fire", await Walk(fire, 1.6f)); Check($"it is offered: {_hud.Offered}", _questOffer != "" && _hud.Offered == _questOffer); await Once(new Intent { Use = true }); }
            Check("the raiders are paid", await Until(() => Mine() is { Step: 1 }, 40)); Check($"by one of them: {coin} coin, then {Own().Coin}", Own().Coin == coin - (pays ? 20 : 0)); Check($"the way was {string.Join(", ", Mine()?.Ways ?? [])}", Mine()?.Ways.SequenceEqual(["pay"]) == true); Check("and they leave", await Until(() => !FoesOf(id).Any(c => c.Solid), 3));
            var pen = SpotAt("ruin_pen"); if (!pays) await Wait(2); Check("they walk to the pen", await Walk(pen, 1.6f)); Check($"there is a choice: {_hud.Offered}", _questOffer != "" && _hud.Offered == _questOffer); await Once(new Intent { Use = true }); Check("the card opens", await Until(() => _talk is not null)); if (_talk is null) return;
            await Wait(0.3); var before = Own().Coin; Press(_talk.Choices.GetValueOrDefault(pays ? "end.both" : "end.leave"), "the ending"); Check("the quest is over", await Until(() => Mine() is null)); await Wait(0.3); Check($"the card says: {_talk.Says} {_talk.Note}", _talk.Choices.ContainsKey("leave") && _talk.Note != ""); Check($"it is paid: {before} coin, then {Own().Coin}", Own().Coin > before); CloseTalk(); Check($"and counted once: {_fight.Life.Quests.Done.GetValueOrDefault(id)}", _fight.Life.Quests.Done.GetValueOrDefault(id) == 1);
        }
        else if (asked == "beasts")
        {
            // The birthright of this test lets boars leave them alone, so nobody has to sneak. Each of them can still refuse.
            var asks = 0; var refused = new HashSet<string>();
            while (!_fight.Pack.All.Any() && asks < 6 && _creatures.Where(c => c.Kind.Id == "dire_boar" && c.Foe is { Alive: true, Who: var who } && (who is null || !refused.Contains(who))).MinBy(Gap) is { } boar)
            {
                asks++; for (var i = 0; i < 6 && !(Gap(boar) < 2.4f && _hud.Offered == Word("beast.feed_wild", Named(boar.Kind.Id))); i++) await Walk(boar.Position, boar.Kind.Bulk + 1.4f, 60); var name = boar.Foe.Who; if (asks == 1) Check($"food can be offered: {_hud.Offered}", name is not null && _hud.Offered == Word("beast.feed_wild", Named(boar.Kind.Id)));
                var had = Has("boar_meat"); await Once(new Intent { Use = true }); var eats = await Until(() => _fight.Courting == boar.Foe); await Wait(1); Check($"it eats from the hand: {_fight.CourtShare * 100:0}%, {had} pieces of meat, then {Has("boar_meat")}", eats && Has("boar_meat") == had - 1);
                await Until(() => _fight.Courting is null, 64); await Wait(0.5); if (!_fight.Pack.All.Any()) { refused.Add(name ?? ""); GD.Print($"it would not, after {asks}"); } else Check("it follows, and no longer stands there", _fight.Pack.All.Single().Who == name && !boar.Visible);
            }
            if (_fight.Pack.Companions.FirstOrDefault() is not { } mine) { Check("one of them follows", false); return; }
            PetSeen? Pet() => Mine(_fight.Pack.Companions[0]); await Until(() => Pet() is not null, 3); await Walk(_player.Position + new Vector3(8, 0, 0), 0.5f, 6); await Wait(2); Check($"it walks along, {Pet()?.Position.DistanceTo(_player.Position):0.0} m away", Pet()?.Position.DistanceTo(_player.Position) < 5);
            await Once(new Intent { Beasts = true }); Check("its page opens", _tending is not null); if (_tending is null) return; Check($"it can do: {string.Join(", ", _tending.Choices.Where(c => !c.Value.Disabled).Select(c => c.Key))}", _tending.Choices.ContainsKey("saddle.0"));
            Press(_tending.Choices.GetValueOrDefault("saddle.0"), "saddle"); Check("it becomes the mount, and walks along no more", await Until(() => _fight.Pack.Mount is not null && !_fight.Pack.Companions.Any()) && await Until(() => _pets.Count == 0)); CloseBeasts();
            await Once(new Intent { Ride = true }); Check("called, it comes", await Until(() => _steed is not null) && !_fight.Riding); Check("and carries them", await Until(() => _fight.Riding, 6)); var from = _player.Position; var start = _link!.Time; _errand = () => new Intent { Move = Vector3.Back, Aim = _camera.Forward }; await Wait(2); var fast = _player.Speed;
            await Walk(from, 1.5f, 6); Check($"at {fast:0.0} m/s, without being put back", Math.Abs(fast - _fight.RideSpeed) < 0.5 && _fight.Riding); await Wait(3); await Once(new Intent { Attack = true }); Check("a blow gets off first", await Until(() => !_fight.Riding) && await Until(() => _steed is null, 5));
            await Once(new Intent { Beasts = true }); if (_tending is null) { Check("the page opens again", false); return; } Press(_tending.Choices.GetValueOrDefault("release.mount") ?? _tending.Choices.FirstOrDefault(c => c.Key.StartsWith("release")).Value, "release"); Press(_tending?.Choices.FirstOrDefault(c => c.Key.StartsWith("release")).Value, "release, sure"); Check("let go, it is gone", await Until(() => !_fight.Pack.All.Any()) && await Until(() => _tending is null));
        }
        else if (asked == "watch")
        {
            var pet = await Until(() => _pets.Values.Any(p => p.Told.Place != PetView.Mount), 330); Check("they see somebody's beast walk along", pet); Check("it is the other's, not theirs", !_fight.Pack.All.Any() && _pets.Keys.All(k => k.Owner != _link!.You));
            Check("and then the other on its back", await Until(() => _partners.Values.Any(p => p.Saddle > 0), 60)); await Wait(1); Check($"who sits {_partners.Values.Max(p => p.Seat):0.0} m up", _partners.Values.Any(p => p.Seat > 0.5f)); Check("and gets off", await Until(() => _pets.Count == 0 && _partners.Values.All(p => p.Saddle == 0), 60));
        }
        else if (asked is "road" or "along")
        {
            // Both walk the same person home. They follow whoever set out first, and it counts for both.
            const string id = "whole_road", with = "osric_vane"; var leads = asked == "road"; HeldQuest? Mine() => Quests.Holds(_fight.Life, id); var who = _folk.All.First(p => p.Def.Id == with); Vector3? Road() => _link!.Sight?.Walks.Where(w => _content.People.People[w.Who].Id == with).Select(w => (Vector3?)new Vector3(w.At.X, w.Height, w.At.Y)).FirstOrDefault();
            if (leads)
            {
                Check($"they walk to {who.Called}", await Walk(who.Position, 1.7f)); await Once(new Intent { Use = true }); Check("a talk begins", await Until(() => _talk is not null)); if (_talk is null) return; await Wait(0.3); Press(_talk.Choices.GetValueOrDefault($"quest.{id}"), "setting out");
            }
            Check("somebody walks along", await Until(() => Road() is not null, 20)); Check("and the game shows them there", await Until(() => who.Visible && Road() is { } at && who.Position.DistanceTo(at) < 1.5f)); if (!leads) await Wait(1.5);
            Check("they go by the mill", await Hike(SpotAt("mill_path"), 4, 90)); Check($"nobody stayed behind: {(who.Position - _player.Position).Length():0} m", (who.Position - _player.Position).Length() < 15); Check("and to the end of the road", await Hike(SpotAt("west_road_end"), leads ? 1.5f : 4, 90));
            Check("they arrive, for both", await Until(() => Mine() is { Step: 1 }, 15)); Check($"the way was {string.Join(", ", Mine()?.Ways ?? [])}", Mine()?.Ways.SequenceEqual(["mill"]) == true); await Wait(leads ? 0.5 : 3);
            Check("they walk to where it ends", await Walk(SpotAt("west_road_end"), 1.6f)); await Once(new Intent { Use = true }); Check("the card opens", await Until(() => _talk is not null)); if (_talk is null) return; await Wait(0.3); Press(_talk.Choices.GetValueOrDefault(leads ? "end.on" : "end.back"), "the ending"); Check("the quest is over", await Until(() => Mine() is null)); await Wait(0.3); Check($"the card says: {_talk.Says} {_talk.Note}", _talk.Note != ""); CloseTalk();
        }
        else if (asked == "ways")
        {
            // From the shrine of another town along the leylines to Dawnwick and back.
            var town = _world.Wide!.Towns.First(t => t.Place.Kind == PlaceKind.Haven).Place.Id; Check($"they have visited the shrine of {town}", await Until(() => _fight.Visited(town), 4)); Check("the town stands, with everybody in it", await Until(() => _arrived < 0 && _towns.Stands(_player.Position) && _folk.Stands(_player.Position), 30));
            await Wait(1); var begun = _player.Position; var put = _putBack; Check($"they are on the ground: {begun}", _player.Grounded && Math.Abs(begun.Y - _world.On(begun.X, begun.Z).Y) < 0.5);
            var who = _folk.All.Where(p => p.Def.Home == town && p.Visible && !p.Def.Child && !p.At(_world.Sky.Hour).Walks && !Attacks.IsGuard(p.Def) && p.Position.DistanceTo(begun) > 9).MinBy(p => p.Position.DistanceTo(begun)); Check($"somebody is about: {who?.Called}, {who?.Def.Role}", who is not null);
            if (who is not null)
            {
                Check("they walk there", await Hike(who.Position, 1.7f, 60)); Check($"a talk is offered: {_hud.Offered}", _hud.Offered == Word("talk.key", who.Called)); await Once(new Intent { Use = true }); Check("it begins", await Until(() => _talk is not null)); await Wait(0.3);
                Press(_talk?.Choices.GetValueOrDefault("chat"), "chat"); Check($"they say something: {_talk?.Says}", await Until(() => _fight.Life.People.GetValueOrDefault(who.Def.Id)?.Lines == 1)); CloseTalk(); Check("they walk back to the shrine", await Hike(begun, 0.8f, 60));
            }
            async Task Asks(string to)
            {
                Check($"the shrine is offered: {_hud.Offered}", _hud.Offered == Word("ley.key")); await Until(() => _chart!.IsCompleted, 60); await Once(new Intent { Use = true }); Check("the map opens", await Until(() => _map is not null)); if (_map is null) return; await Until(() => _map.Names.Count > 0); Check($"it shows {string.Join(", ", _map.Names)} and leads to {string.Join(", ", _map.Ways.Keys)}", _map.Ways.ContainsKey(to));
                Press(_map.Ways.GetValueOrDefault(to), to); Check("the leylines pull", await Until(() => _leyFor > 0) && _map is null);
            }
            var motes = _fight.Life.Motes; await Asks(LiveCombat.Wayshrine); await Wait(2); await Walk(begun + new Vector3(1.5f, 0, 0), 0.4f, 3); Check("a step breaks it", await Until(() => _leyFor <= 0) && _fight.Life.Motes >= motes); await Walk(begun, 0.5f, 3);
            await Asks(LiveCombat.Wayshrine); Check("it takes them along", await Until(() => _journeys == 1, _content.Config.Spec.Leylines.Seconds + 3)); await Until(() => _arrived < 0, 20); await Wait(0.5); Check($"they stand at the old wayshrine: {_player.Position}", (_player.Position with { Y = 0 }).Length() < 5 && _player.Grounded);
            await Asks(town); Check("and back", await Until(() => _journeys == 2, _content.Config.Spec.Leylines.Seconds + 3)); Check("the town stands again", await Until(() => _arrived < 0 && _towns.Stands(_player.Position) && _folk.Stands(_player.Position), 30)); await Wait(1);
            Check($"they are where they began, {_player.Position.DistanceTo(begun):0.0} m off", _player.Position.DistanceTo(begun) < 1 && _player.Grounded); await Walk(begun + (begun - Near(begun, town)).Normalized() * 6, 0.6f, 6); await Wait(0.5); Check($"nobody was put back meanwhile: {_putBack - put - 2}", _putBack - put == 2);
            Vector3 Near(Vector3 at, string id) { var t = _world.Wide!.Towns.First(p => p.Place.Id == id); var s = _world.Wide.Here(t.TheShrine.X, t.TheShrine.Z); return new(s.X, at.Y, s.Y); }
        }
        else if (asked is "den" or "dens")
        {
            // Two go through a dungeon of the seed. Everybody has the chest for themselves, and there is one core for both.
            await Until(() => _arrived < 0 && DoorHere is not null, 20); if (DoorHere is not { } door) { Check("they stand before a door", false); return; } var id = door.Place.Id; if (asked == "dens") await Wait(2); var put = _putBack;
            Check($"{id} is offered: {_hud.Offered}", _hud.Offered?.Contains(Areas.PlaceName(_content, id)) == true); await Once(new Intent { Use = true }); Check("they are inside", await Until(() => _den is not null, 4)); if (_den is not { } den) return; await Wait(1.5);
            Check($"they stand on its floor: {_player.Position.Y - den.Landing.Y:0.00}, in {_hud.PlaceName}, {_fight.Region.Id}", _player.Grounded && Math.Abs(_player.Position.Y - den.Landing.Y) < 0.3f && _fight.Region.Id == door.Place.Land); var had = 0; var turn = 0;
            Intent To(Vector3 at) { _bot!.Deep = _den; var want = _bot.Go(_player, at); if (_player.Position.DistanceTo(stillAt) > 0.4f) { stillAt = _player.Position; stillFrom = _link!.Time; } else if (_link!.Time > stillFrom + 1 && _link.Time < stillFrom + 1.7) want.Move = want.Move.Rotated(Vector3.Up, turn % 2 == 0 ? -1.9f : 1.9f); else if (_link.Time > stillFrom + 1.7) { stillFrom = _link.Time; turn++; } want.Aim = _camera.Forward; return want; }
            async Task<bool> Goes(Vector3 at, float near, double most, Func<bool>? met = null)
            {
                bool There() => met?.Invoke() ?? (_player.Position - at with { Y = _player.Position.Y }).Length() < near && !Foes().Any(); IEnumerable<Creature> Foes() => _den is null ? [] : _creatures.Where(c => c.Solid && c.Foe.Fights && !c.Hidden && c.Position.DistanceTo(_player.Position) < 25 && (c.Angry || den.Room(c.Position) == den.Room(_player.Position)));
                _errand = () => { if (_den is null) return new Intent(); if (Foes().Any()) { _bot!.Deep = _den; return _bot.Think(_player, _creatures, _fight); } var want = To(at); if ((_player.Position - at with { Y = _player.Position.Y }).Length() < near) { want.Move = Vector3.Zero; want.Use = met is not null; } return want; };
                var good = await Until(There, most); if (!good) GD.Print($"    at {_player.Position - den.Landing}, wanted {at - den.Landing}, offered {_hud.Offered}, near {string.Join(", ", Foes().Select(c => $"{c.Kind.Id} {c.Foe.Hp:0} at {c.Position - den.Landing}"))}"); _errand = () => new Intent { Aim = _camera.Forward }; await Wait(0.2); return good;
            }
            foreach (var room in den.Plan.Rooms) Check($"room {room.Number}, {room.Kind}, is empty", await Goes(den.Middle(room.Number) + new Vector3(1.7f, 0, room.Kind == DenRoomKind.Core ? 2.4f : 1.7f), 1, 100));
            if (den.Mimic is { } mimic) { Check("the mimic is touched", await Goes(mimic.Position, 1.7f, 60, () => !mimic.Hidden)); Check("and beaten", await Goes(_player.Position, 2, 60)); }
            if (den.Chest is { } chest) { had = Own().Goods.Values.Sum() + Own().Coin; Check("the chest opens", await Goes(chest, 1.7f, 60, () => den.Told is { Open: true })); await Wait(0.5); Check($"with something in it: {had}, then {Own().Goods.Values.Sum() + Own().Coin}", Own().Goods.Values.Sum() + Own().Coin > had); }
            if (den.Core is { } core) { Check("the core breaks, or is broken", await Goes(core, 3.1f, 60, () => den.Dark)); await Wait(0.5); Check($"it is dark in here: {_fight.Region.Id}, {_world.Dim(_player.Position)}, {den.Told?.Days} days", den.Told is { Dark: true, Days: 7 }); }
            Check("they come out", await Goes(den.Landing, 1.5f, 120, () => _den is null)); await Until(() => _arrived < 0, 20); await Wait(1); Check($"before the door, {_player.Position.DistanceTo(door.Front):0.0} m off, {_hud.PlaceName}", _player.Position.DistanceTo(door.Front) < 3 && _player.Grounded && _world.Below is null); Check($"nobody was put back: {_putBack - put}", _putBack - put <= 2);
        }
        else if (asked == "great")
        {
            // Two fight one of the great ones. Everybody sees the same fight, and only who stands in a mark as it comes down is hit.
            Check("the lair is there", await Until(() => _arrived < 0 && _lairs.Count == 1, 25)); if (_lairs.FirstOrDefault() is not { } lair) return; var boss = lair.Boss; var fight = lair.Fight; var put = _putBack; var led = 0; var id = boss.Kind.Id;
            var seen = new HashSet<string>(); var told = lair.Told; lair.Told = (what, at) => { told?.Invoke(what, at); seen.Add(what); }; var parts = new HashSet<int>(); var most = 0; var fair = 0; var odd = new List<string>(); var before = new Queue<(double At, bool In)>(); var bodies = 0; var helpers = 0; var blows = 0; var broken = 0; var shown = new HashSet<string>();
            static bool Under(Soulbound.World.BossMark k, System.Numerics.Vector3 at, float within) => k.Reaches(at) || Enumerable.Range(0, 8).Any(i => k.Reaches(at + Space.Facing(i * Mathf.Tau / 8) * within));
            _onGreat = e =>
            {
                if (e.Kind == EventKind.Moved && e.Text == Fighter.ByBoss) led++;
                if (e.Kind != EventKind.Blow || e.Who >= _creatures.Count || _creatures[e.Who] != boss) return; blows++; var (blow, ago) = e.Blow(_link!.Time); if (before.Any(b => Math.Abs(b.At - (_link.Time - ago)) < 0.15 && b.In)) fair++; else odd.Add($"{blow.Damage:0} at {_link.Time - ago:0.00}, {_player.Position.DistanceTo(boss.Position):0.0} m off, {string.Join(" ", fight.Marks.Select(k => $"{k.Move.Id} in {k.LandsIn:0.00}"))}");
            };
            _errand = () =>
            {
                var me = _player.Position; var plain = me.Plain(); parts.Add(fight.Part); most = Math.Max(most, fight.Marks.Count); foreach (var k in fight.Marks) if (k.Shown) shown.Add(k.Move.Id); bodies = Math.Max(bodies, _link!.Beasts.Count(b => b.Came?.What == Errand.Thing && b.Foe.Alive && b.InSight)); helpers = Math.Max(helpers, _link.Beasts.Count(b => b.Came?.What == Errand.Helps && b.Foe.Alive && b.InSight));
                before.Enqueue((_link.Time, fight.Marks.Exists(k => k is { Shown: true, False: false, LandsIn: < 0.2f } && Under(k, plain, 0.6f)) || fight.Grounds.Exists(g => g.Reaches(plain)))); while (before.Count > 600) before.Dequeue();
                Vector3 Way(Vector3 to) { var way = (to - me) with { Y = 0 }; return way.Length() < 0.25f ? Vector3.Zero : way.Normalized(); } Intent Near(Vector3 at, float bulk) { var way = (at - me) with { Y = 0 }; return way.Length() - bulk < 1.8f ? new Intent { Attack = _link!.Time * 2 % 1 < 0.2, Move = way.Normalized() * 0.1f, Aim = way.Normalized() } : new Intent { Move = Way(at), Aim = way.Normalized() }; }
                if (Space.Length(Space.Flat(plain - fight.Middle)) > fight.Radius - 1.5f) return new Intent { Move = Way(fight.Middle.Seen()), Aim = _camera.Forward };
                foreach (var k in fight.Marks) if (k is { Shown: true, False: false } && Under(k, plain, 0.4f)) return new Intent { Move = Way(k.WayOut(k.Reaches(plain) ? plain : plain + Space.Flat(k.At - plain) * 0.1f).Seen()), Aim = _camera.Forward };
                if (_creatures.Where((c, i) => c.Foe.Alive && c.Visible && _link!.Beasts[i].Came?.What == Errand.Thing).MinBy(c => c.Position.DistanceTo(me)) is { } thing) return Near(thing.Position, thing.Bulk);
                return boss.Visible ? Near(boss.Position, boss.Bulk) : new Intent { Aim = _camera.Forward };
            };
            Check($"{id}, level {boss.Foe.Level}, begins the fight", await Until(() => fight.Fighting, 25)); if (!fight.Fighting) return; await Wait(1); Check($"the screen says who it is: {Focus()?.Kind.Id}", Focus() == boss);
            Check($"it falls: {boss.Foe.Hp / boss.Foe.MaxHp:P0}", await Until(() => !boss.Foe.Alive, 140)); GD.Print($"    parts {string.Join(" ", parts)}, {most} marks at once, {string.Join(" ", shown.Order())}; heard {string.Join(" ", seen.Order())}; {bodies} things to break, {helpers} helpers, {led} times put somewhere, {blows} blows, health {boss.Foe.Hp / boss.Foe.MaxHp:P0}");
            Check($"all three parts were seen, and all or at least three of its moves", parts.SetEquals([1, 2, 3]) && shown.Count >= Math.Min(3, fight.Def.Moves.Count) && seen.Contains("part")); Check($"every blow came from a mark that lay under them: {fair} of {blows}{string.Concat(odd.Take(5).Select(o => "\n    " + o))}", fair == blows);
            _errand = () => new Intent { Aim = _camera.Forward }; await Wait(4); Check($"nothing is left of the fight: {fight.Marks.Count} marks, {_creatures.Where((c, i) => c.Visible && c.Foe.Alive && _link!.Beasts[i].Came?.What is Errand.Thing or Errand.Helps).Count()} bodies", fight.Marks.Count == 0 && !fight.Fighting); Check($"nobody was put back but by the boss: {_putBack - put} times, {led} by it", _putBack - put - led <= 2); _onGreat = null;
        }
        else if (asked == "mouth")
        {
            // Through a way down to the Underdeep, and up again.
            await Until(() => _arrived < 0 && DoorHere is not null, 20); if (DoorHere is not { } door) { Check("they stand before a door", false); return; } var put = _putBack;
            foreach (var up in new[] { false, true })
            {
                var from = up ? _doors.OtherEnd(door) : door; var to = up ? door : _doors.OtherEnd(door); Check($"it is offered: {_hud.Offered}", _hud.Offered == Word(up ? "enter.up" : "enter.down")); await Once(new Intent { Use = true }); Check("they are inside", await Until(() => _den is not null, 4)); if (_den is not { } den) return; await Wait(1.5);
                var begin = up ? den.FarEnd!.Value : den.Landing; var end = up ? den.Landing : den.FarEnd!.Value; Check($"at the right end, {_player.Position.DistanceTo(begin):0.0} m off, in {_hud.PlaceName}", _player.Position.DistanceTo(begin) < 2 && _player.Grounded);
                _errand = () => { if (_den is null) return new Intent(); _bot!.Deep = _den; var want = _bot.Go(_player, end); want.Aim = _camera.Forward; return want; }; Check("they walk through", await Until(() => (_player.Position - end with { Y = _player.Position.Y }).Length() < 1.2f, 120)); await Once(new Intent()); await Wait(0.3); Check($"the way out is offered: {_hud.Offered}", _hud.Offered is not null); await Once(new Intent { Use = true });
                Check("they are out", await Until(() => _den is null, 5)); await Until(() => _arrived < 0, 30); await Wait(1.5); Check($"{_player.Position.DistanceTo(to.Front):0.0} m from the other door, {_hud.PlaceName}, deep {_world.Deep}", _player.Position.DistanceTo(to.Front) < 3 && _player.Grounded && _world.Deep == !up);
            }
            Check($"nobody was put back: {_putBack - put}", _putBack - put <= 4);
        }
        else if (asked is "ferry" or "shore")
        {
            // One takes the boat there and back. The other sees them leave and come again.
            var way = _world.Wide!.Earth.Boats.First(b => !b.Lair); var a = _boats.On(way.A, way.A.Length - 2); var b = _boats.On(way.B, way.B.Length - 2); var all = _content.Config.Spec.Boats.Seconds; await Until(() => _arrived < 0 && _boats.Stands(_player.Position), 20); await Wait(0.5);
            if (asked == "shore")
            {
                Check("somebody goes aboard", await Until(() => _partners.Values.Any(p => p.Sails), 60)); var one = _partners.Values.FirstOrDefault(p => p.Sails); if (one is null) { Check("they are seen", false); return; } await Wait(6); Check($"they stand {one.Position.Y - _world.Wide.Sea:0.0} m above the sea, {one.Position.DistanceTo(a):0} m off", Math.Abs(one.Position.Y - _world.Wide.Sea - Boats.Deck) < 0.3 && one.Position.DistanceTo(a) > 5);
                Check("they are out of sight", await Until(() => _partners.Count == 0, all)); Check("and come back", await Until(() => _partners.Values.Any(p => p.Sails), all * 2 + 20)); Check("they step ashore", await Until(() => _partners.Values.Any(p => !p.Sails && p.Position.DistanceTo(a) < 4), all));
            }
            else
            {
            async Task Rides(BoatLanding from, BoatLanding to, string goal, int n)
            {
                Check($"they walk out on the planks: {_player.Position}", await Walk(_boats.On(from, from.Length - 2), 0.8f, 40) && Math.Abs(_player.Position.Y - _world.Wide!.Sea - Boats.Deck) < 0.4); Check($"the boat is offered: {_hud.Offered}", _hud.Offered?.Contains(Areas.PlaceName(_content, goal)) == true);
                var coin = Own().Coin; await Once(new Intent { Use = true }); Check("they are aboard", await Until(() => _aboard is not null)); if (_aboard is null) return; Check($"for {coin - Own().Coin} coin", Own().Coin == coin - _content.Config.Spec.Boats.Coin); var last = _player.Position; var jump = 0f; var least = 99f; var begun = _link!.Time;
                _errand = () => new Intent { Move = Vector3.Forward, Jump = true, Aim = _camera.Forward }; await Until(() => { var p = _player.Position; var step = p.DistanceTo(last); if (step < 5) jump = Math.Max(jump, step); last = p; least = Math.Min(least, _world.Wide!.Sea - _world.Wide.Height(p.X, p.Z)); return _aboard is null; }, all + 3); _errand = () => new Intent { Aim = _camera.Forward };
                Check($"after {_link.Time - begun:0} s they are off it, over water at least {least:0.0} m deep, at most {jump:0.00} m in a frame", _aboard is null && Math.Abs(_link.Time - begun - all) < 2 && least > 0.5); await Until(() => _arrived < 0, 20); await Wait(1.5);
                var end = _boats.On(to, to.Length - Ashore); Check($"they stand on the planks of {goal}, {_player.Position.DistanceTo(end):0.0} m off", _player.Position.DistanceTo(end) < 1.5 && _player.Grounded);
            }
            await Rides(way.A, way.B, way.To, 1); var put = _putBack; await Walk(_boats.On(way.B, 3), 0.8f, 30); OpenMap(); Check("the map opens", await Until(() => _map is { Names.Count: > 0 }, 5)); Check($"it knows {string.Join(", ", _map?.Names ?? [])}", _map?.Names.Count > 0); if (_map is not null) CloseMap(); await Wait(0.3);
            Check($"nobody was put back on the planks: {_putBack - put}", _putBack == put); await Rides(way.B, way.A, way.From, 2); await Walk(_boats.On(way.A, 2), 0.8f, 30); Check($"nobody was put back: {_putBack - put - 1}", _putBack == put + 1);
            }
        }
        else if (asked is "raid" or "mends")
        {
            // One raid for both. One fights beside the guards, the other dresses their wounds.
            var fights = asked == "raid"; var part = 0; var posts = Enumerable.Range(0, RaidRules.Guards.Length).Select(i => Guard(i)).ToList(); Check("the bell rings for both", await Until(() => RaidThere is { Coming: true }, 10)); Check($"the corner tells of it: {RaidNote()?.What}", RaidNote() is not null);
            Check("the guards go to their posts", await Until(() => Enumerable.Range(0, posts.Count).All(i => new Vector2(posts[i].Position.X, posts[i].Position.Z).DistanceTo(Posts[i]) < 1), 60)); Check("they come", await Until(() => RaidThere is { Coming: false }, 60)); Check($"both see how many: {RaidThere?.Left}", RaidThere?.Left >= RaidRules.Count[0] + RaidRules.MoreEach);
            Check("and see them", await Until(() => Raiders.Any(c => c.Visible && c.Solid), 30)); var seen = Raiders.First(c => c.Visible); Check($"a {seen.Kind.Id}, {seen.Position.DistanceTo(_player.Position):0} m away", seen.Foe.Raids && seen.Kind.Id == RaidRules.Raider);
            if (fights) { await Until(() => RaidThere is { } r && Array.Exists(r.Guards, g => g is > 0 and < 65), 60); var bot = new Bot(5); _errand = () => bot.Think(_player, _creatures, _fight); }
            else
            {
                var i = -1; Check("a guard is hurt enough for a bandage", await Until(() => (i = Array.FindIndex(RaidThere?.Guards ?? [], g => g is > 0 and <= 75)) >= 0, 90)); if (i < 0) return; Check($"they walk to {posts[i].Called}, who has {RaidThere?.Guards.ElementAtOrDefault(i)}%", await Walk(posts[i].Position, 1.6f)); var had = Has("bandage"); var share = RaidThere?.Share; Check($"it is offered: {_hud.Offered}", _hud.Offered == _questOffer && _questOffer != "");
                await Once(new Intent { Use = true }); Check($"the wounds are dressed: {had} bandages, then {Has("bandage")}", await Until(() => Has("bandage") == had - 1)); Check($"and it counts: {share}%, then {RaidThere?.Share}%", await Until(() => (part = RaidThere?.Share ?? 0) > share)); await Walk(_player.Position + new Vector3(12, 0, 12), 1);
            }
            await Until(() => { part = Math.Max(part, RaidThere?.Share ?? 0); return RaidThere is null; }, 400); Check($"it is over, with {part}% of what it takes", RaidThere is null); _errand = () => new Intent { Aim = _camera.Forward }; var due = part >= 100 ? 1 : 0; Check($"towns defended: {_fight.Life.Counter(Counters.TownsDefended)}", await Until(() => _fight.Life.Counter(Counters.TownsDefended) == due, 45));
            Check("the guards go back to their day", await Until(() => posts.TrueForAll(p => p.Led is null), 90));
        }
        else if (asked is "hunted" or "friend")
        {
            // Soldiers come for one of them. The other strikes them all the same, once by mistake and then on purpose.
            var hunted = asked == "hunted"; Check("soldiers come", await Until(() => Hunters.Any(c => c.Solid && c.Visible), 40)); var all = Hunters.ToList(); Check($"the corner tells the one they are after: {PatrolNote()}", (await Until(() => PatrolNote() is not null, 3)) == hunted); Check($"they have to do with that one alone: {all.Count}", all.Count == 2 && all.TrueForAll(c => _fight.Concerns(c.Foe) == hunted));
            var coin = Own().Coin; var xp = _fight.Life.XpEarned; var bot = new Bot(5);
            if (hunted) _errand = () => bot.Think(_player, _creatures, _fight);
            else
            {
                var swings = false; // the other fights them where it meets them, so the friend goes there too
                _errand = () => { if (all.Where(c => c.Solid).MinBy(c => c.Position.DistanceTo(_player.Position)) is not { } c) return new Intent(); var to = (c.Position - _player.Position) with { Y = 0 }; return new Intent { Move = to.Length() > 1.7f ? to.Normalized() : Vector3.Zero, Attack = swings && to.Length() < 2.2f, Aim = to.Normalized() }; };
                Check("they come near", await Until(() => all.Exists(c => c.Solid && c.Position.DistanceTo(_player.Position) < 12), 40)); swings = true;
                Check("a first blow only brings a warning", await Until(() => _warnings == 1, 40)); swings = false; Check("and nothing else", all.TrueForAll(c => !_fight.Concerns(c.Foe))); await Wait(Justice.Grace + 0.3); swings = true;
                Check("a second one counts", await Until(() => all.Exists(c => _fight.Concerns(c.Foe)), 40)); Check($"for all of them, and with one warning: {_warnings}", _warnings == 1 && all.TrueForAll(c => _fight.Concerns(c.Foe))); _errand = () => bot.Think(_player, all, _fight);
            }
            Check("it ends", await Until(() => all.TrueForAll(c => !c.Solid || !c.Visible), 100)); _errand = () => new Intent { Aim = _camera.Forward }; await Until(() => !_fight.InFight, 15); await Wait(1);
            if (hunted) Check($"nobody hunts them any more today: {PatrolNote()}", PatrolNote() is null && _fight.Life.Patrol is null && _fight.Life.LastPatrol >= 0); else Check($"it paid nothing: {coin} coin, then {Own().Coin}, {xp:0} experience, then {_fight.Life.XpEarned:0}", Own().Coin == coin && _fight.Life.XpEarned == xp);
        }
        else if (asked is "bold" or "sees")
        {
            // One strikes the smith, pays for it, and then kills him. The other sees it all and hears his last words.
            const string smith = "bertram_oake"; var bold = asked == "bold"; var who = _folk.All.First(p => p.Def.Id == smith); Creature? Body() => _creatures.Find(c => c.Foe.Person == smith && c.Visible); var other = _folk.All.First(p => p.Def.Id == who.Def.Close[0]);
            async Task Attack()
            {
                Check($"they walk to {who.Called}", await Walk(who.Position, 1.7f)); await Once(new Intent { Use = true }); Check("a talk begins", await Until(() => _talk is not null)); if (_talk is null) return; await Wait(0.3);
                Press(_talk.Choices.GetValueOrDefault("attack"), "attack"); await Wait(0.2); Press(_talk.Choices.GetValueOrDefault("yes"), "yes"); Check("the talk is over", await Until(() => _talk is null));
            }
            var again = 0.0; void Strikes(Func<bool> until, double every = 0) => _errand = () => { if (until() || Body() is not { Solid: true } c) return new Intent(); var to = (c.Position - _player.Position) with { Y = 0 }; return new Intent { Move = to.Length() > 1.6f ? to.Normalized() : Vector3.Zero, Sprint = to.Length() > 4, Attack = to.Length() < 2.4f && _link!.Time >= again && (again = _link.Time + every) > 0, Aim = to.Normalized() }; };
            var coin = Own().Coin; if (bold) { await Wait(1); await Attack(); }
            Check("everybody sees him in a fight", await Until(() => Body() is not null && !who.Visible, 30)); Check("it is the fight of one", Body() is { } b && _fight.Concerns(b.Foe) == bold); Check($"he has his own name: {NameOf(Body()!)}", NameOf(Body()!) == who.Called);
            if (bold)
            {
                Strikes(() => _fight.Life.Wrongs.Exists(w => w.Person == smith), 2); var struck = await Until(() => _fight.Life.Wrongs.Exists(w => w.Person == smith), 20); Check($"a blow lands, and leaves him {Body()?.Foe.Hp:0} of {Body()?.Foe.MaxHp:0}", struck); _errand = () => new Intent { Aim = _camera.Forward };
                Check("a guard asks for a fine", await Until(() => _talk is { Fined: true }, 60)); if (_talk is null) return; await Wait(0.3); var fine = _fight.Fine; Press(_talk.Choices.GetValueOrDefault("pay"), "pay"); var paid = await Until(() => _talk is null && Own().Coin == coin - fine); Check($"it is paid: {coin} coin, then {Own().Coin}", paid); 
            }
            Check("he goes back to his work", await Until(() => Body() is null && who.Visible && who.Led is not null, 60)); Check("and is there", await Until(() => who.Led is null, 120));
            if (bold) { await Wait(2); await Attack(); Strikes(() => false); }
            Check("he falls", await Until(() => !Losses.Lives(_fight.Life, smith), 90)); Check($"by whose hand: {_fight.Life.Dead.GetValueOrDefault(smith)?.Mine}", _fight.Life.Dead.GetValueOrDefault(smith)?.Mine == bold);
            if (bold) { Check($"the guards come: {string.Join(", ", _creatures.Where(c => c.Visible && c.Foe.Person is not null && c.Foe.Person != smith).Select(c => c.Foe.Person))}", await Until(() => _creatures.Exists(c => c.Visible && c.Solid && c.Foe.Person is { } g && g != smith), 40)); var bot = new Bot(5); _errand = () => bot.Think(_player, _creatures, _fight); await Wait(15); }
            else
            {
                Check("he lies there", await Until(() => Body() is { Solid: false }, 3)); if (Body() is not { } lies) return; Check("they go to him", await Walk(lies.Position, 1.4f)); Check($"it is offered: {_hud.Offered}", _hud.Offered == Word("dying.key", who.Called)); await Once(new Intent { Use = true });
                Check("the last words are heard", await Until(() => _fight.Life.Dead[smith].Words == LastWords.Heard)); Check($"for {other.Called}", _fight.CarriesWordsFor(other.Def) == smith); Check($"nobody is after them: {_fight.InFight}", !_fight.InFight && Reputation.TownOpen(_fight.Life));
            }
        }
        else if (asked is "thief" or "watch_out")
        {
            // Two rob the same baskets, each for themselves. One is seen by a guard, and the other isn't told of it.
            var first = asked == "thief"; Wares.Ware At(string place) => _wares.All.First(w => w.Place.Id == place); async Task Hold(double seconds) { var begun = true; _errand = () => { var want = new Intent { Use = begun, Using = true, Aim = _camera.Forward }; begun = false; return want; }; await Wait(0.3); await Until(() => !_fight.Stealing, seconds); _errand = () => new Intent { Aim = _camera.Forward }; }
            int Unseen() => (int)_fight.Life.Counter(Counters.TheftsUnseen); int Goods() => Own().Goods.Values.Sum(); var w = At("gate_stall"); if (!first) await Wait(1);
            Check($"they go to the {w.Place.Id}", await Walk(w.At, 1.3f)); await Wait(0.5); Check($"it is offered: {_hud.Offered}", _hud.Offered?.StartsWith("Hold to steal") == true); var had = Goods(); var wrongs = _fight.Life.Wrongs.Count;
            await Hold(0.6); await Wait(1); Check("letting go stops it", Goods() == had && Theft.Here(_fight.Life, w.Place) && !_fight.Stealing); await Hold(4); var theirs = await Until(() => Goods() > had && !Theft.Here(_fight.Life, w.Place)); Check($"then it is theirs: {Goods() - had} things", theirs); await Wait(0.3); Check("the basket is empty here", !w.Goods.Visible); Check($"seen {_fight.Life.Wrongs.Count - wrongs}, unseen {Unseen()}", _fight.Life.Wrongs.Count - wrongs + Unseen() == 1);
            // One stands before somebody, who looks up at them. The other comes from behind.
            var who = _folk.All.Where(p => p.Visible && !p.Def.Child && !Attacks.IsGuard(p.Def) && !p.At(_world.Sky.Hour).Walks).MinBy(p => p.Position.DistanceTo(w.At))!; var spot = new Vector2(who.Position.X, who.Position.Z); var way = Enumerable.Range(0, 24).Select(i => Vector2.FromAngle(i * Mathf.Tau / 24)).FirstOrDefault(a => _world.Free(spot + a * 2.4f, 0.6f) && _world.Free(spot - a * 1.5f, 0.6f) && _world.Free(spot - a * 3, 0.6f)); Check($"there is room around {who.Called}: {way}", way != default);
            Vector3 By(float far) => _world.On(spot.X + way.X * far, spot.Y + way.Y * far);
            if (!first) { Check("they stand before them", await Hike(By(2.4f), 0.5f, 40)); Check("who looks up", await Until(() => OffFace(who) < 10, 5)); await Wait(30); Check("nobody was robbed here", Theft.HasPurse(_fight.Life, who.Def)); }
            else
            {
                await Wait(8); Check("they go around", await Hike(By(-6), 1, 40)); await Once(new Intent { Sneak = true }); Check("and sneak up", await Until(() => _fight.Sneaking) && await Walk(who.Position, 1.6f)); Check($"off their face by {OffFace(who):0} degrees", OffFace(who) > 90); Check($"it is offered: {_hud.Offered}", _hud.Offered?.StartsWith("Hold to empty") == true);
                var coin = Own().Coin; await Hold(3); var emptied = await Until(() => Own().Coin == coin + _content.Factions.Rules.Theft.PocketCoin); Check($"the pocket is empty: {coin} coin, then {Own().Coin}", emptied); Check("and stays so", !Theft.HasPurse(_fight.Life, who.Def));
            }
        }
        else if (asked is "delve" or "delves")
        {
            // Two go through the whole dungeon. Everybody has the chest for themselves, and there is one core for both.
            var first = asked == "delve"; if (!first) await Wait(2); Check("they walk to the ruin", await Hike(_dungeon.Door, 1.8f, 60)); var chest = -1; var crystals = Has("shard"); var delve = new Delve { Told = true };
            _errand = () => { if (chest < 0 && _dungeon.State.ChestOpen) chest = Own().Goods.Values.Sum() + Own().Coin; return delve.Done || delve.Stuck ? new Intent() : delve.Think(_bot!, _player, _creatures, _dungeon, _fight); };
            Check("they come through all of it", await Until(() => delve.Done || delve.Stuck, 500) && delve.Done); Check($"the chest was opened, with {chest} things after it", chest >= 0); Check("the core is dark", _dungeon.State.Dark); Check($"back in the open: {_player.Position}", !Dungeon.Under(_player.Position) && _player.Position.DistanceTo(_dungeon.Door) < 4);
            Check($"crystals: {crystals}, then {Has("shard")}", true); await Wait(2);
        }
        else if (asked == "talk")
        {
            // Two talk to the same person at once. Neither is told what the other hears.
            var who = _folk.All.Where(p => p.Visible && !p.Def.Child && !p.At(_world.Sky.Hour).Walks && !Attacks.IsGuard(p.Def)).MinBy(p => p.Position.DistanceTo(_player.Position))!; var id = who.Def.Id; Acquaintance? Known() => _fight.Life.People.GetValueOrDefault(id);
            Check($"they walk to {who.Called}", await Walk(who.Position, 1.7f)); Check($"it is offered: {_hud.Offered}", _hud.Offered == Word("talk.key", who.Called)); await Once(new Intent { Use = true }); Check("a talk begins", await Until(() => _talk is not null)); if (_talk is null) return; await Wait(0.3);
            for (var i = 0; i < 3; i++) { var lines = Known()?.Lines ?? 0; Press(_talk.Choices.GetValueOrDefault("chat"), "chat"); Check($"they say something: {_talk.Says}", await Until(() => Known()?.Lines == lines + 1) && _talk.Says != ""); await Wait(0.3); }
            Check($"it is remembered: {_talk.Note}", Known()!.Memories.Exists(m => m.Kind == "talk")); Press(_talk.Choices.GetValueOrDefault("gift"), "gift"); await Wait(0.1); var had = Has("iron"); Press(_talk.Choices.GetValueOrDefault("give.iron"), "iron as a gift");
            Check("a gift is taken", await Until(() => Has("iron") < had && Known()!.Memories.Exists(m => m.Kind == "gift"))); await Wait(0.3); Check($"and thanked for: {_talk.Says} {_talk.Note}", _talk.Note != ""); Check("one a day", _talk.Choices["gift"].Disabled);
            var asks = _content.People.Requests[0]; Press(_talk.Choices.GetValueOrDefault($"ask.{asks.Id}"), asks.Id); await Wait(0.1); Press(_talk.Choices.GetValueOrDefault("plain"), "plain"); Check("a question is answered", await Until(() => _talk.Choices.ContainsKey("chat"))); Check($"with: {_talk.Says}", _fight.MayAsk(who.Def, asks) != TalkUse.Done); CloseTalk(); Check("they part", _talk is null); await Wait(0.3);

            await Once(new Intent { Arrange = true }); Check("the skills open", await Until(() => _skills is not null)); if (_skills is null) return; var bar = _fight.Usable.ToList(); Check($"there is something to move: {string.Join(", ", bar)}", bar.Count > 1); if (bar.Count < 2) return;
            Press(_skills.Open.GetValueOrDefault(bar[1]), bar[1]); Press(_skills.Open.GetValueOrDefault(bar[0]), bar[0]); Check("two change places", await Until(() => _fight.Usable.First() == bar[1])); await Wait(0.2);
            _skills.Open[bar[0]].GrabFocus(); await Wait(0.1); Press(_skills.Rest, "sleep"); Check($"{bar[0]} is put to sleep", await Until(() => _fight.Asleep(bar[0]))); await Wait(0.2); _skills.Open[bar[0]].GrabFocus(); await Wait(0.1); Press(_skills.Rest, "wake"); Check("and wakes", await Until(() => !_fight.Asleep(bar[0]))); CloseSkills(); await Wait(0.3);

            await Once(new Intent { Weave = true }); Check("weaving opens", await Until(() => _weaving is not null)); if (_weaving is null) return; var spell = _weaving.Open.First(o => !o.Value.Disabled && !_fight.Life.Skills.ContainsKey(o.Key)).Key; Press(_weaving.Open[spell], spell); await Wait(0.1); if (_weaving is not null && _fight.Learning != spell) Press(_weaving.Open.GetValueOrDefault(spell), spell);
            Check($"{spell} is taken up", await Until(() => _fight.Learning == spell)); await Wait(0.3); Check("and the page closes", _weaving is null); CloseWeaving();
        }
        else if (asked == "golem")
        {
            // Two skills become Golem Craft on the page, and the server hears the second yes. The golem was nearly done.
            await Once(new Intent { Arrange = true }); Check("the Skills page opens", _skills is not null); if (_skills is null) return; Press(_skills.Open.GetValueOrDefault("fuse:golem_craft"), "what two of them could do"); Press(_skills?.Rest, "make them one"); await Wait(0.5); Check($"once is not enough: {_skills?.Rest.Text}", _fight.Life.Skills.ContainsKey("smithing"));
            Press(_skills?.Rest, "yes"); Check("the server makes them one", await Until(() => _fight.Life.Skills.ContainsKey("golem_craft") && !_fight.Life.Skills.ContainsKey("smithing"))); Check("and the page shows it", _skills?.Open.ContainsKey("fuse:golem_craft") == false && _skills.Open.ContainsKey("golem_craft")); CloseSkills();
            var bench = _stations.All.Where(s => s.Id == Crafting.Workbench).MinBy(s => s.At.DistanceTo(_player.Position))!; Check("they walk to the workbench", await Walk(bench.At, 1.8f)); await Once(new Intent { Use = true }); if (_craft is null) { Check("its page opens", false); return; }
            Press(_craft.Open.Find(o => o.What.Id == "golem:oak").On, "a golem of oak"); Press(_craft.Actions.GetValueOrDefault("one"), "go on"); Check("it stands up", await Until(() => _fight.Pack.Followers.Any(), 12)); await Wait(0.3); Check($"and the page says so: {_craft?.Told}", _hud.Finds.Contains(Word("craft.golem_stands", _content.Name("material", "oak")))); CloseCraft(); if (_fight.Pack.Followers.FirstOrDefault() is not Golem golem) return;
            PetSeen? It() => _fight.Pack.Followers.FirstOrDefault() is { } one ? Mine(one) : null; await Until(() => It() is not null, 3); await Walk(_player.Position + new Vector3(4, 0, 0), 0.5f, 5); await Wait(2); Check($"it walks along, {It()?.Position.DistanceTo(_player.Position):0.0} m away", It()?.Position.DistanceTo(_player.Position) < 5 && It()!.Kind.StandIn != "");
            await Once(new Intent { Beasts = true }); if (_tending is null) { Check("the page to look after it opens", false); return; } Check($"it can do: {string.Join(", ", _tending.Choices.Where(c => !c.Value.Disabled).Select(c => c.Key))}", _tending.Choices.ContainsKey("release.0")); var (fuel, had) = (golem.Fuel, Has("shard"));
            Press(_tending.Choices.GetValueOrDefault("feed.0"), "fuel"); Check("a shard is fuel", await Until(() => Has("shard") == had - 1 && _fight.Pack.Followers.FirstOrDefault() is Golem { Fuel: var now } && now > fuel + 30)); await Wait(0.3); var oak = Has("oak");
            Press(_tending?.Choices.GetValueOrDefault("release.0"), "take it apart"); Press(_tending?.Choices.GetValueOrDefault("release.0"), "sure"); Check("it is gone, and some oak is back", await Until(() => !_fight.Pack.Followers.Any() && Has("oak") > oak)); Check("for everybody", await Until(() => _pets.Count == 0)); CloseBeasts();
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
