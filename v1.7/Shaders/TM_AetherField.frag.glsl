#version 450

layout(location = 0) in vec2 vGround;
layout(location = 1) in vec4 vColor;
layout(location = 2) in vec2 vUv;
layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms {
    vec4 _MapParams; // @default = vec4(250.0, 250.0, 0.0, 2.0)
    vec4 _SubParams; // @default = vec4(0.0, 0.48, 0.0, 0.0)
} u;

// _FieldTex: R = density/2.55, G = velX*0.5+0.5, B = velZ*0.5+0.5, A = visibility/sealed mask (0 = fogged/hidden)
layout(set = 2, binding = 1) uniform sampler2D _FieldTex;    // @default = black
// _ImpurityTex: R = slot encoded (0=none, 0.25=Necro, 0.50=Wild, 0.75=Anima, 1.0=Void), G = impStr, B = engMask (pipe/duct/filter/perm), A = resonance
layout(set = 2, binding = 2) uniform sampler2D _ImpurityTex; // @default = black
layout(set = 2, binding = 3) uniform sampler2D _FlowAtlas;   // @default = black

float bell(float x, float w) { float q = x / max(w, 0.001); return exp(-q * q); }

vec3 evalDensityColor(float density, float cb) {
    if (cb > 0.5) {
        // Cividis-inspired monotonic luminance ramp (zero red-green ambiguity)
        vec3 b0 = vec3(0.04, 0.06, 0.20); // 0% Vacuum
        vec3 b1 = vec3(0.10, 0.26, 0.58); // 48% Leeward
        vec3 b2 = vec3(0.24, 0.50, 0.78); // 82% Trough
        vec3 b3 = vec3(0.56, 0.74, 0.88); // 102% Baseline
        vec3 b4 = vec3(0.90, 0.84, 0.50); // 132% Leyline crest
        vec3 b5 = vec3(1.00, 0.97, 0.72); // 205%+ Surge sanctum

        if (density <= 0.48) return mix(b0, b1, clamp(density / 0.48, 0.0, 1.0));
        if (density <= 0.82) return mix(b1, b2, clamp((density - 0.48) / 0.34, 0.0, 1.0));
        if (density <= 1.02) return mix(b2, b3, clamp((density - 0.82) / 0.20, 0.0, 1.0));
        if (density <= 1.32) return mix(b3, b4, clamp((density - 1.02) / 0.30, 0.0, 1.0));
        return mix(b4, b5, clamp((density - 1.32) / 0.78, 0.0, 1.0));
    }

    vec3 c0 = vec3(0.05, 0.07, 0.22); // 0% Vacuum
    vec3 c1 = vec3(0.10, 0.27, 0.70); // 48% Leeward shadow
    vec3 c2 = vec3(0.11, 0.56, 0.86); // 82% Calm trough
    vec3 c3 = vec3(0.16, 0.86, 0.72); // 102% Baseline pure mana
    vec3 c4 = vec3(0.68, 0.36, 0.98); // 132% Leyline crest
    vec3 c5 = vec3(1.00, 0.78, 0.26); // 205%+ Surge sanctum

    if (density <= 0.48) return mix(c0, c1, clamp(density / 0.48, 0.0, 1.0));
    if (density <= 0.82) return mix(c1, c2, clamp((density - 0.48) / 0.34, 0.0, 1.0));
    if (density <= 1.02) return mix(c2, c3, clamp((density - 0.82) / 0.20, 0.0, 1.0));
    if (density <= 1.32) return mix(c3, c4, clamp((density - 1.02) / 0.30, 0.0, 1.0));
    return mix(c4, c5, clamp((density - 1.32) / 0.78, 0.0, 1.0));
}

vec3 evalImpurityHue(float slotNorm, float cb) {
    if (cb > 0.5) {
        if (slotNorm < 0.12) return vec3(0.56, 0.74, 0.88);
        if (slotNorm < 0.37) return vec3(0.92, 0.42, 0.02); // Slot 0: Necrotic Miasma (Okabe-Ito Vermilion-Orange)
        if (slotNorm < 0.62) return vec3(0.72, 0.44, 0.98); // Slot 1: Wild Surge (High-Blue Periwinkle-Violet)
        if (slotNorm < 0.87) return vec3(0.52, 0.92, 1.00); // Slot 2: Anima Grace (Brilliant Ice-White Sky)
        return vec3(0.18, 0.14, 0.32);                      // Slot 3: Void Haze (Deep Obsidian-Slate Void + silver cross-hatch)
    }

    if (slotNorm < 0.12) return vec3(0.16, 0.86, 0.72);
    if (slotNorm < 0.37) return vec3(0.18, 0.94, 0.28); // Slot 0: Necrotic Miasma (toxic emerald-lime)
    if (slotNorm < 0.62) return vec3(0.98, 0.16, 0.86); // Slot 1: Wild Surge (electric magenta)
    if (slotNorm < 0.87) return vec3(0.24, 0.96, 0.74); // Slot 2: Anima Grace (mint-gold)
    return vec3(0.95, 0.12, 0.24);                      // Slot 3: Void Haze (deep crimson)
}

