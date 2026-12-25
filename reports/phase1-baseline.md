# Soulbound Chronicles — Phase 1 simulator report

Seed **42** · **100** bots · **90** simulated days · 232 lives: 132 ended in a death, 100 were still alive when the turning closed (a peaceful passing: distilled like any other life, with no death imprint)

**One seed.** A single run is for debugging and determinism checks. Spec 'Sample size and comparisons': judge results and changes with a batch of 20 seeds at 1,000 bots (`tools/batch.py`), reported as medians with 90% ranges and paired differences. Rows with fewer than 100 lives are too few to read from one run.

Bot mix (the spec's 25/15/15/10/15 shares renormalised): 31 fighter, 19 explorer, 19 crafter, 12 peaceful, 19 casual. Schedules: 54 regular, 16 hardcore, 30 casual.
Content: 3 races, 21 skills, 23 creatures in 5 families, 40 regions.
45 of 70 evolution forms need systems Phase 1 does not simulate (armies, factions, oaths, Mythic foes), so those branches are marked **not testable yet** and stay locked.

## Share of all lives that reached each stage by 5, 10, 20 and 40 play hours

Every life is in the denominator, including lives that never evolved, so a slow or stuck group shows as a low share and not as a hole in the table. Play hours since birth. The Target column is the Numbers tab's playtime for the stage.

| Stage | Target (h) | by 5 h | by 10 h | by 20 h | by 40 h | Ever (of 232) |
|---|---|---|---|---|---|---|
| Stage 2 | 3–4 | 67% | 75% | 83% | 85% | 198 (85%) |
| Stage 3 | ~6 | 28% | 35% | 42% | 49% | 123 (53%) |
| Stage 4 | ~8 | 4% | 8% | 16% | 25% | 77 (33%) |
| Stage 5 | ~17 | 0% | 3% | 9% | 14% | 46 (20%) |
| Stage 6 (not testable yet) | ~25 | 0% | 0% | 0% | 0% | 0 (0%) |
| Apex (Stage 7) (not testable yet) | ~70 | 0% | 0% | 0% | 0% | 0 (0%) |

Lives that ended before each cutoff: 46 of 232 before 5 h, 60 of 232 before 10 h, 82 of 232 before 20 h, 103 of 232 before 40 h (lives that ended, by death or by the turning closing, before that many play hours). Such a life could not have reached a stage after it ended, so a low 40-hour share is partly a short-life effect, not only slow pacing.

The same, by personality. Stage 2 is the first evolution, so it is the cleanest pacing comparison across playstyles. The median is over the lives that got there; the shares have every life in the denominator.

| Personality | Lives | Stage 2 by 5 h | by 10 h | by 20 h | by 40 h | Ever | Median h to Stage 2 (those who got there) | vs Fighter |
|---|---|---|---|---|---|---|---|---|
| fighter | 162 | 72% | 73% | 78% | 78% | 128 (79%) | 2.1 | – |
| explorer | 19 | 68% | 79% | 95% | 100% | 19 (100%) | 4.5 | 2.1× (outside 50%) |
| crafter | 20 | 55% | 90% | 100% | 100% | 20 (100%) | 4.1 | 1.9× (outside 50%) |
| peaceful | 12 | 8% | 42% | 75% | 100% | 12 (100%) | 11.9 | 5.6× (outside 50%) |
| casual | 19 | 74% | 89% | 100% | 100% | 19 (100%) | 3.1 | 1.5× (within 50%) |

"Within 50%" means a personality's median time to Stage 2 is at most 1.5 times the Fighter median. A personality that mostly never reaches Stage 2 can still show a fast median among the few that do, so read it with the Ever column.

Which Stage 2 branch lives actually took, by race and personality (from each life's final form back up the tree). Compare with `reports/playstyle-audit.md`, which lists which playstyles can reach which branch:

**human**

| Personality | Lives | enlightened | hero | noble | none yet |
|---|---|---|---|---|---|
| fighter | 70 | 2 | 35 | 30 | 3 |
| explorer | 19 | 6 | 9 | 4 | 0 |
| crafter | 19 | 3 | 4 | 12 | 0 |
| peaceful | 12 | 3 | 0 | 9 | 0 |
| casual | 19 | 6 | 10 | 3 | 0 |

**slime**

| Personality | Lives | greater_slime | acid_slime | crystal_slime | none yet |
|---|---|---|---|---|---|
| fighter | 39 | 27 | 2 | 0 | 10 |

**mycelium**

| Personality | Lives | sporeling | rotweaver | rootnet | none yet |
|---|---|---|---|---|---|
| fighter | 53 | 6 | 3 | 23 | 21 |
| crafter | 1 | 1 | 0 | 0 | 0 |

## Where the XP comes from

XP per play hour by what the bot was doing, over every life of each personality (the XP is event XP plus creature XP for hunts; the hours are play hours spent on that action, including the wait after a fall). `stale` is the share of affinity events whose context had already been seen at least 3 times (novelty 0.25 or less).

| Personality | All actions | brew | craft | explore | gather | heal | hunt | meditate | perform | persuade | rest | scout | spare | tame | tend | trade | travel | stale |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| fighter | 17470 | 756 (0%) | 2983 (2%) | 9557 (5%) | – | 4254 (2%) | 31554 (53%) | 478 (6%) | – | 1606 (0%) | 0 (21%) | 3494 (0%) | 2208 (2%) | 1630 (2%) | 1581 (0%) | 417 (0%) | 1086 (6%) | 26% |
| explorer | 6882 | – | 2584 (4%) | 3234 (29%) | 761 (5%) | 3514 (4%) | 31202 (16%) | 299 (12%) | – | 1468 (0%) | 0 (6%) | 2776 (12%) | 1734 (4%) | 1771 (1%) | – | 365 (0%) | 991 (5%) | 24% |
| crafter | 2159 | 1216 (8%) | 741 (30%) | 5788 (3%) | 373 (8%) | 2709 (1%) | 20852 (6%) | 234 (7%) | 1821 (3%) | 3488 (2%) | 0 (2%) | – | 1670 (2%) | – | 897 (8%) | 550 (14%) | 934 (7%) | 52% |
| peaceful | 1400 | – | 1834 (4%) | 5571 (6%) | 462 (9%) | 1498 (11%) | – | 175 (19%) | 1732 (8%) | 2866 (5%) | 0 (0%) | 2648 (7%) | 817 (8%) | 976 (3%) | 1010 (11%) | 771 (5%) | 1288 (5%) | 49% |
| casual | 3915 | 2451 (1%) | 1796 (7%) | 8791 (8%) | 664 (3%) | 2434 (9%) | 12383 (19%) | 216 (25%) | 2622 (3%) | 2666 (0%) | 0 (5%) | 2842 (3%) | 1420 (9%) | 2244 (1%) | 1814 (1%) | 646 (0%) | 1630 (5%) | 33% |

Each cell is XP per hour of that action, with the share of the personality's play time in brackets.

## How far lives get

Highest stage reached when the life ended, whether by death or by the turning closing. The two are kept apart because a life cut off by the calendar says less about danger than one that ended in a fight.

| Stage | Died | Turning ended | All lives | Share of all |
|---|---|---|---|---|
| 1 | 31 | 3 | 34 | 14.7% |
| 2 | 45 | 30 | 75 | 32.3% |
| 3 | 38 | 8 | 46 | 19.8% |
| 4 | 7 | 24 | 31 | 13.4% |
| 5 | 11 | 35 | 46 | 19.8% |
| 6 | 0 | 0 | 0 | 0.0% |
| 7 | 0 | 0 | 0 | 0.0% |

Lives that ended between stages 3 and 5: **123 of 232 (53.0%)**; counting only deaths, 56 of 132 (42.4%). Spec target: most.
Life length, all lives: median 52.9 play hours (p90 227.4), median 18.6 calendar days. Lives that died: median 13.0 play hours. Median final life level 53 (cap 124), highest 124.

**Life length (Simulation tab target: median life about 12 hours of play, most between 6 and 25).** In play hours:

| Lives | n | p10 | p25 | median | p75 | p90 | Share between 6 and 25 h |
|---|---|---|---|---|---|---|---|
| all lives (a life still alive when the turning closed counts its hours so far) | 232 | 1.9 | 8.8 | 52.9 | 163.4 | 227.4 | 16% |
| lives that died | 132 | 1.3 | 3.4 | 13.0 | 41.9 | 122.1 | 25% |


By personality (all lives, hours so far for those still alive):

| Personality | Lives | Died | p25 | median | p75 | Median of those that died |
|---|---|---|---|---|---|---|
| fighter | 162 | 131 | 4.4 | 19.6 | 61.3 | 12.8 |
| explorer | 19 | 0 | 226.7 | 227.0 | 384.6 | – |
| crafter | 20 | 1 | 92.7 | 227.4 | 227.6 | 23.0 |
| peaceful | 12 | 0 | 91.9 | 159.2 | 226.7 | – |
| casual | 19 | 0 | 91.7 | 92.2 | 92.5 | – |

Share of play hours spent hunting, by personality: fighter 53%, explorer 16%, crafter 6%, peaceful 0%, casual 19%. Non-fighters pick fights by the predicted HP left (a personality floor, 0.4 to 0.6) and only now and then stretch above their level (risk appetite), so few of their lives meet a lethal fight.

132 of 232 lives (57%) ended in a death; the rest were still alive when the turning closed, so their length is a lower bound. The Simulation tab says that if bots taking realistic risks still rarely die, combat is too forgiving and the question goes back to the designer. Read the by-personality table first: it shows who dies, and the appetite values are assumptions.
148 lives ran more than twice their current form's gate past it. A form whose deed is locked keeps leveling (the spec allows waiting), so a life stuck at stage 5 behind a Stage 6 deed no bot can do piles up levels, and with them Essence.
Lives per bot: mean 2.3. Falls: 174, revived by an ally: 42 (24.1%), souls let go straight away: 58.

Final stage by personality (all lives):

| Personality | Ended | Median stage | Median level | Median play h |
|---|---|---|---|---|
| fighter | 162 | 3 | 44 | 19.6 |
| explorer | 19 | 4 | 109 | 227.0 |
| crafter | 20 | 2 | 50 | 227.4 |
| peaceful | 12 | 2 | 51 | 159.2 |
| casual | 19 | 4 | 70 | 92.2 |

Causes of death (top 8):

- died to hazard: 33
- died to dire_boar: 32
- died to banshee: 26
- died to stone_sentinel: 10
- died to fae_trickster: 7
- died to cave_bear: 6
- died to poltergeist: 4
- died to wight: 4
- turning ended while alive: 100

Party model (Numbers tab 'Defeat': a win in a party of 3 or fewer with at least 20% of the damage): 584 fights in a party (36 won, 253 fled, 4 died; the player's mean damage share was 38%), 36 of them wins that met the rule; 0 Champion or Calamity fights taken solo. Per Fighter life: mean 746.7 Elite+ kills that counted, 0.2 Champion+ kills that counted, 746.5 duels won.

Deaths by cause and personality. A hazard is an environmental danger during outdoor activity (Numbers tab); a combat death is a fight that was lost. The rest were still alive when the turning closed.

| Personality | Lives | Died in combat | Died to a hazard | Alive at turning end | Share that died |
|---|---|---|---|---|---|
| fighter | 162 | 98 | 33 | 31 | 81% |
| explorer | 19 | 0 | 0 | 19 | 0% |
| crafter | 20 | 1 | 0 | 19 | 5% |
| peaceful | 12 | 0 | 0 | 12 | 0% |
| casual | 19 | 0 | 0 | 19 | 0% |
| all | 232 | 99 | 33 | 100 | 57% |

## By race

Every life, by the race it was born as. `n` is the number of lives, so read a rate with its n beside it. Reaching a stage means evolving into a form of that stage; Stage 1 is every life.

Guarantee: at least 30 lives per race. 0 extra top-up bots ran (their first life is forced to the short race; they are in this table only, not in the tables above or below). Lives from top-up bots are counted in n.

| Race | Lives (n) | of which top-up | Died | Turning ended | Stage 2 | Stage 3 | Stage 4 | Stage 5 | Stage 6 | Apex | Median play h to Stage 2 | to Stage 3 | to Stage 4 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| human | 139 | 0 | 50 | 89 | 136 (98%) | 76 (55%) | 72 (52%) | 46 (33%) | 0 (0%) | 0 (0%) | 3.1 | 4.5 | 24.5 |
| slime | 39 | 0 | 33 | 6 | 29 (74%) | 18 (46%) | 1 (3%) | 0 (0%) | 0 (0%) | 0 (0%) | 1.8 | 18.2 | 98.0 |
| mycelium | 54 | 0 | 49 | 5 | 33 (61%) | 29 (54%) | 4 (7%) | 0 (0%) | 0 (0%) | 0 (0%) | 2.6 | 3.8 | 9.9 |

## Skills unlocked per life

Per life (catalog skills + race skills): mean 10.0, median 10.5, p10 3.0, p90 16.0, max 20. Catalog skills alone: median 8.0. Spec target: 10–20 per typical life, from a catalog of 200+.
The starter catalog has only 21 skills, so the upper range is out of reach by construction.

| Personality | Lives | Median skills | Mean |
|---|---|---|---|
| fighter | 162 | 10.0 | 9.4 |
| explorer | 19 | 16.0 | 15.7 |
| crafter | 20 | 11.0 | 11.3 |
| peaceful | 12 | 3.0 | 3.6 |
| casual | 19 | 12.0 | 12.2 |

Share of lives that earned each skill (spec telemetry: over 80% is too easy, under 1% too obscure):

| Skill | Lives | Share |
|---|---|---|
| Ember Touch (#1) | 10 | 4.3% |
| Frost Grip (#2) | 11 | 4.7% |
| Static Palm (#3) | 14 | 6.0% |
| Stone Skin (#4) | 172 | 74.1% |
| Shadow Meld (#6) | 7 | 3.0% |
| Light Flare (#7) | 20 | 8.6% |
| Power Strike (#8) | 151 | 65.1% |
| Steady Aim (#10) | 56 | 24.1% |
| Parry (#11) | 188 | 81.0% ⚠ too easy |
| Battle Cry (#19) | 197 | 84.9% ⚠ too easy |
| Fire Resistance (#24) | 78 | 33.6% |
| Cold Resistance (#25) | 128 | 55.2% |
| Pain Tolerance (#27) | 125 | 53.9% |
| Fear Resistance (#28) | 83 | 35.8% |
| Endurance (#35) | 110 | 47.4% |
| Danger Sense (#42) | 102 | 44.0% |
| Scent Tracking (#46) | 157 | 67.7% |
| Flame Burst (#81) | 0 | 0.0% ⚠ too obscure |
| Searing Lance (#82) | 3 | 1.3% |
| Ember Trail (#83) | 0 | 0.0% ⚠ too obscure |
| Devourer (#137) | 35 | 15.1% |

## Soul Essence

Essence earned per life (died and turning-ended together): mean 604.0, median 512.1, p90 1307.6, max 1711.9. Total across the run: 140136.
Death imprints (free): 99. Imprints bought per life: mean 3.9, median 4. Spec target: one or two meaningful imprints per life.
Final soul depth: mean 1.0, max 3. A life near stage 4 / level ~35 should earn about 400 Essence; the sim's median stage-4 life earned 629.7.

| Personality | Ended | Median Essence | Mean Essence |
|---|---|---|---|
| fighter | 162 | 376.9 | 529.2 |
| explorer | 19 | 1318.8 | 1241.3 |
| crafter | 20 | 520.7 | 585.8 |
| peaceful | 12 | 512.0 | 471.2 |
| casual | 19 | 644.3 | 708.2 |

Rebirth draw (all lives):

- Human: 139 lives (59.9%)
- Mycelium: 54 lives (23.3%)
- Slime: 39 lives (16.8%)

## Race parity (PvE)

Progression speed = life levels gained per play hour, over all lives of the race. Spec target: no race more than 25% behind the average.

| Race | Lives | Levels per play hour | vs average |
|---|---|---|---|
| Human | 139 | 0.49 | -53.7% ⚠ more than 25% behind |
| Mycelium | 54 | 1.16 | 8.9% |
| Slime | 39 | 1.55 | 44.8% |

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
| Pacing — where lives end | most between stages 3 and 5 | 53.0% | PASS |
| Life length | median about 12 h, most between 6 and 25 h | median 52.9 h, 16% between 6 and 25 h, 57% of lives died | FAIL (see the by-personality table: Fighters die often, the others rarely) |
| Evolution branches that need parties, settlements or factions | — | 45 of 70 forms | not testable yet |
| Races (PvE) | none >25% behind average | at least one race behind | FAIL |
| Skills per life | 10–20 | median 10.5 | PASS |
| Imprints per life | 1–2 | median 4 | FAIL |
| Time to kill | Numbers tab | see table above | PASS |
| Griefing, economy, settlements, tuner, API cost | — | not simulated until later phases | n/a |

A miss names its cause in the tables above. Constants the spec does not give live under `assumed` in `data/config.json`; nothing was tuned to make a row pass except as the README's calibration note says.
