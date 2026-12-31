using Soulbound.Rules;
using Soulbound.Sim;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

public class SharedWorldTests
{
    private static SharedWorldAssumed Asm => Config.Assumed.SharedWorld;

    private static (SharedWorld World, List<BotAgent> Bots) Play(int seed, int count, int days, WorldSwitches? on = null)
    {
        var bots = BotFactory.Build(Content, seed, count, shares: Asm.MixSpecShares);
        var world = new SharedWorld(Content, days, on); world.Run(bots, seed);
        return (world, bots);
    }

    private static LifeState Grown(string race, int stage, int level)
    {
        var l = NewLife(race); l.Stage = stage; l.LifeLevel = level; l.Hp = LifeEngine.Derive(l).MaxHp; return l;
    }

    // ---- economy

    [Fact]
    public void CoinSourcesAndSinksMatchTheItemsTab()
    {
        var e = Spec.Economy;
        Assert.Equal([1, 2.5, 10, 40, 250], Economy.CreatureTiers.Select(t => Economy.CreatureCoin(e, t, 1)));
        Assert.Equal(40.0 / 3, Economy.CreatureCoin(e, "champion", 3), 9);           // split among the party
        Assert.Equal([50.0, 300.0], new[] { Economy.QuestCoin(e, 1), Economy.QuestCoin(e, 5) });
        Assert.Equal(10, Economy.RepairCost(e, 100, 0), 9);                          // 10% of base price for a full repair
        Assert.Equal(5, Economy.RepairCost(e, 100, 0.5), 9);
        Assert.Equal([100.0, 10.0, 15.0], new[] { Good.Weapon, Good.Potion, Good.Shard }.Select(g => Economy.Anchor(Config, g)));
        Assert.Equal([100.0, 400.0], new[] { Economy.TargetCoinPerHour(e, 1), Economy.TargetCoinPerHour(e, 7) });
    }

    [Fact]
    public void AnNpcMerchantSellsAtFullPriceAndBuysAtFortyPercent()
    {
        var m = new Market(Config); var w = new Wallet { Coin = 100 }; var me = new object();
        Assert.True(m.Buy(w, Good.Weapon, me)); Assert.Equal(0, w.Coin, 9);
        Assert.False(m.Buy(w, Good.Potion, me));                                     // no coin, no sale
        w[Good.Weapon] = 3; m.Sell(w, Good.Weapon, 3, me, _ => { });                 // one is listed, two go to the NPC
        Assert.Equal(80, w.Coin, 9); Assert.Equal(1, m.Listed[(int)Good.Weapon]);
    }

    [Fact]
    public void ASaleBetweenPlayersPaysFivePercentTaxAndKeepsTheRest()
    {
        var m = new Market(Config); var seller = new Wallet { [Good.Weapon] = 1 }; var buyer = new Wallet { Coin = 100 };
        m.Sell(seller, Good.Weapon, 1, seller, c => seller.Coin += c);
        Assert.True(m.Buy(buyer, Good.Weapon, buyer));
        Assert.Equal(90, 100 - buyer.Coin, 9);                                       // listed at 90% of base
        Assert.Equal(90 * 0.95, seller.Coin, 9); Assert.Equal(90 * 0.05, m.Removed["market tax"], 9);
    }

    [Fact]
    public void SupplyAndDemandMoveAPriceBetweenHalfAndDoubleItsListedValue()
    {
        double Next(double price, double demand, double supply) => Economy.NextPrice(Spec.Economy, Config.Assumed.SharedWorld.Economy, price, 100, demand, supply);
        Assert.InRange(Next(100, 20, 10), 101, 199); Assert.InRange(Next(100, 10, 20), 51, 99);
        Assert.Equal(200, Next(100, 1e6, 1), 9); Assert.Equal(50, Next(100, 1, 1e6), 9);
        Assert.Equal(100, Next(170, 5, 5), 9);    // back to the listed value when they match
        Assert.Equal(170, Next(170, 0, 0), 9);    // no trade, no change
    }

    [Fact]
    public void ADayIsTheAverageOfItsFactionSteps()
    {
        var m = new Market(Config); var w = new Wallet { Coin = 1e6 };
        for (var i = 0; i < 50; i++) m.Buy(w, Good.Weapon, w);
        m.FactionStep(); var high = m.Price[0]; m.FactionStep(); m.CloseDay();
        Assert.True(high > 100); Assert.Equal(high, m.PriceHistory[1][0], 9); Assert.True(m.Index[1] > 1);
        m.CloseDay(); Assert.Equal(high, m.PriceHistory[2][0], 9);
    }

