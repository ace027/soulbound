namespace Soulbound.Rules;

/// <summary>
/// Sneaking in play: who notices the player, blows out of hiding, and Shadow Meld. <see cref="Stealth"/> and <see cref="Watch"/> hold the rules.
/// The caller says how far a creature is, which way it looks and whether it is dark; this decides what the creature makes of it.
/// </summary>
public sealed partial class LiveCombat
{
    private const string ShadowMeld = "shadow_meld";
    /// <summary>In order, whoever is forgotten in between, so a game that was closed goes on exactly like one that wasn't.</summary>
    private readonly OrderedDictionary<Foe, Watch> _watches = [];
    private readonly UnseenTime _unseen = new();
    /// <summary>Who suspected nothing when the blow now being struck began. The step that carries it home can make them listen up, but not in time.</summary>
    private readonly HashSet<Foe> _unwarned = [];
    private double _meldedUntil, _unseenNow, _unseenSince;
    private Foe? _caught;
    private StealthSpec Sneaky => Spec.Stealth;

    /// <summary>Moving low and quiet, at half the running speed.</summary>
    public bool Sneaking { get; private set; }
    /// <summary>The player stands in dim light: outside at night, or in a room without a light. The caller sees that. Whoever carries a burning torch is never in it.</summary>
    public bool Dim { get => _dim && LitFor <= 0; set => _dim = value; }
    private bool _dim;
    public double SneakSpeed => Sneaky.SneakSpeed;
    public bool Melded => Time < _meldedUntil;
    public double MeldSecondsLeft => Math.Max(0, _meldedUntil - Time);
    /// <summary>The last blow the player landed was a critical one.</summary>
    public bool CriticalBlow { get; private set; }

    /// <summary>Begin or stop sneaking. Nobody can while something is fighting them.</summary>
    public bool Sneak(bool low) => Sneaking = low && !InFight && !Deep && !Stuck;

    /// <summary>Time passes near a creature at peace. Returns what it makes of the player. Call it every step for each one that rests or roams.</summary>
    /// <param name="usual">Its own notice distance.</param>
    /// <param name="offFace">As in <see cref="SwingLands"/>.</param>
    /// <param name="still">The player isn't moving.</param>
    /// <param name="hostile">It would go for the player. Only then is staying unseen a deed.</param>
    /// <param name="inSight">Nothing stands between them.</param>
    public Awareness Watches(Foe foe, double seconds, double meters, double usual, double offFace, bool still, bool hostile, bool inSight = true)
    {
        if (_foes.Contains(foe)) return inSight && meters < usual ? Awareness.Noticed : Awareness.Calm;   // it gave up, and the fight isn't quite over
        if (Fallen) { Forgets(foe); return Awareness.Calm; }
        if (HiddenFrom(foe)) { Forgets(foe); return Awareness.Calm; }
        if (!_watches.TryGetValue(foe, out var watch)) _watches[foe] = watch = new Watch();
        var hidden = Sneaking || Melded && Dim && still;
        GiftLetsBe(foe, meters, usual, inSight);
        var now = watch.Step(Life, seconds, meters, usual, new Approach(Sneaking, offFace, Dim, Melded && (Sneaking || still)), inSight);
        // A minute among three foes is still one minute.
        if (hostile && now == Awareness.Calm && inSight) _unseenNow = Math.Max(_unseenNow, _unseen.Count(Life, foe, seconds, meters, usual, hidden));
        return now;
    }

    /// <summary>It gave up on the player, or lost interest.</summary>
    public void Forgets(Foe foe) => _watches.Remove(foe);

    /// <summary>A blow now would come out of hiding: the player hides, and the creature is neither wary nor fighting.</summary>
    public bool Unaware(Foe foe) => (Sneaking || Melded) && !_foes.Contains(foe) && _watches.TryGetValue(foe, out var watch) && watch.Unaware;

    private void BeginBlow() { DeedBegins(); _unwarned.Clear(); foreach (var foe in _watches.Keys) if (Unaware(foe)) _unwarned.Add(foe); }
    private bool FromHiding(Foe foe) => Unaware(foe) || (Sneaking || Melded) && _unwarned.Contains(foe);

    /// <summary>What a blow is multiplied by for being critical. One that is <paramref name="always"/> critical has that in its power already. A blow nobody saw coming is critical too, and only the others roll, so two reasons never make a double critical.</summary>
    /// <param name="offFace">Where a blow of the body or a weapon comes from. Null for a spell, which finds no weak spot.</param>
    private double Critical(Foe foe, bool always, bool shot = false, double? offFace = null)
    {
        var caught = _caught == foe; _caught = null; if (always || caught) { CriticalBlow = true; return !caught ? 1 : always ? Math.Max(1, OutOfHiding() / Number(Backstab, "critical")) : OutOfHiding(); }
        if (ChosenHit()) { CriticalBlow = true; return _c.Config.Spec.Critical.Multiplier; }
        var times = Criticals.Roll(_c.Config, _criticalDice, out var critical, CritChance(shot, offFace is { } from && FindsWeakSpot(foe, from))); CriticalBlow = critical; return times;
    }

    /// <summary>The fight is on, or the player gave themselves away.</summary>
    private void StepOut() { Sneaking = false; _meldedUntil = 0; }

    /// <summary>Melt into the dark. It takes dim light, and nobody fighting.</summary>
    private SkillUse Meld()
    {
        if (Stuck || Dodging || Time < _busyUntil) return SkillUse.Busy;
        if (InFight) return SkillUse.InFight;
        if (!Dim) return SkillUse.TooBright;
        if (!CanPay(ShadowMeld)) return SkillUse.NotEnoughMotes;
        LowerGuard(); Pay(ShadowMeld); CurrentSwing = null; CountUse(ShadowMeld);
        _busyUntil = Time + Number(ShadowMeld, "seconds"); _meldedUntil = Time + Lasts(Sneaky.MeldSeconds);   // again renews it, and never adds up
        return SkillUse.Started;
    }

    private void AdvanceStealth()
    {
        _caught = null; if (CurrentSwing is null && CurrentTechnique is null) _unwarned.Clear();
        if (!Dim || Fallen) _meldedUntil = 0;
        if (Fallen) Sneaking = false;
        if (_unseenNow <= 0) return;
        Life.Bump(LiveCounters.UnseenMinutes, _unseenNow / 60); _unseenSince += _unseenNow; _unseenNow = 0;
        if (_unseenSince < 1 || InFight) return;
        _unseenSince = 0; if (LifeEngine.CheckUnlocks(Life) is { Count: > 0 } earned) EarnedInPeace?.Invoke(earned);
    }
}
