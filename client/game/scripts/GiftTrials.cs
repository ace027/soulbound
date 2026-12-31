using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>"--gifts": every birthright of the slice is used in the real world, with its walls, creatures and doors, and the results are printed. "--birth-shots=FOLDER": pictures of the first birth and of birthrights in play.</summary>
public partial class Main
{
    private const float Beat = 1 / 60f;

    private async void TryGifts()
    {
        var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(','); var bad = 0; var pages = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--page-shots="))?[13..]; if (pages is not null) { RenderingServer.RenderLoopEnabled = false; GetViewport().Disable3D = true; }
        async System.Threading.Tasks.Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        async System.Threading.Tasks.Task<bool> Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null, bool heal = false)
        {
            for (var t = 0f; t < seconds; t += Beat) { if (heal) _fight.Life.Hp = Full(); Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) return true; await Frame(); }
            return until is null;
        }
        double Full() => LifeEngine.Derive(_fight.Life).MaxHp;
        void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {_fight.Life.Birthright?.Id,-16} {what}"); }
        async System.Threading.Tasks.Task<Creature> Beside(Kind kind, float gap, bool angry = true)
        {
            var foe = _creatures.First(c => c.Kind == kind && c.Room < 0); Stand(foe.Position + new Vector3(0, 0, -gap), 0); if (angry) foe.Provoke(); await Run(0.1f); return foe;
        }
        async System.Threading.Tasks.Task Open(float x, float z, float yaw) { Stand(_world.On(x, z), yaw); foreach (var c in _creatures) c.Forget(); await Run(0.2f); }
        void Arrow() { _fight.Life.Belongings!.Main = new Gear { Kind = "bow", Material = "oak" }; }
        double LiveSeconds() { _fight.Heartened(); return _fight.CrySecondsLeft; }
        void Below(Vector3 at, float yaw) { Descend(); Stand(at, yaw); }
        void Remember(LifeState l) { foreach (var (deed, much) in new[] { (Counters.DamageTaken, 20.0), (Counters.NearDeathFights, 1), (Counters.Ambushes, 5), (Counters.TerrorFoesFaced, 1), (LiveCounters.PlantsPicked, 4), (LiveCounters.OreMined, 3), (LiveCounters.CriticalHits, 2) }) l.Counters[deed] = much; }
        HeldQuest Branch(LifeState l) { foreach (var s in l.Standings.Values) s.Now = 30; l.Quests.Board.Add("fence"); _fight.Take(_content.Quests.ById["fence"], false); var q = Quests.Holds(l, "fence")!; _fight.Use(q, Quests.Open(l, q).First(w => w.Id == "turnips"), "far_meadow_edge"); return q; }
        async System.Threading.Tasks.Task Decide(HeldQuest q) { await Open(60, 40, 0); OpenTalk(_folk.All.First(p => p.Def.Id == _content.Quests.ById[q.Id].Giver)); _talk!.Choices[$"quest.{q.Id}"].EmitSignal(BaseButton.SignalName.Pressed); }
        string[] Lines() => [.. _talk!.FindChildren("*", "Label", true, false).Cast<Label>().Select(l => l.Text).Where(t => t != "")];
        await Frame(); await Frame();

        // Those that need other players are tried with two games on a server: server/played-server/run-errands-test.py, "doors" and "orders".
        foreach (var def in _content.Birthrights.Values.Where(b => b is { Playable: true, NeedsOthers: false } || only?.Contains(b.Id) == true && OS.GetCmdlineUserArgs().Contains("--measure")).OrderBy(b => b.Number))
        {
            if (only is not null && !only.Contains(def.Id)) continue;
            CloseFallen(); _soul.LastBirthright = null; BeginLife(Holding(def.Id)); await Run(0.2f); var stirred = ""; _fight.GiftStirred += id => stirred = id; _blows.Clear(); var press = new Intent { Gift = true };
            switch (def.Id)
            {
                case "second_wind":
                    await Beside(Kind.Boar, 3); _fight.Life.Hp = Full() * 0.32; var low = 1.0; await Run(20, until: () => { if (stirred == "") low = _fight.Life.Hp / Full(); return stirred != ""; }); Check($"woke below 30% HP: {_fight.Life.Hp / Full():P0} after the blow and the help", stirred == def.Id); break;
                case "read_the_blade":
                    // Guard on the flash alone, as a person would.
                    var flashes = 0; var hold = 0f; await Beside(Kind.Boar, 3); await Run(40, () => { hold -= Beat; if (_gifts.Warnings > flashes) { flashes = _gifts.Warnings; hold = 0.6f; } return new Intent { Guard = hold > 0 }; }, heal: true);
                    Check($"{flashes} flashes; blows " + string.Join(", ", _blows.Select(b => $"{b.Key} {b.Value}")), flashes > 3 && _blows.GetValueOrDefault(BlowOutcome.Parried) >= flashes - 1); break;
                case "grudgebearer":
                    await Beside(Kind.Boar, 3); var none = _gifts.Press(default); await Run(20, until: () => _blows.GetValueOrDefault(BlowOutcome.Hit) > 0, heal: true); await Run(0.1f, () => press); Check($"no one to mark before a blow ({none}), then marks {_fight.Marked?.Def.Id}", none == GiftUse.NoTarget && _fight.Marked is not null); break;
                case "momentum":
                    var knight = await Beside(Kind.Knight, 2); var quickest = 9.0; await Run(25, () => { knight.Foe.Hp = knight.Foe.MaxHp; var block = knight.BlowIn is < 0.75f; return new Intent { Attack = !block, Guard = block }; }, () => { if (_fight.CurrentSwing is { } s) quickest = Math.Min(quickest, s.Seconds / _content.Config.Assumed.LiveCombat.SwingSeconds[s.Step]); return quickest < 0.84; }, heal: true); Check($"swings take {quickest:P0} of their usual time at the full stack", quickest < 0.84); break;
                case "duelists_call":
                    var rival = await Beside(Kind.Bandit, 8, angry: false); await Run(Beat, () => press); Check($"calls {_fight.DuelWith?.Def.Id} for {_fight.DuelSecondsLeft:0} s, and it comes {rival.Angry}", _fight.DuelWith == rival.Foe && rival.Angry); break;
                case "second_skin": await Beside(Kind.Boar, 3); Check("wakes after five blows of one type", await Run(60, until: () => stirred == def.Id, heal: true) && _blows.GetValueOrDefault(BlowOutcome.Hit) == 6); break;
                case "stubborn_heart": await Beside(Kind.Boar, 3); _fight.Life.Hp = 1; await Run(20, until: () => _fallen is not null); Check($"{FallenScreen.Clock(_fight.RevivalSecondsLeft)} left to be revived", _fight.RevivalSecondsLeft > 7190); break;
                case "borrowed_time":
                    await Beside(Kind.Boar, 3); _fight.Life.Hp = 1; await Run(20, until: () => _fight.Borrowing); var up = !_fight.Fallen && _fallen is null; await Open(40, -60, 0); await Run(65, until: () => _fallen is not null);
                    Check($"stands through the blow {up}; falls a minute later, away from any fight, with {FallenScreen.Clock(_fight.RevivalSecondsLeft)} left", up && _fallen is not null && _player.Down && _fight.RevivalSecondsLeft is > 1790 and <= 1800); break;
                case "cats_fall":
                    await Open(60, 40, 0); _player.Carry(_player.Position + Vector3.Up * 14.5f); await Run(4, until: () => stirred != ""); Check($"lands from 14.5 m with {_fight.Life.Hp / Full():P0} of its health", stirred == def.Id && _fight.Life.Hp >= Full() && !_fight.Fallen);
                    _player.Carry(_player.Position + Vector3.Up * 20); await Run(4, until: () => _fight.Life.Hp < Full()); Check($"from 20 m it keeps {_fight.Life.Hp / Full():P0}", _fight.Life.Hp / Full() is > 0.4 and < 0.6); break;
                case "deep_lungs":
                    Stand(_world.On(Land.Deep.X, Land.Deep.Y), 0); foreach (var c in _creatures) c.Forget(); await Run(60, () => new Intent { Dive = true }); Check($"a minute under water: {_hud.Gasp}, and {_fight.WaterSpeed(false) * 5.2:0.0} m/s", _fight.Under && _fight.Life.Hp >= Full() && _fight.Effort.Breath is > 85 and < 100 && _fight.WaterSpeed(false) > 0.64); break;
                case "weatherborn":
                    await Open(60, 40, 0); var ignored = new HashSet<string>(); _fight.Dangers!.Ignored += h => ignored.Add(h.Id);
                    for (var i = 0; i < 60 && ignored.Count < 2; i++) { _fight.Dangers.Advance(1e7, new Surroundings("sunfields", 1)); await Run(0.2f); } Check($"{string.Join(" and ", ignored)} come to nothing", stirred == def.Id && ignored.Count == 2 && _fight.Life.Hp >= Full() && _fight.Dangers.Coming is null && !_fight.Lingers); break;
                case "keen_nose": await Open(0, 12, 0); await Run(40); Check($"{_gifts.Scent} marks of passing creatures nearby after 40 s", _gifts.Scent > 3); break;
                case "fleetfoot":
                    await Open(60, 40, 0); Intent Dash() => new() { Move = Vector3.Back, Sprint = true }; await Run(1, Dash); var a = _player.Speed; Check($"sprints at {a:0.0} m a second, against 8.0", a is > 9.0f and < 9.4f); break;
                case "wayfinder":
                    await Open(30, 0, 0); var one = _hud.Way; Stand(_world.On(40, 170), Mathf.Pi); await Run(0.2f); Check($"near the start: {one}; near the town, looking away: {_hud.Way}", one.Contains("wayshrine") && one.Contains("30") && _hud.Way.Contains("Dawnwick")); break;
                case "featherstep":
                    await Open(60, 40, 0); var ground = _player.Position.Y; var top = 0f; var after = 0; await Run(2, () => { after++; return new Intent { Jump = after is 1 or 20 or 40 }; }, () => { top = Math.Max(top, _player.Position.Y - ground); return false; }); Check($"two jumps reach {top:0.0} m, where one reaches 1.3; a third does nothing", top is > 2 and < 2.9f && _player.Lift < 0.1f); break;
                case "anchor_point":
                {
                    await Open(60, 40, 0); var spot = _player.Position; await Run(Beat, () => press); await Run(3, () => new Intent { Move = Vector3.Back }); var far = _player.Position.DistanceTo(spot); await Run(Beat, () => press); var near = _player.Position.DistanceTo(spot);
                    Check($"from {far:0.0} m away back to {near:0.0} m", far > 10 && near < 0.3f && _fight.GiftReadyIn > 25);
                    _fight.Advance(60); await Open(60, 40, 0); await Run(Beat, () => press); Below(_dungeon.Middle(0), 0); await Run(0.3f); var use = _gifts.Press(default); Check("refuses to pass the dungeon's door", use == GiftUse.None && Dungeon.Under(_player.Position) && _fight.AnchorSecondsLeft > 0); break;
                }
                case "blink":
                {
                    await Open(60, 40, 0); var from = _player.Position; await Run(Beat, () => press); Check($"crosses {_player.Position.DistanceTo(from):0.0} m of open field", _player.Position.DistanceTo(from) is > 7 and < 9);
                    // Everywhere in the dungeon and all round the town's wall, in every direction: never out of a room, never through.
                    var through = 0; var tries = 0; var moved = 0;
                    for (var room = 0; room < 5; room++)
                        for (var i = 0; i < 48; i++)
                        {
                            var way = Vector3.Back.Rotated(Vector3.Up, i * Mathf.Tau / 16); Below(_dungeon.Middle(room) + way.Rotated(Vector3.Up, 1.1f) * (i / 16 * 2.4f), 0); await Frame(); from = _player.Position; tries++;
                            if (!_player.Blink(way, 8, 1)) continue;
                            moved++; if (!_dungeon.Holds(_player.Position) || _player.Position.Y < from.Y - 1.5f) through++;
                        }
                    Surface(_world.On(60, 40), 0); Check($"{tries} blinks in the dungeon: {moved} moved, {through} ended outside a room", through == 0 && moved > 100);
                    through = moved = 0; var gates = 0;
                    for (var i = 0; i < 120; i++)
                    {
                        var way = Vector3.Back.Rotated(Vector3.Up, i * Mathf.Tau / 120); var town = new Vector3(Land.Town.X, 0, Land.Town.Y); var start = town - way * (Land.TownRadius + 3); Stand(_world.On(start.X, start.Z), 0); await Frame(); from = _player.Position;
                        // On foot first: where walking gets in, there is a gate.
                        var foot = from; for (var s = 0; s < 32; s++) foot = _player.WalkTest(foot, way * 0.25f);
                        Stand(from, 0); if (!_player.Blink(way, 8, 1)) continue; moved++;
                        float In(Vector3 p) => Land.TownRadius - (new Vector2(p.X, p.Z) - Land.Town).Length(); if (In(foot) > 3) gates++; if (In(_player.Position) > In(foot) + 0.6f) through++;
                    }
                    Check($"120 blinks at the town's wall: {moved} moved, {gates} through a gate, {through} further in than walking gets", through == 0 && gates < 30); break;
                }
                case "swap":
                {
                    var foe = await Beside(Kind.Bandit, 7, angry: false); var mine = _player.Position; var its = foe.Position; await Run(Beat, () => press); Check($"trades places with a bandit 7 m away: {_player.Position.DistanceTo(its):0.0} m and {foe.Position.DistanceTo(mine):0.0} m from each other's spot", _player.Position.DistanceTo(its) < 0.5f && foe.Position.DistanceTo(mine) < 0.5f);
                    GiftUse At(Vector3 me, Creature with, Vector3 there) { _fight.Advance(60); Stand(me, 0); with.MoveTo(there); with.Visible = true; var to = there - me; _camera.Yaw = Mathf.Atan2(to.X, to.Z); var was = with.Position; var use = _gifts.Press(default); if (with.Position != was && use == GiftUse.None) bad++; return use; }
                    var boar = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0); Check("won't bring a boar into the shrine's circle", At(_world.On(0, 6), boar, _world.On(0, 14)) == GiftUse.None);
                    var mage = _creatures.First(c => c.Kind == Kind.Battlemage); Check("won't move the Battlemage about the town", At(mage.Position + new Vector3(0, 0, -5), mage, mage.Position) == GiftUse.None);
                    Below(_dungeon.Middle(3), 0); await Frame(); var mimic = _dungeon.Mimic; Check("doesn't give a hidden mimic away", At(mimic.Position + new Vector3(-4, 0, 0), mimic, mimic.Position) == GiftUse.NoTarget && mimic.Hidden);
                    var inside = _dungeon.All.First(c => c.Kind == Kind.Bandit); Check("doesn't reach through a wall", At(_dungeon.Middle(1) + new Vector3(8.6f, 0, -5), inside, _dungeon.Middle(3) + new Vector3(-5.6f, 0, -5)) == GiftUse.NoTarget);
                    var u = At(_dungeon.Middle(1) + new Vector3(-3, 0, 0), inside, _dungeon.Middle(1) + new Vector3(3, 0, 0)); Check("works within a room of the dungeon", u == GiftUse.Swap && Dungeon.Under(inside.Position)); break;
                }
                case "lucky_break": await Beside(Kind.Boar, 3); Check("glances off now and then", await Run(240, until: () => stirred == def.Id, heal: true)); GD.Print($"     after {_blows.GetValueOrDefault(BlowOutcome.Hit)} hits"); break;
                case "rewind":
                {
                    await Open(60, 40, 0); await Run(2); var hp = _fight.Life.Hp; var spot = _player.Position; await Run(4, () => new Intent { Move = Vector3.Back }); _fight.Life.Hp *= 0.5; await Run(Beat, () => press); Check($"back to {_player.Position.DistanceTo(spot):0.0} m from where it was, HP {_fight.Life.Hp / hp:P0}", _player.Position.DistanceTo(spot) < 1 && _fight.Life.Hp > hp * 0.98);
                    _fight.Advance(60); await Open(60, 40, 0); await Run(2); Below(_dungeon.Middle(0), 0); await Run(1); var use = _gifts.Press(default); Check("refuses to pass the dungeon's door", use == GiftUse.None && Dungeon.Under(_player.Position)); break;
                }
                case "beast_friend":
                {
                    var boar = await Beside(Kind.Boar, 2.5f, angry: false); await Run(8); var calm = _creatures.Where(c => c.Kind == Kind.Boar).All(c => !c.Angry); Stand(boar.Position - boar.Facing * 1.6f, boar.Yaw); await Run(4, () => { _player.Yaw = Mathf.Atan2(boar.Position.X - _player.Position.X, boar.Position.Z - _player.Position.Z); return new Intent { Attack = true }; }, () => boar.Angry);
                    Check($"boars stay calm {calm}, until one is struck {boar.Angry}", calm && boar.Angry); await Open(60, 40, 0); await Beside(Kind.Raider, 5, angry: false); Check("raiders still come", await Run(4, until: () => _creatures.Any(c => c.Kind == Kind.Raider && c.Angry))); break;
                }
                case "gentle_hands":
                {
                    _fight.Life.Belongings!.Goods["boar_meat"] = 5; _fight.Life.Skills["animal_taming"] = new SkillState { Id = "animal_taming", LastUsedMinute = _fight.Life.ClockMinutes }; await Open(60, 40, 0);
                    var boar = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0); bool There() => Gap(boar) < 2.4f && boar.Calmly;
                    for (var tries = 0; tries < 6 && !There(); tries++) { boar.Forget(); _fight.Sneak(false); Stand(boar.Position - boar.Facing * 9, 0); await Run(1); await Run(Beat, () => new Intent { Sneak = true }); await Run(12, () => new Intent { Move = ((boar.Position - _player.Position) with { Y = 0 }).Normalized() * 0.5f }, () => There() || boar.Wary || boar.Angry); }
                    await Run(Beat, () => new Intent { Use = true });
                    var eats = _fight.Courting == boar.Foe; var took = 0f; await Run(61, () => { took += Beat; return new Intent(); }, () => _fight.Courting is null); Check($"a boar is a friend after {took:0} s: {eats}, and it grows by it ({_fight.Life.Birthright!.Points:0.#})", eats && took is > 28 and < 32 && _fight.IsFriend(boar.Foe) && _fight.Life.Birthright.Points > 0); break;
                }
                case "steady_hands":
                {
                    var foe = await Beside(Kind.Boar, 6); Arrow(); var landed = 0; var critical = 0; for (var i = 0; i < 40; i++) { _fight.Life.Hp = Full(); foe.Foe.Hp = foe.Foe.MaxHp; var shot = _fight.StartSwing(); if (shot is null) { _fight.Advance(1); continue; } _fight.Walked(1, 0.2); _fight.Advance(shot.Seconds + 0.01); if (_fight.ArrowLands(shot, foe.Foe) > 0) landed++; if (_fight.CriticalBlow) critical++; }
                    Check($"{critical} of {landed} arrows on the move hit critically", landed > 30 && critical >= 2); break;
                }
                case "thick_blood":
                {
                    var foe = await Beside(Kind.Boar, 3); var lost = 0.0; void Counts(Foe? on, string what, double much) { if (on is null) lost += much; } _fight.Harmed += Counts; _fight.Suffer("bleed", 10, by: foe.Foe); await Run(9, heal: true); _fight.Harmed -= Counts;
                    Check($"a bleed took {lost:0.0}, and its end counts: {_fight.Awakening.Done}", lost > 0 && _fight.Awakening.Done == 1); break;
                }
                case "iron_gut":
                {
                    await Open(60, 40, 0); _fight.Life.Belongings!.Goods["boar_meat"] = 1; OpenBag(); var meat = _bag!.Open.Find(o => o.Name == _content.Name("material", "boar_meat")); meat.On.EmitSignal(BaseButton.SignalName.Pressed); var may = _bag.Actions.TryGetValue("use", out var eat); eat?.EmitSignal(BaseButton.SignalName.Pressed); await Run(0.3f); CloseBag();
                    Check($"raw meat can be eaten from the bag: {_fight.Life.Meal?.What}", may && _fight.Life.Meal is not null && !_fight.Life.Belongings.Goods.ContainsKey("boar_meat")); break;
                }
                case "echo_hearing":
                {
                    var boar = await Beside(Kind.Boar, 9, angry: false); async System.Threading.Tasks.Task Walks(float yaw, float seconds) { var by = boar.Position; Stand(by - new Vector3(0, 0, 9), yaw); var t = 0f; await Run(seconds, () => { t += Beat; boar.MoveTo(by + new Vector3(Mathf.Sin(t * 2) * 2, 0, 0)); return new Intent(); }); boar.MoveTo(by); }
                    _fight.Advance(31); await Walks(Mathf.Pi, 2); Check($"a boar walks behind one's back: {Shows(SenseKind.Moves)} shown, {_fight.Awakening.Done} counted", Shows(SenseKind.Moves) && _fight.Awakening.Done == 0); await Walks(0, 0.6f); Check($"and is found by looking around: {_fight.Awakening.Done}", _fight.Awakening.Done == 1); break;
                }
                case "old_soul":
                {
                    Remember(_fight.Life); await Open(60, 40, 0); await Run(1.2f); Check($"{_hud.Hints.Count} skills are shown: {string.Join(", ", _hud.Hints)}", _hud.Hints.Count == 6 && Ui.Spilling(_hud).Count == 0); break;
                }
                case "danger_sense":
                {
                    Descend(); var mimic = _dungeon.Mimic; Stand(mimic.Position + new Vector3(-2.2f, 0, 0), Mathf.Pi / 2); mimic.Wake(); var warned = 0f; await Run(9, () => { warned += Beat; return new Intent { Move = warned > 1.2f ? Vector3.Left : Vector3.Zero }; }, () => _fight.Awakening.Done > 0, heal: true);
                    Check($"a Mimic's first blow comes after {warned:0.0} s and misses who steps away", _fight.Awakening.Done == 1 && warned >= _content.Config.Spec.Stealth.DangerSenseSignSeconds - 0.1); break;
                }
                case "appraisers_eye":
                {
                    await Open(60, 40, 0); var goods = _fight.Life.Belongings!.Goods; goods["iron"] = 2; goods["beast_hide"] = 1; OpenBag(); foreach (var id in new[] { "beast_hide", "iron", "iron" }) { var thing = _bag!.Open.Find(o => o.Name == _content.Name("material", id)).On; thing.GrabFocus(); thing.EmitSignal(BaseButton.SignalName.Pressed); } var says = string.Join(" ", _bag!.FindChildren("*", "Label", true, false).Cast<Label>().Select(l => l.Text)); CloseBag();
                    Check($"two things looked at: {_fight.Awakening.Done}; {Things.Worth(_content, null, "iron")}", _fight.Awakening.Done == 2 && says.Contains(Things.Worth(_content, null, "iron")!)); break;
                }
                case "treasure_nose":
                {
                    var spot = _growing.All.First(s => _growing.Here(s) && !Dungeon.Under(s.At) && _content.Materials[s.Material].Grade is "rare" or "epic"); foreach (var c in _creatures) c.Forget(); Stand(spot.At + new Vector3(10, 0, 0), 0); await Run(0.3f); var shines = Shows(SenseKind.Glint); Stand(spot.At + new Vector3(1.2f, 0, 0), -Mathf.Pi / 2); await Run(0.2f); await Run(20, () => new Intent { Use = _fight.Gathering is null, Using = true }, () => _fight.Awakening.Done > 0, heal: true);
                    Check($"{spot.Material} glints from 10 m {shines}, and taking it counts {_fight.Awakening.Done}", shines && _fight.Awakening.Done == 1); break;
                }
                case "second_chance":
                {
                    await Open(60, 40, 0); var asked = 0; var plainly = _content.People.Manners.Single(m => m.Id == "plain"); foreach (var (who, request) in _content.People.ById.Values.Where(p => !p.Child).SelectMany(p => _content.People.Requests.Select(r => (p, r)))) { if (stirred != "") break; asked++; _fight.Life.PlayMinutes += _content.Config.Spec.Time.InGameDayRealMinutes; _fight.Ask(who, request, plainly); }
                    await Run(0.1f); Check($"a no turns into a yes at the {asked}th asking", stirred == def.Id && _fight.Awakening.Done == 1); break;
                }
                case "crossroads":
                {
                    var q = Branch(_fight.Life); await Decide(q); await Run(0.1f); Check($"both ways are shown: {string.Join(" / ", Lines())}", Lines().Count(l => l.Contains("standing with")) == 2 && Ui.Spilling(_talk!).Count == 0); _talk!.Choices["end.tell"].EmitSignal(BaseButton.SignalName.Pressed); CloseTalk(); await Run(0.1f);
                    OpenQuests(QuestScreen.Shows.Held); Check($"a choice it showed counts: {_fight.Awakening.Done}, and stays made", _fight.Awakening.Done == 1 && !_quests!.Choices.ContainsKey(q.Id)); CloseQuests(); break;
                }
                case "silver_tongue":
                {
                    var l = _fight.Life; var like = Merchant.Gear(_content)[0]; var ruler = Reputation.RulerHere(l); int Asks(double at) { l.Standings[ruler].Now = at; return Merchant.Asks(l, like); } var (trusted, wary) = (Asks(30), Asks(0));
                    var posy = _folk.All.First(p => p.Def.Id == "posy_millard").Def; Check($"a wary town asks {wary} coin and a trusting one {trusted}; {posy.Id} thinks {People.Regard(l, posy)} of a stranger", wary == trusted && People.Regard(l, posy) == 3); break;
                }
                case "familiar_face":
                {
                    var liked = _content.Factions.Factions[0].Id; var other = _content.Factions.Factions[1].Id; _soul.Legacy[liked] = 5; var again = Holding(def.Id); foreach (var s in again.Standings.Values) s.Now = 0; again.BelongTo(_soul); BeginLife(again); await Run(0.3f); _soul.Legacy.Remove(liked);
                    Check($"{liked} remembers the soul and stands at {Reputation.TierOf(again, liked)}, {other} at {Reputation.TierOf(again, other)}", (Reputation.TierOf(again, liked), Reputation.TierOf(again, other)) == (Tier.Trusted, Tier.Wary)); break;
                }
                case "steady_forge" or "masterwork_spark":
                {
                    await Open(60, 40, 0); Teach(_fight.Life, ["smithing"]); var forge = def.Id == "steady_forge"; if (!forge) _fight.Life.Skills["smithing"].Level = 9; var l = _fight.Life; var works = _content.Recipes.Values.Where(r => r.Craft == "smithing" && r.Luck && Crafting.Knows(l, r) && !Crafting.TooHard(l, r)).ToList();
                    var work = forge ? works.First(r => Crafting.Risky(l, r)) : works.MaxBy(r => _fight.Gifts.Chances(r).Where(w => w.Quality == GiftPowers.Masterwork).Sum(w => w.Chance))!; var made = 0;
                    while (made < 200 && stirred == "") { made++; foreach (var (id, count) in work.Takes) l.Belongings!.Goods[id] = count; _fight.StartWork(work.Id, 1); for (var i = 0; i < 4000 && _fight.Work is not null; i++) _fight.Advance(1); }
                    Check(forge ? $"the {made}th piece is ruined, and all of it is still there" : $"the {made}th piece is a masterwork: {_fight.Awakening.Done}", stirred == def.Id && (forge ? work.Takes.All(t => l.Belongings!.Goods.GetValueOrDefault(t.Id) == t.Count) : _fight.Awakening.Done == 1)); break;
                }
                case "living_workshop":
                {
                    await Open(60, 40, 0); var l = _fight.Life; var blade = new Gear { Kind = "sword", Material = "iron", By = Maker.Self }; l.Belongings!.Bag.Add(blade); _fight.Gifts.Made(blade); l.PlayMinutes += 3 * _content.Config.Spec.Time.InGameDayRealMinutes; await Run(1.2f); OpenBag();
                    var plain = Things.Name(_content, blade); _bag!.Open.Last(o => o.Name == plain).On.EmitSignal(BaseButton.SignalName.Pressed); var may = _bag.Actions.ContainsKey("name"); if (may) { _bag.Actions["name"].EmitSignal(BaseButton.SignalName.Pressed); _bag.Naming!.Text = "Dawn's Edge"; _bag.Actions["ok"].EmitSignal(BaseButton.SignalName.Pressed); } await Frame(); await Frame();
                    Check($"a sword carried for three days is level {_fight.Gifts.Known(blade).Level} and can be named: {string.Join(", ", _bag.Open.Select(o => o.Name).Take(5))}", may && _fight.Gifts.Known(blade) == (1, "Dawn's Edge") && _bag.Open.Any(o => o.Name == "Dawn's Edge") && Ui.Spilling(_bag).Count == 0); CloseBag(); break;
                }
                case "slow_hourglass":
                    await Open(60, 40, 0); var ward = LiveSeconds(); Check($"a battle cry lasts {ward:0.0} s", Math.Abs(ward - 1.3 * _content.Config.Assumed.LiveCombat.BattleCryLastsSeconds) < 0.01); break;
                case "hundred_hands":
                {
                    _fight.Life.Skills["power_strike"] = new SkillState { Id = "power_strike", LastUsedMinute = _fight.Life.ClockMinutes }; var foe = await Beside(Kind.Boar, 2); _fight.Engage(foe.Foe); _fight.FillWill(); _repeats.Clear(); var slot = _fight.SkillBar.ToList().IndexOf("power_strike") + 1;
                    await Run(Beat, () => press); var left = _fight.HandsSecondsLeft; await Run(0.1f, () => new Intent { Skill = slot }); await Run(1.5f, heal: true); Check($"for {left:0.0} s, and the strike landed again for {_repeats.Sum():0.0}", left > 5 && _repeats.Count == 1); break;
                }
                case "loaded_dice":
                {
                    await Run(Beat, () => press); var hit = _fight.DiceFor; await Run(0.2f); await Run(Beat, () => press); var drop = _fight.DiceFor; Check($"the key goes from a {hit} to a {drop}", (hit, drop) == (LuckFor.Hit, LuckFor.Drop));
                    var foe = await Beside(Kind.Boar, 1.5f); foe.Foe.Hp = 1; await Run(12, () => new Intent { Attack = true }, until: () => stirred == def.Id, heal: true); Check($"the boar left its hide: {_fight.Life.Belongings?.Goods.GetValueOrDefault("beast_hide")}", stirred == def.Id && _fight.DiceFor == LuckFor.Nothing && _fight.Life.Belongings?.Goods.GetValueOrDefault("beast_hide") == 1); break;
                }
                case "mote_sight":
                {
                    var foe = await Weaver(9); Check($"magic shows without any skill, and the land's: {_hud.AetherSays}", Shows(SenseKind.Magic) && _hud.AetherSays != ""); var seen = await Run(20, until: () => _fight.Awakening.Done >= 1, heal: true); Check($"a {foe.Kind.Id} was seen weaving: {_fight.Awakening.Done} of {_fight.Awakening.Needed}", seen); break;
                }
                case "thrifty_weave":
                {
                    Knows("ember_bolt"); var usual = _content.Skills["ember_bolt"].Weave!.Cost; Check($"an Ember Bolt costs {_fight.MoteCost("ember_bolt")} motes in place of {usual}", _fight.MoteCost("ember_bolt") == usual - 1); await Open(60, 40, 0); var had = _fight.Life.Motes = _fight.MaxMotes; await Casts("ember_bolt"); Check($"and that is what it takes: {had - _fight.Life.Motes:0.0}", had - _fight.Life.Motes is > 3 and < 4.01); break;
                }
                case "leyline_child":
                    await Open(60, 40, 0); Stand(_world.Shrines[0] + new Vector3(1, 0, 3), 0); await Run(0.2f); var on = (_fight.OnLeyline, _fight.Flow); await Open(60, 40, 0); await Run(0.2f); Check($"{on.Flow:0.0} motes a second on a leyline, {_fight.Flow:0.0} away from it", on.OnLeyline && !_fight.OnLeyline && Math.Abs(on.Flow - 2 * _fight.Flow) < 1e-6);
                    if (_world.Wide is { } wide) { var (hx, hz) = wide.There(_player.Position.X, _player.Position.Z); var lines = _fight.Gifts.Leylines(wide.Earth, hx, hz); var inLand = wide.Earth.World.Leylines.Count(l => l.Land == wide.Earth.LandAt(hx, hz)); Check($"the map shows the {lines.Count} leylines of this land", lines.Count > 0 && lines.Count == inLand); } break;
                case "backlash_ward":
                {
                    Knows("ember_bolt"); _fight.Life.Belongings!.Suit = new Gear { Kind = "plate", Material = "iron", Condition = 1 }; await Open(60, 40, 0); var hurt = 0; _fight.Backlashed += _ => hurt++; for (var i = 0; i < 40 && stirred == ""; i++) { _fight.Life.Motes = _fight.MaxMotes; await Casts("ember_bolt"); } Check("a cast in plate came to nothing, and nothing struck back", stirred == def.Id && hurt == 0); break;
                }
                case "spell_thief":
                {
                    Knows("ember_bolt"); var foe = await Weaver(8); await Run(30, until: () => _fight.StolenSpell is not null, heal: true); await Run(0.1f, heal: true); var says = _hud.GiftKey; Check($"a spell hit, and the key says \"{says}\"", stirred == def.Id && says.Contains(_content.Name("skill", "ember_bolt")));
                    var whole = foe.Foe.Hp; await Run(3, () => _fight.NextGift(null) == GiftUse.GiveBack ? press : new Intent(), until: () => _fight.Casting, heal: true); await Run(4, until: () => foe.Foe.Hp < whole, heal: true); Check($"the bolt went back and took {whole - foe.Foe.Hp:0.0} health, and it is gone: \"{_hud.GiftKey}\"", foe.Foe.Hp < whole && _fight.CastsOf("ember_bolt") == 0); break;
                }
                case "hollow_core":
                {
                    Knows("ember_bolt"); await Open(60, 40, 0); await Run(0.2f); await Casts("ember_bolt"); await Run(2); var there = _fight.Life.Motes; Stand(_world.On(75, 40), 0); await Run(0.2f); var fresh = _fight.Life.Motes; Stand(_world.On(60, 40), 0); await Run(0.2f);
                    Check($"{there:0} motes where it wove, {fresh:0} 15 m further, {_fight.Life.Motes:0} back there, of a Core of {_fight.MaxMotes:0}", fresh - there > 4.5 && Math.Abs(_fight.Life.Motes - there) < 1e-6); break;
                }
                case "brewers_instinct":
                    await Open(60, 40, 0); foreach (var id in new[] { "healing_draught", "swiftness" }) await Brews(id); var drink = _content.Materials["swiftness"].Use!; Check($"two kinds are brewed: {_fight.Awakening.Done} of {_fight.Awakening.Needed}, and swiftness lasts {_fight.UseOf("swiftness")!.Lasts:0} s and not {drink.Lasts:0}", _fight.Awakening.Done == 2 && Math.Abs(_fight.UseOf("swiftness")!.Lasts - 1.25 * drink.Lasts) < 1e-6); break;
                case "green_thumb":
                {
                    if (await Garden() is not { } bed) break; var beds = _content.Settlements.Buildings.First(b => b.Id == "garden").Gives!; Passes(beds.Days / 2); var ripe = _fight.Ripe(bed); var had = Bags("sunwort"); var use = _fight.Harvest(bed); await Run(0.2f);
                    Check($"{ripe} beds are ripe after half the time and give {Bags("sunwort") - had}: {use}, {_fight.Awakening.Done} of {_fight.Awakening.Needed}", ripe == 2 && Bags("sunwort") - had == 2 * (beds.Each + 1) && _fight.Awakening.Done == 2 * (beds.Each + 1) && stirred == def.Id && _fight.HasVita("sunwort") == 0); break;
                }
                case "hearthkeeper":
                    if (!await Camps()) break; await Run(70, until: () => stirred != ""); Check($"rest is {_fight.RestTimes} times as fast by the fire, and a minute there is a day of {_fight.Awakening.Done} of {_fight.Awakening.Needed}", _fight.RestTimes == 3 && stirred == def.Id && _fight.Awakening.Done == 1);
                    OpenSkills(); Check($"the page says how: {_skills!.Birth}", _skills.Birth.Contains(_content.Text("birthright", def.Id, "deed")) && Ui.Spilling(_skills).Count == 0); _skills.Close(); break;
                default: Check("has no trial", false); break;
            }
        }
        int Bags(string id) => _fight.Life.Belongings!.Goods.GetValueOrDefault(id);
        void Passes(double days) { for (var t = days * SoulQuests.DayMinutes(_content) * 60 + 5; t > 0; t -= 5) _fight.Advance(5); }
        async System.Threading.Tasks.Task Brews(string id) { var r = _content.Recipes[id]; _fight.Life.Belongings!.Goods.Clear(); for (var i = 0; i < 30 && Bags(id) == 0; i++) { foreach (var (what, count) in r.Takes) _fight.Life.Belongings!.Goods[what] = count; _fight.StartWork(id); _fight.Advance(r.Minutes * 60 + 1); await Run(0.1f); } }
        async System.Threading.Tasks.Task<bool> Camps()
        {
            await Open(60, 40, 0); await Run(0.2f); if (!_fight.CanBuild) { GD.Print("     homes need the world of a seed"); return false; }
            _fight.Life.Belongings!.Goods["oak"] = 2; var use = _fight.Pitch(_fight.HereAt!.Value, 0); _buildAt = _player.Position; await Run(6, until: () => _fight.Camp is not null); Check($"a camp stands: {use}", _fight.Camp is not null); return _fight.Camp is not null;
        }
        async System.Threading.Tasks.Task<Building?> Garden()
        {
            await Open(60, 40, 0); if (!_fight.CanBuild) { GD.Print("     homes need the world of a seed"); return null; }
            var own = _fight.Life.Belongings!; foreach (var (id, n) in new[] { ("claim_stone", 1), ("oak", 20), ("fieldstone", 30), ("sunwort", 2) }) own.Goods[id] = n; own.Coin = 100;
            var at = Enumerable.Range(0, 2601).Select(i => new Vector2(-1000 + i % 51 * 40, -800 + i / 51 * 40)).Where(p => Ground.Claim(new(p.X, p.Y)) == NoGround.None).MinBy(p => p.Length()); await Open(at.X, at.Y, 0); await Run(0.3f);
            var claim = _fight.PlantStone(at.Plain()); if (_fight.SetSite("garden", at.Plain() + new System.Numerics.Vector2(8, 0), 0) is not { } site) { Check($"a claim: {claim}", false); return null; }
            _fight.Raise(site); for (var i = 0; i < 60 && _fight.Home!.Buildings.Count == 0; i++) _fight.Advance(5); _fight.PayUpkeep(6); var bed = _fight.Home!.Buildings.FirstOrDefault(); if (bed is not null) _fight.Plant(bed, "sunwort", 2); Check($"a garden at {at} with {bed?.Beds.Count} beds", bed?.Beds.Count == 2); return bed;
        }
        void Knows(string spell) { _fight.Life.Skills[spell] = new SkillState { Id = spell, LastUsedMinute = _fight.Life.ClockMinutes }; }
        bool Shows(SenseKind kind) => _sensed.Any(x => x.Kind == kind);
        async System.Threading.Tasks.Task Casts(string spell) { var at = _fight.SkillBar.ToList().IndexOf(spell) + 1; await Run(1, () => new Intent { Skill = at }, until: () => _fight.Casting); await Run(3, until: () => !_fight.Casting); await Run(0.1f); }
        async System.Threading.Tasks.Task<Creature> Weaver(float gap)
        {
            await Open(60, 40, 0); _fight.Life.Motes = _fight.MaxMotes; var kind = Kind.Of("spark_elemental"); var foe = Spawn(kind, _world.On(60, 40 + gap), Mathf.Pi, of: new WorldGroup(1, kind.Id, 5, 1, "", "", 0, 0)); await Run(0.3f); foe.Provoke(); await Run(0.1f); return foe;
        }
        // Awake: what needs a body in the world. The rest is in the tests of the rules.
        async System.Threading.Tasks.Task<bool> Awake(string id, bool already = true)
        {
            if (only is not null && !only.Contains(id)) return false; CloseFallen(); _soul.LastBirthright = null; var life = Holding(id); life.Birthright!.Points = 1000; life.Birthright.Level = 10; life.GiftRecord.Awakened = already; if (!already) life.GiftRecord.Done = 1000;
            BeginLife(life); _blows.Clear(); await Run(0.2f); return true;
        }
        if (await Awake("momentum", already: false))
        {
            await Run(12);
            Check($"awakens once everything is done: {_hud.Unlocked}", _fight.GiftAwake && _hud.Unlocked.Contains(_content.Text("birthright", "momentum", "awakened"))); OpenSkills(); Check($"and the page says so: {_skills!.Birth}", _skills.Birth.Contains("awakened")); _skills.Close();
            BeginLife(Holding("momentum")); await Run(0.1f); OpenSkills(); Check($"before that: {_skills!.Birth}", _skills.Birth.Contains("0 of 10") && Ui.Spilling(_skills).Count == 0); _skills.Close();
        }
        if (await Awake("hearthkeeper") && await Camps())
        {
            await Run(1); var there = _player.Position; var near = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0); void Puts(Vector3 at) { near.Reset(); near.MoveTo(at + new Vector3(0, 0, 4)); near.Forget(); }
            Puts(there); await Run(12, until: () => near.Angry); Check($"by its own fire a boar 4 m away doesn't find it: hidden {_fight.HiddenAtHome}", !near.Angry && _fight.HiddenAtHome);
            var off = there + new Vector3(25, 0, 0); await Open(off.X, off.Z, 0); Puts(_player.Position); await Run(12, until: () => near.Angry); Check("away from it one does", near.Angry); await Run(1); Stand(there, 0); await Run(0.2f); Check($"and then the fire hides nobody: {_fight.HiddenAtHome}", !_fight.HiddenAtHome); near.Forget();
        }
        if (await Awake("green_thumb") && await Garden() is { } grown)
        {
            Passes(1.5); _fight.Harvest(grown); await Run(0.2f); OpenBag(); var herb = _bag!.Open.Find(o => o.Name.StartsWith(_content.Name("material", "sunwort"))); herb.On.EmitSignal(BaseButton.SignalName.Pressed); await Frame(); Check($"what it grew carries Vita: {_fight.HasVita("sunwort")}, \"{_bag.What}\"", _fight.HasVita("sunwort") == Bags("sunwort") && _bag.What.Contains("Vita") && Ui.Spilling(_bag).Count == 0); CloseBag();
        }
        if (await Awake("brewers_instinct"))
        {
            var table = _stations.All.First(x => x.Id == Crafting.BrewingTable); var front = table.At + table.Look.GlobalBasis.Z.Normalized() * 1.6f; await Open(front.X, front.Z, Mathf.Atan2(table.At.X - front.X, table.At.Z - front.Z)); foreach (var (id, n) in new[] { ("sunwort", 1), ("swiftgrass", 1), ("shard", 2) }) _fight.Life.Belongings!.Goods[id] = n;
            OpenCraft(table); await Frame(); _craft!.Open.Find(o => o.What.Id == "healing_draught").On.EmitSignal(BaseButton.SignalName.Pressed); await Frame(); var with = _craft.Actions.GetValueOrDefault("with"); with?.EmitSignal(BaseButton.SignalName.Pressed); await Frame(); var mix = Crafting.Mix(_content, "healing_draught", "swiftness")!; var both = _craft.Open.Find(o => o.What.Id == mix.Id).On;
            both?.EmitSignal(BaseButton.SignalName.Pressed); await Frame(); Check($"it can brew two as one: {_fight.CanMake(mix)}", with is not null && both is not null && _fight.CanMake(mix) is WorkUse.Ready); CloseCraft();
        }
        if (only is null || only.Contains("page"))
        {
            // Everything there is on that page at once: nothing lies on anything else, and whatever is looked at scrolls into view.
            var full = Holding("momentum"); Teach(full, [.. _content.Skills.Values.Where(k => k.Tier == "basic").Select(k => k.Id).Order().Take(40), "power_strike"]); full.Skills["power_strike"].Level = 10; full.Growth.Finishers["power_strike"] = 3; full.Counters[LiveCounters.Offered("executioner")] = 1; BeginLife(full); await Run(0.1f);
            foreach (var (across, down, upright) in new[] { (1280, 720, false), (660, 1173, true) })
            {
                var window = GetWindow(); var was = (window.ContentScaleSize, window.Size); window.Size = new(across, down); window.ContentScaleSize = new(across, down); OpenSkills(); if (upright) _skills!.MakeUpright(); await Run(0.2f);
                var page = _skills!; var screen = GetViewport().GetVisibleRect(); var fixedOnes = new[] { page.Card, page.Back, page.Rest, page.Hides }.Where(c => c.Visible).ToArray(); var lost = new List<string>();
                var found = new HashSet<string>(); var news = page.Fixed.Values.Count(b => b.GetChildren().OfType<Label>().Any(l => l.Text == "●"));
                for (var tab = 0; tab < 6; tab++)
                {
                    foreach (var (id, b) in page.Open.ToList()) { found.Add(id); b.GrabFocus(); await Run(0.05f); if (!page.Scroll.GetGlobalRect().Grow(1).Encloses(b.GetGlobalRect()) && !_fight.SkillBar.Contains(id)) lost.Add(id); if (!screen.Grow(1).Encloses(page.Card.GetGlobalRect())) lost.Add($"the words about {id}"); }
                    if (Ui.Spilling(page).Count > 0) lost.Add($"words that spill on tab {SkillsScreen.Tab}"); page.Turn(1); await Run(0.05f);
                }
                Check($"the tabs carried {news} dots, and none once all was looked at", (news > 0 || upright) && !page.FindChildren("*", "Label", true, false).Cast<Label>().Any(l => l.Text == "●"));
                Check($"all {found.Count} skills stand on a tab", _fight.Life.Skills.Keys.All(found.Contains));
                fixedOnes = [.. fixedOnes, .. page.Fixed.Values, .. _fight.SkillBar.Select(id => page.Open[id])];
                var over = fixedOnes.SelectMany((x, i) => fixedOnes.Skip(i + 1).Append(page.Scroll).Where(y => x.GetGlobalRect().Intersects(y.GetGlobalRect()))).Count();
                Check($"with {found.Count} skills{(upright ? ", upright" : "")}, everything can be reached and nothing lies on anything else: {over} {string.Join(", ", lost)}", over == 0 && lost.Count == 0 && found.Any(k => k.StartsWith("grow:")) && fixedOnes.All(c => screen.Grow(1).Encloses(c.GetGlobalRect())) && Ui.Spilling(page).Count == 0);
                if (pages is not null)
                {
                    page.Scroll.ScrollVertical = 0; Directory.CreateDirectory(pages); RenderingServer.RenderLoopEnabled = true; for (var i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    GetViewport().GetTexture().GetImage().SavePng(Path.Combine(pages, upright ? "skills-upright.png" : "skills-wide.png")); RenderingServer.RenderLoopEnabled = false;
                }
                page.Close(); (window.ContentScaleSize, window.Size) = was;
            }
        }
        if (await Awake("featherstep"))
        {
            await Open(60, 40, 0); var hp = _fight.Life.Hp; _player.Carry(_player.Position + Vector3.Up * 12); var time = 0f; var from = _player.Position; await Run(9, () => { time += Beat; return new Intent { Holds = true, Move = Vector3.Back }; }, () => _player.Grounded); var way = ((_player.Position - from) with { Y = 0 }).Length(); var down = from.Y - _player.Position.Y;
            Check($"glides {way:0} m far and {down:0.0} m down in {time:0.0} s, unhurt", down / time is > 2.7f and < 3.3f && way > 12 && _fight.Life.Hp >= hp); await Open(60, 40, 0); _player.Carry(_player.Position + Vector3.Up * 12); await Run(3, until: () => _player.Grounded); Check($"without the key it falls: {_fight.Life.Hp / Full():P0}", _fight.Life.Hp < Full());
        }
        if (await Awake("fleetfoot"))
        {
            var best = 0f; for (var i = 0; i < 12; i++)
            {
                var off = Vector3.Back.Rotated(Vector3.Up, i * Mathf.Tau / 12); var town = new Vector3(Land.Town.X, 0, Land.Town.Y); var by = town + off * (Land.TownRadius + 4); Stand(_world.On(by.X, by.Z), 0); await Frame(); for (var s = 0; s < 40; s++) by = _player.WalkTest(s == 0 ? _player.Position : by, -off * 0.15f); _player.Place(by, 0);
                var n = 0; var held = 0f; Vector3 Along() => ((_player.Position - town) with { Y = 0 }).Normalized().Rotated(Vector3.Up, Mathf.Pi / 2) - ((_player.Position - town) with { Y = 0 }).Normalized() * 0.25f;
                await Run(2.6f, () => { n++; if (_player.OnWall) held += Beat; return new Intent { Move = Along(), Sprint = true, Jump = n == 12, Holds = n >= 12 }; }); best = Math.Max(best, held);
            }
            Check($"runs along the town's wall for {best:0.00} s", best is > 1.3f and < 1.6f);
        }
        if (await Awake("cats_fall"))
        {
            var boar = await Beside(Kind.Boar, 3, angry: false); var was = boar.Foe.Hp; _player.Carry(_player.Position + Vector3.Up * 8); await Run(3, until: () => _player.Grounded); Check($"the boar beside the landing loses {was - boar.Foe.Hp:0} HP and is angry {boar.Angry || !boar.Foe.Alive}", boar.Foe.Hp < was - 5);
        }
        if (await Awake("stubborn_heart"))
        {
            const string drink = "swiftness"; _fight.Life.Belongings!.Goods[drink] = 2; await Beside(Kind.Boar, 3); _fight.Life.Hp = 1; await Run(20, until: () => _fallen is not null); while (_fight.AtHand != drink) _fight.NextAtHand(); for (var i = 0; i < 2; i++) { await Run(Beat, () => new Intent { Take = true }); await Run(1); }
            var spot = _player.Position; await Run(4, () => new Intent { Move = Vector3.Forward }); Check($"fallen, it still drinks one thing ({_fight.Life.Belongings.Goods.GetValueOrDefault(drink)} left) and crawls {_player.Position.DistanceTo(spot):0.0} m in 4 s", _fight.Life.Belongings.Goods.GetValueOrDefault(drink) == 1 && _player.Position.DistanceTo(spot) is > 3.3f and < 5 && _fight.Fallen);
        }
        if (await Awake("blink")) { await Open(60, 40, 0); var from = _player.Position; await Run(Beat, () => new Intent { Gift = true }); await Run(0.3f); var first = _player.Position.DistanceTo(from); await Run(Beat, () => new Intent { Gift = true }); Check($"blinks twice: {first:0.0} m, then {_player.Position.DistanceTo(from):0.0} m", first > 7 && _player.Position.DistanceTo(from) > 14 && _gifts.Press(default) == GiftUse.NotReady); }
        if (await Awake("old_soul"))
        {
            Remember(_fight.Life); _fight.Life.Current["fire"] = 60; await Run(0.2f); OpenSkills(); var asks = _skills!.Open.Keys.Where(k => k.StartsWith(SkillsScreen.Question)).ToList(); Check($"asks the Chronicle about {string.Join(", ", asks)}", asks.Count == 6 && Ui.Spilling(_skills).Count == 0);
            if (asks.Count > 0) { _skills.Open[asks[0]].EmitSignal(BaseButton.SignalName.Pressed); for (var i = 0; i < 2; i++) _skills.Rest.EmitSignal(BaseButton.SignalName.Pressed); await Run(0.1f); Check($"it answers: {_skills.Answer}", _fight.Gifts.Told == asks[0][SkillsScreen.Question.Length..] && _skills.Answer != "" && !_skills.Open.Keys.Any(k => k.StartsWith(SkillsScreen.Question)) && Ui.Spilling(_skills).Count == 0); } _skills.Close();
        }
        if (only?.Contains("crossroads") == true && await Awake("crossroads"))
        {
            var q = Branch(_fight.Life); await Decide(q); _talk!.Choices["end.tell"].EmitSignal(BaseButton.SignalName.Pressed); CloseTalk(); await Run(0.1f); OpenQuests(QuestScreen.Shows.Held); void Picks(string what) { if (_quests!.Choices.GetValueOrDefault(what) is { } b) b.EmitSignal(BaseButton.SignalName.Pressed); else Check($"{what} is there, not only {string.Join(", ", _quests.Choices.Keys)}", false); }
            if (!_quests!.Choices.ContainsKey("undo")) Picks(q.Id); Picks("undo"); Picks("undo"); CloseQuests(); Check($"takes the choice back, and stands at the branch again: {Quests.Choosing(_fight.Life, q)}", Quests.Choosing(_fight.Life, q)); await Decide(q); Check("and may choose anew", _talk!.Choices.ContainsKey("end.hide")); CloseTalk();
        }
        if (await Awake("silver_tongue"))
        {
            var bandit = await Beside(Kind.Bandit, 6); foreach (var c in _creatures) if (c != bandit && c.Room < 0 && c.Position.DistanceTo(bandit.Position) < 60) c.MoveTo(c.Position + new Vector3(160, 0, 0)); _fight.Life.LifeLevel = Math.Max(_fight.Life.LifeLevel, bandit.Foe.Level); _fight.Engage(bandit.Foe); bandit.Foe.NextAttack = _fight.Time + 30; await Run(1, until: () => _hud.Offered?.Contains('%') == true);
            Check($"offers to talk: {_hud.Offered}", _hud.Offered?.Contains('%') == true); await Run(0.1f, () => new Intent { Use = true, Using = true }); await Run(3, until: () => _fight.TalksTo is null); Check($"has talked, and the one of the day is spent: it {(bandit.Foe.GaveUp ? "listened" : "didn't listen")}", _fight.TalksTo is null && _fight.Gifts.UsesLeft == 0 && _fight.TalksDown(bandit.Foe, 5) is null);
        }
        if (await Awake("beast_friend")) { await Open(60, 40, 0); await Run(3); Check($"{_beasts.Count} beast walks along: {string.Join(", ", _beasts.Select(b => b.Beast).OfType<TamedBeast>().Select(b => b.Kind))}", _beasts.Count == 1); }
        if (await Awake("grudgebearer")) { await Beside(Kind.Boar, 3); await Run(20, until: () => _blows.GetValueOrDefault(BlowOutcome.Hit) > 0, heal: true); await Run(0.1f, () => new Intent { Gift = true }); await Run(0.2f); Check($"the way to the grudge: {_hud.Way}", _hud.Way.Contains("grudge")); }
        GD.Print(bad == 0 ? "Every birthright works." : $"{bad} went wrong."); Closing.Quit(GetTree(), bad == 0 ? 0 : 1);
    }

    private async void TakeBirthShots()
    {
        Directory.CreateDirectory(_birthShots!);
        async System.Threading.Tasks.Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async System.Threading.Tasks.Task Save(string name) { RenderingServer.RenderLoopEnabled = true; await Frames(3); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_birthShots!, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false; }
        async System.Threading.Tasks.Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds && until?.Invoke() != true; t += 1 / 30f) { Tick(1 / 30f, want?.Invoke() ?? new Intent()); await Frames(1); } }
        async System.Threading.Tasks.Task Armed() { await Run(1.2f); TakeAny(); await Run(0.1f); }
        RenderingServer.RenderLoopEnabled = false; await Frames(5);
        var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        if (only is null)
        {
            await Run(2); await Save("1-question"); _first!.Choices[0].EmitSignal(BaseButton.SignalName.Pressed); await Run(1); _first.Choices[1].EmitSignal(BaseButton.SignalName.Pressed); await Run(1); await Save("2-last-question");
            _first.Choices[2].EmitSignal(BaseButton.SignalName.Pressed); await Run(1); await Save("3-race"); _first.Choices[0].EmitSignal(BaseButton.SignalName.Pressed); await Run(1); await Save("4-birthrights");
            _first.Choices[1].EmitSignal(BaseButton.SignalName.Pressed); await Run(0.5f); await Save("5-picked"); _first.Begin!.EmitSignal(BaseButton.SignalName.Pressed); await Armed(); await Run(1.5f); await Save("6-first-life");
        }
        else { _first!.QueueFree(); _first = null; GetViewport().Disable3D = false; }
        if (only is null || only.Contains("longest"))   // both birth screens with the longest texts they can hold
        {
            BirthrightCards.Instead = new BirthrightDeal(BirthrightCards.Longest(_content).Take(3).ToList(), _content.Birthrights.Values.Where(b => b.Playable).Select(b => (b.Group, 0.1)).Distinct().ToList());
            EnterFirstBirth(); await Run(1); foreach (var _ in _content.SoulQuestions) { _first!.Choices[0].EmitSignal(BaseButton.SignalName.Pressed); await Run(0.7f); } await Save("longest-races"); _first!.Choices[0].EmitSignal(BaseButton.SignalName.Pressed); await Run(0.7f); await Save("longest-first-birth"); _first.QueueFree(); _first = null;
            BeginLife(Holding(null)); EnterDrift(); int Told(RaceDef r) { var (traits, notes) = Body.Tell(_content, r); return traits.Length + notes.Length; } var wordy = _content.Config.Assumed.Slice.Races.MaxBy(id => Told(_content.Races[id]));
            for (var tries = 0; tries < 400; tries++) { _drift!.BeReborn(); if (_drift.Reborn!.Race.Id == wordy) break; _drift.QueueFree(); AddChild(_drift = new DriftScreen()); _drift.Setup(_content, new SoulInTheDrift(_content, _soul, _fight.Life, "boar"), _chance, () => _world.Sky.Part); }
            await Run(6.5f); await Save("longest-rebirth"); _drift!.QueueFree(); _drift = null; GetViewport().Disable3D = false; BirthrightCards.Instead = null;
        }

        async System.Threading.Tasks.Task Scene(string id, string name, Func<System.Threading.Tasks.Task> act) { if (only is not null && !only.Contains(id)) return; BeginLife(Holding(id)); await Run(0.2f); await act(); await Save(name); }
        Creature First(Kind k) => _creatures.First(c => c.Kind == k && c.Room < 0); void Before(Creature c, float gap) { Stand(c.Position + new Vector3(-gap * 0.5f, 0, -gap), 0.46f); }
        await Scene("wayfinder", "7-wayfinder", async () => { Stand(_world.On(34, 60), 2.6f); Titles.Earn(_fight.Life, "monster_hunter"); _hud.Titled("monster_hunter"); await Run(10.5f); });
        await Scene("keen_nose", "8-keen-nose", async () => { Stand(_world.On(0, 14), 0); await Run(25); var b = First(Kind.Boar); Stand(b.Position + new Vector3(-6, 0, -9), 0.6f); await Run(0.5f); });
        await Scene("grudgebearer", "9-marked", async () => { Before(First(Kind.Boar), 3); First(Kind.Boar).Provoke(); await Run(15, until: () => _blows.GetValueOrDefault(BlowOutcome.Hit) > 0); _gifts.Press(default); await Run(0.6f); });
        await Scene("duelists_call", "10-duel", async () => { Before(First(Kind.Bandit), 6); await Run(0.2f); _gifts.Press(default); await Run(0.4f); });
        await Scene("anchor_point", "11-anchor", async () => { Stand(_world.On(40, 60), 0); await Run(0.5f); _gifts.Press(default); await Run(0.5f, () => new Intent { Move = Vector3.Right + Vector3.Back }); });
        // Between two lives: what is left behind, the echo, and three new birthrights.
        await Scene("momentum", "12-second-life", async () =>
        {
            Titles.Earn(_fight.Life, "monster_hunter"); Before(First(Kind.Boar), 3); First(Kind.Boar).Provoke(); _fight.Life.Hp = 1; await Run(20, until: () => _fallen is not null); _fight.LetGo(); EnterDrift();   // without the hour of waiting, which is slow to draw
            await Run(14); await Save("12a-drift"); _drift!.BeReborn(); await Run(6); await Save("12b-dealt"); _drift.PickBirthright(); await Run(0.4f); await Save("12c-picked"); _drift.Wake(); await Armed(); await Run(2.5f);
        });
        Closing.Quit(GetTree());
    }
}
