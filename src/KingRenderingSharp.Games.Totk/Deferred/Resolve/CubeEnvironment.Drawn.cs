using System.Numerics;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Games.Totk.Sky;

namespace KingRenderingSharp.Games.Totk.Deferred.Resolve;

sealed partial class CubeEnvironment
{
    // The level the game's analyzer reads, four texels to a face.
    const int AnalysisLevel = 3, AnalysisSize = Size >> AnalysisLevel;

    readonly float[][] _analysis = new float[6][];
    uint _framebuffer;

    /// <summary>Fills the cube by drawing each face with a view looking out of it, then builds the coarser levels.</summary>
    public void Draw(Vector3 eye, Action<SkyView> face)
    {
        if (_framebuffer == 0)
            _framebuffer = _gl.GenFramebuffer();
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _framebuffer);
        _gl.Viewport(0, 0, Size, Size);
        for (int i = 0; i < 6; i++)
        {
            _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.TextureCubeMapPositiveX + i, Handle, 0);
            face(FaceView(i, eye));
        }

        _gl.BindTexture(TextureTarget.TextureCubeMap, Handle);
        _gl.GenerateMipmap(TextureTarget.TextureCubeMap);
        for (int i = 0; i < 6; i++)
        {
            _analysis[i] ??= new float[AnalysisSize * AnalysisSize * 4];
            _gl.GetTexImage(TextureTarget.TextureCubeMapPositiveX + i, AnalysisLevel, PixelFormat.Rgba, PixelType.Float, _analysis[i].AsSpan());
        }
        _gl.BindTexture(TextureTarget.TextureCubeMap, 0);
        _drawn = true;
    }

    /// <summary>The drawn cube's fourth level at a lookup direction, filtered within the face it falls on.</summary>
    public Vector3 Sample(Vector3 direction)
    {
        var size = Vector3.Abs(direction);
        int axis = size.X >= size.Y && size.X >= size.Z ? 0 : size.Y >= size.Z ? 1 : 2;
        float major = axis == 0 ? direction.X : axis == 1 ? direction.Y : direction.Z;
        int face = axis * 2 + (major < 0f ? 1 : 0);
        var centre = FaceDirection(face, 0f, 0f);
        var across = direction / MathF.Abs(major);
        float u = Vector3.Dot(across, FaceDirection(face, 1f, 0f) - centre), v = Vector3.Dot(across, FaceDirection(face, 0f, 1f) - centre);
        float s = Math.Clamp((u + 1f) * 0.5f * AnalysisSize - 0.5f, 0f, AnalysisSize - 1), t = Math.Clamp((v + 1f) * 0.5f * AnalysisSize - 0.5f, 0f, AnalysisSize - 1);
        int s0 = (int)s, t0 = (int)t, s1 = Math.Min(s0 + 1, AnalysisSize - 1), t1 = Math.Min(t0 + 1, AnalysisSize - 1);

        Vector3 Texel(int x, int y)
        {
            float[] texels = _analysis[face];
            int at = (y * AnalysisSize + x) * 4;
            return new Vector3(texels[at], texels[at + 1], texels[at + 2]);
        }

        return Vector3.Lerp(Vector3.Lerp(Texel(s0, t0), Texel(s1, t0), s - s0), Vector3.Lerp(Texel(s0, t1), Texel(s1, t1), s - s0), t - t0);
    }

    // The view whose pixel rays are the face's texels, with the world's z mirrored back.
    static SkyView FaceView(int face, Vector3 eye)
    {
        static Vector3 World(Vector3 lookup) => new(lookup.X, lookup.Y, -lookup.Z);
        var centre = FaceDirection(face, 0f, 0f);
        Vector3 right = World(FaceDirection(face, 1f, 0f) - centre), up = World(FaceDirection(face, 0f, 1f) - centre), back = -World(centre);
        return new SkyView(
            [new(right.X, up.X, back.X, eye.X), new(right.Y, up.Y, back.Y, eye.Y), new(right.Z, up.Z, back.Z, eye.Z)], 1f, 1f);
    }
}
