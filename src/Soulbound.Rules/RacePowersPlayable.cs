namespace Soulbound.Rules;

/// <summary>What stands still gives each second: Will, and health as a share. Motes come so many times as fast.</summary>
public readonly record struct RaceCalmFlow(double Will, double Motes, double Health);

/// <summary>What the six playable races' skills answer to the fight. Like the rest of <see cref="RacePowers"/> it changes nothing but its record: the caller knows distances, seconds and what happened in this fight.</summary>
public sealed partial class RacePowers
{
    /// <summary>Whether a skill works at this moment: it isn't switched off, and what it needs is there.</summary>
    private bool Counts(RaceSkillDef s, RaceMoment at) => (!s.WhilePromised || at.Promised) && (!s.WhileRooted || at.Rooted) && !record.Off.Contains(s.Id) && s.When switch { null => true, "night" => at.Night, "dim" => at.Dim, "forest" => at.Forest, "underground" => at.Underground, _ => record.Shifted };
    private IEnumerable<T> All<T>(RaceMoment at, Func<RaceSkillDef, T?> of) where T : class => Skills.Where(s => Counts(s, at)).Select(of).OfType<T>();
    private double Best(RaceMoment at, Func<RaceSkillDef, double> of) => Best(Skills.Where(s => Counts(s, at)).Select(of));

    /// <summary>Whether a skill can be used here and now, as far as place, time, hands and the day go. Cost and rest are the caller's.</summary>
    /// <param name="family">The kind of weapon in hand, and its family.</param>
    public bool MayUse(string id, bool inFight, RaceMoment at = default, IReadOnlyCollection<string>? held = null) =>
        Skills.FirstOrDefault(s => s.Id == id) is { } s && Counts(s, at) && !(s.OnlyInPeace && inFight) && (s.Holding is null || held?.Contains(s.Holding) == true) && !(s.Daily && record.UsedOn.GetValueOrDefault(s.Id, -1) == Today);
    /// <summary>A skill that works once a day has been used.</summary>
    public void Used(string id) { if (Skills.FirstOrDefault(s => s.Id == id) is { Daily: true }) record.UsedOn[id] = Today; }
    /// <summary>Switches a skill off or on again. Null: it can't be switched.</summary>
    public bool? Switch(string id) { if (Skills.FirstOrDefault(s => s.Id == id) is not { CanBeOff: true }) return null; if (record.Off.Remove(id)) return true; record.Off.Add(id); return false; }
    /// <summary>Whether any skill that works at this moment is like that.</summary>
    private bool Has(Func<RaceSkillDef, bool> what, RaceMoment at = default) => Skills.Any(s => Counts(s, at) && what(s));

    // ---- standing still, and with allies ------------------------------------------------------------------------------

