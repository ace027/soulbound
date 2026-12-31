namespace Soulbound.Rules;

// Numbers tab, "Item values". What an item is made of and what it does is in items.json; prices, loot and wear are in spec.items.

public sealed class LootRow
{
    public double MaterialChance { get; set; }
    public string MaterialGrade { get; set; } = "";
    /// <summary>Only creatures that live by magic leave crystals.</summary>
    public double CrystalChance { get; set; }
    public string Crystal { get; set; } = "";
    /// <summary>People leave worn gear instead of materials.</summary>
    public double GearChance { get; set; }
    public string GearQuality { get; set; } = "";
}

public sealed class DungeonLoot
{
    public int Coin { get; set; }
    public int Materials { get; set; }
    public string[] Grades { get; set; } = [];
    public string ChestCrystal { get; set; } = "";
    public int ChestCrystals { get; set; }
    public string CoreCrystal { get; set; } = "";
    public int CoreCrystals { get; set; }
}

public sealed class ItemsSpec
{
    /// <summary>What each quality multiplies a blow or an armor value by, from the lowest to the highest.</summary>
    public Dictionary<string, double> Quality { get; set; } = new();
    public double RuinedScrapFraction { get; set; }
    public double PriceOverMaterials { get; set; }
    public Dictionary<string, double> GradePrices { get; set; } = new();
    /// <summary>The quality that work in a grade of material aims for.</summary>
    public Dictionary<string, string> GradeAims { get; set; } = new();
    /// <summary>What each quality below or above the aim does to the price.</summary>
    public double PriceOneLower { get; set; } = 1;
    public double PriceOneHigher { get; set; } = 1;
    public double BrokenRepairFraction { get; set; }
    public double BrokenWeaponDamage { get; set; } = 1;
    /// <summary>Seconds of swings that land for each hundredth a weapon wears.</summary>
    public double WeaponSecondsPerPercent { get; set; }
    /// <summary>How many times its wearer's full health in blows for each hundredth armor wears.</summary>
    public double ArmorHealthPerPercent { get; set; }
    public double DualWieldFaster { get; set; } = 1;
    public double DualWieldDamage { get; set; } = 1;
    /// <summary>Motes a focus takes off the spells of its aspect.</summary>
    public double FocusMotes { get; set; }
    public string[] NaturalQualityByStage { get; set; } = [];
    public Dictionary<string, double> WeightLimits { get; set; } = new();
    public double MaterialWeight { get; set; }
    public double CrystalWeight { get; set; }
    public double PotionWeight { get; set; }
    /// <summary>How many times the limit someone can carry at all, and how fast they move above the limit.</summary>
    public double OverloadMost { get; set; } = 1;
    public double OverloadSpeed { get; set; } = 1;
    public Dictionary<string, LootRow> Loot { get; set; } = new();
    public double[] DroppedCondition { get; set; } = [1, 1];
    public Dictionary<string, DungeonLoot> DungeonLoot { get; set; } = new();
}

public sealed class MaterialDef
{
    public string Id { get; set; } = "";
    public string Grade { get; set; } = "common";
    public string Kind { get; set; } = "metal";       // metal | leather | wood | cloth | stone | dust | crystal | potion | bandage | herb | meat | fish | plant | dish | kit | practice | forage | rock | claim
    /// <summary>Merchants keep it in stock.</summary>
    public bool Sold { get; set; }
    /// <summary>Nobody buys it.</summary>
    public bool Unsold { get; set; }
    /// <summary>Skysteel: gear made of it weighs nothing, and plate disturbs magic no more than mail.</summary>
    public bool Weightless { get; set; }
    /// <summary>Moonwood: a weapon made of it takes a mote off the spells of these aspects.</summary>
    public string[] MotesOff { get; set; } = [];
    /// <summary>How it is gathered: plant, ore, fish or wood. Null for what is not.</summary>
    public string? Gather { get; set; }
    /// <summary>Its price, where that isn't the price of its grade.</summary>
    public double? Price { get; set; }
    /// <summary>How well it was made, for things that can be made better or worse, and the id of the one as good as its materials aim for. See <see cref="Crafting.Variant"/>.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public string? Quality { get; internal set; }
    [System.Text.Json.Serialization.JsonIgnore] public string? Plain { get; internal set; }
    /// <summary>The two potions that are brewed as one in it. Null for everything else.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public (string One, string Other)? Mixed { get; internal set; }
    /// <summary>What it does for whoever takes it. Null for everything that is only made into something else.</summary>
    public UseDef? Use { get; set; }
}

