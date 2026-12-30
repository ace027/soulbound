namespace Soulbound.Rules;

// Skill Catalog, the general skills that the game doesn't have yet. Every number is in general-skills.json. Nothing in the played game or the simulator uses this yet.

public sealed class GeneralSkillSet
{
    public int SchemaVersion { get; set; }
    /// <summary>What no bonuses together can pass (Skill Interactions, hard caps). That of armor stands with the rules of a fight.</summary>
    public GeneralCaps Caps { get; set; } = new();
    /// <summary>Which tab of the Skills page a skill stands on, where its kind doesn't say so.</summary>
    public SkillTabs Groups { get; set; } = new();
    public List<GeneralSkillDef> Skills { get; set; } = [];

    private Dictionary<string, GeneralSkillDef>? _byId;
    public IReadOnlyDictionary<string, GeneralSkillDef> ById => _byId ??= Skills.ToDictionary(s => s.Id);
}

/// <summary>
/// One skill of the catalog. It is made of the same blocks as a race skill, and of the few below that no race has.
/// <see cref="RaceSkillDef.Kind"/> is its category, and <see cref="RaceSkillDef.Tags"/> are those of its hit. The catalog's own are <see cref="CatalogTags"/>.
/// </summary>
public sealed partial class GeneralSkillDef : RaceSkillDef
{
    public string Tier { get; set; } = "";
    public string[] CatalogTags { get; set; } = [];
    /// <summary>What earns it, as far as the game can count it.</summary>
    public List<Clause>? Unlock { get; set; }
    /// <summary>What earns it, for a deed that nothing counts yet. Until something does, nobody can earn the skill.</summary>
    public string? Deed { get; set; }

    // ---- using it ----------------------------------------------------------------------------------------------
    /// <summary>What it is as a technique. Then its price and its hits follow the rules of those.</summary>
    public WillTechnique? Technique { get; set; }
    /// <summary>What it is as a spell. Then its price, its power and how well it holds follow from its motes. <see cref="RaceSkillDef.Meters"/> is how far it goes.</summary>
    public Weave? Weave { get; set; }
    /// <summary>Its price in motes, for magic without a weave: it moves its bearer and has no power.</summary>
    public double Costs { get; set; }
    /// <summary>A spell reaches everyone this near to where it lands, as <see cref="AreaReach"/> says. With no distance of its own, that is its caster.</summary>
    public double AreaMeters { get; set; }
    /// <summary>It goes on through its first foe, and whoever stands behind takes the share of an area.</summary>
    public bool Through { get; set; }
    /// <summary>It lies where its caster runs. Whoever steps into it suffers it once.</summary>
    public GeneralTrail? Trail { get; set; }
    public GeneralDash? Dash { get; set; }
    /// <summary>From one dim spot to another that its bearer sees, so never through a wall. It has the limits of <see cref="RacePhases"/>, and the blow after it is no strike from hiding.</summary>
    public GeneralStep? Steps { get; set; }
    /// <summary>It reaches all around its bearer, whatever its form says.</summary>
    public bool Around { get; set; }
    /// <summary>How many hits its power lands in. Only the first builds Will or sets something off.</summary>
    public int Hits { get; set; } = 1;
    /// <summary>What has to be in hand: "shield" or "ranged".</summary>
    public string? Holding { get; set; }
    /// <summary>It throws a thing out of the bag. The thing lies where it lands. Food and potions break, and do nothing else.</summary>
    public bool Throws { get; set; }
    /// <summary>Out of hiding it ends a weak foe at once (Numbers tab, Stealth, "Weak foe").</summary>
    public GeneralEnds? Ends { get; set; }
    /// <summary>A parry in time sends the whole blow back, up to what a hit with this one's power would do.</summary>
    public bool Returns { get; set; }
    /// <summary>Foes that hear it suffer this, and deal less for as long as its friends deal more.</summary>
    public RaceClang? Frightens { get; set; }
    public double FoesDealLess { get; set; }
    /// <summary>The share of every blow that its stance takes off, where that is more than what its intents do.</summary>
    public double Wards { get; set; }
    /// <summary>It can't move while this lasts.</summary>
    public bool Immovable { get; set; }

