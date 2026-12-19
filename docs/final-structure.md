# Final structure

The design that [restructure-plan.md](restructure-plan.md) builds toward, after going through its implications. Where the two differ, this
document wins. Nothing here is built yet.

## Decisions

| Question | Decision |
| --- | --- |
| Game choice | Fixed per `KingRenderer`. Switching games disposes one renderer and makes another. Mixing games in one frame is not built; `KingScene` takes no game assumptions so it stays possible. |
| Switch speed | Measured in phase 0 before anything is shared. A shared `KingContext` (GL API, cache layout, ROM access, content stores) is added only if the measurement says construction is the cost. |
| Game-only features | Nullable `Totk` / `Botw` properties on `KingRenderer`, and nullable game groups in `RenderSettings`. |
| Public surface | `KingRenderingSharp` only. Every lower layer stays internal and is seen by the facade, the tests and nothing else. |
| Pipeline access | None. One `Advanced` handle is added the day a host needs something, not before. |
| Settings changes | Per-group version numbers. A change made through `Settings` takes effect on the next `Render`; there is no `Apply` call. |
| Threads | GL thread only, except `IModelPreparer` and model loads on a worker, which hand results back through a queue. |
| Presets | Unknown keys are ignored and missing keys take their defaults. No version field. |
| Scene handles | Direct objects (`RenderActor`, `InstanceBatch`). |
| `ModelView` | Stays in the library, one class over `KingRenderer`. |
| Stability | None promised. `public_types.txt` stays as a review aid, not a contract. |
| Delivery | One branch and one PR per phase. A move-only step gives bit-identical images. |
| Fitted ambient | Fixed before the settings model (phase 0b), so no fitted value ever enters `RenderSettings`. |

The three failures to design against, and the check for each:

| Failure | Check |
| --- | --- |
| The surface grows back | `PublicApiTests` fails on a type not in `public_types.txt`, and the file is edited by hand in review. |
| Game-specific code leaks into the shared API | An architecture test: no `Games.*` type is named in `KingRenderingSharp` outside the runtime factory and `TotkFeatures`. |
| Settings sprawl | A test that fails when a public settings property has no `[Setting]` attribute, no group, or no origin. |

## What the code check found

These are differences between the plan and the repository, in order of how much they change it.

1. **The surface is already mostly internal.** `build/KingRenderingSharp.Layer.props` makes every layer's internals visible to the other
   layers and to the tests. The 129 public types are therefore a deliberate list, not an accident, and shrinking it is a decision about each
   type, not a mass `internal` pass. Of the 129, about 45 are `Content.Animation` and `Games.Totk` types a host does not need, and about 20
   are `Core` and `Gpu` types a host does need (`CacheLayout`, `IRomAccess`, `GpuApi`).
2. **The bench and the regression can see internals today.** `Layer.props` lists `KingRenderingSharp.TestBench`. Phase 5's goal, a bench that
   is purely a consumer, means removing that line and moving what then fails to compile (`ShaderCheck`, `MergedCheck`) to a test project.
3. **The plan leaves out the `Effects` layer.** `KingRenderer.Effects` (`SceneEffects`), the field haze and `SurroundingEffects` are tangled
   with TotK in `BuildRequest`. `SceneEffects` is game-neutral (it drives PtclSharp), so it moves into `KingScene`. `FieldHazeEffect` is
   TotK's and moves into `TotkRuntime`.
4. **`ModelView.FieldHaze` is a TotK setting on a neutral class.** It becomes `RenderSettings.Totk.FieldHaze`.
5. **`KingRenderer.cs` is 300 lines against a 256 guideline,** and the plan's `KingScene` split accounts for about 110 of them. The rest
   (`BuildRequest`, framing, diagnostics) fits.
6. **The regression's threshold is not bit-identical.** It passes at a mean difference of 0.05 and 0.01% of pixels over 16. The decision
   above is bit-identical for move-only steps, so phase 0 must first show that two records of the same build agree exactly (the clouds are
   already held still).
7. **The fitted ambient is two constants and one fitted bounce.** `AmbientLighting` has `AmbientSkyScale`, `AmbientGroundScale` and
   `GroundBounce`'s hue and share, all fitted to screenshots. `SkyLightAnalysis` already ports the analyzer for the sky-cube path; the fix is
   to run it for a colour background too (see phase 0b).

