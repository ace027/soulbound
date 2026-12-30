using System.Collections.Concurrent;
using System.Globalization;
using System.Numerics;
using System.Text;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.PlayedBots;

/// <summary>What one seed's fights came to.</summary>
public sealed class Outcomes
{
    public int Fights, Won, Fell, Compared, Different, RefusedPresses, RefusedSteps, Presses;
    public Dictionary<BlowOutcome, int> Blows { get; } = [];
    /// <summary>For the fights that were won: seconds from the first anger to the last kill, and the lowest health of any player as a share.</summary>
    public List<double> Seconds { get; } = [];
    public List<double> Lowest { get; } = [];
    public double Xp, Coin, Minutes, Bytes, NetworkSeconds;
    public List<string> Wrong { get; } = [];
    /// <summary>What was wrong with the steps that were refused.</summary>
    public Dictionary<string, int> Why { get; } = [];

    private int Of(params BlowOutcome[] which) => which.Sum(o => Blows.GetValueOrDefault(o));
    /// <summary>Of the blows that reached a player, the share that met a guard or a dodge at the right moment.</summary>
    public double Timed => 100.0 * Of(BlowOutcome.Parried, BlowOutcome.PerfectDodge) / Math.Max(1, Of(BlowOutcome.Parried, BlowOutcome.PerfectDodge, BlowOutcome.Blocked, BlowOutcome.Dodged, BlowOutcome.Hit));

    public void Add(Outcomes t)
    {
        Fights += t.Fights; Won += t.Won; Fell += t.Fell; Compared += t.Compared; Different += t.Different; RefusedPresses += t.RefusedPresses; RefusedSteps += t.RefusedSteps; Presses += t.Presses; foreach (var (o, n) in t.Blows) Blows[o] = Blows.GetValueOrDefault(o) + n;
        Seconds.AddRange(t.Seconds); Lowest.AddRange(t.Lowest); Xp += t.Xp; Coin += t.Coin; Minutes += t.Minutes; Bytes += t.Bytes; NetworkSeconds += t.NetworkSeconds; Wrong.AddRange(t.Wrong); foreach (var (why, n) in t.Why) Why[why] = Why.GetValueOrDefault(why) + n;
    }
}

/// <summary>A group of creatures to fight, and as which race: the Slayer only goes for some.</summary>
public sealed record Bout(string Name, string Kind, int Count, string Race = "human")
{
    public static readonly Bout[] All = [new("Dire Boar", "dire_boar", 1), new("3 Goblin Raiders", "goblin_raider", 3), new("2 Bandits", "bandit", 2), new("Knight", "knight", 1), new("Slayer", "slayer", 1, "goblin")];
    public Map On(Map map) { var homes = map.Creatures.Where(c => c.Kind == Kind).Take(Count).ToArray(); return map with { Creatures = homes, Camps = [], Start = map.Clear(homes[0].At + new Vector2(0, -17), 1) }; }
}

/// <summary>Many fights over a made-up network, for the plan's rows 1, 3, 4 and 6, and the comparison of one player with two.</summary>
public static class Trials
{
    /// <summary>The longest a fight may take. The Slayer takes one player over five minutes.</summary>
    private const double Longest = 600;

