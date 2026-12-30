using System;
using System.Collections.Generic;
using Godot;

namespace Soulbound.Game;

/// <summary>
/// The grass, wheat and flowers around the player. A fixed set of patches is laid like tiles around the camera, and a tile left behind moves to the front.
/// The tufts in a patch know nothing of the land: the grass shader gives each one its height and color, so moving a patch costs nothing.
/// </summary>
public sealed partial class Flora : Node3D
{
    private sealed record Ring(float Size, int Across, List<MultiMeshInstance3D> Tiles, List<Vector2I> Cells, bool OnlyWheat, bool SkipWheat);
    private readonly List<Ring> _rings = [];
    private readonly RandomNumberGenerator _rng = new() { Seed = 20261227 };
    private Land _land = null!;

    public void Setup(Land land, Func<string, (string, Variant)[], ShaderMaterial> look)
    {
        _land = land;
        var grass = Meshes.Tuft(_rng); var wide = Meshes.Tuft(_rng, 4, 2.6f, 1.15f); var wheat = Meshes.Wheat(_rng, 5, 1); var wheatWide = Meshes.Wheat(_rng, 4, 2.2f); var flower = Meshes.Flower(_rng);
        // Around the player: every blade. Farther out: fewer, wider ones, which hand over to the ground's own color.
        Lay(14, 9, 1150, grass, look("grass", [("kind", 0), ("reach", 58f)]));
        Lay(28, 11, 900, wide, look("grass", [("kind", 0), ("near_end", 52f), ("reach", 145f)]));
        Lay(14, 9, 1500, wheat, look("grass", [("kind", 1), ("reach", 58f)]), onlyWheat: true);
        Lay(28, 13, 1500, wheatWide, look("grass", [("kind", 1), ("near_end", 52f), ("reach", 175f)]), onlyWheat: true);
        Lay(14, 9, 210, flower, look("grass", [("kind", 2), ("reach", 58f)]), skipWheat: true);
    }

    private void Lay(float size, int across, int each, ArrayMesh mesh, ShaderMaterial material, bool onlyWheat = false, bool skipWheat = false)
    {
        // Four layouts, each turned four ways, so no two neighbors look alike.
        var layouts = new MultiMesh[4]; var side = (int)MathF.Sqrt(each);
        for (var l = 0; l < 4; l++)
        {
            layouts[l] = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = side * side };
            for (var i = 0; i < side * side; i++)
            {
                var at = new Vector2(i % side + _rng.Randf(), i / side + _rng.Randf()) / side * size - Vector2.One * size / 2;
                layouts[l].SetInstanceTransform(i, new Transform3D(new Basis(Vector3.Up, _rng.RandfRange(0, Mathf.Tau)).Scaled(new Vector3(1.1f, _rng.RandfRange(0.75f, 1.3f), 1.1f)), new Vector3(at.X, 0, at.Y)));
            }
        }
        var ring = new Ring(size, across, [], [], onlyWheat, skipWheat);
        for (var i = 0; i < across * across; i++)
        {
            var tile = new MultiMeshInstance3D { Multimesh = layouts[_rng.RandiRange(0, 3)], MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, RotationDegrees = new Vector3(0, 90 * _rng.RandiRange(0, 3), 0) };
            AddChild(tile); ring.Tiles.Add(tile); ring.Cells.Add(new Vector2I(int.MinValue, 0));
        }
        _rings.Add(ring);
    }

    public void Around(Vector3 eye)
    {
        foreach (var ring in _rings)
        {
            var here = new Vector2I(Mathf.RoundToInt(eye.X / ring.Size), Mathf.RoundToInt(eye.Z / ring.Size)); var half = ring.Across / 2;
            for (var i = 0; i < ring.Tiles.Count; i++)
            {
                int gx = i % ring.Across, gz = i / ring.Across;
                var cell = new Vector2I(here.X - half + Mathf.PosMod(gx - (here.X - half), ring.Across), here.Y - half + Mathf.PosMod(gz - (here.Y - half), ring.Across));
                if (ring.Cells[i] == cell) continue;
                ring.Cells[i] = cell; Move(ring, ring.Tiles[i], new Vector2(cell.X, cell.Y) * ring.Size);
            }
        }
    }

    private void Move(Ring ring, MultiMeshInstance3D tile, Vector2 at)
    {
        var wheat = Land.InField(at, Soulbound.World.Patch.Crop.Wheat); var reach = ring.Size * 0.72f;
        tile.Visible = (!ring.OnlyWheat || wheat > -reach) && (!ring.SkipWheat || wheat < reach);
        tile.Visible &= Land.Holds(at.X - ring.Size, at.Y - ring.Size) && Land.Holds(at.X + ring.Size, at.Y + ring.Size);   // it grows from the patch's own maps
        if (!tile.Visible) return;
        float low = float.MaxValue, high = float.MinValue;
        for (var i = 0; i < 9; i++) { var h = _land.Height(at.X + (i % 3 - 1) * ring.Size / 2, at.Y + (i / 3 - 1) * ring.Size / 2); low = Math.Min(low, h); high = Math.Max(high, h); }
        tile.Position = new Vector3(at.X, 0, at.Y);
        tile.CustomAabb = new Aabb(-ring.Size / 2 - 1, low - 3, -ring.Size / 2 - 1, ring.Size + 2, high - low + 7, ring.Size + 2);
    }
}
