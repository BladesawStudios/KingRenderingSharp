using KingRenderingSharp.Content.Rendering.Settings;
using KingRenderingSharp.Content.Animation.Clips;
using KingRenderingSharp.Content.Animation.Posing;
using KingRenderingSharp.Gpu;
using System.Numerics;
using KingRenderingSharp.Content.Assets;
using KingRenderingSharp.Graph.Pipeline;
using KingRenderingSharp.Content.Rendering.Cameras;

namespace KingRenderingSharp.Scene;

/// <summary>
/// One instance of a loaded model placed in the scene, with its own placement and its own animation channels (skeletal,
/// shader-param, texture-SRT, texture-pattern), so placed actors animate independently.
/// </summary>
public partial class RenderActor : IDisposable
{
    public required LoadedModel Model { get; init; }

    public required string ModelName { get; init; }

    public string Name { get; set; } = "Actor";

    public Vector3 Position { get; set; }
    public float Yaw { get; set; }
    public float Pitch { get; set; }
    public float Roll { get; set; }
    public Vector3 Scale { get; set; } = Vector3.One;

    public bool Visible { get; set; } = true;

    // Which shadow map this actor reads, when it is a character.
    public ActorShadowMap ShadowMap { get; set; }

    public Vector4[]? TransformOverride { get; set; }

    public Matrix4x4[]? ExternalPose { get; set; }

    /// <summary>The host's own pose, drawn in place of the clips, or null.</summary>
    public ModelPose? Pose { get; private set; }

    // Draws in the host's pose from now on, or by the clips again for null.
    public void SetPose(ModelPose? pose)
    {
        if (ReferenceEquals(pose, Pose))
            return;
        Pose = pose;
        ExternalPose = pose is null ? null : HostPosing.World(Model.Skeleton, pose.Bones);
    }

    public Vector4[] TransformRows() =>
        TransformOverride ?? EulerRotation.MakeYawPitchRollScaleAboutPivot(Yaw, Pitch, Roll, Scale, Model.BoundsCenter, Position);


    public Vector3 WorldCenter => TransformOverride is { } rows
        ? Vector3.Transform(Model.BoundsCenter, GpuMatrix.FromRows(rows))
        : Position + Model.BoundsCenter;

    // Per-actor animation state.

    internal SkeletalAnimManifest? SkeletalClip { get; private set; }
    internal AnimSlot<SkeletalAnimManifest>? Skeletal { get; private set; }
    internal AnimChannel<MaterialAnimManifest> ShaderParam { get; } = new();
    internal AnimChannel<MaterialAnimManifest> TextureSrt { get; } = new();
    internal AnimChannel<TexturePatternAnimManifest> TexturePattern { get; } = new(stepped: true);
    internal AnimChannel<VisibilityAnimManifest> Visibility { get; } = new(stepped: true);

    internal IEnumerable<AnimSlot<MaterialAnimManifest>> MaterialSlots => ShaderParam.Slots.Concat(TextureSrt.Slots);

    internal void PlaySkeletal(SkeletalAnimManifest clip)
    {
        SkeletalClip = clip;
        Skeletal = new AnimSlot<SkeletalAnimManifest>(clip, stepped: false);
    }

    internal void StopSkeletal()
    {
        SkeletalClip = null;
        Skeletal = null;
    }

    // Clips drawn over the skeletal clip in order, each replacing only the bones it animates, such as a face expression over a body clip.
    internal AnimChannel<SkeletalAnimManifest> SkeletalLayers { get; } = new();

    public void ResetAnimations()
    {
        StopSkeletal();
        SkeletalLayers.Clear();
        ShaderParam.Clear();
        TextureSrt.Clear();
        TexturePattern.Clear();
        Visibility.Clear();
    }

    public const float DefaultFramesPerSecond = 30f;

    public virtual bool AdvanceAnimation(float deltaSeconds, float framesPerSecond = DefaultFramesPerSecond)
    {
        bool moved = Skeletal?.Advance(deltaSeconds, framesPerSecond) ?? false;
        moved |= SkeletalLayers.Advance(deltaSeconds, framesPerSecond);
        moved |= ShaderParam.Advance(deltaSeconds, framesPerSecond);
        moved |= TextureSrt.Advance(deltaSeconds, framesPerSecond);
        moved |= TexturePattern.Advance(deltaSeconds, framesPerSecond);
        moved |= Visibility.Advance(deltaSeconds, framesPerSecond);
        return moved;
    }

