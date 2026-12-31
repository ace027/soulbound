namespace Soulbound.Rules;

// Numbers tab, "Crafting", "Loot and gathering" and "Healing, potions and food". What can be made of what is in items.json; how work goes is in spec.crafting.

/// <summary>How the quality of one piece of work can turn out.</summary>
public sealed class WorkLuck
{
    public double Ruined { get; set; }
    public double TwoLower { get; set; }
    public double OneLower { get; set; }
    public double AsAimed { get; set; }
    public double OneHigher { get; set; }
}

public sealed class CraftingSpec
{
    /// <summary>The best a craft rank can aim for, from rank 1 on.</summary>
    public string[] RankAims { get; set; } = [];
    /// <summary>The best that a craft skill of each tier can bring out. Without one, everything comes out the lowest.</summary>
    public Dictionary<string, string> SkillAims { get; set; } = new();
    /// <summary>The rank that a grade of material or crystal asks for.</summary>
    public Dictionary<string, int> GradeRanks { get; set; } = new();
    /// <summary>Grades that never come out lower than aimed for.</summary>
    public string[] NeverMisses { get; set; } = [];
    public WorkLuck Safe { get; set; } = new();
    /// <summary>One unit of a grade above the rank. As aimed means nothing here: the odds are around one above the rank's best.</summary>
    public WorkLuck Risky { get; set; } = new();
    public double MinutesPerUnit { get; set; }
    /// <summary>What work of a minute counts for, against a whole craft event.</summary>
    public double ShortWork { get; set; } = 1;
    public double Salvage { get; set; }
    public Dictionary<string, double> SalvageByRace { get; set; } = new();
    public double RepairMinutes { get; set; }
    /// <summary>The chance that a dungeon's chest teaches a recipe, by the grade of its core.</summary>
    public Dictionary<string, double> RecipeInChest { get; set; } = new();
    /// <summary>What the recipes in a chest are for, by the grade of the dungeon's core.</summary>
    public Dictionary<string, string[]> RecipeGrades { get; set; } = new();
}

public sealed class GatheringSpec
{
    public double Seconds { get; set; }
    /// <summary>In-game days until a spot has grown back.</summary>
    public double GrowsBackDays { get; set; }
    public double ShardChance { get; set; }
    /// <summary>What the skill for a kind of gathering adds: a second unit, and for some a better chance of a shard.</summary>
    public double SecondUnitChance { get; set; }
    public Dictionary<string, double> ShardChanceWithSkill { get; set; } = new();
    /// <summary>How many pieces a rock gives, at least and at most.</summary>
    public int[] Rock { get; set; } = [1, 1];
    /// <summary>The skill for each kind of gathering.</summary>
    public Dictionary<string, string> Skills { get; set; } = new();
}

public sealed class FoodSpec
{
    public double DishPrice { get; set; }
    public double CookMinutes { get; set; }
    public double Share { get; set; }
    public double ShareWithSkill { get; set; }
    public double LastsDays { get; set; }
    public double HungryAfterDays { get; set; }
    /// <summary>How fast someone hungry rests.</summary>
    public double HungryRest { get; set; } = 1;
    /// <summary>Race categories that never get hungry.</summary>
    public string[] NeverHungry { get; set; } = [];
    /// <summary>What a dish helps, by the kind of what was put in first.</summary>
    public Dictionary<string, string> Helps { get; set; } = new();
}

/// <summary>One line of the "recipes" in items.json: something that isn't gear.</summary>
public sealed class RecipeDef
{
    public string Makes { get; set; } = "";
    public int Count { get; set; } = 1;
    /// <summary>The skill it belongs to. Null for simple work that needs none.</summary>
    public string? Craft { get; set; }
    public string Station { get; set; } = "";
    public Dictionary<string, int> Takes { get; set; } = new();
    /// <summary>Instead of <see cref="Takes"/>: one unit of any material for gear of this grade.</summary>
    public string? AnyOf { get; set; }
    public double Minutes { get; set; }
    /// <summary>Its quality depends on the hand that makes it.</summary>
    public bool Luck { get; set; }
    /// <summary>The craft rank it takes, in whatever craft.</summary>
    public int Rank { get; set; } = 1;
    /// <summary>Whoever lacks its craft can't make it at all.</summary>
    public bool OnlyWithSkill { get; set; }
    /// <summary>It can't be made yet, because nothing it does is in the game.</summary>
    public bool Waits { get; set; }
}

