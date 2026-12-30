namespace Soulbound.Rules;

// Skill Catalog tab, "Soul tier", with Twin Soul (#481). The only skills that cross over between lives. The played game uses it through SoulInTheDrift, FirstBirth and LifeState.SoulSkills; the simulator doesn't.

/// <summary>
/// One of the skills that belong to the soul. It takes no slot, has no mastery, is awake in every world, and can't be copied, taught, fused, sold or put to sleep. Exactly one thing below is set.
/// </summary>
public sealed class SoulSkillDef
{
    public string Id { get; set; } = "";
    public int Number { get; set; }
    /// <summary>Every skill with the tag begins at this mastery.</summary>
    public SoulStart? StartsAt { get; set; }
    /// <summary>More mastery and affinity from everything, on top of Soul depth, and the one-line hints of all skills of the tier <see cref="Hints"/> from birth on.</summary>
    public double? Gains { get; set; }
    public string? Hints { get; set; }
    /// <summary>The next race is chosen out of this many.</summary>
    public int? Races { get; set; }
    /// <summary>What the way a life ended leaves behind, this many times.</summary>
    public int? Imprints { get; set; }
    /// <summary>A title that was carried over gives this many times its bonus.</summary>
    public double? TitleTimes { get; set; }
    /// <summary>The oaths that one life completed go on boosting in the next one.</summary>
    public bool CarriesOaths { get; set; }
    /// <summary>Every recipe that any soul has discovered is known from birth on.</summary>
    public bool Recipes { get; set; }
    /// <summary>How much more often a world picks this soul's echoes. Touching one gives <see cref="Boon"/> more affinity in its tags for <see cref="BoonDays"/>.</summary>
    public double? EchoWeight { get; set; }
    public double Boon { get; set; }
    public double BoonDays { get; set; }
    /// <summary>A free echo: "unique" for one of the ended life, "any" for one of any life.</summary>
    public string? Echo { get; set; }
    /// <summary>The least the rank can be in each of <see cref="Ranks"/>.</summary>
    public int? RankAtLeast { get; set; }
    public string[] Ranks { get; set; } = [];
    /// <summary>The part of it that isn't built.</summary>
    public string? Waits { get; set; }
    internal int Parts => new[] { StartsAt is not null, Gains is not null, Races is not null, Imprints is not null, TitleTimes is not null, CarriesOaths, Recipes, EchoWeight is not null, Echo is not null, RankAtLeast is not null }.Count(x => x);
}

public sealed class SoulStart { public string Tag { get; set; } = ""; public int Mastery { get; set; } }

/// <summary>Why a free echo can't be picked: it isn't on offer, or this birth already has an echo of that tier.</summary>
public enum GiftRefusal { None, NotOffered, TierTaken }

/// <summary>What a soul's skills do. It changes the life only in <see cref="Begin"/> and <see cref="Learned"/>.</summary>
public sealed class SoulSkills(ContentSet c, SoulStory story)
{
    private readonly List<SoulSkillDef> _has = [.. c.Soul.Skills.Where(s => story.Skills.Contains(s.Id))];
    /// <summary>The skills it has that give a free echo at a birth.</summary>
    public IEnumerable<SoulSkillDef> Echoes => _has.Where(s => s.Echo is not null);
    private SoulSkillDef? The(Func<SoulSkillDef, bool> one) => _has.Find(s => one(s));
    public SoulStory Story => story;

    /// <summary>The tier of a skill, whether the game has it yet or only the catalog. Null for skills of races and unknown ones.</summary>
    public static string? TierOf(ContentSet c, string id) => c.RaceSkills.ById.ContainsKey(id) ? null : c.Skills.TryGetValue(id, out var s) ? s.Tier : c.Growth.ById.GetValueOrDefault(id)?.Tier;

    // ---- between two lives --------------------------------------------------------------------------

    /// <summary>Deathwalker: call it once, after the free imprint of a death was seeded. Whoever got a resistance gets affinity for the killer's aspect as well, whoever got affinity gets it again. Returns the tag.</summary>
    public string? AgainFrom(SoulRecord soul, DeathImprint? death)
    {
        if (death is null || The(s => s.Imprints is not null) is not { Imprints: { } times }) return null;
        var tag = death.Tag ?? (c.Creatures.TryGetValue(death.Killer, out var killer) ? Birthrights.DamageType(killer) is var type && type != "physical" ? type : killer.Tags.FirstOrDefault() : null); if (tag is null) return null;
        soul.AffinityMemory[tag] = soul.AffinityMemory.GetValueOrDefault(tag) + c.Config.Assumed.Essence.AffinityMemoryAmount * (times - 1); return tag;
    }

    /// <summary>Wanderer's Soul: different races to choose from, each drawn with the odds it always has. Null without the skill: then one is drawn.</summary>
    public List<RaceDef>? Races(SoulRecord soul, IEnumerable<RaceDef> pool, string? influence, Random rng)
    {
        if (The(s => s.Races is not null) is not { Races: { } many }) return null;
        var left = SoulEngine.RaceOdds(c, soul, pool, influence, karma: true, story.Races); var picked = new List<RaceDef>();
        while (picked.Count < many && left.Count > 0)
        {
            var roll = rng.NextDouble() * left.Sum(r => r.Chance); var at = left.FindIndex(r => (roll -= r.Chance) <= 0); if (at < 0) at = left.Count - 1;
            picked.Add(left[at].Race); left.RemoveAt(at);
        }
        return picked;
    }

