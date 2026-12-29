namespace Soulbound.Rules;

// Items and Crafting tab, "Imbuing"; Numbers tab, "Crafting". Every number is in imbuing.json. Nothing in the played game or the simulator uses this yet.

public sealed class ImbuingSet
{
    public int SchemaVersion { get; set; }
    public EnchantingRules Enchanting { get; set; } = new();
    public RuneRules Runes { get; set; } = new();
    /// <summary>How many times its crystal's price a weave or a rune adds to an item.</summary>
    public double PriceTimes { get; set; }
}

public sealed class EnchantingRules
{
    public string Skill { get; set; } = "";
    public int Charges { get; set; }
    /// <summary>What an item holds that was enchanted without the skill, and the crystals that can be used without it.</summary>
    public int ChargesUntaught { get; set; }
    public string[] Untaught { get; set; } = [];
    /// <summary>The power of the strongest weave that each crystal holds.</summary>
    public Dictionary<string, double> Holds { get; set; } = [];
    public string[] Slots { get; set; } = [];
    public string[] NeverShapes { get; set; } = [];
    public double Minutes { get; set; }
    /// <summary>After a charge is used, none from any item works for this long.</summary>
    public double WaitSeconds { get; set; }
    /// <summary>How long a leyline takes to fill an empty item.</summary>
    public double LeylineSeconds { get; set; }
}

public sealed class RuneRules
{
    public string Skill { get; set; } = "";
    /// <summary>Forms that carve as if they knew the skill and had the craft rank for it.</summary>
    public string[] Forms { get; set; } = [];
    public string Crystal { get; set; } = "";
    public double Minutes { get; set; }
    /// <summary>How many runes an item of each quality takes.</summary>
    public Dictionary<string, int> Slots { get; set; } = [];
    public Dictionary<string, RuneDef> Kinds { get; set; } = [];
    public PracticeRune Practice { get; set; } = new();
}

/// <summary>What a rune that does nothing is carved with, and into what.</summary>
public sealed class PracticeRune { public string Crystal { get; set; } = ""; public string[] Kinds { get; set; } = []; public string Grade { get; set; } = ""; }

public sealed class RuneDef
{
    public string Aspect { get; set; } = "";
    /// <summary>One of <see cref="Imbuing.Stats"/>.</summary>
    public string Stat { get; set; } = "";
    public double Adds { get; set; }
}

/// <summary>A weave that a crystal holds in an item.</summary>
public sealed class SetWeave
{
    /// <summary>The spell it was woven from.</summary>
    public required string Skill { get; init; }
    public required string Crystal { get; init; }
    public required int Most { get; init; }
    /// <summary>Whole charges can be used. The rest is one that is filling up.</summary>
    public double Charges { get; internal set; }
}

/// <summary>What was put into one item.</summary>
public sealed class Imbued
{
    public SetWeave? Weave { get; internal set; }
    public List<string> Runes { get; } = [];
}

/// <summary>What was put into which item. It stands beside <see cref="Gear"/>, so saved lives don't change. Whoever connects it saves it with the item, and hands it on when the item changes hands.</summary>
public sealed class ImbuedItems
{
    private readonly Dictionary<Gear, Imbued> _by = new(ReferenceEqualityComparer.Instance);
    public Imbued? Of(Gear? g) => g is null ? null : _by.GetValueOrDefault(g);
    internal Imbued For(Gear g) => _by.TryGetValue(g, out var on) ? on : _by[g] = new();
    /// <summary>The item is gone, or went to somebody else.</summary>
    public Imbued? Remove(Gear g) => _by.Remove(g, out var on) ? on : null;
    public void Add(Gear g, Imbued on) => _by[g] = on;
    /// <summary>The runes this life has carved into items, and those for practice. Together they are the deed "carve 20 runes". Runes on a golem's own body are counted elsewhere.</summary>
    public int Carved { get; set; }
    public int Practiced { get; set; }
}

/// <summary>What keeps a life from working on an item or using it.</summary>
public enum ImbueUse { Ready, NotHere, WrongItem, NotYours, TooStrong, NeedsSkill, TooHard, Lacking, Asleep, NoSlot, AlreadyOn, Broken, Empty, Wait, NotNow, Full }

/// <summary>
/// A charge that was used: the spell, how the cast ended, how much of its power lands, and what it takes from the wielder.
/// A kill with it, or with a reaction it set off, is a kill. It counts for no deed about spells, casts, or hits and kills with an element, and feeds no affinity, or a bought wand would earn skills.
/// </summary>
public sealed record Discharge(SkillDef Spell, HitPlan? Plan, CastEnd End, double Lands, double Backlash);

