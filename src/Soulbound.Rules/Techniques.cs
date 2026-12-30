using System.Text.Json.Serialization;

namespace Soulbound.Rules;

// Battle Will tab, "Techniques": a form (the motion) that carries intents (what the Will does). Every number is in will.json. The played game uses it through LiveWill.cs; the simulator doesn't.

public sealed class WillSet
{
    public int SchemaVersion { get; set; }
    public Dictionary<string, WillForm> Forms { get; set; } = [];
    public Dictionary<string, IntentDef> Intents { get; set; } = [];
    /// <summary>The power of a technique with one, two or three intents, and the Will rank it takes to build it.</summary>
    public double[] PowerByIntents { get; set; } = [];
    public int[] RankByIntents { get; set; } = [];
    /// <summary>How often a technique has to land before it is kept as a skill.</summary>
    public int SavedAfter { get; set; }
    /// <summary>The intents each weapon family favors, and what a technique made only of those costs less.</summary>
    public Dictionary<string, string[]> Favored { get; set; } = [];
    public double FavoredLess { get; set; }
    /// <summary>The most that anything takes off a price (Skill Interactions, hard caps).</summary>
    public double MostOff { get; set; }
    /// <summary>What today's Will skills are as techniques. It changes nothing about what they do or cost.</summary>
    public Dictionary<string, WillTechnique> Skills { get; set; } = [];
    public ProficiencyRules Proficiency { get; set; } = new();
    public DisciplineRules Discipline { get; set; } = new();
    public WillGains Gains { get; set; } = new();
    public WillRaces Races { get; set; } = new();
    public SurgeRules Surge { get; set; } = new();
    public PressureRules Pressure { get; set; } = new();
    public WeaponImbuing Imbuing { get; set; } = new();
    public HybridRules Hybrid { get; set; } = new();
    /// <summary>The Will rank a technique takes: what its form and the number of its intents ask for.</summary>
    public int RankFor(WillTechnique t) => Math.Max(Forms[t.Form].Rank, RankByIntents[t.Intents.Length - 1]);

    /// <summary>Whether a technique can be made at all: a known form, and one to three different intents.</summary>
    public bool Fits(WillTechnique t) => Forms.ContainsKey(t.Form) && t.Intents.Length >= 1 && t.Intents.Length <= PowerByIntents.Length && t.Intents.All(Intents.ContainsKey) && t.Intents.Distinct().Count() == t.Intents.Length;

    public bool Favors(string family, WillTechnique t) => Favored.TryGetValue(family, out var likes) && t.Intents.All(likes.Contains);

    /// <summary>What a technique does and costs. <paramref name="power"/> is a catalog skill's own; without it, that of a built one. <paramref name="family"/> is the weapon's. <paramref name="favorsAll"/>: see <see cref="GeneralPowers.FavorsAll"/>.</summary>
    public TechniquePlan Plan(WillConfig prices, WillTechnique t, string family, double? power = null, bool favorsAll = false)
    {
        var form = Forms[t.Form]; var whole = power ?? PowerByIntents[t.Intents.Length - 1]; var all = t.Intents.Select(i => Intents[i]).ToList(); var less = favorsAll || Favors(family, t) ? FavoredLess : 0;
        double Price(double full) => full <= 0 ? 0 : Math.Max(1, Math.Max(full * (1 - MostOff), full - less));
        var stance = form.Lasts; var landing = stance ? 0 : Math.Max(0, whole - form.PowerLess) * form.Times * form.Share; var bleeds = landing * all.Sum(i => i.Bleeds);
        return new(t, stance ? 0 : Price(Formulas.WillCost(prices, whole)), stance ? all.Sum(i => i.WillPerSecond) : 0, landing, (landing - bleeds) / form.Hits, form.Hits, bleeds)
        {
            Everyone = form.Everyone, Meters = form.Meters, Degrees = form.Degrees, WithinSeconds = form.WithinSeconds, Staggers = all.Any(i => i.Staggers), BreaksGuard = all.Any(i => i.BreaksGuard), CutsSpells = all.Any(i => i.Cuts),
            IgnoresArmor = all.Max(i => i.IgnoresArmor), Reach = all.Max(i => i.Reach), Wards = t.Form is "counter" || stance ? all.Max(i => i.Wards) : 0, Sooner = all.Max(i => i.Sooner), SteadySeconds = all.Max(i => i.SteadySeconds), Faster = stance ? all.Max(i => i.StanceFaster) : 0,
        };
    }

