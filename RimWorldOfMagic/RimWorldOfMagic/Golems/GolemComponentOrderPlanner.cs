using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TorannMagic.TMDefs;
using UnityEngine;
using Verse;

namespace TorannMagic.Golems
{
    public sealed class GolemIngredientOrderPlan
    {
        public IngredientCount Ingredient;
        public ThingDef RepresentativeThing;
        public int RequiredCount;
        public int AvailableCount;
        public int MissingCount;
        public int QueuedCount;
        public RecipeDef ProducerRecipe;
        public Building_WorkTable TargetWorktable;
        public Building_WorkTable QueuedWorktable;
        public ThingDef RequiredWorktableDef;
        public ResearchProjectDef MissingResearch;

        public int RemainingToOrder => Mathf.Max(0, MissingCount - QueuedCount);
        public bool IsSatisfied => MissingCount <= 0;
        public bool CanOrderNow => RemainingToOrder > 0 && ProducerRecipe != null && TargetWorktable != null && MissingResearch == null;
    }

    public static class GolemComponentOrderPlanner
    {
        private static List<ThingDef> cachedWorktableDefs;

        public static string Tr(string key, string fallback, params NamedArgument[] args)
        {
            if (LanguageDatabase.activeLanguage != null && key.CanTranslate())
            {
                return args != null && args.Length > 0
                    ? key.Translate(args).ToString()
                    : key.Translate().ToString();
            }
            if (args != null && args.Length > 0)
            {
                try
                {
                    object[] raw = new object[args.Length];
                    for (int i = 0; i < args.Length; i++) raw[i] = args[i].arg;
                    return string.Format(fallback, raw);
                }
                catch
                {
                    return fallback;
                }
            }
            return fallback;
        }

        private static List<ThingDef> AllWorktableDefs
        {
            get
            {
                if (cachedWorktableDefs == null)
                {
                    cachedWorktableDefs = DefDatabase<ThingDef>.AllDefsListForReading
                        .Where(d => d?.thingClass != null
                            && typeof(Building_WorkTable).IsAssignableFrom(d.thingClass)
                            && !typeof(Building_TMGolemBase).IsAssignableFrom(d.thingClass)
                            && !typeof(Building_TMMagicCircleBase).IsAssignableFrom(d.thingClass))
                        .ToList();
                }
                return cachedWorktableDefs;
            }
        }

        public static int CountAvailableOnMap(Map map, ThingFilter filter)
        {
            if (map?.listerThings == null || filter == null) return 0;
            int total = 0;
            foreach (ThingDef allowed in filter.AllowedThingDefs)
            {
                if (allowed == null) continue;
                List<Thing> things = map.listerThings.ThingsOfDef(allowed);
                if (things == null) continue;
                for (int i = 0; i < things.Count; i++)
                {
                    Thing t = things[i];
                    if (t == null || t.Destroyed || !t.Spawned || t.def == null) continue;
                    if (t.Position.IsValid && map.fogGrid != null && t.Position.Fogged(map)) continue;
                    if ((t as ThingWithComps)?.GetComp<CompForbiddable>()?.Forbidden == true) continue;
                    bool matchesFilter = filter.AllowedThingDefs.Contains(t.def)
                        || ((t.def.useHitPoints && t.HitPoints <= 0) ? filter.Allows(t.def) : filter.Allows(t));
                    if (!matchesFilter) continue;
                    total += Mathf.Max(1, t.stackCount);
                }
            }
            total += DLC.TM_MapStorageBridge.CountStoredInContainers(map, null, filter);
            return total;
        }

        public static int CountQueuedUpgradeBills(Building_TMGolemBase workstation, TM_GolemUpgradeDef upgradeDef)
        {
            if (workstation?.BillStack == null || upgradeDef?.recipe == null) return 0;
            int count = 0;
            foreach (Bill b in workstation.BillStack)
            {
                if (b == null || b.DeletedOrDereferenced || b.recipe != upgradeDef.recipe) continue;
                if (b is Bill_Production bp)
                {
                    if (bp.repeatMode == BillRepeatModeDefOf.RepeatCount)
                        count += Mathf.Max(0, bp.repeatCount);
                    else
                        count += 1;
                }
                else
                {
                    count += 1;
                }
            }
            return count;
        }

        public static int CountQueuedProductionOnMap(Map map, ThingFilter filter, out Building_WorkTable firstQueuedTable)
        {
            firstQueuedTable = null;
            if (map?.listerBuildings?.allBuildingsColonist == null || filter == null) return 0;
            int total = 0;
            List<Building> buildings = map.listerBuildings.allBuildingsColonist;
            for (int i = 0; i < buildings.Count; i++)
            {
                if (!(buildings[i] is Building_WorkTable table) || table is Building_TMGolemBase || table.BillStack == null)
                    continue;
                total += CountQueuedProductionOnTable(table, filter, out bool matched);
                if (matched && firstQueuedTable == null)
                    firstQueuedTable = table;
            }
            return total;
        }

