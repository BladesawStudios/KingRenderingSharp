using KingRenderingSharp.Content.Rendering.Settings;
using System.Numerics;
using KingRenderingSharp.Content.Rendering.Cameras;
using KingRenderingSharp.Gpu;
using KingRenderingSharp.Graph.Pipeline;
using KingRenderingSharp.Graph.Pipeline.Shadows;

namespace KingRenderingSharp.Games.Totk.Deferred.PreShading;

/// <summary>Which characters get a shadow map of their own, and the sun's view of each.</summary>
/// <remarks>A map is centred above its character's root and only ever grows, so its texels travel with the character and nothing it does rescales them.</remarks>
internal sealed class CharacterShadowFit
{
    public const int MostMaps = 64;

    // Metres: round a character's bounds, above its root to the map's centre, between the map's sizes, past the character toward and away from the sun, and
    // between the roots of models taken as one character.
    const float BoxMargin = 0.05f, AnchorHeight = 0.9f, SizeStep = 0.125f, BehindDepth = 1.5f, AheadDepth = 2f, SameRoot = 0.01f;

    // How much nearer another character must come to take an automatic map from the one that holds it.
    const float HeldDistance = 0.8f;

    readonly Dictionary<object, float> _halfSizes = [];
    HashSet<object> _held = [];

    public readonly record struct Character(object Key, Vector3 Lo, Vector3 Hi, Vector3 Root, ActorShadowMap Mode);

    // Every character in the scene, the models standing on one root taken as one.
    public static List<Character> Characters(IReadOnlyList<ActorRenderInput> actors, ActorShadowMap fallback)
    {
        var characters = new List<Character>();
        foreach (var actor in actors.Where(IsCharacter))
        {
            var boxes = actor.Model.Shapes.Where(s => s.Enabled).Select(s => ShadowSignatures.ShapeBounds(actor, s)).ToList();
            var (lo, hi) = (boxes.Aggregate(new Vector3(float.MaxValue), (at, b) => Vector3.Min(at, b.Lo)),
                boxes.Aggregate(new Vector3(float.MinValue), (at, b) => Vector3.Max(at, b.Hi)));
            var root = GpuMatrix.FromRows(actor.ModelMatrixRows).Translation;
            int same = characters.FindIndex(c => Vector3.DistanceSquared(c.Root, root) < SameRoot * SameRoot);
            if (same < 0)
            {
                characters.Add(new Character(actor.Owner ?? actor.Model, lo, hi, root, Resolved(actor.ShadowMap, fallback)));
                continue;
            }
            var other = characters[same];
            var own = Resolved(actor.ShadowMap, fallback);
            var mode = other.Mode == ActorShadowMap.Automatic ? own : own == ActorShadowMap.Own ? ActorShadowMap.Own : other.Mode;
            characters[same] = other with { Lo = Vector3.Min(other.Lo, lo), Hi = Vector3.Max(other.Hi, hi), Mode = mode };
        }
        return characters;
    }

    // An actor left on Automatic takes the scene's choice.
    static ActorShadowMap Resolved(ActorShadowMap actor, ActorShadowMap fallback) => actor == ActorShadowMap.Automatic ? fallback : actor;

    // Those that get a map this frame, in the scene's order, so which map serves a pixel two boxes share does not change as the camera moves.
    public List<Character> Select(List<Character> characters, Matrix4x4 viewProj, Vector3 eye, ShadowFocus first, int automatic)
    {
        float reach = first.Radius * MathF.Sqrt(3f);
        var chosen = characters.Where(c => c.Mode == ActorShadowMap.Own && InView(c, viewProj))
            .OrderBy(c => DistanceSquared(c, eye))
            .Take(MostMaps)
            .Select(c => c.Key)
            .ToHashSet();
        var nearest = characters
            .Where(c => c.Mode == ActorShadowMap.Automatic && InView(c, viewProj) && Vector3.Distance((c.Lo + c.Hi) * 0.5f, first.Center) <= reach)
            .OrderBy(c => DistanceSquared(c, eye) * (_held.Contains(c.Key) ? HeldDistance * HeldDistance : 1f))
            .Take(Math.Clamp(automatic, 0, MostMaps - chosen.Count))
            .Select(c => c.Key)
            .ToHashSet();
        _held = nearest;
        chosen.UnionWith(nearest);
        return characters.Where(c => chosen.Contains(c.Key)).ToList();
    }

