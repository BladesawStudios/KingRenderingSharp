#version 450 core
uniform sampler2D tex_src;
uniform vec2 uStep;
in vec2 vUV; out vec4 fragColor;

void main() {
    // Nintendo agl_preshading_filter (STEP1/STEP2): 3-tap bilinear Gaussian with weights [6, 5, 6] / 17 and no depth test.
    fragColor = texture(tex_src, vUV) * 0.294117659
        + (texture(tex_src, vUV - uStep) + texture(tex_src, vUV + uStep)) * 0.3529412;
}
