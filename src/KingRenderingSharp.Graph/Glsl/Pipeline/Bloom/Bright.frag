#version 450 core
uniform sampler2D t; uniform vec3 uBalance; uniform float uThreshold, uWidth, uClamp;
in vec2 vUV; out vec4 fragColor;
void main() {
    // agl's bloom mask: a colour ramps in over uWidth above the threshold, then keeps all of itself up to the clamp.
    vec3 c = min(texture(t, vUV).rgb, 10000.0);
    float lum = max(dot(c, uBalance), 1e-5);
    float ramp = clamp((lum - uThreshold) / uWidth, 0.0, 1.0);
    fragColor = vec4(c * min(uClamp / lum, 1.0) * ramp, 1.0);
}
