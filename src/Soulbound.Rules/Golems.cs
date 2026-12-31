namespace Soulbound.Rules;

// Numbers tab, "Golems". Every number is in golems.json. The simulator builds none.

public sealed class GolemSet
{
    public int SchemaVersion { get; set; }
    /// <summary>The skills that build golems, the better one last.</summary>
    public string[] Skills { get; set; } = [];
    /// <summary>What each skill lets companions do, beasts and golems together, the better one last.</summary>
    public Dictionary<string, GolemBond> Bonds { get; set; } = [];
    /// <summary>The one companion that comes along into a dungeon.</summary>
    public GolemShare InDungeons { get; set; } = new();
    /// <summary>What each kind of material changes about a body.</summary>
    public Dictionary<string, GolemBody> Bodies { get; set; } = [];
    public int Units { get; set; }
    public string Crystal { get; set; } = "";
    public double Minutes { get; set; }
    public string Fuel { get; set; } = "";
    /// <summary>In-game days of play that one piece of fuel lasts.</summary>
    public double FuelDays { get; set; }
    public double KitHealth { get; set; }
    /// <summary>Minutes of play after which the core of a broken one goes dark.</summary>
    public double DarkAfterMinutes { get; set; }
    /// <summary>Kinds of material that a golem to ride on can be made of.</summary>
    public string[] MountOf { get; set; } = [];
    /// <summary>Status effects that do nothing to a golem.</summary>
    public string[] Immune { get; set; } = [];
}

/// <summary>What each of one, two or more companions has. Their number is how many there may be.</summary>
public sealed class GolemBond { public double[] Power { get; set; } = []; public double[] Health { get; set; } = []; }
public sealed class GolemShare { public double Power { get; set; } public double Health { get; set; } }
public sealed class GolemBody { public double Speed { get; set; } = 1; public double Health { get; set; } = 1; public double Armor { get; set; } }

/// <summary>One golem. How hard it hits depends on its maker's skill, not on what it is made of.</summary>
public sealed class Golem : Follower
{
    /// <summary>Which of its maker's golems it is.</summary>
    public override string Who { get; init; } = "";
    public required string Material { get; init; }
    public required string Quality { get; init; }
    /// <summary>Built to ride on. It carries, and doesn't fight.</summary>
    public required bool Mount { get; init; }
    /// <summary>Minutes of play until it needs fuel.</summary>
    public double Fuel { get; internal set; }
    /// <summary>The minute of play when it broke, or null while it is whole.</summary>
    public double? BrokeAt { get; internal set; }
    public override bool Down => BrokeAt is not null;
    /// <summary>Its core went out. The body stays, and takes nobody's place.</summary>
    public bool Dark { get; internal set; }
    /// <summary>Whole and full again, as if somebody had all the kits in the world. Only for measuring.</summary>
    public void Restore() { Health = 1; BrokeAt = null; Dark = false; }
}

/// <summary>What a life remembers about its golems, saved with it. They stay behind and go dark when it ends.</summary>
public sealed class GolemRecord
{
    public List<Golem> All { get; } = [];
    /// <summary>How many this life has finished, for the deed that makes a Golem Lord. One to ride on counts too.</summary>
    public int Built { get; set; }
    /// <summary>The minute of play up to which fuel was burned.</summary>
    public double BurnedTo { get; set; }

    internal void Keep(Keeper k)
    {
        k.All(All, g =>
        {
            var who = k.Text(g?.Who ?? ""); var material = k.Text(g?.Material ?? ""); var quality = k.Text(g?.Quality ?? ""); var mount = k.It(g?.Mount ?? false); if (!k.Content.Materials.ContainsKey(material)) throw new UnknownContentException(material);
            g ??= new Golem { Who = who, Material = material, Quality = quality, Mount = mount }; g.Health = k.It(g.Health); g.Fuel = k.It(g.Fuel); g.BrokeAt = k.It(g.BrokeAt is not null) ? k.It(g.BrokeAt ?? 0) : null; g.Dark = k.It(g.Dark); return g;
        });
        Built = k.It(Built); BurnedTo = k.It(BurnedTo);
    }
}

/// <summary>What keeps a life from building or tending a golem.</summary>
public enum GolemUse { Ready, NeedsSkill, WrongMaterial, TooHard, Lacking, NoRoom, NotNow, NoNeed }

