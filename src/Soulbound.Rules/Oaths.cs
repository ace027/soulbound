using System.Text.Json.Serialization;

namespace Soulbound.Rules;

// Oaths, Quests, and Titles tab, "Oaths": a vow that limits a life in one way and strengthens it in another. The played game asks in LiveOaths.cs. The simulator uses none of it.

/// <summary>Everything in oaths.json.</summary>
public sealed class OathSet
{
    public int SchemaVersion { get; set; }
    /// <summary>How many a life can hold at once.</summary>
    public int Most { get; set; }
    /// <summary>In-game days of its own play that a life has to keep an oath, or it doesn't count as completed.</summary>
    public double KeptDays { get; set; }
    /// <summary>What an oath sworn later gives, against one sworn at birth.</summary>
    public double LaterShare { get; set; }
    /// <summary>The most that an oath of the last life boosts by, which Unbroken Oath carries over.</summary>
    public double CarriedAtMost { get; set; }
    /// <summary>What is left of the deed of a skill that an oath helps to.</summary>
    public double HalfDeed { get; set; }
    /// <summary>After a warning, a second press counts only this much later.</summary>
    public double AgainAfterSeconds { get; set; }
    /// <summary>A fight is left once the player is this far from where the last blow fell.</summary>
    public double RetreatMeters { get; set; }
    /// <summary>So long out of the sun, and the count of <see cref="OathAct.Daylight"/> starts over. Less than that only stops it.</summary>
    public double ShadeSeconds { get; set; }
    public OathBreaking Breaking { get; set; } = new();
    public List<OathDef> Oaths { get; set; } = [];
    private Dictionary<string, OathDef>? _byId;
    [JsonIgnore] public IReadOnlyDictionary<string, OathDef> ById => _byId ??= Oaths.ToDictionary(o => o.Id);
}

/// <summary>What breaking an oath on purpose costs, beside its bonus.</summary>
public sealed class OathBreaking
{
    public double Cruelty { get; set; }
    /// <summary>With these an oathbreaker never stands higher than <see cref="StandingAtMost"/>, for the rest of the life.</summary>
    public string[] Factions { get; set; } = [];
    public double StandingAtMost { get; set; }
}

public sealed class OathDef
{
    public string Id { get; set; } = "";
    public double Bonus { get; set; }
    /// <summary>The affinities it boosts. "any", all "aspects", the "chosen" aspect, or those of the "foe" it names.</summary>
    public string[] Tags { get; set; } = [];
    /// <summary>The intents whose techniques gain more mastery. "any" is every technique.</summary>
    public string[] Intents { get; set; } = [];
    /// <summary>What breaks it: one of <see cref="OathAct"/>.</summary>
    public string BrokenBy { get; set; } = "";
    /// <summary>For what goes on for a while: so many seconds in a row.</summary>
    public double? AfterSeconds { get; set; }
    /// <summary>Further away than this from an ally who is down or below this share of health counts as leaving them.</summary>
    public double? Meters { get; set; }
    public double? AllyBelow { get; set; }
    /// <summary>More coin than this at the end of a day is more than one can carry.</summary>
    public int? CoinAtMost { get; set; }
    /// <summary>What a body must be able to do, or the oath would cost it nothing: one of <see cref="OathNeeds"/>.</summary>
    public string? Needs { get; set; }
    /// <summary>What is chosen when it is sworn: an "aspect", a "foe" or a "faction".</summary>
    public string? Chooses { get; set; }
    /// <summary>Oaths that would cost nothing beside it, or that contradict it.</summary>
    public string[] NotWith { get; set; } = [];
    public OathOpens? Opens { get; set; }
    /// <summary>Skills and titles whose deed is half as long while it is kept.</summary>
    public string[] Halves { get; set; } = [];
    public double? StandingTimes { get; set; }
    /// <summary>It gives only for so many in-game days of play after a night in a land the life had not slept in before. Then it rests until the next such night, and nothing is broken by that.</summary>
    public double? NewLandDays { get; set; }
    /// <summary>It counts as completed only with nights in so many new lands.</summary>
    public int NewLands { get; set; }
    /// <summary>After so many in-game days of play the life rests only this well, until the foe it names has fallen.</summary>
    public double? WearyAfterDays { get; set; }
    public double WearyRest { get; set; } = 1;
    /// <summary>The foe it names is at most so many levels below the life, when it is named and when it falls.</summary>
    public int LevelsBelow { get; set; }
    /// <summary>What a completed one leaves with factions.</summary>
    public Dictionary<string, double> Legacy { get; set; } = new();
    /// <summary>What isn't there yet and has to be, to tell whether it is kept or to make it cost something. Until then nobody can swear it. The game says so in its own words: oath.*.waits in the strings.</summary>
    public string? Waits { get; set; }
    /// <summary>It only means something where others play too.</summary>
    public bool NeedsOthers { get; set; }
    /// <summary>The shared world doesn't know it yet. Only whoever plays alone can swear it, and it rests while its life is among others: it gives nothing, nothing breaks it, and it doesn't count as completed.</summary>
    public bool AloneOnly { get; set; }
}

