using Soulbound.Rules;

namespace Soulbound.Sim;

public sealed record LifeRecord(
    int BotId, string Personality, string Schedule, int LifeIndex, string RaceId, string FinalForm, int MaxStage, int LifeLevel,
    double PlayHours, double[] StageHours, double[] StageDay, double BornDay, double EndDay, int CatalogSkills, int RaceSkills,
    double Essence, int Imprints, string End, bool TurningEnded, int Revived, int MaxMastery, List<string> Skills, List<string> Purchases, string? DeathImprint);

public sealed class BotAgent
{
    public required int Id { get; init; }
    public required string Personality { get; init; }
    public required string Schedule { get; init; }
    public required double HoursPerDay { get; init; }
    public required Random Rng { get; init; }
    public required PersonalityConfig P { get; init; }
    public SoulRecord Soul { get; } = new();
    public LifeState Life { get; set; } = null!;
    public string Region { get; set; } = "sunfields";
    public double Clock { get; set; }          // real minutes since the turning opened
    public List<LifeRecord> Lives { get; } = [];
    public int RevivedThisLife { get; set; }
    public int FallsTotal { get; set; }
    public int RevivedTotal { get; set; }
    public int FinishedOffTotal { get; set; }
}

/// <summary>Plays one bot through a turning. Bots choose actions; the Rules library decides what happens.</summary>
public sealed class Simulator(ContentSet content, int days)
{
    private readonly ContentSet _c = content;
    private readonly GameConfig _cfg = content.Config;

    public void Run(BotAgent bot)
    {
        StartLife(bot);
        for (var day = 0; day < days; day++)
        {
            var budget = bot.HoursPerDay * 60;
            bot.Clock = day * 1440.0 + bot.Rng.NextDouble() * (1440 - budget);
            LifeEngine.Advance(bot.Life, Math.Max(0, bot.Clock - bot.Life.ClockMinutes), playing: false);
            while (budget > 0)
            {
                var before = bot.Life;
                var seconds = Step(bot);
                var minutes = seconds / 60.0;
                if (ReferenceEquals(before, bot.Life)) LifeEngine.Advance(bot.Life, minutes, playing: true);
                bot.Clock += minutes; budget -= minutes;
                if (!ReferenceEquals(before, bot.Life)) { bot.Life.ClockMinutes = bot.Clock; bot.Life.BornClockMinutes = bot.Clock; bot.Life.StageLog[0] = new StageReach(1, 0, bot.Clock, 1); }
            }
        }
        // The turning closing is a peaceful passing: everyone still alive is distilled, with no death imprint (World tab).
        Record(bot, "turning ended", turningEnded: true, SoulEngine.Distill(_c, bot.Soul, bot.Life));
    }

    private void StartLife(BotAgent bot)
    {
        var race = SoulEngine.DrawRace(_c, bot.Soul, bot.Rng);
        bot.Life = LifeEngine.Create(_c, race, bot.Clock, bot.Soul);
        bot.Region = "sunfields"; bot.RevivedThisLife = 0;
        bot.Life.CurrentRegion = bot.Region; bot.Life.VisitedRegions.Add(bot.Region);
    }

    private void Record(BotAgent bot, string end, bool turningEnded, Distillation d)
    {
        var l = bot.Life;
        var stageHours = Enumerable.Repeat(double.NaN, 8).ToArray(); var stageDay = Enumerable.Repeat(double.NaN, 8).ToArray();
        foreach (var s in l.StageLog) { stageHours[s.Stage] = s.PlayMinutes / 60; stageDay[s.Stage] = s.ClockMinutes / 1440; }
        var earned = l.EarnedThisLife.Distinct().ToList();   // earned this life: echoes do not count, an evolved skill counts both steps
        bot.Lives.Add(new LifeRecord(bot.Id, bot.Personality, bot.Schedule, bot.Lives.Count + 1, l.Race.Id, l.FormId, l.Stage, l.LifeLevel,
            l.PlayMinutes / 60, stageHours, stageDay, l.BornClockMinutes / 1440, bot.Clock / 1440, l.SkillsUnlocked, l.RaceSkills,
            d.Earned, d.Purchases.Count, end, turningEnded, bot.RevivedThisLife, l.Skills.Values.Select(s => s.Level).DefaultIfEmpty(0).Max(), earned, d.Purchases, d.DeathImprint));
    }

