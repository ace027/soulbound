# Paired comparison: run 19 to run 20

The same 20 seeds (1 to 20) were run on both code versions. For each metric the difference (run 20 minus run 19) is taken seed by seed, and shown as the median across seeds with its 90% range (5th to 95th percentile). An effect is called real only when that range does not cross zero; otherwise the verdict is "no clear effect". A seed where the metric is undefined in either version (for example no Explorer reached Stage 2) is left out of that metric's pairs, and the number of pairs is shown. A row computed from fewer than 100 lives across a batch, in either version, is marked "too few lives" and not read; the lives behind each statistic are shown.

| Metric | run 19 median [90% range] | run 20 median [90% range] | Difference, run 20 minus run 19 [90% range] | Pairs | Lives behind it (run 19 / run 20) | Verdict |
|---|---|---|---|---|---|---|
| share_stage2_by5h | 76.2% [75.6% to 76.8%] | 76.4% [76.1% to 77.3%] | +0.002 [-0.004 to +0.012] | 20 | 277581 / 280669 | no clear effect |
| share_stage2_by10h | 83.3% [82.9% to 83.8%] | 85.5% [85.3% to 85.9%] | +0.021 [+0.015 to +0.028] | 20 | 277581 / 280669 | real increase |
| share_stage2_by20h | 85.7% [85.5% to 86.1%] | 87.4% [87.0% to 87.7%] | +0.015 [+0.012 to +0.021] | 20 | 277581 / 280669 | real increase |
| share_stage2_by40h | 85.7% [85.5% to 86.1%] | 87.4% [87.0% to 87.7%] | +0.015 [+0.012 to +0.021] | 20 | 277581 / 280669 | real increase |
| share_stage3_by5h | 29.9% [29.3% to 30.7%] | 29.1% [28.3% to 29.6%] | -0.007 [-0.018 to -0.000] | 20 | 277581 / 280669 | real decrease |
| share_stage3_by10h | 44.7% [44.1% to 45.9%] | 43.9% [43.2% to 44.5%] | -0.011 [-0.023 to +0.001] | 20 | 277581 / 280669 | no clear effect |
| share_stage3_by20h | 52.9% [52.3% to 53.8%] | 48.7% [47.9% to 49.2%] | -0.043 [-0.058 to -0.033] | 20 | 277581 / 280669 | real decrease |
| share_stage3_by40h | 53.1% [52.5% to 54.0%] | 48.8% [48.0% to 49.3%] | -0.044 [-0.058 to -0.034] | 20 | 277581 / 280669 | real decrease |
| share_stage4_by5h | 1.6% [1.3% to 1.7%] | 0.7% [0.6% to 0.8%] | -0.008 [-0.011 to -0.007] | 20 | 277581 / 280669 | real decrease |
| share_stage4_by10h | 6.5% [6.1% to 6.8%] | 4.4% [4.0% to 4.7%] | -0.021 [-0.025 to -0.018] | 20 | 277581 / 280669 | real decrease |
| share_stage4_by20h | 14.2% [13.7% to 14.9%] | 8.4% [7.9% to 8.8%] | -0.059 [-0.066 to -0.051] | 20 | 277581 / 280669 | real decrease |
| share_stage4_by40h | 15.7% [15.2% to 16.5%] | 9.0% [8.4% to 9.3%] | -0.069 [-0.076 to -0.061] | 20 | 277581 / 280669 | real decrease |
| share_stage5_by5h | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.000 [-0.000 to +0.000] | 20 | 277581 / 280669 | no clear effect |
| share_stage5_by10h | 1.8% [1.7% to 1.9%] | 0.6% [0.5% to 0.6%] | -0.012 [-0.014 to -0.010] | 20 | 277581 / 280669 | real decrease |
| share_stage5_by20h | 4.1% [3.8% to 4.4%] | 1.3% [1.1% to 1.4%] | -0.029 [-0.031 to -0.025] | 20 | 277581 / 280669 | real decrease |
| share_stage5_by40h | 4.6% [4.3% to 5.0%] | 1.4% [1.3% to 1.6%] | -0.032 [-0.036 to -0.028] | 20 | 277581 / 280669 | real decrease |
| fighter: reached Stage 2 | 78.4% [77.7% to 79.0%] | 79.6% [78.9% to 80.1%] | +0.011 [+0.005 to +0.020] | 20 | 155053 / 150761 | real increase |
| fighter: median h to Stage 2 | 1.9 [1.9 to 2.0] | 2.3 [2.3 to 2.4] | +0.4 [+0.4 to +0.4] | 20 | 121562 / 119920 | real increase |
| fighter: Stage 2 by 5 h | 74.1% [73.3% to 74.8%] | 73.3% [72.6% to 74.2%] | -0.008 [-0.015 to -0.000] | 20 | 155053 / 150761 | real decrease |
| fighter: Stage 2 by 10 h | 77.3% [76.7% to 78.0%] | 78.2% [77.6% to 78.9%] | +0.008 [-0.000 to +0.016] | 20 | 155053 / 150761 | no clear effect |
| fighter: Stage 2 by 20 h | 78.4% [77.7% to 79.0%] | 79.6% [78.9% to 80.1%] | +0.011 [+0.005 to +0.020] | 20 | 155053 / 150761 | real increase |
| fighter: Stage 2 by 40 h | 78.4% [77.7% to 79.0%] | 79.6% [78.9% to 80.1%] | +0.011 [+0.005 to +0.020] | 20 | 155053 / 150761 | real increase |
| fighter: share of lives that died | 41.5% [40.7% to 42.3%] | 34.2% [33.2% to 35.4%] | -0.072 [-0.083 to -0.060] | 20 | 155053 / 150761 | real decrease |
| fighter: median life h | 15.0 [14.9 to 15.1] | 15.9 [15.7 to 16.0] | +0.8 [+0.7 to +1.1] | 20 | 155053 / 150761 | real increase |
| fighter: median life h (died) | 4.0 [3.9 to 4.2] | 3.8 [3.7 to 4.0] | -0.2 [-0.4 to -0.1] | 20 | 64418 / 51674 | real decrease |
| explorer: reached Stage 2 | 94.9% [94.2% to 95.6%] | 96.4% [96.0% to 96.9%] | +0.014 [+0.007 to +0.022] | 20 | 55578 / 58205 | real increase |
| explorer: median h to Stage 2 | 2.4 [2.3 to 2.4] | 2.4 [2.3 to 2.4] | +0.0 [-0.1 to +0.1] | 20 | 52746 / 56107 | no clear effect |
| explorer: Stage 2 median vs Fighter | 1.21× [1.19× to 1.23×] | 1.01× [0.99× to 1.03×] | -0.198 [-0.237 to -0.175] | 20 | 52746 / 56107 | real decrease |
| explorer: Stage 2 by 5 h | 82.6% [81.9% to 83.6%] | 83.6% [82.5% to 84.3%] | +0.008 [-0.007 to +0.022] | 20 | 55578 / 58205 | no clear effect |
| explorer: Stage 2 by 10 h | 91.6% [90.6% to 92.3%] | 94.4% [93.4% to 95.0%] | +0.028 [+0.018 to +0.040] | 20 | 55578 / 58205 | real increase |
| explorer: Stage 2 by 20 h | 94.9% [94.2% to 95.6%] | 96.4% [96.0% to 96.9%] | +0.014 [+0.007 to +0.022] | 20 | 55578 / 58205 | real increase |
| explorer: Stage 2 by 40 h | 94.9% [94.2% to 95.6%] | 96.4% [96.0% to 96.9%] | +0.014 [+0.007 to +0.022] | 20 | 55578 / 58205 | real increase |
| explorer: share of lives that died | 8.6% [7.8% to 9.4%] | 7.0% [6.2% to 7.5%] | -0.015 [-0.025 to -0.005] | 20 | 55578 / 58205 | real decrease |
| explorer: median life h | 19.4 [19.2 to 19.7] | 18.9 [18.7 to 19.0] | -0.5 [-0.7 to -0.3] | 20 | 55578 / 58205 | real decrease |
| explorer: median life h (died) | 6.6 [5.4 to 7.5] | 7.0 [6.5 to 7.6] | +0.5 [-0.5 to +1.9] | 20 | 4752 / 4072 | no clear effect |
| crafter: reached Stage 2 | 95.3% [94.5% to 96.0%] | 97.1% [96.6% to 97.6%] | +0.018 [+0.008 to +0.026] | 20 | 31325 / 34020 | real increase |
| crafter: median h to Stage 2 | 3.3 [3.2 to 3.3] | 3.1 [3.0 to 3.2] | -0.1 [-0.3 to +0.0] | 20 | 29868 / 33020 | no clear effect |
| crafter: Stage 2 median vs Fighter | 1.67× [1.61× to 1.71×] | 1.34× [1.29× to 1.37×] | -0.318 [-0.419 to -0.268] | 20 | 29868 / 33020 | real decrease |
| crafter: Stage 2 by 5 h | 73.6% [72.4% to 75.3%] | 81.1% [79.4% to 82.7%] | +0.074 [+0.041 to +0.094] | 20 | 31325 / 34020 | real increase |
| crafter: Stage 2 by 10 h | 90.7% [89.6% to 91.3%] | 95.4% [94.5% to 96.3%] | +0.051 [+0.034 to +0.060] | 20 | 31325 / 34020 | real increase |
| crafter: Stage 2 by 20 h | 95.3% [94.5% to 96.0%] | 97.1% [96.6% to 97.6%] | +0.018 [+0.008 to +0.026] | 20 | 31325 / 34020 | real increase |
| crafter: Stage 2 by 40 h | 95.3% [94.5% to 96.0%] | 97.1% [96.6% to 97.6%] | +0.018 [+0.008 to +0.026] | 20 | 31325 / 34020 | real increase |
| crafter: share of lives that died | 3.0% [2.3% to 3.9%] | 2.2% [1.7% to 2.5%] | -0.009 [-0.016 to -0.001] | 20 | 31325 / 34020 | real decrease |
| crafter: median life h | 22.3 [22.1 to 22.7] | 20.9 [20.7 to 21.1] | -1.5 [-1.9 to -1.3] | 20 | 31325 / 34020 | real decrease |
| crafter: median life h (died) | 12.0 [9.8 to 13.6] | 10.3 [8.2 to 12.8] | -1.9 [-4.8 to +2.1] | 20 | 952 / 718 | no clear effect |
| peaceful: reached Stage 2 | 93.9% [92.6% to 95.3%] | 96.8% [96.3% to 97.4%] | +0.028 [+0.018 to +0.044] | 20 | 17886 / 19636 | real increase |
| peaceful: median h to Stage 2 | 3.4 [3.2 to 3.5] | 3.2 [3.0 to 3.3] | -0.2 [-0.4 to -0.1] | 20 | 16796 / 19013 | real decrease |
| peaceful: Stage 2 median vs Fighter | 1.73× [1.62× to 1.82×] | 1.36× [1.30× to 1.41×] | -0.367 [-0.469 to -0.317] | 20 | 16796 / 19013 | real decrease |
| peaceful: Stage 2 by 5 h | 66.9% [64.1% to 69.5%] | 76.9% [75.6% to 79.2%] | +0.105 [+0.074 to +0.127] | 20 | 17886 / 19636 | real increase |
| peaceful: Stage 2 by 10 h | 86.2% [83.0% to 87.3%] | 93.9% [93.4% to 95.2%] | +0.083 [+0.062 to +0.108] | 20 | 17886 / 19636 | real increase |
| peaceful: Stage 2 by 20 h | 93.9% [92.6% to 95.3%] | 96.8% [96.3% to 97.4%] | +0.028 [+0.018 to +0.044] | 20 | 17886 / 19636 | real increase |
| peaceful: Stage 2 by 40 h | 93.9% [92.6% to 95.3%] | 96.8% [96.3% to 97.4%] | +0.028 [+0.018 to +0.044] | 20 | 17886 / 19636 | real increase |
| peaceful: share of lives that died | 1.0% [0.4% to 1.2%] | 0.7% [0.4% to 1.0%] | -0.004 [-0.007 to +0.004] | 20 | 17886 / 19636 | no clear effect |
| peaceful: median life h | 22.1 [21.9 to 22.7] | 20.4 [20.0 to 20.7] | -1.8 [-2.3 to -1.4] | 20 | 17886 / 19636 | real decrease |
| peaceful: median life h (died) | 11.7 [10.0 to 15.5] | 13.2 [9.1 to 19.8] | +0.5 [-2.2 to +6.1] | 20 | 171 / 136 | no clear effect |
| casual: reached Stage 2 | 96.5% [95.5% to 97.2%] | 94.7% [93.9% to 95.8%] | -0.019 [-0.029 to -0.003] | 20 | 17739 / 18047 | real decrease |
| casual: median h to Stage 2 | 2.9 [2.8 to 2.9] | 3.3 [3.2 to 3.4] | +0.4 [+0.3 to +0.5] | 20 | 17103 / 17086 | real increase |
| casual: Stage 2 median vs Fighter | 1.47× [1.44× to 1.51×] | 1.39× [1.35× to 1.43×] | -0.087 [-0.130 to -0.040] | 20 | 17103 / 17086 | real decrease |
| casual: Stage 2 by 5 h | 87.6% [86.0% to 88.7%] | 71.4% [69.9% to 75.1%] | -0.159 [-0.184 to -0.124] | 20 | 17739 / 18047 | real decrease |
| casual: Stage 2 by 10 h | 95.9% [94.5% to 96.4%] | 91.3% [90.2% to 93.4%] | -0.046 [-0.062 to -0.024] | 20 | 17739 / 18047 | real decrease |
| casual: Stage 2 by 20 h | 96.5% [95.5% to 97.2%] | 94.7% [93.9% to 95.8%] | -0.019 [-0.029 to -0.003] | 20 | 17739 / 18047 | real decrease |
| casual: Stage 2 by 40 h | 96.5% [95.5% to 97.2%] | 94.7% [93.9% to 95.8%] | -0.019 [-0.029 to -0.003] | 20 | 17739 / 18047 | real decrease |
| casual: share of lives that died | 1.0% [0.5% to 1.3%] | 0.9% [0.4% to 1.4%] | +0.000 [-0.008 to +0.006] | 20 | 17739 / 18047 | no clear effect |
| casual: median life h | 19.1 [18.6 to 19.4] | 19.6 [19.4 to 19.8] | +0.5 [+0.2 to +1.0] | 20 | 17739 / 18047 | real increase |
| casual: median life h (died) | 9.8 [5.5 to 18.1] | 9.7 [6.6 to 15.6] | -0.9 [-4.7 to +5.1] | 20 | 168 / 166 | no clear effect |
| human: reached Stage 2 | 96.1% [95.5% to 96.4%] | 95.5% [94.7% to 96.0%] | -0.007 [-0.015 to -0.000] | 20 | 102393 / 33127 | real decrease |
| human: reached Stage 3 | 52.9% [51.6% to 53.7%] | 52.1% [50.2% to 52.6%] | -0.005 [-0.038 to +0.006] | 20 | 102393 / 33127 | no clear effect |
| human: reached Stage 4 | 27.8% [26.4% to 29.0%] | 27.0% [25.2% to 28.4%] | -0.004 [-0.027 to +0.015] | 20 | 102393 / 33127 | no clear effect |
| human: median h to Stage 2 | 2.5 [2.4 to 2.5] | 2.4 [2.4 to 2.5] | -0.0 [-0.1 to +0.1] | 20 | 98357 / 31599 | no clear effect |
| elf: reached Stage 2 | too few lives | | | | 0 / 32872 | too few lives |
| elf: reached Stage 3 | too few lives | | | | 0 / 32872 | too few lives |
| elf: reached Stage 4 | too few lives | | | | 0 / 32872 | too few lives |
| elf: median h to Stage 2 | too few lives | | | | 0 / 29767 | too few lives |
| dwarf: reached Stage 2 | too few lives | | | | 0 / 33257 | too few lives |
| dwarf: reached Stage 3 | too few lives | | | | 0 / 33257 | too few lives |
| dwarf: reached Stage 4 | too few lives | | | | 0 / 33257 | too few lives |
| dwarf: median h to Stage 2 | too few lives | | | | 0 / 31622 | too few lives |
| beastfolk: reached Stage 2 | too few lives | | | | 0 / 33368 | too few lives |
| beastfolk: reached Stage 3 | too few lives | | | | 0 / 33368 | too few lives |
| beastfolk: reached Stage 4 | too few lives | | | | 0 / 33368 | too few lives |
| beastfolk: median h to Stage 2 | too few lives | | | | 0 / 32777 | too few lives |
| slime: reached Stage 2 | 85.6% [85.0% to 86.2%] | 84.6% [82.4% to 85.7%] | -0.013 [-0.029 to +0.002] | 20 | 78306 / 24935 | no clear effect |
| slime: reached Stage 3 | 31.2% [30.7% to 32.0%] | 32.3% [30.2% to 34.0%] | +0.012 [-0.012 to +0.030] | 20 | 78306 / 24935 | no clear effect |
| slime: reached Stage 4 | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.1%] | +0.000 [-0.000 to +0.001] | 20 | 78306 / 24935 | no clear effect |
| slime: median h to Stage 2 | 1.9 [1.9 to 2.0] | 2.0 [2.0 to 2.0] | +0.0 [+0.0 to +0.1] | 20 | 67036 / 21020 | real increase |
| goblin: reached Stage 2 | too few lives | | | | 0 / 25509 | too few lives |
| goblin: reached Stage 3 | too few lives | | | | 0 / 25509 | too few lives |
| goblin: reached Stage 4 | too few lives | | | | 0 / 25509 | too few lives |
| goblin: median h to Stage 2 | too few lives | | | | 0 / 24018 | too few lives |
| mycelium: reached Stage 2 | 75.0% [74.0% to 75.9%] | 76.1% [75.4% to 77.0%] | +0.009 [+0.002 to +0.024] | 20 | 96882 / 97601 | real increase |
| mycelium: reached Stage 3 | 71.5% [70.4% to 72.8%] | 72.4% [71.8% to 73.3%] | +0.008 [-0.004 to +0.027] | 20 | 96882 / 97601 | no clear effect |
| mycelium: reached Stage 4 | 15.7% [15.0% to 16.4%] | 16.5% [15.4% to 17.4%] | +0.009 [-0.005 to +0.016] | 20 | 96882 / 97601 | no clear effect |
| mycelium: median h to Stage 2 | 2.1 [2.1 to 2.2] | 2.2 [2.1 to 2.2] | +0.0 [-0.0 to +0.1] | 20 | 72682 / 74343 | no clear effect |
| human: progression vs race average | -2.7% [-3.4% to -2.0%] | +3.4% [+1.4% to +4.5%] | +0.061 [+0.036 to +0.075] | 20 | 102393 / 33127 | real increase |
| elf: progression vs race average | too few lives | | | | 0 / 32872 | too few lives |
| dwarf: progression vs race average | too few lives | | | | 0 / 33257 | too few lives |
| beastfolk: progression vs race average | too few lives | | | | 0 / 33368 | too few lives |
| slime: progression vs race average | -8.1% [-9.0% to -7.0%] | -3.7% [-5.2% to -2.7%] | +0.041 [+0.033 to +0.059] | 20 | 78306 / 24935 | real increase |
| goblin: progression vs race average | too few lives | | | | 0 / 25509 | too few lives |
| mycelium: progression vs race average | +10.8% [+10.2% to +11.3%] | +17.3% [+15.9% to +18.0%] | +0.064 [+0.053 to +0.075] | 20 | 96882 / 97601 | real increase |
| life: median h, all lives | 17.6 [17.5 to 17.7] | 17.8 [17.7 to 17.9] | +0.2 [+0.1 to +0.4] | 20 | 277581 / 280669 | real increase |
| life: median h, lives that died | 4.3 [4.1 to 4.4] | 4.0 [4.0 to 4.2] | -0.2 [-0.3 to +0.0] | 20 | 70461 / 56766 | no clear effect |
| life: share between 6 and 25 h | 66.6% [66.0% to 67.0%] | 74.9% [74.1% to 75.3%] | +0.082 [+0.074 to +0.093] | 20 | 277581 / 280669 | real increase |
| life: share that died | 25.4% [24.9% to 25.8%] | 20.2% [19.6% to 21.0%] | -0.051 [-0.060 to -0.046] | 20 | 277581 / 280669 | real decrease |
| life: share that passed at a shrine | 67.4% [67.0% to 67.8%] | 72.6% [71.9% to 73.3%] | +0.052 [+0.047 to +0.060] | 20 | 277581 / 280669 | real increase |
| deaths: share of lives, combat | 21.5% [21.0% to 21.9%] | 15.7% [15.2% to 16.4%] | -0.056 [-0.065 to -0.052] | 20 | 277581 / 280669 | real decrease |
| deaths: share of lives, hazard | 3.9% [3.7% to 4.2%] | 4.5% [4.3% to 4.8%] | +0.006 [+0.002 to +0.008] | 20 | 277581 / 280669 | real increase |
| where lives end: share in Stages 3 to 5 | 53.1% [52.5% to 54.0%] | 48.8% [48.0% to 49.3%] | -0.044 [-0.058 to -0.034] | 20 | 277581 / 280669 | real decrease |
| skills per life (median) | 7.0 [7.0 to 7.0] | 8.0 [8.0 to 8.0] | +1.0 [+1.0 to +1.0] | 20 | 277581 / 280669 | real increase |
| imprints per life (median) | 3.0 [3.0 to 3.0] | 3.0 [3.0 to 3.0] | +0.0 [+0.0 to +0.0] | 20 | 277581 / 280669 | no clear effect |
| lives per seed | 13881.0 [13765.1 to 13970.4] | 14036.5 [13943.5 to 14118.8] | +146.5 [+57.5 to +236.0] | 20 | 277581 / 280669 | real increase |

Differences in shares are in fractions (0.05 = 5 percentage points); differences in hours are in hours.