    // ---- always there --------------------------------------------------------------------------------------------
    /// <summary>The first ranged blow of a fight is critical.</summary>
    public bool FirstShotCrits { get; set; }
    /// <summary>Ranged blows have this much more critical chance after standing still for a while.</summary>
    public GeneralAim? Aims { get; set; }
    /// <summary>Two one-handed weapons lose nothing.</summary>
    public bool BothHands { get; set; }
    /// <summary>What it takes of hits with one of these tags. A body that is weak to one stays weak, but less.</summary>
    public GeneralResists? Resists { get; set; }
    /// <summary>How long a status effect lasts on it, or everything that comes with a hit of this tag. 0: it never begins.</summary>
    public Dictionary<string, double> Shortens { get; set; } = [];
    public double CarriesMore { get; set; }
    /// <summary>How much faster heavy weapons swing.</summary>
    public double HeavyFaster { get; set; }
    public double RangedMeters { get; set; }
    public bool Zooms { get; set; }
    /// <summary>The share of armor that its unarmed blows ignore.</summary>
    public double UnarmedIgnoresArmor { get; set; }
    /// <summary>Small hits with a tag heal it instead.</summary>
    public GeneralDrinks? SmallHeals { get; set; }
    /// <summary>What a hit with a tag wakes in it for a while.</summary>
    public GeneralAfter? After { get; set; }
    /// <summary><see cref="RaceSkillDef.Holds"/> works once per in-game day.</summary>
    public bool Daily { get; set; }
    /// <summary>How much less time a spell takes, from the bar or woven by hand.</summary>
    public double CastsFaster { get; set; }
    /// <summary>It weaves by hand while it walks and runs, but not while it dodges or jumps.</summary>
    public bool WeavesMoving { get; set; }
    /// <summary>Control: so many motes of a weave can be one step hotter than is safe and cost no stability.</summary>
    public int SteadyMotes { get; set; }
    public double MotesFaster { get; set; }
    public double CoreMore { get; set; }
    /// <summary>How much faster health and motes come back while it rests out of a fight. The most of its tier doesn't count for what never works in a fight and gives no coin, items or experience.</summary>
    public double RestsFaster { get; set; }
    public GeneralCombo? Combo { get; set; }
    /// <summary>It sees how dense each aspect is where it stands.</summary>
    public bool SeesDensity { get; set; }
    public GeneralUnveils? Unveils { get; set; }
    /// <summary>It sees through illusions and a glamour, and nothing of the kind blinds it. It tells nobody, so that alone changes no standing.</summary>
    public bool SeesThroughIllusions { get; set; }
    /// <summary>It sees in the dark as by day. Magic that blinds still does.</summary>
    public bool SeesInDark { get; set; }
    /// <summary>Hazards that it is prepared for without anything in its bag.</summary>
    public string[] PreparedFor { get; set; } = [];
    public GeneralTracks? Tracks { get; set; }
    /// <summary>It sees the quality, the condition, the runes and the price of what others wear, hold and sell.</summary>
    public bool Appraises { get; set; }
    /// <summary>It shows where a foe is weak. A blow on that spot has this much more critical chance.</summary>
    public double WeakSpots { get; set; }
    /// <summary>How long ahead a hazard shows, and how many changes of the weather it knows.</summary>
    public double HazardSignSeconds { get; set; }
    public int WeatherAhead { get; set; }
    /// <summary>So much sooner than for anyone else shows where a creature's next blow lands. Never a player's.</summary>
    public double BlowsShowSooner { get; set; }
    /// <summary>What it reads of a creature after looking at it for a while: its level, health, armor, weak and strong points and skills. Of a boss not the skills that it hasn't shown yet, of a player nothing.</summary>
    public GeneralLook? Analyzes { get; set; }
    /// <summary>It sees what a person wants and feels, and which sentence is a lie. Never what a quest or the story keeps hidden.</summary>
    public bool ReadsHearts { get; set; }
    /// <summary>What it has more of under the open sky, away from towns and dungeons.</summary>
    public GeneralWild? InTheWild { get; set; }
    public double SprintsFaster { get; set; }
    public double ClimbsFaster { get; set; }
    /// <summary>Places this near show on the map as unknown points, and so do the paths of an area. It is no discovery, and never shows a boss's lair, a rift, a secret, a rare spot, or a trail to one.</summary>
    public double MapMeters { get; set; }
    public GeneralForage? Forages { get; set; }
    /// <summary>How much later hunger comes, and how much later a hazard that lingers hurts again, against anyone.</summary>
    public double HungerLater { get; set; } = 1;
    public double LingersLater { get; set; } = 1;
    /// <summary>A category of races that needs only this share of the deed.</summary>
    public GeneralLearns? Learns { get; set; }
    /// <summary>It reads the name and the aspects of a foe's spell as soon as the foe begins it.</summary>
    public bool ReadsSpells { get; set; }

    // ---- people, trade and crafts --------------------------------------------------------------------------------
    /// <summary>How much less it pays at stalls and for repairs. What merchants pay never changes.</summary>
    public double BuysCheaper { get; set; }
    public GeneralPersuades? Persuades { get; set; }
    /// <summary>What a person comes to like it for counts so much more.</summary>
    public double TrustFaster { get; set; }
    /// <summary>It talks a foe out of a fight.</summary>
    public GeneralTalks? TalksDown { get; set; }
    /// <summary>What it frightens is never above its bearer's own level.</summary>
    public bool OnlyTheWeaker { get; set; }
    public GeneralLeads? Leads { get; set; }
    public GeneralOrders? Orders { get; set; }
    public GeneralPerforms? Performs { get; set; }
    /// <summary>How much more experience reading and places of lore give. Entering an area is neither.</summary>
    public double LoreMore { get; set; }
    /// <summary>What it heals comes over time, and a little more of it (spec.healing).</summary>
    public bool HealsOver { get; set; }
    /// <summary>The craft that it goes on with, at its own tier.</summary>
    public string? Masters { get; set; }
    /// <summary>Two potions brewed as one, each with this share of its strength and of its price.</summary>
    public double Mixes { get; set; }
    /// <summary>A dish lends whoever eats it one of the cook's skills.</summary>
    public bool MealsLend { get; set; }
    /// <summary>Its traps take a bolt that their maker knows.</summary>
    public GeneralTraps? TrapsCast { get; set; }


    // ---- the Unique tier -------------------------------------------------------------------------------------------
    /// <summary>For so long it is smoke: nothing hits it, foes lose sight of it, and it can do nothing else. Not through walls. Its spell lands as it takes shape again, and the blow after that is no strike from hiding.</summary>
    public RaceSeconds? Smoke { get; set; }
    /// <summary>It stands over its spot for a while and strikes again and again. All strikes together have its power.</summary>
    public GeneralFalls? Falls { get; set; }
    /// <summary>A wave that runs from its caster.</summary>
    public GeneralLine? Line { get; set; }
    /// <summary>How much more it deals to whoever stands in or beside water.</summary>
    public double NearWater { get; set; }
    /// <summary>It draws whom it reaches to its middle, never over an edge or out of a boss's arena. Champions and bosses stay where they are.</summary>
    public bool Draws { get; set; }
    /// <summary>The only kind of foe that it hurts, and whether friends in it are healed with its power instead.</summary>
    public string? HurtsOnly { get; set; }
    public bool HealsFriends { get; set; }
    /// <summary>What it deals comes when the hold is over: its time has run out, or somebody has hurt the foe.</summary>
    public bool AfterHold { get; set; }
    /// <summary>How much longer blows and spells take whoever stands on its ground. With what the ground does it is one control effect.</summary>
    public double ActsSlower { get; set; }
    /// <summary>The tiers of foes that it can hold at all.</summary>
    public string[] HoldsOnly { get; set; } = [];
    public GeneralBlood? BloodPact { get; set; }
    /// <summary>Flames around it as it rises again.</summary>
    public GeneralFlames? Flames { get; set; }
    /// <summary>The first spell that would hit it in a fight goes back whole, up to what a hit of this power does.</summary>
    public double Mirrors { get; set; }
    /// <summary>Skills for weapons count as so many levels higher.</summary>
    public int WeaponLevels { get; set; }
    public GeneralGambles? Gambles { get; set; }
    /// <summary>It has no solid body for a while.</summary>
    public GeneralWraith? Wraith { get; set; }
    public GeneralStone? WalksStone { get; set; }
    public GeneralBeast? Beast { get; set; }
    public GeneralMimic? Mimics { get; set; }
    public GeneralLink? Links { get; set; }
    public GeneralStandsDown? StandsDown { get; set; }
    public GeneralBeastTalk? BeastTalk { get; set; }
    public GeneralWord? KeepsWord { get; set; }
    /// <summary>It sees spirits this far off, also those that aren't in the world.</summary>
    public double SeesSpirits { get; set; }
    public GeneralArmory? Armory { get; set; }
    /// <summary>How much likelier it finds materials, shards and gear on creatures: a share of the chance, not points.</summary>
    public double FindsMore { get; set; }
    public GeneralChanges? Exchanges { get; set; }
    /// <summary>How much faster health alone comes back while it rests out of a fight. Like <see cref="RestsFaster"/>, it may pass the most of its tier.</summary>
    public double RestsHealthFaster { get; set; }
    public GeneralAbsorbs? Absorbs { get; set; }

