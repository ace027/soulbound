using System.Globalization;
using System.Text;
using System.Text.Json;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.PlayedBots;

/// <summary>What one birthright came to in somebody's fights, all of one seed.</summary>
public sealed class GiftTally
{
    public double Minutes, Deeds, Uses, Damage, FightSeconds;
    public int Won, Fell;
    public double PerFight(double what) => Won == 0 ? 0 : what / Won;
}

/// <summary>
/// "gifts": one player hunts in the Sunfields, once with a birthright as it is from birth and once with it awake, on the same seeds. It says how often a fight counts for the deed, and what the stronger form changes.
/// It begins at the level of the creatures there, and every hunt lasts five minutes at most, so it doesn't outgrow them by much. Whoever falls begins the next one.
/// </summary>
public static class GiftFights
{
    /// <summary>The ones whose deed is done in a fight.</summary>
    public static readonly string[] All = ["second_wind", "read_the_blade", "grudgebearer", "momentum", "duelists_call", "second_skin", "borrowed_time", "anchor_point", "blink", "swap", "lucky_break", "rewind"];
    private const double Hunt = 300;

    public static GiftTally Hunts(ContentSet content, Map map, string id, bool awake, ulong seed, int hunts, bool good)
    {
        var sum = new GiftTally(); map = map with { Player = map.Player with { TrainedLevel = 1 } };
        for (var i = 0; i < hunts; i++)
        {
            var table = new Table(content, map, Network.None, seed * 100 + (ulong)i); Fighter? who = null;
            table.Region.Joined += f =>
            {
                // Given here and not through Also, because a skill can bear the same name (Second Wind).
                who = f; f.Life.Birthright = new BirthrightState { Id = id }; if (awake) { f.Life.Birthright.Level = 10; f.Life.Birthright.Points = 1000; f.Life.GiftRecord.Awakened = true; }
            };
            table.Region.Told += (_, e) => { if (e.Kind == EventKind.Paid) sum.Won++; };
            var seat = table.Sit("Hunter", "human", seed * 1000 + (ulong)i, good); seat.Bot.Purposeful = true; double last = 0, before = double.NaN;
            table.Run(Hunt, () =>
            {
                if (who is null) return false; var now = table.Region.Now; if (who.Fight.InFight) sum.FightSeconds += now - last; last = now; if (who.Life.Hp < before) sum.Damage += (before - who.Life.Hp) / LifeEngine.Derive(who.Life).MaxHp; before = who.Life.Hp; return who.Fight.Fallen;
            });
            sum.Minutes += table.Region.Now / 60; if (who!.Fight.Fallen) sum.Fell++; sum.Deeds += who.Fight.Awakening.Done; if (!awake) sum.Uses += Math.Max(0, who.Life.Birthright!.Points - (who.Life.GiftRecord.Day >= 0 ? content.GiftRules.PointsPerDay : 0)) / content.Config.Assumed.SkillEffects.MasteryPointsPerUse;
        }
        return sum;
    }

    public static string Report(ContentSet content, Map map, IReadOnlyList<ulong> seeds, int hunts, bool good, string[]? only, out string json)
    {
        var ids = only ?? All; var got = new GiftTally[ids.Length, 2, seeds.Count];
        Parallel.For(0, got.Length, n => { var s = n % seeds.Count; var arm = n / seeds.Count % 2; var i = n / seeds.Count / 2; got[i, arm, s] = Hunts(content, map, ids[i], arm == 1, seeds[s], hunts, good); });
        var text = new StringBuilder($"{seeds.Count} seeds, {hunts} hunts of at most five minutes each, {(good ? "a good player" : "an average player")}. The median over the seeds, with the 90% range. The changes compare the same seeds, awake against not.\n\n| Birthright | Deeds per won fight | Damage per won fight, awake | Seconds of fighting per won fight, awake | Falls per 100 won fights, before | awake |\n|---|---|---|---|---|---|\n"); var rates = new Dictionary<string, object>();
        for (var i = 0; i < ids.Length; i++)
        {
            GiftTally[] Arm(int a) => [.. Enumerable.Range(0, seeds.Count).Select(s => got[i, a, s])]; var (plain, woken) = (Arm(0), Arm(1));
            string Change(Func<GiftTally, double> of) => Say(Enumerable.Range(0, seeds.Count).Where(s => of(plain[s]) > 0).Select(s => 100 * (of(woken[s]) / of(plain[s]) - 1)), "+0;-0;0", "%");
            text.AppendLine($"| {content.Name("birthright", ids[i])} | {Say(plain.Select(t => t.PerFight(t.Deeds)), "0.00")} | {Change(t => t.PerFight(t.Damage))} | {Change(t => t.PerFight(t.FightSeconds))} | {100.0 * plain.Sum(t => t.Fell) / Math.Max(1, plain.Sum(t => t.Won)):0.0} | {100.0 * woken.Sum(t => t.Fell) / Math.Max(1, woken.Sum(t => t.Won)):0.0} |");
            rates[ids[i]] = new { deedsPerFight = plain.Select(t => Math.Round(t.PerFight(t.Deeds), 4)), usesPerFight = plain.Select(t => Math.Round(t.PerFight(t.Uses), 4)), wonPerHour = plain.Select(t => Math.Round(60 * t.Won / t.Minutes, 2)) };
        }
        json = JsonSerializer.Serialize(rates, new JsonSerializerOptions { WriteIndented = true }); return text.ToString();
    }

    private static string Say(IEnumerable<double> all, string format, string unit = "")
    {
        var v = all.Where(double.IsFinite).Order().ToList(); if (v.Count == 0) return "none"; string At(double share) => v[(int)Math.Round(share * (v.Count - 1))].ToString(format, CultureInfo.InvariantCulture) + unit; return $"{At(0.5)} [{At(0.05)} to {At(0.95)}]";
    }
}
