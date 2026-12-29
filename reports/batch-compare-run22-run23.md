# Paired comparison: run 22 to run 23

The same 20 seeds (1 to 20) were run on both code versions. For each metric the difference (run 23 minus run 22) is taken seed by seed, and shown as the median across seeds with its 90% range (5th to 95th percentile). An effect is called real only when that range does not cross zero; otherwise the verdict is "no clear effect". A seed where the metric is undefined in either version (for example no Explorer reached Stage 2) is left out of that metric's pairs, and the number of pairs is shown. A row computed from fewer than 100 lives across a batch, in either version, is marked "too few lives" and not read; the lives behind each statistic are shown.

| Metric | run 22 median [90% range] | run 23 median [90% range] | Difference, run 23 minus run 22 [90% range] | Pairs | Lives behind it (run 22 / run 23) | Verdict |
|---|---|---|---|---|---|---|
| share_stage2_by5h | 78.7% [78.1% to 79.1%] | 76.3% [76.0% to 76.7%] | -0.022 [-0.029 to -0.017] | 20 | 283309 / 271006 | real decrease |
| share_stage2_by10h | 86.2% [85.6% to 86.5%] | 87.0% [86.6% to 87.4%] | +0.009 [+0.007 to +0.014] | 20 | 283309 / 271006 | real increase |
| share_stage2_by20h | 87.7% [87.2% to 88.1%] | 88.7% [88.2% to 89.0%] | +0.010 [+0.007 to +0.015] | 20 | 283309 / 271006 | real increase |
| share_stage2_by40h | 87.7% [87.2% to 88.1%] | 88.7% [88.2% to 89.0%] | +0.010 [+0.007 to +0.015] | 20 | 283309 / 271006 | real increase |
| share_stage3_by5h | 29.6% [29.3% to 30.1%] | 14.2% [13.8% to 14.7%] | -0.154 [-0.159 to -0.149] | 20 | 283309 / 271006 | real decrease |
| share_stage3_by10h | 43.9% [43.5% to 44.8%] | 27.7% [27.1% to 28.1%] | -0.164 [-0.174 to -0.154] | 20 | 283309 / 271006 | real decrease |
| share_stage3_by20h | 48.7% [48.2% to 49.2%] | 32.0% [31.7% to 32.9%] | -0.168 [-0.177 to -0.159] | 20 | 283309 / 271006 | real decrease |
| share_stage3_by40h | 48.8% [48.3% to 49.3%] | 32.1% [31.7% to 32.9%] | -0.168 [-0.177 to -0.159] | 20 | 283309 / 271006 | real decrease |
| share_stage4_by5h | 0.8% [0.7% to 0.8%] | 0.4% [0.4% to 0.5%] | -0.003 [-0.005 to -0.002] | 20 | 283309 / 271006 | real decrease |
| share_stage4_by10h | 4.5% [4.2% to 4.7%] | 2.5% [2.4% to 2.7%] | -0.020 [-0.022 to -0.017] | 20 | 283309 / 271006 | real decrease |
| share_stage4_by20h | 8.4% [8.1% to 8.8%] | 5.7% [5.6% to 6.0%] | -0.027 [-0.030 to -0.024] | 20 | 283309 / 271006 | real decrease |
| share_stage4_by40h | 8.9% [8.7% to 9.2%] | 6.2% [6.0% to 6.4%] | -0.028 [-0.030 to -0.024] | 20 | 283309 / 271006 | real decrease |
| share_stage5_by5h | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [-0.000 to +0.000] | 20 | 283309 / 271006 | no clear effect |
| share_stage5_by10h | 0.6% [0.5% to 0.7%] | 0.5% [0.4% to 0.6%] | -0.001 [-0.002 to +0.000] | 20 | 283309 / 271006 | no clear effect |
| share_stage5_by20h | 1.3% [1.2% to 1.5%] | 1.1% [0.9% to 1.3%] | -0.002 [-0.005 to +0.000] | 20 | 283309 / 271006 | no clear effect |
| share_stage5_by40h | 1.4% [1.3% to 1.6%] | 1.2% [1.1% to 1.4%] | -0.002 [-0.005 to +0.000] | 20 | 283309 / 271006 | no clear effect |
| fighter: reached Stage 2 | 79.9% [79.1% to 80.5%] | 84.3% [83.8% to 84.7%] | +0.044 [+0.036 to +0.050] | 20 | 151986 / 140192 | real increase |
| fighter: median h to Stage 2 | 2.2 [2.1 to 2.2] | 2.2 [2.2 to 2.2] | +0.0 [-0.0 to +0.1] | 20 | 121392 / 118126 | no clear effect |
| fighter: Stage 2 by 5 h | 74.6% [73.8% to 75.2%] | 78.7% [78.3% to 79.3%] | +0.041 [+0.035 to +0.049] | 20 | 151986 / 140192 | real increase |
| fighter: Stage 2 by 10 h | 78.5% [77.6% to 79.2%] | 83.2% [82.7% to 83.6%] | +0.047 [+0.041 to +0.054] | 20 | 151986 / 140192 | real increase |
| fighter: Stage 2 by 20 h | 79.9% [79.1% to 80.5%] | 84.3% [83.8% to 84.7%] | +0.044 [+0.036 to +0.050] | 20 | 151986 / 140192 | real increase |
| fighter: Stage 2 by 40 h | 79.9% [79.1% to 80.5%] | 84.3% [83.8% to 84.7%] | +0.044 [+0.036 to +0.050] | 20 | 151986 / 140192 | real increase |
| fighter: share of lives that died | 34.2% [33.7% to 34.8%] | 22.4% [21.7% to 23.2%] | -0.118 [-0.130 to -0.108] | 20 | 151986 / 140192 | real decrease |
| fighter: median life h | 15.7 [15.6 to 15.8] | 16.7 [16.5 to 16.8] | +0.9 [+0.8 to +1.0] | 20 | 151986 / 140192 | real increase |
| fighter: median life h (died) | 3.8 [3.6 to 3.9] | 3.9 [3.5 to 4.3] | +0.1 [-0.2 to +0.5] | 20 | 52022 / 31448 | no clear effect |
| explorer: reached Stage 2 | 96.9% [96.6% to 97.6%] | 91.8% [90.8% to 92.6%] | -0.050 [-0.065 to -0.042] | 20 | 59245 / 57019 | real decrease |
| explorer: median h to Stage 2 | 2.1 [2.1 to 2.2] | 2.5 [2.5 to 2.5] | +0.4 [+0.3 to +0.4] | 20 | 57425 / 52360 | real increase |
| explorer: Stage 2 median vs Fighter | 0.97× [0.94× to 1.02×] | 1.13× [1.12× to 1.17×] | +0.160 [+0.118 to +0.202] | 20 | 57425 / 52360 | real increase |
| explorer: Stage 2 by 5 h | 88.7% [87.4% to 89.9%] | 71.5% [70.6% to 72.6%] | -0.174 [-0.183 to -0.151] | 20 | 59245 / 57019 | real decrease |
| explorer: Stage 2 by 10 h | 95.4% [95.0% to 96.0%] | 89.9% [88.8% to 90.4%] | -0.054 [-0.067 to -0.048] | 20 | 59245 / 57019 | real decrease |
| explorer: Stage 2 by 20 h | 96.9% [96.6% to 97.6%] | 91.8% [90.8% to 92.6%] | -0.050 [-0.065 to -0.042] | 20 | 59245 / 57019 | real decrease |
| explorer: Stage 2 by 40 h | 96.9% [96.6% to 97.6%] | 91.8% [90.8% to 92.6%] | -0.050 [-0.065 to -0.042] | 20 | 59245 / 57019 | real decrease |
| explorer: share of lives that died | 7.0% [6.4% to 7.9%] | 4.7% [4.1% to 5.1%] | -0.023 [-0.038 to -0.014] | 20 | 59245 / 57019 | real decrease |
| explorer: median life h | 18.5 [18.3 to 18.8] | 19.1 [18.9 to 19.2] | +0.5 [+0.3 to +0.8] | 20 | 59245 / 57019 | real increase |
| explorer: median life h (died) | 6.9 [6.5 to 7.8] | 9.3 [8.4 to 10.1] | +2.2 [+1.1 to +3.4] | 20 | 4211 / 2655 | real increase |
| crafter: reached Stage 2 | 97.0% [96.7% to 97.8%] | 96.4% [95.8% to 96.9%] | -0.007 [-0.018 to +0.000] | 20 | 34086 / 35556 | no clear effect |
| crafter: median h to Stage 2 | 3.0 [3.0 to 3.1] | 3.1 [3.0 to 3.2] | +0.0 [-0.1 to +0.1] | 20 | 33105 / 34257 | no clear effect |
| crafter: Stage 2 median vs Fighter | 1.38× [1.35× to 1.43×] | 1.40× [1.36× to 1.45×] | -0.001 [-0.047 to +0.061] | 20 | 33105 / 34257 | no clear effect |
| crafter: Stage 2 by 5 h | 81.7% [80.4% to 83.0%] | 81.7% [79.9% to 82.6%] | -0.001 [-0.015 to +0.011] | 20 | 34086 / 35556 | no clear effect |
| crafter: Stage 2 by 10 h | 95.4% [94.3% to 96.3%] | 94.7% [94.2% to 95.2%] | -0.006 [-0.021 to +0.002] | 20 | 34086 / 35556 | no clear effect |
| crafter: Stage 2 by 20 h | 97.0% [96.7% to 97.8%] | 96.4% [95.8% to 96.9%] | -0.007 [-0.018 to +0.000] | 20 | 34086 / 35556 | no clear effect |
| crafter: Stage 2 by 40 h | 97.0% [96.7% to 97.8%] | 96.4% [95.8% to 96.9%] | -0.007 [-0.018 to +0.000] | 20 | 34086 / 35556 | no clear effect |
| crafter: share of lives that died | 2.2% [1.5% to 3.3%] | 1.6% [1.4% to 1.9%] | -0.006 [-0.016 to +0.002] | 20 | 34086 / 35556 | no clear effect |
| crafter: median life h | 20.8 [20.6 to 21.0] | 19.8 [19.5 to 20.0] | -1.0 [-1.2 to -0.8] | 20 | 34086 / 35556 | real decrease |
| crafter: median life h (died) | 10.2 [7.4 to 13.0] | 10.0 [8.0 to 12.7] | +0.2 [-3.7 to +3.0] | 20 | 776 / 587 | no clear effect |
| peaceful: reached Stage 2 | 96.8% [96.2% to 97.2%] | 96.7% [96.0% to 97.4%] | -0.001 [-0.010 to +0.010] | 20 | 19690 / 19771 | no clear effect |
| peaceful: median h to Stage 2 | 3.1 [3.0 to 3.3] | 3.2 [3.0 to 3.3] | +0.0 [-0.1 to +0.2] | 20 | 19047 / 19107 | no clear effect |
| peaceful: Stage 2 median vs Fighter | 1.44× [1.37× to 1.48×] | 1.44× [1.38× to 1.49×] | +0.010 [-0.067 to +0.085] | 20 | 19047 / 19107 | no clear effect |
| peaceful: Stage 2 by 5 h | 77.5% [75.4% to 79.4%] | 76.8% [74.9% to 79.1%] | -0.003 [-0.039 to +0.021] | 20 | 19690 / 19771 | no clear effect |
| peaceful: Stage 2 by 10 h | 94.0% [92.9% to 95.1%] | 94.2% [93.3% to 95.3%] | -0.001 [-0.011 to +0.017] | 20 | 19690 / 19771 | no clear effect |
| peaceful: Stage 2 by 20 h | 96.8% [96.2% to 97.2%] | 96.7% [96.0% to 97.4%] | -0.001 [-0.010 to +0.010] | 20 | 19690 / 19771 | no clear effect |
| peaceful: Stage 2 by 40 h | 96.8% [96.2% to 97.2%] | 96.7% [96.0% to 97.4%] | -0.001 [-0.010 to +0.010] | 20 | 19690 / 19771 | no clear effect |
| peaceful: share of lives that died | 0.7% [0.5% to 1.4%] | 0.8% [0.4% to 1.5%] | -0.000 [-0.007 to +0.006] | 20 | 19690 / 19771 | no clear effect |
| peaceful: median life h | 20.3 [20.0 to 20.6] | 20.1 [20.0 to 20.5] | -0.1 [-0.4 to +0.3] | 20 | 19690 / 19771 | no clear effect |
| peaceful: median life h (died) | 13.3 [8.4 to 19.8] | 14.1 [9.6 to 19.5] | +1.0 [-4.6 to +6.8] | 20 | 164 / 166 | no clear effect |
| casual: reached Stage 2 | 95.1% [94.4% to 96.0%] | 89.3% [87.8% to 90.7%] | -0.058 [-0.073 to -0.042] | 20 | 18302 / 18468 | real decrease |
| casual: median h to Stage 2 | 3.0 [3.0 to 3.1] | 3.4 [3.3 to 3.5] | +0.4 [+0.2 to +0.5] | 20 | 17408 / 16497 | real increase |
| casual: Stage 2 median vs Fighter | 1.39× [1.34× to 1.43×] | 1.56× [1.51× to 1.58×] | +0.165 [+0.080 to +0.217] | 20 | 17408 / 16497 | real increase |
| casual: Stage 2 by 5 h | 75.7% [74.1% to 76.9%] | 62.8% [60.4% to 64.2%] | -0.126 [-0.152 to -0.114] | 20 | 18302 / 18468 | real decrease |
| casual: Stage 2 by 10 h | 93.0% [91.5% to 93.9%] | 85.3% [84.0% to 87.1%] | -0.077 [-0.095 to -0.060] | 20 | 18302 / 18468 | real decrease |
| casual: Stage 2 by 20 h | 95.1% [94.4% to 96.0%] | 89.3% [87.8% to 90.7%] | -0.058 [-0.073 to -0.042] | 20 | 18302 / 18468 | real decrease |
| casual: Stage 2 by 40 h | 95.1% [94.4% to 96.0%] | 89.3% [87.8% to 90.7%] | -0.058 [-0.073 to -0.042] | 20 | 18302 / 18468 | real decrease |
| casual: share of lives that died | 1.0% [0.4% to 1.6%] | 0.8% [0.3% to 1.1%] | -0.002 [-0.009 to +0.003] | 20 | 18302 / 18468 | no clear effect |
| casual: median life h | 19.3 [19.1 to 19.7] | 19.1 [18.8 to 19.4] | -0.2 [-0.4 to +0.1] | 20 | 18302 / 18468 | no clear effect |
| casual: median life h (died) | 11.3 [8.1 to 14.4] | 11.6 [8.4 to 16.0] | +0.6 [-2.9 to +4.1] | 20 | 185 / 136 | no clear effect |
| human: reached Stage 2 | 95.6% [94.8% to 96.3%] | 95.8% [95.0% to 96.3%] | +0.001 [-0.014 to +0.014] | 20 | 33245 / 28537 | no clear effect |
| human: reached Stage 3 | 52.3% [50.2% to 53.5%] | 52.8% [50.5% to 54.6%] | +0.002 [-0.014 to +0.030] | 20 | 33245 / 28537 | no clear effect |
| human: reached Stage 4 | 27.0% [26.0% to 28.1%] | 27.4% [25.7% to 28.7%] | -0.002 [-0.013 to +0.021] | 20 | 33245 / 28537 | no clear effect |
| human: median h to Stage 2 | 2.4 [2.4 to 2.4] | 2.4 [2.4 to 2.5] | +0.0 [-0.0 to +0.1] | 20 | 31785 / 27317 | no clear effect |
| elf: reached Stage 2 | 90.6% [89.8% to 91.2%] | 91.1% [89.9% to 92.4%] | +0.007 [-0.008 to +0.017] | 20 | 33377 / 28565 | no clear effect |
| elf: reached Stage 3 | 52.9% [51.7% to 55.1%] | 54.6% [52.3% to 56.3%] | +0.013 [-0.012 to +0.038] | 20 | 33377 / 28565 | no clear effect |
| elf: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 33377 / 28565 | no clear effect |
| elf: median h to Stage 2 | 2.6 [2.6 to 2.6] | 2.6 [2.6 to 2.7] | +0.0 [-0.0 to +0.1] | 20 | 30215 / 26029 | no clear effect |
| dwarf: reached Stage 2 | 96.7% [95.9% to 97.2%] | 96.8% [95.9% to 97.3%] | +0.001 [-0.008 to +0.009] | 20 | 33692 / 28519 | no clear effect |
| dwarf: reached Stage 3 | 4.6% [3.7% to 5.3%] | 4.3% [3.3% to 5.1%] | -0.003 [-0.013 to +0.010] | 20 | 33692 / 28519 | no clear effect |
| dwarf: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 33692 / 28519 | no clear effect |
| dwarf: median h to Stage 2 | 3.6 [3.5 to 3.6] | 3.6 [3.5 to 3.7] | +0.0 [-0.1 to +0.1] | 20 | 32564 / 27579 | no clear effect |
| beastfolk: reached Stage 2 | 98.2% [97.8% to 98.7%] | 98.4% [98.0% to 98.9%] | +0.002 [-0.002 to +0.007] | 20 | 33364 / 28435 | no clear effect |
| beastfolk: reached Stage 3 | 64.9% [62.8% to 66.3%] | 64.7% [62.5% to 66.0%] | +0.001 [-0.027 to +0.031] | 20 | 33364 / 28435 | no clear effect |
| beastfolk: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 33364 / 28435 | no clear effect |
| beastfolk: median h to Stage 2 | 2.5 [2.5 to 2.7] | 2.6 [2.5 to 2.7] | +0.0 [-0.1 to +0.1] | 20 | 32757 / 27987 | no clear effect |
| wolf: reached Stage 2 | too few lives | | | | 0 / 22323 | too few lives |
| wolf: reached Stage 3 | too few lives | | | | 0 / 22323 | too few lives |
| wolf: reached Stage 4 | too few lives | | | | 0 / 22323 | too few lives |
| wolf: median h to Stage 2 | too few lives | | | | 0 / 18904 | too few lives |
| hawk: reached Stage 2 | too few lives | | | | 0 / 23719 | too few lives |
| hawk: reached Stage 3 | too few lives | | | | 0 / 23719 | too few lives |
| hawk: reached Stage 4 | too few lives | | | | 0 / 23719 | too few lives |
| hawk: median h to Stage 2 | too few lives | | | | 0 / 21354 | too few lives |
| serpent: reached Stage 2 | too few lives | | | | 0 / 23437 | too few lives |
| serpent: reached Stage 3 | too few lives | | | | 0 / 23437 | too few lives |
| serpent: reached Stage 4 | too few lives | | | | 0 / 23437 | too few lives |
| serpent: median h to Stage 2 | too few lives | | | | 0 / 20181 | too few lives |
| bear: reached Stage 2 | too few lives | | | | 0 / 23231 | too few lives |
| bear: reached Stage 3 | too few lives | | | | 0 / 23231 | too few lives |
| bear: reached Stage 4 | too few lives | | | | 0 / 23231 | too few lives |
| bear: median h to Stage 2 | too few lives | | | | 0 / 16152 | too few lives |
| slime: reached Stage 2 | 84.9% [84.0% to 86.2%] | 84.3% [83.0% to 85.9%] | -0.003 [-0.031 to +0.010] | 20 | 25568 / 21026 | no clear effect |
| slime: reached Stage 3 | 32.9% [31.3% to 34.7%] | 32.5% [31.7% to 35.4%] | -0.001 [-0.025 to +0.026] | 20 | 25568 / 21026 | no clear effect |
| slime: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.1%] | +0.000 [-0.000 to +0.001] | 20 | 25568 / 21026 | no clear effect |
| slime: median h to Stage 2 | 2.0 [1.9 to 2.0] | 2.0 [2.0 to 2.1] | +0.1 [-0.1 to +0.2] | 20 | 21719 / 17753 | no clear effect |
| goblin: reached Stage 2 | 94.4% [93.4% to 95.1%] | 94.7% [93.8% to 95.3%] | +0.002 [-0.008 to +0.019] | 20 | 25557 / 21092 | no clear effect |
| goblin: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 25557 / 21092 | no clear effect |
| goblin: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 25557 / 21092 | no clear effect |
| goblin: median h to Stage 2 | 2.2 [2.2 to 2.3] | 2.2 [2.2 to 2.3] | +0.0 [-0.1 to +0.1] | 20 | 24113 / 19960 | no clear effect |
| mycelium: reached Stage 2 | 76.5% [75.5% to 77.3%] | 77.4% [75.9% to 79.6%] | +0.008 [-0.005 to +0.026] | 20 | 98506 / 22122 | no clear effect |
| mycelium: reached Stage 3 | 72.7% [71.9% to 73.8%] | 73.7% [72.0% to 75.9%] | +0.010 [-0.002 to +0.024] | 20 | 98506 / 22122 | no clear effect |
| mycelium: reached Stage 4 | 16.6% [15.9% to 17.3%] | 17.8% [15.8% to 19.3%] | +0.010 [-0.010 to +0.028] | 20 | 98506 / 22122 | no clear effect |
| mycelium: median h to Stage 2 | 2.1 [2.1 to 2.1] | 2.1 [2.1 to 2.2] | +0.0 [-0.0 to +0.1] | 20 | 75224 / 17131 | no clear effect |
| human: progression vs race average | +1.3% [+0.5% to +2.7%] | +4.8% [+2.5% to +6.4%] | +0.031 [+0.010 to +0.054] | 20 | 33245 / 28537 | real increase |
| elf: progression vs race average | -2.2% [-3.1% to -1.2%] | +0.8% [-0.2% to +1.9%] | +0.029 [+0.022 to +0.040] | 20 | 33377 / 28565 | real increase |
| dwarf: progression vs race average | -5.8% [-6.7% to -4.9%] | -2.8% [-4.6% to -2.0%] | +0.028 [+0.013 to +0.045] | 20 | 33692 / 28519 | real increase |
| beastfolk: progression vs race average | +4.0% [+3.0% to +5.3%] | +7.4% [+6.0% to +8.3%] | +0.032 [+0.011 to +0.046] | 20 | 33364 / 28435 | real increase |
| wolf: progression vs race average | too few lives | | | | 0 / 22323 | too few lives |
| hawk: progression vs race average | too few lives | | | | 0 / 23719 | too few lives |
| serpent: progression vs race average | too few lives | | | | 0 / 23437 | too few lives |
| bear: progression vs race average | too few lives | | | | 0 / 23231 | too few lives |
| slime: progression vs race average | -6.3% [-7.8% to -3.9%] | -3.6% [-4.5% to -1.1%] | +0.030 [+0.011 to +0.056] | 20 | 25568 / 21026 | real increase |
| goblin: progression vs race average | -6.4% [-7.7% to -5.8%] | -3.5% [-4.6% to -1.7%] | +0.026 [+0.015 to +0.056] | 20 | 25557 / 21092 | real increase |
| mycelium: progression vs race average | +15.1% [+14.4% to +16.0%] | +19.1% [+17.9% to +20.9%] | +0.040 [+0.022 to +0.058] | 20 | 98506 / 22122 | real increase |
| life: median h, all lives | 17.6 [17.5 to 17.7] | 18.0 [17.9 to 18.1] | +0.4 [+0.3 to +0.5] | 20 | 283309 / 271006 | real increase |
| life: median h, lives that died | 4.0 [3.9 to 4.2] | 4.4 [4.2 to 4.8] | +0.4 [+0.1 to +0.9] | 20 | 57358 / 34992 | real increase |
| life: share between 6 and 25 h | 75.3% [75.0% to 75.8%] | 80.5% [80.1% to 80.8%] | +0.051 [+0.048 to +0.057] | 20 | 283309 / 271006 | real increase |
| life: share that died | 20.2% [19.9% to 20.8%] | 12.9% [12.5% to 13.3%] | -0.074 [-0.080 to -0.068] | 20 | 283309 / 271006 | real decrease |
| life: share that passed at a shrine | 72.7% [72.2% to 73.0%] | 79.7% [79.3% to 80.1%] | +0.070 [+0.065 to +0.076] | 20 | 283309 / 271006 | real increase |
| deaths: share of lives, combat | 15.5% [15.0% to 15.9%] | 8.7% [8.2% to 9.1%] | -0.069 [-0.074 to -0.062] | 20 | 283309 / 271006 | real decrease |
| deaths: share of lives, hazard | 4.7% [4.5% to 4.9%] | 4.2% [4.0% to 4.4%] | -0.005 [-0.007 to -0.001] | 20 | 283309 / 271006 | real decrease |
| where lives end: share in Stages 3 to 5 | 48.8% [48.3% to 49.3%] | 32.1% [31.7% to 32.9%] | -0.168 [-0.177 to -0.159] | 20 | 283309 / 271006 | real decrease |
| skills per life (median) | 8.0 [8.0 to 8.0] | 8.0 [8.0 to 8.0] | +0.0 [+0.0 to +0.0] | 20 | 283309 / 271006 | no clear effect |
| imprints per life (median) | 3.0 [3.0 to 3.0] | 3.0 [3.0 to 3.0] | +0.0 [+0.0 to +0.0] | 20 | 283309 / 271006 | no clear effect |
| lives per seed | 14165.5 [14087.8 to 14235.5] | 13557.0 [13481.2 to 13600.0] | -612.5 [-714.6 to -505.5] | 20 | 283309 / 271006 | real decrease |

Differences in shares are in fractions (0.05 = 5 percentage points); differences in hours are in hours.
