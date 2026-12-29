# Two players in the Sunfields: the server on a real network

307 s with 2 players on 127.0.0.1, 14 creatures, 30 kills. The first 5 s aren't counted.

| Row 5: does the server keep up? | Result | Limit | |
|---|---|---|---|
| 99% of updates | within 0.70 ms (median 0.19) | 25 ms | pass |
| The slowest of 6041 updates | 52.0 ms | 100 ms | pass |
| Sent to each player | 10.9 kB a second | 60 kB | pass |

99% of updates began within 2.5 ms of their time, the latest 12.5 ms.
