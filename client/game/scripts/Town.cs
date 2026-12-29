using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Soulbound.Game;

/// <summary>Puts up everything people built: the town with its temple, wall and market, the bridge, the farms, the windmills and the old ruin.</summary>
public sealed partial class Town : Node3D
{
    /// <summary>Which way the old ruin faces, in degrees.</summary>
    public const float RuinTurn = 61;
    private readonly Dictionary<string, PackedScene> _models = [];
    private readonly Dictionary<Mesh, Shape3D> _shapes = [];
    private readonly List<(OmniLight3D Light, float Strength)> _lamps = [];
    private readonly List<Node3D> _sails = [];
    private readonly RandomNumberGenerator _rng = new() { Seed = 77 };
    private World _world = null!;

    public void Setup(World world)
    {
        _world = world; var land = world.Land;
        Streets();
        // The bridge sits on the banks, so its deck meets the road.
        var (_, level) = land.NearRiver(Land.Bridge); Put("bridge", Land.Bridge, 0, level + 0.93f);
        Farms();
        Mill(Land.Mill, 25); Mill(Land.Mill2, 5); Mill(Land.Mill3, 60);
        Put("ruin", Land.Ruins, RuinTurn, land.Height(Land.Ruins.X, Land.Ruins.Y) + 0.05f);
        foreach (var p in new Vector2[] { new(5, 88), new(13, 128), new(-60, 97), new(-150, 100), new(110, 139), new(186, 116) }) Lamp(p + new Vector2(2.6f, 2.4f));
    }

    public void Show(float night, float dt)
    {
        foreach (var (light, strength) in _lamps) { light.Visible = night > 0.02f; light.LightEnergy = strength * night; }
        foreach (var s in _sails) s.RotateObjectLocal(Vector3.Back, dt * 0.45f);
    }

    // ---- the town --------------------------------------------------------------

    private void Streets()
    {
        void House(string model, float x, float z, float facing) => Put(model, Land.Town + new Vector2(x, z), facing + _rng.RandfRange(-2, 2));
        // The main street from the south gate, and the cross street. Fronts face the paving.
        string[] west = ["house_a", "house_c", "house_b"], east = ["shop", "house_a", "house_c"];
        for (var i = 0; i < 3; i++) { House(west[i], -9.6f, -31 - i * 9.8f, 90); House(east[i], 9.6f, -31 - i * 9.8f, -90); }
        string[] a = ["house_c", "house_b", "house_a"], b = ["shop", "house_a", "house_c"];
        for (var i = 0; i < 3; i++) { House(a[i], -31 - i * 10.2f, -8.9f, 0); House(b[i], -31 - i * 10.2f, 8.9f, 180); House(b[2 - i], 31 + i * 10.2f, -8.9f, 0); House(a[2 - i], 31 + i * 10.2f, 8.9f, 180); }
        // Around the plaza, and a few behind.
        House("inn", 21, -20, -45); House("house_b", -19.5f, -19.5f, 45); House("house_a", -20, 20, 135); House("shop", 20, 20, -135);
        House("house_a", -44, -31, 40); House("house_b", 45, -31, -40); House("house_c", 46, 31, -140); House("house_a", -47, 33, 140);
        House("house_c", -27, -38, 60); House("house_a", 29, -39, -60); House("house_b", -33, 31, 130); House("house_c", 35, 30, -130); House("house_a", -21, 41, 100); House("house_c", 21, 42, -100);
        Put("temple", Land.Town + new Vector2(0, 44), 180, _world.Land.Height(Land.Town.X, Land.Town.Y + 30) + 0.10f);
        // The plaza: the shrine in the middle, the fountain and the market around it.
        _world.PlaceShrine(Land.Town, 1.5f);
        Put("fountain", Land.Town + new Vector2(-10.8f, -1), 0);
        for (var i = 0; i < Stalls.Length; i++) Put(i % 2 == 0 ? "stall_a" : "stall_b", Stalls[i], StallTurns[i]);
        Put("board", Land.Town + new Vector2(-6.4f, -15.5f), 20); Put("crates", Land.Town + new Vector2(16.4f, -8.6f), 30); Put("crates", Land.Town + new Vector2(-13.5f, 10.5f), 100); Put("cart", Land.Town + new Vector2(6.8f, 15.2f), 70);
        Put("crates", Land.Town + new Vector2(5.4f, -45), 0); Put("cart", Land.Town + new Vector2(-37, 5), 95); Put("crates", Land.Town + new Vector2(41, -5), 200);
        for (var i = 0; i < 8; i++) { var d = Vector2.FromAngle((i + 0.5f) * Mathf.Tau / 8); Put("planter", Land.Town + d * 5.6f, 0); if (i % 2 == 0) Put("bench", Land.Town + d.Rotated(Mathf.Tau / 16) * 6.4f, 90 - Mathf.RadToDeg(d.Rotated(Mathf.Tau / 16).Angle()) + 180); }
        foreach (var z in new[] { -27f, -38, -49 }) Put("bunting", Land.Town + new Vector2(0, z), 0, _world.Height(Land.Town.X, Land.Town.Y + z) + 5.6f);
        foreach (var x in new[] { -35f, -47, 35, 47 }) Put("bunting", Land.Town + new Vector2(x, 0), 90, _world.Height(Land.Town.X + x, Land.Town.Y) + 5.6f);
        foreach (var (x, z) in new[] { (-5.2f, -30f), (5.2f, -30), (-5.2f, -41), (5.2f, -51), (-8, 27.5f), (8, 27.5f), (-34, 4.4f), (45, -4.4f) }) Put("planter", Land.Town + new Vector2(x, z), 0);
        foreach (var (x, z) in new[] { (-5f, -24f), (5, -36), (-5, -46), (5, -56), (-24, -4.6f), (-40, 4.6f), (-55, -4.6f), (24, 4.6f), (40, -4.6f), (55, 4.6f), (-6.5f, 26), (6.5f, 26), (-17, 9), (17, 12), (8, -17) }) Lamp(Land.Town + new Vector2(x, z));
        Wall();
    }

