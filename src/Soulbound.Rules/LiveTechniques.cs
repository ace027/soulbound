using System.Globalization;
using System.Text.RegularExpressions;

namespace Soulbound.Rules;

/// <summary>
/// The melee and defense skills that only the played game has: the deeds that earn them and what they do in a fight. Their numbers are in assumed.liveTechniques, one block for each skill.
/// The rest of <see cref="LiveCombat"/> only calls in here. How to add another one: .claude/skills/add-skill.
/// </summary>
public sealed partial class LiveCombat
{
    private const string Counterblow = "counterblow", SecondWind = "second_wind", Adrenaline = "adrenaline", TacticalRetreat = "tactical_retreat", Backstab = "backstab", UnarmedMastery = "unarmed_mastery", Berserker = "berserker", GustStep = "gust_step", ManaShield = "mana_shield";
    private double _stoppedAt = double.NegativeInfinity, _counterReadyAt = double.NegativeInfinity;
    private double _untouchableUntil = double.NegativeInfinity, _retreatReadyAt = double.NegativeInfinity, _gustReadyAt = double.NegativeInfinity, _shieldUntil;
    private bool _gasping, _windSpent, _low, _rushing;
    private readonly HashSet<string> _bonusUsed = [];

    /// <summary>A passive skill has just done something worth showing.</summary>
    public event Action<string>? SkillStirred;
    /// <summary>A deed was finished outside a fight. These are the skills it earned.</summary>
    public event Action<IReadOnlyList<string>>? EarnedInPeace;

    private double Number(string skill, string name) => _c.Config.Assumed.LiveTechniques.Skills[skill][name];
    private double Number(string skill, string name, double otherwise) => _c.Config.Assumed.LiveTechniques.Skills.GetValueOrDefault(skill)?.GetValueOrDefault(name, otherwise) ?? otherwise;

    /// <summary>The moment for a passive skill has come. True if this life knows it and it isn't dormant. A dormant one wakes, and works the next time.</summary>
    private bool Stirs(string id)
    {
        var awake = LifeEngine.IsActive(Life, id); LifeEngine.Touch(Life, id); if (awake) LearnsToday(id);
        return awake;
    }

    private double HpShare => Life.Hp / LifeEngine.Derive(Life).MaxHp;

    // ---- strikes ---------------------------------------------------------------

    /// <summary>How long a strike takes. Unless its numbers say otherwise, as long as the simulator's one attack.</summary>
    private double StrikeSeconds(string id) => Number(id, "seconds", Assumed.PlayerAttackIntervalSeconds);
    /// <summary>Whether a strike throws its foe off balance. A spell's touch never does.</summary>
    public bool Staggers(string id) => !IsSpell(id) && (FormOf(id) is { } f ? f.Plan.Staggers : Number(id, "staggers", 1) > 0);
    private bool IgnoresArmor(string id) => Number(id, "ignoresArmor", 0) > 0;

    // ---- Counterblow -------------------------------------------------------------

    /// <summary>A guard has just stopped a blade or a body.</summary>
    private void Stopped() => _stoppedAt = Time;
    private bool RightAfterABlock => Time - _stoppedAt <= Number(Counterblow, "windowSeconds");

    /// <summary>The swing that answers a block, or null when the next swing is like any other. It is quick and worth a full attack, and stands outside the chain.</summary>
    private Swing? Counter()
    {
        if (!RightAfterABlock || Time < _counterReadyAt || !Stirs(Counterblow)) return null;
        LowerGuard(); var seconds = Number(Counterblow, "swingSeconds"); _stoppedAt = double.NegativeInfinity; _counterReadyAt = Time + Number(Counterblow, "gapSeconds");
        _busyUntil = _lastSwingEnd = Time + seconds;
        return CurrentSwing = new Swing(0, seconds, 1) { Counter = true, Power = Life.Belongings is null ? Assumed.BasicAttackPower : Weapon.Power / Weapon.Seconds * Assumed.PlayerAttackIntervalSeconds };
    }

