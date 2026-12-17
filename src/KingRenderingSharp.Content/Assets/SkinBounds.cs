using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using KingRenderingSharp.Content.Animation.Posing;
using KingRenderingSharp.Content.Assets.Manifests;

namespace KingRenderingSharp.Content.Assets;

/// <summary>The box each bone's vertices of one shape fill in the bone's own axes, so that the shape's box under a pose can be fitted to where its surface is.</summary>
/// <remarks>A blended vertex lies between where each of its bones alone would put it, so the bones' boxes, carried by the pose, hold the whole surface.</remarks>
internal sealed class SkinBounds
{
    const int Influences = 8;

    // Each bone the shape hangs on, and the middle and half size of its vertices there.
    readonly (int Bone, Vector3 Centre, Vector3 Half)[] _boxes;

    // The box of what no pose moves.
    readonly Vector3 _lo = new(float.MaxValue), _hi = new(float.MinValue);

    readonly SkeletonManifest? _skeleton;

    public SkinBounds(SkeletonManifest? skeleton, ReadOnlySpan<byte> vertices, int stride, IReadOnlyList<VertexLayoutEntry> layout, int skinCount)
    {
        _skeleton = skeleton;
        var inverseBind = skeleton?.InverseModelMatricesAsMatrices() ?? [];
        var bones = skeleton is null ? default : CollectionsMarshal.AsSpan(skeleton.MatrixToBoneList);
        var filled = new SortedDictionary<int, (Vector3 Lo, Vector3 Hi)>();
        int position = OffsetOf(layout, "aPosition"), weights = OffsetOf(layout, "aBlendWeight0"), indices = OffsetOf(layout, "aBlendIndex0");

        for (int at = 0; at + stride <= vertices.Length; at += stride)
        {
            var vertex = vertices.Slice(at, stride);
            var p = new Vector3(Float(vertex, position), Float(vertex, position + 4), Float(vertex, position + 8));
            if (skinCount == 0 || bones.IsEmpty)
            {
                (_lo, _hi) = (Vector3.Min(_lo, p), Vector3.Max(_hi, p));
                continue;
            }
            for (int i = 0; i < Math.Min(skinCount, Influences); i++)
            {
                if (skinCount > 1 && !(Float(vertex, weights + i * 4) > 0f))
                    continue;
                int slot = BinaryPrimitives.ReadInt32LittleEndian(vertex[(indices + i * 4)..]);
                if ((uint)slot >= (uint)bones.Length || (uint)bones[slot] >= (uint)skeleton!.Bones.Count)
                {
                    (_lo, _hi) = (Vector3.Min(_lo, p), Vector3.Max(_hi, p));
                    continue;
                }
                var local = slot < inverseBind.Length ? Vector3.Transform(p, inverseBind[slot]) : p;
                filled[bones[slot]] = filled.TryGetValue(bones[slot], out var box) ? (Vector3.Min(box.Lo, local), Vector3.Max(box.Hi, local)) : (local, local);
            }
        }
        _boxes = [.. filled.Select(b => (b.Key, (b.Value.Lo + b.Value.Hi) * 0.5f, (b.Value.Hi - b.Value.Lo) * 0.5f))];
    }

    // The box, in the model's space, of the surface as the bones are posed, or at bind pose for none.
    public (Vector3 Lo, Vector3 Hi) Posed(Matrix4x4[]? boneWorld)
    {
        var (lo, hi) = (_lo, _hi);
        var pose = boneWorld ?? (_skeleton is null ? [] : SkeletonPose.SharedBindPoseWorld(_skeleton));
        foreach (var (bone, centre, half) in _boxes)
        {
            if (bone >= pose.Length)
                continue;
            var m = pose[bone];
            var at = Vector3.Transform(centre, m);
            // The half size of the box round a turned box is the turned axes' magnitudes added up.
            var reach = Vector3.Abs(new Vector3(m.M11, m.M12, m.M13)) * half.X + Vector3.Abs(new Vector3(m.M21, m.M22, m.M23)) * half.Y
                + Vector3.Abs(new Vector3(m.M31, m.M32, m.M33)) * half.Z;
            (lo, hi) = (Vector3.Min(lo, at - reach), Vector3.Max(hi, at + reach));
        }
        return (lo, hi);
    }

    static int OffsetOf(IReadOnlyList<VertexLayoutEntry> layout, string name) => layout.First(a => a.Name == name).Offset;

    static float Float(ReadOnlySpan<byte> vertex, int offset) => BinaryPrimitives.ReadSingleLittleEndian(vertex[offset..]);
}
