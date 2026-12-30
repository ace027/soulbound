using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>What was laid down, or was too heavy to take along. It lies where it fell for one whole day of the world, so at least until the creatures there are back, and is saved with the play.</summary>
public sealed partial class Piles : Node3D
{
    private const float Reach = 1.9f, Close = 1.2f;
    private sealed class Pile(Vector3 at, double until, Find what, Node3D look, int number = -1) { public readonly int Number = number; public readonly Vector3 At = at; public double Until = until; public Find What = what; public readonly Node3D Look = look; }

    private readonly List<Pile> _lying = [];
    private LiveCombat _fight = null!;
    private World _world = null!;
    private float _time;

    public int Count => _lying.Count;
    /// <summary>Everything that lies around, for the tests.</summary>
    internal IEnumerable<(Vector3 At, Find What)> All => _lying.Select(p => (p.At, p.What));
    private double Day => _world.Days.DayMinutes * 60;

    public void Setup(World world, LiveCombat fight) { _world = world; _fight = fight; }

    /// <summary>Lay something down here, or onto what already lies here.</summary>
    public void Lay(Find what, Vector3 at)
    {
        if (what.Empty) return;
        if (_lying.Find(p => p.At.DistanceTo(at) < Close) is { } here) { here.What.Add(what); here.Until = _world.Age + Day; return; }
        Put(what, at, _world.Age + Day);
    }

    /// <summary>In a shared world the server says what lies where. A pile that has changed is another one.</summary>
    public void Show(IReadOnlyDictionary<int, (System.Numerics.Vector3 At, Find What)> all)
    {
        for (var i = _lying.Count - 1; i >= 0; i--) if (!all.TryGetValue(_lying[i].Number, out var there) || there.What != _lying[i].What) { _lying[i].Look.QueueFree(); _lying.RemoveAt(i); }
        foreach (var (number, (at, what)) in all) if (!_lying.Exists(p => p.Number == number)) Put(what, new Vector3(at.X, at.Y, at.Z), double.PositiveInfinity, number);
    }
    public int Number(Find what) => _lying.Find(p => p.What == what)?.Number ?? -1;
    public void Take(LiveCombat fight) => _fight = fight;

    private void Put(Find what, Vector3 at, double until, int number = -1)
    {
        var look = new Node3D(); AddChild(look); look.GlobalPosition = at;
        var sack = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.22f, Height = 0.36f, RadialSegments = 12, Rings = 6, Material = Look.Plain(new Color("8a6a45")) }, Position = new Vector3(0, 0.15f, 0) };
        var knot = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.09f, BottomRadius = 0.04f, Height = 0.12f, RadialSegments = 10, Material = Look.Plain(new Color("6e5233")) }, Position = new Vector3(0, 0.36f, 0) };
        var light = new MeshInstance3D { Name = "light", Mesh = Meshes.Diamond(0.09f, Look.Of("toon", ("base_color", new Color("ffe08a")), ("glow", 1.8f))), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        foreach (var part in new[] { sack, knot, light }) look.AddChild(part);
        _lying.Add(new Pile(at, until, what, look, number));
    }

    public void Keep(Keeper k)
    {
        var n = k.It(_lying.Count);
        for (var i = 0; i < n; i++)
        {
            var p = k.Loading ? null : _lying[i]; var at = k.It(p?.At ?? default); var until = k.It(p?.Until ?? 0); var what = LiveCombat.Keep(k, p?.What); if (k.Loading) Put(what, at, until);
        }
    }

    /// <summary>The land has changed under them, so everything comes to where its owner wakes.</summary>
    public void Gather(Vector3 at) { var all = _lying.ToList(); foreach (var p in all) { p.Look.QueueFree(); } _lying.Clear(); foreach (var p in all) Lay(p.What, at); }

    public void Step(float dt)
    {
        _time += dt;
        for (var i = _lying.Count - 1; i >= 0; i--)
        {
            var p = _lying[i]; if (p.What.Empty || _world.Age >= p.Until) { p.Look.QueueFree(); _lying.RemoveAt(i); continue; }
            var light = p.Look.GetNode<Node3D>("light"); light.Position = new Vector3(0, 0.75f + Mathf.Sin(_time * 1.8f + i) * 0.06f, 0); light.Rotation = new Vector3(0, _time * 1.3f, 0);
        }
    }

    /// <summary>The nearest one in reach. Something of it that can still be carried comes before one that is too heavy.</summary>
    public (Find What, bool Fits)? Near(Vector3 at)
    {
        var near = _lying.Where(p => p.At.DistanceTo(at) < Reach && !p.What.Empty).OrderBy(p => p.At.DistanceTo(at)).ToList(); if (near.Count == 0) return null;
        return near.Find(p => Fits(p.What)) is { } some ? (some.What, true) : (near[0].What, false);
    }

    private bool Fits(Find f)
    {
        var life = _fight.Life; var c = life.Content; return f.Coin > 0 || f.Goods.Keys.Any(id => Outfit.Fits(life, Outfit.Weight(c, c.Materials[id]))) || f.Gear.Any(g => Outfit.Fits(life, Outfit.Weight(c, g)));
    }

    /// <summary>Take up what can be carried. The rest stays where it is.</summary>
    public Find PickUp(Find what)
    {
        var had = new Find(); had.Add(what); var left = _fight.Take(what); var pile = _lying.Find(p => p.What == what)!; pile.What = left;
        had.Coin -= left.Coin; foreach (var (id, n) in left.Goods) if ((had.Goods[id] -= n) == 0) had.Goods.Remove(id); had.Gear.RemoveAll(left.Gear.Contains); return had;
    }
}
