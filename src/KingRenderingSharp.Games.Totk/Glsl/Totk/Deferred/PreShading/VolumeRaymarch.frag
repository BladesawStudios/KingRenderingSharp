#version 450 core
uniform sampler2DArrayShadow tex_cascades;
uniform sampler2D tex_depth;  // normalized linear depth
uniform vec2 uSize;           // the mask being drawn
uniform float uNear;
uniform float uFar;
uniform vec2 uTanHalf;
uniform mat4 uViewToShadow[4];
uniform vec3 uSplits;
uniform int uCascades;
uniform vec4 uMarch;          // start and range in metres, what a lit step counts, what a shadowed one does
uniform int uSteps;
out vec4 fragColor;

// The count of sunlit steps from the start of the march to the surface, over the count of the whole march.
void main()
{
    vec2 uv = gl_FragCoord.xy / uSize;
    float z = texelFetch(tex_depth, ivec2(uv * vec2(textureSize(tex_depth, 0))), 0).r * (uFar - uNear) + uNear;
    vec3 ray = vec3((uv.x * 2.0 - 1.0) * uTanHalf.x, (1.0 - uv.y * 2.0) * uTanHalf.y, -1.0);
    int count = int(min(float(uSteps), abs(z - uMarch.x) / uMarch.y * float(uSteps)));
    float sum = 0.0;
    for (int i = 0; i < count; i++)
    {
        float depth = uMarch.x + uMarch.y * float(i) / float(uSteps - 1);
        int cascade = min(depth < uSplits.x ? 0 : depth < uSplits.y ? 1 : depth < uSplits.z ? 2 : 3, uCascades - 1);
        vec3 p = (uViewToShadow[cascade] * vec4(ray * depth, 1.0)).xyz;
        sum += mix(uMarch.w, uMarch.z, texture(tex_cascades, vec4(p.xy, float(cascade), p.z)));
    }
    fragColor = vec4(clamp(sum / float(uSteps - 1), 0.0, 1.0));
}