        public static int CountQueuedProductionOnTable(Building_WorkTable table, ThingFilter filter, out bool matched)
        {
            matched = false;
            if (table?.BillStack == null || filter == null) return 0;
            int total = 0;
            foreach (Bill bill in table.BillStack)
            {
                if (!(bill is Bill_Production bp) || bp.DeletedOrDereferenced || bp.suspended || bp.recipe == null)
                    continue;
                int perCraft = 0;
                if (bp.recipe.products != null && bp.recipe.products.Count > 0)
                {
                    for (int p = 0; p < bp.recipe.products.Count; p++)
                    {
                        ThingDefCountClass prod = bp.recipe.products[p];
                        if (prod?.thingDef != null && prod.count > 0
                            && (filter.Allows(prod.thingDef) || filter.AllowedThingDefs.Contains(prod.thingDef)))
                            perCraft += prod.count;
                    }
                }
                else if (TryGetSpecialButcheryTimberYield(bp.recipe, filter, bp.ingredientFilter, out _, out int specialYield))
                {
                    perCraft = specialYield;
                }
                if (perCraft <= 0) continue;
                matched = true;
                if (bp.repeatMode == BillRepeatModeDefOf.RepeatCount)
                    total += Mathf.Max(0, bp.repeatCount) * perCraft;
                else if (bp.repeatMode == BillRepeatModeDefOf.TargetCount)
                    total += Mathf.Max(perCraft, bp.targetCount);
                else
                    total += perCraft;
            }
            return total;
        }

        public static List<GolemIngredientOrderPlan> BuildIngredientPlans(Building_TMGolemBase workstation, RecipeDef upgradeRecipe)
        {
            Map map = workstation?.MapHeld ?? (workstation?.GolemPawn?.MapHeld);
            IntVec3 refPos = workstation != null && workstation.Spawned
                ? workstation.Position
                : (workstation?.GolemPawn != null && workstation.GolemPawn.Spawned ? workstation.GolemPawn.Position : IntVec3.Invalid);
            return BuildIngredientPlans(map, upgradeRecipe, refPos);
        }

        public static List<GolemIngredientOrderPlan> BuildIngredientPlans(Map map, RecipeDef upgradeRecipe, IntVec3 referencePos = default)
        {
            var results = new List<GolemIngredientOrderPlan>();
            if (upgradeRecipe?.ingredients == null) return results;

            for (int i = 0; i < upgradeRecipe.ingredients.Count; i++)
            {
                IngredientCount ing = upgradeRecipe.ingredients[i];
                if (ing?.filter == null) continue;

                ThingDef rep = ing.IsFixedIngredient
                    ? ing.FixedIngredient
                    : PreferCraftableRepresentative(ing.filter);
                int required = Mathf.Max(1, Mathf.CeilToInt(ing.GetBaseCount()));
                int available = map != null ? CountAvailableOnMap(map, ing.filter) : 0;
                int missing = Mathf.Max(0, required - available);
                int queued = map != null ? CountQueuedProductionOnMap(map, ing.filter, out Building_WorkTable queuedTable) : 0;
                Building_WorkTable qTable = map != null ? FindFirstQueuedTable(map, ing.filter) : null;

                var plan = new GolemIngredientOrderPlan
                {
                    Ingredient = ing,
                    RepresentativeThing = rep,
                    RequiredCount = required,
                    AvailableCount = available,
                    MissingCount = missing,
                    QueuedCount = queued,
                    QueuedWorktable = qTable
                };

                ResolveBestProducer(map, referencePos, ing, upgradeRecipe, plan);
                results.Add(plan);
            }
            return results;
        }

        private static Building_WorkTable FindFirstQueuedTable(Map map, ThingFilter filter)
        {
            CountQueuedProductionOnMap(map, filter, out Building_WorkTable first);
            return first;
        }

        private static ThingDef PreferCraftableRepresentative(ThingFilter filter)
        {
            ThingDef fallback = null;
            foreach (ThingDef td in filter.AllowedThingDefs)
            {
                if (td == null) continue;
                if (fallback == null) fallback = td;
                if (td.defName == "TM_Arcalleum" || td.defName == "TM_Manaweave" || td.defName.StartsWith("Blocks"))
                    return td;
            }
            return fallback;
        }

        public static RecipeDef FindBestProducerRecipe(
            IngredientCount ing,
            out ThingDef preferredBenchDef,
            out ResearchProjectDef missingResearch)
        {
            preferredBenchDef = null;
            missingResearch = null;
            if (ing?.filter == null) return null;

            var plan = new GolemIngredientOrderPlan { Ingredient = ing, MissingCount = Mathf.Max(1, Mathf.CeilToInt(ing.GetBaseCount())) };
            ResolveBestProducer(null, IntVec3.Invalid, ing, null, plan);
            preferredBenchDef = plan.RequiredWorktableDef;
            missingResearch = plan.MissingResearch;
            return plan.ProducerRecipe;
        }

