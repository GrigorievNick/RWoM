using System;
using System.Collections.Generic;
using RimWorld;
using TorannMagic.Visuals;
using UnityEngine;
using Verse;

namespace TorannMagic.Hud
{
    /// <summary>
    /// [UI-1]: Live In-Grimoire Spell Rehearsal Theater.
    /// Evaluates real TM_VfxDef flipbook atlases, wide glow passes, 2.5D warmup cast circles,
    /// tactical target telegraph, Rank 0-III scaling, and active Visual Aspect tints directly inside IMGUI.
    /// </summary>
    public sealed class TM_SpellRehearsalState
    {
        private struct GuiParticle
        {
            public Vector2 Pos;
            public Vector2 Vel;
            public float Age;
            public float MaxLife;
            public float Size;
        }

        public TMAbilityDef Ability;
        public int PreviewRank = 0;
        public bool NightBackground = true;
        public float CycleStartRealtime = -1f;
        private float lastFrameRealtime = -1f;
        private readonly List<GuiParticle> particles = new List<GuiParticle>(36);
        private uint rng = 0x9E3779B9u;

        public void SetAbility(Pawn caster, TMAbilityDef def)
        {
            if (def == null) return;
            bool changed = Ability != def;
            Ability = def;
            if (changed)
            {
                PreviewRank = caster != null ? TM_SchoolVisualProfile.ResolveAbilityRank(caster, def) : 1;
                Restart();
            }
        }

        public void Restart()
        {
            CycleStartRealtime = Time.realtimeSinceStartup;
            lastFrameRealtime = CycleStartRealtime;
            particles.Clear();
        }

        private float Next01()
        {
            uint x = rng;
            x ^= x << 13; x ^= x >> 17; x ^= x << 5;
            rng = x == 0 ? 1u : x;
            return (rng & 0x00FFFFFFu) / (float)0x01000000u;
        }

