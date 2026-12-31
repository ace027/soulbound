using System.Text.Json.Serialization;

namespace Soulbound.Rules;

// Oaths, Quests, and Titles tab, "Soul quests": goals of a soul that take several lives. In the played game SoulInTheDrift counts what each life adds and finishes them. The simulator uses none of it.

/// <summary>Everything in soul.json: the soul quests and the skills that cross over between lives.</summary>
public sealed class SoulSet
{
    public int SchemaVersion { get; set; }
    /// <summary>A life counts for a quest that counts lives or deaths once it has lasted this many in-game days of its own play. Otherwise a soul could die ten times in an hour.</summary>
    public double LifeCountsAfterDays { get; set; }
    /// <summary>What a hazard, a fall or drowning kills with: an aspect, a compound, or null.</summary>
    public Dictionary<string, string?> HazardAspects { get; set; } = new();
    public List<SoulQuestDef> Quests { get; set; } = [];
    public List<SoulSkillDef> Skills { get; set; } = [];
    private Dictionary<string, SoulSkillDef>? _byId;
    [JsonIgnore] public IReadOnlyDictionary<string, SoulSkillDef> ById => _byId ??= Skills.ToDictionary(s => s.Id);
}

public sealed class SoulQuestDef
{
    public string Id { get; set; } = "";
    /// <summary>What it counts: one of <see cref="SoulTally"/>.</summary>
    public string Counts { get; set; } = "";
    /// <summary>"all" of them together, "different" ones, or how often the "same" one came.</summary>
    public string How { get; set; } = "all";
    /// <summary>Only these, if it names any.</summary>
    public string[] Of { get; set; } = [];
    public int Times { get; set; }
    /// <summary>For a bloodless life: how many in-game days it has to last.</summary>
    public double? Days { get; set; }
    public SoulReward Gives { get; set; } = new();
    /// <summary>The system that reports its deed, or gives the rest of its reward, and that the game doesn't have yet.</summary>
    public string? Waits { get; set; }
}

/// <summary>New options and better starts, never raw power.</summary>
public sealed class SoulReward
{
    public string? Skill { get; set; }
    /// <summary>A race's skill that itself says what the soul keeps.</summary>
    public string? RaceSkill { get; set; }
    /// <summary>A race that is never drawn otherwise joins the draw, at the odds of a Rare one.</summary>
    public string? Race { get; set; }
    /// <summary>Points of Soul depth. They count like bought ones, so the next one is dearer, and the most stays the most.</summary>
    public int Depth { get; set; }
    public Dictionary<string, double> Legacy { get; set; } = new();
    public bool ClearsCruelty { get; set; }
}

/// <summary>What a soul counts over all its lives. Behind each stands what is told apart in it.</summary>
public static class SoulTally
{
    /// <summary>Lives, by the category of the race. Deaths, by aspect. Lives with an affinity on top, by tag. Lives with a title, by title.
    /// Lives that earned a skill of a tier, by tier, or one of the skills that a quest names, by skill. Lives that reached a stage, by "category:stage". Lives in which an oath was completed. Lives that never killed.</summary>
    public const string Lives = "lives", Deaths = "deaths", TopAffinity = "top_affinity", Titles = "titles", Tiers = "tiers", Skills = "skills", Stages = "stages", OathLives = "oath_lives", Bloodless = "bloodless";
    /// <summary>These always count, however short the life: fusions, forms taken, general skills known, world echoes left, apprentices by who they are, and worlds in which it led a faction.</summary>
    public const string Fusions = "fusions", Forms = "forms", Codex = "codex", Echoes = "echoes", Apprentices = "apprentices", Led = "led";
    /// <summary>For the Avenger, however short the life: what ended the soul's lives, by creature, and how many of those lives a kept vengeance has avenged. One vengeance avenges one life, and none is avenged twice.</summary>
    public const string KilledBy = "killed_by", Avenged = "avenged";
    public static readonly string[] All = [Lives, Deaths, TopAffinity, Titles, Tiers, Skills, Stages, OathLives, Bloodless, Fusions, Forms, Codex, Echoes, Apprentices, Led, KilledBy, Avenged];
}