    // ------------------------------------------------------------- one step

    /// <summary>Do one thing; return how many play-seconds it took.</summary>
    private double Step(BotAgent bot)
    {
        var l = bot.Life; var P = bot.P; var rng = bot.Rng;
        var st = LifeEngine.Derive(l);
        if (l.Hp < P.RestBelowHp * st.MaxHp) return Rest(bot, st);
        var region = _c.Regions[bot.Region];
        if (l.Race.Id == "mycelium" && region.Sunlit && IsDaytime(bot)) return Travel(bot);   // open sun drains Manifestation
        var r = rng.NextDouble();
        if ((r -= P.ExploreWeight) < 0) return Explore(bot);
        if ((r -= P.MeditateWeight) < 0) return Meditate(bot);
        if ((r -= P.SpareChance) < 0) return Help(bot);
        if ((r -= P.CraftWeight) < 0) return Craft(bot);
        if (rng.NextDouble() < P.TravelChance) return Travel(bot);
        return Hunt(bot, st, region);
    }

    private bool IsDaytime(BotAgent bot) => bot.Clock % _cfg.Spec.Time.InGameDayRealMinutes < _cfg.Spec.Time.InGameDayRealMinutes / 2;

    private double Rest(BotAgent bot, Stats st)
    {
        var l = bot.Life;
        var seconds = Math.Max(5, (st.MaxHp - l.Hp) / (_cfg.Assumed.Pacing.RestHpRegenPerSecond * st.MaxHp));
        l.Hp = st.MaxHp; l.Motes = st.MaxMotes;
        return seconds;
    }

    private double Explore(BotAgent bot)
    {
        var l = bot.Life; var rng = bot.Rng;
        var found = l.SitesFound.GetValueOrDefault(bot.Region);
        var s = _cfg.Spec.Affinity;
        if (found < _cfg.Assumed.World.DiscoverySitesPerRegion)
        {
            l.SitesFound[bot.Region] = found + 1;
            l.Bump(Counters.Discoveries);
            l.DeedBonus += _cfg.Assumed.Essence.DeedBonuses.GetValueOrDefault("discoveryPer10") / 10.0;
            LifeEngine.AddEvent(l, ["exploration", "scholarship"], s.Base["discovery"], 1, $"discover:{bot.Region}:{found}", s.Outcome.Success);
        }
        if (rng.NextDouble() < _cfg.Assumed.World.TrailChance) l.Bump(Counters.TrailsFollowed);
        if (rng.NextDouble() < _cfg.Assumed.World.SneakChance) LifeEngine.AddEvent(l, ["stealth", "exploration"], s.Base["craft"], 1, $"sneak:{bot.Region}:{rng.Next(6)}", s.Outcome.Success);
        AfterAction(bot);
        return _cfg.Assumed.Pacing.ExploreSecondsPerDiscovery;
    }

    private double Meditate(BotAgent bot)
    {
        var l = bot.Life; var region = _c.Regions[bot.Region]; var s = _cfg.Spec.Affinity;
        l.Bump(Counters.Meditations);
        if (region.HasShrine) l.Bump(Counters.ShrinesMeditated);
        LifeEngine.AddEvent(l, ["meditation"], s.Base["craft"], 1, $"meditate:{bot.Region}", s.Outcome.Success);
        AfterAction(bot);
        return _cfg.Assumed.Pacing.MeditationSeconds;
    }

    private double Help(BotAgent bot)
    {
        var l = bot.Life; var s = _cfg.Spec.Affinity;
        l.Bump(Counters.Spares); l.Bump(Counters.Heals, bot.Rng.Next(1, 4));
        LifeEngine.AddEvent(l, ["mercy", "life"], s.Base["spare"], 1, $"spare:{bot.Region}:{bot.Rng.Next(4)}", s.Outcome.Success);
        AfterAction(bot);
        return _cfg.Assumed.Pacing.HelpSeconds;
    }