/// <summary>One way to make one thing.</summary>
public sealed class Recipe
{
    public required string Id { get; init; }
    public required string Station { get; init; }
    public string? Craft { get; init; }
    /// <summary>What goes in, the main material first.</summary>
    public required IReadOnlyList<(string Id, int Count)> Takes { get; init; }
    /// <summary>The piece of gear that comes out, or null for goods.</summary>
    public Gear? Gear { get; init; }
    public string Makes { get; init; } = "";
    public int Count { get; init; } = 1;
    public double Minutes { get; init; }
    public bool Luck { get; init; }
    /// <summary>The grade of the main material.</summary>
    public required string Grade { get; init; }
    /// <summary>One main unit is swapped for one of a grade above.</summary>
    public bool Daring { get; init; }
    /// <summary>What has to be learned before. Null for what everyone knows.</summary>
    public string? Learn { get; init; }
    public int Rank { get; init; } = 1;
    public bool OnlyWithSkill { get; init; }
    public bool Waits { get; init; }
    /// <summary>Two potions brewed as one. Whoever makes it knows both, and has the skill for it.</summary>
    public (Recipe One, Recipe Other)? Mixes { get; init; }
}

/// <summary>What keeps a life from a piece of work.</summary>
public enum WorkUse { Ready, Unknown, TooHard, Lacking, NotHere, NotNow, NoNeed, NoRoom }

/// <summary>What can be made, by whom and how well. No state of its own; <see cref="LiveCombat"/> does the work in the played game.</summary>
public static class Crafting
{
    public const string Lowest = "crude", Learned = "recipes", Dishes = "dishes", Smithing = "smithing", Tailoring = "tailoring", Carpentry = "carpentry", Alchemy = "alchemy", Cooking = "cooking", Trapping = "trap_making";
    public const string Forge = "forge", Workbench = "workbench", BrewingTable = "brewing_table", CookingFire = "cooking_fire";
    public static readonly string[] Stations = [Forge, Workbench, BrewingTable, CookingFire], Crafts = [Smithing, Tailoring, Carpentry, Alchemy, Cooking, Trapping];
    private static readonly string[] ForGear = ["metal", "leather", "wood", "cloth", "stone", "dust"], Eaten = ["meat", "fish", "plant"];

    /// <summary>Something that gear can be made of.</summary>
    public static bool IsMaterial(MaterialDef m) => ForGear.Contains(m.Kind);
    public static bool IsFood(MaterialDef m) => Eaten.Contains(m.Kind);
    public static (string Craft, string Station) For(string kind) => kind switch { "metal" => (Smithing, Forge), "wood" => (Carpentry, Workbench), _ => (Tailoring, Workbench) };

    // ---- names of made goods ---------------------------------------------------------

    /// <summary>The same thing in another quality. The plain one is as good as its materials aim for.</summary>
    public static string Variant(MaterialDef plain, string quality) => plain.Quality is null || plain.Quality == quality ? plain.Id : $"{plain.Id}~{quality}";
    public static string DishId(string first, string second) => $"dish+{first}+{second}";
    /// <summary>What a dish counts as, whichever of the two went in first.</summary>
    public static string DishKind(string first, string second) => string.CompareOrdinal(first, second) < 0 ? $"{first}+{second}" : $"{second}+{first}";

