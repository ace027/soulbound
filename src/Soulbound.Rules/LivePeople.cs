namespace Soulbound.Rules;

/// <summary>What dealing with people is like in the played game. The simulator reads none of this.</summary>
public sealed class PeopleAssumed
{
    /// <summary>From how much coin on something bought, sold or mended is a trade, and how many different ones count in an in-game day.</summary>
    public int TradeCoin { get; set; } = 5;
    public int TradesPerDay { get; set; } = 10;
    /// <summary>How many requests that worked count in an in-game day, for each way of asking: a plain word, a lie, a threat.</summary>
    public int WonPerDay { get; set; } = 5;
    /// <summary>How long First Aid takes, and from what share of the health given back a wound counts as treated.</summary>
    public double TreatSeconds { get; set; } = 1.5;
    public double WoundShare { get; set; } = 0.1;
    /// <summary>How new a piece of work still has to be to teach its craft for the day: 1 is the first of its kind, 0.25 the fourth.</summary>
    public double WorkTeaches { get; set; } = 0.25;
}

/// <summary>
/// The skills for people: Haggle, Persuasion, Intimidation, Charm, Deception and what they grow into, with the deeds that earn them. What they do to prices and chances is in <see cref="GeneralPowers"/>.
/// </summary>
public sealed partial class LiveCombat
{
    private PeopleAssumed Dealings => _c.Config.Assumed.People;

    // ---- trade ---------------------------------------------------------------------------------------

    private readonly HashSet<string> _traded = [];
    private int _tradeDay = -1;

    /// <summary>The player bought, sold or mended something at a stall. The same kind of thing counts once in an in-game day.</summary>
    /// <param name="saved">Whether a lower price did something here. Merchants pay everybody the same.</param>
    private void Traded(string what, int coin, bool saved)
    {
        if (Mirrors || coin < Dealings.TradeCoin) return; if (saved) Practised(s => s.BuysCheaper > 0);
        if (_tradeDay != Today) { _tradeDay = Today; _traded.Clear(); } if (_traded.Count >= Dealings.TradesPerDay || !_traded.Add(what)) return; Life.Bump(LiveCounters.TradesMade); Earns();
    }

    // ---- requests ------------------------------------------------------------------------------------

    /// <summary>What worked today: how often each way of asking, and whom a lie or a threat has worked on.</summary>
    private readonly Dictionary<string, int> _won = [];
    private int _wonDay = -1;

    /// <summary>The chance in a hundred that a request works, put like this, with the player's skill for it.</summary>
    public int Chance(PersonDef p, RequestDef request, MannerDef manner) => Powers.Chance(p, request, manner);

    /// <summary>A request worked. A lie or a threat counts once in an in-game day for each person.</summary>
    private void Won(PersonDef p, string? manner)
    {
        if (Mirrors) return; Practised(s => s.Persuades is { } x && (manner switch { "threat" => x.Threats, "lie" => x.Lies, _ => x.Requests }) > 0);
        if (_wonDay != Today) { _wonDay = Today; _won.Clear(); } var kind = manner ?? "request"; if (_won.GetValueOrDefault(kind) >= Dealings.WonPerDay || manner is not null && !_won.TryAdd($"{kind}:{p.Id}", 1)) return;
        if (manner != "threat" && Holds("silver_tongue")) PracticeGift(); _won[kind] = _won.GetValueOrDefault(kind) + 1; Life.Bump(manner switch { "threat" => LiveCounters.PeopleThreatened, "lie" => LiveCounters.LiesThatWorked, _ => LiveCounters.RequestsWon }); Earns();
    }

    /// <summary>After a no, somebody with the skill for it may try once more on the same day, in another manner, but neither before nor after a lie or a threat.</summary>
    /// <param name="tried">The days of the last tries, of this person or of a quest.</param>
    private bool MayTryAgain(Dictionary<string, int> tried, string what, MannerDef? manner = null) =>
        Powers.AsksAgain && tried.TryGetValue(Second(what), out var first) && first / Manners100 == People.DayOf(Life) && (manner is null || manner.Kind is null && _c.People.Manners.IndexOf(manner) != first % Manners100);
    private const int Manners100 = 100;
    private static string Second(string what) => $"{what}.second";
    /// <summary>That was the day's try, or the first of two.</summary>
    private void HasTried(Dictionary<string, int> tried, string what, MannerDef manner, bool works)
    {
        var second = MayTryAgain(tried, what); tried[what] = People.DayOf(Life); tried.Remove(Second(what));
        if (!works && !second && manner.Kind is null && Powers.AsksAgain) tried[Second(what)] = People.DayOf(Life) * Manners100 + _c.People.Manners.IndexOf(manner);
    }

    // ---- friends -------------------------------------------------------------------------------------

    /// <summary>Somebody was given a reason to like the player.</summary>
    private void Pleases() { if (!Mirrors) Practised(s => s.TrustFaster > 0); }

    // ---- fear ----------------------------------------------------------------------------------------

    /// <summary>Whom the player has already frightened in this fight, by a shout or by being there. Each foe once.</summary>
    private readonly HashSet<Foe> _awed = [], _dreaded = [];

