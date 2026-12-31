namespace Soulbound.Rules;

/// <summary>
/// The deeds that only the forms of the playable races ask for. What each word means is approved: "a champion" is a creature of that tier or above, a town is saved when a Champion led the raid, and so on.
/// The simulator does none of them, so for its lives these forms stay locked as before.
/// </summary>
public static class FormDeeds
{
    // counted in a played life
    public const string TownsSaved = "towns_saved", TownsSavedGently = "towns_saved_gently", GatesHeld = "gates_held", LivesSaved = "lives_saved", FactionsUnited = "factions_united", CalamityKills = "calamity_kills",
        KillsFromDark = "kills_from_dark", Assassinations = "assassinations", GuardedAssassinations = "guarded_assassinations", RangedKillsMoving = "ranged_kills_moving", LongKillsInWind = "long_kills_in_wind",
        ForestThreats = "forest_threats", ForestChampions = "forest_champions", FightsLed = "fights_led", PackChampions = "pack_champions", GreatBeastsAlone = "great_beasts_alone", GreatBeastsBarehanded = "great_beasts_barehanded",
        SpellsCast = "spells_cast", NightsUnderStars = "nights_under_stars", NightsUnderMoon = "nights_under_moon", DaysUnderground = "days_underground",
        Masterworks = "masterworks", RunedMasterworks = "runed_masterworks", RareForgings = "rare_forgings", LegendariesForged = "legendaries_forged", SalvageCrafts = "salvage_crafts",
        CrystalsAbsorbed = "crystals_absorbed", SlimesMerged = "slimes_merged", GearDestroyed = "gear_destroyed", RiftAbsorbs = "rift_absorbs", BossesAbsorbed = "bosses_absorbed", OathDays = "oath_days",
        FoesInfected = "foes_infected", SpellsReflected = "spells_reflected", GreatSpellsReflected = "great_spells_reflected", EscapesUnseen = "escapes_unseen";
    /// <summary>Different things: factions whose leader received this life while it was Honored, skills at the highest mastery, aspects cast, caves walked to the end, dungeons gone to the bottom of, hearts of a mountain, and who has helped to win a fight.</summary>
    public const string LoyalFactions = "loyal_factions", SkillsMastered = "skills_mastered", AspectsCast = "aspects_cast", CaveSystems = "cave_systems", DungeonDepths = "dungeon_depths", MountainHearts = "mountain_hearts", AlliesLed = "allies_led";

    public static readonly HashSet<string> Counted = [TownsSaved, TownsSavedGently, GatesHeld, LivesSaved, FactionsUnited, CalamityKills, KillsFromDark, Assassinations, GuardedAssassinations, RangedKillsMoving, LongKillsInWind, ForestThreats, ForestChampions,
        FightsLed, PackChampions, GreatBeastsAlone, GreatBeastsBarehanded, SpellsCast, NightsUnderStars, NightsUnderMoon, DaysUnderground, Masterworks, RunedMasterworks, RareForgings, SalvageCrafts, CrystalsAbsorbed, SlimesMerged, GearDestroyed, RiftAbsorbs, BossesAbsorbed, Counters.OathsFulfilled, OathDays, FoesInfected, SpellsReflected, GreatSpellsReflected, EscapesUnseen];
    public static readonly HashSet<string> CountedSets = [LoyalFactions, SkillsMastered, AspectsCast, CaveSystems, DungeonDepths, MountainHearts, AlliesLed];

