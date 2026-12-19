# Restructure plan: one renderer, one settings model, one public surface

The work that settles KRS's shape before Prism is built on it and before BotW goes past model previews. After it, new work should add to
KRS rather than move it. The phases are ordered so that each one leaves the build green, the render regression passing and the bench
working.

Nothing outside this repository calls the API yet: Prism does not reference KRS, and Albero only vendors it as a submodule. So the API
can break freely, and nothing needs migrating except the bench, the render regression and the tests.

## Where things stand

The core holds up. Dependencies run one way (Core → Gpu → Content → Graph → Games.Totk / Games.Botw → KingRenderingSharp). A game plugs
in through `IGameProfile` and its own `IFrameGraph`. Every look bug fixed recently was fixed locally (the strokes, the Hinox eye, the
hair), not by restructuring. Nothing here changes the layers or the profile seam.

What is not settled is everything above the seam:

1. **Two front doors, and the main one is TotK's.**
   - `KingRenderer` builds `new TotkProfile()` itself and exposes `TotkSettings Totk` and the TotK `RenderEnvironment`.
   - Its `TerrainShading`, `CaveShading` and `DepthsShading` are `(Pipeline.Graph as TotkFrameGraph)?.…`.
   - `BuildRequest` calls `Environment.Resolve(Totk, Terrain, Gloom)` and surrounds the camera with TotK's field haze.
   - `ModelFactory` takes a `TotkSettings` just to read `EnableKnownMaterialFixes`.
   - BotW does not use `KingRenderer` at all. `BotwModelView` assembles its own `KingContent`, `DeferredPipeline(…, new BotwProfile())`,
     `SceneView`, `ModelLoader`, external and shared textures, lighting and environment, and builds `FrameRequest`s by hand. That is a
     second copy of `KingRenderer`'s job.
   - `ModelView` is the only game-neutral entry, and it only previews one model.
2. **No settings model.** What a host can change is scattered over:
   - `LightingContext` (14 properties: sun, background, exposure, scales, bloom, grid, `EdgeFovDegrees`, `SyntheticLightPrePass`, …);
   - `TotkSettings` (51 properties: palette and shot, fog, sky, clouds, sun and moon sprites, lens flare, shadows, saturation,
     `MergedDraws`, `EnableKnownMaterialFixes`);
   - loose properties on `KingRenderer` (`AoRadius`, `ShadowBias`, `Highlight`, `ShadowFocus`, `ShadowCascades`, `ShadowSliceEnds`,
     `TextureMaxSize`, `CompactModelVertices`);
   - `SceneView` (`AntiAliasing`, `Mode`, supersampling);
   - `TotkSettings.PaletteOverrides`, an untyped `Dictionary<string, object?>` keyed by the game's field names.

   Shadow settings are split across three of those. Debug switches, performance knobs, game-authentic values and the user's own look
   controls sit side by side with nothing marking which is which.
3. **Library behaviour lives in the bench.** These are things Prism will need, written in `tests/KingRenderingSharp.TestBench`:
   - `ActorVariations`: the actor's own `ModelVariationAnims` from its ModelInfo and EventColorVariationParam files. Without it a Hinox
     gets the wrong eye and a cutscene actor the low-resolution textures.
   - Holding material and texture-pattern clips at a frame, and `--matanim-set`, which overrides a held clip's constant.
   - `--face`: skeletal clips layered over the body clip, optionally only for bones whose names start with given prefixes.
   - `BonePosing`: turning and moving named bones on top of the playing clip.
   - `--turn`, and choosing a clip by name with a useful error.
4. **The public surface is the whole pipeline.** `public_types.txt` pins 129 types. Among them are `DeferredPipeline`, `RenderTargets`,
   `ShadowCache`, `ShadowCascadeLayout`, `FrameRequest`, `FrameResult`, `ActorRenderInput`, `InstanceShadowRuns`, `ExposureMeter`, 31 types
   of `Games.Totk` (cloud post-fx layers, `TotkEnvironment`, …) and 57 of `Content.Animation`. A host that uses any of these is welded to
   the pipeline's insides.
