namespace Soulbound.Rules;

/// <summary>One piece of work is done. Quality is null when it was ruined, and what is left of the materials is in <paramref name="Got"/>.</summary>
public sealed record Finished(Recipe Recipe, string? Quality, Find Got, EncounterSummary Summary);

/// <summary>
/// Gathering, work at a station, repair kits, taking gear apart, and what potions do for a while. <see cref="Crafting"/> knows what can be made and how well.
/// The caller knows where things grow and where stations stand, and stops the work when the player walks away.
/// </summary>
public sealed partial class LiveCombat
{
    private static readonly string[] MaterialGrades = ["common", "fine", "rare", "epic", "legendary"];
    private string? _gathering, _work;
    private double _gatheredAt, _repairedAt;
    private int _workLeft;
    private Gear? _repairing;

    /// <summary>Something was gathered: what came of it, and what was too heavy to take.</summary>
    public event Action<string, Find, Find, EncounterSummary>? Gathered;
    public event Action<Finished>? Made;
    /// <summary>The work has stopped: it is all done, the materials have run out, or a fight has begun.</summary>
    public event Action<Recipe, WorkUse>? WorkStopped;
    /// <summary>A kit has made a piece whole again.</summary>
    public event Action<Gear>? Repaired;

    private static int TierOf(string grade) => Math.Max(0, Array.IndexOf(MaterialGrades, grade)) + 1;

    // ---- gathering -------------------------------------------------------------------

    public string? Gathering => _gathering;
    public double GatheringShare => _gathering is null ? 0 : Math.Clamp(1 - (_gatheredAt - Time) / Spec.Gathering.Seconds, 0, 1);

    /// <summary>Begin to pick or mine what grows here. The caller clears the spot when <see cref="Gathered"/> comes.</summary>
    public ItemUse Gather(string material)
    {
        if (Life.Belongings is null || _c.Materials[material].Gather is null) return ItemUse.NotHere;
        if (!AtPeace || Stuck || Deep || Time < _busyUntil || Dodging) return ItemUse.NotNow;
        if (!Outfit.Fits(Life, Outfit.Weight(_c, _c.Materials[material]))) return ItemUse.TooHeavy;
        LowerGuard(); CurrentSwing = null; _gathering = material; _gatheredAt = _busyUntil = Time + Spec.Gathering.Seconds;
        return ItemUse.Done;
    }
    /// <summary>The player moved away, or a blow came through.</summary>
    public void StopGathering() { StopStealing(); StopForaging(); StopTalking(); if (_gathering is null) return; _gathering = null; _busyUntil = Time; }

    private void AdvanceGathering()
    {
        if (_gathering is not { } id || Time < _gatheredAt || !_c.Materials.ContainsKey(id)) return;
        _gathering = null; if (Mirrors) return;   // what comes of it, the region says
        var s = Spec.Gathering; var m = _c.Materials[id]; var way = m.Gather!; var tier = TierOf(m.Grade);
        if (way == "rock") { var stones = new Find(); stones.Add(id, _rng.Next(s.Rock[0], s.Rock[1] + 1)); Gathered?.Invoke(id, stones, Take(stones), new EncounterSummary()); return; }   // loose stones lie everywhere, so picking them up teaches nothing and hides nothing
        var skill = s.Skills.GetValueOrDefault(way) is { } known && Life.Skills.ContainsKey(known) ? known : null; var find = new Find();
        find.Add(id, skill is not null && _rng.NextDouble() < s.SecondUnitChance ? 2 : 1);
        if (_rng.NextDouble() < (skill is null ? s.ShardChance : s.ShardChanceWithSkill.GetValueOrDefault(way, s.ShardChance))) find.Add("shard", 1);
        if (way == "plant") { Life.Bump(LiveCounters.PlantsPicked); Life.AddDistinct(LiveCounters.Plants, id); } else if (way == "ore") Life.Bump(LiveCounters.OreMined, find.Goods[id]); else if (way == "fish") Life.AddDistinct(LiveCounters.Fish, id);
        LifeEngine.AbsorbMaterial(Life, id, tier, way == "ore"); GiftFinds(m);
        var sum = new EncounterSummary(); Teach(sum, "gather", id, Spec.Affinity.Base["gather"], tier, true, skill); if (way == "fish") Hunted(find); var left = Take(find); CountCrystals(find, left); Gathered?.Invoke(id, find, left, sum);
    }

