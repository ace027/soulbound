using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--water": swims, dives, nearly drowns and drowns in the deep stretch of the river, falls into it, walks its bottom as a Dwarf, and prints what worked. "--water-shots=FOLDER" saves pictures of it.</summary>
public partial class Main
{
    private bool _tryWater;
    private string? _waterShots;

    private async void TryWater() { try { Closing.Quit(GetTree(), await PlayWater()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlayWater()
    {
        var bad = 0; var shots = _waterShots; void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) break; await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); } }
        async Task Save(string name)
        {
            if (shots is null) return;
            Directory.CreateDirectory(shots); RenderingServer.RenderLoopEnabled = true; for (var i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(shots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false;
        }
        if (shots is not null) RenderingServer.RenderLoopEnabled = false;
        double Full() => LifeEngine.Derive(_fight.Life).MaxHp; double Deeds(string id) => _fight.Life.Counter(id);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); _world.Hold = new SkyNow(12, Weather.Clear, Weather.Clear, 1); await Run(0.3f);
        var line = _world.Land.River; var at = Enumerable.Range(1, line.Count - 2).MinBy(i => line[i].DistanceTo(Land.Deep)); var middle = line[at]; var along2 = (line[at + 1] - line[at - 1]).Normalized();
        var along = new Vector3(along2.X, 0, along2.Y); var across = new Vector3(-along.Z, 0, along.X); var mid = _world.On(middle.X, middle.Y); var level = _world.Water(mid);
        foreach (var c in _creatures) if (c.Room < 0 && c.Position.DistanceTo(mid) < 70) c.MoveTo(c.Position + new Vector3(0, 0, -200));
        void Fresh(Vector3 where) { _fight.Sneak(false); _fight.Wade(false, false); _fight.Advance(20); _fight.Life.Hp = Full(); _player.Place(where, 0); }
        Vector3 Bank(float side) => _world.On(mid.X + across.X * 13 * side, mid.Z + across.Z * 13 * side);
        // Turning at the ends keeps a long swim inside the deep stretch.
        var way = 1f; Vector3 Along() { var gone = (_player.Position - mid).Dot(along); if (gone > 18) way = -1; if (gone < -18) way = 1; var off = (_player.Position - mid).Dot(across); return (along * way - across * off * 0.1f).Normalized(); }

        GD.Print($"The deep stretch: {level - mid.Y:0.0} m of water");
        Fresh(Bank(1)); await Run(6, () => new Intent { Move = -across }, () => _fight.Afloat); await Run(0.6f, () => new Intent { Move = -across }); var gap = level - _player.Position.Y;
        Check($"walking in ends in swimming, head out: feet {gap:0.00} m under", _fight.Afloat && !_fight.Under && Math.Abs(gap - _player.Shoulders) < 0.05f); await Save("swimming");
        await Run(1.5f, () => new Intent { Move = Along() }); Check($"swimming goes {_player.Speed:0.0} m/s", Math.Abs(_player.Speed - 2.6f) < 0.15f);
        await Run(2, () => new Intent { Move = Along(), Sprint = true }); Check($"fast swimming goes {_player.Speed:0.0} m/s and tires: {_fight.Effort.Stamina:0}", Math.Abs(_player.Speed - 3.9f) < 0.2f && _fight.Effort.Stamina < 95);
        await Run(30, () => new Intent { Move = Along(), Sprint = true }, () => _fight.Effort.Exhausted); await Run(0.6f, () => new Intent { Move = Along(), Sprint = true }); Check($"until the body is exhausted: {_player.Speed:0.0} m/s", _fight.Effort.Exhausted && _player.Speed < 2.8f);
        var swum = Deeds(LiveCounters.MetersSwum); Check($"{swum:0} m count as swum", swum > 50);
        var here = _player.Position.Y; await Run(0.3f, () => new Intent { Guard = true, Jump = true, Dodge = true, Sneak = true }); Check("no guard, no dodge, no jump and no sneaking", !_fight.Guarding && !_fight.Dodging && !_fight.Sneaking && _player.Position.Y < here + 0.1f);
        await Run(0.2f, () => new Intent { Attack = true }); Check("a sword still swings", _player.Attacking); await Run(1.5f);

        Fresh(mid); await Run(3, until: () => _fight.Afloat && !_fight.Under); Check("a body in the deep comes up", _fight.Afloat && !_fight.Under);
        await Run(6, () => new Intent { Dive = true }); Check($"diving: {level - _player.Position.Y:0.0} m down, {_hud.Gasp}", _fight.Under && _fight.Effort.Breath is < 26 and > 23); await Save("diving");
        await Run(8, until: () => _fight.Effort.Breath >= _fight.Effort.MostBreath); Check("air comes back at the top", !_fight.Under && _hud.Gasp == "");
        await Run(1, () => new Intent { Dive = true }); await Run(60, () => new Intent { Dive = true }, () => _fight.Life.Hp < Full() * 0.73); Check($"out of breath it hurts: {_hud.Gasp}", _fight.Effort.Breath <= 0); await Save("drowning");
        await Run(4, until: () => !_fight.Under); await Run(0.2f); Check("coming up alive counts as nearly drowned", Deeds(LiveCounters.NearlyDrowned) == 1);
        _fight.Life.Hp = Full(); await Run(8); await Run(60, () => new Intent { Dive = true }, () => _fight.Life.Hp < Full() * 0.73); await Run(4, until: () => !_fight.Under); await Run(0.2f); Check("but only once a day", Deeds(LiveCounters.NearlyDrowned) == 1);
        _fight.Life.Hp = Full() * 0.1; await Run(60, () => new Intent { Dive = true }, () => _fallen is not null); Check("drowning can end a life", _fight.Fallen && _fight.KilledBy is null && _fight.EndedBy == DeathCause.Drowning); _fight.Revive(); Rescue(); await Run(4); Check($"a revival brings the breath back", !_fight.Fallen && _fight.Effort.Breath > 25);

        Fresh(mid); await Run(3); await Run(9, () => new Intent { Move = across }, () => !_fight.Deep); await Run(1.2f, () => new Intent { Move = across }); Check($"the bank is easy to climb: {_player.Speed:0.0} m/s, {_player.Depth:0.0} m deep, {(_player.Position - mid).Dot(across):0.0} m from the middle", !_fight.Deep && _player.Speed > 4.8f);
        foreach (var (meters, share) in new[] { (12f, 0.0), (18f, 0.3) }) { Fresh(mid); await Run(3); _fight.Life.Hp = Full(); _player.Carry(mid with { Y = level + meters }); await Run(5, until: () => _fight.Afloat); await Run(0.1f); var took = 1 - _fight.Life.Hp / Full(); Check($"a fall of {meters:0} m into it takes {took:P0}", Math.Abs(took - share) < 0.03); if (share == 0) await Save("splash"); await Run(3, until: () => !_fight.Under); Check("and the body comes up again", !_fight.Under); }

        Fresh(mid); await Run(2); _fight.Life.Bump(LiveCounters.MetersSwum, 5000 - Deeds(LiveCounters.MetersSwum) - 8); await Run(6, () => new Intent { Move = Along() }); Check("5 km teach Swimming", _fight.Life.Skills.ContainsKey("swimming")); Check($"which goes {_player.Speed:0.0} m/s", Math.Abs(_player.Speed - 3.12f) < 0.15f);
        _fight.Life.Skills["water_breathing"] = new SkillState { Id = "water_breathing" }; await Run(5, () => new Intent { Dive = true }); Check("with Water Breathing nobody runs out of air", _fight.Under && _hud.Gasp == "");

        var boar = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0); Fresh(mid); await Run(3); boar.Reset(); boar.MoveTo(Bank(1)); boar.Provoke(); _fight.Engage(boar.Foe); await Run(4, until: () => !boar.Angry && !_fight.InFight); var near = new Vector2(boar.Position.X, boar.Position.Z); Check($"a boar stays out of the deep: {_world.Land.NearRiver(near).Gap:0.0} m from its middle", _world.Land.NearRiver(near).Gap > 5); boar.Forget(); boar.MoveTo(mid + new Vector3(0, 0, -200));

        _race = "dwarf"; BeginLife(Holding(null)); await Run(0.3f); Fresh(Bank(1)); await Run(6, () => new Intent { Move = -across }, () => _fight.Deep); Check("a Dwarf sinks", _fight.Deep && !_fight.Afloat); await Run(1.2f, () => new Intent { Move = -across }); Check($"and walks the bottom at {_player.Speed:0.0} m/s: {_hud.Gasp}", Math.Abs(_player.Speed - 2.6f) < 0.2f && _fight.Under && _player.Position.Y < level - 2); await Save("bottom");
        Fresh(_world.On(mid.X + along.X * 8, mid.Z + along.Z * 8)); await Run(1);   // a rock lies on the straight way
        await Run(9, () => new Intent { Move = across }, () => !_fight.Deep); Check($"and walks out again: {_player.Depth:0.00} m deep, {(_player.Position - mid).Dot(across):0.0} m from the middle, {_player.Speed:0.0} m/s", !_fight.Deep && !_fight.Under);
        GD.Print(bad == 0 ? "All of the water works." : $"{bad} failed."); return bad == 0 ? 0 : 1;
    }
}