        private static void ResolveBestProducer(
            Map map,
            IntVec3 referencePos,
            IngredientCount ing,
            RecipeDef excludeRecipe,
            GolemIngredientOrderPlan plan)
        {
            List<RecipeDef> allRecipes = DefDatabase<RecipeDef>.AllDefsListForReading;
            List<Building_WorkTable> mapTables = map?.listerBuildings?.allBuildingsColonist?
                .OfType<Building_WorkTable>()
                .Where(t => !(t is Building_TMGolemBase) && !(t is Building_TMMagicCircleBase) && t.Spawned)
                .ToList();

            RecipeDef bestReadyWithTable = null;
            Building_WorkTable bestTable = null;
            float bestTableScore = float.MinValue;

            RecipeDef bestReadyNoTable = null;
            ThingDef bestBenchDefNoTable = null;
            int bestNoTablePriority = int.MinValue;

            RecipeDef bestLockedRecipe = null;
            ResearchProjectDef bestLockedResearch = null;
            ThingDef bestLockedBenchDef = null;

            for (int rIdx = 0; rIdx < allRecipes.Count; rIdx++)
            {
                RecipeDef r = allRecipes[rIdx];
                if (!IsValidComponentProducerRecipe(r, ing.filter, excludeRecipe, out ThingDef producedDef, out int productCount))
                    continue;

                ResearchProjectDef unmet = GetFirstUnmetResearch(r);
                ThingDef benchDef = FindPrimaryBenchDefForRecipe(r);
                if (benchDef == null) continue;

                if (unmet == null)
                {
                    if (mapTables != null && mapTables.Count > 0)
                    {
                        for (int tIdx = 0; tIdx < mapTables.Count; tIdx++)
                        {
                            Building_WorkTable candidate = mapTables[tIdx];
                            if (!WorktableSupportsRecipe(candidate.def, r)) continue;
                            float score = ScoreBenchDef(candidate.def) * 100f;
                            // Prefer x1 exact-unit recipes over bulk x4 unless missing >= 4
                            if (productCount > 1 && plan.MissingCount < productCount)
                                score -= 35f;
                            else if (productCount > 1 && plan.MissingCount >= productCount)
                                score += 10f;
                            if (referencePos.IsValid)
                                score -= candidate.Position.DistanceTo(referencePos) * 0.25f;
                            if (score > bestTableScore)
                            {
                                bestTableScore = score;
                                bestReadyWithTable = r;
                                bestTable = candidate;
                                plan.RepresentativeThing = producedDef;
                            }
                        }
                    }

                    int benchPrio = ScoreBenchDef(benchDef) - (productCount > 1 && plan.MissingCount < productCount ? 5 : 0);
                    if (benchPrio > bestNoTablePriority)
                    {
                        bestNoTablePriority = benchPrio;
                        bestReadyNoTable = r;
                        bestBenchDefNoTable = benchDef;
                    }
                }
                else if (bestLockedRecipe == null)
                {
                    bestLockedRecipe = r;
                    bestLockedResearch = unmet;
                    bestLockedBenchDef = benchDef;
                }
            }

            if (bestReadyWithTable != null)
            {
                plan.ProducerRecipe = bestReadyWithTable;
                plan.TargetWorktable = bestTable;
                plan.RequiredWorktableDef = bestTable.def;
                plan.MissingResearch = null;
            }
            else if (bestReadyNoTable != null)
            {
                plan.ProducerRecipe = bestReadyNoTable;
                plan.TargetWorktable = null;
                plan.RequiredWorktableDef = bestBenchDefNoTable;
                plan.MissingResearch = null;
            }
            else if (bestLockedRecipe != null)
            {
                plan.ProducerRecipe = bestLockedRecipe;
                plan.TargetWorktable = null;
                plan.RequiredWorktableDef = bestLockedBenchDef;
                plan.MissingResearch = bestLockedResearch;
            }
        }

        private static bool TryGetSpecialButcheryTimberYield(
            RecipeDef r,
            ThingFilter targetFilter,
            ThingFilter billInputFilter,
            out ThingDef producedDef,
            out int productCount)
        {
            producedDef = null;
            productCount = 0;
            if (r?.specialProducts == null || !r.specialProducts.Contains(SpecialProductType.Butchery))
                return false;
            if (r.ingredients == null || r.ingredients.Count == 0)
                return false;

            IngredientCount firstIng = r.ingredients[0];
            ThingFilter sourceFilter = billInputFilter ?? firstIng?.filter ?? r.fixedIngredientFilter;
            if (sourceFilter == null)
                return false;

            int inputMult = Mathf.Max(1, Mathf.RoundToInt(firstIng?.GetBaseCount() ?? 1f));
            foreach (ThingDef inputDef in sourceFilter.AllowedThingDefs)
            {
                if (inputDef == null || inputDef.IsCorpse || inputDef.butcherProducts == null)
                    continue;
                for (int i = 0; i < inputDef.butcherProducts.Count; i++)
                {
                    ThingDefCountClass bp = inputDef.butcherProducts[i];
                    if (bp?.thingDef == null || bp.count <= 0)
                        continue;
                    if (targetFilter == null || targetFilter.Allows(bp.thingDef) || targetFilter.AllowedThingDefs.Contains(bp.thingDef))
                    {
                        producedDef = bp.thingDef;
                        productCount = bp.count * inputMult;
                        return true;
                    }
                }
            }
            return false;
        }

