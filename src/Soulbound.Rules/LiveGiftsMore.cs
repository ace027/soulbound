namespace Soulbound.Rules;

/// <summary>
/// The birthrights of <see cref="GiftPowers"/> in the played game: Steady Hands, Thick Blood, Iron Gut and Slow Hourglass. What they are worth stands there; here is where a fight asks for it, and what counts for their deeds.
/// </summary>
public sealed partial class LiveCombat
{
    /// <summary>So many good things at work at the end of a fight make it count for Slow Hourglass.</summary>
    private const int Several = 3;
    private GiftPowers? _gifts; private GeneralPowers? _giftsWith;
    /// <summary>What the birthright of this life changes beside its skills.</summary>
    public GiftPowers Gifts { get { if (_gifts is null || _giftsWith != Powers) { var before = _gifts; _gifts = new(Life, _way, _giftsWith = Powers); if (before is not null) _gifts.GoesOnFrom(before); } return _gifts; } }

    private readonly HashSet<Foe> _shotDown = [];
    private double _piercedAt = double.NaN;
    private int _goodAtEnd;

    // ---- Steady Hands ------------------------------------------------------------------------------------------

    /// <summary>A shot begins. Awakened, the first one since its bearer came to a stop goes through armor.</summary>
    private bool GiftPierces() { if (_piercedAt == _stoodSince || !Gifts.ShotIgnoresArmor(StillSeconds, true)) return false; _piercedAt = _stoodSince; return true; }

    /// <summary>A shot has landed, or a blow by hand.</summary>
    private void GiftShot(Foe foe, Swing swing) { if (Mirrors || !swing.Shot || !Holds("steady_hands")) return; PracticeGift(); if (!foe.Alive) _shotDown.Add(foe); }

    // ---- Hundred Hands -----------------------------------------------------------------------------------------

    /// <summary>For how many seconds techniques still repeat.</summary>
    public double HandsSecondsLeft => Gifts.HandsLeft(Time);
    /// <summary>A technique has landed. While Hundred Hands work it lands once more, at once and on the same foe. That costs nothing, gives no Will and teaches nothing, and it leaves nothing on the foe. Returns the damage.</summary>
    private double GiftRepeats(Foe foe, double power, double pierces)
    {
        var share = Gifts.RepeatShare(Time); if (share <= 0) return 0; var damage = foe.Alive ? Deal(foe, power * share, 0, blow: false, pierces: pierces, lingers: true, skilled: Skilled) : 0;
        if (damage <= 0) return 0;
        Repeated?.Invoke(foe, damage); if ((!foe.Alive || foe.GaveUp) && foe.Def.Tier == "champion") GiftDid("hundred_hands", foe: foe); return damage;
    }
    /// <summary>A technique has landed a second time by itself.</summary>
    public event Action<Foe, double>? Repeated;

    // ---- Loaded Dice -------------------------------------------------------------------------------------------

    /// <summary>Which roll the dice are set for. The key goes from one to the next, and the choice is used up only when that roll comes.</summary>
    public LuckFor DiceFor { get; private set; }
    private bool ChosenHit() => !Mirrors && DiceFor == LuckFor.Hit && Gifts.ChoosesCritical() && Rolled();
    private bool ChosenTame(CreatureDef beast, TamingBar bar) => !Mirrors && DiceFor == LuckFor.Tame && Gifts.ChoosesTame(beast, bar) && Rolled();
    /// <summary>What a creature leaves when the dice are set for a drop, and which of it was chosen: what somebody wore, or else the thing worth most. Null if they aren't, or if it has nothing to choose. Then the dice wait for the next one.</summary>
    public (Find Left, string Chosen)? ChosenDrop(CreatureDef foe, Random rng)
    {
        if (Mirrors || DiceFor != LuckFor.Drop) return null; var may = Gifts.MayDrop(foe); if (may.Count == 0) return null;
        var what = may.Contains(GiftPowers.WornGear) ? GiftPowers.WornGear : may.MaxBy(m => Outfit.Price(_c, _c.Materials[m]))!; if (Gifts.Drops(foe, what, rng) is not { } left) return null; Rolled(); return (left, what);
    }
    private bool Rolled() { DiceFor = LuckFor.Nothing; GiftStirred?.Invoke("loaded_dice"); GiftDid("loaded_dice"); return true; }
    /// <summary>The server says that the roll came.</summary>
    private void RolledThere() { Gifts.Rolled(DiceFor == LuckFor.Drop); DiceFor = LuckFor.Nothing; }
    private LuckFor NextRoll() { var next = (LuckFor)(((int)DiceFor + 1) % 4); return next == LuckFor.Drop && !Gifts.DropLeft ? LuckFor.Tame : next; }

