namespace Soulbound.Rules;

// Numbers tab, "Quests and raids", and the Factions tab, "Raids". The numbers are in quests.json.

/// <summary>Who raids the towns of one land.</summary>
public sealed class RaidersDef
{
    public string Raider { get; set; } = "";
    public string Leader { get; set; } = "";
}

public sealed class RaidRules
{
    /// <summary>Dawnwick is raided every so many days of the world.</summary>
    public int EveryDays { get; set; }
    /// <summary>And on every so many of them somebody mighty leads.</summary>
    public int ChampionDays { get; set; }
    public int[] Count { get; set; } = [];
    public string Raider { get; set; } = "";
    /// <summary>Who leads once the player's stage is high enough.</summary>
    public string Leader { get; set; } = "";
    public int LeaderFromStage { get; set; }
    public string ChampionRaider { get; set; } = "";
    public string Champion { get; set; } = "";
    /// <summary>How long before them the bell rings, in minutes of play.</summary>
    public double BellMinutes { get; set; }
    /// <summary>The hours between which they come.</summary>
    public double[] Hours { get; set; } = [];
    /// <summary>The part of an even share that makes somebody a defender.</summary>
    public double Share { get; set; }
    /// <summary>What a guard fights like.</summary>
    public string GuardTier { get; set; } = "";
    /// <summary>In a shared world: how many more come for each further player, how many there are at most, and the part of one raider's health that makes somebody a defender.</summary>
    public int MoreEach { get; set; }
    public int Most { get; set; }
    public double PartOfOne { get; set; }
    /// <summary>The people who stand at the gate.</summary>
    public string[] Guards { get; set; } = [];

    /// <summary>In the towns of the seed: the posts that go to the gate, in this order, and how many of them.</summary>
    public string[] TownGuards { get; set; } = [];
    public int TownDefenders { get; set; }
    /// <summary>Who raids there, by the land.</summary>
    public Dictionary<string, RaidersDef> TownRaiders { get; set; } = new();
    /// <summary>In lands whose wilds are this dangerous the leader comes from the start.</summary>
    public int LeaderFromTier { get; set; }
    /// <summary>Nobody comes to a town sooner than this after the player did, in seconds.</summary>
    public double AfterArrival { get; set; }
}

/// <summary>A raid under way, as one life sees it.</summary>
public sealed class Raid
{
    public required int Day { get; init; }
    /// <summary>The town they want.</summary>
    public string Town { get; internal set; } = People.TownHome;
    /// <summary>The kinds of foes, the leader last.</summary>
    public List<string> Foes { get; } = [];
    public bool ByAChampion { get; init; }
    /// <summary>What the guards have done and what the player has, all in health: harm dealt, blows stopped, wounds dressed.</summary>
    public double ByGuards { get; internal set; }
    public double ByPlayer { get; internal set; }
    /// <summary>The player was away for some of it.</summary>
    public bool Missed { get; internal set; }
    /// <summary>The player killed one of them.</summary>
    public bool Killed { get; internal set; }
    /// <summary>The share of health each guard has left. One who is down sits it out, and is fine in the end. Below 0 there is nobody at that post.</summary>
    public double[] Guards { get; init; } = [];
    /// <summary>Who they are. It follows from the town and who lives there.</summary>
    public string[] Defenders { get; set; } = [];
}

/// <summary>How a raid ended for the player. The town always stands.</summary>
public sealed record RaidResult(bool Defended, double Share, bool ByAChampion, EncounterSummary? Earned = null);

public static class Raids
{
    /// <summary>Whether there is one on a day of the world. The first day is 0.</summary>
    public static bool On(ContentSet c, int day) => c.Quests.Rules.Raids is { EveryDays: > 0 } r && (day + 1) % r.EveryDays == 0;
    public static bool ByAChampion(ContentSet c, int day) => On(c, day) && (day + 1) % c.Quests.Rules.Raids.ChampionDays == 0;

    private static double Share(ulong world, int day, ulong salt) { var z = (world ^ salt) + (ulong)(day + 1) * 0x9E3779B97F4A7C15UL; z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL; z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL; return ((z ^ (z >> 31)) >> 11) / (double)(1UL << 53); }