    /// <summary>Whether a swing starting now answers a block. Each block is answered once.</summary>
    private bool TakeAnswer() { var answers = RightAfterABlock; _stoppedAt = double.NegativeInfinity; return answers; }

    private void SwingLanded(Swing swing, Foe foe)
    {
        if (swing.Answers) { swing.Answers = false; Life.Bump(LiveCounters.BlocksAnswered); }
        if (swing.Counter) { _provoked.Add(foe); if (swing.Landed.Count == 1) CountUse(Counterblow); }
    }

    // ---- Second Wind -------------------------------------------------------------

    /// <summary>A blow got through, and the player still stands.</summary>
    private void AfterBlow(Foe foe, Stats stats)
    {
        if (Life.Hp < Number(SecondWind, "gaspBelowHp") * stats.MaxHp) _gasping = true;
        GiftAfterBlow(foe, stats);
        // The birthright of the same name is the stronger of the two, and two effects of one name never stack.
        if (_windSpent || Life.Hp >= Number(SecondWind, "belowHp") * stats.MaxHp || Borrowing || Holds(SecondWind) || !Stirs(SecondWind)) return;
        _windSpent = true; Heal(Number(SecondWind, "heal") * stats.MaxHp); CountUse(SecondWind); SkillStirred?.Invoke(SecondWind);
    }

    /// <summary>Back from the brink: a foe's blow left almost nothing, and the player is well again without having fallen.</summary>
    private void CatchBreath()
    {
        if (!_gasping) return;
        if (Fallen) { _gasping = false; return; }
        if (Life.Hp < Number(SecondWind, "wellAboveHp") * LifeEngine.Derive(Life).MaxHp) return;
        _gasping = false; Life.Bump(LiveCounters.Recoveries);
        if (!InFight && LifeEngine.CheckUnlocks(Life) is { Count: > 0 } earned) EarnedInPeace?.Invoke(earned);   // in a fight, skills are earned when it ends
    }

    // ---- Feint -------------------------------------------------------------------

    /// <summary>A foe's own attack found nothing. Spells aren't baited, only blades and bodies.</summary>
    private void Baited(bool melee) { if (melee) Life.Bump(LiveCounters.BlowsBaited); }

    // ---- blows that land -----------------------------------------------------------

    /// <summary>What a blow teaches, and the kill it may have been. Hits, unarmed kills and kills from behind are blows by hand; a kill near death may also be a spell's.</summary>
    private void CountBlow(Foe foe, bool physical, double offFace)
    {
        if (HpShare < Number(Adrenaline, "belowHp") && physical) Life.Bump(LiveCounters.HitsNearDeath);
        if (foe.Alive) return;
        if (HpShare < Number(Berserker, "killBelowHp")) Life.Bump(LiveCounters.KillsNearDeath);
        if (physical && Unarmed) Life.Bump(LiveCounters.UnarmedKills);
        if (physical && Behind(offFace)) Life.Bump(LiveCounters.KillsFromBehind);
    }

    /// <summary>What skills add to a blow by hand. Bonuses from skills add together; everything else multiplies.</summary>
    private double SkillDamage(double skilled = 0)
    {
        var more = skilled; var lost = 1 - HpShare / Number(Berserker, "startsAtHp");
        if (Unarmed && Bonus(UnarmedMastery)) more += Number(UnarmedMastery, "damage");
        if (lost > 0 && Bonus(Berserker)) more += Number(Berserker, "damage") * Math.Min(1, lost);
        return 1 + more;
    }

    /// <summary>Whether a passive that lifts every blow does so now. It counts as used once in a fight.</summary>
    private bool Bonus(string id) { if (!Stirs(id)) return false; if (_bonusUsed.Add(id)) CountUse(id); return true; }

    /// <summary>A body that fights without a weapon. Wraps are no weapon.</summary>
    public bool Unarmed => Outfit.Unarmed(Life);

    // ---- Backstab ------------------------------------------------------------------

    private bool Behind(double offFace) => Math.Abs(offFace) >= 180 - Number(Backstab, "behindDegrees") / 2;
    /// <summary>From behind, a Backstab is always a critical hit.</summary>
    private double CriticalFrom(string id, double offFace) => id == Backstab && Behind(offFace) ? Number(Backstab, "critical") : 1;

