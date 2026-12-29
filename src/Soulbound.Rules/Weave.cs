namespace Soulbound.Rules;

/// <summary>Motes of one aspect in a weave's core, all at the same energy.</summary>
public sealed class WeavePart { public string Aspect { get; set; } = ""; public int Count { get; set; } public int Energy { get; set; } }

/// <summary>Motes added for something extra, such as a push.</summary>
public sealed class WeaveModifier { public string Kind { get; set; } = ""; public int Motes { get; set; } }

/// <summary>A spell's recipe (Magic tab, "Spells as weaves"): a core, a shape and modifiers. Its price, power and stability follow from the motes in it.</summary>
public sealed class Weave
{
    public List<WeavePart> Core { get; set; } = [];
    public string Shape { get; set; } = "";
    public List<WeaveModifier> Modifiers { get; set; } = [];
    /// <summary>How much of the core's power burns on after the hit, instead of landing with it.</summary>
    public double Burn { get; set; }

    /// <summary>The motes each shape needs to hold it.</summary>
    public static readonly IReadOnlyDictionary<string, (string Aspect, int Count)[]> Anchors = new Dictionary<string, (string, int)[]>
    {
        ["bolt"] = [("wind", 1)], ["lance"] = [("wind", 2)], ["cone"] = [("wind", 2)], ["burst"] = [("fire", 1)], ["field"] = [("earth", 2)],
        ["ward"] = [("earth", 3)], ["aura"] = [("life", 1)], ["self"] = [("life", 1)], ["imbue"] = [("earth", 1)], ["construct"] = [("earth", 2), ("life", 1)],
    };

    /// <summary>How many bonds a mote of each aspect can form. Null takes any number, so it is never left wanting.</summary>
    public static readonly IReadOnlyDictionary<string, int> Valence = new Dictionary<string, int>
    { ["fire"] = 2, ["water"] = 2, ["earth"] = 4, ["wind"] = 1, ["light"] = 3, ["dark"] = 3, ["life"] = 3, ["null"] = 0 };

    private static readonly (string, string)[] Opposites = [("fire", "water"), ("earth", "wind"), ("light", "dark"), ("life", "null")];
    /// <summary>The aspect that opposes one, or null if it isn't an aspect.</summary>
    public static string? OppositeOf(string aspect) { foreach (var (a, b) in Opposites) { if (a == aspect) return b; if (b == aspect) return a; } return null; }

    /// <summary>Every mote in the weave: core, anchors and modifiers.</summary>
    public int Cost => Core.Sum(p => p.Count) + Anchors[Shape].Sum(a => a.Count) + Modifiers.Sum(m => m.Motes);
    /// <summary>The energy of the core's motes together.</summary>
    public double Power => Core.Sum(p => p.Count * p.Energy);

    /// <summary>
    /// Whether the weave holds together completely: no opposed pair, no mote above energy 3, and in the core no bond left open.
    /// The spec doesn't say how much each fault takes away, so this only answers yes or no. An anchor holds the shape and asks for no bonds of its own, as in the spec's Searing Lance.
    /// </summary>
    public bool Stable
    {
        get
        {
            var aspects = Core.Select(p => p.Aspect).ToHashSet(); var motes = Core.Sum(p => p.Count);
            if (Opposites.Any(o => aspects.Contains(o.Item1) && aspects.Contains(o.Item2)) || Core.Any(p => p.Energy > 3)) return false;
            return Core.All(p => Valence[p.Aspect] <= motes - 1);   // a mote bonds at most once with each of the others
        }
    }
}
