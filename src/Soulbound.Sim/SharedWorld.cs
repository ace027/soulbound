using Soulbound.Rules;

namespace Soulbound.Sim;

/// <summary>Which Phase 2 systems are running. Turning one off gives the "before" side of a paired test.</summary>
public sealed record WorldSwitches(bool Economy = true, bool Pvp = true, bool Karma = true, bool Vow = true, bool Gear = true, bool People = true, bool Companions = true, bool HazardKinds = true, bool Bounties = true)
{
    public static readonly string[] Names = ["economy", "pvp", "karma", "vow", "gear", "people", "companions", "hazard-kinds", "bounties"];
    public static WorldSwitches Without(IEnumerable<string> off)
    {
        var set = off.ToHashSet();
        if (set.FirstOrDefault(n => !Names.Contains(n)) is { } bad) throw new ArgumentException($"unknown system '{bad}'");
        return new WorldSwitches(!set.Contains("economy"), !set.Contains("pvp"), !set.Contains("karma"), !set.Contains("vow"), !set.Contains("gear"), !set.Contains("people"), !set.Contains("companions"), !set.Contains("hazard-kinds"), !set.Contains("bounties"));
    }
}

/// <summary>What the shared world keeps for one bot.</summary>
public sealed class WorldState
{
    /// <summary>A second random stream, so that switching a world system on never changes what the bot's own stream rolls.</summary>
    public Random Rng { get; set; } = new(0);
    public Wallet Wallet { get; set; } = new();
    /// <summary>What this life has finished, and in which region.</summary>
    public (LifeState? Life, HashSet<string> Done) QuestsDone { get; set; } = (null, []);
    /// <summary>The week of this life, and how many bounties each land has paid it in that week. A boss is counted for the whole life.</summary>
    public (LifeState? Life, int Week, Dictionary<string, int> Paid, HashSet<string> Bosses) Hunts { get; set; } = (null, 0, [], []);
    /// <summary>The last day this life saved a town.</summary>
    public (LifeState? Life, int Day) Defended { get; set; }
    public int Lessons { get; set; }
    /// <summary>What came of befriending and taming, over the whole run.</summary>
    public Dictionary<string, double> Beasts { get; } = [];
    /// <summary>The life last counted as having had a companion.</summary>
    public LifeState? HadCompanion { get; set; }
    public double FightSeconds { get; set; }
    /// <summary>A stream of its own, so that naming the hazards changes no other roll.</summary>
    public Random HazardRng { get; set; } = new(0);
    /// <summary>How often each kind of hazard struck, and how often a skill made it milder.</summary>
    public Dictionary<string, double> Hazards { get; } = [];
    public bool Online { get; set; }
    public string? ListedIn { get; set; }
    public double DownUntil { get; set; } = -1;
    public bool Stalking { get; set; }
    public bool VowTaken { get; set; }
    public double[] CoinEarnedByStage { get; } = new double[8];
    public double[] PlayMinutesByStage { get; } = new double[8];
    /// <summary>Where the coin of each stage came from, where its time went, and which tiers it beat, over the whole run.</summary>
    public Dictionary<string, double[]> CoinSources { get; } = [];
    public Dictionary<string, double[]> MinutesByAction { get; } = [];
    public Dictionary<string, double[]> KillsByTier { get; } = [];
    public Dictionary<string, double[]> FightsByTier { get; } = [];
    public Dictionary<string, double[]> FightMinutesByTier { get; } = [];
    public static void Add(Dictionary<string, double[]> to, string what, int stage, double amount)
    {
        if (!to.TryGetValue(what, out var row)) to[what] = row = new double[8];
        row[stage] += amount;
    }
    public GearState Gear { get; set; } = new();
    /// <summary>Coin made from things found, over the whole run, by what was sold.</summary>
    public Dictionary<string, double> CoinFrom { get; } = [];
    public List<GearLife> GearLives { get; } = [];
    public List<WorldLife> Lives { get; } = [];
}

/// <summary>One finished life, in the same order as the bot's life records.</summary>
public sealed record WorldLife(int BotId, string Personality, string RaceId, int Stage, double PlayHours, bool Vow, bool Oathbreaker, int PlayerKills, double CoinAtEnd, double MercyPull, double CrueltyPull, bool First, int Dispersed = 0);

