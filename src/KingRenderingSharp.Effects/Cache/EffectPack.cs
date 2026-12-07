using System.IO.Compression;
using System.Numerics;
using PtclSharp;
using PtclSharp.Assets;

namespace KingRenderingSharp.Effects.Cache;

/// <summary>Reads what <see cref="EffectPackWriter"/> wrote, as the source PtclSharp draws from.</summary>
internal sealed class EffectPack : IEffectSource, IDisposable
{
    readonly ZipArchive _zip;
    readonly List<string> _messages = [];
    readonly Dictionary<ulong, (Vector3 Position, Vector3 Normal)[]?> _primitives = [];

    public EffectPack(string name, string path)
    {
        Name = name;
        _zip = ZipFile.OpenRead(path);
        using BinaryReader index = Open("index") ?? throw new InvalidDataException($"{path} is not an effect pack");
        if (index.ReadInt32() != EffectPackWriter.Format)
            throw new InvalidDataException($"{path} was written by another version; prepare the effect again");
        Version = (PtclVersion)index.ReadInt32();
        Sets = Enumerable.Range(0, index.ReadInt32()).Select(_ => index.ReadString()).ToArray();
    }

    public string Name { get; }

    public PtclVersion Version { get; }

    /// <summary>The emitter sets whose assets are in the pack.</summary>
    public IReadOnlyList<string> Sets { get; }

    public IReadOnlyList<string> Messages => _messages;

    public byte[] Vfxb()
    {
        using BinaryReader reader = Open("effect.vfxb") ?? throw new InvalidDataException($"{Name} has no emitter data");
        return reader.ReadBytes((int)reader.BaseStream.Length);
    }

    public EffectProgram? Program(int variation)
    {
        using BinaryReader? vertex = Open($"program/{variation}.vert");
        using BinaryReader? fragment = Open($"program/{variation}.frag");
        if (vertex is not null && fragment is not null)
            return new EffectProgram(vertex.ReadString(), fragment.ReadString());
        _messages.Add($"shader {variation} is not in the pack");
        return null;
    }

    public EffectTexture? Texture(ulong guid)
    {
        using BinaryReader? reader = Open($"texture/{guid:x16}");
        if (reader is null)
        {
            _messages.Add($"texture 0x{guid:X} is not in the pack");
            return null;
        }
        string name = reader.ReadString();
        int width = reader.ReadInt32(), height = reader.ReadInt32();
        bool srgb = reader.ReadBoolean();
        TextureChannel[] channels = [.. reader.ReadBytes(4).Select(value => (TextureChannel)value)];
        return new EffectTexture(name, width, height, srgb, reader.ReadBytes(reader.ReadInt32()), channels);
    }

    public EffectMesh? Mesh(ulong id)
    {
        using BinaryReader? reader = Open($"mesh/{id:x16}");
        if (reader is null)
            return null;
        var topology = (EffectTopology)reader.ReadByte();
        var vertices = new float[reader.ReadInt32()];
        for (int i = 0; i < vertices.Length; i++)
            vertices[i] = reader.ReadSingle();
        var indices = new uint[reader.ReadInt32()];
        for (int i = 0; i < indices.Length; i++)
            indices[i] = reader.ReadUInt32();
        return new EffectMesh(vertices, indices, topology);
    }

    public IReadOnlyList<(Vector3 Position, Vector3 Normal)>? Primitive(ulong id)
    {
        if (_primitives.TryGetValue(id, out var known))
            return known;
        using BinaryReader? reader = Open($"primitive/{id:x16}");
        if (reader is null)
            return _primitives[id] = null;
        var points = new (Vector3, Vector3)[reader.ReadInt32()];
        for (int i = 0; i < points.Length; i++)
            points[i] = (Vector(reader), Vector(reader));
        return _primitives[id] = points;
    }

    static Vector3 Vector(BinaryReader reader) => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

    // Entries are read whole before parsing: a zip entry's stream cannot seek, and two are open at once for a program.
    BinaryReader? Open(string name)
    {
        if (_zip.GetEntry(name) is not { } entry)
            return null;
        var buffer = new MemoryStream();
        using (Stream stream = entry.Open())
            stream.CopyTo(buffer);
        buffer.Position = 0;
        return new BinaryReader(buffer);
    }

    public void Dispose() => _zip.Dispose();
}
