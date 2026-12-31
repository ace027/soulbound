using Soulbound.Rules;

namespace Soulbound.Sim;

/// <summary>What one simulated life has found and made. Its weapon and armor are in <see cref="LifeState.Belongings"/>; coin, Common materials, shards and potions stay in the wallet.</summary>
public sealed class GearState
{
    /// <summary>Things that are only sold, by grade: better materials, meat ("food") and crystals.</summary>
    public Dictionary<string, int> Units { get; } = [];
    /// <summary>The play hour at which a piece of each quality was first worn.</summary>
    public Dictionary<string, double> WornAt { get; } = [];
    public int Fights { get; set; }
    public int FightsBroken { get; set; }
    public int Kits { get; set; }
    public int Forged { get; set; }
    public int Ore { get; set; }
    public int Plants { get; set; }
    public HashSet<string> PlantKinds { get; } = [];
    public int Brewed { get; set; }
    /// <summary>What each craft has learned, once its deed is done. Smithing goes on in Master Smith when it is at its best, and keeps what it had.</summary>
    public Dictionary<string, CraftLearned> Crafts { get; } = [];
    /// <summary>The life level and the play hour at which a Masterwork piece was first made, or -1.</summary>
    public int MasterworkMadeAtLevel { get; set; } = -1;
    public double MasterSmithAt { get; set; } = -1;
}

/// <summary>The points of one craft, the last in-game day whose work taught it more, and the mastery of what it has grown from.</summary>
public sealed class CraftLearned { public double Points { get; set; } public int Day { get; set; } = -1; public int Level { get; set; } public bool Grown { get; set; } }

/// <summary>One finished life: when it first wore a piece of each quality (-1 = never), and in how many of its fights something it wore was broken.</summary>
public sealed record GearLife(string Personality, string RaceId, int Stage, double PlayHours, double FineAt, double MasterworkAt, double LegendaryAt, int Fights, int FightsBroken, int Kits, int LifeLevel = 0, int MasterworkMadeAtLevel = -1, double MasterSmithAt = -1);

/// <summary>
/// Gear, loot and crafting in the shared world ("--off gear" leaves them out). What is assumed: assumed.sharedWorld.gear, and that bots
/// wear whatever is better, take care of it in towns, sell the rest there, craft Common swords, and eat and weigh nothing.
/// Craft skills are counted here and not given to the life, because the simulator plays only the skills it can fight with.
/// </summary>
public sealed partial class SharedWorld
{
    private GearAssumed GearRules => _c.Config.Assumed.SharedWorld.Gear;
    private ItemsSpec ItemRules => _c.Config.Spec.Items;

    private void EarnFrom(BotAgent bot, double coin, string what) { Earn(bot, coin, "sold to NPCs", what); bot.World.CoinFrom[what] = bot.World.CoinFrom.GetValueOrDefault(what) + coin; }

    /// <summary>What one creature leaves for one member of the party: everyone is as likely to get a thing.</summary>
    private void Leave(BotAgent bot, CreatureDef def, int party)
    {
        var w = bot.World; var row = ItemRules.Loot[def.Tier]; bool Falls(double chance) => w.Rng.NextDouble() < chance / Math.Max(1, party);
        if (GearRules.Wearers.Contains(def.Id)) { if (Falls(row.GearChance)) Take(bot, Loot.Worn(_c, GearRules.Wears, row.GearQuality, w.Rng)); }
        else if (Falls(row.MaterialChance)) { if (row.MaterialGrade == "common") w.Wallet[Good.Material]++; else Keep(w.Gear, row.MaterialGrade); }
        if (GearRules.Meat && def.Meat is not null && Falls(1)) Keep(w.Gear, "food");
        if (def.Power == "magic" && Falls(row.CrystalChance)) { if (row.Crystal == "shard") w.Wallet[Good.Shard]++; else Keep(w.Gear, row.Crystal); }
    }

    private static void Keep(GearState g, string grade) => g.Units[grade] = g.Units.GetValueOrDefault(grade) + 1;

