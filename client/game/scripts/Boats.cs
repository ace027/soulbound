using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The jetties of the seed's boats, the boats themselves, and the wrecks around the lair in the sea. Plain boards until their looks are designed. They are built when somebody comes near.</summary>
public sealed partial class Boats : Node3D
{
    private const float Near = 420, Wide = 3, Thick = 0.3f;
    /// <summary>How high the deck lies above the sea, and where on it the player stands.</summary>
    public const float Deck = (float)BoatLanding.Deck;

    private sealed class Mooring { public required BoatWay Way; public required bool Second; public required BoatLanding At; public Node3D? Root; }
    private readonly List<Mooring> _all = [];
    private readonly Dictionary<BoatWay, Node3D> _boats = [];
    private World _world = null!; private Node3D? _wrecks;
    private static Material Wood => Look.Plain(new Color("8a6a48"));
    private static Material Dark => Look.Plain(new Color("5d452f"));

    public void Setup(World world) { _world = world; if (world.Wide is not { } land) return; foreach (var b in land.Earth.Boats) { _all.Add(new() { Way = b, Second = false, At = b.A }); _all.Add(new() { Way = b, Second = true, At = b.B }); } }

    /// <summary>A spot on the planks of a landing.</summary>
    public Vector3 On(BoatLanding at, double along) { var (x, z) = at.On(along); var here = _world.Wide!.Here(x, z); return new Vector3(here.X, _world.Wide.Up((float)at.Planks(along)), here.Y); }
    public static float Out(BoatLanding at) => Mathf.Atan2((float)at.FaceX, (float)at.FaceZ);

    /// <summary>The boat somebody at the end of a jetty could board, and whether it would be the way back.</summary>
    public (BoatWay Way, bool Back)? At(Vector3 p) { foreach (var m in _all) if (On(m.At, m.At.Length - 2) is var end && end.DistanceTo(p) < 3.2f) return (m.Way, m.Second); return null; }

    /// <summary>Whether somebody here stands on one of the jetties, whose planks are then built at once.</summary>
    public bool Under(Vector3 p)
    {
        foreach (var m in _all) if (Gap(m, p) < m.At.Length + 6 && !Dungeon.Under(p)) { if (m.Root is null) Build(m); return true; } return false;
    }

    /// <summary>Whether what stands near here is built.</summary>
    public bool Stands(Vector3 at) => _all.TrueForAll(m => m.Root is not null || Gap(m, at) > Near);
    private float Gap(Mooring m, Vector3 at) => _world.Wide!.Here(m.At.X, m.At.Z).DistanceTo(new Vector2(at.X, at.Z));

    public void Step(Vector3 at)
    {
        if (_all.Count == 0) return;
        foreach (var m in _all)
        {
            var gap = Gap(m, at); if (m.Root is null && gap < Near) { Build(m); return; }
            if (m.Root is not null && gap > Near + 80) { m.Root.QueueFree(); m.Root = null; }
        }
        var earth = _world.Wide!.Earth; if (earth.LairWrecks.Count > 0) { var w = _world.Wide.Here(earth.LairWrecks[0].X, earth.LairWrecks[0].Z).DistanceTo(new Vector2(at.X, at.Z)); if (_wrecks is null && w < Near) Wreck(earth); else if (_wrecks is not null && w > Near + 80) { _wrecks.QueueFree(); _wrecks = null; } }
        foreach (var way in earth.Boats) if (!ReferenceEquals(way, Sailing)) Lie(way, at);
    }

    /// <summary>The boat that is on its way. The others lie where the player is nearest.</summary>
    public BoatWay? Sailing { get; set; }

    private void Lie(BoatWay way, Vector3 at)
    {
        var a = _all.First(m => ReferenceEquals(m.Way, way) && !m.Second); var b = _all.First(m => ReferenceEquals(m.Way, way) && m.Second); var here = Gap(a, at) <= Gap(b, at) ? a : b; if (here.Root is null) { if (_boats.Remove(way, out var gone)) gone.QueueFree(); return; }
        var (x, z) = here.At.Berth; var spot = _world.Wide!.Here(x, z); var to = new Vector3(spot.X, _world.Wide.Sea, spot.Y); if (!_boats.TryGetValue(way, out var lies) || lies.Position.DistanceTo(to) > 1) Put(way, to, Out(here.At) + Mathf.Pi / 2);
    }