    /// <summary>A shout that makes weak foes run. It stands on the bar under the name of the skill, or of what that has grown into.</summary>
    public bool IsShout(string id) => Powers.Shout(SkillOf(id)) is not null;
    /// <summary>Whether a skill reaches everybody around who would attack, not only those who do already.</summary>
    public bool Rouses(string id) => IsFlare(id) || IsShout(id);
    /// <summary>Whether this shout would make that foe run now.</summary>
    public bool Frightens(string id, Foe foe) => foe.Fights && IsShout(id) && Cows(SkillOf(id), foe);
    private bool Cows(string id, Foe foe) => Powers.Shout(id) is { } s && !_awed.Contains(foe) && GeneralSkills.Cows(s, s.Frightens!, foe, Life.LifeLevel, reached: true);

    private void Shouts(string id, IReadOnlyList<Foe> foes)
    {
        CountUse(id); if (Mirrors) return; var fear = Powers.Shout(id)!.Frightens!;
        foreach (var foe in foes) if (Inflict(foe, fear.Status, seconds: fear.Seconds)) _awed.Add(foe);
        if (foes.Any(InEarnest)) Practised(s => s.Id == id);
    }

    /// <summary>A foe came this near to the player. With Dread Aura it runs for a moment, once in a fight.</summary>
    /// <param name="hostile">It would attack the player on sight. A calm animal wouldn't.</param>
    /// <returns>Whether it is afraid now.</returns>
    public bool ComesNear(Foe foe, double meters, bool hostile)
    {
        if (Mirrors || Fallen || _dreaded.Contains(foe) || Powers.Dreads(foe, meters, AreaReach.Of(foe, hit: false, _foes.Contains(foe), hostile, Life.VowKeeper)) is not { } fear) return false;
        _dreaded.Add(foe); if (!Inflict(foe, fear.Status, seconds: fear.Seconds)) return false; if (InEarnest(foe)) Practised(s => s.Clang is not null); return true;
    }

    // ---- words in a fight ----------------------------------------------------------------------------

    private Foe? _talksTo;
    private double _talksUntil, _talkedAt = double.NegativeInfinity;
    private readonly HashSet<Foe> _spokenTo = [];
    private bool _talkedOne;

    /// <summary>Whom the player is talking to right now, to end the fight between them.</summary>
    public Foe? TalksTo => _talksTo;
    /// <summary>The player has talked to a foe. True if it fights no more.</summary>
    public event Action<Foe, bool>? Talked;

    /// <summary>The chance in a hundred to talk this foe out of the fight, or null if it won't listen. Each is asked once, and only one in a fight.</summary>
    public int? TalksDown(Foe foe, double meters) =>
        Fallen || Stuck || _talkedOne || _spokenTo.Contains(foe) || !_foes.Contains(foe) || !Concerns(foe) || foe.Patrol || _cameForMe.Contains(foe) && foe.Person is not null ? null : Gifts.TalksDown(foe, meters, Time - _talkedAt);

    /// <summary>Begin to talk to it. A blow that comes through breaks it off, and so does whatever else the player begins.</summary>
    public bool TalkTo(Foe foe, double meters)
    {
        if (Time < _busyUntil || Dodging || _talksTo is not null || TalksDown(foe, meters) is null) return false;
        LowerGuard(); CurrentSwing = null; _spokenTo.Add(foe); _talksTo = foe; _talksUntil = _busyUntil = Time + _c.GeneralSkills.ById["silver_tongue"].TalksDown!.Seconds; return true;
    }
    private void StopTalking() { if (_talksTo is null) return; _talksTo = null; _busyUntil = Math.Min(_busyUntil, Time); }

    private void AdvanceTalk()
    {
        if (_talksTo is not { } foe) return; if (!foe.Fights || foe.Hp < foe.MaxHp) { StopTalking(); return; } if (Time < _talksUntil) return;
        _talksTo = null; if (Mirrors) return; Practised(s => s.TalksDown is not null);
        var skilled = Powers.TalksDown(foe, 0, Time - _talkedAt) is not null; var chance = Gifts.TalksDown(foe, 0, Time - _talkedAt) ?? 0; if (!skilled && Gifts.TriesToTalk(foe, 0, Time - _talkedAt)) GiftStirred?.Invoke("silver_tongue");
        var works = _rng.NextDouble() * 100 < chance; if (works) { _talkedOne = true; _talkedAt = Time; GiftTalkedOut(foe); Yields(foe); } Talked?.Invoke(foe, works);
    }

    private void PeopleAfterFight() { _awed.Clear(); _dreaded.Clear(); _spokenTo.Clear(); _talkedOne = false; _talksTo = null; }
    private void KeepPeople(Keeper k)
    {
        _tradeDay = k.It(_tradeDay); k.All(_traded); _wonDay = k.It(_wonDay); k.All(_won, k.Text, k.It); _talkedAt = k.It(_talkedAt); _talkedOne = k.It(_talkedOne);
        k.All(_awed, k.Who); k.All(_dreaded, k.Who); k.All(_spokenTo, k.Who); _talksTo = k.It(_talksTo); _talksUntil = k.It(_talksUntil);
    }
}
