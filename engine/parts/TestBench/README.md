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

## The changing-world test

`--changes` plays the same battle beside a settlement that players break, build and dig up, while everyone's stats change. The [test plan](https://claude.ai/artifact/FdDxqZAjwYC4DqVbCokQ7o) has the pass rule, and [`client/world-changes`](../../../client/world-changes/README.md) the list of changes, shared with Godot. The engine's own report only holds numbers. [Scoring](#run-and-score-both) takes Godot's too.

```
SoulboundEngine.exe --changes                                                  the whole test, about 20 minutes
dotnet run --project src/Soulbound.Engine.App -- --changes --scenario=worstcase --shot=1 --at=9      look at one moment
dotnet run --project src/Soulbound.Engine.App -- --changes --mode=scored --scenario=normal --shot=0  measure one shot
```

| Round | Shots | Seconds measured |
|---|---|---|
| Five times: still, normal and worst case, then everything falling at once | All three cameras, the last one pulled back | 15, the last one 5 |
| Once: only stats | All three cameras | 15 |
| Once: built and broken five times | Pulled back | 30.5 |
| Once: arriving at a changed settlement | Pulled back | 5 |

Agreed with the Godot version, so the numbers compare:

- **Warm-up:** the world's thread plays the whole worst case five times on throwaway worlds, then each camera has one unmeasured shot. Otherwise .NET still compiles code during the first runs.
- **Every shot** starts the battle at 14 s beside an untouched settlement and settles for 1.5 s. The changes start with the shot.
- **A change's time** runs from the moment it is due until the frame that shows it is handed to the driver, with its collision ready. Each piece, ground change and character counts as one.
- **Collision:** each frame asks what a capsule (0.35 m wide each way, 1.8 m high) touches between the followed player's last place and the new one. It is only counted, so nobody walks differently. Godot can only ask in its physics step, 60 times a second.
- **Memory** is the program's private memory after collecting garbage, at the start and end of the build and break run. That pause is in the run's own frame times, so don't judge those. Only judge memory after the warm-up, because the first frames of a program always take more.
- **The end of every shot** is checked: what the parts' buffers hold must match the shared library's world. The report prints the fingerprints of the list and the world, and Godot must print the same.

Files are named `engine-changes-…`. The first one, `.csv`, has the columns both programs share.

### Run and score both

`engine/tools/run-changes.cmd` runs Godot, the engine and Godot's pictures, then scores them. It takes about 35 minutes and expects this folder:

```
SoulboundChangingWorld/
  run-changes.cmd    with Windows line ends
  Godot/             the Windows export of client/stress-test
  Engine/            the engine's Windows build
```

The answer is in `results/answer.txt`. The pictures of both programs have the same names, and a person has to compare them. The script stops if `results` already exists. To score a folder again: `SoulboundEngine.exe --score=path\to\results`.

The rule is the plan's. Its limits are constants at the top of `ChangeScore.cs`. How it is read where the plan leaves room:

- **Cost of change** is worked out in each round, from the changing run and the still run of that round. The score uses the median of the five.
- **Everything falls** counts for the longest frame and the 2 seconds. It isn't part of "clearly better", which the plan bases on the worst case.
- **Memory** is the program's private memory. Graphics memory is shown but not judged. A run without the warm-up is never scored.
- **A still run with a frame over 33 ms** in either program makes both play that camera's whole set again, about 10 more minutes. Only the second set counts, and the answer shows what the first one said. There is no third.
- **Collision** and `touches` are never compared, because the programs count them differently.

Any run that is too short, incomplete, drawn without a graphics card, interrupted by another window or played with other changes is NOT VALID.

## The same battle as Godot

The tests compile the Godot test's own scripts and compare: every position, turn, action and spell for 50 seconds, every pose, every vertex, every pixel of the surface patterns, and the way a run's numbers are worked out. If someone changes the battle there, the tests fail until this part follows.

Two things differ on purpose:

- **Spells and actions** start at the exact moment of the server's update, not at the next frame. That is less than a frame of difference, and it makes every frame repeatable.
- **Soldiers** ease between standing and running at the players' pace, 1/6 of a second. Godot uses 0.15.
