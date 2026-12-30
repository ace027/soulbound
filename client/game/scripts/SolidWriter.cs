using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Soulbound.Played;
using Soulbound.World;

namespace Soulbound.Game;

public partial class Main
{
    /// <summary>
    /// Everything in the open land that stands still and that a foot or a bolt meets, taken from what the physics engine holds, so nothing solid can be forgotten. The ground isn't in it: a server makes that itself, see <see cref="Patch"/>.
    /// </summary>
    /// <param name="under">Only what is under this one, or null for everything.</param>
    private Solids SolidThings(Node? under = null)
    {
        var hulls = new List<Hull>(); var known = new Dictionary<ulong, int>(); var built = new List<Solids.Built>(); var trunks = new List<Solids.Trunk>(); var rocks = new List<Solids.Rock>();
        foreach (var node in (under ?? GetTree().Root).FindChildren("*", nameof(StaticBody3D), true, false))
        {
            var body = (StaticBody3D)node; if ((body.CollisionLayer & Feet.Ground) == 0) continue;
            foreach (var child in body.GetChildren())
            {
                if (child is not CollisionShape3D { Shape: { } shape } at || shape is HeightMapShape3D) continue;
                var stands = at.GlobalTransform; if (Dungeon.Under(at.GlobalPosition)) stands.Origin += Dungeon.Apart;   // a server keeps the dungeon beside the land
                if (shape is SphereShape3D ball) { rocks.Add(new(stands.Origin.Plain(), ball.Radius * stands.Basis.X.Length())); continue; }
                if (shape is CylinderShape3D trunk) { trunks.Add(new((stands.Origin - Vector3.Up * trunk.Height / 2).Plain(), trunk.Radius, trunk.Height)); continue; }
                var faces = shape switch { ConcavePolygonShape3D mesh => mesh.Data, BoxShape3D box => new BoxMesh { Size = box.Size }.GetFaces(), _ => throw new InvalidDataException($"{shape.GetType().Name} can't be written down yet") };
                if (!known.TryGetValue(shape.GetInstanceId(), out var hull)) { known[shape.GetInstanceId()] = hull = hulls.Count; hulls.Add(Welded(faces)); }
                var b = stands.Basis; built.Add(new(hull, new(b.X.X, b.X.Y, b.X.Z, 0, b.Y.X, b.Y.Y, b.Y.Z, 0, b.Z.X, b.Z.Y, b.Z.Z, 0, stands.Origin.X, stands.Origin.Y, stands.Origin.Z, 1)));
            }
        }
        return new(hulls, built, trunks, rocks);
    }

