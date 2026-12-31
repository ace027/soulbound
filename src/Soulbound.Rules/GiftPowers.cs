namespace Soulbound.Rules;

// Birthrights tab: the later birthrights, each with its stronger form. LiveBirthright.cs has the first ones, and LiveGiftsMore.cs puts these into the played game, part by part. The simulator doesn't use them.

/// <summary>What is repeated of a technique, and what it is worth against the first time.</summary>
public sealed record GiftRepeat(TechniquePlan Plan, double Share);

/// <summary>
/// What one life's birthright does. It changes nothing but the <see cref="GiftRecord"/>: health, Will and motes are the caller's.
/// It counts within the limits of the general skills. Where a skill does the same, the better one counts and they don't add up, unless a method says so.
/// </summary>
/// <param name="gift">Its way to the stronger form. The caller still tells it what the birthright did.</param>
public sealed partial class GiftPowers(LifeState life, GiftAwakening gift, GeneralPowers skills)
{
    private readonly ContentSet _c = life.Content;
    private double _handsUntil = double.NegativeInfinity, _handsReadyAt = double.NegativeInfinity; private bool _whole, _wholeUsed;
    private readonly HashSet<string> _pressed = [];

    private bool Is(string birthright) => life.Birthright?.Id == birthright && !Rests;
    /// <summary>Its birthright sleeps, because it is among others and the shared world doesn't know this one yet.</summary>
    public bool Rests => life.AmongOthers && life.Birthright is { } b && _c.Birthrights[b.Id].AloneOnly;
    private bool Woke(string birthright) => gift.Record.Awakened && Is(birthright);
    private BirthrightDef Mine => _c.Birthrights[life.Birthright!.Id];
    private double V(string name) => Mine.Values[name];
    private double Strong(string name) => Mine.AwakenedValues[name];

    /// <summary>A new fight: what works once in a fight works again.</summary>
    public void BeginFight() { _wholeUsed = false; _pressed.Clear(); }

    // ---- what it can do only so often in a day ---------------------------------------------------------------

    private int PerDay => life.Birthright is null ? 0 : (int)(gift.Record.Awakened ? Mine.AwakenedValues : Mine.Values).GetValueOrDefault("perDay");
    /// <summary>How often it can still do today what it can do only so often in an in-game day of this life's own play.</summary>
    public int UsesLeft => Math.Max(0, PerDay - (gift.Record.UsedOn == gift.Today ? gift.Record.Uses : 0));
    private bool Uses() { if (UsesLeft <= 0) return false; var r = gift.Record; if (r.UsedOn != gift.Today) (r.UsedOn, r.Uses) = (gift.Today, 0); r.Uses++; return true; }

    // ---- fights ----------------------------------------------------------------------------------------------

    /// <summary>
    /// The critical chance of a blow, as <see cref="GeneralPowers.CritChance"/>. With Steady Hands a ranged weapon has a part of what Steady Aim gives, moving or not, and with Steady Aim all of it without standing still.
    /// </summary>
    public double CritChance(double anyone, bool ranged, bool first = false, double still = 0, bool weakSpot = false)
    {
        if (!ranged || !Is("steady_hands")) return skills.CritChance(anyone, ranged, first, still, weakSpot);
        return Math.Max(skills.CritChance(anyone, true, first, double.PositiveInfinity, weakSpot), Math.Min(_c.GeneralSkills.Caps.CriticalChance, skills.CritChance(anyone, true, first, 0, weakSpot) + V("moving")));
    }
    /// <summary>Steady Hands, awakened: whether a shot goes through armor.</summary>
    /// <param name="still">Seconds that its bearer has stood still.</param>
    /// <param name="firstSince">It is the first shot since then.</param>
    public bool ShotIgnoresArmor(double still, bool firstSince) => Woke("steady_hands") && firstSince && still >= Strong("afterSeconds");

    /// <summary>Whether something staggers it, as <see cref="GeneralPowers.Staggered"/>. Unbroken stands firm while its Will is above half. A parry and a broken guard always stagger.</summary>
    public bool Staggered(double willShare, bool onGround, bool parried = false, bool guardBroken = false) =>
        skills.Staggered(onGround, parried, guardBroken) && (parried || guardBroken || !Is("unbroken") || willShare <= V("willAbove"));
    /// <summary>The pressure of a foe reaches it. Unbroken, awakened, doesn't hesitate, and turns it into Will, once a fight for each foe.</summary>
    /// <param name="foe">Names that one foe, not its kind.</param>
    public (Pressed Does, double Will) Feels(Pressed pressure, string foe) =>
        pressure == Pressed.Nothing || !Woke("unbroken") ? (pressure, 0) : (pressure == Pressed.Hesitates ? Pressed.Nothing : pressure, _pressed.Add(foe) ? Strong("will") : 0);

