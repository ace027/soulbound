# Playstyle audit: Stage 2 branches under the top-three rule

Numbers tab: every race tree must let each main playstyle reach at least one Stage 2 branch. This audit reads the data and changes nothing. The playstyle-to-action mapping is assumed (see `tools/playstyle_audit.py`); a tag counts as reachable when some action of that playstyle earns it, so "yes" means possible, not likely.

Playstyle tags used: **combat**: combat, defense, melee, ranged; **magic**: combat, defense, fire, light, lightning, magic, movement, water; **crafting**: acid, crafting, growth, poison, trade; **social**: performance, social, sound, trade; **exploration**: exploration, scholarship, sense; **peaceful**: acid, growth, healing, meditation, mercy, performance, poison, social, sound, taming.

## human

| Stage 2 branch | Condition | combat | magic | crafting | social | exploration | peaceful |
|---|---|---|---|---|---|---|---|
| enlightened | top-3: mercy or meditation or exploration | – | – | – | – | yes | yes |
| hero | top-3: combat; towns_defended ≥ 1 | yes | yes | – | – | – | – |
| noble | top-3: social or trade | – | – | yes | yes | – | yes |

**Cannot reach any Stage 2 branch:** none.

## elf

| Stage 2 branch | Condition | combat | magic | crafting | social | exploration | peaceful |
|---|---|---|---|---|---|---|---|
| high_elf | top-3: magic or social | – | yes | – | yes | – | yes |
| wood_elf | top-3: ranged or exploration or growth | yes | – | yes | – | yes | yes |
| dark_elf | top-3: dark or stealth or cruelty | – | – | – | – | – | – |

**Cannot reach any Stage 2 branch:** none.

## dwarf

| Stage 2 branch | Condition | combat | magic | crafting | social | exploration | peaceful |
|---|---|---|---|---|---|---|---|
| runesmith | top-3: crafting or magic | – | yes | yes | – | – | – |
| shieldbearer | top-3: defense or honesty or mercy | yes | yes | – | – | – | yes |
| deep_delver | locked (needs systems Phase 1 lacks) | not testable yet | not testable yet | not testable yet | not testable yet | not testable yet | not testable yet |

**Cannot reach any Stage 2 branch:** social, exploration.

## beastfolk

| Stage 2 branch | Condition | combat | magic | crafting | social | exploration | peaceful |
|---|---|---|---|---|---|---|---|
| wildblood | top-3: melee or exploration | yes | – | – | – | yes | – |
| totem_speaker | top-3: spirit or mercy or magic or crafting or social | – | yes | yes | yes | – | yes |

**Cannot reach any Stage 2 branch:** none.

## slime

| Stage 2 branch | Condition | combat | magic | crafting | social | exploration | peaceful |
|---|---|---|---|---|---|---|---|
| greater_slime | absorbs ≥ 50 or distinct materials ≥ 50 | yes | yes | yes | yes | yes | yes |
| acid_slime | top-3: poison or acid | – | – | yes | – | – | yes |
| crystal_slime | ore_absorbs ≥ 100 or top-3: magic or fire or water or earth or wind or light or dark or life or null | yes | yes | yes | yes | yes | yes |

**Cannot reach any Stage 2 branch:** none.

## goblin

| Stage 2 branch | Condition | combat | magic | crafting | social | exploration | peaceful |
|---|---|---|---|---|---|---|---|
| hobgoblin | top-3: social or trade or combat | yes | yes | yes | yes | – | yes |
| goblin_shaman | top-3: magic | – | yes | – | – | – | – |
| goblin_sneak | top-3: stealth or trickery or exploration | – | – | – | – | yes | – |

**Cannot reach any Stage 2 branch:** none.

## mycelium

| Stage 2 branch | Condition | combat | magic | crafting | social | exploration | peaceful |
|---|---|---|---|---|---|---|---|
| sporeling | top-3: healing or growth | – | – | yes | – | – | yes |
| rotweaver | top-3: absorb or decay | yes | yes | – | – | – | – |
| rootnet | top-3: earth or exploration or social | – | – | – | yes | yes | yes |

**Cannot reach any Stage 2 branch:** none.

## Summary of gaps

| Race | Playstyles with no Stage 2 branch |
|---|---|
| human | none |
| elf | none |
| dwarf | social, exploration |
| beastfolk | none |
| slime | none |
| goblin | none |
| mycelium | none |

Notes. (1) Peaceful covers healing, sparing, taming, tending, meditating, persuading, performing and brewing (Numbers tab). (2) Absorbing plants, ores or objects is a deed any playstyle can do, so Greater Slime and Crystal Slime count for all six. (3) Every kill adds the `combat` tag, so a magic bot also qualifies for combat-keyed branches.

This audit changes no tree. Any fix is a design decision and is left to the designer.
