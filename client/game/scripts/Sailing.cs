using System;
using System.Collections.Generic;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>A ride with a boat: a coin into the box at the jetty, a minute on deck, and ashore at the other end. <see cref="WorldGround.Boats"/> knows the ways, <see cref="LiveCombat.Board"/> the fare, and <see cref="Boats"/> builds what one sees.</summary>
public partial class Main
{
    /// <summary>The fastest a boat goes, in meters a second. A longer way goes dark in the middle of the sea, and light again near the other shore.</summary>
    private const float Fastest = 9, Starts = 2, Darkens = 1.2f, Ashore = 2;
    private Boats _boats = null!;
    /// <summary>The ride: which boat, which way, how many seconds it has taken, and whether the far half of it is there.</summary>
    private sealed class Ride { public required BoatWay Way; public required bool Back; public float Age, Waited; public bool Far; }
    private Ride? _aboard;
    private ulong _planksAt;

    private BoatLanding Ends(Ride r) => r.Back ? r.Way.A : r.Way.B;

    private (string Word, Action Use)? OfferBoat()
    {
        if (!_fight.AtPeace || _boats.At(_player.Position) is not { } at) return null; var to = Areas.PlaceName(_content, at.Back ? at.Way.From : at.Way.To); var fare = _fight.Fare(at.Way, at.Back);
        _offered = (_fight.Life.Belongings?.Coin ?? 0) < fare ? Ui.Word(_content, "boat.poor", fare) : fare == 0 ? Ui.Word(_content, "boat.back", to) : Ui.Word(_content, "boat.key", to, fare); return ("boat", () => Embark(at.Way, at.Back));
    }

    /// <summary>A wreck at the lair, for somebody who can take one apart. Its hull stays where it is.</summary>
    private (string Word, Action Use)? OfferWreck()
    {
        if (_world.Below is not null || _world.Wide is not { } wide) return null; var here = new Vector2(_player.Position.X, _player.Position.Z);
        for (var i = 0; i < wide.Earth.LairWrecks.Count; i++)
        {
            var w = wide.Earth.LairWrecks[i]; var id = $"lair.{i}"; if (wide.Here(w.X, w.Z).DistanceTo(here) > w.Radius + 1 || !_fight.MayBreakUp(id)) continue;
            _offered = Ui.Word(_content, "wreck.key"); return ("boat", () => { if (_fight.BreaksUp(id) is { } got) OnLoot(got.Found, got.TooHeavy, AtFeet()); });
        }
        return null;
    }

    private void Embark(BoatWay way, bool back)
    {
        switch (_fight.Board(way, back)) { case BoatUse.NotNow: _hud.Notice("boat.not_now"); return; case BoatUse.TooPoor: _hud.Notice("boat.poor", _fight.Fare(way, back)); return; }
        _aboard = new Ride { Way = way, Back = back }; _boats.Sailing = way; _hud.Offer(null); _hud.Notice("boat.sails", Areas.PlaceName(_content, back ? way.From : way.To)); GD.Print($"Aboard {way.Id}, {way.Meters:0} m to {(back ? way.From : way.To)}.");
    }

    /// <summary>How far a boat has come after so many seconds. It starts slowly.</summary>
    private static float Sailed(float seconds, float speed) => seconds < 2 * Starts ? speed * seconds * seconds / (4 * Starts) : speed * (seconds - Starts);

    /// <summary>A spot so many meters along a boat's way, and where the way leads there.</summary>
    private static (Vector2 At, Vector2 To) Along(WideLand land, Ride r, float meters)
    {
        var line = r.Way.Line; var n = line.Count; Vector2 P(int i) { var (x, z) = line[r.Back ? n - 1 - i : i]; return land.Here(x, z); }
        Vector2 Spot(float m) { for (var i = 1; i < n; i++) { Vector2 a = P(i - 1), b = P(i); var d = a.DistanceTo(b); if (m <= d || i == n - 1) return a.Lerp(b, d <= 0 ? 0 : Math.Clamp(m / d, 0, 1)); m -= d; } return P(0); }
        var whole = (float)r.Way.Meters; return (Spot(meters), (Spot(Math.Min(meters + 6, whole)) - Spot(Math.Max(meters - 6, 0))).Normalized());
    }

