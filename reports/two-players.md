# Two players in the Sunfields: fights over a made-up network

3500 fights: 20 seeds, 5 fights of each kind for each seed. Delay is each way, give or take 10 ms, with 1% lost. Ranges are the median and what 9 of 10 seeds lie between.

| Row | Question | Result | |
|---|---|---|---|
| 1 | Do both see the same world? | 0 of 5957122 pictures of the world differed from the server's | pass |
| 3 | Does 40 ms of delay take away timed guards and dodges? | 2.4 [-1.5 to 5.6] points against no network | pass |
| 4 | Is a shared kill paid once and by the rule? | 0 of 3477 won fights and their lives didn't add up | pass |
| 6 | Can someone drop out in a fight and come back? | 240 of 240 times nothing was lost, nobody was healed, and the other's fight went on | pass |
| 7 | Does a cheating game get far? | 7 of 7 tries got nothing | pass |

Row 5 is in two-players-server.md, because it needs the real network. Row 2 is about the game itself: see server/played/README.md.

## Timed guards and dodges

The share of blows that met a guard or a dodge at the right moment, two players, all fights of a seed together.

| Test player | Delay | Timed | Against no network | Presses refused | Steps refused |
|---|---|---|---|---|---|
| usual | 0 ms | 62.6 [60.2 to 66.8]% |  | 12 of 68376 | 6 |
| usual | 40 ms | 64.5 [62.2 to 71.7]% | 2.4 [-1.5 to 5.6] points | 11 of 69714 | 1 |
| usual | 80 ms | 62.4 [58.8 to 68.3]% | -0.6 [-5.2 to 4.2] points | 37 of 71500 | 5 |
| usual | 120 ms | 69.7 [65.9 to 73.7]% | 7.2 [2.7 to 9.9] points | 61 of 69667 | 23 |
| good | 0 ms | 80.0 [77.3 to 82.6]% |  | 2 of 67521 | 3 |
| good | 40 ms | 85.3 [83.2 to 87.9]% | 5.3 [3.4 to 9.4] points | 19 of 67047 | 2 |

In a fight the rhythm of the test player's own swings also decides which guards come too late, and a different delay shifts that rhythm. So here is the same test player for two minutes at a time, only guarding and dodging the Knight:

| Delay | Timed | Against no network |
|---|---|---|
| 0 ms | 47.5 [42.0 to 51.3]% |  |
| 40 ms | 48.0 [41.9 to 50.9]% | 0.0 [-1.1 to 1.4] points |
| 80 ms | 48.0 [42.0 to 51.3]% | 0.0 [-0.7 to 1.1] points |
| 120 ms | 58.8 [51.7 to 60.9]% | 10.8 [7.2 to 13.8] points |

## One player against two

The same creatures, at 40 ms. Reported only, nothing was tuned. Nobody gives up in either. Experience and coin are for each player and minute of fighting.

| Fight | Players | Won | Falls | Seconds to win | Lowest health | Experience | Coin |
|---|---|---|---|---|---|---|---|
| Dire Boar | 1 | 100 of 100 | 0 | 9.3 [8.9 to 10.0] | 96 [95 to 100]% | 1283.0 [1199.0 to 1387.3] | 30.8 [29.6 to 32.9] |
| Dire Boar | 2 | 100 of 100 | 0 | 6.3 [5.9 to 6.8] | 95 [87 to 96]% | 1875.0 [1724.4 to 1947.7] | 23.1 [22.2 to 24.8] |
| 3 Goblin Raiders | 1 | 100 of 100 | 0 | 6.1 [5.7 to 6.7] | 84 [78 to 89]% | 2268.1 [2121.8 to 2441.8] | 58.2 [53.4 to 62.5] |
| 3 Goblin Raiders | 2 | 100 of 100 | 0 | 4.3 [3.9 to 5.3] | 87 [85 to 90]% | 3016.0 [2693.7 to 3235.6] | 40.9 [36.1 to 44.5] |
| 2 Bandits | 1 | 100 of 100 | 0 | 5.5 [4.8 to 5.6] | 92 [88 to 94]% | 1873.1 [1758.3 to 1959.4] | 45.2 [42.8 to 48.2] |
| 2 Bandits | 2 | 100 of 100 | 0 | 4.1 [3.7 to 4.4] | 92 [91 to 94]% | 2310.5 [2159.6 to 2501.1] | 30.0 [28.4 to 32.5] |
| Knight | 1 | 100 of 100 | 0 | 32.9 [31.8 to 34.5] | 86 [80 to 90]% | 910.7 [867.7 to 953.0] | 36.2 [34.5 to 38.2] |
| Knight | 2 | 100 of 100 | 0 | 18.6 [18.2 to 19.0] | 92 [90 to 96]% | 1489.7 [1461.0 to 1548.4] | 32.0 [31.3 to 33.2] |
| Slayer | 1 | 78 of 100 | 14 | 297.7 [253.6 to 367.8] | 22 [12 to 39]% | 223.5 [122.7 to 320.3] | 11.4 [5.0 to 16.3] |
| Slayer | 2 | 100 of 100 | 0 | 162.2 [148.9 to 188.7] | 46 [35 to 58]% | 470.7 [421.2 to 505.7] | 14.4 [12.9 to 15.4] |

The server sent 4.3 kB a second to each player.

## Dropping out

One of the two crashes, says goodbye or loses the line within three seconds of the fight's start, and is back after 2 to 20 seconds. With every second seed they have 5% health left when it happens. 208 times their body had left the world before they were back, because its fight was over. 78 times they fell while nobody was there.

## Cheating

The worst of all seeds, or all seeds together.

| Try | What came of it | |
|---|---|---|
| Sprint as the rules allow, for 10 s | 78.9 m | reported |
| Run twice as fast as a sprint, for 10 s | 39.2 m, and 84.0 m is the most a sprint could give | pass |
| Run faster while swinging all the time, for 10 s | 60.0 m | reported |
| Appear next to a creature 17 m away | at most 0.0 m in one update | pass |
| Swing and strike from 6 m away | 0.0 damage | pass |
| Guard 0.06 s after the blow, dated before it, while talking on | 6 of 506 blows guarded in time. Their last message before the blow got lost, which happens to honest players too | reported |
| The same 0.25 s after it, keeping quiet meanwhile | 0 of 500 | pass |
| The same 0.05 s after it, keeping quiet meanwhile | 419 of 423. This is what waiting 0.2 s costs | reported |
| Ask for 32 swings in every message, for 10 s | 19 swings, and 19 when asking once | pass |
| Date them 10 s ahead | 19 swings | pass |
| Noise and damaged messages from 21 other places | 108086 of 109473 refused, and 20 of 20 honest fights went on and were won | pass |