    public static Outcomes Fight(ContentSet content, Map map, Bout bout, int players, Network network, ulong seed, bool good)
    {
        var table = new Table(content, bout.On(map), network, seed); for (var i = 0; i < players; i++) table.Sit($"Bot {i + 1}", bout.Race, seed * 10 + (ulong)i, good);
        var region = table.Region; var tally = new Outcomes { Fights = 1 }; double? began = null; var lowest = 1.0; var start = new List<(double, double)>();
        table.Run(Longest, () =>
        {
            if (region.Fighters.Count < players) return false;
            if (start.Count == 0) start.AddRange(region.Fighters.Select(f => ((double)f.Life.Belongings!.Coin, f.Life.Counter(Counters.Kills))));
            foreach (var f in region.Fighters) lowest = Math.Min(lowest, f.Life.Hp / LifeEngine.Derive(f.Life).MaxHp);
            if (began is null && region.Beasts.Exists(b => b.Angry)) began = region.Now;
            return region.Beasts.TrueForAll(b => !b.Solid) || region.Fighters.TrueForAll(f => f.Fight.Fallen);
        });
        var ended = region.Now; tally.Bytes = table.Host.SentBytes; tally.NetworkSeconds = ended * players; table.Settle();
        if (region.Beasts.TrueForAll(b => !b.Solid)) { tally.Won = 1; tally.Seconds.Add(ended - began!.Value); tally.Lowest.Add(lowest * 100); }
        tally.Fell = region.Fighters.Count(f => f.Fight.Fallen); tally.Minutes = (ended - (began ?? ended)) / 60 * players; tally.Compared = table.Compared; tally.Different = table.Different; tally.RefusedPresses = region.RefusedPresses.Values.Sum(); tally.RefusedSteps = region.RefusedSteps; foreach (var (why, n) in region.RefusedWhy) tally.Why[why] = n;
        tally.Presses = region.Fighters.Sum(f => f.LastInput);
        foreach (var seat in table.Seats) foreach (var (o, n) in seat.Blows) tally.Blows[o] = tally.Blows.GetValueOrDefault(o) + n;
        foreach (var l in region.Journal.Lines.Where(l => l.What == What.Over)) { tally.Xp += l.A; tally.Coin += l.B; }
        tally.Wrong.AddRange(Check(table, start).Select(w => $"{bout.Name}, {players} players, seed {seed}: {w}"));
        return tally;
    }

    /// <summary>Two minutes of only guarding and dodging the Knight, and nobody can fall. In a real fight the rhythm of the player's own swings also decides which guards come too late; here only the delay can.</summary>
    public static Outcomes Drill(ContentSet content, Map map, Network network, ulong seed)
    {
        var table = new Table(content, Bout.All[3].On(map), network, seed); table.Sit("Guard", "human", seed * 10, false).Bot.Patient = true;
        table.Run(120, () => { foreach (var f in table.Region.Fighters) f.Life.Hp = LifeEngine.Derive(f.Life).MaxHp; return false; });
        var done = new Outcomes(); foreach (var (o, n) in table.Seats[0].Blows) done.Blows[o] = n;
        return done;
    }

    /// <summary>Everything adds up, and each player's own game knows the same life as the server.</summary>
    public static List<string> Check(Table table, IReadOnlyList<(double Coin, double Kills)> start)
    {
        var region = table.Region; var wrong = region.Journal.Check(region, start); if (table.Host.BadPackets > 0) wrong.Add($"{table.Host.BadPackets} bad packets");
        foreach (var seat in table.Seats.Where(s => s.Playing))
        {
            var f = region.Fighters[seat.Link.You]; if (f.Fight.InFight) continue;
            using var r = new BinaryReader(new MemoryStream(seat.Link.Life!)); var told = SavedLife.Read(region.Content, r);
            if (told.Belongings!.Coin != f.Life.Belongings!.Coin || told.XpEarned != f.Life.XpEarned || told.Counter(Counters.Kills) != f.Life.Counter(Counters.Kills) || told.Belongings.Goods.Values.Sum() != f.Life.Belongings.Goods.Values.Sum() || told.Belongings.All.Count() != f.Life.Belongings.All.Count()) wrong.Add($"{seat.Name}'s own game knows another life than the server");
        }
        return wrong;
    }

    // ---- the report ----------------------------------------------------------------------------

    /// <summary>All fights of all seeds, for some number of players and some network.</summary>
    /// <returns>One tally for each seed and bout.</returns>
    private static Outcomes[][] Play(ContentSet content, Map map, IReadOnlyList<int> seeds, int times, int players, Network network, bool good)
    {
        var done = new Outcomes[seeds.Count][];
        Parallel.For(0, seeds.Count, i => done[i] = [.. Bout.All.Select(b => { var sum = new Outcomes(); for (var n = 0; n < times; n++) sum.Add(Fight(content, map, b, players, network, (ulong)(seeds[i] * 1000 + n), good)); return sum; })]);
        return done;
    }

