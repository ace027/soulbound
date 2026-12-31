namespace Soulbound.Rules;

// Races tab and Skill Catalog, "Race evolution skills". Every number is in race-skills.json. Nothing in the played game or the simulator uses this yet.

public sealed class RaceSkillSet
{
    public int SchemaVersion { get; set; }
    /// <summary>The tier whose budget a race skill has, by the stage that gives it.</summary>
    public Dictionary<int, string> TierOfStage { get; set; } = [];
    /// <summary>What each foe takes of a skill that hits everyone in reach.</summary>
    public double AreaShare { get; set; } = 1;
    /// <summary>A foe that can't reach whoever hurts it for so long gives up, goes home and heals, and nothing is earned. Not a boss in its arena: it needs an answer of its own.</summary>
    public double FoeWaitsSeconds { get; set; }
    public RaceAir Air { get; set; } = new();
    public SpiritSpec Spirit { get; set; } = new();
    /// <summary>What every race of a category has or lacks, and what a race adds to it.</summary>
    public Dictionary<string, RaceBodyDef> Categories { get; set; } = [];
    public Dictionary<string, RaceBodyDef> Races { get; set; } = [];
    public List<RaceSkillDef> Skills { get; set; } = [];
    /// <summary>What a pair of helpers is worth together: the most that small helpers of all kinds may come to.</summary>
    public RaceRaises Pair { get; set; } = new();
    /// <summary>A kill that gives something has to be of a foe that is at most this many levels below.</summary>
    public int KillsFromBelow { get; set; }
    /// <summary>How long hunters who lost somebody without a trail go on looking, against anyone else.</summary>
    public double NoTrailPatrols { get; set; } = 1;
    /// <summary>What a wreck gives to whoever can take one apart.</summary>
    public Dictionary<string, int> Wreck { get; set; } = [];
    /// <summary>
    /// Skills of the playable races that work in the played game. All others of these races are rules only, and do nothing there until somebody connects them and names them here. What stands in code already, such as Deep Forge, isn't named.
    /// </summary>
    public string[] Connected { get; set; } = [];
    /// <summary>Whether a skill does anything in a life that is lived in the game or the simulator.</summary>
    public bool IsConnected(ContentSet c, RaceSkillDef s) => !c.Config.Assumed.Slice.Races.Contains(s.Race) || Connected.Contains(s.Id);

    private Dictionary<string, RaceSkillDef>? _byId, _byForm;
    public IReadOnlyDictionary<string, RaceSkillDef> ById => _byId ??= Skills.ToDictionary(s => s.Id);
    /// <summary>The skill that a form gives, or that a race is born with, by the form's or the race's id.</summary>
    public IReadOnlyDictionary<string, RaceSkillDef> ByForm => _byForm ??= Skills.ToDictionary(s => s.Form ?? s.Race);
}

/// <summary>What a body can and can't do. Everything left out changes nothing, so a later form names only what it changes.</summary>
public sealed class RaceBodyDef
{
    /// <summary>How much harder a tag hits. The newest number for a tag counts.</summary>
    public Dictionary<string, double> DamageTaken { get; set; } = [];
    /// <summary>A spell with this tag heals instead: this share of what it would have dealt. A weapon that carries the tag still hurts.</summary>
    public Dictionary<string, double> HealedBy { get; set; } = [];
    /// <summary>Status effects that do nothing to it.</summary>
    public string[] Immune { get; set; } = [];
    public double? PhysicalTaken { get; set; }
    public double? PhysicalDealt { get; set; }
    /// <summary>The share of its health that consecrated ground, and the open sun, take each second. The sun stops at <see cref="SunLeaves"/>.</summary>
    public double? ConsecratedPerSecond { get; set; }
    public double? SunPerSecond { get; set; }
    public double? SunLeaves { get; set; }
    /// <summary>What a form makes of the sun's harm: 0 ends it.</summary>
    public double? Sun { get; set; }
    /// <summary>It can carry nothing but what <see cref="Carries"/> names.</summary>
    public bool? NoItems { get; set; }
    public string[] Carries { get; set; } = [];
    /// <summary>Kinds of people who trade with it as long as it hides its face, although nobody else does.</summary>
    public string[] TradesWith { get; set; } = [];
    /// <summary>The town lets it in at night: "hooded", or "open" with its face shown.</summary>
    public string? TownAtNight { get; set; }
    /// <summary>Towns let it in whatever its race: "open". Its own standing and any bounty on it still count.</summary>
    public string? Towns { get; set; }
    /// <summary>It doesn't fit into tight places.</summary>
    public bool? Big { get; set; }
    /// <summary>What a suit of armor is worth on it, against a body that a suit covers whole.</summary>
    public double? SuitShare { get; set; }
    /// <summary>How fast it walks, against any other body.</summary>
    public double? Speed { get; set; }
    /// <summary>Without speech nobody can talk, promise or take lessons, but anyone can listen, give and be thanked, and trade by pointing. A person who speaks to such a life has held a conversation with it.</summary>
    public bool? Speaks { get; set; }
    /// <summary>What potions and bandages do for it, against 1 for others: a form's number wins over <see cref="HealingSpec.WorksOn"/>. A Healing Draught may heal it fully.</summary>
    public double? HealingItems { get; set; }
    public bool? PotionsHealFully { get; set; }
    /// <summary>Its own body can be inscribed with runes: as many as gear of the quality its hide has at this stage.</summary>
    public bool? BodyRunes { get; set; }
    /// <summary>It holds this many at any stage, or more if its hide is better.</summary>
    public int? BodyRunesAtLeast { get; set; }
    /// <summary>Gear that it can wear although its race can't.</summary>
    public string[] Wears { get; set; } = [];
    /// <summary>It wears no gear, and does no work that needs hands: no crafting, and no weaving at a table.</summary>
    public bool? NoGear { get; set; }
    public bool? NoHands { get; set; }
    /// <summary>With no hands, a thing of up to this weight fits in its beak or mouth ("small_item"): a gift, or a small errand.</summary>
    public double? MouthWeight { get; set; }
    /// <summary>What it can carry, against what others of its strength can.</summary>
    public double? CarryShare { get; set; }
    /// <summary>It mends by eating raw meat, fish or plants, in peace. For whom potions and bandages do nothing.</summary>
    public RaceEats? Eats { get; set; }
    public RaceFlight? Flies { get; set; }
    public RaceGlide? Glides { get; set; }
    /// <summary>This body has no wings, whatever its forms gave it.</summary>
    public bool? NoWings { get; set; }
    /// <summary>What it takes of anything that hits everyone in an area.</summary>
    public double? AreaTaken { get; set; }
    public bool? Drowns { get; set; }
    /// <summary>
    /// Guards and soldiers strike it on sight from this near, but nobody who comes to trade at the gate and leaves again. Wyrm Hunters look for it. Left out: neither.
    /// </summary>
    public double? HuntedMeters { get; set; }
    public bool? WyrmHunters { get; set; }
    /// <summary>For spirits. The Manifestation that open sun takes each second, whether strong wind scatters it, and whether it weakens far from any wood, and how fast against others.</summary>
    public double? SunFades { get; set; }
    public bool? WindScatters { get; set; }
    public bool? Forest { get; set; }
    public double? FarTimes { get; set; }
    /// <summary>Iron and steel hurt it this much more and always reach it, and it can neither wear nor hold any. With a number of seconds, only when the touch lasts that long.</summary>
    public double? IronTaken { get; set; }
    public double? IronAfterSeconds { get; set; }
    /// <summary>In-game days of play that one winding lasts, and how fast it still moves and acts when it has run down.</summary>
    public double? WindingDays { get; set; }
    public double? Unwound { get; set; }
    /// <summary>The category it belongs to from now on (the forms marked ⇄).</summary>
    public string? Category { get; set; }
    /// <summary>Two kinds of magic that no longer weaken each other.</summary>
    public string[] NoConflict { get; set; } = [];
}

