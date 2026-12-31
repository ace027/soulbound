# The Soulbound Chronicles — simulator (Phases 1 and 2)

A headless simulator for one life, start to finish: affinity, skill unlocks, mastery, XP and form levels, evolution gates, combat by formula, death, the revival window, Soul Essence, imprints and rebirth. It follows the design spec's Simulation, Numbers and Main (Technology, Data format) tabs.

```
src/Soulbound.Rules   rules library, no engine dependency (the future game server runs on it too)
src/Soulbound.Sim     console app: bots, simulated clock, report
server/stats-test     timing of stat changes alone, the first step of the server load test
server/               the region server and its bots, the second step (see server/README.md)
server/played/         two players in the Sunfields, a test (see server/played/README.md)
server/accounts/       signing in, one soul for each account, encryption (see server/accounts/README.md)
tests/                xUnit: formulas vs the spec's worked examples, engine, data, determinism
data/                 config.json, races, skills, creatures, regions, tags, strings, schemas/
reports/              the 20-seed batch reports and one seed-42 debugging run
```

## Run it

Needs the .NET 10 SDK.

```
dotnet test
dotnet run -c Release --project src/Soulbound.Sim -- --seed 42 --bots 100 --days 90 --out out
```

Writes `out/report.md` and `out/report.json` (about 10 s). Same seed, same report, byte for byte; each bot owns its own `Random`, so the parallel run matches a sequential one (both are tested).

## What the run does