    /// <summary>Hundred Hands is used. Returns for how many seconds techniques repeat, or 0 if it can't. Awakened, the first use in each fight repeats them whole.</summary>
    public double ManyHands(double now)
    {
        if (!Is("hundred_hands") || now < _handsReadyAt) return 0;
        _whole = gift.Record.Awakened && !_wholeUsed; _wholeUsed |= _whole; _handsUntil = now + V("seconds"); _handsReadyAt = now + V("waitSeconds"); return V("seconds");
    }
    /// <summary>For how many seconds techniques still repeat.</summary>
    public double HandsLeft(double now) => Math.Max(0, _handsUntil - now);
    /// <summary>The life got to know its soul in the middle of a fight, and what was at work stays at work.</summary>
    internal void GoesOnFrom(GiftPowers before) { (_handsUntil, _handsReadyAt, _whole, _wholeUsed) = (before._handsUntil, before._handsReadyAt, before._whole, before._wholeUsed); _pressed.UnionWith(before._pressed); (_struckBy, _struckUntil) = (before._struckBy, before._struckUntil); _drawn.AddRange(before._drawn); }
    internal void Keep(Keeper k) { _handsUntil = k.It(_handsUntil); _handsReadyAt = k.It(_handsReadyAt); _whole = k.It(_whole); _wholeUsed = k.It(_wholeUsed); k.All(_pressed); }
    /// <summary>What part of itself a technique repeats now, at once and on the same target. For one of the ten that stand in code; <see cref="Repeats"/> has the others.</summary>
    public double RepeatShare(double now) => now >= _handsUntil ? 0 : _whole ? Strong("share") : V("share");
    /// <summary>
    /// What a technique does once more, or null. The repeat costs nothing and gives no Drive, no mastery and no affinity. It staggers nobody, sets nothing off and is never repeated itself, and a spell that the technique carried isn't cast again.
    /// </summary>
    public GiftRepeat? Repeats(TechniquePlan plan, double now)
    {
        var share = RepeatShare(now); if (share <= 0 || plan.Power <= 0 || plan.WillPerSecond > 0) return null;   // a stance has no end that could come again
        return new(plan with { Will = 0, Power = plan.Power * share, PerHit = plan.PerHit * share, Bleeds = plan.Bleeds * share, Staggers = false, BreaksGuard = false, CutsSpells = false, Wards = 0, Sooner = 0, SteadySeconds = 0 }, share);
    }

    // ---- body ------------------------------------------------------------------------------------------------

    /// <summary>What a bleed or a poison takes from it each second. Thick Blood makes that less and leaves the time as it is, so a skill such as Clotting that shortens the time still helps. Awakened, no bleed takes its last point of health.</summary>
    public double Suffers(string status, double damage, double health)
    {
        if (!Is("thick_blood") || status is not ("bleed" or "poison")) return damage; damage *= 1 - V("less");
        return status == "bleed" && gift.Record.Awakened ? Math.Min(damage, Math.Max(0, health - Strong("healthLeft"))) : damage;
    }

    /// <summary>Iron Gut: whether it can eat this raw. A meal like any other then, but not in a fight and not for those who never eat.</summary>
    public bool EatsRaw(MaterialDef food) => Is("iron_gut") && food is { Grade: "food", Kind: "meat" } && !_c.Config.Spec.Food.NeverHungry.Contains(life.Race.Category);
    /// <summary>It eats raw meat, which helps like a plain dish of it. Awakened, it also resists for a while what the monster hurts with. Only the last one counts. The caller takes the meat away.</summary>
    /// <returns>What kind of damage it resists now, or null.</returns>
    public string? Eats(MaterialDef meat)
    {
        if (!EatsRaw(meat)) return null; var food = _c.Config.Spec.Food; Food.Eat(life, food.Helps[meat.Kind], food.Share);
        if (!gift.Record.Awakened || _c.Creatures.Values.FirstOrDefault(x => (x.Meat ?? x.PlayedMeat) == meat.Id) is not { } from) return null;
        gift.Record.SkinUntil = life.PlayMinutes + Strong("minutes"); return gift.Record.Skin = Birthrights.DamageType(from);
    }
    /// <summary>The share of this kind of damage that it resists because of what it ate.</summary>
    public double Resists(string type) => Woke("iron_gut") && gift.Record.Skin == type && life.PlayMinutes < gift.Record.SkinUntil ? Strong("resist") : 0;

