using System.Reflection;

namespace Soulbound.Rules;

/// <summary>What an effect belongs to, so that one fixed rule can cover all of its kind (Skill Interactions, "Priorities" and "The interaction check").</summary>
public static class Families
{
    public const string Damage = "damage", Heal = "heal", Shield = "shield", Control = "control", DeathSave = "death_save", Stealth = "stealth", Reveal = "reveal", Copy = "copy", Movement = "movement", Conversion = "conversion", Trigger = "trigger", Aura = "aura";
    public static readonly string[] All = [Damage, Heal, Shield, Control, DeathSave, Stealth, Reveal, Copy, Movement, Conversion, Trigger, Aura];
    /// <summary>Those of which every skill is tried beside a new one.</summary>
    public static readonly string[] AlwaysTried = [DeathSave, Copy, Trigger];
}

/// <summary>Where a bonus comes from. Those of one bucket add up, and buckets multiply. Of a race's own only the best counts.</summary>
public static class Buckets
{
    public const string Skill = "skill", Race = "race", Birthright = "birthright", Battle = "battle", Gear = "gear", Hybrid = "hybrid";
    public static readonly string[] All = [Skill, Race, Birthright, Battle, Gear, Hybrid];
}

/// <summary>One thing that a skill does by itself, without being used. A generated passive is made of bonuses and triggers; for all others these are worked out.</summary>
public sealed class PassivePart
{
    /// <summary>"bonus" or "trigger". Worked out, never proposed: "convert", "save", "aura" (power each second to foes nearby) and "mend" (a share of health each second).</summary>
    public string Does { get; set; } = "";
    /// <summary>Of a bonus: what it raises. The names stand in gauntlet.json.</summary>
    public string? Stat { get; set; }
    /// <summary>
    /// Of a bonus a share. Of a trigger the power it deals, heals or shields, the share of all health it gives, or Will or motes. Of a save the share of health that is left.
    /// Of a conversion how much of the second pool a whole first one fills.
    /// </summary>
    public double Amount { get; set; }
    /// <summary>Motes that come off a price as they are, before any share does.</summary>
    public double Flat { get; set; }
    /// <summary>Only with less health than this, and whether it grows evenly from there down to none.</summary>
    public double Below { get; set; }
    public bool Rises { get; set; }
    /// <summary>Only against foes, or harm, with this tag. Of a skill that people wrote also another condition, such as "wounded", "wild", "promised" (a promise is open), "blood" (a spell paid with health), "alone" (no ally near) or "single_aspect" (a spell of one aspect).</summary>
    public string? Against { get; set; }
    /// <summary>What sets a trigger off: "hit", "cast", "hurt", "kill", "block" or "low_health".</summary>
    public string? On { get; set; }
    /// <summary>"damage", "heal", "shield", "health", "will", "motes" or "status".</summary>
    public string? Gives { get; set; }
    public string? Status { get; set; }
    public double GapSeconds { get; set; }
    public bool OnceAFight { get; set; }
    /// <summary>"health", "motes", "will" or "resonance".</summary>
    public string? From { get; set; }
    public string? To { get; set; }

    public static readonly string[] Causes = ["hit", "cast", "hurt", "kill", "block", "low_health"], Gifts = ["damage", "heal", "shield", "status"], Pools = ["health", "motes", "will", "resonance"];
    internal PassivePart Copy() => (PassivePart)MemberwiseClone();
}

/// <summary>One use of a skill, as far as a fight asks: what it costs and what it does to each it reaches.</summary>
public sealed record TraitMove(string? Pays, double Cost, double Seconds)
{
    /// <summary>The aspect it marks a foe with.</summary>
    public string? Mark { get; init; }
    public double Power { get; init; }
    public double AtOnce { get; init; }
    public IReadOnlyList<PlannedStatus> Statuses { get; init; } = [];
    public bool Everyone { get; init; }
    public int Jumps { get; init; }
    public double JumpShare { get; init; }
    public double Drains { get; init; }
    public double IgnoresArmor { get; init; }
    /// <summary>For how long it keeps a foe from striking, beside any control.</summary>
    public double StaggerSeconds { get; init; }
    /// <summary>The power that heals its own user, and the seconds that takes.</summary>
    public double Heals { get; init; }
    public double HealsOver { get; init; }
    public double Shields { get; init; }
    /// <summary>The share of each blow that motes stop, and the share of health that one mote is worth.</summary>
    public double MotesStop { get; init; }
    public double HealthPerMote { get; init; }
    public int WardHits { get; init; }
    /// <summary>What it changes for its user while it lasts.</summary>
    public IReadOnlyList<PassivePart> While { get; init; } = [];
    public double LastsSeconds { get; init; }
    public double WaitSeconds { get; init; }
    /// <summary>For so long nothing reaches its user, who reaches nothing either.</summary>
    public double AwaySeconds { get; init; }
    public bool Hurts => AtOnce > 0 || Statuses.Count > 0;
}

/// <summary>What the checks know about a skill: its families, its bucket, and what it does in a fight. All of it is worked out from its recipe and never chosen.</summary>
/// <param name="Kind">"skill", "race" or "birthright".</param>
public sealed record SkillTraits(string Id, string Kind, string Tier, string System, IReadOnlyList<string> Tags, IReadOnlyList<string> Families, string Bucket)
{
    public IReadOnlyList<TraitMove> Moves { get; init; } = [];
    public IReadOnlyList<PassivePart> Parts { get; init; } = [];
    /// <summary>The race that alone can have it, and the form that gives it.</summary>
    public string? Race { get; init; }
    public string? Form { get; init; }
    /// <summary>Its recipe or the table in <see cref="Traits"/> says what it is. If not, nobody has sorted it yet.</summary>
    public bool Known { get; init; } = true;
    /// <summary>Skills it doesn't work beside.</summary>
    public IReadOnlyList<string> ExclusiveWith { get; init; } = [];
    public bool Is(string family) => Families.Contains(family);
    public IEnumerable<PassivePart> Of(string does) => Parts.Where(p => p.Does == does);
}