/// <summary>One attack by a player on a player, where, what the victim was last doing, and how it ended.</summary>
public sealed record AttackRecord(double Day, string Attacker, string Victim, string AttackerRace, string VictimRace, int AttackerStage, int VictimStage, int AttackerLevel, int VictimLevel, double PowerRatio,
    bool VictimVow, bool VictimFirstLife, bool MuchWeaker, bool Bountied, string Zone, string Outcome, double Seconds, int RegionTier, bool Town, bool Shrine, bool Stalked, string VictimDoing, double VictimHp);

/// <summary>One turning that every bot shares. Steps run in clock order, one at a time, so a seed always replays the same world.</summary>
public sealed partial class SharedWorld
{
    private readonly ContentSet _c;
    private readonly int _days;
    private readonly Simulator _sim;
    private readonly Dictionary<string, List<BotAgent>> _here;
    private double _now;

    public WorldSwitches On { get; }
    public Market Market { get; }
    public List<AttackRecord> Attacks { get; } = [];
    public int Spotted { get; private set; }
    public int MeetingsRefused { get; private set; }
    public int BountiesPaid { get; private set; }
    public double Looted { get; private set; }
    /// <summary>Coin held by all living characters at the end of each day.</summary>
    public List<double> CoinHeld { get; } = [];
    public List<double> OnlineSamples { get; } = [];

    private EconomyAssumed Eco => _c.Config.Assumed.SharedWorld.Economy;
    private PvpAssumed P => _c.Config.Assumed.SharedWorld.Pvp;

    public SharedWorld(ContentSet c, int days, WorldSwitches? on = null)
    {
        _c = c; _days = days; On = on ?? new WorldSwitches(); On = On with { Gear = On.Gear && On.Economy, People = On.People && On.Economy, Companions = On.Companions && On.Economy };   // no coin, no trade in gear, no pay for quests and no food for beasts
        Market = new Market(c.Config);
        _here = c.Regions.Keys.ToDictionary(r => r, _ => new List<BotAgent>());
        _sim = new Simulator(c, days, this);
    }

    // ------------------------------------------------------------- the clock

    public void Run(List<BotAgent> bots, int seed)
    {
        var queue = new PriorityQueue<(BotAgent Bot, int Day), (double Time, int Id)>();
        foreach (var bot in bots)
        {
            bot.World.Rng = new Random(unchecked(seed * 15485863 + bot.Id * 32452843 + 101));
            bot.World.HazardRng = new Random(unchecked(seed * 32452867 + bot.Id * 49979687 + 211));
            _sim.StartLife(bot);
            _sim.StartDay(bot, 0);
            queue.Enqueue((bot, 0), (bot.Clock, bot.Id));
        }
        var nextDay = 1440.0; double nextStep = _c.Config.Spec.Time.InGameDayRealMinutes;
        while (queue.TryDequeue(out var item, out var key))
        {
            var (bot, day) = item;
            _now = Math.Max(_now, key.Time);
            while (_now >= Math.Min(nextStep, nextDay))
            {
                if (nextStep <= nextDay) { if (On.Economy) Market.FactionStep(); nextStep += _c.Config.Spec.Time.InGameDayRealMinutes; }
                else { EndOfDay(bots); nextDay += 1440; }
            }
            if (bot.BudgetMinutes <= 0)
            {
                Leave(bot);
                if (++day >= _days) continue;
                _sim.StartDay(bot, day);
                queue.Enqueue((bot, day), (bot.Clock, bot.Id));
                continue;
            }
            if (bot.Clock > key.Time + 1e-9) { queue.Enqueue((bot, day), (bot.Clock, bot.Id)); continue; }   // an attack cost this bot time while it waited its turn
            Arrive(bot);
            var life = bot.Life; var stage = life.Stage;
            var seconds = _sim.PlayStep(bot);
            bot.World.PlayMinutesByStage[stage] += seconds / 60; WorldState.Add(bot.World.MinutesByAction, bot.LastAction ?? "other", stage, seconds / 60);
            if (ReferenceEquals(life, bot.Life)) AfterStep(bot, stage, seconds);
            Arrive(bot);   // it may have moved
            queue.Enqueue((bot, day), (bot.Clock, bot.Id));
        }
        while (CoinHeld.Count < _days) EndOfDay(bots);
        foreach (var bot in bots) _sim.Close(bot);
    }

