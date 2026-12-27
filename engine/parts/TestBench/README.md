# Test bench

Plays the Godot stress test's battle to the engine, records every frame and scores the result by the [experiment plan](https://claude.ai/artifact/5GU9xac9xwXZ1NT3wwAsYF). It draws nothing itself.

## Run the test

```
SoulboundEngine.exe --godot=path\to\tuned-godot.csv
```

It takes about eight minutes. Leave the PC alone and close other heavy programs. Esc quits without a report. Run the tuned Godot test first, so its report can be given to `--godot`. That file holds the original and the tuned version, and each counts as a rival. The Godot run from 2026-12-26 is always compared too.

The `results` folder beside the program then holds:

| File | Holds |
|---|---|
| `engine-test-….txt` | The answer, both speed tests shot by shot, and where the time goes |
| `engine-test-….csv` | One line for each run, with the Godot report's columns |
| `engine-test-…-frames.csv` | One line for each frame, to find out what made a slow one slow |
| `engine-test-…-pictures` | Six pictures, taken at the same moments as the Godot test's `--pictures` |

The rounds are Godot's: a warm-up, then five runs of three shots in both modes, taking turns, then one run each of the four cost checks. The pictures come last, because saving one is slow.

## Run Godot and the engine together

`engine/tools/run-both.cmd` runs the Godot test, takes its pictures, then runs the engine and scores it against that same Godot run. It takes about 25 minutes. It expects this folder:

```
SoulboundSpeedTest/
  run-both.cmd
  Godot/    the Windows export of client/stress-test
  Engine/   the engine's Windows build
```

Everything lands in `results`. The script stops if that folder already exists, so old and new numbers never mix.

## How it decides

1. **Everyone animated:** the average and the slowest 1% are both at 60 FPS or more in every shot.
2. **As designed:** the slowest 1% is at least 25% faster than the best Godot report in every shot, and the engine's worst run beats that report's best run. Both are read as the slowest 1%, and the best report is picked for each shot.
3. **Same picture:** a person compares the pictures.

The report also says if a Godot version passes the first test itself, because the plan stops the experiment then.

Numbers are the median of the five runs. The result is NOT VALID without a graphics card, with a stand-in part, with another crowd, picture size or a short run, on a made-up clock (`--headless`, `--step`), or if another window took over.

Don't compare triangle counts with Godot's: each picks its own detail levels. The report compares bodies, stand-ins and spells instead.

## Look at one shot

```
dotnet run --project src/Soulbound.Engine.App -- --headless --frames=30 --shot=1 --picture=out/picture.png
```

`--shot` is 0 in the fight, 1 pulled back or 2 war view. Add `--at=SECONDS` for another moment, or `--everyone`, `--no-spells`, `--no-people`, `--no-shadows`, `--no-outlines`. A wrong option prints the full list.

## The same battle as Godot

The tests compile the Godot test's own scripts and compare: every position, turn, action and spell for 50 seconds, every pose, every vertex, every pixel of the surface patterns, and the way a run's numbers are worked out. If someone changes the battle there, the tests fail until this part follows.

Two things differ on purpose:

- **Spells and actions** start at the exact moment of the server's update, not at the next frame. That is less than a frame of difference, and it makes every frame repeatable.
- **Soldiers** ease between standing and running at the players' pace, 1/6 of a second. Godot uses 0.15.
