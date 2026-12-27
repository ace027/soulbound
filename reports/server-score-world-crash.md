# Killing one of nine region servers

400 players who keep crossing borders, with 10 times the simulator's rate of permanent gains, for 120 seconds. After about a third of the time the middle region's server is killed and started again at once, while the other eight go on. 5 ms is added to every wait for the database's disk. Processor: Intel(R) Xeon(R) Processor @ 2.10GHz.

| Seed | Killed | Back after (limit 60 s) | Players back | Most play undone for anyone (limit 10 s) | Went on after undone actions: in the region, across a border | World changes shown before | Crossings between the others over 250 ms | Lost or doubled | Correct |
|---|---|---|---|---|---|---|---|---|---|
| 1 | server | 2.4 s | 63 of 64 | 5.0 s | 40, 0 | 151 | 0 | 0 | yes |
| 2 | server and database | 2.7 s | 69 of 74 | 5.0 s | 55, 0 | 177 | 2 | 0 | yes |
| 3 | server | 2.4 s | 61 of 63 | 5.0 s | 34, 1 | 168 | 0 | 0 | yes |
| 4 | server and database | 2.4 s | 64 of 69 | 5.0 s | 38, 1 | 180 | 1 | 0 | yes |
| 5 | server | 2.1 s | 72 of 73 | 5.0 s | 57, 0 | 155 | 0 | 0 | yes |

Players back counts who was in the region when its server stopped and when it came back. Some were on their way there or had just left, so the two numbers can differ. Correct means that every action after the crash got exactly one result, also from players who crossed a border first, and that each region's log replays and adds up. Lost or doubled compares everyone's gains, crossings and places with the database and the servers, before and after the crash.

Parts: ground `settlements`, nearby updates `changes`, saving `postgres`.
