namespace Soulbound.Rules;

public sealed class TitleRule
{
    public int? SoloLevelsAbove { get; set; }   // defeat a foe this many levels above you, alone
    public int? Kinds { get; set; }             // defeat this many kinds of creature with Tag
    public string? Tag { get; set; }
}

/// <summary>More damage against "higher_level" foes, or against creatures with a tag.</summary>
public sealed class TitleBonus { public string Against { get; set; } = ""; }

public sealed class TitleDef
{
    public string Id { get; set; } = "";
    public int Number { get; set; }
    /// <summary>A mark of shame: no bonus, and it can't be hidden.</summary>
    public bool Negative { get; set; }
    /// <summary>Null when it needs a system the game doesn't have yet.</summary>
    public TitleRule? EarnedBy { get; set; }
    public TitleBonus? Bonus { get; set; }
}

/// <summary>Titles mark what a life has done (Oaths, Quests, and Titles tab). A life can own many and shows one, and only that one's bonus counts.</summary>
public static class Titles
{
    /// <summary>The title everyone sees: a negative one while it lasts, otherwise the one the player picked.</summary>
    public static string? Shown(LifeState l)
    {
        foreach (var id in l.Titles) if (l.Content.Titles.TryGetValue(id, out var t) && t.Negative) return id;
        return l.ChosenTitle;
    }

    /// <summary>Pick the title to show. Not while a negative one is forced on display.</summary>
    public static bool Show(LifeState l, string id)
    {
        if (!l.Titles.Contains(id) || Shown(l) is { } shown && l.Content.Titles[shown].Negative) return false;
        l.ChosenTitle = id; return true;
    }

    /// <summary>Give a life a title it has earned. The first one is shown at once. Returns false if it had already earned it.</summary>
    public static bool Earn(LifeState l, string id)
    {
        if (l.TitlesEarned.Contains(id)) return false;
        l.TitlesEarned.Add(id); if (l.Titles.Contains(id)) return true;   // carried here by an imprint, and now earned as well
        l.Titles.Add(id); if (!l.Content.Titles[id].Negative) l.ChosenTitle ??= id;
        return true;
    }

    /// <summary>After a fight fought alone: every title it earned.</summary>
    /// <param name="levelBefore">The life level the fight was fought at.</param>
    public static List<string> AfterFight(LifeState l, IEnumerable<Foe> defeated, int levelBefore)
    {
        var highest = defeated.Select(f => f.Level).DefaultIfEmpty(0).Max(); var earned = new List<string>();
        foreach (var t in l.Content.Titles.Values.OrderBy(t => t.Number))
        {
            var met = t.EarnedBy switch
            {
                { SoloLevelsAbove: { } above } => highest >= levelBefore + above,
                { Kinds: { } kinds, Tag: { } tag } => (l.DistinctItems("species")?.Count(id => l.Content.Creatures.TryGetValue(id, out var c) && c.Tags.Contains(tag)) ?? 0) >= kinds,
                _ => false,
            };
            if (met && Earn(l, t.Id)) earned.Add(t.Id);
        }
        return earned;
    }

    /// <summary>What the title on show does to a blow against this foe.</summary>
    public static double DamageMultiplier(LifeState l, Foe foe)
    {
        if (Shown(l) is not { } id || l.Content.Titles[id].Bonus is not { } bonus) return 1;
        return (bonus.Against == "higher_level" ? foe.Level > l.LifeLevel : foe.Def.Tags.Contains(bonus.Against)) ? 1 + l.Content.Config.Spec.PowerBudgets.PassiveBonusCap["title"] : 1;
    }
}
