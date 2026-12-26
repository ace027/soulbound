# Life length: four trials

Each table compares one variant with "shipped" (the rules as shipped) on the same 20 seeds (1 to 20). Values are medians across seeds with the 90% range (5th to 95th percentile). An effect is called real only when the 90% range of the seed-by-seed difference does not cross zero. Differences in shares are in percentage points. The configs are the variants in `tools/rule_tests.py`.

## pass-after-10h

Change: bots pass into the Drift at a shrine 10 h after their last evolution.

| Metric | shipped | pass-after-10h | Difference | Lives (shipped / pass-after-10h) | Verdict |
|---|---|---|---|---|---|
| all: median life h | 88.9 [77.2 to 91.7] | 12.9 [12.8 to 12.9] | -76.1 [-78.9 to -64.2] | 42328 / 371112 | real decrease |
| all: share of lives between 6 and 25 h | 14.0% [12.6% to 15.0%] | 81.7% [81.4% to 82.1%] | +67.8 [+66.6 to +69.0] | 42328 / 371112 | real increase |
| all: share that died | 53.0% [50.5% to 54.6%] | 19.5% [18.9% to 19.7%] | -33.4 [-35.6 to -31.2] | 42328 / 371112 | real decrease |
| all: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 75.1% [74.9% to 75.6%] | +75.1 [+74.9 to +75.6] | 42328 / 371112 | real increase |
| all: share alive when the turning ended | 47.0% [45.4% to 49.5%] | 5.4% [5.3% to 5.4%] | -41.6 [-44.2 to -40.0] | 42328 / 371112 | real decrease |
| fighter: median life h | 30.5 [27.8 to 34.8] | 12.0 [11.9 to 12.0] | -18.6 [-22.8 to -15.9] | 28043 / 200371 | real decrease |
| fighter: share of lives between 6 and 25 h | 21.1% [18.9% to 22.1%] | 73.4% [72.9% to 74.0%] | +52.7 [+51.2 to +54.7] | 28043 / 200371 | real increase |
| fighter: share that died | 77.9% [76.3% to 79.1%] | 33.5% [32.6% to 33.7%] | -44.3 [-46.4 to -42.9] | 28043 / 200371 | real decrease |
| fighter: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 63.4% [63.2% to 64.3%] | +63.4 [+63.2 to +64.3] | 28043 / 200371 | real increase |
| fighter: share alive when the turning ended | 22.1% [20.9% to 23.7%] | 3.1% [3.1% to 3.1%] | -19.0 [-20.6 to -17.8] | 28043 / 200371 | real decrease |
| explorer: median life h | 227.1 [227.1 to 227.2] | 13.5 [13.4 to 13.6] | -213.6 [-213.8 to -213.5] | 4100 / 76075 | real decrease |
| explorer: share of lives between 6 and 25 h | 1.9% [0.5% to 2.5%] | 91.6% [90.9% to 92.1%] | +89.8 [+88.4 to +90.9] | 4100 / 76075 | real increase |
| explorer: share that died | 8.3% [4.5% to 13.4%] | 5.6% [5.2% to 6.3%] | -2.4 [-7.6 to +1.2] | 4100 / 76075 | no clear effect |
| explorer: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 89.4% [88.8% to 89.8%] | +89.4 [+88.8 to +89.8] | 4100 / 76075 | real increase |
| explorer: share alive when the turning ended | 91.7% [86.6% to 95.5%] | 4.9% [4.9% to 5.0%] | -86.8 [-90.6 to -81.7] | 4100 / 76075 | real decrease |
| crafter: median life h | 227.3 [227.3 to 227.4] | 15.7 [15.4 to 15.8] | -211.6 [-211.9 to -211.5] | 3917 / 44922 | real decrease |
| crafter: share of lives between 6 and 25 h | 0.5% [0.0% to 1.6%] | 92.8% [91.8% to 93.4%] | +91.8 [+90.5 to +93.0] | 3917 / 44922 | real increase |
| crafter: share that died | 3.6% [1.5% to 7.0%] | 1.8% [1.5% to 2.2%] | -2.0 [-5.2 to +0.3] | 3917 / 44922 | no clear effect |
| crafter: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 89.8% [89.4% to 90.1%] | +89.8 [+89.4 to +90.1] | 3917 / 44922 | real increase |
| crafter: share alive when the turning ended | 96.4% [93.0% to 98.5%] | 8.4% [8.3% to 8.5%] | -88.0 [-90.0 to -84.6] | 3917 / 44922 | real decrease |
| peaceful: median life h | 226.2 [92.7 to 226.3] | 15.1 [14.9 to 15.3] | -210.9 [-211.4 to -77.5] | 2500 / 25518 | real decrease |
| peaceful: share of lives between 6 and 25 h | 0.0% [0.0% to 0.0%] | 90.7% [89.0% to 91.3%] | +90.7 [+89.0 to +91.3] | 2500 / 25518 | real increase |
| peaceful: share that died | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 2500 / 25518 | no clear effect |
| peaceful: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 90.2% [90.1% to 90.4%] | +90.2 [+90.1 to +90.4] | 2500 / 25518 | real increase |
| peaceful: share alive when the turning ended | 100.0% [100.0% to 100.0%] | 9.8% [9.6% to 9.9%] | -90.2 [-90.4 to -90.1] | 2500 / 25518 | real decrease |
| casual: median life h | 92.5 [92.5 to 92.6] | 13.7 [13.6 to 13.8] | -78.8 [-78.9 to -78.7] | 3768 / 24226 | real decrease |
| casual: share of lives between 6 and 25 h | 0.0% [0.0% to 0.6%] | 90.1% [89.2% to 91.2%] | +90.1 [+89.2 to +90.8] | 3768 / 24226 | real increase |
| casual: share that died | 0.0% [0.0% to 1.1%] | 0.2% [0.1% to 0.4%] | +0.2 [-0.8 to +0.4] | 3768 / 24226 | no clear effect |
| casual: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 84.2% [83.9% to 84.4%] | +84.2 [+83.9 to +84.4] | 3768 / 24226 | real increase |
| casual: share alive when the turning ended | 100.0% [98.9% to 100.0%] | 15.5% [15.4% to 15.7%] | -84.4 [-84.6 to -83.4] | 3768 / 24226 | real decrease |
| fighter: reached Stage 2 | 82.0% [80.2% to 83.6%] | 77.9% [77.3% to 78.4%] | -4.1 [-5.5 to -2.1] | 28043 / 200371 | real decrease |
| fighter: median h to Stage 2 | 2.1 [2.0 to 2.2] | 1.9 [1.9 to 1.9] | -0.2 [-0.2 to -0.1] | 22953 / 155984 | real decrease |
| explorer: reached Stage 2 | 99.5% [99.0% to 100.0%] | 91.9% [91.4% to 92.4%] | -7.5 [-8.2 to -6.9] | 4100 / 76075 | real decrease |
| explorer: median h to Stage 2 | 2.5 [2.4 to 2.7] | 2.3 [2.3 to 2.3] | -0.2 [-0.4 to -0.1] | 4080 / 69952 | real decrease |
| explorer: Stage 2 time as a multiple of Fighter | 1.18 [1.13 to 1.26] | 1.19 [1.16 to 1.21] | -0.00 [-0.08 to +0.05] | 4080 / 69952 | no clear effect |
| explorer aiming for enlightened: median h to Stage 2 | 2.0 [1.8 to 2.4] | 2.0 [1.9 to 2.1] | -0.0 [-0.3 to +0.2] | 2343 / 15691 | no clear effect |
| explorer aiming for noble: median h to Stage 2 | 4.2 [3.9 to 4.4] | 4.0 [3.9 to 4.1] | -0.2 [-0.4 to +0.0] | 776 / 5197 | no clear effect |
| crafter: reached Stage 2 | 100.0% [99.0% to 100.0%] | 84.8% [82.8% to 85.7%] | -14.9 [-16.2 to -13.9] | 3917 / 44922 | real decrease |
| crafter: median h to Stage 2 | 3.3 [3.0 to 3.6] | 3.5 [3.5 to 3.7] | +0.3 [+0.1 to +0.5] | 3906 / 38027 | real increase |
| crafter: Stage 2 time as a multiple of Fighter | 1.58 [1.44 to 1.70] | 1.83 [1.79 to 1.91] | +0.27 [+0.10 to +0.38] | 3906 / 38027 | real increase |
| crafter aiming for enlightened: median h to Stage 2 | 2.6 [2.3 to 3.2] | 2.8 [2.4 to 2.9] | +0.0 [-0.6 to +0.5] | 806 / 3470 | no clear effect |
| crafter aiming for noble: median h to Stage 2 | 3.9 [3.4 to 4.5] | 4.9 [4.5 to 5.5] | +1.1 [+0.3 to +1.4] | 2438 / 10331 | real increase |
| peaceful: reached Stage 2 | 100.0% [100.0% to 100.0%] | 75.7% [74.0% to 77.7%] | -24.3 [-26.0 to -22.3] | 2500 / 25518 | real decrease |
| peaceful: median h to Stage 2 | 5.5 [5.0 to 6.2] | 3.5 [3.4 to 3.9] | -1.9 [-2.8 to -1.4] | 2500 / 19375 | real decrease |
| peaceful: Stage 2 time as a multiple of Fighter | 2.61 [2.34 to 2.98] | 1.83 [1.76 to 1.99] | -0.74 [-1.20 to -0.49] | 2500 / 19375 | real decrease |
| peaceful aiming for enlightened: median h to Stage 2 | 2.7 [2.3 to 3.2] | 2.7 [2.4 to 2.9] | -0.1 [-0.5 to +0.4] | 1244 / 4723 | no clear effect |
| peaceful aiming for noble: median h to Stage 2 | 10.1 [9.7 to 10.2] | 8.8 [8.6 to 9.1] | -1.2 [-1.6 to -0.8] | 1256 / 2300 | real decrease |
| casual: reached Stage 2 | 100.0% [100.0% to 100.0%] | 95.6% [94.9% to 96.6%] | -4.4 [-5.1 to -3.4] | 3768 / 24226 | real decrease |
| casual: median h to Stage 2 | 2.7 [2.4 to 2.8] | 2.8 [2.8 to 2.9] | +0.2 [+0.0 to +0.4] | 3768 / 23192 | real increase |
| casual: Stage 2 time as a multiple of Fighter | 1.26 [1.15 to 1.36] | 1.46 [1.43 to 1.49] | +0.20 [+0.10 to +0.29] | 3768 / 23192 | real increase |
| casual aiming for enlightened: median h to Stage 2 | 2.6 [2.1 to 3.1] | 2.5 [2.2 to 2.8] | -0.1 [-0.4 to +0.2] | 1257 / 3325 | no clear effect |
| casual aiming for noble: median h to Stage 2 | 2.9 [2.5 to 3.7] | 3.5 [3.2 to 4.1] | +0.6 [+0.2 to +1.4] | 1253 / 3304 | real increase |
| all: share of lives ending in Stages 3 to 5 | 56.5% [55.9% to 58.2%] | 47.5% [46.8% to 47.9%] | -9.1 [-10.7 to -8.1] | 42328 / 371112 | real decrease |
| all: reached Stage 3 | 57.1% [56.3% to 58.8%] | 47.5% [46.8% to 47.9%] | -9.7 [-11.3 to -8.5] | 42328 / 371112 | real decrease |
| all: reached Stage 4 | 36.3% [34.6% to 38.9%] | 12.7% [12.3% to 13.1%] | -23.6 [-26.4 to -21.9] | 42328 / 371112 | real decrease |
| all: reached Stage 5 | 16.3% [15.1% to 17.9%] | 3.6% [3.4% to 3.9%] | -12.6 [-14.3 to -11.3] | 42328 / 371112 | real decrease |
| all: median imprints per life | 4.0 [4.0 to 4.0] | 3.0 [3.0 to 3.0] | -1.0 [-1.0 to -1.0] | 42328 / 371112 | real decrease |
| all: median skills per life | 11.0 [11.0 to 11.0] | 7.0 [7.0 to 7.0] | -4.0 [-4.0 to -4.0] | 42328 / 371112 | real decrease |
| lives per seed | 2126.5 [2018.7 to 2204.8] | 18559.0 [18444.2 to 18692.1] | +16439.0 [+16241.2 to +16613.8] | 42328 / 371112 | real increase |