/// <summary>One race skill. It has one or more of the blocks below, or says in <see cref="Waits"/> what the game lacks for it.</summary>
public partial class RaceSkillDef
{
    public string Id { get; set; } = "";
    /// <summary>Its number in the Skill Catalog. The Main Network has none.</summary>
    public int? Number { get; set; }
    public string Race { get; set; } = "";
    /// <summary>The form that gives it. Null for the one a race is born with.</summary>
    public string? Form { get; set; }
    public string Kind { get; set; } = "";
    public string? Waits { get; set; }
    /// <summary>It needs a body of this category. In a life that has another one by now it sleeps: it isn't lost, but does nothing.</summary>
    public string? Needs { get; set; }
    /// <summary>For whoever edits the data: where its rule stands, if not here. Nothing reads it.</summary>
    public string? Note { get; set; }

    // ---- using it --------------------------------------------------------------------------------------------
    /// <summary>"will" for what a body does, "motes" for a breath or a spell, "resonance" for a spirit. Null for what costs nothing.</summary>
    public string? Pays { get; set; }
    /// <summary>All it is worth, effects paid for.</summary>
    public double Power { get; set; }
    public string[] Tags { get; set; } = [];
    public List<HitEffect> Effects { get; set; } = [];
    public double Meters { get; set; }
    public double Degrees { get; set; }
    public bool Everyone { get; set; }
    /// <summary>What is left of its power pays for the area, so it does no damage.</summary>
    public bool CoversAll { get; set; }
    /// <summary>Only from the saddle.</summary>
    public bool Mounted { get; set; }
    /// <summary>It deals double damage to a foe with less health than this.</summary>
    public double DoubleBelow { get; set; }
    /// <summary>What it drains goes to an ally.</summary>
    public bool GivesAway { get; set; }
    /// <summary>All its power is a shield.</summary>
    public bool Shield { get; set; }
    public RaceWard? Ward { get; set; }
    public RaceCalm? Calms { get; set; }
    public RaceRaises? Raises { get; set; }
    public RaceHaunt? Haunts { get; set; }
    public RaceDoom? Dooms { get; set; }
    public RaceDirge? Dirge { get; set; }
    public RaceBurrow? Burrows { get; set; }
    public RaceRepairs? Repairs { get; set; }
    /// <summary>All its power heals: an ally it touches.</summary>
    public bool Heals { get; set; }
    public bool Staggers { get; set; }
    public bool BreaksGuard { get; set; }
    /// <summary>It runs its bearer into the foe, so everything about charges counts for it.</summary>
    public bool Charge { get; set; }
    public RaceStance? Stance { get; set; }
    /// <summary>Its bearer moves and acts so many times as fast, for a while.</summary>
    public RaceBoost? Boost { get; set; }
    /// <summary>Back to where it stood this long ago. Its health stays as it is.</summary>
    public RaceSeconds? StepsBack { get; set; }
    /// <summary>A block holds against blows from every side.</summary>
    public RaceSeconds? BlocksAll { get; set; }
    public RaceTaunt? Taunts { get; set; }
    /// <summary>It is sung: it reaches whoever hears it.</summary>
    public bool Song { get; set; }
    public RaceTaunt? Lures { get; set; }
    public RaceGround? Ground { get; set; }
    public RaceEnthralls? Enthralls { get; set; }
    public RaceRallies? Rallies { get; set; }
    /// <summary>It releases the runes of its body: they sleep until it has rested.</summary>
    public bool ReleasesRunes { get; set; }
    /// <summary>Only while it stands locked in <see cref="Siege"/>.</summary>
    public bool InSiege { get; set; }

    /// <summary>It comes down on the foe out of the air, and stays in its reach for a moment.</summary>
    public bool Dive { get; set; }
    /// <summary>Only there: "water".</summary>
    public string? OnlyIn { get; set; }
    /// <summary>It passes through walls and blows for a moment, and does nothing to anyone meanwhile.</summary>
    public RacePhases? Phases { get; set; }
    /// <summary>Nobody sees it for so long, even in the middle of a fight. Its next blow ends it.</summary>
    public RaceSeconds? Vanishes { get; set; }
    /// <summary>What it sees from high up shows on the map.</summary>
    public RaceScouts? Scouts { get; set; }
    /// <summary>A sleep that heals fully, in peace.</summary>
    public RaceSleeps? Sleeps { get; set; }

    /// <summary>A breath: a spell of the body. "own_element" among its tags is the one its bearer was born with.</summary>
    public bool Breath { get; set; }
    /// <summary>How long until it can be used again.</summary>
    public double RestSeconds { get; set; }
    /// <summary>Armor and scales do nothing against it.</summary>
    public bool IgnoresArmor { get; set; }
    /// <summary>It hits what is behind its bearer.</summary>
    public bool Behind { get; set; }
    /// <summary>Whoever it hits in the air falls.</summary>
    public bool Downs { get; set; }
    /// <summary>It needs a dose that a hit with another skill, named here by its form, has stored. One at a time.</summary>
    public string? DoseFrom { get; set; }
    /// <summary>It lifts a small foe off the ground, and drops it at the end.</summary>
    public RaceSnatches? Snatches { get; set; }
    /// <summary>The next spell of each ally near it is worth so much more.</summary>
    public double AlliesNextSpell { get; set; }
    /// <summary>It changes between two bodies at will.</summary>
    public RaceShifts? Shifts { get; set; }

    // ---- the arts of spirits: their shapes are in Spirits.cs ---
    public RaceObjects? Objects { get; set; }
    public RacePossesses? Possesses { get; set; }
    public RaceReveals? Reveals { get; set; }
    public RaceBlinks? Blinks { get; set; }
    public RacePatch? Patch { get; set; }
    public RaceWall? Wall { get; set; }
    public RaceBlade? Blade { get; set; }
    public RaceCopies? Copies { get; set; }
    public RaceGlamour? Glamour { get; set; }
    public RaceLifts? Lifts { get; set; }
    public RacePuppets? Puppets { get; set; }
    /// <summary>Status effects that it ends.</summary>
    public string[] Cures { get; set; } = [];
    /// <summary>One of these at random instead of <see cref="Effects"/>, never on an ally.</summary>
    public string[] OneOf { get; set; } = [];
    /// <summary>It makes its bearer's Anchor of this, at once: "shadow", or "object" for a thing that an ally can carry.</summary>
    public string? AnchorsIn { get; set; }

