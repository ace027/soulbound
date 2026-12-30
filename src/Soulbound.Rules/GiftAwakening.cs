namespace Soulbound.Rules;

// Birthrights tab, "Awakening": at the highest mastery, and after a deed that fits it, a birthright awakens into its stronger form. LiveGifts.cs connects it to the played game. The simulator doesn't use it.

/// <summary>What all birthrights share on their way to the stronger form.</summary>
public sealed class AwakeningRules
{
    /// <summary>Mastery for each in-game day of a life in which its birthright did something, beside what its uses give. Without it none could ever reach the highest level.</summary>
    public double PointsPerDay { get; set; }
    /// <summary>A foe counts for a deed from this many levels below one's own.</summary>
    public int LevelsBelow { get; set; }
    /// <summary>The lands with swamp, snow or thick brush.</summary>
    public string[] RoughLands { get; set; } = [];
}

/// <summary>What awakens a birthright. It is always done with the birthright itself, in the life that holds it. The words are birthright.&lt;id&gt;.deed.</summary>
public sealed class GiftDeed
{
    public int Times { get; set; }
    /// <summary>What must be a different one each time: a "day" of this life, a "land", a "kind" or a "person".</summary>
    public string? Each { get; set; }
    /// <summary>What the world has of these. Where that is less than <see cref="Times"/>, all of it is enough: one of <see cref="GiftAwakening.Limits"/>.</summary>
    public string? Of { get; set; }
    /// <summary>It is done against a foe, who must not be far below one's own level.</summary>
    public bool Foe { get; set; }
    public Dictionary<string, double> Values { get; set; } = [];
}

/// <summary>How far a life has come with its birthright. Whoever connects this saves it with the life. The next life starts a new one, also with an echo of the same birthright.</summary>
public sealed class GiftRecord
{
    public bool Awakened { get; set; }
    /// <summary>What has been done of a deed that needs nothing different each time.</summary>
    public double Done { get; set; }
    /// <summary>The different days, lands, kinds or persons of the others.</summary>
    public HashSet<string> Different { get; } = [];
    /// <summary>Players this life has won against. Each counts once.</summary>
    public HashSet<string> Beaten { get; } = [];
    /// <summary>Grudgebearer: kinds of foes, or players, that beat this life or made it flee, and that it hasn't paid back.</summary>
    public HashSet<string> Grudges { get; } = [];
    /// <summary>The last in-game day of this life that gave mastery, from 0.</summary>
    public int Day { get; set; } = -1;
    /// <summary>Second Skin and Iron Gut: the kind of damage that stays resisted, and until which minute of play.</summary>
    public string? Skin { get; set; }
    public double SkinUntil { get; set; }
    /// <summary>What it can do only so often in a day: the last in-game day of this life on which it did, and how often.</summary>
    public int UsedOn { get; set; } = -1;
    public int Uses { get; set; }
    /// <summary>Fault Line: one aspect of each opposed pair that it weaves without a penalty. The first is rolled at birth.</summary>
    public List<string> Faults { get; } = [];
    /// <summary>Spell Thief: the spell it keeps, and the in-game day of this life on which it took it. Loaded Dice: the last day on which they chose a drop.</summary>
    public string? Stolen { get; set; }
    public int StolenOn { get; set; } = -1;
    /// <summary>Long Memory: the skill that the Chronicle told all about.</summary>
    public string? Told { get; set; }
    /// <summary>Treasure Nose: the dungeons whose chest has held more for this life.</summary>
    public HashSet<string> Chests { get; } = [];
    /// <summary>Crossroads: the last choice that can still be taken back, and whether one has been.</summary>
    public GiftChoice? Choice { get; set; }
    public bool TookBack { get; set; }
    /// <summary>Familiar Face: how often factions have met this life one step higher.</summary>
    public int Welcomed { get; set; }
    /// <summary>Living Workshop: what this life made and carries.</summary>
    public List<GiftPiece> Pieces { get; } = [];
    /// <summary>Stubborn Heart: items used since the last fall.</summary>
    public int UsedWhileDown { get; set; }
    /// <summary>Anchor Point: allies who have used this mark.</summary>
    public int AlliesBrought { get; set; }
    /// <summary>Beast Friend: the minute of play in which its companion comes back.</summary>
    public double CompanionBackAt { get; set; }
}

