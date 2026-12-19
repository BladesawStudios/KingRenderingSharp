using System.Numerics;
using KingRenderingSharp;
using KingRenderingSharp.Core.Rom.Games;
using KingRenderingSharp.Core.Storage;
using KingRenderingSharp.GlChecks;
using KingRenderingSharp.Gpu;
using Silk.NET.Windowing;

// Checks that need a GL context and the renderer's internals rather than a picture: shader and program builds, bindless limits.
// Exit codes: 0 the check passed, 1 it failed, 2 bad command line.

var options = args.Chunk(2).Where(p => p.Length == 2 && p[0].StartsWith("--")).ToDictionary(p => p[0][2..], p => p[1]);
string Option(string key, string fallback) => options.TryGetValue(key, out var v) ? v : fallback;

if (!options.TryGetValue("romfs", out var romfs) || !Directory.Exists(romfs))
{
    Console.Error.WriteLine("usage: --romfs <dir> [--game totk|botw] [--cache <dir>] and one of: --check-shaders <folder> [--limit n] | --check-merged <n> | --check-water-shader 1 | " +
        "--check-grass-programs 1 | --check-terrain-programs 1 | --bindless-limit <n>");
    return 2;
}

string game = Option("game", "totk").ToLowerInvariant();
var cache = options.TryGetValue("cache", out var cacheDir) ? new CacheLayout(cacheDir) : CacheLayout.Default;

if (options.TryGetValue("check-shaders", out var checkFolder))
    return ShaderCheck.RunHeadless(checkFolder, int.Parse(Option("limit", "0")), game == "botw");

var window = Window.Create(WindowOptions.Default with
{
    IsVisible = false,
    Size = new(64, 64),
    API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, ContextFlags.ForwardCompatible, new APIVersion(4, 5)),
});
window.Initialize();
using var gl = GpuApi.Create(window.GLContext);
Console.WriteLine($"GL: {gl.GetStringS(StringName.Renderer)} / {gl.GetStringS(StringName.Version)}");

if (options.TryGetValue("bindless-limit", out var limitText))
{
    // How many bindless handles the driver will keep resident at once, and whether each stays so.
    var bindless = gl.Bindless ?? throw new InvalidOperationException("no bindless");
    int count = int.Parse(limitText), notResident = 0, firstFail = -1, glFaults = 0;
    var handles = new ulong[count];
    for (int i = 0; i < count; i++)
    {
        uint tex = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, tex);
        gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, 16, 16, 0, PixelFormat.Rgba, PixelType.UnsignedByte, (ReadOnlySpan<byte>)new byte[16 * 16 * 4]);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        handles[i] = bindless.GetTextureHandle(tex);
        bindless.MakeTextureHandleResident(handles[i]);
        if (gl.GetError() != GLEnum.NoError) { glFaults++; if (firstFail < 0) firstFail = i; }
    }
    for (int i = 0; i < count; i++)
        if (!bindless.IsTextureHandleResident(handles[i])) { notResident++; if (firstFail < 0) firstFail = i; }
    Console.WriteLine($"bindless handles: {count} made, {notResident} not resident, {glFaults} GL errors, first problem at {firstFail}");
    return 0;
}

if (options.TryGetValue("check-shaders", out var shaderFolder))
    return ShaderCheck.Run(gl, shaderFolder, int.Parse(Option("limit", "0")), game == "botw");

if (options.ContainsKey("check-merged"))
    return MergedCheck.Run(gl, cache, int.Parse(options["check-merged"]));

if (options.ContainsKey("check-water-shader"))
{
    // Compiles the game's terrain water fragment stage as the renderer patches it, for a host-less check of the patch.
    var patch = typeof(KingRenderer).Assembly.GetType("KingRenderingSharp.Games.Totk.Terrain.TerrainShading")!
        .GetMethod("PatchedWaterFragment", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
    string source = (string)patch.Invoke(null, [KingRenderingSharp.Content.Packs.SystemPack.StoresOf(cache).Shaders])!;
    uint shader = gl.CreateShader(ShaderType.FragmentShader);
    gl.ShaderSource(shader, source);
    gl.CompileShader(shader);
    gl.GetShader(shader, ShaderParameterName.CompileStatus, out int compiled);
    Console.WriteLine(compiled != 0 ? "water fragment: compiles" : "water fragment: FAILED " + gl.GetShaderInfoLog(shader));
    return compiled != 0 ? 0 : 1;
}

if (options.ContainsKey("check-grass-programs"))
{
    // Reads every grass program of the cache's system pack through the public reader.
    var grass = KingRenderingSharp.Content.Packs.GrassPrograms.Of(cache) ?? throw new InvalidOperationException("the cache has no grass programs");
    int missing = 0;
    foreach (string kind in KingRenderingSharp.Content.Packs.GrassPrograms.Kinds)
        foreach (string stage in KingRenderingSharp.Content.Packs.GrassPrograms.Stages)
        {
            var read = grass.Read(kind, stage);
            if (read is null) { missing++; Console.WriteLine($"{kind}{stage}: missing"); }
            else Console.WriteLine($"{kind}{stage}: {read.Glsl.Length} chars, {read.Constants.Count} constants, {read.Blocks.Count} blocks, {read.Samplers.Count} samplers");
        }
    Console.WriteLine($"material block {grass.Material.Length} bytes; {missing} missing");
    return missing == 0 && grass.Material.Length > 0 ? 0 : 1;
}

if (options.ContainsKey("check-terrain-programs"))
{
    // Links the cave and depths programs as the renderer does and compiles the terrain fragment stages as it patches them, for a host-less check of what the terrain, cave and depths preparation wrote.
    using var checkRom = TotkRom.Open(romfs);
    using var checkRenderer = new KingRenderer(gl, KingGame.Totk, cache, checkRom, initialWidth: 64, initialHeight: 64);
    int failures = 0;
    void Check(string name, Func<uint> link)
    {
        try { Console.WriteLine($"{name}: linked {link()}"); }
        catch (Exception ex) { failures++; Console.WriteLine($"{name}: FAILED {ex.Message}"); }
    }
    var cave = checkRenderer.Totk!.Cave ?? throw new InvalidOperationException("no cave shading");
    var depths = checkRenderer.Totk!.Depths ?? throw new InvalidOperationException("no depths shading");
    Check("cave_prog1", cave.LinkDepthProgram);
    Check("cave_prog2", cave.LinkGBufferProgram);
    Check("depths_prog1", depths.LinkDepthProgram);
    Check("depths_prog2", depths.LinkGBufferProgram);
    var terrain = checkRenderer.Totk!.Terrain ?? throw new InvalidOperationException("no terrain shading");
    foreach (int program in new[] { 2, 32, 62 })
        Check($"terrain_prog{program} fragment", () =>
        {
            string frag = (string)terrain.GetType()
                .GetMethod("PatchedGBufferFragment", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance)!
                .Invoke(terrain, [program])!;
            uint shader = gl.CreateShader(ShaderType.FragmentShader);
            gl.ShaderSource(shader, frag);
            gl.CompileShader(shader);
            gl.GetShader(shader, ShaderParameterName.CompileStatus, out int compiled);
            return compiled != 0 ? shader : throw new InvalidOperationException(gl.GetShaderInfoLog(shader));
        });
    Console.WriteLine(failures == 0 ? "all terrain, cave and depths programs build" : $"{failures} failed");
    return failures == 0 ? 0 : 1;
}

Console.Error.WriteLine("no check named");
return 2;
