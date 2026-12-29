using System.Text;
using Soulbound.Rules;

namespace Soulbound.Sim;

/// <summary>The Phase 2 part of a run's report: griefing, the Peaceful Vow, karma and the economy.</summary>
public static class WorldReport
{
    public static (string Markdown, object Json) Build(ContentSet c, SharedWorld w, List<BotAgent> bots)
    {
        var sb = new StringBuilder(); void L(string s = "") => sb.AppendLine(s);
        var spec = c.Config.Spec; var m = w.Market;
        var lives = bots.SelectMany(b => b.Lives.Zip(b.World.Lives)).ToList();
        var died = lives.Where(x => x.First.Died).ToList();
        var byPlayer = died.Where(x => x.First.End.StartsWith("died to player:")).ToList();
        var byGriefer = byPlayer.Count(x => x.First.End == "died to player:griefer");
        string Pc(double n, double of) => of <= 0 ? "–" : $"{Num.F(100 * n / of)}%";

        L("# Shared world (Phase 2)");
        L();
        L($"Systems on: economy {w.On.Economy}, PvP {w.On.Pvp}, karma {w.On.Karma}, Peaceful Vow {w.On.Vow}. One seed is not evidence; use `tools/world_batch.py`. Settlements, armies, factions, NPC Slayers and grudge echoes are not simulated.");
        L();
        L("## Griefing and PvP");
        L();
        L($"Deaths: {died.Count}. By a player: {byPlayer.Count} ({Pc(byPlayer.Count, died.Count)}). By a Griefer: {byGriefer} ({Pc(byGriefer, died.Count)}; target under {spec.Pvp.MaxGrieferDeathShare:P0}).");
        L();
        L($"Lives ended by a Griefer: {Pc(byGriefer, lives.Count)} of {lives.Count}. Killed by one per 100 hours of play: {string.Join(", ", lives.GroupBy(x => x.First.Personality).OrderBy(g => g.Key).Select(g => $"{g.Key} {Num.F(100 * g.Count(x => x.First.End == "died to player:griefer") / g.Sum(x => x.First.PlayHours), "0.00")}"))}. Neither has a target. The share of deaths also rises when other dangers get milder, and it rests on how often Griefers go looking for a victim, which is assumed.");
        L();
        L("| Attacker | Attacks | Victim killed | Downed, revived | Escaped | Attacker died | Other |");
        L("|---|---|---|---|---|---|---|");
        foreach (var g in w.Attacks.GroupBy(a => a.Attacker).OrderBy(g => g.Key))
        {
            int N(params string[] o) => g.Count(a => o.Contains(a.Outcome));
            L($"| {g.Key} | {g.Count()} | {N("killed")} | {N("downed, revived")} | {N("escaped", "escaped with a tool")} | {N("attacker killed", "attacker downed, revived")} | {N("attacker fled", "attacker backed off")} |");
        }
        L();
        L($"Attacks avoided because the weaker player saw them coming: {w.Spotted}. Player bounties paid: {w.BountiesPaid}. Coin looted: {Num.F(w.Looted, "0")}.");
        L();
        L("## Economy");
        L();
        L($"Price level at the end: {Num.F(m.Index[^1], "0.00")} times the start (target: at most {1 + spec.Economy.MaxInflationPerTurning:0.00}). Fastest rise over any 7 real days: {Num.F(100 * m.WorstWeeklyInflation(), "0.00")}% per in-game week.");
        L();
        L("| Good | Start price | End price | Player sales | Sold to NPCs | Bought from NPCs |");
        L("|---|---|---|---|---|---|");
        foreach (var g in Enum.GetValues<Good>()) L($"| {g} | {Num.F(Economy.Anchor(c.Config, g))} | {Num.F(m.Price[(int)g])} | {m.PlayerSales[(int)g]} | {m.NpcBought[(int)g]} | {m.NpcSold[(int)g]} |");
        L();
        var minted = m.Minted.Values.Sum(); var removed = m.Removed.Values.Sum();
        L($"Coin made: {Num.F(minted, "0")} ({string.Join(", ", m.Minted.OrderBy(k => k.Key).Select(k => $"{k.Key} {Pc(k.Value, minted)}"))}). Coin removed: {Num.F(removed, "0")} ({string.Join(", ", m.Removed.OrderBy(k => k.Key).Select(k => $"{k.Key} {Pc(k.Value, minted)} of coin made"))}). Still held at the end: {Num.F(w.CoinHeld[^1], "0")}.");
        L();
        var mix = c.Config.Assumed.SharedWorld.MixSpecShares;
        L("| Stage | Play hours | Coin earned per hour | The same with the design's mix of playstyles | Spec |");
        L("|---|---|---|---|---|");
        for (var s = 1; s <= 7; s++)
        {
            var h = bots.Sum(b => b.World.PlayMinutesByStage[s]) / 60; if (h < 1) continue;
            L($"| {s} | {Num.F(h, "0")} | {Num.F(bots.Sum(b => b.World.CoinEarnedByStage[s]) / h, "0")} | {Num.F(ByMix(s), "0")} | {Num.F(Economy.TargetCoinPerHour(spec.Economy, s), "0")} |");
        }
        L();
        L("The target counts for a typical player, so the design's mix is what it is judged by. Playstyles with less than ten hours in a stage are left out there.");
        L();
        double ByMix(int stage)
        {
            var here = bots.GroupBy(b => b.Personality).Select(g => (Share: mix.GetValueOrDefault(g.Key), Hours: g.Sum(b => b.World.PlayMinutesByStage[stage]) / 60, Coin: g.Sum(b => b.World.CoinEarnedByStage[stage]))).Where(g => g.Share > 0 && g.Hours >= 10).ToList();
            return here.Count == 0 ? double.NaN : here.Sum(g => g.Share * g.Coin / g.Hours) / here.Sum(g => g.Share);
        }

        if (w.On.Gear) GearReport.Write(L, bots);
        var json = new
        {
            on = w.On, spotted = w.Spotted, refused = w.MeetingsRefused, bountiesPaid = w.BountiesPaid, looted = w.Looted,
            minted = m.Minted, removed = m.Removed, index = m.Index, prices = m.PriceHistory, coinHeld = w.CoinHeld, worstWeeklyInflation = m.WorstWeeklyInflation(),
            playerSales = m.PlayerSales, npcBought = m.NpcBought, npcSold = m.NpcSold,
            coinByStage = bots.GroupBy(b => b.Personality).ToDictionary(g => g.Key, g => new { coin = Enumerable.Range(0, 8).Select(s => g.Sum(b => b.World.CoinEarnedByStage[s])).ToArray(), hours = Enumerable.Range(0, 8).Select(s => g.Sum(b => b.World.PlayMinutesByStage[s]) / 60).ToArray() }),
            byStage = bots.GroupBy(b => b.Personality).ToDictionary(g => g.Key, g => new { coin = Summed(g, b => b.World.CoinSources), minutes = Summed(g, b => b.World.MinutesByAction), kills = Summed(g, b => b.World.KillsByTier), fights = Summed(g, b => b.World.FightsByTier), fightMinutes = Summed(g, b => b.World.FightMinutesByTier) }),
            lives = lives.Select(x => x.Second).ToList(), attacks = w.Attacks, gear = w.On.Gear ? GearReport.Json(bots) : null,
            hazards = w.On.HazardKinds ? bots.SelectMany(b => b.World.Hazards).GroupBy(x => x.Key).OrderBy(x => x.Key).ToDictionary(x => x.Key, x => x.Sum(y => y.Value)) : null,
            beasts = w.On.Companions ? bots.GroupBy(b => b.Personality).ToDictionary(g => g.Key, g => g.SelectMany(b => b.World.Beasts).GroupBy(x => x.Key).OrderBy(x => x.Key).ToDictionary(x => x.Key, x => x.Sum(y => y.Value))) : null,
        };
        return (sb.ToString(), json);
    }

    /// <summary>Totals over a group of bots: name to one number per stage, sorted by name.</summary>
    private static SortedDictionary<string, double[]> Summed(IEnumerable<BotAgent> bots, Func<BotAgent, Dictionary<string, double[]>> of)
    {
        var all = new SortedDictionary<string, double[]>(StringComparer.Ordinal);
        foreach (var (name, row) in bots.SelectMany(of)) { if (!all.TryGetValue(name, out var sum)) all[name] = sum = new double[8]; for (var s = 0; s < 8; s++) sum[s] += row[s]; }
        return all;
    }
}
