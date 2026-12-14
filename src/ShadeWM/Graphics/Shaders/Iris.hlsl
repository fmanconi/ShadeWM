// Iris.hlsl — transizione radiale morbida ad anello/diaframma con bordo satinato.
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
    float  hexScale;
    float2 clickOrigin;
    float  waveMix;
    float  _pad0;
};

Texture2D    tex   : register(t0);
Texture2D    bgTex : register(t1);
SamplerState samp  : register(s0);

struct VSOut { float4 pos : SV_Position; float2 uv : TEXCOORD0; };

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
    float2 asp = float2(aspect, 1.0);
    bool invertWave = clickOrigin.x < 0.0;
    float2 cO = float2(abs(clickOrigin.x), clickOrigin.y);
    float maxDist = max(max(length((float2(0, 0) - cO) * asp), length((float2(1, 0) - cO) * asp)),
                        max(length((float2(0, 1) - cO) * asp), length((float2(1, 1) - cO) * asp)));
    float d = length((uvc - cO) * asp) / max(maxDist, 1e-4);
    if (invertWave) d = 1.0 - d;

    // fronte morbido radiale
    float edge = 0.16;
    float thresh = progress * (1.0 + edge) - edge * 0.5;
    float vis = smoothstep(thresh - edge * 0.5, thresh + edge * 0.5, d);

    float4 src = tex.SampleLevel(samp, uvc, 0);
    bool neutral = dot(glowColor, glowColor) < 0.01;

    float ring = exp(-abs(d - thresh) * 24.0) * sin(saturate(progress) * 3.14159265);
    float3 ringCol = neutral ? float3(0.45, 0.45, 0.45) : glowColor * 0.65;
    float3 col = lerp(src.rgb, ringCol, ring * 0.35);

    float a = src.a * vis * inside;
    float3 rgb = col * a + ringCol * ring * 0.12 * inside;
    a = saturate(a + ring * 0.10 * inside);

    if (neutral)
    {
        float4 bg = bgTex.SampleLevel(samp, uvc, 0);
        rgb += bg.rgb * bg.a * (1.0 - a);
        a = saturate(a + bg.a * (1.0 - a));
    }

    return float4(saturate(rgb), a);
}
