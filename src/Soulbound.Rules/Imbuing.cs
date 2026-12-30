namespace Soulbound.Rules;

// Items and Crafting tab, "Imbuing"; Numbers tab, "Crafting". Every number is in imbuing.json. What is in an item is <see cref="Gear.In"/>. The simulator doesn't use this.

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
    /// <summary>How near to a leyline is on it.</summary>
    public double LeylineMeters { get; set; }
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

/// <summary>What was put into one item. It goes wherever the item goes.</summary>
public sealed class Imbued
{
    public SetWeave? Weave { get; internal set; }
    /// <summary>An item that holds a spell with all its charges, or with so many of them, without the work. For test starts and films.</summary>
    public static void Give(Gear g, string skill, string crystal, int most, double? charges = null) => (g.In ??= new()).Weave = new() { Skill = skill, Crystal = crystal, Most = most, Charges = charges ?? most };
    /// <summary>A rune on an item without the work. For test starts.</summary>
    public static void Carve(ContentSet c, Gear g, string rune) => (g.In ??= new()).Runes.Add(c.Imbuing.Runes.Kinds.ContainsKey(rune) ? rune : throw new UnknownContentException(rune));
    public List<string> Runes { get; } = [];
    /// <summary>For things that lie on the ground.</summary>
    internal static Imbued Keep(Keeper k, Imbued? i)
    {
        i ??= new Imbued(); i.Weave = k.Maybe(i.Weave, w => { var skill = k.Text(w?.Skill!); var crystal = k.Text(w?.Crystal!); var most = k.It(w?.Most ?? 0); w ??= new SetWeave { Skill = skill, Crystal = crystal, Most = most }; w.Charges = k.It(w.Charges); return w; });
        k.All(i.Runes); if (k.Loading) i.Known(k.Content); return i;
    }

    internal void Write(BinaryWriter w)
    {
        w.Write(Weave is not null); if (Weave is { } set) { w.Write(set.Skill); w.Write(set.Crystal); w.Write(set.Most); w.Write(set.Charges); }
        w.Write(Runes.Count); foreach (var rune in Runes) w.Write(rune);
    }
    internal static Imbued Read(BinaryReader r)
    {
        var i = new Imbued(); if (r.ReadBoolean()) i.Weave = new SetWeave { Skill = r.ReadString(), Crystal = r.ReadString(), Most = r.ReadInt32(), Charges = r.ReadDouble() };
        for (var n = r.ReadInt32(); n > 0; n--) i.Runes.Add(r.ReadString()); return i;
    }

    /// <summary>Whether the game still has everything it names, and its spell still has a weave.</summary>
    internal void Known(ContentSet c)
    {
        if (Weave is { } set) { if (!c.Skills.ContainsKey(set.Skill) || c.WeaveOf(set.Skill) is null) throw new UnknownContentException(set.Skill); if (!c.Imbuing.Enchanting.Holds.ContainsKey(set.Crystal)) throw new UnknownContentException(set.Crystal); }
        foreach (var rune in Runes) if (!c.Imbuing.Runes.Kinds.ContainsKey(rune)) throw new UnknownContentException(rune);
    }

    /// <summary>What it adds to the price of the item: its crystals, and the work.</summary>
    public double Price(ContentSet c)
    {
        double Of(string crystal) => c.Imbuing.PriceTimes * Outfit.Price(c, c.Materials[crystal]);
        return (Weave is { } set ? Of(set.Crystal) : 0) + Runes.Count * Of(c.Imbuing.Runes.Crystal);
    }
}

/// <summary>What keeps a life from working on an item or using it.</summary>
public enum ImbueUse { Ready, NotHere, WrongItem, NotYours, TooStrong, NeedsSkill, TooHard, Lacking, Asleep, NoSlot, AlreadyOn, Broken, Empty, Wait, NotNow, Full }

/// <summary>
/// A charge that was used: the spell, how the cast ended, how much of its power lands, and what it takes from the wielder.
/// A kill with it, or with a reaction it set off, is a kill. It counts for no deed about spells, casts, or hits and kills with an element, and feeds no affinity, or a bought wand would earn skills.
/// </summary>
public sealed record Discharge(SkillDef Spell, HitPlan? Plan, CastEnd End, double Lands, double Backlash);

