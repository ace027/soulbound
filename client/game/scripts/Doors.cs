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
    private readonly List<WorldPlace> _waiting = [];
    private readonly Dictionary<string, Node3D> _grown = [];
    private readonly Dictionary<string, DungeonPlan> _plans = [];
    private World _world = null!;
    private ContentSet _content = null!;
    public IReadOnlyList<Door> All => _all;

    public void Setup(World world, ContentSet content)
    {
        _world = world; _content = content; if (world.Wide is not { } land) return;
        foreach (var p in land.Earth.Places.Where(DungeonPlan.HasDoor)) if (p.Kind == PlaceKind.Knot) _waiting.Add(p); else Raise(p);
    }

    private void Raise(WorldPlace p)
    {
        var land = _world.Wide!; var ruin = p.Kind is PlaceKind.Dungeon or PlaceKind.Knot; var (fx, fz) = DungeonPlan.Faces(land.Earth, p); var at = land.Here(p.X, p.Z); var yaw = Mathf.Atan2((float)fx, (float)fz); var way = new Vector2((float)fx, (float)fz);
        var front = at + way * (ruin ? -2.4f : 2.2f); Node3D node;   // the ruin's door stands at its far end, and one walks between the columns to it
        if (ruin) { (node, _) = _world.Masonry.Raise(this, "ruin"); node.Position = new Vector3(at.X, _world.Height(at.X, at.Y) + 0.05f, at.Y); node.Rotation = new Vector3(0, yaw, 0); }
        else { node = new Node3D(); AddChild(node); node.Position = new Vector3(at.X, Masonry.Lowest(_world, at, 3), at.Y); node.Rotation = new Vector3(0, yaw, 0); Mouth(node); }
        _all.Add(new Door(p, at, new Vector3(front.X, _world.Height(front.X, front.Y) + (ruin ? 0.4f : 0), front.Y), yaw)); if (p.Kind == PlaceKind.Knot) _grown[p.Id] = node;
    }

    /// <summary>Nobody sees a ruin come out of the ground: it waits until the player is this far away.</summary>
    private const float Unseen = 160;

    /// <summary>Raise the ruin of one core that has grown since, away from the player.</summary>
    public void Grow(Cores cores, double age, Vector3 player) { var next = _waiting.FindIndex(p => cores.Stands(p, age) && _world.Wide!.Here(p.X, p.Z).DistanceTo(new Vector2(player.X, player.Z)) > Unseen); if (next < 0) return; var p = _waiting[next]; _waiting.RemoveAt(next); Raise(p); }

    /// <summary>Have the ruins of exactly those cores that have grown at this age: for a life that comes back.</summary>
    /// <param name="inside">The one that the player is in, or null.</param>
    public void GrowAll(Cores cores, double age, string? inside = null)
    {
        foreach (var d in _all.Where(d => _grown.ContainsKey(d.Place.Id) && d.Place.Id != inside && !cores.Stands(d.Place, age)).ToList()) { _all.Remove(d); _grown.Remove(d.Place.Id, out var node); node!.QueueFree(); _waiting.Add(d.Place); }
        foreach (var p in _waiting.Where(p => p.Id == inside || cores.Stands(p, age)).ToList()) { _waiting.Remove(p); Raise(p); }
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