// Geometric hazard hatching in Colorblind Mode so impurities remain unmistakable even in grayscale!
float evalImpurityPattern(vec2 groundPos, float slotNorm, float time) {
    if (slotNorm < 0.12) return 0.0;
    if (slotNorm < 0.37) {
        // Slot 0 (Necrotic): Diagonal /// hazard stripes
        float stripe = abs(fract((groundPos.x + groundPos.y) * 0.45) - 0.5);
        return smoothstep(0.16, 0.06, stripe) * 0.34 - 0.10;
    }
    if (slotNorm < 0.62) {
        // Slot 1 (Wild Surge): Ripple wave rings
        float wave = sin(groundPos.x * 1.9) * cos(groundPos.y * 1.9 - time * 2.2);
        return wave * 0.20;
    }
    if (slotNorm < 0.87) {
        // Slot 2 (Anima Grace): Beneficial smooth soft halo (no hazard stripes)
        return 0.08;
    }
    // Slot 3 (Void Haze): Crisp XXX diamond cross-hatch with dark obsidian wells
    float dA = abs(fract((groundPos.x + groundPos.y) * 0.50) - 0.5);
    float dB = abs(fract((groundPos.x - groundPos.y) * 0.50) - 0.5);
    float cross = max(smoothstep(0.14, 0.05, dA), smoothstep(0.14, 0.05, dB));
    return cross * 0.42 - 0.22;
}

vec3 evalEngineeringHue(float engCode, float cb) {
    // engCode packed in _ImpurityTex.b:
    // 0.95 = Pipe conduit, 0.80 = Arcane Duct, 0.65 = Filter wall/grate,
    // 0.45 = 0% Sealed barrier, 0.30 = Heavy stone, 0.15 = Wood/semi, 0.0 = Open conductive
    if (cb > 0.5) {
        if (engCode > 0.88) return vec3(0.90, 0.97, 1.00);
        if (engCode > 0.72) return vec3(1.00, 0.90, 0.34);
        if (engCode > 0.56) return vec3(0.36, 0.80, 1.00);
        if (engCode > 0.38) return vec3(0.10, 0.12, 0.20);
        if (engCode > 0.22) return vec3(0.28, 0.34, 0.50);
        if (engCode > 0.08) return vec3(0.86, 0.52, 0.12);
        return vec3(0.22, 0.52, 0.82);
    }
    if (engCode > 0.88) return vec3(0.24, 0.90, 1.00);
    if (engCode > 0.72) return vec3(0.98, 0.78, 0.26);
    if (engCode > 0.56) return vec3(0.32, 0.96, 0.74);
    if (engCode > 0.38) return vec3(0.42, 0.18, 0.56);
    if (engCode > 0.22) return vec3(0.28, 0.34, 0.50);
    if (engCode > 0.08) return vec3(0.76, 0.54, 0.28);
    return vec3(0.18, 0.62, 0.74);
}

vec3 sampleFlowTile(float frame, vec2 uv) {
    vec2 ij = vec2(mod(frame, 8.0), floor(frame / 8.0));
    return texture(_FlowAtlas, (ij + clamp(uv, 0.004, 0.996)) * 0.125).rgb;
}