/// <summary>One life's golems. They share their places with tamed beasts. In a fight they follow every rule for companions: they go for whoever their maker fights, and what they do is their maker's deed.</summary>
public sealed class Golems(LifeState life, SkillGrowth growth, GolemRecord record, Pack? pack = null)
{
    /// <summary>What the recipes of golems begin with, and those of golems to ride on.</summary>
    public const string Walks = "golem:", Rides = "golem_mount:";
    private readonly ContentSet _c = life.Content;
    private Pack Beasts => pack ?? life.Pack;
    private GolemSet Rules => _c.Golems;
    private double Day => _c.Config.Spec.Time.InGameDayRealMinutes;
    private bool _inside;
    private Golem? _along;

    public GolemRecord Record => record;

    // ---- places ------------------------------------------------------------------------------

    // Whoever has companions keeps the skill in use, so what counts is that it is known.
    private GolemBond? Bond => Rules.Bonds.LastOrDefault(b => growth.Knows(b.Key)).Value;
    public IEnumerable<Golem> Walkers => record.All.Where(g => !g.Mount && !g.Dark);
    /// <summary>Beasts and golems that take a place. One that is broken or without fuel keeps its own.</summary>
    public int Companions => Beasts.Companions.Count + Walkers.Count();
    /// <summary>How many more of either kind may follow. Large beasts need Beast Master all the same.</summary>
    public int Places => Math.Max(0, (Bond?.Power.Length ?? 0) - Companions - Begun(Walks));
    /// <summary>One that was begun at a station keeps its place.</summary>
    private int Begun(string kind) => life.Begun.Keys.Count(id => id.StartsWith(kind, StringComparison.Ordinal));
    public bool HasMount => Beasts.Mount is not null || Steed is not null || Begun(Rides) > 0;
    /// <summary>The golem to ride on.</summary>
    public Golem? Steed => record.All.Find(g => g.Mount && !g.Dark);
    private bool Room(bool mount) => mount ? !HasMount : Places > 0;

    // ---- building ----------------------------------------------------------------------------

    private string? Craft => Rules.Skills.LastOrDefault(id => life.Skills.ContainsKey(id) && growth.Works(id));

    /// <summary>The work of one golem, as any other piece that depends on the hand that makes it: <see cref="Crafting.Chances"/> says how it can turn out. It is one craft event. Null for what no body is made of.</summary>
    public Recipe? Work(string material, bool mount = false) => _c.Materials.TryGetValue(material, out var m) && Rules.Bodies.ContainsKey(m.Kind) ? Of(_c, m, mount) : null;
    private static Recipe Of(ContentSet c, MaterialDef m, bool mount) => new()
    {
        Id = $"{(mount ? Rides : Walks)}{m.Id}", Craft = c.Golems.Skills[0], OnlyWithSkill = true, Station = Crafting.For(m.Kind).Station, Makes = mount ? "golem_mount" : "golem", Minutes = c.Golems.Minutes, Luck = true, Grade = m.Grade, Takes = [(m.Id, c.Golems.Units), (c.Golems.Crystal, 1)],
    };
    /// <summary>Every golem that can be built, for the stations.</summary>
    internal static IEnumerable<Recipe> Recipes(ContentSet c) => c.Materials.Values.Where(m => Crafting.IsMaterial(m) && c.Golems.Bodies.ContainsKey(m.Kind)).SelectMany(m => c.Golems.MountOf.Contains(m.Kind) ? [Of(c, m, false), Of(c, m, true)] : new[] { Of(c, m, false) });
    public static bool Makes(Recipe r) => r.Makes is "golem" or "golem_mount";
    /// <summary>Whether a place is free for what this recipe makes.</summary>
    public bool RoomFor(Recipe r) => Room(r.Makes == "golem_mount");

    public GolemUse CanBuild(string material, bool mount = false)
    {
        if (Craft is null) return GolemUse.NeedsSkill;
        if (Work(material, mount) is not { } work || mount && !Rules.MountOf.Contains(_c.Materials[material].Kind)) return GolemUse.WrongMaterial;
        if (!Room(mount)) return GolemUse.NoRoom;
        return Crafting.TooHard(life, work) ? GolemUse.TooHard : work.Takes.All(t => Has(t.Id, t.Count)) ? GolemUse.Ready : GolemUse.Lacking;
    }

    /// <summary>The work is done. It is null if it was ruined, which leaves the usual part of the material and never the crystal.</summary>
    public (GolemUse Use, Golem? Made) Build(string material, bool mount, Random rng)
    {
        if (CanBuild(material, mount) is not GolemUse.Ready and var why) return (why, null);
        var work = Work(material, mount)!; foreach (var (id, count) in work.Takes) Spend(id, count);
        if (Crafting.Roll(life, work, rng) is not { } quality) { foreach (var (id, count) in Crafting.Scrap(_c, work)) Gain(id, count); return (GolemUse.Ready, null); }
        return (GolemUse.Ready, Stands(material, mount, quality));
    }
    /// <summary>A finished one stands up. The deed counts it.</summary>
    internal Golem Stands(string material, bool mount, string quality)
    {
        Advance(); var made = new Golem { Who = $"golem {++record.Built}", Material = material, Quality = quality, Mount = mount, Fuel = Rules.FuelDays * Day }; record.All.Add(made); return made;
    }

