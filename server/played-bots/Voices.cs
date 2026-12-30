using System.Numerics;
using System.Text;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.PlayedBots;

/// <summary>
/// "voices": what Commander's Voice is worth to four players. The same fights on the same seeds, once with a commander who says nothing and once with one who calls everybody onto one creature as often as the voice allows.
/// Everyone in the group does what test players do, so nobody saves a strong blow for a call. A group of people could, and gets more out of it.
/// </summary>
public static class Voices
{
    private const double Longest = 600;
    private static readonly Bout[] Fights = [Bout.All[1], Bout.All[2], Bout.All[3], Bout.All[4]];

    /// <returns>The seconds until the last creature fell, or not a number for a lost fight, and how many calls were made and followed.</returns>
    private static (double Seconds, int Calls, int Followed) Fight(ContentSet content, Map map, Bout bout, int players, ulong seed, bool calls)
    {
        var table = new Table(content, bout.On(map), Network.None, seed); table.Region.Joined += f => { if (f.Name == "Bot 1") f.Life.Birthright = new BirthrightState { Id = "commanders_voice" }; };
        for (var i = 0; i < players; i++) table.Sit($"Bot {i + 1}", bout.Race, seed * 10 + (ulong)i, true);
        var region = table.Region; double? began = null; var made = 0; var followed = 0; var heard = false;
        table.Run(Longest, () =>
        {
            if (region.Fighters.Count < players) return false; if (began is null && region.Beasts.Exists(b => b.Angry)) began = region.Now; var by = region.Fighters.Find(f => f.Name == "Bot 1")!;
            if (!heard) { heard = true; by.Fight.GiftStirred += _ => followed++; }
            if (calls && !by.Fight.Fallen && by.Fight.NextGift(null) == GiftUse.Order && region.Beasts.Where(b => b.Solid && b.Angry).OrderBy(b => Vector2.Distance(b.At, by.At)).FirstOrDefault() is { } foe && Vector2.Distance(foe.At, by.At) < 6 && region.Others.Calls(by, "attack", foe)) made++;
            return region.Beasts.TrueForAll(b => !b.Solid) || region.Fighters.TrueForAll(f => f.Fight.Fallen);
        });
        return (region.Beasts.TrueForAll(b => !b.Solid) ? region.Now - began!.Value : double.NaN, made, followed);
    }

    public static string Report(ContentSet content, Map map, IReadOnlyList<int> seeds, int times, int players)
    {
        var got = new (double Seconds, int Calls, int Followed)[Fights.Length, seeds.Count, times, 2];
        Parallel.For(0, got.Length, n => { var arm = n % 2; var t = n / 2 % times; var s = n / 2 / times % seeds.Count; var b = n / 2 / times / seeds.Count; got[b, s, t, arm] = Fight(content, map, Fights[b], players, (ulong)(seeds[s] * 1000 + t), arm == 1); });
        var text = new StringBuilder($"{players} good players, {seeds.Count} seeds, {times} fights each. The median over the seeds, with the 90% range. The change compares the same seeds, with calls against without.\n\n| Fight | Seconds without calls | Seconds with calls | Change | Calls per fight | Followed per call | Lost without, with |\n|---|---|---|---|---|---|---|\n");
        for (var b = 0; b < Fights.Length; b++)
        {
            double Mean(int s, int arm) => Enumerable.Range(0, times).Where(t => double.IsFinite(got[b, s, t, 0].Seconds) && double.IsFinite(got[b, s, t, 1].Seconds)).Select(t => got[b, s, t, arm].Seconds).DefaultIfEmpty(double.NaN).Average();
            var all = Enumerable.Range(0, seeds.Count).ToList(); var each = all.SelectMany(s => Enumerable.Range(0, times).Select(t => got[b, s, t, 1])).ToList(); int Lost(int arm) => all.Sum(s => Enumerable.Range(0, times).Count(t => !double.IsFinite(got[b, s, t, arm].Seconds)));
            text.AppendLine($"| {Fights[b].Name} | {Trials.Range(all.Select(s => Mean(s, 0)))} | {Trials.Range(all.Select(s => Mean(s, 1)))} | {Trials.Range(all.Select(s => 100 * (Mean(s, 1) / Mean(s, 0) - 1)))}% | {Trials.N(each.Average(e => e.Calls), "0.00")} | {Trials.N((double)each.Sum(e => e.Followed) / Math.Max(1, each.Sum(e => e.Calls)), "0.00")} | {Lost(0)}, {Lost(1)} |");
        }
        return text.ToString();
    }
}
