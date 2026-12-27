# Region server timing

One region, updated 20 times a second in real time, with 1,000 skills. Bots play over a local network connection with 40 ms delay each way, give or take 10 ms, and 1% of packets lost each way.
3 seeds per row, 60 s of warm-up and 300 s measured (6,000 updates). Numbers are the median run, with the worst run in brackets. Processor: Intel(R) Xeon(R) Processor @ 2.30GHz, two cores for the server and two for the bots.

Parts: ground `settlements`, nearby updates `none`, saving `none`. `none` and `field` are stand-ins, so this is not a pass or fail for the plan yet.

## Against the plan's limits

| Crowd | Memory setting | 99% of updates within (limit 25 ms) | Slowest update (limit 100 ms) | 99% of results sent within (limit 100 ms) | Data per player (limit 60 kB/s) | Correct in every run |
|---|---|---|---|---|---|---|
| dusk, 400 players | default | 4.7 ms (6.0 ms) | 98.8 ms (124.5 ms) | 52 ms (52 ms) | 1.5 kB (1.5 kB) | yes |
| dusk, 400 players | 400000 | 4.2 ms (6.2 ms) | 11.4 ms (12.5 ms) | 52 ms (52 ms) | 1.5 kB (1.5 kB) | yes |

Correct means: every stat matches a recount from the action log, a replay of the log ends with the same world, and every action got exactly one result.

## Processor and memory for one region

| Crowd | Memory setting | Typical update | Cores used | Memory in use | New memory a second | Clean-ups (small, medium, full) | Total clean-up pause |
|---|---|---|---|---|---|---|---|
| dusk, 400 players | default | 2.6 ms (2.9 ms) | 0.08 (0.09) | 318 MB (319 MB) | 0.87 MB (0.87 MB) | 0, 1, 0 | 96 ms (121 ms) |
| dusk, 400 players | 400000 | 2.5 ms (2.9 ms) | 0.08 (0.09) | 85 MB (85 MB) | 0.87 MB (0.87 MB) | 56, 10, 0 | 72 ms (85 ms) |

Medium and full clean-ups are counted once each.

## Where the time goes

99% of updates spend at most this many milliseconds in each part (median run).

| Crowd | Memory setting | Receive | Creatures | Squads | Move | Combat | Stats | WorldChanges | Saving | Sending | Log |
|---|---|---|---|---|---|---|---|---|---|---|---|
| dusk, 400 players | default | 0.13 | 0.10 | 0.15 | 0.41 | 0.34 | 0.56 | 0.35 | 0.00 | 3.30 | 0.03 |
| dusk, 400 players | 400000 | 0.15 | 0.12 | 0.10 | 0.35 | 0.30 | 0.50 | 0.33 | 0.00 | 2.92 | 0.03 |

## The slowest update of every run

| Crowd | Memory setting | Seed | Time | Longest part | Memory clean-up in it | Updates over 25 ms |
|---|---|---|---|---|---|---|
| dusk, 400 players | default | 1 | 124.5 ms | Combat, 121.1 ms | 120.6 ms | 1 |
| dusk, 400 players | default | 2 | 96.9 ms | Stats, 94.9 ms | 94.4 ms | 1 |
| dusk, 400 players | default | 3 | 98.8 ms | Stats, 96.4 ms | 95.9 ms | 1 |
| dusk, 400 players | 400000 | 1 | 11.4 ms | Sending, 9.5 ms | 0.0 ms | 0 |
| dusk, 400 players | 400000 | 2 | 7.4 ms | Sending, 5.2 ms | 0.0 ms | 0 |
| dusk, 400 players | 400000 | 3 | 12.5 ms | Sending, 5.0 ms | 0.0 ms | 0 |

## The load that was played

Per second, median run, with the plan's number in brackets.

| Crowd | Memory setting | Player hits | Squad hits | Creature hits | Stat changes | Actions that change the world | Falls | Permanent gains to save |
|---|---|---|---|---|---|---|---|---|
| dusk, 400 players | default | 1,997 (2,000) | 240 (240) | 62 (67) | 6,596 (6,613) | 40 (40) | 475 | 74.9 |
| dusk, 400 players | 400000 | 1,997 (2,000) | 240 (240) | 62 (67) | 6,595 (6,613) | 40 (40) | 474 | 74.9 |

## Permanent gains to save

Per second in the first and in the last measured minute, median run.

| Crowd | Memory setting | Level | Skill | Evolution | Death |
|---|---|---|---|---|---|
| dusk, 400 players | default | 0.5 to 0.1 | 89.8 to 0.8 | 0.0 to 0.0 | 9.3 to 9.7 |
| dusk, 400 players | 400000 | 0.5 to 0.1 | 89.0 to 0.8 | 0.0 to 0.0 | 8.9 to 9.5 |

## World changes and squad ways

The whole run, warm-up included. Median run, with the worst run in brackets. A point is one square metre a search looked at.

| Crowd | Memory setting | Pieces that can change | Pieces changed a second | Ground changes a second | Searches a second | Searches that stopped short of the goal | Points per search | Most points in one update | Longest wait for a way |
|---|---|---|---|---|---|---|---|---|---|
| dusk, 400 players | default | 100,000 | 120 | 10.0 | 0.23 | 6% | 1,050 (1,223) | 12,000 (12,002) | 50 ms (50 ms) |
| dusk, 400 players | 400000 | 100,000 | 121 | 10.0 | 0.05 | 18% | 2,420 (5,695) | 12,000 (12,002) | 50 ms (50 ms) |

## Every attempt

| Crowd | Memory setting | Set | Most processor time others took | Latest turn of a bot | Used |
|---|---|---|---|---|---|
| dusk, 400 players | default | 1 | 0.16% | 27 ms | yes |
| dusk, 400 players | 400000 | 1 | 0.13% | 19 ms | yes |

A bot's turn comes every 50 ms. A turn that is much later than that means the bots, not the server, were slow. The start of the run, when the bots are still warming up, counts too.