/// <summary>Works out what a skill is made of (check 10, "Classify").</summary>
public static class Traits
{
    // ---- general skills -------------------------------------------------------------------------------------------

    public static SkillTraits Of(ContentSet c, SkillDef s) => Of(c, s, null, null);

    /// <summary>A skill by its recipe. Of the hand-written ones without any, <see cref="Coded"/> knows what they are.</summary>
    public static SkillTraits Of(ContentSet c, SkillDef s, WillTechnique? technique, IReadOnlyList<PassivePart>? passive)
    {
        var coded = technique is null && passive is null ? Coded(c, s) : null; var parts = passive ?? coded?.Parts ?? [];
        List<TraitMove> moves = coded?.Moves is { } own ? [.. own] : technique is not null ? [OfTechnique(c, c.Will.Plan(c.Config.Spec.Will, technique, "", s.Power))] : SkillPlans.Of(c, s) is { Total: > 0 } plan ? [OfPlan(c, s, plan)] : [];
        string[] families = [.. (coded?.Families ?? []).Concat(moves.SelectMany(m => FamiliesOf(c, m))).Concat(parts.SelectMany(p => FamiliesOf(c, p))).Concat(s.Weave is { Shape: "aura" } ? [Families.Aura] : []).Concat(EffectFamilies(c, s.Weave is null && s.Effects is null && s.Inflicts is null ? [] : SkillPlans.EffectsOf(c, s)))];
        return new(s.Id, "skill", s.Tier, s.System, s.Tags, Sorted(families), coded?.Bucket ?? Buckets.Skill)
        { Moves = moves, Parts = parts, Race = s.Unlock?.Select(x => x.Race).FirstOrDefault(r => r is not null), Known = coded is not null || moves.Count > 0 || parts.Count > 0 };
    }

    private static string[] Sorted(IEnumerable<string> families) => [.. Families.All.Where(families.Contains)];

    private static TraitMove OfPlan(ContentSet c, SkillDef s, HitPlan p)
    {
        var live = c.Config.Assumed.LiveCombat; var will = s.System == "will"; var cost = will ? Formulas.WillCost(c.Config.Spec.Will, s.Power ?? 0) : s.Weave?.Cost ?? Formulas.MoteCost(c.Config.Spec, c.Config.Assumed, s.Power ?? 0);
        var heals = s.Weave is { Shape: "self" } w && w.Aspects[0] == "life"; var guards = s.Weave is { Shape: "ward" };   // Mend: a weave of life on oneself
        var each = s.Weave is not null && s.Target == "area" ? c.RaceSkills.AreaShare : 1;   // of a woven area, as of any other, each foe takes a share
        return new(PaysOf(s.System), s.System == "astral" ? cost * c.Gauntlet.Proposals.AstralCostTimes : cost, c.Config.Assumed.Combat.PlayerAttackIntervalSeconds)
        { Mark = will ? null : p.Mark, Power = p.Total, AtOnce = heals || guards ? 0 : p.AtOnce * each, Statuses = heals || guards ? [] : [.. p.Statuses.Select(x => x with { Power = x.Power * each })], Shields = guards ? p.Total : 0, Everyone = s.Target == "area", Jumps = p.Jumps, JumpShare = p.JumpShare, Drains = p.Drains, Heals = heals ? p.Total : 0, StaggerSeconds = will ? live.StaggerSeconds : 0 };
    }

    private static string? PaysOf(string system) => system switch { "will" => "will", "magic" => "motes", "astral" => "resonance", _ => null };

    private static TraitMove OfTechnique(ContentSet c, TechniquePlan p, double rests = 0)
    {
        var beat = c.Config.Assumed.Combat.PlayerAttackIntervalSeconds;
        // A stance is paid by the second, so one move of it is one second.
        return new("will", Math.Max(p.Will, p.WillPerSecond), Math.Max(0.35, beat - p.Sooner))
        {
            Power = p.Power, AtOnce = p.Power - p.Bleeds, Everyone = p.Everyone, IgnoresArmor = p.IgnoresArmor, StaggerSeconds = p.Staggers ? c.Config.Assumed.LiveCombat.StaggerSeconds : 0,
            Statuses = p.Bleeds > 0 ? [new("bleed", c.Config.Spec.Status.Effects["bleed"].Seconds, p.Bleeds, 1, false)] : [],
            While = p.Wards > 0 ? [new() { Does = "bonus", Stat = "takes_less", Amount = p.Wards }] : [], LastsSeconds = p.Wards > 0 ? beat : 0, WaitSeconds = Math.Max(rests, p.WithinSeconds > 0 ? c.Config.Assumed.Combat.CreatureAttackIntervalSeconds : 0),
        };
    }

    private static IEnumerable<string> FamiliesOf(ContentSet c, TraitMove m)
    {
        if (m.AtOnce > 0) yield return Families.Damage;
        foreach (var s in m.Statuses) yield return StatusFamily(c, s.Status);
        if (m.StaggerSeconds > 0) yield return Families.Control;
        if (m.Heals > 0 || m.Drains > 0) yield return Families.Heal;
        if (m.Shields > 0 || m.WardHits > 0 || m.MotesStop > 0) yield return Families.Shield;
        if (m.MotesStop > 0) yield return Families.Conversion;
        foreach (var f in m.While.SelectMany(p => FamiliesOf(c, p))) yield return f;
    }