/// <summary>What a soul has to remember for its quests and skills. Whoever connects them saves it with the soul.</summary>
public sealed class SoulStory
{
    /// <summary>How often each thing has happened: what, then which.</summary>
    public Dictionary<string, Dictionary<string, int>> Tally { get; } = [];
    public HashSet<string> Done { get; } = [];
    /// <summary>The Soul skills it has.</summary>
    public HashSet<string> Skills { get; } = [];
    /// <summary>The skills of races that it keeps in every body.</summary>
    public HashSet<string> Kept { get; } = [];
    /// <summary>Races that have joined its draw.</summary>
    public HashSet<string> Races { get; } = [];
    /// <summary>Every skill it has held in any life, without those of races.</summary>
    public HashSet<string> Known { get; } = [];
    /// <summary>The oaths that the last ended life completed, and all whose boost has ever been carried over. None is carried twice.</summary>
    public List<string> OathsCompleted { get; } = [];
    public HashSet<string> OathsCarried { get; } = [];
    /// <summary>Which life was the last to be counted, so that none counts twice.</summary>
    public int CountedLives { get; set; }

    // From here on it is about the life being lived, and begins anew with each: see SoulSkills.Begin.
    /// <summary>The title that this life was born with.</summary>
    public string? CarriedTitle { get; set; }
    /// <summary>The oaths of the last life that still boost this one.</summary>
    public List<string> OathBoosts { get; } = [];
    /// <summary>The world echoes of its own that it has touched, and until which minute of play each tag is boosted.</summary>
    public HashSet<string> Touched { get; } = [];
    public Dictionary<string, double> Boons { get; } = [];
}

/// <summary>What the caller knows about a life that has just ended and the life itself doesn't.</summary>
/// <param name="KilledBy">The creature that ended it, or null.</param>
/// <param name="EndedBy">What ended it when no creature did: a <see cref="DeathCause"/> or a hazard's id.</param>
/// <param name="Growth">What its skills grew into, where skills grow and fuse.</param>
/// <param name="OathsCompleted">The oaths it kept to its end.</param>
public sealed record EndedLife(string? KilledBy = null, string? EndedBy = null, GrowthRecord? Growth = null, IReadOnlyCollection<string>? OathsCompleted = null);

/// <summary>A quest stays hidden until something has been done for it. Then it is a silhouette with one line and its number.</summary>
public enum SoulQuestState { Hidden, Begun, Done }

/// <summary>A quest on the page of the soul.</summary>
public sealed record SoulQuestLine(SoulQuestDef Quest, SoulQuestState State, int Have);

public static class SoulQuests
{
    public static double DayMinutes(ContentSet c) => c.Config.Assumed.LiveWorld.DayMinutes;
    /// <summary>In-game days of its own play. The world's clock would run on while a player is away.</summary>
    public static double DaysLived(LifeState l) => l.PlayMinutes / DayMinutes(l.Content);
    public static bool Counts(LifeState l) => DaysLived(l) >= l.Content.Soul.LifeCountsAfterDays;

    // ---- what is counted ----------------------------------------------------------------------------

    /// <summary>Something happened that another system reports: a world echo was left, an apprentice mastered a skill, a faction was led. <paramref name="which"/> tells them apart, such as the apprentice's id or the world's seed.</summary>
    public static void Note(SoulStory story, string what, string which = "", int times = 1)
    {
        if (times <= 0) return;
        if (!story.Tally.TryGetValue(what, out var of)) story.Tally[what] = of = [];
        of[which] = of.GetValueOrDefault(which) + times;
    }

    /// <summary>
    /// A life has ended. Call this once, right after <see cref="SoulEngine.EndLife"/> and before the next is created: what a finished quest gives already helps the birth that follows. Returns the quests it finished.
    /// </summary>
    public static List<SoulQuestDef> End(SoulRecord soul, SoulStory story, LifeState life, EndedLife how)
    {
        return Count(soul, story, life, how) ? Finish(soul, story, life, _ => true) : [];
    }

