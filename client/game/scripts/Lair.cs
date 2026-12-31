using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;
using Soulbound.World;
using V3 = System.Numerics.Vector3;

namespace Soulbound.Game;

/// <summary>
/// The lair of a boss while somebody is near: what stands in it, the marks and the bad ground, and the helpers. How the boss fights is up to its <see cref="BossFight"/>, which a server runs too; this only shows it.
/// All of it is simple stand-in shapes until the looks are designed.
/// </summary>
public sealed partial class Lair : Node3D, ILair
{
    private World _world = null!; private Effects _effects = null!;
    private Func<Kind, Vector3, Foe, Creature> _spawn = null!; private Action<Creature> _gone = null!;
    private readonly Dictionary<BossMark, (Mark Shown, V3 At, float Yaw)> _marks = [];
    private readonly Dictionary<BadGround, (Mark Shown, V3 At, float Length)> _grounds = [];
    private readonly Dictionary<LairThing, Node3D> _things = [];
    private readonly Dictionary<LairThing, Creature> _breakables = [];
    private readonly List<Creature> _helpers = [], _leaving = [];
    private readonly Stack<Mark> _spare = [];
    private float _hooves;

    public Creature Boss { get; private set; } = null!;
    public BossFight Fight { get; private set; } = null!;
    /// <summary>What just happened, for words on the screen and for the tests.</summary>
    public Action<string, Vector3>? Told { get; set; }

    public Lair Setup(World world, Effects effects, Creature boss, Func<Kind, Vector3, Foe, Creature> spawn, Action<Creature> gone)
    {
        _world = world; _effects = effects; Boss = boss; _spawn = spawn; _gone = gone; Name = $"lair_{boss.Kind.Id}"; Fight = BossFight.For(boss.Mind, this); Rim(); return this;
    }

    /// <summary>A lair in a world that a server decides: the fight is as it says, see <see cref="SeenFight"/>.</summary>
    /// <param name="bodies">Who has that number among everybody, if it is something that belongs to a boss.</param>
    public Lair Setup(World world, Effects effects, Creature boss, V3 middle, Func<int, Creature?> bodies)
    {
        _world = world; _effects = effects; Boss = boss; _middle = middle; _bodies = bodies; Name = $"lair_{boss.Kind.Id}"; Fight = new SeenFight(boss.Mind, boss.Nearby.Content.Bosses.ById[boss.Kind.Id], this); Rim(); return this;
    }
    private V3? _middle; private Func<int, Creature?>? _bodies;

    // ---- what the fight asks of the lair -------------------------------------------------

    Around ILair.Around => Boss.Nearby;
    public V3 Middle => _middle ?? Boss.Mind.Home;

    IReadOnlyList<(V3 At, float Radius)>? ILair.Has(string kind) => LairLand.Has(_world.Wide?.Shape, Boss.Kind.Id, Middle, kind);

    Mind? ILair.Call(string kind, Foe foe, V3 at)
    {
        var c = _spawn(Kind.Of(kind) with { GiveUp = 300, Warns = 0, Notice = 60 }, _world.Clear(at.Seen(), Kind.Of(kind).Bulk), foe); _helpers.Add(c); _effects.Pillar(c.Position, new Color("b070ff")); return c.Mind;
    }
    void ILair.Dismiss(Mind helper) { if (_helpers.Find(h => h.Mind == helper) is not { } c) return; _helpers.Remove(c); _leaving.Add(c); if (c.Solid) _effects.Dust(c.Position, 12); }

    /// <summary>The server said that something happened here.</summary>
    internal void Hears(string what, V3 at) => ((ILair)this).Happens(what, at);

    void ILair.Happens(string what, V3 at)
    {
        var here = at.Seen(); here.Y = Ground(here.X, here.Z);
        switch (what)
        {
            case "part": _effects.Wave(here, 14, Sign, 0.9f); _effects.Shake = 1; break;
            case "open": _effects.Wave(here, 5, Safe, 0.6f); _effects.Ring(Boss.Middle, 3, Safe, 0.6f, 0); break;
            case "dive" or "up" or "step": _effects.Dust(here, 24); break;
            case "through": _effects.Ring(here + Vector3.Up, 1.6f, Tint("tears"), 0.4f); break;
            case "helper" or "falls" or "buds" or "false" or "gone" or "banner" or "pulled" or "touch" or "calls" or "core" or "tears" or "breaks" or "wind": _effects.Ring(here + Vector3.Up * 0.5f, 1.5f, Tint(what), 0.5f, 0); break;
            default:
                Boss.LetsGo(); if (Fight.Def.Moves.Find(m => m.Id == what) is not { } move) { _effects.Ring(here + Vector3.Up, 0.8f, Tint(what), 0.3f); break; }
                _effects.Wave(here, move.Shape == "circle" ? (float)move.Length : 3, Tint(what), 0.4f); if (move.Big) _effects.Shake = Math.Max(_effects.Shake, 0.6f); break;
        }
        Told?.Invoke(what, here);
    }