    private void EndOfDay(List<BotAgent> bots)
    {
        if (On.Economy) Market.CloseDay();
        CoinHeld.Add(bots.Sum(b => b.World.Wallet.Coin));
    }

    private void Arrive(BotAgent bot)
    {
        bot.World.Online = true;
        if (bot.World.ListedIn == bot.Region) return;
        if (bot.World.ListedIn is { } old) _here[old].Remove(bot);
        _here[bot.Region].Add(bot); bot.World.ListedIn = bot.Region;
    }

    private void Leave(BotAgent bot)
    {
        bot.World.Online = false;
        if (bot.World.ListedIn is { } old) _here[old].Remove(bot);
        bot.World.ListedIn = null;
    }

    private void AfterStep(BotAgent bot, int stage, double seconds)
    {
        var w = bot.World;
        if (On.Economy)
        {
            w.Wallet.PlayMinutesSinceQuest += seconds / 60;
            if (!On.Gear && bot.LastAction == "hunt") w.Wallet.WeaponCondition = Math.Max(0, w.Wallet.WeaponCondition - seconds / 3600 / Eco.WeaponLifeHuntHours);
            if (_c.Regions[bot.Region].HasTown) VisitMarket(bot);
        }
        if (On.People) Lessons.Pass(bot.Life);
        TendCompanions(bot, seconds);
        var stalking = w.Stalking; w.Stalking = false;
        if (On.Pvp) MeetSomeone(bot, seconds, stalking);
    }

    private Dictionary<string, RegionHazards>? _hazards;

    /// <summary>What a hazard of this region costs, by its kind and by what the bot resists. Null when hazards have no kinds. How often they strike, and the bot's preparation, stay as they were.</summary>
    public double? HazardShare(BotAgent bot, RegionDef region, int tier)
    {
        if (!On.HazardKinds) return null; var spec = _c.Config.Spec.Hazards; var w = bot.World;
        _hazards ??= _c.Config.Assumed.Hazard.Lands.SelectMany(l => l.Value.Select(r => (Region: r, Own: spec.Regions[l.Key]))).ToDictionary(x => x.Region, x => x.Own);
        var own = _hazards[region.Id]; var kind = w.HazardRng.NextDouble() < spec.SuddenShare ? own.Sudden : own.Creeping; w.Hazards[kind] = w.Hazards.GetValueOrDefault(kind) + 1;
        if (Hazards.Ignores(bot.Life, kind)) return 0;
        var share = Hazards.Share(bot.Life, kind, tier); if (share < _c.Config.Spec.EnvironmentalDangers.DamageFractionOfMaxHp[tier - 1]) w.Hazards["resisted"] = w.Hazards.GetValueOrDefault("resisted") + 1;
        return share;
    }

    // ------------------------------------------------------------- births and ends

    public void OnBirth(BotAgent bot)
    {
        var w = bot.World; var cfg = _c.Config.Assumed.SharedWorld;
        w.Wallet = new Wallet();   // everything carried stays behind
        var roll = w.Rng.NextDouble();
        w.VowTaken = On.Vow && roll < cfg.Vow.TakeChance.GetValueOrDefault(bot.Personality);
        bot.Life.VowKeeper = w.VowTaken;
        if (On.Gear) { w.Gear = new GearState(); Outfit.Begin(bot.Life, null); }
    }

    public void OnLifeEnd(BotAgent bot, bool turningEnded)
    {
        var l = bot.Life; var w = bot.World;
        if (!turningEnded && w.Wallet.Coin > 0) Market.Burn(w.Wallet, w.Wallet.Coin, "lost at death");
        if (On.Gear) w.GearLives.Add(new GearLife(bot.Personality, l.Race.Id, l.Stage, l.PlayMinutes / 60, w.Gear.WornAt.GetValueOrDefault("fine", -1), w.Gear.WornAt.GetValueOrDefault("masterwork", -1), w.Gear.WornAt.GetValueOrDefault("legendary", -1), w.Gear.Fights, w.Gear.FightsBroken, w.Gear.Kits, l.LifeLevel, w.Gear.MasterworkMadeAtLevel, w.Gear.MasterSmithAt));
        w.Lives.Add(new WorldLife(bot.Id, bot.Personality, l.Race.Id, l.Stage, l.PlayMinutes / 60, w.VowTaken, l.Oathbreaker, l.PlayerKills, w.Wallet.Coin,
            Karma.Pull(_c.Config.Spec.Karma, bot.Soul.Mercy), Karma.Pull(_c.Config.Spec.Karma, bot.Soul.Cruelty), bot.Soul.Lives <= 1, bot.DispersedThisLife));
    }