    // ---- the Mythic tier -------------------------------------------------------------------------------------------
    /// <summary>All fire on the ground this near moves into its spot, that of foes too, and then burns only its caster's foes.</summary>
    public double GathersFire { get; set; }
    /// <summary>It ends fire where it lands.</summary>
    public bool PutsOutFire { get; set; }
    /// <summary>What it does goes with its caster.</summary>
    public bool Follows { get; set; }
    /// <summary>Once per in-game day it knows the weather of the region for so many days ahead. It doesn't change it.</summary>
    public double ForecastDays { get; set; }
    public GeneralBanishes? Banishes { get; set; }
    /// <summary>How many times as much its helpers take of hits with a tag.</summary>
    public Dictionary<string, double> HelpersTake { get; set; } = [];
    public GeneralJourney? Journeys { get; set; }
    /// <summary>With its feet on the ground nothing pushes, draws or throws it, and only a parry and a broken guard stagger it.</summary>
    public bool Anchored { get; set; }
    public GeneralEarthworks? Earthworks { get; set; }
    /// <summary>The hit that would kill it does nothing at all, and nothing hurts it for so long afterward. It is the death save of that fight.</summary>
    public RaceSeconds? Denies { get; set; }
    /// <summary>Whom it ruled flees when that ends.</summary>
    public bool ThenTheyFlee { get; set; }
    public GeneralRevives? Revives { get; set; }
    /// <summary>Once per in-game day it goes back so far: its place, health, motes and Will, and all that ails or helps it.</summary>
    public RaceSeconds? GoesBack { get; set; }
    /// <summary>How much longer the moment for a parry and for a dodge lasts in a fight.</summary>
    public double ReactsLonger { get; set; }
    /// <summary>Forged things of these grades are done at once.</summary>
    public string[] ForgesAtOnce { get; set; } = [];

    /// <summary>
    /// Where its bonuses stand (Skill Interactions, stacking): "skill", or "battle_state" for a cry or a song, of which everybody has only the strongest, with those of the races. Bonuses in one bucket add together, and buckets multiply. Race skills are a bucket of their own.
    /// </summary>
    public string Bucket { get; set; } = "skill";

    /// <summary>The biggest of its bonuses, for the validator. More armor counts for the damage it takes off. How much people like somebody isn't among them: opinions are whole points, and a tenth more of them is nothing.</summary>
    internal double Most(ContentSet c) => new[] { Deals?.More ?? 0, Alone?.Deals ?? 0, ResolveMore, Rallies?.Deals ?? 0, HeavyFaster, After?.Deals ?? 0, After?.Moves ?? 0, CastsFaster, MotesFaster, CoreMore, Combo?.Reactions ?? 0, InTheWild?.Deals ?? 0, InTheWild?.Moves ?? 0, SprintsFaster, NearWater, ReactsLonger, BloodPact?.Deals ?? 0, KeepsWord?.Deals ?? 0, Beast?.Moves ?? 0, FindsMore, BuysCheaper, LoreMore, (Leads?.Followers ?? 0) + (Orders?.Target ?? 0), Leads?.Party ?? 0, WeakSpots * (c.Config.Spec.Critical.Multiplier - 1), (Aims?.Chance ?? 0) * (c.Config.Spec.Critical.Multiplier - 1), GeneralSkills.LessTaken(c, Tier, ArmorMore) }.Max();
}

/// <summary>The most that all bonuses together may reach, whatever their buckets come to.</summary>
public sealed class GeneralCaps
{
    public double CriticalChance { get; set; }
    /// <summary>What skills, gear, birthrights and potions add to how fast anyone moves. Mounts, and forms that move as mounts do, set their own speed.</summary>
    public double Speed { get; set; }
    public double Cooldown { get; set; }
    public double Cost { get; set; }
    /// <summary>What anyone heals from the damage they deal, as a share of it.</summary>
    public double OwnDamageHeals { get; set; }
    /// <summary>The chance that a hit misses, glances off or is dodged by itself.</summary>
    public double Avoids { get; set; }

    public double Moves(double times) => Math.Min(times, 1 + Speed);
    public double Rests(double seconds, double times) => seconds * Math.Max(times, 1 - Cooldown);
    /// <summary>What is left of a price. Never under 1, unless it was less to begin with.</summary>
    public double Price(double full, double times) => Math.Max(Math.Min(1, full), full * Math.Max(times, 1 - Cost));
    public double Heals(double damage, double share) => damage * Math.Min(share, OwnDamageHeals);
    /// <summary>All chances to avoid one hit, taken together.</summary>
    public double Avoid(params double[] chances) => Math.Min(Avoids, 1 - chances.Aggregate(1.0, (x, c) => x * (1 - c)));
}
public sealed class GeneralEnds { public string[] Tiers { get; set; } = []; }
public sealed class GeneralAim { public double AfterSeconds { get; set; } public double Chance { get; set; } }
/// <summary>Tiers: whose hits it covers completely. For everyone else <see cref="Otherwise"/> counts.</summary>
public sealed class GeneralResists { public string[] Tags { get; set; } = []; public double Takes { get; set; } public string[]? Tiers { get; set; } public double Otherwise { get; set; } = 1;
    public double Now(string? tier) => Tiers is null || tier is not null && Tiers.Contains(tier) ? Takes : Otherwise; }