    /// <summary>One piece of peaceful work: the same event as in the simulator, and practice for the skill it belongs to, weighted as the affinity is.</summary>
    private void Teach(EncounterSummary sum, string action, string what, double weight, int tier, bool well, string? skill)
    {
        var context = Formulas.Context(action, what, Region.Id); var teaches = Formulas.Novelty(Life.ContextsSeen.GetValueOrDefault(context)) >= Dealings.WorkTeaches;
        var ev = LifeEngine.AddEvent(Life, action is "enchant" or "carve" ? [.. All.Bots.ActionTags["craft"], "magic"] : All.Bots.ActionTags[action == "gather" ? "gather" : "craft"], weight, Formulas.WorkRisk(Spec.Affinity.Risk, Region.DangerTier, Life.Stage), context, well ? Spec.Affinity.Outcome.Success : Spec.Affinity.Outcome.Failure, tier);
        if (skill is not null) { if (teaches) LearnsToday(skill); LifeEngine.Practice(Life, skill, ev.Weight); }
        sum.Xp = ev.Xp; sum.LevelsGained = LifeEngine.GainXp(Life, ev.Xp); sum.NewSkills.AddRange(LifeEngine.CheckUnlocks(Life));
    }

    // ---- at a station ------------------------------------------------------------------------

    public Recipe? Work => _work is { } id ? _c.Recipes.GetValueOrDefault(id) : null;
    /// <summary>How many are still to be made, the one in hand included.</summary>
    public int WorkLeft => _work is null ? 0 : _workLeft;
    /// <summary>How much of a piece is done, whether it is being worked on or was left.</summary>
    public double WorkShare(Recipe r) => Life.Begun.GetValueOrDefault(r.Id) / (r.Minutes * 60);
    public bool HasMaterials(Recipe r) => Life.Belongings is { } own && r.Takes.All(t => own.Goods.GetValueOrDefault(t.Id) >= t.Count);

    /// <summary>What keeps this life from that work, station aside.</summary>
    public WorkUse CanMake(Recipe r) => Life.Belongings is null ? WorkUse.NotHere : !Crafting.Knows(Life, r) ? WorkUse.Unknown : Life.Begun.ContainsKey(r.Id) ? WorkUse.Ready : Golems.Makes(r) && !Pack.Golems.RoomFor(r) ? WorkUse.NoRoom : Crafting.TooHard(Life, r) ? WorkUse.TooHard : HasMaterials(r) ? WorkUse.Ready : WorkUse.Lacking;

    /// <summary>Begin to make something, or take up what was left. It goes on by itself, one after the other, until <paramref name="count"/> are made or the materials run out.</summary>
    public WorkUse StartWork(string id, int count = 1)
    {
        if (!AtPeace || Stuck) return WorkUse.NotNow; if (count < 1 || !_c.Recipes.TryGetValue(id, out var r)) return WorkUse.NotHere;
        if (CanMake(r) is not WorkUse.Ready and var why) return why;
        StopGathering(); StopWork(); _work = id; _workLeft = count;
        return WorkUse.Ready;
    }
    /// <summary>One more is made, the region says. This mirror only counts.</summary>
    public void ShowMade() { if (_workLeft > 1) _workLeft--; }
    /// <summary>The player walked away. What is done stays done.</summary>
    public void StopWork() { _work = null; _workLeft = 0; _repairing = null; StopEnchanting(); }

    private void AdvanceWork(double seconds)
    {
        if (_repairing is not null && !AtPeace) _repairing = null;
        if (_repairing is { } g && Time >= _repairedAt)
        {
            _repairing = null; if (Mirrors) return; var own = Life.Belongings!;
            if (own.All.Contains(g) && Crafting.Kit(_c, g) is { } kit && own.Goods.ContainsKey(kit.Id)) { Spend(own, kit.Id, 1); g.Condition = 1; Repaired?.Invoke(g); }
        }
        if (Work is not { } r) return;
        if (Mirrors && (!AtPeace || Helpless || !Life.Begun.ContainsKey(r.Id) && CanMake(r) is not WorkUse.Ready)) return;   // it waits for a word from the region
        if (!AtPeace || Helpless) { StopWork(); WorkStopped?.Invoke(r, WorkUse.NotNow); return; }
        for (var needs = r.Minutes * 60; seconds > 0 || _workLeft <= 0;)
        {
            if (_workLeft <= 0) { StopWork(); WorkStopped?.Invoke(r, WorkUse.Ready); return; }
            if (!Life.Begun.ContainsKey(r.Id))
            {
                if (CanMake(r) is not WorkUse.Ready and var why) { StopWork(); WorkStopped?.Invoke(r, why); return; }
                GoesIn(r); foreach (var (id, count) in r.Takes) Spend(Life.Belongings!, id, count); Life.Begun[r.Id] = 0;
            }
            var step = Math.Min(seconds, needs - Life.Begun[r.Id]); seconds -= step;
            if ((Life.Begun[r.Id] += step) < needs - 1e-9) return;
            if (Mirrors) { Life.Begun[r.Id] = needs - 1e-6; return; }   // nearly done, until the region says what it has become
            Life.Begun.Remove(r.Id); _workLeft--; Finish(r); if (_work is null) return;
        }
    }

