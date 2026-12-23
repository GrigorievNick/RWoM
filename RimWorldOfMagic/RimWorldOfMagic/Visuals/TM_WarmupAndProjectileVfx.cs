using System;
using System.Collections.Generic;
using AbilityUser;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.Visuals
{
    /// <summary>
    /// [VFX-2]:
    /// 1) 2.5D perspective-squashed vertical cast circles at the caster's hands during warmup & active aiming.
    /// 2) Subtle, non-eye-burning tactical telegraph ("where & what spell will fly", with mini spell icon badge).
    /// 3) Automatic Rank 0..III visual scaling on cast burst, dual-pass projectile flight, and spell impact.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class TM_WarmupAndProjectileVfx
    {
        private sealed class TrackedProjectile
        {
            public Projectile Proj;
            public Pawn Caster;
            public TMAbilityDef Ability;
            public TM_VisualPalette Palette;
            public int Rank;
            public float ImpactScale;
            public Vector3 Origin;
            public Vector3 RollingTail;
            public TM_VfxInstance FlightInstance;
        }

        private static readonly List<int> StaleProjectileIds = new List<int>(32);

        private static readonly Dictionary<int, TrackedProjectile> ActiveProjectiles = new Dictionary<int, TrackedProjectile>(64);
        private static readonly Dictionary<Texture2D, Material> IconBadgeMaterials = new Dictionary<Texture2D, Material>(64);

        static TM_WarmupAndProjectileVfx()
        {
            TM_VfxPlayer.OnDrawMapExtras += DrawWarmupAndAimTelegraphs;
        }

        public static bool IsWarmupTelegraphEnabled()
            => ModOptions.Settings.Instance == null || ModOptions.Settings.Instance.showWarmupTelegraph;

        private static Material GetIconBadgeMaterial(Texture2D icon)
        {
            if (icon == null || !UnityData.IsInMainThread) return null;
            if (IconBadgeMaterials.TryGetValue(icon, out Material mat) && mat != null)
                return mat;

            if (IconBadgeMaterials.Count > 192)
            {
                foreach (var kv in IconBadgeMaterials)
                    if (kv.Value != null) UnityEngine.Object.Destroy(kv.Value);
                IconBadgeMaterials.Clear();
            }

            mat = new Material(ShaderDatabase.TransparentPostLight ?? ShaderDatabase.Transparent)
            {
                name = "TM_TelegraphIcon_" + icon.name,
                mainTexture = icon
            };
            IconBadgeMaterials[icon] = mat;
            return mat;
        }

        private static bool TryExtractRWoMAbility(Verb verb, out Pawn caster, out TMAbilityDef abilityDef)
        {
            caster = verb?.CasterPawn;
            abilityDef = null;
            if (verb == null || caster == null) return false;

            if (verb is Verb_UseAbility vua && vua.Ability?.Def is TMAbilityDef tm1)
            {
                abilityDef = tm1;
                return true;
            }

            // Support vanilla-bridged RimWorld.Verb_CastAbility -> TMBridgeAbilityDef.Original or matching TMAbilityDef
            if (verb is RimWorld.Verb_CastAbility vca && vca.ability?.def != null)
            {
                if (vca.ability.def is TMBridgeAbilityDef bridge && bridge.Original != null)
                {
                    abilityDef = bridge.Original;
                    return true;
                }
                string bName = vca.ability.def.defName;
                if (!string.IsNullOrEmpty(bName))
                {
                    abilityDef = DefDatabase<TMAbilityDef>.GetNamedSilentFail(bName);
                    if (abilityDef != null) return true;
                }
            }

            return false;
        }

        public static void DrawWarmupAndAimTelegraphs(Map map)
        {
            if (map == null) return;
            float intensity = TM_SchoolVisualProfile.EffectiveVfxIntensity();
            if (intensity <= 0.05f) return;

            // Always draw active GPU projectile slipstream wakes on the current map in Enhanced / Ultra tiers
            DrawActiveGpuProjectileWakes(map);

            if (!IsWarmupTelegraphEnabled()) return;

            float time = Time.realtimeSinceStartup;

            // 1. Active aiming preview (when player is currently targeting an RWoM spell with the mouse)
            if (Find.Targeter != null && Find.Targeter.IsTargeting &&
                Find.Targeter.targetingSource is Verb aimVerb &&
                TryExtractRWoMAbility(aimVerb, out Pawn aimCaster, out TMAbilityDef aimAbility) &&
                aimCaster.Spawned && aimCaster.Map == map)
            {
                Vector3 mouseWorld = UI.MouseMapPosition();
                IntVec3 mouseCell = mouseWorld.ToIntVec3();
                if (mouseCell.InBounds(map) && !mouseCell.Fogged(map))
                {
                    int rank = TM_SchoolVisualProfile.ResolveAbilityRank(aimCaster, aimAbility);
                    TM_VisualPalette pal = TM_SchoolVisualProfile.ResolvePalette(aimCaster, aimAbility, aimVerb.verbProps?.defaultProjectile);
                    float aoe = ResolveAoeRadius(aimVerb, aimAbility);
                    DrawCastAndTelegraph(aimCaster.DrawPos, mouseCell.ToVector3Shifted(), aimAbility, pal, rank, aoe, intensity * 0.80f, time, isPlayerOwned: true);
                }
            }

            // 2. Active Stance_Warmup on spawned casters
            var pawns = map.mapPawns?.AllPawnsSpawned;
            if (pawns == null) return;

            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || p.Downed || p.Position.Fogged(map)) continue;
                if (!(p.stances?.curStance is Stance_Warmup warmup)) continue;
                if (!TryExtractRWoMAbility(warmup.verb, out _, out TMAbilityDef abilityDef)) continue;

                Vector3 origin = p.DrawPos;
                Vector3 dest = warmup.focusTarg.IsValid
                    ? (warmup.focusTarg.HasThing ? warmup.focusTarg.Thing.DrawPos : warmup.focusTarg.Cell.ToVector3Shifted())
                    : origin;

                int rank = TM_SchoolVisualProfile.ResolveAbilityRank(p, abilityDef);
                TM_VisualPalette pal = TM_SchoolVisualProfile.ResolvePalette(p, abilityDef, warmup.verb.verbProps?.defaultProjectile);
                float aoe = ResolveAoeRadius(warmup.verb, abilityDef);
                bool playerSide = p.Faction == Faction.OfPlayer || !p.HostileTo(Faction.OfPlayer);

                // For hostile casters, show the hand circle always, and show landing telegraph mainly for AoE / offensive casts at subtler opacity
                float effIntensity = playerSide ? intensity : intensity * 0.72f;
                DrawCastAndTelegraph(origin, dest, abilityDef, pal, rank, aoe, effIntensity, time, playerSide || aoe > 0.8f);
            }
        }

        private static float ResolveAoeRadius(Verb verb, TMAbilityDef ability)
        {
            float r = verb?.verbProps?.defaultProjectile?.projectile?.explosionRadius ?? 0f;
            if (r <= 0.1f && ability?.MainVerb != null)
            {
                if (ability.MainVerb.TargetAoEProperties != null && ability.MainVerb.TargetAoEProperties.range > 0)
                    r = ability.MainVerb.TargetAoEProperties.range;
            }
            return r;
        }

        private static void DrawCastAndTelegraph(
            Vector3 origin,
            Vector3 dest,
            TMAbilityDef ability,
            TM_VisualPalette pal,
            int rank,
            float aoeRadius,
            float intensity,
            float time,
            bool isPlayerOwned)
        {
            Vector3 delta = dest - origin;
            delta.y = 0f;
            float dist = delta.magnitude;
            bool isSelf = dist < 0.45f;
            Vector3 dir = isSelf ? Vector3.forward : (delta / dist);
            float aimDeg = isSelf ? 0f : Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

            float rankScale = TM_SchoolVisualProfile.RankScaleFactor(rank);
            Rect fullUv = new Rect(0f, 0f, 1f, 1f);
            Vector2 centerPivot = new Vector2(0.5f, 0.5f);
            Mesh quad = TM_VfxTextureCache.RentQuadMesh(fullUv, centerPivot);
            var block = TM_VfxTextureCache.SharedPropBlock;
            int colId = TM_VfxTextureCache.ColorPropId;

            // A. 2.5D Perspective-Flattened Standing Cast Circle in front of hands
            // Suppress magical arcane sigils / glowing rune rings for non-magical Martial / firearm abilities (e.g. Gunslinger, Sniper, Ranger).
            bool isMartial = pal.School == TM_VisualSchool.Martial;
            Vector3 handPos = isSelf ? origin : (origin + dir * 0.40f);
            handPos.y = AltitudeLayer.MoteOverhead.AltitudeFor() + 0.01f;

            float ringSize = (isSelf ? 1.35f : 0.96f) * rankScale * (0.96f + 0.04f * Mathf.Sin(time * 4.5f));
            Vector3 standScale = isSelf
                ? new Vector3(ringSize, 1f, ringSize) // flat ground circle for self-buffs
                : new Vector3(ringSize, 1f, ringSize * 0.38f); // 2.5D upright disc perpendicular to aim!

            if (isSelf)
                handPos.y = AltitudeLayer.MoteLow.AltitudeFor() + 0.015f;

            Material gpuSigilMat = (!isMartial && TM_WaylithShaderEngine.UseGpuShaders) ? TM_WaylithShaderEngine.ArcaneSigilMat : null;

            if (!isMartial && gpuSigilMat != null)
            {
                var sBlock = TM_WaylithShaderEngine.SharedBlock;
                sBlock.Clear();
                sBlock.SetVector(TM_WaylithShaderEngine.PropGeom, new Vector4(handPos.x, handPos.z, 1.0f, 1.0f));
                sBlock.SetVector(TM_WaylithShaderEngine.PropStyle, new Vector4(TM_WaylithShaderEngine.TierShaderValue, 0.0f, time, rank));
                sBlock.SetVector(TM_WaylithShaderEngine.PropPrimary, new Vector4(pal.Primary.r, pal.Primary.g, pal.Primary.b, Mathf.Clamp01(0.82f * intensity)));
                sBlock.SetVector(TM_WaylithShaderEngine.PropGlow, new Vector4(pal.Glow.r, pal.Glow.g, pal.Glow.b, 1.0f));

                Matrix4x4 gpuBasis = Matrix4x4.TRS(handPos, Quaternion.Euler(0f, aimDeg, 0f), standScale * 1.45f);
                Graphics.DrawMesh(TM_WaylithShaderEngine.UnitUvQuad, gpuBasis, gpuSigilMat, 0, null, 0, sBlock);
            }
            else if (!isMartial)
            {
                // Classic sprite rings
                Matrix4x4 standBasis = Matrix4x4.TRS(handPos, Quaternion.Euler(0f, aimDeg, 0f), standScale);
                Matrix4x4 outerM = standBasis * Matrix4x4.Rotate(Quaternion.Euler(0f, time * 48f, 0f));

                Material ringMat = TM_VfxTextureCache.GetMaterial("Vfx/Elements/TMVfx_RuneRingOuter", TM_VfxBlendMode.Post);
                Material ringGlowMat = TM_VfxTextureCache.GetMaterial("Vfx/Elements/TMVfx_RuneRingOuter_glow", TM_VfxBlendMode.Add);

                float ringAlpha = Mathf.Clamp01(0.50f * intensity);
                if (ringMat != null)
                {
                    Color c = pal.Primary; c.a = ringAlpha;
                    block.SetColor(colId, c);
                    Graphics.DrawMesh(quad, outerM, ringMat, 0, null, 0, block);
                }
                if (ringGlowMat != null)
                {
                    Color g = pal.Glow; g.a = ringAlpha * 0.52f;
                    block.SetColor(colId, g);
                    Matrix4x4 glowM = Matrix4x4.TRS(handPos, Quaternion.Euler(0f, aimDeg, 0f), standScale * 1.75f)
                                    * Matrix4x4.Rotate(Quaternion.Euler(0f, time * 48f, 0f));
                    Graphics.DrawMesh(quad, glowM, ringGlowMat, 0, null, 0, block);
                }

                if (rank >= 2)
                {
                    Material innerMat = TM_VfxTextureCache.GetMaterial("Vfx/Elements/TMVfx_RuneRingInner", TM_VfxBlendMode.Post);
                    if (innerMat != null)
                    {
                        Color ic = Color.Lerp(pal.Primary, Color.white, 0.25f);
                        ic.a = ringAlpha * (rank >= 3 ? 0.92f : 0.72f);
                        block.SetColor(colId, ic);
                        Matrix4x4 innerM = Matrix4x4.TRS(handPos + new Vector3(0f, 0.0005f, 0f), Quaternion.Euler(0f, aimDeg, 0f), standScale * 0.84f)
                                         * Matrix4x4.Rotate(Quaternion.Euler(0f, -time * 72f, 0f));
                        Graphics.DrawMesh(quad, innerM, innerMat, 0, null, 0, block);
                    }
                }
            }

            if (!isPlayerOwned) return;

            // B. Subtle Tactical Telegraph ("куда и что полетит, но без выжигания глаз")
            if (!isSelf)
            {
                // 1) Restrained flowing trajectory dots (max 6 tiny soft dots — clean, zero laser glare!)
                Material dotMat = TM_VfxTextureCache.GetMaterial("Vfx/Elements/TMVfx_SoftHalo", TM_VfxBlendMode.Add);
                if (dotMat != null && dist > 1.2f)
                {
                    int dotCount = Mathf.Clamp(Mathf.RoundToInt(dist * 0.45f), 2, 6);
                    float flow = (time * 0.85f) % 1f;
                    for (int d = 0; d < dotCount; d++)
                    {
                        float u = ((d + flow) / dotCount);
                        if (u < 0.08f || u > 0.94f) continue;
                        Vector3 dp = Vector3.Lerp(handPos, dest, u);
                        dp.y = AltitudeLayer.MoteLow.AltitudeFor() + 0.02f;
                        float edgeFade = Mathf.Sin(u * Mathf.PI);
                        Color dc = pal.Primary;
                        dc.a = Mathf.Clamp01(0.24f * intensity * edgeFade);
                        block.SetColor(colId, dc);
                        Graphics.DrawMesh(quad, Matrix4x4.TRS(dp, Quaternion.identity, new Vector3(0.24f, 1f, 0.24f)), dotMat, 0, null, 0, block);
                    }
                }

                // 2) Ground Target Reticle (shows landing cell or exact AoE diameter)
                float retDiam = aoeRadius > 0.5f ? Mathf.Clamp(aoeRadius * 2f, 1.35f, 14f) : 1.18f;
                Vector3 retPos = new Vector3(dest.x, AltitudeLayer.MoteLow.AltitudeFor() + 0.018f, dest.z);
                if (gpuSigilMat != null)
                {
                    float retR = retDiam * 0.5f;
                    var rBlock = TM_WaylithShaderEngine.SharedBlock;
                    rBlock.Clear();
                    rBlock.SetVector(TM_WaylithShaderEngine.PropGeom, new Vector4(retPos.x, retPos.z, retR, 0.0f));
                    rBlock.SetVector(TM_WaylithShaderEngine.PropStyle, new Vector4(TM_WaylithShaderEngine.TierShaderValue, 3.0f, time, rank));
                    rBlock.SetVector(TM_WaylithShaderEngine.PropPrimary, new Vector4(pal.Primary.r, pal.Primary.g, pal.Primary.b, Mathf.Clamp01((aoeRadius > 0.5f ? 0.52f : 0.62f) * intensity)));
                    rBlock.SetVector(TM_WaylithShaderEngine.PropGlow, new Vector4(pal.Glow.r, pal.Glow.g, pal.Glow.b, 1.0f));
                    Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(retPos, Quaternion.identity, new Vector3(retDiam * 1.25f, 1f, retDiam * 1.25f)), gpuSigilMat, 0, null, 0, rBlock);
                }
                else
                {
                    Material retMat = TM_VfxTextureCache.GetMaterial("Vfx/Elements/TMVfx_TargetReticle", TM_VfxBlendMode.Post);
                    if (retMat != null)
                    {
                        Color rc = pal.Primary;
                        rc.a = Mathf.Clamp01((aoeRadius > 0.5f ? 0.30f : 0.38f) * intensity);
                        block.SetColor(colId, rc);
                        Graphics.DrawMesh(
                            quad,
                            Matrix4x4.TRS(retPos, Quaternion.Euler(0f, time * 20f, 0f), new Vector3(retDiam, 1f, retDiam)),
                            retMat, 0, null, 0, block);
                    }
                }
            }

            // 3) Crisp Mini Spell Icon Badge ("отметка о том что за скилл полетит")
            Texture2D iconTex = ability?.uiIcon;
            if (iconTex != null && iconTex != BaseContent.BadTex)
            {
                Material badgeMat = GetIconBadgeMaterial(iconTex);
                Material haloMat = TM_VfxTextureCache.GetMaterial("Vfx/Elements/TMVfx_SoftHalo", TM_VfxBlendMode.Lit);
                if (badgeMat != null)
                {
                    Vector3 badgePos = isSelf
                        ? new Vector3(origin.x, AltitudeLayer.MoteOverhead.AltitudeFor() + 0.03f, origin.z + 0.62f)
                        : new Vector3(dest.x, AltitudeLayer.MoteOverhead.AltitudeFor() + 0.03f, dest.z + 0.16f + 0.04f * Mathf.Sin(time * 3.5f));

                    if (haloMat != null)
                    {
                        block.SetColor(colId, new Color(0.06f, 0.08f, 0.12f, Mathf.Clamp01(0.62f * intensity)));
                        Graphics.DrawMesh(quad, Matrix4x4.TRS(badgePos, Quaternion.identity, new Vector3(0.76f, 1f, 0.76f)), haloMat, 0, null, 0, block);
                    }

                    block.SetColor(colId, new Color(1f, 1f, 1f, Mathf.Clamp01(0.78f * intensity)));
                    Graphics.DrawMesh(
                        quad,
                        Matrix4x4.TRS(badgePos + new Vector3(0f, 0.001f, 0f), Quaternion.identity, new Vector3(0.50f, 1f, 0.50f)),
                        badgeMat, 0, null, 0, block);
                }
            }
        }

        // =====================================================================
        // AUTOMATIC CAST BURST, FLIGHT TRAIL & IMPACT HOOKS
        // =====================================================================

        private static bool HasDedicatedCustomFlyingVfx(Projectile p)
        {
            return p is FlyingObject_ShadowBolt
                || p is FlyingObject_PsionicDash
                || p is FlyingObject_DragonStrike
                || p is FlyingObject_ValiantCharge
                || p is FlyingObject_Whirlwind;
        }

        private static bool DrawLiveSustainedProjectileField(Projectile p)
        {
            Vector3 pos = p.DrawPos;
            float tOff = (p.thingIDNumber & 127) * 0.17f;

            if (p is Projectile_Blizzard)
            {
                return TM_GpuSkillVfxDirector.TryDrawImmediateZone(
                    pos, 7.2f, TM_GpuZoneMode.SwirlingStormVortex, 0.0f,
                    new Color(0.52f, 0.88f, 1.00f), new Color(0.90f, 0.98f, 1.00f), 0.94f, underPawns: false, timeOffset: tOff);
            }
            if (p is Projectile_LightningCloud)
            {
                return TM_GpuSkillVfxDirector.TryDrawImmediateZone(
                    pos, 4.6f, TM_GpuZoneMode.SwirlingStormVortex, 3.0f,
                    new Color(0.32f, 0.72f, 1.00f), new Color(0.88f, 0.97f, 1.00f), 0.92f, underPawns: false, timeOffset: tOff);
            }
            if (p is FlyingObject_EyeOfTheStorm)
            {
                return TM_GpuSkillVfxDirector.TryDrawImmediateZone(
                    pos, 2.85f, TM_GpuZoneMode.SwirlingStormVortex, 3.0f,
                    new Color(0.28f, 0.76f, 1.00f), new Color(0.92f, 0.98f, 1.00f), 0.96f, underPawns: false, timeOffset: tOff);
            }
            if (p is FlyingObject_DirtDevil)
            {
                return TM_GpuSkillVfxDirector.TryDrawImmediateZone(
                    pos, 2.55f, TM_GpuZoneMode.SwirlingStormVortex, 1.0f,
                    new Color(0.82f, 0.64f, 0.36f), new Color(1.00f, 0.86f, 0.56f), 0.90f, underPawns: false, timeOffset: tOff);
            }
            if (p is FlyingObject_SpiritStorm)
            {
                return TM_GpuSkillVfxDirector.TryDrawImmediateZone(
                    pos, 4.35f, TM_GpuZoneMode.SwirlingStormVortex, 2.0f,
                    new Color(0.20f, 0.90f, 0.72f), new Color(0.66f, 1.00f, 0.88f), 0.92f, underPawns: false, timeOffset: tOff);
            }
            if (p is FlyingObject_PsionicStorm || p is FlyingObject_PsiStorm)
            {
                return TM_GpuSkillVfxDirector.TryDrawImmediateZone(
                    pos, 3.75f, TM_GpuZoneMode.SwirlingStormVortex, 2.6f,
                    new Color(0.74f, 0.24f, 0.98f), new Color(1.00f, 0.56f, 0.96f), 0.92f, underPawns: false, timeOffset: tOff);
            }
            if (p.GetType().Name == "FlyingObject_FreezingWinds")
            {
                return TM_GpuSkillVfxDirector.TryDrawImmediateZone(
                    pos, 1.85f, TM_GpuZoneMode.SwirlingStormVortex, 0.0f,
                    new Color(0.50f, 0.88f, 1.00f), new Color(0.88f, 0.98f, 1.00f), 0.86f, underPawns: false, timeOffset: tOff);
            }
            if (p is FlyingObject_SpiritOfLight)
            {
                return TM_GpuSkillVfxDirector.TryDrawImmediateZone(
                    pos, 1.12f, TM_GpuZoneMode.RadiantTotemNode, 1.0f,
                    new Color(1.00f, 0.86f, 0.42f), new Color(1.00f, 0.97f, 0.82f), 0.92f, underPawns: false, timeOffset: tOff);
            }
            if (p is FlyingObject_LivingWall)
            {
                return TM_GpuSkillVfxDirector.TryDrawImmediateZone(
                    pos, 1.45f, TM_GpuZoneMode.RadiantTotemNode, 2.0f,
                    new Color(0.34f, 0.84f, 0.42f), new Color(0.78f, 0.96f, 0.46f), 0.84f, underPawns: true, timeOffset: tOff);
            }
            if (p is FlyingObject_TimeDelay)
            {
                return TM_GpuSkillVfxDirector.TryDrawImmediateZone(
                    pos, 1.18f, TM_GpuZoneMode.ChronoGravityDome, 0.35f,
                    new Color(0.46f, 0.84f, 0.96f), new Color(0.96f, 0.86f, 0.56f), 0.86f, underPawns: false, timeOffset: tOff);
            }
            if (p is Projectile_Attraction)
            {
                return TM_GpuSkillVfxDirector.TryDrawImmediateZone(
                    pos, 4.4f, TM_GpuZoneMode.ChronoGravityDome, -1.0f,
                    new Color(0.78f, 0.18f, 0.52f), new Color(0.98f, 0.48f, 0.82f), 0.86f, underPawns: true, timeOffset: tOff);
            }
            if (p is Projectile_Repulsion || p is Projectile_PsychicShock || p is Projectile_Scorn)
            {
                return TM_GpuSkillVfxDirector.TryDrawImmediateZone(
                    pos, 4.4f, TM_GpuZoneMode.ChronoGravityDome, -2.0f,
                    new Color(0.84f, 0.24f, 0.44f), new Color(1.00f, 0.58f, 0.72f), 0.86f, underPawns: true, timeOffset: tOff);
            }
            if (p is Projectile_FogOfTorment)
            {
                return TM_GpuSkillVfxDirector.TryDrawImmediateZone(
                    pos, 4.2f, TM_GpuZoneMode.BillowingShroudCloud, 3.0f,
                    new Color(0.30f, 0.86f, 0.46f), new Color(0.72f, 0.38f, 1.00f), 0.92f, underPawns: false, timeOffset: tOff);
            }
            if (p is Projectile_Poison)
            {
                return TM_GpuSkillVfxDirector.TryDrawImmediateZone(
                    pos, 2.5f, TM_GpuZoneMode.BillowingShroudCloud, 2.0f,
                    new Color(0.32f, 0.92f, 0.24f), new Color(0.76f, 1.00f, 0.38f), 0.88f, underPawns: false, timeOffset: tOff);
            }
            if (p is Projectile_ArrowStorm)
            {
                return TM_GpuSkillVfxDirector.TryDrawImmediateZone(
                    pos, 3.6f, TM_GpuZoneMode.SwirlingStormVortex, 1.5f,
                    new Color(0.62f, 0.84f, 0.98f), new Color(0.94f, 0.98f, 1.00f), 0.80f, underPawns: true, timeOffset: tOff);
            }
            return false;
        }

        private static void AutoDiscoverFlyingObjectsAndSustainedFields(Map map)
        {
            List<Thing> mapProjs = map?.listerThings?.ThingsInGroup(ThingRequestGroup.Projectile);
            if (mapProjs == null || mapProjs.Count == 0) return;

            for (int i = 0; i < mapProjs.Count; i++)
            {
                if (!(mapProjs[i] is Projectile p) || p.Destroyed || !p.Spawned || p.Position.Fogged(map))
                    continue;

                // 1. Render continuous GPU storm/cloud/stasis/orb fields for active multi-second projectiles & companions
                DrawLiveSustainedProjectileField(p);

                // 2. Auto-register custom-Launch FlyingObject_* projectiles that bypassed vanilla Projectile.Launch(8-arg)
                if (ActiveProjectiles.ContainsKey(p.thingIDNumber) || HasDedicatedCustomFlyingVfx(p))
                    continue;

                // Stationary/companion FlyingObjects should not draw a directional bullet wake
                if (p is FlyingObject_SpiritOfLight || p is FlyingObject_LivingWall || p is FlyingObject_TimeDelay
                    || p is FlyingObject_SpiritStorm || p is FlyingObject_PsionicStorm || p is FlyingObject_PsiStorm
                    || p is FlyingObject_DirtDevil)
                    continue;

                Type pt = p.GetType();
                if (pt.Namespace == null || !pt.Namespace.StartsWith("TorannMagic", StringComparison.Ordinal))
                    continue;
                if (!pt.Name.StartsWith("FlyingObject_", StringComparison.Ordinal))
                    continue;

                Pawn caster = LaserProjectileAccess.GetLauncher(p) as Pawn;
                TMAbilityDef abil = (p as Projectile_AbilityBase)?.localAbilityDef as TMAbilityDef;
                TM_VisualPalette pal = ResolveFlyingObjectPalette(p, caster, abil);
                int rank = caster != null && abil != null ? TM_SchoolVisualProfile.ResolveAbilityRank(caster, abil) : 1;

                if (ActiveProjectiles.Count > 512)
                    ActiveProjectiles.Clear();

                Vector3 pos = p.DrawPos;
                ActiveProjectiles[p.thingIDNumber] = new TrackedProjectile
                {
                    Proj = p,
                    Caster = caster,
                    Ability = abil,
                    Palette = pal,
                    Rank = rank,
                    ImpactScale = (p is FlyingObject_Flight || p is FlyingObject_DemonFlight || p is FlyingObject_Leap || p is FlyingObject_PsionicLeap) ? 1.05f : 0.88f,
                    Origin = pos,
                    RollingTail = pos,
                    FlightInstance = null
                };
            }
        }

        private static TM_VisualPalette ResolveFlyingObjectPalette(Projectile p, Pawn caster, TMAbilityDef abil)
        {
            string n = p.GetType().Name;
            if (n.IndexOf("Ice", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Freezing", StringComparison.OrdinalIgnoreCase) >= 0)
                return new TM_VisualPalette(TM_VisualSchool.Ice, new Color(0.48f, 0.88f, 1.00f), new Color(0.88f, 0.98f, 1.00f), null, null);
            if (n.IndexOf("Death", StringComparison.OrdinalIgnoreCase) >= 0)
                return new TM_VisualPalette(TM_VisualSchool.Shadow, new Color(0.24f, 0.90f, 0.52f), new Color(0.68f, 0.36f, 1.00f), null, null);
            if (n.IndexOf("Demon", StringComparison.OrdinalIgnoreCase) >= 0)
                return new TM_VisualPalette(TM_VisualSchool.Fire, new Color(0.96f, 0.28f, 0.18f), new Color(1.00f, 0.68f, 0.26f), null, null);
            if (n.IndexOf("Lightning", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Storm", StringComparison.OrdinalIgnoreCase) >= 0)
                return new TM_VisualPalette(TM_VisualSchool.Lightning, new Color(0.30f, 0.74f, 1.00f), new Color(0.88f, 0.97f, 1.00f), null, null);
            if (n.IndexOf("Light", StringComparison.OrdinalIgnoreCase) >= 0)
                return new TM_VisualPalette(TM_VisualSchool.Holy, new Color(1.00f, 0.88f, 0.42f), new Color(1.00f, 0.98f, 0.84f), null, null);
            if (n.IndexOf("SpiritWolves", StringComparison.OrdinalIgnoreCase) >= 0)
                return new TM_VisualPalette(TM_VisualSchool.Nature, new Color(0.22f, 0.92f, 0.74f), new Color(0.72f, 1.00f, 0.90f), null, null);
            if (n.IndexOf("Psionic", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Psi", StringComparison.OrdinalIgnoreCase) >= 0)
                return new TM_VisualPalette(TM_VisualSchool.Arcane, new Color(0.72f, 0.26f, 0.98f), new Color(1.00f, 0.62f, 0.98f), null, null);
            return TM_SchoolVisualProfile.ResolvePalette(caster, abil, p.def);
        }

        private static void DrawActiveGpuProjectileWakes(Map map)
        {
            if (!TM_WaylithShaderEngine.UseGpuShaders)
                return;

            AutoDiscoverFlyingObjectsAndSustainedFields(map);
            if (ActiveProjectiles.Count == 0)
                return;

            StaleProjectileIds.Clear();
            foreach (var kv in ActiveProjectiles)
            {
                TrackedProjectile tp = kv.Value;
                Projectile p = tp?.Proj;
                if (p == null || p.Destroyed || !p.Spawned)
                {
                    StaleProjectileIds.Add(kv.Key);
                    continue;
                }
                if (p.Map != map || p.Position.Fogged(map))
                    continue;

                Vector3 head = p.DrawPos;
                Vector3 toHead = head - tp.RollingTail;
                toHead.y = 0f;
                float maxTrailLen = 3.2f * TM_SchoolVisualProfile.RankScaleFactor(tp.Rank);
                if (toHead.magnitude > maxTrailLen)
                    tp.RollingTail = head - toHead.normalized * maxTrailLen;
                else if (Find.TickManager != null && !Find.TickManager.Paused)
                    tp.RollingTail = Vector3.Lerp(tp.RollingTail, head, 0.06f);

                float wScale = (tp.Palette.School == TM_VisualSchool.Martial ? 0.34f : 0.72f) * TM_SchoolVisualProfile.RankScaleFactor(tp.Rank);
                if (tp.Palette.School == TM_VisualSchool.Martial && tp.Proj.def?.projectile?.damageDef == DamageDefOf.Bullet)
                    continue;
                TM_GpuSkillVfxDirector.TryDrawImmediateWake(tp.RollingTail, head, wScale, tp.Palette.Primary, tp.Palette.Glow, p.thingIDNumber);
            }

            for (int i = 0; i < StaleProjectileIds.Count; i++)
                ActiveProjectiles.Remove(StaleProjectileIds[i]);
        }

        internal static void NotifyAbilityCast(Verb verb)
        {
            if (Current.ProgramState != ProgramState.Playing) return;
            if (!TryExtractRWoMAbility(verb, out Pawn caster, out TMAbilityDef tmDef)) return;
            if (caster?.Spawned != true || caster.Map == null || tmDef == null) return;

            LocalTargetInfo target = verb.CurrentTarget;
            int rank = TM_SchoolVisualProfile.ResolveAbilityRank(caster, tmDef);
            TM_VisualPalette pal = TM_SchoolVisualProfile.ResolvePalette(caster, tmDef, verb.verbProps?.defaultProjectile);
            if (pal.School != TM_VisualSchool.Martial)
                TM_VfxPlayer.PlayAt(caster.Map, "TM_Vfx_CastBurst", caster.DrawPos, pal.Primary, pal.Glow, rank, scale: 0.78f);
            TM_GpuSkillVfxDirector.NotifyAbilityActivated(caster, tmDef, target);
        }

        internal static void NotifyProjectileLaunched(Projectile proj, Thing launcher, Vector3 origin, LocalTargetInfo intendedTarget)
        {
            if (Current.ProgramState != ProgramState.Playing || proj == null || proj.Map == null) return;
            if (!(launcher is Pawn caster)) return;

            TMAbilityDef tmDef = (proj as Projectile_AbilityBase)?.localAbilityDef as TMAbilityDef;
            bool isRWoMProj = tmDef != null
                || (proj.GetType().Namespace != null && proj.GetType().Namespace.StartsWith("TorannMagic", StringComparison.Ordinal))
                || (proj.def?.defName?.StartsWith("TM_", StringComparison.Ordinal) == true);
            if (!isRWoMProj) return;

            // Skip invisible utility/logic carrier projectiles (e.g. Projectile_RaiseUndead, Projectile_HealingCircle)
            // — those instant area controllers get their dedicated spell signature via NotifyAbilityActivated!
            if (!TM_GpuSkillVfxDirector.IsVisibleTravelingProjectile(proj.def))
            {
                return;
            }

            int rank = TM_SchoolVisualProfile.ResolveAbilityRank(caster, tmDef);
            TM_VisualPalette pal = TM_SchoolVisualProfile.ResolvePalette(caster, tmDef, proj.def);

            Vector3 dest = intendedTarget.IsValid
                ? (intendedTarget.HasThing ? intendedTarget.Thing.DrawPos : intendedTarget.Cell.ToVector3Shifted())
                : proj.DrawPos;
            Vector3 diff = dest - origin;
            float dirDeg = diff.sqrMagnitude > 0.001f ? Mathf.Atan2(diff.x, diff.z) * Mathf.Rad2Deg : 0f;

            bool suppressMagicSprite = pal.School == TM_VisualSchool.Martial && proj.def?.projectile?.damageDef == DamageDefOf.Bullet;
            var flightInst = suppressMagicSprite ? null : TM_VfxPlayer.PlayAt(
                proj.Map,
                pal.FlightVfxDefName,
                proj.DrawPos,
                pal.Primary,
                pal.Glow,
                rank,
                scale: pal.School == TM_VisualSchool.Martial ? 0.50f : 0.78f,
                directionDeg: dirDeg,
                attached: proj);

            float expR = proj.def?.projectile?.explosionRadius ?? 0f;
            float impScale = expR > 1.2f ? Mathf.Clamp(0.68f + expR * 0.18f, 0.75f, 1.65f) : 0.78f;

            if (ActiveProjectiles.Count > 512)
                ActiveProjectiles.Clear();

            ActiveProjectiles[proj.thingIDNumber] = new TrackedProjectile
            {
                Proj = proj,
                Caster = caster,
                Ability = tmDef,
                Palette = pal,
                Rank = rank,
                ImpactScale = impScale,
                Origin = origin,
                RollingTail = origin,
                FlightInstance = flightInst
            };
        }

        internal static void NotifyProjectileVanishing(Projectile proj)
        {
            if (proj == null) return;
            if (!ActiveProjectiles.TryGetValue(proj.thingIDNumber, out TrackedProjectile tracked))
                return;

            ActiveProjectiles.Remove(proj.thingIDNumber);
            if (tracked.FlightInstance != null)
                tracked.FlightInstance.Released = true;

            if (Current.ProgramState == ProgramState.Playing && proj.Spawned && proj.Map != null)
            {
                Vector3 flightVec = proj.DrawPos - tracked.Origin;
                flightVec.y = 0f;
                float flightAngleDeg = flightVec.sqrMagnitude > 0.01f
                    ? Mathf.Atan2(flightVec.x, flightVec.z) * Mathf.Rad2Deg
                    : 0f;

                bool suppressMagicImpact = tracked.Palette.School == TM_VisualSchool.Martial
                    && proj.def?.projectile?.damageDef == DamageDefOf.Bullet;
                if (!suppressMagicImpact)
                {
                    TM_VfxPlayer.PlayAt(
                        proj.Map,
                        tracked.Palette.ImpactVfxDefName,
                        proj.DrawPos,
                        tracked.Palette.Primary,
                        tracked.Palette.Glow,
                        tracked.Rank,
                        scale: tracked.Palette.School == TM_VisualSchool.Martial ? tracked.ImpactScale * 0.65f : tracked.ImpactScale,
                        directionDeg: flightAngleDeg);
                }
                TM_GpuSkillVfxDirector.NotifyProjectileImpact(
                    proj.Map,
                    proj.DrawPos,
                    tracked.Palette,
                    tracked.Rank,
                    tracked.ImpactScale,
                    tracked.Ability,
                    proj.def,
                    flightAngleDeg,
                    proj.thingIDNumber);
            }
        }
    }

    /// <summary>
    /// Hooks Pawn.Notify_UsedVerb so EVERY ability verb subclass — including Verb_UseAbility_TrueBurst
    /// (Lightning Bolt, Kure's Thunderbolt / Black Thunder), Verb_WeatherMage (Fertile Rain), Verb_SB (Wave of Fear),
    /// RimWorld.Verb_CastAbility (vanilla-bridged abilities), and custom Verb_* overrides — triggers GPU cast VFX!
    /// </summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Notify_UsedVerb))]
    internal static class Patch_Pawn_NotifyUsedVerb_Vfx
    {
        private static void Postfix(Verb verb)
        {
            if (verb is Verb_UseAbility || verb is RimWorld.Verb_CastAbility)
                TM_WarmupAndProjectileVfx.NotifyAbilityCast(verb);
        }
    }

    /// <summary>
    /// Upgrades JecsLite Projectile_AbilityLaser beams (Laser_LightningBolt "Удар молнии",
    /// Kure's Laser_Thunderbolt / Laser_BlackThunder "Молния", Laser_FrostRay, Laser_EyeOfTheStorm)
    /// to render high-voltage jagged forked GPU lightning / plasma beams and target sky-thunderbolt impacts!
    /// </summary>
    internal static class LaserProjectileAccess
    {
        private static readonly AccessTools.FieldRef<Projectile, Thing> LauncherRef =
            AccessTools.FieldRefAccess<Projectile, Thing>("launcher");
        private static readonly AccessTools.FieldRef<Projectile, Vector3> OriginRef =
            AccessTools.FieldRefAccess<Projectile, Vector3>("origin");
        private static readonly AccessTools.FieldRef<Projectile, Vector3> DestRef =
            AccessTools.FieldRefAccess<Projectile, Vector3>("destination");
        private static readonly AccessTools.FieldRef<Projectile_AbilityLaser, bool> HasFiredRef =
            AccessTools.FieldRefAccess<Projectile_AbilityLaser, bool>("hasFired");

        public static Thing GetLauncher(Projectile p) => LauncherRef(p);
        public static Vector3 GetOrigin(Projectile p) => OriginRef(p);
        public static Vector3 GetDest(Projectile p) => DestRef(p);
        public static bool GetHasFired(Projectile_AbilityLaser p) => HasFiredRef(p);
    }

    [HarmonyPatch(typeof(Projectile_AbilityLaser), "DrawAt")]
    internal static class Patch_ProjectileAbilityLaser_DrawAt_Vfx
    {
        private static bool Prefix(Projectile_AbilityLaser __instance)
        {
            if (!TM_WaylithShaderEngine.UseGpuShaders || __instance == null || !__instance.Spawned || __instance.Map == null)
                return true;

            Thing launcher = LaserProjectileAccess.GetLauncher(__instance);
            Pawn caster = launcher as Pawn;
            TMAbilityDef abil = __instance.localAbilityDef as TMAbilityDef;
            TM_VisualPalette pal = TM_SchoolVisualProfile.ResolvePalette(caster, abil, __instance.def);
            TM_SpellVisualSignature sig = TM_GpuSkillVfxDirector.ResolveSpellSignature(abil, __instance.def, pal, isProjectileHit: false);
            int rank = caster != null ? TM_SchoolVisualProfile.ResolveAbilityRank(caster, abil) : 1;

            Vector3 start = (caster != null && caster.Spawned && caster.Map == __instance.Map)
                ? caster.DrawPos
                : LaserProjectileAccess.GetOrigin(__instance);
            Vector3 end = (__instance.hitThing != null && __instance.hitThing.Spawned && __instance.hitThing.Map == __instance.Map)
                ? __instance.hitThing.DrawPos
                : LaserProjectileAccess.GetDest(__instance);

            bool hasFired = LaserProjectileAccess.GetHasFired(__instance);
            int totalPost = Mathf.Max(1, __instance.postFiringDuration);
            int postTick = Mathf.Max(0, __instance.tickCounter - __instance.preFiringDuration);
            float postFrac = hasFired ? Mathf.Clamp01((float)postTick / totalPost) : 0f;

            bool isLightning = pal.School == TM_VisualSchool.Lightning
                || sig.Mode == TM_GpuImpactMode.HighVoltageLichtenberg
                || (__instance.def?.defName?.IndexOf("Lightning", StringComparison.OrdinalIgnoreCase) >= 0)
                || (__instance.def?.defName?.IndexOf("Thunder", StringComparison.OrdinalIgnoreCase) >= 0);

            float width = hasFired
                ? ((isLightning ? 1.04f : 0.88f) * (1f - 0.35f * postFrac))
                : (isLightning ? 0.38f : 0.34f);
            float rel = (hasFired && postFrac > 0.68f) ? ((postFrac - 0.68f) / 0.32f) * 0.23f : -1f;

            if (TM_GpuSkillVfxDirector.TryDrawImmediateBeam(
                start,
                end,
                Mathf.Max(0.18f, __instance.tickCounter / 60f),
                rel,
                width,
                skyPillar: false,
                school: isLightning ? TM_VisualSchool.Lightning : pal.School,
                rank: rank,
                primary: sig.Primary,
                glow: sig.Glow,
                seedId: __instance.thingIDNumber,
                explicitMode: isLightning ? 3f : 0f))
            {
                return false; // Suppress flat legacy stretched texture!
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Projectile_AbilityLaser), nameof(Projectile_AbilityLaser.Impact_Override))]
    internal static class Patch_ProjectileAbilityLaser_Impact_Vfx
    {
        private static void Postfix(Projectile_AbilityLaser __instance, Thing hitThing)
        {
            if (!TM_WaylithShaderEngine.UseGpuShaders || __instance == null || __instance.Map == null)
                return;

            Thing launcher = LaserProjectileAccess.GetLauncher(__instance);
            Pawn caster = launcher as Pawn;
            TMAbilityDef abil = __instance.localAbilityDef as TMAbilityDef;
            TM_VisualPalette pal = TM_SchoolVisualProfile.ResolvePalette(caster, abil, __instance.def);
            TM_SpellVisualSignature sig = TM_GpuSkillVfxDirector.ResolveSpellSignature(abil, __instance.def, pal, isProjectileHit: true);
            int rank = caster != null ? TM_SchoolVisualProfile.ResolveAbilityRank(caster, abil) : 1;

            Vector3 start = (caster != null && caster.Spawned && caster.Map == __instance.Map)
                ? caster.DrawPos
                : LaserProjectileAccess.GetOrigin(__instance);
            Vector3 targetPos = (hitThing != null && hitThing.Spawned && hitThing.Map == __instance.Map)
                ? hitThing.DrawPos
                : LaserProjectileAccess.GetDest(__instance);

            string defTag = ((abil?.defName ?? "") + " " + (__instance.def?.defName ?? "")).ToLowerInvariant();
            bool isLightning = pal.School == TM_VisualSchool.Lightning
                || sig.Mode == TM_GpuImpactMode.HighVoltageLichtenberg
                || defTag.Contains("lightning")
                || defTag.Contains("thunder");

            if (isLightning)
            {
                // TM_LightningBolt ("Удар молнии") & TM_BlackThunder crash an additional massive overhead sky thunderbolt!
                // TM_Thunderbolt ("Молния") fires a searing forked caster-to-target lightning bolt + radial Lichtenberg crater!
                bool skyStrike = defTag.Contains("lightningbolt") || defTag.Contains("blackthunder") || defTag.Contains("thundaga");
                TM_GpuSkillVfxDirector.SpawnLightningDischarge(
                    __instance.Map,
                    start,
                    targetPos,
                    rank,
                    sig.Primary,
                    sig.Glow,
                    includeSkyThunderbolt: skyStrike,
                    includeCasterArc: false, // Live beam is already drawn every frame by Patch_ProjectileAbilityLaser_DrawAt_Vfx!
                    craterRadius: skyStrike ? 2.35f : 1.85f,
                    trackCaster: caster,
                    trackTarget: hitThing);
            }
            else
            {
                Vector3 dir = targetPos - start;
                float angleDeg = dir.sqrMagnitude > 0.01f ? Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg : 0f;
                TM_GpuSkillVfxDirector.NotifyProjectileImpact(
                    __instance.Map, targetPos, pal, rank, 1.15f, abil, __instance.def, angleDeg, __instance.thingIDNumber);
            }
        }
    }

    [HarmonyPatch(typeof(Projectile), nameof(Projectile.Launch),
        new[] { typeof(Thing), typeof(Vector3), typeof(LocalTargetInfo), typeof(LocalTargetInfo),
                typeof(ProjectileHitFlags), typeof(bool), typeof(Thing), typeof(ThingDef) })]
    internal static class Patch_Projectile_Launch_Vfx
    {
        private static void Postfix(Projectile __instance, Thing launcher, Vector3 origin, LocalTargetInfo intendedTarget)
        {
            TM_WarmupAndProjectileVfx.NotifyProjectileLaunched(__instance, launcher, origin, intendedTarget);
        }
    }

    [HarmonyPatch(typeof(Thing), nameof(Thing.Destroy))]
    internal static class Patch_Projectile_Destroy_Vfx
    {
        private static void Prefix(Thing __instance, DestroyMode mode)
        {
            if (mode == DestroyMode.Vanish && __instance is Projectile proj)
                TM_WarmupAndProjectileVfx.NotifyProjectileVanishing(proj);
        }
    }
}
