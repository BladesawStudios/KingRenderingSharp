using KingRenderingSharp.Gpu;
using KingRenderingSharp.Graph.Pipeline.Targets;

namespace KingRenderingSharp.Games.Totk.Deferred.PreShading;

/// <summary>The character shadow maps' textures and the framebuffer that draws into them, each an array of one layer as the game's program reads it.</summary>
internal sealed class CharacterShadowTargets(GpuApi gl) : IDisposable
{
    const int SmallestSize = 512;

    readonly TargetTextureFactory _textures = new(gl);
    readonly uint[] _maps = new uint[CharacterShadowFit.MostMaps];
    uint _framebuffer;
    int _size;

    // The side of each map when the scene may ask for this many: four of the full size, sixteen of half or sixty-four of a quarter take the same memory.
    public static int SizeFor(int slots, int fullSize) => Math.Max(SmallestSize, fullSize >> (slots <= 4 ? 0 : slots <= 16 ? 1 : 2));

    // Keeps maps of this size for this many characters and frees the rest.
    public void Reserve(int slots, int size)
    {
        int keep = size == _size ? slots : 0;
        _size = size;
        for (int i = keep; i < _maps.Length; i++)
        {
            if (_maps[i] != 0)
                gl.DeleteTexture(_maps[i]);
            _maps[i] = 0;
        }
    }

    // Binds the map of a character for drawing into and returns its texture.
    public uint Bind(int character)
    {
        if (_maps[character] == 0)
            _maps[character] = _textures.ShadowCascadeArray(_size, 1).Handle;
        if (_framebuffer == 0)
            _framebuffer = gl.GenFramebuffer();

        gl.BindFramebuffer(FramebufferTarget.Framebuffer, _framebuffer);
        gl.FramebufferTextureLayer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, _maps[character], 0, 0);
        gl.DrawBuffer(DrawBufferMode.None);
        gl.ReadBuffer(ReadBufferMode.None);
        gl.Viewport(0, 0, (uint)_size, (uint)_size);
        return _maps[character];
    }

    public void Dispose()
    {
        Reserve(0, _size);
        if (_framebuffer != 0)
            gl.DeleteFramebuffer(_framebuffer);
        _framebuffer = 0;
    }
}