    /// <summary>
    /// What some form asks for and nothing counts yet, with the part of the game it waits for. Whoever builds that part counts the deed, takes it off here and puts it on the list in assumed.slice.deeds. The evolution page marks these forms as out of reach.
    /// </summary>
    public static readonly Dictionary<string, string> Waiting = new()
    {
        [Counters.Meditations] = "resting", [Counters.ShrinesMeditated] = "resting",
        // This one is counted already, but no craft skill in the game aims above Masterwork.
        [LegendariesForged] = "a craft skill above Master Smith",
        ["spirits_met"] = "animal spirits", ["spirits_bound"] = "animal spirits", ["great_spirits_met"] = "animal spirits", ["great_spirits_bound"] = "animal spirits", ["ancestors_met"] = "animal spirits", ["slept_in_mountain"] = "resting",
        ["people_fooled"] = "race skills", ["shapes_held"] = "race skills", ["foes_hexed"] = "race skills", ["cured_or_cursed"] = "race skills", ["sacred_totems"] = "race skills",
        ["full_moons_hunted"] = "the calendar", ["storms_at_leyline"] = "the calendar", ["celestial_events"] = "the calendar", ["events_foretold"] = "the calendar", ["rifts_entered"] = "rifts",
        ["weaves_designed"] = "weaves of one's own", ["compounds_woven"] = "weaves of one's own", ["raids_led"] = "parties", ["apprentices_taught"] = "apprentices", ["followers"] = "followers", ["factions_brokered"] = "quests between factions",
        ["armies_won"] = "armies", ["tribe_wars_won"] = "armies", ["sieges_defended"] = "sieges", ["sieges_broken"] = "sieges", ["siege_engines_built"] = "sieges", ["walls_dissolved"] = "sieges",
        ["lands_stewarded"] = "settlements", ["lands_grown"] = "settlements", ["undercities_ruled"] = "settlements", ["fortress_days"] = "settlements", ["captured_town_days"] = "settlements", ["goblin_towns_founded"] = "settlements",
        ["colony_raids"] = "settlements", ["colony_size"] = "settlements", ["colony_days"] = "settlements", ["clans_founded"] = "clans",
        ["forests_restored"] = "a land that changes", ["sacred_trees"] = "a land that changes", ["rivals_overthrown"] = "schemes", ["leaders_toppled"] = "schemes", ["heists"] = "schemes"
    };

    /// <summary>Whether a form's rule may ask for this. The other races have only what the simulator counts.</summary>
    internal static bool Knows(string name) => Counted.Contains(name) || CountedSets.Contains(name) || LiveCounters.All.Contains(name) || LiveCounters.Sets.Contains(name) || Waiting.ContainsKey(name);

    /// <summary>Whether a life in the simulator could ever meet a form's rule: all it asks for is something the simulator counts.</summary>
    public static bool Simulated(FormDef f) => f.Rule is { } rule && rule.TrueForAll(Simulated);
    private static bool Simulated(Clause c) => (c.Counter is not { } ct || Counters.All.Contains(ct)) && (c.Distinct is not { } d || Counters.DistinctSets.Contains(d)) && (c.AnyOf is not { } any || any.Exists(Simulated));

    /// <summary>The most factions this life has the loyalty of right now of which no two have a feud.</summary>
    internal static int United(LifeState l)
    {
        var all = (l.DistinctItems(LoyalFactions) ?? new HashSet<string>()).Where(id => Reputation.TierOf(l, id) >= Tier.Honored).ToList(); var defs = l.Content.Factions.Factions;
        bool Feud(string a, string b) => defs.Exists(f => f.Id == a && f.Feuds.Contains(b) || f.Id == b && f.Feuds.Contains(a));
        int Most(int from, List<string> with) { var best = with.Count; for (var i = from; i < all.Count; i++) if (!with.Exists(w => Feud(w, all[i]))) best = Math.Max(best, Most(i + 1, [.. with, all[i]])); return best; }
        return Most(0, []);
    }
}

/// <summary>What a life remembers so that its deeds are counted right. Saved with it.</summary>
public sealed class DeedRecord
{
    /// <summary>The day of its own play for which <see cref="Today"/> holds, and who was saved on it. Nobody counts twice in a day.</summary>
    public int Day { get; internal set; } = -1;
    public HashSet<string> Today { get; } = [];
    /// <summary>Materials it got by taking things apart and hasn't used yet.</summary>
    public Dictionary<string, int> Salvaged { get; } = [];
    /// <summary>In the raid going on: the player went too far from the gate, and what the guards did to the one who leads it.</summary>
    public bool Strayed { get; internal set; }
    public double GuardsDid { get; internal set; }

