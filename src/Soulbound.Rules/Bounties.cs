namespace Soulbound.Rules;

/// <summary>What the bounty board pays for, and how much of it there is.</summary>
public sealed class BountyRules
{
    /// <summary>The board is made anew after so many days, and holds at most so many Elites and Champions each time. The boss of the land stands beside them.</summary>
    public int Days { get; set; }
    public int Most { get; set; }
    /// <summary>They are drawn from so many of the groups that live nearest to the town and that this life was never paid for.</summary>
    public int Nearest { get; set; }
    /// <summary>In coin, by the tier of the creature.</summary>
    public Dictionary<string, int> Coin { get; set; } = new();
    /// <summary>Whoever is Trusted by this faction gets so much more.</summary>
    public string Hunters { get; set; } = "";
    public double More { get; set; }
    /// <summary>Nobody pays for the death of these.</summary>
    public string[] NotOf { get; set; } = [];
}

/// <summary>A target this life has taken on, by the number of its <see cref="WorldGroup"/>.</summary>
public sealed class Bounty
{
    public required int Target { get; init; }
    public required string Town { get; init; }
    /// <summary>The week of the board it came from.</summary>
    public int Week { get; init; }
    public bool Done { get; internal set; }
    /// <summary>It stays known, because the same target is never paid for twice in a life.</summary>
    public bool Paid { get; internal set; }
}

public enum BountyUse { Done, NotOnBoard, NotHere, Standing }

/// <summary>Who lives around each town that somebody would pay for. It follows from the world's seed; only whether a group stands there now is asked anew each time.</summary>
public sealed class BountyGround(ContentSet content, WorldGround ground, WorldLife life, Func<int, bool> stands)
{
    private readonly Dictionary<string, (List<WorldGroup> Strong, WorldGroup? Boss)> _of = [];
    private readonly Dictionary<int, WorldGroup> _all = [];

    private (List<WorldGroup> Strong, WorldGroup? Boss) In(string town)
    {
        if (_of.TryGetValue(town, out var known)) return known; var land = content.Lands.Lands.Find(l => l.Areas[0] == town); var rules = content.Quests.Bounties; List<WorldGroup> strong = []; WorldGroup? boss = null;
        if (land is not null && ground.Places.FirstOrDefault(p => p.Kind == PlaceKind.Haven && p.Land == land.Id) is { } haven)
        {
            double Off(WorldGroup g) => (g.X - haven.X) * (g.X - haven.X) + (g.Z - haven.Z) * (g.Z - haven.Z);
            foreach (var g in life.Groups) { if (g.Land != land.Id) continue; var who = content.Creatures[g.Creature]; if (g.Creature == land.Boss) boss = g; else if (who.Tier != "calamity" && rules.Coin.ContainsKey(who.Tier) && !rules.NotOf.Contains(who.Family)) strong.Add(g); }
            strong = [.. strong.OrderBy(Off).ThenBy(g => g.Number)];
        }
        foreach (var g in strong) _all[g.Number] = g; if (boss is not null) _all[boss.Number] = boss; return _of[town] = (strong, boss);
    }

    /// <summary>Everybody there is a price on in the land of this town, the nearest first.</summary>
    public IReadOnlyList<WorldGroup> Strong(string town) => In(town).Strong;
    public WorldGroup? Boss(string town) => In(town).Boss;
    /// <summary>The group a bounty is on. Null if this world has no such group.</summary>
    public WorldGroup? Find(string town, int number) { In(town); return _all.GetValueOrDefault(number); }
    /// <summary>Whether the whole group is where it lives.</summary>
    public bool Stands(int number) => stands(number);
}

/// <summary>The bounty board. The Merchant League runs it in every town: it shows strong creatures that live in the land anyway, and the clerk pays once for each of them in a life.</summary>
public static class Bounties
{
    public static int Week(LifeState l) => Math.Max(0, l.Quests.BoardDay) / l.Content.Quests.Bounties.Days;
    public static bool IsBoss(LifeState l, WorldGroup g) => l.Content.Creatures[g.Creature].Tier == "calamity";
    public static WorldGroup? Target(LifeState l, Bounty b) => l.Towns.Wanted?.Find(b.Town, b.Target);

    /// <summary>
    /// What hangs on the board of a town now: the same draw for everybody in this world, less what this life took on or was paid for. A group that somebody has just beaten isn't on it, and the next of the draw is.
    /// </summary>
    public static IReadOnlyList<WorldGroup> On(LifeState l, string town)
    {
        if (l.Towns.Wanted is not { } ground || l.World is not { } world) return []; var r = l.Content.Quests.Bounties; var week = Week(l); var own = l.Towns.Bounties;
        var now = own.Values.Where(b => b.Town == town && b.Week == week).Select(b => b.Target).ToHashSet(); var draw = $"bounty.{town}.{week}";
        var pool = ground.Strong(town).Where(g => !own.ContainsKey(g.Number) || now.Contains(g.Number)).Take(r.Nearest).OrderBy(g => SeedDraw.Bits(world.Seed, draw, g.Number)).ThenBy(g => g.Number);
        var left = r.Most - ground.Strong(town).Count(g => now.Contains(g.Number)); List<WorldGroup> list = [.. pool.Where(g => !own.ContainsKey(g.Number) && ground.Stands(g.Number)).Take(Math.Max(0, left))];
        if (ground.Boss(town) is { } boss && !own.ContainsKey(boss.Number) && ground.Stands(boss.Number)) list.Add(boss); return list;
    }

