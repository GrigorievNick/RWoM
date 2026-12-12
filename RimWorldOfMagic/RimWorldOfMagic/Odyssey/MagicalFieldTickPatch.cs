using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TorannMagic.Compatibility;
using Verse;

namespace TorannMagic.Odyssey
{
    internal sealed class MagicalFieldMapComponents
    {
        private static readonly ConditionalWeakTable<Map, MagicalFieldMapComponents> Cache =
            new ConditionalWeakTable<Map, MagicalFieldMapComponents>();

        private int seenCount = -1;
        private MapComponent seenFirst;
        private MapComponent seenLast;

        public MapComponent_ManaNetwork ManaNetwork;
        public MapComponent_MagicalAtmosphere Atmosphere;
        public MapComponent_MagicalThermal Thermal;
        public MapComponent_MagicalCombat Combat;
        public MapComponent_GrandAtmosphereDome Dome;

        public static MagicalFieldMapComponents For(Map map)
        {
            if (map == null) return null;
            var comps = map.components;
            int count = comps.Count;
            var entry = Cache.GetOrCreateValue(map);
            MapComponent first = count > 0 ? comps[0] : null;
            MapComponent last = count > 0 ? comps[count - 1] : null;
            if (entry.seenCount == count && ReferenceEquals(entry.seenFirst, first) && ReferenceEquals(entry.seenLast, last))
                return entry;

            entry.ManaNetwork = null;
            entry.Atmosphere = null;
            entry.Thermal = null;
            entry.Combat = null;
            entry.Dome = null;
            for (int i = 0; i < count; i++)
            {
                switch (comps[i])
                {
                    case MapComponent_ManaNetwork mn: entry.ManaNetwork = mn; break;
                    case MapComponent_MagicalAtmosphere ma: entry.Atmosphere = ma; break;
                    case MapComponent_MagicalThermal mt: entry.Thermal = mt; break;
                    case MapComponent_MagicalCombat mc: entry.Combat = mc; break;
                    case MapComponent_GrandAtmosphereDome gd: entry.Dome = gd; break;
                }
            }
            entry.seenCount = count;
            entry.seenFirst = first;
            entry.seenLast = last;
            return entry;
        }
    }

    // TickManager advances the clock before dispatching these lists. Buy coverage before
    // any pawn, plant, fire or projectile can read it at an interval boundary. Component
    // receipts make the normal/rare/long lists and subsequent map ticks idempotent.
    [HarmonyPatch(typeof(TickList), nameof(TickList.Tick))]
    public static class MagicalFieldTickPatch
    {
        public static void Prefix()
        {
            if (Current.Game == null || !ModsConfig.OdysseyActive) return;
            var maps = Find.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                var fields = MagicalFieldMapComponents.For(maps[i]);
                if (fields == null) continue;
                Tick(fields.ManaNetwork);
                Tick(fields.Atmosphere);
                Tick(fields.Thermal);
                Tick(fields.Combat);
                try { fields.Dome?.PrepareTick(Find.TickManager.TicksGame); }
                catch (Exception exception) { TM_Log.Error("Odyssey.Fields", "Grand atmosphere dome payment failed before thing ticking.", exception); }
            }
        }

        private static void Tick(MapComponent component)
        {
            if (component == null) return;
            // Match native per-thing failure isolation: a payment callback must not abort
            // the original dispatcher, the remaining field components or another map.
            try { component.MapComponentTick(); }
            catch (Exception exception) { TM_Log.Error("Odyssey.Fields", component.GetType().Name + " payment failed before thing ticking.", exception); }
        }
    }
}
