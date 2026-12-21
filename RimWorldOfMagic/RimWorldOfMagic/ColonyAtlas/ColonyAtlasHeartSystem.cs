using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using TorannMagic.AetherFlow;
using TorannMagic.Visuals;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace TorannMagic.ColonyAtlas
{
    public static class ColonyAtlasDefs
    {
        public const string ColonyHeartDefName = "TM_ColonyHeart";
        public const string ColonySubCoreDefName = "TM_ColonySubCore";
        public const string AetherCodexDefName = "TM_AetherCodex";
        public const string AxiomFragmentDefName = "TM_AtlasAxiomFragment";
        public const string KnowledgeSealDefName = "TM_AtlasKnowledgeSeal";
        public const string CoreShardDefName = "TM_AtlasCoreShard";

        public const string ColonyHeartResearchDefName = "TM_ColonyHeartResearch";
        public const string HeartStabilization1DefName = "TM_HeartStabilization_I";
        public const string HeartStabilization2DefName = "TM_HeartStabilization_II";
        public const string HeartStabilization3DefName = "TM_HeartStabilization_III";

        public const string CraftAetherCodexRecipeDefName = "TM_CraftAetherCodex";
        public const string AssembleKnowledgeSealRecipeDefName = "TM_AssembleKnowledgeSeal";
        public const string DecodeCoreShardJobDefName = "TM_DecodeAtlasCoreShard";

        public const int FragmentsPerKnowledgeSeal = 10;
        public const int MaxCoreShards = 3;
        public const float MaxSubCoreLinkDistance = 8.9f;
        public const float HeartAmbientSiphonRadius = 4.5f;

        // Measured crystal focal centroids on calibrated ColonyHeart.png (512x512) and AtlasSubCore.png (384x384)
        public static readonly Vector3 HeartCrystalWorldOffset = new Vector3(0f, 0f, 2.65f);
        public static readonly Vector3 SubCoreCrystalWorldOffset = new Vector3(-0.01f, 0f, 1.78f);

        public static int RequiredShardsForResearch(string researchDefName)
        {
            switch (researchDefName)
            {
                case HeartStabilization1DefName: return 1;
                case HeartStabilization2DefName: return 2;
                case HeartStabilization3DefName: return 3;
                default: return 0;
            }
        }
    }

    // ==================== 1. Heart of the Colony (TM_ColonyHeart) ====================

    public class CompProperties_ColonyHeart : CompProperties
    {
        public float maxPureBuffer = 150f;
        public float maxPipeAcceptPerStep = 3.2f;
        public float subCoreRadius = ColonyAtlasDefs.MaxSubCoreLinkDistance;

        public CompProperties_ColonyHeart()
        {
            compClass = typeof(CompColonyHeart);
        }
    }

    public sealed class CompColonyHeart : ThingComp
    {
        private static readonly IntVec3[] AmbientOffsets = BuildAmbientOffsets();

        private float internalPureBuffer;
        private float efficiency01 = 1f;
        private float lastStepRequired;
        private float lastStepSatisfied;
        private float standaloneMagicyteFuel; // Headless unit-test fallback when CompRefuelable is absent
        private int lastNotifiedPct = -1;

        public CompProperties_ColonyHeart Props => (CompProperties_ColonyHeart)props;
        public float InternalPureBuffer => internalPureBuffer;
        public float Efficiency01 => IsSwitchedOn ? Mathf.Clamp01(efficiency01) : 0f;
        public float LastStepRequired => lastStepRequired;
        public float LastStepSatisfied => lastStepSatisfied;

        private static IntVec3[] BuildAmbientOffsets()
        {
            var list = new List<IntVec3>(69);
            for (int dz = -5; dz <= 5; dz++)
            {
                for (int dx = -5; dx <= 5; dx++)
                {
                    if (dx * dx + dz * dz <= 20) // radius ~4.47
                        list.Add(new IntVec3(dx, 0, dz));
                }
            }
            list.Sort((a, b) => (a.x * a.x + a.z * a.z).CompareTo(b.x * b.x + b.z * b.z));
            return list.ToArray();
        }

        public bool IsSwitchedOn
        {
            get
            {
                if (parent == null || !parent.Spawned || parent.Destroyed || parent.IsBrokenDown())
                    return false;
                if (parent.Faction == null || !parent.Faction.IsPlayer)
                    return false;
                return FlickUtility.WantsToBeOn(parent);
            }
        }

        public bool CanAcceptPureManaFromPipe =>
            AetherFlowToggleUtility.IsEnabled
            && IsSwitchedOn
            && internalPureBuffer < (Props?.maxPureBuffer ?? 150f) - 0.01f;

        public static float ComputeRequiredAetherPerStep(int loadPoints, float drainFactor)
        {
            float baseStep = 0.012f + 0.0065f * Math.Max(0, loadPoints);
            return baseStep * Mathf.Clamp(drainFactor, 0.10f, 2.0f);
        }

        public static float ComputeRequiredMagicytePerDay(int loadPoints, float drainFactor)
        {
            float basePerDay = 2.0f + 0.35f * Math.Max(0, loadPoints);
            return basePerDay * Mathf.Clamp(drainFactor, 0.10f, 2.0f);
        }

        public float AcceptFluidFromPipe(int impuritySlot, float offeredPipeUnits)
        {
            if (impuritySlot >= 0 || !CanAcceptPureManaFromPipe || offeredPipeUnits <= 0.0001f)
                return 0f;

            float maxBuf = Props?.maxPureBuffer ?? 150f;
            float maxStep = Props?.maxPipeAcceptPerStep ?? 3.2f;
            float space = Mathf.Max(0f, maxBuf - internalPureBuffer);
            float take = Mathf.Min(offeredPipeUnits, Mathf.Min(maxStep, space));
            internalPureBuffer += take;
            return take;
        }

        public void SetStandaloneFuelForTesting(float magicyte, float initialEfficiency = 1f)
        {
            standaloneMagicyteFuel = Mathf.Max(0f, magicyte);
            efficiency01 = Mathf.Clamp01(initialEfficiency);
            NotifyAtlasIfEfficiencyShifted(force: true);
        }

        public void SetEfficiencyForTesting(float eff01)
        {
            efficiency01 = Mathf.Clamp01(eff01);
            NotifyAtlasIfEfficiencyShifted(force: true);
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            if (!respawningAfterLoad)
            {
                if (AetherFlowToggleUtility.IsEnabled)
                {
                    efficiency01 = 1f;
                }
                else
                {
                    var refuel = parent.GetComp<CompRefuelable>();
                    float fuel = refuel != null ? refuel.Fuel : standaloneMagicyteFuel;
                    efficiency01 = fuel > 0.01f ? 1f : 0f;
                }
            }
            if (parent?.Map != null)
            {
                MapComponent_AetherFlow.For(parent.Map)?.RegisterThing(parent);
            }
            GameComponent_ColonyAtlas.Current?.NotifyInfrastructureChanged();
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            if (map != null && parent != null)
            {
                MapComponent_AetherFlow.For(map)?.UnregisterThing(parent, parent.OccupiedRect());
            }
            base.PostDeSpawn(map, mode);
            GameComponent_ColonyAtlas.Current?.NotifyInfrastructureChanged();
        }

        public override void CompTick()
        {
            base.CompTick();
            if (AetherFlowToggleUtility.IsEnabled)
                return;

            // Non-Aether mode: consume RawMagicyte every 60 ticks proportional to active Atlas load
            if (parent == null || !parent.IsHashIntervalTick(60))
                return;

            StepNonAetherMagicyteTick(60);
        }

        public void StepNonAetherMagicyteTick(int elapsedTicks = 60)
        {
            if (!IsSwitchedOn)
            {
                efficiency01 = 0f;
                lastStepRequired = 0f;
                lastStepSatisfied = 0f;
                NotifyAtlasIfEfficiencyShifted();
                return;
            }

            var atlas = GameComponent_ColonyAtlas.Current;
            int loadPoints = atlas?.ComputeRequestedHeartLoadPoints() ?? 0;
            float drainFactor = atlas?.GetHeartDrainFactor() ?? 1f;
            float perDay = ComputeRequiredMagicytePerDay(loadPoints, drainFactor);
            float burn = perDay * (Mathf.Max(1, elapsedTicks) / 60000f);
            lastStepRequired = burn;

            var refuel = parent?.GetComp<CompRefuelable>();
            float avail = refuel != null ? refuel.Fuel : standaloneMagicyteFuel;
            float consumed = Mathf.Min(avail, burn);
            if (consumed > 0f)
            {
                if (refuel != null)
                    refuel.ConsumeFuel(consumed);
                else
                    standaloneMagicyteFuel = Mathf.Max(0f, standaloneMagicyteFuel - consumed);
            }
            lastStepSatisfied = consumed;

            float sat = burn > 1e-6f ? Mathf.Clamp01(consumed / burn) : 1f;
            efficiency01 = sat >= 0.99f
                ? Mathf.MoveTowards(efficiency01, 1f, 0.35f)
                : Mathf.MoveTowards(efficiency01, sat, 0.25f);
            NotifyAtlasIfEfficiencyShifted();
        }

        public void TickFluidStep(MapComponent_AetherFlow comp, ViscousAetherSolver solver)
        {
            if (!AetherFlowToggleUtility.IsEnabled || solver == null || parent == null)
                return;

            if (!IsSwitchedOn)
            {
                efficiency01 = Mathf.MoveTowards(efficiency01, 0f, 0.15f);
                lastStepRequired = 0f;
                lastStepSatisfied = 0f;
                NotifyAtlasIfEfficiencyShifted();
                return;
            }

            var atlas = GameComponent_ColonyAtlas.Current;
            int loadPoints = atlas?.ComputeRequestedHeartLoadPoints() ?? 0;
            float drainFactor = atlas?.GetHeartDrainFactor() ?? 1f;
            float required = ComputeRequiredAetherPerStep(loadPoints, drainFactor);
            lastStepRequired = required;

            // 1. Draw from pressurized Pure Mana pipe buffer first
            float fromPipe = Mathf.Min(internalPureBuffer, required);
            internalPureBuffer -= fromPipe;
            float rem = required - fromPipe;

            // 2. Draw remaining deficit from surrounding ambient air within 4.5 cells
            float fromAir = 0f;
            if (rem > 1e-6f)
            {
                fromAir = SiphonAmbientField(solver, parent.Position, rem, minFloorDensity: 0.04f);
            }

            float satisfied = fromPipe + fromAir;
            lastStepSatisfied = satisfied;

            float sat = required > 1e-6f ? Mathf.Clamp01(satisfied / required) : 1f;
            float rate = sat >= efficiency01 ? 0.24f : 0.15f;
            efficiency01 = Mathf.Lerp(efficiency01, sat, rate);
            if (efficiency01 > 0.992f && sat >= 0.995f) efficiency01 = 1f;
            if (efficiency01 < 0.008f && sat <= 0.01f) efficiency01 = 0f;

            NotifyAtlasIfEfficiencyShifted();
        }

        private static float SiphonAmbientField(ViscousAetherSolver solver, IntVec3 center, float requested, float minFloorDensity)
        {
            if (solver == null || requested <= 1e-6f || !solver.InBounds(center.x, center.z))
                return 0f;

            int openCells = 0;
            for (int i = 0; i < AmbientOffsets.Length; i++)
            {
                IntVec3 c = center + AmbientOffsets[i];
                if (!solver.InBounds(c.x, c.z)) continue;
                int idx = solver.CellToIndex(c.x, c.z);
                if (i == 0 || solver.Permeability[idx] > 0.05f)
                    openCells++;
            }
            if (openCells == 0) return 0f;

            float drawn = 0f;
            float share = requested / openCells;
            for (int i = 0; i < AmbientOffsets.Length; i++)
            {
                IntVec3 c = center + AmbientOffsets[i];
                if (!solver.InBounds(c.x, c.z)) continue;
                int idx = solver.CellToIndex(c.x, c.z);
                if (i > 0 && solver.Permeability[idx] <= 0.05f) continue;

                float avail = Mathf.Max(0f, solver.ReadDensity[idx] - minFloorDensity);
                if (avail > 1e-6f)
                    drawn += solver.ConsumeDensityImmediate(idx, Mathf.Min(share, avail));
            }

            float rem = requested - drawn;
            if (rem > 1e-5f)
            {
                for (int i = 0; i < AmbientOffsets.Length && rem > 1e-5f; i++)
                {
                    IntVec3 c = center + AmbientOffsets[i];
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

        private void NotifyAtlasIfEfficiencyShifted(bool force = false)
        {
            int pct = Mathf.RoundToInt(Efficiency01 * 100f);
            if (force || pct != lastNotifiedPct)
            {
                lastNotifiedPct = pct;
                GameComponent_ColonyAtlas.Current?.NotifyInfrastructureChanged();
            }
        }

        public int CountLinkedSubCoresOnMap()
        {
            if (parent?.Map?.listerThings == null) return 0;
            ThingDef subDef = DefDatabase<ThingDef>.GetNamedSilentFail(ColonyAtlasDefs.ColonySubCoreDefName);
            if (subDef == null) return 0;
            var list = parent.Map.listerThings.ThingsOfDef(subDef);
            if (list == null) return 0;

            int count = 0;
            for (int i = 0; i < list.Count; i++)
            {
                var sc = (list[i] as ThingWithComps)?.GetComp<CompColonySubCore>();
                if (sc != null && sc.IsOperationalSlot && sc.LinkedHeart == this)
                    count++;
            }
            return count;
        }

        public override void PostDrawExtraSelectionOverlays()
        {
            base.PostDrawExtraSelectionOverlays();
            if (parent == null || !parent.Spawned || parent.Map == null) return;

            GenDraw.DrawRadiusRing(parent.Position, Props?.subCoreRadius ?? ColonyAtlasDefs.MaxSubCoreLinkDistance, new Color(0.95f, 0.82f, 0.45f));
            if (AetherFlowToggleUtility.IsEnabled)
            {
                GenDraw.DrawRadiusRing(parent.Position, ColonyAtlasDefs.HeartAmbientSiphonRadius, new Color(0.36f, 0.86f, 1.0f));
                MapComponent_AetherFlow.For(parent.Map)?.DrawPipeConduitHighlights();
            }
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra())
                yield return g;

            if (parent?.Faction != null && parent.Faction.IsPlayer)
            {
                MainButtonDef tabDef = DefDatabase<MainButtonDef>.GetNamedSilentFail("TM_ColonyAtlasTab");
                if (tabDef != null)
                {
                    yield return new Command_Action
                    {
                        defaultLabel = AtlasLocalization.SafeCanTranslate("TM_ColonyHeart_OpenAtlasLabel")
                            ? "TM_ColonyHeart_OpenAtlasLabel".Translate().Resolve()
                            : "Open Colony Atlas",
                        defaultDesc = AtlasLocalization.SafeCanTranslate("TM_ColonyHeart_OpenAtlasDesc")
                            ? "TM_ColonyHeart_OpenAtlasDesc".Translate().Resolve()
                            : "Open the Colony Atlas constellation tied to this Heart of the Colony.",
                        icon = ContentFinder<Texture2D>.Get("Things/Item/ColonyAtlas/AetherCodex", false)
                            ?? ContentFinder<Texture2D>.Get("Things/Item/Resource/DevelopmentNotes", false),
                        action = () => Find.MainTabsRoot?.SetCurrentTab(tabDef)
                    };
                }
            }
        }

        public override string CompInspectStringExtra()
        {
            var atlas = GameComponent_ColonyAtlas.Current;
            int loadPts = atlas?.ComputeRequestedHeartLoadPoints() ?? 0;
            float drainFactor = atlas?.GetHeartDrainFactor() ?? 1f;
            int effPct = Mathf.RoundToInt(Efficiency01 * 100f);
            int redPct = Mathf.RoundToInt((1f - drainFactor) * 100f);
            int linkedSubCores = CountLinkedSubCoresOnMap();
            int boundSubBranches = atlas?.BoundSubBranchCount ?? 0;

            string line1 = AtlasLocalization.SafeCanTranslate("TM_ColonyHeart_InspectResonance")
                ? "TM_ColonyHeart_InspectResonance".Translate(effPct, loadPts, redPct).Resolve()
                : $"Atlas resonance: {effPct}% · Active load: {loadPts} pts · Drain reduction: -{redPct}%";

            string line2;
            if (AetherFlowToggleUtility.IsEnabled)
            {
                float perStep = ComputeRequiredAetherPerStep(loadPts, drainFactor);
                float perSec = perStep * (60f / MapComponent_AetherFlow.FluidStepIntervalTicks);
                float maxBuf = Props?.maxPureBuffer ?? 150f;
                line2 = AtlasLocalization.SafeCanTranslate("TM_ColonyHeart_InspectAetherDrain")
                    ? "TM_ColonyHeart_InspectAetherDrain".Translate(perSec.ToString("0.00"), internalPureBuffer.ToString("0.0"), maxBuf.ToString("0")).Resolve()
                    : $"Aether siphon: {perSec:0.00}/s · Pipe buffer: {internalPureBuffer:0.0}/{maxBuf:0}";
            }
            else
            {
                float perDay = ComputeRequiredMagicytePerDay(loadPts, drainFactor);
                line2 = AtlasLocalization.SafeCanTranslate("TM_ColonyHeart_InspectMagicyteDrain")
                    ? "TM_ColonyHeart_InspectMagicyteDrain".Translate(perDay.ToString("0.0")).Resolve()
                    : $"Magicyte upkeep: {perDay:0.0} / day";
            }

            string line3 = AtlasLocalization.SafeCanTranslate("TM_ColonyHeart_InspectSubCores")
                ? "TM_ColonyHeart_InspectSubCores".Translate(linkedSubCores, boundSubBranches).Resolve()
                : $"Linked Sub-Cores: {linkedSubCores} (bound Tier 3+ sub-branches: {boundSubBranches})";

            return $"{line1}\n{line2}\n{line3}";
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref internalPureBuffer, "TM_heartPureBuffer", 0f);
            Scribe_Values.Look(ref efficiency01, "TM_heartEfficiency01", 1f);
            Scribe_Values.Look(ref standaloneMagicyteFuel, "TM_heartStandaloneFuel", 0f);
        }
    }

    public class PlaceWorker_ColonyHeart : PlaceWorker
    {
        public override AcceptanceReport AllowsPlacing(BuildableDef checkingDef, IntVec3 loc, Rot4 rot, Map map, Thing thingToIgnore = null, Thing thing = null)
        {
            if (map?.listerThings == null)
                return true;

            var all = map.listerThings.AllThings;
            for (int i = 0; i < all.Count; i++)
            {
                Thing t = all[i];
                if (t == null || t == thingToIgnore || t == thing || t.Destroyed || !t.Spawned)
                    continue;
                if (t.def?.defName == ColonyAtlasDefs.ColonyHeartDefName
                    || t.def?.entityDefToBuild?.defName == ColonyAtlasDefs.ColonyHeartDefName)
                {
                    return AtlasLocalization.SafeCanTranslate("TM_ColonyHeart_OnlyOnePerMap")
                        ? "TM_ColonyHeart_OnlyOnePerMap".Translate().Resolve()
                        : "Only one Heart of the Colony can exist on a map.";
                }
            }
            return true;
        }

        public override void DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing thing = null)
        {
            Map map = Find.CurrentMap;
            if (map == null) return;
            GenDraw.DrawRadiusRing(center, ColonyAtlasDefs.MaxSubCoreLinkDistance, new Color(0.95f, 0.82f, 0.45f));
            if (AetherFlowToggleUtility.IsEnabled)
            {
                MapComponent_AetherFlow.For(map)?.RequestPlacementOverlayPreview();
                GenDraw.DrawRadiusRing(center, ColonyAtlasDefs.HeartAmbientSiphonRadius, new Color(0.36f, 0.86f, 1.0f));
                MapComponent_AetherFlow.For(map)?.DrawPipeConduitHighlights();
            }
        }
    }

    // ==================== 2. Atlas Sub-Core (TM_ColonySubCore) & 3-Tier Calm Link VFX ====================

    public class CompProperties_ColonySubCore : CompProperties
    {
        public float maxLinkDistance = ColonyAtlasDefs.MaxSubCoreLinkDistance;

        public CompProperties_ColonySubCore()
        {
            compClass = typeof(CompColonySubCore);
        }
    }

    public sealed class CompColonySubCore : ThingComp
    {
        public CompProperties_ColonySubCore Props => (CompProperties_ColonySubCore)props;

        public CompColonyHeart LinkedHeart
        {
            get
            {
                if (parent == null || !parent.Spawned || parent.Map?.listerThings == null)
                    return null;
                ThingDef heartDef = DefDatabase<ThingDef>.GetNamedSilentFail(ColonyAtlasDefs.ColonyHeartDefName);
                if (heartDef == null) return null;

                float maxDist = Props?.maxLinkDistance ?? ColonyAtlasDefs.MaxSubCoreLinkDistance;
                float maxDistSq = maxDist * maxDist;
                var list = parent.Map.listerThings.ThingsOfDef(heartDef);
                CompColonyHeart best = null;
                float bestDistSq = float.MaxValue;
                for (int i = 0; i < list.Count; i++)
                {
                    Thing t = list[i];
                    if (t == null || !t.Spawned || t.Destroyed || t.Faction != parent.Faction)
                        continue;
                    float dSq = parent.Position.DistanceToSquared(t.Position);
                    if (dSq <= maxDistSq && dSq < bestDistSq)
                    {
                        var comp = (t as ThingWithComps)?.GetComp<CompColonyHeart>();
                        if (comp != null)
                        {
                            best = comp;
                            bestDistSq = dSq;
                        }
                    }
                }
                return best;
            }
        }

        public bool IsOperationalSlot
        {
            get
            {
                if (parent == null || !parent.Spawned || parent.Destroyed || parent.IsBrokenDown())
                    return false;
                if (parent.Faction == null || !parent.Faction.IsPlayer || !FlickUtility.WantsToBeOn(parent))
                    return false;
                CompColonyHeart heart = LinkedHeart;
                return heart != null && heart.IsSwitchedOn;
            }
        }

        public bool IsActivelyPowered => IsOperationalSlot && (LinkedHeart?.Efficiency01 ?? 0f) > 0.05f;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            GameComponent_ColonyAtlas.Current?.NotifyInfrastructureChanged();
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            base.PostDeSpawn(map, mode);
            GameComponent_ColonyAtlas.Current?.NotifyInfrastructureChanged();
        }

        public override void PostDraw()
        {
            base.PostDraw();
            if (!UnityData.IsInMainThread || parent == null || !parent.Spawned)
                return;

            CompColonyHeart heart = LinkedHeart;
            if (heart == null || !IsOperationalSlot)
                return;

            float eff = heart.Efficiency01;
            if (eff <= 0.03f)
                return;

            Vector3 start = parent.DrawPos + ColonyAtlasDefs.SubCoreCrystalWorldOffset;
            Vector3 end = heart.parent.DrawPos + ColonyAtlasDefs.HeartCrystalWorldOffset;
            int seed = (parent.thingIDNumber * 31) ^ heart.parent.thingIDNumber;
            ColonyAtlasLinkBeamRenderer.DrawCalmSubCoreTether(start, end, eff, seed);
        }

        public override void PostDrawExtraSelectionOverlays()
        {
            base.PostDrawExtraSelectionOverlays();
            CompColonyHeart heart = LinkedHeart;
            if (heart?.parent != null && parent != null && parent.Spawned)
            {
                GenDraw.DrawLineBetween(parent.TrueCenter(), heart.parent.TrueCenter(), SimpleColor.Yellow);
            }
        }

        public override string CompInspectStringExtra()
        {
            CompColonyHeart heart = LinkedHeart;
            if (heart == null)
            {
                return AtlasLocalization.SafeCanTranslate("TM_ColonySubCore_NoHeart")
                    ? "TM_ColonySubCore_NoHeart".Translate(ColonyAtlasDefs.MaxSubCoreLinkDistance.ToString("0.#")).Resolve()
                    : $"Unlinked: requires Heart of the Colony within {ColonyAtlasDefs.MaxSubCoreLinkDistance:0.#} tiles";
            }

            var atlas = GameComponent_ColonyAtlas.Current;
            string boundName = atlas?.GetBoundSubBranchLabelForSubCore(this);
            int effPct = Mathf.RoundToInt(heart.Efficiency01 * 100f);

            if (!string.IsNullOrEmpty(boundName))
            {
                return AtlasLocalization.SafeCanTranslate("TM_ColonySubCore_InspectBound")
                    ? "TM_ColonySubCore_InspectBound".Translate(boundName, effPct).Resolve()
                    : $"Channeling sub-branch: {boundName} ({effPct}% resonance)";
            }

            return AtlasLocalization.SafeCanTranslate("TM_ColonySubCore_InspectReady")
                ? "TM_ColonySubCore_InspectReady".Translate(effPct).Resolve()
                : $"Linked to Heart ({effPct}% resonance) · Ready to unlock a Tier 3+ Atlas sub-branch";
        }
    }

    public class PlaceWorker_ColonySubCore : PlaceWorker
    {
        private static Thing FindHeartOrBlueprintOnMap(Map map, out IntVec3 heartCenter)
        {
            heartCenter = IntVec3.Invalid;
            if (map?.listerThings == null) return null;

            ThingDef heartDef = DefDatabase<ThingDef>.GetNamedSilentFail(ColonyAtlasDefs.ColonyHeartDefName);
            if (heartDef != null)
            {
                var built = map.listerThings.ThingsOfDef(heartDef);
                if (built != null && built.Count > 0 && built[0] != null && built[0].Spawned)
                {
                    heartCenter = built[0].Position;
                    return built[0];
                }
            }

            var all = map.listerThings.AllThings;
            for (int i = 0; i < all.Count; i++)
            {
                Thing t = all[i];
                if (t == null || !t.Spawned || t.Destroyed) continue;
                if (t.def?.entityDefToBuild?.defName == ColonyAtlasDefs.ColonyHeartDefName)
                {
                    heartCenter = t.Position;
                    return t;
                }
            }
            return null;
        }

        public override AcceptanceReport AllowsPlacing(BuildableDef checkingDef, IntVec3 loc, Rot4 rot, Map map, Thing thingToIgnore = null, Thing thing = null)
        {
            Thing heart = FindHeartOrBlueprintOnMap(map, out IntVec3 heartPos);
            if (heart == null)
            {
                return AtlasLocalization.SafeCanTranslate("TM_ColonySubCore_NeedHeartOnMap")
                    ? "TM_ColonySubCore_NeedHeartOnMap".Translate().Resolve()
                    : "Must be placed near a Heart of the Colony.";
            }

            float dist = loc.DistanceTo(heartPos);
            if (dist > ColonyAtlasDefs.MaxSubCoreLinkDistance)
            {
                return AtlasLocalization.SafeCanTranslate("TM_ColonySubCore_TooFarFromHeart")
                    ? "TM_ColonySubCore_TooFarFromHeart".Translate(ColonyAtlasDefs.MaxSubCoreLinkDistance.ToString("0.#")).Resolve()
                    : $"Must be placed within {ColonyAtlasDefs.MaxSubCoreLinkDistance:0.#} tiles of the Heart of the Colony.";
            }
            return true;
        }

        public override void DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing thing = null)
        {
            Map map = Find.CurrentMap;
            if (map == null) return;
            Thing heart = FindHeartOrBlueprintOnMap(map, out IntVec3 heartPos);
            if (heart != null)
            {
                GenDraw.DrawRadiusRing(heartPos, ColonyAtlasDefs.MaxSubCoreLinkDistance, new Color(0.95f, 0.82f, 0.45f));
                Vector3 ghostCenter = GenThing.TrueCenter(center, rot, def.size, AltitudeLayer.MetaOverlays.AltitudeFor());
                if (center.DistanceTo(heartPos) <= ColonyAtlasDefs.MaxSubCoreLinkDistance)
                    GenDraw.DrawLineBetween(ghostCenter, heart.TrueCenter(), SimpleColor.Cyan);
            }
        }
    }

    /// <summary>
    /// Calm, gentle, non-intrusive 3-tier tether VFX connecting active Atlas Sub-Cores to the Heart of the Colony:
    ///   - Ultra   : Slow braided ethereal mana tether via TM_EnergyBeam.frag.glsl (mode 2, tier 2, low soft alpha ~0.21).
    ///   - Enhanced: Smooth anti-aliased silky harmonic ribbon via TM_EnergyBeam.frag.glsl (mode 2, tier 1, soft alpha ~0.18).
    ///   - Classic : Soft Gaussian-feathered procedural ribbon + slow drifting motes on TransparentPostLight (~0.18 alpha).
    /// </summary>
    [StaticConstructorOnStartup]
    public static class ColonyAtlasLinkBeamRenderer
    {
        private static readonly Color CalmSapphirePrimary = new Color(0.36f, 0.78f, 0.96f, 1f);
        private static readonly Color CalmGoldenCyanGlow = new Color(0.90f, 0.82f, 0.56f, 1f);

        private static Material classicRibbonMat;
        private static Material classicMoteMat;

        private static void EnsureClassicMaterials()
        {
            if (classicRibbonMat != null || !UnityData.IsInMainThread)
                return;

            // 1. Soft Gaussian cross-section ribbon (32x32 RGBA, smooth bell curve across X so edges never look harsh)
            var ribTex = new Texture2D(32, 32, TextureFormat.RGBA32, false)
            {
                name = "TM_ColonyHeartClassicRibbon",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            float half = 15.5f;
            for (int y = 0; y < 32; y++)
            {
                float ny = (y - half) / half; // -1..+1 along beam length
                float endFade = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Max(0f, (Mathf.Abs(ny) - 0.82f) / 0.18f));
                for (int x = 0; x < 32; x++)
                {
                    float nx = (x - half) / half; // -1..+1 across beam width
                    float bell = Mathf.Exp(-nx * nx * 4.2f) * endFade;
                    ribTex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(bell)));
                }
            }
            ribTex.Apply(false, true);

            // 2. Soft circular mote texture (32x32 RGBA)
            var moteTex = new Texture2D(32, 32, TextureFormat.RGBA32, false)
            {
                name = "TM_ColonyHeartClassicMote",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.4f);
                    moteTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            moteTex.Apply(false, true);

            classicRibbonMat = MaterialPool.MatFrom(ribTex, ShaderDatabase.TransparentPostLight, Color.white);
            classicMoteMat = MaterialPool.MatFrom(moteTex, ShaderDatabase.TransparentPostLight, Color.white);
        }

        public static void DrawCalmSubCoreTether(Vector3 subCoreCrystalWorld, Vector3 heartCrystalWorld, float efficiency01, int seedId)
        {
            if (!UnityData.IsInMainThread)
                return;

            Vector3 delta = heartCrystalWorld - subCoreCrystalWorld;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist < 0.15f)
                return;

            float eff = Mathf.Clamp01(efficiency01);
            float userIntensity = Mathf.Clamp(TM_SchoolVisualProfile.EffectiveVfxIntensity(), 0.30f, 1.15f);
            float phase = (seedId & 255) * 0.137f;
            float t = Time.realtimeSinceStartup;
            float breath = 0.5f + 0.5f * Mathf.Sin(t * 1.15f + phase);

            ModOptions.VfxQualityTier tier = TM_WaylithShaderEngine.ActiveTier;
            Material beamMat = tier != ModOptions.VfxQualityTier.Classic ? TM_WaylithShaderEngine.EnergyBeamMat : null;

            if (beamMat != null)
            {
                bool isUltra = tier == ModOptions.VfxQualityTier.Ultra;
                float widthScale = isUltra ? 0.22f : 0.19f;
                float calmBaseAlpha = isUltra ? (0.18f + 0.045f * breath) : (0.16f + 0.035f * breath);
                float finalAlpha = Mathf.Clamp(calmBaseAlpha * eff * userIntensity, 0.05f, 0.28f);
                float slowAge = 2.0f + t * (isUltra ? 0.28f : 0.22f) + (seedId & 31) * 0.37f;

                Vector3 mid = (subCoreCrystalWorld + heartCrystalWorld) * 0.5f;
                mid.y = AltitudeLayer.MoteOverhead.AltitudeFor() + 0.016f;
                float quadW = Mathf.Max(2.6f, widthScale * 6.5f);
                float quadL = dist + 2.4f;
                Matrix4x4 trs = Matrix4x4.TRS(mid, Quaternion.LookRotation(delta / dist), new Vector3(quadW, 1f, quadL));

                var block = TM_WaylithShaderEngine.SharedBlock;
                block.Clear();
                block.SetVector(TM_WaylithShaderEngine.PropEnds, new Vector4(
                    subCoreCrystalWorld.x, subCoreCrystalWorld.z,
                    heartCrystalWorld.x, heartCrystalWorld.z));
                block.SetVector(TM_WaylithShaderEngine.PropState, new Vector4(
                    slowAge,
                    999f,
                    widthScale,
                    2.0f)); // Mode 2.0 = braided ethereal mana tether
                block.SetVector(TM_WaylithShaderEngine.PropStyle, new Vector4(
                    isUltra ? 2.0f : 1.0f,
                    (float)TM_VisualSchool.Arcane,
                    0.85f,
                    (seedId & 127) + 1f));
                block.SetVector(TM_WaylithShaderEngine.PropPrimary, new Vector4(
                    CalmSapphirePrimary.r, CalmSapphirePrimary.g, CalmSapphirePrimary.b, finalAlpha));
                block.SetVector(TM_WaylithShaderEngine.PropGlow, new Vector4(
                    CalmGoldenCyanGlow.r, CalmGoldenCyanGlow.g, CalmGoldenCyanGlow.b, 0.85f));

                Graphics.DrawMesh(MeshPool.plane10, trs, beamMat, 0, null, 0, block);
                return;
            }

            // Classic tier (and shader-absent fallback): soft dual-layer feathered ribbon + 2 gentle traveling resonance motes
            EnsureClassicMaterials();
            if (classicRibbonMat == null)
                return;

            float alt = AltitudeLayer.MoteOverhead.AltitudeFor() + 0.015f;
            Vector3 midClassic = (subCoreCrystalWorld + heartCrystalWorld) * 0.5f;
            midClassic.y = alt;
            Quaternion rot = Quaternion.LookRotation(delta / dist);

            var propBlock = TM_VfxTextureCache.SharedPropBlock;
            int colorId = TM_VfxTextureCache.ColorPropId;

            // Outer soft golden-sapphire aura
            Color outerCol = Color.Lerp(CalmSapphirePrimary, CalmGoldenCyanGlow, 0.35f);
            outerCol.a = (0.10f + 0.03f * breath) * eff * userIntensity;
            propBlock.SetColor(colorId, outerCol);
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(midClassic, rot, new Vector3(0.42f, 1f, dist + 0.25f)), classicRibbonMat, 0, null, 0, propBlock);

            // Inner slender luminous thread
            Color innerCol = new Color(0.72f, 0.92f, 1.0f, (0.18f + 0.04f * breath) * eff * userIntensity);
            propBlock.SetColor(colorId, innerCol);
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(midClassic + new Vector3(0f, 0.0002f, 0f), rot, new Vector3(0.14f, 1f, dist + 0.10f)), classicRibbonMat, 0, null, 0, propBlock);

            // Two slow, calm motes gliding smoothly from Sub-Core toward Heart
            if (classicMoteMat != null)
            {
                for (int m = 0; m < 2; m++)
                {
                    float u = Mathf.Repeat(t * 0.16f + phase * 0.25f + m * 0.5f, 1f);
                    float edgeFade = Mathf.Sin(u * Mathf.PI);
                    Vector3 mPos = Vector3.Lerp(subCoreCrystalWorld, heartCrystalWorld, u);
                    mPos.y = alt + 0.0005f;
                    Color moteCol = Color.Lerp(CalmGoldenCyanGlow, Color.white, 0.35f);
                    moteCol.a = 0.22f * edgeFade * eff * userIntensity;
                    propBlock.SetColor(colorId, moteCol);
                    Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(mPos, Quaternion.identity, new Vector3(0.32f, 1f, 0.32f)), classicMoteMat, 0, null, 0, propBlock);
                }
            }
        }
    }

    // ==================== 3. Trader-Only Core Shard (TM_AtlasCoreShard) & Decoding Job ====================

    public class CompProperties_AtlasCoreShard : CompProperties
    {
        public CompProperties_AtlasCoreShard()
        {
            compClass = typeof(CompAtlasCoreShard);
        }
    }

    public sealed class CompAtlasCoreShard : ThingComp
    {
        public static Building FindBestStudyBench(Map map, Pawn pawn = null)
        {
            if (map?.listerBuildings?.allBuildingsColonist == null)
                return null;

            Building best = null;
            float bestDistSq = float.MaxValue;
            var buildings = map.listerBuildings.allBuildingsColonist;
            for (int i = 0; i < buildings.Count; i++)
            {
                Building b = buildings[i];
                if (b == null || !b.Spawned || b.Destroyed || b.IsBrokenDown())
                    continue;
                bool validBench = b is Building_ResearchBench || b.def?.defName == "TableMagicPrinter";
                if (!validBench) continue;
                if (pawn != null)
                {
                    if (b.IsForbidden(pawn) || !pawn.CanReserveAndReach(b, PathEndMode.InteractionCell, Danger.Some))
                        continue;
                }
                float dSq = pawn != null ? pawn.Position.DistanceToSquared(b.Position) : 0f;
                if (dSq < bestDistSq)
                {
                    best = b;
                    bestDistSq = dSq;
                }
            }
            return best;
        }

        public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
        {
            if (selPawn == null || parent == null || !parent.Spawned)
                yield break;

            var atlas = GameComponent_ColonyAtlas.Current;
            int decoded = atlas?.CoreShardsDecoded ?? 0;
            JobDef jobDef = DefDatabase<JobDef>.GetNamedSilentFail(ColonyAtlasDefs.DecodeCoreShardJobDefName);
            if (jobDef == null)
                yield break;

            string baseLabel = AtlasLocalization.SafeCanTranslate("TM_CoreShard_DecodeFloatMenu")
                ? "TM_CoreShard_DecodeFloatMenu".Translate(Math.Min(decoded + 1, ColonyAtlasDefs.MaxCoreShards), ColonyAtlasDefs.MaxCoreShards).Resolve()
                : $"Decode Core Shard ({Math.Min(decoded + 1, ColonyAtlasDefs.MaxCoreShards)}/{ColonyAtlasDefs.MaxCoreShards})";

            if (decoded >= ColonyAtlasDefs.MaxCoreShards)
            {
                string doneText = AtlasLocalization.SafeCanTranslate("TM_CoreShard_AllDecoded")
                    ? "TM_CoreShard_AllDecoded".Translate(ColonyAtlasDefs.MaxCoreShards).Resolve()
                    : $"All {ColonyAtlasDefs.MaxCoreShards} Core Shards already decoded";
                yield return new FloatMenuOption($"{baseLabel}: {doneText}", null);
                yield break;
            }

            if (selPawn.WorkTagIsDisabled(WorkTags.Intellectual))
            {
                yield return new FloatMenuOption($"{baseLabel}: {"IncapableOfCapacity".Translate("Intellectual")}", null);
                yield break;
            }

            if (!selPawn.CanReserveAndReach(parent, PathEndMode.ClosestTouch, Danger.Deadly))
            {
                yield return new FloatMenuOption($"{baseLabel}: {"NoPath".Translate()}", null);
                yield break;
            }

            Building bench = FindBestStudyBench(selPawn.Map, selPawn);
            if (bench == null)
            {
                string noBench = AtlasLocalization.SafeCanTranslate("TM_CoreShard_NeedResearchBench")
                    ? "TM_CoreShard_NeedResearchBench".Translate().Resolve()
                    : "Requires an available Research Bench or Scribing Table";
                yield return new FloatMenuOption($"{baseLabel}: {noBench}", null);
                yield break;
            }

            yield return new FloatMenuOption(baseLabel, () =>
            {
                Job job = JobMaker.MakeJob(jobDef, parent, bench);
                job.count = 1;
                selPawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
            });
        }

        public override string CompInspectStringExtra()
        {
            int decoded = GameComponent_ColonyAtlas.Current?.CoreShardsDecoded ?? 0;
            return AtlasLocalization.SafeCanTranslate("TM_CoreShard_InspectProgress")
                ? "TM_CoreShard_InspectProgress".Translate(decoded, ColonyAtlasDefs.MaxCoreShards).Resolve()
                : $"Decoded Core Shards: {decoded}/{ColonyAtlasDefs.MaxCoreShards} (unlocks Heart Stabilization technologies)";
        }
    }

    public sealed class JobDriver_DecodeAtlasCoreShard : JobDriver
    {
        private const int StudyDurationTicks = 420;

        private Thing Shard => job.GetTarget(TargetIndex.A).Thing;
        private Building Bench => job.GetTarget(TargetIndex.B).Thing as Building;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(job.GetTarget(TargetIndex.A), job, 1, 1, null, errorOnFailed)
                && pawn.Reserve(job.GetTarget(TargetIndex.B), job, 1, -1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedNullOrForbidden(TargetIndex.A);
            this.FailOnDespawnedNullOrForbidden(TargetIndex.B);
            this.FailOn(() => (GameComponent_ColonyAtlas.Current?.CoreShardsDecoded ?? 0) >= ColonyAtlasDefs.MaxCoreShards);

            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.ClosestTouch);
            yield return Toils_Haul.StartCarryThing(TargetIndex.A, putRemainderInQueue: false, subtractNumTakenFromJobCount: true);
            yield return Toils_Goto.GotoThing(TargetIndex.B, PathEndMode.InteractionCell);
            yield return Toils_Haul.PlaceHauledThingInCell(TargetIndex.B, null, storageMode: false);

            Toil study = Toils_General.Wait(StudyDurationTicks, TargetIndex.B);
            study.WithProgressBarToilDelay(TargetIndex.B);
            study.FailOnDespawnedNullOrForbidden(TargetIndex.B);
            study.handlingFacing = true;
            study.tickAction = () =>
            {
                if (Bench != null)
                    pawn.rotationTracker?.FaceTarget(Bench);
                pawn.skills?.Learn(SkillDefOf.Intellectual, 0.12f);
            };
            yield return study;

            Toil finish = ToilMaker.MakeToil("FinalizeDecodeAtlasCoreShard");
            finish.initAction = () =>
            {
                var atlas = GameComponent_ColonyAtlas.Current;
                if (atlas == null || atlas.CoreShardsDecoded >= ColonyAtlasDefs.MaxCoreShards)
                    return;

                Thing targetShard = Shard;
                if (targetShard == null || targetShard.Destroyed)
                {
                    targetShard = pawn.carryTracker?.CarriedThing;
                }
                if (targetShard == null || targetShard.Destroyed || targetShard.stackCount <= 0)
                    return;

                if (targetShard.stackCount > 1)
                    targetShard.SplitOff(1).Destroy(DestroyMode.Vanish);
                else
                    targetShard.Destroy(DestroyMode.Vanish);

                int newTotal = atlas.RegisterDecodedCoreShard();
                string unlockedTechName = newTotal == 1 ? ColonyAtlasDefs.HeartStabilization1DefName
                    : newTotal == 2 ? ColonyAtlasDefs.HeartStabilization2DefName
                    : ColonyAtlasDefs.HeartStabilization3DefName;
                ResearchProjectDef rp = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(unlockedTechName);
                string techLabel = rp?.LabelCap.Resolve() ?? unlockedTechName;

                string msg = AtlasLocalization.SafeCanTranslate("TM_CoreShard_DecodedMessage")
                    ? "TM_CoreShard_DecodedMessage".Translate(pawn.LabelShort, newTotal, ColonyAtlasDefs.MaxCoreShards, techLabel).Resolve()
                    : $"{pawn.LabelShort} decoded a Core Shard ({newTotal}/{ColonyAtlasDefs.MaxCoreShards}), unlocking research: {techLabel}!";
                Messages.Message(msg, Bench ?? (Thing)pawn, MessageTypeDefOf.PositiveEvent);
                SoundDefOf.TechprintApplied?.PlayOneShotOnCamera();
            };
            finish.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return finish;
        }
    }

    // ==================== 4. Dynamic Aether ON/OFF Cost Sync, Trader Stock, Quest Fragments & Research Gates ====================

    [StaticConstructorOnStartup]
    public static class ColonyAtlasEconomyAndDefSync
    {
        private static readonly string[] ExtraCoreShardTraderDefNames =
        {
            "Orbital_Exotic",
            "Orbital_BulkGoods",
            "Caravan_Outlander_Exotic",
            "Base_Outlander_Standard",
            "Base_Empire_Standard",
            "Caravan_Empire_TributeCollector"
        };

        static ColonyAtlasEconomyAndDefSync()
        {
            try
            {
                SyncAetherModeCosts(AetherFlowToggleUtility.IsEnabled);
                InjectCoreShardIntoVanillaTraders();
                ApplyEconomyHarmonyPatches();
            }
            catch (Exception ex)
            {
                Log.Warning("[RWoM ColonyAtlas] ColonyAtlasEconomyAndDefSync failed: " + ex);
            }
        }

        /// <summary>
        /// Dynamically swaps Pure Mana Crystals <-> equivalent-silver Jade + Gold on:
        ///   - TM_ColonyHeart     : 10 Pure Crystals (650$) <-> +50 Jade (250$) & +40 Gold (400$ -> 140 Gold total)
        ///   - TM_ColonySubCore   : 40 Pure Crystals (2600$) <-> +260 Jade (1300$) & +130 Gold (1300$ -> 530 Gold total)
        ///   - TM_CraftAetherCodex: 2 Notes + 150 RawMagicyte + [2 Pure Crystals (130$) <-> 10 Jade (50$) + 8 Gold (80$)]
        /// </summary>
        public static void SyncAetherModeCosts(bool aetherEnabled)
        {
            ThingDef pureCrystal = DefDatabase<ThingDef>.GetNamedSilentFail("TM_ManaCrystal_Pure");
            ThingDef jade = DefDatabase<ThingDef>.GetNamedSilentFail("Jade");
            ThingDef gold = DefDatabase<ThingDef>.GetNamedSilentFail("Gold");
            ThingDef steel = DefDatabase<ThingDef>.GetNamedSilentFail("Steel");
            ThingDef plasteel = DefDatabase<ThingDef>.GetNamedSilentFail("Plasteel");
            ThingDef wood = DefDatabase<ThingDef>.GetNamedSilentFail("TM_KnowledgeWood");
            ThingDef magicyte = DefDatabase<ThingDef>.GetNamedSilentFail("RawMagicyte");
            ThingDef compInd = DefDatabase<ThingDef>.GetNamedSilentFail("ComponentIndustrial");
            ThingDef compSpacer = DefDatabase<ThingDef>.GetNamedSilentFail("ComponentSpacer");
            ThingDef notes = DefDatabase<ThingDef>.GetNamedSilentFail("TM_DevelopmentNotes");

            bool useCrystals = aetherEnabled && pureCrystal != null;

            // 1. TM_ColonyHeart build cost
            ThingDef heartDef = DefDatabase<ThingDef>.GetNamedSilentFail(ColonyAtlasDefs.ColonyHeartDefName);
            if (heartDef != null)
            {
                var list = new List<ThingDefCountClass>();
                AddCost(list, steel, 200);
                AddCost(list, plasteel, 100);
                AddCost(list, gold, useCrystals ? 100 : 140);
                if (!useCrystals) AddCost(list, jade, 50);
                AddCost(list, wood, 150);
                AddCost(list, magicyte, 80);
                AddCost(list, compInd, 6);
                if (useCrystals) AddCost(list, pureCrystal, 10);
                heartDef.costList = list;
            }

            // 2. TM_ColonySubCore build cost (~14,950 silver in resources)
            ThingDef subCoreDef = DefDatabase<ThingDef>.GetNamedSilentFail(ColonyAtlasDefs.ColonySubCoreDefName);
            if (subCoreDef != null)
            {
                var list = new List<ThingDefCountClass>();
                AddCost(list, plasteel, 350);
                AddCost(list, gold, useCrystals ? 400 : 530);
                if (!useCrystals) AddCost(list, jade, 260);
                AddCost(list, compSpacer, 15);
                AddCost(list, wood, 200);
                AddCost(list, magicyte, 150);
                if (useCrystals) AddCost(list, pureCrystal, 40);
                subCoreDef.costList = list;
            }

            // 3. TM_CraftAetherCodex recipe ingredients (150 RawMagicyte + 2 DevelopmentNotes + [2 Pure Crystals | 10 Jade + 8 Gold])
            RecipeDef codexRecipe = DefDatabase<RecipeDef>.GetNamedSilentFail(ColonyAtlasDefs.CraftAetherCodexRecipeDefName);
            if (codexRecipe != null && notes != null && magicyte != null)
            {
                var ings = new List<IngredientCount>();
                AddSingleDefIngredient(ings, notes, 2);
                AddSingleDefIngredient(ings, magicyte, 150);
                if (useCrystals)
                {
                    AddSingleDefIngredient(ings, pureCrystal, 2);
                }
                else
                {
                    if (jade != null) AddSingleDefIngredient(ings, jade, 10);
                    if (gold != null) AddSingleDefIngredient(ings, gold, 8);
                }
                codexRecipe.ingredients = ings;

                var fixedFilter = new ThingFilter();
                SafeAllowThingDef(fixedFilter, notes);
                SafeAllowThingDef(fixedFilter, magicyte);
                if (useCrystals)
                {
                    SafeAllowThingDef(fixedFilter, pureCrystal);
                }
                else
                {
                    if (jade != null) SafeAllowThingDef(fixedFilter, jade);
                    if (gold != null) SafeAllowThingDef(fixedFilter, gold);
                }
                codexRecipe.fixedIngredientFilter = fixedFilter;
                var defaultFilter = new ThingFilter();
                SafeAllowThingDef(defaultFilter, notes);
                SafeAllowThingDef(defaultFilter, magicyte);
                if (useCrystals)
                {
                    SafeAllowThingDef(defaultFilter, pureCrystal);
                }
                else
                {
                    if (jade != null) SafeAllowThingDef(defaultFilter, jade);
                    if (gold != null) SafeAllowThingDef(defaultFilter, gold);
                }
                codexRecipe.defaultIngredientFilter = defaultFilter;
            }
        }

        private static readonly FieldInfo ThingFilterAllowedDefsField =
            AccessTools.Field(typeof(ThingFilter), "allowedDefs");

        private static void SafeAllowThingDef(ThingFilter filter, ThingDef def)
        {
            if (filter == null || def == null) return;
            if (ThingCategoryNodeDatabase.initialized)
            {
                filter.SetAllow(def, true);
                return;
            }
            if (ThingFilterAllowedDefsField?.GetValue(filter) is HashSet<ThingDef> set)
            {
                set.Add(def);
            }
            else
            {
                filter.SetAllow(def, true);
            }
        }

        private static void AddCost(List<ThingDefCountClass> list, ThingDef def, int count)
        {
            if (def != null && count > 0)
                list.Add(new ThingDefCountClass(def, count));
        }

        private static void AddSingleDefIngredient(List<IngredientCount> list, ThingDef def, int count)
        {
            if (def == null || count <= 0) return;
            var ic = new IngredientCount();
            ic.SetBaseCount(count);
            SafeAllowThingDef(ic.filter, def);
            list.Add(ic);
        }

        public static int InjectCoreShardIntoVanillaTraders()
        {
            ThingDef shardDef = DefDatabase<ThingDef>.GetNamedSilentFail(ColonyAtlasDefs.CoreShardDefName);
            if (shardDef == null) return 0;

            int patched = 0;
            for (int i = 0; i < ExtraCoreShardTraderDefNames.Length; i++)
            {
                TraderKindDef tk = DefDatabase<TraderKindDef>.GetNamedSilentFail(ExtraCoreShardTraderDefNames[i]);
                if (tk == null) continue;
                tk.stockGenerators ??= new List<StockGenerator>();

                bool alreadyHas = false;
                for (int s = 0; s < tk.stockGenerators.Count; s++)
                {
                    if (tk.stockGenerators[s] is StockGenerator_SingleDef sd
                        && Traverse.Create(sd).Field("thingDef").GetValue<ThingDef>() == shardDef)
                    {
                        alreadyHas = true;
                        break;
                    }
                }
                if (alreadyHas) continue;

                var gen = new StockGenerator_SingleDef();
                Traverse.Create(gen).Field("thingDef").SetValue(shardDef);
                bool highTier = tk.defName == "Orbital_Exotic" || tk.defName.StartsWith("Base_", StringComparison.Ordinal);
                gen.countRange = highTier ? new IntRange(1, 2) : new IntRange(0, 1);
                tk.stockGenerators.Add(gen);
                patched++;
            }
            return patched;
        }

        private static void ApplyEconomyHarmonyPatches()
        {
            var harmony = new Harmony("torann.rwom.colonyatlas.heart");

            MethodInfo canStartGetter = AccessTools.PropertyGetter(typeof(ResearchProjectDef), nameof(ResearchProjectDef.CanStartNow));
            if (canStartGetter != null)
            {
                harmony.Patch(canStartGetter,
                    postfix: new HarmonyMethod(typeof(ColonyAtlasEconomyPatches), nameof(ColonyAtlasEconomyPatches.ResearchCanStartNow_Postfix)));
            }

            MethodInfo descGetter = AccessTools.PropertyGetter(typeof(ResearchProjectDef), nameof(ResearchProjectDef.Description));
            if (descGetter != null)
            {
                harmony.Patch(descGetter,
                    postfix: new HarmonyMethod(typeof(ColonyAtlasEconomyPatches), nameof(ColonyAtlasEconomyPatches.ResearchDescription_Postfix)));
            }

            // RimWorld 1.7 signature is DoGenerate(RewardsGeneratorParams, out float); keep fallback
            // to the 1-arg signature so both 1.6/1.7 and unit fixtures stay patched cleanly.
            MethodInfo doGenerate = AccessTools.Method(typeof(RewardsGenerator), "DoGenerate", new[] { typeof(RewardsGeneratorParams), typeof(float).MakeByRefType() })
                ?? AccessTools.Method(typeof(RewardsGenerator), "DoGenerate", new[] { typeof(RewardsGeneratorParams) })
                ?? AccessTools.Method(typeof(RewardsGenerator), "Generate", new[] { typeof(RewardsGeneratorParams) });
            if (doGenerate != null)
            {
                harmony.Patch(doGenerate,
                    postfix: new HarmonyMethod(typeof(ColonyAtlasEconomyPatches), nameof(ColonyAtlasEconomyPatches.RewardsDoGenerate_Postfix)));
            }

            // Hide/suppress CompRefuelable (RawMagicyte backup fuel) on TM_ColonyHeart whenever Aether Flow is ON
            MethodInfo shouldAutoRefuel = AccessTools.PropertyGetter(typeof(CompRefuelable), nameof(CompRefuelable.ShouldAutoRefuelNow));
            if (shouldAutoRefuel != null)
            {
                harmony.Patch(shouldAutoRefuel,
                    postfix: new HarmonyMethod(typeof(ColonyAtlasEconomyPatches), nameof(ColonyAtlasEconomyPatches.HeartRefuelShouldAuto_Postfix)));
            }

            MethodInfo refuelPostDraw = AccessTools.Method(typeof(CompRefuelable), nameof(CompRefuelable.PostDraw));
            if (refuelPostDraw != null)
            {
                harmony.Patch(refuelPostDraw,
                    prefix: new HarmonyMethod(typeof(ColonyAtlasEconomyPatches), nameof(ColonyAtlasEconomyPatches.HeartRefuelSuppressWhenAetherOn_Prefix)));
            }

            MethodInfo refuelInspect = AccessTools.Method(typeof(CompRefuelable), nameof(CompRefuelable.CompInspectStringExtra));
            if (refuelInspect != null)
            {
                harmony.Patch(refuelInspect,
                    postfix: new HarmonyMethod(typeof(ColonyAtlasEconomyPatches), nameof(ColonyAtlasEconomyPatches.HeartRefuelInspect_Postfix)));
            }
        }
    }

    public static class ColonyAtlasEconomyPatches
    {
        private static bool IsHeartWithAetherEnabled(CompRefuelable comp)
            => AetherFlowToggleUtility.IsEnabled && comp?.parent?.def?.defName == ColonyAtlasDefs.ColonyHeartDefName;

        public static void HeartRefuelShouldAuto_Postfix(CompRefuelable __instance, ref bool __result)
        {
            if (__result && IsHeartWithAetherEnabled(__instance))
                __result = false;
        }

        public static bool HeartRefuelSuppressWhenAetherOn_Prefix(CompRefuelable __instance)
            => !IsHeartWithAetherEnabled(__instance);

        public static void HeartRefuelInspect_Postfix(CompRefuelable __instance, ref string __result)
        {
            if (IsHeartWithAetherEnabled(__instance))
                __result = null;
        }
        public static void ResearchCanStartNow_Postfix(ResearchProjectDef __instance, ref bool __result)
        {
            if (!__result || __instance == null)
                return;

            int requiredShards = ColonyAtlasDefs.RequiredShardsForResearch(__instance.defName);
            if (requiredShards <= 0)
                return;

            int decoded = GameComponent_ColonyAtlas.Current?.CoreShardsDecoded ?? 0;
            if (decoded < requiredShards)
                __result = false;
        }

        public static void ResearchDescription_Postfix(ResearchProjectDef __instance, ref string __result)
        {
            if (__instance == null) return;
            int requiredShards = ColonyAtlasDefs.RequiredShardsForResearch(__instance.defName);
            if (requiredShards <= 0) return;

            int decoded = GameComponent_ColonyAtlas.Current?.CoreShardsDecoded ?? 0;
            string reqLine = AtlasLocalization.SafeCanTranslate("TM_CoreShard_ResearchReqLine")
                ? "TM_CoreShard_ResearchReqLine".Translate(decoded, requiredShards).Resolve()
                : $"Requires decoded Core Shards: {decoded} / {requiredShards} (purchased exclusively from traders and decoded at a Research Bench).";

            if (string.IsNullOrEmpty(__result))
                __result = reqLine;
            else if (__result.IndexOf(reqLine, StringComparison.Ordinal) < 0)
                __result = __result + "\n\n" + reqLine;
        }

        public static int ComputeQuestAxiomFragmentCount(float rewardValue)
        {
            if (rewardValue < 250f) return 1;
            if (rewardValue < 800f) return 2;
            if (rewardValue < 1800f) return 3;
            if (rewardValue < 3200f) return 4;
            return 5;
        }

        public static void RewardsDoGenerate_Postfix(RewardsGeneratorParams parms, ref List<Reward> __result)
        {
            if (__result == null || __result.Count == 0)
                return;

            ThingDef shardDef = DefDatabase<ThingDef>.GetNamedSilentFail(ColonyAtlasDefs.CoreShardDefName);
            ThingDef fragDef = DefDatabase<ThingDef>.GetNamedSilentFail(ColonyAtlasDefs.AxiomFragmentDefName);

            bool anyHasFragment = false;
            Reward_Items firstItemReward = null;

            for (int i = 0; i < __result.Count; i++)
            {
                if (!(__result[i] is Reward_Items ri) || ri.items == null)
                    continue;

                // Strictly guarantee TM_AtlasCoreShard never drops from quests (trader-only item)
                if (shardDef != null)
                {
                    for (int t = ri.items.Count - 1; t >= 0; t--)
                    {
                        if (ri.items[t]?.def == shardDef)
                            ri.items.RemoveAt(t);
                    }
                }

                firstItemReward ??= ri;
                if (fragDef != null)
                {
                    for (int t = 0; t < ri.items.Count; t++)
                    {
                        if (ri.items[t]?.def == fragDef)
                        {
                            anyHasFragment = true;
                            break;
                        }
                    }
                }
            }

            if (!anyHasFragment && fragDef != null)
            {
                int count = ComputeQuestAxiomFragmentCount(parms.rewardValue);
                if (count > 0 && (firstItemReward != null || parms.rewardValue > 0f))
                {
                    Thing stack = Verse.Current.Game?.uniqueIDsManager != null
                        ? ThingMaker.MakeThing(fragDef)
                        : (Thing)Activator.CreateInstance(fragDef.thingClass ?? typeof(ThingWithComps));
                    stack.def = fragDef;
                    stack.stackCount = Mathf.Min(count, fragDef.stackLimit > 0 ? fragDef.stackLimit : count);
                    if (firstItemReward != null)
                    {
                        firstItemReward.items.Add(stack);
                    }
                    else
                    {
                        // Vanilla quests that only offer Goodwill, Honor, or pawns have no Reward_Items;
                        // create one so Atlas Axiom Fragments reliably appear in vanilla quest offers too.
                        var extraReward = new Reward_Items();
                        extraReward.items = new List<Thing> { stack };
                        __result.Add(extraReward);
                    }
                }
            }
        }
    }
}