## pass-after-20h

Change: bots pass into the Drift at a shrine 20 h after their last evolution.

| Metric | shipped | pass-after-20h | Difference | Lives (shipped / pass-after-20h) | Verdict |
|---|---|---|---|---|---|
| all: median life h | 88.9 [77.2 to 91.7] | 22.8 [22.8 to 22.9] | -66.1 [-68.9 to -54.3] | 42328 / 225626 | real decrease |
| all: share of lives between 6 and 25 h | 14.0% [12.6% to 15.0%] | 49.9% [49.2% to 50.9%] | +35.9 [+34.6 to +37.4] | 42328 / 225626 | real increase |
| all: share that died | 53.0% [50.5% to 54.6%] | 27.0% [26.4% to 27.2%] | -25.8 [-28.0 to -23.4] | 42328 / 225626 | real decrease |
| all: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 64.1% [63.9% to 64.7%] | +64.1 [+63.9 to +64.7] | 42328 / 225626 | real increase |
| all: share alive when the turning ended | 47.0% [45.4% to 49.5%] | 8.9% [8.8% to 8.9%] | -38.2 [-40.7 to -36.5] | 42328 / 225626 | real decrease |
| fighter: median life h | 30.5 [27.8 to 34.8] | 21.5 [21.3 to 21.6] | -9.0 [-13.2 to -6.4] | 28043 / 126151 | real decrease |
| fighter: share of lives between 6 and 25 h | 21.1% [18.9% to 22.1%] | 52.9% [52.0% to 53.8%] | +32.1 [+30.7 to +34.4] | 28043 / 126151 | real increase |
| fighter: share that died | 77.9% [76.3% to 79.1%] | 44.8% [43.8% to 45.2%] | -33.1 [-34.6 to -31.5] | 28043 / 126151 | real decrease |
| fighter: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 50.3% [49.9% to 51.3%] | +50.3 [+49.9 to +51.3] | 28043 / 126151 | real increase |
| fighter: share alive when the turning ended | 22.1% [20.9% to 23.7%] | 4.9% [4.9% to 5.0%] | -17.2 [-18.8 to -15.9] | 28043 / 126151 | real decrease |
| explorer: median life h | 227.1 [227.1 to 227.2] | 24.1 [23.9 to 24.2] | -203.1 [-203.2 to -202.9] | 4100 / 43965 | real decrease |
| explorer: share of lives between 6 and 25 h | 1.9% [0.5% to 2.5%] | 53.5% [51.8% to 54.9%] | +51.6 [+49.9 to +54.1] | 4100 / 43965 | real increase |
| explorer: share that died | 8.3% [4.5% to 13.4%] | 8.1% [7.3% to 8.7%] | -0.6 [-5.3 to +3.6] | 4100 / 43965 | no clear effect |
| explorer: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 83.4% [82.8% to 84.2%] | +83.4 [+82.8 to +84.2] | 4100 / 43965 | real increase |
| explorer: share alive when the turning ended | 91.7% [86.6% to 95.5%] | 8.6% [8.5% to 8.7%] | -83.2 [-86.9 to -78.1] | 4100 / 43965 | real decrease |
| crafter: median life h | 227.3 [227.3 to 227.4] | 26.3 [26.1 to 26.5] | -201.0 [-201.2 to -200.8] | 3917 / 26986 | real decrease |
| crafter: share of lives between 6 and 25 h | 0.5% [0.0% to 1.6%] | 37.5% [35.9% to 39.0%] | +36.8 [+35.1 to +38.7] | 3917 / 26986 | real increase |
| crafter: share that died | 3.6% [1.5% to 7.0%] | 3.1% [2.4% to 4.1%] | -0.7 [-3.9 to +1.8] | 3917 / 26986 | no clear effect |
| crafter: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 83.0% [82.1% to 83.6%] | +83.0 [+82.1 to +83.6] | 3917 / 26986 | real increase |
| crafter: share alive when the turning ended | 96.4% [93.0% to 98.5%] | 13.9% [13.8% to 14.1%] | -82.5 [-84.6 to -79.2] | 3917 / 26986 | real decrease |
| peaceful: median life h | 226.2 [92.7 to 226.3] | 28.2 [27.6 to 28.5] | -197.8 [-198.7 to -64.5] | 2500 / 14631 | real decrease |
| peaceful: share of lives between 6 and 25 h | 0.0% [0.0% to 0.0%] | 33.5% [30.9% to 35.7%] | +33.5 [+30.9 to +35.7] | 2500 / 14631 | real increase |
| peaceful: share that died | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 2500 / 14631 | no clear effect |
| peaceful: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 82.9% [82.7% to 83.1%] | +82.9 [+82.7 to +83.1] | 2500 / 14631 | real increase |
| peaceful: share alive when the turning ended | 100.0% [100.0% to 100.0%] | 17.1% [16.9% to 17.3%] | -82.9 [-83.1 to -82.7] | 2500 / 14631 | real decrease |
| casual: median life h | 92.5 [92.5 to 92.6] | 24.0 [23.7 to 24.3] | -68.5 [-68.7 to -68.1] | 3768 / 13893 | real decrease |
| casual: share of lives between 6 and 25 h | 0.0% [0.0% to 0.6%] | 53.9% [49.1% to 55.9%] | +53.4 [+49.0 to +55.9] | 3768 / 13893 | real increase |
| casual: share that died | 0.0% [0.0% to 1.1%] | 0.1% [0.0% to 0.6%] | +0.1 [-0.4 to +0.3] | 3768 / 13893 | no clear effect |
| casual: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 72.7% [71.9% to 73.2%] | +72.7 [+71.9 to +73.2] | 3768 / 13893 | real increase |
| casual: share alive when the turning ended | 100.0% [98.9% to 100.0%] | 27.0% [26.7% to 27.6%] | -72.8 [-73.3 to -71.8] | 3768 / 13893 | real decrease |
| fighter: reached Stage 2 | 82.0% [80.2% to 83.6%] | 78.5% [78.0% to 79.4%] | -3.3 [-5.3 to -1.9] | 28043 / 126151 | real decrease |
| fighter: median h to Stage 2 | 2.1 [2.0 to 2.2] | 2.0 [1.9 to 2.0] | -0.1 [-0.2 to -0.1] | 22953 / 99198 | real decrease |
| explorer: reached Stage 2 | 99.5% [99.0% to 100.0%] | 96.0% [95.4% to 96.7%] | -3.4 [-4.2 to -2.6] | 4100 / 43965 | real decrease |
| explorer: median h to Stage 2 | 2.5 [2.4 to 2.7] | 2.4 [2.3 to 2.4] | -0.1 [-0.3 to +0.0] | 4080 / 42246 | no clear effect |
| explorer: Stage 2 time as a multiple of Fighter | 1.18 [1.13 to 1.26] | 1.23 [1.19 to 1.25] | +0.03 [-0.03 to +0.10] | 4080 / 42246 | no clear effect |
| explorer aiming for enlightened: median h to Stage 2 | 2.0 [1.8 to 2.4] | 2.0 [1.9 to 2.1] | -0.0 [-0.4 to +0.1] | 2343 / 9747 | no clear effect |
| explorer aiming for noble: median h to Stage 2 | 4.2 [3.9 to 4.4] | 3.9 [3.8 to 4.1] | -0.2 [-0.4 to -0.0] | 776 / 3253 | real decrease |
| crafter: reached Stage 2 | 100.0% [99.0% to 100.0%] | 90.2% [88.2% to 91.2%] | -9.8 [-11.3 to -8.7] | 3917 / 26986 | real decrease |
| crafter: median h to Stage 2 | 3.3 [3.0 to 3.6] | 3.8 [3.7 to 4.0] | +0.6 [+0.4 to +0.8] | 3906 / 24256 | real increase |
| crafter: Stage 2 time as a multiple of Fighter | 1.58 [1.44 to 1.70] | 1.97 [1.91 to 2.07] | +0.39 [+0.29 to +0.51] | 3906 / 24256 | real increase |
| crafter aiming for enlightened: median h to Stage 2 | 2.6 [2.3 to 3.2] | 2.8 [2.4 to 3.0] | +0.1 [-0.4 to +0.4] | 806 / 2334 | no clear effect |
| crafter aiming for noble: median h to Stage 2 | 3.9 [3.4 to 4.5] | 5.5 [5.1 to 5.8] | +1.6 [+1.0 to +2.2] | 2438 / 6792 | real increase |
| peaceful: reached Stage 2 | 100.0% [100.0% to 100.0%] | 88.8% [87.4% to 90.5%] | -11.2 [-12.6 to -9.5] | 2500 / 14631 | real decrease |
| peaceful: median h to Stage 2 | 5.5 [5.0 to 6.2] | 4.2 [4.1 to 4.5] | -1.2 [-1.8 to -0.8] | 2500 / 12987 | real decrease |
| peaceful: Stage 2 time as a multiple of Fighter | 2.61 [2.34 to 2.98] | 2.16 [2.08 to 2.29] | -0.44 [-0.80 to -0.28] | 2500 / 12987 | real decrease |
| peaceful aiming for enlightened: median h to Stage 2 | 2.7 [2.3 to 3.2] | 2.6 [2.3 to 3.2] | -0.0 [-0.5 to +0.3] | 1244 / 3098 | no clear effect |
| peaceful aiming for noble: median h to Stage 2 | 10.1 [9.7 to 10.2] | 10.0 [9.8 to 10.2] | +0.0 [-0.2 to +0.2] | 1256 / 3039 | no clear effect |
| casual: reached Stage 2 | 100.0% [100.0% to 100.0%] | 97.0% [96.2% to 98.0%] | -3.0 [-3.8 to -2.0] | 3768 / 13893 | real decrease |
| casual: median h to Stage 2 | 2.7 [2.4 to 2.8] | 2.9 [2.8 to 3.0] | +0.2 [+0.0 to +0.4] | 3768 / 13478 | real increase |
| casual: Stage 2 time as a multiple of Fighter | 1.26 [1.15 to 1.36] | 1.47 [1.43 to 1.52] | +0.22 [+0.12 to +0.33] | 3768 / 13478 | real increase |
| casual aiming for enlightened: median h to Stage 2 | 2.6 [2.1 to 3.1] | 2.5 [2.3 to 2.8] | -0.0 [-0.3 to +0.3] | 1257 / 2345 | no clear effect |
| casual aiming for noble: median h to Stage 2 | 2.9 [2.5 to 3.7] | 3.7 [3.1 to 4.1] | +0.6 [+0.3 to +1.1] | 1253 / 2310 | real increase |
| all: share of lives ending in Stages 3 to 5 | 56.5% [55.9% to 58.2%] | 52.3% [51.6% to 52.8%] | -4.5 [-5.7 to -3.4] | 42328 / 225626 | real decrease |
| all: reached Stage 3 | 57.1% [56.3% to 58.8%] | 52.3% [51.6% to 52.9%] | -5.0 [-6.2 to -3.8] | 42328 / 225626 | real decrease |
| all: reached Stage 4 | 36.3% [34.6% to 38.9%] | 16.8% [16.4% to 17.3%] | -19.6 [-21.9 to -17.7] | 42328 / 225626 | real decrease |
| all: reached Stage 5 | 16.3% [15.1% to 17.9%] | 5.7% [5.2% to 5.8%] | -10.6 [-12.3 to -9.4] | 42328 / 225626 | real decrease |
| all: median imprints per life | 4.0 [4.0 to 4.0] | 4.0 [4.0 to 4.0] | +0.0 [+0.0 to +0.0] | 42328 / 225626 | no clear effect |
| all: median skills per life | 11.0 [11.0 to 11.0] | 8.0 [8.0 to 8.0] | -3.0 [-3.0 to -3.0] | 42328 / 225626 | real decrease |
| lives per seed | 2126.5 [2018.7 to 2204.8] | 11287.0 [11213.9 to 11339.6] | +9181.5 [+9029.1 to +9272.8] | 42328 / 225626 | real increase |