5. **The packer is TotK's.** `KingRenderingSharp.Packing` references `Games.Totk` (in `DeferredExporter`, `EffectExporter`,
   `SystemExporter`).

## What "done" means

- One `KingRenderer` for both games, made for a game, with game-only features behind a typed, nullable extension.
- `ModelView` is a thin wrapper over it, and `BotwModelView` stops building a pipeline of its own.
- One typed settings object that is the whole of what a host can change, serialisable, with metadata a UI can be generated from, and
  with every non-game value marked as such.
- Actor variations, held clips, layered clips, bone offsets and material overrides are library API on `RenderActor` and are applied by
  the library, not the bench.
- The public surface is a short, deliberate list, and the bench and the render regression use nothing else.
- The bench sets settings through one generic `--set Path=value` option instead of one hand-written option each.

Not in scope: new game features, BotW's resolve, and the correctness debt in [Correctness debt](#correctness-debt-not-structural),
which changes pictures, not the API, and can go on in parallel.

## Phase 0: baseline

1. Record the render regression on the current main (`record --totk-romfs … --botw-romfs …`). Every later phase must pass `check`
   against it unless the phase says a picture is meant to change.
2. Add regression scenes the later phases touch and the current set lacks:
   - a held variation: `Enemy_Giant_Senior` (eye texture pattern and emission constant);
   - a cutscene actor: `Dm_Npc_Zelda_AncientHyrule` with `--shot`;
   - a face layer and bone offsets: Sonia with `--face …@Lip+Chin` and one `--bones` entry;
   - a palette override with a nested key (`Cloud1.ColorHilight`).
3. Write down the bench command lines the recent work used (the showcase grid, the cutscene matches). They are the acceptance tests
   for the bench in phase 5.

## Phase 1: one renderer for both games

### Design

A game is chosen when the renderer is made. Everything game-specific that `KingRenderer` does today moves behind an internal per-game
runtime, and what a host may use of a game's own features is a typed, nullable property.

```csharp
public enum KingGame { Botw, Totk }

public sealed class KingRenderer : IDisposable
{
    public KingRenderer(GpuApi gl, KingGame game, CacheLayout cache, IRomAccess rom, int width = 1280, int height = 720);

    public KingGame Game { get; }
    public RenderSettings Settings { get; }        // phase 3; until then the existing objects, moved under it
    public KingScene Scene { get; }                // actors, instance batches, effects
    public SceneView View { get; }
    public RendererDiagnostics Diagnostics { get; } // draw counts, GPU timer, warnings

    public TotkFeatures? Totk { get; }             // null for BotW
    public BotwFeatures? Botw { get; }             // null for TotK; empty for now

    public bool Advance(float deltaSeconds);
    public uint? Render(Camera camera, int width, int height, float deltaSeconds);
    public (Vector3 Center, float Radius) FrameFor(Camera camera);
    public void ReleaseTargets();
}

public sealed class TotkFeatures
{
    public EnvPaletteLibrary Palettes { get; }
    public DemoShotLibrary Shots { get; }
    public TerrainShading Terrain { get; }
    public CaveShading Cave { get; }
    public DepthsShading Depths { get; }
    public ITerrainHost? TerrainHost { get; set; }
    public IGloomSource? Gloom { get; set; }
    public BakeLibrary Bakes { get; }              // baked lighting is TotK's
    public IReadOnlyList<string> AttachBake(InstanceBatch batch, IReadOnlyList<ulong> hashes);
    // ApplyBake and FindBakes as today
}
```

Internally (layer 3, in `Graph`, so both games can implement it without seeing each other):

