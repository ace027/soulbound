namespace Soulbound.Rules;

// Numbers tab, "Reputation values" (a theft that is seen) and "Theft". The numbers and the places are the "theft" rules of factions.json.

/// <summary>Somewhere things lie about that belong to somebody, or a locked box.</summary>
public sealed class TheftPlace
{
    public string Id { get; set; } = "";
    /// <summary>Whose it is. Nobody misses what is in the boxes of raiders and bandits, so that is no theft.</summary>
    public string? Owner { get; set; }
    /// <summary>It has a lock, and coin in it beside the thing.</summary>
    public bool Locked { get; set; }
    /// <summary>In the towns of the seed: what it stands beside, such as "forge" or "inn".</summary>
    public string By { get; set; } = "";
    /// <summary>What may lie there, and how many of it. The world's seed picks one each time.</summary>
    public TheftGoods[] Holds { get; set; } = [];
}

public sealed class TheftGoods
{
    public string Id { get; set; } = "";
    public int Count { get; set; } = 1;
}

public sealed class TheftRules
{
    /// <summary>How long it takes: to pick up what lies there, to open a lock without and with Lockpicking, and to empty a pocket.</summary>
    public double Seconds { get; set; }
    public double LockSeconds { get; set; }
    public double LockSecondsWithSkill { get; set; }
    public double PocketSeconds { get; set; }
    /// <summary>A place has something new after so many in-game days, and a townsperson's pocket after so many.</summary>
    public double PlaceDays { get; set; }
    public double PocketDays { get; set; }
    public int BoxCoin { get; set; }
    public int PocketCoin { get; set; }
    /// <summary>What a theft costs when it is seen: this much, one more for each so much worth, and never more than the last.</summary>
    public double Costs { get; set; }
    public double CoinPerPoint { get; set; }
    public double CostsMost { get; set; }
    /// <summary>Someone who looks further away than this doesn't see a hand in their own pocket.</summary>
    public double BesideDegrees { get; set; }
    public double PocketMeters { get; set; }
    /// <summary>The base weight of a theft as an event, and the affinities it feeds.</summary>
    public double Weight { get; set; }
    public string[] Tags { get; set; } = [];
    public List<TheftPlace> Places { get; set; } = [];
    /// <summary>What every town of the seed has of it. The owner is a post.</summary>
    public List<TheftPlace> Town { get; set; } = [];

    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, TheftPlace[]> _made = [];
    /// <summary>The same in one of these towns, with its own people.</summary>
    public IReadOnlyList<TheftPlace> In(string town) => _made.GetOrAdd(town, t => [.. Town.Select(p => new TheftPlace { Id = Townsfolk.Id(t, p.Id), Owner = p.Owner is { } post ? Townsfolk.Id(t, post) : null, Locked = p.Locked, By = p.By, Holds = p.Holds })]);
}

/// <summary>When something was last taken from a place or a pocket, and what the owner knows of it.</summary>
public sealed class Taken
{
    /// <summary>When there is something again, in minutes of this life.</summary>
    public required double Back { get; init; }
    public required double Minute { get; init; }
    /// <summary>Whose it was, if nobody saw who took it.</summary>
    public string? Missed { get; init; }
}

/// <summary>Why nothing can be taken here now, or that it can.</summary>
public enum TheftUse { Done, NotNow, Bare, NeedsSkill, TooHeavy }

public static class Theft
{
    public const string Lockpicking = "lockpicking", PhantomThief = "phantom_thief", Sneak = "goblin_sneak", Scrounger = "goblin_scrounger", Robbed = "robbed";

    private static TheftRules Rules(ContentSet c) => c.Factions.Rules.Theft;
    public static TheftPlace Place(ContentSet c, string id) => Rules(c).Places.Find(p => p.Id == id) ?? (id.IndexOf('.') is > 0 and var dot && c.People.Towns.Towns.Exists(t => t.Id == id[..dot]) ? Rules(c).In(id[..dot]).FirstOrDefault(p => p.Id == id) : null) ?? throw new UnknownContentException(id);
    /// <summary>What people call it.</summary>
    public static string Called(ContentSet c, TheftPlace p) => c.Strings[$"theft.{p.Id[(p.Id.IndexOf('.') + 1)..]}"];

    /// <summary>Whoever has learned it can do it. A skill that slept is awake again with the first use, as with gathering.</summary>
    public static bool Knows(LifeState l, string skill) => l.Skills.ContainsKey(skill);

    /// <summary>The goblin forms' own ways: past somebody in a dodge, and in the middle of a fight.</summary>
    public static bool Dashes(LifeState l) => l.FormsTaken.Contains(Sneak);
    public static bool LightFingers(LifeState l) => l.FormsTaken.Contains(Scrounger);

