# Region server timing

One region, updated 20 times a second in real time, with 1,000 skills. Bots play over a local network connection with 40 ms delay each way, give or take 10 ms, and 1% of packets lost each way.
2 seeds per row, 60 s of warm-up and 300 s measured (6,000 updates). Numbers are the median run, with the worst run in brackets. Processor: Intel(R) Xeon(R) Processor @ 2.30GHz, two cores for the server and two for the bots.

Parts: ground `settlements`, nearby updates `none`, saving `none`. Every squad keeps marching, which is a stress test beyond the plan's crowds. `none` and `field` are stand-ins, so this is not a pass or fail for the plan yet.

## Against the plan's limits

| Crowd | Memory setting | 99% of updates within (limit 25 ms) | Slowest update (limit 100 ms) | 99% of results sent within (limit 100 ms) | Data per player (limit 60 kB/s) | Correct in every run |
|---|---|---|---|---|---|---|
| dusk, 400 players | 400000 | 8.4 ms (8.5 ms) | 16.1 ms (17.3 ms) | 54 ms (54 ms) | 1.5 kB (1.5 kB) | yes |

Correct means: every stat matches a recount from the action log, a replay of the log ends with the same world, and every action got exactly one result.

## Processor and memory for one region

| Crowd | Memory setting | Typical update | Cores used | Memory in use | New memory a second | Clean-ups (small, medium, full) | Total clean-up pause |
|---|---|---|---|---|---|---|---|
| dusk, 400 players | 400000 | 4.4 ms (4.5 ms) | 0.12 (0.12) | 85 MB (86 MB) | 0.86 MB (0.86 MB) | 56, 8, 0 | 75 ms (77 ms) |

Medium and full clean-ups are counted once each.

## Where the time goes

99% of updates spend at most this many milliseconds in each part (median run).

| Crowd | Memory setting | Receive | Creatures | Squads | Move | Combat | Stats | WorldChanges | Saving | Sending | Log |
|---|---|---|---|---|---|---|---|---|---|---|---|
| dusk, 400 players | 400000 | 0.14 | 0.10 | 3.58 | 0.55 | 0.38 | 0.65 | 0.38 | 0.00 | 3.85 | 0.03 |

## The slowest update of every run

| Crowd | Memory setting | Seed | Time | Longest part | Memory clean-up in it | Updates over 25 ms |
|---|---|---|---|---|---|---|
| dusk, 400 players | 400000 | 1 | 17.3 ms | Squads, 9.6 ms | 0.0 ms | 0 |
| dusk, 400 players | 400000 | 2 | 15.0 ms | Squads, 10.4 ms | 0.0 ms | 0 |

## The load that was played

Per second, median run, with the plan's number in brackets.

| Crowd | Memory setting | Player hits | Squad hits | Creature hits | Stat changes | Actions that change the world | Falls | Permanent gains to save |
|---|---|---|---|---|---|---|---|---|
| dusk, 400 players | 400000 | 1,997 (2,000) | 218 (240) | 63 (67) | 6,554 (6,613) | 40 (40) | 424 | 74.2 |

## Permanent gains to save

Per second in the first and in the last measured minute, median run.

| Crowd | Memory setting | Level | Skill | Evolution | Death |
|---|---|---|---|---|---|
| dusk, 400 players | 400000 | 0.4 to 0.1 | 89.9 to 1.0 | 0.0 to 0.0 | 8.5 to 8.4 |

## World changes and squad ways

The whole run, warm-up included. Median run, with the worst run in brackets. A point is one square metre a search looked at.

| Crowd | Memory setting | Pieces that can change | Pieces changed a second | Ground changes a second | Searches a second | Searches that stopped short of the goal | Points per search | Most points in one update | Longest wait for a way |
|---|---|---|---|---|---|---|---|---|---|
| dusk, 400 players | 400000 | 100,000 | 121 | 10.0 | 35.79 | 55% | 6,552 (6,582) | 23,860 (23,940) | 850 ms (950 ms) |

## Every attempt

| Crowd | Memory setting | Set | Most processor time others took | Latest turn of a bot | Used |
|---|---|---|---|---|---|
| dusk, 400 players | 400000 | 1 | 0.13% | 27 ms | yes |

A bot's turn comes every 50 ms. A turn that is much later than that means the bots, not the server, were slow. The start of the run, when the bots are still warming up, counts too.
