# Ways for a hazard to kill: six trials

Each table compares one variant with "shipped" (the rules as shipped) on the same 20 seeds (1 to 20). Values are medians across seeds with the 90% range (5th to 95th percentile). An effect is called real only when the 90% range of the seed-by-seed difference does not cross zero. Differences in shares are in percentage points. The configs are the variants in `tools/rule_tests.py`.

## press-on-1-in-4

Change: a bot hurt enough to rest presses on for an hour of play 1 time in 4; the hazard rules are as written.

| Metric | shipped | press-on-1-in-4 | Difference | Lives (shipped / press-on-1-in-4) | Verdict |
|---|---|---|---|---|---|
| all: median life h | 17.6 [17.5 to 17.7] | 17.6 [17.4 to 17.7] | -0.1 [-0.3 to +0.1] | 277295 / 278545 | no clear effect |
| all: share of lives between 6 and 25 h | 67.5% [67.1% to 68.3%] | 67.3% [66.9% to 67.8%] | -0.3 [-1.0 to +0.6] | 277295 / 278545 | no clear effect |
| all: share that died | 23.4% [22.9% to 24.1%] | 24.6% [24.2% to 25.0%] | +1.1 [+0.5 to +1.7] | 277295 / 278545 | real increase |
| all: share killed by a hazard | 1.8% [1.6% to 2.0%] | 2.6% [2.4% to 2.9%] | +0.8 [+0.5 to +1.2] | 277295 / 278545 | real increase |
| all: share killed in combat | 21.7% [21.1% to 22.1%] | 21.9% [21.5% to 22.5%] | +0.2 [-0.4 to +0.9] | 277295 / 278545 | no clear effect |
| all: share that passed at a shrine | 69.4% [68.8% to 69.8%] | 68.3% [67.8% to 68.6%] | -1.1 [-1.7 to -0.4] | 277295 / 278545 | real decrease |
| all: share alive when the turning ended | 7.2% [7.2% to 7.3%] | 7.2% [7.2% to 7.2%] | -0.0 [-0.1 to +0.0] | 277295 / 278545 | no clear effect |
| fighter: median life h | 15.2 [15.0 to 15.4] | 15.1 [15.0 to 15.2] | -0.1 [-0.3 to +0.0] | 153065 / 154024 | no clear effect |
| fighter: share of lives between 6 and 25 h | 64.3% [63.5% to 65.0%] | 64.0% [63.5% to 64.3%] | -0.3 [-1.2 to +0.3] | 153065 / 154024 | no clear effect |
| fighter: share that died | 39.4% [38.6% to 40.2%] | 40.9% [40.3% to 41.8%] | +1.5 [+0.3 to +2.3] | 153065 / 154024 | real increase |
| fighter: share killed by a hazard | 3.0% [2.8% to 3.3%] | 4.0% [3.8% to 4.5%] | +1.0 [+0.5 to +1.7] | 153065 / 154024 | real increase |
| fighter: share killed in combat | 36.5% [35.6% to 37.2%] | 36.7% [36.1% to 37.8%] | +0.5 [-0.5 to +1.2] | 153065 / 154024 | no clear effect |
| fighter: share that passed at a shrine | 56.5% [55.7% to 57.3%] | 55.1% [54.2% to 55.6%] | -1.4 [-2.2 to -0.3] | 153065 / 154024 | real decrease |
| fighter: share alive when the turning ended | 4.1% [4.0% to 4.1%] | 4.0% [4.0% to 4.1%] | -0.0 [-0.1 to +0.0] | 153065 / 154024 | no clear effect |
| explorer: median life h | 19.4 [19.3 to 19.7] | 19.4 [19.2 to 19.6] | -0.0 [-0.4 to +0.3] | 55420 / 55386 | no clear effect |
| explorer: share of lives between 6 and 25 h | 74.7% [73.3% to 76.0%] | 74.6% [73.1% to 76.2%] | -0.3 [-1.7 to +2.4] | 55420 / 55386 | no clear effect |
| explorer: share that died | 7.0% [6.2% to 7.5%] | 7.9% [7.1% to 8.7%] | +0.9 [-0.1 to +1.8] | 55420 / 55386 | no clear effect |
| explorer: share killed by a hazard | 0.6% [0.4% to 0.7%] | 1.6% [1.4% to 1.9%] | +1.1 [+0.7 to +1.4] | 55420 / 55386 | real increase |
| explorer: share killed in combat | 6.4% [5.8% to 7.0%] | 6.3% [5.8% to 6.9%] | -0.2 [-1.0 to +0.7] | 55420 / 55386 | no clear effect |
| explorer: share that passed at a shrine | 86.2% [85.8% to 86.9%] | 85.3% [84.6% to 86.1%] | -1.0 [-1.9 to -0.0] | 55420 / 55386 | real decrease |
| explorer: share alive when the turning ended | 6.8% [6.7% to 6.9%] | 6.8% [6.7% to 6.8%] | +0.0 [-0.1 to +0.1] | 55420 / 55386 | no clear effect |
| crafter: median life h | 20.8 [20.6 to 21.1] | 20.8 [20.7 to 21.1] | +0.0 [-0.2 to +0.3] | 33350 / 33457 | no clear effect |
| crafter: share of lives between 6 and 25 h | 70.5% [68.9% to 71.7%] | 69.8% [68.4% to 71.0%] | -1.0 [-2.0 to +1.5] | 33350 / 33457 | no clear effect |
| crafter: share that died | 2.5% [1.9% to 2.9%] | 2.8% [2.0% to 3.4%] | +0.5 [-0.8 to +0.9] | 33350 / 33457 | no clear effect |
| crafter: share killed by a hazard | 0.2% [0.1% to 0.3%] | 0.4% [0.2% to 0.7%] | +0.3 [-0.1 to +0.5] | 33350 / 33457 | no clear effect |
| crafter: share killed in combat | 2.3% [1.7% to 2.8%] | 2.4% [1.7% to 2.9%] | +0.2 [-1.0 to +0.7] | 33350 / 33457 | no clear effect |
| crafter: share that passed at a shrine | 86.2% [85.7% to 86.8%] | 85.9% [85.4% to 86.8%] | -0.5 [-1.0 to +0.8] | 33350 / 33457 | no clear effect |
| crafter: share alive when the turning ended | 11.3% [11.2% to 11.4%] | 11.2% [11.1% to 11.4%] | -0.0 [-0.1 to +0.2] | 33350 / 33457 | no clear effect |
| peaceful: median life h | 22.1 [21.8 to 22.5] | 22.2 [21.8 to 22.5] | +0.0 [-0.5 to +0.5] | 17816 / 17892 | no clear effect |
| peaceful: share of lives between 6 and 25 h | 60.4% [57.3% to 62.7%] | 60.5% [58.7% to 63.8%] | +0.5 [-1.2 to +3.5] | 17816 / 17892 | no clear effect |
| peaceful: share that died | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.2%] | +0.0 [+0.0 to +0.2] | 17816 / 17892 | no clear effect |
| peaceful: share killed by a hazard | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.2%] | +0.0 [+0.0 to +0.2] | 17816 / 17892 | no clear effect |
| peaceful: share killed in combat | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 17816 / 17892 | no clear effect |
| peaceful: share that passed at a shrine | 86.0% [85.8% to 86.2%] | 86.0% [85.7% to 86.3%] | -0.0 [-0.3 to +0.3] | 17816 / 17892 | no clear effect |
| peaceful: share alive when the turning ended | 14.0% [13.8% to 14.2%] | 14.0% [13.6% to 14.2%] | -0.1 [-0.4 to +0.2] | 17816 / 17892 | no clear effect |
| casual: median life h | 19.1 [18.8 to 19.5] | 19.1 [18.8 to 19.3] | -0.0 [-0.5 to +0.4] | 17644 / 17786 | no clear effect |
| casual: share of lives between 6 and 25 h | 75.5% [73.6% to 78.0%] | 76.0% [73.1% to 78.9%] | +0.9 [-2.4 to +2.5] | 17644 / 17786 | no clear effect |
| casual: share that died | 0.3% [0.0% to 0.6%] | 0.4% [0.1% to 0.8%] | +0.1 [-0.3 to +0.3] | 17644 / 17786 | no clear effect |
| casual: share killed by a hazard | 0.0% [0.0% to 0.2%] | 0.0% [0.0% to 0.1%] | +0.0 [-0.2 to +0.1] | 17644 / 17786 | no clear effect |
| casual: share killed in combat | 0.3% [0.0% to 0.5%] | 0.3% [0.1% to 0.7%] | +0.1 [-0.2 to +0.3] | 17644 / 17786 | no clear effect |
| casual: share that passed at a shrine | 78.3% [78.0% to 78.9%] | 78.5% [78.1% to 78.9%] | +0.1 [-0.4 to +0.5] | 17644 / 17786 | no clear effect |
| casual: share alive when the turning ended | 21.3% [20.9% to 21.7%] | 21.2% [20.9% to 21.4%] | -0.2 [-0.7 to +0.3] | 17644 / 17786 | no clear effect |
| fighter: reached Stage 2 | 78.2% [77.7% to 79.0%] | 78.5% [77.7% to 79.1%] | +0.3 [-0.6 to +1.0] | 153065 / 154024 | no clear effect |
| fighter: reached Stage 4 | 11.0% [10.5% to 11.4%] | 11.3% [10.6% to 11.7%] | +0.2 [-0.2 to +1.0] | 153065 / 154024 | no clear effect |
| fighter: median h to Stage 2 | 1.9 [1.9 to 2.0] | 2.0 [1.9 to 2.0] | +0.0 [-0.0 to +0.0] | 119758 / 120826 | no clear effect |
| explorer: reached Stage 2 | 94.8% [94.4% to 95.6%] | 94.9% [94.0% to 95.3%] | +0.2 [-1.3 to +0.6] | 55420 / 55386 | no clear effect |
| explorer: reached Stage 4 | 16.2% [14.4% to 17.3%] | 16.3% [15.5% to 16.9%] | +0.1 [-1.3 to +1.5] | 55420 / 55386 | no clear effect |
| explorer: median h to Stage 2 | 2.4 [2.3 to 2.4] | 2.4 [2.3 to 2.4] | +0.0 [-0.1 to +0.1] | 52598 / 52511 | no clear effect |
| explorer: Stage 2 time as a multiple of Fighter | 1.21 [1.18 to 1.22] | 1.21 [1.18 to 1.24] | +0.00 [-0.04 to +0.04] | 52598 / 52511 | no clear effect |
| explorer aiming for enlightened: median h to Stage 2 | 1.9 [1.9 to 2.1] | 2.0 [1.9 to 2.1] | +0.0 [-0.1 to +0.2] | 11834 / 11588 | no clear effect |
| explorer aiming for noble: median h to Stage 2 | 3.9 [3.7 to 4.1] | 4.0 [3.8 to 4.1] | +0.1 [-0.1 to +0.3] | 3871 / 3939 | no clear effect |
| crafter: reached Stage 2 | 87.7% [86.4% to 88.8%] | 87.7% [86.3% to 88.8%] | -0.1 [-1.7 to +1.2] | 33350 / 33457 | no clear effect |
| crafter: reached Stage 4 | 22.0% [20.1% to 24.9%] | 22.7% [21.4% to 24.0%] | +0.9 [-2.0 to +2.3] | 33350 / 33457 | no clear effect |
| crafter: median h to Stage 2 | 3.8 [3.6 to 3.9] | 3.8 [3.6 to 3.9] | -0.1 [-0.3 to +0.2] | 29233 / 29298 | no clear effect |
| crafter: Stage 2 time as a multiple of Fighter | 1.95 [1.87 to 2.02] | 1.93 [1.83 to 2.00] | -0.02 [-0.14 to +0.10] | 29233 / 29298 | no clear effect |
| crafter aiming for enlightened: median h to Stage 2 | 2.7 [2.4 to 2.9] | 2.7 [2.2 to 3.0] | -0.0 [-0.4 to +0.4] | 2804 / 2661 | no clear effect |
| crafter aiming for noble: median h to Stage 2 | 5.4 [4.7 to 5.7] | 5.3 [4.7 to 5.7] | -0.1 [-0.7 to +0.6] | 8006 / 7980 | no clear effect |
| peaceful: reached Stage 2 | 94.4% [93.7% to 95.5%] | 94.6% [93.2% to 95.8%] | -0.3 [-1.2 to +1.2] | 17816 / 17892 | no clear effect |
| peaceful: reached Stage 4 | 34.6% [32.1% to 35.6%] | 33.3% [31.6% to 35.1%] | -0.7 [-2.8 to +1.4] | 17816 / 17892 | no clear effect |
| peaceful: median h to Stage 2 | 3.4 [3.2 to 3.5] | 3.4 [3.2 to 3.5] | +0.0 [-0.2 to +0.1] | 16837 / 16895 | no clear effect |
| peaceful: Stage 2 time as a multiple of Fighter | 1.72 [1.67 to 1.80] | 1.73 [1.63 to 1.81] | +0.01 [-0.10 to +0.06] | 16837 / 16895 | no clear effect |
| peaceful aiming for enlightened: median h to Stage 2 | 2.6 [2.5 to 2.9] | 2.7 [2.4 to 2.9] | +0.0 [-0.1 to +0.3] | 3713 / 3594 | no clear effect |
| peaceful aiming for noble: median h to Stage 2 | 3.0 [2.7 to 3.4] | 3.0 [2.7 to 3.2] | -0.0 [-0.4 to +0.2] | 3589 / 3741 | no clear effect |
| casual: reached Stage 2 | 96.7% [95.8% to 97.2%] | 96.4% [95.4% to 96.9%] | -0.2 [-1.4 to +1.1] | 17644 / 17786 | no clear effect |
| casual: reached Stage 4 | 18.3% [16.3% to 19.9%] | 17.3% [15.7% to 19.6%] | -0.6 [-2.8 to +1.7] | 17644 / 17786 | no clear effect |
| casual: median h to Stage 2 | 2.9 [2.8 to 2.9] | 2.9 [2.7 to 2.9] | -0.0 [-0.1 to +0.1] | 17034 / 17132 | no clear effect |
| casual: Stage 2 time as a multiple of Fighter | 1.47 [1.44 to 1.51] | 1.47 [1.41 to 1.50] | -0.02 [-0.07 to +0.03] | 17034 / 17132 | no clear effect |
| casual aiming for enlightened: median h to Stage 2 | 2.5 [2.2 to 2.7] | 2.5 [2.3 to 2.9] | +0.0 [-0.3 to +0.4] | 2690 / 2702 | no clear effect |
| casual aiming for noble: median h to Stage 2 | 3.6 [3.1 to 4.1] | 3.7 [3.4 to 4.0] | +0.1 [-0.3 to +0.4] | 2646 / 2625 | no clear effect |
| all: share of lives ending in Stages 3 to 5 | 50.8% [50.1% to 51.5%] | 50.7% [50.2% to 51.4%] | -0.2 [-0.9 to +0.8] | 277295 / 278545 | no clear effect |
| all: reached Stage 2 | 84.9% [84.6% to 85.3%] | 84.9% [84.6% to 85.3%] | -0.0 [-0.4 to +0.7] | 277295 / 278545 | no clear effect |
| all: reached Stage 3 | 50.8% [50.1% to 51.5%] | 50.8% [50.3% to 51.4%] | -0.2 [-0.9 to +0.8] | 277295 / 278545 | no clear effect |
| all: reached Stage 4 | 15.3% [14.8% to 15.7%] | 15.4% [15.2% to 15.7%] | +0.1 [-0.2 to +0.5] | 277295 / 278545 | no clear effect |
| all: reached Stage 5 | 4.7% [4.5% to 5.0%] | 4.8% [4.6% to 5.1%] | +0.0 [-0.3 to +0.4] | 277295 / 278545 | no clear effect |
| all: median imprints per life | 3.0 [3.0 to 3.0] | 3.0 [3.0 to 3.0] | +0.0 [+0.0 to +0.0] | 277295 / 278545 | no clear effect |
| all: median skills per life | 7.0 [7.0 to 7.0] | 7.0 [7.0 to 7.0] | +0.0 [+0.0 to +0.0] | 277295 / 278545 | no clear effect |
| lives per seed | 13863.5 [13785.4 to 13962.6] | 13932.5 [13819.3 to 13985.0] | +64.5 [-42.9 to +150.2] | 277295 / 278545 | no clear effect |