    /// <summary>Take it apart, outside a fight. It gives back what salvage does, never the crystal.</summary>
    public int TakeApart(Golem g, bool atPeace)
    {
        if (!atPeace || !record.All.Remove(g)) return 0; if (_along == g) _along = null;
        var s = _c.Config.Spec.Crafting; var back = life.Powers.Race.Salvages((int)Math.Floor(Rules.Units * s.SalvageByRace.GetValueOrDefault(life.Race.Id, s.Salvage) + 1e-9), Rules.Units); Gain(g.Material, back);
        return back;
    }

    // ---- looking after them ---------------------------------------------------------------------

    /// <summary>Call it now and then: fuel burns while the life is played, and the core of a broken one goes dark.</summary>
    public void Advance()
    {
        var passed = Math.Max(0, life.PlayMinutes - record.BurnedTo); record.BurnedTo = life.PlayMinutes;
        foreach (var g in record.All)
        {
            if (g.BrokeAt is null) g.Fuel = Math.Max(0, g.Fuel - passed);
            else if (life.PlayMinutes - g.BrokeAt >= Rules.DarkAfterMinutes) g.Dark = true;
        }
    }

    /// <summary>Give it fuel for a day. It takes no more while it still has a whole day's.</summary>
    public GolemUse Refuel(Golem g)
    {
        Advance(); if (g.BrokeAt is not null || g.Fuel >= Rules.FuelDays * Day - 1e-9) return GolemUse.NoNeed;
        if (!Has(Rules.Fuel, 1)) return GolemUse.Lacking;
        Spend(Rules.Fuel, 1); g.Fuel += Rules.FuelDays * Day; return GolemUse.Ready;
    }

    /// <summary>The kit that mends it: one of its material's grade. Null where there is none for that grade yet.</summary>
    public MaterialDef? Kit(Golem g) => _c.Materials.Values.FirstOrDefault(m => m.Kind == "kit" && m.Grade == _c.Materials[g.Material].Grade);

    /// <summary>Mend it with a kit, outside a fight. A broken one stands up again. Nothing else gives it health: no potion, and no rest.</summary>
    public GolemUse Mend(Golem g, bool atPeace)
    {
        Advance(); if (!atPeace) return GolemUse.NotNow; if (g.Dark || g.Health >= 1 - 1e-9) return GolemUse.NoNeed;
        if (Kit(g) is not { } kit || !Has(kit.Id, 1)) return GolemUse.Lacking;
        Spend(kit.Id, 1); g.Health = Math.Min(1, g.Health + Rules.KitHealth); g.BrokeAt = null; return GolemUse.Ready;
    }

    /// <summary>Whether a dark one would find a place.</summary>
    public bool Relights(Golem g) => g.Dark && Room(g.Mount);
    /// <summary>A new Crystal for a dark core. It stands up as after a kit, if there is room for it.</summary>
    public GolemUse Relight(Golem g, bool atPeace)
    {
        if (!atPeace) return GolemUse.NotNow; if (!g.Dark) return GolemUse.NoNeed; if (!Room(g.Mount)) return GolemUse.NoRoom;
        if (!Has(Rules.Crystal, 1)) return GolemUse.Lacking;
        Advance(); Spend(Rules.Crystal, 1); g.Dark = false; g.BrokeAt = null; g.Health = Rules.KitHealth; return GolemUse.Ready;
    }

    // ---- dungeons and fights ----------------------------------------------------------------------

    /// <summary>Into a dungeon or out of it. One companion comes along in all, so no golem does if a beast is the one.</summary>
    public void Within(bool dungeon, Golem? along = null, bool beastComes = false) { _inside = dungeon; _along = dungeon && !beastComes && along is { Mount: false } && record.All.Contains(along) ? along : null; }

    private bool Stands(Golem g) => g is { Dark: false, BrokeAt: null, Fuel: > 0 };
    public bool Fights(Golem g) => !g.Mount && Bond is not null && Stands(g) && record.All.Contains(g) && (!_inside || _along == g);
    /// <summary>It carries by the rules and at the speed of any other mount.</summary>
    public bool Carries(Golem g) => g.Mount && Stands(g) && record.All.Contains(g);

