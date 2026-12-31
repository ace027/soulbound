namespace Soulbound.Rules;

/// <summary>Somebody whose wounds can be treated by hand: a companion, or another player.</summary>
public interface IWounded
{
    /// <summary>Whether there is anything to do: health that is missing, or one of these effects to end.</summary>
    bool Needs(string[] ends);
    /// <summary>Who it is, if it is a person. A companion is none.</summary>
    string? Person => null;
    /// <summary>A person whom a foe has brought this low that they could die.</summary>
    bool Dying => false;
    /// <summary>It is treated.</summary>
    /// <param name="health">What it gets back, of the healer's strength.</param>
    /// <param name="seconds">Over how long, or 0 for at once.</param>
    /// <returns>Whether that counts as a wound treated.</returns>
    bool Treat(double health, double seconds, string[] ends);
}

/// <summary>
/// Treating wounds by hand: First Aid and what it grows into, and the deed that earns it. Which wound counts is the same for a bandage, a draught, a spell and a hand.
/// </summary>
public sealed partial class LiveCombat
{
    /// <summary>Who stands before the player within so many meters, the nearest first. The game knows where everybody stands.</summary>
    public Func<double, IEnumerable<IWounded>>? Beside { get; set; }

    private string? _treating;
    private IWounded? _treats;
    private double _treatedAt;
    private readonly Dictionary<string, double> _treatAgainAt = [];

    /// <summary>A skill that treats a wound by hand.</summary>
    public bool Treats(string id) => _c.GeneralSkills.ById.GetValueOrDefault(SkillOf(id)) is { Heals: true, Kind: "active" };
    /// <summary>What the player is treating a wound with right now.</summary>
    public string? Treating => _treating;
    public double TreatingShare => _treating is null ? 0 : Math.Clamp(1 - (_treatedAt - Time) / Dealings.TreatSeconds, 0, 1);

    private bool NeedsTreating(string[] ends) => Outfit.Helps(Life) > 0 && !Fallen && (Life.Hp < LifeEngine.Derive(Life).MaxHp - 1e-9 && !_own.StopsHealing(Status) || ends.Any(_own.Has));

    private SkillUse Treat(string id)
    {
        if (Stuck || Time < _busyUntil || Dodging) return SkillUse.Busy; if (Resting(id)) return SkillUse.NotReady; if (Powers.Heals(id, 1) is not { } does) return SkillUse.NotKnown;
        var friend = Beside?.Invoke(_c.GeneralSkills.ById[id].Meters).FirstOrDefault(w => w.Needs(does.Ends)); if (friend is null && !NeedsTreating(does.Ends)) return SkillUse.NoWound; if (!CanPay(id)) return SkillUse.NotEnoughWill; if (OathStopsTechnique(strikes: false)) return SkillUse.Oath;
        StopGathering(); LowerGuard(); CurrentSwing = null; _treating = id; _treats = friend; _treatedAt = _busyUntil = Time + Dealings.TreatSeconds; return SkillUse.Started;
    }

    /// <summary>It is paid for once it is done, as a spell is.</summary>
    private void AdvanceTreating()
    {
        if (_treating is not { } id || Time < _treatedAt) return; var friend = _treats; _treating = null; _treats = null; if (Fallen || !CanPay(id) || Powers.Heals(id, LifeEngine.Derive(Life).LevelFactor) is not { } does) return;
        Pay(id); _treatAgainAt[id] = Time + _c.GeneralSkills.ById[id].RestSeconds; CountUse(id); if (Mirrors) return;
        if (friend is null) { if (TreatedWith(does.Health * Outfit.Helps(Life), does.Seconds, does.Ends)) WoundTreated(); return; }
        var dying = friend.Dying; if (!friend.Treat(does.Health, does.Seconds, does.Ends)) return; WoundTreated(); if (friend.Person is not { } who) return; HealsPerson(who); if (dying) SavesLife(who);
    }
    private void StopTreating() { if (_treating is null) return; _treating = null; _treats = null; _busyUntil = Math.Min(_busyUntil, Time); }

    /// <summary>Somebody else treats this player's wounds.</summary>
    /// <param name="by">Who, so that each counts once for them in a fight.</param>
    /// <returns>Whether that counts as a wound treated.</returns>
    public bool IsTreated(string by, double health, double seconds, string[] ends) => !Mirrors && NeedsTreating(ends) && TreatedWith(health * Outfit.Helps(Life), seconds, ends, by);
    /// <summary>Whether somebody else could do something for this player.</summary>
    public bool WantsTreating(string[] ends) => NeedsTreating(ends);

