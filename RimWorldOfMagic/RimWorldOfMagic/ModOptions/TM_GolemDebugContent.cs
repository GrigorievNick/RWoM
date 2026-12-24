using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TorannMagic.Golems;
using TorannMagic.Golems.Extended;
using TorannMagic.TMDefs;
using Verse;

namespace TorannMagic.ModOptions
{
    // What the dev-mode golem menu lists and what it costs. Everything is found from the loaded defs.
    public static class TM_GolemDebugContent
    {
        private const string RootNamespace = "TorannMagic";
        private const string GolemNamespace = ".Golems.";

        // Golem workstations that make a golem, one entry each (the stone golems share one)
        public static List<ThingDef> GolemStations()
        {
            return Sorted(DefDatabase<TM_GolemDef>.AllDefsListForReading
                .Select(g => g.golemWorkstationDef)
                .Where(d => d != null && IsStation(d)));
        }

        public static List<ThingDef> OtherBuildings()
        {
            return Sorted(DefDatabase<ThingDef>.AllDefsListForReading
                .Where(d => d.category == ThingCategory.Building && !d.IsBlueprint && !d.IsFrame && !IsStation(d) && HasGolemCode(d)));
        }

        public static List<ThingDef> Items()
        {
            return Sorted(DefDatabase<ThingDef>.AllDefsListForReading.Where(IsGolemItem));
        }

        private static bool IsGolemItem(ThingDef d)
        {
            if (d.category != ThingCategory.Item || d.IsCorpse || d.isUnfinishedThing || typeof(UnfinishedThing).IsAssignableFrom(d.thingClass))
            {
                return false;
            }
            if (CompGolemEnchant.IsGem(d))
            {
                return true;
            }
            // gems and blocks that only tell a golem what it is made of are plain resources
            return !d.IsStuff && HasGolemCode(d);
        }

        private static bool IsStation(ThingDef d) => typeof(Building_TMGolemBase).IsAssignableFrom(d.thingClass);

        private static bool HasGolemCode(ThingDef d)
        {
            return IsGolemType(d.thingClass)
                || (d.comps != null && d.comps.Any(c => c != null && (IsGolemType(c.compClass) || IsGolemType(c.GetType()))))
                || (d.modExtensions != null && d.modExtensions.Any(e => e != null && IsGolemType(e.GetType())));
        }

        private static bool IsGolemType(Type t)
        {
            string space = t?.Namespace;
            return space != null && space.StartsWith(RootNamespace) && (space + ".").Contains(GolemNamespace);
        }

        private static List<ThingDef> Sorted(IEnumerable<ThingDef> defs)
        {
            return defs.Distinct().OrderBy(d => d.LabelCap.ToString()).ThenBy(d => d.defName).ToList();
        }

        // "Stone golem" rather than "Dormant stone golem"
        public static string GolemLabel(ThingDef station)
        {
            string stationLabel = station.label ?? station.defName;
            List<ThingDef> races = DefDatabase<TM_GolemDef>.AllDefsListForReading
                .Where(g => g.golemWorkstationDef == station && g.golemDef?.label != null)
                .Select(g => g.golemDef).ToList();
            ThingDef race = races.Count == 1 ? races[0] : races.FirstOrDefault(r => stationLabel.EndsWith(" " + r.label));
            return (race?.label ?? stationLabel).CapitalizeFirst();
        }

        public static List<ThingDef> StuffsFor(ThingDef def)
        {
            ThingDef first = GenStuff.DefaultStuffFor(def);
            return GenStuff.AllowedStuffsFor(def).OrderBy(s => s != first).ThenBy(s => s.LabelCap.ToString()).ToList();
        }

        public static List<TM_GolemUpgradeDef> UpgradesOf(ThingDef station)
        {
            return DefDatabase<TM_GolemDef>.AllDefsListForReading
                .Where(g => g.golemWorkstationDef == station && g.upgrades != null)
                .SelectMany(g => g.upgrades)
                .Where(u => u?.recipe != null && u.maxLevel > 0)
                .Distinct().ToList();
        }

        // Workstation bills that need materials
        public static List<RecipeDef> BillsOf(ThingDef station)
        {
            return station.AllRecipes.Where(HasIngredients).Distinct().OrderBy(r => r.LabelCap.ToString()).ToList();
        }

