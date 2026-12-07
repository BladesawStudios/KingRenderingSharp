using System.IO.Compression;
using System.Numerics;
using PtclSharp;
using PtclSharp.Assets;

namespace KingRenderingSharp.Effects.Cache;

/// <summary>Writes an effect pack: one effect file's emitter data and the programs, textures and models prepared for some of its sets.</summary>
internal sealed class EffectPackWriter : IDisposable
{
    public const int Format = 1;

    readonly ZipArchive _zip;

    public EffectPackWriter(Stream output, PtclVersion version, byte[] vfxb, IReadOnlyList<string> sets)
    {
        _zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        Write("index", writer =>
        {
            writer.Write(Format);
            writer.Write((int)version);
            writer.Write(sets.Count);
            foreach (string set in sets)
                writer.Write(set);
        });
        Write("effect.vfxb", writer => writer.Write(vfxb));
    }

    /// <summary>The sets the pack at <paramref name="path"/> was written for, or none when it is of another format.</summary>
    public static string[] SetsOf(string path)
    {
        using ZipArchive zip = ZipFile.OpenRead(path);
        using var index = new BinaryReader(zip.GetEntry("index")!.Open());
        if (index.ReadInt32() != Format)
            return [];
        index.ReadInt32();
        return [.. Enumerable.Range(0, index.ReadInt32()).Select(_ => index.ReadString())];
    }

    public void Program(int variation, EffectProgram program)
    {
        Write($"program/{variation}.vert", writer => writer.Write(program.Vertex));
        Write($"program/{variation}.frag", writer => writer.Write(program.Fragment));
    }

    public void Texture(ulong guid, EffectTexture texture) => Write($"texture/{guid:x16}", writer =>
    {
        writer.Write(texture.Name);
        writer.Write(texture.Width);
        writer.Write(texture.Height);
        writer.Write(texture.Srgb);
        foreach (TextureChannel channel in texture.Channels)
            writer.Write((byte)channel);
        writer.Write(texture.Rgba.Length);
        writer.Write(texture.Rgba);
    });

    public void Mesh(ulong id, EffectMesh mesh) => Write($"mesh/{id:x16}", writer =>
    {
        writer.Write((byte)mesh.Topology);
        writer.Write(mesh.Vertices.Length);
        foreach (float value in mesh.Vertices)
            writer.Write(value);
        writer.Write(mesh.Indices.Length);
        foreach (uint index in mesh.Indices)
            writer.Write(index);
    });

    public void Primitive(ulong id, IReadOnlyList<(Vector3 Position, Vector3 Normal)> points) => Write($"primitive/{id:x16}", writer =>
    {
        writer.Write(points.Count);
        foreach (var (position, normal) in points)
        {
            Vector(writer, position);
            Vector(writer, normal);
        }
    });

    static void Vector(BinaryWriter writer, Vector3 value)
    {
        writer.Write(value.X);
        writer.Write(value.Y);
        writer.Write(value.Z);
    }

    void Write(string name, Action<BinaryWriter> content)
    {
        using var writer = new BinaryWriter(_zip.CreateEntry(name, CompressionLevel.Fastest).Open());
        content(writer);
    }

    public void Dispose() => _zip.Dispose();
}