/// <summary>UpTo: the largest hit, its lasting harm included, as a share of the bearer's health. PerSecond: the most it can heal.</summary>
public sealed class GeneralDrinks { public string Tag { get; set; } = ""; public double UpTo { get; set; } public double PerSecond { get; set; } }
public sealed class GeneralAfter { public string Tag { get; set; } = ""; public double Seconds { get; set; } public double Deals { get; set; } public double Moves { get; set; } }

/// <summary>Seconds: how long its caster leaves it, and how long it then lies.</summary>
public sealed class GeneralTrail { public double Seconds { get; set; } }
/// <summary>A dash, in the air too, but there only once until its bearer lands. It then glides for so long. It isn't flying.</summary>
public sealed class GeneralDash { public double Meters { get; set; } public double GlideSeconds { get; set; } public RaceGlide Glides { get; set; } = new(); }
public sealed class GeneralStep { public double Meters { get; set; } }
/// <summary>A spell of another aspect than the last one, soon enough after it, costs fewer motes. Reactions: how much more those deal that its bearer sets off, and MostOfHit what one may then be worth of its hit.</summary>
public sealed class GeneralCombo { public double Seconds { get; set; } public double Motes { get; set; } public double Reactions { get; set; } public double MostOfHit { get; set; } }
/// <summary>It sees what a skill of this tier or a lower one hides. Of a higher one it sees a shimmer. Only: "things", never a body, or "moving", a body that isn't standing still, behind walls too.</summary>
public sealed class GeneralUnveils { public double Meters { get; set; } public string UpTo { get; set; } = ""; public string? Only { get; set; } }
/// <summary>The trail of living bodies that passed not longer ago than this, and so many meters of it ahead. Some categories leave none.</summary>
public sealed class GeneralTracks { public double Seconds { get; set; } public double Meters { get; set; } public string UpTo { get; set; } = ""; public string[] Never { get; set; } = []; }
public sealed class GeneralLook { public double AfterSeconds { get; set; } public double Meters { get; set; } }
public sealed class GeneralWild { public double Deals { get; set; } public double Moves { get; set; } }
/// <summary>A meal's worth of food, once per in-game day, that nobody can sell and only cooking can use up.</summary>
public sealed class GeneralForage { public double Seconds { get; set; } }
public sealed class GeneralLearns { public string Category { get; set; } = ""; public double Share { get; set; } }
/// <summary>Points on the chance of a request, of a lie and of a threat. Again: after a no it may try once more on the same day, in another manner.</summary>
public sealed class GeneralPersuades { public int Requests { get; set; } public int Lies { get; set; } public int Threats { get; set; } public bool Again { get; set; } }
/// <summary>Size: how big a request it is. WaitSeconds: how long after one that worked until the next.</summary>
public sealed class GeneralTalks { public double Seconds { get; set; } public double Meters { get; set; } public string[] Tiers { get; set; } = []; public string Size { get; set; } = ""; public double WaitSeconds { get; set; } }
/// <summary>Followers: what companions and golems have more of, health and damage. Party: what other players of the party this near deal more, a battle state. Squads: how many more it can command.</summary>
public sealed class GeneralLeads { public double Followers { get; set; } public double Party { get; set; } public double Meters { get; set; } public int Squads { get; set; } }
/// <summary>Orders for followers this near. Target: what they deal more to the foe that it named.</summary>
public sealed class GeneralOrders { public string[] Kinds { get; set; } = []; public double Meters { get; set; } public double Target { get; set; } }
/// <summary>Before so many people in a town it earns this, once per in-game day and town.</summary>
public sealed class GeneralPerforms { public double Seconds { get; set; } public int People { get; set; } public int Coin { get; set; } }
/// <summary>Power: that of the bolt in the trap. Shards: what it costs besides.</summary>
public sealed class GeneralTraps { public double Power { get; set; } public int Shards { get; set; } }
/// <summary>So long, and a strike each time so many seconds have passed.</summary>
public sealed class GeneralFalls { public double Seconds { get; set; } public double EverySeconds { get; set; } public int Strikes => (int)Math.Round(Seconds / EverySeconds); }
public sealed class GeneralLine { public double Meters { get; set; } public double Width { get; set; } }
/// <summary>While its bearer keeps it on, spells cost this share of health for each mote, and no motes. Deals: how much more they do. Keeps: the share of health that it never goes below. BackSeconds: for so long nothing that was turned into motes comes back as health.</summary>
public sealed class GeneralBlood { public double PerMote { get; set; } public double Deals { get; set; } public double Keeps { get; set; } public double BackSeconds { get; set; } }
public sealed class GeneralFlames { public double Power { get; set; } public double Meters { get; set; } }
/// <summary>Crits: the share of critical hits that deal so many times the damage. Coins: the share of creatures that leave so many times the coin.</summary>
public sealed class GeneralGambles { public double Crits { get; set; } public double CritTimes { get; set; } public double Coins { get; set; } public double CoinTimes { get; set; } }
/// <summary>Blows and arrows do nothing to it, and magic hurts as always. Light: how many times as much light does. It passes through walls with the limits of <see cref="RacePhases"/>, and can't strike.</summary>
public sealed class GeneralWraith { public double Seconds { get; set; } public double Light { get; set; } }
/// <summary>Through so much earth and rock, at this share of its speed, in peace. Never through what somebody has built, and with the limits of <see cref="RacePhases"/>.</summary>
public sealed class GeneralStone { public double Meters { get; set; } public double Speed { get; set; } }
/// <summary>The time it takes to become a beast that it has befriended or copied, and to come back. Moves: how much faster it then is. Tracks: the skill whose nose it has. No gear in its hands, no talking and no spells. Health, level and armor stay, and players see that it is a shape.</summary>
public sealed class GeneralBeast { public double Seconds { get; set; } public double Moves { get; set; } public string Tracks { get; set; } = ""; public string[] Tiers { get; set; } = []; }
/// <summary>Keeps: what the copies that stay for the rest of the life may have together, each counted as the most power of its tier. 0: none stays.</summary>
public sealed class GeneralMimic { public string UpTo { get; set; } = ""; public double Keeps { get; set; } }
/// <summary>Every hit on one of the two is split. Share: what goes over to the other. It ends below this health of its caster, farther apart than this, or when one of the two falls.</summary>
public sealed class GeneralLink { public double Seconds { get; set; } public double Meters { get; set; } public double Share { get; set; } public double EndsBelow { get; set; } }
/// <summary>The share of foes that leave it alone until somebody hurts them.</summary>
public sealed class GeneralStandsDown { public double Share { get; set; } public double Meters { get; set; } public string[] Tiers { get; set; } = []; }
/// <summary>What a beast can tell of, and what it adds to the chance to tame one, in points.</summary>
public sealed class GeneralBeastTalk { public double Meters { get; set; } public double Tames { get; set; } public string[] Tells { get; set; } = []; }
/// <summary>Only while a promise is open and not broken, and not after a lie.</summary>
public sealed class GeneralWord { public double Deals { get; set; } public int SleepsDays { get; set; } }
/// <summary>Weapons that it has forged and chosen, and the time until one is in its hand, wherever it lies.</summary>
public sealed class GeneralArmory { public int Most { get; set; } public double Seconds { get; set; } }
/// <summary>So many of one material become one other of the same grade.</summary>
public sealed class GeneralChanges { public int Takes { get; set; } public string Grade { get; set; } = ""; }
/// <summary>So long beside one of the fallen, once for each body. Health: what it heals. Chance: that it learns what this kind teaches, and ChanceOf for some tiers. Stays: what it learned never falls asleep by itself.</summary>
public sealed class GeneralAbsorbs { public double Seconds { get; set; } public double Health { get; set; } public double Chance { get; set; } public Dictionary<string, double> ChanceOf { get; set; } = []; public bool Stays { get; set; }
    public double Of(string tier) => ChanceOf.GetValueOrDefault(tier, Chance); }