        public void StepAndDrawStage(Rect stageRect, Pawn caster, bool allowPopOutButton = true)
        {
            if (Ability == null) return;
            if (CycleStartRealtime < 0f) Restart();

            float now = Time.realtimeSinceStartup;
            float dt = lastFrameRealtime < 0f ? 0.016f : Mathf.Clamp(now - lastFrameRealtime, 0f, 0.05f);
            lastFrameRealtime = now;

            const float cycleLen = 2.75f; // 0..0.68 warmup, 0.68..1.55 flight, 1.55..2.35 impact, 2.35..2.75 pause
            float t = (now - CycleStartRealtime) % cycleLen;

            TM_VisualPalette pal = TM_SchoolVisualProfile.ResolvePalette(caster, Ability, Ability.MainVerb?.defaultProjectile);
            float rankScale = TM_SchoolVisualProfile.RankScaleFactor(PreviewRank);
            PreviewMode mode = ResolvePreviewMode(Ability);
            bool isSelfSpell = mode == PreviewMode.SelfAura;
            bool isSupportAlly = mode == PreviewMode.SupportAlly;
            bool isGroundAoE = mode == PreviewMode.GroundAoE;
            TM_SpellVisualSignature sig = TM_GpuSkillVfxDirector.ResolveSpellSignature(
                Ability, Ability.MainVerb?.defaultProjectile, pal, isProjectileHit: mode == PreviewMode.Projectile);
            float vfxInt = TM_SchoolVisualProfile.EffectiveVfxIntensity();
            bool showWarmup = ModOptions.Settings.Instance?.showWarmupTelegraph != false;
            bool showGround = ModOptions.Settings.Instance?.showAvatarAndGroundVfx != false;

            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            Color prevColor = GUI.color;
            Matrix4x4 prevMatrix = GUI.matrix;

            try
            {
                // Header toolbar (22px) + Arena below
                Rect header = new Rect(stageRect.x, stageRect.y, stageRect.width, 22f);
                Rect arena = new Rect(stageRect.x, stageRect.y + 24f, stageRect.width, Mathf.Max(90f, stageRect.height - 50f));
                Rect footer = new Rect(stageRect.x, arena.yMax + 2f, stageRect.width, 22f);

                // Header: Title & Pop-out button
                Text.Font = GameFont.Tiny;
                GUI.color = Utils.TMIsekaiUI.LabelGold;
                Text.Anchor = TextAnchor.MiddleLeft;
                string hdrTitle = ("TM_VfxPreview_Title".CanTranslate() ? "TM_VfxPreview_Title".Translate().ToString() : "▶ Preview:") + " " + Ability.LabelCap;
                Widgets.Label(new Rect(header.x, header.y, header.width - (allowPopOutButton ? 54f : 26f), 22f), hdrTitle);
                GUI.color = Color.white;

                if (Widgets.ButtonText(new Rect(header.xMax - (allowPopOutButton ? 50f : 24f), header.y + 1f, 23f, 20f), "↻"))
                    Restart();

                if (allowPopOutButton && Widgets.ButtonText(new Rect(header.xMax - 24f, header.y + 1f, 23f, 20f), "⤢"))
                    Window_SpellRehearsal.Open(caster, Ability, PreviewRank);

                // Arena Background (Day vs Night RimWorld tactical grid)
                Widgets.DrawBoxSolid(arena, NightBackground ? new Color(0.06f, 0.08f, 0.12f, 0.98f) : new Color(0.32f, 0.38f, 0.30f, 0.96f));
                GUI.color = new Color(pal.Primary.r, pal.Primary.g, pal.Primary.b, 0.45f);
                Widgets.DrawBox(arena, 1);
                GUI.color = Color.white;

                GUI.BeginGroup(arena);
                try
                {
                    DrawGridLines(arena.width, arena.height, NightBackground);

                    Vector2 casterPos = new Vector2(arena.width * (isSelfSpell ? 0.50f : 0.19f), arena.height * 0.56f);
                    Vector2 dummyPos = new Vector2(arena.width * 0.80f, arena.height * 0.56f);

                    // Try real Waylith GLSL 450 GPU shader stage (Enhanced / Ultra tiers)
                    Texture shaderTex = TM_SpellRehearsalShaderStage.RenderFrame(
                        Ability, pal, sig, mode, PreviewRank, t, cycleLen,
                        arena.width / Mathf.Max(1f, arena.height));
                    bool usingGpu = shaderTex != null;
                    Texture2D haloTex = usingGpu ? null : TM_VfxTextureCache.GetTexture("Vfx/Elements/TMVfx_SoftHalo");
                    Texture2D ringOuter = usingGpu ? null : TM_VfxTextureCache.GetTexture("Vfx/Elements/TMVfx_RuneRingOuter");
                    Texture2D ringOuterGlow = usingGpu ? null : TM_VfxTextureCache.GetTexture("Vfx/Elements/TMVfx_RuneRingOuter_glow");
                    Texture2D ringInner = usingGpu ? null : TM_VfxTextureCache.GetTexture("Vfx/Elements/TMVfx_RuneRingInner");
                    Texture2D reticleTex = usingGpu ? null : TM_VfxTextureCache.GetTexture("Vfx/Elements/TMVfx_TargetReticle");

                    // Draw Caster (live pawn portrait or stylized mage silhouette)
                    DrawCasterFigure(caster, casterPos, pal, t < 0.9f);
                    if (isSupportAlly)
                        DrawAllyFigure(dummyPos, pal, t >= 1.10f && t < 2.10f);
                    else if (mode == PreviewMode.Projectile)
                        DrawTrainingDummy(dummyPos, t >= 1.50f && t < 1.85f);
                    else if (isGroundAoE && !usingGpu && reticleTex != null)
                        DrawRotatedSprite(reticleTex, new Rect(0f, 0f, 1f, 1f), dummyPos + new Vector2(0f, 10f), new Vector2(54f * rankScale, 28f * rankScale), now * 16f, new Color(pal.Primary.r, pal.Primary.g, pal.Primary.b, 0.55f * vfxInt));

                    if (usingGpu)
                    {
                        GUI.color = Color.white;
                        GUI.DrawTexture(new Rect(0f, 0f, arena.width, arena.height), shaderTex, ScaleMode.StretchToFill, alphaBlend: true);

                        // Crisp spell icon badge on target during warmup telegraph
                        if (showWarmup && t < 0.82f && !isSelfSpell && Ability.uiIcon != null && Ability.uiIcon != BaseContent.BadTex)
                        {
                            float fade = t < 0.65f ? Mathf.Clamp01(t / 0.14f) : Mathf.Clamp01(1f - (t - 0.65f) / 0.17f);
                            Vector2 bPos = dummyPos + new Vector2(0f, -26f);
                            GUI.color = new Color(1f, 1f, 1f, 0.85f * fade);
                            GUI.DrawTexture(new Rect(bPos.x - 8f, bPos.y - 8f, 16f, 16f), Ability.uiIcon, ScaleMode.ScaleToFit);
                        }
                    }
                    else
                    {
                        // Classic sprite / flipbook fallback (respecting live graphics settings)
                        if (isSelfSpell && showGround)
                        {
                            Texture2D groundTex = TM_VfxTextureCache.GetTexture("Vfx/Elements/TMVfx_RuneRingOuter");
                            if (groundTex != null)
                            {
                                float gSz = 78f * rankScale * (0.94f + 0.06f * Mathf.Sin(now * 3f));
                                DrawRotatedSprite(groundTex, new Rect(0f, 0f, 1f, 1f), casterPos + new Vector2(0f, 10f), new Vector2(gSz, gSz * 0.52f), now * 22f, new Color(pal.Primary.r, pal.Primary.g, pal.Primary.b, 0.35f * vfxInt));
                            }
                        }

                        // PHASE 1: Warmup 2.5D Standing Cast Circle + Tactical Telegraph (0 .. 0.80s)
                        if (showWarmup && t < 0.82f)
                        {
                            float fade = t < 0.65f ? Mathf.Clamp01(t / 0.14f) : Mathf.Clamp01(1f - (t - 0.65f) / 0.17f);
                            Vector2 handPos = isSelfSpell ? casterPos : (casterPos + new Vector2(22f, -4f));
                            float cDiam = (isSelfSpell ? 58f : 44f) * rankScale;
                            Vector2 standSize = isSelfSpell ? new Vector2(cDiam, cDiam * 0.55f) : new Vector2(cDiam * 0.40f, cDiam);

                            if (ringOuterGlow != null)
                                DrawRotatedSprite(ringOuterGlow, new Rect(0f, 0f, 1f, 1f), handPos, standSize * 1.75f, 0f, new Color(pal.Glow.r, pal.Glow.g, pal.Glow.b, 0.38f * fade * vfxInt));
                            if (ringOuter != null)
                                DrawRotatedSprite(ringOuter, new Rect(0f, 0f, 1f, 1f), handPos, standSize, 0f, new Color(pal.Primary.r, pal.Primary.g, pal.Primary.b, 0.72f * fade * vfxInt));
                            if (PreviewRank >= 2 && ringInner != null)
                                DrawRotatedSprite(ringInner, new Rect(0f, 0f, 1f, 1f), handPos, standSize * 0.82f, 0f, new Color(1f, 1f, 1f, 0.62f * fade * vfxInt));

                            if (!isSelfSpell)
                            {
                                if (haloTex != null)
                                {
                                    float flow = (now * 1.1f) % 1f;
                                    for (int d = 0; d < 4; d++)
                                    {
                                        float u = (d + flow) / 4f;
                                        if (u < 0.1f || u > 0.92f) continue;
                                        Vector2 dp = Vector2.Lerp(handPos, dummyPos, u);
                                        DrawRotatedSprite(haloTex, new Rect(0f, 0f, 1f, 1f), dp, new Vector2(9f, 9f), 0f, new Color(pal.Primary.r, pal.Primary.g, pal.Primary.b, 0.32f * fade * Mathf.Sin(u * Mathf.PI) * vfxInt));
                                    }
                                }
                                if (reticleTex != null)
                                    DrawRotatedSprite(reticleTex, new Rect(0f, 0f, 1f, 1f), dummyPos + new Vector2(0f, 12f), new Vector2(36f, 20f), 0f, new Color(pal.Primary.r, pal.Primary.g, pal.Primary.b, 0.44f * fade * vfxInt));

                                if (Ability.uiIcon != null && Ability.uiIcon != BaseContent.BadTex)
                                {
                                    Vector2 bPos = dummyPos + new Vector2(0f, -26f);
                                    if (haloTex != null)
                                        DrawRotatedSprite(haloTex, new Rect(0f, 0f, 1f, 1f), bPos, new Vector2(24f, 24f), 0f, new Color(0.05f, 0.07f, 0.10f, 0.70f * fade));
                                    GUI.color = new Color(1f, 1f, 1f, 0.85f * fade);
                                    GUI.DrawTexture(new Rect(bPos.x - 8f, bPos.y - 8f, 16f, 16f), Ability.uiIcon, ScaleMode.ScaleToFit);
                                }
                            }
                        }

                        // PHASE 2: Flight / Support Link / Ground Sigil (0.68 .. 1.55s)
                        if (mode == PreviewMode.Projectile && t >= 0.68f && t < 1.55f)
                        {
                            float u = (t - 0.68f) / (1.55f - 0.68f);
                            Vector2 p0 = casterPos + new Vector2(22f, -6f);
                            Vector2 p2 = dummyPos + new Vector2(0f, -4f);
                            Vector2 p1 = (p0 + p2) * 0.5f + new Vector2(0f, -18f);
                            Vector2 pos = (1f - u) * (1f - u) * p0 + 2f * (1f - u) * u * p1 + u * u * p2;
                            Vector2 tang = 2f * (1f - u) * (p1 - p0) + 2f * u * (p2 - p1);
                            float angDeg = Mathf.Atan2(tang.y, tang.x) * Mathf.Rad2Deg + 90f;

                            ResolveFlightElement(pal.FlightVfxDefName, pal.School, out string basePath, out string glowPath, out int cols, out int rows, out int frames);
                            Texture2D fBase = TM_VfxTextureCache.GetTexture(basePath);
                            Texture2D fGlow = TM_VfxTextureCache.GetTexture(glowPath);
                            int fIdx = Mathf.FloorToInt(now * 24f) % Mathf.Max(1, frames);
                            Rect uv = TM_VfxTextureCache.GetFrameUvRect(fIdx, cols, rows, frames);

                            Vector2 bSize = new Vector2(26f, 44f) * rankScale;
                            if (fGlow != null)
                                DrawRotatedSprite(fGlow, uv, pos, bSize * 1.85f, angDeg, new Color(pal.Glow.r, pal.Glow.g, pal.Glow.b, 0.65f * vfxInt));
                            if (fBase != null)
                                DrawRotatedSprite(fBase, uv, pos, bSize, angDeg, new Color(pal.Primary.r, pal.Primary.g, pal.Primary.b, 0.95f * vfxInt));

                            if (dt > 0f && particles.Count < 32)
                            {
                                float a = Next01() * Mathf.PI * 2f;
                                float spd = 18f + Next01() * 38f;
                                particles.Add(new GuiParticle
                                {
                                    Pos = pos,
                                    Vel = new Vector2(Mathf.Cos(a) * spd, Mathf.Sin(a) * spd),
                                    Age = 0f,
                                    MaxLife = 0.24f + Next01() * 0.18f,
                                    Size = (4f + Next01() * 4f) * Mathf.Sqrt(rankScale)
                                });
                            }
                        }
                        else if (isSupportAlly && t >= 0.68f && t < 1.85f)
                        {
                            float u = Mathf.Clamp01((t - 0.68f) / 0.55f);
                            float fade = t < 1.50f ? 1f : Mathf.Clamp01(1f - (t - 1.50f) / 0.35f);
                            Vector2 p0 = casterPos + new Vector2(20f, -4f);
                            Vector2 p2 = dummyPos + new Vector2(0f, -4f);
                            float len = Vector2.Distance(p0, p2) * u;
                            float ang = Mathf.Atan2(p2.y - p0.y, p2.x - p0.x) * Mathf.Rad2Deg;
                            if (haloTex != null)
                                DrawRotatedSprite(haloTex, new Rect(0f, 0f, 1f, 1f), Vector2.Lerp(p0, p2, u * 0.5f), new Vector2(len + 14f, 12f * rankScale), ang, new Color(pal.Glow.r, pal.Glow.g, pal.Glow.b, 0.45f * fade * vfxInt));
                            if (ringOuter != null)
                                DrawRotatedSprite(ringOuter, new Rect(0f, 0f, 1f, 1f), dummyPos + new Vector2(0f, 10f), new Vector2(56f * rankScale, 28f * rankScale), now * 35f, new Color(pal.Primary.r, pal.Primary.g, pal.Primary.b, 0.68f * fade * u * vfxInt));
                            if (dt > 0f && particles.Count < 24 && u > 0.35f)
                            {
                                particles.Add(new GuiParticle
                                {
                                    Pos = dummyPos + new Vector2((Next01() - 0.5f) * 26f, 12f),
                                    Vel = new Vector2((Next01() - 0.5f) * 10f, -26f - Next01() * 20f),
                                    Age = 0f,
                                    MaxLife = 0.45f + Next01() * 0.25f,
                                    Size = 5f + Next01() * 4f
                                });
                            }
                        }
                        else if (isGroundAoE && t >= 0.68f && t < 1.80f)
                        {
                            float u = Mathf.Clamp01((t - 0.68f) / 0.85f);
                            float fade = t < 1.45f ? Mathf.Clamp01((t - 0.68f) / 0.20f) : Mathf.Clamp01(1f - (t - 1.45f) / 0.35f);
                            Vector2 gPos = dummyPos + new Vector2(0f, 8f);
                            float rad = 64f * rankScale * (0.45f + 0.55f * u);
                            if (ringOuterGlow != null)
                                DrawRotatedSprite(ringOuterGlow, new Rect(0f, 0f, 1f, 1f), gPos, new Vector2(rad * 1.4f, rad * 0.72f), -now * 18f, new Color(pal.Glow.r, pal.Glow.g, pal.Glow.b, 0.45f * fade * vfxInt));
                            if (ringOuter != null)
                                DrawRotatedSprite(ringOuter, new Rect(0f, 0f, 1f, 1f), gPos, new Vector2(rad, rad * 0.52f), now * 28f, new Color(pal.Primary.r, pal.Primary.g, pal.Primary.b, 0.78f * fade * vfxInt));
                            if (haloTex != null)
                                DrawRotatedSprite(haloTex, new Rect(0f, 0f, 1f, 1f), dummyPos + new Vector2(0f, -12f * u), new Vector2(28f * rankScale, 58f * rankScale * (0.4f + 0.6f * u)), 0f, new Color(pal.Glow.r, pal.Glow.g, pal.Glow.b, 0.40f * fade * vfxInt));
                        }

                        // PHASE 3: Impact / Aura Burst
                        float impStart = isSelfSpell ? 0.72f : 1.55f;
                        float impDur = 0.72f;
                        if (!isSupportAlly && t >= impStart && t < impStart + impDur)
                        {
                            float it = (t - impStart) / impDur;
                            Vector2 impPos = isSelfSpell ? casterPos : (dummyPos + new Vector2(0f, -4f));
                            int bFrame = Mathf.Clamp(Mathf.FloorToInt(it * 16f), 0, 15);
                            Rect bUv = TM_VfxTextureCache.GetFrameUvRect(bFrame, 4, 4, 16);

                            Texture2D bBase = TM_VfxTextureCache.GetTexture("Vfx/Elements/TMVfx_ImpactBurst");
                            Texture2D bGlow = TM_VfxTextureCache.GetTexture("Vfx/Elements/TMVfx_ImpactBurst_glow");
                            float sz = 68f * rankScale * (0.65f + 0.50f * TM_VfxTrack.ApplyEase(TM_VfxEase.OutExpo, it));
                            float alpha = (1f - TM_VfxTrack.ApplyEase(TM_VfxEase.InQuad, it)) * vfxInt;

                            if (bGlow != null)
                                DrawRotatedSprite(bGlow, bUv, impPos, new Vector2(sz * 1.85f, sz * 1.85f), 0f, new Color(pal.Glow.r, pal.Glow.g, pal.Glow.b, 0.58f * alpha));
                            if (bBase != null)
                                DrawRotatedSprite(bBase, bUv, impPos, new Vector2(sz, sz), 0f, new Color(pal.Primary.r, pal.Primary.g, pal.Primary.b, 0.90f * alpha));

                            if (PreviewRank >= 3 && ringOuter != null)
                                DrawRotatedSprite(ringOuter, new Rect(0f, 0f, 1f, 1f), impPos, new Vector2(sz * 1.15f, sz * 0.75f), it * 55f, new Color(pal.Primary.r, pal.Primary.g, pal.Primary.b, 0.55f * alpha));
                        }

                        // Step & draw GUI sparks
                        if (haloTex != null)
                        {
                            for (int i = particles.Count - 1; i >= 0; i--)
                            {
                                GuiParticle p = particles[i];
                                p.Age += dt;
                                if (p.Age >= p.MaxLife) { particles.RemoveAt(i); continue; }
                                p.Vel *= Mathf.Clamp01(1f - 3.5f * dt);
                                p.Pos += p.Vel * dt;
                                particles[i] = p;

                                float k = p.Age / p.MaxLife;
                                Color pc = Color.Lerp(Color.white, pal.Primary, k);
                                pc.a = (1f - k) * 0.80f * vfxInt;
                                float s = p.Size * (1f - 0.4f * k);
                                DrawRotatedSprite(haloTex, new Rect(0f, 0f, 1f, 1f), p.Pos, new Vector2(s, s), 0f, pc);
                            }
                        }
                    }

                    // Active VFX tier & shader signature badge (top-right inside arena)
                    string tierTag = usingGpu
                        ? (TM_WaylithShaderEngine.ActiveTier == ModOptions.VfxQualityTier.Ultra ? "Ultra GPU" : "Enhanced GPU")
                        : "Classic";
                    string badgeText = usingGpu ? $"{tierTag} · {sig.Mode}" : tierTag;
                    Vector2 badgeSize = Text.CalcSize(badgeText);
                    Rect badgeRect = new Rect(arena.width - badgeSize.x - 16f, 4f, badgeSize.x + 10f, 18f);
                    Widgets.DrawBoxSolid(badgeRect, new Color(0.05f, 0.07f, 0.11f, 0.72f));
                    GUI.color = usingGpu ? new Color(0.76f, 0.92f, 1f, 0.95f) : new Color(0.80f, 0.83f, 0.88f, 0.88f);
                    Text.Anchor = TextAnchor.MiddleCenter;
                    Widgets.Label(badgeRect, badgeText);
                    Text.Anchor = TextAnchor.UpperLeft;

                    // Aspect badge inside corner if overridden
                    if (!string.IsNullOrEmpty(pal.AspectDefName))
                    {
                        var asp = DefDatabase<TM_ElementalAspectDef>.GetNamedSilentFail(pal.AspectDefName);
                        string aLbl = asp != null ? asp.LabelCap.ToString() : pal.AspectDefName;
                        GUI.color = new Color(pal.Primary.r, pal.Primary.g, pal.Primary.b, 0.92f);
                        Text.Anchor = TextAnchor.UpperLeft;
                        Widgets.Label(new Rect(6f, 4f, arena.width - 12f, 18f), "✦ " + aLbl);
                    }
                }
                finally
                {
                    GUI.matrix = prevMatrix;
                    GUI.EndGroup();
                }

                // Footer controls: Rank [0] [I] [II] [III] + Day/Night toggle
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleLeft;
                GUI.color = new Color(0.70f, 0.74f, 0.82f);
                string rTitle = "TM_VfxPreview_Rank".CanTranslate() ? "TM_VfxPreview_Rank".Translate().ToString() : "Rank:";
                Widgets.Label(new Rect(footer.x, footer.y, 44f, 20f), rTitle);

                string[] numerals = { "0", "I", "II", "III" };
                float bx = footer.x + 44f;
                for (int r = 0; r <= 3; r++)
                {
                    Rect br = new Rect(bx, footer.y + 1f, 26f, 20f);
                    bool sel = PreviewRank == r;
                    if (sel)
                        Widgets.DrawBoxSolid(br, new Color(pal.Primary.r * 0.45f, pal.Primary.g * 0.45f, pal.Primary.b * 0.45f, 0.92f));
                    GUI.color = sel ? Color.white : new Color(0.75f, 0.78f, 0.84f);
                    if (Widgets.ButtonText(br, numerals[r]))
                        PreviewRank = r;
                    bx += 29f;
                }

                GUI.color = Color.white;
                string dnLabel = NightBackground ? "🌙" : "☀";
                if (Widgets.ButtonText(new Rect(footer.xMax - 28f, footer.y + 1f, 27f, 20f), dnLabel))
                    NightBackground = !NightBackground;
            }
            finally
            {
                GUI.matrix = prevMatrix;
                Text.Font = prevFont;
                Text.Anchor = prevAnchor;
                GUI.color = prevColor;
            }
        }