    private static IEnumerable<string> FamiliesOf(ContentSet c, PassivePart p)
    {
        switch (p.Does)
        {
            case "bonus": if (c.Gauntlet.Passives.Stats.GetValueOrDefault(p.Stat ?? "") is { } family) yield return family; break;
            case "trigger":
                yield return Families.Trigger;
                if (p.Gives == "status") { if (p.Status is { } s) yield return StatusFamily(c, s); } else if (p.Gives is "damage" or "heal" or "shield") yield return p.Gives; else if (p.Gives == "health") yield return Families.Heal;
                break;
            case "convert": yield return Families.Conversion; break;
            case "save": yield return Families.DeathSave; break;
            case "aura": yield return Families.Aura; yield return Families.Damage; break;
            case "mend": yield return Families.Heal; break;
        }
    }

    /// <summary>One that harms is damage. Everything else that a foe suffers is control in this sense, whether or not it shares the control timer.</summary>
    private static string StatusFamily(ContentSet c, string status) => status != RaceElement.Own && c.Config.Spec.Status.Effects[status].Harms ? Families.Damage : Families.Control;
    private static IEnumerable<string> EffectFamilies(ContentSet c, IEnumerable<HitEffect> effects) => effects.SelectMany(e => e.Does switch
    { "status" => [StatusFamily(c, e.Status!)], "chain" or "smite" => [Families.Damage], "push" => [Families.Movement], "heal" => [Families.Heal], "drain" => [Families.Damage, Families.Heal], "erase" or "no_healing" => [Families.Control], _ => Array.Empty<string>() });

    private sealed record CodedSkill(string[] Families, PassivePart[]? Parts = null, TraitMove[]? Moves = null, string? Bucket = null);

    /// <summary>
    /// The hand-written skills whose effect stands in code and not in a recipe, with the numbers that code uses. Null for one that nobody has added here: <see cref="Gauntlet.Report"/> names it.
    /// </summary>
    private static CodedSkill? Coded(ContentSet c, SkillDef s)
    {
        var a = c.Config.Assumed; var live = a.LiveCombat; var more = a.SkillEffects;
        double N(string name, double otherwise = 0) => a.LiveTechniques.Skills.GetValueOrDefault(s.Id)?.GetValueOrDefault(name, otherwise) ?? otherwise;
        PassivePart Bonus(string stat, double amount, double below = 0, string? against = null) => new() { Does = "bonus", Stat = stat, Amount = amount, Below = below, Against = against };
        TraitMove Strike(double times = 1) { var m = OfPlan(c, s, SkillPlans.Of(c, s)!); return m with { AtOnce = m.AtOnce * times, Seconds = N("seconds", m.Seconds), StaggerSeconds = N("staggers", 1) > 0 ? live.StaggerSeconds : 0, IgnoresArmor = N("ignoresArmor") }; }
        TraitMove Free(string pays, double seconds) => new(pays, pays == "will" ? Formulas.WillCost(c.Config.Spec.Will, 0) : Formulas.MoteCost(c.Config.Spec, a, 0), seconds);
        return s.Id switch
        {
            // Spells and techniques that land together. What that is worth, will.json says.
            "spellblade" or "unison" => new([Families.Trigger]),
            "backstab" => new([Families.Stealth], Moves: [Strike(N("critical", 1))]), "feint" => new([], Moves: [Strike()]),
            // How often a timed block works is up to the player, so it has no number here.
            "parry" => new([Families.Shield, Families.Control]),
            "battle_cry" => new([Families.Aura, Families.Control], Bucket: Buckets.Battle, Moves: [Free("will", live.BattleCrySeconds) with { While = [Bonus("damage", live.BattleCryOwnDamage - 1), Bonus("takes_less", 1 - live.BattleCryFoeDamage)], LastsSeconds = live.BattleCryLastsSeconds }]),
            "counterblow" => new([], [new() { Does = "trigger", On = "block", Gives = "damage", Amount = a.Combat.BasicAttackPower, GapSeconds = N("gapSeconds") }]),
            "tactical_retreat" or "gust_step" => new([Families.Movement]),
            "mana_shield" => new([], Moves: [Free("motes", N("seconds")) with { MotesStop = N("share"), HealthPerMote = N("hpPerMote"), LastsSeconds = N("lastsSeconds") }]),
            "berserker" => new([], [new() { Does = "bonus", Stat = "damage", Amount = N("damage"), Below = N("startsAtHp"), Rises = true }]),
            "unarmed_mastery" => new([], [Bonus("damage", N("damage"), against: "unarmed")]), "adrenaline" => new([Families.Movement], [Bonus("haste", N("faster"), N("belowHp"))]),
            "second_wind" => new([], [new() { Does = "trigger", On = "low_health", Below = N("belowHp"), Gives = "health", Amount = N("heal"), OnceAFight = true, GapSeconds = c.Gauntlet.DeathSaveSeconds }]),
            "stone_skin" => new([], [Bonus("armor", more.StoneSkinArmorBonus)]), "endurance" => new([], [Bonus("health", more.EnduranceHpBonus)]), "pain_tolerance" => new([], [Bonus("takes_less", more.PainToleranceReduction)]),
            "fire_resistance" => new([], [Bonus("takes_less", more.FireResistanceReduction, against: "fire")]), "cold_resistance" => new([], [Bonus("takes_less", more.ColdResistanceReduction, against: "cold")]),
            "fear_resistance" => new([Families.Control]), "shadow_meld" or "phantom_thief" => new([Families.Stealth]), "danger_sense" or "scent_tracking" => new([Families.Reveal]), "swimming" => new([Families.Movement]),
            // It eats one of the fallen, heals by it and may gain a skill from it.
            "devourer" => new([Families.Copy, Families.Heal], [new() { Does = "trigger", On = "kill", Gives = "health", Amount = more.DevourerHealFraction }], Moves: []),
            // No effect of any family: crafts, taming, and what works only outside a fight. Steady Aim shows a text but does nothing yet.
            "steady_aim" or "cooking" or "smithing" or "enchanting" or "alchemy" or "herbalism" or "tailoring" or "carpentry" or "trap_making" or "mining" or "fishing" or "water_breathing" or "animal_taming" or "beast_master" or "golem_craft" or "golem_lord" or "lockpicking" => new([]),
            _ => null,
        };
    }