    [Fact]
    public void ARealDayHoldsAboutFiveInGameWeeks() => Assert.Equal(1440.0 / 280, Market.InGameWeeksPerRealDay(Spec.Time), 9);

    [Fact]
    public void EveryCoinIsAccountedFor()
    {
        var (world, bots) = Play(3, 60, 12);
        var made = world.Market.Minted.Values.Sum() - world.Market.Removed.Values.Sum();
        Assert.True(world.Market.Minted.Values.Sum() > 1000);
        // Sales whose listing is still unsold hold no coin, so what was made and not removed is exactly what is held.
        Assert.Equal(made, bots.Sum(b => b.World.Wallet.Coin), 3);
        Assert.All(bots, b => { Assert.True(b.World.Wallet.Coin >= -1e-6); Assert.All(b.World.Wallet.Goods, g => Assert.True(g >= 0)); });
    }

    // ---- player versus player

    [Fact]
    public void ZonesFollowTheMap()
    {
        Assert.Equal(Zone.Sanctuary, Pvp.ZoneOf(Config, Content.Regions["sunfields"], 89, 90));
        Assert.Equal(Zone.Wilds, Pvp.ZoneOf(Config, Content.Regions["magma_rift"], 10, 90));
        Assert.Equal(Zone.Contested, Pvp.ZoneOf(Config, Content.Regions["magma_rift"], 89, 90));   // boss lairs during Dusk
    }

    [Fact]
    public void FledglingsAreProtectedUntilTenLevelsFiveDaysOrTheirFirstAttack()
    {
        var l = NewLife(); Assert.True(Pvp.IsProtected(Config, l));
        l.LifeLevel = 10; Assert.False(Pvp.IsProtected(Config, l)); l.LifeLevel = 1;
        l.PlayMinutes = 200; Assert.False(Pvp.IsProtected(Config, l)); l.PlayMinutes = 0;
        l.AttackedAPlayer = true; Assert.False(Pvp.IsProtected(Config, l));
    }

    [Fact]
    public void KillingAMuchWeakerPlayerEarnsNothingAndIsCruel()
    {
        Assert.True(Pvp.IsMuchWeaker(Config, Grown("human", 4, 30), Grown("human", 2, 12)));
        Assert.True(Pvp.IsMuchWeaker(Config, Grown("human", 2, 18), Grown("human", 1, 8)));
        Assert.False(Pvp.IsMuchWeaker(Config, Grown("human", 3, 21), Grown("human", 2, 12)));
        Assert.False(Pvp.EarnsRewards(true, false, false)); Assert.Equal(0, Pvp.LootFraction(Config, Zone.Contested, true, false));
        Assert.True(Pvp.CrueltyFor(Config, true, false, false, Zone.Wilds) > 0); Assert.Equal(0, Pvp.CrueltyFor(Config, false, false, false, Zone.Wilds));
    }

    [Fact]
    public void LootFollowsTheZone()
    {
        Assert.Equal(0.5, Pvp.LootFraction(Config, Zone.Wilds, false, false)); Assert.Equal(1, Pvp.LootFraction(Config, Zone.Contested, false, false));
        Assert.Equal(0, Pvp.LootFraction(Config, Zone.Sanctuary, false, false));
    }

    [Fact]
    public void KillingAVowKeeperCostsFarMoreKarmaButLessInContestedGround()
    {
        var wilds = Pvp.CrueltyFor(Config, false, true, false, Zone.Wilds);
        Assert.True(wilds >= 5 * Pvp.CrueltyFor(Config, true, false, false, Zone.Wilds));
        Assert.True(Pvp.CrueltyFor(Config, false, true, false, Zone.Contested) < wilds);
        Assert.False(Pvp.EarnsRewards(false, true, false)); Assert.False(Pvp.EarnsRewards(false, true, true));
    }

    [Fact]
    public void AStrongPlayerBeatsAWeakOneAndSeesItComing()
    {
        var strong = Grown("human", 4, 40); var weak = Grown("human", 1, 3);
        Assert.True(Pvp.PredictHpLeft(Content, strong, weak) > 0.7); Assert.True(Pvp.PredictHpLeft(Content, weak, strong) < 0);
        var r = Pvp.Fight(Content, new DuelSide { Life = strong }, new DuelSide { Life = weak }, new Random(1));
        Assert.True(r.DefenderDied); Assert.True(strong.AttackedAPlayer); Assert.False(weak.AttackedAPlayer);
    }

