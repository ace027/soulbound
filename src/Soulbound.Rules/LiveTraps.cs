namespace Soulbound.Rules;

/// <summary>Numbers tab, "Fight and travel values": laying traps. What each trap does is with its use in items.json, how long it holds is the effect "bind".</summary>
public sealed class TrapSpec
{
    public double LaySeconds { get; set; }
    /// <summary>To take one up again, one's own or somebody else's.</summary>
    public double TakeSeconds { get; set; }
    /// <summary>So many of other people's can be kept in one day of the world. Any more fall apart in the hands, or a walk from camp to camp would be worth more than any craft.</summary>
    public int TheirsADay { get; set; }
    /// <summary>How far around its middle it catches.</summary>
    public double Meters { get; set; }
    /// <summary>How many of one player's lie at once.</summary>
    public int AtOnce { get; set; }
    /// <summary>From how far somebody else's can be seen.</summary>
    public double SeenMeters { get; set; }
    /// <summary>What a catch counts as.</summary>
    public string[] Tags { get; set; } = [];
}

/// <summary>A trap the player has laid, and where. The rules never measure a distance: the caller says who steps on it.</summary>
/// <param name="Bolt">The bolt a Trap Master has put into it, or null.</param>
public sealed record LaidTrap(string Material, double X, double Y, double Z, string? Bolt = null);

/// <summary>
/// Traps in the played game: laying, taking up, and what happens to whoever steps on one. A trap holds its victim with the same bind that skills use, so the control rules apply.
/// </summary>
public sealed partial class LiveCombat
{
    private const string TrapMaking = "trap_making";
    private readonly List<LaidTrap> _traps = [];
    /// <summary>Whom a trap caught in this fight, and who has taught something by it already. A creature that comes back is a new one.</summary>
    private readonly HashSet<Foe> _snared = [];
    private readonly List<Foe> _taughtByTrap = [], _lessons = [];
    private LaidTrap? _handled;
    private bool _lifting;
    private double _handledAt;

    /// <summary>The player's traps, the oldest first.</summary>
    public IReadOnlyList<LaidTrap> Traps => _traps;
    /// <summary>The trap in the player's hands, being laid or taken up.</summary>
    public LaidTrap? Handling => _handled;
    /// <summary>It is being taken up, not laid.</summary>
    public bool Lifting => _handled is not null && _lifting;
    public double HandlingShare => _handled is null ? 0 : Math.Clamp(1 - (_handledAt - Time) / (_lifting ? Spec.Traps.TakeSeconds : Spec.Traps.LaySeconds), 0, 1);

    /// <summary>A trap lies ready now. The second is the old one that fell apart for it, if there was one too many.</summary>
    public event Action<LaidTrap, LaidTrap?>? TrapLaid;
    /// <summary>A trap is in the bag again, or lies in front of the player if the bag is too heavy.</summary>
    public event Action<LaidTrap, Find>? TrapTaken;

    /// <summary>Asked when a trap is taken up: whether it falls apart instead. Only the caller knows whose it was and how many the player had today.</summary>
    public Func<LaidTrap, bool>? FallsApart { get; set; }

    /// <summary>Begin to lay one of the traps the player carries, at a place the caller has found good. It is in the ground when <see cref="TrapLaid"/> comes, and leaves the bag then, not before.</summary>
    public ItemUse LayTrap(string id, double x, double y, double z)
    {
        if (Life.Belongings?.Goods.GetValueOrDefault(id) is not > 0 || _c.Materials[id].Use is not { Trap: true }) return ItemUse.NotHere;
        return Handle(new LaidTrap(id, x, y, z, BoltFor(id)), false, Spec.Traps.LaySeconds);
    }

    /// <summary>The bolt that a trap of this kind takes in the player's hands: the first on the skill bar, for a trap that strikes, as long as they carry what it costs. Null without the skill for it.</summary>
    public string? BoltFor(string id) => _c.Materials[id].Use is not { Trap: true, Power: > 0 } || Powers.BoltShards is not (> 0 and var shards) || Life.Belongings?.Goods.GetValueOrDefault("shard") < shards ? null : SkillBar.FirstOrDefault(b => Powers.TrapBolt(b) is not null);

    /// <summary>Begin to take up a trap: one of the player's own, or one that somebody else laid and the caller knows of.</summary>
    public ItemUse TakeTrap(LaidTrap trap) => Handle(trap, true, Spec.Traps.TakeSeconds);

    private ItemUse Handle(LaidTrap trap, bool lifting, double seconds)
    {
        if (!AtPeace || Stuck || Deep || Time < _busyUntil || Dodging || _handled is not null) return ItemUse.NotNow;
        LowerGuard(); CurrentSwing = null; StopWork(); _handled = trap; _lifting = lifting; _handledAt = _busyUntil = Time + seconds;
        return ItemUse.Done;
    }

    /// <summary>The player moved away, or something came for them. Nothing is lost.</summary>
    public void StopHandling() { if (_handled is null) return; _handled = null; _busyUntil = Time; }

