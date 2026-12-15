// Glitch.hlsl — la finestra si guasta come un segnale video: bande che scivolano, canali RGB separati,
// blocchi che saltano, righe di scansione; poi si spegne come un vecchio televisore (si schiaccia in una riga
// luminosa e la riga si chiude al centro). Ha preso il posto di Burn ("Carta che brucia") il 14/12/2026.
// progress: 0 = finestra intatta, 1 = sparita. L'apertura è la stessa animazione al contrario.
// Output premoltiplicato (swap chain di composizione, AlphaMode.Premultiplied).

cbuffer Params : register(b0)
{
    float2 overlaySize;   // dimensione dell'overlay in pixel
    float2 windowOrigin;  // angolo in alto a sinistra della finestra dentro l'overlay
    float2 windowSize;    // dimensione della finestra in pixel
    float  progress;
    float  time;          // secondi
    float  cornerRadius;  // pixel
    float  edgeWidth;     // (non usato)
    float  flameReach;    // margine dell'overlay attorno alla finestra: fin dove possono scivolare le bande
    float  seed;          // cambia il guasto a ogni animazione
    // --- sotto: condivisi con gli altri shader, il cbuffer deve restare identico (80 byte) ---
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

// Vertex shader condiviso da tutti gli effetti (lo compila GpuContext da questo file).
VSOut VSMain(uint id : SV_VertexID)
{
    VSOut o;
    float2 uv = float2((id << 1) & 2, id & 2);
    o.pos = float4(uv * float2(2, -2) + float2(-1, 1), 0, 1);
    o.uv = uv;
    return o;
}

float hash21(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

// Un punto della foto, in pixel dentro la finestra; fuori dagli angoli arrotondati è trasparente.
// Ritorna colore premoltiplicato.
float4 Photo(float2 wp)
{
    float2 q = abs(wp - windowSize * 0.5) - (windowSize * 0.5 - cornerRadius);
    float sdf = length(max(q, 0)) + min(max(q.x, q.y), 0) - cornerRadius;
    float inside = saturate(0.5 - sdf);
    float4 c = tex.SampleLevel(samp, saturate(wp / windowSize), 0);
    float a = c.a * inside;
    return float4(c.rgb * a, a);
}

float4 PSMain(VSOut i) : SV_Target
{
    float2 p  = i.uv * overlaySize;
    float2 wp = p - windowOrigin;
    float2 center = windowSize * 0.5;

    // ---- spegnimento: prima si schiaccia in verticale, poi la riga si chiude in orizzontale ----
    float squash = smoothstep(0.58, 0.86, progress);
    float close  = smoothstep(0.84, 1.0, progress);
    float sy = max(1.0 - squash, 2.0 / max(windowSize.y, 1.0));   // la riga resta alta almeno 2 pixel
    float sx = 1.0 - close;
    if (sx <= 0.0005) return 0;
    float2 rel = wp - center;
    float2 sp = center + float2(rel.x / sx, rel.y / sy);          // il punto della finestra intera che finisce qui

    // ---- intensità del guasto: sale subito, tremola a scatti ----
    float step24 = floor(time * 24.0);                            // il guasto cambia 24 volte al secondo
    float step12 = floor(time * 12.0);
    float g = smoothstep(0.0, 0.45, progress);
    g *= lerp(0.55, 1.0, hash21(float2(step24, seed)));

    // ---- bande orizzontali che scivolano di lato ----
    float bandH = lerp(5.0, 46.0, hash21(float2(step12, seed * 1.7)));
    float band = floor(sp.y / bandH);
    float rb = hash21(float2(band, step24) + seed);
    float active = step(rb, g * 0.55);
    float maxShift = min(flameReach * 0.9, windowSize.x * 0.25);
    float shift = (hash21(float2(band * 3.1, step24 + 7.0) + seed) - 0.5) * 2.0 * maxShift * g * active;
    // un tremolio fine su tutte le righe
    shift += (hash21(float2(floor(sp.y / 2.0), step24 + 3.0)) - 0.5) * 3.0 * g;
    sp.x += shift;

    // ---- canali separati: rosso da una parte, blu dall'altra ----
    float split = (2.0 + 10.0 * g + 14.0 * active * g) * (hash21(float2(step24, 5.0 + seed)) < 0.5 ? 1.0 : -1.0);
    float4 cR = Photo(sp + float2(split, 0));
    float4 cG = Photo(sp);
    float4 cB = Photo(sp - float2(split, 0));
    float a = max(cG.a, max(cR.a, cB.a));
    float3 rgb = float3(cR.r, cG.g, cB.b);

    bool neutral = dot(glowColor, glowColor) < 0.01;

    // ---- blocchi: alcuni saltano, altri diventano rettangoli di colore pieno ----
    float2 blk = floor(sp / float2(56.0, 18.0));
    float hb = hash21(blk + float2(step12 * 1.37, seed));
    float drop = pow(g, 1.6) * 0.30;
    bool inWin = all(sp >= 0.0) && all(sp <= windowSize);
    if (hb < drop) { rgb = 0; a = 0; }
    else if (hb < drop + 0.06 * g && inWin)
    {
        float3 colA = neutral ? float3(0.75, 0.75, 0.75) : saturate(glowColor * 1.15);
        float3 colB = neutral ? float3(0.40, 0.40, 0.40) : glowColor * 0.55;
        float3 fill = hash21(blk + step12) < 0.5 ? colA : colB;
        float fa = 0.85;
        rgb = lerp(rgb, fill * fa, 0.9);
        a = lerp(a, fa, 0.9);
    }

    // ---- righe di scansione e grana ----
    float scan = fmod(floor(p.y), 2.0) < 1.0 ? 1.0 : 1.0 - 0.28 * g;
    rgb *= scan;
    float grain = (hash21(p + frac(time * 37.0) * 311.0) - 0.5) * 0.18 * g;
    rgb = max(rgb + grain * a, 0.0);

    // ---- mentre si schiaccia, la riga diventa luminosa nel colore della palette ----
    float glow = squash * squash;
    float3 lineCol = neutral ? float3(0.85, 0.85, 0.85) : lerp(glowColor, float3(1.0, 1.0, 1.0), 0.45);
    float3 haloCol = neutral ? float3(0.65, 0.65, 0.65) : glowColor;
    rgb = lerp(rgb, a * lineCol, glow * 0.85);
    rgb *= 1.0 + glow * 1.5;
    // alone sopra e sotto la riga
    float halo = exp(-abs(rel.y) / (6.0 + 30.0 * (1.0 - squash))) * glow * sx
               * step(abs(rel.x), center.x * sx);
    rgb += haloCol * halo * 0.6 * (1.0 - a);
    a = saturate(a + halo * 0.6 * (1.0 - a));

    if (neutral)
    {
        float2 uvc = saturate(p - windowOrigin) / max(windowSize, 1.0);
        float4 bg = bgTex.SampleLevel(samp, saturate((p - windowOrigin) / windowSize), 0);
        rgb += bg.rgb * bg.a * (1.0 - a);
        a = saturate(a + bg.a * (1.0 - a));
    }

    return saturate(float4(rgb, a));
}
