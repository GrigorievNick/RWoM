#version 450

layout(location = 0) in vec2 vGround;
layout(location = 1) in vec4 vColor;
layout(location = 2) in vec2 vUv;
layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms {
    vec4 _Geom;    // @default = vec4(0.0, 0.0, 1.5, 0.0)
    vec4 _Style;   // @default = vec4(2.0, 0.0, 1.0, 0.0)
    vec4 _Primary; // @default = vec4(0.76, 0.52, 1.0, 0.65)
    vec4 _Glow;    // @default = vec4(0.48, 0.26, 0.96, 1.0)
} u;

layout(set = 2, binding = 1) uniform sampler2D _PlumeAtlas; // @default = black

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

float fbm2(vec2 p) {
    float s = 0.0, a = 0.5;
    mat2 m = mat2(0.80, -0.60, 0.60, 0.80);
    for (int i = 0; i < 3; i++) {
        s += a * noise2(p);
        p = m * p * 2.03;
        a *= 0.5;
    }
    return s;
}

float zigSigil(float x, float seed) {
    float fl = floor(x);
    float fr = x - fl;
    float a = hash2(vec2(fl, seed)) * 2.0 - 1.0;
    float b = hash2(vec2(fl + 1.0, seed)) * 2.0 - 1.0;
    return mix(a, b, fr);
}

vec3 samplePlumeTile(float frame, vec2 uv) {
    vec2 ij = vec2(mod(frame, 8.0), floor(frame / 8.0));
    return texture(_PlumeAtlas, (ij + clamp(uv, 0.004, 0.996)) * 0.125).rgb;
}

