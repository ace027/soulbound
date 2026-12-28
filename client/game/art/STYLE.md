# Soulbound's art style: Stars in the shade

The project owner chose this style on 2026-12-28. It is settled: follow it, and take any change of it to the owner first.

**The idea.** Every living thing carries a piece of the Drift, the place souls pass through between lives. You see it in their shade. Where the light falls, a body looks like clean anime. Where it doesn't, the shade is a window onto a deep blue sky with small stars, and a thin gold line runs where the two meet.

## The rules

1. **Only living things carry stars.** People, beasts, the Slime, and the living parts of a monster. Never buildings, ground, plants, tools, weapons or metal.
2. **The stars stay still.** They hang endlessly far away and a body moves over them, like a view through a window. Never paint them onto a model or a texture.
3. **Faces and bare skin stay clean.** No stars and no gold line on them, so a face always reads at a glance.
4. **Clothes stay readable.** In shade a thing keeps about half of its own color, leaning to indigo. You must still be able to tell red from green there.
5. **One gold line.** Thin and warm, where light turns into shade on a body's own shape. It never follows the edge of a cast shadow.
6. **Outlines are dark indigo**, never black or brown, and of nearly the same width at any distance.
7. **Shade is never grey.** Everything shaded leans to indigo, the town and the land too, but without stars.
8. **In the Sunfields the land is cool and the light is warm.** Teal greens, rose-gold trees, pale gold grass, warm clouds, a deep blue sky, and blue air in the distance. Red roofs and gold flowers are the accents. Other regions get their own colors from their aether, as the design spec says, under the same indigo shade.
9. **A great broken ring of threads hangs in the northern sky**, open at the top like the shrines. Faint by day, clear at night, hidden by heavy cloud.
10. **The stars in a body fade with the light**, at dawn, at night and under the ground, so nobody glows or looks like a ghost. Spirits are see-through, bodies never are.
11. **A disguise gives nothing away.** A shut Mimic is drawn exactly like a chest. Only its tongue and gums carry stars.

## What it must not change

- The aspect colors of magic are settled in the design spec. A spell must stand out from the shade of whoever casts it. Umbra is violet-black and close to the shade, so give its spells a bright edge and check them against a shaded body. No Umbra spell was in the game when this was written.
- Warnings on the ground keep their own colors.
- Never rely on color alone: every aspect also has a shape.

## Where it lives

| What | Where |
|---|---|
| Every number of the shade, stars, gold line, outlines and distance | the first block of `shaders/style.gdshaderinc` |
| How light falls on living things | `shaders/soul.gdshaderinc` |
| How light falls on everything else | `shaders/light.gdshaderinc` |
| The color grade | `Grade` in `scripts/ArtStyle.cs` |
| The ring in the sky | `threads` in `shaders/heavens.gdshader` |
| Colors of leaves | `Look.cs` and `Scenery.cs`, through `Look.Leaves` |
| Colors of the meadow | `shaders/land.gdshaderinc` |
| The town square's own depth and materials | the first block of `scripts/SquareLook.cs` |

## A new model

- **A person** (materials named `<race>_...`, painted textures): nothing to do. `figure.gdshader` puts stars on everything except `face` and `skin`. Choose a `hairShade` in `Look.cs` that suits the hair; the stars lie on top of it.
- **A creature made of parts:** give its hide, scales or flesh `("soul", true)` in `Look.cs`. Leave horns, hooves, teeth, eyes and anything it wears without it.
- **Something made of light or jelly:** it needs its own shader. `jelly.gdshader` shows how to put the Drift inside.
- **A thing:** nothing to do. It gets the shade, the gold line and the outline by itself.

Then look at it in the game, never only in Blender: from the lit side, from the shaded side, in clouds, at dawn, at night and in rain. It passes if you can tell at a glance who it is and what color they wear, and if the face is clean.