    // ------------------------------------------------------------- economy

    private void Earn(BotAgent bot, double coin, string source, string? of = null)
    {
        Market.Mint(bot.World.Wallet, coin, source);
        Earned(bot, bot.Life.Stage, coin, of ?? source);
    }

    private static void Earned(BotAgent bot, int stage, double coin, string from) { bot.World.CoinEarnedByStage[stage] += coin; WorldState.Add(bot.World.CoinSources, from, stage, coin); }

    public void OnKills(BotAgent bot, List<Foe> killed, int party)
    {
        if (!On.Economy) return;
        SmallDeeds(bot, killed); Hunts(bot, killed);
        var w = bot.World;
        foreach (var foe in killed)
        {
            Earn(bot, Economy.CreatureCoin(_c.Config.Spec.Economy, foe.Def.Tier, party), "creature drops", $"{foe.Def.Tier} creatures"); WorldState.Add(w.KillsByTier, foe.Def.Tier, bot.Life.Stage, 1);
            if (On.Gear) { Leave(bot, foe.Def, party); continue; }
            if (w.Rng.NextDouble() < Eco.MaterialDropChance) w.Wallet[Good.Material]++;
            if (foe.Def.Tier is "lesser" or "common" && w.Rng.NextDouble() < Eco.ShardDropChance) w.Wallet[Good.Shard]++;
        }
    }

    /// <summary>Those who surrender hand over half their coin, and nothing else. A beast that runs leaves nothing.</summary>
    public void OnSpared(BotAgent bot, List<Foe> spared, int party)
    {
        SmallDeeds(bot, spared); Hunts(bot, spared); if (On.Economy) foreach (var foe in spared) if (foe.Def.Surrenders) Earn(bot, Economy.CreatureCoin(_c.Config.Spec.Economy, foe.Def.Tier, party) * _c.Config.Spec.Sparing.CoinShare, "creature drops", "those who gave up");
    }

    public void OnGather(BotAgent bot, int node, bool ore)
    {
        if (!On.Economy) return;
        if (On.Gear) { Pick(bot, node, ore); return; }
        bot.World.Wallet[Good.Material]++;
        if (bot.World.Rng.NextDouble() < Eco.GatherShardChance) bot.World.Wallet[Good.Shard]++;
    }

    /// <summary>One crafting action works one material; enough of them finish a Standard weapon. False when there is no material to work.</summary>
    public bool TakeCraftInputs(BotAgent bot)
    {
        if (!On.Economy) return true;
        var w = bot.World.Wallet;
        if (w[Good.Material] < 1) return false;
        if (On.Gear) { Forge(bot); return true; }
        w[Good.Material]--;
        if (++w.WeaponSteps >= Eco.WeaponSteps) { w.WeaponSteps = 0; w[Good.Weapon]++; }
        return true;
    }

    public bool TakeBrewInputs(BotAgent bot)
    {
        if (!On.Economy) return true;
        var w = bot.World.Wallet;
        if (w[Good.Material] < 1 || w[Good.Shard] < 1) return false;
        w[Good.Material]--; w[Good.Shard]--; w[Good.Potion] += _c.Config.Spec.Economy.PotionsPerBrew;
        return true;
    }

    public double WeaponMultiplier(BotAgent bot) => On.Gear ? Outfit.Edge(bot.Life) : On.Economy && bot.World.Wallet.WeaponCondition <= 0 ? Eco.BrokenWeaponMultiplier : 1;

    public void DrinkPotion(BotAgent bot, Stats st)
    {
        var l = bot.Life; var w = bot.World.Wallet;
        if (!On.Economy || w[Good.Potion] < 1 || l.Hp >= Eco.DrinkPotionBelowHp * st.MaxHp) return;
        w[Good.Potion]--; l.Hp = Math.Min(st.MaxHp, l.Hp + Eco.PotionHealFraction * st.MaxHp);
    }

