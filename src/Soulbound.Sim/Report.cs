using System.Globalization;
using System.Text;
using System.Text.Json;
using Soulbound.Rules;

namespace Soulbound.Sim;

public static class Num
{
    public static double Percentile(IReadOnlyList<double> sorted, double p)
    {
        if (sorted.Count == 0) return double.NaN;
        var pos = p * (sorted.Count - 1); var lo = (int)Math.Floor(pos); var hi = (int)Math.Ceiling(pos);
        return sorted[lo] + (sorted[hi] - sorted[lo]) * (pos - lo);
    }
    public static double[] Sorted(IEnumerable<double> xs) { var a = xs.Where(x => !double.IsNaN(x)).ToArray(); Array.Sort(a); return a; }
    public static double Mean(IReadOnlyList<double> xs) => xs.Count == 0 ? double.NaN : xs.Average();
    public static double Max(IReadOnlyList<double> xs) => xs.Count == 0 ? double.NaN : xs.Max();
    public static string F(double x, string fmt = "0.0") => double.IsNaN(x) ? "–" : x.ToString(fmt, CultureInfo.InvariantCulture);
}

public sealed record RunInfo(int Seed, int Bots, int Days, Dictionary<string, int> Mix, Dictionary<string, int> Schedules, int TopUpBots = 0, int MinLivesPerRace = 0);

public static class ReportBuilder
{
    // Spec "Target playtime" column, read as cumulative playtime to reach each stage.
    private static readonly (int Stage, string Label, double Lo, double Hi)[] StageTargets =
    [
        (2, "Stage 2", 3, 4), (3, "Stage 3", 6, 6), (4, "Stage 4", 8, 8), (5, "Stage 5", 17, 17), (6, "Stage 6", 25, 25), (7, "Apex (Stage 7)", 70, 70),
    ];
    private const double Tolerance = 0.25;   // "about N hours": the median passes if within ±25% of the target

