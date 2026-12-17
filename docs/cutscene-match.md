# Matching the prerendered cutscenes: open issues

The reference is `Event/Movie/Dm_ZE_0004_PreRender.webm` at 57 s (1920x1080, decoded as BT.709), a close shot of Sonia. The aim is to
find what the renderer is missing. Values come from the game's files or code; do not add an effect fitted to the video by eye.

## Comparison setup

```
dotnet run -c Release --project tests/KingRenderingSharp.TestBench -- --game totk --romfs <romfs> --actor Dm_Npc_Sonia \
  --cascades 1 --size 1920 --fov 30 --grid 0 --noclouds 1 --background sky --azimuth -2.15 --sun 0.5 --clip Default_Wait \
  --bones "Head=-4,-8.4,-0.5;Hair_4_Center_Front_L=0,0,18;Hair_4_Center_Front_R=0,0,9;Hair_2_A_L=0,0,-5;Hair_2_B_L=0,0,-5;Hair_2_A_R=0,0,4;Hair_2_B_R=0,0,4" \
  --eye -0.128,1.748,2.234 --look 0.0125,1.731,0 --palette Dm_ZE_0010 --out shot.png
```

Crop `1920:1080:0:420` to line up with the movie; landmarks on the face then land within about 10 px. `--view Normal` shows the surface
normals, and `--bone-points 1` prints where each bone lands in the image. A repeated option crashes the bench.

The pose, camera and sun are set by hand, for the comparison only: no animation or camera file for `Dm_ZE_0004` was found
(`Dm_ZE_0001` and `0012` to `0014` have camera files). The mouth is closed here and open in the movie. A capture of a real-time cutscene
that ships its animation would be a better test of shadow shapes.

## Settled

- **Sun direction.** It comes from the upper **left**, azimuth about `-2.15` and elevation about `0.5`. That one direction explains the gem
  shading, the cast shadows, the shadow on the chest and neck, and most of the shade on the back hair. There is no second light.
- **Shadow lookup.** The offsets and exponents of environment slots 50, 51 and 57 are the game's (see `game-research.md`).
- **Bloom width.** The mask and level sizes and the way the levels are summed are the game's. Ours was four times too narrow.
- **Volume mask channels.** The game's `merge_mask` moves the effect target's RGB to the mask's GBA. Both fog emitters draw
  equal red, green and blue and no pre-shading program reads alpha, so drawing them straight into the mask gives the same result.

## Issues

Average colour at the setup above:

| Region (crop `w:h:x:y`) | Movie | Ours | Ours, `--bloom 0` |
|---|---|---|---|
| Lock, left of frame (`20:40:755:560`) | 218 196 121 | 255 240 191 | 252 229 169 |
| Crown (`30:15:860:140`) | 215 198 133 | 254 238 188 | 248 229 171 |
| Back hair in shade, right (`30:30:1220:640`) | 150 145 85 | 223 196 131 | 202 186 127 |
| Shade under the parting (`30:15:860:185`) | 153 148 92 | 173 161 100 | 150 153 100 |
| Cheek (`40:30:990:500`) | 188 154 111 | 201 155 118 | 192 152 119 |
| Chest (`40:30:930:860`) | 187 150 106 | 199 153 116 | 194 150 117 |
| Neck in shade (`20:20:960:615`) | 108 96 67 | 116 100 84 | 110 98 84 |

### 1. Hair brightness
- Lit hair is brighter and paler than the movie's before bloom is added, and the shaded back hair more so. The two images may differ in
  which strand a crop lands on, but the direction is the same everywhere on the hair.
- Too bright a source also makes the bloom too strong, so fix this before judging the halo on the rim lines.

### 2. Colour of shade
Shaded skin has about the movie's red and green but too much blue (neck 84 against 67), with or without bloom. The ambient's colour, or a
backdrop that differs (forest in the movie, open sky here), would both do that. Try a green backdrop before changing the ambient.

### 3. Hair self-shadow
- The movie's shadow edges are jagged and follow the grain of the hair. Ours are smooth.
- Our G-buffer normals on the hair show only its large curves, although `Npc_Sonia_Hair_Nrm` ships. Check that the hair material
  samples it, what the texture holds, and whether the normal reaches the toon and shadow terms.

### 4. Gem facets
The movie's earrings have crisp two-tone facets, white and dark green. Ours are paler and flatter, and the right one sits partly in the
ear's shadow. `CharacterFinishPass` is not the cause: without it the facets are brighter still.

### 5. Hatching
The hatch strokes on the forehead, cheek and shoulders are much stronger than the movie's.

### 6. Edge lines
Our bright rim lines look heavier than the movie's. A 1080-line render has much the same lines, so the bench's size is not the cause.

### 7. Volume tint
`Dm_ZE_0004` turns on `VolumeMaskColor` (intensity 6), which the resolve weighs by the mask's blue. That is not tried at this setup.

### 8. The shot's palette
`Dm_ZE_0004` sets `BgDifIntensity` 14 and renders much too bright (cheek 224 177 141, movie 189 153 110). Its parent,
`Prequel_MainField_Bluesky_2_Morning2` at 7.5, renders 187 146 106. Both were measured with the sun on the wrong side. Why the game's file
says 14 is unknown.

### 9. Shadow cascades
The game's splits, map sizes and fades are traced but not applied (see `game-research.md`).
The regression scenes never turn on `--cascades`, so none of them runs the game's pre-shading. One that does would cover it.
