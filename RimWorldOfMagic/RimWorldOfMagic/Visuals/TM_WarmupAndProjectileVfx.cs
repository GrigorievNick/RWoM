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
            public Pawn Caster;
            public TMAbilityDef Ability;
            public TM_VisualPalette Palette;
            public int Rank;
            public float ImpactScale;
            public TM_VfxInstance FlightInstance;
        }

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
            if (map == null || !IsWarmupTelegraphEnabled()) return;
            float intensity = TM_SchoolVisualProfile.EffectiveVfxIntensity();
            if (intensity <= 0.05f) return;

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
            Vector3 handPos = isSelf ? origin : (origin + dir * 0.40f);
            handPos.y = AltitudeLayer.MoteOverhead.AltitudeFor() + 0.01f;

            float ringSize = (isSelf ? 1.35f : 0.96f) * rankScale * (0.96f + 0.04f * Mathf.Sin(time * 4.5f));
            Vector3 standScale = isSelf
                ? new Vector3(ringSize, 1f, ringSize) // flat ground circle for self-buffs
                : new Vector3(ringSize, 1f, ringSize * 0.38f); // 2.5D upright disc perpendicular to aim!

            if (isSelf)
                handPos.y = AltitudeLayer.MoteLow.AltitudeFor() + 0.015f;

            // Compose spin inside local circle space before squashing into 2.5D aim space!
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

            // Rank II & III unlock counter-rotating inner rune ring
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

                // 2) Subtle Ground Target Reticle (shows landing cell or exact AoE diameter)
                Material retMat = TM_VfxTextureCache.GetMaterial("Vfx/Elements/TMVfx_TargetReticle", TM_VfxBlendMode.Post);
                if (retMat != null)
                {
                    float retDiam = aoeRadius > 0.5f ? Mathf.Clamp(aoeRadius * 2f, 1.35f, 11f) : 1.18f;
                    Vector3 retPos = new Vector3(dest.x, AltitudeLayer.MoteLow.AltitudeFor() + 0.018f, dest.z);
                    Color rc = pal.Primary;
                    rc.a = Mathf.Clamp01((aoeRadius > 0.5f ? 0.30f : 0.38f) * intensity);
                    block.SetColor(colId, rc);
                    Graphics.DrawMesh(
                        quad,
                        Matrix4x4.TRS(retPos, Quaternion.Euler(0f, time * 20f, 0f), new Vector3(retDiam, 1f, retDiam)),
                        retMat, 0, null, 0, block);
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

        internal static void NotifyAbilityCast(Verb_UseAbility verb)
        {
            if (Current.ProgramState != ProgramState.Playing) return;
            Pawn caster = verb?.CasterPawn;
            if (caster?.Spawned != true || caster.Map == null) return;
            if (!(verb.Ability?.Def is TMAbilityDef tmDef)) return;

            int rank = TM_SchoolVisualProfile.ResolveAbilityRank(caster, tmDef);
            TM_VisualPalette pal = TM_SchoolVisualProfile.ResolvePalette(caster, tmDef, verb.verbProps?.defaultProjectile);
            TM_VfxPlayer.PlayAt(caster.Map, "TM_Vfx_CastBurst", caster.DrawPos, pal.Primary, pal.Glow, rank, scale: 0.78f);
        }

        internal static void NotifyProjectileLaunched(Projectile proj, Thing launcher, Vector3 origin, LocalTargetInfo intendedTarget)
        {
            if (Current.ProgramState != ProgramState.Playing || proj == null || proj.Map == null) return;
            if (!(launcher is Pawn caster)) return;

            TMAbilityDef tmDef = (proj as Projectile_AbilityBase)?.localAbilityDef as TMAbilityDef;
            bool isRWoMProj = tmDef != null || (proj.GetType().Namespace != null && proj.GetType().Namespace.StartsWith("TorannMagic", StringComparison.Ordinal));
            if (!isRWoMProj) return;

            // Skip invisible utility/logic carrier projectiles
            string pName = proj.def?.defName ?? string.Empty;
            if (proj.def?.graphicData?.texPath != null &&
                proj.def.graphicData.texPath.IndexOf("invis", StringComparison.OrdinalIgnoreCase) >= 0 &&
                (proj.def.projectile?.explosionRadius ?? 0f) <= 0.1f)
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

            var flightInst = TM_VfxPlayer.PlayAt(
                proj.Map,
                pal.FlightVfxDefName,
                proj.DrawPos,
                pal.Primary,
                pal.Glow,
                rank,
                scale: 0.78f,
                directionDeg: dirDeg,
                attached: proj);

            float expR = proj.def?.projectile?.explosionRadius ?? 0f;
            float impScale = expR > 1.2f ? Mathf.Clamp(0.68f + expR * 0.18f, 0.75f, 1.65f) : 0.78f;

            if (ActiveProjectiles.Count > 512)
                ActiveProjectiles.Clear();

            ActiveProjectiles[proj.thingIDNumber] = new TrackedProjectile
            {
                Caster = caster,
                Ability = tmDef,
                Palette = pal,
                Rank = rank,
                ImpactScale = impScale,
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
                TM_VfxPlayer.PlayAt(
                    proj.Map,
                    tracked.Palette.ImpactVfxDefName,
                    proj.DrawPos,
                    tracked.Palette.Primary,
                    tracked.Palette.Glow,
                    tracked.Rank,
                    scale: tracked.ImpactScale);
            }
        }
    }

    [HarmonyPatch(typeof(Verb_UseAbility), "TryCastShot")]
    internal static class Patch_VerbUseAbility_TryCastShot_Vfx
    {
        private static void Postfix(Verb_UseAbility __instance, bool __result)
        {
            if (__result)
                TM_WarmupAndProjectileVfx.NotifyAbilityCast(__instance);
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
