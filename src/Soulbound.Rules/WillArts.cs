namespace Soulbound.Rules;

// Battle Will tab: Warrior stats, Surge, Pressure, Imbuing, Will ranks, Will across the races, Mastering both. Numbers are in will.json. The played game uses it through LiveWill.cs.

/// <summary>What a life has to remember for this. Whoever connects it to the game saves it with the life.</summary>
public sealed class WillRecord
{
    /// <summary>Lifetime affinity earned with each weapon family in hand.</summary>
    public Dictionary<string, double> ByFamily { get; } = [];
    /// <summary>How often each built technique has landed, by its id.</summary>
    public Dictionary<string, int> Landed { get; } = [];
    /// <summary>The technique being tried out. After it has landed often enough it is a skill.</summary>
    public string? Trying { get; set; }
    /// <summary>What this life has been told of once: that it can Surge or imbue, and that its soul pulls two ways.</summary>
    public HashSet<string> Told { get; } = [];
    /// <summary>The spell that the player set onto each technique.</summary>
    public Dictionary<string, string> Carries { get; } = [];
}

/// <summary>Why something can't be done with Will.</summary>
public enum WillUse { Ready, NoBody, Rank, Will, Wait }
/// <summary>What pressure does to a foe.</summary>
public enum Pressed { Nothing, Hesitates, Flees }

/// <summary>A technique that carries a weave: what it does together, and both prices.</summary>
public sealed record Carried(double Power, double Will, int Motes, string Mark);

/// <summary>One life's Will beyond the meter. The caller owns the meter and the clock, and says how much Will there is.</summary>
public sealed class WillArts(LifeState life, SkillGrowth growth, WillRecord record)
{
    private readonly ContentSet _c = life.Content;
    private WillSet Rules => _c.Will;
    private string Category => life.Race.Category;
    private double _surgeUntil = double.NegativeInfinity, _imbuedUntil = double.NegativeInfinity;
    private int _inRow;
    private bool _half, _pressed, _clashed;

    /// <summary>For test starts and measurements: bring a life to a Will rank without putting anything else on its skill bar. It masters the Will skills it knows, and what is missing counts as mastery of one that was used up.</summary>
    public static void Train(LifeState life, int rank, string system = "will")
    {
        bool There() => LifeEngine.Rank(life, system) >= rank; var spent = life.Content.Skills.Values.First(s => s.System == system && !life.Skills.ContainsKey(s.Id)).Id; if (system == "will") spent = "tech:stance:ward";
        foreach (var s in life.Skills.Values.Where(s => life.Content.Skills[s.Id].System == system)) { s.Points = 1e6; while (s.Level < 10 && !There()) s.Level++; }
        for (var more = 1; more <= 1000 && !There(); more++) life.Growth.UsedUp[spent] = new(more, system == "will" ? "power_strike" : "ember_bolt");
    }

    public WillRecord Record => record;
    public int Rank => growth.Rank("will");
    private bool HasBody => !Rules.Races.NoBody.Contains(Category);

    /// <summary>What runs right now, saved with the fight.</summary>
    internal void Keep(Keeper k) { _surgeUntil = k.It(_surgeUntil); _imbuedUntil = k.It(_imbuedUntil); _inRow = k.It(_inRow); _half = k.It(_half); _pressed = k.It(_pressed); _clashed = k.It(_clashed); }
    /// <summary>Show what a region says: until when it surges, and the weapon is imbued.</summary>
    internal void Show(double surge, double imbued) { _surgeUntil = surge; _imbuedUntil = imbued; }
    internal double SurgeEnds => _surgeUntil;
    public double SurgeSecondsLeft(double now) => Math.Max(0, _surgeUntil - now);
    public double ImbuedSecondsLeft(double now) => Math.Max(0, _imbuedUntil - now);
    /// <summary>Seconds until another Surge can begin, once this one is over.</summary>
    public double SurgeRest(double now) => Math.Max(0, _surgeUntil + Rules.Surge.RestSeconds - now);

    // ---- the warrior's stats --------------------------------------------------------------