        public enum PreviewMode { SelfAura, SupportAlly, GroundAoE, Projectile }

        public static PreviewMode ResolvePreviewMode(TMAbilityDef def)
        {
            if (def?.MainVerb == null) return PreviewMode.SelfAura;
            var mv = def.MainVerb;
            string projName = mv.defaultProjectile?.defName ?? string.Empty;
            bool dummyProj = string.IsNullOrEmpty(projName) || projName == "Projectile_Default" || projName == "TM_Paladin_Heal" || projName.StartsWith("Projectile_Spawn", StringComparison.OrdinalIgnoreCase);
            var tp = mv.targetParams;
            bool canPawns = tp == null || tp.canTargetPawns;
            bool canSelf = tp != null && tp.canTargetSelf;
            bool canLoc = tp != null && tp.canTargetLocations;
            string dn = def.defName ?? string.Empty;

            if (mv.range <= 0.1f || mv.AbilityTargetCategory == AbilityUser.AbilityTargetCategory.TargetSelf || def.upkeepEnergyCost > 0.001f || def.abilityHediff != null)
                return PreviewMode.SelfAura;
            if (!mv.isViolent && canPawns && (dummyProj || dn.Contains("Heal") || dn.Contains("Purify") || dn.Contains("Cure") || dn.Contains("Regenerat") || dn.Contains("TransferMana") || dn.Contains("Shield") || dn.Contains("Soothe") || dn.Contains("Bless") || dn.Contains("Mend")))
                return PreviewMode.SupportAlly;
            if ((canLoc && !canPawns) || (canLoc && dummyProj && !mv.isViolent) || dn.Contains("Summon") || dn.Contains("Storm") || dn.Contains("Circle") || dn.Contains("Rain") || dn.Contains("Blizzard") || dn.Contains("Trap") || dn.Contains("Heater") || dn.Contains("Cooler") || dn.Contains("Sunlight") || dn.Contains("PowerNode"))
                return PreviewMode.GroundAoE;
            if (canSelf && !canPawns && !canLoc)
                return PreviewMode.SelfAura;
            return PreviewMode.Projectile;
        }

