# Soulbound Chronicles — Phase 1 simulator report

Seed **42** · **100** bots · **90** simulated days · 144 lives: 44 ended in a death, 100 were still alive when the turning closed (a peaceful passing: distilled like any other life, with no death imprint)

Bot mix (the spec's 25/15/15 shares renormalised): 45 fighter, 27 explorer, 28 casual. Schedules: 47 regular, 25 hardcore, 28 casual.
Content: 3 races, 21 skills, 20 creatures in 5 families, 6 regions.
31 of 52 evolution forms need systems Phase 1 does not simulate (armies, factions, oaths, Mythic foes), so those branches stay locked.

## Time to each stage

Play hours since birth. Spec target is the Numbers tab's playtime column; a row passes when the median is within ±25% of it (needs at least 10 lives that got there).

| Stage | Target (h) | Lives reaching | p25 | Median | p75 | Median day | Verdict |
|---|---|---|---|---|---|---|---|
| Stage 2 | 3–4 | 123 | 4.2 | 5.2 | 13.5 | 1.9 | SLOW |
| Stage 3 | ~6 | 122 | 7.1 | 19.2 | 22.3 | 3.9 | SLOW |
| Stage 4 | ~8 | 83 | 8.8 | 14.8 | 25.3 | 4.4 | SLOW |
| Stage 5 | ~17 | 81 | 14.6 | 20.4 | 43.6 | 6.6 | PASS |
| Stage 6 | ~25 | 0 | – | – | – | – | NOT REACHED |
| Apex (Stage 7) | ~70 | 0 | – | – | – | – | NOT REACHED |

The spec's targets describe a dedicated player, so the Fighter row below is the closest comparison; Explorers and Casuals spend less of each hour fighting (or less of each day playing).

By personality (median play hours to reach each stage):

| Personality | Lives | Stage 2 | Stage 3 | Stage 4 | Stage 5 | Stage 6 |
|---|---|---|---|---|---|---|
| fighter | 88 | 4.3 | 7.2 | 9.7 | 15.6 | – |
| explorer | 28 | 13.2 | 21.3 | 26.4 | 46.5 | – |
| casual | 28 | 14.1 | 23.3 | – | – | – |

## How far lives get

Highest stage reached when the life ended, whether by death or by the turning closing. The two are kept apart because a life cut off by the calendar says less about danger than one that ended in a fight.

| Stage | Died | Turning ended | All lives | Share of all |
|---|---|---|---|---|
| 1 | 13 | 8 | 21 | 14.6% |
| 2 | 0 | 1 | 1 | 0.7% |
| 3 | 8 | 31 | 39 | 27.1% |
| 4 | 2 | 0 | 2 | 1.4% |
| 5 | 21 | 60 | 81 | 56.3% |
| 6 | 0 | 0 | 0 | 0.0% |
| 7 | 0 | 0 | 0 | 0.0% |

Lives that ended between stages 3 and 5: **122 of 144 (84.7%)**; counting only deaths, 31 of 44 (70.5%). Spec target: most.
Life length, all lives: median 164.5 play hours (p90 435.0), median 89.2 calendar days. Lives that died: median 83.8 play hours. Median final life level 103 (cap 124), highest 124.
128 lives ran more than twice their current form's gate past it. A form whose deed is locked keeps leveling (the spec allows waiting), so a life stuck at stage 5 behind a Stage 6 deed no bot can do piles up levels, and with them Essence.
Lives per bot: mean 1.4. Falls: 58, revived by an ally: 14 (24.1%), souls let go straight away: 12.

Final stage by personality (all lives):

| Personality | Ended | Median stage | Median level | Median play h |
|---|---|---|---|---|
| fighter | 88 | 5 | 124 | 164.5 |
| explorer | 28 | 5 | 105 | 227.6 |
| casual | 28 | 3 | 46 | 92.6 |

Causes of death (top 8):

- died to death_knight: 15
- died to magma_titan: 12
- died to dire_boar: 7
- died to winter_fae_knight: 5
- died to banshee: 2
- died to fae_trickster: 2
- died to tide_elemental: 1
- turning ended while alive: 100

## Skills unlocked per life

Per life (catalog skills + race skills): mean 15.6, median 17.0, p10 11.0, p90 20.0, max 21. Catalog skills alone: median 12.0. Spec target: 10–20 per typical life, from a catalog of 200+.
The starter catalog has only 21 skills, so the upper range is out of reach by construction.

| Personality | Lives | Median skills | Mean |
|---|---|---|---|
| fighter | 88 | 19.0 | 16.1 |
| explorer | 28 | 17.0 | 16.9 |
| casual | 28 | 13.0 | 12.6 |

Share of lives that earned each skill (spec telemetry: over 80% is too easy, under 1% too obscure):

| Skill | Lives | Share |
|---|---|---|
| Ember Touch (#1) | 122 | 84.7% ⚠ too easy |
| Frost Grip (#2) | 13 | 9.0% |
| Static Palm (#3) | 0 | 0.0% ⚠ too obscure |
| Stone Skin (#4) | 142 | 98.6% ⚠ too easy |
| Shadow Meld (#6) | 6 | 4.2% |
| Light Flare (#7) | 70 | 48.6% |
| Power Strike (#8) | 124 | 86.1% ⚠ too easy |
| Steady Aim (#10) | 55 | 38.2% |
| Parry (#11) | 133 | 92.4% ⚠ too easy |
| Battle Cry (#19) | 140 | 97.2% ⚠ too easy |
| Fire Resistance (#24) | 118 | 81.9% ⚠ too easy |
| Cold Resistance (#25) | 128 | 88.9% ⚠ too easy |
| Pain Tolerance (#27) | 133 | 92.4% ⚠ too easy |
| Fear Resistance (#28) | 85 | 59.0% |
| Endurance (#35) | 65 | 45.1% |
| Danger Sense (#42) | 104 | 72.2% |
| Scent Tracking (#46) | 131 | 91.0% ⚠ too easy |
| Flame Burst (#81) | 0 | 0.0% ⚠ too obscure |
| Searing Lance (#82) | 57 | 39.6% |
| Ember Trail (#83) | 0 | 0.0% ⚠ too obscure |
| Devourer (#137) | 13 | 9.0% |

## Soul Essence

Essence earned per life (died and turning-ended together): mean 1295.1, median 1469.5, p90 1978.4, max 2910.4. Total across the run: 186488.
Death imprints (free): 44. Imprints bought per life: mean 5.1, median 6. Spec target: one or two meaningful imprints per life.
Final soul depth: mean 1.7, max 5. A life near stage 4 / level ~35 should earn about 400 Essence; the sim's median stage-4 life earned 463.4.

| Personality | Ended | Median Essence | Mean Essence |
|---|---|---|---|
| fighter | 88 | 1797.1 | 1432.6 |
| explorer | 28 | 1495.8 | 1556.4 |
| casual | 28 | 596.0 | 601.3 |

Rebirth draw (all lives):

- Human: 121 lives (84.0%)
- Slime: 13 lives (9.0%)
- Mycelium: 10 lives (6.9%)

## Race parity (PvE)

Progression speed = life levels gained per play hour, over all lives of the race. Spec target: no race more than 25% behind the average.

| Race | Lives | Levels per play hour | vs average |
|---|---|---|---|
| Human | 121 | 0.45 | -11.5% |
| Mycelium | 10 | 0.47 | -6.5% |
| Slime | 13 | 0.60 | 18.0% |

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
| Pacing — where lives end | most between stages 3 and 5 | 84.7% | PASS |
| Races (PvE) | none >25% behind average | all within 25% | PASS |
| Skills per life | 10–20 | median 17.0 | PASS |
| Imprints per life | 1–2 | median 6 | FAIL |
| Time to kill | Numbers tab | see table above | PASS |
| Griefing, economy, settlements, tuner, API cost | — | not simulated until later phases | n/a |

A miss names its cause in the tables above. Constants the spec does not give live under `assumed` in `data/config.json`; nothing was tuned to make a row pass except as the README's calibration note says.
