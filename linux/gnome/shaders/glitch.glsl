// ShadeWM Glitch GLSL shader for GNOME Shell
uniform sampler2D tex;
uniform float progress;
uniform float time;
uniform vec2 winSize;
uniform vec3 glowColor;
uniform float hexScale;
uniform vec2 clickOrigin;
uniform float waveMix;

float hash21(vec2 p) {
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}

void main() {
    vec2 uvc = clamp(cogl_tex_coord_in[0].xy, 0.0, 1.0);
    float g = smoothstep(0.0, 0.35, progress);
    float squash = smoothstep(0.58, 0.94, progress);
    float shut = smoothstep(0.86, 1.0, progress);

    float sy = 1.0 / max(1.0 - squash * 0.985, 0.012);
    float sx = 1.0 / max(1.0 - shut * 0.98, 0.015);
    vec2 rel = uvc - 0.5;
    vec2 sp = vec2(rel.x * sx, rel.y * sy) + 0.5;

    float step24 = floor(time * 24.0);
    float band = floor(sp.y * winSize.y / 22.0);
    float rnd = hash21(vec2(band, step24));
    float active = step(0.82 - 0.45 * g, rnd);
    float shift = (hash21(vec2(band + 19.0, step24)) - 0.5) * 0.14 * g * active;
    sp.x += shift;

    float split = (0.004 + 0.012 * g) * (hash21(vec2(step24, 5.0)) < 0.5 ? 1.0 : -1.0);
    vec4 cR = (sp.x >= 0.0 && sp.x <= 1.0 && sp.y >= 0.0 && sp.y <= 1.0) ? texture2D(tex, clamp(sp + vec2(split, 0.0), 0.0, 1.0)) : vec4(0.0);
    vec4 cG = (sp.x >= 0.0 && sp.x <= 1.0 && sp.y >= 0.0 && sp.y <= 1.0) ? texture2D(tex, clamp(sp, 0.0, 1.0)) : vec4(0.0);
    vec4 cB = (sp.x >= 0.0 && sp.x <= 1.0 && sp.y >= 0.0 && sp.y <= 1.0) ? texture2D(tex, clamp(sp - vec2(split, 0.0), 0.0, 1.0)) : vec4(0.0);

    float a = max(cG.a, max(cR.a, cB.a));
    vec3 rgb = vec3(cR.r, cG.g, cB.b);
    float scan = mod(floor(uvc.y * winSize.y), 2.0) < 1.0 ? 1.0 : 1.0 - 0.25 * g;
    rgb *= scan;

    float glow = squash * squash;
    rgb = mix(rgb, vec3(0.85, 0.95, 1.0) * a, glow * 0.8);
    cogl_color_out = vec4(clamp(rgb * a, 0.0, 1.0), a) * cogl_color_in.a;
}
