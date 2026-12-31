using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>The towns, leylines and boats of a whole world that a server decides. It says who goes where; this shows the journey, and holds the player still until the ground and the town at the other end stand.</summary>
public partial class Main
{
    /// <summary>Whoever is put farther off than this has come to a place that may not be built yet.</summary>
    private const float FarOff = 60;
    /// <summary>When the leylines began to pull, and for how many seconds. 0 while they don't.</summary>
    private double _leyBegan, _sailsSince;
    private float _leyFor, _seaDark;
    private Vector3 _put;
    private int _journeys, _rides, _lookedAround;

    private void BeginWaysTogether()
    {
        AddChild(_towns = new Towns()); _towns.Setup(_world, _stations, _content); _world.Towns = _towns; AddChild(_boats = new Boats()); _boats.Setup(_world); _aboard = null; AddChild(_places = new Places()); _places.Setup(_world, _fight, _effects);
    }

    /// <summary>Stay in the dark until everything here stands.</summary>
    private void WaitHere(Vector3? at = null) { if (_world.Wide is null) return; _put = at ?? _player.Position; _arrived = 0; _arrivedAt = Engine.GetPhysicsFrames(); _hud.Fade(1); }

    /// <returns>Whether the player is on deck, or in the dark between two places, so that they can't do anything.</returns>
    private bool Underway(float dt)
    {
        var below = _world.Below is not null; _towns.Step(dt, _player.Position, _world.Night, below); _boats.Step(_player.Position); _places.Step(dt, below); StepTowns(); StepGates();
        foreach (var f in _link!.Others) if (f.Doing == Doing.Sail && _partners.GetValueOrDefault(f.Number) is { } on) { var turn = new Basis(Vector3.Up, on.Yaw); _boats.Carries(f.Number, on.Position - turn * (Voyage.Stands.Seen() + Vector3.Up * Boats.Deck), on.Yaw); }
        _boats.Carry([.. _link.Others.Where(f => f.Doing == Doing.Sail).Select(f => f.Number)]);
        if (_leyFor > 0) _hud.Fade(Mathf.Clamp(((float)(_link.Time - _leyBegan) / _leyFor - FadeFrom) / (1 - FadeFrom), 0, 1));
        if (_aboard is not { } r) return Arriving(dt) || DenSettles;
        r.Age = (float)Math.Clamp(_link.Time - _sailsSince, 0, r.Voyage.Seconds); r.Far = r.Age >= r.Voyage.Half; Deck(r, r.Voyage.Meters(r.Age), dt);
        var dark = r.Far && r.Voyage.Skips && (!_world.Far!.Solid(_player.Position) || !_boats.Stands(_player.Position)) ? 1 : Darkness(r); _seaDark = dark > _seaDark ? dark : Mathf.MoveToward(_seaDark, dark, dt / Darkens); _hud.Fade(_seaDark); return true;
    }

    /// <summary>A step, a leap or a blow of their own takes the player out of it.</summary>
    private void WatchLeylinesTogether(Intent want) { if (_leyFor > 0 && Leaves(want)) { _leyFor = 0; _hud.Fade(0); _link!.Press(Press.Travel, skill: Passages.Stop); } }

    private void OnWayNews(Event e)
    {
        switch ((WayNews)e.Who)
        {
            case WayNews.Visited: SeesShrine(e.Text); GD.Print($"Came to the shrine of {e.Text}."); break;
            case WayNews.Follows: _leyFor = e.A; _leyBegan = _link!.Time; break;
            case WayNews.Stays: StaysHere((LeyUse)(int)e.A); GD.Print($"The leylines don't lead to {e.Text}: {(LeyUse)(int)e.A}."); break;
            case WayNews.Broken: _leyFor = 0; _hud.Fade(0); _hud.Notice("ley.broken"); break;
            case WayNews.Boards when _world.Wide!.Earth.Boats.FirstOrDefault(b => b.Id == e.Text) is { } way: _rides++; _seaDark = 0; _sailsSince = _link!.Time + Event.Until(e.B, _link.Time); Aboard(way, e.A > 0); break;
            case WayNews.Waits: if ((BoatUse)(int)e.A == BoatUse.TooPoor && _boats.At(_player.Position) is { } at) _hud.Notice("boat.poor", _fight.Fare(at.Way, at.Back)); else _hud.Notice("boat.not_now"); break;
            case WayNews.Seen: _lookedAround++; if (Array.Find(Places.All, s => s.Id == e.Text) is { } sight) _places.Shine(sight); _hud.Notice("found", _hud.Word($"place.{e.Text}")); GD.Print($"Found {e.Text} for {e.A:0} XP."); break;
        }
    }

    /// <summary>The server has put the body somewhere else.</summary>
    /// <param name="off">How far that is.</param>
    private void OnMovedOn(string why, float off)
    {
        _leyFor = 0; _hud.Fade(0); var far = off > FarOff && !Dungeon.Under(_player.Position);
        if (why == Fighter.ByBoss) { if (far) WaitHere(); _camera.Snap(_player.Position, _world); return; }
        if (why == Passages.ByLeyline)
        {
            _journeys++; far = true; _player.Yaw = ShrineHere() is { } to && _towns.Outside(to) is { } outside ? outside.Yaw : 0; GD.Print($"Along the leyline to {ShrineHere()}.");
        }
        else if (why == Passages.Ashore)
        {
            var there = _world.Far!.Solid(_player.Position) && _boats.Stands(_player.Position); far = !there; if (_aboard is { } r) { _player.Yaw = Boats.Out(Ends(r)) + Mathf.Pi; _hud.Notice("boat.arrived", Areas.PlaceName(_content, r.Back ? r.Way.From : r.Way.To)); GD.Print($"Ashore from {r.Way.Id}."); }
        }
        _aboard = null; _boats.Sailing = null; if (far) WaitHere(); if (!far && why != Passages.Ashore) return; _whereIn = 0; _camera.Yaw = _player.Yaw; _camera.Snap(_player.Position, _world);
    }
}