    /// <summary>The hour they come. The same for everybody in a world.</summary>
    public static double Hour(ContentSet c, ulong world, int day) { var h = c.Quests.Rules.Raids.Hours; return h[0] + (h[1] - h[0]) * Share(world, day, 0xA11); }
    public static double BellHour(ContentSet c, ulong world, int day) => Hour(c, world, day) - c.Quests.Rules.Raids.BellMinutes / c.Config.Spec.Time.InGameDayRealMinutes * WorldClock.Hours;

    /// <summary>How old a world is so many seconds before its first raid.</summary>
    public static double NextIn(ContentSet c, ulong world, double seconds)
    {
        var day = Enumerable.Range(0, 100).First(d => On(c, d)); var w = c.Config.Assumed.LiveWorld;
        return ((day * WorldClock.Hours + Hour(c, world, day) - w.StartHour) / WorldClock.Hours * w.DayMinutes * 60) - seconds;
    }

    // ---- raids and slept nights -----------------------------------------------------------------

    /// <summary>
    /// The day by which raids and patrols are counted: days awake, but turning at midnight, so that they keep their usual hours. Without a night slept it is the day of the world.
    /// Whoever sleeps meets as many in an hour of play as whoever never does. After a night it can be the same day again; a raid that is over doesn't come back.
    /// </summary>
    /// <param name="awake">The world's age in seconds, without the nights.</param>
    /// <param name="slept">The nights, in seconds.</param>
    public static int DayAt(LiveWorldAssumed w, double awake, double slept) => WorldClock.DayAt(w, awake + slept) - (int)Math.Floor(slept / (w.DayMinutes * 60));

    /// <summary>In how many seconds of sleep a town's bell rings, if that is before the sleeper would wake.</summary>
    /// <param name="last">The day of the last raid there.</param>
    public static double? NextBell(ContentSet c, LiveWorldAssumed w, ulong world, string town, double awake, double slept, double seconds, int last)
    {
        var day = w.DayMinutes * 60; var now = (awake + slept) / day + w.StartHour / WorldClock.Hours; double? first = null; var whole = (int)Math.Floor(slept / day);
        for (var turn = (int)Math.Floor(now); turn <= now + seconds / day; turn++) for (var nights = whole; nights <= whole + 1; nights++)
        {
            // Which day it is depends on how much has been slept by the time the bell rings.
            var on = turn - nights; if (on <= last || !On(c, world, town, on)) continue; var after = (turn + BellHour(c, world, town, on) / WorldClock.Hours - now) * day;
            if (after > 0 && after <= seconds && (int)Math.Floor((slept + after) / day) == nights && !(first < after)) first = after;
        }
        return first;
    }

    public static Raid Of(LifeState l, ulong world, int day) => Of(l, world, People.TownHome, day);

    // ---- the towns of the seed ------------------------------------------------------------------

    /// <summary>Whether a town is raided on a day of the world. Half of the towns have their raids on the days between those of the others, so that a traveler meets one. The first day is 0.</summary>
    public static bool On(ContentSet c, ulong world, string town, int day) => On(c, day + Turn(c, world, town));
    public static bool ByAChampion(ContentSet c, ulong world, string town, int day) => ByAChampion(c, day + Turn(c, world, town));

    /// <summary>0 for the towns that keep Dawnwick's days, 1 for the others.</summary>
    private static int Turn(ContentSet c, ulong world, string town) => town == People.TownHome ? 0 : KeptOf(c, world).TryGetValue(town, out var kept) ? kept.Turn : 0;

    /// <summary>The turn and the own number of each town, worked out once for a world, because the game asks in every frame.</summary>
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ContentSet, System.Collections.Concurrent.ConcurrentDictionary<ulong, Dictionary<string, (int Turn, ulong Own)>>> Kept = [];
    private static Dictionary<string, (int Turn, ulong Own)> KeptOf(ContentSet c, ulong world)
    {
        var worlds = Kept.GetValue(c, static _ => []); return worlds.TryGetValue(world, out var towns) ? towns : worlds[world] = TurnsOf(c, world);
    }

    private static Dictionary<string, (int Turn, ulong Own)> TurnsOf(ContentSet c, ulong world)
    {
        var facts = c.Lands.Facts(world); var order = c.People.Towns.Towns.Where(t => facts.Has(c.Lands.Lands.Find(l => l.Areas[0] == t.Id)!.Id)).OrderBy(t => SeedDraw.Bits(world, "raids." + t.Id, 0)).ToList();
        return c.People.Towns.Towns.ToDictionary(t => t.Id, t => ((order.FindIndex(o => o.Id == t.Id) + 1) % 2, SeedDraw.Bits(world, "raids." + t.Id, 1)));
    }

