# Matching the prerendered cutscenes: open issues

The references are `Event/Movie/Dm_ZE_0004_PreRender.webm` at 57 s (Sonia, close) and `Event/Movie/Dm_ZE_0010_PreRender.webm` at
57.5 s (Zelda indoors), 116 s and 140 s (Zelda under open sky), all 1920x1080 and decoded as BT.709. The aim is to find what the renderer
is missing. Values come from the game's files or code; do not add an effect fitted to the video by eye.

## Comparison setup

```
dotnet run -c Release --project tests/KingRenderingSharp.TestBench -- --game totk --romfs <romfs> --actor Dm_Npc_Zelda_AncientHyrule \
  --cascades 1 --size 1920 --fov 30 --grid 0 --hide Eye_Iris,Eye_Pupil,Eye_Rim,Eye_Highlight --background sky \
  --palette Dm_ZE_0010 --shot Dm_ZE_0010_C19 --clip Default_Wait --eye 0.05,1.62,1.91 --look 0.05,1.608,0 --azimuth -0.75 --out shot.png
```

Crop `1920:1080:0:420` to line up with the movie. For Sonia use `--actor Dm_Npc_Sonia`, `--azimuth -2.15 --sun 0.5` and the bone and
camera values in the git history of this file. `--hide` takes a comma list; `--view Normal` shows the surface normals; a repeated
option crashes the bench.

The shot palette sets the sun's elevation (`--sun` would override it). Its azimuth is relative to where the actor stands in the game's
scene, which is not known, so `--azimuth` is chosen for the comparison only. No animation or camera file for either cutscene ships.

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