    /// <summary>In a town: hand in a quest, look after the weapon, restock, and sell what is left over. ASSUMED to take no play time.</summary>
    private void VisitMarket(BotAgent bot)
    {
        var w = bot.World; var purse = w.Wallet; var spec = _c.Config.Spec.Economy;
        if (On.People) DoQuests(bot);
        else if (purse.PlayMinutesSinceQuest >= Eco.QuestPlayMinutes)
        {
            purse.PlayMinutesSinceQuest = 0;
            Earn(bot, Economy.QuestCoin(spec, bot.Life.Stage), "quests");
        }
        var weaponPrice = Market.Price[(int)Good.Weapon];
        if (On.Gear) LookAfterGear(bot);
        else if (purse.WeaponCondition <= 0)
        {
            if (purse[Good.Weapon] > 0 || Market.Buy(purse, Good.Weapon, bot)) { purse[Good.Weapon]--; purse.WeaponCondition = 1; }
        }
        else if (purse.WeaponCondition < Eco.RepairBelowCondition)
        {
            var cost = Economy.RepairCost(spec, weaponPrice, purse.WeaponCondition);
            if (purse.Coin >= cost) { Market.Burn(purse, cost, "repairs"); purse.WeaponCondition = 1; }
        }
        var crafts = bot.P.CraftWeight + bot.P.BrewWeight >= 0.1;
        var potionStock = bot.Life.VowKeeper ? _c.Config.Assumed.SharedWorld.Vow.EscapeStock : Eco.PotionStock;
        while (purse[Good.Potion] < potionStock && Market.Buy(purse, Good.Potion, bot)) { }
        if (crafts)
        {
            while (purse[Good.Material] < Eco.CrafterMaterialStock && Market.Buy(purse, Good.Material, bot)) { }
            while (purse[Good.Shard] < Eco.CrafterShardStock && Market.Buy(purse, Good.Shard, bot)) { }
        }
        if (On.People) TakeLesson(bot);
        SellExtra(bot, Good.Weapon, 0); SellExtra(bot, Good.Potion, potionStock);
        SellExtra(bot, Good.Material, crafts ? Eco.CrafterMaterialStock : 0); SellExtra(bot, Good.Shard, crafts ? Eco.CrafterShardStock : 0);
    }

    /// <summary>
    /// Quests as written: one quest for every hour played, and a small task for every quarter of an hour while nobody trusts the bot with more. ASSUMED: every town offers the list written for Dawnwick at its own danger,
    /// a small task is a quarter of a quest's work, and which way is gone and how it ends are drawn evenly, except that a vow-keeper only goes ways without a fight. Raids and materials are left out.
    /// </summary>
    private void DoQuests(BotAgent bot)
    {
        var l = bot.Life; var w = bot.World; var purse = w.Wallet; var known = w.QuestsDone; if (known.Life != l) { w.QuestsDone = known = (l, []); }
        T Any<T>(IReadOnlyList<T> of) => of[w.Rng.Next(of.Count)];
        while (purse.PlayMinutesSinceQuest >= Eco.QuestPlayMinutes / 4)
        {
            var shut = !Reputation.TownOpen(l);   // whom the town keeps out gets small tasks from the trader at its gate
            bool May(QuestDef q, WayDef way) => way.Does != "raid" && way.Material is null && (way.Peaceful || !l.VowKeeper);
            var open = _c.Quests.Quests.Where(q => !q.Small && !shut && !known.Done.Contains($"{bot.Region}:{q.Id}") && Reputation.TierOf(l, Quests.Giver(_c, q).Faction) >= Tier.Trusted && q.Steps[0].Ways.Exists(way => May(q, way))).ToList();
            var small = open.Count == 0; if (small) open = [.. _c.Quests.Quests.Where(q => q.Small && (!shut || Quests.Outside(_c, q)) && Reputation.TierOf(l, Quests.Giver(_c, q).Faction) > Tier.Hunted && q.Steps[0].Ways.Exists(way => May(q, way)))];
            if (open.Count == 0) return; if (!small && purse.PlayMinutesSinceQuest < Eco.QuestPlayMinutes) return;
            // A quest whose faction still pays today comes first.
            var paid = open.Where(q => Quests.Pays(l, q)).ToList(); var def = Any(paid.Count > 0 ? paid : open); purse.PlayMinutesSinceQuest -= small ? Eco.QuestPlayMinutes / 4 : Eco.QuestPlayMinutes; if (!small) known.Done.Add($"{bot.Region}:{def.Id}");
            var here = new QuestDef { Id = def.Id, Kind = def.Kind, Giver = def.Giver, Region = bot.Region, Small = def.Small, Foes = def.Foes, Steps = def.Steps, Endings = def.Endings };
            var ways = def.Steps.Select(s => Any(s.Ways.Where(way => May(def, way)).ToList()).Id).ToList(); var end = Quests.Settle(l, here, ways, def.Endings.Count > 0 ? Any(def.Endings) : null, promised: false).End;
            if (end.Coin > 0) Earn(bot, end.Coin, "quests");
        }
    }