    /// <summary>Wear a found piece if it is better than what is worn, and carry it otherwise.</summary>
    private void Take(BotAgent bot, Gear g)
    {
        var l = bot.Life; var own = l.Belongings!; g.Starting = false; var weapon = _c.Gear[g.Kind].Slot == "weapon"; var worn = weapon ? own.Main : own.Suit;
        // A Clay Golem that wants to become iron takes metal in.
        if (l.Race.Id == "clay_golem" && l.Stage == 1 && bot.GoalFormId == "iron_golem" && _c.Materials[g.Material].Kind == "metal") { l.Bump(Counters.MetalAbsorbed, _c.Gear[g.Kind].Units); return; }
        if (!(weapon ? Outfit.CanHold(l) : Outfit.CanWear(l)) || worn is not null && ItemRules.Quality[g.Quality] <= ItemRules.Quality[worn.Quality]) { own.Bag.Add(g); return; }
        if (weapon) own.Main = g; else own.Suit = g;
        if (worn is not null) own.Bag.Add(worn);
        bot.World.Gear.WornAt.TryAdd(g.Quality, l.PlayMinutes / 60);
    }

    /// <summary>Wear from one fight with creatures.</summary>
    public void OnFight(BotAgent bot, FightResult fight, CompanionTally beside, Stats st, CreatureDef foe, int stage)
    {
        WorldState.Add(bot.World.FightsByTier, foe.Tier, stage, 1); WorldState.Add(bot.World.FightMinutesByTier, foe.Tier, stage, fight.Seconds / 60);
        CompanionsFought(bot, fight, beside); if (!On.Gear) return;
        var own = bot.Life.Belongings!; var g = bot.World.Gear; g.Fights++; if (own.Worn.Any(p => p.Broken)) g.FightsBroken++;
        if (own.Main is { } main) main.Condition = Math.Max(0, main.Condition - fight.Seconds * GearRules.BlowsThatLand / (100 * ItemRules.WeaponSecondsPerPercent));
        if (own.Suit is { } suit) suit.Condition = Math.Max(0, suit.Condition - fight.DamageTaken / (100 * ItemRules.ArmorHealthPerPercent * st.MaxHp));
    }

    /// <summary>Whether the deed of a craft is done.</summary>
    private static bool Can(GearState g, string craft) => craft switch { "mining" => g.Ore > 200, "herbalism" => g.Plants > 50 && g.PlantKinds.Count >= 10, "smithing" => g.Forged > 20, _ => g.Brewed > 20 };

    /// <summary>
    /// What a piece of work teaches the craft it belongs to, as in the played game: its own weight, and once for each in-game day of play as much as a passive learns, if the same work was seen seldom enough to teach something still.
    /// </summary>
    public void OnWork(BotAgent bot, string craft, double weight, int seen)
    {
        if (!On.Economy || !On.Gear) return; var g = bot.World.Gear; if (craft == "alchemy") g.Brewed++; if (!Can(g, craft)) return;
        var l = bot.Life; if (!g.Crafts.TryGetValue(craft, out var c)) g.Crafts[craft] = c = new(); var day = (int)(l.PlayMinutes / _c.Config.Spec.Time.InGameDayRealMinutes);
        c.Points += weight * l.DepthMultiplier; if (day != c.Day && Formulas.Novelty(seen) >= _c.Config.Assumed.People.WorkTeaches) { c.Day = day; c.Points += _c.Config.Spec.Mastery.PassivePerDay * l.DepthMultiplier; }
        c.Level = Formulas.MasteryLevel(_c.Config.Spec.Mastery, c.Points); if (craft == "smithing" && !c.Grown && c.Level >= 10) { c.Grown = true; c.Points = 0; c.Level = 1; g.MasterSmithAt = l.PlayMinutes / 60; }
    }
    private int CraftRank(GearState g) => Formulas.Rank(_c.Config.Spec.Ranks, g.Crafts.Values.Sum(c => c.Level + (c.Grown ? 10 : 0)));

    /// <summary>One unit of gathering: three minutes, most of them the way there.</summary>
    private void Pick(BotAgent bot, int node, bool ore)
    {
        var w = bot.World; var g = w.Gear; var rules = _c.Config.Spec.Gathering; bool skilled;
        if (ore) { g.Ore++; skilled = Can(g, "mining"); } else { g.Plants++; g.PlantKinds.Add($"{bot.Region}:{node}"); skilled = Can(g, "herbalism"); }
        w.Wallet[Good.Material] += skilled && w.Rng.NextDouble() < rules.SecondUnitChance ? 2 : 1;
        if (w.Rng.NextDouble() < (ore && skilled ? rules.ShardChanceWithSkill["ore"] : rules.ShardChance)) w.Wallet[Good.Shard]++;
    }