    internal void Keep(Keeper k) { Day = k.It(Day); k.All(Today); k.All(Salvaged, k.Text, k.It); Strayed = k.It(Strayed); GuardsDid = k.It(GuardsDid); }
}

/// <summary>Counts the deeds of <see cref="FormDeeds"/>. The rest of the fight calls in here with one line where something happens. A mirror counts nothing.</summary>
public sealed partial class LiveCombat
{
    private FormDeedValues FormWords => _c.Config.Assumed.FormDeeds;

    /// <summary>Who was struck from hiding, and when. One that has struck back since isn't in it.</summary>
    private readonly Dictionary<Foe, double> _surprised = [];
    /// <summary>Who has done something in this fight on the player's side.</summary>
    private readonly HashSet<string> _helpers = [];
    /// <summary>The last shot left the hand while its owner was moving.</summary>
    private bool _shotMoving;
    /// <summary>Of the night so far: whether its dusk was seen, whether the player was outside all along, how long it is, and for how long stars were overhead.</summary>
    private bool _sawDusk, _moonlit; private double _nightLong, _starry;
    /// <summary>0 before anybody has looked, 1 by day, 2 by night.</summary>
    private int _daylight;
    /// <summary>Gusts blow where the player stands, as in some halls of a dungeon. The caller sees that.</summary>
    public bool InGusts { get; set; }

    // ---- blows ---------------------------------------------------------------------------------------

    /// <summary>A blow or shot begins.</summary>
    private void DeedBegins() => _shotMoving = StillSeconds < 0.1;

    /// <summary>Something of the player's hurt a foe. <paramref name="hiding"/>: it came out of hiding.</summary>
    private void CountStrike(Foe foe, bool hiding, bool shot)
    {
        if (Mirrors || !Counts(foe) || foe.CalledBy is not null) return; if (hiding) _surprised[foe] = Time; if (foe.Alive || !InEarnest(foe)) return;
        if (hiding && Dim) Life.Bump(FormDeeds.KillsFromDark);
        if (_surprised.TryGetValue(foe, out var at) && Time - at <= FormWords.AssassinationSeconds)
        {
            Life.Bump(FormDeeds.Assassinations);
            if (Around?.Invoke(FormWords.GuardMeters).Count(f => f != foe && f.Fights && f.Def.Family == foe.Def.Family && !Sleeps(f)) >= FormWords.Guards) Life.Bump(FormDeeds.GuardedAssassinations);
        }
        if (!shot) return; if (_shotMoving) Life.Bump(FormDeeds.RangedKillsMoving); if (InGusts || _sky == Weather.Storm) Life.Bump(FormDeeds.LongKillsInWind);
    }
    /// <summary>It strikes, so whoever kills it now is no assassin.</summary>
    private void DeedsAlone() { _surprised.Clear(); _helpers.Clear(); }
    private void StruckBack(Foe foe) => _surprised.Remove(foe);

    private void Helps(string who) { if (!Mirrors) _helpers.Add(who); }

