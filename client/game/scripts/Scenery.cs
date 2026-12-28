using Godot;

namespace Soulbound.Game;

/// <summary>What the materials of the region's trees and buildings look like. Building materials are named "t_..." in the models.</summary>
public static class Scenery
{
    private static readonly NoiseTexture2D Noise = new() { Width = 512, Height = 512, Seamless = true, GenerateMipmaps = true, Normalize = true, Noise = new FastNoiseLite { Seed = 4, Frequency = 0.012f, FractalOctaves = 4 } };
    /// <summary>The one soft noise picture everything painted shares.</summary>
    public static Texture2D Paint => Noise;

    public static Material? Make(string name, Color color)
    {
        if (name == "leaf_poplar") return Look.Of("leaves", ("base_color", new Color("8fb93f")), ("light_color", new Color("d8dc62")), ("deep_color", new Color("3f8050")), ("sway", 0.07f));
        if (name.EndsWith("_far")) return Look.Of("toon", ("base_color", color), ("shade_color", new Color("b4a9dc")), ("rim", 0f));
        if (!name.StartsWith("t_")) return null;
        var kind = name[2..];
        var (pattern, shade, strength, glow) = kind switch
        {
            "roof" or "roof_blue" => (1, "a98fc4", 1f, 0f),
            "stone" or "stone_pale" => (2, "a8a4d6", 1f, 0f),
            "plank" or "door" => (3, "a48fc0", 1f, 0f),
            "roof_straw" or "hay" => (4, "b894a8", 1f, 0f),
            "window" => (5, "b0b4e0", 0f, 1.5f),
            "lamp" => (0, "ffe9c0", 0f, 2.2f),
            "timber" or "iron" => (0, "a08fc0", 0.6f, 0f),
            "plaster" or "plaster_warm" => (0, "b3a8dc", 0.55f, 0f),
            "trim_gold" => (0, "b8829a", 0.4f, 0f),
            "water" => (0, "b8d4f0", 0f, 0f),
            _ => (0, "b0a0d0", 0.7f, 0f),
        };
        // What it is made of, which only shows in the town square.
        var matter = kind switch { "stone" or "stone_pale" => 1, "plank" or "door" or "timber" => 2, "iron" or "trim_gold" => 4, "plaster" or "plaster_warm" => 5, "leaf" => 6, _ when kind.StartsWith("shutter") => 2, _ when kind.StartsWith("cloth") => 3, _ => 0 };
        var m = Look.Of("painted", ("base_color", color), ("pattern", pattern), ("matter", matter), ("shade_color", new Color(shade)), ("strength", strength), ("glow", glow), ("noise_map", Paint));
        if (kind is not ("window" or "water" or "leaf" or "petal" or "petal_gold" or "fruit" or "lamp" or "hay")) m.NextPass = Look.Of("outline", ("ink", color.Darkened(0.66f).Lerp(new Color("2a1626"), 0.35f)), ("width", 0.0016f));
        return m;
    }
}
