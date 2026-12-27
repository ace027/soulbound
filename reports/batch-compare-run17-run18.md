# Paired comparison: run 17 to run 18

The same 20 seeds (1 to 20) were run on both code versions. For each metric the difference (run 18 minus run 17) is taken seed by seed, and shown as the median across seeds with its 90% range (5th to 95th percentile). An effect is called real only when that range does not cross zero; otherwise the verdict is "no clear effect". A seed where the metric is undefined in either version (for example no Explorer reached Stage 2) is left out of that metric's pairs, and the number of pairs is shown. A row computed from fewer than 100 lives across a batch, in either version, is marked "too few lives" and not read; the lives behind each statistic are shown.

| Metric | run 17 median [90% range] | run 18 median [90% range] | Difference, run 18 minus run 17 [90% range] | Pairs | Lives behind it (run 17 / run 18) | Verdict |
|---|---|---|---|---|---|---|
| share_stage2_by5h | 74.1% [73.6% to 74.4%] | 76.0% [75.6% to 76.4%] | +0.020 [+0.018 to +0.024] | 20 | 277295 / 275186 | real increase |
| share_stage2_by10h | 82.6% [82.2% to 83.1%] | 83.3% [83.1% to 83.9%] | +0.007 [+0.005 to +0.009] | 20 | 277295 / 275186 | real increase |
| share_stage2_by20h | 84.9% [84.6% to 85.3%] | 85.7% [85.5% to 86.3%] | +0.009 [+0.007 to +0.010] | 20 | 277295 / 275186 | real increase |
| share_stage2_by40h | 84.9% [84.6% to 85.3%] | 85.7% [85.5% to 86.3%] | +0.009 [+0.007 to +0.010] | 20 | 277295 / 275186 | real increase |
| share_stage3_by5h | 30.0% [29.1% to 30.9%] | 30.0% [29.3% to 30.9%] | +0.001 [-0.001 to +0.003] | 20 | 277295 / 275186 | no clear effect |
| share_stage3_by10h | 43.2% [42.6% to 44.1%] | 45.1% [44.4% to 46.0%] | +0.019 [+0.016 to +0.022] | 20 | 277295 / 275186 | real increase |
| share_stage3_by20h | 50.6% [49.9% to 51.3%] | 53.2% [52.5% to 53.9%] | +0.025 [+0.023 to +0.028] | 20 | 277295 / 275186 | real increase |
| share_stage3_by40h | 50.8% [50.1% to 51.5%] | 53.4% [52.6% to 54.1%] | +0.025 [+0.023 to +0.028] | 20 | 277295 / 275186 | real increase |
| share_stage4_by5h | 1.7% [1.4% to 1.8%] | 1.6% [1.3% to 1.7%] | -0.001 [-0.001 to -0.000] | 20 | 277295 / 275186 | real decrease |
| share_stage4_by10h | 6.7% [6.3% to 7.1%] | 6.6% [6.3% to 7.0%] | -0.001 [-0.002 to +0.001] | 20 | 277295 / 275186 | no clear effect |
| share_stage4_by20h | 14.0% [13.5% to 14.5%] | 14.3% [13.9% to 14.7%] | +0.003 [-0.001 to +0.004] | 20 | 277295 / 275186 | no clear effect |
| share_stage4_by40h | 15.3% [14.8% to 15.7%] | 15.7% [15.4% to 16.1%] | +0.004 [+0.001 to +0.007] | 20 | 277295 / 275186 | real increase |
| share_stage5_by5h | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 277295 / 275186 | no clear effect |
| share_stage5_by10h | 1.8% [1.6% to 2.0%] | 1.8% [1.6% to 2.1%] | +0.000 [+0.000 to +0.000] | 20 | 277295 / 275186 | real increase |
| share_stage5_by20h | 4.2% [4.0% to 4.4%] | 4.2% [4.0% to 4.4%] | +0.000 [+0.000 to +0.000] | 20 | 277295 / 275186 | real increase |
| share_stage5_by40h | 4.7% [4.5% to 5.0%] | 4.7% [4.5% to 4.9%] | -0.001 [-0.001 to -0.000] | 20 | 277295 / 275186 | real decrease |
| fighter: reached Stage 2 | 78.2% [77.7% to 79.0%] | 78.2% [77.7% to 79.0%] | +0.000 [+0.000 to +0.000] | 20 | 153065 / 153065 | no clear effect |
| fighter: median h to Stage 2 | 1.9 [1.9 to 2.0] | 1.9 [1.9 to 2.0] | +0.0 [+0.0 to +0.0] | 20 | 119758 / 119758 | no clear effect |
| fighter: Stage 2 by 5 h | 73.8% [73.4% to 74.7%] | 73.8% [73.4% to 74.7%] | +0.000 [+0.000 to +0.000] | 20 | 153065 / 153065 | no clear effect |
| fighter: Stage 2 by 10 h | 77.0% [76.6% to 77.8%] | 77.0% [76.6% to 77.8%] | +0.000 [+0.000 to +0.000] | 20 | 153065 / 153065 | no clear effect |
| fighter: Stage 2 by 20 h | 78.2% [77.7% to 79.0%] | 78.2% [77.7% to 79.0%] | +0.000 [+0.000 to +0.000] | 20 | 153065 / 153065 | no clear effect |
| fighter: Stage 2 by 40 h | 78.2% [77.7% to 79.0%] | 78.2% [77.7% to 79.0%] | +0.000 [+0.000 to +0.000] | 20 | 153065 / 153065 | no clear effect |
| fighter: share of lives that died | 39.4% [38.6% to 40.2%] | 39.4% [38.6% to 40.2%] | +0.000 [+0.000 to +0.000] | 20 | 153065 / 153065 | no clear effect |
| fighter: median life h | 15.2 [15.0 to 15.4] | 15.2 [15.0 to 15.4] | +0.0 [+0.0 to +0.0] | 20 | 153065 / 153065 | no clear effect |
| fighter: median life h (died) | 3.7 [3.6 to 3.8] | 3.7 [3.6 to 3.8] | +0.0 [+0.0 to +0.0] | 20 | 60327 / 60327 | no clear effect |
| explorer: reached Stage 2 | 94.8% [94.4% to 95.6%] | 94.8% [94.4% to 95.6%] | +0.000 [+0.000 to +0.000] | 20 | 55420 / 55420 | no clear effect |
| explorer: median h to Stage 2 | 2.4 [2.3 to 2.4] | 2.4 [2.3 to 2.4] | +0.0 [+0.0 to +0.0] | 20 | 52598 / 52598 | no clear effect |
| explorer: Stage 2 median vs Fighter | 1.21× [1.18× to 1.22×] | 1.21× [1.18× to 1.22×] | +0.000 [+0.000 to +0.000] | 20 | 52598 / 52598 | no clear effect |
| explorer: Stage 2 by 5 h | 82.4% [81.2% to 84.0%] | 82.4% [81.2% to 84.0%] | +0.000 [+0.000 to +0.000] | 20 | 55420 / 55420 | no clear effect |
| explorer: Stage 2 by 10 h | 91.6% [91.1% to 92.1%] | 91.6% [91.1% to 92.1%] | +0.000 [+0.000 to +0.000] | 20 | 55420 / 55420 | no clear effect |
| explorer: Stage 2 by 20 h | 94.8% [94.4% to 95.6%] | 94.8% [94.4% to 95.6%] | +0.000 [+0.000 to +0.000] | 20 | 55420 / 55420 | no clear effect |
| explorer: Stage 2 by 40 h | 94.8% [94.4% to 95.6%] | 94.8% [94.4% to 95.6%] | +0.000 [+0.000 to +0.000] | 20 | 55420 / 55420 | no clear effect |
| explorer: share of lives that died | 7.0% [6.2% to 7.5%] | 7.0% [6.2% to 7.5%] | +0.000 [+0.000 to +0.000] | 20 | 55420 / 55420 | no clear effect |
| explorer: median life h | 19.4 [19.3 to 19.7] | 19.4 [19.3 to 19.7] | +0.0 [+0.0 to +0.0] | 20 | 55420 / 55420 | no clear effect |
| explorer: median life h (died) | 5.3 [4.4 to 6.0] | 5.3 [4.4 to 6.0] | +0.0 [+0.0 to +0.0] | 20 | 3862 / 3862 | no clear effect |
| crafter: reached Stage 2 | 87.7% [86.4% to 88.8%] | 95.8% [95.1% to 96.5%] | +0.083 [+0.066 to +0.091] | 20 | 33350 / 31241 | real increase |
| crafter: median h to Stage 2 | 3.8 [3.6 to 3.9] | 3.2 [3.1 to 3.3] | -0.6 [-0.7 to -0.4] | 20 | 29233 / 29904 | real decrease |
| crafter: Stage 2 median vs Fighter | 1.95× [1.87× to 2.02×] | 1.64× [1.59× to 1.70×] | -0.306 [-0.363 to -0.227] | 20 | 29233 / 29904 | real decrease |
| crafter: Stage 2 by 5 h | 57.7% [54.6% to 58.7%] | 74.1% [72.7% to 76.4%] | +0.166 [+0.148 to +0.192] | 20 | 33350 / 31241 | real increase |
| crafter: Stage 2 by 10 h | 84.5% [82.6% to 85.6%] | 90.7% [90.2% to 91.8%] | +0.067 [+0.048 to +0.082] | 20 | 33350 / 31241 | real increase |
| crafter: Stage 2 by 20 h | 87.7% [86.4% to 88.8%] | 95.8% [95.1% to 96.5%] | +0.083 [+0.066 to +0.091] | 20 | 33350 / 31241 | real increase |
| crafter: Stage 2 by 40 h | 87.7% [86.4% to 88.8%] | 95.8% [95.1% to 96.5%] | +0.083 [+0.066 to +0.091] | 20 | 33350 / 31241 | real increase |
| crafter: share of lives that died | 2.5% [1.9% to 2.9%] | 1.9% [1.3% to 2.4%] | -0.005 [-0.014 to +0.002] | 20 | 33350 / 31241 | no clear effect |
| crafter: median life h | 20.8 [20.6 to 21.1] | 22.4 [22.0 to 22.7] | +1.6 [+1.3 to +1.9] | 20 | 33350 / 31241 | real increase |
| crafter: median life h (died) | 11.3 [9.5 to 12.9] | 11.7 [8.7 to 15.9] | +0.5 [-3.1 to +6.3] | 20 | 829 / 609 | no clear effect |
| peaceful: reached Stage 2 | 94.4% [93.7% to 95.5%] | 94.4% [93.7% to 95.5%] | +0.000 [+0.000 to +0.000] | 20 | 17816 / 17816 | no clear effect |
| peaceful: median h to Stage 2 | 3.4 [3.2 to 3.5] | 3.4 [3.2 to 3.5] | +0.0 [+0.0 to +0.0] | 20 | 16837 / 16837 | no clear effect |
| peaceful: Stage 2 median vs Fighter | 1.72× [1.67× to 1.80×] | 1.72× [1.67× to 1.80×] | +0.000 [+0.000 to +0.000] | 20 | 16837 / 16837 | no clear effect |
| peaceful: Stage 2 by 5 h | 67.3% [64.3% to 68.8%] | 67.3% [64.3% to 68.8%] | +0.000 [+0.000 to +0.000] | 20 | 17816 / 17816 | no clear effect |
| peaceful: Stage 2 by 10 h | 86.3% [84.5% to 87.7%] | 86.3% [84.5% to 87.7%] | +0.000 [+0.000 to +0.000] | 20 | 17816 / 17816 | no clear effect |
| peaceful: Stage 2 by 20 h | 94.4% [93.7% to 95.5%] | 94.4% [93.7% to 95.5%] | +0.000 [+0.000 to +0.000] | 20 | 17816 / 17816 | no clear effect |
| peaceful: Stage 2 by 40 h | 94.4% [93.7% to 95.5%] | 94.4% [93.7% to 95.5%] | +0.000 [+0.000 to +0.000] | 20 | 17816 / 17816 | no clear effect |
| peaceful: share of lives that died | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 17816 / 17816 | no clear effect |
| peaceful: median life h | 22.1 [21.8 to 22.5] | 22.1 [21.8 to 22.5] | +0.0 [+0.0 to +0.0] | 20 | 17816 / 17816 | no clear effect |
| peaceful: median life h (died) | too few lives | | | | 0 / 0 | too few lives |
| casual: reached Stage 2 | 96.7% [95.8% to 97.2%] | 96.7% [95.8% to 97.2%] | +0.000 [+0.000 to +0.000] | 20 | 17644 / 17644 | no clear effect |
| casual: median h to Stage 2 | 2.9 [2.8 to 2.9] | 2.9 [2.8 to 2.9] | +0.0 [+0.0 to +0.0] | 20 | 17034 / 17034 | no clear effect |
| casual: Stage 2 median vs Fighter | 1.47× [1.44× to 1.51×] | 1.47× [1.44× to 1.51×] | +0.000 [+0.000 to +0.000] | 20 | 17034 / 17034 | no clear effect |
| casual: Stage 2 by 5 h | 87.3% [86.1% to 88.7%] | 87.3% [86.1% to 88.7%] | +0.000 [+0.000 to +0.000] | 20 | 17644 / 17644 | no clear effect |
| casual: Stage 2 by 10 h | 95.9% [94.8% to 96.5%] | 95.9% [94.8% to 96.5%] | +0.000 [+0.000 to +0.000] | 20 | 17644 / 17644 | no clear effect |
| casual: Stage 2 by 20 h | 96.7% [95.8% to 97.2%] | 96.7% [95.8% to 97.2%] | +0.000 [+0.000 to +0.000] | 20 | 17644 / 17644 | no clear effect |
| casual: Stage 2 by 40 h | 96.7% [95.8% to 97.2%] | 96.7% [95.8% to 97.2%] | +0.000 [+0.000 to +0.000] | 20 | 17644 / 17644 | no clear effect |
| casual: share of lives that died | 0.3% [0.0% to 0.6%] | 0.3% [0.0% to 0.6%] | +0.000 [+0.000 to +0.000] | 20 | 17644 / 17644 | no clear effect |
| casual: median life h | 19.1 [18.8 to 19.5] | 19.1 [18.8 to 19.5] | +0.0 [+0.0 to +0.0] | 20 | 17644 / 17644 | no clear effect |
| casual: median life h (died) | too few lives | | | | 61 / 61 | too few lives |
| human: reached Stage 2 | 95.9% [95.4% to 96.2%] | 96.0% [95.4% to 96.3%] | +0.001 [-0.000 to +0.002] | 20 | 101624 / 101442 | no clear effect |
| human: reached Stage 3 | 47.4% [46.5% to 48.4%] | 52.1% [51.0% to 53.3%] | +0.047 [+0.043 to +0.052] | 20 | 101624 / 101442 | real increase |
| human: reached Stage 4 | 26.3% [25.3% to 27.5%] | 27.7% [26.7% to 28.7%] | +0.013 [+0.011 to +0.018] | 20 | 101624 / 101442 | real increase |
| human: median h to Stage 2 | 2.5 [2.5 to 2.6] | 2.5 [2.4 to 2.5] | -0.1 [-0.1 to -0.0] | 20 | 97459 / 97343 | real decrease |
| slime: reached Stage 2 | 82.7% [82.0% to 84.0%] | 85.7% [84.9% to 86.5%] | +0.029 [+0.025 to +0.034] | 20 | 78131 / 77204 | real increase |
| slime: reached Stage 3 | 29.3% [28.2% to 30.6%] | 32.2% [30.7% to 33.1%] | +0.027 [+0.020 to +0.033] | 20 | 78131 / 77204 | real increase |
| slime: reached Stage 4 | 0.0% [0.0% to 0.1%] | 0.0% [0.0% to 0.1%] | +0.000 [+0.000 to +0.000] | 20 | 78131 / 77204 | no clear effect |
| slime: median h to Stage 2 | 1.9 [1.9 to 2.0] | 1.9 [1.9 to 2.0] | +0.0 [-0.0 to +0.0] | 20 | 64759 / 66234 | no clear effect |
| mycelium: reached Stage 2 | 75.0% [74.3% to 76.3%] | 75.2% [74.2% to 76.3%] | +0.001 [-0.002 to +0.004] | 20 | 97540 / 96540 | no clear effect |
| mycelium: reached Stage 3 | 71.7% [70.8% to 73.0%] | 71.7% [70.9% to 73.1%] | +0.001 [-0.002 to +0.004] | 20 | 97540 / 96540 | no clear effect |
| mycelium: reached Stage 4 | 16.1% [15.1% to 16.9%] | 15.7% [15.0% to 16.6%] | -0.004 [-0.011 to +0.001] | 20 | 97540 / 96540 | no clear effect |
| mycelium: median h to Stage 2 | 2.1 [2.1 to 2.1] | 2.1 [2.1 to 2.2] | +0.0 [+0.0 to +0.0] | 20 | 73242 / 72554 | real increase |
| human: progression vs race average | -2.4% [-3.0% to -1.6%] | -2.6% [-3.2% to -2.0%] | -0.003 [-0.006 to +0.000] | 20 | 101624 / 101442 | no clear effect |
| slime: progression vs race average | -8.8% [-9.4% to -8.1%] | -8.0% [-8.7% to -7.4%] | +0.008 [+0.003 to +0.013] | 20 | 78131 / 77204 | real increase |
| mycelium: progression vs race average | +11.1% [+10.6% to +11.8%] | +10.7% [+10.3% to +11.2%] | -0.005 [-0.009 to -0.000] | 20 | 97540 / 96540 | real decrease |
| life: median h, all lives | 17.6 [17.5 to 17.7] | 17.8 [17.6 to 17.8] | +0.1 [+0.1 to +0.1] | 20 | 277295 / 275186 | real increase |
| life: median h, lives that died | 3.8 [3.8 to 3.9] | 3.8 [3.8 to 3.9] | -0.0 [-0.0 to +0.0] | 20 | 65079 / 64859 | no clear effect |
| life: share between 6 and 25 h | 67.5% [67.1% to 68.3%] | 66.5% [66.0% to 67.2%] | -0.011 [-0.013 to -0.009] | 20 | 277295 / 275186 | real decrease |
| life: share that died | 23.4% [22.9% to 24.1%] | 23.5% [23.1% to 24.0%] | +0.001 [-0.000 to +0.002] | 20 | 277295 / 275186 | no clear effect |
| life: share that passed at a shrine | 69.4% [68.8% to 69.8%] | 69.2% [68.7% to 69.7%] | -0.002 [-0.003 to -0.000] | 20 | 277295 / 275186 | real decrease |
| deaths: share of lives, combat | 21.7% [21.1% to 22.1%] | 21.7% [21.2% to 22.2%] | +0.001 [-0.000 to +0.002] | 20 | 277295 / 275186 | no clear effect |
| deaths: share of lives, hazard | 1.8% [1.6% to 2.0%] | 1.8% [1.7% to 2.0%] | +0.000 [-0.000 to +0.000] | 20 | 277295 / 275186 | no clear effect |
| where lives end: share in Stages 3 to 5 | 50.8% [50.1% to 51.5%] | 53.4% [52.6% to 54.0%] | +0.025 [+0.023 to +0.028] | 20 | 277295 / 275186 | real increase |
| skills per life (median) | 7.0 [7.0 to 7.0] | 7.0 [7.0 to 7.0] | +0.0 [+0.0 to +0.0] | 20 | 277295 / 275186 | no clear effect |
| imprints per life (median) | 3.0 [3.0 to 3.0] | 3.0 [3.0 to 3.0] | +0.0 [+0.0 to +0.0] | 20 | 277295 / 275186 | no clear effect |
| lives per seed | 13863.5 [13785.4 to 13962.6] | 13756.0 [13687.6 to 13850.5] | -106.0 [-120.5 to -90.9] | 20 | 277295 / 275186 | real decrease |

Differences in shares are in fractions (0.05 = 5 percentage points); differences in hours are in hours.
