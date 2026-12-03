# Soulbound Chronicles — Phase 1 simulator report

Seed **42** · **100** bots · **90** simulated days · 116 lives: 16 ended in a death, 100 were still alive when the turning closed (a peaceful passing: distilled like any other life, with no death imprint)

Bot mix (the spec's 25/15/15/10/15 shares renormalised): 31 fighter, 19 explorer, 19 crafter, 12 peaceful, 19 casual. Schedules: 54 regular, 16 hardcore, 30 casual.
Content: 3 races, 21 skills, 23 creatures in 5 families, 40 regions.
45 of 70 evolution forms need systems Phase 1 does not simulate (armies, factions, oaths, Mythic foes), so those branches stay locked.

## Share of all lives that reached each stage by 5, 10, 20 and 40 play hours

Every life is in the denominator, including lives that never evolved, so a slow or stuck group shows as a low share and not as a hole in the table. Play hours since birth. The Target column is the Numbers tab's playtime for the stage.

| Stage | Target (h) | by 5 h | by 10 h | by 20 h | by 40 h | Ever (of 116) |
|---|---|---|---|---|---|---|
| Stage 2 | 3–4 | 37% | 55% | 67% | 69% | 82 (71%) |
| Stage 3 | ~6 | 17% | 29% | 39% | 44% | 55 (47%) |
| Stage 4 | ~8 | 1% | 3% | 7% | 12% | 35 (30%) |
| Stage 5 | ~17 | 0% | 1% | 5% | 9% | 26 (22%) |
| Stage 6 | ~25 | 0% | 0% | 0% | 0% | 0 (0%) |
| Apex (Stage 7) | ~70 | 0% | 0% | 0% | 0% | 0 (0%) |

Lives that ended before each cutoff: 0 of 116 before 5 h, 1 of 116 before 10 h, 4 of 116 before 20 h, 6 of 116 before 40 h (lives that ended, by death or by the turning closing, before that many play hours). Such a life could not have reached a stage after it ended, so a low 40-hour share is partly a short-life effect, not only slow pacing.

The same, by personality. Stage 2 is the first evolution, so it is the cleanest pacing comparison across playstyles. The median is over the lives that got there; the shares have every life in the denominator.

| Personality | Lives | Stage 2 by 5 h | by 10 h | by 20 h | by 40 h | Ever | Median h to Stage 2 (those who got there) | vs Fighter |
|---|---|---|---|---|---|---|---|---|
| fighter | 46 | 61% | 87% | 93% | 93% | 43 (93%) | 3.4 | – |
| explorer | 20 | 5% | 5% | 5% | 10% | 2 (10%) | 17.4 | 5.2× (outside 50%) |
| crafter | 19 | 42% | 68% | 100% | 100% | 19 (100%) | 5.4 | 1.6× (outside 50%) |
| peaceful | 12 | 0% | 0% | 0% | 0% | 2 (17%) | 42.7 | 12.7× (outside 50%) |
| casual | 19 | 32% | 53% | 79% | 84% | 16 (84%) | 7.4 | 2.2× (outside 50%) |

"Within 50%" means a personality's median time to Stage 2 is at most 1.5 times the Fighter median. A personality that mostly never reaches Stage 2 can still show a fast median among the few that do, so read it with the Ever column.

Median play hours to reach each later stage, over the lives that got there (selection effect: slow lives drop out):

| Personality | Lives | Stage 2 | Stage 3 | Stage 4 | Stage 5 | Stage 6 |
|---|---|---|---|---|---|---|
| fighter | 46 | 3.4 | 4.5 | 47.2 | 51.0 | – |
| explorer | 20 | 17.4 | 19.3 | 37.2 | 41.4 | – |
| crafter | 19 | 5.4 | 16.1 | 44.4 | 75.4 | – |
| peaceful | 12 | 42.7 | – | – | – | – |
| casual | 19 | 7.4 | 12.1 | 42.0 | – | – |

## Where the XP comes from

XP per play hour by what the bot was doing, over every life of each personality (the XP is event XP plus creature XP for hunts; the hours are play hours spent on that action, including the wait after a fall). `stale` is the share of affinity events whose context had already been seen at least 3 times (novelty 0.25 or less).

| Personality | All actions | brew | craft | explore | gather | heal | hunt | meditate | perform | persuade | rest | scout | spare | tame | tend | trade | travel | stale |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| fighter | 16028 | – | 1908 (2%) | 4310 (6%) | – | 2406 (2%) | 31138 (50%) | 438 (6%) | – | 1154 (0%) | 0 (22%) | 1281 (0%) | 2128 (2%) | 1250 (2%) | 419 (0%) | 235 (0%) | 770 (7%) | 40% |
| explorer | 2286 | – | 1559 (2%) | 1901 (14%) | 450 (3%) | 2117 (2%) | 15105 (10%) | 130 (23%) | – | 811 (8%) | 0 (4%) | 2025 (6%) | 799 (9%) | 1694 (1%) | – | 109 (11%) | 809 (6%) | 66% |
| crafter | 1350 | 664 (8%) | 383 (28%) | 3422 (3%) | 205 (7%) | 1350 (2%) | 11590 (7%) | 187 (8%) | 1036 (3%) | 2493 (2%) | 0 (2%) | – | 1572 (2%) | – | 430 (7%) | 223 (13%) | 896 (7%) | 70% |
| peaceful | 519 | – | 1061 (2%) | 3100 (3%) | 218 (4%) | 1147 (4%) | – | 77 (31%) | 833 (4%) | 678 (11%) | 0 (0%) | 1731 (4%) | 513 (13%) | 787 (2%) | 468 (5%) | 112 (15%) | 1479 (3%) | 77% |
| casual | 2716 | 2013 (1%) | 1467 (6%) | 5225 (7%) | 589 (3%) | 1786 (7%) | 10010 (16%) | 214 (25%) | 1800 (3%) | 1213 (3%) | 0 (4%) | 2294 (3%) | 1473 (8%) | 1895 (1%) | 1458 (1%) | 203 (5%) | 1342 (7%) | 48% |

Each cell is XP per hour of that action, with the share of the personality's play time in brackets.

## How far lives get

Highest stage reached when the life ended, whether by death or by the turning closing. The two are kept apart because a life cut off by the calendar says less about danger than one that ended in a fight.

| Stage | Died | Turning ended | All lives | Share of all |
|---|---|---|---|---|
| 1 | 3 | 31 | 34 | 29.3% |
| 2 | 3 | 24 | 27 | 23.3% |
| 3 | 4 | 16 | 20 | 17.2% |
| 4 | 0 | 9 | 9 | 7.8% |
| 5 | 6 | 20 | 26 | 22.4% |
| 6 | 0 | 0 | 0 | 0.0% |
| 7 | 0 | 0 | 0 | 0.0% |

Lives that ended between stages 3 and 5: **55 of 116 (47.4%)**; counting only deaths, 10 of 16 (62.5%). Spec target: most.
Life length, all lives: median 226.0 play hours (p90 483.5), median 89.5 calendar days. Lives that died: median 114.2 play hours. Median final life level 64 (cap 124), highest 124.
99 lives ran more than twice their current form's gate past it. A form whose deed is locked keeps leveling (the spec allows waiting), so a life stuck at stage 5 behind a Stage 6 deed no bot can do piles up levels, and with them Essence.
Lives per bot: mean 1.2. Falls: 24, revived by an ally: 8 (33.3%), souls let go straight away: 8.

Final stage by personality (all lives):

| Personality | Ended | Median stage | Median level | Median play h |
|---|---|---|---|---|
| fighter | 46 | 5 | 124 | 225.8 |
| explorer | 20 | 1 | 48 | 227.4 |
| crafter | 19 | 2 | 44 | 227.5 |
| peaceful | 12 | 1 | 25 | 159.4 |
| casual | 19 | 3 | 61 | 92.5 |

Causes of death (top 8):

- died to hazard: 16
- turning ended while alive: 100

Deaths from environmental hazards (outdoor activity, per the Numbers tab), by personality:

| Personality | Lives | Died to a hazard | Share of lives | Other deaths |
|---|---|---|---|---|
| fighter | 46 | 15 | 32.6% | 0 |
| explorer | 20 | 1 | 5.0% | 0 |
| crafter | 19 | 0 | 0.0% | 0 |
| peaceful | 12 | 0 | 0.0% | 0 |
| casual | 19 | 0 | 0.0% | 0 |

## By race

Every life, by the race it was born as. `n` is the number of lives, so read a rate with its n beside it. Reaching a stage means evolving into a form of that stage; Stage 1 is every life.

Guarantee: at least 30 lives per race. 50 extra top-up bots ran (their first life is forced to the short race; they are in this table only, not in the tables above or below). Lives from top-up bots are counted in n.

| Race | Lives (n) | of which top-up | Died | Turning ended | Stage 2 | Stage 3 | Stage 4 | Stage 5 | Stage 6 | Apex | Median play h to Stage 2 | to Stage 3 | to Stage 4 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| human | 107 | 1 | 11 | 96 | 76 (71%) | 49 (46%) | 35 (33%) | 27 (25%) | 0 (0%) | 0 (0%) | 5.0 | 7.3 | 43.4 |
| slime | 35 | 34 | 1 | 34 | 33 (94%) | 19 (54%) | 8 (23%) | 0 (0%) | 0 (0%) | 0 (0%) | 2.4 | 14.5 | 165.9 |
| mycelium | 32 | 23 | 12 | 20 | 24 (75%) | 24 (75%) | 2 (6%) | 0 (0%) | 0 (0%) | 0 (0%) | 3.7 | 4.9 | 12.5 |

## Skills unlocked per life

Per life (catalog skills + race skills): mean 10.6, median 10.0, p10 4.0, p90 16.0, max 17. Catalog skills alone: median 8.0. Spec target: 10–20 per typical life, from a catalog of 200+.
The starter catalog has only 21 skills, so the upper range is out of reach by construction.

| Personality | Lives | Median skills | Mean |
|---|---|---|---|
| fighter | 46 | 14.0 | 13.6 |
| explorer | 20 | 10.0 | 10.0 |
| crafter | 19 | 10.0 | 10.2 |
| peaceful | 12 | 2.0 | 2.2 |
| casual | 19 | 10.0 | 9.9 |

Share of lives that earned each skill (spec telemetry: over 80% is too easy, under 1% too obscure):

| Skill | Lives | Share |
|---|---|---|
| Ember Touch (#1) | 0 | 0.0% ⚠ too obscure |
| Frost Grip (#2) | 0 | 0.0% ⚠ too obscure |
| Static Palm (#3) | 9 | 7.8% |
| Stone Skin (#4) | 102 | 87.9% ⚠ too easy |
| Shadow Meld (#6) | 0 | 0.0% ⚠ too obscure |
| Light Flare (#7) | 1 | 0.9% ⚠ too obscure |
| Power Strike (#8) | 87 | 75.0% |
| Steady Aim (#10) | 58 | 50.0% |
| Parry (#11) | 102 | 87.9% ⚠ too easy |
| Battle Cry (#19) | 103 | 88.8% ⚠ too easy |
| Fire Resistance (#24) | 57 | 49.1% |
| Cold Resistance (#25) | 75 | 64.7% |
| Pain Tolerance (#27) | 80 | 69.0% |
| Fear Resistance (#28) | 37 | 31.9% |
| Endurance (#35) | 49 | 42.2% |
| Danger Sense (#42) | 43 | 37.1% |
| Scent Tracking (#46) | 114 | 98.3% ⚠ too easy |
| Flame Burst (#81) | 0 | 0.0% ⚠ too obscure |
| Searing Lance (#82) | 0 | 0.0% ⚠ too obscure |
| Ember Trail (#83) | 0 | 0.0% ⚠ too obscure |
| Devourer (#137) | 1 | 0.9% ⚠ too obscure |

## Soul Essence

Essence earned per life (died and turning-ended together): mean 685.3, median 600.8, p90 1190.2, max 1483.3. Total across the run: 79496.
Death imprints (free): 0. Imprints bought per life: mean 4.1, median 4. Spec target: one or two meaningful imprints per life.
Final soul depth: mean 0.5, max 2. A life near stage 4 / level ~35 should earn about 400 Essence; the sim's median stage-4 life earned 524.9.

| Personality | Ended | Median Essence | Mean Essence |
|---|---|---|---|
| fighter | 46 | 1124.4 | 1012.6 |
| explorer | 20 | 583.8 | 586.3 |
| crafter | 19 | 428.5 | 471.1 |
| peaceful | 12 | 215.6 | 229.1 |
| casual | 19 | 567.1 | 499.6 |

Rebirth draw (all lives):

- Human: 106 lives (91.4%)
- Mycelium: 9 lives (7.8%)
- Slime: 1 lives (0.9%)

## Race parity (PvE)

Progression speed = life levels gained per play hour, over all lives of the race. Spec target: no race more than 25% behind the average.

| Race | Lives | Levels per play hour | vs average |
|---|---|---|---|
| Human | 106 | 0.33 | -83.1% ⚠ more than 25% behind |
| Mycelium | 9 | 0.53 | -73.0% ⚠ more than 25% behind |
| Slime | 1 | 5.00 | 156.1% |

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
| Pacing — early stages | stage medians within ±25% of the Numbers tab (over lives that got there) | see tables above | FAIL |
| Pacing — where lives end | most between stages 3 and 5 | 47.4% | FAIL |
| Races (PvE) | none >25% behind average | at least one race behind | FAIL |
| Skills per life | 10–20 | median 10.0 | PASS |
| Imprints per life | 1–2 | median 4 | FAIL |
| Time to kill | Numbers tab | see table above | PASS |
| Griefing, economy, settlements, tuner, API cost | — | not simulated until later phases | n/a |

A miss names its cause in the tables above. Constants the spec does not give live under `assumed` in `data/config.json`; nothing was tuned to make a row pass except as the README's calibration note says.