```csharp
internal interface IGameRuntime : IDisposable
{
    IGameProfile Profile { get; }
    bool EnableDecompilerCorrections { get; }  // BotW loads with false today
    void PrepareEnvironment(DeferredPipeline pipeline, RenderSettings settings);
    IFrameEnvironment ResolveEnvironment(RenderSettings settings);
    void BeforeFrame(Camera camera, RenderSettings settings, SceneEffects effects); // TotK's field haze surround
}
```

- `TotkRuntime` (Games.Totk) owns `RenderEnvironment`. It takes what `KingRenderer` does today in its constructor (the atmosphere bake),
  in `BuildRequest` (`Environment.Resolve`, the field haze) and in the three `TotkFrameGraph` casts.
- `BotwRuntime` (Games.Botw) owns `BotwEnvironment`, which `BotwModelView` holds today.
- The one place that maps `KingGame` to a runtime is a small factory in `KingRenderingSharp` (layer 5, the only layer that sees both
  games).
- `KingScene` takes the actor and instance list code out of `KingRenderer` (`AddActor`, `RemoveActor`, `ClearActors`, `AddInstances`,
  `RemoveInstances`, `ClearInstances`, `SceneChanged`, `DisposeModelIfUnused`, `LoadModel`, `LoadModelOnWorker`). That also brings
  `KingRenderer` under the 256-line guideline.
- `ModelFactory` takes the runtime's `EnableDecompilerCorrections` and the material-fix switch from settings, not a `TotkSettings`.

### Steps

1. Add `IGameRuntime` and `TotkRuntime`, moving the TotK code out of `KingRenderer` without changing behaviour. The regression must
   pass unchanged.
2. Split `KingScene` out of `KingRenderer`.
3. Add `KingGame` to the constructor and the factory. Add `BotwRuntime`.
4. Add `TotkFeatures` and remove `KingRenderer.TerrainShading`, `CaveShading`, `DepthsShading`, `Terrain`, `Gloom`, `Environment` and
   the bake members.
5. Port the bench: `--game botw` goes through `KingRenderer` too. `BotwBench.cs` keeps only what is BotW-specific, if anything.

### Done when

- No `TotkProfile`, `TotkFrameGraph`, `TotkSettings` or `RenderEnvironment` is named in `src/KingRenderingSharp` outside the runtime
  factory and `TotkFeatures`.
- Both games render through `KingRenderer`. The regression's two BotW scenes pass unchanged.

## Phase 2: `ModelView` over `KingRenderer`

`TotkModelView` already wraps a `KingRenderer`. `BotwModelView` duplicates it. After phase 1, both are one class:

- `ModelView.Open(gl, KingGame game, romfs, cache, model)` makes a `KingRenderer` for the game, adds the model's parts as actors, and
  keeps its own job: the settled-frame logic, `Supersample`, `Hide`, `Pose`, `PreviewCamera`, `Draw` and `ReadRgba8`.
- The BotW specifics (`Background = Transparent`, `ShowGrid = false`, three settling frames, `SkyDepth` from the view's depth) become
  settings or a `ModelViewOptions` record, not a subclass.
- Delete `BotwModelView` and `TotkModelView`. `ModelView` stops being abstract. The `string game` parameter becomes `KingGame`.

**Done when:** `Hosting/Models` holds `ModelView`, `ModelPart` and the options record, and no second pipeline is built anywhere in
`src/KingRenderingSharp`.

## Phase 3: one settings model

### Design

`RenderSettings` is the whole of what a host can change. Prism's settings panel and its API are this object. It is grouped by what a
user thinks about, not by which class reads it:

```csharp
public sealed class RenderSettings
{
    public LightSettings Light { get; }         // sun elevation and azimuth, background mode and colour, ambient/mid/highlight/emission scales
    public CameraSettings Camera { get; }       // exposure, edge fov (EdgeFovDegrees), anti-aliasing, supersampling
    public ShadowSettings Shadows { get; }      // resolution, filter texels, slope offset, bias, AO radius, character maps (on, count, resolution),
                                                // exact redraw, focus/cascades/slice ends
    public PostSettings Post { get; }           // bloom intensity, saturation, lens flare (on, threshold, spacing, halo, intensity, sky only)
    public DebugSettings Debug { get; }         // view mode, grid, highlight, known material fixes, synthetic light pre-pass
    public PerformanceSettings Performance { get; } // texture max size, compact vertices, merged draws, cloud resolution scale
    public TotkEnvironmentSettings? Totk { get; }   // palette, shot, palette overrides, atmosphere, fog/haze/volume mask, sky, clouds, sun and moon
                                                    // sprites, ground bounce, entrance ambient, field haze, gloom
    public BotwEnvironmentSettings? Botw { get; }
}
```

The rules each setting follows:

- **Defaults are the game's look.** A setting that only exists for the user (saturation, bloom scale, palette tint, horizon haze, cloud
  brightness, exposure other than 1) defaults to the value that leaves the game's picture alone.
