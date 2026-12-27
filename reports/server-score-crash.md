# Killing the server in a full battle

145 players with 1,000 skills, all close to their first evolution, on the stress load. After 20 to 25 seconds the server is killed and started again at once. 5 ms is added to every wait for the database's disk, and 100 ms with the slow database. Processor: Intel(R) Xeon(R) Processor @ 2.10GHz.

| Seed | Killed | Back after (limit 60 s) | Players back | Most play undone for anyone (limit 10 s) | Shown before: evolutions, skills, deaths | World changes shown before | Whole place back, for the slowest player | Shown but lost | Correct afterwards |
|---|---|---|---|---|---|---|---|---|---|
| 1 | server | 1.5 s | 145 of 145 | 4.9 s | 11, 4,283, 3 | 806 | 627 ms | 0 | yes |
| 2 | server and database | 1.5 s | 145 of 145 | 4.8 s | 11, 4,956, 13 | 976 | 676 ms | 0 | yes |
| 3 | server, slow database | 1.3 s | 145 of 145 | 5.2 s | 13, 4,348, 3 | 842 | 620 ms | 0 | yes |
| 4 | database, server 7 s later | 1.5 s | 145 of 145 | 9.0 s | 9, 4,456, 2 | 839 | 650 ms | 0 | yes |
| 5 | server | 1.3 s | 145 of 145 | 5.0 s | 11, 4,533, 5 | 931 | 684 ms | 0 | yes |

Back after is the time from killing the server until every player had an update from the new one. Play undone covers health, Will, place, and XP, affinity and mastery towards the next gain. Whole place back is the time from a player's first update from the new server until they had been sent their place as it is. Shown but lost counts every difference between what the bots had been shown and what the new server loaded, world changes included, and also checks that at the end everyone has exactly what came back plus what they were shown since. Correct afterwards means that the new server's log replays and adds up, that nothing was shown twice and that every later action got one result.

Parts: ground `settlements`, nearby updates `changes`, saving `postgres`.
