---
name: character-model
description: How to make or change a character's 3D body for The Soulbound Chronicles, from the look brief to a finished model in the game. Use it whenever the task is a playable race's look (Human, Elf, Beastfolk, Dwarf, Goblin), an evolved form, a person or humanoid creature that needs a body of its own, or a change to a character's hair, face, outfit, colors, ears, tail or size, even if nobody says "model". Also use it for work in VRoid Studio, with .vroid or .vrm files, or on art/figure.py, art/human.py and art/elf.py. For a character sculpted from scratch from a drawing, use character-sculpt instead. Not for the player's in-game character creator, and not for creatures without a human shape, such as the Slime or a boar.
---

# Make a character's body

A body starts as a VRoid Studio project, is finished by a Blender script in `client/game/art/`, and is judged in the game itself. The Human and the Elf were made this way. `art/elf.py` is the pattern to copy.

Two things decide whether the work is accepted:

- **The project owner's eye.** The owner sees front, side and back pictures and says yes before a new body goes into the game. No test replaces that.
- **The outline.** Each race must be recognizable from its shape alone, and none may look like the Human in a costume. The style is anime, with Genshin Impact as the reference for quality and mood, and always our own design.

## Don't mix this route with sculpting

The first Human was modeled entirely in Blender Python. It went through two rounds of polishing, and the owner rejected it. The owner has since asked for a way to sculpt characters from scratch, from drawings made for the game. That is a route of its own, with its own tools: the `character-sculpt` skill. It is on trial, and the Human and the Elf stay as they are.

This skill is for bodies from VRoid. Here, bodies, faces, hands and hair come from VRoid. Scripts recolor them, reshape them a little, and add what VRoid can't make: animal ears, tails, horns, tusks, a pack.

If a look is rejected, ask whether the base is wrong before improving details.

The Beastfolk, the Dwarf and the Goblin have temporary bodies from another tool (`client/game/README.md`, "Stand-in bodies"). Don't copy parts from them into a final look, and don't put them in the repository. Adding `models/<race>.glb` replaces the stand-in by itself.

## 1. Read the brief and settle what is open