    internal static void Check(ContentSet c, List<string> errs)
    {
        var w = c.Will; string[] categories = [.. c.Races.Values.Select(r => r.Category).Distinct()]; string[] tiers = [.. c.Config.Spec.Items.Loot.Keys];
        void Known(string what, IEnumerable<string> ids, Func<string, bool> known) { foreach (var id in ids.Where(id => !known(id))) errs.Add($"will: unknown {what} '{id}'"); }
        if (w.PowerByIntents.Length != w.RankByIntents.Length || w.PowerByIntents.Length == 0) errs.Add("will: every number of intents needs its power and its rank");
        foreach (var (id, t) in w.Skills) { if (!w.Fits(t)) errs.Add($"will: '{id}' is no technique"); if (!c.Skills.TryGetValue(id, out var s) || s.System != "will") errs.Add($"will: '{id}' is no Will skill"); }
        foreach (var (id, f) in w.Forms) { if (f.Hits < 1 || f.Share <= 0 || f.Times <= 0) errs.Add($"will: form '{id}' lands nothing"); if (!c.Strings.ContainsKey($"form_of_will.{id}.name")) errs.Add($"will: no name for the form '{id}'"); }
        foreach (var (id, _) in w.Intents) if (!c.Strings.ContainsKey($"intent.{id}.name")) errs.Add($"will: no name for the intent '{id}'");
        foreach (var (id, i) in w.Intents) if (i.WillPerSecond <= 0) errs.Add($"will: '{id}' costs nothing in a stance");
        Known("intent", w.Favored.Values.SelectMany(x => x), w.Intents.ContainsKey); Known("weapon family", w.Favored.Keys, f => c.Gear.Values.Any(g => g.Family == f) || f == "shields");
        foreach (var family in c.Gear.Values.Where(g => g.Slot == "weapon").Select(g => g.Family).Distinct().Where(f => !w.Favored.ContainsKey(f))) errs.Add($"will: no favored intents for '{family}'");
        Known("race category", w.Discipline.Most.Keys.Concat(w.Races.Drive.Keys).Concat(w.Races.WillPerKill.Keys).Concat(w.Races.Fearless).Concat(w.Races.NeverFades).Concat(w.Races.NoBody), categories.Contains);
        Known("race", w.Races.StartsWith.Keys.Concat(w.Hybrid.NeverDivided), c.Races.ContainsKey); Known("creature tier", w.Discipline.ByTier.Keys.Concat(w.Gains.StrongerFoeTiers).Concat(w.Pressure.Tiers), tiers.Contains);
        foreach (var tier in tiers.Where(t => !w.Discipline.ByTier.ContainsKey(t))) errs.Add($"will: no Discipline to cut the spells of tier '{tier}'");
        Known("armor", w.Gains.Armor.Keys, k => c.Gear.TryGetValue(k, out var g) && g.Slot == "armor"); Known("intent", w.Gains.Armor.Values.SelectMany(g => g.Intents), w.Intents.ContainsKey);
        Known("form of a race", w.Discipline.SpeechForms, id => c.Races.Values.Any(r => r.Forms.Exists(f => f.Id == id)));
    }
}

public sealed class WillForm
{
    /// <summary>How much of the power each foe takes, whether it hits everyone in reach, and in how many hits it lands.</summary>
    public double Share { get; set; } = 1;
    public bool Everyone { get; set; }
    public int Hits { get; set; } = 1;
    public double Times { get; set; } = 1;
    /// <summary>Power given up for the way it covers.</summary>
    public double PowerLess { get; set; }
    public double Meters { get; set; }
    public double Degrees { get; set; }
    /// <summary>Only so soon after a block or a parry.</summary>
    public double WithinSeconds { get; set; }
    /// <summary>It lands no blow of its own. It lasts until it is ended, and each of its intents takes Will every second.</summary>
    public bool Lasts { get; set; }
    public int Rank { get; set; } = 1;
    /// <summary>It works at a distance, so it is no melee.</summary>
    public bool Ranged { get; set; }
    /// <summary>Seconds between its hits, or that it flies for its whole way.</summary>
    public double Seconds { get; set; }
    /// <summary>How wide it is, in meters.</summary>
    public double Wide { get; set; }
}

public sealed class IntentDef
{
    /// <summary>How much of the power bleeds out instead of landing at once.</summary>
    public double Bleeds { get; set; }
    /// <summary>It can end a spell that is being cast. See <see cref="WillArts.CutsSpell"/>.</summary>
    public bool Cuts { get; set; }
    public bool Staggers { get; set; }
    public bool BreaksGuard { get; set; }
    public double IgnoresArmor { get; set; }
    /// <summary>Meters more.</summary>
    public double Reach { get; set; }
    /// <summary>What it takes off the next blow in a counter, or off every blow while a stance lasts.</summary>
    public double Wards { get; set; }
    /// <summary>Seconds that the next action starts sooner.</summary>
    public double Sooner { get; set; }
    /// <summary>No stagger and no fear during the move and for this long after it.</summary>
    public double SteadySeconds { get; set; }
    /// <summary>How much faster ordinary blows come in a stance.</summary>
    public double StanceFaster { get; set; }
    /// <summary>Will that it takes every second in a stance. A favored intent doesn't make it cheaper: the discount is made for what a blow costs.</summary>
    public double WillPerSecond { get; set; }
}

/// <summary>A form and its intents. The order of the intents means nothing.</summary>
public sealed class WillTechnique
{
    public string Form { get; set; } = "";
    public string[] Intents { get; set; } = [];
    /// <summary>The same for the same technique, however its intents are ordered.</summary>
    [JsonIgnore] public string Id => $"{Begins}{Form}:{string.Join("+", Intents.Order(StringComparer.Ordinal))}";
    private const string Begins = "tech:";

