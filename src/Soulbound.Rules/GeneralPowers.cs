namespace Soulbound.Rules;

/// <summary>
/// One life's general skills at work, together with those of its race. It changes nothing but the record: health, Will and motes are the caller's.
/// Bonuses of general skills add together, but of those that grew from one another only the best counts. What race skills give multiplies with it.
/// </summary>
public sealed class GeneralPowers(LifeState life, GrowthRecord growth, RacePowers race)
{
    private readonly ContentSet _c = life.Content;
    private int Today => People.DayAt(life, life.ClockMinutes - race.Record.Skipped);

    /// <summary>The skills that work now, by their number.</summary>
    public IReadOnlyList<GeneralSkillDef> Skills => [.. GeneralSkills.Awake(life, growth)];
    private IEnumerable<T> All<T>(Func<GeneralSkillDef, T?> of) where T : class => Skills.Select(of).OfType<T>();
    /// <summary>What a skill has grown into by now, or itself.</summary>
    private string Grown(string id) => growth.UsedUp.TryGetValue(id, out var used) ? Grown(used.Into) : id;
    private double Sum(Func<GeneralSkillDef, double> of) => Skills.GroupBy(s => Grown(s.Id)).Sum(line => line.Max(of));

    /// <summary>What one use of a skill does. Null if this life doesn't have it, or it isn't one to use. A technique has <see cref="Technique"/> instead.</summary>
    public RaceMove? Move(string id) => Skills.FirstOrDefault(s => s.Id == id) is { } s ? RaceSkills.Plan(_c, s) : null;
    /// <summary>What a technique from the catalog does with this kind of weapon in hand. Null if this life doesn't have it, or it is none.</summary>
    public TechniquePlan? Technique(string id, string family) => Skills.FirstOrDefault(s => s.Id == id) is { } s ? GeneralSkills.Technique(_c, s, family) : null;
    /// <summary>What a spell from the catalog does and costs. Its price for this life is <see cref="Motes"/>.</summary>
    public SpellPlan? Spell(string id) => Skills.FirstOrDefault(s => s.Id == id) is { } s ? GeneralSkills.Spell(_c, s) : null;
    /// <summary>Whether it holds what a skill needs.</summary>
    public static bool Holds(GeneralSkillDef s, string family, bool shield) => s.Holding switch { null => true, "shield" => shield, var need => need == family };

    // ---- what reaches it --------------------------------------------------------------------------------------

    /// <summary>A blow or a spell reaches this body. It is <see cref="RacePowers.Struck"/>, less what its skills resist. A body that an element heals is still healed.</summary>
    /// <param name="tier">The tier of the creature that did it. Null for a player or a hazard.</param>
    public RaceHit Struck(double damage, IReadOnlyCollection<string> tags, bool spell, bool physical, string? tier = null, RaceMoment at = default, bool area = false)
    {
        var hit = race.Struck(damage, tags, spell, physical, at, area);
        return hit with { Damage = hit.Damage * Math.Max(0, 1 - Sum(s => s.Resists is { } r && r.Tags.Any(tags.Contains) ? 1 - r.Now(tier) : 0)) };
    }

    /// <summary>How long a status effect lasts on it, against its full time: the shortest that a skill gives, because two halves would make none. <paramref name="tags"/> are those of the hit that brought it. 0: it never begins.</summary>
    public double Lasts(string status, IReadOnlyCollection<string> tags, string? tier = null) =>
        !race.Suffers(status) || All(s => s.Resists).Any(r => r.Now(tier) <= 0 && r.Tags.Any(tags.Contains)) ? 0 : Skills.SelectMany(s => s.Shortens).Where(x => x.Key == status || tags.Contains(x.Key)).Select(x => x.Value).DefaultIfEmpty(1).Min();

    /// <summary>
    /// The share of its health that a small hit heals instead of hurting, or null for a hit that hurts. Once a second has healed all it may, the next small hit in it does nothing at all.
    /// </summary>
    /// <param name="hit">What the hit would take, its lasting harm included, as a share of the bearer's health.</param>
    /// <param name="healed">What such hits have healed in the last second.</param>
    /// <param name="friendly">It is the bearer's own, an ally's, or the land's.</param>
    public double? HealsFrom(double hit, IReadOnlyCollection<string> tags, double healed, bool friendly) =>
        friendly || All(s => s.SmallHeals).FirstOrDefault(d => tags.Contains(d.Tag) && hit <= d.UpTo) is not { } d ? null : Math.Clamp(d.PerSecond - healed, 0, hit);

    /// <summary>What hits with these tags wake in it, from anyone but itself, its allies and the land. Another one starts the time again.</summary>
    public IEnumerable<GeneralAfter> Wakes(IReadOnlyCollection<string> tags, bool friendly) => friendly ? [] : All(s => s.After).Where(a => tags.Contains(a.Tag));

