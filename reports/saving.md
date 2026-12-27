# Region server timing

One region, updated 20 times a second in real time, with 1,000 skills. Bots play over a local network connection with 40 ms delay each way, give or take 10 ms, and 1% of packets lost each way.
3 seeds per row, 60 s of warm-up and 300 s measured (6,000 updates). Numbers are the median run, with the worst run in brackets. Processor: Intel(R) Xeon(R) Processor @ 2.10GHz, two cores for the server and two for the bots.

Parts: ground `field`, nearby updates `none`, saving `postgres`. `none` and `field` are stand-ins, so this is not a pass or fail for the plan yet.

## Against the plan's limits

| Crowd | Memory setting | 99% of updates within (limit 25 ms) | Slowest update (limit 100 ms) | 99% of results sent within (limit 100 ms) | Data per player (limit 60 kB/s) | Correct in every run |
|---|---|---|---|---|---|---|
| dusk, 400 players | default | 5.2 ms (5.3 ms) | 62.8 ms (63.5 ms) | 53 ms (53 ms) | 1.2 kB (1.2 kB) | yes |
| dusk, 400 players | 400000 | 5.4 ms (5.5 ms) | 12.8 ms (13.6 ms) | 53 ms (53 ms) | 1.2 kB (1.2 kB) | yes |

Correct means: every stat matches a recount from the action log, a replay of the log ends with the same world, and every action got exactly one result. With saving on, every player also ended with exactly the levels, skills, evolutions and deaths they had been shown.

## Processor and memory for one region

| Crowd | Memory setting | Typical update | Cores used | Memory in use | New memory a second | Clean-ups (small, medium, full) | Total clean-up pause |
|---|---|---|---|---|---|---|---|
| dusk, 400 players | default | 2.8 ms (2.9 ms) | 0.11 (0.12) | 218 MB (218 MB) | 1.10 MB (1.11 MB) | 2, 1, 1 | 70 ms (74 ms) |
| dusk, 400 players | 400000 | 2.8 ms (2.9 ms) | 0.12 (0.12) | 89 MB (89 MB) | 1.10 MB (1.11 MB) | 0, 83, 0 | 146 ms (148 ms) |

Medium and full clean-ups are counted once each.

## Where the time goes

99% of updates spend at most this many milliseconds in each part (median run).

| Crowd | Memory setting | Receive | Creatures | Squads | Move | Combat | Stats | WorldChanges | Saving | Sending | Log |
|---|---|---|---|---|---|---|---|---|---|---|---|
| dusk, 400 players | default | 0.09 | 0.07 | 0.10 | 0.35 | 0.31 | 0.68 | 0.00 | 0.21 | 3.82 | 0.03 |
| dusk, 400 players | 400000 | 0.09 | 0.07 | 0.08 | 0.32 | 0.30 | 0.77 | 0.00 | 0.19 | 3.85 | 0.03 |

## Saving

PostgreSQL on this machine, on the server's two cores, with 5 ms added to every wait for the disk. The load is 10 times the simulator's rate of permanent gains, which is the one that counts.

| Crowd | Memory setting | 99% of permanent gains shown within (limit 100 ms) | Slowest gain shown | 99% of saves done within | Slowest save | Data saved a second | Database log a second | Size of a player | Cores the database used |
|---|---|---|---|---|---|---|---|---|---|
| dusk, 400 players | default | 60 ms (60 ms) | 70 ms (115 ms) | 10.0 ms (10.0 ms) | 38 ms (38 ms) | 80 kB (80 kB) | 91 kB (91 kB) | 0.9 kB (0.9 kB) | 0.02 (0.02) |
| dusk, 400 players | 400000 | 60 ms (62 ms) | 87 ms (93 ms) | 10.1 ms (10.1 ms) | 39 ms (44 ms) | 80 kB (81 kB) | 91 kB (91 kB) | 0.9 kB (0.9 kB) | 0.02 (0.02) |

A gain's time starts when the action behind it reaches the server, so it includes the wait for the next update.

## The slowest update of every run

| Crowd | Memory setting | Seed | Time | Longest part | Memory clean-up in it | Updates over 25 ms |
|---|---|---|---|---|---|---|
| dusk, 400 players | default | 1 | 62.8 ms | Stats, 60.9 ms | 60.3 ms | 2 |
| dusk, 400 players | default | 2 | 63.5 ms | Stats, 61.6 ms | 61.1 ms | 1 |
| dusk, 400 players | default | 3 | 59.1 ms | Combat, 56.8 ms | 56.6 ms | 1 |
| dusk, 400 players | 400000 | 1 | 13.6 ms | Sending, 7.2 ms | 0.0 ms | 0 |
| dusk, 400 players | 400000 | 2 | 11.9 ms | Sending, 10.5 ms | 0.0 ms | 0 |
| dusk, 400 players | 400000 | 3 | 12.8 ms | Sending, 9.5 ms | 0.0 ms | 0 |

## The load that was played

Per second, median run, with the plan's number in brackets.

| Crowd | Memory setting | Player hits | Squad hits | Creature hits | Stat changes | Actions that change the world | Falls | Permanent gains to save |
|---|---|---|---|---|---|---|---|---|
| dusk, 400 players | default | 1,997 (2,000) | 240 (240) | 62 (67) | 6,596 (6,613) | 40 (40) | 483 | 4.5 |
| dusk, 400 players | 400000 | 1,998 (2,000) | 240 (240) | 62 (67) | 6,597 (6,613) | 40 (40) | 482 | 4.5 |

## Permanent gains to save

Per second in the first and in the last measured minute, median run.

| Crowd | Memory setting | Level | Skill | Evolution | Death |
|---|---|---|---|---|---|
| dusk, 400 players | default | 3.5 to 2.3 | 7.0 to 0.3 | 0.4 to 0.0 | 0.0 to 0.0 |
| dusk, 400 players | 400000 | 3.7 to 2.3 | 7.0 to 0.3 | 0.4 to 0.0 | 0.0 to 0.0 |

## Every attempt

| Crowd | Memory setting | Set | Most processor time others took | Latest turn of a bot | Used |
|---|---|---|---|---|---|
| dusk, 400 players | default | 1 | 0.05% | 21 ms | yes |
| dusk, 400 players | 400000 | 1 | 0.05% | 17 ms | yes |

A bot's turn comes every 50 ms. A turn that is much later than that means the bots, not the server, were slow. The start of the run, when the bots are still warming up, counts too.
