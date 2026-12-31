using System.Text.Json.Serialization;

namespace Soulbound.Rules;

// Numbers tab, "Quests and raids", and the NPCs section of the Factions tab. Which quests there are and every number is in quests.json; what people say is in strings.en.json.

/// <summary>Foes who stand somewhere for one quest, and only while it is held.</summary>
public sealed class QuestFoes
{
    public string Id { get; set; } = "";
    public string Creature { get; set; } = "";
    public int Count { get; set; } = 1;
    public string At { get; set; } = "";
    /// <summary>They mind their own business until someone strikes them.</summary>
    public bool Waits { get; set; }
    /// <summary>For an errand, the level the seed gave them.</summary>
    [JsonIgnore] public int Level { get; set; } = 1;
}

/// <summary>One of the ways to finish a step.</summary>
public sealed class WayDef
{
    public string Id { get; set; } = "";
    /// <summary>beat, spare, use, talk, hand, ask, bring or raid. See <see cref="LiveCombat"/>, where each is done.</summary>
    public string Does { get; set; } = "";
    /// <summary>The foes it is about. A way without a fight sends them off when it is done.</summary>
    public string? Foes { get; set; }
    /// <summary>How many must be let go (spare), or how much of a material to hand over.</summary>
    public int Count { get; set; }
    /// <summary>Places to use, or the one to bring somebody to.</summary>
    public string[] At { get; set; } = [];
    /// <summary>The person or voice to talk to, hand something to or bring along.</summary>
    public string? With { get; set; }
    /// <summary>Everybody who has to be asked.</summary>
    public string[] Who { get; set; } = [];
    /// <summary>The place that makes it this way and not the shorter one.</summary>
    public string? Via { get; set; }
    public string? Size { get; set; }
    /// <summary>The only manner that works, where the way says so itself, such as a lie.</summary>
    public string? Manner { get; set; }
    public string? Material { get; set; }
    public int Coin { get; set; }
    public bool Night { get; set; }
    /// <summary>Minutes of play before it is too late for this way.</summary>
    public double Minutes { get; set; }
    /// <summary>Foes who won't sit still for it.</summary>
    public string? Rouses { get; set; }
    /// <summary>With this way the later steps aren't needed.</summary>
    public bool Ends { get; set; }
    /// <summary>"liked" or "punished" by the giver's faction, or null.</summary>
    public string? Style { get; set; }
    /// <summary>A lost thing goes back to its owner.</summary>
    public bool Returns { get; set; }
    public string[] Tags { get; set; } = [];

    /// <summary>Nobody has to be fought for it.</summary>
    [JsonIgnore] public bool Peaceful => Does is not ("beat" or "spare" or "raid");

    /// <summary>The same way with the people of a town in it.</summary>
    internal WayDef Filled(string? with, string[] who, string? material) { var w = (WayDef)MemberwiseClone(); (w.With, w.Who, w.Material) = (with, who, material); return w; }
}

public sealed class QuestStep { public List<WayDef> Ways { get; set; } = []; }

/// <summary>One of the two ways a quest can end, picked near the end: at a place, or with a person. Without either, it is picked with the giver.</summary>
public sealed class EndingDef
{
    public string Id { get; set; } = "";
    public string? At { get; set; }
    public string? With { get; set; }
    public string? Style { get; set; }
    public bool Returns { get; set; }
    public string[] Tags { get; set; } = [];
}

