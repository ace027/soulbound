# Region server timing

One region, updated 20 times a second in real time, with 1,000 skills. Bots play over a local network connection with 40 ms delay each way, give or take 10 ms, and 1% of packets lost each way.
1 seed per row, 60 s of warm-up and 300 s measured (6,000 updates). Numbers are the median run, with the worst run in brackets. Processor: Intel(R) Xeon(R) Processor @ 2.10GHz, two cores for the server and two for the bots.

Parts: ground `field`, nearby updates `none`, saving `postgres`. `none` and `field` are stand-ins, so this is not a pass or fail for the plan yet.

## Against the plan's limits

| Crowd | Memory setting | 99% of updates within (limit 25 ms) | Slowest update (limit 100 ms) | 99% of results sent within (limit 100 ms) | Data per player (limit 60 kB/s) | Correct in every run |
|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 1.3 ms (1.3 ms) | 3.5 ms (3.5 ms) | 50 ms (50 ms) | 1.2 kB (1.2 kB) | yes |
| battle, 145 players | 400000 | 2.1 ms (2.1 ms) | 3.5 ms (3.5 ms) | 51 ms (51 ms) | 1.2 kB (1.2 kB) | yes |

Correct means: every stat matches a recount from the action log, a replay of the log ends with the same world, and every action got exactly one result. With saving on, every player also ended with exactly the levels, skills, evolutions and deaths they had been shown.

## Processor and memory for one region

| Crowd | Memory setting | Typical update | Cores used | Memory in use | New memory a second | Clean-ups (small, medium, full) | Total clean-up pause |
|---|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 0.6 ms (0.6 ms) | 0.05 (0.05) | 87 MB (87 MB) | 0.24 MB (0.24 MB) | 1, 16, 1 | 25 ms (25 ms) |
| battle, 145 players | 400000 | 1.1 ms (1.1 ms) | 0.07 (0.07) | 87 MB (87 MB) | 0.26 MB (0.26 MB) | 0, 20, 0 | 22 ms (22 ms) |

Medium and full clean-ups are counted once each.

## Where the time goes

99% of updates spend at most this many milliseconds in each part (median run).

| Crowd | Memory setting | Receive | Creatures | Squads | Move | Combat | Stats | WorldChanges | Saving | Sending | Log |
|---|---|---|---|---|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 0.02 | 0.02 | 0.00 | 0.20 | 0.06 | 0.20 | 0.00 | 0.25 | 0.72 | 0.00 |
| battle, 145 players | 400000 | 0.03 | 0.02 | 0.03 | 0.22 | 0.12 | 0.35 | 0.00 | 0.16 | 1.37 | 0.01 |

## Saving

PostgreSQL on this machine, on the server's two cores, with 5 ms added to every wait for the disk. The load is 10 times the simulator's rate of permanent gains, which is the one that counts.

| Crowd | Memory setting | 99% of permanent gains shown within (limit 100 ms) | Slowest gain shown | 99% of saves done within | Slowest save | Data saved a second | Database log a second | Size of a player | Cores the database used |
|---|---|---|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 57 ms (57 ms) | 59 ms (59 ms) | 8.6 ms (8.6 ms) | 24 ms (24 ms) | 11 kB (11 kB) | 14 kB (14 kB) | 0.8 kB (0.8 kB) | 0.01 (0.01) |
| battle, 145 players | 400000 | 58 ms (58 ms) | 60 ms (60 ms) | 8.5 ms (8.5 ms) | 35 ms (35 ms) | 22 kB (22 kB) | 28 kB (28 kB) | 0.7 kB (0.7 kB) | 0.02 (0.02) |

A gain's time starts when the action behind it reaches the server, so it includes the wait for the next update.

## The slowest update of every run

| Crowd | Memory setting | Seed | Time | Longest part | Memory clean-up in it | Updates over 25 ms |
|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 1 | 3.5 ms | Saving, 3.0 ms | 0.0 ms | 0 |
| battle, 145 players | 400000 | 1 | 3.5 ms | Sending, 2.4 ms | 0.0 ms | 0 |

## The load that was played

Per second, median run, with the plan's number in brackets.

| Crowd | Memory setting | Player hits | Squad hits | Creature hits | Stat changes | Actions that change the world | Falls | Permanent gains to save |
|---|---|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 33 (32) | 0 (0) | 65 (67) | 228 (231) | 2 (2) | 5 | 0.8 |
| battle, 145 players | 400000 | 412 (432) | 48 (48) | 65 (67) | 1,462 (1,527) | 40 (40) | 112 | 1.8 |

## Permanent gains to save

Per second in the first and in the last measured minute, median run.

| Crowd | Memory setting | Level | Skill | Evolution | Death |
|---|---|---|---|---|---|
| normal, 65 players | 400000 | 0.4 to 0.4 | 1.9 to 0.1 | 0.0 to 0.0 | 0.0 to 0.0 |
| battle, 145 players | 400000 | 0.9 to 0.9 | 3.3 to 0.1 | 0.0 to 0.0 | 0.0 to 0.0 |

## Every attempt

| Crowd | Memory setting | Set | Most processor time others took | Latest turn of a bot | Used |
|---|---|---|---|---|---|
| normal, 65 players | 400000 | 1 | 0.03% | 19 ms | yes |
| battle, 145 players | 400000 | 1 | 0.04% | 16 ms | yes |

A bot's turn comes every 50 ms. A turn that is much later than that means the bots, not the server, were slow. The start of the run, when the bots are still warming up, counts too.
