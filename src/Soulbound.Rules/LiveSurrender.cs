namespace Soulbound.Rules;

/// <summary>Foes who give up in a played fight (Numbers tab, Sparing and promises). Thinking foes surrender and wait for the player's word; beasts run. Whoever is let go leaves the fight alive.</summary>
public sealed partial class LiveCombat
{
    /// <summary>When each foe of this fight gave up.</summary>
    private readonly Dictionary<Foe, double> _gaveUp = [];

    /// <summary>A foe is nearly beaten and fights no more.</summary>
    public event Action<Foe>? GaveUp;
    /// <summary>Whether it is night, which some deeds ask for. The caller knows the hour.</summary>
    public Func<bool>? AtNight { get; set; }

    private SparingSpec Sparing => Spec.Sparing;

    /// <summary>It has only just given up, so a blow that was already on its way does it no harm.</summary>
    private bool JustGaveUp(Foe foe) => _gaveUp.TryGetValue(foe, out var at) && Time < at + Live.GiveUpGraceSeconds;

    private void NearlyBeaten(Foe foe)
    {
        if (!foe.Fights || foe.Def.GivesUp is null || foe.Hp >= Sparing.BelowHp * foe.MaxHp) return;
        foe.GaveUp = true; _gaveUp[foe] = Time; _ailing.Remove(foe); foe.ShakesOff(); foe.Marks = null; GaveUp?.Invoke(foe);   // nothing goes on hurting it
    }

    /// <summary>Whether this foe has surrendered and waits for the player's word.</summary>
    public bool Surrendered(Foe foe) => !Fallen && foe is { GaveUp: true, Alive: true } && foe.Def.Surrenders && _foes.Contains(foe);

    /// <summary>Let a foe go that has surrendered. It hands over part of its coin and is out of the fight. Returns the coin, or null if there is nobody to let go.</summary>
    public int? Spare(Foe foe)
    {
        if (!Surrendered(foe)) return null;
        LetsGo(foe); if (Life.Belongings is not { } own || foe.Empty || foe.Robbed) return 0;
        var coin = Economy.Whole(Spec.Economy.CreatureCoin[foe.Def.Tier] * Sparing.CoinShare, _rng); own.Coin += coin; return coin;
    }

    /// <summary>A beast that ran has got away.</summary>
    public void GotAway(Foe foe) { if (!Fallen && foe is { GaveUp: true, Alive: true } && !foe.Def.Surrenders && _foes.Contains(foe)) LetsGo(foe); }

    private void LetsGo(Foe foe) { foe.Spared = true; _result.Spared.Add(foe); }

    /// <summary>The fight is over. Whoever gave up and was neither struck down nor answered has slipped away with their coin, and was spared all the same. If the player fell, they take heart again.</summary>
    private void LetTheRestGo() { foreach (var foe in _foes) if (foe is { GaveUp: true, Alive: true }) if (Fallen) foe.GaveUp = false; else LetsGo(foe); }
}
