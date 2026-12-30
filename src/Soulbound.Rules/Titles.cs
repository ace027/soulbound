using System.Text.Json.Serialization;

namespace Soulbound.Rules;

/// <summary>What earns a title. One way each.</summary>
public sealed class TitleRule
{
    public int? SoloLevelsAbove { get; set; }   // defeat a foe this many levels above you, alone
    public int? Kinds { get; set; }             // defeat this many kinds of creature with Tag, or all that this world has
    public string? Tag { get; set; }
    public string? Boss { get; set; }           // fight in the fight that kills this one
    public string? Family { get; set; }         // with Kills: that many of this family, of any kind
    public int? Kills { get; set; }
    public int? HonoredBy { get; set; }         // be Honored by this many factions at once
    public string? By { get; set; }             // something another system tells, see TitleDeed
}

/// <summary>What other systems tell about a life that earns it a title: see <see cref="Titles.For"/>.</summary>
public static class TitleDeed
{
    /// <summary>The first soul to discover a generated skill; a soul's oath was kept to the end of the life, or broken on purpose; a faction pays for this life.</summary>
    public const string Discovery = "discovery", OathKept = "oath_kept", OathBroken = "oath_broken", Bounty = "bounty";
    public static readonly string[] All = [Discovery, OathKept, OathBroken, Bounty];
}

/// <summary>What a title gives while it is on show. How much is the same for all: the 5% that the power budgets give a title. At least one part is set.</summary>
public sealed class TitleBonus
{
    /// <summary>More damage against "higher_level" foes, a family such as "dragonkin", "calamity_dragonkin", or creatures with a tag.</summary>
    public string? Against { get; set; }
    /// <summary>Less damage from blows with this tag, or from "breath".</summary>
    public string? Resists { get; set; }
    /// <summary>More often a material from creatures with this tag.</summary>
    public string? Loot { get; set; }
    /// <summary>Faster in "water" or at "night".</summary>
    public string? Faster { get; set; }
    /// <summary>More Will from everything while outnumbered.</summary>
    public bool WillOutnumbered { get; set; }
    /// <summary>More of every gain in standing, with all factions.</summary>
    public bool Standing { get; set; }
    /// <summary>Hints toward a skill come that much earlier.</summary>
    public bool Hints { get; set; }
    /// <summary>An oath boosts by that much more. It is earned when a life ends, so only whoever carries the title over has something from it.</summary>
    public bool Oaths { get; set; }
    [JsonIgnore] public int Parts => new[] { Against is not null, Resists is not null, Loot is not null, Faster is not null, WillOutnumbered, Standing, Hints, Oaths }.Count(x => x);
}

public sealed class TitleDef
{
    public string Id { get; set; } = "";
    public int Number { get; set; }
    /// <summary>A mark of shame: no bonus, and it can't be hidden, inherited or counted for the soul.</summary>
    public bool Negative { get; set; }
    public TitleRule? EarnedBy { get; set; }
    public TitleBonus? Bonus { get; set; }
    /// <summary>The system that a title without a rule needs and the game doesn't have yet.</summary>
    public string? Waits { get; set; }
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

