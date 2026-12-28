# Working in VRoid Studio

Written for VRoid Studio 2.18.1 on the owner's Windows PC. Check the version first: positions below move between versions and window sizes.

- [Ask for the screen](#ask-for-the-screen)
- [See and click](#see-and-click)
- [What to change where](#what-to-change-where)
- [Item terms](#item-terms)
- [Save and export](#save-and-export)

## Ask for the screen

Controlling VRoid Studio takes over the owner's mouse and keyboard, so each session of it needs their yes in the thread.

1. Prepare everything else first, and write down the changes you plan. This keeps the time on their screen short.
2. Ask in the thread: may I take over your screen now, to shape this race in VRoid Studio? Say roughly what it's for.
3. When they answer that they are at the PC, request access to VRoid Studio and then full-screen control. Each shows a pop-up on their PC, and it times out after a short while. If it does, don't show it again and again. Tell them, and wait until they are back.
4. Leave their other windows alone. Another thread may be filming the game on the same PC.
5. Release full-screen control as soon as the screen work is done, and say so.

Things that need the owner, whatever the reason: signing in to pixiv, subscribing, uploading to VRoid Hub, downloading anything new, and any security warning. Never work around a security setting.

## See and click

VRoid Studio draws its own interface, so there are no buttons to find by name. Only pictures and positions work.

- Full-screen screenshots come back with VRoid Studio blanked out, but full-screen clicks still land.
- Pictures of the app's own window show everything.

So alternate: click with a full-screen batch, look with an app screenshot, and release the app before the next full-screen batch. Menus close as soon as the app screenshot takes over, so open a menu and choose from it within one batch.

App pictures and full-screen clicks use different coordinates. On the owner's PC, with the window maximized: screen x = 5 + 0.8175 × app x, and screen y = 0.8175 × app y. Check this with one harmless click, such as a tab, before relying on it.

Screen positions that worked at that size:

| What | Position |
|---|---|
| Menu (three lines) | 25, 114 |
| Save, in that menu | 43, 119 |
| Save As, in that menu | 30, 142 |
| Back to model selection, in that menu | 83, 260 |
| Tabs: Face, Hairstyle, Body, Outfit | 75 / 148 / 221 / 286, 114 |
| Outfit, left icons: tops, bottoms, shoes | 22, 186 / 219 / 459 |
| Export icon, then "Export as VRM" | 990, 114, then 900, 104 |
| Export button | 952, 161 |
| VRM settings, scrolled down: Export, Back | 527, 571 / 527, 606 |
| Close the export screen | 22, 38 |

Take a picture after every few actions. A click that misses can change a slider without any warning.

## What to change where

- **Open** the race's own copy, never `human.vroid`. Read the title before the first change.
- **Hairstyle:** whole sets from "Hairstyle Sets" are the fastest way to a new outline.
- **Body:** height, shoulders, arms, legs, hands. Leave a grown-up's proportions on small races: a smaller body with a child's head and limbs looks like a child, and the brief rules that out.
- **Face:** eyes, brows, nose, jaw, ears. Keep the Human's line weight, so everyone belongs to the same game.
- **Outfit:** layered items and their sliders. Look for loose shapes that can be recolored. Pick clothes that leave room for a tail or a pack.
- **Colors:** only eyes and skin here. Cloth and hair are quicker in the script.

## Item terms

Exported models may be edited and used in commercial games, unless an item shows terms of its own (vroid.com/en/studio/guidelines, read 2026-12-27). So:

- Use built-in items only. Avoid "Search more items", BOOTH items and sample models: those come with their own terms, and need a download.
- For each item you use, look at its tile in the list, right-click it, and read its side settings and the export screens. Built-in items showed only a blue tick and no terms.
- Write each item's name, the date and the version in `client/game/README.md`.
- An in-game character creator that combines or deforms VRoid parts for players needs a separate license from pixiv. Making our own finished bodies doesn't.

If an item does show terms, choose another one, or bring the terms to the owner.

## Save and export

1. Save through the menu. `Ctrl+S` does nothing. The save worked if the title loses its `*` and the file's date changes.
2. Export as VRM into `characters/<race>/<Race>.vrm`. Don't reduce polygons or merge materials: the scripts find parts by VRoid's own material names.
3. Check the file from the shell with `scripts/measure.py` before giving the screen back. If a part is missing or the wrong height, it can be fixed right away.
