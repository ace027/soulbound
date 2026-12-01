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

100 bots (45 Fighter, 27 Explorer, 28 Casual: the spec's 25/15/15 shares renormalised) play 90 simulated days. Each bot gets a play schedule (casual 1 h/day, regular 2.5, hardcore 6) separate from its personality. Bots pick actions (hunt, explore, meditate, help, craft, travel, rest); the Rules library resolves them. Falls follow the spec: a one-hour revival window, ally revival, or letting go; then distillation, imprints and a weighted rebirth. A new soul's first life is Humanoid.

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

- Races: **Human**, **Slime** (full trees from the Races tab) and **Mycelium**. The Races tab read ended before the Spirit trees, so Mycelium's tree is marked `"source": "assumed"`.
- 21 skills with their real catalog numbers (18 Basic/Unique plus Ember Touch's three Advanced evolutions).
- 20 creatures in 5 families (beasts, monsters, undead, elementals, spirits and fae) from the Bestiary, across 6 regions from the World tab.
- Names live in `strings.en.json`; every file has a `schemaVersion`; `data/schemas/` holds JSON Schemas that the tests validate every data file against.

## Known limits (read the report with these in mind)

- **31 of 52 evolution forms are locked** (`"rule": null`): they need armies, factions, oaths, apprentices or Mythic foes. So no bot reaches Stage 6 or the apex, and the "apex in ~70 h" target cannot be judged yet. Stage 6 also needs a solo Champion kill, which the time-to-kill targets make a party fight.
- Skills per life are judged against a 21-skill catalog, not the spec's 200+.
- No parties, economy, PvP, factions or settlements (phases 2 to 4). Birthrights, titles and oaths are not modelled.
- Soul-quest and affinity-memory effects are simple (a banked starting affinity that decays at the normal half-life).

## Calibration log

The first run killed every bot in about four play hours, and later runs stalled at Stage 3, so a few `assumed` constants were adjusted once each. They are listed with before/after values in `assumed._calibrationLog` in `config.json`. Nothing was tuned to make a row pass beyond that: enemy XP was set once from the Stage 2 target (3–4 h), and enemy HP only so that time-to-kill meets the Numbers tab. Every remaining miss is in the report.

## Baseline result (seed 42)

See `reports/phase1-baseline.md`. In short: Fighters track the spec's pacing (Stage 2 at 4.3 h, Stage 3 at 7.4 h, Stage 4 at 9.9 h, Stage 5 at 15.8 h against targets of 3–4, ~6, ~8, ~17); Explorers and Casuals are several times slower; 60% of ended lives stop between Stages 3 and 5; Essence for a Stage 4 life is about 463 (spec: about 400). Misses: lives that end are long, so they buy about 5 imprints (target 1–2), and the apex and Stage 6 are unreachable for the reasons above.
