# Effects and text

Bolts, trails, ground warnings, bursts, Battle Will auras, nameplates and the HUD line. Sizes, colors and timings come from `client/stress-test`, so both engines can be compared.

| File | Holds |
|---|---|
| `EffectsPart.cs` | Fills the slot and sets the drawing order |
| `Spells.cs` | Everything a spell shows, except its light, which is the renderer's |
| `Auras.cs` | Where each owner stood at the last 24 sparks |
| `Dust.cs` | Dust where a building fell, in the changing-world test |
| `Texts.cs`, `Font.cs` | Nameplates and HUD, and the letters they are made of |

## How it stays cheap

- **Sparks are not simulated.** A spark's place follows from its birth, its age and a seed, and the vertex shader works that out. The processor sends 48 bytes for each spell.
- **Only auras remember anything,** because their sparks stay behind a running character. One row of places is sent for each new spark, 30 times a second.
- **Names are placed once,** while loading. After that only their positions are sent, and a new second line when a player evolves.
- **At most ten draws a frame,** however many spells there are.

## Good to know

- A burst starts 0.4 m above the landing point, as in the Godot test. The renderer's light belongs 1.2 m above it.
- Spark colors are used without turning them into linear light, because Godot does the same.
- Godot's sparks are random. Ours are too, but with other numbers, so single sparks never line up between the two pictures.
- Letters are stored as distances to their edge, so near names are sharper than Godot's and far ones flicker less.
- The texture holds Western and Central European letters, plus every letter used in a name at loading. Any other letter shows as a question mark in a diamond.
- "Stage" on a nameplate is written in the code, as in the Godot test. The game must take it from `strings.en.json`.

The font is Open Sans SemiBold, the one Godot uses by default, under the [SIL Open Font License](font/OpenSans-LICENSE.txt).
