using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>
/// The world of a seed as the engine wants it: <see cref="SeedLand"/>, which a server uses too, in the engine's own places, and with its colors. <see cref="WideWorld"/> turns it into things you see and touch.
/// </summary>
public sealed class WideLand
{
    public WideLand(ContentSet content, ulong seed) { Shape = new SeedLand(content, seed); Life = new WorldLife(content, Earth); Errands = new ErrandGround(content, Earth, Life); Towns = [.. TownPlan.In(Earth).Select(p => new TownPlan(Earth, p))]; Shrines = [.. Towns.Select(t => Here(t.TheShrine.X, t.TheShrine.Z))]; }

    public SeedLand Shape { get; }
    public SeededWorld World => Shape.World;
    public WorldGround Earth => Shape.Earth;
    /// <summary>Whether a leyline runs this near to a place of the game.</summary>
    public bool OnLeyline(float x, float z, double near) { var (wx, wz) = There(x, z); return Earth.OnLeyline(wx, wz, near); }
    /// <summary>Who stands where, and what grows where.</summary>
    public WorldLife Life { get; }
    /// <summary>Where the people of the towns need something done.</summary>
    public ErrandGround Errands { get; }
    public float Sea => Shape.Sea;
    public ulong Seed => Shape.Seed;

    /// <summary>The towns of the seed. Dawnwick isn't among them.</summary>
    public IReadOnlyList<TownPlan> Towns { get; }
    /// <summary>Where their shrines stand.</summary>
    public IReadOnlyList<Vector2> Shrines { get; }

    public Vector2 Here(double x, double z) => Shape.Here(x, z).Seen();
    public (double X, double Z) There(float x, float z) => Shape.There(x, z);
    public float Up(double height) => Shape.Up(height);
    public float Ground(Vector2 p) => Shape.Ground(p.Plain());
    public float Height(float x, float z) => Shape.Height(x, z);
    public float? Water(float x, float z) => Shape.Water(x, z);
    public bool IsDeep(Vector3 p) => Shape.IsDeep(p.Z);
    public float? Roof(float x, float z) => Shape.Roof(x, z);
    public Vector3 Inside(Vector3 p) => Shape.Inside(p.Plain()).Seen();

    /// <summary>Colors of the lands, until their looks are designed.</summary>
    private static readonly Dictionary<string, Color> Colors = new Dictionary<string, string>
    {
        ["sunfields"] = "9fb04a", ["verdant_deep"] = "4d8f45", ["saltmarch"] = "a3a878", ["spire_peaks"] = "a7a59c", ["gloamfen"] = "5f7458", ["hollow_barrows"] = "82805f", ["frostreach"] = "e4edf2", ["shardwastes"] = "dcbc85", ["ashlands"] = "6d5a55", ["riftlands"] = "76688a", ["stormcrown"] = "8492a0", ["underdeep"] = "7d7788", [LandSet.Wellspring] = "b9dcc0",
    }.ToDictionary(p => p.Key, p => new Color(p.Value).SrgbToLinear());
    private static readonly Color Rock = new Color("4c4759").SrgbToLinear(), Path = new Color("dcb980").SrgbToLinear(), Sand = new Color("e2d3a0").SrgbToLinear(), Bed = new Color("8a7f66").SrgbToLinear(), Snow = new Color("f2f6fa").SrgbToLinear();

    /// <summary>The color of the ground. Alpha is how much of the patch's own meadow shows.</summary>
    public Color Paint(Vector2 p, float height, float cell)
    {
        var (x, z) = There(p.X, p.Y); var land = Earth.LandAt(x, z); var c = Colors[land]; var above = height - Sea; c.A = land == "sunfields" ? 1 : 0;
        void Over(Color what, float share) { share = Math.Clamp(share, 0, 1); var a = c.A * (1 - share); c = c.Lerp(what, share); c.A = a; }
        if (Earth.IsDeep(z)) Over(Rock, Mathf.SmoothStep(34, 60, above)); else if (land is not ("ashlands" or "shardwastes")) Over(Snow, Mathf.SmoothStep(250, 300, above)); Over(Sand, 1 - Mathf.SmoothStep(1.2f, 3.2f, above)); Over(Bed, 1 - Mathf.SmoothStep(-2.5f, -.5f, above));
        if (cell > 8) return c;
        if (Earth.RiverGap(x, z) is { } river) Over(Bed, 1 - Mathf.SmoothStep(0, 2.5f, (float)river)); if (Earth.WayGap(x, z) is { } way) Over(Path, 1 - Mathf.SmoothStep(1.6f, 3.2f + cell / 4, (float)way));
        return c;
    }
}
