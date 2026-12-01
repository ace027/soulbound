# Soulbound Chronicles — Phase 1 simulator report

Seed **42** · **100** bots · **90** simulated days · 125 lives: 25 ended in a death, 100 were still alive when the turning closed (a peaceful passing: distilled like any other life, with no death imprint)

Bot mix (the spec's 25/15/15/10/15 shares renormalised): 31 fighter, 19 explorer, 19 crafter, 12 peaceful, 19 casual. Schedules: 54 regular, 16 hardcore, 30 casual.
Content: 3 races, 21 skills, 20 creatures in 5 families, 6 regions.
45 of 70 evolution forms need systems Phase 1 does not simulate (armies, factions, oaths, Mythic foes), so those branches stay locked.

## Time to each stage

Play hours since birth. Spec target is the Numbers tab's playtime column; a row passes when the median is within ±25% of it (needs at least 10 lives that got there).

| Stage | Target (h) | Lives reaching | p25 | Median | p75 | Median day | Verdict |
|---|---|---|---|---|---|---|---|
| Stage 2 | 3–4 | 107 | 2.6 | 5.0 | 20.2 | 2.5 | SLOW |
| Stage 3 | ~6 | 67 | 4.8 | 10.9 | 26.3 | 5.3 | SLOW |
| Stage 4 | ~8 | 44 | 14.5 | 25.5 | 53.6 | 7.2 | SLOW |
| Stage 5 | ~17 | 30 | 13.9 | 20.9 | 47.7 | 6.6 | PASS |
| Stage 6 | ~25 | 0 | – | – | – | – | NOT REACHED |
| Apex (Stage 7) | ~70 | 0 | – | – | – | – | NOT REACHED |

The spec's targets describe a dedicated player, so the Fighter row below is the closest comparison; Explorers and Casuals spend less of each hour fighting (or less of each day playing).

By personality (median play hours to reach each stage):

| Personality | Lives | Stage 2 | Stage 3 | Stage 4 | Stage 5 | Stage 6 |
|---|---|---|---|---|---|---|
| fighter | 53 | 3.3 | 5.0 | 15.3 | 19.1 | – |
| explorer | 21 | 88.3 | 75.1 | 75.7 | 87.0 | – |
| crafter | 19 | 4.3 | 8.4 | 51.6 | – | – |
| peaceful | 12 | 37.9 | 118.1 | 59.6 | – | – |
| casual | 20 | 4.7 | 17.6 | 22.1 | – | – |

## How far lives get

Highest stage reached when the life ended, whether by death or by the turning closing. The two are kept apart because a life cut off by the calendar says less about danger than one that ended in a fight.

| Stage | Died | Turning ended | All lives | Share of all |
|---|---|---|---|---|
| 1 | 5 | 13 | 18 | 14.4% |
| 2 | 9 | 31 | 40 | 32.0% |
| 3 | 3 | 20 | 23 | 18.4% |
| 4 | 1 | 13 | 14 | 11.2% |
| 5 | 7 | 23 | 30 | 24.0% |
| 6 | 0 | 0 | 0 | 0.0% |
| 7 | 0 | 0 | 0 | 0.0% |

Lives that ended between stages 3 and 5: **67 of 125 (53.6%)**; counting only deaths, 11 of 25 (44.0%). Spec target: most.
Life length, all lives: median 206.1 play hours (p90 288.0), median 89.3 calendar days. Lives that died: median 141.6 play hours. Median final life level 69 (cap 124), highest 124.
103 lives ran more than twice their current form's gate past it. A form whose deed is locked keeps leveling (the spec allows waiting), so a life stuck at stage 5 behind a Stage 6 deed no bot can do piles up levels, and with them Essence.
Lives per bot: mean 1.3. Falls: 34, revived by an ally: 9 (26.5%), souls let go straight away: 12.

Final stage by personality (all lives):

| Personality | Ended | Median stage | Median level | Median play h |
|---|---|---|---|---|
| fighter | 53 | 3 | 124 | 204.7 |
| explorer | 21 | 2 | 86 | 227.7 |
| crafter | 19 | 2 | 42 | 227.5 |
| peaceful | 12 | 2 | 29 | 159.3 |
| casual | 20 | 3 | 63 | 91.9 |

Causes of death (top 8):

- died to death_knight: 7
- died to winter_fae_knight: 6
- died to magma_titan: 6
- died to banshee: 3
- died to cave_bear: 2
- died to poltergeist: 1
- turning ended while alive: 100

## By race

Every life, by the race it was born as. `n` is the number of lives, so read a rate with its n beside it. Reaching a stage means evolving into a form of that stage; Stage 1 is every life.

Guarantee: at least 30 lives per race. 41 extra top-up bots ran (their first life is forced to the short race; they are in this table only, not in the tables above or below). Lives from top-up bots are counted in n.

| Race | Lives (n) | of which top-up | Died | Turning ended | Stage 2 | Stage 3 | Stage 4 | Stage 5 | Stage 6 | Apex | Median play h to Stage 2 | to Stage 3 | to Stage 4 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| human | 109 | 3 | 20 | 89 | 97 (89%) | 59 (54%) | 46 (42%) | 33 (30%) | 0 (0%) | 0 (0%) | 5.4 | 11.9 | 25.5 |
| slime | 34 | 25 | 9 | 25 | 32 (94%) | 20 (59%) | 0 (0%) | 0 (0%) | 0 (0%) | 0 (0%) | 2.0 | 9.9 | – |
| mycelium | 39 | 29 | 12 | 27 | 26 (67%) | 26 (67%) | 8 (21%) | 0 (0%) | 0 (0%) | 0 (0%) | 2.3 | 4.0 | 9.4 |

## Skills unlocked per life

Per life (catalog skills + race skills): mean 11.8, median 12.0, p10 5.4, p90 16.0, max 19. Catalog skills alone: median 9.0. Spec target: 10–20 per typical life, from a catalog of 200+.
The starter catalog has only 21 skills, so the upper range is out of reach by construction.

| Personality | Lives | Median skills | Mean |
|---|---|---|---|
| fighter | 53 | 14.0 | 13.9 |
| explorer | 21 | 11.0 | 13.0 |
| crafter | 19 | 11.0 | 11.1 |
| peaceful | 12 | 3.0 | 3.0 |
| casual | 20 | 11.5 | 10.7 |

Share of lives that earned each skill (spec telemetry: over 80% is too easy, under 1% too obscure):

| Skill | Lives | Share |
|---|---|---|
| Ember Touch (#1) | 8 | 6.4% |
| Frost Grip (#2) | 8 | 6.4% |
| Static Palm (#3) | 0 | 0.0% ⚠ too obscure |
| Stone Skin (#4) | 111 | 88.8% ⚠ too easy |
| Shadow Meld (#6) | 7 | 5.6% |
| Light Flare (#7) | 8 | 6.4% |
| Power Strike (#8) | 92 | 73.6% |
| Steady Aim (#10) | 58 | 46.4% |
| Parry (#11) | 112 | 89.6% ⚠ too easy |
| Battle Cry (#19) | 113 | 90.4% ⚠ too easy |
| Fire Resistance (#24) | 93 | 74.4% |
| Cold Resistance (#25) | 96 | 76.8% |
| Pain Tolerance (#27) | 102 | 81.6% ⚠ too easy |
| Fear Resistance (#28) | 46 | 36.8% |
| Endurance (#35) | 49 | 39.2% |
| Danger Sense (#42) | 60 | 48.0% |
| Scent Tracking (#46) | 120 | 96.0% ⚠ too easy |
| Flame Burst (#81) | 0 | 0.0% ⚠ too obscure |
| Searing Lance (#82) | 2 | 1.6% |
| Ember Trail (#83) | 0 | 0.0% ⚠ too obscure |
| Devourer (#137) | 9 | 7.2% |

## Soul Essence

Essence earned per life (died and turning-ended together): mean 607.0, median 547.7, p90 988.6, max 1001.9. Total across the run: 75871.
Death imprints (free): 25. Imprints bought per life: mean 4.0, median 4. Spec target: one or two meaningful imprints per life.
Final soul depth: mean 0.5, max 2. A life near stage 4 / level ~35 should earn about 400 Essence; the sim's median stage-4 life earned 521.1.

| Personality | Ended | Median Essence | Mean Essence |
|---|---|---|---|
| fighter | 53 | 973.4 | 793.1 |
| explorer | 21 | 693.2 | 660.3 |
| crafter | 19 | 356.1 | 418.6 |
| peaceful | 12 | 238.7 | 230.7 |
| casual | 20 | 512.9 | 462.4 |

Rebirth draw (all lives):

- Human: 106 lives (84.8%)
- Mycelium: 10 lives (8.0%)
- Slime: 9 lives (7.2%)

## Race parity (PvE)

Progression speed = life levels gained per play hour, over all lives of the race. Spec target: no race more than 25% behind the average.

| Race | Lives | Levels per play hour | vs average |
|---|---|---|---|
| Human | 106 | 0.37 | -35.0% ⚠ more than 25% behind |
| Mycelium | 10 | 0.52 | -8.0% |
| Slime | 9 | 0.81 | 43.0% |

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
| Pacing — where lives end | most between stages 3 and 5 | 53.6% | PASS |
| Races (PvE) | none >25% behind average | at least one race behind | FAIL |
| Skills per life | 10–20 | median 12.0 | PASS |
| Imprints per life | 1–2 | median 4 | FAIL |
| Time to kill | Numbers tab | see table above | PASS |
| Griefing, economy, settlements, tuner, API cost | — | not simulated until later phases | n/a |

A miss names its cause in the tables above. Constants the spec does not give live under `assumed` in `data/config.json`; nothing was tuned to make a row pass except as the README's calibration note says.