/// <summary>A kind of gear. One material of the right kind and a quality make it a piece.</summary>
public sealed class GearDef
{
    public string Id { get; set; } = "";
    public string Slot { get; set; } = "weapon";      // weapon | shield | armor
    public string Family { get; set; } = "";
    public int Hands { get; set; } = 1;
    /// <summary>How long a full blow takes and the power it has. A sword's are those of the basic attack.</summary>
    public double Seconds { get; set; } = 1;
    public double Power { get; set; }
    /// <summary>Meters more than a sword reaches.</summary>
    public double Reach { get; set; }
    /// <summary>Meters its arrows fly. 0 for everything held in the hand.</summary>
    public double Range { get; set; }
    /// <summary>How much of a blow's Will it earns.</summary>
    public double Will { get; set; } = 1;
    public double IgnoresArmor { get; set; }
    public bool LastBlowStaggers { get; set; }
    /// <summary>How much power of the last blow in a chain bleeds out over time.</summary>
    public double LastBlowBleeds { get; set; }
    /// <summary>Made for the spells of one aspect.</summary>
    public bool Focus { get; set; }
    public double Armor { get; set; }
    /// <summary>What a held guard lets through, for a shield.</summary>
    public double GuardTaken { get; set; }
    public double Speed { get; set; } = 1;
    public double Flow { get; set; } = 1;
    /// <summary>The chance that a spell comes apart in this armor.</summary>
    public double Fizzle { get; set; }
    /// <summary>Motes an Elf loses each second in it, if it is metal.</summary>
    public double MetalDrain { get; set; }
    public int Units { get; set; }
    public int Shards { get; set; }
    public double Weight { get; set; }
    public string[] MadeOf { get; set; } = [];
    /// <summary>Part of the body. It can't be bought, dropped or worn out.</summary>
    public bool Natural { get; set; }
}

/// <summary>One piece of gear that someone owns.</summary>
public sealed class Gear
{
    public string Kind { get; set; } = "";
    public string Material { get; set; } = "";
    public string Quality { get; set; } = "standard";
    /// <summary>The aspect a focus was made for.</summary>
    public string? Aspect { get; set; }
    /// <summary>1 is as new, 0 is broken.</summary>
    public double Condition { get; set; } = 1;
    /// <summary>A life began with it, so it can't be sold.</summary>
    public bool Starting { get; set; }
    /// <summary>Who made it, as far as anybody remembers.</summary>
    public Maker By { get; set; }
    public bool Broken => Condition <= 0;
    /// <summary>The weave and the runes that were put into it, if any.</summary>
    public Imbued? In { get; internal set; }
}

/// <summary>Whose hands a piece comes from: this life's own, or those behind a merchant's stall. Of what somebody left behind nobody knows it.</summary>
public enum Maker : byte { Unknown, Self, Smith }

/// <summary>What one life carries and wears. It all stays behind when the life ends.</summary>
public sealed class Belongings
{
    public int Coin { get; set; }
    /// <summary>Materials and crystals, by how many there are.</summary>
    public Dictionary<string, int> Goods { get; } = [];
    /// <summary>Gear that is carried and not worn.</summary>
    public List<Gear> Bag { get; } = [];
    public Gear? Main { get; set; }
    public Gear? Off { get; set; }
    public Gear? Suit { get; set; }

