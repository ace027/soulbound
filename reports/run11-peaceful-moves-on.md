# Run 11, step 2: Peaceful bots move on

Each table compares one variant with "peaceful-stays" (Peaceful bots do not go out of their way to change region, as before run 11) on the same 20 seeds (1 to 20). Values are medians across seeds with the 90% range (5th to 95th percentile). An effect is called real only when the 90% range of the seed-by-seed difference does not cross zero. Differences in shares are in percentage points. The configs are the variants in `tools/rule_tests.py`.

## shipped

Change: the rules as shipped.

| Metric | peaceful-stays | shipped | Difference | Lives (peaceful-stays / shipped) | Verdict |
|---|---|---|---|---|---|
| all: median life h | 17.6 [17.5 to 17.7] | 17.6 [17.5 to 17.7] | +0.0 [-0.0 to +0.0] | 277574 / 277295 | no clear effect |
| all: share of lives between 6 and 25 h | 67.8% [67.1% to 68.4%] | 67.5% [67.1% to 68.3%] | -0.2 [-0.3 to +0.0] | 277574 / 277295 | no clear effect |
| all: share that died | 23.4% [22.9% to 24.0%] | 23.4% [22.9% to 24.1%] | +0.0 [+0.0 to +0.0] | 277574 / 277295 | real increase |
| all: share that passed at a shrine | 69.4% [68.8% to 69.8%] | 69.4% [68.8% to 69.8%] | -0.0 [-0.1 to -0.0] | 277574 / 277295 | real decrease |
| all: share alive when the turning ended | 7.2% [7.2% to 7.2%] | 7.2% [7.2% to 7.3%] | +0.0 [+0.0 to +0.0] | 277574 / 277295 | real increase |
| fighter: median life h | 15.2 [15.0 to 15.4] | 15.2 [15.0 to 15.4] | +0.0 [+0.0 to +0.0] | 153065 / 153065 | no clear effect |
| fighter: share of lives between 6 and 25 h | 64.3% [63.5% to 65.0%] | 64.3% [63.5% to 65.0%] | +0.0 [+0.0 to +0.0] | 153065 / 153065 | no clear effect |
| fighter: share that died | 39.4% [38.6% to 40.2%] | 39.4% [38.6% to 40.2%] | +0.0 [+0.0 to +0.0] | 153065 / 153065 | no clear effect |
| fighter: share that passed at a shrine | 56.5% [55.7% to 57.3%] | 56.5% [55.7% to 57.3%] | +0.0 [+0.0 to +0.0] | 153065 / 153065 | no clear effect |
| fighter: share alive when the turning ended | 4.1% [4.0% to 4.1%] | 4.1% [4.0% to 4.1%] | +0.0 [+0.0 to +0.0] | 153065 / 153065 | no clear effect |
| explorer: median life h | 19.4 [19.3 to 19.7] | 19.4 [19.3 to 19.7] | +0.0 [+0.0 to +0.0] | 55420 / 55420 | no clear effect |
| explorer: share of lives between 6 and 25 h | 74.7% [73.3% to 76.0%] | 74.7% [73.3% to 76.0%] | +0.0 [+0.0 to +0.0] | 55420 / 55420 | no clear effect |
| explorer: share that died | 7.0% [6.2% to 7.5%] | 7.0% [6.2% to 7.5%] | +0.0 [+0.0 to +0.0] | 55420 / 55420 | no clear effect |
| explorer: share that passed at a shrine | 86.2% [85.8% to 86.9%] | 86.2% [85.8% to 86.9%] | +0.0 [+0.0 to +0.0] | 55420 / 55420 | no clear effect |
| explorer: share alive when the turning ended | 6.8% [6.7% to 6.9%] | 6.8% [6.7% to 6.9%] | +0.0 [+0.0 to +0.0] | 55420 / 55420 | no clear effect |
| crafter: median life h | 20.8 [20.6 to 21.1] | 20.8 [20.6 to 21.1] | +0.0 [+0.0 to +0.0] | 33350 / 33350 | no clear effect |
| crafter: share of lives between 6 and 25 h | 70.5% [68.9% to 71.7%] | 70.5% [68.9% to 71.7%] | +0.0 [+0.0 to +0.0] | 33350 / 33350 | no clear effect |
| crafter: share that died | 2.5% [1.9% to 2.9%] | 2.5% [1.9% to 2.9%] | +0.0 [+0.0 to +0.0] | 33350 / 33350 | no clear effect |
| crafter: share that passed at a shrine | 86.2% [85.7% to 86.8%] | 86.2% [85.7% to 86.8%] | +0.0 [+0.0 to +0.0] | 33350 / 33350 | no clear effect |
| crafter: share alive when the turning ended | 11.3% [11.2% to 11.4%] | 11.3% [11.2% to 11.4%] | +0.0 [+0.0 to +0.0] | 33350 / 33350 | no clear effect |
| peaceful: median life h | 22.0 [21.5 to 22.3] | 22.1 [21.8 to 22.5] | +0.1 [-0.4 to +0.9] | 18095 / 17816 | no clear effect |
| peaceful: share of lives between 6 and 25 h | 62.2% [60.4% to 64.3%] | 60.4% [57.3% to 62.7%] | -2.6 [-4.2 to +0.2] | 18095 / 17816 | no clear effect |
| peaceful: share that died | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 18095 / 17816 | no clear effect |
| peaceful: share that passed at a shrine | 86.2% [86.0% to 86.5%] | 86.0% [85.8% to 86.2%] | -0.2 [-0.4 to -0.0] | 18095 / 17816 | real decrease |
| peaceful: share alive when the turning ended | 13.8% [13.5% to 14.0%] | 14.0% [13.8% to 14.2%] | +0.2 [+0.0 to +0.4] | 18095 / 17816 | real increase |
| casual: median life h | 19.1 [18.8 to 19.5] | 19.1 [18.8 to 19.5] | +0.0 [+0.0 to +0.0] | 17644 / 17644 | no clear effect |
| casual: share of lives between 6 and 25 h | 75.5% [73.6% to 78.0%] | 75.5% [73.6% to 78.0%] | +0.0 [+0.0 to +0.0] | 17644 / 17644 | no clear effect |
| casual: share that died | 0.3% [0.0% to 0.6%] | 0.3% [0.0% to 0.6%] | +0.0 [+0.0 to +0.0] | 17644 / 17644 | no clear effect |
| casual: share that passed at a shrine | 78.3% [78.0% to 78.9%] | 78.3% [78.0% to 78.9%] | +0.0 [+0.0 to +0.0] | 17644 / 17644 | no clear effect |
| casual: share alive when the turning ended | 21.3% [20.9% to 21.7%] | 21.3% [20.9% to 21.7%] | +0.0 [+0.0 to +0.0] | 17644 / 17644 | no clear effect |
| fighter: reached Stage 2 | 78.2% [77.7% to 79.0%] | 78.2% [77.7% to 79.0%] | +0.0 [+0.0 to +0.0] | 153065 / 153065 | no clear effect |
| fighter: median h to Stage 2 | 1.9 [1.9 to 2.0] | 1.9 [1.9 to 2.0] | +0.0 [+0.0 to +0.0] | 119758 / 119758 | no clear effect |
| explorer: reached Stage 2 | 94.8% [94.4% to 95.6%] | 94.8% [94.4% to 95.6%] | +0.0 [+0.0 to +0.0] | 55420 / 55420 | no clear effect |
| explorer: median h to Stage 2 | 2.4 [2.3 to 2.4] | 2.4 [2.3 to 2.4] | +0.0 [+0.0 to +0.0] | 52598 / 52598 | no clear effect |
| explorer: Stage 2 time as a multiple of Fighter | 1.21 [1.18 to 1.22] | 1.21 [1.18 to 1.22] | +0.00 [+0.00 to +0.00] | 52598 / 52598 | no clear effect |
| explorer aiming for enlightened: median h to Stage 2 | 1.9 [1.9 to 2.1] | 1.9 [1.9 to 2.1] | +0.0 [+0.0 to +0.0] | 11834 / 11834 | no clear effect |
| explorer aiming for noble: median h to Stage 2 | 3.9 [3.7 to 4.1] | 3.9 [3.7 to 4.1] | +0.0 [+0.0 to +0.0] | 3871 / 3871 | no clear effect |
| crafter: reached Stage 2 | 87.7% [86.4% to 88.8%] | 87.7% [86.4% to 88.8%] | +0.0 [+0.0 to +0.0] | 33350 / 33350 | no clear effect |
| crafter: median h to Stage 2 | 3.8 [3.6 to 3.9] | 3.8 [3.6 to 3.9] | +0.0 [+0.0 to +0.0] | 29233 / 29233 | no clear effect |
| crafter: Stage 2 time as a multiple of Fighter | 1.95 [1.87 to 2.02] | 1.95 [1.87 to 2.02] | +0.00 [+0.00 to +0.00] | 29233 / 29233 | no clear effect |
| crafter aiming for enlightened: median h to Stage 2 | 2.7 [2.4 to 2.9] | 2.7 [2.4 to 2.9] | +0.0 [+0.0 to +0.0] | 2804 / 2804 | no clear effect |
| crafter aiming for noble: median h to Stage 2 | 5.4 [4.7 to 5.7] | 5.4 [4.7 to 5.7] | +0.0 [+0.0 to +0.0] | 8006 / 8006 | no clear effect |
| peaceful: reached Stage 2 | 86.5% [84.3% to 87.9%] | 94.4% [93.7% to 95.5%] | +8.0 [+5.8 to +10.6] | 18095 / 17816 | real increase |
| peaceful: median h to Stage 2 | 4.1 [3.8 to 4.3] | 3.4 [3.2 to 3.5] | -0.7 [-0.9 to -0.4] | 15624 / 16837 | real decrease |
| peaceful: Stage 2 time as a multiple of Fighter | 2.12 [1.96 to 2.17] | 1.72 [1.67 to 1.80] | -0.38 [-0.46 to -0.21] | 15624 / 16837 | real decrease |
| peaceful aiming for enlightened: median h to Stage 2 | 2.6 [2.5 to 2.9] | 2.6 [2.5 to 2.9] | +0.0 [-0.2 to +0.4] | 3588 / 3713 | no clear effect |
| peaceful aiming for noble: median h to Stage 2 | 10.0 [9.7 to 10.1] | 3.0 [2.7 to 3.4] | -7.0 [-7.3 to -6.6] | 3381 / 3589 | real decrease |
| casual: reached Stage 2 | 96.7% [95.8% to 97.2%] | 96.7% [95.8% to 97.2%] | +0.0 [+0.0 to +0.0] | 17644 / 17644 | no clear effect |
| casual: median h to Stage 2 | 2.9 [2.8 to 2.9] | 2.9 [2.8 to 2.9] | +0.0 [+0.0 to +0.0] | 17034 / 17034 | no clear effect |
| casual: Stage 2 time as a multiple of Fighter | 1.47 [1.44 to 1.51] | 1.47 [1.44 to 1.51] | +0.00 [+0.00 to +0.00] | 17034 / 17034 | no clear effect |
| casual aiming for enlightened: median h to Stage 2 | 2.5 [2.2 to 2.7] | 2.5 [2.2 to 2.7] | +0.0 [+0.0 to +0.0] | 2690 / 2690 | no clear effect |
| casual aiming for noble: median h to Stage 2 | 3.6 [3.1 to 4.1] | 3.6 [3.1 to 4.1] | +0.0 [+0.0 to +0.0] | 2646 / 2646 | no clear effect |
| all: share of lives ending in Stages 3 to 5 | 50.3% [49.6% to 51.0%] | 50.8% [50.1% to 51.5%] | +0.6 [+0.3 to +0.7] | 277574 / 277295 | real increase |
| all: reached Stage 3 | 50.3% [49.6% to 51.1%] | 50.8% [50.1% to 51.5%] | +0.6 [+0.3 to +0.7] | 277574 / 277295 | real increase |
| all: reached Stage 4 | 14.9% [14.4% to 15.4%] | 15.3% [14.8% to 15.7%] | +0.3 [+0.1 to +0.5] | 277574 / 277295 | real increase |
| all: reached Stage 5 | 4.7% [4.5% to 5.0%] | 4.7% [4.5% to 5.0%] | +0.0 [-0.0 to +0.1] | 277574 / 277295 | no clear effect |
| all: median imprints per life | 3.0 [3.0 to 3.0] | 3.0 [3.0 to 3.0] | +0.0 [+0.0 to +0.0] | 277574 / 277295 | no clear effect |
| all: median skills per life | 7.0 [7.0 to 7.0] | 7.0 [7.0 to 7.0] | +0.0 [+0.0 to +0.0] | 277574 / 277295 | no clear effect |
| lives per seed | 13878.5 [13797.9 to 13970.1] | 13863.5 [13785.4 to 13962.6] | -13.5 [-25.3 to -2.7] | 277574 / 277295 | real decrease |
