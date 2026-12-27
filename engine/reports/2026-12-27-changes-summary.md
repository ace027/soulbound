# Changing world: Godot and the engine, 2026-12-27

One session on Dyllan's PC: RTX 2070 SUPER, Ryzen 7 2700X, 64 GB, Windows. Both programs played the same siege while players broke, built and dug up a town of 20,000 pieces and everyone's stats changed. Five runs of 15 seconds a shot at 1920 x 1080. No run lost focus and none had to be repeated.

**Both keep up, and the engine is not clearly better.** By the [approved plan](https://claude.ai/artifact/FdDxqZAjwYC4DqVbCokQ7o), a changing world alone is then no reason to move the game off Godot. The engine still continues alongside.

Worst case, median of five runs, Godot / engine:

| Shot | Average FPS | Slowest 1% of frames | Longest frame | 99% of changes within | Cost of change |
|---|---|---|---|---|---|
| In the fight | 260 / 311 | 4.58 / 3.85 ms | 4.9 / 4.8 ms | 24.8 / 12.7 ms | 0.10 / 0.27 ms |
| Pulled back | 234 / 319 | 4.71 / 3.58 ms | 5.1 / 5.1 ms | 25.6 / 12.1 ms | 0.14 / 0.25 ms |
| War view | 286 / 385 | 3.81 / 3.01 ms | 5.5 / 4.2 ms | 23.8 / 10.7 ms | 0.09 / 0.21 ms |
| Limit | | 16.7 ms | 33 ms | 100 ms | |

The table shows medians. The longest frame in any single worst-case run was 22.8 ms, in one Godot run (pulled back, run 4), still within the 33 ms limit.

- **The whole town falling at once:** complete after 25 ms in Godot and 8 ms in the engine. The limit is 2 seconds.
- **Memory after five rounds of building and breaking:** +0.1% in Godot and no change in the engine. The limit is 5%.
- **The final world** was right in all 55 shots of each program.

## What it means

- The engine is faster overall, by 0.7 to 1.1 ms on the slowest 1% of frames, but it was already that much faster in the still world. Changes add almost nothing to either program.
- "Clearly better" needs the engine to save at least 1 ms on the cost of change. Godot's whole cost is about 0.1 ms, so there was nothing to win here.

## Reported, not scored (one run each, so weak evidence)

- **Arriving at an already changed settlement:** complete after 87 ms in Godot and 42 ms in the engine. Godot's longest frame was 38.3 ms, a visible hitch and over the 33 ms limit of the scored shots. The engine's was 5.2 ms.
- **Only stats changing:** at most 0.09 ms more on the slowest 1% in either program.
- **Build and break** had one frame of about 48 ms in both. That run stops to collect garbage and read its memory, so don't judge its frames.

## The pictures

Claude compared the six pairs. Town, rubble, craters, raised walls, withered ground, soldiers and banners are there in both. Two differences:

- In one pair the spells have other colors. Godot hands out colors in turn and doesn't start over between shots, so its second shot begins at another color. The spells are the same.
- Spell trails look thinner or partly missing in Godot, in at least four of the six pairs: "In the fight" at 9 s, "Pulled back" at 16 s, and both pictures of the whole town falling. The bolts themselves are there. The cause isn't known. The code shows one difference, at landing, but it goes the other way: Godot lets a trail fade out after its bolt lands (`spell_sparks.gdshader`), while the engine stops drawing it at once (`Spells.cs`). So it doesn't explain thin trails behind bolts still in the air.

The result stands. The trails come from the first speed test's effects and are the same in the still run, so they mostly cancel out of the cost of change. Godot also passes the 16.7 ms limit with about 12 ms to spare. The engine shows fuller trails behind flying bolts, so thin trails don't flatter its times.

## What to be careful about

- One PC and one session, with placeholder shapes and assumed rates of change.
- The server's side is not in it: deciding, saving and sending changes, and finding paths. It costs the same with either program and has its own test.
- Triangles, collision times and `touches` can't be compared between the programs.

Every run is in `2026-12-27-changes-godot.csv` and `2026-12-27-changes-engine.csv`. The scorer's full text is `2026-12-27-changes-answer.txt`.