    /// <summary>Whether there is something to take. Where nobody holds the post there is nothing.</summary>
    public static bool Here(LifeState l, TheftPlace p) => Ready(l, p.Id) && (p.Owner is null || Losses.Lives(l, People.Now(l, p.Owner).Id));
    private static bool Ready(LifeState l, string key) => !l.Thefts.TryGetValue(key, out var taken) || l.WorldMinutes >= taken.Back;
    internal static string Pocket(PersonDef p) => $"pocket:{p.Id}";
    public static bool HasPurse(LifeState l, PersonDef p) => !p.Child && Ready(l, Pocket(p));
    /// <summary>People carry coin. So do the raiders and soldiers among the creatures, until it is gone.</summary>
    public static bool HasPurse(Foe foe) => foe.Def.Surrenders && foe.Def.Family != "dragonkin" && foe is { Person: null, ForQuest: null, Raids: false, Empty: false, Robbed: false, Alive: true };

    /// <summary>What lies in a place now. The same world always has the same, until somebody takes it.</summary>
    public static Find What(LifeState l, ulong world, TheftPlace p)
    {
        var z = world ^ 0x7EF7; foreach (var letter in p.Id) z = (z ^ letter) * 0x100000001B3UL; z += (ulong)(l.Thefts.TryGetValue(p.Id, out var last) ? People.DayAt(l, last.Minute) + 1 : 0) * 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL; z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL; z ^= z >> 31;
        var find = new Find { Coin = p.Locked ? Rules(l.Content).BoxCoin : 0 }; if (p.Holds.Length > 0) { var one = p.Holds[z % (ulong)p.Holds.Length]; find.Add(one.Id, one.Count); } return find;
    }

    /// <summary>What it is worth at the listed price.</summary>
    public static double Worth(ContentSet c, Find f) => f.Coin + f.Goods.Sum(g => Outfit.Price(c, c.Materials[g.Key]) * g.Value);

    /// <summary>What it costs with the owner's faction if somebody saw it, below zero.</summary>
    public static double Cost(ContentSet c, double worth) { var r = Rules(c); return -Math.Min(r.CostsMost, r.Costs + Math.Floor(worth / r.CoinPerPoint + 1e-9)); }

    /// <summary>Whether somebody awake sees what the player does. The same rules as for creatures: sneaking, a turned back and dim light help.</summary>
    public static bool Sees(LifeState l, double meters, Approach how) => meters < Stealth.NoticeMeters(l, l.Content.Factions.Rules.WitnessMeters, how);

    /// <summary>Something of this person's went missing yesterday, and they don't know who has it.</summary>
    public static bool Misses(LifeState l, PersonDef p) => l.Thefts.Values.Any(t => t.Missed == p.Id && People.DayAt(l, t.Minute) == People.DayOf(l) - 1);
}

/// <summary>What came of a theft. <paramref name="From"/> is a place, a pocket, or a creature's kind.</summary>
/// <param name="Owner">Whose it was, if that is somebody of the town.</param>
/// <param name="SeenBy">Everybody who saw it. The one robbed may be among them.</param>
/// <param name="Unseen">It counts for the deeds that ask for thefts nobody saw.</param>
public sealed record Theirs(string From, PersonDef? Owner, Find Got, Find TooHeavy, IReadOnlyList<string> SeenBy, bool Unseen, EncounterSummary Summary);

/// <summary>Taking what isn't yours, in a played life. The caller knows where things lie, who stands near and which way they look; this decides what comes of it.</summary>
public sealed partial class LiveCombat
{
    /// <summary>Everybody of the town who sees the player at this moment.</summary>
    public Func<IEnumerable<string>>? Onlookers { get; set; }
    /// <summary>Something was taken.</summary>
    public event Action<Theirs>? Stole;

    private TheftRules TheftValues => Factions.Theft;
    private TheftPlace? _robbing;
    private string? _pocket;
    private Foe? _purse;
    private double _robbedAt, _robbedIn;

    /// <summary>The player has a hand in something that isn't theirs.</summary>
    public bool Stealing => _robbing is not null || _pocket is not null || _purse is not null;
    public double StealingShare => Stealing ? Math.Clamp(1 - (_robbedAt - Time) / _robbedIn, 0, 1) : 0;
    public TheftPlace? StealingFrom => _robbing;
    public string? PocketOf => _pocket;
    public Foe? PurseOf => _purse;

    /// <summary>While a raid is on or the guards are after the player, there is nothing to take.</summary>
    private bool Quiet => Life.Quests.Raid is null && !Alarmed && Life.Belongings is not null;
    private bool HandsFree => !Fallen && !Stuck && !Deep && !Dodging && !Helpless && Time >= _busyUntil && !Stealing && !Riding;

