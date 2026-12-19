# Render regression

Renders a fixed set of scenes through the real pipeline and compares them with images recorded earlier, so a change to a pass, shader or uniform block that alters the picture gets caught. The scenes are in `scenes.json`: TotK sky, lighting and shadow scenes, a grid of instanced actors, and two BotW actors.

It needs your own ROM dumps and a GPU, so it is run by hand. Baselines depend on the machine and driver, so they are kept in `golden/`, which git ignores.

```bash
dotnet build
dotnet run --project tests/KingRenderingSharp.RenderRegression -- record --totk-romfs <dir> --botw-romfs <dir>   # once, on a good build
dotnet run --project tests/KingRenderingSharp.RenderRegression -- check  --totk-romfs <dir> --botw-romfs <dir>   # after a change
```

`KRS_TOTK_ROMFS`, `KRS_BOTW_ROMFS`, `KRS_TOTK_CACHE` and `KRS_BOTW_CACHE` can stand in for the options, and a game with no romfs is skipped. `--scenes a,b` runs only some scenes.

Each scene renders in its own process with the clouds held still, so the same build gives the same image every time. A scene passes when its mean per-channel difference is at most 0.05 out of 255 and at most 0.01% of its pixels differ visibly (`--mean`, `--over16`). A failing scene writes `out/<scene>.diff.png`, the difference at eight times its size. If a change is meant to alter a scene, run `record` for it again.