    /// <summary>Two potions that go together, brewed as one: two that are drunk or two that are thrown, never two that fill the same thing, and never one that revives. Each has this part of its strength, and what only prepares or ends something stays whole. The pair is worth the same part of both prices.</summary>
    private static IEnumerable<(MaterialDef Mix, RecipeDef One, RecipeDef Other)> Pairs(SpecConfig s, Dictionary<string, MaterialDef> all, List<RecipeDef> recipes, double share)
    {
        var potions = share <= 0 ? [] : recipes.Where(r => r is { Craft: Alchemy, Luck: true, Waits: false } && all.GetValueOrDefault(r.Makes)?.Use is { Potion: true, Revives: 0 }).ToList(); double Price(MaterialDef m) => m.Price ?? s.Items.GradePrices[m.Grade];
        for (var i = 0; i < potions.Count; i++) for (var k = i + 1; k < potions.Count; k++)
        {
            var (a, b) = (all[potions[i].Makes], all[potions[k].Makes]); var (one, other) = (a.Use!, b.Use!); if (one.Meters > 0 != other.Meters > 0 || one.Health > 0 && other.Health > 0 || one.Motes > 0 && other.Motes > 0) continue;
            UseDef Part(MaterialDef m) { var u = m.Use!; if (u is not { Days: > 0 } and not { Ends.Length: > 0 }) return u.Times(share); u = u.Times(1); if (u.Days > 0) u.Prepares ??= m.Id; return u; }
            yield return (new MaterialDef { Id = MixId(a.Id, b.Id), Grade = a.Grade, Kind = a.Kind, Price = share * (Price(a) + Price(b)), Mixed = (a.Id, b.Id), Use = Part(a).With(Part(b)) }, potions[i], potions[k]);
        }
    }
    public static string MixId(string first, string second) => $"mix+{first}+{second}";
    /// <summary>The recipe for these two potions as one, whichever is named first, or null if they don't go together.</summary>
    public static Recipe? Mix(ContentSet c, string one, string other) => c.Recipes.GetValueOrDefault(MixId(one, other)) ?? c.Recipes.GetValueOrDefault(MixId(other, one));

    /// <summary>The goods that follow from the data: made things in every quality, two potions as one, and a dish for every two ingredients.</summary>
    /// <param name="mixes">What part of its strength each of two potions keeps, for whoever can brew them as one. 0 if nobody can.</param>
    internal static IEnumerable<(MaterialDef Def, string Name, string? Now)> Follow(GameConfig config, List<MaterialDef> listed, List<RecipeDef> recipes, Dictionary<string, string> strings, double mixes)
    {
        var s = config.Spec; var all = listed.ToDictionary(m => m.Id); string Name(string id) => strings.GetValueOrDefault($"material.{id}.name", id); string Say(string key, params object[] with) => string.Format(strings.GetValueOrDefault(key, "{0} {1}"), with);
        var pairs = Pairs(s, all, recipes, mixes).ToList();   // from what the data says, before the best quality of each changes it
        IEnumerable<(MaterialDef, string, string?)> Qualities(MaterialDef plain, string grade, string named, string? now)
        {
            var aim = s.Items.GradeAims[grade]; plain.Quality = aim; var ranks = s.Items.Quality.Keys.ToList(); var use = plain.Use;   // the data says what a Standard one does
            foreach (var (quality, by) in s.Items.Quality)
            {
                if (quality == aim) { plain.Use = use?.Times(by); continue; }
                var off = ranks.IndexOf(quality) - ranks.IndexOf(aim);
                yield return (new MaterialDef { Id = $"{plain.Id}~{quality}", Grade = plain.Grade, Kind = plain.Kind, Quality = quality, Plain = plain.Id, Mixed = plain.Mixed, Price = (plain.Price ?? s.Items.GradePrices[plain.Grade]) * Math.Pow(off < 0 ? s.Items.PriceOneLower : s.Items.PriceOneHigher, Math.Abs(off)), Use = use?.Times(by) },
                    Say("ui.item.quality", strings.GetValueOrDefault($"quality.{quality}.name", quality), named), now);
            }
        }
        foreach (var r in recipes.Where(r => r.Luck && all.ContainsKey(r.Makes))) foreach (var made in Qualities(all[r.Makes], GradeOf(r.Takes.Keys.Select(id => all[id])), Name(r.Makes), strings.GetValueOrDefault($"material.{r.Makes}.now"))) yield return made;
        foreach (var (mix, one, other) in pairs)
        {
            var named = Say("ui.item.mix", Name(one.Makes), Name(other.Makes)); var better = Qualities(mix, GradeOf(one.Takes.Keys.Concat(other.Takes.Keys).Select(id => all[id])), named, null).ToList();
            yield return (mix, named, null); foreach (var made in better) yield return made;
        }
        string Short(string id) => strings.GetValueOrDefault($"material.{id}.short", Name(id)); var foods = listed.Where(IsFood).ToList();
        foreach (var first in foods) foreach (var second in foods.Where(f => f != first)) foreach (var crude in new[] { false, true })
        {
            var id = DishId(first.Id, second.Id); var name = Say("ui.item.dish", Short(first.Id), Short(second.Id)); var helps = s.Food.Helps[first.Kind];
            yield return (new MaterialDef { Id = crude ? $"{id}~{Lowest}" : id, Grade = "food", Kind = "dish", Quality = crude ? Lowest : "standard", Plain = crude ? id : null, Price = s.Food.DishPrice * (crude ? s.Items.PriceOneLower : 1), Use = new UseDef { Meal = helps, Strength = crude ? s.Food.Share : s.Food.ShareWithSkill, OnlyInPeace = true } },
                crude ? Say("ui.item.quality", strings.GetValueOrDefault("quality.crude.name", Lowest), name) : name, strings.GetValueOrDefault($"ui.item.meal.{helps}"));
        }
    }