    /// <summary>How well Will flows through a weapon family, 0 to 100, and what that multiplies a technique's power by. It stands in the Skill bucket.</summary>
    public double Proficiency(string family) => Math.Min(100, record.ByFamily.GetValueOrDefault(family) / Rules.Proficiency.AffinityPerPoint);
    public double PowerOf(string family) => 1 + Rules.Proficiency.PowerAtMost * Proficiency(family) / 100;
    public void Learn(string family, double affinity) { if (affinity > 0) record.ByFamily[family] = record.ByFamily.GetValueOrDefault(family) + affinity; }

    /// <summary>How precisely Will is shaped: the mirror of Control. It is the Will rank, and more in a Surge.</summary>
    public int Discipline(double now)
    {
        var most = Rules.Discipline.SpeechForms.Any(life.FormsTaken.Contains) ? int.MaxValue : Rules.Discipline.Most.GetValueOrDefault(Category, int.MaxValue);
        return Math.Min(Rank, most) + (Surging(now) ? Rules.Discipline.Surge : 0);
    }

    /// <summary>What every gain of Will is multiplied by.</summary>
    public double Drive => Rules.Races.Drive.GetValueOrDefault(Category, 1) * (Divided ? 1 - Rules.Hybrid.DriveLost : 1);
    public double WillForKill => Rules.Races.WillPerKill.GetValueOrDefault(Category) * Drive;
    public double WillForGuardingAnAlly => Rules.Gains.GuardedAlly * Drive;
    /// <summary>What the armor adds when a technique lands.</summary>
    public double WillFromArmor(TechniquePlan landed) => WillFromArmor(landed.Technique);
    public double WillFromArmor(WillTechnique landed) => life.Belongings?.Suit is { } suit && Rules.Gains.Armor.TryGetValue(suit.Kind, out var gain) && landed.Intents.Any(gain.Intents.Contains) ? gain.Will * Drive : 0;
    /// <summary>Will a second while one of these foes fights: it is of a high tier, or far above this life's level.</summary>
    public double WillFrom(IEnumerable<(string Tier, int Level)> foes) => foes.Any(f => Rules.Gains.StrongerFoeTiers.Contains(f.Tier) || f.Level >= life.LifeLevel + Rules.Gains.StrongerFoeLevels) ? Rules.Gains.StrongerFoePerSecond * Drive : 0;
    /// <summary>Whether Will fades after a fight, and the share of the meter a fight begins with at least.</summary>
    public bool Fades => !Rules.Races.NeverFades.Contains(Category);
    public double StartsWith => Rules.Races.StartsWith.GetValueOrDefault(life.Race.Id);

    /// <summary>Whether fear finds no hold on this life now, and the Will that being frightened takes.</summary>
    public bool Fearless(double willShare) => Category == "construct" || Rank >= Rules.Pressure.FearlessRank && willShare > Rules.Pressure.FearlessAbove;
    public double LostToFear(double willShare) => Fearless(willShare) || Rules.Races.Fearless.Contains(Category) ? 0 : -Rules.Gains.Frightened;

    // ---- techniques -------------------------------------------------------------------------

    /// <summary>Whether this life can use a technique with so much Will. In a Surge they cost nothing.</summary>
    public WillUse CanUse(TechniquePlan plan, double will, double now, bool built = true) =>
        !HasBody ? WillUse.NoBody : built && Rules.RankFor(plan.Technique) > Rank ? WillUse.Rank : !Surging(now) && will < Math.Max(plan.Will, plan.WillPerSecond) ? WillUse.Will : WillUse.Ready;
    public double PriceOf(TechniquePlan plan, double now) => Surging(now) ? 0 : plan.Will;

    /// <summary>A built technique has landed. True when that makes it a skill to keep.</summary>
    public bool Landed(WillTechnique t) => (record.Landed[t.Id] = record.Landed.GetValueOrDefault(t.Id) + 1) == Rules.SavedAfter;
    /// <summary>A combination that this life has seen. Three intents stay hidden until then.</summary>
    public bool Knows(WillTechnique t) => t.Intents.Length < 3 || record.Landed.ContainsKey(t.Id);

    // ---- Surge ------------------------------------------------------------------------------

