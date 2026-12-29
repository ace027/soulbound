# Paired comparison: run 27 to run 28

The same 20 seeds (1 to 20) were run on both code versions. For each metric the difference (run 28 minus run 27) is taken seed by seed, and shown as the median across seeds with its 90% range (5th to 95th percentile). An effect is called real only when that range does not cross zero; otherwise the verdict is "no clear effect". A seed where the metric is undefined in either version (for example no Explorer reached Stage 2) is left out of that metric's pairs, and the number of pairs is shown. A row computed from fewer than 100 lives across a batch, in either version, is marked "too few lives" and not read; the lives behind each statistic are shown.

| Metric | run 27 median [90% range] | run 28 median [90% range] | Difference, run 28 minus run 27 [90% range] | Pairs | Lives behind it (run 27 / run 28) | Verdict |
|---|---|---|---|---|---|---|
| share_stage2_by5h | 70.1% [69.6% to 70.8%] | 71.3% [70.7% to 71.9%] | +0.011 [+0.006 to +0.016] | 20 | 281979 / 281024 | real increase |
| share_stage2_by10h | 80.5% [80.0% to 80.9%] | 80.8% [80.4% to 81.2%] | +0.004 [+0.000 to +0.009] | 20 | 281979 / 281024 | real increase |
| share_stage2_by20h | 82.4% [82.0% to 82.9%] | 82.7% [82.1% to 83.0%] | +0.004 [-0.002 to +0.008] | 20 | 281979 / 281024 | no clear effect |
| share_stage2_by40h | 82.4% [82.0% to 82.9%] | 82.7% [82.1% to 83.0%] | +0.004 [-0.002 to +0.008] | 20 | 281979 / 281024 | no clear effect |
| share_stage3_by5h | 7.9% [7.6% to 8.2%] | 9.8% [9.4% to 10.3%] | +0.019 [+0.014 to +0.023] | 20 | 281979 / 281024 | real increase |
| share_stage3_by10h | 15.1% [15.0% to 15.5%] | 17.7% [17.3% to 18.2%] | +0.025 [+0.021 to +0.030] | 20 | 281979 / 281024 | real increase |
| share_stage3_by20h | 17.5% [17.3% to 17.9%] | 20.0% [19.7% to 20.6%] | +0.024 [+0.020 to +0.032] | 20 | 281979 / 281024 | real increase |
| share_stage3_by40h | 17.6% [17.3% to 18.0%] | 20.1% [19.8% to 20.6%] | +0.025 [+0.020 to +0.032] | 20 | 281979 / 281024 | real increase |
| share_stage4_by5h | 0.2% [0.2% to 0.3%] | 0.2% [0.2% to 0.2%] | -0.000 [-0.001 to +0.001] | 20 | 281979 / 281024 | no clear effect |
| share_stage4_by10h | 1.2% [1.1% to 1.3%] | 1.2% [1.0% to 1.3%] | -0.000 [-0.002 to +0.002] | 20 | 281979 / 281024 | no clear effect |
| share_stage4_by20h | 2.9% [2.7% to 3.1%] | 2.8% [2.7% to 3.1%] | +0.000 [-0.002 to +0.001] | 20 | 281979 / 281024 | no clear effect |
| share_stage4_by40h | 3.2% [3.0% to 3.3%] | 3.1% [3.0% to 3.3%] | -0.000 [-0.002 to +0.002] | 20 | 281979 / 281024 | no clear effect |
| share_stage5_by5h | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 281979 / 281024 | no clear effect |
| share_stage5_by10h | 0.3% [0.2% to 0.3%] | 0.3% [0.2% to 0.3%] | -0.000 [-0.001 to +0.001] | 20 | 281979 / 281024 | no clear effect |
| share_stage5_by20h | 0.6% [0.5% to 0.7%] | 0.6% [0.5% to 0.7%] | -0.000 [-0.001 to +0.001] | 20 | 281979 / 281024 | no clear effect |
| share_stage5_by40h | 0.7% [0.6% to 0.8%] | 0.7% [0.6% to 0.8%] | -0.000 [-0.001 to +0.001] | 20 | 281979 / 281024 | no clear effect |
| fighter: reached Stage 2 | 80.1% [79.7% to 80.5%] | 80.3% [79.8% to 80.9%] | +0.003 [-0.004 to +0.009] | 20 | 143652 / 142896 | no clear effect |
| fighter: median h to Stage 2 | 2.3 [2.3 to 2.3] | 2.2 [2.2 to 2.2] | -0.1 [-0.1 to -0.0] | 20 | 115068 / 114795 | real decrease |
| fighter: Stage 2 by 5 h | 71.9% [71.4% to 72.4%] | 73.6% [73.0% to 74.2%] | +0.017 [+0.009 to +0.025] | 20 | 143652 / 142896 | real increase |
| fighter: Stage 2 by 10 h | 78.9% [78.3% to 79.4%] | 79.2% [78.6% to 79.6%] | +0.002 [-0.003 to +0.009] | 20 | 143652 / 142896 | no clear effect |
| fighter: Stage 2 by 20 h | 80.1% [79.7% to 80.5%] | 80.3% [79.8% to 80.9%] | +0.003 [-0.004 to +0.009] | 20 | 143652 / 142896 | no clear effect |
| fighter: Stage 2 by 40 h | 80.1% [79.7% to 80.5%] | 80.3% [79.8% to 80.9%] | +0.003 [-0.004 to +0.009] | 20 | 143652 / 142896 | no clear effect |
| fighter: share of lives that died | 23.8% [23.1% to 24.4%] | 23.1% [22.2% to 23.5%] | -0.007 [-0.019 to +0.003] | 20 | 143652 / 142896 | no clear effect |
| fighter: median life h | 16.2 [16.1 to 16.4] | 16.3 [16.2 to 16.4] | +0.0 [-0.1 to +0.2] | 20 | 143652 / 142896 | no clear effect |
| fighter: median life h (died) | 4.8 [4.5 to 5.2] | 4.9 [4.6 to 5.2] | +0.1 [-0.3 to +0.5] | 20 | 34172 / 32884 | no clear effect |
| explorer: reached Stage 2 | 83.3% [82.7% to 83.9%] | 83.7% [82.7% to 84.4%] | +0.006 [-0.004 to +0.010] | 20 | 59844 / 59984 | no clear effect |
| explorer: median h to Stage 2 | 2.6 [2.5 to 2.7] | 2.6 [2.5 to 2.6] | -0.0 [-0.1 to +0.1] | 20 | 49875 / 50180 | no clear effect |
| explorer: Stage 2 median vs Fighter | 1.13× [1.10× to 1.16×] | 1.18× [1.16× to 1.20×] | +0.043 [+0.016 to +0.081] | 20 | 49875 / 50180 | real increase |
| explorer: Stage 2 by 5 h | 67.8% [66.4% to 69.1%] | 69.2% [67.9% to 69.9%] | +0.013 [+0.001 to +0.022] | 20 | 59844 / 59984 | real increase |
| explorer: Stage 2 by 10 h | 79.8% [78.8% to 80.2%] | 80.5% [79.6% to 81.5%] | +0.009 [-0.003 to +0.017] | 20 | 59844 / 59984 | no clear effect |
| explorer: Stage 2 by 20 h | 83.3% [82.7% to 83.9%] | 83.7% [82.7% to 84.4%] | +0.006 [-0.004 to +0.010] | 20 | 59844 / 59984 | no clear effect |
| explorer: Stage 2 by 40 h | 83.3% [82.7% to 83.9%] | 83.7% [82.7% to 84.4%] | +0.006 [-0.004 to +0.010] | 20 | 59844 / 59984 | no clear effect |
| explorer: share of lives that died | 4.5% [3.9% to 5.3%] | 4.5% [4.0% to 4.9%] | -0.001 [-0.006 to +0.006] | 20 | 59844 / 59984 | no clear effect |
| explorer: median life h | 18.1 [18.0 to 18.3] | 18.1 [18.0 to 18.3] | +0.0 [-0.2 to +0.2] | 20 | 59844 / 59984 | no clear effect |
| explorer: median life h (died) | 9.0 [8.3 to 10.0] | 8.9 [7.6 to 10.2] | -0.0 [-1.9 to +1.5] | 20 | 2695 / 2684 | no clear effect |
| crafter: reached Stage 2 | 88.0% [87.0% to 89.0%] | 88.0% [87.0% to 89.0%] | +0.003 [-0.011 to +0.012] | 20 | 37910 / 37776 | no clear effect |
| crafter: median h to Stage 2 | 3.1 [3.0 to 3.1] | 3.1 [3.0 to 3.2] | +0.1 [-0.0 to +0.1] | 20 | 33340 / 33265 | no clear effect |
| crafter: Stage 2 median vs Fighter | 1.33× [1.28× to 1.37×] | 1.41× [1.37× to 1.44×] | +0.084 [+0.029 to +0.135] | 20 | 33340 / 33265 | real increase |
| crafter: Stage 2 by 5 h | 75.2% [73.2% to 76.5%] | 74.6% [72.9% to 75.5%] | -0.010 [-0.020 to +0.012] | 20 | 37910 / 37776 | no clear effect |
| crafter: Stage 2 by 10 h | 86.9% [85.7% to 88.1%] | 87.0% [86.3% to 88.0%] | +0.004 [-0.009 to +0.013] | 20 | 37910 / 37776 | no clear effect |
| crafter: Stage 2 by 20 h | 88.0% [87.0% to 89.0%] | 88.0% [87.0% to 89.0%] | +0.003 [-0.011 to +0.012] | 20 | 37910 / 37776 | no clear effect |
| crafter: Stage 2 by 40 h | 88.0% [87.0% to 89.0%] | 88.0% [87.0% to 89.0%] | +0.003 [-0.011 to +0.012] | 20 | 37910 / 37776 | no clear effect |
| crafter: share of lives that died | 1.7% [1.4% to 2.1%] | 1.7% [1.2% to 2.3%] | -0.001 [-0.006 to +0.005] | 20 | 37910 / 37776 | no clear effect |
| crafter: median life h | 18.6 [18.4 to 18.8] | 18.7 [18.5 to 18.9] | +0.1 [-0.3 to +0.3] | 20 | 37910 / 37776 | no clear effect |
| crafter: median life h (died) | 8.6 [5.9 to 10.7] | 7.7 [5.4 to 10.6] | -0.9 [-4.1 to +3.1] | 20 | 651 / 646 | no clear effect |
| peaceful: reached Stage 2 | 84.6% [82.7% to 86.9%] | 84.8% [83.9% to 86.7%] | +0.006 [-0.022 to +0.034] | 20 | 21476 / 21324 | no clear effect |
| peaceful: median h to Stage 2 | 3.1 [3.0 to 3.3] | 3.2 [3.1 to 3.3] | +0.1 [-0.0 to +0.2] | 20 | 18151 / 18136 | no clear effect |
| peaceful: Stage 2 median vs Fighter | 1.37× [1.32× to 1.44×] | 1.47× [1.42× to 1.51×] | +0.098 [+0.013 to +0.154] | 20 | 18151 / 18136 | real increase |
| peaceful: Stage 2 by 5 h | 67.7% [66.8% to 69.9%] | 66.9% [65.0% to 70.0%] | -0.012 [-0.029 to +0.027] | 20 | 21476 / 21324 | no clear effect |
| peaceful: Stage 2 by 10 h | 83.3% [81.2% to 85.4%] | 83.7% [82.2% to 85.6%] | +0.011 [-0.019 to +0.036] | 20 | 21476 / 21324 | no clear effect |
| peaceful: Stage 2 by 20 h | 84.6% [82.7% to 86.9%] | 84.8% [83.9% to 86.7%] | +0.006 [-0.022 to +0.034] | 20 | 21476 / 21324 | no clear effect |
| peaceful: Stage 2 by 40 h | 84.6% [82.7% to 86.9%] | 84.8% [83.9% to 86.7%] | +0.006 [-0.022 to +0.034] | 20 | 21476 / 21324 | no clear effect |
| peaceful: share of lives that died | 1.0% [0.7% to 1.4%] | 0.9% [0.4% to 1.3%] | -0.002 [-0.007 to +0.005] | 20 | 21476 / 21324 | no clear effect |
| peaceful: median life h | 18.6 [18.3 to 19.0] | 18.7 [18.3 to 18.9] | +0.1 [-0.3 to +0.4] | 20 | 21476 / 21324 | no clear effect |
| peaceful: median life h (died) | 11.9 [9.7 to 14.3] | 13.1 [9.0 to 16.4] | +1.5 [-3.3 to +5.9] | 20 | 215 / 187 | no clear effect |
| casual: reached Stage 2 | 82.5% [80.3% to 84.6%] | 83.4% [81.4% to 85.3%] | +0.007 [-0.019 to +0.029] | 20 | 19097 / 19044 | no clear effect |
| casual: median h to Stage 2 | 3.5 [3.4 to 3.6] | 3.5 [3.4 to 3.6] | -0.0 [-0.1 to +0.1] | 20 | 15795 / 15870 | no clear effect |
| casual: Stage 2 median vs Fighter | 1.53× [1.48× to 1.59×] | 1.58× [1.54× to 1.64×] | +0.064 [-0.000 to +0.114] | 20 | 15795 / 15870 | no clear effect |
| casual: Stage 2 by 5 h | 56.6% [55.4% to 59.3%] | 59.3% [57.2% to 60.6%] | +0.018 [-0.008 to +0.038] | 20 | 19097 / 19044 | no clear effect |
| casual: Stage 2 by 10 h | 77.9% [75.8% to 80.1%] | 79.0% [76.6% to 81.3%] | +0.012 [-0.006 to +0.033] | 20 | 19097 / 19044 | no clear effect |
| casual: Stage 2 by 20 h | 82.5% [80.3% to 84.6%] | 83.4% [81.4% to 85.3%] | +0.007 [-0.019 to +0.029] | 20 | 19097 / 19044 | no clear effect |
| casual: Stage 2 by 40 h | 82.5% [80.3% to 84.6%] | 83.4% [81.4% to 85.3%] | +0.007 [-0.019 to +0.029] | 20 | 19097 / 19044 | no clear effect |
| casual: share of lives that died | 0.8% [0.4% to 1.1%] | 0.6% [0.4% to 1.0%] | -0.001 [-0.004 to +0.002] | 20 | 19097 / 19044 | no clear effect |
| casual: median life h | 18.4 [18.1 to 18.8] | 18.4 [18.2 to 18.8] | +0.0 [-0.2 to +0.5] | 20 | 19097 / 19044 | no clear effect |
| casual: median life h (died) | 8.9 [5.0 to 14.5] | 9.6 [5.5 to 13.0] | -0.1 [-4.5 to +5.7] | 20 | 149 / 125 | no clear effect |
| human: reached Stage 2 | 96.5% [95.6% to 97.8%] | 96.5% [95.4% to 97.4%] | -0.005 [-0.014 to +0.012] | 20 | 17344 / 17307 | no clear effect |
| human: reached Stage 3 | 52.8% [50.6% to 55.3%] | 52.9% [49.8% to 54.6%] | -0.005 [-0.035 to +0.019] | 20 | 17344 / 17307 | no clear effect |
| human: reached Stage 4 | 27.7% [26.1% to 30.4%] | 27.6% [25.3% to 29.8%] | -0.005 [-0.018 to +0.029] | 20 | 17344 / 17307 | no clear effect |
| human: median h to Stage 2 | 2.4 [2.3 to 2.5] | 2.4 [2.3 to 2.5] | +0.0 [-0.1 to +0.1] | 20 | 16742 / 16672 | no clear effect |
| elf: reached Stage 2 | 92.0% [90.1% to 93.2%] | 91.8% [90.9% to 93.1%] | -0.000 [-0.014 to +0.016] | 20 | 17427 / 17519 | no clear effect |
| elf: reached Stage 3 | 56.6% [54.1% to 58.8%] | 56.0% [54.1% to 58.8%] | -0.003 [-0.035 to +0.023] | 20 | 17427 / 17519 | no clear effect |
| elf: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 17427 / 17519 | no clear effect |
| elf: median h to Stage 2 | 2.6 [2.6 to 2.7] | 2.7 [2.6 to 2.7] | +0.0 [-0.1 to +0.1] | 20 | 16007 / 16113 | no clear effect |
| dwarf: reached Stage 2 | 96.6% [95.8% to 97.4%] | 96.7% [95.9% to 97.5%] | +0.000 [-0.008 to +0.014] | 20 | 17529 / 17288 | no clear effect |
| dwarf: reached Stage 3 | 4.3% [3.5% to 5.3%] | 4.4% [2.9% to 5.0%] | +0.000 [-0.013 to +0.010] | 20 | 17529 / 17288 | no clear effect |
| dwarf: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 17529 / 17288 | no clear effect |
| dwarf: median h to Stage 2 | 3.6 [3.4 to 3.7] | 3.5 [3.3 to 3.7] | -0.0 [-0.3 to +0.1] | 20 | 16936 / 16733 | no clear effect |
| beastfolk: reached Stage 2 | 98.6% [98.1% to 99.1%] | 98.6% [98.1% to 99.2%] | -0.000 [-0.005 to +0.008] | 20 | 17457 / 17307 | no clear effect |
| beastfolk: reached Stage 3 | 65.3% [62.5% to 67.3%] | 65.2% [62.7% to 67.4%] | +0.002 [-0.026 to +0.028] | 20 | 17457 / 17307 | no clear effect |
| beastfolk: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 17457 / 17307 | no clear effect |
| beastfolk: median h to Stage 2 | 2.6 [2.5 to 2.7] | 2.6 [2.5 to 2.7] | +0.0 [-0.2 to +0.2] | 20 | 17206 / 17067 | no clear effect |
| wolf: reached Stage 2 | 85.2% [83.5% to 87.9%] | 85.3% [83.1% to 86.8%] | -0.002 [-0.034 to +0.020] | 20 | 11726 / 11812 | no clear effect |
| wolf: reached Stage 3 | 24.1% [21.3% to 25.8%] | 24.2% [22.3% to 27.3%] | +0.001 [-0.015 to +0.027] | 20 | 11726 / 11812 | no clear effect |
| wolf: reached Stage 4 | 23.1% [20.7% to 24.6%] | 23.5% [21.8% to 26.0%] | +0.002 [-0.016 to +0.025] | 20 | 11726 / 11812 | no clear effect |
| wolf: median h to Stage 2 | 2.9 [2.8 to 3.0] | 2.9 [2.6 to 3.1] | +0.0 [-0.3 to +0.3] | 20 | 10022 / 10059 | no clear effect |
| hawk: reached Stage 2 | 91.0% [88.7% to 93.1%] | 90.6% [88.0% to 93.2%] | -0.005 [-0.036 to +0.031] | 20 | 7981 / 7958 | no clear effect |
| hawk: reached Stage 3 | 38.0% [34.5% to 39.6%] | 37.0% [33.9% to 39.9%] | -0.008 [-0.057 to +0.049] | 20 | 7981 / 7958 | no clear effect |
| hawk: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 7981 / 7958 | no clear effect |
| hawk: median h to Stage 2 | 2.3 [2.2 to 2.6] | 2.4 [2.1 to 2.7] | +0.0 [-0.4 to +0.4] | 20 | 7269 / 7200 | no clear effect |
| serpent: reached Stage 2 | 87.2% [85.3% to 90.2%] | 86.6% [84.1% to 89.5%] | -0.003 [-0.043 to +0.032] | 20 | 7801 / 7863 | no clear effect |
| serpent: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 7801 / 7863 | no clear effect |
| serpent: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 7801 / 7863 | no clear effect |
| serpent: median h to Stage 2 | 3.2 [3.2 to 3.4] | 3.2 [3.2 to 3.3] | +0.0 [-0.1 to +0.1] | 20 | 6824 / 6824 | no clear effect |
| bear: reached Stage 2 | 70.0% [67.6% to 75.5%] | 70.3% [65.5% to 73.1%] | -0.010 [-0.059 to +0.023] | 20 | 7620 / 7749 | no clear effect |
| bear: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 7620 / 7749 | no clear effect |
| bear: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 7620 / 7749 | no clear effect |
| bear: median h to Stage 2 | 1.6 [1.5 to 1.7] | 1.6 [1.5 to 1.6] | +0.0 [-0.1 to +0.1] | 20 | 5372 / 5402 | no clear effect |
| slime: reached Stage 2 | 84.4% [83.0% to 85.7%] | 85.0% [82.6% to 86.8%] | +0.006 [-0.022 to +0.026] | 20 | 11923 / 12001 | no clear effect |
| slime: reached Stage 3 | 33.6% [31.6% to 35.9%] | 33.2% [30.2% to 36.9%] | +0.000 [-0.049 to +0.020] | 20 | 11923 / 12001 | no clear effect |
| slime: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [-0.000 to +0.000] | 20 | 11923 / 12001 | no clear effect |
| slime: median h to Stage 2 | 2.0 [2.0 to 2.2] | 2.0 [1.9 to 2.2] | -0.0 [-0.2 to +0.1] | 20 | 10065 / 10175 | no clear effect |
| goblin: reached Stage 2 | 94.4% [93.0% to 95.5%] | 94.4% [93.1% to 95.0%] | -0.002 [-0.020 to +0.019] | 20 | 11928 / 11871 | no clear effect |
| goblin: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 11928 / 11871 | no clear effect |
| goblin: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 11928 / 11871 | no clear effect |
| goblin: median h to Stage 2 | 2.3 [2.2 to 2.3] | 2.3 [2.1 to 2.3] | +0.0 [-0.1 to +0.1] | 20 | 11250 / 11188 | no clear effect |
| lamia: reached Stage 2 | 96.8% [95.9% to 97.4%] | 96.5% [94.6% to 97.3%] | -0.005 [-0.018 to +0.012] | 20 | 13219 / 7496 | no clear effect |
| lamia: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 13219 / 7496 | no clear effect |
| lamia: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 13219 / 7496 | no clear effect |
| lamia: median h to Stage 2 | 2.0 [1.9 to 2.1] | 2.0 [1.9 to 2.1] | -0.0 [-0.1 to +0.1] | 20 | 12771 / 7207 | no clear effect |
| ogre: reached Stage 2 | 98.8% [98.2% to 99.5%] | 98.5% [97.8% to 99.7%] | -0.004 [-0.012 to +0.012] | 20 | 8026 / 7839 | no clear effect |
| ogre: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 8026 / 7839 | no clear effect |
| ogre: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 8026 / 7839 | no clear effect |
| ogre: median h to Stage 2 | 2.6 [2.4 to 2.6] | 2.6 [2.4 to 2.7] | -0.0 [-0.2 to +0.1] | 20 | 7930 / 7727 | no clear effect |
| wisp: reached Stage 2 | 84.6% [81.8% to 87.1%] | 85.0% [82.2% to 87.6%] | +0.008 [-0.031 to +0.034] | 20 | 11705 / 11750 | no clear effect |
| wisp: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 11705 / 11750 | no clear effect |
| wisp: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 11705 / 11750 | no clear effect |
| wisp: median h to Stage 2 | 2.9 [2.7 to 3.0] | 2.9 [2.8 to 3.1] | +0.0 [-0.3 to +0.2] | 20 | 9881 / 9970 | no clear effect |
| dryad: reached Stage 2 | 92.9% [90.3% to 94.8%] | 92.4% [91.5% to 95.0%] | -0.006 [-0.027 to +0.022] | 20 | 7865 / 7716 | no clear effect |
| dryad: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 7865 / 7716 | no clear effect |
| dryad: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 7865 / 7716 | no clear effect |
| dryad: median h to Stage 2 | 2.5 [2.3 to 2.7] | 2.5 [2.3 to 2.6] | -0.0 [-0.2 to +0.2] | 20 | 7315 / 7146 | no clear effect |
| elemental: reached Stage 2 | 72.3% [68.4% to 74.4%] | 72.1% [68.5% to 74.8%] | -0.007 [-0.049 to +0.061] | 20 | 7733 / 7737 | no clear effect |
| elemental: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 7733 / 7737 | no clear effect |
| elemental: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 7733 / 7737 | no clear effect |
| elemental: median h to Stage 2 | 2.7 [2.5 to 3.0] | 2.8 [2.5 to 3.0] | +0.1 [-0.5 to +0.3] | 20 | 5558 / 5559 | no clear effect |
| fae: reached Stage 2 | 93.5% [91.8% to 95.2%] | 93.4% [91.0% to 95.3%] | -0.000 [-0.037 to +0.029] | 20 | 12770 / 7293 | no clear effect |
| fae: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 12770 / 7293 | no clear effect |
| fae: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 12770 / 7293 | no clear effect |
| fae: median h to Stage 2 | 2.7 [2.6 to 2.7] | 2.6 [2.5 to 2.8] | -0.1 [-0.3 to +0.2] | 20 | 11935 / 6795 | no clear effect |
| mycelium: reached Stage 2 | 77.3% [74.6% to 79.8%] | 77.5% [74.5% to 79.7%] | +0.003 [-0.038 to +0.033] | 20 | 7793 / 7725 | no clear effect |
| mycelium: reached Stage 3 | 73.4% [70.0% to 77.5%] | 74.0% [70.2% to 76.9%] | +0.005 [-0.043 to +0.043] | 20 | 7793 / 7725 | no clear effect |
| mycelium: reached Stage 4 | 17.2% [14.0% to 21.5%] | 16.3% [14.5% to 18.2%] | -0.003 [-0.063 to +0.026] | 20 | 7793 / 7725 | no clear effect |
| mycelium: median h to Stage 2 | 2.1 [2.0 to 2.2] | 2.1 [2.0 to 2.2] | -0.0 [-0.1 to +0.1] | 20 | 6010 / 5976 | no clear effect |
| clay_golem: reached Stage 2 | 10.8% [9.5% to 12.7%] | 11.1% [8.9% to 12.9%] | +0.001 [-0.025 to +0.025] | 20 | 11544 / 11355 | no clear effect |
| clay_golem: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 11544 / 11355 | no clear effect |
| clay_golem: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 11544 / 11355 | no clear effect |
| clay_golem: median h to Stage 2 | 13.6 [13.1 to 14.1] | 13.7 [13.3 to 14.0] | +0.1 [-0.6 to +0.9] | 20 | 1262 / 1260 | no clear effect |
| clockwork: reached Stage 2 | 98.4% [97.2% to 99.0%] | 98.2% [97.4% to 99.3%] | -0.001 [-0.015 to +0.016] | 20 | 7642 / 7822 | no clear effect |
| clockwork: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 7642 / 7822 | no clear effect |
| clockwork: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 7642 / 7822 | no clear effect |
| clockwork: median h to Stage 2 | 2.6 [2.5 to 2.8] | 2.6 [2.5 to 2.7] | -0.0 [-0.2 to +0.2] | 20 | 7516 / 7693 | no clear effect |
| living_armor: reached Stage 2 | 2.0% [0.7% to 3.5%] | 2.1% [1.3% to 3.2%] | -0.000 [-0.012 to +0.014] | 20 | 7604 / 7521 | no clear effect |
| living_armor: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 7604 / 7521 | no clear effect |
| living_armor: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 7604 / 7521 | no clear effect |
| living_armor: median h to Stage 2 | 6.1 [4.5 to 9.2] | 6.4 [4.3 to 9.4] | +0.5 [-3.1 to +4.5] | 20 | 165 / 168 | no clear effect |
| homunculus: reached Stage 2 | 90.2% [87.1% to 91.4%] | 91.2% [87.9% to 92.5%] | +0.012 [-0.032 to +0.032] | 20 | 12969 / 7308 | no clear effect |
| homunculus: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 12969 / 7308 | no clear effect |
| homunculus: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 12969 / 7308 | no clear effect |
| homunculus: median h to Stage 2 | 5.9 [5.7 to 6.0] | 5.9 [5.8 to 6.1] | +0.0 [-0.2 to +0.3] | 20 | 11662 / 6619 | no clear effect |
| skeleton: reached Stage 2 | 94.8% [92.5% to 95.6%] | 95.1% [93.2% to 95.8%] | +0.002 [-0.013 to +0.016] | 20 | 11815 / 11683 | no clear effect |
| skeleton: reached Stage 3 | 24.9% [21.6% to 26.8%] | 26.1% [22.8% to 27.7%] | +0.009 [-0.025 to +0.045] | 20 | 11815 / 11683 | no clear effect |
| skeleton: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 11815 / 11683 | no clear effect |
| skeleton: median h to Stage 2 | 2.3 [2.1 to 2.3] | 2.3 [2.2 to 2.3] | +0.0 [-0.1 to +0.1] | 20 | 11171 / 11081 | no clear effect |
| ghoul: reached Stage 2 | 66.6% [64.1% to 69.3%] | 66.9% [65.3% to 69.3%] | +0.000 [-0.032 to +0.054] | 20 | 11681 / 11809 | no clear effect |
| ghoul: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 11681 / 11809 | no clear effect |
| ghoul: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 11681 / 11809 | no clear effect |
| ghoul: median h to Stage 2 | 1.9 [1.9 to 1.9] | 1.9 [1.9 to 1.9] | +0.0 [-0.0 to +0.0] | 20 | 7810 / 7937 | no clear effect |
| revenant: reached Stage 2 | 8.7% [6.0% to 10.3%] | 7.8% [6.3% to 9.6%] | -0.007 [-0.027 to +0.016] | 20 | 7720 / 7639 | no clear effect |
| revenant: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 7720 / 7639 | no clear effect |
| revenant: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 7720 / 7639 | no clear effect |
| revenant: median h to Stage 2 | 1.7 [1.6 to 1.8] | 1.7 [1.5 to 1.8] | -0.0 [-0.2 to +0.1] | 20 | 656 / 609 | no clear effect |
| banshee: reached Stage 2 | 98.0% [97.3% to 98.9%] | 97.9% [96.9% to 98.9%] | -0.002 [-0.010 to +0.009] | 20 | 13157 / 7214 | no clear effect |
| banshee: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 13157 / 7214 | no clear effect |
| banshee: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 13157 / 7214 | no clear effect |
| banshee: median h to Stage 2 | 3.1 [3.0 to 3.1] | 3.0 [3.0 to 3.2] | -0.0 [-0.1 to +0.1] | 20 | 12894 / 7066 | no clear effect |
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
| human: progression vs race average | +8.7% [+6.9% to +10.2%] | +7.4% [+5.3% to +11.8%] | -0.013 [-0.033 to +0.022] | 20 | 17344 / 17307 | no clear effect |
| elf: progression vs race average | +6.0% [+4.0% to +7.5%] | +5.0% [+3.6% to +6.3%] | -0.011 [-0.025 to +0.011] | 20 | 17427 / 17519 | no clear effect |
| dwarf: progression vs race average | +1.5% [-0.3% to +3.4%] | +0.6% [-0.9% to +2.2%] | -0.010 [-0.040 to +0.005] | 20 | 17529 / 17288 | no clear effect |
| beastfolk: progression vs race average | +12.1% [+9.6% to +14.9%] | +10.8% [+8.8% to +12.9%] | -0.015 [-0.028 to +0.008] | 20 | 17457 / 17307 | no clear effect |
| wolf: progression vs race average | +3.7% [+2.1% to +5.2%] | +2.8% [+1.8% to +4.4%] | -0.005 [-0.029 to +0.010] | 20 | 11726 / 11812 | no clear effect |
| hawk: progression vs race average | +4.1% [+2.2% to +6.0%] | +3.1% [+0.0% to +5.2%] | -0.015 [-0.031 to +0.013] | 20 | 7981 / 7958 | no clear effect |
| serpent: progression vs race average | -8.7% [-9.8% to -6.7%] | -8.9% [-11.1% to -7.2%] | -0.008 [-0.023 to +0.012] | 20 | 7801 / 7863 | no clear effect |
| bear: progression vs race average | +2.7% [+1.5% to +5.1%] | +2.1% [-0.2% to +4.4%] | -0.008 [-0.029 to +0.007] | 20 | 7620 / 7749 | no clear effect |
| slime: progression vs race average | +3.3% [-0.2% to +5.4%] | +3.0% [-0.8% to +4.6%] | -0.007 [-0.033 to +0.016] | 20 | 11923 / 12001 | no clear effect |
| goblin: progression vs race average | +2.9% [+2.3% to +4.5%] | +1.8% [-0.2% to +4.2%] | -0.008 [-0.041 to +0.011] | 20 | 11928 / 11871 | no clear effect |
| lamia: progression vs race average | +4.6% [+2.0% to +6.8%] | +3.0% [+1.9% to +5.7%] | -0.012 [-0.029 to +0.011] | 20 | 13219 / 7496 | no clear effect |
| ogre: progression vs race average | +6.2% [+3.6% to +7.8%] | +4.6% [+2.6% to +7.6%] | -0.012 [-0.033 to +0.016] | 20 | 8026 / 7839 | no clear effect |
| wisp: progression vs race average | -2.3% [-3.6% to +0.1%] | -3.3% [-5.3% to -2.0%] | -0.014 [-0.034 to +0.008] | 20 | 11705 / 11750 | no clear effect |
| dryad: progression vs race average | -0.0% [-1.7% to +1.8%] | +0.5% [-1.4% to +3.6%] | -0.002 [-0.020 to +0.040] | 20 | 7865 / 7716 | no clear effect |
| elemental: progression vs race average | -4.0% [-6.0% to -1.3%] | -4.3% [-7.3% to -1.7%] | +0.002 [-0.049 to +0.015] | 20 | 7733 / 7737 | no clear effect |
| fae: progression vs race average | +1.8% [+0.8% to +3.6%] | +2.9% [-0.2% to +6.2%] | +0.005 [-0.020 to +0.047] | 20 | 12770 / 7293 | no clear effect |
| mycelium: progression vs race average | +27.3% [+23.4% to +32.5%] | +25.7% [+23.3% to +28.5%] | -0.013 [-0.064 to +0.013] | 20 | 7793 / 7725 | no clear effect |
| clay_golem: progression vs race average | -27.0% [-28.5% to -25.4%] | -27.5% [-29.3% to -26.1%] | -0.007 [-0.030 to +0.015] | 20 | 11544 / 11355 | no clear effect |
| clockwork: progression vs race average | +2.1% [-0.4% to +3.2%] | +0.7% [-0.1% to +2.7%] | -0.009 [-0.031 to +0.020] | 20 | 7642 / 7822 | no clear effect |
| living_armor: progression vs race average | -17.0% [-18.3% to -14.6%] | -17.2% [-19.7% to -15.2%] | -0.004 [-0.030 to +0.021] | 20 | 7604 / 7521 | no clear effect |
| homunculus: progression vs race average | -16.4% [-17.6% to -14.7%] | -17.4% [-19.1% to -15.6%] | -0.014 [-0.028 to +0.017] | 20 | 12969 / 7308 | no clear effect |
| skeleton: progression vs race average | +7.0% [+4.3% to +9.5%] | +4.7% [+2.6% to +7.3%] | -0.017 [-0.043 to +0.014] | 20 | 11815 / 11683 | no clear effect |
| ghoul: progression vs race average | -2.5% [-4.6% to +0.9%] | -3.3% [-4.4% to -0.7%] | -0.006 [-0.044 to +0.020] | 20 | 11681 / 11809 | no clear effect |
| revenant: progression vs race average | -15.5% [-19.3% to -14.3%] | -16.6% [-17.7% to -15.5%] | -0.006 [-0.032 to +0.023] | 20 | 7720 / 7639 | no clear effect |
| banshee: progression vs race average | -1.5% [-3.0% to +0.1%] | -2.0% [-4.4% to -0.2%] | -0.003 [-0.043 to +0.014] | 20 | 13157 / 7214 | no clear effect |
| wyrmling: progression vs race average | too few lives | | | | 0 / 7497 | too few lives |
| drake: progression vs race average | too few lives | | | | 0 / 7451 | too few lives |
| wyvern: progression vs race average | too few lives | | | | 0 / 7494 | too few lives |
| life: median h, all lives | 17.3 [17.2 to 17.4] | 17.4 [17.3 to 17.5] | +0.0 [-0.0 to +0.2] | 20 | 281979 / 281024 | no clear effect |
| life: median h, lives that died | 5.3 [5.0 to 5.6] | 5.4 [5.1 to 5.6] | +0.1 [-0.3 to +0.4] | 20 | 37882 / 36526 | no clear effect |
| life: share between 6 and 25 h | 83.5% [83.1% to 83.8%] | 83.9% [83.5% to 84.3%] | +0.004 [-0.001 to +0.010] | 20 | 281979 / 281024 | no clear effect |
| life: share that died | 13.5% [13.0% to 13.7%] | 13.0% [12.6% to 13.3%] | -0.004 [-0.011 to +0.002] | 20 | 281979 / 281024 | no clear effect |
| life: share that passed at a shrine | 79.4% [79.2% to 79.9%] | 79.9% [79.6% to 80.3%] | +0.004 [-0.001 to +0.011] | 20 | 281979 / 281024 | no clear effect |
| deaths: share of lives, combat | 9.3% [9.0% to 9.6%] | 8.8% [8.5% to 9.2%] | -0.006 [-0.009 to -0.002] | 20 | 281979 / 281024 | real decrease |
| deaths: share of lives, hazard | 4.1% [3.9% to 4.3%] | 4.2% [4.0% to 4.4%] | +0.002 [-0.002 to +0.004] | 20 | 281979 / 281024 | no clear effect |
| where lives end: share in Stages 3 to 5 | 17.6% [17.3% to 18.0%] | 20.1% [19.8% to 20.6%] | +0.025 [+0.020 to +0.032] | 20 | 281979 / 281024 | real increase |
| skills per life (median) | 7.0 [7.0 to 7.0] | 7.0 [7.0 to 7.0] | +0.0 [+0.0 to +0.0] | 20 | 281979 / 281024 | no clear effect |
| imprints per life (median) | 3.0 [3.0 to 3.0] | 3.0 [3.0 to 3.0] | +0.0 [+0.0 to +0.0] | 20 | 281979 / 281024 | no clear effect |
| lives per seed | 14096.5 [14055.9 to 14149.5] | 14043.0 [13993.9 to 14136.2] | -55.5 [-101.7 to +9.1] | 20 | 281979 / 281024 | no clear effect |

Differences in shares are in fractions (0.05 = 5 percentage points); differences in hours are in hours.
