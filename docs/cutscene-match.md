# Matching the prerendered cutscenes: open issues

The references are `Event/Movie/Dm_ZE_0004_PreRender.webm` at 57 s (Sonia, close) and `Event/Movie/Dm_ZE_0010_PreRender.webm` at
57.5 s (Zelda indoors), 116 s and 140 s (Zelda under open sky), all 1920x1080 and decoded as BT.709. The aim is to find what the renderer
is missing. Values come from the game's files or code; do not add an effect fitted to the video by eye.

## Comparison setup

```
dotnet run -c Release --project tests/KingRenderingSharp.TestBench -- --game totk --romfs <romfs> --actor Dm_Npc_Zelda_AncientHyrule \
  --cascades 1 --size 1920 --height 1080 --fov 17.14 --grid 0 --hide Eye_Iris,Eye_Pupil,Eye_Rim,Eye_Highlight --background sky \
  --palette Dm_ZE_0010 --shot Dm_ZE_0010_C19 --clip Default_Wait --eye 0.05,1.62,1.91 --look 0.05,1.608,0 --azimuth -0.75 \
  --face Face_Default_Surprise_Talk_Wait=0,Face_Default_Normal_Wait=0@Lip+Chin+Cheek+Teeth \
  --palette-set "BgDifColor=1,0.9075,0.738,0.6" --bloom 0.75 --saturation 1.1 --out shot.png
```

This renders the movie's own 1920x1080 frame. Render it at that height, not as a square cropped to it: the game sizes its toon edge by the view's height
(`DynamicResolutionRatio` is the height over 900), so a 1920 square draws the hair's rim and edge shading 1.78 times as wide as the movie's. For Sonia use `--actor Dm_Npc_Sonia`, `--azimuth -2.15 --sun 0.5` and the bone and
camera values in the git history of this file. `--hide` takes a comma list; `--view Normal` shows the surface normals; a repeated
option crashes the bench.

The shot palette sets the sun's elevation (`--sun` would override it). Its azimuth is relative to where the actor stands in the game's
scene, which is not known, so `--azimuth` is chosen for the comparison only. No animation or camera file for either cutscene ships.

The expression is chosen the same way: the surprised clip's eyes, opened as wide as the movie's, with the neutral clip's mouth, which
`@` keeps to the bones whose names start with the prefixes given. The last three options are the user's own, not the game's, and are tuned to the movie:
- `--palette-set` (`TotkSettings.PaletteOverrides`) gives the sun colour an alpha of 0.6, which turns on the two wide bloom levels.
  `Dm_ZE_0004` sets it to 0, which turns them off in the game's code (see `game-research.md`). The movie's soft glow, lighter pupils
  and warmer cast match them, so the prerender most likely ran with another palette state, which does not ship.
- `--bloom` and `--saturation` keep the skin's yellow under that glow. The cutscene palettes author no colour correction.

## Settled

- **Shot palette.** `--shot Dm_ZE_0010_C19` gives the character light and ambient scales and the sun's elevation; without it lit hair is far
  too bright.
- **Cutscene textures.** Event actors hold their `EventColorVariationParam` clips (`Dm_HighResolutionTex` at frame 1), which swap in the
  high-resolution textures. That is what gives the earrings their leaf facets. Integer curves of a texture-pattern clip keep their offset.
- **Sky.** The heights and Mie coefficient come from the static palette, the brightness from `SkySunColor` alone, and the table is baked
  under the frame's sun. Seen from below with clouds, as at 140 s, the sky is (83, 215, 219) against the movie's (122, 201, 209).
- **Bloom.** Level and compose colours come from the static palette and the sun's colour (see `game-research.md`). `Dm_ZE_0004`'s sun alpha
  is 0, so the wide levels drop out and the halo on the shoulders is as narrow as the movie's.
- **Sun direction for Sonia.** Upper left, azimuth about `-2.15`, elevation about `0.5`, one light.
- **Shadow lookup, bloom width, volume mask channels.** The game's (see `game-research.md`).

## Issues

### 1. Cast shadows from the scene
At 57.5 s the movie has large shadow shapes on Zelda's hair and on the left of her face. No sun direction reproduces them on the actor
alone; they look cast by the room she stands in. That room does not ship: there are no `Dm_ZE_0010` models, and no model of the old
castle's interior.

