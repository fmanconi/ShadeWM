// Pixelate.hlsl — la finestra si scompone in blocchi mosaico che si restringono e svaniscono (o si compattano in apertura).
// Output premoltiplicato per DirectComposition (AlphaMode.Premultiplied).

cbuffer Params : register(b0)
{
    float2 overlaySize;
    float2 windowOrigin;
    float2 windowSize;
    float  progress;
    float  time;
    float  cornerRadius;
    float  edgeWidth;
    float  flameReach;
    float  seed;
    float3 glowColor;
    float  hexScale;      // usato come densità verticale dei blocchi
    float2 clickOrigin;
    float  waveMix;
    float  _pad0;
};

Texture2D    tex   : register(t0);
Texture2D    bgTex : register(t1);
SamplerState samp  : register(s0);

struct VSOut { float4 pos : SV_Position; float2 uv : TEXCOORD0; };

float hash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float4 PSMain(VSOut i) : SV_Target
{
    float2 p   = i.uv * overlaySize;
    float2 wp  = p - windowOrigin;
    float2 uvw = wp / windowSize;
    float2 uvc = saturate(uvw);

    float2 q = abs(wp - windowSize * 0.5) - (windowSize * 0.5 - cornerRadius);
    float sdf = length(max(q, 0)) + min(max(q.x, q.y), 0) - cornerRadius;
    float inside = saturate(0.5 - sdf);

    float aspect = windowSize.x / max(windowSize.y, 1.0);
    float2 grid = float2(max(4.0, round(hexScale * aspect)), max(4.0, round(hexScale)));
    float2 cell = floor(uvc * grid);
    float2 cellLocal = frac(uvc * grid) - 0.5;
    float2 cellUv = (cell + 0.5) / grid;
    float rnd = hash21(cell + float2(seed * 0.13 + 7.1, 19.3));

    float2 asp = float2(aspect, 1.0);
    bool invertWave = clickOrigin.x < 0.0;
    float2 cO = float2(abs(clickOrigin.x), clickOrigin.y);
    float maxDist = max(max(length((float2(0, 0) - cO) * asp), length((float2(1, 0) - cO) * asp)),
                        max(length((float2(0, 1) - cO) * asp), length((float2(1, 1) - cO) * asp)));
    float dWave = length((cellUv - cO) * asp) / max(maxDist, 1e-4);
    if (invertWave) dWave = 1.0 - dWave;
    float d = saturate(lerp(rnd, dWave, waveMix) + (rnd - 0.5) * 0.06);

    float span = 0.48;
    float lp = saturate((progress - d * (1.0 - span)) / span);

    // campionamento mosaico progressivo
    float2 sampleUv = lerp(uvc, cellUv, smoothstep(0.05, 0.35, lp));
    float4 src = tex.SampleLevel(samp, sampleUv, 0);

    float halfSize = lerp(0.52, 0.18, smoothstep(0.18, 0.95, lp));
    float boxDist = max(abs(cellLocal.x), abs(cellLocal.y));
    float mask = (1.0 - smoothstep(halfSize - 0.03, halfSize, boxDist)) * inside;

    bool neutral = dot(glowColor, glowColor) < 0.01;
    float colorMix = smoothstep(0.25, 0.65, lp);
    float3 tint = glowColor * (0.32 + 0.18 * rnd);
    float3 col = neutral ? src.rgb : lerp(src.rgb, tint, colorMix * 0.78);
    float rim = mask * smoothstep(halfSize - 0.09, halfSize - 0.02, boxDist);
    col = lerp(col, neutral ? float3(0.35, 0.35, 0.35) : glowColor * 0.7, rim * smoothstep(0.05, 0.3, lp) * 0.45);

    float a = src.a * (1.0 - smoothstep(0.30, 1.0, lp)) * mask;
    float3 rgb = col * a;

    if (neutral)
    {
        float4 bg = bgTex.SampleLevel(samp, uvc, 0);
        rgb += bg.rgb * bg.a * (1.0 - a);
        a = saturate(a + bg.a * (1.0 - a));
    }

    return float4(saturate(rgb), a);
}
