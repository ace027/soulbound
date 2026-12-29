# Two players in the Sunfields: fights over a made-up network

3500 fights: 20 seeds, 5 fights of each kind for each seed. Delay is each way, give or take 10 ms, with 1% lost. Ranges are the median and what 9 of 10 seeds lie between.

| Row | Question | Result | |
|---|---|---|---|
| 1 | Do both see the same world? | 0 of 5799168 pictures of the world differed from the server's | pass |
| 3 | Does 40 ms of delay take away timed guards and dodges? | 2.0 [-0.7 to 6.1] points against no network | pass |
| 4 | Is a shared kill paid once and by the rule? | 0 of 3475 won fights and their lives didn't add up | pass |
| 6 | Can someone drop out in a fight and come back? | 240 of 240 times nothing was lost, nobody was healed, and the other's fight went on | pass |
| 7 | Does a cheating game get far? | 7 of 7 tries got nothing | pass |

Row 5 is in two-players-server.md, because it needs the real network. Row 2 is about the game itself and comes with it.

## Timed guards and dodges

The share of blows that met a guard or a dodge at the right moment, two players, all fights of a seed together.

| Test player | Delay | Timed | Against no network | Presses refused | Steps refused |
|---|---|---|---|---|---|
| usual | 0 ms | 63.5 [59.1 to 66.1]% |  | 14 of 69073 | 9 |
| usual | 40 ms | 65.2 [62.4 to 69.9]% | 2.0 [-0.7 to 6.1] points | 20 of 69690 | 1 |
| usual | 80 ms | 59.9 [56.9 to 65.4]% | -2.3 [-8.1 to 1.6] points | 22 of 70386 | 2 |
| usual | 120 ms | 68.5 [66.2 to 72.6]% | 6.8 [2.1 to 11.2] points | 69 of 71006 | 18 |
| good | 0 ms | 80.4 [78.1 to 82.4]% |  | 18 of 68304 | 2 |
| good | 40 ms | 85.0 [82.6 to 87.3]% | 4.4 [2.2 to 7.2] points | 17 of 66499 | 2 |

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
| Dire Boar | 1 | 100 of 100 | 0 | 9.2 [8.9 to 9.7] | 96 [95 to 100]% | 1290.3 [1210.3 to 1386.8] | 30.8 [29.8 to 33.1] |
| Dire Boar | 2 | 100 of 100 | 0 | 6.3 [5.9 to 6.7] | 95 [87 to 96]% | 1861.8 [1763.9 to 1968.5] | 23.2 [22.4 to 25.2] |
| 3 Goblin Raiders | 1 | 100 of 100 | 0 | 6.1 [5.7 to 6.9] | 84 [81 to 89]% | 2229.2 [2085.8 to 2417.8] | 57.1 [54.1 to 63.5] |
| 3 Goblin Raiders | 2 | 100 of 100 | 0 | 4.3 [4.0 to 5.0] | 88 [84 to 90]% | 3001.6 [2694.7 to 3249.4] | 40.7 [37.5 to 45.0] |
| 2 Bandits | 1 | 100 of 100 | 0 | 5.5 [4.7 to 5.8] | 92 [88 to 94]% | 1824.1 [1744.3 to 2011.0] | 44.6 [42.9 to 49.0] |
| 2 Bandits | 2 | 100 of 100 | 0 | 4.1 [3.7 to 4.5] | 92 [91 to 94]% | 2288.6 [2175.7 to 2522.5] | 29.7 [28.0 to 32.5] |
| Knight | 1 | 100 of 100 | 0 | 33.1 [31.8 to 34.0] | 85 [79 to 92]% | 912.7 [879.9 to 943.7] | 36.4 [35.2 to 37.5] |
| Knight | 2 | 100 of 100 | 0 | 18.4 [17.7 to 19.8] | 93 [90 to 96]% | 1501.9 [1440.0 to 1565.6] | 32.3 [30.8 to 33.5] |
| Slayer | 1 | 75 of 100 | 19 | 282.7 [231.4 to 336.2] | 21 [10 to 49]% | 233.2 [155.5 to 318.6] | 11.2 [6.3 to 17.1] |
| Slayer | 2 | 100 of 100 | 1 | 156.7 [150.0 to 180.9] | 48 [38 to 59]% | 485.8 [415.9 to 505.3] | 14.7 [12.7 to 15.3] |

The server sent 4.3 kB a second to each player.

## Dropping out

One of the two crashes, says goodbye or loses the line within three seconds of the fight's start, and is back after 2 to 20 seconds. With every second seed they have 5% health left when it happens. 208 times their body had left the world before they were back, because its fight was over. 75 times they fell while nobody was there.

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
| Noise and damaged messages from 21 other places | 105454 of 106848 refused, and 20 of 20 honest fights went on and were won | pass |