        public static bool HasIngredients(RecipeDef r) => r?.ingredients != null && r.ingredients.Count > 0;

        public static bool FromArchitect(ThingDef def) => def.designationCategory != null;

        public static List<RecipeDef> RecipesMaking(ThingDef def)
        {
            return DefDatabase<RecipeDef>.AllDefsListForReading
                .Where(r => HasIngredients(r) && r.products != null && r.products.Any(p => p.thingDef == def)).ToList();
        }

        public static bool HasCost(ThingDef def)
        {
            if (FromArchitect(def))
            {
                return def.MadeFromStuff || !def.CostList.NullOrEmpty();
            }
            return RecipesMaking(def).Count > 0;
        }

        public static void AddBuildCost(Dictionary<ThingDef, int> cost, ThingDef def, ThingDef stuff)
        {
            foreach (ThingDefCountClass c in def.CostListAdjusted(stuff, false))
            {
                Add(cost, c.thingDef, c.count);
            }
        }

        // stuff: used for the first ingredient that accepts it
        public static void AddRecipeCost(Dictionary<ThingDef, int> cost, RecipeDef recipe, ThingDef stuff, int times)
        {
            foreach (IngredientCount ing in recipe.ingredients)
            {
                ThingDef pick;
                if (stuff != null && ing.filter.Allows(stuff))
                {
                    pick = stuff;
                    stuff = null;
                }
                else
                {
                    pick = PickFor(recipe, ing);
                }
                if (pick == null)
                {
                    GolemLog.WarnOnce("dev-menu-ingredient-" + recipe.defName, "No item found for an ingredient of " + recipe.defName + ".");
                    continue;
                }
                Add(cost, pick, ing.CountRequiredOfFor(pick, recipe) * times);
            }
        }

        private static ThingDef PickFor(RecipeDef recipe, IngredientCount ing)
        {
            if (ing.IsFixedIngredient)
            {
                return ing.FixedIngredient;
            }
            List<ThingDef> all = ing.filter.AllowedThingDefs.Where(d => recipe.fixedIngredientFilter == null || recipe.fixedIngredientFilter.Allows(d)).ToList();
            if (all.Count == 0)
            {
                all = ing.filter.AllowedThingDefs.ToList();
            }
            if (recipe.defaultIngredientFilter != null && all.Any(d => recipe.defaultIngredientFilter.Allows(d)))
            {
                all = all.Where(d => recipe.defaultIngredientFilter.Allows(d)).ToList();
            }
            ThingDef human = ThingDefOf.Human.race.corpseDef;
            if (all.All(d => d.IsCorpse) && all.Contains(human))
            {
                return human;
            }
            return all.OrderBy(d => d.IsCorpse).ThenBy(d => d.BaseMarketValue * ing.CountRequiredOfFor(d, recipe)).FirstOrDefault();
        }

        private static void Add(Dictionary<ThingDef, int> cost, ThingDef def, int count)
        {
            cost.TryGetValue(def, out int have);
            cost[def] = have + count;
        }

        // Every research project that golem content waits for
        public static HashSet<ResearchProjectDef> Research()
        {
            var found = new HashSet<ResearchProjectDef>();
            List<ThingDef> stations = GolemStations();
            foreach (ThingDef def in stations.Concat(OtherBuildings()).Concat(Items()))
            {
                AddAll(found, def.researchPrerequisites);
                foreach (RecipeDef r in RecipesMaking(def))
                {
                    AddResearch(found, r);
                }
            }
            foreach (ThingDef station in stations)
            {
                foreach (RecipeDef r in station.AllRecipes)
                {
                    AddResearch(found, r);
                }
            }
            return found;
        }

        private static void AddResearch(HashSet<ResearchProjectDef> found, RecipeDef r)
        {
            if (r.researchPrerequisite != null)
            {
                found.Add(r.researchPrerequisite);
            }
            AddAll(found, r.researchPrerequisites);
        }

        private static void AddAll(HashSet<ResearchProjectDef> found, List<ResearchProjectDef> projects)
        {
            if (projects != null)
            {
                found.UnionWith(projects.Where(p => p != null));
            }
        }
    }
}