public sealed class QuestDef
{
    public string Id { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Giver { get; set; } = "";
    /// <summary>Where it happens. The danger there sets its tier.</summary>
    public string Region { get; set; } = "sunfields";
    /// <summary>A small task: one step, no choice, and for anyone the faction isn't hostile to.</summary>
    public bool Small { get; set; }
    /// <summary>Only offered while a raid is on its way.</summary>
    public bool Raid { get; set; }
    public List<QuestFoes> Foes { get; set; } = [];
    public List<QuestStep> Steps { get; set; } = [];
    public List<EndingDef> Endings { get; set; } = [];
    /// <summary>For an errand, what the seed made it from, and its danger tier.</summary>
    [JsonIgnore] public TownErrand? From { get; init; }
    [JsonIgnore] public int Tier { get; init; }
    /// <summary>The town whose people ask for it.</summary>
    [JsonIgnore] public string Town => From?.Town ?? People.TownHome;
}

public sealed class QuestRules
{
    public int Held { get; set; }
    public int Quests { get; set; }
    public int Tasks { get; set; }
    /// <summary>What a quest pays, and what it is worth to the faction, by tier.</summary>
    public int[] Coin { get; set; } = [];
    public double[] Standing { get; set; } = [];
    public int TaskCoin { get; set; }
    public double TaskStanding { get; set; }
    public double Liked { get; set; }
    public double Punished { get; set; }
    /// <summary>How much more a kept promise is worth to the faction.</summary>
    public double Promise { get; set; }
    public double Failed { get; set; }
    public double Broken { get; set; }
    /// <summary>Base weights of the affinity events.</summary>
    public double Weight { get; set; }
    public double TaskWeight { get; set; }
    public double PromiseWeight { get; set; }
    /// <summary>Health of somebody who is brought along, for each tier.</summary>
    public double CompanionHealth { get; set; }
    public RaidRules Raids { get; set; } = new();
}

public sealed class QuestSet
{
    public int SchemaVersion { get; set; }
    public QuestRules Rules { get; set; } = new();
    /// <summary>Those who only speak in a quest, for a whole band.</summary>
    public List<PersonDef> Voices { get; set; } = [];
    public List<QuestDef> Quests { get; set; } = [];
    /// <summary>What the people of the other towns ask for.</summary>
    public ErrandSet Towns { get; set; } = new();
    public BountyRules Bounties { get; set; } = new();

