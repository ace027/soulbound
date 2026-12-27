# Nine regions and 400 players who keep crossing borders

1 seeds, 15 s of warm-up and 60 s measured. Median run, with the worst run in brackets. The nine servers and PostgreSQL share two processor cores, the bots have two others. 5 ms is added to every wait for the database's disk. Processor: Intel(R) Xeon(R) Processor @ 2.10GHz.

| What | Result | Limit |
|---|---|---|
| Crossings a minute | 2,345 (2,345) | |
| A crossing, 99% within (slowest region) | 64 ms (64 ms) | 250 ms |
| The slowest crossing | 73 ms (73 ms) | 250 ms |
| Crossings over 250 ms, all runs | 0 of 2,345 | 0 |
| Gap that players see, 99% within | 142 ms (142 ms) | |
| 99% of updates within (slowest region) | 3.9 ms (3.9 ms) | 25 ms |
| The slowest update | 14 ms (14 ms) | 100 ms |
| Cores used by nine servers | 0.49 (0.49) | |
| Cores used by the database | 0.11 (0.11) | |
| Memory of nine servers | 809 MB (809 MB) | |
| Database log a second | 273 kB (273 kB) | |
| Lost or doubled, all runs | 0 | 0 |
| Correct in every run | yes | |
| Most processor time others took | 0.11% | 1% |

A crossing lasts from the end of the update in which a player reaches the border until the new server sends their first update. What a player sees also includes the network, up to 50 ms between two updates, and lost packets.

Lost or doubled compares every player's levels, skills, evolutions, deaths and number of crossings in the database with what they were shown, and checks that everyone stands in exactly one region. Correct means that each region's log replays and adds up, also for everyone who left it, that nothing was shown twice and that every action got exactly one result, whichever region it reached.

Players were also told what happens around them (`--nearby changes`), and every picture was checked.
