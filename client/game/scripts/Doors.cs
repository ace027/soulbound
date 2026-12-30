using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The doors of the seed's dungeons, the mouths of its caves and both ends of the ways down, up in the land. They all wear the old ruin's stones, or a few boulders, until their looks are designed.</summary>
public sealed partial class Doors : Node3D
{
    public const float Reach = 2.6f;

    /// <param name="Front">Where one stands before it.</param>
    /// <param name="Yaw">Facing away from it.</param>
    public sealed record Door(WorldPlace Place, Vector2 At, Vector3 Front, float Yaw);

    private readonly List<Door> _all = [];
    private readonly Dictionary<string, DungeonPlan> _plans = [];
    private World _world = null!;
    private ContentSet _content = null!;
    public IReadOnlyList<Door> All => _all;

    public void Setup(World world, ContentSet content)
    {
        _world = world; _content = content; if (world.Wide is not { } land) return;
        foreach (var p in land.Earth.Places.Where(DungeonPlan.HasDoor))
        {
            var (fx, fz) = DungeonPlan.Faces(land.Earth, p); var at = land.Here(p.X, p.Z); var yaw = Mathf.Atan2((float)fx, (float)fz); var way = new Vector2((float)fx, (float)fz);
            var front = at + way * (p.Kind == PlaceKind.Dungeon ? -2.4f : 2.2f);   // the ruin's door stands at its far end, and one walks between the columns to it
            if (p.Kind == PlaceKind.Dungeon) { var (node, _) = world.Masonry.Raise(this, "ruin"); node.Position = new Vector3(at.X, world.Height(at.X, at.Y) + 0.05f, at.Y); node.Rotation = new Vector3(0, yaw, 0); }
            else { var node = new Node3D(); AddChild(node); node.Position = new Vector3(at.X, Masonry.Lowest(world, at, 3), at.Y); node.Rotation = new Vector3(0, yaw, 0); Mouth(node); }
            _all.Add(new Door(p, at, new Vector3(front.X, world.Height(front.X, front.Y) + (p.Kind == PlaceKind.Dungeon ? 0.4f : 0), front.Y), yaw));
        }
    }

    /// <summary>The door this spot is in front of.</summary>
    public Door? Near(Vector3 at) => _all.Find(d => d.Front.DistanceTo(at) < Reach);

    /// <summary>Where one comes out who walks through a way down.</summary>
    public Door OtherEnd(Door d) { var to = DungeonPlan.OtherEnd(_world.Wide!.Earth, d.Place).Id; return _all.First(o => o.Place.Id == to); }

    public DungeonPlan Plan(WorldPlace p) => _plans.TryGetValue(p.Id, out var known) ? known : _plans[p.Id] = DungeonPlan.Of(_content, _world.Wide!.Earth, p);

    /// <summary>Boulders around a dark hole that looks along +Z.</summary>
    private static void Mouth(Node3D on)
    {
        var stone = Look.Plain(new Color("8f8a82")); var body = new StaticBody3D { CollisionLayer = Feet.Ground, CollisionMask = 0 }; on.AddChild(body);
        foreach (var (x, y, z, r) in new[] { (-2.3f, 0.8f, 0.4f, 1.7f), (2.3f, 0.8f, 0.4f, 1.7f), (0, 3.3f, 0.2f, 1.7f), (-1.3f, 2.4f, -0.4f, 1.7f), (1.3f, 2.4f, -0.4f, 1.7f), (0, 1.2f, -2.2f, 2.6f) })
        {
            on.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = r, Height = r * 1.8f, RadialSegments = 9, Rings = 5 }, MaterialOverride = stone, Position = new Vector3(x, y, z), VisibilityRangeEnd = 500 }); body.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = r * 0.92f }, Position = new Vector3(x, y, z) });
        }
        on.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(2.4f, 2.6f, 0.3f) }, MaterialOverride = Look.Plain(new Color("120f18")), Position = new Vector3(0, 1.1f, 0.55f), VisibilityRangeEnd = 500 });
    }
}
