#version 450

layout(location = 0) in vec3 inPosition; // @vertex Position required
layout(location = 2) in vec4 inColor;    // @vertex Color required
layout(location = 3) in vec4 inUv0;      // @vertex TexCoord0 required

layout(push_constant) uniform Push {
    mat4 modelMatrix;
} push;

layout(set = 0, binding = 0) uniform VertexUniforms {
    mat4 ViewProj;
} uVertex;

layout(set = 2, binding = 0) uniform MaterialUniforms {
    vec4 _Params;  // @default = vec4(0.0, 2.0, 1.0, 0.0)
    vec4 _Primary; // @default = vec4(1.0, 0.55, 0.18, 1.0)
    vec4 _Glow;    // @default = vec4(1.0, 0.85, 0.55, 1.0)
} u;

layout(location = 0) out vec4 vInfo;
layout(location = 1) out vec3 vLife;

void main() {
    float elapsed = u._Params.x;
    float tier = u._Params.y;
    float scale = max(0.25, u._Params.z);

    // inPosition.y stores particle spawn delay; inPosition.xz stores local launch anchor
    float age = elapsed - inPosition.y;
    float kind = inColor.r; // >0.85 = lightning fork segment, >0.45 = ember/shard chunk, else = hot spark
    bool isBolt = kind > 0.85;
    bool isChunk = kind > 0.45 && !isBolt;

    float dur = isBolt ? (0.20 + 0.18 * inColor.g) : ((isChunk ? 0.48 : 0.28) + inColor.g * (isChunk ? 0.72 : 0.52));
    float f = age / max(0.05, dur);

    // In Enhanced tier (tier < 1.5), render 35% of particles for a cleaner, lighter accent
    if (f < 0.0 || f >= 1.0 || (tier < 1.5 && inColor.b > 0.35)) {
        vInfo = vec4(0.0);
        vLife = vec3(2.0, 0.0, 0.0);
        gl_Position = vec4(2.0, 2.0, 2.0, 1.0);
        return;
    }

    vec2 p = inPosition.xz * scale;
    float s = inColor.a;

    if (isBolt) {
        vec2 normal = inColor.ba * 2.0 - 1.0;
        float width = (0.075 + 0.115 * inColor.g) * scale;
        p += inUv0.x * normal * width;
    } else {
        float len = length(p);
        vec2 dir = len > 0.001 ? (p / len) : vec2(cos(inColor.b * 6.28318), sin(inColor.b * 6.28318));
        float run = (0.45 + inColor.b * inColor.b * 3.85) * scale;
        float lift = (isChunk ? 1.85 : 3.20) * dur * scale * u._Glow.w;
        float arcH = isChunk ? (lift * 4.0 * f * (1.0 - f)) : (lift * f * (1.25 - 0.35 * f));

        p += dir * (run * (1.0 - pow(1.0 - f, 1.65))) + vec2(-0.07 * arcH, arcH * 0.55);

        float spin = 24.0 * inColor.b + age * (s - 0.5) * 14.0;
        vec2 tang = isChunk
            ? vec2(sin(spin), cos(spin))
            : normalize(dir * run + vec2(-0.07, 0.55) * lift * (1.0 - 1.3 * f) + vec2(0.0001));
        vec2 quadSize = isChunk
            ? vec2(0.055 + 0.095 * s * s, 0.070 + 0.115 * s * s) * scale
            : vec2(0.032 + 0.036 * s, 0.075 + 0.22 * s * s) * scale;

        p += mat2(tang.y, -tang.x, tang.x, tang.y) * (quadSize * inUv0.xy);
    }

    vInfo = vec4(inUv0.xy, isBolt ? 2.0 : (isChunk ? 1.0 : 0.0), inColor.b);
    vLife = vec3(f, elapsed, inColor.g);
    gl_Position = uVertex.ViewProj * (push.modelMatrix * vec4(p.x, 0.0, p.y, 1.0));
}
