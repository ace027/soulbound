# Two players in the Sunfields: fights over a made-up network

3500 fights: 20 seeds, 5 fights of each kind for each seed. Delay is each way, give or take 10 ms, with 1% lost. Ranges are the median and what 9 of 10 seeds lie between.

| Row | Question | Result | |
|---|---|---|---|
| 1 | Do both see the same world? | 0 of 5852626 pictures of the world differed from the server's | pass |
| 3 | Does 40 ms of delay take away timed guards and dodges? | 0.0 [-4.5 to 6.0] points against no network | pass |
| 4 | Is a shared kill paid once and by the rule? | 0 of 3479 won fights and their lives didn't add up | pass |
| 6 | Can someone drop out in a fight and come back? | 240 of 240 times nothing was lost, nobody was healed, and the other's fight went on | pass |
| 7 | Does a cheating game get far? | 7 of 7 tries got nothing | pass |

Row 5 is in two-players-server.md, because it needs the real network. Row 2 is about the game itself and comes with it.

## Timed guards and dodges

The share of blows that met a guard or a dodge at the right moment, two players, all fights of a seed together.

| Test player | Delay | Timed | Against no network | Presses refused | Steps refused |
|---|---|---|---|---|---|
| usual | 0 ms | 62.7 [59.5 to 67.1]% |  | 12 of 70663 | 3 |
| usual | 40 ms | 62.9 [59.5 to 68.0]% | 0.0 [-4.5 to 6.0] points | 20 of 70267 | 0 |
| usual | 80 ms | 65.5 [60.2 to 70.2]% | 1.4 [-2.0 to 6.2] points | 31 of 70303 | 0 |
| usual | 120 ms | 70.2 [67.0 to 73.7]% | 6.7 [2.4 to 12.2] points | 65 of 69343 | 15 |
| good | 0 ms | 80.9 [78.6 to 83.8]% |  | 18 of 67537 | 3 |
| good | 40 ms | 87.0 [84.0 to 88.9]% | 5.2 [2.5 to 9.5] points | 31 of 67686 | 0 |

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
| Dire Boar | 1 | 100 of 100 | 0 | 9.5 [9.1 to 10.2] | 96 [95 to 100]% | 1251.3 [1162.8 to 1337.2] | 30.3 [28.8 to 31.8] |
| Dire Boar | 2 | 100 of 100 | 0 | 6.5 [6.1 to 6.9] | 95 [90 to 96]% | 1811.8 [1718.6 to 1929.6] | 22.9 [21.6 to 24.3] |
| 3 Goblin Raiders | 1 | 100 of 100 | 0 | 6.2 [5.7 to 6.6] | 85 [80 to 89]% | 2257.9 [2063.4 to 2443.7] | 57.6 [54.1 to 62.6] |
| 3 Goblin Raiders | 2 | 100 of 100 | 0 | 4.3 [4.0 to 4.7] | 88 [86 to 89]% | 3031.9 [2741.0 to 3244.8] | 41.3 [38.1 to 44.6] |
| 2 Bandits | 1 | 100 of 100 | 0 | 5.5 [4.9 to 5.8] | 91 [88 to 93]% | 1810.2 [1725.0 to 1942.1] | 44.5 [42.6 to 47.4] |
| 2 Bandits | 2 | 100 of 100 | 0 | 4.1 [3.6 to 4.4] | 92 [92 to 94]% | 2259.0 [2170.5 to 2516.6] | 30.0 [28.2 to 32.3] |
| Knight | 1 | 100 of 100 | 0 | 33.1 [32.0 to 33.9] | 91 [89 to 94]% | 911.6 [886.8 to 939.6] | 36.2 [35.3 to 37.5] |
| Knight | 2 | 100 of 100 | 0 | 18.7 [18.0 to 19.1] | 94 [93 to 96]% | 1478.0 [1428.0 to 1518.3] | 31.7 [30.7 to 32.7] |
| Slayer | 1 | 79 of 100 | 17 | 298.2 [240.4 to 378.6] | 41 [24 to 56]% | 211.1 [130.8 to 312.3] | 11.3 [6.6 to 17.7] |
| Slayer | 2 | 100 of 100 | 0 | 162.2 [148.3 to 188.1] | 49 [33 to 57]% | 463.8 [422.9 to 498.2] | 14.0 [12.9 to 15.3] |

The server sent 4.2 kB a second to each player.

## Dropping out

One of the two crashes, says goodbye or loses the line within three seconds of the fight's start, and is back after 2 to 20 seconds. With every second seed they have 5% health left when it happens. 209 times their body had left the world before they were back, because its fight was over. 74 times they fell while nobody was there.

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
| Noise and damaged messages from 21 other places | 104353 of 105756 refused, and 20 of 20 honest fights went on and were won | pass |