    /// <summary>Its armor, against what it wears.</summary>
    public double Armor => race.Armor * (1 + Sum(s => s.ArmorMore));
    public double Resolve(RaceMoment at = default) => race.Resolve(at) * (1 + Sum(s => s.ResolveMore));
    /// <summary>Nothing pushes it back.</summary>
    public bool SureFooted => race.Skills.Any(s => s.SureFooted) || Skills.Any(s => s.SureFooted);
    public bool FreeOf(string hazard) => race.FreeOf(hazard) || Skills.Any(s => s.FreeOf.Contains(hazard));

    /// <summary>
    /// What a parry in time sends back of a blow, for the Will it costs. Null without such a skill or without the Will: then it is a plain parry. It is triggered damage, so it builds no Will and sets off nothing.
    /// </summary>
    /// <param name="stoppable">A plain parry can stop this blow, and it isn't the big one that a boss announces.</param>
    /// <param name="levelFactor">The bearer's own.</param>
    public (double Will, double Damage)? Parries(double blow, bool stoppable, string family, double will, double levelFactor) =>
        stoppable && Skills.FirstOrDefault(s => s.Returns) is { } s && GeneralSkills.Technique(_c, s, family) is { } plan && plan.Will <= will ? (plan.Will, Math.Min(blow, Formulas.Damage(_c.Config.Spec.Combat, s.Power, levelFactor, 0))) : null;

    /// <summary>It would fall now. The seconds for which it keeps the last of its health and nothing hurts it, or null. A skill comes before a race's own, and only one death save fires in a fight.</summary>
    public double? Holds(bool saved)
    {
        if (saved) return null; if (Skills.FirstOrDefault(s => s.Holds is not null && !(s.Daily && race.Record.UsedOn.GetValueOrDefault(s.Id, -1) == Today)) is not { } s) return race.Holds(false);
        if (s.Daily) race.Record.UsedOn[s.Id] = Today; return s.Holds!.Seconds;
    }

    // ---- what it does ------------------------------------------------------------------------------------------

    /// <summary>What its skills and its race add to the damage it deals.</summary>
    /// <param name="healthShare">What is left of the foe's health.</param>
    /// <param name="woken">What hits have woken in it and still lasts (<see cref="Wakes"/>).</param>
    /// <param name="cries">What each cry or song that it hears adds, its own too. Only the strongest counts, in a bucket of its own.</param>
    /// <param name="smite">What the spell, the weapon or a title does more to the undead by itself. Of all bonuses against them only the strongest counts.</param>
    public double Deals(string kind, bool physical, RaceMoment at = default, bool undead = false, double healthShare = 1, IEnumerable<GeneralAfter>? woken = null, IEnumerable<double>? cries = null, double smite = 1)
    {
        var body = race.Deals(kind, physical, at); var more = Sum(s => s.Deals is { Against: "wounded" } d && healthShare < d.Below ? d.More : 0) + (woken ?? []).Sum(w => w.Deals);
        var dead = undead ? new[] { race.Deals(kind, physical, at, undead: true) / body, 1 + Sum(s => s.Deals is { Against: "undead" } d ? d.More : 0), smite }.Max() : 1;
        return body * (1 + more) * (1 + (cries ?? []).DefaultIfEmpty(0).Max()) * dead;
    }

    /// <summary>The aspect that its more against the undead is dealt in, or null.</summary>
    public string? BaneAspect => All(s => s.Deals).FirstOrDefault(d => d.Against == "undead")?.As;

    /// <summary>The critical chance of a blow. 1 for one that is always critical.</summary>
    /// <param name="first">It is the first blow of the fight.</param>
    /// <param name="still">Seconds that its bearer has stood still.</param>
    public double CritChance(double anyone, bool ranged, bool first = false, double still = 0) =>
        ranged && first && Skills.Any(s => s.FirstShotCrits) ? 1 : Math.Min(_c.GeneralSkills.Caps.CriticalChance, anyone + (ranged ? Sum(s => s.Aims is { } a && still >= a.AfterSeconds ? a.Chance : 0) : 0));

    /// <summary>What a strike out of hiding does, against a plain blow.</summary>
    public double Ambush(double forAnyone) => race.Ambush(Math.Max(forAnyone, Skills.Select(s => s.AmbushTimes).DefaultIfEmpty(0).Max()));
    /// <summary>Whether a strike out of hiding ends this one at once: a weak foe, which is never a person, a boss or somebody who has given up. It is a kill like any other.</summary>
    /// <param name="unaware">It was neither wary nor fighting as the blow began. Whoever sleeps isn't.</param>
    public static bool Ends(GeneralSkillDef s, Foe foe, int level, bool unaware) => unaware && s.Ends is { } e && foe is { Alive: true, GaveUp: false, Person: null } && !foe.Def.IsBoss && e.Tiers.Contains(foe.Def.Tier) && foe.Level <= level;