    /// <summary>The fight is over.</summary>
    private void CountFormDeeds(IReadOnlyCollection<Foe> pack)
    {
        var players = Shared?.Players ?? 1; var helped = _helpers.Count > 0 || players > 1; var defeat = Encounters.Defeat(_result, players, Spec); _surprised.Clear(); if (Mirrors) { _helpers.Clear(); return; }
        if (_result.Won && helped && pack.Count > 0) { Life.Bump(FormDeeds.FightsLed); foreach (var who in _helpers) Life.AddDistinct(FormDeeds.AlliesLed, who); if (players > 1) Life.AddDistinct(FormDeeds.AlliesLed, "player"); }
        var forest = _c.Lands.Lands.Exists(l => l.Id == Region.Id && l.Forest) && !Outside.Below; var slime = Life.Race.Kind == "slime";
        // Bare hands: a weapon can't be taken up in a fight, so what is in the hands now was in them all along.
        var bare = Unarmed && Life.Belongings?.Off is null && !helped && !_result.UsedMagic && !_result.UsedCharge && !_result.Ranged && !_trapHurt;
        var killed = _result.Killed.Where(f => InEarnest(f) && !Encounters.Emptied(Life, f)).ToList();
        if (forest && _result.Won && killed.Exists(f => FormWords.ThreatKinds.Contains(f.Def.Id) || FormWords.ThreatFamilies.Contains(f.Def.Family) || f.Def.Tags.Intersect(FormWords.ThreatTags).Any())) Life.Bump(FormDeeds.ForestThreats);
        foreach (var foe in killed)
        {
            var great = foe.Def.Tier is "champion" or "calamity"; var boss = foe.Def.Tier == "calamity";
            if (boss && defeat) Life.Bump(FormDeeds.CalamityKills); if (great && defeat && forest) Life.Bump(FormDeeds.ForestChampions);
            if (great && defeat && foe.Def.Family == "beast")
            {
                if (helped) Life.Bump(FormDeeds.PackChampions); else if (!Life.Pack.Followers.Any(b => !b.Down && Life.Pack.Fights(b))) Life.Bump(FormDeeds.GreatBeastsAlone); if (bare) Life.Bump(FormDeeds.GreatBeastsBarehanded);
            }
            if (!slime) continue;
            if (foe.Def.Id == "slime") Life.Bump(FormDeeds.SlimesMerged); if (FormWords.Geared.Contains(foe.Def.Id)) Life.Bump(FormDeeds.GearDestroyed); if (foe.Def.Family == "void") Life.Bump(FormDeeds.RiftAbsorbs); if (boss && defeat) Life.Bump(FormDeeds.BossesAbsorbed);
        }
        _helpers.Clear(); _trapHurt = false;
    }
    private bool _trapHurt;

    // ---- people --------------------------------------------------------------------------------------

    /// <summary>Somebody is alive because of the player. Each person counts once a day.</summary>
    public void SavesLife(string who)
    {
        if (Mirrors) return; var d = Life.Deeds; if (d.Day != Today) { d.Day = Today; d.Today.Clear(); }
        if (d.Today.Add(who)) Life.Bump(FormDeeds.LivesSaved);
    }
    /// <summary>The player has treated the wound of somebody else. Each person counts once a day.</summary>
    private void HealsPerson(string who)
    {
        if (Mirrors) return; var d = Life.Deeds; if (d.Day != Today) { d.Day = Today; d.Today.Clear(); }
        if (d.Today.Add($"healed:{who}")) Life.Bump(Counters.Heals);
    }

    /// <summary>A word with somebody. The leader of a faction that honors this life gives it their loyalty.</summary>
    private void Audience(PersonDef p)
    {
        if (Mirrors || !People.Leads(p) || p.Faction is not { Length: > 0 } faction || Reputation.TierOf(Life, faction) < Tier.Honored) return;
        Life.AddDistinct(FormDeeds.LoyalFactions, faction); var united = FormDeeds.United(Life); var had = Life.Counter(FormDeeds.FactionsUnited); if (united > had) Life.Bump(FormDeeds.FactionsUnited, united - had);
    }

    /// <summary>The player is farther from the gate than somebody who holds it.</summary>
    public void FarFromGate(double meters) { if (Life.Quests.Raid is not null && meters > FormWords.GateMeters) Life.Deeds.Strayed = true; }
    private void RaidBegins() => (Life.Deeds.Strayed, Life.Deeds.GuardsDid) = (false, 0);
    private void GuardHurts(Foe foe, double harm) { if (foe.Def.Id == RaidValues.Champion) Life.Deeds.GuardsDid += harm; }

