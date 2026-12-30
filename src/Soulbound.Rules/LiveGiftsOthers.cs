namespace Soulbound.Rules;

// Birthrights tab: the ones that do something for other players. A region with several players joins their fights here; alone nothing of this ever happens.
public sealed partial class LiveCombat
{
    // ---- Kindred Spirit ----------------------------------------------------------------------------------------

    /// <summary>How fast Will and motes come back, because a Kindred Spirit stands near this player. The region sets it again and again.</summary>
    public double Kindred { get; set; } = 1;
    /// <summary>A fight was won in which somebody else hurt the same creatures.</summary>
    private void GiftWonTogether(IReadOnlyList<Foe> foes) { if (!Holds("kindred_spirit") || Shared is not { Players: > 1 }) return; PracticeGift(); GiftDid("kindred_spirit", foe: foes.MaxBy(f => f.Level)); }

    // ---- Commander's Voice -------------------------------------------------------------------------------------

    /// <summary>The player calls an order, one of <see cref="GiftPowers.Orders"/>.</summary>
    /// <param name="target">Names the creature to strike, for "attack" only.</param>
    /// <returns>Whether anybody can hear it now.</returns>
    public bool CallsOrder(string order, string? target) { if (NextGift(null) != GiftUse.Order || !Gifts.Calls(order, Time, target)) return false; _giftReadyAt = Time + Value("waitSeconds"); return true; }
    /// <summary>What it is worth that somebody does what this player called: see <see cref="GiftPowers.Follows"/>.</summary>
    /// <param name="who">Names the ally.</param>
    public double Followed(string who, string order, string? target, double cry) { var worth = Gifts.Follows(who, true, order, Time, target, cry); if (worth <= cry) return cry; GiftStirred?.Invoke("commanders_voice"); PracticeGift(); GiftDid("commanders_voice"); return worth; }

    private (string Order, Foe? At, double Until, double More, Func<double, double>? Worth)? _called;
    /// <summary>This player can still hear the server a moment later than it has said something, and shouldn't be put back for that.</summary>
    private const double CallLeeway = 0.4;
    /// <summary>An ally called something out to this player.</summary>
    /// <param name="more">What the way to them, or out of harm, gets faster.</param>
    /// <param name="worth">What the caller's voice makes of a cry's worth. Null where a region decides it elsewhere.</param>
    public void Hears(string order, Foe? at, double seconds, double more, Func<double, double>? worth) => _called = (order, at, Time + seconds, more, worth);
    /// <summary>What this player was called to do and hasn't done yet, or null.</summary>
    public string? CalledTo => _called is { } c && Time < c.Until ? c.Order : null;
    /// <summary>"Stand by me" and "get back" make the way there faster, as long as the call lasts.</summary>
    private double Urged => _called is { Order: "stay" or "return" } c && Time < c.Until + (Mirrors ? 0 : CallLeeway) ? 1 + c.More : 1;
    /// <summary>They stand by the caller, or are out of harm. The caller's voice did that. Their pace lasts until the call is over.</summary>
    public void Heeds() { if (CalledTo is null || _called!.Value is not { Worth: { } worth } c) return; _called = c with { Worth = null }; worth(1); }
    /// <summary>A blow at the one the caller meant is worth more, once. It counts as a battle cry, so only the stronger works.</summary>
    private double Heeds(Foe foe, double cry) { if (CalledTo != "attack" || _called!.Value is not { Worth: { } worth } c || c.At != foe || JustGaveUp(foe) || OthersDecide(foe)) return cry; _called = null; return worth(cry); }

    // ---- Mender ------------------------------------------------------------------------------------------------

    /// <summary>Somebody helps this player up.</summary>
    /// <param name="health">The share of health they come back with, if that is more than the usual one.</param>
    public bool Revive(double health) { if (!Revive()) return false; Life.Hp = Math.Max(Life.Hp, LifeEngine.Derive(Life).MaxHp * health); return true; }
    /// <summary>The share of health with which somebody comes back whom this player helps up.</summary>
    public double RevivesWith => Gifts.RevivesWith(_c.Config.Assumed.Revival.RevivedHpFraction);
    /// <summary>This player has helped somebody up.</summary>
    public void HelpedUp(string who) { if (!Holds("mender")) return; PracticeGift(); GiftDid("mender", who); }
    /// <summary>The kit in the bag that mends somebody with a body like that, or null.</summary>
    public string? KitFor(RaceDef body) => !Holds("mender") || body.Category != "construct" ? null : Life.Belongings?.Goods.Keys.Where(id => _c.Materials.GetValueOrDefault(id) is { Kind: "kit", Use.Only: "construct" }).Order(StringComparer.Ordinal).FirstOrDefault();
    /// <summary>This player mends another one whose body is a construct.</summary>
    public bool Mends(LiveCombat other)
    {
        if (KitFor(other.Life.Race) is not { } kit || !AtPeace || !other.AtPeace) return false; var most = LifeEngine.Derive(other.Life).MaxHp;
        var health = Gifts.MendsConstruct(other.Life.Race.Category, other.Life.Hp / most, kit, true); if (health <= 0) return false; other.Life.Hp = Math.Min(most, other.Life.Hp + health * most); other.Healed?.Invoke(health * most); PracticeGift(); return true;
    }

    // ---- Threshold ---------------------------------------------------------------------------------------------

    /// <summary>Whether two doors so far apart could open now, wherever they stand. Asked first, because looking for a way between them takes long.</summary>
    public bool MayOpenDoors(double apart) => NextGift(null) == GiftUse.Doors && apart <= Value("meters");
    /// <summary>They couldn't stand there. Nothing is used up, but the next try has to wait a moment, so that nobody makes a region look for ways without end.</summary>
    public void DoorsFailed() => _giftReadyAt = Math.Max(_giftReadyAt, Time + DoorsAgainAfter);
    public const double DoorsAgainAfter = 1;
    /// <summary>The player opens two doors.</summary>
    /// <returns>For how many seconds they stand open, or 0 if they can't open now.</returns>
    public double OpensDoors(double apart, bool bothInSight) { if (NextGift(null) != GiftUse.Doors) return 0; var open = Gifts.OpensDoors(apart, bothInSight, Time); if (open > 0) { _giftReadyAt = Time + Value("waitSeconds"); PracticeGift(); } return open; }
    /// <summary>The region wouldn't let the doors stand there, so nothing was used up.</summary>
    public void DoorsRefused() { if (Mirrors && Holds("threshold")) _giftReadyAt = Time; }
    /// <summary>Somebody else has gone through a door of this player.</summary>
    public void DoorUsed(string by) => GiftDid("threshold", by);
}
