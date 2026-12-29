# Paired comparison: run 26 to run 27

The same 20 seeds (1 to 20) were run on both code versions. For each metric the difference (run 27 minus run 26) is taken seed by seed, and shown as the median across seeds with its 90% range (5th to 95th percentile). An effect is called real only when that range does not cross zero; otherwise the verdict is "no clear effect". A seed where the metric is undefined in either version (for example no Explorer reached Stage 2) is left out of that metric's pairs, and the number of pairs is shown. A row computed from fewer than 100 lives across a batch, in either version, is marked "too few lives" and not read; the lives behind each statistic are shown.

| Metric | run 26 median [90% range] | run 27 median [90% range] | Difference, run 27 minus run 26 [90% range] | Pairs | Lives behind it (run 26 / run 27) | Verdict |
|---|---|---|---|---|---|---|
| share_stage2_by5h | 76.5% [76.1% to 77.1%] | 70.1% [69.6% to 70.8%] | -0.065 [-0.071 to -0.056] | 20 | 283119 / 281979 | real decrease |
| share_stage2_by10h | 85.6% [85.1% to 86.2%] | 80.5% [80.0% to 80.9%] | -0.052 [-0.060 to -0.045] | 20 | 283119 / 281979 | real decrease |
| share_stage2_by20h | 87.0% [86.6% to 87.5%] | 82.4% [82.0% to 82.9%] | -0.046 [-0.053 to -0.041] | 20 | 283119 / 281979 | real decrease |
| share_stage2_by40h | 87.0% [86.6% to 87.5%] | 82.4% [82.0% to 82.9%] | -0.046 [-0.053 to -0.041] | 20 | 283119 / 281979 | real decrease |
| share_stage3_by5h | 8.8% [8.5% to 9.1%] | 7.9% [7.6% to 8.2%] | -0.010 [-0.012 to -0.005] | 20 | 283119 / 281979 | real decrease |
| share_stage3_by10h | 16.6% [16.3% to 17.1%] | 15.1% [15.0% to 15.5%] | -0.014 [-0.020 to -0.008] | 20 | 283119 / 281979 | real decrease |
| share_stage3_by20h | 19.2% [18.9% to 19.6%] | 17.5% [17.3% to 17.9%] | -0.017 [-0.021 to -0.012] | 20 | 283119 / 281979 | real decrease |
| share_stage3_by40h | 19.3% [19.0% to 19.6%] | 17.6% [17.3% to 18.0%] | -0.017 [-0.021 to -0.012] | 20 | 283119 / 281979 | real decrease |
| share_stage4_by5h | 0.2% [0.1% to 0.3%] | 0.2% [0.2% to 0.3%] | -0.000 [-0.001 to +0.001] | 20 | 283119 / 281979 | no clear effect |
| share_stage4_by10h | 1.3% [1.2% to 1.5%] | 1.2% [1.1% to 1.3%] | -0.002 [-0.003 to +0.000] | 20 | 283119 / 281979 | no clear effect |
| share_stage4_by20h | 3.1% [3.0% to 3.4%] | 2.9% [2.7% to 3.1%] | -0.002 [-0.006 to -0.001] | 20 | 283119 / 281979 | real decrease |
| share_stage4_by40h | 3.4% [3.3% to 3.6%] | 3.2% [3.0% to 3.3%] | -0.003 [-0.005 to -0.001] | 20 | 283119 / 281979 | real decrease |
| share_stage5_by5h | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 283119 / 281979 | no clear effect |
| share_stage5_by10h | 0.3% [0.2% to 0.4%] | 0.3% [0.2% to 0.3%] | -0.000 [-0.001 to +0.001] | 20 | 283119 / 281979 | no clear effect |
| share_stage5_by20h | 0.7% [0.5% to 0.7%] | 0.6% [0.5% to 0.7%] | -0.000 [-0.002 to +0.001] | 20 | 283119 / 281979 | no clear effect |
| share_stage5_by40h | 0.7% [0.6% to 0.8%] | 0.7% [0.6% to 0.8%] | -0.000 [-0.002 to +0.001] | 20 | 283119 / 281979 | no clear effect |
| fighter: reached Stage 2 | 84.4% [83.9% to 85.1%] | 80.1% [79.7% to 80.5%] | -0.043 [-0.051 to -0.034] | 20 | 145368 / 143652 | real decrease |
| fighter: median h to Stage 2 | 2.2 [2.2 to 2.2] | 2.3 [2.3 to 2.3] | +0.1 [+0.1 to +0.2] | 20 | 122749 / 115068 | real increase |
| fighter: Stage 2 by 5 h | 78.8% [77.7% to 79.7%] | 71.9% [71.4% to 72.4%] | -0.071 [-0.078 to -0.055] | 20 | 145368 / 143652 | real decrease |
| fighter: Stage 2 by 10 h | 83.4% [82.7% to 84.0%] | 78.9% [78.3% to 79.4%] | -0.046 [-0.054 to -0.037] | 20 | 145368 / 143652 | real decrease |
| fighter: Stage 2 by 20 h | 84.4% [83.8% to 85.1%] | 80.1% [79.7% to 80.5%] | -0.043 [-0.051 to -0.034] | 20 | 145368 / 143652 | real decrease |
| fighter: Stage 2 by 40 h | 84.4% [83.9% to 85.1%] | 80.1% [79.7% to 80.5%] | -0.043 [-0.051 to -0.034] | 20 | 145368 / 143652 | real decrease |
| fighter: share of lives that died | 25.8% [24.5% to 26.3%] | 23.8% [23.1% to 24.4%] | -0.018 [-0.026 to -0.001] | 20 | 145368 / 143652 | real decrease |
| fighter: median life h | 16.1 [16.0 to 16.3] | 16.2 [16.1 to 16.4] | +0.1 [-0.0 to +0.3] | 20 | 145368 / 143652 | no clear effect |
| fighter: median life h (died) | 4.8 [4.5 to 5.1] | 4.8 [4.5 to 5.2] | +0.0 [-0.5 to +0.5] | 20 | 37112 / 34172 | no clear effect |
| explorer: reached Stage 2 | 87.8% [86.5% to 88.9%] | 83.3% [82.7% to 83.9%] | -0.045 [-0.054 to -0.033] | 20 | 60181 / 59844 | real decrease |
| explorer: median h to Stage 2 | 2.5 [2.4 to 2.5] | 2.6 [2.5 to 2.7] | +0.1 [+0.0 to +0.2] | 20 | 52839 / 49875 | real increase |
| explorer: Stage 2 median vs Fighter | 1.14× [1.11× to 1.16×] | 1.13× [1.10× to 1.16×] | -0.010 [-0.052 to +0.024] | 20 | 52839 / 49875 | no clear effect |
| explorer: Stage 2 by 5 h | 74.4% [72.9% to 75.8%] | 67.8% [66.4% to 69.1%] | -0.069 [-0.079 to -0.056] | 20 | 60181 / 59844 | real decrease |
| explorer: Stage 2 by 10 h | 85.9% [84.9% to 87.2%] | 79.8% [78.8% to 80.2%] | -0.065 [-0.071 to -0.049] | 20 | 60181 / 59844 | real decrease |
| explorer: Stage 2 by 20 h | 87.8% [86.5% to 88.9%] | 83.3% [82.7% to 83.9%] | -0.045 [-0.054 to -0.033] | 20 | 60181 / 59844 | real decrease |
| explorer: Stage 2 by 40 h | 87.8% [86.5% to 88.9%] | 83.3% [82.7% to 83.9%] | -0.045 [-0.054 to -0.033] | 20 | 60181 / 59844 | real decrease |
| explorer: share of lives that died | 5.0% [4.3% to 5.4%] | 4.5% [3.9% to 5.3%] | -0.005 [-0.011 to +0.004] | 20 | 60181 / 59844 | no clear effect |
| explorer: median life h | 18.1 [18.0 to 18.2] | 18.1 [18.0 to 18.3] | -0.0 [-0.2 to +0.2] | 20 | 60181 / 59844 | no clear effect |
| explorer: median life h (died) | 8.9 [7.8 to 9.9] | 9.0 [8.3 to 10.0] | +0.6 [-1.4 to +2.0] | 20 | 2972 / 2695 | no clear effect |
| crafter: reached Stage 2 | 94.0% [92.8% to 94.7%] | 88.0% [87.0% to 89.0%] | -0.059 [-0.072 to -0.045] | 20 | 37397 / 37910 | real decrease |
| crafter: median h to Stage 2 | 3.0 [3.0 to 3.1] | 3.1 [3.0 to 3.1] | +0.0 [-0.1 to +0.1] | 20 | 35112 / 33340 | no clear effect |
| crafter: Stage 2 median vs Fighter | 1.39× [1.36× to 1.44×] | 1.33× [1.28× to 1.37×] | -0.069 [-0.126 to +0.005] | 20 | 35112 / 33340 | no clear effect |
| crafter: Stage 2 by 5 h | 80.7% [79.4% to 81.4%] | 75.2% [73.2% to 76.5%] | -0.052 [-0.078 to -0.031] | 20 | 37397 / 37910 | real decrease |
| crafter: Stage 2 by 10 h | 93.0% [91.9% to 93.5%] | 86.9% [85.7% to 88.1%] | -0.057 [-0.077 to -0.044] | 20 | 37397 / 37910 | real decrease |
| crafter: Stage 2 by 20 h | 94.0% [92.8% to 94.7%] | 88.0% [87.0% to 89.0%] | -0.059 [-0.072 to -0.045] | 20 | 37397 / 37910 | real decrease |
| crafter: Stage 2 by 40 h | 94.0% [92.8% to 94.7%] | 88.0% [87.0% to 89.0%] | -0.059 [-0.072 to -0.045] | 20 | 37397 / 37910 | real decrease |
| crafter: share of lives that died | 1.8% [1.3% to 2.1%] | 1.7% [1.4% to 2.1%] | -0.000 [-0.006 to +0.005] | 20 | 37397 / 37910 | no clear effect |
| crafter: median life h | 18.8 [18.7 to 19.1] | 18.6 [18.4 to 18.8] | -0.3 [-0.7 to +0.0] | 20 | 37397 / 37910 | no clear effect |
| crafter: median life h (died) | 9.5 [7.4 to 12.6] | 8.6 [5.9 to 10.7] | -1.0 [-4.8 to +2.4] | 20 | 653 / 651 | no clear effect |
| peaceful: reached Stage 2 | 89.9% [88.4% to 90.9%] | 84.6% [82.7% to 86.9%] | -0.056 [-0.072 to -0.030] | 20 | 21147 / 21476 | real decrease |
| peaceful: median h to Stage 2 | 3.2 [2.9 to 3.2] | 3.1 [3.0 to 3.3] | +0.0 [-0.1 to +0.2] | 20 | 18990 / 18151 | no clear effect |
| peaceful: Stage 2 median vs Fighter | 1.45× [1.36× to 1.48×] | 1.37× [1.32× to 1.44×] | -0.060 [-0.144 to +0.008] | 20 | 18990 / 18151 | no clear effect |
| peaceful: Stage 2 by 5 h | 72.4% [70.8% to 73.6%] | 67.7% [66.8% to 69.9%] | -0.044 [-0.058 to -0.030] | 20 | 21147 / 21476 | real decrease |
| peaceful: Stage 2 by 10 h | 88.5% [87.0% to 89.3%] | 83.3% [81.2% to 85.4%] | -0.053 [-0.072 to -0.034] | 20 | 21147 / 21476 | real decrease |
| peaceful: Stage 2 by 20 h | 89.9% [88.4% to 90.9%] | 84.6% [82.7% to 86.9%] | -0.056 [-0.072 to -0.030] | 20 | 21147 / 21476 | real decrease |
| peaceful: Stage 2 by 40 h | 89.9% [88.4% to 90.9%] | 84.6% [82.7% to 86.9%] | -0.056 [-0.072 to -0.030] | 20 | 21147 / 21476 | real decrease |
| peaceful: share of lives that died | 0.9% [0.6% to 1.5%] | 1.0% [0.7% to 1.4%] | +0.001 [-0.006 to +0.005] | 20 | 21147 / 21476 | no clear effect |
| peaceful: median life h | 18.8 [18.6 to 19.1] | 18.6 [18.3 to 19.0] | -0.2 [-0.7 to -0.0] | 20 | 21147 / 21476 | real decrease |
| peaceful: median life h (died) | 12.8 [9.4 to 16.0] | 11.9 [9.7 to 14.3] | -0.0 [-5.2 to +2.0] | 20 | 203 / 215 | no clear effect |
| casual: reached Stage 2 | 87.0% [85.9% to 88.4%] | 82.5% [80.3% to 84.6%] | -0.043 [-0.063 to -0.030] | 20 | 19026 / 19097 | real decrease |
| casual: median h to Stage 2 | 3.4 [3.3 to 3.5] | 3.5 [3.4 to 3.6] | +0.1 [-0.1 to +0.2] | 20 | 16571 / 15795 | no clear effect |
| casual: Stage 2 median vs Fighter | 1.57× [1.53× to 1.62×] | 1.53× [1.48× to 1.59×] | -0.051 [-0.112 to +0.059] | 20 | 16571 / 15795 | no clear effect |
| casual: Stage 2 by 5 h | 61.9% [60.5% to 63.2%] | 56.6% [55.4% to 59.3%] | -0.049 [-0.062 to -0.019] | 20 | 19026 / 19097 | real decrease |
| casual: Stage 2 by 10 h | 83.6% [82.1% to 84.8%] | 77.9% [75.8% to 80.1%] | -0.055 [-0.076 to -0.036] | 20 | 19026 / 19097 | real decrease |
| casual: Stage 2 by 20 h | 87.0% [85.9% to 88.4%] | 82.5% [80.3% to 84.6%] | -0.043 [-0.063 to -0.030] | 20 | 19026 / 19097 | real decrease |
| casual: Stage 2 by 40 h | 87.0% [85.9% to 88.4%] | 82.5% [80.3% to 84.6%] | -0.043 [-0.063 to -0.030] | 20 | 19026 / 19097 | real decrease |
| casual: share of lives that died | 0.7% [0.4% to 1.1%] | 0.8% [0.4% to 1.1%] | +0.001 [-0.004 to +0.005] | 20 | 19026 / 19097 | no clear effect |
| casual: median life h | 18.6 [18.3 to 18.8] | 18.4 [18.1 to 18.8] | -0.1 [-0.5 to +0.1] | 20 | 19026 / 19097 | no clear effect |
| casual: median life h (died) | 10.3 [6.3 to 15.1] | 8.9 [5.0 to 14.5] | +0.2 [-5.3 to +4.2] | 20 | 143 / 149 | no clear effect |
| human: reached Stage 2 | 96.2% [95.3% to 97.6%] | 96.5% [95.6% to 97.8%] | +0.003 [-0.008 to +0.016] | 20 | 18452 / 17344 | no clear effect |
| human: reached Stage 3 | 52.6% [50.0% to 54.7%] | 52.8% [50.6% to 55.3%] | +0.004 [-0.016 to +0.031] | 20 | 18452 / 17344 | no clear effect |
| human: reached Stage 4 | 27.3% [25.6% to 29.7%] | 27.7% [26.1% to 30.4%] | +0.006 [-0.014 to +0.029] | 20 | 18452 / 17344 | no clear effect |
| human: median h to Stage 2 | 2.4 [2.4 to 2.5] | 2.4 [2.3 to 2.5] | -0.0 [-0.1 to +0.1] | 20 | 17757 / 16742 | no clear effect |
| elf: reached Stage 2 | 91.7% [90.3% to 92.6%] | 92.0% [90.1% to 93.2%] | +0.005 [-0.013 to +0.014] | 20 | 18620 / 17427 | no clear effect |
| elf: reached Stage 3 | 55.7% [53.3% to 58.3%] | 56.6% [54.1% to 58.8%] | +0.012 [-0.023 to +0.034] | 20 | 18620 / 17427 | no clear effect |
| elf: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 18620 / 17427 | no clear effect |
| elf: median h to Stage 2 | 2.6 [2.6 to 2.7] | 2.6 [2.6 to 2.7] | +0.0 [-0.0 to +0.1] | 20 | 17052 / 16007 | no clear effect |
| dwarf: reached Stage 2 | 96.8% [96.0% to 97.4%] | 96.6% [95.8% to 97.4%] | -0.002 [-0.011 to +0.006] | 20 | 18555 / 17529 | no clear effect |
| dwarf: reached Stage 3 | 3.9% [3.2% to 4.8%] | 4.3% [3.5% to 5.3%] | +0.005 [-0.008 to +0.015] | 20 | 18555 / 17529 | no clear effect |
| dwarf: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 18555 / 17529 | no clear effect |
| dwarf: median h to Stage 2 | 3.6 [3.4 to 3.7] | 3.6 [3.4 to 3.7] | +0.0 [-0.1 to +0.2] | 20 | 17962 / 16936 | no clear effect |
| beastfolk: reached Stage 2 | 98.4% [97.9% to 99.2%] | 98.6% [98.1% to 99.1%] | +0.001 [-0.009 to +0.008] | 20 | 18710 / 17457 | no clear effect |
| beastfolk: reached Stage 3 | 64.9% [63.7% to 66.3%] | 65.3% [62.5% to 67.3%] | +0.002 [-0.030 to +0.019] | 20 | 18710 / 17457 | no clear effect |
| beastfolk: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 18710 / 17457 | no clear effect |
| beastfolk: median h to Stage 2 | 2.6 [2.5 to 2.7] | 2.6 [2.5 to 2.7] | -0.0 [-0.2 to +0.2] | 20 | 18423 / 17206 | no clear effect |
| wolf: reached Stage 2 | 85.5% [82.9% to 86.6%] | 85.2% [83.5% to 87.9%] | +0.004 [-0.028 to +0.031] | 20 | 13048 / 11726 | no clear effect |
| wolf: reached Stage 3 | 24.5% [21.6% to 26.5%] | 24.1% [21.3% to 25.8%] | -0.003 [-0.057 to +0.026] | 20 | 13048 / 11726 | no clear effect |
| wolf: reached Stage 4 | 23.7% [21.2% to 26.0%] | 23.1% [20.7% to 24.6%] | -0.001 [-0.055 to +0.023] | 20 | 13048 / 11726 | no clear effect |
| wolf: median h to Stage 2 | 2.9 [2.8 to 3.1] | 2.9 [2.8 to 3.0] | -0.1 [-0.2 to +0.1] | 20 | 11131 / 10022 | no clear effect |
| hawk: reached Stage 2 | 90.4% [89.2% to 92.7%] | 91.0% [88.7% to 93.1%] | +0.007 [-0.019 to +0.029] | 20 | 9696 / 7981 | no clear effect |
| hawk: reached Stage 3 | 36.3% [33.6% to 39.6%] | 38.0% [34.5% to 39.6%] | +0.002 [-0.030 to +0.052] | 20 | 9696 / 7981 | no clear effect |
| hawk: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 9696 / 7981 | no clear effect |
| hawk: median h to Stage 2 | 2.3 [2.2 to 2.5] | 2.3 [2.2 to 2.6] | +0.1 [-0.2 to +0.3] | 20 | 8779 / 7269 | no clear effect |
| serpent: reached Stage 2 | 87.3% [85.2% to 88.2%] | 87.2% [85.3% to 90.2%] | -0.003 [-0.019 to +0.036] | 20 | 9780 / 7801 | no clear effect |
| serpent: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 9780 / 7801 | no clear effect |
| serpent: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 9780 / 7801 | no clear effect |
| serpent: median h to Stage 2 | 3.2 [3.2 to 3.3] | 3.2 [3.2 to 3.4] | +0.0 [-0.1 to +0.2] | 20 | 8512 / 6824 | no clear effect |
| bear: reached Stage 2 | 70.0% [67.0% to 72.4%] | 70.0% [67.6% to 75.5%] | -0.002 [-0.022 to +0.048] | 20 | 9739 / 7620 | no clear effect |
| bear: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 9739 / 7620 | no clear effect |
| bear: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 9739 / 7620 | no clear effect |
| bear: median h to Stage 2 | 1.6 [1.5 to 1.6] | 1.6 [1.5 to 1.7] | +0.0 [-0.1 to +0.1] | 20 | 6804 / 5372 | no clear effect |
| slime: reached Stage 2 | 84.9% [82.7% to 86.5%] | 84.4% [83.0% to 85.7%] | -0.001 [-0.019 to +0.012] | 20 | 13134 / 11923 | no clear effect |
| slime: reached Stage 3 | 34.0% [31.1% to 36.0%] | 33.6% [31.6% to 35.9%] | +0.009 [-0.031 to +0.026] | 20 | 13134 / 11923 | no clear effect |
| slime: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [-0.000 to +0.000] | 20 | 13134 / 11923 | no clear effect |
| slime: median h to Stage 2 | 2.0 [1.9 to 2.1] | 2.0 [2.0 to 2.2] | +0.1 [-0.1 to +0.3] | 20 | 11120 / 10065 | no clear effect |
| goblin: reached Stage 2 | 94.2% [92.9% to 95.3%] | 94.4% [93.0% to 95.5%] | +0.001 [-0.010 to +0.018] | 20 | 13160 / 11928 | no clear effect |
| goblin: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 13160 / 11928 | no clear effect |
| goblin: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 13160 / 11928 | no clear effect |
| goblin: median h to Stage 2 | 2.2 [2.2 to 2.4] | 2.3 [2.2 to 2.3] | +0.0 [-0.1 to +0.1] | 20 | 12394 / 11250 | no clear effect |
| lamia: reached Stage 2 | 96.7% [95.9% to 97.1%] | 96.8% [95.9% to 97.4%] | -0.001 [-0.009 to +0.013] | 20 | 17521 / 13219 | no clear effect |
| lamia: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 17521 / 13219 | no clear effect |
| lamia: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 17521 / 13219 | no clear effect |
| lamia: median h to Stage 2 | 2.1 [1.9 to 2.1] | 2.0 [1.9 to 2.1] | -0.0 [-0.1 to +0.1] | 20 | 16929 / 12771 | no clear effect |
| ogre: reached Stage 2 | 98.7% [98.0% to 99.4%] | 98.8% [98.2% to 99.5%] | +0.002 [-0.008 to +0.009] | 20 | 9887 / 8026 | no clear effect |
| ogre: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 9887 / 8026 | no clear effect |
| ogre: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 9887 / 8026 | no clear effect |
| ogre: median h to Stage 2 | 2.6 [2.4 to 2.7] | 2.6 [2.4 to 2.6] | +0.0 [-0.1 to +0.2] | 20 | 9759 / 7930 | no clear effect |
| wisp: reached Stage 2 | 84.2% [80.8% to 85.7%] | 84.6% [81.8% to 87.1%] | +0.004 [-0.037 to +0.051] | 20 | 13163 / 11705 | no clear effect |
| wisp: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 13163 / 11705 | no clear effect |
| wisp: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 13163 / 11705 | no clear effect |
| wisp: median h to Stage 2 | 2.9 [2.8 to 3.0] | 2.9 [2.7 to 3.0] | -0.0 [-0.2 to +0.2] | 20 | 11052 / 9881 | no clear effect |
| dryad: reached Stage 2 | 92.4% [91.3% to 94.4%] | 92.9% [90.3% to 94.8%] | +0.002 [-0.031 to +0.028] | 20 | 9912 / 7865 | no clear effect |
| dryad: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 9912 / 7865 | no clear effect |
| dryad: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 9912 / 7865 | no clear effect |
| dryad: median h to Stage 2 | 2.5 [2.4 to 2.7] | 2.5 [2.3 to 2.7] | +0.0 [-0.2 to +0.2] | 20 | 9178 / 7315 | no clear effect |
| elemental: reached Stage 2 | 72.1% [68.7% to 74.9%] | 72.3% [68.4% to 74.4%] | +0.007 [-0.064 to +0.047] | 20 | 9779 / 7733 | no clear effect |
| elemental: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 9779 / 7733 | no clear effect |
| elemental: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 9779 / 7733 | no clear effect |
| elemental: median h to Stage 2 | 2.8 [2.6 to 3.1] | 2.7 [2.5 to 3.0] | -0.1 [-0.3 to +0.3] | 20 | 7008 / 5558 | no clear effect |
| fae: reached Stage 2 | 93.9% [92.8% to 95.1%] | 93.5% [91.8% to 95.2%] | -0.003 [-0.026 to +0.016] | 20 | 17195 / 12770 | no clear effect |
| fae: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 17195 / 12770 | no clear effect |
| fae: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 17195 / 12770 | no clear effect |
| fae: median h to Stage 2 | 2.6 [2.5 to 2.7] | 2.7 [2.6 to 2.7] | +0.1 [-0.1 to +0.2] | 20 | 16126 / 11935 | no clear effect |
| mycelium: reached Stage 2 | 77.7% [74.1% to 80.4%] | 77.3% [74.6% to 79.8%] | -0.000 [-0.053 to +0.032] | 20 | 9686 / 7793 | no clear effect |
| mycelium: reached Stage 3 | 74.3% [70.3% to 76.8%] | 73.4% [70.0% to 77.5%] | -0.005 [-0.044 to +0.052] | 20 | 9686 / 7793 | no clear effect |
| mycelium: reached Stage 4 | 17.6% [14.8% to 19.8%] | 17.2% [14.0% to 21.5%] | -0.003 [-0.036 to +0.040] | 20 | 9686 / 7793 | no clear effect |
| mycelium: median h to Stage 2 | 2.1 [2.0 to 2.2] | 2.1 [2.0 to 2.2] | -0.0 [-0.1 to +0.1] | 20 | 7502 / 6010 | no clear effect |
| clay_golem: reached Stage 2 | too few lives | | | | 0 / 11544 | too few lives |
| clay_golem: reached Stage 3 | too few lives | | | | 0 / 11544 | too few lives |
| clay_golem: reached Stage 4 | too few lives | | | | 0 / 11544 | too few lives |
| clay_golem: median h to Stage 2 | too few lives | | | | 0 / 1262 | too few lives |
| clockwork: reached Stage 2 | too few lives | | | | 0 / 7642 | too few lives |
| clockwork: reached Stage 3 | too few lives | | | | 0 / 7642 | too few lives |
| clockwork: reached Stage 4 | too few lives | | | | 0 / 7642 | too few lives |
| clockwork: median h to Stage 2 | too few lives | | | | 0 / 7516 | too few lives |
| living_armor: reached Stage 2 | too few lives | | | | 0 / 7604 | too few lives |
| living_armor: reached Stage 3 | too few lives | | | | 0 / 7604 | too few lives |
| living_armor: reached Stage 4 | too few lives | | | | 0 / 7604 | too few lives |
| living_armor: median h to Stage 2 | too few lives | | | | 0 / 165 | too few lives |
| homunculus: reached Stage 2 | too few lives | | | | 0 / 12969 | too few lives |
| homunculus: reached Stage 3 | too few lives | | | | 0 / 12969 | too few lives |
| homunculus: reached Stage 4 | too few lives | | | | 0 / 12969 | too few lives |
| homunculus: median h to Stage 2 | too few lives | | | | 0 / 11662 | too few lives |
| skeleton: reached Stage 2 | 94.9% [93.7% to 95.6%] | 94.8% [92.5% to 95.6%] | -0.003 [-0.017 to +0.015] | 20 | 13140 / 11815 | no clear effect |
| skeleton: reached Stage 3 | 26.2% [24.4% to 28.4%] | 24.9% [21.6% to 26.8%] | -0.013 [-0.051 to +0.013] | 20 | 13140 / 11815 | no clear effect |
| skeleton: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 13140 / 11815 | no clear effect |
| skeleton: median h to Stage 2 | 2.3 [2.1 to 2.3] | 2.3 [2.1 to 2.3] | -0.0 [-0.1 to +0.1] | 20 | 12446 / 11171 | no clear effect |
| ghoul: reached Stage 2 | 66.2% [62.2% to 69.2%] | 66.6% [64.1% to 69.3%] | +0.005 [-0.021 to +0.050] | 20 | 13028 / 11681 | no clear effect |
| ghoul: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 13028 / 11681 | no clear effect |
| ghoul: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 13028 / 11681 | no clear effect |
| ghoul: median h to Stage 2 | 1.9 [1.9 to 1.9] | 1.9 [1.9 to 1.9] | +0.0 [-0.0 to +0.0] | 20 | 8587 / 7810 | no clear effect |
| revenant: reached Stage 2 | 9.1% [7.3% to 10.7%] | 8.7% [6.0% to 10.3%] | -0.001 [-0.039 to +0.015] | 20 | 9715 / 7720 | no clear effect |
| revenant: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 9715 / 7720 | no clear effect |
| revenant: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 9715 / 7720 | no clear effect |
| revenant: median h to Stage 2 | 1.7 [1.5 to 1.8] | 1.7 [1.6 to 1.8] | -0.0 [-0.2 to +0.2] | 20 | 885 / 656 | no clear effect |
| banshee: reached Stage 2 | 98.0% [97.2% to 99.0%] | 98.0% [97.3% to 98.9%] | +0.001 [-0.011 to +0.010] | 20 | 17199 / 13157 | no clear effect |
| banshee: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 17199 / 13157 | no clear effect |
| banshee: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 17199 / 13157 | no clear effect |
| banshee: median h to Stage 2 | 3.1 [3.0 to 3.1] | 3.1 [3.0 to 3.1] | +0.0 [-0.1 to +0.1] | 20 | 16855 / 12894 | no clear effect |
| human: progression vs race average | +6.0% [+3.6% to +8.1%] | +8.7% [+6.9% to +10.2%] | +0.030 [+0.002 to +0.053] | 20 | 18452 / 17344 | real increase |
| elf: progression vs race average | +3.1% [+1.6% to +4.4%] | +6.0% [+4.0% to +7.5%] | +0.032 [-0.001 to +0.051] | 20 | 18620 / 17427 | no clear effect |
| dwarf: progression vs race average | -0.7% [-2.3% to -0.0%] | +1.5% [-0.3% to +3.4%] | +0.026 [+0.009 to +0.040] | 20 | 18555 / 17529 | real increase |
| beastfolk: progression vs race average | +9.1% [+7.8% to +10.4%] | +12.1% [+9.6% to +14.9%] | +0.025 [+0.010 to +0.051] | 20 | 18710 / 17457 | real increase |
| wolf: progression vs race average | +1.1% [-0.2% to +2.2%] | +3.7% [+2.1% to +5.2%] | +0.025 [+0.005 to +0.046] | 20 | 13048 / 11726 | real increase |
| hawk: progression vs race average | +0.7% [-0.9% to +2.5%] | +4.1% [+2.2% to +6.0%] | +0.036 [+0.007 to +0.056] | 20 | 9696 / 7981 | real increase |
| serpent: progression vs race average | -11.3% [-12.8% to -9.7%] | -8.7% [-9.8% to -6.7%] | +0.027 [+0.002 to +0.048] | 20 | 9780 / 7801 | real increase |
| bear: progression vs race average | +0.1% [-1.3% to +1.7%] | +2.7% [+1.5% to +5.1%] | +0.028 [+0.004 to +0.053] | 20 | 9739 / 7620 | real increase |
| slime: progression vs race average | +0.7% [-1.4% to +2.4%] | +3.3% [-0.2% to +5.4%] | +0.027 [-0.015 to +0.061] | 20 | 13134 / 11923 | no clear effect |
| goblin: progression vs race average | -0.3% [-1.2% to +2.5%] | +2.9% [+2.3% to +4.5%] | +0.030 [+0.007 to +0.042] | 20 | 13160 / 11928 | real increase |
| lamia: progression vs race average | +1.7% [+0.3% to +3.6%] | +4.6% [+2.0% to +6.8%] | +0.023 [+0.002 to +0.060] | 20 | 17521 / 13219 | real increase |
| ogre: progression vs race average | +2.7% [+2.1% to +4.5%] | +6.2% [+3.6% to +7.8%] | +0.031 [+0.010 to +0.053] | 20 | 9887 / 8026 | real increase |
| wisp: progression vs race average | -5.1% [-6.4% to -2.9%] | -2.3% [-3.6% to +0.1%] | +0.025 [+0.012 to +0.061] | 20 | 13163 / 11705 | real increase |
| dryad: progression vs race average | -2.4% [-3.5% to -0.1%] | -0.0% [-1.7% to +1.8%] | +0.020 [+0.006 to +0.044] | 20 | 9912 / 7865 | real increase |
| elemental: progression vs race average | -6.5% [-9.1% to -4.6%] | -4.0% [-6.0% to -1.3%] | +0.026 [-0.002 to +0.066] | 20 | 9779 / 7733 | no clear effect |
| fae: progression vs race average | -0.3% [-1.3% to +1.9%] | +1.8% [+0.8% to +3.6%] | +0.027 [-0.004 to +0.041] | 20 | 17195 / 12770 | no clear effect |
| mycelium: progression vs race average | +23.4% [+21.4% to +25.5%] | +27.3% [+23.4% to +32.5%] | +0.041 [+0.001 to +0.092] | 20 | 9686 / 7793 | real increase |
| clay_golem: progression vs race average | too few lives | | | | 0 / 11544 | too few lives |
| clockwork: progression vs race average | too few lives | | | | 0 / 7642 | too few lives |
| living_armor: progression vs race average | too few lives | | | | 0 / 7604 | too few lives |
| homunculus: progression vs race average | too few lives | | | | 0 / 12969 | too few lives |
| skeleton: progression vs race average | +3.7% [+2.4% to +6.0%] | +7.0% [+4.3% to +9.5%] | +0.026 [+0.008 to +0.051] | 20 | 13140 / 11815 | real increase |
| ghoul: progression vs race average | -5.6% [-6.8% to -3.2%] | -2.5% [-4.6% to +0.9%] | +0.034 [-0.004 to +0.071] | 20 | 13028 / 11681 | no clear effect |
| revenant: progression vs race average | -18.3% [-19.3% to -16.9%] | -15.5% [-19.3% to -14.3%] | +0.026 [-0.016 to +0.042] | 20 | 9715 / 7720 | no clear effect |
| banshee: progression vs race average | -4.0% [-5.1% to -3.1%] | -1.5% [-3.0% to +0.1%] | +0.024 [+0.014 to +0.043] | 20 | 17199 / 13157 | real increase |
| life: median h, all lives | 17.3 [17.3 to 17.4] | 17.3 [17.2 to 17.4] | +0.0 [-0.1 to +0.1] | 20 | 283119 / 281979 | no clear effect |
| life: median h, lives that died | 5.2 [5.0 to 5.6] | 5.3 [5.0 to 5.6] | +0.1 [-0.5 to +0.4] | 20 | 41083 / 37882 | no clear effect |
| life: share between 6 and 25 h | 83.3% [82.9% to 83.6%] | 83.5% [83.1% to 83.8%] | +0.002 [-0.002 to +0.007] | 20 | 283119 / 281979 | no clear effect |
| life: share that died | 14.6% [13.9% to 15.0%] | 13.5% [13.0% to 13.7%] | -0.011 [-0.016 to -0.003] | 20 | 283119 / 281979 | real decrease |
| life: share that passed at a shrine | 78.4% [78.0% to 79.0%] | 79.4% [79.2% to 79.9%] | +0.011 [+0.003 to +0.016] | 20 | 283119 / 281979 | real increase |
| deaths: share of lives, combat | 10.3% [9.8% to 10.8%] | 9.3% [9.0% to 9.6%] | -0.010 [-0.015 to -0.003] | 20 | 283119 / 281979 | real decrease |
| deaths: share of lives, hazard | 4.2% [4.0% to 4.5%] | 4.1% [3.9% to 4.3%] | -0.002 [-0.005 to +0.001] | 20 | 283119 / 281979 | no clear effect |
| where lives end: share in Stages 3 to 5 | 19.3% [19.0% to 19.6%] | 17.6% [17.3% to 18.0%] | -0.017 [-0.021 to -0.012] | 20 | 283119 / 281979 | real decrease |
| skills per life (median) | 7.0 [7.0 to 7.0] | 7.0 [7.0 to 7.0] | +0.0 [+0.0 to +0.0] | 20 | 283119 / 281979 | no clear effect |
| imprints per life (median) | 3.0 [3.0 to 3.0] | 3.0 [3.0 to 3.0] | +0.0 [+0.0 to +0.0] | 20 | 283119 / 281979 | no clear effect |
| lives per seed | 14159.5 [14074.0 to 14229.0] | 14096.5 [14055.9 to 14149.5] | -60.5 [-139.1 to +34.4] | 20 | 283119 / 281979 | no clear effect |

Differences in shares are in fractions (0.05 = 5 percentage points); differences in hours are in hours.
