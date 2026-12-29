# Paired comparison: run 25 to run 26

The same 20 seeds (1 to 20) were run on both code versions. For each metric the difference (run 26 minus run 25) is taken seed by seed, and shown as the median across seeds with its 90% range (5th to 95th percentile). An effect is called real only when that range does not cross zero; otherwise the verdict is "no clear effect". A seed where the metric is undefined in either version (for example no Explorer reached Stage 2) is left out of that metric's pairs, and the number of pairs is shown. A row computed from fewer than 100 lives across a batch, in either version, is marked "too few lives" and not read; the lives behind each statistic are shown.

| Metric | run 25 median [90% range] | run 26 median [90% range] | Difference, run 26 minus run 25 [90% range] | Pairs | Lives behind it (run 25 / run 26) | Verdict |
|---|---|---|---|---|---|---|
| share_stage2_by5h | 76.4% [76.0% to 77.0%] | 76.5% [76.1% to 77.1%] | +0.001 [-0.005 to +0.006] | 20 | 276005 / 283119 | no clear effect |
| share_stage2_by10h | 85.4% [85.1% to 86.0%] | 85.6% [85.1% to 86.2%] | +0.000 [-0.005 to +0.008] | 20 | 276005 / 283119 | no clear effect |
| share_stage2_by20h | 86.6% [86.4% to 87.3%] | 87.0% [86.6% to 87.5%] | +0.003 [-0.004 to +0.010] | 20 | 276005 / 283119 | no clear effect |
| share_stage2_by40h | 86.6% [86.4% to 87.3%] | 87.0% [86.6% to 87.5%] | +0.003 [-0.004 to +0.010] | 20 | 276005 / 283119 | no clear effect |
| share_stage3_by5h | 10.0% [9.8% to 10.4%] | 8.8% [8.5% to 9.1%] | -0.012 [-0.015 to -0.009] | 20 | 276005 / 283119 | real decrease |
| share_stage3_by10h | 19.1% [18.6% to 19.4%] | 16.6% [16.3% to 17.1%] | -0.025 [-0.029 to -0.018] | 20 | 276005 / 283119 | real decrease |
| share_stage3_by20h | 21.9% [21.5% to 22.3%] | 19.2% [18.9% to 19.6%] | -0.026 [-0.033 to -0.020] | 20 | 276005 / 283119 | real decrease |
| share_stage3_by40h | 22.0% [21.6% to 22.4%] | 19.3% [19.0% to 19.6%] | -0.026 [-0.033 to -0.020] | 20 | 276005 / 283119 | real decrease |
| share_stage4_by5h | 0.2% [0.2% to 0.3%] | 0.2% [0.1% to 0.3%] | -0.000 [-0.001 to +0.001] | 20 | 276005 / 283119 | no clear effect |
| share_stage4_by10h | 1.5% [1.4% to 1.7%] | 1.3% [1.2% to 1.5%] | -0.002 [-0.005 to +0.000] | 20 | 276005 / 283119 | no clear effect |
| share_stage4_by20h | 3.6% [3.4% to 3.7%] | 3.1% [3.0% to 3.4%] | -0.005 [-0.006 to -0.001] | 20 | 276005 / 283119 | real decrease |
| share_stage4_by40h | 3.9% [3.8% to 4.1%] | 3.4% [3.3% to 3.6%] | -0.005 [-0.006 to -0.002] | 20 | 276005 / 283119 | real decrease |
| share_stage5_by5h | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [-0.000 to +0.000] | 20 | 276005 / 283119 | no clear effect |
| share_stage5_by10h | 0.3% [0.2% to 0.4%] | 0.3% [0.2% to 0.4%] | +0.000 [-0.001 to +0.001] | 20 | 276005 / 283119 | no clear effect |
| share_stage5_by20h | 0.7% [0.6% to 0.8%] | 0.7% [0.5% to 0.7%] | -0.000 [-0.002 to +0.001] | 20 | 276005 / 283119 | no clear effect |
| share_stage5_by40h | 0.8% [0.6% to 0.9%] | 0.7% [0.6% to 0.8%] | -0.000 [-0.002 to +0.001] | 20 | 276005 / 283119 | no clear effect |
| fighter: reached Stage 2 | 85.0% [84.3% to 85.7%] | 84.4% [83.9% to 85.1%] | -0.007 [-0.014 to +0.006] | 20 | 139528 / 145368 | no clear effect |
| fighter: median h to Stage 2 | 2.1 [2.1 to 2.1] | 2.2 [2.2 to 2.2] | +0.1 [+0.0 to +0.1] | 20 | 118642 / 122749 | real increase |
| fighter: Stage 2 by 5 h | 80.3% [79.6% to 81.0%] | 78.8% [77.7% to 79.7%] | -0.014 [-0.025 to -0.000] | 20 | 139528 / 145368 | real decrease |
| fighter: Stage 2 by 10 h | 84.4% [83.5% to 85.1%] | 83.4% [82.7% to 84.0%] | -0.012 [-0.018 to +0.001] | 20 | 139528 / 145368 | no clear effect |
| fighter: Stage 2 by 20 h | 85.0% [84.3% to 85.7%] | 84.4% [83.8% to 85.1%] | -0.007 [-0.014 to +0.006] | 20 | 139528 / 145368 | no clear effect |
| fighter: Stage 2 by 40 h | 85.0% [84.3% to 85.7%] | 84.4% [83.9% to 85.1%] | -0.007 [-0.014 to +0.006] | 20 | 139528 / 145368 | no clear effect |
| fighter: share of lives that died | 19.3% [18.6% to 19.6%] | 25.8% [24.5% to 26.3%] | +0.064 [+0.051 to +0.073] | 20 | 139528 / 145368 | real increase |
| fighter: median life h | 16.6 [16.5 to 16.7] | 16.1 [16.0 to 16.3] | -0.4 [-0.6 to -0.3] | 20 | 139528 / 145368 | real decrease |
| fighter: median life h (died) | 4.6 [4.2 to 5.0] | 4.8 [4.5 to 5.1] | +0.3 [-0.3 to +0.7] | 20 | 26788 / 37112 | no clear effect |
| explorer: reached Stage 2 | 86.1% [85.2% to 87.0%] | 87.8% [86.5% to 88.9%] | +0.018 [+0.004 to +0.029] | 20 | 59373 / 60181 | real increase |
| explorer: median h to Stage 2 | 2.6 [2.5 to 2.6] | 2.5 [2.4 to 2.5] | -0.1 [-0.2 to -0.0] | 20 | 51130 / 52839 | real decrease |
| explorer: Stage 2 median vs Fighter | 1.22× [1.19× to 1.26×] | 1.14× [1.11× to 1.16×] | -0.073 [-0.127 to -0.042] | 20 | 51130 / 52839 | real decrease |
| explorer: Stage 2 by 5 h | 72.1% [71.1% to 72.9%] | 74.4% [72.9% to 75.8%] | +0.025 [+0.004 to +0.042] | 20 | 59373 / 60181 | real increase |
| explorer: Stage 2 by 10 h | 84.3% [83.4% to 85.1%] | 85.9% [84.9% to 87.2%] | +0.017 [+0.004 to +0.030] | 20 | 59373 / 60181 | real increase |
| explorer: Stage 2 by 20 h | 86.1% [85.2% to 87.0%] | 87.8% [86.5% to 88.9%] | +0.018 [+0.004 to +0.029] | 20 | 59373 / 60181 | real increase |
| explorer: Stage 2 by 40 h | 86.1% [85.2% to 87.0%] | 87.8% [86.5% to 88.9%] | +0.018 [+0.004 to +0.029] | 20 | 59373 / 60181 | real increase |
| explorer: share of lives that died | 4.1% [3.3% to 4.4%] | 5.0% [4.3% to 5.4%] | +0.008 [+0.001 to +0.020] | 20 | 59373 / 60181 | real increase |
| explorer: median life h | 18.3 [18.2 to 18.5] | 18.1 [18.0 to 18.2] | -0.2 [-0.4 to -0.1] | 20 | 59373 / 60181 | real decrease |
| explorer: median life h (died) | 9.4 [8.5 to 10.2] | 8.9 [7.8 to 9.9] | -0.6 [-2.0 to +1.4] | 20 | 2372 / 2972 | no clear effect |
| crafter: reached Stage 2 | 93.0% [92.1% to 93.7%] | 94.0% [92.8% to 94.7%] | +0.010 [-0.003 to +0.020] | 20 | 37208 / 37397 | no clear effect |
| crafter: median h to Stage 2 | 3.0 [3.0 to 3.1] | 3.0 [3.0 to 3.1] | +0.0 [-0.1 to +0.1] | 20 | 34589 / 35112 | no clear effect |
| crafter: Stage 2 median vs Fighter | 1.42× [1.38× to 1.46×] | 1.39× [1.36× to 1.44×] | -0.023 [-0.078 to +0.038] | 20 | 34589 / 35112 | no clear effect |
| crafter: Stage 2 by 5 h | 80.4% [78.5% to 81.6%] | 80.7% [79.4% to 81.4%] | +0.001 [-0.014 to +0.022] | 20 | 37208 / 37397 | no clear effect |
| crafter: Stage 2 by 10 h | 92.0% [90.8% to 93.1%] | 93.0% [91.9% to 93.5%] | +0.006 [-0.004 to +0.023] | 20 | 37208 / 37397 | no clear effect |
| crafter: Stage 2 by 20 h | 93.0% [92.1% to 93.7%] | 94.0% [92.8% to 94.7%] | +0.010 [-0.003 to +0.020] | 20 | 37208 / 37397 | no clear effect |
| crafter: Stage 2 by 40 h | 93.0% [92.1% to 93.7%] | 94.0% [92.8% to 94.7%] | +0.010 [-0.003 to +0.020] | 20 | 37208 / 37397 | no clear effect |
| crafter: share of lives that died | 1.5% [1.1% to 1.8%] | 1.8% [1.3% to 2.1%] | +0.003 [-0.003 to +0.010] | 20 | 37208 / 37397 | no clear effect |
| crafter: median life h | 19.0 [18.8 to 19.1] | 18.8 [18.7 to 19.1] | -0.1 [-0.4 to +0.1] | 20 | 37208 / 37397 | no clear effect |
| crafter: median life h (died) | 9.2 [7.0 to 12.2] | 9.5 [7.4 to 12.6] | +0.4 [-2.8 to +3.6] | 20 | 547 / 653 | no clear effect |
| peaceful: reached Stage 2 | 88.5% [86.5% to 89.6%] | 89.9% [88.4% to 90.9%] | +0.013 [+0.002 to +0.035] | 20 | 21006 / 21147 | real increase |
| peaceful: median h to Stage 2 | 3.1 [3.0 to 3.2] | 3.2 [2.9 to 3.2] | +0.0 [-0.1 to +0.1] | 20 | 18550 / 18990 | no clear effect |
| peaceful: Stage 2 median vs Fighter | 1.47× [1.44× to 1.52×] | 1.45× [1.36× to 1.48×] | -0.039 [-0.101 to +0.031] | 20 | 18550 / 18990 | no clear effect |
| peaceful: Stage 2 by 5 h | 70.5% [68.3% to 73.2%] | 72.4% [70.8% to 73.6%] | +0.018 [-0.002 to +0.039] | 20 | 21006 / 21147 | no clear effect |
| peaceful: Stage 2 by 10 h | 86.8% [85.1% to 88.5%] | 88.5% [87.0% to 89.3%] | +0.016 [+0.001 to +0.035] | 20 | 21006 / 21147 | real increase |
| peaceful: Stage 2 by 20 h | 88.5% [86.5% to 89.6%] | 89.9% [88.4% to 90.9%] | +0.013 [+0.002 to +0.035] | 20 | 21006 / 21147 | real increase |
| peaceful: Stage 2 by 40 h | 88.5% [86.5% to 89.6%] | 89.9% [88.4% to 90.9%] | +0.013 [+0.002 to +0.035] | 20 | 21006 / 21147 | real increase |
| peaceful: share of lives that died | 0.8% [0.5% to 1.2%] | 0.9% [0.6% to 1.5%] | +0.002 [-0.004 to +0.007] | 20 | 21006 / 21147 | no clear effect |
| peaceful: median life h | 18.9 [18.7 to 19.2] | 18.8 [18.6 to 19.1] | -0.1 [-0.5 to +0.3] | 20 | 21006 / 21147 | no clear effect |
| peaceful: median life h (died) | 12.9 [9.1 to 15.1] | 12.8 [9.4 to 16.0] | +0.7 [-3.2 to +3.2] | 20 | 174 / 203 | no clear effect |
| casual: reached Stage 2 | 86.8% [85.5% to 87.4%] | 87.0% [85.9% to 88.4%] | +0.005 [-0.016 to +0.023] | 20 | 18890 / 19026 | no clear effect |
| casual: median h to Stage 2 | 3.5 [3.3 to 3.6] | 3.4 [3.3 to 3.5] | -0.0 [-0.1 to +0.1] | 20 | 16353 / 16571 | no clear effect |
| casual: Stage 2 median vs Fighter | 1.64× [1.56× to 1.69×] | 1.57× [1.53× to 1.62×] | -0.073 [-0.116 to -0.011] | 20 | 16353 / 16571 | real decrease |
| casual: Stage 2 by 5 h | 60.3% [59.0% to 62.3%] | 61.9% [60.5% to 63.2%] | +0.012 [-0.002 to +0.036] | 20 | 18890 / 19026 | no clear effect |
| casual: Stage 2 by 10 h | 82.4% [81.7% to 83.5%] | 83.6% [82.1% to 84.8%] | +0.011 [-0.007 to +0.024] | 20 | 18890 / 19026 | no clear effect |
| casual: Stage 2 by 20 h | 86.8% [85.5% to 87.4%] | 87.0% [85.9% to 88.4%] | +0.005 [-0.016 to +0.023] | 20 | 18890 / 19026 | no clear effect |
| casual: Stage 2 by 40 h | 86.8% [85.5% to 87.4%] | 87.0% [85.9% to 88.4%] | +0.005 [-0.016 to +0.023] | 20 | 18890 / 19026 | no clear effect |
| casual: share of lives that died | 0.6% [0.2% to 0.9%] | 0.7% [0.4% to 1.1%] | +0.002 [-0.002 to +0.004] | 20 | 18890 / 19026 | no clear effect |
| casual: median life h | 18.6 [18.2 to 19.0] | 18.6 [18.3 to 18.8] | -0.1 [-0.3 to +0.2] | 20 | 18890 / 19026 | no clear effect |
| casual: median life h (died) | 9.8 [5.9 to 15.9] | 10.3 [6.3 to 15.1] | -0.6 [-9.3 to +5.7] | 20 | 117 / 143 | no clear effect |
| human: reached Stage 2 | 96.4% [95.3% to 97.1%] | 96.2% [95.3% to 97.6%] | -0.002 [-0.012 to +0.019] | 20 | 19593 / 18452 | no clear effect |
| human: reached Stage 3 | 52.6% [50.7% to 53.6%] | 52.6% [50.0% to 54.7%] | -0.001 [-0.016 to +0.025] | 20 | 19593 / 18452 | no clear effect |
| human: reached Stage 4 | 27.1% [25.3% to 28.9%] | 27.3% [25.6% to 29.7%] | +0.001 [-0.012 to +0.018] | 20 | 19593 / 18452 | no clear effect |
| human: median h to Stage 2 | 2.4 [2.3 to 2.5] | 2.4 [2.4 to 2.5] | +0.0 [-0.1 to +0.1] | 20 | 18852 / 17757 | no clear effect |
| elf: reached Stage 2 | 91.5% [89.9% to 93.0%] | 91.7% [90.3% to 92.6%] | +0.001 [-0.016 to +0.017] | 20 | 19647 / 18620 | no clear effect |
| elf: reached Stage 3 | 56.7% [54.3% to 58.2%] | 55.7% [53.3% to 58.3%] | -0.001 [-0.034 to +0.033] | 20 | 19647 / 18620 | no clear effect |
| elf: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 19647 / 18620 | no clear effect |
| elf: median h to Stage 2 | 2.6 [2.6 to 2.7] | 2.6 [2.6 to 2.7] | -0.0 [-0.1 to +0.0] | 20 | 17989 / 17052 | no clear effect |
| dwarf: reached Stage 2 | 96.8% [95.7% to 97.5%] | 96.8% [96.0% to 97.4%] | +0.000 [-0.014 to +0.013] | 20 | 19699 / 18555 | no clear effect |
| dwarf: reached Stage 3 | 4.1% [3.4% to 5.2%] | 3.9% [3.2% to 4.8%] | -0.004 [-0.013 to +0.016] | 20 | 19699 / 18555 | no clear effect |
| dwarf: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 19699 / 18555 | no clear effect |
| dwarf: median h to Stage 2 | 3.6 [3.4 to 3.7] | 3.6 [3.4 to 3.7] | -0.0 [-0.2 to +0.1] | 20 | 19058 / 17962 | no clear effect |
| beastfolk: reached Stage 2 | 98.6% [97.9% to 99.2%] | 98.4% [97.9% to 99.2%] | -0.000 [-0.007 to +0.010] | 20 | 19815 / 18710 | no clear effect |
| beastfolk: reached Stage 3 | 64.9% [62.8% to 66.6%] | 64.9% [63.7% to 66.3%] | +0.002 [-0.015 to +0.020] | 20 | 19815 / 18710 | no clear effect |
| beastfolk: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 19815 / 18710 | no clear effect |
| beastfolk: median h to Stage 2 | 2.6 [2.5 to 2.7] | 2.6 [2.5 to 2.7] | -0.0 [-0.1 to +0.2] | 20 | 19523 / 18423 | no clear effect |
| wolf: reached Stage 2 | 85.7% [83.3% to 87.1%] | 85.5% [82.9% to 86.6%] | -0.006 [-0.014 to +0.027] | 20 | 14171 / 13048 | no clear effect |
| wolf: reached Stage 3 | 25.0% [22.9% to 26.1%] | 24.5% [21.6% to 26.5%] | -0.007 [-0.035 to +0.030] | 20 | 14171 / 13048 | no clear effect |
| wolf: reached Stage 4 | 24.5% [22.0% to 25.5%] | 23.7% [21.2% to 26.0%] | -0.008 [-0.036 to +0.035] | 20 | 14171 / 13048 | no clear effect |
| wolf: median h to Stage 2 | 3.0 [2.9 to 3.1] | 2.9 [2.8 to 3.1] | -0.1 [-0.2 to +0.2] | 20 | 12127 / 11131 | no clear effect |
| hawk: reached Stage 2 | 90.0% [87.5% to 91.6%] | 90.4% [89.2% to 92.7%] | +0.003 [-0.017 to +0.033] | 20 | 12537 / 9696 | no clear effect |
| hawk: reached Stage 3 | 36.0% [33.6% to 38.4%] | 36.3% [33.6% to 39.6%] | +0.004 [-0.039 to +0.034] | 20 | 12537 / 9696 | no clear effect |
| hawk: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 12537 / 9696 | no clear effect |
| hawk: median h to Stage 2 | 2.3 [2.2 to 2.5] | 2.3 [2.2 to 2.5] | -0.0 [-0.3 to +0.2] | 20 | 11263 / 8779 | no clear effect |
| serpent: reached Stage 2 | 86.0% [84.8% to 87.1%] | 87.3% [85.2% to 88.2%] | +0.010 [-0.012 to +0.033] | 20 | 12629 / 9780 | no clear effect |
| serpent: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 12629 / 9780 | no clear effect |
| serpent: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 12629 / 9780 | no clear effect |
| serpent: median h to Stage 2 | 3.2 [3.2 to 3.4] | 3.2 [3.2 to 3.3] | -0.0 [-0.2 to +0.1] | 20 | 10856 / 8512 | no clear effect |
| bear: reached Stage 2 | 69.2% [66.6% to 73.2%] | 70.0% [67.0% to 72.4%] | -0.006 [-0.026 to +0.044] | 20 | 12717 / 9739 | no clear effect |
| bear: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 12717 / 9739 | no clear effect |
| bear: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 12717 / 9739 | no clear effect |
| bear: median h to Stage 2 | 1.6 [1.5 to 1.6] | 1.6 [1.5 to 1.6] | -0.0 [-0.1 to +0.1] | 20 | 8856 / 6804 | no clear effect |
| slime: reached Stage 2 | 84.2% [82.3% to 86.5%] | 84.9% [82.7% to 86.5%] | +0.005 [-0.028 to +0.039] | 20 | 14508 / 13134 | no clear effect |
| slime: reached Stage 3 | 32.8% [30.7% to 36.6%] | 34.0% [31.1% to 36.0%] | +0.006 [-0.023 to +0.038] | 20 | 14508 / 13134 | no clear effect |
| slime: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [-0.000 to +0.000] | 20 | 14508 / 13134 | no clear effect |
| slime: median h to Stage 2 | 2.0 [2.0 to 2.2] | 2.0 [1.9 to 2.1] | -0.0 [-0.1 to +0.0] | 20 | 12216 / 11120 | no clear effect |
| goblin: reached Stage 2 | 94.7% [93.1% to 95.7%] | 94.2% [92.9% to 95.3%] | -0.002 [-0.021 to +0.017] | 20 | 14357 / 13160 | no clear effect |
| goblin: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 14357 / 13160 | no clear effect |
| goblin: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 14357 / 13160 | no clear effect |
| goblin: median h to Stage 2 | 2.3 [2.2 to 2.4] | 2.2 [2.2 to 2.4] | -0.0 [-0.2 to +0.2] | 20 | 13570 / 12394 | no clear effect |
| lamia: reached Stage 2 | 96.5% [95.7% to 97.4%] | 96.7% [95.9% to 97.1%] | +0.001 [-0.009 to +0.008] | 20 | 25736 / 17521 | no clear effect |
| lamia: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 25736 / 17521 | no clear effect |
| lamia: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 25736 / 17521 | no clear effect |
| lamia: median h to Stage 2 | 2.0 [2.0 to 2.1] | 2.1 [1.9 to 2.1] | +0.0 [-0.1 to +0.1] | 20 | 24851 / 16929 | no clear effect |
| ogre: reached Stage 2 | 98.7% [97.9% to 99.4%] | 98.7% [98.0% to 99.4%] | +0.002 [-0.010 to +0.009] | 20 | 12946 / 9887 | no clear effect |
| ogre: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 12946 / 9887 | no clear effect |
| ogre: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 12946 / 9887 | no clear effect |
| ogre: median h to Stage 2 | 2.6 [2.4 to 2.7] | 2.6 [2.4 to 2.7] | -0.0 [-0.2 to +0.1] | 20 | 12773 / 9759 | no clear effect |
| wisp: reached Stage 2 | too few lives | | | | 0 / 13163 | too few lives |
| wisp: reached Stage 3 | too few lives | | | | 0 / 13163 | too few lives |
| wisp: reached Stage 4 | too few lives | | | | 0 / 13163 | too few lives |
| wisp: median h to Stage 2 | too few lives | | | | 0 / 11052 | too few lives |
| dryad: reached Stage 2 | too few lives | | | | 0 / 9912 | too few lives |
| dryad: reached Stage 3 | too few lives | | | | 0 / 9912 | too few lives |
| dryad: reached Stage 4 | too few lives | | | | 0 / 9912 | too few lives |
| dryad: median h to Stage 2 | too few lives | | | | 0 / 9178 | too few lives |
| elemental: reached Stage 2 | too few lives | | | | 0 / 9779 | too few lives |
| elemental: reached Stage 3 | too few lives | | | | 0 / 9779 | too few lives |
| elemental: reached Stage 4 | too few lives | | | | 0 / 9779 | too few lives |
| elemental: median h to Stage 2 | too few lives | | | | 0 / 7008 | too few lives |
| fae: reached Stage 2 | too few lives | | | | 0 / 17195 | too few lives |
| fae: reached Stage 3 | too few lives | | | | 0 / 17195 | too few lives |
| fae: reached Stage 4 | too few lives | | | | 0 / 17195 | too few lives |
| fae: median h to Stage 2 | too few lives | | | | 0 / 16126 | too few lives |
| mycelium: reached Stage 2 | 77.8% [75.1% to 80.0%] | 77.7% [74.1% to 80.4%] | -0.004 [-0.031 to +0.028] | 20 | 12409 / 9686 | no clear effect |
| mycelium: reached Stage 3 | 74.0% [71.8% to 76.8%] | 74.3% [70.3% to 76.8%] | -0.003 [-0.026 to +0.034] | 20 | 12409 / 9686 | no clear effect |
| mycelium: reached Stage 4 | 17.2% [14.8% to 19.3%] | 17.6% [14.8% to 19.8%] | +0.006 [-0.027 to +0.032] | 20 | 12409 / 9686 | no clear effect |
| mycelium: median h to Stage 2 | 2.1 [2.0 to 2.2] | 2.1 [2.0 to 2.2] | +0.0 [-0.2 to +0.1] | 20 | 9643 / 7502 | no clear effect |
| skeleton: reached Stage 2 | 94.8% [93.5% to 96.0%] | 94.9% [93.7% to 95.6%] | -0.000 [-0.014 to +0.021] | 20 | 13862 / 13140 | no clear effect |
| skeleton: reached Stage 3 | 26.3% [23.5% to 28.0%] | 26.2% [24.4% to 28.4%] | -0.003 [-0.019 to +0.032] | 20 | 13862 / 13140 | no clear effect |
| skeleton: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 13862 / 13140 | no clear effect |
| skeleton: median h to Stage 2 | 2.2 [2.2 to 2.3] | 2.3 [2.1 to 2.3] | +0.0 [-0.1 to +0.1] | 20 | 13139 / 12446 | no clear effect |
| ghoul: reached Stage 2 | 66.4% [63.7% to 67.5%] | 66.2% [62.2% to 69.2%] | -0.003 [-0.055 to +0.031] | 20 | 13785 / 13028 | no clear effect |
| ghoul: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 13785 / 13028 | no clear effect |
| ghoul: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 13785 / 13028 | no clear effect |
| ghoul: median h to Stage 2 | 1.9 [1.9 to 1.9] | 1.9 [1.9 to 1.9] | -0.0 [-0.0 to +0.0] | 20 | 9115 / 8587 | no clear effect |
| revenant: reached Stage 2 | 6.1% [5.1% to 7.1%] | 9.1% [7.3% to 10.7%] | +0.029 [+0.014 to +0.046] | 20 | 12459 / 9715 | real increase |
| revenant: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 12459 / 9715 | no clear effect |
| revenant: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 12459 / 9715 | no clear effect |
| revenant: median h to Stage 2 | 1.7 [1.6 to 1.8] | 1.7 [1.5 to 1.8] | +0.0 [-0.2 to +0.1] | 20 | 761 / 885 | no clear effect |
| banshee: reached Stage 2 | 98.1% [97.6% to 98.7%] | 98.0% [97.2% to 99.0%] | -0.003 [-0.008 to +0.007] | 20 | 25135 / 17199 | no clear effect |
| banshee: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 25135 / 17199 | no clear effect |
| banshee: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 25135 / 17199 | no clear effect |
| banshee: median h to Stage 2 | 3.1 [3.0 to 3.1] | 3.1 [3.0 to 3.1] | -0.0 [-0.1 to +0.1] | 20 | 24672 / 16855 | no clear effect |
| human: progression vs race average | +5.0% [+2.5% to +7.0%] | +6.0% [+3.6% to +8.1%] | +0.007 [-0.009 to +0.036] | 20 | 19593 / 18452 | no clear effect |
| elf: progression vs race average | +2.7% [+1.5% to +4.5%] | +3.1% [+1.6% to +4.4%] | +0.005 [-0.016 to +0.018] | 20 | 19647 / 18620 | no clear effect |
| dwarf: progression vs race average | -1.8% [-3.3% to -0.7%] | -0.7% [-2.3% to -0.0%] | +0.007 [-0.003 to +0.024] | 20 | 19699 / 18555 | no clear effect |
| beastfolk: progression vs race average | +8.9% [+7.5% to +10.1%] | +9.1% [+7.8% to +10.4%] | +0.009 [-0.014 to +0.019] | 20 | 19815 / 18710 | no clear effect |
| wolf: progression vs race average | +0.3% [-1.4% to +1.8%] | +1.1% [-0.2% to +2.2%] | +0.004 [-0.008 to +0.029] | 20 | 14171 / 13048 | no clear effect |
| hawk: progression vs race average | +0.7% [-1.2% to +1.8%] | +0.7% [-0.9% to +2.5%] | -0.001 [-0.015 to +0.027] | 20 | 12537 / 9696 | no clear effect |
| serpent: progression vs race average | -12.0% [-13.6% to -10.2%] | -11.3% [-12.8% to -9.7%] | +0.008 [-0.018 to +0.029] | 20 | 12629 / 9780 | no clear effect |
| bear: progression vs race average | -0.9% [-2.2% to +1.8%] | +0.1% [-1.3% to +1.7%] | +0.010 [-0.024 to +0.034] | 20 | 12717 / 9739 | no clear effect |
| slime: progression vs race average | -0.5% [-3.6% to +1.4%] | +0.7% [-1.4% to +2.4%] | +0.012 [-0.013 to +0.039] | 20 | 14508 / 13134 | no clear effect |
| goblin: progression vs race average | -0.3% [-3.2% to +0.7%] | -0.3% [-1.2% to +2.5%] | +0.005 [-0.015 to +0.034] | 20 | 14357 / 13160 | no clear effect |
| lamia: progression vs race average | +1.2% [-0.1% to +2.3%] | +1.7% [+0.3% to +3.6%] | +0.007 [-0.010 to +0.025] | 20 | 25736 / 17521 | no clear effect |
| ogre: progression vs race average | +2.1% [+0.2% to +4.5%] | +2.7% [+2.1% to +4.5%] | +0.003 [-0.012 to +0.028] | 20 | 12946 / 9887 | no clear effect |
| wisp: progression vs race average | too few lives | | | | 0 / 13163 | too few lives |
| dryad: progression vs race average | too few lives | | | | 0 / 9912 | too few lives |
| elemental: progression vs race average | too few lives | | | | 0 / 9779 | too few lives |
| fae: progression vs race average | too few lives | | | | 0 / 17195 | too few lives |
| mycelium: progression vs race average | +22.7% [+19.9% to +24.5%] | +23.4% [+21.4% to +25.5%] | +0.002 [-0.021 to +0.056] | 20 | 12409 / 9686 | no clear effect |
| skeleton: progression vs race average | +3.2% [+1.3% to +4.7%] | +3.7% [+2.4% to +6.0%] | +0.007 [-0.018 to +0.038] | 20 | 13862 / 13140 | no clear effect |
| ghoul: progression vs race average | -6.1% [-7.6% to -5.2%] | -5.6% [-6.8% to -3.2%] | +0.006 [-0.011 to +0.031] | 20 | 13785 / 13028 | no clear effect |
| revenant: progression vs race average | -19.3% [-20.7% to -17.9%] | -18.3% [-19.3% to -16.9%] | +0.009 [-0.003 to +0.030] | 20 | 12459 / 9715 | no clear effect |
| banshee: progression vs race average | -5.0% [-5.9% to -4.0%] | -4.0% [-5.1% to -3.1%] | +0.013 [-0.004 to +0.020] | 20 | 25135 / 17199 | no clear effect |
| life: median h, all lives | 17.6 [17.5 to 17.7] | 17.3 [17.3 to 17.4] | -0.3 [-0.4 to -0.2] | 20 | 276005 / 283119 | real decrease |
| life: median h, lives that died | 5.2 [4.8 to 5.6] | 5.2 [5.0 to 5.6] | +0.2 [-0.5 to +0.5] | 20 | 29998 / 41083 | no clear effect |
| life: share between 6 and 25 h | 84.8% [84.2% to 85.3%] | 83.3% [82.9% to 83.6%] | -0.014 [-0.020 to -0.011] | 20 | 276005 / 283119 | real decrease |
| life: share that died | 10.9% [10.5% to 11.1%] | 14.6% [13.9% to 15.0%] | +0.037 [+0.029 to +0.042] | 20 | 276005 / 283119 | real increase |
| life: share that passed at a shrine | 81.9% [81.6% to 82.2%] | 78.4% [78.0% to 79.0%] | -0.036 [-0.039 to -0.028] | 20 | 276005 / 283119 | real decrease |
| deaths: share of lives, combat | 6.8% [6.4% to 7.0%] | 10.3% [9.8% to 10.8%] | +0.036 [+0.030 to +0.041] | 20 | 276005 / 283119 | real increase |
| deaths: share of lives, hazard | 4.2% [4.0% to 4.3%] | 4.2% [4.0% to 4.5%] | +0.001 [-0.002 to +0.005] | 20 | 276005 / 283119 | no clear effect |
| where lives end: share in Stages 3 to 5 | 22.0% [21.6% to 22.4%] | 19.3% [19.0% to 19.6%] | -0.026 [-0.033 to -0.020] | 20 | 276005 / 283119 | real decrease |
| skills per life (median) | 7.5 [7.0 to 8.0] | 7.0 [7.0 to 7.0] | -0.5 [-1.0 to +0.0] | 20 | 276005 / 283119 | no clear effect |
| imprints per life (median) | 3.0 [3.0 to 3.0] | 3.0 [3.0 to 3.0] | +0.0 [+0.0 to +0.0] | 20 | 276005 / 283119 | no clear effect |
| lives per seed | 13807.5 [13744.5 to 13859.1] | 14159.5 [14074.0 to 14229.0] | +362.0 [+266.6 to +421.8] | 20 | 276005 / 283119 | real increase |

Differences in shares are in fractions (0.05 = 5 percentage points); differences in hours are in hours.
