---
name: character-sculpt
description: How to sculpt a character for The Soulbound Chronicles from scratch with scripts, from a hand-drawn character sheet to a body that moves in the game, with no ready-made parts from VRoid, Mazat or anyone else. Use it whenever someone sends concept art or a character sheet to turn into 3D, asks for a sculpted, original or automatically made character, wants a new race, townsperson or enemy with a human shape, or wants to change a sculpted one (its face, hair, clothes, build, ears or colors), and for any work on art/sculpted.py or art/sculpt/. Not for the approved Human and Elf, which come from VRoid Studio (use character-model), and not for creatures without a human shape.
---

# Sculpt a character from scratch

Every shape is computed from tables of numbers in `client/game/art/sculpt/`. A drawing is measured, the numbers go into the tables, the sculpt is built and laid over the drawing, and the number that is off gets fixed. That loop is the whole method.

Two things decide whether the work is accepted:

- **The owner's eye.** Show pictures from the game early, and say plainly where they fall short. No body goes into the game before the owner's own yes on its pictures. A yes from another Claude doesn't count.
- **Originality.** The style is modern anime, with Genshin Impact as the reference for quality, and the design is our own. No thick comic ink and no retro anime look. Never use the VRoid bodies' geometry or pictures as a source; they are only there to compare quality with.

**Status:** the owner has not yet approved the base body. Until then, its look is still open, and no sculpted body is in the game.

## 1. The sheet

The drawings are made by hand for this game. Ask for:

- The full body from the front, the side and the back, at one scale, standing straight. **Arms held out and down at about 45 degrees**, open hands, feet a little apart. Arms that hang against the body hide the waist and can't be compared.
- The head, larger, from the front, three-quarter, side and back.
- A plain gray ground, flat colors, no shadows. The figures must not touch each other.

Hand drawings never agree completely between views. That is fine:

- **The front view is the truth for heights and widths.** Take only depth from the side view.
- Every view is scaled to the same height before it is measured, so uneven scale doesn't matter.
- Where views contradict each other in something that shows (a pouch on the other hip, for example), ask one question.

Drawings stay out of this public repository unless the owner says otherwise.

## 2. Measure it

`BLENDER` and `GODOT` are the paths to the programs. On the owner's PC, `tools/env.sh` beside the repository sets both; export them. There is no Python on that PC outside Blender.

```bash
"$BLENDER" -b --python-exit-code 1 -P .claude/skills/character-sculpt/scripts/sheet.py -- split sheet.png cut/
```

This finds each figure and writes it cut out, with a ruler over it (`N-ruled.png`), and with its outline as numbers (`N.txt`). Look at the ruled pictures and write down, as shares of the height:

- **Body**, from the front view: crown of the skull (not the hair), chin, shoulder line, waist, crotch, knee, sole. Widths of shoulders, chest, waist, hips, and an arm and a leg.
- **Head**, from chin to crown: brow, eye line, nose tip, mouth. Width of the face at the eyes and at the mouth, width and height of an eye, the gap between the eyes.
- Colors, from the flat areas.

Useful numbers to check yours against, for the anime proportions we aim at: eyes 37 to 39% of the way from chin to crown, brows 50%, nose tip 26%, mouth 13.5%. The face at the eyes is about 60% as wide as the head is high, and one eye takes about 27% of that width. The gap between the eyes is 1.1 to 1.3 eye widths. A calm adult eye is about 0.6 as high as it is wide. A grown body is about 6.5 heads high.

If your drawing says something else, the drawing wins.

## 3. Write the character's script

Copy `art/sculpted.py`, the base young man in plain clothes, to `art/<name>.py`:

```python
P = person.Person("dwarf", head_=head.shape(eye=dict(...)), ears=..., head_size=1.09, skin="ffece2")
P.face()
P.on_head(styles.tousled(P.head))      # or a style of its own
P.neck(); P.hands(); P.plain()         # or clothes of its own
P.build(tall=0.76, leg=0.62, torso=0.86, arm=0.74, belly=1.25, limb=1.15)
stage.finish(P, out, picture, what)
```

| File in `art/sculpt/` | What it holds |
|---|---|
| `head.py` | `BASE`: rings around the head, soft pushes, nose, eyes, brows, mouth, skin. `head.shape(...)` changes some of them. The eyelids meet at one seam when they close |
| `hair.py`, `styles.py` | Hair as separate locks laid over the skull by angle, height and distance; one function per style |
| `ear.py` | An ear from its outline. A long outline makes an elf's or a goblin's |
| `body.py` | Tables for trunk, arms, legs and hands, the joints, and which bone moves what |
| `solid.py` | Solids that melt into each other, for cloth, belts, boots, horns and anything else |
| `person.py` | Puts it all together. `solid()` adds a new piece, `cloth()` paints it with folds and seams |
| `build.py` | Other builds: every bone gets a length and a thickness, and clothes and joints follow |
| `stage.py`, `view.py`, `game.py` | Pictures, flat views, and the file for the game |