/// <summary>Enchanting and runes for one life: the work, the charges, and what worn runes add.</summary>
public sealed class Imbuing(LifeState life, SkillGrowth growth, ImbuedItems items)
{
    public const string Blows = "blows", Spells = "spells", Flow = "flow", Armor = "armor", Speed = "speed", Noticed = "noticed", Health = "health", SpellsTaken = "spells_taken";
    public static readonly string[] Stats = [Blows, Spells, Flow, Armor, Speed, Noticed, Health, SpellsTaken];

    private readonly ContentSet _c = life.Content;
    private EnchantingRules Rules => _c.Imbuing.Enchanting;
    private RuneRules Runes => _c.Imbuing.Runes;
    private double _nextAt = double.NegativeInfinity;

    public ImbuedItems Items => items;

    /// <summary>Where an item is worked on: the station its material belongs to.</summary>
    public string Station(Gear g) => Crafting.For(_c.Materials[g.Material].Kind).Station;
    private bool Has(string crystal) => life.Belongings?.Goods.GetValueOrDefault(crystal) > 0;
    private bool Mine(Gear g) => life.Belongings?.All.Contains(g) == true;
    private bool TooHard(string crystal) => _c.Config.Spec.Crafting.GradeRanks[crystal] > Crafting.Rank(life);
    private void Spend(string crystal) { var goods = life.Belongings!.Goods; if (--goods[crystal] <= 0) goods.Remove(crystal); }

    // ---- setting a weave ---------------------------------------------------------------

    /// <summary>Whether this life can set one of its spells into an item with a crystal.</summary>
    public ImbueUse CanEnchant(Gear g, string spell, string crystal)
    {
        if (!Mine(g)) return ImbueUse.NotHere;
        if (_c.Gear[g.Kind] is not { Natural: false } def || !Rules.Slots.Contains(def.Slot)) return ImbueUse.WrongItem;
        if (!life.Skills.ContainsKey(spell) || _c.Skills[spell].Weave is not { } weave || Rules.NeverShapes.Contains(weave.Shape) || growth.Record.UsedUp.ContainsKey(spell)) return ImbueUse.NotYours;
        if (!growth.Works(spell)) return ImbueUse.Asleep;
        if (!Rules.Holds.TryGetValue(crystal, out var most) || weave.Power > most) return ImbueUse.TooStrong;
        if (!growth.Knows(Rules.Skill) && !Rules.Untaught.Contains(crystal)) return ImbueUse.NeedsSkill;
        return TooHard(crystal) ? ImbueUse.TooHard : Has(crystal) ? ImbueUse.Ready : ImbueUse.Lacking;
    }

    /// <summary>Set the weave. The crystal is spent, and a weave that was there is lost with its own. Every time counts as one item infused.</summary>
    public ImbueUse Enchant(Gear g, string spell, string crystal)
    {
        if (CanEnchant(g, spell, crystal) is not ImbueUse.Ready and var why) return why;
        Spend(crystal); var most = growth.Knows(Rules.Skill) ? Rules.Charges : Rules.ChargesUntaught;
        items.For(g).Weave = new SetWeave { Skill = spell, Crystal = crystal, Most = most, Charges = most };
        return ImbueUse.Ready;
    }

    // ---- using and refilling a charge -----------------------------------------------------

    private static bool Held(Belongings? own, Gear g) => own is not null && (own.Main == g || own.Off == g);

    public ImbueUse CanTrigger(Gear g, double now)
    {
        if (!Held(life.Belongings, g)) return ImbueUse.NotHere;
        if (items.Of(g)?.Weave is not { } set) return ImbueUse.Empty;
        return g.Broken ? ImbueUse.Broken : set.Charges < 1 - 1e-9 ? ImbueUse.Empty : now < _nextAt ? ImbueUse.Wait : ImbueUse.Ready;
    }

    /// <summary>The cast from an item was interrupted, as any spell can be. The charge is kept, but the wait begins.</summary>
    public void Interrupt(double now) => _nextAt = now + Rules.WaitSeconds;