/// <summary>A skill that is earned while the oath is kept: after so many of something, or after so many in-game days.</summary>
public sealed class OathOpens { public string Skill { get; set; } = ""; public int Number { get; set; } public string? Counts { get; set; } public int Times { get; set; } public double? Days { get; set; } }

/// <summary>What a life does that can break an oath.</summary>
public static class OathAct
{
    /// <summary>A blow or technique with a weapon or shield in hand; a kill of somebody who thinks; a draught, bandage or kit used on oneself; a lie or a broken promise; a finished weave, also out of an item; a Will technique;
    /// joining a party or faction; eating anything but meat and fish of one's own; sleeping; leaving a fight; losing or leaving the Sworn rank; owning a home, a plot or too much coin when a day ends.</summary>
    public const string ArmedBlow = "armed_blow", Kill = "kill", HealingItem = "healing_item", Lie = "lie", Weave = "weave", Technique = "technique", Joined = "joined", AteOther = "ate_other", Sleep = "sleep", Retreat = "retreat", LeftService = "left_service", Owned = "owned";
    /// <summary>These go on for a while: under the open sky by day, and away from an ally in danger.</summary>
    public const string Daylight = "daylight", AllyLeft = "ally_left";
    public static readonly string[] All = [ArmedBlow, Kill, HealingItem, Lie, Weave, Technique, Joined, AteOther, Sleep, Retreat, LeftService, Owned, Daylight, AllyLeft];
}

/// <summary>What is counted toward the skill that an oath opens.</summary>
public static class OathCount
{
    public const string UnarmedKill = "unarmed_kill", PromiseKept = "promise_kept", WeaveCut = "weave_cut", SpellCast = "spell_cast", AllySaved = "ally_saved";
    public static readonly string[] All = [UnarmedKill, PromiseKept, WeaveCut, SpellCast, AllySaved];
}

public static class OathNeeds
{
    public const string Hands = "hands", HealingItems = "healing_items", Speech = "speech", Magic = "magic", Will = "will", Food = "food", Sleep = "sleep";
    public static readonly string[] All = [Hands, HealingItems, Speech, Magic, Will, Food, Sleep];
}

/// <summary>An oath of a life. It is saved with the life.</summary>
public sealed class SwornOath
{
    public string Id { get; init; } = "";
    public bool AtBirth { get; init; }
    /// <summary>The aspect, the foe or the faction it names.</summary>
    public string? Chosen { get; init; }
    /// <summary>The minute of play it was sworn in.</summary>
    public double Since { get; init; }
    public int Count { get; set; }
    /// <summary>It is over: broken, or it failed through no fault of this life.</summary>
    public bool Ended { get; set; }
    /// <summary>The foe it named has fallen. From then on nothing can break it.</summary>
    public bool Fulfilled { get; set; }
    /// <summary>It was kept for its days and counts among the deeds of this life.</summary>
    public bool Counted { get; set; }
    /// <summary>What would have broken it was held back once. That happens only once.</summary>
    public bool Warned { get; set; }
    /// <summary>Seconds in a row of what goes on for a while.</summary>
    public double Seconds { get; set; }
}

public sealed class OathRecord
{
    public List<SwornOath> Sworn { get; } = [];
    /// <summary>The lands this life has slept in.</summary>
    public HashSet<string> SleptIn { get; } = [];
    /// <summary>The minute of play of the last night in a land that was new to it.</summary>
    public double? NewLandAt { get; set; }
}

