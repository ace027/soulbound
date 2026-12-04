# Batch report: run 8 code (PR 17)

20 seeds (1 to 20), each with the full bot count. Every metric is the median across seeds, with the 90% range (5th to 95th percentile) in brackets. Each statistic is computed from some number of lives (last column); a row computed from fewer than 100 lives across the batch is marked "too few lives" and not read.

| Metric | Median across seeds | 90% range | Seeds with a value | Lives behind it (batch) |
|---|---|---|---|---|
| share_stage2_by5h | 65.8% | 64.6% to 66.7% | 20 of 20 | 42748 |
| share_stage2_by10h | 77.4% | 76.4% to 78.6% | 20 of 20 | 42748 |
| share_stage2_by20h | 84.8% | 83.8% to 85.9% | 20 of 20 | 42748 |
| share_stage2_by40h | 87.2% | 86.4% to 88.4% | 20 of 20 | 42748 |
| share_stage3_by5h | 25.8% | 24.7% to 27.6% | 20 of 20 | 42748 |
| share_stage3_by10h | 35.7% | 34.5% to 37.3% | 20 of 20 | 42748 |
| share_stage3_by20h | 43.4% | 42.4% to 44.9% | 20 of 20 | 42748 |
| share_stage3_by40h | 49.7% | 48.5% to 51.6% | 20 of 20 | 42748 |
| share_stage4_by5h | 2.2% | 1.6% to 2.6% | 20 of 20 | 42748 |
| share_stage4_by10h | 6.4% | 5.8% to 7.2% | 20 of 20 | 42748 |
| share_stage4_by20h | 13.5% | 12.4% to 14.2% | 20 of 20 | 42748 |
| share_stage4_by40h | 22.0% | 21.0% to 23.1% | 20 of 20 | 42748 |
| share_stage5_by5h | 0.0% | 0.0% to 0.0% | 20 of 20 | 42748 |
| share_stage5_by10h | 3.2% | 2.9% to 3.7% | 20 of 20 | 42748 |
| share_stage5_by20h | 8.1% | 7.5% to 9.0% | 20 of 20 | 42748 |
| share_stage5_by40h | 13.2% | 12.0% to 14.0% | 20 of 20 | 42748 |
| fighter: reached Stage 2 | 81.8% | 80.2% to 83.0% | 20 of 20 | 28335 |
| fighter: median h to Stage 2 | 2.2 | 2.1 to 2.2 | 20 of 20 | 23187 |
| fighter: Stage 2 by 5 h | 73.2% | 71.7% to 74.5% | 20 of 20 | 28335 |
| fighter: Stage 2 by 10 h | 78.5% | 77.3% to 79.8% | 20 of 20 | 28335 |
| fighter: Stage 2 by 20 h | 81.1% | 79.7% to 82.5% | 20 of 20 | 28335 |
| fighter: Stage 2 by 40 h | 81.7% | 80.0% to 83.0% | 20 of 20 | 28335 |
| fighter: share of lives that died | 78.1% | 76.6% to 79.1% | 20 of 20 | 28335 |
| fighter: median life h | 30.0 | 28.8 to 32.5 | 20 of 20 | 28335 |
| fighter: median life h (died) | 20.2 | 18.2 to 21.5 | 20 of 20 | 22115 |
| explorer: reached Stage 2 | 99.3% | 98.5% to 100.0% | 20 of 20 | 4205 |
| explorer: median h to Stage 2 | 3.9 | 3.6 to 4.2 | 20 of 20 | 4173 |
| explorer: Stage 2 median vs Fighter | 1.78× | 1.65× to 1.87× | 20 of 20 | 4173 |
| explorer: Stage 2 by 5 h | 68.5% | 65.8% to 71.8% | 20 of 20 | 4205 |
| explorer: Stage 2 by 10 h | 83.3% | 80.4% to 86.4% | 20 of 20 | 4205 |
| explorer: Stage 2 by 20 h | 97.1% | 94.7% to 98.0% | 20 of 20 | 4205 |
| explorer: Stage 2 by 40 h | 99.0% | 98.1% to 99.5% | 20 of 20 | 4205 |
| explorer: share of lives that died | 10.5% | 7.7% to 13.4% | 20 of 20 | 4205 |
| explorer: median life h | 227.0 | 226.8 to 227.0 | 20 of 20 | 4205 |
| explorer: median life h (died) | 68.4 | 43.4 to 95.9 | 20 of 20 | 445 |
| crafter: reached Stage 2 | 99.5% | 98.5% to 100.0% | 20 of 20 | 3934 |
| crafter: median h to Stage 2 | 4.6 | 4.1 to 4.9 | 20 of 20 | 3915 |
| crafter: Stage 2 median vs Fighter | 2.07× | 1.86× to 2.20× | 20 of 20 | 3915 |
| crafter: Stage 2 by 5 h | 54.3% | 50.7% to 59.5% | 20 of 20 | 3934 |
| crafter: Stage 2 by 10 h | 88.9% | 86.1% to 90.7% | 20 of 20 | 3934 |
| crafter: Stage 2 by 20 h | 97.0% | 94.9% to 98.5% | 20 of 20 | 3934 |
| crafter: Stage 2 by 40 h | 99.0% | 98.4% to 100.0% | 20 of 20 | 3934 |
| crafter: share of lives that died | 3.6% | 3.1% to 6.6% | 20 of 20 | 3934 |
| crafter: median life h | 227.2 | 227.2 to 227.3 | 20 of 20 | 3934 |
| crafter: median life h (died) | 49.1 | 30.1 to 69.5 | 20 of 20 | 174 |
| peaceful: reached Stage 2 | 100.0% | 100.0% to 100.0% | 20 of 20 | 2500 |
| peaceful: median h to Stage 2 | 11.4 | 10.8 to 11.8 | 20 of 20 | 2499 |
| peaceful: Stage 2 median vs Fighter | 5.13× | 4.84× to 5.45× | 20 of 20 | 2499 |
| peaceful: Stage 2 by 5 h | 4.8% | 1.6% to 6.6% | 20 of 20 | 2500 |
| peaceful: Stage 2 by 10 h | 30.4% | 26.4% to 36.8% | 20 of 20 | 2500 |
| peaceful: Stage 2 by 20 h | 72.4% | 67.9% to 79.2% | 20 of 20 | 2500 |
| peaceful: Stage 2 by 40 h | 98.8% | 97.6% to 100.0% | 20 of 20 | 2500 |
| peaceful: share of lives that died | 0.0% | 0.0% to 0.0% | 20 of 20 | 2500 |
| peaceful: median life h | 226.2 | 92.6 to 226.4 | 20 of 20 | 2500 |
| peaceful: median life h (died) | too few lives | | | 0 |
| casual: reached Stage 2 | 98.9% | 98.4% to 100.0% | 20 of 20 | 3774 |
| casual: median h to Stage 2 | 4.2 | 3.8 to 4.6 | 20 of 20 | 3743 |
| casual: Stage 2 median vs Fighter | 1.88× | 1.70× to 2.09× | 20 of 20 | 3743 |
| casual: Stage 2 by 5 h | 58.9% | 55.7% to 62.4% | 20 of 20 | 3774 |
| casual: Stage 2 by 10 h | 79.8% | 76.1% to 85.8% | 20 of 20 | 3774 |
| casual: Stage 2 by 20 h | 94.7% | 91.4% to 96.4% | 20 of 20 | 3774 |
| casual: Stage 2 by 40 h | 97.3% | 94.1% to 97.9% | 20 of 20 | 3774 |
| casual: share of lives that died | 0.5% | 0.0% to 1.1% | 20 of 20 | 3774 |
| casual: median life h | 92.3 | 92.2 to 92.3 | 20 of 20 | 3774 |
| casual: median life h (died) | too few lives | | | 14 |
| human: reached Stage 2 | 97.1% | 96.6% to 97.5% | 20 of 20 | 27681 |
| human: reached Stage 3 | 53.9% | 52.8% to 55.5% | 20 of 20 | 27681 |
| human: reached Stage 4 | 46.3% | 45.6% to 48.1% | 20 of 20 | 27681 |
| human: median h to Stage 2 | 3.5 | 3.4 to 3.7 | 20 of 20 | 26859 |
| slime: reached Stage 2 | 81.3% | 77.9% to 83.6% | 20 of 20 | 6810 |
| slime: reached Stage 3 | 55.4% | 51.2% to 59.8% | 20 of 20 | 6810 |
| slime: reached Stage 4 | 3.0% | 2.2% to 4.5% | 20 of 20 | 6810 |
| slime: median h to Stage 2 | 1.8 | 1.8 to 1.8 | 20 of 20 | 5521 |
| mycelium: reached Stage 2 | 62.9% | 57.7% to 64.8% | 20 of 20 | 8257 |
| mycelium: reached Stage 3 | 56.8% | 53.2% to 59.1% | 20 of 20 | 8257 |
| mycelium: reached Stage 4 | 6.4% | 5.0% to 7.5% | 20 of 20 | 8257 |
| mycelium: median h to Stage 2 | 2.1 | 1.9 to 2.2 | 20 of 20 | 5137 |
| human: progression vs race average | -43.6% | -47.4% to -41.4% | 20 of 20 | 27681 |
| slime: progression vs race average | +32.2% | +27.7% to +39.3% | 20 of 20 | 6810 |
| mycelium: progression vs race average | +10.0% | +3.1% to +19.5% | 20 of 20 | 8257 |
| life: median h, all lives | 85.7 | 76.6 to 91.6 | 20 of 20 | 42748 |
| life: median h, lives that died | 20.7 | 18.8 to 22.0 | 20 of 20 | 22748 |
| life: share between 6 and 25 h | 14.4% | 13.3% to 15.0% | 20 of 20 | 42748 |
| life: share that died | 53.2% | 51.0% to 54.8% | 20 of 20 | 42748 |
| deaths: share of lives, combat | 42.1% | 40.3% to 43.5% | 20 of 20 | 42748 |
| deaths: share of lives, hazard | 11.3% | 10.1% to 11.9% | 20 of 20 | 42748 |
| where lives end: share in Stages 3 to 5 | 54.0% | 53.2% to 55.3% | 20 of 20 | 42748 |
| skills per life (median) | 11.0 | 11.0 to 11.0 | 20 of 20 | 42748 |
| imprints per life (median) | 4.0 | 4.0 to 4.0 | 20 of 20 | 42748 |
| lives per seed | 2138.5 | 2042.5 to 2210.6 | 20 of 20 | 42748 |

