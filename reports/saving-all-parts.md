# Region server timing

One region, updated 20 times a second in real time, with 1,000 skills. Bots play over a local network connection with 40 ms delay each way, give or take 10 ms, and 1% of packets lost each way.
1 seed per row, 60 s of warm-up and 300 s measured (6,000 updates). Numbers are the median run, with the worst run in brackets. Processor: Intel(R) Xeon(R) Processor @ 2.10GHz, two cores for the server and two for the bots.

Parts: ground `settlements`, nearby updates `changes`, saving `postgres`.

## Against the plan's limits

| Crowd | Memory setting | 99% of updates within (limit 25 ms) | Slowest update (limit 100 ms) | 99% of results sent within (limit 100 ms) | Data per player (limit 60 kB/s) | Correct in every run |
|---|---|---|---|---|---|---|
| dusk, 400 players | 400000 | 11.0 ms (11.0 ms) | 34.6 ms (34.6 ms) | 57 ms (57 ms) | 14.2 kB (14.2 kB) | yes |

Correct means: every stat matches a recount from the action log, a replay of the log ends with the same world, and every action got exactly one result. With saving on, every player also ended with exactly the levels, skills, evolutions and deaths they had been shown.

## Processor and memory for one region

| Crowd | Memory setting | Typical update | Cores used | Memory in use | New memory a second | Clean-ups (small, medium, full) | Total clean-up pause |
|---|---|---|---|---|---|---|---|
| dusk, 400 players | 400000 | 6.8 ms (6.8 ms) | 0.20 (0.20) | 100 MB (100 MB) | 2.38 MB (2.38 MB) | 34, 145, 2 | 327 ms (327 ms) |

Medium and full clean-ups are counted once each.

## Where the time goes

99% of updates spend at most this many milliseconds in each part (median run).

| Crowd | Memory setting | Receive | Creatures | Squads | Move | Combat | Stats | WorldChanges | Saving | Nearby | Sending | Log |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| dusk, 400 players | 400000 | 0.15 | 0.08 | 0.11 | 0.52 | 0.34 | 0.80 | 0.49 | 0.23 | 3.78 | 6.00 | 0.03 |

## Saving

PostgreSQL on this machine, on the server's two cores, with 5 ms added to every wait for the disk. The load is 10 times the simulator's rate of permanent gains, which is the one that counts.

| Crowd | Memory setting | 99% of permanent gains shown within (limit 100 ms) | Slowest gain shown | 99% of saves done within | Slowest save | Data saved a second | Database log a second | Size of a player | Cores the database used |
|---|---|---|---|---|---|---|---|---|---|
| dusk, 400 players | 400000 | 63 ms (63 ms) | 108 ms (108 ms) | 12.8 ms (12.8 ms) | 51 ms (51 ms) | 80 kB (80 kB) | 91 kB (91 kB) | 0.9 kB (0.9 kB) | 0.02 (0.02) |

A gain's time starts when the action behind it reaches the server, so it includes the wait for the next update.

## The slowest update of every run

| Crowd | Memory setting | Seed | Time | Longest part | Memory clean-up in it | Updates over 25 ms |
|---|---|---|---|---|---|---|
| dusk, 400 players | 400000 | 1 | 34.6 ms | Sending, 16.1 ms | 5.8 ms | 1 |

## The load that was played

Per second, median run, with the plan's number in brackets.

| Crowd | Memory setting | Player hits | Squad hits | Creature hits | Stat changes | Actions that change the world | Falls | Permanent gains to save |
|---|---|---|---|---|---|---|---|---|
| dusk, 400 players | 400000 | 1,998 (2,000) | 240 (240) | 62 (67) | 6,597 (6,613) | 41 (40) | 482 | 4.5 |

## Permanent gains to save

Per second in the first and in the last measured minute, median run.

| Crowd | Memory setting | Level | Skill | Evolution | Death |
|---|---|---|---|---|---|
| dusk, 400 players | 400000 | 3.6 to 2.4 | 7.0 to 0.3 | 0.4 to 0.0 | 0.0 to 0.0 |

## What players see around them

A picture is one complete nearby update. The player's side checks every picture against a number the server sends with it, and one that differs makes the run not correct.

| Crowd | Memory setting | Fighters in view | Hits seen a second | Updates that gave a picture | The same, for the worst-off player | Longest wait for a new picture |
|---|---|---|---|---|---|---|
| dusk, 400 players | 400000 | 149 | 455 | 99.0% | 98.6% | 200 ms (200 ms) |

## World changes and squad ways

The whole run, warm-up included. Median run, with the worst run in brackets. A point is one square metre a search looked at.

| Crowd | Memory setting | Pieces that can change | Pieces changed a second | Ground changes a second | Searches a second | Searches that stopped short of the goal | Points per search | Most points in one update | Longest wait for a way |
|---|---|---|---|---|---|---|---|---|---|
| dusk, 400 players | 400000 | 100,000 | 121 | 10.1 | 0.04 | 69% | 8,386 (8,386) | 12,000 (12,000) | 50 ms (50 ms) |

## Every attempt

| Crowd | Memory setting | Set | Most processor time others took | Latest turn of a bot | Used |
|---|---|---|---|---|---|
| dusk, 400 players | 400000 | 1 | 0.09% | 53 ms | yes |

A bot's turn comes every 50 ms. A turn that is much later than that means the bots, not the server, were slow. The start of the run, when the bots are still warming up, counts too.
