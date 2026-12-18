#version 450 core
uniform sampler2DArray tex_light_prepass; // cTex_DeferredLightPrePass, the local lights at PreShadow's size: the game's cPreLight
uniform sampler2D tex_pass_id;            // the pass IDs at the frame's size, stored the way the frame is shown
uniform int uAllowed[64];                 // the character passes' IDs
uniform float uThreshold;                 // cSceneShadingInfo_mLightPrepassParam
out vec4 fragColor;

bool servesPixel(ivec2 pixel)
{
    int rows = textureSize(tex_pass_id, 0).y;
    int passId = int(texelFetch(tex_pass_id, ivec2(pixel.x, rows - 1 - pixel.y), 0).r * 255.0 + 0.5);
    return passId < 64 && uAllowed[passId] != 0;
}

// preshading_filter STEP=0: 1 where a local light outshines the threshold, else 0, which the blend multiplies into the toon edge term.
void main()
{
    ivec2 texel = ivec2(gl_FragCoord.xy);
    ivec2 corner = 2 * texel;
    if (!(servesPixel(corner) || servesPixel(corner + ivec2(1, 0)) || servesPixel(corner + ivec2(0, 1)) || servesPixel(corner + ivec2(1, 1))))
        discard;
    vec3 light = texelFetch(tex_light_prepass, ivec3(texel, 0), 0).rgb;
    float luminance = dot(light, vec3(0.2989, 0.5866, 0.1144));
    fragColor = vec4(0.0, 0.0, luminance > uThreshold ? 1.0 : 0.0, 0.0);
}
