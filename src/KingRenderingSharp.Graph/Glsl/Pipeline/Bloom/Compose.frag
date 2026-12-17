#version 450 core
uniform sampler2D uFine; uniform sampler2D uCoarse;
uniform vec3 uFineColor; uniform vec3 uCoarseColor;
in vec2 vUV; out vec4 fragColor;
void main() {
    fragColor = vec4(texture(uFine, vUV).rgb * uFineColor + texture(uCoarse, vUV).rgb * uCoarseColor, 1.0);
}
