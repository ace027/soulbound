namespace Soulbound.Rules;

/// <summary>
/// Gear in a played fight, and everything a player does with what they carry. <see cref="Outfit"/> knows what items are and do, <see cref="Loot"/> what is left behind.
/// Items change hands only in peace. The caller knows where a merchant stands and where things lie on the ground.
/// </summary>
public sealed partial class LiveCombat
{
    /// <summary>A piece of gear has just broken. It stays, and can be repaired.</summary>
    public event Action<Gear>? Broke;
    /// <summary>A spell came apart in the caster's armor, and its motes are lost.</summary>
    public event Action? Fizzled;

    public GearDef Weapon => Outfit.Weapon(Life);
    /// <summary>Too much on the back to sprint or dodge.</summary>
    public bool Overloaded => Outfit.Overloaded(Life);
    /// <summary>Meters this weapon reaches past a sword.</summary>
    public double Reach => Life.Belongings is null ? 0 : Weapon.Reach;
    /// <summary>Meters its arrows fly, or 0.</summary>
    public double Range => Life.Belongings is null || Weapon.Range <= 0 ? 0 : Powers.RangedMeters(Weapon.Range);

    // ---- blows ---------------------------------------------------------------------

    /// <summary>What one swing of what is in the hands is worth: how much longer it takes than a sword's, its power and the Will it earns, against a full blow of the basic attack.</summary>
    private (double Longer, double Power, double Will) Hands()
    {
        if (Life.Belongings is null) return (1, Assumed.BasicAttackPower, 1);
        if (Life.Race.OwnBlows is { } own && !Outfit.CanHold(Life)) return (own.Seconds, own.Power, own.Seconds);
        var w = Weapon; var s = Spec.Items; var dual = Outfit.Dual(Life); var longer = dual ? w.Seconds / s.DualWieldFaster : w.Family == "heavy" ? w.Seconds / Powers.HeavySwings : w.Seconds;
        return (longer, dual ? w.Power * Powers.BothHands(s.DualWieldDamage) : w.Power, longer * w.Will);
    }

    /// <summary>How many times faster than a sword what is in the hands strikes, or 1. The step toward a foe keeps up with it, so a quick weapon doesn't reach less far.</summary>
    public double Quicker => Math.Max(1, 1 / Hands().Longer);

    private double PiercesArmor => Life.Belongings is null ? 0 : Weapon.IgnoresArmor;

    /// <summary>An arrow meets a foe. Returns the damage. It flies on by itself, so it lands even if the hand that let it go has moved on.</summary>
    public double ArrowLands(Swing shot, Foe foe, double offFace = 0) => Fallen || !foe.Alive || !shot.Shot || shot.Landed.Count > 0 ? 0 : Lands(shot, foe, offFace);

    // ---- wear -----------------------------------------------------------------------

    private void WearDown(Gear? g, double hundredths)
    {
        if (g is null || g.Broken) return;
        g.Condition = Math.Max(0, g.Condition - hundredths / 100); if (g.Condition < 1e-9) { g.Condition = 0; WithinLimits(); Broke?.Invoke(g); }
    }

    /// <summary>A blow of this many seconds has landed.</summary>
    private void WearWeapon(double seconds)
    {
        if (Life.Belongings is not { } own) return;
        var wear = seconds / Spec.Items.WeaponSecondsPerPercent; WearDown(own.Main, wear); if (Outfit.Dual(Life)) { WearDown(own.Off, wear); _twoWeapons = true; Practised(s => s.BothHands); } else if (Weapon.Family == "heavy") Practised(s => s.HeavyFaster > 0);
    }

    /// <summary>A blow came through to the body.</summary>
    private void WearArmor(double damage, double maxHp)
    {
        if (Life.Belongings is not { } own || damage <= 0) return;
        var wear = damage / maxHp / Spec.Items.ArmorHealthPerPercent; WearDown(own.Suit, wear); if (Outfit.Shield(Life) is not null) WearDown(own.Off, wear);
    }

    // ---- spells ------------------------------------------------------------------------

    /// <summary>How well a spell holds together, from 0 to 1: its weave and what the birthright adds, less what armor takes, and less while magic and Will pull the soul two ways and there is much Will. What isn't there is the chance that the cast goes wrong.</summary>
    public double StabilityOf(string id, bool carried = false) => _c.WeaveOf(id) is { } w ? Powers.Stability(_arts.StabilityOf(w, Will / MaxWill, Gifts.Steadied(w) + Body.Steadier - Outfit.Fizzle(Life), carried, Powers.SteadyMotes())) : Powers.Stability(Math.Clamp(1 - Outfit.Fizzle(Life), 0, 1));

