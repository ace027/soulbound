# World changes

The shared part of the [changing-world test](https://claude.ai/artifact/FdDxqZAjwYC4DqVbCokQ7o), which compares tuned Godot with the custom engine while a settlement, its ground and its fighters change. Both programs use this library, so they play the same changes, draw the same shapes and must end with the same world. It needs no engine and no packages.

**Every rate and size here is a test assumption, not a game rule.** The code draws nothing itself.

## Use it

```csharp
var changes = ChangeList.Make(Scenario.WorstCase, seconds: 16.5f);   // before the run, so making it isn't measured
var world = new World(changes.Town);
var touched = new Touched();

// During the run, when update n's time has come (update n is due n / 20 seconds in):
world.Apply(changes.Updates[n], touched);    // then redraw only what is in touched, and clear it

// At the end:
var shown = new ShownWorld(world);           // fill it from your own buffers, not from world
foreach (string problem in shown.Problems()) ...
```

Print `changes.Fingerprint()` and `world.Fingerprint()` in the report. Both programs must print the same two.

| Scenario | Town | What happens |
|---|---|---|
| `Still` | 20,000 pieces | Nothing. The worst case is compared with it |
| `Normal` | 6,000 | 6 pieces, half a ground change and 80 character updates a second. One evolution every 10 seconds |
| `WorstCase` | 20,000 | 120 pieces, 10 ground changes and 560 character updates a second. 2 evolutions a second |
| `StatsOnly` | 20,000 | Only the character updates of the worst case. Reported, not scored |
| `AllAtOnce` | 20,000 | The whole town falls in one update after 2 seconds |
| `BuildAndBreak` | 20,000 | The town falls and is rebuilt five times, 3 seconds apart, for the memory check. Give it at least 32 seconds |

`ChangeList.Arrival()` gives a town after a minute of the worst case, for timing a player who arrives there.

## Rules for both programs

- **Start every shot from an untouched world**, so all shots play the same changes.
- **Don't look ahead.** A program may use an update only once its time has come. It may load all models and the untouched town before the run.
- **Apply changes in their order.** One piece can change twice in one update.
- **Take your own way to draw.** Threads, batches and graphics card work are all allowed. The ground may be meshed differently from `GroundMesher` if it looks the same.
- **Detail levels:** `PieceModels.LevelAt` gives the coarsest level allowed at a distance. Finer is always allowed.
- **Shadows:** pieces, rubble, ground and new body parts cast them. Dust doesn't.

## The world

Metres, Y up, right-handed, front faces clockwise and colors in sRGB, as in the first speed test. The town's front wall stands at Z = 18 m, right behind the battle, and the town reaches back from there. Leave out trees and rocks inside `Town.Bounds`, and grass under buildings (`Town.Structures`).

- **Pieces** have an id that never changes. The last 48 ids are for walls raised by skills and start empty. Broken pieces become rubble where they stood. Buildings come down from the top and go up from the bottom, so nothing hangs in the air.
- **Ground** is a grid of samples half a metre apart, in chunks of 8 m, so it can hold tunnels. Only changed chunks are stored. The rest is flat at height 0. `StandHeight` says where feet go and `HasGrass` where grass still grows.
- **Look map:** one number for each square metre. Blend the ground's color towards (0.40, 0.32, 0.20) at -100 and (0.20, 0.60, 0.12) at 100, smoothly between squares. Ground more than 0.15 m from height 0 is bare earth, (0.42, 0.31, 0.20).
- **Collision** follows character 0, the player the first camera follows, within 40 m. They walk through the battlefield where walls are raised and holes are dug.
- **Characters** are the 560 of the first test, in its order, players first. Everyone starts looking as they did there. `AuraScale` and the nameplate's stage are for players only. `Scale`, `Color` and `PartModels` are for everyone, soldiers' stand-ins included.
- **Dust:** `DustCloud.Puff` places every puff from its age.

## Tests

`tests/Soulbound.WorldChanges.Tests` runs with the repository's `dotnet test`. It pins the fingerprints of the lists and worlds. If they change, results from before can't be compared with later ones.