    /// <summary>A foe has brought this player so low that they could die: whoever treats them now saves their life.</summary>
    public bool Dying => !Fallen && InFight && _wounded && Life.Hp < FormWords.HealedBelow * LifeEngine.Derive(Life).MaxHp;

    private bool TreatedWith(double health, double seconds, string[] ends, string by = "")
    {
        var stanched = ends.Contains(Bleeding) && _own.Has(Bleeding); var most = LifeEngine.Derive(Life).MaxHp; var gives = Math.Min(health, most - Life.Hp) / most; Cure(ends);
        if (seconds > 0) MendOver(health, seconds, onlyInPeace: false); else Heal(health); return IsWound(by, gives, stanched);
    }
    private const string Bleeding = "bleed";

    // ---- what counts --------------------------------------------------------------------------------

    /// <summary>A foe that is no child's play has hurt the player, or a companion, in the last fight.</summary>
    private bool _wounded;
    /// <summary>Who has treated the player since then, and which companions were hurt or have been treated.</summary>
    private readonly HashSet<string> _treatedBy = [], _hurtBeasts = [], _treatedBeasts = [];

    /// <summary>Whether that was a wound worth counting: it gave back a tenth of the health or ended a bleeding, and it is the first since the fight it came from.</summary>
    private bool IsWound(string by, double gives, bool stanched) => !Mirrors && _wounded && (stanched || gives >= Dealings.WoundShare - 1e-9) && _treatedBy.Add(by);
    private void WoundTreated() { if (Mirrors) return; Life.Bump(LiveCounters.WoundsTreated); Earns(); }
    /// <summary>Something else than a hand treats the player: a bandage, a draught or a spell of their own.</summary>
    private void CountsAsWound(double health, bool stanched) { var most = LifeEngine.Derive(Life).MaxHp; if (IsWound("", Math.Min(health, most - Life.Hp) / most, stanched)) WoundTreated(); }

    private void WoundsOfANewFight() { _wounded = false; _treatedBy.Clear(); _hurtBeasts.Clear(); _treatedBeasts.Clear(); }
    /// <summary>A foe has hurt a companion.</summary>
    private void BeastHurt(TamedBeast beast, Foe by) { if (InEarnest(by)) _hurtBeasts.Add(beast.Who); }
    private void BeastTreated(TamedBeast beast, double share) { if (BeastWound(beast, share)) WoundTreated(); }
    private bool BeastWound(TamedBeast beast, double share) => !Mirrors && _hurtBeasts.Contains(beast.Who) && Math.Min(share, 1 - beast.Health) >= Dealings.WoundShare - 1e-9 && _treatedBeasts.Add(beast.Who);

    /// <summary>A companion as somebody to be treated.</summary>
    public IWounded Wounds(TamedBeast beast) => new OwnBeast(this, beast);
    private sealed class OwnBeast(LiveCombat fight, TamedBeast beast) : IWounded
    {
        public bool Needs(string[] ends) => beast.FellAt is null && beast.Health < 1 - 1e-9;
        public bool Treat(double health, double seconds, string[] ends)
        {
            if (!Needs(ends) || fight.Pack.MaxHp <= 0) return false; var share = health / fight.Pack.MaxHp; var counts = fight.BeastWound(beast, share);
            if (seconds > 0) { beast.MendsFor = seconds; beast.Mends = share / seconds; beast.MendsInAFight = true; } else beast.Health = Math.Min(1, beast.Health + share); return counts;
        }
    }

    private void KeepTreating(Keeper k)
    {
        var self = k.It(_treats is null ? _treating : null); if (k.Loading) { _treating = self; _treats = null; } _treatedAt = k.It(_treatedAt); k.All(_treatAgainAt, k.Text, k.It); _wounded = k.It(_wounded); k.All(_treatedBy); k.All(_hurtBeasts); k.All(_treatedBeasts);   // a friend's wound isn't found again after a load, so that hand is let go of
        _also = k.It(_also); _alsoUntil = k.It(_alsoUntil); _alsoBy = k.It(_alsoBy); if (!Mirrors) foreach (var b in Pack.All) b.MendsInAFight = k.It(b.MendsInAFight);   // a copy of the game that runs on a server hears of its beasts from there, see Pack.KeepRunning
    }
}
