using System;
using TorannMagic.ModOptions;
using TorannMagic.Visuals;
using UnityEngine;
using Verse;

namespace TorannMagic.Hud
{
    /// <summary>
    /// Offscreen RenderTexture stage that executes RWoM's real Waylith GLSL 450 shaders
    /// (GroundSanctuary, ArcaneSigil, ProjectileWake, EnergyBeam, MartialArc, PlumeEruption, Ejecta)
    /// directly inside the Grimoire Spell Rehearsal Theater while respecting live VFX quality settings.
    /// Degrades silently to null/false when running in Classic tier, headless tests, or without shader support.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class TM_SpellRehearsalShaderStage
    {
        private const int PreviewLayer = 30;
        private const int RtWidth = 512;
        private const int RtHeight = 288;
        private const float HalfSpanZ = 4.2f;
        private static readonly Vector3 StageOrigin = new Vector3(0f, 0f, 0f);

        private static GameObject camGo;
        private static Camera previewCam;
        private static RenderTexture previewRt;
        private static bool permanentlyDisabled;
        private static int lastRenderFrame = -1;
        private static TMAbilityDef lastRenderAbility;

        public static bool IsShaderPreviewActive
            => !permanentlyDisabled
               && UnityData.IsInMainThread
               && TM_WaylithShaderEngine.UseGpuShaders
               && (TM_WaylithShaderEngine.PlumeEruptionMat != null
                   || TM_WaylithShaderEngine.ArcaneSigilMat != null
                   || TM_WaylithShaderEngine.ProjectileWakeMat != null);

        public static Texture RenderFrame(
            TMAbilityDef ability,
            TM_VisualPalette pal,
            TM_SpellVisualSignature sig,
            TM_SpellRehearsalState.PreviewMode mode,
            int rank,
            float cycleTime,
            float cycleLen,
            float arenaAspect)
        {
            if (permanentlyDisabled || !UnityData.IsInMainThread || !TM_WaylithShaderEngine.UseGpuShaders || ability == null)
                return null;

            try
            {
                if (!EnsureStageReady(arenaAspect))
                    return null;

                if (Event.current != null && Event.current.type != EventType.Repaint && previewRt != null && previewRt.IsCreated())
                    return previewRt;

                float now = Time.realtimeSinceStartup;
                if (Time.frameCount == lastRenderFrame && ability == lastRenderAbility && previewRt != null && previewRt.IsCreated())
                    return previewRt;
                lastRenderFrame = Time.frameCount;
                lastRenderAbility = ability;

                TM_WaylithShaderEngine.PrewarmIfNeeded(StageOrigin);

                float intensity = TM_SchoolVisualProfile.EffectiveVfxIntensity();
                float tierVal = TM_WaylithShaderEngine.TierShaderValue;
                bool isUltra = TM_WaylithShaderEngine.ActiveTier == VfxQualityTier.Ultra;
                bool showWarmup = Settings.Instance?.showWarmupTelegraph != false;
                bool showGround = Settings.Instance?.showAvatarAndGroundVfx != false;
                float rankScale = TM_SchoolVisualProfile.RankScaleFactor(rank);
                int seed = Mathf.Abs((ability.defName ?? "spell").GetHashCode()) & 127;

                float halfZ = HalfSpanZ;
                float halfX = halfZ * Mathf.Clamp(arenaAspect, 1.1f, 3.0f);
                previewCam.orthographicSize = halfZ;
                previewCam.aspect = Mathf.Clamp(arenaAspect, 1.1f, 3.0f);

                bool isSelf = mode == TM_SpellRehearsalState.PreviewMode.SelfAura;
                bool isSupport = mode == TM_SpellRehearsalState.PreviewMode.SupportAlly;
                bool isGround = mode == TM_SpellRehearsalState.PreviewMode.GroundAoE;
                bool isMartial = pal.School == TM_VisualSchool.Martial;

                Vector3 casterPos = new Vector3(isSelf ? 0f : -halfX * 0.62f, 0f, -0.35f);
                Vector3 targetPos = new Vector3(halfX * 0.60f, 0f, -0.35f);
                Vector3 handPos = isSelf ? casterPos : casterPos + new Vector3(0.95f, 0f, 0.10f);
                float t = cycleTime;

                var block = TM_WaylithShaderEngine.SharedBlock;
                bool drewAny = false;

                // 1. Under-caster ground sanctuary (honors showAvatarAndGroundVfx)
                if (showGround && isSelf)
                {
                    Material gMat = TM_WaylithShaderEngine.GroundSanctuaryMat;
                    if (gMat != null)
                    {
                        float r = 2.1f * rankScale * (0.94f + 0.06f * Mathf.Sin(now * 2.6f));
                        QueueZone(gMat, casterPos, -0.3f, r, TM_GpuZoneMode.RadiantTotemNode, 1.0f + rank * 0.35f,
                            sig.Primary, sig.Glow, 0.58f * intensity, tierVal, now, block);
                        drewAny = true;
                    }
                }

                // 2. Warmup arcane sigil & target reticle (honors showWarmupTelegraph)
                if (showWarmup && t < 0.88f)
                {
                    Material sMat = TM_WaylithShaderEngine.ArcaneSigilMat;
                    if (sMat != null)
                    {
                        float fade = t < 0.66f ? Mathf.Clamp01(t / 0.15f) : Mathf.Clamp01(1f - (t - 0.66f) / 0.22f);
                        float sigR = (isSelf ? 2.2f : 1.35f) * rankScale;
                        QueueZone(sMat, isSelf ? casterPos : handPos, 0.02f, sigR, TM_GpuZoneMode.RadiantTotemNode,
                            1.0f + rank * 0.4f, sig.Primary, sig.Glow, 0.80f * fade * intensity, tierVal, now, block);
                        drewAny = true;

                        if (!isSelf)
                        {
                            QueueZone(sMat, targetPos, 0.01f, 1.15f * rankScale, TM_GpuZoneMode.ShieldDome,
                                1.0f, sig.Primary, sig.Glow, 0.48f * fade * intensity, tierVal, now, block);
                        }
                    }
                }

                // 3. Flight wake / Energy Beam / Martial Crescent Arc / Ground AoE Zone
                if (isMartial && t >= 0.60f && t < 1.85f)
                {
                    Material arcMat = TM_WaylithShaderEngine.MartialArcMat;
                    if (arcMat != null)
                    {
                        float life01 = Mathf.Clamp01((t - 0.60f) / 0.65f);
                        if (t < 1.25f)
                        {
                            float radius = 2.4f * rankScale;
                            Vector3 pos = targetPos + new Vector3(0f, 0.12f, 0f);
                            float extent = radius * 3.1f + 1.2f;
                            block.Clear();
                            block.SetVector(TM_WaylithShaderEngine.PropArc, new Vector4(pos.x, pos.z, radius, 0f));
                            block.SetVector(TM_WaylithShaderEngine.PropStyle, new Vector4(tierVal, 2.2f, life01, seed + 1f));
                            block.SetVector(TM_WaylithShaderEngine.PropPrimary, new Vector4(sig.Primary.r, sig.Primary.g, sig.Primary.b, Mathf.Clamp(intensity, 0.25f, 1.25f)));
                            block.SetVector(TM_WaylithShaderEngine.PropGlow, new Vector4(sig.Glow.r, sig.Glow.g, sig.Glow.b, 1f));
                            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(extent, 1f, extent)), arcMat, PreviewLayer, previewCam, 0, block);
                            drewAny = true;
                        }
                    }
                }
                else if (mode == TM_SpellRehearsalState.PreviewMode.Projectile && t >= 0.66f && t < 1.56f)
                {
                    float u = Mathf.Clamp01((t - 0.66f) / 0.90f);
                    float tailU = Mathf.Max(0f, u - 0.42f);
                    Vector3 head = EvalArc(handPos, targetPos, u);
                    Vector3 tail = EvalArc(handPos, targetPos, tailU);
                    Material wakeMat = TM_WaylithShaderEngine.ProjectileWakeMat;
                    if (wakeMat != null)
                    {
                        Vector3 delta = head - tail;
                        delta.y = 0f;
                        float dist = Mathf.Max(0.45f, delta.magnitude);
                        Vector3 dir = delta.sqrMagnitude > 1e-4f ? (delta / delta.magnitude) : Vector3.right;
                        Vector3 mid = (tail + head) * 0.5f;
                        mid.y = 0.08f;
                        float wScale = 0.72f * rankScale;
                        float quadW = Mathf.Max(3.6f, wScale * 4.2f);
                        float quadL = dist + Mathf.Max(3.2f, wScale * 3.6f);
                        block.Clear();
                        block.SetVector(TM_WaylithShaderEngine.PropEnds, new Vector4(tail.x, tail.z, head.x, head.z));
                        block.SetVector(TM_WaylithShaderEngine.PropStyle, new Vector4(tierVal, wScale, now, seed + 1f));
                        block.SetVector(TM_WaylithShaderEngine.PropPrimary, new Vector4(sig.Primary.r, sig.Primary.g, sig.Primary.b, Mathf.Clamp(intensity, 0.25f, 1.25f)));
                        block.SetVector(TM_WaylithShaderEngine.PropGlow, new Vector4(sig.Glow.r, sig.Glow.g, sig.Glow.b, 1f));
                        Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(mid, Quaternion.LookRotation(dir), new Vector3(quadW, 1f, quadL)), wakeMat, PreviewLayer, previewCam, 0, block);
                        drewAny = true;
                    }
                }
                else if (isSupport && t >= 0.65f && t < 2.05f)
                {
                    Material beamMat = TM_WaylithShaderEngine.EnergyBeamMat;
                    if (beamMat != null)
                    {
                        float age = t - 0.65f;
                        float rel = age > 1.10f ? (age - 1.10f) : -1f;
                        Vector3 delta = targetPos - handPos;
                        delta.y = 0f;
                        float dist = Mathf.Max(0.4f, delta.magnitude);
                        Vector3 mid = (handPos + targetPos) * 0.5f;
                        mid.y = 0.12f;
                        float wScale = 0.62f * rankScale;
                        float quadW = Mathf.Max(4.2f, wScale * 5.2f);
                        float quadL = dist + Mathf.Max(6.5f, wScale * 4.5f);
                        block.Clear();
                        block.SetVector(TM_WaylithShaderEngine.PropEnds, new Vector4(handPos.x, handPos.z, targetPos.x, targetPos.z));
                        block.SetVector(TM_WaylithShaderEngine.PropState, new Vector4(Mathf.Max(0.18f, age + 0.16f), rel, wScale, 2.0f));
                        block.SetVector(TM_WaylithShaderEngine.PropStyle, new Vector4(tierVal, (float)pal.School, rankScale, seed + 1f));
                        block.SetVector(TM_WaylithShaderEngine.PropPrimary, new Vector4(sig.Primary.r, sig.Primary.g, sig.Primary.b, Mathf.Clamp(intensity, 0.25f, 1.25f)));
                        block.SetVector(TM_WaylithShaderEngine.PropGlow, new Vector4(sig.Glow.r, sig.Glow.g, sig.Glow.b, 1f));
                        Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(mid, Quaternion.LookRotation(delta / dist), new Vector3(quadW, 1f, quadL)), beamMat, PreviewLayer, previewCam, 0, block);
                        drewAny = true;
                    }
                    Material sMat = TM_WaylithShaderEngine.ArcaneSigilMat;
                    if (sMat != null)
                    {
                        float fade = t < 1.75f ? Mathf.Clamp01((t - 0.65f) / 0.25f) : Mathf.Clamp01(1f - (t - 1.75f) / 0.30f);
                        QueueZone(sMat, targetPos, 0.05f, 1.85f * rankScale, TM_GpuZoneMode.ShieldDome, 1.0f + rank * 0.35f,
                            sig.Primary, sig.Glow, 0.62f * fade * intensity, tierVal, now, block);
                    }
                }
                else if (isGround && t >= 0.62f && t < 2.35f)
                {
                    Material zMat = TM_WaylithShaderEngine.ArcaneSigilMat;
                    if (zMat != null)
                    {
                        float fade = t < 1.95f ? Mathf.Clamp01((t - 0.62f) / 0.28f) : Mathf.Clamp01(1f - (t - 1.95f) / 0.40f);
                        TM_GpuZoneMode zMode = ResolvePreviewZoneMode(ability);
                        QueueZone(zMat, targetPos, 0.06f, 2.75f * rankScale, zMode, 1.0f + rank * 0.5f,
                            sig.Primary, sig.Glow, 0.88f * fade * intensity, tierVal, now, block);
                        drewAny = true;
                    }
                }
                else if (isSelf && t >= 0.55f && t < 2.30f)
                {
                    Material zMat = TM_WaylithShaderEngine.ArcaneSigilMat;
                    if (zMat != null)
                    {
                        float fade = t < 1.85f ? Mathf.Clamp01((t - 0.55f) / 0.25f) : Mathf.Clamp01(1f - (t - 1.85f) / 0.45f);
                        TM_GpuZoneMode zMode = ResolvePreviewZoneMode(ability);
                        QueueZone(zMat, casterPos, 0.08f, 2.30f * rankScale, zMode, 1.0f + rank * 0.45f,
                            sig.Primary, sig.Glow, 0.78f * fade * intensity, tierVal, now, block);
                        drewAny = true;
                    }
                }

                // 4. Bespoke GPU Impact Plume (all 16 TM_GpuImpactMode shader geometries!)
                float impStart = isSelf ? 0.72f : (isMartial ? 0.88f : 1.50f);
                float impDur = Mathf.Clamp(0.88f * sig.DurationFactor, 0.65f, 1.15f);
                if (t >= impStart && t < impStart + impDur)
                {
                    Material pMat = TM_WaylithShaderEngine.PlumeEruptionMat;
                    if (pMat != null)
                    {
                        float life01 = Mathf.Clamp01((t - impStart) / impDur);
                        Vector3 impPos = isSelf ? casterPos : targetPos + new Vector3(0f, 0f, -0.35f);
                        impPos.y = 0.20f;
                        float radius = Mathf.Clamp(1.55f * sig.RadiusFactor * rankScale, 1.15f, 3.0f);
                        float extent = radius * 3.2f + 1.8f;
                        float dirRad = (isSelf ? 0f : 90f) * Mathf.Deg2Rad;

                        block.Clear();
                        block.SetVector(TM_WaylithShaderEngine.PropStage, new Vector4(impPos.x, impPos.z, life01, radius));
                        block.SetVector(TM_WaylithShaderEngine.PropStyle, new Vector4(tierVal, (float)pal.School, now, seed + 1f));
                        block.SetVector(TM_WaylithShaderEngine.PropPrimary, new Vector4(sig.Primary.r, sig.Primary.g, sig.Primary.b, Mathf.Clamp(intensity, 0.25f, 1.25f)));
                        block.SetVector(TM_WaylithShaderEngine.PropGlow, new Vector4(sig.Glow.r, sig.Glow.g, sig.Glow.b, 1f));
                        block.SetVector(TM_WaylithShaderEngine.PropSpellSig, new Vector4((float)sig.Mode, dirRad, sig.Symmetry, sig.Twist));
                        Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(impPos, Quaternion.identity, new Vector3(extent, 1f, extent)), pMat, PreviewLayer, previewCam, 0, block);
                        drewAny = true;
                    }

                    // 5. Ultra-tier GPU Ballistic Ejecta (sparks, embers, shards)
                    if (isUltra && (sig.EmitBallisticEjecta || sig.Mode == TM_GpuImpactMode.ExplosivePlume || sig.Mode == TM_GpuImpactMode.HighVoltageLichtenberg))
                    {
                        Material ejMat = TM_WaylithShaderEngine.EjectaMat;
                        Mesh ejMesh = TM_WaylithShaderEngine.GetPooledEjectaMesh(seed);
                        if (ejMat != null && ejMesh != null)
                        {
                            float age = t - impStart;
                            Vector3 ejPos = isSelf ? casterPos : targetPos;
                            ejPos.y = 0.26f;
                            block.Clear();
                            block.SetVector(TM_WaylithShaderEngine.PropParams, new Vector4(age, tierVal, 1.25f * rankScale, (float)pal.School));
                            block.SetVector(TM_WaylithShaderEngine.PropPrimary, new Vector4(sig.Primary.r, sig.Primary.g, sig.Primary.b, Mathf.Clamp(intensity, 0.25f, 1.20f)));
                            block.SetVector(TM_WaylithShaderEngine.PropGlow, new Vector4(sig.Glow.r, sig.Glow.g, sig.Glow.b, 1.0f));
                            Graphics.DrawMesh(ejMesh, Matrix4x4.Translate(ejPos), ejMat, PreviewLayer, previewCam, 0, block);
                            drewAny = true;
                        }
                    }
                }

                if (!drewAny)
                    return null;

                previewCam.Render();
                return previewRt;
            }
            catch (Exception ex)
            {
                permanentlyDisabled = true;
                Log.Warning($"[RWoM] Grimoire shader preview fell back to classic sprites: {ex.Message}");
                return null;
            }
        }

        public static TM_GpuZoneMode ResolvePreviewZoneMode(TMAbilityDef ability)
        {
            string dn = (ability?.defName ?? string.Empty).ToLowerInvariant();
            if (dn.Contains("portal") || dn.Contains("gate") || dn.Contains("rift") || dn.Contains("summon") || dn.Contains("circle") || dn.Contains("breeze"))
                return TM_GpuZoneMode.DimensionalPortalVortex;
            if (dn.Contains("storm") || dn.Contains("blizzard") || dn.Contains("whirl") || dn.Contains("tornado") || dn.Contains("tempest") || dn.Contains("lightning") || dn.Contains("rain") || dn.Contains("hail"))
                return TM_GpuZoneMode.SwirlingStormVortex;
            if (dn.Contains("fog") || dn.Contains("smoke") || dn.Contains("cloud") || dn.Contains("veil") || dn.Contains("miasma") || dn.Contains("poison") || dn.Contains("shroud") || dn.Contains("invis"))
                return TM_GpuZoneMode.BillowingShroudCloud;
            if (dn.Contains("chrono") || dn.Contains("time") || dn.Contains("gravity") || dn.Contains("psionic") || dn.Contains("shock") || dn.Contains("singularity") || dn.Contains("stasis"))
                return TM_GpuZoneMode.ChronoGravityDome;
            if (dn.Contains("shield") || dn.Contains("ward") || dn.Contains("aegis") || dn.Contains("barrier") || dn.Contains("protect") || dn.Contains("dome"))
                return TM_GpuZoneMode.ShieldDome;
            return TM_GpuZoneMode.RadiantTotemNode;
        }

        private static Vector3 EvalArc(Vector3 p0, Vector3 p2, float u)
        {
            Vector3 p1 = (p0 + p2) * 0.5f + new Vector3(0f, 0f, 1.35f);
            float om = 1f - u;
            return om * om * p0 + 2f * om * u * p1 + u * u * p2;
        }

        private static void QueueZone(
            Material mat, Vector3 center, float y, float radius, TM_GpuZoneMode mode, float subRank,
            Color primary, Color glow, float alpha, float tierVal, float now, MaterialPropertyBlock block)
        {
            Vector3 pos = new Vector3(center.x, y, center.z);
            block.Clear();
            block.SetVector(TM_WaylithShaderEngine.PropGeom, new Vector4(pos.x, pos.z, radius, 0f));
            block.SetVector(TM_WaylithShaderEngine.PropStyle, new Vector4(tierVal, (float)mode, now, subRank));
            block.SetVector(TM_WaylithShaderEngine.PropPrimary, new Vector4(primary.r, primary.g, primary.b, Mathf.Clamp(alpha, 0.05f, 1.25f)));
            block.SetVector(TM_WaylithShaderEngine.PropGlow, new Vector4(glow.r, glow.g, glow.b, 1f));
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(radius * 2.45f, 1f, radius * 2.45f)), mat, PreviewLayer, previewCam, 0, block);
        }

        private static bool EnsureStageReady(float aspect)
        {
            if (previewRt == null || !previewRt.IsCreated())
            {
                previewRt = new RenderTexture(RtWidth, RtHeight, 16, RenderTextureFormat.ARGB32)
                {
                    name = "TM_GrimoireSpellPreviewRT",
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Bilinear
                };
                if (!previewRt.Create())
                    return false;
            }

            if (previewCam == null)
            {
                camGo = new GameObject("TM_GrimoireSpellPreviewCam") { hideFlags = HideFlags.HideAndDontSave };
                UnityEngine.Object.DontDestroyOnLoad(camGo);
                previewCam = camGo.AddComponent<Camera>();
                previewCam.enabled = false;
                previewCam.orthographic = true;
                previewCam.orthographicSize = HalfSpanZ;
                previewCam.aspect = Mathf.Clamp(aspect, 1.1f, 3.0f);
                previewCam.nearClipPlane = 0.5f;
                previewCam.farClipPlane = 40f;
                previewCam.clearFlags = CameraClearFlags.SolidColor;
                previewCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                previewCam.cullingMask = 1 << PreviewLayer;
                previewCam.useOcclusionCulling = false;
                previewCam.targetTexture = previewRt;
                camGo.transform.position = new Vector3(StageOrigin.x, 12f, StageOrigin.z);
                camGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            }
            else if (previewCam.targetTexture != previewRt)
            {
                previewCam.targetTexture = previewRt;
            }

            return true;
        }
    }
}