    /// <summary>Whether a spell holds together now: what becomes of its power, and 0 if it came apart. One that goes wrong can hurt its caster. The dice are only thrown where they could fall badly.</summary>
    private double CastEnds(string id, bool carried = false)
    {
        if (Mirrors || !IsSpell(id)) return 1;
        var end = _c.Magic.EndOf(StabilityOf(id, carried), _rng.NextDouble); if (end == CastEnd.Clean) return 1;
        var power = (Grown(id) is null ? SkillPlans.Of(_c, _c.Skills[id]) : PlanOf(_c.Skills[id]))?.Total ?? 0; if (end == CastEnd.Backfire && power <= 0) end = CastEnd.Fizzle;   // nothing in it that could strike back
        end = GiftEnds(end, MoteCost(id)); if (end != CastEnd.Overload) Fizzled?.Invoke();
        if (_c.Magic.Backlash(Life, power, end) is > 0 and var damage) { Backlashed?.Invoke(damage); Suffers(damage, DeathCause.Weave); }
        return _c.Magic.Lands(end);
    }
    private bool ComesApart(string id) => CastEnds(id) <= 0;
    /// <summary>A cast went wrong and hurt its caster this much.</summary>
    public event Action<double>? Backlashed;

    // ---- what is found ---------------------------------------------------------------------

    /// <summary>Take up what lies there. Coin always comes along; what would be too heavy to carry at all is returned.</summary>
    public Find Take(Find found)
    {
        var left = new Find(); if (Life.Belongings is not { } own) return found;
        own.Coin += found.Coin;
        foreach (var (id, count) in found.Goods)
        {
            var each = Outfit.Weight(_c, _c.Materials[id]); var n = 0; while (n < count && Outfit.Fits(Life, each)) { own.Goods[id] = own.Goods.GetValueOrDefault(id) + 1; n++; }
            left.Add(id, count - n);
        }
        foreach (var g in found.Gear) if (Outfit.Fits(Life, Outfit.Weight(_c, g))) own.Bag.Add(g); else left.Gear.Add(g);
        return left;
    }

    /// <summary>What the foes of this fight left. The roll and what came of it are saved together, so nothing is rolled twice.</summary>
    private void Spoils(EncounterSummary summary)
    {
        if (Life.Belongings is null) return;
        foreach (var foe in _result.Killed) if (Shared?.Parts.GetValueOrDefault(foe) is { } part) summary.Loot.Add(part); else if (!foe.Spent && !Encounters.Emptied(Life, foe)) { var left = ChosenDrop(foe.Def, _rng)?.Left ?? Loot.From(_c, foe.Def, _rng, Titles.LootChance(Life, foe)); if (foe.Robbed) left.Coin = 0; summary.Loot.Add(left); }
        if (Shared is { } shared) foreach (var foe in _result.Spared) if (shared.Parts.GetValueOrDefault(foe) is { } handed) summary.Loot.Add(handed);
        Hunted(summary.Loot); summary.TooHeavy = Take(summary.Loot); CountCrystals(summary.Loot, summary.TooHeavy);
    }

    /// <summary>What a dungeon's chest, or its core once it is shattered, gives.</summary>
    /// <param name="grade">The core's grade, or that of the old ruin.</param>
    /// <param name="dungeon">Names that one dungeon of this world, for whoever finds more in it once.</param>
    public (Find Found, Find TooHeavy) Plunder(bool core, string? grade = null, string? dungeon = null)
    {
        grade ??= _c.Config.Assumed.LiveCreatures.CoreGrade; var found = Life.Belongings is null ? new Find() : core ? Loot.Core(_c, grade) : Loot.Chest(_c, grade, _rng, Life);
        if (found.Lesson is { } lesson) Life.AddDistinct(Crafting.Learned, lesson); if (!core && Life.Belongings is not null) GiftOpens(found, dungeon, grade);
        return (found, Take(found));
    }

    /// <summary>What a shattered core leaves, for those who share it.</summary>
    public Find CoreLeaves(string? grade = null) => Loot.Core(_c, grade ?? _c.Config.Assumed.LiveCreatures.CoreGrade);

    // ---- what is worn --------------------------------------------------------------------------

    /// <summary>Put on or take in hand something from the bag. What was there goes into the bag. <paramref name="second"/> asks for a one-handed weapon in the other hand.</summary>
    public ItemUse Wear(Gear g, bool second = false)
    {
        if (!AtPeace) return ItemUse.NotNow;
        if (Life.Belongings is not { } own || !own.Bag.Contains(g)) return ItemUse.NotHere;
        if (!Outfit.CanHold(Life)) return ItemUse.CantHold; if (Life.Race.OwnArmor && _c.Gear[g.Kind].Slot == "armor") return ItemUse.CantHold;
        var def = _c.Gear[g.Kind]; var oneHanded = own.Main is null || _c.Gear[own.Main.Kind].Hands == 1;
        if (second && (def is not { Slot: "weapon", Hands: 1 } || own.Main is null || !oneHanded)) return ItemUse.NoNeed;
        own.Bag.Remove(g); void Off(Gear? old) { if (old is not null) own.Bag.Add(old); }
        if (def.Slot == "armor") { Off(own.Suit); own.Suit = g; }
        else if (def.Slot == "shield" || second) { Off(own.Off); own.Off = g; if (!oneHanded) { Off(own.Main); own.Main = null; } }
        else { Off(own.Main); own.Main = g; if (def.Hands > 1) { Off(own.Off); own.Off = null; } }
        WithinLimits(); return ItemUse.Done;
    }