    /// <summary>The free echoes a skill offers. "unique": the Uniques of the life that ended, the ones it began with included, so the last one stays if it earned none. "any": everything the soul has ever held, except skills of races, oaths and the soul.</summary>
    public IReadOnlyList<string> Offers(SoulSkillDef skill, LifeState ended) => !_has.Contains(skill) ? [] : skill.Echo switch
    {
        "unique" => [.. ended.Skills.Values.Where(s => TierOf(c, s.Id) == "unique").OrderByDescending(s => s.Points).ThenBy(s => s.Id, StringComparer.Ordinal).Select(s => s.Id)],
        "any" => [.. story.Known.Where(id => TierOf(c, id) is not (null or "soul")).Order(StringComparer.Ordinal)],
        _ => [],
    };

    /// <summary>Whether a free echo fits beside the others of this birth, bought or free: one of each tier. What a death leaves is no echo and doesn't count here.</summary>
    public GiftRefusal Check(SoulSkillDef skill, string id, LifeState ended, IEnumerable<string> others) => !Offers(skill, ended).Contains(id) ? GiftRefusal.NotOffered : others.Any(o => TierOf(c, o) == TierOf(c, id)) ? GiftRefusal.TierTaken : GiftRefusal.None;

    // ---- a life begins ------------------------------------------------------------------------------

    /// <summary>Right after <see cref="LifeEngine.Create"/>, before anything has happened. Free echoes were added to the soul's pending ones before that. From here on the life belongs to the soul.</summary>
    public void Begin(LifeState life, SoulRecord soul)
    {
        life.BelongTo(soul);
        story.CarriedTitle = soul.PendingTitle; story.Touched.Clear(); story.Boons.Clear(); story.OathBoosts.Clear();
        // An oath's boost is carried into one life only, and never a second time.
        if (The(s => s.CarriesOaths) is not null) foreach (var oath in story.OathsCompleted) if (story.OathsCarried.Add(Oaths.IdOf(oath))) story.OathBoosts.Add(oath);
        life.DepthMultiplier += The(s => s.Gains is not null)?.Gains ?? 0;
        if (story.Kept.Any(id => c.RaceSkills.ById[id].Deals?.Against == Rules.Counters.KillerSet) && soul.LastKiller is { } killer) life.AddDistinct(Rules.Counters.KillerSet, killer);
        foreach (var id in life.Skills.Keys.ToList()) Learned(life, id);
        var body = LifeEngine.Derive(life); life.Hp = body.MaxHp; life.Motes = body.MaxMotes;
    }

    /// <summary>A life has a new skill: earned, grown, fused, taught or remembered. Eternal Flame never lowers one.</summary>
    public void Learned(LifeState life, string id)
    {
        if (The(s => s.StartsAt is not null)?.StartsAt is not { } at || !life.Skills.TryGetValue(id, out var s) || !c.Skills[id].Tags.Contains(at.Tag)) return;
        var m = c.Config.Spec.Mastery; s.Points = Math.Max(s.Points, m.CumulativePointsForLevel2To10[at.Mastery - 2]); s.Level = Formulas.MasteryLevel(m, s.Points);
    }

    /// <summary>The skills of races that this soul keeps in every body: hand them to <see cref="RacePowers.FromTheSoul"/>.</summary>
    public IReadOnlyList<RaceSkillDef> Kept => [.. story.Kept.Order(StringComparer.Ordinal).Select(id => c.RaceSkills.ById[id])];

    // ---- while it lives -----------------------------------------------------------------------------

    /// <summary>The skills whose one-line hint is known from birth on, out of those that are awake in the world.</summary>
    public IReadOnlyList<string> HintsAtBirth(IReadOnlySet<string> awake) => The(s => s.Hints is not null)?.Hints is { } tier ? [.. c.Growth.Catalog.Where(e => e.Tier == tier && awake.Contains(e.Id)).Select(e => e.Id)] : [];

    /// <summary>What a rank comes to. It gives no points, so the next one is no nearer. A system that the body can't use stays closed.</summary>
    public int Rank(string system, int rank, bool canUse = true) => canUse && The(s => s.Ranks.Contains(system)) is { RankAtLeast: { } least } ? Math.Max(rank, least) : rank;

    /// <summary>How much stronger a title is: only the one that this life was born with, also if it earns it again.</summary>
    public double TitleTimes(string? title) => title is not null && title == story.CarriedTitle && The(s => s.TitleTimes is not null) is { TitleTimes: { } times } ? times : 1;

    /// <summary>The recipes this soul can look up from birth on. It is knowledge only: materials, station and skill are still needed.</summary>
    public IReadOnlySet<string> Recipes(IReadOnlySet<string> own, IReadOnlySet<string> ofAllSouls) => The(s => s.Recipes) is null ? own : own.Union(ofAllSouls).ToHashSet();

    /// <summary>How much an echo of this soul weighs when a world picks its own.</summary>
    public double EchoWeight => The(s => s.EchoWeight is not null)?.EchoWeight ?? 1;

    /// <summary>This life touched a world echo that its own soul left. Once for each echo and life. Two boons for one tag don't add up, the later end counts.</summary>
    public bool Touch(LifeState life, string echo, IEnumerable<string> tags)
    {
        if (The(s => s.EchoWeight is not null) is not { } s || !story.Touched.Add(echo)) return false;
        foreach (var tag in tags) story.Boons[tag] = life.PlayMinutes + s.BoonDays * SoulQuests.DayMinutes(c);
        return true;
    }

    /// <summary>What affinity for this tag is multiplied by.</summary>
    public double Affinity(LifeState life, string tag) => story.Boons.GetValueOrDefault(tag) > life.PlayMinutes ? 1 + (The(s => s.EchoWeight is not null)?.Boon ?? 0) : 1;
}
