# Peaceful pace: two trials (every bot Peaceful)

Each table compares one variant with "shipped" (the rules as shipped) on the same 20 seeds (1 to 20). Values are medians across seeds with the 90% range (5th to 95th percentile). An effect is called real only when the 90% range of the seed-by-seed difference does not cross zero. Differences in shares are in percentage points. The configs are the variants in `tools/rule_tests.py`.

## peaceful-moves-on

Change: Peaceful bots spend 1 steered step in 5 moving to another region.

| Metric | shipped | peaceful-moves-on | Difference | Lives (shipped / peaceful-moves-on) | Verdict |
|---|---|---|---|---|---|
| all: median life h | 192.9 [92.9 to 226.2] | 193.1 [93.3 to 226.3] | +0.2 [-0.0 to +0.5] | 20000 / 20000 | no clear effect |
| all: share of lives between 6 and 25 h | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 20000 / 20000 | no clear effect |
| all: share that died | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 20000 / 20000 | no clear effect |
| all: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 20000 / 20000 | no clear effect |
| all: share alive when the turning ended | 100.0% [100.0% to 100.0%] | 100.0% [100.0% to 100.0%] | +0.0 [+0.0 to +0.0] | 20000 / 20000 | no clear effect |
| fighter: median life h | | | | 0 / 0 | too few lives |
| fighter: share of lives between 6 and 25 h | | | | 0 / 0 | too few lives |
| fighter: share that died | | | | 0 / 0 | too few lives |
| fighter: share that passed at a shrine | | | | 0 / 0 | too few lives |
| fighter: share alive when the turning ended | | | | 0 / 0 | too few lives |
| explorer: median life h | | | | 0 / 0 | too few lives |
| explorer: share of lives between 6 and 25 h | | | | 0 / 0 | too few lives |
| explorer: share that died | | | | 0 / 0 | too few lives |
| explorer: share that passed at a shrine | | | | 0 / 0 | too few lives |
| explorer: share alive when the turning ended | | | | 0 / 0 | too few lives |
| crafter: median life h | | | | 0 / 0 | too few lives |
| crafter: share of lives between 6 and 25 h | | | | 0 / 0 | too few lives |
| crafter: share that died | | | | 0 / 0 | too few lives |
| crafter: share that passed at a shrine | | | | 0 / 0 | too few lives |
| crafter: share alive when the turning ended | | | | 0 / 0 | too few lives |
| peaceful: median life h | 192.9 [92.9 to 226.2] | 193.1 [93.3 to 226.3] | +0.2 [-0.0 to +0.5] | 20000 / 20000 | no clear effect |
| peaceful: share of lives between 6 and 25 h | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 20000 / 20000 | no clear effect |
| peaceful: share that died | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 20000 / 20000 | no clear effect |
| peaceful: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 20000 / 20000 | no clear effect |
| peaceful: share alive when the turning ended | 100.0% [100.0% to 100.0%] | 100.0% [100.0% to 100.0%] | +0.0 [+0.0 to +0.0] | 20000 / 20000 | no clear effect |
| casual: median life h | | | | 0 / 0 | too few lives |
| casual: share of lives between 6 and 25 h | | | | 0 / 0 | too few lives |
| casual: share that died | | | | 0 / 0 | too few lives |
| casual: share that passed at a shrine | | | | 0 / 0 | too few lives |
| casual: share alive when the turning ended | | | | 0 / 0 | too few lives |
| fighter: reached Stage 2 | | | | 0 / 0 | too few lives |
| fighter: median h to Stage 2 | | | | 0 / 0 | too few lives |
| explorer: reached Stage 2 | | | | 0 / 0 | too few lives |
| explorer: median h to Stage 2 | | | | 0 / 0 | too few lives |
| explorer: Stage 2 time as a multiple of Fighter | | | | 0 / 0 | too few lives |
| explorer aiming for enlightened: median h to Stage 2 | | | | 0 / 0 | too few lives |
| explorer aiming for noble: median h to Stage 2 | | | | 0 / 0 | too few lives |
| crafter: reached Stage 2 | | | | 0 / 0 | too few lives |
| crafter: median h to Stage 2 | | | | 0 / 0 | too few lives |
| crafter: Stage 2 time as a multiple of Fighter | | | | 0 / 0 | too few lives |
| crafter aiming for enlightened: median h to Stage 2 | | | | 0 / 0 | too few lives |
| crafter aiming for noble: median h to Stage 2 | | | | 0 / 0 | too few lives |
| peaceful: reached Stage 2 | 100.0% [100.0% to 100.0%] | 100.0% [100.0% to 100.0%] | +0.0 [+0.0 to +0.0] | 20000 / 20000 | no clear effect |
| peaceful: median h to Stage 2 | 5.4 [5.2 to 5.7] | 2.8 [2.7 to 2.9] | -2.5 [-2.8 to -2.4] | 20000 / 20000 | real decrease |
| peaceful: Stage 2 time as a multiple of Fighter | – | – | – | 20000 / 20000 | too few paired seeds |
| peaceful aiming for enlightened: median h to Stage 2 | 2.7 [2.5 to 2.8] | 2.7 [2.5 to 2.8] | +0.0 [-0.2 to +0.2] | 9985 / 9985 | no clear effect |
| peaceful aiming for noble: median h to Stage 2 | 10.0 [9.9 to 10.2] | 3.0 [2.8 to 3.1] | -7.1 [-7.3 to -6.8] | 10015 / 10015 | real decrease |
| casual: reached Stage 2 | | | | 0 / 0 | too few lives |
| casual: median h to Stage 2 | | | | 0 / 0 | too few lives |
| casual: Stage 2 time as a multiple of Fighter | | | | 0 / 0 | too few lives |
| casual aiming for enlightened: median h to Stage 2 | | | | 0 / 0 | too few lives |
| casual aiming for noble: median h to Stage 2 | | | | 0 / 0 | too few lives |
| all: share of lives ending in Stages 3 to 5 | 48.6% [48.1% to 49.5%] | 50.6% [49.8% to 51.6%] | +1.7 [+1.2 to +2.3] | 20000 / 20000 | real increase |
| all: reached Stage 3 | 48.6% [48.1% to 49.5%] | 50.6% [49.8% to 51.6%] | +1.7 [+1.2 to +2.3] | 20000 / 20000 | real increase |
| all: reached Stage 4 | 48.5% [47.8% to 49.4%] | 50.6% [49.8% to 51.6%] | +2.0 [+1.2 to +2.4] | 20000 / 20000 | real increase |
| all: reached Stage 5 | 25.9% [23.9% to 26.8%] | 29.2% [27.8% to 31.3%] | +3.7 [+1.8 to +4.9] | 20000 / 20000 | real increase |
| all: median imprints per life | 4.0 [4.0 to 4.0] | 4.0 [4.0 to 4.0] | +0.0 [+0.0 to +0.0] | 20000 / 20000 | no clear effect |
| all: median skills per life | 3.0 [3.0 to 3.0] | 5.0 [3.0 to 5.0] | +2.0 [+0.0 to +2.0] | 20000 / 20000 | no clear effect |
| lives per seed | 1000.0 [1000.0 to 1000.0] | 1000.0 [1000.0 to 1000.0] | +0.0 [+0.0 to +0.0] | 20000 / 20000 | no clear effect |

