# World

Keeps the world of the [changing-world test](../../parts/TestBench/README.md#the-changing-world-test) on a thread of its own, so a big change never holds a frame up. The frame source sends updates and takes what is finished. The world itself comes from [`client/world-changes`](../../../client/world-changes/README.md).

| File | Holds |
|---|---|
| `WorldKeeper.cs` | The thread: applies updates, shapes changed ground into meshes, and hands over finished steps |
| `Collision.cs` | What the followed player can touch, kept in Jolt |
| `Heights.cs` | How high feet stand on the ground that is drawn now |

- **Steps come out whole and in order.** A step is handed over once its meshes and its collision near the player are ready, so what is seen and what is touched never differ.
- **Many ground chunks at once** are shared out over the processor's cores.
- **Collision** is kept within 40 m of the player and dropped beyond 45 m. Pieces use their coarsest model, ground uses the mesh that is drawn.
- **`Take(wait: true)`** waits for everything, so pictures repeat exactly. Never use it in a measured frame.
- An error on the thread comes out of the next `Take`.

Collision uses [Jolt Physics](https://github.com/jrouwe/JoltPhysics) through JoltPhysicsSharp, both under the MIT license. Godot has Jolt built in too.
