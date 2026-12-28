# The game client

The vertical slice so far: one Human in part of the Sunfields, about 800 m across, with farmland, a river and a walled town. There are eight kinds of creatures to fight, a small dungeon under the old ruin, Parry to earn by blocking 50 melee hits, and what comes after a fall: the revival hour, the Drift and the next life. Time and weather pass: a day lasts 40 minutes.

## Play it

You need the .NET 10 SDK and Godot 4.8 (.NET version).

```
dotnet build client/game/SoulboundGame.csproj
godot --path client/game
```

The first time, run `godot --headless --path client/game --import` before playing, so the models are imported.

| | Keyboard and mouse | Gamepad |
|---|---|---|
| Move, look | WASD, mouse | Sticks |
| Sprint | Shift | Press left stick |
| Attack | Left click | X |
| Guard | Hold right click | LB |
| Dodge | Q or Ctrl | B |
| Jump | Space | A |
| Use (doors, chests, the core) | E | Y |
| Zoom, free the mouse | Wheel, Esc | |

## Creatures and the dungeon

- **In the open:** Dire Boars around the wayshrine, Goblin Raiders on the road to the ruin, Bandits by the eastern wheat. A hostile Knight walks the east road and a Slayer the northern woods. Both are far too strong for a new soul: they stand far from the start, warn before they come and give up a chase. The Slayer only hunts those born as monsters, undead or dragonkin. A Battlemage stands in Dawnwick and fights only if struck.
- **Under the old ruin** in the west (use its door): raiders, bandits, a boar den, a treasury with one chest and one Mimic, and Wisp Swarms around a Radiance core. Emptied rooms fill again once a day while the player is elsewhere. Shattering the core gives a crystal and leaves the dungeon dark until the next life, which is a new turning.
- The Goblin Raider, Bandit, Knight, Battlemage and Slayer are **plain stand-ins**: the Human's body in one color, until they get bodies of their own.

## Falling and being reborn

1. **Fallen.** At 0 HP the body stays and the soul rises beside it for one real hour. Call for help, hold on and watch, or let go. Letting go asks twice, because it ends the life.
2. **The Drift.** The Chronicle tells the life from what really happened in it. The death leaves a free imprint. The rest are bought with Soul Essence, and a soul's first death pays for one of them. A click or key skips the telling.
3. **Reborn.** The next race is drawn with the odds shown. Bodies for other races come in step 5, so until then a Slime plays by its own numbers and looks Human.

## How it fits together

- `src/Soulbound.Rules/LiveCombat.cs` decides every number: damage, Will, blocks, unlocks. The client only says what touched what.
- `src/Soulbound.Rules/Drift.cs` decides everything between two lives: Essence, imprints, odds and the eulogy's facts. `FallenScreen` and `DriftScreen` show it, built from the pieces in `Ui`.
- `src/Soulbound.Rules/WorldClock.cs` says what time it is and what the weather does. Both follow from the world's age and a seed alone. Its numbers are in `data/config.json` under `assumed.liveWorld`.
- `scripts/` is the client: `Main` ties it together, `Player`, `Creature`, `Dungeon`, `CameraRig`, `Effects`, `Hud`. `Look` decides what each named material looks like.
- The region: `Land` holds only numbers (heights, river, roads, fields, where the town is), and `World` builds from it. `Town` puts up the buildings, `Flora` moves the grass and wheat along with the player, `Heavens` draws the sky, light and weather, `Scenery` names the building materials.
- `Feet` walks the player through the solid world with the physics engine: walls stop, steps are climbed, bridges and floors carry. Buildings are solid by their own shape, so a dungeon or a cave needs nothing extra. Creatures in the dungeon and the town walk the same way. Those in the open follow the ground and are kept out of buildings, the town and the shrines by `World.Clear`.
- `Kinds` lists how each creature looks, moves and attacks; `Creature` plays any of them. `Mark` is the warning on the ground, and also decides whether a blow reaches the player. What a creature can take and how hard it hits is in `data/creatures.game.json` and `data/creatures.json`.
- The dungeon lies 70 m below the ruin in the same world. Its rooms are built by `art/town.py` ("dungeon"); `Dungeon` holds the same floor plan for finding the way. `WildDungeon` in the rules decides refills, the chest and the core. `World.Below` swaps the sky's light for the dungeon's.
- `shaders/` is the anime look: two-tone light with tinted shade (`light.gdshaderinc`), ink outlines, painted sky, grass that shares its color with the ground. `Heavens` sets the shared values (`shade_tint`, `sunlit`, `daylight`, `night`, `gust`, `wet`) every frame. Unshaded materials should multiply by `daylight`, or they glow at night.
- `art/` holds the Blender scripts that make every file in `models/`. Change a script and run it again, for example `blender -b -P client/game/art/mimic.py -- client/game/models/mimic.glb`. Add a folder at the end to get preview pictures.
- **The Human** starts in VRoid Studio 2.18.1 and is finished by a script: `blender -b -P client/game/art/human.py -- client/game/models/human.glb Human.vrm`. The script recolors the outfit, splits the coat into tails, adds the hair's spikes and streaks, and puts everything on the game's skeleton with its moves and sword. `Human.vrm` and its `human.vroid` project are not in this repository. They are on the project owner's PC in `characters/human`, next to the repository folder.
- **VRoid terms** (vroid.com/en/studio/guidelines, read 2026-12-27): exported models may be edited and used in commercial games unless an item shows its own terms. We used only built-in items: the masculine base, one face set, one shaggy mullet hair set, and the outfit "Long Coat (Stand-up Collar)" with its trousers and boots. We saw no special terms, but check each item before release. An in-game character creator that changes or combines VRoid parts needs a separate license from pixiv.
- All words come from `data/strings.en.json`, under `ui.`.