    protected virtual bool ModifiesPose => false;

    protected virtual void ModifyPose(Matrix4x4[] world, float deltaSeconds) { }

    internal void ApplyMaterialAnimations()
    {
        if (Pose is { } pose)
        {
            HostPosing.Apply(Model, pose);
            return;
        }

        var patternAnims = TexturePattern.Slots
            .Select(s => new TexturePatternPose.Playing(s.Clip, s.Frame)).ToList();
        if (patternAnims.Count > 0)
            TexturePatternPose.Apply(Model, patternAnims, Model.Textures);
        else
            TexturePatternPose.Clear(Model);

        var visibilityAnims = Visibility.Slots.Select(s => new VisibilityPose.Playing(s.Clip, s.Frame)).ToList();
        if (visibilityAnims.Count > 0)
            VisibilityPose.Apply(Model, visibilityAnims);
        else
            VisibilityPose.Clear(Model);

        var materialAnims = MaterialSlots
            .Select(s => new MaterialAnimPose.Playing(s.Clip, s.Frame)).ToList();
        if (materialAnims.Count > 0)
            MaterialAnimPose.Apply(Model, materialAnims);
        else
            MaterialAnimPose.Clear(Model);
    }

    internal ActorRenderInput ToRenderInput(float deltaSeconds, ulong frameId) =>
        new(Model, TransformRows(), EvaluatePosedSkeleton(deltaSeconds, frameId), ShadowMap, this);

    internal static List<ActorRenderInput> BuildRenderInputs(IEnumerable<RenderActor> actors, float deltaSeconds, ulong frameId) =>
        actors.Where(a => a.Visible).Select(a => a.ToRenderInput(deltaSeconds, frameId)).ToList();

    public static (Vector3 Center, float Radius) CombinedBounds(IEnumerable<RenderActor> actors)
    {
        var lo = new Vector3(float.MaxValue);
        var hi = new Vector3(float.MinValue);
        bool any = false;
        foreach (var a in actors)
        {
            var c = a.WorldCenter;
            var r = new Vector3(a.Model.BoundsRadius * MathF.Max(a.Scale.X, MathF.Max(a.Scale.Y, a.Scale.Z)));
            lo = Vector3.Min(lo, c - r);
            hi = Vector3.Max(hi, c + r);
            any = true;
        }
        if (!any)
            return (Vector3.Zero, 1f);
        return ((lo + hi) * 0.5f, MathF.Max((hi - lo).Length() * 0.5f, 0.001f));
    }

    private ulong? _lastPosedFrameId;
    private Matrix4x4[]? _lastPosedResult;

    internal Matrix4x4[]? EvaluatePosedSkeleton(float dt, ulong frameId)
    {
        if (ExternalPose is { } external)
            return external;

        if (Model.Skeleton is not { } skel)
            return null;

        bool modifies = ModifiesPose;
        if (Skeletal == null && SkeletalLayers.Slots.Count == 0 && !modifies && BoneOffsets.Count == 0)
            return null;

        if (_lastPosedFrameId == frameId)
            return _lastPosedResult;

        var layers = SkeletalLayers.Slots.Select(s => (s.Clip, s.Frame));
        if (Skeletal is { } skeletal)
            layers = layers.Prepend((skeletal.Clip, skeletal.Frame));
        var playing = layers.ToList();
        Matrix4x4[] world = playing.Count > 0
            ? SkeletonPose.AnimatedWorldMatrices(skel, playing)
            : SkeletonPose.BindPoseWorldMatrices(skel);

        if (BoneOffsets.Count > 0)
            world = WithBoneOffsets(world);
        if (modifies)
            ModifyPose(world, dt);

        _lastPosedFrameId = frameId;
        _lastPosedResult = world;
        return world;
    }

    public virtual void Dispose()
    {
        Model.Dispose();
        GC.SuppressFinalize(this);
    }
}
