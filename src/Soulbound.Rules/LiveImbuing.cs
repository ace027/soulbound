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
    public IReadOnlyList<string> Unplaced => [.. new[] { MainCharge, OffCharge }.Where(p => HoldsWeave(p) && !Life.BarOrder.Contains(p)), .. WillPlaces.All.Where(p => HasPlace(p) && !Life.BarOrder.Contains(p))];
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
    public Gear? Enchanting => _settingSpell is null ? null : _setting;
    public string? EnchantingWith => _settingSpell;
    public double EnchantingShare => Enchanting is null ? 0 : Math.Clamp(1 - (_setAt - Time) / (_c.Imbuing.Enchanting.Minutes * 60), 0, 1);

    /// <summary>Begin to set a spell into an item. The crystal is spent when the work is done, not before; whoever walks away begins again.</summary>
    public ImbueUse StartEnchanting(Gear g, string spell, string crystal)
    {
        if (!AtPeace || Stuck) return ImbueUse.NotNow; if (CanEnchant(g, spell, crystal) is not ImbueUse.Ready and var why) return why;
        StopGathering(); StopWork(); (_setting, _settingSpell, _settingCrystal) = (g, spell, crystal); _setAt = Time + _c.Imbuing.Enchanting.Minutes * 60;
        return ImbueUse.Ready;
    }

    private void StopEnchanting() { _setting = null; _settingSpell = _settingCrystal = null; _carving = _carvingInstead = _practicing = null; }

    // ---- runes ------------------------------------------------------------------------------------------

    /// <summary>The rune that is being carved, and the one whose place it takes.</summary>
    private string? _carving, _carvingInstead;
    /// <summary>The plain piece that a practice rune goes into.</summary>
    private string? _practicing;

    /// <summary>A rune was carved into an item, or a practice one into a plain piece, and what the work taught.</summary>
    public event Action<Gear?, string, EncounterSummary>? Carved;
    /// <summary>What keeps this life from carving a rune into an item, station aside.</summary>
    public ImbueUse CanCarve(Gear g, string rune, string? instead = null) => Items.CanCarve(g, rune, instead);
    public ImbueUse CanPractice(string material) => Items.CanPractice(material);
    public int RuneSlots(Gear g) => Items.Slots(g);
    /// <summary>The runes that work for this life now.</summary>
    public IReadOnlySet<string> RunesWorn => Items.Worn;
    public Gear? CarvingInto => _carving is null ? null : _setting;
    public string? Carving => _carving;
    public string? Practicing => _practicing;
    /// <summary>Where the spell, the rune or the practice piece that is being worked on belongs, or null.</summary>
    public string? ImbuesAt => _setting is { } g ? EnchantsAt(g) : _practicing is { } plain ? Crafting.For(_c.Materials[plain].Kind).Station : null;
    /// <summary>How much of the rune is done, a practice one too.</summary>
    public double CarvingShare => _carving is null && _practicing is null ? 0 : Math.Clamp(1 - (_setAt - Time) / (_c.Imbuing.Runes.Minutes * 60), 0, 1);

    /// <summary>Begin to carve a rune. As with a spell, the crystal is spent when the work is done, and only then is a rune in its place lost.</summary>
    public ImbueUse StartCarving(Gear g, string rune, string? instead = null)
    {
        if (!AtPeace || Stuck) return ImbueUse.NotNow; if (CanCarve(g, rune, instead) is not ImbueUse.Ready and var why) return why;
        StopGathering(); StopWork(); (_setting, _carving, _carvingInstead) = (g, rune, instead); _setAt = Time + _c.Imbuing.Runes.Minutes * 60; return ImbueUse.Ready;
    }

    /// <summary>Begin to carve a rune that does nothing into a plain piece of stone or wood.</summary>
    public ImbueUse StartPractice(string material)
    {
        if (!AtPeace || Stuck) return ImbueUse.NotNow; if (CanPractice(material) is not ImbueUse.Ready and var why) return why;
        StopGathering(); StopWork(); _practicing = material; _setAt = Time + _c.Imbuing.Runes.Minutes * 60; return ImbueUse.Ready;
    }

    private void CarvingDone()
    {
        var (g, rune, instead, plain) = (_setting, _carving, _carvingInstead, _practicing); StopEnchanting();
        if ((plain is not null ? Items.Practice(plain) : Items.Carve(g!, rune!, instead)) != ImbueUse.Ready) return;
        if (plain is null) CountRune(g!, instead); var spec = _c.Imbuing.Runes; Life.Bump(Counters.Crafts); var sum = new EncounterSummary(); var skill = Life.Skills.ContainsKey(spec.Skill) ? spec.Skill : null;
        Teach(sum, "carve", plain ?? rune!, Spec.Affinity.Base["craft"] * (plain is null ? 1 : Spec.Crafting.ShortWork), TierOf(_c.Materials[plain is null ? spec.Crystal : spec.Practice.Crystal].Grade), true, skill);
        Carved?.Invoke(g, plain ?? rune!, sum);
    }

    private void AdvanceImbuing(double seconds)
    {
        if (OnLeyline && !Fallen) Items.Rest(seconds);
        if (_setting is null && _practicing is null) return;
        if (!AtPeace || Helpless) { if (Mirrors) return; StopEnchanting(); EnchantingStopped?.Invoke(); return; }
        if (Time < _setAt || Mirrors) return;   // what comes of it, the region says
        if (_carving is not null || _practicing is not null) { CarvingDone(); return; }
        var g = _setting!;
        var (spell, crystal) = (_settingSpell!, _settingCrystal!); StopEnchanting(); if (Items.Enchant(g, spell, crystal) != ImbueUse.Ready) return;
        Life.Bump(Counters.Crafts); var sum = new EncounterSummary(); var skill = _c.Imbuing.Enchanting.Skill;
        Teach(sum, "enchant", spell, Spec.Affinity.Base["craft"], TierOf(_c.Materials[crystal].Grade), true, Life.Skills.ContainsKey(skill) ? skill : null); Enchanted?.Invoke(g, sum);
    }

    private void KeepImbuing(Keeper k)
    {
        _chargeAt = k.It(_chargeAt); _setAt = k.It(_setAt); _settingSpell = k.It(_settingSpell); _settingCrystal = k.It(_settingCrystal); OnLeyline = k.It(OnLeyline); _trailFromItem = k.It(_trailFromItem); _result.UsedCharge = k.It(_result.UsedCharge);
        var at = k.It(_setting is { } g && Life.Belongings is { } own ? own.All.ToList().IndexOf(g) : -1); if (k.Loading) _setting = at < 0 ? null : Life.Belongings?.All.ElementAtOrDefault(at);
        if (k.Loading && _settingSpell is { } spell && !k.Content.Skills.ContainsKey(spell)) throw new UnknownContentException(spell);
        if (!k.Since(22)) return; _carving = k.It(_carving); _carvingInstead = k.It(_carvingInstead); _practicing = k.It(_practicing);
        if (k.Loading) { foreach (var rune in new[] { _carving, _carvingInstead }.OfType<string>()) if (!k.Content.Imbuing.Runes.Kinds.ContainsKey(rune)) throw new UnknownContentException(rune); if (_practicing is { } plain && !k.Content.Materials.ContainsKey(plain)) throw new UnknownContentException(plain); }
    }
}
