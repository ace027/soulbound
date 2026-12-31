using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--clip=NAME" or "--clip=NAME:SECONDS": plays one staged shot for a video, with a moving camera and no on-screen display ("--hud" keeps it). Meant for Godot's movie writer; tools/record.py runs it and cuts the result. It prints which frames belong to the shot, because the staging before it is recorded too.</summary>
public partial class Main
{
    private const float WideFov = 52;
    private Bot? _clipBot;
    private bool _clipHud;

    private async void TakeClip(string what)
    {
        try
        {
            var parts = what.Split(':'); if (parts[0].EndsWith("+hud")) { _clipHud = true; parts[0] = parts[0][..^4]; } float? seconds = parts.Length > 1 ? float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture) : null;
            await Frame();
            await (parts[0] switch
            {
                "valley" => Valley(seconds ?? 5), "day" => DayPasses(seconds ?? 6), "run" => RunToTown(seconds ?? 5),
                "human" or "elf" or "slime" => Portrait(parts[0], seconds ?? 5),
                "fight" => Skirmish(seconds ?? 8), "dungeon" => ByTheCore(seconds ?? 8), "evolve" => BecomeMore("human"),
                "evolve-slime" or "evolve-goblin" or "evolve-beastfolk" or "evolve-elf" or "evolve-dwarf" => BecomeMore(parts[0][7..]),
                "dawn" => Morning(seconds ?? 6), "rain" => RainInTown(seconds ?? 5), "bridge" => Walk("bridge", seconds ?? 6, 9.5, 0.7f, new(20, 150), new(20, 173), new(20, 196), new(20, 236)),
                "gate" => Walk("gate", seconds ?? 7, 10.5, 0.35f, new(20, 180), new(20, 236), new(20, 252)), "temple" => Walk("temple", seconds ?? 4, 14, -0.5f, new(20, 274), new(20, 288), new(20, 294.5f)), "river" => Walk("river", seconds ?? 6, 16.5, 0.9f, new(-60, 150), new(-60, 190)),
                "block" => Blocks(seconds ?? 7), "guard" => TimedGuard(seconds ?? 6), "strike" => OneSkill("power_strike", seconds ?? 5), "cry" => OneSkill("battle_cry", seconds ?? 5), "slime-fight" => SlimeFight(seconds ?? 6),
                "play-walk" => PlayWalk(seconds ?? 8), "play-boar" => PlayFight(seconds ?? 12, "human", false, Boars().Take(1)), "play-slime" => PlayFight(seconds ?? 12, "slime", false, Boars().Take(1)), "play-raiders" => PlayFight(seconds ?? 12, "human", true, _creatures.Where(c => c.Kind == Kind.Raider && c.Room < 0)),
                "play-door" => PlayDoor(seconds ?? 8), "play-dungeon" => PlayRoom(seconds ?? 14, 0), "play-boars" => PlayRoom(seconds ?? 14, 2), "play-guardian" => PlayRoom(seconds ?? 16, 4),
                "place" => FindPlace(seconds ?? 6), "tree" => PageOfForms(seconds ?? 6),
                "fall" => LastBlow(seconds ?? 5), "fallen" => HourOfTheSoul(seconds ?? 7), "drift" => InTheDrift(seconds ?? 12), "reborn" => RebornAs("slime", seconds ?? 8),
                "play-sneak" => Sneaking(seconds ?? 17), "sneak" => Behind(seconds ?? 9), "fight-far" => FarFight(seconds ?? 10), "play-mercy" => Mercy(seconds ?? 13), "judged" => Judged(seconds ?? 7), "kneeling" => Close(seconds ?? 7), "standing" => Standing12(seconds ?? 16),
                "play-lightning" => Lightning(seconds ?? 12), "play-struck" => Struck(seconds ?? 8), "lightning" => FarStrike(seconds ?? 10), "play-fall" => Falling(seconds ?? 6), "storm" => StormyNight(seconds ?? 14),
                "play-talk" => Talk(seconds ?? 16, "posy_millard"), "talk-ways" => Talking(seconds ?? 14, "posy_millard", null, (2, "ask.news")), "talk-lie" => Talking(seconds ?? 14, "posy_millard", null, (1.5f, "ask.self"), (4.5f, "lie"), (10.5f, "leave"), (11.2f, "again")),
                "talk-friend" => Talking(seconds ?? 14, "posy_millard", (l, p) => { for (var i = 0; i < 4; i++) People.Remember(l, p, "talk"); l.Belongings!.Goods["steel"] = 5; }, (2, "chat"), (4.5f, "gift"), (6.5f, "give.steel")),
                "people-close" => Tavern(seconds ?? 12), "people" => Townsfolk(seconds ?? 14, 12, 12), "people-none" => Townsfolk(seconds ?? 14, 12, 12, empty: true), "people-evening" => Townsfolk(seconds ?? 14, 19.6, 19.6), "people-home" => Townsfolk(seconds ?? 14, 21.95, 21.95 + (seconds ?? 14) / 3600 * 24 * 60 / _world.Days.DayMinutes),
                "play-stall" => AtTheStall(seconds ?? 13), "play-loot" => Loot(seconds ?? 13), "first-weapon" => FirstWeapon(seconds ?? 14), "play-potion" => Drinking(seconds ?? 12), "play-bandage" => Bandaged(seconds ?? 8),
                "swim" => Swim(seconds ?? 10, false), "play-dive" => Swim(seconds ?? 12, true), "play-return" => Returning(seconds ?? 26),
                "weaving-page" => WeavingPage(seconds ?? 16), "play-by-hand" => ByHand(seconds ?? 14), "play-learned" => Learned(seconds ?? 14), "play-bolts" => Bolts3(seconds ?? 18, show: true), "bolts" => Bolts3(seconds ?? 16, show: false), "play-magic-dungeon" => MagicBelow(seconds ?? 18),
                "play-feint" => Newer("feint", seconds ?? 10), "play-backstab" => Newer("backstab", seconds ?? 10), "play-gust" => Newer("gust_step", seconds ?? 10), "skills-page" => SkillsPage(seconds ?? 14),
                "play-feed" => Feeding(seconds ?? 16), "play-companion" => WithCompanion(seconds ?? 10), "play-ride" => Riding(seconds ?? 12, show: true), "ride" => Riding(seconds ?? 7, show: false),
                "board" => BoardInTheSquare(seconds ?? 13), "quest-board" => ReadsBoard(seconds ?? 16), "play-fence" => Turnips(seconds ?? 11), "fence-choice" => Piglets(seconds ?? 10, null), "fence-tell" => Piglets(seconds ?? 9, "tell"), "fence-hide" => Piglets(seconds ?? 9, "hide"), "farmer" => Farmer(seconds ?? 9),
                "play-band" => TalksBand(seconds ?? 11), "play-bell" => RaidAtTheGate(seconds ?? 10, bell: true), "play-raid" => RaidAtTheGate(seconds ?? 14, bell: false),
                "play-iron" => Gathers(seconds ?? 7, "iron"), "play-herbs" => Gathers(seconds ?? 6, "sunwort"), "play-fish" => Gathers(seconds ?? 6, "river_trout", 3),
                "forge-page" => ForgePage(seconds ?? 10, close: false), "forge-odds" => ForgePage(seconds ?? 6, close: true), "play-forge" => Forging(seconds ?? 10, done: false), "play-forged" => Forging(seconds ?? 8, done: true), "play-cook" => Cooks(seconds ?? 16),
                "play-bench" => Steals(seconds ?? 16, "bakery", 12, seen: false), "play-seen" => Steals(seconds ?? 16, "bakery", 12, seen: true, walk: 2.4f), "play-box" => Steals(seconds ?? 19, "smithy_box", 22.4, seen: false), "box" => AtTheBox(seconds ?? 8), "walk-away" => WalksAway(seconds ?? 7),
                "attack-page" => AsksOnceMore(seconds ?? 15), "play-alarm" => Alarm(seconds ?? 9), "play-shut-out" => ShutOut(seconds ?? 8), "outcast" => Outcast(seconds ?? 10), "talk-amends" => MakesRight(seconds ?? 16),
                "play-snare" => LaysSnare(seconds ?? 7), "play-snared" => Snared(seconds ?? 9), "play-rag" => Rag(seconds ?? 7), "play-held" => Held(seconds ?? 7), "play-leap" => Leaps(seconds ?? 8),
                "play-bounty" => BountyComes(seconds ?? 11), "play-hunted" => FlightFromHunters(seconds ?? 9), "play-hunter-snared" => HunterSnared(seconds ?? 7), "play-bounty-paid" => BountyPaid(seconds ?? 10),
                "world-out" => WorldOut(seconds ?? 10, FirstWorld), "world-out-next" => WorldOut(seconds ?? 10, NextWorld), "world-maps" => ThreeMaps(seconds ?? 13), "world-map" => WorldMap(seconds ?? 18, FirstWorld), "world-map-next" => WorldMap(seconds ?? 8, NextWorld),
                "world-land-1" => WorldFlight(seconds ?? 5, "verdant_deep"), "world-land-2" => WorldFlight(seconds ?? 5, "spire_peaks"), "world-land-3" => WorldFlight(seconds ?? 5, "shardwastes"), "world-land-4" => WorldFlight(seconds ?? 5, "frostreach"),
                "world-road" => WorldRoad(seconds ?? 20, 0.55f), "world-shrine" => Leylines(seconds ?? 21), "world-town" => TownAtWork(seconds ?? 22, FirstWorld, 76), "world-gate" => TownAtWork(seconds ?? 7, FirstWorld, 70, 0.45f, 20), "world-town-next" => TownAtWork(seconds ?? 4, NextWorld, 30), "world-faces" => Faces(seconds ?? 9), "world-inn" => EveningAndNight(seconds ?? 8), "world-shut" => NotWelcome(seconds ?? 6), "world-ferry" => Ferry(seconds ?? 17),
                "play-heavy" => HeavyBag(seconds ?? 9), "play-run" => RunsFar(seconds ?? 7), "habits-page" => HabitsPage(seconds ?? 5), "play-dark-sky" => DarkSky(seconds ?? 7),
                "world-wolves" => Wildlife(seconds ?? 5, "forest_wolf"), "world-hawks" => Wildlife(seconds ?? 5, "storm_hawk"), "world-scorpions" => Wildlife(seconds ?? 5, "glass_scorpion"), "world-drakes" => Wildlife(seconds ?? 5, "fire_drake"),
                "world-fall" => WorldFall(seconds ?? 6), "world-reborn" => WorldReborn(seconds ?? 6), "world-wakes" => WorldWakes(seconds ?? 9), "world-evening" => WorldEvening(seconds ?? 17),
                "mix-mark" => Mix(seconds ?? 9, 3, 9.5f, [(0.8f, "ember_bolt"), (4.8f, "ember_bolt")]), "mix-sign" => Mix(seconds ?? 8, 1, 13, [(0.5f, "ember_bolt"), (4.2f, "tide_bolt")], sign: true), "mix-steam" => Mix(seconds ?? 12, 3, 9.5f, [(0.8f, "ember_bolt"), (2.4f, "tide_bolt")], OutOfSteam),
                "mix-sandstorm" => Mix(seconds ?? 7, 2, 9.5f, [(0.6f, "stone_bolt"), (2.2f, "gale_bolt")]), "mix-wildfire" => Mix(seconds ?? 7, 3, 9.5f, [(0.6f, "ember_bolt"), (2.2f, "gale_bolt")]), "mix-magma" => Mix(seconds ?? 7, 1, 9.5f, [(0.6f, "ember_bolt"), (2.2f, "stone_bolt")]),
                "mix-frost" => Mix(seconds ?? 5, 1, 9.5f, [(0.6f, "frost_bolt")]), "mix-thorn" => Mix(seconds ?? 5, 1, 9.5f, [(0.6f, "thorn_bolt")]), "mix-lava" => Mix(seconds ?? 5, 1, 9.5f, [(0.6f, "magma_bolt")]), "mix-doubt" => Mix(seconds ?? 5, 1, 9.5f, [(0.6f, "doubt_bolt")]),
                "mix-marked" => MarkedByFoe(seconds ?? 9), "mix-page" => AllOnThePage(seconds ?? 18), "mix-plate" => InPlate(seconds ?? 12), "mix-all" => AllBolts(seconds ?? 14), "card-mix" => Card(seconds ?? 8, "mix"),
                "play-firm" => StandsFirm(seconds ?? 14, 4), "play-throws" => StandsFirm(seconds ?? 8, 1), "card-firm" => Card(seconds ?? 10, "firm"),
                "deep-hill" => DoorInHill(seconds ?? 7), "den-door-1" => AtDungeon(seconds ?? 7, 1), "den-door-2" => AtDungeon(seconds ?? 7, 2), "den-door-3" => AtDungeon(seconds ?? 7, 3),
                "den-small" => SmallDungeon(seconds ?? 10), "den-stairs" => DownTheStairs(seconds ?? 8), "den-warden" => Warden(seconds ?? 17), "den-cave" => InCave(seconds ?? 14),
                "deep-mouth" => CaveMouth(seconds ?? 6), "deep-tunnel" => DownTunnel(seconds ?? 10), "deep-out" => ComesOut(seconds ?? 12), "deep-view" => ThroughTheDeep(seconds ?? 15), "deep-map" => MapBelow(seconds ?? 6),
                "deep-town" => Deephold(seconds ?? 12, alone: false), "deep-alone" => Deephold(seconds ?? 10, alone: true), "deep-up" => IntoDaylight(seconds ?? 12),
                "grow-touch" => Grown(seconds ?? 15, 1, 5, [(0.5f, "ember_touch"), (3, "ember_touch"), (5.5f, "ember_touch"), (8, "ember_touch"), (10.5f, "ember_touch"), (13, "ember_touch")]), "grow-burst" => Grown(seconds ?? 13, 4, 11, [(0.7f, "flame_burst"), (3, "flame_burst"), (6, "flame_burst"), (9, "flame_burst")]),
                "grow-lance" => Grown(seconds ?? 14, 3, 12, [(0.8f, "searing_lance"), (2.6f, "searing_lance"), (5.6f, "searing_lance"), (9, "searing_lance")], line: true), "grow-trail" => TrailOfFire(seconds ?? 19), "grow-message" => HasGrown(seconds ?? 12, "flame_burst"), "grow-page" => WhatItBecomes(seconds ?? 18),
                "grow-flare" => Grown(seconds ?? 7, 3, 4, [(0.8f, "light_flare"), (4, "light_flare")]), "grow-radiant" => Grown(seconds ?? 8, 4, 4, [(0.8f, "radiant_burst"), (4.4f, "radiant_burst")]), "grow-bar" => Grown(seconds ?? 15, 3, 10, [(1, "flame_burst"), (4, "searing_lance"), (7.5f, "radiant_burst"), (11, "flame_burst")], hour: 18.3),
                "dark-umbra" => Grown(seconds ?? 6, 1, 11, [(0.6f, "umbra_bolt"), (3, "umbra_bolt")]), "dark-poison" => Grown(seconds ?? 6, 1, 11, [(0.6f, "poison_bolt")]), "dark-necrotic" => Grown(seconds ?? 6, 1, 11, [(0.6f, "necrotic_bolt"), (3, "necrotic_bolt")], health: 0.4f),
                "dark-both" => Opposed(seconds ?? 11, sleeps: false), "dark-asleep" => Opposed(seconds ?? 7, sleeps: true), "dark-page" => PutToSleep(seconds ?? 14), "card-grow" => Card(seconds ?? 21, "grow", 1), "card-killed" => Card(seconds ?? 12, "killed"), "card-steal" => Card(seconds ?? 16, "steal"), "card-fights" => Card(seconds ?? 22, "fights", 1), "card-cheat" => Card(seconds ?? 22, "cheat", 3),
                "sword-spell" => SwordSpell(seconds ?? 5), "enchant-page" => EnchantPage(seconds ?? 11), "sword-charges" => SwordCharges(seconds ?? 7), "sword-shrine" => SwordFills(seconds ?? 6), "sword-ready" => SwordReady(seconds ?? 5),
                "weak-light" => WeakLight(seconds ?? 7), "weak-crit" => WeakCrit(seconds ?? 7), "weak-moves" => WeakMoves(seconds ?? 5), "weak-page" => WeakPage(seconds ?? 7),
                "gift-choice" => GiftChoice(seconds ?? 7, 0, "featherstep", "lucky_break", "cats_fall"), "gift-jump" => GiftJump(seconds ?? 5), "gift-card" => GiftCard(seconds ?? 11), "gift-glide" => GiftGlide(seconds ?? 5, wide: false), "gift-wall" => GiftWall(seconds ?? 8), "gift-land" => GiftGlide(seconds ?? 6, wide: true),
                "road-fall" => RoadFall(seconds ?? 9), "road-human" => RoadBody("human", seconds ?? 3), "road-elf" => RoadBody("elf", seconds ?? 3), "road-slime" => RoadBody("slime", seconds ?? 3), "road-page" => RoadPage(seconds ?? 7),
                "lair-storm" => LairView("storm_king", seconds ?? 5, 11), "lair-warlord" => LairView("warlord_of_ten_banners", seconds ?? 5, 10), "lair-regent" => LairView("bone_regent", seconds ?? 5, 8), "lair-dragon" => LairView("old_dragon", seconds ?? 5, 9), "lair-wyrm" => LairView("glass_wyrm", seconds ?? 5, 10), "lair-evening" => LairView("storm_king", seconds ?? 14, 17.5, 0.9f),
                "boss-mark" => BossMarks(seconds ?? 21), "boss-storm" => BossStorm(seconds ?? 16), "boss-hunt" => BossHunt(seconds ?? 18), "boss-banner" => BossBanner(seconds ?? 13), "boss-grave" => BossGrave(seconds ?? 16), "boss-wyrm" => WyrmHunts(seconds ?? 15, stops: true), "boss-fall" => BossFalls(seconds ?? 16),
                "dice-card" => GiftChoice(seconds ?? 8, 1, "featherstep", "loaded_dice", "cats_fall"), "dice-key" => DiceKey(seconds ?? 9), "dice-hit" => DiceHit(seconds ?? 4), "dice-find" => DiceFind(seconds ?? 8), "dice-end" => DiceEnd(seconds ?? 5),
                "sense-sky" => SenseSky(seconds ?? 6), "sense-map" => SenseMap(seconds ?? 10), "sense-sign" => SenseSign(seconds ?? 7), "sense-food" => SenseFood(seconds ?? 7), "sense-view" => SenseView(seconds ?? 6),
                "heavy-light" => HeavyLight(seconds ?? 4), "heavy-bar" => HeavyHeld(seconds ?? 8, "warhammer", 2.1f, 1.2f, 7), "heavy-full" => HeavyHeld(seconds ?? 4, "warhammer", 2.1f, 0, 1.3f), "heavy-broken" => HeavyBroken(seconds ?? 7), "heavy-close" => HeavyHeld(seconds ?? 4, "warhammer", 2.1f, 0, 1.6f, 1.5f, 2.6f), "heavy-weapons" => HeavyWeapons(seconds ?? 15),
                "blade-hit" => BladeStrikes(seconds ?? 4, 1, false, 0.7f), "blade-page" => BladePage(seconds ?? 8), "blade-bar" => BladeStrikes(seconds ?? 8, 1, true, 1.8f, 5.4f), "blade-group" => BladeStrikes(seconds ?? 9, 4, false, 1.6f, 5), "blade-close" => BladeClose(seconds ?? 4),
                "last-boar" => LastBoar(seconds ?? 6, 99), "last-falls" => LastBoar(seconds ?? 5, 2.4f), "last-kneels" => LastBandit(seconds ?? 8, true, 2.2f), "last-fights" => LastBandit(seconds ?? 6, false, 1.2f), "last-faces" => LastFaces(seconds ?? 4),
                "start-human" => StartFalls(seconds ?? 8, "human", 4), "start-slime" => StartFalls(seconds ?? 8, "slime", 2), "start-ruin" => StartRuin(seconds ?? 12), "start-door" => StartDoor(seconds ?? 15), "start-empty" => StartEmpty(seconds ?? 17), "start-groups" => StartGroups(seconds ?? 22), "start-skill" => StartSkill(seconds ?? 13), "start-evening" => StartEvening(seconds ?? 10), "card-ruin" => Card(seconds ?? 16, "ruin"),
                "golem-walk" => GolemWalk(seconds ?? 8), "golem-forge" => GolemForge(seconds ?? 7), "golem-fight" => GolemFight(seconds ?? 8), "golem-page" => GolemPage(seconds ?? 7), "golem-ride" => Riding(seconds ?? 7, show: true, golem: true),
                "fuse-page" => Fusing(seconds ?? 8, 3.4f, 0), "fuse-spends" => Fusing(seconds ?? 6, 0, 1), "fuse-unknown" => Fusing(seconds ?? 8, 0, 2), "fuse-sure" => Fusing(seconds ?? 4, 0, 2, 1.2f), "fuse-hero" => FuseHero(seconds ?? 4),
                "talk-off-offer" => TalkOff(seconds ?? 6, 3, 12, 99, 0), "talk-off-talks" => TalkOff(seconds ?? 9, 3, 6, 7.05f, 1), "talk-off-kneels" => TalkOff(seconds ?? 5, 3, 6, -1.5f, 2.5f), "talk-off-deaf" => TalkOff(seconds ?? 7, 6, 6, 0.4f, 1), "talk-off-close" => TalkOff(seconds ?? 6, 3, 6, -3.2f, 3.6f, -0.95f, 2.7f),
                "thief-hit" => Thief(seconds ?? 4, false, 99, false), "thief-back" => Thief(seconds ?? 4, true, 0.9f, false), "thief-card" => ThiefCard(seconds ?? 6), "thief-wait" => Thief(seconds ?? 8, false, 99, false), "thief-close" => Thief(seconds ?? 6, true, 1.4f, true),
                "core-grown" => CoreGrown(seconds ?? 8), "core-spot" => CoreSpot(seconds ?? 6), "core-door" => CoreDoor(seconds ?? 8), "core-dark" => CoreDark(seconds ?? 7), "core-evening" => CoreEvening(seconds ?? 5),
                "will-page" => WillPage(seconds ?? 7, 1, "strike", "swift", 3.4f), "will-form" => WillPage(seconds ?? 7, 1, "lunge", "swift", 0, (1.9f, "form:strike"), (3.1f, "form:flurry"), (4.4f, "form:sweep")), "will-intent" => WillPage(seconds ?? 7, 1, "sweep", "swift", 0, (1.7f, "intent:sever"), (3, "intent:pierce"), (4.4f, "intent:crush")),
                "will-forms" => WillPage(seconds ?? 16, 4, "strike", "sever", 0, (6.2f, "form:strike"), (7.4f, "form:flurry"), (8.8f, "form:sweep"), (10.2f, "form:lunge"), (12, "form:counter"), (13.2f, "form:stance"), (14.4f, "form:projection")),
                "will-intents" => WillPage(seconds ?? 15, 4, "sweep", "swift", 0, (4.4f, "intent:sever"), (5.2f, "intent:crush"), (6, "intent:pierce"), (6.8f, "intent:ward"), (7.6f, "intent:swift"), (8.6f, "intent:steel"), (10.8f, "+intent:sever"), (12.4f, "+intent:crush")),
                "will-group" => WillSweep(seconds ?? 5, 0), "will-fifth" => WillSweep(seconds ?? 6, 4), "will-three" => WillThree(seconds ?? 15), "will-counter" => WillCounter(seconds ?? 17), "will-stance" => WillStance(seconds ?? 15), "will-cut" => WillCut(seconds ?? 13), "will-surge" => WillSurge(seconds ?? 12),
                "will-dungeon" => WillDungeon(seconds ?? 16), "will-aura" => WillAura(seconds ?? 13), "will-evening" => WillEvening(seconds ?? 12), "card-will" => Card(seconds ?? 12, "will", 3),
                "wyrm-run" => WyrmHunts(seconds ?? 9, stops: false), "wyrm-still" => WyrmLost(seconds ?? 6), "wyrm-hit" => WyrmOpen(seconds ?? 5), "wyrm-wait" => WyrmWait(seconds ?? 6), "card-bosses" => Card(seconds ?? 21, "bosses", 1),
                "gate-lines" => GateLines(seconds ?? 5), "gate-run" => GateRun(seconds ?? 7), "gate-posts" => GatePosts(seconds ?? 7), "gate-wait" => GateWait(seconds ?? 8, 0.4f, 0.78f), "gate-long" => GateWait(seconds ?? 17, 9, 0.7f), "gate-back" => GateBack(seconds ?? 5),
                "vow-low" => VowHeld(seconds ?? 7, 2.9f), "vow-page" => VowPage(seconds ?? 10), "vow-blocks" => VowBlocks(seconds ?? 6), "vow-warned" => VowHeld(seconds ?? 8, 0.9f, close: true), "vow-broken" => VowHeld(seconds ?? 9, 1.4f, again: true), "vow-alone" => VowAlone(seconds ?? 3),
                "plates-room" => PlatesRoom(seconds ?? 6), "plates-steps" => PlatesSteps(seconds ?? 4, 1, 99, 0.42f), "plates-twice" => PlatesSteps(seconds ?? 8, 1, 6, 0.42f, twice: true), "plates-last" => PlatesSteps(seconds ?? 4, 99, 99, 0.8f), "stones-room" => StonesRoom(seconds ?? 10, 0, 2.4f),
                "room-lava" => RoomOf(seconds ?? 4, DenSight.Lava, 0.55f), "room-gusts" => RoomOf(seconds ?? 4, DenSight.Gusts, 0), "room-spores" => RoomOf(seconds ?? 4, DenSight.Spores, 0.7f), "room-dark" => RoomOf(seconds ?? 4, DenSight.Unlit, 0.5f, torch: true), "room-core" => RoomCore(seconds ?? 6), "room-kin" => RoomKin(seconds ?? 13), "room-out" => RoomOut(seconds ?? 6),
                "one-cards" => GiftChoice(seconds ?? 7, -1, "echo_hearing", "living_workshop", "crossroads"), "one-hears" => OneHears(seconds ?? 6), "one-sword" => OneSword(seconds ?? 8), "one-ways" => Piglets(seconds ?? 7, null, "crossroads"), "one-last" => GiftChoice(seconds ?? 5, -1, "echo_hearing", "living_workshop", "crossroads"),
                "card-dens" => Card(seconds ?? 18, "dens"),
                _ => throw new ArgumentException($"No clip is called {parts[0]}."),
            });
            Closing.Quit(GetTree());
        }
        catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); }
    }

    private async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    /// <summary>Stage something without drawing it.</summary>
    private async Task Prepare(float seconds, Func<Intent>? want = null)
    {
        RenderingServer.RenderLoopEnabled = false; if (Rough > 1) GetViewport().Disable3D = true;   // while it films, Godot draws even what nobody asked for
        var beat = Math.Max(Beat, Step()); for (var t = 0f; t < seconds; t += beat) { Tick(beat, want?.Invoke() ?? new Intent()); await Frame(); }
        RenderingServer.RenderLoopEnabled = true; GetViewport().Disable3D = false;
    }

    /// <summary>A rough film draws only one picture out of so many: "--clip-every=30".</summary>
    private static int Rough => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--clip-every=")) is { } n ? int.Parse(n[13..]) : 1;

    /// <param name="each">Called every frame after the world has moved, with how far through the shot it is, from 0 to 1.</param>
    private async Task Film(float seconds, Action<float> each, Func<Intent>? want = null, Func<bool>? until = null, bool show = false, bool heal = true)
    {
        var hud = show || _clipHud || OS.GetCmdlineUserArgs().Contains("--hud"); var dt = Step(); var frames = Mathf.RoundToInt(seconds / dt); ulong first = 0;
        if (hud) { Enlarge(1060); if (GetWindow().Size.X < GetWindow().Size.Y) { _hud.MakeUpright(); _camera.Lean = 0.08f; } }
        var every = Rough;
        const int settle = 4;   // the first pictures after a cut still show the old place
        for (var i = -settle; i < frames && until?.Invoke() != true; i++)
        {
            if (i == 0) first = Engine.GetProcessFrames();
            if (heal) { Heal(); if ((frames - i) * dt > 1.5f) foreach (var c in _creatures) if (c.Angry && c.Foe.Alive) c.Foe.Hp = Math.Max(c.Foe.Hp, c.Foe.MaxHp * 0.7); }   // a staged fight lasts until just before the cut
            if (i >= 0) Tick(dt, want?.Invoke() ?? new Intent());
            _hud.Visible = hud && _change is null && _tree is null && _fallen is null && _drift is null && _talk is null && _bag is null && _start is null && _weaving is null && _skills is null && _arming is null && _quests is null && _craft is null && _enchant is null && _techniques is null && _tending is null && _vowing is null && _map is null; each(Math.Clamp(i / (float)Math.Max(1, frames - 1), 0, 1)); Watch(i, i * dt); if (every > 1) { var drawn = i <= 0 || i % every == 0; RenderingServer.RenderLoopEnabled = drawn; GetViewport().Disable3D = i > 0 && i % every > 2 && i % every < every - 2; } await Frame();
        }
        GD.Print($"CLIP {first} {Engine.GetProcessFrames() - 1}");
    }

    private float _clipFar;
    /// <summary>What a look at a few stills would miss: a camera that jumps because something came between, and a hero who has fallen.</summary>
    private void Watch(int frame, float t)
    {
        if (_drift is not null || !_player.IsInsideTree()) return; var (from, at) = _camera.Pose; var far = from.DistanceTo(at); if (frame > 0 && _player.Visible && far < 20 && Mathf.Abs(far - _clipFar) > 0.7f) GD.Print($"The camera jumps at {t:0.00} s, from {_clipFar:0.0} to {far:0.0} m"); _clipFar = far; if (_player.Down && !_wasDown) GD.Print($"The hero falls at {t:0.00} s"); _wasDown = _player.Down;
    }
    private bool _wasDown;

    /// <summary>Seconds in one frame of the movie. "--clip-fps=30" says it, because the time Godot reports can differ from it in the first frames.</summary>
    private float Step() => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--clip-fps=")) is { } fps ? 1f / int.Parse(fps[11..]) : (float)GetProcessDeltaTime();

    /// <summary>An upright picture is much narrower, so the lens opens until it still shows enough from side to side.</summary>
    private float Lens(float fov)
    {
        var size = GetViewport().GetVisibleRect().Size; var shape = size.X / size.Y; if (shape >= 1) return fov;
        var across = 2 * Mathf.Atan(Mathf.Tan(Mathf.DegToRad(fov) / 2) * 0.95f); return Mathf.Clamp(Mathf.RadToDeg(2 * Mathf.Atan(Mathf.Tan(across / 2) / shape)), fov, 78);
    }

    private Vector3 Over(float x, float height, float z) => new(x, _world.Height(x, z) + height, z);
    private void Light(double hour, Weather sky = Weather.Clear) => _world.Hold = new SkyNow(hour, sky, sky, 1);
    /// <summary>Foes who can take several blows, so a staged fight doesn't end after two.</summary>
    private static void Toughen(IEnumerable<Creature> foes) { foreach (var c in foes) c.Toughen(3); }
    private void Heal() => _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp;

    private async Task Valley(float seconds)
    {
        Light(9.5); var (from, to) = (Over(-16, 3.2f, -22), Over(-4, 8.5f, -4)); var (at, then) = (Over(6, 0, 120), Over(16, 2, 150));
        await Film(seconds, t => { var s = Mathf.SmoothStep(0, 1, t); _player.Visible = false; _camera.Look(from.Lerp(to, s), at.Lerp(then, s), Lens(WideFov)); });
    }

    private async Task DayPasses(float seconds)
    {
        var (from, to) = (Over(66, 28, 152), Over(52, 24, 158)); var at = Over(4, 6, 262);
        await Film(seconds, t => { Light(15.5 + 7 * t); _camera.Look(from.Lerp(to, t), at, Lens(50)); });
    }

    private async Task RunToTown(float seconds)
    {
        Light(9.5); var road = Land.Roads[0]; var step = 0; while (step < road.Length - 1 && road[step].Y < 112) step++;
        Stand(_world.On(road[step].X, road[step].Y), 0); step++;
        Intent Along()
        {
            var here = new Vector2(_player.Position.X, _player.Position.Z); while (step < road.Length - 1 && here.DistanceTo(road[step]) < 2) step++;
            var way = (road[step] - here).Normalized(); return new Intent { Move = new Vector3(way.X, 0, way.Y), Sprint = true };
        }
        _camera.Distance = 4.2f; _camera.Pitch = -0.08f; _camera.Yaw = 0.75f; await Prepare(1.2f, Along);
        await Film(seconds, t => { _camera.Yaw = Mathf.Lerp(0.75f, -0.15f, Mathf.SmoothStep(0, 1, t)); _camera.Fov = Lens(WideFov); }, Along);
    }

    private async Task Portrait(string race, float seconds)
    {
        _race = race; BeginLife(Holding(null)); Light(10); await Prepare(0.5f); var small = _player.Tall < 0.5f; var tall = small ? 0.62f : _player.Tall;
        var p = _player.Position; _player.Yaw = Mathf.DegToRad(20);
        await Film(seconds, t =>
        {
            var s = Mathf.SmoothStep(0, 1, t); var turn = Mathf.DegToRad(Mathf.Lerp(58, -8, s)); var back = Mathf.Lerp(4.4f, small ? 3.4f : 2.1f, s) * (small ? 0.62f : 1);
            var look = p + Vector3.Up * tall * (small ? 0.5f : Mathf.Lerp(0.95f, 1.5f, s));
            _camera.Look(look + new Vector3(Mathf.Sin(turn), 0.1f, Mathf.Cos(turn)) * back, look, Lens(34));
        });
    }

    /// <summary>A fight the test bot plays. The camera swings slowly around whoever it faces.</summary>
    private async Task Fight(float seconds, IReadOnlyList<Creature> foes, float side)
    {
        _clipBot = new Bot(7) { Den = Dungeon.Under(_player.Position) ? _dungeon : null }; Toughen(foes); foreach (var c in foes) if (c.Hidden) c.Wake(); else c.Provoke();
        Intent Play() => _clipBot.Think(_player, _creatures, _fight);
        float Toward() { var foe = Focus(); return foe is null ? _player.Yaw : Mathf.Atan2(foe.Position.X - _player.Position.X, foe.Position.Z - _player.Position.Z); }
        _camera.Pitch = -0.2f; _camera.Distance = GetViewport().GetVisibleRect().Size.Aspect() < 1 ? 2.3f : 2.9f; _camera.Yaw = Toward() + side; await Prepare(0.6f, Play); _fight.FillWill();
        await Film(seconds, _ => { _camera.Yaw = Mathf.LerpAngle(_camera.Yaw, Toward() + side, 0.05f); _camera.Fov = Lens(44); }, Play);
    }

    private async Task Skirmish(float seconds)
    {
        Light(17.2); var pack = _creatures.Where(c => c.Kind == Kind.Raider && c.Room < 0).ToList();
        Stand(pack[0].Position + new Vector3(4.5f, 0, -3.5f), Mathf.Atan2(-4.5f, 3.5f)); await Fight(seconds, pack, 0.7f);
    }

    private async Task ByTheCore(float seconds)
    {
        Descend(); await Prepare(0.2f); Stand(_dungeon.Middle(4) + new Vector3(0, 0, -3), 0); await Prepare(0.2f);
        await Fight(seconds, _dungeon.All.Where(d => d.Room == 4).ToList(), 0.5f);
    }

    private async Task BecomeMore(string race)
    {
        if (race != "human") { _race = race; BeginLife(Holding(null)); }
        Light(18.1); MakeReady(); await Prepare(0.4f); _camera.Yaw = 2.6f; _camera.Snap(_player.Position); await Prepare(0.4f); Enlarge(); OpenTree();
        if (_tree?.Open.FirstOrDefault() is not { Value: { } card }) throw new InvalidOperationException("No form can be taken here.");
        card.EmitSignal(BaseButton.SignalName.Pressed); card.EmitSignal(BaseButton.SignalName.Pressed); _change!.ShowsSkip = false;   // the first press only asks
        await Film(Transformation.Seconds + 1, _ => { }, until: () => _change is null);
    }

    private async Task Morning(float seconds)
    {
        var (from, to) = (Over(-9, 5, -16), Over(-4, 6.5f, -8)); var at = Over(12, 2, 130);
        await Film(seconds, t => { _player.Visible = false; Light(4.9 + 4.1 * t); _camera.Look(from.Lerp(to, t), at, Lens(WideFov)); });
    }

    private async Task RainInTown(float seconds)
    {
        Light(13, Weather.Rain); var (from, to) = (Over(28, 2.2f, 244), Over(23, 2.8f, 250)); var at = Over(15, 4.5f, 288);
        await Prepare(1.5f); await Film(seconds, t => { _player.Visible = false; _camera.Look(from.Lerp(to, t), at, Lens(60)); });
    }

    /// <summary>A stroll through the given points, with the camera swinging from one side to straight behind.</summary>
    private async Task Walk(string name, float seconds, double hour, float side, params Vector2[] way)
    {
        Light(hour); Stand(_world.On(way[0].X, way[0].Y), 0); var step = 1; float ahead = 0;
        Intent Along()
        {
            var here = new Vector2(_player.Position.X, _player.Position.Z); while (step < way.Length && here.DistanceTo(way[step]) < 1) step++;
            if (step == way.Length) return new Intent();
            var go = (way[step] - here).Normalized(); ahead = Mathf.Atan2(go.X, go.Y); return new Intent { Move = new Vector3(go.X, 0, go.Y) * (name == "bridge" ? 1 : 0.55f) };   // a walk, so there is time to look around
        }
        _camera.Distance = 4; _camera.Pitch = name == "temple" ? 0.04f : -0.1f; _camera.Yaw = side; await Prepare(0.8f, Along);
        await Film(seconds, t => { _camera.Yaw = ahead + Mathf.Lerp(side, 0.05f, Mathf.SmoothStep(0, 1, t)); _camera.Fov = Lens(WideFov); }, Along);
    }

    /// <summary>One foe in front of the player, and a camera that sees both from the side.</summary>
    private async Task Duel(float seconds, IReadOnlyList<Creature> foes, Func<Creature, Intent> play, bool show = false, float warm = 0.4f, bool heal = true, float pitch = -0.15f)
    {
        var foe = foes[0]; Stand(foe.Position + new Vector3(0, 0, -3.4f), 0); if (heal) Toughen(foes); foreach (var c in foes) c.Provoke();
        float Toward() => Mathf.Atan2(foe.Position.X - _player.Position.X, foe.Position.Z - _player.Position.Z);
        Intent Play() => play(foe);
        _camera.Pitch = pitch; _camera.Distance = 2.8f; _camera.Yaw = Toward() + 0.9f; await Prepare(warm, Play);
        await Film(seconds, _ => { _camera.Yaw = Mathf.LerpAngle(_camera.Yaw, Toward() + 0.9f, 0.04f); _camera.Fov = Lens(46); }, Play, null, show, heal);
    }

    private List<Creature> Boars() => _creatures.Where(c => c.Kind == Kind.Boar && c.Room < 0).ToList();

    /// <summary>A new soul with a Parry half learned, so the count can be seen rising.</summary>
    private async Task Blocks(float seconds)
    {
        _trained = false; var life = Holding(null); life.Counters[Counters.BlocksMade] = 44; BeginLife(life); Light(10);
        await Duel(seconds, Boars().Take(1).ToList(), _ => new Intent { Guard = true }, show: true);
    }

    private async Task TimedGuard(float seconds)
    {
        Light(10); await Duel(seconds, Boars().Take(1).ToList(), foe => foe.BlowIn is { } blow ? new Intent { Guard = blow < 0.13f } : new Intent { Attack = foe.Position.DistanceTo(_player.Position) < 2.6f });
    }

    /// <summary>One skill, used once the picture has settled and again whenever it is free.</summary>
    private async Task OneSkill(string skill, float seconds)
    {
        Light(16.5); var slot = _fight.SkillBar.ToList().IndexOf(skill) + 1; var cry = skill == "battle_cry"; var foes = cry ? _creatures.Where(c => c.Kind == Kind.Raider && c.Room < 0).ToList() : Boars().Take(1).ToList();
        var from = -1.0; await Duel(seconds, foes, foe =>
        {
            if (from < 0) from = _fight.Time + 1.2; if (_fight.Time < from) return new Intent { Guard = foe.BlowIn is not null };
            if (cry ? _fight.CrySecondsLeft <= 0 : foe.Position.DistanceTo(_player.Position) < 4) { if (!cry) from = _fight.Time + 1.6; _fight.FillWill(); return new Intent { Skill = slot }; }
            return new Intent { Guard = foe.BlowIn is < 0.4f, Attack = cry };
        });
    }

    private async Task SlimeFight(float seconds)
    {
        _trained = false; _race = "slime"; BeginLife(Holding(null)); Light(10); var bot = new Bot(7);
        await Duel(seconds, Boars().Take(1).ToList(), _ => bot.Think(_player, _creatures, _fight), pitch: -0.42f);   // from above, or the grass hides so small a body
    }

    private async Task FindPlace(float seconds)
    {
        Light(17.6); var place = Places.All.First(p => p.Id == "mill_hill"); var at = _places.At(place); var used = false; Stand(_world.On(at.X + 19, at.Z - 19), 0);
        Intent Go()
        {
            var way = (at - _player.Position) with { Y = 0 }; if (way.Length() > 1) return new Intent { Move = way.Normalized() };
            if (used) return new Intent(); used = true; return new Intent { Use = true };
        }
        _camera.Yaw = -0.35f; _camera.Pitch = -0.12f; _camera.Distance = 4.4f; await Prepare(0.6f, Go);
        await Film(seconds, t => { _camera.Yaw = Mathf.Lerp(-0.35f, -1.1f, t); _camera.Fov = Lens(WideFov); }, Go, show: true);
    }

    private async Task PageOfForms(float seconds) { Light(17); MakeReady(); await Prepare(0.4f); OpenTree(); await Prepare(0.2f); await Film(seconds, _ => { }); }

    // ---- a life's end and the next ----------------------------------------------------

    /// <summary>One blow from the end of a life with something to tell.</summary>
    private void Weaken() { var life = _fight.Life; life.PlayMinutes = 192; life.Counters[Counters.Kills] = 41; life.Counters[Counters.BlocksMade] = 63; foreach (var kind in new[] { Kind.Boar, Kind.Raider, Kind.Bandit }) life.AddDistinct("species", kind.Id); life.Hp = 1; }

    private async Task LastBlow(float seconds)
    {
        Light(18); Weaken(); var from = _fight.Time; var life = _fight.Life; life.Hp = 24;
        // The first blows are blocked, so there is a fight to see before the one that ends it.
        await Duel(seconds, Boars().Take(1).ToList(), _ => { var over = _fight.Time - from > 3; if (over) life.Hp = Math.Min(life.Hp, 4); return new Intent { Guard = !over }; }, warm: 0, heal: false);
    }

    private async Task UntilFallen()
    {
        Light(18); Weaken(); var boar = Boars()[0]; Stand(boar.Position + new Vector3(0, 0, -3), 0); boar.Provoke();
        for (var i = 0; i < 60 && _fallen is null; i++) await Prepare(0.5f);
        if (_fallen is null) throw new InvalidOperationException("The boar never won.");
    }

    /// <summary>The screens are laid out for a wide window. In an upright one they are drawn larger, so they can be read on a phone.</summary>
    private void Enlarge(int across = 860) { var window = GetWindow(); if (window.Size.X < window.Size.Y && window.ContentScaleSize.X != 860) window.ContentScaleSize = new Vector2I(across, across * 9 / 16); }

    private async Task HourOfTheSoul(float seconds) { Enlarge(); await UntilFallen(); foreach (var c in _creatures.ToList()) if (c.Position.DistanceTo(_player.Position) < 30) { _creatures.Remove(c); c.QueueFree(); }   // or the winner strolls through the body
        await Prepare(0.8f); await Film(seconds, _ => { }, heal: false); }

    private async Task UntilDrift()
    {
        await UntilFallen(); _fight.LetGo(); for (var i = 0; i < 20 && _drift is null; i++) await Prepare(0.25f);
        if (_drift is null) throw new InvalidOperationException("The soul never reached the Drift.");
    }

    private async Task InTheDrift(float seconds) { Enlarge(); await UntilDrift(); if (GetWindow().Size.X < GetWindow().Size.Y) _drift!.MakeUpright(); await Prepare(0.3f); await Film(seconds, _ => { }, heal: false); }

    /// <summary>The draw, landing on the race the video needs. In the game the odds decide.</summary>
    private async Task RebornAs(string race, float seconds)
    {
        Enlarge(); await UntilDrift(); await Prepare(16); _drift!.DrawFor(race); _drift.BeReborn(); await Prepare(0.5f); await Film(seconds, _ => { }, heal: false);
    }

    // ---- gameplay ---------------------------------------------------------------------

    /// <summary>The game as a player sees it: its own camera and the display, and nobody healed. The test bot plays.</summary>
    private async Task Play(float seconds, Func<Intent> want, float side = 0.5f)
    {
        _camera.Release(); _camera.Distance = 4.6f; _camera.Pitch = -0.2f; _camera.Yaw = _player.Yaw; _camera.Snap(_player.Position); var dt = Step();
        await Film(seconds, _ =>
        {
            var foe = Focus(); var to = foe is null ? _player.Yaw : Mathf.Atan2(foe.Position.X - _player.Position.X, foe.Position.Z - _player.Position.Z) + side;
            _camera.Yaw = Mathf.LerpAngle(_camera.Yaw, to, 1 - Mathf.Exp(-1.6f * dt)); _camera.Fov = Lens(WideFov);
        }, want, show: true, heal: false);
    }

    /// <summary>A life that starts where the shot needs it, with the skills already earned or not.</summary>
    private void Live(string race, bool trained) { _trained = trained; _race = race; BeginLife(Holding(null)); }

    private async Task PlayWalk(float seconds)
    {
        Live("human", false); Light(9.5); var road = Land.Roads[0];
        foreach (var c in Boars().Where(b => road.Any(p => p.DistanceTo(new Vector2(b.Position.X, b.Position.Z)) < 22))) { _creatures.Remove(c); c.QueueFree(); }   // a quiet walk: a boar would turn the camera around
        Stand(_world.On(road[3].X, road[3].Y), 0); var step = 4;
        await Play(seconds, () =>
        {
            var here = new Vector2(_player.Position.X, _player.Position.Z); while (step < road.Length - 1 && here.DistanceTo(road[step]) < 2) step++;
            var way = (road[step] - here).Normalized(); return new Intent { Move = new Vector3(way.X, 0, way.Y), Sprint = true };
        });
    }

    private async Task PlayFight(float seconds, string race, bool trained, IEnumerable<Creature> who)
    {
        var kind = who.First().Kind; var count = who.Count(); Live(race, trained); Light(10); var foes = _creatures.Where(c => c.Kind == kind && c.Room < 0).Take(count).ToList(); var bot = new Bot(7);
        Stand(foes[0].Position + new Vector3(0, 0, -7), 0); foreach (var c in foes) c.Provoke(); await Play(seconds, () => bot.Think(_player, _creatures, _fight));
    }

    /// <summary>Up to the ruin's door, which says how strong one should be, and through it.</summary>
    private async Task PlayDoor(float seconds)
    {
        Live("human", true); Light(16.5); var before = new Vector3(0, 0, 9).Rotated(Vector3.Up, _dungeon.DoorYaw); Stand(_dungeon.Door + before, _dungeon.DoorYaw + Mathf.Pi); var bot = new Bot(7); var age = 0f;
        await Play(seconds, () => { age += Step(); if (_travel >= 0 || Dungeon.Under(_player.Position)) return new Intent(); var want = bot.Go(_player, _dungeon.Door); want.Use = age > seconds * 0.6f; return want; });
    }

    /// <summary>One room of the dungeon, with everyone in it.</summary>
    private async Task PlayRoom(float seconds, int room)
    {
        Live("human", true); Descend(); await Prepare(0.2f); var bot = new Bot(7) { Den = _dungeon }; if (room > 0) { Stand(_dungeon.Middle(room) + new Vector3(0, 0, room == 4 ? -1 : 0), 0); await Prepare(0.2f); }
        foreach (var c in _dungeon.All.Where(d => d.Room == room && !d.Hidden)) c.Provoke();
        await Play(seconds, () => bot.Think(_player, _creatures, _fight));
    }
}