    /// <summary>What standing still gives, or null before it has lasted. The newest counts, in the place of the older one.</summary>
    public RaceCalmFlow? Still(double seconds, bool inFight) => All(s => s.Stillness).LastOrDefault() is { } q && seconds >= q.AfterSeconds ? new(q.WillPerSecond, 1 + (inFight ? q.MotesFaster : Math.Max(q.MotesFaster, q.MotesInPeace)), q.HealthPerSecond) : null;
    /// <summary>Whether blow number <paramref name="count"/> of those aimed at it while it stood still misses.</summary>
    public bool Misses(int count, double still) => All(s => s.MissedStill).Any(m => still >= m.AfterSeconds && count > 0 && count % m.Every == 0);
    /// <summary>Whether an ally this near keeps suffering a status effect.</summary>
    public bool AllySuffers(string status, double meters) => !All(s => s.AlliesFree).Any(a => meters <= a.Meters && a.Statuses.Contains(status));
    /// <summary>The same as <see cref="Suffers(string)"/>, in a fight that may be a duel: one foe, and nobody who helps.</summary>
    public bool Suffers(string status, bool duel) => Suffers(status) && !(duel && Skills.Any(s => s.DuelFree.Contains(status)));
    /// <summary>Whether an ally this near who would die keeps the last of their health instead. Once a fight for each ally, and only if no other death save has fired for them.</summary>
    public bool HoldsAlly(double meters, bool saved) => !saved && Skills.Any(s => s.AlliesHoldMeters > 0 && meters <= s.AlliesHoldMeters);
    public bool AllySteady(double meters) => Skills.Any(s => s.SteadiesMeters > 0 && meters <= s.SteadiesMeters);
    /// <summary>What a stance gives an ally this near: what they take of a blow. A wall of shields works from the front only, and a boss's big blow still does its part.</summary>
    public double BehindStance(string id, double meters, bool fromFront, bool bigBlow = false) => Skills.FirstOrDefault(s => s.Id == id)?.Stance is { } t && meters <= t.Meters && (fromFront || !t.Front) ? Math.Max(1 - t.AlliesTake, bigBlow ? t.BigTakes : 0) : 1;
    /// <summary>What each of those near enough takes of a hit on one of them, and what is left for that one. It never kills those who share: the caller stops at the last of their health.</summary>
    public (double Self, double Each) Shares(double damage, IReadOnlyCollection<double> meters)
    {
        if (All(s => s.SharesHarm).LastOrDefault() is not { } b || meters.Count(m => m <= b.Meters) is not (> 0 and var n)) return (damage, 0);
        return (damage * (1 - b.Share), damage * b.Share / n);
    }
    /// <summary>The Will that an ally gets from it, or 0: too far, or too soon after the last time.</summary>
    public double WillFor(string id, double meters, double since) => Skills.FirstOrDefault(s => s.Id == id)?.GivesWill is { } g && meters <= g.Meters && since >= g.WaitSeconds ? g.Will : 0;
    /// <summary>How long a totem or a transformation of this skill stands, with what later forms made of it.</summary>
    public double Lasts(string id) => Skills.FirstOrDefault(s => s.Id == id) is not { } s ? 0 : Better(s).Any(b => b.UntilFightEnds) ? double.PositiveInfinity : (s.Totem?.Seconds ?? s.Primal?.Seconds ?? s.Wall?.Seconds ?? 0) * Better(s).Aggregate(1.0, (x, b) => x * b.Lengthens);
    private IEnumerable<RaceSkillDef> Better(RaceSkillDef s) => Skills.Where(b => b.Changes == (s.Form ?? s.Race));
    /// <summary>The helper that stands beside each totem of this skill, or null.</summary>
    public RaceRaises? Calls(string id) => Skills.FirstOrDefault(s => s.Id == id) is { } s ? Better(s).Select(b => b.Calls).LastOrDefault(c => c is not null) : null;
    /// <summary>What a totem heals each of so many allies near it, all told, or 0. A mark of its bearer's choice: then it weakens instead.</summary>
    public double TotemHeals(string id, int allies) => allies > 0 && Move(id) is { Skill.Totem.Heals: true } m ? m.Skill.Power / allies : 0;
    /// <summary>What a blessed circle heals each ally in it and burns each foe, over all its time.</summary>
    public (double Heals, double Burns)? Hallows(string id) => Move(id) is { Skill.Hallows: { } h } m ? (m.Skill.Power * Rules.AreaShare * h.Heals, m.Skill.Power * Rules.AreaShare * (1 - h.Heals)) : null;
    /// <summary>What a blessing gives one ally: a shield, and healing over its seconds.</summary>
    public (double Shield, double Heals, double Seconds)? Blesses(string id) => Move(id) is { Skill.Blesses: { } b } m ? (m.Skill.Power * b.Shield, m.Skill.Power * (1 - b.Shield), b.Seconds) : null;
    /// <summary>The share of its health that comes back each second for so many helpers near it.</summary>
    public double MendsBeside(IEnumerable<double> meters) => All(s => s.MendsPerHelper).LastOrDefault() is { } m ? Math.Min(m.Most, m.PerSecond * meters.Count(x => x <= m.Meters)) : 0;
    /// <summary>What a wall it raised gives each second to whoever stands within three meters behind it.</summary>
    public double WallMends(string id) => Skills.FirstOrDefault(s => s.Id == id) is { } s ? Better(s).Select(b => b.WallMends).DefaultIfEmpty(0).Max() : 0;
    /// <summary>
    /// What is left of the worth of these helpers when they are out together: turret, spirits of totems, slimelings and golems of scrap are never worth more than one pair beside the companions. Those that are called for a minute, such as a tide of slimes, stand outside of it.
    /// </summary>
    public double WithinAPair(IReadOnlyCollection<RaceRaises> helpers)
    {
        var counted = helpers.Where(h => !h.Apart).ToList(); return counted.Count == 0 ? 1 : Math.Min(1, Math.Min(Rules.Pair.Power / counted.Sum(h => h.Power), Rules.Pair.Health / counted.Sum(h => h.Health)));
    }

