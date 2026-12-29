# Paired comparison: run 22 to run 28

The same 20 seeds (1 to 20) were run on both code versions. For each metric the difference (run 28 minus run 22) is taken seed by seed, and shown as the median across seeds with its 90% range (5th to 95th percentile). An effect is called real only when that range does not cross zero; otherwise the verdict is "no clear effect". A seed where the metric is undefined in either version (for example no Explorer reached Stage 2) is left out of that metric's pairs, and the number of pairs is shown. A row computed from fewer than 100 lives across a batch, in either version, is marked "too few lives" and not read; the lives behind each statistic are shown.

| Metric | run 22 median [90% range] | run 28 median [90% range] | Difference, run 28 minus run 22 [90% range] | Pairs | Lives behind it (run 22 / run 28) | Verdict |
|---|---|---|---|---|---|---|
| share_stage2_by5h | 78.7% [78.1% to 79.1%] | 71.3% [70.7% to 71.9%] | -0.075 [-0.081 to -0.067] | 20 | 283309 / 281024 | real decrease |
| share_stage2_by10h | 86.2% [85.6% to 86.5%] | 80.8% [80.4% to 81.2%] | -0.052 [-0.059 to -0.047] | 20 | 283309 / 281024 | real decrease |
| share_stage2_by20h | 87.7% [87.2% to 88.1%] | 82.7% [82.1% to 83.0%] | -0.049 [-0.059 to -0.046] | 20 | 283309 / 281024 | real decrease |
| share_stage2_by40h | 87.7% [87.2% to 88.1%] | 82.7% [82.1% to 83.0%] | -0.049 [-0.059 to -0.046] | 20 | 283309 / 281024 | real decrease |
| share_stage3_by5h | 29.6% [29.3% to 30.1%] | 9.8% [9.4% to 10.3%] | -0.199 [-0.203 to -0.194] | 20 | 283309 / 281024 | real decrease |
| share_stage3_by10h | 43.9% [43.5% to 44.8%] | 17.7% [17.3% to 18.2%] | -0.262 [-0.269 to -0.257] | 20 | 283309 / 281024 | real decrease |
| share_stage3_by20h | 48.7% [48.2% to 49.2%] | 20.0% [19.7% to 20.6%] | -0.286 [-0.292 to -0.279] | 20 | 283309 / 281024 | real decrease |
| share_stage3_by40h | 48.8% [48.3% to 49.3%] | 20.1% [19.8% to 20.6%] | -0.286 [-0.293 to -0.280] | 20 | 283309 / 281024 | real decrease |
| share_stage4_by5h | 0.8% [0.7% to 0.8%] | 0.2% [0.2% to 0.2%] | -0.006 [-0.006 to -0.004] | 20 | 283309 / 281024 | real decrease |
| share_stage4_by10h | 4.5% [4.2% to 4.7%] | 1.2% [1.0% to 1.3%] | -0.032 [-0.035 to -0.031] | 20 | 283309 / 281024 | real decrease |
| share_stage4_by20h | 8.4% [8.1% to 8.8%] | 2.8% [2.7% to 3.1%] | -0.056 [-0.058 to -0.054] | 20 | 283309 / 281024 | real decrease |
| share_stage4_by40h | 8.9% [8.7% to 9.2%] | 3.1% [3.0% to 3.3%] | -0.059 [-0.061 to -0.056] | 20 | 283309 / 281024 | real decrease |
| share_stage5_by5h | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [-0.000 to +0.000] | 20 | 283309 / 281024 | no clear effect |
| share_stage5_by10h | 0.6% [0.5% to 0.7%] | 0.3% [0.2% to 0.3%] | -0.003 [-0.004 to -0.002] | 20 | 283309 / 281024 | real decrease |
| share_stage5_by20h | 1.3% [1.2% to 1.5%] | 0.6% [0.5% to 0.7%] | -0.007 [-0.009 to -0.005] | 20 | 283309 / 281024 | real decrease |
| share_stage5_by40h | 1.4% [1.3% to 1.6%] | 0.7% [0.6% to 0.8%] | -0.008 [-0.009 to -0.006] | 20 | 283309 / 281024 | real decrease |
| fighter: reached Stage 2 | 79.9% [79.1% to 80.5%] | 80.3% [79.8% to 80.9%] | +0.005 [-0.003 to +0.012] | 20 | 151986 / 142896 | no clear effect |
| fighter: median h to Stage 2 | 2.2 [2.1 to 2.2] | 2.2 [2.2 to 2.2] | +0.0 [-0.0 to +0.1] | 20 | 121392 / 114795 | no clear effect |
| fighter: Stage 2 by 5 h | 74.6% [73.8% to 75.2%] | 73.6% [73.0% to 74.2%] | -0.011 [-0.016 to -0.002] | 20 | 151986 / 142896 | real decrease |
| fighter: Stage 2 by 10 h | 78.5% [77.6% to 79.2%] | 79.2% [78.6% to 79.6%] | +0.006 [-0.001 to +0.012] | 20 | 151986 / 142896 | no clear effect |
| fighter: Stage 2 by 20 h | 79.9% [79.1% to 80.5%] | 80.3% [79.8% to 80.9%] | +0.005 [-0.003 to +0.012] | 20 | 151986 / 142896 | no clear effect |
| fighter: Stage 2 by 40 h | 79.9% [79.1% to 80.5%] | 80.3% [79.8% to 80.9%] | +0.005 [-0.003 to +0.012] | 20 | 151986 / 142896 | no clear effect |
| fighter: share of lives that died | 34.2% [33.7% to 34.8%] | 23.1% [22.2% to 23.5%] | -0.112 [-0.119 to -0.105] | 20 | 151986 / 142896 | real decrease |
| fighter: median life h | 15.7 [15.6 to 15.8] | 16.3 [16.2 to 16.4] | +0.5 [+0.4 to +0.8] | 20 | 151986 / 142896 | real increase |
| fighter: median life h (died) | 3.8 [3.6 to 3.9] | 4.9 [4.6 to 5.2] | +1.1 [+0.9 to +1.5] | 20 | 52022 / 32884 | real increase |
| explorer: reached Stage 2 | 96.9% [96.6% to 97.6%] | 83.7% [82.7% to 84.4%] | -0.132 [-0.141 to -0.124] | 20 | 59245 / 59984 | real decrease |
| explorer: median h to Stage 2 | 2.1 [2.1 to 2.2] | 2.6 [2.5 to 2.6] | +0.5 [+0.4 to +0.5] | 20 | 57425 / 50180 | real increase |
| explorer: Stage 2 median vs Fighter | 0.97× [0.94× to 1.02×] | 1.18× [1.16× to 1.20×] | +0.209 [+0.174 to +0.231] | 20 | 57425 / 50180 | real increase |
| explorer: Stage 2 by 5 h | 88.7% [87.4% to 89.9%] | 69.2% [67.9% to 69.9%] | -0.196 [-0.212 to -0.179] | 20 | 59245 / 59984 | real decrease |
| explorer: Stage 2 by 10 h | 95.4% [95.0% to 96.0%] | 80.5% [79.6% to 81.5%] | -0.149 [-0.156 to -0.138] | 20 | 59245 / 59984 | real decrease |
| explorer: Stage 2 by 20 h | 96.9% [96.6% to 97.6%] | 83.7% [82.7% to 84.4%] | -0.132 [-0.141 to -0.124] | 20 | 59245 / 59984 | real decrease |
| explorer: Stage 2 by 40 h | 96.9% [96.6% to 97.6%] | 83.7% [82.7% to 84.4%] | -0.132 [-0.141 to -0.124] | 20 | 59245 / 59984 | real decrease |
| explorer: share of lives that died | 7.0% [6.4% to 7.9%] | 4.5% [4.0% to 4.9%] | -0.027 [-0.035 to -0.017] | 20 | 59245 / 59984 | real decrease |
| explorer: median life h | 18.5 [18.3 to 18.8] | 18.1 [18.0 to 18.3] | -0.5 [-0.7 to -0.2] | 20 | 59245 / 59984 | real decrease |
| explorer: median life h (died) | 6.9 [6.5 to 7.8] | 8.9 [7.6 to 10.2] | +1.6 [+0.7 to +3.0] | 20 | 4211 / 2684 | real increase |
| crafter: reached Stage 2 | 97.0% [96.7% to 97.8%] | 88.0% [87.0% to 89.0%] | -0.090 [-0.101 to -0.077] | 20 | 34086 / 37776 | real decrease |
| crafter: median h to Stage 2 | 3.0 [3.0 to 3.1] | 3.1 [3.0 to 3.2] | +0.1 [-0.0 to +0.2] | 20 | 33105 / 33265 | no clear effect |
| crafter: Stage 2 median vs Fighter | 1.38× [1.35× to 1.43×] | 1.41× [1.37× to 1.44×] | +0.028 [-0.051 to +0.083] | 20 | 33105 / 33265 | no clear effect |
| crafter: Stage 2 by 5 h | 81.7% [80.4% to 83.0%] | 74.6% [72.9% to 75.5%] | -0.072 [-0.086 to -0.055] | 20 | 34086 / 37776 | real decrease |
| crafter: Stage 2 by 10 h | 95.4% [94.3% to 96.3%] | 87.0% [86.3% to 88.0%] | -0.083 [-0.095 to -0.071] | 20 | 34086 / 37776 | real decrease |
| crafter: Stage 2 by 20 h | 97.0% [96.7% to 97.8%] | 88.0% [87.0% to 89.0%] | -0.090 [-0.101 to -0.077] | 20 | 34086 / 37776 | real decrease |
| crafter: Stage 2 by 40 h | 97.0% [96.7% to 97.8%] | 88.0% [87.0% to 89.0%] | -0.090 [-0.101 to -0.077] | 20 | 34086 / 37776 | real decrease |
| crafter: share of lives that died | 2.2% [1.5% to 3.3%] | 1.7% [1.2% to 2.3%] | -0.005 [-0.016 to +0.001] | 20 | 34086 / 37776 | no clear effect |
| crafter: median life h | 20.8 [20.6 to 21.0] | 18.7 [18.5 to 18.9] | -2.0 [-2.3 to -1.8] | 20 | 34086 / 37776 | real decrease |
| crafter: median life h (died) | 10.2 [7.4 to 13.0] | 7.7 [5.4 to 10.6] | -2.8 [-7.6 to +2.3] | 20 | 776 / 646 | no clear effect |
| peaceful: reached Stage 2 | 96.8% [96.2% to 97.2%] | 84.8% [83.9% to 86.7%] | -0.119 [-0.130 to -0.095] | 20 | 19690 / 21324 | real decrease |
| peaceful: median h to Stage 2 | 3.1 [3.0 to 3.3] | 3.2 [3.1 to 3.3] | +0.1 [-0.1 to +0.2] | 20 | 19047 / 18136 | no clear effect |
| peaceful: Stage 2 median vs Fighter | 1.44× [1.37× to 1.48×] | 1.47× [1.42× to 1.51×] | +0.042 [-0.046 to +0.106] | 20 | 19047 / 18136 | no clear effect |
| peaceful: Stage 2 by 5 h | 77.5% [75.4% to 79.4%] | 66.9% [65.0% to 70.0%] | -0.106 [-0.128 to -0.069] | 20 | 19690 / 21324 | real decrease |
| peaceful: Stage 2 by 10 h | 94.0% [92.9% to 95.1%] | 83.7% [82.2% to 85.6%] | -0.105 [-0.121 to -0.083] | 20 | 19690 / 21324 | real decrease |
| peaceful: Stage 2 by 20 h | 96.8% [96.2% to 97.2%] | 84.8% [83.9% to 86.7%] | -0.119 [-0.130 to -0.095] | 20 | 19690 / 21324 | real decrease |
| peaceful: Stage 2 by 40 h | 96.8% [96.2% to 97.2%] | 84.8% [83.9% to 86.7%] | -0.119 [-0.130 to -0.095] | 20 | 19690 / 21324 | real decrease |
| peaceful: share of lives that died | 0.7% [0.5% to 1.4%] | 0.9% [0.4% to 1.3%] | +0.001 [-0.008 to +0.005] | 20 | 19690 / 21324 | no clear effect |
| peaceful: median life h | 20.3 [20.0 to 20.6] | 18.7 [18.3 to 18.9] | -1.6 [-2.0 to -1.2] | 20 | 19690 / 21324 | real decrease |
| peaceful: median life h (died) | 13.3 [8.4 to 19.8] | 13.1 [9.0 to 16.4] | +0.4 [-7.4 to +6.9] | 20 | 164 / 187 | no clear effect |
| casual: reached Stage 2 | 95.1% [94.4% to 96.0%] | 83.4% [81.4% to 85.3%] | -0.117 [-0.138 to -0.100] | 20 | 18302 / 19044 | real decrease |
| casual: median h to Stage 2 | 3.0 [3.0 to 3.1] | 3.5 [3.4 to 3.6] | +0.4 [+0.3 to +0.6] | 20 | 17408 / 15870 | real increase |
| casual: Stage 2 median vs Fighter | 1.39× [1.34× to 1.43×] | 1.58× [1.54× to 1.64×] | +0.184 [+0.127 to +0.268] | 20 | 17408 / 15870 | real increase |
| casual: Stage 2 by 5 h | 75.7% [74.1% to 76.9%] | 59.3% [57.2% to 60.6%] | -0.164 [-0.197 to -0.144] | 20 | 18302 / 19044 | real decrease |
| casual: Stage 2 by 10 h | 93.0% [91.5% to 93.9%] | 79.0% [76.6% to 81.3%] | -0.138 [-0.166 to -0.115] | 20 | 18302 / 19044 | real decrease |
| casual: Stage 2 by 20 h | 95.1% [94.4% to 96.0%] | 83.4% [81.4% to 85.3%] | -0.117 [-0.138 to -0.100] | 20 | 18302 / 19044 | real decrease |
| casual: Stage 2 by 40 h | 95.1% [94.4% to 96.0%] | 83.4% [81.4% to 85.3%] | -0.117 [-0.138 to -0.100] | 20 | 18302 / 19044 | real decrease |
| casual: share of lives that died | 1.0% [0.4% to 1.6%] | 0.6% [0.4% to 1.0%] | -0.003 [-0.011 to +0.004] | 20 | 18302 / 19044 | no clear effect |
| casual: median life h | 19.3 [19.1 to 19.7] | 18.4 [18.2 to 18.8] | -0.8 [-1.3 to -0.5] | 20 | 18302 / 19044 | real decrease |
| casual: median life h (died) | 11.3 [8.1 to 14.4] | 9.6 [5.5 to 13.0] | -1.6 [-6.7 to +2.0] | 20 | 185 / 125 | no clear effect |
| human: reached Stage 2 | 95.6% [94.8% to 96.3%] | 96.5% [95.4% to 97.4%] | +0.007 [-0.006 to +0.021] | 20 | 33245 / 17307 | no clear effect |
| human: reached Stage 3 | 52.3% [50.2% to 53.5%] | 52.9% [49.8% to 54.6%] | +0.010 [-0.033 to +0.028] | 20 | 33245 / 17307 | no clear effect |
| human: reached Stage 4 | 27.0% [26.0% to 28.1%] | 27.6% [25.3% to 29.8%] | +0.005 [-0.012 to +0.027] | 20 | 33245 / 17307 | no clear effect |
| human: median h to Stage 2 | 2.4 [2.4 to 2.4] | 2.4 [2.3 to 2.5] | +0.0 [-0.0 to +0.1] | 20 | 31785 / 16672 | no clear effect |
| elf: reached Stage 2 | 90.6% [89.8% to 91.2%] | 91.8% [90.9% to 93.1%] | +0.015 [+0.005 to +0.025] | 20 | 33377 / 17519 | real increase |
| elf: reached Stage 3 | 52.9% [51.7% to 55.1%] | 56.0% [54.1% to 58.8%] | +0.036 [-0.010 to +0.063] | 20 | 33377 / 17519 | no clear effect |
| elf: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 33377 / 17519 | no clear effect |
| elf: median h to Stage 2 | 2.6 [2.6 to 2.6] | 2.7 [2.6 to 2.7] | +0.0 [-0.0 to +0.1] | 20 | 30215 / 16113 | no clear effect |
| dwarf: reached Stage 2 | 96.7% [95.9% to 97.2%] | 96.7% [95.9% to 97.5%] | +0.002 [-0.007 to +0.010] | 20 | 33692 / 17288 | no clear effect |
| dwarf: reached Stage 3 | 4.6% [3.7% to 5.3%] | 4.4% [2.9% to 5.0%] | -0.004 [-0.018 to +0.009] | 20 | 33692 / 17288 | no clear effect |
| dwarf: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 33692 / 17288 | no clear effect |
| dwarf: median h to Stage 2 | 3.6 [3.5 to 3.6] | 3.5 [3.3 to 3.7] | -0.0 [-0.3 to +0.1] | 20 | 32564 / 16733 | no clear effect |
| beastfolk: reached Stage 2 | 98.2% [97.8% to 98.7%] | 98.6% [98.1% to 99.2%] | +0.005 [-0.002 to +0.011] | 20 | 33364 / 17307 | no clear effect |
| beastfolk: reached Stage 3 | 64.9% [62.8% to 66.3%] | 65.2% [62.7% to 67.4%] | +0.002 [-0.038 to +0.038] | 20 | 33364 / 17307 | no clear effect |
| beastfolk: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 33364 / 17307 | no clear effect |
| beastfolk: median h to Stage 2 | 2.5 [2.5 to 2.7] | 2.6 [2.5 to 2.7] | +0.1 [-0.1 to +0.2] | 20 | 32757 / 17067 | no clear effect |
| wolf: reached Stage 2 | too few lives | | | | 0 / 11812 | too few lives |
| wolf: reached Stage 3 | too few lives | | | | 0 / 11812 | too few lives |
| wolf: reached Stage 4 | too few lives | | | | 0 / 11812 | too few lives |
| wolf: median h to Stage 2 | too few lives | | | | 0 / 10059 | too few lives |
| hawk: reached Stage 2 | too few lives | | | | 0 / 7958 | too few lives |
| hawk: reached Stage 3 | too few lives | | | | 0 / 7958 | too few lives |
| hawk: reached Stage 4 | too few lives | | | | 0 / 7958 | too few lives |
| hawk: median h to Stage 2 | too few lives | | | | 0 / 7200 | too few lives |
| serpent: reached Stage 2 | too few lives | | | | 0 / 7863 | too few lives |
| serpent: reached Stage 3 | too few lives | | | | 0 / 7863 | too few lives |
| serpent: reached Stage 4 | too few lives | | | | 0 / 7863 | too few lives |
| serpent: median h to Stage 2 | too few lives | | | | 0 / 6824 | too few lives |
| bear: reached Stage 2 | too few lives | | | | 0 / 7749 | too few lives |
| bear: reached Stage 3 | too few lives | | | | 0 / 7749 | too few lives |
| bear: reached Stage 4 | too few lives | | | | 0 / 7749 | too few lives |
| bear: median h to Stage 2 | too few lives | | | | 0 / 5402 | too few lives |
| slime: reached Stage 2 | 84.9% [84.0% to 86.2%] | 85.0% [82.6% to 86.8%] | -0.001 [-0.025 to +0.018] | 20 | 25568 / 12001 | no clear effect |
| slime: reached Stage 3 | 32.9% [31.3% to 34.7%] | 33.2% [30.2% to 36.9%] | +0.010 [-0.045 to +0.040] | 20 | 25568 / 12001 | no clear effect |
| slime: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [-0.000 to +0.000] | 20 | 25568 / 12001 | no clear effect |
| slime: median h to Stage 2 | 2.0 [1.9 to 2.0] | 2.0 [1.9 to 2.2] | +0.0 [-0.0 to +0.2] | 20 | 21719 / 10175 | no clear effect |
| goblin: reached Stage 2 | 94.4% [93.4% to 95.1%] | 94.4% [93.1% to 95.0%] | -0.000 [-0.013 to +0.011] | 20 | 25557 / 11871 | no clear effect |
| goblin: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 25557 / 11871 | no clear effect |
| goblin: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 25557 / 11871 | no clear effect |
| goblin: median h to Stage 2 | 2.2 [2.2 to 2.3] | 2.3 [2.1 to 2.3] | +0.0 [-0.1 to +0.1] | 20 | 24113 / 11188 | no clear effect |
| lamia: reached Stage 2 | too few lives | | | | 0 / 7496 | too few lives |
| lamia: reached Stage 3 | too few lives | | | | 0 / 7496 | too few lives |
| lamia: reached Stage 4 | too few lives | | | | 0 / 7496 | too few lives |
| lamia: median h to Stage 2 | too few lives | | | | 0 / 7207 | too few lives |
| ogre: reached Stage 2 | too few lives | | | | 0 / 7839 | too few lives |
| ogre: reached Stage 3 | too few lives | | | | 0 / 7839 | too few lives |
| ogre: reached Stage 4 | too few lives | | | | 0 / 7839 | too few lives |
| ogre: median h to Stage 2 | too few lives | | | | 0 / 7727 | too few lives |
| wisp: reached Stage 2 | too few lives | | | | 0 / 11750 | too few lives |
| wisp: reached Stage 3 | too few lives | | | | 0 / 11750 | too few lives |
| wisp: reached Stage 4 | too few lives | | | | 0 / 11750 | too few lives |
| wisp: median h to Stage 2 | too few lives | | | | 0 / 9970 | too few lives |
| dryad: reached Stage 2 | too few lives | | | | 0 / 7716 | too few lives |
| dryad: reached Stage 3 | too few lives | | | | 0 / 7716 | too few lives |
| dryad: reached Stage 4 | too few lives | | | | 0 / 7716 | too few lives |
| dryad: median h to Stage 2 | too few lives | | | | 0 / 7146 | too few lives |
| elemental: reached Stage 2 | too few lives | | | | 0 / 7737 | too few lives |
| elemental: reached Stage 3 | too few lives | | | | 0 / 7737 | too few lives |
| elemental: reached Stage 4 | too few lives | | | | 0 / 7737 | too few lives |
| elemental: median h to Stage 2 | too few lives | | | | 0 / 5559 | too few lives |
| fae: reached Stage 2 | too few lives | | | | 0 / 7293 | too few lives |
| fae: reached Stage 3 | too few lives | | | | 0 / 7293 | too few lives |
| fae: reached Stage 4 | too few lives | | | | 0 / 7293 | too few lives |
| fae: median h to Stage 2 | too few lives | | | | 0 / 6795 | too few lives |
| mycelium: reached Stage 2 | 76.5% [75.5% to 77.3%] | 77.5% [74.5% to 79.7%] | +0.013 [-0.017 to +0.034] | 20 | 98506 / 7725 | no clear effect |
| mycelium: reached Stage 3 | 72.7% [71.9% to 73.8%] | 74.0% [70.2% to 76.9%] | +0.013 [-0.022 to +0.035] | 20 | 98506 / 7725 | no clear effect |
| mycelium: reached Stage 4 | 16.6% [15.9% to 17.3%] | 16.3% [14.5% to 18.2%] | -0.003 [-0.026 to +0.018] | 20 | 98506 / 7725 | no clear effect |
| mycelium: median h to Stage 2 | 2.1 [2.1 to 2.1] | 2.1 [2.0 to 2.2] | +0.0 [-0.1 to +0.1] | 20 | 75224 / 5976 | no clear effect |
| clay_golem: reached Stage 2 | too few lives | | | | 0 / 11355 | too few lives |
| clay_golem: reached Stage 3 | too few lives | | | | 0 / 11355 | too few lives |
| clay_golem: reached Stage 4 | too few lives | | | | 0 / 11355 | too few lives |
| clay_golem: median h to Stage 2 | too few lives | | | | 0 / 1260 | too few lives |
| clockwork: reached Stage 2 | too few lives | | | | 0 / 7822 | too few lives |
| clockwork: reached Stage 3 | too few lives | | | | 0 / 7822 | too few lives |
| clockwork: reached Stage 4 | too few lives | | | | 0 / 7822 | too few lives |
| clockwork: median h to Stage 2 | too few lives | | | | 0 / 7693 | too few lives |
| living_armor: reached Stage 2 | too few lives | | | | 0 / 7521 | too few lives |
| living_armor: reached Stage 3 | too few lives | | | | 0 / 7521 | too few lives |
| living_armor: reached Stage 4 | too few lives | | | | 0 / 7521 | too few lives |
| living_armor: median h to Stage 2 | too few lives | | | | 0 / 168 | too few lives |
| homunculus: reached Stage 2 | too few lives | | | | 0 / 7308 | too few lives |
| homunculus: reached Stage 3 | too few lives | | | | 0 / 7308 | too few lives |
| homunculus: reached Stage 4 | too few lives | | | | 0 / 7308 | too few lives |
| homunculus: median h to Stage 2 | too few lives | | | | 0 / 6619 | too few lives |
| skeleton: reached Stage 2 | too few lives | | | | 0 / 11683 | too few lives |
| skeleton: reached Stage 3 | too few lives | | | | 0 / 11683 | too few lives |
| skeleton: reached Stage 4 | too few lives | | | | 0 / 11683 | too few lives |
| skeleton: median h to Stage 2 | too few lives | | | | 0 / 11081 | too few lives |
| ghoul: reached Stage 2 | too few lives | | | | 0 / 11809 | too few lives |
| ghoul: reached Stage 3 | too few lives | | | | 0 / 11809 | too few lives |
| ghoul: reached Stage 4 | too few lives | | | | 0 / 11809 | too few lives |
| ghoul: median h to Stage 2 | too few lives | | | | 0 / 7937 | too few lives |
| revenant: reached Stage 2 | too few lives | | | | 0 / 7639 | too few lives |
| revenant: reached Stage 3 | too few lives | | | | 0 / 7639 | too few lives |
| revenant: reached Stage 4 | too few lives | | | | 0 / 7639 | too few lives |
| revenant: median h to Stage 2 | too few lives | | | | 0 / 609 | too few lives |
| banshee: reached Stage 2 | too few lives | | | | 0 / 7214 | too few lives |
| banshee: reached Stage 3 | too few lives | | | | 0 / 7214 | too few lives |
| banshee: reached Stage 4 | too few lives | | | | 0 / 7214 | too few lives |
| banshee: median h to Stage 2 | too few lives | | | | 0 / 7066 | too few lives |
| wyrmling: reached Stage 2 | too few lives | | | | 0 / 7497 | too few lives |
| wyrmling: reached Stage 3 | too few lives | | | | 0 / 7497 | too few lives |
| wyrmling: reached Stage 4 | too few lives | | | | 0 / 7497 | too few lives |
| wyrmling: median h to Stage 2 | too few lives | | | | 0 / 7366 | too few lives |
| drake: reached Stage 2 | too few lives | | | | 0 / 7451 | too few lives |
| drake: reached Stage 3 | too few lives | | | | 0 / 7451 | too few lives |
| drake: reached Stage 4 | too few lives | | | | 0 / 7451 | too few lives |
| drake: median h to Stage 2 | too few lives | | | | 0 / 7290 | too few lives |
| wyvern: reached Stage 2 | too few lives | | | | 0 / 7494 | too few lives |
| wyvern: reached Stage 3 | too few lives | | | | 0 / 7494 | too few lives |
| wyvern: reached Stage 4 | too few lives | | | | 0 / 7494 | too few lives |
| wyvern: median h to Stage 2 | too few lives | | | | 0 / 7344 | too few lives |
| human: progression vs race average | +1.3% [+0.5% to +2.7%] | +7.4% [+5.3% to +11.8%] | +0.060 [+0.039 to +0.104] | 20 | 33245 / 17307 | real increase |
| elf: progression vs race average | -2.2% [-3.1% to -1.2%] | +5.0% [+3.6% to +6.3%] | +0.072 [+0.057 to +0.085] | 20 | 33377 / 17519 | real increase |
| dwarf: progression vs race average | -5.8% [-6.7% to -4.9%] | +0.6% [-0.9% to +2.2%] | +0.066 [+0.043 to +0.081] | 20 | 33692 / 17288 | real increase |
| beastfolk: progression vs race average | +4.0% [+3.0% to +5.3%] | +10.8% [+8.8% to +12.9%] | +0.067 [+0.041 to +0.086] | 20 | 33364 / 17307 | real increase |
| wolf: progression vs race average | too few lives | | | | 0 / 11812 | too few lives |
| hawk: progression vs race average | too few lives | | | | 0 / 7958 | too few lives |
| serpent: progression vs race average | too few lives | | | | 0 / 7863 | too few lives |
| bear: progression vs race average | too few lives | | | | 0 / 7749 | too few lives |
| slime: progression vs race average | -6.3% [-7.8% to -3.9%] | +3.0% [-0.8% to +4.6%] | +0.088 [+0.060 to +0.111] | 20 | 25568 / 12001 | real increase |
| goblin: progression vs race average | -6.4% [-7.7% to -5.8%] | +1.8% [-0.2% to +4.2%] | +0.080 [+0.058 to +0.109] | 20 | 25557 / 11871 | real increase |
| lamia: progression vs race average | too few lives | | | | 0 / 7496 | too few lives |
| ogre: progression vs race average | too few lives | | | | 0 / 7839 | too few lives |
| wisp: progression vs race average | too few lives | | | | 0 / 11750 | too few lives |
| dryad: progression vs race average | too few lives | | | | 0 / 7716 | too few lives |
| elemental: progression vs race average | too few lives | | | | 0 / 7737 | too few lives |
| fae: progression vs race average | too few lives | | | | 0 / 7293 | too few lives |
| mycelium: progression vs race average | +15.1% [+14.4% to +16.0%] | +25.7% [+23.3% to +28.5%] | +0.106 [+0.087 to +0.130] | 20 | 98506 / 7725 | real increase |
| clay_golem: progression vs race average | too few lives | | | | 0 / 11355 | too few lives |
| clockwork: progression vs race average | too few lives | | | | 0 / 7822 | too few lives |
| living_armor: progression vs race average | too few lives | | | | 0 / 7521 | too few lives |
| homunculus: progression vs race average | too few lives | | | | 0 / 7308 | too few lives |
| skeleton: progression vs race average | too few lives | | | | 0 / 11683 | too few lives |
| ghoul: progression vs race average | too few lives | | | | 0 / 11809 | too few lives |
| revenant: progression vs race average | too few lives | | | | 0 / 7639 | too few lives |
| banshee: progression vs race average | too few lives | | | | 0 / 7214 | too few lives |
| wyrmling: progression vs race average | too few lives | | | | 0 / 7497 | too few lives |
| drake: progression vs race average | too few lives | | | | 0 / 7451 | too few lives |
| wyvern: progression vs race average | too few lives | | | | 0 / 7494 | too few lives |
| life: median h, all lives | 17.6 [17.5 to 17.7] | 17.4 [17.3 to 17.5] | -0.3 [-0.3 to -0.2] | 20 | 283309 / 281024 | real decrease |
| life: median h, lives that died | 4.0 [3.9 to 4.2] | 5.4 [5.1 to 5.6] | +1.3 [+1.0 to +1.6] | 20 | 57358 / 36526 | real increase |
| life: share between 6 and 25 h | 75.3% [75.0% to 75.8%] | 83.9% [83.5% to 84.3%] | +0.086 [+0.082 to +0.090] | 20 | 283309 / 281024 | real increase |
| life: share that died | 20.2% [19.9% to 20.8%] | 13.0% [12.6% to 13.3%] | -0.072 [-0.077 to -0.068] | 20 | 283309 / 281024 | real decrease |
| life: share that passed at a shrine | 72.7% [72.2% to 73.0%] | 79.9% [79.6% to 80.3%] | +0.072 [+0.067 to +0.076] | 20 | 283309 / 281024 | real increase |
| deaths: share of lives, combat | 15.5% [15.0% to 15.9%] | 8.8% [8.5% to 9.2%] | -0.068 [-0.075 to -0.062] | 20 | 283309 / 281024 | real decrease |
| deaths: share of lives, hazard | 4.7% [4.5% to 4.9%] | 4.2% [4.0% to 4.4%] | -0.005 [-0.008 to -0.002] | 20 | 283309 / 281024 | real decrease |
| where lives end: share in Stages 3 to 5 | 48.8% [48.3% to 49.3%] | 20.1% [19.8% to 20.6%] | -0.286 [-0.293 to -0.280] | 20 | 283309 / 281024 | real decrease |
| skills per life (median) | 8.0 [8.0 to 8.0] | 7.0 [7.0 to 7.0] | -1.0 [-1.0 to -1.0] | 20 | 283309 / 281024 | real decrease |
| imprints per life (median) | 3.0 [3.0 to 3.0] | 3.0 [3.0 to 3.0] | +0.0 [+0.0 to +0.0] | 20 | 283309 / 281024 | no clear effect |
| lives per seed | 14165.5 [14087.8 to 14235.5] | 14043.0 [13993.9 to 14136.2] | -114.5 [-200.4 to -24.8] | 20 | 283309 / 281024 | real decrease |

Differences in shares are in fractions (0.05 = 5 percentage points); differences in hours are in hours.
