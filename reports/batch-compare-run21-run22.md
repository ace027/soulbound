# Paired comparison: run 21 to run 22

The same 20 seeds (1 to 20) were run on both code versions. For each metric the difference (run 22 minus run 21) is taken seed by seed, and shown as the median across seeds with its 90% range (5th to 95th percentile). An effect is called real only when that range does not cross zero; otherwise the verdict is "no clear effect". A seed where the metric is undefined in either version (for example no Explorer reached Stage 2) is left out of that metric's pairs, and the number of pairs is shown. A row computed from fewer than 100 lives across a batch, in either version, is marked "too few lives" and not read; the lives behind each statistic are shown.

| Metric | run 21 median [90% range] | run 22 median [90% range] | Difference, run 22 minus run 21 [90% range] | Pairs | Lives behind it (run 21 / run 22) | Verdict |
|---|---|---|---|---|---|---|
| share_stage2_by5h | 77.3% [76.6% to 77.5%] | 78.7% [78.1% to 79.1%] | +0.015 [+0.011 to +0.020] | 20 | 281138 / 283309 | real increase |
| share_stage2_by10h | 85.7% [85.4% to 86.1%] | 86.2% [85.6% to 86.5%] | +0.003 [-0.002 to +0.008] | 20 | 281138 / 283309 | no clear effect |
| share_stage2_by20h | 87.6% [87.2% to 88.0%] | 87.7% [87.2% to 88.1%] | +0.001 [-0.002 to +0.005] | 20 | 281138 / 283309 | no clear effect |
| share_stage2_by40h | 87.6% [87.2% to 88.0%] | 87.7% [87.2% to 88.1%] | +0.001 [-0.002 to +0.005] | 20 | 281138 / 283309 | no clear effect |
| share_stage3_by5h | 29.6% [29.2% to 30.3%] | 29.6% [29.3% to 30.1%] | -0.001 [-0.005 to +0.004] | 20 | 281138 / 283309 | no clear effect |
| share_stage3_by10h | 44.2% [43.6% to 44.8%] | 43.9% [43.5% to 44.8%] | -0.001 [-0.006 to +0.002] | 20 | 281138 / 283309 | no clear effect |
| share_stage3_by20h | 48.9% [48.4% to 49.5%] | 48.7% [48.2% to 49.2%] | -0.002 [-0.007 to +0.002] | 20 | 281138 / 283309 | no clear effect |
| share_stage3_by40h | 49.0% [48.5% to 49.5%] | 48.8% [48.3% to 49.3%] | -0.002 [-0.007 to +0.002] | 20 | 281138 / 283309 | no clear effect |
| share_stage4_by5h | 0.8% [0.6% to 0.9%] | 0.8% [0.7% to 0.8%] | -0.000 [-0.001 to +0.001] | 20 | 281138 / 283309 | no clear effect |
| share_stage4_by10h | 4.5% [4.1% to 4.7%] | 4.5% [4.2% to 4.7%] | +0.000 [-0.002 to +0.002] | 20 | 281138 / 283309 | no clear effect |
| share_stage4_by20h | 8.4% [7.9% to 8.7%] | 8.4% [8.1% to 8.8%] | +0.001 [-0.003 to +0.004] | 20 | 281138 / 283309 | no clear effect |
| share_stage4_by40h | 8.9% [8.6% to 9.2%] | 8.9% [8.7% to 9.2%] | +0.001 [-0.003 to +0.004] | 20 | 281138 / 283309 | no clear effect |
| share_stage5_by5h | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [-0.000 to +0.000] | 20 | 281138 / 283309 | no clear effect |
| share_stage5_by10h | 0.6% [0.4% to 0.6%] | 0.6% [0.5% to 0.7%] | -0.000 [-0.000 to +0.001] | 20 | 281138 / 283309 | no clear effect |
| share_stage5_by20h | 1.2% [1.1% to 1.4%] | 1.3% [1.2% to 1.5%] | +0.000 [-0.001 to +0.002] | 20 | 281138 / 283309 | no clear effect |
| share_stage5_by40h | 1.4% [1.3% to 1.6%] | 1.4% [1.3% to 1.6%] | +0.000 [-0.001 to +0.001] | 20 | 281138 / 283309 | no clear effect |
| fighter: reached Stage 2 | 79.9% [79.3% to 80.8%] | 79.9% [79.1% to 80.5%] | -0.000 [-0.007 to +0.006] | 20 | 151049 / 151986 | no clear effect |
| fighter: median h to Stage 2 | 2.3 [2.2 to 2.3] | 2.2 [2.1 to 2.2] | -0.1 [-0.1 to -0.1] | 20 | 120732 / 121392 | real decrease |
| fighter: Stage 2 by 5 h | 74.3% [73.6% to 75.2%] | 74.6% [73.8% to 75.2%] | +0.004 [-0.005 to +0.008] | 20 | 151049 / 151986 | no clear effect |
| fighter: Stage 2 by 10 h | 78.4% [77.9% to 79.4%] | 78.5% [77.6% to 79.2%] | -0.000 [-0.008 to +0.006] | 20 | 151049 / 151986 | no clear effect |
| fighter: Stage 2 by 20 h | 79.9% [79.3% to 80.8%] | 79.9% [79.1% to 80.5%] | -0.000 [-0.007 to +0.006] | 20 | 151049 / 151986 | no clear effect |
| fighter: Stage 2 by 40 h | 79.9% [79.3% to 80.8%] | 79.9% [79.1% to 80.5%] | -0.000 [-0.007 to +0.006] | 20 | 151049 / 151986 | no clear effect |
| fighter: share of lives that died | 33.9% [33.1% to 34.8%] | 34.2% [33.7% to 34.8%] | +0.004 [-0.005 to +0.012] | 20 | 151049 / 151986 | no clear effect |
| fighter: median life h | 15.9 [15.7 to 16.0] | 15.7 [15.6 to 15.8] | -0.1 [-0.3 to +0.0] | 20 | 151049 / 151986 | no clear effect |
| fighter: median life h (died) | 3.7 [3.6 to 3.8] | 3.8 [3.6 to 3.9] | +0.0 [-0.1 to +0.1] | 20 | 51178 / 52022 | no clear effect |
| explorer: reached Stage 2 | 96.4% [96.0% to 96.8%] | 96.9% [96.6% to 97.6%] | +0.005 [-0.001 to +0.011] | 20 | 58301 / 59245 | no clear effect |
| explorer: median h to Stage 2 | 2.3 [2.3 to 2.4] | 2.1 [2.1 to 2.2] | -0.2 [-0.2 to -0.1] | 20 | 56208 / 57425 | real decrease |
| explorer: Stage 2 median vs Fighter | 1.02× [1.00× to 1.05×] | 0.97× [0.94× to 1.02×] | -0.052 [-0.080 to -0.015] | 20 | 56208 / 57425 | real decrease |
| explorer: Stage 2 by 5 h | 83.8% [83.0% to 84.8%] | 88.7% [87.4% to 89.9%] | +0.048 [+0.039 to +0.059] | 20 | 58301 / 59245 | real increase |
| explorer: Stage 2 by 10 h | 94.3% [93.7% to 95.0%] | 95.4% [95.0% to 96.0%] | +0.011 [+0.006 to +0.016] | 20 | 58301 / 59245 | real increase |
| explorer: Stage 2 by 20 h | 96.4% [96.0% to 96.8%] | 96.9% [96.6% to 97.6%] | +0.005 [-0.001 to +0.011] | 20 | 58301 / 59245 | no clear effect |
| explorer: Stage 2 by 40 h | 96.4% [96.0% to 96.8%] | 96.9% [96.6% to 97.6%] | +0.005 [-0.001 to +0.011] | 20 | 58301 / 59245 | no clear effect |
| explorer: share of lives that died | 7.1% [6.1% to 7.7%] | 7.0% [6.4% to 7.9%] | +0.002 [-0.009 to +0.006] | 20 | 58301 / 59245 | no clear effect |
| explorer: median life h | 18.8 [18.8 to 19.0] | 18.5 [18.3 to 18.8] | -0.3 [-0.6 to -0.2] | 20 | 58301 / 59245 | real decrease |
| explorer: median life h (died) | 7.2 [6.3 to 8.3] | 6.9 [6.5 to 7.8] | -0.1 [-1.2 to +0.8] | 20 | 4109 / 4211 | no clear effect |
| crafter: reached Stage 2 | 97.1% [96.7% to 97.6%] | 97.0% [96.7% to 97.8%] | +0.000 [-0.004 to +0.003] | 20 | 34065 / 34086 | no clear effect |
| crafter: median h to Stage 2 | 3.1 [3.0 to 3.2] | 3.0 [3.0 to 3.1] | -0.1 [-0.1 to +0.0] | 20 | 33082 / 33105 | no clear effect |
| crafter: Stage 2 median vs Fighter | 1.37× [1.34× to 1.41×] | 1.38× [1.35× to 1.43×] | +0.020 [-0.011 to +0.047] | 20 | 33082 / 33105 | no clear effect |
| crafter: Stage 2 by 5 h | 81.1% [80.0% to 82.4%] | 81.7% [80.4% to 83.0%] | +0.004 [-0.009 to +0.015] | 20 | 34065 / 34086 | no clear effect |
| crafter: Stage 2 by 10 h | 95.4% [94.6% to 96.2%] | 95.4% [94.3% to 96.3%] | -0.000 [-0.004 to +0.004] | 20 | 34065 / 34086 | no clear effect |
| crafter: Stage 2 by 20 h | 97.1% [96.7% to 97.6%] | 97.0% [96.7% to 97.8%] | +0.000 [-0.004 to +0.003] | 20 | 34065 / 34086 | no clear effect |
| crafter: Stage 2 by 40 h | 97.1% [96.7% to 97.6%] | 97.0% [96.7% to 97.8%] | +0.000 [-0.004 to +0.003] | 20 | 34065 / 34086 | no clear effect |
| crafter: share of lives that died | 2.2% [1.5% to 3.2%] | 2.2% [1.5% to 3.3%] | +0.001 [-0.002 to +0.003] | 20 | 34065 / 34086 | no clear effect |
| crafter: median life h | 20.8 [20.6 to 21.0] | 20.8 [20.6 to 21.0] | -0.0 [-0.2 to +0.1] | 20 | 34065 / 34086 | no clear effect |
| crafter: median life h (died) | 10.7 [7.8 to 13.8] | 10.2 [7.4 to 13.0] | +0.0 [-2.4 to +1.1] | 20 | 760 / 776 | no clear effect |
| peaceful: reached Stage 2 | 96.8% [96.3% to 97.4%] | 96.8% [96.2% to 97.2%] | +0.000 [-0.006 to +0.003] | 20 | 19636 / 19690 | no clear effect |
| peaceful: median h to Stage 2 | 3.2 [3.0 to 3.3] | 3.1 [3.0 to 3.3] | -0.0 [-0.1 to +0.0] | 20 | 19013 / 19047 | no clear effect |
| peaceful: Stage 2 median vs Fighter | 1.40× [1.35× to 1.45×] | 1.44× [1.37× to 1.48×] | +0.028 [-0.005 to +0.058] | 20 | 19013 / 19047 | no clear effect |
| peaceful: Stage 2 by 5 h | 76.9% [75.6% to 79.2%] | 77.5% [75.4% to 79.4%] | +0.003 [-0.005 to +0.010] | 20 | 19636 / 19690 | no clear effect |
| peaceful: Stage 2 by 10 h | 93.9% [93.4% to 95.2%] | 94.0% [92.9% to 95.1%] | -0.000 [-0.006 to +0.006] | 20 | 19636 / 19690 | no clear effect |
| peaceful: Stage 2 by 20 h | 96.8% [96.3% to 97.4%] | 96.8% [96.2% to 97.2%] | +0.000 [-0.006 to +0.003] | 20 | 19636 / 19690 | no clear effect |
| peaceful: Stage 2 by 40 h | 96.8% [96.3% to 97.4%] | 96.8% [96.2% to 97.2%] | +0.000 [-0.006 to +0.003] | 20 | 19636 / 19690 | no clear effect |
| peaceful: share of lives that died | 0.7% [0.4% to 1.0%] | 0.7% [0.5% to 1.4%] | +0.001 [-0.001 to +0.003] | 20 | 19636 / 19690 | no clear effect |
| peaceful: median life h | 20.4 [20.0 to 20.7] | 20.3 [20.0 to 20.6] | -0.1 [-0.2 to +0.2] | 20 | 19636 / 19690 | no clear effect |
| peaceful: median life h (died) | 13.2 [9.1 to 19.8] | 13.3 [8.4 to 19.8] | +0.0 [-3.1 to +1.7] | 20 | 136 / 164 | no clear effect |
| casual: reached Stage 2 | 94.8% [93.8% to 95.4%] | 95.1% [94.4% to 96.0%] | +0.003 [-0.004 to +0.013] | 20 | 18087 / 18302 | no clear effect |
| casual: median h to Stage 2 | 3.2 [3.1 to 3.3] | 3.0 [3.0 to 3.1] | -0.2 [-0.2 to -0.1] | 20 | 17119 / 17408 | real decrease |
| casual: Stage 2 median vs Fighter | 1.42× [1.37× to 1.46×] | 1.39× [1.34× to 1.43×] | -0.031 [-0.065 to +0.027] | 20 | 17119 / 17408 | no clear effect |
| casual: Stage 2 by 5 h | 71.6% [69.8% to 73.5%] | 75.7% [74.1% to 76.9%] | +0.038 [+0.026 to +0.057] | 20 | 18087 / 18302 | real increase |
| casual: Stage 2 by 10 h | 91.7% [90.2% to 92.5%] | 93.0% [91.5% to 93.9%] | +0.012 [+0.003 to +0.024] | 20 | 18087 / 18302 | real increase |
| casual: Stage 2 by 20 h | 94.8% [93.8% to 95.4%] | 95.1% [94.4% to 96.0%] | +0.003 [-0.004 to +0.013] | 20 | 18087 / 18302 | no clear effect |
| casual: Stage 2 by 40 h | 94.8% [93.8% to 95.4%] | 95.1% [94.4% to 96.0%] | +0.003 [-0.004 to +0.013] | 20 | 18087 / 18302 | no clear effect |
| casual: share of lives that died | 1.0% [0.7% to 1.5%] | 1.0% [0.4% to 1.6%] | +0.000 [-0.005 to +0.003] | 20 | 18087 / 18302 | no clear effect |
| casual: median life h | 19.6 [19.3 to 19.9] | 19.3 [19.1 to 19.7] | -0.3 [-0.5 to -0.1] | 20 | 18087 / 18302 | real decrease |
| casual: median life h (died) | 11.1 [7.7 to 15.5] | 11.3 [8.1 to 14.4] | -0.0 [-1.9 to +2.2] | 20 | 180 / 185 | no clear effect |
| human: reached Stage 2 | 95.8% [94.7% to 96.2%] | 95.6% [94.8% to 96.3%] | -0.001 [-0.008 to +0.004] | 20 | 32932 / 33245 | no clear effect |
| human: reached Stage 3 | 52.4% [50.6% to 53.8%] | 52.3% [50.2% to 53.5%] | +0.001 [-0.016 to +0.008] | 20 | 32932 / 33245 | no clear effect |
| human: reached Stage 4 | 26.8% [26.0% to 28.4%] | 27.0% [26.0% to 28.1%] | +0.000 [-0.009 to +0.014] | 20 | 32932 / 33245 | no clear effect |
| human: median h to Stage 2 | 2.4 [2.4 to 2.5] | 2.4 [2.4 to 2.4] | -0.0 [-0.1 to +0.0] | 20 | 31530 / 31785 | no clear effect |
| elf: reached Stage 2 | 90.7% [89.9% to 91.3%] | 90.6% [89.8% to 91.2%] | -0.003 [-0.008 to +0.008] | 20 | 33366 / 33377 | no clear effect |
| elf: reached Stage 3 | 53.6% [51.8% to 54.5%] | 52.9% [51.7% to 55.1%] | -0.001 [-0.018 to +0.012] | 20 | 33366 / 33377 | no clear effect |
| elf: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 33366 / 33377 | no clear effect |
| elf: median h to Stage 2 | 2.6 [2.6 to 2.6] | 2.6 [2.6 to 2.6] | -0.0 [-0.0 to +0.0] | 20 | 30261 / 30215 | no clear effect |
| dwarf: reached Stage 2 | 95.4% [94.7% to 95.9%] | 96.7% [95.9% to 97.2%] | +0.013 [+0.002 to +0.023] | 20 | 33282 / 33692 | real increase |
| dwarf: reached Stage 3 | 5.5% [4.9% to 6.1%] | 4.6% [3.7% to 5.3%] | -0.010 [-0.020 to -0.000] | 20 | 33282 / 33692 | real decrease |
| dwarf: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 33282 / 33692 | no clear effect |
| dwarf: median h to Stage 2 | 4.2 [4.2 to 4.3] | 3.6 [3.5 to 3.6] | -0.7 [-0.7 to -0.6] | 20 | 31734 / 32564 | real decrease |
| beastfolk: reached Stage 2 | 98.2% [97.6% to 98.8%] | 98.2% [97.8% to 98.7%] | -0.000 [-0.005 to +0.005] | 20 | 33247 / 33364 | no clear effect |
| beastfolk: reached Stage 3 | 64.7% [63.0% to 66.5%] | 64.9% [62.8% to 66.3%] | +0.003 [-0.016 to +0.012] | 20 | 33247 / 33364 | no clear effect |
| beastfolk: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 33247 / 33364 | no clear effect |
| beastfolk: median h to Stage 2 | 2.5 [2.5 to 2.7] | 2.5 [2.5 to 2.7] | -0.0 [-0.1 to +0.1] | 20 | 32646 / 32757 | no clear effect |
| slime: reached Stage 2 | 84.9% [83.4% to 86.3%] | 84.9% [84.0% to 86.2%] | +0.003 [-0.013 to +0.012] | 20 | 25267 / 25568 | no clear effect |
| slime: reached Stage 3 | 32.8% [31.4% to 33.6%] | 32.9% [31.3% to 34.7%] | +0.001 [-0.011 to +0.013] | 20 | 25267 / 25568 | no clear effect |
| slime: reached Stage 4 | 0.0% [0.0% to 0.1%] | 0.0% [0.0% to 0.0%] | +0.000 [-0.001 to +0.000] | 20 | 25267 / 25568 | no clear effect |
| slime: median h to Stage 2 | 2.0 [1.9 to 2.0] | 2.0 [1.9 to 2.0] | +0.0 [-0.0 to +0.0] | 20 | 21432 / 21719 | no clear effect |
| goblin: reached Stage 2 | 93.9% [93.1% to 94.9%] | 94.4% [93.4% to 95.1%] | +0.003 [-0.003 to +0.010] | 20 | 25317 / 25557 | no clear effect |
| goblin: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 25317 / 25557 | no clear effect |
| goblin: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 25317 / 25557 | no clear effect |
| goblin: median h to Stage 2 | 2.2 [2.2 to 2.3] | 2.2 [2.2 to 2.3] | +0.0 [-0.1 to +0.1] | 20 | 23798 / 24113 | no clear effect |
| mycelium: reached Stage 2 | 76.4% [75.7% to 77.2%] | 76.5% [75.5% to 77.3%] | -0.003 [-0.011 to +0.007] | 20 | 97727 / 98506 | no clear effect |
| mycelium: reached Stage 3 | 72.8% [72.0% to 73.6%] | 72.7% [71.9% to 73.8%] | -0.001 [-0.008 to +0.010] | 20 | 97727 / 98506 | no clear effect |
| mycelium: reached Stage 4 | 16.5% [15.8% to 17.2%] | 16.6% [15.9% to 17.3%] | +0.001 [-0.005 to +0.006] | 20 | 97727 / 98506 | no clear effect |
| mycelium: median h to Stage 2 | 2.1 [2.1 to 2.1] | 2.1 [2.1 to 2.1] | -0.0 [-0.0 to +0.0] | 20 | 74753 / 75224 | no clear effect |
| human: progression vs race average | +3.0% [+1.7% to +5.1%] | +1.3% [+0.5% to +2.7%] | -0.016 [-0.028 to -0.000] | 20 | 32932 / 33245 | real decrease |
| elf: progression vs race average | -0.7% [-1.7% to +0.5%] | -2.2% [-3.1% to -1.2%] | -0.016 [-0.022 to -0.009] | 20 | 33366 / 33377 | real decrease |
| dwarf: progression vs race average | -15.3% [-16.3% to -14.6%] | -5.8% [-6.7% to -4.9%] | +0.095 [+0.091 to +0.105] | 20 | 33282 / 33692 | real increase |
| beastfolk: progression vs race average | +5.6% [+4.9% to +6.9%] | +4.0% [+3.0% to +5.3%] | -0.017 [-0.023 to -0.007] | 20 | 33247 / 33364 | real decrease |
| slime: progression vs race average | -4.4% [-6.3% to -3.5%] | -6.3% [-7.8% to -3.9%] | -0.019 [-0.032 to -0.000] | 20 | 25267 / 25568 | real decrease |
| goblin: progression vs race average | -5.0% [-6.3% to -4.1%] | -6.4% [-7.7% to -5.8%] | -0.015 [-0.021 to -0.006] | 20 | 25317 / 25557 | real decrease |
| mycelium: progression vs race average | +16.9% [+15.9% to +17.8%] | +15.1% [+14.4% to +16.0%] | -0.017 [-0.025 to -0.009] | 20 | 97727 / 98506 | real decrease |
| life: median h, all lives | 17.8 [17.7 to 17.9] | 17.6 [17.5 to 17.7] | -0.2 [-0.2 to -0.1] | 20 | 281138 / 283309 | real decrease |
| life: median h, lives that died | 4.0 [3.8 to 4.2] | 4.0 [3.9 to 4.2] | -0.0 [-0.1 to +0.1] | 20 | 56363 / 57358 | no clear effect |
| life: share between 6 and 25 h | 75.1% [74.6% to 75.5%] | 75.3% [75.0% to 75.8%] | +0.002 [-0.001 to +0.006] | 20 | 281138 / 283309 | no clear effect |
| life: share that died | 20.1% [19.5% to 20.6%] | 20.2% [19.9% to 20.8%] | +0.003 [-0.004 to +0.007] | 20 | 281138 / 283309 | no clear effect |
| life: share that passed at a shrine | 72.8% [72.3% to 73.3%] | 72.7% [72.2% to 73.0%] | -0.002 [-0.006 to +0.004] | 20 | 281138 / 283309 | no clear effect |
| deaths: share of lives, combat | 15.6% [15.1% to 16.0%] | 15.5% [15.0% to 15.9%] | +0.000 [-0.004 to +0.003] | 20 | 281138 / 283309 | no clear effect |
| deaths: share of lives, hazard | 4.5% [4.1% to 4.7%] | 4.7% [4.5% to 4.9%] | +0.002 [+0.000 to +0.006] | 20 | 281138 / 283309 | real increase |
| where lives end: share in Stages 3 to 5 | 49.0% [48.5% to 49.5%] | 48.8% [48.3% to 49.3%] | -0.002 [-0.007 to +0.002] | 20 | 281138 / 283309 | no clear effect |
| skills per life (median) | 8.0 [8.0 to 8.0] | 8.0 [8.0 to 8.0] | +0.0 [+0.0 to +0.0] | 20 | 281138 / 283309 | no clear effect |
| imprints per life (median) | 3.0 [3.0 to 3.0] | 3.0 [3.0 to 3.0] | +0.0 [+0.0 to +0.0] | 20 | 281138 / 283309 | no clear effect |
| lives per seed | 14057.5 [13952.6 to 14159.7] | 14165.5 [14087.8 to 14235.5] | +109.5 [+19.2 to +178.9] | 20 | 281138 / 283309 | real increase |

Differences in shares are in fractions (0.05 = 5 percentage points); differences in hours are in hours.
