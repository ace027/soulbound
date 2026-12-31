using System.Numerics;

namespace Soulbound.Rules;

/// <summary>Numbers tab, "Sleeping". First values.</summary>
public sealed class SleepSpec
{
    /// <summary>What a night in an inn costs. A camp and one's own house cost nothing.</summary>
    public int InnCoin { get; set; }
    /// <summary>Minutes of play awake before one can sleep again.</summary>
    public double AgainAfterMinutes { get; set; }
    /// <summary>Not with an enemy this near.</summary>
    public double EnemyMeters { get; set; }
    /// <summary>The hours at which a sleeper can choose to wake.</summary>
    public double Morning { get; set; }
    public double Dusk { get; set; }
    /// <summary>How long the screen is dark.</summary>
    public double DarkSeconds { get; set; }
    /// <summary>Races of these categories never sleep, and neither does whoever has one of these skills. They can wait for the morning instead.</summary>
    public string[] Never { get; set; } = [];
    public string[] NeverWith { get; set; } = [];
}

/// <summary>A night that is behind this life: at which <see cref="LifeState.WorldMinutes"/>, and how many minutes of the world it took.</summary>
internal readonly record struct SleptNight(double At, double Minutes);

public enum SleepPlace { Camp, House, Inn }
public enum WakeAt { Morning, Dusk }

/// <summary>Why one can't lie down now, or that one can.</summary>
public enum SleepUse
{
    Done, NotNow, /// <summary>In the middle of a fight, or hunted for what was just done.</summary>
    Fighting, /// <summary>Something has noticed the player, or an enemy is too near.</summary>
    Noticed, EnemyNear, /// <summary>The bell has rung, and raiders are on their way.</summary>
    Bell, /// <summary>A quest runs against the clock.</summary>
    Clock, TooSoon, TooPoor, /// <summary>The town keeps this life out.</summary>
    Shut, /// <summary>No bed of one's own here.</summary>
    NoBed, /// <summary>The house does nothing while its upkeep isn't paid.</summary>
    Unpaid, /// <summary>An oath held it back, with its one warning.</summary>
    Oath,
}

/// <summary>What only the caller sees: whether a foe has noticed the player, how far the nearest enemy is, if any is near, and whether raiders are on their way to the town here.</summary>
public readonly record struct AroundBed(bool Noticed = false, double? Enemy = null, bool Bell = false);

/// <summary>
/// A night in the game played alone. The world's hour goes on by the hours slept, and with it the day of the townspeople, the weather, news and mourning.
/// Everything that gives the player something or takes a trouble off them waits for time awake (<see cref="LifeState.WorldMinutes"/>, <see cref="LifeState.PlayMinutes"/>): a night only brings the morning.
/// In a shared world the clock can't jump for one player. There a night will be a minute of lying down, for health, Core and the oaths; nothing of that is built.
/// </summary>
public static class Sleeping
{
    private static SleepSpec Spec(ContentSet c) => c.Config.Spec.Sleep;
    /// <summary>Whether this body sleeps at all. One that doesn't can wait, which looks the same and breaks no oath.</summary>
    public static bool Sleeps(LifeState l) => !Spec(l.Content).Never.Contains(RaceSkills.BodyOf(l, lived: true).Category ?? l.Race.Category) && !RaceSkills.Of(l, lived: true).Exists(s => Spec(l.Content).NeverWith.Contains(s.Id));

    /// <summary>How many minutes of the world it is from an hour until one wakes.</summary>
    public static double Minutes(ContentSet c, double hour, WakeAt until)
    {
        var hours = ((until == WakeAt.Morning ? Spec(c).Morning : Spec(c).Dusk) - hour) % WorldClock.Hours; if (hours <= 1e-6) hours += WorldClock.Hours; return hours / WorldClock.Hours * c.Config.Spec.Time.InGameDayRealMinutes;
    }

    internal static void Check(ContentSet c, List<string> errs)
    {
        var s = Spec(c); if (s.InnCoin < 0 || s.AgainAfterMinutes <= 0 || s.EnemyMeters <= 0 || s.DarkSeconds <= 0 || s.Morning is < 0 or >= WorldClock.Hours || s.Dusk <= s.Morning || s.Dusk >= WorldClock.Hours) errs.Add("sleep: a number is out of range");
        foreach (var n in s.Never) if (c.Races.Values.All(r => r.Category != n)) errs.Add($"sleep: no race is '{n}'"); foreach (var id in s.NeverWith) if (!c.RaceSkills.ById.ContainsKey(id)) errs.Add($"sleep: unknown skill '{id}'");
    }
}