    /// <summary>What one blow of each companion is worth, beast or golem, and the share of its maker's health it has before its body and quality. A beast that came to a Beast Friend by itself fights as if its friend knew the first of these skills.</summary>
    public GolemShare Share
    {
        get
        {
            if ((Bond ?? (Beasts.Companions.Any(Pack.Bound) ? Rules.Bonds.Values.First() : null)) is not { } bond) return new(); if (_inside) return Rules.InDungeons;
            var at = Math.Clamp(Companions, 1, bond.Power.Length) - 1; return new() { Power = bond.Power[at], Health = bond.Health[at] };
        }
    }

    /// <summary>What a blow does, one every <see cref="TamingSpec.BiteSeconds"/>. A vow-keeper's only holds a foe's eye.</summary>
    public double Blow(Golem g, double armor, double levelFactor)
    {
        if (!Fights(g) || life.VowKeeper) return 0;
        var c = _c.Config.Spec.Combat; return Formulas.Damage(c, Share.Power, LifeEngine.Derive(life).AttackScalar, Formulas.Mitigation(c, armor, levelFactor));
    }

    private GolemBody Body(Golem g) => Rules.Bodies[_c.Materials[g.Material].Kind];
    /// <summary>One to ride on has its maker's health.</summary>
    public double MaxHp(Golem g) => LifeEngine.Derive(life).MaxHp * (g.Mount ? 1 : Share.Health) * Body(g).Health * _c.Config.Spec.Items.Quality[g.Quality];
    /// <summary>How fast it walks, against any other companion. One to ride on is as fast as any mount.</summary>
    public double Speed(Golem g) => g.Mount ? 1 : Body(g).Speed;
    /// <summary>Whom a creature's blow hits: it hurts as it would hurt the maker, whose armor counts, and what the body adds.</summary>
    public Stats Defends(Golem g) { var s = LifeEngine.Derive(life); return s with { Armor = s.Armor + Body(g).Armor * s.AttackScalar }; }
    public bool Suffers(string status) => !Rules.Immune.Contains(status);

    /// <summary>It takes damage, and breaks at zero.</summary>
    public void Hurt(Golem g, double damage)
    {
        if (g.BrokeAt is not null || g.Dark || MaxHp(g) <= 0) return;
        g.Health = Math.Max(0, g.Health - damage / MaxHp(g)); if (g.Health <= 0) g.BrokeAt = life.PlayMinutes;
    }

    // ---- goods ------------------------------------------------------------------------------------------

    private bool Has(string id, int count) => life.Belongings?.Goods.GetValueOrDefault(id) >= count;
    private void Spend(string id, int count) { var goods = life.Belongings!.Goods; if ((goods[id] -= count) <= 0) goods.Remove(id); }
    private void Gain(string id, int count) { if (life.Belongings is { } own && count > 0) own.Goods[id] = own.Goods.GetValueOrDefault(id) + count; }

    internal static void Check(ContentSet c, List<string> errs)
    {
        var s = c.Golems; var spec = c.Config.Spec;
        foreach (var id in s.Skills.Concat(s.Bonds.Keys).Where(id => !c.Growth.ById.ContainsKey(id) && !c.Skills.ContainsKey(id))) errs.Add($"golems: unknown skill '{id}'");
        foreach (var id in s.Skills.Where(id => !s.Bonds.ContainsKey(id))) errs.Add($"golems: '{id}' gives no places");
        foreach (var (id, b) in s.Bonds) if (b.Power.Length == 0 || b.Power.Length != b.Health.Length) errs.Add($"golems: '{id}' needs power and health for every number of companions");
        foreach (var (id, b) in spec.Taming.Bonds)
            if (!s.Bonds.TryGetValue(id, out var own) || own.Power.Length != b.Companions || own.Power[0] != b.Power || own.Power[^1] != b.PowerAsPair || own.Health.Where((h, i) => Math.Abs(h - b.Health / (i + 1)) > 1e-9).Any()) errs.Add($"golems: '{id}' differs from spec.taming.bonds");
        foreach (var kind in s.Bodies.Keys.Concat(s.MountOf).Where(k => !c.Materials.Values.Any(m => m.Kind == k && Crafting.IsMaterial(m)))) errs.Add($"golems: no material of the kind '{kind}'");
        foreach (var id in new[] { s.Crystal, s.Fuel }.Where(id => !c.Materials.TryGetValue(id, out var m) || m.Kind != "crystal")) errs.Add($"golems: '{id}' is no crystal");
        foreach (var id in s.Immune.Where(id => !spec.Status.Effects.ContainsKey(id))) errs.Add($"golems: unknown status '{id}'");
        if (s.Units < 1 || s.Minutes <= 0 || s.FuelDays <= 0 || s.KitHealth <= 0) errs.Add("golems: a body needs units, minutes, fuel and something that mends it");
    }
}
