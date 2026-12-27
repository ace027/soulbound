# Soulbound engine (experiment)

A small engine built only for this game, to find out whether it can draw the 560-character battle clearly better than Godot. **Godot stays the game's confirmed engine.** The plan and the pass rule are in the [experiment plan](https://claude.ai/artifact/5GU9xac9xwXZ1NT3wwAsYF).

This folder holds the foundation: the window, the graphics device, the shader build, the frame loop, the contracts between parts, and a plain stand-in for every part. How the game will look is not in it yet.

## Build and run

Needs the .NET 10 SDK. SDL and the shader compiler come from NuGet.

```
cd engine
dotnet run --project src/Soulbound.Engine.App -- --window=1280x720
dotnet test
dotnet publish src/Soulbound.Engine.App -c Release -r win-x64 --self-contained -o out/windows
```

The Windows build can be made on Linux. `--help` lists the options, and Esc quits. Without options it runs the whole speed test against Godot, about eight minutes: see [the test bench](parts/TestBench/README.md). Add `--shot=0` to just look around. `--changes` runs [the changing-world test](parts/TestBench/README.md#the-changing-world-test) instead.

In the cloud, run `source engine/tools/cloud-env.sh` first, then draw without a window:

```
dotnet run --project src/Soulbound.Engine.App -- --headless --frames=30 --shot=1 --picture=out/picture.png
```

A software driver draws there, so check pictures but never quote speeds. Add `--gpu-debug` before a pull request: it must print no `Validation Error`.

## Folders

| Folder | Holds |
|---|---|
| `src/Soulbound.Engine.Contracts` | Everything parts share. **Parts depend on this and nothing else** |
| `src/Soulbound.Engine.Host` | Window, graphics device, frame loop, statistics |
| `src/Soulbound.Engine.StandIns` | A plain version of every part, and working examples of the contract |
| `src/Soulbound.Engine.World` | The world that players change, with collision, on its own thread. See [its README](src/Soulbound.Engine.World/README.md) |
| `src/Soulbound.Engine.App` | The program |
| `parts/` | The real parts. Any project here joins the program by itself, see [parts/README.md](parts/README.md) |
| `tools/` | The shader compiler step and the cloud setup |

## One frame

1. `IFrameSource.Next` returns a `FrameView`: time, camera, characters, spells and settings.
2. `IRenderer.Prepare` sets the sun, shadow slices and spell lights in `FrameConstants` and `LightConstants`.
3. `Update` on the renderer, Characters and Effects, in that order: processor work and uploads.
4. `Compute` in the same order: graphics card work such as animation and choosing what is visible.
5. `IRenderer.Render` opens the passes and lets the features draw each step: Shadow (once for each of four slices), Solid, Outline, SeeThrough, then Overlay on the finished picture.
6. The host copies the picture to the window. A few frames later `IFrameSource.OnStats` gets the frame's cost.

The picture is always `--size` (1920 x 1080 unless given), whatever the window's size is.

In the changing-world test, `FrameView.World` brings what is new in the settlement, ground and characters, already worked out on another thread. After the last frame of a shot the host asks every part that is an `IShowsWorld` what its buffers hold, and compares it with the shared library's world.

## Rules everyone shares

- **World:** metres, Y up, right-handed. Yaw 0 faces +Z. Front faces are clockwise. All as in the Godot test.
- **Depth is reversed:** 1 is near and 0 is far. `PipelineDesc` sets the comparison from the step, so parts rarely notice.
- **Color:** shaders work in linear light. Only the Overlay step uses screen (sRGB) values.
- **Matrices:** write `mul(Matrix, vector)` in shaders and upload C# matrices as they are.
- **Shader structs:** in a block or buffer, a `float3` must start at a multiple of 16 bytes. Fill gaps with single numbers, not a `uint3`.
- **Light:** use `lighting.hlsli` for every lit surface, so all parts match.

## Statistics

`FrameStats` lines up with the Godot report: `script_ms`, `code_and_animation_ms`, `draw_cpu_ms`, `gpu_ms`, draw calls and triangles. Draws that a compute shader decides are read back and counted too.

Two costs are kept apart, so they can't hide or be hidden: `WaitMs` (waiting for the graphics card or window) and `SubmitMs` (handing the frame to the driver, where some drivers also wait). `FrameMs` includes everything.

## Known limits

- **Not yet run on a real graphics card.** The Windows build was tried under Wine with a software driver only.
- **A preview of SDL.** Timing the graphics card needs SDL 3.6, which isn't released. The C# bindings already ship a development build of it (3.5.0). Move to the release when it is out.
- **2x smoothing** is used where the card has it. The cloud's driver doesn't, so it uses 4x.
- **Vulkan only**, on Windows and Linux.
