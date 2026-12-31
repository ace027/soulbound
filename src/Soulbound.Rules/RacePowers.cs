namespace Soulbound.Rules;

/// <summary>What a life has to remember about its race skills. Whoever connects them to the game saves it with the life.</summary>
public sealed class RaceRecord
{
    /// <summary>The day of the world on which a skill that works once a day last did.</summary>
    public Dictionary<string, int> UsedOn { get; } = [];
    /// <summary>Minutes that passed for this body alone, such as a day slept away. Its own clock (<see cref="LifeState.ClockMinutes"/>) runs ahead of the world's by this much, so nothing that comes back by the day is ready any sooner.</summary>
    public double Skipped { get; set; }
    /// <summary>Skills that work once in a life and have.</summary>
    public HashSet<string> Spent { get; } = [];
    /// <summary>The share of health gained from the fallen since the last rest.</summary>
    public double Grown { get; set; }
    /// <summary>Souls kept for the next weaves.</summary>
    public int Souls { get; set; }
    /// <summary>The share of a winding that is left, for a body that runs down.</summary>
    public double Wound { get; set; } = 1;
    /// <summary>Tomes read in this life, and what the hoard is worth: its coin, and materials and gear at the listed price. The hoard ends with the life.</summary>
    public int Tomes { get; set; }
    public double Hoard { get; set; }
    /// <summary>It wears its other body.</summary>
    public bool Shifted { get; set; }
    /// <summary>A dose of venom is stored.</summary>
    public bool Dose { get; set; }
    /// <summary>The object that a skill lets it rise at, such as a phylactery, exists.</summary>
    public HashSet<string> Has { get; } = [];
    /// <summary>Skills learned from the fallen, and copied ones that stay for the rest of the life.</summary>
    public HashSet<string> Absorbed { get; } = [];
    public HashSet<string> Copies { get; } = [];
    /// <summary>Skills that its bearer has switched off, shapes it keeps, and the faction whose gains count for more, with the day of that choice.</summary>
    public HashSet<string> Off { get; } = [];
    public HashSet<string> Shapes { get; } = [];
    public string? Word { get; set; }
    public int WordDay { get; set; }
    /// <summary>What came to the save after the rest: see <see cref="SavedLife"/>.</summary>
    internal void Keep(Keeper k) { k.All(Off); k.All(Shapes); Word = k.It(Word); WordDay = k.It(WordDay); }
}

/// <summary>Where a body is and what happens around it, as far as race skills ask. The caller knows the world.</summary>
/// <param name="AtPost">It stands within reach of the place it guards.</param>
/// <param name="Promised">A promise is open that this life hasn't broken. One made during a fight doesn't count for that fight.</param>
/// <param name="Covered">A foe it turned to stone stands near enough to hide behind.</param>
/// <param name="Rooted">It stands rooted in soil.</param>
/// <param name="InTheWild">It is under the open sky, away from towns and dungeons.</param>
/// <param name="FoeFlies">The foe it strikes is in the air.</param>
/// <param name="InSun">It stands under open sun: no shade, roof, rain or clouds.</param>
public readonly record struct RaceMoment(bool AtPost = false, bool Promised = false, bool Covered = false, bool InSun = false, bool FoeFlies = false, bool Rooted = false, bool InTheWild = false)
{
    /// <summary>It is night, there is only dim light, it stands in a forest, or it is under the ground.</summary>
    public bool Night { get; init; }
    public bool Dim { get; init; }
    public bool Forest { get; init; }
    public bool Underground { get; init; }
    /// <summary>It is in a fight.</summary>
    public bool Fighting { get; init; }
}

/// <summary>What a spell or a blow comes to for this body. One of the two is 0.</summary>
public readonly record struct RaceHit(double Damage, double Heals);

