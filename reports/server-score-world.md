# Nine regions and 400 players who keep crossing borders

5 seeds, 60 s of warm-up and 60 s measured. Median run, with the worst run in brackets. The nine servers and PostgreSQL share two processor cores, the bots have two others. 5 ms is added to every wait for the database's disk. Processor: Intel(R) Xeon(R) Processor @ 2.10GHz.

| What | Result | Limit |
|---|---|---|
| Crossings a minute | 996 (1,230) | |
| A crossing, 99% within (slowest region) | 65 ms (70 ms) | 250 ms |
| The slowest crossing | 69 ms (117 ms) | 250 ms |
| Crossings over 250 ms, all runs | 0 of 4,764 | 0 |
| World changes a minute | 738 (746) | |
| World changes sent, 99% within (slowest region) | 63 ms (129 ms) | 100 ms |
| Whole place sent to who arrives, 99% within | 214 ms (217 ms) | |
| Size of a place, largest | 10 kB (11 kB) | |
| Making it, slowest | 12.3 ms (20.6 ms) | |
| Gap that players see, 99% within | 118 ms (120 ms) | |
| 99% of updates within (slowest region) | 5.0 ms (5.9 ms) | 25 ms |
| The slowest update | 17 ms (27 ms) | 100 ms |
| Cores used by nine servers | 0.61 (0.62) | |
| Cores used by the database | 0.12 (0.13) | |
| Memory of nine servers | 904 MB (937 MB) | |
| Database log a second | 274 kB (274 kB) | |
| Lost or doubled, all runs | 0 | 0 |
| Correct in every run | yes | |
| Most processor time others took | 0.45% | 1% |

A crossing lasts from the end of the update in which a player reaches the border until the new server sends their first update. What a player sees also includes the network, up to 50 ms between two updates, and lost packets.

Lost or doubled compares every player's levels, skills, evolutions, deaths and number of crossings in the database with what they were shown, and checks that everyone stands in exactly one region. Correct means that each region's log replays and adds up, also for everyone who left it, that nothing was shown twice and that every action got exactly one result, whichever region it reached.

Parts: ground `settlements`, nearby updates `changes`, saving `postgres`.