/// <summary>A fight that has just been won, as far as birthrights care. Leave out what the birthright of this life has nothing to do with.</summary>
/// <param name="FoeLevel">The highest among those who were beaten.</param>
/// <param name="HealthLeft">The share of health at the end.</param>
/// <param name="Player">Who was beaten, if it was another player.</param>
public readonly record struct GiftFight(int FoeLevel, double HealthLeft = 1, string? Player = null)
{
    /// <summary>Second Breath caught its bearer, or a blow glanced off a Lucky Break.</summary>
    public bool Stirred { get; init; }
    /// <summary>Read the Blade: the most blows parried in a row, each within the flash.</summary>
    public int InARow { get; init; }
    /// <summary>Momentum: the stacks still up at the end.</summary>
    public int Stacks { get; init; }
    /// <summary>Duelist's Call: the foe that was called out fell while the duel ran.</summary>
    public bool DuelWon { get; init; }
    /// <summary>Grudgebearer: the kind of the marked foe that was beaten, or the player.</summary>
    public string? Marked { get; init; }
    /// <summary>Anchor Point: the least share of health with which its bearer went back to the mark.</summary>
    public double? WentBackAt { get; init; }
    /// <summary>Rewind: the most health it gave back at once, as a share.</summary>
    public double GaveBack { get; init; }
}

/// <summary>
/// The way of one life's birthright to its stronger form, and what that form does. The caller tells what happened and asks <see cref="Awakens"/> afterwards. What the birthright does before that is in LiveBirthright.cs, and both forms of those that the game doesn't have yet are in GiftPowers.cs.
/// </summary>
public sealed class GiftAwakening(LifeState life, GiftRecord record)
{
    private readonly ContentSet _c = life.Content;
    private bool _swift; private int _stacks; private double _wavedAt = double.NegativeInfinity;
    public GiftRecord Record => record;
    private AwakeningRules Rules => _c.GiftRules;
    private BirthrightDef? Def => life.Birthright is { } b ? _c.Birthrights[b.Id] : null;
    private double DayMinutes => SoulQuests.DayMinutes(_c);
    /// <summary>The in-game day of this life, by its own play. The world's clock runs on while a player is away.</summary>
    internal int Today => (int)Math.Floor(life.PlayMinutes / DayMinutes + 1e-9);

    // ---- mastery by days --------------------------------------------------------------------------------

    /// <summary>The birthright did something. The first time in each in-game day of this life's own play gives mastery, beside what the use itself gives.</summary>
    public void Stirred() { if (Def is not { EveryDay: false } || Today <= record.Day) return; record.Day = Today; Gain(1); }

    /// <summary>Time has passed. A birthright that can't show itself every day, such as Borrowed Time, grows with every full day of the life.</summary>
    public void Pass() { if (Def is not { EveryDay: true } || Today - 1 <= record.Day) return; var days = Today - 1 - record.Day; record.Day = Today - 1; Gain(days); }

    private void Gain(int days) { var b = life.Birthright!; b.Points += days * Rules.PointsPerDay * life.DepthMultiplier; b.Level = Formulas.MasteryLevel(_c.Config.Spec.Mastery, b.Points); }

    // ---- the deed ---------------------------------------------------------------------------------------