    // ---- changing another one ------------------------------------------------------------------------------
    /// <summary>The form, or the race, whose skill this one makes better.</summary>
    public string? Changes { get; set; }
    public List<HitEffect> Adds { get; set; } = [];
    public string[] AddsTags { get; set; } = [];
    public bool Twice { get; set; }
    public double AddsMeters { get; set; }
    /// <summary>Its status effects last so many times as long, and whoever it holds can't cast.</summary>
    public double Lengthens { get; set; } = 1;
    public bool Silences { get; set; }
    /// <summary>What its power and its width become.</summary>
    public double SetsPower { get; set; }
    public double SetsDegrees { get; set; }
    /// <summary>A kill readies it again at once.</summary>
    public bool KillReadies { get; set; }
    /// <summary>It carries a second element of its bearer's choice, with this share of its power besides.</summary>
    public double SecondElement { get; set; }
    /// <summary>Before each use its bearer picks any element that its race can be born with.</summary>
    public bool AnyElement { get; set; }

    // ---- always there ----------------------------------------------------------------------------------------
    public RaceBodyDef? Body { get; set; }
    public RaceRise? Rise { get; set; }
    public RaceFeeds? Feeds { get; set; }
    /// <summary>What a meal in a fight gives, and any meal, against before.</summary>
    public double FeedsInFight { get; set; } = 1;
    public double FeedsMore { get; set; } = 1;
    public RaceDrinks? Drinks { get; set; }
    public RaceDeals? Deals { get; set; }
    public RaceReflects? Reflects { get; set; }
    public RaceGrows? Grows { get; set; }
    public double HealthMore { get; set; }
    public RaceMends? Mends { get; set; }
    public RaceEveryBlow? EveryBlow { get; set; }
    public RaceAura? Aura { get; set; }
    public RacePost? Post { get; set; }
    public RaceSees? Sees { get; set; }
    public RaceMarks? Marks { get; set; }
    public RaceTrails? Trails { get; set; }
    public RaceStores? Stores { get; set; }
    public double ResolveMore { get; set; }
    /// <summary>It works only while a promise is open that hasn't been broken.</summary>
    public bool WhilePromised { get; set; }
    public double HealingTaken { get; set; } = 1;
    public bool DriveStays { get; set; }
    /// <summary>What each blow of its own body does besides. A share of the blow comes over time instead of at once.</summary>
    public List<HitEffect> BlowAdds { get; set; } = [];
    public bool BlowsIgnoreArmor { get; set; }
    /// <summary>What the first blow out of hiding does, against what a blow does.</summary>
    public double AmbushTimes { get; set; }
    public RaceSenses? Senses { get; set; }
    /// <summary>Allies near it, or behind it, take this much less.</summary>
    public RaceShelters? Shelters { get; set; }
    /// <summary>Whoever strikes it from near enough suffers this.</summary>
    public RaceClang? Answers { get; set; }
    /// <summary>What ends a fall to nothing: it keeps the last of its health for so long, once a fight. A death save.</summary>
    public RaceSeconds? Holds { get; set; }
    /// <summary>With little health left, its blows heal it.</summary>
    public RaceFrenzy? Frenzy { get; set; }
    /// <summary>Its helpers have every battle state that it has.</summary>
    public bool HelpersShare { get; set; }
    /// <summary>Nobody hears it fly.</summary>
    public bool SilentFlight { get; set; }
    /// <summary>Allies it can carry in the air.</summary>
    public int CarriesAllies { get; set; }
    /// <summary>Nothing pushes it back or makes it slip.</summary>
    public bool SureFooted { get; set; }
    public bool Reads { get; set; }
    public bool HidesAfterAmbushKill { get; set; }
    /// <summary>Once a fight, as its health falls below a share: it takes less for a while.</summary>
    public RaceSheds? Sheds { get; set; }
    /// <summary>What it adds to every spell and breath, for each tome it has read or by the coin in its hoard, and what a spell then takes longer to cast.</summary>
    public RaceSpells? Spells { get; set; }
    /// <summary>Spells of an aspect cost it so many motes less, and at least one.</summary>
    public RaceCheaper? Cheaper { get; set; }
    /// <summary>Storms do nothing to anyone this near.</summary>
    public double CalmAirMeters { get; set; }
    /// <summary>Conditions of a Mythic skill that may be missing. Never the one about the top affinity.</summary>
    public int MythicWaives { get; set; }
    /// <summary>A skill that the soul keeps in every later life, whatever its race.</summary>
    public string? SoulKeeps { get; set; }
    /// <summary>It works only while its bearer stands rooted.</summary>
    public bool WhileRooted { get; set; }
    public RaceRoots? Roots { get; set; }
    public RaceFarFree? FarFree { get; set; }
    public RaceEchoes? Echoes { get; set; }
    /// <summary>The Manifestation that breaking down one of the dead gives.</summary>
    public double MealsManifest { get; set; }
    public RaceAlliesMend? AlliesMend { get; set; }
    public RaceSaves? Saves { get; set; }
    public bool Unscattered { get; set; }
    /// <summary>Close friends see it even when it isn't in the world.</summary>
    public bool SeenByFriends { get; set; }
    /// <summary>Holding its body costs nothing in the open sun, or with less than this share of its Resonance left.</summary>
    public bool SunHolds { get; set; }
    public double HoldsBelow { get; set; }
    /// <summary>It can hold a thing and a creature at once, and this many creatures' bodies in all.</summary>
    public bool ManyHands { get; set; }
    public int KeepsBodies { get; set; }
    /// <summary>It walks while it is rooted.</summary>
    public bool RootsWalk { get; set; }
    /// <summary>What it takes of the opposite of its element, and whether it can change which of its two elements is the first.</summary>
    public double? OppositeTaken { get; set; }
    public bool SwapsElement { get; set; }
    /// <summary>A second element of its race. Its blows are of both, or of the compound they make, which it can change in peace.</summary>
    public bool TwoElements { get; set; }
    public bool Compound { get; set; }
    public bool ChangesCompound { get; set; }
    /// <summary>Whoever it slows or chills can't be healed.</summary>
    public bool SlowedDontHeal { get; set; }
    /// <summary>Whoever strikes a sleeper of its falls asleep too, but never an ally.</summary>
    public bool SleepSpreads { get; set; }
    /// <summary>It is born with every region's map, its herbs and ore, and the names of its people.</summary>
    public bool KnowsTheLands { get; set; }
    /// <summary>What it heals, it heals for every ally near it.</summary>
    public bool HealsAll { get; set; }
    public bool Mount { get; set; }
    /// <summary>Hazards that do nothing to it, and two dangers of the ground: "freezing_water" and "lava".</summary>
    public string[] FreeOf { get; set; } = [];
    public double SoulEssence { get; set; }
    public double ArmorMore { get; set; }
    /// <summary>What its own frame or floating weapons add to each of its blows.</summary>
    public double BlowsMore { get; set; }
    /// <summary>Tiers that a heavy blow staggers.</summary>
    public string[] HeavyStaggers { get; set; } = [];
    public bool NoCrits { get; set; }
    public bool SongsThroughWalls { get; set; }
    /// <summary>Where nobody sees it while it stands still.</summary>
    public string[] HiddenIn { get; set; } = [];
    /// <summary>It takes this much less while a foe it turned to stone stands this near.</summary>
    public RaceCover? Cover { get; set; }
    /// <summary>It sees magic this far off: who and what carries it, and hidden weaves.</summary>
    public double SeesMagic { get; set; }
    /// <summary>It sees which aspect hurts a foe most.</summary>
    public bool SeesWeakness { get; set; }
    /// <summary>Staggers per fight that do nothing to it.</summary>
    public int Shrugs { get; set; }
    /// <summary>When its motes run out, it pays for a spell with this share of its health for each one missing.</summary>
    public double HealthPerMote { get; set; }
    /// <summary>An ambush gains nothing against it.</summary>
    public bool Unsurprised { get; set; }
    public RaceClang? Clang { get; set; }
    /// <summary>It can lock itself in place: it can't move or dodge, and its blows reach far and hit harder.</summary>
    public RaceSiege? Siege { get; set; }
    /// <summary>A charge does more for each meter it ran, what every charge does besides, and that nothing stops one.</summary>
    public RaceCharges? Charges { get; set; }
    public List<HitEffect> ChargeAdds { get; set; } = [];
    public bool Unstoppable { get; set; }
    /// <summary>Hits per fight that it can undo after they land. One that would have killed counts as the death save of that fight.</summary>
    public int UndoesHits { get; set; }
    public double WindingTimes { get; set; } = 1;
    /// <summary>The share of a winding that one block gives back, and how much of the winding down it makes up by itself: 1 is all of it.</summary>
    public double WindsPerBlock { get; set; }
    public double WindsItself { get; set; }
    /// <summary>Stations whose work it can do anywhere, in peace.</summary>
    public string[] Stations { get; set; } = [];
    /// <summary>Weaves its body holds as an enchanted item does, weaves it can cast early and keep, and the seconds in which a leyline gives its body's weave a charge back.</summary>
    public int BodyWeaves { get; set; }
    public int StoresWeaves { get; set; }
    public double LeylineSeconds { get; set; }
    /// <summary>How far ahead it sees weather, phase changes and the coming of bosses.</summary>
    public double ForeseesDays { get; set; }
    public RaceBrews? Brews { get; set; }
    /// <summary>What potions it brewed do besides: this share of another one.</summary>
    public double BrewsMore { get; set; }
    public RaceTransmutes? Transmutes { get; set; }

