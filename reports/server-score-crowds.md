# Region server timing

One region, updated 20 times a second in real time, with 1,000 skills. Bots play over a local network connection with 40 ms delay each way, give or take 10 ms, and 1% of packets lost each way.
5 seeds per row, 60 s of warm-up and 300 s measured (6,000 updates). Numbers are the median run, with the worst run in brackets. Processor: Intel(R) Xeon(R) Processor @ 2.10GHz, two cores for the server and two for the bots.

Parts: ground `settlements`, nearby updates `changes`, saving `postgres`.

## Against the plan's limits

| Crowd | Memory setting | 99% of updates within (limit 25 ms) | Slowest update (limit 100 ms) | 99% of results sent within (limit 100 ms) | Data per player (limit 60 kB/s) | Correct in every run |
|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 2.4 ms (2.4 ms) | 18.7 ms (34.0 ms) | 51 ms (51 ms) | 2.5 kB (2.6 kB) | yes |
| battle, 145 players | 400000 | 5.4 ms (5.5 ms) | 16.5 ms (25.7 ms) | 52 ms (52 ms) | 9.4 kB (9.5 kB) | yes |
| dusk, 400 players | 400000 | 12.9 ms (13.5 ms) | 20.8 ms (35.4 ms) | 55 ms (57 ms) | 14.5 kB (14.6 kB) | yes |

Correct means: every stat matches a recount from the action log, a replay of the log ends with the same world, and every action got exactly one result. With saving on, every player also ended with exactly the levels, skills, evolutions and deaths they had been shown. With settlements, every player also ended with the same place as the server, and so did the database.

## Processor and memory for one region

| Crowd | Memory setting | Typical update | Cores used | Memory in use | New memory a second | Clean-ups (small, medium, full) | Total clean-up pause |
|---|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 1.2 ms (1.2 ms) | 0.07 (0.07) | 101 MB (101 MB) | 0.42 MB (0.42 MB) | 6, 22, 1 | 33 ms (38 ms) |
| battle, 145 players | 400000 | 3.2 ms (3.2 ms) | 0.12 (0.12) | 112 MB (113 MB) | 0.82 MB (0.82 MB) | 54, 5, 0 | 73 ms (74 ms) |
| dusk, 400 players | 400000 | 8.4 ms (8.4 ms) | 0.24 (0.24) | 113 MB (115 MB) | 2.10 MB (2.11 MB) | 76, 80, 1 | 207 ms (229 ms) |

Medium and full clean-ups are counted once each.

## Where the time goes

99% of updates spend at most this many milliseconds in each part (median run).

| Crowd | Memory setting | Receive | Creatures | Squads | Move | Combat | Stats | WorldChanges | Saving | Nearby | Sending | Log |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 0.04 | 0.04 | 0.00 | 0.38 | 0.06 | 0.24 | 0.22 | 0.30 | 0.26 | 1.36 | 0.00 |
| battle, 145 players | 400000 | 0.10 | 0.03 | 0.05 | 0.38 | 0.14 | 0.45 | 0.58 | 0.24 | 1.28 | 2.72 | 0.01 |
| dusk, 400 players | 400000 | 0.16 | 0.09 | 0.17 | 0.64 | 0.42 | 1.00 | 0.56 | 0.27 | 4.00 | 6.47 | 0.03 |

## Saving

PostgreSQL on this machine, on the server's two cores, with 5 ms added to every wait for the disk. The load is 10 times the simulator's rate of permanent gains, which is the one that counts.

| Crowd | Memory setting | 99% of permanent gains shown within (limit 100 ms) | Slowest gain shown | 99% of saves done within | Slowest save | Data saved a second | Database log a second | Size of a player | Cores the database used |
|---|---|---|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 58 ms (58 ms) | 59 ms (59 ms) | 10.6 ms (11.9 ms) | 48 ms (62 ms) | 11 kB (11 kB) | 15 kB (15 kB) | 0.8 kB (0.8 kB) | 0.02 (0.02) |
| battle, 145 players | 400000 | 61 ms (61 ms) | 64 ms (93 ms) | 11.2 ms (12.0 ms) | 48 ms (54 ms) | 22 kB (22 kB) | 41 kB (42 kB) | 0.7 kB (0.7 kB) | 0.02 (0.02) |
| dusk, 400 players | 400000 | 64 ms (79 ms) | 79 ms (102 ms) | 14.0 ms (14.3 ms) | 50 ms (54 ms) | 79 kB (79 kB) | 103 kB (103 kB) | 0.9 kB (0.9 kB) | 0.02 (0.02) |

A gain's time starts when the action behind it reaches the server, so it includes the wait for the next update.

## The slowest update of every run