        private static bool IsValidComponentProducerRecipe(
            RecipeDef r,
            ThingFilter targetFilter,
            RecipeDef excludeRecipe,
            out ThingDef producedDef,
            out int productCount)
        {
            producedDef = null;
            productCount = 0;
            if (r == null || r == excludeRecipe || targetFilter == null)
                return false;
            if (r.defName == "ArcaneForge_Replication"
                || (r.workerClass != null && typeof(Recipe_Surgery).IsAssignableFrom(r.workerClass))
                || r.addsHediff != null || r.removesHediff != null)
                return false;
            if (r.defName.IndexOf("Butcher", StringComparison.OrdinalIgnoreCase) >= 0
                || r.defName.IndexOf("Smash", StringComparison.OrdinalIgnoreCase) >= 0
                || r.defName.IndexOf("SmeltWeapon", StringComparison.OrdinalIgnoreCase) >= 0
                || r.defName.IndexOf("Destroy", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;

            if (r.products != null && r.products.Count > 0)
            {
                for (int i = 0; i < r.products.Count; i++)
                {
                    ThingDefCountClass prod = r.products[i];
                    if (prod?.thingDef != null && prod.count > 0
                        && (targetFilter.Allows(prod.thingDef) || targetFilter.AllowedThingDefs.Contains(prod.thingDef)))
                    {
                        producedDef = prod.thingDef;
                        productCount = prod.count;
                        return true;
                    }
                }
                return false;
            }

            return TryGetSpecialButcheryTimberYield(r, targetFilter, null, out producedDef, out productCount);
        }

        private static ResearchProjectDef GetFirstUnmetResearch(RecipeDef r)
        {
            if (Current.Game?.researchManager == null)
            {
                if (r.researchPrerequisite != null) return r.researchPrerequisite;
                if (r.researchPrerequisites != null)
                {
                    for (int i = 0; i < r.researchPrerequisites.Count; i++)
                    {
                        if (r.researchPrerequisites[i] != null) return r.researchPrerequisites[i];
                    }
                }
                return null;
            }
            if (r.researchPrerequisite != null && !r.researchPrerequisite.IsFinished)
                return r.researchPrerequisite;
            if (r.researchPrerequisites != null)
            {
                for (int i = 0; i < r.researchPrerequisites.Count; i++)
                {
                    ResearchProjectDef rp = r.researchPrerequisites[i];
                    if (rp != null && !rp.IsFinished) return rp;
                }
            }
            return null;
        }

        private static bool WorktableSupportsRecipe(ThingDef benchDef, RecipeDef recipe)
        {
            if (benchDef == null || recipe == null) return false;
            if (recipe.recipeUsers != null && recipe.recipeUsers.Contains(benchDef))
                return true;
            if (benchDef.recipes != null && benchDef.recipes.Contains(recipe))
                return true;
            try
            {
                List<RecipeDef> all = benchDef.AllRecipes;
                return all != null && all.Contains(recipe);
            }
            catch
            {
                return false;
            }
        }

        private static ThingDef FindPrimaryBenchDefForRecipe(RecipeDef recipe)
        {
            ThingDef best = null;
            int bestScore = int.MinValue;

            if (recipe.recipeUsers != null)
            {
                for (int i = 0; i < recipe.recipeUsers.Count; i++)
                {
                    ThingDef td = recipe.recipeUsers[i];
                    if (td?.thingClass == null || !typeof(Building_WorkTable).IsAssignableFrom(td.thingClass)) continue;
                    if (typeof(Building_TMGolemBase).IsAssignableFrom(td.thingClass)
                        || typeof(Building_TMMagicCircleBase).IsAssignableFrom(td.thingClass)) continue;
                    int sc = ScoreBenchDef(td);
                    if (sc > bestScore) { bestScore = sc; best = td; }
                }
            }

            List<ThingDef> benches = AllWorktableDefs;
            for (int i = 0; i < benches.Count; i++)
            {
                ThingDef td = benches[i];
                if (td.recipes != null && td.recipes.Contains(recipe))
                {
                    int sc = ScoreBenchDef(td);
                    if (sc > bestScore) { bestScore = sc; best = td; }
                }
            }
            return best;
        }

        private static int ScoreBenchDef(ThingDef benchDef)
        {
            if (benchDef == null) return 0;
            switch (benchDef.defName)
            {
                case "TableArcaneForge": return 50;
                case "TableGemcutting": return 48;
                case "FabricationBench": return 45;
                case "TableMachining": return 44;
                case "ElectricSmithy": return 40;
                case "FueledSmithy": return 38;
                case "ElectricTailoringBench": return 36;
                case "HandTailoringBench": return 34;
                case "TableStonecutter": return 33;
                case "BiofuelRefinery": return 32;
                case "TableMagicPrinter": return 31;
                case "DrugLab": return 30;
                case "DankPyon_SawTable": return 29;
                case "DankPyon_Trestle": return 28;
                case "CraftingSpot": return 10;
                default: return 25;
            }
        }

        public static int QueueComponentOrder(Building_WorkTable worktable, RecipeDef producerRecipe, int itemsNeeded)
        {
            if (worktable?.BillStack == null || producerRecipe == null || itemsNeeded <= 0)
                return 0;
            if (GetFirstUnmetResearch(producerRecipe) != null)
                return 0;
            if (!WorktableSupportsRecipe(worktable.def, producerRecipe))
                return 0;

            int perCraft = 0;
            ThingDef primaryProduct = null;
            if (producerRecipe.products != null && producerRecipe.products.Count > 0)
            {
                for (int i = 0; i < producerRecipe.products.Count; i++)
                {
                    ThingDefCountClass prod = producerRecipe.products[i];
                    if (prod?.thingDef != null && prod.count > 0)
                    {
                        primaryProduct = prod.thingDef;
                        perCraft = prod.count;
                        break;
                    }
                }
            }
            else if (TryGetSpecialButcheryTimberYield(producerRecipe, null, null, out ThingDef specialProd, out int specialYield))
            {
                primaryProduct = specialProd;
                perCraft = specialYield;
            }
            if (perCraft <= 0 || primaryProduct == null) return 0;

            int alreadyQueued = CountQueuedForThingDef(worktable, primaryProduct);
            int netMissing = Mathf.Max(0, itemsNeeded - alreadyQueued);
            if (netMissing <= 0) return 0;

            int craftsToOrder = Mathf.Max(1, Mathf.CeilToInt((float)netMissing / perCraft));

            foreach (Bill existing in worktable.BillStack)
            {
                if (existing is Bill_Production bp
                    && !bp.DeletedOrDereferenced
                    && !bp.suspended
                    && bp.recipe == producerRecipe
                    && bp.repeatMode == BillRepeatModeDefOf.RepeatCount)
                {
                    bp.repeatCount += craftsToOrder;
                    return craftsToOrder * perCraft;
                }
            }

            Bill newBill = producerRecipe.MakeNewBill();
            if (newBill is Bill_Production newProd)
            {
                newProd.repeatMode = BillRepeatModeDefOf.RepeatCount;
                newProd.repeatCount = craftsToOrder;
            }
            worktable.BillStack.AddBill(newBill);
            return craftsToOrder * perCraft;
        }

        private static int CountQueuedForThingDef(Building_WorkTable fallbackTable, ThingDef productDef)
        {
            if (productDef == null) return 0;
            if (fallbackTable?.Map?.listerBuildings?.allBuildingsColonist != null)
            {
                int total = 0;
                List<Building> buildings = fallbackTable.Map.listerBuildings.allBuildingsColonist;
                for (int i = 0; i < buildings.Count; i++)
                {
                    if (buildings[i] is Building_WorkTable wt && !(wt is Building_TMGolemBase))
                        total += CountQueuedForThingDefOnTable(wt, productDef);
                }
                return total;
            }
            return CountQueuedForThingDefOnTable(fallbackTable, productDef);
        }

        private static int CountQueuedForThingDefOnTable(Building_WorkTable table, ThingDef productDef)
        {
            if (table?.BillStack == null || productDef == null) return 0;
            int total = 0;
            foreach (Bill bill in table.BillStack)
            {
                if (!(bill is Bill_Production bp) || bp.DeletedOrDereferenced || bp.suspended || bp.recipe == null)
                    continue;
                int perCraft = 0;
                if (bp.recipe.products != null && bp.recipe.products.Count > 0)
                {
                    for (int p = 0; p < bp.recipe.products.Count; p++)
                    {
                        ThingDefCountClass prod = bp.recipe.products[p];
                        if (prod?.thingDef == productDef && prod.count > 0)
                            perCraft += prod.count;
                    }
                }
                else
                {
                    ThingFilter singleFilter = new ThingFilter();
                    singleFilter.SetAllow(productDef, true);
                    if (TryGetSpecialButcheryTimberYield(bp.recipe, singleFilter, bp.ingredientFilter, out _, out int specialYield))
                        perCraft = specialYield;
                }
                if (perCraft <= 0) continue;
                if (bp.repeatMode == BillRepeatModeDefOf.RepeatCount)
                    total += Mathf.Max(0, bp.repeatCount) * perCraft;
                else if (bp.repeatMode == BillRepeatModeDefOf.TargetCount)
                    total += Mathf.Max(perCraft, bp.targetCount);
                else
                    total += perCraft;
            }
            return total;
        }

        public static bool IsUninstalledUpgradeSlot(BodyPartDef partDef, IList<TM_GolemUpgrade> upgrades)
        {
            if (partDef == null || upgrades == null)
                return false;

            bool requiresUpgrade = false;
            for (int i = 0; i < upgrades.Count; i++)
            {
                TM_GolemUpgrade gu = upgrades[i];
                if (gu?.golemUpgradeDef != null
                    && gu.golemUpgradeDef.bodypart == partDef
                    && gu.golemUpgradeDef.partRequiresUpgrade)
                {
                    requiresUpgrade = true;
                    if (gu.currentLevel > 0)
                        return false; // Upgrade was installed, so missing part is genuine battle damage.
                }
            }
            return requiresUpgrade;
        }

        public static bool HasRestorableMissingPart(Pawn golemPawn, IList<TM_GolemUpgrade> upgrades)
        {
            List<Hediff> hediffs = golemPawn?.health?.hediffSet?.hediffs;
            if (hediffs == null || hediffs.Count == 0)
                return false;

            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i] is Hediff_MissingPart mp && mp.Part != null && !IsUninstalledUpgradeSlot(mp.Part.def, upgrades))
                    return true;
            }
            return false;
        }