    public static string N(double v, string format = "0.0") => v.ToString(format, CultureInfo.InvariantCulture);
    /// <summary>The middle value, and what 9 of 10 lie between.</summary>
    public static string Range(IEnumerable<double> values, string format = "0.0")
    {
        var v = values.Where(double.IsFinite).Order().ToList(); if (v.Count == 0) return "none"; double At(double share) { var x = share * (v.Count - 1); var i = (int)x; return i + 1 < v.Count ? v[i] + (v[i + 1] - v[i]) * (x - i) : v[i]; }
        return $"{N(At(0.5), format)} [{N(At(0.05), format)} to {N(At(0.95), format)}]";
    }
    private static double Median(IReadOnlyList<double> v) { var o = v.Order().ToList(); return o.Count == 0 ? double.NaN : (o[(o.Count - 1) / 2] + o[o.Count / 2]) / 2; }

    private static Outcomes Sum(IEnumerable<Outcomes> all) { var sum = new Outcomes(); foreach (var t in all) sum.Add(t); return sum; }

    public static (string Report, bool Passed) Report(ContentSet content, Map map, IReadOnlyList<int> seeds, int times)
    {
        var s = new StringBuilder(); var ok = true; string Mark(bool good) { ok &= good; return good ? "pass" : "**miss**"; }
        double[] delays = [0, 40, 80, 120]; var sloppy = delays.ToDictionary(d => d, d => Play(content, map, seeds, times, 2, Network.Of(d), false)); var sharp = new[] { 0.0, 40 }.ToDictionary(d => d, d => Play(content, map, seeds, times, 2, Network.Of(d), true)); var alone = Play(content, map, seeds, times, 1, Network.Usual, false);
        var every = Sum(sloppy.Values.Concat(sharp.Values).Append(alone).SelectMany(x => x).SelectMany(x => x)); var usual = Sum(sloppy[40].SelectMany(x => x));
        double[] Timed(Outcomes[][] t) => [.. t.Select(x => Sum(x).Timed)]; double[] Less(Outcomes[][] a, Outcomes[][] b) => [.. Timed(a).Zip(Timed(b), (x, y) => x - y)];
        s.Append(CultureInfo.InvariantCulture, $"{every.Fights} fights: {seeds.Count} seeds, {times} fights of each kind for each seed. Delay is each way, give or take 10 ms, with 1% lost. Ranges are the median and what 9 of 10 seeds lie between.\n\n");
        s.Append("| Row | Question | Result | |\n|---|---|---|---|\n");
        s.Append($"| 1 | Do both see the same world? | {every.Different} of {every.Compared} pictures of the world differed from the server's | {Mark(every.Different == 0 && every.Compared > 0)} |\n");
        var row3 = Less(sloppy[40], sloppy[0]); s.Append($"| 3 | Does 40 ms of delay take away timed guards and dodges? | {Range(row3)} points against no network | {Mark(Median(row3) >= -5)} |\n");
        s.Append($"| 4 | Is a shared kill paid once and by the rule? | {every.Wrong.Count} of {every.Won} won fights and their lives didn't add up | {Mark(every.Wrong.Count == 0)} |\n");
        var drops = new Dropped[seeds.Count * Dropouts.Kinds]; Parallel.For(0, drops.Length, i => drops[i] = Dropouts.Play(content, map, i % Dropouts.Kinds, (ulong)seeds[i / Dropouts.Kinds])); var bad = drops.Where(d => d.Wrong.Count > 0).ToList();
        s.Append($"| 6 | Can someone drop out in a fight and come back? | {drops.Length - bad.Count} of {drops.Length} times nothing was lost, nobody was healed, and the other's fight went on | {Mark(bad.Count == 0)} |\n");
        var tried = Cheats.All(content, map, seeds); s.Append($"| 7 | Does a cheating game get far? | {tried.Count(t => t.Fine == true)} of {tried.Count(t => t.Fine is not null)} tries got nothing | {Mark(tried.TrueForAll(t => t.Fine != false))} |\n\nRow 5 is in two-players-server.md, because it needs the real network. Row 2 is about the game itself: see server/played/README.md.\n\n");
        foreach (var d in bad.Take(10)) s.Append($"- {d.Name}: {string.Join("; ", d.Wrong.Distinct())}\n");
        foreach (var w in every.Wrong.Take(10)) s.Append($"- {w}\n");
        s.Append("## Timed guards and dodges\n\nThe share of blows that met a guard or a dodge at the right moment, two players, all fights of a seed together.\n\n| Test player | Delay | Timed | Against no network | Presses refused | Steps refused |\n|---|---|---|---|---|---|\n");
        foreach (var (name, all) in new[] { ("usual", sloppy), ("good", sharp) })
            foreach (var (d, t) in all) { var sum = Sum(t.SelectMany(x => x)); s.Append($"| {name} | {N(d, "0")} ms | {Range(Timed(t))}% | {(d == 0 ? "" : Range(Less(t, all[0])) + " points")} | {sum.RefusedPresses} of {sum.Presses} | {sum.RefusedSteps} |\n"); }
        if (every.Why.Count > 0) s.Append($"\nSteps refused in all fights: {string.Join(", ", every.Why.OrderByDescending(w => w.Value).Select(w => $"{w.Value} {w.Key}"))}.\n");
        s.Append("\nIn a fight the rhythm of the test player's own swings also decides which guards come too late, and a different delay shifts that rhythm. So here is the same test player for two minutes at a time, only guarding and dodging the Knight:\n\n| Delay | Timed | Against no network |\n|---|---|---|\n");
        double[] Drills(double ms) { var v = new double[seeds.Count]; Parallel.For(0, v.Length, i => { var sum = new Outcomes(); for (var n = 0; n < times; n++) sum.Add(Drill(content, map, Network.Of(ms), (ulong)(seeds[i] * 1000 + n))); v[i] = sum.Timed; }); return v; }
        var still = Drills(0); foreach (var d in delays) { var v = d == 0 ? still : Drills(d); s.Append($"| {N(d, "0")} ms | {Range(v)}% | {(d == 0 ? "" : Range(v.Zip(still, (x, y) => x - y)) + " points")} |\n"); }
        s.Append("\n## One player against two\n\nThe same creatures, at 40 ms. Reported only, nothing was tuned. Creatures give up, and the test players let three of four go. Experience and coin are for each player and minute of fighting.\n\n| Fight | Players | Won | Falls | Seconds to win | Lowest health | Experience | Coin |\n|---|---|---|---|---|---|---|---|\n");
        for (var b = 0; b < Bout.All.Length; b++)
            foreach (var (n, t) in new[] { (1, alone), (2, sloppy[40]) })
            {
                var of = t.Select(x => x[b]).ToList(); var sum = Sum(of); var few = sum.Won < 20 ? " (too few won)" : "";
                s.Append($"| {Bout.All[b].Name} | {n} | {sum.Won} of {sum.Fights} | {sum.Fell} | {Range(of.Select(x => Median(x.Seconds)))}{few} | {Range(of.Select(x => Median(x.Lowest)), "0")}% | {Range(of.Select(x => x.Xp / x.Minutes))} | {Range(of.Select(x => x.Coin / x.Minutes))} |\n");
            }
        s.Append($"\nThe server sent {N(usual.Bytes / usual.NetworkSeconds / 1000)} kB a second to each player.\n");
        s.Append($"\n## Dropping out\n\nOne of the two crashes, says goodbye or loses the line within three seconds of the fight's start, and is back after 2 to 20 seconds. With every second seed they have 5% health left when it happens. {drops.Count(d => d.OverBefore)} times their body had left the world before they were back, because its fight was over. {drops.Count(d => d.FellAway)} times they fell while nobody was there.\n");
        s.Append("\n## Cheating\n\nThe worst of all seeds, or all seeds together.\n\n| Try | What came of it | |\n|---|---|---|\n"); foreach (var t in tried) s.Append($"| {t.What} | {t.Got} | {t.Fine switch { true => "pass", false => "**miss**", _ => "reported" }} |\n");
        return (s.ToString(), ok);
    }
}