    // ---- in a fight ----------------------------------------------------------------------------------------------------

    /// <summary>What a technique costs so long after a parry. Only the first one after it: the caller forgets the parry then.</summary>
    public double WillAfterParry(double cost, double since) => All(s => s.ParryCheapens).Where(p => since <= p.Seconds).Select(p => cost * (1 - p.Share)).DefaultIfEmpty(cost).Min();
    /// <summary>The motes that two spells cost when they leave together, and how long until that works again. Null: it can't.</summary>
    public (double Motes, double Waits)? CastsTwo(double one, double other) => All(s => s.CastsTwo).LastOrDefault() is { } t ? (Skills.Any(s => s.PaysDearerOnly) ? Math.Max(one, other) : one + other, t.Seconds) : null;
    public bool AimsMoving => Skills.Any(s => s.AimsMoving);
    public double Curves => Best(Skills.Select(s => s.Curves));
    /// <summary>How often its armor counts against a blow of these tags. It multiplies with <see cref="Armor"/>.</summary>
    public double ArmorAgainst(IReadOnlyCollection<string> tags) => All(s => s.ArmorTimes).Where(a => tags.Contains(a.Against)).Select(a => a.Times).DefaultIfEmpty(1).Max();
    /// <summary>What its blows and its steps are worth while its body is changed: blows of its own body, and speed.</summary>
    public (double Blows, double Moves)? Primal => All(s => s.Primal).LastOrDefault() is { } p ? (1 + p.Blows, 1 + p.Moves) : null;
    /// <summary>What it deals to a foe that stands between it and an ally, or between two allies.</summary>
    public double Flanked(bool between) => between ? 1 + Best(Skills.Select(s => s.Flanks)) : 1;
    /// <summary>The share of its health that a kill gives back.</summary>
    public double KillMends(int foeLevel, RaceMoment at = default) => foeLevel < life.LifeLevel - Rules.KillsFromBelow ? 0 : Best(at, s => s.KillMends);
    /// <summary>What is left of a foe's armor after so many touches, and of the worth of its blows after so many that landed.</summary>
    public double ArmorLeft(int touches) => 1 - All(s => s.Corrodes).Select(w => Math.Min(w.Most, w.Per * touches)).DefaultIfEmpty(0).Max();
    public double BlowsLeft(int landed) => 1 - All(s => s.Dulls).Select(w => Math.Min(w.Most, w.Per * landed)).DefaultIfEmpty(0).Max();
    /// <summary>Whether a status effect passes from one of its kills to a foe this near.</summary>
    public bool Spreads(string status, double meters) => All(s => s.Spreads).Any(x => meters <= x.Meters && x.Statuses.Contains(status));
    public RaceLeaves? Leaves => All(s => s.Leaves).LastOrDefault();
    /// <summary>For how long nobody sees it, as its health falls to this. Null: not now. The caller asks until it has, once a fight.</summary>
    public double? VanishesNow(double healthShare) => All(s => s.VanishesBelow).FirstOrDefault(v => healthShare < v.Below)?.Seconds;
    /// <summary>For how long nobody sees it after a kill, so long after the last time.</summary>
    public double? VanishesAfterKill(double since) => All(s => s.VanishesAfterKill).FirstOrDefault(v => since >= v.WaitSeconds)?.Seconds;
    /// <summary>Whether it may take something from somebody's pocket now.</summary>
    /// <param name="dodging">It is dodging past them.</param>
    /// <param name="taken">Something was taken from that one in this fight, whichever way.</param>
    public bool MaySteal(bool dodging, bool taken) => !taken && Skills.Any(s => s.Steals == "fight" || s.Steals == "dodge" && dodging);

