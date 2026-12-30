using System.Globalization;
using System.Text;
using System.Text.Json;
using Soulbound.Rules;

namespace Soulbound.Sim;

/// <summary>
/// When birthrights would awaken. The simulator lives the lives and fights the fights, and <see cref="GiftAwakening"/> counts for every birthright at once, as if each life bore all of them.
/// How often a fight counts for a deed that asks for skill comes from the test player on the shared server ("gifts" in server/played-bots), because the simulator settles a fight as a whole. Nothing here changes a life.
/// ASSUMED: whoever bears a birthright wants it to awaken. They use it in every fight and give five minutes of every hour to a deed that needs no fight.
/// </summary>
public sealed class Awakenings(ContentSet content, Dictionary<string, Awakenings.Rate> rates, int seed) : IOnlooker
{
    /// <param name="Deeds">How often a won fight counts for the deed.</param>
    /// <param name="Uses">How often the birthright does something in it.</param>
    public readonly record struct Rate(double Deeds, double Uses);

    /// <summary>One life, with the hour in which each birthright awakened, or null.</summary>
    /// <param name="Grown">The birthrights that reached the mastery for it.</param>
    /// <param name="Done">How much of each deed was done.</param>
    public sealed record Watched(int Bot, int Index, double Hours, Dictionary<string, double?> At, HashSet<string> Grown, Dictionary<string, double> Done);

    /// <summary>ASSUMED, for deeds without a fight: how many of them five minutes bring.</summary>
    private static readonly Dictionary<string, double> InFiveMinutes = new() { ["cats_fall"] = 5, ["deep_lungs"] = 450, ["keen_nose"] = 2, ["fleetfoot"] = 3 };
    /// <summary>ASSUMED: a fight that cost at least this share of health had four seconds that cost a quarter.</summary>
    private const double Costly = 0.5;

    private sealed class Notes
    {
        public required Dictionary<string, GiftAwakening> Ways; public required Dictionary<string, LifeState> Lives; public Dictionary<string, double?> At = []; public required SavedLuck Luck; public int Revived; public double Hours; public HashSet<string> Beasts = []; public Dictionary<string, double> Hits = []; public int HitsOn = -1; public double Tried;
    }

    private readonly System.Collections.Concurrent.ConcurrentDictionary<int, Notes> _now = new();
    private readonly System.Collections.Concurrent.ConcurrentBag<Watched> _seen = [];
    public List<Watched> Seen => [.. _seen.OrderBy(w => w.Bot).ThenBy(w => w.Index)];
    public static string[] Playable(ContentSet c) => [.. c.Birthrights.Values.Where(b => b.Playable).OrderBy(b => b.Number).Select(b => b.Id)];

    public void Began(BotAgent bot)
    {
        var lives = Playable(content).Where(id => !content.Birthrights[id].NothingFor.Contains(bot.Life.Race.Id)).ToDictionary(id => id, id => { var l = LifeEngine.Create(content, bot.Life.Race, 0); l.DepthMultiplier = bot.Life.DepthMultiplier; l.Birthright = new BirthrightState { Id = id }; return l; });
        _now[bot.Id] = new Notes { Lives = lives, Ways = lives.ToDictionary(l => l.Key, l => new GiftAwakening(l.Value, l.Value.GiftRecord)), Luck = new SavedLuck((ulong)seed * 1_000_003 + (ulong)bot.Id * 7919 + (ulong)bot.Lives.Count) };
    }

    private void Use(Notes n, string id, double times)
    {
        if (!n.Lives.TryGetValue(id, out var life)) return; var b = life.Birthright!; var whole = (int)times + (n.Luck.NextDouble() < times - (int)times ? 1 : 0); if (whole == 0) return;
        b.Points += whole * content.Config.Assumed.SkillEffects.MasteryPointsPerUse * life.DepthMultiplier; b.Level = Formulas.MasteryLevel(content.Config.Spec.Mastery, b.Points); n.Ways[id].Stirred();
    }

