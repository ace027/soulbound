namespace Soulbound.Rules;

// Numbers tab, "Amends", and the Factions tab, "Making amends". What a wrong costs is in factions.json and quests.json, and how it is made right in the "amends" rules of factions.json.

public sealed class AmendsRules
{
    /// <summary>What a guard asks for each point lost. It is also what a wrong is worth in coin.</summary>
    public int CoinPerPoint { get; set; }
    /// <summary>The wronged person asks for this many times the worth of the damage.</summary>
    public double Times { get; set; }
    /// <summary>The share of the lost reputation that comes back.</summary>
    public double Returns { get; set; }
    /// <summary>How long the gate stays shut for whoever doesn't pay a fine.</summary>
    public double OutsideDays { get; set; }
}

/// <summary>What one wrong changed with one faction, and where it stood before.</summary>
public sealed class WrongCost
{
    public required string Faction { get; init; }
    public required double By { get; init; }
    public required double From { get; set; }
}

/// <summary>Something this life did to a person that isn't forgiven yet.</summary>
public sealed class Wrong
{
    public required string Person { get; init; }
    /// <summary>"lie", "threat", "promise", "struck" or "robbed".</summary>
    public required string Kind { get; init; }
    /// <summary>When it was done. The memory of it has the same minute.</summary>
    public required double Minute { get; init; }
    public List<WrongCost> Cost { get; } = [];
    /// <summary>Half of the lost reputation is back, so it never comes a second time.</summary>
    public bool Returned { get; internal set; }
    /// <summary>A guard saw it, and asks for a fine.</summary>
    public bool Caught { get; internal set; }
    /// <summary>The small job that makes up for it, once it was taken on.</summary>
    public string? Job { get; internal set; }
    /// <summary>What a theft took: its worth at the listed price, and the coin and goods a guard can still take back.</summary>
    public double Worth { get; internal set; }
    public int Coin { get; internal set; }
    public Dictionary<string, int> Goods { get; } = [];
}

/// <summary>Why a wrong can't be made right now, or that it can.</summary>
public enum AmendUse { Done, NotNow, Tomorrow, Hunted, NoCoin, AtIt, Full, NoJob }

public static class Amends
{
    /// <summary>The oldest wrong this person hasn't forgiven.</summary>
    public static Wrong? Owed(LifeState l, PersonDef p) => l.Wrongs.Find(w => w.Person == p.Id);

    /// <summary>The points such a wrong costs when it is told, whether or not this one was.</summary>
    public static double Points(ContentSet c, string kind) => Math.Abs(kind == "promise" ? c.Quests.Rules.Broken : c.Factions.Rules.Deeds[kind]);

    /// <summary>What the person asks for it in coin.</summary>
    public static int Price(ContentSet c, Wrong w) => (int)Math.Round((w.Kind == Theft.Robbed ? w.Worth : Points(c, w.Kind) * c.Factions.Rules.Amends.CoinPerPoint) * c.Factions.Rules.Amends.Times);

    /// <summary>What a guard asks for it: by the points that were really lost.</summary>
    public static int Fine(ContentSet c, Wrong w) => w.Cost.Count == 0 ? 0 : (int)Math.Ceiling(Math.Abs(w.Cost[0].By) * c.Factions.Rules.Amends.CoinPerPoint - 1e-9);

    /// <summary>The wrongs a guard has seen and nobody has settled.</summary>
    public static IEnumerable<Wrong> Caught(LifeState l) => l.Wrongs.Where(w => w.Caught && !w.Returned);

