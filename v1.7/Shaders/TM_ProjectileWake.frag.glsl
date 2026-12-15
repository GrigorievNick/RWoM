#version 450

layout(location = 0) in vec2 vGround;
layout(location = 1) in vec4 vColor;
layout(location = 2) in vec2 vUv;
layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms {
    vec4 _Ends;    // @default = vec4(0.0, 0.0, 3.0, 0.0)
    vec4 _Style;   // @default = vec4(2.0, 1.0, 1.0, 7.0)
    vec4 _Primary; // @default = vec4(1.0, 0.55, 0.18, 1.0)
    vec4 _Glow;    // @default = vec4(1.0, 0.88, 0.60, 1.0)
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
    vec2 tail = u._Ends.xy;
    vec2 head = u._Ends.zw;
    float tier = u._Style.x;
    float widthScale = max(0.25, u._Style.y);
    float time = u._Style.z;
    float seed = u._Style.w;

    vec3 prim = u._Primary.rgb;
    vec3 glow = u._Glow.rgb;
    vec3 pearl = mix(glow, vec3(1.0, 0.98, 0.93), 0.72);

    vec2 axis = head - tail;
    float span = max(length(axis), 0.05);
    axis /= span;

    vec2 d = vGround - tail;
    float x = dot(d, axis);
    float y = dot(d, vec2(-axis.y, axis.x));

    float along = clamp(x / span, -0.15, 1.35);
    if (along < -0.10 || along > 1.32 || abs(y) > 1.85 * widthScale) discard;

    float taper = smoothstep(-0.05, 0.92, along) * (1.0 - smoothstep(1.0, 1.24, along));
    float w = (0.06 + 0.18 * pow(clamp(along, 0.0, 1.0), 0.75)) * widthScale;

    vec3 light = vec3(0.0);
    float umbra = 0.0;

    if (tier < 1.5) {
        // ENHANCED TIER: Crisp comet head + smooth anti-aliased wake ribbon
        float ribbon = bell(y, w * 1.25) * taper;
        float core = bell(y, w * 0.48) * taper;
        float rHead = length((vGround - head) / widthScale);
        light += prim * (ribbon * 1.15 + bell(rHead, 0.58) * 1.10)
               + pearl * (core * 1.85 + bell(rHead, 0.22) * 2.8);
        umbra = max(ribbon * 0.32, bell(rHead, 0.72) * 0.36);
    } else {
        // ULTRA TIER: Helical slipstream + Navier-Stokes turbulent wake + bright spearhead & umbra contrast
        float run = (span - x) * 1.45 + time * 11.5;
        float wave = 0.065 * widthScale * (1.0 - clamp(along, 0.0, 1.0)) * sin(run * 1.8 + seed);
        float hy = y - wave;

        vec2 fUv = vec2(fract(run * 0.16 + seed * 0.11), clamp(hy / (w * 3.4) + 0.5, 0.01, 0.99));
        float fClock = mod(time * 24.0 + seed, 64.0);
        vec3 dye = mix(sampleAtlasTile(floor(fClock), fUv), sampleAtlasTile(mod(floor(fClock) + 1.0, 64.0), fUv), fract(fClock));

        float strandA = bell(hy - w * 0.85 * sin(run * 2.3 + seed), w * 0.38);
        float strandB = bell(hy + w * 0.85 * sin(run * 2.3 + seed + 1.57), w * 0.38);
        float turb = 0.55 + 0.95 * (dye.r + 0.65 * dye.b);

        light += taper * (prim * bell(hy, w * 1.55) * turb * 1.25
               + glow * (strandA + strandB) * 1.45
               + pearl * bell(hy, w * 0.42) * 2.75);

        // Incandescent spearhead corona
        vec2 hp = (vGround - head) / widthScale;
        float hr = length(hp);
        float bowShock = bell(hr - 0.32, 0.10) * smoothstep(-0.25, 0.35, dot(hp, axis));
        light += prim * bell(hr, 0.68) * 1.25 + glow * bowShock * 2.1 + pearl * bell(hr, 0.23) * 3.85;

        // Trailing ember pinpricks
        float nSpark = noise2(vec2(run * 3.2, hy * 8.5 + seed));
        light += pearl * smoothstep(0.76, 0.93, nSpark) * bell(hy, w * 1.9) * taper * 1.9;

        umbra = max(taper * bell(hy, w * 2.3) * 0.58, bell(hr, 0.88) * 0.66);
    }

    light *= u._Primary.a;
    umbra *= min(1.0, u._Primary.a);

    vec3 mapped = 1.0 - exp(-light);
    float alpha = clamp(max(max(mapped.r, max(mapped.g, mapped.b)), umbra * 0.75), 0.0, 1.0);
    if (alpha <= 0.004) discard;

    vec3 dark = prim * 0.05 + vec3(0.016, 0.012, 0.026);
    vec3 rgb = (mapped + dark * umbra * (1.0 - mapped)) / max(alpha, 0.001);
    outColor = vec4(clamp(rgb, 0.0, 1.0), alpha);
}
