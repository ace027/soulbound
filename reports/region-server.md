# Region server timing

One region, updated 20 times a second in real time, with 1,000 skills. Bots play over a local network connection with 40 ms delay each way, give or take 10 ms, and 1% of packets lost each way.
1 seed per row, 60 s of warm-up and 300 s measured (6,000 updates). Numbers are the median run, with the worst run in brackets. Processor: Intel(R) Xeon(R) Processor @ 2.10GHz, two cores for the server and two for the bots.

Parts: ground `field`, nearby updates `none`, saving `none`. `none` and `field` are stand-ins, so this is not a pass or fail for the plan yet.

## Against the plan's limits

| Crowd | Memory setting | 99% of updates within (limit 25 ms) | Slowest update (limit 100 ms) | 99% of results sent within (limit 100 ms) | Data per player (limit 60 kB/s) | Correct in every run |
|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 0.9 ms (0.9 ms) | 9.6 ms (9.6 ms) | 50 ms (50 ms) | 1.1 kB (1.1 kB) | yes |
| battle, 145 players | 400000 | 2.1 ms (2.1 ms) | 5.5 ms (5.5 ms) | 50 ms (50 ms) | 1.1 kB (1.1 kB) | yes |
| dusk, 400 players | 400000 | 4.9 ms (4.9 ms) | 7.7 ms (7.7 ms) | 52 ms (52 ms) | 1.1 kB (1.1 kB) | yes |

Correct means: every stat matches a recount from the action log, a replay of the log ends with the same world, and every action got exactly one result.

## Processor and memory for one region

| Crowd | Memory setting | Typical update | Cores used | Memory in use | New memory a second | Clean-ups (small, medium, full) | Total clean-up pause |
|---|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 0.5 ms (0.5 ms) | 0.03 (0.03) | 63 MB (63 MB) | 0.03 MB (0.03 MB) | 1, 1, 1 | 20 ms (20 ms) |
| battle, 145 players | 400000 | 1.0 ms (1.0 ms) | 0.05 (0.05) | 67 MB (67 MB) | 0.15 MB (0.15 MB) | 3, 8, 1 | 18 ms (18 ms) |
| dusk, 400 players | 400000 | 2.6 ms (2.6 ms) | 0.09 (0.09) | 80 MB (80 MB) | 0.58 MB (0.58 MB) | 32, 11, 0 | 48 ms (48 ms) |

Medium and full clean-ups are counted once each.

## Where the time goes

99% of updates spend at most this many milliseconds in each part (median run).

| Crowd | Memory setting | Receive | Creatures | Squads | Move | Combat | Stats | WorldChanges | Saving | Sending | Log |
|---|---|---|---|---|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 0.01 | 0.02 | 0.00 | 0.24 | 0.04 | 0.16 | 0.00 | 0.00 | 0.53 | 0.00 |
| battle, 145 players | 400000 | 0.03 | 0.03 | 0.03 | 0.23 | 0.12 | 0.29 | 0.00 | 0.00 | 1.37 | 0.01 |
| dusk, 400 players | 400000 | 0.07 | 0.09 | 0.10 | 0.38 | 0.36 | 0.63 | 0.00 | 0.00 | 3.41 | 0.03 |

## The slowest update of every run

| Crowd | Memory setting | Seed | Time | Longest part | Memory clean-up in it | Updates over 25 ms |
|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 1 | 9.6 ms | Stats, 9.2 ms | 8.9 ms | 0 |
| battle, 145 players | 400000 | 1 | 5.5 ms | Sending, 5.1 ms | 0.0 ms | 0 |
| dusk, 400 players | 400000 | 1 | 7.7 ms | Squads, 5.0 ms | 0.0 ms | 0 |

## The load that was played

Per second, median run, with the plan's number in brackets.

| Crowd | Memory setting | Player hits | Squad hits | Creature hits | Stat changes | Actions that change the world | Falls | Permanent gains to save |
|---|---|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 33 (32) | 0 (0) | 65 (67) | 228 (231) | 2 (2) | 5 | 19.1 |
| battle, 145 players | 400000 | 410 (432) | 48 (48) | 65 (67) | 1,457 (1,527) | 40 (40) | 113 | 33.9 |
| dusk, 400 players | 400000 | 1,997 (2,000) | 240 (240) | 62 (67) | 6,596 (6,613) | 40 (40) | 479 | 74.2 |

## Permanent gains to save

Per second in the first and in the last measured minute, median run.

| Crowd | Memory setting | Level | Skill | Evolution | Death |
|---|---|---|---|---|---|
| normal, 65 players | 400000 | 0.1 to 0.0 | 30.8 to 1.9 | 0.0 to 0.0 | 0.0 to 0.0 |
| battle, 145 players | 400000 | 0.1 to 0.0 | 48.1 to 2.0 | 0.0 to 0.0 | 2.2 to 2.3 |
| dusk, 400 players | 400000 | 0.5 to 0.1 | 87.3 to 0.7 | 0.0 to 0.0 | 9.7 to 9.4 |

## Every attempt

| Crowd | Memory setting | Set | Most processor time others took | Latest turn of a bot | Used |
|---|---|---|---|---|---|
| normal, 65 players | 400000 | 1 | 0.04% | 23 ms | yes |
| battle, 145 players | 400000 | 1 | 0.05% | 22 ms | yes |
| dusk, 400 players | 400000 | 1 | 0.05% | 23 ms | yes |

A bot's turn comes every 50 ms. A turn that is much later than that means the bots, not the server, were slow. The start of the run, when the bots are still warming up, counts too.