    private static ulong Own(ContentSet c, ulong world, string town) => town == People.TownHome ? world : KeptOf(c, world).TryGetValue(town, out var kept) ? kept.Own : SeedDraw.Bits(world, "raids." + town, 1);
    public static double Hour(ContentSet c, ulong world, string town, int day) => Hour(c, Own(c, world, town), day);
    public static double BellHour(ContentSet c, ulong world, string town, int day) => BellHour(c, Own(c, world, town), day);

    /// <summary>Whoever of a town goes to its gate when the bell rings. In Dawnwick a post nobody holds stays empty, elsewhere the next guard takes it.</summary>
    public static string[] Defenders(LifeState l, string town)
    {
        var r = l.Content.Quests.Rules.Raids; return town == People.TownHome ? r.Guards : [.. r.TownGuards.Select(post => Townsfolk.Id(town, post)).Where(id => Losses.Lives(l, id)).Take(r.TownDefenders)];
    }

    public static Raid Of(LifeState l, ulong world, string town, int day)
    {
        var c = l.Content; var r = c.Quests.Rules.Raids; if (town == People.TownHome) return Of(c, world, day, 0, l.Stage >= r.LeaderFromStage, id => Losses.Lives(l, id));
        var land = c.Lands.Lands.Find(x => x.Areas[0] == town)!; var mighty = ByAChampion(c, world, town, day); var who = Defenders(l, town); var by = r.TownRaiders[land.Id];
        var raid = new Raid { Day = day, Town = town, ByAChampion = mighty, Defenders = who, Guards = [.. who.Select(_ => 1.0)] }; var n = r.Count[0] + (int)(Share(Own(c, world, town), day, 0xB22) * (r.Count[1] - r.Count[0] + 1));
        raid.Foes.AddRange(Enumerable.Repeat(mighty ? r.ChampionRaider : by.Raider, n)); if (mighty) raid.Foes.Add(r.Champion); else if (land.Tiers[2] >= r.LeaderFromTier || l.Stage >= r.LeaderFromStage) raid.Foes.Add(by.Leader); return raid;
    }

    /// <summary>A raid on a town that several players share. More of them come for each further player, up to a limit.</summary>
    /// <param name="further">The players in the town when the bell rings, less one.</param>
    /// <param name="led">Whether one of them is far enough for a leader to come along.</param>
    /// <param name="lives">Whether the one who always holds this post is alive.</param>
    public static Raid Of(ContentSet c, ulong world, int day, int further, bool led, Func<string, bool> lives)
    {
        var r = c.Quests.Rules.Raids; var mighty = ByAChampion(c, day);
        var raid = new Raid { Day = day, ByAChampion = mighty, Defenders = r.Guards, Guards = [.. r.Guards.Select(id => lives(id) ? 1.0 : -1)] }; var n = r.Count[0] + (int)(Share(world, day, 0xB22) * (r.Count[1] - r.Count[0] + 1)); var leads = mighty || led;
        if (further > 0) n = Math.Max(n, Math.Min(n + further * r.MoreEach, r.Most - (leads ? 1 : 0)));
        raid.Foes.AddRange(Enumerable.Repeat(mighty ? r.ChampionRaider : r.Raider, n)); if (leads) raid.Foes.Add(mighty ? r.Champion : r.Leader);
        return raid;
    }

    internal static void Check(ContentSet c, List<string> errs)
    {
        var r = c.Quests.Rules.Raids; var posts = c.People.Towns.Posts.Select(p => p.Id).ToHashSet(); foreach (var id in r.TownGuards) if (!posts.Contains(id)) errs.Add($"raids: nobody holds the post '{id}'"); if (r.TownDefenders < 1 || r.TownGuards.Length < r.TownDefenders) errs.Add("raids: too few guards for the other towns");
        foreach (var town in c.People.Towns.Towns) if (c.Lands.Lands.Find(l => l.Areas[0] == town.Id) is not { } land || !r.TownRaiders.TryGetValue(land.Id, out var by)) errs.Add($"raids: nobody raids {town.Id}"); else foreach (var id in (string[])[by.Raider, by.Leader]) if (!c.Creatures.TryGetValue(id, out var kind)) errs.Add($"raids: unknown creature '{id}'"); else if (id == by.Leader && !kind.Surrenders) errs.Add($"raids: nobody can talk to the leader of those who raid {town.Id}");
    }

