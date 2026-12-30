using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--towns": every town of a world stands, one can walk through each of its gates to the square, work there, and travel from shrine to shrine. "--town-shots=FOLDER" takes pictures of them.</summary>
public partial class Main
{
    private bool _tryTowns;
    private string? _townShots;
    private async void TryTowns() { try { await PlayTowns(); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task PlayTowns()
    {
        var bad = 0; var beats = 0; void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Frame() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
        async Task<bool> Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) return true; if (++beats % 4 == 0) await Frame(); } return until is null; }
        void Quiet() { foreach (var c in _creatures) c.Forget(); _fight.Advance(10); _fight.Advance(40); _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp; }
        async Task To(Vector2 at, float yaw = 0) { Stand(_world.On(at.X, at.Y), yaw); for (var i = 0; i < 8 || !_world.Far!.Solid(_player.Position); i++) { _towns.Step(0.02f, _player.Position, 0, false); await Frame(); } Stand(_world.On(at.X, at.Y), yaw); await Run(0.3f); }
        async Task Back(SavedGame game) { PickUpFrom(game); for (var i = 0; i < 400 && _resuming is not null; i++) await Frame(); Hold(false); }
        SavedGame Copy() => SavedGame.Read(_content, Now().Write(_content));
        async Task Shoot(string name) { if (_townShots is null) return; System.IO.Directory.CreateDirectory(_townShots); for (var i = 0; i < 5; i++) { _camera.Snap(_player.Position, _world); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); } GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_townShots, name + ".png")); GD.Print($"Saved {name}"); }
        string Beside(Vector2 at) { var ray = new PhysicsShapeQueryParameters3D { Shape = new SphereShape3D { Radius = 1.2f }, Transform = new Transform3D(Basis.Identity, _player.Position + Vector3.Up), CollisionMask = Feet.Ground }; return string.Join(", ", _player.GetWorld3D().DirectSpaceState.IntersectShape(ray).Select(h => ((Node)h["collider"]).GetPath().ToString())); }
        // Walking: always toward the next point, as fast as the legs go. A way that is shut shows by not getting nearer.
        async Task<bool> Walk(Vector2 to, float close = 1.5f)
        {
            float Gap() => new Vector2(_player.Position.X, _player.Position.Z).DistanceTo(to); var best = Gap(); var stuck = 0f;
            return await Run(best / 2 + 6, () => { var way = to - new Vector2(_player.Position.X, _player.Position.Z); if (Gap() < best - 0.2f) { best = Gap(); stuck = 0; } else stuck += Beat; return new Intent { Move = new Vector3(way.X, 0, way.Y).Normalized() }; }, () => Gap() < close || stuck > 3) && Gap() < close;
        }

        _chance = new SavedLuck(7); BeginLife(Holding(null)); await Frame(); await Run(0.6f); var land = _world.Wide!; var earth = land.Earth; var rules = _content.Config.Spec.Leylines; Vector2 Here(double x, double z) => land.Here(x, z);
        for (var i = 0; i < 1200 && !_chart!.IsCompleted; i++) await Frame(); await _chart!;

        // At the old wayshrine, before any other was seen.
        await To(new Vector2(0, 3.2f), Mathf.Pi); Quiet(); await Run(0.1f); Check($"at the wayshrine: \"{_hud.Offered}\"", _hud.Offered?.Contains("Follow the leylines") == true); await Run(Beat, () => new Intent { Use = true }); Check($"nowhere to go yet: {_map?.Side}", _map is { Ways.Count: 0 }); if (_map is not null) CloseMap(); await Run(0.1f);

        // Every town, on foot.
        var longest = new List<double>();
        foreach (var town in land.Towns.Where((_, i) => _townShots is null || i < 2))
        {
            var id = town.Place.Id; var middle = Here(town.Place.X, town.Place.Z); var shrine = Here(town.TheShrine.X, town.TheShrine.Z); var face = new Vector2((float)town.TheShrine.FaceX, (float)town.TheShrine.FaceZ);
            // Coming closer, a little in each frame.
            var from = shrine + (shrine - middle).Normalized() * 380; if (town.Place.Kind == PlaceKind.Wellspring) from = shrine + Vector2.Right * 300; var frames = 0; Stand(_world.On(from.X, from.Y), 0); _towns.Forget(); while (!_towns.Stands(new Vector3(shrine.X, 0, shrine.Y)) && frames++ < 900) { _towns.Step(0.02f, _player.Position, 0, false); await Frame(); } longest.Add(_towns.Longest);
            Check($"{id} stood {frames} frames after the player came within sight, {_towns.Longest:0.0} ms in the longest", frames < 900);
            await To(shrine + face * 3.3f, Mathf.Atan2(-face.X, -face.Y)); Quiet(); await Run(0.6f); Check($"{id}: the shrine counts, \"{_hud.Offered}\"", _fight.Visited(id) && _hud.Offered?.Contains("Follow the leylines") == true && _fight.Outside.Safe && !_world.Dim(_player.Position)); await Shoot(id + "-shrine");
            if (town.Place.Kind == PlaceKind.Wellspring) continue; Check($"{id}: {town.Houses} houses, {town.Gates.Count} gates", town.Houses >= 10 && town.Gates.Count > 0);
            foreach (var (gx, gz) in town.Gates.Take(_townShots is null ? 99 : 0))
            {
                // Along the road or trail of that gate, from outside to the middle.
                var way = earth.Ways.MinBy(w => w.Line.Min(p => Math.Pow(p.X - gx, 2) + Math.Pow(p.Z - gz, 2)))!.Line; var ends = way[0]; var near = Math.Pow(ends.X - town.Place.X, 2) + Math.Pow(ends.Z - town.Place.Z, 2) < 400; var line = (near ? way : way.Reverse()).TakeWhile(p => Math.Pow(p.X - town.Place.X, 2) + Math.Pow(p.Z - town.Place.Z, 2) < 120 * 120).Select(p => Here(p.X, p.Z)).Reverse().ToList();
                // The road may cross a river right there. Nobody begins under its bridge.
                line = [.. line.SkipWhile((p, i) => (p.DistanceTo(middle) > 80 && line[i + 1].DistanceTo(middle) > 76) && !Wet(p)).SkipWhile(Wet)]; bool Wet(Vector2 p) => earth.Fords.Any(f => Here(f.X, f.Z).DistanceTo(p) < 26); if (line[0].DistanceTo(middle) < 68) line = [.. way.Select(p => Here(p.X, p.Z)).Where(p => p.DistanceTo(middle) < 120).OrderByDescending(p => p.DistanceTo(middle))];
                var gate = Here(gx, gz); await To(line[0]); Quiet(); var good = true; var stopped = Vector2.Zero; foreach (var p in line.Skip(1)) if (p.DistanceTo(middle) > 6 && good && !await Walk(p)) { good = false; stopped = new Vector2(_player.Position.X, _player.Position.Z); }
                if (!good) GD.Print($"     seed {land.Seed:x16}: {string.Join("; ", earth.Fords.Where(f => Here(f.X, f.Z).DistanceTo(middle) < 110).Select(f => $"ford {Here(f.X, f.Z) - middle} along {f.AlongX:0.00} {f.AlongZ:0.00} river {f.RiverWidth:0} road {f.Road} water {f.Water:0.0} height {f.Height:0.0}"))}; line {string.Join(" ", line.Select(p => p - middle))}");
                Check($"{id}: in through the gate at {gate - middle}{(good ? "" : $", stopped at {stopped - middle}, {_player.Position.Y - _world.Height(stopped.X, stopped.Y):0.0} above the ground, beside {Beside(stopped)}")}", good);
            }
            await Run(0.6f); Check($"{id}: nothing comes in here, and a line says it is empty", _fight.Outside.Safe && _atGate == id);
var road = earth.Ways.SelectMany(w => w.Line).Select(p => Here(p.X, p.Z)).Where(p => p.DistanceTo(middle) is > 20 and < 60).MinBy(p => p.DistanceTo(middle)); await To(road, Mathf.Atan2(middle.X - road.X, middle.Y - road.Y)); await Shoot(id + "-square");
            if (_townShots is not null) continue;
            // Each place to work, inside and out: somebody walks up to its front.
            foreach (var t in town.Things.Where(t => t.What is Crafting.Forge or Crafting.Workbench or Crafting.BrewingTable or Crafting.CookingFire))
            {
                var at = Here(t.X, t.Z); var front = new Vector2((float)t.FaceX, (float)t.FaceZ); await To(at + front * 4, 0); Quiet(); var there = await Walk(at + front * 1.5f, 0.4f); Quiet(); await Run(0.1f); if (!there || _stations.Near(_player.Position) is not { } s || s.Id != t.What || _hud.Offered is null) Check($"{id}: the {t.What} at {at - middle} can be used, \"{_hud.Offered}\"", false);
            }
        }
        longest.Sort(); Check($"the longest frame of building took {longest[longest.Count / 2]:0.0} ms in most towns, {longest[^1]:0.0} at most", longest[longest.Count / 2] < 12);   // other programs may be busy beside this one

        // Along the leylines. Whoever only takes pictures hasn't been to every town.
        if (_townShots is not null) foreach (var t in land.Towns) _fight.Visit(t.Place.Id);
        var life = _fight.Life; var towns = land.Towns; double Full() => life.Motes = 40; var goal = towns[^1]; var last = towns[0]; await To(Here(last.TheShrine.X, last.TheShrine.Z) + new Vector2((float)last.TheShrine.FaceX, (float)last.TheShrine.FaceZ) * 3.3f); Quiet(); Full(); await Run(0.1f);
        async Task Choose(string to) { await Run(Beat, () => new Intent { Use = true }); await Frame(); await Shoot("shrine-page"); if (_map?.Ways.GetValueOrDefault(to) is not { } way) { Check($"{to} can be chosen: {_map?.Side}", false); return; } way.EmitSignal(BaseButton.SignalName.Pressed); await Frame(); }
        async Task<bool> Went(float seconds) { var stood = _player.Position; return await Run(seconds, null, () => _player.Position.DistanceTo(stood) > 50); }
        OpenShrine(last.Place.Id); Check($"it leads to {_map!.Ways.Count} others", _map.Ways.Count == towns.Count && !_map.Ways.ContainsKey(last.Place.Id)); CloseMap(); await Run(0.1f);
        await Choose(goal.Place.Id); var had = life.Motes; await Run(2); var share = _fight.LeyShare; Check($"after two seconds of standing: {share:P0}", _fight.LeyTo == goal.Place.Id && share is > 0.35 and < 0.45); await Run(0.2f, () => new Intent { Move = Vector3.Forward }); Check($"a step breaks it off and costs nothing: \"{_hud.Noticed}\", {life.Motes:0.0} motes", _fight.LeyTo is null && life.Motes >= had && !await Went(4));
        await Choose(goal.Place.Id); await Run(1); var saved = Copy(); await Back(saved); life = _fight.Life; Check("a saved game forgets the journey, not the shrines", _fight.LeyTo is null && towns.All(t => _fight.Visited(t.Place.Id)) && !await Went(5));
        await To(Here(last.TheShrine.X, last.TheShrine.Z) + new Vector2((float)last.TheShrine.FaceX, (float)last.TheShrine.FaceZ) * 3.3f); Quiet(); life.Motes = 9.5; await Run(0.05f); life.Motes = 9.5; Follow(goal.Place.Id); Check($"nine and a half motes are too few: \"{_hud.Noticed}\"", _fight.LeyTo is null);
        Full(); var faction = _content.Factions.Rules.Patrols.Factions[0]; var was = Reputation.Of(life, faction); var standing = life.Standings.TryGetValue(faction, out var known) ? known : life.Standings[faction] = new Soulbound.Rules.Standing(); standing.Now = -80; Follow(goal.Place.Id); Check($"a shrine doesn't help the Hunted: {Reputation.TierOf(life, faction)}, \"{_hud.Noticed}\"", _fight.LeyTo is null && Reputation.TierOf(life, faction) == Tier.Hunted); standing.Now = was;
        Full(); await Run(0.1f); await Choose(goal.Place.Id); var clock = _fight.Time; var motes = life.Motes; var went = await Went(6); for (var i = 0; i < 400 && _arrived >= 0; i++) { Tick(Beat, new Intent()); await Frame(); } await Run(0.3f);
        var end = Here(goal.TheShrine.X, goal.TheShrine.Z); Check($"at {goal.Place.Id} after {rules.Seconds} seconds, {life.Motes - motes:0.0} motes, {new Vector2(_player.Position.X, _player.Position.Z).DistanceTo(end):0.0} m from its shrine, {_player.Position.Y - _world.Height(_player.Position.X, _player.Position.Z):0.00} above the ground", went && ShrineHere() == goal.Place.Id && _player.Grounded && _world.Far!.Caught == 0 && motes - life.Motes is > 7 and <= 10.01);
        Full(); await Run(0.1f); await Choose(LiveCombat.Wayshrine); await Went(6); for (var i = 0; i < 400 && _arrived >= 0; i++) { Tick(Beat, new Intent()); await Frame(); } await Run(0.7f); Check($"and home to {ShrineHere()}, {_hud.PlaceName}", ShrineHere() == LiveCombat.Wayshrine && _fight.Region.Id == "sunfields");

        foreach (var c in _creatures) c.Forget(); GD.Print(bad == 0 ? "The towns stand, and the leylines lead from one to another." : $"{bad} went wrong."); Closing.Quit(GetTree(), bad == 0 ? 0 : 1);
    }
}