    public TheftUse MaySteal(TheftPlace p) => !AtPeace || !Quiet ? TheftUse.NotNow : Theft.Here(Life, p) ? TheftUse.Done : TheftUse.Bare;

    /// <summary>Whether the player could empty this person's pocket now. Only a Phantom Thief can while they are awake, and only when they look elsewhere.</summary>
    /// <param name="offFace">How far from the way they look the player stands, in degrees.</param>
    public TheftUse MayRob(PersonDef p, double offFace) =>
        !AtPeace || !Quiet ? TheftUse.NotNow : !Theft.HasPurse(Life, p) ? TheftUse.Bare : !Theft.Knows(Life, Theft.PhantomThief) ? TheftUse.NeedsSkill : offFace < TheftValues.BesideDegrees ? TheftUse.NotNow : TheftUse.Done;

    /// <summary>The same for a creature that carries coin. Whoever sleeps or is stunned can be robbed by anybody.</summary>
    public TheftUse MayRob(Foe foe, double offFace)
    {
        if (!Quiet || foe.GaveUp) return TheftUse.NotNow; if (!Theft.HasPurse(foe)) return TheftUse.Bare; if (HelplessFor(foe) > 0) return TheftUse.Done;
        if (_foes.Contains(foe)) return Theft.LightFingers(Life) ? TheftUse.Done : TheftUse.NeedsSkill;
        return !Theft.Knows(Life, Theft.PhantomThief) ? TheftUse.NeedsSkill : offFace < TheftValues.BesideDegrees ? TheftUse.NotNow : TheftUse.Done;
    }

    /// <summary>There is room for at least one of what lies there. A box always gives its coin.</summary>
    private bool Fits(TheftPlace p) => p.Locked || Theft.What(Life, WorldSeed?.Invoke() ?? 0, p).Goods.Keys.Any(id => Outfit.Fits(Life, Outfit.Weight(_c, _c.Materials[id])));

    public TheftUse Steal(TheftPlace p) { if (!HandsFree) return TheftUse.NotNow; if (MaySteal(p) is not TheftUse.Done and var why) return why; if (!Fits(p)) return TheftUse.TooHeavy; _robbing = p; Begins(p.Locked ? Theft.Knows(Life, Theft.Lockpicking) ? TheftValues.LockSecondsWithSkill : TheftValues.LockSeconds : TheftValues.Seconds); return TheftUse.Done; }
    public TheftUse Rob(PersonDef p, double offFace) { if (!HandsFree) return TheftUse.NotNow; if (MayRob(p, offFace) is not TheftUse.Done and var why) return why; _pocket = p.Id; Begins(TheftValues.PocketSeconds); return TheftUse.Done; }
    public TheftUse Rob(Foe foe, double offFace) { if (!HandsFree) return TheftUse.NotNow; if (MayRob(foe, offFace) is not TheftUse.Done and var why) return why; _purse = foe; Begins(TheftValues.PocketSeconds); return TheftUse.Done; }
    private void Begins(double seconds) { LowerGuard(); CurrentSwing = null; StopWork(); _robbedIn = seconds; _robbedAt = _busyUntil = Time + seconds; }

    /// <summary>The player let go, moved away or was struck. Nothing was done.</summary>
    public void StopStealing() { if (!Stealing) return; _robbing = null; _pocket = null; _purse = null; _busyUntil = Math.Min(_busyUntil, Time); }

    /// <summary>A Goblin Sneak's dodge went past somebody. From people of the town only if they were sneaking when it began, or every dodge in a street would be a theft.</summary>
    public bool Dash(PersonDef p, double offFace, bool sneaked) { if (Mirrors || !Theft.Dashes(Life) || !sneaked || !AtPeace || !Quiet || !Theft.HasPurse(Life, p)) return false; Empties(p, offFace); return true; }
    public bool Dash(Foe foe, double offFace) { if (Mirrors || !Theft.Dashes(Life) || !Quiet || foe.GaveUp || !Theft.HasPurse(foe)) return false; Empties(foe, offFace); return true; }

    private void AdvanceTheft()
    {
        if (!Stealing) return; if (Fallen || Helpless || !Quiet || _robbing is not null && !AtPeace) { StopStealing(); return; }
        if (Time < _robbedAt) return; var (place, pocket, purse) = (_robbing, _pocket, _purse); _robbing = null; _pocket = null; _purse = null; if (Mirrors) return;   // what comes of it, the region says
        if (place is not null) Empties(place); else if (pocket is not null) { if (_c.People.ById.ContainsKey(pocket)) Empties(People.Now(Life, pocket), FacingOf?.Invoke(pocket) ?? 180); } else if (Theft.HasPurse(purse!)) Empties(purse!, 180);
    }
    /// <summary>How far from the way a person looks the player stands, at the end of a theft as well as when it began.</summary>
    public Func<string, double>? FacingOf { get; set; }

