namespace Soulbound.Rules;

/// <summary>
/// One life's general skills at work, together with those of its race. It changes nothing but the record: health, Will and motes are the caller's.
/// Bonuses of general skills add together, but of those that grew from one another only the best counts. What race skills give multiplies with it.
/// </summary>
public sealed partial class GeneralPowers(LifeState life, GrowthRecord growth, RacePowers race)
{
    private readonly ContentSet _c = life.Content;
    internal RacePowers Race => race;
    private int Today => People.DayAt(life, life.WorldMinutes - race.Record.Skipped);

    /// <summary>The skills that work now, by their number.</summary>
    public IReadOnlyList<GeneralSkillDef> Skills
    {
        get
        {
            // Asked many times for each blow. What works changes only with the skills, with what sleeps, and when one has lain idle too long.
            var now = (life.Skills.Version, growth.UsedUp.Count, growth.Asleep.Count, Lent); if (_skills is not null && _seen == now && life.ClockMinutes >= _from && life.ClockMinutes <= _until) return _skills;
            _seen = now; _from = life.ClockMinutes; _until = Lent is { } dish && dish.Until > _from ? Math.BitDecrement(dish.Until) : double.PositiveInfinity;
            foreach (var s in life.Skills.Values) if (_c.GeneralSkills.ById.ContainsKey(s.Id) && s.LastUsedMinute + LifeEngine.DormancyMinutes(life) is var idle && idle >= _from) _until = Math.Min(_until, idle);
            return _skills = Work();
        }
    }
    private IReadOnlyList<GeneralSkillDef>? _skills; private (int, int, int, (string, double)?) _seen; private double _from, _until;
    /// <summary>A skill has just been used, so one that lay idle may work again.</summary>
    internal void Look() => _skills = null;
    private IReadOnlyList<GeneralSkillDef> Work() { var own = GeneralSkills.Awake(life, growth).ToList(); return Lent is { } x && life.ClockMinutes < x.Until && own.All(s => s.Id != x.Skill) ? [.. own, _c.GeneralSkills.ById[x.Skill]] : own; }
    private IEnumerable<T> All<T>(Func<GeneralSkillDef, T?> of) where T : class => Skills.Select(of).OfType<T>();
    /// <summary>What a skill has grown into by now, or itself.</summary>
    private string Grown(string id) => growth.UsedUp.TryGetValue(id, out var used) ? Grown(used.Into) : id;
    private double Sum(Func<GeneralSkillDef, double> of) => Skills.GroupBy(s => Grown(s.Id)).Sum(line => line.Max(of));

    /// <summary>What one use of a skill does. Null if this life doesn't have it, or it isn't one to use. A technique has <see cref="Technique"/> instead.</summary>
    public RaceMove? Move(string id) => Skills.FirstOrDefault(s => s.Id == id) is { } s ? RaceSkills.Plan(_c, s) : null;
    /// <summary>What a technique from the catalog does with this kind of weapon in hand. Null if this life doesn't have it, or it is none.</summary>
    public TechniquePlan? Technique(string id, string family) => Skills.FirstOrDefault(s => s.Id == id) is { } s ? GeneralSkills.Technique(_c, s, family, FavorsAll(family)) : null;
    /// <summary>What a spell from the catalog does and costs. Its price for this life is <see cref="Motes"/>.</summary>
    public SpellPlan? Spell(string id) => Skills.FirstOrDefault(s => s.Id == id) is { } s && GeneralSkills.Spell(_c, s, s.Weave is { } w ? Woven(w, s.Tier) : null, PureMost) is { } plan ? plan with { Stability = Stability(plan.Stability) } : null;
    /// <summary>Whether it holds what a skill needs.</summary>
    public static bool Holds(GeneralSkillDef s, string family, bool shield) => s.Holding switch { null => true, "shield" => shield, var need => need == family };

    // ---- what reaches it --------------------------------------------------------------------------------------

    /// <summary>The most that skills of a playable race and general skills take off one kind of damage together. A general skill that does more alone keeps what it does.</summary>
    private const double MostTogether = 0.3;