    /// <summary>The grade that decides what work aims for: the highest of what grows, is mined or taken from a body.</summary>
    private static string GradeOf(IEnumerable<MaterialDef> parts) { string[] order = ["food", "common", "fine", "rare", "epic", "legendary"]; return parts.Where(m => m.Kind != "crystal").Select(m => m.Grade).MaxBy(g => Array.IndexOf(order, g))!; }

    // ---- recipes -----------------------------------------------------------------------

    internal static Dictionary<string, Recipe> All(ContentSet c)
    {
        var s = c.Config.Spec; var all = new List<Recipe>(); var materials = c.Materials.Values.Where(IsMaterial).ToList(); var ranks = s.Crafting.GradeRanks;
        var aspects = c.Skills.Values.Where(k => k is { GameOnly: true, Weave.Shape: "bolt" }).Select(k => k.Aspect!).Distinct().ToList();
        foreach (var def in c.Gear.Values.Where(d => !d.Natural))
            foreach (var m in materials.Where(m => def.MadeOf.Contains(m.Kind)))
                foreach (var aspect in def.Focus ? aspects.ToArray<string?>() : [null])
                {
                    var (craft, station) = For(m.Kind); var id = $"{def.Id}:{m.Id}{(aspect is null ? "" : $":{aspect}")}"; var gear = new Gear { Kind = def.Id, Material = m.Id, Aspect = aspect };
                    Recipe Of(string named, bool daring, params (string, int)[] takes) => new() { Id = named, Craft = craft, Station = station, Gear = gear, Luck = true, Minutes = def.Units * s.Crafting.MinutesPerUnit, Grade = m.Grade, Daring = daring, Learn = m.Grade == "common" ? null : Lesson(def.Id, m.Grade), Takes = def.Shards > 0 ? [.. takes, ("shard", def.Shards)] : takes };
                    all.Add(Of(id, false, (m.Id, def.Units)));
                    foreach (var better in materials.Where(b => b.Kind == m.Kind && ranks[b.Grade] == ranks[m.Grade] + 1)) all.Add(Of($"{id}+{better.Id}", true, (m.Id, def.Units - 1), (better.Id, 1)));
                }
        foreach (var r in c.RecipeDefs)
            foreach (var (id, takes) in r.AnyOf is { } grade ? materials.Where(m => m.Grade == grade && c.Gear.Values.Any(g => g.MadeOf.Contains(m.Kind))).Select(m => ($"{r.Makes}:{m.Id}", new Dictionary<string, int> { [m.Id] = 1 })) : [(r.Makes, r.Takes)])
            {
                var parts = takes.Select(t => (c.Materials[t.Key], t.Value)).OrderBy(t => t.Item1.Kind == "crystal").ToList(); var main = GradeOf(parts.Select(p => p.Item1));
                all.Add(new Recipe { Id = id, Craft = r.Craft, Station = r.Station, Makes = r.Makes, Count = r.Count, Minutes = r.Minutes, Luck = r.Luck, Rank = r.Rank, OnlyWithSkill = r.OnlyWithSkill, Waits = r.Waits, Grade = main, Learn = r.Luck && main != "common" ? Lesson(r.Makes, main) : null, Takes = [.. parts.Select(p => (p.Item1.Id, p.Value))] });
            }
        foreach (var m in c.Materials.Values.Where(m => m is { Plain: null, Mixed: not null }))
        {
            var (one, other) = (all.Find(r => r.Id == m.Mixed!.Value.One)!, all.Find(r => r.Id == m.Mixed!.Value.Other)!); var takes = one.Takes.Concat(other.Takes).GroupBy(t => t.Id).Select(g => (Def: c.Materials[g.Key], Count: g.Sum(t => t.Count))).OrderBy(t => t.Def.Kind == "crystal").ToList();
            all.Add(new Recipe { Id = m.Id, Craft = Alchemy, Station = one.Station, Makes = m.Id, Count = Math.Min(one.Count, other.Count), Minutes = Math.Max(one.Minutes, other.Minutes), Luck = true, Mixes = (one, other), Grade = GradeOf(takes.Select(t => t.Def)), Takes = [.. takes.Select(t => (t.Def.Id, t.Count))] });
        }
        var foods = c.Materials.Values.Where(IsFood).ToList();
        foreach (var first in foods) foreach (var second in foods.Where(f => f != first))
            all.Add(new Recipe { Id = DishId(first.Id, second.Id), Craft = Cooking, Station = CookingFire, Makes = DishId(first.Id, second.Id), Minutes = s.Food.CookMinutes, Grade = "food", Takes = [(first.Id, 1), (second.Id, 1)] });
        all.AddRange(Golems.Recipes(c)); return all.ToDictionary(r => r.Id);
    }

