# The game client

Step one of the vertical slice: one Human on a patch of the Sunfields, Dire Boars to fight, and Parry to earn by blocking 50 melee hits.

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

## How it fits together

- `src/Soulbound.Rules/LiveCombat.cs` decides every number: damage, Will, blocks, unlocks. The client only says what touched what.
- `scripts/` is the client: `Main` ties it together, `Player`, `Boar`, `World`, `CameraRig`, `Effects`, `Hud`. `Look` decides what each named material looks like.
- `shaders/` is the anime look: two-tone light with tinted shade (`light.gdshaderinc`), ink outlines, painted sky, grass that shares its color with the ground.
- `art/` holds the Blender scripts that make every file in `models/`. Change a script and run it again, for example `blender -b -P client/game/art/human.py -- client/game/models/human.glb`. Add a folder at the end to get preview pictures. `art/head.py` is the base head (skull, face, hair) that other humanoid races will reuse by changing its `Look`.
- All words come from `data/strings.en.json`, under `ui.`.

## Tests that play the game

Put these after `--` on the Godot command line. They need a window.

- `--play=100`: a bot plays for 100 seconds, then prints fights, blocks and frame times. Add `--careless` for a bot that never guards, to test falling.
- `--controls`: presses every key and button and prints what each did.
- `--model=FOLDER`: saves the Human from all sides, near and far, plus a sheet of every move, in the game's own light.
- `--shots=FOLDER`: saves pictures of the shrine, the Human, a boar, a fight and the unlock. Add `--fixed-fps 60` before the `--` so motion looks right.

## Known limits

- Movement reads the ground's height directly instead of using the physics engine. That suits one open meadow, not caves or buildings.
- System fonts stand in for Marcellus and Figtree.
- No saving, sound, other players or real death yet. If you fall, you get up at the shrine.
- Some numbers here are feel, not rules: movement speeds, reach, the boar's warning time. Fight timings that affect the rules are in `data/config.json` under `assumed.liveCombat`.
