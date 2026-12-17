using System.Numerics;
using KingRenderingSharp.Content.Assets.Materials;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Graph.Pipeline.Frame;
using KingRenderingSharp.Graph.Pipeline.Resources;
using KingRenderingSharp.Graph.Pipeline.Shadows;
using KingRenderingSharp.Games.Totk.Deferred.Resolve;
using KingRenderingSharp.Games.Totk.Shaders;
using KingRenderingSharp.Content.Shaders;

namespace KingRenderingSharp.Games.Totk.Deferred.PreShading;

/// <summary>Which pixels a pre-shading pass draws: those the pass-ID mask names, and the unstamped ones that have geometry when the pass also lights those.</summary>
internal sealed record PreShadingMask(uint PassIdTexture, uint DepthTexture, IReadOnlySet<int> PassIds, bool ClaimsUnstamped, Vector2 TargetSize,
    CharacterBoxes? Boxes = null);

/// <summary>The characters with shadow maps of their own, and which pixels a draw takes: those inside one box, or, at -1, those outside them all.</summary>
internal sealed record CharacterBoxes(IReadOnlyList<CharacterShadowMap> Maps, int Only, uint HalfDepthTexture, Matrix4x4 ViewInv, Vector2 TanHalf, float Near, float Far);

/// <summary>
/// One of the game's pre-shading programs over a fullscreen quad, drawn only where its mask allows, which stands in for the depth test against the
/// material ID that the game's own quad relies on.
/// </summary>
/// <remarks>
/// The pass-ID mask is stored the way the frame is shown and the pass is drawn the way the G-buffer is, upside down from it, so the mask is read from the
/// opposite row; the depth is stored like the G-buffer and is read from the same one. Both are fetched by texel, the first of the four a pixel covers,
/// since a pixel's centre lies exactly between them and a filtered read there rounds either way from row to row.
/// </remarks>
internal sealed class PreShadingPass : IDisposable
{
    public const int PassIdUnit = 20, DepthUnit = 21, BoxDepthUnit = 22, MaxPassIds = 64;

    const string PassIdSampler = "uPassIdTex", DepthSampler = "uDepthTex", AllowedUniform = "uAllowed", TargetSizeUniform = "uTargetSize",
        ClaimUniform = "uClaimUnstamped";

    // Linear depth at or past this is the sky.
    const float SkyDepth = 0.9999f;

    readonly GpuApi _gl;
    readonly uint _program;
    readonly MaterialBlock _material;

    PreShadingPass(GpuApi gl, uint program, MaterialBlock material)
    {
        _gl = gl;
        _program = program;
        _material = material;
    }

    // The pass named, or null when its program or its material was not exported.
    public static PreShadingPass? Load(GpuApi gl, ShaderProgramCache programs, AssetDirectories directories, string name)
    {
        string? baseName = DeferredPassLoader.Find(directories.Decompiled, name);
        string materialName = $"{name}.gsys_material.bin";
        if (baseName is null || !directories.DeferredMaterials.Exists(materialName))
            return null;
        return new PreShadingPass(gl, programs.Load(baseName, patchFragment: Patch), MaterialBlock.From(gl, directories.DeferredMaterials, materialName));
    }

    public unsafe void Draw(GLResourceCache resources, PreShadingMask mask)
    {
        int* allowed = stackalloc int[MaxPassIds];
        for (int id = 0; id < MaxPassIds; id++)
            allowed[id] = mask.PassIds.Contains(id) ? 1 : 0;

        resources.BindMaterial(_material);
        _gl.UseProgram(_program);
        _gl.SetVec2(_program, TargetSizeUniform, mask.TargetSize);
        _gl.SetInt(_program, ClaimUniform, mask.ClaimsUnstamped ? 1 : 0);
        _gl.BindTextureUniform(_program, PassIdSampler, PassIdUnit, mask.PassIdTexture);
        _gl.BindTextureUniform(_program, DepthSampler, DepthUnit, mask.DepthTexture);
        _gl.Uniform1(_gl.UniformLocation(_program, AllowedUniform), (uint)MaxPassIds, allowed);
        SetBoxes(mask.Boxes);
        bool scissored = mask.Boxes is { Only: >= 0 } one && Scissor(one, mask.TargetSize);
        resources.DrawFullscreenQuadStrip();
        if (scissored)
            _gl.Disable(EnableCap.ScissorTest);
    }