    /// <summary>Have a boat lie here, with its bow this way.</summary>
    public Node3D Put(BoatWay way, Vector3 at, float yaw)
    {
        if (!_boats.TryGetValue(way, out var boat)) { _boats[way] = boat = new Node3D(); AddChild(boat); Hull(boat, new AnimatableBody3D { SyncToPhysics = false }, true); }
        boat.Position = at; boat.Rotation = new Vector3(0, yaw, 0); return boat;
    }

    private void Build(Mooring m)
    {
        AddChild(m.Root = new Node3D()); var body = new StaticBody3D { CollisionLayer = Feet.Ground, CollisionMask = 0 }; m.Root.AddChild(body); var yaw = Out(m.At); var end = m.At.Length;
        void Planks(double from, double to)
        {
            Vector3 a = On(m.At, from), b = On(m.At, to); var way = b - a; var turn = Basis.LookingAt(way, Vector3.Up); Board(body, (a + b) / 2 + turn.Y * -Thick / 2, new Vector3(Wide, Thick, way.Length() + 0.1f), turn, Wood);
        }
        Planks(-3, m.At.Level); Planks(m.At.Level, end - 4); Planks(end - 4, end);
        for (var d = 2.0; d < end; d += 5) foreach (var side in new[] { -1, 1 }) { var top = On(m.At, d) + new Vector3(side * (Wide / 2 - 0.1f), 0, 0).Rotated(Vector3.Up, yaw); Board(null, top + Vector3.Down * 2.6f, new Vector3(0.28f, 6, 0.28f), Basis.Identity, Dark, m.Root); }
        // the box that takes the fare, and a light over it
        var box = On(m.At, end - 1) + new Vector3(-Wide / 2 + 0.35f, 0.5f, 0).Rotated(Vector3.Up, yaw); Board(body, box, new Vector3(0.5f, 1, 0.5f), new Basis(Vector3.Up, yaw), Dark); var (lamp, _) = _world.Masonry.Raise(m.Root, "lamp_post"); lamp.Position = On(m.At, end - 5) + new Vector3(Wide / 2 - 0.3f, 0, 0).Rotated(Vector3.Up, yaw); var light = Masonry.LampLight(); lamp.AddChild(light);
    }

    private void Wreck(WorldGround earth)
    {
        AddChild(_wrecks = new Node3D()); var lair = earth.Boats[^1]; var place = earth.Places.First(p => p.Id == lair.To); var mid = _world.Wide!.Here(place.X, place.Z); foreach (var w in earth.LairWrecks) { var at = _world.Wide!.Here(w.X, w.Z); var one = new Node3D { Position = new Vector3(at.X, _world.Wide.Up(-0.9f), at.Y), RotationOrder = EulerOrder.Yxz, Rotation = new Vector3(0.10f, Mathf.Atan2(at.X - mid.X, at.Y - mid.Y) + Mathf.Pi / 2, 0.32f) }; _wrecks.AddChild(one); Hull(one, new StaticBody3D(), false); }
    }

    /// <summary>A flat boat of boards, 9 m long, with its bow along +Z. A wreck has no mast left.</summary>
    private static void Hull(Node3D on, CollisionObject3D body, bool whole)
    {
        body.CollisionLayer = Feet.Ground; body.CollisionMask = 0; on.AddChild(body); var up = Basis.Identity;
        Board(body, new Vector3(0, Deck - 0.15f, 0), new Vector3(3.2f, 0.3f, 9), up, Wood); Board(null, new Vector3(0, 0.35f, 0), new Vector3(2.6f, 1.7f, 8.4f), up, Dark, on); Board(null, new Vector3(0, 0.75f, 4.9f), new Vector3(1.7f, 1.4f, 1.7f), new Basis(Vector3.Up, Mathf.Pi / 4), Dark, on);
        foreach (var side in new[] { -1, 1 }) Board(body, new Vector3(side * 1.6f, Deck + 0.35f, whole ? 0 : -2), new Vector3(0.14f, 0.7f, whole ? 9 : 5), up, Dark); if (!whole) return;
        Board(body, new Vector3(0, Deck + 2.8f, 1.6f), new Vector3(0.22f, 5.6f, 0.22f), up, Dark); Board(null, new Vector3(0, Deck + 3.4f, 1.75f), new Vector3(3.0f, 3.2f, 0.06f), up, Look.Plain(new Color("e8dcc0")), on);
    }

    private static void Board(CollisionObject3D? body, Vector3 at, Vector3 size, Basis turn, Material look, Node3D? on = null)
    {
        var where = new Transform3D(turn, at); (on ?? (Node3D)body!).AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = look, Transform = where, VisibilityRangeEnd = Near }); body?.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Transform = where });
    }
}