    /// <summary>What it changes about a passive bonus, for the validator: the biggest of its bonuses, as a share.</summary>
    internal double Bonus => new[] { HealthMore, Grows?.Most ?? 0, Deals?.More ?? 0, Post?.Deals ?? 0, Post?.Takes ?? 0, ResolveMore, Reflects?.Share ?? 0, Stores?.NextWeave ?? 0, ArmorMore + BlowsMore, Cover?.Takes ?? 0, Rallies?.Deals ?? 0, Siege?.Deals ?? 0, Charges?.Most ?? 0, Shelters is { Only: null, Behind: false } x ? x.Takes : 0, Spells?.Most ?? 0, Spells?.More ?? 0, Blade?.Share ?? 0, Spells?.AsShare ?? 0, Primal?.Blows ?? 0, Flanks, NoticedLess, MotesLess, 1 - SpellsTaken, Rallies?.Takes ?? 0, Drums?.More ?? 0, StandingMore?.Share ?? 0, OwnGear?.Most ?? 0, Corrodes?.Most ?? 0, Dulls?.Most ?? 0, ParryCheapens?.Share ?? 0, SharesHarm?.Share ?? 0, Sheds?.Takes ?? 0 }.Max();   // one that covers only whoever stands behind may do more, as the spec says
}

/// <summary>It takes the next hits whole, for a while.</summary>
public sealed class RaceWard { public int Hits { get; set; } public double Seconds { get; set; } /// <summary>Only spells use it up, and never the big blow that a boss announces.</summary>
    public bool OnlySpells { get; set; } }
/// <summary>Creatures of these kinds and tiers, near enough, leave everyone alone until something hurts them. No tags: every kind.</summary>
public sealed class RaceCalm { public string[] Tags { get; set; } = []; public string[] Tiers { get; set; } = []; public double Meters { get; set; } public double Seconds { get; set; } public bool Always { get; set; } public double BanishesBelow { get; set; } /// <summary>Only those below its bearer's level.</summary>
    public bool OnlyWeaker { get; set; } }
/// <summary>Helpers, up to a number, and with a companion out no more than a pair together, as in the taming rules. Power is what one blow of all together is worth, and health what all have together, as a share of the player's.</summary>
public sealed class RaceRaises { public int Count { get; set; } public double Power { get; set; } public double Health { get; set; } public bool AtHaunt { get; set; } /// <summary>How long they stay, and how long until it can call again. 0: until they fall, and at once.</summary>
    public double Seconds { get; set; } public double WaitSeconds { get; set; } /// <summary>One comes at once, and the next after so long each.</summary>
    public double EverySeconds { get; set; } /// <summary>It stands where it was put.</summary>
    public bool Fixed { get; set; } /// <summary>It stands outside of what small helpers may be worth together.</summary>
    public bool Apart { get; set; } }
public sealed class RaceHaunt { public double Meters { get; set; } public double Days { get; set; } public int Most { get; set; } public string Status { get; set; } = ""; }
/// <summary>A marked foe dies at this share of its health.</summary>
public sealed class RaceDoom
{
    /// <summary>Not on a boss, whatever its tier is called, nor on somebody who has given up: sparing stays possible.</summary>
    public bool Kills(Foe foe) => foe is { Alive: true, GaveUp: false } && !foe.Def.IsBoss && !NotOn.Contains(foe.Def.Tier) && foe.Hp < Below * foe.MaxHp;
    public double Below { get; set; } public double Seconds { get; set; } public string[] NotOn { get; set; } = [];
}
/// <summary>Allies who fall keep fighting for a while, and fall then.</summary>
public sealed class RaceDirge { public double Seconds { get; set; } public double Meters { get; set; } }
/// <summary>Under the ground: nothing reaches it, and it reaches nothing.</summary>
public sealed class RaceBurrow { public double Seconds { get; set; } }
/// <summary>It rises again. That fall was no death: it leaves no legacy, no karma and no deed about dying, and whoever struck the blow has no kill until the body stays down.</summary>
public sealed class RaceRise
{
    public double AfterSeconds { get; set; }
    public double Health { get; set; }
    /// <summary>It fails if the last blow had one of these tags.</summary>
    public string[] NotAfter { get; set; } = [];
    /// <summary>The place where it rises. Null where it fell.</summary>
    public string? At { get; set; }
    /// <summary>It works once in a life, not once a day.</summary>
    public bool OncePerLife { get; set; }
}
public sealed class RaceFeeds { public double Seconds { get; set; } public double Health { get; set; } public double InFight { get; set; } public string[] NotFrom { get; set; } = []; }
/// <summary>A meal gives Will too.</summary>
public sealed class RaceDrinks { public double Will { get; set; } }
/// <summary>Against: "killers", the kinds that killed it in this life, "flying", whatever is in the air, "undead", or "wounded", whoever has less health than <see cref="Below"/>. As: the aspect that the more is dealt in.</summary>
public sealed class RaceDeals { public string Against { get; set; } = ""; public double More { get; set; } public double Below { get; set; } public string? As { get; set; } }
/// <summary>Whoever strikes it from near enough takes a share of the blow. No distance: from anywhere.</summary>
public sealed class RaceReflects { public double Share { get; set; } public double Meters { get; set; } /// <summary>Only from foes with this tag.</summary>
    public string? Only { get; set; } }