    /// <summary>A blow or a spell reaches this body. It is <see cref="RacePowers.Struck"/>, less what its skills resist. A body that an element heals is still healed.</summary>
    /// <param name="tier">The tier of the creature that did it. Null for a player or a hazard.</param>
    /// <param name="also">What another skill leaves of it, which the caller counts itself.</param>
    public RaceHit Struck(double damage, IReadOnlyCollection<string> tags, bool spell, bool physical, string? tier = null, RaceMoment at = default, bool area = false, double also = 1)
    {
        var hit = race.Struck(damage, tags, spell, physical, at, area); var own = race.Eases(spell, physical);
        var left = Math.Max(0, 1 - Sum(s => s.Resists is { } r && r.Tags.Any(tags.Contains) ? 1 - r.Now(tier) : 0)); if (own >= 1) return hit with { Damage = hit.Damage * left };
        return hit with { Damage = hit.Damage / own * Math.Min(left, Math.Max(1 - MostTogether, own * left * also) / also) };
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
    public double Armor => race.Armor * (1 + ArmorMore);
    /// <summary>The same without its race.</summary>
    public double ArmorMore => Sum(s => s.ArmorMore);
    public double ResolveMore => Sum(s => s.WhilePromised ? 0 : s.ResolveMore);
    public double Resolve(RaceMoment at = default) => race.Resolve(at) * (1 + Sum(s => s.WhilePromised && !Honest(s, at) ? 0 : s.ResolveMore));
    /// <summary>Nothing pushes it back.</summary>
    public bool SureFooted => race.Skills.Any(s => s.SureFooted) || Skills.Any(s => s.SureFooted);
    public bool FreeOf(string hazard) => race.FreeOf(hazard) || Skills.Any(s => s.FreeOf.Contains(hazard));

    /// <summary>The same without its race.</summary>
    public bool Shrugs(string hazard) => Skills.Any(s => s.FreeOf.Contains(hazard));

    /// <summary>
    /// What a parry in time sends back of a blow, for the Will it costs. Null without such a skill or without the Will: then it is a plain parry. It is triggered damage, so it builds no Will and sets off nothing.
    /// </summary>
    /// <param name="stoppable">A plain parry can stop this blow, and it isn't the big one that a boss announces.</param>
    /// <param name="levelFactor">The bearer's own.</param>
    public (double Will, double Damage)? Parries(double blow, bool stoppable, string family, double will, double levelFactor) =>
        stoppable && Skills.FirstOrDefault(s => s.Returns) is { } s && GeneralSkills.Technique(_c, s, family, FavorsAll(family)) is { } plan && plan.Will <= will ? (plan.Will, Math.Min(blow, Formulas.Damage(_c.Config.Spec.Combat, s.Power, levelFactor, 0))) : null;

    /// <summary>It would fall now. The seconds for which it keeps the last of its health and nothing hurts it, or null. A skill comes before a race's own, one that works in every fight before one that works once a day, and only one death save fires in a fight.</summary>
    public double? Holds(bool saved)
    {
        if (saved) return null; if (Skills.OrderBy(s => s.Daily).FirstOrDefault(s => s.Holds is not null && !(s.Daily && race.Record.UsedOn.GetValueOrDefault(s.Id, -1) == Today)) is not { } s) return race.Holds(false);
        if (s.Daily) race.Record.UsedOn[s.Id] = Today; return s.Holds!.Seconds;
    }

    // ---- what it does ------------------------------------------------------------------------------------------

    /// <summary>What its skills and its race add to the damage it deals.</summary>
    /// <param name="healthShare">What is left of the foe's health.</param>
    /// <param name="woken">What hits have woken in it and still lasts (<see cref="Wakes"/>).</param>
    /// <param name="cries">What each cry or song that it hears adds, its own too. Only the strongest counts, in a bucket of its own.</param>
    /// <param name="smite">What the spell, the weapon or a title does more to the undead by itself. Of all bonuses against them only the strongest counts.</param>
    /// <param name="blood">It is a spell paid with blood (<see cref="BloodFor"/>).</param>
    /// <param name="own">What the skill itself does more here, such as <see cref="GeneralSkillDef.NearWater"/>.</param>
    /// <param name="allyMeters">How far off its nearest ally is now, as in <see cref="Drive"/>.</param>
    public double Deals(string kind, bool physical, RaceMoment at = default, bool undead = false, double healthShare = 1, IEnumerable<GeneralAfter>? woken = null, IEnumerable<double>? cries = null, double smite = 1, bool blood = false, double own = 0, double allyMeters = 0)
    {
        var body = race.Deals(kind, physical, at); var more = Sum(s => s.Alone is { } a && allyMeters > a.Meters ? a.Deals : 0) + Sum(s => s.Deals is { Against: "wounded" } d && healthShare < d.Below ? d.More : 0) + (woken ?? []).Sum(w => w.Deals) + (at.InTheWild ? Sum(s => s.InTheWild?.Deals ?? 0) : 0) + (blood ? Sum(s => s.BloodPact?.Deals ?? 0) : 0) + Sum(s => s.KeepsWord is { } word && Honest(s, at) ? word.Deals : 0) + own;
        var dead = undead ? new[] { race.Deals(kind, physical, at, undead: true) / body, 1 + Sum(s => s.Deals is { Against: "undead" } d ? d.More : 0), smite }.Max() : 1;
        return body * (1 + more) * (1 + (cries ?? []).DefaultIfEmpty(0).Max()) * dead;
    }

    /// <summary>The aspect that its more against the undead is dealt in, or null.</summary>
    public string? BaneAspect => All(s => s.Deals).FirstOrDefault(d => d.Against == "undead")?.As;

    /// <summary>The critical chance of a blow. 1 for one that is always critical.</summary>
    /// <param name="first">It is the first blow of the fight.</param>
    /// <param name="still">Seconds that its bearer has stood still.</param>
    /// <param name="weakSpot">It hits the spot that Weak Point shows.</param>
    public double CritChance(double anyone, bool ranged, bool first = false, double still = 0, bool weakSpot = false) =>
        ranged && first && Skills.Any(s => s.FirstShotCrits) ? 1 : Math.Min(_c.GeneralSkills.Caps.CriticalChance, anyone + (ranged ? Sum(s => s.Aims is { } a && still >= a.AfterSeconds ? a.Chance : 0) : 0) + (weakSpot ? Sum(s => s.WeakSpots) : 0));

    /// <summary>What a strike out of hiding does, against a plain blow.</summary>
    public double Ambush(double forAnyone) => race.Ambush(Math.Max(forAnyone, Skills.Select(s => s.AmbushTimes).DefaultIfEmpty(0).Max()));
    /// <summary>Whether a strike out of hiding ends this one at once: a weak foe, which is never a person, a boss or somebody who has given up. It is a kill like any other.</summary>
    /// <param name="unaware">It was neither wary nor fighting as the blow began. Whoever sleeps isn't.</param>
    public static bool Ends(GeneralSkillDef s, Foe foe, int level, bool unaware) => unaware && s.Ends is { } e && foe is { Alive: true, GaveUp: false, Person: null } && !foe.Def.IsBoss && e.Tiers.Contains(foe.Def.Tier) && foe.Level <= level;

    /// <summary>How fast it moves. <paramref name="others"/> is what its gear, its birthright and potions make of it. A mount sets its own speed and has nothing to do with this. <paramref name="own"/> is what skills add that aren't in this file.</summary>
    public double Moves(double others = 1, IEnumerable<GeneralAfter>? woken = null, RaceMoment at = default, bool sprints = false, double own = 0) =>
        race.Walks * _c.GeneralSkills.Caps.Moves(others * (1 + own + (woken ?? []).Sum(w => w.Moves) + (at.InTheWild ? Sum(s => s.InTheWild?.Moves ?? 0) : 0) + (sprints ? Sum(s => s.SprintsFaster) : 0) + (AsBeast ? Sum(s => s.Beast?.Moves ?? 0) : 0)));

    /// <summary>How much faster it sprints for its skills alone.</summary>
    public double Sprints => 1 + Sum(s => s.SprintsFaster);

    /// <summary>What blows with a weapon in each hand deal, against what they deal for anyone.</summary>
    public double BothHands(double anyone) => Skills.Any(s => s.BothHands) ? 1 : anyone;
    public double WeightLimit => (race.Body.CarryShare ?? 1) * (1 + Sum(s => s.CarriesMore));
    /// <summary>The same without its race.</summary>
    public double CarriesMore => 1 + Sum(s => s.CarriesMore);
    public double HeavySwings => 1 + Sum(s => s.HeavyFaster);
    /// <summary>How far a ranged weapon carries for it.</summary>
    public double RangedMeters(double anyone) => Math.Max(anyone, Skills.Select(s => s.RangedMeters).DefaultIfEmpty(0).Max());
    public bool Zooms => Skills.Any(s => s.Zooms);
    public double UnarmedIgnoresArmor => Skills.Select(s => s.UnarmedIgnoresArmor).DefaultIfEmpty(0).Max();

    // ---- magic ---------------------------------------------------------------------------------------------------

    /// <summary>How long a spell takes. What a race adds to it comes on top.</summary>
    public double CastSeconds(double anyone, IReadOnlyCollection<string> aspects) => anyone * (1 - Sum(s => s.CastsFaster)) + race.SpellsOf(aspects).Longer;
    /// <summary>Its Control: how many motes of a weave cost no stability one step above the safe energy (<see cref="MagicSet.Steadies"/>). Whoever steadies them all gives <see cref="int.MaxValue"/>.</summary>
    /// <param name="focus">What the focus in its hand steadies. The better one counts, never both.</param>
    public int SteadyMotes(int focus = 0) => Math.Max(focus, Skills.Select(s => s.SteadyMotes).DefaultIfEmpty(0).Max());
    public bool WeavesMoving => Skills.Any(s => s.WeavesMoving);
    /// <summary>What a spell costs it, or other magic. Never under 1, and never under half.</summary>
    /// <param name="aspects">Those in its core, the strongest first.</param>
    /// <param name="last">The strongest aspect of the spell before.</param>
    /// <param name="since">Seconds since that one.</param>
    public double Motes(double cost, IReadOnlyList<string> aspects, string? last = null, double since = 0, RaceMoment at = default)
    {
        if (cost <= 0) return 0; var combo = last is null || aspects.Count == 0 || aspects[0] == last ? 0 : Sum(s => s.Combo is { } x && since <= x.Seconds ? x.Motes : 0);
        return _c.GeneralSkills.Caps.Price(cost, (race.MotesFor(cost, aspects, at) - combo) / cost);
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
    /// <summary>The same for health alone.</summary>
    public double RestsHealth => Rests + Sum(s => s.RestsHealthFaster);

    // ---- senses --------------------------------------------------------------------------------------------------

    /// <summary>Whether it sees the magic that someone or something carries this far off.</summary>
    public bool SeesMagic(double meters) => race.Skills.Concat(Skills).Any(s => s.SeesMagic > 0 && meters <= s.SeesMagic);
    public bool SeesDensity => Skills.Any(s => s.SeesDensity);
    /// <summary>What it sees of somebody or something that is hidden, this far off.</summary>
    /// <param name="tier">That of the skill that hides it. Null: it is hidden without one.</param>
    /// <param name="body">A creature or a person, not a thing.</param>
    /// <param name="moves">It isn't standing still. Whoever sneaks moves.</param>
    public Glimpse Unveils(string? tier, double meters, bool body = true, bool moves = false) =>
        Sees(tier, All(s => s.Unveils).Where(u => meters <= u.Meters && u.Only switch { null => true, "things" => !body, _ => body && moves }).Select(u => u.UpTo));
    private static Glimpse Sees(string? tier, IEnumerable<string> upTo)
    {
        var best = upTo.Select(x => Array.IndexOf(GeneralSkills.Tiers, x)).DefaultIfEmpty(-1).Max();
        return best < 0 ? Glimpse.Nothing : tier is null || Array.IndexOf(GeneralSkills.Tiers, tier) <= best ? Glimpse.Seen : Glimpse.Shimmer;
    }
    /// <summary>What it smells of a trail.</summary>
    /// <param name="category">What the one is that left it.</param>
    /// <param name="ago">Seconds since it passed.</param>
    /// <param name="tier">That of a skill that hides it.</param>
    /// <param name="follows">It is on this trail already. Then it doesn't fade for it.</param>
    public Glimpse Tracks(string category, double ago, string? tier = null, bool follows = false) => Sees(tier, Noses.Where(t => (follows || ago <= t.Seconds) && !t.Never.Contains(category)).Select(t => t.UpTo));
    private IEnumerable<GeneralTracks> Noses => AsBeast ? [.. All(s => s.Tracks), .. All(s => s.Beast).Select(b => _c.GeneralSkills.ById[b.Tracks].Tracks!)] : All(s => s.Tracks);
    public double TrackMeters => Noses.Select(t => t.Meters).DefaultIfEmpty(0).Max();
    public bool SeesThroughIllusions => Skills.Any(s => s.SeesThroughIllusions);
    public bool SeesInDark => Skills.Any(s => s.SeesInDark);
    public bool Appraises => Skills.Any(s => s.Appraises);
    public bool Analyzes(double seconds, double meters) => All(s => s.Analyzes).Any(a => seconds >= a.AfterSeconds && meters <= a.Meters);
    public bool ReadsHearts => Skills.Any(s => s.ReadsHearts);
    public bool SeesWeakSpots => Skills.Any(s => s.WeakSpots > 0);
    /// <summary>How long before a blow of a creature its bearer sees where it lands, more than anyone. With the longer sign of an ambusher the longer one counts.</summary>
    public double BlowsShowSooner(double other = 0) => Math.Max(other, Skills.Select(s => s.BlowsShowSooner).DefaultIfEmpty(0).Max());
    public bool ReadsSpells => Skills.Any(s => s.ReadsSpells);

    // ---- the wild --------------------------------------------------------------------------------------------------

    /// <summary>How long ahead a hazard shows, and how many changes of the weather it knows.</summary>
    public double HazardSign(double anyone) => Math.Max(anyone, Skills.Select(s => s.HazardSignSeconds).DefaultIfEmpty(0).Max());
    public int WeatherAhead => Skills.Select(s => s.WeatherAhead).DefaultIfEmpty(0).Max();
    public bool PreparedFor(string hazard) => Skills.Any(s => s.PreparedFor.Contains(hazard));
    public double HungryAfter => Skills.Select(s => s.HungerLater).DefaultIfEmpty(1).Max();
    /// <summary>How much later a hazard that lingers hurts again. It can still kill.</summary>
    public double LingersLater => Skills.Select(s => s.LingersLater).DefaultIfEmpty(1).Max();
    public double MapMeters => Skills.Select(s => s.MapMeters).DefaultIfEmpty(0).Max();
    /// <summary>The seconds it takes to look for food here, or null: not here, or it has found some today.</summary>
    /// <param name="wild">Under the open sky, away from towns and dungeons, and in peace.</param>
    public double? Forages(bool wild) => wild && Skills.FirstOrDefault(s => s.Forages is not null) is { } s && race.Record.UsedOn.GetValueOrDefault(s.Id, -1) != Today ? s.Forages!.Seconds : null;
    /// <summary>It has looked long enough and found its meal.</summary>
    public void Foraged() { foreach (var s in Skills.Where(s => s.Forages is not null)) race.Record.UsedOn[s.Id] = Today; }

    // ---- people and trade ------------------------------------------------------------------------------------------

    /// <summary>What stalls and repairs cost it, against anyone else with the same standing.</summary>
    public double Buys => 1 - Sum(s => s.BuysCheaper);
    /// <summary>Points on the chance of a manner of asking: a threat, a lie, or any other.</summary>
    public int Persuades(string? kind) => (int)Sum(s => s.Persuades is not { } p ? 0 : kind switch { "threat" => p.Threats, "lie" => p.Lies, _ => p.Requests });
    /// <summary>The chance of a request, its skill for it included. It stays within the same limits.</summary>
    public int Chance(PersonDef p, RequestDef request, MannerDef manner) => People.Chance(life, p, request, manner, Persuades(manner.Kind) + race.RequestsMore);
    /// <summary>After a no it may try once more on the same day, in another manner. Not with a lie or a threat.</summary>
    public bool AsksAgain => Skills.Any(s => s.Persuades?.Again == true);
    /// <summary>How much more a person likes it for the same thing.</summary>
    public double Trust => 1 + Sum(s => s.TrustFaster);

    /// <summary>
    /// The chance in percent to talk this foe out of the fight, or null if it won't listen: one that could surrender, up to Elite, and that nobody has hurt yet. Each foe is asked once, and only one in a fight leaves. It then counts as spared.
    /// </summary>
    /// <param name="since">Seconds since the last one that it talked out of a fight.</param>
    public int? TalksDown(Foe foe, double meters, double since = double.PositiveInfinity)
    {
        if (Talks is not { } t || meters > t.Meters || since < t.WaitSeconds || foe is not { Alive: true, GaveUp: false, Person: null } || foe.Def.IsBoss || !foe.Def.Surrenders || !t.Tiers.Contains(foe.Def.Tier) || foe.Hp < foe.MaxHp) return null;
        var r = _c.People.Rules.Request; return Math.Clamp(r.Start - r.Size[t.Size] + Persuades(null), r.Lowest, r.Highest);
    }

    /// <summary>Whether anybody is frightened just by coming near.</summary>
    public bool Frightful => race.Skills.Any(s => s.Clang is not null) || Skills.Any(s => s.Clang is not null);
    private GeneralTalks? Talks => All(s => s.TalksDown).FirstOrDefault();
    public double TalkSeconds => Talks?.Seconds ?? 0;

    /// <summary>The shout that a place on the bar stands for: a skill for people that frightens, also under the name of what it has grown into.</summary>
    public GeneralSkillDef? Shout(string id) => Skills.FirstOrDefault(s => s is { Kind: "social", Frightens: not null } && Grown(s.Id) == id);

    /// <summary>What a foe suffers as it comes this near for the first time in a fight, from its skills or its race. Two of them don't add up.</summary>
    /// <param name="reached">What <see cref="AreaReach"/> says about it.</param>
    public (string Status, double Seconds)? Dreads(Foe foe, double meters, bool reached) =>
        race.Clang(foe.Def, meters) ?? (Skills.FirstOrDefault(s => s.Clang is { } x && meters <= x.Meters && GeneralSkills.Cows(s, x, foe, life.LifeLevel, reached))?.Clang is { } c ? (c.Status, c.Seconds) : null);

    // ---- leading ---------------------------------------------------------------------------------------------------

    /// <summary>The health of its companions and golems, against theirs without it.</summary>
    public double FollowersHealth => 1 + Sum(s => s.Leads?.Followers ?? 0);
    /// <summary>And their damage. <paramref name="named"/>: to the foe that it told them to attack.</summary>
    public double FollowersDeal(bool named = false) => FollowersHealth + (named ? Sum(s => s.Orders?.Target ?? 0) : 0);
    /// <summary>What other players of its party this near deal more. It is a battle state: whoever hears several, or a cry too, has only the strongest.</summary>
    public double PartyDeals(double meters) => All(s => s.Leads).Where(x => meters <= x.Meters).Select(x => x.Party).DefaultIfEmpty(0).Max();
    /// <summary>How many more squads it can command. The cap for everybody stays.</summary>
    public int Squads => All(s => s.Leads).Select(x => x.Squads).DefaultIfEmpty(0).Max();
    public bool Orders(string kind, double meters) => All(s => s.Orders).Any(o => meters <= o.Meters && o.Kinds.Contains(kind));

    // ---- healing ---------------------------------------------------------------------------------------------------

    /// <summary>What a healing skill gives a body that such things work on, over how long (0: at once), and what it ends. Null if it doesn't have the skill, or it heals nobody.</summary>
    public (double Health, double Seconds, string[] Ends)? Heals(string id, double levelFactor)
    {
        if (Skills.FirstOrDefault(s => s.Id == id) is not { Heals: true } s) return null; var spec = _c.Config.Spec.Healing;
        return (s.Power * spec.PerPower * levelFactor * (s.HealsOver ? spec.OverTimeMore : 1), s.HealsOver ? spec.OverTimeSeconds : 0, s.Cures);
    }

    // ---- crafts ----------------------------------------------------------------------------------------------------

    /// <summary>The tier of its skill in a craft, also when the skill has grown into another. Null without one. It says what quality the work aims for.</summary>
    public string? Craft(string craft) => Skills.Where(s => s.Masters == craft).Select(s => s.Tier).MaxBy(t => Array.IndexOf(GeneralSkills.Tiers, t)) ?? (life.Skills.ContainsKey(craft) ? _c.Skills[craft].Tier : null);
    /// <summary>The rank points of its crafts. What a skill had learned before it grew into another still counts.</summary>
    public int CraftPoints
    {
        get
        {
            bool IsCraft(string id) => (_c.Skills.GetValueOrDefault(id)?.Category ?? _c.GeneralSkills.ById.GetValueOrDefault(id)?.Kind) == "craft";
            return life.Skills.Values.Where(s => IsCraft(s.Id)).Sum(s => s.Level) + growth.UsedUp.Where(x => IsCraft(x.Key)).Sum(x => x.Value.Mastery);
        }
    }

    /// <summary>
    /// Two potions brewed as one, or null if they don't go together: two that are drunk or two that are thrown, never two that fill the same thing, and never one that revives. It takes the ingredients of both, and counts as one potion.
    /// Each has a part of its strength, and the pair the same part of both prices, so it earns nothing extra. What only prepares or ends something stays whole.
    /// </summary>
    public (UseDef One, UseDef Other, double Price)? Mixes(string one, string other)
    {
        var share = Skills.Select(s => s.Mixes).DefaultIfEmpty(0).Max(); if (share <= 0 || _c.Materials.GetValueOrDefault(one) is not { Use: { Potion: true } a } first || _c.Materials.GetValueOrDefault(other) is not { Use: { Potion: true } b } second
            || (first.Plain ?? one) == (second.Plain ?? other) || a.Meters > 0 != b.Meters > 0 || a.Health > 0 && b.Health > 0 || a.Motes > 0 && b.Motes > 0) return null;
        UseDef Part(UseDef u) => u.Days > 0 || u.Ends.Length > 0 ? u : u.Times(share); return (Part(a), Part(b), share * (Outfit.Price(_c, first) + Outfit.Price(_c, second)));
    }

    /// <summary>The skills that a dish of this cook can lend. The cook picks one for each dish.</summary>
    public IEnumerable<string> MealsLend => Skills.Any(s => s.MealsLend) ? GeneralSkills.Awake(life, growth).Where(GeneralSkills.Lends).Select(s => s.Id) : [];
    /// <summary>Whether the dishes this one eats lend them something as well.</summary>
    public bool LendsToTheCook => Skills.Any(s => s.MealsLend);
    /// <summary>What the last dish has lent, and until when on the life's clock. It counts for no deed, no fusion and no form, and never grows.</summary>
    public (string Skill, double Until)? Lent { get; private set; }
    /// <summary>It has eaten a dish. Whatever the one before has lent is gone.</summary>
    public void Eats(string? lends) => Lends(lends, life.ClockMinutes + _c.Config.Spec.Food.LastsDays * _c.Config.Spec.Time.InGameDayRealMinutes);
    /// <summary>The same, until a moment that is already known: after a save, and as the server tells it.</summary>
    public void Lends(string? skill, double until) => Lent = skill is null || until <= life.ClockMinutes || !_c.GeneralSkills.ById.TryGetValue(skill, out var s) || !GeneralSkills.Lends(s) ? null : (skill, until);

    /// <summary>How many shards a bolt in a trap costs, or 0 for whoever can't put one in.</summary>
    public int BoltShards => All(s => s.TrapsCast).FirstOrDefault()?.Shards ?? 0;
    /// <summary>What a trap of this maker does with a bolt in it, besides holding whoever steps on it. Null without the skill, or for a spell that is no bolt it knows.</summary>
    public HitPlan? TrapBolt(string bolt)
    {
        if (All(s => s.TrapsCast).FirstOrDefault() is not { } t || !life.Skills.ContainsKey(bolt) || !new SkillGrowth(life, growth).Works(bolt) || _c.Skills.GetValueOrDefault(bolt) is not { Weave.Shape: "bolt" } s) return null;
        var effects = SkillPlans.EffectsOf(_c, s); return SkillPlans.Of(_c, new SkillDef { Id = s.Id, Tier = s.Tier, Category = "active", Aspect = s.Aspect ?? s.Weave.Aspects[0], Tags = s.Tags, Effects = effects, Power = t.Power - effects.Sum(e => SkillPlans.PriceOf(_c, e, 0)) });
    }

    // ---- the Unique tier -------------------------------------------------------------------------------------------

    /// <summary>A promise is open that it hasn't broken, and it hasn't lied since the day before.</summary>
    private bool Honest(GeneralSkillDef s, RaceMoment at) => at.Promised && Today - race.Record.UsedOn.GetValueOrDefault(s.Id, int.MinValue / 2) > (s.KeepsWord?.SleepsDays ?? 0);
    /// <summary>It has told a lie. Whatever rests on its word sleeps for the rest of the day and the next.</summary>
    public void Lied() { foreach (var s in Skills.Where(s => s.KeepsWord is not null)) race.Record.UsedOn[s.Id] = Today; }

    /// <summary>
    /// The share of its health that a spell of so many motes costs it, or null if the spell doesn't start: without the skill, with too little health, or for a spirit, which pays with itself already. It never stops above <see cref="GeneralBlood.Keeps"/>.
    /// The price in motes is worked out first. The caller turns the skill on and off, and lets nothing that became motes come back as health for <see cref="GeneralBlood.BackSeconds"/>.
    /// </summary>
    public double? BloodFor(double motes, double healthShare) => race.Body.Category != "spirit" && All(s => s.BloodPact).FirstOrDefault() is { } b && healthShare - b.PerMote * motes >= b.Keeps - 1e-9 ? b.PerMote * motes : null;

    /// <summary>It has fallen. Which skill lets it rise again: one of its race comes first, because that one works again on another day.</summary>
    /// <param name="saved">Another death save has fired in this fight.</param>
    public RaceRise? Rise(IReadOnlyCollection<string> lastBlow, bool saved, RaceMoment at = default)
    {
        if (saved) return null; if (race.Rise(lastBlow, false, at) is { } own) return own;
        if (Skills.FirstOrDefault(s => s.Rise is { } r && !r.NotAfter.Any(lastBlow.Contains) && !race.Record.Spent.Contains(s.Id)) is not { } s) return null;
        race.Record.Spent.Add(s.Id); return s.Rise;
    }
    /// <summary>The flames around a body that has risen by its own skill and not by its race's.</summary>
    public GeneralFlames? FlamesOf(RaceRise rise) => Skills.FirstOrDefault(s => s.Rise == rise)?.Flames;

    /// <summary>What foes this near suffer each second, from its race and its skills. Of one status only the stronger counts.</summary>
    public IEnumerable<(string Status, double Power)> Aura(double meters, RaceMoment at = default) =>
        race.Aura(meters, at).Concat(All(s => s.Aura).Where(a => meters <= a.Meters).Select(a => (a.Status, a.Power))).GroupBy(a => a.Item1).Select(g => (g.Key, g.Max(a => a.Item2)));
    /// <summary>What a foe suffers for striking it from this near. It is triggered damage, so it sets off nothing.</summary>
    /// <param name="since">Seconds since this one last suffered it.</param>
    public IEnumerable<RaceClang> Answers(CreatureDef foe, double meters, double since = double.PositiveInfinity) => race.Skills.Concat(Skills).Select(s => s.Answers).OfType<RaceClang>().Where(a => meters <= a.Meters && since >= a.WaitSeconds && a.Tiers.Contains(foe.Tier));

    /// <summary>
    /// What a spell that would hit it does to its caster instead, or null if it goes on. Then the spell does nothing to this body at all.
    /// </summary>
    /// <param name="first">No spell has hit it in this fight yet.</param>
    /// <param name="returned">It has come back from somebody else, or is the big one that a boss announces. Neither turns around.</param>
    public double? Mirrors(double damage, bool first, bool returned, double levelFactor) => first && !returned && Skills.Select(s => s.Mirrors).DefaultIfEmpty(0).Max() is > 0 and var power ? Math.Min(damage, Formulas.Damage(_c.Config.Spec.Combat, power, levelFactor, 0)) : null;

    /// <summary>The level that a skill works at. It opens no growth and gives no rank points.</summary>
    public int LevelOf(string id, int level)
    {
        var more = Skills.Select(s => s.WeaponLevels).DefaultIfEmpty(0).Max(); var general = _c.GeneralSkills.ById.GetValueOrDefault(id); var tags = _c.Skills.GetValueOrDefault(id)?.Tags ?? general?.CatalogTags ?? [];
        return level + (general?.WeaponLevels > 0 || !(tags.Contains("melee") || tags.Contains("ranged") || general?.Technique is not null || _c.Will.Skills.ContainsKey(id)) ? 0 : more);
    }

    /// <summary>How many times its damage a critical hit deals, and how many times its coin a creature leaves. The dice go from 0 to 1. A roll that somebody chooses isn't touched.</summary>
    public double CritTimes(double dice) => All(s => s.Gambles).FirstOrDefault() is { } g && dice < g.Crits ? g.CritTimes : _c.Config.Spec.Critical.Multiplier;
    public double CoinTimes(double dice) => All(s => s.Gambles).FirstOrDefault() is { } g && dice < g.Coins ? g.CoinTimes : 1;
    /// <summary>The chance to find something on a creature.</summary>
    public double Finds(double chance) => Math.Min(1, chance * (1 + Sum(s => s.FindsMore)));
    /// <summary>How many of one material become one of another, or null. Only plain materials for gear, and never at a gain: the new one sells for no more than what went in.</summary>
    public int? Exchanges(MaterialDef from, MaterialDef to) => All(s => s.Exchanges).FirstOrDefault() is { } x && from.Id != to.Id && from.Grade == x.Grade && to.Grade == x.Grade && Crafting.IsMaterial(from) && Crafting.IsMaterial(to) && Outfit.Price(_c, to) <= x.Takes * Outfit.Price(_c, from) ? x.Takes : null;

    /// <summary>What a hit does to a body without substance. Light burns it, and all other magic hurts as always.</summary>
    public static double Wraith(GeneralWraith w, double damage, IReadOnlyCollection<string> tags, bool physical) => physical ? 0 : tags.Contains("light") ? damage * w.Light : damage;

    /// <summary>It wears the body of a beast. The caller sets it when the change is over.</summary>
    public bool AsBeast { get; set; }
    /// <summary>The seconds it takes to become this beast, or null: not in a fight, not one it doesn't know, and never a boss.</summary>
    /// <param name="known">It has befriended or copied one of this kind.</param>
    public double? Becomes(CreatureDef beast, bool known, bool inFight) => !inFight && known && All(s => s.Beast).FirstOrDefault() is { } b && !beast.IsBoss && beast.Family == "beast" && b.Tiers.Contains(beast.Tier) ? b.Seconds : null;

    /// <summary>The skill that it has copied, until the fight is over. One at a time.</summary>
    public string? Copied { get; private set; }
    /// <summary>Whether it can copy a skill that somebody has used in this fight: one to use, up to a tier. Never a birthright, a Soul or Mythic skill, an apex form's, or one that copies.</summary>
    public bool MayCopy(string id) => All(s => s.Mimics).LastOrDefault() is { } m && TierOf(id) is { } tier && Array.IndexOf(GeneralSkills.Tiers, tier) is >= 0 and var at && at <= Array.IndexOf(GeneralSkills.Tiers, m.UpTo) && (
        _c.GeneralSkills.ById.TryGetValue(id, out var g) ? g is { Kind: "active", Waits: null, Mimics: null, Absorbs: null } :
        _c.Skills.TryGetValue(id, out var s) ? s.Category == "active" : _c.RaceSkills.Skills.Find(x => x.Id == id) is { Kind: "active", Waits: null, Changes: null, SoulKeeps: null });
    private string? TierOf(string id) => _c.GeneralSkills.ById.GetValueOrDefault(id)?.Tier ?? _c.Skills.GetValueOrDefault(id)?.Tier ?? (_c.RaceSkills.Skills.Find(x => x.Id == id) is { } r ? _c.RaceSkills.TierOfStage[r.Form is null ? 1 : _c.Races[r.Race].Forms.First(f => f.Id == r.Form).Stage] : null);
    /// <summary>It copies the skill, at its own level and with its own body. What it had copied before is gone.</summary>
    public bool Copies(string id) { if (!MayCopy(id)) return false; Copied = id; return true; }
    public void FightEnds() { Copied = null; _vowed = false; }

    /// <summary>Whether it sees a spirit this far off, in the world or not.</summary>
    public bool SeesSpirits(double meters) => race.SeesSpirits(meters) || Skills.Any(s => meters <= s.SeesSpirits);
    /// <summary>What it feels through walls and rock. Whatever flies doesn't move the ground.</summary>
    public bool Senses(string what, double meters, bool night = false, bool flies = false) => race.Senses(what, meters, night) || !flies && All(s => s.Senses).Any(x => x.What == what && meters <= x.Meters);
    /// <summary>Its companions have every battle state that it has.</summary>
    public bool HelpersShare => race.Skills.Concat(Skills).Any(s => s.HelpersShare);
    /// <summary>The chance to tame a beast. It stays within the same limits.</summary>
    public double Tames(CreatureDef beast, int level) => Math.Clamp(Taming.Chance(life, beast, level) + Sum(s => s.BeastTalk?.Tames ?? 0), _c.Config.Spec.Taming.LeastChance, _c.Config.Spec.Taming.MostChance);
    /// <summary>It asks this one beast what is near. Null if it can't, or has asked it today. No secret, no rare spot and no lair is ever among the answers.</summary>
    /// <param name="who">Names that one beast, not its kind.</param>
    public GeneralBeastTalk? Asks(CreatureDef beast, string who)
    {
        if (beast.Family != "beast" || beast.IsBoss || All(s => s.BeastTalk).FirstOrDefault() is not { } t || race.Record.UsedOn.GetValueOrDefault("beast " + who, -1) == Today) return null;
        foreach (var old in race.Record.UsedOn.Where(x => x.Key.StartsWith("beast ", StringComparison.Ordinal) && x.Value != Today).Select(x => x.Key).ToList()) race.Record.UsedOn.Remove(old);
        race.Record.UsedOn["beast " + who] = Today; return t;
    }

    // ---- the Mythic tier -------------------------------------------------------------------------------------------

    private bool Used(string id) => race.Record.UsedOn.GetValueOrDefault(id, -1) == Today;
    /// <summary>One that has this block and hasn't been used today.</summary>
    private GeneralSkillDef? Ready(Func<GeneralSkillDef, bool> which) => Skills.FirstOrDefault(s => which(s) && !Used(s.Id));

    /// <summary>A hit would kill it now. The seconds in which nothing hurts it after that hit did nothing at all, or null. Ask this before <see cref="Holds"/> and <see cref="Rise"/>: it is the one death save of the fight.</summary>
    public double? Denies(bool saved) => saved ? null : All(s => s.Denies).FirstOrDefault()?.Seconds;

    /// <summary>With its feet on the ground nothing pushes, draws or throws it.</summary>
    public bool Unmoved(bool onGround) => onGround && Skills.Any(s => s.Anchored);
    /// <summary>Whether something staggers it. A parry and a broken guard always do.</summary>
    public bool Staggered(bool onGround, bool parried = false, bool guardBroken = false) => parried || guardBroken || !Unmoved(onGround);

    /// <summary>Whether it can make this foe fight for it: one that is afraid, or has too little health left. Never whom a spirit can't possess.</summary>
    /// <param name="ruled">Those it rules now.</param>
    public bool MayRule(Foe foe, bool afraid, double meters, int ruled) => Skills.FirstOrDefault(s => s.Puppets is not null) is { } s && ruled < s.Puppets!.Count && meters <= s.Meters && SpiritBody.MayTake(foe, s.Puppets.Tiers, s.Puppets.Below, afraid);

    /// <summary>The pack that it has called and that still fights for it: a skill of its race or its own. Companions, golems and bodies that stay until they fall are none.</summary>
    public string? Pack { get; private set; }
    /// <summary>It calls a pack. Only one fights at a time, so this gives the one that leaves, or null.</summary>
    public string? Calls(string id)
    {
        if (race.Skills.Concat(Skills).All(s => s.Id != id || s.Raises is not { Seconds: > 0 })) return null;
        var gone = Pack; Pack = id; return gone == id ? null : gone;
    }
    public void PackLeaves() => Pack = null;

    /// <summary>
    /// How long it has to stand still before it goes to a place far away, or null if it can't: only once a day, in peace, alone, and to a place that the map shows as found. Never into a dungeon, and not with a patrol on its heels.
    /// When it has arrived, <see cref="Arrived"/>. If a blow breaks it off, the day's use stays.
    /// </summary>
    /// <param name="sinceFight">Seconds since its last fight ended.</param>
    public double? Journeys(bool found, bool inFight, double sinceFight, bool hunted, bool dungeon) =>
        found && !inFight && !hunted && !dungeon && Ready(s => s.Journeys is not null)?.Journeys is { } j && sinceFight >= j.PeaceSeconds ? j.StandSeconds : null;
    public void Arrived() { if (Ready(s => s.Journeys is not null) is { } s) race.Record.UsedOn[s.Id] = Today; }

    /// <summary>The seconds it needs beside an ally who fell so long ago, and the health that one comes back with. Null if it can't. When it is done, <see cref="Revived"/>. A blow breaks it off, and the day's use stays.</summary>
    public GeneralRevives? Revives(double fallenSeconds) => Ready(s => s.Revives is not null)?.Revives is { } r && fallenSeconds < r.Within ? r : null;
    public void Revived() { if (Ready(s => s.Revives is not null) is { } s) race.Record.UsedOn[s.Id] = Today; }

    /// <summary>
    /// The seconds that it goes back now, or null if it can't: once a day, not once it has fallen, and not over the threshold of a dungeon or a boss's arena.
    /// The caller gives it back its place, health, motes, Will and what ailed or helped it. Everything else stays as it is: foes, other players, coin, experience, and whatever it has picked up, made, given away or used up.
    /// </summary>
    /// <param name="crossed">It has gone into or out of a dungeon or an arena since then.</param>
    public double? GoesBack(bool fallen, bool crossed)
    {
        if (fallen || crossed || Ready(s => s.GoesBack is not null) is not { } s) return null;
        race.Record.UsedOn[s.Id] = Today; return s.GoesBack!.Seconds;
    }
    /// <summary>For how many days ahead it now knows the weather of the region. 0 if it can't, or has asked today.</summary>
    public double Forecasts(bool inFight) { if (inFight || Ready(s => s.ForecastDays > 0) is not { } s) return 0; race.Record.UsedOn[s.Id] = Today; return s.ForecastDays; }

    /// <summary>How long the moment for a parry or a dodge lasts for it, in a fight.</summary>
    public double Reacts(double seconds) => seconds * (1 + Sum(s => s.ReactsLonger));

    /// <summary>It can do the work of this station anywhere, in peace.</summary>
    public bool Anywhere(string station) => race.Anywhere(station) || Skills.Any(s => s.Stations.Contains(station));
    /// <summary>The minutes that a recipe takes it. Only what no stall sells is ever done at once.</summary>
    public double Minutes(Recipe r) => r.Station == Crafting.Forge && Skills.Any(s => s.ForgesAtOnce.Contains(r.Grade)) ? 0 : r.Minutes;

    /// <summary>The chance that it learns what a fallen creature teaches, and the health that it gets back. Null without the skill for it, or if somebody has used this body already.</summary>
    public (double Chance, double Health)? Absorbs(Foe foe, bool usedUp) => !usedUp && !foe.Alive && Skills.LastOrDefault(s => s.Absorbs is not null)?.Absorbs is { } a ? (a.Of(foe.Def.Tier), a.Health) : null;
    /// <summary>It has learned this from one of the fallen.</summary>
    public void Absorbed(string id) => race.Record.Absorbed.Add(id);
    /// <summary>Whether a skill works for it. One that it learned from the fallen may never fall asleep by itself, however long nobody uses it and whatever its body becomes. What the player put to sleep sleeps.</summary>
    public bool Works(string id) => new SkillGrowth(life, growth).Works(id) || life.Skills.ContainsKey(id) && !growth.Asleep.Contains(id) && race.Record.Absorbed.Contains(id) && All(s => s.Absorbs).Any(a => a.Stays);

    /// <summary>What a copy counts for that stays: the most power of its tier.</summary>
    private double Weight(string id) => _c.Config.Spec.PowerBudgets.ForTier(TierOf(id)!);
    /// <summary>The copies that stay for the rest of its life. They grow from level 1, and never into another skill.</summary>
    public IReadOnlyCollection<string> Kept => All(s => s.Mimics).Any(m => m.Keeps > 0) ? race.Record.Copies : [];
    /// <summary>What it has copied in this fight stays for good, if there is room for it.</summary>
    public bool Keeps()
    {
        if (Copied is not { } id || race.Record.Copies.Contains(id) || race.Record.Copies.Sum(Weight) + Weight(id) > All(s => s.Mimics).Select(m => m.Keeps).DefaultIfEmpty(0).Max()) return false;
        race.Record.Copies.Add(id); return true;
    }
    /// <summary>It lets go of one, to make room. Only in peace.</summary>
    public bool LetsGo(string id, bool inFight) => !inFight && race.Record.Copies.Remove(id);
}
