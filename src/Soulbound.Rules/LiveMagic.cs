namespace Soulbound.Rules;

/// <summary>A spell on its way. It hurts one foe, once.</summary>
public sealed record Bolt(SkillDef Spell) { internal bool Landed { get; set; } }

/// <summary>
/// Magic in a played fight (Magic tab, and "Mana" in the Numbers tab). Spells are paid for in motes, which flow back at the pace of the region's aether.
/// A first spell is woven by hand: chosen on the Weaving page and cast until it is known. The caller flies the bolts, and says what they meet.
/// </summary>
public sealed partial class LiveCombat
{
    private const double BurnTickSeconds = 1;
    private readonly Dictionary<Foe, (double Next, int Left, double Power)> _burning = [];
    private string? _lastAspect;

    /// <summary>The spell being learned: woven by hand, and slow to cast until it is known.</summary>
    public string? Learning { get => Life.Learning; private set => Life.Learning = value; }
    /// <summary>A finished cast taught something. These are the skills.</summary>
    public event Action<IReadOnlyList<string>>? Learned;
    /// <summary>Fire hurt a foe again.</summary>
    public event Action<Foe, double>? Burned;

    public double MaxMotes => LifeEngine.Derive(Life).MaxMotes;
    /// <summary>Motes drawn from the field each second. The density is that of the aspect cast last.</summary>
    public double Flow => Outfit.Flow(Life) * Spec.Mana.FlowMotesPerSecond * (_lastAspect is { } a ? Region.Aether.GetValueOrDefault(a, 1) : 1);
    public bool Burning(Foe foe) => _burning.ContainsKey(foe);
    /// <summary>A spell is taking shape and hasn't left the hand. A blow or a dodge ends it.</summary>
    public bool Casting => CurrentTechnique is { Landed: false } t && IsBolt(t.Id);

    public bool IsSpell(string id) => _c.Skills[id].System == "magic";
    /// <summary>A spell that flies.</summary>
    public bool IsBolt(string id) => _c.Skills[id] is { Category: "active", System: "magic", Weave.Shape: "bolt" };
    /// <summary>What a spell costs: the motes in its weave. Where the spec gives no weave, the simulator's formula stands in.</summary>
    public double MoteCost(string id) => Math.Max(1, (_c.Skills[id].Weave?.Cost ?? Formulas.MoteCost(Spec, _c.Config.Assumed, _c.Skills[id].Power ?? 0)) - Outfit.MotesOff(Life, _c.Skills[id].Aspect));
    /// <summary>What a skill costs, in motes for a spell and in Will for anything else.</summary>
    public double Price(string id) => IsSpell(id) ? MoteCost(id) : WillCost(id);
    public bool CanPay(string id) => (IsSpell(id) ? Life.Motes : Will) >= Price(id);
    private void Pay(string id) { if (IsSpell(id)) { Life.Motes -= MoteCost(id); _lastAspect = _c.Skills[id].Aspect; } else Will -= WillCost(id); }

    /// <summary>The spells anyone can weave by hand: pure, stable bolts of magic rank 1.</summary>
    public IReadOnlyList<SkillDef> Weavable => [.. _c.Skills.Values.Where(s => s.GameOnly && IsBolt(s.Id))];
    public double CastsOf(string id) => Life.Counter(LiveCounters.Casts(id));

    /// <summary>Take up a spell to learn. One at a time, and only in peace; the casts of one laid aside are kept.</summary>
    public bool Weave(string id)
    {
        if (!AtPeace || Life.Skills.ContainsKey(id) || !Weavable.Any(s => s.Id == id)) return false;
        Learning = id;
        return true;
    }

    private double SecondsToCast(string id) => Life.Skills.ContainsKey(id) ? Live.CastSeconds : Live.HandWovenCastSeconds;

    private SkillUse StartBolt(string id)
    {
        if (Fallen || Time < _busyUntil || Dodging) return SkillUse.Busy;
        if (!CanPay(id)) return SkillUse.NotEnoughMotes;
        // A known spell takes as long as any other attack in all, so it hits no more often. What a hand-woven one takes longer comes on top.
        LowerGuard(); CurrentSwing = null; var cast = SecondsToCast(id); var seconds = Assumed.PlayerAttackIntervalSeconds + cast - Live.CastSeconds;
        _busyUntil = Time + seconds; CurrentTechnique = new Technique(id, seconds) { ReadyAt = Time + cast };
        return SkillUse.Started;
    }

    /// <summary>How much of the spell taking shape is done, from 0 to 1.</summary>
    public double CastShare => Casting ? Math.Clamp(1 - (CurrentTechnique!.ReadyAt - Time) / SecondsToCast(CurrentTechnique.Id), 0, 1) : 0;

    /// <summary>Let the spell go, once it is ready. Null until then. This is what counts as a finished cast, whether or not it hits anything.</summary>
    public Bolt? Release()
    {
        if (Fallen || !Casting || Time + 1e-9 < CurrentTechnique!.ReadyAt) return null;
        var id = CurrentTechnique.Id; CurrentTechnique.Landed = true; Pay(id); if (ComesApart(id)) return null; Life.Bump(LiveCounters.Casts(id));
        if (LifeEngine.CheckUnlocks(Life) is { Count: > 0 } learned) { if (Learning is { } was && Life.Skills.ContainsKey(was)) Learning = null; Learned?.Invoke(learned); }
        return new Bolt(_c.Skills[id]);
    }

    /// <summary>A bolt meets a foe. Returns the damage.</summary>
    public double BoltLands(Bolt bolt, Foe foe)
    {
        if (Fallen || !foe.Alive || bolt.Landed) return 0;
        bolt.Landed = true; Join(foe); var spell = bolt.Spell;
        var damage = Deal(foe, spell.Power!.Value * Outfit.FocusPower(Life, spell.Aspect), 1, physical: false); _result.UsedMagic = true; CountUse(spell.Id);
        if (spell.Weave!.Burn > 0 && foe.Alive) { var ticks = (int)Math.Round(Live.BurnSeconds / BurnTickSeconds); _burning[foe] = (Time + BurnTickSeconds, ticks, spell.Weave.Burn * Outfit.FocusPower(Life, spell.Aspect) / ticks); }   // again renews it, and never adds up
        return damage;
    }

    private void StopCasting() { if (Casting) { CurrentTechnique = null; _busyUntil = Time; } }

    private void AdvanceMagic(double seconds)
    {
        if (!Fallen) Life.Motes = Math.Clamp(Life.Motes + (Flow - Outfit.Drain(Life)) * seconds, 0, MaxMotes);
        foreach (var foe in _burning.Keys.ToList())
        {
            while (foe.Alive && !Fallen && _burning.TryGetValue(foe, out var burn) && Time >= burn.Next)
            {
                if (burn.Left <= 1) _burning.Remove(foe); else _burning[foe] = burn with { Next = burn.Next + BurnTickSeconds, Left = burn.Left - 1 };
                var damage = Deal(foe, burn.Power, 0, physical: false, blow: false); Burned?.Invoke(foe, damage);
            }
            if (!foe.Alive) _burning.Remove(foe);
        }
    }
}