    /// <summary>One lesson is one kind of gear in one grade of material, or one potion.</summary>
    private static string Lesson(string what, string grade) => $"{what}.{grade}";
    /// <summary>Everything a recipe found in a chest of this grade could teach this life.</summary>
    public static List<string> Lessons(LifeState l, string grade) => [.. l.Content.Recipes.Values.Where(r => !r.Waits && !r.Daring && r.Grade == grade && r.Learn is not null && !l.HasMet(Learned, r.Learn)).Select(r => r.Learn!).Distinct()];
    public static bool Knows(LifeState l, Recipe r) => !r.Waits && (r.Learn is null || l.HasMet(Learned, r.Learn)) && (!r.OnlyWithSkill || Skill(l, r) is not null) && (r.Mixes is not { } two || GiftPowers.MayMix(l, two.One.Makes, two.Other.Makes) && Knows(l, two.One) && Knows(l, two.Other));
    /// <summary>The skill this life has for it, one that was used up for another included: it still counts for crafts. For golems the better of two.</summary>
    public static string? Skill(LifeState l, Recipe r) => r.Craft is not { } craft ? null : Golems.Makes(r) ? l.Content.Golems.Skills.LastOrDefault(id => LifeEngine.Knows(l, id)) : SkillIn(l, craft) ?? (LifeEngine.Knows(l, craft) ? craft : null);

    /// <summary>The skill this life works a craft with: the one named after it, or what that has grown into. Null without one.</summary>
    public static string? SkillIn(LifeState l, string craft) { var id = craft; while (!l.Skills.ContainsKey(id)) if (l.Growth.UsedUp.TryGetValue(id, out var used)) id = used.Into; else return null; return id; }