    /// <summary>The bounty boards. ASSUMED: every Elite and Champion somebody beats was on the board of that land, as long as the board had room that week, and the clerk is on their way. So this is the most that boards can pay to somebody who changes nothing for them.</summary>
    private void Hunts(BotAgent bot, List<Foe> gone)
    {
        if (!On.Economy || !On.People || !On.Bounties) return; var r = _c.Quests.Bounties; var l = bot.Life; var w = bot.World; var week = People.DayOf(l) / r.Days;
        if (w.Hunts.Life != l) w.Hunts = (l, week, [], []); else if (w.Hunts.Week != week) w.Hunts = (l, week, [], w.Hunts.Bosses);
        foreach (var foe in gone)
        {
            if (!r.Coin.TryGetValue(foe.Def.Tier, out var coin) || foe.Def.Tier != "calamity" && r.NotOf.Contains(foe.Def.Family)) continue;
            if (foe.Def.Tier == "calamity") { if (!w.Hunts.Bosses.Add(bot.Region)) continue; } else { var had = w.Hunts.Paid.GetValueOrDefault(bot.Region); if (had >= r.Most) continue; w.Hunts.Paid[bot.Region] = had + 1; }
            Earn(bot, Reputation.TierOf(l, r.Hunters) >= Tier.Trusted ? coin * (1 + r.More) : coin, "bounties");
        }
    }

    /// <summary>A dangerous creature gone near a town is a small deed for those who run it. ASSUMED: every fight in a town's region is near enough. The daily limit holds anyway.</summary>
    private void SmallDeeds(BotAgent bot, List<Foe> gone)
    {
        if (!On.People || !_c.Regions[bot.Region].HasTown) return;
        foreach (var foe in gone) if (foe.Def.Faction is null && foe.Def.AttacksFirst(bot.Life)) Reputation.SmallDeed(bot.Life, Reputation.TownRuler);
    }

    /// <summary>A town was saved from a pack. ASSUMED: it counts for its rulers as often as raids come, whatever the number of packs, because the simulator has no raids of its own.</summary>
    public void OnTownDefended(BotAgent bot)
    {
        var w = bot.World; var day = People.DayOf(bot.Life); if (!On.People || w.Defended.Life == bot.Life && day - w.Defended.Day < _c.Quests.Rules.Raids.EveryDays) return;
        w.Defended = (bot.Life, day); Reputation.Deed(bot.Life, Reputation.TownRuler, _c.Factions.Rules.Deeds["town_defended"]);
    }

    /// <summary>Pay a teacher for a skill the bot doesn't have. ASSUMED: every town has Dawnwick's teachers, and a bot goes when it holds twice what a lesson costs.</summary>
    private void TakeLesson(BotAgent bot)
    {
        var l = bot.Life; var purse = bot.World.Wallet; var cost = _c.Factions.Rules.LessonCoin;
        if (l.Lesson is not null || purse.Coin < 2 * cost || !Reputation.TownOpen(l)) return;
        var open = _c.People.People.Where(p => Reputation.TierOf(l, p.Faction) >= Tier.Trusted).SelectMany(p => p.Teaches).Where(id => !l.Skills.ContainsKey(id) && _c.Skills[id].Unlock is not null).ToList();
        if (open.Count == 0) return;
        Market.Burn(purse, cost, "lessons"); Lessons.Begin(l, _c.Skills[open[bot.World.Rng.Next(open.Count)]]); bot.World.Lessons++;
    }

