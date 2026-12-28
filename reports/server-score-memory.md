# Region server timing

One region, updated 20 times a second in real time, with 1,000 skills. Bots play over a local network connection with 40 ms delay each way, give or take 10 ms, and 1% of packets lost each way.
1 seed per row, 60 s of warm-up and 17940 s measured (358,800 updates). Numbers are the median run, with the worst run in brackets. Processor: Intel(R) Xeon(R) Processor @ 2.10GHz, two cores for the server and two for the bots.

Parts: ground `settlements`, nearby updates `changes`, saving `postgres`.

## Against the plan's limits

| Crowd | Memory setting | 99% of updates within (limit 25 ms) | Slowest update (limit 100 ms) | 99% of results sent within (limit 100 ms) | Data per player (limit 60 kB/s) | Correct in every run |
|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 5.0 ms (5.0 ms) | 32.6 ms (32.6 ms) | 52 ms (52 ms) | 9.3 kB (9.3 kB) | yes |

Correct means: every stat matches a recount from the action log, a replay of the log ends with the same world, and every action got exactly one result. With saving on, every player also ended with exactly the levels, skills, evolutions and deaths they had been shown. With settlements, every player also ended with the same place as the server, and so did the database.

## Processor and memory for one region

| Crowd | Memory setting | Typical update | Cores used | Memory in use | New memory a second | Clean-ups (small, medium, full) | Total clean-up pause |
|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 2.8 ms (2.8 ms) | 0.11 (0.11) | 513 MB (513 MB) | 0.96 MB (0.96 MB) | 2880, 1262, 40 | 5052 ms (5052 ms) |

Medium and full clean-ups are counted once each.

## Where the time goes

99% of updates spend at most this many milliseconds in each part (median run).

| Crowd | Memory setting | Receive | Creatures | Squads | Move | Combat | Stats | WorldChanges | Saving | Nearby | Sending | Log |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 0.10 | 0.05 | 0.04 | 0.33 | 0.12 | 0.44 | 0.53 | 0.21 | 1.03 | 2.48 | 0.02 |

## Saving

PostgreSQL on this machine, on the server's two cores, with 5 ms added to every wait for the disk. The load is 10 times the simulator's rate of permanent gains, which is the one that counts.

| Crowd | Memory setting | 99% of permanent gains shown within (limit 100 ms) | Slowest gain shown | 99% of saves done within | Slowest save | Data saved a second | Database log a second | Size of a player | Cores the database used |
|---|---|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 60 ms (60 ms) | 535 ms (535 ms) | 10.1 ms (10.1 ms) | 487 ms (487 ms) | 37 kB (37 kB) | 47 kB (47 kB) | 1.2 kB (1.2 kB) | 0.02 (0.02) |

A gain's time starts when the action behind it reaches the server, so it includes the wait for the next update.

## The slowest update of every run

| Crowd | Memory setting | Seed | Time | Longest part | Memory clean-up in it | Updates over 25 ms |
|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 1 | 32.6 ms | Sending, 19.9 ms | 0.0 ms | 1 |

## The load that was played

Per second, median run, with the plan's number in brackets.

| Crowd | Memory setting | Player hits | Squad hits | Creature hits | Stat changes | Actions that change the world | Falls | Permanent gains to save |
|---|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 410 (432) | 48 (48) | 66 (67) | 1,458 (1,527) | 40 (40) | 111 | 1.0 |

## Permanent gains to save

Per second in the first and in the last measured minute, median run.

| Crowd | Memory setting | Level | Skill | Evolution | Death |
|---|---|---|---|---|---|
| battle, 145 players | 400000 | 0.9 to 0.8 | 3.2 to 0.1 | 0.0 to 0.0 | 0.0 to 0.0 |

## What players see around them

A picture is one complete nearby update. The player's side checks every picture against a number the server sends with it, and one that differs makes the run not correct.

| Crowd | Memory setting | Fighters in view | Hits seen a second | Updates that gave a picture | The same, for the worst-off player | Longest wait for a new picture |
|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 76 | 236 | 99.0% | 99.0% | 250 ms (250 ms) |

