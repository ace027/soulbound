using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// The vertical slice so far: six races, part of the Sunfields, eight kinds of creatures, a dungeon under the old ruin, Parry to earn, birthrights and titles, and death and rebirth.
/// The soul is kept between sessions: see Saving.cs.
/// Test modes, after "--" on the command line: "--play=SECONDS" lets the bot play and prints a report; "--shots=FOLDER" saves pictures; "--model=FOLDER" saves close pictures of the Human from all sides; "--controls" presses every key and button and says what happened. "--careless" makes the bot forget to guard. "--rescue" lets a call for help be answered. "--death-shots=FOLDER" saves pictures from a fall to the next life. "--hour=22.5" starts the world at another time of day. "--magic" learns and throws every spell. "--items" tries things, and "--weapon=KIND" gives a test start another weapon: see ItemTrials.cs. "--trained" starts the first life with the skills the slice teaches, and "--spells" with the three bolts as well. "--soul-light" turns on the soul light and the look that comes with it, which are on trial; L puts them away to compare, and K tries on other lights. "--soul-trial=FOLDER" checks it, and "--souls=FOLDER" saves pictures of it. "--no-freeze" leaves out the short stop when a blow lands, to compare, and "--freezes" tries it with every kind of blow. "--race=ID" starts as a race and "--races" tries every race. "--ready" starts at the gate to the next form, with what its branches ask for, "--evolutions" tries every evolution and "--evolution-shots=FOLDER" saves pictures of them. "--clip=NAME" plays a staged shot for a video. "--gift=ID" starts with a birthright, "--gifts" tries every birthright and "--birth-shots=FOLDER" saves pictures of the first birth. "--map=FILE" writes down what a server has to know: see MapWriter.cs. "--join=ADDRESS" plays with somebody else: see Together.cs. "--tour" and "--walk" are explained in <see cref="Tour"/>.
/// </summary>
public partial class Main : Node3D
{
    private static readonly Vector3[] Herd = [new(-15, 0, 25), new(13, 0, 31), new(27, 0, 11), new(-31, 0, 6), new(2, 0, 53), new(-24, 0, -30), new(22, 0, -34)];
    /// <summary>Who else lives in the open. The Knight and the Slayer are far beyond a new soul, so they stand far from the wayshrine.</summary>
    private static readonly (Kind Kind, float X, float Z)[] Wilds = [(Kind.Raider, -150, 80), (Kind.Raider, -153, 84), (Kind.Raider, -147, 85), (Kind.Bandit, 128, 154), (Kind.Bandit, 132, 151), (Kind.Knight, 150, 244), (Kind.Slayer, -95, 420)];
    /// <summary>Where a new life stands, beside the wayshrine at (0, 0).</summary>
    private static readonly Vector3 StartAt = new(1, 0, 8.6f);
    private static readonly Vector3 MageAt = new(9, 0, 282);
    private readonly List<Creature> _creatures = [];
    private Dungeon _dungeon = null!;
    private float _travel = -1;
    private World _world = null!;
    private Player _player = null!;
    private CameraRig _camera = null!;
    private Effects _effects = null!;
    private Hud _hud = null!;
    private LiveCombat _fight = null!;
    private ContentSet _content = null!;
    private readonly Dictionary<string, Texture2D> _portraits = [];
    private string _race = "human";
    private SoulRecord _soul = new();
    private Random _chance = null!;
    private FallenScreen? _fallen;
    private DriftScreen? _drift;
    private FirstBirthScreen? _first;
    private Gifts _gifts = null!;
    private Places _places = null!;
    private EvolutionScreen? _tree;
    private Transformation? _change;
    private int _toldStage;
    private bool _rescue;
    private string? _deathShots;
    private float _idle;
    private double _botGiftAt = 2;
    private Bot? _bot;
    private string? _skillShots, _shots, _turntable, _tour, _fightShots, _birthShots, _raceShots, _evolutionShots, _spellShots;
    private Delve? _delve;
    private bool _tryControls, _tryGifts, _tryRaces, _tryEvolutions, _tryMagic, _tryFreezes, _held, _inTown;
    private double _playFor, _played;
    private int _seed = 7;
    private readonly List<double> _frames = [];
    private int _fights, _won, _falls, _skillsUsed;
    private bool _soulLight, _souls, _trained, _filming, _spells;
    private readonly Dictionary<BlowOutcome, int> _blows = new();

