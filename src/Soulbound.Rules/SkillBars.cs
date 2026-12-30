namespace Soulbound.Rules;

/// <summary>The four bars a life can lay out (Presentation tab), and which of its skills the player has looked at. The bar in use is <see cref="LifeState.BarOrder"/>.</summary>
public sealed class SavedBars
{
    public const int Most = 4;
    /// <summary>Which one is in use, from 0.</summary>
    public int Now { get; internal set; }
    /// <summary>What stands on each. The one in use is written down when the player leaves it.</summary>
    internal List<string>[] Laid { get; } = [[], [], [], []];
    /// <summary>The skills that were looked at on the Skills page. The others carry a dot there.</summary>
    public HashSet<string> Looked { get; } = [];

    /// <summary>A skill has become another. That one takes its places, if it is pressed at all.</summary>
    internal void Becomes(string from, string to, bool pressed)
    {
        foreach (var bar in Laid) if (bar.IndexOf(from) is >= 0 and var at) { bar.Remove(to); at = bar.IndexOf(from); if (pressed) bar[at] = to; else bar.RemoveAt(at); }
    }
}

/// <summary>The six tabs of the Skills page.</summary>
public enum SkillGroup : byte { Fight, Magic, Body, Senses, People, Crafts }

/// <summary>The skills whose tab their kind doesn't tell.</summary>
public sealed class SkillTabs
{
    public string[] Magic { get; set; } = [];
    public string[] Body { get; set; } = [];
    public string[] Senses { get; set; } = [];
    public string[] People { get; set; } = [];
    public string[] Crafts { get; set; } = [];

    internal IEnumerable<(string Id, SkillGroup Tab)> All => [.. Magic.Select(i => (i, SkillGroup.Magic)), .. Body.Select(i => (i, SkillGroup.Body)), .. Senses.Select(i => (i, SkillGroup.Senses)), .. People.Select(i => (i, SkillGroup.People)), .. Crafts.Select(i => (i, SkillGroup.Crafts))];
    private Dictionary<string, SkillGroup>? _byId;

    /// <summary>Where a skill stands. What a race alone has belongs to its body, unless it is a spell.</summary>
    public SkillGroup Of(ContentSet c, string id)
    {
        if ((_byId ??= All.ToDictionary(x => x.Id, x => x.Tab)).TryGetValue(id, out var tab)) return tab;
        var skill = c.Skills.GetValueOrDefault(id); var general = c.GeneralSkills.ById.GetValueOrDefault(id); if (skill?.System == "magic" || general?.Weave is not null) return SkillGroup.Magic;
        return (general?.Kind ?? skill?.Category) switch { "craft" => SkillGroup.Crafts, "social" => SkillGroup.People, "sense" => SkillGroup.Senses, "resistance" or "transformation" => SkillGroup.Body, null => SkillGroup.Body, _ => SkillGroup.Fight };
    }
}

public sealed partial class LiveCombat
{
    /// <summary>Take another of the four bars. One that was never laid out begins as the one before it. Only in peace.</summary>
    public bool TakeBar(int bar)
    {
        if (!AtPeace || bar is < 0 or >= SavedBars.Most) return false; var bars = Life.Bars; if (bar == bars.Now) return true;
        bars.Laid[bars.Now] = [.. Usable.Take(SkillSlots)]; bars.Now = bar;
        if (bars.Laid[bar] is { Count: > 0 } next) { List<string> order = [.. next, .. Usable.Where(id => !IsCharge(id) && !IsPlace(id) && !next.Contains(id))]; Life.BarOrder.Clear(); Life.BarOrder.AddRange(order); }
        return true;
    }

    /// <summary>A skill this life has and the player hasn't looked at yet.</summary>
    public bool IsNew(string id) => Life.Skills.ContainsKey(id) && !Life.Bars.Looked.Contains(id);

    /// <summary>What the player wishes on the Skills page, or null if it is something else.</summary>
    private ItemUse? DoOnBar(Chore h)
    {
        switch (h.What)
        {
            case ChoreKind.Bar: return TakeBar(h.Place) ? ItemUse.Done : AtPeace ? ItemUse.NotHere : ItemUse.NotNow;
            case ChoreKind.Seen: var some = false; foreach (var id in h.Named) if (IsNew(id)) some |= Life.Bars.Looked.Add(id); return some ? ItemUse.Done : ItemUse.NotHere;
            default: return null;
        }
    }
}