public enum OathRefusal
{
    None,
    /// <summary>It holds this one already, or two others.</summary>
    Sworn, Full,
    /// <summary>This life has broken an oath or the Peaceful Vow.</summary>
    Oathbreaker,
    /// <summary>This body couldn't break it anyway, or it can't stand beside another oath.</summary>
    CostsNothing, NotWithAnother,
    /// <summary>It has to name an aspect, a foe of at least Elite tier, or a faction it is Sworn to.</summary>
    Choose,
    /// <summary>It is already doing what the oath forbids, such as being in a party. Or it is in the middle of a fight.</summary>
    NotFree,
    /// <summary>A soul's first life begins without the Drift, so it can only swear at a shrine.</summary>
    FirstLife,
    /// <summary>Something it needs isn't in the game yet, or nobody else is here, or others are.</summary>
    Waits,
    /// <summary>It has a home already, or a plot of its own.</summary>
    HasAHome,
}

/// <summary>What becomes of an act that would break an oath: nothing stands against it, it was held back this once with a warning, or it broke these.</summary>
public readonly record struct OathAnswer(bool HeldBack, IReadOnlyList<string> Oaths) { public bool Broke => !HeldBack && Oaths.Count > 0; }

/// <summary>One life's oaths. The caller tells what the life does and asks what it gains.</summary>
public sealed class Oaths(LifeState life, OathRecord record, SoulSkills? soul = null)
{
    private readonly ContentSet _c = life.Content;
    private OathSet Rules => _c.Oaths;
    public OathRecord Record => record;
    /// <summary>Those that are still kept.</summary>
    public IEnumerable<SwornOath> Kept => record.Sworn.Where(o => !o.Ended);
    /// <summary>Whether an oath sleeps, because its life is among others and it only works alone.</summary>
    public bool Rests(SwornOath o) => life.AmongOthers && Rules.ById[o.Id].AloneOnly;
    /// <summary>Whether there is anything to ask at all.</summary>
    public bool Any { get { foreach (var o in record.Sworn) if (!o.Ended) return true; return false; } }
    public double DaysKept(SwornOath o) => (life.PlayMinutes - o.Since) / SoulQuests.DayMinutes(_c);
    /// <summary>Kept for long enough, the foe it named has fallen, and whoever swore to wander has done so.</summary>
    public bool Completed(SwornOath o) => !Rests(o) && DaysKept(o) >= Rules.KeptDays && Rules.ById[o.Id] is var def && (def.Chooses != "foe" || o.Fulfilled) && o.Count >= def.NewLands;
    /// <summary>For how many more in-game days of play an oath gives something, where that depends on nights in new lands. 0 while it rests, null for every other oath.</summary>
    public double? NewLandLeft(SwornOath o) => Rules.ById[o.Id].NewLandDays is not { } days ? null : record.NewLandAt is { } at ? Math.Max(0, days - (life.PlayMinutes - at) / SoulQuests.DayMinutes(_c)) : 0;
    /// <summary>Whether it strengthens anything now. A foe that has fallen is avenged, and then there is nothing left to drive the life on.</summary>
    public bool Drives(SwornOath o) => !Rests(o) && !o.Fulfilled && NewLandLeft(o) is not 0;
    /// <summary>How well this life rests: 1, or less while a sworn vengeance has waited too long.</summary>
    public double RestShare { get { var least = 1.0; foreach (var o in record.Sworn) if (!o.Ended && !o.Fulfilled && Rules.ById[o.Id] is { WearyAfterDays: { } after } def && DaysKept(o) >= after && !Rests(o)) least = Math.Min(least, def.WearyRest); return least; } }

    // ---- swearing -----------------------------------------------------------------------------------

    /// <summary>The oaths that can be sworn in the game as it is.</summary>
    /// <param name="others">Others play here too.</param>
    public static IEnumerable<OathDef> Offered(ContentSet c, bool others) => c.Oaths.Oaths.Where(o => o.Waits is null && (others ? !o.AloneOnly : !o.NeedsOthers));