    /// <summary>A guard strikes somebody this player fights, and so has a part in that fight.</summary>
    public void GuardHelps(Foe foe, int guard) { if (InFight && _foes.Contains(foe)) Helps(Life.Quests.Raid?.Defenders[guard] ?? RaidValues.Guards[guard]); }

    /// <summary>The Champion was beaten, nearly all of it by the player's own hand, who never went far from the gate. In a shared world the region sees that.</summary>
    private bool HeldGate(IReadOnlyCollection<Foe> foes) => !Life.Deeds.Strayed && Shared is null && foes.FirstOrDefault(f => f.Def.Id == RaidValues.Champion) is { } lead && (!lead.Alive || lead.GaveUp) && Life.Deeds.GuardsDid <= (1 - FormWords.GateShare) * lead.MaxHp;

    /// <summary>The town was defended. It was saved if a Champion led them.</summary>
    /// <param name="killed">This player killed one of them.</param>
    private void CountRaid(Raid raid, bool killed, bool alone)
    {
        if (Mirrors || !raid.ByAChampion) return; Life.Bump(FormDeeds.TownsSaved); if (!killed) Life.Bump(FormDeeds.TownsSavedGently); if (alone) Life.Bump(FormDeeds.GatesHeld);
        foreach (var guard in raid.Defenders.Where((_, i) => i < raid.Guards.Length && raid.Guards[i] >= 0).Take(FormWords.LivesOfATown)) SavesLife(guard);
    }

    // ---- places and nights ---------------------------------------------------------------------------

    /// <summary>The player stands in this room of a dungeon. Its last floor counts as its bottom; where there is only one floor, that is the room of the core.</summary>
    public void Reaches(DungeonPlan den, int room)
    {
        if (Mirrors || Fallen || den.CoreRoom is not { } core || room < 0 || room >= den.Rooms.Count) return; var at = den.Rooms[room];
        if ((core.Floor > 0 ? at.Floor == core.Floor : at.Number == core.Number) && !Life.HasMet(FormDeeds.DungeonDepths, den.Id)) Life.AddDistinct(FormDeeds.DungeonDepths, den.Id);
        if (den.Core == "heart" && at.Number == core.Number && !Life.HasMet(FormDeeds.MountainHearts, den.Id) && _c.Lands.Lands.Find(l => l.Id == Region.Id) is { } land && (land.Below || land.Terrain.Range > 0)) Life.AddDistinct(FormDeeds.MountainHearts, den.Id);
    }

    /// <summary>One more chamber of a cave. With the last of them it is known whole.</summary>
    private void CountCave(Findable cave, int of) { if (!Mirrors && of > 0 && Enumerable.Range(0, of).All(i => Life.HasMet("caves", $"{cave.Id}.{i}"))) Life.AddDistinct(FormDeeds.CaveSystems, cave.Id); }

    /// <summary>Time passes for whoever stands.</summary>
    private void PassDeeds(double seconds)
    {
        if (Mirrors || Fallen) { if (Fallen) _moonlit = false; return; }
        if (Outside.Below || _c.Lands.Lands.Find(l => l.Id == Region.Id) is { Below: true }) Life.Bump(FormDeeds.DaysUnderground, seconds / 60 / Spec.Time.InGameDayRealMinutes);
        var night = AtNight?.Invoke() == true; var open = !Sheltered && !Outside.Below;
        if (night)
        {
            if (_daylight != 2) (_sawDusk, _moonlit, _nightLong, _starry) = (_daylight == 1, true, 0, 0); _nightLong += seconds;
            if (!open || Outside.Safe) _moonlit = false; if (open && _sky is Weather.Clear or Weather.Cloudy) _starry += seconds;
        }
        else if (_daylight == 2 && _sawDusk) { if (_moonlit) Life.Bump(FormDeeds.NightsUnderMoon); if (_starry >= FormWords.StarryShare * _nightLong) Life.Bump(FormDeeds.NightsUnderStars); _sawDusk = false; }
        _daylight = night ? 2 : 1;
    }

