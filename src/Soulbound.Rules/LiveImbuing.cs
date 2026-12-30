namespace Soulbound.Rules;

/// <summary>
/// Weaves in items, in the played game: the work at a station, and the charges of what is in the hands. A charge does in a fight what its spell does, but with the weave's own power, and it teaches nobody magic. <see cref="Imbuing"/> has the rules.
/// </summary>
public sealed partial class LiveCombat
{
    /// <summary>The places on the skill bar for what the two hands hold.</summary>
    public const string MainCharge = "charge:main", OffCharge = "charge:off";
    /// <summary>The moment from which charges work again.</summary>
    private double _chargeAt = double.NegativeInfinity;
    private Gear? _setting;
    private string? _settingSpell, _settingCrystal;
    private double _setAt;
    private bool _trailFromItem;

    /// <summary>A spell was set into an item, and what the work taught.</summary>
    public event Action<Gear, EncounterSummary>? Enchanted;
    /// <summary>A fight or a fall ended the work. The crystal is still there.</summary>
    public event Action? EnchantingStopped;
    /// <summary>The player stands on a leyline. The caller knows.</summary>
    public bool OnLeyline { get; set; }

    private Imbuing Items => new(Life, Growth) { NextAt = _chargeAt };

    // ---- charges in a fight ---------------------------------------------------------------------

    public static bool IsCharge(string id) => id is MainCharge or OffCharge;
    /// <summary>The item behind a place on the bar.</summary>
    public Gear? ItemOf(string charge) => charge switch { MainCharge => Life.Belongings?.Main, OffCharge => Life.Belongings?.Off, _ => null };
    /// <summary>The skill that a place on the bar uses: itself, or the spell in the item.</summary>
    public string SkillOf(string id) => IsCharge(id) ? ItemOf(id)?.In?.Weave?.Skill ?? id : id;
    /// <summary>Whether that hand holds an item with a weave.</summary>
    private bool HoldsWeave(string charge) => ItemOf(charge)?.In?.Weave is not null;
    /// <summary>What the hands hold with a weave in it, and the player hasn't put on the bar.</summary>
    public IReadOnlyList<string> Unplaced => [.. new[] { MainCharge, OffCharge }.Where(p => HoldsWeave(p) && !Life.BarOrder.Contains(p))];
    /// <summary>What keeps a charge from being used, or Ready.</summary>
    public ImbueUse ChargeUse(string charge) => ItemOf(charge) is { } g ? Items.CanTrigger(g, Time) : ImbueUse.NotHere;
    /// <summary>Seconds until any charge works again.</summary>
    public double ChargeWait => Math.Max(0, _chargeAt - Time);

    private SkillUse StartCharge(string charge, IReadOnlyCollection<Foe> reached) => ChargeUse(charge) switch
    {
        ImbueUse.Ready => Begin(SkillOf(charge), reached, charge),
        ImbueUse.Wait => SkillUse.NotReady,
        ImbueUse.Broken => SkillUse.ItemBroken,
        ImbueUse.Empty => SkillUse.NoCharge,
        _ => SkillUse.NotKnown
    };

    /// <summary>The charge leaves the item. How much of its power lands: 0 if it came apart. A weave that goes wrong hurts its wielder, whatever they wear.</summary>
    private double ChargeEnds(string charge)
    {
        var items = Items; if (ItemOf(charge) is not { } g) return 0;
        if (Mirrors) { items.Spend(g, Time); _chargeAt = items.NextAt; return 1; }   // a guess for the skill bar; what comes of it, and what is left, the region says
        if (items.Trigger(g, Time, _rng.NextDouble) is not { } used) return 0;
        _chargeAt = items.NextAt; if (used.End == CastEnd.Clean) return 1;
        if (used.End != CastEnd.Overload) Fizzled?.Invoke();
        if (used.Backlash > 0) { Backlashed?.Invoke(used.Backlash); Suffers(used.Backlash, DeathCause.Weave); }
        return used.Lands;
    }