    /// <param name="free">False if the life is in a party or a faction, which an oath against that would break at once.</param>
    /// <param name="firstLife">The soul has no life behind it.</param>
    public OathRefusal CanSwear(string id, bool atBirth, string? chosen = null, bool free = true, bool firstLife = false)
    {
        var def = Rules.ById[id];
        if (atBirth && firstLife) return OathRefusal.FirstLife; if (life.Oathbreaker) return OathRefusal.Oathbreaker; if (Kept.Any(o => o.Id == id)) return OathRefusal.Sworn; if (Kept.Count() >= Rules.Most) return OathRefusal.Full;
        if (def.Needs is { } needs && !Can(needs)) return OathRefusal.CostsNothing; if (Kept.Any(o => def.NotWith.Contains(o.Id))) return OathRefusal.NotWithAnother; if (def.BrokenBy == OathAct.Joined && !free) return OathRefusal.NotFree; if (def.BrokenBy == OathAct.Owned && OwnsAHome) return OathRefusal.HasAHome;
        var fits = def.Chooses switch
        {
            null => true, "aspect" => Aspects(atBirth).Contains(chosen), "foe" => chosen is not null && Foes(id).Contains(chosen),
            _ => chosen is not null && Reputation.TierOf(life, chosen) == Tier.Sworn,
        };
        return fits ? OathRefusal.None : OathRefusal.Choose;
    }

    /// <summary>A claim, whatever stands on it. A camp is no home.</summary>
    internal bool OwnsAHome => life.Homes.Book.HomeOf(LiveCombat.Self) is not null;
    /// <summary>The aspects an oath can name: any before the birth, at a shrine only those of the spells this life knows.</summary>
    public IEnumerable<string> Aspects(bool atBirth) => atBirth ? LandSet.Aspects : LandSet.Aspects.Where(a => life.Skills.Keys.Any(id => _c.Skills.ContainsKey(id) && _c.AspectsOf(id).Contains(a)));

    /// <summary>
    /// The foes an oath can name: bosses this life has fought, and the kinds that ended one of its soul's lives. Elite or stronger, not far below the life, and at home in its world.
    /// Before the birth that world is known already, because it follows from the last one.
    /// </summary>
    public IReadOnlyList<string> Foes(string oath)
    {
        var story = life.Soul?.Story.Tally; var named = (life.Distinct.GetValueOrDefault(Counters.BossesMet) ?? []).Concat(story?.GetValueOrDefault(SoulTally.KilledBy)?.Keys ?? Enumerable.Empty<string>()).Append(life.Soul?.LastKiller).OfType<string>().Distinct().Where(id => _c.Creatures.TryGetValue(id, out var foe) && foe.Tier is "elite" or "champion" or "calamity").ToList(); if (named.Count == 0) return [];
        var levels = Areas.HighestLevels(_c, life.World?.Seed ?? (life.Soul is { LastWorld: { } last } soul ? LifeWorld.Next(soul, last.Seed) : null)); var least = life.LifeLevel - Rules.ById[oath].LevelsBelow; return [.. named.Where(id => levels.TryGetValue(id, out var level) && level >= least).Order(StringComparer.Ordinal)];
    }

    private bool Can(string needs)
    {
        var body = RaceSkills.BodyOf(life, lived: true); var helps = _c.Config.Spec.Healing.WorksOn;
        return needs switch
        {
            OathNeeds.Hands => !(body.NoHands ?? life.Race.NoHands), OathNeeds.HealingItems => (body.HealingItems ?? helps.GetValueOrDefault(life.Race.Id, helps.GetValueOrDefault(body.Category!, 1))) > 0, OathNeeds.Speech => body.Speaks ?? true, OathNeeds.Will => body.Category != "spirit",
            OathNeeds.Food => !_c.Config.Spec.Food.NeverHungry.Contains(body.Category!), OathNeeds.Sleep => Sleeping.Sleeps(life), _ => true,
        };
    }

    public OathRefusal Swear(string id, bool atBirth, string? chosen = null, bool free = true, bool firstLife = false)
    {
        var refused = CanSwear(id, atBirth, chosen, free, firstLife);
        if (refused == OathRefusal.None) record.Sworn.Add(new SwornOath { Id = id, AtBirth = atBirth, Chosen = Rules.ById[id].Chooses is null ? null : chosen, Since = life.PlayMinutes });
        return refused;
    }

