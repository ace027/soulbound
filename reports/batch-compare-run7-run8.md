# Paired comparison: run 7 to run 8

The same 20 seeds (1 to 20) were run on both code versions. For each metric the difference (run 8 minus run 7) is taken seed by seed, and shown as the median across seeds with its 90% range (5th to 95th percentile). An effect is called real only when that range does not cross zero; otherwise the verdict is "no clear effect". A seed where the metric is undefined in either version (for example no Explorer reached Stage 2) is left out of that metric's pairs, and the number of pairs is shown. A row computed from fewer than 100 lives across a batch, in either version, is marked "too few lives" and not read; the lives behind each statistic are shown.

| Metric | run 7 median [90% range] | run 8 median [90% range] | Difference, run 8 minus run 7 [90% range] | Pairs | Lives behind it (run 7 / run 8) | Verdict |
|---|---|---|---|---|---|---|
| share_stage2_by5h | 45.3% [44.2% to 47.3%] | 65.8% [64.6% to 66.7%] | +0.206 [+0.185 to +0.217] | 20 | 23428 / 42748 | real increase |
| share_stage2_by10h | 62.0% [61.2% to 63.9%] | 77.4% [76.4% to 78.6%] | +0.154 [+0.137 to +0.171] | 20 | 23428 / 42748 | real increase |
| share_stage2_by20h | 70.2% [69.3% to 71.3%] | 84.8% [83.8% to 85.9%] | +0.148 [+0.134 to +0.159] | 20 | 23428 / 42748 | real increase |
| share_stage2_by40h | 71.6% [70.6% to 72.5%] | 87.2% [86.4% to 88.4%] | +0.156 [+0.145 to +0.167] | 20 | 23428 / 42748 | real increase |
| share_stage3_by5h | 19.1% [17.9% to 20.6%] | 25.8% [24.7% to 27.6%] | +0.069 [+0.041 to +0.085] | 20 | 23428 / 42748 | real increase |
| share_stage3_by10h | 29.4% [27.9% to 31.2%] | 35.7% [34.5% to 37.3%] | +0.060 [+0.042 to +0.084] | 20 | 23428 / 42748 | real increase |
| share_stage3_by20h | 35.8% [34.7% to 37.4%] | 43.4% [42.4% to 44.9%] | +0.074 [+0.056 to +0.099] | 20 | 23428 / 42748 | real increase |
| share_stage3_by40h | 40.1% [38.9% to 41.6%] | 49.7% [48.5% to 51.6%] | +0.094 [+0.079 to +0.124] | 20 | 23428 / 42748 | real increase |
| share_stage4_by5h | 0.8% [0.3% to 1.2%] | 2.2% [1.6% to 2.6%] | +0.013 [+0.009 to +0.021] | 20 | 23428 / 42748 | real increase |
| share_stage4_by10h | 2.6% [1.9% to 3.7%] | 6.4% [5.8% to 7.2%] | +0.041 [+0.027 to +0.048] | 20 | 23428 / 42748 | real increase |
| share_stage4_by20h | 7.6% [6.6% to 8.4%] | 13.5% [12.4% to 14.2%] | +0.059 [+0.047 to +0.071] | 20 | 23428 / 42748 | real increase |
| share_stage4_by40h | 15.5% [14.9% to 16.5%] | 22.0% [21.0% to 23.1%] | +0.065 [+0.053 to +0.078] | 20 | 23428 / 42748 | real increase |
| share_stage5_by5h | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 23428 / 42748 | no clear effect |
| share_stage5_by10h | 1.4% [0.6% to 2.1%] | 3.2% [2.9% to 3.7%] | +0.020 [+0.012 to +0.025] | 20 | 23428 / 42748 | real increase |
| share_stage5_by20h | 4.3% [3.8% to 5.3%] | 8.1% [7.5% to 9.0%] | +0.038 [+0.026 to +0.047] | 20 | 23428 / 42748 | real increase |
| share_stage5_by40h | 10.2% [9.0% to 10.9%] | 13.2% [12.0% to 14.0%] | +0.030 [+0.013 to +0.045] | 20 | 23428 / 42748 | real increase |
| fighter: reached Stage 2 | 93.6% [92.0% to 95.5%] | 81.8% [80.2% to 83.0%] | -0.119 [-0.138 to -0.099] | 20 | 9581 / 28335 | real decrease |
| fighter: median h to Stage 2 | 2.5 [2.5 to 2.7] | 2.2 [2.1 to 2.2] | -0.4 [-0.5 to -0.3] | 20 | 8983 / 23187 | real decrease |
| fighter: Stage 2 by 5 h | 79.0% [75.9% to 80.8%] | 73.2% [71.7% to 74.5%] | -0.052 [-0.079 to -0.026] | 20 | 9581 / 28335 | real decrease |
| fighter: Stage 2 by 10 h | 89.0% [86.3% to 91.0%] | 78.5% [77.3% to 79.8%] | -0.100 [-0.133 to -0.082] | 20 | 9581 / 28335 | real decrease |
| fighter: Stage 2 by 20 h | 92.2% [90.0% to 94.5%] | 81.1% [79.7% to 82.5%] | -0.108 [-0.128 to -0.090] | 20 | 9581 / 28335 | real decrease |
| fighter: Stage 2 by 40 h | 93.0% [91.1% to 95.4%] | 81.7% [80.0% to 83.0%] | -0.114 [-0.135 to -0.095] | 20 | 9581 / 28335 | real decrease |
| fighter: share of lives that died | 34.9% [32.2% to 38.4%] | 78.1% [76.6% to 79.1%] | +0.430 [+0.399 to +0.465] | 20 | 9581 / 28335 | real increase |
| fighter: median life h | 225.9 [225.7 to 226.0] | 30.0 [28.8 to 32.5] | -195.8 [-197.2 to -193.5] | 20 | 9581 / 28335 | real decrease |
| fighter: median life h (died) | 117.0 [102.1 to 150.3] | 20.2 [18.2 to 21.5] | -96.5 [-132.4 to -81.7] | 20 | 3361 / 22115 | real decrease |
| explorer: reached Stage 2 | 1.1% [0.5% to 2.1%] | 99.3% [98.5% to 100.0%] | +0.980 [+0.970 to +0.990] | 20 | 3824 / 4205 | real increase |
| explorer: median h to Stage 2 | too few lives | | | | 46 / 4173 | too few lives |
| explorer: Stage 2 median vs Fighter | too few lives | | | | 46 / 4173 | too few lives |
| explorer: Stage 2 by 5 h | 1.1% [0.5% to 2.1%] | 68.5% [65.8% to 71.8%] | +0.676 [+0.643 to +0.708] | 20 | 3824 / 4205 | real increase |
| explorer: Stage 2 by 10 h | 1.1% [0.5% to 2.1%] | 83.3% [80.4% to 86.4%] | +0.823 [+0.794 to +0.850] | 20 | 3824 / 4205 | real increase |
| explorer: Stage 2 by 20 h | 1.1% [0.5% to 2.1%] | 97.1% [94.7% to 98.0%] | +0.957 [+0.931 to +0.971] | 20 | 3824 / 4205 | real increase |
| explorer: Stage 2 by 40 h | 1.1% [0.5% to 2.1%] | 99.0% [98.1% to 99.5%] | +0.978 [+0.966 to +0.985] | 20 | 3824 / 4205 | real increase |
| explorer: share of lives that died | 1.6% [0.5% to 3.1%] | 10.5% [7.7% to 13.4%] | +0.089 [+0.047 to +0.121] | 20 | 3824 / 4205 | real increase |
| explorer: median life h | 227.5 [227.4 to 227.6] | 227.0 [226.8 to 227.0] | -0.6 [-0.7 to -0.4] | 20 | 3824 / 4205 | real decrease |
| explorer: median life h (died) | too few lives | | | | 64 / 445 | too few lives |
| crafter: reached Stage 2 | 98.9% [98.4% to 100.0%] | 99.5% [98.5% to 100.0%] | +0.006 [-0.005 to +0.011] | 20 | 3763 / 3934 | no clear effect |
| crafter: median h to Stage 2 | 6.0 [5.5 to 6.3] | 4.6 [4.1 to 4.9] | -1.5 [-2.1 to -0.8] | 20 | 3729 / 3915 | real decrease |
| crafter: Stage 2 median vs Fighter | 2.31× [2.09× to 2.48×] | 2.07× [1.86× to 2.20×] | -0.229 [-0.605 to -0.047] | 20 | 3729 / 3915 | real decrease |
| crafter: Stage 2 by 5 h | 39.4% [35.5% to 44.2%] | 54.3% [50.7% to 59.5%] | +0.156 [+0.078 to +0.225] | 20 | 3763 / 3934 | real increase |
| crafter: Stage 2 by 10 h | 81.9% [80.3% to 84.7%] | 88.9% [86.1% to 90.7%] | +0.073 [+0.015 to +0.104] | 20 | 3763 / 3934 | real increase |
| crafter: Stage 2 by 20 h | 94.1% [92.5% to 95.8%] | 97.0% [94.9% to 98.5%] | +0.028 [+0.002 to +0.046] | 20 | 3763 / 3934 | real increase |
| crafter: Stage 2 by 40 h | 97.3% [96.3% to 98.5%] | 99.0% [98.4% to 100.0%] | +0.019 [-0.004 to +0.032] | 20 | 3763 / 3934 | no clear effect |
| crafter: share of lives that died | 0.0% [0.0% to 0.5%] | 3.6% [3.1% to 6.6%] | +0.036 [+0.026 to +0.066] | 20 | 3763 / 3934 | real increase |
| crafter: median life h | 227.4 [227.3 to 227.4] | 227.2 [227.2 to 227.3] | -0.1 [-0.2 to -0.1] | 20 | 3763 / 3934 | real decrease |
| crafter: median life h (died) | too few lives | | | | 3 / 174 | too few lives |
| peaceful: reached Stage 2 | 57.6% [55.2% to 60.1%] | 100.0% [100.0% to 100.0%] | +0.424 [+0.399 to +0.448] | 20 | 2500 / 2500 | real increase |
| peaceful: median h to Stage 2 | 10.3 [10.0 to 10.7] | 11.4 [10.8 to 11.8] | +1.0 [+0.6 to +1.7] | 20 | 1444 / 2499 | real increase |
| peaceful: Stage 2 median vs Fighter | 4.04× [3.75× to 4.18×] | 5.13× [4.84× to 5.45×] | +1.134 [+0.838 to +1.628] | 20 | 1444 / 2499 | real increase |
| peaceful: Stage 2 by 5 h | 3.2% [0.8% to 5.8%] | 4.8% [1.6% to 6.6%] | +0.016 [-0.018 to +0.042] | 20 | 2500 / 2500 | no clear effect |
| peaceful: Stage 2 by 10 h | 23.6% [17.6% to 29.7%] | 30.4% [26.4% to 36.8%] | +0.072 [-0.024 to +0.114] | 20 | 2500 / 2500 | no clear effect |
| peaceful: Stage 2 by 20 h | 56.0% [53.6% to 59.3%] | 72.4% [67.9% to 79.2%] | +0.168 [+0.120 to +0.233] | 20 | 2500 / 2500 | real increase |
| peaceful: Stage 2 by 40 h | 57.6% [55.2% to 60.1%] | 98.8% [97.6% to 100.0%] | +0.412 [+0.391 to +0.440] | 20 | 2500 / 2500 | real increase |
| peaceful: share of lives that died | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 2500 / 2500 | no clear effect |
| peaceful: median life h | 226.2 [92.4 to 226.4] | 226.2 [92.6 to 226.4] | +0.1 [-0.1 to +0.3] | 20 | 2500 / 2500 | no clear effect |
| peaceful: median life h (died) | too few lives | | | | 0 / 0 | too few lives |
| casual: reached Stage 2 | 75.5% [70.2% to 79.8%] | 98.9% [98.4% to 100.0%] | +0.239 [+0.192 to +0.282] | 20 | 3760 / 3774 | real increase |
| casual: median h to Stage 2 | 4.8 [4.5 to 5.1] | 4.2 [3.8 to 4.6] | -0.7 [-1.1 to -0.1] | 20 | 2825 / 3743 | real decrease |
| casual: Stage 2 median vs Fighter | 1.85× [1.69× to 2.00×] | 1.88× [1.70× to 2.09×] | -0.007 [-0.170 to +0.280] | 20 | 2825 / 3743 | no clear effect |
| casual: Stage 2 by 5 h | 40.4% [36.1% to 43.7%] | 58.9% [55.7% to 62.4%] | +0.190 [+0.143 to +0.240] | 20 | 3760 / 3774 | real increase |
| casual: Stage 2 by 10 h | 61.4% [55.8% to 64.9%] | 79.8% [76.1% to 85.8%] | +0.184 [+0.145 to +0.277] | 20 | 3760 / 3774 | real increase |
| casual: Stage 2 by 20 h | 70.5% [66.4% to 74.5%] | 94.7% [91.4% to 96.4%] | +0.237 [+0.196 to +0.298] | 20 | 3760 / 3774 | real increase |
| casual: Stage 2 by 40 h | 72.1% [68.0% to 76.6%] | 97.3% [94.1% to 97.9%] | +0.247 [+0.200 to +0.293] | 20 | 3760 / 3774 | real increase |
| casual: share of lives that died | 0.0% [0.0% to 0.0%] | 0.5% [0.0% to 1.1%] | +0.005 [+0.000 to +0.011] | 20 | 3760 / 3774 | no clear effect |
| casual: median life h | 92.4 [92.3 to 92.4] | 92.3 [92.2 to 92.3] | -0.1 [-0.1 to -0.0] | 20 | 3760 / 3774 | real decrease |
| casual: median life h (died) | too few lives | | | | 0 / 14 | too few lives |
| human: reached Stage 2 | 72.8% [72.1% to 73.5%] | 97.1% [96.6% to 97.5%] | +0.245 [+0.233 to +0.250] | 20 | 21443 / 27681 | real increase |
| human: reached Stage 3 | 40.8% [39.7% to 41.9%] | 53.9% [52.8% to 55.5%] | +0.130 [+0.119 to +0.153] | 20 | 21443 / 27681 | real increase |
| human: reached Stage 4 | 31.4% [29.6% to 32.3%] | 46.3% [45.6% to 48.1%] | +0.155 [+0.139 to +0.166] | 20 | 21443 / 27681 | real increase |
| human: median h to Stage 2 | 4.4 [4.3 to 4.5] | 3.5 [3.4 to 3.7] | -0.8 [-1.0 to -0.6] | 20 | 15604 / 26859 | real decrease |
| slime: reached Stage 2 | 96.7% [91.1% to 100.0%] | 81.3% [77.9% to 83.6%] | -0.164 [-0.183 to -0.075] | 20 | 834 / 6810 | real decrease |
| slime: reached Stage 3 | 84.5% [76.2% to 95.2%] | 55.4% [51.2% to 59.8%] | -0.279 [-0.376 to -0.203] | 20 | 834 / 6810 | real decrease |
| slime: reached Stage 4 | 35.5% [21.4% to 43.7%] | 3.0% [2.2% to 4.5%] | -0.326 [-0.402 to -0.188] | 20 | 834 / 6810 | real decrease |
| slime: median h to Stage 2 | 1.9 [1.9 to 2.0] | 1.8 [1.8 to 1.8] | -0.1 [-0.2 to -0.1] | 20 | 800 / 5521 | real decrease |
| mycelium: reached Stage 2 | 54.9% [45.0% to 60.7%] | 62.9% [57.7% to 64.8%] | +0.076 [+0.014 to +0.161] | 20 | 1151 / 8257 | real increase |
| mycelium: reached Stage 3 | 52.9% [45.0% to 60.7%] | 56.8% [53.2% to 59.1%] | +0.026 [-0.040 to +0.132] | 20 | 1151 / 8257 | no clear effect |
| mycelium: reached Stage 4 | 2.8% [0.0% to 9.7%] | 6.4% [5.0% to 7.5%] | +0.029 [-0.033 to +0.057] | 20 | 1151 / 8257 | no clear effect |
| mycelium: median h to Stage 2 | 2.5 [2.1 to 3.3] | 2.1 [1.9 to 2.2] | -0.4 [-1.2 to -0.1] | 20 | 623 / 5137 | real decrease |
| human: progression vs race average | -31.6% [-36.6% to -26.1%] | -43.6% [-47.4% to -41.4%] | -0.127 [-0.178 to -0.057] | 20 | 21443 / 27681 | real decrease |
| slime: progression vs race average | +17.8% [+5.3% to +30.5%] | +32.2% [+27.7% to +39.3%] | +0.165 [+0.019 to +0.247] | 20 | 834 / 6810 | real increase |
| mycelium: progression vs race average | +15.0% [+3.2% to +23.5%] | +10.0% [+3.1% to +19.5%] | -0.011 [-0.109 to +0.076] | 20 | 1151 / 8257 | no clear effect |
| life: median h, all lives | 226.1 [226.0 to 226.2] | 85.7 [76.6 to 91.6] | -140.3 [-149.5 to -134.4] | 20 | 23428 / 42748 | real decrease |
| life: median h, lives that died | 116.3 [101.7 to 149.4] | 20.7 [18.8 to 22.0] | -95.0 [-130.3 to -80.8] | 20 | 3428 / 22748 | real decrease |
| life: share between 6 and 25 h | 1.8% [1.2% to 2.2%] | 14.4% [13.3% to 15.0%] | +0.125 [+0.115 to +0.135] | 20 | 23428 / 42748 | real increase |
| life: share that died | 14.5% [13.0% to 16.4%] | 53.2% [51.0% to 54.8%] | +0.387 [+0.358 to +0.413] | 20 | 23428 / 42748 | real increase |
| deaths: share of lives, combat | 1.5% [1.0% to 2.1%] | 42.1% [40.3% to 43.5%] | +0.404 [+0.383 to +0.422] | 20 | 23428 / 42748 | real increase |
| deaths: share of lives, hazard | 12.9% [11.6% to 14.5%] | 11.3% [10.1% to 11.9%] | -0.018 [-0.033 to -0.001] | 20 | 23428 / 42748 | real decrease |
| where lives end: share in Stages 3 to 5 | 43.0% [41.6% to 44.5%] | 54.0% [53.2% to 55.3%] | +0.110 [+0.099 to +0.135] | 20 | 23428 / 42748 | real increase |
| skills per life (median) | 10.0 [10.0 to 10.0] | 11.0 [11.0 to 11.0] | +1.0 [+1.0 to +1.0] | 20 | 23428 / 42748 | real increase |
| imprints per life (median) | 4.0 [4.0 to 4.0] | 4.0 [4.0 to 4.0] | +0.0 [+0.0 to +0.0] | 20 | 23428 / 42748 | no clear effect |
| lives per seed | 1170.0 [1150.0 to 1196.2] | 2138.5 [2042.5 to 2210.6] | +974.5 [+878.8 to +1059.1] | 20 | 23428 / 42748 | real increase |

Differences in shares are in fractions (0.05 = 5 percentage points); differences in hours are in hours.
