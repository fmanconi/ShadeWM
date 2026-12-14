// ShadeWM Hexagon GLSL shader for GNOME Shell (Cogl/Clutter ShaderEffect)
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

vec4 hexCoords(vec2 uv) {
    vec2 r = vec2(1.0, 1.7320508);
    vec2 h = r * 0.5;
    vec2 a = mod(uv, r) - h;
    vec2 b = mod(uv - h, r) - h;
    vec2 gv = dot(a, a) < dot(b, b) ? a : b;
    vec2 id = uv - gv;
    return vec4(gv, id);
}

float hexDist(vec2 p) {
    p = abs(p);
    float c = dot(p, normalize(vec2(1.0, 1.7320508)));
    return max(c, p.x);
}

void main() {
    vec2 uvc = clamp(cogl_tex_coord_in[0].xy, 0.0, 1.0);
    float aspect = winSize.x / max(winSize.y, 1.0);

    vec2 scaled = vec2(uvc.x * aspect, uvc.y) * hexScale;
    vec4 hc = hexCoords(scaled);
    vec2 gv = hc.xy;
    vec2 id = hc.zw;

    vec2 cellKey = vec2(floor(id.x * 2.0 + 0.5), floor(id.y / 0.8660254 + 0.5));
    float rnd = hash21(cellKey + vec2(17.3, 9.1));
    vec2 cellUv = vec2(id.x / (hexScale * aspect), id.y / hexScale);

    vec2 asp = vec2(aspect, 1.0);
    bool invertWave = clickOrigin.x < 0.0;
    vec2 cO = vec2(abs(clickOrigin.x), clickOrigin.y);
    float maxDist = max(max(length((vec2(0.0, 0.0) - cO) * asp), length((vec2(1.0, 0.0) - cO) * asp)),
                        max(length((vec2(0.0, 1.0) - cO) * asp), length((vec2(1.0, 1.0) - cO) * asp)));
    float dWave = length((cellUv - cO) * asp) / max(maxDist, 1e-4);
    if (invertWave) dWave = 1.0 - dWave;
    float d = clamp(mix(rnd, dWave, waveMix) + (rnd - 0.5) * 0.045, 0.0, 1.0);

    float span = 0.52;
    float lp = clamp((progress - d * (1.0 - span)) / span, 0.0, 1.0);

    vec4 src = texture2D(tex, uvc);
    float hd = hexDist(gv);

    float sep = smoothstep(0.14, 0.34, lp);
    float shrink = smoothstep(0.34, 1.00, lp);
    float tileSize = mix(mix(0.520, 0.452, sep), 0.28, shrink);
    float tileMask = 1.0 - smoothstep(tileSize - 0.014, tileSize, hd);

    float colorMix = smoothstep(0.28, 0.62, lp);
    float cellAlpha = 1.0 - smoothstep(0.32, 1.00, lp);

    bool neutral  = dot(glowColor, glowColor) < 0.01;
    bool greenish = !neutral && glowColor.g >= glowColor.r && glowColor.g >= glowColor.b;
    bool reddish  = !neutral && glowColor.r > glowColor.g * 1.4 && glowColor.r > glowColor.b * 1.4;
    bool bluish   = !neutral && !greenish && !reddish && glowColor.b > glowColor.r * 1.25;
    float parity = mod(abs(cellKey.x + cellKey.y), 2.0);
    vec3 tileCol;
    if (neutral) {
        tileCol = src.rgb;
    } else if (greenish) {
        tileCol = mix(vec3(0.115, 0.255, 0.200), vec3(0.080, 0.185, 0.145), parity) * (0.85 + 0.26 * rnd);
    } else if (bluish) {
        tileCol = mix(vec3(0.085, 0.21, 0.42), vec3(0.06, 0.15, 0.32), parity) * (0.88 + 0.22 * rnd);
    } else if (reddish) {
        float darken = mix(1.0, 0.12, smoothstep(0.42, 1.00, lp));
        tileCol = mix(vec3(0.34, 0.075, 0.095), vec3(0.25, 0.05, 0.07), parity) * (0.90 + 0.18 * rnd) * darken;
    } else {
        tileCol = glowColor * 0.20 * (0.9 + 0.2 * rnd);
    }

    float centerShade = mix(1.06, 0.86, smoothstep(0.0, max(tileSize, 0.01), hd));
    vec3 inTile = neutral ? src.rgb : mix(src.rgb, tileCol * centerShade, colorMix);

    float gapAlpha = src.a * (1.0 - sep) * (1.0 - smoothstep(0.0, 0.35, lp));
    float tileA = src.a * cellAlpha;

    vec3 col = mix(src.rgb * 0.10, inTile, tileMask);
    float al = mix(gapAlpha, tileA, tileMask);
    cogl_color_out = vec4(col * al, al) * cogl_color_in.a;
}