    // Holds a box's draw to the part of the target the box covers, so many characters cost little more than a few. A box that reaches behind the eye covers it all.
    bool Scissor(CharacterBoxes boxes, Vector2 size)
    {
        var map = boxes.Maps[boxes.Only];
        Matrix4x4.Invert(boxes.ViewInv, out var view);
        var lo = new Vector2(float.MaxValue);
        var hi = new Vector2(float.MinValue);
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? map.BoxMin.X : map.BoxMax.X, (i & 2) == 0 ? map.BoxMin.Y : map.BoxMax.Y, (i & 4) == 0 ? map.BoxMin.Z : map.BoxMax.Z);
            var seen = Vector3.Transform(corner, view);
            if (-seen.Z <= boxes.Near)
                return false;
            var uv = new Vector2(0.5f + 0.5f * seen.X / (-seen.Z * boxes.TanHalf.X), 0.5f - 0.5f * seen.Y / (-seen.Z * boxes.TanHalf.Y));
            lo = Vector2.Min(lo, uv);
            hi = Vector2.Max(hi, uv);
        }

        var from = Vector2.Clamp(lo * size - Vector2.One, Vector2.Zero, size);
        var to = Vector2.Clamp(hi * size + Vector2.One, Vector2.Zero, size);
        _gl.Enable(EnableCap.ScissorTest);
        _gl.Scissor((int)from.X, (int)from.Y, (uint)MathF.Ceiling(to.X - (int)from.X), (uint)MathF.Ceiling(to.Y - (int)from.Y));
        return true;
    }

    // The program keeps its uniforms between draws, so a draw without boxes says it has none, and the draws inside boxes name only theirs.
    void SetBoxes(CharacterBoxes? boxes)
    {
        if (boxes is null)
            _gl.SetInt(_program, "uBoxCount", 0);
        if (boxes is null)
            return;

        _gl.SetInt(_program, "uBoxOnly", boxes.Only);
        if (boxes.Only >= 0)
            return;
        _gl.SetInt(_program, "uBoxCount", boxes.Maps.Count);
        for (int i = 0; i < boxes.Maps.Count; i++)
        {
            _gl.SetVec3(_program, $"uBoxMin[{i}]", boxes.Maps[i].BoxMin);
            _gl.SetVec3(_program, $"uBoxMax[{i}]", boxes.Maps[i].BoxMax);
        }
        _gl.BindTextureUniform(_program, "uBoxDepthTex", BoxDepthUnit, boxes.HalfDepthTexture);
        _gl.SetMat4(_program, "uBoxViewInv", boxes.ViewInv);
        _gl.SetVec2(_program, "uBoxTanHalf", boxes.TanHalf);
        _gl.SetVec2(_program, "uBoxDepthRange", new Vector2(boxes.Near, boxes.Far));
    }

    public void Dispose()
    {
        _gl.ReleaseProgram(_program);
        _material.Dispose();
    }

    // The pass is drawn at the half-resolution buffers' size, so its own half-resolution depth texel is the one gathered at the pixel's centre. The water pass reads none.
    static string Patch(string fragment) =>
        MaskByPassId(PixelCentreGather.Anchor(ScaleShadowFilter(fragment), "cTex_HalfNormalizedLinearDepth"));

    // The character programs space their shadow taps by the scene material's filter width. The field programs space theirs by a width worked out in the shader, one texel and
    // more, which the same width scales, so one setting widens or narrows the shadows of both.
    static string ScaleShadowFilter(string fragment) =>
        fragment.Contains("} fp_c13;", StringComparison.Ordinal)
            ? FilterWidth.Replace(fragment, "$1 * fp_c13.data[33].x$2")
            : fragment;

    static readonly System.Text.RegularExpressions.Regex FilterWidth = new(@"(= fma\(temp_\d+, 1\.5, 1\.0\))(;)");

    // Which character's box the surface under a texel is in, and whether this draw takes it.
    const string BoxTest =
        "uniform int uBoxCount;\nuniform int uBoxOnly;\n" +
        "uniform vec3 uBoxMin[64];\nuniform vec3 uBoxMax[64];\n" +
        "uniform sampler2D uBoxDepthTex;\nuniform mat4 uBoxViewInv;\nuniform vec2 uBoxTanHalf;\nuniform vec2 uBoxDepthRange;\n" +
        "bool ServesBox()\n{\n" +
        "    if (uBoxCount == 0) return true;\n" +
        "    float z = texelFetch(uBoxDepthTex, ivec2(gl_FragCoord.xy), 0).r * (uBoxDepthRange.y - uBoxDepthRange.x) + uBoxDepthRange.x;\n" +
        "    vec2 uv = gl_FragCoord.xy / vec2(textureSize(uBoxDepthTex, 0));\n" +
        "    vec3 view = vec3((uv.x * 2.0 - 1.0) * uBoxTanHalf.x * z, (1.0 - uv.y * 2.0) * uBoxTanHalf.y * z, -z);\n" +
        "    vec3 world = (uBoxViewInv * vec4(view, 1.0)).xyz;\n" +
        "    int inside = -1;\n" +
        "    for (int i = uBoxCount - 1; i >= 0; i--)\n" +
        "        if (all(greaterThanEqual(world, uBoxMin[i])) && all(lessThanEqual(world, uBoxMax[i]))) inside = i;\n" +
        "    return inside == uBoxOnly;\n}\n";

    static string MaskByPassId(string fragment) =>
        fragment.ReplaceRequired("void main()\n{",
            $"uniform sampler2D {PassIdSampler};\nuniform sampler2D {DepthSampler};\nuniform vec2 {TargetSizeUniform};\nuniform int {ClaimUniform};\n" +
            $"uniform int {AllowedUniform}[{MaxPassIds}];\n" +
            "bool ServesPixel(ivec2 pixel)\n{\n" +
            $"    int passId = int(texelFetch({PassIdSampler}, ivec2(pixel.x, 2 * int({TargetSizeUniform}.y) - 1 - pixel.y), 0).r * 255.0 + 0.5);\n" +
            $"    bool served = passId < {MaxPassIds} && {AllowedUniform}[passId] != 0;\n" +
            $"    if (!served && passId == 0 && {ClaimUniform} != 0)\n" +
            $"        served = texelFetch({DepthSampler}, pixel, 0).r < {SkyDepth.ToString(System.Globalization.CultureInfo.InvariantCulture)};\n" +
            "    return served;\n}\n" +
            BoxTest +
            "void preshadingMain()\n{")
        // One texel of the pre-shading buffers covers four pixels, and a texel with any of them in the pass is drawn whole, at the nearest surface's depth.
        // Leaving its fog out would leave the edge pixels of a surface unfogged against its fogged interior, as a pale rim.
        + "\nvoid main()\n{\n"
        + "    ivec2 corner = 2 * ivec2(gl_FragCoord.xy);\n"
        + "    if (!(ServesPixel(corner) || ServesPixel(corner + ivec2(1, 0)) || ServesPixel(corner + ivec2(0, 1)) || ServesPixel(corner + ivec2(1, 1))))\n"
        + "        discard;\n"
        + "    if (!ServesBox()) discard;\n"
        + "    preshadingMain();\n}\n";
}