/// <summary>One life's race skills at work. It changes nothing but its record, and the body's clock when days pass for it alone: health, Will and motes are the caller's.</summary>
public sealed partial class RacePowers(LifeState life, RaceRecord record)
{
    private readonly ContentSet _c = life.Content;
    private RaceSkillSet Rules => _c.RaceSkills;
    private int Today => People.DayAt(life, life.WorldMinutes - record.Skipped);
    private RaceBodyDef? _body; private List<RaceSkillDef>? _skills; private int _forms = -1; private bool _shifted, _played;

    public RaceRecord Record => record;
    /// <summary>Skills of other races that the soul keeps in every body: see <see cref="SoulSkills.Kept"/>.</summary>
    public IReadOnlyList<RaceSkillDef> FromTheSoul { get; init; } = [];
    /// <summary>It is the body of a life in the game or the simulator, so only what is connected works.</summary>
    public bool Lived { get; init; }
    public IReadOnlyList<RaceSkillDef> Skills { get { Read(); return _skills!; } }
    public RaceBodyDef Body { get { Read(); return _body!; } }
    private void Read() { if (_forms == life.FormsTaken.Count && _shifted == record.Shifted && _played == life.Played) return; _played = life.Played; _forms = life.FormsTaken.Count; _shifted = record.Shifted; _skills = [.. RaceSkills.Awake(life, _shifted, Lived).Concat(FromTheSoul).DistinctBy(s => s.Id)]; _body = RaceSkills.BodyOf(life, _shifted, Lived); }
    private IEnumerable<T> All<T>(Func<RaceSkillDef, T?> of) where T : class => Skills.Select(of).OfType<T>();
    /// <summary>Bonuses of one kind don't add up, whichever skills they come from: the best of those that work now counts. That is the newest, because a tree's later numbers are higher.</summary>
    private static double Best(IEnumerable<double> of) => of.DefaultIfEmpty(0).Max();

    /// <summary>What one use of a skill does. Null if this life doesn't have it, or it isn't one to use.</summary>
    public RaceMove? Move(string id) => Skills.FirstOrDefault(s => s.Id == id) is { } s ? RaceSkills.Plan(_c, s, life, Lived) : null;

    // ---- what reaches it --------------------------------------------------------------------------------------

    /// <summary>A blow or a spell reaches this body. <paramref name="damage"/> is what anyone else would take of it, armor counted.</summary>
    /// <param name="mostHealed">For a spell of its own on itself: what a healing spell of the same cost would give. A dark spell never gives more.</param>
    /// <param name="foes">A foe did it, and not itself or an ally.</param>
    /// <param name="big">It is the big blow that a boss announces.</param>
    public RaceHit Struck(double damage, IReadOnlyCollection<string> tags, bool spell, bool physical, RaceMoment at = default, bool area = false, double mostHealed = double.PositiveInfinity, bool foes = true, bool big = false)
    {
        if (spell && tags.Where(Body.HealedBy.ContainsKey).Select(t => Body.HealedBy[t]).DefaultIfEmpty(0).Max() is > 0 and var share) return new(0, Math.Min(damage * share, mostHealed));
        foreach (var tag in tags) damage *= Body.DamageTaken.GetValueOrDefault(tag, 1);
        if (life.Element is { } own) foreach (var tag in tags) if (tag == own) damage *= Body.DamageTaken.GetValueOrDefault(RaceElement.Own, 1); else if (tag == Weave.OppositeOf(own)) damage *= Skills.Select(s => s.OppositeTaken).LastOrDefault(x => x is not null) ?? Body.DamageTaken.GetValueOrDefault(RaceElement.Opposite, 1);
        if (physical) damage *= Body.PhysicalTaken ?? 1; if (area) damage *= Body.AreaTaken ?? 1; damage *= 1 - Math.Max(at.AtPost ? Best(All(s => s.Post).Select(p => p.Takes)) : 0, at.Covered ? Best(All(s => s.Cover).Select(c => c.Takes)) : 0);
        return spell && foes ? Spell(damage, big) : new(damage, 0);
    }