## press-on-always

Change: a hurt bot never stops to rest for that reason; the hazard rules are as written.

| Metric | shipped | press-on-always | Difference | Lives (shipped / press-on-always) | Verdict |
|---|---|---|---|---|---|
| all: median life h | 17.6 [17.5 to 17.7] | 17.3 [17.2 to 17.4] | -0.3 [-0.4 to -0.2] | 277295 / 281936 | real decrease |
| all: share of lives between 6 and 25 h | 67.5% [67.1% to 68.3%] | 67.2% [66.6% to 67.6%] | -0.5 [-1.2 to +0.4] | 277295 / 281936 | no clear effect |
| all: share that died | 23.4% [22.9% to 24.1%] | 27.0% [26.6% to 27.7%] | +3.6 [+2.8 to +4.1] | 277295 / 281936 | real increase |
| all: share killed by a hazard | 1.8% [1.6% to 2.0%] | 4.2% [4.0% to 4.5%] | +2.5 [+2.2 to +2.7] | 277295 / 281936 | real increase |
| all: share killed in combat | 21.7% [21.1% to 22.1%] | 22.7% [22.3% to 23.4%] | +1.2 [+0.3 to +1.6] | 277295 / 281936 | real increase |
| all: share that passed at a shrine | 69.4% [68.8% to 69.8%] | 65.9% [65.3% to 66.3%] | -3.4 [-3.9 to -2.7] | 277295 / 281936 | real decrease |
| all: share alive when the turning ended | 7.2% [7.2% to 7.3%] | 7.1% [7.1% to 7.1%] | -0.1 [-0.2 to -0.1] | 277295 / 281936 | real decrease |
| fighter: median life h | 15.2 [15.0 to 15.4] | 14.8 [14.6 to 14.9] | -0.4 [-0.6 to -0.3] | 153065 / 157392 | real decrease |
| fighter: share of lives between 6 and 25 h | 64.3% [63.5% to 65.0%] | 63.7% [62.9% to 64.4%] | -0.8 [-1.6 to +0.5] | 153065 / 157392 | no clear effect |
| fighter: share that died | 39.4% [38.6% to 40.2%] | 44.0% [43.1% to 44.8%] | +4.6 [+3.4 to +5.5] | 153065 / 157392 | real increase |
| fighter: share killed by a hazard | 3.0% [2.8% to 3.3%] | 5.9% [5.6% to 6.4%] | +3.0 [+2.3 to +3.4] | 153065 / 157392 | real increase |
| fighter: share killed in combat | 36.5% [35.6% to 37.2%] | 38.0% [37.2% to 38.9%] | +1.8 [+0.6 to +2.7] | 153065 / 157392 | real increase |
| fighter: share that passed at a shrine | 56.5% [55.7% to 57.3%] | 52.0% [51.3% to 53.0%] | -4.5 [-5.4 to -3.3] | 153065 / 157392 | real decrease |
| fighter: share alive when the turning ended | 4.1% [4.0% to 4.1%] | 4.0% [3.9% to 4.0%] | -0.1 [-0.2 to -0.1] | 153065 / 157392 | real decrease |
| explorer: median life h | 19.4 [19.3 to 19.7] | 19.3 [19.1 to 19.4] | -0.1 [-0.5 to +0.1] | 55420 / 55483 | no clear effect |
| explorer: share of lives between 6 and 25 h | 74.7% [73.3% to 76.0%] | 74.5% [73.1% to 75.5%] | -0.6 [-1.6 to +1.9] | 55420 / 55483 | no clear effect |
| explorer: share that died | 7.0% [6.2% to 7.5%] | 9.5% [9.0% to 10.5%] | +2.5 [+2.0 to +3.6] | 55420 / 55483 | real increase |
| explorer: share killed by a hazard | 0.6% [0.4% to 0.7%] | 3.6% [3.1% to 4.0%] | +3.1 [+2.5 to +3.4] | 55420 / 55483 | real increase |
| explorer: share killed in combat | 6.4% [5.8% to 7.0%] | 6.0% [5.6% to 6.8%] | -0.3 [-1.1 to +0.3] | 55420 / 55483 | no clear effect |
| explorer: share that passed at a shrine | 86.2% [85.8% to 86.9%] | 83.7% [82.7% to 84.2%] | -2.5 [-3.6 to -2.0] | 55420 / 55483 | real decrease |
| explorer: share alive when the turning ended | 6.8% [6.7% to 6.9%] | 6.8% [6.6% to 6.8%] | +0.0 [-0.1 to +0.1] | 55420 / 55483 | no clear effect |
| crafter: median life h | 20.8 [20.6 to 21.1] | 20.9 [20.7 to 21.0] | +0.1 [-0.4 to +0.4] | 33350 / 33369 | no clear effect |
| crafter: share of lives between 6 and 25 h | 70.5% [68.9% to 71.7%] | 70.2% [68.1% to 71.0%] | -0.3 [-4.1 to +2.1] | 33350 / 33369 | no clear effect |
| crafter: share that died | 2.5% [1.9% to 2.9%] | 3.3% [2.6% to 3.9%] | +0.7 [+0.2 to +1.7] | 33350 / 33369 | real increase |
| crafter: share killed by a hazard | 0.2% [0.1% to 0.3%] | 0.9% [0.6% to 1.2%] | +0.8 [+0.4 to +1.1] | 33350 / 33369 | real increase |
| crafter: share killed in combat | 2.3% [1.7% to 2.8%] | 2.5% [1.7% to 2.7%] | -0.0 [-0.6 to +0.9] | 33350 / 33369 | no clear effect |
| crafter: share that passed at a shrine | 86.2% [85.7% to 86.8%] | 85.5% [84.8% to 86.1%] | -0.7 [-1.6 to -0.1] | 33350 / 33369 | real decrease |
| crafter: share alive when the turning ended | 11.3% [11.2% to 11.4%] | 11.3% [11.2% to 11.4%] | -0.0 [-0.2 to +0.2] | 33350 / 33369 | no clear effect |
| peaceful: median life h | 22.1 [21.8 to 22.5] | 22.2 [21.9 to 22.6] | +0.0 [-0.5 to +0.4] | 17816 / 17930 | no clear effect |
| peaceful: share of lives between 6 and 25 h | 60.4% [57.3% to 62.7%] | 60.9% [58.7% to 63.8%] | +0.7 [-2.0 to +3.9] | 17816 / 17930 | no clear effect |
| peaceful: share that died | 0.0% [0.0% to 0.0%] | 1.2% [0.8% to 2.1%] | +1.2 [+0.8 to +2.1] | 17816 / 17930 | real increase |
| peaceful: share killed by a hazard | 0.0% [0.0% to 0.0%] | 1.2% [0.8% to 2.1%] | +1.2 [+0.8 to +2.1] | 17816 / 17930 | real increase |
| peaceful: share killed in combat | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 17816 / 17930 | no clear effect |
| peaceful: share that passed at a shrine | 86.0% [85.8% to 86.2%] | 84.8% [84.0% to 85.2%] | -1.1 [-2.1 to -0.6] | 17816 / 17930 | real decrease |
| peaceful: share alive when the turning ended | 14.0% [13.8% to 14.2%] | 13.9% [13.7% to 14.2%] | -0.1 [-0.4 to +0.1] | 17816 / 17930 | no clear effect |
| casual: median life h | 19.1 [18.8 to 19.5] | 19.1 [18.7 to 19.4] | -0.1 [-0.5 to +0.3] | 17644 / 17762 | no clear effect |
| casual: share of lives between 6 and 25 h | 75.5% [73.6% to 78.0%] | 75.6% [73.0% to 76.9%] | -0.2 [-3.9 to +3.0] | 17644 / 17762 | no clear effect |
| casual: share that died | 0.3% [0.0% to 0.6%] | 0.6% [0.2% to 1.1%] | +0.3 [-0.2 to +0.8] | 17644 / 17762 | no clear effect |
| casual: share killed by a hazard | 0.0% [0.0% to 0.2%] | 0.1% [0.0% to 0.6%] | +0.1 [-0.1 to +0.6] | 17644 / 17762 | no clear effect |
| casual: share killed in combat | 0.3% [0.0% to 0.5%] | 0.5% [0.2% to 0.9%] | +0.1 [-0.1 to +0.8] | 17644 / 17762 | no clear effect |
| casual: share that passed at a shrine | 78.3% [78.0% to 78.9%] | 78.1% [77.7% to 78.8%] | -0.1 [-1.1 to +0.5] | 17644 / 17762 | no clear effect |
| casual: share alive when the turning ended | 21.3% [20.9% to 21.7%] | 21.1% [21.0% to 21.5%] | -0.2 [-0.7 to +0.5] | 17644 / 17762 | no clear effect |
| fighter: reached Stage 2 | 78.2% [77.7% to 79.0%] | 78.7% [77.5% to 79.4%] | +0.5 [-0.8 to +1.3] | 153065 / 157392 | no clear effect |
| fighter: reached Stage 4 | 11.0% [10.5% to 11.4%] | 11.5% [11.2% to 11.9%] | +0.5 [-0.0 to +1.1] | 153065 / 157392 | no clear effect |
| fighter: median h to Stage 2 | 1.9 [1.9 to 2.0] | 1.9 [1.9 to 2.0] | -0.0 [-0.0 to +0.0] | 119758 / 123708 | no clear effect |
| explorer: reached Stage 2 | 94.8% [94.4% to 95.6%] | 94.8% [93.9% to 95.3%] | -0.0 [-0.8 to +0.6] | 55420 / 55483 | no clear effect |
| explorer: reached Stage 4 | 16.2% [14.4% to 17.3%] | 16.6% [15.7% to 17.8%] | +0.4 [-0.8 to +2.5] | 55420 / 55483 | no clear effect |
| explorer: median h to Stage 2 | 2.4 [2.3 to 2.4] | 2.4 [2.3 to 2.4] | +0.0 [-0.0 to +0.1] | 52598 / 52620 | no clear effect |
| explorer: Stage 2 time as a multiple of Fighter | 1.21 [1.18 to 1.22] | 1.21 [1.19 to 1.24] | +0.01 [-0.02 to +0.02] | 52598 / 52620 | no clear effect |
| explorer aiming for enlightened: median h to Stage 2 | 1.9 [1.9 to 2.1] | 2.0 [1.8 to 2.1] | +0.0 [-0.1 to +0.1] | 11834 / 11923 | no clear effect |
| explorer aiming for noble: median h to Stage 2 | 3.9 [3.7 to 4.1] | 4.2 [4.0 to 4.3] | +0.3 [+0.0 to +0.5] | 3871 / 3887 | real increase |
| crafter: reached Stage 2 | 87.7% [86.4% to 88.8%] | 88.0% [87.1% to 89.1%] | +0.4 [-0.7 to +1.8] | 33350 / 33369 | no clear effect |
| crafter: reached Stage 4 | 22.0% [20.1% to 24.9%] | 22.6% [21.2% to 24.0%] | +0.7 [-1.2 to +2.9] | 33350 / 33369 | no clear effect |
| crafter: median h to Stage 2 | 3.8 [3.6 to 3.9] | 3.8 [3.6 to 4.0] | +0.0 [-0.2 to +0.3] | 29233 / 29378 | no clear effect |
| crafter: Stage 2 time as a multiple of Fighter | 1.95 [1.87 to 2.02] | 1.95 [1.86 to 2.02] | +0.01 [-0.11 to +0.13] | 29233 / 29378 | no clear effect |
| crafter aiming for enlightened: median h to Stage 2 | 2.7 [2.4 to 2.9] | 2.7 [2.4 to 2.9] | -0.0 [-0.3 to +0.2] | 2804 / 2741 | no clear effect |
| crafter aiming for noble: median h to Stage 2 | 5.4 [4.7 to 5.7] | 5.4 [4.7 to 5.8] | +0.1 [-0.7 to +0.7] | 8006 / 8008 | no clear effect |
| peaceful: reached Stage 2 | 94.4% [93.7% to 95.5%] | 93.9% [92.6% to 95.6%] | -0.3 [-1.9 to +1.0] | 17816 / 17930 | no clear effect |
| peaceful: reached Stage 4 | 34.6% [32.1% to 35.6%] | 33.2% [31.4% to 35.9%] | -0.6 [-3.1 to +1.5] | 17816 / 17930 | no clear effect |
| peaceful: median h to Stage 2 | 3.4 [3.2 to 3.5] | 3.4 [3.2 to 3.5] | +0.0 [-0.2 to +0.1] | 16837 / 16880 | no clear effect |
| peaceful: Stage 2 time as a multiple of Fighter | 1.72 [1.67 to 1.80] | 1.73 [1.66 to 1.82] | +0.00 [-0.08 to +0.08] | 16837 / 16880 | no clear effect |
| peaceful aiming for enlightened: median h to Stage 2 | 2.6 [2.5 to 2.9] | 2.7 [2.5 to 2.9] | +0.0 [-0.2 to +0.2] | 3713 / 3593 | no clear effect |
| peaceful aiming for noble: median h to Stage 2 | 3.0 [2.7 to 3.4] | 3.0 [2.7 to 3.3] | +0.0 [-0.2 to +0.2] | 3589 / 3693 | no clear effect |
| casual: reached Stage 2 | 96.7% [95.8% to 97.2%] | 96.1% [94.9% to 97.1%] | -0.4 [-1.6 to +1.0] | 17644 / 17762 | no clear effect |
| casual: reached Stage 4 | 18.3% [16.3% to 19.9%] | 17.0% [15.8% to 20.0%] | -1.1 [-3.5 to +1.8] | 17644 / 17762 | no clear effect |
| casual: median h to Stage 2 | 2.9 [2.8 to 2.9] | 2.9 [2.8 to 3.0] | +0.0 [-0.1 to +0.1] | 17034 / 17073 | no clear effect |
| casual: Stage 2 time as a multiple of Fighter | 1.47 [1.44 to 1.51] | 1.49 [1.46 to 1.53] | +0.01 [-0.02 to +0.07] | 17034 / 17073 | no clear effect |
| casual aiming for enlightened: median h to Stage 2 | 2.5 [2.2 to 2.7] | 2.5 [2.3 to 2.7] | +0.1 [-0.4 to +0.4] | 2690 / 2628 | no clear effect |
| casual aiming for noble: median h to Stage 2 | 3.6 [3.1 to 4.1] | 3.7 [3.3 to 4.2] | +0.1 [-0.4 to +0.6] | 2646 / 2652 | no clear effect |
| all: share of lives ending in Stages 3 to 5 | 50.8% [50.1% to 51.5%] | 50.2% [49.7% to 50.8%] | -0.5 [-1.5 to +0.4] | 277295 / 281936 | no clear effect |
| all: reached Stage 2 | 84.9% [84.6% to 85.3%] | 85.1% [84.2% to 85.4%] | +0.0 [-0.7 to +0.6] | 277295 / 281936 | no clear effect |
| all: reached Stage 3 | 50.8% [50.1% to 51.5%] | 50.2% [49.7% to 50.8%] | -0.5 [-1.5 to +0.4] | 277295 / 281936 | no clear effect |
| all: reached Stage 4 | 15.3% [14.8% to 15.7%] | 15.6% [15.3% to 15.8%] | +0.3 [-0.3 to +0.9] | 277295 / 281936 | no clear effect |
| all: reached Stage 5 | 4.7% [4.5% to 5.0%] | 4.6% [4.4% to 4.9%] | -0.1 [-0.5 to +0.3] | 277295 / 281936 | no clear effect |
| all: median imprints per life | 3.0 [3.0 to 3.0] | 3.0 [3.0 to 3.0] | +0.0 [+0.0 to +0.0] | 277295 / 281936 | no clear effect |
| all: median skills per life | 7.0 [7.0 to 7.0] | 7.0 [7.0 to 7.0] | +0.0 [+0.0 to +0.0] | 277295 / 281936 | no clear effect |
| lives per seed | 13863.5 [13785.4 to 13962.6] | 14090.0 [14014.0 to 14183.0] | +230.0 [+126.1 to +337.5] | 277295 / 281936 | real increase |

