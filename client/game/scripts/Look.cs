using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Soulbound.Game;

/// <summary>Gives the models their anime look. The model files only name their materials; what each name means is decided here.</summary>
public static class Look
{
    private static readonly Dictionary<string, Material> Made = new();
    private static readonly Dictionary<string, Shader> Shaders = new();

    public static Shader Shader(string name) => Shaders.TryGetValue(name, out var s) ? s : Shaders[name] = GD.Load<Shader>($"res://shaders/{name}.gdshader");

    public static ShaderMaterial Of(string shader, params (string Name, Variant Value)[] values)
    {
        var m = new ShaderMaterial { Shader = Shader(shader) };
        foreach (var (name, value) in values) m.SetShaderParameter(name, value);
        return m;
    }

    /// <summary>Swap every named material under a model for its look. Returns the parts, so a hit can flash them.</summary>
    /// <param name="rename">Another name for a material on this model, where the file's own would say the wrong thing.</param>
    public static List<MeshInstance3D> Dress(Node model, Func<string, string>? rename = null)
    {
        var parts = new List<MeshInstance3D>();
        foreach (var node in model.FindChildren("*", "MeshInstance3D", true, false))
        {
            var part = (MeshInstance3D)node; parts.Add(part);
            for (var i = 0; i < part.Mesh.GetSurfaceCount(); i++)
                if (part.Mesh.SurfaceGetMaterial(i) is BaseMaterial3D m) part.SetSurfaceOverrideMaterial(i, For(rename is null ? m.ResourceName : rename(m.ResourceName), m.AlbedoColor, m.AlbedoTexture));
        }
        return parts;
    }

    private static readonly string[] OfItsOwn = ["toon_alive", "figure", "figure_eye", "figure_outline", "face", "jelly", "wisp", "crystal"];
    /// <summary>How many parts have a setting of their own, such as the flash. The engine has room for 4,096 and draws the rest wrongly. The second number adds those that wear the still toon look. For the tests.</summary>
    internal static (int Own, int Still) Counted(Node root)
    {
        var shaders = Array.ConvertAll(OfItsOwn, Shader); bool Wears(Material? m, Predicate<Shader> what) { for (; m is not null; m = m.NextPass) if (m is ShaderMaterial s && what(s.Shader)) return true; return false; }
        int own = 0, still = 0; foreach (var node in root.FindChildren("*", "GeometryInstance3D", true, false).Cast<GeometryInstance3D>())
        {
            var mesh = (node as MeshInstance3D)?.Mesh ?? (node as MultiMeshInstance3D)?.Multimesh?.Mesh ?? (node as GpuParticles3D)?.DrawPass1; var all = new List<Material?> { node.MaterialOverride }; for (var i = 0; node.MaterialOverride is null && mesh is not null && i < mesh.GetSurfaceCount(); i++) all.Add((node as MeshInstance3D)?.GetSurfaceOverrideMaterial(i) ?? mesh.SurfaceGetMaterial(i));
            if (all.Exists(m => Wears(m, s => Array.IndexOf(shaders, s) >= 0))) own++; else if (all.Exists(m => Wears(m, s => s == Shader("toon")))) still++;
        }
        return (own, still);
    }

    private static readonly Dictionary<Material, Material> Living = new();

    /// <summary>The same look for a part of a body, which lights up when a blow lands. Only bodies get it, because the engine has room for about 4,000 such parts.</summary>
    public static Material Alive(Material look)
    {
        if (look is not ShaderMaterial still || still.Shader != Shader("toon")) return look;
        if (!Living.TryGetValue(look, out var alive)) { var made = (ShaderMaterial)still.Duplicate(); made.Shader = Shader("toon_alive"); Living[look] = alive = made; } return alive;
    }

    /// <summary>Give every part of a body the look that can flash.</summary>
    public static void Quicken(IEnumerable<MeshInstance3D> parts) { foreach (var part in parts) for (var i = 0; i < part.GetSurfaceOverrideMaterialCount(); i++) if (part.GetSurfaceOverrideMaterial(i) is { } look) part.SetSurfaceOverrideMaterial(i, Alive(look)); }

    public static Material For(string name, Color color, Texture2D? picture = null)
    {
        if (!Made.TryGetValue(name, out var m)) Made[name] = m = picture is null ? Make(name, color) : Painted(name, picture);
        return m;
    }

    /// <summary>A person's painted parts, by the names art/human.py gives them. Whatever stands before the first "_" is the race, so "elf_face" is painted like "human_face".</summary>
    private static ShaderMaterial Painted(string name, Texture2D picture)
    {
        // Shade takes up the hair's own color: red hair turns to wine, silver hair to a pale violet.
        var hairShade = new Color(name[..Math.Max(name.IndexOf('_'), 0)] switch { "elf" => "bdb4da", "beastfolk" => "a8a2c6", "dwarf" => "b0808c", "goblin" => "9c7f9a", _ => "b8749a" });
        name = name[(name.IndexOf('_') + 1)..];
        // A sculpted person says it in the name instead: "hair_b59aa6".
        if (name.StartsWith("hair_") && Color.HtmlIsValid(name[5..])) hairShade = new Color(name[5..]);
        // The order the parts of an eye are painted in, each a step closer to the camera than the one before.
        var layer = name switch { "eye_white" => 1, "eye_iris" => 2, "eye_shine" => 3, "eye_line" => 4, "mouth" => 4, "brow" => 5, _ => 0 };
        if (layer > 0) { var eye = Of("figure_eye", ("picture", picture), ("lift", layer * 0.0006f)); eye.RenderPriority = layer; return eye; }
        var m = name switch
        {
            "face" => Of("figure", ("shade_color", new Color("f4d3d6")), ("edge", -0.25f), ("softness", 0.05f), ("shadow_reach", 0f), ("rim", 0f), ("edge_light", 0f)),
            _ when name.StartsWith("skin") => Of("figure", ("edge_light", 0.45f), ("shade_color", new Color("f4d3d6")), ("edge", -0.05f), ("softness", 0.05f), ("shadow_reach", 0.35f), ("rim", 0.12f)),
            _ when name.StartsWith("hair") => Of("figure", ("shade_color", hairShade), ("rim", 0.30f), ("edge_light", 0.55f), ("lift", name.EndsWith("streak") ? 0.01f : 0f)),
            _ => Of("figure", ("shade_color", new Color("b3a9d2")), ("rim", 0.8f), ("lift", 0.022f), ("shadow_reach", name == "coat" ? 0f : 0.35f), ("sheen", name is "boots" or "cuffs" ? 0.10f : 0f)),
        };
        m.SetShaderParameter("picture", picture);
        m.NextPass = Of("figure_outline", ("picture", picture), ("width", name == "face" ? 0.0010f : 0.0013f));
        return m;
    }