    // ---- spells ------------------------------------------------------------------------------------------------------------

    /// <summary>What a foe's spell does to it. Its own and an ally's work as on anyone.</summary>
    /// <param name="big">The big blow that a boss announces.</param>
    private RaceHit Spell(double damage, bool big)
    {
        var heals = Best(Skills.Select(s => s.SpellsHeal)); if (heals > 0) return big ? new(damage / 2, 0) : new(0, damage * heals);
        return new(damage * Skills.Select(s => s.SpellsTaken).DefaultIfEmpty(1).Min(), 0);
    }
    /// <summary>What goes back of a foe's spell that is number <paramref name="count"/> to hit it in this fight: the power for each of so many foes, the one who cast it first. Then it does nothing here. Null: it hits as ever.</summary>
    /// <param name="back">It came back from somebody already.</param>
    public (double Each, int Foes, double Meters)? Mirrors(int count, double power, bool big = false, bool back = false)
    {
        if (big || back || All(s => s.MirrorsSpells).LastOrDefault(m => m.Every > 0) is not { } m || count <= 0 || count % m.Every != 0 || power > m.Power) return null;
        var into = Math.Max(1, Skills.Select(s => s.SplitsInto).DefaultIfEmpty(1).Max()); return (power / into, into, m.Meters);
    }
    /// <summary>The motes that a foe's spell gives it, so long after the last time.</summary>
    public int SpellsFill(double since) => since >= 1 ? Skills.Select(s => s.SpellsFill).DefaultIfEmpty(0).Max() : 0;
    /// <summary>What the skills of a life in the game leave of a blow or of a foe's spell, without what its race takes by nature.</summary>
    public double Eases(bool spell, bool physical) => !Lived ? 1 : (spell ? Skills.Select(s => s.SpellsTaken).DefaultIfEmpty(1).Min() : 1) * (physical ? All(s => s.Body).Select(b => b.PhysicalTaken ?? 1).DefaultIfEmpty(1).Min() : 1);
    public int MotesMore => Skills.Select(s => s.MotesMore).DefaultIfEmpty(0).Max();
    public double Steadier => Best(Skills.Select(s => s.Steadier));

    // ---- being seen, and seeing ----------------------------------------------------------------------------------------------

    public bool LeavesTrail(RaceMoment at = default) => !Has(s => s.NoTrail, at);
    public double LosesSooner => Skills.Select(s => s.LosesSooner).DefaultIfEmpty(1).Min();
    /// <summary>From how far it is noticed, against anyone else.</summary>
    public double Noticed(RaceMoment at) => 1 - Best(at, s => s.NoticedLess);
    public bool Silent => Skills.Any(s => s.Silent);
    public RaceWatches? Watches => All(s => s.Watches).LastOrDefault();
    public bool SeesSpirits(double meters) => Skills.Any(s => meters <= s.SeesSpirits);
    /// <summary>Whether it sees how far along a skill is, in numbers, and conditions that stay hidden from others.</summary>
    public bool ExactHints => Skills.Any(s => s.Hints is not null);
    public bool HiddenHints => Skills.Any(s => s.Hints == "hidden");
    public double AncestorsHint => Skills.Select(s => s.AncestorsHint).DefaultIfEmpty(1).Min();

    // ---- among others ------------------------------------------------------------------------------------------------------------

