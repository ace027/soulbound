using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--races": every race of the slice is born and played in the real world, and what is special about each is tried out. "--only=goblin" for some of them.</summary>
public partial class Main
{
    private async void TryRaces()
    {
        try { await PlayRaces(); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); }
    }

    private async System.Threading.Tasks.Task PlayRaces()
    {
        var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(','); var bad = 0; var beats = 0; var reaches = new Dictionary<string, float>();
        async System.Threading.Tasks.Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        async System.Threading.Tasks.Task<bool> Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null, bool heal = false)
        {
            for (var t = 0f; t < seconds; t += Beat) { if (heal) _fight.Life.Hp = Full(); Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) return true; if (++beats % 4 == 0) await Frame(); }
            return until is null;
        }
        double Full() => LifeEngine.Derive(_fight.Life).MaxHp;
        void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {_fight.Life.Race.Id,-10} {what}"); }
        Creature First(Kind kind) => _creatures.First(c => c.Kind == kind && c.Room < 0);
        Vector3 To(Vector3 there) => ((there - _player.Position) with { Y = 0 }).Normalized();
        async System.Threading.Tasks.Task Again(string? gift = null) { CloseFallen(); BeginLife(Holding(gift)); _blows.Clear(); await Run(0.2f); }
        // Those whom the town keeps out: a newborn walks down the road to the trader outside the gate, and works at each of the places there, with the Battlemage standing in the gate.
        async System.Threading.Tasks.Task WorkOutside()
        {
            var attacked = 0; var who = ""; var mage = First(Kind.Battlemage); var post = mage.Position; mage.MoveTo(_world.On(Land.Town.X + 1, Land.Town.Y - 61)); var from = _player.Position; var time = _fight.Time;
            async System.Threading.Tasks.Task<bool> Walk(Vector3 there, float near) => await Run(80, () => new Intent { Move = To(there) }, () => { if (_fight.InFight) { attacked++; if (who == "") who = string.Join(", ", _creatures.Where(c => c.Angry).Select(c => $" {c.Kind.Id} at {c.Position} while the player was at {_player.Position}")); } return ((there - _player.Position) with { Y = 0 }).Length() < near; });
            var came = true; foreach (var p in Land.Roads[0].Where(p => p.Y < 185).Append(new Vector2(20, 184))) came &= await Walk(_world.On(p.X, p.Y), 1.5f); Check($"walks from {from} to {_player.Position}, outside the gate, in {_fight.Time - time:0} s, {(who == "" ? "in peace" : "past" + who)}", came && !_player.Down && !_fight.InFight); attacked = 0;   // a wild boar may come at anyone on the road
            foreach (var (id, make) in new[] { (Crafting.Forge, "sword:iron"), (Crafting.Workbench, "oak_spoon"), (Crafting.BrewingTable, "healing_draught") })
            {
                var at = _stations.All.Where(s => s.Id == id).MinBy(s => s.At.DistanceTo(_player.Position))!; var goods = _fight.Life.Belongings!.Goods; goods.Clear(); foreach (var t in _content.Recipes[make].Takes) goods[t.Id] = t.Count; var bag = _fight.Life.Belongings.Bag.Count;
                var there = at.At + at.Look.GlobalBasis.Z.Normalized() * 1.6f; var reached = await Walk(there, 0.4f); await Run(0.2f); var word = _hud.Offered; await Run(0.1f, () => new Intent { Use = _craft is null }); var open = _craft is not null; if (open) { _craft!.Open.Find(o => o.What.Id == make).On?.EmitSignal(BaseButton.SignalName.Pressed); await Run(0.1f); _craft.Actions.GetValueOrDefault("one")?.EmitSignal(BaseButton.SignalName.Pressed); CloseCraft(); }
                await Run(0.2f); var began = _fight.Work?.Id == make; await Run(700, until: () => { if (_fight.InFight) attacked++; return _fight.Work is null; }); var made = _fight.Life.Belongings.Bag.Count > bag || goods.Keys.Any(g => _content.Recipes[make].Takes.All(t => t.Id != g));
                Check($"works outside the gate: {word} at {at.At}, reached {reached} with the player at {_player.Position}, opened {open}, began {began}, made {made}; the Battlemage is {_player.Position.DistanceTo(mage.Position):0} m away and angry {mage.Angry}; moments in a fight: {attacked}", reached && open && began && made && !World.InTown(at.At) && !mage.Angry && attacked == 0);
            }
            mage.MoveTo(post);
        }
        async System.Threading.Tasks.Task DeepForge(RaceDef race)
        {
            var life = _fight.Life; var own = life.Belongings!; var sword = _content.Recipes["sword:iron"]; void Metal() { foreach (var t in sword.Takes) own.Goods[t.Id] = t.Count; }
            void Calm() { foreach (var c in _creatures) c.Forget(); _fight.Advance(30); life.Hp = Full(); }
            async System.Threading.Tasks.Task<bool> Page() { CloseCraft(); CloseBag(); await Run(0.1f, () => new Intent { Bag = _bag is null }); if (_bag?.Forge is not { } b) { CloseBag(); return false; } b.EmitSignal(BaseButton.SignalName.Pressed); await Run(0.1f); return _craft is not null; }
            async System.Threading.Tasks.Task<bool> Begin() { if (!await Page()) return false; _craft!.Open.Find(o => o.What.Id == sword.Id).On?.EmitSignal(BaseButton.SignalName.Pressed); await Run(0.1f); _craft.Actions.GetValueOrDefault("one")?.EmitSignal(BaseButton.SignalName.Pressed); return _fight.Work?.Id == sword.Id; }
            Metal(); Stand(_world.On(60, 40), 0); await Run(0.2f); var opened = await Page(); var why = _craft?.Intro; CloseCraft(); var wants = race.Id == "dwarf"; Check($"the forge's page far from any forge: {opened}", opened == wants); if (!opened) { own.Goods.Clear(); return; }
            Check($"it says why: {why}", why == Ui.Word(_content, "craft.anywhere") && Ui.Spilling(this).Count == 0);
            var bag = own.Bag.Count; var time = _fight.Time; var began = await Begin(); CloseCraft(); await Run(700, until: () => _fight.Work is null, heal: true); Check($"a sword after {_fight.Time - time:0} s of {sword.Minutes * 60:0}, bag {bag} to {own.Bag.Count}, iron left {own.Goods.GetValueOrDefault("iron")}", began && own.Bag.Count + own.Goods.Count > bag && Math.Abs(_fight.Time - time - sword.Minutes * 60) < 3);
            own.Goods.Clear(); Metal(); Calm(); began = await Begin(); CloseCraft(); await Run(20); FindStation(); await Run(2); var on = _fight.Work is not null; await Run(1.5f, () => new Intent { Move = Vector3.Back }); var share = _fight.WorkShare(sword); Check($"goes on when taken up from a save {on}, and stops at {share:P0} when walking off", began && on && _fight.Work is null && share > 0.05);
            Calm(); began = await Begin(); var boar = First(Kind.Boar); boar.MoveTo(_player.Position + new Vector3(0, 0, 3)); boar.Provoke(); await Run(0.3f); var shut = _craft is null; _fight.Engage(boar.Foe); await Run(1, heal: true); Check($"a fight shuts the page {shut} and stops the work, which stays at {_fight.WorkShare(sword):P0}", began && shut && _fight.Work is null && _fight.WorkShare(sword) >= share); var again = await Page(); Check("and it doesn't open in a fight", !again && _craft is null);
            Calm(); Descend(); await Run(0.2f); Calm(); began = await Begin(); await Run(1); Check("it works in the dungeon too", began && _fight.Work is not null); CloseCraft(); _fight.StopWork();
            Calm(); await Again(); own = _fight.Life.Belongings!; life = _fight.Life; Metal(); var real = _stations.All.First(s => s.Id == Crafting.Workbench); Stand(real.At + real.Look.GlobalBasis.Z.Normalized() * 1.6f, 0); await Run(0.2f); began = await Begin(); await Run(1); Check("and beside a workbench", began && _fight.Work is not null); CloseCraft(); _fight.StopWork(); own.Goods.Clear();
        }
        await Frame(); await Frame();

        foreach (var race in _content.Config.Assumed.Slice.Races.Select(id => _content.Races[id]))
        {
            if (only is not null && !only.Contains(race.Id)) continue;
            _race = race.Id; await Again(); var body = Body.Of(_content, race); var start = _player.Position;

            // Born: the right numbers, the right size, far from anyone who would attack.
            var tall = 0f; var skeleton = (Skeleton3D)_player.FindChild("Skeleton3D", true, false); for (var i = 0; i < skeleton.GetBoneCount(); i++) tall = Math.Max(tall, (skeleton.GlobalTransform * skeleton.GetBoneGlobalPose(i)).Origin.Y - start.Y);
            Check($"born with {Full():0} HP, its highest bone at {tall:0.00} m", Math.Abs(Full() - _content.Config.Spec.StartStats.ForClass(race.StartClass).Hp) < 0.01 && Math.Abs(tall / body.Tall - 1.6f) < 0.25f);
            Check($"nearest creature that attacks first is {_creatures.Where(c => c.Room < 0 && c.Hostile).Min(c => c.Position.DistanceTo(start)):0} m away", _creatures.Where(c => c.Room < 0 && c.Hostile).All(c => c.Position.DistanceTo(start) > c.Kind.Notice + 2));

            // Moves: the same speed for all, and the camera stays out of the body.
            Stand(_world.On(60, 40), 0); await Run(1.5f, () => new Intent { Move = Vector3.Back }); var run = _player.Speed; await Run(1.5f, () => new Intent { Move = Vector3.Back, Sprint = true }); var sprint = _player.Speed; await Run(Beat, () => new Intent { Jump = true }); var ground = _player.Position.Y - _player.Lift; var top = 0f; await Run(1.2f, until: () => { top = Math.Max(top, _player.Position.Y - ground); return false; });
            Check($"runs {run:0.0}, sprints {sprint:0.0}, jumps {top:0.0} m", run is > 5.1f and < 5.3f && sprint is > 7.8f and < 8.1f && top is > 1 and < 1.5f);

            // Reaches exactly as far as the Human.
            var boar = First(Kind.Boar); var reach = 0f;
            for (var gap = 6f; gap > 1 && reach == 0; gap -= 0.1f)
            {
                _fight.Advance(2); _player.Place(boar.Position + new Vector3(0, 0, -gap), 0); var hp = boar.Foe.Hp;
                for (var t = 0f; t < 0.5f; t += Beat) { _fight.Advance(Beat); _player.Step(Beat, new Intent { Attack = t == 0 }); }
                if (boar.Foe.Hp < hp) reach = gap;
            }
            reaches[race.Id] = reach; _fight.Advance(60); boar.Forget();

            // Fights: a boar dies to its swings, and blows land, are blocked and are dodged.
            await Again(); boar = First(Kind.Boar); Stand(boar.Position + new Vector3(0, 0, -3), 0); boar.Provoke(); var clock = _fight.Time;
            var won = await Run(40, () => new Intent { Attack = true }, () => !boar.Foe.Alive, heal: true); Check($"beats a boar in {_fight.Time - clock:0} s", won);
            _fight.Advance(30); foreach (var c in _creatures) c.Forget(); boar = _creatures.First(c => c.Kind == Kind.Boar && c.Solid); Stand(boar.Position + new Vector3(0, 0, -3), 0); boar.Provoke();
            await Run(20, () => new Intent { Guard = true }, () => _blows.GetValueOrDefault(BlowOutcome.Blocked) + _blows.GetValueOrDefault(BlowOutcome.Parried) > 0, heal: true); await Run(20, () => new Intent { Dodge = boar.BlowIn is < 0.12f, Move = boar.BlowIn is < 0.12f ? To(boar.Position) : default }, () => _blows.GetValueOrDefault(BlowOutcome.Dodged) + _blows.GetValueOrDefault(BlowOutcome.PerfectDodge) > 0, heal: true);
            Check("blows came to: " + string.Join(", ", _blows.Select(b => $"{b.Key} {b.Value}")), _blows.GetValueOrDefault(BlowOutcome.Blocked) + _blows.GetValueOrDefault(BlowOutcome.Parried) > 0 && _blows.GetValueOrDefault(BlowOutcome.Dodged) + _blows.GetValueOrDefault(BlowOutcome.PerfectDodge) > 0);

            // Goes under the ruin and up again.
            await Again(); Stand(_dungeon.Door, 0); await Run(0.2f); await Run(1.5f, () => new Intent { Use = _travel < 0 && !Dungeon.Under(_player.Position) }); var under = Dungeon.Under(_player.Position);
            foreach (var room in new[] { 0, 1, 2, 3 }) { var from = _player.Position; await Run(6, () => new Intent { Move = To(_dungeon.Way(_player.Position, _dungeon.Middle(room))), Sprint = true }, () => (_player.Position - _dungeon.Middle(room)).Length() < 3, heal: true); }
            Check($"goes down {under}, and through the dungeon's doors to {_player.Position.DistanceTo(_dungeon.Middle(3)):0.0} m from the treasury's middle", under && _player.Position.DistanceTo(_dungeon.Middle(3)) < 4);

            // The Mimic, an ambusher: only a Beastfolk slips its first unguarded blow, and only that one. Standing near a stronger foe fills Will a little on every beat, so the slip is held against the beat before it.
            await Again(); Descend(); var mimic = _dungeon.Mimic; Stand(mimic.Position + new Vector3(-2.2f, 0, 0), Mathf.Pi / 2); mimic.Wake(); double? will = null; double had = _fight.Will, beat = 0;
            await Run(30, until: () => { var more = _fight.Will - had; if (_blows.GetValueOrDefault(BlowOutcome.Slipped) > 0) will ??= more - beat; beat = more; had = _fight.Will; return _blows.GetValueOrDefault(BlowOutcome.Hit) >= 2; }, heal: true); var slipped = _blows.GetValueOrDefault(BlowOutcome.Slipped);
            Check($"a Mimic's blows: {slipped} slipped, then {_blows.GetValueOrDefault(BlowOutcome.Hit)} hit" + (slipped > 0 ? $"; {will:0.000} Will from it" : ""), slipped == (race.Id == "beastfolk" ? 1 : 0) && (will ?? 0) < 1e-6);

            // Dawnwick: the Battlemage warns a Goblin or a Slime, gives it time to leave, and never follows it out. It minds no one else.
            await Again(); var mage = First(Kind.Battlemage); Stand(mage.Position + new Vector3(0, 0, -11), 0); await Run(0.5f); var warned = mage.Angry && !_fight.InFight; await Run(2.4f, () => new Intent { Move = Vector3.Forward }); var left = await Run(4, until: () => !mage.Angry) && !_fight.InFight;
            var barred = !Reputation.TownOpen(_fight.Life); if (barred) Check($"warned in Dawnwick {warned}, and left alone after walking away {left}", warned && left); else Check("walks past the Battlemage in peace", !warned && !_fight.InFight);
            if (barred)
            {
                Stand(mage.Position + new Vector3(0, 0, -9), 0); var fought = await Run(5, until: () => _fight.InFight, heal: true); var furthest = 0f; var road = new List<Vector3> { new(22, 0, 275), new(32, 0, 268), new(29, 0, 252), new(20, 0, 244), new(20, 0, 165) };   // round the plaza's shrine and out of the north gate
                await Run(35, () => new Intent { Move = To(road[0]) }, () => { if (road.Count > 1 && ((road[0] - _player.Position) with { Y = 0 }).Length() < 1.5f) road.RemoveAt(0); furthest = Math.Max(furthest, new Vector2(mage.Position.X, mage.Position.Z).DistanceTo(Land.Town)); return !mage.Angry && !World.InTown(_player.Position); }, heal: true);
                Check($"attacked if it stays {fought}; the mage goes at most {furthest:0} m from the town's middle and gives up {!mage.Angry}, with the player at {_player.Position}", fought && !mage.Angry && furthest < Land.TownRadius - 3);
                Stand(_world.On(1, 6), 0); await Run(10); Check($"the wayshrine stays safe: in a fight {_fight.InFight}", !_fight.InFight);
                await Again(); await WorkOutside();
            }
            await Again("wayfinder"); Stand(_world.On(20, 170), 0); await Run(0.2f); Check($"Wayfinder, just outside Dawnwick: {_hud.Way}", _hud.Way.Contains("wayshrine") == barred);

            // Work at a forge that isn't there: a Dwarf only.
            await Again(); foreach (var c in _creatures) c.Forget(); await DeepForge(race);

            // Heals from what it defeats, if it is a Slime.
            await Again(); var raider = First(Kind.Boar); Stand(raider.Position + new Vector3(0, 0, -2.4f), 0); raider.Provoke(); raider.Foe.Hp = 1; _fight.Life.Hp = Full() * 0.5; var before = 0.0;
            await Run(6, () => new Intent { Attack = true }, () => { if (raider.Foe.Alive) before = _fight.Life.Hp; return !raider.Foe.Alive && !_fight.InFight; }); var healed = (_fight.Life.Hp - before) / Full(); Check($"defeating a boar heals {healed:P0}", !raider.Foe.Alive && (race.Kind == "slime" ? healed > 0.04 : healed < 0.01));

            // Falls, is revived, falls again and moves on; the Drift tells the truth about the next body.
            await Again(); boar = First(Kind.Boar); Stand(boar.Position + new Vector3(0, 0, -3), 0); boar.Provoke(); _fight.Life.Hp = 1; await Run(20, until: () => _fallen is not null); var fell = _fallen is not null; await Run(3, until: () => !_fight.InFight); var up = _fight.Revive(); if (up) Rescue(); await Run(2);
            Check($"falls {fell}, is revived {up} and stands {!_player.Down}", fell && up && !_player.Down);
            _fight.Life.Hp = 1; boar = First(Kind.Boar); Stand(boar.Position + new Vector3(0, 0, -3), 0); boar.Provoke(); await Run(20, until: () => _fallen is not null); _fight.LetGo(); await Run(6, until: () => _drift is not null); var drift = _drift is not null;
            if (drift) { await Run(16); _drift!.BeReborn(); await Run(6); _drift.PickBirthright(); _drift.Wake(); await Run(3, until: () => _drift is null || _arming is not null); TakeAny(); await Run(0.2f); }
            Check($"passes through the Drift {drift} and wakes as a {_fight.Life.Race.Id}", drift && _drift is null && _fight.Life.Birthright is not null);
        }
        var same = reaches.Values.Select(r => MathF.Round(r, 1)).Distinct().Count() <= 1; if (!same) bad++; GD.Print($"{(!same ? "FAIL" : "ok  ")} all reach the same: {string.Join(", ", reaches.Select(r => $"{r.Key} {r.Value:0.00} m"))}");
        GD.Print(bad == 0 ? "Every race plays as it should." : $"{bad} went wrong."); Closing.Quit(GetTree(), bad == 0 ? 0 : 1);
    }

    /// <summary>"--race-shots=FOLDER": the race cards, then each race at the shrine, in a fight, fallen and being reborn. Needs "--fixed-fps 30"; "--only=goblin" or "--only=goblin-born,elf-reborn" for some of them.</summary>
    private async void TakeRaceShots()
    {
        System.IO.Directory.CreateDirectory(_raceShots!); var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        bool Wants(string id, string part) => only is null || only.Contains(id) || only.Contains($"{id}-{part}");   // the fallen screen takes minutes to draw without a graphics card
        async System.Threading.Tasks.Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async System.Threading.Tasks.Task Save(string name) { RenderingServer.RenderLoopEnabled = true; await Frames(3); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_raceShots!, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false; }
        async System.Threading.Tasks.Task Part(string id, string part) { if (Wants(id, part)) await Save($"{id}-{part}"); }
        async System.Threading.Tasks.Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds && until?.Invoke() != true; t += 1 / 30f) { Tick(1 / 30f, want?.Invoke() ?? new Intent()); await Frames(1); } }
        RenderingServer.RenderLoopEnabled = false; await Frames(5);
        if (only is null || only.Contains("cards"))
        {
            EnterFirstBirth(); await Run(1.5f); foreach (var _ in _content.SoulQuestions) { _first!.Choices[0].EmitSignal(BaseButton.SignalName.Pressed); await Run(0.7f); }
            await Save("cards"); _first!.QueueFree(); _first = null; GetViewport().Disable3D = false;
        }
        foreach (var id in _content.Config.Assumed.Slice.Races)
        {
            if (!new[] { "born", "guards", "fights", "fallen", "reborn" }.Any(part => Wants(id, part))) continue;
            _race = id; CloseFallen(); BeginLife(Holding(null)); await Run(1); _camera.Yaw = _player.Yaw + 2.6f; _camera.Pitch = -0.08f; _camera.Snap(_player.Position); await Run(0.5f); await Part(id, "born");
            if (!new[] { "guards", "fights", "fallen", "reborn" }.Any(part => Wants(id, part))) continue;
            var boar = _creatures.First(c => c.Kind == Kind.Boar); Stand(boar.Position + new Vector3(0, 0, -3), 0); _camera.Yaw = 1.0f; boar.Provoke(); await Run(4, until: () => boar.BlowIn is < 0.3f); await Run(0.2f, () => new Intent { Guard = true }); await Part(id, "guards");
            await Run(20, () => new Intent { Attack = true }, () => _fight.CurrentSwing is { Step: 1 }); await Run(0.18f); await Part(id, "fights");
            if (!Wants(id, "fallen") && !Wants(id, "reborn")) continue;
            _fight.Life.Hp = 1; await Run(20, until: () => _fallen is not null); await Run(3.5f); await Part(id, "fallen"); _fight.LetGo(); EnterDrift();
            for (var i = 0; i < 40; i++) { await Run(0.1f); }   // the Drift draws at random, so ask again until it draws this race
            for (var tries = 0; tries < 400; tries++) { _drift!.BeReborn(); if (_drift.Reborn!.Race.Id == id) break; _drift.QueueFree(); AddChild(_drift = new DriftScreen()); _drift.Setup(_content, new SoulInTheDrift(_content, _soul, _fight.Life, _fight.KilledBy), _chance, () => _world.Sky.Part); }
            await Run(6.5f); await Part(id, "reborn"); _drift!.QueueFree(); _drift = null; GetViewport().Disable3D = false;
        }
        Closing.Quit(GetTree());
    }
}
