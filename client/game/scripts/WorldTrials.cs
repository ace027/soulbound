using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--lives": two lives of one soul get two different worlds. Falls, revivals and saves in between change neither, and a life saved on land that has moved since wakes at the wayshrine.</summary>
public partial class Main
{
    private bool _tryLives;
    private async void TryLives() { try { await PlayLives(); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task PlayLives()
    {
        var bad = 0; var beats = 0; void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Frame() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
        async Task<bool> Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) return true; if (++beats % 4 == 0) await Frame(); } return until is null; }
        // The world as anybody would find it: heights and water on a wide grid, and where the towns stand.
        string Seen() { var h = new HashCode(); for (var z = -4000; z <= 4000; z += 400) for (var x = -4000; x <= 4000; x += 400) { h.Add(MathF.Round(_world.Height(x, z), 2)); h.Add(_world.Water(new Vector3(x, 0, z)) > -900); } return $"{h.ToHashCode():x8} {string.Join(" ", _world.Wide!.Earth.Places.Where(p => p.Kind == PlaceKind.Haven).Select(p => p.Id))}"; }
        async Task Far() { var at = _world.Wide!.Earth.Places.First(p => p.Kind == PlaceKind.Haven && p.Id != "dawnwick"); var here = _world.Wide.Here(at.X, at.Z); Stand(_world.On(here.X, here.Y), 1); for (var i = 0; i < 8 || !_world.Far!.Ready(_player.Position); i++) await Frame(); Stand(_world.On(here.X, here.Y), 1); await Run(0.5f); }
        bool OnGround() => Math.Abs(_player.Position.Y - _world.Height(_player.Position.X, _player.Position.Z)) < 0.8f;
        async Task Back(SavedGame game) { PickUpFrom(game); for (var i = 0; i < 400 && _resuming is not null; i++) await Frame(); Hold(false); await Run(0.3f); }
        SavedGame Copy() => SavedGame.Read(_content, Now().Write(_content));
        _chance = new SavedLuck(7); BeginLife(Holding(null)); await Frame(); await Run(0.2f);

        var first = _fight.Life.World!; var one = Seen(); Check($"the first life has a world of its own: {first.Seed:x16}, towns {one[9..]}, there in {Moving.All:0.0} s", _world.Wide!.Seed == first.Seed && !first.Moved);
        await Far(); Check($"stands far out at {_player.Position}, on the ground {OnGround()}", OnGround());
        var where = _player.Position; await Back(Copy()); Check($"saved and loaded there: the same world, {_player.Position.DistanceTo(where):0.00} m off, moved {_moved}", _fight.Life.World == first && Seen() == one && _player.Position.DistanceTo(where) < 0.1f && !_moved && OnGround());

        // A save made on land that has changed since: the place could be inside a hill now.
        var old = Copy(); old.Life!.World = first with { Land = WorldGround.Version - 1 }; await Back(old); var shrine = _world.Shrines[0];
        Check($"on land that has moved since it wakes {_player.Position.DistanceTo(shrine):0.0} m from the wayshrine, and is told: {_hud.Noticed}", _player.Position.DistanceTo(shrine) < 10 && _hud.Noticed == Ui.Word(_content, "save.moved") && _fight.Life.World == first && Seen() == one);
        await Far(); where = _player.Position; await Back(Copy()); Check("but only once", _player.Position.DistanceTo(where) < 0.1f && !_moved);

        // A life from before there were worlds.
        old = Copy(); old.Life!.World = null; await Back(old); var given = _fight.Life.World; Check($"a life without a world gets one, {given?.Seed:x16}", given is { Moved: false } && _world.Wide!.Seed == given.Seed);
        old = Copy(); await Back(old); Check("and keeps it", _fight.Life.World == given); first = given!; one = Seen();

        async Task FallHere() { _fight.Life.Hp = 0.5; var boar = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0); Stand(boar.Position + new Vector3(0, 0, -3), 0); boar.Provoke(); await Run(30, until: () => _fallen is not null); }
        await FallHere(); Check("falls", _fallen is not null); var up = _fight.Revive(); if (up) Rescue(); await Run(3, until: () => _fallen is null); Check("and is helped up in the same world", up && _fallen is null && _fight.Life.World == first && Seen() == one);

        await FallHere(); _fight.LetGo(); await Run(6, until: () => _drift is not null); Check($"in the Drift the soul remembers its last world, and the next is already being made: {_landAhead is not null}", _drift is not null && _soul.LastWorld == first && _landAhead is not null);
        if (_drift is not null) { await _landAhead!; await Run(16); _drift.BeReborn(); await Run(6); _drift.PickBirthright(); _drift.Wake(); await Run(3, until: () => _drift is null || _arming is not null); TakeAny(); await Run(0.2f); }
        var second = _fight.Life.World!; var two = Seen(); Check($"the second life has another world: {second.Seed:x16}, towns {two[9..]}", _soul.Lives == 1 && second.Seed != first.Seed && _world.Wide!.Seed == second.Seed && two != one);
        Check($"changing worlds held up the game for {Moving.All:0.00} s, {Moving.Land:0.00} s of that for the land", Moving.Land < 0.05 && Moving.All < 1.5);
        string Year(ulong seed) { var now = new WorldCalendar(_content.Calendar, _world.Days, _content.Lands.Facts(seed)).Season(0); return $"{now.Season} {now.Day}"; } GD.Print($"     begins on {Year(first.Seed)}, then on {Year(second.Seed)}");
        await Far(); Check("and stands on its ground too", OnGround()); await Back(Copy()); Check("the soul still knows the world before", _soul.LastWorld == first && _fight.Life.World == second);
        await Run(2, () => new Intent { Move = Vector3.Right }); Check($"and walks on at {_player.Speed:0.0} m/s", _player.Speed > 3);
        GD.Print(bad == 0 ? "Every life has its world." : $"{bad} went wrong."); Closing.Quit(GetTree(), bad == 0 ? 0 : 1);
    }
}