    /// <summary>
    /// Use a charge at a moment in seconds, when its cast is done: it takes as long as the spell's own. Null if it can't be used. The spell has its own power, whatever the wielder's gear, runes and spell skills are, and it teaches no magic.
    /// The dice are only thrown for a weave that doesn't hold completely; what the wielder wears changes nothing about that.
    /// </summary>
    public Discharge? Trigger(Gear g, double now, Func<double> dice)
    {
        if (CanTrigger(g, now) != ImbueUse.Ready) return null;
        var set = items.Of(g)!.Weave!; set.Charges = Math.Max(0, set.Charges - 1); _nextAt = now + Rules.WaitSeconds;
        var spell = _c.Skills[set.Skill]; var weave = spell.Weave!; var end = _c.Magic.EndOf(_c.Magic.StabilityOf(weave), dice);
        return new(spell, SkillPlans.Of(_c, spell), end, _c.Magic.Lands(end), _c.Magic.Backlash(life, weave.Power, end));
    }

    /// <summary>Stand on a leyline for some seconds: everything in the hands fills up at once.</summary>
    public void Rest(double seconds)
    {
        foreach (var g in new[] { life.Belongings?.Main, life.Belongings?.Off }.OfType<Gear>())
            if (items.Of(g)?.Weave is { } set) set.Charges = Math.Min(set.Most, set.Charges + set.Most * seconds / Rules.LeylineSeconds);
    }

    /// <summary>The motes that a caster gives for one charge. They don't have to know the weave.</summary>
    public int MotesFor(Gear g) => items.Of(g)?.Weave is { } set ? _c.Skills[set.Skill].Weave!.Cost : 0;

    /// <summary>Fill one charge from a caster's own motes, in peace. The caller takes <see cref="MotesFor"/> of them if this is ready.</summary>
    public ImbueUse Refill(Gear g, double motes, bool atPeace)
    {
        if (!atPeace) return ImbueUse.NotNow;
        if (!Mine(g)) return ImbueUse.NotHere;
        if (items.Of(g)?.Weave is not { } set) return ImbueUse.Empty;
        if (set.Charges >= set.Most) return ImbueUse.Full;
        if (motes < MotesFor(g)) return ImbueUse.Lacking;
        set.Charges = Math.Min(set.Most, set.Charges + 1);
        return ImbueUse.Ready;
    }

    // ---- runes ------------------------------------------------------------------------------

    public int Slots(Gear g) => _c.Gear[g.Kind].Natural ? 0 : Runes.Slots[g.Quality];
    private bool Carves => growth.Knows(Runes.Skill) || Smith;
    /// <summary>A form that carves as if it knew the skill and had the rank for it.</summary>
    private bool Smith => Runes.Forms.Any(life.FormsTaken.Contains);

    /// <summary>Whether this life can carve a rune. In a full item it takes the place of <paramref name="instead"/>.</summary>
    public ImbueUse CanCarve(Gear g, string rune, string? instead = null)
    {
        if (!Mine(g) || !Runes.Kinds.ContainsKey(rune)) return ImbueUse.NotHere;
        if (Slots(g) == 0) return ImbueUse.WrongItem;
        var on = items.Of(g)?.Runes ?? [];
        if (on.Contains(rune)) return ImbueUse.AlreadyOn;
        if (instead is null ? on.Count >= Slots(g) : !on.Contains(instead)) return ImbueUse.NoSlot;
        return !Carves ? ImbueUse.NeedsSkill : !Smith && TooHard(Runes.Crystal) ? ImbueUse.TooHard : Has(Runes.Crystal) ? ImbueUse.Ready : ImbueUse.Lacking;
    }

    /// <summary>Carve it for good. A rune whose place it takes is lost with its crystal.</summary>
    public ImbueUse Carve(Gear g, string rune, string? instead = null)
    {
        if (CanCarve(g, rune, instead) is not ImbueUse.Ready and var why) return why;
        Spend(Runes.Crystal); var on = items.For(g).Runes; if (instead is not null) on.Remove(instead); on.Add(rune); items.Carved++;
        return ImbueUse.Ready;
    }

    public ImbueUse CanPractice(string material)
    {
        var p = Runes.Practice; if (!_c.Materials.TryGetValue(material, out var m) || !p.Kinds.Contains(m.Kind) || m.Grade != p.Grade) return ImbueUse.WrongItem;
        return !Carves ? ImbueUse.NeedsSkill : Has(p.Crystal) && Has(material) ? ImbueUse.Ready : ImbueUse.Lacking;
    }

    /// <summary>Carve a rune that does nothing into a plain piece of stone or wood, at its material's station and in the time of any rune. It counts for the deed and is worth nothing. It teaches what a practice piece of the other crafts does: <see cref="CraftingSpec.ShortWork"/> of a craft event.</summary>
    public ImbueUse Practice(string material)
    {
        if (CanPractice(material) is not ImbueUse.Ready and var why) return why;
        Spend(Runes.Practice.Crystal); Spend(material); items.Practiced++;
        return ImbueUse.Ready;
    }