    // ---- blows between the guards and them, for whoever plays the raid out ----

    private static CombatAssumed Assumed(ContentSet c) => c.Config.Assumed.Combat;
    /// <summary>What a raider's blow would do to somebody without armor.</summary>
    internal static double BlowOf(ContentSet c, Foe foe) => Formulas.Damage(c.Config.Spec.Combat, Assumed(c).CreatureTiers[foe.Def.Tier].Power * c.Config.Assumed.LiveCreatures.BlowPower.GetValueOrDefault(foe.Def.Id, 1), foe.Lf, 0);
    private static double GuardsLevel(ContentSet c, Raid raid, int guard) => Formulas.LevelFactor(c.Config.Spec.Levels, c.People.ById[raid.Defenders[guard]].Level);
    internal static double GuardsHealth(ContentSet c, Raid raid, int guard) => Assumed(c).CreatureTiers[c.Quests.Rules.Raids.GuardTier].Hp * GuardsLevel(c, raid, guard);

    /// <summary>A blow by somebody who is no player wakes a sleeper. Returns whether it can act again.</summary>
    public static bool Rouse(ContentSet c, Foe foe, double now) => foe.Ailing is { } a && LiveCombat.Wake(c.Config.Spec.Status, a, now) && a.HelplessFor(c.Config.Spec.Status, now) <= 0;

    /// <summary>A guard strikes a raider. Returns the harm.</summary>
    /// <param name="variance">How well this blow lands, by luck.</param>
    public static double GuardStrikes(ContentSet c, Raid raid, int guard, Foe foe, Func<double> variance)
    {
        if (!foe.Alive || raid.Guards[guard] <= 0) return 0; var spec = c.Config.Spec;
        var harm = Math.Min(foe.Hp, Formulas.Damage(spec.Combat, Assumed(c).CreatureTiers[c.Quests.Rules.Raids.GuardTier].Power, GuardsLevel(c, raid, guard), Formulas.Mitigation(spec.Combat, foe.Armor, foe.Lf)) * variance());
        var low = spec.Sparing.BelowHp * foe.MaxHp; if (foe.Hp >= low && foe.Hp - harm < low) foe.StillToChoose = true;   // it gives up to a player, never to a guard
        foe.Hp -= harm; raid.ByGuards += harm; return harm;
    }

    /// <summary>A raider strikes a guard. Returns the harm. The last one standing never falls: the gate holds.</summary>
    public static double StrikesGuard(ContentSet c, Raid raid, Foe foe, int guard, Func<double> variance)
    {
        if (!foe.Fights || raid.Guards[guard] <= 0) return 0;
        var health = GuardsHealth(c, raid, guard); var harm = BlowOf(c, foe) * variance() / health; var last = raid.Guards.Count(g => g > 0) == 1;
        raid.Guards[guard] = Math.Max(last ? 0.01 : 0, raid.Guards[guard] - harm); return harm * health;
    }
}

public sealed partial class LiveCombat
{
    private RaidRules RaidValues => QuestValues.Raids;

    /// <summary>They are here. The caller puts them on the road.</summary>
    public Raid BeginRaid(ulong world, int day) => BeginRaid(world, People.TownHome, day);
    public Raid BeginRaid(ulong world, string town, int day) { RaidBegins(); return Life.Quests.Raid = Raids.Of(Life, world, town, day); }

    /// <summary>They came while the player was somewhere else, or had only just arrived. The guards held the gate.</summary>
    public void RaidWentBy(string town, int day) { if (Life.Quests.Raid is null) Life.Raided(town, day); }

    /// <summary>A guard strikes a raider. Returns the harm.</summary>
    public double GuardStrikes(int guard, Foe foe)
    {
        if (Life.Quests.Raid is not { } raid || Raids.GuardStrikes(_c, raid, guard, foe, Variance) is not (> 0 and var harm)) return 0;
        GuardHurts(foe, harm); GuardHelps(foe, guard); Wake(foe); return harm;
    }