        private static void ResolveFlightElement(string flightVfxDefName, TM_VisualSchool school, out string basePath, out string glowPath, out int cols, out int rows, out int frames)
        {
            if (flightVfxDefName == "TM_Vfx_ShardFlight" || school == TM_VisualSchool.Ice)
            {
                basePath = "Vfx/Elements/TMVfx_FrostShard";
                glowPath = "Vfx/Elements/TMVfx_FrostShard_glow";
                cols = 4; rows = 2; frames = 8;
            }
            else if (flightVfxDefName == "TM_Vfx_LightningFlight" || school == TM_VisualSchool.Lightning)
            {
                basePath = "Vfx/Elements/TMVfx_LightningArc";
                glowPath = "Vfx/Elements/TMVfx_LightningArc_glow";
                cols = 4; rows = 2; frames = 8;
            }
            else
            {
                basePath = "Vfx/Elements/TMVfx_BoltComet";
                glowPath = "Vfx/Elements/TMVfx_BoltComet_glow";
                cols = 8; rows = 2; frames = 16;
            }
        }

        private static void DrawAllyFigure(Vector2 center, TM_VisualPalette pal, bool blessed)
        {
            Widgets.DrawBoxSolid(new Rect(center.x - 11f, center.y + 16f, 22f, 5f), new Color(0f, 0f, 0f, 0.36f));
            Color robe = blessed ? Color.Lerp(new Color(0.28f, 0.56f, 0.44f, 0.95f), pal.Primary, 0.45f) : new Color(0.28f, 0.48f, 0.42f, 0.95f);
            Color skin = blessed ? new Color(0.98f, 0.92f, 0.80f, 1f) : new Color(0.90f, 0.78f, 0.66f, 1f);
            Widgets.DrawBoxSolid(new Rect(center.x - 8f, center.y - 8f, 16f, 24f), robe);
            Widgets.DrawBoxSolid(new Rect(center.x - 6f, center.y - 21f, 12f, 12f), skin);
        }

