# Soulbound Chronicles — Phase 1 simulator report

Seed **42** · **100** bots · **90** simulated days · 150 lives (50 ended, 100 still alive at the end)

Bot mix (the spec's 25/15/15 shares renormalised): 45 fighter, 27 explorer, 28 casual. Schedules: 47 regular, 25 hardcore, 28 casual.
Content: 3 races, 21 skills, 20 creatures in 5 families, 6 regions.
31 of 52 evolution forms need systems Phase 1 does not simulate (armies, factions, oaths, Mythic foes), so those branches stay locked.

## Time to each stage

Play hours since birth. Spec target is the Numbers tab's playtime column; a row passes when the median is within ±25% of it (needs at least 10 lives that got there).

| Stage | Target (h) | Lives reaching | p25 | Median | p75 | Median day | Verdict |
|---|---|---|---|---|---|---|---|
| Stage 2 | 3–4 | 119 | 4.3 | 5.2 | 13.6 | 2.2 | SLOW |
| Stage 3 | ~6 | 117 | 7.2 | 20.1 | 22.3 | 5.4 | SLOW |
| Stage 4 | ~8 | 81 | 9.0 | 15.0 | 25.0 | 4.4 | SLOW |
| Stage 5 | ~17 | 79 | 14.7 | 20.7 | 44.2 | 6.9 | PASS |
| Stage 6 | ~25 | 0 | – | – | – | – | NOT REACHED |
| Apex (Stage 7) | ~70 | 0 | – | – | – | – | NOT REACHED |

The spec's targets describe a dedicated player, so the Fighter row below is the closest comparison; Explorers and Casuals spend less of each hour fighting (or less of each day playing).

By personality (median play hours to reach each stage):

| Personality | Lives | Stage 2 | Stage 3 | Stage 4 | Stage 5 | Stage 6 |
|---|---|---|---|---|---|---|
| fighter | 94 | 4.3 | 7.4 | 9.9 | 15.8 | – |
| explorer | 28 | 13.2 | 21.3 | 26.4 | 46.5 | – |
| casual | 28 | 14.1 | 23.3 | – | – | – |

## How far lives get

Highest stage reached when the life ended (or when the turning closed, for lives still going).

| Stage | Ended lives | Share | Still alive at end |
|---|---|---|---|
| 1 | 20 | 40.0% | 11 |
| 2 | 0 | 0.0% | 2 |
| 3 | 3 | 6.0% | 33 |
| 4 | 2 | 4.0% | 0 |
| 5 | 25 | 50.0% | 54 |
| 6 | 0 | 0.0% | 0 |
| 7 | 0 | 0.0% | 0 |

Ended lives that stopped between stages 3 and 5: **30 of 50 (60.0%)** — spec target: most.
Ended-life length: median 114.7 play hours (p90 440.2), median 26.7 calendar days. Median final life level 112.
Lives per bot: mean 1.5. Falls: 67, revived by an ally: 17 (25.4%), souls let go straight away: 27.

Final stage by personality (ended lives):

| Personality | Ended | Median stage | Median level | Median play h |
|---|---|---|---|---|
| fighter | 49 | 4 | 111 | 113.1 |
| explorer | 1 | 5 | 112 | 319.4 |
| casual | 0 | – | – | – |

Causes of death (top 8):

- died to magma_titan: 13
- died to death_knight: 11
- died to dire_boar: 10
- died to winter_fae_knight: 9
- died to banshee: 4
- died to tide_elemental: 1
- died to goblin_raider: 1
- died to fae_trickster: 1

## Skills unlocked per life

Per life (catalog skills + race skills): mean 15.3, median 17.0, p10 6.9, p90 20.0, max 21. Catalog skills alone: median 12.0. Spec target: 10–20 per typical life, from a catalog of 200+.
The starter catalog has only 21 skills, so the upper range is out of reach by construction.

| Personality | Lives | Median skills | Mean |
|---|---|---|---|
| fighter | 94 | 19.0 | 15.7 |
| explorer | 28 | 17.0 | 17.0 |
| casual | 28 | 13.0 | 12.6 |

Share of lives that earned each skill (spec telemetry: over 80% is too easy, under 1% too obscure):

| Skill | Lives | Share |
|---|---|---|
| Ember Touch (#1) | 131 | 87.3% ⚠ too easy |
| Frost Grip (#2) | 12 | 8.0% |
| Static Palm (#3) | 0 | 0.0% ⚠ too obscure |
| Stone Skin (#4) | 146 | 97.3% ⚠ too easy |
| Shadow Meld (#6) | 8 | 5.3% |
| Light Flare (#7) | 80 | 53.3% |
| Power Strike (#8) | 134 | 89.3% ⚠ too easy |
| Steady Aim (#10) | 55 | 36.7% |
| Parry (#11) | 136 | 90.7% ⚠ too easy |
| Battle Cry (#19) | 143 | 95.3% ⚠ too easy |
| Fire Resistance (#24) | 129 | 86.0% ⚠ too easy |
| Cold Resistance (#25) | 127 | 84.7% ⚠ too easy |
| Pain Tolerance (#27) | 134 | 89.3% ⚠ too easy |
| Fear Resistance (#28) | 101 | 67.3% |
| Endurance (#35) | 71 | 47.3% |
| Danger Sense (#42) | 104 | 69.3% |
| Scent Tracking (#46) | 133 | 88.7% ⚠ too easy |
| Flame Burst (#81) | 0 | 0.0% ⚠ too obscure |
| Searing Lance (#82) | 81 | 54.0% |
| Ember Trail (#83) | 0 | 0.0% ⚠ too obscure |
| Devourer (#137) | 14 | 9.3% |

## Soul Essence

Essence earned per ended life: mean 1695.4, median 1823.4, p90 4345.3, max 4776.7. Total across the run: 84770.
Imprints bought per ended life: mean 5.4, median 5. Spec target: one or two meaningful imprints per life.
Final soul depth: mean 0.7, max 5. A life near stage 4 / level ~35 should earn about 400 Essence; the sim's median stage-4 life earned 463.4.

| Personality | Ended | Median Essence | Mean Essence |
|---|---|---|---|
| fighter | 49 | 1887.3 | 1694.1 |
| explorer | 1 | 1759.6 | 1759.6 |
| casual | 0 | – | – |

Rebirth draw (all lives):

- Human: 118 lives (78.7%)
- Slime: 16 lives (10.7%)
- Mycelium: 16 lives (10.7%)

## Race parity (PvE)

Progression speed = life levels gained per play hour, over all lives of the race. Spec target: no race more than 25% behind the average.

| Race | Lives | Levels per play hour | vs average |
|---|---|---|---|
| Human | 118 | 0.59 | 9.8% |
| Mycelium | 16 | 0.41 | -23.2% |
| Slime | 16 | 0.61 | 13.4% |

## Time-to-kill check (Numbers tab targets)

Solo reference fighter (Ember Touch / basic attack mix) against one creature of the tier at equal level, scaled by the party size the target assumes. Level 10.

| Fight | Party | Target (s) | Simulated (s) | Verdict |
|---|---|---|---|---|
| lesser (lesser) | 1 | 2–3 | 1.7 | PASS |
| common (even) | 1 | 10–15 | 9.8 | PASS |
| elite (elite) | 1 | 30–45 | 32.0 | PASS |
| champion (champion) | 3 | 90–90 | 90.7 | PASS |
| calamity (calamity) | 5 | 360–600 | 500.0 | PASS |

## Scorecard against the spec's pass/fail targets

| Area | Target | Result | Verdict |
|---|---|---|---|
| Pacing — apex | ~70 h of play | no bot reached the apex | FAIL |
| Pacing — early stages | stages 2–6 within ±25% of the table | see table above | FAIL |
| Pacing — where lives end | most between stages 3 and 5 | 60.0% | PASS |
| Races (PvE) | none >25% behind average | all within 25% | PASS |
| Skills per life | 10–20 | median 17.0 | PASS |
| Imprints per life | 1–2 | median 5 | FAIL |
| Time to kill | Numbers tab | see table above | PASS |
| Griefing, economy, settlements, tuner, API cost | — | not simulated until later phases | n/a |

A miss names its cause in the tables above. Constants the spec does not give live under `assumed` in `data/config.json`; nothing was tuned to make a row pass except as the README's calibration note says.
