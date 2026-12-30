using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--underdeep": one goes down each of the three ways to the Underdeep and up again, sees its town, creatures, finds, dangers and map, and saves there. "--underdeep-shots=FOLDER" takes pictures.</summary>
public partial class Main
{
    private bool _tryDeep;
    private string? _deepShots;
    private async void TryDeep() { try { await PlayDeep(); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task PlayDeep()
    {
        if (_deepShots is not null) RenderingServer.RenderLoopEnabled = false;   // nothing is drawn between two pictures, so start it with --fixed-fps 60
        var bad = 0; var beats = 0; void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Frame() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
        async Task<bool> Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) return true; if (++beats % 4 == 0) await Frame(); } return until is null; }
        void Quiet() { foreach (var c in _creatures) c.Forget(); _fight.Advance(10); _fight.Advance(40); _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp; }
        async Task Settle() { for (var i = 0; i < 400 && _arrived >= 0; i++) { Tick(Beat, new Intent()); await Frame(); } await Run(0.4f); }
        async Task To(Vector2 at, float yaw = 0) { Stand(_world.On(at.X, at.Y), yaw); for (var i = 0; i < 8 || !_world.Far!.Solid(_player.Position) || _deepShots is not null && i < 900 && !_world.Far.Shown(_player.Position); i++) { _towns.Step(0.02f, _player.Position, 0, false); await Frame(); } Stand(_world.On(at.X, at.Y), yaw); await Run(0.4f); }
        async Task Through() { await Run(Beat, () => new Intent { Use = true }); await Run(0.6f); for (var i = 0; i < 4; i++) await Frame(); await Run(0.8f); await Settle(); }
        async Task Back(SavedGame game) { PickUpFrom(game); for (var i = 0; i < 400 && _resuming is not null; i++) await Frame(); Hold(false); for (var i = 0; i < 4; i++) await Frame(); }
        SavedGame Copy() => SavedGame.Read(_content, Now().Write(_content));
        async Task Shoot(string name) { if (_deepShots is null) return; RenderingServer.RenderLoopEnabled = true; System.IO.Directory.CreateDirectory(_deepShots); if (_map is null) _camera.Snap(_player.Position, _world); for (var i = 0; i < 5; i++) { if (_map is null) _camera.Follow(1, _world, _player.Position, null, 0); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); } GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_deepShots, name + ".png")); RenderingServer.RenderLoopEnabled = false; }
        async Task<bool> Walk(Func<Vector3> next, Func<bool> there, float most = 90) { var stuck = 0f; var last = _player.Position; var since = 0f; return await Run(most, () => { if ((since += Beat) > 0.5f) { stuck = _player.Position.DistanceTo(last) < 0.5f ? stuck + since : 0; last = _player.Position; since = 0; } return new Intent { Move = ((next() - _player.Position) with { Y = 0 }).Normalized() }; }, () => there() || stuck > 3) && there(); }

        // A world that has an Underdeep.
        var luck = 1UL; while (!_content.Lands.Facts(LifeWorld.Next(_soul, luck).Seed).Has("underdeep")) luck++; _chance = new SavedLuck(luck); BeginLife(Holding(null)); await Frame(); await Run(0.6f); var land = _world.Wide!; var earth = land.Earth; var life = _fight.Life; Vector2 Here(double x, double z) => land.Here(x, z);
        for (var i = 0; i < 1200 && !_chart!.IsCompleted; i++) await Frame(); var chart = await _chart!; Check($"a world with an Underdeep, whose map took {chart.Took:0} ms and {chart.Below?.Took:0} for the second sheet", earth.Deep is not null && chart.Below is not null);
        var ways = _doors.All.Where(d => d.Place.Kind == PlaceKind.CaveMouth && !IsFoot(d)).ToList(); Check($"{ways.Count} ways down in {string.Join(", ", ways.Select(d => d.Place.Land))}", ways.Count == 3 && ways.Select(d => d.Place.Land).Distinct().Count() == 3);

        foreach (var door in _deepShots is null ? ways : ways.Take(1))
        {
            // Down on foot.
            var id = door.Place.Id; var foot = _doors.OtherEnd(door); var outside = door.Front + new Vector3(0, 0, 0.8f).Rotated(Vector3.Up, door.Yaw); await To(new Vector2(outside.X, outside.Z), door.Yaw + Mathf.Pi); Quiet(); await Run(0.1f); var word = _hud.Offered; await Shoot($"{id}-mouth"); await Through();
            if (_den is not { } den) { Check($"{id}: \"{word}\" goes in", false); continue; } Check($"{id}: \"{word}\", inside {_hud.PlaceName}, {den.Plan.Length:0} m long", word?.Contains("Underdeep") == true && den.Plan.Tunnel && den.Plan.Length is > 180 and < 220 && _player.Grounded); await Shoot($"{id}-tunnel");
            if (door == ways[1] && _deepShots is null) { Stand(den.Middle(3), 0); await Run(0.2f); await Back(Copy()); den = _den!; life = _fight.Life; Check($"{id}: the same place in it after a save, {_player.Position.DistanceTo(den.Middle(3)):0.0} m off", den is not null && _player.Position.DistanceTo(den.Middle(3)) < 0.6f && _player.Grounded); }
            var far = den!.FarEnd!.Value; var top = den.Landing; var began = _player.Position; if (_deepShots is not null) Stand(far, 0); var walked = await Walk(() => den.Way(_player.Position, far), () => _player.Position.DistanceTo(far) < 1.2f); Check($"{id}: walked through, {began.Y - _player.Position.Y:0.0} m down, \"{_hud.Offered}\"", walked && _hud.Offered is not null); await Through();
            Check($"{id}: in the {_hud.PlaceName}, region {_fight.Region.Id}, {_player.Position.DistanceTo(foot.Front):0.0} m from the door, grounded {_player.Grounded}, the roof {land.Roof(_player.Position.X, _player.Position.Z) - _player.Position.Y:0} m up", _den is null && _world.Below is null && _world.Deep && _fight.Region.Id == "underdeep" && _player.Grounded && _player.Position.DistanceTo(foot.Front) < 3 && land.Roof(_player.Position.X, _player.Position.Z) - _player.Position.Y > 12 && life.VisitedRegions.Contains("underdeep"));
            await Run(0.6f); Check($"{id}: dark {_world.Dim(_player.Position)}, dangers in {Areas.HazardsAt(_content, _fight.Region.Id)}", _world.Dim(_player.Position) && !_fight.Outside.Safe && !_fight.Region.Sunlit); await Shoot($"{id}-below");
            if (_deepShots is not null) continue;
            // Along the trail toward the town.
            var trail = earth.Ways.First(w => w.To == foot.Place.Id).Line.Reverse().Select(p => Here(p.X, p.Z)).ToList(); var n = 0; _world.Far!.Forget(); var caught = _world.Far.Caught; var from = _player.Position; Vector2 Me() => new(_player.Position.X, _player.Position.Z);
            var went = await Walk(() => { while (n < trail.Count - 1 && Me().DistanceTo(trail[n]) < 2) n++; return new Vector3(trail[n].X, 0, trail[n].Y); }, () => { Quiet(); return n >= Math.Min(trail.Count - 1, 14); }); Check($"{id}: {_player.Position.DistanceTo(from):0} m along the trail, longest frame {_world.Far.Longest:0.0} ms, {_world.Far.Caught - caught} falls through the ground", went && _world.Far.Caught == caught);
            // And up again.
            var before = foot.Front + new Vector3(0, 0, 0.8f).Rotated(Vector3.Up, foot.Yaw); await To(new Vector2(before.X, before.Z), foot.Yaw + Mathf.Pi); Quiet(); await Run(0.1f); word = _hud.Offered; await Through(); if (_den is null) { Check($"{id}: \"{word}\" goes up", false); continue; }
            var end = _player.Position.DistanceTo(_den.FarEnd!.Value); var up = _den; walked = await Walk(() => up.Way(_player.Position, up.Landing), () => _player.Position.DistanceTo(up.Landing) < 1.2f); var said = _hud.Offered; await Through();
            Check($"{id}: \"{word}\", came in {end:0.0} m from the lower end, \"{said}\", and back in {_hud.PlaceName}", end < 2.5f && walked && _den is null && !_world.Deep && _fight.Region.Id == earth.LandAt(door.Place.X, door.Place.Z) && _player.Position.DistanceTo(door.Front) < 3 && _player.Grounded);
        }

        // The town below, its shrine, and a leyline up and down.
        var town = land.Towns.First(t => t.Place.Id == "deephold"); var face = new Vector2((float)town.TheShrine.FaceX, (float)town.TheShrine.FaceZ); var shrine = Here(town.TheShrine.X, town.TheShrine.Z); await To(shrine + face * 3.3f, Mathf.Atan2(-face.X, -face.Y)); Quiet(); await Run(0.6f); for (var i = 0; i < 300 && !_towns.Stands(_player.Position); i++) await Run(Beat * 4);
        Check($"at the shrine of Deephold: \"{_hud.Offered}\", light {!_world.Dim(_player.Position)}, safe {_fight.Outside.Safe}, {town.Houses} houses, {town.Gates.Count} gates", _fight.Visited("deephold") && !_world.Dim(_player.Position) && _fight.Outside.Safe && town.Houses >= 8 && town.Gates.Count > 0); await Shoot("deephold-shrine");
        _fight.Visit(LiveCombat.Wayshrine); life.Motes = 40; Follow(LiveCombat.Wayshrine); await Run(8, null, () => !land.IsDeep(_player.Position)); await Settle(); Check($"up along the leylines to {ShrineHere()}", ShrineHere() == LiveCombat.Wayshrine && !_world.Deep && _player.Grounded);
        life.Motes = 40; Quiet(); life.Motes = 40; Follow("deephold"); await Run(8, null, () => land.IsDeep(_player.Position)); await Settle(); Check($"and down to {ShrineHere()}", ShrineHere() == "deephold" && _world.Deep && _player.Grounded);
        var middle = Here(town.Place.X, town.Place.Z); var road = earth.Ways.Where(w => w.From == "deephold").SelectMany(w => w.Line).Select(p => Here(p.X, p.Z)).Where(p => p.DistanceTo(middle) is > 20 and < 45).MinBy(p => p.DistanceTo(middle)); await To(road, Mathf.Atan2(middle.X - road.X, middle.Y - road.Y)); await Run(0.6f); Check($"inside {_hud.PlaceName} nothing comes", _fight.Outside.Safe && _hud.PlaceName == Areas.PlaceName(_content, "deephold")); await Shoot("deephold-square");

        // The map has a second sheet, and opens on the one the player is on.
        async Task<string> Read() { for (var i = 0; i < 4; i++) await Frame(); for (var i = 0; i < 60 && _map!.Names.Count == 0; i++) await Frame(); return string.Join(", ", _map!.Names); }
        Quiet(); OpenMap(); var below = await Read(); await Shoot("map-below"); var first = _map!.ShowsBelow; _map.TurnOver?.Invoke(); var above = await Read(); await Shoot("map-above"); Check($"the sheet below: {below}. The one above: {above}", first && !_map.ShowsBelow && below.Contains("Deephold") && !below.Contains("Dawnwick") && above.Contains("Dawnwick") && !above.Contains("Deephold") && !(below + above).Contains("Vault")); CloseMap(); await Frame();

        // Creatures, a find, both dangers, a save.
        foreach (var kind in land.Life.Groups.Where(b => earth.IsDeep(b.Z)).GroupBy(b => b.Creature).Select(b => b.First()).Take(_deepShots is null ? 6 : 2)) { var at = Here(kind.X, kind.Z); await To(at + new Vector2(0, 22)); await Run(1.2f, () => { life.Hp = LifeEngine.Derive(life).MaxHp; return new Intent(); }); var seen = OfHerd(kind.Number).ToList(); Check($"{seen.Count} of {kind.Count} {kind.Creature}, level {kind.Level}", seen.Count == kind.Count); await Shoot($"wild-{kind.Creature}"); Quiet(); }
        foreach (var what in new[] { "bluecap", "crayfish" })
        {
            var find = land.Life.Finds.Where(f => earth.IsDeep(f.Z) && f.Material == what).MaxBy(f => land.Life.Groups.Min(b => Math.Pow(b.X - f.X, 2) + Math.Pow(b.Z - f.Z, 2))); if (find is null) { Check($"{what} grows there", false); continue; } await To(Here(find.X, find.Z) + new Vector2(1.5f, 0)); await Run(1.4f); Quiet(); if (_growing.All.FirstOrDefault(s => s.Find == find.Number) is not { } spot) { Check($"{what} is there", false); continue; }
            if (what == "crayfish") { Check($"{what} in water {_world.Water(spot.At) - _world.Height(spot.At.X, spot.At.Z):0.0} m deep", Math.Abs(_world.Water(spot.At) - _world.Height(spot.At.X, spot.At.Z) - 0.7) < 1.2); await Shoot("river"); }
            else { Stand(_world.On(spot.At.X + 0.6f, spot.At.Z), 0); await Run(0.3f); Check($"\"{_hud.Offered}\"", _hud.Offered is not null); }
        }
        var open = Here(earth.Places.First(p => p.Id == "gloamcaverns").X, earth.Places.First(p => p.Id == "gloamcaverns").Z); await To(open); Quiet();
        foreach (var danger in new[] { "rockfall", "darkness" }) { _bring = danger; _bringIn = 0; await Run(3, () => { Quiet(); return new Intent(); }, () => _fight.Dangers!.Coming is not null); Check($"{danger}: {_hud.Noticed}", _fight.Dangers!.Coming?.Id == danger); _fight.Dangers.Clear(); _bring = null; }
        var spotNow = _player.Position; await Back(Copy()); await Run(0.6f); life = _fight.Life; Check($"a save knows where it was: {_hud.PlaceName}, {_player.Position.DistanceTo(spotNow):0.0} m off", _world.Deep && _fight.Region.Id == "underdeep" && _player.Position.DistanceTo(spotNow) < 1.5f && _player.Grounded); await Shoot("gloamcaverns");

        // A torch: light, prepared, and no hiding. Deep water puts it out.
        Quiet(); await Run(9); var own = life.Belongings!; own.Goods.Clear(); own.Goods["torch"] = 2; await Run(0.2f, () => new Intent()); var dimmed = _fight.Dim; await Run(Beat, () => new Intent { Take = true }); await Run(1.3f); Check($"a torch: \"{_hud.State}\"", dimmed && !_fight.Dim && _fight.PreparedFor > 39 && _hud.State.Contains("Torch") && _torch is { Visible: true } && own.Goods["torch"] == 1); await Shoot("torch"); await Run(Beat, () => new Intent { Take = true }); await Run(0.2f); Check("and put out by hand", _fight.Dim && _torch is { Visible: false } && own.Goods["torch"] == 1);

        // Straight ahead in eight directions: the rock always ends it, under the roof.
        var out_ = 0; var steep = 0f; var worst = 0.0; _world.Far!.Forget(); foreach (var way in Enumerable.Range(0, _deepShots is null ? 8 : 0))
        {
            var to = Vector3.Forward.Rotated(Vector3.Up, way * Mathf.Tau / 8); await To(open); Quiet(); await Run(70, () => { if (beats % 16 == 0) foreach (var c in _creatures) c.Forget(); life.Hp = LifeEngine.Derive(life).MaxHp; return new Intent { Move = to, Jump = beats % 40 == 0 }; });
            var room = land.Roof(_player.Position.X, _player.Position.Z)!.Value - _player.Position.Y; steep = Math.Max(steep, -room); if (room < 1 || !land.IsDeep(_player.Position)) { out_++; GD.Print($"     through the roof at {_player.Position}, way {way}"); } worst = Math.Max(worst, _world.Far.Longest);
        }
        Check($"nobody gets out through the rock, longest frame of building {worst:0.0} ms", out_ == 0);

        foreach (var c in _creatures) c.Forget(); GD.Print(bad == 0 ? "The Underdeep is there, and three ways lead to it." : $"{bad} went wrong."); Closing.Quit(GetTree(), bad == 0 ? 0 : 1);
    }
}
