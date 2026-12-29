using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>What a seed decides before any map is drawn: lands, anomaly, factions, outposts and awake skills.</summary>
public class WorldFactsTests
{
    private static LandSet Set => Content.Lands;
    private static readonly List<List<string>> All = [.. Set.AllSets()];

    [Fact] public void TheRulesAllow630SetsOfLands() { Assert.Equal(630, All.Count); Assert.Equal([6, 7, 8, 9], All.Select(s => s.Count).Distinct().Order()); }

    [Fact]
    public void SeedsReachEverySizeAndEveryLand()
    {
        var worlds = Enumerable.Range(0, 4000).Select(s => Set.Facts((ulong)s)).ToList(); Assert.All(worlds, w => Assert.True(Set.Allows(w.Lands)));
        foreach (var land in Set.Lands) Assert.InRange(worlds.Count(w => w.Has(land.Id)) / 4000.0, .3, 1);
        foreach (var count in (int[])[6, 7, 8, 9]) Assert.InRange(worlds.Count(w => w.Lands.Count == count) / 4000.0, .1, .5);
        Assert.True(worlds.Select(w => string.Join(' ', w.Lands)).Distinct().Count() > 500);
    }

    [Fact]
    public void EveryAnomalyComesAndTheLongWinterNeedsTheFrostreach()
    {
        var worlds = Enumerable.Range(0, 4000).Select(s => Set.Facts((ulong)s)).ToList();
        foreach (var a in Set.Anomalies) Assert.InRange(worlds.Count(w => w.Anomaly == a.Id) / 4000.0, .03, .16);
        Assert.All(worlds.Where(w => w.Anomaly == "long_winter"), w => Assert.True(w.Has("frostreach")));
    }

    [Fact]
    public void FactionsStayWithTheirHomes()
    {
        foreach (var lands in All)
        {
            var world = Set.Facts(7, lands); var here = Set.FactionsOf(world).ToDictionary(f => f.Id); Assert.True(here.Count(f => !f.Value.OnlyOutpost) >= 8);
            Assert.True(here.ContainsKey("merchant_league") && here.ContainsKey("rift_cult") && here.ContainsKey("slayers_lodge")); Assert.Equal(lands.Contains("ashlands"), here.ContainsKey("hoard")); Assert.Equal(lands.Contains("hollow_barrows"), here.ContainsKey("bone_court"));
            foreach (var f in here.Values) { Assert.All(f.Lands, l => Assert.Contains(l, lands)); Assert.InRange(f.Leader, 0, 2); if (f.OnlyOutpost) Assert.Equal(["sunfields"], f.Lands); }
        }
    }

    /// <summary>Words in a form's condition that only some lands can answer. Every other word (a town, a boss, a shrine, a cave, a storm, a blood moon) is met in every world.</summary>
    private static readonly Dictionary<string, string> Places = new()
    {
        [@"blizzard|\bon ice\b"] = "blizzard", [@"\blava\b|volcano"] = "lava", ["Ancient Dragon"] = "old_dragon", ["underground (city|rival)"] = "town_below", ["griffin|wyvern|flying elite"] = "flying_beasts", ["titan-class"] = "titan", [@"\bbarren\b"] = "barren",
    };

    [Fact]
    public void EveryFormHasAPossibleDeedInAll630SetsOfLands()
    {
        var needs = new Dictionary<string, string>(); foreach (var o in Set.Outposts) foreach (var f in o.Forms) needs[f] = o.Offers; foreach (var f in Set.Titan.Forms) needs[f] = "titan"; foreach (var f in Set.Barren.Forms) needs[f] = "barren";
        // the list in lands.json must match what the conditions say, so a new form that needs such a place can't be forgotten
        foreach (var form in Content.Races.Values.SelectMany(r => r.Forms))
        {
            var text = Content.Text("form", form.Id, "condition"); var asks = Places.Where(p => Regex.IsMatch(text, p.Key)).Select(p => p.Value).SingleOrDefault();
            Assert.True(asks == needs.GetValueOrDefault(form.Id), $"{form.Id}: \"{text}\" asks for {asks ?? "nothing"}, but lands.json says {needs.GetValueOrDefault(form.Id) ?? "nothing"}");
        }
        var givenBy = Set.Outposts.ToDictionary(o => o.Offers, o => o.Unless);
        foreach (var lands in All)
        {
            var offers = givenBy.Where(g => g.Value.Any(lands.Contains)).Select(g => g.Key).Concat(Set.OutpostsOf(lands).Select(o => o.Offers)).ToHashSet();
            if (Set.Lands.Exists(l => lands.Contains(l.Id) && l.Boss == Set.TitanOf(lands))) offers.Add("titan"); if (Set.BarrenOf(lands).Any()) offers.Add("barren");
            foreach (var (form, need) in needs) Assert.True(offers.Contains(need), $"{form} needs {need} in {string.Join(' ', lands)}");
        }
    }

