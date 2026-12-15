#version 450

layout(location = 0) in vec4 vInfo;
layout(location = 1) in vec3 vLife;
layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms {
    vec4 _Params;  // @default = vec4(0.0, 2.0, 1.0, 0.0)
    vec4 _Primary; // @default = vec4(1.0, 0.55, 0.18, 1.0)
    vec4 _Glow;    // @default = vec4(1.0, 0.85, 0.55, 1.0)
} u;

void main() {
    float f = vLife.x;
    if (f < 0.0 || f >= 1.0) {
        discard;
    }

    vec2 q = vInfo.xy;
    float kind = vInfo.z;
    float seed = vInfo.w;
    float fade = (1.0 - smoothstep(0.62, 1.0, f)) * u._Primary.a;
    vec3 prim = u._Primary.rgb;
    vec3 hot = mix(u._Glow.rgb, vec3(1.0, 0.97, 0.92), 0.55);

    if (kind > 1.5) {
        // Branching electric / arcane arc fork
        float x = abs(q.x);
        float pulse = (0.55 + 0.45 * vLife.z) * (exp(-f * 4.8) + 0.55 * exp(-abs(f - 0.38) * 15.0));
        vec3 col = mix(prim, hot, exp(-x * x * 28.0));
        float a = min(1.0, fade * pulse * (3.2 * exp(-x * x * 20.0) + 0.72 * exp(-x * x * 2.8)));
        outColor = vec4(col, a);
    } else if (kind > 0.5) {
        // Faceted shard / molten ember: starts incandescent hot at core, cools to dark rimmed slag/crystal in flight
        float u0 = q.x + (0.18 + 0.32 * seed) * q.y;
        float v0 = q.y - (0.34 - 0.22 * seed) * q.x;
        float d = max(max(abs(u0), abs(v0)), max(abs(0.68 * u0 - 0.75 * v0), abs(0.72 * u0 + 0.54 * v0 - 0.10)));
        float facet = step(0.10, u0 - v0 * 0.45) * 0.30 + 0.38 * smoothstep(0.35, 0.48, v0 - 0.14 * u0);
        float rim = smoothstep(0.50, 0.88, d);
        float glint = clamp(0.38 + 0.42 * seed + 0.25 * sin(9.0 * f + 21.0 * seed), 0.12, 1.0);
        float cool = smoothstep(0.18, 0.80, f);
        vec3 bodyBase = mix(mix(prim, hot, 0.65), prim * 0.18 + vec3(0.03, 0.02, 0.04), cool);
        vec3 col = bodyBase + mix(prim, hot, 0.55) * facet * glint + mix(prim, hot, 0.80) * rim * (1.45 - 0.55 * f);
        float a = fade * (1.0 - smoothstep(0.78, 0.98, d)) * (0.88 - 0.20 * cool);
        outColor = vec4(clamp(col, 0.0, 1.0), a);
    } else {
        // White-hot velocity-aligned spark cooling from hot pearl to primary hue
        float d2 = dot(q, q);
        vec3 col = mix(hot, prim, clamp(f * 1.15, 0.0, 1.0));
        float core = exp(-d2 * 4.5);
        col = mix(col, vec3(1.0, 0.98, 0.94), core * (1.0 - f * 0.65));
        float a = fade * (1.0 - f * 0.35) * exp(-d2 * 2.5);
        outColor = vec4(clamp(col, 0.0, 1.0), a);
    }
}