## foes-hit-25-harder

Change: every creature deals 25% more damage.

| Metric | shipped | foes-hit-25-harder | Difference | Lives (shipped / foes-hit-25-harder) | Verdict |
|---|---|---|---|---|---|
| all: median life h | 88.9 [77.2 to 91.7] | 40.4 [37.6 to 45.5] | -47.0 [-53.2 to -36.1] | 42328 / 56732 | real decrease |
| all: share of lives between 6 and 25 h | 14.0% [12.6% to 15.0%] | 16.1% [15.0% to 17.3%] | +1.8 [+0.8 to +4.1] | 42328 / 56732 | real increase |
| all: share that died | 53.0% [50.5% to 54.6%] | 65.0% [63.1% to 66.2%] | +12.1 [+9.2 to +14.4] | 42328 / 56732 | real increase |
| all: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 42328 / 56732 | no clear effect |
| all: share alive when the turning ended | 47.0% [45.4% to 49.5%] | 35.0% [33.8% to 36.9%] | -12.1 [-14.4 to -9.2] | 42328 / 56732 | real decrease |
| fighter: median life h | 30.5 [27.8 to 34.8] | 18.3 [17.2 to 19.8] | -12.2 [-15.2 to -9.7] | 28043 / 41181 | real decrease |
| fighter: share of lives between 6 and 25 h | 21.1% [18.9% to 22.1%] | 21.3% [19.7% to 22.9%] | +0.2 [-1.4 to +3.2] | 28043 / 41181 | no clear effect |
| fighter: share that died | 77.9% [76.3% to 79.1%] | 85.0% [83.9% to 85.7%] | +7.1 [+5.3 to +8.5] | 28043 / 41181 | real increase |
| fighter: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 28043 / 41181 | no clear effect |
| fighter: share alive when the turning ended | 22.1% [20.9% to 23.7%] | 15.0% [14.3% to 16.1%] | -7.1 [-8.5 to -5.3] | 28043 / 41181 | real decrease |
| explorer: median life h | 227.1 [227.1 to 227.2] | 227.1 [227.0 to 227.1] | -0.1 [-0.2 to -0.0] | 4100 / 4822 | real decrease |
| explorer: share of lives between 6 and 25 h | 1.9% [0.5% to 2.5%] | 5.0% [1.8% to 7.5%] | +2.9 [-0.6 to +6.5] | 4100 / 4822 | no clear effect |
| explorer: share that died | 8.3% [4.5% to 13.4%] | 21.3% [17.4% to 26.0%] | +13.0 [+7.0 to +20.4] | 4100 / 4822 | real increase |
| explorer: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 4100 / 4822 | no clear effect |
| explorer: share alive when the turning ended | 91.7% [86.6% to 95.5%] | 78.7% [74.0% to 82.6%] | -13.0 [-20.4 to -7.0] | 4100 / 4822 | real decrease |
| crafter: median life h | 227.3 [227.3 to 227.4] | 218.8 [170.6 to 227.1] | -8.5 [-56.8 to -0.1] | 3917 / 4430 | real decrease |
| crafter: share of lives between 6 and 25 h | 0.5% [0.0% to 1.6%] | 3.1% [1.8% to 4.9%] | +2.3 [+1.2 to +4.4] | 3917 / 4430 | real increase |
| crafter: share that died | 3.6% [1.5% to 7.0%] | 14.9% [10.9% to 18.3%] | +10.5 [+7.2 to +16.9] | 3917 / 4430 | real increase |
| crafter: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 3917 / 4430 | no clear effect |
| crafter: share alive when the turning ended | 96.4% [93.0% to 98.5%] | 85.1% [81.7% to 89.1%] | -10.5 [-16.9 to -7.2] | 3917 / 4430 | real decrease |
| peaceful: median life h | 226.2 [92.7 to 226.3] | 226.2 [92.7 to 226.3] | +0.0 [+0.0 to +0.0] | 2500 / 2500 | no clear effect |
| peaceful: share of lives between 6 and 25 h | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 2500 / 2500 | no clear effect |
| peaceful: share that died | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 2500 / 2500 | no clear effect |
| peaceful: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 2500 / 2500 | no clear effect |
| peaceful: share alive when the turning ended | 100.0% [100.0% to 100.0%] | 100.0% [100.0% to 100.0%] | +0.0 [+0.0 to +0.0] | 2500 / 2500 | no clear effect |
| casual: median life h | 92.5 [92.5 to 92.6] | 92.5 [92.5 to 92.6] | +0.0 [-0.0 to +0.1] | 3768 / 3799 | no clear effect |
| casual: share of lives between 6 and 25 h | 0.0% [0.0% to 0.6%] | 0.3% [0.0% to 1.6%] | +0.3 [-0.6 to +1.6] | 3768 / 3799 | no clear effect |
| casual: share that died | 0.0% [0.0% to 1.1%] | 1.1% [0.0% to 2.1%] | +0.5 [-0.1 to +2.1] | 3768 / 3799 | no clear effect |
| casual: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 3768 / 3799 | no clear effect |
| casual: share alive when the turning ended | 100.0% [98.9% to 100.0%] | 98.9% [97.9% to 100.0%] | -0.5 [-2.1 to +0.1] | 3768 / 3799 | no clear effect |
| fighter: reached Stage 2 | 82.0% [80.2% to 83.6%] | 70.0% [68.9% to 72.1%] | -11.7 [-13.5 to -10.0] | 28043 / 41181 | real decrease |
| fighter: median h to Stage 2 | 2.1 [2.0 to 2.2] | 2.2 [2.2 to 2.3] | +0.1 [-0.0 to +0.2] | 22953 / 28903 | no clear effect |
| explorer: reached Stage 2 | 99.5% [99.0% to 100.0%] | 97.7% [95.9% to 98.8%] | -2.0 [-3.6 to -0.2] | 4100 / 4822 | real decrease |
| explorer: median h to Stage 2 | 2.5 [2.4 to 2.7] | 2.0 [1.9 to 2.2] | -0.5 [-0.6 to -0.3] | 4080 / 4706 | real decrease |
| explorer: Stage 2 time as a multiple of Fighter | 1.18 [1.13 to 1.26] | 0.94 [0.87 to 0.98] | -0.25 [-0.33 to -0.18] | 4080 / 4706 | real decrease |
| explorer aiming for enlightened: median h to Stage 2 | 2.0 [1.8 to 2.4] | 2.0 [1.8 to 2.2] | -0.0 [-0.2 to +0.2] | 2343 / 2493 | no clear effect |
| explorer aiming for noble: median h to Stage 2 | 4.2 [3.9 to 4.4] | 2.5 [2.1 to 3.2] | -1.6 [-2.2 to -1.1] | 776 / 849 | real decrease |
| crafter: reached Stage 2 | 100.0% [99.0% to 100.0%] | 99.1% [97.3% to 100.0%] | -0.8 [-1.7 to +0.0] | 3917 / 4430 | no clear effect |
| crafter: median h to Stage 2 | 3.3 [3.0 to 3.6] | 3.4 [3.1 to 3.8] | +0.1 [-0.1 to +0.4] | 3906 / 4384 | no clear effect |
| crafter: Stage 2 time as a multiple of Fighter | 1.58 [1.44 to 1.70] | 1.57 [1.43 to 1.77] | -0.02 [-0.14 to +0.21] | 3906 / 4384 | no clear effect |
| crafter aiming for enlightened: median h to Stage 2 | 2.6 [2.3 to 3.2] | 2.6 [2.2 to 3.5] | +0.0 [-0.3 to +0.2] | 806 / 842 | no clear effect |
| crafter aiming for noble: median h to Stage 2 | 3.9 [3.4 to 4.5] | 4.1 [3.4 to 4.9] | +0.2 [-0.6 to +0.7] | 2438 / 2547 | no clear effect |
| peaceful: reached Stage 2 | 100.0% [100.0% to 100.0%] | 100.0% [100.0% to 100.0%] | +0.0 [+0.0 to +0.0] | 2500 / 2500 | no clear effect |
| peaceful: median h to Stage 2 | 5.5 [5.0 to 6.2] | 5.5 [5.0 to 6.2] | +0.0 [+0.0 to +0.0] | 2500 / 2500 | no clear effect |
| peaceful: Stage 2 time as a multiple of Fighter | 2.61 [2.34 to 2.98] | 2.51 [2.28 to 2.77] | -0.11 [-0.26 to +0.01] | 2500 / 2500 | no clear effect |
| peaceful aiming for enlightened: median h to Stage 2 | 2.7 [2.3 to 3.2] | 2.7 [2.3 to 3.2] | +0.0 [+0.0 to +0.0] | 1244 / 1244 | no clear effect |
| peaceful aiming for noble: median h to Stage 2 | 10.1 [9.7 to 10.2] | 10.1 [9.7 to 10.2] | +0.0 [+0.0 to +0.0] | 1256 / 1256 | no clear effect |
| casual: reached Stage 2 | 100.0% [100.0% to 100.0%] | 100.0% [99.5% to 100.0%] | +0.0 [-0.5 to +0.0] | 3768 / 3799 | no clear effect |
| casual: median h to Stage 2 | 2.7 [2.4 to 2.8] | 2.7 [2.4 to 2.9] | +0.0 [-0.1 to +0.3] | 3768 / 3797 | no clear effect |
| casual: Stage 2 time as a multiple of Fighter | 1.26 [1.15 to 1.36] | 1.22 [1.13 to 1.32] | -0.04 [-0.12 to +0.08] | 3768 / 3797 | no clear effect |
| casual aiming for enlightened: median h to Stage 2 | 2.6 [2.1 to 3.1] | 2.6 [2.2 to 2.9] | +0.0 [-0.3 to +0.2] | 1257 / 1260 | no clear effect |
| casual aiming for noble: median h to Stage 2 | 2.9 [2.5 to 3.7] | 3.0 [2.6 to 3.8] | +0.1 [-0.4 to +0.7] | 1253 / 1255 | no clear effect |
| all: share of lives ending in Stages 3 to 5 | 56.5% [55.9% to 58.2%] | 46.4% [44.9% to 47.5%] | -10.5 [-11.8 to -8.5] | 42328 / 56732 | real decrease |
| all: reached Stage 3 | 57.1% [56.3% to 58.8%] | 46.4% [44.9% to 47.5%] | -10.9 [-12.4 to -9.2] | 42328 / 56732 | real decrease |
| all: reached Stage 4 | 36.3% [34.6% to 38.9%] | 29.7% [28.1% to 30.6%] | -6.2 [-9.5 to -4.4] | 42328 / 56732 | real decrease |
| all: reached Stage 5 | 16.3% [15.1% to 17.9%] | 11.3% [10.6% to 12.3%] | -4.9 [-6.8 to -3.8] | 42328 / 56732 | real decrease |
| all: median imprints per life | 4.0 [4.0 to 4.0] | 4.0 [4.0 to 4.0] | +0.0 [+0.0 to +0.0] | 42328 / 56732 | no clear effect |
| all: median skills per life | 11.0 [11.0 to 11.0] | 9.0 [9.0 to 10.0] | -2.0 [-2.0 to -1.0] | 42328 / 56732 | real decrease |
| lives per seed | 2126.5 [2018.7 to 2204.8] | 2858.5 [2709.1 to 2956.1] | +730.5 [+562.1 to +872.2] | 42328 / 56732 | real increase |