    /// <summary>One crafting action works a unit a minute. A sword that is finished comes out as well as the hand that made it.</summary>
    private void Forge(BotAgent bot)
    {
        var w = bot.World; var purse = w.Wallet; var g = w.Gear; var s = _c.Config.Spec.Crafting; var units = _c.Gear["sword"].Units; var metal = _c.Materials.Values.First(m => m is { Grade: "common", Kind: "metal" }).Id;
        var worked = Math.Min(purse[Good.Material], (int)(_c.Config.Assumed.Pacing.CraftSeconds / 60 / s.MinutesPerUnit)); purse[Good.Material] -= worked; purse.WeaponSteps += worked;
        while (purse.WeaponSteps >= units)
        {
            purse.WeaponSteps -= units; g.Forged++; var roll = w.Rng.NextDouble(); var skilled = Can(g, "smithing"); var rank = CraftRank(g); var master = g.Crafts.GetValueOrDefault("smithing")?.Grown == true;
            string? quality = !skilled ? Crafting.Lowest : roll < s.Safe.AsAimed ? "standard" : Crafting.Lowest;
            // A Master Smith of rank 2 puts one Rare unit into their own sword, as if they had learned how, and of rank 3 does it without a risk.
            if (master && rank >= 2 && Outfit.CanHold(bot.Life) && bot.Life.Belongings!.Main?.Quality is not ("masterwork" or "legendary") && g.Units.GetValueOrDefault("rare") > 0)
            {
                g.Units["rare"]--;
                quality = rank >= 3 ? roll < s.Safe.AsAimed ? "masterwork" : "fine" : roll < s.Risky.Ruined ? null : roll < s.Risky.Ruined + s.Risky.TwoLower ? "standard" : roll < s.Risky.Ruined + s.Risky.TwoLower + s.Risky.OneLower ? "fine" : "masterwork";
                if (quality == "masterwork" && g.MasterworkMadeAtLevel < 0) g.MasterworkMadeAtLevel = bot.Life.LifeLevel;
            }
            // A smith without anything better puts one Fine unit into their own sword, and may ruin it until rank 2.
            else if (skilled && Outfit.CanHold(bot.Life) && bot.Life.Belongings!.Main?.Quality is not ("fine" or "masterwork" or "legendary") && g.Units.GetValueOrDefault("fine") > 0)
            {
                g.Units["fine"]--;
                quality = rank >= 2 ? roll < s.Safe.AsAimed ? "fine" : "standard" : roll < s.Risky.Ruined ? null : roll < s.Risky.Ruined + s.Risky.TwoLower ? Crafting.Lowest : roll < s.Risky.Ruined + s.Risky.TwoLower + s.Risky.OneLower ? "standard" : "fine";
            }
            if (quality is null) { purse[Good.Material] += (int)Math.Floor((units - 1) * ItemRules.RuinedScrapFraction); continue; }
            if (quality == "standard") purse[Good.Weapon]++; else Take(bot, new Gear { Kind = "sword", Material = metal, Quality = quality });
        }
    }

    /// <summary>In a town: mend what is worn, then sell what is carried. Merchants turn away whoever isn't welcome; they mend their own gear with a kit made from one unit.</summary>
    private void LookAfterGear(BotAgent bot)
    {
        var l = bot.Life; var w = bot.World; var own = l.Belongings!; var purse = w.Wallet; var served = Merchant.Serves(l, outside: true);
        foreach (var g in own.Worn.Where(g => g.Condition < Eco.RepairBelowCondition))
            if (served) { if (Merchant.RepairCost(bot.Life, g) is var cost && purse.Coin >= cost) { Market.Burn(purse, cost, "repairs"); g.Condition = 1; } }
            else if (_c.Materials[g.Material].Grade is var grade && (grade == "common" ? purse[Good.Material] : w.Gear.Units.GetValueOrDefault(grade)) > 0)
            {
                if (grade == "common") purse[Good.Material]--; else w.Gear.Units[grade]--;
                g.Condition = 1; w.Gear.Kits++;
            }
        if (!served) return;
        foreach (var g in own.Bag)
        {
            if (g.Starting) continue;   // nobody buys what a life began with
            var made = g.Condition >= 1; var whole = new Gear { Kind = g.Kind, Material = g.Material, Quality = g.Quality, Aspect = g.Aspect };
            if (GearRules.RepairFound && !made && Merchant.RepairCost(bot.Life, g) is var cost && purse.Coin >= cost && Merchant.Pays(_c, whole) - cost > Merchant.Pays(_c, g)) { Market.Burn(purse, cost, "repairs"); w.CoinFrom["repairs of found gear"] = w.CoinFrom.GetValueOrDefault("repairs of found gear") - cost; g.Condition = 1; }
            EarnFrom(bot, Merchant.Pays(_c, g), made ? "gear made" : "gear found");
        }
        own.Bag.Clear();
        foreach (var (grade, n) in w.Gear.Units.Where(u => u.Value > 0).ToList())
        {
            var keep = grade == "fine" && bot.P.CraftWeight >= 0.1 && own.Main?.Quality is "crude" or "standard" || grade == "rare" && own.Main?.Quality is not ("masterwork" or "legendary") && w.Gear.Crafts.GetValueOrDefault("smithing")?.Grown == true ? 1 : 0; if (n <= keep) continue;
            EarnFrom(bot, (n - keep) * Math.Max(1, Math.Floor(ItemRules.GradePrices[grade] * _c.Config.Spec.Economy.SellToNpcFraction + 1e-9)), grade == "food" ? "meat" : "materials and crystals"); w.Gear.Units[grade] = keep;
        }
    }
}