    [Fact]
    public void AnEvenPlayerFightLastsLongEnoughToReact()
    {
        // The Numbers tab asks for 10 to 15 seconds. Recorded at level 15: longer with only basic attacks. Update this when the design or the constants change.
        double Seconds(string? skill)
        {
            LifeState Make() { var l = Grown("human", 2, 15); if (skill is not null) l.Skills[skill] = new SkillState { Id = skill }; l.Motes = LifeEngine.Derive(l).MaxMotes; return l; }
            var t = Enumerable.Range(0, 201).Select(i => Pvp.Fight(Content, new DuelSide { Life = Make() }, new DuelSide { Life = Make() }, new Random(i)).Seconds).Order().ToList();
            return t[100];
        }
        Assert.Equal(24, Seconds(null)); Assert.Equal(14, Seconds("ember_touch"));
    }

    [Fact]
    public void AVowKeeperWhoOnlyDefendsKeepsTheVowAndOneWhoStrikesLosesIt()
    {
        var calm = Grown("human", 2, 15); calm.VowKeeper = true; var foe = Grown("human", 2, 15);
        Pvp.Fight(Content, new DuelSide { Life = foe }, new DuelSide { Life = calm, WillNotHarm = true, FleeBelowHp = 1 }, new Random(4));
        Assert.True(calm.VowKeeper); Assert.False(calm.Oathbreaker); Assert.Equal(LifeEngine.Derive(foe).MaxHp, foe.Hp, 6);
        var liar = Grown("human", 2, 15); liar.VowKeeper = true;
        Pvp.Fight(Content, new DuelSide { Life = liar }, new DuelSide { Life = Grown("human", 2, 15) }, new Random(4));
        Assert.False(liar.VowKeeper); Assert.True(liar.Oathbreaker);
    }

    [Fact]
    public void RepeatedKillsRaiseABounty() => Assert.Equal([0, 0, 1, 1, 2, 5], new[] { 0, 2, 3, 5, 6, 60 }.Select(k => Pvp.BountyTier(Config, k)));

    // ---- karma

    [Fact]
    public void MercyLeansTheDrawToSpiritsAndHumanoidsAndCrueltyToMonsters()
    {
        Assert.True(Pvp.RaceWeight(Config, "spirit", 500, 0) > 1.5); Assert.Equal(1, Pvp.RaceWeight(Config, "monster", 500, 0));
        Assert.True(Pvp.RaceWeight(Config, "monster", 0, 500) > 1.5); Assert.Equal(1, Pvp.RaceWeight(Config, "humanoid", 0, 500));
        Assert.Equal(1, Pvp.RaceWeight(Config, "spirit", 0, 0), 9);
        Assert.Equal(Pvp.RaceWeight(Config, "monster", 0, 500), Pvp.RaceWeight(Config, "monster", 5000, 500));   // mercy never cancels cruelty
    }

    // ---- the whole world

    [Fact]
    public void TheSameSeedReplaysTheSameSharedWorld()
    {
        string Text() { var (w, b) = Play(5, 40, 8); return WorldReport.Build(Content, w, b).Markdown + string.Join("\n", w.Attacks) + string.Join("\n", b.SelectMany(x => x.World.Lives)); }
        Assert.Equal(Text(), Text());
    }

    [Fact]
    public void WithEverySystemOffTheSharedWorldPlaysExactlyLikePhaseOne()
    {
        var (_, shared) = Play(6, 24, 8, new WorldSwitches(false, false, false, false, false, false, false, false));
        var alone = BotFactory.Build(Content, 6, 24, shares: Asm.MixSpecShares); var sim = new Simulator(Content, 8);
        foreach (var b in alone) sim.Run(b);
        Assert.Equal(alone.SelectMany(b => b.Lives).Select(l => (l.BotId, l.RaceId, l.LifeLevel, l.Essence, l.PlayHours, l.End)), shared.SelectMany(b => b.Lives).Select(l => (l.BotId, l.RaceId, l.LifeLevel, l.Essence, l.PlayHours, l.End)));
    }

