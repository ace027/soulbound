namespace Soulbound.Rules;

public sealed class StealthSpec
{
    public double SneakSpeed { get; set; }
    public double Sneaking { get; set; }
    public double SneakingInHeavyArmor { get; set; }
    public double Behind { get; set; }
    public double BehindDegrees { get; set; }
    public double DimLight { get; set; }
    public double LeastMeters { get; set; }
    public double NoticeSeconds { get; set; }
    public double MeldMotes { get; set; }
    public double MeldSeconds { get; set; }
    /// <summary>What a blow at a creature that is neither wary nor fighting is multiplied by.</summary>
    public double StrikeFromHiding { get; set; } = 1;
    public double SearchSeconds { get; set; }
    public double AmbushSignSeconds { get; set; }
    public double DangerSenseSignSeconds { get; set; }
    public double UnseenSecondsPerCreaturePerDay { get; set; }
}

/// <summary>How someone moves past a creature. <paramref name="OffFace"/> is how many degrees from the way it faces they are: 0 is right in front, 180 right behind.</summary>
public readonly record struct Approach(bool Sneaking, double OffFace, bool Dim, bool Melded = false);

public static class Stealth
{
    private static StealthSpec Spec(LifeState l) => l.Content.Config.Spec.Stealth;

    /// <summary>The distance at which a creature notices this player. Someone who doesn't sneak is noticed at its <paramref name="usual"/> distance, from any side and in any light.</summary>
    public static double NoticeMeters(LifeState l, double usual, Approach how)
    {
        usual *= (1 + Imbuing.Adds(l, Imbuing.Noticed)) * (l.Played ? l.Powers.Race.Noticed(new RaceMoment { Dim = how.Dim }) : 1); var s = Spec(l); if (!how.Sneaking && !(how.Melded && how.Dim)) return usual;
        if (how.Melded && how.Dim) return Math.Min(usual, s.LeastMeters);
        if (how.Sneaking && how.OffFace > 180 - s.BehindDegrees / 2 && l.Played && l.Powers.Race.Silent) return 0;   // no step of theirs is ever heard
        var meters = usual * (Water.HeavyArmor(l) ? s.SneakingInHeavyArmor : s.Sneaking) * (how.OffFace > 180 - s.BehindDegrees / 2 ? s.Behind : 1) * (how.Dim ? s.DimLight : 1);
        return Math.Min(usual, Math.Max(s.LeastMeters, meters));
    }

    /// <summary>How long before its first blow a hidden creature gives itself away.</summary>
    public static double AmbushSignSeconds(LifeState l) => LifeEngine.IsActive(l, "danger_sense") ? Spec(l).DangerSenseSignSeconds : Spec(l).AmbushSignSeconds;
}

public enum Awareness { Calm, Wary, Noticed }

/// <summary>One creature's attention for one player. Whoever sneaks has a moment to step back; anyone else is noticed at once.</summary>
public sealed class Watch
{
    private double _wary;

    public Awareness Now { get; private set; }
    /// <summary>How sure it is, from 0 to 1.</summary>
    public double Share { get; private set; }

    /// <param name="usual">The creature's own notice distance.</param>
    /// <param name="inSight">Nothing stands between them.</param>
    public Awareness Step(LifeState l, double seconds, double meters, double usual, Approach how, bool inSight = true)
    {
        if (Now == Awareness.Noticed) return Now;
        if (!inSight || meters >= Stealth.NoticeMeters(l, usual, how)) { Forget(); return Now; }
        var takes = l.Content.Config.Spec.Stealth.NoticeSeconds; _wary += seconds; Share = !how.Sneaking && !how.Melded || _wary >= takes - 1e-9 ? 1 : _wary / takes;
        return Now = Share >= 1 ? Awareness.Noticed : Awareness.Wary;
    }

    public void Forget() { _wary = 0; Share = 0; Now = Awareness.Calm; }

    /// <summary>A blow now would come out of hiding.</summary>
    public bool Unaware => Now == Awareness.Calm;

    public void Keep(Keeper k) { _wary = k.It(_wary); Share = k.It(Share); Now = k.Pick(Now); }
}

/// <summary>Time spent unseen near foes, which counts at most a minute per creature in an in-game day. So nobody can crouch beside one boar and walk away.</summary>
public sealed class UnseenTime
{
    private readonly Dictionary<Foe, double> _today = [];
    private long _day;

    /// <summary>Seconds that count toward deeds out of this long near a calm creature. <paramref name="creature"/> is that one creature, not its kind.</summary>
    public double Count(LifeState l, Foe creature, double seconds, double meters, double usual, bool hidden)
    {
        var day = (long)((l.PlayMinutes + l.AwayMinutes) / l.Content.Config.Spec.Time.InGameDayRealMinutes); if (day != _day) { _today.Clear(); _day = day; }
        if (!hidden || meters >= usual) return 0;
        var before = _today.GetValueOrDefault(creature); var counted = Math.Clamp(l.Content.Config.Spec.Stealth.UnseenSecondsPerCreaturePerDay - before, 0, seconds);
        _today[creature] = before + counted; return counted;
    }

    /// <summary>Those creatures aren't here any more. Others stand in their place, and each counts anew, as another creature would.</summary>
    public void Forget() => _today.Clear();

    public void Keep(Keeper k) { k.All(_today, k.Who, k.It); _day = k.It(_day); }
}