/// <summary>Creatures of a family and these tiers that it reaches flee, and for a while none of the region attacks its bearer or anyone this near of its own accord. Whoever strikes one ends that for its group.</summary>
public sealed class GeneralBanishes { public string Family { get; set; } = ""; public string[] Tiers { get; set; } = []; public double FleeSeconds { get; set; } public double Seconds { get; set; } public double Meters { get; set; } }
/// <summary>Once per in-game day, alone and in peace, to a place that this life has found. StandSeconds: how long it stands still first, and a blow breaks that off. PeaceSeconds: how long its last fight has to be over.</summary>
public sealed class GeneralJourney { public double StandSeconds { get; set; } public double PeaceSeconds { get; set; } }
/// <summary>A piece of earth that it raises for a while, in one of these forms. Never in a town, on a road, or so that somebody is shut in.</summary>
public sealed class GeneralEarthworks { public double Long { get; set; } public double High { get; set; } public double Seconds { get; set; } public string[] Forms { get; set; } = []; }
/// <summary>Once per in-game day, so long beside an ally who fell not longer ago than <see cref="Within"/>. A blow breaks it off and leaves the day's use. Whoever comes back is Drift-touched, as after a potion.</summary>
public sealed class GeneralRevives { public double Seconds { get; set; } public double Within { get; set; } public double Health { get; set; } }
public enum Glimpse { Nothing, Shimmer, Seen }

/// <summary>One cast of a spell from the catalog. <see cref="Each"/> is the power that lands at once on every foe it reaches; what the hit does besides is in <see cref="Hit"/>.</summary>
public sealed record SpellPlan(GeneralSkillDef Skill, int Motes, double Stability, double Each, IReadOnlyList<PlannedStatus> Statuses, HitPlan Hit)
{
    /// <summary>What those behind the first foe take of it, for a spell that goes through.</summary>
    public double Behind { get; init; }
    /// <summary>The power of the shield that everyone it covers gets.</summary>
    public double Gives { get; init; }
    /// <summary>How often it strikes, each time with this part of <see cref="Each"/>.</summary>
    public int Strikes { get; init; } = 1;
    /// <summary>The power that heals each friend in it.</summary>
    public double Heals { get; init; }
    public double Against(IEnumerable<string> foeTags) => Skill.HurtsOnly is { } only && !foeTags.Contains(only) ? 0 : Each * Hit.Against(foeTags);
}

public static class GeneralSkills
{
    public static readonly string[] Tiers = ["basic", "advanced", "unique", "mythic"];

    /// <summary>
    /// The general skills that work for this life now: those that are awake, and the passive ones that they grew out of. A skill to use is replaced by what it grew into.
    /// </summary>
    public static IEnumerable<GeneralSkillDef> Awake(LifeState l, GrowthRecord record)
    {
        var growth = new SkillGrowth(l, record); var all = l.Content.GeneralSkills.ById;
        return l.Skills.Keys.Concat(record.UsedUp.Keys.Where(id => all.TryGetValue(id, out var s) && s.Kind != "active")).Distinct().Where(id => all.ContainsKey(id) && growth.Works(id)).Select(id => all[id]).OrderBy(s => s.Number);
    }

    /// <summary>What one use of a technique from the catalog does and costs with this kind of weapon. Null for a skill that is none.</summary>
    public static TechniquePlan? Technique(ContentSet c, GeneralSkillDef s, string family, bool favorsAll = false)
    {
        if (s.Technique is not { } t) return null; var plan = c.Will.Plan(c.Config.Spec.Will, t, family, s.Power, favorsAll); plan = plan with { Will = Math.Ceiling(plan.Will - 1e-9), Wards = Math.Max(plan.Wards, s.Wards) };
        if (s.Unravels is { } far) plan = plan with { Meters = Math.Max(plan.Meters, far.Meters) };
        if (!s.Around) return plan;
        // All around, everyone takes the share that any area gives, unless its form has taken it off already.
        var less = plan.Everyone ? 1 : c.RaceSkills.AreaShare;
        return plan with { Everyone = true, Degrees = 360, Meters = s.Meters, Power = plan.Power * less, PerHit = plan.PerHit * less, Bleeds = plan.Bleeds * less };
    }