    // ---- race skills ------------------------------------------------------------------------------------------------

    /// <summary>The family of every block that a race skill or a skill of the catalog can have. A test holds that each property of <see cref="GeneralSkillDef"/> is here or in <see cref="NoFamily"/>, so that a new one can't be forgotten.</summary>
    internal static readonly IReadOnlyDictionary<string, string[]> BlockFamilies = new Dictionary<string, string[]>
    {
        [Families.Damage] = ["Totem", "Drums", "Flanks", "CastsTwo", "PaysDearerOnly", "Primal", "UntilFightEnds", "SetsOffRune", "OwnGear", "Curves", "AimsMoving", "Leaves", "Hallows", "Corrodes", "Spreads", "MotesLess", "ParryCheapens", "Calls", "Alone", "PureLevels", "GathersFire", "Follows", "Falls", "NearWater", "BloodPact", "Flames", "Gambles", "WeaponLevels", "KeepsWord", "TrapsCast", "WeakSpots", "InTheWild", "CastsFaster", "Combo", "FirstShotCrits", "Aims", "BothHands", "HeavyFaster", "UnarmedIgnoresArmor", "After", "Ends", "Returns", "Raises", "Dooms", "DoubleBelow", "Blade", "Objects", "Deals", "BlowAdds", "BlowsIgnoreArmor", "AmbushTimes", "Spells", "BlowsMore", "Charges", "ChargeAdds", "Siege", "AlliesNextSpell", "SecondElement", "Stores", "Twice", "SetsPower", "IgnoresArmor", "KillReadies", "Cheaper", "StoresWeaves", "BodyWeaves", "PureMost"],
        [Families.Heal] = ["Totem", "Stillness", "MendsPerHelper", "KillMends", "Hallows", "Blesses", "WallMends", "SpellsHeal", "Revives", "HealsFriends", "Absorbs", "HealsOver", "SmallHeals", "Repairs", "Heals", "Patch", "GivesAway", "Cures", "Feeds", "FeedsInFight", "FeedsMore", "Grows", "HealthMore", "Mends", "HealingTaken", "Frenzy", "Roots", "AlliesMend", "HealsAll", "Sleeps"],
        [Families.Shield] = ["Wards", "MissedStill", "Blesses", "SharesHarm", "ArmorTimes", "SpellsTaken", "SpellsHeal", "MirrorsSpells", "Dulls", "NoFallHarm", "Earthworks", "ReactsLonger", "GoesBack", "Smoke", "Wraith", "Links", "Mirrors", "Resists", "Returns", "Shield", "Ward", "Stance", "BlocksAll", "Post", "ArmorMore", "Shelters", "Sheds", "Cover", "NoCrits", "Copies", "OppositeTaken"],
        [Families.Control] = ["DuelFree", "AlliesFree", "SteadiesMeters", "FleesFrom", "Uncharmed", "Totem", "Spreads", "Unravels", "Banishes", "ThenTheyFlee", "Anchored", "Draws", "AfterHold", "ActsSlower", "StandsDown", "TalksDown", "Frightens", "FoesDealLess", "Shortens", "Calms", "Haunts", "Staggers", "BreaksGuard", "Taunts", "Lures", "Enthralls", "Ground", "Wall", "Snatches", "Downs", "Puppets", "Possesses", "OneOf", "Lengthens", "Silences", "EveryBlow", "Answers", "Clang", "HeavyStaggers", "Shrugs", "Unstoppable", "ResolveMore", "SlowedDontHeal", "SleepSpreads"],
        [Families.DeathSave] = ["AlliesHoldMeters", "StandsIn", "Denies", "Rise", "Holds", "Saves", "UndoesHits", "Dirge"],
        [Families.Stealth] = ["NoTrail", "LosesSooner", "NoticedLess", "Silent", "VanishesBelow", "VanishesAfterKill", "Shapes", "Smoke", "Vanishes", "HiddenIn", "Glamour", "SilentFlight", "HidesAfterAmbushKill"],
        [Families.Reveal] = ["Watches", "Hints", "AncestorsHint", "ForecastDays", "SeesSpirits", "BeastTalk", "WeakSpots", "SeesThroughIllusions", "SeesInDark", "Tracks", "Appraises", "HazardSignSeconds", "WeatherAhead", "BlowsShowSooner", "Analyzes", "ReadsHearts", "MapMeters", "SeesDensity", "Unveils", "ReadsSpells", "Senses", "Sees", "Reveals", "Scouts", "Trails", "Marks", "SeesMagic", "SeesWeakness", "Unsurprised", "ForeseesDays"],
        [Families.Copy] = ["Shapes", "BorrowsPast", "Mimics", "Absorbs", "MealsLend", "SoulKeeps"],
        [Families.Movement] = ["Wades", "Journeys", "Draws", "WalksStone", "Beast", "InTheWild", "SprintsFaster", "ClimbsFaster", "Dash", "Steps", "Charge", "Dive", "Phases", "Blinks", "Burrows", "StepsBack", "Lifts", "Boost", "CarriesAllies", "SureFooted", "Mount", "RootsWalk"],
        [Families.Conversion] = ["SpellsFill", "BloodPact", "HealthPerMote", "Drinks", "MealsManifest", "Echoes", "Brews"],
        [Families.Trigger] = ["MirrorsSpells", "SplitsInto", "KillMends", "SpellsFill", "Flames", "Mirrors", "Reflects", "Answers", "Clang", "EveryBlow", "KillReadies", "Stores", "Phases"],
        [Families.Aura] = ["AlliesFree", "AlliesHoldMeters", "SteadiesMeters", "GivesWill", "Totem", "Drums", "MendsPerHelper", "Leads", "Orders", "Aura", "Rallies", "AlliesMend", "Shelters", "HelpersShare", "CalmAirMeters", "Stance", "Post"],
    }.SelectMany(f => f.Value.Select(block => (block, f.Key))).GroupBy(x => x.block).ToDictionary(g => g.Key, g => g.Select(x => x.Key).ToArray());