    private double Craft(BotAgent bot)
    {
        var l = bot.Life; var s = _cfg.Spec.Affinity;
        l.Bump(Counters.Crafts);
        LifeEngine.AddEvent(l, ["crafting"], s.Base["craft"], 1, $"craft:{bot.Region}:{bot.Rng.Next(5)}", s.Outcome.Success);
        AfterAction(bot);
        return _cfg.Assumed.Pacing.CraftSeconds;
    }

    private double Travel(BotAgent bot)
    {
        var l = bot.Life; var region = _c.Regions[bot.Region]; var rng = bot.Rng;
        var options = region.Neighbors.ToList();
        var unvisited = options.Where(n => !l.VisitedRegions.Contains(n)).ToList();
        var dest = unvisited.Count > 0 && (bot.Personality == "explorer" || rng.NextDouble() < _cfg.Assumed.World.UnvisitedTravelChance) ? unvisited[rng.Next(unvisited.Count)] : options[rng.Next(options.Count)];
        bot.Region = dest; l.CurrentRegion = dest;
        if (l.VisitedRegions.Add(dest))
        {
            l.Bump(Counters.RegionsVisited);
            LifeEngine.AddEvent(l, ["exploration"], _cfg.Spec.Affinity.Base["discovery"], 1, $"arrive:{dest}", _cfg.Spec.Affinity.Outcome.Success);
        }
        AfterAction(bot);
        return _cfg.Spec.Time.RegionCrossingRealMinutes * 60;
    }

    private void AfterAction(BotAgent bot)
    {
        LifeEngine.CheckUnlocks(bot.Life);
        TryEvolve(bot);
    }

    private void TryEvolve(BotAgent bot) => LifeEngine.Evolve(bot.Life, options => options[0]);

    // ------------------------------------------------------------- hunting

    private static readonly string[] TierOrder = ["lesser", "common", "elite", "champion", "calamity"];