    /// <summary>What one cast of a spell from the catalog does and costs, before anything its caster has. Null for a skill that is none.</summary>
    /// <param name="woven">What it does in the hands of this caster (<see cref="GeneralPowers.Woven"/>). Price and stability stay its own.</param>
    public static SpellPlan? Spell(ContentSet c, GeneralSkillDef s, Weave? woven = null, double most = 0)
    {
        if (s.Weave is not { } w) return null; var does = woven ?? w; var area = s.Everyone ? c.RaceSkills.AreaShare : 1;
        var hit = SkillPlans.Of(c, new SkillDef { Id = s.Id, Tier = s.Tier, Power = s.Power + Math.Min(does.Power - w.Power, most * w.Power), Weave = does, Effects = s.Effects.Count > 0 ? s.Effects : null })!;
        // Whoever knows a Mythic spell has woven it so often that hot motes don't shake it any more. Open bonds and opposed pairs still do.
        return new(s, w.Cost, c.Magic.StabilityOf(w, s.Tier == "mythic" ? w.MotesAbove(c.Magic.Stability.HotAbove) * c.Magic.Stability.PerHotMote : 0), s.Shield || s.CoversAll ? 0 : hit.AtOnce * area, s.Shield || s.CoversAll ? [] : [.. hit.Statuses.Select(x => x with { Power = x.Power * area })], hit) { Behind = s.Through ? c.RaceSkills.AreaShare : 0, Gives = s.Shield ? hit.Total * area : 0, Heals = s.HealsFriends ? hit.Total * area : 0, Strikes = s.Falls?.Strikes ?? 1 };
    }

    /// <summary>The damage that more armor takes off, at the wearer's own level in the best suit of the tier: heavy armor of the quality that its last stage has.</summary>
    public static double LessTaken(ContentSet c, string tier, double more)
    {
        if (more <= 0) return 0; var items = c.Config.Spec.Items; var stage = c.RaceSkills.TierOfStage.Where(x => x.Value == tier).Select(x => x.Key).DefaultIfEmpty(1).Max();
        var suit = c.Gear.Values.Where(g => g.Slot == "armor").Max(g => g.Armor) * items.Quality[items.NaturalQualityByStage[stage - 1]]; double Taken(double armor) => 1 - Formulas.Mitigation(c.Config.Spec.Combat, armor, 1);
        return 1 - Taken(suit * (1 + more)) / Taken(suit);
    }

    /// <summary>How much of its deed a body needs to earn a skill, against the number in its rule.</summary>
    public static double Needs(GeneralSkillDef s, string category) => s.Learns is { } l && l.Category == category ? l.Share : 1;

    /// <summary>Whether a taunt or a war cry does anything to it: one that fights, of these tiers. Never a boss, a person, a calm animal, or somebody who has given up.</summary>
    public static bool Hears(Foe foe, string[] tiers, bool hostile) => hostile && foe is { Fights: true, Person: null } && !foe.Def.IsBoss && tiers.Contains(foe.Def.Tier);

    /// <summary>Whether a skill frightens this one: a foe that <see cref="Hears"/>, and for some skills no stronger than their bearer. Whoever flees from it gives nothing by that.</summary>
    /// <param name="reached">What <see cref="AreaReach"/> says about it.</param>
    public static bool Cows(GeneralSkillDef s, Foe foe, int level, bool reached) => (s.Frightens ?? s.Clang) is { } f && Cows(s, f, foe, level, reached);
    public static bool Cows(GeneralSkillDef s, RaceClang f, Foe foe, int level, bool reached) => Hears(foe, f.Tiers, reached) && (!s.OnlyTheWeaker || foe.Level <= level);

    /// <summary>Whether a dish can lend this one: Basic, passive, and nothing that gives coin, items or experience.</summary>
    public static bool Lends(GeneralSkillDef s) => s is { Tier: "basic", Kind: "passive" or "resistance" or "sense", Waits: null, Forages: null, Performs: null, LoreMore: 0, BuysCheaper: 0 };

    /// <summary>For how long nothing heals whoever this skill hits: no spell, no potion, no rest in the fight. The same for creatures and players. 0 for any other skill.</summary>
    public static double StopsHealing(GeneralSkillDef s) => s.Effects.Where(e => e.Does == "no_healing").Select(e => e.Seconds ?? 0).DefaultIfEmpty(0).Max();
    /// <summary>What the ground of a spell does to this one, and how much longer its blows and spells take there. Champions and bosses are only slowed.</summary>
    public static (string Status, double ActsSlower)? Field(GeneralSkillDef s, Foe foe) => s.Ground is not { } g ? null : foe.Def.IsBoss || foe.Def.Tier is "champion" or "calamity" ? ("slow", 0) : (g.Status, s.ActsSlower);
    /// <summary>Whether a spell that holds one foe can hold this one: by its tier, and a dream needs a mind that believes it.</summary>
    /// <param name="seesThrough">It sees through illusions.</param>
    public static bool CanHold(GeneralSkillDef s, Foe foe, bool seesThrough = false) =>
        foe is { Fights: true } && (s.HoldsOnly.Length == 0 || s.HoldsOnly.Contains(foe.Def.Tier) && !foe.Def.IsBoss) && !(s.AfterHold && (seesThrough || foe.Def.Tags.Contains("construct") || foe.Def.Family == "undead" || foe.Def.Tags.Contains("undead")));
    /// <summary>Whether one foe of many leaves its bearer alone. It is asked once for each foe, as that one notices the bearer, and never again in a fight that has begun.</summary>
    /// <param name="dice">From 0 to 1.</param>
    public static bool StandsDown(GeneralSkillDef s, Foe foe, double meters, double dice, bool fights) => s.StandsDown is { } x && !fights && meters <= x.Meters && dice < x.Share && foe is { Alive: true, Person: null } && !foe.Def.IsBoss && x.Tiers.Contains(foe.Def.Tier);
    /// <summary>What a hit on one of two linked bodies takes from each, after the armor of whoever was hit. The other's armor doesn't count again.</summary>
    public static (double Hit, double Other) Splits(GeneralLink link, double damage) => (damage * (1 - link.Share), damage * link.Share);
    public static bool Linked(GeneralLink link, double seconds, double meters, double casterHealth, bool bothStand) => bothStand && seconds < link.Seconds && meters <= link.Meters && casterHealth >= link.EndsBelow;
    /// <summary>Whether it can look like this one: any person but a player, and nobody whose name the world knows, or it would break quests.</summary>
    public static bool MayLookLike(bool player, bool named) => !player && !named;