    /// <summary>Everything others can see: each negative title a life has, since none can be hidden, otherwise the one the player picked.</summary>
    public static IReadOnlyList<string> OnDisplay(LifeState l) => l.Titles.Where(id => l.Content.Titles.TryGetValue(id, out var t) && t.Negative).ToList() is { Count: > 0 } marks ? marks : l.ChosenTitle is { } picked ? [picked] : [];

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
            var done = t.EarnedBy switch
            {
                { SoloLevelsAbove: { } above } => highest >= levelBefore + above,
                { Kinds: { } kinds, Tag: { } tag } => (l.DistinctItems("species")?.Count(id => l.Content.Creatures.TryGetValue(id, out var c) && c.Tags.Contains(tag)) ?? 0) is > 0 and var met && (met >= kinds || met >= WorldDeeds.Needs(l, kinds, c => c.Tags.Contains(tag))),
                _ => false,
            };
            if (done && Earn(l, t.Id)) earned.Add(t.Id);
        }
        return earned;
    }

    /// <summary>After a fight, for everybody who fought in it and not only for whoever struck last: bosses, and families that ask for a number of kills. A foe that was let go is no kill.</summary>
    public static List<string> Fought(LifeState l, IReadOnlyCollection<Foe> killed)
    {
        foreach (var family in l.Content.Titles.Values.Select(t => t.EarnedBy?.Family).OfType<string>().Distinct()) if (killed.Count(f => f.Def.Family == family) is > 0 and var more) l.Bump(Slain(family), more);
        return EarnAll(l, r => r.Boss is { } boss && killed.Any(f => f.Def.Id == boss) || r is { Family: { } kin, Kills: { } many } && l.Counter(Slain(kin)) >= many);
    }
    /// <summary>The counter for kills of a whole family.</summary>
    public static string Slain(string family) => $"slain_{family}";

    /// <summary>A life from before kills of a family were counted. It still knows the kinds it has slain, and each of them fell at least once.</summary>
    internal static void Remember(LifeState l)
    {
        foreach (var family in l.Content.Titles.Values.Select(t => t.EarnedBy?.Family).OfType<string>().Distinct())
            if (l.DistinctItems("species")?.Count(id => l.Content.Creatures.TryGetValue(id, out var c) && c.Family == family) is > 0 and var kinds && l.Counter(Slain(family)) < kinds) l.Counters[Slain(family)] = kinds;
    }

    /// <summary>After a standing has changed.</summary>
    public static List<string> InStanding(LifeState l) =>
        EarnAll(l, r => r.HonoredBy is { } many && l.Standings.Values.Count(s => Reputation.TierAt(l.Content.Factions.Rules, s.Now) >= Tier.Honored) >= many);

    /// <summary>Another system has seen a <see cref="TitleDeed"/>.</summary>
    public static List<string> For(LifeState l, string deed) => EarnAll(l, r => r.By == deed);

    private static List<string> EarnAll(LifeState l, Func<TitleRule, bool> met) =>
        l.Content.Titles.Values.Where(t => t.EarnedBy is { } rule && met(rule)).OrderBy(t => t.Number).Select(t => t.Id).Where(id => Earn(l, id)).ToList();

    /// <summary>Bring the marks of shame up to date. The mark of an oathbreaker, also from a broken Peaceful Vow, stays for the life. The other ends with the last bounty. Returns whether anything changed.</summary>
    public static bool Marks(LifeState l)
    {
        var changed = l.Oathbreaker && For(l, TitleDeed.OathBroken).Count > 0; var hunted = l.Content.Factions.Factions.Any(f => Reputation.Bounty(l, f.Id) > 0);
        foreach (var t in l.Content.Titles.Values.Where(t => t is { Negative: true, EarnedBy.By: TitleDeed.Bounty }))
            if (hunted && !l.Titles.Contains(t.Id)) { l.Titles.Add(t.Id); changed = true; } else if (!hunted) changed |= l.Titles.Remove(t.Id);
        return changed;
    }

    // ---- what the title on show gives. Whoever connects one of these asks it where the number is worked out. -----------

    private static TitleBonus? Bonus(LifeState l) => Shown(l) is { } id ? l.Content.Titles[id].Bonus : null;
    /// <summary>How much every bonus is. <paramref name="soul"/>, here and below, is what the soul's skills say, or null for those of the soul that lives this life: Bloodline Memory makes the title that was carried over stronger.</summary>
    public static double Share(LifeState l, SoulSkills? soul = null) => l.Content.Config.Spec.PowerBudgets.PassiveBonusCap["title"] * ((soul ?? l.SoulSkills)?.TitleTimes(Shown(l)) ?? 1);
    private static double More(LifeState l, SoulSkills? soul, Func<TitleBonus, bool> applies) => Bonus(l) is { } b && applies(b) ? 1 + Share(l, soul) : 1;

    /// <summary>What the title on show does to a blow against this foe.</summary>
    public static double DamageMultiplier(LifeState l, Foe foe, SoulSkills? soul = null) => More(l, soul, b => b.Against switch
    {
        null => false, "higher_level" => foe.Level > l.LifeLevel, "calamity_dragonkin" => foe.Def is { Family: "dragonkin", Tier: "calamity" }, var kind => foe.Def.Family == kind || foe.Def.Tags.Contains(kind),
    });
    /// <summary>What is left of a blow with these tags. It counts as a resistance, so the cap on mitigation holds for it too.</summary>
    public static double DamageTaken(LifeState l, IEnumerable<string> tags, bool breath = false, SoulSkills? soul = null) => Bonus(l)?.Resists is { } what && (what == "breath" ? breath : tags.Contains(what)) ? 1 - Share(l, soul) : 1;
    /// <summary>The chance of a material from this creature.</summary>
    public static double LootChance(LifeState l, Foe foe, SoulSkills? soul = null) => More(l, soul, b => b.Loot is { } tag && foe.Def.Tags.Contains(tag));
    public static double Speed(LifeState l, bool swimming, bool night, SoulSkills? soul = null) => More(l, soul, b => b.Faster == "water" && swimming || b.Faster == "night" && night);
    public static double WillGain(LifeState l, bool outnumbered, SoulSkills? soul = null) => More(l, soul, b => b.WillOutnumbered && outnumbered);
    /// <summary>For gains only. A loss is never made larger or smaller.</summary>
    public static double StandingGain(LifeState l, SoulSkills? soul = null) => More(l, soul, b => b.Standing);
    /// <summary>From how much of a deed on a hint is shown.</summary>
    public static double HintsFrom(LifeState l, double usually, SoulSkills? soul = null) => Bonus(l)?.Hints == true ? usually - Share(l, soul) : usually;
    /// <summary>What an oath's own bonus grows by: 0.05 makes 1.5 into 1.55.</summary>
    public static double OathMore(LifeState l, SoulSkills? soul = null) => Bonus(l)?.Oaths == true ? Share(l, soul) : 0;
}

/// <summary>What one world has of the things a deed counts. Every deed that counts kinds, lands or places asks for a number "or all that this world has", so no world makes one impossible.</summary>
public static class WorldDeeds
{
    /// <summary>Every kind of creature that lives in the lands of this world, without the bosses.</summary>
    public static IReadOnlyCollection<CreatureDef> Creatures(ContentSet c, WorldFacts world) =>
        Areas.All(c).Where(a => world.Has(a.Land.Id)).SelectMany(a => Areas.Living(c, a)).Select(d => d.Creature).Append(Areas.Wanderer(c, world).Creature).Where(x => !x.IsBoss).DistinctBy(x => x.Id).ToList();

    /// <summary>How many different ones a deed needs in the world of this life, at least one. A life without a world needs the whole number.</summary>
    public static int Needs(LifeState l, int asked, Func<CreatureDef, bool> counts) => l.World is { } world ? Needs(l.Content, l.Content.Lands.Facts(world.Seed), asked, counts) : asked;
    public static int Needs(ContentSet c, WorldFacts world, int asked, Func<CreatureDef, bool> counts) => Math.Clamp(Creatures(c, world).Count(counts), 1, asked);
}
