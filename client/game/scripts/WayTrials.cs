using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>"--ways": finds what is hidden, follows a beast that ran, reads things, looks at the map and at the sky, and lives off the land, all in a world of a seed. It prints what worked. "--ways-shots=FOLDER" saves pictures of it.</summary>
public partial class Main
{
    private bool _tryWays;
    private string? _wayShots;

    private async void TryWays() { try { Closing.Quit(GetTree(), await PlayWays()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlayWays()
    {
        var bad = 0; var beats = 0; void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Frame() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) return; if (++beats % 4 == 0) await Frame(); } }
        async Task Save(string name)
        {
            if (_wayShots is null || OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',') is { } only && !only.Contains(name)) return;
            Directory.CreateDirectory(_wayShots); RenderingServer.RenderLoopEnabled = true; for (var i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_wayShots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false;   // only pictures are drawn, or it takes many minutes without a graphics card
        }
        if (_wayShots is not null) RenderingServer.RenderLoopEnabled = false;
        async Task To(double x, double z) { var at = _world.Wide!.Here(x, z); Stand(_world.On(at.X, at.Y), 0); for (var i = 0; i < 8 || !_world.Far!.Solid(_player.Position); i++) await Frame(); Stand(_world.On(at.X, at.Y), 0); await Run(0.6f); }
        _chance = new SavedLuck(7); BeginLife(Holding(null)); await Frame(); _world.Hold = new SkyNow(12, Weather.Clear, Weather.Clear, 1); await Run(0.6f); var hid = SignChoice.Hidden; SignChoice.Hidden = false;
        var life = _fight.Life; var land = _world.Wide!; var earth = land.Earth; double Count(string deed) => life.Counters.GetValueOrDefault(deed); bool Sign() => _sensed.Exists(s => s.Kind == SenseKind.Thing); double Points(string id) => life.Skills[id].Points;
        void Only(params string[] ids) { foreach (var id in life.Skills.Keys.ToList()) life.Skills.Remove(id); Teach(life, ids); }
        void Quiet() { foreach (var c in _creatures) { if (c.Room < 0 && c.Position.DistanceTo(_player.Position) < 60) c.MoveTo(c.Position + new Vector3(120, 0, 0)); c.Forget(); } _fight.Advance(10); _fight.Advance(40); life.Hp = LifeEngine.Derive(life).MaxHp; }

        // Hidden things: what a land has once, and a snare.
        var rare = land.Life.Finds.Where(f => f.OneSpot && LiveCombat.Hides(_content.Materials[f.Material]) && _content.Materials[f.Material].Gather == "plant" && !earth.IsDeep(f.Z)).First(); Only("parry"); await To(rare.X + 4, rare.Z); Quiet(); await Run(0.4f); Check($"{rare.Material} in {rare.Land} has no sign without a sense", !Sign());
        Only("keen_eye"); await Run(0.4f); Check("Keen Eye shows that something is there, and has learned", Sign() && Points("keen_eye") > 0 && _sensed.First(s => s.Kind == SenseKind.Thing).Words == ""); await Save("hidden"); await To(rare.X + 22, rare.Z); Quiet(); await Run(0.3f); Check("not from 22 m", !Sign());
        var spot = _growing.All.First(s => s.Key == $"w{rare.Number}"); Stand(spot.At + new Vector3(0.9f, 0, 0), 0); Quiet(); await Run(0.2f); await Run(0.05f, () => new Intent { Use = true, Using = true }); await Run(30, null, () => Count(LiveCounters.HiddenItemsFound) > 0); Check($"picking it counts: {Count(LiveCounters.HiddenItemsFound)}", Count(LiveCounters.HiddenItemsFound) == 1);
        var snare = RaidersTraps.First(t => t.Set).Trap; Stand(Spot(snare) + new Vector3(1.3f, 0, 0), 0); Quiet(); await Run(0.3f); Check("a snare shows", Sign()); Quiet(); await Run(0.05f, () => new Intent { Use = true, Using = true }); await Run(12, null, () => Count(LiveCounters.HiddenItemsFound) > 1); Check($"and taking it counts: {Count(LiveCounters.HiddenItemsFound)}", Count(LiveCounters.HiddenItemsFound) == 2);

        // Tracks.
        var boar = _creatures.Find(c => c.Kind == Kind.Boar && c.Room < 0)!; Only("parry"); boar.Reset(); Stand(boar.Position + new Vector3(0, 0, -6), 0); var field = _player.Position; foreach (var c in _creatures) if (c != boar) { if (c.Room < 0 && c.Position.DistanceTo(field) < 90) c.MoveTo(c.Position + new Vector3(200, 0, 0)); c.Forget(); }
        BeginTracks(); await Run(6); Check("the tracks of a beast that only walks show to nobody without a nose", Prints == 0); Only("scent_tracking"); boar.Forget(); _fight.Advance(10); _fight.Advance(20); BeginTracks(); boar.MoveTo(field + new Vector3(-9, 0, 11)); for (var i = 0; i < 12; i++) { boar.MoveTo(boar.Position + new Vector3(1.5f, 0, 0)); boar.Forget(); await Run(0.25f); }
        Check($"with Scent Tracking they do: {Prints}", Prints > 4); await Save("scent"); Only("parry"); await Run(0.4f); BeginTracks(); boar.MoveTo(field + new Vector3(0, 0, 3)); _fight.Engage(boar.Foe); boar.Foe.Hp = boar.Foe.MaxHp * 0.1; boar.Foe.GaveUp = true; boar.Mind.GiveUp(); await Run(30, null, () => boar.Mind.Away);
        var trail = _tracks.All.FirstOrDefault(t => t.Fled); Check($"a boar ran and left {trail?.Marks.Count} marks, {Prints} of them near", trail is { Marks.Count: > 15 } && Prints is > 2 and < 12); await Save("tracks");
        var next = 0; Vector3 At(int n) => new(trail!.Marks[n].At.X, trail.Marks[n].At.Y, trail.Marks[n].At.Z); await Run(40, () => { while (next < trail!.Marks.Count - 1 && Flat(At(next) - _player.Position) < 1.2f) next++; var way = At(next) - _player.Position; way.Y = 0; return new Intent { Move = way.Normalized() }; }, () => Count(Counters.TrailsFollowed) > 0);
        Check($"following them to the end counts: {Count(Counters.TrailsFollowed)}, and the screen says \"{_hud.Noticed}\"", Count(Counters.TrailsFollowed) == 1 && _hud.Noticed == Ui.Word(_content, "tracks.end")); static float Flat(Vector3 v) => new Vector2(v.X, v.Z).Length();
        async Task<bool> Home(Creature it, double had, bool anew)
        {
            if (anew) { BeginTracks(); it.Reset(); } await Run(0.3f); Stand(it.Position + new Vector3(4, 0, 0), 0); _fight.Engage(it.Foe); it.Provoke(); 
            await Run(40, () => { life.Hp = LifeEngine.Derive(life).MaxHp; return new Intent { Move = Vector3.Right, Sprint = it.Position.DistanceTo(_player.Position) < 9 }; }, () => it.Heading); await Run(20, null, () => !it.Heading); var back = _tracks.All.FirstOrDefault(t => t.Home && t.Of == it.Foe); if (back is null) return false;
            var on = 0; Vector3 Mark(int n) => new(back.Marks[n].At.X, back.Marks[n].At.Y, back.Marks[n].At.Z); await Run(40, () => { life.Hp = LifeEngine.Derive(life).MaxHp; while (on < back.Marks.Count - 1 && Flat(Mark(on) - _player.Position) < 1.2f) on++; var way = Mark(on) - _player.Position; way.Y = 0; return new Intent { Move = way.Normalized() }; }, () => Count(Counters.TrailsFollowed) > had || back.Marks.Count == 0 || on == back.Marks.Count - 1 && Flat(Mark(on) - _player.Position) < 1); await Run(0.5f);
            return true;
        }
        await Home(boar, 1, true); Check($"a beast that gave up a chase went home, and following it counts: {Count(Counters.TrailsFollowed)}", Count(Counters.TrailsFollowed) == 2);
        await Home(boar, 2, false); Check($"the same one doesn't count again: {Count(Counters.TrailsFollowed)}", Count(Counters.TrailsFollowed) == 2);
        var lair = land.Life.Groups.First(g => g.Creature == "dire_boar" && g.Count == 1 && g.Number < WorldLife.HomeNumbers && g.Land == "sunfields"); await To(lair.X + 30, lair.Z); await Run(1); var wild = _creatures.Find(c => c.Mind.Herd == lair.Number)!;
        await Home(wild, 2, true); Check($"one of the wild counts: {Count(Counters.TrailsFollowed)}", Count(Counters.TrailsFollowed) == 3); await To(lair.X + 400, lair.Z); await Run(30, null, () => !_creatures.Exists(c => c.Mind.Herd == lair.Number)); Check("it is put away", !_creatures.Exists(c => c.Mind.Herd == lair.Number)); await To(lair.X + 30, lair.Z); await Run(1); wild = _creatures.Find(c => c.Mind.Herd == lair.Number)!;
        await Home(wild, 3, false); Check($"but not again because it slept: {Count(Counters.TrailsFollowed)}", Count(Counters.TrailsFollowed) == 3); _herds!.Returned!(lair); await Home(wild, 3, true); Check($"beaten and back, it does: {Count(Counters.TrailsFollowed)}", Count(Counters.TrailsFollowed) == 4); Quiet(); await To(rare.X + 22, rare.Z);

        // Things.
        Quiet(); var own = life.Belongings!; own.Goods["iron"] = 3; own.Goods[LiveCombat.WildFood] = 1; Only("parry"); async Task<string> Card(string id) { OpenBag(); await Frame(); _bag!.Open.First(o => o.Name == _content.Name("material", id)).On.EmitSignal(BaseButton.SignalName.Pressed); await Frame(); var says = _bag.Numbers; _bag.Step(1); await Save("card"); CloseBag(); await Frame(); return says; }
        var plain = await Card("iron"); Only("appraisal"); var worth = await Card("iron"); Check($"iron was looked at: {Count(LiveCounters.ItemsInspected)}. Its card says \"{plain}\", with Appraisal \"{worth}\"", Count(LiveCounters.ItemsInspected) == 1 && worth.Length > plain.Length && worth.Contains(Things.Coin(Outfit.Price(_content, _content.Materials["iron"]))));
        Check("nobody buys wild food", await Card(LiveCombat.WildFood) is var bare && !bare.Contains("Worth")); own.Goods.Remove(LiveCombat.WildFood); var lies = new Find(); lies.Add("iron", 2); _piles.Lay(lies, AtFeet()); await Run(0.2f); Check($"what lies here: \"{_hud.Offered}\"", _hud.Offered.Contains(Things.Coin(2 * Outfit.Price(_content, _content.Materials["iron"]))));

        // The map.
        var place = earth.Places.First(p => p.Kind == PlaceKind.Dungeon && p.Land != "sunfields" && !earth.IsDeep(p.Z)); await To(place.X + place.Radius + 150, place.Z); Quiet(); for (var i = 0; i < 1200 && !_chart!.IsCompleted; i++) await Frame(); async Task<MapScreen> Map() { Quiet(); OpenMap(); for (var i = 0; i < 60 && _map!.Names.Count == 0; i++) await Frame(); return _map!; }
        Only("parry"); var map = await Map(); var before = (map.Paper.Unknown.Count, map.Side); CloseMap(); await Frame(); Only("pathfinding", "weather_sense"); map = await Map(); await Save("map"); Check($"the map shows {map.Paper.Unknown.Count} points without a name, and without the skill {before.Count}", map.Paper.Unknown.Count > 0 && before.Count == 0 && !map.Names.Contains(Areas.PlaceName(_content, place.Id)));
        Check($"and says of the weather: {string.Join(" | ", map.Side.Split(" | ").Except(before.Side.Split(" | ")))}", map.Side.Contains(Ui.Word(_content, "map.weather")) && !before.Side.Contains(Ui.Word(_content, "map.weather"))); CloseMap(); await Frame();
        Check($"a place the map showed taught Pathfinding once it was found: {Points("pathfinding")}", Points("pathfinding") == 0); await To(place.X + place.Radius + 40, place.Z); Quiet(); await Run(0.7f); Check($"{place.Id} is found: {Points("pathfinding")}", Points("pathfinding") > 0);

        // The sky.
        var met = Count(LiveCounters.WeatherShiftsMet); _fight.Walked(250, 60); _world.Hold = new SkyNow(12, Weather.Clear, Weather.Rain, 1); await Run(0.2f); Check("walking through a change of the weather counts", Count(LiveCounters.WeatherShiftsMet) == met + 1); _world.Hold = new SkyNow(12, Weather.Rain, Weather.Clear, 1); await Run(0.2f); Check("a second one without walking doesn't", Count(LiveCounters.WeatherShiftsMet) == met + 1);

        // Food.
        Only("foraging"); await To(place.X + place.Radius + 90, place.Z + 30); Quiet(); await Run(1.4f); Check($"whoever stands still is told: \"{_hud.Offered}\"", _hud.Offered.Contains(Ui.Word(_content, "gather.forage"))); Intent Holds() => new() { Using = true };
        await Run(4, Holds); var doing = _hud.Doing; await Run(0.2f); Check($"letting go of the key ends it: \"{doing}\"", doing == Ui.Word(_content, "gather.now.forage") && !_fight.Foraging && !own.Goods.ContainsKey(LiveCombat.WildFood)); await Run(11, Holds); Check("ten seconds find something to eat", own.Goods.GetValueOrDefault(LiveCombat.WildFood) == 1);
        await Run(1.4f); Check("and that was all for today", _fight.MayForage is null && _hud.Offered?.Contains(Ui.Word(_content, "gather.forage")) != true); _fight.Life.PlayMinutes = 1000; _fight.Use(LiveCombat.WildFood); await Run(2); Check("it stills hunger", !Food.Hungry(life));
        var saved = SavedGame.Read(_content, Now().Write(_content)); PickUpFrom(saved); for (var i = 0; i < 400 && _resuming is not null; i++) await Frame(); Check("all of it is there after loading", _fight.Life.Counters.GetValueOrDefault(LiveCounters.HiddenItemsFound) == 2 && _fight.Life.Counters.GetValueOrDefault(LiveCounters.WeatherShiftsMet) == met + 1);
        SignChoice.Hidden = hid; GD.Print(bad == 0 ? "All of the ways work." : $"{bad} failed."); return bad == 0 ? 0 : 1;
    }
}
