# Renderer

Draws the battlefield of the Godot test: sun and shadows, ground, grass, trees, rocks, spell lights, glow and the tone curve. It also opens the passes the other parts draw in.

| File | Holds |
|---|---|
| `WorldRenderer.cs` | Fills the slot and orders the passes |
| `Sun.cs` | Sun, air, the four shadow slices and which spell lights count |
| `Field.cs` | Where every blade, tree and rock stands |
| `Scenery.cs`, `Shapes.cs`, `Culling.cs` | The meshes, what each view sees, and drawing it |
| `TownPieces.cs` | Building pieces, whole or as rubble, of the changing-world test |
| `DugGround.cs`, `Space.cs` | Dug and raised ground, the look map, and room for its meshes in one large buffer |
| `Glow.cs` | The blurred light around bright things |

## Same as the Godot test

The numbers come from `client/stress-test` where it sets them. The rest was measured in pictures of that scene, drawn by Godot 4.8 in the cloud:

- **The sky is one flat color.** Godot's fog covers it completely, and that same color is the light every shaded surface gets, from all sides. The test's sky light strength of 0.55 has no effect in Godot.
- **The field is shaded softly.** Only characters have two hard tones. Trees and rocks also have the faint shine of Godot's standard material.
- **Spell lights** hang 1.2 m above the landing point and fade with Godot's falloff.
- **Shadows** split at 12, 24, 60 and 120 m and fade out over the last 24 m.
- **Glow** uses Godot's defaults. Its blur was fitted and is within about 3% in brightness.

With Godot's own noise texture, 53 to 68% of the empty field's pixels have exactly the same color in both, and 92 to 96% differ by at most 2 of 255. What differs:

- Edges, because Godot has no edge smoothing on the cloud's driver.
- Soft shadow edges are smooth here and grainy in Godot.

## How it stays cheap

- Grass is one draw for each 25 m square in view, and never touches the processor otherwise.
- Trees and rocks are picked for each view on the processor, which takes well under a tenth of a millisecond. A shadow slice that holds none has no draw.
- Characters are drawn first and the ground last, so hidden ground costs almost nothing.
- Tree trunks have no end caps and no rings along their length. Neither can be seen, but triangle counts are a little lower than Godot's.

## The world that players change

Only used when `SceneAssets.MostPieces` is above 0. Otherwise nothing of it is loaded.

- **Pieces** are 16 bytes each in one buffer on the graphics card. A change writes just those 16 bytes. `piececull.comp` picks what each view sees and its detail level, so 20,000 pieces cost the processor nothing while they stand still.
- **Ground** is flat rectangles until someone digs. A dug chunk of 8 m gets a mesh, which arrives finished from the world's thread. The meshes of a view are one indirect draw call.
- **Grass** reads the height and look maps, stands on raised ground and is left out where it can't grow.
- **The check at the end** reads the pieces and meshes back from the graphics card.

## Good to know

- The ground uses detail pattern 0 for both of its scales, as the test does.
- Godot switches grass squares off by the distance to their middle, 90 m. So does this, which shows as steps at the far edge of the grass.
