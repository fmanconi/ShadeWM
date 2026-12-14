// ShadeWM Pixelate GLSL shader for GNOME Shell
uniform sampler2D tex;
uniform float progress;
uniform float time;
uniform vec2 winSize;
uniform vec3 glowColor;
uniform float hexScale;
uniform vec2 clickOrigin;
uniform float waveMix;

float hash21(vec2 p) {
    p = fract(p * vec2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return fract(p.x * p.y);
}

void main() {
    vec2 uvc = clamp(cogl_tex_coord_in[0].xy, 0.0, 1.0);
    float aspect = winSize.x / max(winSize.y, 1.0);

    vec2 grid = vec2(max(4.0, floor(hexScale * aspect + 0.5)), max(4.0, floor(hexScale + 0.5)));
    vec2 cell = floor(uvc * grid);
    vec2 cellLocal = fract(uvc * grid) - 0.5;
    vec2 cellUv = (cell + 0.5) / grid;
    float rnd = hash21(cell + vec2(7.1, 19.3));

    vec2 asp = vec2(aspect, 1.0);
    bool invertWave = clickOrigin.x < 0.0;
    vec2 cO = vec2(abs(clickOrigin.x), clickOrigin.y);
    float maxDist = max(max(length((vec2(0.0, 0.0) - cO) * asp), length((vec2(1.0, 0.0) - cO) * asp)),
                        max(length((vec2(0.0, 1.0) - cO) * asp), length((vec2(1.0, 1.0) - cO) * asp)));
    float dWave = length((cellUv - cO) * asp) / max(maxDist, 1e-4);
    if (invertWave) dWave = 1.0 - dWave;
    float d = clamp(mix(rnd, dWave, waveMix) + (rnd - 0.5) * 0.06, 0.0, 1.0);

    float span = 0.48;
    float lp = clamp((progress - d * (1.0 - span)) / span, 0.0, 1.0);

    vec2 sampleUv = mix(uvc, cellUv, smoothstep(0.05, 0.35, lp));
    vec4 src = texture2D(tex, sampleUv);

    float halfSize = mix(0.52, 0.18, smoothstep(0.18, 0.95, lp));
    float boxDist = max(abs(cellLocal.x), abs(cellLocal.y));
    float mask = 1.0 - smoothstep(halfSize - 0.03, halfSize, boxDist);

    float colorMix = smoothstep(0.25, 0.65, lp);
    vec3 tint = glowColor * (0.32 + 0.18 * rnd);
    vec3 col = dot(glowColor, glowColor) < 0.01 ? src.rgb : mix(src.rgb, tint, colorMix * 0.78);
    float a = src.a * (1.0 - smoothstep(0.30, 1.0, lp)) * mask;
    cogl_color_out = vec4(col * a, a) * cogl_color_in.a;
}
