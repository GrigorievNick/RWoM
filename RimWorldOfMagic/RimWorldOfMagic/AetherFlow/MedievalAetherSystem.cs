using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AbilityUser;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.AetherFlow
{
    [StaticConstructorOnStartup]
    internal static class MedievalAetherVisualCache
    {
        public static readonly int ColorPropId = Shader.PropertyToID("_Color");

        private static Material weathervaneCrystalMat;
        private static Material weathervaneGlowMat;
        private static Material brazierFlameGlowMat;
        private static Material breezeSwirlGlowMat;
        private static Material windmillRotorMat;
        private static bool initialized;

        static MedievalAetherVisualCache()
        {
            EnsureLoaded();
        }

        private static void EnsureLoaded()
        {
            if (initialized || !UnityData.IsInMainThread) return;
            initialized = true;
            try
            {
                if (ContentFinder<Texture2D>.Get("Buildings/AetherFlow/AetherWeathervane_Crystal", false) != null)
                {
                    weathervaneCrystalMat = MaterialPool.MatFrom(
                        "Buildings/AetherFlow/AetherWeathervane_Crystal",
                        ShaderDatabase.TransparentPostLight,
                        Color.white);
                }
                if (ContentFinder<Texture2D>.Get("Buildings/AetherFlow/AetherWeathervane_CrystalGlow", false) != null)
                {
                    weathervaneGlowMat = MaterialPool.MatFrom(
                        "Buildings/AetherFlow/AetherWeathervane_CrystalGlow",
                        ShaderDatabase.MoteGlow,
                        Color.white);
                }
                if (ContentFinder<Texture2D>.Get("Buildings/AetherFlow/AetherBrazier_FlameGlow", false) != null)
                {
                    brazierFlameGlowMat = MaterialPool.MatFrom(
                        "Buildings/AetherFlow/AetherBrazier_FlameGlow",
                        ShaderDatabase.MoteGlow,
                        Color.white);
                }
                if (ContentFinder<Texture2D>.Get("Buildings/AetherFlow/AetherBreeze_SwirlGlow", false) != null)
                {
                    breezeSwirlGlowMat = MaterialPool.MatFrom(
                        "Buildings/AetherFlow/AetherBreeze_SwirlGlow",
                        ShaderDatabase.MoteGlow,
                        Color.white);
                }
                if (ContentFinder<Texture2D>.Get("Buildings/AetherFlow/AetherWindmill_Rotor", false) != null)
                {
                    windmillRotorMat = MaterialPool.MatFrom(
                        "Buildings/AetherFlow/AetherWindmill_Rotor",
                        ShaderDatabase.Cutout,
                        Color.white);
                }
            }
            catch
            {
                // Headless unit test safety
            }
        }

        public static Material WeathervaneCrystalMat { get { EnsureLoaded(); return weathervaneCrystalMat; } }
        public static Material WeathervaneGlowMat { get { EnsureLoaded(); return weathervaneGlowMat; } }
        public static Material BrazierFlameGlowMat { get { EnsureLoaded(); return brazierFlameGlowMat; } }
        public static Material BreezeSwirlGlowMat { get { EnsureLoaded(); return breezeSwirlGlowMat; } }
        public static Material WindmillRotorMat { get { EnsureLoaded(); return windmillRotorMat; } }

        public static void DrawTintedPlane(Material mat, Vector3 pos, float angleDeg, Vector3 scale, Color tint)
        {
            if (mat == null || !UnityData.IsInMainThread) return;
            var block = Visuals.TM_WaylithShaderEngine.SharedBlock;
            block.Clear();
            block.SetColor(ColorPropId, tint);
            Matrix4x4 trs = Matrix4x4.TRS(pos, Quaternion.AngleAxis(angleDeg, Vector3.up), scale);
            Graphics.DrawMesh(MeshPool.plane10, trs, mat, 0, null, 0, block);
        }

        public static string Tr(string key, string fallback)
        {
            if (LanguageDatabase.activeLanguage != null && !string.IsNullOrEmpty(key) && key.CanTranslate())
                return key.Translate().Resolve();
            return fallback;
        }

        public static string TrFmt(string key, string fallbackFmt, params NamedArgument[] args)
        {
            if (LanguageDatabase.activeLanguage != null && !string.IsNullOrEmpty(key) && key.CanTranslate())
                return key.Translate(args).Resolve();
            object[] raw = new object[args.Length];
            for (int i = 0; i < args.Length; i++) raw[i] = args[i].arg;
            return string.Format(fallbackFmt, raw);
        }

        public static string FormatCompassBearing(Vector2 vel)
        {
            if (vel.sqrMagnitude < 0.000225f) // < 0.015 c/s
                return Tr("TM_AetherDir_Calm", "stagnant");

            float angle = Mathf.Atan2(vel.x, vel.y) * Mathf.Rad2Deg; // 0 = N (+Z), 90 = E (+X)
            if (angle < 0f) angle += 360f;
            int octant = Mathf.RoundToInt(angle / 45f) % 8;
            return octant switch
            {
                0 => Tr("TM_AetherDir_N", "N"),
                1 => Tr("TM_AetherDir_NE", "NE"),
                2 => Tr("TM_AetherDir_E", "E"),
                3 => Tr("TM_AetherDir_SE", "SE"),
                4 => Tr("TM_AetherDir_S", "S"),
                5 => Tr("TM_AetherDir_SW", "SW"),
                6 => Tr("TM_AetherDir_W", "W"),
                _ => Tr("TM_AetherDir_NW", "NW")
            };
        }
    }

    // ==================== 1.4 Aether Weathervane / Runestone Compass (1x1) ====================

    public class CompProperties_AetherWeathervane : CompProperties
    {
        public float crystalDrawSize = 1.00f;
        public float socketOffsetZ = 0.0703f; // Calibrated to bronze socket at y=110/256 on AetherWeathervane_Base.png

        public CompProperties_AetherWeathervane()
        {
            compClass = typeof(CompAetherWeathervane);
        }
    }

    public sealed class CompAetherWeathervane : ThingComp
    {
        private float currentAngleDeg;
        private bool angleInitialized;
        private Color smoothedCrystalColor = new Color(0.32f, 0.90f, 1.00f, 1f);

        public CompProperties_AetherWeathervane Props => (CompProperties_AetherWeathervane)props;
        public float CurrentAngleDeg => currentAngleDeg;

        public static Color EvaluateWeathervaneEssenceColor(LocalAetherCellSample s, out float glowIntensity, out int dominantImpuritySlot)
        {
            dominantImpuritySlot = -1;
            if (s.Density < 0.22f)
            {
                glowIntensity = Mathf.Lerp(0.10f, 0.26f, Mathf.Clamp01(s.Density / 0.22f));
                return new Color(0.42f, 0.50f, 0.60f, 1f); // Dim vacuum slate
            }

            int dom = s.DominantImpurity(out float impConc);
            Color baseCol;
            if (dom >= 0 && impConc >= 0.14f)
            {
                dominantImpuritySlot = dom;
                baseCol = dom switch
                {
                    0 => new Color(0.66f, 0.95f, 0.26f, 1f), // Necrotic Miasma (Chartreuse-Emerald)
                    1 => new Color(0.82f, 0.40f, 1.00f, 1f), // Wild Surge (Arcane Violet)
                    2 => new Color(0.28f, 1.00f, 0.68f, 1f), // Anima Grace (Luminous Emerald-Teal)
                    3 => new Color(1.00f, 0.24f, 0.40f, 1f), // Void Haze (Deep Crimson)
                    _ => new Color(0.28f, 0.90f, 1.00f, 1f)
                };
            }
            else
            {
                baseCol = new Color(0.28f, 0.90f, 1.00f, 1f); // Pure Aether (Crystal Cyan)
            }

            float densityGlow = Mathf.Lerp(0.35f, 0.95f, Mathf.Clamp01((s.Density - 0.25f) / 1.45f));
            float speedBoost = Mathf.Clamp01(s.Speed / 0.30f) * 0.25f;
            glowIntensity = Mathf.Clamp(densityGlow + speedBoost, 0.15f, 1.20f);
            return baseCol;
        }

        public float ComputeTargetAngleDeg(LocalAetherCellSample s, float timeSec)
        {
            Vector2 v = new Vector2(s.VelocityX, s.VelocityZ);
            if (v.sqrMagnitude >= 0.000144f) // >= 0.012 c/s
            {
                float deg = Mathf.Atan2(v.x, v.y) * Mathf.Rad2Deg;
                if (deg < 0f) deg += 360f;
                return deg;
            }
            // Gentle idle magnetic shimmer when air is completely stagnant
            float seed = ((parent?.thingIDNumber ?? 17) * 37) % 360;
            return Mathf.Repeat(seed + Mathf.Sin(timeSec * 0.55f + seed * 0.05f) * 8f, 360f);
        }

        public void SyncImmediateForTest()
        {
            if (parent?.Map == null) return;
            var flow = MapComponent_AetherFlow.For(parent.Map);
            if (flow == null) return;
            LocalAetherCellSample s = flow.SampleCell(parent.Position);
            currentAngleDeg = ComputeTargetAngleDeg(s, 0f);
            smoothedCrystalColor = EvaluateWeathervaneEssenceColor(s, out _, out _);
            angleInitialized = true;
        }

        public override void PostDraw()
        {
            base.PostDraw();
            if (parent == null || !parent.Spawned || parent.Map == null || !AetherFlowToggleUtility.IsEnabled)
                return;

            var flow = MapComponent_AetherFlow.For(parent.Map);
            LocalAetherCellSample s = flow != null
                ? flow.SampleCell(parent.Position)
                : new LocalAetherCellSample { Density = 1f };

            float nowSec = Time.realtimeSinceStartup;
            float targetDeg = ComputeTargetAngleDeg(s, nowSec);
            float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.10f);

            if (!angleInitialized)
            {
                currentAngleDeg = targetDeg;
                angleInitialized = true;
            }
            else
            {
                float followRate = Mathf.Lerp(2.4f, 7.5f, Mathf.Clamp01(s.Speed / 0.25f));
                currentAngleDeg = Mathf.Repeat(Mathf.LerpAngle(currentAngleDeg, targetDeg, 1f - Mathf.Exp(-followRate * dt)), 360f);
            }

            Color targetCol = EvaluateWeathervaneEssenceColor(s, out float glowBase, out _);
            smoothedCrystalColor = Color.Lerp(smoothedCrystalColor, targetCol, 1f - Mathf.Exp(-5.5f * dt));

            // Pulse frequency & amplitude scale with flow speed!
            float pulseFreq = Mathf.Lerp(1.6f, 5.2f, Mathf.Clamp01(s.Speed / 0.30f));
            float phase = (parent.thingIDNumber & 63) * 0.19f;
            float pulse = 0.86f + 0.14f * Mathf.Sin(nowSec * pulseFreq + phase);

            float sz = Props.crystalDrawSize;
            Vector3 crystalPos = parent.DrawPos + new Vector3(0f, Altitudes.AltInc * 1.5f, Props.socketOffsetZ * sz);
            Vector3 glowPos = crystalPos + new Vector3(0f, Altitudes.AltInc * 0.5f, 0f);

            // Pass 1: Crisp dark-outlined crystal needle tinted to live essence color
            Color bodyTint = Color.Lerp(new Color(0.85f, 0.90f, 0.95f, 1f), smoothedCrystalColor, 0.82f);
            bodyTint.a = 1f;
            MedievalAetherVisualCache.DrawTintedPlane(
                MedievalAetherVisualCache.WeathervaneCrystalMat,
                crystalPos,
                currentAngleDeg,
                new Vector3(sz, 1f, sz),
                bodyTint);

            // Pass 2: Additive pulsing MoteGlow shader halo matching exact crystal rotation
            float glowAlpha = Mathf.Clamp01(glowBase * pulse * 0.82f);
            if (glowAlpha > 0.03f)
            {
                float glowScale = sz * (1.02f + 0.05f * pulse);
                Color glowCol = new Color(smoothedCrystalColor.r, smoothedCrystalColor.g, smoothedCrystalColor.b, glowAlpha);
                MedievalAetherVisualCache.DrawTintedPlane(
                    MedievalAetherVisualCache.WeathervaneGlowMat,
                    glowPos,
                    currentAngleDeg,
                    new Vector3(glowScale, 1f, glowScale),
                    glowCol);
            }
        }

        public override string CompInspectStringExtra()
        {
            if (parent?.Map == null || !AetherFlowToggleUtility.IsEnabled)
                return null;

            var flow = MapComponent_AetherFlow.For(parent.Map);
            if (flow == null) return null;

            LocalAetherCellSample s = flow.SampleCell(parent.Position);
            int densityPct = Mathf.RoundToInt(s.Density * 100f);
            float speedCellsPerSec = s.Speed * AetherSourceUIUtility.StepsPerSecond;
            string bearing = MedievalAetherVisualCache.FormatCompassBearing(new Vector2(s.VelocityX, s.VelocityZ));

            EvaluateWeathervaneEssenceColor(s, out _, out int domSlot);
            string essenceLabel = domSlot >= 0
                ? $"{AetherFluidUtility.GetSlotLabel(domSlot)} ({Mathf.RoundToInt(s.GetImpurity(domSlot) * 100f)}%)"
                : MedievalAetherVisualCache.Tr("TM_AetherFluid_PureMana", "Pure Mana");

            string line1 = MedievalAetherVisualCache.TrFmt(
                "TM_AetherWeathervane_InspectLocal",
                "Current: {0}% Aether · Drift {1} c/s ({2}) · {3}",
                densityPct,
                speedCellsPerSec.ToString("F2", CultureInfo.InvariantCulture),
                bearing,
                essenceLabel);

            // Home-tile 12-hour barometric trend (no world map forecast, strictly local home-tile pressure barometer!)
            RimWorld.Planet.PlanetTile tile = Compatibility.TrueLevelsCompat.ResolveColonyGroundTile(parent.Map, out _);
            var wc = WorldComponent_AetherCurrents.Current;
            if (wc != null && tile.Valid)
            {
                WorldAetherSample nowW = wc.SampleTile(tile, 0);
                WorldAetherSample h12W = wc.SampleTile(tile, 30000); // +12h
                int nowAmb = Mathf.RoundToInt(nowW.EffectiveDensity * 100f);
                int h12Amb = Mathf.RoundToInt(h12W.EffectiveDensity * 100f);
                int diff = h12Amb - nowAmb;
                string trend = diff >= 6
                    ? MedievalAetherVisualCache.Tr("TM_AetherWeathervane_TrendRising", "Rising ↑")
                    : (diff <= -6
                        ? MedievalAetherVisualCache.Tr("TM_AetherWeathervane_TrendFalling", "Falling ↓")
                        : MedievalAetherVisualCache.Tr("TM_AetherWeathervane_TrendSteady", "Steady →"));

                string line2 = MedievalAetherVisualCache.TrFmt(
                    "TM_AetherWeathervane_InspectBarometer",
                    "12h home barometer: {0} ({1}% -> {2}%)",
                    trend,
                    nowAmb,
                    h12Amb);
                return line1 + "\n" + line2;
            }

            return line1;
        }
    }

    // ==================== 2.3 Directional Aether Draft Brazier (1x1 Rotatable) ====================

    public class CompProperties_AetherDraftBrazier : CompProperties
    {
        public int draftCorridorLength = 5;
        public float draftVelocityPerStep = 0.22f;

        public CompProperties_AetherDraftBrazier()
        {
            compClass = typeof(CompAetherDraftBrazier);
        }
    }

    public sealed class CompAetherDraftBrazier : ThingComp
    {
        public const float AetherPerStep = 0.010f;          // +4.0%/s Pure Aether
        public const float ManaWoodGracePerStep = 0.0020f;  // +0.8%/s Anima Grace when burning Wood of Knowledge
        public const float EquilibriumCeiling = 1.15f;      // 115% safe corridor equilibrium

        private bool burningManaWood;
        private float standaloneFuelBuffer;
        private int nextSparkTick;
        private bool lastLitGlowerState;

        public CompProperties_AetherDraftBrazier Props => (CompProperties_AetherDraftBrazier)props;
        public bool BurningManaWood => burningManaWood;

        public bool IsLit
        {
            get
            {
                if (!AetherFlowToggleUtility.IsEnabled || parent == null || !parent.Spawned)
                    return false;
                if (!FlickUtility.WantsToBeOn(parent))
                    return false;
                var refuel = parent.GetComp<CompRefuelable>();
                return refuel != null ? refuel.HasFuel : standaloneFuelBuffer > 0.001f;
            }
        }

        public void LoadFuelForTesting(float amount, bool isManaWood = false)
        {
            burningManaWood = isManaWood;
            var refuel = parent?.GetComp<CompRefuelable>();
            if (refuel != null)
                refuel.Refuel(amount);
            else
                standaloneFuelBuffer = amount;
        }

        public void NotifyRefueledWithThings(List<Thing> fuelThings)
        {
            if (fuelThings == null || fuelThings.Count == 0) return;
            for (int i = 0; i < fuelThings.Count; i++)
            {
                string dn = fuelThings[i]?.def?.defName;
                if (dn == "TM_KnowledgeWood")
                {
                    burningManaWood = true;
                    return;
                }
                if (dn == "RawMagicyte")
                {
                    burningManaWood = false;
                    return;
                }
            }
        }

        public override void CompTick()
        {
            base.CompTick();
            if (parent?.Map == null || !parent.Spawned) return;

            bool lit = IsLit;
            if (lit != lastLitGlowerState)
            {
                lastLitGlowerState = lit;
                parent.GetComp<CompGlower>()?.UpdateLit(parent.Map);
            }

            if (!lit) return;

            if (parent.GetComp<CompRefuelable>() == null && standaloneFuelBuffer > 0f)
                standaloneFuelBuffer = Mathf.Max(0f, standaloneFuelBuffer - (1.5f / 60000f));

            // Lively arcane fire & spark particle effect drifting along facing direction
            int now = Find.TickManager?.TicksGame ?? 0;
            if (now >= nextSparkTick && AetherTacticalCombatUtility.CanEmitLiveMapVisuals(parent.Map))
            {
                nextSparkTick = now + Rand.Range(34, 56);
                EmitArcaneFlameParticle();
            }
        }

        private void EmitArcaneFlameParticle()
        {
            Map map = parent.Map;
            if (map == null) return;
            IntVec3 dir = parent.Rotation.FacingCell;
            Vector3 basePos = parent.DrawPos + new Vector3(
                Rand.Range(-0.14f, 0.14f) + dir.x * 0.06f,
                Altitudes.AltInc * 2f,
                Rand.Range(-0.10f, 0.14f) + dir.z * 0.06f);

            float driftAngle = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg + Rand.Range(-18f, 18f);
            if (TorannMagicDefOf.Mote_SpiritFlame != null)
            {
                TM_MoteMaker.ThrowGenericMote(
                    TorannMagicDefOf.Mote_SpiritFlame,
                    basePos,
                    map,
                    Rand.Range(0.28f, 0.42f),
                    0.22f,
                    0.06f,
                    0.38f,
                    Rand.Range(-25, 25),
                    Rand.Range(0.35f, 0.65f),
                    driftAngle,
                    Rand.Range(0f, 360f));
            }
            else
            {
                FleckMaker.ThrowMicroSparks(basePos, map);
            }
        }

        public void TickFluidStep(ViscousAetherSolver solver)
        {
            if (!IsLit || solver == null || parent == null) return;
            IntVec3 origin = parent.Position;
            if (!solver.InBounds(origin.x, origin.z)) return;

            int oIdx = solver.CellToIndex(origin.x, origin.z);
            float curRho = solver.ReadDensity[oIdx];
            if (curRho < EquilibriumCeiling)
                solver.AddDensityImmediate(oIdx, Mathf.Min(AetherPerStep * 1.6f, EquilibriumCeiling - curRho));

            if (burningManaWood)
                solver.AddImpurityImmediate(oIdx, TMAetherImpurityRegistry.SlotAnimaGrace, ManaWoodGracePerStep);

            IntVec3 dir = parent.Rotation.FacingCell;
            float targetOriginVel = Props.draftVelocityPerStep;
            float curOriginAlong = solver.ReadVelX[oIdx] * dir.x + solver.ReadVelZ[oIdx] * dir.z;
            if (curOriginAlong < targetOriginVel)
            {
                float boost = (targetOriginVel - curOriginAlong) * 0.55f;
                solver.AddVelocityImmediate(oIdx, dir.x * boost, dir.z * boost);
            }

            // Gently pull stagnant Aether from 1 cell behind into the brazier draft stream
            IntVec3 behind = origin - dir;
            if (solver.InBounds(behind.x, behind.z))
            {
                int bIdx = solver.CellToIndex(behind.x, behind.z);
                if (solver.Permeability[bIdx] > 0.03f || solver.DuctMask[bIdx] != 0)
                {
                    float curBehindAlong = solver.ReadVelX[bIdx] * dir.x + solver.ReadVelZ[bIdx] * dir.z;
                    float targetBehind = targetOriginVel * 0.55f;
                    if (curBehindAlong < targetBehind)
                    {
                        float bBoost = (targetBehind - curBehindAlong) * 0.45f;
                        solver.AddVelocityImmediate(bIdx, dir.x * bBoost, dir.z * bBoost);
                    }
                    float pull = Mathf.Min(0.025f, Mathf.Max(0f, solver.ReadDensity[bIdx] - 0.35f) * 0.08f);
                    if (pull > 0.0005f)
                    {
                        float taken = solver.ConsumeDensityImmediate(bIdx, pull);
                        solver.AddDensityImmediate(oIdx, taken);
                    }
                }
            }

            // Propel directional draft corridor forward (up to 5 tiles, stopping cleanly at 0% blocking walls / solid rock)
            int prevIdx = oIdx;
            int len = Mathf.Max(1, Props.draftCorridorLength);
            for (int step = 1; step <= len; step++)
            {
                IntVec3 c = origin + dir * step;
                if (!solver.InBounds(c.x, c.z)) break;
                int cIdx = solver.CellToIndex(c.x, c.z);
                if (solver.Permeability[cIdx] <= 0.03f && solver.DuctMask[cIdx] == 0)
                    break;

                float falloff = Mathf.Lerp(1.0f, 0.42f, (step - 1f) / Mathf.Max(1f, len - 1f));
                float cRho = solver.ReadDensity[cIdx];
                if (cRho < EquilibriumCeiling)
                    solver.AddDensityImmediate(cIdx, Mathf.Min(AetherPerStep * 0.85f * falloff, EquilibriumCeiling - cRho));
                if (burningManaWood)
                    solver.AddImpurityImmediate(cIdx, TMAetherImpurityRegistry.SlotAnimaGrace, ManaWoodGracePerStep * 0.45f * falloff);

                float curAlong = solver.ReadVelX[cIdx] * dir.x + solver.ReadVelZ[cIdx] * dir.z;
                float targetAlong = Props.draftVelocityPerStep * falloff;
                if (curAlong < targetAlong)
                {
                    float boost = (targetAlong - curAlong) * 0.55f;
                    solver.AddVelocityImmediate(cIdx, dir.x * boost, dir.z * boost);
                }

                // Smooth convective transport along tunnel + closed-end backpressure recirculation so dead-end rooms never vacuum-starve!
                float prevRho = solver.ReadDensity[prevIdx];
                float dstRho = solver.ReadDensity[cIdx];
                if (prevRho > dstRho + 0.02f)
                {
                    float shift = Mathf.Min((prevRho - dstRho) * 0.18f * falloff, 0.045f);
                    float moved = solver.ConsumeDensityImmediate(prevIdx, shift);
                    if (moved > 0f)
                        solver.AddDensityImmediate(cIdx, moved);
                }
                else if (dstRho > prevRho + 0.10f)
                {
                    float recirc = Mathf.Min((dstRho - prevRho) * 0.24f, 0.065f);
                    float moved = solver.ConsumeDensityImmediate(cIdx, recirc);
                    if (moved > 0f)
                        solver.AddDensityImmediate(prevIdx, moved);
                }
                prevIdx = cIdx;
            }
        }

        public override void PostDraw()
        {
            base.PostDraw();
            if (!IsLit) return;

            float t = Time.realtimeSinceStartup;
            float phase = (parent.thingIDNumber & 127) * 0.31f;
            float flicker = 0.82f + 0.11f * Mathf.Sin(t * 9.3f + phase) + 0.07f * Mathf.Cos(t * 15.7f + phase * 1.4f);

            IntVec3 dir = parent.Rotation.FacingCell;
            Vector3 pos = parent.DrawPos + new Vector3(
                dir.x * 0.055f + Mathf.Sin(t * 6.4f + phase) * 0.015f,
                Altitudes.AltInc * 1.8f,
                0.04f + dir.z * 0.055f + Mathf.Cos(t * 7.8f + phase) * 0.015f);

            float sz = 0.62f * flicker;
            Color flameCol = burningManaWood
                ? new Color(0.32f, 0.98f, 0.84f, 0.62f * flicker)
                : new Color(0.28f, 0.88f, 1.00f, 0.62f * flicker);

            float leanAngle = dir.x * 16f;
            MedievalAetherVisualCache.DrawTintedPlane(
                MedievalAetherVisualCache.BrazierFlameGlowMat,
                pos,
                leanAngle,
                new Vector3(sz, 1f, sz * 1.12f),
                flameCol);
        }

        public override void PostDrawExtraSelectionOverlays()
        {
            base.PostDrawExtraSelectionOverlays();
            if (parent?.Map == null) return;
            DrawCorridorCellsOverlay(parent.Map, parent.Position, parent.Rotation, Props.draftCorridorLength);
        }

        public static void DrawCorridorCellsOverlay(Map map, IntVec3 origin, Rot4 rot, int length)
        {
            if (map == null) return;
            var flow = MapComponent_AetherFlow.For(map);
            var solver = flow?.Solver;
            IntVec3 dir = rot.FacingCell;
            var cells = new List<IntVec3>(length);
            for (int s = 1; s <= length; s++)
            {
                IntVec3 c = origin + dir * s;
                if (!c.InBounds(map)) break;
                if (solver != null && solver.InBounds(c.x, c.z))
                {
                    int idx = solver.CellToIndex(c.x, c.z);
                    if (solver.Permeability[idx] <= 0.03f && solver.DuctMask[idx] == 0)
                        break;
                }
                cells.Add(c);
            }
            if (cells.Count > 0)
                GenDraw.DrawFieldEdges(cells, new Color(0.32f, 0.90f, 1.00f));
        }

        public override string CompInspectStringExtra()
        {
            if (!AetherFlowToggleUtility.IsEnabled) return null;
            string dirStr = MedievalAetherVisualCache.FormatCompassBearing(new Vector2(parent.Rotation.FacingCell.x, parent.Rotation.FacingCell.z));
            if (!IsLit)
            {
                return MedievalAetherVisualCache.TrFmt(
                    "TM_AetherDraftBrazier_InspectUnlit",
                    "Unlit · Draft direction: {0}",
                    dirStr);
            }

            string extra = burningManaWood
                ? MedievalAetherVisualCache.Tr("TM_AetherDraftBrazier_WoodBonus", " +0.8%/s Anima Grace")
                : string.Empty;
            return MedievalAetherVisualCache.TrFmt(
                "TM_AetherDraftBrazier_InspectLit",
                "Pushing Aether draft ({0}, {1} tiles) · +4.0%/s Pure Aether (up to 115%){2}",
                dirStr,
                Props.draftCorridorLength,
                extra);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref burningManaWood, "TM_brazierManaWood", false);
            Scribe_Values.Look(ref standaloneFuelBuffer, "TM_brazierStandaloneFuel", 0f);
        }
    }

    public sealed class PlaceWorker_ShowDraftBrazierFlow : PlaceWorker
    {
        public override void DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing thing = null)
        {
            Map map = Find.CurrentMap;
            if (map == null) return;
            MapComponent_AetherFlow.For(map)?.RequestPlacementOverlayPreview();
            int len = def.GetCompProperties<CompProperties_AetherDraftBrazier>()?.draftCorridorLength ?? 5;
            CompAetherDraftBrazier.DrawCorridorCellsOverlay(map, center, rot, len);
        }
    }

    [HarmonyPatch(typeof(CompRefuelable), nameof(CompRefuelable.Refuel), new Type[] { typeof(List<Thing>) })]
    public static class AetherDraftBrazier_RefuelThings_Patch
    {
        public static void Prefix(CompRefuelable __instance, List<Thing> fuelThings)
        {
            __instance?.parent?.GetComp<CompAetherDraftBrazier>()?.NotifyRefueledWithThings(fuelThings);
        }
    }

    // ==================== 3.4 Aether Breeze Cantrip (Summoned 1x1 Circulation Node) ====================

    public class Building_TMAetherBreeze : Building
    {
        public const float PocketRefreshPerStep = 0.006f; // +2.4%/s gentle stabilization up to 100%
        public const float PocketRefreshCeiling = 1.00f;
        public const int BreezeCorridorLength = 6;
        public const float BaseBreezeVelocity = 0.26f;

        private Rot4 flowRotation = Rot4.North;
        private float powerMultiplier = 1.0f;
        private int nextParticleTick;

        public Rot4 FlowRotation
        {
            get => flowRotation;
            set => flowRotation = value;
        }

        public float PowerMultiplier
        {
            get => powerMultiplier;
            set => powerMultiplier = Mathf.Clamp(value, 0.5f, 2.5f);
        }

        protected override void Tick()
        {
            base.Tick();
            if (!Spawned || Map == null || !AetherFlowToggleUtility.IsEnabled)
                return;

            int now = Find.TickManager?.TicksGame ?? 0;
            if (now >= nextParticleTick && AetherTacticalCombatUtility.CanEmitLiveMapVisuals(Map))
            {
                nextParticleTick = now + Rand.Range(40, 64);
                EmitBreezeParticle();
            }
        }

        private void EmitBreezeParticle()
        {
            IntVec3 dir = flowRotation.FacingCell;
            Vector3 pos = DrawPos + new Vector3(
                Rand.Range(-0.16f, 0.16f),
                Altitudes.AltInc * 2f,
                Rand.Range(-0.16f, 0.16f));
            float angle = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg + Rand.Range(-14f, 14f);

            ThingDef moteDef = TorannMagicDefOf.Mote_ManaPuff ?? TorannMagicDefOf.Mote_ArcaneStream;
            if (moteDef != null)
            {
                TM_MoteMaker.ThrowGenericMote(
                    moteDef,
                    pos,
                    Map,
                    Rand.Range(0.24f, 0.36f),
                    0.20f,
                    0.08f,
                    0.45f,
                    Rand.Range(-40, 40),
                    Rand.Range(0.55f, 0.90f),
                    angle,
                    Rand.Range(0f, 360f));
            }
        }

        public void TickFluidStep(ViscousAetherSolver solver)
        {
            if (!Spawned || Destroyed || solver == null || !AetherFlowToggleUtility.IsEnabled)
                return;

            IntVec3 origin = Position;
            if (!solver.InBounds(origin.x, origin.z)) return;

            int oIdx = solver.CellToIndex(origin.x, origin.z);
            if (solver.ReadDensity[oIdx] < PocketRefreshCeiling)
            {
                solver.AddDensityImmediate(
                    oIdx,
                    Mathf.Min(PocketRefreshPerStep * 1.5f * powerMultiplier, PocketRefreshCeiling - solver.ReadDensity[oIdx]));
            }

            IntVec3 dir = flowRotation.FacingCell;
            float vel = BaseBreezeVelocity * powerMultiplier;
            float curOriginAlong = solver.ReadVelX[oIdx] * dir.x + solver.ReadVelZ[oIdx] * dir.z;
            if (curOriginAlong < vel)
            {
                float boost = (vel - curOriginAlong) * 0.55f;
                solver.AddVelocityImmediate(oIdx, dir.x * boost, dir.z * boost);
            }

            IntVec3 behind = origin - dir;
            if (solver.InBounds(behind.x, behind.z))
            {
                int bIdx = solver.CellToIndex(behind.x, behind.z);
                if (solver.Permeability[bIdx] > 0.03f || solver.DuctMask[bIdx] != 0)
                {
                    float curBehindAlong = solver.ReadVelX[bIdx] * dir.x + solver.ReadVelZ[bIdx] * dir.z;
                    float targetBehind = vel * 0.60f;
                    if (curBehindAlong < targetBehind)
                    {
                        float bBoost = (targetBehind - curBehindAlong) * 0.45f;
                        solver.AddVelocityImmediate(bIdx, dir.x * bBoost, dir.z * bBoost);
                    }
                    float pull = Mathf.Min(0.030f, Mathf.Max(0f, solver.ReadDensity[bIdx] - 0.35f) * 0.10f);
                    if (pull > 0.0005f)
                    {
                        float taken = solver.ConsumeDensityImmediate(bIdx, pull);
                        solver.AddDensityImmediate(oIdx, taken);
                    }
                }
            }

            int prevIdx = oIdx;
            for (int step = 1; step <= BreezeCorridorLength; step++)
            {
                IntVec3 c = origin + dir * step;
                if (!solver.InBounds(c.x, c.z)) break;
                int cIdx = solver.CellToIndex(c.x, c.z);
                if (solver.Permeability[cIdx] <= 0.03f && solver.DuctMask[cIdx] == 0)
                    break;

                float falloff = Mathf.Lerp(1.0f, 0.40f, (step - 1f) / (BreezeCorridorLength - 1f));
                if (solver.ReadDensity[cIdx] < PocketRefreshCeiling)
                {
                    solver.AddDensityImmediate(
                        cIdx,
                        Mathf.Min(PocketRefreshPerStep * 0.75f * powerMultiplier * falloff, PocketRefreshCeiling - solver.ReadDensity[cIdx]));
                }

                float curAlong = solver.ReadVelX[cIdx] * dir.x + solver.ReadVelZ[cIdx] * dir.z;
                float targetAlong = vel * falloff;
                if (curAlong < targetAlong)
                {
                    float boost = (targetAlong - curAlong) * 0.55f;
                    solver.AddVelocityImmediate(cIdx, dir.x * boost, dir.z * boost);
                }

                float prevRho = solver.ReadDensity[prevIdx];
                float dstRho = solver.ReadDensity[cIdx];
                if (prevRho > dstRho + 0.015f)
                {
                    float shift = Mathf.Min((prevRho - dstRho) * 0.18f * falloff, 0.055f);
                    float moved = solver.ConsumeDensityImmediate(prevIdx, shift);
                    if (moved > 0f)
                        solver.AddDensityImmediate(cIdx, moved);
                }
                else if (dstRho > prevRho + 0.10f)
                {
                    float recirc = Mathf.Min((dstRho - prevRho) * 0.24f, 0.065f);
                    float moved = solver.ConsumeDensityImmediate(cIdx, recirc);
                    if (moved > 0f)
                        solver.AddDensityImmediate(prevIdx, moved);
                }
                prevIdx = cIdx;
            }
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            base.DrawAt(drawLoc, flip);
            if (!Spawned || !AetherFlowToggleUtility.IsEnabled) return;

            float t = Time.realtimeSinceStartup;
            float spinAngle = Mathf.Repeat(t * 85f + (thingIDNumber % 90) * 4f, 360f);
            float pulse = 0.88f + 0.12f * Mathf.Sin(t * 4.2f + (thingIDNumber & 31));
            Vector3 vortexPos = drawLoc + new Vector3(0f, Altitudes.AltInc * 1.6f, 0.01f);
            float sz = 0.72f * pulse;
            MedievalAetherVisualCache.DrawTintedPlane(
                MedievalAetherVisualCache.BreezeSwirlGlowMat,
                vortexPos,
                spinAngle,
                new Vector3(sz, 1f, sz),
                new Color(0.36f, 0.96f, 1.00f, 0.56f * pulse));
        }

        public override void DrawExtraSelectionOverlays()
        {
            base.DrawExtraSelectionOverlays();
            if (Map == null) return;
            CompAetherDraftBrazier.DrawCorridorCellsOverlay(Map, Position, flowRotation, BreezeCorridorLength);
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos())
                yield return g;

            string dirStr = MedievalAetherVisualCache.FormatCompassBearing(new Vector2(flowRotation.FacingCell.x, flowRotation.FacingCell.z));
            yield return new Command_Action
            {
                defaultLabel = MedievalAetherVisualCache.TrFmt("TM_AetherBreeze_RotateBtn", "Direction: {0}", dirStr),
                defaultDesc = MedievalAetherVisualCache.Tr("TM_AetherBreeze_RotateDesc", "Rotate the direction in which this Aether Breeze node propels ambient mana currents."),
                icon = AetherOverlayUI.OverlayIcon,
                action = () =>
                {
                    flowRotation.Rotate(RotationDirection.Clockwise);
                }
            };

            yield return new Command_Action
            {
                defaultLabel = MedievalAetherVisualCache.Tr("TM_AetherBreeze_DismissBtn", "Dismiss Aether Breeze"),
                defaultDesc = MedievalAetherVisualCache.Tr("TM_AetherBreeze_DismissDesc", "Dispel this summoned Aether Breeze node and release its reserved mana upkeep."),
                icon = ContentFinder<Texture2D>.Get("UI/dismissaetherbreeze", false) ?? TexCommand.DesirePower,
                action = () =>
                {
                    if (!Destroyed)
                        Destroy(DestroyMode.Vanish);
                }
            };
        }

        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString();
            if (!AetherFlowToggleUtility.IsEnabled)
                return baseStr;

            string dirStr = MedievalAetherVisualCache.FormatCompassBearing(new Vector2(flowRotation.FacingCell.x, flowRotation.FacingCell.z));
            Pawn spawner = GetComp<CompSummoned>()?.Spawner;
            string line = spawner != null
                ? MedievalAetherVisualCache.TrFmt(
                    "TM_AetherBreeze_InspectWithCaster",
                    "Circulating Aether ({0}, {1} tiles) · Sustained by {2}",
                    dirStr,
                    BreezeCorridorLength,
                    spawner.LabelShort)
                : MedievalAetherVisualCache.TrFmt(
                    "TM_AetherBreeze_Inspect",
                    "Circulating Aether ({0}, {1} tiles) · +2.4%/s pocket stabilization",
                    dirStr,
                    BreezeCorridorLength);

            return string.IsNullOrEmpty(baseStr) ? line : (baseStr + "\n" + line);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref flowRotation, "TM_breezeFlowRot", Rot4.North);
            Scribe_Values.Look(ref powerMultiplier, "TM_breezePowerMult", 1.0f);
        }
    }

    public class Projectile_AetherBreeze : Projectile_AbilityBase
    {
        private bool primed;

        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Map map = base.Map;
            base.Impact(hitThing, blockedByShield);
            if (primed || map == null) return;

            Pawn pawn = launcher as Pawn;
            CompAbilityUserMagic comp = pawn?.GetCompAbilityUserMagic();
            if (pawn == null || comp == null) return;

            CellRect cellRect = CellRect.CenteredOn(base.Position, 1);
            cellRect.ClipInsideMap(map);
            IntVec3 centerCell = cellRect.CenterCell;

            ThingDef nodeDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_AetherBreezeNode");
            if (nodeDef == null) return;

            if (Compatibility.AbilityTargeting.TryFindNearbyDeployCell(map, centerCell, nodeDef, out IntVec3 deployPos))
            {
                try
                {
                    Thing thing = ThingMaker.MakeThing(nodeDef);
                    thing.SetFaction(pawn.Faction);

                    var sumComp = thing.TryGetComp<CompSummoned>();
                    if (sumComp != null)
                    {
                        sumComp.Temporary = false;
                        sumComp.Spawner = pawn;
                        sumComp.sustained = true;
                    }

                    Rot4 initialDir = Rot4.North;
                    IntVec3 delta = deployPos - pawn.Position;
                    if (delta.x != 0 || delta.z != 0)
                        initialDir = Rot4.FromAngleFlat(delta.AngleFlat);

                    if (thing is Building_TMAetherBreeze breeze)
                    {
                        breeze.FlowRotation = initialDir;
                        int pwrLvl = comp.MagicData?.MagicPowerSkill_Cantrips?.FirstOrDefault(x => x.label == "TM_Cantrips_pwr")?.level ?? 0;
                        breeze.PowerMultiplier = 1.0f + 0.08f * Mathf.Clamp(pwrLvl, 0, 15);
                    }

                    GenSpawn.Spawn(thing, deployPos, map, Rot4.North, WipeMode.Vanish);
                    comp.summonedAetherBreezes ??= new List<Thing>();
                    comp.summonedAetherBreezes.Add(thing);
                    primed = true;
                }
                catch (Exception ex)
                {
                    Log.Warning($"[RWoM] Failed to spawn TM_AetherBreezeNode: {ex.Message}");
                }
            }
            else
            {
                Messages.Message("InvalidSummon".Translate(), MessageTypeDefOf.RejectInput);
                if (TorannMagicDefOf.TM_AetherBreeze != null)
                    comp.Mana?.GainNeed(comp.ActualManaCost(TorannMagicDefOf.TM_AetherBreeze));
            }
        }
    }

    public class Verb_DismissAetherBreeze : Verb_UseAbility
    {
        protected override bool TryCastShot()
        {
            Pawn pawn = (currentTarget.Thing as Pawn) ?? CasterPawn;
            CompAbilityUserMagic comp = pawn?.GetCompAbilityUserMagic();
            if (comp != null && comp.IsMagicUser && comp.summonedAetherBreezes != null && comp.summonedAetherBreezes.Count > 0)
            {
                Thing node = comp.summonedAetherBreezes[0];
                comp.summonedAetherBreezes.RemoveAt(0);
                if (node != null && !node.Destroyed)
                    node.Destroy(DestroyMode.Vanish);
            }
            return true;
        }
    }

    // ==================== 4.1 Mountain's Heart / Geomantic Ley-Tap (2x2 Underground Source) ====================

    public class CompProperties_GeomanticLeyTap : CompProperties
    {
        public float minTapSpacing = 16.0f;

        public CompProperties_GeomanticLeyTap()
        {
            compClass = typeof(CompGeomanticLeyTap);
        }
    }

    public sealed class CompGeomanticLeyTap : ThingComp
    {
        public const float CoreAetherPerStep = 0.045f;      // +18.0%/s Pure Aether across 2x2 well
        public const float PerimeterAetherPerStep = 0.018f; // +7.2%/s across 12-tile adjacent perimeter
        public const float SubterraneanCeiling = 1.35f;     // 135% subterranean equilibrium
        public const float RadialPulseVelocity = 0.14f;     // Gentle outward underground flow pulse

        public CompProperties_GeomanticLeyTap Props => (CompProperties_GeomanticLeyTap)props;

        public static bool IsSubterraneanFootprintValid(Map map, CellRect rect)
        {
            if (map == null) return false;
            Compatibility.TrueLevelsCompat.ResolveColonyGroundTile(map, out int relativeFloor);
            if (relativeFloor < 0)
                return true;

            if (map.roofGrid == null) return false;
            for (int z = rect.minZ; z <= rect.maxZ; z++)
            {
                for (int x = rect.minX; x <= rect.maxX; x++)
                {
                    IntVec3 c = new IntVec3(x, 0, z);
                    if (!c.InBounds(map)) return false;
                    RoofDef r = map.roofGrid.RoofAt(c);
                    if (r == null || !r.isThickRoof)
                        return false;
                }
            }
            return true;
        }

        public bool IsActive
        {
            get
            {
                if (!AetherFlowToggleUtility.IsEnabled || parent == null || !parent.Spawned || parent.Map == null)
                    return false;
                if (!FlickUtility.WantsToBeOn(parent))
                    return false;
                return IsSubterraneanFootprintValid(parent.Map, parent.OccupiedRect());
            }
        }

        public void TickFluidStep(ViscousAetherSolver solver)
        {
            if (!IsActive || solver == null) return;

            CellRect rect = parent.OccupiedRect();
            Vector2 center2D = new Vector2((rect.minX + rect.maxX) * 0.5f, (rect.minZ + rect.maxZ) * 0.5f);

            // 1. Replenish 2x2 well core cells up to 135% Pure Aether
            float coreSum = 0f;
            int coreCount = 0;
            for (int z = rect.minZ; z <= rect.maxZ; z++)
            {
                for (int x = rect.minX; x <= rect.maxX; x++)
                {
                    if (!solver.InBounds(x, z)) continue;
                    int idx = solver.CellToIndex(x, z);
                    float cur = solver.ReadDensity[idx];
                    if (cur < SubterraneanCeiling)
                    {
                        float add = Mathf.Min(CoreAetherPerStep * 1.4f, SubterraneanCeiling - cur);
                        solver.AddDensityImmediate(idx, add);
                        cur += add;
                    }
                    coreSum += cur;
                    coreCount++;
                }
            }
            float coreAvg = coreCount > 0 ? (coreSum / coreCount) : 1.0f;
            // Scale radial outward velocity by available wellhead pressure so a depleted cave fills up before blowing outward!
            float pressurePulseScale = Mathf.Clamp01((coreAvg - 0.65f) / 0.55f);

            // 2. Nourish & pulse outward across 2-tile surrounding subterranean ring so cave halls circulate
            CellRect expanded = rect.ExpandedBy(2);
            for (int z = expanded.minZ; z <= expanded.maxZ; z++)
            {
                for (int x = expanded.minX; x <= expanded.maxX; x++)
                {
                    IntVec3 c = new IntVec3(x, 0, z);
                    if (rect.Contains(c) || !solver.InBounds(x, z)) continue;
                    int idx = solver.CellToIndex(x, z);
                    if (solver.Permeability[idx] <= 0.03f && solver.DuctMask[idx] == 0)
                        continue;

                    Vector2 radial = new Vector2(x - center2D.x, z - center2D.y);
                    float dist = radial.magnitude;
                    if (dist < 0.1f) continue;
                    Vector2 dir = radial / dist;
                    bool innerRing = dist <= 1.85f;

                    float cur = solver.ReadDensity[idx];
                    float ringAdd = innerRing ? (PerimeterAetherPerStep * 1.35f) : (PerimeterAetherPerStep * 0.65f);
                    if (cur < SubterraneanCeiling)
                        solver.AddDensityImmediate(idx, Mathf.Min(ringAdd, SubterraneanCeiling - cur));

                    if (pressurePulseScale > 0.05f)
                    {
                        float targetRadial = (innerRing ? RadialPulseVelocity : (RadialPulseVelocity * 0.60f)) * pressurePulseScale;
                        float curRadial = solver.ReadVelX[idx] * dir.x + solver.ReadVelZ[idx] * dir.y;
                        if (curRadial < targetRadial)
                        {
                            float boost = (targetRadial - curRadial) * 0.45f;
                            solver.AddVelocityImmediate(idx, dir.x * boost, dir.y * boost);
                        }
                    }
                }
            }
        }

        public override void PostDraw()
        {
            base.PostDraw();
            if (!IsActive) return;

            float t = Time.realtimeSinceStartup;
            float breath = 0.78f + 0.22f * Mathf.Sin(t * 2.1f + (parent.thingIDNumber & 31));
            Vector3 pitPos = parent.DrawPos + new Vector3(0f, Altitudes.AltInc * 1.2f, 0f);
            MedievalAetherVisualCache.DrawTintedPlane(
                MedievalAetherVisualCache.BrazierFlameGlowMat,
                pitPos,
                0f,
                new Vector3(1.15f, 1f, 1.15f),
                new Color(0.24f, 0.92f, 0.98f, 0.34f * breath));
        }

        public override void PostDrawExtraSelectionOverlays()
        {
            base.PostDrawExtraSelectionOverlays();
            if (parent?.Map != null)
                GenDraw.DrawRadiusRing(parent.Position, Props.minTapSpacing);
        }

        public override string CompInspectStringExtra()
        {
            if (!AetherFlowToggleUtility.IsEnabled || parent?.Map == null)
                return null;

            if (!IsSubterraneanFootprintValid(parent.Map, parent.OccupiedRect()))
            {
                return MedievalAetherVisualCache.Tr(
                    "TM_GeomanticLeyTap_InspectExposed",
                    "Dormant: requires Overhead Mountain roof or underground basement level");
            }

            if (!FlickUtility.WantsToBeOn(parent))
                return null;

            var flow = MapComponent_AetherFlow.For(parent.Map);
            int localPct = flow != null ? Mathf.RoundToInt(flow.SampleCell(parent.Position).Density * 100f) : 100;
            return MedievalAetherVisualCache.TrFmt(
                "TM_GeomanticLeyTap_InspectActive",
                "Earth ley-vein active ({0}% / 135%) · +18%/s subterranean Pure Aether & radial flow",
                localPct);
        }
    }

    public sealed class PlaceWorker_GeomanticLeyTap : PlaceWorker
    {
        public override AcceptanceReport AllowsPlacing(BuildableDef checkingDef, IntVec3 loc, Rot4 rot, Map map, Thing thingToIgnore = null, Thing thing = null)
        {
            if (map == null || checkingDef is not ThingDef td)
                return true;

            CellRect rect = GenAdj.OccupiedRect(loc, rot, td.size);
            if (!CompGeomanticLeyTap.IsSubterraneanFootprintValid(map, rect))
            {
                return MedievalAetherVisualCache.Tr(
                    "TM_GeomanticLeyTap_MustBeUnderMountain",
                    "Must be placed entirely beneath Overhead Mountain (thick rock roof) or on an underground floor.");
            }

            float minSpacing = td.GetCompProperties<CompProperties_GeomanticLeyTap>()?.minTapSpacing ?? 16.0f;
            float minSq = minSpacing * minSpacing;

            var buildings = map.listerThings?.AllThings;
            if (buildings != null)
            {
                for (int i = 0; i < buildings.Count; i++)
                {
                    Thing other = buildings[i];
                    if (other == null || other == thingToIgnore || other == thing || !other.Spawned) continue;
                    ThingDef builtDef = other.def;
                    ThingDef entityDef = other.def?.entityDefToBuild as ThingDef;
                    if (builtDef?.defName != "TM_GeomanticLeyTap" && entityDef?.defName != "TM_GeomanticLeyTap")
                        continue;

                    if (other.Position.DistanceToSquared(loc) < minSq)
                    {
                        return MedievalAetherVisualCache.TrFmt(
                            "TM_GeomanticLeyTap_TooClose",
                            "Too close to another Mountain's Heart ley-tap (minimum {0} tiles apart).",
                            Mathf.RoundToInt(minSpacing));
                    }
                }
            }

            return true;
        }

        public override void DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing thing = null)
        {
            Map map = Find.CurrentMap;
            if (map == null) return;
            MapComponent_AetherFlow.For(map)?.RequestPlacementOverlayPreview();
            float minSpacing = def.GetCompProperties<CompProperties_GeomanticLeyTap>()?.minTapSpacing ?? 16.0f;
            GenDraw.DrawRadiusRing(center, minSpacing);
        }
    }

    // ==================== 5.1 Aether Carousel Windmill (2x2 Base + Rotating Top-Down Rotor) ====================

    public class CompProperties_AetherWindmill : CompProperties
    {
        public float effectRadius = 4.9f;
        public float maxWorkbenchSpeedOffset = 0.35f;
        public float rotorDrawSize = 2.04f;

        public CompProperties_AetherWindmill()
        {
            compClass = typeof(CompAetherWindmill);
        }
    }

    public sealed class CompAetherWindmill : ThingComp
    {
        private float rotorAngleDeg;
        private float cachedFlowSpeed;
        private float cachedDensity = 1.0f;
        private Vector2 cachedFlowVec;

        public CompProperties_AetherWindmill Props => (CompProperties_AetherWindmill)props;
        public float RotorAngleDeg => rotorAngleDeg;
        public float CachedFlowSpeed => cachedFlowSpeed;
        public float CachedDensity => cachedDensity;

        public bool IsOperating =>
            AetherFlowToggleUtility.IsEnabled
            && parent != null
            && parent.Spawned
            && parent.Map != null
            && !parent.IsBrokenDown()
            && FlickUtility.WantsToBeOn(parent);

        public float SpinEfficiency01
        {
            get
            {
                if (!IsOperating) return 0f;
                RefreshSampleIfNeeded();
                if (cachedDensity < 0.30f || cachedFlowSpeed < 0.012f)
                    return 0f;

                float speed01 = Mathf.Clamp01((cachedFlowSpeed - 0.012f) / 0.23f);
                float densityFactor = Mathf.Clamp(cachedDensity / 0.90f, 0.35f, 1.15f);
                return Mathf.Clamp01(speed01 * densityFactor);
            }
        }

        public float CurrentWorkSpeedOffset
        {
            get
            {
                float eff = SpinEfficiency01;
                if (eff <= 0.001f) return 0f;
                return Mathf.Lerp(0.05f, Props.maxWorkbenchSpeedOffset, eff);
            }
        }

        public void RefreshSampleNow()
        {
            if (parent?.Map == null) return;
            var flow = MapComponent_AetherFlow.For(parent.Map);
            var solver = flow?.Solver;
            if (solver == null) return;

            CellRect rect = parent.OccupiedRect().ExpandedBy(1);
            float sumRho = 0f;
            Vector2 sumVel = Vector2.zero;
            float maxSpd = 0f;
            int count = 0;

            for (int z = rect.minZ; z <= rect.maxZ; z++)
            {
                for (int x = rect.minX; x <= rect.maxX; x++)
                {
                    if (!solver.InBounds(x, z)) continue;
                    int idx = solver.CellToIndex(x, z);
                    if (solver.Permeability[idx] <= 0.03f && solver.DuctMask[idx] == 0)
                        continue;
                    LocalAetherCellSample s = solver.SampleIndex(idx);
                    sumRho += s.Density;
                    Vector2 v = new Vector2(s.VelocityX, s.VelocityZ);
                    sumVel += v;
                    if (s.Speed > maxSpd) maxSpd = s.Speed;
                    count++;
                }
            }

            if (count > 0)
            {
                cachedDensity = sumRho / count;
                cachedFlowVec = sumVel / count;
                cachedFlowSpeed = Mathf.Lerp(cachedFlowVec.magnitude, maxSpd, 0.45f);
            }
        }

        private void RefreshSampleIfNeeded()
        {
            if (cachedFlowSpeed <= 0f && parent?.Map != null)
                RefreshSampleNow();
        }

        public void AdvanceRotorForTest(float dtSeconds)
        {
            RefreshSampleNow();
            float eff = SpinEfficiency01;
            if (eff <= 0.001f) return;
            float degPerSec = Mathf.Lerp(14f, 140f, eff);
            rotorAngleDeg = Mathf.Repeat(rotorAngleDeg + degPerSec * dtSeconds, 360f);
        }

        public void TickFluidStep(MapComponent_AetherFlow comp, ViscousAetherSolver solver)
        {
            if (!IsOperating || solver == null) return;
            RefreshSampleNow();

            float eff = SpinEfficiency01;
            if (eff <= 0.01f) return;

            // 1. Relay smooth circulation momentum downstream along the prevailing flow vector (damped to target speed)
            if (cachedFlowVec.sqrMagnitude > 1e-5f)
            {
                Vector2 dir = cachedFlowVec.normalized;
                CellRect ring = parent.OccupiedRect().ExpandedBy(1);
                float targetRelay = Mathf.Min(0.24f, cachedFlowSpeed * 1.05f);
                for (int z = ring.minZ; z <= ring.maxZ; z++)
                {
                    for (int x = ring.minX; x <= ring.maxX; x++)
                    {
                        if (!solver.InBounds(x, z)) continue;
                        int idx = solver.CellToIndex(x, z);
                        if (solver.Permeability[idx] <= 0.03f && solver.DuctMask[idx] == 0) continue;
                        float curAlong = solver.ReadVelX[idx] * dir.x + solver.ReadVelZ[idx] * dir.y;
                        if (curAlong < targetRelay)
                        {
                            float boost = (targetRelay - curAlong) * 0.35f * eff;
                            solver.AddVelocityImmediate(idx, dir.x * boost, dir.y * boost);
                        }
                    }
                }
            }

            // 2. Optional unpowered trickle feed into connected Aether Conduit networks
            AetherPipeNetwork net = comp?.GetPipeNetworkFor(parent);
            if (net != null && net.HasDownstreamConsumers(parent) && cachedDensity > 0.65f)
            {
                IntVec3 pos = parent.Position;
                if (solver.InBounds(pos.x, pos.z))
                {
                    int idx = solver.CellToIndex(pos.x, pos.z);
                    float offer = Mathf.Min(0.038f * eff, Mathf.Max(0f, solver.SampleIndex(idx).Density - 0.60f) * 0.25f);
                    if (offer > 0.0005f)
                    {
                        float sent = net.PushFluid(solver, -1, offer, parent);
                        if (sent > 0.0001f)
                            solver.ConsumeDensityImmediate(idx, sent);
                    }
                }
            }
        }

        public override void PostDraw()
        {
            base.PostDraw();
            if (parent == null || !parent.Spawned || !AetherFlowToggleUtility.IsEnabled)
                return;

            float eff = SpinEfficiency01;
            if (eff > 0.001f && Find.TickManager != null && !Find.TickManager.Paused)
            {
                float timeScale = Find.TickManager.TickRateMultiplier;
                float degPerSec = Mathf.Lerp(12f, 138f, eff) * Mathf.Clamp(timeScale, 0.5f, 3.0f);
                rotorAngleDeg = Mathf.Repeat(rotorAngleDeg + degPerSec * Mathf.Clamp(Time.deltaTime, 0f, 0.08f), 360f);
            }

            float sz = Props.rotorDrawSize;
            Vector3 rotorPos = parent.DrawPos + new Vector3(0f, Altitudes.AltInc * 1.4f, 0f);
            Material mat = MedievalAetherVisualCache.WindmillRotorMat;
            if (mat != null && UnityData.IsInMainThread)
            {
                Matrix4x4 trs = Matrix4x4.TRS(rotorPos, Quaternion.AngleAxis(rotorAngleDeg, Vector3.up), new Vector3(sz, 1f, sz));
                Graphics.DrawMesh(MeshPool.plane10, trs, mat, 0);
            }

            if (eff > 0.05f)
            {
                float hubGlow = 0.24f + 0.36f * eff;
                MedievalAetherVisualCache.DrawTintedPlane(
                    MedievalAetherVisualCache.BrazierFlameGlowMat,
                    rotorPos + new Vector3(0f, Altitudes.AltInc * 0.4f, 0f),
                    0f,
                    new Vector3(0.75f, 1f, 0.75f),
                    new Color(0.28f, 0.92f, 1.00f, hubGlow));
            }
        }

        public override void PostDrawExtraSelectionOverlays()
        {
            base.PostDrawExtraSelectionOverlays();
            if (parent?.Map != null)
                ManaCrucibleOverlayHelper.DrawCrucibleRadiusAndLinks(parent.Map, parent.Position, Props.effectRadius);
        }

        public override string CompInspectStringExtra()
        {
            if (!AetherFlowToggleUtility.IsEnabled || parent?.Map == null)
                return null;

            RefreshSampleIfNeeded();
            float speedCs = cachedFlowSpeed * AetherSourceUIUtility.StepsPerSecond;
            int bonusPct = Mathf.RoundToInt(CurrentWorkSpeedOffset * 100f);
            if (bonusPct <= 0)
            {
                return MedievalAetherVisualCache.TrFmt(
                    "TM_AetherWindmill_InspectBecalmed",
                    "Rotor becalmed (drift {0} c/s, {1}% Aether) — place in moving Aether stream or draft",
                    speedCs.ToString("F2", CultureInfo.InvariantCulture),
                    Mathf.RoundToInt(cachedDensity * 100f));
            }

            return MedievalAetherVisualCache.TrFmt(
                "TM_AetherWindmill_InspectSpinning",
                "Rotor spinning ({0} c/s, {1}% RPM) · Nearby workbenches: +{2}% speed",
                speedCs.ToString("F2", CultureInfo.InvariantCulture),
                Mathf.RoundToInt(SpinEfficiency01 * 100f),
                bonusPct);
        }
    }

    public sealed class PlaceWorker_ShowAetherWindmillRadius : PlaceWorker
    {
        public override void DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing thing = null)
        {
            Map map = Find.CurrentMap;
            if (map == null) return;
            MapComponent_AetherFlow.For(map)?.RequestPlacementOverlayPreview();
            float rad = def.GetCompProperties<CompProperties_AetherWindmill>()?.effectRadius ?? 4.9f;
            ManaCrucibleOverlayHelper.DrawCrucibleRadiusAndLinks(map, center, rad);
        }
    }

    [StaticConstructorOnStartup]
    public sealed class StatPart_AetherWindmill : StatPart
    {
        static StatPart_AetherWindmill()
        {
            EnsureRegistered();
        }

        public static void EnsureRegistered()
        {
            StatDef stat = StatDefOf.WorkTableWorkSpeedFactor;
            if (stat == null) return;
            stat.parts ??= new List<StatPart>();
            for (int i = 0; i < stat.parts.Count; i++)
            {
                if (stat.parts[i] is StatPart_AetherWindmill)
                    return;
            }
            stat.parts.Add(new StatPart_AetherWindmill { parentStat = stat });
        }

        public override void TransformValue(StatRequest req, ref float val)
        {
            if (!TryGetActiveBonus(req, out _, out float offset)) return;
            val += offset;
        }

        public override string ExplanationPart(StatRequest req)
        {
            if (!TryGetActiveBonus(req, out CompAetherWindmill wm, out float offset))
                return null;
            int pct = Mathf.RoundToInt(offset * 100f);
            return $"{wm.parent.LabelCap}: +{pct}%";
        }

        private static bool TryGetActiveBonus(StatRequest req, out CompAetherWindmill bestWindmill, out float offset)
        {
            bestWindmill = null;
            offset = 0f;
            if (!req.HasThing || req.Thing is not Building b || !b.Spawned || b.Map == null)
                return false;
            if (!(b is Building_WorkTable || b.def?.IsWorkTable == true))
                return false;

            var flow = MapComponent_AetherFlow.For(b.Map);
            if (flow == null) return false;

            // Yield cleanly if an active crystal-burning Mana Crucible already grants a stronger bonus to this bench
            if (flow.TryGetBestActiveManaCrucibleBonus(b.Position, out _, out float crucBonus) && crucBonus > 0f)
                return false;

            return flow.TryGetBestActiveAetherWindmillBonus(b.Position, out bestWindmill, out offset);
        }
    }
}