/// <summary>More health for each foe that falls beside it, until it rests.</summary>
public sealed class RaceGrows { public double PerFallen { get; set; } public double Most { get; set; } }
public sealed class RaceMends { public double PerSecond { get; set; } public double BesideMeters { get; set; } /// <summary>Only there: "deep_water", "forest", or "stone" for whoever stands still against rock.</summary>
    public string? In { get; set; } /// <summary>The same in a fight, if it is less there.</summary>
    public double? InFight { get; set; } }
public sealed class RaceEveryBlow { public int Every { get; set; } public string Status { get; set; } = ""; public double Seconds { get; set; } }
/// <summary>Foes this near suffer it, with this power each second.</summary>
public sealed class RaceAura { public string Status { get; set; } = ""; public double Power { get; set; } public double Meters { get; set; } }
/// <summary>The place it has chosen to guard, one at a time.</summary>
public sealed class RacePost { public double Meters { get; set; } public double Deals { get; set; } public double Takes { get; set; } public bool Steady { get; set; } public double? Sun { get; set; } public double WillPerSecond { get; set; } }
/// <summary>"dying" or "breaking": who has less health than this. No distance: the whole region.</summary>
public sealed class RaceSees { public string What { get; set; } = ""; public double Meters { get; set; } public double Below { get; set; } }
public sealed class RaceMarks { public int Most { get; set; } }
public sealed class RaceTrails { public double Days { get; set; } }
/// <summary>A defeated foe's soul makes the next weave stronger.</summary>
public sealed class RaceStores { public int Most { get; set; } public double NextWeave { get; set; } }

/// <summary>Seconds of standing still, and the health that gives. Any blow that lands breaks it off. "soil": only on open ground.</summary>
public sealed class RaceRepairs { public double Seconds { get; set; } public double Health { get; set; } public double WaitSeconds { get; set; } public string? On { get; set; } public bool OnlyInPeace { get; set; } }
/// <summary>It plants itself, and allies near it take this much less.</summary>
public sealed class RaceStance { public double Seconds { get; set; } public double Meters { get; set; } public double AlliesTake { get; set; } /// <summary>Only allies behind it, and only blows from the front.</summary>
    public bool Front { get; set; } /// <summary>What the big blow that a boss announces still does to them.</summary>
    public double BigTakes { get; set; } }
public sealed class RaceBoost { public double Seconds { get; set; } public double Moves { get; set; } = 1; public double Acts { get; set; } = 1; }
/// <summary>Whoever stands on this ground suffers it.</summary>
public sealed class RaceGround { public double Meters { get; set; } public double Seconds { get; set; } public string Status { get; set; } = ""; }
/// <summary>A creature with this tag fights for the player for a while. It counts as control, so it gets shorter each time.</summary>
public sealed class RaceEnthralls { public string Tag { get; set; } = ""; public double Seconds { get; set; } public string[] Tiers { get; set; } = []; }
/// <summary>The player and all allies this near deal more. It is a battle state: it doesn't add to what their race gives.</summary>
public sealed class RaceRallies { public double Meters { get; set; } public double Seconds { get; set; } public double Deals { get; set; } /// <summary>What they take less.</summary>
    public double Takes { get; set; } }
public sealed class RaceCover { public double Meters { get; set; } public double Takes { get; set; } }
public sealed class RaceSeconds { public double Seconds { get; set; } }
/// <summary>Creatures of these tiers go for it, and for nobody else.</summary>
public sealed class RaceTaunt { public double Meters { get; set; } public double Seconds { get; set; } public string[] Tiers { get; set; } = []; }
/// <summary>The first time it comes this near, a foe suffers it. Once for each foe and fight.</summary>
public sealed class RaceClang { public double Meters { get; set; } public string Status { get; set; } = ""; public double Seconds { get; set; } public string[] Tiers { get; set; } = []; /// <summary>For a status that harms: the power of all of it.</summary>
    public double Power { get; set; } /// <summary>For so long the same one can't suffer it again.</summary>
    public double WaitSeconds { get; set; } }
public sealed class RaceSiege { public double Deals { get; set; } public double Meters { get; set; } }
public sealed class RaceCharges { public double PerMeter { get; set; } public double Most { get; set; } }
/// <summary>It brews a potion of this grade at most out of itself: no table, no ingredients, but this share of its health. It can be drunk or given away. No trader buys it, no recipe takes it, and no quest counts it, or health that grows back would turn into coin.</summary>
public sealed class RaceBrews { public double Health { get; set; } public string Grade { get; set; } = ""; }
/// <summary>It turns materials into one of the same grade. What goes in has to be worth so many times what comes out.</summary>
public sealed class RaceTransmutes { public double Worth { get; set; } public string[] Not { get; set; } = []; }

/// <summary>
/// Flying. In peace it is free; in a fight it costs stamina, and without any it glides down. The cost stays until the fight is over, so nobody lands and starts afresh in it. Only under the open sky.
/// A town's gate, its guards and its patrols count in the air too, archers shoot at flyers, and the dangers of the land strike them like walkers.
/// </summary>
public sealed class RaceFlight
{
    public double MetersPerSecond { get; set; }
    public double MostMeters { get; set; }
    public double StaminaPerSecond { get; set; }
    /// <summary>What a storm leaves of its speed.</summary>
    public double InStorm { get; set; } = 1;
}
/// <summary>Meters forward each second, and down. It costs nothing.</summary>
public sealed class RaceGlide { public double Forward { get; set; } public double Down { get; set; } /// <summary>Meters up each second in rising air: over fire, lava, and bare ground in the sun.</summary>
    public double Rises { get; set; } }