    /// <summary>The small job this person asks for instead of coin: one without any foes that this life can do now. The world's seed picks it, so asking again changes nothing.</summary>
    public static QuestDef? Job(LifeState l, ulong world, Wrong w)
    {
        var home = l.Content.People.ById[w.Person].Home; var elsewhere = l.Content.People.Towns.Towns.Exists(t => t.Id == home); if (elsewhere && l.World is null) return null; var all = elsewhere ? l.Towns.Errands(l.Content, l.World!.Seed).Values.Where(q => q.Town == home) : l.Content.Quests.Quests;
        var state = world ^ (ulong)(People.DayAt(l, w.Minute) + 1) * 0x9E3779B97F4A7C15UL; foreach (var letter in w.Person) state = (state ^ letter) * 0x100000001B3UL;
        ulong By(QuestDef q) { var z = state; foreach (var letter in q.Id) z = (z ^ letter) * 0x100000001B3UL; z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL; return z ^ (z >> 27); }
        return all.Where(q => q.Small && q.Foes.Count == 0 && Quests.Holds(l, q.Id) is null && Losses.CanBeDone(l, q) && (Reputation.TownOpen(l, elsewhere ? home : People.TownHome) || Quests.Outside(l.Content, q))).MinBy(By);
    }

    /// <summary>Half of what was lost comes back with every faction that lost through it. Whoever gained by it gives that back, or lying and paying for it would buy the friendship of somebody's enemies.</summary>
    internal static List<(string Faction, double By)> GiveBack(LifeState l, Wrong w)
    {
        if (w.Returned) return []; w.Returned = true; w.Caught = false;
        foreach (var c in w.Cost) if (c.By > 0) foreach (var later in l.Wrongs.Where(o => o != w && !o.Returned).SelectMany(o => o.Cost)) if (later.Faction == c.Faction && later.By > 0) later.From = Math.Min(later.From, c.From);
        return Reputation.Undo(l, w.Cost, l.Content.Factions.Rules.Amends.Returns);
    }

    /// <summary>The person lets it go. The memory stays, and weighs nothing any more.</summary>
    internal static void Forgive(LifeState l, Wrong w)
    {
        l.Wrongs.Remove(w); var kept = People.Known(l, l.Content.People.ById[w.Person]).Memories; var kind = w.Kind == "promise" ? "lie" : w.Kind;
        var at = kept.FindIndex(m => m.Kind == kind && m.Minute == w.Minute); if (at >= 0) kept[at] = new Memory("forgave", w.Minute);
        if (l.HasMet(Counters.ForgaveSet, w.Person)) return; l.AddDistinct(Counters.ForgaveSet, w.Person); l.Bump(Counters.PeopleMadeRight);
    }
}

/// <summary>Doing wrong and making it right, in a played life.</summary>
public sealed partial class LiveCombat
{
    /// <summary>Whether a guard is close enough to have seen what was done to this person. The caller knows who stands where.</summary>
    public Func<PersonDef, bool>? GuardSees { get; set; }
    /// <summary>Somebody has forgiven the player.</summary>
    public event Action<PersonDef>? Forgiven;

    private AmendsRules AmendValues => Factions.Amends;

    /// <summary>A person was wronged. They remember it, and if it is told, their faction hears of it.</summary>
    private Wrong Wronged(PersonDef p, string kind, bool told, double? by = null, bool held = false)
    {
        People.Remember(Life, p, kind == "promise" ? "lie" : kind); var w = new Wrong { Person = p.Id, Kind = kind, Minute = Life.WorldMinutes }; Life.Wrongs.Add(w); if (!told) return w;
        var changed = Cost(w, p.Faction, by ?? Factions.Deeds[kind], held); w.Caught = kind is "threat" or "struck" && !held && !Alarmed && Amends.Fine(_c, w) > 0 && GuardSees?.Invoke(p) == true; Tell(changed); return w;
    }

    /// <summary>What it costs once it is told, kept with the wrong.</summary>
    private List<(string Faction, double By)> Cost(Wrong w, string faction, double by, bool held)
    {
        var before = Life.Standings.ToDictionary(s => s.Key, s => s.Value.Now); var changed = Reputation.Deed(Life, faction, by, held);
        foreach (var (who, moved) in changed) w.Cost.Add(new WrongCost { Faction = who, By = moved, From = before[who] }); return changed;
    }