## lethal-tier-4-1-in-10

Change: one hazard in ten brings the character down, in danger tiers 4 and 5 only.

| Metric | shipped | lethal-tier-4-1-in-10 | Difference | Lives (shipped / lethal-tier-4-1-in-10) | Verdict |
|---|---|---|---|---|---|
| all: median life h | 17.6 [17.5 to 17.7] | 17.5 [17.4 to 17.6] | -0.1 [-0.2 to -0.0] | 277295 / 279352 | real decrease |
| all: share of lives between 6 and 25 h | 67.5% [67.1% to 68.3%] | 67.5% [67.0% to 68.1%] | -0.1 [-0.7 to +0.5] | 277295 / 279352 | no clear effect |
| all: share that died | 23.4% [22.9% to 24.1%] | 24.6% [24.3% to 24.9%] | +1.2 [+0.5 to +1.8] | 277295 / 279352 | real increase |
| all: share killed by a hazard | 1.8% [1.6% to 2.0%] | 3.0% [2.7% to 3.2%] | +1.1 [+0.8 to +1.4] | 277295 / 279352 | real increase |
| all: share killed in combat | 21.7% [21.1% to 22.1%] | 21.6% [21.3% to 22.1%] | +0.0 [-0.6 to +0.6] | 277295 / 279352 | no clear effect |
| all: share that passed at a shrine | 69.4% [68.8% to 69.8%] | 68.3% [68.0% to 68.5%] | -1.1 [-1.7 to -0.5] | 277295 / 279352 | real decrease |
| all: share alive when the turning ended | 7.2% [7.2% to 7.3%] | 7.2% [7.1% to 7.2%] | -0.1 [-0.1 to -0.0] | 277295 / 279352 | real decrease |
| fighter: median life h | 15.2 [15.0 to 15.4] | 15.1 [15.0 to 15.2] | -0.1 [-0.3 to +0.0] | 153065 / 154237 | no clear effect |
| fighter: share of lives between 6 and 25 h | 64.3% [63.5% to 65.0%] | 64.2% [63.3% to 64.8%] | -0.2 [-1.0 to +0.5] | 153065 / 154237 | no clear effect |
| fighter: share that died | 39.4% [38.6% to 40.2%] | 40.4% [39.8% to 41.0%] | +1.1 [-0.1 to +2.1] | 153065 / 154237 | no clear effect |
| fighter: share killed by a hazard | 3.0% [2.8% to 3.3%] | 4.0% [3.8% to 4.3%] | +1.0 [+0.6 to +1.4] | 153065 / 154237 | real increase |
| fighter: share killed in combat | 36.5% [35.6% to 37.2%] | 36.3% [35.7% to 37.0%] | +0.1 [-0.9 to +0.9] | 153065 / 154237 | no clear effect |
| fighter: share that passed at a shrine | 56.5% [55.7% to 57.3%] | 55.5% [54.9% to 56.2%] | -1.1 [-2.0 to +0.1] | 153065 / 154237 | no clear effect |
| fighter: share alive when the turning ended | 4.1% [4.0% to 4.1%] | 4.0% [4.0% to 4.1%] | -0.0 [-0.1 to +0.0] | 153065 / 154237 | no clear effect |
| explorer: median life h | 19.4 [19.3 to 19.7] | 19.3 [19.1 to 19.6] | -0.1 [-0.4 to +0.1] | 55420 / 55803 | no clear effect |
| explorer: share of lives between 6 and 25 h | 74.7% [73.3% to 76.0%] | 74.1% [73.6% to 76.2%] | -0.2 [-1.7 to +2.0] | 55420 / 55803 | no clear effect |
| explorer: share that died | 7.0% [6.2% to 7.5%] | 8.7% [8.0% to 9.5%] | +1.8 [+0.6 to +3.1] | 55420 / 55803 | real increase |
| explorer: share killed by a hazard | 0.6% [0.4% to 0.7%] | 2.3% [1.9% to 2.9%] | +1.8 [+1.3 to +2.3] | 55420 / 55803 | real increase |
| explorer: share killed in combat | 6.4% [5.8% to 7.0%] | 6.4% [5.8% to 7.1%] | +0.0 [-0.9 to +0.5] | 55420 / 55803 | no clear effect |
| explorer: share that passed at a shrine | 86.2% [85.8% to 86.9%] | 84.6% [83.7% to 85.2%] | -1.8 [-3.0 to -0.6] | 55420 / 55803 | real decrease |
| explorer: share alive when the turning ended | 6.8% [6.7% to 6.9%] | 6.7% [6.7% to 6.8%] | -0.0 [-0.1 to +0.0] | 55420 / 55803 | no clear effect |
| crafter: median life h | 20.8 [20.6 to 21.1] | 20.7 [20.4 to 21.0] | -0.1 [-0.2 to +0.0] | 33350 / 33562 | no clear effect |
| crafter: share of lives between 6 and 25 h | 70.5% [68.9% to 71.7%] | 70.5% [68.7% to 72.0%] | +0.1 [-1.3 to +1.0] | 33350 / 33562 | no clear effect |
| crafter: share that died | 2.5% [1.9% to 2.9%] | 3.3% [2.6% to 3.6%] | +0.7 [+0.2 to +1.0] | 33350 / 33562 | real increase |
| crafter: share killed by a hazard | 0.2% [0.1% to 0.3%] | 0.7% [0.6% to 1.0%] | +0.5 [+0.4 to +0.8] | 33350 / 33562 | real increase |
| crafter: share killed in combat | 2.3% [1.7% to 2.8%] | 2.5% [1.9% to 2.8%] | +0.1 [-0.3 to +0.5] | 33350 / 33562 | no clear effect |
| crafter: share that passed at a shrine | 86.2% [85.7% to 86.8%] | 85.6% [85.2% to 86.2%] | -0.7 [-0.9 to -0.1] | 33350 / 33562 | real decrease |
| crafter: share alive when the turning ended | 11.3% [11.2% to 11.4%] | 11.2% [11.1% to 11.3%] | -0.1 [-0.1 to -0.0] | 33350 / 33562 | real decrease |
| peaceful: median life h | 22.1 [21.8 to 22.5] | 22.1 [21.6 to 22.4] | -0.2 [-0.5 to +0.3] | 17816 / 18017 | no clear effect |
| peaceful: share of lives between 6 and 25 h | 60.4% [57.3% to 62.7%] | 60.8% [58.4% to 62.5%] | +0.9 [-1.9 to +3.0] | 17816 / 18017 | no clear effect |
| peaceful: share that died | 0.0% [0.0% to 0.0%] | 1.5% [0.9% to 2.1%] | +1.5 [+0.9 to +2.1] | 17816 / 18017 | real increase |
| peaceful: share killed by a hazard | 0.0% [0.0% to 0.0%] | 1.5% [0.9% to 2.1%] | +1.5 [+0.9 to +2.1] | 17816 / 18017 | real increase |
| peaceful: share killed in combat | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 17816 / 18017 | no clear effect |
| peaceful: share that passed at a shrine | 86.0% [85.8% to 86.2%] | 84.7% [84.0% to 85.4%] | -1.3 [-1.8 to -0.8] | 17816 / 18017 | real decrease |
| peaceful: share alive when the turning ended | 14.0% [13.8% to 14.2%] | 13.9% [13.7% to 14.1%] | -0.2 [-0.3 to +0.1] | 17816 / 18017 | no clear effect |
| casual: median life h | 19.1 [18.8 to 19.5] | 19.1 [18.7 to 19.4] | -0.1 [-0.3 to +0.2] | 17644 / 17733 | no clear effect |
| casual: share of lives between 6 and 25 h | 75.5% [73.6% to 78.0%] | 75.7% [73.8% to 77.4%] | +0.0 [-1.5 to +1.0] | 17644 / 17733 | no clear effect |
| casual: share that died | 0.3% [0.0% to 0.6%] | 1.2% [0.9% to 1.7%] | +0.9 [+0.4 to +1.4] | 17644 / 17733 | real increase |
| casual: share killed by a hazard | 0.0% [0.0% to 0.2%] | 1.0% [0.7% to 1.4%] | +0.9 [+0.7 to +1.4] | 17644 / 17733 | real increase |
| casual: share killed in combat | 0.3% [0.0% to 0.5%] | 0.3% [0.1% to 0.6%] | -0.0 [-0.1 to +0.1] | 17644 / 17733 | no clear effect |
| casual: share that passed at a shrine | 78.3% [78.0% to 78.9%] | 77.5% [77.1% to 78.1%] | -0.8 [-1.2 to -0.4] | 17644 / 17733 | real decrease |
| casual: share alive when the turning ended | 21.3% [20.9% to 21.7%] | 21.3% [20.7% to 21.5%] | -0.1 [-0.3 to +0.2] | 17644 / 17733 | no clear effect |
| fighter: reached Stage 2 | 78.2% [77.7% to 79.0%] | 78.3% [77.5% to 78.9%] | -0.0 [-1.0 to +0.9] | 153065 / 154237 | no clear effect |
| fighter: reached Stage 4 | 11.0% [10.5% to 11.4%] | 10.8% [10.4% to 11.6%] | -0.2 [-0.7 to +0.6] | 153065 / 154237 | no clear effect |
| fighter: median h to Stage 2 | 1.9 [1.9 to 2.0] | 1.9 [1.9 to 2.0] | +0.0 [-0.0 to +0.0] | 119758 / 120576 | no clear effect |
| explorer: reached Stage 2 | 94.8% [94.4% to 95.6%] | 94.8% [94.3% to 95.4%] | -0.1 [-0.8 to +0.5] | 55420 / 55803 | no clear effect |
| explorer: reached Stage 4 | 16.2% [14.4% to 17.3%] | 15.9% [15.2% to 16.9%] | -0.1 [-1.8 to +1.3] | 55420 / 55803 | no clear effect |
| explorer: median h to Stage 2 | 2.4 [2.3 to 2.4] | 2.3 [2.3 to 2.4] | +0.0 [-0.0 to +0.0] | 52598 / 52908 | no clear effect |
| explorer: Stage 2 time as a multiple of Fighter | 1.21 [1.18 to 1.22] | 1.21 [1.18 to 1.22] | +0.00 [-0.02 to +0.02] | 52598 / 52908 | no clear effect |
| explorer aiming for enlightened: median h to Stage 2 | 1.9 [1.9 to 2.1] | 2.0 [1.8 to 2.1] | +0.0 [-0.1 to +0.2] | 11834 / 11850 | no clear effect |
| explorer aiming for noble: median h to Stage 2 | 3.9 [3.7 to 4.1] | 3.9 [3.8 to 4.0] | +0.0 [-0.2 to +0.2] | 3871 / 3968 | no clear effect |
| crafter: reached Stage 2 | 87.7% [86.4% to 88.8%] | 87.6% [86.6% to 88.5%] | -0.2 [-0.6 to +0.4] | 33350 / 33562 | no clear effect |
| crafter: reached Stage 4 | 22.0% [20.1% to 24.9%] | 21.8% [20.3% to 23.9%] | -0.1 [-1.0 to +1.0] | 33350 / 33562 | no clear effect |
| crafter: median h to Stage 2 | 3.8 [3.6 to 3.9] | 3.8 [3.6 to 3.9] | -0.0 [-0.1 to +0.0] | 29233 / 29376 | no clear effect |
| crafter: Stage 2 time as a multiple of Fighter | 1.95 [1.87 to 2.02] | 1.93 [1.86 to 2.00] | -0.01 [-0.06 to +0.03] | 29233 / 29376 | no clear effect |
| crafter aiming for enlightened: median h to Stage 2 | 2.7 [2.4 to 2.9] | 2.7 [2.5 to 2.9] | +0.0 [-0.1 to +0.2] | 2804 / 2725 | no clear effect |
| crafter aiming for noble: median h to Stage 2 | 5.4 [4.7 to 5.7] | 5.3 [4.8 to 5.7] | -0.1 [-0.2 to +0.2] | 8006 / 8029 | no clear effect |
| peaceful: reached Stage 2 | 94.4% [93.7% to 95.5%] | 94.1% [93.2% to 95.1%] | -0.5 [-1.0 to +0.8] | 17816 / 18017 | no clear effect |
| peaceful: reached Stage 4 | 34.6% [32.1% to 35.6%] | 33.9% [32.1% to 36.4%] | -0.3 [-2.6 to +2.2] | 17816 / 18017 | no clear effect |
| peaceful: median h to Stage 2 | 3.4 [3.2 to 3.5] | 3.4 [3.2 to 3.5] | +0.0 [-0.2 to +0.1] | 16837 / 16966 | no clear effect |
| peaceful: Stage 2 time as a multiple of Fighter | 1.72 [1.67 to 1.80] | 1.73 [1.64 to 1.81] | +0.01 [-0.09 to +0.07] | 16837 / 16966 | no clear effect |
| peaceful aiming for enlightened: median h to Stage 2 | 2.6 [2.5 to 2.9] | 2.6 [2.4 to 2.9] | -0.0 [-0.2 to +0.2] | 3713 / 3709 | no clear effect |
| peaceful aiming for noble: median h to Stage 2 | 3.0 [2.7 to 3.4] | 3.1 [2.7 to 3.2] | -0.0 [-0.2 to +0.1] | 3589 / 3687 | no clear effect |
| casual: reached Stage 2 | 96.7% [95.8% to 97.2%] | 96.6% [95.8% to 97.5%] | -0.0 [-0.8 to +0.7] | 17644 / 17733 | no clear effect |
| casual: reached Stage 4 | 18.3% [16.3% to 19.9%] | 18.1% [15.9% to 19.6%] | -0.4 [-1.3 to +0.8] | 17644 / 17733 | no clear effect |
| casual: median h to Stage 2 | 2.9 [2.8 to 2.9] | 2.9 [2.8 to 2.9] | -0.0 [-0.1 to +0.0] | 17034 / 17111 | no clear effect |
| casual: Stage 2 time as a multiple of Fighter | 1.47 [1.44 to 1.51] | 1.47 [1.44 to 1.51] | -0.00 [-0.03 to +0.03] | 17034 / 17111 | no clear effect |
| casual aiming for enlightened: median h to Stage 2 | 2.5 [2.2 to 2.7] | 2.5 [2.2 to 2.8] | -0.0 [-0.1 to +0.1] | 2690 / 2694 | no clear effect |
| casual aiming for noble: median h to Stage 2 | 3.6 [3.1 to 4.1] | 3.6 [3.2 to 4.0] | +0.1 [-0.3 to +0.2] | 2646 / 2629 | no clear effect |
| all: share of lives ending in Stages 3 to 5 | 50.8% [50.1% to 51.5%] | 50.8% [50.3% to 51.5%] | -0.1 [-0.6 to +0.7] | 277295 / 279352 | no clear effect |
| all: reached Stage 2 | 84.9% [84.6% to 85.3%] | 84.9% [84.3% to 85.2%] | -0.0 [-0.7 to +0.4] | 277295 / 279352 | no clear effect |
| all: reached Stage 3 | 50.8% [50.1% to 51.5%] | 50.8% [50.4% to 51.5%] | -0.1 [-0.6 to +0.7] | 277295 / 279352 | no clear effect |
| all: reached Stage 4 | 15.3% [14.8% to 15.7%] | 15.1% [14.8% to 15.9%] | -0.2 [-0.6 to +0.3] | 277295 / 279352 | no clear effect |
| all: reached Stage 5 | 4.7% [4.5% to 5.0%] | 4.6% [4.4% to 4.9%] | -0.1 [-0.5 to +0.3] | 277295 / 279352 | no clear effect |
| all: median imprints per life | 3.0 [3.0 to 3.0] | 3.0 [3.0 to 3.0] | +0.0 [+0.0 to +0.0] | 277295 / 279352 | no clear effect |
| all: median skills per life | 7.0 [7.0 to 7.0] | 7.0 [7.0 to 7.0] | +0.0 [+0.0 to +0.0] | 277295 / 279352 | no clear effect |
| lives per seed | 13863.5 [13785.4 to 13962.6] | 13954.5 [13899.7 to 14066.4] | +114.5 [+25.9 to +164.3] | 277295 / 279352 | real increase |