    /// <summary>Before the first moment of a life nothing is final yet: an oath chosen on the page of the birth can be laid down again.</summary>
    public bool TakeBack(string id) => life.PlayMinutes <= 0 && record.Sworn.RemoveAll(o => o.Id == id && o.AtBirth) > 0;
    /// <summary>What was sworn, in one word each: "open_hand", "one_flame:fire".</summary>
    public IEnumerable<string> Named => Kept.Select(o => o.Chosen is { } chosen ? $"{o.Id}:{chosen}" : o.Id);
    /// <summary>What came after the colon.</summary>
    public static string? ChosenIn(string named) => named.IndexOf(':') is > 0 and var at ? named[(at + 1)..] : null;
    /// <summary>Those that a birth on a server asked for. What can't be sworn is left out.</summary>
    public void SwearAtBirth(IEnumerable<string> named, bool others) { foreach (var one in named) if (Offered(_c, others).Any(o => o.Id == IdOf(one))) Swear(IdOf(one), atBirth: true, ChosenIn(one)); }

    // ---- keeping and breaking -------------------------------------------------------------------------

    /// <summary>The oaths that an act would break. <paramref name="of"/>: the aspects of a weave, or the land that is slept in.</summary>
    public IReadOnlyList<string> Against(string act, params string[] of) => [.. Kept.Where(o => Breaks(o, act, of)).Select(o => o.Id)];

    private bool Breaks(SwornOath o, string act, string[] of) => !o.Fulfilled && !Rests(o) && Rules.ById[o.Id] is var def && def.BrokenBy == act && (act, def.Chooses) switch
    {
        (OathAct.Weave, "aspect") => of.Any(a => a != o.Chosen), (OathAct.Sleep, null) => of.Any(record.SleptIn.Contains), _ => true,
    };

    /// <summary>
    /// The player is about to do something on purpose. What would break an oath is held back once, with a warning. Doing it again breaks it. The caller goes on with the act unless it was held back.
    /// </summary>
    public OathAnswer Does(string act, params string[] of)
    {
        var against = Kept.Where(o => Breaks(o, act, of)).ToList(); var first = against.Where(o => !o.Warned).ToList(); foreach (var o in first) o.Warned = true;
        if (first.Count > 0) return new(true, [.. first.Select(o => o.Id)]);
        foreach (var o in against) Break(o);
        if (act == OathAct.Sleep) foreach (var land in of) Slept(land);
        return new(false, [.. against.Select(o => o.Id)]);
    }

    /// <summary>A night is over. Every one counts, sworn or not.</summary>
    public void Slept(string land)
    {
        if (!record.SleptIn.Add(land)) return; record.NewLandAt = life.PlayMinutes; foreach (var o in Kept) if (Rules.ById[o.Id].NewLandDays is not null && !Rests(o)) o.Count++;
    }

    /// <summary>Something begins that would break an oath only once it is finished. Returns the oaths that were warned of just now. If there are any, it is held back; otherwise it may begin, and breaks nothing yet: see <see cref="Happened"/>.</summary>
    public IReadOnlyList<string> Warns(string act, params string[] of) { var first = Kept.Where(o => !o.Warned && Breaks(o, act, of)).ToList(); foreach (var o in first) o.Warned = true; return [.. first.Select(o => o.Id)]; }

    /// <summary>A foe has died by this life's own blow, spell, trap or companion. That is never held back, because it has happened. A named foe that falls fulfills its oath, whoever struck last.</summary>
    /// <param name="own">False when somebody else in the fight killed it.</param>
    /// <param name="level">Its level. One far below the life is no match for a vow: the oath goes on.</param>
    public OathAnswer Killed(CreatureDef foe, bool own = true, int level = int.MaxValue)
    {
        foreach (var o in Kept) if (!Rests(o) && Rules.ById[o.Id] is { Chooses: "foe" } def && o.Chosen == foe.Id && level >= life.LifeLevel - def.LevelsBelow) o.Fulfilled = true;
        return own && Thinks(foe) ? Happened(OathAct.Kill) : new(false, []);
    }
    /// <summary>This life has killed another player.</summary>
    public OathAnswer KilledAPlayer() => Happened(OathAct.Kill);
    /// <summary>Something has already happened and can't be held back: a promise ran out, a place among the Sworn is lost, or a weave that was warned of is finished.</summary>
    public OathAnswer Happened(string act, params string[] of) { var against = Kept.Where(o => Breaks(o, act, of)).ToList(); foreach (var o in against) Break(o); return new(false, [.. against.Select(o => o.Id)]); }