/// <summary>Enchanting and runes for one life: the work, the charges, and what worn runes add.</summary>
public sealed class Imbuing(LifeState life, SkillGrowth growth)
{
    public const string Blows = "blows", Spells = "spells", Flow = "flow", Armor = "armor", Speed = "speed", Noticed = "noticed", Health = "health", SpellsTaken = "spells_taken";
    public static readonly string[] Stats = [Blows, Spells, Flow, Armor, Speed, Noticed, Health, SpellsTaken];

    private readonly ContentSet _c = life.Content;
    private EnchantingRules Rules => _c.Imbuing.Enchanting;
    private RuneRules Runes => _c.Imbuing.Runes;
    /// <summary>The moment from which charges work again.</summary>
    public double NextAt { get; set; } = double.NegativeInfinity;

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
        if (!life.Skills.ContainsKey(spell) || _c.WeaveOf(spell) is not { } weave || Rules.NeverShapes.Contains(weave.Shape) || growth.Record.UsedUp.ContainsKey(spell)) return ImbueUse.NotYours;
        if (!growth.Works(spell)) return ImbueUse.Asleep;
        if (!Rules.Holds.TryGetValue(crystal, out var most) || weave.Power > most) return ImbueUse.TooStrong;
        if (!growth.Knows(Rules.Skill) && !Rules.Untaught.Contains(crystal)) return ImbueUse.NeedsSkill;
        return TooHard(crystal) ? ImbueUse.TooHard : Has(crystal) ? ImbueUse.Ready : ImbueUse.Lacking;
    }

    /// <summary>Set the weave. The crystal is spent, and a weave that was there is lost with its own. Every time counts as one item infused.</summary>
    public ImbueUse Enchant(Gear g, string spell, string crystal)
    {
        if (CanEnchant(g, spell, crystal) is not ImbueUse.Ready and var why) return why;
        Spend(crystal); life.Bump(LiveCounters.ItemsInfused); var most = growth.Knows(Rules.Skill) ? Rules.Charges : Rules.ChargesUntaught;
        (g.In ??= new()).Weave = new SetWeave { Skill = spell, Crystal = crystal, Most = most, Charges = most };
        return ImbueUse.Ready;
    }

    // ---- using and refilling a charge -----------------------------------------------------

    private static bool Held(Belongings? own, Gear g) => own is not null && (own.Main == g || own.Off == g);

    public ImbueUse CanTrigger(Gear g, double now)
    {
        if (!Held(life.Belongings, g)) return ImbueUse.NotHere;
        if (g.In?.Weave is not { } set) return ImbueUse.Empty;
        return g.Broken ? ImbueUse.Broken : set.Charges < 1 - 1e-9 ? ImbueUse.Empty : now < NextAt ? ImbueUse.Wait : ImbueUse.Ready;
    }

    /// <summary>One charge less, and the wait begins.</summary>
    internal SetWeave Spend(Gear g, double now) { var set = g.In!.Weave!; set.Charges = Math.Max(0, set.Charges - 1); NextAt = now + Rules.WaitSeconds; return set; }
    /// <summary>The cast from an item was interrupted, as any spell can be. The charge is kept, but the wait begins.</summary>
    public void Interrupt(double now) => NextAt = now + Rules.WaitSeconds;

    /// <summary>
    /// Use a charge at a moment in seconds, when its cast is done: it takes as long as the spell's own. Null if it can't be used. The spell has its own power, whatever the wielder's gear, runes and spell skills are, and it teaches no magic.
    /// The dice are only thrown for a weave that doesn't hold completely; what the wielder wears changes nothing about that.
    /// </summary>
    public Discharge? Trigger(Gear g, double now, Func<double> dice)
    {
        if (CanTrigger(g, now) != ImbueUse.Ready) return null;
        var set = Spend(g, now);
        var spell = _c.Skills[set.Skill]; var weave = _c.WeaveOf(set.Skill)!; var end = _c.Magic.EndOf(_c.Magic.StabilityOf(weave), dice);
        return new(spell, _c.GrownSpell(spell.Id)?.Hit ?? SkillPlans.Of(_c, spell), end, _c.Magic.Lands(end), _c.Magic.Backlash(life, weave.Power, end));
    }

    /// <summary>Stand on a leyline for some seconds: everything in the hands fills up at once.</summary>
    public void Rest(double seconds)
    {
        foreach (var g in new[] { life.Belongings?.Main, life.Belongings?.Off }.OfType<Gear>())
            if (g.In?.Weave is { } set) set.Charges = Math.Min(set.Most, set.Charges + set.Most * seconds / Rules.LeylineSeconds);
    }

    /// <summary>The motes that a caster gives for one charge. They don't have to know the weave.</summary>
    public int MotesFor(Gear g) => g.In?.Weave is { } set ? _c.WeaveOf(set.Skill)!.Cost : 0;

    /// <summary>Fill one charge from a caster's own motes, in peace. The caller takes <see cref="MotesFor"/> of them if this is ready.</summary>
    public ImbueUse Refill(Gear g, double motes, bool atPeace)
    {
        if (!atPeace) return ImbueUse.NotNow;
        if (!Mine(g)) return ImbueUse.NotHere;
        if (g.In?.Weave is not { } set) return ImbueUse.Empty;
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
        var on = g.In?.Runes ?? [];
        if (on.Contains(rune)) return ImbueUse.AlreadyOn;
        if (instead is null ? on.Count >= Slots(g) : !on.Contains(instead)) return ImbueUse.NoSlot;
        return !Carves ? ImbueUse.NeedsSkill : !Smith && TooHard(Runes.Crystal) ? ImbueUse.TooHard : Has(Runes.Crystal) ? ImbueUse.Ready : ImbueUse.Lacking;
    }

    /// <summary>Carve it for good. A rune whose place it takes is lost with its crystal.</summary>
    public ImbueUse Carve(Gear g, string rune, string? instead = null)
    {
        if (CanCarve(g, rune, instead) is not ImbueUse.Ready and var why) return why;
        Spend(Runes.Crystal); var on = (g.In ??= new()).Runes; if (instead is not null) on.Remove(instead); on.Add(rune); life.Bump(LiveCounters.RunesCarved);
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
        Spend(Runes.Practice.Crystal); Spend(material); life.Bump(LiveCounters.RunesPracticed);
        return ImbueUse.Ready;
    }

    /// <summary>The runes that work for this life: those on what it wears that isn't broken, each kind once.</summary>
    public IReadOnlySet<string> Worn => (life.Belongings?.Worn ?? []).Where(g => !g.Broken).SelectMany(g => g.In?.Runes ?? []).ToHashSet();

    /// <summary>What worn runes add to one of <see cref="Stats"/>.</summary>
    public double Adds(string stat) => Adds(life, stat);
    /// <summary>The same for the rules of a fight, which ask many times a second. Each stat has one rune, and two of a kind are no better than one.</summary>
    public static double Adds(LifeState life, string stat)
    {
        if (life.Belongings is not { } own || !(Has(own.Main) || Has(own.Off) || Has(own.Suit))) return 0;
        foreach (var (id, rune) in life.Content.Imbuing.Runes.Kinds) if (rune.Stat == stat) return On(own.Main, id) || On(own.Off, id) || On(own.Suit, id) ? rune.Adds : 0;
        return 0;
        static bool Has(Gear? g) => g is { Broken: false, In.Runes.Count: > 0 };
        static bool On(Gear? g, string id) => g is { Broken: false, In: { } set } && set.Runes.Contains(id);
    }

    /// <summary>The gear bucket with runes in it: what gear multiplies a stat by, and the runes added to that. Potions are in the same bucket.</summary>
    public double Bucket(string stat, double gear = 1) => gear + Adds(stat);

    /// <summary>Armor with runes, before level and form lift it: the rune adds to the quality of what protects this body.</summary>
    public double ArmorValue() => ArmorValue(life);
    public static double ArmorValue(LifeState life)
    {
        var all = Outfit.Armor(life); var adds = Adds(life, Armor); if (adds == 0) return all; var c = life.Content; var plain = (life.Belongings?.Worn ?? []).Where(g => !g.Broken).ToList();
        var worn = plain.Sum(g => c.Gear[g.Kind].Armor * c.Config.Spec.Items.Quality[g.Quality]);
        return all + adds * (worn >= all - 1e-9 ? plain.Sum(g => c.Gear[g.Kind].Armor) : life.Race.BaseArmor);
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
