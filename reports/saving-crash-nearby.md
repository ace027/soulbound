# Killing the server in a full battle

145 players with 1,000 skills, all close to their first evolution, on the stress load. After 20 to 25 seconds the server is killed and started again at once. 5 ms is added to every wait for the database's disk, and 100 ms with the slow database. Processor: Intel(R) Xeon(R) Processor @ 2.10GHz.

| Seed | Killed | Back after (limit 60 s) | Players back | Most play undone for anyone (limit 10 s) | Shown before: evolutions, skills, deaths | Shown but lost | Correct afterwards |
|---|---|---|---|---|---|---|---|
| 1 | server | 1.3 s | 145 of 145 | 4.9 s | 11, 4,364, 3 | 0 | yes |
| 2 | server and database | 1.4 s | 145 of 145 | 5.0 s | 11, 4,963, 9 | 0 | yes |
| 3 | server, slow database | 1.4 s | 145 of 145 | 4.7 s | 15, 4,376, 5 | 0 | yes |
| 4 | database, server 7 s later | 0.8 s | 145 of 145 | 8.9 s | 8, 4,620, 4 | 0 | yes |

Back after is the time from killing the server until every player had an update from the new one. Play undone covers health, Will, place, and XP, affinity and mastery towards the next gain. Shown but lost counts every difference between what the bots had been shown and what the new server loaded, and also checks that at the end everyone has exactly what came back plus what they were shown since. Correct afterwards means that the new server's log replays and adds up, that nothing was shown twice and that every later action got one result.

Players were also told what happens around them (`--nearby changes`), and every picture was checked.