    public IEnumerable<Gear> Worn => new[] { Main, Off, Suit }.OfType<Gear>();
    public IEnumerable<Gear> All => Worn.Concat(Bag);
}

/// <summary>Things found, bought or left: materials by count, and gear.</summary>
public sealed class Find
{
    public int Coin { get; set; }
    public Dictionary<string, int> Goods { get; } = [];
    public List<Gear> Gear { get; } = [];
    /// <summary>A recipe, which is learned at once. See <see cref="Crafting.Lessons"/>.</summary>
    public string? Lesson { get; set; }
    public bool Empty => Coin == 0 && Goods.Count == 0 && Gear.Count == 0 && Lesson is null;
    public void Add(string material, int count) { if (count > 0) Goods[material] = Goods.GetValueOrDefault(material) + count; }
    public void Add(Find more) { Coin += more.Coin; foreach (var (id, n) in more.Goods) Add(id, n); Gear.AddRange(more.Gear); Lesson ??= more.Lesson; }
}

/// <summary>What items are worth, weigh and do. A life without <see cref="LifeState.Belongings"/>, such as the simulator's, fights with a Standard sword in Standard light armor, or with its own body.</summary>
public static class Outfit
{
    public const string Fists = "fists";

    // ---- what an item is worth -------------------------------------------------------

    public static double Price(ContentSet c, MaterialDef m) => m.Price ?? c.Config.Spec.Items.GradePrices[m.Grade];

    /// <summary>The price of a piece as new, with what was put into it.</summary>
    public static double Price(ContentSet c, Gear g) => PlainPrice(c, g) + (g.In?.Price(c) ?? 0);
    /// <summary>Its materials, by how well the work came out against what they aim for.</summary>
    public static double PlainPrice(ContentSet c, Gear g)
    {
        var s = c.Config.Spec.Items; var def = c.Gear[g.Kind]; var material = c.Materials[g.Material]; var ranks = s.Quality.Keys.ToList();
        var off = ranks.IndexOf(g.Quality) - ranks.IndexOf(s.GradeAims[material.Grade]);
        return (s.PriceOverMaterials * def.Units * Price(c, material) + def.Shards * s.GradePrices["shard"]) * Math.Pow(off < 0 ? s.PriceOneLower : s.PriceOneHigher, Math.Abs(off));
    }

    public static double Weight(ContentSet c, MaterialDef m) => m.Kind switch { "crystal" => c.Config.Spec.Items.CrystalWeight, "potion" or "bandage" or "dish" or "kit" => c.Config.Spec.Items.PotionWeight, _ => c.Config.Spec.Items.MaterialWeight };
    public static double Weight(ContentSet c, Gear g) => c.Materials[g.Material].Weightless ? 0 : c.Gear[g.Kind].Weight;
    public static double Weight(ContentSet c, Find f) => f.Goods.Sum(kv => kv.Value * Weight(c, c.Materials[kv.Key])) + f.Gear.Sum(g => Weight(c, g));

    // ---- who can carry and wear what ---------------------------------------------------

    /// <summary>Whether this body can hold gear. A form can take that limit away.</summary>
    public static bool CanHold(LifeState l) => l.Race is { NoGear: false, NoHands: false } || l.Race.Forms.Exists(f => f.HoldsGear && l.FormsTaken.Contains(f.Id));

    public static bool CanWear(LifeState l) => CanHold(l) && !l.Race.OwnArmor;

    public static double Load(LifeState l)
    {
        if (l.Belongings is not { } own) return 0;
        var load = 0.0; foreach (var (id, n) in own.Goods) load += n * Weight(l.Content, l.Content.Materials[id]); foreach (var g in own.All) load += Weight(l.Content, g);
        return load;
    }
    public static double Limit(LifeState l) => l.Content.Config.Spec.Items.WeightLimits[l.Race.StartClass] * l.Powers.CarriesMore;
    /// <summary>Too much on the back to sprint or dodge.</summary>
    public static bool Overloaded(LifeState l) => l.Belongings is not null && Load(l) > Limit(l) + 1e-9;
    /// <summary>Whether this much more can be carried at all.</summary>
    public static bool Fits(LifeState l, double weight) => Load(l) + weight <= Limit(l) * l.Content.Config.Spec.Items.OverloadMost + 1e-9;

