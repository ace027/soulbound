# Godot stress test

Decides whether Godot 4 stays as the client engine. It draws the largest battle the design allows, 80 players and 48 ten-soldier squads (560 characters) with spell effects, and records every frame. The target is 60 FPS at 1920 x 1080 on a mid-range PC.

It is a throwaway test, not the start of the game client. No game rules are in it.

## Run it on Windows

1. Unzip the Windows build into a folder and close other heavy programs.
2. Run `SoulboundStressTest.exe` and leave the PC alone for about seven minutes. Esc quits.
3. The answer appears on screen. The full report is saved in the `results` folder next to the program.

The build is not signed, so Windows may show a warning the first time.

## What it measures

Three camera shots: in the fight, pulled back, and the high war view. Each is played five times in two modes, which take turns:

- **As designed.** All 80 players have full animated bodies. Soldiers within about 30 m do too, up to 100 of them, and the rest are simple stand-ins, as the Scale section of the spec says.
- **Worst case.** All 560 characters have full animated bodies. This shows how much room there is.

Then one run each without spells, without shadows, without outlines, and with an empty field shows what costs the most. One run is a hint, not evidence.

## How it decides

Only the as-designed mode counts, using the median of the five runs for each shot.

| Result | Meaning |
|---|---|
| PASS | Every shot averages 60 FPS, and so does its slowest 1% of frames |
| PASS ON AVERAGE, WITH DIPS | Every shot averages 60 FPS, but the slowest 1% of frames fall below |
| MISS | At least one shot averages below 60 FPS |
| NOT VALID | The run can't answer the question: no graphics card, a smaller crowd, a short run, or another window took over |

## What it assumes

There is no game art yet, so bodies are generated in code at a typical size: about 22,000 triangles, 53 bones and five parts for a player, and about 5,800 triangles and 25 bones for a near soldier. Every player casts or attacks about every two seconds. These are guesses. Heavier final art would lower the frame rate.

The test leaves out things the real client will add: physics, sound, menus, real network traffic, bigger scenery and final textures. A pass means Godot can carry the crowd, not that the finished game will run at 60 FPS.

Movement comes from a fixed seed at 20 updates a second, standing in for the server.

## Build it

Needs Godot 4.8 (.NET version), its export templates, and the .NET 10 SDK, which Godot 4.8 requires. The rest of the repository stays on .NET 8 and doesn't include this folder.

```
godot --headless --path . --export-release Windows
```

Options go after `--`: `--players=`, `--squads=`, `--runs=`, `--seconds=`, `--mode=designed|worst|costs|all`, `--out=<folder>`, `--pictures=<folder>`, `--no-warmup`, `--quit`. Changing the crowd or shortening the run marks the result NOT VALID.
