# Soulbound Chronicles — Phase 1 simulator report

Seed **42** · **100** bots · **90** simulated days · 239 lives: 139 ended in a death, 100 were still alive when the turning closed (a peaceful passing: distilled like any other life, with no death imprint)

Bot mix (the spec's 25/15/15/10/15 shares renormalised): 31 fighter, 19 explorer, 19 crafter, 12 peaceful, 19 casual. Schedules: 54 regular, 16 hardcore, 30 casual.
Content: 3 races, 21 skills, 23 creatures in 5 families, 40 regions.
45 of 70 evolution forms need systems Phase 1 does not simulate (armies, factions, oaths, Mythic foes), so those branches are marked **not testable yet** and stay locked.

## Share of all lives that reached each stage by 5, 10, 20 and 40 play hours

Every life is in the denominator, including lives that never evolved, so a slow or stuck group shows as a low share and not as a hole in the table. Play hours since birth. The Target column is the Numbers tab's playtime for the stage.

| Stage | Target (h) | by 5 h | by 10 h | by 20 h | by 40 h | Ever (of 239) |
|---|---|---|---|---|---|---|
| Stage 2 | 3–4 | 69% | 79% | 86% | 88% | 210 (88%) |
| Stage 3 | ~6 | 30% | 41% | 46% | 52% | 133 (56%) |
| Stage 4 | ~8 | 2% | 5% | 10% | 19% | 66 (28%) |
| Stage 5 | ~17 | 0% | 2% | 6% | 11% | 39 (16%) |
| Stage 6 (not testable yet) | ~25 | 0% | 0% | 0% | 0% | 1 (0%) |
| Apex (Stage 7) (not testable yet) | ~70 | 0% | 0% | 0% | 0% | 0 (0%) |

Lives that ended before each cutoff: 43 of 239 before 5 h, 55 of 239 before 10 h, 75 of 239 before 20 h, 98 of 239 before 40 h (lives that ended, by death or by the turning closing, before that many play hours). Such a life could not have reached a stage after it ended, so a low 40-hour share is partly a short-life effect, not only slow pacing.

The same, by personality. Stage 2 is the first evolution, so it is the cleanest pacing comparison across playstyles. The median is over the lives that got there; the shares have every life in the denominator.

| Personality | Lives | Stage 2 by 5 h | by 10 h | by 20 h | by 40 h | Ever | Median h to Stage 2 (those who got there) | vs Fighter |
|---|---|---|---|---|---|---|---|---|
| fighter | 168 | 73% | 79% | 83% | 83% | 140 (83%) | 2.0 | – |
| explorer | 20 | 70% | 80% | 95% | 100% | 20 (100%) | 4.2 | 2.1× (outside 50%) |
| crafter | 20 | 65% | 90% | 100% | 100% | 20 (100%) | 3.8 | 1.9× (outside 50%) |
| peaceful | 12 | 8% | 42% | 75% | 100% | 12 (100%) | 11.9 | 5.9× (outside 50%) |
| casual | 19 | 79% | 84% | 95% | 95% | 18 (95%) | 2.1 | 1.0× (within 50%) |

"Within 50%" means a personality's median time to Stage 2 is at most 1.5 times the Fighter median. A personality that mostly never reaches Stage 2 can still show a fast median among the few that do, so read it with the Ever column.

## Where the XP comes from

XP per play hour by what the bot was doing, over every life of each personality (the XP is event XP plus creature XP for hunts; the hours are play hours spent on that action, including the wait after a fall). `stale` is the share of affinity events whose context had already been seen at least 3 times (novelty 0.25 or less).

| Personality | All actions | brew | craft | explore | gather | heal | hunt | meditate | perform | persuade | rest | scout | spare | tame | tend | trade | travel | stale |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| fighter | 16169 | 374 (0%) | 3186 (2%) | 12210 (6%) | – | 4442 (2%) | 28893 (52%) | 618 (6%) | – | 1507 (0%) | 0 (20%) | 3948 (0%) | 2601 (3%) | 1677 (2%) | 1019 (0%) | 374 (0%) | 1554 (6%) | 26% |
| explorer | 6963 | – | 2609 (4%) | 3812 (29%) | 772 (5%) | 3557 (4%) | 30335 (17%) | 365 (12%) | – | 1514 (0%) | 0 (6%) | 2776 (12%) | 1952 (4%) | 1782 (1%) | – | 365 (0%) | 1157 (5%) | 23% |
| crafter | 2008 | 1101 (8%) | 671 (30%) | 6773 (3%) | 333 (8%) | 1909 (2%) | 18331 (6%) | 295 (7%) | 1654 (3%) | 3962 (2%) | 0 (2%) | – | 1741 (2%) | – | 788 (8%) | 490 (14%) | 1414 (6%) | 55% |
| peaceful | 1728 | – | 1776 (4%) | 8049 (6%) | 453 (9%) | 2320 (7%) | – | 261 (19%) | 1680 (8%) | 3885 (6%) | 0 (0%) | 2524 (7%) | 1132 (9%) | 1005 (3%) | 1001 (11%) | 771 (5%) | 1972 (5%) | 43% |
| casual | 3577 | 2248 (1%) | 1745 (7%) | 10765 (7%) | 663 (3%) | 2304 (9%) | 10570 (17%) | 260 (26%) | 2450 (4%) | 3793 (0%) | 0 (4%) | 2807 (3%) | 1718 (10%) | 2307 (1%) | 1903 (1%) | 391 (0%) | 2020 (5%) | 34% |

Each cell is XP per hour of that action, with the share of the personality's play time in brackets.

## How far lives get

Highest stage reached when the life ended, whether by death or by the turning closing. The two are kept apart because a life cut off by the calendar says less about danger than one that ended in a fight.

| Stage | Died | Turning ended | All lives | Share of all |
|---|---|---|---|---|
| 1 | 27 | 2 | 29 | 12.1% |
| 2 | 41 | 36 | 77 | 32.2% |
| 3 | 53 | 14 | 67 | 28.0% |
| 4 | 5 | 22 | 27 | 11.3% |
| 5 | 12 | 26 | 38 | 15.9% |
| 6 | 1 | 0 | 1 | 0.4% |
| 7 | 0 | 0 | 0 | 0.0% |

Lives that ended between stages 3 and 5: **132 of 239 (55.2%)**; counting only deaths, 70 of 139 (50.4%). Spec target: most.
Life length, all lives: median 71.6 play hours (p90 227.3), median 18.0 calendar days. Lives that died: median 20.6 play hours. Median final life level 54 (cap 124), highest 124.

**Life length (Simulation tab target: median life about 12 hours of play, most between 6 and 25).** In play hours:

| Lives | n | p10 | p25 | median | p75 | p90 | Share between 6 and 25 h |
|---|---|---|---|---|---|---|---|
| all lives (a life still alive when the turning closed counts its hours so far) | 239 | 2.2 | 12.1 | 71.6 | 145.1 | 227.3 | 15% |
| lives that died | 139 | 1.3 | 3.6 | 20.6 | 61.2 | 131.3 | 24% |


By personality (all lives, hours so far for those still alive):

| Personality | Lives | Died | p25 | median | p75 | Median of those that died |
|---|---|---|---|---|---|---|
| fighter | 168 | 137 | 4.9 | 25.8 | 81.0 | 19.3 |
| explorer | 20 | 1 | 226.5 | 227.0 | 263.1 | 170.3 |
| crafter | 20 | 1 | 92.6 | 227.3 | 227.5 | 71.2 |
| peaceful | 12 | 0 | 91.8 | 159.3 | 226.7 | – |
| casual | 19 | 0 | 91.9 | 92.3 | 92.5 | – |

139 of 239 lives (58%) ended in a death; the rest were still alive when the turning closed, so their length is a lower bound. If bots that take realistic risks still rarely die, the Simulation tab says combat is too forgiving and the question goes back to the designer.
169 lives ran more than twice their current form's gate past it. A form whose deed is locked keeps leveling (the spec allows waiting), so a life stuck at stage 5 behind a Stage 6 deed no bot can do piles up levels, and with them Essence.
Lives per bot: mean 2.4. Falls: 178, revived by an ally: 39 (21.9%), souls let go straight away: 50.

Final stage by personality (all lives):

| Personality | Ended | Median stage | Median level | Median play h |
|---|---|---|---|---|
| fighter | 168 | 3 | 52 | 25.8 |
| explorer | 20 | 4 | 118 | 227.0 |
| crafter | 20 | 2 | 52 | 227.3 |
| peaceful | 12 | 2 | 54 | 159.3 |
| casual | 19 | 4 | 60 | 92.3 |

Causes of death (top 8):

- died to dire_boar: 36
- died to hazard: 32
- died to stone_sentinel: 20
- died to banshee: 16
- died to fae_trickster: 11
- died to cave_bear: 5
- died to poltergeist: 5
- died to spark_elemental: 3
- turning ended while alive: 100

Party model (Numbers tab 'Defeat': a win in a party of 3 or fewer with at least 20% of the damage): 664 fights in a party (42 won, 285 fled, 2 died; the player's mean damage share was 38%), 42 of them wins that met the rule; 0 Champion or Calamity fights taken solo. Per Fighter life: mean 654.0 Elite+ kills that counted, 0.3 Champion+ kills that counted, 653.8 duels won.

Deaths by cause and personality. A hazard is an environmental danger during outdoor activity (Numbers tab); a combat death is a fight that was lost. The rest were still alive when the turning closed.

| Personality | Lives | Died in combat | Died to a hazard | Alive at turning end | Share that died |
|---|---|---|---|---|---|
| fighter | 168 | 106 | 31 | 31 | 82% |
| explorer | 20 | 0 | 1 | 19 | 5% |
| crafter | 20 | 1 | 0 | 19 | 5% |
| peaceful | 12 | 0 | 0 | 12 | 0% |
| casual | 19 | 0 | 0 | 19 | 0% |
| all | 239 | 107 | 32 | 100 | 58% |

## By race

Every life, by the race it was born as. `n` is the number of lives, so read a rate with its n beside it. Reaching a stage means evolving into a form of that stage; Stage 1 is every life.

Guarantee: at least 30 lives per race. 0 extra top-up bots ran (their first life is forced to the short race; they are in this table only, not in the tables above or below). Lives from top-up bots are counted in n.

| Race | Lives (n) | of which top-up | Died | Turning ended | Stage 2 | Stage 3 | Stage 4 | Stage 5 | Stage 6 | Apex | Median play h to Stage 2 | to Stage 3 | to Stage 4 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| human | 143 | 0 | 59 | 84 | 137 (96%) | 71 (50%) | 62 (43%) | 39 (27%) | 1 (1%) | 0 (0%) | 3.2 | 5.0 | 30.3 |
| slime | 37 | 0 | 30 | 7 | 31 (84%) | 22 (59%) | 1 (3%) | 0 (0%) | 0 (0%) | 0 (0%) | 1.8 | 11.3 | 90.4 |
| mycelium | 59 | 0 | 50 | 9 | 42 (71%) | 40 (68%) | 3 (5%) | 0 (0%) | 0 (0%) | 0 (0%) | 1.4 | 2.3 | 7.3 |

## Skills unlocked per life

Per life (catalog skills + race skills): mean 10.2, median 11.0, p10 3.0, p90 16.0, max 19. Catalog skills alone: median 8.0. Spec target: 10–20 per typical life, from a catalog of 200+.
The starter catalog has only 21 skills, so the upper range is out of reach by construction.

| Personality | Lives | Median skills | Mean |
|---|---|---|---|
| fighter | 168 | 10.5 | 9.8 |
| explorer | 20 | 16.5 | 15.8 |
| crafter | 20 | 10.0 | 11.0 |
| peaceful | 12 | 3.0 | 3.3 |
| casual | 19 | 11.0 | 11.2 |

Share of lives that earned each skill (spec telemetry: over 80% is too easy, under 1% too obscure):

| Skill | Lives | Share |
|---|---|---|
| Ember Touch (#1) | 17 | 7.1% |
| Frost Grip (#2) | 10 | 4.2% |
| Static Palm (#3) | 11 | 4.6% |
| Stone Skin (#4) | 173 | 72.4% |
| Shadow Meld (#6) | 18 | 7.5% |
| Light Flare (#7) | 22 | 9.2% |
| Power Strike (#8) | 151 | 63.2% |
| Steady Aim (#10) | 57 | 23.8% |
| Parry (#11) | 194 | 81.2% ⚠ too easy |
| Battle Cry (#19) | 206 | 86.2% ⚠ too easy |
| Fire Resistance (#24) | 89 | 37.2% |
| Cold Resistance (#25) | 128 | 53.6% |
| Pain Tolerance (#27) | 140 | 58.6% |
| Fear Resistance (#28) | 81 | 33.9% |
| Endurance (#35) | 117 | 49.0% |
| Danger Sense (#42) | 111 | 46.4% |
| Scent Tracking (#46) | 178 | 74.5% |
| Flame Burst (#81) | 0 | 0.0% ⚠ too obscure |
| Searing Lance (#82) | 7 | 2.9% |
| Ember Trail (#83) | 0 | 0.0% ⚠ too obscure |
| Devourer (#137) | 35 | 14.6% |

## Soul Essence

Essence earned per life (died and turning-ended together): mean 628.4, median 545.3, p90 1252.7, max 1703.8. Total across the run: 150184.
Death imprints (free): 107. Imprints bought per life: mean 4.0, median 4. Spec target: one or two meaningful imprints per life.
Final soul depth: mean 1.0, max 3. A life near stage 4 / level ~35 should earn about 400 Essence; the sim's median stage-4 life earned 669.8.

| Personality | Ended | Median Essence | Mean Essence |
|---|---|---|---|
| fighter | 168 | 456.3 | 569.4 |
| explorer | 20 | 1287.4 | 1247.6 |
| crafter | 20 | 541.1 | 576.4 |
| peaceful | 12 | 525.2 | 497.6 |
| casual | 19 | 613.3 | 635.8 |

Rebirth draw (all lives):

- Human: 143 lives (59.8%)
- Mycelium: 59 lives (24.7%)
- Slime: 37 lives (15.5%)

## Race parity (PvE)

Progression speed = life levels gained per play hour, over all lives of the race. Spec target: no race more than 25% behind the average.

| Race | Lives | Levels per play hour | vs average |
|---|---|---|---|
| Human | 143 | 0.52 | -43.4% ⚠ more than 25% behind |
| Mycelium | 59 | 1.30 | 40.7% |
| Slime | 37 | 0.95 | 2.7% |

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
| Pacing — Stage 6 and apex | ~25 h and ~70 h of play | no bot reached the apex | not testable yet |
| Pacing — where lives end | most between stages 3 and 5 | 55.2% | PASS |
| Life length | median about 12 h, most between 6 and 25 h | median 71.6 h, 15% between 6 and 25 h, 58% of lives died | FAIL (see the by-personality table; if bots taking real risks rarely die, combat is too forgiving, a designer question) |
| Evolution branches that need parties, settlements or factions | — | 45 of 70 forms | not testable yet |
| Races (PvE) | none >25% behind average | at least one race behind | FAIL |
| Skills per life | 10–20 | median 11.0 | PASS |
| Imprints per life | 1–2 | median 4 | FAIL |
| Time to kill | Numbers tab | see table above | PASS |
| Griefing, economy, settlements, tuner, API cost | — | not simulated until later phases | n/a |

A miss names its cause in the tables above. Constants the spec does not give live under `assumed` in `data/config.json`; nothing was tuned to make a row pass except as the README's calibration note says.
