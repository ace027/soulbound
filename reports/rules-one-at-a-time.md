# The three run 8 rules, one at a time

Each table compares one variant with "shipped" (the rules as shipped) on the same 20 seeds (1 to 20). Values are medians across seeds with the 90% range (5th to 95th percentile). An effect is called real only when the 90% range of the seed-by-seed difference does not cross zero. Differences in shares are in percentage points. The configs are the variants in `tools/rule_tests.py`.

## no-risk-appetite

Change: bots never pick a fight or work above their level and never miss a retreat.

| Metric | shipped | no-risk-appetite | Difference | Lives (shipped / no-risk-appetite) | Verdict |
|---|---|---|---|---|---|
| all: median life h | 88.9 [77.2 to 91.7] | 226.3 [226.1 to 226.3] | +137.3 [+134.5 to +149.1] | 42328 / 23330 | real increase |
| all: share of lives between 6 and 25 h | 14.0% [12.6% to 15.0%] | 2.0% [1.5% to 2.5%] | -12.2 [-13.0 to -10.6] | 42328 / 23330 | real decrease |
| all: share that died | 53.0% [50.5% to 54.6%] | 14.1% [12.9% to 16.1%] | -37.8 [-40.7 to -36.2] | 42328 / 23330 | real decrease |
| all: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 42328 / 23330 | no clear effect |
| all: share alive when the turning ended | 47.0% [45.4% to 49.5%] | 85.9% [83.9% to 87.1%] | +37.8 [+36.2 to +40.7] | 42328 / 23330 | real increase |
| fighter: median life h | 30.5 [27.8 to 34.8] | 226.0 [225.8 to 226.1] | +195.4 [+191.4 to +198.1] | 28043 / 9510 | real increase |
| fighter: share of lives between 6 and 25 h | 21.1% [18.9% to 22.1%] | 4.7% [3.6% to 6.3%] | -15.9 [-17.6 to -14.0] | 28043 / 9510 | real decrease |
| fighter: share that died | 77.9% [76.3% to 79.1%] | 34.2% [31.6% to 37.7%] | -43.2 [-46.5 to -40.6] | 28043 / 9510 | real decrease |
| fighter: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 28043 / 9510 | no clear effect |
| fighter: share alive when the turning ended | 22.1% [20.9% to 23.7%] | 65.8% [62.3% to 68.4%] | +43.2 [+40.6 to +46.5] | 28043 / 9510 | real increase |
| explorer: median life h | 227.1 [227.1 to 227.2] | 227.2 [227.2 to 227.3] | +0.1 [-0.0 to +0.2] | 4100 / 3797 | no clear effect |
| explorer: share of lives between 6 and 25 h | 1.9% [0.5% to 2.5%] | 0.0% [0.0% to 0.6%] | -1.9 [-2.5 to -0.5] | 4100 / 3797 | real decrease |
| explorer: share that died | 8.3% [4.5% to 13.4%] | 1.1% [0.0% to 1.6%] | -6.9 [-11.7 to -4.0] | 4100 / 3797 | real decrease |
| explorer: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 4100 / 3797 | no clear effect |
| explorer: share alive when the turning ended | 91.7% [86.6% to 95.5%] | 98.9% [98.4% to 100.0%] | +6.9 [+4.0 to +11.7] | 4100 / 3797 | real increase |
| crafter: median life h | 227.3 [227.3 to 227.4] | 227.4 [227.4 to 227.4] | +0.1 [-0.0 to +0.2] | 3917 / 3763 | no clear effect |
| crafter: share of lives between 6 and 25 h | 0.5% [0.0% to 1.6%] | 0.0% [0.0% to 0.0%] | -0.5 [-1.6 to +0.0] | 3917 / 3763 | no clear effect |
| crafter: share that died | 3.6% [1.5% to 7.0%] | 0.0% [0.0% to 0.5%] | -3.6 [-7.0 to -1.1] | 3917 / 3763 | real decrease |
| crafter: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 3917 / 3763 | no clear effect |
| crafter: share alive when the turning ended | 96.4% [93.0% to 98.5%] | 100.0% [99.5% to 100.0%] | +3.6 [+1.1 to +7.0] | 3917 / 3763 | real increase |
| peaceful: median life h | 226.2 [92.7 to 226.3] | 226.1 [92.5 to 226.4] | -0.0 [-0.2 to +0.2] | 2500 / 2500 | no clear effect |
| peaceful: share of lives between 6 and 25 h | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 2500 / 2500 | no clear effect |
| peaceful: share that died | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 2500 / 2500 | no clear effect |
| peaceful: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 2500 / 2500 | no clear effect |
| peaceful: share alive when the turning ended | 100.0% [100.0% to 100.0%] | 100.0% [100.0% to 100.0%] | +0.0 [+0.0 to +0.0] | 2500 / 2500 | no clear effect |
| casual: median life h | 92.5 [92.5 to 92.6] | 92.5 [92.5 to 92.6] | +0.0 [-0.0 to +0.1] | 3768 / 3760 | no clear effect |
| casual: share of lives between 6 and 25 h | 0.0% [0.0% to 0.6%] | 0.0% [0.0% to 0.0%] | +0.0 [-0.6 to +0.0] | 3768 / 3760 | no clear effect |
| casual: share that died | 0.0% [0.0% to 1.1%] | 0.0% [0.0% to 0.0%] | +0.0 [-1.1 to +0.0] | 3768 / 3760 | no clear effect |
| casual: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 3768 / 3760 | no clear effect |
| casual: share alive when the turning ended | 100.0% [98.9% to 100.0%] | 100.0% [100.0% to 100.0%] | +0.0 [+0.0 to +1.1] | 3768 / 3760 | no clear effect |
| fighter: reached Stage 2 | 82.0% [80.2% to 83.6%] | 98.2% [97.7% to 99.1%] | +16.4 [+14.3 to +18.1] | 28043 / 9510 | real increase |
| fighter: median h to Stage 2 | 2.1 [2.0 to 2.2] | 2.4 [2.4 to 2.5] | +0.3 [+0.3 to +0.4] | 22953 / 9345 | real increase |
| explorer: reached Stage 2 | 99.5% [99.0% to 100.0%] | 100.0% [100.0% to 100.0%] | +0.5 [+0.0 to +1.0] | 4100 / 3797 | no clear effect |
| explorer: median h to Stage 2 | 2.5 [2.4 to 2.7] | 2.7 [2.5 to 2.8] | +0.2 [-0.0 to +0.4] | 4080 / 3797 | no clear effect |
| explorer: Stage 2 time as a multiple of Fighter | 1.18 [1.13 to 1.26] | 1.10 [1.03 to 1.14] | -0.08 [-0.17 to -0.02] | 4080 / 3797 | real decrease |
| explorer aiming for enlightened: median h to Stage 2 | 2.0 [1.8 to 2.4] | 2.2 [1.8 to 2.5] | +0.2 [-0.3 to +0.6] | 2343 / 2262 | no clear effect |
| explorer aiming for noble: median h to Stage 2 | 4.2 [3.9 to 4.4] | 4.4 [4.1 to 4.5] | +0.2 [-0.0 to +0.5] | 776 / 756 | no clear effect |
| crafter: reached Stage 2 | 100.0% [99.0% to 100.0%] | 100.0% [100.0% to 100.0%] | +0.0 [+0.0 to +1.0] | 3917 / 3763 | no clear effect |
| crafter: median h to Stage 2 | 3.3 [3.0 to 3.6] | 3.5 [3.2 to 3.8] | +0.2 [-0.1 to +0.5] | 3906 / 3763 | no clear effect |
| crafter: Stage 2 time as a multiple of Fighter | 1.58 [1.44 to 1.70] | 1.45 [1.32 to 1.59] | -0.13 [-0.31 to +0.04] | 3906 / 3763 | no clear effect |
| crafter aiming for enlightened: median h to Stage 2 | 2.6 [2.3 to 3.2] | 2.8 [2.4 to 3.5] | +0.3 [-0.6 to +0.8] | 806 / 797 | no clear effect |
| crafter aiming for noble: median h to Stage 2 | 3.9 [3.4 to 4.5] | 4.1 [3.5 to 4.7] | +0.0 [-0.8 to +1.1] | 2438 / 2397 | no clear effect |
| peaceful: reached Stage 2 | 100.0% [100.0% to 100.0%] | 100.0% [100.0% to 100.0%] | +0.0 [+0.0 to +0.0] | 2500 / 2500 | no clear effect |
| peaceful: median h to Stage 2 | 5.5 [5.0 to 6.2] | 5.6 [5.1 to 6.7] | +0.1 [-0.6 to +0.9] | 2500 / 2500 | no clear effect |
| peaceful: Stage 2 time as a multiple of Fighter | 2.61 [2.34 to 2.98] | 2.31 [2.12 to 2.71] | -0.29 [-0.60 to +0.06] | 2500 / 2500 | no clear effect |
| peaceful aiming for enlightened: median h to Stage 2 | 2.7 [2.3 to 3.2] | 3.0 [2.4 to 3.3] | +0.2 [-0.4 to +0.7] | 1244 / 1244 | no clear effect |
| peaceful aiming for noble: median h to Stage 2 | 10.1 [9.7 to 10.2] | 10.4 [10.0 to 10.7] | +0.3 [+0.1 to +0.5] | 1256 / 1256 | real increase |
| casual: reached Stage 2 | 100.0% [100.0% to 100.0%] | 100.0% [100.0% to 100.0%] | +0.0 [+0.0 to +0.0] | 3768 / 3760 | no clear effect |
| casual: median h to Stage 2 | 2.7 [2.4 to 2.8] | 2.7 [2.5 to 2.9] | +0.1 [-0.3 to +0.3] | 3768 / 3760 | no clear effect |
| casual: Stage 2 time as a multiple of Fighter | 1.26 [1.15 to 1.36] | 1.11 [1.01 to 1.19] | -0.14 [-0.29 to -0.02] | 3768 / 3760 | real decrease |
| casual aiming for enlightened: median h to Stage 2 | 2.6 [2.1 to 3.1] | 2.7 [2.4 to 3.1] | +0.1 [-0.5 to +0.7] | 1257 / 1255 | no clear effect |
| casual aiming for noble: median h to Stage 2 | 2.9 [2.5 to 3.7] | 3.1 [2.6 to 3.5] | +0.1 [-0.6 to +0.7] | 1253 / 1253 | no clear effect |
| all: share of lives ending in Stages 3 to 5 | 56.5% [55.9% to 58.2%] | 64.1% [63.1% to 65.6%] | +7.5 [+6.4 to +9.3] | 42328 / 23330 | real increase |
| all: reached Stage 3 | 57.1% [56.3% to 58.8%] | 64.1% [63.1% to 65.6%] | +6.9 [+5.9 to +8.7] | 42328 / 23330 | real increase |
| all: reached Stage 4 | 36.3% [34.6% to 38.9%] | 53.5% [51.9% to 54.7%] | +17.3 [+13.9 to +19.5] | 42328 / 23330 | real increase |
| all: reached Stage 5 | 16.3% [15.1% to 17.9%] | 21.7% [20.6% to 23.0%] | +5.7 [+3.4 to +6.8] | 42328 / 23330 | real increase |
| all: median imprints per life | 4.0 [4.0 to 4.0] | 5.0 [5.0 to 5.0] | +1.0 [+1.0 to +1.0] | 42328 / 23330 | real increase |
| all: median skills per life | 11.0 [11.0 to 11.0] | 12.0 [12.0 to 12.0] | +1.0 [+1.0 to +1.0] | 42328 / 23330 | real increase |
| lives per seed | 2126.5 [2018.7 to 2204.8] | 1163.5 [1147.5 to 1191.5] | -945.0 [-1039.5 to -864.2] | 42328 / 23330 | real decrease |

