# Paired comparison: run 18 to run 19

The same 20 seeds (1 to 20) were run on both code versions. For each metric the difference (run 19 minus run 18) is taken seed by seed, and shown as the median across seeds with its 90% range (5th to 95th percentile). An effect is called real only when that range does not cross zero; otherwise the verdict is "no clear effect". A seed where the metric is undefined in either version (for example no Explorer reached Stage 2) is left out of that metric's pairs, and the number of pairs is shown. A row computed from fewer than 100 lives across a batch, in either version, is marked "too few lives" and not read; the lives behind each statistic are shown.

| Metric | run 18 median [90% range] | run 19 median [90% range] | Difference, run 19 minus run 18 [90% range] | Pairs | Lives behind it (run 18 / run 19) | Verdict |
|---|---|---|---|---|---|---|
| share_stage2_by5h | 76.0% [75.6% to 76.4%] | 76.2% [75.6% to 76.8%] | +0.001 [-0.005 to +0.005] | 20 | 275186 / 277581 | no clear effect |
| share_stage2_by10h | 83.3% [83.1% to 83.9%] | 83.3% [82.9% to 83.8%] | -0.000 [-0.005 to +0.005] | 20 | 275186 / 277581 | no clear effect |
| share_stage2_by20h | 85.7% [85.5% to 86.3%] | 85.7% [85.5% to 86.1%] | -0.000 [-0.006 to +0.004] | 20 | 275186 / 277581 | no clear effect |
| share_stage2_by40h | 85.7% [85.5% to 86.3%] | 85.7% [85.5% to 86.1%] | -0.000 [-0.006 to +0.004] | 20 | 275186 / 277581 | no clear effect |
| share_stage3_by5h | 30.0% [29.3% to 30.9%] | 29.9% [29.3% to 30.7%] | -0.003 [-0.010 to +0.006] | 20 | 275186 / 277581 | no clear effect |
| share_stage3_by10h | 45.1% [44.4% to 46.0%] | 44.7% [44.1% to 45.9%] | -0.003 [-0.013 to +0.009] | 20 | 275186 / 277581 | no clear effect |
| share_stage3_by20h | 53.2% [52.5% to 53.9%] | 52.9% [52.3% to 53.8%] | -0.002 [-0.011 to +0.007] | 20 | 275186 / 277581 | no clear effect |
| share_stage3_by40h | 53.4% [52.6% to 54.1%] | 53.1% [52.5% to 54.0%] | -0.002 [-0.012 to +0.008] | 20 | 275186 / 277581 | no clear effect |
| share_stage4_by5h | 1.6% [1.3% to 1.7%] | 1.6% [1.3% to 1.7%] | -0.000 [-0.002 to +0.003] | 20 | 275186 / 277581 | no clear effect |
| share_stage4_by10h | 6.6% [6.3% to 7.0%] | 6.5% [6.1% to 6.8%] | -0.001 [-0.005 to +0.003] | 20 | 275186 / 277581 | no clear effect |
| share_stage4_by20h | 14.3% [13.9% to 14.7%] | 14.2% [13.7% to 14.9%] | -0.000 [-0.005 to +0.004] | 20 | 275186 / 277581 | no clear effect |
| share_stage4_by40h | 15.7% [15.4% to 16.1%] | 15.7% [15.2% to 16.5%] | -0.001 [-0.004 to +0.007] | 20 | 275186 / 277581 | no clear effect |
| share_stage5_by5h | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [-0.000 to +0.000] | 20 | 275186 / 277581 | no clear effect |
| share_stage5_by10h | 1.8% [1.6% to 2.1%] | 1.8% [1.7% to 1.9%] | -0.001 [-0.003 to +0.003] | 20 | 275186 / 277581 | no clear effect |
| share_stage5_by20h | 4.2% [4.0% to 4.4%] | 4.1% [3.8% to 4.4%] | -0.001 [-0.005 to +0.002] | 20 | 275186 / 277581 | no clear effect |
| share_stage5_by40h | 4.7% [4.5% to 4.9%] | 4.6% [4.3% to 5.0%] | -0.001 [-0.005 to +0.003] | 20 | 275186 / 277581 | no clear effect |
| fighter: reached Stage 2 | 78.2% [77.7% to 79.0%] | 78.4% [77.7% to 79.0%] | +0.001 [-0.007 to +0.009] | 20 | 153065 / 155053 | no clear effect |
| fighter: median h to Stage 2 | 1.9 [1.9 to 2.0] | 1.9 [1.9 to 2.0] | +0.0 [-0.0 to +0.0] | 20 | 119758 / 121562 | no clear effect |
| fighter: Stage 2 by 5 h | 73.8% [73.4% to 74.7%] | 74.1% [73.3% to 74.8%] | +0.002 [-0.004 to +0.011] | 20 | 153065 / 155053 | no clear effect |
| fighter: Stage 2 by 10 h | 77.0% [76.6% to 77.8%] | 77.3% [76.7% to 78.0%] | +0.002 [-0.006 to +0.008] | 20 | 153065 / 155053 | no clear effect |
| fighter: Stage 2 by 20 h | 78.2% [77.7% to 79.0%] | 78.4% [77.7% to 79.0%] | +0.001 [-0.007 to +0.009] | 20 | 153065 / 155053 | no clear effect |
| fighter: Stage 2 by 40 h | 78.2% [77.7% to 79.0%] | 78.4% [77.7% to 79.0%] | +0.001 [-0.007 to +0.009] | 20 | 153065 / 155053 | no clear effect |
| fighter: share of lives that died | 39.4% [38.6% to 40.2%] | 41.5% [40.7% to 42.3%] | +0.022 [+0.008 to +0.030] | 20 | 153065 / 155053 | real increase |
| fighter: median life h | 15.2 [15.0 to 15.4] | 15.0 [14.9 to 15.1] | -0.2 [-0.4 to +0.0] | 20 | 153065 / 155053 | no clear effect |
| fighter: median life h (died) | 3.7 [3.6 to 3.8] | 4.0 [3.9 to 4.2] | +0.3 [+0.1 to +0.4] | 20 | 60327 / 64418 | real increase |
| explorer: reached Stage 2 | 94.8% [94.4% to 95.6%] | 94.9% [94.2% to 95.6%] | +0.001 [-0.008 to +0.008] | 20 | 55420 / 55578 | no clear effect |
| explorer: median h to Stage 2 | 2.4 [2.3 to 2.4] | 2.4 [2.3 to 2.4] | +0.0 [-0.0 to +0.0] | 20 | 52598 / 52746 | no clear effect |
| explorer: Stage 2 median vs Fighter | 1.21× [1.18× to 1.22×] | 1.21× [1.19× to 1.23×] | +0.008 [-0.012 to +0.023] | 20 | 52598 / 52746 | no clear effect |
| explorer: Stage 2 by 5 h | 82.4% [81.2% to 84.0%] | 82.6% [81.9% to 83.6%] | +0.002 [-0.010 to +0.012] | 20 | 55420 / 55578 | no clear effect |
| explorer: Stage 2 by 10 h | 91.6% [91.1% to 92.1%] | 91.6% [90.6% to 92.3%] | -0.002 [-0.010 to +0.008] | 20 | 55420 / 55578 | no clear effect |
| explorer: Stage 2 by 20 h | 94.8% [94.4% to 95.6%] | 94.9% [94.2% to 95.6%] | +0.001 [-0.008 to +0.008] | 20 | 55420 / 55578 | no clear effect |
| explorer: Stage 2 by 40 h | 94.8% [94.4% to 95.6%] | 94.9% [94.2% to 95.6%] | +0.001 [-0.008 to +0.008] | 20 | 55420 / 55578 | no clear effect |
| explorer: share of lives that died | 7.0% [6.2% to 7.5%] | 8.6% [7.8% to 9.4%] | +0.015 [+0.007 to +0.022] | 20 | 55420 / 55578 | real increase |
| explorer: median life h | 19.4 [19.3 to 19.7] | 19.4 [19.2 to 19.7] | -0.1 [-0.3 to +0.2] | 20 | 55420 / 55578 | no clear effect |
| explorer: median life h (died) | 5.3 [4.4 to 6.0] | 6.6 [5.4 to 7.5] | +1.2 [-0.5 to +2.8] | 20 | 3862 / 4752 | no clear effect |
| crafter: reached Stage 2 | 95.8% [95.1% to 96.5%] | 95.3% [94.5% to 96.0%] | -0.004 [-0.015 to +0.007] | 20 | 31241 / 31325 | no clear effect |
| crafter: median h to Stage 2 | 3.2 [3.1 to 3.3] | 3.3 [3.2 to 3.3] | +0.0 [-0.0 to +0.2] | 20 | 29904 / 29868 | no clear effect |
| crafter: Stage 2 median vs Fighter | 1.64× [1.59× to 1.70×] | 1.67× [1.61× to 1.71×] | +0.024 [-0.021 to +0.107] | 20 | 29904 / 29868 | no clear effect |
| crafter: Stage 2 by 5 h | 74.1% [72.7% to 76.4%] | 73.6% [72.4% to 75.3%] | -0.004 [-0.026 to +0.008] | 20 | 31241 / 31325 | no clear effect |
| crafter: Stage 2 by 10 h | 90.7% [90.2% to 91.8%] | 90.7% [89.6% to 91.3%] | -0.002 [-0.018 to +0.008] | 20 | 31241 / 31325 | no clear effect |
| crafter: Stage 2 by 20 h | 95.8% [95.1% to 96.5%] | 95.3% [94.5% to 96.0%] | -0.004 [-0.015 to +0.007] | 20 | 31241 / 31325 | no clear effect |
| crafter: Stage 2 by 40 h | 95.8% [95.1% to 96.5%] | 95.3% [94.5% to 96.0%] | -0.004 [-0.015 to +0.007] | 20 | 31241 / 31325 | no clear effect |
| crafter: share of lives that died | 1.9% [1.3% to 2.4%] | 3.0% [2.3% to 3.9%] | +0.010 [+0.001 to +0.018] | 20 | 31241 / 31325 | real increase |
| crafter: median life h | 22.4 [22.0 to 22.7] | 22.3 [22.1 to 22.7] | +0.0 [-0.3 to +0.3] | 20 | 31241 / 31325 | no clear effect |
| crafter: median life h (died) | 11.7 [8.7 to 15.9] | 12.0 [9.8 to 13.6] | +0.3 [-2.7 to +2.8] | 20 | 609 / 952 | no clear effect |
| peaceful: reached Stage 2 | 94.4% [93.7% to 95.5%] | 93.9% [92.6% to 95.3%] | -0.012 [-0.016 to +0.011] | 20 | 17816 / 17886 | no clear effect |
| peaceful: median h to Stage 2 | 3.4 [3.2 to 3.5] | 3.4 [3.2 to 3.5] | -0.0 [-0.1 to +0.1] | 20 | 16837 / 16796 | no clear effect |
| peaceful: Stage 2 median vs Fighter | 1.72× [1.67× to 1.80×] | 1.73× [1.62× to 1.82×] | -0.011 [-0.057 to +0.070] | 20 | 16837 / 16796 | no clear effect |
| peaceful: Stage 2 by 5 h | 67.3% [64.3% to 68.8%] | 66.9% [64.1% to 69.5%] | -0.003 [-0.025 to +0.027] | 20 | 17816 / 17886 | no clear effect |
| peaceful: Stage 2 by 10 h | 86.3% [84.5% to 87.7%] | 86.2% [83.0% to 87.3%] | -0.006 [-0.023 to +0.015] | 20 | 17816 / 17886 | no clear effect |
| peaceful: Stage 2 by 20 h | 94.4% [93.7% to 95.5%] | 93.9% [92.6% to 95.3%] | -0.012 [-0.016 to +0.011] | 20 | 17816 / 17886 | no clear effect |
| peaceful: Stage 2 by 40 h | 94.4% [93.7% to 95.5%] | 93.9% [92.6% to 95.3%] | -0.012 [-0.016 to +0.011] | 20 | 17816 / 17886 | no clear effect |
| peaceful: share of lives that died | 0.0% [0.0% to 0.0%] | 1.0% [0.4% to 1.2%] | +0.010 [+0.004 to +0.012] | 20 | 17816 / 17886 | real increase |
| peaceful: median life h | 22.1 [21.8 to 22.5] | 22.1 [21.9 to 22.7] | +0.0 [-0.3 to +0.3] | 20 | 17816 / 17886 | no clear effect |
| peaceful: median life h (died) | too few lives | | | | 0 / 171 | too few lives |
| casual: reached Stage 2 | 96.7% [95.8% to 97.2%] | 96.5% [95.5% to 97.2%] | -0.001 [-0.011 to +0.006] | 20 | 17644 / 17739 | no clear effect |
| casual: median h to Stage 2 | 2.9 [2.8 to 2.9] | 2.9 [2.8 to 2.9] | +0.0 [-0.1 to +0.1] | 20 | 17034 / 17103 | no clear effect |
| casual: Stage 2 median vs Fighter | 1.47× [1.44× to 1.51×] | 1.47× [1.44× to 1.51×] | +0.010 [-0.035 to +0.026] | 20 | 17034 / 17103 | no clear effect |
| casual: Stage 2 by 5 h | 87.3% [86.1% to 88.7%] | 87.6% [86.0% to 88.7%] | +0.000 [-0.014 to +0.009] | 20 | 17644 / 17739 | no clear effect |
| casual: Stage 2 by 10 h | 95.9% [94.8% to 96.5%] | 95.9% [94.5% to 96.4%] | -0.000 [-0.009 to +0.008] | 20 | 17644 / 17739 | no clear effect |
| casual: Stage 2 by 20 h | 96.7% [95.8% to 97.2%] | 96.5% [95.5% to 97.2%] | -0.001 [-0.011 to +0.006] | 20 | 17644 / 17739 | no clear effect |
| casual: Stage 2 by 40 h | 96.7% [95.8% to 97.2%] | 96.5% [95.5% to 97.2%] | -0.001 [-0.011 to +0.006] | 20 | 17644 / 17739 | no clear effect |
| casual: share of lives that died | 0.3% [0.0% to 0.6%] | 1.0% [0.5% to 1.3%] | +0.006 [+0.002 to +0.009] | 20 | 17644 / 17739 | real increase |
| casual: median life h | 19.1 [18.8 to 19.5] | 19.1 [18.6 to 19.4] | -0.1 [-0.3 to +0.2] | 20 | 17644 / 17739 | no clear effect |
| casual: median life h (died) | too few lives | | | | 61 / 168 | too few lives |
| human: reached Stage 2 | 96.0% [95.4% to 96.3%] | 96.1% [95.5% to 96.4%] | +0.000 [-0.006 to +0.009] | 20 | 101442 / 102393 | no clear effect |
| human: reached Stage 3 | 52.1% [51.0% to 53.3%] | 52.9% [51.6% to 53.7%] | +0.004 [-0.006 to +0.019] | 20 | 101442 / 102393 | no clear effect |
| human: reached Stage 4 | 27.7% [26.7% to 28.7%] | 27.8% [26.4% to 29.0%] | -0.000 [-0.013 to +0.017] | 20 | 101442 / 102393 | no clear effect |
| human: median h to Stage 2 | 2.5 [2.4 to 2.5] | 2.5 [2.4 to 2.5] | +0.0 [-0.0 to +0.1] | 20 | 97343 / 98357 | no clear effect |
| slime: reached Stage 2 | 85.7% [84.9% to 86.5%] | 85.6% [85.0% to 86.2%] | -0.001 [-0.013 to +0.013] | 20 | 77204 / 78306 | no clear effect |
| slime: reached Stage 3 | 32.2% [30.7% to 33.1%] | 31.2% [30.7% to 32.0%] | -0.009 [-0.019 to +0.002] | 20 | 77204 / 78306 | no clear effect |
| slime: reached Stage 4 | 0.0% [0.0% to 0.1%] | 0.0% [0.0% to 0.0%] | +0.000 [-0.001 to +0.000] | 20 | 77204 / 78306 | no clear effect |
| slime: median h to Stage 2 | 1.9 [1.9 to 2.0] | 1.9 [1.9 to 2.0] | -0.0 [-0.0 to +0.0] | 20 | 66234 / 67036 | no clear effect |
| mycelium: reached Stage 2 | 75.2% [74.2% to 76.3%] | 75.0% [74.0% to 75.9%] | -0.001 [-0.016 to +0.013] | 20 | 96540 / 96882 | no clear effect |
| mycelium: reached Stage 3 | 71.7% [70.9% to 73.1%] | 71.5% [70.4% to 72.8%] | -0.004 [-0.014 to +0.009] | 20 | 96540 / 96882 | no clear effect |
| mycelium: reached Stage 4 | 15.7% [15.0% to 16.6%] | 15.7% [15.0% to 16.4%] | -0.001 [-0.006 to +0.008] | 20 | 96540 / 96882 | no clear effect |
| mycelium: median h to Stage 2 | 2.1 [2.1 to 2.2] | 2.1 [2.1 to 2.2] | +0.0 [-0.0 to +0.1] | 20 | 72554 / 72682 | no clear effect |
| human: progression vs race average | -2.6% [-3.2% to -2.0%] | -2.7% [-3.4% to -2.0%] | +0.000 [-0.015 to +0.005] | 20 | 101442 / 102393 | no clear effect |
| slime: progression vs race average | -8.0% [-8.7% to -7.4%] | -8.1% [-9.0% to -7.0%] | -0.002 [-0.008 to +0.009] | 20 | 77204 / 78306 | no clear effect |
| mycelium: progression vs race average | +10.7% [+10.3% to +11.2%] | +10.8% [+10.2% to +11.3%] | +0.001 [-0.008 to +0.008] | 20 | 96540 / 96882 | no clear effect |
| life: median h, all lives | 17.8 [17.6 to 17.8] | 17.6 [17.5 to 17.7] | -0.2 [-0.3 to -0.0] | 20 | 275186 / 277581 | real decrease |
| life: median h, lives that died | 3.8 [3.8 to 3.9] | 4.3 [4.1 to 4.4] | +0.4 [+0.2 to +0.6] | 20 | 64859 / 70461 | real increase |
| life: share between 6 and 25 h | 66.5% [66.0% to 67.2%] | 66.6% [66.0% to 67.0%] | +0.001 [-0.008 to +0.008] | 20 | 275186 / 277581 | no clear effect |
| life: share that died | 23.5% [23.1% to 24.0%] | 25.4% [24.9% to 25.8%] | +0.019 [+0.009 to +0.024] | 20 | 275186 / 277581 | real increase |
| life: share that passed at a shrine | 69.2% [68.7% to 69.7%] | 67.4% [67.0% to 67.8%] | -0.018 [-0.023 to -0.009] | 20 | 275186 / 277581 | real decrease |
| deaths: share of lives, combat | 21.7% [21.2% to 22.2%] | 21.5% [21.0% to 21.9%] | -0.002 [-0.010 to +0.002] | 20 | 275186 / 277581 | no clear effect |
| deaths: share of lives, hazard | 1.8% [1.7% to 2.0%] | 3.9% [3.7% to 4.2%] | +0.021 [+0.019 to +0.024] | 20 | 275186 / 277581 | real increase |
| where lives end: share in Stages 3 to 5 | 53.4% [52.6% to 54.0%] | 53.1% [52.5% to 54.0%] | -0.002 [-0.012 to +0.008] | 20 | 275186 / 277581 | no clear effect |
| skills per life (median) | 7.0 [7.0 to 7.0] | 7.0 [7.0 to 7.0] | +0.0 [+0.0 to +0.0] | 20 | 275186 / 277581 | no clear effect |
| imprints per life (median) | 3.0 [3.0 to 3.0] | 3.0 [3.0 to 3.0] | +0.0 [+0.0 to +0.0] | 20 | 275186 / 277581 | no clear effect |
| lives per seed | 13756.0 [13687.6 to 13850.5] | 13881.0 [13765.1 to 13970.4] | +123.0 [+26.8 to +208.2] | 20 | 275186 / 277581 | real increase |

Differences in shares are in fractions (0.05 = 5 percentage points); differences in hours are in hours.