    private void Empties(TheftPlace p)
    {
        if (!Theft.Here(Life, p)) return; var find = Theft.What(Life, WorldSeed?.Invoke() ?? 0, p); if (p.Locked) Life.Bump(LiveCounters.LocksOpened);
        if (p.Owner is null) { Life.Thefts[p.Id] = Gone(TheftValues.PlaceDays, null); var sum = Learns(p.Id, Theft.Lockpicking); Stole?.Invoke(new Theirs(p.Id, null, find, TakesOthers(find), [], false, sum)); return; }
        var owner = People.Now(Life, p.Owner); Done(p.Id, p.Id, TheftValues.PlaceDays, owner, find, [.. Onlookers?.Invoke() ?? []]);
    }

    private void Empties(PersonDef p, double offFace)
    {
        var seen = (Onlookers?.Invoke() ?? []).Where(id => id != p.Id).ToList(); if (offFace < TheftValues.BesideDegrees) seen.Insert(0, p.Id);
        Done(Theft.Pocket(p), "pocket", TheftValues.PocketDays, p, new Find { Coin = TheftValues.PocketCoin }, seen);
    }

    private void Empties(Foe foe, double offFace)
    {
        // Whoever is awake and fighting the player sees it, and so does the one robbed, unless they sleep or look elsewhere.
        var watched = _foes.Exists(f => f.Fights && HelplessFor(f) <= 0) || HelplessFor(foe) <= 0 && !_foes.Contains(foe) && offFace < TheftValues.BesideDegrees; var seen = (Onlookers?.Invoke() ?? []).ToList();
        foe.Robbed = true; var find = new Find { Coin = Economy.Whole(Spec.Economy.CreatureCoin[foe.Def.Tier], _rng) }; var unseen = !watched && seen.Count == 0; if (unseen) Life.Bump(Counters.TheftsUnseen);
        if (seen.Count > 0 && foe.Faction is { } side) Tell(Reputation.Deed(Life, side, Theft.Cost(_c, find.Coin), foe.Patrol || _cameForMe.Contains(foe)));
        var sum = Learns(foe.Def.Id, Theft.PhantomThief); Stole?.Invoke(new Theirs(foe.Def.Id, null, find, TakesOthers(find), seen, unseen, sum));
    }

    private void Done(string key, string from, double days, PersonDef owner, Find find, List<string> seen)
    {
        var worth = Theft.Worth(_c, find); var left = TakesOthers(find); var unseen = seen.Count == 0; Life.Thefts[key] = Gone(days, unseen ? owner.Id : null);
        if (unseen) Life.Bump(Counters.TheftsUnseen);
        else
        {
            var w = Wronged(owner, Theft.Robbed, true, Theft.Cost(_c, worth)); w.Worth = worth; w.Coin = find.Coin; foreach (var (id, n) in find.Goods) w.Goods[id] = n - left.Goods.GetValueOrDefault(id);
            w.Caught = seen.Exists(id => Attacks.IsGuard(People.Now(Life, id))) && Amends.Fine(_c, w) > 0;
        }
        var sum = Learns(from, from == "pocket" ? Theft.PhantomThief : Theft.Place(_c, from).Locked ? Theft.Lockpicking : null); Stole?.Invoke(new Theirs(from, owner, find, left, seen, unseen, sum));
    }

    private Taken Gone(double days, string? missed) => new() { Minute = Life.WorldMinutes, Back = Life.WorldMinutes + days * Spec.Time.InGameDayRealMinutes, Missed = missed };

    private EncounterSummary Learns(string from, string? skill = null)
    {
        var ev = LifeEngine.AddEvent(Life, TheftValues.Tags, TheftValues.Weight, Formulas.WorkRisk(Spec.Affinity.Risk, Region.DangerTier, Life.Stage), Formulas.Context("steal", from, Region.Id), Spec.Affinity.Outcome.Success, 1);
        if (skill is not null) LifeEngine.Practice(Life, skill, ev.Weight);
        var sum = new EncounterSummary { Xp = ev.Xp }; sum.LevelsGained = LifeEngine.GainXp(Life, ev.Xp); sum.NewSkills.AddRange(LifeEngine.CheckUnlocks(Life)); return sum;
    }

    /// <summary>A guard who caught a thief has the goods back, as far as they are still there.</summary>
    private void TakesBack(Wrong w)
    {
        if (Life.Belongings is not { } own) return; own.Coin -= Math.Min(own.Coin, w.Coin); w.Coin = 0;
        foreach (var (id, n) in w.Goods) if (Math.Min(n, own.Goods.GetValueOrDefault(id)) is > 0 and var some) Spend(own, id, some); w.Goods.Clear();
    }
}
