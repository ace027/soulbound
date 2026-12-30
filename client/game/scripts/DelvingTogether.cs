using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The dungeons, caves and ways down of the seed in a world with others. There is one of each for everybody, beside the land, and the server says who is in there and what has become of it. This digs the one the player is in, and asks for what they do there.</summary>
public partial class Main
{
    /// <summary>Which one the player is in, or -1.</summary>
    private int _denHere = -1;
    private readonly Dictionary<int, DepthsNews> _denNews = [];
    private int _delved;

    /// <summary>The server may put a body anywhere, and a game may begin down there.</summary>
    private void WatchDens(float dt)
    {
        if (_world.Wide is null) return; Dungeon.Beside ??= _doors.Dens; var here = _doors.Dens.At(_player.Position.X, _player.Position.Z);
        if (here != _denHere) DigTogether(here); if (_den is not { } den) return;
        den.Told = _denNews.GetValueOrDefault(here); den.Step(dt, _world.Age, _player.Position, _fight.Powers.BlowsShowSooner()); Slowed(den); if (den.Caught(_player.Position) is { } line && line != _caught && !_fight.Dodging) { _caught = line; _effects.Shake = Mathf.Max(_effects.Shake, 0.5f); }   // what it takes is the server's to say
        _hud.Place(DenName); var place = _denDoor!.Place; if (_where is not null) _fight.Enter(den.Inner(Lifted(_where.At(place.X, place.Z))));
    }

    private void DigTogether(int den)
    {
        LeaveDen(); _denHere = den; if (den < 0) return; _denDoor = _doors.To(den); _denSolid = Engine.GetPhysicsFrames() + 2; AddChild(_den = new Den { Others = _creatures, Clock = () => _link!.Age + _link.Time, Told = _denNews.GetValueOrDefault(den) }); _den.Setup(_content, _world, _effects, _doors.Dens[den], new DenState(_world.Days.DayMinutes)); _growing.Open(_den.Finds);
        _hud.Notice(_den.Told is { Dark: true, Days: var days } ? days > 1 ? "core.returns" : "core.returns_soon" : "den.entered", _den.Dark ? $"{_den.Told!.Value.Days}" : DenName); _delved++;
    }

    private (string Word, System.Action Use)? OfferDenTogether()
    {
        if (_den is not { } den) return _fight.InFight || Dungeon.Under(_player.Position) || DoorHere is not { } door ? null : (door.Place.Kind switch { PlaceKind.Dungeon or PlaceKind.Knot => "enter.dungeon", PlaceKind.CaveMouth => IsFoot(door) ? "enter.up" : "enter.down", _ => "enter.cave" }, () => _travel = 0);
        if (den.Shrine is { } rest && _fight.AtPeace && _fight.LeyTo is null && _leyFor <= 0 && _player.Position.DistanceTo(rest) < 3.4f) return ("ley.key", () => OpenShrine(""));
        return den.Offer(_player.Position, _fight.InFight, () => _travel = 0, _ => { }, (what, how) => _link!.Press(Press.Delve, (int)what, how));
    }

    /// <summary>The body stands on the other side of a door that isn't the old ruin's.</summary>
    /// <returns>False if it is.</returns>
    private bool ThroughDenDoor()
    {
        var was = _denHere; var here = _world.Wide is null ? -1 : _doors.Dens.At(_player.Position.X, _player.Position.Z); if (was < 0 && here < 0) return false;
        if (here >= 0) { DigTogether(here); _player.Yaw = _den!.FarEnd is { } far && _player.Position.DistanceTo(far) < 3 ? Mathf.Pi : 0; }
        // The land at the far end of a way down may still have to come up around the player.
        else { LeaveDen(); _denHere = -1; _travel = -1; _player.Yaw = _doors.Near(_player.Position)?.Yaw ?? 0; }
        _camera.Yaw = _player.Yaw; _camera.Snap(_player.Position, _world); GD.Print(here >= 0 ? $"Went into {_doors.Dens.Place(here).Id}." : $"Came out of {_doors.Dens.Place(was).Id}."); return true;
    }

    /// <summary>What the last core that broke has given to the land above, if that had room for more.</summary>
    private string? _untied;
    /// <summary>All the cores that have broken in this world, told anew whenever one does.</summary>
    private void OnCores(Event e)
    {
        if (_cores is null || _where is null) return; _cores.Whole(); foreach (var word in e.Text.Split(',')) if (int.TryParse(word, out var den) && den >= 0 && den < _doors.Dens.Count && _doors.Dens.Plan(den).Aspect is { } aspect) { var place = _doors.Dens.Place(den); _untied = _cores.Broke(place, aspect, _where.At(place.X, place.Z)) ? aspect : null; }
    }

    private void OnDenNews(DepthsNews news)
    {
        var before = _denNews.TryGetValue(news.Den, out var known) ? known : (DepthsNews?)null; _denNews[news.Den] = news; if (news.Den != _denHere || _den is not { } den) return;
        den.Told = news; if (before is { Open: false } && news.Open) den.Gleam(); if (before is { Dark: true } && !news.Dark) _hud.Notice("core.back"); if (news.By < 0) return;
        den.Burst(); if (news.By == _link!.You && _untied is { } more) _hud.Notice("core.unties", _content.Name("aspect", more)); else if (news.By == _link.You) _hud.Notice("core.dark"); else _hud.Notice("core.dark_by", _link.NameOf(news.By)); GD.Print($"The core of {_doors.Dens.Place(news.Den).Id} is shattered by {_link.NameOf(news.By)}.");
    }
}
