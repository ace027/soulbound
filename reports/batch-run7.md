# Batch report: run 7 code (dev before PR 17)

20 seeds (1 to 20), each with the full bot count. Every metric is the median across seeds, with the 90% range (5th to 95th percentile) in brackets. Each statistic is computed from some number of lives (last column); a row computed from fewer than 100 lives across the batch is marked "too few lives" and not read.

| Metric | Median across seeds | 90% range | Seeds with a value | Lives behind it (batch) |
|---|---|---|---|---|
| share_stage2_by5h | 45.3% | 44.2% to 47.3% | 20 of 20 | 23428 |
| share_stage2_by10h | 62.0% | 61.2% to 63.9% | 20 of 20 | 23428 |
| share_stage2_by20h | 70.2% | 69.3% to 71.3% | 20 of 20 | 23428 |
| share_stage2_by40h | 71.6% | 70.6% to 72.5% | 20 of 20 | 23428 |
| share_stage3_by5h | 19.1% | 17.9% to 20.6% | 20 of 20 | 23428 |
| share_stage3_by10h | 29.4% | 27.9% to 31.2% | 20 of 20 | 23428 |
| share_stage3_by20h | 35.8% | 34.7% to 37.4% | 20 of 20 | 23428 |
| share_stage3_by40h | 40.1% | 38.9% to 41.6% | 20 of 20 | 23428 |
| share_stage4_by5h | 0.8% | 0.3% to 1.2% | 20 of 20 | 23428 |
| share_stage4_by10h | 2.6% | 1.9% to 3.7% | 20 of 20 | 23428 |
| share_stage4_by20h | 7.6% | 6.6% to 8.4% | 20 of 20 | 23428 |
| share_stage4_by40h | 15.5% | 14.9% to 16.5% | 20 of 20 | 23428 |
| share_stage5_by5h | 0.0% | 0.0% to 0.0% | 20 of 20 | 23428 |
| share_stage5_by10h | 1.4% | 0.6% to 2.1% | 20 of 20 | 23428 |
| share_stage5_by20h | 4.3% | 3.8% to 5.3% | 20 of 20 | 23428 |
| share_stage5_by40h | 10.2% | 9.0% to 10.9% | 20 of 20 | 23428 |
| fighter: reached Stage 2 | 93.6% | 92.0% to 95.5% | 20 of 20 | 9581 |
| fighter: median h to Stage 2 | 2.5 | 2.5 to 2.7 | 20 of 20 | 8983 |
| fighter: Stage 2 by 5 h | 79.0% | 75.9% to 80.8% | 20 of 20 | 9581 |
| fighter: Stage 2 by 10 h | 89.0% | 86.3% to 91.0% | 20 of 20 | 9581 |
| fighter: Stage 2 by 20 h | 92.2% | 90.0% to 94.5% | 20 of 20 | 9581 |
| fighter: Stage 2 by 40 h | 93.0% | 91.1% to 95.4% | 20 of 20 | 9581 |
| fighter: share of lives that died | 34.9% | 32.2% to 38.4% | 20 of 20 | 9581 |
| fighter: median life h | 225.9 | 225.7 to 226.0 | 20 of 20 | 9581 |
| fighter: median life h (died) | 117.0 | 102.1 to 150.3 | 20 of 20 | 3361 |
| explorer: reached Stage 2 | 1.1% | 0.5% to 2.1% | 20 of 20 | 3824 |
| explorer: median h to Stage 2 | too few lives | | | 46 |
| explorer: Stage 2 median vs Fighter | too few lives | | | 46 |
| explorer: Stage 2 by 5 h | 1.1% | 0.5% to 2.1% | 20 of 20 | 3824 |
| explorer: Stage 2 by 10 h | 1.1% | 0.5% to 2.1% | 20 of 20 | 3824 |
| explorer: Stage 2 by 20 h | 1.1% | 0.5% to 2.1% | 20 of 20 | 3824 |
| explorer: Stage 2 by 40 h | 1.1% | 0.5% to 2.1% | 20 of 20 | 3824 |
| explorer: share of lives that died | 1.6% | 0.5% to 3.1% | 20 of 20 | 3824 |
| explorer: median life h | 227.5 | 227.4 to 227.6 | 20 of 20 | 3824 |
| explorer: median life h (died) | too few lives | | | 64 |
| crafter: reached Stage 2 | 98.9% | 98.4% to 100.0% | 20 of 20 | 3763 |
| crafter: median h to Stage 2 | 6.0 | 5.5 to 6.3 | 20 of 20 | 3729 |
| crafter: Stage 2 median vs Fighter | 2.31× | 2.09× to 2.48× | 20 of 20 | 3729 |
| crafter: Stage 2 by 5 h | 39.4% | 35.5% to 44.2% | 20 of 20 | 3763 |
| crafter: Stage 2 by 10 h | 81.9% | 80.3% to 84.7% | 20 of 20 | 3763 |
| crafter: Stage 2 by 20 h | 94.1% | 92.5% to 95.8% | 20 of 20 | 3763 |
| crafter: Stage 2 by 40 h | 97.3% | 96.3% to 98.5% | 20 of 20 | 3763 |
| crafter: share of lives that died | 0.0% | 0.0% to 0.5% | 20 of 20 | 3763 |
| crafter: median life h | 227.4 | 227.3 to 227.4 | 20 of 20 | 3763 |
| crafter: median life h (died) | too few lives | | | 3 |
| peaceful: reached Stage 2 | 57.6% | 55.2% to 60.1% | 20 of 20 | 2500 |
| peaceful: median h to Stage 2 | 10.3 | 10.0 to 10.7 | 20 of 20 | 1444 |
| peaceful: Stage 2 median vs Fighter | 4.04× | 3.75× to 4.18× | 20 of 20 | 1444 |
| peaceful: Stage 2 by 5 h | 3.2% | 0.8% to 5.8% | 20 of 20 | 2500 |
| peaceful: Stage 2 by 10 h | 23.6% | 17.6% to 29.7% | 20 of 20 | 2500 |
| peaceful: Stage 2 by 20 h | 56.0% | 53.6% to 59.3% | 20 of 20 | 2500 |
| peaceful: Stage 2 by 40 h | 57.6% | 55.2% to 60.1% | 20 of 20 | 2500 |
| peaceful: share of lives that died | 0.0% | 0.0% to 0.0% | 20 of 20 | 2500 |
| peaceful: median life h | 226.2 | 92.4 to 226.4 | 20 of 20 | 2500 |
| peaceful: median life h (died) | too few lives | | | 0 |
| casual: reached Stage 2 | 75.5% | 70.2% to 79.8% | 20 of 20 | 3760 |
| casual: median h to Stage 2 | 4.8 | 4.5 to 5.1 | 20 of 20 | 2825 |
| casual: Stage 2 median vs Fighter | 1.85× | 1.69× to 2.00× | 20 of 20 | 2825 |
| casual: Stage 2 by 5 h | 40.4% | 36.1% to 43.7% | 20 of 20 | 3760 |
| casual: Stage 2 by 10 h | 61.4% | 55.8% to 64.9% | 20 of 20 | 3760 |
| casual: Stage 2 by 20 h | 70.5% | 66.4% to 74.5% | 20 of 20 | 3760 |
| casual: Stage 2 by 40 h | 72.1% | 68.0% to 76.6% | 20 of 20 | 3760 |
| casual: share of lives that died | 0.0% | 0.0% to 0.0% | 20 of 20 | 3760 |
| casual: median life h | 92.4 | 92.3 to 92.4 | 20 of 20 | 3760 |
| casual: median life h (died) | too few lives | | | 0 |
| human: reached Stage 2 | 72.8% | 72.1% to 73.5% | 20 of 20 | 21443 |
| human: reached Stage 3 | 40.8% | 39.7% to 41.9% | 20 of 20 | 21443 |
| human: reached Stage 4 | 31.4% | 29.6% to 32.3% | 20 of 20 | 21443 |
| human: median h to Stage 2 | 4.4 | 4.3 to 4.5 | 20 of 20 | 15604 |
| slime: reached Stage 2 | 96.7% | 91.1% to 100.0% | 20 of 20 | 834 |
| slime: reached Stage 3 | 84.5% | 76.2% to 95.2% | 20 of 20 | 834 |
| slime: reached Stage 4 | 35.5% | 21.4% to 43.7% | 20 of 20 | 834 |
| slime: median h to Stage 2 | 1.9 | 1.9 to 2.0 | 20 of 20 | 800 |
| mycelium: reached Stage 2 | 54.9% | 45.0% to 60.7% | 20 of 20 | 1151 |
| mycelium: reached Stage 3 | 52.9% | 45.0% to 60.7% | 20 of 20 | 1151 |
| mycelium: reached Stage 4 | 2.8% | 0.0% to 9.7% | 20 of 20 | 1151 |
| mycelium: median h to Stage 2 | 2.5 | 2.1 to 3.3 | 20 of 20 | 623 |
| human: progression vs race average | -31.6% | -36.6% to -26.1% | 20 of 20 | 21443 |
| slime: progression vs race average | +17.8% | +5.3% to +30.5% | 20 of 20 | 834 |
| mycelium: progression vs race average | +15.0% | +3.2% to +23.5% | 20 of 20 | 1151 |
| life: median h, all lives | 226.1 | 226.0 to 226.2 | 20 of 20 | 23428 |
| life: median h, lives that died | 116.3 | 101.7 to 149.4 | 20 of 20 | 3428 |
| life: share between 6 and 25 h | 1.8% | 1.2% to 2.2% | 20 of 20 | 23428 |
| life: share that died | 14.5% | 13.0% to 16.4% | 20 of 20 | 23428 |
| deaths: share of lives, combat | 1.5% | 1.0% to 2.1% | 20 of 20 | 23428 |
| deaths: share of lives, hazard | 12.9% | 11.6% to 14.5% | 20 of 20 | 23428 |
| where lives end: share in Stages 3 to 5 | 43.0% | 41.6% to 44.5% | 20 of 20 | 23428 |
| skills per life (median) | 10.0 | 10.0 to 10.0 | 20 of 20 | 23428 |
| imprints per life (median) | 4.0 | 4.0 to 4.0 | 20 of 20 | 23428 |
| lives per seed | 1170.0 | 1150.0 to 1196.2 | 20 of 20 | 23428 |

