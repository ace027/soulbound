# Godot stress test

Decides whether Godot 4 stays as the client engine. It draws the largest battle the design allows, 80 players and 48 ten-soldier squads (560 characters) with spell effects, and records every frame. The target is 60 FPS at 1920 x 1080 on a mid-range PC.

It is a throwaway test, not the start of the game client. No game rules are in it.

It plays the same battle in two versions. The **original** draws the crowd the usual Godot way. The **tuned** version is Godot at its best, and is the fair rival for the custom engine experiment.

## Run it on Windows

1. Unzip the Windows build into a folder and close other heavy programs.
2. Run `SoulboundStressTest.exe` and leave the PC alone for about 13 minutes. Esc quits.
3. The answer appears on screen. The full report is saved in the `results` folder next to the program.

The build is new and not signed, so Windows may show a warning, and a PC managed by an organization may block it.

## What it measures

Three camera shots: in the fight, pulled back, and the high war view. Each is played five times in two modes and both versions, which take turns:

- **As designed.** All 80 players have full animated bodies. Soldiers within about 30 m do too, up to 100 of them, and the rest are simple stand-ins, as the Scale section of the spec says.
- **Worst case.** All 560 characters have full animated bodies. This shows how much room there is.

Tuned modes are named `Tuned: As designed` and `Tuned: Worst case` in the report. The original keeps the plain names.

Then one run each of the tuned version without spells, without shadows, without outlines, and with an empty field shows what costs the most. One run is a hint, not evidence.

## How it decides

Only the as-designed mode counts, using the median of the five runs for each shot. Each version gets its own line.

| Result | Meaning |
|---|---|
| PASS | Every shot averages 60 FPS, and so does its slowest 1% of frames |
| PASS ON AVERAGE, WITH DIPS | Every shot averages 60 FPS, but the slowest 1% of frames fall below |
| MISS | At least one shot averages below 60 FPS |
| NOT VALID | The run can't answer the question: no graphics card, a smaller crowd, a short run, or another window took over |

## Result on 2026-12-26, original version: pass on average, with dips

RTX 2070 SUPER, Ryzen 7 2700X, 64 GB, Windows, 1920 x 1080. Median of five runs, lowest and highest run in brackets.

| Shot | As designed, average FPS | As designed, slowest 1% | Worst case, average FPS |
|---|---|---|---|
| In the fight | 79.5 [79.1 to 79.8] | 61.7 [58.4 to 62.4] | 43.6 [43.4 to 43.6] |
| Pulled back | 71.4 [69.2 to 71.6] | 54.7 [39.8 to 57.3] | 37.1 [36.5 to 37.3] |
| War view | 94.4 [93.7 to 94.7] | 71.7 [68.0 to 75.5] | 35.5 [35.2 to 35.8] |

- The processor is the limit. The graphics card needs about 3.5 ms of each 14 ms frame in the pulled-back shot.
- Stand-ins for distant soldiers are required on this PC. Without them no shot reaches 60 FPS.

Every run is in [reports](reports/2026-12-26-rtx2070super-ryzen2700x.csv).

## What the tuned version changes

Its [result from 2026-12-26](../../engine/reports/2026-12-26-summary.md) is a pass in both modes.

The original spends most of each frame on the processor: it animates every skeleton one by one, then prepares thousands of small draws. The tuned version moves that work to the graphics card.

- One compute shader poses every visible character. The processor only tracks which clip each one plays.
- Characters are drawn in groups by body part, detail level and distance, not one by one.
- Spells, auras, nameplates and banners are drawn in a few groups too, with their motion worked out in shaders.

Draws per frame with the full crowd, shadows included:

| Shot | As designed, original | As designed, tuned | Worst case, original | Worst case, tuned |
|---|---|---|---|---|
| In the fight | 2,140 | 334 | 3,684 | 360 |
| Pulled back | 2,904 | 240 | 5,318 | 245 |
| War view | 2,215 | 124 | 6,265 | 142 |

The seed, crowd, models, detail levels, cameras and lights are the same. Two known differences remain:

- A few soldiers can be one frame off in their animation when an action starts just as another ends. Players match exactly.
- A group is shadowed as a whole, so the shadow passes draw more triangles: up to 1.3 times as many as designed, and 1.6 to 1.9 times in the worst case. This costs graphics card time, not processor time.

