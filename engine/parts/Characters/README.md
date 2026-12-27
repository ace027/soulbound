# Characters

Draws every player, soldier, far stand-in and squad banner. The processor sends 48 bytes for each character and picks who gets a full body. The graphics card does the rest.

## One frame

1. **Choose** (`BodyChooser`): players always have a full body. Soldiers follow the Godot test's rule: one inside 28 m, kept until 33 m, at most 100. This is the only thing remembered between frames.
2. **Animate** (`pose.comp`): one thread group for each character blends idle, run and the current action, then places every bone in the world. Stand-ins use the same bones, so they move exactly like the full soldiers.
3. **Cull** (`cull.comp`): picks each character's detail level, tests it against the camera and the four shadow slices, and writes the lists and draw commands.
4. **Draw**: one indirect draw for each body and detail level in each step, whatever the size of the crowd.

## Detail levels

`MeshDetail` makes up to eight levels while loading, each with about half the triangles. A level is used once its surface is off by less than a quarter of a pixel (`GpuCharacters.PixelError`). Raise that number to trade looks for speed. Shadows and outlines use the same level as the body.

## What it expects from the frame source

- A stand-in uses the soldier's skeleton. If it has fewer parts than the soldier, it takes the soldier's last colors, so one part gets the gear color, not the skin color.
- Every body but the stand-in needs all five clips. Actions hold their last frame until `ActionEnd`.
- At most 128 bones in a skeleton.

## Same as the Godot test

Two-tone light with a rim and a detail pattern on full bodies, 12 mm outlines on full bodies only, flat color on stand-ins, and shadows from everyone.
