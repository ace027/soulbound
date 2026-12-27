# The game client

The vertical slice so far: one Human in part of the Sunfields, about 800 m across, with farmland, a river and a walled town. There are Dire Boars to fight, Parry to earn by blocking 50 melee hits, and what comes after a fall: the revival hour, the Drift and the next life. Time and weather pass: a day lasts 40 minutes.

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
| Zoom, free the mouse | Wheel, Esc | |

## Falling and being reborn

1. **Fallen.** At 0 HP the body stays and the soul rises beside it for one real hour. Call for help, hold on and watch, or let go. Letting go asks twice, because it ends the life.
2. **The Drift.** The Chronicle tells the life from what really happened in it. The death leaves a free imprint. The rest are bought with Soul Essence, and a soul's first death pays for one of them. A click or key skips the telling.
3. **Reborn.** The next race is drawn with the odds shown. Bodies for other races come in step 5, so until then a Slime plays by its own numbers and looks Human.

## How it fits together

- `src/Soulbound.Rules/LiveCombat.cs` decides every number: damage, Will, blocks, unlocks. The client only says what touched what.
- `src/Soulbound.Rules/Drift.cs` decides everything between two lives: Essence, imprints, odds and the eulogy's facts. `FallenScreen` and `DriftScreen` show it, built from the pieces in `Ui`.
- `src/Soulbound.Rules/WorldClock.cs` says what time it is and what the weather does. Both follow from the world's age and a seed alone. Its numbers are in `data/config.json` under `assumed.liveWorld`.
- `scripts/` is the client: `Main` ties it together, `Player`, `Boar`, `CameraRig`, `Effects`, `Hud`. `Look` decides what each named material looks like.
- The region: `Land` holds only numbers (heights, river, roads, fields, where the town is), and `World` builds from it. `Town` puts up the buildings, `Flora` moves the grass and wheat along with the player, `Heavens` draws the sky, light and weather, `Scenery` names the building materials.
- `Feet` walks the player through the solid world with the physics engine: walls stop, steps are climbed, bridges and floors carry. Buildings are solid by their own shape, so a dungeon or a cave needs nothing extra. Boars still follow the open ground and are kept out of buildings, the town and the shrines by `World.Clear`.
- `shaders/` is the anime look: two-tone light with tinted shade (`light.gdshaderinc`), ink outlines, painted sky, grass that shares its color with the ground. `Heavens` sets the shared values (`shade_tint`, `sunlit`, `daylight`, `night`, `gust`, `wet`) every frame. Unshaded materials should multiply by `daylight`, or they glow at night.
- `art/` holds the Blender scripts that make every file in `models/`. Change a script and run it again, for example `blender -b -P client/game/art/human.py -- client/game/models/human.glb`. Add a folder at the end to get preview pictures.
- All words come from `data/strings.en.json`, under `ui.`.

## Tests that play the game

Put these after `--` on the Godot command line. The ones that take pictures need a window; the others also run with `--headless --fixed-fps 60`.

- `--play=100`: a bot plays for 100 seconds, then prints fights, blocks and frame times. Add `--careless` for a bot that never guards: it falls, lets go and is reborn, over and over. Add `--rescue` as well and its calls for help are answered, to test being revived.
- `--controls`: presses every key and button and prints what each did, including one fall, the Drift and the next life.
- `--shots=FOLDER`: saves pictures of the shrine, the Human, a boar, a fight and the unlock. Add `--fixed-fps 60` before the `--` so motion looks right.
- `--death-shots=FOLDER`: saves ten pictures from a fall to the second life. Use `--fixed-fps 30`.
- `--hour=22.5`: starts the world at that time of day. Works with the others, for example to see a fall at night.
- `--tour=FOLDER`: saves pictures of the region at set places, hours and weathers, with triangle and draw counts. Add `--only=valley,night` for some of them; the list is in `Tour.cs`.
- `--walk`: sends the player over the bridge, up the temple steps, through a gate, the river and a field, and against walls. Prints what went wrong, if anything.

## Known limits

- The town is empty and its doors don't open. Townspeople need the finished Human. Once they live there, new souls should start there instead of at the wayshrine, as the spec says.
- Time and weather only change the look. The aether shifts in the spec wait until the slice has magic.
- The old ruin in the west (`Land.Ruins`) is a sealed door for now, kept for the dungeon in step 4.
- System fonts stand in for Marcellus and Figtree.
- No saving, sound or other players yet. Closing the game forgets the soul, and nobody can answer a call for help.
- Birthrights, the first life's three questions, titles and choosing a turning aren't built. Neither is passing into the Drift at a shrine.
- Some numbers here are feel, not rules: movement speeds, reach, the boar's warning time. Fight timings that affect the rules are in `data/config.json` under `assumed.liveCombat`.
