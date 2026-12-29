namespace Soulbound.Rules;

public enum Good { Weapon, Potion, Shard, Material }

/// <summary>What one character carries. All of it stays behind when the life ends.</summary>
public sealed class Wallet
{
    public double Coin { get; set; }
    public int[] Goods { get; } = new int[4];
    /// <summary>The weapon in hand: 1 is new, 0 is broken.</summary>
    public double WeaponCondition { get; set; } = 1;
    public int WeaponSteps { get; set; }
    public double PlayMinutesSinceQuest { get; set; }
    public int this[Good g] { get => Goods[(int)g]; set => Goods[(int)g] = value; }
}

public static class Economy
{
    public static readonly string[] CreatureTiers = ["lesser", "common", "elite", "champion", "calamity"];

    /// <summary>Coin one party member gets for a kill (Items tab: creature drops, split among the party).</summary>
    public static double CreatureCoin(EconomySpec s, string tier, int partySize) => s.CreatureCoin[tier] / Math.Max(1, partySize);
    /// <summary>Coin that somebody is handed is whole: 2.5 is 2 or 3, by luck, so that it comes to 2.5 over time. A whole amount throws no dice.</summary>
    public static int Whole(double coin, Random rng) { var whole = (int)Math.Floor(coin + 1e-9); var rest = coin - whole; return rest > 1e-9 && rng.NextDouble() < rest ? whole + 1 : whole; }

    /// <summary>50 to 300 by tier. ASSUMED: evenly spaced over tiers 1 to 5.</summary>
    public static double QuestCoin(EconomySpec s, int tier) =>
        s.QuestCoinRange[0] + (s.QuestCoinRange[1] - s.QuestCoinRange[0]) * (Math.Clamp(tier, 1, 5) - 1) / 4.0;

    /// <summary>10% of base price for a full repair, less for a partial one.</summary>
    public static double RepairCost(EconomySpec s, double basePrice, double condition) => s.RepairFraction * basePrice * (1 - Math.Clamp(condition, 0, 1));

    /// <summary>100 coin per hour at stage 1, rising to 400 at the apex. ASSUMED: evenly over the stages.</summary>
    public static double TargetCoinPerHour(EconomySpec s, int stage) =>
        s.TargetCoinPerHour[0] + (s.TargetCoinPerHour[1] - s.TargetCoinPerHour[0]) * (Math.Clamp(stage, 1, 7) - 1) / 6.0;

    public static double Anchor(GameConfig c, Good g) => g switch
    {
        Good.Weapon => c.Spec.Economy.PriceAnchors["weapon"],
        Good.Potion => c.Spec.Economy.PriceAnchors["potion"],
        Good.Shard => c.Spec.Economy.PriceAnchors["shard"],
        _ => c.Assumed.SharedWorld.Economy.MaterialBasePrice,
    };

    /// <summary>The Merchant League's faction step: supply and demand move a price, but it stays between half and double its listed value (Items tab). How fast it moves inside those limits (the exponent) is ASSUMED.</summary>
    public static double NextPrice(EconomySpec s, EconomyAssumed a, double price, double anchor, double demand, double supply)
    {
        if (demand + supply <= 0) return price;
        var ratio = Math.Max(demand, 1) / Math.Max(supply, 1);
        return anchor * Math.Clamp(Math.Pow(ratio, a.PriceExponent), s.PriceLimits[0], s.PriceLimits[1]);
    }
}

/// <summary>Goods a player has listed. The seller is paid only if the life that listed them is still going.</summary>
public sealed class Listing
{
    public required object Seller { get; init; }
    public required Action<double> Pay { get; init; }
    public int Quantity { get; set; }
}

/// <summary>One turning's market: base prices, player listings, NPC merchants, and a ledger of every coin made or removed.</summary>
public sealed class Market
{
    private static readonly Good[] AllGoods = Enum.GetValues<Good>();
    private readonly GameConfig _c;
    private readonly LinkedList<Listing>[] _listings = [new(), new(), new(), new()];
    private readonly double[] _demand = new double[4], _supply = new double[4], _dayDemand = new double[4], _recentDemand = new double[4], _dayLogPrice = new double[4];
    private int _daySteps;
    public double[] Price { get; }
    public int[] Listed { get; } = new int[4];
    public long[] PlayerSales { get; } = new long[4];
    public long[] NpcBought { get; } = new long[4];
    public long[] NpcSold { get; } = new long[4];
    public Dictionary<string, double> Minted { get; } = new();
    public Dictionary<string, double> Removed { get; } = new();
    /// <summary>Average price level of each real day: the geometric mean of price over anchor. 1 at the start.</summary>
    public List<double> Index { get; } = [1];
    public List<double[]> PriceHistory { get; } = [];