        private static void DrawGridLines(float w, float h, bool night)
        {
            Color gc = night ? new Color(1f, 1f, 1f, 0.045f) : new Color(0f, 0f, 0f, 0.08f);
            for (float x = 28f; x < w; x += 28f)
                Widgets.DrawBoxSolid(new Rect(x, 0f, 1f, h), gc);
            for (float y = 28f; y < h; y += 28f)
                Widgets.DrawBoxSolid(new Rect(0f, y, w, 1f), gc);
        }

        private static void DrawCasterFigure(Pawn caster, Vector2 center, TM_VisualPalette pal, bool castingGlow)
        {
            Widgets.DrawBoxSolid(new Rect(center.x - 12f, center.y + 16f, 24f, 5f), new Color(0f, 0f, 0f, 0.36f));
            if (castingGlow)
            {
                Texture2D halo = TM_VfxTextureCache.GetTexture("Vfx/Elements/TMVfx_SoftHalo");
                if (halo != null)
                    DrawRotatedSprite(halo, new Rect(0f, 0f, 1f, 1f), center, new Vector2(54f, 54f), 0f, new Color(pal.Glow.r, pal.Glow.g, pal.Glow.b, 0.35f));
            }

            if (caster != null && !caster.Destroyed)
            {
                RenderTexture rt = PortraitsCache.Get(caster, new Vector2(48f, 60f), Rot4.East);
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(center.x - 24f, center.y - 34f, 48f, 60f), rt, ScaleMode.ScaleToFit);
            }
            else
            {
                Widgets.DrawBoxSolid(new Rect(center.x - 8f, center.y - 8f, 16f, 24f), new Color(pal.Primary.r * 0.7f, pal.Primary.g * 0.7f, pal.Primary.b * 0.7f, 0.95f));
                Widgets.DrawBoxSolid(new Rect(center.x - 6f, center.y - 21f, 12f, 12f), new Color(0.92f, 0.80f, 0.68f, 1f));
            }
        }