    // ---- Adrenaline ----------------------------------------------------------------

    /// <summary>How much faster skills make the player move and swing.</summary>
    private double SkillSpeed => (_rushing ? 1 + Number(Adrenaline, "faster") : 1) + _arts.Speed(Time) - 1;

    /// <summary>The rush begins when health drops low, and lasts until it doesn't.</summary>
    private void FeelAdrenaline()
    {
        var low = !Fallen && HpShare < Number(Adrenaline, "belowHp"); if (low == _low) return;
        _low = low; _rushing = low && Stirs(Adrenaline); if (_rushing) { CountUse(Adrenaline); SkillStirred?.Invoke(Adrenaline); }
    }

    // ---- Tactical Retreat ------------------------------------------------------------

    /// <summary>Nothing reaches the player for a moment after a retreat.</summary>
    public bool Untouchable => Time < _untouchableUntil;
    /// <summary>Whether a skill has to wait before it can be used again.</summary>
    public bool Resting(string id) => id == TacticalRetreat && RetreatReadyIn > 0 || id is GustStep or WindWalker && Time < _gustReadyAt || id == ShadowStep && Time < _stepReadyAt || id == WillPlaces.Surge && SurgeNow().Use == WillUse.Wait || _treatAgainAt.GetValueOrDefault(id) > Time;
    /// <summary>Seconds until the player can retreat again.</summary>
    public double RetreatReadyIn => Math.Max(0, _retreatReadyAt - Time);

    /// <summary>How far a skill carries the player, or 0 if it doesn't. The caller knows the ground.</summary>
    public double LeapMeters(string id) => SkillOf(id) == WindWalker ? Wind.Meters : Number(SkillOf(id), "meters", 0);
    public double LeapSeconds(string id) => Number(id == WindWalker ? GustStep : id, "seconds");
    public double CastSeconds(string id) => Number(id, "seconds");

    /// <summary>Leave the fight's reach at once, even in the middle of a swing. The caller moves the player.</summary>
    private SkillUse Retreat()
    {
        if (Stuck || Rooted || Dodging || Time < _busyUntil && CurrentSwing is null) return SkillUse.Busy;
        if (!InFight) return SkillUse.NoTarget;
        if (RetreatReadyIn > 0) return SkillUse.NotReady;
        if (!CanPay(TacticalRetreat)) return SkillUse.NotEnoughWill; if (OathStopsTechnique(strikes: false)) return SkillUse.Oath;
        LowerGuard(); Pay(TacticalRetreat); CurrentSwing = null; CountUse(TacticalRetreat);
        _busyUntil = Time + Number(TacticalRetreat, "seconds"); _untouchableUntil = Time + Number(TacticalRetreat, "untouchableSeconds"); _retreatReadyAt = Time + Number(TacticalRetreat, "againSeconds");
        return SkillUse.Started;
    }

    /// <summary>A fight that was going badly and is over, with the player alive and a foe still standing. Someone in it must have hurt the player.</summary>
    private void CountEscape() { if (_result.Fled && _result.DamageTaken > 0 && HpShare < Number(TacticalRetreat, "losingBelowHp")) Life.Bump(LiveCounters.LosingFightsEscaped); }

    // ---- Gust Step -------------------------------------------------------------------

    /// <summary>A dash on a gust of wind. It is no dodge: a blow that reaches the player still lands. The caller moves the player.</summary>
    private SkillUse Gust(string id)
    {
        if (Stuck || Rooted || Dodging || Time < _busyUntil) return SkillUse.Busy;
        if (Resting(id) || Aloft && !WorksAloft(id)) return SkillUse.NotReady;
        if (!CanPay(id)) return SkillUse.NotEnoughMotes; if (OathStopsWeave(id)) return SkillUse.Oath;
        LowerGuard(); Pay(id); CurrentSwing = null; if (ComesApart(id)) return SkillUse.CameApart; OathWeaves(id, true); CountUse(id); Dashed(id);
        _busyUntil = Time + LeapSeconds(id); _gustReadyAt = Time + Live.DodgeCooldownSeconds;   // no oftener than a dodge
        return SkillUse.Started;
    }