    /// <summary>Put something worn into the bag.</summary>
    public ItemUse TakeOff(Gear g)
    {
        if (!AtPeace) return ItemUse.NotNow;
        if (Life.Belongings is not { } own || !own.Worn.Contains(g)) return ItemUse.NotHere;
        if (own.Main == g) { own.Main = null; if (own.Off is { } off && _c.Gear[off.Kind].Slot == "weapon") { own.Main = off; own.Off = null; } } else if (own.Off == g) own.Off = null; else own.Suit = null;   // the weapon of the other hand changes over
        own.Bag.Add(g);
        WithinLimits(); return ItemUse.Done;
    }

    /// <summary>Lay something from the bag on the ground. The caller remembers where.</summary>
    public Find? LayDown(Gear g) { if (!AtPeace || Life.Belongings?.Bag.Remove(g) != true) return null; var down = new Find(); down.Gear.Add(g); return down; }
    public Find? LayDown(string material, int count)
    {
        if (!AtPeace || count < 1 || Life.Belongings is not { } own || own.Goods.GetValueOrDefault(material) < count) return null;
        Remove(own, material, count); var down = new Find(); down.Add(material, count); return down;
    }

    private static void Remove(Belongings own, string material, int count) { if ((own.Goods[material] -= count) <= 0) own.Goods.Remove(material); }
    private void Spend(Belongings own, string material, int count) { Remove(own, material, count); Forgets(material); }

    // ---- with a merchant ---------------------------------------------------------------------------

    // The caller knows which merchant stands here, and asks Merchant.Serves before it opens a stall. This only makes sure that nobody at all sells to the Hunted.

    private ItemUse Trades(out Belongings own) { own = Life.Belongings!; return !AtPeace ? ItemUse.NotNow : own is null || !Merchant.Serves(Life, outside: true) ? ItemUse.NotHere : ItemUse.Done; }

    public ItemUse Buy(MaterialDef m) => Buy(m.Sold, Merchant.Asks(Life, m), Outfit.Weight(_c, m), m.Id, own => { Forgets(m.Id); own.Goods[m.Id] = own.Goods.GetValueOrDefault(m.Id) + 1; });
    /// <summary>Buy a new piece like the one in the merchant's stock.</summary>
    public ItemUse Buy(Gear like)
    {
        var sold = Merchant.Gear(_c).Find(g => (g.Kind, g.Material, g.Quality, g.Aspect) == (like.Kind, like.Material, like.Quality, like.Aspect));
        return Buy(sold is not null, sold is null ? 0 : Merchant.Asks(Life, sold), sold is null ? 0 : Outfit.Weight(_c, sold), like.Kind, own => { sold!.By = Maker.Smith; own.Bag.Add(sold); });
    }
    private ItemUse Buy(bool sold, int price, double weight, string what, Action<Belongings> give)
    {
        if (Trades(out var own) is not ItemUse.Done and var why) return why;
        if (!sold) return ItemUse.NotForSale; if (own.Coin < price) return ItemUse.TooPoor; if (!Outfit.Fits(Life, weight)) return ItemUse.TooHeavy;
        own.Coin -= price; give(own); Traded(what, price, saved: true);
        return ItemUse.Done;
    }

    public ItemUse Sell(string material, int count)
    {
        if (Trades(out var own) is not ItemUse.Done and var why) return why;
        if (count < 1 || own.Goods.GetValueOrDefault(material) < count) return ItemUse.NotHere;
        if (_c.Materials[material].Unsold) return ItemUse.NotForSale;
        var paid = Merchant.Pays(_c, _c.Materials[material]) * count; own.Coin += paid; Spend(own, material, count); Traded(material, paid, saved: false);
        return ItemUse.Done;
    }

    /// <summary>Sell a piece from the bag.</summary>
    public ItemUse Sell(Gear g)
    {
        if (Trades(out var own) is not ItemUse.Done and var why) return why;
        if (!own.Bag.Contains(g)) return ItemUse.NotHere; if (g.Starting) return ItemUse.NotForSale;
        var paid = Merchant.Pays(_c, g); own.Coin += paid; own.Bag.Remove(g); Traded(g.Kind, paid, saved: false);
        return ItemUse.Done;
    }

    public ItemUse Repair(Gear g)
    {
        if (Trades(out var own) is not ItemUse.Done and var why) return why;
        if (!own.All.Contains(g)) return ItemUse.NotHere; if (g.Condition >= 1) return ItemUse.NoNeed;
        var cost = Merchant.RepairCost(Life, g); if (own.Coin < cost) return ItemUse.TooPoor;
        own.Coin -= cost; g.Condition = 1; Traded(g.Kind, cost, saved: true);
        return ItemUse.Done;
    }
}
