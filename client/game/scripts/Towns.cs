using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Takes models from their files, dresses them and makes them solid. Each file and each shape is read only once.</summary>
internal sealed class Masonry
{
    private readonly Dictionary<string, PackedScene> _models = [];
    private readonly Dictionary<Mesh, Shape3D> _shapes = [];

    /// <returns>The model, and how far it reaches from its middle.</returns>
    public (Node3D Node, float Reach) Raise(Node3D under, string model)
    {
        if (!_models.TryGetValue(model, out var scene)) _models[model] = scene = GD.Load<PackedScene>($"res://models/{model}.glb");
        var node = scene.Instantiate<Node3D>(); under.AddChild(node); var big = 0f;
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
        return (node, big);
    }

    public static OmniLight3D LampLight() => new() { Position = new Vector3(0, 2.95f, 0), LightColor = new Color("ffc873"), OmniRange = 7.5f, OmniAttenuation = 1.2f, DistanceFadeEnabled = true, DistanceFadeBegin = 70, DistanceFadeLength = 25, Visible = false };

    /// <summary>Stand on the lowest ground under the corners, so nothing floats on a slope.</summary>
    public static float Lowest(World world, Vector2 at, float reach)
    {
        var low = world.Height(at.X, at.Y); if (reach < 1.2f) return low;
        for (var i = 0; i < 8; i++) { var p = at + Vector2.FromAngle(i * Mathf.Tau / 8) * reach; low = Math.Min(low, world.Height(p.X, p.Y)); }
        return low;
    }
}

/// <summary>The towns of the seed. <see cref="TownPlan"/> says where everything stands; this puts it up while the player comes nearer, a little in each frame, and takes it away behind them. They wear Dawnwick's houses until their looks are designed. <see cref="Folk"/> are the people.</summary>
public sealed partial class Towns : Node3D
{
    private const float Near = 420, Gone = 560, AtOnce = 120;
    private const double Budget = 1.5;   // milliseconds of one frame

    private sealed class Built(TownPlan plan, Vector2 at, Vector2 shrine)
    {
        public readonly TownPlan Plan = plan; public readonly Vector2 At = at, Shrine = shrine; public Node3D? Root; public int Done; public Task<TownDay>? Day; public readonly List<OmniLight3D> Lamps = []; public readonly List<Stations.Station> Work = []; public Node3D? Soul;
    }

    private readonly List<Built> _all = [];
    private readonly Stopwatch _watch = new();
    private World _world = null!;
    private Stations _stations = null!;
    private float _age;

    /// <summary>The longest one frame spent on building, in milliseconds.</summary>
    public double Longest { get; private set; }
    public void Forget() => Longest = 0;

    public void Setup(World world, Stations stations, ContentSet content)
    {
        _world = world; _set = content.People.Towns; _wares = content.Factions.Rules.Theft; _stations = stations; if (world.Wide is not { } land) return;
        foreach (var plan in land.Towns) _all.Add(new Built(plan, land.Here(plan.Place.X, plan.Place.Z), land.Here(plan.TheShrine.X, plan.TheShrine.Z)));
    }

    /// <summary>Whether everything around this spot stands.</summary>
    public bool Stands(Vector3 at) => _all.TrueForAll(t => Gap(t, at) > AtOnce || t.Root is not null && t.Done == t.Plan.Things.Count);
    private static float Gap(Built t, Vector3 at) => Math.Min(t.At.DistanceTo(new Vector2(at.X, at.Z)) - (float)TownPlan.WallAt, t.Shrine.DistanceTo(new Vector2(at.X, at.Z)));

    public void Step(float dt, Vector3 at, float night, bool below)
    {
        Visible = !below; if (below) return; _age += dt; _watch.Restart();
        foreach (var t in _all)
        {
            var gap = Gap(t, at); if (gap > Gone && t.Root is not null) { foreach (var s in t.Work) _stations.Take(s); t.Work.Clear(); t.Lamps.Clear(); t.Root.QueueFree(); t.Root = null; t.Soul = null; t.Done = 0; }
            if (gap < Near) Begin(t);
            if (gap < Near && t.Done < t.Plan.Things.Count) { if (t.Root is null) AddChild(t.Root = new Node3D { Name = t.Plan.Place.Id }); while (t.Done < t.Plan.Things.Count && (gap < AtOnce || _watch.Elapsed.TotalMilliseconds < Budget)) Put(t, t.Plan.Things[t.Done++]); }
            foreach (var light in t.Lamps) { light.Visible = night > 0.02f; light.LightEnergy = 0.8f * night; }
            if (t.Soul is { } soul) { soul.Position = soul.Position with { Y = 1.72f + MathF.Sin(_age * 1.4f) * 0.07f }; soul.Rotation = new Vector3(0, _age * 0.7f, 0); }
        }
        Longest = Math.Max(Longest, _watch.Elapsed.TotalMilliseconds);
    }

