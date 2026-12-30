---
name: add-skill
description: How to add a skill from the Skill Catalog to the playable game of The Soulbound Chronicles, from the design spec to a working, tested skill that players can earn. Use it whenever the task is to add, build or change a fighting skill, a passive, a movement skill or a weapon technique, to make a listed skill "do something" in a fight, or to add the deed that earns one, even if the person only names the skill (such as Backstab or Adrenaline). It also covers judging whether a skill can be built yet. For a new bolt or another woven spell, use it for the checks and read LiveMagic.cs for the spell itself. Not for birthrights, race skills or evolutions.
---

# Add a skill to the game

A skill is done when a player can earn it from creatures already in the game, feel what it does, and read about it on its card, and when the simulator hasn't noticed any of it.

The rules decide everything in `src/Soulbound.Rules`. The client in `client/game` only says what touched what, and shows the result. Never put a rule in the client.

## 1. Read the design first

- Open the **live design spec** (the link is in the project instructions). The copies in the project files are older. Read the skill's row in the Skill Catalog, then what the Battle Will or Magic tab, the Numbers tab, Triggers and Stacking say about it. Look for the skill in the Bestiary too: some creatures teach one.
- Write down the catalog's **number, tier, active or passive, how it is earned and its effect, word for word**. Those are settled.
- Check it can be built. A skill needs a creature that lets you earn it and something real to act on. Stop and say so if it needs a system that isn't there (allies, bows, shields, stealth, bleeding). `Life.Counter` and `LiveCounters` show what is counted today.

## 2. Bring what is open to review

The catalog says "speed while HP is low", not how much. List every number and meaning you have to invent, each with one recommendation and its reason, and send the list to the review thread **before building**. The limits you have to stay within:

| | Basic | Advanced |
|---|---|---|
| Power at most | 8 | 14 |
| A passive's bonus at most | +10% | +20% |

- Will cost follows from power: 6 + 0.7 × power. Don't choose it. A spell or wind move costs motes instead.
- Bonuses from skills add together, then multiply with states such as Battle Cry. Two effects with the same name never stack.
- An effect that is set off by another must not set off more, so a counter doesn't earn Will.
- **Ask how the deed could be farmed.** Standing at low health, tapping a key or leaving a fight over and over must not teach anything. A foe's own blow is a good condition.
- **Never pick a number to make a test or a dungeon result come out right.** If a result looks bad, report it.

Keep a list of what the spec doesn't say. It goes into the pull request.

## 3. Write the data

| File | What goes in |
|---|---|
| `data/skills.<system>.game.json` | The skill, copied from one like it. `system` is will, magic or none (`general`). Every file with `.game.` in its name is for the played game only, and the simulator never sees it |
| `data/strings.en.json` | `skill.<id>.name`, `.effect` and `.unlock` in the catalog's words, and `.now`: what it does **here**, in plain words. Keep the file in alphabetical order |
| `data/config.json`, `assumed.liveTechniques.skills` | A block with this skill's numbers. Nothing is typed into the code |
| `data/creatures.game.json` or `creatures.json` | `teaches`, if the Bestiary says so |
| `data/tags.json` | Only if the catalog's tag is missing. It also needs `tag.<id>.name` in the strings |

In a `.now` text, `{heal}` is the number called `heal` in the skill's block, `{heal%}` is the same as a percentage, and `{price}` is what it costs. So a card can't say something else than the game does. Every number a player should know belongs in it, and so does any part of the catalog's effect that isn't built.

If the skill's number, power, cost and price are all that changes, stop here: an active skill with `power` and the tag `melee` is already a strike that staggers, for a shorter time whenever it is repeated on the same foe. Its block can hold `seconds`, `staggers` (0 or 1) and `ignoresArmor` (0 or 1).

A skill that costs motes goes into `skills.magic.game.json`, also when it isn't a bolt. Its price is 1 + 0.9 × power motes, never under 4.

## 4. Count the deed

1. Add a name to `LiveCounters` in `Birthrights.cs`, **and to its `All` list**. A rule can only use counters listed there.
2. Bump it where it happens: `Life.Bump(LiveCounters.YourDeed)`. The hooks are already called from `LiveCombat`:

| Moment | Hook in `LiveTechniques.cs` |
|---|---|
| A guard stops a blade or a body | `Stopped` |
| A swing lands | `SwingLanded` |
| Any blow or spell of the player's landed, and may have killed. Knows if it came from behind | `CountBlow` |
| A blow got through and the player stands | `AfterBlow` |
| A foe's attack found nothing, or was dodged | `Baited` |
| The fight is over | `CountEscape` |
| Every step of time | `CatchBreath` |

Skills are earned when a fight ends, or at once in peace if you call `CheckUnlocks` as `CatchBreath` does.

## 5. Build the effect

Put it in `src/Soulbound.Rules/LiveTechniques.cs`, under a heading of its own.

- Read numbers with `Number("your_skill", "name")`.
- **A passive asks `Stirs(id)` at its moment.** That is false if the life doesn't know it or it has gone dormant, and it wakes a dormant one for next time. Ask it last, after every other condition: asking counts as using it.
- When a passive does something the player should notice, raise `SkillStirred`.
- Count a use with `CountUse(id)`, so mastery grows.
- A passive that works **for a while** needs a beginning and an end. Ask `Stirs` once when it begins and remember the answer, as `FeelAdrenaline` does. Asking every frame would count hundreds of uses.
- A passive that makes blows stronger goes into `SkillDamage`, through `Bonus`. One that makes the player faster goes into `SkillSpeed`. There the bonuses add up as the spec wants.
- What lessens a blow has an order. Armor, guard and Battle Cry come first, Mana Shield last. Whatever looks at health looks after all of them.
- Reset what lasts for one fight in `EndFight`, and what must not follow a fallen player where the life ends.
- An active skill that isn't a strike needs a line in `WorksHere`, and its own branch in `StartSkill`.
- A skill with a wait between two uses needs a line in `Resting`. Return `SkillUse.NotReady`, and the bar dims it by itself.