    /// <summary>A renamed land or anomaly would otherwise silently switch something off, such as the Rift Bloom.</summary>
    [Fact]
    public void TheCalendarOnlyNamesLandsAndAnomaliesThatExist()
    {
        var c = Content.Calendar; var lands = Set.Lands.Select(l => l.Id).ToHashSet(); var places = lands.Concat(c.StandIns.Keys).ToHashSet(); var anomalies = Set.Anomalies.Select(a => a.Id).ToHashSet(); Assert.Contains("rift_bloom", c.Rifts.WithAnomaly.Keys);
        Assert.All(c.Rifts.WithAnomaly.Keys, a => Assert.Contains(a, anomalies)); Assert.All([.. c.Rifts.WithLand.Keys, c.Rifts.OldRift, .. c.Storms.Underground, .. c.StandIns.Values.SelectMany(v => v)], l => Assert.Contains(l, lands));
        Assert.All(c.Storms.Lands.Keys.Concat(c.GreatEvents.Kinds.Values.SelectMany(k => k.Fits)), p => Assert.Contains(p, places)); Assert.All(c.Storms.Underground, l => Assert.True(Set[l].Below));
        var bloom = Enumerable.Range(0, 200).Select(s => Set.Facts((ulong)s)).First(w => w.Anomaly == "rift_bloom"); Assert.Equal(3, new RiftSchedule(c, new(c, Config.Assumed.LiveWorld, bloom), new()).EveryDays);
    }

    [Fact]
    public void OnlyAMissingTitanIsReplaced() { foreach (var lands in All) Assert.Equal(lands.Contains("underdeep") ? "hollow_titan" : "warlord_of_ten_banners", Set.TitanOf(lands)); }

    [Fact]
    public void AetherFollowsTheLandAndTheSeedMovesItALittle()
    {
        foreach (var seed in (ulong[])[1, 2, 3]) { var a = Set.AetherOf(Set.Facts(seed), "sunfields"); Assert.InRange(a["life"], 1.275, 1.725); Assert.InRange(a["dark"], .425, .575); Assert.InRange(a["fire"], .85, 1.15); }
        Assert.NotEqual(Set.AetherOf(Set.Facts(1), "sunfields")["life"], Set.AetherOf(Set.Facts(2), "sunfields")["life"]);
    }

    [Fact]
    public void AboutSixtyPercentOfTheGeneralSkillsAreAwakeAndAlwaysThoseThatRacesNeed()
    {
        var general = Content.Skills.Values.Where(s => Awakening.IsDrawn(Content, s)).ToList(); var needed = Awakening.NeededByRaces(Content); Assert.Contains("devourer", needed); Assert.True(needed.Count < general.Count * .2);
        var seen = new HashSet<string>();
        for (var seed = 0UL; seed < 200; seed++) { var awake = Awakening.Draw(Content, Set.Facts(seed)); Assert.Equal((int)(general.Count * .6 + .5), awake.Count); Assert.Superset(needed.ToHashSet(), awake.ToHashSet()); Assert.Equal(awake.Order(), Awakening.Draw(Content, Set.Facts(seed)).Order()); seen.UnionWith(awake); }
        Assert.Equal(general.Count, seen.Count);
        Assert.False(Awakening.IsDrawn(Content, Content.Skills["mend"]));
    }