    // ---- Mana Shield -------------------------------------------------------------------

    public double ShieldSecondsLeft => Math.Max(0, _shieldUntil - Time);
    /// <summary>Motes stopped part of a blow: how much health that saved, and whether the shield held.</summary>
    public event Action<double, bool>? Shielded;

    private SkillUse RaiseShield()
    {
        if (Stuck || Dodging || Time < _busyUntil) return SkillUse.Busy;
        if (!CanPay(ManaShield)) return SkillUse.NotEnoughMotes; if (OathStopsWeave(ManaShield)) return SkillUse.Oath;
        LowerGuard(); Pay(ManaShield); CurrentSwing = null; if (ComesApart(ManaShield)) return SkillUse.CameApart; OathWeaves(ManaShield, true); CountUse(ManaShield);
        if (InFight) SpellWorked(ManaShield); _busyUntil = Time + Number(ManaShield, "seconds"); _shieldUntil = Time + Lasts(Number(ManaShield, "lastsSeconds"));   // again renews it, and never adds up
        return SkillUse.Started;
    }

    /// <summary>What the motes take of a blow, after everything else has lessened it. When they run out the shield breaks, and the rest of the blow lands.</summary>
    private double ShieldTakes(double damage, double maxHp)
    {
        if (ShieldSecondsLeft <= 0) return 0;
        var each = Number(ManaShield, "hpPerMote") * maxHp; var asked = damage * Number(ManaShield, "share"); var holds = asked < Life.Motes * each; var taken = holds ? asked : Life.Motes * each;
        Life.Motes = holds ? Life.Motes - taken / each : 0; if (!holds) _shieldUntil = 0;
        Shielded?.Invoke(taken, holds);
        return taken;
    }
}

/// <summary>What the cards say about these skills.</summary>
public static partial class TechniqueCards
{
    [GeneratedRegex(@"\{(\w+)(%?)\}")] private static partial Regex Named();

    private static double Price(ContentSet c, SkillDef s) => s.Id == "shadow_meld" ? c.Config.Spec.Stealth.MeldMotes : c.GeneralSkills.ById.GetValueOrDefault(s.Id) is { Costs: > 0 and var set } ? set : s.System == "magic" ? Formulas.MoteCost(c.Config.Spec, c.Config.Assumed, s.Power ?? 0) : Math.Ceiling(Formulas.WillCost(c.Config.Spec.Will, s.Power ?? 0));

