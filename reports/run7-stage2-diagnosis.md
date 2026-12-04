> **Evidence level.** Every counterfactual in this file (A to H, I, J, K) is a single seed-42 run at 100 bots. Per the spec ("Sample size and comparisons") that is debugging evidence only and was not re-tested in a 20-seed batch. The batch comparison is `reports/batch-compare-run7-run8.md`.

> Note: tables A–D below were run before the content counts were tripled. The addendum at the end and `phase1-baseline.md` reflect the shipped config.

# Run 7: why Explorer and Peaceful bots miss the Stage 2 target

Question: are Explorer and Peaceful bots within 50% of the Fighters' time to Stage 2 (median at most 1.5x Fighter)?
**No.** Fighter median 3.4 h; Explorer 17.4 h (5.2x, and only 2 of 20 lives got there); Peaceful 42.7 h (12.7x, 2 of 12).

Nothing was changed to fix this. The x10 XP factor is untouched. These are counterfactual runs of the same seed (42), each changing only the bot settings named, with the shipped config unchanged. `bots.personalities.*.roamWhenSteered` is a new knob that defaults to 0.

| Run | Explorer reached Stage 2 | Explorer median h | Peaceful reached Stage 2 | Peaceful median h |
|---|---|---|---|---|
| Shipped (steering 0.6, no roaming) | 2 of 20 | 17.4 | 2 of 12 | 42.7 |
| A: steering 1.0 | 13 of 19 | 13.5 | 0 of 12 | – |
| B: steering 1.0, 20% of steered steps spent moving on | 19 of 20 | 17.7 | 12 of 12 | 7.6 |
| C: steering 0.6, 20% roaming | 2 of 19 | 2.5 | 10 of 12 | 67.3 |
| D: steering 1.0, 50% roaming | 19 of 19 | 42.0 | 12 of 12 | 42.2 |

Fighters are identical in every run (43 of 46, 3.4 h).

## What the runs show

1. **It is not XP volume for the shipped bots.** The lives that never evolved had plenty of levels: Explorer median level 46 after 227 play hours, Peaceful 24 after 159 h (the Stage 2 gate is level 10). They missed the form *condition*.
2. **Bots, first cause.** All of those lives are Human. Human Stage 2 forms read top affinity: Enlightened (mercy or meditation), Hero (combat + a town defended), Noble (social or trade). Every non-reaching life had **exploration** as its top Form affinity (Explorer: 18 of 18, Peaceful: 10 of 10; e.g. `exploration 5185, combat 3715, melee 3508`). Fresh discoveries, region arrivals and scouting keep paying 10 and 2 weight with full novelty across a 40-region map, while every goal action saturates. Steering harder (A, B) makes the goal tag win: Peaceful goes from 17% to 100% reaching Stage 2.
3. **Bots, second cause: staying put starves XP.** In A the Peaceful bots had the right top affinity but sat at level 5 to 7 after 90 to 227 hours, because a steered bot repeated the same few contexts in one region (spare, persuade, meditate: novelty fell to 0.25 or less). Moving on to new regions (B) fixed it. Too much moving (D) costs time.
4. **Rules, remaining gap.** Even with the best bot behaviour (B), Peaceful is 2.2x and Explorer 5.2x the Fighter time. Per play hour, combat earns far more XP than any peaceful action: Fighters about 31,000 XP/h while hunting (about 16,000 averaged over everything they do), against about 500 to 3,100 XP/h for peaceful actions (Peaceful averages 877 XP/h in B). Enemy XP was set once from the 3-4 h Stage 2 target, while event XP is `weight x 10 x tier`, with the 10 an assumed starting guess. The gap between the two is the x10 factor's job to close, and it was not touched.
5. **Rules: the Human tree has no exploration branch.** Only Mycelium's Rootnet reads exploration. A Human whose play is mostly exploration has no Stage 2 form that fits, whatever the bots do. That is a spec question, not a bot one.

## Side effects of the larger map worth knowing

Ember Touch, Frost Grip, Shadow Meld and Light Flare fell from 6 to 8 lives each (run 2) to 0 or 1 now. They need concentrated hunting of one aspect creature, which bots did by accident in a 6-region map. Adding ember sprites, tide elementals and shadow panthers to regions near the start barely moved it (1 life each), so the cause is not just distance. Bots do not seek an aspect on purpose. Not fixed here.
Fighter Stage 4 moved from about 12 h to 47 h after the map grew: elite duels (10 solo Elite/Champion wins) are spread over many more regions.

## Addendum: content counterfactual and the party model

**Content scarcity (counterfactual G).** Per-region NPCs, recipes, plots, resources, sneak targets and discovery sites ×3, seed 42, shipped bots.

| Personality | Stage 2 reach (before → after) | Median h | Stale-context share |
|---|---|---|---|
| Fighter | 43/46 → 47/50 | 3.4 → 2.9 | 40% → 32% |
| Explorer | 2/20 → 0/19 | 17.4 → – | 66% → 56% |
| Peaceful | 2/12 → 6/12 | 42.7 → 10.2 | 77% → 55% |
| Crafter | 19/19 → 19/19 | 5.4 → 4.8 | 70% → 52% |

Content scarcity was a real cause for Peaceful and Crafter, so the ×3 counts are now the shipped values (npcs 18, recipes 15, plots 15, resources 12, sneak targets 9, discovery sites 18). It did not fix Explorers: they still reach Stage 2 in 0 of 19 lives, so their problem is the rules/bot interaction described above (the exploration tally outruns the goal tag), not content. Peaceful is still 3.5× the Fighter median.

**Party model.** With `maxFightSeconds` 120, party fights time out or flee and none are won, so the Defeat rule rarely fires. With a 600 s cap (counterfactual F), 8 of 15 party fights were won and all 8 met the rule. Counter note: in the final shipped run the bots took 0 party fights, so the Defeat rule has no measured effect on pacing here. Hypotheses, not verified: the Fighter Stage 4 slowdown comes from map spread; the drop in elemental skills comes from nearby elemental creatures being too rare.

**x6 check (counterfactual H).** Counts doubled again: Peaceful reach stayed 6/12 (median 8.6 h), Explorer stayed 0/19, stale share fell only to 45% (Peaceful) and 49% (Explorer). Reach plateaus, so more content does not move Stage 2 reach; x3 stays.

**Evolution condition, not XP volume.** Explorers earn more XP per hour than Crafters (about 2,200 vs 1,300) but 0% reach Stage 2 versus 100% of Crafters. That points at the evolution condition (the top Form tag is not the goal tag). The Human tree has no exploration branch; that is a spec question for the owner, not a code fix.

## Run 8 addendum (single-seed steps superseded by the batch)

The step-by-step table that was here came from single seed-42 runs and is withdrawn: one seed cannot support those ratios. The batch (20 seeds, 1,000 bots, paired) in `reports/batch-compare-run7-run8.md` is the evidence:

- The top-three rule and the other run 8 changes took Explorer reach of Stage 2 from 1.1% to 99.3% (real, 20 of 20 paired seeds).
- Stage 2 vs the Fighter median is now Explorer 1.78x, Casual 1.88x, Crafter 2.07x, Peaceful 5.13x, all outside 50% with ranges that stay above 1.5x.
- The batch did not separate the top-three rule, the peaceful tier and risk appetite; that would take three more paired batches. What it does show is that Fighters got faster (2.5 h to 2.2 h) and much deadlier (35% to 78% of Fighter lives ended in a death).