    public bool Surging(double now) => now < _surgeUntil;
    /// <summary>What a Surge adds, in the Battle state bucket.</summary>
    public double Damage(double now) => Surging(now) ? 1 + Rules.Surge.Damage : 1;
    public double Speed(double now) => Surging(now) ? 1 + Rules.Surge.Speed : 1;

    /// <summary>What a Surge now would spend: all of a full meter, or half a meter. Another half can follow while one runs.</summary>
    public (WillUse Use, double Will) CanSurge(bool half, double will, double maxWill, double now)
    {
        var s = Rules.Surge; if (!HasBody) return (WillUse.NoBody, 0);
        if (Rank < (half ? s.HalfRank : s.Rank)) return (WillUse.Rank, 0);
        if (Surging(now) ? !half || !_half || _inRow >= s.InRow.GetValueOrDefault(Rank, 1) : now < _surgeUntil + s.RestSeconds) return (WillUse.Wait, 0);
        var needs = half ? maxWill / 2 : maxWill;
        return (will < needs - 1e-9 ? WillUse.Will : WillUse.Ready, needs);
    }

    /// <summary>Surge. Returns the Will it spends, or 0 if it can't.</summary>
    public double Surge(bool half, double will, double maxWill, double now)
    {
        if (CanSurge(half, will, maxWill, now) is not (WillUse.Ready, var spends)) return 0;
        var chained = Surging(now); _inRow = chained ? _inRow + 1 : 1; _half = half; _surgeUntil = (chained ? _surgeUntil : now) + Rules.Surge.Seconds * (half ? 0.5 : 1);
        return spends;
    }

    // ---- imbuing and cutting spells ------------------------------------------------------------

    public WillUse CanImbue(double will) => !HasBody ? WillUse.NoBody : Rank < Rules.Imbuing.Rank ? WillUse.Rank : will < Rules.Imbuing.Will ? WillUse.Will : WillUse.Ready;
    /// <summary>Push Will into the weapon. Returns what it costs, or 0 if it can't be done.</summary>
    public double Imbue(double will, double now) { if (CanImbue(will) != WillUse.Ready) return 0; _imbuedUntil = now + Rules.Imbuing.Seconds; return Rules.Imbuing.Will; }
    /// <summary>The weapon hits spirits at any Manifestation, at full damage. It has no aspect and leaves no mark.</summary>
    public bool Imbued(double now) => now < _imbuedUntil || HasBody && Rank >= Rules.Imbuing.AlwaysRank;

    /// <summary>Whether a technique that hits a caster ends the spell. Its motes are gone then.</summary>
    public bool CutsSpell(TechniquePlan plan, int needs, double meters, double now) =>
        plan.CutsSpells && Imbued(now) && Discipline(now) >= needs && (plan.Technique.Form != "projection" || Rank >= Rules.Imbuing.AlwaysRank && meters <= Rules.Imbuing.CutsFarMeters);
    /// <summary>Cut the spell of this foe. It counts as control on it, so nobody can be kept from casting for good.</summary>
    public bool Cut(TechniquePlan plan, int needs, double meters, Ailing foe, double now, double? foeNow = null) => CutsSpell(plan, needs, meters, now) && foe.Interrupt(_c.Config.Spec.Status, foeNow ?? now);
    /// <summary>The Discipline it takes: the energy of the hottest mote.</summary>
    public static int NeedsFor(Weave w) => w.Core.Max(p => p.Energy);
    public int NeedsFor(CreatureDef caster) => Rules.Discipline.ByTier[caster.Tier];

    // ---- pressure ----------------------------------------------------------------------------------

    /// <summary>A new fight: pressure can be felt once more.</summary>
    public void BeginFight() { _pressed = _clashed = false; }

    /// <summary>Whether Will is now high enough to be felt around. True once in a fight.</summary>
    public bool Presses(double willShare) { if (_pressed || willShare <= Rules.Pressure.FromShare) return false; return _pressed = true; }
    public double PressureMeters => Rank >= Rules.Pressure.FarRank ? Rules.Pressure.MetersFar : Rules.Pressure.Meters;
    /// <summary>What it does to one creature. Only one that is <paramref name="fighting"/> this life feels it: never townspeople, calm animals or companions. One that runs comes back when the time is over, and was neither spared nor beaten.</summary>
    public Pressed On(string tier, int level, double healthShare, double meters, bool fighting) =>
        !fighting || meters > PressureMeters || !Rules.Pressure.Tiers.Contains(tier) || level > life.LifeLevel ? Pressed.Nothing : healthShare < Rules.Pressure.FleeBelowHealth ? Pressed.Flees : Pressed.Hesitates;