public sealed class RaceSnatches { public double Seconds { get; set; } public string[] Tiers { get; set; } = []; }
/// <summary>Only in peace. The other body's limits count while it is worn, its gear waits meanwhile, and health keeps its share.</summary>
public sealed class RaceShifts { public double Seconds { get; set; } public RaceBodyDef Into { get; set; } = new(); }
public sealed class RaceSheds { public double Below { get; set; } public double Takes { get; set; } public double Seconds { get; set; } }
/// <summary>More: always. PerTome and Most: for each tome read, up to that. AtCoin: the worth of the hoard at which it reaches Most, in even steps. Aspect: the more is dealt as this one, whatever the spell is.</summary>
public sealed class RaceSpells
{
    public double More { get; set; } public double PerTome { get; set; } public double AtCoin { get; set; } public double Most { get; set; }
    /// <summary>Only for spells and blows of this aspect: "own_element" is the one its bearer was born with.</summary>
    public string? Of { get; set; }
    public double CastsLonger { get; set; } public string? Aspect { get; set; } public double AsShare { get; set; }
    public double Now(RaceRecord r) => AtCoin > 0 ? Most * Math.Min(1, r.Hoard / AtCoin) : PerTome > 0 ? Math.Min(Most, PerTome * r.Tomes) : More;
}
public sealed class RaceCheaper { public string Aspect { get; set; } = ""; public double Motes { get; set; } }
public sealed class RaceEats { public double Health { get; set; } public double Seconds { get; set; } }
/// <summary>Never into or out of a dungeon, past a sealed door or into a boss's arena, and it ends on free ground. While it hurts no one: once a fight by itself when a blow lands, or as it is used.</summary>
public sealed class RacePhases { public double Seconds { get; set; } public bool WhenHit { get; set; } }
/// <summary>Everyone and everything within so many meters, except who or what is hidden.</summary>
public sealed class RaceScouts { public double FromMeters { get; set; } public double Meters { get; set; } public double Seconds { get; set; } }
/// <summary>Real minutes that pass, and the in-game days that they count for on the body's clock. Not again before that many days are over. They move its age, hunger and potions, and nothing else: no deadline, no place that refills, no creature that returns, no deed that counts days, and never the world's clock.</summary>
public sealed class RaceSleeps { public double Minutes { get; set; } public double Days { get; set; } }
/// <summary>"warm": living bodies through cover. "hidden": whoever hides. "tracks": the way somebody went. "moving": what moves behind rock. "treasure": chests, hoards and finds. "ore": ore and gems, through rock. No distance: the whole region.</summary>
public sealed class RaceSenses { public string What { get; set; } = ""; public double Meters { get; set; } public bool OnlyAtNight { get; set; } }
/// <summary>Only: "ranged", "breath", or null for everything.</summary>
public sealed class RaceShelters { public double Meters { get; set; } public double Takes { get; set; } public string? Only { get; set; } public bool Behind { get; set; } }
public sealed class RaceFrenzy { public double Below { get; set; } public double Drains { get; set; } }

/// <summary>What holds for everybody in the air.</summary>
public sealed class RaceAir
{
    /// <summary>Higher than this above the ground, no short weapon reaches it.</summary>
    public double ReachMeters { get; set; }
    /// <summary>How long a dive leaves it in the foe's reach.</summary>
    public double DiveSeconds { get; set; }
    /// <summary>What falling out of the air costs, against any other fall.</summary>
    public double FallShare { get; set; }
}

/// <summary>One use of a race skill. <see cref="Each"/> is the power that every foe it reaches takes at once.</summary>
public sealed record RaceMove(RaceSkillDef Skill, string? Pays, double Cost, double Each, IReadOnlyList<PlannedStatus> Statuses)
{
    public string[] Tags { get; init; } = [];
    /// <summary>How often it sounds.</summary>
    public int Times { get; init; } = 1;
    public double Drains { get; init; }
    /// <summary>It ends shields and wards before it hurts.</summary>
    public bool Erases { get; init; }
    public double JumpShare { get; init; }
    public double JumpMeters { get; init; }
    public double Meters { get; init; }
    /// <summary>Foes with one of these tags take <see cref="SmiteTimes"/> as much, once.</summary>
    public string[] Smites { get; init; } = [];
    public double SmiteTimes { get; init; } = 1;
    /// <summary>Whoever it holds can't cast.</summary>
    public bool Silences { get; init; }
    public double Degrees { get; init; }
    /// <summary>The share of <see cref="Each"/> that it deals besides, in a second element.</summary>
    public double Second { get; init; }
    /// <summary>The power of a shield or of healing, for each it reaches.</summary>
    public double Gives { get; init; }
    public double Against(double healthShare) => healthShare < Skill.DoubleBelow ? 2 * Each : Each;
    public double Against(IEnumerable<string> foeTags) => Smites.Any(foeTags.Contains) ? SmiteTimes * Each : Each;
}

public static class RaceSkills
{
    /// <summary>The skills this life has from its race and the forms it took, the oldest first. They stay for the whole life.</summary>
    /// <param name="lived">Only what works in the game by now: see <see cref="RaceSkillSet.Connected"/>.</param>
    public static List<RaceSkillDef> Of(LifeState l, bool lived = false) => [.. l.FormsTaken.Prepend(l.Race.Id).Select(id => l.Content.RaceSkills.ByForm.GetValueOrDefault(id)).OfType<RaceSkillDef>().Where(s => !lived || l.Content.RaceSkills.IsConnected(l.Content, s) && (l.Played || !l.Content.Config.Assumed.Slice.Races.Contains(s.Race)))];

    /// <summary>Those that this body can use now.</summary>
    public static List<RaceSkillDef> Awake(LifeState l, bool shifted = false, bool lived = false) { var all = Of(l, lived); return all.Exists(s => s.Needs is not null) && BodyOf(l, shifted, lived).Category is var now ? [.. all.Where(s => s.Needs is null || s.Needs == now)] : all; }

    /// <summary>What this life's body can and can't do now: its category, its race, and what each form changed, the newest last. Shifted: it wears its other body.</summary>
    public static RaceBodyDef BodyOf(LifeState l, bool shifted = false, bool lived = false)
    {
        // A form that changes the category leaves the old one's rules behind, and keeps what its race and its forms gave.
        var own = Of(l, lived); var set = l.Content.RaceSkills; var now = new RaceBodyDef { DamageTaken = new(l.Race.DamageTaken), Category = (shifted ? own.Select(s => s.Shifts?.Into.Category).LastOrDefault(x => x is not null) : null) ?? own.Select(s => s.Body?.Category).LastOrDefault(x => x is not null) ?? l.Race.Category };
        foreach (var by in new[] { set.Categories.GetValueOrDefault(now.Category), set.Races.GetValueOrDefault(l.Race.Id) }.Concat(own.Select(s => s.Body)).Append(shifted ? own.Select(s => s.Shifts?.Into).LastOrDefault(x => x is not null) : null).OfType<RaceBodyDef>())
        {
            foreach (var (tag, x) in by.DamageTaken) now.DamageTaken[tag] = x;
            foreach (var (tag, x) in by.HealedBy) now.HealedBy[tag] = x;
            now.Immune = [.. now.Immune.Union(by.Immune)]; now.Carries = [.. now.Carries.Union(by.Carries)]; now.TradesWith = [.. now.TradesWith.Union(by.TradesWith)]; now.NoConflict = [.. now.NoConflict.Union(by.NoConflict)]; now.Wears = [.. now.Wears.Union(by.Wears)];
            now.PhysicalTaken = by.PhysicalTaken ?? now.PhysicalTaken; now.PhysicalDealt = by.PhysicalDealt ?? now.PhysicalDealt; now.ConsecratedPerSecond = by.ConsecratedPerSecond ?? now.ConsecratedPerSecond;
            now.SunPerSecond = by.SunPerSecond ?? now.SunPerSecond; now.SunLeaves = by.SunLeaves ?? now.SunLeaves; now.Sun = by.Sun ?? now.Sun; now.NoItems = by.NoItems ?? now.NoItems; now.TownAtNight = by.TownAtNight ?? now.TownAtNight;
            now.Towns = by.Towns ?? now.Towns; now.Big = by.Big ?? now.Big; now.SuitShare = by.SuitShare ?? now.SuitShare; now.Speed = by.Speed ?? now.Speed; now.Speaks = by.Speaks ?? now.Speaks; now.HealingItems = by.HealingItems ?? now.HealingItems; now.PotionsHealFully = by.PotionsHealFully ?? now.PotionsHealFully; now.BodyRunes = by.BodyRunes ?? now.BodyRunes; now.NoGear = by.NoGear ?? now.NoGear; now.NoHands = by.NoHands ?? now.NoHands; now.CarryShare = by.CarryShare ?? now.CarryShare; now.Eats = by.Eats ?? now.Eats; now.Flies = by.Flies ?? now.Flies; now.Glides = by.Glides ?? now.Glides; now.AreaTaken = by.AreaTaken ?? now.AreaTaken; now.Drowns = by.Drowns ?? now.Drowns; now.HuntedMeters = by.HuntedMeters ?? now.HuntedMeters; now.WyrmHunters = by.WyrmHunters ?? now.WyrmHunters; now.SunFades = by.SunFades ?? now.SunFades; now.WindScatters = by.WindScatters ?? now.WindScatters; now.Forest = by.Forest ?? now.Forest; now.FarTimes = by.FarTimes ?? now.FarTimes; now.IronTaken = by.IronTaken ?? now.IronTaken; now.IronAfterSeconds = by.IronAfterSeconds ?? now.IronAfterSeconds; now.WindingDays = by.WindingDays ?? now.WindingDays; now.Unwound = by.Unwound ?? now.Unwound; now.NoWings = by.NoWings ?? now.NoWings; now.MouthWeight = by.MouthWeight ?? now.MouthWeight; now.BodyRunesAtLeast = by.BodyRunesAtLeast ?? now.BodyRunesAtLeast;
        }
        if (now.NoWings == true) { now.Flies = null; now.Glides = null; }
        return now;
    }