    public override void _Ready()
    {
        GetTree().AutoAcceptQuit = false;   // _Notification closes the game instead
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--studio=")) is { } studio) { SetProcess(false); SetProcessUnhandledInput(false); Studio.Take(this, studio[9..]); return; }
        // Godot lets a gamepad move between buttons, but gives it none to press them with.
        if (!InputMap.ActionGetEvents("ui_accept").Any(e => e is InputEventJoypadButton)) InputMap.ActionAddEvent("ui_accept", new InputEventJoypadButton { ButtonIndex = JoyButton.A, Device = -1 });
        double? hour = null; string? meet = null, gift = null, race = null, clip = null; var ready = false;
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--play=")) { _playFor = double.Parse(arg[7..], System.Globalization.CultureInfo.InvariantCulture); if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--seed="))?[7..] is { } dice) _seed = int.Parse(dice); _bot = new Bot((ulong)_seed, OS.GetCmdlineUserArgs().Contains("--careless"), OS.GetCmdlineUserArgs().Contains("--good")); }
            if (arg == "--rescue") _rescue = true;
            if (arg.StartsWith("--death-shots=")) { _deathShots = arg[14..]; _bot = new Bot(7, careless: true); }
            if (arg == "--controls") _tryControls = true;
            if (arg.StartsWith("--shots=")) _shots = arg[8..];
            if (arg.StartsWith("--model=")) _shots = _turntable = arg[8..];
            if (arg.StartsWith("--tour=")) _tour = arg[7..];
            if (arg == "--walk") _tour = "";
            if (arg.StartsWith("--meet=")) meet = arg[7..];
            if (arg.StartsWith("--fights=")) _fightShots = arg[9..];
            if (arg.StartsWith("--gift=")) gift = arg[7..];
            if (arg.StartsWith("--race=")) race = _race = arg[7..];
            if (arg == "--gifts") _tryGifts = true;
            if (arg.StartsWith("--skill-shots=")) { _skillShots = arg[14..]; _trained = _tryGifts = true; }
            if (arg == "--trained") _trained = true;
            if (arg == "--spells") _trained = _spells = true;
            if (arg.StartsWith("--race-shots=")) { _raceShots = arg[13..]; _tryGifts = true; }
            if (arg == "--races") _tryGifts = _tryRaces = true;
            if (arg == "--water") _tryGifts = _tryWater = true;
            if (arg.StartsWith("--water-shots=")) { _waterShots = arg[14..]; _tryGifts = _tryWater = true; }
            if (arg.StartsWith("--danger=")) _bring = arg[9..];
            if (arg == "--worlds") _worlds = true; if (arg == "--lives") _tryGifts = _tryLives = _worlds = true; if (arg == "--places") _tryGifts = _tryPlaces = _worlds = true; if (arg.StartsWith("--map-shots=")) { _mapShots = arg[12..]; _tryGifts = _tryPlaces = _worlds = true; } if (arg == "--towns" || arg.StartsWith("--town-shots=")) { _tryGifts = _tryTowns = _worlds = true; if (arg.Length > 13) _townShots = arg[13..]; } if (arg == "--folk" || arg.StartsWith("--folk-shots=")) { _tryGifts = _tryFolk = _worlds = true; if (arg.Length > 13) _folkShots = arg[13..]; } if (arg == "--bosses" || arg.StartsWith("--bosses=")) { _tryGifts = _worlds = true; _tryBosses = arg.Length > 9 ? arg[9..] : _tryBosses ?? ""; } if (arg.StartsWith("--boss-shots=")) { _tryGifts = _worlds = true; _tryBosses ??= ""; _bossShots = arg[13..]; } if (arg == "--boats" || arg.StartsWith("--boat-shots=")) { _tryGifts = _tryBoats = _worlds = true; if (arg.Length > 13) _boatShots = arg[13..]; } if (arg == "--underdeep" || arg.StartsWith("--underdeep-shots=")) { _tryGifts = _tryDeep = _worlds = true; if (arg.Length > 18) _deepShots = arg[18..]; } if (arg == "--dungeons" || arg.StartsWith("--dungeon-shots=")) { _tryGifts = _tryDens = _worlds = true; if (arg.Length > 16) _denShots = arg[16..]; } if (arg == "--wild") _tryGifts = _tryWild = _worlds = true; if (arg == "--duels" || arg.StartsWith("--duels=")) { _tryGifts = true; _duels = arg.Length > 8 ? arg[8..] : ""; } if (arg == "--den-fights" || arg.StartsWith("--den-fights=")) { _denFights = arg.Length > 13 ? arg[13..] : ""; _tryGifts = _worlds = true; } if (arg == "--rooms" || arg.StartsWith("--rooms=")) { if (arg.Length > 8) _roomLuck = ulong.Parse(arg[8..]); _tryGifts = _tryRooms = _worlds = true; } if (arg.StartsWith("--room-shots=")) { _roomShots = arg[13..]; _tryGifts = _tryRooms = _worlds = true; }
            if (arg.StartsWith("--early=")) { _tryGifts = _worlds = true; _early = double.Parse(arg[8..], System.Globalization.CultureInfo.InvariantCulture); }
            if (arg.StartsWith("--journey=")) { _tryGifts = true; _journey = double.Parse(arg[10..], System.Globalization.CultureInfo.InvariantCulture); }
            if (arg is "--wide" || arg.StartsWith("--wide-shots=")) _tryGifts = _tryWide = true;
            if (arg == "--golem-work") _tryGifts = _tryGolems = true; if (arg.StartsWith("--golem-shots=")) { _golemShots = arg[14..]; _tryGifts = _tryGolems = true; }
            if (arg == "--taming") _tryGifts = _tryTaming = true;
            if (arg.StartsWith("--taming-shots=")) { _tamingShots = arg[15..]; _tryGifts = _tryTaming = true; }
            if (arg.StartsWith("--golems=")) _withGolems = int.Parse(arg[9..]);
            if (arg.StartsWith("--companions=")) _withBeasts = int.Parse(arg[13..]);
            if (arg == "--dangers") _tryGifts = _tryDangers = true;
            if (arg == "--race-senses") _tryGifts = _tryRaceSenses = _worlds = true; if (arg.StartsWith("--race-senses-shots=")) { _raceSenseShots = arg[20..]; _tryGifts = _tryRaceSenses = _worlds = true; }
            if (arg == "--ways") _tryGifts = _tryWays = _worlds = true; if (arg.StartsWith("--ways-shots=")) { _wayShots = arg[13..]; _tryGifts = _tryWays = _worlds = true; }
            if (arg == "--homes") _tryGifts = _tryHomes = true; if (arg.StartsWith("--home-shots=")) { _homeShots = arg[13..]; _tryGifts = _tryHomes = true; }
            if (arg == "--oaths") _tryGifts = _tryOaths = true; if (arg.StartsWith("--oath-shots=")) { _oathShots = arg[13..]; _tryGifts = _tryOaths = true; }
            if (arg == "--senses") _tryGifts = _trySenses = true;
            if (arg.StartsWith("--senses-shots=")) { _senseShots = arg[15..]; _tryGifts = _trySenses = true; }
            if (arg.StartsWith("--dangers-shots=")) { _dangerShots = arg[16..]; _tryGifts = _tryDangers = true; }
            if (arg == "--moving") _tryGifts = _tryMoving = true;
            if (arg.StartsWith("--moving-shots=")) { _movingShots = arg[15..]; _tryGifts = _tryMoving = true; }
            if (arg == "--mending") _tryGifts = _tryMending = true;
            if (arg == "--growth") _tryGifts = _tryGrowth = true;
            if (arg.StartsWith("--growth-shots=")) { _growthShots = arg[15..]; _tryGifts = _tryGrowth = true; }
            if (arg.StartsWith("--mending-shots=")) { _mendingShots = arg[16..]; _tryGifts = _tryMending = true; }
            if (arg == "--enchanting") _tryGifts = _tryEnchanting = true; if (arg == "--runes") _tryGifts = _tryRunes = true; if (arg == "--will") _tryGifts = _tryWill = true; if (arg == "--heavy") _tryGifts = _tryHeavy = true; if (arg.StartsWith("--heavy-shots=")) { _heavyShots = arg["--heavy-shots=".Length..]; _tryGifts = _tryHeavy = true; } if (arg == "--actives") _tryGifts = _tryActives = true; if (arg.StartsWith("--active-shots=")) { _activeShots = arg[15..]; _tryGifts = _tryActives = true; } if (arg == "--casting") _tryGifts = _tryCasting = true; if (arg.StartsWith("--cast-shots=")) { _castShots = arg[13..]; _tryGifts = _tryCasting = true; } if (arg.StartsWith("--will-shots=")) { _willShots = arg[13..]; _tryGifts = _tryWill = true; } if (arg.StartsWith("--runes-shots=")) { _runeShots = arg[14..]; _tryGifts = _tryRunes = true; } if (arg.StartsWith("--enchanting-shots=")) { _enchantingShots = arg[19..]; _tryGifts = _tryEnchanting = true; }
            if (arg == "--items") _tryGifts = _tryItems = true;
            if (arg == "--traps") _tryGifts = _tryTraps = true;
            if (arg == "--crafts") _tryGifts = _tryCrafts = true;
            if (arg.StartsWith("--trap-shots=")) { _trapShots = arg[13..]; _tryGifts = _tryTraps = true; }
            if (arg == "--no-snares") _noSnares = true;
            if (arg == "--speaking") _tryGifts = _trySpeaking = true; if (arg.StartsWith("--speaking-shots=")) { _speakShots = arg[17..]; _tryGifts = _trySpeaking = true; }
            if (arg == "--people") _tryGifts = _tryPeople = true;
            if (arg == "--amends") _tryGifts = _tryAmends = true;
            if (arg.StartsWith("--amend-shots=")) { _amendShots = arg[14..]; _tryGifts = _tryAmends = true; }
            if (arg == "--attacks") _tryGifts = _tryAttacks = true;
            if (arg.StartsWith("--attack-shots=")) { _attackShots = arg[15..]; _tryGifts = _tryAttacks = true; }
            if (arg == "--thefts" || arg.StartsWith("--steal-hours=")) _tryGifts = _tryThefts = true;
            if (arg.StartsWith("--theft-shots=")) { _theftShots = arg[14..]; _tryGifts = _tryThefts = true; }
            if (arg == "--quests") _tryGifts = _tryQuests = true;
            if (arg == "--town-raids") _tryGifts = _tryTownRaids = _worlds = true;
            if (arg == "--bounties") _tryGifts = _tryBounties = _worlds = true;
            if (arg == "--town-quests") _tryGifts = _tryTownQuests = _worlds = true; if (arg.StartsWith("--town-quest-shots=")) { _tryGifts = _tryTownQuests = _worlds = true; _townQuestShots = arg[19..]; }
            if (arg.StartsWith("--quest-shots=")) { _questShots = arg[14..]; _tryGifts = _tryQuests = true; }
            if (arg == "--crafting" || arg.StartsWith("--gather-hours=")) _tryGifts = _tryCrafting = true;
            if (arg.StartsWith("--crafting-shots=")) { _craftingShots = arg[17..]; _tryGifts = _tryCrafting = true; }
            if (arg.StartsWith("--people-shots=")) { _peopleShots = arg[15..]; _tryGifts = _tryPeople = true; }
            if (arg.StartsWith("--item-shots=")) { _itemShots = arg[13..]; _tryGifts = _tryItems = true; }
            if (arg == "--magic") _tryGifts = _tryMagic = true;
            if (arg.StartsWith("--spell-shots=")) { _spellShots = arg[14..]; _tryGifts = _trained = _spells = true; }
            if (arg == "--freezes") _tryGifts = _tryFreezes = _trained = _spells = true;
            if (arg == "--techniques") _tryGifts = _tryTechniques = true;
            if (arg.StartsWith("--technique-shots=")) { _techniqueShots = arg[18..]; _tryGifts = _tryTechniques = true; }
            if (arg.StartsWith("--knows=")) _knows = arg[8..].Split(',');
            if (arg == "--ready") ready = true;
            if (arg.StartsWith("--souls=")) { _tour = arg[8..]; _souls = _soulLight = SquareLook.Wide = true; }
            if (arg.StartsWith("--soul-trial=")) { _soulTrial = arg[13..]; _tryGifts = _soulLight = SquareLook.Wide = true; }
            if (arg == "--soul-light") _soulLight = SquareLook.Wide = true;
            if (arg == "--evolutions") _tryGifts = _tryEvolutions = true;
            if (arg.StartsWith("--evolution-shots=")) { _evolutionShots = arg[18..]; _tryGifts = true; }
            if (arg.StartsWith("--birth-shots=")) _birthShots = arg[14..];
            if (arg.StartsWith("--clip=")) { clip = arg[7..]; _filming = _tryGifts = _trained = true; }
            if (arg == "--delve") { var said = OS.GetCmdlineUserArgs(); _seed = int.Parse(said.FirstOrDefault(a => a.StartsWith("--seed="))?[7..] ?? "7"); _delve = new Delve(said.Contains("--unaided"), said.Contains("--tended")); _bot = new Bot((ulong)_seed, said.Contains("--careless"), said.Contains("--good"), said.Contains("--sneaks"), said.Contains("--plain"), said.Contains("--reacts"), said.Contains("--cuts")); _playFor = 1500; }
            if (arg.StartsWith("--hour=")) hour = double.Parse(arg[7..], System.Globalization.CultureInfo.InvariantCulture);
        }
        _content = ContentSet.Load(DataFolder()); Body.Report(_content);
        _chance = new Random(_bot is null && _shots is null && _tour is null && !_tryGifts && _birthShots is null ? System.Environment.TickCount : _seed);
        var wide = Asked("--world") is { } seeded ? new WideLand(_content, ulong.Parse(seeded, System.Globalization.CultureInfo.InvariantCulture)) : null;
        AddChild(_world = new World { Wide = wide, Days = _content.Config.Assumed.LiveWorld, Age = hour is { } h ? WorldClock.AgeAt(_content.Config.Assumed.LiveWorld, h) : 0 }); AddChild(_effects = new Effects()); AddChild(_camera = new CameraRig()); if (wide is not null) _camera.Sight = 3600;
        if (Asked("--gate") is { } gate) { BeginSigningIn(gate); return; }
        if (clip?.StartsWith("two-") == true) { TakePair(clip); return; }
        if (Asked("--join") is { } server) { BeginTogether(server); return; }
        AddChild(_dungeon = new Dungeon()); _dungeon.Setup(_world, _effects); BeginGround();
        // Only a played game begins with the first birth. The other test modes start as a Human who holds what "--gift" says, or nothing.
        var played = _bot is null && _shots is null && _tour is null && _fightShots is null && meet is null && gift is null && race is null && !ready && !_tryGifts && _birthShots is null && Asked("--map") is null;
        if (Asked("--save") is not null || OwnSoul) BeginSaved(gift);
        else if (_birthShots is not null || played) EnterFirstBirth();
        else { BeginLife(Awake(Holding(gift))); if (ready) MakeReady(); }
        if (Asked("--map") is { } map) { SetProcess(false); WriteMap(map); return; }
        if (meet is not null) Meet(meet);
        else if (_delve is not null) Stand(_dungeon.Door + new Vector3(0, 0, 4).Rotated(Vector3.Up, _dungeon.DoorYaw), _dungeon.DoorYaw + Mathf.Pi);
        if (_tryControls) { _held = true; TryControls(); }
        else if (Asked("--saving") is { } step) TrySaving(step);
        else if (_first is not null || _start is not null) Hold(false);
        else if (_bot is null && _shots is null && _tour is null && _fightShots is null && !_tryGifts) Hold(true);
        else DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        if (_turntable is not null) TakeTurntable(); else if (_shots is not null) TakeShots();
        if (_deathShots is not null) TakeDeathShots();
        if (_fightShots is not null) TakeFightShots();
        if (clip is not null) TakeClip(clip); else if (_skillShots is not null) TakeSkillShots(); else if (_tryGrowth) TryGrowth(); else if (_tryRaceSenses) TryRaceSenses(); else if (_tryEnchanting) TryEnchanting(); else if (_tryRunes) TryRunes(); else if (_tryGolems) TryGolems(); else if (_tryWill) TryWill(); else if (_tryHeavy) TryHeavy(); else if (_tryActives) TryActives(); else if (_tryCasting) TryCasting(); else if (_trySenses) TrySenses(); else if (_tryWays) TryWays(); else if (_trySpeaking) TrySpeaking(); else if (_tryOaths) TryOaths(); else if (_tryHomes) TryHomes(); else if (_early > 0) TryEarly(); else if (_soulTrial is not null) TrySoulLight(); else if (_tryTraps) TryTraps(); else if (_tryCrafts) TryCrafts(); else if (_tryWide) TryWide(); else if (_journey > 0) TryJourney(); else if (_tryWild) TryWild(); else if (_tryPlaces) TryPlaces(); else if (_tryTowns) TryTowns(); else if (_tryBounties) TryBounties(); else if (_tryTownRaids) TryTownRaids(); else if (_tryTownQuests) TryTownQuests(); else if (_tryFolk) TryFolk(); else if (_tryDens) TryDens(); else if (_tryRooms) TryRooms(); else if (_denFights is not null) TryDenFights(); else if (_tryDeep) TryDeep(); else if (_tryBoats) TryBoats(); else if (_tryBosses is not null) TryBosses(); else if (_duels is not null) TryDuels(); else if (_tryLives) TryLives(); else if (_tryItems) TryItems(); else if (_tryMending) TryMending(); else if (_tryPeople) TryPeople(); else if (_tryAmends) TryAmends(); else if (_tryThefts) TryThefts(); else if (_tryAttacks) TryAttacks(); else if (_tryQuests) TryQuests(); else if (_tryMoving) TryMoving(); else if (_tryDangers) TryDangers(); else if (_tryWater) TryWater(); else if (_tryCrafting) TryCrafting(); else if (_tryTaming) TryTaming(); else if (_tryMagic) TryMagic(); else if (_tryTechniques) TryTechniques(); else if (_tryFreezes) TryFreezes(); else if (_spellShots is not null) TakeSpellShots(); else if (_tryRaces) TryRaces(); else if (_tryEvolutions) TryEvolutions(); else if (_evolutionShots is not null) TakeEvolutionShots(); else if (_raceShots is not null) TakeRaceShots(); else if (_tryGifts) TryGifts();
        if (_birthShots is not null) TakeBirthShots();
        if (_tour is "") Tour.Walk(this, _world, _player, _creatures, _fight); else if (_souls) SoulShots.Take(this, _world, _player, _camera, _hud, _dungeon, _tour!); else if (_tour is not null) Tour.Take(this, _world, _player, _camera, _hud, _dungeon, _tour);
    }

    /// <summary>Put a new life into the world at the wayshrine. The creatures are new, but the world itself goes on: its day and weather never start over.</summary>
    /// <param name="again">The life was saved, and goes on. <see cref="PutBack"/> then puts everything where it was.</param>
    private void BeginLife(LifeState life, bool again = false)
    {
        if (_soul.Lives == 0 && !again) { if (_trained) Train(life); if (_delve is not null && Asked("--form") is { } form) BecomeForDungeon(life, form); if (_spells) TrainSpells(life); foreach (var id in _knows) if (id.StartsWith("will-rank:")) WillArts.Train(life, int.Parse(id[10..])); else if (id.StartsWith("magic-rank:")) WillArts.Train(life, int.Parse(id[11..]), "magic"); else if (id.StartsWith("carry:")) life.Will.Carries[id.Split('=')[0][6..]] = id.Split('=')[1]; else if (id.StartsWith("will:")) life.BarOrder.Add(id); else if (id.StartsWith("first:")) { Teach(life, id[6..]); life.BarOrder.Insert(0, id[6..]); } else Teach(life, id); }
        BeginDens(); foreach (var old in _creatures) old.QueueFree();
        _creatures.Clear(); DropLairs(); _player?.QueueFree(); _hud?.QueueFree(); foreach (var b in _beasts) b.QueueFree(); _beasts.Clear(); _steed?.QueueFree(); _steed = null; _gifts?.QueueFree(); _places?.QueueFree(); _toldStage = 0;
        // Critical hits and the land's dangers have dice of their own, begun from the first ones without throwing them.
        var from = Luck; SettleIn(life);
        if (!again || _world.Wide is null || life.World!.Moved) life.CurrentRegion = "sunfields"; life.VisitedRegions.Add("sunfields");   // only now is it known which world this is
        _fight = new LiveCombat(_content, life, Areas.Region(_content, life.CurrentRegion), _even ?? _chance, _even is null ? new SavedLuck(from * 31 + 7) : null, new SavedLuck(from * 37 + 11));
        var body = Body.Of(_content, life.Race);
        AddChild(_player = new Player()); _player.Setup(_world, _fight, _effects, body, () => _tried ?? SoulLight.Of(_content, _soul, life)); _player.Aura.Shown = SquareLook.Wide; _camera.Eye = 1.25f * body.Tall; _player.Place(_world.Shrines[0] + StartAt, 0.1f); _player.Creatures = _creatures; _player.Struck += OnStruck; _player.StruckHard += OnStruckHard; _player.Cried += OnCried; _player.Shouted += OnShouted; _player.Refused += OnRefused; _player.Charged += OnCharged; _player.Moved += () => _camera.Snap(_player.Position, _world); _inTown = false;
        Vector3 Stray(Vector3 home) => _soul.Lives == 0 ? home : home + new Vector3(_chance.NextSingle() * 14 - 7, 0, _chance.NextSingle() * 14 - 7);   // a new turning is never quite the same
        foreach (var at in Herd) Spawn(Kind.Boar, _world.Clear(Stray(at), 1.2f));
        foreach (var (kind, x, z) in Wilds) Spawn(kind, _world.Clear(Stray(new Vector3(x, 0, z)), 1));
        // This one stands on the town's paving, which the physics engine only knows about after its first step.
        Spawn(Kind.Battlemage, MageAt with { Y = _world.Height(MageAt.X, MageAt.Z) + 0.1f }, Mathf.Pi);
        _dungeon.Fill((kind, at, yaw, room) => Spawn(kind, at, yaw, room)); _dungeon.Visible = false; _world.Below = null; _travel = -1; _behind = null;
        _camera.Yaw = 0.1f; _camera.Pitch = -0.20f; _camera.Snap(_player.Position, _world);
        AddChild(_hud = new Hud()); _hud.Setup(_content, life, Portrait(body));
        AddChild(_gifts = new Gifts()); _gifts.Setup(_world, _fight, _effects, _player, _camera, _hud, _creatures);
        BeginMagic(); BeginTechniques(); BeginCasting(); BeginMending(); BeginMoving(); BeginDangers(); BeginWater(); BeginThings(life); BeginWork(); BeginBeasts(again); BeginTraps(); BeginWays(); BeginOaths(); BeginHomes();
        AddChild(_places = new Places()); _places.Setup(_world, _fight, _effects); BeginFolk(); BeginStanding(life); BeginAmends(); BeginAttacks(); BeginTheft(); BeginMercy(); BeginWords(); BeginTreating(); BeginQuests(); BeginWild(); BeginBounties(); BeginWhere();
        if (life.Birthright is { } born && !again) _hud.BornHolding(born.Id);
        if (_trained && !_filming) _hud.TestStart();
    }

    /// <summary>"--trained": a test start, not part of the game. The first life already knows what fighting in the Sunfields teaches, at about the level that takes. Nothing is saved, so it ends with the program.</summary>
    private static void Train(LifeState life)
    {
        foreach (var id in new[] { "parry", "power_strike", "battle_cry" }) if (!life.Skills.ContainsKey(id)) life.Skills[id] = new SkillState { Id = id, LastUsedMinute = life.ClockMinutes };
        LifeEngine.GainXp(life, Formulas.XpToReachFormLevel(life.Content.Config.Spec.Levels, TrainedLevel) - life.FormXp); life.Hp = LifeEngine.Derive(life).MaxHp;
    }

    private const int TrainedLevel = 6;

    /// <summary>"--awake": its birthright has its stronger form from the start.</summary>
    private static LifeState Awake(LifeState life) { if (life.Birthright is { } born && OS.GetCmdlineUserArgs().Contains("--awake")) { born.Level = 10; born.Points = 1000; life.GiftRecord.Awakened = true; } return life; }

    private LifeState Holding(string? birthright)
    {
        var life = LifeEngine.Create(_content, _content.Races[_race], 0);
        if (birthright is not null) life.Birthright = _content.Birthrights[birthright].Playable || OS.GetCmdlineUserArgs().Contains("--measure") ? new BirthrightState { Id = birthright } : throw new ArgumentException($"{birthright} does nothing in the slice yet.");
        return life;
    }

    private Creature Spawn(Kind kind, Vector3 at, float yaw = 0, int room = -1, WorldGroup? of = null, int nth = 0, Den? den = null, int level = 1, ulong? seed = null)
    {
        var c = new Creature { Attacked = OnAttacked, Released = OnReleased, Others = _creatures, Beasts = _beasts, Mauled = OnMauled, Warned = w => _hud.Notice("warned", _content.Name("creature", w.Kind.Id)), Wondered = w => _hud.Notice("wary", _content.Name("creature", w.Kind.Id)), Betrayed = OnBetrayed, Sprung = OnSprung }; AddChild(c);
        var numbers = _content.Config.Assumed.LiveCreatures; if (room >= 0 && den is null) level = kind.KeepsRoom ? numbers.GuardianLevel : numbers.RoomLevels[room];
        c.Setup(kind, _world, _fight, _effects, _player, at, yaw, seed ?? (of is null ? (ulong)(_creatures.Count + 1 + _soul.Lives * 100) : (ulong)of.Number * 8 + (ulong)nth + 100000), room < 0 ? null : den ?? (Soulbound.World.IDen)_dungeon, room, of?.Level ?? level, of?.Number ?? -1); _creatures.Add(c);
        return c;
    }

    /// <summary>Start beside one kind of creature, angry or not, to test its fight.</summary>
    private void Meet(string id) { var foe = _creatures.Find(c => c.Kind.Id == id && c.Room < 0) ?? throw new ArgumentException($"No {id} lives in the open."); Stand(foe.Position + new Vector3(0, 0, -7), 0); if (!foe.Hostile) foe.Provoke(); }

    /// <summary>The game's data: next to the program in a finished build, in the repository while developing.</summary>
    private static string DataFolder()
    {
        var beside = Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath()) ?? "", "data");
        return File.Exists(Path.Combine(beside, "config.json")) ? beside : ProjectSettings.GlobalizePath("res://../../data");
    }

    public override void _Notification(int what) { if (what == NotificationWMCloseRequest) Callable.From(Leave).CallDeferred(); }   // Godot is still telling everyone, and what is asked can only be shown after that

    /// <summary>Clear up before the game closes. Otherwise the clean-up thread can still be freeing old meshes while Godot shuts C# down, which now and then crashes the closing game. No other clean-up may begin after that one, because land is still being worked out beside the game.</summary>
    public override void _ExitTree() { _store?.Dispose(); Actor.ForgetScenes(); GC.Collect(); GC.WaitForPendingFinalizers(); try { GC.TryStartNoGCRegion(128 << 20); } catch (Exception e) when (e is InvalidOperationException or ArgumentOutOfRangeException) { } }

    public override void _Process(double delta)
    {
        if (_door is not null) { StepSigningIn(delta); return; }
        if (_line is not null) { StepTogether(delta); return; }
        if (_resuming is { } saved) { if (Engine.GetPhysicsFrames() < _resumeAt) return; PutBack(saved); if (_drift is not null) _played += delta; return; }   // the Drift is entered in the middle of a step, so that step still counts
        if (_shots is null && _deathShots is null && _tour is null && _fightShots is null && !_tryGifts && _birthShots is null) Tick((float)Math.Min(delta, 0.05), _bot is null ? Read() : _delve is not null ? _delve.Think(_bot, _player, _creatures, _dungeon, _fight) : _bot.Think(_player, _creatures, _fight), delta);
        if (_delve is { Done: true } or { Stuck: true }) { Report(); Closing.Quit(GetTree(), _delve.Done ? 0 : 1); return; }
        if (_bot is not null) _played += delta;
        KeepUp(delta); if (_crashAt < _played) OS.Kill(OS.GetProcessId());
        if (_bot is null || _shots is not null || _deathShots is not null) return;
        if (_played > 3) _frames.Add(delta);
        if (_played >= _playFor) { Report(); if (_store is not null) GD.Print($"All of it: {Told()}"); Leave(); }
        else if (_played >= _leaveAt) { _leaveAt = double.PositiveInfinity; Leave(); }
    }

    /// <param name="real">Seconds that really passed. A slow frame may shorten a step of the fight, but never the hour a fallen soul has.</param>
    private void Tick(float dt, Intent want, double? real = null)
    {
        if (_asking is not null) { _askText.Text = _askWords(); if (_fallen is null) return; }
        if (_start is not null) { _start.Step(dt); return; }
        if (_first is not null) { _first.Step(dt); return; }
        if (_arming is not null) { _arming.Step(dt); return; }
        if (_drift is not null) { _drift.Step(dt); if (_drift is not null && _bot is not null && _deathShots is null) DriftForTheBot(dt); return; }
        if (_tree is not null || _change is not null) { StepEvolution(dt); return; }
        _world.Far?.Catch(_player); _towns.Step(dt, _player.Position, _world.Night, _world.Below is not null); if (Arriving(dt)) return;
        if (DenSettles || StandsStill(dt, want)) return; want = WatchPlacing(want);
        if (_bot is not null && _fight.CanEvolve) want.Evolve = MayEvolve;
        if (_weaving is not null) { _weaving.Step(dt); return; }
        if (_techniques is not null) { _techniques.Step(dt); return; }
        if (want.Weave) { if (_willLast) OpenTechniques(); else OpenWeaving(); if (_weaving is not null || _techniques is not null) return; }
        if (_skills is not null) { _skills.Step(dt); return; }
        if (want.Arrange) { OpenSkills(); if (_skills is not null) return; }
        if (_bag is not null) { _bag.Step(dt); return; }
        if (want.Bag) { OpenBag(); if (_bag is not null) return; }
        if (_talk is not null) { _talk.Step(dt); return; }
        if (_quests is not null || _map is not null || _vowing is not null || _homePage is not null) return;
        if (_tending is not null) { _tending.Step(dt); return; }
        if (want.Beasts) { OpenBeasts(); if (_tending is not null) return; }
        if (Sails(dt)) return;
        if (want.Ride) CallMount();
        if (_enchant is not null) { _enchant.Step(dt); want = new Intent { Aim = want.Aim }; }
        if (_carve is not null) { _carve.Step(dt); want = new Intent { Aim = want.Aim }; }
        if (_craft is not null) { _craft.Step(dt); want = new Intent { Aim = want.Aim }; }   // the world goes on, but the keys belong to the page
        if (want.Evolve) { OpenTree(); if (_tree is not null) return; }
        if (_bot is not null && _fight.Gift is { Active: true, Id: not ("hundred_hands" or "loaded_dice") } && _fight.Time > _botGiftAt) { want.Gift = true; _botGiftAt = _fight.Time + 5; }
        if (want.Gift && _travel < 0 && !_player.Down) _gifts.Press(want.Move);
        WatchWork(want); WatchHomes(want); WatchTheft(want); WatchTraps(want); WatchLeylines(want); WatchRest(want); LookForShade(dt);
                _fight.Dim = _den?.Dim(_player.Position) ?? (_world.Below is not null ? _dungeon.Dim(_player.Position) : _world.Dim(_player.Position));
        _player.Step(dt, want); ShowWave(); StepDash();
        for (var i = 0; i < _creatures.Count; i++) _creatures[i].Step(dt);   // a boss may call somebody in the middle of this
        StepLairs(dt); StepWild(dt); StepBeasts(dt); StepTorch(); _bolts.Step(dt); _piles.Step(dt); StepTraps(); StepReactions();
        LookAround(); if (_fight.Advance(_fallen is null ? dt : real ?? dt) is { } end) OnFightOver(end);
        if (_fight.Fallen && _fallen is null) Fall();   // a borrowed minute can run out when no one is fighting
        _gifts.Step(dt); StepDangers(dt); StepWater(dt);
        if (_fallen is not null) StepFall(dt);
        if (_travel >= 0) StepTravel(dt);
        _dungeon.Step(dt, _world.Age, _player.Position); if (_den is null && _world.Below is not null) _world.Below = _dungeon.Power; StepDen(dt);
        StepWhere(dt); StepCores(dt); StepShrines(); StepWays(); StepOaths(); StepHomes();
        var offer = _travel >= 0 || _player.Down || _placing is not null ? null : OfferMercy() ?? OfferWords() ?? OfferDying() ?? OfferPile(fits: true) ?? OfferTrap() ?? OfferHome() ?? OfferOaths() ?? OfferShrine() ?? OfferBoat() ?? OfferWreck() ?? OfferDen() ?? _dungeon.Offer(_player.Position, _fight.InFight, () => _travel = 0, OnFound) ?? OfferDressing() ?? OfferQuest() ?? OfferPlace() ?? OfferBoard() ?? OfferGround() ?? OfferTheft(sneaking: true) ?? OfferTalk() ?? OfferStation() ?? OfferStall() ?? OfferTheft(sneaking: false) ?? OfferPile(fits: false) ?? OfferRock() ?? OfferFood() ?? OfferRest() ?? OfferBeast();
        _places.Step(dt, _world.Below is not null); StepQuests(dt); StepFine(); StepAttacks(dt); StepPatrol(dt); _growing.Step(dt, _player.Position); _stations.Step(_world.Below is not null); _wares.Step(dt, _fight.Life, _world.Below is not null); StepTowns(); _folk.Step(dt, _player.Position, _world.Below is not null, _fight.Sneaking); TellReady();
        if (offer is { Word: "enter.dungeon" or "enter.cave" or "enter.down" or "enter.up" }) OfferDoor(offer.Value.Word); else if (offer is { Word: "enter" }) _hud.Offer(_dungeon.TooStrong(_fight.Life) ? "enter.strong" : "enter", _dungeon.Levels.Least, _dungeon.Levels.Most); else if (offer is { Word: "talk.key" }) _hud.Offer("talk.key", _near!.Called); else if (offer is { Word: "spare.key" }) _hud.Offer("spare.key", NameOf(_kneeling!)); else if (offer is { Word: "words.key" }) _hud.Offer("words.key", NameOf(_listener!), _fight.TalksDown(_listener!.Foe, 0) ?? 0); else if (offer is { Word: "dying.key" }) _hud.Offer("dying.key", _dying); else if (offer is { Word: "beast.feed_wild" or "beast.no_food" or "beast.was_hurt" }) _hud.Offer(offer.Value.Word, _offering); else if (offer is { Word: "quest.key" }) _hud.Offer("quest.key", _questOffer); else if (offer is { Word: var word } && (word.StartsWith("gather.") || word.StartsWith("trap.") || word is "station.key" or "pile.worth")) _hud.Offer(word, _offered); else if (offer is null && LooksForFood(dt, want)) _hud.Offer("gather.forage"); else if (offer is { Word: "steal" or "boat" or "home.site" or "home.grows" }) _hud.Say(_offered); else _hud.Offer(offer?.Word); if (_placing is { } choosing) TellPlacing(choosing);
        if (want.Use) { if (_fight.Riding) _fight.GetOff(); if (offer is { } does) does.Use(); else if (want.TendElse && _fight.Pack.All.Any()) { if (_fight.MayForage is null) OpenBeasts(); else _tends = true; } } if (_bag is not null || _talk is not null || _tending is not null || _quests is not null) return;
        var inTown = World.InTown(_player.Position); if (inTown && !_inTown && _fallen is null) _hud.Notice("place.sunfields_town"); _inTown = inTown;
        var foe = Focus();
        _camera.Closer = _player.Closer; _camera.Follow(dt, _world, _player.Position + Vector3.Up * (_fallen is null ? 0 : 0.15f), foe is null || foe.Position.DistanceTo(_player.Position) > 16 ? null : foe.Position, _effects.Shake);
        if (_bot is not null && _fallen is null) _camera.Yaw = Mathf.LerpAngle(_camera.Yaw, foe is null ? _player.Yaw : Mathf.Atan2(foe.Position.X - _player.Position.X, foe.Position.Z - _player.Position.Z) + 0.5f, 1 - Mathf.Exp(-1.6f * dt));
        RenderingServer.GlobalShaderParameterSet(Names.Of("walker"), _player.Position);
        _hud.Compass.Look(_camera.Forward); _hud.Stealing = _fight.Stealing ? StealingWords : null; _hud.Refresh(dt, _fight, StepSenses(dt, foe), foe?.Mind.Boss); _hud.Track(dt, QuestNotes);
    }

    // ---- the dungeon ---------------------------------------------------------------

    /// <summary>Through the ruin's door: a short fade, and the player stands on the other side.</summary>
    private void StepTravel(float dt)
    {
        var before = _travel; _travel += dt; _hud.Fade(Mathf.Clamp(Mathf.Min(_travel * 3.5f, (1.0f - _travel) * 3.5f), 0, 1));
        if (before < 0.45f && _travel >= 0.45f) { if (_den is not null) ClimbOut(); else if (_behind is { } door) { _behind = null; EnterDen(door); } else if (Dungeon.Under(_player.Position)) Surface(_dungeon.Door + new Vector3(0, 0, 1).Rotated(Vector3.Up, _dungeon.DoorYaw), _dungeon.DoorYaw); else Descend(); }
        if (_travel > 1) { _travel = -1; _hud.Fade(0); }
    }

    private void Descend() { _dungeon.Visible = true; _world.Below = _dungeon.Power; Stand(_dungeon.Landing + new Vector3(0, 0, 1.2f), 0); _hud.Notice("place.sunfields_dungeon"); }
    private void Surface(Vector3 at, float yaw) { _dungeon.Visible = false; _world.Below = null; Stand(at, yaw); }
    private void Stand(Vector3 at, float yaw) { _player.Place(at, yaw); _camera.Yaw = yaw; _camera.Snap(_player.Position, _world); }

    private Creature? Focus()
    {
        if (_lairs.Find(l => l.Fight.Fighting && l.Boss.Foe.Alive && l.Fight.Within(_player.Position.Plain())) is { } lair) return lair.Boss;
        Creature? best = null; var near = 16f;
        foreach (var b in _creatures) if (b.Angry && b.Position.DistanceTo(_player.Position) < near) { near = b.Position.DistanceTo(_player.Position); best = b; }
        return best;
    }

    // ---- what happens in a fight -------------------------------------------------

    private void OnStruck(Creature by, double damage, int step) => OnStruck(by, damage, step, _fight.SwingThrew, _fight.CurrentSwing is { Counter: true }, _player);

    /// <param name="striker">Whose picture stops with the creature's. Null when a server says so a moment later: the swing has gone on by then.</param>
    private void OnStruck(Creature by, double damage, int step, bool staggers, bool counter, Player? striker)
    {
        var at = by.Middle - (by.Position - _player.Position).Normalized() * Math.Min(by.Bulk, 0.5f); var heavy = step == 2; var charge = _player.Swung is { Heavy: true } swung ? (float)swung.Charge : 0;
        by.Hurt(_player.Position, step);
        _effects.Sparks(at, _player.Facing, heavy ? new Color("ffd98a") : new Color("bdf0ff"), heavy ? 18 : 10, heavy ? 8 : 6); _effects.Ring(at, heavy ? 1.0f : 0.6f, heavy ? new Color("ffcf6a") : new Color("9fe6ff"), 0.22f);
        _effects.Number(at + Vector3.Up * 0.5f, $"{Math.Max(1, damage):0}", heavy ? new Color("ffd56b") : Colors.White, heavy ? 1.15f + 0.55f * charge : 0.9f); if (charge >= 1) _effects.Wave(by.Position, 2.4f, Gilt, 0.4f); Critical(by); _effects.Shake = Math.Max(_effects.Shake, heavy ? 0.75f + 0.25f * charge : 0.4f);
        Freeze(heavy ? Freezes.Heavy : Freezes.Light, by, striker);
        if (staggers && by.Foe.Alive) { if (_player.Swung is { Heavy: true } && striker is not null) by.Stagger((float)_fight.SwingThrewFor); else by.Stagger(); _effects.Number(by.Middle + Vector3.Up * (by.Bulk + 0.9f), _hud.Word("skill.staggered"), Gilt, 0.45f); }
        else if (striker is not null && _fight.SwingWithstood && by.Foe.Alive) _effects.Number(by.Middle + Vector3.Up * (by.Bulk + 0.9f), _hud.Word("skill.withstood"), Colors.LightGray, 0.45f);
        if (counter) Countered(by);
    }

    private static readonly Color Gilt = new("ffc24a"), Roar = new("ff9a5c");

    /// <summary>A skill's strike: the heaviest thing a hand can do, so it looks it.</summary>
    private void OnStruckHard(Creature by, double damage, string skill) => OnStruckHard(by, damage, skill, _fight.StrikeThrew, _player);
    /// <param name="threw">For how many seconds it threw the foe off balance. A server only says whether it did.</param>
    private void OnStruckHard(Creature by, double damage, string skill, double threw, Player? striker)
    {
        var at = by.Middle - (by.Position - _player.Position).Normalized() * Math.Min(by.Bulk, 0.5f);
        by.Hurt(_player.Position, 2); if (by.Foe.Alive && threw > 0) { by.Stagger((float)threw); _effects.Number(by.Middle + Vector3.Up * (by.Bulk + 0.9f), _hud.Word("skill.staggered"), Gilt, 0.45f); }
        else if (by.Foe.Fights && _fight.Staggers(skill)) _effects.Number(by.Middle + Vector3.Up * (by.Bulk + 0.9f), _hud.Word("skill.withstood"), Colors.LightGray, 0.45f);
        if (skill == "ember_touch") _effects.Sparks(at, Vector3.Up, Aspects.Tint("fire"), 14, 4);
        Critical(by);
        _effects.Ring(at, 2.3f, Gilt, 0.4f); _effects.Wave(by.Position, 2.8f, Gilt, 0.45f); _effects.Sparks(at, _player.Facing, new Color("ffe9a8"), 34, 11);
        _effects.Number(at + Vector3.Up * 0.5f, $"{Math.Max(1, damage):0}", Gilt, 1.7f); _effects.Shake = 1; _skillsUsed++;
        Freeze(Freezes.Strike, by, striker);
    }

    private void OnCried(IReadOnlyList<Creature> heard)
    {
        var meters = (float)_content.Config.Assumed.LiveCombat.BattleCryMeters; _skillsUsed++;
        _effects.Wave(_player.Position, meters, Roar, 0.7f); _effects.Wave(_player.Position, meters * 0.6f, Gilt, 0.55f); _effects.Ring(_player.Position + Vector3.Up * 1.4f * _player.Tall, 2.2f, Roar, 0.5f, 0); _player.Flash(Roar, 0.6f); _effects.Shake = 0.8f;
        foreach (var c in heard) { if (_link is not null) NewOn(_creatures.IndexOf(c), "shaken"); Lost(c); }
    }

    private void OnShouted(double meters)
    {
        _skillsUsed++; _effects.Wave(_player.Position, (float)meters, Roar, 0.6f); _effects.Ring(_player.Position + Vector3.Up * 1.4f * _player.Tall, 1.8f, Roar, 0.5f, 0); _player.Flash(Roar, 0.5f); _effects.Shake = 0.6f;
    }

    /// <summary>It lost its nerve.</summary>
    private void Lost(Creature c) { c.Flash(new Color("8fa6d8"), 0.6f); _effects.Number(c.Middle + Vector3.Up * (c.Bulk + 0.7f), _hud.Word("skill.shaken"), new Color("a9c4ff"), 0.45f); }

    private void OnRefused(SkillUse why)
    {
        if (why is SkillUse.NotEnoughWill or SkillUse.NoTarget or SkillUse.NotEnoughMotes or SkillUse.NotReady or SkillUse.InFight or SkillUse.TooBright or SkillUse.InWater or SkillUse.NoCharge or SkillUse.ItemBroken or SkillUse.NoBlock or SkillUse.OutOfBreath or SkillUse.NoShield or SkillUse.NoBow or SkillUse.NothingToThrow) _effects.Number(_player.Position + Vector3.Up * 1.9f * _player.Tall, _hud.Word(why switch { SkillUse.NoTarget => "skill.no_target", SkillUse.NoBlock => "skill.no_block", SkillUse.OutOfBreath => "skill.no_breath", SkillUse.NoShield => "skill.no_shield", SkillUse.NoBow => "skill.no_bow", SkillUse.NotEnoughMotes => "skill.no_motes", SkillUse.NotReady => "skill.not_ready", SkillUse.InFight => "skill.in_fight", SkillUse.TooBright => "skill.too_bright", SkillUse.InWater => "skill.in_water", SkillUse.NoCharge => "skill.no_charge", SkillUse.ItemBroken => "skill.item_broken", _ => "skill.no_will" }), new Color("d5def2"), 0.45f);
    }

    private void OnAttacked(Creature by, Blow blow)
    {
        _blows[blow.Outcome] = _blows.GetValueOrDefault(blow.Outcome) + 1;
        if (blow.Outcome == BlowOutcome.Missed) return;
        _player.Take(blow, by.Position);
        var at = _player.Position + Vector3.Up * 1.1f * _player.Tall + by.Facing * -0.45f; var over = _player.Position + Vector3.Up * 1.9f * _player.Tall;
        switch (blow.Outcome)
        {
            case BlowOutcome.Parried: _effects.Ring(at, 1.7f, new Color("ffd56b"), 0.38f); _effects.Sparks(at, -by.Facing, new Color("ffe9a8"), 26, 9); _effects.Number(over, _hud.Word(blow.Staggers ? "parried" : "stopped"), new Color("ffd56b"), 0.5f); _effects.Shake = 0.7f; break;
            case BlowOutcome.Blocked: _effects.Ring(at, 0.8f, new Color("a9c4ff"), 0.22f); _effects.Sparks(at, -by.Facing, new Color("cfe0ff"), 10, 5); _effects.Number(over, $"-{Math.Max(1, blow.Damage):0}", new Color("ff9d7a"), 0.7f); _effects.Shake = 0.5f; break;
            case BlowOutcome.Hit: _effects.Ring(at, 0.9f, new Color("ff6a4a"), 0.25f); _effects.Number(over, $"-{Math.Max(1, blow.Damage):0}", new Color("ff5a4a"), 1); _effects.Shake = 0.95f; break;
            case BlowOutcome.PerfectDodge: _effects.Ring(at, 1.2f, new Color("9fe6ff"), 0.35f); _effects.Number(over, _hud.Word("perfect_dodge"), new Color("9fe6ff"), 0.5f); break;
            case BlowOutcome.Slipped: _effects.Ring(at, 1.2f, new Color("ffb36b"), 0.35f); _effects.Number(over, _hud.Word("slipped"), new Color("ffb36b"), 0.5f); break;
            case BlowOutcome.Dodged: _effects.Number(over, _hud.Word("dodged"), new Color("d5def2"), 0.45f); break;
        }
        // A bolt or a rune is on its own by now, so its caster doesn't stop.
        if (blow.Outcome is BlowOutcome.Parried) Freeze(Freezes.Parry, by.Melee ? by : null, _player); else if (blow.Outcome is BlowOutcome.Blocked or BlowOutcome.Hit) Freeze(blow.Outcome is BlowOutcome.Blocked ? Freezes.Block : Freezes.Hurt, _player, by.Melee ? by : null);
    }

    private void OnFightOver(EncounterSummary end)
    {
        _fights++; if (end.Kills > 0) _won++;
        if (end.Kills > 0 && _fight.Life.Race.Kind == "slime" && !_fight.Fallen) _effects.Number(_player.Position + Vector3.Up * 1.9f * _player.Tall, _hud.Word("absorbed"), new Color("8ff0c8"), 0.5f);
        OnGained(end); OnLoot(end.Loot, end.TooHeavy, AtFeet());
        if (_fight.Fallen) Fall();
    }

    /// <summary>Say what was gained, in a fight or by finding a place.</summary>
    private void OnGained(EncounterSummary end)
    {
        if (end.LevelsGained > 0) { _hud.Notice("level_up", _fight.Life.LifeLevel); _effects.Ring(_player.Position + Vector3.Up, 2.0f, new Color("ffd56b"), 0.8f, 0); }
        foreach (var skill in end.NewSkills) { Earned(skill); GD.Print($"Earned {skill} after {_fights} fights, {_fight.Life.Counter(Counters.BlocksMade):0} blocks, {_fight.Time:0} seconds."); }
        foreach (var skill in end.EvolvedSkills) { var old = _fight.Life.Growth.UsedUp.First(u => u.Value.Into == skill).Key; _hud.Grew(old, skill); GD.Print($"{old} grew into {skill} after {_fights} fights."); }
        foreach (var offer in end.Offers) { _hud.MayGrow(offer.From, offer.To); GD.Print($"{offer.From} could become {offer.To}."); }
        if (end.NewSkills.Count + end.EvolvedSkills.Count > 0) SayClash();
    }

    // ---- death and rebirth ---------------------------------------------------------

    private void Fall()
    {
        _falls++; _idle = 0; _hud.Visible = false; _player.Collapse();
        AddChild(_fallen = new FallenScreen()); _fallen.Setup(_content, _fight, _player.Position, _soulLight ? _player.Aura.Tint : null);
        _fallen.WatchingChanged += watching => { if (_bot is null) Hold(watching); };
        if (_bot is null) Hold(false);
    }

    private void StepFall(float dt)
    {
        var screen = _fallen!; screen.Lies(_player.Position); screen.Step(dt);
        if (!screen.Watching) { _camera.Yaw += dt * 0.06f; _camera.Pitch = Mathf.Lerp(_camera.Pitch, -0.42f, 1 - Mathf.Exp(-0.7f * dt)); }
        _idle += dt;
        if (_bot is not null && _deathShots is null) { if (_rescue) { if (_idle > 3) screen.Call(); } else if (_idle > 4) _fight.LetGo(); }
        if (_rescue && screen.CalledFor > 4 && _fight.Revive()) { Rescue(); return; }
        if (_fight.LifeOver && screen.FadeOut(dt)) EnterDrift();
    }

    private void Rescue()
    {
        CloseFallen(); _hud.Visible = true; _hud.Notice("fallen.revived"); _player.Rise(); if (_bot is null) Hold(true);
        _effects.Ring(_player.Position + Vector3.Up * 0.4f, 2.4f, new Color("b9a4ff"), 0.9f, 0);
        foreach (var b in _creatures) b.Forget();
        GD.Print($"Revived with {_fight.Life.Hp:0} HP, Drift-touched.");
    }

    private void CloseFallen() { _fallen?.QueueFree(); _fallen = null; }

    /// <summary>A new soul: three questions, a body and a birthright, and then its first life.</summary>
    private void EnterFirstBirth()
    {
        GetViewport().Disable3D = true;
        AddChild(_first = new FirstBirthScreen()); _first.Setup(_content, _soul, _chance); LookAhead();
        if (_store is not null) _first.Dealing += (birth, race) => Save(new SavedGame { SavedAtUtc = DateTime.UtcNow, Soul = _soul, Parts = { ["first"] = SavedDraw.First(_content, birth, race, (SavedLuck)_chance) } }, wait: true);
        _first.Born += life => { _first!.QueueFree(); _first = null; GetViewport().Disable3D = false; Arm(life, old: false, () => Wake(life)); };
        void Wake(LifeState life) { BeginLife(life); if (_store is not null) Save(Now(), wait: true); GD.Print($"First life: {life.Race.Id}, born holding {life.Birthright!.Id}"); _hud.Notice("birth.first_life"); if (_bot is null) Hold(true); }
    }

    /// <param name="drawn">The draw that was made before the game closed, if there was one.</param>
    private void EnterDrift(byte[]? drawn = null)
    {
        // The Drift counts the life that has ended, and that must happen once. So the save stays as it is just before, with the draw added to it before it is shown.
        if (_store is not null && drawn is null) { _beforeDrift = SavedGame.Read(_content, Now().Write(_content)); Save(_beforeDrift, wait: true); }
        CloseFallen(); _idle = 0;
        GetViewport().Disable3D = true;   // the Drift covers everything
        AddChild(_drift = new DriftScreen()); _drift.Setup(_content, new SoulInTheDrift(_content, _soul, _fight.Life, _fight.KilledBy, _fight.EndedBy), _chance, () => _world.Sky.Part, _soulLight); LookAhead();
        if (_store is not null) _drift.Drawing += soul => { _beforeDrift!.SavedAtUtc = DateTime.UtcNow; _beforeDrift.Parts["draw"] = SavedDraw.Rebirth(_content, soul, (SavedLuck)_chance); Save(_beforeDrift, wait: true); };
        if (_store is not null) _drift.Embodied += race => { _beforeDrift!.SavedAtUtc = DateTime.UtcNow; _beforeDrift.Parts["draw"] = SavedDraw.Chosen(_content, _beforeDrift.Parts["draw"], race); Save(_beforeDrift, wait: true); };
        if (drawn is not null) _drift.Again(drawn);
        _drift.Woken += life => { _drift!.QueueFree(); _drift = null; GetViewport().Disable3D = false; Arm(life, old: false, () => Wake(life)); };
        void Wake(LifeState life) { BeginLife(life); if (_store is not null) Save(Now(), wait: true); _botGiftAt = 2; GD.Print($"Life {_soul.Lives + 1}: {life.Race.Id}, born holding {life.Birthright?.Id}, carrying [{string.Join(", ", life.Skills.Keys)}], {_soul.EssenceBank:0} Essence left, {_world.Sky.Part} at {_world.Sky.Hour:0.0} h"); _hud.Notice("born", _soul.Lives + 1); if (_bot is null) Hold(true); }
        if (_bot is null) Hold(false);
    }

    /// <summary>The test bot takes the first thing it can afford, then is reborn.</summary>
    private void DriftForTheBot(float dt)
    {
        _idle += dt; var drift = _drift!;
        if (drift.Reborn is not null) { if (!_hurries && (_reads += dt) < 3.4f) { if (_reads > 1.8f) drift.PickBirthright(); return; } drift.PickBirthright(); drift.Wake(); }
        else if (drift.Bodies.Count > 0) drift.Embody(drift.Bodies.Keys.First());
        else if (_idle > 3) { drift.ChooseFirst(); drift.BeReborn(); }
    }

    // ---- controls ------------------------------------------------------------------

    private bool _attack, _heavy, _keeps, _keepsHeavy, _dodge, _jump, _use, _gift, _evolve, _weave, _arrange, _carry, _take, _other, _paired, _sneak, _tend, _tendElse, _ride;
    private ulong _stickAt;
    private int _skill;

    /// <summary>Take the mouse for looking around, or give it back, and with it whatever its buttons were holding. Taking pictures leaves it alone.</summary>
    private void Hold(bool held) { if (_birthShots is not null) return; _held = held; if (!held) { _keeps = _keepsHeavy = false; _player?.LowerHeavy(); } Input.MouseMode = held ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible; }

    private Intent Read()
    {
        var x = Axis(Key.D, Key.A, JoyAxis.LeftX); var y = Axis(Key.W, Key.S, JoyAxis.LeftY, -1);
        var look = new Vector2(Stick(JoyAxis.RightX), Stick(JoyAxis.RightY)); if (look != Vector2.Zero) _camera.Turn(look * 0.045f);
        _keeps &= Input.IsMouseButtonPressed(MouseButton.Left) || Input.IsJoyButtonPressed(0, JoyButton.X); _keepsHeavy &= Input.IsMouseButtonPressed(MouseButton.Middle);
        var want = new Intent
        {
            Move = _camera.Forward * y + _camera.Right * x, Attack = _attack, Hold = _keeps, Heavy = _heavy || _keepsHeavy, Dodge = _dodge, Jump = _jump, Holds = Input.IsPhysicalKeyPressed(Key.Space) || Input.IsJoyButtonPressed(0, JoyButton.A) && !Held(JoyAxis.TriggerLeft) && !Held(JoyAxis.TriggerRight), Use = _use, Using = Input.IsPhysicalKeyPressed(Key.E) || Input.IsJoyButtonPressed(0, JoyButton.Y), Gift = _gift, Evolve = _evolve, Weave = _weave, Arrange = _arrange, Bag = _carry, Take = _take, Other = _other, Beasts = _tend, TendElse = _tendElse, Ride = _ride, Sneak = _sneak, Dive = Input.IsKeyPressed(Key.V) || Input.IsJoyButtonPressed(0, JoyButton.B), Aim = _camera.Forward, Skill = _skill, Sprint = Input.IsKeyPressed(Key.Shift) || Input.IsJoyButtonPressed(0, JoyButton.LeftStick),
            Guard = _held && Input.IsMouseButtonPressed(MouseButton.Right) || Input.IsJoyButtonPressed(0, JoyButton.LeftShoulder),
        };
        _attack = _heavy = _dodge = _jump = _use = _gift = _evolve = _weave = _arrange = _carry = _take = _other = _sneak = _tend = _tendElse = _ride = false; _skill = 0;
        return want;
    }

    private static float Stick(JoyAxis axis) { var v = Input.GetJoyAxis(0, axis); return Math.Abs(v) < 0.18f ? 0 : v; }
    private static float Axis(Key plus, Key minus, JoyAxis stick, float sign = 1) => Math.Clamp((Input.IsPhysicalKeyPressed(plus) ? 1 : 0) - (Input.IsPhysicalKeyPressed(minus) ? 1 : 0) + Stick(stick) * sign, -1, 1);

    public override void _UnhandledInput(InputEvent e)
    {
        if (_asking is not null) { AskInput(e); return; }
        if (_bot is not null || _shots is not null || _tour is not null || _drift is not null || _first is not null || _arming is not null || _start is not null || _door is not null || _resuming is not null || _tryGifts) return;
        // Whoever has fallen can still write, to ask for help.
        if (_chat is not null && (_chat.Open || _fallen is not null) && ChatInput(e)) return;
        if (_fallen is { } fallen)
        {
            if (fallen.Watching && e is InputEventMouseMotion look) _camera.Turn(look.Relative * 0.0026f);
            if (fallen.Watching && e is InputEventKey { Pressed: true, PhysicalKeycode: Key.Escape } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.B }) fallen.Watch(false);
            if (_fight.CrawlSpeed > 0) { if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.X }) _take = true; if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Z }) _fight.NextAtHand(); }
            return;
        }
        if (_tree is not null || _change is not null) { EvolutionInput(e); return; }
        if (_weaving is not null) { WeavingInput(e); return; }
        if (_techniques is not null) { TechniquesInput(e); return; }
        if (_skills is not null) { SkillsInput(e); return; }
        if (_bag is not null) { BagInput(e); return; }
        if (_talk is not null) { TalkInput(e); return; }
        if (_tending is not null) { BeastsInput(e); return; }
        if (_vowing is not null || _homePage is not null) return;
        if (_quests is not null) { QuestInput(e); return; }
        if (_map is not null) { MapInput(e); return; }
        if (_enchant is not null) { if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.B }) CloseEnchanting(); return; }
        if (_carve is not null) { if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.B }) CloseCarving(); return; }
        if (_craft is not null) { CraftInput(e); return; }
        if (_chat is not null && ChatInput(e)) return;
        switch (e)
        {
            case InputEventMouseMotion m when _held: _camera.Turn(m.Relative * 0.0026f); break;
            case InputEventMouseButton { Pressed: true } b:
                if (!_held) { Hold(true); break; }
                if (b.ButtonIndex == MouseButton.Left) _attack = _keeps = true;
                if (b.ButtonIndex == MouseButton.Middle) _heavy = _keepsHeavy = true;
                if (_placing is not null && b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown) { if (_placing is { } turns) { turns.Turn += b.ButtonIndex == MouseButton.WheelUp ? TurnsBy : -TurnsBy; break; } }
                if (b.ButtonIndex == MouseButton.WheelUp) _camera.Zoom(-0.4f);
                if (b.ButtonIndex == MouseButton.WheelDown) _camera.Zoom(0.4f);
                break;
            case InputEventKey { Pressed: true, Echo: false } k:
                if (k.PhysicalKeycode == Key.Space) _jump = true;
                if (k.PhysicalKeycode is Key.Q or Key.Ctrl) _dodge = true;
                if (k.PhysicalKeycode == Key.E) _use = true;
                if (k.PhysicalKeycode == Key.F) _gift = true;
                if (k.PhysicalKeycode is >= Key.Key1 and <= Key.Key8) _skill = (int)(k.PhysicalKeycode - Key.Key1) + 1;
                if (k.PhysicalKeycode == Key.T) NextTitle();
                if (k.PhysicalKeycode == Key.R) _evolve = true;
                if (k.PhysicalKeycode == Key.C) _weave = true;
                if (k.PhysicalKeycode == Key.B) _arrange = true;
                if (k.PhysicalKeycode == Key.I) _carry = true;
                if (k.PhysicalKeycode == Key.M) OpenMap();
                if (k.PhysicalKeycode == Key.X) _take = true;
                if (k.PhysicalKeycode == Key.Z) _other = true;
                if (k.PhysicalKeycode == Key.V) _sneak = true;
                if (k.PhysicalKeycode == Key.G) _tend = true;
                if (k.PhysicalKeycode == Key.H) _ride = true;
                if (k.PhysicalKeycode == Key.L && _soulLight) _player.Aura.Shown = SquareLook.Wide = !SquareLook.Wide;
                if (k.PhysicalKeycode == Key.K && _soulLight) TryNextSoul();
                if (k.PhysicalKeycode == Key.Escape) { if (_placing is not null) StopPlacing(); else Hold(!_held); }
                break;
            // With a trigger held, the four face buttons are the skill bar and nothing else: the left one for the first four, the right one for the rest.
            case InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.X or JoyButton.Y or JoyButton.B or JoyButton.A } face when Held(JoyAxis.TriggerLeft) || Held(JoyAxis.TriggerRight):
                _skill = face.ButtonIndex switch { JoyButton.X => 1, JoyButton.Y => 2, JoyButton.B => 3, _ => 4 } + (Held(JoyAxis.TriggerLeft) ? 0 : 4);
                break;
            case InputEventJoypadButton { Pressed: true } j:
                if (j.ButtonIndex == JoyButton.LeftStick) _stickAt = Time.GetTicksMsec();
                if (j.ButtonIndex == JoyButton.X) _attack = _keeps = true;
                if (j.ButtonIndex == JoyButton.A) _jump = true;
                if (j.ButtonIndex == JoyButton.B) _dodge = true;
                if (j.ButtonIndex == JoyButton.Y) _use = _tendElse = true;   // a gamepad has no button left for the beasts
                if (j.ButtonIndex == JoyButton.DpadUp) NextTitle();
                if (j.ButtonIndex == JoyButton.DpadDown) _evolve = true;
                if (j.ButtonIndex == JoyButton.DpadLeft) _weave = true;
                if (j.ButtonIndex == JoyButton.DpadRight) _arrange = true;
                if (j.ButtonIndex == JoyButton.Back) _carry = true;
                if (j.ButtonIndex == JoyButton.Start) OpenMap();
                if (j.ButtonIndex == JoyButton.RightStick) _other = true;
                // Both bumpers together: the left one alone guards, and the right one alone uses the belt once it is let go.
                if (j.ButtonIndex == JoyButton.RightShoulder) _paired = false;
                if (j.ButtonIndex == JoyButton.RightShoulder && Input.IsJoyButtonPressed(0, JoyButton.LeftShoulder) || j.ButtonIndex == JoyButton.LeftShoulder && Input.IsJoyButtonPressed(0, JoyButton.RightShoulder)) _gift = _paired = true;
                break;
            // Held, the left stick sprints. A quick press begins or ends sneaking.
            case InputEventJoypadButton { Pressed: false, ButtonIndex: JoyButton.LeftStick }: if (Time.GetTicksMsec() - _stickAt < 250) _sneak = true; break;
            case InputEventJoypadButton { Pressed: false, ButtonIndex: JoyButton.RightShoulder }: if (!_paired) _take = true; _paired = true; break;
        }
    }

    private static bool Held(JoyAxis trigger) => Input.GetJoyAxis(0, trigger) > 0.4f;

    private SoulLight? _tried;
    private int _triedAt;

    /// <summary>With "--soul-light" only: try on the next light, first each way of living, then what mercy and cruelty do, then the soul's own again. It changes nothing about the soul.</summary>
    private void TryNextSoul()
    {
        var ways = _content.Config.Assumed.SoulLight.Ways.Keys.ToList(); var n = _triedAt; _triedAt = (n + 1) % (ways.Count + 3);
        _tried = n < ways.Count ? SoulShots.Light(ways[n]) : n == ways.Count ? SoulShots.Light(ways[^1], mercy: 0.8) : n == ways.Count + 1 ? SoulShots.Light(ways[^1], cruelty: 0.8) : null;
        _player.Aura.Settle(); GD.Print($"Soul light: {SoulAura.Tell(_content, _tried ?? SoulLight.Of(_content, _soul, _fight.Life))}");
    }

    /// <summary>Show the next title this life owns.</summary>
    private void NextTitle()
    {
        var life = _fight.Life; if (life.Titles.Count == 0) return;
        var next = life.Titles[(life.Titles.IndexOf(Titles.Shown(life) ?? "") + 1) % life.Titles.Count];
        if (Titles.Show(life, next)) { _link?.Press(Soulbound.Played.Press.Title, skill: next); _hud.Notice("title.shown", _content.Name("title", next)); }
    }

    // ---- pictures and tests ---------------------------------------------------------

    /// <summary>The face of a body, drawn once for the portrait.</summary>
    private Texture2D Portrait(Body body)
    {
        if (_portraits.TryGetValue(body.Model, out var drawn)) return drawn;
        var up = body.Own ? body.Tall : 1; var small = body.Own && body.Tall < 0.5f;   // a small round body fits in the picture whole
        var view = new SubViewport { Size = new Vector2I(256, 256), OwnWorld3D = true, TransparentBg = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        GetTree().CreateTimer(1.5).Timeout += () => view.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;   // one good picture is enough
        AddChild(view);
        var model = GD.Load<PackedScene>($"res://models/{body.Model}.glb").Instantiate<Node3D>(); view.AddChild(model); Look.Dress(model);
        if (model.FindChild("sword*", true, false) is Node3D sword) sword.Visible = false;
        view.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-30, 35, 0) });
        var camera = new Camera3D { Fov = 22 }; view.AddChild(camera); if (small) camera.LookAtFromPosition(new Vector3(0.55f, 0.55f, 1.65f), new Vector3(0, 0.29f, 0)); else camera.LookAtFromPosition(new Vector3(0.42f, 1.74f * up, 1.15f), new Vector3(0, 1.70f * up, 0)); camera.Current = true;
        return _portraits[body.Model] = view.GetTexture();
    }

    private readonly List<double> _repeats = [];
    private void Report()
    {
        _frames.Sort(); double At(double share) => _frames.Count == 0 ? 0 : _frames[(int)Math.Min(_frames.Count - 1, _frames.Count * share)] * 1000;
        GD.Print($"Played {_played:0} s: {_fights} fights, {_won} won, {_falls} falls, now a {_fight.Life.Race.Id}, level {_fight.Life.LifeLevel}, affinity over {_fight.Time:0} s of this life [{string.Join(", ", _fight.Life.Lifetime.OrderByDescending(a => a.Value).Take(6).Select(a => $"{a.Key} {a.Value:0.#}"))}], blocks {_fight.Life.Counter(Counters.BlocksMade):0}, skills [{string.Join(", ", _fight.Life.Skills.Keys)}], used {_skillsUsed} times");
        if (_delve is not null) GD.Print($"SNARES stepped into {_trapped}{(_noSnares ? ", none laid" : "")}");
        if (_fight.Life.Birthright?.Id == "loaded_dice") GD.Print($"CHOSEN {_fight.Life.GiftRecord.Uses} rolls today, set for {_fight.DiceFor}");
        if (_repeats.Count > 0) GD.Print($"REPEATS {_repeats.Count}, {_repeats.Sum():0} damage");
        GD.Print("Blows: " + string.Join(", ", _blows.Select(b => $"{b.Key} {b.Value}")));
        GD.Print($"Frames: {_frames.Count / Math.Max(_frames.Sum(), 1e-9):0} a second on average, median {At(0.5):0.0} ms, slowest 1% {At(0.99):0.0} ms, worst {At(1):0.0} ms, at {GetViewport().GetVisibleRect().Size}, window {DisplayServer.WindowGetSize()}");
    }

    private async void TryControls()
    {
        async System.Threading.Tasks.Task Wait(double seconds) => await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
        void Press(Key key, bool down) => Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down });
        void Click(MouseButton button, bool down) => Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = button, Pressed = down, Position = GetWindow().GetFinalTransform() * GetViewport().GetVisibleRect().GetCenter() });
        async System.Threading.Tasks.Task<Vector3> Walk(Key key) { var from = _player.Position; Press(key, true); await Wait(0.5); Press(key, false); var moved = _player.Position - from; await Wait(0.4); return moved; }
        async System.Threading.Tasks.Task Until(Func<bool> done) { for (var i = 0; i < 300 && !done(); i++) await Wait(0.1); }
        var missed = 0; void Must(bool worked, string what) { if (!worked) missed++; GD.Print($"{(worked ? "ok  " : "FAIL")} {what}"); }
        async System.Threading.Tasks.Task Hit(Control on)
        {
            await Until(on.CanProcess);   // buttons fade in by the game's clock, which runs behind when frames are slow
            var at = GetWindow().GetFinalTransform() * on.GetGlobalRect().GetCenter(); Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at }); await Wait(0.05);
            foreach (var down in new[] { true, false }) { Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = at, GlobalPosition = at }); await Wait(0.05); }
        }

        // Before the first life: a mouse for the first two questions and a change of mind, keys for the rest.
        await Wait(1.5); await Hit(_first!.Choices[0]); await Wait(0.6); var second = _first.Page; await Hit((Control)_first.FindChildren("*", "Button", true, false).Cast<Button>().First(b => b.Text == Ui.Word(_content, "birth.back"))); await Wait(0.6); GD.Print($"A click answers: page {second}, and Back returns to page {_first.Page}");
        for (var i = 0; i < 4; i++) { Press(Key.Enter, true); Press(Key.Enter, false); await Wait(0.6); }
        var spilling = Ui.Spilling(_first).Count; var longest = BirthrightCards.Longest(_content);
        foreach (var three in longest.Chunk(3)) { var room = new CenterContainer(); _first.AddChild(room); room.AddChild(new BirthrightCards(_content, new BirthrightDeal(three, []), firstLife: false)); await Wait(0.2); spilling += Ui.Spilling(room).Count; room.QueueFree(); }
        Must(spilling == 0, $"the words of all {longest.Count} birthrights fit their cards");
        var cards = _first.Choices.Count; var early = _first.Begin!.Disabled; await Hit(_first.Choices[1]); GD.Print($"Enter answers the rest and picks a body. {cards} birthrights dealt, Wake is shut until one is picked: {early}, then {_first.Begin.Disabled}");
        Press(Key.Enter, true); Press(Key.Enter, false); for (var i = 0; i < 50 && _first is not null; i++) await Wait(0.1);
        // The first weapon: the pad looks around, a click changes the mind, Enter takes it.
        void Pad(JoyButton button, bool down) => Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = button, Pressed = down }); void Trigger(float by) => Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.TriggerLeft, AxisValue = by });
        async System.Threading.Tasks.Task Thumb(JoyButton b) { Pad(b, true); await Wait(0.05); Pad(b, false); await Wait(0.15); }
        await Until(() => _arming is not null); await Wait(0.6); if (_arming is null) { Must(false, "a weapon is asked for"); Closing.Quit(GetTree(), 1); return; }
        var bare = _arming.Take.Disabled; await Thumb(JoyButton.DpadRight); await Thumb(JoyButton.A); Must(bare && !_arming.Take.Disabled && _arming.Take.HasFocus(), "the first weapon: D-pad right and A pick the second, and A would take it"); await Hit(_arming.Choices[0]); Press(Key.Enter, true); Press(Key.Enter, false); await Until(() => _arming is null && _player is not null); await Wait(0.3);
        Must(_fight.Life.Belongings?.Main?.Kind == Outfit.FirstWeapons(_content)[0].Kind && _held, $"a click changes it, and Enter begins with a {_fight.Life.Belongings?.Main?.Kind}");
        GD.Print($"Born a {_fight.Life.Race.Id} holding {_fight.Life.Birthright?.Id}, words kept {_soul.FirstWords.Count}");
        await Wait(1); var f = _camera.Forward; var r = _camera.Right;
        var w = await Walk(Key.W); var s = await Walk(Key.S); var d = await Walk(Key.D); var a = await Walk(Key.A);
        GD.Print($"W {w.Dot(f):0.0} forward, S {s.Dot(f):0.0} forward, D {d.Dot(r):0.0} right, A {a.Dot(r):0.0} right");
        Press(Key.Shift, true); w = await Walk(Key.W); Press(Key.Shift, false); GD.Print($"Shift+W {w.Dot(f):0.0} forward");
        var yaw = _camera.Yaw; Input.ParseInputEvent(new InputEventMouseMotion { Relative = new Vector2(100, 0) }); await Wait(0.1); GD.Print($"Mouse right turns the view {Mathf.RadToDeg(_camera.Yaw - yaw):0} degrees, to the {(_camera.Forward.Dot(r) > 0 ? "right" : "left")}");
        var y = _player.Position.Y; Press(Key.Space, true); Press(Key.Space, false); await Wait(0.25); GD.Print($"Space lifts {_player.Position.Y - y:0.0}"); await Wait(1);
        for (var i = 0; i < 3; i++) { Click(MouseButton.Left, true); Click(MouseButton.Left, false); await Wait(0.15); GD.Print($"Click {i + 1}: swing {_fight.CurrentSwing?.Step + 1}"); await Wait(0.32); }
        await Wait(1); Click(MouseButton.Right, true); await Wait(0.2); var guarding = _fight.Guarding; Click(MouseButton.Right, false); await Wait(0.2); GD.Print($"Right button guards {guarding}, let go {_fight.Guarding}");
        // Heavy attacks: the middle button, the attack button kept down, and X on the pad.
        async System.Threading.Tasks.Task Rested() { await Until(() => { foreach (var c in _creatures) c.Forget(); return _fight.CurrentSwing is null && !_fight.InFight; }); _fight.Effort.Recover(); await Wait(0.3); }
        await Rested(); Click(MouseButton.Middle, true); await Wait(0.4); var charging = _fight.HeavyHeld; Click(MouseButton.Middle, false); await Wait(0.1); Must(charging && _fight.CurrentSwing is { Heavy: true, Held: false }, "the middle button charges a heavy attack, and letting go strikes");
        await Rested(); Click(MouseButton.Middle, true); Click(MouseButton.Middle, false); await Wait(0.15); Must(_fight.CurrentSwing is { Heavy: true, Held: false, Charge: < 0.1 }, "a quick press of it strikes at once");
        await Rested(); Click(MouseButton.Left, true); await Wait(0.15); var light = _fight.CurrentSwing is { Heavy: false }; await Wait(0.7); charging = _fight.HeavyHeld; Click(MouseButton.Left, false); await Wait(0.1); Must(light && charging && _fight.CurrentSwing is { Heavy: true, Held: false }, "the left button strikes lightly at once, goes over into a heavy attack while it is held, and lets it go");
        await Rested(); Pad(JoyButton.X, true); await Wait(0.15); light = _fight.CurrentSwing is { Heavy: false }; await Wait(0.7); charging = _fight.HeavyHeld; Pad(JoyButton.X, false); await Wait(0.1); Must(light && charging && _fight.CurrentSwing is { Heavy: true, Held: false }, "so does X on the pad");
        await Rested(); Click(MouseButton.Middle, true); await Wait(0.3); charging = _fight.HeavyHeld; Press(Key.Escape, true); Press(Key.Escape, false); await Wait(0.3); Must(charging && !_held && !_fight.HeavyHeld && _fight.CurrentSwing is null && _fight.Effort.Stamina >= 99, "Escape frees the mouse and lowers it without a blow");
        Click(MouseButton.Middle, false); Press(Key.Escape, true); Press(Key.Escape, false); await Wait(0.2); Must(_held && !_fight.HeavyHeld, "and nothing strikes when the mouse is taken again");
        await Rested(); Press(Key.Q, true); Press(Key.Q, false); await Wait(0.1); GD.Print($"Q dodges {_fight.Dodging}"); await Wait(0.6);
        await Until(() => !_fight.InFight); Press(Key.V, true); Press(Key.V, false); await Wait(0.1); var low = _fight.Sneaking; Pad(JoyButton.LeftStick, true); await Wait(0.05); Pad(JoyButton.LeftStick, false); await Wait(0.1); Must(low && !_fight.Sneaking, "V begins to sneak, and a quick press of the left stick ends it");
        _fight.Life.Birthright = new BirthrightState { Id = "anchor_point" }; Press(Key.F, true); Press(Key.F, false); await Wait(0.2); var set = _fight.AnchorSecondsLeft; var spot = _player.Position; await Walk(Key.W); var gone = _player.Position.DistanceTo(spot);
        foreach (var bumper in new[] { JoyButton.LeftShoulder, JoyButton.RightShoulder }) { Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = bumper, Pressed = true }); await Wait(0.05); } foreach (var bumper in new[] { JoyButton.LeftShoulder, JoyButton.RightShoulder }) Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = bumper, Pressed = false }); await Wait(0.2);
        GD.Print($"F sets an anchor for {set:0} s; {gone:0.0} m away, both bumpers return to {_player.Position.DistanceTo(spot):0.0} m from it");

        // Skills on a boar: the keys, then the trigger with face buttons, which must then do nothing else.
        foreach (var id in new[] { "power_strike", "battle_cry" }) _fight.Life.Skills[id] = new SkillState { Id = id, LastUsedMinute = _fight.Life.ClockMinutes };
        var boar = _creatures[0]; Stand(boar.Position + new Vector3(0, 0, -3), 0); boar.Provoke(); Press(Key.Key1, true); Press(Key.Key1, false); await Wait(0.1); Must(_fight.CurrentTechnique is null, "1 without Will does nothing");
        async System.Threading.Tasks.Task<bool> Ready() { _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp; boar.Foe.Hp = boar.Foe.MaxHp; Trigger(0); await Until(() => _fight.CurrentSwing is null && _fight.CurrentTechnique is null && !_fight.Dodging); boar.Foe.Hp = boar.Foe.MaxHp; _fight.FillWill(); return true; }
        await Ready(); Press(Key.Key1, true); Press(Key.Key1, false); await Wait(0.15); Must(_fight.CurrentTechnique is not null, "1 is Power Strike"); await Wait(0.6); Must(boar.Foe.Hp < boar.Foe.MaxHp - 15, "and it lands");
        await Wait(0.5); await Ready(); Press(Key.Key2, true); Press(Key.Key2, false); await Wait(0.2); Must(_fight.CrySecondsLeft > 0 && _fight.Shaken(boar.Foe), "2 is Battle Cry");
        await Wait(0.8); await Ready(); Trigger(1); await Wait(0.05); Pad(JoyButton.X, true); Pad(JoyButton.X, false); await Wait(0.15); Must(_fight.CurrentTechnique is not null && _fight.CurrentSwing is null, "the left trigger and X is Power Strike, not a swing");
        await Wait(1.1); await Ready(); Trigger(1); await Wait(0.05); var ground = _player.Lift; foreach (var b in new[] { JoyButton.A, JoyButton.B }) { Pad(b, true); Pad(b, false); await Wait(0.15); } Must(!_fight.Dodging && _player.Lift <= ground + 0.05f, "with the trigger held A and B neither jump nor dodge");
        Trigger(0); await Ready();

        // Magic: a page of its own, and a second set of four on the other trigger.
        boar.Forget(); foreach (var c in _creatures) c.Forget(); _fight.Advance(30); Stand(_world.Shrines[0] + StartAt, 0); await Wait(0.3); void Fill() => _fight.Life.Motes = _fight.MaxMotes;
        // The page for the bar, first with a gamepad and then with a mouse.
        var laid = _fight.SkillBar.ToList(); await Thumb(JoyButton.DpadRight); Must(_skills is not null, "D-pad right opens the page for the bar"); if (_skills is null) { Closing.Quit(GetTree(), 1); return; }
        await Thumb(JoyButton.A); var up = _skills.Picked; await Thumb(JoyButton.DpadRight); await Thumb(JoyButton.A); Must(up == laid[0] && _fight.SkillBar[0] == laid[1] && _fight.SkillBar[1] == laid[0], $"A picks up {laid[0]}, D-pad right and A change it with {laid[1]}");
        await Thumb(JoyButton.A); await Thumb(JoyButton.B); var put = _skills is { Picked: null }; await Thumb(JoyButton.B); Must(put && _skills is null && !_fight.Dodging && _player.Lift < 0.05f, "B puts a skill down again, then closes the page without a dodge");
        Press(Key.B, true); Press(Key.B, false); await Wait(0.4); Must(_skills is not null && !_held, "B on the keyboard opens it and frees the mouse"); await Hit(_skills!.At(laid[0])); await Wait(0.1); await Hit(_skills.At(laid[1])); await Wait(0.1); Must(_fight.SkillBar.SequenceEqual(laid), "two clicks put the bar back"); var tab = SkillsScreen.Tab; Press(Key.E, true); Press(Key.E, false); await Wait(0.1); var turned = SkillsScreen.Tab; await Thumb(JoyButton.LeftShoulder); Must(turned != tab && SkillsScreen.Tab == tab && _skills is not null, $"E turns the page to {turned}, and the left bumper back to {tab}"); await Hit(_skills!.Fixed["bar:3"]); await Wait(0.1); var fourth = _fight.Life.Bars.Now; await Hit(_skills.Fixed["bar:0"]); await Wait(0.1); Must(fourth == 3 && _fight.Life.Bars.Now == 0 && _fight.SkillBar.SequenceEqual(laid), "clicks take the fourth bar and the first again"); Press(Key.Escape, true); Press(Key.Escape, false); await Wait(0.3); Must(_skills is null && _held, "Esc closes it");
        Pad(JoyButton.DpadLeft, true); Pad(JoyButton.DpadLeft, false); await Wait(0.3); var paged = _weaving is not null; Pad(JoyButton.B, true); Pad(JoyButton.B, false); await Wait(0.3); Must(paged && _weaving is null && !_fight.Dodging, "D-pad left opens the Weaving page, and B closes it without a dodge");
        Press(Key.C, true); Press(Key.C, false); await Wait(0.4); Must(_weaving is not null && !_held, "C opens it and frees the mouse"); if (_weaving is null) { Closing.Quit(GetTree(), 1); return; }
        await Hit(_weaving.Open["ember_bolt"]); await Wait(0.2); Must(_weaving is null && _held && _fight.Learning == "ember_bolt", "a click takes up Ember Bolt"); Press(Key.Key3, true); Press(Key.Key3, false); await Wait(0.3); Must(_fight.Casting, "3 begins to weave it"); await Until(() => !_fight.Casting); Must(_fight.CastsOf("ember_bolt") == 1, "and one cast is counted");
        TrainSpells(_fight.Life); await Until(() => _fight.CurrentTechnique is null); Fill(); Press(Key.Key5, true); Press(Key.Key5, false); await Wait(0.15); Must(_fight.CurrentTechnique?.Id == _fight.SkillBar[4], $"5 is {_fight.SkillBar[4]}"); await Until(() => _fight.CurrentTechnique is null && _bolts.Flying == 0);
        Fill(); Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.TriggerRight, AxisValue = 1 }); await Wait(0.05); Pad(JoyButton.X, true); Pad(JoyButton.X, false); await Wait(0.15); Must(_fight.CurrentTechnique?.Id == _fight.SkillBar[4] && _fight.CurrentSwing is null && !_fight.Guarding, "so is the right trigger and X, which neither swings nor guards"); Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.TriggerRight, AxisValue = 0 });
        await Until(() => _fight.CurrentTechnique is null && _bolts.Flying == 0); _fight.Life.Motes = 0; Press(Key.Key5, true); Press(Key.Key5, false); await Wait(0.1); Must(_fight.CurrentTechnique is null, "without motes 5 does nothing"); _fight.Life.Learning = null; Stand(boar.Position + new Vector3(0, 0, -3), 0); boar.Provoke(); foreach (var spell in _fight.Weavable) _fight.Life.Skills.Remove(spell.Id); foreach (var spell in _fight.Weavable) _fight.Life.Counters[LiveCounters.Casts(spell.Id)] = 0;

        // What is nearly earned moves with the blow that adds to it, while the fight goes on.
        var deeds = new Dictionary<string, double> { [Counters.DamageTaken] = 450, [Counters.NearDeathFights] = 16, [Counters.Ambushes] = 7, [Counters.TerrorFoesFaced] = 5 }; foreach (var (deed, by) in deeds) _fight.Life.Counters[deed] = by;
        await Wait(0.2); var told = _hud.Hints; await Until(() => _hud.Hints[0] != told[0] || !_fight.InFight);
        Must(_fight.InFight && _hud.Hints[0] != told[0] && _fight.Life.Counter(Counters.DamageTaken) == 450, $"progress shows during the fight: {told[0]}, then {_hud.Hints[0]}");
        Must(told.Count == 3 && _hud.HintCard.GetGlobalRect().End.Y < _hud.HintCard.GetViewportRect().Size.Y, $"the three nearest skills show at once: {string.Join("; ", told)}"); var tall = _hud.HintCard.Size.Y;
        foreach (var deed in deeds.Keys.Skip(1)) _fight.Life.Counters[deed] = 0; await Wait(0.2); Must(_hud.Hints.Count == 1 && _hud.HintCard.Size.Y < tall * 0.6f, "and the card shrinks when only one is left");
        _fight.Life.Counters[Counters.DamageTaken] = 0; boar.Forget(); await Wait(0.2);

        // Belongings and a market stall, first with a gamepad and then with keys and a mouse.
        foreach (var c in _creatures) c.Forget(); _fight.Advance(30); Stand(_world.Shrines[0] + StartAt, 0); await Wait(0.3); var own = _fight.Life.Belongings!; var sword = own.Main; own.Goods.Clear(); own.Coin = 25;
        await Thumb(JoyButton.Back); Must(_bag is not null, "the pad's Back opens the belongings"); if (_bag is null) { Closing.Quit(GetTree(), 1); return; }
        await Thumb(JoyButton.A); await Thumb(JoyButton.A); Must(own.Main is null && own.Bag.Contains(sword!), "A picks the sword, and A again puts it into the bag"); await Thumb(JoyButton.B); if (_bag is not null) await Thumb(JoyButton.B); Must(_bag is null && !_fight.Dodging && _player.Lift < 0.05f, "B closes the page without a dodge");
        Press(Key.I, true); Press(Key.I, false); await Wait(0.4); Must(_bag is not null && !_held, "I opens it and frees the mouse"); if (_bag is null) { Closing.Quit(GetTree(), 1); return; }
        await Hit(_bag.Open.First(o => o.Name == Things.Name(_content, sword!)).On); await Wait(0.1); await Hit(_bag.Actions["wear"]); await Wait(0.1); Must(ReferenceEquals(own.Main, sword), "two clicks put the sword in the hand again"); Press(Key.Escape, true); Press(Key.Escape, false); await Wait(0.3); if (_bag is not null) { Press(Key.Escape, true); Press(Key.Escape, false); await Wait(0.3); } Must(_bag is null && _held, "Esc closes it");

        // The belt, with keys and with a gamepad.
        own.Goods["healing_draught"] = 2; own.Goods["mana_draught"] = 1; _fight.Life.Hp = 10; _fight.Life.Motes = 0; Press(Key.Z, true); Press(Key.Z, false); await Wait(0.1); Must(_fight.AtHand == "mana_draught", "Z puts the next thing at hand"); Press(Key.X, true); Press(Key.X, false); await Wait(0.2); Must(_fight.Taking == "mana_draught", "X drinks it"); Press(Key.Q, true); Press(Key.Q, false); await Wait(0.1); Must(_fight.Taking is null && _fight.Dodging && own.Goods["mana_draught"] == 1, "a dodge breaks it off"); await Wait(1);
        await Thumb(JoyButton.RightStick); Must(_fight.AtHand == "healing_draught", "pressing the right stick puts the next thing at hand"); foreach (var down in new[] { true, false }) foreach (var bumper in new[] { JoyButton.LeftShoulder, JoyButton.RightShoulder }) { Pad(bumper, down); await Wait(0.05); } await Wait(0.1); Must(_fight.Taking is null, "both bumpers together don't use the belt");
        Pad(JoyButton.RightShoulder, true); await Wait(0.1); Must(_fight.Taking is null, "the right bumper waits until it is let go"); Pad(JoyButton.RightShoulder, false); await Wait(0.2); Must(_fight.Taking == "healing_draught", "and then drinks"); await Wait(1.2); Must(own.Goods["healing_draught"] == 1 && _fight.Life.Hp > 20, "a second later it has worked"); own.Goods.Clear();
        foreach (var c in _creatures) if (c.Kind == Kind.Battlemage) c.MoveTo(_world.On(Land.Town.X, Land.Town.Y + 60)); var front = Town.Stalls[1] + Vector2.FromAngle(Mathf.DegToRad(-Town.StallTurns[1] + 90)) * 2.6f; var by_stall = _world.On(front.X, front.Y); Stand(by_stall with { Y = _world.Floor(by_stall + Vector3.Up) }, 0); await Wait(0.4);
        await Thumb(JoyButton.Y); await Wait(0.2); Must(_bag is not null, "Y at a stall trades"); if (_bag is null) { Closing.Quit(GetTree(), 1); return; }
        await Thumb(JoyButton.A); await Thumb(JoyButton.A); Must(own.Goods.Values.Sum() == 1 && own.Coin == 14, $"A picks and A buys: {string.Join(", ", own.Goods.Keys)} for 11, a tenth more while the Crown is wary"); var bought = Things.Name(_content, own.Goods.Keys.First(), 1); await Thumb(JoyButton.B); if (_bag is not null) await Thumb(JoyButton.B); Must(_bag is null, "B leaves the stall");
        Press(Key.E, true); Press(Key.E, false); await Wait(0.4); Must(_bag is not null, "so does E"); if (_bag is null) { Closing.Quit(GetTree(), 1); return; }
        await Hit(_bag.Open.Last(o => o.Name == bought).On); await Wait(0.1); await Hit(_bag.Actions["sell"]); await Wait(0.1); Must(own.Goods.Count == 0 && own.Coin == 18, "two clicks sell it for 4"); Press(Key.I, true); Press(Key.I, false); await Wait(0.3); if (_bag is not null) { Press(Key.I, true); Press(Key.I, false); await Wait(0.3); } Must(_bag is null && _held, "I closes it");

        // Work at a station and an herb to pick, first with a gamepad and then with keys and a mouse.
        var bench = _stations.All.First(s => s.Id == Crafting.Workbench); var beside = bench.At + bench.Look.GlobalBasis.Z.Normalized() * 1.6f; own.Goods["linen"] = 3; own.Goods["oak"] = 2; Stand(beside with { Y = _world.Floor(beside + Vector3.Up) }, 0); await Wait(0.4);
        await Thumb(JoyButton.Y); await Wait(0.2); Must(_craft is not null && !_held, "Y at the workbench opens the work, and frees the mouse"); if (_craft is null) { Closing.Quit(GetTree(), 1); return; }
        await Thumb(JoyButton.A); await Thumb(JoyButton.A); await Wait(0.2); var began = _fight.Work?.Id; await Thumb(JoyButton.B); if (_craft is not null) await Thumb(JoyButton.B); Must(began is not null && _craft is null && _fight.Work?.Id == began && !_fight.Dodging, $"A picks and A begins {began}, and B leaves the page while the work goes on");
        await Walk(Key.S); await Walk(Key.S); await Walk(Key.S); Must(_fight.Work is null, "walking off stops it"); own.Goods["linen"] = 3; Stand(beside with { Y = _world.Floor(beside + Vector3.Up) }, 0); await Wait(0.3);
        Press(Key.E, true); Press(Key.E, false); await Wait(0.4); Must(_craft is not null, "so does E"); if (_craft is null) { Closing.Quit(GetTree(), 1); return; }
        await Hit(_craft.Open.Find(o => o.What.Id == "bandage").On); await Wait(0.1); await Hit(_craft.Actions["one"]); await Wait(0.2); Must(_fight.Work?.Id == "bandage", "two clicks begin bandages"); await Hit(_craft.Actions["stop"]); await Wait(0.1); Must(_fight.Work is null, "and one stops them"); for (var i = 0; i < 2 && _craft is not null; i++) { Press(Key.Escape, true); Press(Key.Escape, false); await Wait(0.3); } Must(_craft is null && _held, "Escape puts it down, then leaves");
        var herb = _growing.All.First(s => s.Material == "sunwort"); Stand(herb.At + new Vector3(1.2f, 0, 0), -Mathf.Pi / 2); await Wait(0.3); await Thumb(JoyButton.Y); await Wait(0.2); Must(_fight.Gathering == "sunwort", "Y picks an herb"); await Walk(Key.D); Must(_fight.Gathering is null && _growing.Here(herb), "moving breaks it off"); own.Goods.Clear();

        // A talk, first with a gamepad and then with keys and a mouse.
        _world.Age = WorldClock.AgeAt(_world.Days, 12); await Wait(0.3); var posy = _folk.All.First(p => p.Def.Id == "posy_millard"); Stand(posy.Position + new Vector3(1.3f, 0, 0), -Mathf.Pi / 2); await Wait(0.3);
        await Thumb(JoyButton.Y); await Wait(0.2); Must(_talk?.Who == posy.Def && !_held, "Y beside a person talks, and frees the mouse"); if (_talk is null) { Closing.Quit(GetTree(), 1); return; }
        await Thumb(JoyButton.A); Must(_fight.Life.People[posy.Def.Id].Lines == 1, $"A passes the time of day: {_talk.Says}"); await Thumb(JoyButton.DpadRight); await Thumb(JoyButton.A); Must(_talk.Choices.ContainsKey("warm"), "the pad moves to a question, and A opens the ways to ask it"); await Thumb(JoyButton.B); Must(_talk is not null && _talk.Choices.ContainsKey("chat"), "B goes one step back"); await Thumb(JoyButton.B); Must(_talk is null && !_fight.Dodging, "and then leaves without a dodge");
        Press(Key.E, true); Press(Key.E, false); await Wait(0.4); Must(_talk is not null, "so does E"); if (_talk is null) { Closing.Quit(GetTree(), 1); return; }
        await Hit(_talk.Choices["ask.news"]); await Wait(0.1); await Hit(_talk.Choices["warm"]); await Wait(0.1); Must(_fight.Life.People[posy.Def.Id].Asked.ContainsKey("news"), $"two clicks ask: {_talk.Says}"); Press(Key.Escape, true); Press(Key.Escape, false); await Wait(0.3); Must(_talk is null && _held, "Esc leaves");

        Titles.Earn(_fight.Life, "giant_slayer"); Titles.Earn(_fight.Life, "monster_hunter"); var worn = Titles.Shown(_fight.Life); Press(Key.T, true); Press(Key.T, false); await Wait(0.1); GD.Print($"T changes the title from {worn} to {Titles.Shown(_fight.Life)}");

        // Evolve: the pad opens the page and closes it, R opens it, the mouse chooses twice, and Space skips the rest.
        MakeReady(); foreach (var c in _creatures) c.Forget(); _fight.Advance(30); Stand(_world.Shrines[0] + StartAt, 0); await Wait(0.3);
        void Tap(JoyButton button) { Pad(button, true); Pad(button, false); }
        var bar = _fight.SkillBar; Tap(JoyButton.DpadDown); await Wait(0.3); var opened = _tree is not null; Tap(JoyButton.B); await Wait(0.3); Must(opened && _tree is null && !_fight.Dodging, "D-pad down opens the evolution page, and B closes it without a dodge");
        Press(Key.R, true); Press(Key.R, false); await Wait(0.3); Must(_tree is not null && !_held, "R opens the page and frees the mouse");
        if (_tree is null) { Closing.Quit(GetTree(), 1); return; }
        var pick = _tree.Open.First(); await Hit(pick.Value); Must(_change is null && _tree is not null, "one click only asks"); await Hit(pick.Value); Must(_change is not null && _held, "a second click begins the change");
        await Wait(1.3); var stood = _player.Position; Press(Key.Space, true); Press(Key.Space, false); await Until(() => _change is null); await Wait(0.2); Must(_fight.Life.FormId == pick.Key && _player.Lift < 0.05f && _player.Position.DistanceTo(stood) < 0.1f, $"Space skips to the end, without a jump: now {Evolution.Name(_fight.Life)}");
        Must(bar.Count == 2 && _fight.SkillBar.SequenceEqual(bar), $"the skill bar is the same after evolving: {string.Join(", ", _fight.SkillBar)}");
        Stand(boar.Position + new Vector3(0, 0, -3), 0); boar.Provoke(); await Ready(); Press(Key.Key1, true); Press(Key.Key1, false); await Wait(0.15); Must(_fight.CurrentTechnique is not null, "1 is still Power Strike"); await Wait(0.6); Must(boar.Foe.Hp < boar.Foe.MaxHp - 15, "and it still lands"); boar.Forget(); await Wait(0.5); _fight.Advance(30);

        // Through the ruin's door and back, and in again.
        async System.Threading.Tasks.Task Use() { Press(Key.E, true); Press(Key.E, false); await Wait(1.2); }
        Stand(_dungeon.Door, 0); await Wait(0.2); await Use(); var under = Dungeon.Under(_player.Position); var below = _hud.PlaceName; Stand(_dungeon.Landing, 0); await Wait(0.2); await Use(); GD.Print($"E goes under the ruin {under}, and comes back up {!Dungeon.Under(_player.Position)}. The corner says {below}, then {_hud.PlaceName}");
        await Use();

        // Two foes in earshot, one of them behind the wall between two rooms: a cry reaches only the other.
        var heard = _dungeon.All.First(d => d.Kind == Kind.Bandit); var walled = _dungeon.All.First(d => d.Kind == Kind.Boar); Vector3 Below(float x, float z) => _dungeon.GlobalPosition + new Vector3(x, 0, z);
        Stand(Below(-8, 26), 0); heard.MoveTo(Below(-5, 27)); walled.MoveTo(Below(-17.2f, 24.5f)); heard.Provoke(); walled.Provoke(); _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp; _fight.FillWill();
        Press(Key.Key2, true); Press(Key.Key2, false); await Wait(0.3); var apart = walled.Position.DistanceTo(_player.Position);
        Must(_fight.Shaken(heard.Foe) && !_fight.Shaken(walled.Foe) && walled.Angry && apart < _content.Config.Assumed.LiveCombat.BattleCryMeters, $"a cry doesn't reach a foe behind a wall, {apart:0.0} m away");
        heard.Forget(); walled.Forget();

        // The guardian: the core waits for it, it never follows anyone out, and it heals once they are gone.
        var guard = _dungeon.Guardian; var struck = 0; guard.Attacked += (_, blow) => { if (blow.Outcome != BlowOutcome.Missed) struck++; }; void Heal() => _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp;
        Heal(); Stand(Below(0, 58), 0); await Wait(0.1); Press(Key.E, true); Press(Key.E, false); await Wait(0.2); Must(!_dungeon.State.Dark && _dungeon.Offer(_player.Position, false, () => { }, _ => { }) is null, "the core can't be shattered past its guardian");
        guard.Provoke(); guard.Foe.Hp = guard.Foe.MaxHp / 2; var strayed = 0f; Stand(Below(0, 41.6f), 0);   // in the hall's mouth, where it still comes for them
        for (var i = 0; i < 60; i++) { Heal(); await Wait(0.1); var at = guard.Position - _dungeon.GlobalPosition; strayed = Math.Max(strayed, 44 - at.Z); }
        Stand(Below(0, 30), 0); await Until(() => { Heal(); return guard.Foe.Hp >= guard.Foe.MaxHp; }); Must(strayed <= 0.01f && struck > 0 && guard.Foe.Hp >= guard.Foe.MaxHp, $"the guardian reaches into the hall ({struck} blows), stays in its room and heals once the player leaves");
        foreach (var one in _dungeon.All) one.Forget(); _dungeon.State.Shatter(); await Wait(0.5);

        // Fall to a boar down there, then go through every button between two lives.
        async System.Threading.Tasks.Task Push(Node screen, string word)
        {
            if (screen.FindChildren("*", "Button", true, false).Cast<Button>().FirstOrDefault(b => b.Text == Ui.Word(_content, word)) is { } button) await Hit(button); else Must(false, $"a button that says {word}");
        }
        _fight.Life.Hp = 1; _player.Place(_dungeon.All.First(d => d.Kind == Kind.Boar).Position + new Vector3(2.4f, 0, 0), 0); await Until(() => _fallen is not null); await Wait(3); GD.Print($"Fell to {_fight.KilledBy}, {FallenScreen.Clock(_fight.RevivalSecondsLeft)} left");
        await Push(_fallen!, "fallen.help"); GD.Print($"Help called {_fallen!.CalledFor >= 0}");
        await Push(_fallen, "fallen.watch"); var watching = _fallen.Watching; Press(Key.Escape, true); Press(Key.Escape, false); await Wait(0.1); GD.Print($"Watching {watching}, after Esc {_fallen.Watching}");
        // Letting go works by keys and by gamepad too, from the first choice, which has the focus by itself.
        var let = _fallen.LetGoButton; async System.Threading.Tasks.Task Strike(Key key) { Press(key, true); await Wait(0.05); Press(key, false); await Wait(0.15); }
        Must(_fallen.HelpButton.HasFocus(), "the first choice has the focus"); await Strike(Key.Right); await Strike(Key.Right); var there = let.HasFocus(); await Strike(Key.Enter); Must(there && let.Text == Ui.Word(_content, "fallen.sure") && !_fight.LifeOver, "right twice and Enter reach \"Let go\", which asks first");
        await Until(() => let.Text == Ui.Word(_content, "fallen.let_go")); Ask(() => Ui.Word(_content, "close.hour", "59:00"), "close.close"); await Wait(0.2); var asked = _asking is not null; await Strike(Key.Enter); Must(asked && _asking is null && _fallen.HelpButton.HasFocus(), "after staying, the choices have the focus again");
        await Thumb(JoyButton.DpadRight); await Thumb(JoyButton.DpadRight); there = let.HasFocus(); await Thumb(JoyButton.A); var once = _fight.LifeOver; await Thumb(JoyButton.A); Must(there && !once && _fight.LifeOver, "a gamepad reaches it too, and the second press ends the life");
        await Until(() => _drift is not null); await Wait(1);
        var telling = _drift!.Telling; Click(MouseButton.Left, true); Click(MouseButton.Left, false); await Wait(0.2); Must(telling && !_drift.Telling, "a click skips the story");
        var left = _drift.Chosen; await Hit(_drift.FirstCard); Must(_drift.Chosen == left + 1, "a click picks an imprint");
        await Push(_drift, "drift.reborn"); Must(_drift.Reborn is not null, "a click is reborn");
        if (_drift.Birthrights is null) { Closing.Quit(GetTree(), 1); return; }
        await Until(_drift.Birthrights.Cards[2].CanProcess); var shut = !_drift.CanWake; await Hit(_drift.Birthrights.Cards[2]); Must(shut && _drift.CanWake, "waking waits for a birthright, and a click picks one"); await Wait(0.3);
        Press(Key.Enter, true); Press(Key.Enter, false); await Until(() => _drift is null); await Wait(0.8);
        if (Outfit.CanHold(_fight.Life)) { Must(_arming is not null, "the next life is asked for a weapon too"); if (_arming is not null) { await Hit(_arming.Choices[3]); await Hit(_arming.Take); await Until(() => _arming is null); await Wait(0.5); } Must(_fight.Life.Belongings?.Main?.Kind == Outfit.FirstWeapons(_content)[3].Kind, $"two clicks begin it with a {_fight.Life.Belongings?.Main?.Kind}"); }
        w = await Walk(Key.W);
        GD.Print($"Woke as {_fight.Life.Race.Id} holding {_fight.Life.Birthright?.Id} with {_fight.Life.Hp:0} HP, life {_soul.Lives + 1}, W {w.Length():0.0}, in the open {!Dungeon.Under(_player.Position) && _world.Below is null}, core whole again {!_dungeon.State.Dark}");

        // A Dwarf's Deep Forge, far from any forge: with a gamepad, then with keys and a mouse.
        _race = "dwarf"; BeginLife(Holding(null)); await Wait(0.3); if (_arming is not null) { await Hit(_arming.Take); await Until(() => _arming is null); } foreach (var c in _creatures) c.Forget(); own = _fight.Life.Belongings!; own.Goods["iron"] = 6; Stand(_world.On(60, 40), 0); await Wait(0.5);
        await Thumb(JoyButton.Back); Must(_bag?.Forge is not null, "a Dwarf's things have a button for the Deep Forge"); if (_bag?.Forge is null) { Closing.Quit(GetTree(), 1); return; }
        for (var i = 0; i < 12 && !_bag.Forge.HasFocus(); i++) await Thumb(i % 3 == 2 ? JoyButton.DpadLeft : JoyButton.DpadDown); Must(_bag.Forge.HasFocus(), "the pad's cross reaches it"); await Thumb(JoyButton.A); await Wait(0.2); Must(_craft is not null && _bag is null && !_held, "A opens the forge's page");
        if (_craft is null) { Closing.Quit(GetTree(), 1); return; }
        await Thumb(JoyButton.A); await Thumb(JoyButton.A); await Wait(0.2); var forged = _fight.Work; for (var i = 0; i < 2 && _craft is not null; i++) await Thumb(JoyButton.B); Must(forged?.Station == Crafting.Forge && _craft is null && _fight.Work == forged, $"A picks and A begins {forged?.Id}, and it goes on without the page"); await Walk(Key.S); await Walk(Key.S); await Walk(Key.S); Must(_fight.Work is null, "walking off stops it");
        Press(Key.I, true); Press(Key.I, false); await Wait(0.4); if (_bag?.Forge is { } to) await Hit(to); await Wait(0.2); Must(_craft is not null && _bag is null, "I and a click open it too"); for (var i = 0; i < 2 && _craft is not null; i++) { Press(Key.Escape, true); Press(Key.Escape, false); await Wait(0.3); } Must(_craft is null && _held, "Escape leaves");
        Closing.Quit(GetTree(), missed == 0 ? 0 : 1);
    }

    /// <summary>The Human in the game's own light, near and from all sides, for judging the model.</summary>
    private async void TakeTurntable()
    {
        Directory.CreateDirectory(_turntable!); _hud.Visible = false;
        void Sky(double hour, Weather weather) => _world.Hold = new SkyNow(hour, weather, weather, 1);
        Sky(10, Weather.Clear);
        for (var i = 0; i < 20; i++) { Tick(1 / 60f, new Intent()); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        var p = _player.Position; var sun = Mathf.DegToRad(20);
        foreach (var (name, turn, height, look, back, fov) in new[] {
            ("face-front", 0f, 1.71f, 1.71f, 1.6f, 21f), ("face-three", 38f, 1.72f, 1.71f, 1.6f, 21f), ("face-side", 90f, 1.72f, 1.71f, 1.6f, 21f), ("face-other", -42f, 1.74f, 1.71f, 1.6f, 21f), ("face-back", 160f, 1.76f, 1.70f, 1.6f, 22f),
            ("body-front", 0f, 1.05f, 0.94f, 5.0f, 25f), ("body-three", 35f, 1.2f, 0.94f, 5.0f, 25f), ("body-side", -90f, 1.05f, 0.94f, 5.0f, 25f), ("body-back", 150f, 1.2f, 0.94f, 5.0f, 25f),
            ("night-face", 38f, 1.72f, 1.71f, 1.6f, 21f), ("night-body", 35f, 1.2f, 0.94f, 5.0f, 25f), ("sunset-body", 35f, 1.2f, 0.94f, 5.0f, 25f), ("rain-body", 35f, 1.2f, 0.94f, 5.0f, 25f) })
        {
            Sky(name.StartsWith("night") ? 23 : name.StartsWith("sunset") ? 18.2 : 10, name.StartsWith("rain") ? Weather.Rain : Weather.Clear);
            // The body turns, not the camera, so every picture has the same sun.
            _player.Rotation = new Vector3(0, sun - Mathf.DegToRad(turn), 0);
            _camera.Look(p + new Vector3(Mathf.Sin(sun), 0, Mathf.Cos(sun)) * back + Vector3.Up * height * _player.Tall, p + Vector3.Up * look * _player.Tall, fov);
            for (var i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_turntable!, name + ".png"));
        }
        Sky(10, Weather.Clear);
        // Every move at its telling moments, as one sheet.
        var clips = (AnimationPlayer)_player.FindChild("AnimationPlayer", true, false); var tiles = new List<Image>();
        _player.Rotation = new Vector3(0, sun - 0.7f, 0); _camera.Look(p + new Vector3(Mathf.Sin(sun), 0, Mathf.Cos(sun)) * 5.2f + Vector3.Up * 1.3f, p + Vector3.Up * 0.9f, 28);
        foreach (var (clip, at) in new[] { ("walk", 0.12), ("run", 0.0), ("run", 0.15), ("sprint", 0.12), ("jump", 0.2), ("fall", 0.2), ("ready", 0.0), ("swing1", 0.1), ("swing1", 0.21), ("swing2", 0.09), ("swing2", 0.21), ("swing3", 0.21), ("swing3", 0.36), ("guard", 0.0), ("parry", 0.09), ("dodge", 0.16), ("hurt", 0.09), ("rise", 0.0) })
        {
            if (_player.FindChild("sword*", true, false) is Node3D sword) sword.Visible = clip is not ("walk" or "run" or "sprint" or "jump" or "fall" or "rise");
            clips.Play(clip); clips.Seek(at, true); clips.Pause();
            for (var i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var tile = GetViewport().GetTexture().GetImage(); tile.Resize(tile.GetWidth() * 440 / tile.GetHeight(), 440, Image.Interpolation.Lanczos); tiles.Add(tile);
        }
        var size = tiles[0].GetSize(); var sheet = Image.CreateEmpty(size.X * 6, size.Y * 3, false, tiles[0].GetFormat());
        for (var i = 0; i < tiles.Count; i++) sheet.BlitRect(tiles[i], new Rect2I(Vector2I.Zero, size), new Vector2I(i % 6 * size.X, i / 6 * size.Y));
        sheet.SavePng(Path.Combine(_turntable!, "moves.png"));
        Closing.Quit(GetTree());
    }


    /// <summary>"--fights=FOLDER": one picture of each kind of creature about to strike. Nothing is drawn between pictures, so it runs fast; "--fixed-fps 60" keeps the time right.</summary>
    private async void TakeFightShots()
    {
        Directory.CreateDirectory(_fightShots!); var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        async System.Threading.Tasks.Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        await Frames(5);
        foreach (var kind in Kind.All)
        {
            if (only is not null && !only.Contains(kind.Id)) continue;
            var foe = _creatures.Find(c => c.Kind == kind)!; var way = foe.Room < 0 ? kind == Kind.Battlemage ? new Vector3(0, 0, -1) : new Vector3(0, 0, 1) : new Vector3(-0.8f, 0, foe.Kind == Kind.Mimic ? 0.05f : -0.6f).Normalized();
            if (foe.Room >= 0) { _dungeon.Visible = true; _world.Below = 1; }
            _fight.Advance(30); _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp; Stand(foe.Position + way * Math.Min(4.5f, kind.Moves[0].From * 1.6f), Mathf.Atan2(-way.X, -way.Z) + 0.55f); _player.Yaw = Mathf.Atan2(-way.X, -way.Z);
            if (foe.Hidden) foe.Wake(); else foe.Provoke();
            RenderingServer.RenderLoopEnabled = false;   // needs --fixed-fps
            for (var i = 0; i < 900 && foe.BlowIn is not < 0.22f; i++) { Tick(1 / 60f, new Intent { Guard = i > 30 }); await Frames(1); }
            RenderingServer.RenderLoopEnabled = true; await Frames(4); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(_fightShots!, kind.Id + ".jpg"), 0.92f); foe.Forget(); if (foe.Room >= 0) { _dungeon.Visible = false; _world.Below = null; }
        }
        Closing.Quit(GetTree());
    }

    private async void TakeShots()
    {
        Directory.CreateDirectory(_shots!);
        async System.Threading.Tasks.Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async System.Threading.Tasks.Task Save(string name) { await Frames(3); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_shots!, name + ".png")); }
        async System.Threading.Tasks.Task Run(float seconds, Func<Intent> want, Func<bool>? until = null) { for (var t = 0f; t < seconds && until?.Invoke() != true; t += 1 / 60f) { Tick(1 / 60f, want()); await Frames(1); } }
        var none = new Intent(); await Frames(30);
        await Run(1, () => none); await Save("1-shrine");
        _hud.Visible = false;
        var p = _player.Position;
        _camera.Look(p + new Vector3(0.75f, 1.62f, 1.9f), p + new Vector3(0, 1.36f, 0), 32); await Save("2-face");
        _camera.Look(p + new Vector3(2.2f, 1.2f, 3.6f), p + new Vector3(0, 0.86f, 0), 34); await Save("3-body");
        _camera.Look(p + new Vector3(-9, 5.5f, -13), p + new Vector3(4, 0.5f, 14), 55); await Save("4-land");
        var b = _creatures[1]; _camera.Look(b.Position + b.Facing * 3.4f + b.Facing.Rotated(Vector3.Up, 1.57f) * 3.0f + Vector3.Up * 1.4f, b.Position + Vector3.Up * 0.75f, 38); await Save("5-boar");
        _camera.Release(); _hud.Visible = true;
        await Run(2.2f, () => new Intent { Move = new Vector3(0.12f, 0, 1).Normalized(), Sprint = true }); await Save("6-run");
        _bot = new Bot(7); var bot = _bot; Intent Play() => bot.Think(_player, _creatures, _fight);
        await Run(30, Play, () => _creatures.Exists(x => x.BlowIn is < 0.35f)); await Save("7-warning");
        await Run(20, Play, () => _blows.GetValueOrDefault(BlowOutcome.Parried) > 0); await Run(0.05f, Play); await Save("8-stopped");
        await Run(60, Play, () => _fight.Life.Counter(Counters.BlocksMade) + _fight.BlocksThisFight >= 12); await Save("8b-hint");
        var hits = 0; _player.Struck += (_, _, step) => { if (step == 2) hits++; };
        await Run(20, Play, () => hits > 0); await Run(0.05f, Play); await Save("9-heavy");
        await Run(600, Play, () => _fight.Life.Skills.ContainsKey("parry")); await Run(1.2f, Play); await Save("10-parry-earned");
        Report(); Closing.Quit(GetTree());
    }

    /// <summary>From a fall to the next life, one picture at each step.</summary>
    private async void TakeDeathShots()
    {
        Directory.CreateDirectory(_deathShots!); var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        async System.Threading.Tasks.Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async System.Threading.Tasks.Task Save(string name) { if (only is not null && !only.Contains(name)) return; RenderingServer.RenderLoopEnabled = true; await Frames(3); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_deathShots!, name + ".png")); GD.Print($"Saved {name} after {Time.GetTicksMsec() / 1000} s"); RenderingServer.RenderLoopEnabled = false; }   // nothing is drawn between pictures: on a machine without a graphics card that takes most of the time
        async System.Threading.Tasks.Task Run(float seconds, Func<bool>? until = null) { for (var t = 0f; t < seconds && until?.Invoke() != true; t += 1 / 30f) { Tick(1 / 30f, _bot!.Think(_player, _creatures, _fight)); await Frames(1); } }
        RenderingServer.RenderLoopEnabled = false; await Frames(20);
        _fight.Life.Hp *= 0.15; Stand(_creatures[1].Position + new Vector3(0, 0, -5), 0);   // a short last fight
        await Run(300, () => _fallen is not null); await Run(2.5f); await Save("1-fallen");
        _fallen!.Call(); await Run(3); await Save("2-called");
        _fallen!.Watch(true); await Run(1); await Save("3-watching"); _fallen!.Watch(false);
        _fight.Advance(52 * 60); await Run(0.5f); await Save("4-thin-thread");
        _fight.LetGo(); await Run(5, () => _drift is not null); await Run(1.2f); await Save("5-eulogy-begins");
        await Run(9); await Save("6-drift"); _drift!.ChooseFirst(); await Run(0.4f); await Save("7-chosen");
        _drift!.BeReborn(); await Run(1.2f); await Save("8-drawing"); await Run(4.3f); await Run(1.5f); await Save("9-born"); _drift.PickBirthright(); await Run(0.4f); await Save("9b-birthright");
        _drift!.Wake(); await Run(1.2f); await Save("10-second-life");
        Closing.Quit(GetTree());
    }
}