    // ---- in the hands --------------------------------------------------------------------

    public static GearDef? Def(LifeState l, Gear? g) => g is null ? null : l.Content.Gear[g.Kind];
    private static ItemsSpec Spec(LifeState l) => l.Content.Config.Spec.Items;

    /// <summary>A body that fights with its own claws and hide, whether nothing fits it or it has no hands.</summary>
    private static bool OwnBody(LifeState l) => l.Race.NoGear || l.Race.NoHands;
    /// <summary>How good the claws and hide of a body without gear are at this stage. Fists of those who can hold a weapon stay Standard.</summary>
    private static double Natural(LifeState l) => OwnBody(l) || l.Race.OwnArmor ? Spec(l).Quality[Spec(l).NaturalQualityByStage[l.Stage - 1]] : 1;

    /// <summary>The weapon a life strikes with. Bare hands if it holds none.</summary>
    public static GearDef Weapon(LifeState l) => Def(l, l.Belongings?.Main) ?? l.Content.Gear[Fists];
    /// <summary>A weapon in each hand. A focus in the second one only helps spells.</summary>
    public static bool Dual(LifeState l) => Def(l, l.Belongings?.Off) is { Slot: "weapon", Focus: false } && l.Belongings!.Main is not null;
    public static bool Unarmed(LifeState l) => l.Belongings is null ? l.Race.Kind == "slime" : Weapon(l).Family == "unarmed";

    /// <summary>What the quality of the weapon multiplies a blow or a technique by. With two, their average counts.</summary>
    public static double Edge(LifeState l)
    {
        if (l.Belongings is not { } own) return 1;
        if (own.Main is not { } main) return OwnBody(l) ? Natural(l) : 1;
        double Of(Gear g) => g.Broken ? Spec(l).BrokenWeaponDamage : Spec(l).Quality[g.Quality] * Better(l, g);
        var edge = Dual(l) ? (Of(main) + Of(own.Off!)) / 2 : Of(main);
        return OwnBody(l) ? Math.Max(edge, Natural(l)) : edge;
    }

    /// <summary>How much better a piece does what it does for whoever made it: a weapon's damage, armor's protection. A Living Workshop gives that to one that was carried for days, Living Metal to every one. The better of the two counts.</summary>
    public static double Better(LifeState l, Gear g) => Math.Max(Workshop(l, g), g is { By: Maker.Self, Broken: false } && l.Played ? l.Powers.Race.OwnGear : 1);
    private static double Workshop(LifeState l, Gear g) => l.Birthright?.Id == "living_workshop" && !g.Broken && l.GiftRecord.Pieces.Find(p => ReferenceEquals(p.Piece, g)) is { Level: > 0 and var level } ? 1 + l.Content.Birthrights["living_workshop"].Values["perLevel"] * level : 1;

    private static IEnumerable<Gear> Held(LifeState l) => l.Belongings is { } own ? new[] { own.Main, own.Off }.OfType<Gear>().Where(g => !g.Broken) : [];
    private static IEnumerable<Gear> Foci(LifeState l, string aspect) => Held(l).Where(g => l.Content.Gear[g.Kind].Focus && g.Aspect == aspect);

    /// <summary>What a focus multiplies the spells of its aspect by. Only good ones, from Fine up, do.</summary>
    public static double FocusPower(LifeState l, string? aspect) => aspect is null ? 1 : Foci(l, aspect).Select(g => Spec(l).Quality[g.Quality]).Append(1).Max();
    /// <summary>Motes that what is held takes off a spell of an aspect. Two foci for one aspect are no better than one.</summary>
    public static double MotesOff(LifeState l, string? aspect) => aspect is null ? 0 : (Foci(l, aspect).Any() ? Spec(l).FocusMotes : 0) + (Held(l).Any(g => l.Content.Materials[g.Material].MotesOff.Contains(aspect)) ? 1 : 0);
    public static GearDef? Shield(LifeState l) => l.Belongings?.Off is { Broken: false } off && l.Content.Gear[off.Kind] is { Slot: "shield" } def ? def : null;