    /// <summary>A ring of wall with a gate on each road.</summary>
    private void Wall()
    {
        const float r = Land.TownRadius - 1.5f; const int pieces = 51; float[] gates = [-90, 0, 180];   // degrees from +X toward +Z: south gate, east gate, west gate
        for (var i = 0; i < pieces; i++)
        {
            var a = 360f * i / pieces; var clear = true;
            foreach (var g in gates) if (Math.Abs(Mathf.RadToDeg(Mathf.AngleDifference(Mathf.DegToRad(a), Mathf.DegToRad(g)))) < 8.4f) clear = false;
            if (!clear) continue;
            var d = Vector2.FromAngle(Mathf.DegToRad(a)); var at = Land.Town + d * r; Put("wall", at, 90 - a, _world.Height(at.X, at.Y));
        }
        foreach (var g in gates)
        {
            var d = Vector2.FromAngle(Mathf.DegToRad(g)); var s = new Vector2(-d.Y, d.X); var mid = Land.Town + d * r; var y = _world.Height(mid.X, mid.Y);
            Put("arch", mid, 90 - g, y); Put("tower", mid + s * 5.7f, 90 - g, y); Put("tower", mid - s * 5.7f, 90 - g, y);
        }
    }

    // ---- farms and fields ---------------------------------------------------------

    private void Farms()
    {
        void Yard(Vector2 at, float turn)
        {
            Vector2 P(float x, float z) => at + new Vector2(x, z).Rotated(-Mathf.DegToRad(turn));
            Put("barn", P(-11, -4), turn + 60); Put("house_b", P(10, -7), turn - 20);
            Put("cart", P(2, -9), turn + 130); Put("crates", P(-5, -10), turn); Put("hay", P(-4.5f, 5), turn + 40); Put("hay", P(-2.4f, 6.8f), turn + 65); Put("hay", P(-13, 6), turn - 20); Lamp(P(3.5f, 0));
        }
        Yard(Land.Farm, 0); Yard(Land.EastFarm, 180);
        foreach (var f in Land.Fields)
        {
            if (f.Crop == Soulbound.World.Patch.Crop.Rows) Put("scarecrow", f.Out(f.Size.X * 0.3f, -f.Size.Y * 0.2f), _rng.RandfRange(0, 360));
            if (f.Crop != Soulbound.World.Patch.Crop.Wheat) continue;
            // Fences along two sides with a way in, bales on the stubble at the corners.
            var turn = -Mathf.RadToDeg(f.Turn);
            for (var x = -f.Size.X + 2; x < f.Size.X; x += 4) if (Math.Abs(x) > 3) { Fence(f.Out(x, -f.Size.Y - 1.6f), turn); }
            for (var z = -f.Size.Y + 2; z < f.Size.Y; z += 4) if (Math.Abs(z) > 3) { Fence(f.Out(-f.Size.X - 1.6f, z), turn + 90); }
            for (var i = 0; i < 3; i++) { var at = f.Out(f.Size.X + 3 + i * 2.6f, _rng.RandfRange(-0.7f, 0.7f) * f.Size.Y); if (_world.Open(at, 3)) Put("hay", at, _rng.RandfRange(0, 360)); }
        }
    }