    private void AdvanceTraps()
    {
        _taughtByTrap.RemoveAll(f => !f.Alive);
        if (_handled is not { } trap) return;
        if (!AtPeace || Stuck) { StopHandling(); return; }
        if (Time < _handledAt) return;
        _handled = null; if (Mirrors) return;   // the region says when it lies there
        if (_lifting) { _traps.Remove(trap); var find = new Find(); if (FallsApart?.Invoke(trap) != true) find.Add(trap.Material, 1); if (trap.Bolt is not null) find.Add("shard", Powers.BoltShards is > 0 and var shards ? shards : 1); var rest = Take(find); TrapTaken?.Invoke(trap, rest); return; }
        if (Life.Belongings?.Goods.ContainsKey(trap.Material) != true) return;
        if (trap.Bolt is not null) if (Powers.BoltShards is > 0 and var costs && Life.Belongings.Goods.GetValueOrDefault("shard") >= costs) Spend(Life.Belongings, "shard", costs); else trap = trap with { Bolt = null };
        // One more than the player can keep an eye on: the oldest falls apart, so none that was forgotten far away stands in the way of new ones.
        Spend(Life.Belongings, trap.Material, 1); LaidTrap? old = null; if (_traps.Count >= Spec.Traps.AtOnce) { old = _traps[0]; _traps.RemoveAt(0); }
        _traps.Add(trap); TrapLaid?.Invoke(trap, old);
    }

    /// <summary>Whether a trap of the player's closes under this creature. Friends and people of the town know where not to step, a spirit has no feet, and a foe that was caught once is careful for the rest of the fight.</summary>
    public bool WouldCatch(Foe foe) => !Fallen && foe.Fights && !_snared.Contains(foe) && !LeavesAlone(foe) && !IsSpirit(foe) && !foe.Def.GuardsTown && foe.Person is null;

    /// <summary>A creature steps on one of the player's traps. It is held, and the trap is gone. Returns the damage, or null if nothing happened. It counts as a blow of the player's: the fight begins with it.</summary>
    public double? StepsOn(LaidTrap trap, Foe foe)
    {
        if (!WouldCatch(foe) || !_traps.Remove(trap)) return null;
        var use = _c.Materials[trap.Material].Use!; Join(foe); _trapHurt = true; _caught = null; _snared.Add(foe); _lastBlow = Time;
        // Only a hold teaches: a creature that nothing can bind, or that shook off three holds in a row, walks right through.
        var held = Inflict(foe, "bind"); if (held && Crafting.SkillIn(Life, TrapMaking) is { } skill) CountUse(skill);
        if (held && !_taughtByTrap.Contains(foe)) { _taughtByTrap.Add(foe); Life.Bump(LiveCounters.TargetsTrapped); _lessons.Add(foe); }
        // The trap strikes by itself, so the weapon in the player's hand, their techniques and their luck have no part in it.
        var damage = 0.0;
        GiftOtherwise(); if (trap.Bolt is { } bolt && Powers.TrapBolt(bolt) is { } plan)
        {
            var made = Spec.Items.Quality[_c.Materials[trap.Material].Quality ?? "standard"]; damage = Deal(foe, plan.AtOnce * made * plan.Against(foe.Def.Tags), 0, physical: false, blow: false, lingers: true); SpellTouches(foe, plan, made, damage);
        }
        else if (use.Power > 0) damage = Deal(foe, use.Power, 0, physical: false, blow: false, lingers: true); else Wrong(foe, false);
        return damage;
    }

    /// <summary>The player steps on a snare somebody else has laid. False if it doesn't hold them.</summary>
    public bool StepInto(string material) => _c.Materials[material].Use is { Trap: true } && Suffer("bind");

    /// <summary>What the traps of this fight taught, once for each creature. It is told when the fight is over, like everything a fight teaches.</summary>
    private void LearnFromTraps(EncounterSummary sum)
    {
        foreach (var foe in _lessons) if (!Fallen)
        {
            var ev = LifeEngine.AddEvent(Life, Spec.Traps.Tags, Spec.Affinity.Base["hit"], Formulas.WorkRisk(Spec.Affinity.Risk, Region.DangerTier, Life.Stage), Formulas.Context("trap", foe.Def.Id, Region.Id), Spec.Affinity.Outcome.Success, Region.DangerTier);
            sum.Xp += ev.Xp; sum.LevelsGained += LifeEngine.GainXp(Life, ev.Xp);
        }
        _lessons.Clear(); _snared.Clear();
    }

    /// <summary>The land has changed, so nothing lies where it did. Every trap is back in the bag.</summary>
    public void GatherTraps() { StopHandling(); foreach (var t in _traps) if (Life.Belongings is { } own) { own.Goods[t.Material] = own.Goods.GetValueOrDefault(t.Material) + 1; if (t.Bolt is not null) own.Goods["shard"] = own.Goods.GetValueOrDefault("shard") + 1; } _traps.Clear(); }

    /// <summary>In a mirror: these of the player's traps lie in the ground, as the region says.</summary>
    public void Lies(IEnumerable<LaidTrap> traps) { if (!Mirrors) throw new InvalidOperationException("only a mirror is told where its traps lie"); _traps.Clear(); _traps.AddRange(traps); }

    private void KeepTraps(Keeper k)
    {
        LaidTrap Whole(LaidTrap? t)
        {
            var id = k.Text(t?.Material!); if (k.Loading && _c.Materials.GetValueOrDefault(id)?.Use is not { Trap: true }) throw new UnknownContentException(id);
            var (x, y, z) = (k.It(t?.X ?? 0), k.It(t?.Y ?? 0), k.It(t?.Z ?? 0)); var bolt = k.Since(36) ? k.It(t?.Bolt) : null; return t ?? new LaidTrap(id, x, y, z, bolt is not null && _c.Skills.ContainsKey(bolt) ? bolt : null);
        }
        k.All(_traps, Whole); k.All(_snared, k.Who); k.All(_taughtByTrap, k.Who); k.All(_lessons, k.Who); _handled = k.Maybe(_handled, Whole); _lifting = k.It(_lifting); _handledAt = k.It(_handledAt);
    }
}
