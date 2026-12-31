using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--evolutions": every race of the slice evolves in the real world into every form it can reach, finds the places and tries what its new form can do. "--only=goblin" for some of them. "--evolution-shots=FOLDER": pictures of the page, the sequence and a place.</summary>
public partial class Main
{
    private async void TryEvolutions()
    {
        try { await PlayEvolutions(); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); }
    }

    private async System.Threading.Tasks.Task PlayEvolutions()
    {
        var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(','); var bad = 0; var beats = 0;
        bool Wants(string part) => only is null || only.Contains(part);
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
        async System.Threading.Tasks.Task Again(bool ready = true, string? gift = null) { CloseFallen(); BeginLife(Holding(gift)); if (ready) MakeReady(); _blows.Clear(); await Run(0.2f); }
        void Press(string form) => _tree!.Open[form].EmitSignal(BaseButton.SignalName.Pressed);
        async System.Threading.Tasks.Task<bool> Become(string form, bool skip = true)
        {
            await Run(Beat, () => new Intent { Evolve = true }); if (_tree is null || !_tree.Open.ContainsKey(form)) { GD.Print($"     no way to {form}: page {_tree is not null}, peace {_fight.AtPeace}, may {MayEvolve}, angry [{string.Join(", ", _creatures.Where(c => c.Angry).Select(c => $"{c.Kind.Id} {c.Position.DistanceTo(_player.Position):0} m away"))}], lift {_player.Lift:0.00}, form level {_fight.Life.FormLevel}"); return false; }
            Press(form); if (_change is not null) return false; Press(form); if (_change is null) return false;
            if (skip) { await Run(1.1f); _change.Skip(); }
            return await Run(9, until: () => _change is null);
        }
        await Frame(); await Frame();

        foreach (var race in _content.Config.Assumed.Slice.Races.Select(id => _content.Races[id]))
        {
            if (!Wants(race.Id)) continue;
            _race = race.Id; await Again(ready: false); Check($"nothing to take at birth: {_fight.CanEvolve}", !_fight.CanEvolve);
            await Run(Beat, () => new Intent { Evolve = true }); var looked = _tree is not null && _tree.Open.Count == 0; _tree?.Close(); Check($"the page can be read before the gate {looked}, and closes {_tree is null}", looked && _tree is null && _hud.Visible);

            await Again(); var open = LifeEngine.EvolutionCandidates(_fight.Life).Select(f => f.Id).ToList(); var full = false;
            foreach (var form in open)
            {
                await Again(); var life = _fight.Life; foreach (var id in new[] { "power_strike", "battle_cry" }) life.Skills[id] = new SkillState { Id = id, LastUsedMinute = life.ClockMinutes }; var bar = _fight.SkillBar; life.Hp = Full() * 0.4; life.LingeringDamage = 0.02;
                // A boar on its way stops everything, and so does a fight.
                var boar = First(Kind.Boar); Stand(boar.Position + new Vector3(0, 0, -6), 0); boar.Provoke(); await Run(Beat, () => new Intent { Evolve = true }); var chased = _tree is null; _fight.Engage(boar.Foe); await Run(Beat, () => new Intent { Evolve = true }); var fighting = _tree is null; foreach (var c in _creatures) c.Forget(); _fight.Advance(30);
                Check($"{form}: not while chased {chased}, not in a fight {fighting}", chased && fighting);
                // Just out of sight of a boar: from here on nothing else may move or age.
                boar = _creatures.Last(c => c.Kind == Kind.Boar && c.Room < 0); Stand(boar.Position + new Vector3(0, 0, -boar.Kind.Notice - 2), 0); await Run(0.1f); life.LingeringDamage = 0.02; life.Hp = Full() * 0.4; var hp = life.Hp; var spot = _player.Position; var stood = _creatures.Select(c => c.Position).ToList(); var hour = _world.Age; var clock = _fight.Time; var had = Milestones();
                var seen = 0.0; var began = beats; var done = await Become(form, skip: full); var took = (beats - began) * Beat;
                Check($"{form}: evolves {done} in {took:0.0} s{(full ? ", skipped" : "")}, HP {hp:0} to {life.Hp:0} of {Full():0}, hazard {life.LingeringDamage}, called {_hud.Named}", done && life.FormId == form && life.Hp == Full() && life.LingeringDamage == 0 && _hud.Named.Contains(_content.Name("form", form)) && (full || took is > 6 and < 7.5f));
                Check($"{form}: the skill bar still holds {string.Join(", ", _fight.SkillBar)}", bar.Count == 2 && _fight.SkillBar.SequenceEqual(bar));
                for (var i = 0; i < _creatures.Count; i++) seen = Math.Max(seen, _creatures[i].Position.DistanceTo(stood[i])); var model = _player.GetChildren().OfType<Node3D>().Max(n => n is Feet ? 0 : n.Position.Length());
                Check($"{form}: creatures moved {seen:0.00} m, the world aged {_world.Age - hour:0.00} s, the fight {_fight.Time - clock:0.00} s; the player is {_player.Position.DistanceTo(spot):0.00} m away, body {model:0.00} m off the ground", seen < 0.15 && _world.Age - hour < 0.2 && _fight.Time - clock < 0.2 && _player.Position.DistanceTo(spot) < 0.05f && model < 0.001f);
                await Run(1); Check($"{form}: the world goes on, {_creatures.Count(c => c.ProcessMode == ProcessModeEnum.Disabled)} creatures still held; can evolve again {_fight.CanEvolve}", _world.IsProcessing() && _creatures.All(c => c.ProcessMode != ProcessModeEnum.Disabled) && !_fight.CanEvolve && _hud.Visible);
                await Run(1, () => new Intent { Move = Vector3.Forward }); Check($"{form}: walks on at {_player.Speed:0.0}", _player.Speed > 4.5f); full = true;
            }
            Check($"could take: {string.Join(", ", open)}", open.Count > 0);

            // A new form's life ends and is remembered by its name.
            await Again(); await Become(open[0]); _fight.Life.Hp = 1; var last = First(Kind.Boar); Stand(last.Position + new Vector3(0, 0, -3), 0); last.Provoke(); await Run(20, until: () => _fallen is not null); await Run(Beat, () => new Intent { Evolve = true }); var shut = _tree is null; _fight.LetGo(); await Run(6, until: () => _drift is not null); var told = Eulogy.Tell(_content, _fight.Life, _fight.KilledBy);
            Check($"falls as {Evolution.Name(_fight.Life)}, no page while fallen {shut}; the eulogy says so", shut && _drift is not null && told.Any(l => l.Contains(_content.Name("form", open[0]))));
            if (_drift is not null) { await Run(16); _drift.BeReborn(); await Run(6); _drift.PickBirthright(); _drift.Wake(); await Run(3, until: () => _drift is null || _arming is not null); TakeAny(); await Run(0.2f); }
            Check($"is reborn as a {_fight.Life.Race.Id}, with no form", _drift is null && _fight.Life.FormsTaken.Count == 0 && _fight.Life.Stage == 1);
        }

        if (Wants("places"))
        {
            _race = "human"; await Again(ready: false); var life = _fight.Life; var solid = new List<string>();
            foreach (var place in Places.All)
            {
                var at = _places.At(place); Stand(_world.On(at.X, at.Z - (place.Rise > 0 ? 14 : 7)), 0); foreach (var c in _creatures) c.Forget(); await Run(4, () => new Intent { Move = To(at) }, () => ((at - _player.Position) with { Y = 0 }).Length() < 1); var near = ((at - _player.Position) with { Y = 0 }).Length();
                var xp = life.XpEarned; await Run(0.2f); await Run(Beat, () => new Intent { Use = true }); var gained = life.XpEarned - xp; await Run(0.2f); await Run(Beat, () => new Intent { Use = true }); if (_travel >= 0) await Run(1.2f); if (near > 1.5f) solid.Add(place.Id);
                Check($"{place.Id}: walked to {near:0.0} m from it, found for {gained:0} XP, a second look gives {life.XpEarned - xp - gained:0}", _fight.Found(place.Id) && gained > 0 && life.XpEarned - xp - gained < 0.01 && near < 1.5f && !Dungeon.Under(_player.Position));
            }
            Check($"{life.Counter(Counters.Discoveries):0} found, strongest: {string.Join(", ", Evolution.Strongest(life))}", Places.All.All(p => _fight.Found(p.Id)) && life.Counter(Counters.Discoveries) >= Places.All.Length);   // in the wide world the town counts too
            Stand(_dungeon.Door, 0); await Run(0.3f); await Run(Beat, () => new Intent { Use = true }); await Run(1.2f); Check($"the ruin's door still opens {Dungeon.Under(_player.Position)}", Dungeon.Under(_player.Position));
        }

        if (Wants("tongue"))
        {
            // Common Tongue belongs to the Hobgoblin. A Sneak is as unwelcome as before.
            foreach (var form in new[] { "hobgoblin", "goblin_sneak" })
            {
                _race = "goblin"; await Again(gift: "wayfinder"); await Become(form); var mage = First(Kind.Battlemage); Stand(mage.Position + new Vector3(0, 0, -9), 0); var attacked = await Run(6, until: () => _fight.InFight, heal: true); foreach (var c in _creatures) c.Forget(); _fight.Advance(30);
                Stand(_world.On(20, 170), 0); await Run(0.2f); var town = _hud.Way.Contains("Dawnwick"); Check($"{form} in Dawnwick: attacked {attacked}; Wayfinder leads to {_hud.Way}", attacked == (form != "hobgoblin") && town == (form == "hobgoblin"));
            }
        }

        if (Wants("stand"))
        {
            var pushed = new Dictionary<bool, float>(); var hurt = new Dictionary<bool, double>();
            foreach (var shield in new[] { false, true })
            {
                _race = "dwarf"; await Again(); if (shield) await Become("shieldbearer"); var boar = First(Kind.Boar); Stand(boar.Position + new Vector3(0, 0, -3), 0); boar.Provoke(); var from = _player.Position; var hp = 0.0; var blocks = 0;
                await Run(30, () => new Intent { Guard = true }, () => { if (_blows.GetValueOrDefault(BlowOutcome.Blocked) > blocks) { blocks++; hurt[shield] = hp - _fight.Life.Hp; } hp = _fight.Life.Hp; return blocks >= 3; }, heal: false); await Run(0.5f, () => new Intent { Guard = true }); pushed[shield] = _player.Position.DistanceTo(from);
            }
            Check($"three blocked blows push a Dwarf {pushed[false]:0.00} m and a Shieldbearer {pushed[true]:0.00} m, and hurt {hurt[false]:0.0} and {hurt[true]:0.0}", pushed[true] < 0.25f && pushed[false] > pushed[true] + 0.2f && hurt[true] > 0);
        }

        if (Wants("frenzy"))
        {
            _race = "beastfolk"; await Again(gift: "fleetfoot"); await Become("wildblood"); void Kill() { _fight.Advance(60); foreach (var c in _creatures) c.Forget(); var foe = new Foe { Def = _content.Creatures["dire_boar"], Level = 1, Lf = 1, Hp = 1, MaxHp = 1 }; _fight.Engage(foe); _fight.StartSwing(); _fight.SwingLands(foe); _fight.Life.Belongings!.Goods.Clear(); }   // hundreds of hides would be too heavy to sprint
            Intent Dash() => new() { Move = Vector3.Back, Sprint = true };
            Stand(_world.On(60, 40), 0); await Run(1, Dash); var usual = _player.Speed; Stand(_world.On(60, 40), 0); Kill(); await Run(1, Dash); var quick = _player.Speed; await Run(5, Dash); var after = _player.Speed; Check($"sprints at {usual:0.0} with Fleetfoot, {quick:0.0} after a kill and {after:0.0} six seconds later", quick > usual * 1.2f && quick < usual * 1.3f && Math.Abs(after - usual) < 0.3f);

            // As fast as anyone can be, at the longest step a slow computer takes: against the town's wall, the ruin, the farms, the mills and every wall of the dungeon.
            var slips = 0; var runs = 0; var met = 0; var fastest = 0f; var space = GetWorld3D().DirectSpaceState;
            async System.Threading.Tasks.Task Charge(Vector3 from, Vector3 way, float seconds, bool below)
            {
                Kill(); _player.Creatures = []; _player.Place(from, Mathf.Atan2(way.X, way.Z)); runs++; if (runs % 8 == 0) await Frame(); var hit = false;
                for (var t = 0f; t < seconds; t += 0.05f)
                {
                    var was = _player.Position; _player.Step(0.05f, new Intent { Move = way, Sprint = true }); var now = _player.Position; fastest = Math.Max(fastest, _player.Speed); if (t > 0.6f && (now - was).Length() < 0.2f) hit = true;
                    // Nothing solid may lie between two steps, at the height of the chest.
                    if ((now - was).Length() > 0.01f && space.IntersectRay(PhysicsRayQueryParameters3D.Create(was + Vector3.Up * 1.1f, now + Vector3.Up * 1.1f, Feet.Ground)).Count > 0) { slips++; GD.Print($"     passed something solid from {was} to {now}"); }
                    if (below && !_dungeon.Holds(now)) { slips++; GD.Print($"     left the rooms at {now}"); }
                }
                if (hit) met++;
            }
            foreach (var (middle, radius, count) in new[] { (Land.Town, Land.TownRadius + 5, 120), (Land.Ruins, 16f, 48), (Land.Farm, 26f, 36), (Land.EastFarm, 26f, 36), (Land.Mill, 12f, 24), (Land.Mill2, 12f, 24), (Land.Mill3, 12f, 24) })
                for (var i = 0; i < count; i++) { var way = Vector3.Back.Rotated(Vector3.Up, i * Mathf.Tau / count); await Charge(_world.On(middle.X - way.X * radius, middle.Y - way.Z * radius), way, Math.Min(2.5f, radius / 8), false); }
            for (var i = 0; i < 36; i++) await Charge(_world.On(Land.Town.X, Land.Town.Y - 16), Vector3.Back.Rotated(Vector3.Up, i * Mathf.Tau / 36), 5, false);   // from inside the town, too
            Check($"{runs} charges at up to {fastest:0.0} m a second in the open: {met} met something solid, {slips} went through", slips == 0 && met > 60 && fastest > 11);
            runs = met = 0; _dungeon.Visible = true; _world.Below = 1;
            for (var room = 0; room < 5; room++) for (var i = 0; i < 32; i++) await Charge(_dungeon.Middle(room) + new Vector3(1.5f, 0, room == 4 ? 4 : 0), Vector3.Back.Rotated(Vector3.Up, i * Mathf.Tau / 32), 1.6f, true);
            Check($"{runs} charges in the dungeon: {met} met a wall, {slips} went through", slips == 0 && met > 60);
        }
        if (Wants("bodies"))
        {
            // Acid lies where a Venom Slime has gone in a fight, and what follows it is poisoned.
            async System.Threading.Tasks.Task<Creature> Meets(string race, string form, float gap) { _race = race; await Again(); _fight.Life.FormsTaken.Add(form); _fight.Life.Hp = Full(); var foe = First(Kind.Boar); Stand(foe.Position + new Vector3(0, 0, -gap), 0); foe.Foe.Hp = 1e6; return foe; }
            var boar = await Meets("slime", "venom_slime", 3); boar.Provoke(); var most = 0; var ill = false; await Run(8, () => new Intent { Move = -To(boar.Position) }, () => { most = Math.Max(most, _patchesSeen.Count(p => _fight.IsPool(p.Key))); ill |= _fight.Ails(boar.Foe).Contains("poison"); return false; }, heal: true);
            boar.Forget(); _fight.Advance(20); await Run(0.2f); Check($"leaves up to {most} pools, poisons the boar behind {ill}, {_patchesSeen.Count} left after the fight", most >= 4 && ill && _patchesSeen.Count == 0);

            // After a kill a Shadowblade is gone for three seconds.
            boar = await Meets("goblin", "goblin_shadowblade", 2.5f); boar.Provoke(); await Run(0.3f, heal: true); _fight.Engage(boar.Foe); var small = new Foe { Def = _content.Creatures["dire_boar"], Level = 1, Lf = 1, Hp = 1, MaxHp = 1 }; _fight.Engage(small); while (_fight.StartSwing() is null) await Run(Beat, heal: true); _fight.SwingLands(small); _blows.Clear(); var gone = _fight.Unseen;
            await Run(2.7f, heal: true); var none = _blows.Values.Sum(); var says = _hud.State; await Run(6, heal: true); Check($"vanishes {gone}: {none} blows in three seconds, {_blows.Values.Sum()} in the six after, \"{says}\"", gone && none == 0 && _blows.Values.Sum() > 0 && says.Contains("Unseen"));

            // An arrow let go too far to the side, with and without the form for it.
            var hits = new List<bool>(); foreach (var form in new[] { "wood_elf", "gale_archer" })
            {
                boar = await Meets("elf", form, 12); _fight.Life.Belongings!.Main = new Gear { Kind = "bow", Material = "oak", Quality = "standard", Condition = 1 }; await Run(0.2f); var hp = boar.Foe.Hp; var aside = To(boar.Position).Rotated(Vector3.Up, Mathf.DegToRad(40)); var once = false;
                await Run(2.5f, () => { var shoots = !once; once = true; return new Intent { Aim = aside, Attack = shoots }; }); hits.Add(boar.Foe.Hp < hp);
            }
            Check($"an arrow aimed 40 degrees beside a boar hits it {hits[0]}, a Gale Archer's {hits[1]}", !hits[0] && hits[1]);
        }
        GD.Print(bad == 0 ? "Every evolution works." : $"{bad} went wrong."); Closing.Quit(GetTree(), bad == 0 ? 0 : 1);
    }

    /// <summary>Needs "--fixed-fps 30"; "--only=human,moments" for some: a race's name for its page and its new life, "moments" for the sequence step by step, "place" for a place to find.</summary>
    private async void TakeEvolutionShots()
    {
        Directory.CreateDirectory(_evolutionShots!); var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(','); bool Wants(string part) => only is null || only.Contains(part);
        async System.Threading.Tasks.Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async System.Threading.Tasks.Task Save(string name) { RenderingServer.RenderLoopEnabled = true; await Frames(2); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_evolutionShots!, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false; }
        async System.Threading.Tasks.Task Run(float seconds, Func<Intent>? want = null) { for (var t = 0f; t < seconds; t += 1 / 30f) { Tick(1 / 30f, want?.Invoke() ?? new Intent()); await Frames(1); } }
        RenderingServer.RenderLoopEnabled = false; await Frames(5);
        if (Wants("place")) { BeginLife(Holding(null)); var at = _places.At(Places.All[1]); Stand(_world.On(at.X - 1.5f, at.Z - 2.6f), 0.5f); await Run(1); await Save("place-mill-hill"); }
        foreach (var id in _content.Config.Assumed.Slice.Races)
        {
            if (!Wants(id)) continue;
            _race = id; BeginLife(Holding(null)); MakeReady(); await Run(3.2f); await Save($"{id}-ready"); await Run(1 / 30f, () => new Intent { Evolve = true }); await Run(0.4f); await Save($"{id}-page");
            var (form, button) = _tree!.Open.First(); button.EmitSignal(BaseButton.SignalName.Pressed); button.EmitSignal(BaseButton.SignalName.Pressed);
            foreach (var moment in Wants("moments") ? new[] { 0.7f, 1.6f, 2.3f, 3.1f, 3.5f, 3.72f, 4.0f, 4.9f, 5.8f } : [2.3f, 3.1f, 4.9f]) { while (_change is { } c && c.Age < moment) await Run(1 / 30f); await Save($"{id}-{form}-{moment:0.00}"); }
            while (_change is not null) await Run(1 / 30f); await Run(1.5f); await Save($"{id}-{form}-after");
        }
        Closing.Quit(GetTree());
    }
}