    /// <summary>A thinking being: anyone who can speak (Bestiary tab). All humanoids, and every other foe that surrenders instead of fleeing.</summary>
    public static bool Thinks(CreatureDef foe) => foe.Tags.Contains("humanoid") || foe.Surrenders;

    /// <summary>
    /// Time passes. What goes on for a while breaks an oath once it has lasted too long in a row. Returns the seconds left for each oath that is in danger, so that the game can show them. An oath that isn't among them any more was broken or is safe.
    /// </summary>
    /// <param name="daylight">Under the open sky by day.</param>
    /// <param name="allyLeft">Some ally in danger is too far away: see <see cref="LeavesAlly"/>.</param>
    public IReadOnlyList<(string Oath, double SecondsLeft)> Pass(double seconds, bool? daylight = false, bool allyLeft = false) => Pass(seconds, out _, daylight, allyLeft);
    /// <param name="broken">Those that this just broke.</param>
    /// <param name="daylight">Null: out of the sun, but not for long enough. The count stands still.</param>
    public IReadOnlyList<(string Oath, double SecondsLeft)> Pass(double seconds, out IReadOnlyList<string> broken, bool? daylight = false, bool allyLeft = false)
    {
        var over = new List<string>(); broken = over; var danger = new List<(string, double)>();
        foreach (var o in Kept.ToList())
        {
            var def = Rules.ById[o.Id]; if (def.AfterSeconds is not { } most) continue;
            var goesOn = def.BrokenBy == OathAct.Daylight ? daylight : allyLeft; if (goesOn == false) { o.Seconds = 0; continue; }
            if (goesOn is null) { if (o.Seconds > 0) danger.Add((o.Id, most - o.Seconds)); continue; }
            if ((o.Seconds += seconds) > most) { Break(o); over.Add(o.Id); } else danger.Add((o.Id, most - o.Seconds));
        }
        return danger;
    }

    /// <summary>Whether standing so far from an ally abandons them. Only while the foe is still there.</summary>
    public bool LeavesAlly(double meters, double allyHealthShare, bool foeThere) => foeThere && Rules.Oaths.Any(d => d.BrokenBy == OathAct.AllyLeft && meters > d.Meters && allyHealthShare < d.AllyBelow);

    /// <summary>An in-game day is over. Too much coin, a home or a plot: a warning on the first evening, and the end of the oath on the next one.</summary>
    public OathAnswer DayEnds(int coin, bool ownsAHome) => Kept.Any(o => !Rests(o) && Rules.ById[o.Id].CoinAtMost is { } most && (coin > most || ownsAHome)) ? Does(OathAct.Owned) : new(false, []);

    /// <summary>It failed through no fault of this life, such as an ally who died in spite of its defense. It is over, and there is no mark.</summary>
    public void Fails(string id) { foreach (var o in Kept.Where(o => o.Id == id).ToList()) o.Ended = true; }

    private void Break(SwornOath o)
    {
        o.Ended = true; life.Oathbreaker = true; Karma.Cruel(life, Rules.Breaking.Cruelty); Titles.Marks(life); HoldDown(life);
    }

    /// <summary>With those who hate an oathbreaker, nothing lifts such a life above its place again. Call it after every change of a standing, and after a broken Peaceful Vow too.</summary>
    public static void HoldDown(LifeState l)
    {
        if (!l.Oathbreaker) return; var b = l.Content.Oaths.Breaking;
        foreach (var f in b.Factions) if (l.Standings.TryGetValue(f, out var s)) s.Now = Math.Min(s.Now, b.StandingAtMost);
    }

    // ---- what it gives ----------------------------------------------------------------------------------

    /// <summary>What an oath multiplies by: 1.5 for most at birth, 1.25 later.</summary>
    public double Times(SwornOath o) => 1 + Rules.ById[o.Id].Bonus * (o.AtBirth ? 1 : Rules.LaterShare) + Titles.OathMore(life, soul);

