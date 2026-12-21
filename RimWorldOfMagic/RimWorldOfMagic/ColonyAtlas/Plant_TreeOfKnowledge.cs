using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using TorannMagic.AetherFlow;
using UnityEngine;
using Verse;
using Verse.AI;

namespace TorannMagic.ColonyAtlas
{
    // Multi-stage visual progression & Aether/Cap ecology for Tree of Knowledge:
    //   0.00..0.08 : vanilla sowing graphic
    //   0.08..0.28 : Sprout (freshly planted seedling)
    //   0.28..0.55 : Bush (low leafy arcane shrub)
    //   0.55..0.85 : Immature (slender young tree)
    //   0.85..1.00 : Mature A/B (full ancient Tree of Knowledge)
    //   Leafless   : Leafless winter tree
    //
    // Balance & Ecology:
    //   - Aether Flow OFF: hard cap of 5 trees per map (blocks sowing #6+; pauses #6+ on existing saves).
    //   - Aether Flow ON : no hard sowing cap, but living trees siphon substantial ambient Aether in radius 2.2 with
    //     steep non-linear grove appetite DrainScale(N) = 1 + 0.55*(N-1) + 0.18*(N-1)^2.
    //     Local Aether < 25% halts growth (0%), desiccates arcane sap (0 wood yield if chopped), and withers/kills the tree;
    //     25%..60% throttles growth (12%..100%); >= 60% gives 100%..115%.
    [StaticConstructorOnStartup]
    public sealed class Plant_TreeOfKnowledge : Plant
    {
        public const string TreeDefName = "TM_TreeOfKnowledge";
        public const int MaxTreesWithoutAether = 5;
        public const float BaseGrowingDrainPerStep = 0.075f;
        public const float MatureMaintenanceDrainFactor = 0.65f;
        public const float HaltAetherDensityThreshold = 0.25f;
        public const float FullGrowthAetherDensityThreshold = 0.60f;
        public const float PeakLeylineDensityThreshold = 1.50f;
        public const int StarvationGraceFluidSteps = 20;
        public const float BaseWitherDamagePerStepFraction = 0.0011f;

        private static readonly Graphic sproutGraphic;
        private static readonly Graphic bushGraphic;

        private bool insideNaturalTickLong;
        private float lastSampledAetherDensity = -1f;
        private float lastGroveDrainScale = 1f;
        private int lastGroveTreeCount = 1;
        private int aetherStarvationSteps;
        private float aetherWitherDamageAccum;

        public bool IsInsideNaturalTickLong => insideNaturalTickLong;
        public float LastSampledAetherDensity => lastSampledAetherDensity;
        public float LastGroveDrainScale => lastGroveDrainScale;
        public int AetherStarvationSteps => aetherStarvationSteps;
        public bool IsWitheringFromAetherStarvation
            => AetherFlowToggleUtility.IsEnabled && aetherStarvationSteps >= StarvationGraceFluidSteps;

        static Plant_TreeOfKnowledge()
        {
            if (!UnityData.IsInMainThread)
                return;
            sproutGraphic = GraphicDatabase.Get<Graphic_Single>(
                "Things/Plant/TreeOfKnowledge_Sprout",
                ShaderDatabase.CutoutPlant,
                Vector2.one,
                Color.white);
            bushGraphic = GraphicDatabase.Get<Graphic_Single>(
                "Things/Plant/TreeOfKnowledge_Bush",
                ShaderDatabase.CutoutPlant,
                Vector2.one,
                Color.white);
        }

