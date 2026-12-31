using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Going into the dungeons and caves of the seed, and coming out again. Only the one the player is in is there. What happened in the others is remembered, so whoever comes back the same day finds them as they were left.</summary>
public partial class Main
{
    private readonly SortedDictionary<string, DenState> _dens = new(System.StringComparer.Ordinal);
    private Doors _doors = null!;
    private Den? _den;
    private Doors.Door? _denDoor;
    private Doors.Door? _behind;
    private ulong _denSolid;
    private bool _toldDim;

    /// <summary>The door the player was offered, or came in by.</summary>
    private Doors.Door? DoorHere => _denDoor ?? (_world.Wide is null ? null : _doors.Near(_player.Position));

    private void BeginDens() { LeaveDen(); _dens.Clear(); _cores?.Whole(); }

    private DenState StateOf(string id) => _dens.TryGetValue(id, out var known) ? known : _dens[id] = new DenState(_world.Days.DayMinutes);

    /// <summary>Build what lies behind a door, and put everybody in.</summary>
    private void Dig(Doors.Door door)
    {
        LeaveDen(); var plan = _doors.Plan(door.Place); _denDoor = door; AddChild(_den = new Den());
        // It lies right under its own door, so everything that asks what land this is gets the same answer.
        _den.Setup(_content, _world, _effects, new(plan, new(door.At.X, Den.Depth, door.At.Y)), StateOf(plan.Id)); _denSolid = Engine.GetPhysicsFrames() + 2;
        _den.Fill(_world.Age, (kind, at, yaw, room, level, n) => Spawn(kind, at, yaw, room, den: _den, level: level, seed: (ulong)(700000 + n))); _growing.Open(_den.Finds); InOrder();
    }

    private void LeaveDen()
    {
        if (_den is not { } den) return; _den = null; _denDoor = null; if (_fight is not null) _fight.Wading = _fight.Stillness = 1; _growing.Shut(); if (den.Others is null) foreach (var c in den.All.ToList()) { _creatures.Remove(c); c.QueueFree(); } den.QueueFree();
    }

    private void EnterDen(Doors.Door door)
    {
        Dig(door); _world.Below = _den!.Power; if (_den.FarEnd is { } far && IsFoot(door)) Stand(far - new Vector3(0, 0, 1.2f), Mathf.Pi); else Stand(_den.Landing + new Vector3(0, 0, 1.2f), 0); _hud.Notice("den.entered", DenName);
    }

    private bool IsFoot(Doors.Door d) => d.Place.Kind == PlaceKind.CaveMouth && _world.Wide!.Earth.IsDeep(d.Place.Z);

    /// <summary>Out by the door one stands at. A way down has two, and the land at its other end may still have to come up around the player.</summary>
    private void ClimbOut()
    {
        var door = _denDoor!; if (_den!.FarEnd is { } far && _player.Position.DistanceTo(far) < _player.Position.DistanceTo(_den.Landing) != IsFoot(door)) { door = _doors.OtherEnd(door); _travel = -1; _arrived = 0; _arrivedAt = Engine.GetPhysicsFrames(); _hud.Fade(1); }
        LeaveDen(); Surface(door.Front + new Vector3(0, 0, 1).Rotated(Vector3.Up, door.Yaw), door.Yaw); _whereIn = 0; }

    private string DenName => _den!.Plan.Tunnel ? Ui.Word(_content, "place.way_down") : _den!.Cave ? Ui.Word(_content, "place.cave") : Areas.PlaceName(_content, _den.Plan.Id);

    /// <summary>The floor of a den is only solid once the engine has seen it.</summary>
    private bool DenSettles => _den is not null && Engine.GetPhysicsFrames() < _denSolid;

    private void StepDen(float dt)
    {
        if (_den is not { } den) return; den.Step(dt, _world.Age, _player.Position, _fight.Powers.BlowsShowSooner()); _world.Below = den.Power; if (_fallen is not null) return; StepRooms(den, dt); if (den.Holds(_player.Position)) _fight.Reaches(den.Plan, den.Room(_player.Position));
        var place = _denDoor!.Place; var (x, z) = (place.X, place.Z); _hud.Place(DenName); if (_where is not null) _fight.Enter(den.Inner(Lifted(_where.At(x, z))));
        if (den.Cave && !den.Plan.Tunnel && _fight.AtPeace && den.Holds(_player.Position) && _fight.Explore(new Findable(place.Id, place.Land), den.Room(_player.Position), den.Plan.Rooms.Count) is { } gained) { OnGained(gained); _hud.Notice("cave.found"); GD.Print($"Chamber {den.Room(_player.Position)} of {place.Id} for {gained.Xp:0} XP."); }
    }

    private float _searedIn;
    private (int, int, long)? _caught;
    private long _gust = -1;

    /// <summary>Shallow water slows the steps, and where it is still, mana.</summary>
    private void Slowed(Den den) { var r = _content.Areas.Rules.Dungeon.Theme; var sight = den.SightAt(_player.Position); _fight.Wading = sight == DenSight.Shallows && den.InSpot(_player.Position) ? r.Wading : 1; _fight.Stillness = sight == DenSight.Still ? r.StillFlow : 1; _fight.InGusts = sight == DenSight.Gusts; }