    private void Fence(Vector2 at, float turn) { if (_world.Land.RoadGap(at) > 4.2f && Math.Abs(at.DistanceTo(Land.Town) - Land.TownRadius) > 4 && _world.Open(at, 0.4f, solids: false)) Put("fence", at, turn); }

    private void Mill(Vector2 at, float turn) { if (Put("windmill", at, turn).FindChild("sails*", true, false) is Node3D s) { s.RotateObjectLocal(Vector3.Back, _rng.Randf() * 1.5f); _sails.Add(s); } }

    private void Lamp(Vector2 at)
    {
        var post = Put("lamp_post", at, _rng.RandfRange(0, 360));
        var light = new OmniLight3D { Position = new Vector3(0, 2.95f, 0), LightColor = new Color("ffc873"), OmniRange = 7.5f, OmniAttenuation = 1.2f, DistanceFadeEnabled = true, DistanceFadeBegin = 70, DistanceFadeLength = 25, Visible = false };
        post.AddChild(light); _lamps.Add((light, 0.8f));
    }

    /// <summary>Whether a lamp burns near enough to stand in its light.</summary>
    public bool Lit(Vector3 at) => _lamps.Exists(l => l.Light.Visible && l.Light.GlobalPosition.DistanceTo(at) < l.Light.OmniRange * 0.8f);
    /// <summary>Every lamp, and how far away somebody still stands in its light.</summary>
    internal IEnumerable<(Vector3 At, float Reach)> Lamps => _lamps.Select(l => (l.Light.GlobalPosition, l.Light.OmniRange * 0.8f));

    // ---- putting one thing down ------------------------------------------------------

    /// <summary>Where the market's stalls stand, and which way they face.</summary>
    public static readonly Vector2[] Stalls = [Land.Town + new Vector2(11, -9.5f), Land.Town + new Vector2(13.6f, -4.6f), Land.Town + new Vector2(13.4f, 7.5f), Land.Town + new Vector2(-9.5f, 12.5f)];
    public static readonly float[] StallTurns = [-50, -78, -112, 142];

    private Node3D Put(string model, Vector2 at, float turn, float? height = null)
    {
        if (!_models.TryGetValue(model, out var scene)) _models[model] = scene = GD.Load<PackedScene>($"res://models/{model}.glb");
        var node = scene.Instantiate<Node3D>(); AddChild(node); var big = 0f;
        // Some houses' shutters are named after the cloth whose color they share.
        var house = model.StartsWith("house") || model is "shop" or "inn"; Func<string, string>? wooden = house ? n => n == "t_cloth_teal" || model != "shop" && n == "t_cloth_red" ? n.Replace("cloth", "shutter") : n : null;
        foreach (var part in Look.Dress(node, wooden))
        {
            var box = part.GetAabb(); big = Math.Max(big, Math.Max(box.Size.X, box.Size.Z) / 2);
            if (big < 3) part.VisibilityRangeEnd = 190;
            if (part.Name.ToString().StartsWith("sails")) continue;
            if (!_shapes.TryGetValue(part.Mesh, out var shape)) _shapes[part.Mesh] = shape = part.Mesh.CreateTrimeshShape();
            var body = new StaticBody3D { CollisionLayer = Feet.Ground, CollisionMask = 0 }; body.AddChild(new CollisionShape3D { Shape = shape }); part.AddChild(body);
        }
        node.Position = new Vector3(at.X, height ?? Lowest(at, Math.Min(big, 4)), at.Y); node.RotationDegrees = new Vector3(0, turn, 0);
        if (model != "bunting") _world.Block(at, big * (model is "wall" or "fence" ? 0.5f : 0.95f));
        return node;
    }

    /// <summary>Stand on the lowest ground under the corners, so nothing floats on a slope.</summary>
    private float Lowest(Vector2 at, float reach)
    {
        var low = _world.Height(at.X, at.Y); if (reach < 1.2f) return low;
        for (var i = 0; i < 8; i++) { var p = at + Vector2.FromAngle(i * Mathf.Tau / 8) * reach; low = Math.Min(low, _world.Height(p.X, p.Y)); }
        return low;
    }
}
