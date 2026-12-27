# The game client

The vertical slice so far: one Human on a patch of the Sunfields, Dire Boars to fight, Parry to earn by blocking 50 melee hits, and what comes after a fall: the revival hour, the Drift and the next life.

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
- `scripts/` is the client: `Main` ties it together, `Player`, `Boar`, `World`, `CameraRig`, `Effects`, `Hud`. `Look` decides what each named material looks like.
- `shaders/` is the anime look: two-tone light with tinted shade (`light.gdshaderinc`), ink outlines, painted sky, grass that shares its color with the ground.
- `art/` holds the Blender scripts that make every file in `models/`. Change a script and run it again, for example `blender -b -P client/game/art/human.py -- client/game/models/human.glb`. Add a folder at the end to get preview pictures.
- All words come from `data/strings.en.json`, under `ui.`.

## Tests that play the game

Put these after `--` on the Godot command line. They need a window.

- `--play=100`: a bot plays for 100 seconds, then prints fights, blocks and frame times. Add `--careless` for a bot that never guards: it falls, lets go and is reborn, over and over. Add `--rescue` as well and its calls for help are answered, to test being revived.
- `--controls`: presses every key and button and prints what each did, including one fall, the Drift and the next life.
- `--shots=FOLDER`: saves pictures of the shrine, the Human, a boar, a fight and the unlock. Add `--fixed-fps 60` before the `--` so motion looks right.
- `--death-shots=FOLDER`: saves ten pictures from a fall to the second life. Use `--fixed-fps 30`.

## Known limits

- Movement reads the ground's height directly instead of using the physics engine. That suits one open meadow, not caves or buildings.
- System fonts stand in for Marcellus and Figtree.
- No saving, sound or other players yet. Closing the game forgets the soul, and nobody can answer a call for help.
- Birthrights, the first life's three questions, titles and choosing a turning aren't built. Neither is passing into the Drift at a shrine.
- Some numbers here are feel, not rules: movement speeds, reach, the boar's warning time. Fight timings that affect the rules are in `data/config.json` under `assumed.liveCombat`.