    /// <summary>What the clerk pays for it today.</summary>
    public static int CoinFor(LifeState l, WorldGroup g)
    {
        var r = l.Content.Quests.Bounties; var coin = r.Coin[l.Content.Creatures[g.Creature].Tier]; return Reputation.TierOf(l, r.Hunters) >= Tier.Trusted ? (int)Math.Round(coin * (1 + r.More), MidpointRounding.AwayFromZero) : coin;
    }

    /// <summary>The clerk of a town, or whoever has taken their place.</summary>
    public static PersonDef Clerk(LifeState l, string town) => People.Now(l, l.Content.People.ById.Values.First(p => p.Role == "bounty_clerk" && p.Home == town).Id);

    public static BountyUse MayTake(LifeState l, string town, WorldGroup g) => !On(l, town).Contains(g) ? BountyUse.NotOnBoard : !People.Speaks(l, Clerk(l, town)) ? BountyUse.Standing : BountyUse.Done;

    /// <summary>What is still to be done or to be paid, in the order of their numbers.</summary>
    public static IEnumerable<Bounty> Held(LifeState l) => l.Towns.Bounties.Values.Where(b => !b.Paid);

    internal static void Check(ContentSet c, List<string> errs)
    {
        var r = c.Quests.Bounties; if (r.Days < 1 || r.Most < 1 || r.Nearest < r.Most) errs.Add("bounties: the board needs days, a number of targets and more to draw from"); if (!c.Factions.Factions.Exists(f => f.Id == r.Hunters)) errs.Add($"bounties: unknown faction '{r.Hunters}'");
        foreach (var tier in r.Coin.Keys) if (!c.Creatures.Values.Any(x => x.Tier == tier)) errs.Add($"bounties: unknown tier '{tier}'"); if (!r.Coin.ContainsKey("calamity")) errs.Add("bounties: nobody pays for a boss");
        foreach (var family in r.NotOf) if (!c.Creatures.Values.Any(x => x.Family == family)) errs.Add($"bounties: unknown family '{family}'");
        foreach (var town in c.People.Towns.Towns.Select(t => t.Id).Append(People.TownHome)) if (!c.People.ById.Values.Any(p => p.Role == "bounty_clerk" && p.Home == town)) errs.Add($"bounties: nobody pays in {town}");
    }
}

public enum BountyNews { Done, Lost }

public sealed partial class LiveCombat
{
    /// <summary>A target the player took on has fallen, or somebody else was faster.</summary>
    public event Action<Bounty, BountyNews>? BountyMoved;

    public BountyUse TakeBounty(string town, WorldGroup g)
    {
        if (Bounties.MayTake(Life, town, g) is not BountyUse.Done and var why) return why; Life.Towns.Bounties[g.Number] = new Bounty { Target = g.Number, Town = town, Week = Bounties.Week(Life) }; return BountyUse.Done;
    }

    /// <summary>Hand it back. It costs nothing, and it is on the board again as long as that week lasts.</summary>
    public bool GiveUp(Bounty b) => b is { Done: false, Paid: false } && Life.Towns.Bounties.Remove(b.Target);

    /// <summary>Every clerk pays for every board. Returns the coin.</summary>
    public int Collect(PersonDef clerk, Bounty b)
    {
        if (clerk.Role != "bounty_clerk" || b is not { Done: true, Paid: false } || !Life.Towns.Bounties.ContainsValue(b) || !People.Speaks(Life, clerk) || Life.Belongings is not { } own || Bounties.Target(Life, b) is not { } g) return 0;
        var coin = Bounties.CoinFor(Life, g); own.Coin += coin; b.Paid = true; return coin;
    }

    /// <summary>One of a wild group is out of it, by the player's doing: beaten, let go, or a friend now.</summary>
    private void BountyGone(Foe foe) { if (foe.Herd is { } n && Life.Towns.Bounties.TryGetValue(n, out var b) && !b.Done) { b.Done = true; BountyMoved?.Invoke(b, BountyNews.Done); } }

    /// <summary>One of a wild group is gone from the land. If the player had no part in it, nobody pays them, and the board shows another.</summary>
    public void Fell(Foe foe)
    {
        if (foe.Herd is not { } n || !Life.Towns.Bounties.TryGetValue(n, out var b) || b.Done) return; if (_result.Killed.Contains(foe) || _result.Spared.Contains(foe)) { BountyGone(foe); return; }
        Life.Towns.Bounties.Remove(n); BountyMoved?.Invoke(b, BountyNews.Lost);
    }
}
