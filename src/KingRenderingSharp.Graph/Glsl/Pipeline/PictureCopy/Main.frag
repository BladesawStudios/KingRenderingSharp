#version 450 core
uniform sampler2D t;
uniform sampler2D tDepth;
uniform int uCutSky;
out vec4 fragColor;

// The source's first row is the bottom of the image and the target's is the top.
vec4 picture(ivec2 at) { return texelFetch(t, ivec2(at.x, textureSize(t, 0).y - 1 - at.y), 0); }

// The depth is in the game's orientation, top row first like the target, and may be several samples to a pixel.
bool drawn(ivec2 at) {
    int samples = textureSize(tDepth, 0).x / textureSize(t, 0).x;
    for (int j = 0; j < samples; j++)
        for (int i = 0; i < samples; i++)
            if (texelFetch(tDepth, at * samples + ivec2(i, j), 0).r < 1.0)
                return true;
    return false;
}

// A pixel is the model's where it has depth, or where it differs from the flat sky as the first corner without the model shows it.
float coverage(ivec2 at, vec3 color) {
    if (drawn(at))
        return 1.0;
    ivec2 last = textureSize(t, 0) - 1;
    ivec2 corners[4] = ivec2[](ivec2(0), ivec2(last.x, 0), ivec2(0, last.y), last);
    for (int c = 0; c < 4; c++)
        if (!drawn(corners[c]))
            return any(greaterThan(abs(color - picture(corners[c]).rgb), vec3(3.5 / 255.0))) ? 1.0 : 0.0;
    return 0.0;
}

void main() {
    ivec2 at = ivec2(gl_FragCoord.xy);
    vec4 color = picture(at);
    if (uCutSky != 0)
        color.a = coverage(at, color.rgb);
    fragColor = color;
}