    /// <summary>The cast was broken off. Its charge stays in the item, but the wait begins.</summary>
    private void ChargeBreaksOff() { var items = Items; items.Interrupt(Time); _chargeAt = items.NextAt; }

    /// <summary>A spell was used and did what it does: practice for a caster, and nothing for whoever only holds an item.</summary>
    private void Used(string id, bool fromItem, bool finished = false) { if (!fromItem) CountUse(id, finished); }
    private void MagicDone(bool fromItem) { if (fromItem) { _result.UsedCharge = true; GiftOtherwise(); } else _result.UsedMagic = true; }

    // ---- filling them again ---------------------------------------------------------------------------

    /// <summary>Fill one charge from the player's own motes. Only in peace.</summary>
    public ImbueUse RefillCharge(Gear g)
    {
        var items = Items; var why = items.Refill(g, Life.Motes, AtPeace); if (why == ImbueUse.Ready) Life.Motes -= items.MotesFor(g);
        return why;
    }

    // ---- the work ---------------------------------------------------------------------------------------

    /// <summary>What keeps this life from setting a spell into an item, station aside.</summary>
    public ImbueUse CanEnchant(Gear g, string spell, string crystal) => Items.CanEnchant(g, spell, crystal);
    /// <summary>The station an item is enchanted at.</summary>
    public string EnchantsAt(Gear g) => Items.Station(g);
    /// <summary>The item being worked on, and the spell that goes into it.</summary>
    public Gear? Enchanting => _setting;
    public string? EnchantingWith => _settingSpell;
    public double EnchantingShare => _setting is null ? 0 : Math.Clamp(1 - (_setAt - Time) / (_c.Imbuing.Enchanting.Minutes * 60), 0, 1);

    /// <summary>Begin to set a spell into an item. The crystal is spent when the work is done, not before; whoever walks away begins again.</summary>
    public ImbueUse StartEnchanting(Gear g, string spell, string crystal)
    {
        if (!AtPeace || Stuck) return ImbueUse.NotNow; if (CanEnchant(g, spell, crystal) is not ImbueUse.Ready and var why) return why;
        StopGathering(); StopWork(); (_setting, _settingSpell, _settingCrystal) = (g, spell, crystal); _setAt = Time + _c.Imbuing.Enchanting.Minutes * 60;
        return ImbueUse.Ready;
    }

    private void StopEnchanting() { _setting = null; _settingSpell = _settingCrystal = null; }

    private void AdvanceImbuing(double seconds)
    {
        if (OnLeyline && !Fallen) Items.Rest(seconds);
        if (_setting is not { } g) return;
        if (!AtPeace || Helpless) { if (Mirrors) return; StopEnchanting(); EnchantingStopped?.Invoke(); return; }
        if (Time < _setAt || Mirrors) return;   // what comes of it, the region says
        var (spell, crystal) = (_settingSpell!, _settingCrystal!); StopEnchanting(); if (Items.Enchant(g, spell, crystal) != ImbueUse.Ready) return;
        Life.Bump(Counters.Crafts); var sum = new EncounterSummary(); var skill = _c.Imbuing.Enchanting.Skill;
        Teach(sum, "enchant", spell, Spec.Affinity.Base["craft"], TierOf(_c.Materials[crystal].Grade), true, Life.Skills.ContainsKey(skill) ? skill : null); Enchanted?.Invoke(g, sum);
    }

    private void KeepImbuing(Keeper k)
    {
        _chargeAt = k.It(_chargeAt); _setAt = k.It(_setAt); _settingSpell = k.It(_settingSpell); _settingCrystal = k.It(_settingCrystal); OnLeyline = k.It(OnLeyline); _trailFromItem = k.It(_trailFromItem); _result.UsedCharge = k.It(_result.UsedCharge);
        var at = k.It(_setting is { } g && Life.Belongings is { } own ? own.All.ToList().IndexOf(g) : -1); if (k.Loading) _setting = at < 0 ? null : Life.Belongings?.All.ElementAtOrDefault(at);
        if (k.Loading && _setting is not null && !k.Content.Skills.ContainsKey(_settingSpell!)) throw new UnknownContentException(_settingSpell!);
    }
}