    /// <summary>Whether this wrong can be talked about now. Even those who say nothing else to the player hear this.</summary>
    public AmendUse MayAmend(Wrong w)
    {
        if (!AtPeace) return AmendUse.NotNow;
        if (w.Job is not null) return AmendUse.AtIt;
        if (Reputation.TierOf(Life, _c.People.ById[w.Person].Faction) == Tier.Hunted) return AmendUse.Hunted;
        return People.DayAt(Life, w.Minute) >= People.DayOf(Life) ? AmendUse.Tomorrow : AmendUse.Done;
    }

    public AmendUse MayPay(Wrong w) => MayAmend(w) is not AmendUse.Done and var why ? why : (Life.Belongings?.Coin ?? 0) < Amends.Price(_c, w) ? AmendUse.NoCoin : AmendUse.Done;

    /// <summary>Pay the wronged person twice what the damage was worth.</summary>
    public AmendUse PayFor(Wrong w)
    {
        if (!Life.Wrongs.Contains(w)) return AmendUse.NotNow; if (MayPay(w) is not AmendUse.Done and var why) return why;
        Life.Belongings!.Coin -= Amends.Price(_c, w); MadeRight(w); return AmendUse.Done;
    }

    public AmendUse MayWorkFor(Wrong w, ulong world) => MayAmend(w) is not AmendUse.Done and var why ? why : Life.Quests.Held.Count >= QuestValues.Held ? AmendUse.Full : Amends.Job(Life, world, w) is null ? AmendUse.NoJob : AmendUse.Done;

    /// <summary>Take on the small job that makes up for it.</summary>
    public AmendUse WorkFor(Wrong w, ulong world)
    {
        if (!Life.Wrongs.Contains(w)) return AmendUse.NotNow; if (MayWorkFor(w, world) is not AmendUse.Done and var why) return why;
        w.Job = Amends.Job(Life, world, w)!.Id; Life.Quests.Held.Add(new HeldQuest { Id = w.Job, For = w.Person, Since = Life.PlayMinutes }); return AmendUse.Done;
    }

    /// <summary>The wrong a held job makes up for.</summary>
    private Wrong? MadeUpBy(HeldQuest q) => q.For is null ? null : Life.Wrongs.Find(w => w.Person == q.For && w.Job == q.Id);

    private void MadeRight(Wrong w) { var p = _c.People.ById[w.Person]; var back = Amends.GiveBack(Life, w); Amends.Forgive(Life, w); Tell(back); Forgiven?.Invoke(p); }

    /// <summary>What the guard who saw it asks for, or 0.</summary>
    public int Fine => Amends.Caught(Life).Sum(w => Amends.Fine(_c, w));
    /// <summary>Whether the coin is enough for the fine once stolen coin has gone back.</summary>
    public bool CanPayFine => Fine > 0 && (Life.Belongings?.Coin ?? 0) >= Fine + Amends.Caught(Life).Sum(w => w.Coin);

    /// <summary>Pay the fine. The town is content, and the wronged person has still to be asked.</summary>
    public bool PayFine()
    {
        if (!CanPayFine || Life.Belongings is not { } own) return false; var fine = Fine; foreach (var w in Amends.Caught(Life)) TakesBack(w);
        own.Coin -= fine; Tell([.. Amends.Caught(Life).ToList().SelectMany(w => Amends.GiveBack(Life, w)).GroupBy(b => b.Faction).Select(b => (b.Key, b.Sum(x => x.By)))]); return true;
    }

    /// <summary>No fine, so a day outside the gate. The guard asks no more, and nothing comes back by it.</summary>
    public void RefuseFine()
    {
        if (Fine == 0) return;
        foreach (var w in Amends.Caught(Life).ToList()) { TakesBack(w); w.Caught = false; } Reputation.Shut(Life, Life.WorldMinutes + AmendValues.OutsideDays * Spec.Time.InGameDayRealMinutes, atLeast: false);
    }
}