    /// <summary>How far a spell pushes this one. Champions and bosses stay where they are.</summary>
    public static double Pushes(GeneralSkillDef s, Foe foe) => foe.Def.IsBoss || foe.Def.Tier is "champion" or "calamity" ? 0 : s.Effects.Where(e => e.Does == "push").Select(e => e.Meters).DefaultIfEmpty(0).Max();
    /// <summary>Whether a fire on the ground moves into the spot of a spell: not one of another player, and not what the land itself burns with, such as lava.</summary>
    public static bool Gathers(GeneralSkillDef s, double meters, bool ofAnotherPlayer, bool ofTheLand) => meters <= s.GathersFire && !ofAnotherPlayer && !ofTheLand;
    /// <summary>Whether this one flees from it, and leaves its bearer alone afterward.</summary>
    public static bool Banishes(GeneralSkillDef s, Foe foe) => s.Banishes is { } b && foe is { Alive: true, Person: null } && !foe.Def.IsBoss && foe.Def.Family == b.Family && b.Tiers.Contains(foe.Def.Tier);
    /// <summary>Whether it can raise a piece of earth here.</summary>
    public static bool MayRaise(GeneralSkillDef s, string form, bool inTown, bool onRoad, bool shutsIn) => s.Earthworks is { } e && e.Forms.Contains(form) && !inTown && !onRoad && !shutsIn;

