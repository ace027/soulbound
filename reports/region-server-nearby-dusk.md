# Region server timing

One region, updated 20 times a second in real time, with 1,000 skills. Bots play over a local network connection with 40 ms delay each way, give or take 10 ms, and 1% of packets lost each way.
5 seeds per row, 60 s of warm-up and 300 s measured (6,000 updates). Numbers are the median run, with the worst run in brackets. Processor: Intel(R) Xeon(R) Processor @ 2.10GHz, two cores for the server and two for the bots.

Parts: ground `field`, nearby updates `changes`, saving `none`. `none` and `field` are stand-ins, so this is not a pass or fail for the plan yet.

## Against the plan's limits

| Crowd | Memory setting | 99% of updates within (limit 25 ms) | Slowest update (limit 100 ms) | 99% of results sent within (limit 100 ms) | Data per player (limit 60 kB/s) | Correct in every run |
|---|---|---|---|---|---|---|
| dusk, 400 players | default | 10.1 ms (10.7 ms) | 58.9 ms (63.0 ms) | 55 ms (56 ms) | 13.8 kB (13.8 kB) | yes |
| dusk, 400 players | 400000 | 10.5 ms (11.0 ms) | 18.0 ms (23.9 ms) | 56 ms (56 ms) | 13.8 kB (13.8 kB) | yes |

Correct means: every stat matches a recount from the action log, a replay of the log ends with the same world, and every action got exactly one result.

## Processor and memory for one region

| Crowd | Memory setting | Typical update | Cores used | Memory in use | New memory a second | Clean-ups (small, medium, full) | Total clean-up pause |
|---|---|---|---|---|---|---|---|
| dusk, 400 players | default | 6.3 ms (6.4 ms) | 0.17 (0.17) | 201 MB (203 MB) | 1.56 MB (1.56 MB) | 2, 2, 1 | 108 ms (123 ms) |
| dusk, 400 players | 400000 | 6.6 ms (6.7 ms) | 0.17 (0.18) | 80 MB (81 MB) | 1.56 MB (1.56 MB) | 74, 43, 1 | 92 ms (99 ms) |

Medium and full clean-ups are counted once each.

## Where the time goes

99% of updates spend at most this many milliseconds in each part (median run).

| Crowd | Memory setting | Receive | Creatures | Squads | Move | Combat | Stats | WorldChanges | Saving | Nearby | Sending | Log |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| dusk, 400 players | default | 0.08 | 0.09 | 0.11 | 0.46 | 0.39 | 0.71 | 0.00 | 0.00 | 3.33 | 5.43 | 0.03 |
| dusk, 400 players | 400000 | 0.09 | 0.10 | 0.13 | 0.49 | 0.43 | 0.82 | 0.00 | 0.00 | 3.61 | 5.82 | 0.03 |

## The slowest update of every run

| Crowd | Memory setting | Seed | Time | Longest part | Memory clean-up in it | Updates over 25 ms |
|---|---|---|---|---|---|---|
| dusk, 400 players | default | 1 | 56.0 ms | Combat, 51.1 ms | 50.8 ms | 2 |
| dusk, 400 players | default | 2 | 55.8 ms | Nearby, 51.8 ms | 49.4 ms | 2 |
| dusk, 400 players | default | 3 | 58.9 ms | Stats, 53.2 ms | 52.7 ms | 2 |
| dusk, 400 players | default | 4 | 60.2 ms | Stats, 55.2 ms | 54.7 ms | 2 |
| dusk, 400 players | default | 5 | 63.0 ms | Nearby, 59.5 ms | 57.6 ms | 2 |
| dusk, 400 players | 400000 | 1 | 23.9 ms | Nearby, 7.5 ms | 0.0 ms | 0 |
| dusk, 400 players | 400000 | 2 | 17.3 ms | Sending, 11.8 ms | 0.0 ms | 0 |
| dusk, 400 players | 400000 | 3 | 14.6 ms | Sending, 9.0 ms | 0.0 ms | 0 |
| dusk, 400 players | 400000 | 4 | 18.0 ms | Sending, 10.0 ms | 0.0 ms | 0 |
| dusk, 400 players | 400000 | 5 | 19.8 ms | Sending, 11.0 ms | 0.0 ms | 0 |

## The load that was played

Per second, median run, with the plan's number in brackets.

| Crowd | Memory setting | Player hits | Squad hits | Creature hits | Stat changes | Actions that change the world | Falls | Permanent gains to save |
|---|---|---|---|---|---|---|---|---|
| dusk, 400 players | default | 1,998 (2,000) | 240 (240) | 62 (67) | 6,597 (6,613) | 40 (40) | 480 | 74.5 |
| dusk, 400 players | 400000 | 1,997 (2,000) | 240 (240) | 62 (67) | 6,597 (6,613) | 40 (40) | 479 | 74.3 |

## Permanent gains to save

Per second in the first and in the last measured minute, median run.

| Crowd | Memory setting | Level | Skill | Evolution | Death |
|---|---|---|---|---|---|
| dusk, 400 players | default | 0.5 to 0.1 | 87.8 to 0.8 | 0.0 to 0.0 | 9.5 to 9.7 |
| dusk, 400 players | 400000 | 0.5 to 0.1 | 87.6 to 0.8 | 0.0 to 0.0 | 9.5 to 9.8 |

## What players see around them

A picture is one complete nearby update. The player's side checks every picture against a number the server sends with it, and one that differs makes the run not correct.

| Crowd | Memory setting | Fighters in view | Hits seen a second | Updates that gave a picture | The same, for the worst-off player | Longest wait for a new picture |
|---|---|---|---|---|---|---|
| dusk, 400 players | default | 148 | 455 | 99.0% | 98.5% | 200 ms (200 ms) |
| dusk, 400 players | 400000 | 148 | 455 | 99.0% | 98.5% | 200 ms (200 ms) |

## Every attempt

| Crowd | Memory setting | Set | Most processor time others took | Latest turn of a bot | Used |
|---|---|---|---|---|---|
| dusk, 400 players | default | 1 | 0.15% | 66 ms | yes |
| dusk, 400 players | 400000 | 1 | 0.11% | 64 ms | yes |

A bot's turn comes every 50 ms. A turn that is much later than that means the bots, not the server, were slow. The start of the run, when the bots are still warming up, counts too.
