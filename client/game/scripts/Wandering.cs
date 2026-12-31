using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Where the player is in the wide world: which land counts, what they find by coming there, and what the corner of the screen says. <see cref="Whereabouts"/> knows the answers.</summary>
public partial class Main
{
    private const float LookForPlacesEvery = 0.5f;
    private Whereabouts? _where;
    private bool _inATown;
    private float _whereIn;
    /// <summary>Whose names have been shown. A place shows its name at once, but counts as found only when the fighting is over.</summary>
    private readonly HashSet<string> _named = [];

    private MapScreen? _map;
    private Task<Chart>? _chart;
    private WideLand? _charted;

    private void BeginWhere() { _where = _world.Wide is { } land ? new Whereabouts(_content, land.Earth) : null; if (_charted != _world.Wide) { _highest.Clear(); _charted = _world.Wide; _chart = _charted is null ? null : Chart.Draw(_content, _charted); } BeginCores(); _whereIn = 0; _inATown = false; _atGate = null; BeginLeylines(); _named.Clear(); if (_where is not null) _hud.WithMap(); }

    // ---- the map ----------------------------------------------------------------

    /// <param name="journeys">At a shrine: where the leylines lead.</param>
    private void OpenMap(Journeys? journeys = null)
    {
        if (_world.Wide is not { } land || _chart is null || _map is not null) return; if (!MayEvolve || Dungeon.Under(_player.Position)) { _hud.Notice("bag.not_now"); return; } if (!_chart.IsCompletedSuccessfully) { _hud.Notice("map.wait"); return; }
        Pause(true); AddChild(_map = new MapScreen()); _map.Closed += CloseMap; _map.Setup(_content, land, _chart.Result, _fight.Life, _player.Position, _player.Yaw, _hud.PlaceName, journeys, _where!.Around(_fight.Life, land.There(_player.Position.X, _player.Position.Z).X, land.There(_player.Position.X, _player.Position.Z).Z, _fight.Powers.MapMeters).ToList(), _world.Deep ? [] : _fight.SkyAhead(_world.Clock, _world.Age).ToList(), HuntSigns(), _fight.Gifts.Leylines(land.Earth, land.There(_player.Position.X, _player.Position.Z).X, land.There(_player.Position.X, _player.Position.Z).Z), HomeOnMap(land), _world.Deep ? [] : _fight.StarMap(_world.Clock, _world.Age)); if (_bot is null) Hold(false);
    }

    private MapHome? HomeOnMap(WideLand land) => _fight.Built is { } home && land.There(home.Stone.X, home.Stone.Y) is var (x, z) ? new(x, z, home.Ruin) : null;
    private void CloseMap() { _map?.QueueFree(); _map = null; Pause(false); if (_bot is null && !_tryGifts) Hold(true); }
    private void MapInput(InputEvent e) { if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape or Key.M } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.B or JoyButton.Start }) { GetViewport().SetInputAsHandled(); CloseMap(); } }

    /// <summary>Tells the fight which land, danger and aether are here. A life that comes back has to know it from its first moment on.</summary>
    private void KnowTheLand() { if (_where is null || _den is not null) return; var (x, z) = _world.Wide!.There(_player.Position.X, _player.Position.Z); if (_where.Ashore(x, z)) _fight.Enter(Lifted(_where.At(x, z))); }

    private readonly Dictionary<string, Task<double>> _highest = [];

    /// <summary>For Featherstep: whether the player stands on the highest place of this land that a path leads to. Finding that place takes a moment, so it is looked for beside the game, once for each land.</summary>
    private void StandsHigh(double x, double z)
    {
        var earth = _world.Wide!.Earth; var land = _fight.Region.Id; if (!_highest.TryGetValue(land, out var top)) _highest[land] = top = Task.Run(() => GiftAwakening.Highest(earth, land));
        if (top.IsCompletedSuccessfully && _player.Grounded && _player.Speed < 1) _fight.StandsAt(land, earth.Height(x, z), top.Result);
    }

    private void StepWhere(float dt)
    {
        if (_den is not null) { _whereIn = 0; return; } if (Dungeon.Under(_player.Position)) { _hud.Place(Ui.Word(_content, "place.sunfields_dungeon")); _whereIn = 0; return; }
        if ((_whereIn -= dt) > 0) return; _whereIn = LookForPlacesEvery;
        if (_where is null) { _hud.Place(Areas.NameOf(_content, _fight.Region.Id)); return; }
        var (x, z) = _world.Wide!.There(_player.Position.X, _player.Position.Z); _inATown = _where.InTown(x, z); KnowTheLand(); if (_fallen is not null) return; if (_fight.Holds("featherstep")) StandsHigh(x, z);
        foreach (var place in _where.FoundFrom(x, z, _cores, _world.Age))
        {
            if (_fight.Found(place)) continue; if (_named.Add(place.Id)) _hud.Notice("place.found", Areas.PlaceName(_content, place.Id), Areas.NameOf(_content, place.Land));
            if (_fight.Discover(place) is { } gained) { if (_where.Hints(place)) _fight.FoundTheWay(); OnGained(gained); GD.Print($"Found {place.Id} for {gained.Xp:0} XP."); }
        }
        var area = _where.AreaAt(x, z); _hud.Place(area is not null && _fight.Found(new Findable(area, _fight.Region.Id)) ? Areas.PlaceName(_content, area) : Areas.NameOf(_content, _fight.Region.Id));
    }
}