    // ---- the people's side of it ----------------------------------------------------------------

    /// <summary>Where the people of a town spend their day. It is worked out beside the picture, and kept as long as the world.</summary>
    private Task<TownDay> Begin(Built t) => t.Day ??= Task.Run(() => new TownDay(_world.Wide!.Earth, t.Plan, _set, _wares.In(t.Plan.Place.Id)));
    private TownFolkSet _set = null!;
    private TheftRules _wares = null!;
    private Built? Find(string town) => _all.Find(t => t.Plan.Place.Id == town);
    /// <summary>The haven of the seed within so many meters of its wall or its shrine, the closest one.</summary>
    public string? Close(Vector3 at, float within) => _all.Where(t => t.Plan.Place.Kind == PlaceKind.Haven && Gap(t, at) < within).MinBy(t => Gap(t, at))?.Plan.Place.Id;
    public Vector2? Middle(string town) => Find(town)?.At;
    /// <summary>Inside its walls.</summary>
    public string? Inside(Vector3 at) => _all.Find(t => t.Plan.Place.Kind == PlaceKind.Haven && t.At.DistanceTo(new Vector2(at.X, at.Z)) < TownPlan.WallAt + 2)?.Plan.Place.Id;
    /// <summary>The day of a town, or null while it is being worked out.</summary>
    /// <param name="wait">Whether the game may stand still for it, as when a save is opened.</param>
    public TownDay? Day(string town, bool wait = false) => Find(town) is not { } t ? null : Begin(t) is var day && (wait || day.IsCompleted) ? day.Result : null;
    public Vector2 Here(Stand s) => _world.Wide!.Here(s.X, s.Z);
    /// <summary>Where the trader stands who sells to those the town keeps out.</summary>
    public Vector2? Stall(string town) => Day(town) is { } day ? Here(day.Stall) : null;
    /// <summary>Before the shrine of a town, where everybody may stand.</summary>
    public (Vector2 At, float Yaw)? Outside(string town) => Find(town) is { } t && t.Plan.TheShrine is var s ? (t.Shrine + new Vector2((float)s.FaceX, (float)s.FaceZ) * 3.3f, Mathf.Atan2((float)s.FaceX, (float)s.FaceZ)) : null;

    /// <summary>A way on foot in one of these towns, or null where <see cref="Way"/> has to look for itself.</summary>
    public IReadOnlyList<Vector2>? Way(Vector2 a, Vector2 b)
    {
        if (_all.Count == 0 || Close(new Vector3(a.X, 0, a.Y), 60) is not { } town || Day(town) is not { } day) return null;
        var (ax, az) = _world.Wide!.There(a.X, a.Y); var (bx, bz) = _world.Wide.There(b.X, b.Y); return day.Path(ax, az, bx, bz) is { } way ? [.. way.Select(p => _world.Wide.Here(p.X, p.Z))] : [a, b];
    }

    /// <summary>Whether a lamp burns near enough to stand in its light.</summary>
    public bool Lit(Vector3 at) { foreach (var t in _all) foreach (var l in t.Lamps) if (l.Visible && l.GlobalPosition.DistanceTo(at) < l.OmniRange * 0.8f) return true; return false; }

    private void Put(Built t, TownThing thing)
    {
        var at = _world.Wide!.Here(thing.X, thing.Z); var turn = Mathf.Atan2((float)thing.FaceX, (float)thing.FaceZ);
        switch (thing.What)
        {
            case TownPlan.Shrine: t.Soul = World.RaiseShrine(t.Root!, _world.On(at.X, at.Y), 1); return;
            case Crafting.Forge or Crafting.Workbench or Crafting.BrewingTable or Crafting.CookingFire: t.Work.Add(_stations.Put(thing.What, _world.On(at.X, at.Y), Mathf.RadToDeg(turn))); return;
        }
        var model = thing.What == TownPlan.Lamp ? "lamp_post" : thing.What; var (node, reach) = _world.Masonry.Raise(t.Root!, model); node.Position = new Vector3(at.X, Masonry.Lowest(_world, at, Math.Min(reach, 4)), at.Y); node.Rotation = new Vector3(0, turn, 0);
        if (thing.What == TownPlan.Lamp) { var light = Masonry.LampLight(); node.AddChild(light); t.Lamps.Add(light); }
    }
}
