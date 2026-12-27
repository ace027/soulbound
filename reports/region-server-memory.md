# Region server timing

One region, updated 20 times a second in real time, with 1,000 skills. Bots play over a local network connection with 40 ms delay each way, give or take 10 ms, and 1% of packets lost each way.
5 seeds per row, 60 s of warm-up and 300 s measured (6,000 updates). Numbers are the median run, with the worst run in brackets. Processor: Intel(R) Xeon(R) Processor @ 2.10GHz, two cores for the server and two for the bots.

Parts: ground `field`, nearby updates `none`, saving `none`. `none` and `field` are stand-ins, so this is not a pass or fail for the plan yet.

## Against the plan's limits

| Crowd | Memory setting | 99% of updates within (limit 25 ms) | Slowest update (limit 100 ms) | 99% of results sent within (limit 100 ms) | Data per player (limit 60 kB/s) | Correct in every run |
|---|---|---|---|---|---|---|
| dusk, 400 players | default | 4.0 ms (4.3 ms) | 72.3 ms (74.8 ms) | 52 ms (52 ms) | 1.1 kB (1.1 kB) | yes |
| dusk, 400 players | 400000 | 4.1 ms (4.4 ms) | 7.4 ms (13.1 ms) | 52 ms (52 ms) | 1.1 kB (1.1 kB) | yes |

Correct means: every stat matches a recount from the action log, a replay of the log ends with the same world, and every action got exactly one result.

## Processor and memory for one region

| Crowd | Memory setting | Typical update | Cores used | Memory in use | New memory a second | Clean-ups (small, medium, full) | Total clean-up pause |
|---|---|---|---|---|---|---|---|
| dusk, 400 players | default | 2.4 ms (2.4 ms) | 0.08 (0.08) | 191 MB (191 MB) | 0.58 MB (0.58 MB) | 0, 1, 0 | 70 ms (72 ms) |
| dusk, 400 players | 400000 | 2.4 ms (2.4 ms) | 0.08 (0.08) | 80 MB (80 MB) | 0.58 MB (0.58 MB) | 32, 11, 0 | 43 ms (48 ms) |

Medium and full clean-ups are counted once each.

## Where the time goes

99% of updates spend at most this many milliseconds in each part (median run).

| Crowd | Memory setting | Receive | Creatures | Squads | Move | Combat | Stats | WorldChanges | Saving | Sending | Log |
|---|---|---|---|---|---|---|---|---|---|---|---|
| dusk, 400 players | default | 0.06 | 0.08 | 0.09 | 0.30 | 0.31 | 0.52 | 0.00 | 0.00 | 2.91 | 0.03 |
| dusk, 400 players | 400000 | 0.06 | 0.10 | 0.10 | 0.30 | 0.30 | 0.53 | 0.00 | 0.00 | 2.99 | 0.03 |

## The slowest update of every run

| Crowd | Memory setting | Seed | Time | Longest part | Memory clean-up in it | Updates over 25 ms |
|---|---|---|---|---|---|---|
| dusk, 400 players | default | 1 | 72.3 ms | Stats, 70.0 ms | 69.5 ms | 1 |
| dusk, 400 players | default | 2 | 67.6 ms | Combat, 65.5 ms | 65.2 ms | 1 |
| dusk, 400 players | default | 3 | 74.8 ms | Combat, 72.5 ms | 72.1 ms | 1 |
| dusk, 400 players | default | 4 | 73.6 ms | Combat, 70.9 ms | 70.5 ms | 1 |
| dusk, 400 players | default | 5 | 70.3 ms | Combat, 68.0 ms | 67.7 ms | 1 |
| dusk, 400 players | 400000 | 1 | 8.9 ms | Sending, 6.4 ms | 0.0 ms | 0 |
| dusk, 400 players | 400000 | 2 | 7.4 ms | Sending, 4.3 ms | 0.0 ms | 0 |
| dusk, 400 players | 400000 | 3 | 13.1 ms | Sending, 8.3 ms | 0.0 ms | 0 |
| dusk, 400 players | 400000 | 4 | 7.4 ms | Sending, 5.9 ms | 0.0 ms | 0 |
| dusk, 400 players | 400000 | 5 | 7.2 ms | Sending, 5.9 ms | 0.0 ms | 0 |

## The load that was played

Per second, median run, with the plan's number in brackets.

| Crowd | Memory setting | Player hits | Squad hits | Creature hits | Stat changes | Actions that change the world | Falls | Permanent gains to save |
|---|---|---|---|---|---|---|---|---|
| dusk, 400 players | default | 1,997 (2,000) | 240 (240) | 62 (67) | 6,597 (6,613) | 40 (40) | 478 | 74.3 |
| dusk, 400 players | 400000 | 1,998 (2,000) | 240 (240) | 62 (67) | 6,597 (6,613) | 40 (40) | 479 | 74.3 |

## Every attempt

| Crowd | Memory setting | Set | Most processor time others took | Latest turn of a bot | Used |
|---|---|---|---|---|---|
| dusk, 400 players | default | 1 | 0.02% | 61 ms | yes |
| dusk, 400 players | 400000 | 1 | 0.03% | 28 ms | yes |

A bot's turn comes every 50 ms. A turn that is much later than that means the bots, not the server, were slow. The start of the run, when the bots are still warming up, counts too.