    /// <summary>What one use does and costs, with what later forms made of it. Null for a skill that isn't used.</summary>
    /// <param name="holder">Whose skill it is. Without one, it is the skill by itself.</param>
    public static RaceMove? Plan(ContentSet c, RaceSkillDef s, LifeState? holder = null, bool lived = false)
    {
        if (s.Pays is null) return null;
        var better = holder is null ? [] : Of(holder, lived).Where(x => x.Changes == (s.Form ?? s.Race)).ToList(); var power = Math.Max(s.Power, better.Select(b => b.SetsPower).DefaultIfEmpty(0).Max()); var own = s.Effects; var added = better.SelectMany(x => x.Adds).Concat(s.Charge && holder is not null ? Of(holder, lived).SelectMany(x => x.ChargeAdds) : []).ToList();
        var longer = better.Aggregate(1.0, (x, b) => x * b.Lengthens); var after = power - own.Sum(e => SkillPlans.PriceOf(c, e, power)); var harms = after * (s.Everyone ? c.RaceSkills.AreaShare : 1); var hurts = s.Tags.Length > 0 && !s.CoversAll;
        var statuses = own.Concat(added).Where(e => e.Does == "status").Select(e => new PlannedStatus(e.Status!, longer * (e.Seconds ?? c.Config.Spec.Status.Effects[e.Status!].Seconds), harms * e.Share, e.Stacks, e.Lasting)).ToList();
        var chain = own.Concat(added).FirstOrDefault(e => e.Does == "chain"); var smites = own.Concat(added).Where(e => e.Does == "smite").ToList();
        return new(s, s.Pays, CostOf(c, s, power), hurts ? harms - statuses.Sum(x => x.Power) : 0, statuses)
        {
            Tags = [.. s.Tags.Select(t => t == RaceElement.Own ? holder?.Element ?? t : t).Union(better.SelectMany(x => x.AddsTags))], Degrees = Math.Max(s.Degrees, better.Select(b => b.SetsDegrees).DefaultIfEmpty(0).Max()), Second = better.Select(b => b.SecondElement).DefaultIfEmpty(0).Max(), Meters = s.Meters + better.Sum(x => x.AddsMeters), Times = better.Any(x => x.Twice) ? 2 : 1, Silences = better.Any(x => x.Silences), Gives = s.Shield || s.Heals || s.Patch is not null ? harms : 0, Smites = [.. smites.Select(e => e.Tag!)], SmiteTimes = smites.Select(e => e.Times).DefaultIfEmpty(1).Max(), Drains = own.Find(e => e.Does == "drain")?.Share ?? 0, Erases = own.Concat(added).Any(e => e.Does == "erase"), JumpShare = chain?.Share ?? 0, JumpMeters = chain?.Meters ?? 0,
        };
    }

    private static double CostOf(ContentSet c, RaceSkillDef s, double power) => s.Pays is "motes" or "resonance" ? Formulas.MoteCost(c.Config.Spec, c.Config.Assumed, power) : Math.Ceiling(Formulas.WillCost(c.Config.Spec.Will, power) - 1e-9);

