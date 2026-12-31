using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// Every life has the whole world of its own seed around Dawnwick, and the next life another one. "--patch" leaves it out, for tests that only need the land around the town and for what a server of today knows. Shots begin without it, too; those of the big world ask for theirs, see <see cref="In"/>.
/// </summary>
public partial class Main
{
    private bool _worlds = !OS.GetCmdlineUserArgs().Contains("--patch") && new[] { "--world", "--map", "--join", "--gate", "--clip" }.All(o => Asked(o) is null);
    private bool _newlyPlaced;
    /// <summary>The land of the life to come, worked out while the soul is in the Drift or tells its first words.</summary>
    private Task<Land>? _landAhead;
    /// <summary>How long the last change of worlds held up the game, and how much of that was waiting for the land, in seconds.</summary>
    internal (double All, double Land) Moving { get; private set; }

    private ulong Luck => _chance is SavedLuck saved ? saved.State : (ulong)(_seed + _soul.Lives);

    /// <summary>Begin working out the next life's land.</summary>
    private void LookAhead() { if (_worlds) LookAt(LifeWorld.Next(_soul, Luck)); }
    /// <summary>The same for a life that may go on, while its player is still at the first page.</summary>
    private void LookAhead(SavedGame saved) { if (_worlds && saved.Life is { } life) LookAt(life.World?.Seed ?? LifeWorld.Next(saved.Soul, Luck)); }
    private void LookAt(ulong seed) => _landAhead = Task.Run(() => new Land(new WideLand(_content, seed)));

    /// <summary>A life without a world gets one: a new life, or one from before lives had worlds. Then the game puts that world around it.</summary>
    private void SettleIn(LifeState life)
    {
        _newlyPlaced = life.World is null; if (_newlyPlaced) life.Towns.Lists = _content.People.Towns.Lists; life.World ??= _landAhead is { } ahead && _soul.LastWorld is null ? LifeWorld.New(_content, ahead.Result.Wide!.Seed) : LifeWorld.New(_content, LifeWorld.Next(_soul, Luck));
        if (!_worlds || _world.Wide?.Seed == life.World.Seed) { _world.Slept = life.SleptMinutes * 60; return; }
        var begun = Time.GetTicksUsec(); var land = _landAhead is { } known && known.Result.Wide!.Seed == life.World.Seed ? known.Result : new Land(new WideLand(_content, life.World.Seed)); var waited = (Time.GetTicksUsec() - begun) / 1e6; _landAhead = null;
        // The hour stays, but another world is on its own first day.
        foreach (var old in (Node[])[_boats, _towns, _stations, _growing, _wares, _dungeon, _world]) { RemoveChild(old); old.QueueFree(); }
        AddChild(_world = new World { Wide = land.Wide, Land = land, Seed = life.World.Seed, Days = _world.Days, Age = _world.Now % (_world.Days.DayMinutes * 60), Slept = life.SleptMinutes * 60, Hold = _world.Hold }); _camera.Sight = 3600;
        AddChild(_dungeon = new Dungeon()); _dungeon.Setup(_world, _effects); BeginGround(); Moving = ((Time.GetTicksUsec() - begun) / 1e6, waited);
    }
}