    /// <summary>What goes back to whoever struck it. It is triggered damage: it sets off nothing, not even another one of these, and builds no Will.</summary>
    public double Reflects(double damage, double meters, IReadOnlyCollection<string>? by = null, bool triggered = false) => triggered ? 0 : damage * Best(All(s => s.Reflects).Where(r => (r.Meters <= 0 || meters <= r.Meters) && (r.Only is null || by?.Contains(r.Only) == true)).Select(r => r.Share));
    /// <summary>Whether a critical hit counts as one against it, and an ambush as an ambush.</summary>
    public bool CanBeCrit(RaceMoment at = default) => !Skills.Any(s => s.NoCrits && Counts(s, at));
    public bool CanBeSurprised => !Skills.Any(s => s.Unsurprised);
    public double Armor => 1 + Best(Skills.Select(s => s.ArmorMore));
    /// <summary>What a foe suffers as this body first comes near it in a fight.</summary>
    public (string Status, double Seconds)? Clang(CreatureDef foe, double meters) => All(s => s.Clang).FirstOrDefault(x => meters <= x.Meters && x.Tiers.Contains(foe.Tier)) is { } c ? (c.Status, c.Seconds) : null;
    public bool Suffers(string status) => !Body.Immune.Contains(status);
    public bool Steady(RaceMoment at) => at.AtPost && All(s => s.Post).Any(p => p.Steady);
    /// <summary>What any healing by a spell or a skill is worth to it. Potions and bandages have their own rule: see <see cref="HealingSpec.WorksOn"/>.</summary>
    public double HealingTaken => Skills.Aggregate(1.0, (x, s) => x * s.HealingTaken);

    /// <summary>The share of its health that the open sun takes in this time. It never takes the last of it, isn't being in a fight, and stops while the body waits for a revival.</summary>
    public double Sun(double seconds, double healthShare, RaceMoment at = default)
    {
        var more = at.AtPost && All(s => s.Post).Any(p => p.Sun == 0) ? 0 : Body.Sun ?? 1;
        return Math.Clamp((Body.SunPerSecond ?? 0) * more * seconds, 0, Math.Max(0, healthShare - (Body.SunLeaves ?? 0)));
    }
    /// <summary>Whether anything heals by itself here: not while the open sun takes its toll.</summary>
    private bool Withers(RaceMoment at) => at.InSun && Sun(1, 1, at) > 0;
    /// <summary>The share of its health that consecrated ground takes in this time: ground that a light spell or a temple has blessed, and never a leyline shrine. The game has to show it before anyone steps on it.</summary>
    public double Consecrated(double seconds) => (Body.ConsecratedPerSecond ?? 0) * seconds;

    /// <summary>Whether it can undo a hit that has just landed.</summary>
    /// <param name="used">How many it has undone in this fight.</param>
    /// <param name="kills">That hit would have been the last. Then undoing it is a death save, and there is only one in a fight.</param>
    public bool Undoes(int used, bool kills, bool saved) => used < Skills.Sum(s => s.UndoesHits) && !(kills && saved);

    // ---- what it does ------------------------------------------------------------------------------------------

    /// <summary>What its race adds to the damage it deals. Its bonuses don't add up.</summary>
    /// <param name="undead">That one is undead.</param>
    /// <param name="kind">The kind of creature it strikes. For a player, that one soul's own name: a grudge is never held against a race, or against players.</param>
    public double Deals(string kind, bool physical, RaceMoment at = default, bool undead = false)
    {
        var more = Best([.. All(s => s.Deals).Where(d => d.Against == Counters.KillerSet && life.HasMet(Counters.KillerSet, kind)).Select(d => d.More), .. at.FoeFlies ? All(s => s.Deals).Where(d => d.Against == "flying").Select(d => d.More) : [], .. undead ? All(s => s.Deals).Where(d => d.Against == "undead").Select(d => d.More) : [], .. at.AtPost ? All(s => s.Post).Select(p => p.Deals) : [], .. physical ? Skills.Where(s => Counts(s, at)).Select(s => s.BlowsMore) : []]);
        return (1 + more) * (physical ? Body.PhysicalDealt ?? 1 : 1);
    }