## Tests that play the game

Put these after `--` on the Godot command line. The ones that take pictures need a window; the others also run with `--headless --fixed-fps 60`.

- `--play=100`: a bot plays for 100 seconds, then prints fights, blocks and frame times. Add `--careless` for a bot that never guards: it falls, lets go and is reborn, over and over. Add `--rescue` as well and its calls for help are answered, to test being revived.
- `--controls`: presses every key and button and prints what each did, including one fall, the Drift and the next life.
- `--meet=knight` (or another creature's id) with `--play`: starts beside that creature, already angry.
- `--delve`: the bot goes through the whole dungeon and uses everything in it. It is healed when low, so this checks the way through and not the balance.
- `--fights=FOLDER`: a picture of each creature about to strike. Add `--fixed-fps 60` before the `--`, and `--only=mimic,knight` for some of them.
- `--studio=FOLDER`: pictures of the Mimic, the chest and the Wisp Swarm on a plain stage, without building the world.
- `--model=FOLDER`: saves the Human from all sides, near and far, plus a sheet of every move, in the game's own light, and at night, at sunset and in rain.
- `--shots=FOLDER`: saves pictures of the shrine, the Human, a boar, a fight and the unlock. Add `--fixed-fps 60` before the `--` so motion looks right.
- `--death-shots=FOLDER`: saves ten pictures from a fall to the second life. Use `--fixed-fps 30`.
- `--hour=22.5`: starts the world at that time of day. Works with the others, for example to see a fall at night.
- `--tour=FOLDER`: saves pictures of the region at set places, hours and weathers, with triangle and draw counts. Add `--only=valley,night` for some of them; the list is in `Tour.cs`.
- `--walk`: sends the player over the bridge, up the temple steps, through a gate, the river and a field, and against walls, then runs from the Knight, the Slayer and the Battlemage. Prints what went wrong, if anything.

## Known limits

- The town is empty and its doors don't open. Townspeople need the finished Human. Once they live there, new souls should start there instead of at the wayshrine, as the spec says.
- Time and weather only change the look. The aether shifts in the spec wait until the slice has magic.
- Guarding spells isn't in the spec. For now a guard works on them, but only melee hits count toward Parry.
- The Knight, Battlemage and Slayer take minutes to beat with plain attacks, because skills can be earned but not used yet.
- Crystals are only counted on screen until there are items.
- System fonts stand in for Marcellus and Figtree.
- No saving, sound or other players yet. Closing the game forgets the soul, and nobody can answer a call for help.
- Birthrights, the first life's three questions, titles and choosing a turning aren't built. Neither is passing into the Drift at a shrine.
- Some numbers here are feel, not rules: movement speeds, reach, each creature's warning time and reach. Fight timings that affect the rules are in `data/config.json` under `assumed.liveCombat`.
