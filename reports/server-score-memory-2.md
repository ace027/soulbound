# Region server timing

One region, updated 20 times a second in real time, with 1,000 skills. Bots play over a local network connection with 40 ms delay each way, give or take 10 ms, and 1% of packets lost each way.
1 seed per row, 60 s of warm-up and 17940 s measured (358,800 updates). Numbers are the median run, with the worst run in brackets. Processor: Intel(R) Xeon(R) Processor @ 2.10GHz, two cores for the server and two for the bots.

Parts: ground `settlements`, nearby updates `changes`, saving `postgres`.

## Against the plan's limits

| Crowd | Memory setting | 99% of updates within (limit 25 ms) | Slowest update (limit 100 ms) | 99% of results sent within (limit 100 ms) | Data per player (limit 60 kB/s) | Correct in every run |
|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 4.5 ms (4.5 ms) | 37.0 ms (37.0 ms) | 52 ms (52 ms) | 9.3 kB (9.3 kB) | yes |

Correct means: every stat matches a recount from the action log, a replay of the log ends with the same world, and every action got exactly one result. With saving on, every player also ended with exactly the levels, skills, evolutions and deaths they had been shown. With settlements, every player also ended with the same place as the server, and so did the database.

## Processor and memory for one region

| Crowd | Memory setting | Typical update | Cores used | Memory in use | New memory a second | Clean-ups (small, medium, full) | Total clean-up pause |
|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 2.6 ms (2.6 ms) | 0.10 (0.10) | 517 MB (517 MB) | 0.92 MB (0.92 MB) | 3356, 614, 39 | 4045 ms (4045 ms) |

Medium and full clean-ups are counted once each.

## Where the time goes

99% of updates spend at most this many milliseconds in each part (median run).

| Crowd | Memory setting | Receive | Creatures | Squads | Move | Combat | Stats | WorldChanges | Saving | Nearby | Sending | Log |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 0.09 | 0.05 | 0.05 | 0.33 | 0.11 | 0.39 | 0.46 | 0.20 | 1.22 | 2.24 | 0.02 |

## Saving

PostgreSQL on this machine, on the server's two cores, with 5 ms added to every wait for the disk. The load is 10 times the simulator's rate of permanent gains, which is the one that counts.

| Crowd | Memory setting | 99% of permanent gains shown within (limit 100 ms) | Slowest gain shown | 99% of saves done within | Slowest save | Data saved a second | Database log a second | Size of a player | Cores the database used |
|---|---|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 59 ms (59 ms) | 135 ms (135 ms) | 10.0 ms (10.0 ms) | 199 ms (199 ms) | 39 kB (39 kB) | 48 kB (48 kB) | 1.3 kB (1.3 kB) | 0.02 (0.02) |

A gain's time starts when the action behind it reaches the server, so it includes the wait for the next update.

## The slowest update of every run

| Crowd | Memory setting | Seed | Time | Longest part | Memory clean-up in it | Updates over 25 ms |
|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 1 | 37.0 ms | Saving, 34.6 ms | 0.0 ms | 2 |

## The load that was played

Per second, median run, with the plan's number in brackets.

| Crowd | Memory setting | Player hits | Squad hits | Creature hits | Stat changes | Actions that change the world | Falls | Permanent gains to save |
|---|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 411 (432) | 48 (48) | 66 (67) | 1,460 (1,527) | 40 (40) | 90 | 1.0 |

## Permanent gains to save

Per second in the first and in the last measured minute, median run.

| Crowd | Memory setting | Level | Skill | Evolution | Death |
|---|---|---|---|---|---|
| battle, 145 players | 400000 | 0.9 to 0.7 | 3.3 to 0.1 | 0.0 to 0.0 | 0.0 to 0.0 |

## What players see around them

A picture is one complete nearby update. The player's side checks every picture against a number the server sends with it, and one that differs makes the run not correct.

| Crowd | Memory setting | Fighters in view | Hits seen a second | Updates that gave a picture | The same, for the worst-off player | Longest wait for a new picture |
|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 76 | 236 | 99.0% | 99.0% | 250 ms (250 ms) |

