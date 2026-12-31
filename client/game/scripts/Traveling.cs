using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The shrines of the towns, and the way from one to another. <see cref="LiveCombat"/> knows which ones a life has visited, what a journey costs and what breaks it off; here is where they stand and what one sees.</summary>
public partial class Main
{
    private const float FadeFrom = 0.93f, ShrineEdge = 3.3f;
    private Towns _towns = null!;
    private Vector3 _leyStood;
    /// <summary>Seconds since the player came out at another shrine, or less than nothing. The picture stays dark until the ground and the town there are solid.</summary>
    private float _arrived = -1, _arriving;
    private ulong _arrivedAt;
    private string? _atGate;

    internal static string ShrineName(ContentSet content, string id) => id == LiveCombat.Wayshrine ? Ui.Word(content, "place.wayshrine") : Areas.PlaceName(content, id);

    private void BeginLeylines()
    {
        _arrived = -1; _fight.LeyTaken += Arrive; _fight.LeyBroken += () => { _hud.Fade(0); _hud.Notice("ley.broken"); };
    }

    /// <summary>The shrine whose light the player stands in. The patch by itself has no other shrine to go to.</summary>
    private string? ShrineHere()
    {
        if (_world.Wide is not { } land || Dungeon.Under(_player.Position)) return null; var at = new Vector2(_player.Position.X, _player.Position.Z); var near = _content.Config.Spec.Leylines.VisitMeters; if (at.Length() < near) return LiveCombat.Wayshrine;
        for (var i = 0; i < land.Shrines.Count; i++) if (land.Shrines[i].DistanceTo(at) < near) return land.Towns[i].Place.Id; return null;
    }

    private void SeesShrine(string here) { _hud.Notice("ley.visited", ShrineName(_content, here)); _effects.Ring(_player.Position + Vector3.Up * 0.2f, 2.2f, new Color("8fe9ff"), 0.8f, 0); }

    private void StepShrines()
    {
        if (_fallen is null && ShrineHere() is { } here && _fight.Visit(here)) SeesShrine(here);
        if (_fight.LeyTo is not null) _hud.Fade(Mathf.Clamp(((float)_fight.LeyShare - FadeFrom) / (1 - FadeFrom), 0, 1)); StepGates();
    }

    /// <summary>Whoever comes through a gate reads whose town it is, and whether they are welcome.</summary>
    private void StepGates()
    {
        if (_world.Wide is null) return; var inside = Dungeon.Under(_player.Position) ? null : _towns.Inside(_player.Position);
        if (inside is not null && inside != _atGate && _fallen is null) _hud.Found([Ui.Word(_content, Reputation.TownOpen(_fight.Life, inside) ? "town.ruled" : "town.closed", Areas.PlaceName(_content, inside), _content.Name("faction", Reputation.RulerOf(_content, inside)))]); _atGate = inside;
    }

    /// <summary>From how far off a town's traders, guards and gates count.</summary>
    private const float TownsGround = 90;
    private void StepTowns()
    {
        if (_world.Wide is null || Dungeon.Under(_player.Position)) return; var life = _fight.Life;
        if (_towns.Close(_player.Position, TownsGround) is { } here) life.Towns.Here = here; else if (!_fight.Alarmed || World.InTown(_player.Position)) life.Towns.Here = People.TownHome;   // guards who are still after the player shut their own gate, wherever they lose them
        _folk.StepTowns(_player.Position, _fight.Life);
    }

    private (string Word, System.Action Use)? OfferShrine() => _fight.AtPeace && _fight.LeyTo is null && _leyFor <= 0 && ShrineHere() is { } here ? ("ley.key", () => OpenShrine(here)) : null;

    private void OpenShrine(string here)
    {
        string[] all = [LiveCombat.Wayshrine, .. _world.Wide!.Towns.Select(t => t.Place.Id)];
        List<(string, string)> to = [.. all.Where(id => id != here && _fight.Visited(id)).Select(id => (id, ShrineName(_content, id)))]; OpenMap(new Journeys(to, _fight.LeyMotes, _fight.LeySeconds, Follow, OpenOaths));
    }

    private void Follow(string to)
    {
        if (_map is not null) CloseMap(); _leyStood = _player.Position; if (_link is not null) { _link.Press(Press.Travel, skill: Passages.Ley + to); return; }
        if (_fight.StartTravel(to) is var use and not LeyUse.Started) StaysHere(use);
    }
    private void StaysHere(LeyUse why) => _hud.Notice(why switch { LeyUse.Hunted => "ley.hunted", LeyUse.NoMotes => "ley.no_motes", _ => "ley.not_now" });

    /// <summary>A step, a leap or a blow of their own takes the player out of it. A blow of somebody else's does that in the rules.</summary>
    private void WatchLeylines(Intent want)
    {
        if (_fight.LeyTo is not null && Leaves(want)) _fight.StopTravel();
    }
    private bool Leaves(Intent want) => want.Move.LengthSquared() > 0.01f || want.Attack || want.Guard || want.Dodge || want.Jump || want.Skill > 0 || want.Take || want.Ride || _player.Position.DistanceTo(_leyStood) > 0.6f || _player.Down;

    private void Arrive(string to)
    {
        if (_den is not null) { LeaveDen(); _world.Below = null; }
        var at = Vector2.Zero; var way = Vector2.Down;
        if (_world.Wide!.Towns.FirstOrDefault(t => t.Place.Id == to) is { } town) { at = _world.Wide.Here(town.TheShrine.X, town.TheShrine.Z); way = new Vector2((float)town.TheShrine.FaceX, (float)town.TheShrine.FaceZ); }
        var spot = at + way * ShrineEdge; Stand(_world.On(spot.X, spot.Y), Mathf.Atan2(way.X, way.Y)); foreach (var b in _beasts) b.Stand(_player.Position + new Vector3(way.X, 0, way.Y) * 2, _player.Yaw);
        _arrived = 0; _arrivedAt = Engine.GetPhysicsFrames(); _hud.Fade(1); GD.Print($"Along the leyline to {to}.");
    }

    /// <returns>Whether the other end isn't there yet, so that nothing else may happen.</returns>
    private bool Arriving(float dt)
    {
        if (_arrived < 0) return false;
        if (_arrived == 0)
        {
            _arriving += dt; if (_world.Far is { } far && (!far.Solid(_player.Position) || !far.Shown(_player.Position) && _arriving < 5) || !_towns.Stands(_player.Position) || !_folk.Stands(_player.Position) && _arriving < 5) { StepTowns(); _arrivedAt = Engine.GetPhysicsFrames(); return true; } if (Engine.GetPhysicsFrames() < _arrivedAt + 2) return true;
            _player.Place(_link is null ? _world.On(_player.Position.X, _player.Position.Z) : _put + Vector3.Up * 0.2f, _player.Yaw); _camera.Snap(_player.Position, _world); _whereIn = 0;
        }
        _arriving = 0; _arrived += dt; _hud.Fade(Mathf.Clamp(1 - _arrived / 0.5f, 0, 1)); if (_arrived >= 0.5f) { _arrived = -1; _hud.Fade(0); } return false;
    }
}