    [Fact]
    public void RichAspectsAwakenMoreOften()
    {
        int with = 0, withAll = 0, without = 0, withoutAll = 0;
        for (var seed = 0UL; seed < 600; seed++)
        {
            var world = Set.Facts(seed); var rich = Awakening.Richness(Content, world)["fire"]; var awake = Awakening.Draw(Content, world); var fire = Content.Skills.Values.Where(s => Awakening.IsDrawn(Content, s) && s.Aspect == "fire").ToList();
            if (rich > 1.05) { with += fire.Count(s => awake.Contains(s.Id)); withAll += fire.Count; } else if (rich < .95) { without += fire.Count(s => awake.Contains(s.Id)); withoutAll += fire.Count; }
        }
        Assert.True(withAll > 100 && withoutAll > 100); Assert.True((double)with / withAll > (double)without / withoutAll + .05, $"{(double)with / withAll:0.00} against {(double)without / withoutAll:0.00}");
    }

    [Fact]
    public void ANewSkillThatAFormNamesIsFoundWithEverythingThatGrowsIntoIt()
    {
        var c = ContentSet.Load(DataDir); c.Strings["skill.undying_will.name"] = "Undying Will"; c.Skills["undying_will"] = new() { Id = "undying_will", Number = 100, Tier = "advanced" }; c.Skills["second_wind"].Evolves.Add(new() { To = "undying_will" });
        Assert.Superset(new HashSet<string> { "undying_will", "second_wind", "devourer" }, Awakening.NeededByRaces(c).ToHashSet());
    }

    [Fact] public void DrawsAreTheSameOnEveryMachine() { Assert.Equal(1409762767290027938UL, SeedDraw.Bits(42, "rifts", 3)); }
}

/// <summary>Whole maps from many seeds. Each class builds its own share of them, so they run side by side.</summary>
public abstract class WorldMapTests(int part)
{
    private const int Parts = 4;
    private static LandSet Set => Content.Lands;
    /// <summary>Every seventh set of lands. Set SOULBOUND_ALL_WORLDS=1 to build all 630, which takes minutes.</summary>
    private static readonly int Step = Environment.GetEnvironmentVariable("SOULBOUND_ALL_WORLDS") == "1" ? 1 : 7;

