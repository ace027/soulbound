# Region server timing

One region, updated 20 times a second in real time, with 1,000 skills. Bots play over a local network connection with 40 ms delay each way, give or take 10 ms, and 1% of packets lost each way.
1 seed per row, 60 s of warm-up and 300 s measured (6,000 updates). Numbers are the median run, with the worst run in brackets. Processor: Intel(R) Xeon(R) Processor @ 2.30GHz, two cores for the server and two for the bots.

Parts: ground `settlements`, nearby updates `none`, saving `none`. `none` and `field` are stand-ins, so this is not a pass or fail for the plan yet.

## Against the plan's limits

| Crowd | Memory setting | 99% of updates within (limit 25 ms) | Slowest update (limit 100 ms) | 99% of results sent within (limit 100 ms) | Data per player (limit 60 kB/s) | Correct in every run |
|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 0.8 ms (0.8 ms) | 6.5 ms (6.5 ms) | 50 ms (50 ms) | 1.1 kB (1.1 kB) | yes |
| battle, 145 players | 400000 | 2.4 ms (2.4 ms) | 12.2 ms (12.2 ms) | 50 ms (50 ms) | 2.1 kB (2.1 kB) | yes |

Correct means: every stat matches a recount from the action log, a replay of the log ends with the same world, and every action got exactly one result.

## Processor and memory for one region

| Crowd | Memory setting | Typical update | Cores used | Memory in use | New memory a second | Clean-ups (small, medium, full) | Total clean-up pause |
|---|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 0.5 ms (0.5 ms) | 0.03 (0.03) | 76 MB (76 MB) | 0.04 MB (0.04 MB) | 2, 1, 1 | 10 ms (10 ms) |
| battle, 145 players | 400000 | 1.1 ms (1.1 ms) | 0.05 (0.05) | 81 MB (81 MB) | 0.26 MB (0.26 MB) | 14, 6, 1 | 21 ms (21 ms) |

Medium and full clean-ups are counted once each.

## Where the time goes

99% of updates spend at most this many milliseconds in each part (median run).

| Crowd | Memory setting | Receive | Creatures | Squads | Move | Combat | Stats | WorldChanges | Saving | Sending | Log |
|---|---|---|---|---|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 0.01 | 0.02 | 0.00 | 0.20 | 0.04 | 0.13 | 0.12 | 0.00 | 0.45 | 0.00 |
| battle, 145 players | 400000 | 0.11 | 0.06 | 0.07 | 0.33 | 0.11 | 0.31 | 0.36 | 0.00 | 1.52 | 0.02 |

## The slowest update of every run

| Crowd | Memory setting | Seed | Time | Longest part | Memory clean-up in it | Updates over 25 ms |
|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 1 | 6.5 ms | WorldChanges, 6.0 ms | 0.0 ms | 0 |
| battle, 145 players | 400000 | 1 | 12.2 ms | Sending, 5.1 ms | 0.0 ms | 0 |

## The load that was played

Per second, median run, with the plan's number in brackets.

| Crowd | Memory setting | Player hits | Squad hits | Creature hits | Stat changes | Actions that change the world | Falls | Permanent gains to save |
|---|---|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 32 (32) | 0 (0) | 65 (67) | 227 (231) | 2 (2) | 5 | 19.1 |
| battle, 145 players | 400000 | 415 (432) | 48 (48) | 65 (67) | 1,470 (1,527) | 40 (40) | 115 | 33.8 |

## Permanent gains to save

Per second in the first and in the last measured minute, median run.

| Crowd | Memory setting | Level | Skill | Evolution | Death |
|---|---|---|---|---|---|
| normal, 65 players | 400000 | 0.1 to 0.0 | 30.4 to 1.6 | 0.0 to 0.0 | 0.0 to 0.0 |
| battle, 145 players | 400000 | 0.1 to 0.0 | 47.5 to 1.7 | 0.0 to 0.0 | 2.2 to 2.2 |

## World changes and squad ways

The whole run, warm-up included. Median run, with the worst run in brackets. A point is one square metre a search looked at.

| Crowd | Memory setting | Pieces that can change | Pieces changed a second | Ground changes a second | Searches a second | Searches that stopped short of the goal | Points per search | Most points in one update | Longest wait for a way |
|---|---|---|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 78,000 | 6 | 0.5 | 0.00 | 0% | 0 (0) | 0 (0) | 0 ms (0 ms) |
| battle, 145 players | 400000 | 98,000 | 120 | 10.1 | 0.13 | 0% | 213 (213) | 620 (620) | 50 ms (50 ms) |

## Every attempt

| Crowd | Memory setting | Set | Most processor time others took | Latest turn of a bot | Used |
|---|---|---|---|---|---|
| normal, 65 players | 400000 | 1 | 0.03% | 18 ms | yes |
| battle, 145 players | 400000 | 1 | 0.15% | 20 ms | yes |

A bot's turn comes every 50 ms. A turn that is much later than that means the bots, not the server, were slow. The start of the run, when the bots are still warming up, counts too.
