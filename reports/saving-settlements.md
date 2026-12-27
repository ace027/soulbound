# Region server timing

One region, updated 20 times a second in real time, with 1,000 skills. Bots play over a local network connection with 40 ms delay each way, give or take 10 ms, and 1% of packets lost each way.
1 seed per row, 60 s of warm-up and 300 s measured (6,000 updates). Numbers are the median run, with the worst run in brackets. Processor: Intel(R) Xeon(R) Processor @ 2.10GHz, two cores for the server and two for the bots.

Parts: ground `settlements`, nearby updates `none`, saving `postgres`. `none` and `field` are stand-ins, so this is not a pass or fail for the plan yet.

## Against the plan's limits

| Crowd | Memory setting | 99% of updates within (limit 25 ms) | Slowest update (limit 100 ms) | 99% of results sent within (limit 100 ms) | Data per player (limit 60 kB/s) | Correct in every run |
|---|---|---|---|---|---|---|
| dusk, 400 players | default | 6.2 ms (6.2 ms) | 69.3 ms (69.3 ms) | 53 ms (53 ms) | 1.5 kB (1.5 kB) | yes |
| dusk, 400 players | 400000 | 6.6 ms (6.6 ms) | 12.0 ms (12.0 ms) | 52 ms (52 ms) | 1.5 kB (1.5 kB) | yes |

Correct means: every stat matches a recount from the action log, a replay of the log ends with the same world, and every action got exactly one result. With saving on, every player also ended with exactly the levels, skills, evolutions and deaths they had been shown.

## Processor and memory for one region

| Crowd | Memory setting | Typical update | Cores used | Memory in use | New memory a second | Clean-ups (small, medium, full) | Total clean-up pause |
|---|---|---|---|---|---|---|---|
| dusk, 400 players | default | 3.2 ms (3.2 ms) | 0.12 (0.12) | 219 MB (219 MB) | 1.40 MB (1.40 MB) | 2, 1, 1 | 77 ms (77 ms) |
| dusk, 400 players | 400000 | 3.3 ms (3.3 ms) | 0.12 (0.12) | 98 MB (98 MB) | 1.40 MB (1.40 MB) | 45, 60, 1 | 174 ms (174 ms) |

Medium and full clean-ups are counted once each.

## Where the time goes

99% of updates spend at most this many milliseconds in each part (median run).

| Crowd | Memory setting | Receive | Creatures | Squads | Move | Combat | Stats | WorldChanges | Saving | Sending | Log |
|---|---|---|---|---|---|---|---|---|---|---|---|
| dusk, 400 players | default | 0.14 | 0.07 | 0.10 | 0.47 | 0.35 | 0.76 | 0.45 | 0.20 | 4.41 | 0.03 |
| dusk, 400 players | 400000 | 0.19 | 0.12 | 0.14 | 0.46 | 0.33 | 1.03 | 0.46 | 0.22 | 4.67 | 0.04 |

## Saving

PostgreSQL on this machine, on the server's two cores, with 5 ms added to every wait for the disk. The load is 10 times the simulator's rate of permanent gains, which is the one that counts.

| Crowd | Memory setting | 99% of permanent gains shown within (limit 100 ms) | Slowest gain shown | 99% of saves done within | Slowest save | Data saved a second | Database log a second | Size of a player | Cores the database used |
|---|---|---|---|---|---|---|---|---|---|
| dusk, 400 players | default | 61 ms (61 ms) | 125 ms (125 ms) | 10.5 ms (10.5 ms) | 52 ms (52 ms) | 80 kB (80 kB) | 91 kB (91 kB) | 0.9 kB (0.9 kB) | 0.02 (0.02) |
| dusk, 400 players | 400000 | 61 ms (61 ms) | 62 ms (62 ms) | 10.7 ms (10.7 ms) | 42 ms (42 ms) | 80 kB (80 kB) | 91 kB (91 kB) | 0.9 kB (0.9 kB) | 0.02 (0.02) |

A gain's time starts when the action behind it reaches the server, so it includes the wait for the next update.

## The slowest update of every run

| Crowd | Memory setting | Seed | Time | Longest part | Memory clean-up in it | Updates over 25 ms |
|---|---|---|---|---|---|---|
| dusk, 400 players | default | 1 | 69.3 ms | Stats, 67.0 ms | 66.3 ms | 1 |
| dusk, 400 players | 400000 | 1 | 12.0 ms | Sending, 7.1 ms | 0.0 ms | 0 |

## The load that was played

Per second, median run, with the plan's number in brackets.

| Crowd | Memory setting | Player hits | Squad hits | Creature hits | Stat changes | Actions that change the world | Falls | Permanent gains to save |
|---|---|---|---|---|---|---|---|---|
| dusk, 400 players | default | 1,996 (2,000) | 240 (240) | 62 (67) | 6,593 (6,613) | 40 (40) | 484 | 4.5 |
| dusk, 400 players | 400000 | 1,998 (2,000) | 240 (240) | 62 (67) | 6,597 (6,613) | 40 (40) | 481 | 4.5 |

## Permanent gains to save

Per second in the first and in the last measured minute, median run.

| Crowd | Memory setting | Level | Skill | Evolution | Death |
|---|---|---|---|---|---|
| dusk, 400 players | default | 3.6 to 2.3 | 7.0 to 0.3 | 0.5 to 0.0 | 0.0 to 0.0 |
| dusk, 400 players | 400000 | 3.6 to 2.3 | 7.0 to 0.3 | 0.5 to 0.0 | 0.0 to 0.0 |

## World changes and squad ways

The whole run, warm-up included. Median run, with the worst run in brackets. A point is one square metre a search looked at.

| Crowd | Memory setting | Pieces that can change | Pieces changed a second | Ground changes a second | Searches a second | Searches that stopped short of the goal | Points per search | Most points in one update | Longest wait for a way |
|---|---|---|---|---|---|---|---|---|---|
| dusk, 400 players | default | 100,000 | 120 | 10.1 | 0.02 | 62% | 7,510 (7,510) | 12,000 (12,000) | 50 ms (50 ms) |
| dusk, 400 players | 400000 | 100,000 | 120 | 10.0 | 0.06 | 39% | 4,864 (4,864) | 12,000 (12,000) | 50 ms (50 ms) |

## Every attempt

| Crowd | Memory setting | Set | Most processor time others took | Latest turn of a bot | Used |
|---|---|---|---|---|---|
| dusk, 400 players | default | 1 | 0.06% | 22 ms | yes |
| dusk, 400 players | 400000 | 1 | 0.06% | 36 ms | yes |

A bot's turn comes every 50 ms. A turn that is much later than that means the bots, not the server, were slow. The start of the run, when the bots are still warming up, counts too.
