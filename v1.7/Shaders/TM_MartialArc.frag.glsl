#version 450

layout(location = 0) in vec2 vGround;
layout(location = 1) in vec4 vColor;
layout(location = 2) in vec2 vUv;
layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms {
    vec4 _Arc;     // @default = vec4(0.0, 0.0, 1.8, 0.0)
    vec4 _Style;   // @default = vec4(2.0, 2.4, 0.25, 5.0)
    vec4 _Primary; // @default = vec4(0.95, 0.76, 0.42, 1.0)
    vec4 _Glow;    // @default = vec4(1.0, 0.92, 0.72, 1.0)
} u;

layout(set = 2, binding = 1) uniform sampler2D _FlowAtlas; // @default = black

float bell(float x, float w) { float q = x / max(w, 0.001); return exp(-q * q); }

float hash2(vec2 x) {
    vec3 q = fract(x.xyx * vec3(0.1031, 0.1030, 0.0973));
    q += dot(q, q.yzx + 33.33);
    return fract((q.x + q.y) * q.z);
}

float noise2(vec2 p) {
    vec2 i = floor(p), v = fract(p);
    v = v * v * (3.0 - 2.0 * v);
    return mix(mix(hash2(i), hash2(i + vec2(1.0, 0.0)), v.x),
               mix(hash2(i + vec2(0.0, 1.0)), hash2(i + vec2(1.0, 1.0)), v.x), v.y);
}

vec3 sampleAtlasTile(float frame, vec2 uv) {
    vec2 ij = vec2(mod(frame, 8.0), floor(frame / 8.0));
    return texture(_FlowAtlas, (ij + clamp(uv, 0.004, 0.996)) * 0.125).rgb;
}

void main() {
    vec2 p = vGround - u._Arc.xy;
    float radius = max(0.55, u._Arc.z);
    float aimRad = u._Arc.w;

    float tier = u._Style.x;
    float arcSpan = u._Style.y; // radians (e.g. 2.4 for crescent cleave, >=6.0 for 360 blade spin / whirlwind)
    float life = clamp(u._Style.z, 0.0, 1.0);
    float seed = u._Style.w;

    vec3 prim = u._Primary.rgb;
    vec3 glow = u._Glow.rgb;
    vec3 pearl = mix(glow, vec3(1.0, 0.98, 0.95), 0.78);

    float d = length(p);
    if (d > radius * 1.48 || d < radius * 0.06) discard;

    // Rotate into local aim frame (+X = aim direction)
    float ca = cos(-aimRad), sa = sin(-aimRad);
    vec2 lp = vec2(p.x * ca - p.y * sa, p.x * sa + p.y * ca);
    float ang = atan(lp.y, lp.x); // -pi..pi around aim

    bool fullSpin = arcSpan >= 5.9;
    float sweepCenter = fullSpin ? 0.0 : mix(-arcSpan * 0.36, arcSpan * 0.36, smoothstep(0.0, 0.55, life));
    float halfSpan = arcSpan * 0.5;

    float angMask;
    float trailProgress; // 1 at leading blade edge, 0 at trailing wake
    if (fullSpin) {
        float spinPhase = fract((ang / 6.2831853) - life * 2.2 + seed * 0.13);
        angMask = 0.38 + 0.62 * pow(spinPhase, 1.4);
        trailProgress = spinPhase;
    } else {
        float relAng = ang - sweepCenter;
        angMask = 1.0 - smoothstep(halfSpan * 0.72, halfSpan * 1.05, abs(relAng));
        trailProgress = clamp((relAng + halfSpan) / max(0.1, arcSpan), 0.0, 1.0);
    }

    float fade = (1.0 - smoothstep(0.52, 1.0, life)) * u._Primary.a;
    if (angMask <= 0.004 || fade <= 0.004) discard;

    // Eccentric crescent offset: thin razor tips, wide belly at leading edge
    float curR = radius * (0.62 + 0.40 * (1.0 - pow(1.0 - smoothstep(0.0, 0.42, life), 2.2)));
    float belly = fullSpin ? 1.0 : cos(clamp((ang - sweepCenter) / max(0.2, halfSpan), -1.0, 1.0) * 1.42);
    float bladeW = max(0.09, radius * 0.19 * (0.35 + 0.65 * max(0.0, belly)));
    float edgeDist = d - curR;

    vec3 light = vec3(0.0);
    float umbra = 0.0;

    if (tier < 1.5) {
        // ENHANCED TIER: Clean anti-aliased glowing crescent slash + forged edge highlight
        float bevel = bell(edgeDist, bladeW * 0.36);
        float wake = bell(edgeDist + bladeW * 0.55, bladeW * 1.10) * smoothstep(0.1, 1.0, trailProgress);
        light += angMask * (prim * (wake * 1.25 + bevel * 1.15) + pearl * bevel * 2.85 * (0.45 + 0.55 * trailProgress));
        umbra = angMask * bell(edgeDist + bladeW * 0.35, bladeW * 1.35) * 0.46;
    } else {
        // ULTRA TIER: Razor white-hot leading bevel + Navier-Stokes fluid shear wake + dark steel-umbra silhouette
        vec2 fUv = vec2(fract(ang * 0.65 + seed * 0.09 - life * 0.8), clamp((edgeDist + bladeW * 1.8) / (bladeW * 2.6), 0.01, 0.99));
        float fClock = mod(life * 32.0 + seed * 3.7, 64.0);
        vec3 dye = mix(sampleAtlasTile(floor(fClock), fUv), sampleAtlasTile(mod(floor(fClock) + 1.0, 64.0), fUv), fract(fClock));

        float grain = noise2(vec2(ang * 7.5 + seed, d * 4.2 - life * 9.0));
        float leadingEdge = bell(edgeDist - 0.03 * (grain - 0.5), bladeW * 0.26);
        float innerWake = smoothstep(bladeW * 0.25, -bladeW * 0.15, edgeDist) * bell(edgeDist + bladeW * 0.72, bladeW * 1.15);
        float shear = 0.45 + 1.35 * (dye.r * 0.7 + dye.b * 0.85);

        // Secondary inner sonic echo arc
        float echoEdge = bell(edgeDist + bladeW * 1.45, bladeW * 0.22) * (0.4 + 0.6 * dye.g);

        light += angMask * (
            prim * innerWake * shear * 1.55
            + glow * (innerWake * dye.b * 1.85 + echoEdge * 1.35)
            + pearl * leadingEdge * (2.6 + 1.8 * trailProgress)
        );

        // Micro-sparks peeling off the razor arc
        float sparks = smoothstep(0.80, 0.95, noise2(vec2(ang * 19.0 - life * 14.0, d * 9.5 + seed)));
        light += pearl * sparks * innerWake * angMask * 2.2;

        umbra = angMask * max(bell(edgeDist + bladeW * 0.55, bladeW * 1.55) * 0.74, leadingEdge * 0.65);
    }

    light *= fade;
    umbra *= fade;

    vec3 mapped = 1.0 - exp(-light);
    float alpha = clamp(max(max(mapped.r, max(mapped.g, mapped.b)), umbra * 0.80), 0.0, 1.0);
    if (alpha <= 0.004) discard;

    vec3 steelDark = prim * 0.05 + vec3(0.018, 0.016, 0.026);
    vec3 rgb = (mapped + steelDark * umbra * (1.0 - mapped)) / max(alpha, 0.001);
    outColor = vec4(clamp(rgb, 0.0, 1.0), alpha);
}