## no-peaceful-tier

Change: peaceful work counts at the region's tier, with no extra risk for harder regions.

| Metric | shipped | no-peaceful-tier | Difference | Lives (shipped / no-peaceful-tier) | Verdict |
|---|---|---|---|---|---|
| all: median life h | 88.9 [77.2 to 91.7] | 91.5 [85.1 to 91.9] | +1.0 [-5.0 to +14.7] | 42328 / 41702 | no clear effect |
| all: share of lives between 6 and 25 h | 14.0% [12.6% to 15.0%] | 14.2% [12.3% to 15.0%] | +0.3 [-2.4 to +2.3] | 42328 / 41702 | no clear effect |
| all: share that died | 53.0% [50.5% to 54.6%] | 52.3% [49.7% to 53.4%] | -0.9 [-4.6 to +2.0] | 42328 / 41702 | no clear effect |
| all: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 42328 / 41702 | no clear effect |
| all: share alive when the turning ended | 47.0% [45.4% to 49.5%] | 47.7% [46.6% to 50.3%] | +0.9 [-2.0 to +4.6] | 42328 / 41702 | no clear effect |
| fighter: median life h | 30.5 [27.8 to 34.8] | 31.0 [30.0 to 34.8] | +1.3 [-2.4 to +4.2] | 28043 / 27391 | no clear effect |
| fighter: share of lives between 6 and 25 h | 21.1% [18.9% to 22.1%] | 21.1% [18.5% to 22.2%] | +0.0 [-3.6 to +3.3] | 28043 / 27391 | no clear effect |
| fighter: share that died | 77.9% [76.3% to 79.1%] | 77.4% [75.5% to 78.4%] | -0.6 [-3.2 to +1.5] | 28043 / 27391 | no clear effect |
| fighter: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 28043 / 27391 | no clear effect |
| fighter: share alive when the turning ended | 22.1% [20.9% to 23.7%] | 22.6% [21.6% to 24.5%] | +0.6 [-1.5 to +3.2] | 28043 / 27391 | no clear effect |
| explorer: median life h | 227.1 [227.1 to 227.2] | 227.2 [227.1 to 227.2] | +0.0 [-0.0 to +0.1] | 4100 / 4113 | no clear effect |
| explorer: share of lives between 6 and 25 h | 1.9% [0.5% to 2.5%] | 1.7% [0.5% to 3.8%] | -0.3 [-1.9 to +2.4] | 4100 / 4113 | no clear effect |
| explorer: share that died | 8.3% [4.5% to 13.4%] | 8.1% [6.0% to 11.3%] | +0.2 [-4.8 to +6.4] | 4100 / 4113 | no clear effect |
| explorer: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 4100 / 4113 | no clear effect |
| explorer: share alive when the turning ended | 91.7% [86.6% to 95.5%] | 91.9% [88.7% to 94.0%] | -0.2 [-6.4 to +4.8] | 4100 / 4113 | no clear effect |
| crafter: median life h | 227.3 [227.3 to 227.4] | 227.3 [227.3 to 227.4] | -0.0 [-0.1 to +0.1] | 3917 / 3929 | no clear effect |
| crafter: share of lives between 6 and 25 h | 0.5% [0.0% to 1.6%] | 1.0% [0.0% to 1.5%] | -0.0 [-1.0 to +1.0] | 3917 / 3929 | no clear effect |
| crafter: share that died | 3.6% [1.5% to 7.0%] | 4.1% [2.6% to 6.5%] | +0.5 [-2.4 to +3.1] | 3917 / 3929 | no clear effect |
| crafter: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 3917 / 3929 | no clear effect |
| crafter: share alive when the turning ended | 96.4% [93.0% to 98.5%] | 95.9% [93.5% to 97.4%] | -0.5 [-3.1 to +2.4] | 3917 / 3929 | no clear effect |
| peaceful: median life h | 226.2 [92.7 to 226.3] | 226.2 [92.6 to 226.3] | +0.0 [-0.2 to +0.2] | 2500 / 2500 | no clear effect |
| peaceful: share of lives between 6 and 25 h | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 2500 / 2500 | no clear effect |
| peaceful: share that died | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 2500 / 2500 | no clear effect |
| peaceful: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 2500 / 2500 | no clear effect |
| peaceful: share alive when the turning ended | 100.0% [100.0% to 100.0%] | 100.0% [100.0% to 100.0%] | +0.0 [+0.0 to +0.0] | 2500 / 2500 | no clear effect |
| casual: median life h | 92.5 [92.5 to 92.6] | 92.5 [92.5 to 92.6] | -0.0 [-0.1 to +0.1] | 3768 / 3769 | no clear effect |
| casual: share of lives between 6 and 25 h | 0.0% [0.0% to 0.6%] | 0.0% [0.0% to 0.6%] | +0.0 [-0.6 to +0.6] | 3768 / 3769 | no clear effect |
| casual: share that died | 0.0% [0.0% to 1.1%] | 0.0% [0.0% to 1.1%] | +0.0 [-0.6 to +1.1] | 3768 / 3769 | no clear effect |
| casual: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 3768 / 3769 | no clear effect |
| casual: share alive when the turning ended | 100.0% [98.9% to 100.0%] | 100.0% [98.9% to 100.0%] | +0.0 [-1.1 to +0.6] | 3768 / 3769 | no clear effect |
| fighter: reached Stage 2 | 82.0% [80.2% to 83.6%] | 81.4% [79.4% to 82.7%] | -0.5 [-2.9 to +1.4] | 28043 / 27391 | no clear effect |
| fighter: median h to Stage 2 | 2.1 [2.0 to 2.2] | 2.2 [2.1 to 2.2] | +0.1 [+0.0 to +0.1] | 22953 / 22270 | real increase |
| explorer: reached Stage 2 | 99.5% [99.0% to 100.0%] | 99.5% [98.5% to 100.0%] | -0.0 [-1.0 to +1.0] | 4100 / 4113 | no clear effect |
| explorer: median h to Stage 2 | 2.5 [2.4 to 2.7] | 2.5 [2.4 to 2.7] | +0.0 [-0.0 to +0.2] | 4080 / 4088 | no clear effect |
| explorer: Stage 2 time as a multiple of Fighter | 1.18 [1.13 to 1.26] | 1.17 [1.14 to 1.24] | -0.02 [-0.08 to +0.06] | 4080 / 4088 | no clear effect |
| explorer aiming for enlightened: median h to Stage 2 | 2.0 [1.8 to 2.4] | 2.1 [1.9 to 2.4] | +0.1 [-0.1 to +0.3] | 2343 / 2347 | no clear effect |
| explorer aiming for noble: median h to Stage 2 | 4.2 [3.9 to 4.4] | 4.2 [3.9 to 4.5] | +0.1 [-0.3 to +0.3] | 776 / 775 | no clear effect |
| crafter: reached Stage 2 | 100.0% [99.0% to 100.0%] | 100.0% [99.0% to 100.0%] | +0.0 [-0.5 to +0.5] | 3917 / 3929 | no clear effect |
| crafter: median h to Stage 2 | 3.3 [3.0 to 3.6] | 3.6 [3.3 to 3.8] | +0.3 [-0.2 to +0.7] | 3906 / 3921 | no clear effect |
| crafter: Stage 2 time as a multiple of Fighter | 1.58 [1.44 to 1.70] | 1.65 [1.52 to 1.79] | +0.07 [-0.12 to +0.25] | 3906 / 3921 | no clear effect |
| crafter aiming for enlightened: median h to Stage 2 | 2.6 [2.3 to 3.2] | 2.8 [2.5 to 3.3] | +0.3 [-0.5 to +0.7] | 806 / 805 | no clear effect |
| crafter aiming for noble: median h to Stage 2 | 3.9 [3.4 to 4.5] | 4.1 [3.6 to 4.5] | +0.2 [-0.6 to +0.6] | 2438 / 2433 | no clear effect |
| peaceful: reached Stage 2 | 100.0% [100.0% to 100.0%] | 100.0% [100.0% to 100.0%] | +0.0 [+0.0 to +0.0] | 2500 / 2500 | no clear effect |
| peaceful: median h to Stage 2 | 5.5 [5.0 to 6.2] | 5.4 [5.0 to 6.5] | -0.1 [-0.6 to +1.5] | 2500 / 2500 | no clear effect |
| peaceful: Stage 2 time as a multiple of Fighter | 2.61 [2.34 to 2.98] | 2.51 [2.28 to 2.96] | -0.12 [-0.33 to +0.56] | 2500 / 2500 | no clear effect |
| peaceful aiming for enlightened: median h to Stage 2 | 2.7 [2.3 to 3.2] | 2.9 [2.6 to 3.2] | +0.2 [-0.2 to +0.6] | 1244 / 1244 | no clear effect |
| peaceful aiming for noble: median h to Stage 2 | 10.1 [9.7 to 10.2] | 10.2 [9.9 to 10.5] | +0.2 [-0.3 to +0.6] | 1256 / 1256 | no clear effect |
| casual: reached Stage 2 | 100.0% [100.0% to 100.0%] | 100.0% [100.0% to 100.0%] | +0.0 [+0.0 to +0.0] | 3768 / 3769 | no clear effect |
| casual: median h to Stage 2 | 2.7 [2.4 to 2.8] | 2.8 [2.6 to 2.9] | +0.1 [-0.0 to +0.3] | 3768 / 3769 | no clear effect |
| casual: Stage 2 time as a multiple of Fighter | 1.26 [1.15 to 1.36] | 1.27 [1.19 to 1.38] | +0.01 [-0.04 to +0.10] | 3768 / 3769 | no clear effect |
| casual aiming for enlightened: median h to Stage 2 | 2.6 [2.1 to 3.1] | 2.7 [2.4 to 3.1] | +0.1 [-0.2 to +0.5] | 1257 / 1258 | no clear effect |
| casual aiming for noble: median h to Stage 2 | 2.9 [2.5 to 3.7] | 3.4 [2.5 to 3.7] | +0.3 [-0.2 to +0.9] | 1253 / 1254 | no clear effect |
| all: share of lives ending in Stages 3 to 5 | 56.5% [55.9% to 58.2%] | 56.8% [55.0% to 58.9%] | +0.1 [-2.2 to +1.3] | 42328 / 41702 | no clear effect |
| all: reached Stage 3 | 57.1% [56.3% to 58.8%] | 57.3% [55.5% to 59.3%] | -0.0 [-2.2 to +1.5] | 42328 / 41702 | no clear effect |
| all: reached Stage 4 | 36.3% [34.6% to 38.9%] | 36.8% [34.6% to 38.9%] | +0.4 [-1.9 to +2.7] | 42328 / 41702 | no clear effect |
| all: reached Stage 5 | 16.3% [15.1% to 17.9%] | 16.8% [15.3% to 18.0%] | +0.3 [-1.3 to +2.0] | 42328 / 41702 | no clear effect |
| all: median imprints per life | 4.0 [4.0 to 4.0] | 4.0 [4.0 to 4.0] | +0.0 [+0.0 to +0.0] | 42328 / 41702 | no clear effect |
| all: median skills per life | 11.0 [11.0 to 11.0] | 11.0 [11.0 to 11.0] | +0.0 [+0.0 to +0.0] | 42328 / 41702 | no clear effect |
| lives per seed | 2126.5 [2018.7 to 2204.8] | 2097.0 [1986.5 to 2148.2] | -38.0 [-198.5 to +85.0] | 42328 / 41702 | no clear effect |