## lethal-tier-4-1-in-4

Change: one hazard in four brings the character down, in danger tiers 4 and 5 only.

| Metric | shipped | lethal-tier-4-1-in-4 | Difference | Lives (shipped / lethal-tier-4-1-in-4) | Verdict |
|---|---|---|---|---|---|
| all: median life h | 17.6 [17.5 to 17.7] | 17.4 [17.3 to 17.5] | -0.3 [-0.4 to -0.1] | 277295 / 281261 | real decrease |
| all: share of lives between 6 and 25 h | 67.5% [67.1% to 68.3%] | 67.6% [67.0% to 68.2%] | -0.0 [-0.6 to +0.5] | 277295 / 281261 | no clear effect |
| all: share that died | 23.4% [22.9% to 24.1%] | 26.0% [25.6% to 26.4%] | +2.6 [+1.8 to +3.2] | 277295 / 281261 | real increase |
| all: share killed by a hazard | 1.8% [1.6% to 2.0%] | 4.6% [4.2% to 4.9%] | +2.8 [+2.3 to +3.1] | 277295 / 281261 | real increase |
| all: share killed in combat | 21.7% [21.1% to 22.1%] | 21.4% [21.1% to 21.8%] | -0.3 [-0.9 to +0.5] | 277295 / 281261 | no clear effect |
| all: share that passed at a shrine | 69.4% [68.8% to 69.8%] | 66.9% [66.5% to 67.2%] | -2.5 [-3.1 to -1.7] | 277295 / 281261 | real decrease |
| all: share alive when the turning ended | 7.2% [7.2% to 7.3%] | 7.1% [7.1% to 7.1%] | -0.1 [-0.1 to -0.1] | 277295 / 281261 | real decrease |
| fighter: median life h | 15.2 [15.0 to 15.4] | 15.0 [14.9 to 15.1] | -0.2 [-0.4 to -0.1] | 153065 / 154997 | real decrease |
| fighter: share of lives between 6 and 25 h | 64.3% [63.5% to 65.0%] | 64.2% [63.4% to 65.2%] | -0.1 [-1.0 to +1.0] | 153065 / 154997 | no clear effect |
| fighter: share that died | 39.4% [38.6% to 40.2%] | 41.3% [41.0% to 42.3%] | +2.1 [+0.8 to +3.2] | 153065 / 154997 | real increase |
| fighter: share killed by a hazard | 3.0% [2.8% to 3.3%] | 5.5% [5.0% to 6.0%] | +2.4 [+1.8 to +2.9] | 153065 / 154997 | real increase |
| fighter: share killed in combat | 36.5% [35.6% to 37.2%] | 36.0% [35.4% to 36.7%] | -0.5 [-1.4 to +0.8] | 153065 / 154997 | no clear effect |
| fighter: share that passed at a shrine | 56.5% [55.7% to 57.3%] | 54.7% [53.8% to 55.0%] | -2.1 [-3.1 to -0.8] | 153065 / 154997 | real decrease |
| fighter: share alive when the turning ended | 4.1% [4.0% to 4.1%] | 4.0% [4.0% to 4.0%] | -0.0 [-0.1 to -0.0] | 153065 / 154997 | real decrease |
| explorer: median life h | 19.4 [19.3 to 19.7] | 19.2 [19.0 to 19.3] | -0.3 [-0.5 to +0.0] | 55420 / 56418 | no clear effect |
| explorer: share of lives between 6 and 25 h | 74.7% [73.3% to 76.0%] | 74.5% [73.5% to 76.2%] | -0.0 [-1.7 to +1.4] | 55420 / 56418 | no clear effect |
| explorer: share that died | 7.0% [6.2% to 7.5%] | 11.0% [10.4% to 12.1%] | +4.2 [+2.9 to +5.6] | 55420 / 56418 | real increase |
| explorer: share killed by a hazard | 0.6% [0.4% to 0.7%] | 4.8% [4.3% to 5.5%] | +4.3 [+3.7 to +5.0] | 55420 / 56418 | real increase |
| explorer: share killed in combat | 6.4% [5.8% to 7.0%] | 6.2% [5.6% to 6.9%] | -0.1 [-1.0 to +0.6] | 55420 / 56418 | no clear effect |
| explorer: share that passed at a shrine | 86.2% [85.8% to 86.9%] | 82.3% [81.3% to 82.9%] | -4.0 [-5.4 to -2.9] | 55420 / 56418 | real decrease |
| explorer: share alive when the turning ended | 6.8% [6.7% to 6.9%] | 6.7% [6.6% to 6.7%] | -0.1 [-0.2 to -0.0] | 55420 / 56418 | real decrease |
| crafter: median life h | 20.8 [20.6 to 21.1] | 20.6 [20.4 to 20.8] | -0.2 [-0.3 to +0.0] | 33350 / 33725 | no clear effect |
| crafter: share of lives between 6 and 25 h | 70.5% [68.9% to 71.7%] | 70.3% [68.6% to 71.8%] | -0.3 [-1.4 to +0.9] | 33350 / 33725 | no clear effect |
| crafter: share that died | 2.5% [1.9% to 2.9%] | 4.1% [3.3% to 4.4%] | +1.4 [+0.9 to +2.2] | 33350 / 33725 | real increase |
| crafter: share killed by a hazard | 0.2% [0.1% to 0.3%] | 1.5% [1.2% to 2.1%] | +1.3 [+0.9 to +2.0] | 33350 / 33725 | real increase |
| crafter: share killed in combat | 2.3% [1.7% to 2.8%] | 2.5% [1.8% to 2.8%] | +0.1 [-0.4 to +0.5] | 33350 / 33725 | no clear effect |
| crafter: share that passed at a shrine | 86.2% [85.7% to 86.8%] | 84.7% [84.5% to 85.5%] | -1.3 [-2.1 to -0.8] | 33350 / 33725 | real decrease |
| crafter: share alive when the turning ended | 11.3% [11.2% to 11.4%] | 11.1% [11.0% to 11.2%] | -0.1 [-0.2 to -0.1] | 33350 / 33725 | real decrease |
| peaceful: median life h | 22.1 [21.8 to 22.5] | 21.8 [21.4 to 22.2] | -0.3 [-0.8 to +0.0] | 17816 / 18273 | no clear effect |
| peaceful: share of lives between 6 and 25 h | 60.4% [57.3% to 62.7%] | 61.2% [58.3% to 62.9%] | +0.8 [-1.7 to +3.2] | 17816 / 18273 | no clear effect |
| peaceful: share that died | 0.0% [0.0% to 0.0%] | 3.7% [2.8% to 5.0%] | +3.7 [+2.8 to +5.0] | 17816 / 18273 | real increase |
| peaceful: share killed by a hazard | 0.0% [0.0% to 0.0%] | 3.7% [2.8% to 5.0%] | +3.7 [+2.8 to +5.0] | 17816 / 18273 | real increase |
| peaceful: share killed in combat | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 17816 / 18273 | no clear effect |
| peaceful: share that passed at a shrine | 86.0% [85.8% to 86.2%] | 82.6% [81.4% to 83.8%] | -3.3 [-4.4 to -2.5] | 17816 / 18273 | real decrease |
| peaceful: share alive when the turning ended | 14.0% [13.8% to 14.2%] | 13.7% [13.4% to 13.9%] | -0.3 [-0.6 to -0.1] | 17816 / 18273 | real decrease |
| casual: median life h | 19.1 [18.8 to 19.5] | 18.9 [18.6 to 19.3] | -0.2 [-0.4 to +0.0] | 17644 / 17848 | no clear effect |
| casual: share of lives between 6 and 25 h | 75.5% [73.6% to 78.0%] | 75.8% [73.9% to 77.1%] | +0.2 [-1.6 to +1.2] | 17644 / 17848 | no clear effect |
| casual: share that died | 0.3% [0.0% to 0.6%] | 2.7% [2.3% to 3.4%] | +2.4 [+2.0 to +2.9] | 17644 / 17848 | real increase |
| casual: share killed by a hazard | 0.0% [0.0% to 0.2%] | 2.5% [1.9% to 2.9%] | +2.4 [+1.9 to +2.9] | 17644 / 17848 | real increase |
| casual: share killed in combat | 0.3% [0.0% to 0.5%] | 0.3% [0.1% to 0.6%] | -0.0 [-0.1 to +0.1] | 17644 / 17848 | no clear effect |
| casual: share that passed at a shrine | 78.3% [78.0% to 78.9%] | 76.3% [75.5% to 76.7%] | -2.1 [-2.7 to -1.4] | 17644 / 17848 | real decrease |
| casual: share alive when the turning ended | 21.3% [20.9% to 21.7%] | 21.1% [20.6% to 21.4%] | -0.2 [-0.5 to -0.0] | 17644 / 17848 | real decrease |
| fighter: reached Stage 2 | 78.2% [77.7% to 79.0%] | 78.2% [77.5% to 78.7%] | -0.0 [-0.7 to +0.9] | 153065 / 154997 | no clear effect |
| fighter: reached Stage 4 | 11.0% [10.5% to 11.4%] | 10.9% [10.3% to 11.3%] | -0.1 [-0.5 to +0.5] | 153065 / 154997 | no clear effect |
| fighter: median h to Stage 2 | 1.9 [1.9 to 2.0] | 1.9 [1.9 to 2.0] | -0.0 [-0.0 to +0.0] | 119758 / 121169 | no clear effect |
| explorer: reached Stage 2 | 94.8% [94.4% to 95.6%] | 94.7% [94.3% to 95.3%] | -0.0 [-0.9 to +0.5] | 55420 / 56418 | no clear effect |
| explorer: reached Stage 4 | 16.2% [14.4% to 17.3%] | 15.8% [15.2% to 17.0%] | -0.4 [-1.5 to +1.5] | 55420 / 56418 | no clear effect |
| explorer: median h to Stage 2 | 2.4 [2.3 to 2.4] | 2.3 [2.3 to 2.4] | +0.0 [-0.1 to +0.0] | 52598 / 53493 | no clear effect |
| explorer: Stage 2 time as a multiple of Fighter | 1.21 [1.18 to 1.22] | 1.21 [1.19 to 1.24] | +0.00 [-0.03 to +0.02] | 52598 / 53493 | no clear effect |
| explorer aiming for enlightened: median h to Stage 2 | 1.9 [1.9 to 2.1] | 2.0 [1.8 to 2.1] | +0.0 [-0.1 to +0.1] | 11834 / 12063 | no clear effect |
| explorer aiming for noble: median h to Stage 2 | 3.9 [3.7 to 4.1] | 3.9 [3.8 to 4.0] | +0.0 [-0.2 to +0.1] | 3871 / 3971 | no clear effect |
| crafter: reached Stage 2 | 87.7% [86.4% to 88.8%] | 87.6% [86.4% to 88.3%] | -0.2 [-0.9 to +0.5] | 33350 / 33725 | no clear effect |
| crafter: reached Stage 4 | 22.0% [20.1% to 24.9%] | 21.5% [20.0% to 23.5%] | -0.2 [-1.4 to +0.4] | 33350 / 33725 | no clear effect |
| crafter: median h to Stage 2 | 3.8 [3.6 to 3.9] | 3.8 [3.6 to 3.9] | -0.0 [-0.1 to +0.1] | 29233 / 29467 | no clear effect |
| crafter: Stage 2 time as a multiple of Fighter | 1.95 [1.87 to 2.02] | 1.94 [1.83 to 1.99] | -0.00 [-0.06 to +0.05] | 29233 / 29467 | no clear effect |
| crafter aiming for enlightened: median h to Stage 2 | 2.7 [2.4 to 2.9] | 2.7 [2.5 to 2.9] | +0.0 [-0.2 to +0.2] | 2804 / 2735 | no clear effect |
| crafter aiming for noble: median h to Stage 2 | 5.4 [4.7 to 5.7] | 5.4 [4.8 to 5.6] | -0.0 [-0.2 to +0.2] | 8006 / 8077 | no clear effect |
| peaceful: reached Stage 2 | 94.4% [93.7% to 95.5%] | 93.7% [92.5% to 94.7%] | -0.9 [-1.9 to +0.1] | 17816 / 18273 | no clear effect |
| peaceful: reached Stage 4 | 34.6% [32.1% to 35.6%] | 33.3% [30.8% to 36.0%] | -1.2 [-2.6 to +2.1] | 17816 / 18273 | no clear effect |
| peaceful: median h to Stage 2 | 3.4 [3.2 to 3.5] | 3.3 [3.2 to 3.5] | -0.0 [-0.1 to +0.1] | 16837 / 17098 | no clear effect |
| peaceful: Stage 2 time as a multiple of Fighter | 1.72 [1.67 to 1.80] | 1.71 [1.66 to 1.81] | -0.01 [-0.07 to +0.04] | 16837 / 17098 | no clear effect |
| peaceful aiming for enlightened: median h to Stage 2 | 2.6 [2.5 to 2.9] | 2.6 [2.3 to 2.9] | -0.0 [-0.2 to +0.1] | 3713 / 3726 | no clear effect |
| peaceful aiming for noble: median h to Stage 2 | 3.0 [2.7 to 3.4] | 3.0 [2.7 to 3.3] | +0.0 [-0.2 to +0.1] | 3589 / 3693 | no clear effect |
| casual: reached Stage 2 | 96.7% [95.8% to 97.2%] | 96.4% [95.5% to 97.4%] | -0.0 [-0.9 to +0.6] | 17644 / 17848 | no clear effect |
| casual: reached Stage 4 | 18.3% [16.3% to 19.9%] | 17.9% [16.4% to 20.0%] | -0.1 [-1.1 to +0.4] | 17644 / 17848 | no clear effect |
| casual: median h to Stage 2 | 2.9 [2.8 to 2.9] | 2.9 [2.8 to 2.9] | -0.0 [-0.1 to +0.0] | 17034 / 17221 | no clear effect |
| casual: Stage 2 time as a multiple of Fighter | 1.47 [1.44 to 1.51] | 1.47 [1.44 to 1.51] | -0.00 [-0.03 to +0.02] | 17034 / 17221 | no clear effect |
| casual aiming for enlightened: median h to Stage 2 | 2.5 [2.2 to 2.7] | 2.4 [2.2 to 2.8] | -0.0 [-0.1 to +0.1] | 2690 / 2706 | no clear effect |
| casual aiming for noble: median h to Stage 2 | 3.6 [3.1 to 4.1] | 3.7 [3.2 to 4.1] | +0.1 [-0.3 to +0.3] | 2646 / 2641 | no clear effect |
| all: share of lives ending in Stages 3 to 5 | 50.8% [50.1% to 51.5%] | 50.7% [50.4% to 51.4%] | -0.1 [-1.0 to +0.5] | 277295 / 281261 | no clear effect |
| all: reached Stage 2 | 84.9% [84.6% to 85.3%] | 84.8% [84.4% to 85.1%] | -0.1 [-0.6 to +0.4] | 277295 / 281261 | no clear effect |
| all: reached Stage 3 | 50.8% [50.1% to 51.5%] | 50.7% [50.4% to 51.4%] | -0.1 [-1.0 to +0.5] | 277295 / 281261 | no clear effect |
| all: reached Stage 4 | 15.3% [14.8% to 15.7%] | 15.0% [14.7% to 15.9%] | -0.2 [-0.6 to +0.2] | 277295 / 281261 | no clear effect |
| all: reached Stage 5 | 4.7% [4.5% to 5.0%] | 4.6% [4.4% to 4.8%] | -0.2 [-0.4 to +0.1] | 277295 / 281261 | no clear effect |
| all: median imprints per life | 3.0 [3.0 to 3.0] | 3.0 [3.0 to 3.0] | +0.0 [+0.0 to +0.0] | 277295 / 281261 | no clear effect |
| all: median skills per life | 7.0 [7.0 to 7.0] | 7.0 [7.0 to 7.0] | +0.0 [+0.0 to +0.0] | 277295 / 281261 | no clear effect |
| lives per seed | 13863.5 [13785.4 to 13962.6] | 14055.5 [13995.9 to 14155.6] | +191.0 [+128.2 to +290.1] | 277295 / 281261 | real increase |