    /// <summary>How fast it moves. <paramref name="others"/> is what its gear, its birthright and potions make of it. A mount sets its own speed and has nothing to do with this.</summary>
    public double Moves(double others = 1, IEnumerable<GeneralAfter>? woken = null) => race.Walks * _c.GeneralSkills.Caps.Moves(others * (1 + (woken ?? []).Sum(w => w.Moves)));

    /// <summary>What blows with a weapon in each hand deal, against what they deal for anyone.</summary>
    public double BothHands(double anyone) => Skills.Any(s => s.BothHands) ? 1 : anyone;
    public double WeightLimit => (race.Body.CarryShare ?? 1) * (1 + Sum(s => s.CarriesMore));
    public double HeavySwings => 1 + Sum(s => s.HeavyFaster);
    /// <summary>How far a ranged weapon carries for it.</summary>
    public double RangedMeters(double anyone) => Math.Max(anyone, Skills.Select(s => s.RangedMeters).DefaultIfEmpty(0).Max());
    public bool Zooms => Skills.Any(s => s.Zooms);
    public double UnarmedIgnoresArmor => Skills.Select(s => s.UnarmedIgnoresArmor).DefaultIfEmpty(0).Max();

    // ---- magic ---------------------------------------------------------------------------------------------------

    /// <summary>How long a spell takes. What a race adds to it comes on top.</summary>
    public double CastSeconds(double anyone, IReadOnlyCollection<string> aspects) => anyone * (1 - Sum(s => s.CastsFaster)) + race.SpellsOf(aspects).Longer;
    public bool WeavesMoving => Skills.Any(s => s.WeavesMoving);
    /// <summary>What a spell costs it, or other magic. Never under 1, and never under half.</summary>
    /// <param name="aspects">Those in its core, the strongest first.</param>
    /// <param name="last">The strongest aspect of the spell before.</param>
    /// <param name="since">Seconds since that one.</param>
    public double Motes(double cost, IReadOnlyList<string> aspects, string? last = null, double since = 0)
    {
        if (cost <= 0) return 0; var combo = last is null || aspects.Count == 0 || aspects[0] == last ? 0 : Sum(s => s.Combo is { } x && since <= x.Seconds ? x.Motes : 0);
        return _c.GeneralSkills.Caps.Price(cost, (race.MotesFor(cost, aspects) - combo) / cost);
    }
    /// <summary>A reaction that it has set off with a hit of this power. It deals more, but damage and status effects together stay under a limit.</summary>
    public Reaction Reacts(Reaction what, double hit)
    {
        var harm = what.Damage + what.Statuses.Sum(s => s.Power); if (harm <= 0 || Skills.FirstOrDefault(s => s.Combo is not null)?.Combo is not { } x) return what;
        var held = what.Statuses.Sum(s => _c.Magic.PriceOf(s.Status, s.Seconds)); var times = Math.Max(1, Math.Min(1 + x.Reactions, (x.MostOfHit * hit - held) / harm));
        return what with { Damage = what.Damage * times, Statuses = [.. what.Statuses.Select(s => s with { Power = s.Power * times })] };
    }
    /// <summary>How fast its motes come back, and how many it holds, against a body without these skills.</summary>
    public double Flow => 1 + Sum(s => s.MotesFaster);
    public double Core => 1 + Sum(s => s.CoreMore);
    /// <summary>How much faster resting out of a fight gives back health and motes.</summary>
    public double Rests => 1 + Sum(s => s.RestsFaster);

    // ---- senses --------------------------------------------------------------------------------------------------

    /// <summary>Whether it sees the magic that someone or something carries this far off.</summary>
    public bool SeesMagic(double meters) => race.Skills.Concat(Skills).Any(s => s.SeesMagic > 0 && meters <= s.SeesMagic);
    public bool SeesDensity => Skills.Any(s => s.SeesDensity);
    /// <summary>What it sees of somebody or something that a skill of this tier hides. Null: it is hidden by itself, without a skill.</summary>
    public Glimpse Unveils(string? tier, double meters)
    {
        var best = All(s => s.Unveils).Where(u => meters <= u.Meters).Select(u => Array.IndexOf(GeneralSkills.Tiers, u.UpTo)).DefaultIfEmpty(-1).Max();
        return best < 0 ? Glimpse.Nothing : tier is null || Array.IndexOf(GeneralSkills.Tiers, tier) <= best ? Glimpse.Seen : Glimpse.Shimmer;
    }
    public bool ReadsSpells => Skills.Any(s => s.ReadsSpells);
}
