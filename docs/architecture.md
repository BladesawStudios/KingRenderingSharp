# Architecture

The renderer has a game-neutral core and one profile per game. A profile knows how its game's shaders want to be fed, and the core knows how to draw a frame.

## Layers

Each layer is a project that references only the layers below it, so a violation doesn't compile. Internals are shared between layers through `build/KingRenderingSharp.Layer.props`, and `PublicApiTests` pins the types a host can see.

| Layer | Project | What it is |
| --- | --- | --- |
| 0 | `Core` | cache layout, ROM access, image export, the log |
| 1 | `Gpu` | GL calls and state, program building, GPU matrix layout |
| 2 | `Content` | camera and lighting state, animation, uniform block writer, shader program cache, model loading |
| 3 | `Graph` | the pipeline, render targets, drawing and the passes any game can use |
| 4 | `Effects` | particle effects, played through PtclSharp |
| 4 | `Games.Botw`, `Games.Totk` | everything specific to one game; they don't reference each other |
| 5 | `KingRenderingSharp` | `KingRenderer`, `RenderActor`, views, background loading and the model preparers |

Only `Gpu` references Silk.NET.OpenGL, so every GL call goes through `GpuApi`. Its calls and enums are generated. When code needs one that isn't there, add it and run:

```bash
dotnet run --project tools/GpuApiGenerator -- <repo root> src/KingRenderingSharp.Gpu/Gpu/Api
```

`Effects` is the one exception: it hands `GpuApi.Native` to PtclSharp so the games' particles are drawn by a single implementation.

## A frame

`DeferredPipeline.RenderFrame` builds a `FrameContext` from the request and runs the profile's stages in order. Each stage reads what the stages before it left on the context and adds its own output.

TotK's order, from `TotkFrameGraph.cs`: setup, frame constants, G-buffer, shadows, screen-space lighting, pass-ID mask, sky, resolve, grid, known material fixes, forward, lens flare, tonemap, highlight.

## Telling the core about a game

The core describes a frame in neutral terms (`CameraData`, `SceneLightingData`, `SkinningData`). `IGameProfile` turns them into uniform blocks (`Ubo`s) and supplies:

- `ShaderBindings`, the binding points the shared passes use
- `IShaderSources`, how the game's decompiled GLSL is cleaned and instanced
- `CreateFrameGraph`, the ordered stages

A game's palette, sky and cloud data travel as an opaque `IFrameEnvironment`, which the profile's stages read as their own concrete type. The world is right-handed and Y-up, as in the games.

## Adding a game

1. Make a `KingRenderingSharp.Games.<Game>` project with a `<Game>Bindings` class.
2. Describe each uniform block as a `UboSpec` and fill it with a `UboWriter`. The Wild-era camera, light and scene-material slots are in `Content/Graphics/Ubos/Gsys*`, and what each slot holds is in [uniform_blocks.md](uniform_blocks.md).
3. Write the camera, lighting and actor builders, and a `<Game>Profile : IGameProfile` that exposes them.
4. Write the stages the game needs, reusing the neutral ones in `Graph/Pipeline/Frame`.
5. Assemble them in a `<Game>FrameGraph`, return it from `CreateFrameGraph`, and pass the profile to `DeferredPipeline`.
6. Add snapshot tests for each new uniform block builder.

## Shaders

The renderer's own GLSL is in each layer's `Glsl/` folder, one file per shader, loaded with `GlslFiles.Load("Totk/Sky/LensFlare/Bright.frag")`. The games' decompiled shaders are never committed: the preparer writes them to the cache and the pipeline loads them from there. `GlslFilesTests` fails if GLSL ends up inside C# or a decompiler-named symbol turns up in `Glsl/`.

## Tests

```bash
dotnet test KingRenderingSharp.slnx
```

Each layer has its own test project that references only that layer. `KingRenderingSharp.Tests` covers what spans layers. None of them need a GL context or a romfs.

Uniform block builders are pinned to recorded SHA-256 snapshots. After a deliberate layout change, re-record them with `KRS_UPDATE_SNAPSHOTS=1`.

`tests/KingRenderingSharp.TestBench` is the GL check. It prepares an actor, renders it in a hidden GL 4.5 window, and writes a PNG. `--frames <n>` reports per-frame timing and allocations, `--instances <n>` draws that many copies as one batch, and `--effect <file>:<set>` plays a particle effect.

`tests/KingRenderingSharp.RenderRegression` runs the test bench over a fixed set of scenes and compares them with images recorded on your machine. See its README.
