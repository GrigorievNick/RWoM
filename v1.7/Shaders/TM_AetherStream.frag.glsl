#version 450

layout(location = 0) in vec2 vGround;
layout(location = 1) in vec4 vColor;
layout(location = 2) in vec2 vUv;
layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms {
    vec4 _StreamParams; // @default = vec4(0.0, 2.0, 1.0, 0.0)
} u;

layout(set = 2, binding = 1) uniform sampler2D _RibbonTex; // @default = white
layout(set = 2, binding = 2) uniform sampler2D _FlowAtlas; // @default = black

float bell(float x, float w) { float q = x / max(w, 0.001); return exp(-q * q); }

vec3 sampleFlowTile(float frame, vec2 uv) {
    vec2 ij = vec2(mod(frame, 8.0), floor(frame / 8.0));
    return texture(_FlowAtlas, (ij + clamp(uv, 0.004, 0.996)) * 0.125).rgb;
}

void main() {
    float time = u._StreamParams.x;
    float tier = u._StreamParams.y; // 1 = Enhanced, 2 = Ultra
    float opacity = u._StreamParams.z;

    // Sample the 10-band ribbon palette (vUv.x = 0..1 tail->head, vUv.y = band V range)
    // With flipTextureST=false, SetPixels32 row y is at 1.0 - vUv.y
    vec4 bandSample = texture(_RibbonTex, vec2(vUv.x, 1.0 - vUv.y));
    vec3 baseRgb = bandSample.rgb;

    // Local cross-ribbon coordinate (-1..+1 across width) encoded in vColor.g
    float ny = vColor.g * 2.0 - 1.0;
    float fade = vColor.a;
    float along = clamp(vUv.x, 0.0, 1.0);

    float env = smoothstep(0.0, 0.16, along) * (1.0 - smoothstep(0.86, 1.0, along)) * fade;
    if (env <= 0.004) discard;

    vec3 hotCore = mix(baseRgb, vec3(1.0, 0.98, 0.94), 0.62);
    vec3 light = vec3(0.0);
    float umbra = 0.0;

    if (tier < 1.5) {
        // ENHANCED: Anti-aliased luminous spine + traveling directional energy pulse
        float body = bell(ny, 0.62);
        float spine = bell(ny, 0.25);
        float pulse = 0.80 + 0.30 * sin(along * 9.0 - time * 7.5 + vColor.b * 6.283);
        light = (baseRgb * body * 1.35 * pulse + hotCore * spine * 1.65) * env;
        umbra = bell(ny, 0.90) * env * 0.42;
    } else {
        // ULTRA: Helical plasma threads + Navier-Stokes shimmer + incandescent lance tip + dark umbra rim
        float phase = vColor.b * 6.28318;
        float helixA = bell(ny - 0.38 * sin(along * 11.0 - time * 9.0 + phase), 0.24);
        float helixB = bell(ny + 0.38 * sin(along * 11.0 - time * 9.0 + phase), 0.24);
        float spine = bell(ny, 0.22);
        float headBoost = bell(along - 0.80, 0.13);

        vec2 fUv = vec2(fract(along * 0.85 - time * 0.55 + vColor.b), clamp(ny * 0.45 + 0.5, 0.02, 0.98));
        float fClock = mod(time * 20.0 + vColor.b * 31.0, 64.0);
        vec3 dye = mix(sampleFlowTile(floor(fClock), fUv), sampleFlowTile(mod(floor(fClock) + 1.0, 64.0), fUv), fract(fClock));

        float turb = 0.72 + 0.75 * (dye.r * 0.6 + dye.b * 0.8);
        light = (baseRgb * (bell(ny, 0.68) * turb * 1.30 + (helixA + helixB) * 0.85)
              + hotCore * (spine * 1.95 + headBoost * 1.65 * bell(ny, 0.45))) * env;
        umbra = bell(ny, 0.96) * env * 0.62;
    }

    light *= opacity;
    umbra *= opacity;

    vec3 mapped = 1.0 - exp(-light);
    float alpha = clamp(max(max(mapped.r, max(mapped.g, mapped.b)), umbra * 0.78), 0.0, 1.0);
    if (alpha <= 0.004) discard;

    vec3 darkRim = baseRgb * 0.12 + vec3(0.015, 0.018, 0.032);
    vec3 rgb = (mapped + darkRim * umbra * (1.0 - mapped)) / max(alpha, 0.001);
    outColor = vec4(clamp(rgb, 0.0, 1.0), alpha);
}