    /// <summary>What blow number <paramref name="count"/> of a fight with its own claws leaves, or null.</summary>
    public (string Status, double Seconds)? Blow(int count) => All(s => s.EveryBlow).FirstOrDefault(e => count > 0 && count % e.Every == 0) is { } e ? (e.Status, e.Seconds) : null;

    /// <summary>What a charge is worth after so many meters.</summary>
    public double Charged(double meters) => 1 + All(s => s.Charges).Select(c => Math.Min(c.Most, c.PerMeter * meters)).DefaultIfEmpty(0).Max();
    public bool Unstoppable => Skills.Any(s => s.Unstoppable);
    public bool HeavyStaggers(CreatureDef foe) => Skills.Any(s => s.HeavyStaggers.Contains(foe.Tier));

    // ---- a body that is wound up --------------------------------------------------------------------------------

    /// <summary>Minutes of play that a full winding lasts. Infinite for a body that needs none.</summary>
    public double WindingMinutes
    {
        get
        {
            var itself = Skills.Select(s => s.WindsItself).DefaultIfEmpty(0).Max(); if (Body.WindingDays is not { } days || itself >= 1) return double.PositiveInfinity;
            return days * _c.Config.Spec.Time.InGameDayRealMinutes * Skills.Aggregate(1.0, (x, s) => x * s.WindingTimes) / (1 - itself);
        }
    }
    /// <summary>It runs down while the life is played.</summary>
    public void Runs(double minutes) => record.Wound = double.IsInfinity(WindingMinutes) ? 1 : Math.Max(0, record.Wound - minutes / WindingMinutes);
    public void Wind() => record.Wound = 1;
    public void Blocked() => record.Wound = Math.Min(1, record.Wound + Skills.Sum(s => s.WindsPerBlock));
    /// <summary>How fast it still acts. One that has run down moves and acts slowly, and can't use what it was born with.</summary>
    public double Acts => record.Wound > 0 ? 1 : Body.Unwound ?? 1;
    public double Walks => (Body.Speed ?? 1) * Acts;

    // ---- breath and spells ---------------------------------------------------------------------------------------

    /// <summary>The elements its breath can have now: its own, or any of its race for whoever has mastered them all.</summary>
    public IReadOnlyList<string> BreathElements => Skills.Any(s => s.AnyElement) ? life.Race.Elements : Skills.FirstOrDefault(s => s.Breath) is { } b ? [.. RaceSkills.Plan(_c, b, life, Lived)!.Tags] : [];
    /// <summary>Whether a kill readies a skill again at once.</summary>
    public bool KillReadies(string id) => Skills.FirstOrDefault(s => s.Id == id) is { } s && Skills.Any(b => b.KillReadies && b.Changes == (s.Form ?? s.Race));
    /// <summary>What its race makes of every spell and breath, and the seconds a spell then takes longer. The best of them counts, and only that one's delay.</summary>
    public (double Times, double Longer) Spells => SpellsOf([]);
    /// <summary>The same for a spell or a blow of these aspects.</summary>
    public (double Times, double Longer) SpellsOf(IReadOnlyCollection<string> aspects) => All(s => s.Spells).Where(s => s.Now(record) > 0 && (s.Of is null || aspects.Contains(s.Of == RaceElement.Own ? life.Element! : s.Of))).MaxBy(s => s.Now(record)) is { } best ? (1 + best.Now(record), best.CastsLonger) : (1, 0);
    /// <summary>What every spell deals besides, in an aspect of its own.</summary>
    public (string Aspect, double Share)? SpellsAdd => All(s => s.Spells).LastOrDefault(s => s.Aspect is not null) is { } s ? (s.Aspect!, s.AsShare) : null;
    public double MotesFor(double cost, IReadOnlyCollection<string> aspects, RaceMoment at = default) => Math.Max(Math.Min(1, cost), cost - Math.Max(Best(All(s => s.Cheaper).Where(x => aspects.Contains(x.Aspect)).Select(x => x.Motes)), cost * Best(at, s => s.MotesLess)));
    /// <summary>A hit with one skill stores a dose for another. Whoever has a dose can use that one once.</summary>
    public void Hit(string id) { if (Skills.FirstOrDefault(s => s.Id == id) is { } hit && Skills.Any(s => s.DoseFrom == (hit.Form ?? hit.Race))) record.Dose = true; }
    public bool UsesDose() { var had = record.Dose; record.Dose = false; return had; }
    /// <summary>It has earned a Mythic skill: its rule holds, but for as many conditions as its blood waives. The one about the top affinity always has to hold.</summary>
    public bool Earns(SkillDef mythic) => mythic.Unlock is { } rule && rule.Where(x => !LifeEngine.Holds(life, x, mythic)).ToList() is var missing && missing.Count <= Skills.Sum(s => s.MythicWaives) && missing.TrueForAll(x => x.TopAffinityAny is null);

