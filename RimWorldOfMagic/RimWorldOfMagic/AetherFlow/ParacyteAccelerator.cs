using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.AetherFlow
{
    public class CompProperties_ParacyteAccelerator : CompProperties
    {
        // ExpandedBy(5) on a 2x2 building produces an exact 12x12 (144-tile) area.
        public int halfExtent = 5;
        public float growthMultiplier = 2.0f;

        public CompProperties_ParacyteAccelerator()
        {
            compClass = typeof(CompParacyteAccelerator);
        }
    }

    public static class ParacyteAcceleratorRegistry
    {
        public const string ParacyteDefName = "TM_Plant_Paracyte";
        private static readonly ConditionalWeakTable<Map, List<CompParacyteAccelerator>> MapLists =
            new ConditionalWeakTable<Map, List<CompParacyteAccelerator>>();

        public static void Register(Map map, CompParacyteAccelerator comp)
        {
            if (map == null || comp == null) return;
            var list = MapLists.GetValue(map, _ => new List<CompParacyteAccelerator>());
            if (!list.Contains(comp))
                list.Add(comp);
        }

        public static void Unregister(Map map, CompParacyteAccelerator comp)
        {
            if (map == null || comp == null) return;
            if (MapLists.TryGetValue(map, out var list))
                list.Remove(comp);
        }

        public static bool IsCellBoosted(Map map, IntVec3 cell, out float bestMultiplier)
        {
            bestMultiplier = 1f;
            if (map == null || !AetherFlowToggleUtility.IsEnabled) return false;
            if (!MapLists.TryGetValue(map, out var list) || list.Count == 0) return false;

            bool boosted = false;
            for (int i = 0; i < list.Count; i++)
            {
                CompParacyteAccelerator acc = list[i];
                if (acc == null || !acc.IsActive) continue;
                if (acc.parent.Map != map) continue;
                if (!acc.EffectRect.Contains(cell)) continue;
                if (!Compatibility.TrueLevelsCompat.AreOnSameValidLevel(map, acc.parent.Position, cell)) continue;

                float m = acc.Props.growthMultiplier;
                if (!boosted || m > bestMultiplier)
                {
                    bestMultiplier = m;
                    boosted = true;
                }
            }
            return boosted;
        }
    }

    public sealed class CompParacyteAccelerator : ThingComp
    {
        private static readonly Color AreaEdgeColor = new Color(0.28f, 0.92f, 0.78f);

        public CompProperties_ParacyteAccelerator Props => (CompProperties_ParacyteAccelerator)props;

        public CellRect EffectRect
        {
            get
            {
                if (parent == null) return CellRect.Empty;
                return parent.OccupiedRect().ExpandedBy(Mathf.Max(0, Props.halfExtent));
            }
        }

        public bool IsActive
        {
            get
            {
                if (!AetherFlowToggleUtility.IsEnabled) return false;
                if (parent == null || !parent.Spawned || parent.IsBrokenDown()) return false;
                if (!FlickUtility.WantsToBeOn(parent)) return false;
                var refuel = parent.GetComp<CompRefuelable>();
                return refuel != null && refuel.HasFuel;
            }
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            ParacyteAcceleratorRegistry.Register(parent?.Map, this);
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            ParacyteAcceleratorRegistry.Unregister(map, this);
            base.PostDeSpawn(map, mode);
        }

        public override void PostDrawExtraSelectionOverlays()
        {
            base.PostDrawExtraSelectionOverlays();
            if (parent?.Map == null) return;
            DrawEffectArea(parent.Map, EffectRect, AreaEdgeColor);
        }

        internal static void DrawEffectArea(Map map, CellRect rect, Color color)
        {
            if (map == null || rect.IsEmpty) return;
            var cells = new List<IntVec3>(rect.Width * rect.Height);
            foreach (IntVec3 c in rect)
            {
                if (c.InBounds(map))
                    cells.Add(c);
            }
            if (cells.Count > 0)
                GenDraw.DrawFieldEdges(cells, color);
        }

        public override string CompInspectStringExtra()
        {
            if (!AetherFlowToggleUtility.IsEnabled)
                return "TM_ParacyteAccelerator_InspectOffline".TranslateSimple();
            if (parent == null || !parent.Spawned) return null;
            if (parent.IsBrokenDown())
                return "TM_ParacyteAccelerator_InspectBroken".TranslateSimple();
            if (!FlickUtility.WantsToBeOn(parent))
                return "TM_ParacyteAccelerator_InspectOffline".TranslateSimple();

            var refuel = parent.GetComp<CompRefuelable>();
            if (refuel == null || !refuel.HasFuel)
                return "TM_ParacyteAccelerator_InspectNoFuel".TranslateSimple();

            int side = EffectRect.Width;
            return "TM_ParacyteAccelerator_InspectActive".Translate(
                Props.growthMultiplier.ToString("0.0"),
                side,
                refuel.Props.fuelConsumptionRate.ToString("0.#"));
        }
    }

    public sealed class PlaceWorker_ShowParacyteAcceleratorArea : PlaceWorker
    {
        private static readonly Color PreviewColor = new Color(0.28f, 0.92f, 0.78f);

        public override void DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing thing = null)
        {
            Map map = Find.CurrentMap;
            if (map == null || def == null) return;
            var props = def.GetCompProperties<CompProperties_ParacyteAccelerator>();
            int half = Mathf.Max(0, props?.halfExtent ?? 5);
            CellRect rect = GenAdj.OccupiedRect(center, rot, def.size).ExpandedBy(half);
            CompParacyteAccelerator.DrawEffectArea(map, rect, PreviewColor);
        }
    }

    [HarmonyPatch(typeof(Plant), nameof(Plant.GrowthRate), MethodType.Getter)]
    public static class ParacyteAccelerator_PlantGrowthRate_Patch
    {
        public static void Postfix(Plant __instance, ref float __result)
        {
            if (__result <= 0f || __instance?.def?.defName != ParacyteAcceleratorRegistry.ParacyteDefName)
                return;
            if (!__instance.Spawned || __instance.Map == null)
                return;
            if (ParacyteAcceleratorRegistry.IsCellBoosted(__instance.Map, __instance.Position, out float mult))
                __result *= mult;
        }
    }

    [HarmonyPatch(typeof(Plant), nameof(Plant.GetInspectString))]
    public static class ParacyteAccelerator_PlantInspect_Patch
    {
        public static void Postfix(Plant __instance, ref string __result)
        {
            if (__instance?.def?.defName != ParacyteAcceleratorRegistry.ParacyteDefName)
                return;
            if (!__instance.Spawned || __instance.Map == null)
                return;
            if (ParacyteAcceleratorRegistry.IsCellBoosted(__instance.Map, __instance.Position, out float mult))
            {
                string line = "TM_ParacyteAccelerator_PlantBoosted".Translate(mult.ToString("0.0"));
                __result = string.IsNullOrEmpty(__result) ? line : (__result + "\n" + line);
            }
        }
    }
}
