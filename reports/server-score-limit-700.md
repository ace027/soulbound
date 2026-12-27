# Region server timing

One region, updated 20 times a second in real time, with 1,000 skills. Bots play over a local network connection with 40 ms delay each way, give or take 10 ms, and 1% of packets lost each way.
5 seeds per row, 60 s of warm-up and 300 s measured (6,000 updates). Numbers are the median run, with the worst run in brackets. Processor: Intel(R) Xeon(R) Processor @ 2.10GHz, two cores for the server and two for the bots.

Parts: ground `settlements`, nearby updates `changes`, saving `postgres`.

## Against the plan's limits

| Crowd | Memory setting | 99% of updates within (limit 25 ms) | Slowest update (limit 100 ms) | 99% of results sent within (limit 100 ms) | Data per player (limit 60 kB/s) | Correct in every run |
|---|---|---|---|---|---|---|
| dusk, 700 players | 400000 | 20.1 ms (23.8 ms) | 32.7 ms (124.9 ms) | 61 ms (62 ms) | 21.9 kB (22.1 kB) | yes |

Correct means: every stat matches a recount from the action log, a replay of the log ends with the same world, and every action got exactly one result. With saving on, every player also ended with exactly the levels, skills, evolutions and deaths they had been shown. With settlements, every player also ended with the same place as the server, and so did the database.

## Processor and memory for one region

| Crowd | Memory setting | Typical update | Cores used | Memory in use | New memory a second | Clean-ups (small, medium, full) | Total clean-up pause |
|---|---|---|---|---|---|---|---|
| dusk, 700 players | 400000 | 13.2 ms (13.5 ms) | 0.36 (0.37) | 124 MB (124 MB) | 3.53 MB (3.54 MB) | 242, 22, 3 | 371 ms (415 ms) |

Medium and full clean-ups are counted once each.

## Where the time goes

99% of updates spend at most this many milliseconds in each part (median run).

| Crowd | Memory setting | Receive | Creatures | Squads | Move | Combat | Stats | WorldChanges | Saving | Nearby | Sending | Log |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| dusk, 700 players | 400000 | 0.29 | 0.13 | 0.17 | 0.69 | 0.77 | 1.26 | 0.52 | 0.32 | 7.37 | 9.90 | 0.04 |

## Saving

PostgreSQL on this machine, on the server's two cores, with 5 ms added to every wait for the disk. The load is 10 times the simulator's rate of permanent gains, which is the one that counts.

| Crowd | Memory setting | 99% of permanent gains shown within (limit 100 ms) | Slowest gain shown | 99% of saves done within | Slowest save | Data saved a second | Database log a second | Size of a player | Cores the database used |
|---|---|---|---|---|---|---|---|---|---|
| dusk, 700 players | 400000 | 68 ms (69 ms) | 75 ms (164 ms) | 13.0 ms (13.1 ms) | 44 ms (62 ms) | 135 kB (135 kB) | 164 kB (165 kB) | 0.9 kB (0.9 kB) | 0.02 (0.02) |

A gain's time starts when the action behind it reaches the server, so it includes the wait for the next update.

## The slowest update of every run

| Crowd | Memory setting | Seed | Time | Longest part | Memory clean-up in it | Updates over 25 ms |
|---|---|---|---|---|---|---|
| dusk, 700 players | 400000 | 1 | 29.7 ms | Sending, 16.0 ms | 0.0 ms | 3 |
| dusk, 700 players | 400000 | 2 | 31.4 ms | Sending, 17.0 ms | 0.0 ms | 7 |
| dusk, 700 players | 400000 | 3 | 34.6 ms | Sending, 12.5 ms | 0.0 ms | 44 |
| dusk, 700 players | 400000 | 4 | 124.9 ms | Nearby, 82.9 ms | 0.0 ms | 17 |
| dusk, 700 players | 400000 | 5 | 32.7 ms | Sending, 18.2 ms | 0.0 ms | 4 |

## The load that was played

Per second, median run, with the plan's number in brackets.

| Crowd | Memory setting | Player hits | Squad hits | Creature hits | Stat changes | Actions that change the world | Falls | Permanent gains to save |
|---|---|---|---|---|---|---|---|---|
| dusk, 700 players | 400000 | 3,498 (3,500) | 240 (240) | 63 (67) | 11,101 (11,113) | 40 (40) | 908 | 8.1 |

## Permanent gains to save

Per second in the first and in the last measured minute, median run.

| Crowd | Memory setting | Level | Skill | Evolution | Death |
|---|---|---|---|---|---|
| dusk, 700 players | 400000 | 4.8 to 4.2 | 12.2 to 0.5 | 0.2 to 0.3 | 0.0 to 0.1 |

## What players see around them

A picture is one complete nearby update. The player's side checks every picture against a number the server sends with it, and one that differs makes the run not correct.

| Crowd | Memory setting | Fighters in view | Hits seen a second | Updates that gave a picture | The same, for the worst-off player | Longest wait for a new picture |
|---|---|---|---|---|---|---|
| dusk, 700 players | 400000 | 209 | 752 | 98.9% | 98.4% | 250 ms (300 ms) |

## World changes and squad ways

The whole run, warm-up included. Median run, with the worst run in brackets. A point is one square metre a search looked at.

| Crowd | Memory setting | Pieces that can change | Pieces changed a second | Ground changes a second | Searches a second | Searches that stopped short of the goal | Points per search | Most points in one update | Longest wait for a way |
|---|---|---|---|---|---|---|---|---|---|
| dusk, 700 players | 400000 | 100,000 | 121 | 9.9 | 0.06 | 1% | 357 (1,233) | 12,000 (12,000) | 50 ms (50 ms) |

## World changes that players see

Every change is saved and then sent to everyone in its place. The time starts when the first action of the update reaches the server.

| Crowd | Memory setting | 99% of changes sent within (limit 100 ms) | Slowest | Whole places saved | Time to make one | Size of one |
|---|---|---|---|---|---|---|
| dusk, 700 players | 400000 | 69 ms (73 ms) | 95 ms (180 ms) | 14 (14) | 7.5 ms (7.8 ms) | 66 kB (68 kB) |

## Every attempt

| Crowd | Memory setting | Set | Most processor time others took | Latest turn of a bot | Used |
|---|---|---|---|---|---|
| dusk, 700 players | 400000 | 1 | 0.31% | 851 ms | yes |

A bot's turn comes every 50 ms. A turn that is much later than that means the bots, not the server, were slow. The start of the run, when the bots are still warming up, counts too.
