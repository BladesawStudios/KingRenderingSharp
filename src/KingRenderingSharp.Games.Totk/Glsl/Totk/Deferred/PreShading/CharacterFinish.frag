#version 450 core
uniform sampler2D tex_depth;        // normalized linear depth at the frame's size
uniform sampler2D tex_depth_half;   // and at PreShadow's
uniform sampler2D tex_material_id;  // cTex_GBuffMaterialID
uniform sampler2D tex_gnrm;         // cTex_GBuffNormal, view space
uniform mat4 uViewInv;
uniform vec3 uSunWorld;             // direction toward the sun
uniform float uNear;
uniform float uFar;
uniform int uEdge;                  // 0 writes the terminator, 1 clears the toon edge beside the background
out vec4 fragColor;

vec3 decodeNormal(ivec2 pixel)
{
    vec4 g = texelFetch(tex_gnrm, pixel, 0);
    int zb = int(trunc(g.z * 255.0));
    float sx = ((zb & 2) != 0) ? 1.0 : -1.0;
    float sy = ((zb & 1) != 0) ? 1.0 : -1.0;
    float u2 = g.x * g.x + g.y * g.y;
    float zHalf = sqrt(max(0.0, 1.0 - u2));
    vec3 n = vec3(g.x * zHalf * sx * 2.0, g.y * zHalf * sy * 2.0, 1.0 - 2.0 * u2);
    float len2 = dot(n, n);
    return (len2 > 1e-6) ? n * inversesqrt(len2) : vec3(0.0, 0.0, 1.0);
}

// The visibility a character's surface may have at most: shaded once it faces away from the sun, whatever the shadow map says.
float terminator(ivec2 pixel)
{
    // Of the four pixels a texel covers, the farthest surface, as the half-resolution depth takes it.
    ivec2 first = pixel * 2;
    float far = -1.0;
    ivec2 chosen = first;
    for (int k = 0; k < 4; k++) {
        ivec2 candidate = first + ivec2(k & 1, k >> 1);
        float d = texelFetch(tex_depth, candidate, 0).r;
        if (d < 0.999 && d > far) { far = d; chosen = candidate; }
    }
    // Every pixel takes the derivative, so none returns ahead of it.
    float ndl = dot(normalize(mat3(uViewInv) * decodeNormal(chosen)), uSunWorld);
    float soft = clamp(fwidth(ndl) * 2.0, 0.004, 0.25);
    int id = int(texelFetch(tex_material_id, chosen, 0).r * 255.0 + 0.5);
    if (far < 0.0 || id < 8 || id > 13) return 1.0;
    // The resolves cut the shadow at 0.35 to 0.475: the value is laid out so that cut falls where N.L is zero, `soft` wide.
    return clamp(ndl / soft * 0.125 + 0.41, 0.0, 1.0);
}

// Whether the sky, or something much farther than the surface here, is within three texels.
bool besideBackground(ivec2 pixel)
{
    float range = uFar - uNear;
    float surface = texelFetch(tex_depth_half, pixel, 0).r * range + uNear;
    float limit = surface + max(0.12, surface * 0.03);
    ivec2 last = textureSize(tex_depth_half, 0) - 1;
    const ivec2 way[8] = ivec2[8](ivec2(1, 0), ivec2(-1, 0), ivec2(0, 1), ivec2(0, -1), ivec2(1, 1), ivec2(-1, 1), ivec2(1, -1), ivec2(-1, -1));
    for (int far = 1; far <= 3; far++)
        for (int k = 0; k < 8; k++) {
            float d = texelFetch(tex_depth_half, clamp(pixel + way[k] * far, ivec2(0), last), 0).r;
            if (d >= 0.999 || d * range + uNear > limit) return true;
        }
    return false;
}

void main()
{
    ivec2 pixel = ivec2(gl_FragCoord.xy);
    if (uEdge == 0) {
        fragColor = vec4(terminator(pixel));
        return;
    }
    if (!besideBackground(pixel)) discard;
    fragColor = vec4(1.0);
}