    [Fact]
    public void EverySetOfLandsGetsAMapThatKeepsAllRules()
    {
        var sets = Set.AllSets().ToList(); var wrong = new List<string>(); var walks = new List<double>(); var across = new List<double>();
        for (var i = part * Step; i < sets.Count; i += Parts * Step)
        {
            var map = WorldGenerator.Build(Set, Set.Facts(1000 + (ulong)i, sets[i]), out var tries); foreach (var problem in Problems(map)) wrong.Add($"seed {1000 + i}: {problem}"); if (tries > 40) wrong.Add($"seed {1000 + i}: took {tries} tries");
            var towns = map.Lands.Where(l => !l.Below).Select(l => l.Id).ToList(); walks.Add(towns.SelectMany(a => towns.Select(b => map.WalkMinutes(a, b))).Max()); across.AddRange(map.Lands.Where(l => !l.Below).Select(l => 2 * Math.Sqrt(l.Cells / Math.PI) * map.MinutesPerCell));
        }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong.Take(20)));
        // World tab, Distances: 7 to 13 minutes across a region, 25 to 50 between the towns farthest apart
        walks.Sort(); across.Sort(); Assert.InRange(walks[walks.Count / 2], 28, 45); Assert.InRange(across[across.Count / 20], 5.5, 9); Assert.InRange(across[across.Count * 19 / 20], 11, 14.5);
    }

    /// <summary>Checks a finished map from the outside, without anything the generator worked out on the way.</summary>
    private static IEnumerable<string> Problems(SeededWorld map)
    {
        int w = map.Width, h = map.Height; var r = Set.Rules; var surface = map.Lands.Where(l => !l.Below).ToList(); MapSpot At(int i) => new(i % w, i / w); int Cell(MapSpot s) => s.Y * w + s.X;
        if (!map.Lands.Select(l => l.Id).Order().SequenceEqual(map.Facts.Lands.Order())) yield return "other lands than its facts say";
        var name = Enumerable.Range(0, w * h).Select(i => map.LandAt(At(i))).ToArray();
        IEnumerable<int> Next(int i, bool slant) { int x = i % w, y = i / w; for (var dy = -1; dy <= 1; dy++) for (var dx = -1; dx <= 1; dx++) if ((dx, dy) != (0, 0) && (slant || dx * dy == 0) && x + dx >= 0 && x + dx < w && y + dy >= 0 && y + dy < h) yield return i + dy * w + dx; }
        HashSet<int> Flood(int from, Func<int, bool> may) { var seen = new HashSet<int> { from }; var open = new Stack<int>([from]); while (open.TryPop(out var i)) foreach (var j in Next(i, false)) if (may(j) && seen.Add(j)) open.Push(j); return seen; }
        var sea = Flood(0, i => name[i] is null); if (name[0] is not null) yield return "land in the corner of the map";
        var touch = new HashSet<(string, string)>(); var coast = new Dictionary<string, int>();
        for (var i = 0; i < name.Length; i++)
        {
            if (name[i] is not { } here) continue; if (Next(i, false).Any(sea.Contains)) coast[here] = coast.GetValueOrDefault(here) + 1;
            foreach (var j in Next(i, true)) if (name[j] is { } other && other != here) touch.Add((here, other));
        }
        foreach (var pair in r.Apart) if (touch.Contains((pair[0], pair[1]))) yield return $"{pair[0]} borders {pair[1]}";
        foreach (var l in surface) if (coast.GetValueOrDefault(l.Id) < 10) yield return $"{l.Id} hardly reaches the open sea"; if (surface.Max(l => l.Cells) > r.LargestToSmallest * surface.Min(l => l.Cells)) yield return "lands of too different sizes";
        if (map.LandAt(map.Wellspring) != LandSet.Wellspring) yield return "the Wellspring isn't where it should be"; if (!surface.All(l => l.Cells == name.Count(n => n == l.Id))) yield return "a land's size is wrong";

        // roads: over land, with short bridges, and from everywhere to everywhere
        foreach (var road in map.Roads)
        {
            var wet = 0; var longest = 0; for (var i = 0; i < road.Way.Count; i++) { wet = map.IsLand(road.Way[i]) ? 0 : wet + 1; longest = Math.Max(longest, wet); if (i > 0 && WorldGenerator.Far(road.Way[i - 1], road.Way[i]) > 1.5) yield return $"a gap in the road from {road.From} to {road.To}"; }
            if (!road.Ferry && longest > r.BridgeCells) yield return $"the road from {road.From} to {road.To} crosses {longest} cells of water"; if (road.Ferry && longest <= r.BridgeCells) yield return "a ferry where a bridge would do";
            MapSpot End(string id) => id == LandSet.Wellspring ? map.Wellspring : map[id].Haven; if (road.Way[0] != End(road.From) && road.Way[0] != End(road.To) || road.Way[^1] != End(road.From) && road.Way[^1] != End(road.To)) yield return $"the road from {road.From} to {road.To} ends in the wild";
        }
        foreach (var l in map.Lands) if (double.IsInfinity(map.WalkMinutes(LandSet.Wellspring, l.Id))) yield return $"no road leads to {l.Id}"; if (map.Roads.Count(x => x.Ferry) > 3) yield return "too many ferries";

        // areas: five in each land, on ground that hangs together with its town
        foreach (var l in map.Lands)
        {
            var def = Set[l.Id]; if (!l.Areas.Select(a => a.Id).SequenceEqual(def.Areas) || !l.Areas.Select(a => a.Tier).SequenceEqual(def.Tiers)) yield return $"{l.Id} has other areas or tiers than its data";
            bool Inside(int i) => l.Below ? map.UnderdeepBelow(At(i)) : name[i] == l.Id; var home = Flood(Cell(l.Haven), Inside); if (!Inside(Cell(l.Haven))) yield return $"the town of {l.Id} is in another land";
            foreach (var a in l.Areas) if (!home.Contains(Cell(a.At)) && !(def.Terrain.Lair == "sea" && a.Kind == AreaKind.Boss && sea.Contains(Cell(a.At)))) yield return $"{a.Id} can't be reached from its town inside {l.Id}";
            foreach (var d in l.Dungeons) { if (!home.Contains(Cell(d.At))) yield return $"a dungeon of {l.Id} is out of reach"; if (WorldGenerator.Far(d.At, l.Haven) < 6) yield return $"a dungeon in the town of {l.Id}"; if (!LandSet.Aspects.Contains(d.Aspect)) yield return "a core without an aspect"; }
            if (l.Dungeons.Count != r.DungeonsAtMost || l.Dungeons[0].At != l.Area(AreaKind.Dungeon).At || l.Dungeons.Select(d => d.At).Distinct().Count() != r.DungeonsAtMost) yield return $"the dungeons of {l.Id} are wrong";
            if (def.Terrain.Lair != "sea" && WorldGenerator.Far(l.Haven, l.Area(AreaKind.Boss).At) * map.MinutesPerCell < 1.5) yield return $"the boss of {l.Id} lives next to the town";
            for (var share = 0.0; share < 1; share += .04) { var spot = map.RiftSpot(l.Id, share); if (!Inside(Cell(spot)) || map.AreaAt(l.Id, spot).Kind == AreaKind.Haven || map.Lands.Where(o => o.Below == l.Below).Any(o => WorldGenerator.Far(o.Haven, spot) < 9)) yield return $"a rift would open in or near a town of {l.Id}"; }
        }

        // leylines: one net with the Wellspring in it, through every town and every place a core can grow
        var net = new HashSet<MapSpot> { map.Wellspring }; for (var grown = true; grown;) { grown = false; foreach (var line in map.Leylines) if (net.Contains(line.From) != net.Contains(line.To)) { net.Add(line.From); net.Add(line.To); grown = true; } }
        foreach (var l in map.Lands) if (!net.Contains(l.Haven) || l.Dungeons.Any(d => !net.Contains(d.At))) yield return $"a town or dungeon of {l.Id} has no leyline to the Wellspring";

        // caves, ways down and outposts, all to be reached on foot
        var mainland = Flood(Cell(map.Wellspring), i => name[i] is not null);
        if (map.Caves.Count < 5 || map.Caves.Sum(c => c.Caves) < 20 || map.Caves.Select(c => c.Mouth).Distinct().Count() != map.Caves.Count) yield return "too few caves"; foreach (var c in map.Caves.Concat(map.Mouths)) if (!mainland.Contains(Cell(c.Mouth)) || map.LandAt(c.Mouth) != c.Land) yield return "a cave out of reach";
        if (map.Mouths.Count != (map.Facts.Has("underdeep") ? r.CaveMouths : 0) || map.Mouths.Select(m => m.Land).Distinct().Count() != map.Mouths.Count) yield return "the Underdeep needs its ways down in different lands";
        if (!map.Outposts.Select(o => o.Id).SequenceEqual(Set.OutpostsOf(map.Facts.Lands).Select(o => o.Id))) yield return "the wrong outposts";
        foreach (var o in map.Outposts) { if (!mainland.Contains(Cell(o.At)) || map.LandAt(o.At) != o.Land) yield return $"{o.Id} is out of reach"; if (surface.Any(l => WorldGenerator.Far(l.Haven, o.At) < 9)) yield return $"{o.Id} is next to a town"; if (o.Id == "sunken_town" && !map.Caves.Any(c => c.Mouth == o.At)) yield return "the sunken town isn't in a cave"; if (o.Id is "snowfield" or "dragon_nest" && !map.OnHighRange(o.At)) yield return $"{o.Id} isn't high on the range"; }
    }
}

