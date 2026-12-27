# Region server timing

One region, updated 20 times a second in real time, with 1,000 skills. Bots play over a local network connection with 40 ms delay each way, give or take 10 ms, and 1% of packets lost each way.
2 seeds per row, 60 s of warm-up and 300 s measured (6,000 updates). Numbers are the median run, with the worst run in brackets. Processor: Intel(R) Xeon(R) Processor @ 2.10GHz, two cores for the server and two for the bots.

Parts: ground `field`, nearby updates `none`, saving `postgres`. `none` and `field` are stand-ins, so this is not a pass or fail for the plan yet.

## Against the plan's limits

| Crowd | Memory setting | 99% of updates within (limit 25 ms) | Slowest update (limit 100 ms) | 99% of results sent within (limit 100 ms) | Data per player (limit 60 kB/s) | Correct in every run |
|---|---|---|---|---|---|---|
| dusk, 400 players | default | 7.7 ms (8.2 ms) | 58.9 ms (61.6 ms) | 60 ms (61 ms) | 1.2 kB (1.2 kB) | yes |
| dusk, 400 players | 400000 | 8.5 ms (8.8 ms) | 14.2 ms (17.0 ms) | 61 ms (61 ms) | 1.2 kB (1.2 kB) | yes |

Correct means: every stat matches a recount from the action log, a replay of the log ends with the same world, and every action got exactly one result. With saving on, every player also ended with exactly the levels, skills, evolutions and deaths they had been shown.

## Processor and memory for one region

| Crowd | Memory setting | Typical update | Cores used | Memory in use | New memory a second | Clean-ups (small, medium, full) | Total clean-up pause |
|---|---|---|---|---|---|---|---|
| dusk, 400 players | default | 3.4 ms (3.6 ms) | 0.13 (0.13) | 227 MB (228 MB) | 2.15 MB (2.15 MB) | 3, 2, 1 | 116 ms (119 ms) |
| dusk, 400 players | 400000 | 3.9 ms (4.0 ms) | 0.14 (0.14) | 99 MB (101 MB) | 2.15 MB (2.15 MB) | 127, 32, 1 | 308 ms (316 ms) |

Medium and full clean-ups are counted once each.

## Where the time goes

99% of updates spend at most this many milliseconds in each part (median run).

| Crowd | Memory setting | Receive | Creatures | Squads | Move | Combat | Stats | WorldChanges | Saving | Sending | Log |
|---|---|---|---|---|---|---|---|---|---|---|---|
| dusk, 400 players | default | 0.10 | 0.08 | 0.10 | 0.37 | 0.39 | 0.72 | 0.00 | 0.76 | 5.78 | 0.03 |
| dusk, 400 players | 400000 | 0.12 | 0.10 | 0.14 | 0.45 | 0.45 | 1.14 | 0.00 | 1.98 | 6.18 | 0.03 |

## Saving

PostgreSQL on this machine, on the server's two cores, with 5 ms added to every wait for the disk. The load is the stress test: every gain the copied skills give.

| Crowd | Memory setting | 99% of permanent gains shown within (limit 100 ms) | Slowest gain shown | 99% of saves done within | Slowest save | Data saved a second | Database log a second | Size of a player | Cores the database used |
|---|---|---|---|---|---|---|---|---|---|
| dusk, 400 players | default | 64 ms (65 ms) | 118 ms (121 ms) | 14.5 ms (14.7 ms) | 79 ms (79 ms) | 1106 kB (1108 kB) | 323 kB (323 kB) | 6.8 kB (6.8 kB) | 0.04 (0.04) |
| dusk, 400 players | 400000 | 65 ms (65 ms) | 95 ms (104 ms) | 15.2 ms (15.5 ms) | 83 ms (87 ms) | 1105 kB (1106 kB) | 322 kB (322 kB) | 6.8 kB (6.8 kB) | 0.04 (0.04) |

A gain's time starts when the action behind it reaches the server, so it includes the wait for the next update.

## The slowest update of every run

| Crowd | Memory setting | Seed | Time | Longest part | Memory clean-up in it | Updates over 25 ms |
|---|---|---|---|---|---|---|
| dusk, 400 players | default | 1 | 56.2 ms | Combat, 52.9 ms | 52.6 ms | 2 |
| dusk, 400 players | default | 2 | 61.6 ms | Combat, 58.0 ms | 57.5 ms | 2 |
| dusk, 400 players | 400000 | 1 | 17.0 ms | Sending, 13.7 ms | 0.0 ms | 0 |
| dusk, 400 players | 400000 | 2 | 11.3 ms | Sending, 9.0 ms | 0.0 ms | 0 |

## The load that was played

Per second, median run, with the plan's number in brackets.

| Crowd | Memory setting | Player hits | Squad hits | Creature hits | Stat changes | Actions that change the world | Falls | Permanent gains to save |
|---|---|---|---|---|---|---|---|---|
| dusk, 400 players | default | 1,997 (2,000) | 240 (240) | 62 (67) | 6,595 (6,613) | 40 (40) | 483 | 75.0 |
| dusk, 400 players | 400000 | 1,998 (2,000) | 240 (240) | 62 (67) | 6,598 (6,613) | 40 (40) | 486 | 75.1 |

## Permanent gains to save

Per second in the first and in the last measured minute, median run.

| Crowd | Memory setting | Level | Skill | Evolution | Death |
|---|---|---|---|---|---|
| dusk, 400 players | default | 1.7 to 0.3 | 87.4 to 0.6 | 0.4 to 0.0 | 9.6 to 9.8 |
| dusk, 400 players | 400000 | 1.6 to 0.2 | 87.7 to 0.7 | 0.4 to 0.0 | 9.6 to 9.9 |

## Every attempt

| Crowd | Memory setting | Set | Most processor time others took | Latest turn of a bot | Used |
|---|---|---|---|---|---|
| dusk, 400 players | default | 1 | 0.07% | 22 ms | yes |
| dusk, 400 players | 400000 | 1 | 0.10% | 30 ms | yes |

A bot's turn comes every 50 ms. A turn that is much later than that means the bots, not the server, were slow. The start of the run, when the bots are still warming up, counts too.
