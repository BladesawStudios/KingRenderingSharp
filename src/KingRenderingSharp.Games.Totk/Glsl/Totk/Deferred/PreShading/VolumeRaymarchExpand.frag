#version 450 core
uniform sampler2D tex_march;
uniform vec2 uSize;  // the target being drawn
out vec4 fragColor;

void main()
{
    fragColor = vec4(textureLod(tex_march, gl_FragCoord.xy / uSize, 0.0).r);
}
