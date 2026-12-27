# Region server timing

One region, updated 20 times a second in real time, with 1,000 skills. Bots play over a local network connection with 40 ms delay each way, give or take 10 ms, and 1% of packets lost each way.
1 seed per row, 60 s of warm-up and 300 s measured (6,000 updates). Numbers are the median run, with the worst run in brackets. Processor: Intel(R) Xeon(R) Processor @ 2.10GHz, two cores for the server and two for the bots.

Parts: ground `settlements`, nearby updates `changes`, saving `postgres`.

## Against the plan's limits

| Crowd | Memory setting | 99% of updates within (limit 25 ms) | Slowest update (limit 100 ms) | 99% of results sent within (limit 100 ms) | Data per player (limit 60 kB/s) | Correct in every run |
|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 4.6 ms (4.6 ms) | 12.2 ms (12.2 ms) | 51 ms (51 ms) | 9.4 kB (9.4 kB) | yes |
| normal, 65 players | 400000 | 2.0 ms (2.0 ms) | 11.5 ms (11.5 ms) | 50 ms (50 ms) | 2.5 kB (2.5 kB) | yes |

Correct means: every stat matches a recount from the action log, a replay of the log ends with the same world, and every action got exactly one result. With saving on, every player also ended with exactly the levels, skills, evolutions and deaths they had been shown. With settlements, every player also ended with the same place as the server, and so did the database.

## Processor and memory for one region

| Crowd | Memory setting | Typical update | Cores used | Memory in use | New memory a second | Clean-ups (small, medium, full) | Total clean-up pause |
|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 2.7 ms (2.7 ms) | 0.11 (0.11) | 118 MB (118 MB) | 0.85 MB (0.85 MB) | 0, 59, 0 | 68 ms (68 ms) |
| normal, 65 players | 400000 | 1.0 ms (1.0 ms) | 0.06 (0.06) | 99 MB (99 MB) | 0.42 MB (0.42 MB) | 2, 29, 0 | 32 ms (32 ms) |

Medium and full clean-ups are counted once each.

## Where the time goes

99% of updates spend at most this many milliseconds in each part (median run).

| Crowd | Memory setting | Receive | Creatures | Squads | Move | Combat | Stats | WorldChanges | Saving | Nearby | Sending | Log |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 0.12 | 0.06 | 0.09 | 0.32 | 0.12 | 0.40 | 0.51 | 0.22 | 1.22 | 2.32 | 0.04 |
| normal, 65 players | 400000 | 0.02 | 0.03 | 0.00 | 0.31 | 0.06 | 0.22 | 0.20 | 0.28 | 0.20 | 1.04 | 0.00 |

## Saving

PostgreSQL on this machine, on the server's two cores, with 5 ms added to every wait for the disk. The load is 10 times the simulator's rate of permanent gains, which is the one that counts.

| Crowd | Memory setting | 99% of permanent gains shown within (limit 100 ms) | Slowest gain shown | 99% of saves done within | Slowest save | Data saved a second | Database log a second | Size of a player | Cores the database used |
|---|---|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 60 ms (60 ms) | 61 ms (61 ms) | 10.1 ms (10.1 ms) | 47 ms (47 ms) | 22 kB (22 kB) | 41 kB (41 kB) | 0.7 kB (0.7 kB) | 0.02 (0.02) |
| normal, 65 players | 400000 | 58 ms (58 ms) | 59 ms (59 ms) | 9.6 ms (9.6 ms) | 41 ms (41 ms) | 11 kB (11 kB) | 15 kB (15 kB) | 0.8 kB (0.8 kB) | 0.01 (0.01) |

A gain's time starts when the action behind it reaches the server, so it includes the wait for the next update.

## The slowest update of every run

| Crowd | Memory setting | Seed | Time | Longest part | Memory clean-up in it | Updates over 25 ms |
|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 1 | 12.2 ms | Sending, 3.7 ms | 0.0 ms | 0 |
| normal, 65 players | 400000 | 1 | 11.5 ms | WorldChanges, 10.3 ms | 0.0 ms | 0 |

## The load that was played

Per second, median run, with the plan's number in brackets.

| Crowd | Memory setting | Player hits | Squad hits | Creature hits | Stat changes | Actions that change the world | Falls | Permanent gains to save |
|---|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 413 (432) | 48 (48) | 65 (67) | 1,465 (1,527) | 40 (40) | 112 | 1.9 |
| normal, 65 players | 400000 | 32 (32) | 0 (0) | 65 (67) | 228 (231) | 2 (2) | 5 | 0.8 |

## Permanent gains to save

Per second in the first and in the last measured minute, median run.

| Crowd | Memory setting | Level | Skill | Evolution | Death |
|---|---|---|---|---|---|
| battle, 145 players | 400000 | 0.9 to 0.9 | 3.3 to 0.1 | 0.0 to 0.0 | 0.0 to 0.0 |
| normal, 65 players | 400000 | 0.4 to 0.4 | 1.9 to 0.1 | 0.0 to 0.0 | 0.0 to 0.0 |

## What players see around them

A picture is one complete nearby update. The player's side checks every picture against a number the server sends with it, and one that differs makes the run not correct.

| Crowd | Memory setting | Fighters in view | Hits seen a second | Updates that gave a picture | The same, for the worst-off player | Longest wait for a new picture |
|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 76 | 238 | 99.0% | 98.8% | 200 ms (200 ms) |
| normal, 65 players | 400000 | 14 | 7 | 99.0% | 98.8% | 200 ms (200 ms) |

## World changes and squad ways

The whole run, warm-up included. Median run, with the worst run in brackets. A point is one square metre a search looked at.

| Crowd | Memory setting | Pieces that can change | Pieces changed a second | Ground changes a second | Searches a second | Searches that stopped short of the goal | Points per search | Most points in one update | Longest wait for a way |
|---|---|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 98,000 | 119 | 10.1 | 0.35 | 0% | 229 (229) | 774 (774) | 50 ms (50 ms) |
| normal, 65 players | 400000 | 78,000 | 6 | 0.5 | 0.00 | 0% | 0 (0) | 0 (0) | 0 ms (0 ms) |

## World changes that players see

Every change is saved and then sent to everyone in its place. The time starts when the first action of the update reaches the server.

| Crowd | Memory setting | 99% of changes sent within (limit 100 ms) | Slowest | Whole places saved | Time to make one | Size of one |
|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 60 ms (60 ms) | 83 ms (83 ms) | 14 (14) | 7.0 ms (7.0 ms) | 67 kB (67 kB) |
| normal, 65 players | 400000 | 58 ms (58 ms) | 59 ms (59 ms) | 0 (0) | 0.0 ms (0.0 ms) | 0 kB (0 kB) |

## Every attempt

| Crowd | Memory setting | Set | Most processor time others took | Latest turn of a bot | Used |
|---|---|---|---|---|---|
| battle, 145 players | 400000 | 1 | 0.12% | 54 ms | yes |
| normal, 65 players | 400000 | 1 | 0.10% | 26 ms | yes |

A bot's turn comes every 50 ms. A turn that is much later than that means the bots, not the server, were slow. The start of the run, when the bots are still warming up, counts too.