        public static float CalculateEffectiveGolemHealthSummary(
            Pawn golemPawn,
            IList<TM_GolemUpgrade> upgrades,
            out int restorableMissingPartCount)
        {
            restorableMissingPartCount = 0;
            if (golemPawn == null) return 1f;
            if (golemPawn.Dead) return 0f;

            HediffSet hs = golemPawn.health?.hediffSet;
            if (hs?.hediffs == null)
                return golemPawn.health?.summaryHealth?.SummaryHealthPercent ?? 1f;

            float num = 1f;
            List<Hediff> hediffs = hs.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff h = hediffs[i];
                if (h == null || h is Hediff_MissingPart) continue;
                float impact = Mathf.Min(h.SummaryHealthPercentImpact, 0.95f);
                if (impact > 0f)
                    num *= 1f - impact;
            }

            List<Hediff_MissingPart> missingAncestors = hs.GetMissingPartsCommonAncestors();
            if (missingAncestors != null)
            {
                for (int i = 0; i < missingAncestors.Count; i++)
                {
                    Hediff_MissingPart mp = missingAncestors[i];
                    if (mp == null || IsUninstalledUpgradeSlot(mp.Part?.def, upgrades))
                        continue;

                    restorableMissingPartCount++;
                    float impact = Mathf.Min(mp.SummaryHealthPercentImpact, 0.95f);
                    if (impact > 0f)
                        num *= 1f - impact;
                }
            }