        private static void DrawTrainingDummy(Vector2 center, bool hitFlash)
        {
            Widgets.DrawBoxSolid(new Rect(center.x - 11f, center.y + 16f, 22f, 5f), new Color(0f, 0f, 0f, 0.36f));
            Color body = hitFlash ? new Color(1f, 0.88f, 0.75f, 1f) : new Color(0.46f, 0.38f, 0.28f, 0.95f);
            Widgets.DrawBoxSolid(new Rect(center.x - 2f, center.y + 4f, 4f, 14f), new Color(0.32f, 0.24f, 0.16f));
            Widgets.DrawBoxSolid(new Rect(center.x - 13f, center.y - 5f, 26f, 4f), new Color(0.36f, 0.28f, 0.18f));
            Widgets.DrawBoxSolid(new Rect(center.x - 8f, center.y - 10f, 16f, 18f), body);
            Widgets.DrawBoxSolid(new Rect(center.x - 5.5f, center.y - 22f, 11f, 11f), body);
        }

        private static void DrawRotatedSprite(Texture2D tex, Rect uv, Vector2 center, Vector2 size, float angleDeg, Color col)
        {
            if (tex == null || col.a <= 0.004f) return;
            Matrix4x4 saved = GUI.matrix;
            Color savedCol = GUI.color;
            if (Mathf.Abs(angleDeg) > 0.05f)
                GUIUtility.RotateAroundPivot(angleDeg, center);
            GUI.color = col;
            GUI.DrawTextureWithTexCoords(new Rect(center.x - size.x * 0.5f, center.y - size.y * 0.5f, size.x, size.y), tex, uv);
            GUI.color = savedCol;
            GUI.matrix = saved;
        }
    }

    public sealed class Window_SpellRehearsal : Window
    {
        private readonly Pawn caster;
        private readonly TM_SpellRehearsalState theater = new TM_SpellRehearsalState();

        public override Vector2 InitialSize => new Vector2(540f, 350f);

        public Window_SpellRehearsal(Pawn caster, TMAbilityDef ability, int initialRank)
        {
            this.caster = caster;
            theater.SetAbility(caster, ability);
            theater.PreviewRank = Mathf.Clamp(initialRank, 0, 3);
            doCloseX = true;
            closeOnCancel = true;
            absorbInputAroundWindow = false;
            draggable = true;
            forcePause = false;
        }

        public static void Open(Pawn caster, TMAbilityDef ability, int rank = -1)
        {
            if (ability == null || Find.WindowStack == null) return;
            var wins = Find.WindowStack.Windows;
            for (int i = wins.Count - 1; i >= 0; i--)
                if (wins[i] is Window_SpellRehearsal)
                    Find.WindowStack.TryRemove(wins[i], doCloseSound: false);

            int r = rank >= 0 ? rank : (caster != null ? TM_SchoolVisualProfile.ResolveAbilityRank(caster, ability) : 1);
            Find.WindowStack.Add(new Window_SpellRehearsal(caster, ability, r));
        }

        public override void DoWindowContents(Rect inRect)
        {
            theater.StepAndDrawStage(inRect, caster, allowPopOutButton: false);
        }
    }
}
