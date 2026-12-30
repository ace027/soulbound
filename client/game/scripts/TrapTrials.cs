using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--traps": lays traps, lets boars and raiders walk into them, takes them up, steps into the raiders' own, makes Spike Traps, saves and comes back, and prints what worked. "--trap-shots=FOLDER" saves pictures of it.</summary>
public partial class Main
{
    private bool _tryTraps;
    private string? _trapShots;

    private async void TryTraps() { try { Closing.Quit(GetTree(), await PlayTraps()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlayTraps()
    {
        var bad = 0; var shots = _trapShots; void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) break; await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); } }
        async Task Once(Intent want) { await Run(Beat, () => want); await Run(0.1f); }
        async Task Save(string name)
        {
            if (shots is null || OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',') is { } only && !only.Contains(name)) return;
            Directory.CreateDirectory(shots); GetViewport().Disable3D = false; RenderingServer.RenderLoopEnabled = true; for (var i = 0; i < 5; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(shots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false; GetViewport().Disable3D = true;
        }
        if (shots is not null) { RenderingServer.RenderLoopEnabled = false; GetViewport().Disable3D = true; }   // as in the taming trial
        double Full() => LifeEngine.Derive(_fight.Life).MaxHp; int Has(string id) => _fight.Life.Belongings!.Goods.TryGetValue(id, out var n) ? n : 0; void Give(string id, int many) => _fight.Life.Belongings!.Goods[id] = many; double Deeds() => _fight.Life.Counter(LiveCounters.TargetsTrapped);
        _chance = new SavedLuck(3); BeginLife(Holding(null)); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); _world.Hold = new SkyNow(12, Weather.Clear, Weather.Clear, 1); await Run(0.3f);
        var home = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0); var field = home.Position; var away = field + new Vector3(180, 0, 0); foreach (var c in _creatures) if (c.Room < 0 && c.Position.DistanceTo(field) < 80) c.MoveTo(c.Position + new Vector3(180, 0, 0));
        void Fresh(Vector3 where, float yaw = 0) { _fight.Sneak(false); _fight.Advance(20); _fight.Life.Hp = Full(); _fight.Dangers?.Clear(); _player.Place(_world.On(where.X, where.Z), yaw); _camera.Yaw = yaw; }
        async Task<Creature> Bring(float meters) { home.Reset(); home.MoveTo(_player.Position + _player.Facing * meters); await Run(Beat); return home; }
        async Task Calm() { home.Forget(); home.MoveTo(away); await Run(25, until: () => !_fight.InFight); }

        // Laying one.
        _fight.Life.Belongings!.Goods.Clear(); Give("snare", 6); Fresh(field); await Run(0.2f); Check($"a snare is at hand: {_fight.AtHand}", _fight.AtHand == "snare");
        await Once(new Intent { Take = true }); Check($"the hands are on it: {_fight.HandlingShare:P0}", _fight.Handling is not null && _fight.Traps.Count == 0 && Has("snare") == 6); await Run(1); await Save("laying"); await Run(0.2f, () => new Intent { Move = Vector3.Right }); await Run(3); Check("walking off leaves it undone, and nothing is lost", _fight.Traps.Count == 0 && Has("snare") == 6);
        Fresh(field); await Once(new Intent { Take = true }); await Run(3.2f); Check("after three seconds it lies there", _fight.Traps.Count == 1 && Has("snare") == 5 && _trapLooks.Count >= 1); await Run(1, () => new Intent { Move = _player.Facing * 0.6f }); Check("its owner walks over it", _fight.Traps.Count == 1 && !_fight.Rooted); Fresh(field); await Run(0.2f); await Save("laid");
        Check($"it is offered: {_hud.Offered}", _hud.Offered == "Take up the Snare"); await Once(new Intent { Use = true }); await Run(2.2f); Check("and can be taken up again", _fight.Traps.Count == 0 && Has("snare") == 6);

        // A boar walks into it.
        await Once(new Intent { Take = true }); await Run(3.2f); var trap = _fight.Traps[0]; var boar = await Bring(9); boar.Yaw = _player.Yaw + Mathf.Pi; boar.Provoke(); var moved = 0f; await Run(6, until: () => _fight.Traps.Count == 0); Check("the first foe that steps on it is caught", _fight.Traps.Count == 0 && _fight.Ails(boar.Foe).Contains("bind") && _fight.InFight && Deeds() == 1); var spot = boar.Position; await Run(0.25f); await Save("caught");
        var hp = boar.Foe.Hp; await Run(1.2f, () => new Intent { Move = -_player.Facing }); moved = ((boar.Position - spot) with { Y = 0 }).Length(); Check($"it can't leave the spot: {moved:0.0} m in {1.4:0.0} s", moved < 0.8f && hp == boar.Foe.MaxHp); await Run(3, () => new Intent { Move = -_player.Facing }); Check("then it comes on", ((boar.Position - spot) with { Y = 0 }).Length() > 1.5f);
        await Once(new Intent { Take = true }); Check("nobody lays traps in a fight", _fight.Handling is null); await Calm();
        Fresh(field); await Run(0.2f); await Once(new Intent { Take = true }); await Run(3.2f); _fight.StepsOn(_fight.Traps[0], boar.Foe); Check("the same creature again counts for nothing", Deeds() == 1 && _fight.Traps.Count == 0); await Calm();

        // One that minds its own business.
        for (var i = 0; i < 4; i++) { Fresh(field + new Vector3(i * 3, 0, 0)); await Run(0.2f); await Once(new Intent { Take = true }); await Run(3.2f); } Check($"three lie at once, the oldest is gone: {string.Join(" ", _fight.Traps.Select(t => $"{t.X - field.X:0}"))}", _fight.Traps.Count == 3 && _fight.Traps[0].X - field.X > 2 && Has("snare") == 0);

        // Saved and opened again.
        async Task Again() { var bytes = Now().Write(_content); var age = _world.Age; _away = 0; PickUpFrom(SavedGame.Read(_content, bytes)); for (var i = 0; i < 8; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); for (var i = 0; i < 8 && _resuming is not null; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); _world.Age = age; }
        var theirs = _snares[0]; theirs.Set = false; var before = Told(); await Again(); Check("a saved game comes back with every trap", Told() == before && _fight.Traps.Count == 3 && !_snares[0].Set && _snares.Skip(1).All(s => s.Set)); await Run(0.3f); Check("and they are seen", _trapLooks.Count >= 3);
        home = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0);

        // Trap Making and its trap.
        Check("without Trap Making nobody makes a Spike Trap, but anyone a Snare", _fight.CanMake(_content.Recipes["spike_trap"]) == WorkUse.Unknown && _fight.CanMake(_content.Recipes["snare"]) == WorkUse.Lacking);
        Fresh(field); _fight.Life.Bump(LiveCounters.TargetsTrapped, 13); boar = await Bring(7); boar.MoveTo(Spot(_fight.Traps[^1])); await Run(1, until: () => _fight.Traps.Count == 2); Check($"the fifteenth is caught: {Deeds():0}", Deeds() == 15); boar.Foe.Hp = 1; await Calm(); Check("Trap Making comes with the end of the fight", _fight.Life.Skills.ContainsKey("trap_making"));
        Give("iron", 1); Give("oak", 1); var bench = _stations.All.First(s => s.Id == Crafting.Workbench); Stand(bench.At + new Vector3(0, 0, 1.4f), Mathf.Pi); await Run(0.3f); await Once(new Intent { Use = true }); Check("at a workbench", _craft is not null); await Save("bench"); var came = _fight.StartWork("spike_trap"); await Run(62, until: () => _fight.Work is null); var made = _fight.Life.Belongings!.Goods.Keys.FirstOrDefault(k => k.StartsWith("spike_trap")); Check($"three Spike Traps come of iron and oak: {came}, {(made is null ? "none" : $"{_content.Name("material", made)} x{Has(made)}")}", made is not null && Has(made) == 3); if (_craft is not null) CloseCraft(); if (made is null) return 1;
        _fight.GatherTraps(); _fight.Life.Belongings.Goods.Remove("snare"); Fresh(field); await Run(0.2f); await Once(new Intent { Take = true }); await Run(3.2f); await Save("spikes"); boar = await Bring(9); boar.Provoke(); hp = boar.Foe.Hp; await Run(6, until: () => _fight.Traps.Count == 0); await Run(0.1f); Check($"it strikes and holds: {hp - boar.Foe.Hp:0.0} of {hp:0}", _fight.Traps.Count == 0 && boar.Foe.Hp < hp && _fight.Ails(boar.Foe).Contains("bind")); await Save("struck"); await Calm();

        // The raiders' own, at their camp.
        theirs = _snares[1]; _fight.Life.Belongings!.Goods.Remove("snare"); var on = Spot(theirs.Trap); theirs.Set = true; Fresh(on + new Vector3(0, 0, 14)); await Run(0.3f); Check("from far away nobody sees it", !_trapLooks[theirs.Trap].Visible); foreach (var c in theirs.Owners) c.MoveTo(c.Position + new Vector3(60, 0, 0)); Fresh(on + new Vector3(0, 0, 6), Mathf.Pi); await Run(0.4f); Check("from eight meters they do", _trapLooks[theirs.Trap].Visible); await Save("theirs");
        Fresh(on + new Vector3(0, 0, 1.6f), Mathf.Pi); await Run(0.2f); Check($"it can be taken: {_hud.Offered}", _hud.Offered == "Take the raiders' Snare"); await Once(new Intent { Use = true }); await Run(2.2f); Check("and then it is the player's", !theirs.Set && Has("snare") == 1);
        theirs = _snares[2]; on = Spot(theirs.Trap); theirs.Set = true; var raider = theirs.Owners[0]; Fresh(on + new Vector3(0, 0, 3), Mathf.Pi); raider.Reset(); raider.MoveTo(on + new Vector3(0, 0, -16)); var full = _fight.Life.Hp; await Run(1.5f, () => new Intent { Move = Vector3.Forward }, () => !theirs.Set); await Run(0.1f); Check("whoever steps into it is held, unhurt, and the raiders come", !theirs.Set && _fight.Rooted && _fight.Life.Hp == full && raider.Angry); await Save("held");
        spot = _player.Position; await Run(1.6f, () => { _fight.Life.Hp = Full(); return new Intent { Move = Vector3.Back }; }); Check($"for two seconds: {_player.Position.DistanceTo(spot):0.0} m", _player.Position.DistanceTo(spot) < 0.4f); await Run(1.2f, () => { _fight.Life.Hp = Full(); return new Intent { Move = Vector3.Back }; }); Check("then they are free", _player.Position.DistanceTo(spot) > 1);
        foreach (var c in theirs.Owners) { c.Forget(); } Fresh(field); await Run(25, until: () => !_fight.InFight); raider.Foe.Hp = 0; await Run(0.2f); raider.Reset(); await Run(0.2f); Check("when one of them comes back, so does the snare", theirs.Set); Check("but not the one that was taken", !_snares[1].Set); _world.Age += _world.Days.DayMinutes * 60; await Run(0.2f); Check("that one takes a day more", _snares[1].Set);

        // A camp in the wide land.
        if (_world.Wide is { } land && _herds is { } herds)
        {
            var camp = land.Life.Groups.Where(g => land.Life.Snares.Count(s => s.Group == g.Number) == 3 && g.Creature == "goblin_raider").MinBy(g => land.Here(g.X, g.Z).DistanceTo(Land.Town))!; var middle = land.Here(camp.X, camp.Z); var laid = land.Life.Snares.Where(s => s.Group == camp.Number).ToList();
            async Task To(float off) { _player.Place(_world.On(middle.X, middle.Y + off), 0); for (var i = 0; i < 600 && !_world.Far!.Solid(_player.Position); i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); _player.Place(_world.On(middle.X, middle.Y + off), 0); await Run(0.8f); }
            RaidersSnare[] Here() => [.. _snares.Where(s => s.Herd == camp.Number)]; void Peace() { foreach (var c in _creatures) if (c.Mind.Herd >= 0) { c.Forget(); c.MoveTo(new Vector3(middle.X, 0, middle.Y + 60) is var far ? _world.On(far.X, far.Z) : default); } _fight.Life.Hp = Full(); }
            async Task Take(RaidersSnare s) { Peace(); await Run(25, until: () => !_fight.InFight); var it = Spot(s.Trap); _player.Place(_world.On(it.X, it.Z + 1.4f), Mathf.Pi); await Run(0.2f); await Once(new Intent { Use = true }); for (var i = 0; i < 24 && s.Set; i++) { await Run(0.1f); } }
            await To(400); Check("nobody keeps a camp far away", Here().Length == 0); await To(120); Check($"the nearest camp has its three snares: {camp.Count} raiders at {middle.Round()}", Here().Length == 3 && Here().All(s => s.Set) && Here().Select(s => new Vector2((float)s.Trap.X, (float)s.Trap.Z)).Zip(laid, (a, b) => a.DistanceTo(land.Here(b.X, b.Z))).All(d => d < 0.01f));
            _fight.Life.Belongings.Goods.Remove("snare"); foreach (var s in _snares) s.Back = 0; await Take(Here()[0]); Check($"one can be taken: {Has("snare")} in the bag", !Here()[0].Set && Has("snare") == 1);
            Peace(); await Run(25, until: () => !_fight.InFight); var in_ = Here()[1]; var step = Spot(in_.Trap); _player.Place(_world.On(step.X, step.Z + 2.5f), Mathf.Pi); await Run(1.5f, () => new Intent { Move = Vector3.Forward }, () => _fight.Rooted); Check("and stepped into", _fight.Rooted && !in_.Set);
            Peace(); await Run(25, until: () => !_fight.InFight && !_fight.Rooted); before = Told(); await Again(); Check("a saved game knows which of them are gone", Told() == before && Here().Select(s => s.Set).SequenceEqual([false, false, true])); await To(400); await To(120); Check("and so does whoever comes back", Here().Select(s => s.Set).SequenceEqual([false, false, true]));
            foreach (var c in OfHerd(camp.Number).ToList()) { _herds!.Loses(camp.Number, _world.Age); _creatures.Remove(c); c.QueueFree(); } await To(400); _world.Age += WorldLife.ReturnsAfterMinutes(_content, camp.Creature) * 60 + 1; await To(120); await Run(0.2f); Check($"with the camp comes back the one that was stepped into, not the one that was taken: {string.Join(" ", Here().Select(s => s.Set))}", OfHerd(camp.Number).Count() == camp.Count && Here().Select(s => s.Set).SequenceEqual([false, true, true]));
            var most = _content.Config.Spec.Traps.TheirsADay; for (var i = 1; i < most; i++) _sprung[(-i - 1, 0)] = (false, _world.Age + 1000); var had = Has("snare"); await Take(Here()[1]); Check($"the sixth of a day falls apart: {Has("snare")} in the bag", !Here()[1].Set && Has("snare") == had && TakenToday == most + 1); for (var i = 1; i < most; i++) _sprung.Remove((-i - 1, 0));
            await To(400); _world.Age += _world.Days.DayMinutes * 60; await To(120); Check("a day later the first is there again, the other only with the next camp", Here()[0].Set && !Here()[1].Set); Fresh(field); await Run(1);
        }

        // The dungeon's first room, and a leap over one.
        Descend(); var den = _snares.Last(s => s.Owners.All(c => c.Room == 0)); on = Spot(den.Trap); foreach (var c in den.Owners) { c.Forget(); c.Foe.Hp = 0; } await Run(0.3f); den.Set = true; Stand(on + new Vector3(0, 0, -3), 0); await Run(0.4f); await Save("dungeon"); var leapt = false; await Run(1.4f, () => { var jump = !leapt && _player.Position.DistanceTo(on) < 1.7f; leapt |= jump; return new Intent { Move = Vector3.Back, Sprint = true, Jump = jump }; }); Check($"whoever leaps over it isn't caught: {_player.Position.Z - on.Z:0.0} m past", den.Set && _player.Position.Z > on.Z + 1);
        GD.Print(bad == 0 ? "All of the traps work." : $"{bad} failed."); return bad == 0 ? 0 : 1;
    }
}