## lingering-20-min

Change: a hazard that catches a character unprepared hurts again every 20 minutes until they reach a town or Sanctuary; no resting before that.

| Metric | shipped | lingering-20-min | Difference | Lives (shipped / lingering-20-min) | Verdict |
|---|---|---|---|---|---|
| all: median life h | 17.6 [17.5 to 17.7] | 17.5 [17.4 to 17.6] | -0.2 [-0.3 to -0.0] | 277295 / 279711 | real decrease |
| all: share of lives between 6 and 25 h | 67.5% [67.1% to 68.3%] | 67.7% [67.1% to 68.2%] | +0.1 [-0.7 to +0.8] | 277295 / 279711 | no clear effect |
| all: share that died | 23.4% [22.9% to 24.1%] | 25.2% [24.8% to 25.7%] | +1.8 [+0.8 to +2.3] | 277295 / 279711 | real increase |
| all: share killed by a hazard | 1.8% [1.6% to 2.0%] | 3.8% [3.6% to 4.1%] | +2.0 [+1.8 to +2.3] | 277295 / 279711 | real increase |
| all: share killed in combat | 21.7% [21.1% to 22.1%] | 21.4% [20.9% to 21.8%] | -0.2 [-1.1 to +0.2] | 277295 / 279711 | no clear effect |
| all: share that passed at a shrine | 69.4% [68.8% to 69.8%] | 67.6% [67.2% to 68.0%] | -1.7 [-2.2 to -0.8] | 277295 / 279711 | real decrease |
| all: share alive when the turning ended | 7.2% [7.2% to 7.3%] | 7.1% [7.1% to 7.2%] | -0.1 [-0.1 to -0.0] | 277295 / 279711 | real decrease |
| fighter: median life h | 15.2 [15.0 to 15.4] | 15.0 [14.9 to 15.1] | -0.2 [-0.4 to +0.0] | 153065 / 155053 | no clear effect |
| fighter: share of lives between 6 and 25 h | 64.3% [63.5% to 65.0%] | 64.5% [64.0% to 65.3%] | +0.1 [-0.5 to +1.4] | 153065 / 155053 | no clear effect |
| fighter: share that died | 39.4% [38.6% to 40.2%] | 41.5% [40.7% to 42.3%] | +2.2 [+0.8 to +3.0] | 153065 / 155053 | real increase |
| fighter: share killed by a hazard | 3.0% [2.8% to 3.3%] | 5.7% [5.4% to 6.2%] | +2.6 [+2.3 to +3.2] | 153065 / 155053 | real increase |
| fighter: share killed in combat | 36.5% [35.6% to 37.2%] | 35.8% [34.9% to 36.7%] | -0.4 [-2.0 to +0.2] | 153065 / 155053 | no clear effect |
| fighter: share that passed at a shrine | 56.5% [55.7% to 57.3%] | 54.5% [53.8% to 55.2%] | -2.1 [-2.9 to -0.8] | 153065 / 155053 | real decrease |
| fighter: share alive when the turning ended | 4.1% [4.0% to 4.1%] | 4.0% [4.0% to 4.1%] | -0.0 [-0.1 to -0.0] | 153065 / 155053 | real decrease |
| explorer: median life h | 19.4 [19.3 to 19.7] | 19.4 [19.2 to 19.7] | -0.1 [-0.3 to +0.2] | 55420 / 55578 | no clear effect |
| explorer: share of lives between 6 and 25 h | 74.7% [73.3% to 76.0%] | 74.5% [73.3% to 76.0%] | -0.4 [-1.6 to +1.7] | 55420 / 55578 | no clear effect |
| explorer: share that died | 7.0% [6.2% to 7.5%] | 8.6% [7.8% to 9.4%] | +1.5 [+0.7 to +2.2] | 55420 / 55578 | real increase |
| explorer: share killed by a hazard | 0.6% [0.4% to 0.7%] | 2.4% [1.9% to 2.8%] | +1.8 [+1.4 to +2.3] | 55420 / 55578 | real increase |
| explorer: share killed in combat | 6.4% [5.8% to 7.0%] | 6.3% [5.5% to 7.0%] | -0.3 [-1.1 to +0.4] | 55420 / 55578 | no clear effect |
| explorer: share that passed at a shrine | 86.2% [85.8% to 86.9%] | 84.6% [83.9% to 85.4%] | -1.6 [-2.2 to -0.8] | 55420 / 55578 | real decrease |
| explorer: share alive when the turning ended | 6.8% [6.7% to 6.9%] | 6.8% [6.7% to 6.8%] | -0.0 [-0.1 to +0.1] | 55420 / 55578 | no clear effect |
| crafter: median life h | 20.8 [20.6 to 21.1] | 20.8 [20.5 to 21.0] | -0.1 [-0.4 to +0.2] | 33350 / 33455 | no clear effect |
| crafter: share of lives between 6 and 25 h | 70.5% [68.9% to 71.7%] | 70.0% [68.9% to 71.7%] | -0.4 [-1.5 to +1.1] | 33350 / 33455 | no clear effect |
| crafter: share that died | 2.5% [1.9% to 2.9%] | 3.2% [2.2% to 4.0%] | +0.6 [+0.0 to +1.3] | 33350 / 33455 | real increase |
| crafter: share killed by a hazard | 0.2% [0.1% to 0.3%] | 0.6% [0.4% to 1.1%] | +0.4 [+0.2 to +1.0] | 33350 / 33455 | real increase |
| crafter: share killed in combat | 2.3% [1.7% to 2.8%] | 2.5% [1.6% to 3.1%] | +0.2 [-0.6 to +0.7] | 33350 / 33455 | no clear effect |
| crafter: share that passed at a shrine | 86.2% [85.7% to 86.8%] | 85.6% [84.9% to 86.5%] | -0.6 [-1.3 to -0.0] | 33350 / 33455 | real decrease |
| crafter: share alive when the turning ended | 11.3% [11.2% to 11.4%] | 11.2% [11.1% to 11.4%] | -0.0 [-0.2 to +0.1] | 33350 / 33455 | no clear effect |
| peaceful: median life h | 22.1 [21.8 to 22.5] | 22.1 [21.9 to 22.7] | +0.0 [-0.3 to +0.3] | 17816 / 17886 | no clear effect |
| peaceful: share of lives between 6 and 25 h | 60.4% [57.3% to 62.7%] | 60.4% [57.5% to 62.3%] | -0.0 [-2.1 to +1.9] | 17816 / 17886 | no clear effect |
| peaceful: share that died | 0.0% [0.0% to 0.0%] | 1.0% [0.4% to 1.2%] | +1.0 [+0.4 to +1.2] | 17816 / 17886 | real increase |
| peaceful: share killed by a hazard | 0.0% [0.0% to 0.0%] | 1.0% [0.4% to 1.2%] | +1.0 [+0.4 to +1.2] | 17816 / 17886 | real increase |
| peaceful: share killed in combat | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 17816 / 17886 | no clear effect |
| peaceful: share that passed at a shrine | 86.0% [85.8% to 86.2%] | 85.0% [84.7% to 85.6%] | -0.9 [-1.2 to -0.4] | 17816 / 17886 | real decrease |
| peaceful: share alive when the turning ended | 14.0% [13.8% to 14.2%] | 14.0% [13.7% to 14.2%] | -0.1 [-0.3 to +0.1] | 17816 / 17886 | no clear effect |
| casual: median life h | 19.1 [18.8 to 19.5] | 19.1 [18.6 to 19.4] | -0.1 [-0.3 to +0.2] | 17644 / 17739 | no clear effect |
| casual: share of lives between 6 and 25 h | 75.5% [73.6% to 78.0%] | 76.0% [73.3% to 77.7%] | -0.0 [-1.7 to +1.3] | 17644 / 17739 | no clear effect |
| casual: share that died | 0.3% [0.0% to 0.6%] | 1.0% [0.5% to 1.3%] | +0.6 [+0.2 to +0.9] | 17644 / 17739 | real increase |
| casual: share killed by a hazard | 0.0% [0.0% to 0.2%] | 0.7% [0.2% to 1.0%] | +0.6 [+0.2 to +0.9] | 17644 / 17739 | real increase |
| casual: share killed in combat | 0.3% [0.0% to 0.5%] | 0.2% [0.0% to 0.6%] | -0.0 [-0.2 to +0.1] | 17644 / 17739 | no clear effect |
| casual: share that passed at a shrine | 78.3% [78.0% to 78.9%] | 77.8% [77.3% to 78.5%] | -0.4 [-0.9 to -0.0] | 17644 / 17739 | real decrease |
| casual: share alive when the turning ended | 21.3% [20.9% to 21.7%] | 21.3% [20.9% to 21.5%] | -0.1 [-0.4 to +0.1] | 17644 / 17739 | no clear effect |
| fighter: reached Stage 2 | 78.2% [77.7% to 79.0%] | 78.4% [77.7% to 79.0%] | +0.1 [-0.7 to +0.9] | 153065 / 155053 | no clear effect |
| fighter: reached Stage 4 | 11.0% [10.5% to 11.4%] | 11.0% [10.5% to 11.8%] | -0.0 [-0.5 to +0.7] | 153065 / 155053 | no clear effect |
| fighter: median h to Stage 2 | 1.9 [1.9 to 2.0] | 1.9 [1.9 to 2.0] | +0.0 [-0.0 to +0.0] | 119758 / 121562 | no clear effect |
| explorer: reached Stage 2 | 94.8% [94.4% to 95.6%] | 94.9% [94.2% to 95.6%] | +0.1 [-0.8 to +0.8] | 55420 / 55578 | no clear effect |
| explorer: reached Stage 4 | 16.2% [14.4% to 17.3%] | 16.3% [15.4% to 17.4%] | +0.4 [-1.7 to +1.8] | 55420 / 55578 | no clear effect |
| explorer: median h to Stage 2 | 2.4 [2.3 to 2.4] | 2.4 [2.3 to 2.4] | +0.0 [-0.0 to +0.0] | 52598 / 52746 | no clear effect |
| explorer: Stage 2 time as a multiple of Fighter | 1.21 [1.18 to 1.22] | 1.21 [1.19 to 1.23] | +0.01 [-0.01 to +0.02] | 52598 / 52746 | no clear effect |
| explorer aiming for enlightened: median h to Stage 2 | 1.9 [1.9 to 2.1] | 2.0 [1.9 to 2.1] | +0.1 [-0.0 to +0.2] | 11834 / 11940 | no clear effect |
| explorer aiming for noble: median h to Stage 2 | 3.9 [3.7 to 4.1] | 3.9 [3.8 to 4.1] | +0.0 [-0.2 to +0.2] | 3871 / 3781 | no clear effect |
| crafter: reached Stage 2 | 87.7% [86.4% to 88.8%] | 87.6% [86.1% to 88.8%] | -0.0 [-1.5 to +1.2] | 33350 / 33455 | no clear effect |
| crafter: reached Stage 4 | 22.0% [20.1% to 24.9%] | 22.2% [20.5% to 23.4%] | -0.1 [-1.5 to +0.9] | 33350 / 33455 | no clear effect |
| crafter: median h to Stage 2 | 3.8 [3.6 to 3.9] | 3.8 [3.7 to 3.9] | +0.0 [-0.1 to +0.1] | 29233 / 29276 | no clear effect |
| crafter: Stage 2 time as a multiple of Fighter | 1.95 [1.87 to 2.02] | 1.95 [1.90 to 2.00] | +0.01 [-0.07 to +0.07] | 29233 / 29276 | no clear effect |
| crafter aiming for enlightened: median h to Stage 2 | 2.7 [2.4 to 2.9] | 2.7 [2.4 to 2.9] | +0.0 [-0.1 to +0.2] | 2804 / 2810 | no clear effect |
| crafter aiming for noble: median h to Stage 2 | 5.4 [4.7 to 5.7] | 5.4 [4.9 to 5.6] | -0.1 [-0.3 to +0.4] | 8006 / 8001 | no clear effect |
| peaceful: reached Stage 2 | 94.4% [93.7% to 95.5%] | 93.9% [92.6% to 95.3%] | -1.2 [-1.6 to +1.1] | 17816 / 17886 | no clear effect |
| peaceful: reached Stage 4 | 34.6% [32.1% to 35.6%] | 34.5% [32.4% to 36.5%] | +0.1 [-2.6 to +2.3] | 17816 / 17886 | no clear effect |
| peaceful: median h to Stage 2 | 3.4 [3.2 to 3.5] | 3.4 [3.2 to 3.5] | -0.0 [-0.1 to +0.1] | 16837 / 16796 | no clear effect |
| peaceful: Stage 2 time as a multiple of Fighter | 1.72 [1.67 to 1.80] | 1.73 [1.62 to 1.82] | -0.01 [-0.06 to +0.07] | 16837 / 16796 | no clear effect |
| peaceful aiming for enlightened: median h to Stage 2 | 2.6 [2.5 to 2.9] | 2.7 [2.4 to 3.0] | -0.0 [-0.2 to +0.3] | 3713 / 3674 | no clear effect |
| peaceful aiming for noble: median h to Stage 2 | 3.0 [2.7 to 3.4] | 3.0 [2.8 to 3.3] | +0.0 [-0.3 to +0.2] | 3589 / 3698 | no clear effect |
| casual: reached Stage 2 | 96.7% [95.8% to 97.2%] | 96.5% [95.5% to 97.2%] | -0.1 [-1.1 to +0.6] | 17644 / 17739 | no clear effect |
| casual: reached Stage 4 | 18.3% [16.3% to 19.9%] | 18.0% [15.8% to 19.3%] | -0.6 [-1.5 to +1.6] | 17644 / 17739 | no clear effect |
| casual: median h to Stage 2 | 2.9 [2.8 to 2.9] | 2.9 [2.8 to 2.9] | +0.0 [-0.1 to +0.1] | 17034 / 17103 | no clear effect |
| casual: Stage 2 time as a multiple of Fighter | 1.47 [1.44 to 1.51] | 1.47 [1.44 to 1.51] | +0.01 [-0.04 to +0.03] | 17034 / 17103 | no clear effect |
| casual aiming for enlightened: median h to Stage 2 | 2.5 [2.2 to 2.7] | 2.6 [2.3 to 2.7] | +0.1 [-0.1 to +0.2] | 2690 / 2712 | no clear effect |
| casual aiming for noble: median h to Stage 2 | 3.6 [3.1 to 4.1] | 3.7 [3.3 to 4.0] | +0.0 [-0.3 to +0.4] | 2646 / 2620 | no clear effect |
| all: share of lives ending in Stages 3 to 5 | 50.8% [50.1% to 51.5%] | 50.7% [50.0% to 51.3%] | -0.1 [-1.2 to +0.9] | 277295 / 279711 | no clear effect |
| all: reached Stage 2 | 84.9% [84.6% to 85.3%] | 84.9% [84.6% to 85.2%] | -0.0 [-0.5 to +0.5] | 277295 / 279711 | no clear effect |
| all: reached Stage 3 | 50.8% [50.1% to 51.5%] | 50.7% [50.1% to 51.4%] | -0.1 [-1.2 to +0.9] | 277295 / 279711 | no clear effect |
| all: reached Stage 4 | 15.3% [14.8% to 15.7%] | 15.2% [14.7% to 16.0%] | +0.1 [-0.6 to +0.6] | 277295 / 279711 | no clear effect |
| all: reached Stage 5 | 4.7% [4.5% to 5.0%] | 4.7% [4.3% to 5.0%] | -0.1 [-0.5 to +0.3] | 277295 / 279711 | no clear effect |
| all: median imprints per life | 3.0 [3.0 to 3.0] | 3.0 [3.0 to 3.0] | +0.0 [+0.0 to +0.0] | 277295 / 279711 | no clear effect |
| all: median skills per life | 7.0 [7.0 to 7.0] | 7.0 [7.0 to 7.0] | +0.0 [+0.0 to +0.0] | 277295 / 279711 | no clear effect |
| lives per seed | 13863.5 [13785.4 to 13962.6] | 13989.5 [13907.1 to 14079.5] | +139.0 [+36.4 to +216.1] | 277295 / 279711 | real increase |

