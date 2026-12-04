# Playstyle audit: Stage 2 branches under the top-three rule

Numbers tab: every race tree must let each main playstyle reach at least one Stage 2 branch. This audit reads the data and changes nothing. The playstyle-to-action mapping is assumed (see `tools/playstyle_audit.py`); a tag counts as reachable when some action of that playstyle earns it, so "yes" means possible, not likely.

Playstyle tags used: **combat**: combat, melee, ranged; **magic**: combat, fire, light, lightning, magic, movement, water; **crafting**: acid, crafting, growth, poison, trade; **social**: performance, social, sound, trade; **exploration**: exploration, scholarship, sense; **peaceful**: growth, healing, meditation, mercy, taming.

## human

| Stage 2 branch | Condition | combat | magic | crafting | social | exploration | peaceful |
|---|---|---|---|---|---|---|---|
| enlightened | top-3: mercy or meditation | – | – | – | – | – | yes |
| hero | top-3: combat; towns_defended ≥ 1 | yes | yes | – | – | – | – |
| noble | top-3: social or trade | – | – | yes | yes | – | yes* |

**Cannot reach any Stage 2 branch:** exploration.

## slime

| Stage 2 branch | Condition | combat | magic | crafting | social | exploration | peaceful |
|---|---|---|---|---|---|---|---|
| greater_slime | absorbs ≥ 50 | yes | yes | – | – | – | – |
| acid_slime | top-3: poison or acid | – | – | yes | – | – | yes* |
| crystal_slime | locked (needs systems Phase 1 lacks) | not testable yet | not testable yet | not testable yet | not testable yet | not testable yet | not testable yet |

**Cannot reach any Stage 2 branch:** social, exploration, peaceful.

## mycelium

| Stage 2 branch | Condition | combat | magic | crafting | social | exploration | peaceful |
|---|---|---|---|---|---|---|---|
| sporeling | top-3: healing or growth | – | – | yes | – | – | yes |
| rotweaver | top-3: absorb or decay | yes | yes | – | – | – | – |
| rootnet | top-3: earth or exploration | – | – | – | – | yes | – |

**Cannot reach any Stage 2 branch:** social.

## Summary of gaps

| Race | Playstyles with no Stage 2 branch |
|---|---|
| human | exploration |
| slime | social, exploration, peaceful |
| mycelium | social |

`yes*` = reachable only if Peaceful play includes persuading or brewing (the Simulation tab lists persuade for Peaceful; whether brewing fits "never kill" is a call for the designer). A playstyle whose only branches are starred is listed as a gap in the strict reading.

Notes. (1) Every kill adds the `combat` tag, so a magic bot qualifies for a combat-keyed branch (Human hero, Slime greater_slime, Mycelium rotweaver) without any branch asking for magic: no Stage 2 branch in any race is keyed on magic or an aspect, so magic has no branch of its own. (2) Human has no branch for exploration, Slime has none for social, exploration or peaceful play, Mycelium none for social. (3) Crystal Slime has no rule yet, so it is not testable.

Any fix (a new branch, a changed condition) is a design decision and is left to the designer. No tree was changed.