    internal static void Check(ContentSet c, List<string> errs)
    {
        var set = c.RaceSkills; var spec = c.Config.Spec; var forms = c.Races.Values.SelectMany(r => r.Forms.Select(f => (Race: r, Form: f))).ToDictionary(x => x.Form.Id); string[] categories = [.. c.Races.Values.Select(r => r.Category).Distinct()];
        foreach (var twice in set.Skills.GroupBy(s => s.Id).Concat(set.Skills.GroupBy(s => s.Form ?? s.Race)).Concat(set.Skills.GroupBy(s => $"number {s.Number}")).Where(g => g.Count() > 1)) errs.Add($"race skills: '{twice.Key}' is there twice");
        if (errs.Count > 0) return;
        if (set.Spirit.CastGivesBack is < 0 or >= 1) errs.Add("race skills: a spirit's cast can't give back all that it cost");
        foreach (var id in set.Categories.Keys.Where(id => !categories.Contains(id))) errs.Add($"race skills: unknown category '{id}'"); foreach (var id in set.Races.Keys.Where(id => !c.Races.ContainsKey(id))) errs.Add($"race skills: unknown race '{id}'");
        foreach (var id in set.Connected.Where(id => !set.ById.ContainsKey(id))) errs.Add($"race skills: '{id}' is connected, but nobody knows it");
        // A race is done as a whole: whoever starts one has to name all of its skills.
        foreach (var race in set.Skills.Select(s => s.Race).Distinct().ToList())
        {
            if (!c.Races.TryGetValue(race, out var r)) { errs.Add($"race skills: unknown race '{race}'"); continue; }
            foreach (var id in r.Forms.Select(f => f.Id).Append(race).Where(id => !set.ByForm.ContainsKey(id))) errs.Add($"race skills: nothing about the skill of '{id}'");
        }
        foreach (var body in set.Categories.Values.Concat(set.Races.Values).Concat(set.Skills.SelectMany(s => new[] { s.Body, s.Shifts?.Into }).OfType<RaceBodyDef>()))
        {
            foreach (var t in body.DamageTaken.Keys.Concat(body.HealedBy.Keys).Where(t => !c.Tags.Contains(t))) errs.Add($"race skills: unknown tag '{t}'");
            foreach (var s in body.Immune.Where(s => !spec.Status.Effects.ContainsKey(s))) errs.Add($"race skills: unknown status '{s}'");
            if (body.Towns is not (null or "open")) errs.Add($"race skills: towns are 'open' or nothing, not '{body.Towns}'"); if (body.Category is { } to && !categories.Contains(to)) errs.Add($"race skills: unknown category '{to}'"); if (body.TownAtNight is not (null or "hooded" or "open")) errs.Add($"race skills: a town is open 'hooded' or 'open', not '{body.TownAtNight}'");
        }
        foreach (var id in set.Wreck.Keys.Where(id => !c.Materials.ContainsKey(id))) errs.Add($"race skills: a wreck gives unknown '{id}'");
        foreach (var s in set.Skills)
        {
            var what = $"race skill {s.Id}"; var stage = 1; void Bad(string why) => errs.Add($"{what}: {why}"); if (!c.Strings.ContainsKey(s.Form is null ? $"skill.{s.Id}.name" : $"race_skill.{s.Id}.name")) Bad("no name");
            if (s.Form is { } form) { if (!forms.TryGetValue(form, out var at) || at.Race.Id != s.Race) { Bad($"'{form}' is no form of '{s.Race}'"); continue; } stage = at.Form.Stage; }
            else if (c.Races.TryGetValue(s.Race, out var own) && (own.LockedSkill.Id != s.Id || own.LockedSkill.Number != s.Number)) Bad($"'{s.Race}' is born with '{own.LockedSkill.Id}'");
            if (s.Senses is { What: not ("warm" or "hidden" or "tracks" or "moving" or "treasure" or "ore") }) Bad($"unknown sense '{s.Senses.What}'"); if (s.OnlyIn is not (null or "water" or "air") || s.Mends?.In is not (null or "deep_water" or "forest" or "stone")) Bad("unknown place"); if (s.Shelters?.Only is not (null or "ranged" or "breath")) Bad("unknown shelter");
            var tier = set.TierOfStage[stage]; var most = spec.PowerBudgets.ForTier(tier);
            if (new[] { s.Power, s.SetsPower, s.Objects?.Power ?? 0 }.Max() > most) Bad($"power {s.Power} is above {most}, the most of its stage"); if (s.Bonus > spec.PowerBudgets.PassiveBonusCap[tier] + 1e-9) Bad($"a bonus of {s.Bonus:P0} is above the most of its stage");
            if (s.Needs is { } body && !categories.Contains(body)) Bad($"unknown category '{body}'");
            if (s.Pays is not (null or "will" or "motes" or "resonance") || s.Pays is null != s.Power <= 0) Bad("what is used needs a power and something that pays for it");
            foreach (var e in s.Effects.Concat(s.Adds).Concat(s.ChargeAdds).Concat(s.BlowAdds)) SkillPlans.Check(c, what, e, errs); foreach (var t in s.Tags.Concat(s.AddsTags).Concat(s.Rise?.NotAfter ?? []).Concat(s.Calms?.Tags ?? []).Concat(s.Feeds?.NotFrom ?? []).Concat(new[] { s.Spells?.Aspect, s.Spells?.Of, s.Cheaper?.Aspect, s.Blade?.Aspect }.OfType<string>()).Where(t => t != RaceElement.Own && !c.Tags.Contains(t) && !c.Creatures.Values.Any(x => x.Tags.Contains(t) || x.Family == t))) Bad($"unknown tag '{t}'");
            foreach (var x in new[] { s.EveryBlow?.Status, s.Aura?.Status, s.Haunts?.Status, s.Clang?.Status, s.Ground?.Status, s.Answers?.Status, s.Wall?.Status is "" ? null : s.Wall?.Status, s.Leaves?.Status, s.Totem?.OrStatus }.OfType<string>().Concat(s.Cures).Concat(s.DuelFree).Concat(s.AlliesFree?.Statuses ?? []).Concat(s.Spreads?.Statuses ?? []).Concat(s.OneOf).Where(x => x != RaceElement.Own && !spec.Status.Effects.ContainsKey(x))) Bad($"unknown status '{x}'"); foreach (var x in (s.Calms?.Tiers ?? []).Concat(s.Dooms?.NotOn ?? []).Concat(s.Taunts?.Tiers ?? []).Concat(s.Lures?.Tiers ?? []).Concat(s.Enthralls?.Tiers ?? []).Concat(s.Clang?.Tiers ?? []).Concat(s.HeavyStaggers).Concat(s.Snatches?.Tiers ?? []).Concat(s.Possesses?.Tiers ?? []).Concat(s.Puppets?.Tiers ?? []).Concat(s.Shapes?.Tiers ?? []).Where(x => !spec.Items.Loot.ContainsKey(x))) Bad($"unknown tier '{x}'");
            foreach (var x in s.Stations.Where(x => !c.RecipeDefs.Exists(d => d.Station == x) && x != Crafting.Forge)) Bad($"unknown station '{x}'"); foreach (var x in (s.Transmutes?.Not ?? []).Where(x => !c.Materials.Values.Any(m => m.Kind == x))) Bad($"unknown kind of material '{x}'");
            foreach (var h in s.FreeOf.Where(h => h is not ("freezing_water" or "lava") && !c.Strings.ContainsKey($"hazard.{h}.name"))) Bad($"unknown hazard '{h}'");
            if (s.Changes is { } other && (!set.ByForm.TryGetValue(other, out var changed) || changed.Race != s.Race)) Bad($"it changes the skill of '{other}', which its race doesn't have");
            if (s.Echoes is { } e1 && (e1.Near is not (null or "light") || e1.From is not (null or "fire" or "corpse"))) Bad("unknown echo"); if (s.AnchorsIn is not (null or "shadow" or "object")) Bad($"no Anchor in '{s.AnchorsIn}'"); if (s.Reveals is { What: not ("paths" or "hidden") }) Bad($"'{s.Reveals.What}' can't be shown");
            if (s.Deals is { Against: not (Counters.KillerSet or "flying" or "undead") }) Bad($"it deals more against '{s.Deals.Against}', which nothing knows"); if (s.DoseFrom is { } from && !set.ByForm.ContainsKey(from)) Bad($"no skill of '{from}'"); if (s.SoulKeeps is { } kept && !set.ById.ContainsKey(kept)) Bad($"no skill '{kept}'");
            if (s.When is { } when && !RaceSkillDef.Whens.Contains(when)) Bad($"nothing knows when it is '{when}'"); if (s.Hints is not (null or "exact" or "hidden")) Bad($"no hints are '{s.Hints}'"); if (s.Steals is not (null or "dodge" or "fight")) Bad($"nobody steals by '{s.Steals}'");
            foreach (var x in s.WelcomedBy.Where(x => c.Factions.Factions.All(f => f.Id != x))) Bad($"unknown faction '{x}'"); if (s.ArmorTimes is { } times && !c.Tags.Contains(times.Against) && !c.Will.Intents.ContainsKey(times.Against)) Bad($"unknown tag '{times.Against}'");
            if (errs.Count == 0 && Plan(c, s) is { } plan && (plan.Each < -1e-9 || s.Tags.Length > 0 && !s.CoversAll && plan.Each + plan.Statuses.Sum(x => x.Power) <= 0)) Bad("its effects cost more than its power");
        }
    }
}