## work-tier-covers-words

Change: persuading, sparing and meditating also take the work tier and the harder-region bonus.

| Metric | shipped | work-tier-covers-words | Difference | Lives (shipped / work-tier-covers-words) | Verdict |
|---|---|---|---|---|---|
| all: median life h | 192.9 [92.9 to 226.2] | 192.8 [92.9 to 226.2] | -0.0 [-0.2 to +0.1] | 20000 / 20000 | no clear effect |
| all: share of lives between 6 and 25 h | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 20000 / 20000 | no clear effect |
| all: share that died | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 20000 / 20000 | no clear effect |
| all: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 20000 / 20000 | no clear effect |
| all: share alive when the turning ended | 100.0% [100.0% to 100.0%] | 100.0% [100.0% to 100.0%] | +0.0 [+0.0 to +0.0] | 20000 / 20000 | no clear effect |
| fighter: median life h | | | | 0 / 0 | too few lives |
| fighter: share of lives between 6 and 25 h | | | | 0 / 0 | too few lives |
| fighter: share that died | | | | 0 / 0 | too few lives |
| fighter: share that passed at a shrine | | | | 0 / 0 | too few lives |
| fighter: share alive when the turning ended | | | | 0 / 0 | too few lives |
| explorer: median life h | | | | 0 / 0 | too few lives |
| explorer: share of lives between 6 and 25 h | | | | 0 / 0 | too few lives |
| explorer: share that died | | | | 0 / 0 | too few lives |
| explorer: share that passed at a shrine | | | | 0 / 0 | too few lives |
| explorer: share alive when the turning ended | | | | 0 / 0 | too few lives |
| crafter: median life h | | | | 0 / 0 | too few lives |
| crafter: share of lives between 6 and 25 h | | | | 0 / 0 | too few lives |
| crafter: share that died | | | | 0 / 0 | too few lives |
| crafter: share that passed at a shrine | | | | 0 / 0 | too few lives |
| crafter: share alive when the turning ended | | | | 0 / 0 | too few lives |
| peaceful: median life h | 192.9 [92.9 to 226.2] | 192.8 [92.9 to 226.2] | -0.0 [-0.2 to +0.1] | 20000 / 20000 | no clear effect |
| peaceful: share of lives between 6 and 25 h | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 20000 / 20000 | no clear effect |
| peaceful: share that died | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 20000 / 20000 | no clear effect |
| peaceful: share that passed at a shrine | 0.0% [0.0% to 0.0%] | 0.0% [0.0% to 0.0%] | +0.0 [+0.0 to +0.0] | 20000 / 20000 | no clear effect |
| peaceful: share alive when the turning ended | 100.0% [100.0% to 100.0%] | 100.0% [100.0% to 100.0%] | +0.0 [+0.0 to +0.0] | 20000 / 20000 | no clear effect |
| casual: median life h | | | | 0 / 0 | too few lives |
| casual: share of lives between 6 and 25 h | | | | 0 / 0 | too few lives |
| casual: share that died | | | | 0 / 0 | too few lives |
| casual: share that passed at a shrine | | | | 0 / 0 | too few lives |
| casual: share alive when the turning ended | | | | 0 / 0 | too few lives |
| fighter: reached Stage 2 | | | | 0 / 0 | too few lives |
| fighter: median h to Stage 2 | | | | 0 / 0 | too few lives |
| explorer: reached Stage 2 | | | | 0 / 0 | too few lives |
| explorer: median h to Stage 2 | | | | 0 / 0 | too few lives |
| explorer: Stage 2 time as a multiple of Fighter | | | | 0 / 0 | too few lives |
| explorer aiming for enlightened: median h to Stage 2 | | | | 0 / 0 | too few lives |
| explorer aiming for noble: median h to Stage 2 | | | | 0 / 0 | too few lives |
| crafter: reached Stage 2 | | | | 0 / 0 | too few lives |
| crafter: median h to Stage 2 | | | | 0 / 0 | too few lives |
| crafter: Stage 2 time as a multiple of Fighter | | | | 0 / 0 | too few lives |
| crafter aiming for enlightened: median h to Stage 2 | | | | 0 / 0 | too few lives |
| crafter aiming for noble: median h to Stage 2 | | | | 0 / 0 | too few lives |
| peaceful: reached Stage 2 | 100.0% [100.0% to 100.0%] | 100.0% [100.0% to 100.0%] | +0.0 [+0.0 to +0.0] | 20000 / 20000 | no clear effect |
| peaceful: median h to Stage 2 | 5.4 [5.2 to 5.7] | 5.2 [4.9 to 5.5] | -0.2 [-0.5 to +0.2] | 20000 / 20000 | no clear effect |
| peaceful: Stage 2 time as a multiple of Fighter | – | – | – | 20000 / 20000 | too few paired seeds |
| peaceful aiming for enlightened: median h to Stage 2 | 2.7 [2.5 to 2.8] | 2.4 [2.3 to 2.5] | -0.3 [-0.4 to -0.2] | 9985 / 9985 | real decrease |
| peaceful aiming for noble: median h to Stage 2 | 10.0 [9.9 to 10.2] | 9.2 [9.2 to 9.3] | -0.8 [-1.0 to -0.7] | 10015 / 10015 | real decrease |
| casual: reached Stage 2 | | | | 0 / 0 | too few lives |
| casual: median h to Stage 2 | | | | 0 / 0 | too few lives |
| casual: Stage 2 time as a multiple of Fighter | | | | 0 / 0 | too few lives |
| casual aiming for enlightened: median h to Stage 2 | | | | 0 / 0 | too few lives |
| casual aiming for noble: median h to Stage 2 | | | | 0 / 0 | too few lives |
| all: share of lives ending in Stages 3 to 5 | 48.6% [48.1% to 49.5%] | 48.9% [48.4% to 49.6%] | +0.2 [-0.1 to +0.7] | 20000 / 20000 | no clear effect |
| all: reached Stage 3 | 48.6% [48.1% to 49.5%] | 48.9% [48.4% to 49.6%] | +0.2 [-0.1 to +0.7] | 20000 / 20000 | no clear effect |
| all: reached Stage 4 | 48.5% [47.8% to 49.4%] | 48.6% [48.0% to 49.5%] | +0.2 [-0.2 to +0.6] | 20000 / 20000 | no clear effect |
| all: reached Stage 5 | 25.9% [23.9% to 26.8%] | 26.4% [23.7% to 28.2%] | -0.1 [-2.5 to +3.5] | 20000 / 20000 | no clear effect |
| all: median imprints per life | 4.0 [4.0 to 4.0] | 4.0 [4.0 to 4.0] | +0.0 [+0.0 to +0.0] | 20000 / 20000 | no clear effect |
| all: median skills per life | 3.0 [3.0 to 3.0] | 3.0 [3.0 to 3.0] | +0.0 [+0.0 to +0.0] | 20000 / 20000 | no clear effect |
| lives per seed | 1000.0 [1000.0 to 1000.0] | 1000.0 [1000.0 to 1000.0] | +0.0 [+0.0 to +0.0] | 20000 / 20000 | no clear effect |