    /// <summary>The oaths that count now, with what they multiply by: its own, and those that the soul carried over from the last life.</summary>
    private IEnumerable<(OathDef Def, string? Chosen, double Times)> Boosts()
    {
        foreach (var o in Kept) if (Drives(o)) yield return (Rules.ById[o.Id], o.Chosen, Times(o));
        foreach (var kept in soul?.Story.OathBoosts ?? []) if (Rules.ById.TryGetValue(IdOf(kept), out var def)) yield return (def, kept.Contains(':') ? kept[(kept.IndexOf(':') + 1)..] : null, Math.Min(Rules.CarriedAtMost, 1 + def.Bonus * Rules.LaterShare));
    }

    /// <summary>What affinity gained for a tag is multiplied by. Two oaths for one tag don't add up: the stronger counts. It is affinity only and no experience.</summary>
    public double Affinity(string tag) => Boosts().Where(b => b.Def.Tags.Any(t => t == tag || t switch
    {
        "any" => true, "aspects" => ContentValidator.AspectTags.Values.Any(a => a.Contains(tag)), "chosen" => tag == b.Chosen, "foe" => b.Chosen is { } foe && _c.Creatures.TryGetValue(foe, out var def) && def.Tags.Contains(tag), _ => false,
    })).Select(b => b.Times).Append(1).Max();

    /// <summary>What mastery gained by a technique with these intents is multiplied by.</summary>
    public double Mastery(IEnumerable<string> intents) => Boosts().Where(b => b.Def.Intents.Contains("any") || b.Def.Intents.Intersect(intents).Any()).Select(b => b.Times).Append(1).Max();

    /// <summary>The same for a skill of the bar. Only techniques of Battle Will gain by an oath.</summary>
    public double Mastery(string skill) => !Boosting || !_c.Skills.TryGetValue(skill, out var s) || s is not { System: "will", Category: "active" } ? 1 : Mastery(WillTechnique.Of(skill)?.Intents ?? _c.Will.Skills.GetValueOrDefault(skill)?.Intents ?? []);

    /// <summary>Whether any oath, or one carried over by the soul, adds to anything.</summary>
    public bool Boosting => record.Sworn.Count > 0 && Any || soul?.Story.OathBoosts.Count > 0;

    /// <summary>What a gain in standing with a faction is multiplied by.</summary>
    public double Standing(string faction) => Kept.Where(o => o.Chosen == faction).Select(o => Rules.ById[o.Id].StandingTimes ?? 1).Append(1).Max();

    /// <summary>How much of a deed a skill or title asks for, while an oath helps to it.</summary>
    public int Needs(string skill, int usually) => (int)Math.Ceiling(usually * Share(skill));
    /// <summary>The part of its deed that is left, from 0 to 1.</summary>
    public double Share(string skill) => Any && Kept.Any(o => Drives(o) && Rules.ById[o.Id].Halves.Contains(skill)) ? Rules.HalfDeed : 1;

    /// <summary>Something happened that counts toward the skill an oath opens: see <see cref="OathCount"/>.</summary>
    public void Counts(string what) { foreach (var o in Kept) if (Rules.ById[o.Id].Opens?.Counts == what) o.Count++; }

    /// <summary>The skills whose deed is done and whose oath is still kept. The caller gives those that the game has.</summary>
    public IReadOnlyList<string> Opened() => [.. Kept.Where(o => Rules.ById[o.Id].Opens is { } opens && (opens.Days is { } days ? DaysKept(o) >= days : o.Count >= opens.Times)).Select(o => Rules.ById[o.Id].Opens!.Skill)];

    // ---- the end of the life ----------------------------------------------------------------------------

    /// <summary>
    /// The life ends, however it does. Call this once, just before <see cref="SoulEngine.EndLife"/>, so that the title counts for the soul. Returns the completed oaths for <see cref="EndedLife.OathsCompleted"/>, with what they named: "one_flame:fire".
    /// </summary>
    public List<string> Complete(SoulRecord record)
    {
        var done = Kept.Where(Completed).ToList(); if (done.Count == 0) return [];
        Titles.For(life, TitleDeed.OathKept);
        foreach (var (faction, by) in done.SelectMany(o => Rules.ById[o.Id].Legacy)) record.Legacy[faction] = Math.Max(record.Legacy.GetValueOrDefault(faction), Math.Min(record.Legacy.GetValueOrDefault(faction) + by, _c.Config.Spec.Soul.FactionLegacyCap));
        return [.. done.Select(o => o.Chosen is { } chosen ? $"{o.Id}:{chosen}" : o.Id)];
    }
    /// <summary>The oath behind a completed one, without what it named.</summary>
    public static string IdOf(string completed) => completed.Split(':')[0];