        public static float ComputeGroveDrainScale(int treeCount)
        {
            int n = Math.Max(1, treeCount);
            float d = n - 1;
            return 1.0f + 0.55f * d + 0.18f * d * d;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref aetherStarvationSteps, "tmAetherStarvationSteps", 0);
            Scribe_Values.Look(ref aetherWitherDamageAccum, "tmAetherWitherDmgAccum", 0f);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (aetherStarvationSteps < 0) aetherStarvationSteps = 0;
                if (float.IsNaN(aetherWitherDamageAccum) || aetherWitherDamageAccum < 0f) aetherWitherDamageAccum = 0f;
            }
        }

        public bool IsDesiccatedNoWoodYield()
        {
            if (!AetherFlowToggleUtility.IsEnabled)
                return false;
            if (aetherStarvationSteps >= StarvationGraceFluidSteps)
                return true;
            if (Spawned && Map != null && SampleCurrentLocalAetherDensity() < HaltAetherDensityThreshold)
                return true;
            return lastSampledAetherDensity >= 0f && lastSampledAetherDensity < HaltAetherDensityThreshold;
        }

        public override int YieldNow()
        {
            if (IsDesiccatedNoWoodYield())
                return 0;
            return base.YieldNow();
        }

        private int ResolveSafeMaxHitPoints()
        {
            if (def != null && def.useHitPoints)
            {
                if (StatDefOf.MaxHitPoints != null && StatDefOf.MaxHitPoints.workerClass != null)
                {
                    int statMax = MaxHitPoints;
                    if (statMax > 0)
                        return statMax;
                }
                if (def.statBases != null)
                {
                    for (int i = 0; i < def.statBases.Count; i++)
                    {
                        var sm = def.statBases[i];
                        if (sm?.stat != null && sm.stat.defName == "MaxHitPoints" && sm.value > 0f)
                            return Mathf.RoundToInt(sm.value);
                    }
                }
            }
            return HitPoints > 0 ? Mathf.Max(HitPoints, 300) : 300;
        }

        public bool ApplyAetherStarvationStep(float postDrainLocalDensity)
        {
            if (Destroyed)
                return true;

            if (!AetherFlowToggleUtility.IsEnabled || postDrainLocalDensity >= HaltAetherDensityThreshold)
            {
                if (aetherStarvationSteps > 0)
                    aetherStarvationSteps = Math.Max(0, aetherStarvationSteps - 2);
                if (aetherStarvationSteps == 0)
                    aetherWitherDamageAccum = 0f;
                return false;
            }

            aetherStarvationSteps = Math.Min(100000, aetherStarvationSteps + 1);
            if (aetherStarvationSteps < StarvationGraceFluidSteps)
                return false;

            int maxHp = ResolveSafeMaxHitPoints();
            if (HitPoints <= 0)
                HitPoints = maxHp;

            float severity = Mathf.Clamp01((HaltAetherDensityThreshold - postDrainLocalDensity) / Mathf.Max(0.01f, HaltAetherDensityThreshold));
            float dmgThisStep = maxHp * BaseWitherDamagePerStepFraction * Mathf.Lerp(0.55f, 1.45f, severity);
            aetherWitherDamageAccum += dmgThisStep;

            if (aetherWitherDamageAccum < 1.0f)
                return false;

            int wholeDmg = Mathf.FloorToInt(aetherWitherDamageAccum);
            aetherWitherDamageAccum -= wholeDmg;

            if (HitPoints > wholeDmg)
            {
                HitPoints -= wholeDmg;
                return false;
            }

            HitPoints = 0;
            if (Spawned && Map?.spawnedThings != null && Map?.thingGrid != null && (def == null || def.destroyable))
            {
                Kill(null, null);
            }
            else if (!Spawned && !Destroyed && def != null && def.destroyable)
            {
                Destroy(DestroyMode.Vanish);
            }
            return true;
        }

        public static float EvaluateAetherGrowthMultiplier(float localDensity)
        {
            if (localDensity < HaltAetherDensityThreshold)
                return 0f;
            if (localDensity < FullGrowthAetherDensityThreshold)
            {
                float t = (localDensity - HaltAetherDensityThreshold) / (FullGrowthAetherDensityThreshold - HaltAetherDensityThreshold);
                return Mathf.Lerp(0.12f, 1.00f, Mathf.Clamp01(t));
            }
            float bonusT = Mathf.Clamp01((localDensity - FullGrowthAetherDensityThreshold) / (PeakLeylineDensityThreshold - FullGrowthAetherDensityThreshold));
            return Mathf.Lerp(1.00f, 1.15f, bonusT);
        }

        public static int CountTreesOnMap(Map map, IntVec3? excludeCell = null, Pawn excludeSower = null, bool includeActiveSowJobs = false)
        {
            if (map?.listerThings == null) return 0;
            ThingDef treeDef = DefDatabase<ThingDef>.GetNamedSilentFail(TreeDefName);
            if (treeDef == null) return 0;

            int count = 0;
            List<Thing> existing = map.listerThings.ThingsOfDef(treeDef);
            if (existing != null)
            {
                for (int i = 0; i < existing.Count; i++)
                {
                    Thing t = existing[i];
                    if (t == null || t.Destroyed || !t.Spawned) continue;
                    if (excludeCell.HasValue && t.Position == excludeCell.Value) continue;
                    count++;
                }
            }

            if (includeActiveSowJobs && map.mapPawns?.FreeColonistsSpawned != null)
            {
                var colonists = map.mapPawns.FreeColonistsSpawned;
                var seenTargetCells = new HashSet<IntVec3>();
                for (int i = 0; i < colonists.Count; i++)
                {
                    Pawn p = colonists[i];
                    if (p == null || p == excludeSower) continue;
                    Job curJob = p.CurJob;
                    if (curJob == null || curJob.def != JobDefOf.Sow || curJob.plantDefToSow != treeDef) continue;
                    IntVec3 cell = curJob.targetA.Cell;
                    if (!cell.IsValid || (excludeCell.HasValue && cell == excludeCell.Value)) continue;
                    // Avoid double-counting if a seedling Thing is already spawned on that cell
                    bool alreadySpawned = false;
                    if (existing != null)
                    {
                        for (int j = 0; j < existing.Count; j++)
                        {
                            if (existing[j] != null && existing[j].Spawned && !existing[j].Destroyed && existing[j].Position == cell)
                            {
                                alreadySpawned = true;
                                break;
                            }
                        }
                    }
                    if (!alreadySpawned && seenTargetCells.Add(cell))
                        count++;
                }
            }

            return count;
        }

        public bool IsWithinNonAetherTreeCap(out int rankOneBased, out int totalTrees)
        {
            rankOneBased = 1;
            totalTrees = 1;
            if (!Spawned || Map?.listerThings == null || def == null)
                return true;

            List<Thing> list = Map.listerThings.ThingsOfDef(def);
            if (list == null || list.Count == 0)
                return true;

            int liveCount = 0;
            int strictlyEarlier = 0;
            for (int i = 0; i < list.Count; i++)
            {
                Thing t = list[i];
                if (t == null || t.Destroyed || !t.Spawned) continue;
                liveCount++;
                if (t != this)
                {
                    if (t.thingIDNumber < thingIDNumber
                        || (t.thingIDNumber == thingIDNumber && (t.Position.z < Position.z || (t.Position.z == Position.z && t.Position.x < Position.x))))
                    {
                        strictlyEarlier++;
                    }
                }
            }
            totalTrees = Math.Max(1, liveCount);
            rankOneBased = strictlyEarlier + 1;
            return rankOneBased <= MaxTreesWithoutAether;
        }

        public float EvaluateEffectiveGrowthMultiplier()
        {
            if (!Spawned || Map == null)
                return 1f;

            if (!AetherFlowToggleUtility.IsEnabled)
            {
                return IsWithinNonAetherTreeCap(out _, out _) ? 1f : 0f;
            }

            float density = SampleCurrentLocalAetherDensity();
            return EvaluateAetherGrowthMultiplier(density);
        }

        public float SampleCurrentLocalAetherDensity()
        {
            if (!Spawned || Map == null)
                return lastSampledAetherDensity >= 0f ? lastSampledAetherDensity : 1f;

            MapComponent_AetherFlow comp = MapComponent_AetherFlow.For(Map);
            ViscousAetherSolver solver = comp?.Solver;
            if (solver == null || !solver.InBounds(Position.x, Position.z))
                return lastSampledAetherDensity >= 0f ? lastSampledAetherDensity : 1f;

            float d = SampleRootCanopyDensity(solver, Position);
            lastSampledAetherDensity = d;
            return d;
        }

        public void RecordFluidStepSample(float postDrainLocalDensity, float drainScale, int groveCount)
        {
            lastSampledAetherDensity = postDrainLocalDensity;
            lastGroveDrainScale = drainScale;
            lastGroveTreeCount = groveCount;
        }

        internal static float SampleRootCanopyDensity(ViscousAetherSolver solver, IntVec3 center)
        {
            if (solver == null || !solver.InBounds(center.x, center.z))
                return 1f;

            float weightedSum = 0f;
            float weightTotal = 0f;
            for (int dz = -2; dz <= 2; dz++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    int distSq = dx * dx + dz * dz;
                    if (distSq > 5) continue; // radius ~2.24 (13-cell root canopy)
                    int cx = center.x + dx;
                    int cz = center.z + dz;
                    if (!solver.InBounds(cx, cz)) continue;
                    int idx = solver.CellToIndex(cx, cz);
                    if (distSq > 0 && solver.Permeability[idx] <= 0.05f) continue;

                    float w = distSq == 0 ? 2.0f : (distSq == 1 ? 1.0f : 0.6f);
                    weightedSum += solver.ReadDensity[idx] * w;
                    weightTotal += w;
                }
            }
            return weightTotal > 0.001f ? (weightedSum / weightTotal) : solver.ReadDensity[solver.CellToIndex(center.x, center.z)];
        }

        public override void TickLong()
        {
            try
            {
                insideNaturalTickLong = true;
                base.TickLong();
            }
            finally
            {
                insideNaturalTickLong = false;
            }
        }

        public override Graphic Graphic
        {
            get
            {
                if (LifeStage == PlantLifeStage.Sowing)
                    return base.Graphic;

                if (LeaflessNow)
                    return base.Graphic;

                if (Growth < 0.28f)
                {
                    if (sproutGraphic != null && sproutGraphic != BaseContent.BadGraphic)
                        return sproutGraphic;
                    return base.Graphic;
                }

                if (Growth < 0.55f)
                {
                    if (bushGraphic != null && bushGraphic != BaseContent.BadGraphic)
                        return bushGraphic;
                    return base.Graphic;
                }

                // 0.55..0.85 uses immatureGraphicPath; >= 0.85 uses Mature A/B via base.Graphic
                if (Growth < 0.85f && def?.plant?.immatureGraphic != null)
                    return def.plant.immatureGraphic;

                return def?.graphic ?? base.Graphic;
            }
        }

        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString() ?? string.Empty;
            if (!Spawned || Map == null)
                return baseStr;

            string extra;
            if (!AetherFlowToggleUtility.IsEnabled)
            {
                bool active = IsWithinNonAetherTreeCap(out _, out int totalTrees);
                int activeShown = Math.Min(totalTrees, MaxTreesWithoutAether);
                if (active)
                {
                    extra = AtlasLocalization.SafeCanTranslate("TM_TreeOfKnowledge_InspectCapActive")
                        ? "TM_TreeOfKnowledge_InspectCapActive".Translate(activeShown, MaxTreesWithoutAether).Resolve()
                        : $"Grove limit: {activeShown}/{MaxTreesWithoutAether} active Trees of Knowledge";
                }
                else
                {
                    extra = AtlasLocalization.SafeCanTranslate("TM_TreeOfKnowledge_InspectCapPaused")
                        ? "TM_TreeOfKnowledge_InspectCapPaused".Translate(MaxTreesWithoutAether, totalTrees).Resolve()
                        : $"Growth halted: limit of {MaxTreesWithoutAether} Trees of Knowledge reached ({totalTrees} on map)";
                }
            }
            else
            {
                float density = SampleCurrentLocalAetherDensity();
                int totalTrees = Math.Max(1, CountTreesOnMap(Map));
                float scale = ComputeGroveDrainScale(totalTrees);
                float mult = EvaluateAetherGrowthMultiplier(density);
                int densityPct = Mathf.RoundToInt(density * 100f);
                int speedPct = Mathf.RoundToInt(mult * 100f);

                if (mult <= 0.001f)
                {
                    extra = AtlasLocalization.SafeCanTranslate("TM_TreeOfKnowledge_InspectAetherHalted")
                        ? "TM_TreeOfKnowledge_InspectAetherHalted".Translate(densityPct, totalTrees, scale.ToString("0.00")).Resolve()
                        : $"Aether starved ({densityPct}% < 25%): withering without mana (no wood yield) · Grove drain ×{scale:0.00} ({totalTrees} trees)";
                }
                else if (mult < 0.995f)
                {
                    extra = AtlasLocalization.SafeCanTranslate("TM_TreeOfKnowledge_InspectAetherSlowed")
                        ? "TM_TreeOfKnowledge_InspectAetherSlowed".Translate(densityPct, speedPct, totalTrees, scale.ToString("0.00")).Resolve()
                        : $"Low Aether ({densityPct}%): growth speed {speedPct}% · Grove drain ×{scale:0.00} ({totalTrees} trees)";
                }
                else
                {
                    extra = AtlasLocalization.SafeCanTranslate("TM_TreeOfKnowledge_InspectAetherHealthy")
                        ? "TM_TreeOfKnowledge_InspectAetherHealthy".Translate(densityPct, speedPct, totalTrees, scale.ToString("0.00")).Resolve()
                        : $"Aether nourishment ({densityPct}%): growth speed {speedPct}% · Grove drain ×{scale:0.00} ({totalTrees} trees)";
                }
            }

            if (string.IsNullOrEmpty(extra))
                return baseStr;
            return string.IsNullOrEmpty(baseStr) ? extra : (baseStr + "\n" + extra);
        }
    }

    public static class TreeOfKnowledgeEcology
    {
        private static readonly IntVec3[] RootOffsets = BuildRootOffsets();
        private static ThingDef cachedTreeDef;

        private static ThingDef ResolveTreeDefFast()
        {
            if (cachedTreeDef != null && cachedTreeDef.defName == Plant_TreeOfKnowledge.TreeDefName
                && DefDatabase<ThingDef>.GetNamedSilentFail(Plant_TreeOfKnowledge.TreeDefName) == cachedTreeDef)
            {
                return cachedTreeDef;
            }
            cachedTreeDef = DefDatabase<ThingDef>.GetNamedSilentFail(Plant_TreeOfKnowledge.TreeDefName);
            return cachedTreeDef;
        }

        private static IntVec3[] BuildRootOffsets()
        {
            var list = new List<IntVec3>(13);
            for (int dz = -2; dz <= 2; dz++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    if (dx * dx + dz * dz <= 5)
                        list.Add(new IntVec3(dx, 0, dz));
                }
            }
            list.Sort((a, b) => (a.x * a.x + a.z * a.z).CompareTo(b.x * b.x + b.z * b.z));
            return list.ToArray();
        }

        public static void TickFluidStep(MapComponent_AetherFlow comp, Map map, ViscousAetherSolver solver)
        {
            if (comp == null || map?.listerThings == null || solver == null || !AetherFlowToggleUtility.IsEnabled)
                return;

            if (cachedTreeDef == null || cachedTreeDef.defName != Plant_TreeOfKnowledge.TreeDefName)
                cachedTreeDef = DefDatabase<ThingDef>.GetNamedSilentFail(Plant_TreeOfKnowledge.TreeDefName);
            ThingDef treeDef = cachedTreeDef;
            if (treeDef == null) return;

            List<Thing> raw = map.listerThings.ThingsOfDef(treeDef);
            if (raw == null || raw.Count == 0)
            {
                // Headless tests may swap synthetic ThingDef instances between cases; verify only when cached list is empty
                ThingDef currentDef = DefDatabase<ThingDef>.GetNamedSilentFail(Plant_TreeOfKnowledge.TreeDefName);
                if (currentDef != null && currentDef != treeDef)
                {
                    cachedTreeDef = currentDef;
                    raw = map.listerThings.ThingsOfDef(currentDef);
                }
                if (raw == null || raw.Count == 0)
                    return;
            }

            int liveCount = 0;
            for (int i = 0; i < raw.Count; i++)
            {
                if (raw[i] is Plant_TreeOfKnowledge pt && pt.Spawned && !pt.Destroyed)
                    liveCount++;
            }
            if (liveCount == 0) return;

            float drainScale = Plant_TreeOfKnowledge.ComputeGroveDrainScale(liveCount);
            float treeDrainSetting = ModOptions.Settings.Instance != null
                ? ModOptions.Settings.ClampTreeOfKnowledgeAetherDrainMultiplier(ModOptions.Settings.Instance.treeOfKnowledgeAetherDrainMultiplier)
                : 1.0f;

            // Snapshot or iterate backward because starved trees can wither and die (Kill/Destroy) during the step
            for (int i = raw.Count - 1; i >= 0; i--)
            {
                if (!(raw[i] is Plant_TreeOfKnowledge tree) || !tree.Spawned || tree.Destroyed)
                    continue;
                IntVec3 pos = tree.Position;
                if (!solver.InBounds(pos.x, pos.z)) continue;

                float stageFactor = tree.Growth >= 0.999f
                    ? Plant_TreeOfKnowledge.MatureMaintenanceDrainFactor
                    : (tree.LifeStage == PlantLifeStage.Sowing ? 0.55f : 1.0f);
                float totalRequested = Plant_TreeOfKnowledge.BaseGrowingDrainPerStep * stageFactor * drainScale * treeDrainSetting;

                SiphonRootCanopy(solver, pos, totalRequested, minFloorDensity: 0.03f);
                float postDensity = Plant_TreeOfKnowledge.SampleRootCanopyDensity(solver, pos);
                tree.RecordFluidStepSample(postDensity, drainScale, liveCount);
                tree.ApplyAetherStarvationStep(postDensity);
            }
        }

        public static float SiphonRootCanopy(ViscousAetherSolver solver, IntVec3 center, float requestedTotal, float minFloorDensity = 0.03f)
        {
            if (solver == null || requestedTotal <= 1e-6f || !solver.InBounds(center.x, center.z))
                return 0f;

            int openCells = 0;
            for (int i = 0; i < RootOffsets.Length; i++)
            {
                IntVec3 c = center + RootOffsets[i];
                if (!solver.InBounds(c.x, c.z)) continue;
                int idx = solver.CellToIndex(c.x, c.z);
                if (i == 0 || solver.Permeability[idx] > 0.05f)
                    openCells++;
            }
            if (openCells == 0) return 0f;

            float drawn = 0f;
            float share = requestedTotal / openCells;
            for (int i = 0; i < RootOffsets.Length; i++)
            {
                IntVec3 c = center + RootOffsets[i];
                if (!solver.InBounds(c.x, c.z)) continue;
                int idx = solver.CellToIndex(c.x, c.z);
                if (i > 0 && solver.Permeability[idx] <= 0.05f) continue;

                float avail = Mathf.Max(0f, solver.ReadDensity[idx] - minFloorDensity);
                if (avail > 1e-6f)
                    drawn += solver.ConsumeDensityImmediate(idx, Mathf.Min(share, avail));
            }

            float rem = requestedTotal - drawn;
            if (rem > 1e-5f)
            {
                for (int i = 0; i < RootOffsets.Length && rem > 1e-5f; i++)
                {
                    IntVec3 c = center + RootOffsets[i];
                    if (!solver.InBounds(c.x, c.z)) continue;
                    int idx = solver.CellToIndex(c.x, c.z);
                    if (i > 0 && solver.Permeability[idx] <= 0.05f) continue;

                    float avail = Mathf.Max(0f, solver.ReadDensity[idx] - minFloorDensity);
                    if (avail <= 1e-6f) continue;
                    float extra = solver.ConsumeDensityImmediate(idx, Mathf.Min(rem, avail));
                    drawn += extra;
                    rem -= extra;
                }
            }

            return drawn;
        }
    }

    public static class TreeOfKnowledgePatches
    {
        public static bool GrowerSow_JobOnCell_Prefix(Pawn pawn, IntVec3 c, ref Job __result)
        {
            if (AetherFlowToggleUtility.IsEnabled || pawn?.Map == null)
                return true;

            ThingDef wantedDef = WorkGiver_Grower.CalculateWantedPlantDef(c, pawn.Map);
            if (wantedDef?.defName != Plant_TreeOfKnowledge.TreeDefName)
                return true;

            int activeAndQueued = Plant_TreeOfKnowledge.CountTreesOnMap(
                pawn.Map,
                excludeCell: c,
                excludeSower: pawn,
                includeActiveSowJobs: true);

            if (activeAndQueued >= Plant_TreeOfKnowledge.MaxTreesWithoutAether)
            {
                string reason = AtlasLocalization.SafeCanTranslate("TM_TreeOfKnowledge_MaxCapReached")
                    ? "TM_TreeOfKnowledge_MaxCapReached".Translate(Plant_TreeOfKnowledge.MaxTreesWithoutAether).Resolve()
                    : $"limit of {Plant_TreeOfKnowledge.MaxTreesWithoutAether} Trees of Knowledge per map reached";
                JobFailReason.Is(reason);
                __result = null;
                return false;
            }
            return true;
        }

        public static void PlantGrowthSetter_Prefix(Plant __instance, ref float value)
        {
            if (!(__instance is Plant_TreeOfKnowledge tree))
                return;
            if (tree.IsInsideNaturalTickLong || !tree.Spawned || Scribe.mode != LoadSaveMode.Inactive || DebugSettings.godMode)
                return;

            float cur = tree.Growth;
            if (value <= cur + 0.0001f)
                return;

            float mult = Mathf.Min(1f, tree.EvaluateEffectiveGrowthMultiplier());
            if (mult < 0.999f)
            {
                value = cur + (value - cur) * Mathf.Max(0f, mult);
            }
        }
    }
}
