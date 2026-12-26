# Run 11, step 1: bots end lives at a shrine

Each table compares one variant with "no-shrine-ending" (bots never end a life at a shrine, as before run 11) on the same 20 seeds (1 to 20). Values are medians across seeds with the 90% range (5th to 95th percentile). An effect is called real only when the 90% range of the seed-by-seed difference does not cross zero. Differences in shares are in percentage points. The configs are the variants in `tools/rule_tests.py`.

## peaceful-stays

Change: Peaceful bots do not go out of their way to change region, as before run 11.

| Metric | no-shrine-ending | peaceful-stays | Difference | Lives (no-shrine-ending / peaceful-stays) | Verdict |
|---|---|---|---|---|---|
| all: median life h | 88.9 [77.2 to 91.7] | 17.6 [17.5 to 17.7] | -71.3 [-74.2 to -59.5] | 42328 / 277574 | real decrease |
| all: share of lives between 6 and 25 h | 14.0% [12.6% to 15.0%] | 67.8% [67.1% to 68.4%] | +53.7 [+52.4 to +55.5] | 42328 / 277574 | real increase |
| all: share that died | 53.0% [50.5% to 54.6%] | 23.4% [22.9% to 24.0%] | -29.3 [-31.6 to -27.5] | 42328 / 277574 | real decrease |
| all: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 69.4% [68.8% to 69.8%] | +69.4 [+68.8 to +69.8] | 42328 / 277574 | real increase |
| all: share alive when the turning ended | 47.0% [45.4% to 49.5%] | 7.2% [7.2% to 7.2%] | -39.8 [-42.3 to -38.2] | 42328 / 277574 | real decrease |
| fighter: median life h | 30.5 [27.8 to 34.8] | 15.2 [15.0 to 15.4] | -15.2 [-19.4 to -12.6] | 28043 / 153065 | real decrease |
| fighter: share of lives between 6 and 25 h | 21.1% [18.9% to 22.1%] | 64.3% [63.5% to 65.0%] | +43.4 [+42.1 to +45.8] | 28043 / 153065 | real increase |
| fighter: share that died | 77.9% [76.3% to 79.1%] | 39.4% [38.6% to 40.2%] | -38.2 [-40.5 to -37.1] | 28043 / 153065 | real decrease |
| fighter: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 56.5% [55.7% to 57.3%] | +56.5 [+55.7 to +57.3] | 28043 / 153065 | real increase |
| fighter: share alive when the turning ended | 22.1% [20.9% to 23.7%] | 4.1% [4.0% to 4.1%] | -18.1 [-19.7 to -16.8] | 28043 / 153065 | real decrease |
| explorer: median life h | 227.1 [227.1 to 227.2] | 19.4 [19.3 to 19.7] | -207.8 [-207.9 to -207.5] | 4100 / 55420 | real decrease |
| explorer: share of lives between 6 and 25 h | 1.9% [0.5% to 2.5%] | 74.7% [73.3% to 76.0%] | +73.3 [+70.9 to +74.2] | 4100 / 55420 | real increase |
| explorer: share that died | 8.3% [4.5% to 13.4%] | 7.0% [6.2% to 7.5%] | -1.1 [-5.9 to +1.8] | 4100 / 55420 | no clear effect |
| explorer: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 86.2% [85.8% to 86.9%] | +86.2 [+85.8 to +86.9] | 4100 / 55420 | real increase |
| explorer: share alive when the turning ended | 91.7% [86.6% to 95.5%] | 6.8% [6.7% to 6.9%] | -84.9 [-88.7 to -79.9] | 4100 / 55420 | real decrease |
| crafter: median life h | 227.3 [227.3 to 227.4] | 20.8 [20.6 to 21.1] | -206.6 [-206.7 to -206.2] | 3917 / 33350 | real decrease |
| crafter: share of lives between 6 and 25 h | 0.5% [0.0% to 1.6%] | 70.5% [68.9% to 71.7%] | +69.9 [+67.8 to +71.1] | 3917 / 33350 | real increase |
| crafter: share that died | 3.6% [1.5% to 7.0%] | 2.5% [1.9% to 2.9%] | -1.3 [-4.3 to +1.0] | 3917 / 33350 | no clear effect |
| crafter: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 86.2% [85.7% to 86.8%] | +86.2 [+85.7 to +86.8] | 3917 / 33350 | real increase |
| crafter: share alive when the turning ended | 96.4% [93.0% to 98.5%] | 11.3% [11.2% to 11.4%] | -85.2 [-87.2 to -81.7] | 3917 / 33350 | real decrease |
| peaceful: median life h | 226.2 [92.7 to 226.3] | 22.0 [21.5 to 22.3] | -203.9 [-204.5 to -70.6] | 2500 / 18095 | real decrease |
| peaceful: share of lives between 6 and 25 h | 0.0% [0.0% to 0.0%] | 62.2% [60.4% to 64.3%] | +62.2 [+60.4 to +64.3] | 2500 / 18095 | real increase |
| peaceful: share that died | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 2500 / 18095 | no clear effect |
| peaceful: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 86.2% [86.0% to 86.5%] | +86.2 [+86.0 to +86.5] | 2500 / 18095 | real increase |
| peaceful: share alive when the turning ended | 100.0% [100.0% to 100.0%] | 13.8% [13.5% to 14.0%] | -86.2 [-86.5 to -86.0] | 2500 / 18095 | real decrease |
| casual: median life h | 92.5 [92.5 to 92.6] | 19.1 [18.8 to 19.5] | -73.4 [-73.8 to -73.0] | 3768 / 17644 | real decrease |
| casual: share of lives between 6 and 25 h | 0.0% [0.0% to 0.6%] | 75.5% [73.6% to 78.0%] | +75.5 [+73.6 to +77.8] | 3768 / 17644 | real increase |
| casual: share that died | 0.0% [0.0% to 1.1%] | 0.3% [0.0% to 0.6%] | +0.2 [-0.5 to +0.6] | 3768 / 17644 | no clear effect |
| casual: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 78.3% [78.0% to 78.9%] | +78.3 [+78.0 to +78.9] | 3768 / 17644 | real increase |
| casual: share alive when the turning ended | 100.0% [98.9% to 100.0%] | 21.3% [20.9% to 21.7%] | -78.5 [-79.0 to -78.0] | 3768 / 17644 | real decrease |
| fighter: reached Stage 2 | 82.0% [80.2% to 83.6%] | 78.2% [77.7% to 79.0%] | -3.5 [-5.4 to -2.0] | 28043 / 153065 | real decrease |
| fighter: median h to Stage 2 | 2.1 [2.0 to 2.2] | 1.9 [1.9 to 2.0] | -0.1 [-0.2 to -0.1] | 22953 / 119758 | real decrease |
| explorer: reached Stage 2 | 99.5% [99.0% to 100.0%] | 94.8% [94.4% to 95.6%] | -4.8 [-5.2 to -3.7] | 4100 / 55420 | real decrease |
| explorer: median h to Stage 2 | 2.5 [2.4 to 2.7] | 2.4 [2.3 to 2.4] | -0.2 [-0.3 to +0.0] | 4080 / 52598 | no clear effect |
| explorer: Stage 2 time as a multiple of Fighter | 1.18 [1.13 to 1.26] | 1.21 [1.18 to 1.22] | +0.02 [-0.05 to +0.08] | 4080 / 52598 | no clear effect |
| explorer aiming for enlightened: median h to Stage 2 | 2.0 [1.8 to 2.4] | 1.9 [1.9 to 2.1] | -0.1 [-0.4 to +0.1] | 2343 / 11834 | no clear effect |
| explorer aiming for noble: median h to Stage 2 | 4.2 [3.9 to 4.4] | 3.9 [3.7 to 4.1] | -0.2 [-0.4 to -0.0] | 776 / 3871 | real decrease |
| crafter: reached Stage 2 | 100.0% [99.0% to 100.0%] | 87.7% [86.4% to 88.8%] | -12.1 [-13.2 to -10.8] | 3917 / 33350 | real decrease |
| crafter: median h to Stage 2 | 3.3 [3.0 to 3.6] | 3.8 [3.6 to 3.9] | +0.5 [+0.1 to +0.8] | 3906 / 29233 | real increase |
| crafter: Stage 2 time as a multiple of Fighter | 1.58 [1.44 to 1.70] | 1.95 [1.87 to 2.02] | +0.36 [+0.19 to +0.57] | 3906 / 29233 | real increase |
| crafter aiming for enlightened: median h to Stage 2 | 2.6 [2.3 to 3.2] | 2.7 [2.4 to 2.9] | +0.1 [-0.6 to +0.6] | 806 / 2804 | no clear effect |
| crafter aiming for noble: median h to Stage 2 | 3.9 [3.4 to 4.5] | 5.4 [4.7 to 5.7] | +1.4 [+0.7 to +2.2] | 2438 / 8006 | real increase |
| peaceful: reached Stage 2 | 100.0% [100.0% to 100.0%] | 86.5% [84.3% to 87.9%] | -13.5 [-15.7 to -12.1] | 2500 / 18095 | real decrease |
| peaceful: median h to Stage 2 | 5.5 [5.0 to 6.2] | 4.1 [3.8 to 4.3] | -1.4 [-2.3 to -0.8] | 2500 / 15624 | real decrease |
| peaceful: Stage 2 time as a multiple of Fighter | 2.61 [2.34 to 2.98] | 2.12 [1.96 to 2.17] | -0.50 [-0.95 to -0.22] | 2500 / 15624 | real decrease |
| peaceful aiming for enlightened: median h to Stage 2 | 2.7 [2.3 to 3.2] | 2.6 [2.5 to 2.9] | -0.1 [-0.6 to +0.3] | 1244 / 3588 | no clear effect |
| peaceful aiming for noble: median h to Stage 2 | 10.1 [9.7 to 10.2] | 10.0 [9.7 to 10.1] | -0.1 [-0.4 to +0.2] | 1256 / 3381 | no clear effect |
| casual: reached Stage 2 | 100.0% [100.0% to 100.0%] | 96.7% [95.8% to 97.2%] | -3.3 [-4.2 to -2.8] | 3768 / 17644 | real decrease |
| casual: median h to Stage 2 | 2.7 [2.4 to 2.8] | 2.9 [2.8 to 2.9] | +0.2 [+0.0 to +0.4] | 3768 / 17034 | real increase |
| casual: Stage 2 time as a multiple of Fighter | 1.26 [1.15 to 1.36] | 1.47 [1.44 to 1.51] | +0.21 [+0.08 to +0.36] | 3768 / 17034 | real increase |
| casual aiming for enlightened: median h to Stage 2 | 2.6 [2.1 to 3.1] | 2.5 [2.2 to 2.7] | -0.1 [-0.5 to +0.4] | 1257 / 2690 | no clear effect |
| casual aiming for noble: median h to Stage 2 | 2.9 [2.5 to 3.7] | 3.6 [3.1 to 4.1] | +0.6 [+0.2 to +1.1] | 1253 / 2646 | real increase |
| all: share of lives ending in Stages 3 to 5 | 56.5% [55.9% to 58.2%] | 50.3% [49.6% to 51.0%] | -6.3 [-7.8 to -5.0] | 42328 / 277574 | real decrease |
| all: reached Stage 3 | 57.1% [56.3% to 58.8%] | 50.3% [49.6% to 51.1%] | -6.8 [-8.4 to -5.5] | 42328 / 277574 | real decrease |
| all: reached Stage 4 | 36.3% [34.6% to 38.9%] | 14.9% [14.4% to 15.4%] | -21.2 [-24.0 to -19.9] | 42328 / 277574 | real decrease |
| all: reached Stage 5 | 16.3% [15.1% to 17.9%] | 4.7% [4.5% to 5.0%] | -11.5 [-13.1 to -10.3] | 42328 / 277574 | real decrease |
| all: median imprints per life | 4.0 [4.0 to 4.0] | 3.0 [3.0 to 3.0] | -1.0 [-1.0 to -1.0] | 42328 / 277574 | real decrease |
| all: median skills per life | 11.0 [11.0 to 11.0] | 7.0 [7.0 to 7.0] | -4.0 [-4.0 to -4.0] | 42328 / 277574 | real decrease |
| lives per seed | 2126.5 [2018.7 to 2204.8] | 13878.5 [13797.9 to 13970.1] | +11761.0 [+11616.9 to +11869.0] | 42328 / 277574 | real increase |