## no-top-three

Change: a branch needs the single top affinity, as before run 8.

| Metric | shipped | no-top-three | Difference | Lives (shipped / no-top-three) | Verdict |
|---|---|---|---|---|---|
| all: median life h | 88.9 [77.2 to 91.7] | 91.6 [85.6 to 91.9] | +1.9 [-0.2 to +13.7] | 42328 / 41268 | no clear effect |
| all: share of lives between 6 and 25 h | 14.0% [12.6% to 15.0%] | 13.9% [12.8% to 14.9%] | -0.1 [-1.2 to +0.8] | 42328 / 41268 | no clear effect |
| all: share that died | 53.0% [50.5% to 54.6%] | 51.7% [48.9% to 53.3%] | -1.1 [-3.3 to +0.6] | 42328 / 41268 | no clear effect |
| all: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 42328 / 41268 | no clear effect |
| all: share alive when the turning ended | 47.0% [45.4% to 49.5%] | 48.3% [46.7% to 51.1%] | +1.1 [-0.6 to +3.3] | 42328 / 41268 | no clear effect |
| fighter: median life h | 30.5 [27.8 to 34.8] | 30.7 [28.2 to 33.1] | +0.4 [-2.3 to +3.0] | 28043 / 27149 | no clear effect |
| fighter: share of lives between 6 and 25 h | 21.1% [18.9% to 22.1%] | 20.9% [19.5% to 21.9%] | +0.1 [-1.5 to +1.4] | 28043 / 27149 | no clear effect |
| fighter: share that died | 77.9% [76.3% to 79.1%] | 77.1% [75.3% to 78.3%] | -0.6 [-2.2 to +0.5] | 28043 / 27149 | no clear effect |
| fighter: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 28043 / 27149 | no clear effect |
| fighter: share alive when the turning ended | 22.1% [20.9% to 23.7%] | 22.9% [21.7% to 24.7%] | +0.6 [-0.5 to +2.2] | 28043 / 27149 | no clear effect |
| explorer: median life h | 227.1 [227.1 to 227.2] | 227.3 [227.2 to 227.3] | +0.1 [+0.1 to +0.2] | 4100 / 3948 | real increase |
| explorer: share of lives between 6 and 25 h | 1.9% [0.5% to 2.5%] | 0.8% [0.5% to 2.0%] | -1.0 [-1.9 to +0.5] | 4100 / 3948 | no clear effect |
| explorer: share that died | 8.3% [4.5% to 13.4%] | 4.3% [2.1% to 8.4%] | -3.5 [-6.7 to -0.9] | 4100 / 3948 | real decrease |
| explorer: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 4100 / 3948 | no clear effect |
| explorer: share alive when the turning ended | 91.7% [86.6% to 95.5%] | 95.7% [91.6% to 97.9%] | +3.5 [+0.9 to +6.7] | 4100 / 3948 | real increase |
| crafter: median life h | 227.3 [227.3 to 227.4] | 227.3 [227.2 to 227.4] | -0.0 [-0.1 to +0.0] | 3917 / 3901 | no clear effect |
| crafter: share of lives between 6 and 25 h | 0.5% [0.0% to 1.6%] | 0.5% [0.0% to 2.1%] | +0.0 [-0.5 to +0.5] | 3917 / 3901 | no clear effect |
| crafter: share that died | 3.6% [1.5% to 7.0%] | 3.3% [1.0% to 6.1%] | -0.5 [-1.0 to +0.5] | 3917 / 3901 | no clear effect |
| crafter: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 3917 / 3901 | no clear effect |
| crafter: share alive when the turning ended | 96.4% [93.0% to 98.5%] | 96.7% [93.9% to 99.0%] | +0.5 [-0.5 to +1.0] | 3917 / 3901 | no clear effect |
| peaceful: median life h | 226.2 [92.7 to 226.3] | 226.2 [92.7 to 226.3] | +0.0 [+0.0 to +0.0] | 2500 / 2500 | no clear effect |
| peaceful: share of lives between 6 and 25 h | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 2500 / 2500 | no clear effect |
| peaceful: share that died | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 2500 / 2500 | no clear effect |
| peaceful: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 2500 / 2500 | no clear effect |
| peaceful: share alive when the turning ended | 100.0% [100.0% to 100.0%] | 100.0% [100.0% to 100.0%] | +0.0 [+0.0 to +0.0] | 2500 / 2500 | no clear effect |
| casual: median life h | 92.5 [92.5 to 92.6] | 92.5 [92.5 to 92.6] | +0.0 [-0.0 to +0.1] | 3768 / 3770 | no clear effect |
| casual: share of lives between 6 and 25 h | 0.0% [0.0% to 0.6%] | 0.0% [0.0% to 0.6%] | +0.0 [+0.0 to +0.5] | 3768 / 3770 | no clear effect |
| casual: share that died | 0.0% [0.0% to 1.1%] | 0.0% [0.0% to 1.1%] | +0.0 [-0.0 to +0.5] | 3768 / 3770 | no clear effect |
| casual: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 3768 / 3770 | no clear effect |
| casual: share alive when the turning ended | 100.0% [98.9% to 100.0%] | 100.0% [98.9% to 100.0%] | +0.0 [-0.5 to +0.0] | 3768 / 3770 | no clear effect |
| fighter: reached Stage 2 | 82.0% [80.2% to 83.6%] | 77.2% [76.0% to 79.1%] | -4.8 [-5.7 to -3.2] | 28043 / 27149 | real decrease |
| fighter: median h to Stage 2 | 2.1 [2.0 to 2.2] | 2.2 [2.1 to 2.2] | +0.0 [-0.0 to +0.1] | 22953 / 20992 | no clear effect |
| explorer: reached Stage 2 | 99.5% [99.0% to 100.0%] | 100.0% [99.5% to 100.0%] | +0.5 [-0.0 to +0.5] | 4100 / 3948 | no clear effect |
| explorer: median h to Stage 2 | 2.5 [2.4 to 2.7] | 2.5 [2.4 to 2.7] | +0.0 [-0.0 to +0.0] | 4080 / 3939 | no clear effect |
| explorer: Stage 2 time as a multiple of Fighter | 1.18 [1.13 to 1.26] | 1.17 [1.11 to 1.24] | -0.02 [-0.06 to +0.00] | 4080 / 3939 | no clear effect |
| explorer aiming for enlightened: median h to Stage 2 | 2.0 [1.8 to 2.4] | 2.0 [1.9 to 2.4] | -0.0 [-0.1 to +0.0] | 2343 / 2309 | no clear effect |
| explorer aiming for noble: median h to Stage 2 | 4.2 [3.9 to 4.4] | 4.2 [3.9 to 4.4] | +0.0 [-0.0 to +0.1] | 776 / 770 | no clear effect |
| crafter: reached Stage 2 | 100.0% [99.0% to 100.0%] | 99.5% [98.5% to 100.0%] | -0.5 [-1.0 to +0.0] | 3917 / 3901 | no clear effect |
| crafter: median h to Stage 2 | 3.3 [3.0 to 3.6] | 3.5 [3.2 to 3.7] | +0.2 [+0.0 to +0.3] | 3906 / 3876 | real increase |
| crafter: Stage 2 time as a multiple of Fighter | 1.58 [1.44 to 1.70] | 1.64 [1.50 to 1.71] | +0.03 [-0.03 to +0.11] | 3906 / 3876 | no clear effect |
| crafter aiming for enlightened: median h to Stage 2 | 2.6 [2.3 to 3.2] | 2.7 [2.3 to 3.2] | +0.0 [-0.0 to +0.1] | 806 / 804 | no clear effect |
| crafter aiming for noble: median h to Stage 2 | 3.9 [3.4 to 4.5] | 3.9 [3.4 to 4.5] | +0.0 [-0.1 to +0.1] | 2438 / 2428 | no clear effect |
| peaceful: reached Stage 2 | 100.0% [100.0% to 100.0%] | 100.0% [100.0% to 100.0%] | +0.0 [+0.0 to +0.0] | 2500 / 2500 | no clear effect |
| peaceful: median h to Stage 2 | 5.5 [5.0 to 6.2] | 5.5 [5.0 to 6.2] | +0.0 [+0.0 to +0.0] | 2500 / 2500 | no clear effect |
| peaceful: Stage 2 time as a multiple of Fighter | 2.61 [2.34 to 2.98] | 2.57 [2.30 to 2.87] | -0.04 [-0.13 to +0.00] | 2500 / 2500 | no clear effect |
| peaceful aiming for enlightened: median h to Stage 2 | 2.7 [2.3 to 3.2] | 2.7 [2.3 to 3.2] | +0.0 [+0.0 to +0.0] | 1244 / 1244 | no clear effect |
| peaceful aiming for noble: median h to Stage 2 | 10.1 [9.7 to 10.2] | 10.1 [9.7 to 10.2] | +0.0 [+0.0 to +0.0] | 1256 / 1256 | no clear effect |
| casual: reached Stage 2 | 100.0% [100.0% to 100.0%] | 100.0% [100.0% to 100.0%] | +0.0 [-0.0 to +0.0] | 3768 / 3770 | no clear effect |
| casual: median h to Stage 2 | 2.7 [2.4 to 2.8] | 2.9 [2.6 to 3.1] | +0.2 [+0.1 to +0.3] | 3768 / 3769 | real increase |
| casual: Stage 2 time as a multiple of Fighter | 1.26 [1.15 to 1.36] | 1.34 [1.20 to 1.43] | +0.07 [-0.03 to +0.13] | 3768 / 3769 | no clear effect |
| casual aiming for enlightened: median h to Stage 2 | 2.6 [2.1 to 3.1] | 2.6 [2.1 to 3.1] | +0.0 [+0.0 to +0.0] | 1257 / 1258 | no clear effect |
| casual aiming for noble: median h to Stage 2 | 2.9 [2.5 to 3.7] | 3.0 [2.5 to 3.7] | +0.0 [+0.0 to +0.1] | 1253 / 1253 | no clear effect |
| all: share of lives ending in Stages 3 to 5 | 56.5% [55.9% to 58.2%] | 62.1% [60.2% to 64.0%] | +5.1 [+4.0 to +7.1] | 42328 / 41268 | real increase |
| all: reached Stage 3 | 57.1% [56.3% to 58.8%] | 62.7% [61.1% to 64.7%] | +5.2 [+4.0 to +7.2] | 42328 / 41268 | real increase |
| all: reached Stage 4 | 36.3% [34.6% to 38.9%] | 42.5% [41.4% to 45.1%] | +6.4 [+5.1 to +8.7] | 42328 / 41268 | real increase |
| all: reached Stage 5 | 16.3% [15.1% to 17.9%] | 18.4% [17.2% to 19.8%] | +2.2 [+1.5 to +3.5] | 42328 / 41268 | real increase |
| all: median imprints per life | 4.0 [4.0 to 4.0] | 4.0 [4.0 to 4.0] | +0.0 [+0.0 to +0.0] | 42328 / 41268 | no clear effect |
| all: median skills per life | 11.0 [11.0 to 11.0] | 11.0 [11.0 to 12.0] | +0.0 [+0.0 to +1.0] | 42328 / 41268 | no clear effect |
| lives per seed | 2126.5 [2018.7 to 2204.8] | 2068.5 [1956.3 to 2140.8] | -45.5 [-147.4 to +25.4] | 42328 / 41268 | no clear effect |
