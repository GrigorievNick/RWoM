using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace TorannMagic
{
    /// <summary>
    /// Waylith 1.7 allocation-free FleckSystem batch particle bridge for high-frequency RWoM motes.
    /// Converts transient MoteThrown spawns into value-type FleckCreationData structs rendered in GPU batches,
    /// avoiding ThingMaker heap allocations, GenSpawn ThingGrid churn, and main-thread Mote.Tick() overhead.
    /// </summary>
    public static class TM_FleckBatchSystem
    {
        public static bool Enabled = true;
        private static Dictionary<string, FleckDef> cachedFleckMap;
        private static int cachedFleckDefCount = -1;

        private static readonly Dictionary<string, string> ExplicitMoteToFleck = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "Mote_ManaPuff", "TM_Fleck_ManaPuff" },
            { "Mote_Casting", "TM_Fleck_Casting" },
            { "Mote_AntiCasting", "TM_Fleck_AntiCasting" },
            { "Mote_SpiritCasting", "TM_Fleck_SpiritCasting" },
            { "Mote_Enchanting", "TM_Fleck_Enchanting" },
            { "Mote_Siphon", "TM_Fleck_Siphon" },
            { "Mote_Note", "TM_Fleck_Note" },
            { "Mote_Poison", "TM_Fleck_Poison" },
            { "Mote_Bolt", "TM_Fleck_Bolt" },
            { "Mote_Regen", "TM_Fleck_Regen" },
            { "Mote_BloodSquirt", "TM_Fleck_BloodSquirt" },
            { "Mote_Shadow", "TM_Fleck_Shadow" }
        };

        public static void InvalidateCache()
        {
            cachedFleckMap = null;
            cachedFleckDefCount = -1;
        }

        public static bool TryResolveFleck(ThingDef moteDef, out FleckDef fleckDef)
        {
            fleckDef = null;
            if (!Enabled || moteDef == null || string.IsNullOrEmpty(moteDef.defName))
                return false;

            int curCount = DefDatabase<FleckDef>.DefCount;
            if (cachedFleckMap == null || curCount != cachedFleckDefCount)
            {
                cachedFleckDefCount = curCount;
                cachedFleckMap = new Dictionary<string, FleckDef>(StringComparer.Ordinal);
                foreach (var kv in ExplicitMoteToFleck)
                {
                    FleckDef fd = DefDatabase<FleckDef>.GetNamedSilentFail(kv.Value);
                    if (fd != null) cachedFleckMap[kv.Key] = fd;
                }
            }

            if (cachedFleckMap.TryGetValue(moteDef.defName, out fleckDef) && fleckDef != null)
                return true;

            if (moteDef.defName.StartsWith("Mote_", StringComparison.Ordinal))
            {
                string candidate = "TM_Fleck_" + moteDef.defName.Substring(5);
                fleckDef = DefDatabase<FleckDef>.GetNamedSilentFail(candidate);
                if (fleckDef != null)
                {
                    cachedFleckMap[moteDef.defName] = fleckDef;
                    return true;
                }
            }
            return false;
        }

        public static bool TrySpawnBatchFleck(
            ThingDef moteDef,
            Map map,
            Vector3 loc,
            float scale,
            float rotationRate,
            float velocityAngle,
            float velocitySpeed,
            float lookAngle = 0f,
            float solidTimeOverride = -1f)
        {
            if (!Enabled || map?.flecks == null || !TryResolveFleck(moteDef, out FleckDef fleckDef))
                return false;

            if (velocitySpeed < 0f)
            {
                velocitySpeed = -velocitySpeed;
                velocityAngle = (velocityAngle + 180f) % 360f;
            }

            FleckCreationData data = default;
            data.def = fleckDef;
            data.spawnPosition = loc;
            data.scale = Mathf.Max(0.05f, scale);
            data.rotationRate = rotationRate;
            data.velocityAngle = velocityAngle;
            data.velocitySpeed = velocitySpeed;
            data.rotation = lookAngle;
            if (solidTimeOverride >= 0f)
                data.solidTimeOverride = solidTimeOverride;

            map.flecks.CreateFleck(data);
            return true;
        }
    }
}