    /// <summary>What says how a skill is used, or helps outside a fight. <see cref="RaceSkillDef.Effects"/> and <see cref="RaceSkillDef.Adds"/> are sorted by what they do.</summary>
    internal static readonly string[] NoFamily =
    [
        "Oath", "HandsFavorAll", "StabilityAtLeast", "PutsOutFire", "HelpersTake", "ForgesAtOnce", "Line", "HurtsOnly", "HoldsOnly", "Armory", "FindsMore", "Exchanges", "RestsHealthFaster", "BuysCheaper", "Persuades", "TrustFaster", "OnlyTheWeaker", "Performs", "LoreMore", "Masters", "Mixes", "SteadyMotes", "PreparedFor", "Forages", "HungerLater", "LingersLater", "Learns", "Weave", "Costs", "AreaMeters", "Through", "Trail", "WeavesMoving", "MotesFaster", "CoreMore", "RestsFaster", "Tier", "CatalogTags", "Unlock", "Deed", "Technique", "Around", "Hits", "Holding", "Throws", "Immovable", "CarriesMore", "RangedMeters", "Zooms", "Daily", "Bucket",
        "Id", "Number", "Race", "Form", "Kind", "Waits", "Needs", "Note", "Pays", "Power", "Tags", "Effects", "Meters", "Degrees", "Everyone", "CoversAll", "Mounted", "Song", "ReleasesRunes", "InSiege", "OnlyIn", "Breath", "RestSeconds", "Behind", "DoseFrom", "Shifts", "AnchorsIn",
        "When", "OnlyInPeace", "CanBeOff", "MotesMore", "Steadier", "Steals", "RequestsMore", "StandingMore", "RefusersTrade", "WelcomedBy", "SalvagesMore", "ForgesRunes", "BuildsGolems", "NoDivided",
        "Changes", "Adds", "AddsTags", "AddsMeters", "SetsDegrees", "AnyElement", "Body", "WhilePromised", "DriveStays", "Reads", "MythicWaives", "WhileRooted", "FarFree", "Unscattered", "SeenByFriends", "SunHolds", "HoldsBelow", "ManyHands", "KeepsBodies", "SwapsElement", "TwoElements",
        "Compound", "ChangesCompound", "KnowsTheLands", "FreeOf", "SoulEssence", "SongsThroughWalls", "WindingTimes", "WindsPerBlock", "WindsItself", "Stations", "LeylineSeconds", "BrewsMore", "Transmutes",
    ];

    private static readonly PropertyInfo[] Blocks = [.. typeof(GeneralSkillDef).GetProperties().Where(p => p.CanWrite)];
    private static readonly GeneralSkillDef Plain = new();
    /// <summary>The blocks that a skill has.</summary>
    private static IEnumerable<string> BlocksOf(RaceSkillDef s) => Blocks.Where(p => p.DeclaringType!.IsInstanceOfType(s) && p.GetValue(s) is { } v && (v is System.Collections.ICollection many ? many.Count > 0 : !v.Equals(p.GetValue(Plain)))).Select(p => p.Name);

    /// <param name="holder">Whose skill it is, if later forms may have made it better.</param>
    public static SkillTraits Of(ContentSet c, RaceSkillDef s, LifeState? holder = null)
    {
        var stage = s.Form is { } id ? c.Races[s.Race].Forms.First(f => f.Id == id).Stage : 1; var move = RaceSkills.Plan(c, s, holder); var moves = MovesOf(c, s, move); var parts = PartsOf(c, s);
        var families = BlocksOf(s).SelectMany(b => BlockFamilies.GetValueOrDefault(b) ?? []).Concat(EffectFamilies(c, s.Effects.Concat(s.Adds).Concat(s.BlowAdds).Concat(s.ChargeAdds))).Concat(moves.SelectMany(m => FamiliesOf(c, m)));
        return new(s.Id, "race", c.RaceSkills.TierOfStage[stage], s.Pays switch { "will" => "will", "motes" => "magic", "resonance" => "astral", _ => "none" }, move?.Tags ?? s.Tags, Sorted(families), s.Rallies is not null || s.Boost is not null || s.Stance is not null ? Buckets.Battle : Buckets.Race)
        { Moves = moves, Parts = parts, Race = s.Race, Form = s.Form };
    }