    // ---- what one sees ------------------------------------------------------------------------

    private static readonly Color Safe = new("9ff2ff"), Sign = new("ff9a5c"), Heavy = new("fff0b8");

    /// <summary>What a move or a thing is made of, by its color. Marks also differ in shape and in how they fill, so nobody has to tell colors apart.</summary>
    private Color Tint(string what) => new(what switch
    {
        "breath" or "fire_lane" or "heat" or "burning" => "ff8a2a", "storm" or "strike" or "lightning" => "ffe45a", "wave" or "whirlpool" or "surface" or "dive" when Boss.Kind.Swims => "3fa8ff", "surface" or "glass" => "8fe0d8",
        "thorn" or "thorns" or "roots" or "blight" or "bud" or "buds" => "9ad84a", "void" or "rend" or "tear" or "tears" or "through" or "burst" or "core" => "b070ff", "grave_circle" or "chest" or "helper" => "b98cff", "light" or "lantern" or "calls" or "touch" => "ffd45a", "wind" or "gust" => "dfeeff", _ => "ff5c38",
    });

    /// <summary>The ground, or the water over it.</summary>
    private float Ground(float x, float z) { var h = _world.Height(x, z); return Math.Max(h, _world.Water(new Vector3(x, h, z))); }

    private Mark Take() { if (_spare.TryPop(out var m)) return m; m = new Mark(); AddChild(m); return m; }
    private void Back(Mark m) { m.Visible = false; _spare.Push(m); }

    /// <summary>The player, as the boss sees them. For the tests.</summary>
    internal IRival PlayerSeen => Boss.Nearby.Rivals[0];

    /// <summary>After everybody has made their step: show how it stands now.</summary>
    public void Step(float dt)
    {
        // Some bosses are opened by enough damage at the right moment, whatever it came from.
        var hp = Boss.Foe.Hp; if (hp < _hp && Boss.Foe.Alive && _bodies is null) Boss.Mind.Dealt(PlayerSeen, _hp - hp); Counted();
        ShowMarks(); ShowGrounds(); ShowThings(dt);
        if (Boss.Kind.Id == "wild_hunt" && Boss.Solid && Fight.Fighting && (_hooves -= dt) < 0) { _hooves = 0.35f; _effects.Dust(Boss.Position, 5); }   // the false ones raise none
        foreach (var c in _helpers) if (c.Buried) _leaving.Add(c); _helpers.RemoveAll(c => c.Buried); foreach (var c in _leaving) _gone(c); _leaving.Clear();
    }

    private double _hp;
    /// <summary>What it has lost so far is known.</summary>
    internal void Counted() => _hp = Boss.Foe.Hp;

    private void ShowMarks()
    {
        foreach (var (k, shown) in _marks) if (!Fight.Marks.Contains(k)) { Back(shown.Shown); _marks.Remove(k); }
        foreach (var k in Fight.Marks)
        {
            if (!k.Shown) continue; if (!_marks.TryGetValue(k, out var m)) m = (Take(), new V3(float.NaN), 0); var edge = k.Move.Big ? Heavy : (Color?)null;
            if (!(Space.Length(Space.Flat(m.At - k.At)) < 0.05f && Math.Abs(m.Yaw - k.Yaw) < 0.01f))
            {
                if (k.Whole) m.Shown.LayAround(k.At.Seen(), Math.Min(Fight.Radius + 1, k.UpTo), k.Safe, Tint(k.Move.Id), Heavy, Ground); else m.Shown.Lay(k.Shape, k.At.Seen(), k.Yaw, k.Length, k.Width, Tint(k.Move.Id), false, Ground, edge);
                m = (m.Shown, k.At, k.Yaw);
            }
            m.Shown.Visible = true; m.Shown.Fill(1 - Math.Clamp(k.LandsIn / k.Warns, 0, 1)); _marks[k] = m;
        }
    }