    /// <summary>An oath counts as soon as it was kept for its days, not only at the end of the life, and only once. The other count is the most days that one oath was kept.</summary>
    private void CountOaths()
    {
        foreach (var o in Vows.Kept)
        {
            if (!o.Counted && Vows.Completed(o)) { o.Counted = true; Life.Bump(Counters.OathsFulfilled); }
            if (Math.Floor(Vows.DaysKept(o)) - Life.Counter(FormDeeds.OathDays) is > 0 and var more) Life.Bump(FormDeeds.OathDays, more);
        }
    }

    // ---- magic, work, and what a Slime takes in ------------------------------------------------------

    /// <summary>A spell of the player's own is finished, whichever kind it is.</summary>
    private void CountCast(string id)
    {
        if (Mirrors) return; Life.Bump(FormDeeds.SpellsCast); var s = _c.Skills[id]; foreach (var aspect in s.Weave?.Aspects ?? (s.Aspect is { } one ? [one] : [])) Life.AddDistinct(FormDeeds.AspectsCast, aspect);
    }

    private static int QualityRank(ContentSet c, string? quality) => quality is null ? -1 : c.Config.Spec.Items.Quality.Keys.ToList().IndexOf(quality);
    private bool AtLeast(string? quality, string least) => QualityRank(_c, quality) >= QualityRank(_c, least);

    /// <summary>A piece of work is done. Null: it was ruined.</summary>
    private void CountWork(Recipe r, string? quality)
    {
        if (Mirrors) return; var had = Life.Deeds.Salvaged; var used = false;
        foreach (var (id, count) in r.Takes) if (had.GetValueOrDefault(id) is > 0 and var n) { used = true; if (n > count) had[id] = n - count; else had.Remove(id); }
        if (quality is null) return; if (used) Life.Bump(FormDeeds.SalvageCrafts); if (r.Craft != Crafting.Smithing) return;
        if (r.Takes.Any(t => _c.Materials[t.Id] is var m && m.Kind != "crystal" && TierOf(m.Grade) >= TierOf("rare"))) Life.Bump(FormDeeds.RareForgings);
        if (r.Gear is null) return; if (AtLeast(quality, "masterwork")) Life.Bump(FormDeeds.Masterworks); if (AtLeast(quality, "legendary")) Life.Bump(FormDeeds.LegendariesForged);
    }
    private void CountSalvage(string material, int count) { if (!Mirrors && count > 0) Life.Deeds.Salvaged[material] = Life.Deeds.Salvaged.GetValueOrDefault(material) + count; }

    /// <summary>A rune stands in a piece. The first one in a masterwork of the player's own forge makes it a runed one.</summary>
    private void CountRune(Gear g, string? instead) { if (!Mirrors && instead is null && g is { By: Maker.Self, In.Runes.Count: 1 } && AtLeast(g.Quality, "masterwork") && _c.Recipes.Values.Any(r => r.Craft == Crafting.Smithing && r.Gear?.Kind == g.Kind)) Life.Bump(FormDeeds.RunedMasterworks); }

    /// <summary>What a Slime gathers or gets out of a foe goes through its body.</summary>
    private void CountCrystals(Find got, Find left)
    {
        if (Mirrors || Life.Race.Kind != "slime") return; var n = got.Goods.Where(g => _c.Materials[g.Key].Kind == "crystal").Sum(g => g.Value - left.Goods.GetValueOrDefault(g.Key)); if (n > 0) Life.Bump(FormDeeds.CrystalsAbsorbed, n);
    }

    private void KeepDeeds(Keeper k)
    {
        k.All(_surprised, k.Who, k.It); k.All(_helpers); _shotMoving = k.It(_shotMoving); _sawDusk = k.It(_sawDusk); _moonlit = k.It(_moonlit); _nightLong = k.It(_nightLong); _starry = k.It(_starry); InGusts = k.It(InGusts); _trapHurt = k.It(_trapHurt); _daylight = k.It(_daylight);
    }
}