    private void Finish(Recipe r)
    {
        var quality = Gifts.Rolls(r, _rng, OneLower(r)); if (quality is null) quality = GiftWorksAgain(r); var got = new Find(); var sum = new EncounterSummary(); var s = Spec.Crafting;
        if (quality is null) foreach (var (id, count) in Gifts.Scrap(r)) got.Add(id, count);
        else if (Golems.Makes(r)) { var made = Pack.Golems.Stands(r.Takes[0].Id, r.Makes == "golem_mount", quality); Life.Bump(LiveCounters.GolemsBuilt); GolemStands?.Invoke(made); }
        else if (r.Gear is { } like) got.Gear.Add(new Gear { Kind = like.Kind, Material = like.Material, Aspect = like.Aspect, Quality = quality, By = Maker.Self });
        else got.Add(Crafting.Variant(_c.Materials[r.Makes], quality), r.Count);
        ComesOut(r, quality is null ? null : got);
        if (got.Gear is [var forged]) ComesWithARune(forged, r);
        // It was made of what the player carried, so it is never too heavy.
        var own = Life.Belongings!; foreach (var (id, count) in got.Goods) own.Goods[id] = own.Goods.GetValueOrDefault(id) + count; own.Bag.AddRange(got.Gear); GiftMakes(r, quality, got.Gear.FirstOrDefault());

        Life.Bump(Counters.Crafts); CountWork(r, quality);
        if (quality is not null)
        {
            if (r.Craft == Crafting.Alchemy) Life.Bump(LiveCounters.PotionsBrewed, r.Count);
            else if (r.Craft == Crafting.Cooking) { Cooks(r.Id, r.Count); Life.AddDistinct(Crafting.Dishes, Crafting.DishKind(r.Takes[0].Id, r.Takes[1].Id)); }
            else if (r.Craft is { } craft and not Crafting.Trapping && !Golems.Makes(r)) Life.Bump(craft switch { Crafting.Smithing => LiveCounters.ItemsForged, Crafting.Tailoring => LiveCounters.GarmentsMade, _ => LiveCounters.WoodenMade });
        }
        var skill = Crafting.Skill(Life, r) is { } its ? Crafting.SkillIn(Life, its) : null; var weight = r.Craft == Crafting.Alchemy ? Spec.Affinity.Base["brew"] : Spec.Affinity.Base["craft"];
        Teach(sum, r.Craft == Crafting.Alchemy ? "brew" : "craft", r.Id, weight * (r.Minutes <= 1 ? s.ShortWork : 1), TierOf(r.Grade), quality is not null, skill);
        Made?.Invoke(new Finished(r, quality, got, sum));
    }

    // ---- gear ------------------------------------------------------------------------------------

    /// <summary>The piece a kit is being used on, and how far along that is.</summary>
    public Gear? Repairing => _repairing;
    /// <summary>How long a repair kit takes this player. A Mender is quick.</summary>
    public double RepairSeconds => Gifts.MendSeconds is > 0 and var quick ? quick : Spec.Crafting.RepairMinutes * 60;
    public double RepairShare => _repairing is null ? 0 : Math.Clamp(1 - (_repairedAt - Time) / RepairSeconds, 0, 1);

    /// <summary>Use a repair kit on a piece, anywhere in peace. The kit is spent when it is done, not before.</summary>
    public ItemUse RepairWithKit(Gear g)
    {
        if (!AtPeace || Stuck) return ItemUse.NotNow; if (Life.Belongings is not { } own || !own.All.Contains(g)) return ItemUse.NotHere;
        if (g.Condition >= 1) return ItemUse.NoNeed; if (Crafting.Kit(_c, g) is not { } kit || !own.Goods.ContainsKey(kit.Id)) return ItemUse.NotForSale;
        StopGathering(); StopWork(); _repairing = g; _repairedAt = Time + RepairSeconds;
        return ItemUse.Done;
    }