### 2. Colour of shade
Shaded skin and the gems take a green tint in the movie, from the green room. Our ambient cube holds only the open sky and a flat ground.
Drawing the scenery into the cube, as the game's `CubeMap(Opa)` pass does, would cover it, but the room's models do not ship (issue 1).

### 3. Clouds
Our clouds are crisper and whiter than the movie's, which are softer and hazier. `Dm_ZE_0004` sets `Cloud0NoUse`, and our first layer then
takes `Cloud1`'s colours. The game resolves each layer's colours inside `TransitionPalette::getColorParam`, which is not traced, so what it
does for `NoUse` is unknown. The open-sky frames may also use another palette, since no cut information ships for a prerendered cutscene.

### 4. Haze density
`applyEnvironment` gives the sky's ad hoc fog a fog object's start and end (its `adhoc_fog_near` and `adhoc_fog_far`), not a density, and
the draw turns them into the density the shader reads. The formula is in agl's sky draw, which is not named in the executable, so the noon
capture's 0.0895 stays as a floor. Noon and sunset author the same start and end (0 and 300), so the sunset scenes most likely get the same
density as noon, and their greyer haze is then right.

### 5. Hair self-shadow and hatching
The movie's hair shadow edges are jagged and follow the grain. Hatch strokes looked close once the shot scale was right; check again with
the scene's shadows in place.

### 6. Volume tint
`Dm_ZE_0004` turns on `VolumeMaskColor` (intensity 6), which the resolve weighs by the mask's blue. The mask is drawn by the scene's fog
volumes, so with the room missing it is empty and the tint cannot show.

### 7. Shadow cascades
The game's splits, map sizes and fades are traced but not applied (see `game-research.md`). The `cascades` regression scene now runs the
game's pre-shading, so a change to them shows up there.

### 8. The circlet's shadow
The movie has a soft dark band under the circlet's ornaments. The circlet (`Aprom_Ace`) is in the character map and casts: its side bands
shadow the temples under a high sun. But its front lies almost flat on the forehead, and no sun direction, resolution or depth bias gives
the band. It may be the game's screen-space contact shadow, or the room's lights.

### 9. Hair shape
`Hair_A_Cloth` and `Hair_Front_Cloth` are Havok cloth (`Npc_Zelda_AncientHyrule.bphcl`), which the game simulates every frame. The host
(Prism) simulates hair, not KRS, so on the bench it hangs as the model leaves it, and its strands fall differently from the movie's. A higher sun also has
the hair shadow the face, as in the movie, but none matches its shapes.

### 10. Hair brightness, rim and shade
Our hair is brighter, and its blue clips to 0 where the movie's keeps some (240, 170, 0 against 202, 152, 20).

The pale lines along the hair's edges, and its small dark edge patches, are one screen-space term of `deferred_chara_hair`: it reads the
depth a few pixels along the surface's screen normal and along the light, and lights or darkens the edge by what it finds. The hair's
G-buffer program hard-codes the width (bits 2 to 4 of the normal buffer's flag byte, `232`, code 2), and the resolve scales it by
`DynamicResolutionRatio` over the view depth and `tan(fovy / 2)`. Rendered at the movie's 1080 lines, the inner rims thin out much as the
movie's do.

`preshading_chara` has the same edge term, written to PreShadow's blue channel as `1 - s^2`, and the hair resolve cuts it at 0.75. It steps
by the pixel size of its own camera block. The pass draws at half size, and its vertex program finds a texel's parity as `pixel * 0.5 + 0.5`,
which only works with its own half-size pixel there. We gave it the frame's pixel, so the step was half as long and the term drew a dark line
at every strand overlap inside the hair's shade. With the half-size pixel those lines go, and the shade is flat as in the movie.

In the shade the movie's hair is one flat colour, where ours keeps a soft rim and the strands' detail. Those come from the resolve's
fresnel terms (`1 + N.V`), which brighten the albedo as a strand turns from the camera; with the fresnel forced to 0 our shade is as flat as
the movie's. No input we set explains it: `SceneMat[36].y`, the one the terms read that we did not source, is 0 in the game as well (see
`uniform_blocks.md`), the volume mask only tints, and the actor has no material clip for its hair. Not yet explained.

The larger dark areas on the movie's hair are shadow-map shadows from the strands above, and their size follows the strands'
shape (issue 9).