    public void Fought(BotAgent bot, FightResult fight)
    {
        var n = _now[bot.Id]; Clock(bot, n); var beaten = fight.Killed.Concat(fight.Spared).Where(f => f.Person is null).ToList(); var level = beaten.Count == 0 ? 0 : beaten.Max(f => f.Level); var most = LifeEngine.Derive(bot.Life).MaxHp;
        var hurt = fight.MinHpFraction;
        foreach (var id in rates.Keys) Use(n, id, id is "second_wind" ? hurt < content.Birthrights[id].Values["belowHp"] ? 1 : 0 : id is "borrowed_time" or "second_skin" ? 0 : id is "anchor_point" or "rewind" or "grudgebearer" ? 1 : rates[id].Uses);
        if (!fight.Won && n.Ways.TryGetValue("grudgebearer", out var grudge)) foreach (var foe in fight.HitBy) grudge.Lost(foe);
        // Second Skin counts the hits of one kind within one fight.
        if (fight.HitBy.Count > 0 && n.Ways.TryGetValue("second_skin", out var skin))
            foreach (var kind in fight.HitBy.Where(content.Creatures.ContainsKey).GroupBy(f => Birthrights.DamageType(content.Creatures[f])))
            {
                var me = LifeEngine.Derive(bot.Life); var blow = kind.Average(f => Formulas.Damage(content.Config.Spec.Combat, content.Config.Assumed.Combat.CreatureTiers[content.Creatures[f].Tier].Power, Formulas.LevelFactor(content.Config.Spec.Levels, Math.Max(1, level)), Formulas.Mitigation(content.Config.Spec.Combat, me.Armor, me.LevelFactor))); var hits = blow <= 0 ? 0 : fight.DamageTaken / blow / fight.HitBy.Count;
                if (hits > content.Birthrights["second_skin"].Values["hits"]) { Use(n, "second_skin", 1); skin.Did(kind.Key, level); }
            }
        if (fight.Won && beaten.Count > 0)
            foreach (var (id, way) in n.Ways)
            {
                var hit = rates.TryGetValue(id, out var rate) && n.Luck.NextDouble() < rate.Deeds; var v = content.Birthrights[id].Values; var d = content.Birthrights[id].Deed.Values;
                switch (id)
                {
                    case "second_wind": way.FightWon(new(level) { Stirred = hurt < v["belowHp"] }); break;
                    case "lucky_break": way.FightWon(new(level) { Stirred = hit }); break;
                    case "read_the_blade": way.FightWon(new(level) { InARow = hit ? (int)d["inARow"] : 0 }); break;
                    case "grudgebearer": foreach (var kind in beaten.Select(f => f.Def.Id).Distinct()) if (way.FightWon(new(level) { Marked = kind })) break; break;
                    case "momentum": way.FightWon(new(level) { Stacks = hit ? (int)v["maxStacks"] : 0 }); break;
                    case "duelists_call": way.FightWon(new(level) { DuelWon = hit }); break;
                    case "borrowed_time": way.FightWon(new(level, fight.FinalHp / most)); break;
                    case "anchor_point": way.FightWon(new(level) { WentBackAt = hurt }); break;
                    case "rewind": way.FightWon(new(level) { GaveBack = fight.DamageTaken / most >= Costly ? d["gaveBack"] : 0 }); break;
                    case "blink" or "swap": if (hit) way.Did(foeLevel: level); break;
                }
            }
        Look(n);
    }

    public void Passed(BotAgent bot)
    {
        // A step can end one life and begin the next, whose notes are fresh then.
        var n = _now[bot.Id]; Clock(bot, n);
        foreach (var id in (string[])["cats_fall", "deep_lungs", "weatherborn", "keen_nose", "fleetfoot", "wayfinder", "featherstep", "beast_friend"]) if (n.Lives.TryGetValue(id, out var life) && life.GiftRecord.Day < (int)Math.Floor(life.PlayMinutes / SoulQuests.DayMinutes(content) + 1e-9)) Use(n, id, 1);
        for (; n.Tried + 1 <= n.Hours; n.Tried++)
        {
            foreach (var (id, much) in InFiveMinutes) if (n.Ways.TryGetValue(id, out var way)) { var foe = content.Birthrights[id].Deed.Foe ? bot.Life.LifeLevel : (int?)null; if (id == "deep_lungs") way.Did(much: much); else for (var i = 0; i < much; i++) way.Did(foeLevel: foe); }
            // One beast of a kind that lives where the bot is, if it hasn't one of these yet.
            if (n.Ways.TryGetValue("beast_friend", out var friend) && content.Config.Spec.Taming.Beasts.Keys.Order().FirstOrDefault(b => content.Creatures[b].Regions.Contains(bot.Region) && !n.Beasts.Contains(b)) is { } beast) { n.Beasts.Add(beast); friend.Did(beast); }
        }
        foreach (var id in (string[])["wayfinder", "featherstep"]) if (n.Ways.TryGetValue(id, out var way)) way.Did(bot.Region);
        if (n.Ways.TryGetValue("weatherborn", out var weather) && content.Config.Spec.Hazards.Regions.TryGetValue(bot.Region, out var h) && (content.Config.Spec.Hazards.Kinds[h.Sudden].Weather || content.Config.Spec.Hazards.Kinds[h.Creeping].Weather)) weather.Did(bot.Region);
        if (bot.RevivedThisLife > n.Revived) { n.Revived = bot.RevivedThisLife; n.Ways["stubborn_heart"].Did(); }
        Look(n);
    }