## Layers

The one-way layering stays as it is, with no new project. What changes is where the host-facing types sit.

```
Core ─► Gpu ─► Content ─► Graph ─► Effects
                              └──► Games.Totk   Games.Botw   (do not reference each other)
                                       └──────┬──────┘
                                        KingRenderingSharp   (the only public assembly)
```

`IGameRuntime` is declared in `Graph` so both games can implement it without seeing each other. `KingRenderingSharp` holds the one factory
that maps `KingGame` to a runtime.

## The public surface (target: about 45 types)

| Area | Types |
| --- | --- |
| Entry | `KingRenderer`, `KingGame`, `KingScene`, `RenderActor`, `InstanceBatch`, `LoadedModel` (an opaque handle), `RendererDiagnostics` |
| Settings | `RenderSettings`, `LightSettings`, `CameraSettings`, `ShadowSettings`, `PostSettings`, `DebugSettings`, `PerformanceSettings`, `TotkEnvironmentSettings`, `BotwEnvironmentSettings`, `PaletteOverrides`, `SettingAttribute`, `SettingOrigin`, `BackgroundMode`, `AntiAliasingMode`, `ShadowFocus` |
| Game features | `TotkFeatures`, `BotwFeatures`, `EnvPaletteLibrary`, `DemoShotLibrary`, `TerrainShading`, `CaveShading`, `DepthsShading`, `ITerrainHost`, `IGloomSource`, `BakeLibrary` |
| Actors | `PreparedActor`, `HeldClip`, `BoneOffset`, `ModelPose` |
| Previews | `ModelView`, `ModelPart`, `ModelViewOptions` |
| Preparing | `IModelPreparer`, `PrepareRequest`, `PrepareOutcome`, `OutOfProcessPreparer`, `BackgroundLoader` |
| Plumbing | `CacheLayout`, `IRomAccess`, `GpuApi`, `Camera` |

`SceneView` becomes internal: `AntiAliasing` and supersampling move to `CameraSettings`, and the renderer exposes only
`OutputTexture`. Each type left on the list is one a Prism developer would type; the list is reviewed type by type in phase 5, and a type
that cannot justify its place goes.

## `KingRenderer`

```csharp
public sealed class KingRenderer : IDisposable
{
    public KingRenderer(GpuApi gl, KingGame game, CacheLayout cache, IRomAccess rom, int width = 1280, int height = 720);

    public KingGame Game { get; }
    public RenderSettings Settings { get; }
    public KingScene Scene { get; }
    public RendererDiagnostics Diagnostics { get; }
    public TotkFeatures? Totk { get; }
    public BotwFeatures? Botw { get; }
    public uint? OutputTexture { get; }

    public bool Advance(float deltaSeconds);
    public uint? Render(Camera camera, int width, int height, float deltaSeconds);
    public (Vector3 Center, float Radius) FrameFor(Camera camera);
    public void ReleaseTargets();
}
```

`KingRenderer` owns the pipeline, the view and the runtime, and nothing else a host sets. Every setting a host can change is under
`Settings`; the loose properties it has today (`AoRadius`, `ShadowBias`, `Highlight`, `ShadowFocus`, `ShadowCascades`, `ShadowSliceEnds`,
`TextureMaxSize`, `CompactModelVertices`, `Lighting`, `Totk`) are gone, not forwarded.

`FrameFor` currently writes `AoRadius` and `ShadowBias` back onto the renderer. In the new model the framing result is returned and the
settings carry an `AutoFrame` choice (`AoRadius` and `ShadowBias` are then derived each frame, or taken from `Shadows` when it is off), so
`FrameFor` has no side effect.

### `KingScene`

Takes the actor and instance list code out of `KingRenderer` and owns `SceneEffects`:

`AddActor(PreparedActor)`, `AddActor(RenderActor)`, `RemoveActor`, `ClearActors`, `AddInstances`, `RemoveInstances`, `ClearInstances`,
`Actors`, `Instances`, `Effects`, `LoadModel`, `LoadModelOnWorker`. `SceneChanged` is internal and called by those methods, never by a host.

### `IGameRuntime` (internal, in `Graph`)