void main() {
    // Supports BOTH 2.5D squashed local quad UVs (-1..1 from vUv*2-1 when _Geom.w > 0.5)
    // AND true world-space circles (vGround - _Geom.xy when _Geom.w <= 0.5)!
    float radius = max(0.25, u._Geom.z);
    bool useLocalUv = u._Geom.w > 0.5;
    vec2 p = useLocalUv ? ((vUv * 2.0 - 1.0) * radius) : (vGround - u._Geom.xy);

    float tier = u._Style.x;
    float mode = u._Style.y; // 0 = cast sigil, 1 = ground sanctuary, 2 = class aura, 3 = target reticle, 4 = shield bubble
    float time = u._Style.z;
    float rank = u._Style.w; // 0..3

    float nr = length(p) / radius;
    if (nr > 1.22) discard;

    float ang = atan(p.y, p.x + 0.00001);
    vec3 prim = u._Primary.rgb;
    vec3 glow = u._Glow.rgb;
    vec3 pearl = mix(glow, vec3(1.0, 0.97, 0.92), 0.65);

    vec3 light = vec3(0.0);
    float umbra = 0.0;

    if (mode > 8.5) {
        // MODE 9: Radiant Floating Corona Orb / Shaman Totem / Arcane Node / Sunlight Pillar
        float pulse = 0.86 + 0.14 * sin(time * 3.8);
        float core = bell(nr, 0.24) * 1.65 * pulse;
        float corona = bell(nr - 0.44, 0.14) * (0.78 + 0.35 * fbm2(p / max(0.3, radius * 0.35) + vec2(time * 0.9, -time * 1.1)));
        float starRays = (bell(p.x / radius, 0.055) * smoothstep(1.05, 0.0, abs(p.y / radius))
                        + bell(p.y / radius, 0.055) * smoothstep(1.05, 0.0, abs(p.x / radius))) * 0.95 * pulse;
        float waveR = fract(time * 0.65) * 0.96;
        float resRing = bell(nr - waveR, 0.042) * (1.0 - waveR) * 1.35;
        float motes = 0.0;
        if (tier >= 1.5) {
            for (int k = 0; k < 5; k++) {
                float fk = float(k);
                float ma = time * (1.4 + 0.25 * fk) + fk * 1.2566;
                float mr = 0.36 + 0.24 * sin(time * 1.8 + fk * 2.1);
                motes += bell(length(p / radius - vec2(cos(ma), sin(ma)) * mr), 0.075);
            }
        }
        light += prim * (corona * 1.35 + resRing * 1.30 + motes * 0.95)
               + glow * (core * 1.35 + starRays * 1.25 + motes * 1.45)
               + pearl * (bell(nr, 0.12) * 2.40 + starRays * 0.85 + motes * 1.10);
        umbra = max(corona * 0.26, resRing * 0.22);
    } else if (mode > 7.5) {
        // MODE 8: Dimensional Portal / Elemental Rift / Active Magic Circle Ritual Vortex
        float swirlDir = rank < -0.5 ? -1.0 : 1.0;
        float warp = fbm2(p / max(0.4, radius * 0.45) + vec2(time * 0.45, -time * 0.35)) - 0.5;
        float eventR = 0.38 + 0.03 * sin(time * 3.1) + 0.04 * warp;
        float horizonRim = bell(nr - eventR, 0.052);
        float outerRing = bell(nr - 0.88, 0.034);
        float spiralAng = ang * 4.0 + swirlDir * (3.6 / max(0.16, nr) - time * 3.4) + warp * 2.4;
        float arms = bell(sin(spiralAng), 0.24) * smoothstep(0.18, 0.42, nr) * (1.0 - smoothstep(0.84, 1.04, nr));
        float runes = bell(sin((ang - swirlDir * time * 0.9) * 12.0), 0.20) * bell(nr - 0.74, 0.055);
        float abyssCore = 1.0 - smoothstep(eventR * 0.68, eventR * 1.06, nr);

        light += prim * (arms * 1.45 + outerRing * 1.35 + runes * 1.20)
               + glow * (horizonRim * 1.95 + arms * 0.85 + runes * 0.95)
               + pearl * (bell(nr - eventR, 0.020) * 2.35 + runes * 0.75);
        // Deep dark event-horizon center for true portal depth!
        umbra = clamp(max(abyssCore * 0.90, (horizonRim + outerRing + arms * 0.5) * 0.45), 0.0, 0.94);
    } else if (mode > 6.5) {
        // MODE 7: Chronostatic / Accelerate Time / Gravity Distortion Dome
        // rank >= 0: Chronomancy clockwork stasis/haste dome; rank < 0: Gravity pull (-1) or repulsion (-2) field!
        float dome = smoothstep(1.04, 0.0, nr) * (0.10 + 0.26 * pow(nr, 1.9));
        float rim = bell(nr - 0.92, 0.034);
        if (rank >= -0.25) {
            float speed = rank > 1.5 ? 6.5 : 0.45; // Fast for Accelerate Time, near-frozen crawl for Chronostatic Field!
            float ticks12 = bell(sin(ang * 6.0), 0.085) * smoothstep(0.76, 0.92, nr) * (1.0 - smoothstep(0.93, 1.00, nr));
            float ticks60 = tier >= 1.5 ? (bell(sin(ang * 30.0), 0.16) * smoothstep(0.84, 0.92, nr) * (1.0 - smoothstep(0.925, 0.98, nr)) * 0.55) : 0.0;
            float hAng1 = ang - time * speed;
            float hAng2 = ang - time * speed * 0.18 - 1.1;
            float hand1 = bell(sin(hAng1 * 0.5), 0.036) * smoothstep(0.86, 0.04, nr) * step(0.0, cos(hAng1));
            float hand2 = bell(sin(hAng2 * 0.5), 0.046) * smoothstep(0.58, 0.04, nr) * step(0.0, cos(hAng2));
            float timeRipples = bell(sin(nr * 15.0 - time * (rank > 1.5 ? 7.5 : 1.4)), 0.18) * smoothstep(0.92, 0.10, nr) * 0.55;

            light += prim * (dome * 1.25 + rim * 1.45 + timeRipples + ticks60)
                   + glow * (ticks12 * 1.45 + hand1 * 1.75 + hand2 * 1.35 + rim * 0.85)
                   + pearl * (hand1 * 2.15 + hand2 * 1.65 + ticks12 * 0.95 + bell(nr, 0.07) * 1.85);
            umbra = max(rim * 0.34, dome * 0.24);
        } else {
            float gravDir = rank < -1.5 ? -1.0 : 1.0; // +1 inward Attraction, -1 outward Repulsion
            float gWave = fract(nr * 2.6 + gravDir * time * 1.35);
            float rings = bell(gWave - 0.5, 0.11) * smoothstep(1.02, 0.08, nr);
            float warpSpokes = bell(sin(ang * 5.0 + gravDir * nr * 3.4 - time * 2.2), 0.15) * smoothstep(0.96, 0.12, nr);
            float singularity = bell(nr, 0.20) * (gravDir > 0.0 ? 1.55 : 0.85);
            light += prim * (dome + rings * 1.35 + rim * 1.25)
                   + glow * (warpSpokes * 1.15 + rings * 0.85 + singularity)
                   + pearl * (bell(nr, 0.08) * 1.75);
            umbra = clamp(max(bell(nr, 0.30) * (gravDir > 0.0 ? 0.72 : 0.28), rim * 0.32), 0.0, 0.85);
        }
    } else if (mode > 5.5) {
        // MODE 6: Billowing Volumetric Shadow / Smoke / Toxic Miasma / Fog of Torment Shroud
        // rank: 0 = Smoke Cloud, 1 = Veil of Shadows, 2 = Toxic Poison Miasma, 3 = Necrotic Fog of Torment
        vec2 uv = p / max(0.65, radius * 0.52);
        float n1 = fbm2(uv * 1.45 + vec2(time * 0.26, -time * 0.19));
        float n2 = fbm2(uv * 2.75 - vec2(time * 0.34, time * 0.24) + n1 * 0.85);
        float cloud = 0.58 * n1 + 0.42 * n2;

        float organicNr = nr + 0.24 * (n1 - 0.5);
        float mask = 1.0 - smoothstep(0.62, 1.08, organicNr);
        float puffs = smoothstep(0.26, 0.78, cloud) * mask;
        float wispEdge = bell(cloud - 0.64, 0.075) * mask;

        if (rank < 0.5) {
            // Smoke Cloud: dense rolling charcoal-slate smoke bank with subtle silver-ash rim highlights
            light += prim * (puffs * 0.22 + wispEdge * 0.52) + glow * (wispEdge * 0.36);
            umbra = clamp(puffs * 0.82 + mask * 0.26, 0.0, 0.88);
        } else if (rank < 1.5) {
            // Veil of Shadows: deep nocturnal shadow shroud + drifting crescent twilight-indigo wisps
            float veilSwirl = bell(sin(ang * 3.0 + nr * 4.5 - time * 1.8 + n1 * 3.0), 0.16) * mask;
            light += prim * (wispEdge * 0.78 + veilSwirl * 0.65) + glow * (veilSwirl * 0.55);
            umbra = clamp(puffs * 0.88 + mask * 0.34, 0.0, 0.92);
        } else if (rank < 2.5) {
            // Poison / Venom Cloud: roiling emerald-acid miasma + rising bursting vapor bubbles
            float bubbles = 0.0;
            if (tier >= 1.5) {
                for (int bi = 0; bi < 7; bi++) {
                    float fb = float(bi);
                    float bc = fract(time * (0.7 + 0.14 * fb) + fb * 0.37);
                    vec2 bp = vec2(sin(fb * 2.4 + floor(time * 0.7 + fb * 0.37)), cos(fb * 3.1)) * 0.58 * radius;
                    float br = (0.06 + 0.12 * bc) * max(0.8, radius * 0.35);
                    bubbles += bell(length(p - bp) - br, 0.028) * (1.0 - bc);
                }
            }
            light += prim * (puffs * 0.72 + wispEdge * 1.05) + glow * (wispEdge * 0.85 + bubbles * 1.75) + pearl * (bubbles * 0.95);
            umbra = clamp(puffs * 0.62 + mask * 0.20, 0.0, 0.78);
        } else {
            // Fog of Torment: haunted amethyst-crypt mist + spiraling tormented soul-wisps
            float souls = bell(sin(ang * 4.0 - log(1.0 + nr * 3.2) * 3.5 + time * 2.6 + n2 * 2.5), 0.14) * mask;
            light += prim * (puffs * 0.58 + wispEdge * 0.95) + glow * (souls * 1.35 + wispEdge * 0.75) + pearl * (souls * 0.55);
            umbra = clamp(puffs * 0.74 + mask * 0.26, 0.0, 0.86);
        }
    } else if (mode > 4.5) {
        // MODE 5: Swirling Cyclone / Blizzard / Spirit & Psionic Storm / Eye of the Storm Vortex
        // rank: 0 = Blizzard/Frost Gale, 1 = Dirt Devil/Sand Vortex, 2 = Spirit/Psionic Cyclone, 3 = Ball-Lightning Storm
        float warp = fbm2(p / max(0.5, radius * 0.42) - vec2(time * 0.85, time * 0.65));
        float organicNr = nr + 0.18 * (warp - 0.5);
        float stormMask = 1.0 - smoothstep(0.68, 1.10, organicNr);
        float eyeMask = smoothstep(0.06, 0.24, nr);

        float spiral = ang * 3.0 + 4.2 * nr - time * 5.6 + warp * 2.6;
        float galeBands = bell(sin(spiral), 0.26) * stormMask * eyeMask;
        float fineStreaks = tier >= 1.5 ? (bell(sin(spiral * 2.5 + time * 2.0), 0.18) * stormMask * eyeMask * 0.72) : 0.0;

        // High-speed orbiting blizzard snowflakes / sand grains / storm sparks
        float flecks = 0.0;
        int fleckCount = tier >= 1.5 ? 14 : 7;
        for (int fi = 0; fi < 14; fi++) {
            if (fi >= fleckCount) break;
            float ff = float(fi);
            float fr = 0.18 + 0.72 * fract(ff * 0.3819 + time * 0.18);
            float fa = ff * 2.399 + time * (4.2 + 1.8 * (1.0 - fr));
            vec2 fp = vec2(cos(fa), sin(fa)) * fr * radius;
            flecks += bell(length(p - fp), max(0.045, radius * 0.032)) * stormMask;
        }

        float arcs = 0.0;
        if (rank > 2.4) {
            // Crackling ball-lightning arcs for Eye of the Storm / Lightning Cloud!
            float st = floor(time * 22.0);
            float zAng = ang + zigSigil(nr * 6.5, st * 7.3) * 0.34;
            arcs = bell(sin(zAng * 5.0 + st), 0.095) * smoothstep(1.05, 0.04, nr);
        }

        float coreGlow = rank > 2.4 ? (bell(nr, 0.22) * 1.95) : (bell(nr - 0.22, 0.09) * 0.75);
        light += prim * (galeBands * 1.25 + fineStreaks * 1.05 + stormMask * (0.14 + 0.18 * warp))
               + glow * (galeBands * 0.80 + flecks * 1.65 + arcs * 2.15 + coreGlow)
               + pearl * (flecks * 1.55 + arcs * 2.85 + (rank > 2.4 ? bell(nr, 0.11) * 2.4 : 0.0));
        umbra = clamp(stormMask * (0.34 + 0.24 * warp) + galeBands * 0.22, 0.0, 0.72);
    } else if (mode > 3.5) {
        // MODE 4: Protective Magical / Psionic / Reverse / Suppressor Shield Dome
        float rim = bell(nr - 0.90, 0.055);
        float dome = smoothstep(1.02, 0.0, nr) * (0.14 + 0.35 * pow(nr, 2.2));
        float hex = 1.0;
        if (tier >= 1.5) {
            vec2 hp = p / radius * 5.5;
            float hWave = abs(sin(hp.x * 3.14159) * sin((hp.y + 0.5 * hp.x) * 2.72 + time * 1.4));
            hex = 0.65 + 0.75 * bell(hWave, 0.18) * smoothstep(0.25, 0.96, nr);
        }
        float shimmer = 0.82 + 0.18 * sin(ang * 3.0 - time * 3.2);
        light += prim * dome * hex * shimmer + glow * rim * 1.45 + pearl * bell(nr - 0.90, 0.022) * 1.65;
        umbra = rim * 0.25;
    } else if (mode > 2.5) {
        // MODE 3: Tactical Target / AoE Reticle
        float dash = smoothstep(-0.15, 0.20, cos(ang * 12.0 - time * 2.4));
        float outerRing = bell(nr - 0.92, 0.028) * (0.45 + 0.55 * dash);
        float ticks = bell(sin(ang * 4.0 + time * 0.8), 0.08) * smoothstep(0.74, 0.94, nr) * (1.0 - smoothstep(0.95, 1.02, nr));
        float centerCross = bell(nr - 0.16, 0.035) * 0.65;
        float fill = smoothstep(0.95, 0.0, nr) * (tier >= 1.5 ? (0.10 + 0.06 * sin(nr * 14.0 - time * 4.0)) : 0.08);
        light += prim * (outerRing * 1.35 + fill + centerCross) + pearl * (ticks * 1.55 + outerRing * 0.65);
        umbra = outerRing * 0.32;
    } else if (mode > 1.5) {
        // MODE 2: Subtle Under-Pawn Class Aura
        float pulse = 0.88 + 0.12 * sin(time * 2.2);
        float ring = bell(nr - 0.78, 0.065) * pulse;
        float haze = pow(clamp(1.0 - nr, 0.0, 1.0), 1.85) * 0.34;
        float runes = tier >= 1.5 ? (0.78 + 0.36 * bell(sin(ang * 8.0 + time * 1.5), 0.22)) : 1.0;
        light += prim * (haze + ring * 0.95 * runes) + glow * ring * 0.55;
        umbra = ring * 0.22;
    } else if (mode > 0.5) {
        // MODE 1: Ground Sanctuary Floor (Magic Circle, Healing Circle, Enchanter Stone, Paladin/Priest/Bard/Ascended)
        float breath = 0.86 + 0.14 * sin(time * 2.0);
        float outer = bell(nr - 0.91, 0.026);
        float inner = bell(nr - 0.64, 0.022);
        float glyphBand = smoothstep(0.66, 0.71, nr) * (1.0 - smoothstep(0.85, 0.90, nr));
        float glyph = bell(sin(ang * 16.0 + time * 0.85), 0.28) * glyphBand;
        float star = bell(sin(ang * 6.0 - time * 0.55 + nr * 2.8), 0.16) * smoothstep(0.90, 0.12, nr);
        float floorWash = pow(clamp(1.0 - nr, 0.0, 1.0), 1.35) * 0.34 * breath;

        if (tier >= 1.5) {
            vec2 fUv = vec2(fract(ang / 6.2831853 + time * 0.03), clamp(nr * 0.92, 0.02, 0.98));
            float fClock = mod(time * 14.0, 64.0);
            vec3 caust = mix(samplePlumeTile(floor(fClock), fUv), samplePlumeTile(mod(floor(fClock) + 1.0, 64.0), fUv), fract(fClock));
            floorWash *= 0.75 + 1.05 * (caust.r * 0.65 + caust.b * 0.75);
            light += glow * star * 0.82 * breath;
        }
        light += prim * (floorWash * 1.25 + outer * 1.45 + inner * 1.05 + glyph * 1.18) + pearl * (outer * 0.72 + glyph * 0.52);
        umbra = (outer + inner * 0.65 + floorWash * 0.45) * 0.32;
    } else {
        // MODE 0: 2.5D Cast Sigil + Spiral Intake Filaments (scales with Rank 0..3!)
        float rotA = ang + time * 1.15;
        float rotB = ang - time * 1.65;
        float outer = bell(nr - 0.88, 0.036);
        float ticks = bell(sin(rotA * 12.0), 0.24) * smoothstep(0.75, 0.86, nr) * (1.0 - smoothstep(0.89, 0.96, nr));
        float geomSpokes = bell(sin(rotA * (3.0 + floor(rank))), 0.12) * smoothstep(0.18, 0.86, nr) * (1.0 - smoothstep(0.87, 0.94, nr));

        light += prim * (outer * 1.45 + ticks * 1.15 + geomSpokes * 0.65) + pearl * (outer * 0.75 + bell(nr, 0.16) * 1.45);
        if (rank >= 1.5) {
            float inner = bell(nr - 0.56, 0.032);
            float innerRunes = bell(sin(rotB * 8.0), 0.22) * bell(nr - 0.56, 0.08);
            light += glow * (inner * 1.25 + innerRunes * 1.15);
        }
        if (tier >= 1.5) {
            // Inward-spiraling energy intake veins (like Crucible's intake() without polar seam!)
            float spAngle = ang + 0.65 * log(1.0 + nr * 3.0) + time * 2.4;
            float vein = bell(sin(5.0 * spAngle + 1.1 * sin(3.0 * spAngle - 2.6 * time)), 0.11);
            light += mix(glow, pearl, 0.35) * vein * smoothstep(1.12, 0.15, nr) * (0.75 + 0.20 * rank);
        }
        umbra = bell(nr, 0.96) * 0.34;
    }

    float masterAlpha = u._Primary.a * vColor.a;
    light *= masterAlpha;
    umbra *= min(1.0, masterAlpha);

    vec3 mapped = 1.0 - exp(-light);
    float alpha = clamp(max(max(mapped.r, max(mapped.g, mapped.b)), umbra * 0.72), 0.0, 1.0);
    if (alpha <= 0.003) discard;

    vec3 dark = prim * 0.05 + vec3(0.015, 0.012, 0.025);
    vec3 rgb = (mapped + dark * umbra * (1.0 - mapped)) / max(alpha, 0.001);
    outColor = vec4(clamp(rgb, 0.0, 1.0), alpha);
}