    public void Ended(BotAgent bot) { var n = _now[bot.Id]; Clock(bot, n); Look(n); _seen.Add(new(bot.Id, bot.Lives.Count, bot.Life.PlayMinutes / 60, Playable(content).ToDictionary(id => id, id => n.At.GetValueOrDefault(id)), [.. n.Lives.Where(l => l.Value.Birthright!.Level > content.Config.Spec.Mastery.CumulativePointsForLevel2To10.Length).Select(l => l.Key)], n.Ways.ToDictionary(w => w.Key, w => w.Value.Done / Math.Max(1, w.Value.Needed)))); }

    private static void Clock(BotAgent bot, Notes n) { n.Hours = bot.Life.PlayMinutes / 60; foreach (var (id, life) in n.Lives) { life.PlayMinutes = bot.Life.PlayMinutes; life.LifeLevel = bot.Life.LifeLevel; n.Ways[id].Pass(); } }
    private static void Look(Notes n) { foreach (var (id, way) in n.Ways) if (way.Awakens()) n.At[id] = n.Hours; }

    // ---- the report --------------------------------------------------------------------------------------

    public static string Report(ContentSet c, string file, int seeds, int bots, int days)
    {
        using var json = JsonDocument.Parse(File.ReadAllText(file)); double Median(JsonElement e) { var v = e.EnumerateArray().Select(x => x.GetDouble()).Order().ToList(); return v[(int)Math.Round((v.Count - 1) / 2.0)]; }
        var rates = json.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => new Rate(Median(p.Value.GetProperty("deedsPerFight")), Median(p.Value.GetProperty("usesPerFight"))));
        var all = new List<Watched>[seeds];
        for (var s = 0; s < seeds; s++) { var watch = new Awakenings(c, rates, s + 1); var sim = new Simulator(c, days) { Onlooker = watch }; Parallel.ForEach(BotFactory.Build(c, s + 1, bots), bot => sim.Run(bot)); all[s] = watch.Seen; }
        // The test lives: from each seed one first life, each of another bot, because bots stand in the order of their ways to play.
        var few = all.Select((l, s) => l.First(w => w.Bot == s * bots / seeds && w.Index == l.Where(o => o.Bot == s * bots / seeds).Min(o => o.Index))).ToList(); var text = new StringBuilder($"{seeds} seeds with {bots} bots over {days} days, {all.Sum(l => l.Count)} lives. The {seeds} test lives are one first life from each seed, spread over all ways to play; they last {Range(few.Select(l => l.Hours), "0.0")} hours. In all lives: median over the seeds with the 90% range.\n\n");
        text.AppendLine($"| Birthright | Awakens in the {seeds} test lives | In which hour | Of all lives | Of lives of 10 hours or more | In which hour | Mastery 10 in those | Deed done in those | Of the deed, on average |\n|---|---|---|---|---|---|---|---|---|");
        foreach (var id in Playable(c))
        {
            string Of(Func<Watched, bool> which, Func<Watched, bool> does) => Range(all.Where(l => l.Any(which)).Select(l => 100.0 * l.Where(which).Count(does) / l.Count(which)), "0", "%"); string Share(Func<Watched, bool> which) => Of(which, w => w.At[id] is not null); bool Long(Watched w) => w.Hours >= 10; var at = few.Select(w => w.At[id]).OfType<double>().ToList(); var hours = all.Select(l => l.Select(w => w.At[id]).OfType<double>().Order().ToList()).Where(l => l.Count > 0).Select(l => l[l.Count / 2]);
            text.AppendLine($"| {c.Name("birthright", id)} | {at.Count} of {few.Count} | {(at.Count == 0 ? "none" : string.Join(", ", at.Order().Select(h => h.ToString("0.0", CultureInfo.InvariantCulture))))} | {Share(_ => true)} | {Share(Long)} | {Range(hours, "0.0")} | {Of(Long, w => w.Grown.Contains(id))} | {Of(Long, w => w.Done.GetValueOrDefault(id) >= 1)} | {Range(all.Select(l => 100 * l.Where(Long).Select(w => Math.Min(1, w.Done.GetValueOrDefault(id))).DefaultIfEmpty(0).Average()), "0", "%")} |");
        }
        return text.ToString();
    }

    private static string Range(IEnumerable<double> all, string format, string unit = "")
    {
        var v = all.Order().ToList(); if (v.Count == 0) return "none"; string At(double share) => v[(int)Math.Round(share * (v.Count - 1))].ToString(format, CultureInfo.InvariantCulture) + unit; return $"{At(0.5)} [{At(0.05)} to {At(0.95)}]";
    }
}