    // ---- on the body -------------------------------------------------------------------------

    private static GearDef? Suit(LifeState l) => l.Belongings?.Suit is { Broken: false } suit ? l.Content.Gear[suit.Kind] : null;

    /// <summary>Armor before level and form lift it.</summary>
    public static double Armor(LifeState l)
    {
        if (l.Belongings is not { } own) return l.Race.BaseArmor;
        double Of(Gear? g) => g is { Broken: false } ? l.Content.Gear[g.Kind].Armor * Spec(l).Quality[g.Quality] * Better(l, g) : 0;
        var worn = Of(own.Suit) + Of(own.Off);
        return OwnBody(l) || l.Race.OwnArmor ? Math.Max(worn, l.Race.BaseArmor * Natural(l)) : worn;
    }

    /// <summary>The chance that a spell comes apart. A weave's own stability changes nothing yet.</summary>
    public static double Fizzle(LifeState l) => Suit(l) is not { } suit ? 0 : l.Content.Materials[l.Belongings!.Suit!.Material].Weightless ? Math.Min(suit.Fizzle, l.Content.Gear["mail"].Fizzle) : suit.Fizzle;
    public static double Flow(LifeState l) => Suit(l)?.Flow ?? 1;

    /// <summary>Motes an Elf loses each second to the metal on their body.</summary>
    public static double Drain(LifeState l)
    {
        if (!l.Race.MetalDrains || Suit(l) is not { } suit || l.Content.Materials[l.Belongings!.Suit!.Material].Kind != "metal") return 0;
        return suit.Id == "jerkin" && l.Race.Forms.Exists(f => f.WearsLightMetal && l.FormsTaken.Contains(f.Id)) ? 0 : suit.MetalDrain;
    }

    /// <summary>What armor and load do to the way a body moves.</summary>
    public static double Speed(LifeState l) => l.Belongings is null ? 1 : (l.Belongings.Suit is { } suit ? l.Content.Gear[suit.Kind].Speed : 1) * (Overloaded(l) ? Spec(l).OverloadSpeed : 1);

    /// <summary>How well potions and bandages work on this body: 1 for most, 0 for those they do nothing for.</summary>
    public static double Helps(LifeState l) { var on = l.Content.Config.Spec.Healing.WorksOn; return on.TryGetValue(l.Race.Id, out var race) ? race : on.GetValueOrDefault(l.Race.Category, 1); }

    // ---- a new life ----------------------------------------------------------------------------

    /// <summary>The weapons a life can begin with: one of each family that is held, and a focus for each aspect a beginner can cast.</summary>
    public static List<Gear> FirstWeapons(ContentSet c) => [.. Common(c).Where(g => c.Gear[g.Kind].Slot == "weapon" && (g.Aspect is null || c.Skills.Values.Any(s => s is { GameOnly: true, Offered: true, Weave: { Shape: "bolt" } w } && s.Aspect == g.Aspect && c.Magic.RankToWeave(w) == 1)))];

    /// <summary>One Standard piece of every kind, from Common material.</summary>
    internal static IEnumerable<Gear> Common(ContentSet c)
    {
        var aspects = c.Skills.Values.Where(s => s is { GameOnly: true, Weave.Shape: "bolt" }).Select(s => s.Aspect!).Distinct().ToList();
        foreach (var def in c.Gear.Values.Where(d => !d.Natural))
        {
            var material = def.MadeOf.Select(kind => c.Materials.Values.First(m => m.Grade == "common" && m.Kind == kind)).First();
            foreach (var aspect in def.Focus ? aspects.ToArray<string?>() : [null]) yield return new Gear { Kind = def.Id, Material = material.Id, Aspect = aspect };
        }
    }

