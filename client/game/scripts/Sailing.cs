using System;
using System.Collections.Generic;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>A ride with a boat: a coin into the box at the jetty, a minute on deck, and ashore at the other end. <see cref="WorldGround.Boats"/> knows the ways, <see cref="LiveCombat.Board"/> the fare, and <see cref="Boats"/> builds what one sees.</summary>
public partial class Main
{
    private const float Darkens = 1.2f; private const double Ashore = Voyage.Ashore;
    private Boats _boats = null!;
    /// <summary>The ride: which boat, which way, how many seconds it has taken, and whether the far half of it is there.</summary>
    private sealed class Ride { public required Voyage Voyage; public BoatWay Way => Voyage.Way; public bool Back => Voyage.Back; public float Age, Waited; public bool Far; }
    private Ride? _aboard;
    private ulong _planksAt;

    private static BoatLanding Ends(Ride r) => r.Voyage.End;

    private (string Word, Action Use)? OfferBoat()
    {
        if (!_fight.AtPeace || _boats.At(_player.Position) is not { } at) return null; var to = Areas.PlaceName(_content, at.Back ? at.Way.From : at.Way.To); var fare = _fight.Fare(at.Way, at.Back);
        _offered = (_fight.Life.Belongings?.Coin ?? 0) < fare ? Ui.Word(_content, "boat.poor", fare) : fare == 0 ? Ui.Word(_content, "boat.back", to) : Ui.Word(_content, "boat.key", to, fare); return ("boat", () => { if (_link is null) Embark(at.Way, at.Back); else _link.Press(Press.Travel, skill: Passages.Boat); });
    }

    private void Embark(BoatWay way, bool back)
    {
        switch (_fight.Board(way, back)) { case BoatUse.NotNow: _hud.Notice("boat.not_now"); return; case BoatUse.TooPoor: _hud.Notice("boat.poor", _fight.Fare(way, back)); return; }
        Aboard(way, back);
    }

    private void Aboard(BoatWay way, bool back)
    {
        _aboard = new Ride { Voyage = new(_world.Wide!.Shape, way, back, _content.Config.Spec.Boats.Seconds) }; _boats.Sailing = way; _hud.Offer(null); _hud.Notice("boat.sails", Areas.PlaceName(_content, back ? way.From : way.To)); GD.Print($"Aboard {way.Id}, {way.Meters:0} m to {(back ? way.From : way.To)}.");
    }

    /// <returns>Whether the player is on deck, so that nothing else may happen.</returns>
    private bool Sails(float dt)
    {
        if (Engine.GetPhysicsFrames() < _planksAt) return true; _boats.Step(_player.Position);
        if (_aboard is not { } r) return false; var v = r.Voyage; var half = v.Half; var skips = v.Skips;
        if (r.Age + dt >= half && !r.Far)
        {
            // In the dark the boat comes near the other shore, and waits there until that shore stands.
            if (skips) { _hud.Fade(1); Deck(r, v.Meters(half, true), 0); r.Waited += dt; if (r.Waited < 0.1f || (!_world.Far!.Solid(_player.Position) || !_boats.Stands(_player.Position)) && r.Waited < 10 || !_world.Far.Shown(_player.Position) && r.Waited < 5) { Look(0); return true; } }
            r.Far = true;
        }
        r.Age += dt; if (r.Age >= v.Seconds || _fight.Fallen) { Disembark(r); return false; }
        Deck(r, v.Meters(r.Age, r.Far), dt);
        _hud.Fade(Darkness(r)); _fight.Sheltered = false; _fight.Outside = new Surroundings(Areas.HazardsAt(_content, _fight.Region.Id), _fight.Region.DangerTier, Safe: true, Aside: true);
        if (_fight.Advance(dt) is { } end) OnFightOver(end); StepTorch(); Look(dt); return true;

        void Look(float step) { RenderingServer.GlobalShaderParameterSet(Names.Of("walker"), _player.Position); _camera.Follow(step, _world, _player.Position, null, _effects.Shake); _hud.Compass.Look(_camera.Forward); _hud.Refresh(step, _fight, null); _hud.Track(step, QuestNotes); }
    }

    /// <summary>A longer way goes dark in the middle of the sea, and light again near the other shore.</summary>
    private static float Darkness(Ride r) => r.Voyage.Skips ? Math.Clamp(1 - (Math.Abs(r.Age - r.Voyage.Half) - 0.2f) / Darkens, 0, 1) : 0;

    /// <summary>Boat, player and companions so many meters along the way. </summary>
    private void Deck(Ride r, float meters, float dt)
    {
        var (boat, yaw) = r.Voyage.Boat(meters, r.Age); _boats.Put(r.Way, boat.Seen(), yaw); _player.Ride(Voyage.On(boat, yaw, Voyage.Stands).Seen(), yaw, dt);
        for (var i = 0; i < _beasts.Count; i++) _beasts[i].Ride(Voyage.On(boat, yaw, new(i % 2 == 0 ? 0.8f : -0.8f, 0, -2.4f - i / 2 * 1.4f)).Seen(), yaw, dt);
    }

    private void Disembark(Ride r)
    {
        var end = Ends(r); _aboard = null; _boats.Sailing = null; _hud.Fade(0); var yaw = Boats.Out(end) + Mathf.Pi; _player.Place(_boats.On(end, end.Length - Ashore) + Vector3.Up * 0.2f, yaw);
        for (var i = 0; i < _beasts.Count; i++) _beasts[i].Stand(_boats.On(end, end.Length - Ashore - 2.5 - i * 1.5) + Vector3.Up * 0.2f, yaw);
        _camera.Yaw = yaw; _camera.Snap(_player.Position, _world); _whereIn = 0; _hud.Notice("boat.arrived", Areas.PlaceName(_content, r.Back ? r.Way.From : r.Way.To)); GD.Print($"Ashore from {r.Way.Id}.");
    }

    /// <summary>A save on the water has them at the jetty they paid for, so that nobody wakes in the open sea. Afterward they are on deck again.</summary>
    private void AsIfAshore(Action save)
    {
        if (_aboard is not { } r) { save(); return; }
        var end = Ends(r); var was = _player.Position; var yaw = _player.Yaw; List<(Companion, Vector3)> own = [.. _beasts.ConvertAll(b => (b, b.Position))]; var to = _boats.On(end, end.Length - Ashore); _player.Ride(to, Boats.Out(end) + Mathf.Pi, 0); foreach (var b in _beasts) b.Ride(to, b.Yaw, 0);
        try { save(); } finally { _player.Ride(was, yaw, 0); foreach (var (b, at) in own) b.Ride(at, yaw, 0); }
    }

    /// <summary>Whoever wakes on a jetty needs its planks at once.</summary>
    private void WakeOnPlanks() { _aboard = null; _boats.Sailing = null; if (_boats.Under(_player.Position)) _planksAt = Engine.GetPhysicsFrames() + 3; }
}