    /// <summary>Read the file back and ask both the engine and <see cref="Terrain"/> where a foot stands and what is in the way, all over the land.</summary>
    private async Task<bool> SameGround(string walls)
    {
        for (var i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        using var file = File.OpenRead(walls); var there = new Terrain(_world.Land.Shape, null, Solids.Read(file)); var luck = new Random(3); var off = 0; var worst = 0f; var ways = 0; var met = 0; const int asked = 40000; var things = there.Solid;
        for (var i = 0; i < asked; i++)
        {
            // Half of the places are near something solid, because the rest is meadow.
            var near = (i % 4) switch { 0 => things.Houses[luck.Next(things.Houses.Count)].Stands.Translation, 1 => things.Trunks[luck.Next(things.Trunks.Count)].Foot, _ => Land.Middle.Plain() is var m ? new System.Numerics.Vector3(m.X, 0, m.Y) : default };
            var reach = i % 4 == 0 ? 12 : i % 4 == 1 ? 2 : 380f; var x = near.X + ((float)luck.NextDouble() * 2 - 1) * reach; var z = near.Z + ((float)luck.NextDouble() * 2 - 1) * reach; if (!Land.Holds(x, z)) continue;
            var from = new Vector3(x, _world.Height(x, z) + 0.5f + (float)luck.NextDouble() * 9, z); var here = Rays.Hit(this, from, from + Vector3.Down * 60, out var at, out _) ? at.Y : float.NaN; var floor = there.Floor(from.Plain(), out _); if (!(Mathf.Abs(here - floor) < 0.03f)) { off++; if (off < 5) GD.Print($"A foot at {from} stands at {here} here and at {floor} there"); } else worst = Mathf.Max(worst, Mathf.Abs(here - floor));
            var angle = (float)luck.NextDouble() * Mathf.Tau; var to = from + new Vector3(Mathf.Sin(angle), (float)luck.NextDouble() * 0.4f - 0.2f, Mathf.Cos(angle)) * 6; var hit = Rays.Hit(this, from, to, out var stop, out _); var same = there.Hit(from.Plain(), to.Plain(), out var stopped); if (hit) met++;
            if (hit != same || hit && stop.DistanceTo(stopped.Seen()) > 0.15f) { ways++; if (ways < 5) GD.Print($"From {from} to {to}: {(hit ? stop : "free")} here, {(same ? stopped : "free")} there"); }
        }
        // A line that only just touches an edge can go either way.
        var good = off <= asked / 2000 && ways <= asked / 1000;
        GD.Print($"{(good ? "ok  " : "FAIL")} the server's ground is the game's: {off} of {asked} feet stand elsewhere (else within {worst * 1000:0} mm), and {ways} ways of which {met} are blocked end elsewhere"); return good;
    }

    /// <summary>What towns are built of, one of each, side by side. See <see cref="TownKit"/>.</summary>
    private Solids TownThings()
    {
        var root = new Node3D(); AddChild(root); var stations = new Stations(); root.AddChild(stations);
        for (var i = 0; i < TownKit.Kinds.Count; i++) { var at = new Vector3(i * TownKit.Apart, 0, 0); if (TownKit.IsStation(TownKit.Kinds[i])) stations.Put(TownKit.Kinds[i], at, 0); else _world.Masonry.Raise(root, TownKit.Kinds[i] == Soulbound.Rules.TownPlan.Lamp ? "lamp_post" : TownKit.Kinds[i]).Node.Position = at; }
        var all = SolidThings(root); RemoveChild(root); root.QueueFree(); return all;
    }

    private Terrain? _theirs;
    private readonly Random _asks = new(4);
    private int _askedGround, _offGround, _askedWays, _offWays;

    /// <summary>In a whole world a bot asks both the engine and the server's own land about the ground, the trees, the rocks and the bridges around it, wherever it comes.</summary>
    private void AsksGround()
    {
        if (_world.Wide is not { } wide || Dungeon.Under(_player.Position)) return; _theirs ??= Map.Load().In(wide.Shape).Land; var here = _player.Position;
        for (var i = 0; i < 40; i++)
        {
            float Any(float reach) => ((float)_asks.NextDouble() * 2 - 1) * reach; var x = here.X + Any(40); var z = here.Z + Any(40); if (!_world.Far!.Solid(new(x, 0, z))) continue;
            var from = new Vector3(x, _world.Height(x, z) + 0.6f + (float)_asks.NextDouble() * 7, z); var down = Rays.Hit(this, from, from + Vector3.Down * 60, out var at, out _) ? at.Y : float.NaN; var floor = _theirs.Floor(from.Plain(), out _); _askedGround++;
            if (!(Mathf.Abs(down - floor) < 0.05f)) { if (_offGround++ < 5) GD.Print($"At {from} the ground is at {down} here, and at {floor} there"); continue; }
            var to = from + new Vector3(Any(6), Any(1), Any(6)); var hit = Rays.Hit(this, from, to, out var stop, out _); var same = _theirs.Hit(from.Plain(), to.Plain(), out var stopped); _askedWays++;
            if (hit != same || hit && stop.DistanceTo(stopped.Seen()) > 0.2f) if (_offWays++ < 5) GD.Print($"From {from} to {to}: {(hit ? stop : "free")} here, {(same ? stopped : "free")} there");
        }
    }

    /// <summary>The same triangles, with each corner written once.</summary>
    private static Hull Welded(Vector3[] faces)
    {
        var points = new List<System.Numerics.Vector3>(); var known = new Dictionary<Vector3, int>(); var corners = new int[faces.Length];
        for (var i = 0; i < faces.Length; i++) { if (!known.TryGetValue(faces[i], out var at)) { known[faces[i]] = at = points.Count; points.Add(faces[i].Plain()); } corners[i] = at; }
        return new([.. points], corners);
    }
}
