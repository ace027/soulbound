using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--places": what the lands of a life's world hold besides creatures. Something of every kind can be gathered, every land counts as itself, and its places are found once.</summary>
public partial class Main
{
    private bool _tryPlaces;
    private string? _mapShots;
    private async void TryPlaces() { try { await PlayPlaces(); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task PlayPlaces()
    {
        var bad = 0; var beats = 0; void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        var parts = 0; var still = 0; var frames = 0; void Count() { var (own, others) = Look.Counted(GetTree().Root); parts = Math.Max(parts, own); still = Math.Max(still, others); }
        async Task Frame() { if (++frames % 20 == 0) Count(); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
        async Task Run(float seconds, Func<bool>? until = null) { for (var t = 0f; t < seconds; t += Beat) { Tick(Beat, new Intent()); if (until?.Invoke() == true) return; if (++beats % 4 == 0) await Frame(); } }
        void Quiet() { foreach (var c in _creatures) c.Forget(); _fight.Advance(10); _fight.Advance(40); _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp; }
        async Task To(double x, double z) { var at = _world.Wide!.Here(x, z); Stand(_world.On(at.X, at.Y), 0); for (var i = 0; i < 8 || !_world.Far!.Solid(_player.Position); i++) await Frame(); Stand(_world.On(at.X, at.Y), 0); await Run(0.6f); }
        async Task Back(SavedGame game) { PickUpFrom(game); for (var i = 0; i < 400 && _resuming is not null; i++) await Frame(); Hold(false); }
        SavedGame Copy() => SavedGame.Read(_content, Now().Write(_content));
        _chance = new SavedLuck(7); BeginLife(Holding(null)); await Frame(); await Run(0.6f); var land = _world.Wide!; var earth = land.Earth; var finds = land.Life.Finds; var tick = (float)_content.Config.Spec.Gathering.Seconds;
        var moves = finds.Select(f => { var (a, b) = _world.Footing!.Level(f.X, f.Z, _content.Materials[f.Material].Gather == "fish"); return Math.Sqrt((a - f.X) * (a - f.X) + (b - f.Z) * (b - f.Z)); }).Order().ToList(); GD.Print($"     moved to gentle ground: {moves.Count(m => m > 0)} of {moves.Count}, {moves[^1]:0.0} m at most"); GD.Print($"     {finds.Count} spots in {string.Join(", ", earth.World.Lands.Select(l => l.Id))}");
        Check($"a life begins in {_fight.Region.Id}, tier {_fight.Region.DangerTier}, and the screen says {_hud.PlaceName}", _fight.Region.Id == "sunfields" && _fight.Region.DangerTier == 1 && _hud.PlaceName == "Sunfields");

        // The map of a new life: its own land, the town it was born beside, and what people there say about the next ones.
        for (var i = 0; i < 1200 && !_chart!.IsCompleted; i++) await Frame(); var chart = await _chart!; GD.Print($"     the map was worked out in {chart.Took:0} ms beside the game, {chart.Wide} by {chart.High}, {chart.Scale:0.0} m to a pixel");
        async Task<MapScreen> Map() { Quiet(); OpenMap(); for (var i = 0; i < 60 && _map!.Names.Count == 0; i++) await Frame(); return _map!; } double Seen() { var picture = chart.Picture(_fight.Life); var n = 0; for (var y = 0; y < chart.High; y += 4) for (var x = 0; x < chart.Wide; x += 4) if (picture.GetPixel(x, y).A > 0) n++; return n * 16.0 / chart.Wide / chart.High; }
        async Task Shoot(string name) { if (_mapShots is null) return; System.IO.Directory.CreateDirectory(_mapShots); for (var i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_mapShots, name + ".png")); GD.Print($"Saved {name}"); }
        var signs = chart.Map.Signs(_fight.Life).ToList(); await Shoot("compass"); var map = await Map(); await Shoot("first"); Check($"the first map: {string.Join(", ", map.Names)}; {map.Side}", map.Names.Contains("Dawnwick") && signs.Count > 0 && signs.All(s => map.Side.Contains(Areas.PlaceName(_content, s.To))) && chart.Map.Marks(_fight.Life).Single().Id == "dawnwick"); var seen = Seen(); Check($"it shows {seen:P0} of the paper", seen is > 0.02 and < 0.4); CloseMap(); await Frame();

        // Every land counts as itself.
        var life = _fight.Life;
        foreach (var l in earth.World.Lands.Where(l => !l.Below && l.Id != "sunfields"))
        {
            var works = earth.Places.First(p => p.Id == l.Areas[(int)AreaKind.Works].Id); await To(works.X, works.Z); Quiet(); await Run(0.6f); var r = _fight.Region; var danger = _content.Config.Spec.Hazards.Regions[l.Id];
            _bring = danger.Sudden; _bringIn = 0; await Run(3, () => _fight.Dangers!.Coming is not null); var sudden = _fight.Dangers!.Coming?.Id; _fight.Dangers.Clear(); _bring = danger.Creeping; _bringIn = 0; Quiet(); await Run(3, () => _fight.Dangers.Coming is not null); var creeping = _fight.Dangers.Coming?.Id; _fight.Dangers.Clear(); _bring = null;
            Check($"{_hud.PlaceName}, tier {r.DangerTier}: {_hud.Noticed}; {string.Join(", ", r.Aether.Select(a => $"{a.Key} {a.Value:0.00}"))}; {sudden}, {creeping}", r.Id == l.Id && r.DangerTier == works.Tier && life.CurrentRegion == l.Id && life.VisitedRegions.Contains(l.Id) && _fight.Found(new Findable(works.Id, l.Id)) && _hud.PlaceName == Areas.PlaceName(_content, works.Id) && sudden == danger.Sudden && creeping == danger.Creeping);
        }
        Check($"{life.VisitedRegions.Count} lands were visited, {life.Counters.GetValueOrDefault(Counters.RegionsVisited)} of them for the first time", life.VisitedRegions.Count == earth.World.Lands.Count(l => !l.Below) && life.Counters.GetValueOrDefault(Counters.RegionsVisited) == life.VisitedRegions.Count - 1);
        var here = _hud.PlaceName; var region = _fight.Region; var count = life.Counters.GetValueOrDefault(Counters.Discoveries); var saved = Copy(); await Back(saved); await Run(0.6f); life = _fight.Life; Check($"a save knows where it was: {_hud.PlaceName}, {_fight.Life.CurrentRegion}", _hud.PlaceName == here && _fight.Life.CurrentRegion == region.Id && _fight.Region.DangerTier == region.DangerTier && _fight.Life.Counters.GetValueOrDefault(Counters.Discoveries) == count);

        map = await Map(); await Shoot("later"); map.Paper.Zoom(0.1f, map.Paper.Size / 2); await Frame(); await Frame(); await Shoot("whole"); var more = Seen(); var bosses = earth.Places.Where(p => p.Kind == PlaceKind.Boss).Select(p => Areas.PlaceName(_content, p.Id)).ToList();
        Check($"after a long walk it shows {more:P0}: {string.Join(", ", map.Names)}", more > seen * 2 && !map.Names.Any(bosses.Contains) && earth.World.Lands.Where(l => !l.Below).All(l => chart.Map.Knows(_fight.Life, l.Id))); CloseMap(); await Frame();
        _camera.Yaw = 0; await Run(0.1f); var south = _hud.Compass.Ahead; _camera.Yaw = Mathf.Pi / 2; await Run(0.1f); Check($"the compass: along +Z is {south}, along +X is {_hud.Compass.Ahead}", south == "s" && _hud.Compass.Ahead == "e");

        // A town, a dungeon and an outpost from a little way off; and in a fight only the name shows.
        foreach (var kind in new[] { PlaceKind.Haven, PlaceKind.Dungeon, PlaceKind.Outpost }) foreach (var p in earth.Places.Where(p => p.Kind == kind && p.Land != "sunfields").Take(1).Concat(earth.Places.Where(p => p.Kind == kind && _content.Lands[p.Land].Dens.Contains(p.Id)).Take(1)))
            {
                await To(p.X + p.Radius + 75, p.Z); Quiet(); await Run(0.6f); var before = _fight.Found(new Findable(p.Id, p.Land)); await To(p.X + p.Radius + 45, p.Z); Quiet(); await Run(0.6f); Check($"{p.Id} is found from 45 m off its edge, not from 75", !before && _fight.Found(new Findable(p.Id, p.Land)));
            }
        var town = earth.Places.First(p => p.Kind == PlaceKind.Haven && p.Land != "sunfields"); await To(town.X, town.Z); await Run(0.6f); Check($"no danger comes in {town.Id}", _fight.Outside.Safe && _fight.Region.HasTown);
        var other = earth.Places.First(p => p.Kind == PlaceKind.Works && p.Land == "sunfields"); var foe = _creatures.First(c => c.Kind == Kind.Boar); _fight.Engage(foe.Foe); await To(other.X, other.Z); var named = _named.Contains(other.Id); var inFight = !_fight.AtPeace && _fight.Found(new Findable(other.Id, other.Land)); Quiet(); await Run(0.6f);
        Check("in a fight the name shows, and the place counts once it is over", named && !inFight && _fight.Found(new Findable(other.Id, other.Land)));
        Stand(_world.On(Land.Town.X, Land.Town.Y - 110), 0); await Run(0.6f); Check($"Dawnwick is found from its road: {_hud.PlaceName}", _fight.Found("dawnwick") && _hud.PlaceName == "Dawnwick" && _fight.Region.DangerTier == 1);
        Descend(); await Run(1); Check($"under the ruin: {_hud.PlaceName}, still {_fight.Region.Id}", _hud.PlaceName == "Under the old ruin" && _fight.Region.Id == "sunfields"); Surface(_dungeon.Door, 0); await Run(0.6f);

        // One spot of every material: it stands on the ground or in shallow water, somebody can get at it, and it can be taken.
        var taken = new List<Growing.Spot>(); var own = _fight.Life.Belongings!;
        foreach (var f in finds.GroupBy(f => f.Material).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.First()))
        {
            await To(f.X, f.Z); Quiet(); await Run(1.2f, () => _growing.All.Any(s => s.Find == f.Number && s.Settled)); if (_growing.All.FirstOrDefault(s => s.Find == f.Number) is not { } spot) { Check($"{f.Material} in {f.Area} is there", false); continue; }
            // Somebody walks up to it: the first way on which they stand in reach, dry enough to work.
            var got = false; var word = ""; var why = "nowhere to stand";
            for (var i = 0; i < 16 && !got; i++)
            {
                var side = spot.At + Vector3.Right.Rotated(Vector3.Up, i * Mathf.Tau / 16) * (spot.Reach - 0.7f); var stand = _world.On(side.X, side.Z); if (stand.Y < spot.At.Y - 1.1f || Math.Abs(stand.Y - spot.At.Y) > 2.5f) continue; if (!spot.Swims && _world.Clear(stand, 0.35f).DistanceTo(stand) > 0.3f) continue;
                Quiet(); foreach (var c in _creatures) if (c.Position.DistanceTo(spot.At) < 60) c.MoveTo(c.Position + new Vector3(0, 0, 90)); own.Goods.Clear(); Stand(stand, Mathf.Atan2(spot.At.X - stand.X, spot.At.Z - stand.Z)); await Run(0.2f); word = _hud.Offered ?? ""; Quiet(); if (_growing.Near(_player.Position) != spot) { why = $"near is {_growing.Near(_player.Position)?.Material}, {Growing.Gap(spot, _player.Position):0.0} m off"; continue; } Pick(spot); var began = _fight.Gathering; var stood = _player.Position; await Run(tick + 0.3f, () => own.Goods.Count > 0); got = own.Goods.GetValueOrDefault(f.Material) >= 1; why = $"began {began}, moved {_player.Position - stood}, peace {_fight.AtPeace}, deep {_fight.Deep}, got {string.Join(",", own.Goods)}";
            }
            if (got) taken.Add(spot); Check($"{f.Material} in {f.Area}: \"{word}\"{(got && !_growing.Here(spot) ? "" : $", at {spot.At}, on the land {_world.On(spot.At.X, spot.At.Z).Y:0.0}; {why}")}", got && !_growing.Here(spot) && word.Length > 0);
        }
        var last = taken[^1]; saved = Copy(); await Back(saved); await Run(1.5f); Check("what was taken stays taken over a save", _growing.All.FirstOrDefault(s => s.Find == last.Find) is { } again && !_growing.Here(again)); own = _fight.Life.Belongings!;
        var first = finds.First(f => f.Number == taken[0].Find); await To(first.X, first.Z); await Run(1); Check("also far away", _growing.All.FirstOrDefault(s => s.Find == first.Number) is { } far && !_growing.Here(far) && _growing.All.All(s => s.Find != last.Find));
        _world.Age += _content.Config.Spec.Gathering.GrowsBackDays * _world.Days.DayMinutes * 60 + 1; Check("and grows back", _growing.All.First(s => s.Find == first.Number) is var grown && _growing.Here(grown));

        Check($"at most {parts} parts have a setting of their own, beside {still} that don't. The engine has room for 4,096", parts is > 0 and < 2500);
        foreach (var c in _creatures) c.Forget(); GD.Print(bad == 0 ? "Every land is a place of its own." : $"{bad} went wrong."); Closing.Quit(GetTree(), bad == 0 ? 0 : 1);
    }
}