public sealed partial class LiveCombat
{
    /// <summary>What the caller sees around the player.</summary>
    public Func<AroundBed>? AroundBed { get; set; }
    /// <summary>Minutes of play until one can sleep again.</summary>
    public double SleepIn => Life.WokeAt is { } woke ? Math.Max(0, woke + Spec.Sleep.AgainAfterMinutes - Life.PlayMinutes) : 0;
    public int BedCoin(SleepPlace bed) => bed == SleepPlace.Inn ? Spec.Sleep.InnCoin : 0;

    /// <summary>Whether the player can lie down now, and if not, why.</summary>
    /// <param name="town">Where the inn is.</param>
    public SleepUse MaySleep(SleepPlace bed, string? town = null)
    {
        if (Shared is not null || Mirrors || Life.Belongings is null) return SleepUse.NotNow;
        switch (bed)
        {
            case SleepPlace.Camp when HereAt is not { } at || Camp is not { } camp || Vector2.Distance(camp.At, at) > Homes.Camp.RestMeters: return SleepUse.NoBed;
            case SleepPlace.House when HereAt is not { } at || House is not { } house || !Homes.House.Holds(house, at): return SleepUse.NoBed;
            case SleepPlace.House when !HouseWorks: return SleepUse.Unpaid;
            case SleepPlace.Inn when town is null: return SleepUse.NoBed;
            case SleepPlace.Inn when !Reputation.TownOpen(Life, town): return SleepUse.Shut;
        }
        if (!AtPeace || Alarmed || Life.Quests.Raid is not null) return SleepUse.Fighting; if (Stuck || Deep || Drowning || _raising is not null || _pitching is not null) return SleepUse.NotNow;
        var around = AroundBed?.Invoke() ?? new(); if (around.Noticed) return SleepUse.Noticed; if (around.Enemy < Spec.Sleep.EnemyMeters) return SleepUse.EnemyNear; if (around.Bell) return SleepUse.Bell;
        if (Life.Quests.Held.Exists(q => Quests.Open(Life, q).Any(w => w.Minutes > 0))) return SleepUse.Clock;
        return SleepIn > 0 ? SleepUse.TooSoon : Life.Belongings.Coin < BedCoin(bed) ? SleepUse.TooPoor : SleepUse.Done;
    }

    /// <summary>
    /// The player lies down and wakes so many minutes of the world later. The caller turns the hour, and makes the night shorter if a bell rings: see <see cref="Raids.NextBell"/>.
    /// Health and Core are full, unless even a long rest here wouldn't fill them. It cures nothing, and it brings nothing.
    /// </summary>
    public SleepUse Sleep(SleepPlace bed, double minutes, string? town = null)
    {
        if (MaySleep(bed, town) is not SleepUse.Done and var why) return why; if (minutes <= 0) return SleepUse.NotNow; var sleeps = Sleeping.Sleeps(Life); if (sleeps && OathStopsSleep()) return SleepUse.Oath;
        StopTaking(); StopWork(); StopTravel(); LowerGuard(); if (Riding) GetOff(); Life.Belongings!.Coin -= BedCoin(bed);
        Life.Nights.Add(new(Life.WorldMinutes, minutes)); if (Life.Nights.Count > NightsKept) Life.Nights.RemoveAt(0); Life.SleptMinutes += minutes; Life.WokeAt = Life.PlayMinutes;
        var stats = LifeEngine.Derive(Life); if (Life.LingeringDamage <= 0 && !Hurting) Life.Hp = Math.Max(Life.Hp, stats.MaxHp); if (Flow > Outfit.Drain(Life)) Life.Motes = Math.Max(Life.Motes, stats.MaxMotes);
        _nightOut = _nightDark = _sawDusk = _moonlit = false; _sky = null; _underSky = 0;   // a night slept through was not spent under the stars, and nobody met the weather that came meanwhile
        if (sleeps) Vows.Slept(Life.CurrentRegion); Life.Unlocks.Again(); Earns(); return SleepUse.Done;
    }
    /// <summary>As many as can lie between something and the day the last person hears of it, and more. Two nights are never closer than <see cref="SleepSpec.AgainAfterMinutes"/>.</summary>
    private const int NightsKept = 60;

    /// <summary>A bed is chosen on a page, where the clock of a fight stands still, so the second press may follow at once.</summary>
    private bool OathStopsSleep()
    {
        if (!Vows.Any) return false; var warned = Vows.Warns(OathAct.Sleep, Life.CurrentRegion); foreach (var id in warned) OathWarned?.Invoke(id); if (warned.Count > 0) return true;
        Broken(Vows.Does(OathAct.Sleep, Life.CurrentRegion)); return false;
    }
    /// <summary>The oaths that a night here would break, for the page where a bed is chosen.</summary>
    public IReadOnlyList<string> OathsAgainstSleep => Vows.Any && Sleeping.Sleeps(Life) ? Vows.Against(OathAct.Sleep, Life.CurrentRegion) : [];
}