    /// <summary>Whether this is the id of a technique that a player built, and no skill of the catalog.</summary>
    public static bool IsBuilt(string id) => id.StartsWith(Begins, StringComparison.Ordinal);
    /// <summary>The parts of a built technique's id, whether or not they fit together. Null for every other id.</summary>
    public static WillTechnique? Of(string id) => IsBuilt(id) && id[Begins.Length..].Split(':') is [var form, var intents] ? new() { Form = form, Intents = intents.Split('+') } : null;
}

/// <summary>All that one use of a technique does. <see cref="Power"/> is what each foe it reaches takes in all: <see cref="Hits"/> times <see cref="PerHit"/>, and what bleeds. Only the first hit builds Will or sets off a trigger.</summary>
public sealed record TechniquePlan(WillTechnique Technique, double Will, double WillPerSecond, double Power, double PerHit, int Hits, double Bleeds)
{
    public bool Everyone { get; init; }
    public double Meters { get; init; }
    public double Degrees { get; init; }
    public double WithinSeconds { get; init; }
    public bool Staggers { get; init; }
    public bool BreaksGuard { get; init; }
    public bool CutsSpells { get; init; }
    public double IgnoresArmor { get; init; }
    public double Reach { get; init; }
    public double Wards { get; init; }
    public double Sooner { get; init; }
    public double SteadySeconds { get; init; }
    public double Faster { get; init; }
}

public sealed class ProficiencyRules { public double AffinityPerPoint { get; set; } public double PowerAtMost { get; set; } }
public sealed class DisciplineRules
{
    public int Surge { get; set; }
    /// <summary>Race categories that stop below 5, until one of these forms gives them speech.</summary>
    public Dictionary<string, int> Most { get; set; } = [];
    public string[] SpeechForms { get; set; } = [];
    /// <summary>What it takes to cut the spell of a creature, which has no weave.</summary>
    public Dictionary<string, int> ByTier { get; set; } = [];
}
public sealed class WillGains
{
    public double GuardedAlly { get; set; }
    public double StrongerFoePerSecond { get; set; }
    public int StrongerFoeLevels { get; set; }
    public string[] StrongerFoeTiers { get; set; } = [];
    public double StrongerFoeMeters { get; set; }
    public double Frightened { get; set; }
    /// <summary>By the kind of armor worn: the Will that landing a technique with one of these intents gives.</summary>
    public Dictionary<string, ArmorGain> Armor { get; set; } = [];
}
public sealed class ArmorGain { public string[] Intents { get; set; } = []; public double Will { get; set; } }
public sealed class WillRaces
{
    public Dictionary<string, double> Drive { get; set; } = [];
    public Dictionary<string, double> WillPerKill { get; set; } = [];
    public string[] Fearless { get; set; } = [];
    public string[] NeverFades { get; set; } = [];
    public Dictionary<string, double> StartsWith { get; set; } = [];
    /// <summary>No body for techniques or Surge. Their pressure still works.</summary>
    public string[] NoBody { get; set; } = [];
}
public sealed class SurgeRules
{
    public int Rank { get; set; }
    public double Seconds { get; set; }
    public double Damage { get; set; }
    public double Speed { get; set; }
    /// <summary>From this rank half a meter buys half a Surge, and so many follow each other.</summary>
    public int HalfRank { get; set; }
    public Dictionary<int, int> InRow { get; set; } = [];
    public double RestSeconds { get; set; }
}
public sealed class PressureRules
{
    public double FromShare { get; set; }
    public double Meters { get; set; }
    public double MetersFar { get; set; }
    public int FarRank { get; set; }
    public string[] Tiers { get; set; } = [];
    public double HesitateSeconds { get; set; }
    public double FleeSeconds { get; set; }
    public double FleeBelowHealth { get; set; }
    public double ClashLead { get; set; }
    public int FearlessRank { get; set; }
    public double FearlessAbove { get; set; }
}
public sealed class WeaponImbuing { /* after how long a severing technique lands that begins while its foe casts */ public double StrikesCastersInSeconds { get; set; } public int Rank { get; set; } public double Will { get; set; } public double Seconds { get; set; } public int AlwaysRank { get; set; } public double CutsFarMeters { get; set; } /* how long a caster is thrown off by a cut */ public double CutSeconds { get; set; } }
public sealed class HybridRules
{
    public int DividedFromRank { get; set; }
    public int UndividedRank { get; set; }
    public double DriveLost { get; set; }
    public double StabilityLost { get; set; }
    public double AboveWill { get; set; }
    public string[] NeverDivided { get; set; } = [];
    public string CarrySkill { get; set; } = "";
    /// <summary>The most power of a technique that carries a weave, and of a Unison Art.</summary>
    public double CarryMost { get; set; }
    public double ArtMost { get; set; }
    public string UnisonSkill { get; set; } = "";
    public double UnisonTimes { get; set; } = 1;
    public int UnisonControl { get; set; }
    /// <summary>A foe this many levels below the player still counts for the deeds of Spellblade and Unison.</summary>
    public int LevelsBelow { get; set; }
}
