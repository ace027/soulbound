# Region server timing

One region, updated 20 times a second in real time, with 1,000 skills. Bots play over a local network connection with 40 ms delay each way, give or take 10 ms, and 1% of packets lost each way.
5 seeds per row, 60 s of warm-up and 300 s measured (6,000 updates). Numbers are the median run, with the worst run in brackets. Processor: Intel(R) Xeon(R) Processor @ 2.10GHz, two cores for the server and two for the bots.

Parts: ground `settlements`, nearby updates `changes`, saving `postgres`.

## Against the plan's limits

| Crowd | Memory setting | 99% of updates within (limit 25 ms) | Slowest update (limit 100 ms) | 99% of results sent within (limit 100 ms) | Data per player (limit 60 kB/s) | Correct in every run |
|---|---|---|---|---|---|---|
| dusk, 800 players | 400000 | 28.3 ms (30.2 ms) | 37.9 ms (73.5 ms) | 65 ms (67 ms) | 24.9 kB (25.0 kB) | yes |

Correct means: every stat matches a recount from the action log, a replay of the log ends with the same world, and every action got exactly one result. With saving on, every player also ended with exactly the levels, skills, evolutions and deaths they had been shown. With settlements, every player also ended with the same place as the server, and so did the database.

## Processor and memory for one region

| Crowd | Memory setting | Typical update | Cores used | Memory in use | New memory a second | Clean-ups (small, medium, full) | Total clean-up pause |
|---|---|---|---|---|---|---|---|
| dusk, 800 players | 400000 | 17.2 ms (18.9 ms) | 0.45 (0.49) | 129 MB (130 MB) | 4.02 MB (4.02 MB) | 116, 180, 3 | 507 ms (622 ms) |

Medium and full clean-ups are counted once each.

## Where the time goes

99% of updates spend at most this many milliseconds in each part (median run).

| Crowd | Memory setting | Receive | Creatures | Squads | Move | Combat | Stats | WorldChanges | Saving | Nearby | Sending | Log |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| dusk, 800 players | 400000 | 0.34 | 0.15 | 0.23 | 0.84 | 1.45 | 1.54 | 0.56 | 0.40 | 10.41 | 14.84 | 0.04 |

## Saving

PostgreSQL on this machine, on the server's two cores, with 5 ms added to every wait for the disk. The load is 10 times the simulator's rate of permanent gains, which is the one that counts.

| Crowd | Memory setting | 99% of permanent gains shown within (limit 100 ms) | Slowest gain shown | 99% of saves done within | Slowest save | Data saved a second | Database log a second | Size of a player | Cores the database used |
|---|---|---|---|---|---|---|---|---|---|
| dusk, 800 players | 400000 | 74 ms (75 ms) | 82 ms (96 ms) | 12.5 ms (12.7 ms) | 44 ms (55 ms) | 153 kB (153 kB) | 184 kB (185 kB) | 0.9 kB (0.9 kB) | 0.02 (0.02) |

A gain's time starts when the action behind it reaches the server, so it includes the wait for the next update.

## The slowest update of every run

| Crowd | Memory setting | Seed | Time | Longest part | Memory clean-up in it | Updates over 25 ms |
|---|---|---|---|---|---|---|
| dusk, 800 players | 400000 | 1 | 73.5 ms | Sending, 30.7 ms | 0.0 ms | 386 |
| dusk, 800 players | 400000 | 2 | 37.2 ms | Sending, 26.7 ms | 0.0 ms | 235 |
| dusk, 800 players | 400000 | 3 | 37.3 ms | Sending, 19.6 ms | 0.0 ms | 387 |
| dusk, 800 players | 400000 | 4 | 37.9 ms | Sending, 17.4 ms | 0.0 ms | 122 |
| dusk, 800 players | 400000 | 5 | 39.8 ms | Sending, 29.4 ms | 0.0 ms | 92 |

## The load that was played

Per second, median run, with the plan's number in brackets.

| Crowd | Memory setting | Player hits | Squad hits | Creature hits | Stat changes | Actions that change the world | Falls | Permanent gains to save |
|---|---|---|---|---|---|---|---|---|
| dusk, 800 players | 400000 | 3,999 (4,000) | 240 (240) | 63 (67) | 12,602 (12,613) | 40 (40) | 1054 | 9.2 |

## Permanent gains to save

Per second in the first and in the last measured minute, median run.

| Crowd | Memory setting | Level | Skill | Evolution | Death |
|---|---|---|---|---|---|
| dusk, 800 players | 400000 | 5.5 to 4.9 | 14.0 to 0.6 | 0.2 to 0.3 | 0.1 to 0.1 |

## What players see around them

A picture is one complete nearby update. The player's side checks every picture against a number the server sends with it, and one that differs makes the run not correct.

| Crowd | Memory setting | Fighters in view | Hits seen a second | Updates that gave a picture | The same, for the worst-off player | Longest wait for a new picture |
|---|---|---|---|---|---|---|
| dusk, 800 players | 400000 | 229 | 847 | 98.5% | 97.9% | 450 ms (550 ms) |

## World changes and squad ways

The whole run, warm-up included. Median run, with the worst run in brackets. A point is one square metre a search looked at.

| Crowd | Memory setting | Pieces that can change | Pieces changed a second | Ground changes a second | Searches a second | Searches that stopped short of the goal | Points per search | Most points in one update | Longest wait for a way |
|---|---|---|---|---|---|---|---|---|---|
| dusk, 800 players | 400000 | 100,000 | 120 | 10.0 | 0.13 | 3% | 655 (1,665) | 12,000 (12,000) | 50 ms (50 ms) |

## World changes that players see

Every change is saved and then sent to everyone in its place. The time starts when the first action of the update reaches the server.

| Crowd | Memory setting | 99% of changes sent within (limit 100 ms) | Slowest | Whole places saved | Time to make one | Size of one |
|---|---|---|---|---|---|---|
| dusk, 800 players | 400000 | 77 ms (79 ms) | 88 ms (147 ms) | 14 (14) | 6.6 ms (7.8 ms) | 67 kB (69 kB) |

## Every attempt

| Crowd | Memory setting | Set | Most processor time others took | Latest turn of a bot | Used |
|---|---|---|---|---|---|
| dusk, 800 players | 400000 | 1 | 0.29% | 1448 ms | yes |

A bot's turn comes every 50 ms. A turn that is much later than that means the bots, not the server, were slow. The start of the run, when the bots are still warming up, counts too.