    /// <summary>A general skill of the catalog that the game doesn't have yet. It is made of the same blocks.</summary>
    public static SkillTraits Of(ContentSet c, GeneralSkillDef s)
    {
        List<TraitMove> moves = GeneralSkills.Technique(c, s, "") is { } plan ? [OfTechnique(c, plan, s.RestSeconds)] : GeneralSkills.Spell(c, s) is { } spell ? [OfSpell(c, spell)] : MovesOf(c, s, s.Pays is null ? null : RaceSkills.Plan(c, s)); var parts = PartsOf(c, s);
        void Bonus(string stat, double amount, string? against = null) { if (amount > 0) parts.Add(new() { Does = "bonus", Stat = stat, Amount = amount, Against = against }); }
        Bonus("critical", s.Aims?.Chance ?? 0); Bonus("haste", s.HeavyFaster); Bonus("damage", s.After?.Deals ?? 0, s.After?.Tag); Bonus("speed", s.After?.Moves ?? 0); Bonus("critical", s.WeakSpots); Bonus("damage", s.InTheWild?.Deals ?? 0, "wild"); Bonus("speed", s.InTheWild?.Moves ?? 0, "wild"); Bonus("speed", s.SprintsFaster); Bonus("haste", s.CastsFaster); Bonus("motes", s.MotesFaster); Bonus("core", s.CoreMore); if (s.Combo is { } combo) parts.Add(new() { Does = "bonus", Stat = "cost", Flat = combo.Motes }); Bonus("damage", s.KeepsWord?.Deals ?? 0, "promised"); if (s.BloodPact is { } blood) { Bonus("damage", blood.Deals, "blood"); parts.Add(new() { Does = "convert", From = "health", To = "motes", Amount = 1 / blood.PerMote / c.Config.Spec.StartStats.Average.Core }); } foreach (var tag in s.Resists?.Tags ?? []) Bonus("takes_less", 1 - s.Resists!.Takes, tag);
        // Of an oath, the best case: nobody is ever near, and every spell is the one of a single aspect that gains the most.
        Bonus("damage", s.Alone?.Deals ?? 0, "alone"); Bonus("will", s.Alone?.Drive ?? 0, "alone"); if (s.PureLevels > 0) Bonus("damage", PureMost(c, s), "single_aspect");
        if (s.FoesDealLess > 0) moves = [.. moves.Select(m => m with { While = [.. m.While, new() { Does = "bonus", Stat = "takes_less", Amount = s.FoesDealLess }], LastsSeconds = Math.Max(m.LastsSeconds, s.Rallies?.Seconds ?? 0) })];
        var families = BlocksOf(s).SelectMany(b => BlockFamilies.GetValueOrDefault(b) ?? []).Concat(EffectFamilies(c, s.Effects)).Concat(moves.SelectMany(m => FamiliesOf(c, m))).Concat(parts.SelectMany(p => FamiliesOf(c, p)));
        return new(s.Id, "skill", s.Tier, s.Technique is not null || s.Pays == "will" ? "will" : s.Pays == "motes" || s.Weave is not null || s.Costs > 0 ? "magic" : "none", [.. s.CatalogTags.Union(s.Tags)], Sorted(families), s.Bucket == "battle_state" ? Buckets.Battle : Buckets.Skill) { Moves = moves, Parts = parts };
    }

    private static double PureMost(ContentSet c, GeneralSkillDef pure) => c.GeneralSkills.Skills.Where(s => s.Weave is not null).Select(s => (Weave: s.Weave!, s.Tier)).Concat(c.Skills.Values.Where(s => s is { Weave: not null, Unlock: var by } && by?.Any(u => u.Race is not null) != true).Select(s => (Weave: s.Weave!, s.Tier))).Where(s => s.Weave.Shape is not ("ward" or "self" or "aura")).Max(s => OathSkills.PurerBy(c, s.Weave, s.Tier, pure.PureLevels, pure.PureMost));

    private static TraitMove OfSpell(ContentSet c, SpellPlan p) => new("motes", p.Motes, c.Config.Assumed.Combat.PlayerAttackIntervalSeconds)
    {
        Mark = p.Hit.Mark, Power = p.Hit.Total, AtOnce = p.Skill.HurtsOnly is null ? p.Each : 0, Statuses = p.Statuses, Everyone = p.Skill.Everyone, Shields = p.Gives, Heals = p.Heals, Drains = p.Hit.Drains,
        // What goes on through the first foe reaches all behind it.
        Jumps = p.Behind > 0 ? int.MaxValue : p.Hit.Jumps, JumpShare = p.Behind > 0 ? p.Behind : p.Hit.JumpShare,
    };