- **Every setting is tagged with its origin.** An attribute on each property, which a UI and the docs read:

  ```csharp
  [Setting("Saturation", Group = "Post", Min = 0, Max = 2, Origin = SettingOrigin.User,
           Description = "Multiplies the palette's colour correction; 1 is the game's.")]
  public float Saturation { get; set; } = 1f;
  ```

  `SettingOrigin` is `Game` (a value the game has, exposed so it can be changed), `User` (a look control the game does not have),
  `Debug` or `Performance`. A setting with no game source is never `Game`. This makes the rule "values come from the game, the user's
  controls are on top" checkable.
- **Changes are tracked.** Each group keeps a version number that its setters bump, so the renderer knows what to redo. A palette,
  shot or sky change re-bakes the sky. A shadow resolution change reallocates the cascades. This replaces today's habit of re-reading
  everything every frame and the one-shot `PrepareEnvironment` in the constructor.
- **Serialisable.** `System.Text.Json` round-trips the whole object, so a Prism preset is a file. `Clone()` and `CopyFrom()` exist for
  A/B comparisons.
- **Palette overrides are typed at the edge.** The dictionary stays inside (it has to accept any field the game has), but the public
  face is `SetFloat("BloomIntensity", 0.5f)`, `SetColor("Cloud1.ColorHilight", new Vector4(…))`, `Remove(key)`, `Clear()` and
  enumeration. Unknown keys are reported, not silently kept (`EnvPalette` knows the fields a palette has). Nested keys keep working.
- **Fix the known override gap:** the sky table is baked once per palette name, so an override of the sky's own fields does not reach it
  (the TODO on `TotkSettings.PaletteOverrides`). The bake key must include the overridden sky fields.

### Steps

1. Add `RenderSettings` and the groups as plain classes in the layers that read them:
   - neutral groups in `Content.Rendering`, where `LightingContext` is;
   - `TotkEnvironmentSettings` in `Games.Totk`;
   - `RenderSettings` itself in `KingRenderingSharp`, which aggregates them.
2. Move the members one group at a time. In each step delete the old member (no forwarding properties left behind), fix the readers,
   and run the regression:
   - shadows first (they are spread over three classes);
   - then light and camera (`LightingContext` goes away);
   - then post, debug, performance;
   - then the TotK environment (`TotkSettings` goes away).
3. Add the attribute, `SettingOrigin` and a test that fails when a public settings property has no attribute or a `Game` setting has no
   game source in its description.
4. Add versioning and make the renderer react to it (sky re-bake, shadow reallocation).
5. Add serialisation and a round-trip test.
6. Add the bench's `--set Group.Property=value` (reflection over `RenderSettings` through the attribute) and
   `--settings <file.json>`. Delete the hand-written options it replaces (most of `TotkBenchOptions` and the lighting, shadow and view
   options in `Program.cs`). Keep only the options that are not settings: actor, clip, camera, size, frames, output.

### Done when

