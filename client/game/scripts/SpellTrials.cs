using System;
using System.IO;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--magic": learns a spell and throws them in the real world, with its walls, doors and safe ground, and prints what worked. "--spell-shots=FOLDER": pictures of the page, the spells and the bar; needs "--fixed-fps 60", and "--only=page" picks some.</summary>
public partial class Main
{
    private async void TryMagic()
    {
        try { await PlayMagic(); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); }
    }

    private async System.Threading.Tasks.Task PlayMagic()
    {
        var bad = 0;
        async System.Threading.Tasks.Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        async System.Threading.Tasks.Task<bool> Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null)
        {
            for (var t = 0f; t < seconds; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) return true; await Frame(); }
            return until is null;
        }
        void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        void Fill() { _fight.Life.Motes = _fight.MaxMotes; _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp; }
        void Calm() { foreach (var c in _creatures) c.Forget(); _fight.Advance(30); Fill(); }
        int Slot(string id) => _fight.SkillBar.ToList().IndexOf(id) + 1;
        // One cast, watched until whatever left the hand is gone.
        async System.Threading.Tasks.Task<bool> Cast(string id, Vector3 aim = default) { var before = _cast; Fill(); await Run(3, () => new Intent { Skill = _cast == before ? Slot(id) : 0, Aim = aim }, () => _cast > before && _bolts.Flying == 0); return _cast > before; }
        Vector3 Below(float x, float z) => _dungeon.GlobalPosition + new Vector3(x, 0, z); Vector3 To(Vector3 there) => ((there - _player.Position) with { Y = 0 }).Normalized();
        await Frame(); await Frame(); await Run(0.2f);

        // Learning, in peace and at nobody.
        Check("nothing to cast before a spell is chosen", _fight.SkillBar.Count == 0);
        await Run(Beat, () => new Intent { Weave = true }); Check($"the page offers {_weaving?.Open.Count} spells", _weaving?.Open.Count == 6 && _weaving.Pieces.Count == _fight.Weavable.Count); _weaving!.Pieces["magma_bolt"].GrabFocus(); Check($"one that takes a higher rank says so and can't be taken up: {_weaving.Told}", !_weaving.Open.ContainsKey("magma_bolt") && _weaving.Told.Contains("rank 2")); Check($"no button's words reach past its edge", Ui.Spilling(_weaving).Count == 0); var age = _world.Age; await Run(0.5f); Check("the world waits while it is open", _world.Age == age);
        _weaving!.Open["ember_bolt"].EmitSignal(BaseButton.SignalName.Pressed); Check("a press takes it up and closes the page", _weaving is null && _fight.Learning == "ember_bolt" && Slot("ember_bolt") == 1);
        Stand(_world.On(60, 40), 0); await Run(0.2f); Fill(); var motes = _fight.Life.Motes;
        await Run(0.8f, () => new Intent { Skill = _fight.Casting ? 0 : 1 }); var began = _fight.Casting; await Run(Beat, () => new Intent { Dodge = true, Move = Vector3.Back }); await Run(1.5f); Check("a dodge breaks it off: nothing counted, nothing paid", began && _fight.CastsOf("ember_bolt") == 0 && _cast == 0 && _fight.Life.Motes >= motes);
        for (var i = 1; i <= 5; i++) { var clock = _fight.Time; await Cast("ember_bolt"); if (i == 1) Check($"a cast by hand takes {_fight.Time - clock:0.0} s and costs {_fight.MaxMotes - _fight.Life.Motes:0.0} motes, less what flowed back", _fight.Life.Motes < _fight.MaxMotes - 3 && _fight.CastsOf("ember_bolt") == 1); Check($"after cast {i} known {_fight.Life.Skills.ContainsKey("ember_bolt")}", _fight.Life.Skills.ContainsKey("ember_bolt") == (i == 5)); }
        Check("it keeps its place on the bar, and learning is over", _fight.Learning is null && Slot("ember_bolt") == 1); var quick = _fight.Time; await Run(1, () => new Intent { Skill = 1 }, () => _cast == 6); Check($"now it leaves the hand in {_fight.Time - quick:0.00} s", _fight.Time - quick < 0.5); await Run(1.5f);
        TrainSpells(_fight.Life);

        // Each of them on a boar.
        var boar = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0); var field = boar.Position;
        foreach (var id in new[] { "ember_bolt", "tide_bolt", "radiant_bolt" })
        {
            Calm(); boar.MoveTo(field); boar.Foe.Hp = 400; Stand(field + new Vector3(0, 0, -11), 0); var burned = 0; void Count(Foe? f, string e, double d) => burned++; _fight.Harmed += Count; var at = boar.Position; var far = 0f; var hp = 400.0;
            var before = _cast; await Run(3, () => new Intent { Skill = _cast == before ? Slot(id) : 0 }, () => (hp = boar.Foe.Hp) < 400); at = boar.Position; var way = To(at); var angry = boar.Angry; await Run(0.6f, until: () => { far = Math.Max(far, (boar.Position - at).Dot(way)); return false; });
            await Run(4.2f, until: () => { _fight.Life.Hp = 100; return false; }); _fight.Harmed -= Count;
            Check($"{id} hits for {400 - hp:0}, wakes it {angry}, moves it {far:0.0} m, burns {burned} times", hp < 400 && angry && (id == "tide_bolt" ? far > 1.6f : far < 1) && burned == (id == "ember_bolt" ? 4 : 0));
        }
        Calm(); boar.MoveTo(field); boar.Foe.Hp = 400; Stand(field + new Vector3(0, 0, -11), 0); await Run(2, () => new Intent { Skill = _bolts.Flying == 0 ? Slot("ember_bolt") : 0, Aim = To(boar.Position) }, () => boar.Foe.Hp < 400); boar.Foe.Hp = 0.1; await Run(2, until: () => !boar.Solid); Check("the burn alone can finish it, and it falls", !boar.Solid && !boar.Foe.Alive);

        // Two elements on the same boar, with another one beside it that is awake, and one that is calm.
        var beside = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0 && c != boar); var calm = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0 && c != boar && c != beside);
        async System.Threading.Tasks.Task Two(string first, string second, Action? between = null)
        {
            Calm(); boar.Reset(); boar.MoveTo(field); boar.Foe.Hp = 400; beside.Reset(); beside.MoveTo(field + new Vector3(2, 0, 1)); beside.Foe.Hp = 400; calm.Reset(); calm.MoveTo(field + new Vector3(-2, 0, 2)); Stand(field + new Vector3(0, 0, -11), 0);
            var marked = false; await Run(2, () => { Fill(); return new Intent { Skill = _bolts.Flying == 0 && !_fight.Casting ? Slot(first) : 0, Aim = To(boar.Position) }; }, () => _fight.MarkOn(boar.Foe) is not null || boar.Foe.Hp < 400); await Run(Beat * 2); marked = _hud.MarksShown.Count > 0; Check($"{first} leaves a sign over it: {string.Join(", ", _hud.MarksShown)}, and in its box: {_hud.FoeAils}", marked && _hud.FoeAils.Contains("Marked"));
            beside.MoveTo(boar.Position + new Vector3(2, 0, 1)); beside.Provoke(); calm.MoveTo(boar.Position + new Vector3(-2, 0, 2)); between?.Invoke(); var had = _reactions; await Run(2.4f, () => { Fill(); return new Intent { Skill = _bolts.Flying == 0 && !_fight.Casting ? Slot(second) : 0, Aim = To(boar.Position) }; }, () => _reactions > had); Check($"{second} after it sets off a reaction", _reactions == had + 1);
        }
        await Two("ember_bolt", "tide_bolt"); await Run(Beat * 2); Check($"steam: a cloud lies there ({_patchesSeen.Count}), the fire is out, and neither boar strikes", _patchesSeen.Count == 1 && !_fight.Ails(boar.Foe).Contains("burn") && beside.BlowIn is null); await Run(4.5f, () => { Fill(); return new Intent(); }); Check("and it is gone after a while", _patchesSeen.Count == 0);
        await Two("ember_bolt", "gale_bolt"); await Run(1.5f, () => { Fill(); return new Intent(); }); Check($"wildfire reaches the one beside it, down to {beside.Foe.Hp:0}, never the calm one", beside.Foe.Hp < 400 && calm.Foe.Hp >= calm.Foe.MaxHp && !calm.Angry);
        await Two("ember_bolt", "stone_bolt"); await Run(Beat * 2); Check("magma: the ground burns", _patchesSeen.Count == 1); await Run(5, () => { Fill(); return new Intent(); }); Check("and stops", _patchesSeen.Count == 0);
        calm.Reset(); beside.Reset(); boar.Reset(); Calm();

        // A blow in the middle of a cast.
        _fight.Life.Skills.Remove("radiant_bolt"); foreach (var c in _creatures) c.Forget(); _fight.Advance(30); _fight.Weave("radiant_bolt"); var other = _creatures.Last(c => c.Kind == Kind.Boar && c.Room < 0); Stand(other.Position + new Vector3(0, 0, -2.6f), 0); other.Provoke(); var threw = _cast; var broke = 0; _player.BrokeOff += () => broke++; var casts = _fight.CastsOf("radiant_bolt");
        await Run(8, () => { Fill(); return new Intent { Skill = other.BlowIn is < 0.6f ? Slot("radiant_bolt") : 0 }; }, () => broke > 0); Check("a blow breaks a cast off, and it doesn't count", broke == 1 && _fight.CastsOf("radiant_bolt") == casts && _cast == threw); TrainSpells(_fight.Life);

        // Nobody is struck from safe ground, from outside what they keep to, or from where they can't come near.
        Calm(); await Run(0.2f); other.Foe.Hp = other.Foe.MaxHp; other.MoveTo(_world.On(0, 14)); Stand(_world.On(0, 5), 0); await Cast("radiant_bolt", Vector3.Back); Check("a boar isn't hurt from the shrine", other.Foe.Hp >= other.Foe.MaxHp && !other.Angry);
        var mage = _creatures.First(c => c.Kind == Kind.Battlemage); mage.MoveTo(new Vector3(Land.Town.X, _world.Height(Land.Town.X, Land.Town.Y - Land.TownRadius + 5) + 0.1f, Land.Town.Y - Land.TownRadius + 5)); Stand(_world.On(mage.Position.X, mage.Position.Z - 12), 0); var outside = !World.InTown(_player.Position); await Cast("radiant_bolt", Vector3.Back); Check($"the Battlemage isn't hurt from outside the town ({outside})", outside && mage.Foe.Hp >= mage.Foe.MaxHp);
        var perch = Enumerable.Range(0, 1600).Select(i => _world.On(i % 40 * 8 - 160, i / 40 * 8 - 60)).FirstOrDefault(p => !_world.Safe(p) && p.Length() > 20 && ((_world.Clear(p, 0.7f) - p) with { Y = 0 }).Length() > 3.2f);
        if (perch != default) { other.Forget(); other.MoveTo(_world.Clear(perch, 0.7f)); Stand(perch, 0); Check($"a boar can't answer someone it can't come near, at {perch}", !other.CanAnswer); } else GD.Print("     no such perch in the open");

        Descend(); var guard = _dungeon.Guardian; Stand(Below(0, 40), 0); await Run(0.2f); var whole = guard.Foe.Hp; await Cast("radiant_bolt", Vector3.Back); guard.MoveTo(Below(0, 47)); await Cast("radiant_bolt", Vector3.Back); Check("the guardian isn't hurt from the hall", guard.Foe.Hp >= whole);
        Stand(Below(0, 46), 0); guard.MoveTo(Below(0, 54)); await Cast("radiant_bolt", Vector3.Back); Check($"but it is from inside its room: {guard.Foe.MaxHp - guard.Foe.Hp:0}", guard.Foe.Hp < guard.Foe.MaxHp);
        Calm(); var walled = _dungeon.All.First(d => d.Kind == Kind.Boar); Stand(Below(-8, 25), 0); walled.MoveTo(Below(-17.2f, 24.5f)); await Cast("radiant_bolt", To(walled.Position)); Check($"a bolt doesn't pass a wall, {walled.Position.DistanceTo(_player.Position):0.0} m away", walled.Foe.Hp >= walled.Foe.MaxHp);
        var leaks = 0; for (var turn = 0; turn < 16; turn++) { Calm(); foreach (var c in _dungeon.All) c.MoveTo(Below(0, 200)); Stand(Below(-9.4f, 21), 0); var way = Vector3.Back.Rotated(Vector3.Up, turn * Mathf.Tau / 16); _player.Yaw = Mathf.Atan2(way.X, way.Z); await Run(0.7f, () => new Intent { Skill = _fight.Casting ? 0 : Slot("tide_bolt"), Aim = way }, () => { foreach (var at in _bolts.Places) if (!_dungeon.Holds(at)) leaks++; return false; }); } Check($"thrown from a corner in 16 directions, none leaves the dungeon ({leaks})", leaks == 0);
        // How far a skill and the rank are, on both pages.
        var bolt = _fight.Life.Skills["ember_bolt"]; (bolt.Points, bolt.Level) = (31, 3); Calm(); await Run(Beat, () => new Intent { Weave = true }); _weaving!.Pieces["ember_bolt"].GrabFocus(); Check($"the page says how far a known spell is: {_weaving.Told}", _weaving.Told.Contains("Mastery 3 of 10") && _weaving.Told.Contains("31 of 45") && Ui.Spilling(_weaving).Count == 0); Check($"and how far the next rank is: {_weaving.Where}", _weaving.Where.Contains($"{LifeEngine.RankPoints(_fight.Life, "magic")} of 20") && _weaving.Where.Contains("rank 2")); _weaving.Close();
        OpenSkills(); _skills!.At("ember_bolt").GrabFocus(); Check($"so does the Skills page: {_skills.Mastery}", _skills.Mastery.Contains("Mastery 3 of 10") && _skills.Mastery.Contains("31 of 45")); _skills.Close(); if (_skills is not null) _skills.Close();
        GD.Print(bad == 0 ? "All of the magic works." : $"{bad} things went wrong."); Closing.Quit(GetTree(), bad == 0 ? 0 : 1);
    }

    private async void TakeSpellShots()
    {
        Directory.CreateDirectory(_spellShots!); var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        bool Wants(params string[] names) => only is null || names.Any(only.Contains);
        async System.Threading.Tasks.Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f && until?.Invoke() != true; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); } }
        async System.Threading.Tasks.Task Save(string name)
        {
            if (only is not null && !only.Contains(name)) return;
            RenderingServer.RenderLoopEnabled = true; Engine.TimeScale = 0; for (var i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_spellShots!, name + ".png")); Engine.TimeScale = 1; RenderingServer.RenderLoopEnabled = false;
        }
        var boar = _creatures[1]; int Slot(string id) => _fight.SkillBar.ToList().IndexOf(id) + 1; string? wanted = null; Intent Want() { var i = new Intent { Skill = wanted is null ? 0 : Slot(wanted) }; if (_fight.Casting) wanted = null; return i; }
        async System.Threading.Tasks.Task Face(float gap) { foreach (var c in _creatures) c.Forget(); await Run(0.2f); _fight.Advance(30); _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp; _fight.Life.Motes = _fight.MaxMotes; Stand(boar.Position + new Vector3(0, 0, -gap), 0); _camera.Yaw = 0.5f; _camera.Snap(_player.Position); boar.Foe.Hp = 60; await Run(0.5f); }
        RenderingServer.RenderLoopEnabled = false; await Run(0.5f);
        if (Wants("page", "hand", "learned"))
        {
            foreach (var id in new[] { "ember_bolt", "tide_bolt", "radiant_bolt" }) _fight.Life.Skills.Remove(id);
            _fight.Life.Counters[LiveCounters.Casts("tide_bolt")] = 2; TrainSpells(_fight.Life); _fight.Life.Skills.Remove("tide_bolt"); _fight.Life.Skills.Remove("ember_bolt");
            await Run(Beat, () => new Intent { Weave = true }); await Run(0.5f); await Save("page"); _weaving!.Open["tide_bolt"].EmitSignal(BaseButton.SignalName.Pressed); await Run(0.6f); _camera.Yaw = 0.7f; _camera.Snap(_player.Position);
            wanted = "tide_bolt"; await Run(1.1f, Want); await Save("hand"); _fight.Life.Counters[LiveCounters.Casts("tide_bolt")] = 4; await Run(1.5f, Want); await Save("learned"); TrainSpells(_fight.Life);
        }
        foreach (var id in new[] { "ember_bolt", "tide_bolt", "radiant_bolt" })
        {
            var name = id[..id.IndexOf('_')]; if (!Wants($"{name}-flight", $"{name}-hit", $"{name}-after")) continue;
            await Face(8); wanted = id; await Run(2, Want, () => _bolts.Flying > 0); await Run(0.1f, Want); await Save($"{name}-flight"); await Run(1, Want, () => boar.Foe.Hp < 60); await Run(0.05f, Want); await Save($"{name}-hit"); await Run(id == "ember_bolt" ? 1.0f : 0.3f, Want); await Save($"{name}-after");
        }
        foreach (var (name, first, second) in new[] { ("steam", "ember_bolt", "tide_bolt"), ("magma", "ember_bolt", "stone_bolt"), ("wildfire", "ember_bolt", "gale_bolt") })
        {
            if (!Wants($"{name}-mark", $"{name}-reacts", $"{name}-stays")) continue; TrainSpells(_fight.Life);
            await Face(8); boar.Foe.Hp = boar.Foe.MaxHp; wanted = first; await Run(3, Want, () => _fight.MarkOn(boar.Foe) is not null); await Run(0.3f, Want); await Save($"{name}-mark");
            _fight.Life.Motes = _fight.MaxMotes; wanted = second; var had = _reactions; await Run(3, Want, () => _reactions > had); await Run(0.15f, Want); await Save($"{name}-reacts"); await Run(0.8f, Want); await Save($"{name}-stays");
        }
        Closing.Quit(GetTree());
    }
}