    // ---- fate ------------------------------------------------------------------------------------------------

    /// <summary>How long a status effect lasts on it, against its full time, as <see cref="GeneralPowers.Lasts"/>. Slow Hourglass makes every bad one shorter, control included, but where a skill makes it shorter still, the skill counts.</summary>
    public double Lasts(string status, IReadOnlyCollection<string> tags, string? tier = null) { var skill = skills.Lasts(status, tags, tier); return Is("slow_hourglass") ? Math.Min(skill, 1 - V("bad")) : skill; }
    /// <summary>How many seconds something good lasts on it, whoever gave it. Nothing that is counted in minutes or days, such as a meal.</summary>
    /// <param name="given">The seconds that its giver makes of it (<see cref="Gives"/>), if it isn't its own.</param>
    public double Keeps(double seconds, double given = 0) => Math.Max(given, seconds * (Is("slow_hourglass") ? 1 + V("good") : 1));
    /// <summary>How many seconds something good lasts that it gives to somebody else. Who receives it has a Slow Hourglass too, or not: it is never made longer twice.</summary>
    public double Gives(double seconds) => seconds * (Woke("slow_hourglass") ? 1 + Strong("given") : 1);

    /// <summary>Loaded Dice: what it can make sure that this creature leaves: "gear" that is Fine at most, or a material up to Rare. Never anything of a Calamity's. A Champion's gear stays luck.</summary>
    public IReadOnlyList<string> MayDrop(CreatureDef foe)
    {
        if (!Is("loaded_dice") || foe.Tier == "calamity") return []; var row = _c.Config.Spec.Items.Loot[foe.Tier]; var could = new List<string>();
        if (foe.Wears.Length > 0) { if (row.GearChance > 0 && UpToFine.Contains(row.GearQuality)) could.Add(WornGear); } else if (foe.Drops is { } material && row.MaterialChance > 0) could.Add(material);
        if (foe.Power == "magic" && row.CrystalChance > 0) could.Add(row.Crystal);
        return [.. could.Where(x => x == WornGear || UpToRare.Contains(_c.Materials[x].Grade))];
    }
    public const string WornGear = "gear";
    private static readonly string[] UpToFine = ["standard", "fine"];
    /// <summary>Loaded Dice: whether one of today's choices can still be a drop. Only one a day is, awakened too.</summary>
    public bool DropLeft => UsesLeft > 0 && gift.Record.StolenOn != gift.Today;
    private static readonly string[] UpToRare = ["common", "fine", "rare", "shard", "crystal"];

    /// <summary>Loaded Dice, before the roll: all that this creature leaves, the chosen thing among it. That takes the place of its own roll, so there is never a second one. Null if it can't. Never what another player carries.</summary>
    public Find? Drops(CreatureDef foe, string what, Random rng)
    {
        if (!DropLeft || !MayDrop(foe).Contains(what) || !Uses()) return null; gift.Record.StolenOn = gift.Today; var find = Loot.From(_c, foe, rng);
        if (what == WornGear) { if (find.Gear.Count == 0) find.Gear.Add(Loot.Worn(_c, foe.Wears, _c.Config.Spec.Items.Loot[foe.Tier].GearQuality, rng)); } else if (!find.Goods.ContainsKey(what)) find.Add(what, 1);
        return find;
    }
    /// <summary>One of its choices was used up somewhere else, on the server.</summary>
    internal void Rolled(bool drop) { if (Uses() && drop) gift.Record.StolenOn = gift.Today; }
    /// <summary>Loaded Dice: the next blow is critical, whoever it hits. It deals what a plain critical blow does, because nothing rolled it.</summary>
    public bool ChoosesCritical() => Is("loaded_dice") && Uses();
    /// <summary>Loaded Dice: this beast is tamed. Only one that its bearer could tame anyway, with luck.</summary>
    /// <param name="bar">What stands in the way (<see cref="Taming.ToTame"/>).</param>
    public bool ChoosesTame(CreatureDef beast, TamingBar bar) => Is("loaded_dice") && bar == TamingBar.None && _c.Config.Spec.Taming.Tiers[beast.Tier].Chance > 0 && Uses();
}
