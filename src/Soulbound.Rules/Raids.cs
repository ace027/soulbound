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

    public static Raid Of(LifeState l, ulong world, int day)
    {
        var r = l.Content.Quests.Rules.Raids; var mighty = ByAChampion(l.Content, day);
        var raid = new Raid { Day = day, ByAChampion = mighty, Guards = [.. r.Guards.Select(id => Losses.Lives(l, id) ? 1.0 : -1)] }; var n = r.Count[0] + (int)(Share(world, day, 0xB22) * (r.Count[1] - r.Count[0] + 1));
        raid.Foes.AddRange(Enumerable.Repeat(mighty ? r.ChampionRaider : r.Raider, n)); if (mighty) raid.Foes.Add(r.Champion); else if (l.Stage >= r.LeaderFromStage) raid.Foes.Add(r.Leader);
        return raid;
    }
}

public sealed partial class LiveCombat
{
    private RaidRules RaidValues => QuestValues.Raids;

    /// <summary>They are here. The caller puts them on the road.</summary>
    public Raid BeginRaid(ulong world, int day) { RaidBegins(); return Life.Quests.Raid = Raids.Of(Life, world, day); }

    /// <summary>What a raider's blow would do to somebody without armor.</summary>
    private double BlowOf(Foe foe) => Formulas.Damage(Spec.Combat, Assumed.CreatureTiers[foe.Def.Tier].Power * _c.Config.Assumed.LiveCreatures.BlowPower.GetValueOrDefault(foe.Def.Id, 1), foe.Lf, 0);

    private double GuardsHealth(int guard) => Assumed.CreatureTiers[RaidValues.GuardTier].Hp * GuardsLevel(guard);
    private double GuardsLevel(int guard) => Formulas.LevelFactor(Spec.Levels, _c.People.ById[RaidValues.Guards[guard]].Level);

    /// <summary>A guard strikes a raider. Returns the harm.</summary>
    public double GuardStrikes(int guard, Foe foe)
    {
        if (Life.Quests.Raid is not { } raid || !foe.Alive || raid.Guards[guard] <= 0) return 0;
        var harm = Math.Min(foe.Hp, Formulas.Damage(Spec.Combat, Assumed.CreatureTiers[RaidValues.GuardTier].Power, GuardsLevel(guard), Formulas.Mitigation(Spec.Combat, foe.Armor, foe.Lf)) * Variance());
        var low = Sparing.BelowHp * foe.MaxHp; if (foe.Hp >= low && foe.Hp - harm < low) foe.StillToChoose = true;   // it gives up to a player, never to a guard
        foe.Hp -= harm; raid.ByGuards += harm; GuardHurts(foe, harm); if (InFight && _foes.Contains(foe)) Helps(RaidValues.Guards[guard]); Wake(foe); return harm;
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
        Spend(Life.Belongings!, bandage.Id, 1); if (raid.Guards[guard] < FormWords.HealedBelow) SavesLife(RaidValues.Guards[guard]); var by = Math.Min(bandage.Use!.Health, 1 - raid.Guards[guard]); raid.Guards[guard] += by; raid.ByPlayer += by * GuardsHealth(guard); return QuestUse.Done;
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
        var share = RaidShare(foes); Life.Quests.Raid = null; Life.Quests.LastRaid = raid.Day;
        if (raid.Missed || Fallen || share < RaidValues.Share) return new RaidResult(false, share, raid.ByAChampion);
        Life.Bump(Counters.TownsDefended); Deed(Reputation.TownRuler, "town_defended"); if (raid.ByAChampion && !raid.Killed) Karma.SavedATown(Life); CountRaid(raid, foes);
        var earned = new EncounterSummary(); earned.NewSkills.AddRange(LifeEngine.CheckUnlocks(Life)); QuestsAfterRaid();
        return new RaidResult(true, share, raid.ByAChampion, earned);
    }
}