    /// <summary>What the room does to the player: a gauntlet's line once for each burst, lava and spores for as long as one stands in them, water, stillness and gusts.</summary>
    private void StepRooms(Den den, float dt)
    {
        var rules = _content.Areas.Rules.Dungeon; var counts = rules.Gauntlet.Counts.GetValueOrDefault(den.Plan.Aspect ?? "", []); var at = _player.Position; var sight = den.SightAt(at); var inIt = sight is DenSight.Lava or DenSight.Shallows or DenSight.Spores && den.InSpot(at); Slowed(den); _searedIn = Mathf.Max(0, _searedIn - dt);
        if (den.Caught(at) is { } line && line != _caught && _fight.Seared(rules.Gauntlet.Share, counts, sudden: true) > 0) { _caught = line; _effects.Shake = Mathf.Max(_effects.Shake, 0.5f); }
        if (inIt && _searedIn <= 0 && sight != DenSight.Shallows) { var every = sight == DenSight.Lava ? 0.25f : 1; _searedIn = every; _fight.Seared((sight == DenSight.Lava ? _content.Config.Spec.Hazards.LavaPerSecond : rules.Theme.SporesPerSecond) * every, counts, sudden: false); }
        if (den.GustAt(at) is { } gust) { if (gust.Round > _gust && _gust >= 0 && _player.Grounded) _player.Thrown(den.GustBefore(at) * (float)rules.Theme.GustMeters); _gust = gust.Round; } else _gust = -1;
    }

    private (string Word, System.Action Use)? OfferDen()
    {
        if (_den is { } den)
        {
            if (den.Shrine is { } rest && _fight.AtPeace && _fight.LeyTo is null && _player.Position.DistanceTo(rest) < 3.4f) return ("ley.key", () => OpenShrine(""));
            return den.Offer(_player.Position, _fight.InFight, () => _travel = 0, OnFound);
        }
        if (_fight.InFight || Dungeon.Under(_player.Position) || DoorHere is not { } door) return null; return (door.Place.Kind switch { PlaceKind.Dungeon or PlaceKind.Knot => "enter.dungeon", PlaceKind.CaveMouth => IsFoot(door) ? "enter.up" : "enter.down", _ => "enter.cave" }, () => { _behind = door; _travel = 0; });
    }

    /// <summary>The words over a door: whose it is and how strong they are inside, with a warning for whoever is no match for them.</summary>
    private void OfferDoor(string word)
    {
        var plan = _doors.Plan(DoorHere!.Place); if (plan.Tunnel) { _hud.Offer(word); return; } var (least, most) = plan.Levels; var strong = plan.Groups.Any(g => Combat.TooStrong(_fight.Life, Combat.MakeFoe(_content, _content.Creatures[g.Creature], g.Level)));
        var name = plan.Core is null ? "" : Areas.PlaceName(_content, plan.Id); _hud.Offer(strong ? word + ".strong" : word, name, least, most);
    }

    // ---- cores that grow and break ------------------------------------------------------

    private Cores? _cores;
    /// <summary>How many cores each land had when the player was last told.</summary>
    private int _coresTold;
    private float _coresIn;

    private RegionDef Lifted(RegionDef here) => _cores?.Lifted(here) ?? here;

    private void BeginCores() { _cores = _world.Wide is { } land ? new Cores(_content, land.Earth, _link is null ? _world.Days.DayMinutes : Cores.RealDay) : null; if (_cores is null) return; if (_link is { } link) _world.Age = System.Math.Max(0, link.Age + link.Time); _coresTold = _cores.Grown(_world.Age); _doors.GrowAll(_cores, _world.Age); }

    /// <summary>A life that comes back finds the land as it left it. Which cores are broken stands with the dens.</summary>
    private void CoresAgain()
    {
        if (_cores is null) return; _cores.Whole(); _coresTold = _cores.Grown(_world.Age); _doors.GrowAll(_cores, _world.Age, _denDoor?.Place.Id);
        foreach (var d in _doors.All) if (_dens.TryGetValue(d.Place.Id, out var den) && den.Dark && _doors.Plan(d.Place).Aspect is { } aspect) _cores.Broke(d.Place, aspect, _where!.At(d.Place.X, d.Place.Z));
    }

    /// <summary>A new core every week in every land. Whoever is in one hears of it, but not where it is.</summary>
    private void StepCores(float dt)
    {
        if (_cores is null || (_coresIn -= dt) > 0) return; _coresIn = 0.5f; _doors.Grow(_cores, _world.Age, _player.Position); var grown = _cores.Grown(_world.Age); if (grown == _coresTold) return;
        _coresTold = grown; if (_fallen is null && _fight.Region.Id != LandSet.Wellspring) _hud.Notice("core.grown", Areas.NameOf(_content, _fight.Region.Id)); GD.Print($"Day {_world.Age / _world.Days.DayMinutes / 60:0.0}: {grown} cores in each land.");
    }

    /// <summary>The core in here broke, and its knot unties.</summary>
    private void Unties()
    {
        if (_den is not { Plan.Aspect: { } aspect } || _cores is null) { _hud.Notice("core.dark"); return; } var place = _denDoor!.Place; var more = _cores.Broke(place, aspect, _where!.At(place.X, place.Z));
        if (more) _hud.Notice("core.unties", _content.Name("aspect", aspect)); else _hud.Notice("core.dark");
    }

    // ---- saving ------------------------------------------------------------------------

    /// <summary>What happened in every den, and which one the player is in. A part of the save of its own, read before the rest of the play, so that everybody in there is in their place.</summary>
    private void KeepDens(Keeper k)
    {
        var ids = _dens.Keys.ToList(); var n = k.It(ids.Count); if (k.Loading) _dens.Clear(); for (var i = 0; i < n; i++) StateOf(k.Text(k.Loading ? "" : ids[i])).Keep(k);
        var inside = k.It(_denDoor?.Place.Id); if (k.Loading && inside is not null) _doors.GrowAll(_cores!, 0, inside); if (k.Loading && inside is not null && _doors.All.FirstOrDefault(d => d.Place.Id == inside) is { } door) { Dig(door); _den!.Visible = true; }
    }
}