    // How many maps the scene can ask for at once, wherever the camera looks.
    public static int Slots(List<Character> characters, int automatic) => Math.Min(MostMaps,
        characters.Count(c => c.Mode == ActorShadowMap.Own) + Math.Min(Math.Max(automatic, 0), characters.Count(c => c.Mode == ActorShadowMap.Automatic)));

    static bool IsCharacter(ActorRenderInput actor) =>
        actor.Model.Shapes.Any(s => s.Enabled && s.CastsShadow && s.DeferredPass().StartsWith("chara_", StringComparison.Ordinal));

    static float DistanceSquared(Character character, Vector3 eye) => Vector3.DistanceSquared(eye, Vector3.Clamp(eye, character.Lo, character.Hi));

    // False only when every corner of the box is outside the same side of the view.
    static bool InView(Character character, Matrix4x4 viewProj)
    {
        Span<int> outside = stackalloc int[5];
        for (int i = 0; i < 8; i++)
        {
            var clip = Vector4.Transform(new Vector4(Corner(character.Lo, character.Hi, i), 1f), viewProj);
            outside[0] += clip.X < -clip.W ? 1 : 0;
            outside[1] += clip.X > clip.W ? 1 : 0;
            outside[2] += clip.Y < -clip.W ? 1 : 0;
            outside[3] += clip.Y > clip.W ? 1 : 0;
            outside[4] += clip.W <= 0f ? 1 : 0;
        }
        foreach (int corners in outside)
            if (corners == 8)
                return false;
        return true;
    }

    public static Vector3 Corner(Vector3 lo, Vector3 hi, int i) => new((i & 1) == 0 ? lo.X : hi.X, (i & 2) == 0 ? lo.Y : hi.Y, (i & 4) == 0 ? lo.Z : hi.Z);

    // The sun's view of one character, and the half width and depth range of its map.
    public (ShadowPass.LightMatrices Light, float HalfSize, float DepthRange) Fit(Character character, Vector3 sunWorld)
    {
        var toSun = Vector3.Normalize(sunWorld);
        var up = MathF.Abs(toSun.Y) < 0.95f ? Vector3.UnitY : -Vector3.UnitZ;
        var view = Matrix4x4.CreateLookAt(toSun, Vector3.Zero, up);

        var centre = Vector3.Transform(character.Root + Vector3.UnitY * AnchorHeight, view);
        float reach = 0f, nearest = float.MinValue, farthest = float.MaxValue;
        for (int i = 0; i < 8; i++)
        {
            var p = Vector3.Transform(Corner(character.Lo, character.Hi, i), view);
            reach = MathF.Max(reach, MathF.Max(MathF.Abs(p.X - centre.X), MathF.Abs(p.Y - centre.Y)));
            nearest = MathF.Max(nearest, p.Z);
            farthest = MathF.Min(farthest, p.Z);
        }

        float needed = MathF.Ceiling((reach + BoxMargin) / SizeStep) * SizeStep;
        float half = MathF.Max(needed, _halfSizes.GetValueOrDefault(character.Key));
        _halfSizes[character.Key] = half;

        float near = -(nearest + AheadDepth), far = -(farthest - BehindDepth);
        var proj = Matrix4x4.CreateOrthographicOffCenter(centre.X - half, centre.X + half, centre.Y - half, centre.Y + half, near, far)
            * ClipSpace.ZeroToOneDepthToGl;
        return (new ShadowPass.LightMatrices(view, proj, view * proj), half, far - near);
    }

    // Drops what is remembered of characters that have left the scene.
    public void Forget(List<Character> characters)
    {
        if (_halfSizes.Count <= characters.Count)
            return;
        var present = characters.Select(c => c.Key).ToHashSet();
        foreach (var gone in _halfSizes.Keys.Where(k => !present.Contains(k)).ToList())
            _halfSizes.Remove(gone);
    }

    // The box a character's map serves, a margin wider than its bounds.
    public static (Vector3 Lo, Vector3 Hi) Served(Character character) =>
        (character.Lo - new Vector3(2f * BoxMargin), character.Hi + new Vector3(2f * BoxMargin));
}
