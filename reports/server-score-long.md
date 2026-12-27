# Region server timing

One region, updated 20 times a second in real time, with 1,000 skills. Bots play over a local network connection with 40 ms delay each way, give or take 10 ms, and 1% of packets lost each way.
1 seed per row, 60 s of warm-up and 7200 s measured (144,000 updates). Numbers are the median run, with the worst run in brackets. Processor: Intel(R) Xeon(R) Processor @ 2.10GHz, two cores for the server and two for the bots.

Parts: ground `settlements`, nearby updates `changes`, saving `postgres`.

## Against the plan's limits

| Crowd | Memory setting | 99% of updates within (limit 25 ms) | Slowest update (limit 100 ms) | 99% of results sent within (limit 100 ms) | Data per player (limit 60 kB/s) | Correct in every run |
|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 5.3 ms (5.3 ms) | 45.8 ms (45.8 ms) | 52 ms (52 ms) | 9.3 kB (9.3 kB) | yes |

Correct means: every stat matches a recount from the action log, a replay of the log ends with the same world, and every action got exactly one result. With saving on, every player also ended with exactly the levels, skills, evolutions and deaths they had been shown. With settlements, every player also ended with the same place as the server, and so did the database.

## Processor and memory for one region

| Crowd | Memory setting | Typical update | Cores used | Memory in use | New memory a second | Clean-ups (small, medium, full) | Total clean-up pause |
|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 3.0 ms (3.0 ms) | 0.11 (0.11) | 270 MB (270 MB) | 0.95 MB (0.95 MB) | 15, 1621, 16 | 2249 ms (2249 ms) |

Medium and full clean-ups are counted once each.

## Where the time goes

99% of updates spend at most this many milliseconds in each part (median run).

| Crowd | Memory setting | Receive | Creatures | Squads | Move | Combat | Stats | WorldChanges | Saving | Nearby | Sending | Log |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 0.11 | 0.05 | 0.04 | 0.35 | 0.13 | 0.50 | 0.55 | 0.23 | 1.23 | 2.61 | 0.02 |

## Saving

PostgreSQL on this machine, on the server's two cores, with 5 ms added to every wait for the disk. The load is 10 times the simulator's rate of permanent gains, which is the one that counts.

| Crowd | Memory setting | 99% of permanent gains shown within (limit 100 ms) | Slowest gain shown | 99% of saves done within | Slowest save | Data saved a second | Database log a second | Size of a player | Cores the database used |
|---|---|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 60 ms (60 ms) | 436 ms (436 ms) | 10.3 ms (10.3 ms) | 487 ms (487 ms) | 28 kB (28 kB) | 44 kB (44 kB) | 0.9 kB (0.9 kB) | 0.02 (0.02) |

A gain's time starts when the action behind it reaches the server, so it includes the wait for the next update.

## The slowest update of every run

| Crowd | Memory setting | Seed | Time | Longest part | Memory clean-up in it | Updates over 25 ms |
|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 1 | 45.8 ms | Sending, 0.8 ms | 0.0 ms | 2 |

## The load that was played

Per second, median run, with the plan's number in brackets.

| Crowd | Memory setting | Player hits | Squad hits | Creature hits | Stat changes | Actions that change the world | Falls | Permanent gains to save |
|---|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 411 (432) | 48 (48) | 65 (67) | 1,459 (1,527) | 40 (40) | 112 | 1.0 |

## Permanent gains to save

Per second in the first and in the last measured minute, median run.

| Crowd | Memory setting | Level | Skill | Evolution | Death |
|---|---|---|---|---|---|
| battle, 145 players | 400000 | 0.9 to 0.8 | 3.3 to 0.1 | 0.0 to 0.0 | 0.0 to 0.0 |

## What players see around them

A picture is one complete nearby update. The player's side checks every picture against a number the server sends with it, and one that differs makes the run not correct.

| Crowd | Memory setting | Fighters in view | Hits seen a second | Updates that gave a picture | The same, for the worst-off player | Longest wait for a new picture |
|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 76 | 236 | 99.0% | 98.9% | 250 ms (250 ms) |

## World changes and squad ways

The whole run, warm-up included. Median run, with the worst run in brackets. A point is one square metre a search looked at.

| Crowd | Memory setting | Pieces that can change | Pieces changed a second | Ground changes a second | Searches a second | Searches that stopped short of the goal | Points per search | Most points in one update | Longest wait for a way |
|---|---|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 98,000 | 120 | 10.0 | 0.00 | 0% | 264 (264) | 615 (615) | 50 ms (50 ms) |

## World changes that players see

Every change is saved and then sent to everyone in its place. The time starts when the first action of the update reaches the server.

| Crowd | Memory setting | 99% of changes sent within (limit 100 ms) | Slowest | Whole places saved | Time to make one | Size of one |
|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 60 ms (60 ms) | 526 ms (526 ms) | 289 (289) | 8.9 ms (8.9 ms) | 103 kB (103 kB) |

## Memory over a long run

Each number is the average of one minute. The test's own notes are left out, because the game's server would not have them.

| Crowd | Memory setting | Seed | What | 10th minute | Highest after it | Last minute | Growth from the 10th to the last (limit 5%) |
|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 1 | All memory | 107.0 MB | 124.6 MB | 114.0 MB | +6.5% |
| battle, 145 players | 400000 | 1 | The game's data in .NET | 18.5 MB | 35.7 MB | 19.1 MB | +3.4% |

## Every attempt

| Crowd | Memory setting | Set | Most processor time others took | Latest turn of a bot | Used |
|---|---|---|---|---|---|
| battle, 145 players | 400000 | 1 | 0.10% | 56 ms | yes |

A bot's turn comes every 50 ms. A turn that is much later than that means the bots, not the server, were slow. The start of the run, when the bots are still warming up, counts too.