## 6. Test the rules

In `tests/Soulbound.Rules.Tests/LiveTechniqueTests.cs`, write for each skill:

- the deed: what counts, that it counts once, **and what must not count**;
- the effect against the same moment without the skill, with the same seed;
- every limit from the review, such as "at most once in a fight".

Then add the id to the lists in the shared tests, which cover the tier's caps, the card's text, dormancy and the simulator. Take a foe that can't fell the player by accident: a strong blow in a test about something else ends the fight.

```bash
dotnet test tests/Soulbound.Rules.Tests --filter LiveTechnique
```

## 7. Show it

- **A strike** gets a line in `StrikeLook` in `Player.cs`: which swing, when the blade is highest, when it falls. The blow must land before the strike's `seconds` are over. Without a line it looks like Power Strike.
- **A passive** gets a line in `OnSkillStirred` in `Techniques.cs`: a ring, a flash or a word. Short, and in the color of what it does.
- **A move** goes through `Player`, which walks with the physics engine. It must stop at walls, sealed doors and the edge of a room, like the dodge does. Don't set a position by hand. Give the skill's block `meters` and `seconds`, and it already is a leap: `LeapMeters` tells the client, and `Player.Leap` measures the way it has gone. Say which way it goes there.
- **Something that lasts** shows its seconds under the health bar, beside Battle Cry. The bar has no room for a second row.
- **The test bot** needs to know when to use an active skill: a line in `Skill` in `Bot.cs`. Without one it uses it on any foe within 5 m, which is wrong for a leap or a shield, and then the dungeon measures the bot's mistake.

## 8. Try it in the world

Add two methods to `client/game/scripts/TechniqueTrials.cs`: `EarnX` earns it by its deed from real creatures, `UseX` uses it and checks what changed. A skill without them fails the run. Take one `Picture` at the moment it happens. Run the whole of `--techniques` too, not only your skill: a trial must not depend on the ones before it.

```bash
dotnet build client/game
"$GODOT" --headless --path client/game --fixed-fps 60 -- --techniques --only=your_skill
"$GODOT" --path client/game --resolution 1280x720 --fixed-fps 60 -- --technique-shots=FOLDER --only=your_skill
```

The first time in a new folder, run `"$GODOT" --headless --path client/game --import`. Take pictures of two skills at a time at most, or they run out of time. Look at the picture yourself: can you tell what happened without reading the code?

If a trial fails, print what the foe and the player are doing before you change a rule. So far it was always the trial: a player who had fallen, a foe that had walked home, or a button press left over from before.

## 9. Check that nothing else moved

```bash
bash .claude/skills/add-skill/scripts/same-reports.sh   # the simulator's reports, byte for byte, about 40 seconds
dotnet test                                             # everything
"$GODOT" --headless --path client/game --fixed-fps 60 -- --controls
```

Then measure the dungeon with and without the new skills, on the same 20 seeds:

```bash
bash .claude/skills/add-skill/scripts/dungeon.sh your_skill,another_skill          # add --spells to give both sides the bolts
```

Report the median and the 90% range of the difference. If the range crosses zero, write "no clear effect". Report it, and don't tune.

If one of the skills is for something else than the others, such as a spell, also measure it alone. A crowd of skills hides what one of them does. The end of each line in `$OUT` says how often each skill was used. A skill the bot never used hasn't been measured. When all skills together change the result, measure the likeliest one alone to find out which it is: with no bolts to pay for, Mana Shield was up for most of a run and was the whole difference.

## 10. Hand it over

- Update "Skills in a fight" in `client/game/README.md`, and `assumed._calibrationLog` in `data/config.json`.
- Open a draft pull request to `dev` with what each skill does, the numbers that were approved, the checks and their results, and what the spec leaves open.
- Correct this file with what this round taught you, in the same pull request.

## What went wrong before

| What happened | What to do |
|---|---|
| The simulator's text report changed although its numbers didn't | Use `ContentSet.SimulatedSkills` in `Soulbound.Sim`, never `Skills` |
| A rule was refused when the data loaded | The counter was missing from `LiveCounters.All` |
| A heal hid the blow that set it off, so a trial waited for a second one | Compare with the health before, in both directions |
| A leap went two meters too far | Stop it by the way it has gone, not by the clock |
| A trial's player fell before the deed was done | Heal them on every step, and use `Standing()`, which says so |
| A gamepad could reach a button but not press it | Godot binds no gamepad button to `ui_accept`. `Main` does now. Try every new page in `--controls` with a gamepad |
| Eight long names pushed the bar off the screen | `Hud` makes the row smaller. Check with `--techniques --only=bar` |
| The dungeon run said every bot was stuck | `GODOT` wasn't set. The script now stops |
| A check of "10% more damage" failed now and then | Blows vary by 15% either way. The trials use `EvenLuck`, so compare one blow with one blow and check the exact ratio with `Times`. Never widen the limits |
| Pictures took minutes | Draw only the frames that are saved, as `Picture` does |
| Simulator tests failed with "unknown bot action" | `assumed.bots.actionTags` is also the list of what bots may choose to do. The tags of a deed that only the played game knows belong to its own block in `spec` |
| A new thing pushed the potions off the belt | The belt shows the first four in the order of `items.json`, so new things go after the potions |
