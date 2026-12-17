# Matching the prerendered cutscenes: open issues

The reference is `Event/Movie/Dm_ZE_0004_PreRender.webm` at 57 s (1920x1080, decoded as BT.709), a close shot of Sonia. The aim is to
find what the renderer is missing. Values come from the game's files or code; do not add an effect fitted to the video by eye.

## Comparison setup

```
dotnet run -c Release --project tests/KingRenderingSharp.TestBench -- --game totk --romfs <romfs> --actor Dm_Npc_Sonia \
  --cascades 1 --size 1920 --fov 30 --grid 0 --noclouds 1 --background sky --azimuth -1.1 --sun 0.6 --clip Default_Wait \
  --eye 0.35,1.74,2.212 --look 0,1.72,0 --palette Dm_ZE_0010 --out shot.png
```

Crop `1920:1080:0:420` to line up with the movie; our image then sits about 12 px right and 4 px down of it. `--view Normal`
shows the surface normals. A repeated option crashes the bench.

The pose and camera cannot match exactly: no animation or camera file for `Dm_ZE_0004` was found (`Dm_ZE_0001` and `0012` to `0014`
have camera files). Her head is tilted and her hair lies further over her shoulder than in the idle pose. A capture of a real-time
cutscene that ships its animation would be a better test of shadow shapes.

## Issues

### 1. Sun direction
- The stone and necklace pieces cast down and to the **left** of the frame. `--azimuth -1.3` to `-0.9` gives that; `-1.8` to `-1.95`
  put the sun on the wrong side.
- The movie's offsets are longer than ours, so azimuth and elevation (`-1.1`, `0.6`) are not settled. Above about `0.75` elevation the
  face breaks up, at least with the sun on the other side.
- The shading of the face, neck and gems has to be rechecked at the new angle.

### 2. Gem shading, and a possible second light direction
- In the movie the earrings and pendant drops have a crisp two-tone: lit upper left, green lower **right**. Ours are flat.
- Their cast shadows fall lower **left**, which one directional light does not explain. Check whether the game shades characters
  with a different direction from the one it casts shadows with.
- The movie's earring is sunlit while the hair behind it is shaded; ours goes wholly into shadow or wholly lit.

### 3. Hair shading and self-shadow
- The movie's shadow edges are jagged and follow the grain of the hair. Ours are smooth and fewer.
- Our G-buffer normals on the hair show only its large curves, although `Npc_Sonia_Hair_Nrm` ships. Check that the hair material
  samples it, what the texture holds, and whether the normal reaches the toon and shadow terms.
- The movie shades much of the back hair on both sides. Ours does not.

### 4. Hair shadowing the body
- The movie has a large shadow on her chest and neck beside the lock on the left of the frame. Ours has none.
- Recheck after issue 1. If it is still missing, check that the hair shapes are drawn into the shadow map.

### 5. Hair brightness
Median colour, movie against ours (`-1.1`, `Dm_ZE_0010`):

| Region | Movie | Ours |
|---|---|---|
| Lock, left of frame | 250 227 157 | 255 239 185 |
| Crown | 246 220 147 | 255 234 170 |

Ours is brighter and paler. The regions beside and behind it differ far more, mostly from issue 3.

### 6. Edge lines
- Our bright rim lines look heavier than the movie's and carry a warm halo. Bloom adds a fringe there; compare with `--bloom 0`.
- Dark lines look stronger, partly because the movie lifts its darks (issue 7).
- A 1080-line render has much the same lines, so the bench's size is not the cause.

### 7. Soft glow over the frame
- The movie lifts darks with warm light, by different amounts in different places (neck cord 104 93 65 against our 86 73 63).
- `BloomPass`'s level colours match `master_field.baglblm`, and its blur matches `bloom_gaussian`, but the result is far narrower.
  Not yet traced: the level sizes and weighting in `agl::pfx::Bloom::draw_` (`0x7100c5efa0`, level pass `0x7100c64d9c`).
- `d_frequentuse.baglblm` has all four levels white. It widens ours a little; nothing shows that cutscenes use it.

### 8. Volume mask channels
- The fog sprites (`VolumeMaskPass`) draw their RGB into the mask's RGB. The game's `merge_mask` shader takes the effect target's
  RGB as the mask's **GBA**, red being the raymarch's. Check which target the game draws the sprites into and fix the channels.
- `Dm_ZE_0004` turns on `VolumeMaskColor` (intensity 6), which the resolve weighs by blue. Blue is zero over Sonia today.

### 9. The shot's palette
`Dm_ZE_0004` sets `BgDifIntensity` 14 and renders much too bright (cheek 224 177 141, movie 189 153 110). Its parent,
`Prequel_MainField_Bluesky_2_Morning2` at 7.5, renders 187 146 106. Why the game's file says 14 is unknown.