- `LightingContext` and `TotkSettings` are gone.
- `KingRenderer` has no settable property other than through `Settings`.
- Every setting has an origin.
- The showcase and cutscene command lines from phase 0 run with `--set` and give the same pictures.

## Phase 4: actor behaviour in the library

### Design

```csharp
public sealed record PreparedActor(string ActorName, string ModelName, IReadOnlyList<HeldClip> Variations);
public sealed record HeldClip(string Name, float Frame);

// IModelPreparer.PrepareAsync returns PreparedActor in place of a model name string.
RenderActor KingScene.AddActor(PreparedActor actor);   // applies the actor's own variations

public class RenderActor
{
    // Clip by name, case-insensitive, with an error that lists what the model has.
    public void PlayClip(string name, float startSeconds = 0);

    // A skeletal clip over the body clip, held at a frame, optionally only for bones whose names start with one of the prefixes.
    public AnimSlot<SkeletalAnimManifest> LayerClip(string name, float frame, IReadOnlyList<string>? bonePrefixes = null);

    // A material or texture-pattern clip held at a frame (what --hold does).
    public void HoldClip(string name, float frame);

    // A held material clip's constant replaced (what --matanim-set does).
    public void SetMaterialConstant(string material, int byteOffset, float value);

    // Turns (degrees, about the model's axes) and moves (metres) applied to named bones after the clips, carried down to their children.
    public IDictionary<string, BoneOffset> BoneOffsets { get; }
}
```

- `ActorVariations` moves from the bench into `KingRenderingSharp/Scene`. The preparer resolves the actor's ModelInfo and
  EventColorVariationParam when it resolves the model (it already opens the actor pack). It returns the clips in `PreparedActor` so the
  GL thread does not touch the romfs.
- Follow `$parent` while resolving, which is the open TODO in `ActorVariations`.
- `BonePosing`'s maths moves into the posing step of `RenderActor`, so the offsets apply every frame, not only to a single evaluated
  pose. `ModifyPose` stays for hosts with their own physics.
- The bench keeps parsing its options but only calls these methods.

### Done when

- `ActorVariations.cs` and `BonePosing.cs` are gone from the bench.
- A host that adds `Enemy_Giant_Senior` gets the senior's eye without doing anything.
- The phase 0 variation, face and bones regression scenes pass.

## Phase 5: the public surface

1. Make internal everything a host should not hold, starting with:
   - `DeferredPipeline`, `RenderTargets`, `ShadowCache`, `ShadowCascadeLayout`;
   - `FrameRequest`, `FrameResult`, `ActorRenderInput`, `InstanceShadowRuns`, `ExposureMeter`, `GLDebug`;
   - the cloud post-fx types and `TotkEnvironment`;
   - whatever of `Content.Animation` is only the loader's.

   What diagnostics need (draw counts, the GPU timer, gloom composed, effect messages) goes through `RendererDiagnostics`.
2. Shadow cascades: `ShadowFocus` and the slice and reach helpers the bench uses (`ShadowCascadeLayout.ReachFor`, `ReachShare`) become a
   `ShadowSettings` choice ("fit to the view", "these regions") instead of public pipeline types.
3. Re-record `public_types.txt` and review it as a list. Each type left public should be one a Prism developer would reasonably type.
   Target: under 50.
4. Make the bench and the render regression compile against the public surface only. Move the bench's GL-only checks
   (`ShaderCheck`, `MergedCheck`, the `--check-*` modes) to a test project that may see internals, so the bench is purely a consumer.
5. Rewrite the README's "Using it from a tool" section against the new API.

**Done when:** `public_types.txt` is reviewed and short, and the bench uses no `InternalsVisibleTo`.

## Phase 6: the packer (when BotW preparation needs it)

`KingRenderingSharp.Packing` exports TotK's system assets and models and references `Games.Totk` for it. When BotW work needs its own
prepare step:

- give the packer an internal `IGamePacker` (`EnsureSystem`, `Prepare`, `PrepareBatch`), with the TotK one moved behind it as is;
- add `--game` to the command line, with `totk` as the default;
- keep `PackRun` and the cache layout shared.

This phase can wait until BotW work begins. It does not change the host API, because `IModelPreparer` already sits in front of it.

## Order and when to start Prism

```
Phase 0 ─► Phase 1 ─► Phase 2
              │
              ├────► Phase 3 ─┐
              └────► Phase 4 ─┴─► Phase 5 ─► (Prism)
Phase 6 whenever BotW preparation starts
```

- Phases 3 and 4 do not touch the same files and can be worked in either order after phase 1.
- Start Prism after phase 5. Building Prism's settings UI generated from the attribute is a good test of phase 3.
- Further BotW work (its resolve, environment, palettes) should start after phase 2, so it lands on the one renderer and not on a side
  path.

## Correctness debt (not structural)

These change pictures, not the API, so they can be done any time and need not block Prism. Each should be traced in the game, as the
strokes and the eye were.

1. **sRGB is guessed from names.** `CompressedTextureFormat.IsSrgb` treats a texture as sRGB if its format says so, its sampler is
   `_a0`–`_a2`/`_fx0`/`_fx1`, or its name contains `_Alb` or `_Emc`. TotK's TexToGo format codes do not record colour space, so the game
   must decide it somewhere else: the sampler's role in the material, or a table in the texture loader. Find that in the executable and
   use it. The Hinox eye (`_Emc` read as linear and blown out by the ×8–10 emission scale) was this bug. Other suffixes (`_Emm`, `_Trm`,
   colour masks) may have the same problem.
2. **Fitted ambient for colour backgrounds. Done (phase 0b, [final-structure.md](final-structure.md)).** With `--background color`, character ambient came from
   `AmbientLighting.ResolveHemisphereColors` (`AmbientSkyScale = 1.8`, `AmbientGroundScale = 1.2`, and a ground bounce fitted to a
   screenshot), not from `scene_shading_analyzer`. Run the analyzer on the palette's sky cube even when the background is a colour, and
   delete the fitted constants. Morning1: fitted sky `(1.03, 1.15, 1.80)` and ground `(0.62, 0.52, 0.39)`, against the analyzer's sky
   `(0.66, 0.91, 1.91)` and ground `(1.61, 1.27, 0.87)`.
3. **`CharacterFinishPass`.** Its terminator is redundant since `LocalLightMaskPass` ports `preshading_filter` step 0 (an A/B with it off
   gives PSNR 55 dB). Check the hair and skin resolves without it, then remove it.
4. **`KnownMaterialFixes`.** One patch, the eye visibility mask of `Cmn_Enemy_DungeonBoss_Eye_Alb`. Find what the game does for it and
   replace the patch, or document why it stays.
5. **The analyzer's cube lookup. Checked, no change.** Decompiled from `scene_shading_analyzer` step 0: the game normalises `(back.x, 1, back.z)`, divides by its largest component (`z` gets the same `-1/max` as the others, which only projects the direction onto the cube and changes no lookup) and reads `(x, ±y, -z)` at mip 3. The port reads the same direction.
6. **Hair shade in the cutscene match.** The resolve's fresnel terms keep a rim and strand detail in shade where the movie is flat (see
   [cutscene-match.md](cutscene-match.md), issue 10). Not yet explained.
7. **The 25 `TODO`s in `src`.** Each should either become an item here or go.

## Risks

- **Pictures drift during a "no change" phase.** Run the regression after every step, not every phase, and keep the step that moves
  code apart from any step that changes behaviour.
- **Settings versioning hides a stale bake.** A setting whose reader was not wired to its group's version makes a change that only
  shows after a restart. The serialisation test should also render twice, changing each group in between, and compare.
- **The public surface shrinks past what a host needs.** Write Prism's first panel (the actor list, the palette, the sun) against the
  phase 5 surface before calling it done, even as a throwaway.