## lingering-10-min

Change: a hazard that catches a character unprepared hurts again every 10 minutes until they reach a town or Sanctuary; no resting before that.

| Metric | shipped | lingering-10-min | Difference | Lives (shipped / lingering-10-min) | Verdict |
|---|---|---|---|---|---|
| all: median life h | 17.6 [17.5 to 17.7] | 16.9 [16.8 to 17.0] | -0.7 [-0.8 to -0.5] | 277295 / 288397 | real decrease |
| all: share of lives between 6 and 25 h | 67.5% [67.1% to 68.3%] | 67.7% [67.3% to 68.1%] | +0.2 [-0.8 to +1.0] | 277295 / 288397 | no clear effect |
| all: share that died | 23.4% [22.9% to 24.1%] | 30.3% [29.5% to 30.7%] | +6.5 [+6.3 to +7.5] | 277295 / 288397 | real increase |
| all: share killed by a hazard | 1.8% [1.6% to 2.0%] | 9.2% [8.8% to 9.6%] | +7.4 [+7.2 to +7.6] | 277295 / 288397 | real increase |
| all: share killed in combat | 21.7% [21.1% to 22.1%] | 21.1% [20.6% to 21.7%] | -0.7 [-1.2 to +0.1] | 277295 / 288397 | no clear effect |
| all: share that passed at a shrine | 69.4% [68.8% to 69.8%] | 62.8% [62.4% to 63.6%] | -6.2 [-7.1 to -6.1] | 277295 / 288397 | real decrease |
| all: share alive when the turning ended | 7.2% [7.2% to 7.3%] | 6.9% [6.9% to 7.0%] | -0.3 [-0.3 to -0.2] | 277295 / 288397 | real decrease |
| fighter: median life h | 15.2 [15.0 to 15.4] | 14.5 [14.4 to 14.7] | -0.7 [-0.9 to -0.5] | 153065 / 159603 | real decrease |
| fighter: share of lives between 6 and 25 h | 64.3% [63.5% to 65.0%] | 64.6% [64.0% to 65.1%] | +0.4 [-0.8 to +1.3] | 153065 / 159603 | no clear effect |
| fighter: share that died | 39.4% [38.6% to 40.2%] | 45.7% [44.5% to 46.2%] | +6.0 [+5.3 to +7.4] | 153065 / 159603 | real increase |
| fighter: share killed by a hazard | 3.0% [2.8% to 3.3%] | 10.4% [9.9% to 10.6%] | +7.4 [+6.9 to +7.6] | 153065 / 159603 | real increase |
| fighter: share killed in combat | 36.5% [35.6% to 37.2%] | 35.3% [34.7% to 36.0%] | -1.2 [-2.0 to +0.0] | 153065 / 159603 | no clear effect |
| fighter: share that passed at a shrine | 56.5% [55.7% to 57.3%] | 50.4% [49.9% to 51.6%] | -5.8 [-7.2 to -5.2] | 153065 / 159603 | real decrease |
| fighter: share alive when the turning ended | 4.1% [4.0% to 4.1%] | 3.9% [3.9% to 3.9%] | -0.2 [-0.2 to -0.1] | 153065 / 159603 | real decrease |
| explorer: median life h | 19.4 [19.3 to 19.7] | 18.8 [18.5 to 19.0] | -0.6 [-0.8 to -0.5] | 55420 / 57786 | real decrease |
| explorer: share of lives between 6 and 25 h | 74.7% [73.3% to 76.0%] | 74.4% [73.6% to 75.3%] | -0.1 [-2.1 to +1.7] | 55420 / 57786 | no clear effect |
| explorer: share that died | 7.0% [6.2% to 7.5%] | 16.6% [15.8% to 18.1%] | +9.6 [+8.8 to +10.5] | 55420 / 57786 | real increase |
| explorer: share killed by a hazard | 0.6% [0.4% to 0.7%] | 10.6% [9.9% to 11.4%] | +10.0 [+9.2 to +10.9] | 55420 / 57786 | real increase |
| explorer: share killed in combat | 6.4% [5.8% to 7.0%] | 6.1% [5.3% to 6.8%] | -0.4 [-1.0 to +0.3] | 55420 / 57786 | no clear effect |
| explorer: share that passed at a shrine | 86.2% [85.8% to 86.9%] | 76.9% [75.4% to 77.6%] | -9.4 [-10.2 to -8.6] | 55420 / 57786 | real decrease |
| explorer: share alive when the turning ended | 6.8% [6.7% to 6.9%] | 6.5% [6.4% to 6.6%] | -0.3 [-0.3 to -0.2] | 55420 / 57786 | real decrease |
| crafter: median life h | 20.8 [20.6 to 21.1] | 20.5 [20.2 to 20.7] | -0.3 [-0.5 to -0.1] | 33350 / 34035 | real decrease |
| crafter: share of lives between 6 and 25 h | 70.5% [68.9% to 71.7%] | 70.1% [68.5% to 71.4%] | -0.6 [-2.0 to +1.2] | 33350 / 34035 | no clear effect |
| crafter: share that died | 2.5% [1.9% to 2.9%] | 6.0% [5.4% to 6.8%] | +3.4 [+2.8 to +4.4] | 33350 / 34035 | real increase |
| crafter: share killed by a hazard | 0.2% [0.1% to 0.3%] | 3.8% [3.0% to 4.4%] | +3.4 [+2.8 to +4.2] | 33350 / 34035 | real increase |
| crafter: share killed in combat | 2.3% [1.7% to 2.8%] | 2.5% [1.9% to 2.8%] | +0.1 [-0.4 to +0.5] | 33350 / 34035 | no clear effect |
| crafter: share that passed at a shrine | 86.2% [85.7% to 86.8%] | 82.9% [82.1% to 83.6%] | -3.2 [-4.2 to -2.7] | 33350 / 34035 | real decrease |
| crafter: share alive when the turning ended | 11.3% [11.2% to 11.4%] | 11.0% [10.9% to 11.2%] | -0.2 [-0.3 to -0.2] | 33350 / 34035 | real decrease |
| peaceful: median life h | 22.1 [21.8 to 22.5] | 21.2 [20.8 to 22.0] | -0.9 [-1.3 to -0.3] | 17816 / 18840 | real decrease |
| peaceful: share of lives between 6 and 25 h | 60.4% [57.3% to 62.7%] | 61.7% [57.6% to 63.5%] | +0.8 [-0.7 to +3.2] | 17816 / 18840 | no clear effect |
| peaceful: share that died | 0.0% [0.0% to 0.0%] | 9.7% [8.3% to 11.2%] | +9.7 [+8.3 to +11.2] | 17816 / 18840 | real increase |
| peaceful: share killed by a hazard | 0.0% [0.0% to 0.0%] | 9.7% [8.3% to 11.2%] | +9.7 [+8.3 to +11.2] | 17816 / 18840 | real increase |
| peaceful: share killed in combat | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 17816 / 18840 | no clear effect |
| peaceful: share that passed at a shrine | 86.0% [85.8% to 86.2%] | 77.0% [75.8% to 78.3%] | -9.0 [-10.4 to -7.6] | 17816 / 18840 | real decrease |
| peaceful: share alive when the turning ended | 14.0% [13.8% to 14.2%] | 13.3% [13.0% to 13.5%] | -0.8 [-1.0 to -0.5] | 17816 / 18840 | real decrease |
| casual: median life h | 19.1 [18.8 to 19.5] | 18.7 [18.4 to 19.1] | -0.4 [-0.9 to +0.1] | 17644 / 18133 | no clear effect |
| casual: share of lives between 6 and 25 h | 75.5% [73.6% to 78.0%] | 76.1% [72.5% to 77.4%] | +0.0 [-1.7 to +1.9] | 17644 / 18133 | no clear effect |
| casual: share that died | 0.3% [0.0% to 0.6%] | 5.6% [5.0% to 6.5%] | +5.3 [+4.4 to +6.2] | 17644 / 18133 | real increase |
| casual: share killed by a hazard | 0.0% [0.0% to 0.2%] | 5.3% [4.5% to 6.2%] | +5.3 [+4.5 to +6.2] | 17644 / 18133 | real increase |
| casual: share killed in combat | 0.3% [0.0% to 0.5%] | 0.3% [0.0% to 0.5%] | +0.1 [-0.2 to +0.2] | 17644 / 18133 | no clear effect |
| casual: share that passed at a shrine | 78.3% [78.0% to 78.9%] | 73.6% [72.6% to 74.2%] | -4.7 [-5.8 to -4.0] | 17644 / 18133 | real decrease |
| casual: share alive when the turning ended | 21.3% [20.9% to 21.7%] | 20.7% [20.4% to 21.2%] | -0.6 [-1.0 to -0.2] | 17644 / 18133 | real decrease |
| fighter: reached Stage 2 | 78.2% [77.7% to 79.0%] | 78.3% [77.7% to 78.8%] | +0.2 [-1.0 to +0.7] | 153065 / 159603 | no clear effect |
| fighter: reached Stage 4 | 11.0% [10.5% to 11.4%] | 10.9% [10.2% to 11.3%] | -0.2 [-1.2 to +0.6] | 153065 / 159603 | no clear effect |
| fighter: median h to Stage 2 | 1.9 [1.9 to 2.0] | 2.0 [1.9 to 2.0] | +0.0 [-0.0 to +0.0] | 119758 / 124985 | no clear effect |
| explorer: reached Stage 2 | 94.8% [94.4% to 95.6%] | 94.7% [94.2% to 95.7%] | -0.1 [-0.8 to +0.6] | 55420 / 57786 | no clear effect |
| explorer: reached Stage 4 | 16.2% [14.4% to 17.3%] | 15.8% [14.2% to 17.0%] | -0.3 [-2.2 to +1.2] | 55420 / 57786 | no clear effect |
| explorer: median h to Stage 2 | 2.4 [2.3 to 2.4] | 2.3 [2.3 to 2.4] | +0.0 [-0.0 to +0.1] | 52598 / 54776 | no clear effect |
| explorer: Stage 2 time as a multiple of Fighter | 1.21 [1.18 to 1.22] | 1.20 [1.19 to 1.23] | +0.00 [-0.02 to +0.03] | 52598 / 54776 | no clear effect |
| explorer aiming for enlightened: median h to Stage 2 | 1.9 [1.9 to 2.1] | 2.0 [1.9 to 2.1] | +0.0 [-0.1 to +0.1] | 11834 / 12153 | no clear effect |
| explorer aiming for noble: median h to Stage 2 | 3.9 [3.7 to 4.1] | 3.9 [3.8 to 4.1] | +0.0 [-0.1 to +0.1] | 3871 / 4007 | no clear effect |
| crafter: reached Stage 2 | 87.7% [86.4% to 88.8%] | 87.0% [85.9% to 88.5%] | -0.5 [-1.8 to +0.3] | 33350 / 34035 | no clear effect |
| crafter: reached Stage 4 | 22.0% [20.1% to 24.9%] | 21.3% [20.4% to 23.3%] | -0.6 [-2.0 to +1.0] | 33350 / 34035 | no clear effect |
| crafter: median h to Stage 2 | 3.8 [3.6 to 3.9] | 3.8 [3.7 to 3.8] | -0.0 [-0.1 to +0.1] | 29233 / 29610 | no clear effect |
| crafter: Stage 2 time as a multiple of Fighter | 1.95 [1.87 to 2.02] | 1.94 [1.88 to 1.98] | -0.01 [-0.05 to +0.05] | 29233 / 29610 | no clear effect |
| crafter aiming for enlightened: median h to Stage 2 | 2.7 [2.4 to 2.9] | 2.7 [2.5 to 3.0] | +0.0 [-0.2 to +0.2] | 2804 / 2771 | no clear effect |
| crafter aiming for noble: median h to Stage 2 | 5.4 [4.7 to 5.7] | 5.2 [4.8 to 5.7] | -0.1 [-0.5 to +0.3] | 8006 / 8048 | no clear effect |
| peaceful: reached Stage 2 | 94.4% [93.7% to 95.5%] | 92.5% [91.1% to 93.4%] | -2.0 [-3.3 to -1.2] | 17816 / 18840 | real decrease |
| peaceful: reached Stage 4 | 34.6% [32.1% to 35.6%] | 31.7% [30.2% to 34.7%] | -2.7 [-4.4 to +0.8] | 17816 / 18840 | no clear effect |
| peaceful: median h to Stage 2 | 3.4 [3.2 to 3.5] | 3.3 [3.2 to 3.6] | -0.0 [-0.2 to +0.2] | 16837 / 17407 | no clear effect |
| peaceful: Stage 2 time as a multiple of Fighter | 1.72 [1.67 to 1.80] | 1.70 [1.63 to 1.86] | -0.01 [-0.08 to +0.08] | 16837 / 17407 | no clear effect |
| peaceful aiming for enlightened: median h to Stage 2 | 2.6 [2.5 to 2.9] | 2.7 [2.4 to 3.0] | -0.0 [-0.2 to +0.2] | 3713 / 3843 | no clear effect |
| peaceful aiming for noble: median h to Stage 2 | 3.0 [2.7 to 3.4] | 3.0 [2.8 to 3.3] | +0.0 [-0.3 to +0.3] | 3589 / 3812 | no clear effect |
| casual: reached Stage 2 | 96.7% [95.8% to 97.2%] | 96.3% [95.4% to 97.2%] | -0.2 [-1.0 to +0.4] | 17644 / 18133 | no clear effect |
| casual: reached Stage 4 | 18.3% [16.3% to 19.9%] | 17.6% [16.3% to 20.0%] | -0.6 [-1.8 to +1.1] | 17644 / 18133 | no clear effect |
| casual: median h to Stage 2 | 2.9 [2.8 to 2.9] | 2.9 [2.8 to 2.9] | -0.0 [-0.1 to +0.0] | 17034 / 17456 | no clear effect |
| casual: Stage 2 time as a multiple of Fighter | 1.47 [1.44 to 1.51] | 1.47 [1.45 to 1.50] | -0.00 [-0.05 to +0.03] | 17034 / 17456 | no clear effect |
| casual aiming for enlightened: median h to Stage 2 | 2.5 [2.2 to 2.7] | 2.6 [2.2 to 2.8] | +0.1 [-0.1 to +0.2] | 2690 / 2745 | no clear effect |
| casual aiming for noble: median h to Stage 2 | 3.6 [3.1 to 4.1] | 3.6 [3.3 to 4.0] | +0.0 [-0.3 to +0.4] | 2646 / 2677 | no clear effect |
| all: share of lives ending in Stages 3 to 5 | 50.8% [50.1% to 51.5%] | 50.1% [49.4% to 50.6%] | -0.9 [-1.7 to -0.1] | 277295 / 288397 | real decrease |
| all: reached Stage 2 | 84.9% [84.6% to 85.3%] | 84.8% [84.3% to 85.0%] | -0.1 [-0.8 to +0.3] | 277295 / 288397 | no clear effect |
| all: reached Stage 3 | 50.8% [50.1% to 51.5%] | 50.1% [49.4% to 50.6%] | -0.9 [-1.7 to -0.1] | 277295 / 288397 | real decrease |
| all: reached Stage 4 | 15.3% [14.8% to 15.7%] | 14.9% [14.5% to 15.2%] | -0.5 [-1.0 to +0.2] | 277295 / 288397 | no clear effect |
| all: reached Stage 5 | 4.7% [4.5% to 5.0%] | 4.4% [4.1% to 4.7%] | -0.3 [-0.7 to -0.1] | 277295 / 288397 | real decrease |
| all: median imprints per life | 3.0 [3.0 to 3.0] | 3.0 [3.0 to 3.0] | +0.0 [+0.0 to +0.0] | 277295 / 288397 | no clear effect |
| all: median skills per life | 7.0 [7.0 to 7.0] | 7.0 [7.0 to 7.0] | +0.0 [+0.0 to +0.0] | 277295 / 288397 | no clear effect |
| lives per seed | 13863.5 [13785.4 to 13962.6] | 14420.0 [14343.3 to 14491.0] | +563.0 [+461.9 to +644.5] | 277295 / 288397 | real increase |
