#version 450

layout(location = 0) in vec2 vGround;
layout(location = 1) in vec4 vColor;
layout(location = 2) in vec2 vUv;
layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms {
    vec4 _Stage;    // @default = vec4(0.0, 0.0, 0.25, 1.8)
    vec4 _Style;    // @default = vec4(2.0, 1.0, 1.0, 11.0)
    vec4 _Primary;  // @default = vec4(1.0, 0.52, 0.16, 1.0)
    vec4 _Glow;     // @default = vec4(1.0, 0.88, 0.58, 1.0)
    vec4 _SpellSig; // @default = vec4(0.0, 0.0, 6.0, 1.0)
} u;

layout(set = 2, binding = 1) uniform sampler2D _PlumeAtlas; // @default = black

float sat(float x) { return clamp(x, 0.0, 1.0); }
float sq(float x) { return x * x; }
float bell(float x, float w) { float q = x / max(w, 0.001); return exp(-q * q); }

float hash1(float n) {
    return fract(sin(n * 43.23 + 3.71) * 4374.321);
}

float zig1(float x, float seedOff) {
    float k = floor(x);
    float f = fract(x);
    float a = hash1(k + seedOff) * 2.0 - 1.0;
    float b = hash1(k + 1.0 + seedOff) * 2.0 - 1.0;
    return mix(a, b, f);
}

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

float fbm(vec2 p) {
    mat2 r = mat2(1.63, 1.22, -1.22, 1.63);
    return 0.53 * noise2(p) + 0.264 * noise2(r * p) + 0.138 * noise2(r * r * p) + 0.068 * noise2(r * r * r * p);
}

vec3 samplePlumeTile(float frame, vec2 uv) {
    vec2 offset = vec2(mod(frame, 8.0), floor(frame / 8.0));
    return textureLod(_PlumeAtlas, (offset + clamp(uv, 0.004, 0.996)) * 0.125, 0.0).rgb;
}

vec3 samplePlume(vec2 uv, float clock) {
    float f = mod(clock, 64.0);
    float i = floor(f);
    return sqrt(max(vec3(0.0), mix(samplePlumeTile(i, uv), samplePlumeTile(mod(i + 1.0, 64.0), uv), fract(f))));
}

vec3 evalCylinderWall(vec2 p, float r, float life, float time, float seed, vec3 prim, vec3 glow, vec3 pearl, float side) {
    float tall = max(1.8, r * 2.35);
    float spread = smoothstep(0.1, tall * 0.65, p.y);
    float drift = fbm(p * vec2(0.68, 0.26) - vec2(seed, time * 1.65)) - 0.5;
    float x = (p.x + 0.06 * p.y + spread * (drift * 1.45 + 0.35 * sin(p.y * 0.8 - time * 3.6))) / max(0.35, r * (1.0 + spread * 0.14));
    if (abs(x) > 1.20) return vec3(0.0);

    float z = sqrt(max(0.0, 1.0 - x * x)) * r * 0.42 * side;
    float y = p.y - z;
    float reach = side > 0.0 ? tall : tall * 0.34;
    if (y < -0.75 * r || y > reach * 1.15) return vec3(0.0);

    float u0 = asin(clamp(x, -0.999, 0.999)) * 0.31831 + 0.5;
    float height = clamp(max(0.0, y) / max(0.4, reach), 0.0, 1.0);
    vec2 q = vec2(p.x * 1.6 + 0.14 * y + seed, y * 0.62 - time * 5.2);
    float rag = fbm(q + 2.1 * fbm(q * 0.45)) - 0.5;

    float thickness = 1.0 - smoothstep(0.78, 1.10, abs(x) + 0.34 * rag);
    float root = smoothstep(-0.45 * r, 0.25 * r, y + 0.45 * rag * r);
    vec2 uv = vec2(fract(1.42 * u0 + seed * 0.11 + side * 0.17 + rag * 0.045), clamp(0.06 + 0.78 * height + rag * 0.06, 0.01, 0.99));
    vec3 m = samplePlume(uv, time * 24.0 + seed * 3.1);

    float crownFade = 1.0 - smoothstep(0.24, 1.0, height + 0.34 * rag);
    float strength = max(0.0, 1.75 * m.r + 0.68 * m.g + 0.38 * (m.b - 0.5) + 0.65 * rag - 0.26);
    float veil = side > 0.0 ? 1.0 : (0.35 + 0.45 * abs(x));
    float env = root * crownFade * thickness * veil * (1.0 - smoothstep(0.45, 0.96, life));

    vec3 col = prim * strength * 1.35 + glow * sq(strength) * 1.45 + pearl * pow(max(strength - 0.58, 0.0), 3.0) * 0.85;
    float contour = m.b + 0.35 * rag;
    col += mix(glow, pearl, 0.45) * bell(contour - 0.48, 0.06) * strength * 1.15;
    return col * env;
}

