using KingRenderingSharp.Content.Animation.Clips;
using KingRenderingSharp.Content.Animation.Posing;
using KingRenderingSharp.Content.Assets;
using KingRenderingSharp.Content.Assets.Materials;

namespace KingRenderingSharp.Content.Animation.Posing;

/// <summary>
/// Applies shader parameter animations by rewriting the affected materials' <c>gsys_material</c> blocks, as
/// <c>nn::g3d2::MaterialAnimObj::ApplyTo</c> does.
/// </summary>
internal static class MaterialAnimPose
{
    public readonly record struct Playing(MaterialAnimManifest Anim, float Frame);

    // TexSrt sub-fields can't be written independently, so each group is gathered by the param's block offset and baked once.
    sealed record SrtGroup(float[] Authored, Dictionary<int, uint> BitsByFieldOffset);

    public static void Apply(LoadedModel model, IReadOnlyList<Playing> playing) => Apply(model,
        playing.SelectMany(p => p.Anim.Materials.SelectMany(m => m.Targets.Select(t => new MaterialValue(m.Material, t.Param, t.ByteOffset, t.Bits(p.Frame))))));

    // Shows every material with these words written over its authored ones, a later word taking a place from an earlier. A material given none is shown as authored.
    public static void Apply(LoadedModel model, IEnumerable<MaterialValue> values)
    {
        ILookup<string, MaterialValue> byMaterial = values.ToLookup(v => v.Material, StringComparer.Ordinal);
        foreach (var shape in model.Shapes)
        {
            if (shape.MaterialParams is not { } layout || shape.MaterialBlock.Authored.Length == 0)
                continue;

            if (Written(shape.MaterialBlock.Authored, layout, byMaterial[shape.Material]) is { } buffer)
                shape.MaterialBlock.Show(buffer);
            else
                shape.MaterialBlock.Restore();
        }
    }

    public static void Clear(LoadedModel model)
    {
        foreach (var shape in model.Shapes)
            shape.MaterialBlock.Restore();
    }

    // The authored block with the words written in, or null when none of them has a place in it.
    static byte[]? Written(ReadOnlySpan<byte> authored, MaterialParamLayout layout, IEnumerable<MaterialValue> values)
    {
        // Copy-on-first-write: a material nothing touches never allocates or re-uploads, which is most of them on most frames.
        byte[]? buffer = null;
        Dictionary<int, SrtGroup>? srtGroups = null;
        foreach (var value in values)
        {
            // The compiled block may not declare this parameter at all.
            if (!layout.TryGetOffset(value.Param, out int paramOffset))
                continue;

            if (layout.TryGetEntry(value.Param, out var entry) && entry.RawSrt is { Length: 6 } raw)
            {
                srtGroups ??= new Dictionary<int, SrtGroup>();
                if (!srtGroups.TryGetValue(paramOffset, out var group))
                    srtGroups[paramOffset] = group = new SrtGroup(raw, new Dictionary<int, uint>());
                // The last word wins for a sub-field, matching the engine's sequential ApplyTo.
                group.BitsByFieldOffset[value.ByteOffset] = value.Bits;
                continue;
            }

            int offset = paramOffset + value.ByteOffset;
            if (offset < 0 || offset + 4 > authored.Length)
                continue;

            buffer ??= authored.ToArray();
            BitConverter.TryWriteBytes(buffer.AsSpan(offset, 4), value.Bits);
        }

        if (srtGroups is null)
            return buffer;

        buffer ??= authored.ToArray();
        foreach (var (paramOffset, group) in srtGroups)
            ApplyTexSrtGroup(buffer, paramOffset, group);
        return buffer;
    }

    // Starts from the material's authored raw SRT, overlays the sub-fields that are driven, re-bakes the set, and writes the 2x2 matrix and
    // translation at the parameter's offset, as BuildMaterialUbo.BuildBlock does once at export time.
    static void ApplyTexSrtGroup(byte[] buffer, int paramOffset, SrtGroup group)
    {
        float[] raw = group.Authored;
        int mode = (int)raw[0];
        float sx = raw[1], sy = raw[2], rot = raw[3], tx = raw[4], ty = raw[5];

        foreach (var (fieldOffset, bits) in group.BitsByFieldOffset)
        {
            switch (fieldOffset)
            {
                case 0: mode = unchecked((int)bits); break;
                case 4: sx = BitConverter.UInt32BitsToSingle(bits); break;
                case 8: sy = BitConverter.UInt32BitsToSingle(bits); break;
                case 12: rot = BitConverter.UInt32BitsToSingle(bits); break;
                case 16: tx = BitConverter.UInt32BitsToSingle(bits); break;
                case 20: ty = BitConverter.UInt32BitsToSingle(bits); break;
            }
        }

        Span<float> m0 = stackalloc float[4];
        Span<float> m1 = stackalloc float[2];
        TexSrtBake.Bake(mode, sx, sy, rot, tx, ty, m0, m1);

        if (paramOffset < 0 || paramOffset + 24 > buffer.Length)
            return;
        for (int i = 0; i < 4; i++)
            BitConverter.TryWriteBytes(buffer.AsSpan(paramOffset + i * 4, 4), m0[i]);
        for (int i = 0; i < 2; i++)
            BitConverter.TryWriteBytes(buffer.AsSpan(paramOffset + 16 + i * 4, 4), m1[i]);
    }
}