## Stage 2 against the Fighter median

A personality is within 50% when its median time to Stage 2 is at most 1.5 times the Fighter median in the same seed. "Within" needs the whole 90% range at or below 1.5; "outside" needs the whole range above 1.5; anything else is not clear.

| Personality | Reached Stage 2 | Median time vs Fighter [90% range] | Verdict |
|---|---|---|---|
| explorer | 99.3% | 1.78× [1.65× to 1.87×] | outside 50% |
| crafter | 99.5% | 2.07× [1.86× to 2.20×] | outside 50% |
| peaceful | 100.0% | 5.13× [4.84× to 5.45×] | outside 50% |
| casual | 98.9% | 1.88× [1.70× to 2.09×] | outside 50% |

## Scorecard against the spec targets

A verdict comes from the 90% range across seeds: pass when the whole range is inside the target, fail when it is entirely outside, otherwise not clear. Stage 6, the apex and branches that need parties, settlements or factions are not testable yet.

| Target | Median [90% range] | Verdict |
|---|---|---|
| Life length: median about 12 h (within 25%) | 85.7 [76.6 to 91.6] | fail |
| Life length: most lives between 6 and 25 h | 14.4% [13.3% to 15.0%] | fail |
| Where lives end: most in Stages 3 to 5 | 54.0% [53.2% to 55.3%] | pass |
| Skills per life: 10 to 20 | 11.0 [11.0 to 11.0] | pass |
| Imprints per life: 1 to 2 | 4.0 [4.0 to 4.0] | fail |
| Race parity: human no more than 25% behind the average | -43.6% [-47.4% to -41.4%] | fail |
| Race parity: slime no more than 25% behind the average | +32.2% [+27.7% to +39.3%] | pass |
| Race parity: mycelium no more than 25% behind the average | +10.0% [+3.1% to +19.5%] | pass |

Stage 6, the apex and branches that need parties, settlements or factions are not testable yet and are not scored.
