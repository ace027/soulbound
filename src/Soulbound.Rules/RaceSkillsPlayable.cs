namespace Soulbound.Rules;

// The blocks that the six playable races brought: Human, Elf, Dwarf, Beastfolk, Slime, Goblin. How they are used is in RacePowersPlayable.cs, the numbers are in race-skills.json.

public partial class RaceSkillDef
{
    // ---- when and how -----------------------------------------------------------------------------------------
    /// <summary>It works only then or there: "night", "dim", "forest", "underground", or "shifted" while its bearer wears its other body.</summary>
    public string? When { get; set; }
    public static readonly string[] Whens = ["night", "dim", "forest", "underground", "shifted"];
    /// <summary>Only outside a fight.</summary>
    public bool OnlyInPeace { get; set; }
    /// <summary>It works once per in-game day.</summary>
    public bool Daily { get; set; }
    /// <summary>What has to be in hand: "shield", "ranged", or a kind of weapon.</summary>
    public string? Holding { get; set; }
    /// <summary>It reaches everyone this near to where it lands. With no distance of its own, that is its caster.</summary>
    public double AreaMeters { get; set; }
    /// <summary>Its bearer can switch it off and on again, so that it never stands in the way.</summary>
    public bool CanBeOff { get; set; }

    // ---- standing still, and with allies ------------------------------------------------------------------------
    public RaceStillness? Stillness { get; set; }
    /// <summary>One of so many blows aimed at it misses while it has stood still for a while. Counted, never rolled.</summary>
    public RaceMissed? MissedStill { get; set; }
    /// <summary>Allies this near lose these status effects at once.</summary>
    public RaceAlliesFree? AlliesFree { get; set; }
    /// <summary>Status effects that do nothing to it while exactly one foe fights it and nobody helps it.</summary>
    public string[] DuelFree { get; set; } = [];
    /// <summary>An ally this near who would die keeps the last of their health, once a fight. It is that ally's one death save.</summary>
    public double AlliesHoldMeters { get; set; }
    /// <summary>Allies this near can't be pushed or knocked down.</summary>
    public double SteadiesMeters { get; set; }
    /// <summary>Companions, party members or helpers this near take a share of each hit on any of them, evenly. It never kills.</summary>
    public RaceSharesHarm? SharesHarm { get; set; }
    public RaceGivesWill? GivesWill { get; set; }
    public RaceTotem? Totem { get; set; }
    /// <summary>A helper that fights beside each totem of the skill this one changes, as long as the totem stands.</summary>
    public RaceRaises? Calls { get; set; }
    public RaceDrums? Drums { get; set; }
    /// <summary>What it and its allies deal more to a foe that stands between two of them.</summary>
    public double Flanks { get; set; }
    public RaceMendsPerHelper? MendsPerHelper { get; set; }
    public RaceHallows? Hallows { get; set; }
    /// <summary>One ally: a share of its power is a shield, and the rest heals over so many seconds.</summary>
    public RaceBlesses? Blesses { get; set; }

    // ---- in a fight ---------------------------------------------------------------------------------------------
    /// <summary>After a parry its next technique within so many seconds costs this share less.</summary>
    public RaceCheapens? ParryCheapens { get; set; }
    /// <summary>Two spells it knows leave together, in the time of the slower one. Both are paid for.</summary>
    public RaceSeconds? CastsTwo { get; set; }
    /// <summary>Only the dearer of the two is paid.</summary>
    public bool PaysDearerOnly { get; set; }
    /// <summary>No accuracy is lost while it moves, runs or rides.</summary>
    public bool AimsMoving { get; set; }
    /// <summary>Its arrows turn by up to so many degrees toward the target, and no wind moves them off.</summary>
    public double Curves { get; set; }
    /// <summary>The rune on its weapon does what it does on a hit, for certain, and gives the blow its aspect. Without a rune it is a plain blow.</summary>
    public bool SetsOffRune { get; set; }
    /// <summary>Armor counts so many times against blows of this tag or intent. "crush": the heavy blow of a bruiser, the big blow that a boss deals with its body, and techniques with Crush. Doubling it is the design's word, and goes above the cap for passives only there.</summary>
    public RaceArmorTimes? ArmorTimes { get; set; }
    /// <summary>For a while its own body strikes harder and it is faster. Its weapon waits meanwhile.</summary>
    public RacePrimal? Primal { get; set; }
    /// <summary>What it changes lasts until the fight ends.</summary>
    public bool UntilFightEnds { get; set; }
    /// <summary>The share of its health that a kill gives back, from a foe of at least its level minus 5.</summary>
    public double KillMends { get; set; }
    /// <summary>Each touch, by its blow or theirs, takes a share of the foe's armor until the fight ends.</summary>
    public RaceWears? Corrodes { get; set; }
    /// <summary>Each blow of a weapon or claw that lands on it makes the blows of that foe weaker. A player's weapon loses wear, never the weapon itself.</summary>
    public RaceWears? Dulls { get; set; }
    /// <summary>Harmful status effects on a foe it kills pass to foes near it, with the time they had left.</summary>
    public RaceSpreads? Spreads { get; set; }
    /// <summary>In a fight it leaves this ground where it goes. Pools don't add up.</summary>
    public RaceLeaves? Leaves { get; set; }
    /// <summary>Once a fight, below a share of its health, nobody sees it for a while. Its next blow ends it.</summary>
    public RaceVanishesBelow? VanishesBelow { get; set; }
    /// <summary>After a kill nobody sees it for a while. Its next blow ends it.</summary>
    public RaceRests? VanishesAfterKill { get; set; }
    /// <summary>It takes one thing from somebody's pocket: "dodge" as it dodges past, "fight" beside them, also in a fight. The rules of theft hold, and a foe gives one thing in a fight, whichever way it was taken. What is taken is missing from what the foe drops.</summary>
    public string? Steals { get; set; }