/// <summary>The part of the report about gear.</summary>
public static class GearReport
{
    public static readonly string[] Qualities = ["fine", "masterwork", "legendary"];
    private static double At(GearLife l, string q) => q switch { "fine" => l.FineAt, "masterwork" => l.MasterworkAt, _ => l.LegendaryAt };

    public static void Write(Action<string> line, List<BotAgent> bots)
    {
        var lives = bots.SelectMany(b => b.World.GearLives).ToList(); string Share(double n, double of) => of <= 0 ? "–" : $"{Num.F(100 * n / of)}%";
        line("## Gear and loot"); line("");
        line("| Playstyle | Coin per hour from " + string.Join(" | ", Sources) + " | Fights with something broken |"); line("|---|" + string.Concat(Sources.Select(_ => "---|")) + "---|");
        foreach (var g in bots.GroupBy(b => b.Personality).OrderBy(g => g.Key))
        {
            var hours = g.Sum(b => b.World.PlayMinutesByStage.Sum()) / 60; var own = g.SelectMany(b => b.World.GearLives).ToList();
            line($"| {g.Key} | {string.Join(" | ", Sources.Select(s => Num.F(g.Sum(b => b.World.CoinFrom.GetValueOrDefault(s)) / Math.Max(1, hours))))} | {Share(own.Sum(l => l.FightsBroken), own.Sum(l => l.Fights))} |");
        }
        line(""); line("| Playstyle | Lives of an hour or more | Became a Master Smith | Half of them within hours | Made a Masterwork sword | Of these before life level 25 |"); line("|---|---|---|---|---|---|");
        foreach (var g in lives.Where(l => l.PlayHours >= 1).GroupBy(l => l.Personality).OrderBy(g => g.Key)) { var smiths = g.Where(l => l.MasterSmithAt >= 0).Select(l => l.MasterSmithAt).Order().ToList(); var made = g.Count(l => l.MasterworkMadeAtLevel >= 0); line($"| {g.Key} | {g.Count()} | {Share(smiths.Count, g.Count())} | {(smiths.Count > 0 ? Num.F(smiths[smiths.Count / 2]) : "–")} | {Share(made, g.Count())} | {Share(g.Count(l => l.MasterworkMadeAtLevel is >= 0 and < 25), g.Count())} |"); }
        line(""); foreach (var q in Qualities) { var had = lives.Where(l => At(l, q) >= 0).Select(l => At(l, q)).Order().ToList(); line($"Lives that ever wore a {q} piece: {Share(had.Count, lives.Count)}{(had.Count > 0 ? $", half of them within {Num.F(had[had.Count / 2])} hours of play" : "")}."); line(""); }
    }

    public static readonly string[] Sources = ["gear found", "repairs of found gear", "gear made", "materials and crystals", "meat"];

    public static object Json(List<BotAgent> bots) => new
    {
        coinFrom = bots.GroupBy(b => b.Personality).ToDictionary(g => g.Key, g => Sources.ToDictionary(s => s, s => g.Sum(b => b.World.CoinFrom.GetValueOrDefault(s)))),
        lives = bots.SelectMany(b => b.World.GearLives).ToList(),
    };
}