    /// <summary>A raider strikes a guard. Returns the harm. The last one standing never falls: the gate holds.</summary>
    public double StrikesGuard(Foe foe, int guard)
    {
        return Life.Quests.Raid is not { } raid || HelplessFor(foe) > 0 ? 0 : Raids.StrikesGuard(_c, raid, foe, guard, Variance);
    }

    /// <summary>Dress a guard's wounds in the middle of it. It takes a bandage, and counts as part of the work.</summary>
    public QuestUse DressWounds(int guard) => DressWounds(guard, Life.Quests.Raid);
    /// <param name="raid">The raid, which belongs to the world where several players share one.</param>
    public QuestUse DressWounds(int guard, Raid? raid)
    {
        if (raid is null || Fallen) return QuestUse.NotNow;
        var bandage = _c.Materials.Values.First(m => m.Kind == "bandage"); if (raid.Guards[guard] is >= 1 or < 0) return QuestUse.NotHere; if ((Life.Belongings?.Goods.GetValueOrDefault(bandage.Id) ?? 0) < 1) return QuestUse.NotEnough;
        Spend(Life.Belongings!, bandage.Id, 1); if (raid.Guards[guard] < FormWords.HealedBelow) SavesLife(raid.Defenders[guard]); var by = Math.Min(bandage.Use!.Health, 1 - raid.Guards[guard]); if (by >= Dealings.WoundShare - 1e-9) HealsPerson(raid.Defenders[guard]); raid.Guards[guard] += by; var worth = by * Raids.GuardsHealth(_c, raid, guard); if (Shared is not null) Shared.ForTheTown += worth; else raid.ByPlayer += worth; return QuestUse.Done;
    }

    /// <summary>The player stopped a raider's blow.</summary>
    private void StoodInTheWay(Foe foe) { if (!foe.Raids) return; if (Shared is not null) Shared.ForTheTown += Raids.BlowOf(_c, foe); else if (Life.Quests.Raid is { } raid) raid.ByPlayer += Raids.BlowOf(_c, foe); }

    /// <summary>The player wasn't there for a part of it.</summary>
    public void AwayFromRaid() { if (Life.Quests.Raid is { } raid) raid.Missed = true; }

    /// <summary>How much of an even share of the work the player has done so far. 1 is as much as each guard.</summary>
    public double RaidShare(IEnumerable<Foe> foes)
    {
        if (Life.Quests.Raid is not { } raid) return 0;
        var mine = raid.ByPlayer + Math.Max(0, foes.Sum(f => f.MaxHp - Math.Max(0, f.Hp)) - raid.ByGuards); var all = mine + raid.ByGuards;
        return all <= 0 ? 0 : mine / all * (raid.Guards.Count(g => g >= 0) + 1);
    }

    /// <summary>The last of them is gone. Whoever was there throughout and did at least half an even share has defended the town.</summary>
    public RaidResult? EndRaid(IReadOnlyCollection<Foe> foes)
    {
        if (Life.Quests.Raid is not { } raid) return null;
        var share = RaidShare(foes); Life.Quests.Raid = null; Life.Raided(raid.Town, raid.Day);
        return raid.Missed || Fallen || share < RaidValues.Share ? new RaidResult(false, share, raid.ByAChampion) : Defended(raid, share, raid.Killed, HeldGate(foes));
    }

    /// <summary>The end of a raid that belongs to the world. The region says who did their part.</summary>
    /// <param name="killed">This player killed one of them.</param>
    /// <param name="alone">This player held the gate alone, see <see cref="FormDeeds.GatesHeld"/>.</param>
    public RaidResult RaidOver(Raid raid, bool defended, double share, bool killed, bool alone = false) { Life.Raided(raid.Town, raid.Day); return defended ? Defended(raid, share, killed, alone) : new RaidResult(false, share, raid.ByAChampion); }

    private RaidResult Defended(Raid raid, double share, bool killed, bool alone)
    {
        Life.Bump(Counters.TownsDefended); Deed(Reputation.RulerOf(_c, raid.Town), "town_defended"); if (raid.ByAChampion && !killed) Karma.SavedATown(Life); CountRaid(raid, killed, alone);
        var earned = new EncounterSummary(); earned.NewSkills.AddRange(LifeEngine.CheckUnlocks(Life)); if (raid.Town == People.TownHome) QuestsAfterRaid();
        return new RaidResult(true, share, raid.ByAChampion, earned);
    }
}
