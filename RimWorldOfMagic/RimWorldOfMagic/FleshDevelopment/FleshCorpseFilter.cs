using System.Collections.Generic;
using RimWorld;
using Verse;

namespace TorannMagic.FleshDevelopment
{
    public static class FleshCorpseFilter
    {
        private static readonly HashSet<string> AllowedRootSpecialFilters = new HashSet<string>
        {
            "AllowFresh",
            "AllowRotten"
        };

        private static readonly HashSet<string> ExcludedSpecialFilters = new HashSet<string>
        {
            "AllowCorpsesColonist",
            "AllowCorpsesSlave",
            "AllowCorpsesMechFriendly",
            "AllowCorpsesMechEnemy"
        };

        public static bool IsEdibleOrganicCorpseDef(ThingDef corpseDef)
        {
            if (corpseDef == null) return false;
            if (corpseDef.thingClass == null || !typeof(Corpse).IsAssignableFrom(corpseDef.thingClass))
                return false;
            var sourceRace = corpseDef.ingestible?.sourceDef?.race;
            if (sourceRace != null)
                return sourceRace.IsFlesh && sourceRace.meatDef != null;
            return false;
        }

        public static IEnumerable<ThingDef> HiddenCorpseDefs()
        {
            var corpsesCat = ThingCategoryDefOf.Corpses;
            if (corpsesCat == null) yield break;
            var defs = DefDatabase<ThingDef>.AllDefsListForReading;
            for (int i = 0; i < defs.Count; i++)
            {
                var def = defs[i];
                if (def == null) continue;
                bool isCorpse = (def.thingClass != null && typeof(Corpse).IsAssignableFrom(def.thingClass))
                    || (def.thingCategories != null && def.thingCategories.Contains(corpsesCat));
                if (isCorpse && !IsEdibleOrganicCorpseDef(def))
                    yield return def;
            }
        }

        public static IEnumerable<SpecialThingFilterDef> HiddenSpecialFilters()
        {
            var defs = DefDatabase<SpecialThingFilterDef>.AllDefsListForReading;
            for (int i = 0; i < defs.Count; i++)
            {
                var sf = defs[i];
                if (sf != null && ExcludedSpecialFilters.Contains(sf.defName))
                    yield return sf;
            }
        }

        private static bool IsRelevantSpecialFilter(SpecialThingFilterDef sf, HashSet<ThingCategoryDef> corpseCategories)
        {
            if (sf == null || ExcludedSpecialFilters.Contains(sf.defName)) return false;
            if (AllowedRootSpecialFilters.Contains(sf.defName)) return true;
            if (sf.parentCategory == null) return false;
            if (ThingCategoryDefOf.CorpsesMechanoid != null && sf.parentCategory == ThingCategoryDefOf.CorpsesMechanoid)
                return false;
            return corpseCategories.Contains(sf.parentCategory);
        }

        public static ThingFilter BuildParentFilter()
        {
            var parent = new ThingFilter();
            parent.SetDisallowAll();

            var corpsesCat = ThingCategoryDefOf.Corpses;
            var corpseCategories = new HashSet<ThingCategoryDef>();
            if (corpsesCat != null)
            {
                foreach (var cat in corpsesCat.ThisAndChildCategoryDefs)
                {
                    if (ThingCategoryDefOf.CorpsesMechanoid != null && cat == ThingCategoryDefOf.CorpsesMechanoid)
                        continue;
                    corpseCategories.Add(cat);
                }
                parent.SetAllow(corpsesCat, true, HiddenCorpseDefs(), HiddenSpecialFilters());
            }

            var allDefs = DefDatabase<ThingDef>.AllDefsListForReading;
            for (int i = 0; i < allDefs.Count; i++)
            {
                var def = allDefs[i];
                if (IsEdibleOrganicCorpseDef(def))
                    parent.SetAllow(def, true);
                else if (def?.thingClass != null && typeof(Corpse).IsAssignableFrom(def.thingClass))
                    parent.SetAllow(def, false);
            }

            var specialFilters = DefDatabase<SpecialThingFilterDef>.AllDefsListForReading;
            for (int i = 0; i < specialFilters.Count; i++)
            {
                var sf = specialFilters[i];
                if (IsRelevantSpecialFilter(sf, corpseCategories))
                    parent.SetAllow(sf, true);
            }

            return parent;
        }

        public static ThingFilter CreateDefaultFilter()
        {
            var filter = new ThingFilter();
            filter.CopyAllowancesFrom(BuildParentFilter());
            return filter;
        }

        public static ThingFilter Clone(ThingFilter source)
        {
            if (source == null) return null;
            var copy = new ThingFilter();
            copy.CopyAllowancesFrom(source);
            return copy;
        }

        public static bool Allows(FleshProgress state, Corpse corpse)
        {
            if (state?.DevourCorpseFilter == null) return true;
            return state.DevourCorpseFilter.Allows(corpse);
        }
    }
}