    private void SellExtra(BotAgent bot, Good g, int keep)
    {
        var purse = bot.World.Wallet; var extra = purse[g] - keep;
        if (extra <= 0) return;
        var before = purse.Coin; var life = bot.Life;
        Market.Sell(purse, g, extra, bot, coin =>
        {
            if (!ReferenceEquals(life, bot.Life)) { Market.NoteRemoved(coin, "unclaimed sales"); return; }   // the seller died first
            purse.Coin += coin; Earned(bot, life.Stage, coin, $"{g.ToString().ToLowerInvariant()}s sold");
        });
        Earned(bot, life.Stage, purse.Coin - before, $"{g.ToString().ToLowerInvariant()}s sold");
    }

    // ------------------------------------------------------------- players meeting players

    public bool WantsToStalk(BotAgent bot) => On.Pvp && bot.Personality == "griefer" && bot.World.Rng.NextDouble() < P.StalkChance;

    public bool CanStalk(BotAgent bot) => !_c.Regions[bot.Region].Sanctuary && _here[bot.Region].Any(o => CanBeAttacked(o, bot));

    private bool CanBeAttacked(BotAgent target, BotAgent by) =>
        !ReferenceEquals(target, by) && target.World.Online && target.Region == by.Region && target.World.DownUntil <= _now && target.Life.Hp > 0
        && !Pvp.IsProtected(_c.Config, target.Life);

    private void MeetSomeone(BotAgent bot, double seconds, bool stalking)
    {
        var region = _c.Regions[bot.Region]; var rng = bot.World.Rng;
        if (region.Sanctuary || bot.Life.Hp <= 0 || bot.World.DownUntil > _now) return;
        var others = _here[bot.Region].Where(o => CanBeAttacked(o, bot)).ToList();
        if (others.Count == 0) return;
        var chance = stalking ? 1 : 1 - Math.Exp(-P.MeetingsPerHourPerPlayer * others.Count * seconds / 3600);
        if (rng.NextDouble() >= chance) return;
        var target = others[rng.Next(others.Count)];
        var bountied = Pvp.BountyTier(_c.Config, target.Life.PlayerKills) > 0;
        if (!WantsToAttack(bot, target, bountied)) { MeetingsRefused++; return; }
        // The weaker player's first tool is seeing trouble coming.
        var spot = P.SpotChance + (LifeEngine.IsActive(target.Life, "danger_sense") ? P.DangerSenseSpotBonus : 0);
        if (Pvp.Power(target.Life) < Pvp.Power(bot.Life) && rng.NextDouble() < spot) { Spotted++; return; }
        Attack(bot, target, bountied, region, stalking);
    }

    private bool WantsToAttack(BotAgent bot, BotAgent target, bool bountied)
    {
        if (bot.Life.VowKeeper) return false;
        var ratio = Pvp.Power(target.Life) / Pvp.Power(bot.Life);
        if (bot.Personality == "griefer") return ratio <= 1 && Pvp.PredictHpLeft(_c, bot.Life, target.Life) >= P.AttackMinPredictedHp;   // ignores karma
        if (bot.Personality != "fighter") return false;
        if (bountied && !target.Life.VowKeeper) return Pvp.PredictHpLeft(_c, bot.Life, target.Life) >= P.AttackMinPredictedHp;
        return !target.Life.VowKeeper && Math.Abs(ratio - 1) <= P.ChallengePowerBand && bot.World.Rng.NextDouble() < P.ChallengeChance;
    }

