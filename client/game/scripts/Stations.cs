using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The places to work at: a forge, a workbench, a brewing table and a cooking fire in Dawnwick, beside the people who use them, one more fire near the old wayshrine, and a second forge, workbench and brewing table outside the north gate for those whom the town keeps out. <see cref="Crafting"/> knows what can be made at each.</summary>
public sealed partial class Stations : Node3D
{
    private const float Reach = 2.4f;
    public sealed record Station(string Id, Vector3 At, Node3D Look);

    /// <summary>Which one, where it stands, how wide it is and which way its front looks, in degrees.</summary>
    internal static readonly (string Id, Vector2 At, float Radius, float Turn)[] Places =
    [
        (Crafting.Forge, Land.Town + new Vector2(5.4f, -27.2f), 0.95f, -90), (Crafting.BrewingTable, Land.Town + new Vector2(5.0f, -42.6f), 0.8f, -90), (Crafting.Workbench, Land.Town + new Vector2(-5.0f, -36.0f), 0.85f, 90),
        (Crafting.Forge, Land.Town + new Vector2(17, -75.5f), 0.95f, 180), (Crafting.Workbench, Land.Town + new Vector2(22.5f, -76.5f), 0.85f, 180), (Crafting.BrewingTable, Land.Town + new Vector2(28, -76), 0.8f, 180),   // past Nan Sedge's stall, between the wall and the river, clear of the road
        (Crafting.CookingFire, Land.Town + new Vector2(13.2f, -20.6f), 0.6f, 0), (Crafting.CookingFire, new Vector2(-5.4f, -3.6f), 0.6f, 0),
    ];

    private readonly List<Station> _all = [];
    public IReadOnlyList<Station> All => _all;

    public void Setup(World world)
    {
        foreach (var (id, at, radius, turn) in Places)
        {
            world.Block(at, radius); Put(id, world.On(at.X, at.Y), turn);
        }
    }

    /// <summary>One more place to work at.</summary>
    /// <param name="open">Whether one can work there. If not, it only stands there.</param>
    public Station Put(string id, Vector3 at, float turn, bool open = true)
    {
        var look = new Node3D { Name = id }; AddChild(look); look.GlobalPosition = at; look.RotationDegrees = new Vector3(0, turn, 0); Shapes.Station(look, id);
        var body = new StaticBody3D { CollisionLayer = Feet.Ground, CollisionMask = 0 }; Shape3D shape = id == Crafting.CookingFire ? new CylinderShape3D { Radius = 0.55f, Height = 1.6f } : new BoxShape3D { Size = new Vector3(id == Crafting.Forge ? 2.0f : 1.6f, 1.8f, 0.8f) };
        body.AddChild(new CollisionShape3D { Shape = shape, Position = Vector3.Up * 0.8f }); look.AddChild(body); var station = new Station(id, look.GlobalPosition, look); if (open) _all.Add(station); return station;
    }

    /// <summary>Take one away again.</summary>
    public void Take(Station station) { _all.Remove(station); station.Look.QueueFree(); }

    public void Step(bool below) => Visible = !below;
    public Station? Near(Vector3 at) => Dungeon.Under(at) ? null : _all.Where(s => Gap(s, at) < Reach).MinBy(s => Gap(s, at));
    public static bool Beside(Station s, Vector3 at) => Gap(s, at) < Reach;
    private static float Gap(Station s, Vector3 at) => ((at - s.At) with { Y = 0 }).Length();
}