    private void ShowGrounds()
    {
        foreach (var (g, shown) in _grounds) if (!Fight.Grounds.Contains(g)) { Back(shown.Shown); _grounds.Remove(g); }
        foreach (var g in Fight.Grounds)
        {
            if (!_grounds.TryGetValue(g, out var m)) m = (Take(), new V3(float.NaN), 0);
            if (!(Space.Length(Space.Flat(m.At - g.At)) < 0.05f && Math.Abs(m.Length - g.Length) < 0.1f)) { m.Shown.Lay(g.Shape, g.At.Seen(), g.Yaw, g.Length, g.Width, Tint(g.What), g.What is "glass" or "heat", Ground); m = (m.Shown, g.At, g.Length); }
            m.Shown.Visible = true; m.Shown.Fill(1, Math.Min(1, g.Left)); _grounds[g] = m;
        }
    }

    private void ShowThings(float dt)
    {
        foreach (var (t, c) in _breakables) if (!Fight.Things.Contains(t) || t.Gone || !c.Foe.Alive) { if (!c.Foe.Alive) _effects.Sparks(c.Middle, Vector3.Up, Tint(t.Kind), 24, 7); if (_bodies is null) _leaving.Add(c); _breakables.Remove(t); }
        foreach (var (t, n) in _things) if (!Fight.Things.Contains(t) || t.Gone) { n.QueueFree(); _things.Remove(t); }
        foreach (var t in Fight.Things)
        {
            if (t.Gone) continue;
            if (Fight is SeenFight seen && seen.Body(t) is >= 0 and var number)
            {
                if (_bodies!(number) is { } body && body.Foe.Alive && _breakables.GetValueOrDefault(t) != body) { body.LooksLike(t.Kind == "false" ? Rider() : LairShapes.Of(t.Kind, t.Radius, Tint(t.Kind))); _breakables[t] = body; } continue;
            }
            if (t.Foe is { } foe)
            {
                if (!foe.Alive || _breakables.ContainsKey(t)) continue; var c = _spawn(Kind.Thing(t.Radius), t.At.Seen(), foe); c.LooksLike(t.Kind == "false" ? Rider() : LairShapes.Of(t.Kind, t.Radius, Tint(t.Kind))); _breakables[t] = c; continue;
            }
            if (!_things.TryGetValue(t, out var node)) { _things[t] = node = LairShapes.Of(t.Kind, t.Radius, Tint(t.Kind)); AddChild(node); if (t.Kind is not "light") node.Rotation = new Vector3(0, Space.YawTo(Space.Flat(t.At - Middle)), 0); }
            var at = t.At.Seen(); at.Y = Ground(at.X, at.Z); node.Position = at; LairShapes.Glow(node, t.Glows || t.Kind is "light");
        }
        foreach (var (t, c) in _breakables) if (t.Kind != "false") c.Scale = Vector3.One * (t.Glows ? 1.12f : 1);
    }

    /// <summary>A false Huntsman: the same body, that does nothing.</summary>
    private Node3D Rider() { var look = Boss.Double(); look.Scale = Vector3.One * Boss.Kind.Scale; return look; }

    /// <summary>The ledge of the Cloudbreaker: stones all around, but for the side that is open.</summary>
    private void Rim()
    {
        if (Fight.OpenEdge is not { } edge) return; for (var i = 0; i < 40; i++) { var yaw = i * Mathf.Tau / 40; if (Space.Off(edge, Space.Facing(yaw)) <= (float)Fight.Def.Of("ledgeDegrees") / 2) continue; var at = (Middle + Space.Facing(yaw) * (Fight.Radius + 1)).Seen(); var stone = LairShapes.Of("rim", 1.2f, Colors.Gray); AddChild(stone); stone.Position = at with { Y = Ground(at.X, at.Z) }; stone.Rotation = new Vector3(0, yaw, 0); }
    }

    /// <summary>The lair is put away, with everybody it called.</summary>
    public void Clear() { foreach (var c in _helpers.Concat(_breakables.Values).Concat(_leaving)) _gone(c); _helpers.Clear(); _breakables.Clear(); _leaving.Clear(); QueueFree(); }
}

/// <summary>Simple stand-in shapes for what belongs to a lair. Each has a shape of its own, so none is told by its color alone.</summary>
internal static class LairShapes
{
    private static readonly Color Rock = new("77707a"), Pale = new("a8a2a0"), Wood = new("5d452f");

