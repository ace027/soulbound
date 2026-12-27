# Region server timing

One region, updated 20 times a second in real time, with 1,000 skills. Bots play over a local network connection with 40 ms delay each way, give or take 10 ms, and 1% of packets lost each way.
1 seed per row, 60 s of warm-up and 300 s measured (6,000 updates). Numbers are the median run, with the worst run in brackets. Processor: Intel(R) Xeon(R) Processor @ 2.10GHz, two cores for the server and two for the bots.

Parts: ground `field`, nearby updates `changes`, saving `none`. `none` and `field` are stand-ins, so this is not a pass or fail for the plan yet.

## Against the plan's limits

| Crowd | Memory setting | 99% of updates within (limit 25 ms) | Slowest update (limit 100 ms) | 99% of results sent within (limit 100 ms) | Data per player (limit 60 kB/s) | Correct in every run |
|---|---|---|---|---|---|---|
| normal, 65 players | default | 1.5 ms (1.5 ms) | 2.7 ms (2.7 ms) | 50 ms (50 ms) | 2.4 kB (2.4 kB) | yes |
| normal, 65 players | 400000 | 1.5 ms (1.5 ms) | 2.9 ms (2.9 ms) | 50 ms (50 ms) | 2.4 kB (2.4 kB) | yes |
| battle, 145 players | default | 3.3 ms (3.3 ms) | 48.4 ms (48.4 ms) | 51 ms (51 ms) | 7.7 kB (7.7 kB) | yes |
| battle, 145 players | 400000 | 3.6 ms (3.6 ms) | 5.9 ms (5.9 ms) | 51 ms (51 ms) | 7.8 kB (7.8 kB) | yes |

Correct means: every stat matches a recount from the action log, a replay of the log ends with the same world, and every action got exactly one result.

## Processor and memory for one region

| Crowd | Memory setting | Typical update | Cores used | Memory in use | New memory a second | Clean-ups (small, medium, full) | Total clean-up pause |
|---|---|---|---|---|---|---|---|
| normal, 65 players | default | 0.9 ms (0.9 ms) | 0.03 (0.03) | 130 MB (130 MB) | 0.19 MB (0.19 MB) | 0, 0, 0 | 0 ms (0 ms) |
| normal, 65 players | 400000 | 0.7 ms (0.7 ms) | 0.03 (0.03) | 68 MB (68 MB) | 0.19 MB (0.19 MB) | 11, 3, 0 | 16 ms (16 ms) |
| battle, 145 players | default | 1.9 ms (1.9 ms) | 0.06 (0.06) | 193 MB (193 MB) | 0.51 MB (0.51 MB) | 0, 1, 0 | 46 ms (46 ms) |
| battle, 145 players | 400000 | 2.1 ms (2.1 ms) | 0.06 (0.06) | 70 MB (70 MB) | 0.51 MB (0.51 MB) | 1, 38, 0 | 42 ms (42 ms) |

Medium and full clean-ups are counted once each.

## Where the time goes

99% of updates spend at most this many milliseconds in each part (median run).

| Crowd | Memory setting | Receive | Creatures | Squads | Move | Combat | Stats | WorldChanges | Saving | Nearby | Sending | Log |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| normal, 65 players | default | 0.01 | 0.03 | 0.00 | 0.23 | 0.07 | 0.21 | 0.00 | 0.00 | 0.27 | 0.85 | 0.00 |
| normal, 65 players | 400000 | 0.04 | 0.04 | 0.00 | 0.24 | 0.06 | 0.17 | 0.00 | 0.00 | 0.23 | 0.84 | 0.03 |
| battle, 145 players | default | 0.03 | 0.03 | 0.03 | 0.27 | 0.13 | 0.31 | 0.00 | 0.00 | 0.76 | 2.06 | 0.01 |
| battle, 145 players | 400000 | 0.03 | 0.03 | 0.03 | 0.25 | 0.13 | 0.31 | 0.00 | 0.00 | 0.81 | 2.16 | 0.01 |

## The slowest update of every run

| Crowd | Memory setting | Seed | Time | Longest part | Memory clean-up in it | Updates over 25 ms |
|---|---|---|---|---|---|---|
| normal, 65 players | default | 1 | 2.7 ms | Move, 0.6 ms | 0.0 ms | 0 |
| normal, 65 players | 400000 | 1 | 2.9 ms | Sending, 1.9 ms | 0.0 ms | 0 |
| battle, 145 players | default | 1 | 48.4 ms | Stats, 46.6 ms | 46.3 ms | 1 |
| battle, 145 players | 400000 | 1 | 5.9 ms | Sending, 2.5 ms | 1.9 ms | 0 |

## The load that was played

Per second, median run, with the plan's number in brackets.

| Crowd | Memory setting | Player hits | Squad hits | Creature hits | Stat changes | Actions that change the world | Falls | Permanent gains to save |
|---|---|---|---|---|---|---|---|---|
| normal, 65 players | default | 33 (32) | 0 (0) | 65 (67) | 228 (231) | 2 (2) | 5 | 19.1 |
| normal, 65 players | 400000 | 33 (32) | 0 (0) | 65 (67) | 228 (231) | 2 (2) | 5 | 19.0 |
| battle, 145 players | default | 414 (432) | 48 (48) | 65 (67) | 1,467 (1,527) | 40 (40) | 114 | 33.9 |
| battle, 145 players | 400000 | 417 (432) | 48 (48) | 65 (67) | 1,477 (1,527) | 40 (40) | 115 | 34.0 |

## Permanent gains to save

Per second in the first and in the last measured minute, median run.

| Crowd | Memory setting | Level | Skill | Evolution | Death |
|---|---|---|---|---|---|
| normal, 65 players | default | 0.1 to 0.0 | 30.5 to 2.4 | 0.0 to 0.0 | 0.0 to 0.0 |
| normal, 65 players | 400000 | 0.1 to 0.0 | 30.6 to 2.1 | 0.0 to 0.0 | 0.0 to 0.0 |
| battle, 145 players | default | 0.1 to 0.0 | 47.7 to 2.1 | 0.0 to 0.0 | 2.1 to 2.2 |
| battle, 145 players | 400000 | 0.1 to 0.0 | 47.6 to 1.7 | 0.0 to 0.0 | 2.1 to 2.4 |

## What players see around them

A picture is one complete nearby update. The player's side checks every picture against a number the server sends with it, and one that differs makes the run not correct.

| Crowd | Memory setting | Fighters in view | Hits seen a second | Updates that gave a picture | The same, for the worst-off player | Longest wait for a new picture |
|---|---|---|---|---|---|---|
| normal, 65 players | default | 14 | 7 | 99.0% | 98.8% | 200 ms (200 ms) |
| normal, 65 players | 400000 | 14 | 7 | 99.0% | 98.8% | 200 ms (200 ms) |
| battle, 145 players | default | 76 | 239 | 99.0% | 98.7% | 200 ms (200 ms) |
| battle, 145 players | 400000 | 76 | 240 | 99.0% | 98.7% | 200 ms (200 ms) |

## Every attempt

| Crowd | Memory setting | Set | Most processor time others took | Latest turn of a bot | Used |
|---|---|---|---|---|---|
| normal, 65 players | default | 1 | 0.03% | 22 ms | yes |
| normal, 65 players | 400000 | 1 | 0.02% | 24 ms | yes |
| battle, 145 players | default | 1 | 0.03% | 28 ms | yes |
| battle, 145 players | 400000 | 1 | 0.05% | 22 ms | yes |

A bot's turn comes every 50 ms. A turn that is much later than that means the bots, not the server, were slow. The start of the run, when the bots are still warming up, counts too.
