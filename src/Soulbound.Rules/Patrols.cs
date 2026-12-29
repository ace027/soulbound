namespace Soulbound.Rules;

// Numbers tab, "Bounty patrols", and the Factions tab, "Bounties". The numbers are the "patrols" rules of factions.json.

public sealed class PatrolRules
{
    /// <summary>Those with people in the Sunfields, in the order that settles a tie.</summary>
    public string[] Factions { get; set; } = [];
    public string Soldier { get; set; } = "";
    public string Leader { get; set; } = "";
    /// <summary>How many soldiers come, by the standing it takes, and from where on somebody leads them.</summary>
    public PatrolSize[] Sizes { get; set; } = [];
    /// <summary>The hours of the day between which they come.</summary>
    public double[] Hours { get; set; } = [];
    /// <summary>A life this young is left alone, in in-game days.</summary>
    public double FromDay { get; set; }
    /// <summary>Never this near a town, and this far off when they come.</summary>
    public double TownMeters { get; set; }
    public double FromMeters { get; set; }
    /// <summary>They give up for the day once nobody has seen the player for this long.</summary>
    public double GiveUpSeconds { get; set; }
    /// <summary>What a faction thinks of somebody whose bounty was paid.</summary>
    public double Settled { get; set; }
    /// <summary>Guards at their posts go for the Hunted this near them, but not beside the trader at the gate.</summary>
    public double GuardMeters { get; set; }
    public double NeutralMeters { get; set; }
}

public sealed class PatrolSize
{
    public double From { get; set; }
    public int Soldiers { get; set; }
    public bool Led { get; set; }
}

/// <summary>Those who are out for the bounty on one life.</summary>
public sealed class Patrol
{
    public required string Faction { get; init; }
    public required int Day { get; init; }
    public required int Soldiers { get; init; }
    public bool Led { get; init; }
}

public static class Patrols
{
    /// <summary>Whoever hunts this life and thinks worst of it.</summary>
    public static string? Hunter(LifeState l) => l.Content.Factions.Rules.Patrols.Factions.Where(f => Reputation.TierOf(l, f) == Tier.Hunted).MinBy(f => Reputation.Of(l, f));

    public static Patrol Of(LifeState l, string faction, int day)
    {
        var at = Reputation.Of(l, faction); var size = l.Content.Factions.Rules.Patrols.Sizes.Where(s => at <= s.From).MinBy(s => s.From)!;
        return new Patrol { Faction = faction, Day = day, Soldiers = size.Soldiers, Led = size.Led };
    }

    /// <summary>The hour they set out on a day of the world, the same for everybody in it.</summary>
    public static double Hour(ContentSet c, ulong world, int day)
    {
        var z = (world ^ 0xC33) + (ulong)(day + 1) * 0x9E3779B97F4A7C15UL; z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL; z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        var h = c.Factions.Rules.Patrols.Hours; return h[0] + (h[1] - h[0]) * (((z ^ (z >> 31)) >> 11) / (double)(1UL << 53));
    }

    /// <summary>Whether the Peaceful Vow keeps guards and patrols away. One that was taken to get out of a hunt doesn't, until the hunt is over.</summary>
    public static bool Sheltered(LifeState l) => l.VowKeeper && !l.VowUnderHunt;

    /// <summary>Whether one would come for this life now, if it is somewhere in the open. Those the vow of peace shelters are never hunted down, and neither is a life that has only just begun.</summary>
    public static bool Due(LifeState l, ulong world, int day, double hour) =>
        l.LastPatrol < day && l.Patrol is null && !Sheltered(l) && l.Quests.Raid is null && hour >= Hour(l.Content, world, day)
        && l.ClockMinutes - l.BornClockMinutes >= l.Content.Factions.Rules.Patrols.FromDay * l.Content.Config.Spec.Time.InGameDayRealMinutes && Hunter(l) is not null;
}

/// <summary>Being hunted, in a played life.</summary>
public sealed partial class LiveCombat
{
    /// <summary>They got the player, and the bounty was paid.</summary>
    public event Action<string>? BountyPaid;

    private PatrolRules PatrolValues => Factions.Patrols;

    /// <summary>The player takes the Peaceful Vow. It is no way out of a hunt that is on already.</summary>
    public void TakeVow() { if (Life.VowKeeper) return; Life.VowKeeper = true; Life.VowUnderHunt = Alarmed || Patrols.Hunter(Life) is not null; }
    private void HuntOver() { if (Life.VowUnderHunt && !Alarmed && Patrols.Hunter(Life) is null) Life.VowUnderHunt = false; }

    /// <summary>They set out. The caller puts them there, out of sight.</summary>
    public Patrol? BeginPatrol(ulong world, int day, double hour)
    {
        if (!AtPeace || Alarmed || !Patrols.Due(Life, world, day, hour)) return null;
        Life.LastPatrol = day; return Life.Patrol = Patrols.Of(Life, Patrols.Hunter(Life)!, day);
    }

    /// <summary>One of them, with whatever anybody of that strength carries.</summary>
    public static void Hunts(Foe foe, Patrol patrol) { foe.Side = patrol.Faction; foe.Patrol = true; }

    /// <summary>Beaten, gone, or done with it.</summary>
    public void EndPatrol() => Life.Patrol = null;

    /// <summary>The player fell. If it was to those who came for the bounty, it is paid, and the faction has no more reason to hunt them, whether or not somebody brings them back.</summary>
    private void BountyTaken()
    {
        Alarmed = false; if (Life.Patrol is not { } patrol || KilledBy is not { } by || by != PatrolValues.Soldier && by != PatrolValues.Leader) return;
        Tell(Reputation.PayBounty(Life, patrol.Faction)); BountyPaid?.Invoke(patrol.Faction);
    }
}
