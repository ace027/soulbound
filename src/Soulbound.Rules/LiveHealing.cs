namespace Soulbound.Rules;

/// <summary>
/// Healing in a played fight: spells, drinks and bandages. What each gives is in spec.healing and, for things from the belt, in items.json.
/// </summary>
public sealed partial class LiveCombat
{
    public const int BeltPlaces = 4;
    private string? _taking;
    private double _takenAt, _potionReadyAt = double.NegativeInfinity;
    private double _mendUntil, _mendPerSecond;
    private bool _mendInPeace;

    /// <summary>The player got health back, and how much.</summary>
    public event Action<double>? Healed;
    /// <summary>Something from the belt was used up.</summary>
    public event Action<string>? Took;

    // ---- the belt ----------------------------------------------------------------------

    /// <summary>What can be used in a moment: the first few kinds of usable things the player carries.</summary>
    public IReadOnlyList<string> Belt => ToThrow is { } thing ? [.. OfUse.Take(BeltPlaces - 1), thing] : OfUse;
    private IReadOnlyList<string> OfUse => Life.Belongings is not { } own ? [] : [.. _belt.Concat(_c.Materials.Values.Select(m => m.Id)).Where(id => own.Goods.ContainsKey(id) && _c.Materials[id].Use is { Meal: null, Revives: 0 } use && (use.Only is null || Works(use) > 0)).Distinct().Take(BeltPlaces)];
    private readonly List<string> _belt = [];
    /// <summary>Give something a place on the belt, before everything that was put there earlier.</summary>
    public void PutOnBelt(string id) { _belt.Remove(id); _belt.Insert(0, id); if (_belt.Count > BeltPlaces) _belt.RemoveAt(BeltPlaces); }
    /// <summary>How well something works on this body, or 0.</summary>
    private double Works(UseDef use) => use.Only is { } only ? Life.Race.Category == only && Outfit.Helps(Life) <= 0 ? 1 : 0 : Outfit.Helps(Life);
    /// <summary>The one at hand.</summary>
    public string? AtHand { get => Belt is { Count: > 0 } belt ? belt.Contains(_atHand) ? _atHand : belt[0] : null; set => _atHand = value; }
    private string? _atHand;
    public void NextAtHand() { if (Belt is { Count: > 0 } belt && AtHand is { } now) _atHand = belt[(belt.ToList().IndexOf(now) + 1) % belt.Count]; }

    /// <summary>Seconds until another potion can be drunk.</summary>
    public double PotionReadyIn => Math.Max(0, _potionReadyAt - Time);
    /// <summary>What the player is drinking right now.</summary>
    public string? Taking => _taking;
    /// <summary>How much of it is down, from 0 to 1.</summary>
    public double TakingShare => _taking is { } id ? Math.Clamp(1 - (_takenAt - Time) / UseOf(id)!.Seconds, 0, 1) : 0;
    /// <summary>A bandage is still working, and for how many seconds.</summary>
    public bool Mending => Time < _mendUntil;
    public double MendingFor => Math.Max(0, _mendUntil - Time);

    /// <summary>Use something that is carried. It is gone once it has worked, not before. <paramref name="near"/> gives the creatures within so many meters, the nearest first, for what is thrown.</summary>
    public ItemUse Use(string id, Func<double, IReadOnlyList<Foe>>? near = null)
    {
        if (Life.Belongings?.Goods.GetValueOrDefault(id) is not > 0 || UseOf(id) is not { } use) return ItemUse.NotHere;
        if (use.Trap) return ItemUse.NotNow;   // it goes into the ground: see LayTrap
        if (Works(use) <= 0) return ItemUse.NoHelp;
        if (Fallen) return UseDown(id, use, near);
        if (Stuck || Time < _busyUntil || Dodging || use.OnlyInPeace && !AtPeace) return ItemUse.NotNow;
        if (use.Prepares == Light && LitFor > 0) { PutOut(); return ItemUse.Done; }   // that torch is done, and no new one is spent
        if (use.Potion && PotionReadyIn > 0) return ItemUse.NotYet;
        IReadOnlyList<Foe> around = OnFoes(use) && near is not null ? [.. near(use.Meters).Where(f => f.Fights)] : [];
        if (OnFoes(use) ? around.Count == 0 : !use.Each.Any(Needs)) return ItemUse.NoNeed; if (OathStops(use) || use.Meal is not null && OathStopsMeal(id)) return ItemUse.Oath;
        StopGathering(); LowerGuard(); CurrentSwing = null;
        if (use.Seconds <= 0) { Take(id, use, around); return ItemUse.Done; }
        _taking = id; _takenAt = _busyUntil = Time + use.Seconds;
        return ItemUse.Done;
    }

    /// <summary>Awakened, a Stubborn Heart can still use one thing while it lies fallen, such as a cloud of smoke. Nothing that heals: only a revival brings anybody back.</summary>
    private ItemUse UseDown(string id, UseDef use, Func<double, IReadOnlyList<Foe>>? near)
    {
        if (_way.CrawlSpeed <= 0 || LifeOver) return ItemUse.NotNow; if (use.Each.Any(u => u.Health > 0 || u.Revives > 0 || u.Meal is not null)) return ItemUse.NoHelp;
        IReadOnlyList<Foe> around = OnFoes(use) && near is not null ? [.. near(use.Meters).Where(f => f.Fights)] : []; if (OnFoes(use) ? around.Count == 0 : use.Each.All(u => u.Boost is null && u.Motes <= 0)) return ItemUse.NoNeed;
        if (!_way.UsesWhileDown(id)) return ItemUse.NotYet; Take(id, use, around); return ItemUse.Done;
    }