    /// <summary>What foes this near suffer each second.</summary>
    public IEnumerable<(string Status, double Power)> Aura(double meters, RaceMoment at = default) => Skills.Where(s => s.Aura is { } a && meters <= a.Meters && Counts(s, at)).Select(s => (s.Aura!.Status == RaceElement.Own ? Rules.Spirit.ElementStatus[life.Element!] : s.Aura.Status, s.Aura.Power));
    /// <summary>The share of their health that allies this near get back each second.</summary>
    public double AlliesMend(double meters, bool inFight = false) => Best(All(s => s.AlliesMend).Where(m => meters <= m.Meters).Select(m => inFight ? m.InFight ?? m.PerSecond : m.PerSecond));
    /// <summary>An ally this near would die. The share of health they keep instead, or null. Once per in-game day.</summary>
    /// <param name="saved">Another death save has fired for that ally in this fight.</param>
    public double? Saves(double meters, bool saved = false)
    {
        if (saved) return null; if (Skills.FirstOrDefault(s => s.Saves is { } x && meters <= x.Meters) is not { } s || record.UsedOn.GetValueOrDefault(s.Id, -1) == Today) return null;
        record.UsedOn[s.Id] = Today; return s.Saves!.Health;
    }
    public RaceObjects? Objects => All(s => s.Objects).LastOrDefault();
    public RacePuppets? Puppets => All(s => s.Puppets).LastOrDefault();
    /// <summary>Whether its spores can lead this foe. The caller knows whether they have reached it.</summary>
    public bool MayPuppet(Foe foe, bool asleep) => Puppets is { } p && SpiritBody.MayTake(foe, p.Tiers, p.Below, asleep);
    /// <summary>Whether iron hurts it now, after touching it for so long.</summary>
    public bool IronBurns(double seconds) => Body.IronTaken is > 1 && seconds >= (Body.IronAfterSeconds ?? 0);

    // ---- two bodies ------------------------------------------------------------------------------------------------

    /// <summary>The seconds that changing bodies takes, or null if it can't now. The caller changes <see cref="RaceRecord.Shifted"/> when they are over.</summary>
    public double? Shifts(bool inFight) => inFight ? null : All(s => s.Shifts).LastOrDefault()?.Seconds;
    /// <summary>Whether guards and soldiers strike it on sight from here.</summary>
    /// <param name="toTrade">It is on the way to the trader outside the gate, or back, as somebody who is Hunted may be.</param>
    public bool Hunted(double meters, bool toTrade = false) => !toTrade && Body.HuntedMeters is { } near && meters <= near;
    /// <summary>Whether Wyrm Hunters come for it. They announce themselves and can be escaped, like a bounty patrol.</summary>
    /// <param name="bounty">It has a bounty of its own.</param>
    public bool WyrmHuntersCome(bool peacefulVow, bool bounty) => Body.WyrmHunters == true && (!peacefulVow || bounty);

    // ---- health ----------------------------------------------------------------------------------------------------