    private double Hunt(BotAgent bot, Stats st, RegionDef region)
    {
        var l = bot.Life; var P = bot.P; var rng = bot.Rng; var asm = _cfg.Assumed;
        var level = Math.Max(1, l.LifeLevel + P.TargetLevelOffset);
        var candidates = _c.Creatures.Values.Where(c => c.Regions.Contains(region.Id)).ToList();

        // Judge each option; keep the ones the bot is willing to take.
        var weighted = new List<(CreatureDef Def, int Pack, double Weight)>();
        foreach (var def in candidates)
        {
            var pack = def.Behavior == "swarm" ? rng.Next(asm.Combat.PackSizeBySwarm[0], asm.Combat.PackSizeBySwarm[1] + 1) : 1;
            var predicted = Combat.PredictHpFraction(_c, l, def, level, pack, def.Behavior == "ambusher");
            if (predicted < P.MinHpFractionAfterFight) continue;
            l.ContextsSeen.TryGetValue($"defeat:{def.Id}:{region.Id}:b{level / Math.Max(1, asm.World.CreatureLevelBandWidth)}:p{pack}:h2:d", out var seen);
            var novelty = Math.Pow(1.0 / (1 + seen), P.VarietyPreference);
            var tier = Math.Pow(1 + Array.IndexOf(TierOrder, def.Tier), P.TierPreference * 2);
            weighted.Add((def, pack, Math.Max(1e-6, novelty * tier)));
        }
        if (weighted.Count == 0)
        {
            // Nothing here is safe enough: go somewhere else, or recover first.
            if (l.Hp < st.MaxHp * _cfg.Assumed.Pacing.RestUntilHpFraction) return Rest(bot, st);
            return Travel(bot);
        }
        var pick = rng.NextDouble() * weighted.Sum(w => w.Weight);
        var chosen = weighted[^1];
        foreach (var w in weighted) { pick -= w.Weight; if (pick <= 0) { chosen = w; break; } }

        var seek = asm.Pacing.SeekSecondsBetweenEncounters * (LifeEngine.IsActive(l, "scent_tracking") ? asm.SkillEffects.ScentTrackingSeekMultiplier : 1);
        var def2 = chosen.Def; var foeLevel = level; var packSize = chosen.Pack; var ambush = def2.Behavior == "ambusher";

        // Hazard: something much worse finds the bot.
        var danger = Math.Clamp(region.DangerTier, 0, asm.Hazard.PerEncounterByRegionDanger.Length - 1);
        if (rng.NextDouble() < asm.Hazard.PerEncounterByRegionDanger[danger])
        {
            var upTiers = rng.Next(asm.Hazard.TiersAbove[0], asm.Hazard.TiersAbove[1] + 1);
            var targetTier = Math.Min(TierOrder.Length - 2, Array.IndexOf(TierOrder, def2.Tier) + upTiers);
            var worse = candidates.Where(c => Array.IndexOf(TierOrder, c.Tier) >= targetTier).OrderBy(c => Array.IndexOf(TierOrder, c.Tier)).FirstOrDefault()
                        ?? candidates.OrderByDescending(c => Array.IndexOf(TierOrder, c.Tier)).First();
            def2 = worse; packSize = 1; foeLevel = level + 2; ambush = rng.NextDouble() < asm.Hazard.AmbushChance;
            if (rng.NextDouble() < P.HazardFleeChance && rng.NextDouble() < asm.Combat.FleeSuccessChance) return seek + 5;
        }

        var foes = Enumerable.Range(0, packSize).Select(_ => Combat.MakeFoe(_c, def2, foeLevel)).ToList();
        var opts = new FightOptions
        {
            Region = region, FleeBelowHp = P.FleeBelowHp, Ambush = ambush, Daytime = IsDaytime(bot),
            RangedOpener = bot.Personality != "fighter" && rng.NextDouble() < asm.Bots.RangedOpenerChance,
        };
        var startFrac = l.Hp / st.MaxHp;
        var res = Combat.Fight(_c, l, foes, opts, rng);
        Encounters.Apply(_c, l, res, foes, opts, startFrac, rng);

        if (res.Won && region.HasTown && packSize >= 2 && rng.NextDouble() < asm.World.Towns.DefendChancePerPackFightInTown)
        {
            l.Bump(Counters.TownsDefended);
            l.Bump(Counters.PeopleProtected, rng.Next(asm.World.Towns.PeopleProtectedPerDefense[0], asm.World.Towns.PeopleProtectedPerDefense[1] + 1));
            LifeEngine.AddEvent(l, ["combat", "mercy"], _cfg.Spec.Affinity.Base["kill"], 1, $"defend:{region.Id}:{l.Counter(Counters.TownsDefended)}", _cfg.Spec.Affinity.Outcome.Success);
        }

        if (res.Died) return seek + res.Seconds + Fall(bot, res.KilledBy ?? def2.Id);
        LifeEngine.CheckUnlocks(l);
        TryEvolve(bot);
        return seek + res.Seconds;
    }

    // ------------------------------------------------------------- death

    /// <summary>The character falls. Allies may revive them within the window; otherwise the life ends and the soul is distilled. Returns seconds spent waiting.</summary>
    private double Fall(BotAgent bot, string cause)
    {
        var l = bot.Life; var rev = _cfg.Assumed.Revival; var rng = bot.Rng; var time = _cfg.Spec.Time;
        bot.FallsTotal++;
        if (rng.NextDouble() < rev.AllyRevivalChance)
        {
            var wait = rev.HelpArrivesWithinMinutes[0] + rng.NextDouble() * (rev.HelpArrivesWithinMinutes[1] - rev.HelpArrivesWithinMinutes[0]);
            l.DriftTouchedUntilMinute = l.ClockMinutes + wait + rev.DriftTouchedInGameDays * time.InGameDayRealMinutes;
            l.Hp = LifeEngine.Derive(l).MaxHp * rev.RevivedHpFraction;
            bot.RevivedThisLife++; bot.RevivedTotal++;
            return wait * 60;
        }
        double waited;
        if (rng.NextDouble() < rev.LetGoImmediatelyChance) { waited = 0; bot.FinishedOffTotal++; }
        else waited = time.RevivalWindowRealMinutes;
        var distillation = SoulEngine.Distill(_c, bot.Soul, l, cause);
        Record(bot, $"died to {cause}", turningEnded: false, distillation);
        StartLife(bot);
        return waited * 60;   // the new life starts after the wait
    }
}
