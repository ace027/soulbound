namespace Soulbound.Rules;

/// <summary>Foes who give up in a played fight (Numbers tab, Sparing and promises). Most thinking foes surrender and wait for the player's word, some fight on, and beasts fight to the end. Only a beast that a quest is about runs. Whoever is let go leaves the fight alive.</summary>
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

    /// <summary>It has surrendered to several players, and the word is another one's. Until that is spoken nobody else's blows hurt it.</summary>
    private bool OthersDecide(Foe foe) => Shared is { } shared && foe.GaveUp && foe.Def.Surrenders && !shared.Answers.Contains(foe);
    /// <summary>Whether a blow of the player's can reach this foe at all.</summary>
    public bool MayHurt(Foe foe) => foe.Alive && !OthersDecide(foe) && Concerns(foe);

    /// <summary>A region says that this foe waits for this player's word, and no longer for another's.</summary>
    public void Asks(Foe foe) { Shared!.Answers.Add(foe); _gaveUp[foe] = Time; }

    /// <summary>A foe that could have given up keeps fighting instead.</summary>
    public event Action<Foe>? FightsOn;

    /// <param name="before">Its health before the blow. It makes up its mind once, with the blow that brings it that low, or with the first one after a guard's that did.</param>
    private void NearlyBeaten(Foe foe, double before)
    {
        if (!foe.Fights || foe.CalledBy is not null || foe.Hp >= Sparing.BelowHp * foe.MaxHp) return;
        var chooses = foe.StillToChoose || before >= Sparing.BelowHp * foe.MaxHp; foe.StillToChoose = false;
        if (!foe.AlwaysGivesUp) { if (!foe.Def.Surrenders || !chooses) return; if (_rng.NextDouble() < Sparing.FightsOnChance) { FightsOn?.Invoke(foe); return; } }
        Yields(foe);
    }
    /// <summary>It fights no more, beaten or talked out of it.</summary>
    private void Yields(Foe foe)
    {
        foe.GaveUp = true; _gaveUp[foe] = Time; _ailing.Remove(foe); foe.ShakesOff(); foe.Marks = null; GaveUp?.Invoke(foe);   // nothing goes on hurting it
    }

    /// <summary>Whether this foe has surrendered and waits for the player's word.</summary>
    public bool Surrendered(Foe foe) => !Fallen && foe is { GaveUp: true, Alive: true } && foe.Def.Surrenders && _foes.Contains(foe) && (Shared is null || Shared.Answers.Contains(foe));

    /// <summary>Let a foe go that has surrendered. It hands over part of its coin and is out of the fight. Among several players the region does that, see <see cref="Released"/>. Returns the coin, or null if there is nobody to let go.</summary>
    public int? Spare(Foe foe)
    {
        if (Shared is not null || !Surrendered(foe)) return null;
        LetsGo(foe); if (Life.Belongings is not { } own || Encounters.Emptied(Life, foe) || foe.Robbed) return 0;
        var coin = Economy.Whole(Spec.Economy.CreatureCoin[foe.Def.Tier] * Sparing.CoinShare, _rng); own.Coin += coin; return coin;
    }

    /// <summary>A beast that ran has got away.</summary>
    public void GotAway(Foe foe) { if (!Fallen && foe is { GaveUp: true, Alive: true } && !foe.Def.Surrenders && _foes.Contains(foe)) LetsGo(foe); }

    private void LetsGo(Foe foe) { GiftSees(foe); foe.Spared = true; _result.Spared.Add(foe); }

    /// <summary>The fight is over. Whoever gave up and was neither struck down nor answered has slipped away with their coin, and was spared all the same. If the player fell, they take heart again.</summary>
    private void LetTheRestGo() { if (Shared is not null) { Shared.Ending?.Invoke(); return; } foreach (var foe in _foes) if (foe is { GaveUp: true, Alive: true }) if (Fallen) foe.GaveUp = false; else LetsGo(foe); }
}