    [Fact]
    public void NobodyIsAttackedWhileProtectedAndNoVowKeeperEverAttacks()
    {
        var (world, bots) = Play(7, 120, 20);
        Assert.NotEmpty(world.Attacks);
        Assert.DoesNotContain(world.Attacks, a => a.Zone == "Sanctuary");
        Assert.DoesNotContain(world.Attacks, a => a.Attacker is not ("griefer" or "fighter"));
        Assert.All(bots.SelectMany(b => b.World.Lives).Where(l => l.Vow), l => { Assert.Equal(0, l.PlayerKills); Assert.False(l.Oathbreaker); });
        Assert.All(bots, b => Assert.Equal(b.Lives.Count, b.World.Lives.Count));
    }

    // ---- gear

    [Fact]
    public void GearIsFoundWornMadeAndSold()
    {
        var (_, bots) = Play(3, 60, 20); var lives = bots.SelectMany(b => b.World.GearLives).ToList(); Assert.Equal(bots.Sum(b => b.Lives.Count), lives.Count);
        double From(string what) => bots.Sum(b => b.World.CoinFrom.GetValueOrDefault(what)); Assert.All(new[] { "gear found", "gear made", "materials and crystals", "meat" }, what => Assert.True(From(what) > 0, what)); Assert.True(From("repairs of found gear") < 0);
        Assert.Contains(lives, l => l.FineAt >= 0); Assert.All(lives, l => Assert.True(l.FineAt <= l.PlayHours && l.FightsBroken <= l.Fights));
        // Whoever has no hands, or claws of their own, never got a sword.
        Assert.All(bots.Where(b => !Outfit.CanHold(b.Life)), b => Assert.Null(b.Life.Belongings!.Main));
    }

    [Fact]
    public void WhoeverIsSparedLeavesOnlyCoin()
    {
        var (world, bots) = Play(3, 1, 1); var bot = bots[0]; var own = bot.Life.Belongings!; var w = bot.World; Foe Some(string id) => new() { Def = Content.Creatures[id], Level = 1, Lf = 1, Hp = 1, MaxHp = 100 };
        (int, int, int, int, int, double) Things() => (w.Wallet[Good.Material], w.Wallet[Good.Shard], w.Gear.Units.Values.Sum(), own.Bag.Count, own.Goods.Values.Sum(), w.CoinFrom.Values.Sum()); double Earned() => w.CoinEarnedByStage.Sum();
        var before = Things(); var coin = Earned(); for (var i = 0; i < 50; i++) world.OnSpared(bot, [Some("bandit"), Some("dire_boar")], 1); Assert.Equal(before, Things()); Assert.Equal(50 * Spec.Economy.CreatureCoin["lesser"] / 2.0, Earned() - coin, 6);
        world.OnKills(bot, [.. Enumerable.Repeat(Some("dire_boar"), 50)], 1); Assert.NotEqual(before, Things());
    }

    [Fact]
    public void WithoutGearTheWorldIsWhatItWas()
    {
        var (_, bots) = Play(3, 20, 5, new WorldSwitches(Gear: false)); Assert.All(bots, b => { Assert.Null(b.Life.Belongings); Assert.Empty(b.World.CoinFrom); Assert.Empty(b.World.GearLives); });
        Assert.False(new SharedWorld(Content, 1, new WorldSwitches(Economy: false)).On.Gear);   // no coin, no trade in gear
    }

    // ---- people

    [Fact]
    public void BotsDoQuestsStandWellWithTheTownAndPayForLessons()
    {
        var (world, bots) = Play(3, 60, 20);
        Assert.Contains(bots, b => b.Life.Quests.Done.Keys.Any(id => _quests.Contains(id))); Assert.Contains(bots, b => Reputation.Of(b.Life, Reputation.TownRuler) >= Content.Factions.Rules.Trusted);
        Assert.Equal(bots.Sum(b => b.World.Lessons) * (double)Content.Factions.Rules.LessonCoin, world.Market.Removed["lessons"], 6); Assert.True(bots.Sum(b => b.World.Lessons) > 0);
    }
    private static readonly HashSet<string> _quests = [.. Content.Quests.Quests.Where(q => !q.Small).Select(q => q.Id)];

    [Fact]
    public void WithoutPeopleNobodyIsKnownOrTaught()
    {
        var (world, bots) = Play(3, 20, 5, new WorldSwitches(People: false)); Assert.False(world.Market.Removed.ContainsKey("lessons")); Assert.True(world.Market.Minted["quests"] > 0);
        Assert.All(bots, b => { Assert.Empty(b.Life.Quests.Done); Assert.All(b.Life.Standings.Values, s => Assert.Equal(0, s.Changed)); });
        Assert.False(new SharedWorld(Content, 1, new WorldSwitches(Economy: false)).On.People);
    }