    private Dictionary<string, QuestDef>? _byId;
    /// <summary>Dawnwick's. For whatever a life may hold, ask <see cref="Rules.Quests.Of"/>.</summary>
    [JsonIgnore] public IReadOnlyDictionary<string, QuestDef> ById => _byId ??= Quests.ToDictionary(q => q.Id);
}

/// <summary>A quest this life has taken on.</summary>
public sealed class HeldQuest
{
    public required string Id { get; init; }
    public bool Promised { get; init; }
    /// <summary>The person it makes something up to. Such work pays nothing else.</summary>
    public string? For { get; init; }
    /// <summary>The step it is at. Past the last one, only the choice is left.</summary>
    public int Step { get; internal set; }
    /// <summary>When that step began, in minutes of play.</summary>
    public double Since { get; internal set; }
    /// <summary>What has been done of the step so far, and with whom: "way:part".</summary>
    public HashSet<string> Parts { get; } = [];
    /// <summary>The ways that finished the steps.</summary>
    public List<string> Ways { get; } = [];
    /// <summary>The day each talk was last tried.</summary>
    public Dictionary<string, int> Tried { get; } = [];
    /// <summary>What is left of the one brought along. 0 while nobody is.</summary>
    public double Health { get; internal set; }
}

/// <summary>Everything about quests that belongs to one life.</summary>
public sealed class QuestBook
{
    public List<HeldQuest> Held { get; } = [];
    /// <summary>How often each was finished.</summary>
    public Dictionary<string, int> Done { get; } = [];
    /// <summary>The day each faction last paid for one.</summary>
    public Dictionary<string, int> Paid { get; } = [];
    /// <summary>The day of the list on the board, and what was on it.</summary>
    public int BoardDay { get; internal set; } = -1;
    public List<string> Board { get; } = [];
    /// <summary>Quest foes who have given what they had, "quest:foes:number". They never give it twice.</summary>
    public HashSet<string> Emptied { get; } = [];
    /// <summary>The raid that is under way, and the day of the last one this life has seen the end of.</summary>
    public Raid? Raid { get; internal set; }
    public int LastRaid { get; internal set; } = -1;
    /// <summary>The day this life last took a small job while its giver's faction hunted it.</summary>
    public int HuntedDay { get; internal set; } = -1;
}

/// <summary>Why a quest can't be taken or a way can't be gone now, or that it can.</summary>
public enum QuestUse { Done, Full, Held, NotOffered, Standing, Mourning, NotNow, OnlyAtNight, NoCoin, NotEnough, TooLate, TriedToday, NotHere, OneADay, OnTheRoad, Oath }

public enum QuestEnding { Finished, Failed, Broken, Impossible }

/// <summary>What finishing or losing a quest came to.</summary>
public sealed record QuestResult(QuestDef Quest, QuestEnding How, string? Ending = null, int Coin = 0, bool PaidToday = false, EncounterSummary? Earned = null)
{
    /// <summary>The person it was to make something up to.</summary>
    public string? For { get; init; }
}

/// <summary>Reading quests. Nothing here changes a life except <see cref="Board"/>, which writes down what was drawn.</summary>
public static class Quests
{
    public static QuestDef Def(LifeState l, HeldQuest q) => Of(l, q.Id);
    /// <summary>A quest of Dawnwick, or an errand of another town in this life's world.</summary>
    public static QuestDef Of(LifeState l, string id) => Find(l, id) ?? throw new KeyNotFoundException(id);
    internal static QuestDef? Find(LifeState l, string id) => l.Content.Quests.ById.GetValueOrDefault(id) ?? (l.World is { } w ? l.Towns.Errands(l.Content, w.Seed).GetValueOrDefault(id) : null);
    /// <summary>Everything the people of the other towns could ask for in this life's world.</summary>
    public static IEnumerable<QuestDef> Everywhere(LifeState l) => l.World is { } w ? l.Towns.Errands(l.Content, w.Seed).Values : [];
    /// <summary>What is written about it: "name", "ask", "way.beat" and so on.</summary>
    public static string Words(LifeState l, QuestDef q, string key) => q.From is null ? l.Content.Strings.GetValueOrDefault($"quest.{q.Id}.{key}", key) : Errands.Words(l, q, key);
    public static string Words(LifeState l, string id, string key) => Words(l, Of(l, id), key);
    /// <summary>What there is to do in a town today, by the day of the world that <see cref="Board"/> was last asked for.</summary>
    public static IReadOnlyList<string> In(LifeState l, string town) => town == People.TownHome ? l.Quests.Board : l.Towns.Today(l, town);
    public static HeldQuest? Holds(LifeState l, string id) => l.Quests.Held.Find(q => q.Id == id);
    public static bool Choosing(LifeState l, HeldQuest q) => q.Step >= Def(l, q).Steps.Count;
    /// <summary>The ways that are still open for the step a quest is at.</summary>
    public static IEnumerable<WayDef> Open(LifeState l, HeldQuest q) => Choosing(l, q) ? [] : Def(l, q).Steps[q.Step].Ways.Where(w => MinutesLeft(l, q, w) > 0);
    public static double MinutesLeft(LifeState l, HeldQuest q, WayDef w) => w.Minutes <= 0 ? double.PositiveInfinity : Math.Max(0, q.Since + w.Minutes - l.PlayMinutes);

    /// <summary>It follows the danger of the place, and never lies more than one above the player's stage.</summary>
    public static int TierOf(LifeState l, QuestDef q) => Math.Clamp(Math.Min(q.From is null ? l.Content.Regions[q.Region].DangerTier : q.Tier, l.Stage + 1), 1, 5);

