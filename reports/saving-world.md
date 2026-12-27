# Nine regions and 400 players who keep crossing borders

5 seeds, 15 s of warm-up and 60 s measured. Median run, with the worst run in brackets. The nine servers and PostgreSQL share two processor cores, the bots have two others. 5 ms is added to every wait for the database's disk. Processor: Intel(R) Xeon(R) Processor @ 2.10GHz.

| What | Result | Limit |
|---|---|---|
| Crossings a minute | 2,322 (2,350) | |
| A crossing, 99% within (slowest region) | 61 ms (64 ms) | 250 ms |
| The slowest crossing | 67 ms (80 ms) | 250 ms |
| Crossings over 250 ms, all runs | 0 of 11,579 | 0 |
| Gap that players see, 99% within | 130 ms (143 ms) | |
| 99% of updates within (slowest region) | 2.3 ms (2.5 ms) | 25 ms |
| The slowest update | 15 ms (16 ms) | 100 ms |
| Cores used by nine servers | 0.42 (0.44) | |
| Cores used by the database | 0.10 (0.11) | |
| Memory of nine servers | 788 MB (790 MB) | |
| Database log a second | 271 kB (275 kB) | |
| Lost or doubled, all runs | 0 | 0 |
| Correct in every run | yes | |
| Most processor time others took | 0.17% | 1% |

A crossing lasts from the end of the update in which a player reaches the border until the new server sends their first update. What a player sees also includes the network, up to 50 ms between two updates, and lost packets.

Lost or doubled compares every player's levels, skills, evolutions, deaths and number of crossings in the database with what they were shown, and checks that everyone stands in exactly one region. Correct means that each region's log replays and adds up, also for everyone who left it, that nothing was shown twice and that every action got exactly one result, whichever region it reached.
