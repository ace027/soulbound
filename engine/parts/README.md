# Parts

One folder for each part: `Renderer`, `Characters`, `Effects`, `TestBench`. A part never edits another part's folder. If the contract lacks something, change `Soulbound.Engine.Contracts` in its own small pull request.

## Start a part

1. Make `parts/<Name>/Soulbound.Engine.<Name>.csproj`. The file name must start with `Soulbound.Engine.`:

   ```xml
   <Project Sdk="Microsoft.NET.Sdk">
     <ItemGroup>
       <ProjectReference Include="../../src/Soulbound.Engine.Contracts/Soulbound.Engine.Contracts.csproj" />
     </ItemGroup>
   </Project>
   ```

2. Add a class that fills a slot. The program finds it and uses it instead of the stand-in:

   ```csharp
   [EnginePart(PartSlot.Effects)]
   public sealed class SpellEffects : IRenderFeature { ... }
   ```

3. Put shaders in `parts/<Name>/shaders` as `name.vert.hlsl`, `name.frag.hlsl` or `name.comp.hlsl`, each with a `main`. The build compiles them, and `load.Shader("name.vert")` finds them. Mistakes show as build errors with file and line.

`--standin=effects` switches back to the stand-in. The stand-ins in `src/Soulbound.Engine.StandIns` are short working examples: copy from them.

## Who does what

| Part | Slot | Draws | Reads from the frame |
|---|---|---|---|
| Renderer | `Renderer` (`IRenderer`) | Ground, grass, trees, rocks, buildings, sky, sun, shadows, spell lights, tone curve | Camera, `SpellEvent.LightEnergy`, `World` |
| Characters | `Characters` (`IRenderFeature`) | Players, soldiers, stand-ins, evolved parts, banner poles and cloth | `Characters`, `Squads`, the `BodyAsset`s, `World` stats |
| Effects and text | `Effects` (`IRenderFeature`) | Bolts, trails, bursts, ground warnings, auras, dust, nameplates, HUD text | `World` dust and stats, `Spells`, character positions, `CharacterInfo`, `SquadInfo`, `Hud` |
| Test bench | `FrameSource` (`IFrameSource`) | Nothing. Makes the battle, bodies, clips, cameras and report | `FrameStats` |

Characters reports `Counter.FullBodies` and `Counter.StandIns`. Effects reports `Counter.Spells`.

## Easy to trip over

- Bindings stay after a draw, also across parts. Bind everything you use after each `SetPipeline`.
- Fragment texture 0 is the shadow map, so yours start at 1. Your constants are slots 2 and 3 when drawing, and 1 to 3 in compute.
- In a shader, buffers are numbered after textures. In `BindBuffers` they are counted from 0.
- Never write the same bytes twice in one frame. The order of the two copies isn't certain.
- `WriteMode.Replace` forgets the whole buffer. To write one buffer in pieces, use `Keep`.
- Dispatches in one compute pass may overlap. Open a new pass to read what the last one wrote.
- `FrameView.Restarted` means the clock may have gone back. Drop everything you remember.