## What it assumes

There is no game art yet, so bodies are generated in code at a typical size: about 22,000 triangles, 53 bones and five parts for a player, and about 5,800 triangles and 25 bones for a near soldier. Every player casts or attacks about every two seconds. These are guesses. Heavier final art would lower the frame rate.

The test leaves out things the real client will add: physics, sound, menus, real network traffic, bigger scenery and final textures. A pass means Godot can carry the crowd, not that the finished game will run at 60 FPS.

Movement comes from a fixed seed at 20 updates a second, standing in for the server.

## Build it

Needs Godot 4.8 (.NET version), its export templates, and the .NET 10 SDK, which Godot 4.8 requires. The rest of the repository also uses .NET 10, but its solution doesn't include this folder.

```
godot --headless --path . --export-release Windows
```

Options go after `--`: `--players=`, `--squads=`, `--runs=`, `--seconds=`, `--mode=designed|worst|costs|all`, `--version=both|original|tuned`, `--out=<folder>`, `--pictures=<folder>`, `--no-warmup`, `--quit`. Changing the crowd or shortening the run marks the result NOT VALID.

## The changing-world test

The first test's battlefield never changes. This one plays the same tuned battle in front of a town of 20,000 pieces while players break and repair it, dig and raise the ground, and change their own stats and bodies. It is Godot's side of the comparison with the custom engine, which plays the same list from [client/world-changes](../world-changes/README.md).

**Result on 2026-12-27:** Godot keeps up in every shot, and so does the engine. See the [summary](../../engine/reports/2026-12-27-changes-summary.md). [run-changes.cmd](../../engine/parts/TestBench/README.md#run-and-score-both) runs both programs and scores them.

```
godot --path . -- --test=changing
```

### What it plays

First it replays the whole worst-case list five times on throwaway worlds, so .NET has compiled everything, and draws each camera once. Then:

| Scenario | Cameras | Runs | Measured seconds |
|---|---|---|---|
| Still, Normal, WorstCase | all three | 5 each, taking turns | 15 |
| AllAtOnce: 20,000 pieces fall together | pulled back | 5 | 5 |
| StatsOnly | all three | 1 | 15 |
| BuildAndBreak: memory before and after | pulled back | 1 | 30.5 |
| Arrival: a player reaches a town that is already changed | pulled back | 1 | 5 |

Every shot starts from an untouched town and the same moment of the battle and settles for 1.5 seconds before it is measured. After each shot the program compares what it shows with what the list leads to. It checks pieces, ground, characters and collision, and reads the piece and character tables back from the graphics card. A difference is reported as WRONG WORLD.

A change's time runs from the moment it is due until the frame that shows it is handed over. A change near the player also has to be solid by then.

Results go to `godot-changes-<date>-<time>.csv`, with the same columns as the engine's file. `touches` can't be compared: Godot counts blocked physics steps, at 60 a second, and the engine counts frames.

The collision columns hold the time spent on the main thread. Godot's physics thread works beside it, so its own work only shows in the frame times.

Options: `--mode=all|still,normal,worst,stats,atonce,break,arrival`, `--shot=0|1|2` (one camera), `--runs=`, `--seconds=`, `--out=<folder>`, `--pictures=<folder>`, `--at=<second of the picture>`, `--size=<width>x<height>`, `--no-warmup`, `--quit`. Without the warm-up, or with a shorter run, the result is marked NOT VALID.

### How Godot is given its best chance

- **Pieces, stats and looks** live in tables on the graphics card. A change rewrites one row. Nothing is rebuilt.
- **Each frame lists what is visible** once, and every group of pieces, ground and characters draws from that list.
- **The ground** is changed and meshed on its own thread, using all cores. The frame only takes over finished meshes.
- **Collision** uses Jolt, on Godot's separate physics thread, for everything within 40 m of the player. Building ground collision there took the slowest physics steps from about 1.2 ms to 0.15 ms on the cloud machine.
- **New body parts** are drawn with the same groups and poses as the bodies they belong to.

The two physics settings in `project.godot` also apply to the first test, which uses no physics.

### What it leaves out

- Characters don't react to walls or holes in their path. They stand on the changed ground.
- The server, saving and network traffic have their own test.
- Pieces, new body parts and dust are placeholder shapes.