    public static PersonDef Giver(ContentSet c, QuestDef q) => c.People.ById[q.Giver];
    public static PersonDef Giver(LifeState l, QuestDef q) => People.Now(l, q.Giver);
    /// <summary>The person a way or an ending is with: somebody of the town, or a voice of the quest.</summary>
    public static PersonDef Voice(ContentSet c, string id) => c.People.ById.GetValueOrDefault(id) ?? c.Quests.Voices.Find(v => v.Id == id) ?? throw new KeyNotFoundException(id);
    public static string EndsWith(QuestDef q, EndingDef e) => e.With ?? q.Giver;

    /// <summary>Whether everything about it lies outside the walls, so that someone the town keeps out can do it.</summary>
    public static bool Outside(ContentSet c, QuestDef q)
    {
        bool Out(string id) => !c.People.ById.TryGetValue(id, out var p) || p.Outside || p.Home != q.Town;
        return q.Steps.TrueForAll(s => s.Ways.Exists(w => w.Does != "raid" && (w.With is null || Out(w.With)) && w.Who.All(Out)));
    }

    /// <summary>What the life has done so far, of the parts one way asks for.</summary>
    public static (int Done, int Of) Progress(LifeState l, HeldQuest q, WayDef w)
    {
        var foes = w.Foes is { } id ? Def(l, q).Foes.Find(f => f.Id == id) : null;
        return w.Does switch
        {
            "beat" => (q.Parts.Count(p => p.StartsWith($"{w.Foes}:")), foes!.Count),
            "spare" => (Math.Min(w.Count, Spared(q, w.Foes!)), w.Count),
            "use" => (w.At.Count(a => q.Parts.Contains($"{w.Id}:{a}")), w.At.Length),
            "ask" => (w.Who.Count(a => q.Parts.Contains($"{w.Id}:{a}")), w.Who.Length),
            _ => (0, 1),
        };
    }
    internal static int Spared(HeldQuest q, string foes) => q.Parts.Count(p => p.StartsWith($"{foes}:") && p.EndsWith(":let_go"));

    /// <summary>
    /// What the board shows on one day of the world: the same draw for everybody, less the quests this life has finished. It is drawn once a day and kept, so looking again changes nothing.
    /// </summary>
    public static IReadOnlyList<string> Board(LifeState l, ulong world, int day, bool raid)
    {
        var book = l.Quests; if (book.BoardDay == day) return book.Board;
        var set = l.Content.Quests; book.BoardDay = day; book.Board.Clear(); var state = world ^ (ulong)(day + 1) * 0x9E3779B97F4A7C15UL;
        ulong Next() { state += 0x9E3779B97F4A7C15UL; var z = state; z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL; z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL; return z ^ (z >> 31); }
        var order = set.Quests.Select(q => (q, by: Next())).ToList();
        foreach (var (small, most) in new[] { (false, set.Rules.Quests), (true, set.Rules.Tasks) })
            // A raid on its way is what everybody talks about, so the quest about it comes first.
            book.Board.AddRange(order.Where(o => o.q.Small == small && (small || !book.Done.ContainsKey(o.q.Id)) && (!o.q.Raid || raid) && Losses.CanBeDone(l, o.q)).OrderBy(o => o.q.Raid ? 0 : 1).ThenBy(o => o.by).Take(most).Select(o => o.q.Id));
        return book.Board;
    }

    /// <summary>Whether this life may take it on now, and why not.</summary>
    public static QuestUse MayTake(LifeState l, QuestDef q)
    {
        if (Holds(l, q.Id) is not null) return QuestUse.Held;
        if (!In(l, q.Town).Contains(q.Id)) return QuestUse.NotOffered;
        if (Losses.Mourns(l, Giver(l, q))) return QuestUse.Mourning;
        var tier = Reputation.TierOf(l, Giver(l.Content, q).Faction);
        if (q.Small ? !Reputation.TownOpen(l, q.Town) && !Outside(l.Content, q) || tier <= Tier.Hunted && !Outside(l.Content, q) : tier < Tier.Trusted) return QuestUse.Standing;
        if (tier <= Tier.Hunted && l.Quests.HuntedDay == People.DayOf(l)) return QuestUse.OneADay;   // the trader at the gate risks no more than that
        return l.Quests.Held.Count >= l.Content.Quests.Rules.Held ? QuestUse.Full : QuestUse.Done;
    }