    // ---- Thick Blood -------------------------------------------------------------------------------------------

    private double GiftSuffers(string effect, double damage) { var left = Gifts.Suffers(effect, damage, double.PositiveInfinity); if (left < damage) GiftStirs(); return left; }
    /// <summary>What a bleed can still take, once shields have had their part.</summary>
    private double GiftLeaves(string effect, double damage) => effect == "bleed" && GiftAwake && Holds("thick_blood") ? Math.Min(damage, Math.Max(0, Life.Hp - _c.Birthrights["thick_blood"].AwakenedValues["healthLeft"])) : damage;
    /// <summary>A bleed or a poison is over, and the player stands. One foe counts once in a fight for each of the two.</summary>
    private void GiftOutlived() { PracticeGift(); GiftDid("thick_blood"); }

    // ---- Iron Gut ----------------------------------------------------------------------------------------------

    /// <summary>How something can be used. With an Iron Gut raw meat is a plain meal.</summary>
    public UseDef? UseOf(string id) => _c.Materials[id] is var m && m.Use is { } use ? Gifts.Drinks(HasVita(id) > 0 ? use.Kinder(Gifts.Vita) : use) : Gifts.EatsRaw(m) ? new UseDef { Meal = Spec.Food.Helps[m.Kind], Strength = Spec.Food.Share, OnlyInPeace = true } : null;
    private void EatsRaw(string meat) { Gifts.Eats(_c.Materials[meat]); if (Mirrors) return; PracticeGift(); GiftDid("iron_gut", meat); GiftStirred?.Invoke("iron_gut"); }
    /// <summary>What is left of a hit of this nature for whoever ate a monster that hurts the same way.</summary>
    private double GiftResists(IReadOnlyCollection<string> tags) => Life.Birthright is null ? 1 : 1 - Gifts.Resists(Birthrights.DamageType(tags));

    // ---- Slow Hourglass ----------------------------------------------------------------------------------------

    /// <summary>For how many seconds something good lasts on the player.</summary>
    private double Lasts(double seconds) => Gifts.Keeps(seconds);
    /// <summary>How long a battle cry of this player lasts on those who fight beside them.</summary>
    public double CryGives(string cry) => Gifts.Gives(CryLasts(cry));
    /// <summary>The good things at work on the player that will end by themselves: a cry, shields, a potion, a skill that a hit has woken, and a meal.</summary>
    public int GoodEffects => (CrySecondsLeft > 0 ? 1 : 0) + (ShieldSecondsLeft > 0 ? 1 : 0) + (WardLeft > 0 ? 1 : 0) + (Boost is not null ? 1 : 0) + _woken.Values.Count(until => until > Time) + (Life.Meal is not null ? 1 : 0);

    /// <summary>A foe falls or is let go. The last of them ends the fight, and what is at work then counts.</summary>
    private void GiftSees(Foe foe) { _goodAtEnd = GoodEffects; if (Holds("hollow_core") && Casts(foe) && ThinnedAt(foe)) _onThinned.Add(foe); }

    /// <summary>The fight is won against these foes.</summary>
    private void GiftWon(IReadOnlyList<Foe> foes)
    {
        if (Holds("slow_hourglass") && _goodAtEnd >= Several) { PracticeGift(); GiftDid("slow_hourglass", foe: foes.MaxBy(f => f.Level)); }
        if (_result.HitBy.Count == 0) foreach (var foe in _shotDown.Where(foes.Contains)) GiftDid("steady_hands", foe: foe);
        GiftWonByMagic(foes); GiftWonTogether(foes);
    }

    private void KeepMoreGifts(Keeper k) { k.All(_shotDown, k.Who); _piercedAt = k.It(_piercedAt); _goodAtEnd = k.It(_goodAtEnd); Gifts.Keep(k); DiceFor = (LuckFor)k.It((byte)DiceFor); }
}
