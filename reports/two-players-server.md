# Two players in the Sunfields: the server on a real network

325 s with 2 players on 127.0.0.1, 14 creatures, 31 kills. The first 5 s aren't counted.

| Row 5: does the server keep up? | Result | Limit | |
|---|---|---|---|
| 99% of updates | within 0.80 ms (median 0.20) | 25 ms | pass |
| The slowest of 6401 updates | 59.8 ms | 100 ms | pass |
| Sent to each player | 10.8 kB a second | 60 kB | pass |

99% of updates began within 0.4 ms of their time, the latest 10.1 ms.
