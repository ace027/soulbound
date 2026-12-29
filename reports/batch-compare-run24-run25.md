# Paired comparison: run 24 to run 25

The same 20 seeds (1 to 20) were run on both code versions. For each metric the difference (run 25 minus run 24) is taken seed by seed, and shown as the median across seeds with its 90% range (5th to 95th percentile). An effect is called real only when that range does not cross zero; otherwise the verdict is "no clear effect". A seed where the metric is undefined in either version (for example no Explorer reached Stage 2) is left out of that metric's pairs, and the number of pairs is shown. A row computed from fewer than 100 lives across a batch, in either version, is marked "too few lives" and not read; the lives behind each statistic are shown.

| Metric | run 24 median [90% range] | run 25 median [90% range] | Difference, run 25 minus run 24 [90% range] | Pairs | Lives behind it (run 24 / run 25) | Verdict |
|---|---|---|---|---|---|---|
| share_stage2_by5h | 79.5% [78.9% to 80.2%] | 76.4% [76.0% to 77.0%] | -0.032 [-0.036 to -0.022] | 20 | 271878 / 276005 | real decrease |
| share_stage2_by10h | 89.6% [89.3% to 89.9%] | 85.4% [85.1% to 86.0%] | -0.042 [-0.048 to -0.037] | 20 | 271878 / 276005 | real decrease |
| share_stage2_by20h | 91.3% [91.0% to 91.7%] | 86.6% [86.4% to 87.3%] | -0.047 [-0.053 to -0.041] | 20 | 271878 / 276005 | real decrease |
| share_stage2_by40h | 91.3% [91.0% to 91.7%] | 86.6% [86.4% to 87.3%] | -0.047 [-0.053 to -0.041] | 20 | 271878 / 276005 | real decrease |
| share_stage3_by5h | 10.9% [10.4% to 11.1%] | 10.0% [9.8% to 10.4%] | -0.009 [-0.012 to -0.004] | 20 | 271878 / 276005 | real decrease |
| share_stage3_by10h | 21.3% [20.6% to 21.9%] | 19.1% [18.6% to 19.4%] | -0.024 [-0.026 to -0.015] | 20 | 271878 / 276005 | real decrease |
| share_stage3_by20h | 24.8% [24.2% to 25.3%] | 21.9% [21.5% to 22.3%] | -0.029 [-0.034 to -0.022] | 20 | 271878 / 276005 | real decrease |
| share_stage3_by40h | 24.8% [24.2% to 25.3%] | 22.0% [21.6% to 22.4%] | -0.029 [-0.035 to -0.022] | 20 | 271878 / 276005 | real decrease |
| share_stage4_by5h | 0.3% [0.3% to 0.4%] | 0.2% [0.2% to 0.3%] | -0.001 [-0.002 to +0.000] | 20 | 271878 / 276005 | no clear effect |
| share_stage4_by10h | 1.9% [1.8% to 2.0%] | 1.5% [1.4% to 1.7%] | -0.003 [-0.005 to -0.002] | 20 | 271878 / 276005 | real decrease |
| share_stage4_by20h | 4.5% [4.1% to 4.6%] | 3.6% [3.4% to 3.7%] | -0.008 [-0.011 to -0.005] | 20 | 271878 / 276005 | real decrease |
| share_stage4_by40h | 4.8% [4.5% to 5.1%] | 3.9% [3.8% to 4.1%] | -0.009 [-0.011 to -0.005] | 20 | 271878 / 276005 | real decrease |
| share_stage5_by5h | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 271878 / 276005 | no clear effect |
| share_stage5_by10h | 0.4% [0.3% to 0.4%] | 0.3% [0.2% to 0.4%] | -0.001 [-0.002 to +0.000] | 20 | 271878 / 276005 | no clear effect |
| share_stage5_by20h | 0.9% [0.7% to 1.0%] | 0.7% [0.6% to 0.8%] | -0.002 [-0.004 to -0.001] | 20 | 271878 / 276005 | real decrease |
| share_stage5_by40h | 1.0% [0.9% to 1.1%] | 0.8% [0.6% to 0.9%] | -0.002 [-0.004 to -0.001] | 20 | 271878 / 276005 | real decrease |
| fighter: reached Stage 2 | 88.4% [88.0% to 88.7%] | 85.0% [84.3% to 85.7%] | -0.033 [-0.042 to -0.027] | 20 | 138580 / 139528 | real decrease |
| fighter: median h to Stage 2 | 2.0 [2.0 to 2.1] | 2.1 [2.1 to 2.1] | +0.1 [+0.0 to +0.1] | 20 | 122475 / 118642 | real increase |
| fighter: Stage 2 by 5 h | 82.7% [82.1% to 83.4%] | 80.3% [79.6% to 81.0%] | -0.024 [-0.029 to -0.016] | 20 | 138580 / 139528 | real decrease |
| fighter: Stage 2 by 10 h | 87.6% [87.2% to 88.0%] | 84.4% [83.5% to 85.1%] | -0.031 [-0.040 to -0.027] | 20 | 138580 / 139528 | real decrease |
| fighter: Stage 2 by 20 h | 88.4% [88.0% to 88.7%] | 85.0% [84.3% to 85.7%] | -0.033 [-0.042 to -0.027] | 20 | 138580 / 139528 | real decrease |
| fighter: Stage 2 by 40 h | 88.4% [88.0% to 88.7%] | 85.0% [84.3% to 85.7%] | -0.033 [-0.042 to -0.027] | 20 | 138580 / 139528 | real decrease |
| fighter: share of lives that died | 19.3% [18.5% to 19.8%] | 19.3% [18.6% to 19.6%] | -0.001 [-0.007 to +0.007] | 20 | 138580 / 139528 | no clear effect |
| fighter: median life h | 16.7 [16.6 to 16.8] | 16.6 [16.5 to 16.7] | -0.1 [-0.2 to +0.0] | 20 | 138580 / 139528 | no clear effect |
| fighter: median life h (died) | 4.4 [4.0 to 4.9] | 4.6 [4.2 to 5.0] | +0.2 [-0.4 to +0.9] | 20 | 26741 / 26788 | no clear effect |
| explorer: reached Stage 2 | 93.4% [92.6% to 94.2%] | 86.1% [85.2% to 87.0%] | -0.072 [-0.084 to -0.061] | 20 | 58100 / 59373 | real decrease |
| explorer: median h to Stage 2 | 2.5 [2.4 to 2.5] | 2.6 [2.5 to 2.6] | +0.1 [+0.0 to +0.2] | 20 | 54251 / 51130 | real increase |
| explorer: Stage 2 median vs Fighter | 1.21× [1.18× to 1.26×] | 1.22× [1.19× to 1.26×] | +0.004 [-0.053 to +0.053] | 20 | 54251 / 51130 | no clear effect |
| explorer: Stage 2 by 5 h | 76.1% [74.7% to 77.4%] | 72.1% [71.1% to 72.9%] | -0.044 [-0.057 to -0.023] | 20 | 58100 / 59373 | real decrease |
| explorer: Stage 2 by 10 h | 90.4% [89.7% to 91.5%] | 84.3% [83.4% to 85.1%] | -0.062 [-0.075 to -0.051] | 20 | 58100 / 59373 | real decrease |
| explorer: Stage 2 by 20 h | 93.4% [92.6% to 94.2%] | 86.1% [85.2% to 87.0%] | -0.072 [-0.084 to -0.061] | 20 | 58100 / 59373 | real decrease |
| explorer: Stage 2 by 40 h | 93.4% [92.6% to 94.2%] | 86.1% [85.2% to 87.0%] | -0.072 [-0.084 to -0.061] | 20 | 58100 / 59373 | real decrease |
| explorer: share of lives that died | 4.4% [4.0% to 4.9%] | 4.1% [3.3% to 4.4%] | -0.005 [-0.011 to +0.002] | 20 | 58100 / 59373 | no clear effect |
| explorer: median life h | 18.7 [18.6 to 18.9] | 18.3 [18.2 to 18.5] | -0.4 [-0.6 to -0.2] | 20 | 58100 / 59373 | real decrease |
| explorer: median life h (died) | 9.4 [8.4 to 11.1] | 9.4 [8.5 to 10.2] | -0.2 [-1.7 to +1.3] | 20 | 2580 / 2372 | no clear effect |
| crafter: reached Stage 2 | 96.8% [96.3% to 97.4%] | 93.0% [92.1% to 93.7%] | -0.039 [-0.047 to -0.029] | 20 | 36296 / 37208 | real decrease |
| crafter: median h to Stage 2 | 3.1 [3.0 to 3.1] | 3.0 [3.0 to 3.1] | -0.0 [-0.1 to +0.0] | 20 | 35161 / 34589 | no clear effect |
| crafter: Stage 2 median vs Fighter | 1.50× [1.45× to 1.55×] | 1.42× [1.38× to 1.46×] | -0.077 [-0.131 to -0.026] | 20 | 35161 / 34589 | real decrease |
| crafter: Stage 2 by 5 h | 82.1% [80.6% to 83.3%] | 80.4% [78.5% to 81.6%] | -0.015 [-0.032 to +0.004] | 20 | 36296 / 37208 | no clear effect |
| crafter: Stage 2 by 10 h | 95.6% [94.8% to 96.2%] | 92.0% [90.8% to 93.1%] | -0.036 [-0.044 to -0.025] | 20 | 36296 / 37208 | real decrease |
| crafter: Stage 2 by 20 h | 96.8% [96.3% to 97.4%] | 93.0% [92.1% to 93.7%] | -0.039 [-0.047 to -0.029] | 20 | 36296 / 37208 | real decrease |
| crafter: Stage 2 by 40 h | 96.8% [96.3% to 97.4%] | 93.0% [92.1% to 93.7%] | -0.039 [-0.047 to -0.029] | 20 | 36296 / 37208 | real decrease |
| crafter: share of lives that died | 1.4% [1.0% to 1.7%] | 1.5% [1.1% to 1.8%] | +0.001 [-0.005 to +0.005] | 20 | 36296 / 37208 | no clear effect |
| crafter: median life h | 19.5 [19.2 to 19.6] | 19.0 [18.8 to 19.1] | -0.5 [-0.7 to -0.3] | 20 | 36296 / 37208 | real decrease |
| crafter: median life h (died) | 9.3 [7.3 to 11.9] | 9.2 [7.0 to 12.2] | -0.1 [-4.5 to +3.6] | 20 | 508 / 547 | no clear effect |
| peaceful: reached Stage 2 | 96.8% [96.2% to 97.5%] | 88.5% [86.5% to 89.6%] | -0.082 [-0.100 to -0.073] | 20 | 20304 / 21006 | real decrease |
| peaceful: median h to Stage 2 | 3.2 [3.0 to 3.3] | 3.1 [3.0 to 3.2] | +0.0 [-0.2 to +0.1] | 20 | 19660 / 18550 | no clear effect |
| peaceful: Stage 2 median vs Fighter | 1.55× [1.50× to 1.61×] | 1.47× [1.44× to 1.52×] | -0.067 [-0.140 to -0.009] | 20 | 19660 / 18550 | real decrease |
| peaceful: Stage 2 by 5 h | 77.0% [74.8% to 78.4%] | 70.5% [68.3% to 73.2%] | -0.062 [-0.092 to -0.032] | 20 | 20304 / 21006 | real decrease |
| peaceful: Stage 2 by 10 h | 94.8% [93.5% to 95.5%] | 86.8% [85.1% to 88.5%] | -0.079 [-0.098 to -0.058] | 20 | 20304 / 21006 | real decrease |
| peaceful: Stage 2 by 20 h | 96.8% [96.2% to 97.5%] | 88.5% [86.5% to 89.6%] | -0.082 [-0.100 to -0.073] | 20 | 20304 / 21006 | real decrease |
| peaceful: Stage 2 by 40 h | 96.8% [96.2% to 97.5%] | 88.5% [86.5% to 89.6%] | -0.082 [-0.100 to -0.073] | 20 | 20304 / 21006 | real decrease |
| peaceful: share of lives that died | 0.9% [0.5% to 1.4%] | 0.8% [0.5% to 1.2%] | -0.001 [-0.006 to +0.004] | 20 | 20304 / 21006 | no clear effect |
| peaceful: median life h | 19.6 [19.4 to 20.0] | 18.9 [18.7 to 19.2] | -0.7 [-1.2 to -0.4] | 20 | 20304 / 21006 | real decrease |
| peaceful: median life h (died) | 12.8 [7.9 to 17.4] | 12.9 [9.1 to 15.1] | -0.2 [-4.8 to +3.4] | 20 | 188 / 174 | no clear effect |
| casual: reached Stage 2 | 90.3% [88.5% to 91.6%] | 86.8% [85.5% to 87.4%] | -0.038 [-0.054 to -0.018] | 20 | 18598 / 18890 | real decrease |
| casual: median h to Stage 2 | 3.4 [3.3 to 3.5] | 3.5 [3.3 to 3.6] | +0.1 [+0.0 to +0.2] | 20 | 16787 / 16353 | real increase |
| casual: Stage 2 median vs Fighter | 1.66× [1.59× to 1.71×] | 1.64× [1.56× to 1.69×] | -0.025 [-0.069 to +0.047] | 20 | 16787 / 16353 | no clear effect |
| casual: Stage 2 by 5 h | 64.2% [62.2% to 66.5%] | 60.3% [59.0% to 62.3%] | -0.038 [-0.061 to -0.016] | 20 | 18598 / 18890 | real decrease |
| casual: Stage 2 by 10 h | 84.8% [82.2% to 86.2%] | 82.4% [81.7% to 83.5%] | -0.018 [-0.033 to -0.002] | 20 | 18598 / 18890 | real decrease |
| casual: Stage 2 by 20 h | 90.3% [88.5% to 91.6%] | 86.8% [85.5% to 87.4%] | -0.038 [-0.054 to -0.018] | 20 | 18598 / 18890 | real decrease |
| casual: Stage 2 by 40 h | 90.3% [88.5% to 91.6%] | 86.8% [85.5% to 87.4%] | -0.038 [-0.054 to -0.018] | 20 | 18598 / 18890 | real decrease |
| casual: share of lives that died | 0.6% [0.3% to 1.1%] | 0.6% [0.2% to 0.9%] | -0.001 [-0.003 to +0.003] | 20 | 18598 / 18890 | no clear effect |
| casual: median life h | 18.9 [18.7 to 19.2] | 18.6 [18.2 to 19.0] | -0.3 [-0.7 to +0.0] | 20 | 18598 / 18890 | no clear effect |
| casual: median life h (died) | 12.3 [6.7 to 17.3] | 9.8 [5.9 to 15.9] | -0.5 [-8.3 to +4.0] | 20 | 124 / 117 | no clear effect |
| human: reached Stage 2 | 95.7% [95.3% to 96.6%] | 96.4% [95.3% to 97.1%] | +0.003 [-0.007 to +0.013] | 20 | 23742 / 19593 | no clear effect |
| human: reached Stage 3 | 51.7% [49.7% to 53.6%] | 52.6% [50.7% to 53.6%] | +0.002 [-0.012 to +0.022] | 20 | 23742 / 19593 | no clear effect |
| human: reached Stage 4 | 27.0% [25.4% to 28.8%] | 27.1% [25.3% to 28.9%] | +0.001 [-0.022 to +0.020] | 20 | 23742 / 19593 | no clear effect |
| human: median h to Stage 2 | 2.4 [2.4 to 2.5] | 2.4 [2.3 to 2.5] | -0.0 [-0.1 to +0.1] | 20 | 22752 / 18852 | no clear effect |
| elf: reached Stage 2 | 92.0% [90.6% to 92.7%] | 91.5% [89.9% to 93.0%] | +0.000 [-0.015 to +0.010] | 20 | 23163 / 19647 | no clear effect |
| elf: reached Stage 3 | 55.5% [54.1% to 57.5%] | 56.7% [54.3% to 58.2%] | +0.003 [-0.027 to +0.030] | 20 | 23163 / 19647 | no clear effect |
| elf: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 23163 / 19647 | no clear effect |
| elf: median h to Stage 2 | 2.6 [2.6 to 2.7] | 2.6 [2.6 to 2.7] | +0.0 [-0.1 to +0.1] | 20 | 21259 / 17989 | no clear effect |
| dwarf: reached Stage 2 | 96.5% [95.5% to 97.5%] | 96.8% [95.7% to 97.5%] | +0.004 [-0.012 to +0.009] | 20 | 23657 / 19699 | no clear effect |
| dwarf: reached Stage 3 | 4.3% [3.3% to 5.4%] | 4.1% [3.4% to 5.2%] | -0.002 [-0.014 to +0.014] | 20 | 23657 / 19699 | no clear effect |
| dwarf: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 23657 / 19699 | no clear effect |
| dwarf: median h to Stage 2 | 3.5 [3.4 to 3.7] | 3.6 [3.4 to 3.7] | +0.0 [-0.1 to +0.2] | 20 | 22846 / 19058 | no clear effect |
| beastfolk: reached Stage 2 | 98.4% [98.0% to 98.8%] | 98.6% [97.9% to 99.2%] | +0.000 [-0.006 to +0.008] | 20 | 23332 / 19815 | no clear effect |
| beastfolk: reached Stage 3 | 64.4% [63.6% to 66.0%] | 64.9% [62.8% to 66.6%] | +0.002 [-0.013 to +0.017] | 20 | 23332 / 19815 | no clear effect |
| beastfolk: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 23332 / 19815 | no clear effect |
| beastfolk: median h to Stage 2 | 2.6 [2.5 to 2.7] | 2.6 [2.5 to 2.7] | +0.0 [-0.1 to +0.1] | 20 | 22963 / 19523 | no clear effect |
| wolf: reached Stage 2 | 85.0% [83.4% to 87.4%] | 85.7% [83.3% to 87.1%] | +0.008 [-0.012 to +0.025] | 20 | 17379 / 14171 | no clear effect |
| wolf: reached Stage 3 | 24.6% [23.3% to 26.8%] | 25.0% [22.9% to 26.1%] | -0.001 [-0.029 to +0.022] | 20 | 17379 / 14171 | no clear effect |
| wolf: reached Stage 4 | 23.9% [22.5% to 25.9%] | 24.5% [22.0% to 25.5%] | -0.001 [-0.027 to +0.023] | 20 | 17379 / 14171 | no clear effect |
| wolf: median h to Stage 2 | 3.0 [2.9 to 3.1] | 3.0 [2.9 to 3.1] | -0.1 [-0.2 to +0.2] | 20 | 14780 / 12127 | no clear effect |
| hawk: reached Stage 2 | 90.2% [89.0% to 91.3%] | 90.0% [87.5% to 91.6%] | -0.001 [-0.028 to +0.014] | 20 | 14562 / 12537 | no clear effect |
| hawk: reached Stage 3 | 36.4% [33.5% to 40.4%] | 36.0% [33.6% to 38.4%] | -0.006 [-0.048 to +0.038] | 20 | 14562 / 12537 | no clear effect |
| hawk: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 14562 / 12537 | no clear effect |
| hawk: median h to Stage 2 | 2.4 [2.1 to 2.6] | 2.3 [2.2 to 2.5] | -0.1 [-0.2 to +0.1] | 20 | 13113 / 11263 | no clear effect |
| serpent: reached Stage 2 | 86.7% [84.4% to 88.5%] | 86.0% [84.8% to 87.1%] | -0.007 [-0.027 to +0.024] | 20 | 14563 / 12629 | no clear effect |
| serpent: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 14563 / 12629 | no clear effect |
| serpent: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 14563 / 12629 | no clear effect |
| serpent: median h to Stage 2 | 3.3 [3.2 to 3.3] | 3.2 [3.2 to 3.4] | +0.0 [-0.1 to +0.1] | 20 | 12573 / 10856 | no clear effect |
| bear: reached Stage 2 | 69.8% [67.8% to 71.9%] | 69.2% [66.6% to 73.2%] | -0.004 [-0.038 to +0.036] | 20 | 14417 / 12717 | no clear effect |
| bear: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 14417 / 12717 | no clear effect |
| bear: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 14417 / 12717 | no clear effect |
| bear: median h to Stage 2 | 1.6 [1.5 to 1.7] | 1.6 [1.5 to 1.6] | -0.0 [-0.1 to +0.0] | 20 | 10070 / 8856 | no clear effect |
| slime: reached Stage 2 | 84.4% [82.6% to 85.8%] | 84.2% [82.3% to 86.5%] | +0.001 [-0.022 to +0.017] | 20 | 18269 / 14508 | no clear effect |
| slime: reached Stage 3 | 33.1% [31.0% to 35.0%] | 32.8% [30.7% to 36.6%] | +0.005 [-0.028 to +0.039] | 20 | 18269 / 14508 | no clear effect |
| slime: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 18269 / 14508 | no clear effect |
| slime: median h to Stage 2 | 2.0 [2.0 to 2.1] | 2.0 [2.0 to 2.2] | -0.0 [-0.1 to +0.2] | 20 | 15395 / 12216 | no clear effect |
| goblin: reached Stage 2 | 93.9% [92.7% to 95.6%] | 94.7% [93.1% to 95.7%] | +0.002 [-0.020 to +0.024] | 20 | 18138 / 14357 | no clear effect |
| goblin: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 18138 / 14357 | no clear effect |
| goblin: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 18138 / 14357 | no clear effect |
| goblin: median h to Stage 2 | 2.3 [2.2 to 2.3] | 2.3 [2.2 to 2.4] | +0.0 [-0.1 to +0.2] | 20 | 17067 / 13570 | no clear effect |
| lamia: reached Stage 2 | 96.5% [96.0% to 97.0%] | 96.5% [95.7% to 97.4%] | +0.000 [-0.008 to +0.008] | 20 | 51282 / 25736 | no clear effect |
| lamia: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 51282 / 25736 | no clear effect |
| lamia: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 51282 / 25736 | no clear effect |
| lamia: median h to Stage 2 | 2.0 [2.0 to 2.1] | 2.0 [2.0 to 2.1] | +0.0 [-0.1 to +0.1] | 20 | 49488 / 24851 | no clear effect |
| ogre: reached Stage 2 | 98.5% [98.2% to 99.2%] | 98.7% [97.9% to 99.4%] | -0.001 [-0.008 to +0.011] | 20 | 15272 / 12946 | no clear effect |
| ogre: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 15272 / 12946 | no clear effect |
| ogre: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 15272 / 12946 | no clear effect |
| ogre: median h to Stage 2 | 2.5 [2.4 to 2.7] | 2.6 [2.4 to 2.7] | +0.0 [-0.2 to +0.2] | 20 | 15066 / 12773 | no clear effect |
| mycelium: reached Stage 2 | 78.0% [75.2% to 78.9%] | 77.8% [75.1% to 80.0%] | +0.005 [-0.026 to +0.025] | 20 | 14102 / 12409 | no clear effect |
| mycelium: reached Stage 3 | 74.6% [72.8% to 76.4%] | 74.0% [71.8% to 76.8%] | -0.006 [-0.030 to +0.027] | 20 | 14102 / 12409 | no clear effect |
| mycelium: reached Stage 4 | 17.8% [14.1% to 19.3%] | 17.2% [14.8% to 19.3%] | -0.008 [-0.035 to +0.043] | 20 | 14102 / 12409 | no clear effect |
| mycelium: median h to Stage 2 | 2.1 [2.0 to 2.2] | 2.1 [2.0 to 2.2] | -0.0 [-0.2 to +0.1] | 20 | 10962 / 9643 | no clear effect |
| skeleton: reached Stage 2 | too few lives | | | | 0 / 13862 | too few lives |
| skeleton: reached Stage 3 | too few lives | | | | 0 / 13862 | too few lives |
| skeleton: reached Stage 4 | too few lives | | | | 0 / 13862 | too few lives |
| skeleton: median h to Stage 2 | too few lives | | | | 0 / 13139 | too few lives |
| ghoul: reached Stage 2 | too few lives | | | | 0 / 13785 | too few lives |
| ghoul: reached Stage 3 | too few lives | | | | 0 / 13785 | too few lives |
| ghoul: reached Stage 4 | too few lives | | | | 0 / 13785 | too few lives |
| ghoul: median h to Stage 2 | too few lives | | | | 0 / 9115 | too few lives |
| revenant: reached Stage 2 | too few lives | | | | 0 / 12459 | too few lives |
| revenant: reached Stage 3 | too few lives | | | | 0 / 12459 | too few lives |
| revenant: reached Stage 4 | too few lives | | | | 0 / 12459 | too few lives |
| revenant: median h to Stage 2 | too few lives | | | | 0 / 761 | too few lives |
| banshee: reached Stage 2 | too few lives | | | | 0 / 25135 | too few lives |
| banshee: reached Stage 3 | too few lives | | | | 0 / 25135 | too few lives |
| banshee: reached Stage 4 | too few lives | | | | 0 / 25135 | too few lives |
| banshee: median h to Stage 2 | too few lives | | | | 0 / 24672 | too few lives |
| human: progression vs race average | +3.7% [+2.0% to +6.0%] | +5.0% [+2.5% to +7.0%] | +0.013 [-0.019 to +0.033] | 20 | 23742 / 19593 | no clear effect |
| elf: progression vs race average | +0.9% [-0.2% to +1.9%] | +2.7% [+1.5% to +4.5%] | +0.017 [+0.002 to +0.036] | 20 | 23163 / 19647 | real increase |
| dwarf: progression vs race average | -3.3% [-3.9% to -2.1%] | -1.8% [-3.3% to -0.7%] | +0.014 [+0.000 to +0.028] | 20 | 23657 / 19699 | real increase |
| beastfolk: progression vs race average | +6.9% [+5.4% to +8.2%] | +8.9% [+7.5% to +10.1%] | +0.019 [+0.006 to +0.035] | 20 | 23332 / 19815 | real increase |
| wolf: progression vs race average | -2.2% [-3.6% to -1.4%] | +0.3% [-1.4% to +1.8%] | +0.030 [+0.005 to +0.039] | 20 | 17379 / 14171 | real increase |
| hawk: progression vs race average | -2.4% [-3.5% to -0.8%] | +0.7% [-1.2% to +1.8%] | +0.027 [+0.008 to +0.047] | 20 | 14562 / 12537 | real increase |
| serpent: progression vs race average | -14.5% [-16.2% to -12.3%] | -12.0% [-13.6% to -10.2%] | +0.029 [-0.006 to +0.045] | 20 | 14563 / 12629 | no clear effect |
| bear: progression vs race average | -2.9% [-4.2% to -1.7%] | -0.9% [-2.2% to +1.8%] | +0.021 [-0.005 to +0.046] | 20 | 14417 / 12717 | no clear effect |
| slime: progression vs race average | -2.8% [-4.1% to -0.7%] | -0.5% [-3.6% to +1.4%] | +0.022 [-0.013 to +0.048] | 20 | 18269 / 14508 | no clear effect |
| goblin: progression vs race average | -3.0% [-4.1% to -0.8%] | -0.3% [-3.2% to +0.7%] | +0.019 [-0.007 to +0.042] | 20 | 18138 / 14357 | no clear effect |
| lamia: progression vs race average | -0.6% [-2.1% to +0.3%] | +1.2% [-0.1% to +2.3%] | +0.020 [+0.005 to +0.032] | 20 | 51282 / 25736 | real increase |
| ogre: progression vs race average | +0.2% [-1.2% to +1.7%] | +2.1% [+0.2% to +4.5%] | +0.024 [+0.005 to +0.046] | 20 | 15272 / 12946 | real increase |
| mycelium: progression vs race average | +18.6% [+16.8% to +22.6%] | +22.7% [+19.9% to +24.5%] | +0.038 [-0.005 to +0.074] | 20 | 14102 / 12409 | no clear effect |
| skeleton: progression vs race average | too few lives | | | | 0 / 13862 | too few lives |
| ghoul: progression vs race average | too few lives | | | | 0 / 13785 | too few lives |
| revenant: progression vs race average | too few lives | | | | 0 / 12459 | too few lives |
| banshee: progression vs race average | too few lives | | | | 0 / 25135 | too few lives |
| life: median h, all lives | 17.9 [17.8 to 17.9] | 17.6 [17.5 to 17.7] | -0.2 [-0.4 to -0.2] | 20 | 271878 / 276005 | real decrease |
| life: median h, lives that died | 4.9 [4.7 to 5.5] | 5.2 [4.8 to 5.6] | +0.1 [-0.3 to +0.7] | 20 | 30141 / 29998 | no clear effect |
| life: share between 6 and 25 h | 82.9% [82.6% to 83.6%] | 84.8% [84.2% to 85.3%] | +0.018 [+0.012 to +0.022] | 20 | 271878 / 276005 | real increase |
| life: share that died | 11.1% [10.7% to 11.4%] | 10.9% [10.5% to 11.1%] | -0.003 [-0.005 to +0.003] | 20 | 271878 / 276005 | no clear effect |
| life: share that passed at a shrine | 81.6% [81.2% to 81.9%] | 81.9% [81.6% to 82.2%] | +0.004 [-0.001 to +0.006] | 20 | 271878 / 276005 | no clear effect |
| deaths: share of lives, combat | 6.6% [6.2% to 6.9%] | 6.8% [6.4% to 7.0%] | +0.001 [-0.004 to +0.004] | 20 | 271878 / 276005 | no clear effect |
| deaths: share of lives, hazard | 4.5% [4.2% to 4.7%] | 4.2% [4.0% to 4.3%] | -0.003 [-0.007 to -0.000] | 20 | 271878 / 276005 | real decrease |
| where lives end: share in Stages 3 to 5 | 24.8% [24.2% to 25.3%] | 22.0% [21.6% to 22.4%] | -0.029 [-0.035 to -0.022] | 20 | 271878 / 276005 | real decrease |
| skills per life (median) | 8.0 [8.0 to 8.0] | 7.5 [7.0 to 8.0] | -0.5 [-1.0 to +0.0] | 20 | 271878 / 276005 | no clear effect |
| imprints per life (median) | 3.0 [3.0 to 3.0] | 3.0 [3.0 to 3.0] | +0.0 [+0.0 to +0.0] | 20 | 271878 / 276005 | no clear effect |
| lives per seed | 13600.0 [13512.2 to 13664.5] | 13807.5 [13744.5 to 13859.1] | +204.5 [+127.3 to +270.2] | 20 | 271878 / 276005 | real increase |

Differences in shares are in fractions (0.05 = 5 percentage points); differences in hours are in hours.
