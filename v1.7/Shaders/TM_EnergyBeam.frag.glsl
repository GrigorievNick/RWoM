#version 450

layout(location = 0) in vec2 vGround;
layout(location = 1) in vec4 vColor;
layout(location = 2) in vec2 vUv;
layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms {
    vec4 _Ends;    // @default = vec4(0.0, 0.0, 12.0, 0.0)
    vec4 _State;   // @default = vec4(0.5, -1.0, 1.0, 0.0)
    vec4 _Style;   // @default = vec4(2.0, 0.0, 1.0, 17.0)
    vec4 _Primary; // @default = vec4(0.95, 0.45, 0.16, 1.0)
    vec4 _Glow;    // @default = vec4(1.0, 0.88, 0.62, 1.0)
} u;

layout(set = 2, binding = 1) uniform sampler2D _FlowAtlas; // @default = black

float bell(float x, float w) {
    float q = x / max(w, 0.001);
    return exp(-q * q);
}

float hash1(float n) {
    return fract(sin(n * 43.23 + 3.71) * 4374.321);
}

float noise1(float x) {
    float k = floor(x), f = fract(x);
    return mix(hash1(k), hash1(k + 1.0), f * f * (3.0 - 2.0 * f));
}

// Sharp piecewise-linear kinked displacement for authentic high-voltage lightning elbows (never smooth sine!)
float zig1(float x, float seedOff) {
    float k = floor(x);
    float f = fract(x);
    float a = hash1(k + seedOff) * 2.0 - 1.0;
    float b = hash1(k + 1.0 + seedOff) * 2.0 - 1.0;
    return mix(a, b, f);
}