    /// <summary>Its health against what any body of its level has.</summary>
    public double Health => 1 + Math.Max(Best(Skills.Select(s => s.HealthMore)), record.Grown);
    public double Resolve(RaceMoment at) => 1 + Best(Skills.Where(s => Counts(s, at)).Select(s => s.ResolveMore));
    /// <summary>The share of its health that comes back by itself in this time.</summary>
    /// <param name="besideMeters">How far the nearest of the fallen lies.</param>
    public double Mends(double seconds, double besideMeters = double.MaxValue, RaceMoment at = default, string? place = null) => Withers(at) ? 0 : seconds * Best(All(at, s => s.Mends).Where(m => (m.BesideMeters <= 0 || besideMeters <= m.BesideMeters) && (m.In is null || m.In == place)).Select(m => at.Fighting ? m.InFight ?? m.PerSecond : m.PerSecond));

    /// <summary>A foe falls beside it.</summary>
    public void Fallen()
    {
        foreach (var g in All(s => s.Grows)) record.Grown = Math.Min(g.Most, record.Grown + g.PerFallen);
        foreach (var s in All(s => s.Stores)) record.Souls = Math.Min(s.Most, record.Souls + 1);
    }
    public void Rested() => record.Grown = 0;
    /// <summary>What the next weave is worth. It spends a soul, if there is one.</summary>
    public double NextWeave() { if (record.Souls <= 0 || All(s => s.Stores).FirstOrDefault() is not { } s) return 1; record.Souls--; return 1 + s.NextWeave; }

    /// <summary>A meal of one of the fallen, which nobody can use again. Null if nothing can be had from it. The share of health is before <see cref="HealingTaken"/>.</summary>
    public (double Seconds, double Health, double Will)? Meal(CreatureDef of, bool inFight)
    {
        if (All(s => s.Feeds).FirstOrDefault() is not { } f || f.NotFrom.Any(t => of.Tags.Contains(t) || of.Family == t)) return null;
        var more = Skills.Aggregate(1.0, (x, s) => x * s.FeedsMore * (inFight ? s.FeedsInFight : 1));
        return (f.Seconds, Math.Min(1, (inFight ? f.InFight : f.Health) * more), All(s => s.Drinks).Sum(d => d.Will));
    }

    /// <summary>The same, of a foe that lies there: nothing from the people of a town. A meal that was broken off used nothing up, so it can be tried again.</summary>
    public (double Seconds, double Health, double Will)? Meal(Foe of, bool inFight) => of.Person is null ? Meal(of.Def, inFight) : null;

    /// <summary>
    /// It has fallen. Which skill lets it rise again, if any does: the one that gives back the most. Each works once per in-game day.
    /// </summary>
    /// <param name="lastBlow">What the blow that felled it was made of.</param>
    /// <param name="saved">Another death save has fired in this fight, or a moment ago outside one. There is only one (Skill Interactions, priorities).</param>
    public RaceRise? Rise(IReadOnlyCollection<string> lastBlow, bool saved, RaceMoment at = default)
    {
        if (saved) return null; var s = Skills.Where(s => s.Rise is { } r && Counts(s, at) && !r.NotAfter.Any(lastBlow.Contains) && (r.At is null || record.Has.Contains(r.At)) && !(r.OncePerLife ? record.Spent.Contains(s.Id) : record.UsedOn.GetValueOrDefault(s.Id, -1) == Today)).MaxBy(s => s.Rise!.Health);
        if (s is null) return null; if (s.Rise!.OncePerLife) record.Spent.Add(s.Id); else record.UsedOn[s.Id] = Today; return s.Rise;
    }

    /// <summary>What a skill that mends the body gives for <see cref="RaceRepairs.Seconds"/> of standing still, or null if it can't be used here.</summary>
    public RaceRepairs? Repair(string ground, bool inFight) => All(s => s.Repairs).Where(r => (r.On is null || r.On == ground) && !(r.OnlyInPeace && inFight)).MaxBy(r => r.Health / (r.Seconds + r.WaitSeconds));
    /// <summary>What potions and bandages are worth to it.</summary>
    public double HealingItems { get { var on = _c.Config.Spec.Healing.WorksOn; return Body.HealingItems ?? (on.TryGetValue(life.Race.Id, out var race) ? race : on.GetValueOrDefault(Body.Category!, 1)); } }