    // ---- spells ----------------------------------------------------------------------------------------------------
    /// <summary>Spells cost it this share fewer motes, and at least one. The best of two counts.</summary>
    public double MotesLess { get; set; }
    public int MotesMore { get; set; }
    /// <summary>What it takes of any spell.</summary>
    public double SpellsTaken { get; set; } = 1;
    /// <summary>A foe's spell that hits it gives so many motes, once a second.</summary>
    public int SpellsFill { get; set; }
    /// <summary>A foe's spell heals it for this share of what it would have done. The big blow that a boss announces still does half.</summary>
    public double SpellsHeal { get; set; }
    /// <summary>One of so many spells that hit it goes back, up to a power, and does nothing to it. Never a boss's big blow, and never one that came back before.</summary>
    public RaceMirrorsSpells? MirrorsSpells { get; set; }
    /// <summary>What goes back hits so many foes in all, each for an even part.</summary>
    public int SplitsInto { get; set; }
    /// <summary>What it adds to the Stability of each weave.</summary>
    public double Steadier { get; set; }
    /// <summary>What a wall it raises gives each second to allies right behind it, as a share of their health.</summary>
    public double WallMends { get; set; }

    // ---- being seen, and seeing -------------------------------------------------------------------------------------
    /// <summary>Nobody can follow its tracks or scent.</summary>
    public bool NoTrail { get; set; }
    /// <summary>A beast that has lost it searches for this share of the usual time.</summary>
    public double LosesSooner { get; set; } = 1;
    /// <summary>It is noticed from this share less far, sneaking or not.</summary>
    public double NoticedLess { get; set; }
    /// <summary>Its sneaking makes no sound, so nobody notices it from behind.</summary>
    public bool Silent { get; set; }
    /// <summary>It marks places that remember who passed them.</summary>
    public RaceWatches? Watches { get; set; }
    /// <summary>It sees spirits this far off, also those that aren't in the world.</summary>
    public double SeesSpirits { get; set; }
    /// <summary>What "Nearly yours" and the Skills page show it: "exact" counts, or "hidden" conditions too. Never the name of a secret quest.</summary>
    public string? Hints { get; set; }
    /// <summary>A skill of a past life shows in "Nearly yours" from this share of what others need.</summary>
    public double AncestorsHint { get; set; } = 1;

    // ---- among others -------------------------------------------------------------------------------------------------
    /// <summary>Nothing can charm it.</summary>
    public bool Uncharmed { get; set; }
    /// <summary>What it adds to every request.</summary>
    public int RequestsMore { get; set; }
    /// <summary>What one faction of its choice gains it, more by this share.</summary>
    public RaceSilverWord? StandingMore { get; set; }
    /// <summary>Factions that refuse it trade with it all the same.</summary>
    public bool RefusersTrade { get; set; }
    /// <summary>Factions that regard it as at least neutral from the start, and at most as Trusted.</summary>
    public string[] WelcomedBy { get; set; } = [];
    /// <summary>The creatures that it calms run from it when it comes near.</summary>
    public bool FleesFrom { get; set; }

    // ---- shapes and past lives ------------------------------------------------------------------------------------------
    public RaceShapes? Shapes { get; set; }
    /// <summary>Uses of skills from past lives, at a mastery, each time it can. Never a Soul skill.</summary>
    public RaceBorrowsPast? BorrowsPast { get; set; }

