using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Places in the Sunfields worth finding, each once per life. A small gold light marks one until then. <see cref="LiveCombat.Discover"/> decides what finding it does.</summary>
public partial class Places : Node3D
{
    /// <param name="Rise">How far above the land to look for a floor: the bridge's deck lies over the river.</param>
    public sealed record Place(string Id, float X, float Z, float Rise = 0);

    public static readonly Place[] All = [new("old_ruin", -213, 65), new("mill_hill", -122, 251), new("temple", 20, 294.5f), new("stone_bridge", 20, 160.5f, 4), new("west_farm", -108, 96), new("eastern_mill", 205, 95)];
    private const float Reach = 3.5f;
    private readonly Dictionary<Place, (Node3D Light, Vector3 Foot)> _lights = [];
    private LiveCombat _fight = null!;
    private Effects _effects = null!;
    private World _world = null!;
    private bool _set;
    private float _time;

    public void Setup(World world, LiveCombat fight, Effects effects)
    {
        _world = world; _fight = fight; _effects = effects; var gold = Look.Of("toon", ("base_color", new Color("ffe08a")), ("glow", 1.8f));
        foreach (var p in All)
        {
            var light = new MeshInstance3D { Mesh = Meshes.Diamond(0.16f, gold), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(light);
            _lights[p] = (light, world.On(p.X, p.Z));
        }
    }

    /// <summary>Where someone stands to look around.</summary>
    public Vector3 At(Place p) => _lights[p].Foot;

    public void Step(float dt, bool below)
    {
        _time += dt; Visible = !below;
        // The physics engine only knows what was built after its first steps.
        if (!_set && Engine.GetPhysicsFrames() > 2) { _set = true; foreach (var p in All) if (p.Rise > 0) _lights[p] = (_lights[p].Light, _lights[p].Foot with { Y = _world.Floor(_lights[p].Foot + Vector3.Up * p.Rise) }); }
        foreach (var (p, (light, foot)) in _lights) { light.Visible = !_fight.Found(p.Id); light.Position = foot + Vector3.Up * (2.5f + Mathf.Sin(_time * 1.6f + p.X) * 0.12f); light.Rotation = new Vector3(0, _time * 1.3f, 0); }
    }

    /// <summary>The place the player could take in from here, if it is new to this life.</summary>
    public Place? Near(Vector3 at) => _fight.AtPeace && !Dungeon.Under(at) ? All.FirstOrDefault(p => !_fight.Found(p.Id) && ((at - _lights[p].Foot) with { Y = 0 }).Length() < Reach) : null;

    public EncounterSummary? Find(Place p)
    {
        var sum = _fight.Discover(p.Id); if (sum is null) return null;
        var at = _lights[p].Light.Position; _effects.Ring(at, 1.8f, new Color("ffe08a"), 0.7f); _effects.Sparks(at, Vector3.Up, new Color("ffe9a8"), 24, 5);
        return sum;
    }
}
