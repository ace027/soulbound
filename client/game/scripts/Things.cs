using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>How things are named and told about, on every page and in every notice.</summary>
internal static class Things
{
    private static string Say(ContentSet c, string key, params object[] with) => Ui.Word(c, $"item.{key}", with);
    private static string Whole(double v) => v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
    private static string Round(double v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>"Iron Sword", or "Oak Wand of Flame".</summary>
    public static string Name(ContentSet c, Gear g)
    {
        var name = Say(c, "name", c.Name("material", g.Material), c.Name("gear", g.Kind)); return g.Aspect is null ? name : Say(c, "focus", name, c.Name("aspect", g.Aspect));
    }
    public static string Full(ContentSet c, Gear g) => Say(c, "quality", c.Name("quality", g.Quality), Name(c, g));
    public static string Name(ContentSet c, string material, int count) => count == 1 ? c.Name("material", material) : Say(c, "count", c.Name("material", material), count);
    /// <summary>The line under the name: how good it is and how whole.</summary>
    public static string State(ContentSet c, Gear g) => (g.Broken ? Say(c, "broken", c.Name("quality", g.Quality)) : $"{c.Name("quality", g.Quality)}  ·  {Whole(c, g)}") + (g.In?.Weave is { } w ? $"  ·  {Charges(c, w)}" : "");
    /// <summary>A spell in an item, and how often it can still be used.</summary>
    public static string Charges(ContentSet c, SetWeave w) => Say(c, "charges", c.Name("skill", w.Skill), Math.Floor(w.Charges + 1e-9), w.Most);
    private static string Whole(ContentSet c, Gear g) => Say(c, "condition", $"{Math.Max(1, Math.Round(g.Condition * 100)):0}");

    /// <summary>What a piece does in words, and then in numbers.</summary>
    public static (string What, string Facts) Tell(LifeState life, Gear g)
    {
        var c = life.Content; var def = c.Gear[g.Kind]; var by = c.Config.Spec.Items.Quality[g.Quality] * Outfit.Better(life, g); List<string> facts = [], more = [];
        if (def.Slot == "weapon") { facts.Add(Say(c, "strikes", Round(def.Power * (g.Broken ? c.Config.Spec.Items.BrokenWeaponDamage : by)), Round(def.Seconds))); facts.Add(Say(c, "damage", Round(g.Broken ? c.Config.Spec.Items.BrokenWeaponDamage : by))); } else facts.Add(Say(c, "armor", Round(g.Broken ? 0 : def.Armor * by)));
        facts.Add(g.Broken ? Say(c, def.Slot == "weapon" ? "is_broken" : "is_broken_armor") : Whole(c, g)); facts.Add(Say(c, "weight", Round(Outfit.Weight(c, g))));
        if (def.Focus && by > 1) more.Add(Say(c, "focus_strong", Round(by)));
        if (life.Race.MetalDrains && def.MetalDrain > 0 && c.Materials[g.Material].Kind == "metal") more.Add(Say(c, "elf", Round(def.MetalDrain)));
        if (c.Strings.TryGetValue($"material.{g.Material}.now", out var made)) more.Add(made);
        if (def.Fizzle > 0) more.Add(Say(c, "strikes_back", $"{(1 - c.Magic.GoingWrong.Fizzle) * 100:0}"));
        if (g.In?.Weave is { } set) more.Add(Say(c, "weave", c.Name("skill", set.Skill), Math.Floor(set.Charges + 1e-9), set.Most));
        if (g.In?.Runes is { Count: > 0 } runes) more.Add(Say(c, g.Broken ? "runes_asleep" : "runes", string.Join(", ", runes.Select(id => $"{c.Name("rune", id)} ({c.Strings[$"rune.{id}.now"]})"))));
        if (c.Imbuing.Runes.Slots[g.Quality] - (g.In?.Runes.Count ?? 0) is > 0 and var free && !def.Natural) more.Add(Say(c, free == 1 ? "place" : "places", free));
        if (g.Starting) more.Add(Say(c, "starting"));
        return (string.Join(" ", new[] { c.Strings[$"gear.{g.Kind}.now"] }.Concat(more)), string.Join("   ·   ", facts));
    }

    public static (string What, string Facts) Tell(ContentSet c, string material)
    {
        var m = c.Materials[material]; string Of(string id, UseDef? u) => string.Format(c.Strings.GetValueOrDefault($"material.{id}.now", ""), Round(100 * (u?.Health + u?.Motes ?? 0)), Round(u?.Over ?? 0), Round(c.Config.Spec.Healing.PotionWaitSeconds), Whole(100 * (u?.Strength ?? 0)), Whole(u?.Lasts ?? 0), Round(u?.Meters ?? 0), Whole(u?.Strength ?? 0), Whole((u?.Days ?? 0) * c.Config.Spec.Time.InGameDayRealMinutes), Round(u?.Power ?? 0), Round(c.Config.Spec.Status.Effects["bind"].Seconds), c.Config.Spec.Traps.AtOnce, Round(c.Config.Spec.Traps.LaySeconds));
        return (m.Mixed is { } two ? Both(Of(two.One, m.Use), Of(two.Other, m.Use!.Also)) : Of(material, m.Use), $"{c.Name("grade", m.Grade)}   ·   {Say(c, "weight", Round(Outfit.Weight(c, m)))}");
    }

    /// <summary>What two potions as one do. The last sentence, on the wait that follows, is the same for both and is said once.</summary>
    private static string Both(string one, string other) { var last = one.LastIndexOf(". ", StringComparison.Ordinal); return last > 0 && other.EndsWith(one[last..], StringComparison.Ordinal) ? $"{one[..(last + 1)]} {other}" : $"{one} {other}"; }

    /// <summary>What Appraisal adds to a card. Null for what nobody buys.</summary>
    public static string? Worth(ContentSet c, Gear? g, string? material)
    {
        if (g is { } piece) return piece.Starting ? null : Say(c, "worth", Coin(Outfit.Price(c, piece)), Merchant.Pays(c, piece)); if (material is null || c.Materials[material] is not { Unsold: false } m) return null; return Say(c, "worth", Coin(Outfit.Price(c, m)), Merchant.Pays(c, m));
    }
    public static double Worth(ContentSet c, Find f) => f.Coin + f.Goods.Sum(g => c.Materials[g.Key].Unsold ? 0 : Outfit.Price(c, c.Materials[g.Key]) * g.Value) + f.Gear.Where(g => !g.Starting).Sum(g => Outfit.Price(c, g));
    public static string Coin(double worth) => Whole(worth);

    /// <summary>Everything in a find, one line for each.</summary>
    public static List<string> Lines(ContentSet c, Find f)
    {
        var lines = new List<string>(); if (f.Coin > 0) lines.Add(Ui.Word(c, "found.coin", f.Coin));
        foreach (var (id, n) in f.Goods) lines.Add(n == 1 ? Ui.Word(c, "found.item", c.Name("material", id)) : Ui.Word(c, "found.items", c.Name("material", id), n));
        lines.AddRange(f.Gear.Select(g => Ui.Word(c, "found.item", Full(c, g)))); return lines;
    }
    public static string Listed(ContentSet c, Find f) => string.Join(", ", f.Goods.Select(kv => Name(c, kv.Key, kv.Value)).Concat(f.Gear.Select(g => Full(c, g))));
}