| Crowd | Memory setting | Seed | Time | Longest part | Memory clean-up in it | Updates over 25 ms |
|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 1 | 18.7 ms | Saving, 10.8 ms | 0.0 ms | 0 |
| normal, 65 players | 400000 | 2 | 34.0 ms | Sending, 33.0 ms | 0.0 ms | 1 |
| normal, 65 players | 400000 | 3 | 33.1 ms | Saving, 32.4 ms | 0.0 ms | 1 |
| normal, 65 players | 400000 | 4 | 12.5 ms | WorldChanges, 11.5 ms | 0.0 ms | 0 |
| normal, 65 players | 400000 | 5 | 11.3 ms | WorldChanges, 10.5 ms | 0.0 ms | 0 |
| battle, 145 players | 400000 | 1 | 24.5 ms | Nearby, 14.6 ms | 0.0 ms | 0 |
| battle, 145 players | 400000 | 2 | 25.7 ms | Nearby, 23.0 ms | 0.0 ms | 1 |
| battle, 145 players | 400000 | 3 | 16.5 ms | Sending, 1.3 ms | 0.0 ms | 0 |
| battle, 145 players | 400000 | 4 | 11.4 ms | Sending, 8.7 ms | 1.5 ms | 0 |
| battle, 145 players | 400000 | 5 | 13.9 ms | Saving, 10.2 ms | 0.0 ms | 0 |
| dusk, 400 players | 400000 | 1 | 35.4 ms | Sending, 13.2 ms | 0.0 ms | 1 |
| dusk, 400 players | 400000 | 2 | 18.4 ms | Sending, 9.6 ms | 0.0 ms | 0 |
| dusk, 400 players | 400000 | 3 | 24.3 ms | Sending, 14.3 ms | 0.0 ms | 0 |
| dusk, 400 players | 400000 | 4 | 20.8 ms | Sending, 9.9 ms | 4.5 ms | 0 |
| dusk, 400 players | 400000 | 5 | 20.0 ms | Saving, 6.4 ms | 0.0 ms | 0 |

## The load that was played

Per second, median run, with the plan's number in brackets.

| Crowd | Memory setting | Player hits | Squad hits | Creature hits | Stat changes | Actions that change the world | Falls | Permanent gains to save |
|---|---|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 33 (32) | 0 (0) | 65 (67) | 228 (231) | 2 (2) | 5 | 0.9 |
| battle, 145 players | 400000 | 415 (432) | 48 (48) | 65 (67) | 1,470 (1,527) | 40 (40) | 115 | 1.8 |
| dusk, 400 players | 400000 | 1,997 (2,000) | 240 (240) | 62 (67) | 6,596 (6,613) | 40 (40) | 471 | 4.6 |

## Permanent gains to save

Per second in the first and in the last measured minute, median run.

| Crowd | Memory setting | Level | Skill | Evolution | Death |
|---|---|---|---|---|---|
| normal, 65 players | 400000 | 0.4 to 0.4 | 1.9 to 0.1 | 0.0 to 0.0 | 0.0 to 0.0 |
| battle, 145 players | 400000 | 0.9 to 0.9 | 3.3 to 0.1 | 0.0 to 0.1 | 0.0 to 0.0 |
| dusk, 400 players | 400000 | 2.7 to 2.4 | 7.0 to 0.3 | 0.1 to 0.2 | 0.0 to 0.0 |

## What players see around them

A picture is one complete nearby update. The player's side checks every picture against a number the server sends with it, and one that differs makes the run not correct.

| Crowd | Memory setting | Fighters in view | Hits seen a second | Updates that gave a picture | The same, for the worst-off player | Longest wait for a new picture |
|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 14 | 7 | 99.0% | 98.6% | 150 ms (200 ms) |
| battle, 145 players | 400000 | 77 | 239 | 99.0% | 98.6% | 200 ms (200 ms) |
| dusk, 400 players | 400000 | 148 | 455 | 99.0% | 98.5% | 200 ms (200 ms) |

## World changes and squad ways

The whole run, warm-up included. Median run, with the worst run in brackets. A point is one square metre a search looked at.

| Crowd | Memory setting | Pieces that can change | Pieces changed a second | Ground changes a second | Searches a second | Searches that stopped short of the goal | Points per search | Most points in one update | Longest wait for a way |
|---|---|---|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 78,000 | 6 | 0.5 | 0.00 | 0% | 0 (0) | 0 (0) | 0 ms (0 ms) |
| battle, 145 players | 400000 | 98,000 | 121 | 9.9 | 0.27 | 0% | 213 (267) | 926 (1,976) | 50 ms (50 ms) |
| dusk, 400 players | 400000 | 100,000 | 120 | 10.0 | 0.08 | 32% | 3,894 (11,457) | 12,000 (12,015) | 50 ms (50 ms) |

## World changes that players see

Every change is saved and then sent to everyone in its place. The time starts when the first action of the update reaches the server.

| Crowd | Memory setting | 99% of changes sent within (limit 100 ms) | Slowest | Whole places saved | Time to make one | Size of one |
|---|---|---|---|---|---|---|
| normal, 65 players | 400000 | 59 ms (59 ms) | 64 ms (70 ms) | 0 (0) | 0.0 ms (0.0 ms) | 0 kB (0 kB) |
| battle, 145 players | 400000 | 60 ms (61 ms) | 90 ms (100 ms) | 14 (14) | 6.7 ms (7.6 ms) | 66 kB (68 kB) |
| dusk, 400 players | 400000 | 65 ms (65 ms) | 101 ms (106 ms) | 14 (14) | 6.6 ms (7.1 ms) | 67 kB (67 kB) |

## Every attempt

| Crowd | Memory setting | Set | Most processor time others took | Latest turn of a bot | Used |
|---|---|---|---|---|---|
| normal, 65 players | 400000 | 1 | 1.54% | 52 ms | no, disturbed |
| normal, 65 players | 400000 | 2 | 4.51% | 82 ms | no, disturbed |
| normal, 65 players | 400000 | 3 | 0.40% | 57 ms | yes |
| battle, 145 players | 400000 | 1 | 0.31% | 70 ms | yes |
| dusk, 400 players | 400000 | 1 | 0.24% | 136 ms | yes |

A bot's turn comes every 50 ms. A turn that is much later than that means the bots, not the server, were slow. The start of the run, when the bots are still warming up, counts too.
