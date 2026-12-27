# Killing the server in a full battle

145 players with 1,000 skills, all close to their first evolution, on the stress load. After 20 to 25 seconds the server is killed and started again at once. 5 ms is added to every wait for the database's disk, and 100 ms with the slow database. Processor: Intel(R) Xeon(R) Processor @ 2.10GHz.

| Seed | Killed | Back after (limit 60 s) | Players back | Most play undone for anyone (limit 10 s) | Shown before: evolutions, skills, deaths | Shown but lost | Correct afterwards |
|---|---|---|---|---|---|---|---|
| 1 | server | 1.4 s | 145 of 145 | 4.8 s | 9, 4,373, 4 | 0 | yes |
| 2 | server and database | 1.3 s | 145 of 145 | 5.0 s | 10, 4,993, 9 | 0 | yes |
| 3 | server, slow database | 1.3 s | 145 of 145 | 5.2 s | 14, 4,426, 4 | 0 | yes |
| 4 | database, server 7 s later | 0.7 s | 145 of 145 | 9.0 s | 9, 4,446, 3 | 0 | yes |
| 5 | server | 1.3 s | 145 of 145 | 4.2 s | 14, 4,682, 6 | 0 | yes |
| 6 | server and database | 1.3 s | 145 of 145 | 5.0 s | 7, 4,780, 12 | 0 | yes |
| 7 | server, slow database | 1.4 s | 145 of 145 | 5.0 s | 10, 4,356, 3 | 0 | yes |
| 8 | database, server 7 s later | 0.9 s | 145 of 145 | 9.1 s | 10, 4,575, 1 | 0 | yes |

Back after is the time from killing the server until every player had an update from the new one. Play undone covers health, Will, place, and XP, affinity and mastery towards the next gain. Shown but lost counts every difference between what the bots had been shown and what the new server loaded, and also checks that at the end everyone has exactly what came back plus what they were shown since. Correct afterwards means that the new server's log replays and adds up, that nothing was shown twice and that every later action got one result.