    private bool Needs(UseDef use)
    {
        if (use.Meal is not null || use.Boost is not null || use.Days > 0) return true;
        var stats = LifeEngine.Derive(Life);
        return use.Health > 0 && Life.Hp < stats.MaxHp - 1e-9 && !_own.StopsHealing(Status) && !(use.Over > 0 && Mending) || use.Motes > 0 && !Gifts.Hollow && Life.Motes < stats.MaxMotes - 1e-9 || use.Ends.Any(_own.Has);
    }

    private void Take(string id, UseDef use, IReadOnlyList<Foe>? near = null)
    {
        TakesOne(id); Spend(Life.Belongings!, id, 1); if (use.Potion) _potionReadyAt = Time + Spec.Healing.PotionWaitSeconds; if (!OnFoes(use) && use.Each.Any(u => u.Boost is not null)) (_boost, _also) = (null, null);   // one potion at a time works for a while
        foreach (var part in use.Each) Works(id, part, near); Took?.Invoke(id);
    }

    private void Works(string id, UseDef use, IReadOnlyList<Foe>? near)
    {
        var stats = LifeEngine.Derive(Life); var helps = Works(use); var stanched = use.Ends.Contains(Bleeding) && _own.Has(Bleeding); Cure(use.Ends); CountsAsWound(use.Health * helps * stats.MaxHp, stanched);
        if (use.Meal is { } meal) { if (_c.Materials[id].Use is null) EatsRaw(id); else { Food.Eat(Life, meal, use.Strength); Eats(_c.Materials[id].Plain ?? id); } Powers.Eats(IsDish(id) ? Lending : null); WithinLimits(); } else if (use.Boost is not null) Begin(use, helps, near ?? []); else if (use.Days > 0) Life.Prepared[use.Prepares ?? _c.Materials[id].Plain ?? id] = Life.PlayMinutes + use.Days * Spec.Time.InGameDayRealMinutes;
        if (use.Health <= 0 && use.Motes <= 0) return;
        if (use.Over > 0) MendOver(use.Health * helps * stats.MaxHp, use.Over, use.OnlyInPeace); else Heal(use.Health * helps * stats.MaxHp);
        if (!Gifts.Hollow) Life.Motes = Math.Min(stats.MaxMotes, Life.Motes + use.Motes * helps * stats.MaxMotes);
    }

    private void StopTaking() { StopGathering(); StopTreating(); if (_taking is null) return; _taking = null; _busyUntil = Time; }

    // ---- health ----------------------------------------------------------------------------

    /// <summary>What healing magic of this power gives this body.</summary>
    public double HealingOf(double power) => power * Spec.Healing.PerPower * LifeEngine.Derive(Life).AttackScalar;

    /// <summary>Give the player health back. Returns how much of it there was room for.</summary>
    private double Heal(double amount)
    {
        if (Mirrors || Fallen || amount <= 0 || _own.StopsHealing(Status)) return 0;
        var room = Math.Min(amount, LifeEngine.Derive(Life).MaxHp - Life.Hp); if (room <= 0) return 0;
        Life.Hp += room; Healed?.Invoke(room);
        return room;
    }

    /// <summary>Heal bit by bit. A new one replaces the old.</summary>
    private void MendOver(double amount, double seconds, bool onlyInPeace) { _mendUntil = Time + seconds; _mendPerSecond = amount / seconds; _mendInPeace = onlyInPeace; }

    private void AdvanceHealing(double seconds)
    {
        if (_taking is { } id && Time >= _takenAt) { _taking = null; if (Life.Belongings?.Goods.ContainsKey(id) == true) Take(id, UseOf(id)!); }
        if (Fallen || _mendInPeace && InFight) { _mendUntil = Math.Min(_mendUntil, Time); return; }
        if (Time - seconds < _mendUntil && !_own.StopsHealing(Status)) Life.Hp = Math.Min(LifeEngine.Derive(Life).MaxHp, Life.Hp + _mendPerSecond * (Math.Min(Time, _mendUntil) - (Time - seconds)));
    }

    /// <summary>The spell that heals its own caster has left the hand. Healing magic burns the undead, though it never kills them.</summary>
    private void MendSelf(SkillDef spell, double times, bool fromItem)
    {
        var amount = HealingOf(times * spell.Power!.Value * PowerOfSpell(spell, fromItem, heals: true)); Used(spell.Id, fromItem);
        if (Mirrors) return; if (Life.Hp < LifeEngine.Derive(Life).MaxHp - 1e-6) SpellWorked(spell.Id, fromItem); if (Life.Race.Category == "undead") Life.Hp = Math.Max(Math.Min(1, Life.Hp), Life.Hp - amount); else { CountsAsWound(amount, false); Heal(amount); }
    }
}