```csharp
internal interface IGameRuntime : IDisposable
{
    IGameProfile Profile { get; }
    bool EnableDecompilerCorrections { get; }
    void Prepare(DeferredPipeline pipeline, RenderSettings settings);          // the atmosphere bake, once
    void OnSettingsChanged(SettingsChange change);                             // re-bake, reallocate
    IFrameEnvironment Resolve(RenderSettings settings, SceneInputs inputs);    // TotK: palette, terrain, gloom
    void BeforeFrame(Camera camera, RenderSettings settings, KingScene scene); // TotK: field haze
}
```

`TotkRuntime` and `BotwRuntime` implement it. `TotkFeatures` is what `TotkRuntime` shows a host and holds a reference back to it, so there
is one copy of the state.

## `RenderSettings`

The groups are as in the plan. What this design adds:

- **Defaults leave the game's picture alone.** A user-only control (saturation, bloom scale, haze, cloud brightness, exposure) defaults to
  the neutral value, so a renderer with default settings is the game.
- **`SettingsChange`** is what `OnSettingsChanged` receives: the group and the properties changed since the last frame, found by comparing
  each group's version number with the one the renderer last saw. `Render` reads it once, at the top, so a change takes effect on the
  frame that follows it.
- **Every setting has a group, an origin and a description,** through `[Setting]`. `Origin` is `Game`, `User`, `Debug` or `Performance`. A
  `Game` setting must name its source in its description, and that is tested.
- **Serialisation** is `System.Text.Json` over the groups, unknown keys ignored.
- **`PaletteOverrides`** is a public type with `SetFloat`, `SetColor`, `Remove`, `Clear` and enumeration; the dictionary is inside it.
  Unknown keys are reported through `Diagnostics`. The sky bake key includes the overridden sky fields.
- **No fitted values.** `AmbientSkyScale`, `AmbientGroundScale` and the ground bounce never appear here: phase 0b removes them first.

## Actors

As in the plan's phase 4, with one change: `PreparedActor` is what `IModelPreparer` returns for an actor, so the romfs is never read on the
GL thread. `RenderActor` gets `PlayClip`, `LayerClip`, `HoldClip`, `SetMaterialConstant` and `BoneOffsets`. `ActorVariations` follows
`$parent` while resolving (the open TODO in it).

## `ModelView`

One concrete class over a `KingRenderer` of the right game, with a `ModelViewOptions` record in place of the two subclasses:

```csharp
public sealed record ModelViewOptions(
    bool TransparentBackground = true, bool ShowGrid = false, int SettleFrames = 3, bool UseDepthForSky = false);
```

BotW's values are a preset of this record. `FieldHaze` moves to `RenderSettings.Totk`. `Supersample`, `Hide`, `Pose`, `PreviewCamera`,
`Draw` and `ReadRgba8` stay.

## Phases

| # | Phase | Picture changes | Leaves behind |
| --- | --- | --- | --- |
| 0 | Baseline | no | A recorded regression that two runs of one build reproduce exactly; the four added scenes; a perf baseline (frame time, GPU timer, renderer construction time) and the bench command lines |
| 0b | Ambient from the analyzer | yes, colour-background scenes | The fitted constants and `GroundBounce` deleted; the baseline re-recorded for the changed scenes |
| 1 | One renderer, two games | no | `IGameRuntime`, `TotkRuntime`, `BotwRuntime`, `KingScene`, `TotkFeatures`; the architecture test |
| 2 | `ModelView` over `KingRenderer` | no | `BotwModelView` and `TotkModelView` deleted |
| 3 | `RenderSettings` | no, except the sky bake key fix | `LightingContext` and `TotkSettings` deleted; `--set` and `--settings` in the bench; the attribute test |
| 4 | Actor behaviour in the library | no | `ActorVariations` and `BonePosing` out of the bench |
| 5 | The public surface | no | The reviewed `public_types.txt`; the bench off `InternalsVisibleTo` |
| 6 | The packer | no | `IGamePacker`, done (see Phase 6 results) |

Phases 3 and 4 do not touch the same files and run in either order after phase 2. Phase 1 splits its steps so that code moves apart from
anything that changes behaviour, and every step runs the regression.

### Phase 0b: ambient from the analyzer

`AmbientLighting.ResolveHemisphereColors` uses fitted scales for a colour background, and `GroundBounce` adds a fitted hue and share. The
game takes its character ambient from `scene_shading_analyzer`, whose first step `SkyLightAnalysis` already ports, but only runs for a sky
background. The fix:

1. Run `SkyLightAnalysis` on the palette's baked sky cube whatever the background mode is. The cube is bake output, so a colour
   background does not stop it being built, only drawn.
2. Take the hemisphere from the analyzer's vec4 9/10, and delete `AmbientSkyScale`, `AmbientGroundScale`, `GroundBounce` and
   `TotkSettings.GroundBounce`.
3. Check the analyzer's cube lookup while it is open (correctness item 5). Done: it matches (see the 0b results).
4. Re-record the baseline for the scenes that change, with the before and after sky and ground colours written in the PR (Morning1 is the
   reference: fitted sky `(1.03, 1.15, 1.80)` and ground `(0.62, 0.52, 0.39)` against the analyzer's `(0.66, 0.91, 1.91)` and
   `(1.61, 1.27, 0.87)`).

## Phase 0 results (2026-12-18)

Machine: RTX 5070, driver 610.88, 640 px, Release.

- **Regression:** 24 scenes (the 18 old ones, four new, and the two BotW ones). Two independent `record` runs of one build are byte-identical
  for all 24 (`cmp`), so a move-only step can be held to bit-identical. A full record takes about 59 s.
- **Fixed on the way:** the two BotW scenes had not rendered since `--height` became the picture's height (6e48237); BotW's camera offset is
  now `--lift`.
- **New scenes:** `held_variation` (the giant's eye, close up), `cutscene_shot` (`Dm_ZE_0010_C19`), `face_bones` (Sonia: face layer and a
  head turn), `palette_nested` (`Cloud0.ColorBase`, `Cloud1.ColorHilight`).
- **Frame cost:** Zelda 2.4 ms/frame (CPU submit median 1.6 ms, GPU 4.9 ms, 90 KB/frame allocated); 25 instances 3.6 ms; Sonia close-up
  2.5 ms (138 KB/frame).
- **Renderer construction:** 365-375 ms for TotK with the program cache warm (`renderer constructed in` in the bench output). This is the
  cost of switching to a TotK renderer today.
- Baselines are in `C:/Users/dylan/krs-regression/golden-a` (per machine, not committed). Command lines for the showcase and the cutscene
  matches are the `scenes.json` entries and the command in `cutscene-match.md`.

## Phase 0b results (2026-12-18)

`EnvironmentCubeStage` now draws the sky cube whatever the background is, so the analyzer's reading is the ambient for a colour or
transparent background as well as a sky one. `AmbientSkyScale`, `AmbientGroundScale`, `AmbientLighting.GroundBounce`,
`TotkSettings.GroundBounce` and the bench's `--bounce` are deleted. The cube's ground half, and the ground drawn below the horizon, is the
sky postfx's own `GroundColor` times the ambient scales, with no fitted scale or sunlit bounce.

- **Pictures:** a colour-background scene moved by a mean of 0.2/255 from the sky change alone. After the ground change the lit scenes
  moved by 0.4-2.9/255 with no visibly changed pixels, and `cutscene_shot` by 6.7/255 because its drawn ground is now darker and browner.
  Baseline re-recorded (26 scenes, two records byte-identical); the pre-change one is `golden-pre0b`.
- **Two scenes added:** `colour_background` (sunset palette) and `colour_background_noon`, since the regression had no colour-background
  scene to check this against.
- **Still open:** `SkyHue` stays as the sky ambient only while the real sky shader is unavailable (`UseRealSkyShader` off or the program not
  linked), marked `TODO`.
- **Analyzer cube lookup: checked, matches.** The step-0 pixel program of `scene_shading_analyzer` (decompiled from `AglShader.sharcb` with
  BfShaderSharp; no Ghidra was needed) reads the six axes at mip 3, then the "above" and "below" colours at `(nx, ±n, -nz)` scaled by
  `1/max`, with `(nx, n, nz)` the normalised `(back.x, 1, back.z)` of the camera. The scale only projects the direction onto the cube, so
  the lookups are the port's `(behind.X, ±behind.Y, -behind.Z)`, and `CubeEnvironment.Sample` takes that lookup direction as it is. The
  `-1/max` in the earlier note was the sign of z in this projection, not a different lookup.

## Phase 1 and 2 results (2026-12-18)