## World changes and squad ways

The whole run, warm-up included. Median run, with the worst run in brackets. A point is one square metre a search looked at.

| Crowd | Memory setting | Pieces that can change | Pieces changed a second | Ground changes a second | Searches a second | Searches that stopped short of the goal | Points per search | Most points in one update | Longest wait for a way |
|---|---|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 98,000 | 120 | 10.0 | 0.01 | 1% | 375 (375) | 12,000 (12,000) | 50 ms (50 ms) |

## World changes that players see

Every change is saved and then sent to everyone in its place. The time starts when the first action of the update reaches the server.

| Crowd | Memory setting | 99% of changes sent within (limit 100 ms) | Slowest | Whole places saved | Time to make one | Size of one |
|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 59 ms (59 ms) | 233 ms (233 ms) | 719 (719) | 34.6 ms (34.6 ms) | 109 kB (109 kB) |

## Memory over a long run

Each number is the average of one minute. The test's own notes are left out, because the game's server would not have them.

| Crowd | Memory setting | Seed | What | 10th minute | Highest after it | Last minute | Growth from the 10th to the last (limit 5%) |
|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 1 | All memory | 110.9 MB | 132.3 MB | 129.0 MB | +16.2% |
| battle, 145 players | 400000 | 1 | The game's data in .NET | 21.0 MB | 38.4 MB | 34.7 MB | +65.4% |

## What kind of memory grows

Averages of minutes 121 to 180 and 241 to 300, warm-up included. For all memory, under 2% means that it levels off, and 2% or more that it keeps climbing.

The .NET lines come from the server itself, the system lines from the map that Linux keeps of its memory. The test's own notes are left out of both. The two ways of counting overlap and are not meant to add up.

| Crowd | Memory setting | Seed | What | Minutes 121 to 180 | Minutes 241 to 300 | Change | Share of the first |
|---|---|---|---|---|---|---|---|
| battle, 145 players | 400000 | 1 | All memory | 124.2 MB | 123.0 MB | -1.2 MB | -1.0% |
| battle, 145 players | 400000 | 1 | .NET: memory it holds | 37.4 MB | 36.2 MB | -1.2 MB | -3.2% |
| battle, 145 players | 400000 | 1 | .NET: still in use after the newest full clean-up | 16.1 MB | 16.4 MB | +0.3 MB | +1.8% |
| battle, 145 players | 400000 | 1 | .NET: gaps after the newest full clean-up | 6.5 MB | 6.9 MB | +0.4 MB | +6.2% |
| battle, 145 players | 400000 | 1 | System: .NET's objects | 36.8 MB | 35.4 MB | -1.4 MB | -3.7% |
| battle, 145 players | 400000 | 1 | System: compiled code | 17.0 MB | 17.0 MB | +0.0 MB | +0.3% |
| battle, 145 players | 400000 | 1 | System: program files | 45.6 MB | 45.6 MB | +0.0 MB | +0.0% |
| battle, 145 players | 400000 | 1 | System: heap of other libraries | 4.5 MB | 4.5 MB | +0.0 MB | +0.0% |
| battle, 145 players | 400000 | 1 | System: the same, set aside per thread | 0.0 MB | 0.0 MB | +0.0 MB | - |
| battle, 145 players | 400000 | 1 | System: other nameless memory | 20.3 MB | 20.3 MB | +0.0 MB | +0.2% |
| battle, 145 players | 400000 | 1 | System: main stack | 0.1 MB | 0.1 MB | +0.0 MB | +0.0% |

The room that the test's own notes take: 397.65 to 397.65 MB (seed 1). It must not change during a run, or it would look like the server's own memory.

## Every attempt

| Crowd | Memory setting | Set | Most processor time others took | Latest turn of a bot | Used |
|---|---|---|---|---|---|
| battle, 145 players | 400000 | 1 | 0.05% | 57 ms | yes |

A bot's turn comes every 50 ms. A turn that is much later than that means the bots, not the server, were slow. The start of the run, when the bots are still warming up, counts too.