    /// <summary>What a deed can be limited by, with how much of it a world has.</summary>
    public static readonly IReadOnlyDictionary<string, Func<ContentSet, WorldFacts, int>> Limits = new Dictionary<string, Func<ContentSet, WorldFacts, int>>
    {
        ["lands"] = (_, w) => w.Lands.Count,
        ["weatherLands"] = (c, w) => w.Lands.Count(l => c.Config.Spec.Hazards is var h && (h.Kinds[h.Regions[l].Sudden].Weather || h.Kinds[h.Regions[l].Creeping].Weather)),
        ["roughLands"] = (c, w) => w.Lands.Count(c.GiftRules.RoughLands.Contains),
        ["damageTypes"] = (c, w) => WorldDeeds.Creatures(c, w).Select(Birthrights.DamageType).Distinct().Count(),
        ["beasts"] = (c, w) => WorldDeeds.Creatures(c, w).Count(x => c.Config.Spec.Taming.Beasts.ContainsKey(x.Id)),
        ["meats"] = (c, w) => WorldDeeds.Creatures(c, w).Select(x => x.Meat ?? x.PlayedMeat).OfType<string>().Distinct().Count(),
        ["casters"] = (c, w) => WorldDeeds.Creatures(c, w).Count(x => x is { Power: "magic" or "astral", Behavior: "caster" or "controller", Tier: not "calamity" }),
        ["potions"] = Potions,
        ["factions"] = (c, w) => c.Lands.FactionsOf(w).Count(),
    };

    /// <summary>The potions whose plants all grow in this world. Crystals and shards lie in every dungeon.</summary>
    private static int Potions(ContentSet c, WorldFacts w)
    {
        var grows = Areas.All(c).Where(a => w.Has(a.Land.Id)).SelectMany(a => Areas.Growing(c, a)).Select(g => g.What.Id).ToHashSet();
        return c.RecipeDefs.Count(r => r.Craft == "alchemy" && r.Takes.Keys.All(m => grows.Contains(m) || c.Materials.GetValueOrDefault(m) is null or { Kind: "crystal" } or { Gather: null }));
    }

    /// <summary>How often the deed has to be done in this world. Never less than once.</summary>
    public static int Needs(ContentSet c, WorldFacts? world, GiftDeed deed) => deed.Of is { } of && world is not null ? Math.Clamp(Limits[of](c, world), 1, deed.Times) : deed.Times;
    public int Needed => Def is { } def ? Needs(_c, life.World is { } w ? _c.Lands.Facts(w.Seed) : null, def.Deed) : 0;
    public double Done => Def?.Deed.Each is null ? record.Done : record.Different.Count;
    public bool DeedDone => Def is not null && Done >= Needed;

    private bool Worthy(int foeLevel) => foeLevel >= life.LifeLevel - Rules.LevelsBelow;

    /// <summary>The deed of this life's birthright was done once more. Won fights go to <see cref="FightWon"/> instead.</summary>
    /// <param name="which">The land, the kind or the person, where the deed asks for different ones.</param>
    /// <param name="foeLevel">Where the deed is done against a foe.</param>
    /// <param name="much">For a deed that is measured, such as meters.</param>
    /// <returns>Whether it counted.</returns>
    public bool Did(string? which = null, int? foeLevel = null, double much = 1)
    {
        if (Def is not { Deed: var deed } def || InFights.Contains(def.Id) || record.Awakened || deed.Foe && !(foeLevel is { } level && Worthy(level))) return false;
        return Count(deed, which, much);
    }

    private bool Count(GiftDeed deed, string? which, double much)
    {
        if (deed.Each is null) { record.Done += much; return true; }
        return (deed.Each == "day" ? $"{Today}" : which) is { } one && record.Different.Add(one);
    }

    /// <summary>A foe, or another player, beat this life or made it flee. Grudgebearer remembers.</summary>
    public void Lost(string foe) { if (Def?.Id == "grudgebearer") record.Grudges.Add(foe); }