    private void Attack(BotAgent a, BotAgent v, bool bountied, RegionDef region, bool stalked)
    {
        var doing = v.LastAction ?? "other"; var hurt = v.Life.Hp / LifeEngine.Derive(v.Life).MaxHp; var rng = a.World.Rng; var al = a.Life; var vl = v.Life;
        var zone = Pvp.ZoneOf(_c.Config, region, _now / 1440, _days);
        var weaker = Pvp.IsMuchWeaker(_c.Config, al, vl); var ratio = Pvp.Power(vl) / Pvp.Power(al);
        var tool = On.Economy && v.World.Wallet[Good.Potion] > 0 && ratio < 1;
        if (tool) v.World.Wallet[Good.Potion]--;   // smoke bombs and charms are priced and carried as basic potions (ASSUMED)
        var vow = vl.VowKeeper; var firstLife = v.Soul.Lives == 0;
        var fight = Pvp.Fight(_c,
            new DuelSide { Life = al, WeaponMultiplier = WeaponMultiplier(a), FleeBelowHp = P.AttackerFleeBelowHp },
            new DuelSide { Life = vl, WeaponMultiplier = WeaponMultiplier(v), FleeBelowHp = vow || ratio < 1 - P.ChallengePowerBand ? 1 : v.P.FleeBelowHp, EscapeTool = tool, WillNotHarm = vow }, rng, a.CriticalDice);
        AttackRecord Log(string outcome) => new(_now / 1440, a.Personality, v.Personality, al.Race.Id, vl.Race.Id, al.Stage, vl.Stage, al.LifeLevel, vl.LifeLevel, ratio, vow, firstLife, weaker, bountied, zone.ToString(), outcome, fight.Seconds, region.DangerTier, region.HasTown, region.HasShrine, stalked, doing, hurt);
        var row = Log("attacker backed off");

        if (fight.DefenderDied)
        {
            var purse = v.World.Wallet;
            var lootCoin = purse.Coin; var loot = Pvp.LootFraction(_c.Config, zone, weaker, bountied);
            var goods = purse.Goods.ToArray(); var gear = On.Gear ? vl.Belongings!.All.Where(g => !g.Starting).ToList() : [];
            if (Down(v, a, al))
            {
                row = Log("killed");
                al.PlayerKills += bountied ? 0 : 1;
                if (On.Karma) Karma.Cruel(al, Pvp.CrueltyFor(_c.Config, weaker, vow, bountied, zone));
                if (Pvp.EarnsRewards(weaker, vow, bountied))
                {
                    var spec = _c.Config.Spec.Affinity;
                    var risk = Formulas.Risk(spec.Risk, al.Hp / LifeEngine.Derive(al).MaxHp, 0, Math.Max(0, vl.LifeLevel - al.LifeLevel));
                    var ev = LifeEngine.AddEvent(al, ["combat", fight.AttackerUsedMagic ? "magic" : "melee"], spec.Base["kill"], risk, Formulas.Context("defeat", $"player:{vl.Race.Id}", region.Id), spec.Outcome.Success, vl.Stage);
                    LifeEngine.GainXp(al, ev.Xp);
                }
                if (On.Economy)
                {
                    if (loot > 0)
                    {
                        a.World.Wallet.Coin += lootCoin * loot; Earned(a, al.Stage, lootCoin * loot, "taken from players"); Looted += lootCoin * loot;
                        Market.NoteRemoved(-lootCoin * loot, "lost at death");   // taken, not lost
                        for (var i = 0; i < goods.Length; i++) a.World.Wallet.Goods[i] += (int)(goods[i] * loot);
                        foreach (var g in gear) if (rng.NextDouble() < loot) Take(a, g);
                    }
                    if (bountied && !vow) { Earn(a, Economy.QuestCoin(_c.Config.Spec.Economy, Pvp.BountyTier(_c.Config, vl.PlayerKills)), "player bounties"); BountiesPaid++; }
                }
            }
            else row = Log("downed, revived");
        }
        else if (fight.DefenderFled) row = Log(fight.Seconds == 0 ? "escaped with a tool" : "escaped");
        else if (fight.AttackerDied) row = Log(Down(a, v, vl) ? "attacker killed" : "attacker downed, revived");
        else if (fight.AttackerFled) row = Log("attacker fled");
        Attacks.Add(row);
        if (ReferenceEquals(a.Life, al) && al.Hp > 0) _sim.Spend(a, al, fight.Seconds);

    }

    /// <summary>A player fell to another player. True when the life ended; false when an ally got there in time.</summary>
    private bool Down(BotAgent victim, BotAgent killer, LifeState killerLife)
    {
        var life = victim.Life;
        var seconds = _sim.Fall(victim, $"player:{killer.Personality}", killerLife);
        _sim.Spend(victim, life, seconds);
        victim.World.DownUntil = _now + seconds / 60;
        return !ReferenceEquals(life, victim.Life);
    }
}
