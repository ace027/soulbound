namespace Soulbound.Rules;

// Numbers tab, "Quests and raids", and the Factions tab, "Raids". The numbers are in quests.json.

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
}

/// <summary>A raid under way, as one life sees it.</summary>
public sealed class Raid
{
    public required int Day { get; init; }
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

    public static Raid Of(LifeState l, ulong world, int day)
    {
        return Of(l.Content, world, day, 0, l.Stage >= l.Content.Quests.Rules.Raids.LeaderFromStage, id => Losses.Lives(l, id));
    }

    /// <summary>A raid on a town that several players share. More of them come for each further player, up to a limit.</summary>
    /// <param name="further">The players in the town when the bell rings, less one.</param>
    /// <param name="led">Whether one of them is far enough for a leader to come along.</param>
    /// <param name="lives">Whether the one who always holds this post is alive.</param>
    public static Raid Of(ContentSet c, ulong world, int day, int further, bool led, Func<string, bool> lives)
    {
        var r = c.Quests.Rules.Raids; var mighty = ByAChampion(c, day);
        var raid = new Raid { Day = day, ByAChampion = mighty, Guards = [.. r.Guards.Select(id => lives(id) ? 1.0 : -1)] }; var n = r.Count[0] + (int)(Share(world, day, 0xB22) * (r.Count[1] - r.Count[0] + 1)); var leads = mighty || led;
        if (further > 0) n = Math.Max(n, Math.Min(n + further * r.MoreEach, r.Most - (leads ? 1 : 0)));
        raid.Foes.AddRange(Enumerable.Repeat(mighty ? r.ChampionRaider : r.Raider, n)); if (leads) raid.Foes.Add(mighty ? r.Champion : r.Leader);
        return raid;
    }

    // ---- blows between the guards and them, for whoever plays the raid out ----

    private static CombatAssumed Assumed(ContentSet c) => c.Config.Assumed.Combat;
    /// <summary>What a raider's blow would do to somebody without armor.</summary>
    internal static double BlowOf(ContentSet c, Foe foe) => Formulas.Damage(c.Config.Spec.Combat, Assumed(c).CreatureTiers[foe.Def.Tier].Power * c.Config.Assumed.LiveCreatures.BlowPower.GetValueOrDefault(foe.Def.Id, 1), foe.Lf, 0);
    private static double GuardsLevel(ContentSet c, int guard) => Formulas.LevelFactor(c.Config.Spec.Levels, c.People.ById[c.Quests.Rules.Raids.Guards[guard]].Level);
    internal static double GuardsHealth(ContentSet c, int guard) => Assumed(c).CreatureTiers[c.Quests.Rules.Raids.GuardTier].Hp * GuardsLevel(c, guard);

    /// <summary>A blow by somebody who is no player wakes a sleeper. Returns whether it can act again.</summary>
    public static bool Rouse(ContentSet c, Foe foe, double now) => foe.Ailing is { } a && LiveCombat.Wake(c.Config.Spec.Status, a, now) && a.HelplessFor(c.Config.Spec.Status, now) <= 0;

    /// <summary>A guard strikes a raider. Returns the harm.</summary>
    /// <param name="variance">How well this blow lands, by luck.</param>
    public static double GuardStrikes(ContentSet c, Raid raid, int guard, Foe foe, Func<double> variance)
    {
        if (!foe.Alive || raid.Guards[guard] <= 0) return 0; var spec = c.Config.Spec;
        var harm = Math.Min(foe.Hp, Formulas.Damage(spec.Combat, Assumed(c).CreatureTiers[c.Quests.Rules.Raids.GuardTier].Power, GuardsLevel(c, guard), Formulas.Mitigation(spec.Combat, foe.Armor, foe.Lf)) * variance());
        var low = spec.Sparing.BelowHp * foe.MaxHp; if (foe.Hp >= low && foe.Hp - harm < low) foe.StillToChoose = true;   // it gives up to a player, never to a guard
        foe.Hp -= harm; raid.ByGuards += harm; return harm;
    }

    /// <summary>A raider strikes a guard. Returns the harm. The last one standing never falls: the gate holds.</summary>
    public static double StrikesGuard(ContentSet c, Raid raid, Foe foe, int guard, Func<double> variance)
    {
        if (!foe.Fights || raid.Guards[guard] <= 0) return 0;
        var health = GuardsHealth(c, guard); var harm = BlowOf(c, foe) * variance() / health; var last = raid.Guards.Count(g => g > 0) == 1;
        raid.Guards[guard] = Math.Max(last ? 0.01 : 0, raid.Guards[guard] - harm); return harm * health;
    }
}

public sealed partial class LiveCombat
{
    private RaidRules RaidValues => QuestValues.Raids;

    /// <summary>They are here. The caller puts them on the road.</summary>
    public Raid BeginRaid(ulong world, int day) { RaidBegins(); return Life.Quests.Raid = Raids.Of(Life, world, day); }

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
        Spend(Life.Belongings!, bandage.Id, 1); if (raid.Guards[guard] < FormWords.HealedBelow) SavesLife(RaidValues.Guards[guard]); var by = Math.Min(bandage.Use!.Health, 1 - raid.Guards[guard]); if (by >= Dealings.WoundShare - 1e-9) HealsPerson(RaidValues.Guards[guard]); raid.Guards[guard] += by; var worth = by * Raids.GuardsHealth(_c, guard); if (Shared is not null) Shared.ForTheTown += worth; else raid.ByPlayer += worth; return QuestUse.Done;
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
        var share = RaidShare(foes); Life.Quests.Raid = null; Life.Quests.LastRaid = raid.Day;
        return raid.Missed || Fallen || share < RaidValues.Share ? new RaidResult(false, share, raid.ByAChampion) : Defended(raid, share, raid.Killed, HeldGate(foes));
    }

    /// <summary>The end of a raid that belongs to the world. The region says who did their part.</summary>
    /// <param name="killed">This player killed one of them.</param>
    /// <param name="alone">This player held the gate alone, see <see cref="FormDeeds.GatesHeld"/>.</param>
    public RaidResult RaidOver(Raid raid, bool defended, double share, bool killed, bool alone = false) { Life.Quests.LastRaid = raid.Day; return defended ? Defended(raid, share, killed, alone) : new RaidResult(false, share, raid.ByAChampion); }

    private RaidResult Defended(Raid raid, double share, bool killed, bool alone)
    {
        Life.Bump(Counters.TownsDefended); Deed(Reputation.TownRuler, "town_defended"); if (raid.ByAChampion && !killed) Karma.SavedATown(Life); CountRaid(raid, killed, alone);
        var earned = new EncounterSummary(); earned.NewSkills.AddRange(LifeEngine.CheckUnlocks(Life)); QuestsAfterRaid();
        return new RaidResult(true, share, raid.ByAChampion, earned);
    }
}