    // ---- work and ways ---------------------------------------------------------------------------------------------------
    /// <summary>Pieces that it gets besides from what it takes apart, never more than went in. It can take apart wrecks in the land too.</summary>
    public int SalvagesMore { get; set; }
    /// <summary>Gear it made is better for each of its life levels, while it wears it.</summary>
    public RaceOwnGear? OwnGear { get; set; }
    /// <summary>A weapon it forges comes with one rune that it knows, in one of its places.</summary>
    public bool ForgesRunes { get; set; }
    /// <summary>Golems of these materials without the skill for it, as good as Rough ones.</summary>
    public string[] BuildsGolems { get; set; } = [];
    /// <summary>It walks through deep water, in armor too.</summary>
    public bool Wades { get; set; }
    public bool NoFallHarm { get; set; }
    /// <summary>Training magic and Will together costs it nothing.</summary>
    public bool NoDivided { get; set; }
}

/// <summary>After so long without a step. The share of the flow of motes is <see cref="MotesInPeace"/> outside a fight, if that is more.</summary>
public sealed class RaceStillness { public double AfterSeconds { get; set; } public double WillPerSecond { get; set; } public double MotesFaster { get; set; } public double MotesInPeace { get; set; } public double HealthPerSecond { get; set; } }
public sealed class RaceMissed { public double AfterSeconds { get; set; } public int Every { get; set; } }
public sealed class RaceAlliesFree { public double Meters { get; set; } public string[] Statuses { get; set; } = []; }
public sealed class RaceSharesHarm { public double Share { get; set; } public double Meters { get; set; } }
/// <summary>Never its bearer, and each ally once in so many seconds.</summary>
public sealed class RaceGivesWill { public double Meters { get; set; } public double Will { get; set; } public double WaitSeconds { get; set; } }
/// <summary>It stands for a while and works on whoever is near it. Its bearer picks one of the spirits, as a battle state. Or its power heals the allies near it, shared among them. Or it weakens the foes there instead.</summary>
public sealed class RaceTotem { public double Meters { get; set; } public double Seconds { get; set; } public Dictionary<string, RaceTotemSpirit> Spirits { get; set; } = []; public bool Heals { get; set; } public string? OrStatus { get; set; } }
public sealed class RaceTotemSpirit { public double Deals { get; set; } public double Takes { get; set; } public double Moves { get; set; } }
/// <summary>Companions, golems and followers near it move and strike faster.</summary>
public sealed class RaceDrums { public double Meters { get; set; } public double Seconds { get; set; } public double More { get; set; } }
public sealed class RaceMendsPerHelper { public double PerSecond { get; set; } public double Most { get; set; } public double Meters { get; set; } }
/// <summary>A circle. This share of its power heals allies in it, and the rest burns foes of this kind. For whoever it burns it is consecrated ground.</summary>
public sealed class RaceHallows { public double Meters { get; set; } public double Seconds { get; set; } public double Heals { get; set; } public string Burns { get; set; } = ""; }
public sealed class RaceBlesses { public double Shield { get; set; } public double Seconds { get; set; } }
public sealed class RaceCheapens { public double Share { get; set; } public double Seconds { get; set; } }
public sealed class RaceArmorTimes { public string Against { get; set; } = ""; public double Times { get; set; } }
public sealed class RacePrimal { public double Seconds { get; set; } public double Blows { get; set; } public double Moves { get; set; } }
public sealed class RaceWears { public double Per { get; set; } public double Most { get; set; } }
public sealed class RaceSpreads { public double Meters { get; set; } public string[] Statuses { get; set; } = []; }
/// <summary>Power each second for whoever stands in it.</summary>
public sealed class RaceLeaves { public double Meters { get; set; } public double Seconds { get; set; } public string Status { get; set; } = ""; public double Power { get; set; } }
public sealed class RaceVanishesBelow { public double Below { get; set; } public double Seconds { get; set; } }
public sealed class RaceRests { public double Seconds { get; set; } public double WaitSeconds { get; set; } }
public sealed class RaceMirrorsSpells { public int Every { get; set; } public double Power { get; set; } public double Meters { get; set; } }
public sealed class RaceWatches { public int Places { get; set; } public double Days { get; set; } public double Meters { get; set; } }
/// <summary>The choice can change once in so many in-game days.</summary>
public sealed class RaceSilverWord { public double Share { get; set; } public double Days { get; set; } }
/// <summary>Shapes of kinds it has absorbed: how many it keeps, of which tiers, whether they speak, and how often it can change in a fight. 0: never in a fight. A shape has the looks, the size and the way to strike, and beasts and people take it for one. Health and power stay its own, and it never flies.</summary>
public sealed class RaceShapes { public int Count { get; set; } public string[] Tiers { get; set; } = []; public bool Speak { get; set; } public double InFightSeconds { get; set; } }
public sealed class RaceBorrowsPast { public int Uses { get; set; } public int Mastery { get; set; } }
public sealed class RaceOwnGear { public double PerLevel { get; set; } public double Most { get; set; } }
