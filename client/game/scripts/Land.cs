using System;
using System.Collections.Generic;
using Godot;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>
/// The shape of the Sunfields as the engine wants it. The land itself is <see cref="Patch"/>, which a server uses too; this only turns its places into the engine's own kind. <see cref="World"/> turns them into things you see and touch.
/// </summary>
public sealed class Land
{
    public const float Cell = Patch.Cell, Half = Patch.Half, PlayRadius = Patch.PlayRadius;
    public const int Side = Patch.Side, MaskSide = Patch.MaskSide;
    public const float TownRadius = Patch.TownRadius, RiverWidth = Patch.RiverWidth;
    public static readonly Vector2 Middle = Patch.Middle.Seen(), Town = Patch.Town.Seen(), Bridge = Patch.Bridge.Seen(), Ruins = Patch.Ruins.Seen(), Farm = Patch.Farm.Seen(), EastFarm = Patch.EastFarm.Seen(), Mill = Patch.Mill.Seen(), Mill2 = Patch.Mill2.Seen(), Mill3 = Patch.Mill3.Seen();
    /// <summary>The middle of the one deep stretch of the river.</summary>
    public static readonly Vector2 Deep = Patch.Deep.Seen();

    /// <summary>A piece of worked ground: a middle, half sizes and a turn.</summary>
    public readonly record struct Field(Vector2 At, Vector2 Size, float Turn, Patch.Crop Crop)
    {
        public Vector2 Out(float x, float y) => At + new Vector2(x, y).Rotated(Turn);
    }

    public static readonly Field[] Fields = Array.ConvertAll(Patch.Fields, f => new Field(f.At.Seen(), f.Size.Seen(), f.Turn, f.Crop));
    public static readonly Vector2[][] Roads = Array.ConvertAll(Patch.Roads, r => Array.ConvertAll(r, p => p.Seen()));

    public Patch Shape { get; }
    /// <summary>The river as evenly spaced points on a smooth curve.</summary>
    public IReadOnlyList<Vector2> River { get; }
    public byte[] Mask => Shape.Mask;
    public float[] Heights => Shape.Heights;

    /// <summary>The world of a seed around this patch, or null for the patch alone, with hills around it.</summary>
    public WideLand? Wide { get; }

    public Land(WideLand? wide = null) { Wide = wide; Shape = new Patch(wide?.Shape); River = Shape.River.ConvertAll(p => p.Seen()); }

    public float Height(float x, float z) => Shape.Height(x, z);
    public static bool Holds(float x, float z) => Patch.Holds(x, z);
    public float RoadGap(Vector2 p) => Shape.RoadGap(p.Plain());
    public (float Gap, float Level) NearRiver(Vector2 p) => Shape.NearRiver(p.Plain());
    public float Level(float share) => Shape.Level(share);
    public static float InField(Vector2 p, Patch.Crop? only = null) => Patch.InField(p.Plain(), only);
    public static float Noise(Vector2 p, int layers) => Patch.Noise(p.Plain(), layers);
}