    /// <summary>Give a life its first things. <paramref name="weapon"/> is one of <see cref="FirstWeapons"/>; a body that can't hold gear gets none.</summary>
    public static void Begin(LifeState l, Gear? weapon)
    {
        if (l.Belongings is not null) return;
        l.Belongings = new Belongings(); if (Helps(l) > 0) foreach (var (id, count) in l.Content.Config.Spec.Healing.FirstThings) l.Belongings.Goods[id] = count;
        if (!CanHold(l)) return;
        Gear New(string kind, string material, string? aspect) => new() { Kind = kind, Material = material, Aspect = aspect, Starting = true };
        var first = weapon ?? FirstWeapons(l.Content)[0]; var suit = Common(l.Content).First(g => g.Kind == "jerkin");
        l.Belongings.Main = New(first.Kind, first.Material, first.Aspect); if (CanWear(l)) l.Belongings.Suit = New(suit.Kind, suit.Material, null);
    }
}

/// <summary>What creatures and dungeons leave behind.</summary>
public static class Loot
{
    /// <summary>What one defeated creature leaves. Coin always; the rest is luck.</summary>
    /// <param name="material">How many times as often it is a material, see <see cref="Titles.LootChance"/>.</param>
    public static Find From(ContentSet c, CreatureDef creature, Random rng, double material = 1)
    {
        var row = c.Config.Spec.Items.Loot[creature.Tier]; var find = new Find { Coin = Economy.Whole(c.Config.Spec.Economy.CreatureCoin[creature.Tier], rng) };
        if (creature.Wears.Length > 0) { if (rng.NextDouble() < row.GearChance) find.Gear.Add(Worn(c, creature, row.GearQuality, rng)); }
        else if (creature.Drops is { } drop && rng.NextDouble() < row.MaterialChance * material) find.Add(drop, 1);
        if ((creature.Meat ?? creature.PlayedMeat) is { } meat) find.Add(meat, 1);   // always, so it needs no dice
        if (creature.Power == "magic" && rng.NextDouble() < row.CrystalChance) find.Add(row.Crystal, 1);
        return find;
    }

    private static Gear Worn(ContentSet c, CreatureDef by, string quality, Random rng) => Worn(c, by.Wears, quality, rng);

    /// <summary>One piece of these kinds, as worn as what people leave.</summary>
    public static Gear Worn(ContentSet c, string[] kinds, string quality, Random rng)
    {
        var s = c.Config.Spec.Items; var def = c.Gear[kinds[rng.Next(kinds.Length)]]; var grade = s.GradeAims.First(g => g.Value == quality).Key;
        var made = def.MadeOf.Select(kind => c.Materials.Values.FirstOrDefault(m => m.Grade == grade && m.Kind == kind)).OfType<MaterialDef>().First();
        var aspects = c.Skills.Values.Where(k => k is { GameOnly: true, Weave.Shape: "bolt" }).Select(k => k.Aspect).Distinct().ToList();
        return new Gear { Kind = def.Id, Material = made.Id, Quality = quality, Aspect = def.Focus ? aspects[rng.Next(aspects.Count)] : null, Condition = s.DroppedCondition[0] + rng.NextDouble() * (s.DroppedCondition[1] - s.DroppedCondition[0]) };
    }

    /// <summary>What the chest at a dungeon's core holds. With <paramref name="life"/>, sometimes a recipe this life doesn't know.</summary>
    public static Find Chest(ContentSet c, string grade, Random rng, LifeState? life = null)
    {
        var row = c.Config.Spec.Items.DungeonLoot[grade]; var find = new Find { Coin = row.Coin };
        var kinds = c.Materials.Values.Where(m => row.Grades.Contains(m.Grade) && Crafting.IsMaterial(m)).ToList(); for (var n = 0; n < row.Materials; n++) find.Add(kinds[rng.Next(kinds.Count)].Id, 1);
        find.Add(row.ChestCrystal, row.ChestCrystals);
        if (life is not null && c.Config.Spec.Crafting.RecipeInChest.GetValueOrDefault(grade) is > 0 and var chance && c.Config.Spec.Crafting.RecipeGrades[grade].SelectMany(g => Crafting.Lessons(life, g)).ToList() is { Count: > 0 } lessons && rng.NextDouble() < chance) find.Lesson = lessons[rng.Next(lessons.Count)];
        return find;
    }