- The look briefs are in the project library: `races/look-brief.md` for the base races, `evolution/look-brief.md` for evolved forms. Most lines are suggestions by an earlier thread, and each brief says which are settled. The live design spec wins where they differ.
- If the brief leaves the main idea open (the Beastfolk's animal, for example), ask the owner that one question first. Decide the smaller things yourself and show them in the pictures.
- If the owner sends a reference picture, name what you take from it (hair shape, coat, mood) and make an original design with those traits. Don't copy a character.
- Sizes are in `assumed.slice.bodies` in `data/config.json`. They are test values. Changing one is a number change, so it goes through the review thread.

## 2. Copy the source project

VRoid sources live beside the repository, in `characters/<race>/` on the owner's PC. This repository is public, so `.vroid` and `.vrm` files never go into it.

Copy `characters/human/human.vroid` to `characters/<race>/<race>.vroid` and work on the copy. Never save over the Human's: it is the base of every race.

## 3. Shape it in VRoid Studio

**Read [references/vroid-studio.md](references/vroid-studio.md) before touching the screen.** It covers asking the owner for the screen, how to click and see in VRoid Studio, saving, the item terms, and exporting. In short:

- Ask the owner in the thread first, and show the permission pop-up only when they say they are at the PC. It times out.
- Use built-in items only, and check each one for terms of its own.
- Aim for the outline first: hair, height, build and clothes. Colors are faster in the script, so don't spend screen time on them.
- Save the project, export `characters/<race>/<Race>.vrm`, and give the screen back.

Everything after this works without the screen.

## 4. Write the race's script

Measure the export next to the Human's:

```bash
"$BLENDER" -b --python-exit-code 1 -P .claude/skills/character-model/scripts/measure.py -- <Race>.vrm Human.vrm
```

`BLENDER` and `GODOT` are the paths to those programs. On the owner's PC, `tools/env.sh` beside the repository sets both.

Then write `client/game/art/<race>.py` with `elf.py` open beside it. `figure.py` holds what the races share: skeleton, sword, moves, and moving VRoid's parts over. The order of calls matters:

1. `load(race, vrm, SCALE, settle)`. SCALE makes the crown (the top of the face mesh, without hair or ears) the brief's number times the Human's 1.843 m. Work it out again after changing heels. The Elf came out at 1.036 instead of 1.04 the first time.
2. `who.bone_of`: which game bone each cloth bone follows. The measuring script lists them. Anything unanswered follows the hips, which looks wrong on capes and sleeves.
3. Paint: recolor the pictures. Keep the old cloth's lights and folds as a soft shade, as `dye` does in `elf.py`. A flat fill looks like plastic.
4. Shapes, still in VRoid's own size. If you move face points, move the shape keys by the same amount, or blinking undoes the change.
5. `close_fingers()`, `skeleton()`, `skins()`, one `take()` per material, `face()`, `finish()`.

Added parts go into `MESHES["clothes"]` or `MESHES["hair"]` with a painted material and bone weights, as the helpers in `kit.py` do it. A swinging part needs a bone in `who.bones` after `skeleton()`, and keys in the clips if it should move by itself. The name `tail` is taken: it is the long hair at the neck.

Name materials `<race>_face`, `<race>_skin`, `<race>_hair`, `<race>_coat` and so on. `scripts/Look.cs` chooses the shading by what follows the race's name.

**Give the hair its own shade color** in `Look.cs` (`hairShade`). Without one, the shaded side of the hair turns wine red, which only suits the Human.

If you change `figure.py`, build every race again and compare. The Human's and the Elf's `.glb` files should come out byte for byte the same unless you meant to change them.

## 5. Take pictures in the game

```bash
bash .claude/skills/character-model/scripts/pictures.sh <race> ../characters/<race>/<Race>.vrm ../pictures/<race>-round-1
```

This runs the script, builds and imports the game, and takes the pictures in the game's own light. It takes a minute or two. The window opens beyond the edge of the screen, so it doesn't disturb anyone. A new body also gets the right import settings here; with Godot's own, it spills the body's pictures into `models/`.

Judge the game's pictures, not Blender renders: the shading, outlines and light are different, and faults like the wine red hair only show in the game.

Look at all four sheets yourself before showing anyone, and zoom in where parts meet:

- `body.png`: is the outline this race's own? Do sleeves or shoulders poke through a cape? Does long hair make a step over a hood?
- `face.png`: do the eyes look right from the side? Do ears join the head without a gap?
- `moves.png`: does cloth stretch when an arm goes up? Is the sword in the hand? Do the feet stand on the ground?
- `light.png`: night, sunset and rain. Nothing should glow or go black.

Fix what you find, then run it again. Use `-` in place of the `.vrm` to take pictures without building the body again.

## 6. Ask for the owner's yes

Send `body.png` and `face.png` in the thread. Say in two or three sentences what makes this race its own, and what is still rough and will be fixed. Ask one question: may this go into the game?

Wait for the answer. Until then, don't open a pull request with the body in it. A yes from another Claude is not the owner's yes. If the owner wants changes, make them and number the next round's folder.

## 7. Put it in the game

1. Fix what you promised, take the pictures again, and compare them with the approved ones.
2. Run the checks from `client/game/README.md`, with `--headless` and `--fixed-fps 60` before the `--`: `--races --only=<race>`, `--walk --race=<race>` and `--controls`. Then `dotnet test` in the repository's root.
3. Update `client/game/README.md`: the Bodies paragraph, how this race is made, and its VRoid items with the date their terms were checked.
4. Look at `git status`. The import touches the line endings of other `.glb.import` files; put those back with `git checkout`. New here should be `art/<race>.py`, `models/<race>.glb` and its `.import`, and nothing named `models/<race>_*`.
5. Open a draft pull request to `dev` with the pictures' findings, triangle count, sizes and item terms. Say plainly what wasn't measured. Comparing frame times needs the owner's yes, because it takes over the PC. The Human has about 40,600 triangles and the Elf 53,800, most of them hair.

Then use what this round taught you to correct this skill, in the same pull request.

## What went wrong before

| What happened | What to do |
|---|---|
| The script-built Human was rejected after two rounds | Start from VRoid, or use `character-sculpt` with a drawing |
| The permission pop-up timed out while the owner was away | Show it only once they say they are at the PC |
| The Elf was first built as a Blender draft, then all over again for the game | Write `art/<race>.py` from the start and use the game's pictures |
| `Ctrl+S` did nothing in VRoid Studio | Save through the menu, and check that the file's date changed |
| Coat sleeves poked through the cape | Slim what lies underneath, and give the cape less of the forearm's weight |
| Long hair bent sharply over the hood | Let it leave the head early and fall away slowly, as in `elf.py` |
| The Elf's heels were too tall | Lower them with `settle`, then work out SCALE again |
| Refactoring `figure.py` lost a move | Compare the `.glb` files before and after |