    /// <summary>The share of its health that a spell takes for the motes it lacks, or null if it can't pay that way. It never takes the last of it.</summary>
    public double? PaysWithHealth(double missing, double healthShare) => Skills.Sum(s => s.HealthPerMote) is > 0 and var each && each * missing < healthShare ? each * missing : null;

    /// <summary>It would fall now. The seconds for which it keeps the last of its health instead, or null. The caller asks once a fight, and only if no other death save has fired.</summary>
    public double? Holds(bool saved) => saved ? null : All(s => s.Holds).LastOrDefault()?.Seconds;
    /// <summary>Days pass for this body and for nobody else. Its clock and <see cref="RaceRecord.Skipped"/> move in one step, so nothing that works once a day looks ready in between.</summary>
    public void PassAlone(double days)
    {
        var minutes = days * _c.Config.Spec.Time.InGameDayRealMinutes; LifeEngine.Advance(life, minutes, playing: false); record.Skipped += minutes;
    }

    /// <summary>A sleep that heals it fully, or null if it can't sleep yet. The days of the sleep have passed when this returns (<see cref="PassAlone"/>).</summary>
    public RaceSleeps? Sleep(bool inFight)
    {
        if (inFight || Skills.FirstOrDefault(s => s.Sleeps is not null) is not { } s || record.UsedOn.GetValueOrDefault(s.Id, -1) == Today) return null;
        record.UsedOn[s.Id] = Today; PassAlone(s.Sleeps!.Days); return s.Sleeps;
    }

    /// <summary>What it still takes after shedding its scales, and for how long, as its health falls to this. Null: not now. The caller asks until it has, once a fight.</summary>
    public (double Takes, double Seconds)? Sheds(double healthShare) => All(s => s.Sheds).FirstOrDefault(s => healthShare < s.Below) is { } s ? (1 - s.Takes, s.Seconds) : null;

    /// <summary>Helpers that it can call: what its newest skill for that says.</summary>
    public RaceRaises? Raises => All(s => s.Raises).LastOrDefault();

    // ---- in the air ----------------------------------------------------------------------------------------------------

    public RaceFlight? Flies => Body.Flies;
    /// <summary>Whether a blow with a short weapon can reach it.</summary>
    public bool InReach(double metersUp, double sinceDive = double.MaxValue) => metersUp <= Rules.Air.ReachMeters || sinceDive < Rules.Air.DiveSeconds;
    public double FlightSpeed(bool storm) => Flies is { } f ? f.MetersPerSecond * (storm ? f.InStorm : 1) : 0;
    /// <summary>What an allied body near it takes of a blow.</summary>
    public double AlliesTake(double meters, bool ranged, bool behind, bool breath = false) => 1 - Best(All(s => s.Shelters).Where(x => meters <= x.Meters && (x.Only is null || (x.Only == "breath" ? breath : ranged)) && (!x.Behind || behind)).Select(x => x.Takes));

    // ---- its own claws and teeth ------------------------------------------------------------------------------------------

    /// <summary>What every blow of its own body does besides, the newest of each status only.</summary>
    public IReadOnlyList<HitEffect> BlowAdds => [.. Skills.SelectMany(s => s.BlowAdds).GroupBy(e => e.Status).Select(g => g.Last())];
    public bool BlowsIgnoreArmor => Skills.Any(s => s.BlowsIgnoreArmor);
    /// <summary>What the first blow out of hiding does, at least what it does for anyone.</summary>
    public double Ambush(double forAnyone) => Math.Max(forAnyone, Best(Skills.Select(s => s.AmbushTimes)));
    /// <summary>The share of a blow's damage that heals it.</summary>
    public double Frenzied(double healthShare) => Best(All(s => s.Frenzy).Where(f => healthShare < f.Below).Select(f => f.Drains));
    /// <summary>What a foe suffers for striking it.</summary>
    public (string Status, double Seconds, double Power)? Answers(CreatureDef foe, double meters) => All(s => s.Answers).LastOrDefault(x => meters <= x.Meters && x.Tiers.Contains(foe.Tier)) is { } a ? (a.Status, a.Seconds, a.Power) : null;
    public bool Senses(string what, double meters, bool night) => All(s => s.Senses).Any(x => x.What == what && (x.Meters <= 0 || meters <= x.Meters) && (!x.OnlyAtNight || night));