    /// <summary>A fight was won. Whoever of the other players was beaten counts once in this life, so that two friends can't do the deed between them.</summary>
    /// <returns>Whether it counted.</returns>
    public bool FightWon(GiftFight f)
    {
        if (Def is not { } def || record.Awakened || !Worthy(f.FoeLevel) || f.Player is { } player && record.Beaten.Contains(player)) return false; var v = def.Deed.Values;
        var fits = def.Id switch
        {
            "second_wind" or "lucky_break" => f.Stirred, "read_the_blade" => f.InARow >= v["inARow"], "grudgebearer" => f.Marked is { } marked && record.Grudges.Remove(marked), "momentum" => f.Stacks >= def.Values["maxStacks"],
            "duelists_call" => f.DuelWon, "borrowed_time" => f.HealthLeft < v["healthBelow"], "anchor_point" => f.WentBackAt < v["healthBelow"], "rewind" => f.GaveBack >= v["gaveBack"], _ => false,
        };
        if (!fits || !Count(def.Deed, null, 1)) return false;
        if (f.Player is { } beaten) record.Beaten.Add(beaten); return true;
    }

    /// <summary>
    /// Whether the birthright awakens at this moment: true once in a life, as soon as both the mastery and the deed are there, in whatever order. It happens by itself. Ask after everything that could bring it about, also after a use that gave mastery.
    /// </summary>
    public bool Awakens()
    {
        if (record.Awakened || life.Birthright is not { } b || b.Level <= _c.Config.Spec.Mastery.CumulativePointsForLevel2To10.Length || !DeedDone) return false;
        return record.Awakened = true;
    }

    /// <summary>What isn't written down with the life, because it is over in a moment.</summary>
    internal void Keep(Keeper k) { _swift = k.It(_swift); _stacks = k.It(_stacks); _wavedAt = k.It(_wavedAt); }

    // ---- the highest place of a land -----------------------------------------------------------------------

    /// <summary>The highest spot of a land that a road, a trail or one of its places leads to. Peaks that nobody can climb don't count. This looks at every path of the world, so ask once for each land.</summary>
    public static double Highest(WorldGround ground, string land) =>
        ground.Ways.SelectMany(w => w.Line).Select(p => (p.X, p.Z)).Concat(ground.Places.Where(p => p.Land == land && ground.Ways.Any(w => w.From == p.Id || w.To == p.Id)).Select(p => (p.X, p.Z))).Where(p => ground.LandAt(p.X, p.Z) == land && ground.Standable(p.X, p.Z)).Max(p => ground.Height(p.X, p.Z));

    /// <summary>Featherstep: whether someone at this height stands on the highest place of a land. Whoever found a way higher up does so too.</summary>
    public bool OnTop(double height, double highest) => Def is { Id: "featherstep" } def && height >= highest - def.Deed.Values["withinMeters"];

    // ---- the stronger forms ----------------------------------------------------------------------------------

    private bool Is(string birthright) => record.Awakened && life.Birthright?.Id == birthright;
    private double V(string name) => Def!.AwakenedValues[name];

    /// <summary>Second Breath: how often it catches its bearer in one fight. Awakened, it also ends a stagger.</summary>
    public int BreathsPerFight => Is("second_wind") ? (int)V("perFight") : 1;
    public bool BreathEndsStagger => Is("second_wind");

    /// <summary>Read the Blade: for how long an attacker hesitates whose blow was parried inside the flash. Champions and Calamities don't.</summary>
    public double HoldsBackSeconds(CreatureDef attacker) => Is("read_the_blade") && attacker.Tier is not ("champion" or "calamity") ? V("holdsBackSeconds") : 0;

    /// <summary>Grudgebearer: whether its bearer knows in which direction the marked foe is. Never how far, and never beyond the land.</summary>
    public bool Tracks(string foeLand, string land) => Is("grudgebearer") && foeLand == land;

    /// <summary>Momentum: tell it the stacks after every change. All five give the next technique Swift for free, once until they have fallen and are up again.</summary>
    public void Stacks(int stacks) { if (Is("momentum") && stacks >= Def!.Values["maxStacks"] && _stacks < Def.Values["maxStacks"]) _swift = true; _stacks = stacks; }
    /// <summary>A technique begins. Whether it gains Swift for free, which uses that up.</summary>
    public bool FreeSwift() { var had = _swift; _swift = false; return had; }