## Stage 2 against the Fighter median

A personality is within 50% when its median time to Stage 2 is at most 1.5 times the Fighter median in the same seed. "Within" needs the whole 90% range at or below 1.5; "outside" needs the whole range above 1.5; anything else is not clear.

| Personality | Reached Stage 2 | Median time vs Fighter [90% range] | Verdict |
|---|---|---|---|
| explorer | too few lives | | too few lives |
| crafter | 98.9% | 2.31× [2.09× to 2.48×] | outside 50% |
| peaceful | 57.6% | 4.04× [3.75× to 4.18×] | outside 50% |
| casual | 75.5% | 1.85× [1.69× to 2.00×] | outside 50% |

## Scorecard against the spec targets

A verdict comes from the 90% range across seeds: pass when the whole range is inside the target, fail when it is entirely outside, otherwise not clear. Stage 6, the apex and branches that need parties, settlements or factions are not testable yet.

| Target | Median [90% range] | Verdict |
|---|---|---|
| Life length: median about 12 h (within 25%) | 226.1 [226.0 to 226.2] | fail |
| Life length: most lives between 6 and 25 h | 1.8% [1.2% to 2.2%] | fail |
| Where lives end: most in Stages 3 to 5 | 43.0% [41.6% to 44.5%] | fail |
| Skills per life: 10 to 20 | 10.0 [10.0 to 10.0] | pass |
| Imprints per life: 1 to 2 | 4.0 [4.0 to 4.0] | fail |
| Race parity: human no more than 25% behind the average | -31.6% [-36.6% to -26.1%] | fail |
| Race parity: slime no more than 25% behind the average | +17.8% [+5.3% to +30.5%] | pass |
| Race parity: mycelium no more than 25% behind the average | +15.0% [+3.2% to +23.5%] | pass |

Stage 6, the apex and branches that need parties, settlements or factions are not testable yet and are not scored.
