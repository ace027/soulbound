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
    public string[] Defenders { get; internal set; } = [];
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

    public static Raid Of(LifeState l, ulong world, int day) => Of(l, world, People.TownHome, day);

    // ---- the towns of the seed ------------------------------------------------------------------

    /// <summary>Whether a town is raided on a day of the world. Half of the towns have their raids on the days between those of the others, so that a traveler meets one. The first day is 0.</summary>
    public static bool On(ContentSet c, ulong world, string town, int day) => On(c, day + Turn(c, world, town));
    public static bool ByAChampion(ContentSet c, ulong world, string town, int day) => ByAChampion(c, day + Turn(c, world, town));

    /// <summary>0 for the towns that keep Dawnwick's days, 1 for the others.</summary>
    private static int Turn(ContentSet c, ulong world, string town)
    {
        if (town == People.TownHome) return 0; var facts = c.Lands.Facts(world); var order = c.People.Towns.Towns.Where(t => facts.Has(c.Lands.Lands.Find(l => l.Areas[0] == t.Id)!.Id)).OrderBy(t => SeedDraw.Bits(world, "raids." + t.Id, 0)).ToList();
        return (order.FindIndex(t => t.Id == town) + 1) % 2;
    }

    private static ulong Own(ulong world, string town) => town == People.TownHome ? world : SeedDraw.Bits(world, "raids." + town, 1);
    public static double Hour(ContentSet c, ulong world, string town, int day) => Hour(c, Own(world, town), day);
    public static double BellHour(ContentSet c, ulong world, string town, int day) => BellHour(c, Own(world, town), day);

    /// <summary>Whoever of a town goes to its gate when the bell rings. In Dawnwick a post nobody holds stays empty, elsewhere the next guard takes it.</summary>
    public static string[] Defenders(LifeState l, string town)
    {
        var r = l.Content.Quests.Rules.Raids; return town == People.TownHome ? r.Guards : [.. r.TownGuards.Select(post => Townsfolk.Id(town, post)).Where(id => Losses.Lives(l, id)).Take(r.TownDefenders)];
    }

    public static Raid Of(LifeState l, ulong world, string town, int day)
    {
        var c = l.Content; var r = c.Quests.Rules.Raids; var mighty = ByAChampion(c, world, town, day); var (raider, leader, soon) = (r.Raider, r.Leader, false); var who = Defenders(l, town);
        if (town != People.TownHome) { var land = c.Lands.Lands.Find(x => x.Areas[0] == town)!; (raider, leader) = (r.TownRaiders[land.Id].Raider, r.TownRaiders[land.Id].Leader); soon = land.Tiers[2] >= r.LeaderFromTier; }
        var raid = new Raid { Day = day, Town = town, ByAChampion = mighty, Defenders = who, Guards = [.. who.Select(id => Losses.Lives(l, id) ? 1.0 : -1)] }; var n = r.Count[0] + (int)(Share(Own(world, town), day, 0xB22) * (r.Count[1] - r.Count[0] + 1));
        raid.Foes.AddRange(Enumerable.Repeat(mighty ? r.ChampionRaider : raider, n)); if (mighty) raid.Foes.Add(r.Champion); else if (soon || l.Stage >= r.LeaderFromStage) raid.Foes.Add(leader);
        return raid;
    }

    internal static void Check(ContentSet c, List<string> errs)
    {
        var r = c.Quests.Rules.Raids; var posts = c.People.Towns.Posts.Select(p => p.Id).ToHashSet(); foreach (var id in r.TownGuards) if (!posts.Contains(id)) errs.Add($"raids: nobody holds the post '{id}'"); if (r.TownDefenders < 1 || r.TownGuards.Length < r.TownDefenders) errs.Add("raids: too few guards for the other towns");
        foreach (var town in c.People.Towns.Towns) if (c.Lands.Lands.Find(l => l.Areas[0] == town.Id) is not { } land || !r.TownRaiders.TryGetValue(land.Id, out var by)) errs.Add($"raids: nobody raids {town.Id}"); else foreach (var id in (string[])[by.Raider, by.Leader]) if (!c.Creatures.TryGetValue(id, out var kind)) errs.Add($"raids: unknown creature '{id}'"); else if (id == by.Leader && !kind.Surrenders) errs.Add($"raids: nobody can talk to the leader of those who raid {town.Id}");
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

    /// <summary>What a raider's blow would do to somebody without armor.</summary>
    private double BlowOf(Foe foe) => Formulas.Damage(Spec.Combat, Assumed.CreatureTiers[foe.Def.Tier].Power * _c.Config.Assumed.LiveCreatures.BlowPower.GetValueOrDefault(foe.Def.Id, 1), foe.Lf, 0);

    private double GuardsHealth(int guard) => Assumed.CreatureTiers[RaidValues.GuardTier].Hp * GuardsLevel(guard);
    private double GuardsLevel(int guard) => Formulas.LevelFactor(Spec.Levels, _c.People.ById[Life.Quests.Raid!.Defenders[guard]].Level);

    /// <summary>A guard strikes a raider. Returns the harm.</summary>
    public double GuardStrikes(int guard, Foe foe)
    {
        if (Life.Quests.Raid is not { } raid || !foe.Alive || raid.Guards[guard] <= 0) return 0;
        var harm = Math.Min(foe.Hp, Formulas.Damage(Spec.Combat, Assumed.CreatureTiers[RaidValues.GuardTier].Power, GuardsLevel(guard), Formulas.Mitigation(Spec.Combat, foe.Armor, foe.Lf)) * Variance());
        var low = Sparing.BelowHp * foe.MaxHp; if (foe.Hp >= low && foe.Hp - harm < low) foe.StillToChoose = true;   // it gives up to a player, never to a guard
        foe.Hp -= harm; raid.ByGuards += harm; GuardHurts(foe, harm); if (InFight && _foes.Contains(foe)) Helps(raid.Defenders[guard]); Wake(foe); return harm;
    }

    /// <summary>A raider strikes a guard. Returns the harm. The last one standing never falls: the gate holds.</summary>
    public double StrikesGuard(Foe foe, int guard)
    {
        if (Life.Quests.Raid is not { } raid || !foe.Fights || HelplessFor(foe) > 0 || raid.Guards[guard] <= 0) return 0;
        var harm = BlowOf(foe) * Variance() / GuardsHealth(guard); var last = raid.Guards.Count(g => g > 0) == 1;
        raid.Guards[guard] = Math.Max(last ? 0.01 : 0, raid.Guards[guard] - harm); return harm * GuardsHealth(guard);
    }

    /// <summary>Dress a guard's wounds in the middle of it. It takes a bandage, and counts as part of the work.</summary>
    public QuestUse DressWounds(int guard)
    {
        if (Life.Quests.Raid is not { } raid || Fallen) return QuestUse.NotNow;
        var bandage = _c.Materials.Values.First(m => m.Kind == "bandage"); if (raid.Guards[guard] is >= 1 or < 0) return QuestUse.NotHere; if ((Life.Belongings?.Goods.GetValueOrDefault(bandage.Id) ?? 0) < 1) return QuestUse.NotEnough;
        Spend(Life.Belongings!, bandage.Id, 1); if (raid.Guards[guard] < FormWords.HealedBelow) SavesLife(raid.Defenders[guard]); var by = Math.Min(bandage.Use!.Health, 1 - raid.Guards[guard]); raid.Guards[guard] += by; raid.ByPlayer += by * GuardsHealth(guard); return QuestUse.Done;
    }

    /// <summary>The player stopped a raider's blow.</summary>
    private void StoodInTheWay(Foe foe) { if (foe.Raids && Life.Quests.Raid is { } raid) raid.ByPlayer += BlowOf(foe); }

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
        if (raid.Missed || Fallen || share < RaidValues.Share) return new RaidResult(false, share, raid.ByAChampion);
        Life.Bump(Counters.TownsDefended); Deed(Reputation.RulerOf(_c, raid.Town), "town_defended"); if (raid.ByAChampion && !raid.Killed) Karma.SavedATown(Life); CountRaid(raid, foes);
        var earned = new EncounterSummary(); earned.NewSkills.AddRange(LifeEngine.CheckUnlocks(Life)); if (raid.Town == People.TownHome) QuestsAfterRaid();
        return new RaidResult(true, share, raid.ByAChampion, earned);
    }
}