    /// <summary>What a shattered core leaves.</summary>
    public static Find Core(ContentSet c, string grade) { var row = c.Config.Spec.Items.DungeonLoot[grade]; var find = new Find(); find.Add(row.CoreCrystal, row.CoreCrystals); return find; }
}

/// <summary>Why something can't be done with an item.</summary>
public enum ItemUse { Done, NotNow, NotHere, TooPoor, TooHeavy, NotForSale, NoNeed, CantHold, NoHelp, NotYet, Oath }

/// <summary>A town merchant: Common materials, Standard gear and shards, at the listed price, and a tenth more for those the town doesn't trust. They pay everyone two fifths of the listed price.</summary>
public static class Merchant
{
    /// <summary>The stalls trade with whoever the town lets in, and the trader outside its gate with everybody who isn't Hunted.</summary>
    public static bool Serves(LifeState l, bool outside) => outside ? Reputation.TierOf(l, Reputation.RulerHere(l)) > Tier.Hunted : Reputation.TownOpen(l, l.Towns.Here);
    /// <summary>What is asked of this life, against the listed price: more of whom the town doesn't trust, less of whoever haggles.</summary>
    private static double Markup(LifeState l, bool haggled = true) => (Reputation.TownTier(l, Reputation.RulerHere(l)) is var tier && (tier >= Tier.Trusted || tier == Tier.Wary && People.Honeyed(l)) ? 1 : 1 + l.Content.Factions.Rules.Wary) * (haggled ? l.Powers.Buys : 1);

    public static List<MaterialDef> Materials(ContentSet c) => [.. c.Materials.Values.Where(m => m.Sold)];
    public static List<Gear> Gear(ContentSet c) => [.. Outfit.Common(c)];

    private static int Up(double coin) => Math.Max(1, (int)Math.Ceiling(coin - 1e-9));
    private static int Down(double coin) => Math.Max(1, (int)Math.Floor(coin + 1e-9));
    /// <summary>The listed price, which those the town trusts pay.</summary>
    public static int Asks(ContentSet c, MaterialDef m) => Up(Outfit.Price(c, m));
    public static int Asks(ContentSet c, Gear g) => Up(Outfit.Price(c, g));
    /// <param name="haggled">False for what somebody else of the same standing pays.</param>
    public static int Asks(LifeState l, MaterialDef m, bool haggled = true) => Up(Outfit.Price(l.Content, m) * Markup(l, haggled));
    public static int Asks(LifeState l, Gear g, bool haggled = true) => Up(Outfit.Price(l.Content, g) * Markup(l, haggled));
    public static int Pays(ContentSet c, MaterialDef m) => Down(Outfit.Price(c, m) * c.Config.Spec.Economy.SellToNpcFraction);
    /// <summary>What they give for a piece as it is now: worn gear is worth less.</summary>
    public static int Pays(ContentSet c, Gear g) => Down(Outfit.Price(c, g) * c.Config.Spec.Economy.SellToNpcFraction * g.Condition);
    /// <summary>A full repair costs a tenth of the price, a partial one less. Something broken costs a quarter. What was put into it doesn't wear, and costs nothing here.</summary>
    public static int RepairCost(LifeState l, Gear g)
    {
        var spec = l.Content.Config.Spec; var price = Outfit.PlainPrice(l.Content, g);
        return Up((g.Broken ? price * spec.Items.BrokenRepairFraction : Economy.RepairCost(spec.Economy, price, g.Condition)) * Markup(l));
    }
}
