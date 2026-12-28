# Paired comparison: run 20 to run 21

The same 20 seeds (1 to 20) were run on both code versions. For each metric the difference (run 21 minus run 20) is taken seed by seed, and shown as the median across seeds with its 90% range (5th to 95th percentile). An effect is called real only when that range does not cross zero; otherwise the verdict is "no clear effect". A seed where the metric is undefined in either version (for example no Explorer reached Stage 2) is left out of that metric's pairs, and the number of pairs is shown. A row computed from fewer than 100 lives across a batch, in either version, is marked "too few lives" and not read; the lives behind each statistic are shown.

| Metric | run 20 median [90% range] | run 21 median [90% range] | Difference, run 21 minus run 20 [90% range] | Pairs | Lives behind it (run 20 / run 21) | Verdict |
|---|---|---|---|---|---|---|
| share_stage2_by5h | 76.4% [76.1% to 77.3%] | 77.3% [76.6% to 77.5%] | +0.007 [-0.002 to +0.012] | 20 | 280669 / 281138 | no clear effect |
| share_stage2_by10h | 85.5% [85.3% to 85.9%] | 85.7% [85.4% to 86.1%] | +0.003 [-0.005 to +0.008] | 20 | 280669 / 281138 | no clear effect |
| share_stage2_by20h | 87.4% [87.0% to 87.7%] | 87.6% [87.2% to 88.0%] | +0.003 [-0.004 to +0.007] | 20 | 280669 / 281138 | no clear effect |
| share_stage2_by40h | 87.4% [87.0% to 87.7%] | 87.6% [87.2% to 88.0%] | +0.003 [-0.004 to +0.007] | 20 | 280669 / 281138 | no clear effect |
| share_stage3_by5h | 29.1% [28.3% to 29.6%] | 29.6% [29.2% to 30.3%] | +0.006 [-0.001 to +0.014] | 20 | 280669 / 281138 | no clear effect |
| share_stage3_by10h | 43.9% [43.2% to 44.5%] | 44.2% [43.6% to 44.8%] | +0.003 [-0.002 to +0.013] | 20 | 280669 / 281138 | no clear effect |
| share_stage3_by20h | 48.7% [47.9% to 49.2%] | 48.9% [48.4% to 49.5%] | +0.003 [-0.005 to +0.010] | 20 | 280669 / 281138 | no clear effect |
| share_stage3_by40h | 48.8% [48.0% to 49.3%] | 49.0% [48.5% to 49.5%] | +0.003 [-0.004 to +0.011] | 20 | 280669 / 281138 | no clear effect |
| share_stage4_by5h | 0.7% [0.6% to 0.8%] | 0.8% [0.6% to 0.9%] | +0.001 [-0.001 to +0.002] | 20 | 280669 / 281138 | no clear effect |
| share_stage4_by10h | 4.4% [4.0% to 4.7%] | 4.5% [4.1% to 4.7%] | +0.000 [-0.003 to +0.005] | 20 | 280669 / 281138 | no clear effect |
| share_stage4_by20h | 8.4% [7.9% to 8.8%] | 8.4% [7.9% to 8.7%] | +0.000 [-0.005 to +0.005] | 20 | 280669 / 281138 | no clear effect |
| share_stage4_by40h | 9.0% [8.4% to 9.3%] | 8.9% [8.6% to 9.2%] | +0.000 [-0.004 to +0.004] | 20 | 280669 / 281138 | no clear effect |
| share_stage5_by5h | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 280669 / 281138 | no clear effect |
| share_stage5_by10h | 0.6% [0.5% to 0.6%] | 0.6% [0.4% to 0.6%] | +0.000 [-0.001 to +0.002] | 20 | 280669 / 281138 | no clear effect |
| share_stage5_by20h | 1.3% [1.1% to 1.4%] | 1.2% [1.1% to 1.4%] | -0.000 [-0.001 to +0.002] | 20 | 280669 / 281138 | no clear effect |
| share_stage5_by40h | 1.4% [1.3% to 1.6%] | 1.4% [1.3% to 1.6%] | -0.000 [-0.002 to +0.002] | 20 | 280669 / 281138 | no clear effect |
| fighter: reached Stage 2 | 79.6% [78.9% to 80.1%] | 79.9% [79.3% to 80.8%] | +0.004 [-0.008 to +0.012] | 20 | 150761 / 151049 | no clear effect |
| fighter: median h to Stage 2 | 2.3 [2.3 to 2.4] | 2.3 [2.2 to 2.3] | -0.1 [-0.1 to -0.0] | 20 | 119920 / 120732 | real decrease |
| fighter: Stage 2 by 5 h | 73.3% [72.6% to 74.2%] | 74.3% [73.6% to 75.2%] | +0.009 [-0.002 to +0.021] | 20 | 150761 / 151049 | no clear effect |
| fighter: Stage 2 by 10 h | 78.2% [77.6% to 78.9%] | 78.4% [77.9% to 79.4%] | +0.004 [-0.008 to +0.015] | 20 | 150761 / 151049 | no clear effect |
| fighter: Stage 2 by 20 h | 79.6% [78.9% to 80.1%] | 79.9% [79.3% to 80.8%] | +0.004 [-0.008 to +0.012] | 20 | 150761 / 151049 | no clear effect |
| fighter: Stage 2 by 40 h | 79.6% [78.9% to 80.1%] | 79.9% [79.3% to 80.8%] | +0.004 [-0.008 to +0.012] | 20 | 150761 / 151049 | no clear effect |
| fighter: share of lives that died | 34.2% [33.2% to 35.4%] | 33.9% [33.1% to 34.8%] | -0.004 [-0.019 to +0.010] | 20 | 150761 / 151049 | no clear effect |
| fighter: median life h | 15.9 [15.7 to 16.0] | 15.9 [15.7 to 16.0] | -0.1 [-0.2 to +0.2] | 20 | 150761 / 151049 | no clear effect |
| fighter: median life h (died) | 3.8 [3.7 to 4.0] | 3.7 [3.6 to 3.8] | -0.1 [-0.3 to +0.1] | 20 | 51674 / 51178 | no clear effect |
| explorer: reached Stage 2 | 96.4% [96.0% to 96.9%] | 96.4% [96.0% to 96.8%] | +0.001 [-0.007 to +0.005] | 20 | 58205 / 58301 | no clear effect |
| explorer: median h to Stage 2 | 2.4 [2.3 to 2.4] | 2.3 [2.3 to 2.4] | -0.0 [-0.1 to -0.0] | 20 | 56107 / 56208 | real decrease |
| explorer: Stage 2 median vs Fighter | 1.01× [0.99× to 1.03×] | 1.02× [1.00× to 1.05×] | +0.017 [-0.021 to +0.034] | 20 | 56107 / 56208 | no clear effect |
| explorer: Stage 2 by 5 h | 83.6% [82.5% to 84.3%] | 83.8% [83.0% to 84.8%] | +0.004 [-0.006 to +0.020] | 20 | 58205 / 58301 | no clear effect |
| explorer: Stage 2 by 10 h | 94.4% [93.4% to 95.0%] | 94.3% [93.7% to 95.0%] | -0.002 [-0.008 to +0.012] | 20 | 58205 / 58301 | no clear effect |
| explorer: Stage 2 by 20 h | 96.4% [96.0% to 96.9%] | 96.4% [96.0% to 96.8%] | +0.001 [-0.007 to +0.006] | 20 | 58205 / 58301 | no clear effect |
| explorer: Stage 2 by 40 h | 96.4% [96.0% to 96.9%] | 96.4% [96.0% to 96.8%] | +0.001 [-0.007 to +0.005] | 20 | 58205 / 58301 | no clear effect |
| explorer: share of lives that died | 7.0% [6.2% to 7.5%] | 7.1% [6.1% to 7.7%] | -0.001 [-0.012 to +0.009] | 20 | 58205 / 58301 | no clear effect |
| explorer: median life h | 18.9 [18.7 to 19.0] | 18.8 [18.8 to 19.0] | -0.0 [-0.3 to +0.2] | 20 | 58205 / 58301 | no clear effect |
| explorer: median life h (died) | 7.0 [6.5 to 7.6] | 7.2 [6.3 to 8.3] | +0.2 [-1.1 to +1.2] | 20 | 4072 / 4109 | no clear effect |
| crafter: reached Stage 2 | 97.1% [96.6% to 97.6%] | 97.1% [96.7% to 97.6%] | -0.000 [-0.004 to +0.008] | 20 | 34020 / 34065 | no clear effect |
| crafter: median h to Stage 2 | 3.1 [3.0 to 3.2] | 3.1 [3.0 to 3.2] | -0.0 [-0.1 to +0.0] | 20 | 33020 / 33082 | no clear effect |
| crafter: Stage 2 median vs Fighter | 1.34× [1.29× to 1.37×] | 1.37× [1.34× to 1.41×] | +0.035 [-0.035 to +0.073] | 20 | 33020 / 33082 | no clear effect |
| crafter: Stage 2 by 5 h | 81.1% [79.4% to 82.7%] | 81.1% [80.0% to 82.4%] | +0.001 [-0.023 to +0.022] | 20 | 34020 / 34065 | no clear effect |
| crafter: Stage 2 by 10 h | 95.4% [94.5% to 96.3%] | 95.4% [94.6% to 96.2%] | +0.000 [-0.016 to +0.010] | 20 | 34020 / 34065 | no clear effect |
| crafter: Stage 2 by 20 h | 97.1% [96.6% to 97.6%] | 97.1% [96.7% to 97.6%] | -0.000 [-0.004 to +0.008] | 20 | 34020 / 34065 | no clear effect |
| crafter: Stage 2 by 40 h | 97.1% [96.6% to 97.6%] | 97.1% [96.7% to 97.6%] | -0.000 [-0.004 to +0.008] | 20 | 34020 / 34065 | no clear effect |
| crafter: share of lives that died | 2.2% [1.7% to 2.5%] | 2.2% [1.5% to 3.2%] | +0.001 [-0.007 to +0.009] | 20 | 34020 / 34065 | no clear effect |
| crafter: median life h | 20.9 [20.7 to 21.1] | 20.8 [20.6 to 21.0] | -0.1 [-0.3 to +0.1] | 20 | 34020 / 34065 | no clear effect |
| crafter: median life h (died) | 10.3 [8.2 to 12.8] | 10.7 [7.8 to 13.8] | +0.0 [-3.3 to +4.2] | 20 | 718 / 760 | no clear effect |
| peaceful: reached Stage 2 | 96.8% [96.3% to 97.4%] | 96.8% [96.3% to 97.4%] | +0.000 [+0.000 to +0.000] | 20 | 19636 / 19636 | no clear effect |
| peaceful: median h to Stage 2 | 3.2 [3.0 to 3.3] | 3.2 [3.0 to 3.3] | +0.0 [+0.0 to +0.0] | 20 | 19013 / 19013 | no clear effect |
| peaceful: Stage 2 median vs Fighter | 1.36× [1.30× to 1.41×] | 1.40× [1.35× to 1.45×] | +0.044 [+0.015 to +0.071] | 20 | 19013 / 19013 | real increase |
| peaceful: Stage 2 by 5 h | 76.9% [75.6% to 79.2%] | 76.9% [75.6% to 79.2%] | +0.000 [+0.000 to +0.000] | 20 | 19636 / 19636 | no clear effect |
| peaceful: Stage 2 by 10 h | 93.9% [93.4% to 95.2%] | 93.9% [93.4% to 95.2%] | +0.000 [+0.000 to +0.000] | 20 | 19636 / 19636 | no clear effect |
| peaceful: Stage 2 by 20 h | 96.8% [96.3% to 97.4%] | 96.8% [96.3% to 97.4%] | +0.000 [+0.000 to +0.000] | 20 | 19636 / 19636 | no clear effect |
| peaceful: Stage 2 by 40 h | 96.8% [96.3% to 97.4%] | 96.8% [96.3% to 97.4%] | +0.000 [+0.000 to +0.000] | 20 | 19636 / 19636 | no clear effect |
| peaceful: share of lives that died | 0.7% [0.4% to 1.0%] | 0.7% [0.4% to 1.0%] | +0.000 [+0.000 to +0.000] | 20 | 19636 / 19636 | no clear effect |
| peaceful: median life h | 20.4 [20.0 to 20.7] | 20.4 [20.0 to 20.7] | +0.0 [+0.0 to +0.0] | 20 | 19636 / 19636 | no clear effect |
| peaceful: median life h (died) | 13.2 [9.1 to 19.8] | 13.2 [9.1 to 19.8] | +0.0 [+0.0 to +0.0] | 20 | 136 / 136 | no clear effect |
| casual: reached Stage 2 | 94.7% [93.9% to 95.8%] | 94.8% [93.8% to 95.4%] | +0.002 [-0.010 to +0.009] | 20 | 18047 / 18087 | no clear effect |
| casual: median h to Stage 2 | 3.3 [3.2 to 3.4] | 3.2 [3.1 to 3.3] | -0.0 [-0.2 to +0.1] | 20 | 17086 / 17119 | no clear effect |
| casual: Stage 2 median vs Fighter | 1.39× [1.35× to 1.43×] | 1.42× [1.37× to 1.46×] | +0.029 [-0.034 to +0.084] | 20 | 17086 / 17119 | no clear effect |
| casual: Stage 2 by 5 h | 71.4% [69.9% to 75.1%] | 71.6% [69.8% to 73.5%] | +0.002 [-0.024 to +0.019] | 20 | 18047 / 18087 | no clear effect |
| casual: Stage 2 by 10 h | 91.3% [90.2% to 93.4%] | 91.7% [90.2% to 92.5%] | +0.000 [-0.016 to +0.015] | 20 | 18047 / 18087 | no clear effect |
| casual: Stage 2 by 20 h | 94.7% [93.9% to 95.8%] | 94.8% [93.8% to 95.4%] | +0.002 [-0.010 to +0.009] | 20 | 18047 / 18087 | no clear effect |
| casual: Stage 2 by 40 h | 94.7% [93.9% to 95.8%] | 94.8% [93.8% to 95.4%] | +0.002 [-0.010 to +0.009] | 20 | 18047 / 18087 | no clear effect |
| casual: share of lives that died | 0.9% [0.4% to 1.4%] | 1.0% [0.7% to 1.5%] | +0.002 [-0.006 to +0.008] | 20 | 18047 / 18087 | no clear effect |
| casual: median life h | 19.6 [19.4 to 19.8] | 19.6 [19.3 to 19.9] | -0.0 [-0.4 to +0.4] | 20 | 18047 / 18087 | no clear effect |
| casual: median life h (died) | 9.7 [6.6 to 15.6] | 11.1 [7.7 to 15.5] | +0.6 [-4.6 to +8.2] | 20 | 166 / 180 | no clear effect |
| human: reached Stage 2 | 95.5% [94.7% to 96.0%] | 95.8% [94.7% to 96.2%] | +0.004 [-0.001 to +0.011] | 20 | 33127 / 32932 | no clear effect |
| human: reached Stage 3 | 52.1% [50.2% to 52.6%] | 52.4% [50.6% to 53.8%] | +0.002 [-0.016 to +0.028] | 20 | 33127 / 32932 | no clear effect |
| human: reached Stage 4 | 27.0% [25.2% to 28.4%] | 26.8% [26.0% to 28.4%] | -0.000 [-0.017 to +0.017] | 20 | 33127 / 32932 | no clear effect |
| human: median h to Stage 2 | 2.4 [2.4 to 2.5] | 2.4 [2.4 to 2.5] | -0.0 [-0.1 to +0.0] | 20 | 31599 / 31530 | no clear effect |
| elf: reached Stage 2 | 90.7% [89.8% to 91.1%] | 90.7% [89.9% to 91.3%] | +0.000 [-0.008 to +0.014] | 20 | 32872 / 33366 | no clear effect |
| elf: reached Stage 3 | 53.0% [51.5% to 54.9%] | 53.6% [51.8% to 54.5%] | +0.006 [-0.023 to +0.026] | 20 | 32872 / 33366 | no clear effect |
| elf: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 32872 / 33366 | no clear effect |
| elf: median h to Stage 2 | 2.7 [2.6 to 2.7] | 2.6 [2.6 to 2.6] | -0.1 [-0.1 to -0.0] | 20 | 29767 / 30261 | real decrease |
| dwarf: reached Stage 2 | 95.0% [94.3% to 96.1%] | 95.4% [94.7% to 95.9%] | +0.004 [-0.008 to +0.010] | 20 | 33257 / 33282 | no clear effect |
| dwarf: reached Stage 3 | 5.4% [3.9% to 6.2%] | 5.5% [4.9% to 6.1%] | +0.000 [-0.005 to +0.014] | 20 | 33257 / 33282 | no clear effect |
| dwarf: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 33257 / 33282 | no clear effect |
| dwarf: median h to Stage 2 | 4.4 [4.4 to 4.5] | 4.2 [4.2 to 4.3] | -0.2 [-0.2 to -0.1] | 20 | 31622 / 31734 | real decrease |
| beastfolk: reached Stage 2 | 98.3% [97.7% to 98.7%] | 98.2% [97.6% to 98.8%] | -0.001 [-0.006 to +0.008] | 20 | 33368 / 33247 | no clear effect |
| beastfolk: reached Stage 3 | 64.6% [63.2% to 66.0%] | 64.7% [63.0% to 66.5%] | +0.001 [-0.018 to +0.022] | 20 | 33368 / 33247 | no clear effect |
| beastfolk: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 33368 / 33247 | no clear effect |
| beastfolk: median h to Stage 2 | 2.6 [2.5 to 2.7] | 2.5 [2.5 to 2.7] | -0.1 [-0.2 to +0.1] | 20 | 32777 / 32646 | no clear effect |
| slime: reached Stage 2 | 84.6% [82.4% to 85.7%] | 84.9% [83.4% to 86.3%] | +0.005 [-0.016 to +0.031] | 20 | 24935 / 25267 | no clear effect |
| slime: reached Stage 3 | 32.3% [30.2% to 34.0%] | 32.8% [31.4% to 33.6%] | +0.004 [-0.012 to +0.029] | 20 | 24935 / 25267 | no clear effect |
| slime: reached Stage 4 | 0.0% [0.0% to 0.1%] | 0.0% [0.0% to 0.1%] | +0.000 [-0.000 to +0.001] | 20 | 24935 / 25267 | no clear effect |
| slime: median h to Stage 2 | 2.0 [2.0 to 2.0] | 2.0 [1.9 to 2.0] | -0.0 [-0.1 to +0.0] | 20 | 21020 / 21432 | no clear effect |
| goblin: reached Stage 2 | 94.1% [93.4% to 95.0%] | 93.9% [93.1% to 94.9%] | -0.003 [-0.012 to +0.012] | 20 | 25509 / 25317 | no clear effect |
| goblin: reached Stage 3 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 25509 / 25317 | no clear effect |
| goblin: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [+0.000 to +0.000] | 20 | 25509 / 25317 | no clear effect |
| goblin: median h to Stage 2 | 2.3 [2.2 to 2.4] | 2.2 [2.2 to 2.3] | -0.1 [-0.1 to +0.0] | 20 | 24018 / 23798 | no clear effect |
| mycelium: reached Stage 2 | 76.1% [75.4% to 77.0%] | 76.4% [75.7% to 77.2%] | +0.002 [-0.007 to +0.018] | 20 | 97601 / 97727 | no clear effect |
| mycelium: reached Stage 3 | 72.4% [71.8% to 73.3%] | 72.8% [72.0% to 73.6%] | +0.003 [-0.008 to +0.013] | 20 | 97601 / 97727 | no clear effect |
| mycelium: reached Stage 4 | 16.5% [15.4% to 17.4%] | 16.5% [15.8% to 17.2%] | +0.001 [-0.010 to +0.009] | 20 | 97601 / 97727 | no clear effect |
| mycelium: median h to Stage 2 | 2.2 [2.1 to 2.2] | 2.1 [2.1 to 2.1] | -0.1 [-0.1 to -0.0] | 20 | 74343 / 74753 | real decrease |
| human: progression vs race average | +3.4% [+1.4% to +4.5%] | +3.0% [+1.7% to +5.1%] | -0.008 [-0.022 to +0.026] | 20 | 33127 / 32932 | no clear effect |
| elf: progression vs race average | -0.8% [-1.5% to -0.1%] | -0.7% [-1.7% to +0.5%] | +0.000 [-0.006 to +0.014] | 20 | 32872 / 33366 | no clear effect |
| dwarf: progression vs race average | -16.1% [-16.8% to -15.5%] | -15.3% [-16.3% to -14.6%] | +0.008 [-0.007 to +0.018] | 20 | 33257 / 33282 | no clear effect |
| beastfolk: progression vs race average | +5.6% [+4.7% to +6.6%] | +5.6% [+4.9% to +6.9%] | +0.002 [-0.013 to +0.013] | 20 | 33368 / 33247 | no clear effect |
| slime: progression vs race average | -3.7% [-5.2% to -2.7%] | -4.4% [-6.3% to -3.5%] | -0.008 [-0.024 to +0.017] | 20 | 24935 / 25267 | no clear effect |
| goblin: progression vs race average | -5.1% [-6.1% to -4.1%] | -5.0% [-6.3% to -4.1%] | +0.003 [-0.009 to +0.012] | 20 | 25509 / 25317 | no clear effect |
| mycelium: progression vs race average | +17.3% [+15.9% to +18.0%] | +16.9% [+15.9% to +17.8%] | -0.002 [-0.014 to +0.011] | 20 | 97601 / 97727 | no clear effect |
| life: median h, all lives | 17.8 [17.7 to 17.9] | 17.8 [17.7 to 17.9] | -0.0 [-0.2 to +0.1] | 20 | 280669 / 281138 | no clear effect |
| life: median h, lives that died | 4.0 [4.0 to 4.2] | 4.0 [3.8 to 4.2] | -0.0 [-0.4 to +0.1] | 20 | 56766 / 56363 | no clear effect |
| life: share between 6 and 25 h | 74.9% [74.1% to 75.3%] | 75.1% [74.6% to 75.5%] | +0.002 [-0.005 to +0.014] | 20 | 280669 / 281138 | no clear effect |
| life: share that died | 20.2% [19.6% to 21.0%] | 20.1% [19.5% to 20.6%] | -0.001 [-0.011 to +0.006] | 20 | 280669 / 281138 | no clear effect |
| life: share that passed at a shrine | 72.6% [71.9% to 73.3%] | 72.8% [72.3% to 73.3%] | +0.002 [-0.005 to +0.011] | 20 | 280669 / 281138 | no clear effect |
| deaths: share of lives, combat | 15.7% [15.2% to 16.4%] | 15.6% [15.1% to 16.0%] | -0.001 [-0.009 to +0.006] | 20 | 280669 / 281138 | no clear effect |
| deaths: share of lives, hazard | 4.5% [4.3% to 4.8%] | 4.5% [4.1% to 4.7%] | -0.000 [-0.003 to +0.002] | 20 | 280669 / 281138 | no clear effect |
| where lives end: share in Stages 3 to 5 | 48.8% [48.0% to 49.3%] | 49.0% [48.5% to 49.5%] | +0.003 [-0.004 to +0.011] | 20 | 280669 / 281138 | no clear effect |
| skills per life (median) | 8.0 [8.0 to 8.0] | 8.0 [8.0 to 8.0] | +0.0 [+0.0 to +0.0] | 20 | 280669 / 281138 | no clear effect |
| imprints per life (median) | 3.0 [3.0 to 3.0] | 3.0 [3.0 to 3.0] | +0.0 [+0.0 to +0.0] | 20 | 280669 / 281138 | no clear effect |
| lives per seed | 14036.5 [13943.5 to 14118.8] | 14057.5 [13952.6 to 14159.7] | +9.0 [-96.7 to +157.4] | 20 | 280669 / 281138 | no clear effect |

Differences in shares are in fractions (0.05 = 5 percentage points); differences in hours are in hours.