## World changes and squad ways

The whole run, warm-up included. Median run, with the worst run in brackets. A point is one square metre a search looked at.

| Crowd | Memory setting | Pieces that can change | Pieces changed a second | Ground changes a second | Searches a second | Searches that stopped short of the goal | Points per search | Most points in one update | Longest wait for a way |
|---|---|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 98,000 | 120 | 10.0 | 0.01 | 0% | 195 (195) | 905 (905) | 50 ms (50 ms) |

## World changes that players see

Every change is saved and then sent to everyone in its place. The time starts when the first action of the update reaches the server.

| Crowd | Memory setting | 99% of changes sent within (limit 100 ms) | Slowest | Whole places saved | Time to make one | Size of one |
|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 60 ms (60 ms) | 535 ms (535 ms) | 718 (718) | 14.2 ms (14.2 ms) | 108 kB (108 kB) |

## Memory over a long run

Each number is the average of one minute. The test's own notes are left out, because the game's server would not have them.

| Crowd | Memory setting | Seed | What | 10th minute | Highest after it | Last minute | Growth from the 10th to the last (limit 5%) |
|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 1 | All memory | 104.7 MB | 131.2 MB | 124.0 MB | +18.5% |
| battle, 145 players | 400000 | 1 | The game's data in .NET | 19.7 MB | 39.4 MB | 30.4 MB | +54.0% |

## What kind of memory grows

**Read this with care:** in this run the test's own notes grew between the two stretches, which makes the change in all memory look smaller than it is. Corrected for that it is about +2.5%. See `server/README.md`, "Memory over two hours, and over five".

Averages of minutes 121 to 180 and 241 to 300, warm-up included. For all memory, under 2% means that it levels off, and 2% or more that it keeps climbing.

The .NET lines come from the server itself, the system lines from the map that Linux keeps of its memory. The test's own notes are left out of both. The two ways of counting overlap and are not meant to add up.

| Crowd | Memory setting | Seed | What | Minutes 121 to 180 | Minutes 241 to 300 | Change | Share of the first |
|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 1 | All memory | 122.3 MB | 123.5 MB | +1.2 MB | +1.0% |
| battle, 145 players | 400000 | 1 | .NET: memory it holds | 34.7 MB | 37.1 MB | +2.5 MB | +7.1% |
| battle, 145 players | 400000 | 1 | .NET: still in use after the newest full clean-up | 15.5 MB | 15.8 MB | +0.3 MB | +1.8% |
| battle, 145 players | 400000 | 1 | .NET: gaps after the newest full clean-up | 6.2 MB | 8.5 MB | +2.3 MB | +37.4% |
| battle, 145 players | 400000 | 1 | System: .NET's objects | 32.5 MB | 33.0 MB | +0.6 MB | +1.8% |
| battle, 145 players | 400000 | 1 | System: compiled code | 16.6 MB | 16.7 MB | +0.1 MB | +0.3% |
| battle, 145 players | 400000 | 1 | System: program files | 45.2 MB | 45.2 MB | +0.0 MB | +0.0% |
| battle, 145 players | 400000 | 1 | System: heap of other libraries | 4.6 MB | 4.6 MB | +0.0 MB | +0.0% |
| battle, 145 players | 400000 | 1 | System: the same, set aside per thread | 0.0 MB | 0.0 MB | +0.0 MB | - |
| battle, 145 players | 400000 | 1 | System: other nameless memory | 23.3 MB | 23.8 MB | +0.5 MB | +2.3% |
| battle, 145 players | 400000 | 1 | System: main stack | 0.1 MB | 0.1 MB | +0.0 MB | +0.0% |

## Every attempt

| Crowd | Memory setting | Set | Most processor time others took | Latest turn of a bot | Used |
|---|---|---|---|---|---|
| battle, 145 players | 400000 | 1 | 0.07% | 54 ms | yes |

A bot's turn comes every 50 ms. A turn that is much later than that means the bots, not the server, were slow. The start of the run, when the bots are still warming up, counts too.