    public bool Uncharmed => Skills.Any(s => s.Uncharmed);
    public int RequestsMore => Skills.Select(s => s.RequestsMore).DefaultIfEmpty(0).Max();
    /// <summary>It chooses the faction whose gains count for more. False: it can't, or chose too lately.</summary>
    public bool Chooses(string faction)
    {
        if (All(s => s.StandingMore).LastOrDefault() is null || record.Word == faction || ChoosesIn > 0) return false;
        record.Word = faction; record.WordDay = Today; return true;
    }
    /// <summary>In how many days that choice can change. 0: now, or there is none to change.</summary>
    public int ChoosesIn => record.Word is null || All(s => s.StandingMore).LastOrDefault() is not { } w ? 0 : (int)Math.Max(0, Math.Ceiling(w.Days - (Today - record.WordDay)));
    /// <summary>What a gain of standing is worth to it. What it loses stays as it is.</summary>
    public double Standing(string faction, double gain) => gain > 0 && record.Word == faction ? gain * (1 + Best(All(s => s.StandingMore).Select(w => w.Share))) : gain;
    public bool RefusersTrade => Skills.Any(s => s.RefusersTrade);
    /// <summary>How a faction regards it at the start: at least neutral and at most Trusted, for those that honor what it is.</summary>
    public Tier Starts(string faction, Tier otherwise) => Skills.Any(s => s.WelcomedBy.Contains(faction)) ? (Tier)Math.Clamp((int)otherwise, (int)Tier.Wary, (int)Tier.Trusted) : otherwise;
    /// <summary>Whether this creature runs from it instead of only leaving it alone. One that already fights keeps fighting.</summary>
    public bool FleesFrom(CreatureDef foe, int foeLevel, double meters, bool fighting = false, RaceMoment at = default) => !fighting && Skills.Any(s => s.FleesFrom && s.Calms is { } c && Counts(s, at) && Calmed(c, foe, meters) && (!c.OnlyWeaker || foeLevel < life.LifeLevel));

    // ---- shapes and past lives ------------------------------------------------------------------------------------------------------

    /// <summary>What it can do with the shapes of what it has absorbed, all its forms together. Null: nothing.</summary>
    public RaceShapes? Shapes => All(s => s.Shapes).ToList() is { Count: > 0 } all ? new() { Count = all.Max(x => x.Count), Tiers = [.. all.SelectMany(x => x.Tiers).Distinct()], Speak = all.Any(x => x.Speak), InFightSeconds = all.Where(x => x.InFightSeconds > 0).Select(x => x.InFightSeconds).DefaultIfEmpty(0).Min() } : null;
    /// <summary>It keeps the shape of a kind that it has absorbed. False: it may not, or has no place left.</summary>
    public bool KeepsShape(CreatureDef of) { if (Shapes is not { } x || of.IsBoss || !x.Tiers.Contains(of.Tier) || record.Shapes.Contains(of.Id) || record.Shapes.Count >= x.Count) return false; record.Shapes.Add(of.Id); return true; }
    public bool LetsShapeGo(string id) => record.Shapes.Remove(id);
    /// <summary>Whether it can take on a shape it keeps, so long after the last change.</summary>
    public bool MayTake(string shape, bool inFight, double since) => record.Shapes.Contains(shape) && Shapes is { } x && (!inFight || x.InFightSeconds > 0 && since >= x.InFightSeconds);
    public RaceBorrowsPast? BorrowsPast => All(s => s.BorrowsPast).LastOrDefault();

    // ---- work and ways ----------------------------------------------------------------------------------------------------------------

    /// <summary>What it gets out of a thing it takes apart: never more than went in.</summary>
    public int Salvages(int anyone, int wentIn) => Math.Min(Math.Max(anyone, wentIn), anyone + Skills.Select(s => s.SalvagesMore).DefaultIfEmpty(0).Max());
    /// <summary>What gear that it made is worth on it, against the same gear on anyone.</summary>
    public double OwnGear => 1 + Best(All(s => s.OwnGear).Select(g => Math.Min(g.Most, g.PerLevel * life.LifeLevel)));
    public bool ForgesRunes => Skills.Any(s => s.ForgesRunes);
    public bool BuildsGolems(string kind) => Skills.Any(s => s.BuildsGolems.Contains(kind));
    public bool Wades => Skills.Any(s => s.Wades);
    public bool FallsHurt => !Skills.Any(s => s.NoFallHarm);
    public bool Divided => !Skills.Any(s => s.NoDivided);
}
