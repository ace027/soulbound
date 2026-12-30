# Two players in the Sunfields: fights over a made-up network

3500 fights: 20 seeds, 5 fights of each kind for each seed. Delay is each way, give or take 10 ms, with 1% lost. Ranges are the median and what 9 of 10 seeds lie between.

| Row | Question | Result | |
|---|---|---|---|
| 1 | Do both see the same world? | 0 of 5649459 pictures of the world differed from the server's | pass |
| 3 | Does 40 ms of delay take away timed guards and dodges? | 2.3 [-3.5 to 11.5] points against no network | pass |
| 4 | Is a shared kill paid once and by the rule? | 0 of 3491 won fights and their lives didn't add up | pass |
| 6 | Can someone drop out in a fight and come back? | 240 of 240 times nothing was lost, nobody was healed, and the other's fight went on | pass |
| 7 | Does a cheating game get far? | 9 of 9 tries got nothing | pass |

Row 5 is in two-players-server.md, because it needs the real network. Row 2 is about the game itself: see server/played/README.md.

## Timed guards and dodges

The share of blows that met a guard or a dodge at the right moment, two players, all fights of a seed together.

| Test player | Delay | Timed | Against no network | Presses refused | Steps refused |
|---|---|---|---|---|---|
| usual | 0 ms | 62.3 [57.4 to 68.4]% |  | 7 of 63266 | 0 |
| usual | 40 ms | 65.4 [59.5 to 70.2]% | 2.3 [-3.5 to 11.5] points | 18 of 62144 | 0 |
| usual | 80 ms | 60.7 [56.8 to 64.3]% | -1.2 [-5.7 to 3.8] points | 19 of 63134 | 0 |
| usual | 120 ms | 67.8 [64.8 to 71.7]% | 5.0 [0.9 to 11.1] points | 43 of 59919 | 0 |
| good | 0 ms | 78.5 [76.1 to 81.7]% |  | 7 of 60741 | 0 |
| good | 40 ms | 84.1 [80.6 to 86.8]% | 6.2 [0.8 to 8.5] points | 31 of 58516 | 0 |

In a fight the rhythm of the test player's own swings also decides which guards come too late, and a different delay shifts that rhythm. So here is the same test player for two minutes at a time, only guarding and dodging the Knight:

| Delay | Timed | Against no network |
|---|---|---|
| 0 ms | 47.6 [42.6 to 50.5]% |  |
| 40 ms | 47.3 [42.3 to 51.3]% | 0.7 [-1.3 to 1.8] points |
| 80 ms | 48.3 [43.1 to 51.1]% | 0.6 [-0.9 to 1.6] points |
| 120 ms | 58.5 [52.6 to 61.3]% | 11.4 [8.0 to 14.4] points |

## One player against two

The same creatures, at 40 ms. Reported only, nothing was tuned. Creatures give up, and the test players let three of four go. Experience and coin are for each player and minute of fighting.

| Fight | Players | Won | Falls | Seconds to win | Lowest health | Experience | Coin |
|---|---|---|---|---|---|---|---|
| Dire Boar | 1 | 100 of 100 | 0 | 12.0 [10.9 to 12.4] | 96 [95 to 100]% | 1046.3 [965.1 to 1148.8] | 0.0 [0.0 to 3.2] |
| Dire Boar | 2 | 100 of 100 | 0 | 8.3 [5.8 to 9.2] | 95 [86 to 96]% | 1525.5 [1305.3 to 1682.7] | 3.1 [0.0 to 7.7] |
| 3 Goblin Raiders | 1 | 100 of 100 | 0 | 5.9 [5.4 to 6.6] | 86 [79 to 90]% | 2614.8 [2419.3 to 2890.3] | 27.3 [23.0 to 32.3] |
| 3 Goblin Raiders | 2 | 100 of 100 | 0 | 4.0 [3.7 to 4.8] | 89 [87 to 91]% | 3078.2 [2746.6 to 3383.1] | 17.3 [12.7 to 20.2] |
| 2 Bandits | 1 | 100 of 100 | 0 | 5.2 [4.4 to 5.6] | 93 [90 to 95]% | 2000.2 [1794.2 to 2129.4] | 20.7 [16.0 to 23.5] |
| 2 Bandits | 2 | 100 of 100 | 0 | 3.8 [3.4 to 4.3] | 93 [92 to 94]% | 2209.1 [2017.4 to 2510.6] | 11.2 [8.5 to 14.1] |
| Knight | 1 | 100 of 100 | 0 | 27.8 [26.0 to 34.5] | 88 [84 to 91]% | 1018.1 [906.1 to 1107.7] | 12.2 [10.6 to 14.7] |
| Knight | 2 | 100 of 100 | 0 | 16.1 [15.4 to 18.9] | 94 [91 to 96]% | 1207.4 [1092.8 to 1303.9] | 10.1 [9.4 to 10.9] |
| Slayer | 1 | 91 of 100 | 5 | 246.2 [210.0 to 290.8] | 33 [16 to 50]% | 280.0 [194.6 to 356.1] | 4.7 [3.1 to 6.5] |
| Slayer | 2 | 100 of 100 | 0 | 140.4 [122.4 to 198.6] | 59 [46 to 70]% | 425.7 [385.5 to 493.4] | 4.7 [4.1 to 5.4] |

The server sent 4.7 kB a second to each player.

## Dropping out

One of the two crashes, says goodbye or loses the line within three seconds of the fight's start, and is back after 2 to 20 seconds. With every second seed they have 5% health left when it happens. 168 times their body had left the world before they were back, because its fight was over. 60 times they fell while nobody was there.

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
| Noise and damaged messages from 21 other places | 123904 of 125496 refused, and 20 of 20 honest fights went on and were won | pass |