    private static List<TraitMove> MovesOf(ContentSet c, RaceSkillDef s, RaceMove? m)
    {
        if (m is null || s.OnlyIn == "water" || s.Repairs is { OnlyInPeace: true }) return []; var beat = c.Config.Assumed.Combat.PlayerAttackIntervalSeconds; var live = c.Config.Assumed.LiveCombat; var parts = new List<PassivePart>(); var lasts = 0.0;
        void While(string stat, double amount, double seconds) { parts.Add(new() { Does = "bonus", Stat = stat, Amount = amount }); lasts = Math.Max(lasts, seconds); }
        if (s.Rallies is { } r) { While("damage", r.Deals, r.Seconds); if (r.Takes > 0) While("takes_less", r.Takes, r.Seconds); } if (s.Primal is { } primal) While("damage", primal.Blows, primal.Seconds); if (s.Totem?.Spirits.Values.Select(x => x.Deals).DefaultIfEmpty(0).Max() is > 0 and var spirit) While("damage", spirit, s.Totem.Seconds); if (s.Boost is { } b) While("haste", b.Acts - 1, b.Seconds); if (s.Blade is { } blade) While("damage", blade.Share, blade.Seconds);
        var away = s.Phases is { WhenHit: false } p ? p.Seconds : s.Burrows?.Seconds ?? 0;   // nothing reaches it, and it reaches nothing
        return [new(m.Pays, m.Cost, Math.Max(beat, away))
        {
            Mark = m.Tags.FirstOrDefault(Weave.Valence.ContainsKey), Power = s.Power, AtOnce = m.Each * m.Times * (1 + m.Second), Statuses = m.Statuses, Everyone = s.Everyone, JumpShare = m.JumpShare, Jumps = m.JumpShare > 0 ? 1 : 0, Drains = s.GivesAway ? 0 : m.Drains, IgnoresArmor = s.IgnoresArmor ? 1 : 0,
            StaggerSeconds = s.Staggers ? live.StaggerSeconds : 0, Heals = s.Patch is null ? 0 : m.Gives, HealsOver = s.Patch?.Seconds ?? 0, Shields = s.Shield ? m.Gives : 0, WardHits = s.Ward?.Hits ?? 0, While = parts, LastsSeconds = Math.Max(lasts, s.Ward?.Seconds ?? 0), WaitSeconds = s.RestSeconds, AwaySeconds = away,
        }];
    }

    private static List<PassivePart> PartsOf(ContentSet c, RaceSkillDef s)
    {
        var parts = new List<PassivePart>(); var start = c.Config.Spec.StartStats.Average; var gap = c.Config.Assumed.Combat.CreatureAttackIntervalSeconds; var beat = c.Config.Assumed.Combat.PlayerAttackIntervalSeconds;
        void Bonus(string stat, double? amount, double below = 0, string? against = null, double flat = 0) { if (amount is > 0 || flat > 0) parts.Add(new() { Does = "bonus", Stat = stat, Amount = amount ?? 0, Below = below, Against = against, Flat = flat }); }
        void Save(double health, double seconds) => parts.Add(new() { Does = "save", Amount = health, GapSeconds = seconds });
        // The best case for its bearer: the foe it hates, its post, a full hoard. What holds then holds always.
        Bonus("damage", s.Deals?.More * (s.Deals?.Against == "wounded" ? s.Deals.Below : 1), against: s.Deals?.Against); Bonus("damage", s.Post?.Deals); Bonus("damage", s.BlowsMore); Bonus("damage", s.Siege?.Deals); Bonus("damage", s.Spells is { } x ? Math.Max(x.More, x.Most) : null); Bonus("damage", s.Stores?.NextWeave);
        Bonus("takes_less", s.Post?.Takes); Bonus("takes_less", s.Cover?.Takes); Bonus("takes_less", s.Sheds?.Takes, s.Sheds?.Below ?? 0); Bonus("armor", s.ArmorMore); Bonus("health", s.HealthMore); Bonus("health", s.Grows?.Most); Bonus("healing", s.HealingTaken - 1); Bonus("leech", s.Frenzy?.Drains, s.Frenzy?.Below ?? 0); Bonus("cost", 0, flat: s.Cheaper?.Motes ?? 0); Bonus("cost", s.MotesLess); Bonus("damage", s.Flanks); Bonus("damage", s.OwnGear?.Most); Bonus("takes_less", s.Dulls?.Most); Bonus("avoid", s.MissedStill is { } m1 ? 1.0 / m1.Every : 0); Bonus("takes_less", 1 - s.SpellsTaken, against: "magic");
        if (s.KillMends > 0) parts.Add(new() { Does = "trigger", On = "kill", Gives = "health", Amount = s.KillMends }); if (s.Stillness is { HealthPerSecond: > 0 } still) parts.Add(new() { Does = "mend", Amount = still.HealthPerSecond });
        if (s.Mends is { In: null } m) parts.Add(new() { Does = "mend", Amount = m.PerSecond }); if (s.Roots is { } roots) parts.Add(new() { Does = "mend", Amount = roots.InFight });
        if (s.Aura is { } aura) parts.Add(new() { Does = "aura", Amount = aura.Power });
        if (s.Reflects is { Only: null } back) parts.Add(new() { Does = "trigger", On = "hurt", Gives = "reflect", Amount = back.Share, GapSeconds = c.Gauntlet.Triggers.LeastGapSeconds });
        if (s.Answers is { } answer) parts.Add(new() { Does = "trigger", On = "hurt", Gives = answer.Power > 0 ? "damage" : "status", Status = answer.Status, Amount = answer.Power, GapSeconds = gap });
        if (s.EveryBlow is { } nth) parts.Add(new() { Does = "trigger", On = "hit", Gives = "status", Status = nth.Status, GapSeconds = nth.Every * beat });
        if (s.HealthPerMote > 0) parts.Add(new() { Does = "convert", From = "health", To = "motes", Amount = 1 / s.HealthPerMote / start.Core });
        if (s.Drinks is { } drinks) parts.Add(new() { Does = "trigger", On = "kill", Gives = "will", Amount = drinks.Will }); if (s.Feeds is { InFight: > 0 } feeds) parts.Add(new() { Does = "trigger", On = "kill", Gives = "health", Amount = feeds.InFight });
        if (s.Rise is { } rise) Save(rise.Health, double.PositiveInfinity); if (s.Holds is { } holds) Save(0.01, holds.Seconds); if (s.Saves is { } saves) Save(saves.Health, double.PositiveInfinity); if (s.UndoesHits > 0) Save(0.01, double.PositiveInfinity);
        return parts;
    }

