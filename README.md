# The Soulbound Chronicles — Phase 1 simulator

A headless simulator for one life, start to finish: affinity, skill unlocks, mastery, XP and form levels, evolution gates, combat by formula, death, the revival window, Soul Essence, imprints and rebirth. It follows the design spec's Simulation, Numbers and Main (Technology, Data format) tabs.

```
src/Soulbound.Rules   rules library, no engine dependency (the future game server runs on it too)
src/Soulbound.Sim     console app: bots, simulated clock, report
tests/                xUnit: formulas vs the spec's worked examples, engine, data, determinism
data/                 config.json, races, skills, creatures, regions, tags, strings, schemas/
reports/              the baseline run (seed 42, 100 bots, 90 days)
```

## Run it

Needs the .NET 8 SDK.

```
dotnet test
dotnet run -c Release --project src/Soulbound.Sim -- --seed 42 --bots 100 --days 90 --out out
```

Writes `out/report.md` and `out/report.json` (about 10 s). Same seed, same report, byte for byte; each bot owns its own `Random`, so the parallel run matches a sequential one (both are tested).

## What the run does

100 bots (31 Fighter, 19 Explorer, 19 Crafter, 12 Peaceful, 19 Casual: the spec's 25/15/15/10/15 shares renormalised) play 90 simulated days, plus top-up bots so every race has at least 30 lives (the first life is always Humanoid, so Slime and Mycelium need them). Each bot gets a play schedule (casual 1 h/day, regular 2.5, hardcore 6) separate from its personality. At birth a bot picks a target branch in its race's tree, weighted by personality, and steers toward its conditions. Bots pick actions (hunt, explore, meditate, spare, heal, persuade, craft, trade, tend, brew, travel, rest); the Rules library resolves them. Every affinity event also grants XP (weight x 10 x tier multiplier; the x10 is assumed). Race evolution reads the Form tally (affinity since the last evolution). Falls follow the spec: a one-hour revival window, ally revival, or letting go; then distillation, imprints and a weighted rebirth. A turning closing is a peaceful passing (World tab), so every life still alive on day 90 is distilled too, with no death imprint.

## Where each spec number lives

`data/config.json` has two sections.

- `spec`: every constant from the Numbers tab (time, XP curve, stage gates, start stats, form multipliers, affinity, mastery, ranks, combat, Will, spirits, power budgets, Essence and imprints, item quality).
- `assumed`: everything the spec does not give but the simulator needs (enemy stats and XP, attack rates, hazard, revival odds, bot behaviour, Essence spending). Misses are reported against these, not hidden by them.

Formulas are pure functions in `Formulas.cs`. `FormulaTests.cs` checks them against the spec's examples: the XP totals table (6,686 / 13,373 / 20,059 / 63,498 / 106,937 / 379,269, plus ~423k at the apex cap), life levels 10/19/28/47/66/105/124, level factor 5.305 at the cap, `Power × 4 × level factor × (1 − mitigation)`, the 75% mitigation cap, Will costs 11.6/15.8/21.4/31.2, the mastery and rank tables, soul depth cost, and Essence.

## Decisions the spec left open

- Mitigation uses the **defender's** level factor.
- Risk: start at 1, ×2 below 25% HP, then +0.25 per extra foe and +0.5 per level the foe is above you, capped at 3.
- Per-form reset: reaching stage N means every earlier gate was cleared (9/9/9/19/19/39 level-ups), so life level never resets and evolving never weakens a character.
- Waiting is allowed: a form past its gate but short of its deed keeps leveling.
- Novelty context is `action:target:region` (Scout adds day/night and weather), so a long life keeps meeting "new" situations only by going somewhere or doing something new.
- Skill rules read counters, not text: the validator rejects a rule that names a counter the simulator never emits.

## Content

- Races: **Human**, **Slime** and **Mycelium**, each with its full evolution tree from the Races tab (24 + 22 + 24 forms). Where a condition has a close counter the rule uses it (Puffcap: `spares` 20, Mold Mat: `form_kills` 30, Deep Mat: `discoveries` 10, Glowcap: `heals` 30, Deep Root: `regions_visited` 3, Heart of the Network: `regions_visited` 6); the rest are locked (`rule: null`). Those six counter rules are proxies, not exact matches.
- 21 skills with their real catalog numbers (17 Basic, Devourer, and Ember Touch's three Advanced evolutions).
- 23 creatures in 5 families (beasts, monsters, undead, elementals, spirits and fae) from the Bestiary, including three lightning creatures (Storm Hawk, Spark Elemental, Thunderhorn Stag), across 40 regions: the 6 starter regions from the World tab plus 34 more (`tools/grow_map.py` generates them).
- Names live in `strings.en.json`; every file has a `schemaVersion`; `data/schemas/` holds JSON Schemas that the tests validate every data file against.

## The validation gauntlet

The Main tab says hand-written catalog entries pass the same ten checks as generated ones (Generated Content tab). `ContentValidator` enforces what can be checked in plain code today and says so for the rest:

| # | Check | Status |
|---|---|---|
| 1 | Schema | enforced: known tiers, systems, tags, counters, skills, races, creatures, regions; every name has a string |
| 2 | Laws | partly: spirits cannot be given Will techniques; rank gates and declared conflicts wait for fields the data does not carry yet |
| 3 | Tags | enforced: a magic skill's tags must contain its aspect or a compound of it |
| 4 | Pricing | enforced: power inside the tier budget; passives carry no power |
| 5 | Uniqueness | enforced: no two skills differ in fewer than 2 recipe parts |
| 6 | Unlock rule | enforced: rules name real tags and counters; a tag nothing can produce is a warning |
| 7 | Graph fit | enforced: one tier up per evolution, no cycles; skills with no link are a warning |
| 8 | Simulation | not in the validator: the report's time-to-kill table and the bot run play that role |
| 9 | Lore and naming | partly: names exist and are unique; lore and tone need a human |
| 10 | Interactions | not yet: the Skill Interactions tab is a later phase |

## Known limits (read the report with these in mind)

- **45 of 70 evolution forms are locked** (`"rule": null`): they need armies, factions, oaths, apprentices or Mythic foes. So no bot reaches Stage 6 or the apex, and the "apex in ~70 h" target cannot be judged yet. Stage 6 also needs a solo Champion kill, which the time-to-kill targets make a party fight.
- **Mycelium now evolves** once bots steer toward their race's branches: of 39 Mycelium lives (29 from top-up bots) 26 reach Stage 2 and 8 reach Stage 4, none Stage 5 (seed 42, see `reports/phase1-baseline.md`). Environmental hazards (Numbers tab) now fire during any outdoor action, so every personality can die; none strike in Sanctuary regions.
- **Static Palm** can now be earned (lightning creatures live in the Stormspire region cluster): 9 of 116 lives in the seed-42 run. Ember Touch, Frost Grip, Shadow Meld and Light Flare dropped to 0 or 1 life each after the map grew (see `reports/run7-stage2-diagnosis.md`). Flame Burst, Searing Lance and Ember Trail need mastery of Ember Touch, which no life reaches.
- Skills per life are judged against a 21-skill catalog, not the spec's 200+.
- No parties, economy, PvP, factions or settlements (phases 2 to 4). Birthrights, titles and oaths are not modelled.
- Soul-quest and affinity-memory effects are simple (a banked starting affinity that decays at the normal half-life).

## Calibration log

The first run killed every bot in about four play hours, and later runs stalled at Stage 3, so a few `assumed` constants were adjusted once each. They are listed with before/after values in `assumed._calibrationLog` in `config.json`. Nothing was tuned to make a row pass beyond that: enemy XP was set once from the Stage 2 target (3–4 h), and enemy HP only so that time-to-kill meets the Numbers tab. Every remaining miss is in the report.

## Baseline result (seed 42)

See `reports/phase1-baseline.md` (and `.json`) for the full tables, `reports/playstyle-audit.md` for which playstyles can reach which Stage 2 branch, and `reports/run7-stage2-diagnosis.md` for the Stage 2 investigation. 100 bots, 90 days, 232 lives: 132 ended in a death (99 in combat, 33 to hazards) and 100 were still alive when the turning closed.

- **Branch rule.** A branch condition on an affinity holds when that affinity is in the top three Form affinities (spec, "Matching a branch").
- **Pacing.** Share of all lives reaching Stage 2 by 5 / 10 / 20 / 40 play hours: 67% / 75% / 83% / 85%. Stage 3: 28% / 35% / 42% / 49%. Stage 4: 4% / 8% / 16% / 25%. Stage 5: 0% / 3% / 9% / 14%. Stage 6 and the apex are marked not testable yet. These shares are over all lives, and Fighter lives are now 70% of them (they die and are reborn), so they mostly track Fighters.
- **Stage 2 vs Fighter (median 2.1 h).** Casual 1.5x (within 50%), Crafter 1.9x, Explorer 2.1x, Peaceful 5.6x. Every Explorer, Crafter, Casual and Peaceful life now reaches Stage 2. Without risk appetite the ratios were Explorer 1.3x, Crafter 1.4x, Casual 1.2x, Peaceful 3.6x; appetite makes Fighters faster and the rest fall behind. See the diagnosis file for the step-by-step table.
- **Life length (target: median about 12 h, most between 6 and 25).** Fails over all lives: median 52.9 h, 16% between 6 and 25 h. Lives that died have a median of 13.0 h. Fighters die in 81% of lives; every other personality dies in 0 or 1 lives out of about 20. Non-fighters spend 0 to 19% of their hours hunting and choose fights by predicted HP left, so few meet a lethal fight. The appetite values are assumed, so read this as a result of those values.
- **Defeat rule.** Exercised: 584 party fights, 36 won, all 36 met the rule.
- **Skills.** Median 11 per life. Static Palm is earned by 14 lives (6.0%).
- **Misses.** Imprints median 4 against 1-2; races differ (Stage 4 reached by 52% of Human lives, 3% of Slime, 7% of Mycelium).