void main() {
    float losVis = clamp(vColor.r, 0.0, 1.0);
    if (losVis <= 0.005) discard;

    vec2 p = vGround - u._Stage.xy;
    float life = clamp(u._Stage.z, 0.0, 1.0);
    float maxR = max(0.45, u._Stage.w);

    float tier = u._Style.x;
    float school = u._Style.y;
    float time = u._Style.z;
    float seed = u._Style.w;

    int mode = int(floor(u._SpellSig.x + 0.5));
    float dirRad = u._SpellSig.y;
    float sym = clamp(floor(u._SpellSig.z + 0.5), 2.0, 14.0);
    float twistRaw = u._SpellSig.w;
    float spinSign = twistRaw < 0.0 ? -1.0 : 1.0;
    float freq = max(0.45, abs(twistRaw));

    vec3 prim = u._Primary.rgb;
    vec3 glow = u._Glow.rgb;
    vec3 pearl = mix(glow, vec3(1.0, 0.97, 0.92), 0.72);

    float d = length(p);
    if (d > maxR * 2.35 + 1.6) discard;

    float expand = 1.0 - pow(1.0 - smoothstep(0.0, 0.36, life), 2.3);
    float r = maxR * (0.18 + 0.86 * expand);
    float fadeStart = (mode == 11 || mode == 12 || mode == 13) ? 0.74 : 0.54;
    float fade = (1.0 - smoothstep(fadeStart, 1.0, life)) * u._Primary.a * losVis;
    if (fade <= 0.003) discard;

    float angle = atan(p.y, p.x + 0.00001);
    vec2 dir = p / max(0.003, d);
    bool isDarkSchool = (abs(school - 5.0) < 0.4 || abs(school - 6.0) < 0.4);

    vec3 e = vec3(0.0);
    float darkness = 0.0;
    float darkBead = 0.0;

    // =========================================================================
    // MODE 1: DIRECTIONAL BOLT / PIERCING CLEAVE SHATTER
    // (Shadow Bolt, Firebolt, Icebolt, Magic Missile, Arcane Bolt, Death Bolt, Martial Shots)
    // =========================================================================
    if (mode == 1) {
        vec2 fwd = vec2(cos(dirRad), sin(dirRad));
        vec2 side = vec2(-fwd.y, fwd.x);
        float along = dot(p, fwd);
        float across = dot(p, side);

        // Swept-forward crescent impact arc + directional splatter cone
        float sweepArc = along + 0.34 * (across * across) / max(0.25, r) - r * (0.42 + 0.36 * life);
        float arcWidth = max(0.07, 0.11 * maxR);
        float crescent = bell(sweepArc, arcWidth) * bell(across, r * 0.92);

        float relAng = atan(across, along + 0.28 * maxR + 0.0001);
        float coneMask = smoothstep(1.85, 0.15, abs(relAng)) * smoothstep(r * 1.65, 0.04, d);
        float fins = pow(max(0.0, cos(relAng * sym * 0.5 + sin(d * 2.5 - time * 7.0) * 0.35)), 3.2);
        float spearLen = r * (0.55 + 0.78 * fins);
        float spears = smoothstep(spearLen, spearLen * 0.15, d) * coneMask * (0.45 + 0.95 * fins);

        if (tier >= 1.5) {
            vec2 jetUv = vec2(along / max(0.55, maxR * 2.1) + 0.34, across / max(0.55, maxR * 1.9) + 0.5);
            if (all(lessThan(abs(jetUv - 0.5), vec2(0.49)))) {
                vec3 m = samplePlume(jetUv, time * 28.0 + seed * 2.7);
                float jet = (1.35 * m.r + 0.95 * m.b) * coneMask;
                e += prim * jet * 1.45 + glow * sq(m.b) * coneMask * 1.65;
            }
            float turb = fbm(vec2(along * 2.4 - time * 6.5, across * 2.6 + seed));
            crescent *= 0.68 + 0.85 * turb;
            spears *= 0.72 + 0.65 * turb;
        }

        float flash = bell(d, max(0.16, maxR * 0.24)) * (1.0 - smoothstep(0.0, 0.46, life));
        e += prim * (crescent * 1.85 + spears * 1.30) + glow * (crescent * 1.35 + spears * 0.75 + flash * 1.65);
        e += pearl * (bell(sweepArc, arcWidth * 0.42) * bell(across, r * 0.72) * 2.25 + flash * 2.6);

        if (isDarkSchool) {
            // Shadow Bolt / Death Bolt: twin obsidian void-scythe umbra & dark singularity snap!
            float voidSlash = bell(sweepArc + 0.08 * maxR, arcWidth * 1.55) * bell(across, r * 1.02);
            darkness = max(voidSlash * 0.86, coneMask * 0.48) * (1.0 - smoothstep(0.35, 0.92, life));
            float snapR = max(0.11, maxR * 0.17) * (1.0 - smoothstep(0.25, 0.75, life));
            darkBead = (1.0 - smoothstep(snapR * 0.65, snapR * 1.15, length(vec2(along * 0.85, across * 1.25))))
                     * (1.0 - smoothstep(0.35, 0.82, life));
        } else {
            darkness = max(crescent * 0.42, bell(d, r * 0.85) * 0.30) * (1.0 - smoothstep(0.40, 0.95, life));
        }
    }
    // =========================================================================
    // MODE 2: DIMENSIONAL RIFT / SHADOW STEP / BLINK TEAR
    // (Shadow Step, Shadow Strike, Blink, Transpose, Phase Strike, Fold Reality, Light Skip)
    // =========================================================================
    else if (mode == 2) {
        // twistRaw < 0 => imploding departure rift; twistRaw >= 0 => slicing-open arrival rift
        float pinch = twistRaw < 0.0
            ? (1.0 - smoothstep(0.0, 0.82, life))
            : (smoothstep(0.0, 0.22, life) * (1.0 - smoothstep(0.48, 0.98, life)));

        vec2 riftAxis = vec2(cos(dirRad), sin(dirRad));
        vec2 riftPerp = vec2(-riftAxis.y, riftAxis.x);
        // Slightly vertical-tilted dimensional seam
        vec2 seamUp = normalize(mix(vec2(0.0, 1.0), riftAxis, 0.28));
        vec2 seamSide = vec2(-seamUp.y, seamUp.x);

        float sy = dot(p, seamUp);
        float sx = dot(p, seamSide);
        float halfH = max(0.38, maxR * (0.58 + 0.32 * pinch));
        float halfW = max(0.05, maxR * 0.20 * pinch) * (1.0 - 0.55 * sat(abs(sy) / halfH));

        float ellip = sqrt(sq(sx / max(0.04, halfW)) + sq(sy / halfH));
        float lip = bell(ellip - 1.0, 0.24);
        float slitCore = 1.0 - smoothstep(0.58, 1.02, ellip);

        // Cross-slash flare kept comfortably inside the quad bounds
        float waistFlare = bell(sy, max(0.05, 0.07 * maxR)) * bell(sx, maxR * (0.36 + 0.24 * pinch));

        if (tier >= 1.5) {
            float curl = fbm(vec2(sx * 3.1 + seed, sy * 1.9 - time * 4.8 * spinSign));
            float wisp = bell(ellip - 1.08 - 0.35 * (curl - 0.5), 0.28) * curl;
            e += prim * wisp * 1.85 + glow * bell(ellip - 0.96, 0.14) * (0.85 + 1.15 * curl);
        }

        e += prim * (lip * 1.55 + waistFlare * 1.15) + glow * (lip * 1.25 + waistFlare * 1.45) + pearl * waistFlare * 1.95;
        darkness = bell(ellip, 1.45) * 0.72;
        darkBead = slitCore * (isDarkSchool ? 0.94 : 0.62);
    }
    // =========================================================================
    // MODE 3: SOUL / MIND / BRAND BINDING HALO
    // (Soul Bond, Brands, Transfer/Siphon Mana, Empathy, Dominate, Discord)
    // =========================================================================
    else if (mode == 3) {
        float settleR = maxR * mix(1.18, 0.76, smoothstep(0.0, 0.45, life));
        float rot1 = angle + time * 1.85 * spinSign + seed;
        float rot2 = angle - time * 1.55 * spinSign - seed * 0.7;

        float orbitA = settleR * (0.82 + 0.14 * sin(2.0 * rot1));
        float orbitB = settleR * (0.82 + 0.14 * cos(2.0 * rot2));
        float ringA = bell(d - orbitA, max(0.045, 0.055 * maxR));
        float ringB = bell(d - orbitB, max(0.045, 0.055 * maxR));

        // Glowing soul-knots travelling around the binding orbits
        float knots = pow(max(0.0, cos(sym * rot1 * 0.5)), 6.0) * ringA
                    + pow(max(0.0, cos(sym * rot2 * 0.5 + 1.57)), 6.0) * ringB;
        float heartPulse = bell(d, settleR * 0.36) * (0.55 + 0.45 * sin(time * 7.5));
        float innerHalo = bell(d - settleR * 0.46, max(0.04, 0.045 * maxR));

        if (tier >= 1.5) {
            float silk = sin(sym * angle + 2.2 * sin(d * 3.4 - time * 3.5 * spinSign));
            float threads = bell(silk, 0.18) * smoothstep(settleR * 1.05, settleR * 0.15, d);
            e += mix(prim, glow, 0.5) * threads * 0.92;
        }

        e += prim * ((ringA + ringB) * 1.35 + innerHalo * 0.95 + heartPulse * 0.85);
        e += glow * ((ringA + ringB) * 0.95 + knots * 2.35 + heartPulse * 1.10);
        e += pearl * (knots * 2.10 + innerHalo * 0.75);
        darkness = (ringA + ringB + innerHalo) * 0.26;
    }
    // =========================================================================
    // MODE 4: NECROMANTIC CRYPT & RISING SOUL-WISPS
    // (Raise Undead, Consume Corpse, Fog of Torment, Lich Form)
    // =========================================================================
    else if (mode == 4) {
        float sealR = maxR * (0.55 + 0.45 * smoothstep(0.0, 0.28, life));
        float rot = angle + time * 0.65 * spinSign + seed;

        // Etched dark ritual star-polygon + outer necromantic seal ring on the ground
        float sector = 6.2831853 / max(3.0, sym);
        float localA = mod(rot, sector) - sector * 0.5;
        float polyR = sealR * 0.74 * cos(sector * 0.5) / max(0.28, cos(localA));
        float starSeal = bell(d - polyR, max(0.045, 0.05 * maxR)) * smoothstep(sealR * 1.04, sealR * 0.18, d);
        float outerSeal = bell(d - sealR * 0.92, max(0.045, 0.052 * maxR));
        float runeTeeth = bell(sin(rot * sym * 2.0), 0.22) * bell(d - sealR * 0.84, 0.07 * maxR);

        // Inward-grasping grave miasma pool
        float gravePool = smoothstep(sealR * 1.12, 0.0, d);
        if (tier >= 1.5) {
            vec2 mUv = vec2(fract(rot / 6.2831853), clamp(d / max(0.4, sealR * 1.15), 0.02, 0.98));
            vec3 m = samplePlume(mUv, time * 16.0 + seed);
            gravePool *= 0.55 + 1.15 * (m.r * 0.7 + m.b * 0.6);
        }

        // Spectral soul-wisps rising UPWARD (+Y/Z) out of the corpse!
        float riseH = max(1.4, maxR * 2.15) * smoothstep(0.04, 0.58, life);
        float soulWisps = 0.0;
        if (p.y > -0.30 * sealR && p.y < riseH * 1.25 && abs(p.x) < sealR * 1.15) {
            float h01 = clamp((p.y + 0.25 * sealR) / max(0.4, riseH), 0.0, 1.0);
            for (int w = 0; w < 4; w++) {
                float kw = float(w);
                float phase = seed + kw * 1.57 + time * (2.6 + kw * 0.35) * spinSign;
                float sway = sin(h01 * 5.2 - phase) * sealR * (0.48 - 0.26 * h01);
                float wispW = max(0.055, sealR * 0.13 * (1.0 - 0.55 * h01));
                float strand = bell(p.x - sway, wispW) * smoothstep(0.0, 0.16, h01) * (1.0 - smoothstep(0.45, 1.0, h01));
                soulWisps += strand;
            }
        }

        e += prim * (outerSeal * 1.45 + starSeal * 1.35 + runeTeeth * 1.15 + gravePool * 0.52 + soulWisps * 1.35);
        e += glow * (starSeal * 0.95 + soulWisps * 1.75) + pearl * (sq(min(soulWisps, 1.4)) * 1.25 + outerSeal * 0.55);
        darkness = max(gravePool * 0.82, soulWisps * 0.38);
        darkBead = bell(d, sealR * 0.26) * 0.72 * (1.0 - smoothstep(0.40, 0.90, life));
    }
    // =========================================================================
    // MODE 5: RADIANT HEAL / PURIFY / BLESSING LOTUS BLOOM
    // (Heal, Purify, Cure Disease, Regenerate, Regrow Limb, Medigel, Balm, Elixir, Inspire)
    // =========================================================================
    else if (mode == 5) {
        float bloomR = maxR * (0.35 + 0.72 * smoothstep(0.0, 0.52, life));
        float rot = angle + time * 0.85 * spinSign + seed;
        float petalShape = 0.58 + 0.42 * abs(cos(sym * 0.5 * rot));
        float lotusR = bloomR * petalShape;

        float petalRim = bell(d - lotusR, max(0.055, 0.075 * maxR));
        float petalFill = smoothstep(lotusR * 1.05, 0.0, d) * (0.28 + 0.45 * (d / max(0.2, lotusR)));
        float innerRose = bell(d - bloomR * (0.34 + 0.14 * abs(sin(sym * 0.5 * rot))), max(0.045, 0.06 * maxR));

        // Buoyant sparkles of light gently rising upward
        float motes = 0.0;
        if (tier >= 1.5) {
            for (int k = 0; k < 6; k++) {
                float fk = float(k);
                float mx = sin(fk * 2.39 + seed) * bloomR * 0.62;
                float my = -0.25 * bloomR + fract(life * 0.85 + fk * 0.17) * bloomR * 1.45;
                motes += bell(length(p - vec2(mx, my)), max(0.05, 0.065 * maxR)) * (1.0 - fract(life * 0.85 + fk * 0.17));
            }
        }

        e += prim * (petalFill * 1.20 + petalRim * 1.45 + innerRose * 1.15);
        e += glow * (petalRim * 1.10 + innerRose * 1.25 + motes * 1.85);
        e += pearl * (petalRim * 0.85 + motes * 2.35 + bell(d, max(0.14, bloomR * 0.22)) * 1.95 * (1.0 - life * 0.6));
        darkness = petalRim * 0.16;
    }
    // =========================================================================
    // MODE 6: ARCANE SUMMONING GATE & MATERIALIZATION CURTAIN
    // (Summon Elemental/Demon/Minion/Poppi/Pylon, Totems, Turret, Sentinel, Spirit Wolves)
    // =========================================================================
    else if (mode == 6) {
        float gateR = maxR * (0.48 + 0.52 * smoothstep(0.0, 0.26, life));
        float rotA = angle + time * 1.45 * spinSign + seed;
        float rotB = angle - time * 1.90 * spinSign;

        float outerRing = bell(d - gateR * 0.94, max(0.045, 0.055 * maxR));
        float innerRing = bell(d - gateR * 0.66, max(0.04, 0.048 * maxR));
        float cogs = bell(sin(rotA * sym * 2.0), 0.24) * smoothstep(gateR * 0.68, gateR * 0.92, d) * (1.0 - smoothstep(gateR * 0.93, gateR * 1.0, d));
        float spokes = bell(sin(rotB * sym), 0.12) * smoothstep(0.12, gateR * 0.92, d) * (1.0 - smoothstep(gateR * 0.93, gateR * 1.0, d));

        // Vertical summoning curtain rising cleanly from the portal ring
        float curtain = 0.0;
        float wallH = max(1.2, gateR * 1.75) * (1.0 - smoothstep(0.55, 1.0, life));
        if (tier >= 1.5 && abs(p.x) < gateR * 1.02 && p.y > -0.25 * gateR && p.y < wallH) {
            float nx = p.x / max(0.25, gateR * 0.94);
            float rimDist = abs(abs(nx) - 0.88);
            float h01 = clamp((p.y + 0.2 * gateR) / max(0.35, wallH), 0.0, 1.0);
            float flute = 0.65 + 0.35 * sin(nx * sym * 3.0 + time * 6.0);
            curtain = (bell(rimDist, 0.22) + 0.38 * (1.0 - h01)) * (1.0 - smoothstep(0.25, 1.0, h01)) * flute;
        }

        e += prim * (outerRing * 1.65 + innerRing * 1.25 + cogs * 1.35 + spokes * 0.85 + curtain * 1.25);
        e += glow * (outerRing * 0.95 + cogs * 0.95 + curtain * 1.35) + pearl * (outerRing * 0.95 + innerRing * 0.65);
        darkness = max(bell(d, gateR * 1.05) * 0.44, curtain * 0.28);
    }
    // =========================================================================
    // MODE 7: CRYSTALLINE / EARTHEN / THORN SPIKES
    // (Snap Freeze, Encase, Earthen Hammer, Briar Patch, Fertile Lands, Stone Skin, Frost Ray)
    // =========================================================================
    else if (mode == 7) {
        float burstR = maxR * (0.28 + 0.84 * expand);
        float spikeWave = pow(max(0.0, cos(sym * angle + seed)), 2.4);
        float subSpike = pow(max(0.0, cos(sym * 2.0 * angle - seed * 1.3)), 3.5) * 0.55;
        float tipR = burstR * (0.42 + 0.74 * max(spikeWave, subSpike));

        float shardMask = 1.0 - smoothstep(tipR * 0.86, tipR * 1.04, d);
        float shardEdge = bell(d - tipR, max(0.05, 0.065 * maxR));
        float ridgeLine = bell(sin(sym * angle + seed), 0.09) * shardMask;

        if (tier >= 1.5) {
            float facet = fbm(p * 2.4 + seed);
            shardMask *= 0.68 + 0.65 * facet;
            e += pearl * ridgeLine * (1.35 + 0.65 * facet);
        } else {
            e += pearl * ridgeLine * 1.25;
        }

        e += prim * (shardMask * 1.10 + shardEdge * 1.55) + glow * (shardEdge * 1.35 + ridgeLine * 0.95);
        e += pearl * shardEdge * 0.95;
        darkness = shardMask * 0.42;
    }
    // =========================================================================
    // MODE 8: TEMPORAL / ACOUSTIC / PSIONIC INTERFERENCE RIPPLES
    // (Time Mark, Recall, Chronostatic Field, Wave of Fear, Lullaby, Hymns, Sabotage, Overdrive)
    // =========================================================================
    else if (mode == 8) {
        float fieldR = maxR * (0.32 + 0.76 * expand);
        float inside = 1.0 - smoothstep(fieldR * 0.88, fieldR * 1.12, d);
        float waveFreq = (3.8 + sym * 0.35) / max(0.7, maxR * 0.55);
        float wave = sin(d * waveFreq - time * 9.0 * spinSign);
        float rings = bell(wave, 0.22) * inside;
        float outerRim = bell(d - fieldR, max(0.045, 0.055 * maxR));

        // Dial ticks / harmonic nodes + sweeping hand for Chronomancy (school 8)
        float dialTicks = bell(sin(angle * sym), 0.14) * smoothstep(fieldR * 0.72, fieldR * 0.96, d) * inside;
        float hand = 0.0;
        if (abs(school - 8.0) < 0.4) {
            float handA = angle - time * 5.5 * spinSign - seed;
            hand = bell(sin(handA * 0.5), 0.045) * smoothstep(fieldR * 0.95, 0.05, d) * step(0.0, cos(handA));
        }

        e += prim * (rings * 1.35 + outerRim * 1.55 + dialTicks * 1.15);
        e += glow * (rings * 0.95 + hand * 2.15 + outerRim * 0.85);
        e += pearl * (hand * 2.45 + dialTicks * 1.25 + outerRim * 0.75);
        darkness = (outerRim + rings * 0.45) * 0.28;
    }
    // =========================================================================
    // MODE 9: CONTRACTING HEX / CURSE / VENOM CLAW
    // (Death Mark, Atrophy, Ignite, Poison, Poison Flask, Scorn, Burden, Blood Curse)
    // =========================================================================
    else if (mode == 9) {
        // Clamps INWARD onto the victim instead of exploding outward!
        float clamp01 = smoothstep(0.0, 0.52, life);
        float hexR = maxR * mix(1.24, 0.50, clamp01);
        float clawBend = angle + 0.65 * (d / max(0.3, hexR)) * spinSign - time * 2.2 * spinSign + seed;
        float talons = bell(sin(sym * 0.5 * clawBend), 0.14) * smoothstep(hexR * 1.18, hexR * 0.16, d);
        float collar = bell(d - hexR * 0.78, max(0.045, 0.06 * maxR));
        float pool = smoothstep(hexR * 0.95, 0.0, d);

        if (tier >= 1.5) {
            float boil = fbm(p * 2.6 + vec2(seed, -time * 2.8));
            pool *= 0.55 + 0.95 * boil;
            talons *= 0.75 + 0.65 * boil;
        }

        e += prim * (talons * 1.75 + collar * 1.35 + pool * 0.65);
        e += glow * (talons * 1.25 + collar * 0.95) + pearl * (talons * collar * 2.4);
        darkness = max(pool * 0.76, talons * 0.55);
        if (isDarkSchool) {
            darkBead = bell(d, hexR * 0.24) * 0.78 * clamp01 * (1.0 - smoothstep(0.55, 0.96, life));
        }
    }
    // =========================================================================
    // MODE 10: HIGH-VOLTAGE RADIAL LICHTENBERG GROUND LIGHTNING CRATER
    // (Lightning Bolt, Thunderbolt, Black Thunder, Chain Lightning, Lightning Storm, Thunder Strike)
    // =========================================================================
    else if (mode == 10) {
        float lR = maxR * (0.38 + 0.76 * smoothstep(0.0, 0.22, life));
        float strobe = floor(time * 26.0 + seed * 0.41);
        float flk = 0.82 + 0.36 * hash1(strobe + seed);

        // Piecewise-angular radial Lichtenberg spiderweb arcs shooting across the ground
        float nBranches = clamp(sym, 6.0, 11.0);
        float zigAng = angle + zig1(d * 3.2, strobe * 11.3 + seed) * (0.28 / max(0.35, d * 0.65 + 0.35))
                             + zig1(d * 7.4, strobe * 23.7) * 0.09;
        float spoke = sin(zigAng * nBranches * 0.5 + seed);
        float arcMask = smoothstep(lR * 1.22, 0.04, d);
        float arcW = max(0.055, 0.13 / max(0.45, d * 0.85 + 0.35));
        float mainArcs = bell(spoke, arcW) * arcMask;
        float mainSheath = bell(spoke, arcW * 3.1) * arcMask;

        // Secondary Y-fork Lichtenberg twigs splitting outward beyond 35% radius
        float forkAng = zigAng * nBranches * 0.5 + seed + 0.62 * smoothstep(lR * 0.30, lR * 0.95, d);
        float subArcs = bell(sin(forkAng * 2.0), arcW * 1.15) * smoothstep(lR * 0.26, lR * 0.48, d) * smoothstep(lR * 1.15, lR * 0.35, d) * 0.82;

        // Crisp expanding ionized ozone shock-ring + blinding dielectric flash core
        float shockR = maxR * (0.22 + 0.95 * life);
        float ozoneRing = bell(d - shockR + 0.08 * zig1(angle * 6.0, strobe), max(0.055, 0.07 * maxR)) * (1.0 - life * 0.65);
        float coreDielectric = bell(d, max(0.18, maxR * 0.26)) * (1.0 - smoothstep(0.0, 0.52, life));

        vec3 hotWhite = vec3(0.96, 0.99, 1.00);
        e += prim * ((mainSheath + subArcs) * 1.75 + ozoneRing * 1.55 + bell(d, lR * 0.55) * 0.75) * flk;
        e += glow * ((mainArcs + subArcs * 0.85) * 2.15 + ozoneRing * 1.35 + coreDielectric * 2.10) * flk;
        e += hotWhite * ((mainArcs * 3.6 + subArcs * 2.4) + coreDielectric * 4.2 + ozoneRing * 0.95) * flk;

        darkness = max(bell(d, lR * 0.92) * 0.68, (mainSheath + ozoneRing) * 0.56);
        if (isDarkSchool) {
            darkBead = bell(d, max(0.14, maxR * 0.18)) * 0.78 * (1.0 - smoothstep(0.35, 0.85, life));
        }
    }
    // =========================================================================
    // MODE 11: ABYSSAL WAVE OF FEAR — EXPANDING TERROR SHOCKWAVE & SCREAMING WRAITH SKULLS
    // (TM_WaveOfFear / Dread Aura / Panic Howl)
    // =========================================================================
    else if (mode == 11) {
        // Fast, unmistakable concentric shockwave sweeping across the full 5..11+ cell radius!
        float frontProg = pow(clamp(life * 1.08, 0.0, 1.0), 0.72);
        float waveR = maxR * (0.14 + 0.86 * frontProg);
        float warp = fbm(vec2(angle * 2.5 + seed, d * 0.75 - time * 3.0)) - 0.5;
        float shred = fbm(p * (1.25 / max(1.0, maxR * 0.30)) - dir * time * 3.4 + seed);

        // 1. Hollow expanding concentric terror shock-rings (organic turbulent wave, NEVER a spiky starflower!)
        float organicFront = waveR + maxR * 0.055 * warp;
        float ringW = max(0.09, maxR * 0.042);
        float leadWave = bell(d - organicFront, ringW);
        float leadRazor = bell(d - organicFront, ringW * 0.38);

        // Two trailing concentric dread-echo shockwaves behind the main front
        float echo1R = organicFront * 0.70;
        float echo2R = organicFront * 0.42;
        float echoWaves = bell(d - echo1R, ringW * 0.85) * 0.68
                        + bell(d - echo2R, ringW * 0.75) * 0.42 * (1.0 - frontProg * 0.5);

        // Dark abyssal pressure trough immediately behind the leading shockfront (hollow center around caster!)
        float troughMask = smoothstep(organicFront * 0.32, organicFront * 0.92, d)
                         * (1.0 - smoothstep(organicFront - ringW * 0.4, organicFront + ringW * 1.4, d));
        float shadowTendrils = smoothstep(0.36, 0.82, shred) * troughMask;

        // 2. Five ghostly screaming wraith-skulls surging radially outward ON the terror shockwave!
        float skullGlow = 0.0;
        float skullSockets = 0.0;
        float eyeSparks = 0.0;
        float wraithCowl = 0.0;
        int skullCount = tier >= 1.5 ? 5 : 3;
        for (int vi = 0; vi < 5; vi++) {
            if (vi >= skullCount) break;
            float fv = float(vi);
            float vAng = (fv / float(skullCount)) * 6.2831853 + seed * 0.61 + 0.06 * sin(time * 2.2 + fv * 1.7);
            float vRad = waveR * (0.86 + 0.06 * sin(fv * 2.3 + seed));
            vec2 vOut = vec2(cos(vAng), sin(vAng));
            vec2 vTan = vec2(-vOut.y, vOut.x);

            // Local skull coords: +y = outward direction of travel (top of cranium), -y = screaming jaw & trailing cowl
            vec2 sp = p - vOut * vRad;
            float sx = dot(sp, vTan);
            float sy = dot(sp, vOut);
            float sc = clamp(maxR * 0.135, 0.52, 0.92);

            if (abs(sx) < sc * 2.2 && sy > -sc * 3.4 && sy < sc * 1.6) {
                vec2 q = vec2(sx, sy) / sc;
                // Cranium dome + narrower gaunt screaming jaw
                float cranium = 1.0 - smoothstep(0.68, 0.96, length(vec2(q.x * 1.08, q.y - 0.22)));
                float jaw = 1.0 - smoothstep(0.42, 0.68, length(vec2(q.x * 1.55, (q.y + 0.48) * 0.95)));
                float headMask = max(cranium, jaw);

                // Hollow dark eye sockets + gaping screaming mouth!
                float eyeL = 1.0 - smoothstep(0.14, 0.25, length(vec2((q.x + 0.30) * 1.05, (q.y - 0.16) * 1.25)));
                float eyeR = 1.0 - smoothstep(0.14, 0.25, length(vec2((q.x - 0.30) * 1.05, (q.y - 0.16) * 1.25)));
                float screamMouth = 1.0 - smoothstep(0.15, 0.28, length(vec2(q.x * 1.35, (q.y + 0.46) * 0.78)));
                float hollows = clamp(eyeL + eyeR + screamMouth, 0.0, 1.0);

                // Pinprick blood-crimson terror sparks deep inside the hollow eye sockets
                float pupilL = bell(length(q - vec2(-0.30, 0.16)), 0.075);
                float pupilR = bell(length(q - vec2(0.30, 0.16)), 0.075);

                // Tattered streaming wraith-shroud trailing behind the screaming skull toward the center
                float trailT = clamp((-q.y - 0.3) / 2.8, 0.0, 1.0);
                float trailSway = sin(q.y * 3.5 + time * 7.0 + fv) * 0.22 * trailT;
                float cowl = bell(q.x - trailSway, 0.75 * (1.0 - 0.55 * trailT))
                           * smoothstep(0.4, -0.3, q.y) * (1.0 - trailT);

                float visEnv = smoothstep(0.05, 0.20, frontProg);
                skullGlow += max(0.0, headMask - hollows * 0.92) * visEnv;
                skullSockets = max(skullSockets, hollows * headMask * visEnv);
                eyeSparks += (pupilL + pupilR) * visEnv;
                wraithCowl = max(wraithCowl, max(cowl * 0.85, headMask * 0.65) * visEnv);
            }
        }

        vec3 boneViolet = vec3(0.76, 0.66, 0.98);
        vec3 abyssIndigo = vec3(0.34, 0.14, 0.68);
        vec3 dreadCrimson = vec3(1.00, 0.18, 0.32);

        e += abyssIndigo * (leadWave * 1.55 + echoWaves * 1.15 + shadowTendrils * 0.85 + wraithCowl * 0.70);
        e += boneViolet * (leadRazor * 1.65 + echoWaves * 0.55 + skullGlow * 1.85);
        e += dreadCrimson * (eyeSparks * 3.60 + leadWave * 0.35);

        darkness = clamp(max(troughMask * (0.58 + 0.30 * shred), max(wraithCowl * 0.88, leadWave * 0.72)), 0.0, 0.94);
        darkBead = clamp(max(skullSockets * 0.94, shadowTendrils * 0.42), 0.0, 0.95);
    }
    // =========================================================================
    // MODE 12: VERDANT FERTILE RAIN CANOPY — NATURAL STORM SHOWER, PUDDLE RIPPLES & GOLDEN SPORES
    // (TM_WeatherFertileRain / Magical Rain / Sanctuary Downpour)
    // =========================================================================
    else if (mode == 12) {
        float canopyR = maxR * (0.62 + 0.40 * smoothstep(0.0, 0.18, life));
        float cloudNoise = fbm(p * (0.48 / max(1.0, maxR * 0.22)) + vec2(-time * 0.35, time * 0.22) + seed);
        // Organic cloud-shaped boundary (NO circular neon cookie-cutter ring!)
        float organicD = d + canopyR * 0.24 * (cloudNoise - 0.5);
        float canopyMask = 1.0 - smoothstep(canopyR * 0.58, canopyR * 1.06, organicD);

        // 1. Crisp slanted falling silver-aquamarine magical raindrop shafts descending from the sky!
        vec2 rainAxis = normalize(vec2(0.24, 0.97)); // 14-degree wind tilt
        vec2 rainPerp = vec2(-rainAxis.y, rainAxis.x);
        float rX = dot(p, rainPerp);
        float rY = dot(p, rainAxis);

        float curtainMask = (1.0 - smoothstep(canopyR * 0.68, canopyR * 1.10, abs(p.x) + canopyR * 0.15 * (cloudNoise - 0.5)))
                          * smoothstep(-canopyR * 1.02, -canopyR * 0.62, p.y)
                          * (1.0 - smoothstep(canopyR * 0.82, canopyR * 1.38, p.y));

        float rainStreaks = 0.0;
        float rainTips = 0.0;
        int rainLayers = tier >= 1.5 ? 3 : 2;
        for (int rl = 0; rl < 3; rl++) {
            if (rl >= rainLayers) break;
            float fl = float(rl);
            float colFreq = 2.2 + fl * 1.25;
            float colIdx = floor(rX * colFreq + seed * (1.7 + fl));
            float colLocal = fract(rX * colFreq + seed * (1.7 + fl)) - 0.5;
            float colRand = hash1(colIdx * 19.3 + fl * 43.1 + seed);

            float fallSpeed = 8.2 + 4.2 * colRand + fl * 1.9;
            float dropCell = rY * (0.62 + 0.18 * fl) + time * fallSpeed + colRand * 11.0;
            float dropFract = fract(dropCell);
            float dropActive = step(0.32, hash1(floor(dropCell) * 7.7 + colIdx * 13.1));

            float xDist = (colLocal + 0.18 * (colRand - 0.5)) / colFreq;
            float shaftW = 0.020 + 0.006 * fl;
            float shaft = bell(xDist, shaftW) * smoothstep(0.04, 0.15, dropFract) * (1.0 - smoothstep(0.20, 0.84, dropFract));
            float head = bell(xDist, shaftW * 1.40) * bell(dropFract - 0.11, 0.050);
            rainStreaks += shaft * dropActive * (0.82 - 0.18 * fl);
            rainTips += head * dropActive;
        }
        rainStreaks *= curtainMask;
        rainTips *= curtainMask;

        // 2. Delicate expanding concentric water-drop puddle splash rings on wet earth!
        float splashRipples = 0.0;
        float splashCrowns = 0.0;
        int splashCount = tier >= 1.5 ? 18 : 10;
        for (int si = 0; si < 18; si++) {
            if (si >= splashCount) break;
            float fs = float(si);
            float sCycle = time * (1.45 + 0.45 * hash1(fs * 5.3 + seed)) + fs * 0.67;
            float sLife = fract(sCycle);
            float sEpoch = floor(sCycle);
            float sAng = hash1(sEpoch * 17.1 + fs * 31.7 + seed) * 6.2831853;
            float sRad = sqrt(hash1(sEpoch * 29.3 + fs * 11.9 + seed)) * canopyR * 0.85;
            vec2 sPos = vec2(cos(sAng), sin(sAng)) * sRad;

            float sd = length(p - sPos);
            float ringR = (0.08 + 0.72 * sLife) * clamp(maxR * 0.18, 0.42, 0.95);
            float ring1 = bell(sd - ringR, 0.028) * (1.0 - sLife);
            float ring2 = bell(sd - ringR * 0.54, 0.024) * (1.0 - sLife) * 0.60;
            splashRipples += (ring1 + ring2);
            splashCrowns += bell(sd, 0.055) * (1.0 - smoothstep(0.0, 0.18, sLife));
        }
        splashRipples *= canopyMask;
        splashCrowns *= canopyMask;

        // 3. Warm golden-emerald sprouting fertility motes gently rising from the nourished soil!
        float lifeSpores = 0.0;
        int sporeCount = tier >= 1.5 ? 12 : 6;
        for (int gi = 0; gi < 12; gi++) {
            if (gi >= sporeCount) break;
            float fg = float(gi);
            float gCycle = time * (0.78 + 0.24 * hash1(fg * 9.1)) + fg * 0.57;
            float gLife = fract(gCycle);
            float gAng = hash1(floor(gCycle) * 23.7 + fg * 19.1 + seed) * 6.2831853;
            float gRad = sqrt(hash1(floor(gCycle) * 41.3 + fg * 7.3 + seed)) * canopyR * 0.82;
            vec2 gPos = vec2(cos(gAng), sin(gAng)) * gRad + vec2(sin(time * 2.2 + fg) * 0.12, gLife * 0.78);
            lifeSpores += bell(length(p - gPos), 0.068) * sin(gLife * 3.14159);
        }
        lifeSpores *= canopyMask;

        vec3 silverAqua = vec3(0.54, 0.88, 1.00);
        vec3 emeraldDew = vec3(0.20, 0.82, 0.62);
        vec3 goldenLife = vec3(0.76, 1.00, 0.44);

        // Subtle atmospheric mist (NO radioactive neon-mint fill!) + crisp raindrops, ripples & golden spores
        e += emeraldDew * (canopyMask * (0.04 + 0.07 * cloudNoise) + splashRipples * 1.15);
        e += silverAqua * (rainStreaks * 2.15 + splashRipples * 1.45 + splashCrowns * 1.65);
        e += goldenLife * (lifeSpores * 2.45);
        e += vec3(0.95, 0.99, 1.00) * (rainTips * 3.10 + splashCrowns * 1.45 + lifeSpores * 0.85);

        // Natural cool raincloud shadow over the ground so bright silver-aqua raindrops & ripples stand out clearly!
        darkness = clamp(max(canopyMask * (0.28 + 0.16 * cloudNoise), max(rainStreaks * 0.42, splashRipples * 0.34)), 0.0, 0.62);
    }
    // =========================================================================
    // MODE 13: AURORA BOREALIS SKY CURTAINS & SYNOPTIC WEATHER FRONT STREAMS
    // (TM_WeatherAurora, Warm Front, Cool Front, Clear Skies, Disperse Fallout, Alter Storm)
    // =========================================================================
    else if (mode == 13) {
        float zoneR = maxR * (0.55 + 0.45 * smoothstep(0.0, 0.22, life));
        float cloudWarp = fbm(p * (0.55 / max(1.0, maxR * 0.25)) + vec2(time * 0.30, -time * 0.18) + seed);
        float zoneMask = 1.0 - smoothstep(zoneR * 0.62, zoneR * 1.12, d + zoneR * 0.20 * (cloudWarp - 0.5));

        if (spinSign > 0.0) {
            // AURORA BOREALIS: shimmering vertical undulating celestial ribbon curtains!
            float curtains = 0.0;
            float baseFold = 0.0;
            int ribbonCount = tier >= 1.5 ? 4 : 2;
            for (int ai = 0; ai < 4; ai++) {
                if (ai >= ribbonCount) break;
                float fa = float(ai);
                float baseY = (fa - 1.5) * zoneR * 0.34;
                float waveY = baseY + sin(p.x * (0.85 + 0.22 * fa) + time * (1.6 + 0.35 * fa) + seed + fa * 1.9) * zoneR * 0.18
                            + cos(p.x * 1.9 - time * 1.1 + fa) * zoneR * 0.07;
                float dy = p.y - waveY;
                float curtainH = zoneR * (0.48 + 0.16 * sin(p.x * 1.4 + fa * 2.1 + time));
                float flute = 0.55 + 0.45 * sin(p.x * (5.2 + fa * 1.5) - time * 3.2 + cloudWarp * 3.0);
                float vertEnv = smoothstep(-0.06 * zoneR, 0.04 * zoneR, dy) * (1.0 - smoothstep(0.10 * zoneR, curtainH, dy));
                curtains += vertEnv * flute * (1.0 - 0.15 * fa);
                baseFold += bell(dy, max(0.06, zoneR * 0.032)) * (0.7 + 0.3 * flute);
            }
            curtains *= zoneMask;
            baseFold *= zoneMask;

            float stars = 0.0;
            if (tier >= 1.5) {
                for (int si = 0; si < 10; si++) {
                    float fs = float(si);
                    vec2 sp = vec2(sin(fs * 3.7 + seed), cos(fs * 2.3 + seed * 1.4)) * zoneR * 0.72;
                    float tw = 0.5 + 0.5 * sin(time * (4.0 + fs * 0.5) + fs * 2.0);
                    stars += bell(length(p - sp), 0.065) * tw * zoneMask;
                }
            }

            vec3 auroraViolet = mix(glow, vec3(0.74, 0.38, 1.00), 0.55);
            e += prim * (curtains * 1.45 + baseFold * 1.35);
            e += auroraViolet * (curtains * 1.15 + stars * 1.45);
            e += vec3(0.92, 1.00, 0.96) * (baseFold * 1.85 + stars * 2.35);
            darkness = clamp(zoneMask * 0.24 + curtains * 0.22, 0.0, 0.52);
        } else {
            // SYNOPTIC WIND FRONT (Warm Front / Cool Front / Clear Skies / Disperse Fallout):
            // Sweeping curved wind streamlines & thermal breeze eddies!
            vec2 windDir = vec2(cos(dirRad), sin(dirRad));
            vec2 windPerp = vec2(-windDir.y, windDir.x);
            float wx = dot(p, windDir);
            float wy = dot(p, windPerp);

            float streamLines = 0.0;
            float gusts = 0.0;
            int streamCount = tier >= 1.5 ? 7 : 4;
            for (int wi = 0; wi < 7; wi++) {
                if (wi >= streamCount) break;
                float fw = float(wi);
                float laneY = (fw - 0.5 * float(streamCount - 1)) * (zoneR * 0.24);
                float curveY = laneY + sin(wx * 0.85 - time * 4.5 + fw * 1.7 + seed) * zoneR * 0.10;
                float packet = fract(wx * 0.22 - time * (1.35 + 0.18 * fw) + fw * 0.31);
                float seg = smoothstep(0.05, 0.25, packet) * (1.0 - smoothstep(0.45, 0.88, packet));
                streamLines += bell(wy - curveY, max(0.055, zoneR * 0.025)) * seg;
                gusts += bell(wy - curveY, max(0.08, zoneR * 0.038)) * bell(packet - 0.44, 0.06);
            }
            streamLines *= zoneMask;
            gusts *= zoneMask;

            float clearWave = bell(d - zoneR * expand, max(0.09, zoneR * 0.045)) * (1.0 - life * 0.45);
            e += prim * (streamLines * 1.65 + clearWave * 1.25 + zoneMask * 0.08 * cloudWarp);
            e += glow * (gusts * 1.95 + streamLines * 0.95 + clearWave * 0.85);
            e += pearl * (gusts * 2.15 + streamLines * 0.55);
            darkness = clamp(zoneMask * 0.20 + streamLines * 0.28, 0.0, 0.48);
        }
    }
    // =========================================================================
    // MODE 14: PHANTOM MIRAGE / STEALTH CLOAK / SHAPESHIFT & SPIRIT DISSOLVE
    // (Invisibility, Blur, Shroud of Darkness, Shadow Slayer, Refraction, Polymorph, Shapeshift, Possess)
    // =========================================================================
    else if (mode == 14) {
        float cloakR = maxR * (0.44 + 0.48 * smoothstep(0.0, 0.38, life));
        float swirl = fbm(p * 2.1 + vec2(time * 1.4, -time * 1.8) + seed);
        // Three phase-shifted mirage afterimage crescent rings drifting & dissolving around the pawn
        float echoes = 0.0;
        float veilFill = 0.0;
        for (int mi = 0; mi < 3; mi++) {
            float fm = float(mi);
            vec2 offset = vec2(cos(dirRad + fm * 2.094 + time * 2.4), sin(dirRad + fm * 2.094 + time * 2.4)) * (0.14 + 0.22 * life) * maxR;
            vec2 mp = p - offset;
            float md = length(mp);
            float mAng = atan(mp.y, mp.x + 0.00001);
            float crescent = 0.5 + 0.5 * cos(mAng - time * 3.0 * spinSign - fm * 2.1);
            float ring = bell(md - cloakR * (0.62 + 0.14 * fm), max(0.045, 0.055 * maxR)) * (0.35 + 0.65 * crescent);
            echoes += ring * (1.0 - 0.22 * fm);
            veilFill = max(veilFill, (1.0 - smoothstep(cloakR * 0.45, cloakR * 0.96, md)) * swirl);
        }

        float phaseMotes = 0.0;
        if (tier >= 1.5) {
            for (int pi = 0; pi < 8; pi++) {
                float fp = float(pi);
                float pa = fp * 0.7854 + time * 1.8 * spinSign + seed;
                float pr = cloakR * (0.28 + 0.65 * fract(life * 0.9 + fp * 0.19));
                phaseMotes += bell(length(p - vec2(cos(pa), sin(pa)) * pr), 0.055) * (1.0 - fract(life * 0.9 + fp * 0.19));
            }
        }

        e += prim * (echoes * 1.45 + veilFill * 0.45 + phaseMotes * 1.15);
        e += glow * (echoes * 1.10 + phaseMotes * 1.85) + pearl * (phaseMotes * 1.45 + echoes * 0.45);
        darkness = clamp(max(veilFill * 0.72, echoes * 0.48), 0.0, 0.86);
        if (isDarkSchool) {
            darkBead = veilFill * 0.52 * (1.0 - smoothstep(0.45, 0.95, life));
        }
    }
    // =========================================================================
    // MODE 15: SACRED ALCHEMICAL / CHI MERIDIAN / ENCHANTMENT MANDALA
    // (Chi, Chi Burst, Meditate, Transmutate, Enchant Weapon, Rune Carving, Sigil Surge, Flesh Empower, Blood For Blood)
    // =========================================================================
    else if (mode == 15) {
        float mandR = maxR * (0.46 + 0.48 * smoothstep(0.0, 0.28, life));
        float rot1 = angle + time * 1.35 * spinSign + seed;
        float rot2 = angle - time * 1.75 * spinSign - seed * 0.5;

        // Inscribed sacred geometric square + counter-rotating octagon mandala + Taiji twin-meridian flow!
        float polyA = mandR * 0.72 / max(0.35, cos(( mod(rot1, 1.5707963) - 0.7853981 )));
        float polyB = mandR * 0.72 / max(0.35, cos(( mod(rot2 + 0.392699, 1.5707963) - 0.7853981 )));
        float sqA = bell(d - polyA, max(0.036, 0.042 * maxR));
        float sqB = bell(d - polyB, max(0.036, 0.042 * maxR));
        float outerCircle = bell(d - mandR * 0.94, max(0.040, 0.048 * maxR));
        float innerCircle = bell(d - mandR * 0.44, max(0.034, 0.040 * maxR));

        // Twin helical Chi / Meridian ribbons swirling into center
        float meridian = bell(sin(rot1 * 2.0 - d * (3.6 / max(0.5, mandR))), 0.14) * smoothstep(mandR * 0.96, 0.06, d);
        float glyphs = bell(sin(rot2 * 16.0), 0.22) * bell(d - mandR * 0.84, max(0.045, 0.055 * maxR));

        e += prim * ((sqA + sqB) * 1.35 + outerCircle * 1.45 + meridian * 1.25 + glyphs * 1.10);
        e += glow * ((sqA + sqB) * 0.85 + innerCircle * 1.45 + meridian * 1.35 + glyphs * 0.95);
        e += pearl * (bell(d, max(0.10, mandR * 0.14)) * 2.20 * (1.0 - life * 0.5) + (sqA * sqB) * 3.2 + outerCircle * 0.70);
        darkness = clamp((outerCircle + sqA * 0.6 + meridian * 0.4) * 0.36, 0.0, 0.64);
    }
    // =========================================================================
    // MODE 0 (DEFAULT): EXPLOSIVE DETONATION PLUME
    // (Fireball, Meteor, Corpse Explosion, Firestorm, Explosion, Grenades, Mortars)
    // =========================================================================
    else if (tier < 1.5) {
        // ENHANCED TIER: Smooth anti-aliased expanding shockwave + per-spell harmonic rays + dark contrast halo
        float rim = bell(d - r, max(0.10, 0.13 * maxR));
        float innerWave = bell(d - r * 0.62, max(0.14, 0.20 * maxR)) * (1.0 - life * 0.65);
        float coreFlash = bell(d, max(0.24, 0.35 * maxR)) * (1.0 - smoothstep(0.0, 0.48, life));
        float rays = 0.74 + 0.26 * cos(angle * sym - time * 4.5 * spinSign + seed);

        e += prim * (rim * 1.45 * rays + innerWave * 0.85 + bell(d, r * 0.95) * 0.32);
        e += glow * (rim * 0.75 + coreFlash * 1.35) + pearl * (bell(d, max(0.14, 0.18 * maxR)) * 2.2 * (1.0 - smoothstep(0.0, 0.35, life)));
        darkness = bell(d, r * 1.15) * 0.36 * (1.0 - smoothstep(0.45, 0.95, life));
    } else {
        // ULTRA TIER: Waylith Navier-Stokes 3D vortex plume + school & per-spell fracture physics + dark umbra & smoke bank
        vec2 v = p / max(0.65, maxR * 0.55) + seed * 2.3;
        float grain = fbm(v * 2.85 - vec2(0.0, time * 2.4));
        float coarse = fbm(v * 0.95 - dir * time * 1.6);
        float torn = grain + 0.62 * coarse - 0.80;

        float l = d - r + 0.34 * max(0.5, maxR * 0.45) * torn;
        float inside = 1.0 - smoothstep(-0.42 * max(0.6, maxR * 0.45), 0.24 * max(0.6, maxR * 0.45), l);
        float blast = bell(life - 0.14, 0.13);

        // Converging / spiraling plasma bed inside blast footprint using per-spell symmetry & chirality!
        float twist = angle + 0.55 * spinSign * log(1.0 + d) - 0.95 * time * spinSign + 0.22 * torn;
        float channels = sin(sym * twist + 1.25 * sin(twist * 3.0 + time * 1.4 * freq) + 0.6 * sin(d * 1.8 * freq - time * 3.0));
        float filament = bell(channels, 0.16) * (0.65 * grain + 0.55 * coarse);

        e += inside * (prim * (0.28 + 0.85 * blast + filament * 1.15) + glow * bell(channels - 0.15, 0.08) * grain * 1.25);

        // Pseudo-3D rising cylindrical Navier-Stokes plume on real explosive eruptions >= 1.35 radius
        if (maxR >= 1.35 && life < 0.90) {
            e += evalCylinderWall(p, r, life, time, seed, prim, glow, pearl, 1.0) * 0.88;
            e += evalCylinderWall(p, r, life, time, seed, prim, glow, pearl, -1.0) * 0.68;
        }

        // Torn incandescent shockwave rim & supersonic outer ring
        float fracture = fbm(dir * (9.0 + sym * 0.5) + seed + vec2(-time * 2.6, time * 2.4));
        float ridge = l + 0.24 * max(0.5, maxR * 0.4) * (fracture - 0.5);
        float ribbon = bell(ridge, max(0.06, 0.055 * maxR) + 0.06 * grain);
        float hotRim = ribbon * (0.55 + 1.65 * fracture);
        e += prim * bell(ridge, max(0.22, 0.32 * maxR)) * (0.35 + 0.55 * blast) + glow * hotRim * 1.55 + pearl * sq(hotRim) * 0.65;

        float waveR = r + life * maxR * 0.85;
        e += mix(pearl, glow, 0.5) * bell(d - waveR + 0.16 * torn, 0.07 + 0.28 * life * maxR) * exp(-life * 3.4) * 1.35;

        // School-specific signature overlays:
        if (abs(school - 2.0) < 0.4) {
            float spoke = abs(sin(angle * (sym * 0.5) + seed));
            float crystal = bell(spoke, 0.085) * smoothstep(r * 1.08, 0.0, d);
            e += pearl * crystal * (1.25 - 0.75 * life);
        } else if (abs(school - 3.0) < 0.4) {
            float boltAng = sin(angle * sym + fbm(vec2(d * 2.8 - time * 8.0, seed)) * 3.4);
            e += pearl * bell(boltAng, 0.07) * inside * (1.8 - life);
        } else if (abs(school - 4.0) < 0.4) {
            float star = bell(p.y, 0.055 * max(1.0, maxR * 0.5)) * bell(p.x, r * 1.25)
                       + bell(p.x, 0.055 * max(1.0, maxR * 0.5)) * bell(p.y, r * 1.25);
            e += pearl * star * 2.1 * (1.0 - smoothstep(0.15, 0.78, life));
        } else if (abs(school - 8.0) < 0.4) {
            float ticks = bell(sin(d * 4.2 - time * 6.5), 0.14) * inside;
            e += glow * ticks * 1.15;
        }

        float coreEnv = 1.0 - smoothstep(0.08, 0.62, life);
        e += coreEnv * (glow * bell(d, max(0.30, r * 0.48)) * 1.45 + pearl * bell(d, max(0.14, r * 0.20)) * 3.6);
        if (isDarkSchool) {
            float beadR = max(0.14, r * 0.16) * (1.0 - smoothstep(0.35, 0.80, life));
            darkBead = (1.0 - smoothstep(beadR * 0.75, beadR * 1.15, d)) * (1.0 - smoothstep(0.45, 0.85, life));
        }

        float smokeRoll = smoothstep(0.06, 0.35, life) * (1.0 - smoothstep(0.58, 1.0, life));
        vec2 windP = p - vec2(-0.18, 0.55) * life * maxR * 0.45;
        float brim = length(windP) - r * 0.92;
        if (smokeRoll > 0.005 && abs(brim) < maxR * 0.95 + 1.2) {
            float billow = fbm(windP * 0.95 + seed - vec2(0.0, time * 1.2));
            float curl = fbm(windP * 2.1 + billow * 2.2 + time * 0.5);
            float bank = smoothstep(0.38, 0.86, 0.62 * billow + 0.45 * curl)
                       * bell(brim + 0.35 * (billow - 0.5), max(0.35, maxR * 0.48)) * smokeRoll;
            darkness = max(darkness, bank * 0.74);
            e += glow * bell(0.62 * billow + 0.45 * curl - 0.68, 0.065) * bank * 0.95;
        }
        darkness = max(darkness, inside * 0.32 * (1.0 - smoothstep(0.35, 0.88, life)));
    }

    // Soft UV boundary fade so wide flares/rifts never hard-clip into straight rectangular quad edges.
    float quadEdge = min(min(vUv.x, 1.0 - vUv.x), min(vUv.y, 1.0 - vUv.y));
    float edgeFade = smoothstep(0.0, 0.14, quadEdge);

    e *= fade * edgeFade;
    darkness *= fade * edgeFade;
    darkBead *= fade * edgeFade;

    vec3 color = 1.0 - exp(-e);
    float lum = max(color.r, max(color.g, color.b));
    float alpha = clamp(max(darkness, lum), 0.0, 1.0);
    if (alpha <= 0.004 && darkBead <= 0.004) discard;

    vec3 smokeBase = prim * 0.08 + vec3(0.024, 0.016, 0.036);
    vec3 rgb = smokeBase * darkness * (1.0 - color) + color;
    rgb = mix(rgb, vec3(0.018, 0.006, 0.028) + prim * 0.14 * bell(d, max(0.2, r * 0.25)), darkBead);
    alpha = max(alpha, darkBead);

    outColor = vec4(clamp(rgb / max(alpha, 0.001), 0.0, 1.0), alpha);
}
