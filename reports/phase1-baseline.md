# Soulbound Chronicles — Phase 1 simulator report

Seed **42** · **100** bots · **90** simulated days · 119 lives: 19 ended in a death, 100 were still alive when the turning closed (a peaceful passing: distilled like any other life, with no death imprint)

Bot mix (the spec's 25/15/15/10/15 shares renormalised): 31 fighter, 19 explorer, 19 crafter, 12 peaceful, 19 casual. Schedules: 54 regular, 16 hardcore, 30 casual.
Content: 3 races, 21 skills, 23 creatures in 5 families, 40 regions.
45 of 70 evolution forms need systems Phase 1 does not simulate (armies, factions, oaths, Mythic foes), so those branches stay locked.

## Share of all lives that reached each stage by 5, 10, 20 and 40 play hours

Every life is in the denominator, including lives that never evolved, so a slow or stuck group shows as a low share and not as a hole in the table. Play hours since birth. The Target column is the Numbers tab's playtime for the stage.

| Stage | Target (h) | by 5 h | by 10 h | by 20 h | by 40 h | Ever (of 119) |
|---|---|---|---|---|---|---|
| Stage 2 | 3–4 | 49% | 60% | 71% | 71% | 86 (72%) |
| Stage 3 | ~6 | 17% | 25% | 32% | 35% | 48 (40%) |
| Stage 4 | ~8 | 2% | 4% | 11% | 14% | 35 (29%) |
| Stage 5 | ~17 | 0% | 2% | 8% | 11% | 23 (19%) |
| Stage 6 | ~25 | 0% | 0% | 0% | 0% | 0 (0%) |
| Apex (Stage 7) | ~70 | 0% | 0% | 0% | 0% | 0 (0%) |

Lives that ended before each cutoff: 0 of 119 before 5 h, 0 of 119 before 10 h, 1 of 119 before 20 h, 6 of 119 before 40 h (lives that ended, by death or by the turning closing, before that many play hours). Such a life could not have reached a stage after it ended, so a low 40-hour share is partly a short-life effect, not only slow pacing.

The same, by personality. Stage 2 is the first evolution, so it is the cleanest pacing comparison across playstyles. The median is over the lives that got there; the shares have every life in the denominator.

| Personality | Lives | Stage 2 by 5 h | by 10 h | by 20 h | by 40 h | Ever | Median h to Stage 2 (those who got there) | vs Fighter |
|---|---|---|---|---|---|---|---|---|
| fighter | 50 | 82% | 90% | 92% | 92% | 47 (94%) | 2.9 | – |
| explorer | 19 | 0% | 0% | 0% | 0% | 0 (0%) | – | never |
| crafter | 19 | 53% | 79% | 100% | 100% | 19 (100%) | 4.8 | 1.6× (outside 50%) |
| peaceful | 12 | 0% | 17% | 50% | 50% | 6 (50%) | 10.2 | 3.5× (outside 50%) |
| casual | 19 | 37% | 47% | 68% | 74% | 14 (74%) | 5.6 | 1.9× (outside 50%) |

"Within 50%" means a personality's median time to Stage 2 is at most 1.5 times the Fighter median. A personality that mostly never reaches Stage 2 can still show a fast median among the few that do, so read it with the Ever column.

Median play hours to reach each later stage, over the lives that got there (selection effect: slow lives drop out):

| Personality | Lives | Stage 2 | Stage 3 | Stage 4 | Stage 5 | Stage 6 |
|---|---|---|---|---|---|---|
| fighter | 50 | 2.9 | 4.4 | 40.2 | 23.2 | – |
| explorer | 19 | – | – | – | – | – |
| crafter | 19 | 4.8 | 13.0 | 66.7 | – | – |
| peaceful | 12 | 10.2 | – | – | – | – |
| casual | 19 | 5.6 | 19.4 | 26.1 | – | – |

## Where the XP comes from

XP per play hour by what the bot was doing, over every life of each personality (the XP is event XP plus creature XP for hunts; the hours are play hours spent on that action, including the wait after a fall). `stale` is the share of affinity events whose context had already been seen at least 3 times (novelty 0.25 or less).

| Personality | All actions | brew | craft | explore | gather | heal | hunt | meditate | perform | persuade | rest | scout | spare | tame | tend | trade | travel | stale |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| fighter | 16773 | – | 2046 (2%) | 8228 (6%) | – | 2896 (2%) | 31631 (51%) | 365 (8%) | – | 1775 (0%) | 0 (19%) | 2040 (0%) | 1835 (3%) | 1252 (2%) | – | 363 (0%) | 812 (6%) | 32% |
| explorer | 2222 | – | 2015 (2%) | 3861 (14%) | 588 (3%) | 2745 (2%) | 11071 (10%) | 127 (23%) | – | 1366 (8%) | 0 (4%) | 2109 (6%) | 788 (9%) | 1707 (1%) | – | 249 (11%) | 782 (6%) | 56% |
| crafter | 1326 | 955 (8%) | 575 (30%) | 5561 (3%) | 307 (8%) | 2054 (1%) | 10627 (5%) | 201 (8%) | 1383 (3%) | 3404 (2%) | 0 (1%) | – | 1435 (2%) | – | 655 (8%) | 417 (14%) | 966 (6%) | 52% |
| peaceful | 869 | – | 1304 (3%) | 5277 (4%) | 325 (6%) | 1529 (5%) | – | 93 (34%) | 1180 (6%) | 2528 (4%) | 0 (0%) | 1600 (5%) | 570 (15%) | 808 (2%) | 673 (8%) | 515 (4%) | 1382 (3%) | 55% |
| casual | 2748 | 2086 (1%) | 1743 (6%) | 8311 (7%) | 634 (3%) | 2363 (7%) | 9185 (15%) | 182 (26%) | 1999 (3%) | 2105 (3%) | 0 (3%) | 2199 (3%) | 1297 (9%) | 1915 (1%) | 1370 (1%) | 388 (4%) | 1131 (7%) | 38% |

Each cell is XP per hour of that action, with the share of the personality's play time in brackets.

## How far lives get

Highest stage reached when the life ended, whether by death or by the turning closing. The two are kept apart because a life cut off by the calendar says less about danger than one that ended in a fight.

| Stage | Died | Turning ended | All lives | Share of all |
|---|---|---|---|---|
| 1 | 1 | 32 | 33 | 27.7% |
| 2 | 8 | 30 | 38 | 31.9% |
| 3 | 2 | 11 | 13 | 10.9% |
| 4 | 0 | 12 | 12 | 10.1% |
| 5 | 8 | 15 | 23 | 19.3% |
| 6 | 0 | 0 | 0 | 0.0% |
| 7 | 0 | 0 | 0 | 0.0% |

Lives that ended between stages 3 and 5: **48 of 119 (40.3%)**; counting only deaths, 10 of 19 (52.6%). Spec target: most.
Life length, all lives: median 226.0 play hours (p90 414.9), median 89.4 calendar days. Lives that died: median 117.9 play hours. Median final life level 63 (cap 124), highest 124.
106 lives ran more than twice their current form's gate past it. A form whose deed is locked keeps leveling (the spec allows waiting), so a life stuck at stage 5 behind a Stage 6 deed no bot can do piles up levels, and with them Essence.
Lives per bot: mean 1.2. Falls: 25, revived by an ally: 6 (24.0%), souls let go straight away: 4.

Final stage by personality (all lives):

| Personality | Ended | Median stage | Median level | Median play h |
|---|---|---|---|---|
| fighter | 50 | 4 | 119 | 185.0 |
| explorer | 19 | 1 | 54 | 227.7 |
| crafter | 19 | 2 | 47 | 227.5 |
| peaceful | 12 | 2 | 34 | 159.3 |
| casual | 19 | 3 | 55 | 92.4 |

Causes of death (top 8):

- died to hazard: 19
- turning ended while alive: 100

Party model (Numbers tab 'Defeat': a win in a party of 3 or fewer with at least 20% of the damage): 0 fights in a party (0 won, 0 fled, 0 died; the player's mean damage share was 0%), 0 of them wins that met the rule; 0 Champion or Calamity fights taken solo. Per Fighter life: mean 2103.7 Elite+ kills that counted, 0.0 Champion+ kills that counted, 2103.7 duels won.

Deaths from environmental hazards (outdoor activity, per the Numbers tab), by personality:

| Personality | Lives | Died to a hazard | Share of lives | Other deaths |
|---|---|---|---|---|
| fighter | 50 | 19 | 38.0% | 0 |
| explorer | 19 | 0 | 0.0% | 0 |
| crafter | 19 | 0 | 0.0% | 0 |
| peaceful | 12 | 0 | 0.0% | 0 |
| casual | 19 | 0 | 0.0% | 0 |

## By race

Every life, by the race it was born as. `n` is the number of lives, so read a rate with its n beside it. Reaching a stage means evolving into a form of that stage; Stage 1 is every life.

Guarantee: at least 30 lives per race. 50 extra top-up bots ran (their first life is forced to the short race; they are in this table only, not in the tables above or below). Lives from top-up bots are counted in n.

| Race | Lives (n) | of which top-up | Died | Turning ended | Stage 2 | Stage 3 | Stage 4 | Stage 5 | Stage 6 | Apex | Median play h to Stage 2 | to Stage 3 | to Stage 4 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| human | 110 | 1 | 17 | 93 | 80 (73%) | 42 (38%) | 31 (28%) | 23 (21%) | 0 (0%) | 0 (0%) | 4.6 | 5.9 | 26.1 |
| slime | 33 | 28 | 0 | 33 | 32 (97%) | 22 (67%) | 7 (21%) | 0 (0%) | 0 (0%) | 0 (0%) | 2.2 | 13.6 | 215.0 |
| mycelium | 35 | 30 | 11 | 24 | 26 (74%) | 26 (74%) | 5 (14%) | 0 (0%) | 0 (0%) | 0 (0%) | 3.3 | 4.4 | 10.9 |

## Skills unlocked per life

Per life (catalog skills + race skills): mean 10.6, median 10.0, p10 4.6, p90 16.0, max 19. Catalog skills alone: median 8.0. Spec target: 10–20 per typical life, from a catalog of 200+.
The starter catalog has only 21 skills, so the upper range is out of reach by construction.

| Personality | Lives | Median skills | Mean |
|---|---|---|---|
| fighter | 50 | 13.5 | 13.8 |
| explorer | 19 | 10.0 | 9.4 |
| crafter | 19 | 10.0 | 9.8 |
| peaceful | 12 | 2.5 | 2.5 |
| casual | 19 | 9.0 | 9.1 |

Share of lives that earned each skill (spec telemetry: over 80% is too easy, under 1% too obscure):

| Skill | Lives | Share |
|---|---|---|
| Ember Touch (#1) | 4 | 3.4% |
| Frost Grip (#2) | 5 | 4.2% |
| Static Palm (#3) | 6 | 5.0% |
| Stone Skin (#4) | 104 | 87.4% ⚠ too easy |
| Shadow Meld (#6) | 4 | 3.4% |
| Light Flare (#7) | 5 | 4.2% |
| Power Strike (#8) | 87 | 73.1% |
| Steady Aim (#10) | 57 | 47.9% |
| Parry (#11) | 105 | 88.2% ⚠ too easy |
| Battle Cry (#19) | 106 | 89.1% ⚠ too easy |
| Fire Resistance (#24) | 56 | 47.1% |
| Cold Resistance (#25) | 74 | 62.2% |
| Pain Tolerance (#27) | 79 | 66.4% |
| Fear Resistance (#28) | 41 | 34.5% |
| Endurance (#35) | 50 | 42.0% |
| Danger Sense (#42) | 45 | 37.8% |
| Scent Tracking (#46) | 116 | 97.5% ⚠ too easy |
| Flame Burst (#81) | 0 | 0.0% ⚠ too obscure |
| Searing Lance (#82) | 0 | 0.0% ⚠ too obscure |
| Ember Trail (#83) | 0 | 0.0% ⚠ too obscure |
| Devourer (#137) | 5 | 4.2% |

## Soul Essence

Essence earned per life (died and turning-ended together): mean 743.8, median 637.5, p90 1303.4, max 1686.5. Total across the run: 88509.
Death imprints (free): 0. Imprints bought per life: mean 4.3, median 4. Spec target: one or two meaningful imprints per life.
Final soul depth: mean 0.7, max 3. A life near stage 4 / level ~35 should earn about 400 Essence; the sim's median stage-4 life earned 607.5.

| Personality | Ended | Median Essence | Mean Essence |
|---|---|---|---|
| fighter | 50 | 1115.2 | 1060.5 |
| explorer | 19 | 753.4 | 671.3 |
| crafter | 19 | 471.1 | 488.7 |
| peaceful | 12 | 331.8 | 328.8 |
| casual | 19 | 520.5 | 499.9 |

Rebirth draw (all lives):

- Human: 109 lives (91.6%)
- Slime: 5 lives (4.2%)
- Mycelium: 5 lives (4.2%)

## Race parity (PvE)

Progression speed = life levels gained per play hour, over all lives of the race. Spec target: no race more than 25% behind the average.

| Race | Lives | Levels per play hour | vs average |
|---|---|---|---|
| Human | 109 | 0.35 | -16.9% |
| Mycelium | 5 | 0.55 | 31.1% |
| Slime | 5 | 0.36 | -14.3% |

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
| Pacing — early stages | legacy check: stage medians within ±25% of the Numbers tab, over survivors only (the spec has no share-based pass rule; see the share table) | see tables above | FAIL |
| Pacing — where lives end | most between stages 3 and 5 | 40.3% | FAIL |
| Races (PvE) | none >25% behind average | all within 25% | PASS |
| Skills per life | 10–20 | median 10.0 | PASS |
| Imprints per life | 1–2 | median 4 | FAIL |
| Time to kill | Numbers tab | see table above | PASS |
| Griefing, economy, settlements, tuner, API cost | — | not simulated until later phases | n/a |

A miss names its cause in the tables above. Constants the spec does not give live under `assumed` in `data/config.json`; nothing was tuned to make a row pass except as the README's calibration note says.