    // ---- birthrights ------------------------------------------------------------------------------------------------

    /// <summary>Hollow Core on the move, against the flow of a Core: more than any cast needs.</summary>
    private const double FreshPlaces = 20;

    /// <summary>The birthrights that the game can deal and those that only their rules know (<see cref="GiftPowers"/>), before they awaken. Null for one without rules.</summary>
    public static SkillTraits? Of(ContentSet c, BirthrightDef b)
    {
        double V(string name) => b.Values[name]; var own = c.Config.Assumed.Birthrights;
        PassivePart Bonus(string stat, double amount) => new() { Does = "bonus", Stat = stat, Amount = amount };
        // Techniques at half power once more: as if all blows dealt that much more, which is the best case.
        TraitMove[] moves = b.Id == "hundred_hands" ? [new(null, 0, 0.25) { While = [Bonus("damage", V("share"))], LastsSeconds = V("seconds"), WaitSeconds = V("waitSeconds") }] : [];
        (string[] kinds, PassivePart[] parts)? made = b.Id switch
        {
            "second_wind" => (new[] { Families.Trigger, Families.Heal }, new[] { new PassivePart { Does = "trigger", On = "low_health", Below = V("belowHp"), Gives = "health", Amount = V("heal"), OnceAFight = true, GapSeconds = c.Gauntlet.DeathSaveSeconds } }),
            "momentum" => ([Families.Trigger, Families.Damage], [Bonus("haste", V("maxStacks") * own.MomentumPerStack)]),
            "grudgebearer" => ([], [Bonus("will", V("willMultiplier") - 1)]), "duelists_call" => ([Families.Damage], [Bonus("damage", V("eachOther") - 1)]),
            "second_skin" => ([Families.Shield], [Bonus("takes_less", V("resist"))]), "lucky_break" => ([Families.Shield], [Bonus("avoid", V("chance") * V("damage"))]),
            "borrowed_time" => ([Families.DeathSave], [new() { Does = "save", Amount = 0.01, GapSeconds = V("seconds") }]), "stubborn_heart" => ([Families.DeathSave], []), "read_the_blade" => ([Families.Reveal, Families.Shield], []), "keen_nose" => ([Families.Reveal], []),
            "fleetfoot" => ([Families.Movement], [Bonus("speed", V("speedMultiplier") - 1)]), "featherstep" or "anchor_point" or "blink" or "swap" => ([Families.Movement], []), "rewind" => ([Families.Movement, Families.Heal], []),
            // Rules only. A chosen critical blow a day is too little to show in a practice fight, and seconds that good things last longer belong to those things.
            "steady_hands" => ([], [Bonus("critical", V("moving"))]), "unbroken" => ([Families.Control], []), "hundred_hands" => ([Families.Trigger, Families.Damage], []), "loaded_dice" => ([Families.Damage], []), "iron_gut" => ([], []),
            "thick_blood" => ([Families.Shield], [.. new[] { "bleed", "poison" }.Select(x => new PassivePart { Does = "bonus", Stat = "takes_less", Amount = V("less"), Against = x })]), "slow_hourglass" => ([Families.Heal, Families.Shield, Families.Control], []),
            "mote_sight" => ([Families.Reveal], []), "backlash_ward" or "fault_line" => ([], []), "spell_thief" => ([Families.Copy], []), "leyline_child" => ([], [Bonus("motes", V("flow") - 1)]),
            "thrifty_weave" => ([], [new() { Does = "bonus", Stat = "cost", Flat = V("less") }]),
            // The best case: it walks to a fresh place often enough that motes never run out, so only the smaller pool is left to feel.
            "hollow_core" => ([Families.Conversion], [Bonus("core", V("share") - 1), Bonus("motes", FreshPlaces)]),
            "echo_hearing" or "danger_sense" or "treasure_nose" => ([Families.Reveal], []), "old_soul" or "appraisers_eye" or "second_chance" or "crossroads" => ([], []),
            // What helps only others, such as an order or motes that come back faster, does nothing in a practice fight alone.
            "threshold" => ([Families.Movement], []), "commanders_voice" => ([Families.Damage, Families.Movement], []), "mender" => ([Families.Heal], []), "living_workshop" => ([], [Bonus("damage", V("perLevel") * V("levels"))]),
            "silver_tongue" or "kindred_spirit" or "familiar_face" or "spirit_speaker" or "steady_forge" or "brewers_instinct" or "gentle_hands" or "masterwork_spark" or "green_thumb" or "hearthkeeper" => ([], []),
            _ => b.Playable ? ([], []) : null,
        };
        return made is not var (kinds, parts) ? null : new(b.Id, "birthright", "unique", "none", [], Sorted(kinds.Concat(parts.SelectMany(p => FamiliesOf(c, p)))), Buckets.Birthright) { Moves = moves, Parts = parts };
    }

    /// <summary>Everything the game or its rules have, in a fixed order: general skills, those that only their rules know, race skills, birthrights.</summary>
    public static IReadOnlyList<SkillTraits> All(ContentSet c) => [.. c.Skills.Values.Where(s => !c.GeneralSkills.ById.ContainsKey(s.Id)).Select(s => Of(c, s)), .. c.GeneralSkills.Skills.Select(s => Of(c, s)), .. c.RaceSkills.Skills.Select(s => Of(c, s)), .. c.Birthrights.Values.Select(b => Of(c, b)).OfType<SkillTraits>()];
}