    /// <summary>Duelist's Call: whether a won duel restores its bearer fully. Only a foe of at least one's own level does, and never another player.</summary>
    public bool DuelRestores(int foeLevel, bool player) => Is("duelists_call") && !player && foeLevel >= life.LifeLevel;

    /// <summary>Cat's Fall: the Crush wave of a landing, or nothing. <paramref name="now"/> is in seconds.</summary>
    public (double Power, double Meters)? Wave(double fallen, double now)
    {
        if (!Is("cats_fall") || fallen < V("fromMeters") || now < _wavedAt + V("everySeconds")) return null;
        _wavedAt = now; return (V("power"), V("withinMeters"));
    }

    public bool BreathesWater => Is("deep_lungs");

    /// <summary>Weatherborn: the share of health that harsh weather heals in this time. Never in a fight.</summary>
    public double WeatherHeals(double seconds, bool harsh, bool inFight) => Is("weatherborn") && harsh && !inFight ? V("heal") * seconds / V("everySeconds") : 0;

    /// <summary>Second Skin: its bearer has grown hard against a kind of damage. Awakened, that lasts a day of play, for one kind at a time, the last one.</summary>
    public void GrowsHard(string type) { if (!Is("second_skin")) return; record.Skin = type; record.SkinUntil = life.PlayMinutes + V("days") * DayMinutes; }
    /// <summary>What it still resists outside of the fight in which it grew hard.</summary>
    public double Resists(string type) => Is("second_skin") && record.Skin == type && life.PlayMinutes < record.SkinUntil ? Def!.Values["resist"] : 0;

    /// <summary>Stubborn Heart: how fast a fallen life can crawl, in meters a second.</summary>
    public double CrawlSpeed => Is("stubborn_heart") ? V("crawl") : 0;
    /// <summary>It fell: it can use an item again.</summary>
    public void Fell() => record.UsedWhileDown = 0;
    /// <summary>A fallen life uses an item. Never one that revives, or this would be a second life.</summary>
    public bool UsesWhileDown(string item) { if (!Is("stubborn_heart") || record.UsedWhileDown >= V("items") || _c.Materials.GetValueOrDefault(item)?.Use is not { Revives: 0 }) return false; record.UsedWhileDown++; return true; }

    /// <summary>Borrowed Time: the foe that should have ended this life has fallen within the minute. The life goes on with part of its health, Drift-touched. This is the one death save of the fight. Returns whether it does.</summary>
    public bool LivesOn()
    {
        if (!Is("borrowed_time")) return false;
        LifeEngine.Revive(life); life.Hp = LifeEngine.Derive(life).MaxHp * V("health"); return true;
    }

    /// <summary>Keen Nose: whether its bearer smells that this foe is hurt.</summary>
    public bool SmellsFear(double healthShare, double meters) => Is("keen_nose") && healthShare < V("healthBelow") && meters <= V("withinMeters");

    /// <summary>Fleetfoot: how long it can run along a wall.</summary>
    public double WallSeconds => Is("fleetfoot") ? V("wallSeconds") : 0;

    /// <summary>Wayfinder: what a journey costs, how long it takes to begin, and whether it can start from a shrine that no leyline touches. Not in a fight, not with a bounty and not at Dusk, like everybody else.</summary>
    public double LeyPrice(double usual) => Is("wayfinder") ? V("motes") : usual;
    public double LeySeconds(double usual) => Is("wayfinder") ? V("seconds") : usual;
    public bool FromAnyShrine => Is("wayfinder");

    /// <summary>Featherstep: how fast it glides down, in meters a second, while it goes forward at running speed. Null without a glide.</summary>
    public double? GlideFalls => Is("featherstep") ? V("fall") : null;

    /// <summary>Anchor Point: how long the mark lasts. A new mark can bring one ally back, who has to agree.</summary>
    public double MarkSeconds => Is("anchor_point") ? V("seconds") : _c.Birthrights["anchor_point"].Values["seconds"];
    public void Marks() => record.AlliesBrought = 0;
    public bool BringsAlly(bool agrees) { if (!Is("anchor_point") || !agrees || record.AlliesBrought >= V("allies")) return false; record.AlliesBrought++; return true; }

