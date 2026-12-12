using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TorannMagic.Visuals
{
    // The native work tick is also used by loaded vanilla worktable instances. Keeping the
    // original Thing classes avoids requiring players to rebuild existing production tables.
    [HarmonyPatch(typeof(Building_WorkTable), nameof(Building_WorkTable.UsedThisTick))]
    public static class ProductionBuildingWorkPatch
    {
        private sealed class CompLookup
        {
            public int SeenCount = -1;
            public CompProductionBuildingEffects Comp;
        }

        private static readonly ConditionalWeakTable<Building_WorkTable, CompLookup> TableCache =
            new ConditionalWeakTable<Building_WorkTable, CompLookup>();

        public static void Postfix(Building_WorkTable __instance)
        {
            var comps = __instance?.AllComps;
            if (comps == null || comps.Count == 0) return;
            var entry = TableCache.GetOrCreateValue(__instance);
            if (entry.SeenCount != comps.Count)
            {
                CompProductionBuildingEffects found = null;
                for (int i = 0; i < comps.Count; i++)
                {
                    if (comps[i] is CompProductionBuildingEffects fx)
                    {
                        found = fx;
                        break;
                    }
                }
                entry.Comp = found;
                entry.SeenCount = comps.Count;
            }
            entry.Comp?.NotifyWork(Find.TickManager.TicksGame);
        }
    }
}