    // ---- how good it gets ------------------------------------------------------------------

    /// <summary>Total mastery of the craft skills a life owns, with what they had learned before they grew into others, and the rank that comes of it.</summary>
    public static int RankPoints(LifeState l) { var sum = 0; foreach (var s in l.Skills.Values) if (l.Content.Skills[s.Id].Category == "craft") sum += s.Level; foreach (var (id, used) in l.Growth.UsedUp) if (l.Content.Skills.GetValueOrDefault(id)?.Category == "craft") sum += used.Mastery; return sum; }
    public static int Rank(LifeState l) => Formulas.Rank(l.Content.Config.Spec.Ranks, RankPoints(l));

    /// <summary>How far the hardest part of the work is above this rank, and how many units of that there are.</summary>
    private static (int Above, int Units) Reach(LifeState l, Recipe r)
    {
        var spec = l.Content.Config.Spec.Crafting; var rank = Rank(l); int above = 0, units = 0;
        foreach (var (id, count) in r.Takes) if (spec.GradeRanks.GetValueOrDefault(l.Content.Materials[id].Grade, 1) - rank is > 0 and var over) { above = Math.Max(above, over); units += count; }
        return (above, units);
    }
    /// <summary>Work with one unit above the rank can go wrong, or better than ever.</summary>
    public static bool Risky(LifeState l, Recipe r) => r.Luck && Reach(l, r) is { Above: 1, Units: 1 };
    public static bool TooHard(LifeState l, Recipe r) => r.Rank > 1 && Rank(l) < r.Rank || r.Luck && Reach(l, r) is { Above: > 0 } reach && reach is not { Above: 1, Units: 1 };

    /// <summary>Every way this work can turn out, best first, with its chance. A null quality is ruined work. Work without luck has one outcome.</summary>
    /// <param name="oneLower">The chance of coming out one lower in safe work, in a workshop: <see cref="SettlementBook.OneLower"/>.</param>
    public static List<(string? Quality, double Chance)> Chances(LifeState l, Recipe r, double? oneLower = null)
    {
        var spec = l.Content.Config.Spec.Crafting; var ranks = l.Content.Config.Spec.Items.Quality.Keys.ToList(); var skill = Skill(l, r);
        if (!r.Luck) return [(r.Gear is null && l.Content.Materials.GetValueOrDefault(r.Makes)?.Quality is null ? "standard" : skill is null ? Lowest : "standard", 1)];
        var most = skill is null ? 0 : ranks.IndexOf(spec.SkillAims[l.Content.Skills[skill].Tier]); var best = ranks.IndexOf(spec.RankAims[Math.Clamp(Rank(l), 1, spec.RankAims.Length) - 1]);
        var risky = Risky(l, r); var luck = risky ? spec.Risky : spec.Safe; var aim = risky ? best + 1 : Math.Min(Math.Min(most, best), ranks.IndexOf(l.Content.Config.Spec.Items.GradeAims[r.Grade]));
        List<(string?, double)> ways = []; void Way(int at, double chance) { if (chance <= 0) return; var q = ranks[Math.Clamp(Math.Min(at, most), 0, ranks.Count - 1)]; var i = ways.FindIndex(w => w.Item1 == q); if (i < 0) ways.Add((q, chance)); else ways[i] = (q, ways[i].Item2 + chance); }
        if (!risky && spec.NeverMisses.Contains(r.Grade)) Way(aim, 1);
        else if (risky) { Way(aim, luck.OneHigher); Way(aim - 1, luck.OneLower); Way(aim - 2, luck.TwoLower); }
        else { var low = Math.Min(luck.OneLower, oneLower ?? 1); Way(aim, luck.AsAimed + luck.OneLower - low); Way(aim - 1, low); }
        if (risky && luck.Ruined > 0) ways.Add((null, luck.Ruined));
        return ways;
    }

