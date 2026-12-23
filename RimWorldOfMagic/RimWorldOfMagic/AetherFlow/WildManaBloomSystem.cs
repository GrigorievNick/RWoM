using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.AetherFlow
{
    public enum WildBloomActivityMode : byte
    {
        Dormant = 0,
        Growing = 1,
        DissolvingUnpleasantCrust = 2,
        DissolvingAnimaCrust = 3,
        DissolvingWildCore = 4
    }

    /// <summary>
    /// 1x1 Natural Wild Mana Crystal Flower / Geode Bloom (TM_WildManaBloom).
    /// - Nucleates and grows on any open standable surface when ambient Aether > 200% (2.00f),
    ///   acting as a massive local mana accumulator (up to 300 Aether units) with wide spacing so maps are never spammed.
    /// - Absorbs ambient cell impurities (Void, Necrotic, Anima) into its outer crystal petal crust while condensing
    ///   excess mana into an inner Wild Aether heart.
    /// - When local ambient Aether drops below 50% (0.50f), sublimates ("grows backward") to stabilize the field:
    ///   strictly releasing unpleasant outer crusts (Void / Necrotic) FIRST, then Anima crust, and its Wild Aether core LAST.
    /// - Can be harvested by hand (Deconstruct / Harvest gizmo) with ~45% energy loss into condensed
    ///   Wild/Impurity Mana Crystals while venting uncondensed energy back into surrounding air.
    /// </summary>
    public class Building_WildManaBloom : Building
    {
        public const string DefName = "TM_WildManaBloom";

        public const float MaxStoredAether = 300.0f;
        public const float GrowthThresholdDensity = 2.00f;
        public const float GrowthSiphonFloorDensity = 1.96f;
        public const float DissolveThresholdDensity = 0.50f;
        public const float DissolveTargetCeilingDensity = 0.54f;

        public const float MaxAbsorbPerStep = 2.60f;
        public const float MaxDissolvePerStep = 1.90f;
        public const float InitialSeedUnits = 4.0f;

        public const float HarvestRecoveryEfficiency = 0.55f;
        public const float ShatterRecoveryEfficiency = 0.20f;
        public const float CondensedUnitsPerCrystal = 24.75f; // 45 u stored (Stage 2 / 15%) * 0.55 = 1 crystal; 300 u (Stage 5) -> 6 crystals

        private float storedWildCore;
        private float storedNecroticCrust;
        private float storedVoidCrust;
        private float storedAnimaCrust;
        private WildBloomActivityMode activityMode = WildBloomActivityMode.Dormant;

        private int lastVisualStage = -1;
        private string lastVisualCrust = null;
        private Graphic cachedStageGraphic;
        private bool harvestHandled;

        public float StoredWildCore => storedWildCore;
        public float StoredNecroticCrust => storedNecroticCrust;
        public float StoredVoidCrust => storedVoidCrust;
        public float StoredAnimaCrust => storedAnimaCrust;
        public float StoredUnpleasantCrust => storedVoidCrust + storedNecroticCrust;
        public float StoredOuterCrustTotal => storedVoidCrust + storedNecroticCrust + storedAnimaCrust;
        public float TotalStoredAether => storedWildCore + storedNecroticCrust + storedVoidCrust + storedAnimaCrust;
        public float RemainingCapacity => Mathf.Max(0f, MaxStoredAether - TotalStoredAether);
        public float FillPercent => Mathf.Clamp01(TotalStoredAether / MaxStoredAether);
        public WildBloomActivityMode ActivityMode => activityMode;

        public int GrowthStage
        {
            get
            {
                float pct = FillPercent;
                if (pct < 0.15f) return 1;
                if (pct < 0.40f) return 2;
                if (pct < 0.70f) return 3;
                if (pct < 0.95f) return 4;
                return 5;
            }
        }

        public string CrustVisualKey
        {
            get
            {
                float maxCrust = 0f;
                string best = "wild";
                if (storedVoidCrust > maxCrust) { maxCrust = storedVoidCrust; best = "void"; }
                if (storedNecroticCrust > maxCrust) { maxCrust = storedNecroticCrust; best = "necrotic"; }
                if (storedAnimaCrust > maxCrust) { maxCrust = storedAnimaCrust; best = "anima"; }

                float minThreshold = Mathf.Min(4.0f, Mathf.Max(0.40f, TotalStoredAether * 0.08f));
                return maxCrust >= minThreshold ? best : "wild";
            }
        }

        public string CurrentTexturePath
        {
            get
            {
                int st = GrowthStage;
                string crust = CrustVisualKey;
                return crust == "wild"
                    ? $"Buildings/AetherFlow/WildManaBloom/WildManaBloom_Stage{st}"
                    : $"Buildings/AetherFlow/WildManaBloom/WildManaBloom_Stage{st}_{crust}";
            }
        }

        public override Graphic Graphic
        {
            get
            {
                int st = GrowthStage;
                string crust = CrustVisualKey;
                if (cachedStageGraphic != null && st == lastVisualStage && crust == lastVisualCrust)
                    return cachedStageGraphic;

                lastVisualStage = st;
                lastVisualCrust = crust;

                if (UnityData.IsInMainThread)
                {
                    try
                    {
                        string path = CurrentTexturePath;
                        if (ContentFinder<Texture2D>.Get(path, reportFailure: false) != null)
                        {
                            Vector2 drawSz = def?.graphicData?.drawSize ?? Vector2.one;
                            cachedStageGraphic = GraphicDatabase.Get<Graphic_Single>(path, ShaderDatabase.Cutout, drawSz, Color.white);
                            return cachedStageGraphic;
                        }
                    }
                    catch
                    {
                        // Headless test fallback
                    }
                }
                return base.Graphic;
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref storedWildCore, "storedWildCore", InitialSeedUnits);
            Scribe_Values.Look(ref storedNecroticCrust, "storedNecroticCrust", 0f);
            Scribe_Values.Look(ref storedVoidCrust, "storedVoidCrust", 0f);
            Scribe_Values.Look(ref storedAnimaCrust, "storedAnimaCrust", 0f);
            Scribe_Values.Look(ref activityMode, "activityMode", WildBloomActivityMode.Dormant);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                SanitizeAmounts();
                lastVisualStage = -1;
                lastVisualCrust = null;
                cachedStageGraphic = null;
            }
        }

        private void SanitizeAmounts()
        {
            if (float.IsNaN(storedWildCore) || storedWildCore < 0f) storedWildCore = 0f;
            if (float.IsNaN(storedNecroticCrust) || storedNecroticCrust < 0f) storedNecroticCrust = 0f;
            if (float.IsNaN(storedVoidCrust) || storedVoidCrust < 0f) storedVoidCrust = 0f;
            if (float.IsNaN(storedAnimaCrust) || storedAnimaCrust < 0f) storedAnimaCrust = 0f;

            float total = TotalStoredAether;
            if (total > MaxStoredAether && total > 0.0001f)
            {
                float scale = MaxStoredAether / total;
                storedWildCore *= scale;
                storedNecroticCrust *= scale;
                storedVoidCrust *= scale;
                storedAnimaCrust *= scale;
            }
        }

        public void InitializeReserves(float wildCore, float necroticCrust = 0f, float voidCrust = 0f, float animaCrust = 0f)
        {
            storedWildCore = Mathf.Max(0f, wildCore);
            storedNecroticCrust = Mathf.Max(0f, necroticCrust);
            storedVoidCrust = Mathf.Max(0f, voidCrust);
            storedAnimaCrust = Mathf.Max(0f, animaCrust);
            SanitizeAmounts();
            RefreshVisualStageIfChanged();
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            if (!respawningAfterLoad && TotalStoredAether <= 0.001f)
                storedWildCore = InitialSeedUnits;
            WildManaBloomEcology.Register(map, this);
        }

        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            Map prevMap = Map;
            WildManaBloomEcology.Unregister(prevMap, this);
            base.DeSpawn(mode);
        }

        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            if (!harvestHandled && Spawned && Map != null && (mode == DestroyMode.Deconstruct || mode == DestroyMode.KillFinalize))
            {
                harvestHandled = true;
                ExecuteLossyHarvestOrShatter(Map, Position, carefulHarvest: mode == DestroyMode.Deconstruct);
            }
            base.Destroy(mode);
        }

        /// <summary>
        /// Performs lossy extraction of condensed Wild/Impurity Mana Crystals (never raw magicyte ore)
        /// and vents all unrecovered &amp; uncondensed energy/impurities back into surrounding air.
        /// Can also be invoked directly in headless tests.
        /// </summary>
        public List<(string defName, int count)> ExecuteLossyHarvestOrShatter(Map map, IntVec3 origin, bool carefulHarvest)
        {
            var drops = ComputeHarvestYieldAndRelease(carefulHarvest, out float ventDensity, out float ventVoid, out float ventNecro, out float ventAnima, out float ventWild);

            if (map != null)
            {
                // Record a post-harvest crystallization cooldown scar so vented uncondensed Aether
                // disperses into the atmosphere instead of immediately re-nucleating a new bloom on the same patch.
                WildManaBloomEcology.RecordHarvestCooldown(map, origin);

                var flow = map.GetComponent<MapComponent_AetherFlow>();
                var solver = flow?.Solver;
                if (solver != null)
                {
                    DistributeReleaseToNeighborhood(solver, origin, ventDensity, ventVoid, ventNecro, ventAnima, ventWild, ceilingDensity: ViscousAetherSolver.MaxDensity);
                }

                if (map.spawnedThings != null)
                {
                    for (int i = 0; i < drops.Count; i++)
                    {
                        ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail(drops[i].defName);
                        if (td == null || drops[i].count <= 0) continue;
                        int remaining = drops[i].count;
                        while (remaining > 0)
                        {
                            Thing item = ThingMaker.MakeThing(td);
                            int stack = Mathf.Min(remaining, Mathf.Max(1, td.stackLimit));
                            item.stackCount = stack;
                            remaining -= stack;
                            GenPlace.TryPlaceThing(item, origin, map, ThingPlaceMode.Near);
                        }
                    }

                    if (map.moteCounter != null)
                    {
                        FleckMaker.ThrowLightningGlow(origin.ToVector3Shifted(), map, carefulHarvest ? 1.2f : 2.1f);
                    }
                }
            }

            storedWildCore = 0f;
            storedNecroticCrust = 0f;
            storedVoidCrust = 0f;
            storedAnimaCrust = 0f;
            return drops;
        }

        public List<(string defName, int count)> ComputeHarvestYieldAndRelease(
            bool carefulHarvest,
            out float ventDensity,
            out float ventVoid,
            out float ventNecro,
            out float ventAnima,
            out float ventWild)
        {
            var yields = new List<(string defName, int count)>();
            float totalStored = TotalStoredAether;
            if (totalStored <= 0.0001f)
            {
                ventVoid = ventNecro = ventAnima = ventWild = ventDensity = 0f;
                return yields;
            }

            float eff = carefulHarvest ? HarvestRecoveryEfficiency : ShatterRecoveryEfficiency;
            float recVoid = storedVoidCrust * eff;
            float recNecro = storedNecroticCrust * eff;
            float recAnima = storedAnimaCrust * eff;
            float recWild = storedWildCore * eff;
            float recTotal = recVoid + recNecro + recAnima + recWild;

            int totalCrystals = Mathf.FloorToInt((recTotal + 0.001f) / CondensedUnitsPerCrystal);
            if (totalCrystals <= 0)
            {
                // Unripe sprout (< 45 u / Stage 1): 0 crystals formed, 100% of stored charge bursts back into surrounding air!
                ventVoid = storedVoidCrust;
                ventNecro = storedNecroticCrust;
                ventAnima = storedAnimaCrust;
                ventWild = storedWildCore;
                ventDensity = totalStored;
                return yields;
            }

            // Apportion whole Mana Crystals across (Void, Necrotic, Anima, Wild) using largest-remainder method
            // so mixed-crust Stage 2+ blooms reliably condense into their dominant Mana Crystal types (never RawMagicyte).
            Span<float> recs = stackalloc float[4] { recVoid, recNecro, recAnima, recWild };
            Span<int> counts = stackalloc int[4];
            Span<float> rems = stackalloc float[4];
            int assigned = 0;
            for (int i = 0; i < 4; i++)
            {
                int c = Mathf.FloorToInt(recs[i] / CondensedUnitsPerCrystal);
                counts[i] = c;
                rems[i] = recs[i] - c * CondensedUnitsPerCrystal;
                assigned += c;
            }

            while (assigned < totalCrystals)
            {
                int bestIdx = 3;
                float bestRem = -1f;
                for (int i = 0; i < 4; i++)
                {
                    if (rems[i] > bestRem)
                    {
                        bestRem = rems[i];
                        bestIdx = i;
                    }
                }
                counts[bestIdx]++;
                rems[bestIdx] = -1f;
                assigned++;
            }

            if (counts[0] > 0) yields.Add(("TM_ManaCrystal_Void", counts[0]));
            if (counts[1] > 0) yields.Add(("TM_ManaCrystal_Necrotic", counts[1]));
            if (counts[2] > 0) yields.Add(("TM_ManaCrystal_Anima", counts[2]));
            if (counts[3] > 0) yields.Add(("TM_ManaCrystal_Wild", counts[3]));

            float condensedMass = Mathf.Min(totalStored, totalCrystals * CondensedUnitsPerCrystal);
            float ventRatio = Mathf.Clamp01((totalStored - condensedMass) / totalStored);

            ventVoid = storedVoidCrust * ventRatio;
            ventNecro = storedNecroticCrust * ventRatio;
            ventAnima = storedAnimaCrust * ventRatio;
            ventWild = storedWildCore * ventRatio;
            ventDensity = ventVoid + ventNecro + ventAnima + ventWild;

            return yields;
        }

        public bool TickFluidStep(ViscousAetherSolver solver, IntVec3 pos)
        {
            if (solver == null || !solver.InBounds(pos.x, pos.z)) return false;

            int prevStage = GrowthStage;
            string prevCrust = CrustVisualKey;

            int centerIdx = solver.CellToIndex(pos.x, pos.z);
            float centerRho = solver.ReadDensity[centerIdx];

            if (centerRho > GrowthThresholdDensity && RemainingCapacity > 0.01f)
            {
                AbsorbExcessAetherAndImpurities(solver, pos, centerRho);
            }
            else if (centerRho < DissolveThresholdDensity)
            {
                bool depleted = DissolveLayeredBackToField(solver, pos);
                if (depleted)
                    return true; // Bloom fully sublimated
            }
            else
            {
                activityMode = WildBloomActivityMode.Dormant;
            }

            if (GrowthStage != prevStage || CrustVisualKey != prevCrust)
                RefreshVisualStageIfChanged();

            return false;
        }

        private void AbsorbExcessAetherAndImpurities(ViscousAetherSolver solver, IntVec3 pos, float centerRho)
        {
            float budget = Mathf.Min(MaxAbsorbPerStep, RemainingCapacity);
            if (budget <= 0.001f)
            {
                activityMode = WildBloomActivityMode.Dormant;
                return;
            }

            int radius = centerRho > 2.20f ? 2 : 1;
            float absorbedAny = 0f;

            for (int dz = -radius; dz <= radius && budget > 0.001f; dz++)
            {
                for (int dx = -radius; dx <= radius && budget > 0.001f; dx++)
                {
                    int cx = pos.x + dx;
                    int cz = pos.z + dz;
                    if (!solver.InBounds(cx, cz)) continue;
                    int idx = solver.CellToIndex(cx, cz);
                    if (solver.Permeability[idx] <= 0.12f && solver.DuctMask[idx] == 0) continue;

                    float rho = solver.ReadDensity[idx];
                    if (rho <= GrowthSiphonFloorDensity) continue;

                    float distWeight = (dx == 0 && dz == 0) ? 0.55f : 0.35f;
                    float want = Mathf.Min(budget, (rho - GrowthSiphonFloorDensity) * distWeight);
                    if (want <= 0.0005f) continue;

                    float drawn = solver.ConsumeDensityImmediate(idx, want);
                    if (drawn <= 0.0001f) continue;

                    AbsorbCellImpuritiesWithDrawnAether(solver, idx, drawn, Mathf.Max(0.1f, rho));
                    budget -= drawn;
                    absorbedAny += drawn;
                }
            }

            activityMode = absorbedAny > 0.0005f ? WildBloomActivityMode.Growing : WildBloomActivityMode.Dormant;
        }

        public void AbsorbCellImpuritiesWithDrawnAether(ViscousAetherSolver solver, int cellIdx, float drawnAether, float cellRhoBefore)
        {
            float impNecro = solver.ReadImpurity(TMAetherImpurityRegistry.SlotNecrotic)[cellIdx];
            float impWild = solver.ReadImpurity(TMAetherImpurityRegistry.SlotWildSurge)[cellIdx];
            float impAnima = solver.ReadImpurity(TMAetherImpurityRegistry.SlotAnimaGrace)[cellIdx];
            float impVoid = solver.ReadImpurity(TMAetherImpurityRegistry.SlotVoidHaze)[cellIdx];

            float nonWildSum = impVoid + impNecro + impAnima;
            float fracOfCell = Mathf.Clamp01(drawnAether / Mathf.Max(0.25f, cellRhoBefore));

            if (nonWildSum > 0.01f)
            {
                float crustShare = Mathf.Clamp(nonWildSum * 0.92f, 0.05f, 0.88f);
                float crustMass = drawnAether * crustShare;

                storedVoidCrust += crustMass * (impVoid / nonWildSum);
                storedNecroticCrust += crustMass * (impNecro / nonWildSum);
                storedAnimaCrust += crustMass * (impAnima / nonWildSum);
                storedWildCore += drawnAether - crustMass;

                // Physically scrub trapped impurities out of the cell into the solid crystal crust
                if (impVoid > 0.001f)
                    solver.ConsumeImpurityImmediate(cellIdx, TMAetherImpurityRegistry.SlotVoidHaze, impVoid * fracOfCell * 0.85f);
                if (impNecro > 0.001f)
                    solver.ConsumeImpurityImmediate(cellIdx, TMAetherImpurityRegistry.SlotNecrotic, impNecro * fracOfCell * 0.85f);
                if (impAnima > 0.001f)
                    solver.ConsumeImpurityImmediate(cellIdx, TMAetherImpurityRegistry.SlotAnimaGrace, impAnima * fracOfCell * 0.85f);
            }
            else
            {
                storedWildCore += drawnAether;
            }

            if (impWild > 0.001f)
                solver.ConsumeImpurityImmediate(cellIdx, TMAetherImpurityRegistry.SlotWildSurge, impWild * fracOfCell * 0.65f);

            SanitizeAmounts();
        }

        private bool DissolveLayeredBackToField(ViscousAetherSolver solver, IntVec3 pos)
        {
            if (TotalStoredAether <= 0.02f)
                return true;

            // Measure local deficit across 3x3 open cells below 54%
            float needed = 0f;
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int cx = pos.x + dx;
                    int cz = pos.z + dz;
                    if (!solver.InBounds(cx, cz)) continue;
                    int idx = solver.CellToIndex(cx, cz);
                    if (solver.Permeability[idx] <= 0.12f && solver.DuctMask[idx] == 0) continue;
                    float rho = solver.ReadDensity[idx];
                    if (rho < DissolveTargetCeilingDensity)
                        needed += (DissolveTargetCeilingDensity - rho) * ((dx == 0 && dz == 0) ? 0.85f : 0.40f);
                }
            }

            float budget = Mathf.Min(MaxDissolvePerStep, Mathf.Min(TotalStoredAether, Mathf.Max(0.08f, needed)));
            if (budget <= 0.0005f)
                return false;

            float relVoid = 0f;
            float relNecro = 0f;
            float relAnima = 0f;
            float relWild = 0f;

            // STRICT LAYERED ORDER:
            // 1. Unpleasant outer crusts (Void Haze & Necrotic Miasma) dissolve FIRST!
            float unpleasantAvail = storedVoidCrust + storedNecroticCrust;
            if (unpleasantAvail > 0.0005f)
            {
                float takeUnpleasant = Mathf.Min(budget, unpleasantAvail);
                relVoid = takeUnpleasant * (storedVoidCrust / unpleasantAvail);
                relNecro = takeUnpleasant - relVoid;
                storedVoidCrust = Mathf.Max(0f, storedVoidCrust - relVoid);
                storedNecroticCrust = Mathf.Max(0f, storedNecroticCrust - relNecro);
                if (storedVoidCrust < 0.0005f) storedVoidCrust = 0f;
                if (storedNecroticCrust < 0.0005f) storedNecroticCrust = 0f;
                activityMode = WildBloomActivityMode.DissolvingUnpleasantCrust;
            }
            // 2. Secondary Anima outer crust dissolves SECOND (only after unpleasant crusts are gone)
            else if (storedAnimaCrust > 0.0005f)
            {
                relAnima = Mathf.Min(budget, storedAnimaCrust);
                storedAnimaCrust = Mathf.Max(0f, storedAnimaCrust - relAnima);
                if (storedAnimaCrust < 0.0005f) storedAnimaCrust = 0f;
                activityMode = WildBloomActivityMode.DissolvingAnimaCrust;
            }
            // 3. Pure Wild Aether inner core dissolves LAST!
            else
            {
                relWild = Mathf.Min(budget, storedWildCore);
                storedWildCore = Mathf.Max(0f, storedWildCore - relWild);
                if (storedWildCore < 0.0005f) storedWildCore = 0f;
                activityMode = WildBloomActivityMode.DissolvingWildCore;
            }

            float totalReleased = relVoid + relNecro + relAnima + relWild;
            if (totalReleased > 0.0001f)
            {
                DistributeReleaseToNeighborhood(
                    solver,
                    pos,
                    totalReleased,
                    relVoid,
                    relNecro,
                    relAnima,
                    relWild,
                    ceilingDensity: 0.72f);
            }

            return TotalStoredAether <= 0.02f;
        }

        private static void DistributeReleaseToNeighborhood(
            ViscousAetherSolver solver,
            IntVec3 origin,
            float totalDensity,
            float voidUnits,
            float necroUnits,
            float animaUnits,
            float wildUnits,
            float ceilingDensity)
        {
            if (solver == null || totalDensity <= 0.0001f) return;

            Span<(int idx, float weight)> targets = stackalloc (int, float)[9];
            int count = 0;
            float weightSum = 0f;

            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int cx = origin.x + dx;
                    int cz = origin.z + dz;
                    if (!solver.InBounds(cx, cz)) continue;
                    int idx = solver.CellToIndex(cx, cz);
                    if (solver.Permeability[idx] <= 0.12f && solver.DuctMask[idx] == 0) continue;
                    float w = (dx == 0 && dz == 0) ? 2.4f : 1.0f;
                    targets[count++] = (idx, w);
                    weightSum += w;
                }
            }

            if (count == 0 || weightSum <= 0.0001f) return;

            for (int i = 0; i < count; i++)
            {
                int idx = targets[i].idx;
                float share = targets[i].weight / weightSum;
                float addRho = totalDensity * share;
                float curRho = solver.ReadDensity[idx];
                if (curRho < ceilingDensity)
                    solver.AddDensityImmediate(idx, Mathf.Min(addRho, ceilingDensity - curRho));

                // Scale impurity strength smoothly against local cell column
                float impScale = 0.85f;
                if (voidUnits > 0.0001f)
                    solver.AddImpurityImmediate(idx, TMAetherImpurityRegistry.SlotVoidHaze, voidUnits * share * impScale);
                if (necroUnits > 0.0001f)
                    solver.AddImpurityImmediate(idx, TMAetherImpurityRegistry.SlotNecrotic, necroUnits * share * impScale);
                if (animaUnits > 0.0001f)
                    solver.AddImpurityImmediate(idx, TMAetherImpurityRegistry.SlotAnimaGrace, animaUnits * share * impScale);
                if (wildUnits > 0.0001f)
                    solver.AddImpurityImmediate(idx, TMAetherImpurityRegistry.SlotWildSurge, wildUnits * share * impScale);
            }
        }

        private void RefreshVisualStageIfChanged()
        {
            cachedStageGraphic = null;
            if (Spawned && Map?.mapDrawer != null)
            {
                Map.mapDrawer.MapMeshDirty(Position, MapMeshFlagDefOf.Things | MapMeshFlagDefOf.Buildings);
            }
        }

        public bool IsDesignatedForHarvest
            => Spawned && Map?.designationManager?.DesignationOn(this, DesignationDefOf.Deconstruct) != null;

        public void SetDesignatedForHarvest(bool designate)
        {
            if (!Spawned || Map?.designationManager == null) return;
            Designation existing = Map.designationManager.DesignationOn(this, DesignationDefOf.Deconstruct);
            if (designate)
            {
                if (Faction != Faction.OfPlayer)
                    SetFactionDirect(Faction.OfPlayer);
                if (existing == null)
                    Map.designationManager.AddDesignation(new Designation(this, DesignationDefOf.Deconstruct));
            }
            else
            {
                if (existing != null)
                    Map.designationManager.RemoveDesignation(existing);
                if (Faction == Faction.OfPlayer)
                    SetFactionDirect(null);
            }
        }

        public int PreviewHarvestCrystalCount
            => Mathf.FloorToInt((TotalStoredAether * HarvestRecoveryEfficiency + 0.001f) / CondensedUnitsPerCrystal);

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos())
            {
                // Avoid duplicate vanilla Deconstruct button since we expose our clear Harvest toggle
                if (g is Designator_Deconstruct) continue;
                yield return g;
            }

            if (Spawned && Map != null)
            {
                yield return new Command_Toggle
                {
                    defaultLabel = $"{"TM_WildManaBloom_HarvestLabel".Translate()} [{PreviewHarvestCrystalCount}]",
                    defaultDesc = "TM_WildManaBloom_HarvestDesc".Translate(Mathf.RoundToInt((1f - HarvestRecoveryEfficiency) * 100f)),
                    icon = def?.uiIcon ?? BaseContent.BadTex,
                    isActive = () => IsDesignatedForHarvest,
                    toggleAction = () => SetDesignatedForHarvest(!IsDesignatedForHarvest)
                };
            }
        }

        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString();
            string capLine = "TM_WildManaBloom_InspectCharge".Translate(
                TotalStoredAether.ToString("F1"),
                MaxStoredAether.ToString("F0"),
                FillPercent.ToStringPercent(),
                GrowthStage);

            string layerLine;
            if (StoredOuterCrustTotal >= 0.5f)
            {
                var parts = new List<string>(3);
                if (storedVoidCrust >= 0.2f)
                    parts.Add("TM_WildManaBloom_CrustVoid".Translate(storedVoidCrust.ToString("F1")));
                if (storedNecroticCrust >= 0.2f)
                    parts.Add("TM_WildManaBloom_CrustNecrotic".Translate(storedNecroticCrust.ToString("F1")));
                if (storedAnimaCrust >= 0.2f)
                    parts.Add("TM_WildManaBloom_CrustAnima".Translate(storedAnimaCrust.ToString("F1")));
                layerLine = "TM_WildManaBloom_InspectLayered".Translate(string.Join(", ", parts), storedWildCore.ToString("F1"));
            }
            else
            {
                layerLine = "TM_WildManaBloom_InspectPureWild".Translate(storedWildCore.ToString("F1"));
            }

            string stateKey = activityMode switch
            {
                WildBloomActivityMode.Growing => "TM_WildManaBloom_StateGrowing",
                WildBloomActivityMode.DissolvingUnpleasantCrust => "TM_WildManaBloom_StateDissolvingCrust",
                WildBloomActivityMode.DissolvingAnimaCrust => "TM_WildManaBloom_StateDissolvingAnima",
                WildBloomActivityMode.DissolvingWildCore => "TM_WildManaBloom_StateDissolvingWild",
                _ => "TM_WildManaBloom_StateDormant"
            };
            string stateLine = stateKey.Translate();

            string combined = $"{capLine}\n{layerLine}\n{stateLine}";
            return string.IsNullOrEmpty(baseStr) ? combined : $"{baseStr}\n{combined}";
        }
    }

    /// <summary>
    /// Map-level registry and low-cost strided nucleation controller for TM_WildManaBloom.
    /// Ensures wide spacing (no map spam) and runs safely on the main thread inside PrepareMainThreadPreStep.
    /// </summary>
    public static class WildManaBloomEcology
    {
        public const float MinBloomSpacing = 14.0f;
        public const float MinFullBloomSpacing = 11.0f;
        public const int MaxBloomsPerMap = 8;

        public static int EffectiveMaxBloomsPerMap
        {
            get
            {
                var s = ModOptions.Settings.Instance;
                return s != null ? ModOptions.Settings.ClampWildManaBloomMaxPerMap(s.wildManaBloomMaxPerMap) : MaxBloomsPerMap;
            }
        }

        public static float EffectiveMinBloomSpacing
        {
            get
            {
                var s = ModOptions.Settings.Instance;
                return s != null ? ModOptions.Settings.ClampWildManaBloomMinSpacing(s.wildManaBloomMinSpacing) : MinBloomSpacing;
            }
        }

        public static float EffectiveMinFullBloomSpacing
        {
            get
            {
                var s = ModOptions.Settings.Instance;
                float growing = EffectiveMinBloomSpacing;
                float full = s != null ? ModOptions.Settings.ClampWildManaBloomMinFullSpacing(s.wildManaBloomMinFullSpacing) : MinFullBloomSpacing;
                return Mathf.Min(growing, full);
            }
        }
        public const float HarvestCooldownRadius = 9.0f;
        public const int HarvestCooldownTicks = 60000; // 1 full in-game day before harvested site can re-crystallize
        public const int AutoNucleationCadenceTicks = 2500; // at most 1 auto-nucleated bloom per ~1 in-game hour
        private const int ScanCellsPerFluidStep = 72;
        private const int PrimeStride = 997;

        private struct HarvestScar
        {
            public IntVec3 Cell;
            public int ExpireTick;
        }

        private sealed class MapBloomTracker
        {
            public readonly List<Building_WildManaBloom> Blooms = new List<Building_WildManaBloom>();
            public readonly List<HarvestScar> HarvestScars = new List<HarvestScar>();
            public int ScanCursor;
            public int LastAutoNucleateTick = -999999;
        }

        private static readonly ConditionalWeakTable<Map, MapBloomTracker> Trackers =
            new ConditionalWeakTable<Map, MapBloomTracker>();

        private static MapBloomTracker GetTracker(Map map)
            => Trackers.GetValue(map, _ => new MapBloomTracker());

        public static IReadOnlyList<Building_WildManaBloom> GetBlooms(Map map)
            => map == null ? Array.Empty<Building_WildManaBloom>() : GetTracker(map).Blooms;

        public static void Register(Map map, Building_WildManaBloom bloom)
        {
            if (map == null || bloom == null) return;
            var list = GetTracker(map).Blooms;
            if (!list.Contains(bloom))
                list.Add(bloom);
        }

        public static void Unregister(Map map, Building_WildManaBloom bloom)
        {
            if (map == null || bloom == null) return;
            if (Trackers.TryGetValue(map, out var tracker))
                tracker.Blooms.Remove(bloom);
        }

        public static void RecordHarvestCooldown(Map map, IntVec3 origin, int? durationTicksOverride = null)
        {
            if (map == null || !origin.IsValid) return;
            var tracker = GetTracker(map);
            int now = Current.Game?.tickManager?.TicksGame ?? 0;
            int dur = durationTicksOverride ?? HarvestCooldownTicks;
            tracker.HarvestScars.RemoveAll(s => s.ExpireTick <= now || s.Cell == origin);
            tracker.HarvestScars.Add(new HarvestScar
            {
                Cell = origin,
                ExpireTick = now + Math.Max(1, dur)
            });
        }

        public static void ClearHarvestCooldowns(Map map)
        {
            if (map == null) return;
            if (Trackers.TryGetValue(map, out var tracker))
            {
                tracker.HarvestScars.Clear();
                tracker.LastAutoNucleateTick = -999999;
            }
        }

        public static void TickFluidStep(MapComponent_AetherFlow comp, Map map, ViscousAetherSolver solver)
        {
            if (map == null || solver == null) return;
            var settings = ModOptions.Settings.Instance;
            if (settings != null && !settings.enableAetherFlow) return;

            var tracker = GetTracker(map);
            var blooms = tracker.Blooms;

            // 1. Step existing crystal flowers (forward growth > 200% or layered reverse dissolution < 50%)
            for (int i = blooms.Count - 1; i >= 0; i--)
            {
                Building_WildManaBloom b = blooms[i];
                if (b == null || b.Destroyed || !b.Spawned || b.Map != map)
                {
                    blooms.RemoveAt(i);
                    continue;
                }

                bool sublimated = b.TickFluidStep(solver, b.Position);
                if (sublimated && !b.Destroyed)
                {
                    if (map.moteCounter != null)
                        FleckMaker.ThrowDustPuffThick(b.Position.ToVector3Shifted(), map, 1.1f, new Color(0.78f, 0.38f, 1.0f));
                    b.Destroy(DestroyMode.Vanish);
                }
            }

            // 2. Strided low-cost scan for new > 200% crystal flower nucleation (live spawned maps only)
            int nowTick = Current.Game?.tickManager?.TicksGame ?? 0;
            if (tracker.HarvestScars.Count > 0)
                tracker.HarvestScars.RemoveAll(s => s.ExpireTick <= nowTick);

            int maxBlooms = EffectiveMaxBloomsPerMap;
            if (blooms.Count >= maxBlooms || !CanAutoSpawnInMap(map))
                return;
            if (nowTick - tracker.LastAutoNucleateTick < AutoNucleationCadenceTicks && nowTick >= tracker.LastAutoNucleateTick)
                return;

            int cellCount = solver.CellCount;
            if (cellCount <= 0) return;
            int checks = Mathf.Min(ScanCellsPerFluidStep, cellCount);
            int cursor = tracker.ScanCursor % cellCount;

            for (int s = 0; s < checks && blooms.Count < maxBlooms; s++)
            {
                cursor = (cursor + PrimeStride) % cellCount;
                float rho = solver.ReadDensity[cursor];
                if (rho <= Building_WildManaBloom.GrowthThresholdDensity + 0.04f)
                    continue;
                if (solver.Permeability[cursor] <= 0.25f)
                    continue;

                IntVec3 cell = new IntVec3(cursor % solver.Width, 0, cursor / solver.Width);
                if (TryNucleateAt(map, solver, cell) != null)
                {
                    tracker.LastAutoNucleateTick = nowTick;
                    break;
                }
            }

            tracker.ScanCursor = cursor;
        }

        private static bool CanAutoSpawnInMap(Map map)
            => map?.spawnedThings != null && DefDatabase<ThingDef>.GetNamedSilentFail(Building_WildManaBloom.DefName) != null;

        public static bool CanNucleateOnCell(Map map, ViscousAetherSolver solver, IntVec3 cell)
        {
            if (map == null || solver == null || !cell.InBounds(map) || !solver.InBounds(cell.x, cell.z))
                return false;

            var tracker = GetTracker(map);
            if (tracker.Blooms.Count >= EffectiveMaxBloomsPerMap)
                return false;

            int idx = solver.CellToIndex(cell.x, cell.z);
            if (solver.Permeability[idx] <= 0.25f)
                return false;
            if (solver.ReadDensity[idx] <= Building_WildManaBloom.GrowthThresholdDensity)
                return false;

            // Enforce wide spacing so high-mana regions grow one massive crystal lotus instead of spamming tiles
            float growingSpacing = EffectiveMinBloomSpacing;
            float fullSpacing = EffectiveMinFullBloomSpacing;
            for (int i = 0; i < tracker.Blooms.Count; i++)
            {
                var other = tracker.Blooms[i];
                if (other == null || other.Destroyed || !other.Spawned) continue;
                float minSpacing = other.RemainingCapacity > 1.0f ? growingSpacing : fullSpacing;
                if (other.Position.InHorDistOf(cell, minSpacing))
                    return false;
            }

            // Enforce post-harvest site exhaustion cooldown so vented mana disperses rather than re-condensing immediately
            int nowTick = Current.Game?.tickManager?.TicksGame ?? 0;
            for (int i = 0; i < tracker.HarvestScars.Count; i++)
            {
                var scar = tracker.HarvestScars[i];
                if (scar.ExpireTick > nowTick && scar.Cell.InHorDistOf(cell, HarvestCooldownRadius))
                    return false;
            }

            if (map.edificeGrid != null && cell.GetEdifice(map) != null)
                return false;

            if (map.fogGrid != null && cell.Fogged(map))
                return false;

            if (map.pathing != null && !cell.Standable(map))
                return false;

            if (map.terrainGrid != null)
            {
                TerrainDef terr = map.terrainGrid.TerrainAt(cell);
                if (terr != null && (terr.IsWater || terr.passability == Traversability.Impassable))
                    return false;
            }

            if (map.thingGrid != null)
            {
                List<Thing> things = map.thingGrid.ThingsListAtFast(cell);
                for (int i = 0; i < things.Count; i++)
                {
                    Thing t = things[i];
                    if (t == null) continue;
                    if (t is Building || t is Frame || t is Blueprint || t.def?.category == ThingCategory.Plant && t.def.plant?.IsTree == true)
                        return false;
                }
            }

            return true;
        }

        public static Building_WildManaBloom TryNucleateAt(Map map, ViscousAetherSolver solver, IntVec3 cell)
        {
            if (!CanNucleateOnCell(map, solver, cell))
                return null;

            ThingDef bloomDef = DefDatabase<ThingDef>.GetNamedSilentFail(Building_WildManaBloom.DefName);
            if (bloomDef == null)
                return null;

            int idx = solver.CellToIndex(cell.x, cell.z);
            float rhoBefore = solver.ReadDensity[idx];
            float seedDraw = Mathf.Clamp(rhoBefore - Building_WildManaBloom.GrowthSiphonFloorDensity, 0.50f, Building_WildManaBloom.InitialSeedUnits);
            float drawn = solver.ConsumeDensityImmediate(idx, seedDraw);
            if (drawn <= 0.05f)
                return null;

            Building_WildManaBloom bloom;
            if (map.spawnedThings != null)
            {
                bloom = (Building_WildManaBloom)ThingMaker.MakeThing(bloomDef);
                bloom.InitializeReserves(0f);
                bloom.AbsorbCellImpuritiesWithDrawnAether(solver, idx, drawn, rhoBefore);
                GenSpawn.Spawn(bloom, cell, map, WipeMode.Vanish);
            }
            else
            {
                // Minimal headless sandbox fallback when map.spawnedThings is uninitialized
                bloom = new Building_WildManaBloom { def = bloomDef };
                bloom.InitializeReserves(0f);
                bloom.AbsorbCellImpuritiesWithDrawnAether(solver, idx, drawn, rhoBefore);
            }

            return bloom;
        }
    }

    /// <summary>
    /// Allows box-dragging RimWorld's standard Deconstruct tool across neutral Wild Mana Crystal Blooms
    /// without requiring a separate Claim step first.
    /// </summary>
    [HarmonyPatch(typeof(Designator_Deconstruct), nameof(Designator_Deconstruct.CanDesignateThing), new[] { typeof(Thing) })]
    public static class WildManaBloom_DeconstructCanDesignate_Patch
    {
        public static void Postfix(Thing t, ref AcceptanceReport __result)
        {
            if (__result.Accepted) return;
            if (t is Building_WildManaBloom bloom && bloom.Spawned && !bloom.IsDesignatedForHarvest)
            {
                __result = AcceptanceReport.WasAccepted;
            }
        }
    }

    [HarmonyPatch(typeof(Designator_Deconstruct), nameof(Designator_Deconstruct.DesignateThing), new[] { typeof(Thing) })]
    public static class WildManaBloom_DeconstructDesignate_Patch
    {
        public static bool Prefix(Thing t)
        {
            if (t is Building_WildManaBloom bloom && bloom.Spawned)
            {
                bloom.SetDesignatedForHarvest(true);
                return false;
            }
            return true;
        }
    }
}