- `KingRenderer` takes a `KingGame`; `IGameRuntime` has `TotkRuntime` and `BotwRuntime`; `GameRuntimes` is the only facade file that names either game besides `Features/`. `ArchitectureTests` enforces it.
- `KingRenderer` is 170 lines and `KingScene` 156. `BotwBench` is gone: BotW renders through `KingRenderer` in the bench.
- `ModelView` is one sealed class over a `KingRenderer`, with `ModelViewOptions.For(game)` holding the three per-game differences (first-picture frames, sky cut by depth, shadows fitted to the model). `BotwModelView` and `TotkModelView` are deleted.
- Regression is 28 scenes (adds `modelview_totk`, `modelview_botw`). Byte-identical to before except BotW's Link and its preview: about a dozen pixels at the eyes (mean 0.001/255) now that BotW draws through the full renderer. Those two baselines were re-recorded.
- Still open from phase 1: the construction-time split (370 ms) between shared and per-game parts.

## Phase 3 results (2026-12-18)

- `LightingContext` and `TotkSettings` are deleted. `RenderSettings` (facade) is `CommonSettings` (Light, Camera, Shadows, Post, Debug, Performance, in `Content.Rendering.Settings`, which the layers below read as `frame.Settings`) plus `Totk` (`TotkEnvironmentSettings`) and `Botw` (`BotwEnvironmentSettings`), each null for the other game.
- `KingRenderer` has no settable tuning property left: `Lighting`, `AoRadius`, `ShadowBias`, `CompactModelVertices` and `TextureMaxSize` are gone. What stays are per-frame inputs, not settings: `Highlight`, `ShadowFocus`, `ShadowCascades` and `ShadowSliceEnds`.
- Every setting has `[Setting]` with a label, origin and description; tests fail on a property without one and on a `Game` setting whose description does not mention the game. `Describe()`, `Set(path, text)`, `ToJson()`, `LoadJson()` and `CopyFrom()` serve panels, the bench and presets. Unknown keys are ignored and missing ones keep their value.
- The bench takes `--settings <json>` and `--set Group.Name=v;...` in place of the hand-written options (`--sun`, `--azimuth`, `--palette`, `--noclouds` and the rest). `scenes.json` uses `--set`.
- Result: all 28 regression scenes are byte-identical to the baseline.
- Fixed on the way: the sky bake key includes what the palette's own fields (overrides included) make of the sky, and `EnvPalette` reads `float` values as well as `double`, so a typed `SetFloat` or `SetColor` takes effect.
- `PresentGrade` saturation is now `Post.Saturation` for both games (default 1).
- Not done in this phase: the renderer does not yet act on group versions. Everything is still re-read each frame, which gives the "applies on the next Render" behaviour; versions are used by `ModelView` to know when a picture needs full settling. Reacting per group (re-bake on a palette change, reallocate cascades on a resolution change) is left until it is measured to matter. Unknown palette-override keys are not yet reported through `Diagnostics`, and `AntiAliasing`/`Supersample` still live on the view and `ModelView`.

## Phase 3 leftovers and phase 4 results (2026-12-18)

- `AntiAliasing` is `Camera.AntiAliasing`; `ModelView.Supersample` is gone (a preview defaults it to FXAA). `KingRenderer.SettingsChanged` raises the groups that moved since the last frame. A palette override whose key the palette lacks is warned of once. The sky bake and shadow caches were already keyed, so nothing is redone per version; reacting to versions stays unmeasured and unneeded until a frame shows it.
- Origins were corrected where a description claimed the game for this renderer's own choice (flare constants, sprite sizes, shadow sizes). Exposure, bloom, saturation, shadows, flare, AO and anti-aliasing were already in the common groups; the TotK group holds only what BotW has no counterpart of.
- `RenderActor` has `PlayClip`, `LayerClip`, `HoldClip`, `SetMaterialConstant` and `BoneOffsets`, the offsets applied to the pose every frame. `ActorVariations.Prepare(rom, actor, model)` returns a `PreparedActor`; `KingScene.AddActor(PreparedActor)` holds its clips, and `AddActor(actorName, modelName)` does both for a renderer made with a romfs. `ActorVariations.cs` and `BonePosing.cs` are gone from the bench, which only parses options (`ActorOptions`).
- All 28 scenes stayed byte-identical, `face_bones` and `held_variation` included.
- Not done: the out-of-process preparer still returns a model name, so a host that must keep the romfs off the GL thread calls `ActorVariations.Prepare` itself on its own thread; the `$parent` TODO is still open, because I have not seen what a file with a parent looks like.