    /// <summary>One flat color, for figures that stand in for a model still to come.</summary>
    public static Material Plain(Color color) => For($"plain_{color.ToHtml(false)}", color);

    private static Material Make(string name, Color color)
    {
        if (name.StartsWith("wisp_")) return Of("wisp", ("base_color", color), ("core", name is "wisp_core" or "wisp_eye" or "wisp_halo" ? 1f : 0f));
        if (name == "slime_body") return Of("jelly", ("base_color", color));
        if (name is "slime_eye" or "slime_iris" or "slime_shine" or "slime_line") return Of("face", ("base_color", color), ("lift", 0.001f));
        // Flat face shapes, each a step closer to the camera than the one it lies on.
        var lift = name switch { "eye_white" => 0.002f, "face_fold" => 0.002f, "eye_iris" => 0.003f, "eye_pupil" => 0.004f, "eye_shine" => 0.005f, "face_line" => 0.006f, "face_brow" => 0.006f, _ => 0f };
        if (lift > 0) return Of("face", ("base_color", color), ("lift", lift));
        if (name == "leaf_green") return Of("leaves", ("base_color", new Color("6fae45")), ("light_color", new Color("b9d95a")), ("deep_color", new Color("2f7355")));
        if (name == "leaf_gold") return Of("leaves", ("base_color", new Color("f0a93a")), ("light_color", new Color("ffd968")), ("deep_color", new Color("b8603a")));

        if (Scenery.Make(name, color) is { } built) return built;

        var cool = new Color("b4a9dc");   // most things turn violet in shade
        var m = name switch
        {
            "skin" => Of("toon", ("shade_color", new Color("f4d3d6")), ("edge", -0.05f), ("softness", 0.05f), ("shadow_reach", 0.35f), ("rim", 0.12f)),
            "cloth_black" or "leather_black" => Of("toon", ("shade_color", new Color("a39cc8")), ("rim", 0.9f)),
            "metal_gold" or "shrine_gold" => Of("toon", ("shade_color", new Color("c08a7a")), ("shine", 1.1f), ("shine_size", 0.10f)),
            "metal_steel" or "metal_silver" => Of("toon", ("shade_color", new Color("8e9fd0")), ("shine", 0.9f), ("shine_size", 0.14f)),
            "leather" => Of("toon", ("shade_color", new Color("a981a8")), ("shine", 0.18f), ("shine_size", 0.07f)),
            "stone_pale" => Of("toon", ("shade_color", new Color("a9a6d6")), ("rim", 0f)),
            "boar_hide" or "boar_mane" or "boar_belly" => Of("toon", ("shade_color", new Color("b99fc4")), ("softness", 0.05f)),
            "soul_light" => Of("toon", ("shade_color", new Color("c8e8ff")), ("glow", 1.5f), ("rim", 1.0f)),
            "slime_core" => Of("toon", ("shade_color", Colors.White), ("glow", 3.0f), ("rim", 0f)),
            "slime_bubble" => Of("toon", ("shade_color", new Color("c8f0ff")), ("glow", 0.35f), ("rim", 0f)),
            "boar_eye" or "mimic_eye" => Of("toon", ("shade_color", Colors.White), ("glow", 0.9f)),
            "aether_light" or "aether_core" => Of("crystal"),
            "mimic_tongue" or "mimic_gum" => Of("toon", ("shade_color", new Color("b070a0")), ("shine", 0.5f), ("shine_size", 0.05f)),
            "boar_snout" => Of("toon", ("shade_color", new Color("c08aa0")), ("shine", 0.25f), ("shine_size", 0.05f)),
            _ => Of("toon", ("shade_color", cool)),
        };
        m.SetShaderParameter("base_color", color); m.SetShaderParameter("noise_map", Scenery.Paint);
        m.SetShaderParameter("matter", name.StartsWith("stone") ? 1 : name.StartsWith("metal") || name == "shrine_gold" ? 4 : 0);   // only shows in the town square
        if (name is not ("soul_light" or "boar_eye" or "mimic_eye" or "aether_light" or "aether_core" or "slime_core" or "slime_bubble"))
        {
            var ink = color.Darkened(0.68f).Lerp(new Color("2a1626"), 0.35f);
            var big = name.StartsWith("stone") || name.StartsWith("bark") || name.StartsWith("shrine");
            m.NextPass = Of("outline", ("ink", ink), ("width", big ? 0.0022f : 0.0013f));
        }
        return m;
    }
}
