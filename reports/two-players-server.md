# Two players in the Sunfields: the server on a real network

305 s with 2 players on 127.0.0.1, 14 creatures, 25 kills. The first 5 s aren't counted.

| Row 5: does the server keep up? | Result | Limit | |
|---|---|---|---|
| 99% of updates | within 0.49 ms (median 0.15) | 25 ms | pass |
| The slowest of 6001 updates | 37.3 ms | 100 ms | pass |
| Sent to each player | 11.4 kB a second | 60 kB | pass |

99% of updates began within 0.0 ms of their time, the latest 0.5 ms.