    /// <summary>Only write down what this life adds. Nothing is finished and nothing is given: whatever is full by then is finished by the next <see cref="End"/>. Returns whether it hadn't been counted yet.</summary>
    public static bool Count(SoulRecord soul, SoulStory story, LifeState life, EndedLife how)
    {
        var c = life.Content; if (story.CountedLives >= soul.Lives) return false; story.CountedLives = soul.Lives;
        story.OathsCompleted.Clear(); story.OathsCompleted.AddRange((how.OathsCompleted ?? []).Distinct());
        foreach (var id in life.Skills.Keys.Concat(how.Growth?.UsedUp.Keys ?? Enumerable.Empty<string>())) if (!c.RaceSkills.ById.ContainsKey(id) && !WillTechnique.IsBuilt(id)) story.Known.Add(id);
        foreach (var keeps in RaceSkills.Of(life).Select(s => s.SoulKeeps).OfType<string>()) story.Kept.Add(keeps);
        // A fusion spends several skills for one. What only grew spent one.
        Note(story, SoulTally.Fusions, times: how.Growth?.UsedUp.Values.GroupBy(u => u.Into).Count(g => g.Count() > 1) ?? 0);
        foreach (var foe in story.OathsCompleted.Where(o => c.Oaths.ById.GetValueOrDefault(Oaths.IdOf(o))?.Chooses == "foe").Select(Oaths.ChosenIn).OfType<string>()) if (ToAvenge(story, foe) > 0) Note(story, SoulTally.Avenged, foe);
        if (how.KilledBy is { } by && c.Creatures.ContainsKey(by)) Note(story, SoulTally.KilledBy, by);
        if (Counts(life)) CountLife(story, life, how);
        return true;
    }

    /// <summary>How many of the soul's lives this kind of foe ended that nobody has avenged yet.</summary>
    public static int ToAvenge(SoulStory story, string foe) => (story.Tally.GetValueOrDefault(SoulTally.KilledBy)?.GetValueOrDefault(foe) ?? 0) - (story.Tally.GetValueOrDefault(SoulTally.Avenged)?.GetValueOrDefault(foe) ?? 0);