    /// <summary>What general-skills.json says of a skill that works by itself, by the names that its card uses.</summary>
    private static Dictionary<string, double> Numbers(ContentSet c, GeneralSkillDef s)
    {
        var all = new Dictionary<string, double>
        {
            ["times"] = s.AmbushTimes, ["carries"] = s.CarriesMore, ["swings"] = s.HeavyFaster, ["sprints"] = s.SprintsFaster, ["hunger"] = s.HungerLater - 1, ["armor"] = s.ArmorMore, ["ignores"] = s.UnarmedIgnoresArmor, ["resolve"] = s.ResolveMore,
            ["holds"] = s.Holds?.Seconds ?? 0, ["still"] = s.Aims?.AfterSeconds ?? 0, ["chance"] = s.Aims?.Chance ?? 0, ["below"] = s.Deals?.Below ?? 0, ["more"] = s.Deals?.More ?? 0, ["upTo"] = s.SmallHeals?.UpTo ?? 0, ["perSecond"] = s.SmallHeals?.PerSecond ?? 0,
            ["seconds"] = s.After?.Seconds ?? 0, ["after"] = s.After?.Deals ?? 0, ["faster"] = s.After?.Moves ?? 0, ["less"] = s.Resists is { } r ? 1 - r.Now("calamity") : 0, ["shorter"] = 1 - s.Shortens.Values.DefaultIfEmpty(1).Min(),
            ["points"] = s.WeakSpots * 100, ["turns"] = c.Config.Assumed.Senses.WeakSpotSeconds, ["sooner"] = s.BlowsShowSooner, ["reach"] = s.Unveils?.Meters ?? s.Analyzes?.Meters ?? s.SeesMagic, ["looks"] = s.Analyzes?.AfterSeconds ?? 0, ["wild"] = s.InTheWild?.Deals ?? 0,
            ["trail"] = s.Tracks?.Seconds ?? 0, ["ahead"] = s.Tracks?.Meters ?? 0, ["signs"] = s.HazardSignSeconds, ["changes"] = s.WeatherAhead, ["far"] = s.RangedMeters, ["map"] = s.MapMeters, ["looking"] = s.Forages?.Seconds ?? 0,
            ["cheaper"] = s.BuysCheaper, ["asks"] = s.Persuades?.Requests ?? 0, ["lies"] = s.Persuades?.Lies ?? 0, ["threats"] = s.Persuades?.Threats ?? 0, ["trust"] = s.TrustFaster, ["cows"] = (s.Frightens ?? s.Clang)?.Meters ?? 0, ["runs"] = (s.Frightens ?? s.Clang)?.Seconds ?? 0,
            ["talks"] = s.TalksDown?.Seconds ?? 0, ["hears"] = s.TalksDown?.Meters ?? 0, ["waits"] = s.TalksDown?.WaitSeconds ?? 0,
            ["treats"] = s.Heals ? c.Config.Assumed.People.TreatSeconds : 0, ["hands"] = s.Heals ? s.Meters : 0, ["rests"] = s.RestSeconds, ["keeps"] = s.Mixes, ["bolt"] = s.TrapsCast?.Power ?? 0, ["shards"] = s.TrapsCast?.Shards ?? 0, ["over"] = s.HealsOver ? c.Config.Spec.Healing.OverTimeSeconds : 0,
            ["casts"] = s.CastsFaster, ["steadies"] = s.SteadyMotes, ["motes"] = s.MotesFaster, ["calms"] = s.RestsFaster, ["core"] = s.CoreMore, ["within"] = s.Combo?.Seconds ?? 0, ["saves"] = s.Combo?.Motes ?? 0, ["reactions"] = s.Combo?.Reactions ?? 0,
        };
        return all.Where(n => n.Value > 0).ToDictionary();
    }

    /// <summary>The text of a skill with its numbers filled in: {heal%} is the number "heal" as a percentage, and {price} is what the skill costs. Null if the skill has no numbers here.</summary>
    public static string? Text(ContentSet c, string skill)
    {
        if (!c.Strings.TryGetValue($"skill.{skill}.now", out var text)) return null;
        if (!c.Config.Assumed.LiveTechniques.Skills.TryGetValue(skill, out var numbers)) { if (c.GeneralSkills.ById.GetValueOrDefault(skill) is not { } general || general.Kind == "active" && general.Costs <= 0 && c.Skills.GetValueOrDefault(skill)?.System != "will") return null; numbers = Numbers(c, general); if (general.Kind == "active") foreach (var (name, n) in ByHand(c, general)) numbers[name] = n; }
        if (skill == "shadow_meld") numbers = new(numbers) { ["lasts"] = c.Config.Spec.Stealth.MeldSeconds, ["meters"] = c.Config.Spec.Stealth.LeastMeters };   // the spec's own numbers
        if (skill == "swimming") numbers = new(numbers) { ["faster"] = c.Config.Spec.Moving.Swimming.SkillSpeedBonus };
        if (skill == Theft.Lockpicking) numbers = new(numbers) { ["seconds"] = c.Factions.Rules.Theft.LockSecondsWithSkill, ["without"] = c.Factions.Rules.Theft.LockSeconds };
        return Named().Replace(text, m =>
        {
            var value = m.Groups[1].Value == "price" && !numbers.ContainsKey("price") ? Price(c, c.Skills[skill]) : numbers.TryGetValue(m.Groups[1].Value, out var n) ? n : throw new InvalidDataException($"skill {skill}: its text asks for '{m.Groups[1].Value}', which has no number");
            return (m.Groups[2].Length > 0 ? value * 100 : value).ToString("0.##", CultureInfo.InvariantCulture);
        });
    }
}
