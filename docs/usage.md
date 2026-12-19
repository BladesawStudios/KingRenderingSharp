# Using KingRenderer

The code that goes with this is the example in the [README](../README.md#using-it-from-a-tool).

- `KingRenderer(gl, game, cache, rom)` - one renderer for either game (`KingGame`). It enters its own GL state around its work and restores the host's afterwards.
- `Settings` (`RenderSettings`) - everything that changes how a frame looks, in groups (`Light`, `Camera`, `Shadows`, `Post`, `Debug`, `Performance`, and `Totk` or `Botw` for what only that game has). Set a property, or `Set("Camera.Exposure", "0.8")`, or load a preset with `LoadJson`. Changes apply on the next `Render`, and `SettingsChanged` says which groups moved.
- `Scene` (`KingScene`) - the placed actors and instance batches. A `RenderActor` plays and layers clips by name (`PlayClip`, `LayerClip`, `HoldClip`), turns bones (`BoneOffsets`, `PosedBones()`), and is not sealed: override `ModifyPose` to apply your own physics, or set `ExternalPose` and `TransformOverride` to supply your own bones and placement.
- `Totk` / `Botw` (`TotkFeatures`, `BotwFeatures`) - what exists in one game only: palettes, shots, terrain, caves, the gloom, effects. Null for the other game.
- `Diagnostics` (`RendererDiagnostics`) - the view mode (albedo, normal, shadow, AO, pass ID, raw HDR), buffer and PNG/HDR readback, probes, GPU and CPU pass times and draw counts of the last frame.
- `ModelView` - a ready-made preview of one model for a tool that only wants a picture of it.
- `Log.Sink` - messages go to the console unless a host sets this to take them, or to null to silence them.
- The world is right-handed and Y-up, the games' own: cameras, placements and the sun are given in it as they are.

## The cache

`KingRenderingSharp.Packing`, the pack tool, is built into `krs-pack\` beside your executable on build and on publish, and `OutOfProcessPreparer` runs it. The cache it writes is:

- one `system.bfgd` with programs, deferred material blocks, system textures, effects and grass programs
- a `.bfap` pack for each model under `_packs\`, with a folder of prepared shader archives
- the packs of baked lighting under `_bake\`

`GrassPrograms.Of(cache)` reads the grass programs.
