# Nine regions and 400 players who keep crossing borders

2 seeds, 15 s of warm-up and 60 s measured. Median run, with the worst run in brackets. The nine servers and PostgreSQL share two processor cores, the bots have two others. 5 ms is added to every wait for the database's disk. Processor: Intel(R) Xeon(R) Processor @ 2.10GHz.

| What | Result | Limit |
|---|---|---|
| Crossings a minute | 1,335 (1,379) | |
| A crossing, 99% within (slowest region) | 63 ms (63 ms) | 250 ms |
| The slowest crossing | 64 ms (65 ms) | 250 ms |
| Crossings over 250 ms, all runs | 0 of 2,670 | 0 |
| World changes a minute | 748 (758) | |
| World changes sent, 99% within (slowest region) | 66 ms (71 ms) | 100 ms |
| Whole place sent to who arrives, 99% within | 204 ms (208 ms) | |
| Size of a place, largest | 7 kB (8 kB) | |
| Making it, slowest | 12.0 ms (13.5 ms) | |
| Gap that players see, 99% within | 122 ms (123 ms) | |
| 99% of updates within (slowest region) | 5.2 ms (5.5 ms) | 25 ms |
| The slowest update | 20 ms (21 ms) | 100 ms |
| Cores used by nine servers | 0.56 (0.58) | |
| Cores used by the database | 0.10 (0.10) | |
| Memory of nine servers | 867 MB (869 MB) | |
| Database log a second | 252 kB (255 kB) | |
| Lost or doubled, all runs | 0 | 0 |
| Correct in every run | yes | |
| Most processor time others took | 0.33% | 1% |

A crossing lasts from the end of the update in which a player reaches the border until the new server sends their first update. What a player sees also includes the network, up to 50 ms between two updates, and lost packets.

Lost or doubled compares every player's levels, skills, evolutions, deaths and number of crossings in the database with what they were shown, and checks that everyone stands in exactly one region. Correct means that each region's log replays and adds up, also for everyone who left it, that nothing was shown twice and that every action got exactly one result, whichever region it reached.

Parts: ground `settlements`, nearby updates `changes`, saving `postgres`.