    /// <summary>Whether its faction still pays today. It pays for one quest a day; small tasks always.</summary>
    public static bool Pays(LifeState l, QuestDef q) => q.Small || l.Quests.Paid.GetValueOrDefault(Giver(l.Content, q).Faction, -1) != People.DayOf(l);

    public static int CoinFor(LifeState l, QuestDef q) => q.Small ? l.Content.Quests.Rules.TaskCoin : l.Content.Quests.Rules.Coin[TierOf(l, q) - 1];

    /// <summary>What it is worth to the giver's faction, done like this.</summary>
    public static double StandingFor(LifeState l, QuestDef q, bool promised, IEnumerable<string?> styles)
    {
        var r = l.Content.Quests.Rules; var all = styles.ToHashSet(); var by = q.Small ? r.TaskStanding : r.Standing[TierOf(l, q) - 1];
        return by * (all.Contains("liked") ? r.Liked : 1) * (all.Contains("punished") ? r.Punished : 1) * (promised ? r.Promise : 1);
    }

    /// <summary>What a finished quest comes to: experience, affinity, the deeds it counts as, and standing. The coin is in the result, for whoever keeps the purse.</summary>
    public static (QuestResult End, List<(string Faction, double By)> Standing) Settle(LifeState l, QuestDef def, IReadOnlyCollection<string> done, EndingDef? ending, bool promised, bool owed = false)
    {
        var c = l.Content; var r = c.Quests.Rules; var giver = Giver(l, def); var ways = def.Steps.SelectMany(s => s.Ways).Where(w => done.Contains(w.Id)).ToList(); var book = l.Quests; var success = c.Config.Spec.Affinity.Outcome.Success;
        var pays = !owed && Pays(l, def); var coin = pays ? CoinFor(l, def) : 0; var worth = owed ? 0 : StandingFor(l, def, promised, ways.Select(w => w.Style).Append(ending?.Style));
        book.Done[def.Id] = book.Done.GetValueOrDefault(def.Id) + 1; if (def.From is not null) l.Towns.Does(l, def.Id); book.Board.Remove(def.Id);   // done is done for today. A small job can be drawn again on another day
        if (!def.Small && pays) book.Paid[giver.Faction] = People.DayOf(l);
        var tier = TierOf(l, def); var xp = LifeEngine.AddEvent(l, ways.SelectMany(w => w.Tags).Concat(ending?.Tags ?? []).ToList(), def.Small ? r.TaskWeight : r.Weight, 1, Formulas.Context("quest", def.Id, def.Region), success, tier).Xp;
        if (promised) { xp += LifeEngine.AddEvent(l, ["honesty", "social"], r.PromiseWeight, 1, Formulas.Context("promise", giver.Id, def.Region), success, tier).Xp; l.Bump(Counters.PromisesKept); }
        if (!def.Small) l.Bump(Counters.QuestsDone); if (ways.Exists(w => w.Returns) || ending?.Returns == true) l.Bump(Counters.LostThingsReturned);
        if (def.Kind is "rescue" or "escort") l.Bump(Counters.PeopleGuided); if (def.Kind == "rescue") Karma.Kindness(l);   // a person's life was saved
        if (!owed) People.Remember(l, giver, def.Small ? "task" : "quest"); var standing = Reputation.Deed(l, giver.Faction, worth);
        var earned = new EncounterSummary { Xp = xp, LevelsGained = LifeEngine.GainXp(l, xp) }; earned.NewSkills.AddRange(LifeEngine.CheckUnlocks(l));
        return (new QuestResult(def, QuestEnding.Finished, ending?.Id, coin, !pays && !owed, earned), standing);
    }
}