    public static (string Markdown, object Json) Build(ContentSet c, RunInfo run, List<BotAgent> bots, List<BotAgent>? topUps = null)
    {
        topUps ??= [];
        var lives = bots.SelectMany(b => b.Lives).ToList();
        // A turning ending is a peaceful passing, so every life is distilled: some died, the rest were still alive when the turning closed.
        var ended = lives;
        var died = lives.Where(l => l.Died).ToList();
        var sb = new StringBuilder();
        void L(string s = "") => sb.AppendLine(s);
        var json = new Dictionary<string, object>();

        L("# Soulbound Chronicles — Phase 1 simulator report");
        L();
        L($"Seed **{run.Seed}** · **{run.Bots}** bots · **{run.Days}** simulated days · {lives.Count} lives: {died.Count} ended in a death, {lives.Count - died.Count} were still alive when the turning closed (a peaceful passing: distilled like any other life, with no death imprint)");
        L();
        L("**One seed.** A single run is for debugging and determinism checks. Spec 'Sample size and comparisons': judge results and changes with a batch of 20 seeds at 1,000 bots (`tools/batch.py`), reported as medians with 90% ranges and paired differences. Rows with fewer than 100 lives are too few to read from one run.");
        L();
        L($"Bot mix (the spec's 25/15/15/10/15 shares renormalised): {string.Join(", ", run.Mix.Select(kv => $"{kv.Value} {kv.Key}"))}. Schedules: {string.Join(", ", run.Schedules.Select(kv => $"{kv.Value} {kv.Key}"))}.");
        L($"Content: {c.Races.Count} races, {c.SimulatedSkills.Count()} skills, {c.SimulatedCreatures.Count()} creatures in {c.SimulatedCreatures.Select(x => x.Family).Distinct().Count()} families, {c.Regions.Count} regions.");
        var locked = c.Races.Values.SelectMany(r => r.Forms).Count(f => !FormDeeds.Simulated(f));
        var allForms = c.Races.Values.SelectMany(r => r.Forms).Count();
        L($"{locked} of {allForms} evolution forms need systems Phase 1 does not simulate (armies, factions, oaths, Mythic foes), so those branches are marked **not testable yet** and stay locked.");
        L();

        // ---- time to each stage
        L("## Share of all lives that reached each stage by 5, 10, 20 and 40 play hours");
        L();
        L("Every life is in the denominator, including lives that never evolved, so a slow or stuck group shows as a low share and not as a hole in the table. Play hours since birth. The Target column is the Numbers tab's playtime for the stage.");
        L();
        var cutoffs = new[] { 5.0, 10.0, 20.0, 40.0 };
        L($"| Stage | Target (h) | by 5 h | by 10 h | by 20 h | by 40 h | Ever (of {lives.Count}) |");
        L("|---|---|---|---|---|---|---|");
        string Share(IEnumerable<LifeRecord> ls, int stage, double h) { var all = ls.ToList(); return all.Count == 0 ? "–" : $"{Num.F(100.0 * all.Count(l => l.StageHours[stage] <= h) / all.Count, "0")}%"; }
        var shareRows = new List<object>(); var stageRows = new List<object>(); var verdicts = new List<string>();
        foreach (var (stage, label, lo, hi) in StageTargets)
        {
            var target = lo == hi ? $"~{lo}" : $"{lo}–{hi}";
            var ever = lives.Count(l => !double.IsNaN(l.StageHours[stage]));
            L($"| {label}{(stage >= 6 ? " (not testable yet)" : "")} | {target} | {string.Join(" | ", cutoffs.Select(h => Share(lives, stage, h)))} | {ever} ({Num.F(100.0 * ever / Math.Max(1, lives.Count), "0")}%) |");
            shareRows.Add(new { stage = label, target, n = lives.Count, ever, share = cutoffs.Select(h => (double)lives.Count(l => l.StageHours[stage] <= h) / Math.Max(1, lives.Count)).ToArray() });
            var hrs = Num.Sorted(lives.Select(l => l.StageHours[stage])); var med = Num.Percentile(hrs, 0.5);
            var verdict = hrs.Length < 10 ? (hrs.Length == 0 ? "NOT REACHED" : "too few lives") : (med >= lo * (1 - Tolerance) && med <= hi * (1 + Tolerance) ? "PASS" : med < lo ? "FAST" : "SLOW");
            verdicts.Add(verdict);
            stageRows.Add(new { stage = label, target, n = hrs.Length, p25 = Num.Percentile(hrs, 0.25), median = med, p75 = Num.Percentile(hrs, 0.75), verdict });
        }
        json["stageShares"] = new { cutoffsHours = cutoffs, denominator = lives.Count, rows = shareRows };
        json["timeToStage"] = stageRows;
        L();
        L($"Lives that ended before each cutoff: {string.Join(", ", cutoffs.Select(h => $"{lives.Count(l => l.PlayHours < h)} of {lives.Count} before {h:0} h"))} (lives that ended, by death or by the turning closing, before that many play hours). Such a life could not have reached a stage after it ended, so a low 40-hour share is partly a short-life effect, not only slow pacing.");
        L();
        L("The same, by personality. Stage 2 is the first evolution, so it is the cleanest pacing comparison across playstyles. The median is over the lives that got there; the shares have every life in the denominator.");
        L();
        L("| Personality | Lives | Stage 2 by 5 h | by 10 h | by 20 h | by 40 h | Ever | Median h to Stage 2 (those who got there) | vs Fighter |");
        L("|---|---|---|---|---|---|---|---|---|");
        double Stage2Median(string p) => Num.Percentile(Num.Sorted(lives.Where(l => l.Personality == p).Select(l => l.StageHours[2])), 0.5);
        var fighterMed = Stage2Median("fighter");
        var p2Rows = new List<object>();
        foreach (var p in run.Mix.Keys)
        {
            var ls = lives.Where(l => l.Personality == p).ToList();
            var ever = ls.Count(l => !double.IsNaN(l.StageHours[2])); var med = Stage2Median(p);
            var within = !double.IsNaN(med) && !double.IsNaN(fighterMed) && med <= 1.5 * fighterMed;
            var rel = double.IsNaN(med) ? "never" : p == "fighter" ? "–" : $"{Num.F(med / fighterMed, "0.0")}× ({(within ? "within 50%" : "outside 50%")})";
            L($"| {p} | {ls.Count} | {string.Join(" | ", cutoffs.Select(h => Share(ls, 2, h)))} | {ever} ({Num.F(100.0 * ever / Math.Max(1, ls.Count), "0")}%) | {Num.F(med)} | {rel} |");
            p2Rows.Add(new { personality = p, lives = ls.Count, ever, share = cutoffs.Select(h => ls.Count == 0 ? 0 : (double)ls.Count(l => l.StageHours[2] <= h) / ls.Count).ToArray(), medianHoursToStage2 = med, ratioToFighter = med / fighterMed, withinHalf = within });
        }
        json["stage2ByPersonality"] = p2Rows;
        L();
        L("\"Within 50%\" means a personality's median time to Stage 2 is at most 1.5 times the Fighter median. A personality that mostly never reaches Stage 2 can still show a fast median among the few that do, so read it with the Ever column.");
        L();

        // ---- which Stage 2 branch each personality actually took, by race (read it next to reports/playstyle-audit.md)
        L("Which Stage 2 branch lives actually took, by race and personality (from each life's final form back up the tree). Compare with `reports/playstyle-audit.md`, which lists which playstyles can reach which branch:");
        L();
        string? Stage2Of(RaceDef race, string formId)
        {
            var f = race.Forms.FirstOrDefault(x => x.Id == formId);
            while (f is not null && f.Stage > 2) f = race.Forms.FirstOrDefault(x => f.From.Contains(x.Id));
            return f is { Stage: 2 } ? f.Id : null;
        }
        var branchJson = new List<object>();
        foreach (var race in c.Races.Values)
        {
            var s2 = race.Forms.Where(f => f.Stage == 2).Select(f => f.Id).ToList();
            L($"**{race.Id}**");
            L();
            L($"| Personality | Lives | {string.Join(" | ", s2)} | none yet |");
            L($"|---|---|{string.Concat(s2.Select(_ => "---|"))}---|");
            foreach (var pn in run.Mix.Keys)
            {
                var ls = lives.Where(l => l.Personality == pn && l.RaceId == race.Id).ToList();
                if (ls.Count == 0) continue;
                var counts = s2.Select(b => ls.Count(l => Stage2Of(race, l.FinalForm) == b)).ToList();
                L($"| {pn} | {ls.Count} | {string.Join(" | ", counts)} | {ls.Count - counts.Sum()} |");
                branchJson.Add(new { race = race.Id, personality = pn, lives = ls.Count, branches = s2.Zip(counts).ToDictionary(z => z.First, z => z.Second) });
            }
            L();
        }
        json["stage2Branches"] = branchJson;

        // ---- where the XP comes from
        L("## Where the XP comes from");
        L();
        L("XP per play hour by what the bot was doing, over every life of each personality (the XP is event XP plus creature XP for hunts; the hours are play hours spent on that action, including the wait after a fall). `stale` is the share of affinity events whose context had already been seen at least 3 times (novelty 0.25 or less).");
        L();
        var kinds = bots.SelectMany(b => b.SecondsBy.Keys).Distinct().OrderBy(k => k).ToList();
        L($"| Personality | All actions | {string.Join(" | ", kinds)} | stale |");
        L($"|---|---|{string.Join("|", kinds.Select(_ => "---"))}|---|");
        var xpRows = new List<object>();
        foreach (var p in run.Mix.Keys)
        {
            var bs = bots.Where(b => b.Personality == p).ToList();
            double X(string k) => bs.Sum(b => b.XpBy.GetValueOrDefault(k)); double H(string k) => bs.Sum(b => b.SecondsBy.GetValueOrDefault(k)) / 3600.0;
            var totalX = kinds.Sum(X); var totalH = kinds.Sum(H);
            var ev = bs.Sum(b => b.EventsBy.Values.Sum()); var stale = bs.Sum(b => b.StaleBy.Values.Sum());
            L($"| {p} | {Num.F(totalX / Math.Max(1e-9, totalH), "0")} | {string.Join(" | ", kinds.Select(k => H(k) < 0.05 ? "–" : $"{Num.F(X(k) / H(k), "0")} ({Num.F(100 * H(k) / Math.Max(1e-9, totalH), "0")}%)"))} | {Num.F(100.0 * stale / Math.Max(1, ev), "0")}% |");
            xpRows.Add(new { personality = p, xpPerHour = totalX / Math.Max(1e-9, totalH), byAction = kinds.ToDictionary(k => k, k => new { xp = X(k), hours = H(k) }), events = ev, staleEvents = stale });
        }
        json["xpByAction"] = xpRows;
        L();
        L("Each cell is XP per hour of that action, with the share of the personality's play time in brackets.");
        L();

        // ---- how far lives get
        L("## How far lives get");
        L();
        L("Highest stage reached when the life ended, whether by death or by the turning closing. The two are kept apart because a life cut off by the calendar says less about danger than one that ended in a fight.");
        L();
        L("| Stage | Died | Turning ended | All lives | Share of all |");
        L("|---|---|---|---|---|");
        var farRows = new List<object>();
        for (var s = 1; s <= 7; s++)
        {
            var e = died.Count(l => l.MaxStage == s); var a = lives.Count(l => l.TurningEnded && l.MaxStage == s);
            L($"| {s} | {e} | {a} | {e + a} | {Num.F(100.0 * (e + a) / Math.Max(1, ended.Count))}% |");
            farRows.Add(new { stage = s, died = e, turningEnded = a });
        }
        json["finalStage"] = farRows;
        var in35 = ended.Count(l => l.MaxStage is >= 3 and <= 5);
        var share35 = 100.0 * in35 / Math.Max(1, ended.Count);
        var in35Died = died.Count(l => l.MaxStage is >= 3 and <= 5);
        L();
        L($"Lives that ended between stages 3 and 5: **{in35} of {ended.Count} ({Num.F(share35)}%)**; counting only deaths, {in35Died} of {died.Count} ({Num.F(100.0 * in35Died / Math.Max(1, died.Count))}%). Spec target: most.");
        var playHours = Num.Sorted(ended.Select(l => l.PlayHours)); var calDays = Num.Sorted(ended.Select(l => l.EndDay - l.BornDay));
        var diedHours = Num.Sorted(died.Select(l => l.PlayHours));
        L($"Life length, all lives: median {Num.F(Num.Percentile(playHours, 0.5))} play hours (p90 {Num.F(Num.Percentile(playHours, 0.9))}), median {Num.F(Num.Percentile(calDays, 0.5))} calendar days. Lives that died: median {Num.F(Num.Percentile(diedHours, 0.5))} play hours. Median final life level {Num.F(Num.Percentile(Num.Sorted(ended.Select(l => (double)l.LifeLevel)), 0.5), "0")} (cap {Formulas.LifeLevelCap(c.Config.Spec.Levels)}), highest {ended.Max(l => l.LifeLevel)}.");
        {
            double[] Spread(double[] v) => [Num.Percentile(v, 0.1), Num.Percentile(v, 0.25), Num.Percentile(v, 0.5), Num.Percentile(v, 0.75), Num.Percentile(v, 0.9)];
            var all = Spread(playHours); var dd = Spread(diedHours);
            L();
            L("**Life length (Simulation tab target: median life about 12 hours of play, most between 6 and 25).** In play hours:");
            L();
            L("| Lives | n | p10 | p25 | median | p75 | p90 | Share between 6 and 25 h |");
            L("|---|---|---|---|---|---|---|---|");
            double Between(double[] v) => v.Length == 0 ? 0 : 100.0 * v.Count(x => x >= 6 && x <= 25) / v.Length;
            L($"| all lives (a life still alive when the turning closed counts its hours so far) | {playHours.Length} | {string.Join(" | ", all.Select(x => Num.F(x)))} | {Num.F(Between(playHours), "0")}% |");
            L($"| lives that died | {diedHours.Length} | {string.Join(" | ", dd.Select(x => Num.F(x)))} | {Num.F(Between(diedHours), "0")}% |");
            L();
            L();
            L("By personality (all lives, hours so far for those still alive):");
            L();
            L("| Personality | Lives | Died | p25 | median | p75 | Median of those that died |");
            L("|---|---|---|---|---|---|---|");
            var byP = new List<object>();
            foreach (var pn in run.Mix.Keys)
            {
                var ls = ended.Where(l => l.Personality == pn).ToList(); var h = Num.Sorted(ls.Select(l => l.PlayHours)); var dh = Num.Sorted(ls.Where(l => l.Died).Select(l => l.PlayHours));
                L($"| {pn} | {ls.Count} | {dh.Length} | {Num.F(Num.Percentile(h, 0.25))} | {Num.F(Num.Percentile(h, 0.5))} | {Num.F(Num.Percentile(h, 0.75))} | {(dh.Length == 0 ? "–" : Num.F(Num.Percentile(dh, 0.5)))} |");
                byP.Add(new { personality = pn, lives = ls.Count, died = dh.Length, p25 = Num.Percentile(h, 0.25), median = Num.Percentile(h, 0.5), p75 = Num.Percentile(h, 0.75), medianDied = dh.Length == 0 ? (double?)null : Num.Percentile(dh, 0.5) });
            }
            json["lifeLengthByPersonality"] = byP;
            L();
            L("Share of play hours spent hunting, by personality: " + string.Join(", ", run.Mix.Keys.Select(pn => { var bs = bots.Where(b => b.Personality == pn).ToList(); var tot = bs.Sum(b => b.SecondsBy.Values.Sum()); return $"{pn} {Num.F(100.0 * bs.Sum(b => b.SecondsBy.GetValueOrDefault("hunt")) / Math.Max(1, tot), "0")}%"; })) + ". Non-fighters pick fights by the predicted HP left (a personality floor, 0.4 to 0.6) and only now and then stretch above their level (risk appetite), so few of their lives meet a lethal fight.");
            L();
            L($"{died.Count} of {ended.Count} lives ({Num.F(100.0 * died.Count / Math.Max(1, ended.Count), "0")}%) ended in a death; the rest were still alive when the turning closed, so their length is a lower bound. The Simulation tab says that if bots taking realistic risks still rarely die, combat is too forgiving and the question goes back to the designer. Read the by-personality table first: it shows who dies, and the appetite values are assumptions.");
            json["lifeLength"] = new { all = new { n = playHours.Length, p10 = all[0], p25 = all[1], median = all[2], p75 = all[3], p90 = all[4], shareBetween6And25 = Between(playHours) }, died = new { n = diedHours.Length, p10 = dd[0], p25 = dd[1], median = dd[2], p75 = dd[3], p90 = dd[4], shareBetween6And25 = Between(diedHours) }, deaths = died.Count, lives = ended.Count };
        }
        var deepLives = ended.Count(l => l.LifeLevel > Formulas.LifeLevelAtStage(c.Config.Spec.Levels, l.MaxStage) + 2 * c.Config.Spec.Levels.StageGates[Math.Min(l.MaxStage, 6) - 1]);
        L($"{deepLives} lives ran more than twice their current form's gate past it. A form whose deed is locked keeps leveling (the spec allows waiting), so a life stuck at stage 5 behind a Stage 6 deed no bot can do piles up levels, and with them Essence.");
        L($"Lives per bot: mean {Num.F(lives.Count / (double)run.Bots)}. Falls: {bots.Sum(b => b.FallsTotal)}, revived by an ally: {bots.Sum(b => b.RevivedTotal)} ({Num.F(100.0 * bots.Sum(b => b.RevivedTotal) / Math.Max(1, bots.Sum(b => b.FallsTotal)))}%), souls let go straight away: {bots.Sum(b => b.FinishedOffTotal)}. Spirits that dispersed instead: {bots.Sum(b => b.DispersedTotal)}.");
        L();
        L("Final stage by personality (all lives):");
        L();
        L("| Personality | Ended | Median stage | Median level | Median play h |");
        L("|---|---|---|---|---|");
        foreach (var p in run.Mix.Keys)
        {
            var ls = ended.Where(l => l.Personality == p).ToList();
            L($"| {p} | {ls.Count} | {Num.F(Num.Percentile(Num.Sorted(ls.Select(l => (double)l.MaxStage)), 0.5), "0")} | {Num.F(Num.Percentile(Num.Sorted(ls.Select(l => (double)l.LifeLevel)), 0.5), "0")} | {Num.F(Num.Percentile(Num.Sorted(ls.Select(l => l.PlayHours)), 0.5))} |");
        }
        L();
        L("Causes of death (top 8):");
        L();
        foreach (var g in died.GroupBy(l => l.End).OrderByDescending(g => g.Count()).Take(8)) L($"- {g.Key}: {g.Count()}");
        L($"- turning ended while alive: {ended.Count - died.Count}");
        L();
        {
            var fighters = lives.Where(l => l.Personality == "fighter").ToList();
            L($"Party model (Numbers tab 'Defeat': a win in a party of 3 or fewer with at least 20% of the damage): {bots.Sum(b => b.PartyFights)} fights in a party ({bots.Sum(b => b.PartyWon)} won, {bots.Sum(b => b.PartyFled)} fled, {bots.Sum(b => b.PartyDied)} died; the player's mean damage share was {Num.F(100.0 * bots.Sum(b => b.PartyShareSum) / Math.Max(1, bots.Sum(b => b.PartyFights)), "0")}%), {bots.Sum(b => b.PartyDefeatWins)} of them wins that met the rule; {bots.Sum(b => b.SoloChampionFights)} Champion or Calamity fights taken solo. Per Fighter life: mean {Num.F(Num.Mean(fighters.Select(l => l.EliteKills).ToList()))} Elite+ kills that counted, {Num.F(Num.Mean(fighters.Select(l => l.ChampionKills).ToList()))} Champion+ kills that counted, {Num.F(Num.Mean(fighters.Select(l => l.DuelsWon).ToList()))} duels won.");
            json["partyModel"] = new { partyFights = bots.Sum(b => b.PartyFights), partyDefeatWins = bots.Sum(b => b.PartyDefeatWins), soloChampionFights = bots.Sum(b => b.SoloChampionFights), fighterMeanDuels = Num.Mean(fighters.Select(l => l.DuelsWon).ToList()), fighterMeanEliteKills = Num.Mean(fighters.Select(l => l.EliteKills).ToList()), fighterMeanChampionKills = Num.Mean(fighters.Select(l => l.ChampionKills).ToList()) };
            L();
        }
        L("Deaths by cause and personality. A hazard is an environmental danger during outdoor activity (Numbers tab); a combat death is a fight that was lost. The rest were still alive when the turning closed.");
        L();
        L("| Personality | Lives | Died in combat | Died to a hazard | Alive at turning end | Share that died |");
        L("|---|---|---|---|---|---|");
        var hazardRows = new List<object>();
        foreach (var p in run.Mix.Keys)
        {
            var ls = lives.Where(l => l.Personality == p).ToList(); var hz = ls.Count(l => l.End == "died to hazard"); var cb = ls.Count(l => l.Died) - hz; var alive = ls.Count(l => l.TurningEnded);
            L($"| {p} | {ls.Count} | {cb} | {hz} | {alive} | {Num.F(100.0 * (hz + cb) / Math.Max(1, ls.Count), "0")}% |");
            hazardRows.Add(new { personality = p, lives = ls.Count, combatDeaths = cb, hazardDeaths = hz, otherDeaths = cb, alive });
        }
        {
            var hzAll = lives.Count(l => l.End == "died to hazard"); var cbAll = lives.Count(l => l.Died) - hzAll;
            L($"| all | {lives.Count} | {cbAll} | {hzAll} | {lives.Count(l => l.TurningEnded)} | {Num.F(100.0 * (hzAll + cbAll) / Math.Max(1, lives.Count), "0")}% |");
        }
        json["hazardDeaths"] = hazardRows;
        L();

        // ---- per race
        L("## By race");
        L();
        L("Every life, by the race it was born as. `n` is the number of lives, so read a rate with its n beside it. Reaching a stage means evolving into a form of that stage; Stage 1 is every life.");
        L();
        var allLives = bots.Concat(topUps).SelectMany(b => b.Lives).ToList();
        L($"Guarantee: at least {run.MinLivesPerRace} lives per race. {run.TopUpBots} extra top-up bots ran (their first life is forced to the short race; they are in this table only, not in the tables above or below). Lives from top-up bots are counted in n.");
        L();
        L("| Race | Lives (n) | of which top-up | Died | Turning ended | Stage 2 | Stage 3 | Stage 4 | Stage 5 | Stage 6 | Apex | Median play h to Stage 2 | to Stage 3 | to Stage 4 |");
        L("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        var raceRows = new List<object>();
        foreach (var rid in c.Races.Values.OrderBy(r => r.Number).Select(r => r.Id))
        {
            var ls = allLives.Where(l => l.RaceId == rid).ToList();
            if (ls.Count == 0) continue;
            var tu = topUps.SelectMany(b => b.Lives).Count(l => l.RaceId == rid);
            var reach = Enumerable.Range(2, 6).Select(s => ls.Count(l => l.MaxStage >= s)).ToArray();
            double Med(int stage) => Num.Percentile(Num.Sorted(ls.Select(l => l.StageHours[stage])), 0.5);
            L($"| {rid} | {ls.Count} | {tu} | {ls.Count(l => l.Died)} | {ls.Count(l => l.TurningEnded)} | {string.Join(" | ", reach.Select(r => $"{r} ({Num.F(100.0 * r / ls.Count, "0")}%)"))} | {Num.F(Med(2))} | {Num.F(Med(3))} | {Num.F(Med(4))} |");
            raceRows.Add(new { race = rid, lives = ls.Count, topUpLives = tu, died = ls.Count(l => l.Died), turningEnded = ls.Count(l => l.TurningEnded), reached = reach, medianHoursToStage = Enumerable.Range(2, 6).Select(Med).ToArray() });
        }
        json["byRace"] = raceRows;
        L();

        // ---- skills
        L("## Skills unlocked per life");
        L();
        var totalSkills = Num.Sorted(lives.Select(l => (double)(l.CatalogSkills + l.RaceSkills)));
        var catalogSkills = Num.Sorted(lives.Select(l => (double)l.CatalogSkills));
        L($"Per life (catalog skills + race skills): mean {Num.F(Num.Mean(totalSkills))}, median {Num.F(Num.Percentile(totalSkills, 0.5))}, p10 {Num.F(Num.Percentile(totalSkills, 0.1))}, p90 {Num.F(Num.Percentile(totalSkills, 0.9))}, max {Num.F(Num.Max(totalSkills), "0")}. Catalog skills alone: median {Num.F(Num.Percentile(catalogSkills, 0.5))}. Spec target: 10–20 per typical life, from a catalog of 200+.");
        L($"The starter catalog has only {c.SimulatedSkills.Count()} skills, so the upper range is out of reach by construction.");
        L();
        L("| Personality | Lives | Median skills | Mean |");
        L("|---|---|---|---|");
        foreach (var p in run.Mix.Keys)
        {
            var s = Num.Sorted(lives.Where(l => l.Personality == p).Select(l => (double)(l.CatalogSkills + l.RaceSkills)));
            L($"| {p} | {s.Length} | {Num.F(Num.Percentile(s, 0.5))} | {Num.F(Num.Mean(s))} |");
        }
        L();
        L("Share of lives that earned each skill (spec telemetry: over 80% is too easy, under 1% too obscure):");
        L();
        L("| Skill | Lives | Share |");
        L("|---|---|---|");
        var skillRows = new List<object>();
        foreach (var s in c.SimulatedSkills.OrderBy(s => s.Number ?? 999))
        {
            var n = lives.Count(l => l.Skills.Contains(s.Id));
            var share = 100.0 * n / Math.Max(1, lives.Count);
            var flag = share > 80 ? " ⚠ too easy" : share < 1 ? " ⚠ too obscure" : "";
            L($"| {c.Name("skill", s.Id)} (#{s.Number}) | {n} | {Num.F(share)}%{flag} |");
            skillRows.Add(new { skill = s.Id, lives = n, share });
        }
        json["skillShares"] = skillRows;
        L();

        // ---- essence
        L("## Soul Essence");
        L();
        var ess = Num.Sorted(ended.Select(l => l.Essence));
        L($"Essence earned per life (died and turning-ended together): mean {Num.F(Num.Mean(ess))}, median {Num.F(Num.Percentile(ess, 0.5))}, p90 {Num.F(Num.Percentile(ess, 0.9))}, max {Num.F(Num.Max(ess))}. Total across the run: {Num.F(ess.Sum(), "0")}.");
        var imp = Num.Sorted(ended.Select(l => (double)l.Imprints));
        L($"Death imprints (free): {died.Count(l => l.DeathImprint is not null)}. Imprints bought per life: mean {Num.F(Num.Mean(imp))}, median {Num.F(Num.Percentile(imp, 0.5), "0")}. Spec target: one or two meaningful imprints per life.");
        L($"Final soul depth: mean {Num.F(bots.Average(b => b.Soul.Depth))}, max {bots.Max(b => b.Soul.Depth)}. A life near stage 4 / level ~35 should earn about 400 Essence; the sim's median stage-4 life earned {Num.F(Num.Percentile(Num.Sorted(ended.Where(l => l.MaxStage == 4).Select(l => l.Essence)), 0.5))}.");
        L();
        L("| Personality | Ended | Median Essence | Mean Essence |");
        L("|---|---|---|---|");
        foreach (var p in run.Mix.Keys)
        {
            var e = Num.Sorted(ended.Where(l => l.Personality == p).Select(l => l.Essence));
            L($"| {p} | {e.Length} | {Num.F(Num.Percentile(e, 0.5))} | {Num.F(Num.Mean(e))} |");
        }
        L();
        L("Rebirth draw (all lives):");
        L();
        foreach (var g in lives.GroupBy(l => l.RaceId).OrderByDescending(g => g.Count())) L($"- {c.Name("race", g.Key)}: {g.Count()} lives ({Num.F(100.0 * g.Count() / lives.Count)}%)");
        L();

        // ---- race parity
        L("## Levels per play hour by race (diagnostic, not the parity target)");
        L();
        L("Life levels gained per play hour, over all lives of the race. This favours races whose lives are short, so it is not judged. The spec's target (XP per hour over the first 12 hours, same bots as each race) needs a batch: `tools/batch.py parity`.");
        L();
        L("| Race | Lives | Levels per play hour | vs average |");
        L("|---|---|---|---|");
        var speeds = lives.GroupBy(l => l.RaceId).ToDictionary(g => g.Key, g => (n: g.Count(), v: (g.Sum(l => l.LifeLevel - 1.0)) / Math.Max(0.01, g.Sum(l => l.PlayHours))));
        var avg = speeds.Values.Average(s => s.v);
        foreach (var (race, (n, v)) in speeds.OrderBy(kv => kv.Key))
        {
            var rel = v / avg - 1;
            L($"| {c.Name("race", race)} | {n} | {Num.F(v, "0.00")} | {Num.F(rel * 100)}% |");
        }
        L();

        // ---- time to kill
        L("## Time-to-kill check (Numbers tab targets)");
        L();
        L("Solo reference fighter (Ember Touch / basic attack mix) against one creature of the tier at equal level, scaled by the party size the target assumes. Level 10.");
        L();
        L("| Fight | Party | Target (s) | Simulated (s) | Verdict |");
        L("|---|---|---|---|---|");
        var ttkFail = false;
        foreach (var (tier, key) in new[] { ("lesser", "lesser"), ("common", "even"), ("elite", "elite"), ("champion", "champion"), ("calamity", "calamity") })
        {
            var target = c.Config.Spec.Combat.TtkTargetsSeconds[key]; var party = c.Config.Spec.Combat.TtkPartySize[key];
            var ttk = Combat.ReferenceTtkSeconds(c, tier, 10, party);
            var ok = ttk >= target[0] * (1 - Tolerance) && ttk <= target[1] * (1 + Tolerance); ttkFail |= !ok;
            L($"| {tier} ({key}) | {party} | {target[0]}–{target[1]} | {Num.F(ttk)} | {(ok ? "PASS" : ttk < target[0] ? "TOO FAST" : "TOO SLOW")} |");
        }
        L();

        // ---- scorecard
        L("## Scorecard against the spec's pass/fail targets");
        L();
        L("| Area | Target | Result | Verdict |");
        L("|---|---|---|---|");
        var apexRow = verdicts[^1];
        L($"| Pacing — Stage 6 and apex | ~25 h and ~70 h of play | {(apexRow == "NOT REACHED" ? "no bot reached the apex" : apexRow)} | not testable yet |");
        L($"| Pacing — where lives end | most between stages 3 and 5 | {Num.F(share35)}% | {(share35 >= 50 ? "PASS" : "FAIL")} |");
        {
            var lm = Num.Percentile(playHours, 0.5); var lb = playHours.Length == 0 ? 0 : 100.0 * playHours.Count(x => x >= 6 && x <= 25) / playHours.Length;
            var lok = lm >= 12 * (1 - Tolerance) && lm <= 12 * (1 + Tolerance) && lb >= 50;
            L($"| Life length | median about 12 h, most between 6 and 25 h | median {Num.F(lm)} h, {Num.F(lb, "0")}% between 6 and 25 h, {Num.F(100.0 * died.Count / Math.Max(1, ended.Count), "0")}% of lives died | {(lok ? "PASS" : "FAIL (see the by-personality table: Fighters die often, the others rarely)")} |");
        }
        L($"| Evolution branches that need parties, settlements or factions | — | {locked} of {allForms} forms | not testable yet |");
        L($"| Races (PvE) | none >25% behind average | needs a first-life batch per race (`tools/batch.py parity`) | not judged here |");
        L($"| Skills per life | 10–20 | median {Num.F(Num.Percentile(totalSkills, 0.5))} | {(Num.Percentile(totalSkills, 0.5) is >= 10 and <= 20 ? "PASS" : "FAIL")} |");
        var medImp = Num.Percentile(imp, 0.5);
        L($"| Imprints per life | 1–2 | median {Num.F(medImp, "0")} | {(medImp is >= 1 and <= 2 ? "PASS" : "FAIL")} |");
        L($"| Time to kill | Numbers tab | see table above | {(ttkFail ? "FAIL" : "PASS")} |");
        L("| Griefing, economy, settlements, tuner, API cost | — | not simulated until later phases | n/a |");
        L();
        L("A miss names its cause in the tables above. Constants the spec does not give live under `assumed` in `data/config.json`; nothing was tuned to make a row pass except as the README's calibration note says.");

        json["summary"] = new
        {
            run.Seed, run.Bots, run.Days, lives = lives.Count, ended = ended.Count,
            shareEndedStage3to5 = share35, medianSkills = Num.Percentile(totalSkills, 0.5), medianEssence = Num.Percentile(ess, 0.5), medianImprints = medImp,
        };
        json["lives"] = lives.Select(l => new
        {
            l.BotId, l.Personality, l.Schedule, l.LifeIndex, l.RaceId, l.FinalForm, l.MaxStage, l.LifeLevel, l.PlayHours, l.StageHours, l.BornDay, l.EndDay, l.CatalogSkills, l.RaceSkills, l.Essence, l.Imprints, l.End, l.TurningEnded, l.Revived, l.DeathImprint, l.TopForm, l.TargetBranch, l.DuelsWon, l.EliteKills, l.ChampionKills, l.XpAtHours, l.GrewHours, l.Mastery7Hours, l.Mastery10Hours,
        }).ToList();
        return (sb.ToString(), json);
    }
}
