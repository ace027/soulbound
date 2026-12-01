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
- Novelty context includes region, a 5-level band of the foe's level, pack size, HP bucket and day/night, so a long life keeps meeting "new" situations.
- Skill rules read counters, not text: the validator rejects a rule that names a counter the simulator never emits.

## Content

- Races: **Human**, **Slime** and **Mycelium**, each with its full evolution tree from the Races tab (24 + 22 + 24 forms). Where a condition has a close counter the rule uses it (Puffcap: `spares` 20, Mold Mat: `form_kills` 30, Deep Mat: `discoveries` 10, Glowcap: `heals` 30, Deep Root: `regions_visited` 3, Heart of the Network: `regions_visited` 6); the rest are locked (`rule: null`). Those six counter rules are proxies, not exact matches.
- 21 skills with their real catalog numbers (17 Basic, Devourer, and Ember Touch's three Advanced evolutions).
- 20 creatures in 5 families (beasts, monsters, undead, elementals, spirits and fae) from the Bestiary, across 6 regions from the World tab.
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
- **Mycelium now evolves** once bots steer toward their race's branches: of 39 Mycelium lives (29 from top-up bots) 26 reach Stage 2 and 8 reach Stage 4, none Stage 5 (seed 42, see `reports/phase1-baseline.md`). Peaceful bots never hunt, so they cannot die; hazards only fire during hunts.
- **Static Palm** cannot be earned: it needs lightning affinity, and the Storm Elemental lives in Stormcrown, which is not one of the six starter regions. The validator warns about it. Ember Trail and Flame Burst need mastery 10 on Ember Touch with a matching usage log, which no life reached.
- Skills per life are judged against a 21-skill catalog, not the spec's 200+.
- No parties, economy, PvP, factions or settlements (phases 2 to 4). Birthrights, titles and oaths are not modelled.
- Soul-quest and affinity-memory effects are simple (a banked starting affinity that decays at the normal half-life).

## Calibration log

The first run killed every bot in about four play hours, and later runs stalled at Stage 3, so a few `assumed` constants were adjusted once each. They are listed with before/after values in `assumed._calibrationLog` in `config.json`. Nothing was tuned to make a row pass beyond that: enemy XP was set once from the Stage 2 target (3–4 h), and enemy HP only so that time-to-kill meets the Numbers tab. Every remaining miss is in the report.

## Baseline result (seed 42)

See `reports/phase1-baseline.md` (and `.json`). 100 bots, 90 days, 144 lives: 44 ended in a death and 100 were still alive when the turning closed.

- **Pacing.** Measured, not tuned (the x10 event XP is assumed). Across all lives, median play hours to Stage 2/3/4/5 are 5.0 / 10.9 / 25.5 / 20.9 (targets 3-4, ~6, ~8, ~17): Stages 2-4 read SLOW. Fighters reach Stage 2 at 3.3 h and Stage 3 at 5.0 h. No bot reaches Stage 6 or the apex, so those targets cannot be judged.
- **Where lives end.** 84.7% of lives (70.5% of deaths) end between Stages 3 and 5.
- **Skills.** Median 17 per life (catalog plus race skills), inside 10–20, from a 21-skill catalog. The telemetry flags nine skills as earned by over 80% of lives and three as never earned (Static Palm, Flame Burst, Ember Trail).
- **Essence.** A Stage 4 life earns about 463 (spec: about 400). The median life earns about 1,470, because a form whose deed is locked keeps leveling (the spec allows waiting): 128 of 144 lives ran well past their form's gate, up to the life-level cap of 124.
- **Misses.** Imprints per life: median 6 against a target of 1–2, for that same reason. The apex target is untestable until the locked branches exist. Time-to-kill and race parity pass: Human is the slowest race (11.5% behind the average), Slime the fastest (18% ahead).