            if (restorableMissingPartCount == 0 && HasRestorableMissingPart(golemPawn, upgrades))
                restorableMissingPartCount = 1;

            return Mathf.Clamp(num, 0.05f, 1f);
        }

        public static bool CanQueueUpgrade(Building_TMGolemBase workstation, TM_GolemUpgrade upgrade, out string failReason, Pawn explicitGolemPawn = null)
        {
            failReason = null;
            if (workstation?.BillStack == null || upgrade?.golemUpgradeDef == null)
            {
                failReason = Tr("TM_GolemGrimoire_NoWorkstation", "Dormant workstation unavailable");
                return false;
            }
            RecipeDef rec = upgrade.golemUpgradeDef.recipe;
            if (rec == null)
            {
                failReason = Tr("TM_GolemGrimoire_NoRecipe", "No direct upgrade recipe");
                return false;
            }
            ResearchProjectDef unmet = GetFirstUnmetResearch(rec);
            if (unmet != null)
            {
                failReason = Tr("TM_GolemGrimoire_NeedsResearch", "Requires research: {0}", unmet.LabelCap);
                return false;
            }
            if (upgrade.golemUpgradeDef.maxLevel == 0
                && upgrade.golemUpgradeDef.workstationEffects != null
                && upgrade.golemUpgradeDef.workstationEffects.Any(e => e is GolemWorkstationEffect_RestorePart))
            {
                Pawn checkPawn = explicitGolemPawn ?? workstation.GolemPawn;
                IList<TM_GolemUpgrade> checkUpgrades = (checkPawn as TMPawnGolem)?.Golem?.Upgrades ?? workstation.Upgrades;
                if (checkPawn != null && !HasRestorableMissingPart(checkPawn, checkUpgrades))
                {
                    failReason = Tr("TM_GolemGrimoire_NoMissingParts", "No missing structural parts to restore");
                    return false;
                }
            }
            int queued = CountQueuedUpgradeBills(workstation, upgrade.golemUpgradeDef);
            if (upgrade.golemUpgradeDef.maxLevel > 0 && (upgrade.currentLevel + queued) >= upgrade.golemUpgradeDef.maxLevel)
            {
                failReason = queued > 0
                    ? Tr("TM_GolemGrimoire_AlreadyQueuedMax", "Max level already queued")
                    : Tr("TM_GolemGrimoire_MaxLevelReached", "Maximum upgrade level reached");
                return false;
            }
            return true;
        }

        public static bool QueueGolemUpgradeBill(Building_TMGolemBase workstation, TM_GolemUpgradeDef upgradeDef)
        {
            if (workstation?.BillStack == null || upgradeDef?.recipe == null) return false;
            TM_GolemUpgrade upgrade = workstation.Upgrades?.FirstOrDefault(u => u?.golemUpgradeDef == upgradeDef);
            if (upgrade == null) return false;
            if (!CanQueueUpgrade(workstation, upgrade, out _)) return false;

            Bill newBill = upgradeDef.recipe.MakeNewBill();
            if (newBill is Bill_Production bp)
            {
                bp.repeatMode = BillRepeatModeDefOf.RepeatCount;
                bp.repeatCount = 1;
            }
            workstation.BillStack.AddBill(newBill);

            // Prioritize upgrade bills ahead of repeatable non-upgrade production bills.
            int idx = workstation.BillStack.IndexOf(newBill);
            int targetIdx = 0;
            for (int i = 0; i < workstation.BillStack.Count; i++)
            {
                Bill b = workstation.BillStack[i];
                if (b != null && b != newBill && workstation.IsUpgradeOrRepairRecipe(b.recipe))
                    targetIdx = i + 1;
            }
            if (idx > targetIdx)
            {
                workstation.BillStack.Reorder(newBill, targetIdx - idx);
            }
            return true;
        }

        public static int OrderAllMissingAndQueueUpgrade(Building_TMGolemBase workstation, TM_GolemUpgradeDef upgradeDef, out bool upgradeQueued)
        {
            upgradeQueued = false;
            if (workstation == null || upgradeDef?.recipe == null) return 0;

            List<GolemIngredientOrderPlan> plans = BuildIngredientPlans(workstation, upgradeDef.recipe);
            int orderedItems = 0;
            for (int i = 0; i < plans.Count; i++)
            {
                GolemIngredientOrderPlan plan = plans[i];
                if (plan.CanOrderNow)
                {
                    orderedItems += QueueComponentOrder(plan.TargetWorktable, plan.ProducerRecipe, plan.MissingCount);
                }
            }
            upgradeQueued = QueueGolemUpgradeBill(workstation, upgradeDef);
            return orderedItems;
        }
    }

    [StaticConstructorOnStartup]
    public static class GolemRecipeIngredientHarmonizer
    {
        static GolemRecipeIngredientHarmonizer()
        {
            SynchronizeAll();
        }

        public static void SynchronizeAll()
        {
            try
            {
                DeduplicateSharedWoodComps();
                SynchronizeAllRWoMRecipes();
            }
            catch (Exception ex)
            {
                Log.Warning("[RWoM] GolemRecipeIngredientHarmonizer failed: " + ex);
            }
        }

        public static List<ThingDef> CollectProcessedWoodAndPlankDefs()
        {
            var result = new List<ThingDef>();
            ThingDef woodLog = ThingDefOf.WoodLog ?? DefDatabase<ThingDef>.GetNamedSilentFail("WoodLog");
            if (woodLog != null)
                result.Add(woodLog);

            ThingCategoryDef moPlankCat = DefDatabase<ThingCategoryDef>.GetNamedSilentFail("DankPyon_Wood");
            ThingCategoryDef moRawWoodCat = DefDatabase<ThingCategoryDef>.GetNamedSilentFail("DankPyon_RawWood");
            StuffCategoryDef woodyCat = StuffCategoryDefOf.Woody ?? DefDatabase<StuffCategoryDef>.GetNamedSilentFail("Woody");

            List<ThingDef> allDefs = DefDatabase<ThingDef>.AllDefsListForReading;
            if (allDefs == null) return result;

            for (int i = 0; i < allDefs.Count; i++)
            {
                ThingDef td = allDefs[i];
                if (td == null || td.category != ThingCategory.Item || result.Contains(td))
                    continue;

                bool inMoPlanks = moPlankCat != null && td.thingCategories != null && td.thingCategories.Contains(moPlankCat);
                bool hasWoodyStuff = woodyCat != null && td.stuffProps?.categories != null && td.stuffProps.categories.Contains(woodyCat);
                bool isMoRawLogOnly = moRawWoodCat != null
                    && td.thingCategories != null
                    && td.thingCategories.Contains(moRawWoodCat)
                    && !hasWoodyStuff
                    && !inMoPlanks;

                if (!isMoRawLogOnly && (inMoPlanks || hasWoodyStuff))
                {
                    result.Add(td);
                }
            }
            return result;
        }

        public static bool IsRWoMManagedRecipe(RecipeDef r)
        {
            if (r == null) return false;
            string pkg = r.modContentPack?.PackageIdPlayerFacing;
            if (!string.IsNullOrEmpty(pkg)
                && (pkg.StartsWith("torann.", StringComparison.OrdinalIgnoreCase)
                    || pkg.StartsWith("rwom.", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
            if (!string.IsNullOrEmpty(r.defName)
                && (r.defName.StartsWith("TM_", StringComparison.Ordinal)
                    || r.defName.StartsWith("ArcaneForge_", StringComparison.Ordinal)
                    || r.defName.StartsWith("Make_TM_", StringComparison.Ordinal)))
            {
                return true;
            }
            if (r.recipeUsers != null)
            {
                for (int i = 0; i < r.recipeUsers.Count; i++)
                {
                    ThingDef u = r.recipeUsers[i];
                    if (u == null) continue;
                    if ((!string.IsNullOrEmpty(u.defName) && (u.defName.StartsWith("TM_", StringComparison.Ordinal) || u.defName == "TableArcaneForge"))
                        || (u.thingClass != null && typeof(Building_TMGolemBase).IsAssignableFrom(u.thingClass)))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        public static int SynchronizeAllRWoMRecipes()
        {
            List<RecipeDef> allRecipes = DefDatabase<RecipeDef>.AllDefsListForReading;
            if (allRecipes == null || allRecipes.Count == 0) return 0;

            ThingDef woodLog = ThingDefOf.WoodLog ?? DefDatabase<ThingDef>.GetNamedSilentFail("WoodLog");
            List<ThingDef> woodPlankDefs = CollectProcessedWoodAndPlankDefs();
            int updatedCount = 0;

            for (int i = 0; i < allRecipes.Count; i++)
            {
                RecipeDef r = allRecipes[i];
                if (!IsRWoMManagedRecipe(r)) continue;
                if (SynchronizeRecipe(r, woodPlankDefs, woodLog))
                    updatedCount++;
            }
            return updatedCount;
        }

        private static void SafeSetAllow(ThingFilter filter, ThingDef def)
        {
            if (filter == null || def == null) return;
            if (def.virtualDefs == null)
                def.virtualDefs = new List<ThingDef>();
            filter.SetAllow(def, true);
        }

        public static bool SynchronizeRecipe(RecipeDef r, IList<ThingDef> woodPlankDefs, ThingDef woodLog = null)
        {
            if (r?.ingredients == null || r.ingredients.Count == 0)
                return false;

            if (woodLog == null)
                woodLog = ThingDefOf.WoodLog ?? DefDatabase<ThingDef>.GetNamedSilentFail("WoodLog");

            bool changed = false;
            if (r.fixedIngredientFilter == null)
            {
                r.fixedIngredientFilter = new ThingFilter();
                changed = true;
            }

            bool defaultWasEmpty = r.defaultIngredientFilter == null || r.defaultIngredientFilter.AllowedDefCount == 0;
            if (r.defaultIngredientFilter == null)
            {
                r.defaultIngredientFilter = new ThingFilter();
                r.defaultIngredientFilter.CopyAllowancesFrom(r.fixedIngredientFilter);
                changed = true;
            }

            for (int i = 0; i < r.ingredients.Count; i++)
            {
                IngredientCount ing = r.ingredients[i];
                if (ing?.filter == null) continue;

                if (woodLog != null
                    && woodPlankDefs != null
                    && (ing.filter.Allows(woodLog) || ing.filter.AllowedThingDefs.Contains(woodLog)))
                {
                    for (int w = 0; w < woodPlankDefs.Count; w++)
                    {
                        ThingDef plank = woodPlankDefs[w];
                        if (plank != null && !ing.filter.Allows(plank))
                        {
                            SafeSetAllow(ing.filter, plank);
                            changed = true;
                        }
                    }
                }

                List<ThingDef> allowedInSlot = ing.filter.AllowedThingDefs.ToList();
                if (allowedInSlot.Count > 1 || !ing.IsFixedIngredient || r.fixedIngredientFilter.AllowedDefCount > 0)
                {
                    for (int a = 0; a < allowedInSlot.Count; a++)
                    {
                        ThingDef allowed = allowedInSlot[a];
                        if (allowed == null) continue;
                        if (!r.fixedIngredientFilter.Allows(allowed))
                        {
                            SafeSetAllow(r.fixedIngredientFilter, allowed);
                            changed = true;
                        }
                        if (defaultWasEmpty || !r.defaultIngredientFilter.Allows(allowed))
                        {
                            SafeSetAllow(r.defaultIngredientFilter, allowed);
                            changed = true;
                        }
                    }
                }
            }
            return changed;
        }

        public static int DeduplicateSharedWoodComps()
        {
            List<ThingDef> allDefs = DefDatabase<ThingDef>.AllDefsListForReading;
            if (allDefs == null || allDefs.Count == 0) return 0;

            var seenLists = new HashSet<List<CompProperties>>();
            int repaired = 0;
            for (int i = 0; i < allDefs.Count; i++)
            {
                ThingDef td = allDefs[i];
                if (td == null || td.category != ThingCategory.Item || td.comps == null || td.comps.Count == 0)
                    continue;

                bool sharedRef = !seenLists.Add(td.comps);
                bool hasDupClass = HasDuplicateCompClass(td.comps);
                if (!sharedRef && !hasDupClass)
                    continue;

                var clean = new List<CompProperties>(td.comps.Count);
                var seenTypes = new HashSet<Type>();
                for (int c = 0; c < td.comps.Count; c++)
                {
                    CompProperties cp = td.comps[c];
                    if (cp == null) continue;
                    if (cp.compClass != null && !seenTypes.Add(cp.compClass))
                        continue;
                    clean.Add(cp);
                }
                td.comps = clean;
                seenLists.Add(clean);
                if (hasDupClass || sharedRef)
                    repaired++;
            }
            return repaired;
        }

        private static bool HasDuplicateCompClass(List<CompProperties> comps)
        {
            if (comps == null || comps.Count <= 1) return false;
            for (int i = 0; i < comps.Count; i++)
            {
                Type t = comps[i]?.compClass;
                if (t == null) continue;
                for (int j = i + 1; j < comps.Count; j++)
                {
                    if (comps[j]?.compClass == t)
                        return true;
                }
            }
            return false;
        }

        public static int RepairExistingWorkstationBills(BillStack billStack)
        {
            if (billStack == null) return 0;
            int repaired = 0;
            foreach (Bill bill in billStack)
            {
                if (!(bill is Bill_Production bp))
                    continue;
                bool isDeleted = bp.billStack?.billGiver != null && bp.DeletedOrDereferenced;
                if (isDeleted || bp.recipe?.ingredients == null || bp.ingredientFilter == null)
                    continue;

                RecipeDef rec = bp.recipe;
                if (rec.fixedIngredientFilter == null || rec.fixedIngredientFilter.AllowedDefCount == 0)
                    continue;

                bool modified = false;
                if (bp.ingredientFilter.AllowedDefCount == 0)
                {
                    bp.ingredientFilter.CopyAllowancesFrom(rec.fixedIngredientFilter);
                    modified = true;
                }
                else
                {
                    for (int i = 0; i < rec.ingredients.Count; i++)
                    {
                        IngredientCount ing = rec.ingredients[i];
                        if (ing?.filter == null || ing.IsFixedIngredient) continue;
                        bool anyAllowed = false;
                        foreach (ThingDef d in ing.filter.AllowedThingDefs)
                        {
                            if (d != null && bp.ingredientFilter.Allows(d))
                            {
                                anyAllowed = true;
                                break;
                            }
                        }
                        if (!anyAllowed)
                        {
                            foreach (ThingDef d in ing.filter.AllowedThingDefs)
                            {
                                if (d != null && rec.fixedIngredientFilter.Allows(d))
                                {
                                    SafeSetAllow(bp.ingredientFilter, d);
                                    modified = true;
                                }
                            }
                        }
                    }
                }
                if (modified)
                    repaired++;
            }
            return repaired;
        }
    }
}