    internal static void Check(ContentSet c, List<string> errs)
    {
        var spec = c.Config.Spec; string[] tiers = [.. spec.Items.Loot.Keys]; string[] kinds = ["active", "passive", "resistance", "sense", "craft", "social", "transformation"];
        foreach (var twice in c.GeneralSkills.Skills.GroupBy(s => s.Id).Where(g => g.Count() > 1)) errs.Add($"general skills: '{twice.Key}' is there twice"); if (errs.Count > 0) return;
        var caps = c.GeneralSkills.Caps; if (new[] { caps.CriticalChance, caps.Speed, caps.Cooldown, caps.Cost, caps.OwnDamageHeals, caps.Avoids }.Any(x => x is <= 0 or > 1)) errs.Add("general skills: a hard cap is missing");
        foreach (var (id, _) in c.GeneralSkills.Groups.All.Where(x => !c.Skills.ContainsKey(x.Id) && !c.GeneralSkills.ById.ContainsKey(x.Id))) errs.Add($"general skills: a tab names '{id}', which nobody knows"); foreach (var twice in c.GeneralSkills.Groups.All.GroupBy(x => x.Id).Where(g => g.Count() > 1)) errs.Add($"general skills: '{twice.Key}' stands on two tabs");
        if (LessTaken(c, "basic", c.Config.Assumed.SkillEffects.StoneSkinArmorBonus) > spec.PowerBudgets.PassiveBonusCap["basic"]) errs.Add("general skills: Stone Skin takes off more than its tier may");
        foreach (var s in c.GeneralSkills.Skills)
        {
            var what = $"general skill {s.Id}"; void Bad(string why) => errs.Add($"{what}: {why}");
            if (s.Oath is not null ? !OathSkills.Opens(c, s) || c.Growth.ById.ContainsKey(s.Id) : !c.Growth.ById.TryGetValue(s.Id, out var entry) || entry.Number != s.Number || entry.Tier != s.Tier) { Bad("the catalog doesn't have it with this number and tier, or no oath opens it"); continue; }
            if (!kinds.Contains(s.Kind)) Bad($"unknown category '{s.Kind}'"); if (s.Race.Length > 0 || s.Form is not null) Bad("it belongs to no race");
            foreach (var x in new[] { "name", "effect", "unlock" }.Where(x => !c.Strings.ContainsKey($"skill.{s.Id}.{x}"))) Bad($"no text for its {x}");
            // In the played game a skill has its rule there. One of an oath has none.
            var grown = c.Skills.TryGetValue(s.Id, out var played) && (s.Oath is null || played.Unlock is not null) || c.Growth.Evolutions.Exists(e => e.To == s.Id) || c.Growth.Fusions.Exists(f => f.To == s.Id);
            if (new[] { s.Unlock is not null, s.Deed is not null, s.Oath is not null, grown }.Count(x => x) != 1) Bad("it needs one way to be earned: a rule, a deed that nothing counts yet, an oath, or another skill"); OathSkills.Check(c, s, Bad);
            ContentValidator.CheckRule(errs, what, s.Unlock, c, gameOnly: new SkillDef { Id = s.Id });
            if (s.Power > spec.PowerBudgets.ForTier(s.Tier)) Bad($"power {s.Power} is above the most of its tier");
            if (s.Most(c) > spec.PowerBudgets.PassiveBonusCap[s.Tier] + 1e-9) Bad($"a bonus of {s.Most(c):P0} is above the most of its tier"); if (s.Bucket is not ("skill" or "battle_state")) Bad($"unknown bucket '{s.Bucket}'");
            if (s.Pays is not (null or "will" or "motes")) Bad($"nothing pays with '{s.Pays}'"); if (s.Technique is null && s.Weave is null && s.Pays is null != s.Power <= 0) Bad("what is used needs a power and something that pays for it");
            if (s.Technique is { } t && (!c.Will.Fits(t) || s.Pays is not null)) Bad("it is no technique, or has two prices");
            if (s.Weave is { } w)
            {
                var range = spec.Mana.WeaveCostMotes; if (s.Pays is not null || s.Technique is not null || s.Costs > 0) Bad("it has two prices");
                if (!Weave.Anchors.ContainsKey(w.Shape) || w.Core.Any(p => !Weave.Valence.ContainsKey(p.Aspect))) { Bad("unknown shape or aspect in its weave"); continue; }
                if (w.Power != s.Power) Bad($"its weave has power {w.Power}, not {s.Power}"); if (w.Cost < range[0] || w.Cost > range[1]) Bad($"a weave of {w.Cost} motes is outside {range[0]} to {range[1]}");
                if (Spell(c, s) is { Hit.AtOnce: < -1e-9 }) Bad("its effects cost more than its power");
            }
            if (s.Combo is { } co && co.MostOfHit < c.Magic.Reactions.MostOfHit) Bad("its reactions would be worth less than anyone's");
            foreach (var x in new[] { s.Unveils?.UpTo, s.Tracks?.UpTo }.OfType<string>().Where(x => !Tiers.Contains(x))) Bad($"unknown tier '{x}'"); if (s.Unveils?.Only is not (null or "things" or "moving")) Bad($"unknown kind of reveal '{s.Unveils!.Only}'");
            foreach (var x in (s.Tracks?.Never ?? []).Concat(new[] { s.Learns?.Category }.OfType<string>()).Where(x => !c.Races.Values.Any(r => r.Category == x))) Bad($"unknown category '{x}'");
            foreach (var x in new[] { s.TalksDown?.Tiers, s.Clang?.Tiers }.OfType<string[]>().SelectMany(x => x).Where(x => !tiers.Contains(x))) Bad($"unknown tier '{x}'"); if (s.Clang is { } f && !spec.Status.Effects.ContainsKey(f.Status)) Bad($"unknown status '{f.Status}'");
            if (s.TalksDown is { } talk && (!c.People.Rules.Request.Size.ContainsKey(talk.Size) || talk.Tiers.Contains("champion") || talk.Meters > 10)) Bad("it talks down more than Shared Peace would calm, or asks for a request of unknown size");
            if (s.Masters is { } craft && c.Skills.GetValueOrDefault(craft)?.Category != "craft") Bad($"'{craft}' is no craft"); foreach (var x in s.Cures.Where(x => !spec.Status.Effects.ContainsKey(x))) Bad($"unknown status '{x}'");
            if (s.TrapsCast is { } trap && trap.Power + c.Magic.PriceOf("bind", spec.Status.Effects["bind"].Seconds) > spec.PowerBudgets.ForTier(s.Tier)) Bad("the bolt in its trap and the hold are above the most of its tier"); if (s.Mixes is < 0 or > 1) Bad("a mixed potion can't be stronger than its parts");
            if (s.Holding is not (null or "shield" or "ranged")) Bad($"nobody holds '{s.Holding}'");
            foreach (var e in s.Effects) SkillPlans.Check(c, what, e, errs);
            foreach (var x in s.Tags.Concat(s.CatalogTags).Concat(s.Resists?.Tags ?? []).Concat(new[] { s.After?.Tag, s.SmallHeals?.Tag, s.Deals?.As }.OfType<string>()).Where(x => !c.Tags.Contains(x))) Bad($"unknown tag '{x}'");
            foreach (var x in s.Shortens.Keys.Append(s.Frightens?.Status).OfType<string>().Where(x => !spec.Status.Effects.ContainsKey(x) && !c.Tags.Contains(x))) Bad($"unknown status or tag '{x}'");
            foreach (var x in new[] { s.Ends?.Tiers, s.Resists?.Tiers, s.Frightens?.Tiers, s.Taunts?.Tiers }.OfType<string[]>().SelectMany(x => x).Where(x => !tiers.Contains(x))) Bad($"unknown tier '{x}'");
            foreach (var x in new[] { s.HoldsOnly, s.Beast?.Tiers, s.StandsDown?.Tiers, s.Answers?.Tiers }.OfType<string[]>().SelectMany(x => x).Where(x => !tiers.Contains(x))) Bad($"unknown tier '{x}'"); if (s.Mimics is { } copy && !Tiers.Contains(copy.UpTo)) Bad($"unknown tier '{copy.UpTo}'");
            foreach (var x in new[] { s.Ground?.Status, s.Answers?.Status, s.Aura?.Status }.OfType<string>().Where(x => !spec.Status.Effects.ContainsKey(x))) Bad($"unknown status '{x}'"); if (s.Beast is { } b && !c.GeneralSkills.ById.ContainsKey(b.Tracks)) Bad($"unknown skill '{b.Tracks}'");
            if (s.Flames?.Power > spec.PowerBudgets.ForTier(s.Tier) || s.Mirrors > spec.PowerBudgets.ForTier(s.Tier)) Bad("more power than its tier may have"); if (s.Falls is { } falls && (falls.EverySeconds <= 0 || falls.Strikes < 1)) Bad("it never strikes"); if (s.Links is { Share: < 0 or > 0.5 }) Bad("the other one can't take more than half of a hit");
            if (s.HurtsOnly is { } only && !c.Tags.Contains(only)) Bad($"unknown tag '{only}'"); if (s.Exchanges is { } ex && (ex.Takes < 1 || !spec.Items.GradeAims.ContainsKey(ex.Grade))) Bad("it changes nothing, or for nothing");
            foreach (var x in new[] { s.Banishes?.Tiers, s.Puppets?.Tiers, s.Absorbs?.ChanceOf.Keys.ToArray() }.OfType<string[]>().SelectMany(x => x).Where(x => !tiers.Contains(x))) Bad($"unknown tier '{x}'"); if (s.Banishes is { } away && !c.Creatures.Values.Any(x => x.Family == away.Family)) Bad($"no creature is of the family '{away.Family}'");
            foreach (var x in s.HelpersTake.Keys.Where(x => !c.Tags.Contains(x))) Bad($"unknown tag '{x}'"); foreach (var x in s.ForgesAtOnce.Where(x => !spec.Items.GradeAims.ContainsKey(x))) Bad($"unknown grade '{x}'"); foreach (var x in s.Stations.Where(x => !Crafting.Stations.Contains(x))) Bad($"unknown station '{x}'");
            if (s.Mimics is { } mimic && mimic.Keeps > spec.PowerBudgets.ForTier(s.Tier)) Bad("its copies have more power than its tier may have"); if (s.Absorbs is { } eats && eats.ChanceOf.Values.Append(eats.Chance).Append(eats.Health).Any(x => x is < 0 or > 1)) Bad("a chance is between 0 and 1");
            foreach (var h in s.FreeOf.Concat(s.PreparedFor).Where(h => h is not ("lava" or "freezing_water") && !spec.Hazards.Kinds.ContainsKey(h))) Bad($"unknown hazard '{h}'");
        }
    }
}