    /// <summary>Two pressures meet, once in a fight. True if this one wins, false if the other does, null if neither does.</summary>
    public bool? Clash(WillArts other, double will, double maxWill, double otherWill, double otherMax, double meters)
    {
        var p = Rules.Pressure; if (_clashed || other._clashed || meters > p.Meters || will <= p.FromShare * maxWill || otherWill <= p.FromShare * otherMax || Math.Abs(will - otherWill) < p.ClashLead) return null;
        _clashed = other._clashed = true;
        return will > otherWill;
    }

    // ---- both magic and Will --------------------------------------------------------------------------

    /// <summary>The soul pulls two ways: both are trained, and one of them isn't far enough.</summary>
    public bool Divided
    {
        get
        {
            var h = Rules.Hybrid; int magic = growth.Rank("magic"), will = Rank;
            return !h.NeverDivided.Contains(life.Race.Id) && life.Powers.Race.Divided && Math.Min(magic, will) >= h.DividedFromRank && Math.Min(magic, will) < h.UndividedRank;
        }
    }
    public bool Unison => growth.Works(Rules.Hybrid.UnisonSkill);

    /// <summary>A weave's stability in the hands of someone with so much Will. <paramref name="carried"/>: on a technique, where the soul doesn't pull two ways. <paramref name="steady"/>: the motes that a skill or a focus steadies (<see cref="GeneralPowers.SteadyMotes"/>). It doesn't add to what Unison does.</summary>
    public double StabilityOf(Weave w, double willShare, double more = 0, bool carried = false, int steady = 0)
    {
        var h = Rules.Hybrid; var high = willShare > h.AboveWill; var rules = _c.Magic.Stability;
        if (high && Divided && !carried) more -= h.StabilityLost;
        var held = _c.Magic.Steadies(w, steady);
        if (high && Unison) held = Math.Max(held, (w.MotesAbove(rules.HotAbove) - w.MotesAbove(rules.HotAbove + h.UnisonControl)) * rules.PerHotMote);
        return _c.Magic.StabilityOf(w, more + held);
    }

    /// <summary>The lower of the two ranks.</summary>
    public int RankInBoth => Math.Min(growth.Rank("magic"), Rank);
    /// <summary>Whether techniques can carry spells: with the skill for it, or in Unison.</summary>
    public bool MayCarry => HasBody && (Unison || growth.Works(Rules.Hybrid.CarrySkill));
    /// <summary>What a technique's power and that of the spell on it come to, up to a budget.</summary>
    public double Together(double both, Weave? w, double now) { var h = Rules.Hybrid; return Math.Min(w is not null && UnisonArt(w, now) ? h.ArtMost : h.CarryMost, both * (Unison ? h.UnisonTimes : 1)); }

    /// <summary>A technique with a known weave on it. Null without the skill for it, or if the life doesn't hold the spell. In Unison they are worth half as much again. Only a <see cref="UnisonArt"/> goes above the Mythic budget. The hit leaves one mark and can set off one reaction.</summary>
    public Carried? Carry(TechniquePlan plan, string spell, double now)
    {
        if (!MayCarry || plan.Power <= 0 || !growth.Works(spell) || !life.Skills.ContainsKey(spell) || _c.Skills[spell].Weave is not { } w) return null;
        return new(Together(plan.Power + w.Power, w, now), PriceOf(plan, now), w.Cost, w.Aspects[0]);
    }
    /// <summary>A Unison Art: a weave of three aspects on a technique during a Surge that spent a full meter.</summary>
    public bool UnisonArt(Weave w, double now) => Unison && Surging(now) && !_half && _c.Magic.Mix(w).Mixing == Mixing.Tertiary;
    /// <summary>The share of the Core that a Surge fills in Unison: all of it from a full meter, half from half a meter.</summary>
    public double SurgeFillsCore(bool half) => !Unison ? 0 : half ? 0.5 : 1;
}