What to keep in mind:

- **The name in `Person("...")` must be the race's own**, the same as the `.glb` file's. The game keeps materials by name, so a body built as "human" and used for another race takes over the approved Human's pictures: holes in the trousers and orange eyes.
- **Sculpt and dress at the base's size, then call `build` once, last.** The clothes are written for the base's heights. `tall` is the crown as a share of the Human's; for playable races it is `assumed.slice.bodies` in `data/config.json`. Those sizes are test values, and changing one goes through the review thread.
- Tight cloth is the body grown by 4 to 6 mm. Loose cloth needs its own table, wider than the limb.
- Work from big to small: outline, then proportions, then face, then hair, then cloth, then lines and colors. A detail can't save a wrong outline.
- **Hair makes or breaks it.** A few big locks of different size, each splitting toward its tip, then a few loose strands. Swing the tips outward so that the outline isn't a bowl. Leave no bare cap between locks.
- Shade has a color of its own. `shade=` on the hair ends up in the material's name (`hair_b59aa6`), and `Look.cs` reads it from there.
- Tails, wings and other parts that hang need a bone. The name `tail` is taken: it is the long hair at the neck.

## 4. Lay it over the drawing

```bash
"$BLENDER" -b --python-exit-code 1 -P client/game/art/<name>.py -- - views/
"$BLENDER" -b --python-exit-code 1 -P .claude/skills/character-sculpt/scripts/sheet.py -- compare cut/1.png views/all-front.png over.png
```

The first line writes flat views without perspective: `all-front`, `all-three`, `all-side` and `all-back`. Add `head` after the folder for the head alone. The second lays one over the drawing: blue is only in the drawing, red only in the sculpt. It also lists the heights where the outlines differ by more than 1.2% of the figure's height.

Fix the largest difference, one table entry at a time, and run it again. Start with the front, then the side, then the back. Stop when what is left is smaller than how much the drawing's own views disagree. Don't chase the pencil's wobble, and don't compare inner lines by number: look at both pictures side by side for the eyes, the mouth and the clothes.

For a quick look while you work, use a file name in place of the folder:

```bash
"$BLENDER" -b --python-exit-code 1 -P client/game/art/<name>.py -- - look.png head
```

## 5. Judge it in the game

Blender's pictures are only for the shape. The game's light, lines and moves have the last word, and several faults showed only there.

```bash
"$BLENDER" -b --python-exit-code 1 -P client/game/art/<name>.py -- client/game/models/<race>.glb
bash .claude/skills/character-model/scripts/pictures.sh <race> - ../pictures/<name>-round-1
```

`<race>` must be a race the game knows. Check that the `.glb` file is really there first: without it, the game window hangs. When the pictures are taken, put `models/` back with `git checkout` and delete what is new, because an unapproved body must not be committed.

Look at all four sheets before anyone else does:

- `body.png`: does the outline alone say who this is? **Does the shadow touch the feet?**
- `face.png`: do the eyes look right from the side? Is the jaw soft? Is the hair more than a helmet?
- `moves.png`: does cloth tear at the shoulder or the hip? Does the sword sit in the fist?
- `light.png`: night, sunset and rain.

Then compare with the approved Human's pictures, taken the same way. Name what is worse, and fix the worst thing before showing it.

## 6. Ask for the owner's yes

Send the face, the body and the moves, and the drawing beside the front view. Say in two or three sentences what falls short, and ask one question. Number each round's folder.

After a yes, follow step 7 of the `character-model` skill to put the body into the game. Then correct this skill with what the round taught you, in the same pull request.

## What went wrong before

| What happened | What to do |
|---|---|
| An older script-built Human was rejected twice. It was made of simple tubes and polished afterwards | Get outline, face and hair right first, and compare with the approved Human before showing it |
| Hair turned into dark noodles in the game, with square tips | Locks carry their own line weight, thin to nothing at the tip (`line` in `hair.py`) |
| Hair looked like a bowl | More distance off the skull, tips that swing outward, a few locks that stand up |
| The skull showed between locks as a dark strip | Add a lock there, and paint the cap like hair |
| Wide-open eyes stared | Let the upper lid cover the top of the iris |
| The face looked like old anime | Shorter chin, lower and larger eyes, thin lashes and brows, pale skin, soft hair color |
| Blinking left some of the iris showing | Both lids close to one seam |
| Fold lines broke into dashes | Lines are pulled onto the cloth before painting (`lay` in `person.py`) |
| A shorter build floated above the ground | `build` puts the soles back at zero. Check the shadow |
| The chest looked too full on a young man | Keep `chest` in `body.py` near 0.001 |

## Where the method comes from

Measuring a flat drawing, writing it down as named tables and laying the result over it follows the method described in the open-source project anime-pilot (MIT license). Only the method and a few common face proportions were taken from it, none of its code, pictures or design.