    /// <summary>Throw the dice for one piece of work. They are only thrown where they could fall differently.</summary>
    internal static string? Roll(LifeState l, Recipe r, Random rng, double? oneLower = null)
    {
        var ways = Chances(l, r, oneLower); if (ways.Count == 1) return ways[0].Quality;
        var at = rng.NextDouble(); foreach (var (quality, chance) in ways) if ((at -= chance) < 0) return quality;
        return ways[^1].Quality;
    }

    /// <summary>The crafts in which safe work can come out one lower, so that a workshop is worth something, each with the station it is done at. A dish always turns out as well as its cook can make it.</summary>
    public static IEnumerable<(string Craft, string Station)> ForWorkshops(ContentSet c) => Crafts.Select(craft => (craft, c.Recipes.Values.FirstOrDefault(r => r.Craft == craft && r.Luck && !r.Waits)?.Station)).Where(w => w.Station is not null).Select(w => (w.craft, w.Station!));

    /// <summary>What ruined work leaves: part of the materials, never the crystals.</summary>
    public static IEnumerable<(string Id, int Count)> Scrap(ContentSet c, Recipe r) => r.Takes.Where(t => c.Materials[t.Id].Kind != "crystal").Select(t => (t.Id, (int)Math.Floor(t.Count * c.Config.Spec.Items.RuinedScrapFraction + 1e-9))).Where(t => t.Item2 > 0);

    /// <summary>What taking a piece apart gives back.</summary>
    /// <summary>Whether this life can work at a station that isn't there: a Dwarf's Deep Forge stands wherever they do.</summary>
    public static bool Anywhere(LifeState l, string station) => station == Forge && l.Race.LockedSkill.Id == "deep_forge" && l.Belongings is not null;

    public static int Salvage(LifeState l, Gear g) { var s = l.Content.Config.Spec.Crafting; var units = l.Content.Gear[g.Kind].Units; return l.Powers.Race.Salvages((int)Math.Floor(units * s.SalvageByRace.GetValueOrDefault(l.Race.Id, s.Salvage) + 1e-9), units); }

    /// <summary>The kit that mends a piece: one of the grade of its material.</summary>
    public static MaterialDef? Kit(ContentSet c, Gear g) => c.Materials.Values.FirstOrDefault(m => m.Kind == "kit" && m.Grade == c.Materials[g.Material].Grade);
}

/// <summary>Eating and being hungry.</summary>
public static class Food
{
    private static FoodSpec Spec(LifeState l) => l.Content.Config.Spec.Food;
    private static double Day(LifeState l) => l.Content.Config.Spec.Time.InGameDayRealMinutes;

    public static bool GetsHungry(LifeState l) => l.Belongings is not null && !Spec(l).NeverHungry.Contains(l.Race.Category);
    /// <summary>Minutes of play until hunger. Below 0 once it is there.</summary>
    public static double HungryIn(LifeState l) => l.AteAtMinute + Spec(l).HungryAfterDays * l.Powers.HungryAfter * Day(l) - l.PlayMinutes;
    public static bool Hungry(LifeState l) => GetsHungry(l) && HungryIn(l) <= 0;

    /// <summary>What the last meal still adds to "health", "core" or "rest".</summary>
    public static double Adds(LifeState l, string what) => l.Meal is { } meal && meal.What == what && l.PlayMinutes < meal.UntilMinute ? meal.Share : 0;
    public static double Rest(LifeState l) => (1 + Adds(l, "rest")) * Math.Min(Hungry(l) ? Spec(l).HungryRest : 1, l.Vows.RestShare);   // hunger and a vow of vengeance don't add up

    internal static void Eat(LifeState l, string what, double share) { if (share > 0) l.Meal = new Meal(what, share, l.PlayMinutes + Spec(l).LastsDays * Day(l)); l.AteAtMinute = l.PlayMinutes; }
}

/// <summary>What the last dish still does.</summary>
public sealed record Meal(string What, double Share, double UntilMinute);
