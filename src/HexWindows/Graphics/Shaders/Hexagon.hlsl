// Hexagon.hlsl — la finestra si dissolve in tessere esagonali, con bordo neon (stile Burn My Windows, "Hexagon").
// progress: 0 = finestra intatta, 1 = tutta dissolta. L'apertura è la stessa animazione al contrario.
// Output premoltiplicato (swap chain di composizione, AlphaMode.Premultiplied).
// Porting dello shader GLSL della demo "26_12_13 Demo transizioni esagoni".

cbuffer Params : register(b0)
{
    float2 overlaySize;   // dimensione dell'overlay in pixel
    float2 windowOrigin;  // angolo in alto a sinistra della finestra dentro l'overlay
    float2 windowSize;    // dimensione della finestra in pixel
    float  progress;
    float  time;          // secondi
    float  cornerRadius;  // pixel
    float  edgeWidth;     // (non usato)
    float  flameReach;    // (usato da Glitch)
    float  seed;          // (usato da Glitch)
    float3 glowColor;     // RGB 0..1
    float  hexScale;      // numero di esagoni in verticale
    float2 clickOrigin;   // UV 0..1 dentro la finestra da cui parte l'onda
    float  waveMix;       // 0 = ordine casuale, 1 = onda piena dal punto di clic
    float  _pad0;
};

Texture2D    tex   : register(t0);
Texture2D    bgTex : register(t1);
SamplerState samp  : register(s0);

struct VSOut { float4 pos : SV_Position; float2 uv : TEXCOORD0; };

VSOut VSMain(uint id : SV_VertexID)
{
    VSOut o;
    float2 uv = float2((id << 1) & 2, id & 2);
    o.pos = float4(uv * float2(2, -2) + float2(-1, 1), 0, 1);
    o.uv = uv;
    return o;
}

// mod() di GLSL: il resto ha sempre il segno del divisore (fmod no, con i negativi sbaglia)
float2 glslMod(float2 x, float2 y) { return x - y * floor(x / y); }

float hash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

// xy = posizione dentro la cella, zw = centro della cella (nello spazio della griglia)
float4 hexCoords(float2 uv)
{
    const float2 r = float2(1.0, 1.7320508);
    const float2 h = r * 0.5;
    float2 a = glslMod(uv, r) - h;
    float2 b = glslMod(uv - h, r) - h;
    float2 gv = dot(a, a) < dot(b, b) ? a : b;
    float2 id = uv - gv;
    return float4(gv, id);
}

// 0 al centro della cella, 0.5 sul bordo
float hexDist(float2 p)
{
    p = abs(p);
    float c = dot(p, normalize(float2(1.0, 1.7320508)));
    return max(c, p.x);
}