100 bots (31 Fighter, 19 Explorer, 19 Crafter, 12 Peaceful, 19 Casual: the spec's 25/15/15/10/15 shares renormalised) play 90 simulated days, plus top-up bots so every race has at least 30 lives (the first life is always Humanoid, so all the others need them). Each bot gets a play schedule (casual 1 h/day, regular 2.5, hardcore 6) separate from its personality. At birth a bot picks a target branch in its race's tree, weighted by personality, and steers toward its conditions. Bots pick actions (hunt, explore, meditate, spare, heal, persuade, craft, trade, tend, brew, travel, rest); the Rules library resolves them. Every affinity event also grants XP (weight x 10 x tier multiplier; the x10 is assumed). Race evolution reads the Form tally (affinity since the last evolution). Falls follow the spec: a one-hour revival window, ally revival, or letting go; then distillation, imprints and a weighted rebirth. A turning closing is a peaceful passing (World tab), so every life still alive on day 90 is distilled too, with no death imprint.

## Where each spec number lives

`data/config.json` has two sections.

- `spec`: every constant from the Numbers tab (time, XP curve, stage gates, start stats, form multipliers, affinity, mastery, ranks, combat, Will, spirits, power budgets, Essence and imprints, item quality).
- `assumed`: everything the spec does not give but the simulator needs (enemy stats and XP, attack rates, hazard, revival odds, bot behaviour, Essence spending). Misses are reported against these, not hidden by them.

Formulas are pure functions in `Formulas.cs`. `FormulaTests.cs` checks them against the spec's examples: the XP totals table (6,686 / 13,373 / 20,059 / 63,498 / 106,937 / 379,269, plus ~423k at the apex cap), life levels 10/19/28/47/66/105/124, level factor 5.305 at the cap, `Power × 4 × level factor × (1 − mitigation)`, the 75% mitigation cap, Will costs 11.6/15.8/21.4/31.2, the mastery and rank tables, soul depth cost, and Essence.

## Decisions the spec left open

- Mitigation uses the **defender's** level factor.
- Risk: start at 1, ×2 below 25% HP, then +0.25 per extra foe and +0.5 per level the foe is above you, capped at 3.
- Per-form reset: reaching stage N means every earlier gate was cleared (9/9/9/19/19/39 level-ups), so life level never resets and evolving never weakens a character.
- Waiting is allowed: a form past its gate but short of its deed keeps leveling.
- Novelty context is `action:target:region` (Scout adds day/night and weather), so a long life keeps meeting "new" situations only by going somewhere or doing something new.
- Skill rules read counters, not text: the validator rejects a rule that names a counter the simulator never emits.

## Phase 2: the shared world

```
dotnet run -c Release --project src/Soulbound.Sim -- --phase 2 --seed 42 --bots 100 --days 90 --out out
```

Without `--phase 2` nothing changes. With it, all bots of a run share one world: they trade on one market, meet and attack each other, earn karma, and can take the Peaceful Vow. The mix adds the spec's Griefers (5 of its 25/15/15/10/5/15 shares). Bots act in clock order in one queue, so the same seed still gives the same report.

- `--off economy,pvp,karma,vow,gear,people,companions,hazard-kinds,bounties` switches parts off for a paired test. Without `people`, bots are paid one flat amount for a quest now and then, and nobody knows or teaches them. Without `companions`, nobody befriends beasts. Without `hazard-kinds`, every hazard is just a hazard, whatever the land. `bounties` leaves out what the boards pay; with it, every Elite and Champion a bot beats counts as a target until its land has paid for three that week, so it is the most the boards can add.
- A setting that nothing in the run reads stops it with a message, because the comparison would be of two runs that are the same. The settings for spirits, elites, growth and `lets-go` also work without `--phase 2`.
- `--set stalk=0.05,pvp-damage=0.3` tries another reading of a rule the spec leaves open. `lets-go=1` makes every bot let go whoever gives up; without it, each does so as often as it likes to spare. An elite is back 20 minutes after a bot beat or spared it, a champion after 40; `elite-return=0,champion-return=0` brings them back at once, as before run 35. `creature-coin=2` doubles what creatures carry, which is what they carried before run 35. `spirits-free=1` lets spirits cast for free, the fault that run 36 mended. `anchor=0` leaves out the Anchor of the spirits, as before run 37.

Rules are in `Economy.cs` and `Pvp.cs`, the scheduler in `SharedWorld.cs`. Spec numbers are in `spec.economy`, `spec.pvp`, `spec.karma` and `spec.sparing`. Karma counts deeds, not affinity: one mercy a day at most, and two points of cruelty for killing whoever surrendered, also once a day at most. Everything the spec leaves open is in `assumed.sharedWorld`: how fast prices move within their limits, how often players meet, how eager Griefers are, and who takes the vow. Read the results with these in mind.

With `people` on, bots do the quests and small jobs of `data/quests.json` (one quest per 60 minutes of play and one job per 15 at most, assumed), earn standing with them, with small deeds near towns and by saving a town, and pay for lessons. Every town offers Dawnwick's list and teachers at its own danger (assumed).

The full report says for every stage where the coin came from, where the time went and what was beaten (`byStage`), and for every attack on a player what the victim was doing and how hurt they were (`attacks`). `tools/world_batch.py` turns both into rows.

Every report shows three measures of griefing: the share of deaths (target under 25%, set by Dyllan on 2026-12-29; sections up to run 36 were judged by 15%), the share of lives a Griefer ends, and kills by Griefers per 100 hours of play for each playstyle. Only the first has a target, and it rises when other dangers get milder.

Not simulated: settlements, armies, parties of players, NPC Slayers, patrols and bounties of factions, raids, talking, amends, grudge echoes, leylines, regional prices, mail and plate, weight, hunger, dishes, potions other than healing ones, craft ranks above the first, status effects, sneaking, stamina, falls and swimming, mounts, bandages for beasts, and potions that revive them. Leaving out parties and Slayers makes griefing look worse than it would be. About 100 bots are online at once against the spec's 300 to 400, which makes players meet less often.

## Content

- Races: **Human**, **Slime** and **Mycelium**, each with its full evolution tree from the Races tab (24 + 22 + 24 forms). Where a condition has a close counter the rule uses it (Puffcap: `spares` 20, Mold Mat: `form_kills` 30, Deep Mat: `discoveries` 10, Glowcap: `heals` 30, Deep Root: `regions_visited` 3, Heart of the Network: `regions_visited` 6); the rest of Mycelium's forms are locked (`rule: null`). Those six counter rules are proxies, not exact matches. Every Human and Slime form has its condition now, see "Conditions of the forms".
- Races for the vertical slice: **Elf**, **Dwarf**, **Beastfolk** and **Goblin** (22 + 18 + 18 + 20 forms), copied from the Races tab. All their Stage 2 branches are open. Three Stage 3 forms are open too: Ranger (`regions_visited` 3), Ironwall (`blocks_made` 500) and Fang Warrior (`form_kills` 30 or `regions_visited` 3). The simulator keeps the other forms locked, because it doesn't count their deeds; that includes every Goblin form past Stage 2. The played game goes further, see "Conditions of the forms". What the data can't say yet:
  - Deep Delver counts `caves_explored` 20. The `caves` field in `regions.json` says how many of a region's discovery sites are caves. ASSUMED from our map: all 18 in Underdeep, Gloamcaverns, Crystal Warren, Abyssal Hollow and Blackroot Depths, and none elsewhere. The World tab calls the Underdeep "vast caverns" but gives no counts. Ironwall's other path, keeping 10 promises, isn't counted.
  - Nothing earns `honesty` or `cruelty` yet. An active block earns `defense` (weight 1, Numbers tab), but a kill earns `combat` at weight 5, so `defense` rarely becomes a top affinity and Shieldbearer still opens mainly on mercy.
  - ASSUMED, as for the first three races: a race's affinity bonus is 25% (the Races tab gives only the tags), and base armor follows the body kind (20).
  - Hard limits and starting race skills are names only. A Goblin is not yet turned away from towns, and a Dwarf crosses water like anyone else.
- The 22 other races, copied from the Races tab (380 forms), so all 29 races and 528 forms are in. **The game doesn't offer them yet:** it draws only from `assumed.slice.races`, and a test keeps it that way. 60 of their forms are open. The others are locked, because nothing counts their deeds yet. The readings behind this were approved on 2026-12-29 **for the simulator only**:
  - Alembic Homunculus asks for `poison` or `acid`, which brewing feeds, until brewing has recipes. An `alchemy` tag of its own was tried and left out: it raises every race's Soul Essence, because Essence counts all lifetime affinity.
  - Conditions that say cold accept `cold` or `ice`, because only `ice` is fed. Nothing feeds `fear` or `vengeance` yet.
  - An Elemental or Wyrmling is born with fire, water, earth or wind. Bots draw it evenly; in the game the player will choose.
  - Dragonkin gain 30% less affinity, and less of the XP that comes with it. `assumed.trials.slowAffinityKeepsXp` runs the other reading, where XP stays whole.
  - Light hurts the Undead twice as much (a Skeleton three times), and the opposite element an Elemental twice. **Not built: Undead healed by dark damage,** so they look weaker here than they will be.
  - The four beasts, the Wyrmling, Drake, Wyvern and Banshee have no hands and never open a fight with a ranged weapon. Bots still craft and talk as races that can't, so **results for those playstyles are too good.**
  - A site found at night counts as a hidden thing found at night. Metal is each piece of ore. Two days in a place are 80 played minutes. Tundra is Frostreach, Rimehold, Glacier Gate and Whiteout Expanse.
  - A Revenant can hunt 10 creatures of the kind that ended its last life. A soul's first life, or one after a peaceful or accidental end, has nothing to hunt and waits for vows.
  - The Dragonblood has the rarity `deed`: it is never drawn, and only the race comparison plays it.
- 21 skills with their real catalog numbers (17 Basic, Devourer, and Ember Touch's three Advanced evolutions).
- 23 creatures in 5 families (beasts, monsters, undead, elementals, spirits and fae) from the Bestiary, including three lightning creatures (Storm Hawk, Spark Elemental, Thunderhorn Stag), across 40 regions: the 6 starter regions from the World tab plus 34 more (`tools/grow_map.py` generates them).
- `lands.json` holds the twelve lands that worlds are made of, the rules every world map keeps to, the outposts of missing lands and the anomalies. The simulator doesn't read it: its 40 small regions stay in `regions.json`.
- Names live in `strings.en.json`; every file has a `schemaVersion`; `data/schemas/` holds JSON Schemas that the tests validate every data file against.

## Worlds from a seed

`WorldGenerator.Build(content.Lands, seed)` builds a whole world: The Great Range, one continent with its lands, areas, towns, roads, ferries, rivers, leylines, dungeon sites, bosses, caves, outposts and factions. `content.Lands.Facts(seed)` gives only the seed, the lands and the anomaly, which is all that the calendar needs, and `Awakening.Draw` says which general skills can be learned there.

- **The same seed always gives the same world.** Every draw goes through `SeedDraw`, each kind of thing has a stream of its own, and the generator uses no function that may differ between machines (sine, exponent, power, `System.Random`). `WorldMapSeedTests` pins three worlds; if one of those numbers changes, every world changes.
- **A layout that breaks a rule is thrown away** and the seed draws the next one. A world takes about 0.4 seconds.
- `dotnet test` builds 90 of the 630 possible sets of lands and checks each map from the outside. `SOULBOUND_ALL_WORLDS=1 dotnet test --filter WorldMapPart` builds all 630 in about 2 minutes. Run it after every change to the generator or to `lands.json`.
- First values, not yet played: how far the seed moves the aether (15%), equal odds for every anomaly, ten cave systems. Test values: how strongly rich aspects draw skills, and the size and terrain of each land.
- Open for the step that builds the lairs: the Drowned Leviathan lives in open water by the harbor and must be reachable without owning a ship.
- The game plays on this map: every life has the world of its own seed, see [client/game/README.md](client/game/README.md).

### The land in meters, and who stands where (rules only)

`WorldGround.Of(content.Lands, world)` turns a world into ground to walk on, and `new WorldLife(content, ground)` puts creatures and things to gather on it. Both ask only for a world, so whoever builds one decides where the seed comes from. X runs east and Z south, in meters from the northwest corner. A world takes about a quarter of a second for each.

- **What to ask:** `Height`, `Water` (how high it stands, or null), `Standable`, `LandAt`, `AreaAt`, `WayGap`, `RiverGap`, and the lists `Places`, `Ways`, `Rivers`, `Fords`. One question takes about a microsecond, and nothing is changed by asking, so threads may ask at the same time.
- **Everything can be walked to.** A trail goes from each town to every area of its land. No road or trail is steeper than 20 degrees, and rivers are never deeper than 0.85 m, because Dwarves can't swim. `Fords` lists where a bridge belongs. Only the Leviathan's lair lies in the sea.
- **The patch around Dawnwick** has 440 m of level ground in the middle of the Sunfields, with no river, way, place or creature of the seed. Its own river goes on from where it leaves the patch.
- **The numbers** are under `ground` in `lands.json` and `fill` in `areas.json`. How the hills look is in the code.
- **By the sea:** a Sea Serpent always lives where the sea begins. So does a Reef Crab whose square of the map touches the coast; the others live inland. `WorldGroup.Shore` says so, and whoever puts such a group into the world asks for `Kind.ByTheSea`, which never goes more than 25 m from the water.
- **How long a beaten group stays away** is answered in one place, `WorldLife.ReturnsAfterMinutes`.
- **A saved life names only its seed.** So every change to this code or its numbers moves the land under players. `ASeedAlwaysGivesTheSameGround` fails then: raise `WorldGround.Version` and say so in the pull request. The life was saved with the old number (`LifeWorld`), and wakes at the wayshrine.
- `dotnet test` tries 12 worlds. `SOULBOUND_ALL_WORLDS=1 dotnet test -c Release --filter WorldGround` tries 400, which takes some minutes.
- **No walk between two towns takes over 50 minutes** (`longestWalk`). About one world in twenty would have one that does, so the whole map is smaller there, by a sixth at most. `LongestWalk` says how long it is.
- **Trees, bushes and rocks:** `WorldScenery.In(ground, column, row)` lists them for one square of 128 m, always the same for a seed. They keep off ways, rivers and places. How many a land has is in the code, because it is only looks so far.
- **Walk through it** with the client: `--world=SEED`, see [client/game/README.md](client/game/README.md).

## Areas of a land (rules only)

`data/areas.json` says who lives in the five areas of a land and what grows there. `Areas.cs` answers for one area: `Living` (kinds and levels), `Growing`, `HazardsOf`, `Around` (what `Hazards` needs to know) and `CoreOf` (the core of its dungeon). Every area knows its land, so a land's own hazards come there. The wide land of the played game is filled from it.

- **All twelve lands are in.** The Sunfields too, but the ground around Dawnwick stays made by hand (`Growing.cs`, `Creatures.cs` and `World` in the client). A new creature goes in `creatures.game.json`, its material in `items.json`, its name in `strings.en.json`, and its id in the list of its land. The validator and `AreaTests` check the rest.
- **Where the rule by tiers doesn't fit:** `own` names who lives in one kind of area, and `levels` gives its levels. The Sunfields use both: the Old Ruin stays as it has been played, and Battlemages, not Knights, hold the Warlord's camp. `elsewhere` lists creatures that belong to no land, such as the Slayers.
- **The simulator stays as it is.** A creature that it meets too gets its body for the played game under `bodies` in `creatures.game.json`, not in `creatures.json`.
- **For the step that places creatures:** a Storm Hawk must land or dive low for each attack, so that somebody with a sword can reach it. The one Common creature on the land around a haven stands far from the gate and always alone.
- **The two dragons that are no region's boss.** `WandererLand` picks the land of the world's one Young Dragon. The old dragon (`sleeper` in `areas.json`) has its nest in the wilds of the Ashlands, or in its outpost. It is as strong as a boss but `IsBoss` is false, so no deed about bosses may count it. It never attacks first, and it pays the same player only once in 36 in-game days, although another one settles there after 6.
- **For the step that builds the Saltmarch:** the Drowned Leviathan's lair is a ring of wrecks and rocks with ground to stand on. A boat takes anyone there and back for a ferry's fee, from a jetty outside Gullhaven's gate, also those the town keeps out. Whoever has no coin is still brought back. The Sunken Temple can be entered and finished without swimming, because Dwarves can't.
- **For the step that builds the choice of a birthplace:** the Riftlands go from level 9 around the haven to level 19 in the next area. The game must say so there, and people in the haven should point to the nearest road.
- **How bosses fight:** `data/bosses.json` has the numbers, `Bosses.cs` reads and checks them, `LiveBosses.cs` says what a blow may take from a player, and Soulbound.World/`BossFight.cs` runs the fight. `WorldLife` puts one in the middle of each lair. The numbers are approved first values; nothing there may be tuned to make a table look better.
- **Not built:** what Silver, Bone and Void Glass do. The Bestiary names skills that some new creatures teach; those skills aren't in the data yet, so `teaches` is empty there.
- **Hidden places** (`Secrets.cs`) are read from `data/private/secrets.json`, which git ignores. This repository is public, so never commit that file or say in code, tests, commits or pull requests what is in it. Everything runs without it, and a test fails if git ever tracks it.

## The validation gauntlet

The Main tab says hand-written catalog entries pass the same ten checks as generated ones (Generated Content tab). `ContentValidator` enforces what can be checked in plain code today and says so for the rest:

| # | Check | Status |
|---|---|---|
| 1 | Schema | enforced: known tiers, systems, tags, counters, skills, races, creatures, regions; every name has a string |
| 2 | Laws | partly: spirits cannot be given Will techniques; a recipe that takes a rank too high for its tier is a warning |
| 3 | Tags | enforced: a magic skill's tags must contain its aspect or a compound of it |
| 4 | Pricing | enforced: power inside the tier budget; passives carry no power |
| 5 | Uniqueness | enforced: no two skills differ in fewer than 2 recipe parts |
| 6 | Unlock rule | enforced: rules name real tags and counters; a tag nothing can produce is a warning |
| 7 | Graph fit | enforced: one tier up per evolution, no cycles; skills with no link are a warning |
| 8 | Simulation | only told, never enforced: see below |
| 9 | Lore and naming | partly: names exist and are unique; lore and tone need a human |
| 10 | Interactions | only told, never enforced: see below |

### New skills that nobody wrote (rules only)

Nothing in the played game or the simulator uses this yet, and nothing calls an AI. `Gauntlet.Check` takes a proposal and the deeds that inspired it, and runs all ten checks in order. A proposal is a recipe out of known parts: a weave, a technique or a passive. Everything else is worked out: tags, tier, rank, price, power, thresholds, families. The same proposal always gets the same answer, and each entry keeps the version of the checks that let it in. The numbers are first values that nobody has played, in `data/gauntlet.json`.

- `SkillTraits.cs` says what every skill is made of: its families, its stacking bucket, and what it does in a fight. A new block of a race skill has to be added to `Traits.BlockFamilies` or `Traits.NoFamily`, and a hand-written skill without a recipe to `Traits.Coded`. Tests fail until it is.
- `Sparring.cs` is a few fights without dice, a quarter of a second at a time, with the real rules for damage, status effects, reactions and prices. It compares a skill with what the budget of its tier buys anyone. Staggers by skills are on the control timer there too, so only control that is far too long to begin with counts as endless.
- `Interactions.cs` tries a skill beside others: loops, free use, endless control, users who can't be killed, and the band.
- **Hand-written skills are never changed.** `dotnet run --project src/Soulbound.Sim -c Release -- --skill-report` lists what the checks find in them, alone and in pairs.
- While `bandPlayed` is false, a skill outside its power band gets a warning. Loops, free use, endless control and users who can't be killed are refused all the same.
- `SkillCatalog.cs` is the one catalog of all players: probation for the finder alone, sharing after two real days and 20 uses in at least three fights, a queue for what is found in a week that is full, versions that count from the next birth on, small automatic changes, a queue for a person, retiring, merging, and a second run of all checks when the laws change. It knows souls by their ids only, has no clock of its own, and `CatalogRecord` is all that has to be saved.
- **Whoever connects it** runs a new name and flavor text through the safety filter before its finder sees them. A person reads them before the skill is shared. It also has to fill `Dossier.Contexts` (deeds by place and kind of foe) and to tell the catalog when a fight and when a life is over. Uses count for probation after each fight. An idea that ends in a known skill (`Found.Known`) never hands that skill over: it may be shown as a hint, but the soul has to earn it by its own rule, whatever its tier.
- **Not built:** comparing skills by meaning, the look at lore and tone (a person reads each name and text before others get the skill), Unison Arts, weaves on oneself without Vita, constructs, death saves and conversions in new passives, craft and social skills, evolutions and fusions proposed by themselves, creatures and item recipes.

## Compounds, reactions and skill growth

Compounds and reactions work in the played game (`client/game/README.md`, "Marks and reactions"); the simulator uses neither. Skill growth works in both (`client/game/README.md`, "Skills that grow"). The numbers are first values, in `data/magic.json`; the skill links are in `data/growth.json`.

- `Compounds.cs`: what a weave's core is (`Mix`), how well it holds (`StabilityOf`), the tags it feeds, the rank it takes, and what happens when a cast goes wrong (`EndOf`, `Lands`, `Backlash`). The game throws the dice, and only for a weave below 100%.
- `SkillPlan.cs`: `SkillPlans.Of(content, skill)` turns a skill's data into everything its hit does. **A new spell is data only:** give it a `weave`, and it does what its compound does. Give it `effects` to do something else. Its `power` is what is left after the effects are paid for, and the validator checks the sum.
- `Reactions.cs`: one `Marks` for each body. Call `Hit` for every hit with an aspect, and `Suffer` on each body the reaction reaches. Pass `triggered: true` for whatever a trigger did.
- `LiveReactions.cs`: marks and reactions in a played fight. The mark is on the creature (`Foe.Marks`), so two players can work together. The rules know no distances: the game answers through `IWhereabouts`, and without one a reaction reaches only the creature that was hit.
- `SkillGrowth.cs`: `Next` and `Evolve`, `Offers` and `Agree` for an active skill that would become a passive one (it waits for the player's yes), `Fusions` and `Fuse`, `Sleep` and `Wake`, `Clashes` and `Strength`. A link works as soon as both skills are in a skills file.
- `LiveGrowth.cs`: growth in a played fight, and what the grown spells do: a lance goes through everyone, a burst reaches everyone near, a trail burns whoever steps into it. Their numbers are in `data/general-skills.json`.
- **Ask `LifeEngine.Knows`, never the list of skills,** when a rule, craft or deed wants to know whether a life has a skill: one that was used up is still known. Ask `Works` for a passive, because it may be asleep. `GrowthRecord` is saved with the life.
- **In the simulator** a skill grows when its mastery and uses are enough. `--set growth-rank=1` also asks for the magic rank of the next tier, as the played game does, and `--set growth-keeps=1` lets a grown skill keep the levels of the old one for the rank.

## Enchanting and runes

Both are in the played game, see `client/game/README.md`. The simulator uses neither. The numbers are first values that nobody has played, in `data/imbuing.json`.

- `Imbuing.cs`: one `Imbuing` for a life. `CanEnchant` and `Enchant` set a spell into an item, `CanTrigger` and `Trigger` use a charge, `Rest` and `Refill` fill it again, `CanCarve` and `Carve` put runes in. `Bucket` and `ArmorValue` add worn runes to what gear does.
- A new rune is a line in `imbuing.json` and two texts. A new spell needs nothing: whatever has a `weave` can be set.
- **In the played game** `LiveImbuing.cs` does it: `StartEnchanting` for the work, `RefillCharge` for the motes. What is in an item is in `Gear.In`, so it is saved with it and goes where it goes. In a shared world both are chores (`LiveChores.cs`), and the server says when the work is done.
- **Runes** are carved with `StartCarving`, practiced with `StartPractice`. Only a Runesmith can yet: the skill Runecraft is learned from books, which are not in the game, and still needs its entry in a skills file.

## Golems

The played game uses these (`client/game/README.md`, "Golems"), the simulator doesn't. The numbers are first values, in `data/golems.json`.

- `Golems.cs`: one `Golems` for a life. `CanBuild` and `Build` make one, `Refuel`, `Mend` and `Relight` look after it, `Share`, `Blow`, `MaxHp` and `Defends` say what it does in a fight, `Within` says who comes along into a dungeon.
- Beasts and golems share their places and are both a `Follower`. `Pack` holds them together and answers for both: who walks along, who fights, how strong each is. The table in `golems.json` repeats the two taming skills of `spec.taming.bonds`, and the validator refuses it when they differ.
- **Golem Craft and Golem Lord** are not learned like others: Golem Craft is a fusion of Smithing or Carpentry with Enchanting (`data/growth.json`), and Golem Lord's deed asks for Golem Craft first. `GolemRecord` is saved with the life.
- **Not on the shared server yet,** as companions and mounts. There nothing is offered that would build one.
- Practice runes are `Imbuing.Practice`. The deed "carve 20 runes" is `ImbuedItems.Carved` and `Practiced` together.

## Battle Will: techniques, Surge, pressure

The played game uses these (`client/game/README.md`, "Battle Will"). The simulator reads only Drive by race. The numbers are first values, in `data/will.json`; what a technique costs and what builds Will stay in `spec.will` of `config.json`.

- `Techniques.cs`: `content.Will.Plan` turns a form and its intents into all that one use does and costs. `RankFor` and `Fits` say who can build what. A new form or intent is data only while it uses effects that exist.
- `WillArts.cs`: one `WillArts` for a life. It answers for Proficiency, Discipline, Drive, `Surge`, `Imbue`, `CutsSpell`, `Presses` and `Clash`, and for magic and Will together (`Divided`, `Carry`, `StabilityOf`). The caller owns the meter and the clock.
- **How the game uses it (`LiveWill.cs`):** `WillRecord` is saved with the life, `BeginFight`, `Learn` and `Landed` are called for each fight, weapon and technique. `Cut`, not `CutsSpell`, is asked for a creature, because a cut counts as control. Only a technique's first hit builds Will. `LiveBlade.cs` uses `Carry`. Clash waits for a part of its own.
- **Stances.** Until 2026-12-30 one cost 10 Will a second and stopped all Will gain. A player in one lost their techniques, and even a nearly free stance won 1 or 2 of 20 dungeons, against 17 with techniques alone. Now Will is still gained and each intent has its own small price. In 20 paired dungeons each, Crush won 20, Ward 19, Swift, Pierce and Fortress (Ward with Steel) 18, Sever 15 and Steel 12. None of them clearly beats techniques alone, which is the aim. Only Ward clearly saves health, and Fortress clearly takes longer. Steel looks weak rather than strong.

## Race skills (rules only)

What the skills of the races and forms do. All 29 races are in: 557 skills, of which 105 wait for something the game lacks. The simulator uses none of it, and the played game only what is listed as connected below. The numbers are first values that nobody has played, in `data/race-skills.json`.

- `RaceSkills.cs` holds the data's shape and the validator. `Of(life)` lists the skills a life has: a form's skill stays for the whole life. `BodyOf(life)` says what its body can and can't do, where the newest form's number counts. `Plan` says what one use does and costs.
- `RacePowers.cs`: one `RacePowers` for a life answers what the fight asks: `Struck` and `Reflects`, `Deals`, `Blow`, `Rise`, `Meal`, `Sun`, `Consecrated`, `Mends` and so on. It changes only its `RaceRecord`. The caller owns health, Will, motes and the clock.
- **A skill is data only** while it uses blocks that exist. A race is in the file with every skill of its tree or not at all, and the validator holds each skill to the budget of its stage.
- **A skill that needs something the game lacks** names it in `waits`. A test lists all of these: take a skill off the list when you build it.
- **For whoever connects this:** save `RaceRecord` with the life. `Struck` wants the damage after armor, because it counts `damageTaken` itself: don't use `LifeState.DamageTakenFrom` as well. Only one death save fires in a fight, or in 60 seconds outside one, so tell `Rise` whether one has. Reflected damage sets off nothing and builds no Will. A corpse can be used once, and a broken-off meal uses nothing up. Give `Struck` the most a healing spell of the same cost would heal when a dark spell is cast on oneself. Rising again was no death: no legacy, no karma, no deed about dying, and no kill for the other side until the body stays down. A promise made during a fight doesn't count for that fight. Consecrated ground is what a light spell or a temple has blessed, never a leyline shrine, and the game shows it beforehand. The sun isn't a fight, and it stops during the revival hour. Raised helpers and companions together are worth a pair at most. A skill that waits has to say so on its form's card before anyone picks it. Measure how much of a day a Revenant can play above half health, and bring it to review if that is under half.
- **Limits that no skill lifts:** a town that opens to a race stays closed to a bounty and to a bad standing. What a Homunculus brews out of itself can't be sold, used as an ingredient or handed in for a quest. A foe that can't reach its attacker (Siege Mode, Bombard) gives up after `foeWaitsSeconds`, except a boss in its arena: check that each boss has an answer at range before connecting these. `Undoes` counts as the death save when the hit would have killed.
- **The race card has to say it** before the player picks: which of a form's skills still wait, and that the Ogre's Brute Force does.
- **Flying** (`Body.Flies`, `air` in the data): free in peace, stamina in a fight, only under the open sky. `InReach` says whether a short weapon reaches the body. The cost stays until the fight is over, so landing doesn't start afresh. A foe that can't reach it for `foeWaitsSeconds` gives up. Gates, guards, patrols, archers and the dangers of the land count in the air as on the ground. A stun, a bind or a petrification in the air ends in a fall at `fallShare`.
- **Beasts** without hands, gear or speech still listen, are thanked, carry coin and the things of a quest, trade by pointing, and mend by eating (`Body.Eats`). Hawk and Serpent hold one thing of up to `mouthWeight` in beak or mouth. Hibernate moves the body's age, hunger and potions, but no deadline, no refill, no deed that counts days, and never the world's clock. `RacePowers.PassAlone` moves the body's clock and `RaceRecord.Skipped`, which keeps how far the body is ahead, in one step, so a skill that works once a day counts the world's days. `Sleep` calls it itself. Phase Step never leads into or out of a dungeon, past a sealed door or into a boss's arena. `will.json` lists the forms that speak.
- **Breath:** a skill with `breath` is a spell of the body, and `own_element` among its tags becomes the element of that life. `RacePowers.Spells` counts for breath too, `BreathElements` says what it can be, and `KillReadies` whether a kill ends its rest. The caller counts the rest, `Tomes` and the worth of the `Hoard`.
- **Two bodies** (`shifts`): the caller sets `RaceRecord.Shifted` when `Shifts` seconds are over, keeps the share of health, and lets the gear wait. `Hunted` says from how near guards strike on sight, and the way to the trader at the gate stays open. `WyrmHuntersCome` leaves whoever keeps the Peaceful Vow alone, unless there is a bounty on them.
- **A Mythic skill for a Dragonblood:** ask `RacePowers.Earns` beside `LifeEngine.RuleHolds`. `soulKeeps` names a skill that belongs to the soul from then on: whoever connects souls gives it to every later life.
- **Spirits** (`Spirits.cs`, `spirit` in the data): one `SpiritBody` for every life whose category is Spirit by now, so also for a Phoenix. `Tick` moves its Manifestation, takes and gives Resonance and lets a Dryad fade; `Struck`, `Casts`, `Echo`, `Wind`, `Contest` and `Reform` are the rest. Save `SpiritRecord` with the life. The caller knows where echoes, woods and storms are, what is made of iron, and where the Anchor stands. `Strength` counts for everything a Dryad does and heals. **Its own healing:** `Casts` returns the paid cast, and all that the cast heals of its own caster goes through `SpiritCast.Heals`, for race skills, general skills and spells alike. It gives back at most half of what was paid (`castGivesBack`), over its whole time and from all foes together. What it heals of others stays whole. `LiveHealing.MendSelf` has to use it as soon as somebody can play a spirit. Two spirits who heal each other still gain. No bot heals with a skill, so the simulator can't show this rule.
- **What the caller of a spirit has to keep:** each dispersal costs the Anchor half its health, and `Reform` says whether the life goes on. The day that passes moves age and lessons, but no deadline and never the world's clock, and neither the Anchor nor a skill that works once a day gains by it. `Reform` lets it pass itself (`RacePowers.PassAlone`). `SpiritRecord.AnchorHurtAt` begins at minus infinity, which JSON refuses to write by default: save it as an empty value. A fight leaves one echo at most, and eating one feeds the tags in `EchoFeeds`. Dangers of the land pass by whoever isn't `InReachOfHazards`. The ranks of the astral plane stay for every art that a race isn't born with, also for forms that become a Spirit later, and their cards say that potions do nothing for them. Glamour breaks when an attack or a theft is seen. Prank and Lullaby never touch allies.
- **Measure once these races can be played:** how often a flyer escapes a patrol, how much of the time a Revenant is above half health, how often spirits lose their Resonance to hazards and how often a player finds an Anchor, and whether every boss has an answer to a Siege Mode and a Bombard from out of its reach.
- **The six playable races** (Human, Elf, Dwarf, Beastfolk, Slime, Goblin; 130 skills, 19 of them wait): their blocks are in `RaceSkillsPlayable.cs`, what they answer to the fight in `RacePowersPlayable.cs`.
  - **They are connected in parts.** A life that is played has only the skills named in `connected` in `race-skills.json`, and a life of the simulator none (`LifeState.Played`). Whoever connects one names it there, together with a trial that it works, on the shared server too, and a text `form.<id>.now` for the form's page. Skills that stood in code before, such as Deep Forge or Hunt Frenzy, carry a `note` and work as ever.
  - **Connected: the first twenty, which change a fight.** Clear Mind, Inner Calm, Stillness, Champion's Resolve, Still Water, Perfect Form, Unbreakable, Arcane Blood, Starlit Mind, Heartwood, Iron Skin, Lunar Blessing, Moonlit Hunt, Acid Body, Crystal Core, Elastic Body, Mana Lattice, Dissolve, Rift Taste and Dirty Fighting, in `LiveRace.cs`. What a foe loses to acid or Dissolve belongs to the foe, so everybody who fights it gains. What is counted in a fight is saved with it (play number 35). In a duel there is one foe, no helper, and nobody else who has hurt it (`SharedFight.OthersHurt`).
  - **Connected: the other twenty of the body.** Versatility, Forest Kin, Sylvan Step, Wind Arrow, Shadow Veil, Elegant Weave, Trackless, Silent Step, Running Shot, Fade, Living Metal, Runeforged, Molten Core, Stone Breath, Caustic Pool, Contagion, Prism Body, Refraction, Scavenger and Vanish. What needs more than one line is in `LiveRaceMore.cs`: pools on the ground, poison that jumps, spells sent back, being out of sight, runes in what is forged, and wrecks. Pools, the time out of sight and the spells sent back are saved with the fight (play number 37).
  - **Connected: ten for senses and people**, in `LiveRaceSenses.cs`. Tremorsense, Vein Sight, Scent of Blood and Veil Sight show signs (`Feels`, `SeesVein`). `StarMap` tells the weather of three days on the map. With Lucid Mind and Truth of the World `Prospects` fills a part of the page of skills: what a deed has begun, or everything this life can still earn, never a skill whose deed nothing counts. Echo of Ancestors, Presence and Silver Word stand where the number is worked out: `TellsFrom`, `GeneralPowers.Chance` and `Reputation` (`Welcomed`, `Gain`). None of them needs a new number in a saved game.
  - **Towns that refuse a race** (Pack Bond, Apex Predator): `Reputation.TownTier` treats a faction that is Hostile only for what somebody is as Wary, at its gate and its stalls. The rule is there and tested, but both skills are connected later, with the helpers.
    - Forest Kin asks whether a beast is of the forest and calm. Whoever strikes one is no friend of the forest for the rest of that fight.
    - A beast that lost sight of a Trackless elf goes home after `searchSeconds` times the skill's share (`LosesTrackAfter`, asked by `Mind`). A thinking foe searches as long as for anybody.
    - A pool hurts only a foe that already fights, and only while it stands in it. Running Shot needs Steady Aim.
    - A wreck is taken apart once in a life: `noTrailPatrols` and `wreck` in `race-skills.json` hold these numbers.
    - **What the shared server still needs** (these four work only when playing alone): the arrow that curves, the time after which a bounty patrol gives up (`Patrols.cs`), the offer to take a wreck apart, and lava that doesn't burn a Molten Core.
  - To try one: `--duels=death_knight --trained --form=corrosion_slime --race=slime`, and `--form-skills=dissolve` to leave the other skills out (see `client/game/README.md`).
  - `when` names a time or place ("night", "dim", "forest", "underground", "shifted"). The caller tells it with `RaceMoment`. `MayUse` answers place, time, hands and the day; cost and rest are the caller's.
  - **Limits for whoever connects them:** reductions of one kind of damage stay within 30% together with what general skills give. Control on bosses follows the Control rule. Turret, spirits of totems, slimelings and golems of scrap are worth one pair at most (`WithinAPair`). A wall never stands in a town, and never shuts another player in or out for longer than it lasts. A theft leaves less for the foe to drop. What reflects, fills or heals by spells asks only for spells of foes (`foes`). A shape never carries a real player's name.
- **Bonuses of one kind don't add up**, whichever skills they come from: the best of those that work now counts. A skill with `needs` sleeps in a body of another category.

## General skills (rules only)

What the skills of the Skill Catalog do that the game doesn't have yet, in groups. All six groups are in: combat and resistance (34 skills), magic (17), senses and movement (18), crafts and people (20), the Unique tier (38) and the Mythic tier (15). Iron Stomach waits for food that has gone bad, Lie Sense for people in quests who lie, Climbing for climbing, Language Study and Polyglot for languages, Performance for performances, Scholarship for books and tablets, Chronicler for the Codex, Kingmaker for settlements, and Dungeon Heart for dungeons that somebody can claim. The simulator uses none of it. The played game has the 22 of [the body](#general-skills-in-the-played-game) so far. The numbers are first values that nobody has played, in `data/general-skills.json`.

- `GeneralSkills.cs` holds the data's shape and the validator. A skill is made of the blocks of a race skill and a few more. `Awake(life, growth)` lists those that work: a passive one goes on working in what it grew into, a skill to use is replaced by it. `Technique` plans those that are a form and intents of Battle Will.
- `GeneralPowers.cs`: one `GeneralPowers` for a life asks its `RacePowers` and puts both together. Whoever connects this calls `Struck`, `Deals`, `Armor`, `Resolve`, `Holds`, `Ambush`, `FreeOf` and `Moves` here and no longer there.
- **How bonuses add up** (Skill Interactions): general skills add to one another, but of those that grew from one another only the best counts. A race skill multiplies with that. Cries and songs are a bucket of their own (`bucket`), where only the strongest counts. Against the undead only the strongest bonus of all counts. Status effects take the shortest time that a skill gives, because two halves would make none.
- **The hard caps** hold over all of it: `caps` in the data, `GeneralCaps` in the code, one test for each. Cooldowns, prices, healing from own damage and avoided hits have their rule and wait for the skills that need it.
- **Armor** is judged by the damage it takes off, not by its number: `GeneralSkills.LessTaken`, in the best suit of the tier. Stone Skin takes off 8%, Iron Body 12%.
- **What nobody can earn yet:** `deed` names a deed that nothing counts. A test lists them. Whoever connects a skill adds its counter in the same step, never before.
- **For whoever connects this:** a world keeps the skills it drew (see the next part), so a skill added to the catalog later changes nothing for a life that has begun. Stone Skin, Fire Resistance, Cold Resistance, Parry and the others that are in the game already do their work there: where one has grown into a skill of this file, count the better of the two, not both. The caller keeps the time that `Wakes` gives, and what `HealsFrom` has healed in the last second. A shield, a thing to throw or a bow in hand is asked with `Holds(skill, family, shield)`.
- **Who a taunt and a war cry reach:** `GeneralSkills.Hears`. Never a boss, a person, a calm animal or somebody who has given up. Assassinate kills like any other blow, so it breaks a Peaceful Vow, and whoever sleeps is unaware. Perfect Parry sends back only what a plain parry can stop, never the big blow that a boss announces.
- **Spells** of the catalog are weaves: `GeneralSkills.Spell` works out price, power, stability and effects from the motes. `GeneralPowers.Motes` is the price for this life and `CastSeconds` the time. `power` in this file is the whole power of the weave, as in the Magic tab. `skills.magic.json` keeps what is left after the burn and other effects, so move them over with care: the simulator reads that file. Ember Trail hurts each foe once per cast, and shields of Mana Barrier don't add up.
- **Control:** Spell Focus takes the instability off two motes at energy 4, Quick Cast off all of them. Motes at energy 5, open bonds, opposed pairs and armor cost what they always do. Pass `SteadyMotes` to `WillArts.StabilityOf`: with a focus and with Unison it never adds up, the best one counts.
- **Whom an area reaches:** `AreaReach.Of`, one rule for spells, techniques, reactions and fire on the ground. Never a calm animal, a companion, or somebody who has given up, and somebody of the town only if they fight already, and with a Peaceful Vow only those who already fight the player.
- **Shadow Step and Wind Walker:** the caller checks that both spots are dim and that the way is in sight. Shadow Step has the limits of Phase Step, and the blow after it is no strike from hiding. The dash in the air works once until its bearer lands, and the glide isn't flying.
- **Senses:** `Unveils` and `Tracks` say whether something is seen, shows as a shimmer or not at all, by the tier of the skill that hides it. Against players a sense shows what a body does or hides, never a name, a skill list or numbers. None of them shows a secret of the story, an unlock rule, or what the Codex keeps back. Truth Seer sees feelings and wishes, and later which sentence is a lie, which counts as a clue. True Sight tells nobody what it sees.
- **Pathfinding** shows places as unknown points, which is no discovery. Leave out what `LifeMap` leaves out: a boss's lair, a rift, a secret, a rare spot, and any trail that leads to one.
- **Weak Point:** the caller knows whether a blow hit the spot, because it lies on the body that is shown. `RaceMoment.InTheWild` is for the Ranger: under the open sky, away from towns and dungeons.
- **Foraging:** call `Foraged` when the time is up and not before. The food can't be sold and only cooking can use it up.
- **Scent Tracking** stands in `skills.general.json` with another category and one more tag than in the catalog. It stays so, because the simulator reads that file. `GeneralSkills.Needs` says that Beasts need half the trails.
- **Asking, lying and threatening:** `GeneralPowers.Chance` takes the place of `People.Chance` and stays within the same 5% to 95%. `AsksAgain` allows one more try on the same day, in another manner. `Trust` multiplies what a person comes to like somebody for, never what they hold against them.
- **Coin:** `Buys` is the price at stalls and for repairs. What merchants pay stays at 40% for everybody (spec), so work with bought things earns at most 60 coin an hour with Merchant Prince if nothing ever fails, and loses by it as it is. A test holds that. Round the whole purchase, not each unit, or 5% off 10 coin is nothing.
- **Silver Tongue:** `TalksDown` gives the chance, or null for a foe that won't listen. The caller asks each foe once, lets one leave in a fight, keeps the time since the last one, and lets it go as somebody who was spared. It gives nothing again until it has come back as a new one. A quest's own goal never leaves that way. The limits are those of Shared Peace.
- **Fear:** `GeneralSkills.Cows` says whom Intimidation's shout and Dread Aura frighten, once per foe and fight, out of those that `AreaReach.Of` reaches. A foe that flees gives nothing by it. The shout isn't a skill of the bar in the catalog, so it goes on after Dread Aura. The control rules of a fight apply.
- **Leading:** Leadership and Commander make companions and golems stronger. The bonus for a party is a battle state, so it doesn't add to a cry. Parties and squads don't exist yet, nor do the shop and the caravan of Merchant Prince.
- **Crafts:** Master Smith needs no numbers of its own: its tier aims for Masterwork, and that has two rune slots.
- **Dishes of a Gourmet** lend the cook who eats them one Basic passive skill they have begun to earn and don't have yet, for as long as the dish works. The guest at a cook's table waits for the shared world. One at a time. It counts for no deed, no fusion and no form, and never gives coin, items or experience. Scholarship counts for reading and places of lore, not for entering an area. Mixed potions count as one, and a second one ends both. A bolt in a trap comes besides the hold of the Spike Trap and in place of its blow.
- **Unique spells:** `SpellPlan.Strikes` says how often Stormcaller strikes, each time with that part of `Each`. Lightbringer hurts only the undead and heals each friend in it with `Heals`. Nightmare deals its damage when the sleep ends (`AfterHold`), and `CanHold` says whom it can hold. `Field` is what Rime Field does to one foe: the slow and the longer blows are one control effect on the shared timer. Gravity Well never draws anyone over an edge or out of an arena.
- **Blood Pact:** `BloodFor` gives the share of health a spell costs, or null if the spell doesn't start. Never for a spirit. What has turned into motes doesn't come back as health for 10 seconds, and the caller watches that.
- **Death saves:** one a fight, over everything (`Holds`, then `Rise`). What works in every fight goes first, and what fires no longer stays ready for another fight. Phoenix Spark works once in a life, so a race's own way to rise comes before it.
- **Reaper's Mark:** `StopsHealing` gives the 20 seconds in which nothing heals the foe, players too. One mark at a time.
- **Mirror Soul** turns around the first spell of a fight, never one that has come back already and never the big one that a boss announces. **Lifebinder:** `Splits` comes after the armor of whoever was hit, and the other one's armor doesn't count again. `Linked` says how long the bond lasts.
- **Weapon Saint:** ask `LevelOf` where a skill's level is read for its strength, and nowhere else. It opens no growth and gives no rank points.
- **Other bodies:** Ghost Walk, Wraith Form and the walk of Earthsong have the limits of Phase Step. Earthsong never leads into a dungeon, through a shut gate, or to a place that a quest or the story keeps closed. Shapeshifter sets `AsBeast` when the change is over, and players see that it is a shape. Many Faces has the limits of Glamour and never looks like a player or somebody with a name (`MayLookLike`).
- **Mimic:** the caller asks `Copies` only for a skill that somebody has used in this fight, and calls `FightEnds`. The copy costs its own price.
- **Oathkeeper:** call `Lied` when a lie is told to a person. It sleeps for the rest of that day and the next.
- **Beast Tongue:** `Asks` works once a day for each single beast. It never tells of a secret, a rare spot or a boss's lair, and Soul Sight says nothing about what the story keeps.
- **Finds and coin of the Unique tier:** `CoinTimes` and `CritTimes` take a die from 0 to 1. `Finds` is for creatures only. `Exchanges` never gives a material that sells for more than what went in, which a test holds for every pair. Devourer works once for each body.
- **Measure first when connecting:** Blood Pact with Oathkeeper, then with Executioner and a race's own bonus.
- **Mythic spells** hold although their motes are hot, because their caster has woven them so often: `GeneralSkills.Spell` counts only open bonds and opposed pairs. Woven by hand the same motes shake as always. Tempest Lord follows its caster and strikes five times. Abyssal Tide pays for its push with power, and its water lies where the wave ran. Inferno Sovereign moves the fires that `Gathers` allows, and they burn only its caster's foes from then on.
- **Nobody changes a region for everybody.** Tempest Lord only knows tomorrow's weather (`Forecasts`), Dawn Herald keeps the undead off its caster and whoever stands near (`Banishes`), and World Anchor raises earth for 30 seconds (`MayRaise`).
- **Packs:** `Calls` when a skill calls one. It gives the pack that leaves, because only one fights at a time. Companions, golems and Spirit Bond stay.
- **Void Step as a journey:** ask `Journeys` as it begins and `Arrived` when it is there. A blow breaks it off without using up the day. `found` is what the map lists as found, and whoever has a bounty patrol after them can't go.
- **Deathless:** ask `Denies` before `Holds` and `Rise`. It is the death save of that fight. **Fate Reader:** `GoesBack` gives back place, health, motes, Will and whatever ails or helps the body. Foes, other players, coin, experience and things stay as they are, those that were picked up, made, given away or used up in those seconds too, so nothing that can be sold ever comes back.
- **World Anchor** still staggers when it is parried or its guard is broken (`Staggered`). **Archive Mind:** `Reacts` stretches the moment for a parry and a dodge, because a shared world can't slow down.
- **Tyrant's Dominion:** `MayRule` has the limits of the Mycelium's puppets, or takes a foe that is afraid. It counts as control on the shared timer and as cruelty, and whoever it ruled flees afterward. Measure it together with Dread Aura.
- **Endless Maw and Perfect Mimic:** call `Absorbed` for what was learned, and ask `Works` in place of `SkillGrowth.Works`. `Keeps` makes the copy of this fight stay if there is room: 36 power together, each counted as the most of its tier. A copy grows from level 1 and never into another skill. `RaceRecord.Absorbed` and `Copies` have to be saved.
- **Living Forge:** `Minutes` is 0 for forged things of Epic and Legendary materials, and as always for all others. `Anywhere` works in peace.
- **Skills of oaths** (#482 to #487, `OathSkills.cs`): `oath` in the data is their only way to be earned, and no world draws them.
  - Empty Hand: pass `FavorsAll(family)` to `WillSet.Plan` for built techniques. A technique is favored once, however many intents it has.
  - Spellbreaker: `Unravels` says whether it reaches, then `Ailing.Interrupt` whether the foe can be interrupted again. A boss loses the weave and may start over at once.
  - Pure Weaver: `Stability` comes last, after everything that lowers it.
  - Lone Wolf: pass how far off the nearest ally is to `Deals` and `Drive`, with each blow. Companions, golems and whoever was called are allies. Without a distance it does nothing.
  - Guardian's Vow: `Vows` when the key is pressed, `StandsIn` once the ally's own death saves have been asked. It uses up the death save of this fight for the one who takes the blow.
  - Purity: weave what `Woven` gives, but take price, rank and stability from the weave as it was. **Measured:** 17% to 27% more for most spells of a single aspect, nothing for those at the limit of their tier, 40% for Ember Trail, which is above the band of 32% (check 8).
- **For the rules of bosses:** ice does nothing at all to a Frost Heart, so no boss may rely on ice alone.

### Which skills a world knows

A world awakens 60% of the 200 general skills, more likely those of the aspects it is rich in. `Awakening.Draw` picks them, and `KnownSkills` is the drawn set, which is saved with the life. **It is switched off** (`drawCounts` in `data/lands.json`) until enough skills are connected, so every world knows them all today.

- **One question:** `life.CanLearn(id)`. Deeds, lessons, growth, echoes and the Skills page ask it. What a life has already, it keeps.
- **Everything awake can be reached.** A skill that only grows out of others waits until one of its ways is drawn. A test looks at 400 worlds.
- **Always awake:** what a race tree needs, and the Soul skills, which count inside the 60%.
- **On the server** everybody in a region lives in the world of that region, so they all know the same skills.
- **Saved with a life** (format 17): the drawn set, what skills used up or absorbed (`SkillRecord`), and the last day on which each skill learned from being of use (`LearnedOn`).

### General skills in the played game

`LiveGeneral.cs` connects them, and the other `Live` files ask it in one line each. A skill stands in `data/skills.general.game.json` with the deed that earns it, so the simulator never meets it. A game that only shows a fight of the server throws no dice, counts no deed and pays nothing.

**Connected: body and resistances (22).** Quick Draw, Steady Aim, Dual Wield, Ambush, Iron Fist, Executioner, Undead Bane, Heavy Lifting, Sprint, Survival, Iron Body, Undying Will, Iron Will, Unshakable, Poison, Shock and Sleep Resistance, Clotting, Poison Immunity, Flame Ward, Frost Heart and Storm Body.

**Connected: senses in a fight (8).** Mana Sense, Night Vision, Keen Hearing, Weak Point, Mind's Eye, Foresight, Analyze and Ranger, in `LiveSenses.cs`, with their numbers in `assumed.senses`.

- **The weak spot** is on one of the four sides of a creature and moves every 10 seconds. `WeakSpots` works it out from the creature's number and the clock, so nothing is sent or saved, and everybody in a shared world sees the same one. A blow finds it from within 45 degrees of that side, an arrow too, and only for somebody who has Weak Point. In its first second on a side it doesn't count yet.
- **Foresight:** every blow of a creature that is after this player begins 0.5 s earlier and lands when it would have, so whoever stands beside them sees it sooner too. A boss that is after them marks its moves earlier too, and only what it does with its whole lair keeps its time.
- **Deeds:** a critical hit counts on foes of at least the player's level minus 5. A hidden foe counts when its first blow was dodged or stopped, or it was struck before it struck. A spell of somebody else counts within 30 m and in sight, once for each caster in a fight and 10 at most in an in-game day.
- **For Weak Point, Foresight, Analyze and Ranger** the foe has to be of at least the player's level minus 5 to teach them.
- **How many blows find the weak spot:** `dotnet run -c Release --project server/played-bots -- spots --seeds 1-20 --kinds dire_boar,knight`.

**Connected: senses for the way (7).** Keen Eye, True Sight, Scent Tracking, Appraisal, Weather Sense, Pathfinding and Foraging, in `LiveWays.cs`, with their numbers in `assumed.ways`. Tracks are in `Tracks.cs` of Soulbound.World.

- **Hidden things** are the one spot of something rare in a land and the traps of others. A sign says that something is there, never what. A spot counts once in a life, and of the traps that the same foes keep two in an in-game day. Secrets of a land will count once they can be found in the game.
- **Tracks:** a beast that gives up a chase and goes home, or that ran away, leaves footprints for 100 s that anybody sees from 15 m. A nose also follows the freshest other trail. A trail counts when at least 30 m of it were followed to the end, or 15 m of one that leads home, because a beast gives up 24 to 33 m from there. It counts once for each beast until it was beaten and has returned, and only for a beast of at least the player's level minus 5.
- **Reading a thing** counts for each kind in each quality once in an in-game day. On a server the thing has to be there: in the bag, or on an open stall that the player stands at. The answer is only yes or no.
- **Weather Sense** shows the next changes on the map. A change counts on the way, after 200 m under the open sky.
- **Pathfinding** shows points without a name. It never shows a lair, a rift, a secret, the one spot of something rare, or a way that leads to one.
- **Wild food** is one plain meal, once an in-game day. It can't be sold, and no recipe uses it. An in-game day counts as lived off the land when everything eaten on it was found or cooked by the player. Bodies that never eat can't earn Foraging.

**Connected: skills for people (8).** Haggle, Persuasion, Intimidation, Charm, Deception, Silver Tongue, Dread Aura and Merchant Prince, in `LivePeople.cs`, with their numbers in `assumed.people`.

- **A trade** is anything of at least 5 coin that is bought, sold or mended. Each kind of thing counts once in an in-game day, and ten at most. Whoever haggles pays less. What merchants pay stays the same for everybody.
- **Requests, lies and threats** that worked count five a day each. A lie or a threat works toward the skill once a day for each person. After a no, Persuasion allows a second try on the same day, in another manner, but neither before nor after a lie or a threat.
- **Friends** count once in a life each. Charm makes what people like somebody for count a quarter more, and does nothing about what they hold against them. Opinions are whole points, so a tenth would do nothing; that is why the most of its tier doesn't bind it.
- **A shout** (Intimidation) makes lesser foes run for 2 s, each once in a fight, and none above the player's level. Dread Aura does it for 1 s to lesser and common foes that come within 5 m. The shout stays on the bar.
- **Words in a fight** (Silver Tongue): two seconds of talk to a foe within 10 m that nobody has hurt. If it listens, it kneels and waits for the player's word, as a beaten one does. Never bosses, Champions, bounty patrols or townspeople, one in a fight, and one in 100 s.
- **Merchant Prince** haggles better. The shop and the caravan come with the players' market.

**Connected: healing and crafts (6).** First Aid and Healer in `LiveTreating.cs`, Master Smith, Grand Alchemist and Trap Master in `Crafting.cs`, `LiveHealing.cs` and `LiveTraps.cs`, and Gourmet in `LiveLending.cs`.

- **Hands on a wound** treat the hurt companion one looks at within reach, or else oneself. It costs Will, which is there in a fight and for a while after it. A wound counts toward the skill when a tenth of the health came back or a bleeding ended, once for each body in a fight, and only after a foe of at least the player's level minus 5 made it.
- **A craft that has grown** goes on where the first one stopped: `Crafting.SkillIn` follows what a skill has become, and its ten points of the craft rank stay. So Master Smith brings out Masterwork, once the rank is 3 and the metal is Rare. A rank of 3 takes 60 levels of crafts.
- **Two potions as one** (Grand Alchemist): any two known ones that are both drunk or both thrown, and don't give the same thing. It takes the ingredients of both, each works at three quarters, and it costs three quarters of both. One drink, one wait. What only prepares for something or ends it stays whole.
- **A bolt in a Spike Trap** (Trap Master): the first bolt on the bar, for one shard. It strikes at power 12 of its aspect with its effect, and the trap holds for 2 s as before. The shard comes back when the trap is taken up.
- **A dish that lends** (Gourmet): a cooked dish the player eats also lends them one Basic skill that works by itself, at its first level, for as long as the meal works. It is one they have begun to earn in this life, that this world knows, and that they don't have yet. They pick it on the dish. It learns nothing and counts for no deed of its own, no fusion and no form, and the next dish ends it. Never one that touches coin, items or experience.
- **Waits for the shared world:** treating another player, and a dish for a guest, who then has one of the cook's own skills.

**Connected: magic (11).** Spell Focus, Mana Recovery, Meditation, Quick Cast, Mana Well, Elemental Affinity, Glacial Prison, Chain Lightning, Wind Walker, Mana Barrier and Shadow Step, in `LiveCasting.cs`, with their numbers in `assumed.casting`. What only the ground knows (where it is dim, what is in plain sight) is in the client's `Casting.cs`.

- **A spell counts** toward Spell Focus and Elemental Affinity when it did something: it met a foe, healed a hurt body, or stood between the player and a foe in a fight. A cast into the air doesn't, and neither does a charge in an item.
- **Running out of motes** counts when a spell in a fight leaves less than the cheapest one costs, three times an in-game day, and again only once the Core was more than half full.
- **Resting** is for everybody: at a shrine, on a leyline, in one's own house or by the fire of one's camp. After 20 seconds it counts. A step, a press or a blow ends it, and it gives no safety. Motes come back twice as fast meanwhile, and so does health; a house and a camp's fire already speed up health, and there the better of the two counts. For Meditation (`calm_rests`) each place counts once an in-game day and four in all, and places within 100 m are one. For forms (`meditations`) every rest counts, up to 20 a day, and a shrine only the first time (`shrines_meditated`).
- **A chain** arrives 0.15 s after the first hit and can set off a reaction, but jumps no further. It reaches whom an area would reach. Carried by a technique it doesn't jump.
- **Mana Barrier** covers the player, companions and whoever is brought along. Two never add up: the stronger holds.
- **Shadow Step** never leads through a shut door, into another room, a boss's fight or deep water, nor out of plain sight.
- **Waits for the shared world:** resting, Shadow Step, the dash in the air, walking while a spell takes shape, and a barrier over other players. There Wind Walker dashes on the ground and Mana Barrier covers its caster.

**What creatures leave behind** (`inflicts` in `assumed.liveCreatures`). The share of a blow given up for it is in `costs`. Of an effect that harms, that share is dealt over time, and it only begins on somebody who doesn't have it yet. Sleep and fear are on the shared control timer, only come with spells, which show a sign first, and a guard keeps them off. The Winter Fae Knight's sword is half plain (`plainBlows`), so Frost Heart doesn't make it harmless.

**Learning.** A skill that works by itself gains 25 points for each in-game day of its own play in which it was of use (`passivePerDay`), beside 0.4 for each use. It was of use when:

| Skill | |
|---|---|
| Stone Skin, Pain Tolerance, Endurance, Iron Body | a foe of at least the player's level minus 5 hurt the body |
| Fire, Cold, Poison, Shock and Sleep Resistance, Clotting, Poison Immunity, Flame Ward, Frost Heart, Storm Body | a hit, an effect or a hazard of that kind came |
| Fear Resistance, Iron Will, Unshakable | a foe that spreads terror was faced, or an effect came that the skill shortens |
| Danger Sense | somebody lay in wait |
| Quick Draw, Steady Aim | the first arrow of a fight, an arrow after standing for a second |
| Dual Wield, Heavy Lifting, Iron Fist | a blow with two weapons, a heavy one, bare hands |
| Ambush, Executioner, Undead Bane | a blow out of hiding, on a foe below 25% health, on an undead |
| Undying Will | it kept the body alive, or a foe of at least the player's level minus 5 brought it below 25% health and it lived |
| Sprint | 60 seconds of sprinting in that day |
| Survival | a night from dusk to dawn outside, in a harsh land |
| Weak Point | a blow landed on the weak spot |
| Foresight | a foe's blow came at the player |
| Analyze | a fight with a creature |
| Mana Sense, Mind's Eye | somebody else let go a spell within 15 m |
| Keen Hearing | somebody lay in wait |
| Night Vision | a night from dusk to dawn without a light, outside towns and dungeons |
| Ranger | a blow under the open sky |
| Keen Eye | a hidden thing came in sight, or a trap |
| True Sight | the same, or a hidden creature |
| Scent Tracking | the tracks of a beast that went home after a chase or ran away, followed to their end |
| Appraisal | the tenth different thing read in an in-game day |
| Weather Sense | the weather changed on the way |
| Pathfinding | a place was found that it had shown |
| Foraging | food was found |
| Haggle, Merchant Prince | something was bought or mended for less |
| Persuasion, Silver Tongue | a request worked, or a foe was talked to in a fight |
| Deception | a lie worked |
| Intimidation, Dread Aura | a threat worked, or a foe of about the player's own level was frightened |
| Charm | somebody got a reason to like the player: a talk, a gift |
| First Aid, Healer | a wound was treated |
| Spell Focus, Mana Recovery, Quick Cast, Mana Well | a spell was paid for |
| Elemental Affinity | a spell cost less after one of another aspect, or a reaction was set off |
| Meditation | health or motes came back out of a fight |
| the crafts and gathering | a piece of work that still taught something: at most the fourth of its kind in that land |

What a use changes counts from the next moment on, so a dormant skill sleeps through one and then works.

**In a 12 hour life** one such step to mastery 10 takes up to 8.5 hours. Deathless, Fate Reader and Archive Mind need two in a row, so they take the grown skill at mastery 5 (`grown` in `data/growth.json`). Mind's Eye and True Sight grow from two senses, which learn once an in-game day at most, so both are needed at mastery 5 only: about 6 to 9 hours instead of 13 to 16. Every other fusion is as the catalog says.

**Nobody can earn these yet:** Disease Resistance and Plague Bearer (no illness), Leadership and Commander (no parties), Many Faces (no disguises), Spirit Bond (no spirit to befriend), Truth Seer and Archive Mind (they grow from skills that wait), Void Step, Abyssal Tide and Tempest Lord (void rifts, the deep sea and great storms can't be met).

**To measure a fight:** `--duels=wyvern --trained --skilled --good --gear=rare --longest=400` in the [game](client/game/README.md), with `--knows=` for the skills.

## Conditions of the forms

All 124 forms of the six playable races (Human, Elf, Dwarf, Beastfolk, Goblin, Slime) have their condition in `races.json`. 78 of them ask only for what the played game counts. The other 46 wait for a part of the game that isn't there yet, such as settlements, sieges or animal spirits, and the evolution page says that they can't be reached yet.

- **Oaths:** one counts as soon as it was kept for its days and, if it names a foe, that foe has fallen. The Still Master asks for the most days that one oath was kept.
- **`FormDeeds` in `LiveDeeds.cs`** is the list: `Counted` and `CountedSets` are what the fight counts for forms, and `Waiting` names what nothing counts yet, with the part it waits for. A test compares it with the data, so a form can't ask for a word that is on neither.
- **When you build a waiting part:** count the deed with one line, take its name off `Waiting`, add it to `assumed.slice.deeds` in `config.json`, and add what a player does for it to `ReachableDeedsTests`.
- **What the words mean** (how near a guard stands, what a threat to the forest is, and so on) is in `assumed.formDeeds`. All are first values.
- **Only foes in earnest count** for the kill counters added with them: at least the player's level minus 5. A person saved counts once a day, a foe called by a boss doesn't count, and a mirror counts nothing.
- **Animal spirits, resting, reflection and the race skills** bring their own counters later.
- **The simulator** still opens only the forms whose deeds it counted before (`FormDeeds.Simulated`), so its reports are the same byte for byte. Its bots don't do the new deeds.
- **Saves:** life formats 26 and 27 and play format 33 keep what the counting remembers. A form that a life has already is never taken away.

## Titles

`data/titles.json` holds all 23 titles and `Titles.cs` what they do. The values are first ones that nobody has played.

- **Every bonus is the 5% that a title may give** (`passiveBonusCap`), and only the title on show gives it. In the played game it counts for damage, for blows with a tag and a dragon's breath (`Move.Breath`), for materials and for standing. `Speed`, `WillGain`, `HintsFrom` and `OathMore` wait for the step that lets somebody earn those titles.
- **How they are earned there:** every fight asks `AfterFight` and `Fought`, and every change of standing asks `InStanding` and `Marks` (`LiveStanding.cs`). `LiveCombat.Titled` tells of each new one, also on a shared server. `For` is for other systems that see a `TitleDeed`.
- **Together:** a boss or a dragonkin counts for everybody who is paid for it, but Giant Slayer is for a foe beaten alone. When several fought, one Monster Hunter among them is enough for the better chance of a material.
- **Lives from before:** each kind of dragonkin that a life has slain counts as one kill, because it kept the kinds and not the number.
- **Marks of shame:** Oathbreaker stays for the life, also after a broken Peaceful Vow. Wanted ends with the last bounty. Neither can be hidden, inherited or counted for the soul, and `OnDisplay` names both if a life has both.
- **`WorldDeeds`:** a deed that counts kinds, lands or places asks for a number or all that this world has. Some worlds have fewer than the six kinds of beasts that Monster Hunter asks for. Bosses are left out of what a world has, but they count when beaten.
- **What waits:** seven titles name in `waits` the system they need. A test lists them.

## Soul quests and Soul skills

`SoulQuests.cs` counts the 17 quests that a soul works on over many lives, and `SoulSkills.cs` does what the 11 Soul skills say. The played game uses both, alone and on the shared server. The simulator uses none of it: its lives belong to no soul. The numbers are first values that nobody has played, in `data/soul.json`.

- **`SoulStory` is saved with the soul** (`SoulRecord.Story`, soul format 5). A soul from before keeps the skills of its Codex, and everything else begins at nothing, because nobody wrote down how long its lives were. It holds what was counted, what is done, and what the soul has and keeps. Its last four parts are about the life being lived.
- **Between two lives** `SoulInTheDrift` does it all, in this order: `SoulEngine.EndLife`, `SoulQuests.End`, what a death leaves (`AgainFrom`), the free echoes among the imprints, the draw, `LifeEngine.Create` and `SoulSkills.Begin`. What a quest gives already helps the birth that follows. An echo of a tier that is taken can't be chosen, bought or free.
- **Choosing a body** (Wanderer's Soul) makes the draw two steps: `Draw` returns null and there are `Bodies`, then `Draw` again with one of them. `SavedDraw` keeps both, so neither is rolled twice.
- **During a life:** `LifeState.Soul` and `LifeState.SoulSkills` are the soul that lives it. They aren't saved with the life, so whoever reads both back calls `BelongTo` before a fight is made. Titles, ranks, new skills, evolutions and the skills of races that a soul keeps ask there by themselves. Whatever gives a life a new skill has to call `Learned`. `Touch` and `Affinity` wait for world echoes, and `Recipes` for the page of fusions.
- **What is shown:** `SoulQuests.Page` has what a player may know. A quest that is still hidden is on no page, and the Drift and the menu lead to the page of the soul only once there is something on it.
- **A life counts after 3 in-game days of its own play**, for quests about lives and deaths. Fusions, forms, echoes and the Codex always count.
- **A new quest is data** as long as something in `SoulTally` counts it. What another system sees comes in through `SoulQuests.Note`, with an id that tells apart what must not count twice.
- **What waits:** four quests name in `waits` what they need, and a test lists them. Their counting works. The way back to the world of the last life (Wanderer's Soul) isn't built, because nobody has decided it.

## Oaths

`Oaths.cs` holds the 16 oaths: who can swear which, what breaks them, what they give and when they count as completed. The played game uses them through `LiveOaths.cs`, alone and on the shared server; the simulator doesn't. The numbers are first values that nobody has played, in `data/oaths.json`.

- **For whoever connects this:** `OathRecord` is saved with the life (format 19). `Does` before an act that a player chooses: it holds an act that would break an oath back once, with a warning. `Killed` and `Happened` for what can't be held back. `Pass` with the time, `DayEnds` each evening, `Fails` when an oath ends through no fault of the life.
- **What it gives:** multiply affinity by `Affinity` for each tag, never the experience, and the mastery of a technique by `Mastery`. `Needs` halves the deed of a skill, `Counts` and `Opened` lead to the skill that only an oath opens. Two oaths for one thing don't add up.
- **An oathbreaker**, also of the Peaceful Vow, can't swear again in this life, and `HoldDown` keeps the Dwarf Holds and the Temple of the Dawn at Hostile. Call it after every change of a standing.
- **At the end of a life:** `Complete` comes just before `SoulEngine.EndLife`, and what it returns goes into `EndedLife`. Unbroken Oath carries those boosts into the next life.
- **In play** (`LiveOaths.cs`): nine of the 16 can be sworn, Shield Oath only where others play. `HeldBack` stands before every act that a player chooses. The first time it warns, once for each oath in a life, and a second press only counts 1.5 s later. A weave warns when its cast begins and breaks the oath when it is finished. What can't be held back, such as a kill, a fight that is left, daylight or an ally in danger, runs through `Happened`, and `OathsInDanger` has the clocks.
- **Swearing:** `LiveCombat.Swear` in peace at a wayshrine, or `SwearAtBirth` before a life begins. At a shrine One Flame can only name the aspect of a spell the life knows.
- **What waits:** six oaths name in `waits` what the game can't tell yet, such as sleeping. A test lists them. The True Word is broken by any lie, believed or not, and by a promise that is given up or runs out; a kept promise counts toward Oathkeeper. Of the six oath skills (#482 to #487, `OathSkills.cs`) Empty Hand, Pure Weaver, Purity and Guardian's Vow work in play. Purity adds a quarter to a spell's power at most (`pureMost`), because one bolt alone got 1.4 times as strong in short fights without that.

## Awakening of birthrights

`GiftAwakening.cs` holds how a birthright awakens into its stronger form, and what that form does. The 21 birthrights of the played game use it, alone and on the shared server; `LiveGifts.cs` is where a fight, a move or a visit reaches it. The deeds and numbers are first values that nobody has played, in `data/birthrights.json` (`deed`, `awakenedValues`, `awakening`).

- **For whoever connects another one:** `GiftRecord` is saved with the life (format 19). `LiveCombat.PracticeGift` is for everything the birthright does, so each in-game day gives mastery. Won fights go to `FightWon` by themselves, everything else that a deed counts to `GiftDid`. A foe that gave up and was let go counts as beaten.
- **When it happens:** `dotnet run -c Release --project src/Soulbound.Sim -- --awakenings gifts.json --seeds 20 --bots 100` lets simulated lives bear every birthright at once and tells in which hour each awakens. The file comes from the test players: `dotnet run -c Release --project server/played-bots -- gifts --seeds 1-20 --hunts 12 --out gifts`, which also compares fights with a birthright awake and not. What it takes for granted stands in `Awakenings.cs`.
- **Different ones:** a deed names in `each` what has to be a different one, and in `of` what a world may have too little of. Then all that this world has is enough. A test goes through 400 worlds.
- **Another player** who was beaten counts once in a life, and so do the people of deeds with others.
- **The stronger forms** of the 21 birthrights that the game has are asked for one by one, such as `BreathsPerFight` or `Joins`. Before it awakens, each answers with what the birthright does already.
- **What waits:** eleven have only their deed in the data. Those with rules are in the next part.

## Birthrights that aren't in the game yet (rules only)

`GiftPowers.cs` holds what a birthright does that the played game doesn't have, in both forms. The numbers are in `data/birthrights.json` (`values`, `awakenedValues`), first values that nobody has played.

- **Built so far:** Steady Hands, Unbroken, Hundred Hands, Thick Blood, Iron Gut, Slow Hourglass and Loaded Dice. Of magic (`GiftMagic.cs`): Mote Sight, Thrifty Weave, Leyline Child, Backlash Ward, Spell Thief, Fault Line and Hollow Core. Of senses, luck and ways (`GiftSenses.cs`): Echo Hearing, Long Memory, Warning Chill, Appraiser's Eye, Treasure Nose, Second Chance and Crossroads. Of people and crafts (`GiftPeople.cs`): Threshold, Honeyed Words, Kindred Spirit, Familiar Face, Spirit Speaker, Commander's Voice, Steady Forge, Brewer's Instinct, Gentle Hands, Masterwork Spark, Mender and Living Workshop. That is all but the ten that wait.
- **For whoever connects this:** make one `GiftPowers` for a life, from its `GiftAwakening` and its `GeneralPowers`, and ask it in place of `GeneralPowers` where it has the same question (such as `CritChance`, `Staggered`, `Lasts`, `Flow`). Call `BeginFight`. Then set `playable`, so that the birthright is dealt.
- **`waits`** names what a birthright needs that doesn't exist. Eight have it, and the validator refuses to deal them.
- **Once a day** means an in-game day of the life's own play. `GiftRecord` keeps count.
- **In play** (`LiveGiftsMore.cs`, `LiveGiftsMagic.cs`): Steady Hands, Hundred Hands, Thick Blood, Iron Gut, Slow Hourglass, Loaded Dice, Mote Sight, Thrifty Weave, Leyline Child, Backlash Ward, Hollow Core and Spell Thief. Green Thumb and Hearthkeeper have their part in `LiveOrigins.cs`, and with Brewer's Instinct they are only for whoever plays alone so far (`aloneOnly`).
- **Fault Line** rolls its pair at birth (`RollsFault`). **Spell Thief** takes a creature's magic for a plain bolt, because creatures have no weaves.
- **Saved with the life:** the whole `GiftRecord`. Beside counts and days it holds the choice that Crossroads can take back (`GiftChoice`, with the quest as it was), the pieces of Living Workshop (`GiftPiece`, each with the item it belongs to), Treasure Nose's chests, the skill that Long Memory asked about, Fault Line's pairs and Spell Thief's spell.
- **Crossroads:** every choice in a quest goes through `GiftPowers.Decides`, so that it can be taken back. That undoes what the choice did to this life, not what the world saw, and a skill earned meanwhile stays.
- **Second Chance** is asked right after a failure, before the failure costs anything. The caller never asks twice for the same thing.
- **Familiar Face:** call `Welcomes` right after `Reputation.Begin`, and again at the moment it awakens.
- **Commander's Voice:** an order counts as a battle cry. Pass what the cry does, and the stronger of the two comes back.
- **Living Workshop:** tell it of each piece this life makes (`Made`), and call `Ages` whenever something leaves the bag. A name goes through the filter of the chat first.
- **Appraiser's Eye**, awakened, sees who made an item, but `Gear` doesn't remember its maker yet.
- **`nothingFor`** names the bodies that a birthright does nothing for, such as a spirit, which has no Core. The deal skips it for them. The same goes for a birthright kept by an echo: if it does nothing for the body drawn, `BeReborn` lets it go (`LetGo`), gives the Essence for the echo back and deals three.
- **Hollow Core** is dealt with 10 m: in paired fights in the game it is no stronger than striking between weaves. If it turns out too strong, turn the distance first (25 m in place of 10), then the share. In the practice fights it is worth 1.80 times its budget to somebody who reaches a fresh place every 4 seconds, and stays within 1.32 only at 8 seconds and more. In the practice fights Hundred Hands is worth 1.26 times the budget of its tier, where 1.32 is the most. Awakened, the one use that repeats techniques whole is worth 1.51.

## Settlements

`data/settlements.json` holds the values of the Settlements tab and `Settlements.cs` the rules: who may claim land, what makes a homestead a town, and what ends it. They are first values that nobody has played. In the played game, whoever plays alone can have a camp and a homestead with a house and a workshop (`LiveHomes.cs`, see "A camp and a home" in the [client's README](client/game/README.md)); the rest are rules only. The simulator uses none of it.

- **Days.** Every "now" counts days: real ones on a shared server, in-game ones for whoever plays alone. A world alone stands still while nobody plays, so nobody loses a home by taking a break.
- **Claiming.** `SettlementBook.CanClaim` answers with the reason for a no: no open ground, a zone that forbids it, too near a dungeon core, a leyline node or another claim, or a home elsewhere. A soul has one home.
- **Homesteads that join** become a hamlet around a shared well. Each keeps its own circle of 20 m, and the hamlet lasts as long as two of them are left.
- **Residents** stop counting after 7 days away or 3 days after a death, whichever ends first. At a final death the home goes to the household, else to the heir. A home that nobody inherits lapses after those 3 days. Taking it back in a new body waits, because nobody returns to the world they just lived in.
- **Who leads.** The heir follows a Steward who dies, else whom the council names, else whoever has lived there longest. More than half of the council overrules the Steward.
- **Upkeep** is paid for up to 7 days ahead. Unpaid, every building rests; after 3 days (7 alone) the claim lapses and the place is a ruin that anyone can claim. Playing alone, a homestead costs 5 coin and 1 oak a day, half of what it costs on a shared server.
- **Buildings** (`Buildings.cs`). A site is marked out, materials are brought in as many trips as it takes, and up to five people raise 5 units a minute each. What is done stays done. A home has one house, one workshop, two farm plots, a garden, a hive and a pen, all within 20 m of its plot.
- **What they give** never makes anybody stronger in a fight: a chest, safe ground and faster rest in a house, better odds in safe work for one craft in a workshop, plants, herbs and honey, a stall that sells to other players while its owner is away, and small things from the settlement's own buildings, which never count twice. All of it rests while the upkeep isn't paid. Only taking things out of a chest always works.
- **Farm plots** give 3 plants for 1 after two in-game days. That is 12 coin an hour at the very most, less than a tenth of what Stage 1 earns in run 40, and a test holds it there.
- **An empty home** keeps its house and its beds, but not its chest. Whoever settles there next gets them.
- **Fieldstone** is picked up at rocks and the claim stone made of it at a workbench. It gives no experience, no find and no counted deed, so mining is worth what it was. Nobody can find honey yet, and no merchant buys Fieldstone.
- **Not built yet:** building piece by piece and its quality, sieges, how a faction recognizes a city, and in the played game everything but the camp, the claim, the house and its upkeep.

## The calendar and the rifts (rules only)

`Calendar.cs` and `Rifts.cs` in `src/Soulbound.Rules` hold the moon, the seasons, the weather of each land, the great events and the rifts of a world. The numbers are in `data/calendar.json` (spec: Numbers tab, World values). Nothing in the played game or the simulator uses them yet.

- `new WorldCalendar(content.Calendar, content.Config.Assumed.LiveWorld, new WorldFacts(seed, lands, anomaly))` answers for any moment of the world's age in seconds, like `WorldClock`. `Moon`, `Season`, `Sky(age, place)`, `Now` (what is going on) and `Ahead` (what the calendar shows). Everything follows from the seed, so a server doesn't send any of it.
- A world begins on a day of the year that its seed draws (`FirstDay`), so lives see different seasons.
- `new RiftSchedule(content.Calendar, calendar, log)` says which rifts are announced or open, in which land, and where on the map as a share from 0 to 1. The `RiftLog` is the only thing that has to be saved: who closed a rift, and each defeat of the Riftborn. `Opened` is the world's record.
- Each kind of thing has its own stream in `SeedDraw`. Changing a stream's name, or a gap in `calendar.json`, moves everything that comes later in every world.
- **Test values, not yet played:** an eclipse lasts 5 real minutes around noon; how far a season shifts the odds of the weather; which lands a blizzard or an earthquake fits; an aurora fills one night every 8 to 16 in-game days, never a full one.
- **Storms count by the stretch.** A deed that asks for ten storms counts 7-minute stretches (`Stretch`), so a long storm is worth more than one.

## The skill check

After every action a life gets the skills it has just earned. `LifeEngine.CheckUnlocks` looks only at skills whose rule reads something that changed since the last check: an affinity, a deed counter, a set of different things met, an owned skill, the top affinities, or spares and kills for pacifism. `UnlockIndex` maps each of those to the skills that read it, and `Tally` and `Tracked` note what changed, so code that changes a life has nothing extra to call.

- The result is the same as scanning every skill, in catalog order. A skill granted early in a check can unlock a later one in the same check, and an earlier one in the next.
- `FullUnlockScan` in the tests is the old scan. The two are compared at every check of whole bot runs on 20 seeds, with today's skills, with 1,000 copied skills and with random rules of every kind.
- **Adding a kind of rule condition:** add it to `LifeEngine.Holds`, to `UnlockIndex.InputsOf` and to the random rules in `UnlockIndexTests`.
- Skills can be added while lives are running. Changing the rule of an existing skill needs a new `ContentSet`.

How long stat changes take is in [server/stats-test](server/stats-test/README.md).

## Godot stress test

[client/stress-test](client/stress-test/README.md) draws an 80-player, 48-squad battle to decide whether Godot stays as the client engine. It isn't part of `Soulbound.sln`, so `dotnet test` here doesn't build it.

## Changing-world test

`client/world-changes` is the shared library for the second engine test, where players change the settlement, the ground and their own stats. The Godot test and the [custom engine](engine/README.md) both use it. See [its README](client/world-changes/README.md). Godot's side is described in [client/stress-test](client/stress-test/README.md#the-changing-world-test).

## Known limits (read the report with these in mind)

- **Most evolution forms stay locked in the simulator:** they need armies, factions, oaths, apprentices or Mythic foes. So no bot reaches Stage 6 or the apex, and the "apex in ~70 h" target cannot be judged yet. Stage 6 also needs a solo Champion kill, which the time-to-kill targets make a party fight.
- **Mycelium now evolves** once bots steer toward their race's branches. Batch result (20 seeds, 1,000 bots): 62.9% of Mycelium lives reach Stage 2 and 6.4% reach Stage 4 (`reports/batch-run8.md`). Environmental hazards (Numbers tab) fire during any outdoor action, so every personality can die; none strike in Sanctuary regions.
- **Static Palm** can now be earned (lightning creatures live in the Stormspire region cluster). An earlier single seed-42 run saw it earned by a few percent of lives and Ember Touch, Frost Grip, Shadow Meld and Light Flare almost never after the map grew; neither was re-tested in the batch, so treat both as single-seed observations.
- Skills per life are judged against a 21-skill catalog, not the spec's 200+.
- No parties, factions or settlements (phases 3 and 4). Economy and PvP exist only with `--phase 2`. Birthrights, titles and oaths are not modelled.
- Soul-quest and affinity-memory effects are simple (a banked starting affinity that decays at the normal half-life).

## Calibration log

The first run killed every bot in about four play hours, and later runs stalled at Stage 3, so a few `assumed` constants were adjusted once each. They are listed with before/after values in `assumed._calibrationLog` in `config.json`. Nothing was tuned to make a row pass beyond that: enemy XP was set once from the Stage 2 target (3–4 h), and enemy HP only so that time-to-kill meets the Numbers tab. Every remaining miss is in the report.

## Results come from batches, not single runs

Per the spec ("Sample size and comparisons"), every result is a batch of 20 seeds at 1,000 bots, reported as the median across seeds with its 90% range (5th to 95th percentile). A change is tested by running the same 20 seeds before and after it and taking the difference seed by seed; it counts only if the 90% range of that difference does not cross zero, otherwise the verdict is "no clear effect". A race or personality row with fewer than 100 lives across the batch is marked "too few lives". Seed 42 is for debugging and determinism tests only.

```
python3 tools/batch.py run --dll <Soulbound.Sim.dll> --data <data dir> --out <dir>       # seeds 1-20, 1,000 bots
python3 tools/batch.py report --dir <dir> --label "run 8" --out reports/batch-run8
python3 tools/batch.py compare --old <dir> --new <dir> --old-label "run 7" --new-label "run 8" --out reports/batch-compare
```

To compare races, start the same bots once as each race and stop each after its first life or 25 play hours, then:

```
python3 tools/batch.py run --dll <Soulbound.Sim.dll> --data <data dir> --out <dir>/<race> --first-race <race> --first-life-hours 25
python3 tools/batch.py parity --race human=<dir>/human --race elf=<dir>/elf ... --out reports/race-parity-12h
python3 tools/batch.py first --race human=<dir>/human --race wolf=<dir>/wolf ... --out reports/first-lives
```

Reports: `reports/world-run43.md` and `reports/world-compare-run43-crafts.md` (crafts learn once a day), `reports/world-run42.md` and `reports/world-compare-run42-bounties.md` (the bounty boards), `reports/world-run41.md` and `reports/world-compare-run41-fight-on.md` (beasts fight to the end, some thinking foes fight on), `reports/world-run40.md` and `reports/world-compare-run40-drive.md` (Drive by race), `reports/world-run39.md` and `reports/world-compare-run39-mastery-region.md` (mastery counts the region), `reports/world-run37.md` and `reports/world-compare-run37-anchor.md` (a spirit comes back at its Anchor), `reports/world-run36.md` and `reports/world-compare-run36-spirits.md` (spirits pay for their spells), `reports/world-compare-run35-return20.md`, `-return20-halfcoin.md` and `-return5-halfcoin.md` (paired against run 34: how soon strong creatures return, and half the creature coin), `-companions.md` and `-hazards.md` (what companions, and then hazards by region, add), `reports/world-run35.md` (all of it together), `reports/world-run34.md` (quests, gear, small deeds and lessons, before the coin change), `reports/world-run32.md` (gear, loot and crafting), `reports/world-compare-run32-gear.md` (paired: with and without gear), `reports/world-run33.md` and `reports/world-run33-quests.md` (the written quests, without gear), `reports/world-compare-run31-meat.md` and `reports/world-compare-run31-repair.md` (paired, one switch each, on the code before critical hits by chance), `reports/world-run31.md` (foes who give up, karma from deeds; without gear), `reports/world-run30.md` (critical hits by chance, without gear), `reports/world-compare-run29-run30.md` (paired: no clear effect), `reports/world-run29.md` (25% health after a revival), `reports/world-compare-run28-run29.md` (paired: no clear effect), `reports/batch-run28.md` and `reports/world-run28.md` (the code before run 29), `reports/batch-run23.md` to `reports/batch-run27.md` and `reports/first-lives-*.md` (the 22 races, group by group), `reports/batch-compare-run22-run28.md` and `reports/world-compare-run22-run28.md` (all of them together, paired), `reports/batch-run22.md` and `reports/world-run22.md` (the code before run 23), `reports/batch-compare-run21-run22.md` and `reports/world-compare-run21-run22.md` (paired), `reports/batch-run21.md` and `reports/world-run21.md` (the code before run 22), `reports/batch-compare-run20-run21.md` and `reports/world-compare-run20-run21.md` (paired), `reports/run21-trial-hunt-for-defense.md` (a bot trial, not kept), `reports/batch-run20.md` and `reports/world-run20.md` (the code before run 21), `reports/batch-compare-run19-run20.md` and `reports/world-compare-run19-run20.md` (paired), `reports/batch-run19.md` and `reports/world-run19.md` (the code before run 20), `reports/batch-compare-run18-run19.md` and `reports/world-compare-run18-run19.md` (paired), `reports/batch-run18.md` and `reports/world-run18.md` (the code before run 19), `reports/batch-compare-run17-run18.md` and `reports/world-compare-run17-run18.md` (paired), `reports/batch-run17.md` (the code before run 18), `reports/rules-one-at-a-time.md`, `reports/life-length-trials.md`, `reports/peaceful-pace-trials.md` and `reports/hazard-death-trials.md` (rule tests), `reports/batch-run10.md` (before PR 22), `reports/batch-compare-run8-run10.md` (paired), `reports/batch-run10-branches.md` (each run 10 change on its own), `reports/batch-run8.md` (the code before PR 18), `reports/batch-run7.md` (the code before PR 17), `reports/batch-compare-run7-run8.md` (paired), `reports/playstyle-audit.md`. `reports/phase1-baseline.md` is one seed-42 run kept for debugging.

### Run 43, crafts learn once a day (20 seeds, 1,000 bots; medians with 90% ranges)

A rule with first values, nothing tuned. A craft or gathering skill gains 25 points for each in-game day with work that still teaches something (`spec.mastery.passivePerDay`, `assumed.people.workTeaches`), beside what each piece of work gives. A smith at mastery 10 becomes a Master Smith. Paired on the same seeds against the same build without the rule, `--set work-teaches=0` (`reports/world-compare-run43-crafts.md`, all of it in `reports/world-run43.md`). It ran before raids, homes and the bounty boards joined, so later runs start from run 42.

| Measure | Without the rule | With it | Difference |
|---|---|---|---|
| Crafters: became a Master Smith in this life | 0.0% [0.0 to 0.1] | 62.3% [59.9 to 63.2] | +62.3 points [+59.9 to +63.2] |
| Crafters: made a Masterwork sword | 0.0% [0.0 to 0.0] | 2.4% [1.9 to 2.7] | +2.4 points [+1.9 to +2.7] |
| All lives: ever wore a Masterwork piece | 0.8% [0.7 to 0.9] | 1.1% [1.0 to 1.2] | +0.3 points [+0.2 to +0.4] |
| Coin per hour, Stage 1, the design's mix of playstyles | 135 [134 to 136] | 134 [134 to 136] | no clear effect |
| Coin per hour, crafters | 217 [215 to 219] | 217 [215 to 219] | no clear effect |

- **Without the rule nobody would ever be a Master Smith:** use alone teaches a craft too little in one life.
- **It comes late:** after 15.4 hours [15.4 to 15.5] of a median life of 17.3. Masterwork needs Rare metal and craft rank 3 on top, so few get to make one, and hardly any before life level 25 (0.1% of crafters).
- **No clear effect** on coin in any stage, life length or deaths.
- **What it leaves out:** the simulator has no Grand Alchemist, Gourmet, Trap Master, First Aid or Healer.

### Run 42, the bounty boards (20 seeds, 1,000 bots; medians with 90% ranges)

New income, first values: three Elites or Champions a week in each land and its boss, 50, 175 and 300 coin, a quarter more for whoever is Trusted by the Slayers' Lodge. Paired against the same version without it (`--off bounties`) on the same seeds (`reports/world-compare-run42-bounties.md`, all of it in `reports/world-run42.md`, the baseline for later runs). The change is the ratio of each seed's two runs:

| Coin per hour | Without | With | Change |
|---|---|---|---|
| Stage 1, the design's mix of playstyles | 135 | 148 | +10% [+8 to +12] |
| Stage 2, the same | 187 | 219 | +17% [+16 to +18] |
| Stage 3, the same | 199 | 241 | +21% [+20 to +23] |
| Stage 4, the same | 201 | 247 | +23% [+18 to +28] |
| Stage 5, the same | 282 | 350 | +24% [+8 to +34] |
| Fighters | 267 | 318 | +19% [+18 to +20] |
| Explorers | 109 | 141 | +28% [+27 to +31] |
| Crafters | 217 | 229 | +5% [+4 to +6] |
| Peaceful players | 99 | 98 | no clear effect |
| Casual players | 112 | 130 | +17% [+13 to +21] |
| Griefers | 148 | 200 | +36% [+30 to +40] |

- **It is a ceiling for whoever hunts as before.** The simulator has no map, so every Elite and Champion a bot beats counts as a target until the land has paid for three that week. In the game the board names three out of the twelve nearest, and most of what a player beats isn't on it. Not measured: a player who goes from board to board for the coin.
- **The limit was a quarter more.** The design's mix stays under it in every stage. Explorers and Griefers alone go over it, if they reach that ceiling.
- **Farther from the design's line:** 26% off on average, 17% without. Stages 1 to 3 already earned enough or more; Stage 4 now meets its line.
- **No clear effect** on anything but coin: deaths, life length, stages and levels stay as they were.

### Run 41, beasts fight to the end (20 seeds, 1,000 bots; medians with 90% ranges)

A rule of Dyllan's, with first values, nothing tuned. Beasts no longer flee below 20% health, and a thinking foe fights on in 3 of 10 cases (`spec.sparing.fightsOnChance`). Paired against the version before it on the same seeds (`reports/world-compare-run41-fight-on.md`, all of it in `reports/world-run41.md`):

| Measure | Before | Now | Difference |
|---|---|---|---|
| Killed by a creature, per 100 h | 0.12 [0.10 to 0.12] | 0.31 [0.29 to 0.32] | +0.20 [+0.18 to +0.22] |
| Humanoid races: lives ended by a creature | 1.2% [1.0 to 1.4] | 3.6% [3.4 to 4.0] | +2.5 points [+2.1 to +2.8] |
| Beast races: lives ended by a creature | 0.2% [0.1 to 0.6] | 1.7% [1.0 to 2.3] | +1.4 points [+0.9 to +2.0] |
| Lives that end in a death | 8.5% [8.0 to 8.9] | 11.5% [11.2 to 11.7] | +3.1 points [+2.7 to +3.6] |
| Median life, hours | 17.5 [17.4 to 17.6] | 17.3 [17.2 to 17.4] | -0.2 [-0.3 to -0.1] |
| Mercy pull after ten lives, the middle soul | 0.70 [0.70 to 0.70] | 0.66 [0.66 to 0.67] | -0.03 [-0.04 to -0.03] |
| Deaths by a Griefer | 31.5% [28.6 to 33.3] | 22.9% [21.1 to 25.1] | -8.4 points [-11.2 to -6.1] |
| Coin per hour, Stage 1, the design's mix of playstyles | 132 [129 to 132] | 135 [133 to 136] | +4 [+2 to +5] |

- **Creatures kill more often, and still seldom:** about once in 320 hours of play. Fights last longer when the last fifth of the health has to be beaten too.
- **Griefers kill as often as before** (0.15 per 100 h). Their share is under the target of 25% only because other deaths grew.
- **No clear effect** on peaceful lives in any row, on spirit races together (creature deaths) and on Dragonkin (creature deaths).
- **What it understates:** a bot that wants to spare a beast still does so by its own choice of act, not in a fight. So the forms that ask for many spares are slower in the played game than here.

### Run 40, Drive by race (20 seeds, 1,000 bots; medians with 90% ranges)

A rule of the spec that the simulator lacked, nothing tuned. Will builds 25% faster for Beast races and 25% slower for Dragonkin. Paired against the same version without it (`--set drive=0`) on the same seeds (`reports/world-compare-run40-drive.md`, all of it in `reports/world-run40.md`, the baseline for later runs):

| Measure | Before | Now | Difference |
|---|---|---|---|
| Beast races: lives ended by a creature | 0.6% [0.4 to 1.0] | 0.2% [0.1 to 0.6] | -0.4 points [-0.8 to -0.1] |
| Beast races: killed by a creature, per 100 h | 0.04 [0.02 to 0.06] | 0.01 [0.00 to 0.03] | -0.02 [-0.04 to -0.01] |
| Dragonkin races: lives ended by a creature | 0.1% [0.0 to 0.3] | 0.3% [0.1 to 0.5] | no clear effect |

- **Weak evidence:** it is one thing measured in two ways, out of more than 300 rows, and few such lives end by a creature at all. It points the way the rule should.
- **No clear effect** on all other measures: life length, stages, levels gained per hour, coin and Griefers (31.5% of deaths, so the target of 25% is still missed).

### Run 39, mastery counts the region (20 seeds, 1,000 bots; medians with 90% ranges)

A gap closed, no value tuned. Mastery slows down for a skill that is used on the same kind of creature again and again, and the Numbers tab says "in the same region". The code left the region out, so a kind that was worn out in one land stayed worn out in all of them. Now practice in another region is new again. Paired against the same version without it (`--set mastery-region=0`) on the same seeds (`reports/world-compare-run39-mastery-region.md`, all of it in `reports/world-run39.md`):

| Measure | Before | Now | Difference |
|---|---|---|---|
| Lives with a skill at mastery 7 | 15.2% [14.7 to 15.6] | 32.3% [32.0 to 32.8] | +17.1 points [+16.4 to +17.7] |
| Hours until the first one, in those lives | 11.7 [11.4 to 11.8] | 10.6 [10.4 to 10.6] | -1.1 [-1.3 to -1.0] |
| Lives with a skill at mastery 10 | 0.9% [0.8 to 1.0] | 6.9% [6.6 to 7.2] | +6.0 points [+5.7 to +6.4] |
| Hours until the first one, in those lives | 15.1 [14.1 to 15.4] | 15.4 [15.1 to 15.6] | no clear effect |
| Lives in which a skill grew into an Advanced one | 0.1% [0.0 to 0.1] | 0.3% [0.2 to 0.4] | +0.2 points [+0.1 to +0.3] |

- **Mastery 10 still takes most of a life:** 15.4 hours, and half of all lives are over after 17.5. More lives get there, not sooner. The hours are those of the lives that made it, so they say little about the others.
- **No clear effect** on all other measures: life length, stages reached, skills learned in a life (5.4), deaths, Griefers (31.2% of deaths) and coin.
- Skills hardly ever grow here, because the simulator's bots know few skills that can, and those also need magic rank 2.
- The played game, a player at one spell (Ember Touch) with creatures of three lands: with 30 kinds mastery 10 after 86 fights and 644 casts, with 20 kinds after 356 fights and 1,554 casts, with 12 kinds it stops at mastery 8 (3,000 fights). Before, 20 kinds stopped at 8 as well.

### Run 37, a spirit comes back at its Anchor (20 seeds, 1,000 bots; medians with 90% ranges)

A rule of the spec that the simulator lacked, nothing tuned. A spirit without Resonance disperses and is back at its Anchor with half its Resonance. Each time costs the Anchor half its health, and three days without make it whole. Paired against run 36 on the same seeds (`reports/world-compare-run37-anchor.md`, all of it in `reports/world-run37.md`, the baseline for later runs):

| Race | Loses all Resonance, per 100 h | Comes back, of those times | Killed by a creature per 100 h, before | now | Reached Stage 2, before | now |
|---|---|---|---|---|---|---|
| Wisp | 2.23 | 93% | 1.32 | 0.13 | 87.0% | 93.2% |
| Dryad | 1.97 | 94% | 1.00 | 0.09 | 93.6% | 98.2% |
| Elemental | 2.88 | 89% | 1.32 | 0.25 | 70.6% | 81.2% |
| Fae | 2.42 | 94% | 1.42 | 0.13 | 91.8% | 97.9% |
| Mycelium | 3.36 | 82% | 1.87 | 0.55 | 71.0% | 79.8% |
| All five | 2.52 [2.40 to 2.63] | 90% | 1.37 | 0.22 (-1.26 to -1.10) | 83.1% | 90.1% (+5.9 to +9.1 points) |

- **How spirit lives end:** 4.3% [3.7 to 4.9] in a death, 27.3% before. By a creature 3.7%, by a hazard 0.3%, by a player 0.2%; before 19.8%, 4.9% and 2.2%. All others pass into the Drift or last until the turning ends. The Mycelium dies most often (10.3%), the Dryad least (1.8%). Of Humanoid lives 8.7% end in a death, so spirits are now the safer lives.
- All differences in the table are real. Spirit lives last 17.6 hours, 15.8 before. They gain 1.82 levels per hour, 1.91 before. The four Humanoid races: 0.06 killed by a creature per 100 hours, 95% reach Stage 2, 1.98 levels per hour.
- **Griefers: 32.0% of deaths, 24.1% before (+5.6 to +9.9 points), target under 25%, missed.** They don't kill more: 0.16 times per 100 hours, 0.17 before, and they end 2.7% of lives, 2.9% before. All other deaths became rarer, 8.4% of lives end in one, 12.3% before, so the same kills are a larger share.
- Hazards end 2.6% of lives, 3.4% before. A spirit rarely dies of one now.
- **No clear effect** on coin per hour with the design's mix in Stages 2 to 5. Stage 1: 131, 129 before.
- ASSUMED: the Anchor stands where the life began, the bot never moves it, and nobody finds it, so spirits do a little too well here. What a spirit carries stays with it. No ally revives it. One that comes back was no kill: no loot, no cruelty and no bounty for whoever struck it down.

### Run 36, spirits pay for their spells (20 seeds, 1,000 bots; medians with 90% ranges)

A fault mended, no value tuned. The simulator let spirits cast for free, while the design gives them Resonance in place of Core. Now a spell costs a spirit as much Resonance as it costs anyone else motes, and never the last of it. Paired against run 35 on the same seeds (`reports/world-compare-run36-spirits.md`):

| Race | Reached Stage 2, before | now | Killed by a creature per 100 h, before | now | Verdict |
|---|---|---|---|---|---|
| Wisp | 86.4% | 87.0% | 1.21 | 1.32 | no clear effect |
| Dryad | 93.8% | 93.6% | 1.02 | 1.00 | no clear effect |
| Elemental | 71.6% | 70.6% | 1.15 | 1.32 | no clear effect |
| Fae | 92.2% | 91.8% | 1.29 | 1.42 | no clear effect |
| Mycelium | 71.3% | 71.0% | 1.85 | 1.87 | no clear effect |
| All five | 83.1% | 83.1% | 1.28 | 1.37 (+0.02 to +0.20) | creatures kill them slightly more often |

- **No clear effect** on life length, levels per hour, deaths by players, or any row about the whole world, such as Griefers and coin.
- The one difference is small, and among this many rows a few show one by chance. It does point the way a cost should.
- Creatures kill spirits far more often than the four Humanoid races (0.06 per 100 hours), before and after. In the simulator a spirit without Resonance is dead. By the rules it would come back at its Anchor, which the simulator doesn't have yet, so this number is too high.
- ASSUMED: a bot spirit doesn't cast itself down to the health at which it would run, and it counts the cost when it judges a fight beforehand.

### Run 35, what creatures carry and how soon strong ones return (20 seeds, 1,000 bots; medians)

Run 34 paid too much. The review thread approved return times for the seeded world (Lesser and Common groups 10 minutes, elites 20, champions 40) and fixed a rule before the runs: if the return times alone bring every stage from 1 to 5 within 25% of the design's line, coin stays; if not, the version closer to the line on average wins, as long as no stage falls under 75% of it.

Coin per hour with the design's mix of playstyles, and how far that is from the line. Paired against run 34 on the same seeds:

| Stage | The design's line | Run 34 | (a) Elites back after 20 minutes, champions after 40 | (b) The same, and half the creature coin | Strong creatures back after 5 minutes, and half the coin |
|---|---|---|---|---|---|
| 1 | 100 | 184 | 170 (+70%) | 129 (+29%) | 132 (+32%) |
| 2 | 150 | 263 | 227 (+51%) | 182 (+22%) | 191 (+27%) |
| 3 | 200 | 304 | 248 (+24%) | 196 (-2%) | 208 (+4%) |
| 4 | 250 | 302 | 251 (0%) | 198 (-21%) | 208 (-17%) |
| 5 | 300 | 493 | 369 (+23%) | 287 (-4%) | 303 (+1%) |
| Average distance | | 59% | 34% | 15% | 16% |

- **(b) wins by the rule, so creature coin is halved:** 1, 2.5, 10, 40 and 250. Quest pay, materials and gear drops stay. The last column was run for information only.
- All players by hours played, Stages 1 to 5: 211, 316, 373, 236, 674 in run 34; 192, 264, 293, 212, 476 in (a); 141, 204, 223, 173, 350 in (b).
- Fighters earn 2.7 times what peaceful players do, 4.8 times before. Peaceful players lose nothing.
- Fewer lives ever wear a Masterwork piece: 0.4%, 0.9% before, because elites are met less often. Fine pieces: 24.4%, 26.0% before.
- No clear effect on the Griefers' share of deaths, or on how many reach Stage 2.
- Half coins exist only in this table. In the played game 2.5 coin is paid as 2 or 3, by luck.

**Beside a companion** (same coin and return times, companions off and on; `reports/world-compare-run35-companions.md`):

- 46% of lives have one at some time, and 15% of all hours are played beside one: fighters 70% of lives, peaceful players 58%, crafters none. For every ten tamed, about six fall in a fight at some time.
- **No clear effect** on the Griefers' share of deaths (24.3% and 24.2%), on any cause of death, on life length, on reaching Stage 2, or on coin per hour of any stage from 1 to 5.
- More lives ever wear a Masterwork piece: 0.8%, 0.4% without (+0.2 to +0.6 points). A pair of hands more beats an elite more often.
- 13 of 217 rows show a real difference, most of them under 1 coin an hour. With a 90% range about that many show one by chance, so nothing should be read into the small ones.

**Hazards by region** (the land decides whether it is cold, heat, a storm and so on, and so which skill makes it milder; `reports/world-compare-run35-hazards.md`):

- A skill makes 17% of all hazards milder. Hazards end 3.5% of lives, 3.7% before (-0.4 to -0.0 points), and kill 0.21 times per 100 hours, 0.22 before.
- **No clear effect** on anything else: Griefers, life length, stages or coin.

**All of run 35 together** is in `reports/world-run35.md`, the baseline for later runs: Griefers 23.9% of deaths, coin per hour with the design's mix 130, 182, 197, 198 and 285 for Stages 1 to 5.

### Run 34, the baseline before regions (quests, gear, small deeds and lessons; 20 seeds, 1,000 bots; medians with 90% ranges)

The first run with everything of build steps 1 to 4 that the simulator can use. No value changed. Reports: `reports/world-run34.md`, `reports/world-compare-run34-people.md` (what small deeds and lessons add), `reports/world-compare-run34-stalk.md` (no Griefer goes looking for victims), `reports/world-compare-run34-halfcoin.md`, `-return5.md` and `-return15.md` (trials of lower income).

- **Small deeds and lessons** change nothing but purses: lessons take 10.7% of all coin made, and players hold about 330 coin less (1,586 on day 90).
- **Coin per hour:** peaceful 99 [98 to 101], casual 128, explorers 139, crafters 222, fighters 474. The design asks for 100 to 400, depending on the stage.

**Deaths by a Griefer: 22.8% [21.5 to 25.4], target under 15%.**

- The share rose because everything else kills less. Per 100 hours of play a Griefer killed 0.15 people in run 22 and 0.17 [0.16 to 0.20] now; all other causes fell from 1.40 to 0.59.
- A Griefer ends 2.9% [2.7 to 3.4] of all lives. 94% of their attacks fail to kill. Per 100 hours of play one kills a peaceful player 0.01 [0.01 to 0.04] times and a fighter 0.23 [0.22 to 0.27] times.
- 86% of their kills start with a Griefer who goes looking for a victim. How often they do is our assumption (`stalkChance`). Without it the share is 7.6% [6.1 to 8.1], so the result says more about that assumption than about the rules.
- Half of the victims were hunting creatures, and the middle victim who died had 60% health left when attacked.
- The bounty starts at three kills in one life, and only 1.5% of Griefer lives get there.

**Coin per hour by stage, target 100 to 400:**

| Stage | The design's line | All players, by hours played | The design's mix of playstyles |
|---|---|---|---|
| 1 | 100 | 211 [207 to 213] | 184 [181 to 186] |
| 2 | 150 | 316 [314 to 319] | 263 [262 to 265] |
| 3 | 200 | 373 [366 to 382] | 304 [301 to 307] |
| 4 | 250 | 236 [220 to 245] | 302 [291 to 310] |
| 5 | 300 | 674 [633 to 707] | 493 [462 to 563] |

- Stage 5 looks worst because fighters play 71% of its hours. The last column removes that.
- At Stage 5, elite creatures give 276 coin an hour, materials and crystals 106, common creatures 88, quests 53, found gear 49 and lesser creatures 40.
- Two numbers of the design pull against each other: 20 coin for an elite and 30 to 45 seconds for that fight make more than 1,000 coin per hour of pure hunting. How soon the next foe comes is an assumption, because the design has no rule for how fast wild creatures return.
- Hardly anything takes coin yet except death (83%) and lessons.

**Trials of lower income**, each against run 34 on the same seeds, coin per hour with the design's mix of playstyles. None is part of the game.

| Stage | The design's line | Run 34 | Creature coin, material and gear drops halved | Strong creatures (elite and above) back after 5 minutes | After 15 minutes |
|---|---|---|---|---|---|
| 1 | 100 | 184 | 125 [124 to 126] | 176 [174 to 177] | 171 [169 to 173] |
| 2 | 150 | 263 | 185 [184 to 186] | 241 [239 to 241] | 230 [228 to 230] |
| 3 | 200 | 304 | 203 [201 to 204] | 268 [265 to 272] | 252 [250 to 255] |
| 4 | 250 | 302 | 203 [196 to 209] | 266 [258 to 276] | 252 [246 to 258] |
| 5 | 300 | 493 | 295 [284 to 312] | 407 [385 to 444] | 378 [362 to 405] |

- Every one of these falls is real. By hours played, Stage 5 goes from 674 to 373, 539 and 485.
- None of the three changes how soon or how often anyone reaches Stage 2, or the Griefers' share.
- "Strong" means elite and above. The played game already brings them back after 5 minutes. Going from 5 to 15 minutes takes little more, because bots hunt common creatures instead.
- Fighters earn 4.8 times what peaceful players do in run 34, and 2.7, 4.1 and 3.9 times in the trials. Peaceful players and crafters lose almost nothing in any of them.

### Run 32 (gear, loot and crafting; 20 seeds, 1,000 bots; medians with 90% ranges)

Both sides are the same code, with foes who give up, with and without `--off gear`. An earlier batch on 4a2916a, before critical hits by chance and before foes gave up, showed the same picture. The parts for meat and repairs come from that one.

- **Income rises.** Fighters 364 to 462 coin an hour (+99 [+95 to +102]), crafters 152 to 195 (+43), explorers 106 to 127 (+21), peaceful players 74 to 78 (+5). By stage: 167 to 197, 239 to 300, 278 to 367, 208 to 247 and 576 to 733. The spec asks for 100 to 400, so stage 5 misses it further.
- **Fighters earn 5.9 times what peaceful players do**, 4.9 times before.
- **Deaths by a Griefer:** 24.3% [21.4 to 26.2] of deaths, no clear effect of gear (23.1% without). The target is 15%; it has been missed since foes give up, because others die less.
- **Reaching Stage 2:** Clay Golem 11.6% to 14.0% (+3.0 points [+0.9 to +5.1]), Living Armor 2.7% and Goblin 98.5%, no clear effect. Fewer Griefers get there, -2.2 points [-5.3 to -0.7], and slightly fewer fighters, -1.1 points [-1.9 to -0.1].
- **Meat** gives fighters +16 coin an hour [+8 to +19]. **Repairing found gear before selling** gives them +13 [+10 to +18].
- **Better gear:** 25.7% of lives wear a Fine piece at some point (after 8.3 h), 0.9% a Masterwork one (after 6.5 h), none a Legendary one.

### Trial: the written quests (run 33, without gear; 20 seeds, 1,000 bots; medians with 90% ranges)

Both sides are the same code, from before gear, loot and crafting were in the simulator, so the coin here is lower than in run 32. Until then the bots' quest income was one flat amount, which `--off people` still gives. Now they do the quests and small jobs of `data/quests.json` instead: one quest per 60 minutes of play and one job per 15 at most (assumed), and every town offers Dawnwick's list at its own danger. Raids and quests that ask for material are left out. Reports: `reports/world-run33.md`, `reports/world-run33-quests.md`, `reports/world-compare-quests.md`.

| | Flat quest income | Quests as written | Difference |
|---|---|---|---|
| Coin per hour, peaceful | 73 [71 to 74] | 93 [92 to 96] | +21 [+19 to +23] |
| Coin per hour, crafter | 152 [150 to 154] | 178 [176 to 180] | +26 [+24 to +28] |
| Coin per hour, fighter | 364 [363 to 366] | 374 [373 to 376] | +11 [+7 to +12] |
| Coin per hour, Stage 1 | 167 [165 to 170] | 180 [178 to 184] | +13 [+10 to +16] |
| Hours to Stage 2, crafter | 3.2 [3.1 to 3.3] | 3.0 [3.0 to 3.1] | -0.2 [-0.3 to -0.1] |
| Hours to Stage 2, everyone else | 1.9 to 3.3 | 1.9 to 3.2 | no clear effect |

- **Quests help those who earn least** the most. Peaceful players come close to the 100 coin an hour the design asks for, and still miss it.
- **Stage 2 comes too early for fighters** (1.9 hours against 3 to 4), with quests or without.

### Trial: hazards that are dodged (on top of run 30; 20 seeds, 1,000 bots; medians with 90% ranges)

In the game a player can step out of a sudden hazard's marked spot. Half of all hazards are sudden, and the other half creeps in and can't be sidestepped. Nobody knows yet how often people get away, so both ends are measured. Reports: `reports/world-run30-dodged.md`, `reports/world-compare-hazards-dodged.md`. The switch is `assumed.trials.suddenHazardsDodged`, and it is off.

| | None dodged (run 30) | Every sudden one dodged | Difference |
|---|---|---|---|
| Lives ended by a hazard | 4.3% [4.1 to 4.5] | 2.3% [2.2 to 2.4] | -2.0 points [-2.3 to -1.8] |
| Deaths caused by a Griefer (target 15%) | 14.9% [13.6 to 15.6] | 16.7% [15.5 to 18.3] | +2.0 points [+0.7 to +3.4] |
| Peaceful lives ended by a hazard | 1.0% [0.6 to 1.6] | 0.5% [0.3 to 0.7] | no clear effect |

- **Griefers don't kill more often.** Their kills per hour show no clear effect. Their share grows because fewer others die, so with every sudden hazard dodged the target is missed.
- **Not in the simulator:** campfires, resistances and Weatherborn, because its regions don't say yet which of the twelve kinds of land they are.

### Run 28 (Wyrmling, Drake, Wyvern and Dragonblood; 20 seeds, 1,000 bots; medians with 90% ranges)

The Dragonkin join, so all 29 races have their rules data. Later lives are drawn from 28 of them: the Dragonblood waits for its deed. Reports: `reports/first-lives-dragonkin.md`, `reports/batch-compare-run27-run28.md`, `reports/batch-compare-run22-run28.md` (all six groups together), `reports/dragonkin-affinity-trial.md`, `reports/race-parity-12h.md`, `reports/world-compare-run22-run28.md`.

- **First lives.** Stage 2 within 25 hours: Wyrmling 99.9%, Drake 99.8%, Wyvern 99.8%, Dragonblood 99.6%. 99.5% of Drakes reach Stage 3, by caves or by winning 20 fights without spells.
- **30% less affinity also means less XP here,** because an affinity event grants XP by its weight. With the affinity alone lowered, Dragonkin earn 20.6% to 23.1% more XP per hour over 12 h and reach Stage 2 0.6 to 0.7 h sooner. None of them misses the 25% race target either way. Even with the lower XP they reach Stage 2 after 3.1 to 3.7 h, hardly later than the old races (2.3 to 3.5 h), though the design wants their evolutions late.
- **The seven old races are unchanged.** Played from birth with the same seeds and all 29 races in the data, each of 140,000 first lives is identical to run 22. In the mixed runs their reach of Stages 2 to 4 shows no clear effect, except 1.5 points more Elves at Stage 2 [0.5 to 2.5], from who is reborn as one.
- **All six groups together.** Lives ending in Stages 3 to 5: 48.8% to 20.1%, still a fail, because most of the new forms past Stage 2 wait for items, people and parties. Lives that end in a death: 20.2% to 13.0%. Median life: 17.6 h to 17.4 h, still over 12 h.
- **Race parity over 12 h, now for 29 races:** Clay Golem (-27.9%) and Homunculus (-31.7%) are behind. The Drake leads (+32.9%).
- **In the shared world, one target slips from pass to not clear.** Griefers cause 9.8% [9.1% to 10.6%] of deaths before and 15.1% [13.1% to 16.0%] after, against the design's 15%. Mostly because creatures kill fewer of the sturdier new mix: all deaths fall by 25%, Griefer kills rise by 14%, and no playstyle is killed by players clearly more often per hour. Lives ending in Stages 3 to 5: 50.5% (not clear) to 21.8% (fail). Prices don't move.

### Run 27 (Clay Golem, Clockwork, Living Armor and Homunculus; 20 seeds, 1,000 bots; medians with 90% ranges)

The four Constructs join. Reports: `reports/first-lives-constructs.md`, `reports/batch-compare-run26-run27.md`.

- **First lives.** Stage 2 within 25 hours: Clockwork 99.8%, Homunculus 92.8%, **Clay Golem 11.1%, Living Armor 1.6%.** Nothing past Stage 2 can be counted yet, except two forms behind locked ones.
- **Clay Golems rarely leave Stage 1.** Those that do take 14.1 h in the median, against the 3 to 4 h the Numbers tab gives for Stage 2, nearly all by Iron Golem's 200 metal at one metal for each piece of ore. Most bots end the life first. Stone Golem asks for earth or defense, which ordinary play seldom puts on top. Metal items and Reshape will help; the number is the design's and was not changed.
- **Living Armors wait for sources.** Nothing feeds fear or honesty, dark comes only from the creatures one fights, and armor pieces wait for items.
- **Alembic Homunculus comes from brewing alone.** Poison or acid stands in for alchemy (see Content). In all 18,590 cases of a separate count over 20 seeds, everything those two tags held came from brewing, because no creature carries either tag. Look at it again when one does, and when brewing has recipes.
- **Fewer bots reach Stage 2,** in every playstyle: Crafters 94.0% to 88.0%, the others by 4 to 6 points. Lives ending in Stages 3 to 5: 19.3% to 17.6%, still a fail. Lives that end in a death: 14.6% to 13.5%.

### Run 26 (Wisp, Dryad, Elemental and Fae; 20 seeds, 1,000 bots; medians with 90% ranges)

The four other Spirits join the Mycelium. Reports: `reports/first-lives-spirits.md`, `reports/batch-compare-run25-run26.md`.

- **First lives.** Stage 2 within 25 hours: Fae 98.4%, Dryad 98.0%, Wisp 92.9%, Elemental 78.8%. Nothing past Stage 2 can be counted yet, except three forms behind locked ones.
- **Spirits die more.** 14.1% to 16.4% of their first lives end in a death within 25 hours, against 3.0% to 8.9% for the races of runs 23 to 25. Over all lives, deaths rise from 10.9% to 14.6%.
- **Twin Elemental never happens.** It needs 300 in a second element, and none of 20,000 Elementals got there. Greater Elemental opens by living two days where the element is strong.
- **An Elemental can't be hurt by its own element.** The design says immune, so nothing was changed. 3.9% of Fighter Elementals use it: born with fire, they kill Magma Titans, a champion, at no risk.
- **Fewer lives end in Stages 3 to 5:** 22.0% to 19.3%, still a fail.

### Run 25 (Skeleton, Ghoul, Revenant and Banshee; 20 seeds, 1,000 bots; medians with 90% ranges)

The four Undead join. Reports: `reports/first-lives-undead.md`, `reports/batch-compare-run24-run25.md`. **They look weaker than they will be:** "healed by dark damage" isn't built.

- **First lives.** Stage 2 within 25 hours: Skeleton 99.8%, Banshee 99.7%, Ghoul 65.4%, Revenant 0.0%. A quarter of Skeletons (26.5%) become Bone Veterans.
- **Peaceful Ghouls stay Ghouls,** and most exploring ones do. Ghast asks for melee or cruelty, and the other branch, 20 humanoid corpses, waits for people.
- **Revenants need a killer.** Later lives: 6.1% [5.1% to 7.1%] reach Stage 2. A soul's first life, and one after a peaceful or accidental end, has no killer to hunt, and nothing gives cruelty or vows yet. Of the 7.5% whose last life ended by a creature, 84.0% [75.5% to 89.7%] do reach it.
- **Fewer bots reach Stage 2,** in every playstyle: Peaceful 96.8% to 88.5%, Explorers 93.4% to 86.1%. Lives ending in Stages 3 to 5: 24.8% to 22.0%, still a fail.

### Run 24 (Lamia and Ogre; 20 seeds, 1,000 bots; medians with 90% ranges)

The two last Monsters join. The Lamia is the first Rare race, so the Rare share of the draw (20 of 100) now goes to it alone. Reports: `reports/first-lives-monsters.md`, `reports/batch-compare-run23-run24.md`.

- **First lives.** Stage 2 within 25 hours: Ogre 100.0%, Lamia 97.4%. Nothing past Stage 2 can be counted yet, except the Ogre Warlord behind a locked form.
- **Fewer lives end in Stages 3 to 5:** 32.1% to 24.8%, still a fail. Deaths: 12.9% to 11.1%. Both come from the new mix of races.
- **Not covered:** towns that turn on Lamias and Ogres. Only the played game has guards who do.

### Run 23 (Wolf, Hawk, Serpent and Bear; 20 seeds, 1,000 bots; medians with 90% ranges)

No rule changed for the old races. The first of six groups of races that the game doesn't offer yet joins the data, so later lives are drawn from 11 races instead of seven. Results before and after are therefore about different mixes of races. Reports: `reports/first-lives-beasts.md`, `reports/batch-compare-run22-run23.md`.

- **First lives.** Stage 2 within 25 hours: Hawk 98.4%, Serpent 93.9%, Wolf 91.5%, Bear 73.4%. Wolves (34.7%) and Hawks (49.0%) also reach Stage 3, by finding hidden things at night. Nothing past Stage 2 can be counted yet for the Serpent, or for the Bear before Stage 5.
- **A fighting Bear has no branch of its own.** 54.2% of Fighter Bears reach Stage 2, nearly all by living in the tundra for two days. Cave Bear asks for earth or defense, and only 10 of 20,000 Bears became one.
- **Fewer lives end in Stages 3 to 5:** 48.8% to 32.1%, still a fail. The Mycelium was the only Uncommon race and took every Uncommon draw. It now shares them with three races that have few forms open.
- **Fewer deaths.** Lives that end in a death: 20.2% to 12.9%, for the same reason: the Mycelium dies most.
- **Too good:** bots craft, brew and talk as beasts, which the design says they can't.

### Run 22 (caves for the Deep Delver; 20 seeds, 1,000 bots; medians with 90% ranges)

One locked form opened: a Dwarf who explores 20 caves can become a Deep Delver (Races tab). Every discovery site in the five Underdeep-type regions is a cave, and each counts once per life. **Which regions have caves, and how many, is our reading of the map,** because the spec gives no counts. ASSUMED: a bot after caves walks the shortest way to the nearest ones it has not seen. Compared with run 21. Reports: `reports/batch-compare-run21-run22.md`, `reports/world-compare-run21-run22.md`, `reports/race-parity-12h.md`.

- **It works.** 22.0% of Dwarf lives become Deep Delvers: 52.9% of Explorers, 25.3% of Casuals, 16.5% of Fighters. Of those that aim for it from birth, 76.7% get there, 21.8% take another Stage 2 form first, and 0.8% die before Stage 2.
- **It is early.** Deep Delvers get there after 1.5 h, sooner than the 3 to 4 h the Numbers tab gives for Stage 2. The caves are two crossings from the Sunfields, and a bot finds them one after another.
- **The Dwarf gaps close.** Race parity over the first 12 h, all Dwarves: -17.0% to +10.1%. Explorers: -34.3% (behind) to +31.2%. Casuals: -46.5% (behind) to -1.3%.
- **Human Explorers are now behind:** -22.8% (not clear) to -30.9% [-34.2% to -27.4%]. Their own lives are the same as in run 21; the race average rose with the Dwarves.
- **Little else moves.** Dwarves reaching Stage 2: 95.4% to 96.7%, in 3.6 h instead of 4.2 h. Reaching Stage 3: 5.5% to 4.6%, because no form after Deep Delver is open yet. Dwarf lives that end in a death: 5.0% to 6.3%, no clear effect.
- **In Phase 1 no target changes between pass and fail.** Lives ending in Stages 3 to 5: 49.0% to 48.8%, no clear effect. In the shared world, Explorers reach Stage 2 more often (92.7% to 95.4%) and hazards end slightly more lives (4.5% to 4.9%).

### Run 21 (blocking earns defense; 20 seeds, 1,000 bots; medians with 90% ranges)

One game rule added (Numbers tab): an active block earns `defense` affinity at base weight 1, with the usual novelty and repeat rules, and the XP of that weight. A hit taken without blocking earns none. The weight is the spec's and is not tuned. Reports: `reports/batch-compare-run20-run21.md`, `reports/world-compare-run20-run21.md`, `reports/race-parity-12h.md`.

- **No target changes between pass and fail,** in Phase 1, in the shared world or in race parity. Lives ending in Stages 3 to 5: 48.8% to 49.0%, no clear effect, still a fail.
- **It speeds the first evolution a little,** through the extra XP. Dwarf: 4.4 h to 4.2 h. Fighters, Explorers, Elves and Mycelium also gain up to 0.1 h.
- **It doesn't open Shieldbearer in practice.** At the end of a life, `defense` is among the top three affinities in 0.7% of all lives and 0.1% of Dwarf lives. Dwarves who become Shieldbearers: 22.5% to 22.7%. A bot blocks now and then while it hunts; a player who blocks on purpose would earn more.
- **Bots don't hunt in order to earn defense.** A trial that let them (`reports/run21-trial-hunt-for-defense.md`) cut Dwarves reaching Stage 2 from 95.0% to 75.7%: they hunted for a Shieldbearer form that hunting seldom opens, instead of sparing. That is a bot mistake and not the rule, so it was left out.
- **Not covered.** Player duels in the simulator don't record blocks, so they earn no `defense`.

### Run 20 (Elf, Dwarf, Beastfolk and Goblin; 20 seeds, 1,000 bots; medians with 90% ranges)

No rule or bot changed. The four races joined the data, so a new soul's first life is now one of four Humanoids and a later life one of seven races. Results before and after are therefore about different mixes of races. Reports: `reports/batch-compare-run19-run20.md`, `reports/world-compare-run19-run20.md`, `reports/race-parity-12h.md`.

- **One target goes from pass to fail: where lives end.** Lives ending in Stages 3 to 5: 53.1% to 48.8% [48.0% to 49.3%], just under the half it needs. The new races have few forms open past Stage 2: 0% of Goblin and 5.4% of Dwarf lives reach Stage 3, against 53.0% for Elf and 64.6% for Beastfolk. None can reach Stage 4. Judge this target again when their deeds can be counted.
- **Stage 2 works for all four.** 90.7% of Elf, 95.0% of Dwarf, 98.3% of Beastfolk and 94.1% of Goblin lives reach it. The Dwarf takes longest: 4.4 h against 2.3 to 2.7 h.
- **Race parity passes overall,** from -17.7% (Dwarf) to +15.5% (Beastfolk). By playstyle, Dwarf Explorers (-34.3%) and Dwarf Casuals (-47.6%) are behind.
- **The locked Deep Delver explains most of the Explorer gap.** In a trial that opened it at 20 discoveries of any kind, Dwarf Explorers reach Stage 2 in 2.4 h instead of 5.9 h and are 10.4% behind. Casuals improve to 29.3% behind, which is not clear. The trial is not in the data: the Races tab says 20 caves, and the map has no caves marked.
- **Fewer deaths.** Fighter lives that end in a death: 41.5% to 34.2%, because the mix of races is sturdier. 8% to 11% of Elf, Dwarf and Beastfolk Fighters die, against 32% of Humans, the most fragile race.
- **In the shared world,** the same shift shows. Stages 3 to 5: 53.9% to 50.0%. Lives reborn as a Monster fall from 22.4% to 13.6% for Griefers and from 17.9% to 11.2% for everyone else: a Common race's chance is now split six ways instead of two.

### Run 19 (lingering hazards; 20 seeds, 1,000 bots; medians with 90% ranges)

One game rule changed (Numbers tab, Environmental dangers): a hazard that catches a character unprepared hurts again every 20 minutes of play, for the same damage, until they reach a town or Sanctuary, evolve or are revived. They cannot rest before that. **The 20 minutes is a design choice, not player data,** and is not tuned to any target. Reports: `reports/batch-compare-run18-run19.md`, `reports/world-compare-run18-run19.md`, `reports/race-parity-12h.md`.

- **What it does.** Peaceful lives that end in a death: 0.0% to 1.0% [0.4% to 1.2%], all from hazards. Over all lives, hazards end 3.9% instead of 1.8%.
- **No target changes between pass and fail,** in Phase 1, in the shared world or in race parity. Median life: 17.8 h to 17.6 h, which still misses 12 h. Stage 2 to 5 reach: no clear effect.
- **Fighters lose the most.** 41.5% of their lives end in a death, up from 39.4%. Mycelium Fighters who get to 12 h without dying: 59.8% to 56.8% (two batches side by side, not a paired test).
- **ASSUMED.** A hurt bot walks straight to the nearest shelter, which is at most three crossings (30 minutes) away on today's map. A healthy character who does that survives one hazard of any tier (`LingeringHazardTests`). Players who linger will die more often than these bots.

### Run 18 (Crafter bots move on; 20 seeds, 1,000 bots; medians with 90% ranges)

One bot change, no game rule changed: one steered step in five is travel to another region, for Crafters of every race. It is the habit and the value (0.2) that run 17 gave Peaceful bots, and 0.2 was the only value tried. It is an assumption about players. Reports: `reports/batch-compare-run17-run18.md`, `reports/world-compare-run17-run18.md`, `reports/race-parity-12h.md`.

- **Why.** Every Slime branch steers Crafters to gather or brew. Bots did that in one region until repeats earned little: in one seed, 46% of their gathers met something already seen 3 or more times, against 3% for Humans.
- **One verdict changes: Crafter Slimes, race parity.** From 33.7% behind (behind) to 14.7% behind [12.0% to 16.1%] (within). No other pass or fail changes, in Phase 1 or in the shared world.
- **Human and Mycelium Crafters.** Over the first 12 h, Human Crafters earn 15.5% more XP per hour [8.9% to 20.3%] and Mycelium Crafters 1.9% less [0.1% to 6.6%]. Against the race average, Humans show no clear effect (+4.0% now) and Mycelium goes from +29.7% to +10.6%.
- **Crafters overall.** Reaching Stage 2: 87.7% to 95.8%. Median time to it: 3.8 h to 3.2 h, or 1.95 to 1.64 times the Fighter median, still outside the 1.5 limit.
- **What gets worse.** Lives between 6 and 25 h: 67.5% to 66.5% (still a pass). Median life: 17.6 h to 17.8 h, slightly further from the 12 h target it already missed. In the shared world, Crafters earn 25% less coin per hour (194.6 to 146.4), and potions end 1.6 coins dearer.
- **Crystal Slime is mostly out of reach within 12 h, and this change makes it rarer.** Of Crafter Slimes that aim for it at birth, 6.2% [2.9% to 12.1%] are one by 12 h, against 35.4% before. By 25 h it is 22.3%, against 45.0%. Most of the rest become an Elder or Venom Slime instead. Its condition is Dyllan's and stays as it is.
- **A real Crafter who stays in one region would still fall behind as a Slime,** by about a third, as in run 17. This run changes what bots do, not the rules that cause it.

### Run 17 (shrine ending, Peaceful bots move on; 20 seeds, 1,000 bots; medians with 90% ranges)

Two bot changes Dyllan approved; no game rule changed. Each was added on its own (`reports/run17-shrine-ending.md`, `reports/run17-peaceful-moves-on.md`); the result is `reports/batch-run17.md`.

- **Shrine ending.** Bots end a life at a shrine 10 to 20 h after their last evolution (drawn evenly per life, ASSUMED). Median life: 88.9 h to 17.6 h [17.5 to 17.7]. Lives between 6 and 25 h: 14.0% to 67.8%. The spread target passes; the 12 h median still fails. The median follows the assumed wait, so only player data can confirm it.
- **What it costs.** Skills per life fall from 11 to 7, below the 10 to 20 target. Stage 4 reach falls from 36.3% to 14.9%. Many bots wait at a locked form with nothing to evolve into, which exaggerates this. Imprints fall from 4 to 3, closer to the 1 to 2 target.
- **Peaceful bots move on.** One steered step in five is travel. Noble: 10.0 h to 3.0 h. Peaceful overall: 4.1 h to 3.4 h, and 86.5% to 94.4% reach Stage 2.
- **In the shared world (Phase 2)**, run 16 against run 17 on the same seeds (`reports/world-compare-run16-run17.md`, full tables in `reports/world-run17.md`). Median life 23.1 h to 16.9 h. Griefers cause 11.5% [10.6 to 12.6] of deaths instead of 29.8%, inside the under 15% target. An even player fight lasts 13 seconds instead of 9, inside 10 to 15. Coin held per player on day 90 falls from 30,726 to 1,741. All of these rest on the same assumed wait. The likely reason is that fewer characters live long enough to grow strong or rich, but that cause was not tested separately. Player bounties nearly vanish, from 44 to 1 per seed.

### Rule tests (20 seeds, 1,000 bots; medians with 90% ranges)

`tools/rule_tests.py` switches one rule off, or one trial rule on, and compares it with the current rules on the same seeds. These tests were made before run 17, so "shipped" in the three reports below means the run 10 rules. Trial rules live in `assumed.trials` and are all off.

- **What each run 8 rule does** (`reports/rules-one-at-a-time.md`). Only bot risk appetite clearly moves the all-lives median: without it, it is 226.3 h instead of 88.9 h, because 14.1% of lives die instead of 53.0%. The peaceful tier and the top-three rule show no clear effect on it, or on Peaceful time to Stage 2. The top-three rule was tested with the run 10 branches in place, which already widened the Explorer path; it still raises Fighter reach of Stage 2 (77.2% to 82.0%).
- **Why lives run long.** Most non-fighters are still alive when the turning closes. Two causes: before run 17 bots never used the World tab's "Passing into the Drift" (ending a life at a shrine), and a hazard takes at most 45% of max HP while bots rest below 50% to 70%, so a hazard alone cannot kill a bot that is not already hurt by a fight.
- **Life length trials** (`reports/life-length-trials.md`). Passing at a shrine 10 h after the last evolution: median 12.9 h, 81.7% of lives between 6 and 25 h. After 20 h: 22.8 h and 49.9%. The result mostly follows the waiting time, which is a guess about players, so it shows the target is reachable and does not confirm it. It also cuts Stage 4 reach (36.3% to 12.7% at 10 h); locked forms leave many bots with nothing to evolve into, which exaggerates this. Every hazard lethal: 18.1 h, with 66.7% of Peaceful lives dying. Foes hitting 25% harder: 40.4 h, with Peaceful unchanged.
- **Peaceful pace** (`reports/peaceful-pace-trials.md`, every bot Peaceful). The slow half is the Noble branch: 10.0 h against 2.7 h for Enlightened. Spending one steered step in five on moving to another region brings Noble to 3.0 h and Peaceful overall from 5.4 h to 2.8 h, with no rule changed. Extending the work tier to persuading, sparing and meditating has no clear effect overall.

### Hazard deaths (trials on top of run 17; 20 seeds, 1,000 bots)

The Numbers tab says every life can end, including a peaceful one. In run 17 no Peaceful life was killed by a hazard (0 of 17,816). Three ideas were tested, each at two strengths, all off at the time (`reports/hazard-death-trials.md`); the 20 minute one became a game rule in run 19. Values are the median share of lives a hazard ended.

| Trial | Fighter | Explorer | Crafter | Peaceful | Casual | All |
|---|---|---|---|---|---|---|
| Run 17 | 3.0% | 0.6% | 0.2% | 0.0% | 0.0% | 1.8% |
| Hurt bots press on 1 time in 4, for an hour | 4.0% | 1.6% | 0.4% | 0.0% | 0.0% | 2.6% |
| Hurt bots never stop to rest for it | 5.9% | 3.6% | 0.9% | 1.2% | 0.1% | 4.2% |
| 1 hazard in 10 is lethal, danger tiers 4 and 5 | 4.0% | 2.3% | 0.7% | 1.5% | 0.9% | 3.0% |
| 1 hazard in 4 is lethal, danger tiers 4 and 5 | 5.5% | 4.8% | 1.5% | 3.7% | 2.5% | 4.6% |
| Unprepared hazards hurt again every 20 min until shelter | 5.7% | 2.4% | 0.6% | 1.0% | 0.7% | 3.8% |
| Unprepared hazards hurt again every 10 min until shelter | 10.4% | 10.6% | 3.8% | 9.7% | 5.3% | 9.2% |

- **Cause.** The written rule can kill, but only a character who does not rest. Resting is quick, free and possible anywhere, so a careful character always recovers between hazards.
- **Stages.** Only the 10 minute version moves Stage 2 reach (Peaceful, 94.4% to 92.5%). No trial has a clear effect on Stage 4 reach.
- **Limits.** The lingering result depends heavily on its interval, because crossing a region takes 10 minutes. Its bots always walk to the nearest town or Sanctuary at once, and players may not. The map has no danger tier 5 region, so the lethal trials only test tier 4.

### Run 16 (Phase 2 with every approved rule, before run 17; 20 seeds, 1,000 bots; medians with 90% ranges)

Full tables: `reports/world-run16.md`. Each rule was also tested on its own against the same seeds.

- **Griefing is still over target.** Griefers cause 29.8% [25.4 to 34.2] of deaths; the Simulation tab asks for under 15%. Making them stalk a quarter as often had no clear effect (`world-compare-stalk.md`), so most attacks come from chance meetings. How often players meet is assumed, and parties and NPC Slayers, which would help victims, are not simulated.
- **Quarter damage between players** (`world-compare-quarter-damage.md`): an even fight goes from 3 to 9 seconds, just under the 10 to 15 target. Griefer deaths fall from 43.7% to 31.7%. Lives get longer: the median life goes from 13.7 h to 21.8 h.
- **Much weaker means 10 or more life levels** (`world-compare-much-weaker.md`): Griefers earn less coin; no clear effect on how many they kill.
- **Mercy never cancels cruelty** (`world-compare-karma.md`): Griefers reborn as a Monster go from 25.1% to 28.0%; everyone else, no clear effect.
- **Prices stay between half and double** (`world-compare-price-limits.md`): the price level ends at 0.66 of the start instead of 0.05. Weapons sit near the 50 coin floor because bots make more than they need.
- **Coin piles up.** Repairs, tax and NPC purchases remove about 1% of the coin made. The spec's big sinks, settlements and armies, come in Phase 3.
- **The vow works for Peaceful players** (`world-compare-vow.md`): deaths by players fall from 0.39 to 0.19 per 100 h. For Crafters and Casuals, where a quarter take it, the group as a whole shows no clear effect.
- **A stronger karma push, up to 4 times instead of 2** (`world-compare-karma-tilt.md`): fewer Slime rebirths for everyone (Griefers 24.8% to 19.8%, others 18.4% to 10.1%), because nearly every soul earns mercy just by playing. Tested, not adopted.
- **The stronger push for cruelty only** (`world-compare-cruelty-tilt.md`): Griefers reborn as a Slime go from 24.8% to 32.3%; everyone else, no clear effect. Tested, not adopted: karma stays at up to double for both sides.
- **PvP shortens lives toward the 12 h target** (`world-compare-pvp.md`): the median life is 40.3 h without PvP and 22.7 h with it.
- **Protection in every life, not only the first** (`world-compare-fledgling.md`): victims below level 10 fall from 10.4% to 0.8% of Griefer kills, with no clear effect on Griefers' share of all deaths.

### Race parity (the spec's measure since 2026-12-26)

`reports/race-parity-12h.md`, 20 seeds x 1,000 bots, with the run 28 code. This replaces life levels per play hour over all lives, which the older reports below still show. That was not a fair comparison. The checks marked (run 10) were made before run 17 changed how bots play:

- **The old measure rewards short lives (run 10).** Levels come fast early and slowly later. Cutting the same Human lives down to Slime life lengths, with nothing else changed, raises the Human score by 133% [121% to 152%]. The new measure moves by -2.5% [-4.2% to -1.2%].
- **It compares different players (run 10).** About 95% of Slime play hours and 93% of Mycelium hours belong to Fighters, against 39% of Human hours.
- **The new measure** is XP earned per hour played over the first 12 hours of a life, with the same bots starting as each race. 27 of 29 races are within 25% of the average. **Clay Golem (-27.9% [-29.8% to -27.2%]) and Homunculus (-31.7% [-33.7% to -30.7%]) are behind.** Of the playable races, Human is lowest (-12.1% [-13.3% to -11.0%]) and Beastfolk highest (+16.7% [+15.3% to +18.4%]). The average is now over 29 races, so these don't compare directly with earlier runs, although each old race's own lives are unchanged. The Dragonblood counts here although it is never drawn.
- **Deaths are shown on their own.** 58.4% of Mycelium Fighter lives get to 12 h without dying, and 62.9% to 70.3% of the four other Spirits, against 90.4% to 94.9% for the playable races.
- **By playstyle,** no playable race is behind; Human Explorers are not clear. Behind are Fighter Wisps and Elementals, Serpent Explorers and Casuals, Clay Golems of every playstyle but Crafter, and Homunculus Fighters, Explorers and Casuals. Peaceful Ghouls, Living Armors and Revenants (-49.7%) have no branch to work toward.
- **It reads a known handicap (run 10).** Giving Humans 25% less XP lowers their score by 29.5% [27.6% to 30.8%]. Levels by 12 h would show only 13.2%.
- **Locked forms still move it (run 10).** Locking every Human Stage 3 form raises the Human score by 25.5% [22.9% to 27.4%], probably because bots with no goal go back to their usual mix of actions. Rerun it as more forms are unlocked.

### Run 10 (wider Stage 2 conditions; 20 seeds, 1,000 bots; medians with 90% ranges)

Each change was measured on its own (`reports/batch-run10-branches.md`). Non-fighters rarely die, so they are almost never reborn as a Slime or Mycelium; those tests start every soul as that race (`--first-race`). Mostly social players are a test-only personality (`--personality social`) with no share in the bot mix.

- **Enlightened, add exploration.** Explorer time to Stage 2 falls from 4.1 h to 2.5 h, Peaceful from 11.4 h to 5.5 h. Human lives reaching Stage 4: 46.3% to 53.2%.
- **Greater and Elder Slime, or absorb materials.** Peaceful Slimes reaching Stage 3: 0% to 92.8%; their time to Stage 2 falls from 18.2 h to 5.3 h. Fighters are unchanged. No Peaceful Slime reaches Stage 4, because Mimic Slime needs 20 absorbed species.
- **Crystal Slime, magic or a magic aspect.** About 12.6% of the Slimes that aim for it at birth get it. Counting magic itself, on top of the aspects, has no clear effect (+0.0 points [+0.0 to +0.4]). In a small diagnostic (400 bots, not a batch), 120 of 168 Slimes aiming for it knew no spell when they evolved. No bot sets out to learn a spell, so a player who does is not tested.
- **Crystal Slime, add 100 ore or gems.** The share that aims for it and gets it rises to 47.6%. Nearly every gathering Slime gets there, but late: median 7.9 h for Explorers, 14.4 h for Crafters, 16.1 h for social players and 26.1 h for Peaceful. In a one-seed diagnostic the 100th ore came at 7 to 8 h; the rest is waiting for form level 10, because gathering the same ore again earns almost no XP. Asking for 50 ore instead was tested and barely helps (`reports/ore-50-vs-100.md`): the time to Crystal Slime stays at 26.1 h for Peaceful and 16.1 h for social players, and goes from 14.4 h to 14.1 h for Crafters. The rule stays at 100.
- **Rootnet, add social.** No clear effect on reaching Stage 2 or 3 with the normal mix. Mostly social Mycelium take Rootnet more often (50.6% to 66.3%).
- **Mostly social players, all changes.** They reach Stage 2 in 3.1 h as a Human (was 4.5 h), 2.4 h as a Mycelium (was 2.5 h) and 8.5 h as a Slime (was 3.7 h). The Slime figure rises because they now gather instead of hunting.
- **Drops that come from locked forms, not the design.** Slime reach of Stage 3 (Quartz Slime is locked) and Mycelium reach of Stage 4 (Rootnet's Stage 4 forms are locked).
- **Assumed** (`assumed._calibrationLog`): what counts as a kind, as rare and as ore, and how a social player spends time. The Slime times depend on these.

### Run 8 (20 seeds, 1,000 bots; medians with 90% ranges)

- **Stage 2 vs the Fighter median (2.2 h).** None are within 50%: Explorer 1.78x [1.65 to 1.87], Casual 1.88x [1.70 to 2.09], Crafter 2.07x [1.86 to 2.20], Peaceful 5.13x [4.84 to 5.45]. Nearly every life of each reaches Stage 2 (99% to 100%).
- **Run 7 to run 8 (paired).** Real increases: Stage 2 share by 40 h (71.6% to 87.2%), Explorer reach of Stage 2 (1.1% to 99.3%), Peaceful reach (57.6% to 100%), Casual reach (75.5% to 98.9%), share of lives that died (14.5% to 53.2%), where lives end in Stages 3 to 5 (43.0% to 54.0%). Real decreases: Fighter and Slime reach of Stage 2 (Slime Stage 4: 35.5% to 3.0%), median life length. No clear effect: Crafter reach of Stage 2, Casual time-vs-Fighter, Mycelium reach of Stages 3 and 4, imprints.
- **Life length (target: median about 12 h, most between 6 and 25).** Fails: median 85.7 h [76.6 to 91.6] over all lives, 14.4% between 6 and 25 h; lives that died have a median of 20.7 h. Fighters die in 78% of lives; Explorers 10.5%, Crafters 3.6%, Casuals 0.5%, Peaceful 0%.
- **Deaths.** 42.1% of lives end in a combat death and 11.3% in a hazard death (run 7: 1.5% and 12.9%).
- **Races.** Stage 4 reached by 46.3% of Human lives, 3.0% of Slime, 6.4% of Mycelium. Race parity fails: Human progresses 43.6% slower than the race average [41.4% to 47.4%] (levels per play hour).
- **Scorecard (90% ranges).** Life length median and 6 to 25 h share fail; where lives end passes; skills pass; imprints fail; race parity fails for Human. Rows computed from fewer than 100 lives are marked "too few lives" (for example Run 7's Explorer time to Stage 2, 46 lives).
- **Skills and imprints.** Median 11 skills per life; imprints median 4 against 1 to 2.
- Stage 6, the apex and branches that need parties, settlements or factions are not testable yet.

A single seed-42 run earlier said Casual was within 50% (1.5x); across 20 seeds it is 1.88x [1.70 to 2.09], outside. Single-seed numbers from earlier runs in this repo are superseded by the batch.
