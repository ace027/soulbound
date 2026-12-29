# Paired comparison: run 23 to run 24

The same 20 seeds (1 to 20) were run on both code versions. For each metric the difference (run 24 minus run 23) is taken seed by seed, and shown as the median across seeds with its 90% range (5th to 95th percentile). An effect is called real only when that range does not cross zero; otherwise the verdict is "no clear effect". A seed where the metric is undefined in either version (for example no Explorer reached Stage 2) is left out of that metric's pairs, and the number of pairs is shown. A row computed from fewer than 100 lives across a batch, in either version, is marked "too few lives" and not read; the lives behind each statistic are shown.

| Metric | run 23 median [90% range] | run 24 median [90% range] | Difference, run 24 minus run 23 [90% range] | Pairs | Lives behind it (run 23 / run 24) | Verdict |
|---|---|---|---|---|---|---|
| share_stage2_by5h | 76.3% [76.0% to 76.7%] | 79.5% [78.9% to 80.2%] | +0.032 [+0.026 to +0.036] | 20 | 271006 / 271878 | real increase |
| share_stage2_by10h | 87.0% [86.6% to 87.4%] | 89.6% [89.3% to 89.9%] | +0.025 [+0.022 to +0.031] | 20 | 271006 / 271878 | real increase |
| share_stage2_by20h | 88.7% [88.2% to 89.0%] | 91.3% [91.0% to 91.7%] | +0.026 [+0.023 to +0.033] | 20 | 271006 / 271878 | real increase |
| share_stage2_by40h | 88.7% [88.2% to 89.0%] | 91.3% [91.0% to 91.7%] | +0.026 [+0.023 to +0.033] | 20 | 271006 / 271878 | real increase |
| share_stage3_by5h | 14.2% [13.8% to 14.7%] | 10.9% [10.4% to 11.1%] | -0.033 [-0.041 to -0.030] | 20 | 271006 / 271878 | real decrease |
| share_stage3_by10h | 27.7% [27.1% to 28.1%] | 21.3% [20.6% to 21.9%] | -0.063 [-0.073 to -0.056] | 20 | 271006 / 271878 | real decrease |
| share_stage3_by20h | 32.0% [31.7% to 32.9%] | 24.8% [24.2% to 25.3%] | -0.072 [-0.082 to -0.065] | 20 | 271006 / 271878 | real decrease |
| share_stage3_by40h | 32.1% [31.7% to 32.9%] | 24.8% [24.2% to 25.3%] | -0.072 [-0.083 to -0.066] | 20 | 271006 / 271878 | real decrease |
| share_stage4_by5h | 0.4% [0.4% to 0.5%] | 0.3% [0.3% to 0.4%] | -0.001 [-0.002 to +0.000] | 20 | 271006 / 271878 | no clear effect |
| share_stage4_by10h | 2.5% [2.4% to 2.7%] | 1.9% [1.8% to 2.0%] | -0.006 [-0.008 to -0.004] | 20 | 271006 / 271878 | real decrease |
| share_stage4_by20h | 5.7% [5.6% to 6.0%] | 4.5% [4.1% to 4.6%] | -0.012 [-0.018 to -0.011] | 20 | 271006 / 271878 | real decrease |
| share_stage4_by40h | 6.2% [6.0% to 6.4%] | 4.8% [4.5% to 5.1%] | -0.013 [-0.018 to -0.010] | 20 | 271006 / 271878 | real decrease |
| share_stage5_by5h | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 271006 / 271878 | no clear effect |
| share_stage5_by10h | 0.5% [0.4% to 0.6%] | 0.4% [0.3% to 0.4%] | -0.001 [-0.002 to +0.000] | 20 | 271006 / 271878 | no clear effect |
| share_stage5_by20h | 1.1% [0.9% to 1.3%] | 0.9% [0.7% to 1.0%] | -0.002 [-0.004 to -0.000] | 20 | 271006 / 271878 | real decrease |
| share_stage5_by40h | 1.2% [1.1% to 1.4%] | 1.0% [0.9% to 1.1%] | -0.002 [-0.004 to -0.001] | 20 | 271006 / 271878 | real decrease |
| fighter: reached Stage 2 | 84.3% [83.8% to 84.7%] | 88.4% [88.0% to 88.7%] | +0.041 [+0.037 to +0.048] | 20 | 140192 / 138580 | real increase |
| fighter: median h to Stage 2 | 2.2 [2.2 to 2.2] | 2.0 [2.0 to 2.1] | -0.2 [-0.2 to -0.1] | 20 | 118126 / 122475 | real decrease |
| fighter: Stage 2 by 5 h | 78.7% [78.3% to 79.3%] | 82.7% [82.1% to 83.4%] | +0.041 [+0.034 to +0.046] | 20 | 140192 / 138580 | real increase |
| fighter: Stage 2 by 10 h | 83.2% [82.7% to 83.6%] | 87.6% [87.2% to 88.0%] | +0.044 [+0.040 to +0.050] | 20 | 140192 / 138580 | real increase |
| fighter: Stage 2 by 20 h | 84.3% [83.8% to 84.7%] | 88.4% [88.0% to 88.7%] | +0.041 [+0.037 to +0.048] | 20 | 140192 / 138580 | real increase |
| fighter: Stage 2 by 40 h | 84.3% [83.8% to 84.7%] | 88.4% [88.0% to 88.7%] | +0.041 [+0.037 to +0.048] | 20 | 140192 / 138580 | real increase |
| fighter: share of lives that died | 22.4% [21.7% to 23.2%] | 19.3% [18.5% to 19.8%] | -0.032 [-0.040 to -0.019] | 20 | 140192 / 138580 | real decrease |
| fighter: median life h | 16.7 [16.5 to 16.8] | 16.7 [16.6 to 16.8] | +0.0 [-0.2 to +0.2] | 20 | 140192 / 138580 | no clear effect |
| fighter: median life h (died) | 3.9 [3.5 to 4.3] | 4.4 [4.0 to 4.9] | +0.5 [-0.1 to +1.1] | 20 | 31448 / 26741 | no clear effect |
| explorer: reached Stage 2 | 91.8% [90.8% to 92.6%] | 93.4% [92.6% to 94.2%] | +0.016 [+0.007 to +0.027] | 20 | 57019 / 58100 | real increase |
| explorer: median h to Stage 2 | 2.5 [2.5 to 2.5] | 2.5 [2.4 to 2.5] | -0.0 [-0.1 to +0.0] | 20 | 52360 / 54251 | no clear effect |
| explorer: Stage 2 median vs Fighter | 1.13× [1.12× to 1.17×] | 1.21× [1.18× to 1.26×] | +0.078 [+0.047 to +0.110] | 20 | 52360 / 54251 | real increase |
| explorer: Stage 2 by 5 h | 71.5% [70.6% to 72.6%] | 76.1% [74.7% to 77.4%] | +0.046 [+0.032 to +0.062] | 20 | 57019 / 58100 | real increase |
| explorer: Stage 2 by 10 h | 89.9% [88.8% to 90.4%] | 90.4% [89.7% to 91.5%] | +0.007 [-0.002 to +0.019] | 20 | 57019 / 58100 | no clear effect |
| explorer: Stage 2 by 20 h | 91.8% [90.8% to 92.6%] | 93.4% [92.6% to 94.2%] | +0.016 [+0.007 to +0.027] | 20 | 57019 / 58100 | real increase |
| explorer: Stage 2 by 40 h | 91.8% [90.8% to 92.6%] | 93.4% [92.6% to 94.2%] | +0.016 [+0.007 to +0.027] | 20 | 57019 / 58100 | real increase |
| explorer: share of lives that died | 4.7% [4.1% to 5.1%] | 4.4% [4.0% to 4.9%] | -0.002 [-0.008 to +0.004] | 20 | 57019 / 58100 | no clear effect |
| explorer: median life h | 19.1 [18.9 to 19.2] | 18.7 [18.6 to 18.9] | -0.3 [-0.4 to -0.2] | 20 | 57019 / 58100 | real decrease |
| explorer: median life h (died) | 9.3 [8.4 to 10.1] | 9.4 [8.4 to 11.1] | +0.3 [-1.5 to +1.7] | 20 | 2655 / 2580 | no clear effect |
| crafter: reached Stage 2 | 96.4% [95.8% to 96.9%] | 96.8% [96.3% to 97.4%] | +0.006 [-0.003 to +0.014] | 20 | 35556 / 36296 | no clear effect |
| crafter: median h to Stage 2 | 3.1 [3.0 to 3.2] | 3.1 [3.0 to 3.1] | -0.0 [-0.1 to +0.1] | 20 | 34257 / 35161 | no clear effect |
| crafter: Stage 2 median vs Fighter | 1.40× [1.36× to 1.45×] | 1.50× [1.45× to 1.55×] | +0.108 [+0.034 to +0.144] | 20 | 34257 / 35161 | real increase |
| crafter: Stage 2 by 5 h | 81.7% [79.9% to 82.6%] | 82.1% [80.6% to 83.3%] | +0.006 [-0.018 to +0.024] | 20 | 35556 / 36296 | no clear effect |
| crafter: Stage 2 by 10 h | 94.7% [94.2% to 95.2%] | 95.6% [94.8% to 96.2%] | +0.007 [-0.002 to +0.019] | 20 | 35556 / 36296 | no clear effect |
| crafter: Stage 2 by 20 h | 96.4% [95.8% to 96.9%] | 96.8% [96.3% to 97.4%] | +0.006 [-0.003 to +0.014] | 20 | 35556 / 36296 | no clear effect |
| crafter: Stage 2 by 40 h | 96.4% [95.8% to 96.9%] | 96.8% [96.3% to 97.4%] | +0.006 [-0.003 to +0.014] | 20 | 35556 / 36296 | no clear effect |
| crafter: share of lives that died | 1.6% [1.4% to 1.9%] | 1.4% [1.0% to 1.7%] | -0.002 [-0.006 to +0.000] | 20 | 35556 / 36296 | no clear effect |
| crafter: median life h | 19.8 [19.5 to 20.0] | 19.5 [19.2 to 19.6] | -0.3 [-0.6 to -0.1] | 20 | 35556 / 36296 | real decrease |
| crafter: median life h (died) | 10.0 [8.0 to 12.7] | 9.3 [7.3 to 11.9] | -0.2 [-4.0 to +1.9] | 20 | 587 / 508 | no clear effect |
| peaceful: reached Stage 2 | 96.7% [96.0% to 97.4%] | 96.8% [96.2% to 97.5%] | +0.002 [-0.011 to +0.011] | 20 | 19771 / 20304 | no clear effect |
| peaceful: median h to Stage 2 | 3.2 [3.0 to 3.3] | 3.2 [3.0 to 3.3] | +0.0 [-0.2 to +0.1] | 20 | 19107 / 19660 | no clear effect |
| peaceful: Stage 2 median vs Fighter | 1.44× [1.38× to 1.49×] | 1.55× [1.50× to 1.61×] | +0.110 [+0.021 to +0.193] | 20 | 19107 / 19660 | real increase |
| peaceful: Stage 2 by 5 h | 76.8% [74.9% to 79.1%] | 77.0% [74.8% to 78.4%] | +0.003 [-0.026 to +0.018] | 20 | 19771 / 20304 | no clear effect |
| peaceful: Stage 2 by 10 h | 94.2% [93.3% to 95.3%] | 94.8% [93.5% to 95.5%] | +0.010 [-0.011 to +0.018] | 20 | 19771 / 20304 | no clear effect |
| peaceful: Stage 2 by 20 h | 96.7% [96.0% to 97.4%] | 96.8% [96.2% to 97.5%] | +0.002 [-0.011 to +0.011] | 20 | 19771 / 20304 | no clear effect |
| peaceful: Stage 2 by 40 h | 96.7% [96.0% to 97.4%] | 96.8% [96.2% to 97.5%] | +0.002 [-0.011 to +0.011] | 20 | 19771 / 20304 | no clear effect |
| peaceful: share of lives that died | 0.8% [0.4% to 1.5%] | 0.9% [0.5% to 1.4%] | +0.002 [-0.005 to +0.006] | 20 | 19771 / 20304 | no clear effect |
| peaceful: median life h | 20.1 [20.0 to 20.5] | 19.6 [19.4 to 20.0] | -0.6 [-0.8 to +0.0] | 20 | 19771 / 20304 | no clear effect |
| peaceful: median life h (died) | 14.1 [9.6 to 19.5] | 12.8 [7.9 to 17.4] | -1.1 [-6.2 to +4.8] | 20 | 166 / 188 | no clear effect |
| casual: reached Stage 2 | 89.3% [87.8% to 90.7%] | 90.3% [88.5% to 91.6%] | +0.012 [-0.017 to +0.032] | 20 | 18468 / 18598 | no clear effect |
| casual: median h to Stage 2 | 3.4 [3.3 to 3.5] | 3.4 [3.3 to 3.5] | -0.0 [-0.1 to +0.1] | 20 | 16497 / 16787 | no clear effect |
| casual: Stage 2 median vs Fighter | 1.56× [1.51× to 1.58×] | 1.66× [1.59× to 1.71×] | +0.102 [+0.041 to +0.169] | 20 | 16497 / 16787 | real increase |
| casual: Stage 2 by 5 h | 62.8% [60.4% to 64.2%] | 64.2% [62.2% to 66.5%] | +0.013 [-0.009 to +0.044] | 20 | 18468 / 18598 | no clear effect |
| casual: Stage 2 by 10 h | 85.3% [84.0% to 87.1%] | 84.8% [82.2% to 86.2%] | -0.008 [-0.034 to +0.017] | 20 | 18468 / 18598 | no clear effect |
| casual: Stage 2 by 20 h | 89.3% [87.8% to 90.7%] | 90.3% [88.5% to 91.6%] | +0.012 [-0.017 to +0.032] | 20 | 18468 / 18598 | no clear effect |
| casual: Stage 2 by 40 h | 89.3% [87.8% to 90.7%] | 90.3% [88.5% to 91.6%] | +0.012 [-0.017 to +0.032] | 20 | 18468 / 18598 | no clear effect |
| casual: share of lives that died | 0.8% [0.3% to 1.1%] | 0.6% [0.3% to 1.1%] | +0.000 [-0.004 to +0.003] | 20 | 18468 / 18598 | no clear effect |
| casual: median life h | 19.1 [18.8 to 19.4] | 18.9 [18.7 to 19.2] | -0.2 [-0.5 to +0.2] | 20 | 18468 / 18598 | no clear effect |
| casual: median life h (died) | 11.6 [8.4 to 16.0] | 12.3 [6.7 to 17.3] | +0.2 [-4.1 to +5.2] | 20 | 136 / 124 | no clear effect |
| human: reached Stage 2 | 95.8% [95.0% to 96.3%] | 95.7% [95.3% to 96.6%] | +0.001 [-0.007 to +0.009] | 20 | 28537 / 23742 | no clear effect |
| human: reached Stage 3 | 52.8% [50.5% to 54.6%] | 51.7% [49.7% to 53.6%] | -0.004 [-0.039 to +0.018] | 20 | 28537 / 23742 | no clear effect |
| human: reached Stage 4 | 27.4% [25.7% to 28.7%] | 27.0% [25.4% to 28.8%] | -0.001 [-0.020 to +0.017] | 20 | 28537 / 23742 | no clear effect |
| human: median h to Stage 2 | 2.4 [2.4 to 2.5] | 2.4 [2.4 to 2.5] | +0.0 [-0.1 to +0.1] | 20 | 27317 / 22752 | no clear effect |
| elf: reached Stage 2 | 91.1% [89.9% to 92.4%] | 92.0% [90.6% to 92.7%] | +0.009 [-0.009 to +0.022] | 20 | 28565 / 23163 | no clear effect |
| elf: reached Stage 3 | 54.6% [52.3% to 56.3%] | 55.5% [54.1% to 57.5%] | +0.017 [-0.008 to +0.037] | 20 | 28565 / 23163 | no clear effect |
| elf: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 28565 / 23163 | no clear effect |
| elf: median h to Stage 2 | 2.6 [2.6 to 2.7] | 2.6 [2.6 to 2.7] | -0.0 [-0.1 to +0.1] | 20 | 26029 / 21259 | no clear effect |
| dwarf: reached Stage 2 | 96.8% [95.9% to 97.3%] | 96.5% [95.5% to 97.5%] | -0.004 [-0.012 to +0.010] | 20 | 28519 / 23657 | no clear effect |
| dwarf: reached Stage 3 | 4.3% [3.3% to 5.1%] | 4.3% [3.3% to 5.4%] | +0.002 [-0.014 to +0.015] | 20 | 28519 / 23657 | no clear effect |
| dwarf: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 28519 / 23657 | no clear effect |
| dwarf: median h to Stage 2 | 3.6 [3.5 to 3.7] | 3.5 [3.4 to 3.7] | -0.0 [-0.1 to +0.1] | 20 | 27579 / 22846 | no clear effect |
| beastfolk: reached Stage 2 | 98.4% [98.0% to 98.9%] | 98.4% [98.0% to 98.8%] | +0.001 [-0.005 to +0.004] | 20 | 28435 / 23332 | no clear effect |
| beastfolk: reached Stage 3 | 64.7% [62.5% to 66.0%] | 64.4% [63.6% to 66.0%] | -0.002 [-0.015 to +0.019] | 20 | 28435 / 23332 | no clear effect |
| beastfolk: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 28435 / 23332 | no clear effect |
| beastfolk: median h to Stage 2 | 2.6 [2.5 to 2.7] | 2.6 [2.5 to 2.7] | +0.0 [-0.1 to +0.1] | 20 | 27987 / 22963 | no clear effect |
| wolf: reached Stage 2 | 84.7% [83.3% to 86.2%] | 85.0% [83.4% to 87.4%] | +0.004 [-0.019 to +0.024] | 20 | 22323 / 17379 | no clear effect |
| wolf: reached Stage 3 | 24.0% [22.2% to 24.9%] | 24.6% [23.3% to 26.8%] | +0.010 [-0.012 to +0.042] | 20 | 22323 / 17379 | no clear effect |
| wolf: reached Stage 4 | 23.3% [21.7% to 24.3%] | 23.9% [22.5% to 25.9%] | +0.008 [-0.014 to +0.039] | 20 | 22323 / 17379 | no clear effect |
| wolf: median h to Stage 2 | 2.9 [2.8 to 3.1] | 3.0 [2.9 to 3.1] | +0.1 [-0.1 to +0.2] | 20 | 18904 / 14780 | no clear effect |
| hawk: reached Stage 2 | 90.1% [88.9% to 90.9%] | 90.2% [89.0% to 91.3%] | +0.003 [-0.018 to +0.022] | 20 | 23719 / 14562 | no clear effect |
| hawk: reached Stage 3 | 35.7% [33.4% to 38.4%] | 36.4% [33.5% to 40.4%] | +0.007 [-0.024 to +0.036] | 20 | 23719 / 14562 | no clear effect |
| hawk: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 23719 / 14562 | no clear effect |
| hawk: median h to Stage 2 | 2.3 [2.2 to 2.4] | 2.4 [2.1 to 2.6] | +0.1 [-0.1 to +0.3] | 20 | 21354 / 13113 | no clear effect |
| serpent: reached Stage 2 | 86.1% [85.1% to 87.2%] | 86.7% [84.4% to 88.5%] | +0.004 [-0.022 to +0.022] | 20 | 23437 / 14563 | no clear effect |
| serpent: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 23437 / 14563 | no clear effect |
| serpent: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 23437 / 14563 | no clear effect |
| serpent: median h to Stage 2 | 3.3 [3.2 to 3.4] | 3.3 [3.2 to 3.3] | -0.0 [-0.1 to +0.1] | 20 | 20181 / 12573 | no clear effect |
| bear: reached Stage 2 | 69.7% [67.6% to 71.0%] | 69.8% [67.8% to 71.9%] | +0.006 [-0.030 to +0.040] | 20 | 23231 / 14417 | no clear effect |
| bear: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 23231 / 14417 | no clear effect |
| bear: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 23231 / 14417 | no clear effect |
| bear: median h to Stage 2 | 1.6 [1.5 to 1.6] | 1.6 [1.5 to 1.7] | +0.0 [-0.0 to +0.1] | 20 | 16152 / 10070 | no clear effect |
| slime: reached Stage 2 | 84.3% [83.0% to 85.9%] | 84.4% [82.6% to 85.8%] | -0.006 [-0.023 to +0.024] | 20 | 21026 / 18269 | no clear effect |
| slime: reached Stage 3 | 32.5% [31.7% to 35.4%] | 33.1% [31.0% to 35.0%] | +0.007 [-0.030 to +0.021] | 20 | 21026 / 18269 | no clear effect |
| slime: reached Stage 4 | 0.0% [0.0% to 0.1%] | 0.0% [0.0% to 0.0%] | +0.000 [-0.001 to +0.000] | 20 | 21026 / 18269 | no clear effect |
| slime: median h to Stage 2 | 2.0 [2.0 to 2.1] | 2.0 [2.0 to 2.1] | -0.0 [-0.1 to +0.1] | 20 | 17753 / 15395 | no clear effect |
| goblin: reached Stage 2 | 94.7% [93.8% to 95.3%] | 93.9% [92.7% to 95.6%] | -0.008 [-0.025 to +0.011] | 20 | 21092 / 18138 | no clear effect |
| goblin: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 21092 / 18138 | no clear effect |
| goblin: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 21092 / 18138 | no clear effect |
| goblin: median h to Stage 2 | 2.2 [2.2 to 2.3] | 2.3 [2.2 to 2.3] | -0.0 [-0.1 to +0.1] | 20 | 19960 / 17067 | no clear effect |
| lamia: reached Stage 2 | too few lives | | | | 0 / 51282 | too few lives |
| lamia: reached Stage 3 | too few lives | | | | 0 / 51282 | too few lives |
| lamia: reached Stage 4 | too few lives | | | | 0 / 51282 | too few lives |
| lamia: median h to Stage 2 | too few lives | | | | 0 / 49488 | too few lives |
| ogre: reached Stage 2 | too few lives | | | | 0 / 15272 | too few lives |
| ogre: reached Stage 3 | too few lives | | | | 0 / 15272 | too few lives |
| ogre: reached Stage 4 | too few lives | | | | 0 / 15272 | too few lives |
| ogre: median h to Stage 2 | too few lives | | | | 0 / 15066 | too few lives |
| mycelium: reached Stage 2 | 77.4% [75.9% to 79.6%] | 78.0% [75.2% to 78.9%] | +0.007 [-0.025 to +0.029] | 20 | 22122 / 14102 | no clear effect |
| mycelium: reached Stage 3 | 73.7% [72.0% to 75.9%] | 74.6% [72.8% to 76.4%] | +0.012 [-0.014 to +0.024] | 20 | 22122 / 14102 | no clear effect |
| mycelium: reached Stage 4 | 17.8% [15.8% to 19.3%] | 17.8% [14.1% to 19.3%] | +0.007 [-0.042 to +0.024] | 20 | 22122 / 14102 | no clear effect |
| mycelium: median h to Stage 2 | 2.1 [2.1 to 2.2] | 2.1 [2.0 to 2.2] | -0.0 [-0.1 to +0.1] | 20 | 17131 / 10962 | no clear effect |
| human: progression vs race average | +4.8% [+2.5% to +6.4%] | +3.7% [+2.0% to +6.0%] | -0.005 [-0.039 to +0.013] | 20 | 28537 / 23742 | no clear effect |
| elf: progression vs race average | +0.8% [-0.2% to +1.9%] | +0.9% [-0.2% to +1.9%] | +0.000 [-0.020 to +0.018] | 20 | 28565 / 23163 | no clear effect |
| dwarf: progression vs race average | -2.8% [-4.6% to -2.0%] | -3.3% [-3.9% to -2.1%] | -0.001 [-0.016 to +0.016] | 20 | 28519 / 23657 | no clear effect |
| beastfolk: progression vs race average | +7.4% [+6.0% to +8.3%] | +6.9% [+5.4% to +8.2%] | -0.003 [-0.021 to +0.008] | 20 | 28435 / 23332 | no clear effect |
| wolf: progression vs race average | -2.7% [-3.7% to -1.9%] | -2.2% [-3.6% to -1.4%] | +0.005 [-0.011 to +0.016] | 20 | 22323 / 17379 | no clear effect |
| hawk: progression vs race average | -2.0% [-3.3% to -1.2%] | -2.4% [-3.5% to -0.8%] | -0.002 [-0.024 to +0.021] | 20 | 23719 / 14562 | no clear effect |
| serpent: progression vs race average | -14.4% [-15.2% to -13.3%] | -14.5% [-16.2% to -12.3%] | -0.003 [-0.016 to +0.018] | 20 | 23437 / 14563 | no clear effect |
| bear: progression vs race average | -2.9% [-3.8% to -1.9%] | -2.9% [-4.2% to -1.7%] | -0.001 [-0.024 to +0.015] | 20 | 23231 / 14417 | no clear effect |
| slime: progression vs race average | -3.6% [-4.5% to -1.1%] | -2.8% [-4.1% to -0.7%] | +0.002 [-0.009 to +0.028] | 20 | 21026 / 18269 | no clear effect |
| goblin: progression vs race average | -3.5% [-4.6% to -1.7%] | -3.0% [-4.1% to -0.8%] | +0.011 [-0.021 to +0.028] | 20 | 21092 / 18138 | no clear effect |
| lamia: progression vs race average | too few lives | | | | 0 / 51282 | too few lives |
| ogre: progression vs race average | too few lives | | | | 0 / 15272 | too few lives |
| mycelium: progression vs race average | +19.1% [+17.9% to +20.9%] | +18.6% [+16.8% to +22.6%] | -0.004 [-0.027 to +0.039] | 20 | 22122 / 14102 | no clear effect |
| life: median h, all lives | 18.0 [17.9 to 18.1] | 17.9 [17.8 to 17.9] | -0.2 [-0.3 to -0.0] | 20 | 271006 / 271878 | real decrease |
| life: median h, lives that died | 4.4 [4.2 to 4.8] | 4.9 [4.7 to 5.5] | +0.5 [-0.2 to +1.1] | 20 | 34992 / 30141 | no clear effect |
| life: share between 6 and 25 h | 80.5% [80.1% to 80.8%] | 82.9% [82.6% to 83.6%] | +0.025 [+0.020 to +0.035] | 20 | 271006 / 271878 | real increase |
| life: share that died | 12.9% [12.5% to 13.3%] | 11.1% [10.7% to 11.4%] | -0.019 [-0.024 to -0.011] | 20 | 271006 / 271878 | real decrease |
| life: share that passed at a shrine | 79.7% [79.3% to 80.1%] | 81.6% [81.2% to 81.9%] | +0.019 [+0.012 to +0.024] | 20 | 271006 / 271878 | real increase |
| deaths: share of lives, combat | 8.7% [8.2% to 9.1%] | 6.6% [6.2% to 6.9%] | -0.022 [-0.025 to -0.016] | 20 | 271006 / 271878 | real decrease |
| deaths: share of lives, hazard | 4.2% [4.0% to 4.4%] | 4.5% [4.2% to 4.7%] | +0.003 [-0.001 to +0.005] | 20 | 271006 / 271878 | no clear effect |
| where lives end: share in Stages 3 to 5 | 32.1% [31.7% to 32.9%] | 24.8% [24.2% to 25.3%] | -0.072 [-0.083 to -0.066] | 20 | 271006 / 271878 | real decrease |
| skills per life (median) | 8.0 [8.0 to 8.0] | 8.0 [8.0 to 8.0] | +0.0 [+0.0 to +0.0] | 20 | 271006 / 271878 | no clear effect |
| imprints per life (median) | 3.0 [3.0 to 3.0] | 3.0 [3.0 to 3.0] | +0.0 [+0.0 to +0.0] | 20 | 271006 / 271878 | no clear effect |
| lives per seed | 13557.0 [13481.2 to 13600.0] | 13600.0 [13512.2 to 13664.5] | +62.0 [-65.9 to +124.2] | 20 | 271006 / 271878 | no clear effect |

Differences in shares are in fractions (0.05 = 5 percentage points); differences in hours are in hours.