    private static void CountLife(SoulStory story, LifeState life, EndedLife how)
    {
        var c = life.Content;
        Note(story, SoulTally.Lives, life.Race.Category);
        foreach (var aspect in DiedTo(c, how)) Note(story, SoulTally.Deaths, aspect);
        if (life.Lifetime.Where(kv => kv.Value > 0).OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key).FirstOrDefault() is { } top) Note(story, SoulTally.TopAffinity, top);
        foreach (var title in life.TitlesEarned.Distinct().Where(t => c.Titles.TryGetValue(t, out var def) && !def.Negative)) Note(story, SoulTally.Titles, title);
        // Earned in this life, also if it has grown into something else since. An echo doesn't count.
        var earned = life.EarnedThisLife.Distinct().ToList();
        foreach (var tier in earned.Select(id => SoulSkills.TierOf(c, id)).OfType<string>().Distinct()) Note(story, SoulTally.Tiers, tier);
        foreach (var id in c.Soul.Quests.Where(q => q.Counts == SoulTally.Skills).SelectMany(q => q.Of).Distinct().Where(earned.Contains)) Note(story, SoulTally.Skills, id);
        for (var stage = 1; stage <= life.Stage; stage++) Note(story, SoulTally.Stages, $"{life.Race.Category}:{stage}");
        if (how.OathsCompleted is { Count: > 0 }) Note(story, SoulTally.OathLives);
        if (life.Counter(Rules.Counters.Kills) == 0 && life.PlayerKills == 0 && c.Soul.Quests.Find(q => q.Counts == SoulTally.Bloodless)?.Days is { } days && DaysLived(life) >= days) Note(story, SoulTally.Bloodless);
    }

    /// <summary>The aspects that ended a life. A compound counts for both of its parents: ice for water and null.</summary>
    public static IReadOnlyList<string> DiedTo(ContentSet c, EndedLife how)
    {
        var what = how.KilledBy is { } killer && c.Creatures.TryGetValue(killer, out var creature) ? Birthrights.DamageType(creature) : how.EndedBy is { } cause ? c.Soul.HazardAspects.GetValueOrDefault(cause) : null;
        return what is null ? [] : LandSet.Aspects.Contains(what) ? [what] : c.Magic.Compounds.TryGetValue(what, out var compound) ? compound.Recipe : [];
    }

    // ---- where a quest stands -----------------------------------------------------------------------

    public static int Progress(ContentSet c, SoulStory story, SoulQuestDef q)
    {
        var of = q.Counts == SoulTally.Codex ? story.Known.Concat(story.Skills).Where(c.Growth.ById.ContainsKey).Distinct().ToDictionary(id => id, _ => 1) : story.Tally.GetValueOrDefault(q.Counts) ?? [];
        var those = of.Where(kv => q.Of.Length == 0 || q.Of.Contains(kv.Key)).Select(kv => kv.Value).ToList();
        return Math.Min(q.Times, q.How switch { "different" => those.Count, "same" => those.DefaultIfEmpty(0).Max(), _ => those.Sum() });
    }

    public static SoulQuestState State(ContentSet c, SoulStory story, SoulQuestDef q) => story.Done.Contains(q.Id) ? SoulQuestState.Done : Progress(c, story, q) > 0 ? SoulQuestState.Begun : SoulQuestState.Hidden;

    /// <summary>What a player may know of: the quests that are done, and those that something was done for, the furthest first. One that is still hidden isn't in here, and nobody may tell that there is one.</summary>
    public static IReadOnlyList<SoulQuestLine> Page(ContentSet c, SoulStory story) =>
        [.. c.Soul.Quests.Select(q => new SoulQuestLine(q, State(c, story, q), Progress(c, story, q))).Where(l => l.State != SoulQuestState.Hidden).OrderBy(l => l.State).ThenByDescending(l => (double)l.Have / l.Quest.Times)];

    /// <summary>A life has taken a form. Redemption doesn't wait for the life to end: it clears the cruelty of the soul and of this life at once, and only once for a soul.</summary>
    public static List<SoulQuestDef> Evolved(SoulRecord soul, SoulStory story, LifeState life)
    {
        Note(story, SoulTally.Forms, life.FormId);
        return Finish(soul, story, life, q => q.Counts == SoulTally.Forms);
    }

    private static List<SoulQuestDef> Finish(SoulRecord soul, SoulStory story, LifeState life, Func<SoulQuestDef, bool> now)
    {
        var c = life.Content; var done = new List<SoulQuestDef>();
        foreach (var q in c.Soul.Quests.Where(q => now(q) && Progress(c, story, q) >= q.Times && story.Done.Add(q.Id)))
        {
            done.Add(q); var g = q.Gives;
            if (g.Skill is { } skill) story.Skills.Add(skill);
            if (g.RaceSkill is { } race && c.RaceSkills.ById[race].SoulKeeps is { } keeps) story.Kept.Add(keeps);
            if (g.Race is { } joins) story.Races.Add(joins);
            soul.Depth = Math.Max(soul.Depth, Math.Min(soul.Depth + g.Depth, c.Config.Spec.Soul.DepthMax));
            foreach (var (faction, by) in g.Legacy) soul.Legacy[faction] = Math.Max(soul.Legacy.GetValueOrDefault(faction), Math.Min(soul.Legacy.GetValueOrDefault(faction) + by, c.Config.Spec.Soul.FactionLegacyCap));
            if (g.ClearsCruelty) soul.Cruelty = life.Cruelty = 0;
        }
        return done;
    }

    // ---- the data -----------------------------------------------------------------------------------

    public static void Check(ContentSet c, List<string> errs)
    {
        var set = c.Soul; void Words(string who, params string[] keys) { foreach (var k in keys) if (!c.Strings.ContainsKey(k)) errs.Add($"{who}: no text '{k}'"); }
        foreach (var cause in c.Config.Spec.Hazards.Kinds.Keys.Append(DeathCause.Fall).Append(DeathCause.Drowning)) if (!set.HazardAspects.TryGetValue(cause, out var aspect)) errs.Add($"soul: hazardAspects lacks '{cause}'"); else if (aspect is not null && !LandSet.Aspects.Contains(aspect) && !c.Magic.Compounds.ContainsKey(aspect)) errs.Add($"soul: '{aspect}' is no aspect and no compound");
        if (set.LifeCountsAfterDays <= 0) errs.Add("soul: a life has to last before it counts");
        foreach (var q in set.Quests)
        {
            void Bad(string what) => errs.Add($"soul quest {q.Id}: {what}"); var g = q.Gives;
            Words($"soul quest {q.Id}", $"soul_quest.{q.Id}.name", $"soul_quest.{q.Id}.hint", $"soul_quest.{q.Id}.deed"); if (g.Skill is null && g.RaceSkill is null) Words($"soul quest {q.Id}", $"soul_quest.{q.Id}.reward");
            if (!SoulTally.All.Contains(q.Counts)) Bad($"nothing counts '{q.Counts}'"); if (q.How is not ("all" or "different" or "same")) Bad($"it can't count '{q.How}'"); if (q.Times < 1) Bad("it asks for nothing"); if ((q.Counts == SoulTally.Bloodless) != (q.Days is not null)) Bad("only a bloodless life asks for days");
            if (g is { Skill: null, RaceSkill: null, Race: null, Depth: 0, ClearsCruelty: false } && g.Legacy.Count == 0) Bad("it gives nothing");
            if (g.Skill is { } skill && !set.ById.ContainsKey(skill)) Bad($"unknown Soul skill '{skill}'"); if (g.RaceSkill is { } rs && c.RaceSkills.ById.GetValueOrDefault(rs)?.SoulKeeps is null) Bad($"'{rs}' is nothing that a soul keeps"); if (g.Race is { } r && c.Races.GetValueOrDefault(r)?.Rarity != SoulEngine.DeedRarity) Bad($"'{r}' needs no deed");
            foreach (var f in g.Legacy.Keys) if (!c.Factions.Factions.Exists(x => x.Id == f)) Bad($"unknown faction '{f}'");
            foreach (var of in q.Of) if (!Known(c, q.Counts, of) && q.Waits is null) Bad($"unknown '{of}'");
        }
        foreach (var s in set.Skills)
        {
            Words($"soul skill {s.Id}", $"skill.{s.Id}.name", $"skill.{s.Id}.effect", $"skill.{s.Id}.unlock"); if (s.Parts != 1) errs.Add($"soul skill {s.Id}: it needs exactly one thing to do");
            if (c.Growth.ById.TryGetValue(s.Id, out var entry) && (entry.Number != s.Number || entry.Tier != "soul")) errs.Add($"soul skill {s.Id}: the catalog has it as {entry.Number}, {entry.Tier}");
            if (!set.Quests.Exists(q => q.Gives.Skill == s.Id)) errs.Add($"soul skill {s.Id}: no quest gives it"); if (s.StartsAt is { } at && !c.Tags.Contains(at.Tag)) errs.Add($"soul skill {s.Id}: unknown tag '{at.Tag}'");
        }
        foreach (var e in c.Growth.Catalog.Where(e => e.Tier == "soul" && !set.ById.ContainsKey(e.Id))) errs.Add($"soul skill {e.Id}: it is in the catalog, but not in soul.json");
        foreach (var s in c.RaceSkills.Skills) if (s.SoulKeeps is { } keeps && !c.RaceSkills.ById.ContainsKey(keeps)) errs.Add($"race skill {s.Id}: it keeps unknown '{keeps}'");
    }

    private static bool Known(ContentSet c, string counts, string id) => counts switch
    {
        SoulTally.TopAffinity => c.Tags.Contains(id), SoulTally.Titles => c.Titles.ContainsKey(id), SoulTally.Tiers => c.Growth.Catalog.Exists(e => e.Tier == id), SoulTally.Skills => SoulSkills.TierOf(c, id) is not null,
        SoulTally.Forms => c.Races.Values.Any(r => r.Forms.Exists(f => f.Id == id)), SoulTally.Stages => id.Split(':') is [var category, var stage] && c.Races.Values.Any(r => r.Category == category && r.Forms.Exists(f => $"{f.Stage}" == stage)), _ => false,
    };
}