    // ---- the data ---------------------------------------------------------------------------------------

    internal static void Check(ContentSet c, List<string> errs)
    {
        var set = c.Oaths; if (set.Most < 1 || set.KeptDays <= 0 || set.LaterShare is <= 0 or > 1 || set.HalfDeed is <= 0 or > 1 || set.AgainAfterSeconds <= 0 || set.RetreatMeters <= 0 || set.ShadeSeconds < 0) errs.Add("oaths: a number is out of range");
        foreach (var f in set.Breaking.Factions.Concat(set.Oaths.SelectMany(o => o.Legacy.Keys))) if (!c.Factions.ById.ContainsKey(f)) errs.Add($"oaths: unknown faction '{f}'");
        foreach (var o in set.Oaths)
        {
            void Bad(string what) => errs.Add($"oath {o.Id}: {what}");
            foreach (var field in (string[])["name", "vow", "broken", "opens", .. o.Waits is null ? (string[])[] : ["waits"]]) if (!c.Strings.ContainsKey($"oath.{o.Id}.{field}")) Bad($"no {field} in strings.en.json");
            if (o.Bonus <= 0 || o.Tags.Length + o.Intents.Length == 0) Bad("it boosts nothing"); if (!OathAct.All.Contains(o.BrokenBy)) Bad($"nothing can report '{o.BrokenBy}'"); if (o.Needs is { } needs && !OathNeeds.All.Contains(needs)) Bad($"no body is asked for '{needs}'");
            if ((o.BrokenBy is OathAct.Daylight or OathAct.AllyLeft) != (o.AfterSeconds is not null) || (o.BrokenBy == OathAct.AllyLeft) != (o.Meters is not null && o.AllyBelow is not null) || (o.BrokenBy == OathAct.Owned) != (o.CoinAtMost is not null)) Bad("a limit is missing, or belongs to another oath");
            if (o.NewLandDays is <= 0 || (o.NewLandDays is null) != (o.NewLands == 0) || o.NewLandDays is not null && o.Opens is not null || o.WearyAfterDays is < 0 || (o.WearyAfterDays is null) != (o.WearyRest == 1) || o.WearyRest is <= 0 or > 1 || o.LevelsBelow < 0 || (o.NewLandDays is not null || o.WearyAfterDays is not null) && o.BrokenBy != OathAct.Sleep) Bad("a number about sleeping is out of range, or belongs to another oath");
            if (o.Chooses is not (null or "aspect" or "foe" or "faction") || o.Tags.Contains("chosen") && o.Chooses != "aspect" || o.Tags.Contains("foe") && o.Chooses != "foe") Bad("it names the wrong thing");
            foreach (var tag in o.Tags) if (tag is not ("any" or "aspects" or "chosen" or "foe") && !c.Tags.Contains(tag)) Bad($"unknown tag '{tag}'"); foreach (var i in o.Intents) if (i != "any" && !c.Will.Intents.ContainsKey(i)) Bad($"unknown intent '{i}'");
            foreach (var other in o.NotWith) if (!set.ById.TryGetValue(other, out var there)) Bad($"unknown oath '{other}'"); else if (!there.NotWith.Contains(o.Id)) Bad($"'{other}' doesn't refuse it back");
            if (o.Opens is null && o.Halves.Length == 0 && o.Legacy.Count == 0 && o.StandingTimes is null && o.Chooses != "foe" && o.Waits is null) Bad("it opens nothing"); foreach (var id in o.Halves) if (!c.Growth.ById.ContainsKey(id) && !c.Titles.ContainsKey(id)) Bad($"unknown skill '{id}'");
            if (o.Opens is { } opens && ((opens.Counts is null) == (opens.Days is null) || opens.Counts is { } counts && (!OathCount.All.Contains(counts) || opens.Times < 1) || opens.Number is < 482 or > 487 && c.Growth.ById.GetValueOrDefault(opens.Skill)?.Number != opens.Number)) Bad("what it opens doesn't fit");
        }
    }
}