    [Fact]
    public void ALandPaysForThreeBountiesAWeekAndForItsBossOnce()
    {
        var (world, bots) = Play(3, 1, 1); var bot = bots[0]; var l = bot.Life; l.Standings["slayers_lodge"].Now = 0; double Paid() => world.Market.Minted.GetValueOrDefault("bounties"); var had = Paid();
        List<Foe> Some(string id, int n) => [.. Enumerable.Range(0, n).Select(_ => Combat.MakeFoe(Content, Content.Creatures[id], 1))]; world.OnKills(bot, Some("knight", 2), 1); Assert.Equal(had, Paid());
        l.ClockMinutes += Content.Quests.Bounties.Days * Spec.Time.InGameDayRealMinutes; world.OnKills(bot, Some("wyvern", 1), 1); world.OnKills(bot, Some("fire_drake", 5), 1); Assert.Equal(had + 175 + 2 * 50, Paid()); world.OnKills(bot, Some("ashen_wyrm", 2), 1); Assert.Equal(had + 275 + 300, Paid());
        l.ClockMinutes += Content.Quests.Bounties.Days * Spec.Time.InGameDayRealMinutes; world.OnSpared(bot, Some("fire_drake", 5), 1); world.OnKills(bot, Some("ashen_wyrm", 1), 1); Assert.Equal(had + 575 + 150, Paid());
        (world, bots) = Play(3, 1, 1, new WorldSwitches(Bounties: false)); world.OnKills(bots[0], Some("wyvern", 1), 1); Assert.Equal(0, Paid());
    }

    [Fact]
    public void ATownIsOnlySavedAsOftenAsRaidsCome()
    {
        var (world, bots) = Play(3, 1, 1); var l = bots[0].Life; var ruler = l.Standings[Reputation.TownRuler]; ruler.Now = 0; l.ClockMinutes += 1000;
        world.OnTownDefended(bots[0]); world.OnTownDefended(bots[0]); Assert.Equal(15, ruler.Now);
        l.ClockMinutes += Content.Quests.Rules.Raids.EveryDays * Spec.Time.InGameDayRealMinutes; world.OnTownDefended(bots[0]); Assert.Equal(30, ruler.Now);
    }

    [Fact]
    public void EveryCoinAndMinuteHasAPlaceInTheTables()
    {
        var (_, bots) = Play(3, 60, 20);
        foreach (var w in bots.Select(b => b.World))
            for (var s = 0; s < 8; s++) { Assert.Equal(w.CoinEarnedByStage[s], w.CoinSources.Values.Sum(r => r[s]), 4); Assert.Equal(w.PlayMinutesByStage[s], w.MinutesByAction.Values.Sum(r => r[s]), 4); }
    }

    [Fact]
    public void AStrongFoeThatIsGoneIsNotFoughtAgainUntilItIsBack()
    {
        Dictionary<string, double> Fights(double elite, double champion, out HashSet<string> noted)
        {
            var content = ContentSet.Load(DataDir); content.Config.Assumed.Trials.EliteReturnMinutes = elite; content.Config.Assumed.Trials.ChampionReturnMinutes = champion;   // a fresh copy, so no other test sees the change
            var bots = BotFactory.Build(content, 3, 60, shares: Asm.MixSpecShares); new SharedWorld(content, 20).Run(bots, 3);
            noted = bots.SelectMany(b => b.BackAt.Keys).Select(k => content.Creatures[k.Kind].Tier).ToHashSet();
            return bots.SelectMany(b => b.World.FightsByTier).GroupBy(f => f.Key).ToDictionary(g => g.Key, g => g.Sum(f => f.Value.Sum()));
        }
        var before = Fights(0, 0, out var none); var after = Fights(30, 0, out var elites); Fights(0, 60, out var champions);
        Assert.Empty(none); Assert.Equal(["elite"], elites); Assert.DoesNotContain("elite", champions);
        Assert.True(before["elite"] > 0); Assert.True(after["elite"] < before["elite"] / 2, $"{after["elite"]} elites fought, {before["elite"]} without the trial");
    }

    // ---- companions

