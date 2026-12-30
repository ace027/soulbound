using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--saving=STEP": one sitting of a test that closes the game and opens it again. client/game/run-save-test.py plays the sittings one after the other and compares what they print.</summary>
public partial class Main
{
    private int _missed;
    private void Must(bool worked, string what) { if (!worked) _missed++; GD.Print($"{(worked ? "ok  " : "FAIL")} {what}"); }

    private async void TrySaving(string step)
    {
        async Task Wait(double seconds) => await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
        async Task Until(Func<bool> done, double most = 30) { for (var t = 0.0; t < most && !done(); t += 0.05) await Wait(0.05); if (!done()) Must(false, "waited too long"); }
        async Task Press(Key key) { foreach (var down in new[] { true, false }) { Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down }); await Wait(0.05); } }
        async Task Hit(Control on)
        {
            await Until(on.CanProcess); await Wait(0.05); var at = GetWindow().GetFinalTransform() * on.GetGlobalRect().GetCenter(); Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at }); await Wait(0.05);
            foreach (var down in new[] { true, false }) { Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = at, GlobalPosition = at }); await Wait(0.05); }
        }
        async Task Weapon(int nth) { await Until(() => _arming is not null); if (_arming is null) return; await Wait(0.4); await Hit(_arming.Choices[nth]); await Hit(_arming.Take); await Until(() => _arming is null && _player is not null); GD.Print($"Holds a {_fight.Life.Belongings?.Main?.Kind}"); }
        void AskToClose() => GetTree().Root.PropagateNotification((int)NotificationWMCloseRequest);
        void Leaves() { if (_missed > 0) { Closing.Quit(GetTree(), 1); return; } AskToClose(); }
        string Cards(BirthrightDeal deal) => string.Join(" ", deal.Options.Select(o => o.Birthright.Id));
        async Task Continue() { await Until(() => _start is not null); await Wait(0.3); foreach (var line in _start!.Lines) GD.Print($"Start: {line}"); await Hit(_start.Buttons["continue"]); if (_landAhead is { } land) await land; await Until(() => _start is null); }   // the test's seconds run faster than real ones, and the land takes real ones
        async Task Back() { await Continue(); await Until(() => _resuming is null && _player is not null); if (_drift is null) { _camera.Look(Vector3.Zero, Vector3.One); _camera.Snap(_player!.Position, _world); } Must(_cover is null && (_drift is not null || Dungeon.Under(_player!.Position) || _camera.Pose.From is var c && c.Y > _world.Height(c.X, c.Z) && c.DistanceTo(_player.Position) < 9), "the first picture is from behind the player, above the ground"); }
        async Task Reborn() { await Until(() => _drift is { Reborn: not null }); await Wait(0.2); GD.Print($"Drawn: {_drift!.Reborn!.Race.Id}, {Cards(_drift.Soul.Deal!)}, luck {((SavedLuck)_chance).State}"); }
        var shots = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--saving-shots="))?[15..];
        async Task Snap(string name) { if (shots is null) return; System.IO.Directory.CreateDirectory(shots); RenderingServer.RenderLoopEnabled = true; for (var i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(shots, name + ".png")); RenderingServer.RenderLoopEnabled = false; }
        var boar = 0; async Task Fight(float from) { Stand(_creatures[boar].Position + new Vector3(0, 0, -from), 0); _creatures[boar].Provoke(); await Until(() => _fight.InFight); }

        await Wait(0.5);
        if (shots is not null) RenderingServer.RenderLoopEnabled = false;   // only the pictures are drawn, which needs --fixed-fps
        switch (step)
        {
            // ---- the first birth ----
            case "deal": case "deal-crash":
                Must(_start is null && _first is not null, "without a save the first birth begins at once"); for (var i = 0; i < 4; i++) { await Press(Key.Enter); await Wait(0.5); }
                Must(_first!.Dealt is not null, "three birthrights are dealt"); GD.Print($"Dealt: {Cards(_first.Dealt!)}"); if (step == "deal-crash") OS.Kill(OS.GetProcessId()); break;
            case "deal-again":
                await Continue(); await Wait(0.3); GD.Print($"Dealt: {Cards(_first!.Dealt!)}"); Must(_first.Choices.Count == 3 && _first.Page == 4, "the cards are back"); await Hit(_first.Choices[2]); await Hit(_first.Begin!); await Until(() => _first is null); await Weapon(0);
                Must(_soul.FirstWords.Count == 3 && _fight.Life.Birthright is not null, $"born holding {_fight.Life.Birthright?.Id}, and the answers are kept"); if (Asked("--holding") is { } held) _fight.Life.Birthright = new BirthrightState { Id = held }; await Wait(1); await Snap("born"); break;

            // ---- a world of its own ----
            case "world": case "world-again":
                await Back(); GD.Print($"World: {_fight.Life.World!.Seed:x16}, towns {string.Join(" ", _world.Wide!.Earth.Places.Where(p => p.Kind == PlaceKind.Haven).Select(p => p.Id))}, wide ground {_world.Height(1500, 900):0.000} {_world.Height(-2100, -1700):0.000}");
                if (step == "world-again") { Must(!_moved && Math.Abs(_player!.Position.Y - _world.Height(_player.Position.X, _player.Position.Z)) < 0.8f, $"stands where it was, on the ground: {_player.Position}"); break; }
                var town = _world.Wide.Earth.Places.First(p => p.Kind == PlaceKind.Haven && p.Id != "dawnwick"); var gate = _world.Wide.Here(town.X, town.Z); Stand(_world.On(gate.X, gate.Y), 0); await Wait(1); Stand(_world.On(gate.X, gate.Y), 0); await Wait(1); break;

            case "nose":
                await Back(); var far = _world.Wide!.Earth.Places.First(p => p.Kind == PlaceKind.Haven && p.Id != "dawnwick"); var there = _world.Wide.Here(far.X, far.Z);
                bool Roams() => _gifts.Smelled.Any(c => c.Mind.Herd > 0); foreach (var g in _world.Wide.Life.Groups.OrderBy(g => g.Level).Take(12)) { if (Roams()) break; var near = _world.Wide.Here(g.X, g.Z) + new Vector2(0, 80); Stand(_world.On(near.X, near.Y), 0); await Wait(1); }
                Must(Roams(), "it smells somebody of a group that roams the land"); var roamer = _gifts.Smelled.FirstOrDefault(c => c.Mind.Herd > 0); Stand(_world.On(there.X, there.Y), 0); await Until(() => roamer is null || !_creatures.Contains(roamer)); break;
            case "nose-again": await Back(); break;

            // ---- a fight ----
            case "fight":
                await Back(); Must(_still <= 0, "in peace nothing stands still"); foreach (var id in (string[])["ember_bolt", "tactical_retreat", "power_strike"]) _fight.Life.Skills[id] = new SkillState { Id = id, LastUsedMinute = _fight.Life.ClockMinutes };
                _fight.Life.Hp = 60; await Fight(13); _fight.FillWill(); var foe = _creatures[boar]; foe.Foe.Hp = foe.Foe.MaxHp; await Press(Key.Key1); await Until(() => _fight.Burning(foe.Foe)); await Until(() => foe.BlowIn is not null); await Press(Key.Key2); await Until(() => _fight.RetreatReadyIn > 0); await Until(() => foe.BlowIn is not null);
                GD.Print($"In the fight: boar {foe.Foe.Hp:0.000} HP, burning {_fight.Burning(foe.Foe)}, retreat again in {_fight.RetreatReadyIn:0.000}, me {_fight.Life.Hp:0.000} HP, {_fight.Will:0.000} Will, its blow in {foe.BlowIn:0.000}"); break;
            case "fight-again":
                await Back(); foe = _creatures[boar]; GD.Print($"In the fight: boar {foe.Foe.Hp:0.000} HP, burning {_fight.Burning(foe.Foe)}, retreat again in {_fight.RetreatReadyIn:0.000}, me {_fight.Life.Hp:0.000} HP, {_fight.Will:0.000} Will, its blow in {foe.BlowIn:0.000}");
                await Until(() => _stillText.Text != "", 1); Must(_still > 0 && _stillText.Text != "", $"it says: {_stillText.Text}"); var before = Told(); await Wait(1); await Snap("still"); await Wait(1); Must(_still > 0 && Told() == before, "for two seconds nothing at all changes, on either side");
                Input.ParseInputEvent(new InputEventMouseMotion { Relative = new Vector2(50, 0) }); await Wait(0.2); Must(_still > 0, "looking around doesn't start it"); var at = _fight.Time; await Press(Key.Q); await Wait(0.2); Must(_still <= 0 && _fight.Time > at && _fight.InFight, "a dodge does"); break;
            case "fight-waits":
                await Back(); await Until(() => _still <= 0, 6); at = _fight.Time; await Wait(0.3); Must(_fight.Time > at, "without a key it goes on by itself"); break;

            // ---- a talk ----
            case "talk": case "talk-again":
                await Back(); _world.Age = WorldClock.AgeAt(_world.Days, 12); await Wait(0.2); var posy = _folk.All.First(p => p.Def.Id == "posy_millard"); string Knows() => _fight.Life.People.TryGetValue(posy.Def.Id, out var known) ? $"Posy remembers {string.Join(" ", known.Memories.Select(m => m.Kind))}, asked {string.Join(" ", known.Asked.Keys)}, told {string.Join(" ", known.Told)}, on day {known.Day}" : "Posy has met nobody"; if (step == "talk-again") GD.Print(Knows());
                Stand(posy.Position + new Vector3(1.3f, 0, 0), -Mathf.Pi / 2); await Wait(0.3); await Press(Key.E); await Until(() => _talk is not null); await Wait(0.2);
                if (step == "talk-again") { var again = _talk!.Choices["ask.news"]; Must(again.Disabled || _fight.Life.People[posy.Def.Id].Told.Contains("news"), "the same can't be tried again today"); _talk.Close(); break; }
                await Hit(_talk!.Choices["ask.news"]); await Wait(0.1); await Hit(_talk.Choices["threaten"]); Must(_fight.Life.People[posy.Def.Id].Asked.ContainsKey("news"), $"she answers: {_talk.Says}"); GD.Print(Knows()); OS.Kill(OS.GetProcessId()); break;

            // ---- work at a station, and something being picked ----
            case "work": case "work-again":
                await Back(); var bag = _fight.Life.Belongings!; string Bench() => $"At the bench: {_fight.Work?.Id}, {_fight.WorkLeft} more, {string.Join(" ", bag.Goods.OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Value}"))}, {(_fight.Work is null ? 0 : _fight.Life.Begun[_fight.Work.Id]):0.0} s done"; string Sworn() => $"Sworn: {string.Join(", ", _fight.Vows.Kept.Select(o => $"{o.Id} since {o.Since:0.000}, {o.Seconds:0.0} s of what breaks it, warned {o.Warned}"))}";
                if (step == "work-again") { GD.Print(Bench()); GD.Print(Sworn()); Must(_station?.Id == Crafting.Workbench, "still at the workbench"); await Until(() => _fight.Work is null, 60); Must(bag.Goods.GetValueOrDefault("bandage") == 3, $"and the work is finished: {Bench()}"); break; }
                foreach (var oath in (string[])["night_oath", "unbowed_oath"]) Must(_fight.Swear(oath) == OathRefusal.None, $"{oath} is sworn"); _world.Age = WorldClock.AgeAt(_world.Days, 12); bag.Goods.Clear(); bag.Goods["linen"] = 1; _station = _stations.All.First(s => s.Id == Crafting.Workbench); Stand(_station.At + _station.Look.GlobalBasis.Z.Normalized() * 1.6f, 0); _workAt = _player.Position; Must(_fight.StartWork("bandage", 1) == WorkUse.Ready, "bandages are begun"); await Wait(20); GD.Print(Bench()); GD.Print(Sworn()); break;
            case "pick": case "pick-again":
                await Back(); var wort = _growing.All.First(s => s.Material == "sunwort"); bag = _fight.Life.Belongings!; string Picking() => $"By the herb: {_fight.Gathering}, {_fight.GatheringShare:0.0} done"; if (step == "pick-again") { GD.Print(Picking()); await Until(() => _fight.Gathering is null, 12); Must(bag.Goods.GetValueOrDefault("sunwort") == 1 && !_growing.Here(wort), "it is picked, and the spot is empty"); break; }
                bag.Goods.Clear(); Stand(wort.At + new Vector3(1.2f, 0, 0), -Mathf.Pi / 2); await Wait(0.3); await Press(Key.E); await Wait(1); Must(_fight.Gathering == "sunwort", "it is being picked"); GD.Print(Picking()); break;
            case "picked": await Back(); wort = _growing.All.First(s => s.Material == "sunwort"); Must(!_growing.Here(wort) && wort.Back > _world.Age, $"the spot is still empty, for {wort.Back - _world.Age:0} s"); break;

            // ---- fallen ----
            case "fall":
                await Back(); await Fight(3); _fight.Life.Hp = 0.5; await Until(() => _fallen is not null); await Wait(3.5); var left = _fight.RevivalSecondsLeft; AskToClose(); await Wait(0.3);
                Must(_asking is not null && _askText.Text.Contains(FallenScreen.Clock(_fight.RevivalSecondsLeft)), $"closing asks first: {_askText?.Text}"); await Snap("closing"); await Hit(AskButtons[1]); await Wait(0.3); Must(_asking is null && _fallen is { Watching: false } && _fight.RevivalSecondsLeft < left, "Stay goes back, and the hour ran on");
                await Hit(_fallen!.HelpButton); Must(_fallen.CalledFor >= 0, "the screen works again"); AskToClose(); await Wait(0.2); GD.Print($"Hour left: {_fight.RevivalSecondsLeft:0}"); break;
            case "fallen-again":
                await Back(); await Wait(0.1); GD.Print($"Hour left: {_fight.RevivalSecondsLeft:0}"); Must(_fallen is not null && !_fight.LifeOver, "still fallen"); AskToClose(); await Wait(0.2); break;

            // ---- the Drift ----
            case "drift":   // the hour ran out while the game was closed
                await Back(); await Until(() => _drift is not null); GD.Print($"In the Drift after {_fight.KilledBy}, life {_soul.Lives} ended, {_soul.EssenceBank:0.00} Essence"); await Wait(1); break;
            case "draw":   // the picture is still turning when the power goes out
                await Back(); await Until(() => _drift is not null); GD.Print($"In the Drift after {_fight.KilledBy}, life {_soul.Lives} ended, {_soul.EssenceBank:0.00} Essence"); await Wait(1); await Press(Key.Space); await Wait(1.5); _drift!.ChooseFirst(); _drift.BeReborn(); await Reborn(); OS.Kill(OS.GetProcessId()); break;
            case "draw-again":
                await Continue(); await Reborn(); break;
            case "wake":
                await Continue(); await Reborn(); await Until(() => _drift!.Birthrights!.Cards[1].CanProcess()); await Hit(_drift!.Birthrights!.Cards[1]); await Wait(0.2); _drift.Wake(); await Until(() => _drift is null); await Wait(0.5);
                if (_arming is not null) await Weapon(1); Must(_fight.Life.Belongings is not null, "and it has its things");
                Must(_soul.Lives == 1 && _fight.Life.Birthright is not null, $"life {_soul.Lives + 1} as {_fight.Life.Race.Id} holding {_fight.Life.Birthright?.Id}, counted once");
                _world.Age += 2 * _world.Days.DayMinutes * 60; await Wait(0.2); _fight.Life.Quests.Board.RemoveAt(0); GD.Print($"Board: {string.Join(" ", _fight.Life.Quests.Board)}"); break;   // on a later day, with one job of the board done, the board stays as it is

            // ---- saves with something wrong, and a new soul ----
            case "look": await Until(() => _start is not null); await Wait(0.3); foreach (var line in _start!.Lines) GD.Print($"Start: {line}"); GD.Print($"Buttons: {string.Join(" ", _start.Buttons.Keys)}"); await Wait(0.7); await Snap("start"); break;
            case "back": await Back(); await Wait(0.5); break;

            // ---- a soul saved before there were things to carry ----
            case "old-asked":   // closed again without an answer
                await Continue(); await Until(() => _arming is not null); await Wait(0.8); Must(_arming is not null, "a life from before there were things is asked for its weapon first"); await Snap("old-life"); break;
            case "old-armed":
                await Continue(); await Weapon(1); await Until(() => _resuming is null && _player is not null);
                Must(_still <= 0 && _hud.Noticed == Ui.Word(_content, "save.moved"), $"the land has changed since, so nothing stands still and it says: {_hud.Noticed}"); await Wait(0.3); await Snap("moved"); GD.Print($"Kept: {_fight.Life.Race.Id}, {_fight.Life.Hp:0.000} HP, skills {string.Join(" ", _fight.Life.Skills.Keys.Order())}, at {_player.Position.X:0.00} {_player.Position.Z:0.00}"); break;
            case "again":
                await Until(() => _start is not null); _store!.Dispose(); var other = new SoulStore(_content, _store.Folder); Must(other.Open(), "another window takes the soul"); CloseStart(); OpenStore(); await Wait(0.3); await Hit(_start!.Buttons["again"]); await Wait(0.3); Must(!_start!.Buttons.ContainsKey("continue"), "trying again changes nothing while it is open");
                other.Dispose(); await Hit(_start.Buttons["again"]); await Wait(0.3); Must(_start!.Buttons.ContainsKey("continue"), "and finds the soul once it is closed"); break;
            case "new": case "new-deal":
                await Until(() => _start is not null); await Wait(0.3); await Hit(_start!.Buttons["new"]); await Wait(0.2); Must(_start is not null, "one press on a new soul only asks"); await Snap("anew"); await Hit(_start!.Buttons["new"]); await Until(() => _first is not null); Must(_soul.Lives == 0, "the second begins it");
                if (step == "new") break; for (var i = 0; i < 4; i++) { await Press(Key.Enter); await Wait(0.5); } Must(_first!.Dealt is not null, "and it is dealt birthrights"); break;
            case "full":   // the disk can't be written
                await Back(); System.IO.Directory.CreateDirectory(System.IO.Path.Combine(_store!.Folder, "soul.new")); await Until(() => _toldTrouble, 8); Must(_toldTrouble, "a failed save is told"); AskToClose(); await Wait(0.3); Must(_asking is not null && _askText.Text != "", $"closing says: {_askText?.Text}"); await Snap("full"); await Press(Key.Escape); await Wait(0.2); Must(_asking is null, "Escape stays");
                System.IO.Directory.Delete(System.IO.Path.Combine(_store.Folder, "soul.new")); await Until(() => !_toldTrouble, 8); Must(_store.Trouble is null, "and it saves again once it can"); break;
            default: Must(false, $"no step called {step}"); break;
        }
        Leaves();
    }
}