void main() {
    float mapW = max(1.0, u._MapParams.x);
    float mapH = max(1.0, u._MapParams.y);
    float time = u._MapParams.z;
    float tier = u._MapParams.w; // 1 = Enhanced, 2 = Ultra

    float subMode = u._SubParams.x; // 0 = Flow & Density, 1 = Impurities, 2 = Ducts & Walls
    float baseOpacity = u._SubParams.y;
    float cb = u._SubParams.z;      // 1 = Colorblind-safe palette & hazard hatching

    if (vGround.x < 0.0 || vGround.y < 0.0 || vGround.x > mapW || vGround.y > mapH) discard;

    // Texture2D.SetPixels32 row 0 (z=0) is stored at Vulkan V=1.0 when flipTextureST=false
    vec2 mapUv = vec2(clamp(vGround.x / mapW, 0.0005, 0.9995), clamp(1.0 - vGround.y / mapH, 0.0005, 0.9995));

    vec4 fld = texture(_FieldTex, mapUv);
    if (fld.a <= 0.02) discard;

    // Nearest-texel center lookup for discrete cell states (impurity slot & engineering flags)
    vec2 cellUv = vec2((floor(vGround.x) + 0.5) / mapW, 1.0 - (floor(vGround.y) + 0.5) / mapH);
    vec4 impNearest = texture(_ImpurityTex, cellUv);
    vec4 impSmooth = texture(_ImpurityTex, mapUv);

    float density = fld.r * 2.55;
    vec2 vel = (fld.gb - vec2(0.5)) * 2.0; // -1..+1 cells/step
    float speed = length(vel);

    vec3 col;
    float alpha = baseOpacity * fld.a;

    if (subMode > 1.5) {
        // Ducts & Walls engineering mode
        col = evalEngineeringHue(impNearest.b, cb);
        vec2 cellLocal = fract(vGround) - 0.5;
        float gridEdge = smoothstep(0.40, 0.49, max(abs(cellLocal.x), abs(cellLocal.y)));
        col = mix(col, col * 1.35 + vec3(0.08), gridEdge * 0.38);
        if (impNearest.b > 0.72 && tier >= 1.5) {
            // Animated pressurized pulse inside pipes & arcane ducts!
            float pipePulse = 0.80 + 0.28 * sin((vGround.x + vGround.y) * 2.4 - time * 6.5);
            col *= pipePulse;
        }
    } else if (subMode > 0.5) {
        // Impurities sub-mode
        float impStr = impSmooth.g;
        if (impStr < 0.022) discard;
        vec3 impHue = evalImpurityHue(impNearest.r, cb);
        col = mix(vec3(0.14, 0.18, 0.25), impHue, clamp(impStr * 1.55, 0.0, 1.0));
        if (cb > 0.5) {
            col += evalImpurityPattern(vGround, impNearest.r, time) * clamp(impStr * 1.4, 0.2, 1.0);
        }
        alpha *= clamp(0.42 + impStr * 1.10, 0.0, 1.15);

        if (tier >= 1.5) {
            vec2 adv = vGround * 0.095 - vel * time * 1.45;
            float fClock = mod(time * 12.0, 64.0);
            vec3 caust = mix(sampleFlowTile(floor(fClock), fract(adv)), sampleFlowTile(mod(floor(fClock) + 1.0, 64.0), fract(adv)), fract(fClock));
            col += impHue * (caust.b * 0.45 + caust.r * 0.24) * clamp(impStr * 1.4, 0.0, 1.0);
        }
    } else {
        // Default: Flow & Density topography + dissolved impurity tinting
        col = evalDensityColor(density, cb);
        float impStr = impSmooth.g;
        if (impNearest.r > 0.12 && impStr >= 0.065) {
            vec3 impHue = evalImpurityHue(impNearest.r, cb);
            col = mix(col, impHue, clamp(impStr * 0.62, 0.0, 0.54));
            if (cb > 0.5) {
                col += evalImpurityPattern(vGround, impNearest.r, time) * clamp(impStr * 1.15, 0.0, 0.85);
            }
        }

        // Subtle topographic isoline contours at key mana thresholds (50%, 100%, 135%, 175%)
        float iso = bell(fract(density * 2.5) - 0.5, 0.055) * 0.11;
        col += col * iso;

        if (tier >= 1.5) {
            // ULTRA: Live velocity-advected Navier-Stokes mana caustics & leyline shimmer!
            vec2 flowDir = speed > 0.008 ? (vel / speed) : vec2(0.7, 0.4);
            float advSpeed = clamp(speed * 3.8, 0.18, 1.65);
            vec2 uvA = fract(vGround * 0.062 - flowDir * (time * advSpeed * 0.22));
            vec2 uvB = fract(vGround * 0.115 - flowDir * (time * advSpeed * 0.36) + vec2(0.37, 0.61));
            float fClock = mod(time * 13.5, 64.0);
            vec3 cA = mix(sampleFlowTile(floor(fClock), uvA), sampleFlowTile(mod(floor(fClock) + 1.0, 64.0), uvA), fract(fClock));
            vec3 cB = sampleFlowTile(mod(floor(fClock) + 19.0, 64.0), uvB);

            float caustic = (cA.b * 0.62 + cB.r * 0.38);
            float crestBoost = smoothstep(0.85, 1.65, density);
            col += (col * 0.45 + vec3(0.18, 0.22, 0.30) * crestBoost) * (caustic - 0.22) * (0.42 + 0.45 * crestBoost);

            // Deep vacuum pockets get an eerie dark obsidian absorption vignette
            float vac = 1.0 - smoothstep(0.08, 0.46, density);
            alpha = mix(alpha, min(0.72, alpha * 1.28), vac);
        }
    }

    outColor = vec4(clamp(col, 0.0, 1.0), clamp(alpha, 0.0, 0.85));
}