## lethal-hazards

Change: every environmental hazard brings the character down.

| Metric | shipped | lethal-hazards | Difference | Lives (shipped / lethal-hazards) | Verdict |
|---|---|---|---|---|---|
| all: median life h | 88.9 [77.2 to 91.7] | 18.1 [17.7 to 18.7] | -71.0 [-73.6 to -58.6] | 42328 / 157490 | real decrease |
| all: share of lives between 6 and 25 h | 14.0% [12.6% to 15.0%] | 34.4% [33.1% to 35.3%] | +20.1 [+19.2 to +22.0] | 42328 / 157490 | real increase |
| all: share that died | 53.0% [50.5% to 54.6%] | 87.3% [87.1% to 87.5%] | +34.5 [+32.5 to +36.9] | 42328 / 157490 | real increase |
| all: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 42328 / 157490 | no clear effect |
| all: share alive when the turning ended | 47.0% [45.4% to 49.5%] | 12.7% [12.5% to 12.9%] | -34.5 [-36.9 to -32.5] | 42328 / 157490 | real decrease |
| fighter: median life h | 30.5 [27.8 to 34.8] | 12.8 [12.6 to 13.5] | -17.4 [-21.8 to -14.9] | 28043 / 98656 | real decrease |
| fighter: share of lives between 6 and 25 h | 21.1% [18.9% to 22.1%] | 36.6% [35.3% to 37.5%] | +15.6 [+14.6 to +17.5] | 28043 / 98656 | real increase |
| fighter: share that died | 77.9% [76.3% to 79.1%] | 93.7% [93.6% to 93.8%] | +15.9 [+14.6 to +17.4] | 28043 / 98656 | real increase |
| fighter: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 28043 / 98656 | no clear effect |
| fighter: share alive when the turning ended | 22.1% [20.9% to 23.7%] | 6.3% [6.2% to 6.4%] | -15.9 [-17.4 to -14.6] | 28043 / 98656 | real decrease |
| explorer: median life h | 227.1 [227.1 to 227.2] | 24.1 [23.0 to 25.3] | -203.1 [-204.2 to -201.9] | 4100 / 31755 | real decrease |
| explorer: share of lives between 6 and 25 h | 1.9% [0.5% to 2.5%] | 35.9% [34.5% to 37.6%] | +33.9 [+32.5 to +35.8] | 4100 / 31755 | real increase |
| explorer: share that died | 8.3% [4.5% to 13.4%] | 88.1% [87.7% to 88.6%] | +79.8 [+75.4 to +83.5] | 4100 / 31755 | real increase |
| explorer: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 4100 / 31755 | no clear effect |
| explorer: share alive when the turning ended | 91.7% [86.6% to 95.5%] | 11.9% [11.4% to 12.3%] | -79.8 [-83.5 to -75.4] | 4100 / 31755 | real decrease |
| crafter: median life h | 227.3 [227.3 to 227.4] | 46.5 [42.7 to 48.2] | -180.8 [-184.6 to -179.1] | 3917 / 11290 | real decrease |
| crafter: share of lives between 6 and 25 h | 0.5% [0.0% to 1.6%] | 21.8% [19.2% to 25.9%] | +21.2 [+18.6 to +24.7] | 3917 / 11290 | real increase |
| crafter: share that died | 3.6% [1.5% to 7.0%] | 66.8% [65.1% to 67.7%] | +63.2 [+58.1 to +65.5] | 3917 / 11290 | real increase |
| crafter: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 3917 / 11290 | no clear effect |
| crafter: share alive when the turning ended | 96.4% [93.0% to 98.5%] | 33.2% [32.3% to 34.9%] | -63.2 [-65.5 to -58.1] | 3917 / 11290 | real decrease |
| peaceful: median life h | 226.2 [92.7 to 226.3] | 40.4 [37.3 to 44.9] | -183.3 [-189.0 to -49.1] | 2500 / 7507 | real decrease |
| peaceful: share of lives between 6 and 25 h | 0.0% [0.0% to 0.0%] | 23.8% [21.2% to 26.0%] | +23.8 [+21.2 to +26.0] | 2500 / 7507 | real increase |
| peaceful: share that died | 0.0% [0.0% to 0.0%] | 66.7% [63.7% to 68.9%] | +66.7 [+63.7 to +68.9] | 2500 / 7507 | real increase |
| peaceful: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 2500 / 7507 | no clear effect |
| peaceful: share alive when the turning ended | 100.0% [100.0% to 100.0%] | 33.3% [31.1% to 36.3%] | -66.7 [-68.9 to -63.7] | 2500 / 7507 | real decrease |
| casual: median life h | 92.5 [92.5 to 92.6] | 35.2 [31.6 to 39.7] | -57.3 [-60.9 to -52.9] | 3768 / 8282 | real decrease |
| casual: share of lives between 6 and 25 h | 0.0% [0.0% to 0.6%] | 27.6% [23.1% to 30.4%] | +27.5 [+23.1 to +30.3] | 3768 / 8282 | real increase |
| casual: share that died | 0.0% [0.0% to 1.1%] | 54.5% [50.9% to 58.7%] | +54.5 [+50.5 to +58.2] | 3768 / 8282 | real increase |
| casual: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 3768 / 8282 | no clear effect |
| casual: share alive when the turning ended | 100.0% [98.9% to 100.0%] | 45.5% [41.3% to 49.1%] | -54.5 [-58.2 to -50.5] | 3768 / 8282 | real decrease |
| fighter: reached Stage 2 | 82.0% [80.2% to 83.6%] | 77.5% [76.6% to 78.3%] | -4.2 [-6.2 to -2.5] | 28043 / 98656 | real decrease |
| fighter: median h to Stage 2 | 2.1 [2.0 to 2.2] | 2.0 [1.9 to 2.0] | -0.1 [-0.2 to -0.1] | 22953 / 76418 | real decrease |
| explorer: reached Stage 2 | 99.5% [99.0% to 100.0%] | 93.2% [92.6% to 94.0%] | -6.4 [-7.1 to -5.3] | 4100 / 31755 | real decrease |
| explorer: median h to Stage 2 | 2.5 [2.4 to 2.7] | 2.4 [2.4 to 2.5] | -0.1 [-0.3 to +0.0] | 4080 / 29599 | no clear effect |
| explorer: Stage 2 time as a multiple of Fighter | 1.18 [1.13 to 1.26] | 1.23 [1.20 to 1.26] | +0.04 [-0.03 to +0.09] | 4080 / 29599 | no clear effect |
| explorer aiming for enlightened: median h to Stage 2 | 2.0 [1.8 to 2.4] | 2.0 [1.9 to 2.1] | -0.0 [-0.3 to +0.1] | 2343 / 7503 | no clear effect |
| explorer aiming for noble: median h to Stage 2 | 4.2 [3.9 to 4.4] | 4.0 [3.9 to 4.0] | -0.2 [-0.5 to +0.0] | 776 / 2559 | no clear effect |
| crafter: reached Stage 2 | 100.0% [99.0% to 100.0%] | 92.2% [90.7% to 93.9%] | -7.3 [-8.8 to -5.9] | 3917 / 11290 | real decrease |
| crafter: median h to Stage 2 | 3.3 [3.0 to 3.6] | 4.0 [3.8 to 4.1] | +0.7 [+0.4 to +1.0] | 3906 / 10431 | real increase |
| crafter: Stage 2 time as a multiple of Fighter | 1.58 [1.44 to 1.70] | 2.03 [1.93 to 2.10] | +0.45 [+0.31 to +0.64] | 3906 / 10431 | real increase |
| crafter aiming for enlightened: median h to Stage 2 | 2.6 [2.3 to 3.2] | 2.7 [2.3 to 3.1] | +0.1 [-0.3 to +0.6] | 806 / 1246 | no clear effect |
| crafter aiming for noble: median h to Stage 2 | 3.9 [3.4 to 4.5] | 5.0 [4.6 to 5.6] | +1.1 [+0.7 to +1.4] | 2438 / 3864 | real increase |
| peaceful: reached Stage 2 | 100.0% [100.0% to 100.0%] | 92.2% [90.3% to 94.2%] | -7.8 [-9.7 to -5.8] | 2500 / 7507 | real decrease |
| peaceful: median h to Stage 2 | 5.5 [5.0 to 6.2] | 4.7 [4.5 to 5.2] | -0.7 [-1.1 to -0.3] | 2500 / 6910 | real decrease |
| peaceful: Stage 2 time as a multiple of Fighter | 2.61 [2.34 to 2.98] | 2.41 [2.27 to 2.64] | -0.16 [-0.42 to +0.07] | 2500 / 6910 | no clear effect |
| peaceful aiming for enlightened: median h to Stage 2 | 2.7 [2.3 to 3.2] | 2.8 [2.4 to 3.1] | +0.1 [-0.4 to +0.5] | 1244 / 1961 | no clear effect |
| peaceful aiming for noble: median h to Stage 2 | 10.1 [9.7 to 10.2] | 10.0 [9.7 to 10.2] | -0.0 [-0.2 to +0.1] | 1256 / 2055 | no clear effect |
| casual: reached Stage 2 | 100.0% [100.0% to 100.0%] | 94.5% [92.2% to 96.6%] | -5.5 [-7.8 to -3.4] | 3768 / 8282 | real decrease |
| casual: median h to Stage 2 | 2.7 [2.4 to 2.8] | 2.9 [2.7 to 3.0] | +0.2 [+0.1 to +0.3] | 3768 / 7803 | real increase |
| casual: Stage 2 time as a multiple of Fighter | 1.26 [1.15 to 1.36] | 1.46 [1.39 to 1.52] | +0.21 [+0.11 to +0.26] | 3768 / 7803 | real increase |
| casual aiming for enlightened: median h to Stage 2 | 2.6 [2.1 to 3.1] | 2.5 [2.1 to 2.9] | -0.0 [-0.2 to +0.1] | 1257 / 1675 | no clear effect |
| casual aiming for noble: median h to Stage 2 | 2.9 [2.5 to 3.7] | 3.5 [2.9 to 4.0] | +0.4 [+0.2 to +0.7] | 1253 / 1689 | real increase |
| all: share of lives ending in Stages 3 to 5 | 56.5% [55.9% to 58.2%] | 50.6% [49.6% to 51.4%] | -6.3 [-7.7 to -4.9] | 42328 / 157490 | real decrease |
| all: reached Stage 3 | 57.1% [56.3% to 58.8%] | 50.6% [49.7% to 51.4%] | -6.8 [-8.2 to -5.2] | 42328 / 157490 | real decrease |
| all: reached Stage 4 | 36.3% [34.6% to 38.9%] | 19.4% [18.9% to 20.1%] | -16.8 [-18.8 to -15.0] | 42328 / 157490 | real decrease |
| all: reached Stage 5 | 16.3% [15.1% to 17.9%] | 7.2% [6.7% to 7.5%] | -9.0 [-10.6 to -7.7] | 42328 / 157490 | real decrease |
| all: median imprints per life | 4.0 [4.0 to 4.0] | 4.0 [4.0 to 4.0] | +0.0 [+0.0 to +0.0] | 42328 / 157490 | no clear effect |
| all: median skills per life | 11.0 [11.0 to 11.0] | 8.0 [8.0 to 8.0] | -3.0 [-3.0 to -3.0] | 42328 / 157490 | real decrease |
| lives per seed | 2126.5 [2018.7 to 2204.8] | 7901.0 [7727.1 to 8020.8] | +5766.5 [+5554.3 to +5916.1] | 42328 / 157490 | real increase |