    /// <returns>Whether the player is on deck, so that nothing else may happen.</returns>
    private bool Sails(float dt)
    {
        if (Engine.GetPhysicsFrames() < _planksAt) return true; _boats.Step(_player.Position);
        if (_aboard is not { } r) return false; var land = _world.Wide!; var all = (float)_content.Config.Spec.Boats.Seconds; var half = all / 2; var whole = (float)r.Way.Meters; var speed = Math.Min(Fastest, whole / (all - 2 * Starts)); var skips = speed * (all - 2 * Starts) < whole - 1;
        if (r.Age + dt >= half && !r.Far)
        {
            // In the dark the boat comes near the other shore, and waits there until that shore stands.
            if (skips) { _hud.Fade(1); Deck(r, land, whole - Sailed(half, speed), 0); r.Waited += dt; if (r.Waited < 0.1f || (!_world.Far!.Solid(_player.Position) || !_boats.Stands(_player.Position)) && r.Waited < 10 || !_world.Far.Shown(_player.Position) && r.Waited < 5) { Look(0); return true; } }
            r.Far = true;
        }
        r.Age += dt; if (r.Age >= all || _fight.Fallen) { Disembark(r); return false; }
        Deck(r, land, r.Far ? whole - Sailed(all - r.Age, speed) : Sailed(r.Age, speed), dt);
        _hud.Fade(skips ? Math.Clamp(1 - (Math.Abs(r.Age - half) - 0.2f) / Darkens, 0, 1) : 0); _fight.Sheltered = false; _fight.Outside = new Surroundings(Areas.HazardsAt(_content, _fight.Region.Id), _fight.Region.DangerTier, Safe: true, Aside: true);
        if (_fight.Advance(dt) is { } end) OnFightOver(end); StepTorch(); Look(dt); return true;

        void Look(float step) { RenderingServer.GlobalShaderParameterSet(Names.Of("walker"), _player.Position); _camera.Follow(step, _world, _player.Position, null, _effects.Shake); _hud.Compass.Look(_camera.Forward); _hud.Refresh(step, _fight, null); _hud.Track(step, QuestNotes); }
    }

    /// <summary>Boat, player and companions so many meters along the way. At a jetty the boat lies across its end.</summary>
    private void Deck(Ride r, WideLand land, float meters, float dt)
    {
        var (at, to) = Along(land, r, meters); var course = Mathf.Atan2(to.X, to.Y); var rest = (float)r.Way.Meters - meters; var end = r.Back == meters < rest ? r.Way.B : r.Way.A; var across = Boats.Out(end) + Mathf.Pi / 2; if (Math.Abs(Mathf.AngleDifference(across, course)) > Mathf.Pi / 2) across += Mathf.Pi;
        var yaw = Mathf.LerpAngle(across, course, Mathf.SmoothStep(3, 14, Math.Min(meters, rest))); _boats.Put(r.Way, new Vector3(at.X, land.Sea + 0.05f * Mathf.Sin(r.Age * 1.1f), at.Y), yaw);
        var deck = new Transform3D(new Basis(Vector3.Up, yaw), new Vector3(at.X, land.Sea + Boats.Deck + 0.05f * Mathf.Sin(r.Age * 1.1f), at.Y)); _player.Ride(deck * new Vector3(0, 0, -0.6f), yaw, dt);
        for (var i = 0; i < _beasts.Count; i++) _beasts[i].Ride(deck * new Vector3(i % 2 == 0 ? 0.8f : -0.8f, 0, -2.4f - i / 2 * 1.4f), yaw, dt);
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