    // ---- work -----------------------------------------------------------------------------------------------------------

    /// <summary>Whether it can do the work of a station anywhere, in peace.</summary>
    public bool Anywhere(string station) => Skills.Any(s => s.Stations.Contains(station));
    /// <summary>Runes that fit on its own body now: as many as on gear of its hide's quality.</summary>
    public int BodyRunes => Body.BodyRunes == true ? Math.Max(Body.BodyRunesAtLeast ?? 0, _c.Imbuing.Runes.Slots.GetValueOrDefault(_c.Config.Spec.Items.NaturalQualityByStage[life.Stage - 1])) : 0;
    /// <summary>How many of one material it takes to make one of another, or null if it can't be done.</summary>
    public int? Transmute(MaterialDef from, MaterialDef to)
    {
        if (All(s => s.Transmutes).LastOrDefault() is not { } t || from.Id == to.Id || from.Grade != to.Grade || !Crafting.IsMaterial(from) || !Crafting.IsMaterial(to) || t.Not.Contains(from.Kind) || t.Not.Contains(to.Kind)) return null;
        return (int)Math.Ceiling(Outfit.Price(_c, to) * t.Worth / Outfit.Price(_c, from) - 1e-9);
    }

    // ---- among others ------------------------------------------------------------------------------------------------

    /// <summary>Whether it can carry a thing: anything, unless its body holds nothing. Some forms name one kind. Coin and the things of a quest are no items, or it could neither trade nor finish a quest.</summary>
    public bool Carries(string kind) => kind is "coin" or "quest" || Body.NoItems != true || Body.Carries.Contains(kind);
    /// <summary>Creatures it calms, by a skill in use or one that always works. Whoever is hurt isn't calm any more. It covers the bearer and those as near: a raider still goes for buildings and for everyone else.</summary>
    public static bool Calmed(RaceCalm calm, CreatureDef foe, double meters) => meters <= calm.Meters && calm.Tiers.Contains(foe.Tier) && (calm.Tags.Length == 0 || calm.Tags.Any(t => foe.Tags.Contains(t) || foe.Family == t));
    /// <param name="fighting">That one is in a fight with it already. Then no calm comes by itself.</param>
    public bool AtPeaceWith(CreatureDef foe, double meters, bool fighting = false, RaceMoment at = default, int? foeLevel = null) => !fighting && All(at, s => s.Calms).Any(x => x.Always && Calmed(x, foe, meters) && (!x.OnlyWeaker || foeLevel is { } n && n < life.LifeLevel));
    /// <summary>It sees that this one is close to death, or close to breaking.</summary>
    public string? Sees(double healthShare, double meters) => All(s => s.Sees).Where(s => healthShare < s.Below && (s.Meters <= 0 || meters <= s.Meters)).OrderBy(s => s.Below).FirstOrDefault()?.What;
    /// <summary>Whether its race alone keeps it out of towns. What it did itself is with <see cref="Reputation"/>.</summary>
    public bool WelcomeInTowns => Body.Towns == "open";
    public bool Big => Body.Big == true;
    public bool HiddenIn(string place, bool still) => still && Skills.Any(s => s.HiddenIn.Contains(place));
    public bool Speaks => Body.Speaks ?? true;
    public bool FreeOf(string hazard) => Skills.Any(s => s.FreeOf.Contains(hazard));
}
