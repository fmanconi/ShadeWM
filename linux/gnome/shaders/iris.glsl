// ShadeWM Iris GLSL shader for GNOME Shell
uniform sampler2D tex;
uniform float progress;
uniform float time;
uniform vec2 winSize;
uniform vec3 glowColor;
uniform float hexScale;
uniform vec2 clickOrigin;
uniform float waveMix;

void main() {
    vec2 uvc = clamp(cogl_tex_coord_in[0].xy, 0.0, 1.0);
    float aspect = winSize.x / max(winSize.y, 1.0);
    vec2 asp = vec2(aspect, 1.0);
    bool invertWave = clickOrigin.x < 0.0;
    vec2 cO = vec2(abs(clickOrigin.x), clickOrigin.y);
    float maxDist = max(max(length((vec2(0.0, 0.0) - cO) * asp), length((vec2(1.0, 0.0) - cO) * asp)),
                        max(length((vec2(0.0, 1.0) - cO) * asp), length((vec2(1.0, 1.0) - cO) * asp)));
    float d = length((uvc - cO) * asp) / max(maxDist, 1e-4);
    if (invertWave) d = 1.0 - d;

    float edge = 0.16;
    float thresh = progress * (1.0 + edge) - edge * 0.5;
    float vis = smoothstep(thresh - edge * 0.5, thresh + edge * 0.5, d);

    vec4 src = texture2D(tex, uvc);
    float ring = exp(-abs(d - thresh) * 24.0) * sin(clamp(progress, 0.0, 1.0) * 3.14159265);
    vec3 ringCol = glowColor * 0.65;
    vec3 col = mix(src.rgb, ringCol, ring * 0.35);
    float a = src.a * vis;
    cogl_color_out = vec4(col * a + ringCol * ring * 0.12, clamp(a + ring * 0.10, 0.0, 1.0)) * cogl_color_in.a;
}