    public Market(GameConfig c)
    {
        _c = c;
        Price = AllGoods.Select(g => Economy.Anchor(c, g)).ToArray();
        PriceHistory.Add([.. Price]);
    }

    private EconomySpec Spec => _c.Spec.Economy;
    private EconomyAssumed Asm => _c.Assumed.SharedWorld.Economy;

    public void Mint(Wallet w, double coin, string source) { w.Coin += coin; Minted[source] = Minted.GetValueOrDefault(source) + coin; }
    public void Burn(Wallet w, double coin, string sink) { w.Coin -= coin; Removed[sink] = Removed.GetValueOrDefault(sink) + coin; }
    public void NoteRemoved(double coin, string sink) => Removed[sink] = Removed.GetValueOrDefault(sink) + coin;

    /// <summary>Buy one unit: from the cheapest player listing if there is one, otherwise from an NPC merchant at 100% of base price. False when the buyer cannot pay.</summary>
    public bool Buy(Wallet w, Good g, object buyer)
    {
        var i = (int)g; var ask = Price[i] * Asm.ListingFraction;
        var node = _listings[i].First;
        while (node is not null && ReferenceEquals(node.Value.Seller, buyer)) node = node.Next;
        if (node is not null)
        {
            if (w.Coin < ask) return false;
            w.Coin -= ask; w[g]++;
            var tax = ask * Spec.MarketTax; NoteRemoved(tax, "market tax");
            node.Value.Pay(ask - tax);
            Listed[i]--; PlayerSales[i]++;
            if (--node.Value.Quantity == 0) _listings[i].Remove(node);
        }
        else
        {
            if (w.Coin < Price[i]) return false;
            Burn(w, Price[i], "bought from NPCs"); w[g]++; NpcSold[i]++;
        }
        _demand[i]++;
        return true;
    }

    /// <summary>Sell units: list them for other players while the market has room, and sell the rest to an NPC merchant at 40% of base price.</summary>
    public void Sell(Wallet w, Good g, int quantity, object seller, Action<double> pay)
    {
        if (quantity <= 0) return;
        var i = (int)g; w[g] -= quantity; _supply[i] += quantity;
        var room = (int)Math.Max(1, _recentDemand[i] * Asm.ListingDaysOfDemand) - Listed[i];
        var list = Math.Clamp(room, 0, quantity);
        if (list > 0) { _listings[i].AddLast(new Listing { Seller = seller, Pay = pay, Quantity = list }); Listed[i] += list; }
        var rest = quantity - list;
        if (rest > 0) { Mint(w, rest * Price[i] * Spec.SellToNpcFraction, "sold to NPCs"); NpcBought[i] += rest; }
    }

    /// <summary>The faction step, once per in-game day: new base prices from the demand and supply since the last one.</summary>
    public void FactionStep()
    {
        foreach (var g in AllGoods)
        {
            var i = (int)g;
            Price[i] = Economy.NextPrice(Spec, Asm, Price[i], Economy.Anchor(_c, g), _demand[i], _supply[i]);
            _dayDemand[i] += _demand[i]; _dayLogPrice[i] += Math.Log(Price[i]); _demand[i] = 0; _supply[i] = 0;
        }
        _daySteps++;
    }

    /// <summary>The end of a real day: note its average prices, and how much was bought, which sets how much players will list tomorrow.</summary>
    public void CloseDay()
    {
        var average = AllGoods.Select(g => _daySteps == 0 ? Price[(int)g] : Math.Exp(_dayLogPrice[(int)g] / _daySteps)).ToArray();
        PriceHistory.Add(average);
        Index.Add(Math.Exp(AllGoods.Average(g => Math.Log(average[(int)g] / Economy.Anchor(_c, g)))));
        foreach (var g in AllGoods) { var i = (int)g; _recentDemand[i] = _dayDemand[i]; _dayDemand[i] = 0; _dayLogPrice[i] = 0; }
        _daySteps = 0;
    }

    /// <summary>In-game weeks in one real day: 1,440 real minutes over 7 in-game days of 40 minutes each, about 5.1.</summary>
    public static double InGameWeeksPerRealDay(TimeConfig t) => 1440 / (7 * t.InGameDayRealMinutes);

    /// <summary>The fastest price rise over any 7 real days, as a rate per in-game week.</summary>
    public double WorstWeeklyInflation()
    {
        const int span = 7; var worst = double.NegativeInfinity;
        for (var d = span; d < Index.Count; d++) worst = Math.Max(worst, Math.Pow(Index[d] / Index[d - span], 1 / (span * InGameWeeksPerRealDay(_c.Spec.Time))) - 1);
        return double.IsNegativeInfinity(worst) ? 0 : worst;
    }
}