    /// <summary>Blink: how many charges it holds. Each takes the usual time to come back.</summary>
    public int BlinkCharges => Is("blink") ? (int)V("charges") : 1;

    /// <summary>Swap: whether it can trade places with an ally, who has agreed to that beforehand.</summary>
    public bool SwapsWithAlly(bool agreed) => Is("swap") && agreed;

    /// <summary>Lucky Break: how often a blow glances off, and the Will that gives.</summary>
    public double GlanceChance => Is("lucky_break") ? V("chance") : _c.Birthrights["lucky_break"].Values["chance"];
    public double GlanceWill => Is("lucky_break") ? V("will") : 0;

    /// <summary>Rewind: whether motes and Will go back as well.</summary>
    public bool RewindsAll => Is("rewind");

    /// <summary>
    /// Beast Friend: the beast of this land that joins for the rest of the life, or none. A Common one, or a Lesser one where no Common beast lives. In a land without either it waits for the next one. It takes the place of a companion, so not beside a full number of them, and not on the day after it fell.
    /// </summary>
    /// <param name="room">Whether the life has room for another companion. Without any taming skill it has room for this one.</param>
    public CreatureDef? Joins(string land, bool room)
    {
        if (!Is("beast_friend") || !room || life.PlayMinutes < record.CompanionBackAt || _c.Areas[land] is not { } living) return null;
        return living.Creatures.Append(living.Lonely).Distinct().Select(id => _c.Creatures[id]).Where(x => _c.Config.Spec.Taming.Beasts.ContainsKey(x.Id) && x.Tier is "common" or "lesser").OrderBy(x => x.Tier == "common" ? 0 : 1).FirstOrDefault();
    }
    public void CompanionFell() => record.CompanionBackAt = life.PlayMinutes + V("backAfterDays") * DayMinutes;

    // ---- the data ---------------------------------------------------------------------------------------

    /// <summary>The birthrights whose deed is won in a fight, so <see cref="FightWon"/> knows them.</summary>
    private static readonly string[] InFights = ["second_wind", "read_the_blade", "grudgebearer", "momentum", "duelists_call", "borrowed_time", "anchor_point", "lucky_break", "rewind"];

    internal static void Check(ContentSet c, List<string> errs)
    {
        var r = c.GiftRules; if (r.PointsPerDay <= 0 || r.LevelsBelow < 0 || r.RoughLands.Length == 0) errs.Add("birthrights: a number for awakening is out of range"); foreach (var l in r.RoughLands) if (!c.Lands.Lands.Exists(x => x.Id == l)) errs.Add($"birthrights: unknown land '{l}'");
        foreach (var b in c.Birthrights.Values)
        {
            void Bad(string what) => errs.Add($"birthright {b.Id}: {what}"); var d = b.Deed;
            if (!c.Strings.ContainsKey($"birthright.{b.Id}.deed")) Bad("no deed in strings.en.json"); if (d.Times < 1) Bad("nothing awakens it");
            if (d.Each is not (null or "day" or "land" or "kind" or "person")) Bad($"nobody can tell a different '{d.Each}'"); if (d.Of is { } of && (!Limits.ContainsKey(of) || d.Each is not ("land" or "kind"))) Bad($"a world doesn't limit it by '{of}'"); if (d.Each == "land" && d.Of is null) Bad("a world may not have so many lands");
            if (b is { Waits: not null, Playable: true }) Bad("it waits, so it can't be dealt"); if (b.Waits is not null && b.Values.Count + b.AwakenedValues.Count > 0) Bad("it waits, but has numbers");
            foreach (var body in b.NothingFor) if (!c.Races.Values.Any(x => x.Category == body || x.Id == body)) Bad($"no body is a '{body}'");
            if (d.Foe && InFights.Contains(b.Id)) Bad("a won fight looks at the level of the foe already");
        }
    }
}