## Closing the leftovers (2026-12-18)

- **`$parent`:** a ModelInfo or EventColorVariationParam file that leaves out `ModelVariationAnims` names `Work/Component/<Dir>/<Parent>.<kind>.gyml` as `$parent`, and the parent's file is packed with the parent actor (111 of 11,568 files, mostly `Armor_*_Lower` and `_Upper` inheriting from `_Head`). `ActorVariationFiles` (Core) follows it, a file's own list winning. A test on the real romfs (`KRS_TOTK_ROMFS`) checks that `Armor_001_Lower` gets `Armor_001_Head`'s clips.
- **Preparer returns `PreparedActor`:** the packing process reads the clips from the romfs it prepared from and answers with `KRS_VARIATION` lines, so `IModelPreparer.PrepareAsync` hands a host the model and its clips without the GL thread touching the romfs. `KingScene.AddActor(actorName, modelName)`, which read the romfs on the GL thread, is gone. The variations are read from the plain romfs, not from mod layers.
- **Construction time (phase 1's open item), TotK 337 ms, BotW 81 ms, warm cache:** TotK spends 143 ms loading the game's data (palettes, shots, post-fx, colour tables) before the GL work, 145 ms building the pipeline's programs and 36 ms on the sky bake; the shared content stores take 6 ms. BotW spends 56 ms on the pipeline. What a shared context could share is under 10 ms, so there is none: switching games is the cost of the other game's own data and programs.

## Phase 5 results (2026-12-18)

- Public types went from 153 to 92. What a host needs is public; what a signature of those drags in stays public only as far as the compiler requires (`LoadedShape`, `LoadedTexture`, `GpuMemory`, `InstanceShadowRuns`, `SceneEffects`, `EffectInstance`, `RomRecording`, `LayeredRom`, `BakeActor`). The target of under 50 is not met: a further cut needs those signatures changed, not more types hidden, and the settings groups cannot go (they are the property types of `RenderSettings`).
- Hidden, with the control kept: the animation manifests, `AnimSlot` and `AnimChannel` (the actor has `ClipNames`, `PlayClip`, `StopClip`, `CurrentClip`, `ClipFrame`, `ClipPlaying`, `LayerClip` returning a `ClipLayer`, `HoldClip`, `PosedBones()` returning `ActorBone`s); `Pipeline`, `View`, `ExternalTextures`, `SharedTextures` and `BuildRequest` of the renderer (`renderer.Diagnostics` has the view mode, buffer reads, probes, pass times and draw counts, `OutputUv` the texture coordinates); the raw GL calls of `GpuApi` (a host that needs GL uses its own). `SceneFramingCalculator` and `ShadowCascadeLayout` stay public because a host that frames its own camera or sets its own cascades needs them.
- Lost on purpose: handing the renderer a hand-built animation clip. If a host needs that, a clip type is added to the facade then; nothing hidden has to be made public again for it.
- The bench no longer sees internals. Its GL probes (`--check-*`, `--bindless-limit`) are the new `KingRenderingSharp.GlChecks` project, which does; the bench uses `Silk.NET.OpenGL` itself where it needs raw GL.
- All 28 scenes stayed byte-identical and the tests pass.
- The cascade inputs are settings (next section).

## Cascade settings (2026-12-18)

`ShadowFocus`, `ShadowCascades` and `ShadowSliceEnds` are `Shadows.Focus`, `Shadows.Cascades` and `Shadows.SliceEnds`, set like any other setting, in code, by `Set("Shadows.SliceEnds", "16,64")`, or in a preset (a sphere is `{"Center":{"X":..,"Y":..,"Z":..},"Radius":..}`, a list of them a JSON array). A list is held by value: assigning the same numbers again is no change, and a different one counts as a change of the group, so a host that moves the cascades with its camera every frame raises `SettingsChanged` for `Shadows` every frame. That is stated in the setting's description. `ShadowFocus` moved to `Content` so the settings can hold it. The 28 scenes stayed byte-identical.

## Phase 6 results (2026-12-18)

BotW preparation already worked, through `IsBotw` checks scattered in the packer, so this was a refactor, not new work. `IGamePacker` (`ExportSystem`, `ExportEffects`, `DeferredModel`, `Variations`) has `TotkPacker` and `BotwPacker`; `GamePackers.For(romfs, game)` takes `--game totk|botw` and, without it, looks at the dump as before. `SystemExporter` became `TotkSystemExporter` and no longer has a BotW branch; `DeferredExporter` takes its model name; `PackRun` asks the packer for an actor's variations, which a BotW actor has none of (before, it opened the BotW romfs as a TotK one for them). A fresh preparation of both games into empty caches wrote system packs byte-identical to the existing ones, and all 28 scenes stayed byte-identical. The host API did not change.

## Character map setting (2026-12-18)

`Shadows.CharacterMap` (`ActorShadowMap`, default `Automatic`) is the scene's choice for every actor left on `Automatic`: `Shared` leaves all characters to the global cascades, `Own` gives every character in view a map of its own, `Automatic` the nearest `CharacterMaps` of them. An actor's own `ShadowMap` still wins, so one character can be marked `Own` in a `Shared` scene or the reverse. `ActorShadowMap` moved to `Content` for it. Four scenes check that the setting draws exactly what marking each actor does, for `Own` and for `Shared`; `Shared` differs from the default, so the setting has an effect. Not traced: whether a character with a map of its own also reads the global cascades for its surroundings.

## Gap audit (2026-12-18)

Closed in the audit:

- **Character maps, traced.** A pixel a character's shapes draw reads that character's own map when it is inside the character's box and the global cascades outside every box; everything that is not a character reads the cascades. Nothing reads both, so "own map plus the global one" is not what `Own` does, and it is not built.
- **Variations through mod layers.** The packer read an actor's variations from the plain romfs; `IGamePacker.Variations` now takes the mod folders and reads through them.
- **`AutoFrame` and `FrameFor`.** The design had `AutoFrame` in the settings and `FrameFor` without side effects; the code still wrote `AoRadius` and `Bias` into the settings. `Shadows.AutoFrame` now takes both from the size of the visible actors and instances each frame, through the frame request, leaving the settings' own values alone. `FrameFor` returns the middle and radius and sets the camera's planes, and nothing else. The bench turns `AutoFrame` on in its plain scenes and the 32 scenes stayed byte-identical.
- **Unit tests for what a host drives on an actor:** `ClipLayer` has them. `PlayClip`, `HoldClip`, `BoneOffsets`, `SetMaterialConstant` and `PosedBones` need a loaded model, so they are covered by the regression scenes (`clip`, `held_variation`, `cutscene_shot`, `face_bones`) and not by unit tests.

Settled by measurement or decision:

- **Does sharing a context help switching?** No. TotK builds in 337 ms and BotW in 81 ms with a warm cache, and what a shared context could share is under 10 ms.
- **Per-group reactions.** The renderer raises `SettingsChanged` and does nothing more per group. The sky bake and the shadow caches already key by value, so a setting that did not change redoes nothing.
- **`Diagnostics`** has the members the bench and the regression read.
- **Public surface:** 92 types, accepted.
- **The Sonia shadow stair-step** was dropped by the user.

What is left, none of it a gate:

- **The 22 `TODO`s in `src`.** Six are things about the game that are not known (the slope-scaled shadow offset in `ShadowStage`, `EntranceInterior`'s mask coordinates, `ParticleBlocks`' callback, `VolumeMaskPass`' custom samplers, `TotkPreShadingEnvironment`'s YFog, `AmbientLighting`'s sky hue standing in for the analyzer when the game's sky shader is missing). The rest are cleanups: names and enums in the animation manifests, scalar maths in `SkeletonPose` and `TexSrtBake`, `FramebufferCheck`, and `LayeredRom`'s memory maps. The fitted ambient constants (`AmbientSkyScale`, `AmbientGroundScale`, `GroundBounce`) are fitted to screenshots and stay so until the analyzer path covers every case.
- **Files over the 256-line guideline that the restructure did not touch:** `ShadowStage` (403), `PackModelSource` (402), `EffectExporter` (303), `BakeLibrary` (295), `RenderTargets` (293), `TerrainShading.Water` (276), `PackAnimations` (274), `GLProgramBuilder` (263). The files the restructure made or reshaped are all under it.
- **The `Game`-origin descriptions** are my reading of the code and were not checked against the game; a wrong one shows a panel claiming the game does something it does not.
