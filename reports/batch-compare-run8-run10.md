# Paired comparison: run 8 to run 10

The same 20 seeds (1 to 20) were run on both code versions. For each metric the difference (run 10 minus run 8) is taken seed by seed, and shown as the median across seeds with its 90% range (5th to 95th percentile). An effect is called real only when that range does not cross zero; otherwise the verdict is "no clear effect". A seed where the metric is undefined in either version (for example no Explorer reached Stage 2) is left out of that metric's pairs, and the number of pairs is shown. A row computed from fewer than 100 lives across a batch, in either version, is marked "too few lives" and not read; the lives behind each statistic are shown.

| Metric | run 8 median [90% range] | run 10 median [90% range] | Difference, run 10 minus run 8 [90% range] | Pairs | Lives behind it (run 8 / run 10) | Verdict |
|---|---|---|---|---|---|---|
| share_stage2_by5h | 65.8% [64.6% to 66.7%] | 77.9% [76.6% to 79.1%] | +0.123 [+0.107 to +0.131] | 20 | 42748 / 42328 | real increase |
| share_stage2_by10h | 77.4% [76.4% to 78.6%] | 85.2% [83.8% to 86.4%] | +0.076 [+0.064 to +0.088] | 20 | 42748 / 42328 | real increase |
| share_stage2_by20h | 84.8% [83.8% to 85.9%] | 87.4% [86.2% to 88.5%] | +0.025 [+0.017 to +0.034] | 20 | 42748 / 42328 | real increase |
| share_stage2_by40h | 87.2% [86.4% to 88.4%] | 87.9% [86.5% to 89.0%] | +0.005 [-0.005 to +0.015] | 20 | 42748 / 42328 | no clear effect |
| share_stage3_by5h | 25.8% [24.7% to 27.6%] | 25.1% [24.2% to 26.0%] | -0.008 [-0.018 to +0.001] | 20 | 42748 / 42328 | no clear effect |
| share_stage3_by10h | 35.7% [34.5% to 37.3%] | 37.0% [36.0% to 38.1%] | +0.011 [-0.008 to +0.028] | 20 | 42748 / 42328 | no clear effect |
| share_stage3_by20h | 43.4% [42.4% to 44.9%] | 46.0% [45.2% to 47.7%] | +0.029 [+0.005 to +0.042] | 20 | 42748 / 42328 | real increase |
| share_stage3_by40h | 49.7% [48.5% to 51.6%] | 51.6% [50.9% to 53.7%] | +0.020 [+0.007 to +0.035] | 20 | 42748 / 42328 | real increase |
| share_stage4_by5h | 2.2% [1.6% to 2.6%] | 2.1% [1.6% to 2.6%] | -0.001 [-0.005 to +0.001] | 20 | 42748 / 42328 | no clear effect |
| share_stage4_by10h | 6.4% [5.8% to 7.2%] | 6.4% [5.5% to 7.0%] | -0.002 [-0.007 to +0.005] | 20 | 42748 / 42328 | no clear effect |
| share_stage4_by20h | 13.5% [12.4% to 14.2%] | 16.6% [14.5% to 17.8%] | +0.030 [+0.016 to +0.044] | 20 | 42748 / 42328 | real increase |
| share_stage4_by40h | 22.0% [21.0% to 23.1%] | 26.1% [24.9% to 28.0%] | +0.041 [+0.032 to +0.057] | 20 | 42748 / 42328 | real increase |
| share_stage5_by5h | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 42748 / 42328 | no clear effect |
| share_stage5_by10h | 3.2% [2.9% to 3.7%] | 3.0% [2.7% to 3.6%] | -0.002 [-0.004 to +0.001] | 20 | 42748 / 42328 | no clear effect |
| share_stage5_by20h | 8.1% [7.5% to 9.0%] | 7.1% [6.4% to 7.8%] | -0.010 [-0.016 to -0.005] | 20 | 42748 / 42328 | real decrease |
| share_stage5_by40h | 13.2% [12.0% to 14.0%] | 11.0% [9.9% to 12.0%] | -0.021 [-0.027 to -0.016] | 20 | 42748 / 42328 | real decrease |
| fighter: reached Stage 2 | 81.8% [80.2% to 83.0%] | 82.0% [80.2% to 83.6%] | -0.001 [-0.013 to +0.014] | 20 | 28335 / 28043 | no clear effect |
| fighter: median h to Stage 2 | 2.2 [2.1 to 2.2] | 2.1 [2.0 to 2.2] | -0.1 [-0.2 to -0.0] | 20 | 23187 / 22953 | real decrease |
| fighter: Stage 2 by 5 h | 73.2% [71.7% to 74.5%] | 77.0% [75.1% to 77.8%] | +0.037 [+0.016 to +0.048] | 20 | 28335 / 28043 | real increase |
| fighter: Stage 2 by 10 h | 78.5% [77.3% to 79.8%] | 80.1% [78.2% to 81.3%] | +0.014 [+0.000 to +0.030] | 20 | 28335 / 28043 | real increase |
| fighter: Stage 2 by 20 h | 81.1% [79.7% to 82.5%] | 81.2% [79.5% to 82.7%] | -0.001 [-0.013 to +0.017] | 20 | 28335 / 28043 | no clear effect |
| fighter: Stage 2 by 40 h | 81.7% [80.0% to 83.0%] | 81.8% [79.9% to 83.4%] | -0.001 [-0.013 to +0.015] | 20 | 28335 / 28043 | no clear effect |
| fighter: share of lives that died | 78.1% [76.6% to 79.1%] | 77.9% [76.3% to 79.1%] | -0.002 [-0.013 to +0.006] | 20 | 28335 / 28043 | no clear effect |
| fighter: median life h | 30.0 [28.8 to 32.5] | 30.5 [27.8 to 34.8] | +0.0 [-2.5 to +3.2] | 20 | 28335 / 28043 | no clear effect |
| fighter: median life h (died) | 20.2 [18.2 to 21.5] | 19.5 [18.3 to 22.0] | +0.3 [-2.2 to +2.7] | 20 | 22115 / 21823 | no clear effect |
| explorer: reached Stage 2 | 99.3% [98.5% to 100.0%] | 99.5% [99.0% to 100.0%] | +0.000 [-0.005 to +0.010] | 20 | 4205 / 4100 | no clear effect |
| explorer: median h to Stage 2 | 3.9 [3.6 to 4.2] | 2.5 [2.4 to 2.7] | -1.4 [-1.7 to -1.0] | 20 | 4173 / 4080 | real decrease |
| explorer: Stage 2 median vs Fighter | 1.78× [1.65× to 1.87×] | 1.18× [1.13× to 1.26×] | -0.588 [-0.735 to -0.439] | 20 | 4173 / 4080 | real decrease |
| explorer: Stage 2 by 5 h | 68.5% [65.8% to 71.8%] | 97.1% [95.6% to 98.1%] | +0.288 [+0.251 to +0.307] | 20 | 4205 / 4100 | real increase |
| explorer: Stage 2 by 10 h | 83.3% [80.4% to 86.4%] | 99.0% [98.0% to 100.0%] | +0.151 [+0.131 to +0.192] | 20 | 4205 / 4100 | real increase |
| explorer: Stage 2 by 20 h | 97.1% [94.7% to 98.0%] | 99.5% [98.5% to 100.0%] | +0.024 [+0.014 to +0.047] | 20 | 4205 / 4100 | real increase |
| explorer: Stage 2 by 40 h | 99.0% [98.1% to 99.5%] | 99.5% [99.0% to 100.0%] | +0.005 [-0.000 to +0.015] | 20 | 4205 / 4100 | no clear effect |
| explorer: share of lives that died | 10.5% [7.7% to 13.4%] | 8.3% [4.5% to 13.4%] | -0.020 [-0.067 to +0.021] | 20 | 4205 / 4100 | no clear effect |
| explorer: median life h | 227.0 [226.8 to 227.0] | 227.1 [227.1 to 227.2] | +0.2 [+0.1 to +0.3] | 20 | 4205 / 4100 | real increase |
| explorer: median life h (died) | 68.4 [43.4 to 95.9] | 68.9 [44.8 to 150.7] | +6.3 [-26.0 to +28.2] | 20 | 445 / 340 | no clear effect |
| crafter: reached Stage 2 | 99.5% [98.5% to 100.0%] | 100.0% [99.0% to 100.0%] | +0.000 [-0.005 to +0.010] | 20 | 3934 / 3917 | no clear effect |
| crafter: median h to Stage 2 | 4.6 [4.1 to 4.9] | 3.3 [3.0 to 3.6] | -1.2 [-1.5 to -0.8] | 20 | 3915 / 3906 | real decrease |
| crafter: Stage 2 median vs Fighter | 2.07× [1.86× to 2.20×] | 1.58× [1.44× to 1.70×] | -0.459 [-0.609 to -0.336] | 20 | 3915 / 3906 | real decrease |
| crafter: Stage 2 by 5 h | 54.3% [50.7% to 59.5%] | 70.4% [65.2% to 75.3%] | +0.159 [+0.128 to +0.190] | 20 | 3934 / 3917 | real increase |
| crafter: Stage 2 by 10 h | 88.9% [86.1% to 90.7%] | 99.5% [98.0% to 100.0%] | +0.105 [+0.086 to +0.122] | 20 | 3934 / 3917 | real increase |
| crafter: Stage 2 by 20 h | 97.0% [94.9% to 98.5%] | 99.5% [98.0% to 100.0%] | +0.025 [+0.010 to +0.046] | 20 | 3934 / 3917 | real increase |
| crafter: Stage 2 by 40 h | 99.0% [98.4% to 100.0%] | 100.0% [99.0% to 100.0%] | +0.005 [-0.000 to +0.015] | 20 | 3934 / 3917 | no clear effect |
| crafter: share of lives that died | 3.6% [3.1% to 6.6%] | 3.6% [1.5% to 7.0%] | -0.005 [-0.018 to +0.006] | 20 | 3934 / 3917 | no clear effect |
| crafter: median life h | 227.2 [227.2 to 227.3] | 227.3 [227.3 to 227.4] | +0.1 [+0.0 to +0.2] | 20 | 3934 / 3917 | real increase |
| crafter: median life h (died) | 49.1 [30.1 to 69.5] | 54.0 [34.0 to 101.4] | +3.3 [-13.3 to +39.2] | 20 | 174 / 157 | no clear effect |
| peaceful: reached Stage 2 | 100.0% [100.0% to 100.0%] | 100.0% [100.0% to 100.0%] | +0.000 [+0.000 to +0.000] | 20 | 2500 / 2500 | no clear effect |
| peaceful: median h to Stage 2 | 11.4 [10.8 to 11.8] | 5.5 [5.0 to 6.2] | -5.9 [-6.7 to -5.1] | 20 | 2499 / 2500 | real decrease |
| peaceful: Stage 2 median vs Fighter | 5.13× [4.84× to 5.45×] | 2.61× [2.34× to 2.98×] | -2.566 [-2.914 to -2.161] | 20 | 2499 / 2500 | real decrease |
| peaceful: Stage 2 by 5 h | 4.8% [1.6% to 6.6%] | 47.6% [43.9% to 51.2%] | +0.432 [+0.383 to +0.464] | 20 | 2500 / 2500 | real increase |
| peaceful: Stage 2 by 10 h | 30.4% [26.4% to 36.8%] | 74.4% [71.2% to 79.3%] | +0.440 [+0.400 to +0.465] | 20 | 2500 / 2500 | real increase |
| peaceful: Stage 2 by 20 h | 72.4% [67.9% to 79.2%] | 100.0% [100.0% to 100.0%] | +0.276 [+0.208 to +0.321] | 20 | 2500 / 2500 | real increase |
| peaceful: Stage 2 by 40 h | 98.8% [97.6% to 100.0%] | 100.0% [100.0% to 100.0%] | +0.012 [+0.000 to +0.024] | 20 | 2500 / 2500 | no clear effect |
| peaceful: share of lives that died | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 2500 / 2500 | no clear effect |
| peaceful: median life h | 226.2 [92.6 to 226.4] | 226.2 [92.7 to 226.3] | +0.0 [-0.2 to +0.2] | 20 | 2500 / 2500 | no clear effect |
| peaceful: median life h (died) | too few lives | | | | 0 / 0 | too few lives |
| casual: reached Stage 2 | 98.9% [98.4% to 100.0%] | 100.0% [100.0% to 100.0%] | +0.011 [+0.000 to +0.016] | 20 | 3774 / 3768 | no clear effect |
| casual: median h to Stage 2 | 4.2 [3.8 to 4.6] | 2.7 [2.4 to 2.8] | -1.5 [-2.1 to -1.1] | 20 | 3743 / 3768 | real decrease |
| casual: Stage 2 median vs Fighter | 1.88× [1.70× to 2.09×] | 1.26× [1.15× to 1.36×] | -0.582 [-0.913 to -0.450] | 20 | 3743 / 3768 | real decrease |
| casual: Stage 2 by 5 h | 58.9% [55.7% to 62.4%] | 92.1% [89.8% to 94.2%] | +0.332 [+0.281 to +0.364] | 20 | 3774 / 3768 | real increase |
| casual: Stage 2 by 10 h | 79.8% [76.1% to 85.8%] | 100.0% [100.0% to 100.0%] | +0.202 [+0.142 to +0.239] | 20 | 3774 / 3768 | real increase |
| casual: Stage 2 by 20 h | 94.7% [91.4% to 96.4%] | 100.0% [100.0% to 100.0%] | +0.053 [+0.036 to +0.086] | 20 | 3774 / 3768 | real increase |
| casual: Stage 2 by 40 h | 97.3% [94.1% to 97.9%] | 100.0% [100.0% to 100.0%] | +0.027 [+0.021 to +0.059] | 20 | 3774 / 3768 | real increase |
| casual: share of lives that died | 0.5% [0.0% to 1.1%] | 0.0% [0.0% to 1.1%] | +0.000 [-0.005 to +0.001] | 20 | 3774 / 3768 | no clear effect |
| casual: median life h | 92.3 [92.2 to 92.3] | 92.5 [92.5 to 92.6] | +0.2 [+0.2 to +0.3] | 20 | 3774 / 3768 | real increase |
| casual: median life h (died) | too few lives | | | | 14 / 8 | too few lives |
| human: reached Stage 2 | 97.1% [96.6% to 97.5%] | 97.4% [97.0% to 98.2%] | +0.002 [-0.001 to +0.013] | 20 | 27681 / 27428 | no clear effect |
| human: reached Stage 3 | 53.9% [52.8% to 55.5%] | 59.5% [58.3% to 61.9%] | +0.056 [+0.043 to +0.069] | 20 | 27681 / 27428 | real increase |
| human: reached Stage 4 | 46.3% [45.6% to 48.1%] | 53.2% [51.6% to 55.7%] | +0.065 [+0.055 to +0.083] | 20 | 27681 / 27428 | real increase |
| human: median h to Stage 2 | 3.5 [3.4 to 3.7] | 2.6 [2.5 to 2.7] | -1.0 [-1.1 to -0.8] | 20 | 26859 / 26737 | real decrease |
| slime: reached Stage 2 | 81.3% [77.9% to 83.6%] | 80.8% [77.9% to 83.6%] | -0.005 [-0.022 to +0.028] | 20 | 6810 / 6875 | no clear effect |
| slime: reached Stage 3 | 55.4% [51.2% to 59.8%] | 48.8% [46.2% to 54.2%] | -0.068 [-0.090 to -0.009] | 20 | 6810 / 6875 | real decrease |
| slime: reached Stage 4 | 3.0% [2.2% to 4.5%] | 3.2% [1.9% to 4.0%] | -0.001 [-0.011 to +0.006] | 20 | 6810 / 6875 | no clear effect |
| slime: median h to Stage 2 | 1.8 [1.8 to 1.8] | 1.8 [1.8 to 1.8] | -0.0 [-0.1 to +0.0] | 20 | 5521 / 5553 | no clear effect |
| mycelium: reached Stage 2 | 62.9% [57.7% to 64.8%] | 61.5% [57.2% to 64.2%] | -0.014 [-0.040 to +0.038] | 20 | 8257 / 8025 | no clear effect |
| mycelium: reached Stage 3 | 56.8% [53.2% to 59.1%] | 56.0% [52.9% to 59.0%] | -0.012 [-0.038 to +0.035] | 20 | 8257 / 8025 | no clear effect |
| mycelium: reached Stage 4 | 6.4% [5.0% to 7.5%] | 6.7% [5.2% to 9.1%] | +0.004 [-0.017 to +0.027] | 20 | 8257 / 8025 | no clear effect |
| mycelium: median h to Stage 2 | 2.1 [1.9 to 2.2] | 2.1 [2.0 to 2.3] | +0.0 [-0.1 to +0.2] | 20 | 5137 / 4917 | no clear effect |
| human: progression vs race average | -43.6% [-47.4% to -41.4%] | -45.2% [-47.9% to -43.3%] | -0.015 [-0.058 to +0.015] | 20 | 27681 / 27428 | no clear effect |
| slime: progression vs race average | +32.2% [+27.7% to +39.3%] | +32.5% [+23.0% to +41.4%] | -0.021 [-0.074 to +0.091] | 20 | 6810 / 6875 | no clear effect |
| mycelium: progression vs race average | +10.0% [+3.1% to +19.5%] | +12.5% [+4.7% to +22.4%] | +0.021 [-0.072 to +0.095] | 20 | 8257 / 8025 | no clear effect |
| life: median h, all lives | 85.7 [76.6 to 91.6] | 88.9 [77.2 to 91.7] | +0.4 [-4.9 to +8.1] | 20 | 42748 / 42328 | no clear effect |
| life: median h, lives that died | 20.7 [18.8 to 22.0] | 20.4 [18.7 to 22.5] | -0.1 [-2.2 to +2.5] | 20 | 22748 / 22328 | no clear effect |
| life: share between 6 and 25 h | 14.4% [13.3% to 15.0%] | 14.0% [12.6% to 15.0%] | -0.004 [-0.012 to +0.010] | 20 | 42748 / 42328 | no clear effect |
| life: share that died | 53.2% [51.0% to 54.8%] | 53.0% [50.5% to 54.6%] | -0.004 [-0.021 to +0.007] | 20 | 42748 / 42328 | no clear effect |
| deaths: share of lives, combat | 42.1% [40.3% to 43.5%] | 41.9% [39.4% to 43.8%] | -0.005 [-0.015 to +0.013] | 20 | 42748 / 42328 | no clear effect |
| deaths: share of lives, hazard | 11.3% [10.1% to 11.9%] | 10.8% [10.1% to 12.2%] | -0.001 [-0.012 to +0.004] | 20 | 42748 / 42328 | no clear effect |
| where lives end: share in Stages 3 to 5 | 54.0% [53.2% to 55.3%] | 56.5% [55.9% to 58.2%] | +0.023 [+0.016 to +0.036] | 20 | 42748 / 42328 | real increase |
| skills per life (median) | 11.0 [11.0 to 11.0] | 11.0 [11.0 to 11.0] | +0.0 [+0.0 to +0.0] | 20 | 42748 / 42328 | no clear effect |
| imprints per life (median) | 4.0 [4.0 to 4.0] | 4.0 [4.0 to 4.0] | +0.0 [+0.0 to +0.0] | 20 | 42748 / 42328 | no clear effect |
| lives per seed | 2138.5 [2042.5 to 2210.6] | 2126.5 [2018.7 to 2204.8] | -18.5 [-94.2 to +28.6] | 20 | 42748 / 42328 | no clear effect |

Differences in shares are in fractions (0.05 = 5 percentage points); differences in hours are in hours.
