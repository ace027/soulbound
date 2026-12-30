using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;
using DenDoor = Soulbound.World.DenDoor;
using Dens = Soulbound.World.Dens;

namespace Soulbound.Game;

/// <summary>The doors of the seed's dungeons, the mouths of its caves and both ends of the ways down, up in the land. They all wear the old ruin's stones, or a few boulders, until their looks are designed.</summary>
public sealed partial class Doors : Node3D
{
    /// <param name="Front">Where one stands before it.</param>
    /// <param name="Yaw">Facing away from it.</param>
    public sealed record Door(WorldPlace Place, Vector2 At, Vector3 Front, float Yaw);

    private readonly List<Door> _all = [];
    private World _world = null!;
    /// <summary>What lies behind them.</summary>
    public Dens Dens { get; private set; } = null!;
    public IReadOnlyList<Door> All => _all;

    public void Setup(World world, ContentSet content)
    {
        _world = world; if (world.Wide is not { } land) return; Dens = new(content, land.Shape, world.Height);
        foreach (var d in Dens.Doors)
        {
            var at = new Vector2(d.At.X, d.At.Z);
            if (d.Dungeon) { var (node, _) = world.Masonry.Raise(this, "ruin"); node.Position = d.At.Seen() + new Vector3(0, DenDoor.RuinSits, 0); node.Rotation = new Vector3(0, d.Yaw, 0); }
            else { var node = new Node3D(); AddChild(node); node.Position = new Vector3(at.X, Masonry.Lowest(world, at, DenDoor.MouthReach), at.Y); node.Rotation = new Vector3(0, d.Yaw, 0); Mouth(node); }
            _all.Add(new Door(d.Place, at, d.Front.Seen(), d.Yaw));
        }
    }

    /// <summary>The door this spot is in front of.</summary>
    public Door? Near(Vector3 at) => _all.Find(d => d.Front.DistanceTo(at) < DenDoor.Reach);

    /// <summary>Where one comes out who walks through a way down.</summary>
    public Door OtherEnd(Door d) { var to = DungeonPlan.OtherEnd(_world.Wide!.Earth, d.Place).Id; return _all.First(o => o.Place.Id == to); }

    public DungeonPlan Plan(WorldPlace p) => Dens.Plan(Dens.Behind(p.Id));
    /// <summary>The door in the land that leads to one of them, or the one at the far end of a way down.</summary>
    public Door To(int den, bool far = false) => _all.First(o => o.Place.Id == Dens.Door(den, far).Place.Id);

    /// <summary>Boulders around a dark hole that looks along +Z.</summary>
    private static void Mouth(Node3D on)
    {
        var stone = Look.Plain(new Color("8f8a82")); var body = new StaticBody3D { CollisionLayer = Feet.Ground, CollisionMask = 0 }; on.AddChild(body);
        foreach (var (at, r) in DenDoor.Boulders)
        {
            on.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = r, Height = r * 1.8f, RadialSegments = 9, Rings = 5 }, MaterialOverride = stone, Position = at.Seen(), VisibilityRangeEnd = 500 }); body.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = r * DenDoor.Firm }, Position = at.Seen() });
        }
        on.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(2.4f, 2.6f, 0.3f) }, MaterialOverride = Look.Plain(new Color("120f18")), Position = new Vector3(0, 1.1f, 0.55f), VisibilityRangeEnd = 500 });
    }
}