float boltZigPath(float x, float span, float amp, float strobeSeed) {
    float pin = smoothstep(0.0, min(0.75, span * 0.22), x)
              * smoothstep(span, max(0.0, span - min(0.75, span * 0.22)), x);
    float j = 0.56 * zig1(x * 1.25, strobeSeed)
            + 0.30 * zig1(x * 3.30, strobeSeed + 19.7)
            + 0.14 * zig1(x * 7.80, strobeSeed + 53.1);
    return j * amp * pin;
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

vec3 sampleAtlasTile(float frame, vec2 uv) {
    vec2 ij = vec2(mod(frame, 8.0), floor(frame / 8.0));
    return texture(_FlowAtlas, (ij + clamp(uv, 0.004, 0.996)) * 0.125).rgb;
}

vec3 sampleFluid(vec2 uv, float frameClock) {
    float f = mod(frameClock, 64.0);
    float f0 = floor(f);
    return mix(sampleAtlasTile(f0, uv), sampleAtlasTile(mod(f0 + 1.0, 64.0), uv), fract(f));
}

void main() {
    vec2 a = u._Ends.xy;
    vec2 b = u._Ends.zw;
    float time = u._State.x;
    float rel = u._State.y;     // < 0 while active, >= 0 during release fade
    float widthScale = max(0.20, u._State.z);
    float mode = u._State.w;    // 0 = horizontal/angled lance/arc, 1 = sky-to-ground cylindrical pillar, 2 = ethereal soul/mana tether cord

    float tier = u._Style.x;    // 1 = Enhanced, 2 = Ultra
    float school = u._Style.y;
    float rankScale = u._Style.z;
    float seed = u._Style.w;

    vec3 prim = u._Primary.rgb;
    vec3 glow = u._Glow.rgb;
    vec3 pearl = mix(glow, vec3(1.0, 0.97, 0.93), 0.72);

    vec2 axis = b - a;
    float span = max(length(axis), 0.02);
    axis /= span;
    vec2 d = vGround - a;
    float x = dot(d, axis);
    float y = dot(d, vec2(-axis.y, axis.x));

    float fade = rel < 0.0 ? 1.0 : (1.0 - smoothstep(0.0, 0.24, rel));
    float ext = smoothstep(0.0, 0.16, time);
    float reach = span * mix(0.25, 1.0, ext);

    float gate = smoothstep(-0.35, 0.18, x) * (1.0 - smoothstep(reach - 0.12, reach + 0.35, x));
    float maxHalfW = (mode > 2.5 ? 4.4 : 2.8) * widthScale;
    if (fade <= 0.002 || (gate <= 0.001 && length(d) > 3.2 && length(vGround - b) > 3.8) || abs(y) > maxHalfW) {
        discard;
    }

    // MODE 3: HIGH-VOLTAGE PIECEWISE-JAGGED FORKED LIGHTNING BOLT & SKY THUNDERBOLT
    if (mode > 2.5) {
        float fastExt = smoothstep(0.0, 0.055, time);
        float boltReach = span * mix(0.35, 1.0, fastExt);
        float boltGate = smoothstep(-0.20, 0.08, x) * (1.0 - smoothstep(boltReach - 0.06, boltReach + 0.22, x));

        // Discrete 24 Hz dielectric breakdown strobe -> bolt snaps through sharp freshionized paths!
        float strobeFrame = floor(time * 24.0 + seed * 0.37);
        float strobeA = strobeFrame * 13.7 + seed * 3.1;
        float strobeB = floor(time * 31.0 + seed * 0.71) * 17.3 + seed * 5.7;
        float flicker = 0.84 + 0.34 * hash1(strobeFrame + seed);

        float ampMain = (0.68 + 0.18 * rankScale) * widthScale;
        float yTrunk = boltZigPath(x, span, ampMain, strobeA);
        float yLeader = boltZigPath(x, span, ampMain * 1.22, strobeB);

        float coreW = max(0.030, 0.050 * widthScale * rankScale);
        float trunkCore = bell(y - yTrunk, coreW);
        float trunkBody = bell(y - yTrunk, coreW * 2.9);
        float trunkCorona = bell(y - yTrunk, coreW * 8.5);

        float leaderCore = bell(y - yLeader, coreW * 0.68) * 0.72;
        float leaderBody = bell(y - yLeader, coreW * 2.1) * 0.58;

        // 5 sharp angular dendritic lightning side-branches (forks) splitting off the main trunk!
        float forkCore = 0.0;
        float forkBody = 0.0;
        int numBranches = tier >= 1.5 ? 6 : 4;
        for (int bi = 0; bi < 6; bi++) {
            if (bi >= numBranches) break;
            float fb = float(bi);
            float hA = hash1(strobeA + fb * 11.3);
            float hB = hash1(strobeA + fb * 27.9);
            float xb = span * clamp(0.10 + 0.145 * fb + 0.06 * (hA - 0.5), 0.06, 0.88);
            float bLen = min(3.6 * widthScale, max(1.15, span * 0.36)) * (0.62 + 0.58 * hB);
            float dx = x - xb;
            if (dx > -0.05 && dx < bLen && (xb + dx) < boltReach) {
                float tF = clamp(dx / max(0.2, bLen), 0.0, 1.0);
                float yb = boltZigPath(xb, span, ampMain, strobeA);
                float sideSign = (mod(fb + floor(hA * 2.0), 2.0) < 0.5) ? 1.0 : -1.0;
                float slope = sideSign * (0.48 + 0.46 * hB);
                float fKink = (0.65 * zig1(dx * 2.3, strobeA + fb * 41.7)
                             + 0.35 * zig1(dx * 5.9, strobeA + fb * 73.1))
                             * (0.42 * widthScale * smoothstep(0.0, 0.22, tF));
                float yF = yb + dx * slope + fKink;
                float taper = (1.0 - smoothstep(0.15, 1.0, tF)) * smoothstep(-0.04, 0.05, dx);
                float fW = max(0.022, coreW * (0.72 - 0.38 * tF));
                forkCore += bell(y - yF, fW) * taper;
                forkBody += bell(y - yF, fW * 3.1) * taper;

                // Secondary sub-twig fork on Ultra tier
                if (tier >= 1.5 && tF > 0.38 && hA > 0.35) {
                    float subDx = dx - 0.38 * bLen;
                    float subT = clamp(subDx / max(0.2, bLen * 0.55), 0.0, 1.0);
                    float ySub = yF + subDx * sideSign * 0.44 + zig1(subDx * 4.8, strobeB + fb * 59.0) * 0.18 * widthScale;
                    float subTap = (1.0 - subT) * smoothstep(0.0, 0.08, subDx) * 0.72;
                    forkCore += bell(y - ySub, fW * 0.68) * subTap;
                    forkBody += bell(y - ySub, fW * 2.2) * subTap;
                }
            }
        }

        vec3 hotWhite = vec3(0.96, 0.99, 1.00);
        vec3 bLight = (prim * (trunkCorona * 0.72 + (trunkBody + leaderBody + forkBody) * 1.85)
                     + glow * ((trunkBody + forkBody * 0.9) * 1.95 + leaderCore * 1.65)
                     + hotWhite * ((trunkCore * 4.8 + leaderCore * 2.4 + forkCore * 3.5))) * boltGate * flicker;
        float bUmbra = max(trunkCorona * 0.74, (forkBody + leaderBody) * 0.52) * boltGate;

        // Crisp high-voltage origin & impact starburst arcs
        vec2 pO = d / max(0.35, widthScale * 0.85);
        float rO = length(pO);
        if (rO < 2.6) {
            float oAng = atan(pO.y, pO.x + 0.0001);
            float oSpikes = pow(max(0.0, cos(oAng * 5.0 + strobeA)), 4.0) * smoothstep(2.1, 0.1, rO);
            bLight += (prim * (bell(rO, 0.85) + oSpikes * 1.4) + hotWhite * (bell(rO, 0.24) * 3.6 + oSpikes * 1.8)) * flicker;
            bUmbra = max(bUmbra, bell(rO, 1.15) * 0.62);
        }

        vec2 pE = (vGround - b) / max(0.45, widthScale * rankScale);
        float rE = length(pE);
        if (rE < 3.4 && fastExt > 0.2) {
            float eAng = atan(pE.y, pE.x + 0.0001);
            float eZig = eAng + zig1(rE * 3.2, strobeA + 91.0) * 0.34;
            float eArcs = bell(sin(eZig * 4.0), 0.12) * smoothstep(2.9, 0.08, rE);
            bLight += (prim * (bell(rE, 1.05) * 1.35 + eArcs * 2.2)
                     + glow * (bell(rE - 0.52, 0.16) * 1.75 + eArcs * 1.8)
                     + hotWhite * (bell(rE, 0.32) * 4.5 + eArcs * 2.8)) * fastExt * flicker;
            bUmbra = max(bUmbra, bell(rE, 1.55) * 0.82 * fastExt);
        }

        bLight *= fade * u._Primary.a;
        bUmbra *= fade * min(1.0, u._Primary.a);
        vec3 bMapped = 1.0 - exp(-bLight);
        float bAlpha = clamp(max(max(bMapped.r, max(bMapped.g, bMapped.b)), bUmbra * 0.78), 0.0, 1.0);
        if (bAlpha <= 0.004) discard;
        vec3 bOzoneDark = prim * 0.05 + vec3(0.012, 0.016, 0.036);
        outColor = vec4(clamp((bMapped + bOzoneDark * bUmbra * (1.0 - bMapped)) / max(bAlpha, 0.001), 0.0, 1.0), bAlpha);
        return;
    }

    // MODE 2: Ethereal Braided Soul / Mana / Mind Tether Ribbon (Soul Bond, Brands, Mana Transfer/Siphon, Heal/Shield Links)
    if (mode > 1.5) {
        float envEnds = smoothstep(0.0, min(0.95, span * 0.35), x) * smoothstep(reach, max(0.0, reach - min(0.95, span * 0.35)), x);
        float swayA = sin(x * 1.45 - time * 4.2 + seed) * 0.24 * widthScale * envEnds;
        float swayB = -sin(x * 1.45 - time * 3.6 + seed * 1.3 + 0.9) * 0.22 * widthScale * envEnds;
        float thW = max(0.038, 0.075 * widthScale * rankScale);
        float strandA = bell(y - swayA, thW);
        float strandB = bell(y - swayB, thW * 0.92);
        float aura = bell(y - 0.5 * (swayA + swayB), thW * 3.4);

        // Gentle spirit-pearls flowing from caster -> target along the cord
        float flowPos = fract(x * 0.32 - time * 1.65 + seed * 0.13);
        float bead = bell(flowPos - 0.5, 0.09) * (strandA + strandB);

        vec3 tLight = (prim * (aura * 0.48 + (strandA + strandB) * 1.25)
                     + glow * ((strandA + strandB) * 0.95 + bead * 2.15)
                     + pearl * (bead * 2.45 + bell(y - swayA, thW * 0.38) * 1.15)) * gate;
        float tUmbra = aura * 0.28 * gate;

        tLight *= fade * u._Primary.a;
        tUmbra *= fade * min(1.0, u._Primary.a);
        vec3 tMapped = 1.0 - exp(-tLight);
        float tAlpha = clamp(max(max(tMapped.r, max(tMapped.g, tMapped.b)), tUmbra * 0.65), 0.0, 1.0);
        if (tAlpha <= 0.003) discard;
        vec3 tDark = prim * 0.04 + vec3(0.014, 0.010, 0.024);
        outColor = vec4(clamp((tMapped + tDark * tUmbra * (1.0 - tMapped)) / max(tAlpha, 0.001), 0.0, 1.0), tAlpha);
        return;
    }

    float isElectric = (abs(school - 3.0) < 0.4) ? 1.0 : 0.0;
    float runSpeed = mode > 0.5 ? 10.5 : (isElectric > 0.5 ? 13.5 : 7.8);
    float run = x - time * runSpeed;
    float rough = noise1(run * 1.6 + seed);
    float bowAmp = isElectric > 0.5 ? 0.18 : (mode > 0.5 ? 0.035 : 0.075);
    float neck = smoothstep(0.0, min(1.2, span * 0.45), x) * smoothstep(span, max(0.0, span - 1.1), x);
    float bow = bowAmp * (sin(x * 1.1 - time * 6.0 + seed) + 1.15 * (noise1(x * (isElectric > 0.5 ? 2.8 : 0.9) - time * 4.5 + seed) - 0.5));
    float h = y - bow * neck * widthScale;

    float baseW = (0.14 + 0.05 * rough) * widthScale * rankScale;
    vec3 light = vec3(0.0);
    float umbra = 0.0;
    float darkCore = 0.0;

    if (tier < 1.5) {
        // ENHANCED TIER: Smooth anti-aliased core + soft energy sheath + traveling harmonic pulse
        float core = bell(h, baseW * 0.55);
        float body = bell(h, baseW * 1.35);
        float halo = bell(h, baseW * 2.60);
        float pulse = 0.80 + 0.25 * sin(run * 2.4);
        light += (prim * (0.45 * halo + 1.15 * body * pulse) + pearl * (2.6 * core)) * gate;
        umbra = gate * halo * 0.42;

        // Clean origin & impact flares
        float rStart = length(d) / max(0.35, widthScale);
        float rEnd = length(vGround - b) / max(0.45, widthScale);
        light += (prim * bell(rStart, 0.85) * 0.9 + pearl * bell(rStart, 0.28) * 1.8);
        light += (prim * bell(rEnd, 1.05) * 1.1 + pearl * bell(rEnd, 0.34) * 2.2) * ext;
        umbra = max(umbra, max(bell(rStart, 1.0) * 0.35, bell(rEnd, 1.25) * 0.45 * ext));
    } else {
        // ULTRA TIER: Waylith Navier-Stokes turbulent plasma + 3D cylinder / counter-winding helical filaments + umbra contrast
        if (mode > 0.5) {
            // Pseudo-3D rotating cylindrical sky-pillar projection (Sunfire / Holy Wrath / Orbital / Blood Moon / Resurrection)
            float cylR = max(0.28, baseW * 2.15);
            float nx = h / cylR;
            if (abs(nx) < 1.18) {
                float uCyl = asin(clamp(nx, -0.998, 0.998)) * 0.31831 + 0.5;
                vec2 fUv = vec2(fract(uCyl * 1.4 + seed * 0.07 + time * 0.35), fract(x * 0.14 - time * 0.65));
                vec3 dye = sampleFluid(fUv, time * 22.0 + seed);
                float turb = fbm(vec2(nx * 2.4 + seed, run * 0.65));
                float edgeRim = bell(abs(nx) - 0.86, 0.16);
                float strength = clamp(1.45 * dye.r + 0.75 * dye.g + 0.55 * turb - 0.22, 0.0, 1.8);
                light += (prim * strength * 1.55 + glow * dye.b * 2.25 + pearl * bell(nx, 0.34) * (2.4 + turb)) * gate;
                light += mix(glow, pearl, 0.5) * edgeRim * (0.85 + 1.2 * dye.b) * gate;
                umbra = max(umbra, gate * bell(nx, 1.22) * 0.76);
            }
        } else {
            // Horizontal / angled channeled spell lance & electric arc
            float body = bell(h, baseW);
            float sheath = bell(h, baseW * 2.35);
            float wire = bell(h - 0.028 * sin(run * 2.6), max(0.042, baseW * 0.36));

            float winding = 0.0;
            for (int i = 0; i < 3; i++) {
                float k = float(i);
                float q = x * (2.25 + k * 0.40) - time * (8.4 + k * 1.1) + k * 2.09 + seed;
                float strandOffset = baseW * (1.10 + 0.75 * rough) * sin(q + 1.5 * noise1(run * 0.8 + k));
                float strand = bell(h - strandOffset, 0.036 * widthScale + 0.016 * rough)
                             * (0.35 + 0.65 * pow(cos(q) * 0.5 + 0.5, 2.0));
                winding += strand;
            }

            vec2 qNoise = vec2(run * 0.85 + seed, (h / max(0.08, baseW)) * 0.75);
            float eddy = fbm(qNoise * 0.65 + vec2(0.0, time * 1.7));
            float flame = clamp(1.35 * fbm(qNoise + vec2(eddy) * 2.1) + 0.55 * eddy - 0.52, 0.0, 1.0);
            float mantle = bell(abs(h) / max(0.05, baseW) - 1.45 - 0.55 * (eddy - 0.5), 0.78);

            light += (prim * (0.22 * bell(h, baseW * 4.0) + 0.42 * sheath + 0.85 * body)) * gate;
            light += (prim * mantle * (0.35 + 2.8 * flame * flame) + glow * winding * 2.25 + pearl * wire * 3.85) * gate;
            umbra = max(umbra, gate * bell(h, baseW * 3.6) * 0.78);

            // Detaching slipstream pinprick motes
            float cell = floor(run * 0.65);
            float ph = hash1(cell + seed);
            float mOff = fract(run * 0.65) - 0.18 - 0.62 * ph;
            float mH = (0.35 + 0.65 * ph) * sign(ph - 0.48) * baseW * 2.2;
            float mote = bell(mOff, 0.05 + 0.05 * ph) * bell(h - mH - 0.08 * sin(time * 7.0 + cell), 0.045 * widthScale);
            light += mix(glow, pearl, ph) * mote * 1.85 * gate;
        }

        // Origin focus annulus
        vec2 pOrig = d / max(0.38, widthScale * 0.85);
        float rOrig = length(pOrig);
        if (rOrig < 3.2) {
            float arc = 0.58 + 0.42 * cos(3.0 * atan(pOrig.y, pOrig.x + 0.0001) - time * 5.2);
            light += prim * (0.62 * bell(rOrig, 0.92) + 1.25 * bell(rOrig - 0.48, 0.11)) + pearl * bell(rOrig, 0.24) * 3.6 * arc;
            umbra = max(umbra, bell(rOrig, 1.15) * 0.72);
            if (abs(school - 5.0) < 0.4 || abs(school - 6.0) < 0.4) {
                darkCore = max(darkCore, 1.0 - smoothstep(0.11, 0.18, rOrig));
            }
        }

        // Impact splash + Navier-Stokes colliding jet corona at target endpoint
        vec2 pEnd = (vGround - b) / max(0.45, widthScale * rankScale);
        float rEnd = length(pEnd);
        if (rEnd < 3.8 && ext > 0.15) {
            vec2 endLocal = vec2(dot(pEnd, axis), dot(pEnd, vec2(-axis.y, axis.x)));
            vec2 jetUv = endLocal / vec2(4.2, 5.0) + 0.5;
            if (all(lessThan(abs(jetUv - 0.5), vec2(0.495)))) {
                vec3 dye = sampleFluid(jetUv, time * 24.0 + seed);
                vec2 rho = pow(max(dye.rg - vec2(0.03), vec2(0.0)), vec2(0.65));
                float rim = 1.0 - smoothstep(0.48, 0.98, length(2.0 * jetUv - 1.0));
                light += rim * (prim * (rho.r + rho.g) * 2.1 + glow * pow(dye.b, 0.7) * 2.65) * ext;
            }
            float splashPulse = 0.75 + 0.25 * sin(time * 16.0 + seed);
            light += (prim * bell(rEnd - 0.58, 0.16) * 1.45 + pearl * bell(rEnd, 0.28) * 3.9 * splashPulse) * ext;
            umbra = max(umbra, bell(rEnd, 1.42) * 0.84 * ext);

            // Downrange hot sparks flying off impact point
            for (int i = 0; i < 10; i++) {
                float k = float(i);
                float hs = hash1(k + seed);
                float spLife = fract(time * (2.1 + hs) + hs * 5.7);
                float pick = hash1(floor(time * (2.1 + hs) + hs * 5.7) + k * 9.1);
                vec2 vel = vec2(0.45 + pick * 1.45, (hs - 0.5) * 2.9);
                vec2 dSp = endLocal - vel * spLife;
                vec2 tg = normalize(vel);
                float spark = bell(dot(dSp, tg), 0.06 + 0.16 * spLife) * bell(dot(dSp, vec2(-tg.y, tg.x)), 0.036);
                light += mix(pearl, prim, spLife) * spark * (1.0 - spLife) * 1.75 * ext;
            }
        }
    }

    light *= fade * u._Primary.a;
    umbra *= fade * min(1.0, u._Primary.a);
    darkCore *= fade;

    vec3 mapped = 1.0 - exp(-light);
    float lumA = max(mapped.r, max(mapped.g, mapped.b));
    float alpha = clamp(max(lumA, umbra * 0.78), 0.0, 1.0);
    if (alpha <= 0.004) discard;

    vec3 umbraTint = prim * 0.045 + vec3(0.016, 0.010, 0.026);
    vec3 comp = mapped + umbraTint * umbra * (1.0 - mapped);
    vec3 finalRgb = mix(comp / max(alpha, 0.001), vec3(0.018, 0.008, 0.025), darkCore);
    outColor = vec4(clamp(finalRgb, 0.0, 1.0), max(alpha, darkCore));
}
