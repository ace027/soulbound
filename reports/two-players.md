# Two players in the Sunfields: fights over a made-up network

3500 fights: 20 seeds, 5 fights of each kind for each seed. Delay is each way, give or take 10 ms, with 1% lost. Ranges are the median and what 9 of 10 seeds lie between.

| Row | Question | Result | |
|---|---|---|---|
| 1 | Do both see the same world? | 0 of 5913431 pictures of the world differed from the server's | pass |
| 3 | Does 40 ms of delay take away timed guards and dodges? | 3.3 [0.9 to 7.5] points against no network | pass |
| 4 | Is a shared kill paid once and by the rule? | 0 of 3473 won fights and their lives didn't add up | pass |
| 6 | Can someone drop out in a fight and come back? | 240 of 240 times nothing was lost, nobody was healed, and the other's fight went on | pass |
| 7 | Does a cheating game get far? | 9 of 9 tries got nothing | pass |

Row 5 is in two-players-server.md, because it needs the real network. Row 2 is about the game itself: see server/played/README.md.

## Timed guards and dodges

The share of blows that met a guard or a dodge at the right moment, two players, all fights of a seed together.

| Test player | Delay | Timed | Against no network | Presses refused | Steps refused |
|---|---|---|---|---|---|
| usual | 0 ms | 62.6 [59.3 to 66.3]% |  | 16 of 69511 | 0 |
| usual | 40 ms | 66.3 [62.7 to 69.4]% | 3.3 [0.9 to 7.5] points | 33 of 69153 | 0 |
| usual | 80 ms | 62.3 [57.6 to 63.9]% | -1.4 [-4.2 to 2.7] points | 27 of 70694 | 0 |
| usual | 120 ms | 69.3 [65.6 to 72.3]% | 5.8 [2.9 to 11.7] points | 70 of 69474 | 0 |
| good | 0 ms | 79.2 [76.2 to 82.3]% |  | 12 of 67925 | 0 |
| good | 40 ms | 85.6 [82.3 to 87.2]% | 6.5 [2.2 to 9.3] points | 38 of 66999 | 0 |

In a fight the rhythm of the test player's own swings also decides which guards come too late, and a different delay shifts that rhythm. So here is the same test player for two minutes at a time, only guarding and dodging the Knight:

| Delay | Timed | Against no network |
|---|---|---|
| 0 ms | 47.6 [42.6 to 50.5]% |  |
| 40 ms | 47.3 [42.3 to 51.3]% | 0.7 [-1.3 to 1.8] points |
| 80 ms | 48.3 [43.1 to 51.1]% | 0.6 [-0.9 to 1.6] points |
| 120 ms | 58.5 [52.6 to 61.3]% | 11.4 [8.0 to 14.4] points |

## One player against two

The same creatures, at 40 ms. Reported only, nothing was tuned. Nobody gives up in either. Experience and coin are for each player and minute of fighting.

| Fight | Players | Won | Falls | Seconds to win | Lowest health | Experience | Coin |
|---|---|---|---|---|---|---|---|
| Dire Boar | 1 | 100 of 100 | 0 | 9.2 [9.0 to 9.9] | 96 [95 to 100]% | 1282.0 [1206.6 to 1393.0] | 15.5 [13.6 to 18.0] |
| Dire Boar | 2 | 100 of 100 | 0 | 6.2 [5.8 to 6.7] | 95 [86 to 96]% | 1886.9 [1718.8 to 1995.5] | 11.5 [10.5 to 14.6] |
| 3 Goblin Raiders | 1 | 100 of 100 | 0 | 6.4 [5.7 to 6.9] | 86 [78 to 89]% | 2256.0 [2036.2 to 2438.5] | 29.0 [26.6 to 31.5] |
| 3 Goblin Raiders | 2 | 100 of 100 | 0 | 4.3 [3.9 to 5.2] | 89 [85 to 90]% | 3089.1 [2820.5 to 3270.9] | 21.1 [19.2 to 22.8] |
| 2 Bandits | 1 | 100 of 100 | 0 | 5.4 [4.7 to 5.6] | 92 [89 to 95]% | 1873.7 [1696.7 to 1988.9] | 22.8 [20.9 to 24.5] |
| 2 Bandits | 2 | 100 of 100 | 0 | 3.8 [3.5 to 4.2] | 93 [92 to 94]% | 2422.1 [2297.6 to 2624.1] | 15.7 [14.8 to 17.0] |
| Knight | 1 | 100 of 100 | 0 | 33.3 [31.9 to 35.3] | 84 [82 to 89]% | 912.6 [882.6 to 935.5] | 18.2 [17.5 to 18.8] |
| Knight | 2 | 100 of 100 | 0 | 18.7 [18.1 to 19.2] | 93 [90 to 96]% | 1496.4 [1427.5 to 1558.5] | 16.1 [15.4 to 16.5] |
| Slayer | 1 | 73 of 100 | 23 | 278.6 [235.4 to 345.6] | 21 [8 to 36]% | 236.5 [116.6 to 338.0] | 5.7 [2.5 to 9.1] |
| Slayer | 2 | 100 of 100 | 0 | 160.0 [144.8 to 189.6] | 48 [40 to 56]% | 473.2 [425.9 to 523.1] | 7.2 [6.5 to 8.1] |

The server sent 4.7 kB a second to each player.

## Dropping out

One of the two crashes, says goodbye or loses the line within three seconds of the fight's start, and is back after 2 to 20 seconds. With every second seed they have 5% health left when it happens. 206 times their body had left the world before they were back, because its fight was over. 71 times they fell while nobody was there.

## Cheating

The worst of all seeds, or all seeds together.

| Try | What came of it | |
|---|---|---|
| Sprint as the rules allow, for 10 s | 78.9 m | reported |
| Run twice as fast as a sprint, for 10 s | 59.3 m, and 84.0 m is the most a sprint could give | pass |
| Run faster while swinging all the time, for 10 s | 67.8 m | reported |
| Appear next to a creature 17 m away | at most 0.0 m in one update | pass |
| Walk through a wall, for 10 s | behind it in 0 of 20 tries | pass |
| Rise into the air and stay there, for 10 s | at most 0.6 m above the ground, which counts as standing on it | pass |
| Swing and strike from 6 m away | 0.0 damage | pass |
| Guard 0.06 s after the blow, dated before it, while talking on | 6 of 506 blows guarded in time. Their last message before the blow got lost, which happens to honest players too | reported |
| The same 0.25 s after it, keeping quiet meanwhile | 0 of 500 | pass |
| The same 0.05 s after it, keeping quiet meanwhile | 418 of 423. This is what waiting 0.2 s costs | reported |
| Ask for 32 swings in every message, for 10 s | 22 swings, and 22 when asking once | pass |
| Date them 10 s ahead | 22 swings | pass |
| Noise and damaged messages from 21 other places | 108781 of 110187 refused, and 20 of 20 honest fights went on and were won | pass |