    /// <summary>The runes that work for this life: those on what it wears that isn't broken, each kind once.</summary>
    public IReadOnlySet<string> Worn => (life.Belongings?.Worn ?? []).Where(g => !g.Broken).SelectMany(g => items.Of(g)?.Runes ?? []).ToHashSet();

    /// <summary>What worn runes add to one of <see cref="Stats"/>.</summary>
    public double Adds(string stat) => Worn.Select(id => Runes.Kinds[id]).Where(r => r.Stat == stat).Sum(r => r.Adds);

    /// <summary>The gear bucket with runes in it: what gear multiplies a stat by, and the runes added to that. Potions are in the same bucket.</summary>
    public double Bucket(string stat, double gear = 1) => gear + Adds(stat);

    /// <summary>Armor with runes, before level and form lift it: the rune adds to the quality of what protects this body.</summary>
    public double ArmorValue()
    {
        var all = Outfit.Armor(life); var plain = (life.Belongings?.Worn ?? []).Where(g => !g.Broken).ToList();
        var worn = plain.Sum(g => _c.Gear[g.Kind].Armor * _c.Config.Spec.Items.Quality[g.Quality]);
        return all + Adds(Armor) * (worn >= all - 1e-9 ? plain.Sum(g => _c.Gear[g.Kind].Armor) : life.Race.BaseArmor);
    }

    // ---- what it is worth -----------------------------------------------------------------------

    /// <summary>The price of a piece as new, with what was put into it.</summary>
    public double Price(Gear g)
    {
        var on = items.Of(g); double Of(string crystal) => _c.Imbuing.PriceTimes * Outfit.Price(_c, _c.Materials[crystal]);
        return Outfit.Price(_c, g) + (on?.Weave is { } set ? Of(set.Crystal) : 0) + (on?.Runes.Count ?? 0) * Of(Runes.Crystal);
    }

    internal static void Check(ContentSet c, List<string> errs)
    {
        var e = c.Imbuing.Enchanting; var r = c.Imbuing.Runes; var qualities = c.Config.Spec.Items.Quality.Keys;
        foreach (var id in new[] { e.Skill, r.Skill }.Where(id => !c.Growth.ById.ContainsKey(id))) errs.Add($"imbuing: unknown skill '{id}'");
        foreach (var id in e.Holds.Keys.Concat(e.Untaught).Append(r.Crystal).Append(r.Practice.Crystal).Where(id => !c.Materials.TryGetValue(id, out var m) || m.Kind != "crystal" || !c.Config.Spec.Crafting.GradeRanks.ContainsKey(id))) errs.Add($"imbuing: '{id}' is no crystal");
        foreach (var id in r.Forms.Where(id => !c.Races.Values.Any(x => x.Forms.Exists(f => f.Id == id)))) errs.Add($"imbuing: unknown form '{id}'");
        foreach (var shape in e.NeverShapes.Where(s => !Weave.Anchors.ContainsKey(s))) errs.Add($"imbuing: unknown shape '{shape}'");
        if (!qualities.ToHashSet().SetEquals(r.Slots.Keys)) errs.Add("imbuing: every quality needs its number of rune slots");
        if (e.Charges < 1 || e.ChargesUntaught < 1 || e.LeylineSeconds <= 0) errs.Add("imbuing: an item needs charges and a leyline time");
        foreach (var (id, rune) in r.Kinds)
        {
            if (!Stats.Contains(rune.Stat) || rune.Adds == 0) errs.Add($"rune {id}: changes nothing known");
            if (!c.Strings.ContainsKey($"rune.{id}.name") || !c.Strings.ContainsKey($"rune.{id}.now")) errs.Add($"rune {id}: no name or text in strings.en.json");
        }
        if (!Weave.Valence.Keys.ToHashSet().SetEquals(r.Kinds.Values.Select(x => x.Aspect)) || r.Kinds.Count != Weave.Valence.Count) errs.Add("imbuing: needs one rune for every aspect");
        if (!c.Materials.Values.Any(m => r.Practice.Kinds.Contains(m.Kind) && m.Grade == r.Practice.Grade)) errs.Add("imbuing: nothing to practice runes on");
        if (r.Kinds.Values.Select(x => x.Stat).Distinct().Count() != r.Kinds.Count) errs.Add("imbuing: two runes change the same stat");
    }
}
