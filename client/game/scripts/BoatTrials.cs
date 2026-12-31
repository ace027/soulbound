using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--boats": one walks out on every jetty of a world, pays, sails, and walks ashore, and goes around the lair in the sea without swimming. "--boat-shots=FOLDER" takes pictures.</summary>
public partial class Main
{
    private bool _tryBoats;
    private string? _boatShots;
    private async void TryBoats() { try { await PlayBoats(); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task PlayBoats()
    {
        if (_boatShots is not null) RenderingServer.RenderLoopEnabled = false;
        var bad = 0; var beats = 0; void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Frame() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
        async Task<bool> Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) return true; if (++beats % 4 == 0) await Frame(); } return until is null; }
        void Quiet() { foreach (var c in _creatures) c.Forget(); _fight.Advance(10); _fight.Advance(40); _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp; }
        async Task To(Vector2 at, float yaw = 0) { Stand(_world.On(at.X, at.Y), yaw); for (var i = 0; i < 8 || !_world.Far!.Solid(_player.Position) || !_boats.Stands(_player.Position) || _boatShots is not null && i < 900 && !_world.Far.Shown(_player.Position); i++) { _boats.Step(_player.Position); _towns.Step(0.02f, _player.Position, 0, false); await Frame(); } Stand(_world.On(at.X, at.Y), yaw); await Run(0.4f); }
        async Task Back(SavedGame game) { PickUpFrom(game); for (var i = 0; i < 400 && _resuming is not null; i++) await Frame(); Hold(false); for (var i = 0; i < 4; i++) await Frame(); }
        SavedGame Copy() => SavedGame.Read(_content, Now().Write(_content));
        async Task Shoot(string name) { if (_boatShots is null) return; RenderingServer.RenderLoopEnabled = true; System.IO.Directory.CreateDirectory(_boatShots); if (_aboard is null) _camera.Snap(_player.Position, _world); for (var i = 0; i < 5; i++) { _camera.Follow(1, _world, _player.Position, null, 0); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); } GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_boatShots, name + ".png")); RenderingServer.RenderLoopEnabled = false; }
        async Task<bool> Walk(Vector2 to, float near = 1, float most = 40) { var stuck = 0f; var last = _player.Position; var since = 0f; bool There() => new Vector2(_player.Position.X, _player.Position.Z).DistanceTo(to) < near; return await Run(most, () => { if ((since += Beat) > 0.5f) { stuck = _player.Position.DistanceTo(last) < 0.5f ? stuck + since : 0; last = _player.Position; since = 0; } return new Intent { Move = new Vector3(to.X - _player.Position.X, 0, to.Y - _player.Position.Z).Normalized() }; }, () => There() || stuck > 3) && There(); }

        // A world with ferries and a lair in the sea.
        var luck = 1UL; while (WorldGround.Of(_content.Lands, WorldGenerator.Build(_content.Lands, LifeWorld.Next(_soul, luck))) is var g && (g.Boats.Count(b => !b.Lair) < 2 || !g.Boats.Any(b => b.Lair))) luck++;
        _withBeasts = 2; _chance = new SavedLuck(luck); BeginLife(Holding(null)); await Frame(); await Run(0.6f); var land = _world.Wide!; var earth = land.Earth; var life = _fight.Life; Vector2 On(BoatLanding at, double along) { var (x, z) = at.On(along); return land.Here(x, z); }
        GD.Print($"{earth.Boats.Count} boats: {string.Join(", ", earth.Boats.Select(b => $"{b.From} to {b.To} {b.Meters:0} m"))}"); var coin = _fight.Fare(earth.Boats[0], false);

        foreach (var way in earth.Boats) foreach (var back in _boatShots is null ? new[] { false, true } : [false])
        {
            var (from, to) = back ? (way.B, way.A) : (way.A, way.B); var name = $"{way.Id} {(back ? "back" : "there")}"; var free = way.Lair && back; var goal = Areas.PlaceName(_content, back ? way.From : way.To); own().Coin = free ? 0 : coin - 1; Belongings own() => _fight.Life.Belongings!;
            if (!free) { await To(On(from, -4), Boats.Out(from)); } Quiet(); var began = _player.Position;
            var walked = free || await Walk(On(from, from.Length - 2)); await Run(0.2f); Check($"{name}: out on {from.Length:0} m of planks, {_player.Position.Y - land.Sea:0.0} m above the sea, grounded {_player.Grounded}: \"{_hud.Offered}\"", walked && _player.Grounded && Math.Abs(_player.Position.Y - land.Sea - Boats.Deck) < 0.35f && _hud.Offered?.Contains(free ? goal : $"{coin}") == true); await Shoot($"{way.Id}-1-jetty");
            if (!free) { await Run(Beat, () => new Intent { Use = true }); await Run(0.2f); Check($"{name}: without the coin the boat stays, {own().Coin} left", _aboard is null && own().Coin == coin - 1); own().Coin = coin; await Run(0.2f); Check($"{name}: \"{_hud.Offered}\"", _hud.Offered?.Contains(goal) == true); }
            await Run(Beat, () => new Intent { Use = true }); Check($"{name}: aboard, {own().Coin} coin left", _aboard is not null && own().Coin == 0); if (_aboard is null) continue;
            var hp = life.Hp; var least = 99f; var off = 0f; var jump = 0f; var last = _player.Position; var shown = 0; var seconds = 0f; _world.Far!.Forget(); if (_boatShots is null && way == earth.Boats[0] && !back)
            {
                await Run(20, () => new Intent { Move = Vector3.Forward, Jump = true, Attack = true }); var at = _player.Position; var copy = Copy(); Check($"{name}: nothing the player does leads off the deck", _aboard is not null && _player.Position == at); await Back(copy); await Run(1); life = _fight.Life;
                Check($"{name}: a save on the way wakes them at the other jetty, {_player.Position.DistanceTo(_boats.On(to, to.Length - 2)):0.0} m off, grounded {_player.Grounded}", _aboard is null && _player.Grounded && !_fight.Deep && _player.Position.DistanceTo(_boats.On(to, to.Length - 2)) < 0.5f); continue;
            }
            bool there; there = await Run(80, () => new Intent { Move = Vector3.Right }, () =>
            {
                if (_aboard is not { } r) return true; if (r.Waited == 0 || r.Far) seconds += Beat; var p = _player.Position; var deep = land.Sea - land.Height(p.X, p.Z); if (deep < least) least = deep; off = Math.Max(off, Math.Abs(p.Y - land.Sea - Boats.Deck)); if (p.DistanceTo(last) is var step && step < 60) jump = r.Age is > 0.3f and < 59.5f ? Math.Max(jump, step / Beat) : jump; last = p;
                return _boatShots is not null && (shown == 0 && r.Age > 9 || shown == 1 && r.Age > 50);
            });
            while (_boatShots is not null && _aboard is not null) { await Shoot($"{way.Id}-{(++shown) + 1}-sea"); await Run(80, null, () => { if (_aboard is not { } r) return true; if (r.Waited == 0 || r.Far) seconds += Beat; return shown == 1 && r.Age > 50; }); }
            there |= _boatShots is not null && _aboard is null;
            await Run(0.6f); Check($"{name}: {seconds:0} s on deck, water at least {least:0.0} m deep, {off:0.00} m up and down, at most {jump:0.0} m/s, longest frame {_world.Far.Longest:0.0} ms", there && seconds is > 58 and < 62 && least > 0.8f && off < 0.1f && jump < Fastest + 2.5f);
            Check($"{name}: ashore at {goal}, {_player.Position.DistanceTo(_boats.On(to, to.Length - 2)):0.0} m off, grounded {_player.Grounded}, unhurt, companions {string.Join(" and ", _beasts.Select(b => $"{b.Position.DistanceTo(_player.Position):0.0} m off, {b.Position.Y - _player.Position.Y:0.0} m up"))}", _beasts.Count == 2 && _beasts.TrueForAll(b => b.Position.DistanceTo(_player.Position) < 9 && b.Position.Y > land.Sea - 1) && _aboard is null && _player.Grounded && !_fight.Deep && _player.Position.DistanceTo(_boats.On(to, to.Length - 2)) < 0.5f && life.Hp >= hp - 0.01); await Shoot($"{way.Id}-4-ashore");
            Quiet(); var dry = way.Lair && !back ? await Ring() : await Walk(On(to, -4)) && _player.Grounded; Check($"{name}: on foot to land", dry && !_fight.Deep); if (way.Lair && !back) await Walk(On(to, to.Length - 2));
        }

        async Task<bool> Ring()
        {
            var wet = false; foreach (var r in earth.LairRocks.Skip(1).Concat(earth.LairRocks.Take(1))) { var on = land.Here(r.X, r.Z); var ok = await Run(30, () => new Intent { Move = new Vector3(on.X - _player.Position.X, 0, on.Y - _player.Position.Z).Normalized() }, () => { wet |= _fight.Deep; foreach (var c in _creatures) c.Forget(); return new Vector2(_player.Position.X, _player.Position.Z).DistanceTo(on) < 1.5f; }); if (!ok) { GD.Print($"     stuck {new Vector2(_player.Position.X, _player.Position.Z).DistanceTo(on):0.0} m before a rock, floor {_player.Position.Y - land.Sea:0.0}"); return false; } if (r == earth.LairRocks[3]) await Shoot("lair-ring"); }
            Check("around the ring of rocks without swimming", !wet); return !wet;
        }

        // Nobody sails away from a fight, and mounts and companions.
        var ferry = earth.Boats.First(b => !b.Lair); if (_boatShots is null)
        {
            await To(On(ferry.A, -4)); Quiet(); life.Belongings!.Coin = 20; await Walk(On(ferry.A, ferry.A.Length - 2)); await Run(0.2f); Quiet();
            var boar = Spawn(Kind.Boar, _player.Position + new Vector3(2, 0, 0)); _fight.Engage(boar.Foe); await Run(Beat); var word = _hud.Offered; Check($"nobody sails out of a fight: in one {_fight.InFight}, \"{word}\", {_fight.Board(ferry, false)}", _fight.InFight && word?.Contains(Areas.PlaceName(_content, ferry.To)) != true && _fight.Board(ferry, false) == BoatUse.NotNow && life.Belongings.Coin == 20);
            foreach (var c in _creatures) c.Forget(); Quiet(); await Run(0.2f);
        }
        // What the towns say, and where the trail to the jetty is drawn.
        for (var i = 0; i < 1200 && !_chart!.IsCompleted; i++) await Frame(); var chart = await _chart!; foreach (var b in earth.Boats.Where(b => !b.Lair)) foreach (var (a, z) in new[] { (b.From, b.To), (b.To, b.From) })
        {
            var p = earth.Places.First(p => p.Id == a); life.ContextsSeen.Clear(); life.VisitedRegions.Add(p.Land); life.ContextsSeen[Formulas.Context("discover", p.Id, p.Land)] = 1; var sign = chart.Map.Signs(life).FirstOrDefault(s => s.Boat && s.From.Id == a && s.To == z); Check($"{Areas.PlaceName(_content, a)} names {Areas.PlaceName(_content, z)} by ferry, {sign?.Minutes:0.0} minutes", sign is { Minutes: > 1 and < 60 } || life.HasFound(new(z, earth.Places.First(p => p.Id == z).Land)));
        }
        await To(On(ferry.B, -4)); Quiet(); OpenMap(); for (var i = 0; i < 60 && _map!.Names.Count == 0; i++) await Frame(); await Shoot("map"); CloseMap(); await Frame();
        // A Goblin takes the wrecks at the lair apart, each of them once.
        if (_boatShots is null)
        {
            _race = "goblin"; luck = 1; while (WorldGround.Of(_content.Lands, WorldGenerator.Build(_content.Lands, LifeWorld.Next(_soul, luck))) is var g && !g.Boats.Any(b => b.Lair)) luck++;
            _withBeasts = 0; _chance = new SavedLuck(luck); BeginLife(Holding(null)); await Frame(); await Run(0.6f); land = _world.Wide!; var gives = _content.RaceSkills.Wreck; var goods = _fight.Life.Belongings!.Goods; var taken = 0;
            foreach (var w in land.Earth.LairWrecks) { goods.Clear(); await To(land.Here(w.X, w.Z) + new Vector2(2.5f, 0)); Quiet(); await Run(0.2f); var word = _hud.Offered; await Run(Beat, () => new Intent { Use = true }); await Run(0.2f); if (word == Ui.Word(_content, "wreck.key") && _hud.Offered != word && gives.All(t => goods.GetValueOrDefault(t.Key) == t.Value)) taken++; else GD.Print($"     \"{word}\", then \"{_hud.Offered}\", {string.Join(", ", goods)}"); }
            Check($"a Goblin takes {taken} of {land.Earth.LairWrecks.Count} wrecks apart, once each", taken == 3 && land.Earth.LairWrecks.Count == 3);
        }
        foreach (var c in _creatures) c.Forget(); GD.Print(bad == 0 ? "The boats go." : $"{bad} went wrong."); Closing.Quit(GetTree(), bad == 0 ? 0 : 1);
    }
}