public class WorldMapPart1 : WorldMapTests { public WorldMapPart1() : base(0) { } }
public class WorldMapPart2 : WorldMapTests { public WorldMapPart2() : base(1) { } }
public class WorldMapPart3 : WorldMapTests { public WorldMapPart3() : base(2) { } }
public class WorldMapPart4 : WorldMapTests { public WorldMapPart4() : base(3) { } }

public class WorldMapSeedTests
{
    /// <summary>Everything that a seed decided, as one number. If this changes, every world that players know changes with it.</summary>
    private static string Print(SeededWorld map)
    {
        var text = new StringBuilder().Append(map.Facts.Seed).Append(string.Join(' ', map.Facts.Lands)).Append(map.Facts.Anomaly).Append(map.MinutesPerCell.ToString("R", System.Globalization.CultureInfo.InvariantCulture)); string S(MapSpot s) => $"{s.X},{s.Y};";
        foreach (var l in map.Lands) { text.Append(l.Id); foreach (var a in l.Areas) text.Append(S(a.At)); foreach (var d in l.Dungeons) text.Append(S(d.At)).Append(d.Aspect); }
        foreach (var road in map.Roads) { text.Append(road.From).Append(road.To).Append(road.Ferry); foreach (var s in road.Way) text.Append(S(s)); } foreach (var river in map.Rivers) foreach (var s in river) text.Append(S(s));
        foreach (var c in map.Caves.Concat(map.Mouths)) text.Append(S(c.Mouth)).Append(c.Caves); foreach (var o in map.Outposts) text.Append(o.Id).Append(S(o.At)); foreach (var f in map.Factions) text.Append(f.Id).Append(f.Leader).Append(string.Join(' ', f.Lands));
        for (var y = 0; y < map.Height; y++) for (var x = 0; x < map.Width; x++) text.Append(map.LandAt(new(x, y)) ?? "-").Append((int)(map.HeightAt(new(x, y)) * 1000));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..16];
    }

    [Theory]
    [InlineData(1UL, "5150B8C1CCC7AD91")]
    [InlineData(2UL, "18E584026277681B")]
    [InlineData(20261229UL, "EF2DCCF88BAC6CFB")]
    public void TheSameSeedAlwaysGivesTheSameWorld(ulong seed, string print)
    {
        Assert.Equal(print, Print(WorldGenerator.Build(Content.Lands, seed)));
        var others = new string[3]; Parallel.For(0, 3, i => others[i] = Print(WorldGenerator.Build(ContentSet.Load(DataDir).Lands, seed))); Assert.All(others, o => Assert.Equal(print, o));
    }

    [Fact] public void SeedsGiveDifferentWorldsEvenWithTheSameLands() { var lands = Content.Lands.AllSets().First(); Assert.NotEqual(Print(WorldGenerator.Build(Content.Lands, Content.Lands.Facts(5, lands))), Print(WorldGenerator.Build(Content.Lands, Content.Lands.Facts(6, lands)))); }

    /// <summary>The calendar says when and in which land, the map says where. Both must mean the same places.</summary>
    [Fact]
    public void EveryRiftOfTheCalendarFindsAPlaceOnTheMap()
    {
        var set = Content.Lands; foreach (var id in Content.Calendar.StandIns.Keys.Except(["high_range", "sea"])) Assert.Contains(set.Outposts, o => o.Id == id);
        foreach (var o in set.Outposts) if (Content.Calendar.StandIns.TryGetValue(o.Id, out var unless)) Assert.Equal(o.Unless, unless);
        for (var seed = 30UL; seed < 34; seed++)
        {
            var map = WorldGenerator.Build(set, seed); var calendar = new WorldCalendar(Content.Calendar, Config.Assumed.LiveWorld, map.Facts); var rifts = new RiftSchedule(Content.Calendar, calendar, new()).Opened(90 * 86400.0); Assert.NotEmpty(rifts);
            foreach (var rift in rifts) { var at = map.RiftSpot(rift.Land, rift.Spot); Assert.True(map[rift.Land].Below ? map.UnderdeepBelow(at) : map.LandAt(at) == rift.Land); Assert.NotEqual(AreaKind.Haven, map.AreaAt(rift.Land, at).Kind); }
        }
    }

    [Fact] public void LandsThatNoWorldMayHaveAreRefused() => Assert.Throws<ArgumentException>(() => WorldGenerator.Build(Content.Lands, new WorldFacts(1, ["sunfields", "ashlands"], "quiet_turning")));

    /// <summary>Sine, exponent and power may differ in the last digit between machines, and System.Random between versions. One of them in the generator could give two players different worlds.</summary>
    [Fact]
    public void TheGeneratorOnlyUsesMathThatEveryMachineAgreesOn()
    {
        var rules = Path.Combine(DataDir, "..", "src", "Soulbound.Rules");
        foreach (var file in (string[])["SeedDraw.cs", "MapGrid.cs", "WorldGenerator.cs", "Lands.cs", "Awakening.cs"]) Assert.DoesNotMatch(@"Math\.(Sin|Cos|Tan|Atan|Exp|Pow|Log|Cbrt|FusedMultiplyAdd)|MathF\.|new Random|Random\.Shared|GetHashCode|Vector<", File.ReadAllText(Path.Combine(rules, file)));
    }
}