    private static MeshInstance3D Add(Node3D on, Mesh mesh, Material look, Vector3 at, Vector3? turn = null) { var part = new MeshInstance3D { Mesh = mesh, MaterialOverride = look, Position = at, RotationDegrees = turn ?? Vector3.Zero }; on.AddChild(part); return part; }
    private static CylinderMesh Post(float top, float foot, float high) => new() { TopRadius = top, BottomRadius = foot, Height = high, RadialSegments = 9, Rings = 1 };
    private static Material Bright(Color c) => Look.Of("toon", ("base_color", c), ("glow", 1.6f));
    private static void Blocks(Node3D on, float radius, float high) { var body = new StaticBody3D { CollisionLayer = Feet.Ground, CollisionMask = 0 }; body.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = radius, Height = high }, Position = Vector3.Up * high / 2 }); on.AddChild(body); }

    public static Node3D Of(string kind, float r, Color tint)
    {
        var on = new Node3D { Name = kind };
        switch (kind)
        {
            case "pillar": Add(on, Post(r * 0.8f, r, 7), Look.Plain(Rock), Vector3.Up * 3.5f); Blocks(on, r, 7); break;
            case "grave": Add(on, new BoxMesh { Size = new Vector3(1.4f, 0.3f, 2.4f) }, Look.Plain(Pale), Vector3.Up * 0.15f); Add(on, new BoxMesh { Size = new Vector3(1.2f, 1.5f, 0.25f) }, Look.Plain(Rock), new Vector3(0, 0.75f, 1.3f)); break;
            case "wreck" or "rock": break;   // the land has them already
            case "stone": Add(on, new BoxMesh { Size = new Vector3(1.1f, 4.4f, 0.7f) }, Look.Plain(Pale), Vector3.Up * 2.2f, new Vector3(0, 0, 3)); Blocks(on, 0.55f, 4); break;
            case "spur": Add(on, Post(0.15f, r, 3.4f), Look.Plain(Rock), Vector3.Up * 1.7f, new Vector3(0, 0, 14)); Blocks(on, r * 0.7f, 3); break;
            case "rim": Add(on, new SphereMesh { Radius = r, Height = r * 1.5f, RadialSegments = 7, Rings = 4 }, Look.Plain(Rock), Vector3.Up * 0.3f); break;
            case "lantern": Add(on, Post(0.08f, 0.12f, 2.6f), Look.Plain(Wood), Vector3.Up * 1.3f); Add(on, new BoxMesh { Size = new Vector3(0.5f, 0.6f, 0.5f) }, Bright(tint), Vector3.Up * 2.7f); Shines(on, tint, 7, 2.7f); break;
            case "light": Add(on, new SphereMesh { Radius = 0.35f, Height = 0.7f, RadialSegments = 10, Rings = 6 }, Bright(tint), Vector3.Up * 1.1f); Shines(on, tint, 5, 1.1f); break;
            case "tear": Add(on, new TorusMesh { InnerRadius = r * 0.75f, OuterRadius = r, Rings = 20, RingSegments = 6 }, Bright(tint), Vector3.Up * (r + 0.2f), new Vector3(90, 0, 0)); Shines(on, tint, 5, 1.2f); break;
            case "banner": Add(on, Post(0.05f, 0.07f, 3.4f), Look.Plain(Wood), Vector3.Up * 1.7f); Add(on, new BoxMesh { Size = new Vector3(1.0f, 1.5f, 0.05f) }, Look.Plain(new Color("a83a2a")), new Vector3(0.5f, 2.5f, 0)); break;
            case "chest": Add(on, new BoxMesh { Size = new Vector3(1.3f, 0.8f, 0.8f) }, Look.Plain(Wood), Vector3.Up * 0.4f); Add(on, new BoxMesh { Size = new Vector3(0.3f, 0.3f, 0.1f) }, Bright(tint), new Vector3(0, 0.55f, 0.42f)); Shines(on, tint, 4, 1); break;
            case "bud": Add(on, new SphereMesh { Radius = r, Height = r * 2.6f, RadialSegments = 10, Rings = 6 }, Bright(tint), Vector3.Up * r); break;
            default: Add(on, new SphereMesh { Radius = r, Height = r * 2 }, Look.Plain(tint), Vector3.Up * r); break;
        }
        return on;
    }

    private static void Shines(Node3D on, Color tint, float meters, float high) => on.AddChild(new OmniLight3D { Name = "glow", LightColor = tint, OmniRange = meters, LightEnergy = 1.4f, Position = Vector3.Up * high });
    /// <summary>Lit, or out.</summary>
    public static void Glow(Node3D thing, bool lit) { if (thing.FindChild("glow", false, false) is OmniLight3D light) light.Visible = lit; }
}