float4 PSMain(VSOut i) : SV_Target
{
    float2 p   = i.uv * overlaySize;
    float2 wp  = p - windowOrigin;
    float2 uvw = wp / windowSize;
    float2 uvc = saturate(uvw);

    // maschera della finestra con angoli arrotondati (distanza con segno in pixel)
    float2 q = abs(wp - windowSize * 0.5) - (windowSize * 0.5 - cornerRadius);
    float sdf = length(max(q, 0)) + min(max(q.x, q.y), 0) - cornerRadius;
    float inside = saturate(0.5 - sdf);

    // leggero alone appena fuori dai bordi: morbido per evitare sbalzi di luminosità
    float halo = exp(-max(sdf, 0.0) / 12.0) * 0.12 * sin(saturate(progress) * 3.14159265);
    halo *= (1.0 - inside);

    float aspect = windowSize.x / max(windowSize.y, 1.0);

    // ---- griglia esagonale, con le proporzioni della finestra ----
    float2 scaled = float2(uvc.x * aspect, uvc.y) * hexScale;
    float4 hc = hexCoords(scaled);
    float2 gv = hc.xy;
    float2 id = hc.zw;

    float2 cellKey = float2(floor(id.x * 2.0 + 0.5), floor(id.y / 0.8660254 + 0.5));
    float rnd = hash21(cellKey + float2(17.3, 9.1));

    float2 cellUv = float2(id.x / (hexScale * aspect), id.y / hexScale);

    // ---- onda spaziale: d in [0..1] dalla sorgente (se clickOrigin.x < 0 inverte: parte dal centro in Open 1→0) ----
    float2 asp = float2(aspect, 1.0);
    bool invertWave = clickOrigin.x < 0.0;
    float2 cO = float2(abs(clickOrigin.x), clickOrigin.y);
    float maxDist = max(max(length((float2(0, 0) - cO) * asp), length((float2(1, 0) - cO) * asp)),
                        max(length((float2(0, 1) - cO) * asp), length((float2(1, 1) - cO) * asp)));
    float dWave = length((cellUv - cO) * asp) / max(maxDist, 1e-4);
    if (invertWave) dWave = 1.0 - dWave;
    float d = saturate(lerp(rnd, dWave, waveMix) + (rnd - 0.5) * 0.045);

    // progresso locale lp in [0..1] per ogni singola cella
    float span = 0.52;
    float startT = d * (1.0 - span);
    float lp = saturate((progress - startT) / span);

    float4 src = tex.SampleLevel(samp, uvc, 0);
    float hd = hexDist(gv);                                       // 0 al centro, 0.5 sul bordo cella

    // ---- LAYER 1: divisione in esagoni e separazione delle celle ----
    // 0.00..0.18: compaiono le linee della griglia esagonale
    float splitGrid = smoothstep(0.00, 0.18, lp);
    // 0.14..0.34: le celle si separano aprendo lo spazio tra loro; poi si restringono dolcemente svanendo
    float sep = smoothstep(0.14, 0.34, lp);
    float shrink = smoothstep(0.34, 1.00, lp);
    float tileSize = lerp(lerp(0.520, 0.452, sep), 0.28, shrink);
    float tileMask = 1.0 - smoothstep(tileSize - 0.014, tileSize, hd);
    float rim = tileMask * smoothstep(tileSize - 0.068, tileSize - 0.016, hd);
    float splitLine = (1.0 - smoothstep(0.455, 0.485, 0.5 - hd + 0.455)) * splitGrid * (1.0 - sep);
    float borderLine = smoothstep(0.465, 0.495, hd) * splitGrid * (1.0 - sep);

    // ---- LAYER 2: transizione colore e transizione trasparenza (sfasate) ----
    // entrambi iniziano dopo la separazione (~0.28..0.32): il colore finisce prima (0.62), la trasparenza finisce alla fine (1.00)
    float colorMix = smoothstep(0.28, 0.62, lp);
    float cellAlpha = 1.0 - smoothstep(0.32, 1.00, lp);

    bool neutral  = dot(glowColor, glowColor) < 0.01;
    bool greenish = !neutral && glowColor.g >= glowColor.r && glowColor.g >= glowColor.b;
    bool reddish  = !neutral && glowColor.r > glowColor.g * 1.4 && glowColor.r > glowColor.b * 1.4;
    bool bluish   = !neutral && !greenish && !reddish && glowColor.b > glowColor.r * 1.25;
    float parity = fmod(abs(cellKey.x + cellKey.y), 2.0);
    float3 tileCol, rimCol, bloomCol;
    if (neutral)
    {
        // cambio focus: nessuna transizione verso colori, solo divisione e dissolvenza neutra
        tileCol = src.rgb;
        rimCol = float3(0.35, 0.35, 0.35);
        bloomCol = float3(0.0, 0.0, 0.0);
    }
    else if (greenish)
    {
        // apertura: verdi attenuati (Orbita B), senza picchi luminosi
        tileCol = lerp(float3(0.115, 0.255, 0.200), float3(0.080, 0.185, 0.145), parity) * (0.85 + 0.26 * rnd);
        rimCol = float3(0.38, 0.58, 0.49);
        bloomCol = float3(0.45, 0.56, 0.32);
    }
    else if (bluish)
    {
        // minimizzazione: blu attenuato, riposante
        tileCol = lerp(float3(0.085, 0.21, 0.42), float3(0.06, 0.15, 0.32), parity) * (0.88 + 0.22 * rnd);
        rimCol = glowColor * 0.62;
        bloomCol = glowColor * 0.48;
    }
    else if (reddish)
    {
        // chiusura: rosso sobrio che inscurisce progressivamente durante la transizione
        float darken = lerp(1.0, 0.12, smoothstep(0.42, 1.00, lp));
        tileCol = lerp(float3(0.34, 0.075, 0.095), float3(0.25, 0.05, 0.07), parity) * (0.90 + 0.18 * rnd) * darken;
        rimCol = glowColor * 0.58 * darken;
        bloomCol = glowColor * 0.42 * darken;
    }
    else
    {
        tileCol = glowColor * 0.20 * (0.9 + 0.2 * rnd);
        rimCol = glowColor * 0.60;
        bloomCol = glowColor * 0.45;
    }

    // colore della cella: finestra reale -> colore target -> (se rosso, sempre più scuro)
    float3 inTile = neutral ? src.rgb : lerp(src.rgb, tileCol, colorMix);
    float rimStrength = neutral ? (rim * 0.25 * splitGrid) : (rim * lerp(0.18, 0.55, colorMix) * splitGrid);
    inTile = lerp(inTile, rimCol, rimStrength);
    inTile = lerp(inTile, rimCol * 0.55, borderLine);

    // spazi tra gli esagoni: si aprono in trasparenza durante la separazione
    float gapAlpha = src.a * (1.0 - sep) * (1.0 - smoothstep(0.0, 0.35, lp));
    float tileA = src.a * cellAlpha;

    float3 col = lerp(src.rgb * 0.10, inTile, tileMask);
    float  al  = lerp(gapAlpha, tileA, tileMask) * inside;

    // bagliore molto discreto sul bordo delle tessere durante la transizione
    float rimGlow = neutral ? 0.0 : (exp(-max(hd - tileSize, 0.0) * 20.0) * sin(colorMix * 3.14159265) * cellAlpha * inside);
    float3 rgb = col * al + bloomCol * rimGlow * 0.18;
    float  a   = saturate(al + rimGlow * 0.14);

    // l'alone sta sotto: si vede solo dove la finestra non copre; in neutral (SwitchReveal) sotto c'è la vecchia finestra
    if (neutral)
    {
        float4 bg = bgTex.SampleLevel(samp, uvc, 0);
        rgb += bg.rgb * bg.a * (1.0 - a);
        a = saturate(a + bg.a * (1.0 - a));
    }
    else
    {
        rgb += glowColor * halo * (1.0 - a);
        a = saturate(a + halo * (1.0 - a));
    }

    return float4(saturate(rgb), a);
}
