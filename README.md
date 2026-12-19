<div align="center">

<img src="docs/images/Logo.png">

<img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4?style=flat-square&logo=dotnet&logoColor=white&labelColor=24292f"> <img alt="OpenGL 4.5" src="https://img.shields.io/badge/OpenGL-4.5-5586A4?style=flat-square&logo=opengl&logoColor=white&labelColor=24292f"> <img alt="TotK and BotW" src="https://img.shields.io/badge/games-TotK%20%C2%B7%20BotW-3b8f6a?style=flat-square&labelColor=24292f">

[Use it](#using-it-from-a-tool) · [Architecture](docs/architecture.md) · [Build](#building)

<img src="docs/images/hero.gif" alt="A TotK cutscene prerender on the left; on the right, KingRenderingSharp stepping through its render passes to the same picture." width="900">

<sub>Prerender from TotK on the left, KingRenderingSharp on the right.</sub>

</div>

KingRenderingSharp (KRS) is a rendering library that drives the decompiled shaders from *Tears of the Kingdom* and *Breath of the Wild*. It handles the whole process, from asset preparation to render state, so other tools can render their content just like the game does. That makes it useful for fan renders, accurate mod icons, and new prerendered cutscenes.

## What it does

- Runs the games' own shader programs through a deferred G-buffer and resolve, with cascaded shadows, screen-space AO, a precomputed sky and clouds, terrain, and particle effects.
- Plays skeletal, material and visibility animation, and lets you override an actor's pose to drive your own physics.
- Keeps every look-affecting option in one settings model that you can set by name or load from a JSON preset.
- Supports both games through profiles. TotK is the full one; BotW draws its G-buffer with the game's own programs and uses a placeholder resolve.

> Everything below describes TotK.

## A frame

```mermaid
flowchart LR
    A[Setup] --> B[G-buffer]
    B --> C[Shadows]
    C --> D[Screen-space<br/>lighting]
    D --> E[Sky]
    E --> F[Resolve]
    F --> G[Forward +<br/>effects]
    G --> H[Lens flare]
    H --> I[Tonemap]
    I --> J[Highlight]
```

See [docs/architecture.md](docs/architecture.md) for the stages and how to add a game.

## Using it from a tool

```csharp
using KingRenderingSharp;
using KingRenderingSharp.Core.Rom.Games;
using KingRenderingSharp.Core.Storage;
using KingRenderingSharp.Hosting.Preparers;

// Off the GL thread: shared assets (cheap after the first run) then the actor.
IModelPreparer preparer = new OutOfProcessPreparer();
await preparer.EnsureSystemAssetsAsync(romfs, CacheLayout.Default);
var prepared = await preparer.PrepareAsync(new PrepareRequest(romfs, "Npc_Zelda", CacheLayout.Default));

// On the GL thread
using var rom = TotkRom.Open(romfs);
var renderer = new KingRenderer(gl, KingGame.Totk, CacheLayout.Default, rom);
renderer.Settings.Camera.Exposure = 0.8f;
var actor = renderer.Scene.AddActor(prepared);
actor.PlayClip("Wait");

// Each frame.
renderer.Advance(deltaSeconds);
uint? texture = renderer.Render(camera, width, height, deltaSeconds);
// Draw "texture" bottom row first.
```

Preparing a model happens off the GL thread, and rendering happens on it. The renderer restores your GL state when it is done, so it can share a context with a host like an ImGui app. Settings, posing, diagnostics and the cache are covered in [docs/usage.md](docs/usage.md).

To use it in a project, reference it and import the targets file:

```xml
<ProjectReference Include="vendor\KingRenderingSharp\src\KingRenderingSharp\KingRenderingSharp.csproj" />
<Import Project="vendor\KingRenderingSharp\build\KingRenderingSharp.targets" />
```

## Architecture

The core doesn't know about any one game, and each game is a profile on top of it. Each layer only references the ones below it.

```mermaid
flowchart BT
    Core[Core<br/>cache, ROM, imaging, log] --> Gpu[Gpu<br/>GL calls and state]
    Gpu --> Content[Content<br/>animation, assets, shaders, contracts]
    Content --> Graph[Graph<br/>pipeline and shared passes]
    Graph --> Totk[Games.Totk]
    Graph --> Botw[Games.Botw]
    Graph --> Effects[Effects<br/>particles]
    Totk --> Host[KingRenderingSharp<br/>KingRenderer, scene, hosting]
    Botw --> Host
    Effects --> Host
```

See [docs/architecture.md](docs/architecture.md) for the layout, the frame and how to add a game.

## Building

```bash
git clone --recursive https://github.com/BladesawStudios/KingRenderingSharp.git
dotnet build KingRenderingSharp.slnx
```

The dependencies are managed submodules under `vendor/`, so preparation needs no Windows binaries (it has not been run on Linux yet). Everything targets net10.0.

`KingRenderingSharp.Packing` on its own:

```bash
KingRenderingSharp.Packing ensure-system --romfs <romfs> [--cache <dir>]
KingRenderingSharp.Packing prepare --romfs <romfs> --actor <name> [--cache <dir>] [--mod <romfs dir>]... [--no-anims] [--force]
KingRenderingSharp.Packing prepare-batch --romfs <romfs> --list <file> [--cache <dir>] [--mod <romfs dir>]... [--jobs <n>]
KingRenderingSharp.Packing prepare-bake --romfs <romfs> --list <file> [--cache <dir>]
```

A headless GL bench renders one actor to a PNG for checking changes without a host:

```bash
dotnet run --project tests/KingRenderingSharp.TestBench -- --game totk --romfs <romfs> --actor Npc_Zelda_AncientHyrule --out zelda.png
```