    /// <summary>Take a piece from the bag apart, for part of its main materials.</summary>
    public ItemUse Salvage(Gear g)
    {
        if (!AtPeace) return ItemUse.NotNow; if (Life.Belongings is not { } own || !own.Bag.Contains(g)) return ItemUse.NotHere; if (g.Starting) return ItemUse.NotForSale;
        if (_repairing == g) _repairing = null; if (_setting == g) StopEnchanting(); own.Bag.Remove(g); if (Crafting.Salvage(Life, g) is > 0 and var n) { own.Goods[g.Material] = own.Goods.GetValueOrDefault(g.Material) + n; CountSalvage(g.Material, n); }
        return ItemUse.Done;
    }

    // ---- what a potion does for a while --------------------------------------------------------------

    private string? _boost;
    private double _boostUntil, _boostBy;
    /// <summary>The second effect of two potions brewed as one.</summary>
    private string? _also;
    private double _alsoUntil, _alsoBy;
    private readonly Dictionary<Foe, double> _lost = [];

    /// <summary>The potion effect at work: "speed", "armor" or "unseen". Never more than one, unless one potion has two.</summary>
    public string? Boost => Time < _boostUntil ? _boost : null;
    /// <summary>Every potion effect at work, and for how long.</summary>
    public IEnumerable<(string What, double For)> Boosts { get { if (Boost is { } one) yield return (one, _boostUntil - Time); if (_also is { } two && Time < _alsoUntil) yield return (two, _alsoUntil - Time); } }
    public double BoostFor => Math.Max(0, _boostUntil - Time);
    private double BoostOf(string what) => Boost == what ? _boostBy : _also == what && Time < _alsoUntil ? _alsoBy : 0;

    /// <summary>No creature sees the player, until this wears off or the player does harm.</summary>
    public bool Unseen => Boost == "unseen" || _also == "unseen" && Time < _alsoUntil || Vanished;
    /// <summary>Whether a creature still sees the player. One that doesn't neither strikes nor follows, but its fight isn't over.</summary>
    public bool Sees(Foe foe) => !Unseen && !Blinded(foe);
    /// <summary>Smoke hides everybody from it, companions too.</summary>
    public bool Blinded(Foe foe) => _lost.TryGetValue(foe, out var until) && Time < until;
    /// <summary>Somebody else's smoke is around it.</summary>
    public void Blind(Foe foe, double seconds) => _lost[foe] = Math.Max(_lost.GetValueOrDefault(foe), Time + seconds);
    private void DoesHarm() { if (Boost == "unseen") _boostUntil = Time; if (_also == "unseen") _alsoUntil = Math.Min(_alsoUntil, Time); _vanishedUntil = Math.Min(_vanishedUntil, Time); }

    /// <summary>What a potion's effect needs around the player, or nothing.</summary>
    private static bool OnFoes(UseDef use) => use.Boost is "smoke" or "sleep";

    private void Begin(UseDef use, double helps, IReadOnlyList<Foe> near)
    {
        if (use.Boost == "smoke") foreach (var foe in near) { _lost[foe] = Time + use.Lasts; foe.NextAttack = Math.Max(foe.NextAttack, Time + use.Lasts); }
        else if (use.Boost == "sleep") { DoesHarm(); if (near.Count > 0) Inflict(near[0], "sleep", longer: use.Lasts / Status.Effects["sleep"].Seconds); }
        else if (_boost is not null) { _also = use.Boost; _alsoBy = use.Strength * helps; _alsoUntil = Time + Lasts(use.Lasts); }
        else { _boost = use.Boost; _boostBy = use.Strength * helps; _boostUntil = Time + Lasts(use.Lasts); }
    }

    private void AdvanceBoosts(double seconds)
    {
        foreach (var foe in _lost.Where(l => Time >= l.Value || !l.Key.Alive).Select(l => l.Key).ToList()) _lost.Remove(foe);
        // Hiding ends no fight: the time in which no foe sees the player doesn't count as time without a blow.
        if (InFight && _foes.Exists(f => f.Fights) && _foes.TrueForAll(f => !f.Fights || !Sees(f))) { _lastBlow = Math.Max(_lastBlow, _fightStart) + seconds; _slipped = true; }
        if (Life.Meal is { } meal && Life.PlayMinutes >= meal.UntilMinute) { Life.Meal = null; WithinLimits(); }
        foreach (var by in Life.Prepared.Where(p => Life.PlayMinutes >= p.Value).Select(p => p.Key).ToList()) Life.Prepared.Remove(by);
    }
    private void WithinLimits() { var stats = LifeEngine.Derive(Life); Life.Hp = Math.Min(Life.Hp, stats.MaxHp); Life.Motes = Math.Min(Life.Motes, stats.MaxMotes); }
}
