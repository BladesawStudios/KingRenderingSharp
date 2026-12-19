# KingRenderingSharp

A C# OpenGL rendering library for the King Era Zelda games.

The renderer is built around game profiles. TotK is the full one; *Breath of the Wild* draws its G-buffer with the game's own programs and a placeholder resolve. Everything below is TotK.

## Using it from a tool

```csharp
using KingRenderingSharp;
using KingRenderingSharp.Core.Rom.Games;
using KingRenderingSharp.Core.Storage;
using KingRenderingSharp.Hosting.Preparers;

// Off the GL thread: shared assets (cheap after the first run), then the actor, with the clips its own files pick for it.
IModelPreparer preparer = new OutOfProcessPreparer();
await preparer.EnsureSystemAssetsAsync(romfs, CacheLayout.Default);
var prepared = await preparer.PrepareAsync(new PrepareRequest(romfs, "Npc_Zelda", CacheLayout.Default));

// On the GL thread (a 4.5-capable context).
using var rom = TotkRom.Open(romfs);
var renderer = new KingRenderer(gl, KingGame.Totk, CacheLayout.Default, rom);
renderer.Settings.Camera.Exposure = 0.8f;          // every setting is in a group; renderer.Settings.Describe() lists them
var actor = renderer.Scene.AddActor(prepared);
actor.PlayClip("Wait");

// Each frame.
renderer.Advance(deltaSeconds);
uint? texture = renderer.Render(camera, width, height, deltaSeconds);
// Draw `texture` - bottom row first, the GL way. renderer.OutputUv gives ImGui's uv0/uv1.
```

- `KingRenderer(gl, game, cache, rom)` - one renderer for either game (`KingGame`). It enters its own GL state around its work and restores the host's afterwards.
- `Settings` (`RenderSettings`) - everything that changes how a frame looks, in groups (`Light`, `Camera`, `Shadows`, `Post`, `Debug`, `Performance`, and `Totk` or `Botw` for what only that game has). Set a property, or `Set("Camera.Exposure", "0.8")`, or load a preset with `LoadJson`. Changes apply on the next `Render`, and `SettingsChanged` says which groups moved.
- `Scene` (`KingScene`) - the placed actors and instance batches. A `RenderActor` plays and layers clips by name (`PlayClip`, `LayerClip`, `HoldClip`), turns bones (`BoneOffsets`, `PosedBones()`), and is not sealed: override `ModifyPose` to apply your own physics, or set `ExternalPose` and `TransformOverride` to supply your own bones and placement.
- `Totk` / `Botw` (`TotkFeatures`, `BotwFeatures`) - what exists in one game only: palettes, shots, terrain, caves, the gloom, effects. Null for the other game.
- `Diagnostics` (`RendererDiagnostics`) - the view mode (albedo, normal, shadow, AO, pass ID, raw HDR), buffer and PNG/HDR readback, probes, GPU and CPU pass times and draw counts of the last frame.
- `ModelView` - a ready-made preview of one model for a tool that only wants a picture of it.
- `Log.Sink` - messages go to the console unless a host sets this to take them, or to null to silence them.
- The world is right-handed and Y-up, the games' own: cameras, placements and the sun are given in it as they are.

### Build integration

Reference `src/KingRenderingSharp/KingRenderingSharp.csproj` and import the targets file:

```xml
<ProjectReference Include="vendor\KingRenderingSharp\src\KingRenderingSharp\KingRenderingSharp.csproj" />
<Import Project="vendor\KingRenderingSharp\build\KingRenderingSharp.targets" />
```

It builds the pack tool, `KingRenderingSharp.Packing`, into `krs-pack\` beside your executable, on build and on publish; `OutOfProcessPreparer` runs it.
The cache it writes is one `system.bfgd` (programs, deferred material blocks, system textures, effects and grass programs), a `.bfap` pack with a folder of
prepared shader archives for each model under `_packs\`, and the packs of baked lighting under `_bake\`. `GrassPrograms.Of(cache)` reads the grass programs.

## Architecture

A game-neutral core plus one profile per game; see [docs/architecture.md](docs/architecture.md) for the layout, the frame and how to add a game.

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

## Debugging switches

Environment variables:

| Variable | Effect |
| --- | --- |
| `KRS_GL_TRACE=1` | Check for GL errors after every pass, not just once per frame, to find which pass raised one. |
| `KRS_SKY_ORDERS=<n>` | Scattering orders the sky precompute bakes (default 6). |
| `KRS_SKY_DUMP=<file>` | Write the baked inscatter table (raw floats) to a file. |
| `KRS_CLOUD_DUMP=<file>` | Write the cloud pass's `Common` uniform block to a file. |