    private static LifeState Tamer(int level, bool vow = false)
    {
        var l = Grown("human", 2, level); l.Skills["animal_taming"] = new SkillState { Id = "animal_taming" }; l.VowKeeper = vow;
        var kind = Content.Creatures["dire_boar"]; var luck = new Random(1); for (var i = 0; l.Pack.Companions.Count == 0; i++) l.Pack.Tame($"boar {i}", kind, level, luck);
        return l;
    }

    private static (FightResult Fight, CompanionTally Beside) Hunt(LifeState l, bool beside, int seed)
    {
        l.Hp = LifeEngine.Derive(l).MaxHp; foreach (var b in l.Pack.Companions) { l.Pack.Revive(b, 1); b.Health = 1; }
        var foe = Combat.MakeFoe(Content, Content.Creatures["cave_bear"], l.LifeLevel);
        var o = new FightOptions { Region = Content.Regions["underdeep"], Beasts = beside ? l.Pack : null };
        return (Combat.Fight(Content, l, [foe], o, new Random(seed)), o.Beside);
    }

    [Fact]
    public void ACompanionShortensFightsAndTakesSomeOfTheBlows()
    {
        var l = Tamer(20); var alone = Enumerable.Range(0, 40).Select(i => Hunt(l, false, i)).ToList(); var beside = Enumerable.Range(0, 40).Select(i => Hunt(l, true, i)).ToList();
        Assert.All(alone, r => Assert.Equal(0, r.Beside.Damage)); Assert.All(beside, r => { Assert.True(r.Beside.Damage > 0); Assert.Contains("animal_taming", r.Fight.SkillUses.Keys); });
        Assert.True(beside.Average(r => r.Fight.Seconds) < alone.Average(r => r.Fight.Seconds)); Assert.True(beside.Average(r => r.Fight.DamageTaken) < alone.Average(r => r.Fight.DamageTaken));
        Assert.True(Combat.PredictHpFraction(Content, l, Content.Creatures["cave_bear"], 20, 1, beasts: l.Pack) > Combat.PredictHpFraction(Content, l, Content.Creatures["cave_bear"], 20, 1));
    }

    [Fact]
    public void ACompanionOfAVowKeeperHurtsNobody() => Assert.Equal(0, Hunt(Tamer(20, vow: true), true, 1).Beside.Damage);

    [Fact]
    public void BotsFindCompanionsAndNobodyDoesWithoutThem()
    {
        var (_, with) = Play(3, 60, 20); var (_, without) = Play(3, 60, 20, new WorldSwitches(Companions: false));
        double Sum(List<BotAgent> bots, string what) => bots.Sum(b => b.World.Beasts.GetValueOrDefault(what));
        Assert.True(Sum(with, "tamed") > 0); Assert.True(Sum(with, "tamed") <= Sum(with, "asked to follow")); Assert.True(Sum(with, "asked to follow") <= Sum(with, "befriended"));
        Assert.True(Sum(with, "fights beside") > 0); Assert.All(without, b => Assert.Empty(b.World.Beasts));
    }

    // ---- kinds of hazards

    [Fact]
    public void AHazardIsOneOfItsRegionsKindsAndASkillMakesItMilder()
    {
        var bots = BotFactory.Build(Content, 5, 1, shares: Asm.MixSpecShares); var world = new SharedWorld(Content, 1); var bot = bots[0]; world.Run(bots, 5);
        var ash = Content.Regions["ashlands"]; var full = Spec.EnvironmentalDangers.DamageFractionOfMaxHp[ash.DangerTier - 1]; bot.World.Hazards.Clear();
        foreach (var id in new[] { "fire_resistance" }) bot.Life.Skills.Remove(id);
        for (var i = 0; i < 50; i++) Assert.Equal(full, world.HazardShare(bot, ash, ash.DangerTier));
        Assert.Equal(["falling_embers", "heat"], bot.World.Hazards.Keys.Order());
        bot.Life.Skills["fire_resistance"] = new SkillState { Id = "fire_resistance", LastUsedMinute = bot.Life.ClockMinutes };
        Assert.Equal(full * Spec.Hazards.ResistanceMultiplier, world.HazardShare(bot, ash, ash.DangerTier)!.Value, 9); Assert.Equal(1, bot.World.Hazards["resisted"]);
        Assert.Null(new SharedWorld(Content, 1, new WorldSwitches(HazardKinds: false)).HazardShare(bot, ash, ash.DangerTier));
    }
}
