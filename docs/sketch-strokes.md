# Sketch strokes (hatching) on characters

Status: **fixed**. There were too many strokes on characters that use the toon/hair specular hatching: Boss Bokoblin (Senior), Master Kohga, Lynel. The cause was a missing game pass: `preshading_filter` step 0 zeroes PreShadow.z on characters wherever no local light falls (see [Root cause](#root-cause)). This page keeps every path tried along the way.

To exercise the game pre-shading in the bench, pass `--cascades 1`. Without it `GamePreShading.Run` returns early, `preshading_chara` never runs, and the strokes don't depend on PreShadow at all.

## Root cause

`game::gfx::PreshadingFilter` draws its step 0 (`FUN_710095fbc0`, called from `ModelSceneExtension::drawOpa_` case 0xc through `+0xa98`) after the character pre-shading and before the resolve. It is not a standalone mask: it is a multiply into PreShadow.z.

- **Pixel program.** It writes `z = lum(cPreLight layer 0) > cSceneShadingInfo_mLightPrepassParam ? 1 : 0` and x, y, w = 0, with luminance weights 0.2989, 0.5866, 0.1144.
  - The sharcb symbols put `cSceneShadingInfo_mLightPrepassParam` at SceneMaterial offset 720 (entry 36 of the unnamed shading array).
  - The sampler is `cPreLight@0`. Step 1 samples `cPreShadow`, which confirms the target.
- **Graphics context** (`sead::GraphicsContext` in the draw function):
  - colour write mask 4: blue only;
  - blend enabled on RT0 with factors 0x01010909: source × DST_COLOR + destination × ZERO, so a multiply;
  - depth test LEQUAL against a quad at `cGSysCtxTileBufferMaterialIdDepthOffset`, which admits material IDs from about 8 up (characters).

So in the game, a character with no local light on it has PreShadow.z = 0:

- the resolve's `gate` is 0;
- the facing strokes `gate·(1-t)^8` vanish;
- the sun's toon cut at N·L + 0.3·`temp_340` = 0.4 comes back.

Only the highlight term `(N·H)^12` makes strokes. That is the Compendium picture: short dashes on lit surfaces, none on the camera-facing belly, and hard shadow edges.

KRS lacked this step. `LocalLightMaskPass` ports it: over the character pass IDs, it takes the minimum of PreShadow.z and the 0/1 mask, which is the same product for a 0/1 source. KRS's `LightPrePassArray` layer 0 is black unless a local light lights it, so characters get z = 0 the way the game's do.

Checked at Compendium framing with cascades on (Boss Bokoblin Senior, Lynel, Master Kohga):

- the strokes left the shaded and camera-facing surfaces;
- the shadow under the Boss's shoulder became the game's hard, wavy-edged band, in the same place.

Side effect: `CharacterFinishPass`'s terminator no longer changes the picture (an A/B with it off gives PSNR 55 dB). It is now redundant and a candidate for removal once the hair and skin resolves are checked without it.

Test subject: `Enemy_Bokoblin_Boss_Senior`, material `Mt_Skin`, against the game's Compendium picture (`UI/Tex/PictureBook/Enemy_Bokoblin_Boss_Senior_Detail.bntx.zs`, the user's `3.webp`).

Bench framing that matches the Compendium shot:

```
--clip Wait --fov 30 --eye 0,2.4,10.2 --look 0,2.25,0 --sun 0.7 --azimuth 2.8 --size 1200 --height 1170
```

## How the strokes are made

Two programs make them.

**G-buffer** (`material_prog3250`; variant selection checked exact: `o_specular_hair=1`, `o_specmask_scaler=1`, `o_texcoord_toon_spec_srt=3`, `o_texcoord_toon_spec_mapping=0`):

- The vertex program computes `x' = UV0 · p_tex_srt3` (one row of the baked matrix plus its translation) and `y' = 0.7·x'`.
- The pixel program builds a stripe pattern `pattern = (clamp(1-(fract(x')-.5)²) · clamp(1-(fract(y')-.5)²))²`, in the range [0.32, 1].
- It writes the mask `(int(pattern · Spm · 255) & 252 | 2) / 255` to normal.w, and the width code `232 | sign bits` to normal.z.
- `Mt_Skin` authors `p_tex_srt3 = (mode 0, scale 320, 320, rotation -0.436, 0, 0)`.

**Resolve** (`deferred_chara_nonmetal`, material ID 8):

| Term | Formula |
|---|---|
| `m` | `(int(normal.w·255) & 252) / 252` |
| `dist` | `clamp(1.2 · 2^(code-2) / (depth · tan(fovy/2)))`, about 0.45 at the Compendium framing |
| `t` (`temp_300`) | `clamp(1 + N·V)`: 0 facing the camera, 1 at the silhouette |
| facing term (`temp_362`) | `clamp(gate · (1-t)^8)` |
| `gate` (`temp_353`) | `clamp((max(1 - e², (1-t)^0.2) · PreShadow.z - 0.75) · 16)` |
| highlight term (`temp_351`) | `clamp(N·normalize(w·toSun + 0.3·toCam))^12` |
| `g` | `clamp(facing + highlight) · t^0.4 · dist · m²` |
| `s` (`temp_436`) | `clamp(0.12·clamp((g-0.05)·20) + 0.05·clamp((g-0.01)·50))` |
| lift | `max` becomes `max + s · max^0.6 · (1 + 3·min/max)`, then lit by ambient + sun |

On the dark grey skin the lift is about `1 + 15·s`, so a stroke at full `s` is several times brighter than the skin around it.

## Paths tried

### Decoding and constants: all match the game

| What | How it was checked | Result |
|---|---|---|
| Shader variant | `var.cs` runs KRS's selector against the material's options | exact (prog3250, weight 4) |
| `1 - (f-.5)²` in the pattern | raw SASS `0x51A5098400271313`: FFMA R19, -R19, c1[0x8] | c1 table is `-1.00787, 1e-5, 1.0, 0, 0`, so the constant really is 1 |
| `y' = 0.7·x'` | vertex SASS | confirmed |
| Width code 232 | LOP3 `0x3CFE03800E870A0A`, imm 232, LUT 0xFE | code 2, so `2^0 = 1` |
| Resolve c1 table | thresholds 0.08, -0.01, -0.05, 0.12, 0.3 | aligned |
| `p_tex_srt3` bake | Ghidra `FUN_7100072860` (Maya mode) writes `sx·cos, -sy·sin, sx·sin, sy·cos, …` | identical to `TexSrtBake`; the shader reads block slot 6 (`p_tex_srt3`, offset 96) |
| Pattern UV | vertex program reads `aTexCoord0` | UV0, no other transform |
| Spm texture | `Enemy_Bokoblin_Boss_Junior_Body_Spm` (the only Boss Spm), BC4 | decodes cleanly; its layout matches the Senior albedo |
| Normal target | RGBA8, nearest | the 8-bit packing survives |
| `c4[17]` | Ghidra `ViewFrustumCulling::update` and `calcGpuViewFlush` | `(aspect·tan, tan, fovy radians)` |
| Depth | banded `temp_42` | in metres (8 to 9.5 m on the belly) |
| `c13[2].w`, `c13[31].x`, `c13[36].y` | `applyEnvironment`, docs | 1, 1, 0 |
| `c11[37].y` (the only material uniform prog3250's pixel program reads) | traced | only feeds material-ID bits in RT0, not the strokes |
| G-buffer albedo alpha bits (`&248`, `&2`, `&1`) | traced | 4/255, so all zero |

### Things that were wrong ideas

- **fovy in degrees** (`c4[17].z × 57.3`). Ghidra shows radians.
  - Applied everywhere, it gives hard toon cuts on everything.
  - Applied to `preshading_chara` alone (`fbdeg.png`), the strokes nearly vanish, but the body goes much darker.
  - Not game-sourced, so it was dropped.
- **Mat block scaler.** The `o_specmask_scaler` read (`c11[37].y`) goes to RT0 material bits, not the mask.
- **Ambient too bright.** Scaling the resolve's ambient input (`in_attr5`) by 0.3 changes how visible the shadow-side strokes are, not how many there are.
- **"StudioLight is the game's palette."** It is not. `StudioLight` is a KRS preset (`EnvPaletteLibrary.BuildStudioLightPreset`). The previous claim that the strokes "match under the game's StudioLight palette" was wrong. Under that preset the shadows go dark, so fewer strokes *show*, but the strokes themselves are unchanged.
- **"No `preshading_filter` step can lower PreShadow.z across a surface."** This was wrong.
  - Step 0 was first read as a standalone luminance mask. Its graphics context shows it multiplies into PreShadow.z (see [Root cause](#root-cause)).
  - The other steps are as first read: the [6,5,6]/17 Gaussian blur (steps 1 and 2, which KRS already reproduces), copies, and 2-tap averages.

### Measurements (Boss, Compendium framing, Morning1)

- `dist` is 0.3 to 0.6 over the whole body (`fbd.png`).
- `t` gives a believable view-angle falloff: a thin rim above 0.5, and the camera-facing centre below 0.05 (`fbn.png`).
- The highlight term is almost nowhere (`fbt.png`, `fbs.png`).
- The facing term is the main source: `temp_383 > 0.1` wherever `t < 0.2` (`fbo.png`), including surfaces in shadow.
- The mask `m` is high across almost all of the body, with the fine stripes from the scale-320 pattern (`mM.png`).
- Before step 0 was ported, the gate (from PreShadow.z) was about 1 everywhere except at outlines (`ps.png`).

## The sky light

The user asked for this check.

- **With a sky drawn**, character ambient comes from `SkyLightAnalysis`, a port of `scene_shading_analyzer` step 0. The step 0 shader was decompiled (`AglShader.sharcb`; steps 1 to 11 write nothing to the buffer).
  - The port matches it: ambient above/below = the cube colour 45° above/below the horizon behind the camera, resaturated by `0.75·s^-0.5`, times `CharAmbScale · 1.75 / (L + 0.1)`.
  - The game writes these at analyzer floats 36 and 40. The deferred vertex shader lerps SceneMat vec4 40 and 41 into `in_attr5`.
  - One difference: the game's lookup takes `z = -1/max` and the port mirrors the camera's z. Not yet chased.
- **With `--background color`** (every Compendium-style render and the character grid), the analyzer does not run. Ambient comes from `AmbientLighting.ResolveHemisphereColors`, which uses non-game constants:
  - `AmbientSkyScale = 1.8` and `AmbientGroundScale = 1.2`;
  - a ground bounce whose own comment says it was fitted to a screenshot.
- Morning1, sun `(4, 3.6, 3.4)`:
  - fitted path: sky `(1.03, 1.15, 1.80)`, ground `(0.62, 0.52, 0.39)`;
  - analyzer path: sky `(0.66, 0.91, 1.91)`, ground `(1.61, 1.27, 0.87)`.
  - Both are about 30 to 45% of the sun in blue. The fitted path is not game-sourced and should be replaced by the analyzer (or its result) for colour backgrounds. But neither path changes how many strokes there are, only how visible they are in shadow.

## What the game picture showed that ours didn't (before the fix)

- In the Compendium, strokes are short, sparse dashes on surfaces turned toward the light: the tops of the upper arms, the shoulders, the cheeks. The camera-facing belly and the shadowed sides have none.
- In ours, the camera-facing ring on every surface is filled with stripes, lit or not.
- In the game, the shadows have hard toon edges; ours are soft gradients.
- In this resolve, the same `gate` (PreShadow.z through `temp_340`) also drives the sun's toon cut (`temp_433`/`temp_444`: a hard step at N·L = 0.4 when the gate is low). So a low gate in the game would explain both the missing camera-facing strokes and the hard shadow edges.
- In our pipeline, PreShadow.z is about 1 on every surface. It comes from `preshading_chara` (`1 - (0.12 · fovy · slope)²`, an outline detector) plus the KRS-only `CharacterFinishPass`.

## Follow-ups

1. Remove or cut down `CharacterFinishPass`, whose terminator is now redundant. Check the hair and skin resolves without it first.
2. Replace the fitted ambient for colour backgrounds with the analyzer result.

Scratch tools used (C# file-based apps, in the session scratchpad):

- `var.cs`: variant check;
- `mb.cs`: material block offsets;
- `srt.cs`: material parameters by name;
- `ssa.cs`: AGL program decompiler (`scene_shading_analyzer`, `preshading_filter`);
- `c606.cs`: BC4 format codes.
