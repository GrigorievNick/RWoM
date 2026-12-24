using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace TorannMagic.Household
{
    public abstract class CompArcaneAppliance : ThingComp
    {
        protected abstract int WorkInterval { get; }
        protected abstract void Work(Map map);

        public override void CompTick()
        {
            if (!parent.IsHashIntervalTick(WorkInterval) || !parent.Spawned || parent.Faction != Faction.OfPlayer
                || !FlickUtility.WantsToBeOn(parent) || parent.IsBurning()) return;
            Work(parent.Map);
        }
    }

    public sealed class ArcaneApplianceSaveUpgrade : GameComponent
    {
        public ArcaneApplianceSaveUpgrade(Game game) { }

        public override void LoadedGame()
        {
            // A saved vanilla refuel job expects its target to still have a fuel comp.
            foreach (var map in Find.Maps)
            foreach (var pawn in map.mapPawns.AllPawnsSpawned)
            {
                pawn.jobs?.jobQueue.RemoveAll(pawn, ObsoleteRefuel);
                if (ObsoleteRefuel(pawn.CurJob))
                    pawn.jobs.EndCurrentJob(JobCondition.Incompletable, startNewJob: false);
            }
        }

        private static bool ObsoleteRefuel(Job job)
            => job != null && (job.def == JobDefOf.Refuel || job.def == JobDefOf.RefuelAtomic)
                && job.targetA.Thing?.TryGetComp<CompArcaneAppliance>() != null
                && job.targetA.Thing.TryGetComp<CompRefuelable>() == null;
    }

    public sealed class CompProperties_ArcaneStove : CompProperties
    {
        public CompProperties_ArcaneStove() => compClass = typeof(CompArcaneStove);
    }

    /// <summary>
    /// Autonomous enchanted stove: colonists load raw ingredients for the selected recipe
    /// directly into the stove's internal chamber (no hoppers required), and every 0.5 in-game
    /// hour (1250 ticks) it finishes one batch and ejects the product beside itself.
    /// </summary>
    public sealed class CompArcaneStove : CompArcaneAppliance, IThingHolder
    {
        public const int CycleTicks = 1250; // 30 in-game minutes
        public const int MaxBatchesBuffered = 4;
        public const string DefaultRecipeDefName = "CookMealSimple";

        private static readonly int[] TargetLimits = { 10, 20, 40, 80, 0 }; // 0 = unlimited
        private static readonly string[] BuiltinMealRecipes = { "CookMealSimple", "CookMealFine", "CookMealLavish" };

        private static int cachedRecipeDefCount = -1;
        private static readonly List<RecipeDef> cachedRecipes = new List<RecipeDef>();

        private ThingOwner<Thing> ingredientContainer;
        private string selectedRecipeDefName = DefaultRecipeDefName;
        private int mealLimit = 20;
        private int progressTicks;

        protected override int WorkInterval => 250;

        public ThingOwner<Thing> IngredientContainer => ingredientContainer ??= new ThingOwner<Thing>(this, oneStackOnly: false);
        public string SelectedRecipeDefName => string.IsNullOrEmpty(selectedRecipeDefName) ? DefaultRecipeDefName : selectedRecipeDefName;
        public int TargetLimit => mealLimit;
        public int ProgressTicks => progressTicks;
        public float Progress01 => Mathf.Clamp01(progressTicks / (float)CycleTicks);

        public IThingHolder ParentHolder => parent?.ParentHolder;

        public void GetChildHolders(List<IThingHolder> outChildren)
        {
            ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, GetDirectlyHeldThings());
        }

        public ThingOwner GetDirectlyHeldThings() => IngredientContainer;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Deep.Look(ref ingredientContainer, "ingredientContainer", this);
            Scribe_Values.Look(ref selectedRecipeDefName, "selectedRecipeDefName", DefaultRecipeDefName);
            Scribe_Values.Look(ref mealLimit, "mealLimit", 20);
            Scribe_Values.Look(ref progressTicks, "progressTicks", 0);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                ingredientContainer ??= new ThingOwner<Thing>(this, oneStackOnly: false);
                if (string.IsNullOrEmpty(selectedRecipeDefName))
                    selectedRecipeDefName = DefaultRecipeDefName;
                if (mealLimit < 0)
                    mealLimit = 20;
                progressTicks = Mathf.Clamp(progressTicks, 0, CycleTicks);
            }
        }

        public override void PostDestroy(DestroyMode mode, Map previousMap)
        {
            base.PostDestroy(mode, previousMap);
            if (previousMap != null && ingredientContainer != null && ingredientContainer.Count > 0)
            {
                ingredientContainer.TryDropAll(parent.Position, previousMap, ThingPlaceMode.Near);
            }
        }

        public static List<RecipeDef> GetAvailableRecipes()
        {
            int count = DefDatabase<RecipeDef>.DefCount;
            if (count == cachedRecipeDefCount && cachedRecipes.Count > 0)
                return cachedRecipes;

            cachedRecipeDefCount = count;
            cachedRecipes.Clear();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < BuiltinMealRecipes.Length; i++)
            {
                var r = DefDatabase<RecipeDef>.GetNamedSilentFail(BuiltinMealRecipes[i]);
                if (IsValidStoveRecipe(r) && seen.Add(r.defName))
                    cachedRecipes.Add(r);
            }

            List<RecipeDef> all = DefDatabase<RecipeDef>.AllDefsListForReading;
            for (int i = 0; i < all.Count; i++)
            {
                RecipeDef r = all[i];
                if (!IsValidStoveRecipe(r) || r.recipeUsers == null || !seen.Add(r.defName))
                    continue;
                for (int u = 0; u < r.recipeUsers.Count; u++)
                {
                    if (r.recipeUsers[u]?.defName == "TM_ArcaneStove")
                    {
                        cachedRecipes.Add(r);
                        break;
                    }
                }
            }

            return cachedRecipes;
        }

        public static bool IsValidStoveRecipe(RecipeDef recipe)
        {
            return recipe != null
                && recipe.ingredients != null && recipe.ingredients.Count > 0
                && recipe.products != null && recipe.products.Count > 0
                && recipe.products[0]?.thingDef != null;
        }

        public RecipeDef ResolveActiveRecipe()
        {
            RecipeDef r = DefDatabase<RecipeDef>.GetNamedSilentFail(SelectedRecipeDefName);
            if (IsValidStoveRecipe(r)) return r;
            r = DefDatabase<RecipeDef>.GetNamedSilentFail(DefaultRecipeDefName);
            return IsValidStoveRecipe(r) ? r : null;
        }

        public void SetRecipe(RecipeDef recipe, bool dropLoaded = true)
        {
            if (!IsValidStoveRecipe(recipe)) return;
            if (selectedRecipeDefName == recipe.defName) return;

            selectedRecipeDefName = recipe.defName;
            progressTicks = 0;
            if (dropLoaded && parent?.Map != null && IngredientContainer.Count > 0)
            {
                IngredientContainer.TryDropAll(parent.Position, parent.Map, ThingPlaceMode.Near);
            }
        }

        public void SetTargetLimit(int limit)
        {
            mealLimit = Math.Max(0, limit);
        }

        public void EjectAll()
        {
            if (parent?.Map != null && IngredientContainer.Count > 0)
            {
                IngredientContainer.TryDropAll(parent.Position, parent.Map, ThingPlaceMode.Near);
            }
            progressTicks = 0;
        }

        public static bool MatchesRecipeIngredient(RecipeDef recipe, IngredientCount req, Thing thing)
        {
            if (recipe == null || req == null || thing == null || thing.def.category != ThingCategory.Item)
                return false;
            if (req.filter != null && !req.filter.Allows(thing))
                return false;
            if (recipe.fixedIngredientFilter != null && !recipe.fixedIngredientFilter.Allows(thing))
                return false;
            // For meals/potions with defaultIngredientFilter, honor standard food/item rules.
            if (recipe.defaultIngredientFilter != null && !recipe.defaultIngredientFilter.Allows(thing))
                return false;
            return true;
        }

        public static float UnitValue(RecipeDef recipe, ThingDef thingDef)
        {
            if (recipe == null || thingDef == null) return 0f;
            float unit = recipe.IngredientValueGetter != null
                ? recipe.IngredientValueGetter.ValuePerUnitOf(thingDef)
                : 1f;
            return (unit > 0f && float.IsFinite(unit)) ? unit : 0f;
        }

        /// <summary>
        /// Allocates items in the container across all ingredient slots for <paramref name="batchCount"/> crafts
        /// without double-counting any single item unit across two overlapping filters.
        /// </summary>
        private bool TryAllocateIngredients(
            RecipeDef recipe,
            int batchCount,
            out List<(Thing stack, int count)> allocated,
            out float[] remainingBySlot)
        {
            allocated = new List<(Thing stack, int count)>();
            int slotCount = recipe.ingredients.Count;
            remainingBySlot = new float[slotCount];
            for (int s = 0; s < slotCount; s++)
            {
                remainingBySlot[s] = recipe.ingredients[s].GetBaseCount() * batchCount;
            }

            ThingOwner<Thing> box = IngredientContainer;
            if (box.Count == 0)
                return false;

            int[] availablePerStack = new int[box.Count];
            for (int i = 0; i < box.Count; i++)
            {
                availablePerStack[i] = box[i]?.stackCount ?? 0;
            }

            // Fill narrower slots first (slots with fewer allowed defs, e.g. specific TM_RawPomanaMash before FoodRaw).
            int[] order = new int[slotCount];
            for (int s = 0; s < slotCount; s++) order[s] = s;
            Array.Sort(order, (a, b) =>
            {
                int ca = recipe.ingredients[a].filter?.AllowedDefCount ?? int.MaxValue;
                int cb = recipe.ingredients[b].filter?.AllowedDefCount ?? int.MaxValue;
                return ca.CompareTo(cb);
            });

            for (int oi = 0; oi < slotCount; oi++)
            {
                int s = order[oi];
                IngredientCount req = recipe.ingredients[s];
                float rem = remainingBySlot[s];
                for (int i = 0; i < box.Count && rem > 0.00001f; i++)
                {
                    if (availablePerStack[i] <= 0) continue;
                    Thing stack = box[i];
                    if (!MatchesRecipeIngredient(recipe, req, stack)) continue;
                    float unit = UnitValue(recipe, stack.def);
                    if (unit <= 0f) continue;

                    int take = Mathf.Min(availablePerStack[i], Mathf.CeilToInt((rem - 0.00001f) / unit));
                    if (take <= 0) continue;

                    availablePerStack[i] -= take;
                    rem -= take * unit;
                    allocated.Add((stack, take));
                }
                remainingBySlot[s] = Mathf.Max(0f, rem);
            }

            for (int s = 0; s < slotCount; s++)
            {
                if (remainingBySlot[s] > 0.00001f)
                    return false;
            }
            return allocated.Count > 0;
        }

        public bool HasIngredientsForOneCraft(RecipeDef recipe)
        {
            if (recipe == null) return false;
            return TryAllocateIngredients(recipe, 1, out _, out _);
        }

        public bool NeedsIngredient(Map map, out RecipeDef recipe, out IngredientCount missingSlot, out float missingAmount, bool forced = false)
        {
            recipe = ResolveActiveRecipe();
            missingSlot = null;
            missingAmount = 0f;
            if (recipe == null || map == null) return false;
            if (recipe.researchPrerequisite != null && !recipe.researchPrerequisite.IsFinished)
                return false;

            // Don't haul more ingredients when the colony stock target is already met (unless unlimited).
            if (!forced && IsStockTargetReached(map, recipe))
                return false;

            TryAllocateIngredients(recipe, MaxBatchesBuffered, out _, out float[] remaining);
            for (int s = 0; s < remaining.Length; s++)
            {
                if (remaining[s] > 0.00001f)
                {
                    missingSlot = recipe.ingredients[s];
                    missingAmount = remaining[s];
                    return true;
                }
            }
            return false;
        }

        public int NeededCountForStack(Thing stack, RecipeDef recipe = null)
        {
            recipe ??= ResolveActiveRecipe();
            if (stack == null || recipe == null) return 0;
            float unit = UnitValue(recipe, stack.def);
            if (unit <= 0f) return 0;

            TryAllocateIngredients(recipe, MaxBatchesBuffered, out _, out float[] remaining);
            float maxNeed = 0f;
            for (int s = 0; s < recipe.ingredients.Count; s++)
            {
                if (remaining[s] <= 0.00001f) continue;
                if (!MatchesRecipeIngredient(recipe, recipe.ingredients[s], stack)) continue;
                if (remaining[s] > maxNeed)
                    maxNeed = remaining[s];
            }
            if (maxNeed <= 0.00001f) return 0;
            return Mathf.Min(stack.stackCount, Mathf.CeilToInt((maxNeed - 0.00001f) / unit));
        }

        public bool IsStockTargetReached(Map map, RecipeDef recipe)
        {
            if (mealLimit <= 0 || map == null || recipe?.products == null || recipe.products.Count == 0)
                return false;
            ThingDef productDef = recipe.products[0].thingDef;
            return productDef != null && ProductStock(map, productDef) >= mealLimit;
        }

        public static int ProductStock(Map map, ThingDef productDef)
        {
            if (map?.listerThings == null || productDef == null) return 0;
            List<Thing> items = map.listerThings.ThingsOfDef(productDef);
            int total = 0;
            for (int i = 0; i < items.Count; i++)
            {
                Thing t = items[i];
                if (t != null && !t.IsForbidden(Faction.OfPlayer))
                    total += t.stackCount;
            }
            return total;
        }

        public bool StepCooking(int ticks, Map map)
        {
            if (ticks <= 0 || map == null) return false;
            RecipeDef recipe = ResolveActiveRecipe();
            if (recipe == null)
            {
                progressTicks = 0;
                return false;
            }
            if (recipe.researchPrerequisite != null && !recipe.researchPrerequisite.IsFinished)
                return false;
            if (IsStockTargetReached(map, recipe))
                return false;

            if (!TryAllocateIngredients(recipe, 1, out List<(Thing stack, int count)> allocated, out _))
            {
                progressTicks = 0;
                return false;
            }

            progressTicks += ticks;
            if (progressTicks < CycleTicks)
            {
                // Visual simmering feedback in live play.
                if (parent != null && parent.Spawned && Rand.Chance(0.45f))
                {
                    FleckMaker.ThrowSmoke(parent.DrawPos + new Vector3(0f, 0f, 0.25f), map, 0.45f);
                }
                return false;
            }

            // Produce output first; only consume ingredients if at least one product spawns cleanly.
            var created = new List<Thing>(recipe.products.Count);
            for (int i = 0; i < recipe.products.Count; i++)
            {
                ThingDefCountClass prodDef = recipe.products[i];
                if (prodDef?.thingDef == null || prodDef.count <= 0) continue;
                Thing prod = ThingMaker.MakeThing(prodDef.thingDef);
                prod.stackCount = prodDef.count;
                CompIngredients ingComp = prod.TryGetComp<CompIngredients>();
                if (ingComp != null)
                {
                    for (int a = 0; a < allocated.Count; a++)
                        ingComp.RegisterIngredient(allocated[a].stack.def);
                }
                created.Add(prod);
            }

            if (created.Count == 0)
            {
                progressTicks = 0;
                return false;
            }

            IntVec3 dropPos = parent?.Position ?? IntVec3.Invalid;
            bool placedAny = false;
            for (int i = 0; i < created.Count; i++)
            {
                if (GenPlace.TryPlaceThing(created[i], dropPos, map, ThingPlaceMode.Near))
                    placedAny = true;
                else
                    created[i].Destroy();
            }

            if (!placedAny)
            {
                progressTicks = CycleTicks;
                return false;
            }

            // Atomically deduct the exact ingredients consumed for this completed batch.
            for (int i = 0; i < allocated.Count; i++)
            {
                Thing stack = allocated[i].stack;
                int count = allocated[i].count;
                if (stack == null || count <= 0) continue;
                if (count >= stack.stackCount)
                {
                    IngredientContainer.Remove(stack);
                    stack.Destroy();
                }
                else
                {
                    stack.SplitOff(count).Destroy();
                }
            }

            progressTicks = 0;
            if (parent != null && parent.Spawned)
                FleckMaker.ThrowMicroSparks(parent.DrawPos, map);
            return true;
        }

        protected override void Work(Map map)
        {
            StepCooking(WorkInterval, map);
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (parent.Faction != Faction.OfPlayer) yield break;

            RecipeDef active = ResolveActiveRecipe();
            ThingDef prodIconDef = active?.products?.FirstOrDefault()?.thingDef;

            yield return new Command_Action
            {
                defaultLabel = "TM_ArcaneStoveRecipe".Translate(active != null ? active.LabelCap.ToString() : "—"),
                defaultDesc = "TM_ArcaneStoveRecipeDesc".Translate(),
                icon = prodIconDef?.uiIcon ?? parent.def.uiIcon,
                action = () =>
                {
                    var options = new List<FloatMenuOption>();
                    var recipes = GetAvailableRecipes();
                    for (int i = 0; i < recipes.Count; i++)
                    {
                        RecipeDef r = recipes[i];
                        bool unlocked = r.researchPrerequisite == null || r.researchPrerequisite.IsFinished;
                        string label = unlocked
                            ? r.LabelCap.ToString()
                            : $"{r.LabelCap} ({r.researchPrerequisite.LabelCap})";
                        options.Add(unlocked
                            ? new FloatMenuOption(label, () => SetRecipe(r, dropLoaded: true))
                            : new FloatMenuOption(label, null));
                    }
                    Find.WindowStack.Add(new FloatMenu(options));
                }
            };

            string limitText = mealLimit > 0 ? mealLimit.ToString() : "∞";
            yield return new Command_Action
            {
                defaultLabel = "TM_ArcaneStoveMealLimit".Translate(limitText),
                defaultDesc = "TM_ArcaneStoveMealLimitDesc".Translate(),
                icon = parent.def.uiIcon,
                action = () =>
                {
                    var options = new List<FloatMenuOption>(TargetLimits.Length);
                    for (int i = 0; i < TargetLimits.Length; i++)
                    {
                        int lim = TargetLimits[i];
                        string txt = lim > 0
                            ? "TM_ArcaneStoveMealCount".Translate(lim).ToString()
                            : "TM_ArcaneStoveUnlimited".Translate().ToString();
                        options.Add(new FloatMenuOption(txt, () => SetTargetLimit(lim)));
                    }
                    Find.WindowStack.Add(new FloatMenu(options));
                }
            };

            if (IngredientContainer.Count > 0)
            {
                yield return new Command_Action
                {
                    defaultLabel = "TM_ArcaneStoveEject".Translate(),
                    defaultDesc = "TM_ArcaneStoveEjectDesc".Translate(),
                    icon = ContentFinder<Texture2D>.Get("UI/Buttons/Drop", false) ?? TexCommand.ForbidOff,
                    action = EjectAll
                };
            }
        }

        private string FormatMissingIngredients(RecipeDef recipe)
        {
            TryAllocateIngredients(recipe, 1, out _, out float[] remaining);
            var parts = new List<string>(recipe.ingredients.Count);
            for (int s = 0; s < recipe.ingredients.Count; s++)
            {
                float rem = remaining[s];
                if (rem <= 0.00001f) continue;

                IngredientCount req = recipe.ingredients[s];
                string label = null;
                float displayAmt = rem;
                if (req.filter != null && req.filter.AllowedDefCount == 1)
                {
                    ThingDef only = req.filter.AnyAllowedDef;
                    if (only != null)
                    {
                        label = only.label;
                        float unit = UnitValue(recipe, only);
                        if (unit > 0f && Mathf.Abs(unit - 1f) > 0.001f)
                            displayAmt = Mathf.CeilToInt((rem - 0.00001f) / unit);
                    }
                }
                if (string.IsNullOrEmpty(label))
                    label = !string.IsNullOrEmpty(req.filter?.Summary) ? req.filter.Summary : req.Summary;

                string amtStr = Mathf.Abs(displayAmt - Mathf.Round(displayAmt)) < 0.001f
                    ? Mathf.RoundToInt(displayAmt).ToString()
                    : displayAmt.ToString("0.##");
                parts.Add($"{amtStr}x {label}");
            }
            return parts.Count > 0 ? string.Join(", ", parts) : "—";
        }

        public override string CompInspectStringExtra()
        {
            if (!parent.Spawned) return null;
            RecipeDef active = ResolveActiveRecipe();
            if (active == null) return null;

            ThingDef prodDef = active.products[0].thingDef;
            int stock = ProductStock(parent.Map, prodDef);
            string limitText = mealLimit > 0 ? mealLimit.ToString() : "∞";

            var sb = new StringBuilder();
            sb.Append("TM_ArcaneStoveInspectHeader".Translate(active.LabelCap.ToString(), stock, limitText));

            if (IsStockTargetReached(parent.Map, active))
            {
                sb.AppendLine();
                sb.Append("TM_ArcaneStovePausedStock".Translate());
            }
            else if (HasIngredientsForOneCraft(active))
            {
                int pct = Mathf.RoundToInt(Progress01 * 100f);
                int remainingTicks = Math.Max(0, CycleTicks - progressTicks);
                sb.AppendLine();
                sb.Append("TM_ArcaneStoveProgress".Translate(pct, remainingTicks.ToStringTicksToPeriod()));
            }
            else
            {
                sb.AppendLine();
                sb.Append("TM_ArcaneStoveWaitingIngredients".Translate(FormatMissingIngredients(active)));
            }

            if (IngredientContainer.Count > 0)
            {
                sb.AppendLine();
                var parts = new List<string>(IngredientContainer.Count);
                for (int i = 0; i < IngredientContainer.Count; i++)
                {
                    Thing t = IngredientContainer[i];
                    if (t != null) parts.Add($"{t.stackCount}x {t.LabelNoCount}");
                }
                sb.Append("TM_ArcaneStoveLoaded".Translate(string.Join(", ", parts)));
            }

            return sb.ToString();
        }
    }

    /// <summary>
    /// Hauls raw ingredients matching the Arcane Stove's selected recipe into its internal chamber.
    /// </summary>
    public class WorkGiver_HaulToArcaneStove : WorkGiver_Scanner
    {
        public override PathEndMode PathEndMode => PathEndMode.ClosestTouch;
        public override Danger MaxPathDanger(Pawn pawn) => Danger.Deadly;

        private static int cachedThingDefCount = -1;
        private static ThingDef cachedStoveDef;
        private static int cachedJobDefCount = -1;
        private static JobDef cachedJobDef;

        private static ThingDef StoveDef()
        {
            int count = DefDatabase<ThingDef>.DefCount;
            if (count != cachedThingDefCount)
            {
                cachedThingDefCount = count;
                cachedStoveDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_ArcaneStove");
            }
            return cachedStoveDef;
        }

        private static JobDef HaulJobDef()
        {
            int count = DefDatabase<JobDef>.DefCount;
            if (count != cachedJobDefCount)
            {
                cachedJobDefCount = count;
                cachedJobDef = DefDatabase<JobDef>.GetNamedSilentFail("TM_HaulToArcaneStove");
            }
            return cachedJobDef;
        }

        public override bool ShouldSkip(Pawn pawn, bool forced = false)
        {
            if (pawn?.Map == null) return true;
            ThingDef def = StoveDef();
            return def == null || pawn.Map.listerThings.ThingsOfDef(def).Count == 0;
        }

        public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn)
        {
            if (pawn?.Map == null) return Enumerable.Empty<Thing>();
            ThingDef def = StoveDef();
            if (def == null) return Enumerable.Empty<Thing>();
            List<Thing> things = pawn.Map.listerThings.ThingsOfDef(def);
            var result = new List<Thing>(things.Count);
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i].Faction == pawn.Faction)
                    result.Add(things[i]);
            }
            return result;
        }

        public override bool HasJobOnThing(Pawn pawn, Thing thing, bool forced = false)
        {
            if (thing == null || thing.IsForbidden(pawn) || !pawn.CanReserve(thing, 1, -1, null, forced))
                return false;
            if (!FlickUtility.WantsToBeOn(thing) || thing.IsBurning())
                return false;

            CompArcaneStove stove = (thing as ThingWithComps)?.GetComp<CompArcaneStove>();
            if (stove == null || !stove.NeedsIngredient(pawn.Map, out RecipeDef recipe, out IngredientCount missing, out _, forced))
                return false;

            if (!pawn.CanReach(thing, PathEndMode.ClosestTouch, Danger.Deadly))
                return false;

            return FindBestIngredient(pawn, stove, recipe, missing) != null;
        }

        public override Job JobOnThing(Pawn pawn, Thing thing, bool forced = false)
        {
            CompArcaneStove stove = (thing as ThingWithComps)?.GetComp<CompArcaneStove>();
            if (stove == null || !stove.NeedsIngredient(pawn.Map, out RecipeDef recipe, out IngredientCount missing, out _, forced))
                return null;

            Thing stack = FindBestIngredient(pawn, stove, recipe, missing);
            if (stack == null) return null;

            int need = stove.NeededCountForStack(stack, recipe);
            if (need <= 0) return null;

            JobDef jDef = HaulJobDef();
            if (jDef == null) return null;

            Job job = JobMaker.MakeJob(jDef, stack, thing);
            job.count = need;
            return job;
        }

        private static Thing FindBestIngredient(Pawn pawn, CompArcaneStove stove, RecipeDef recipe, IngredientCount missing)
        {
            return GenClosest.ClosestThingReachable(
                stove.parent.Position,
                pawn.Map,
                ThingRequest.ForGroup(ThingRequestGroup.HaulableEver),
                PathEndMode.ClosestTouch,
                TraverseParms.For(pawn, Danger.Deadly),
                validator: t =>
                    !t.IsForbidden(pawn)
                    && CompArcaneStove.MatchesRecipeIngredient(recipe, missing, t)
                    && CompArcaneStove.UnitValue(recipe, t.def) > 0f
                    && pawn.CanReserve(t, 1, -1, null, false));
        }
    }

    public class JobDriver_HaulToArcaneStove : JobDriver
    {
        private const TargetIndex IngredientInd = TargetIndex.A;
        private const TargetIndex StoveInd = TargetIndex.B;

        private CompArcaneStove StoveComp => (TargetB.Thing as ThingWithComps)?.GetComp<CompArcaneStove>();

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed)
                && pawn.Reserve(job.targetB, job, 1, -1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedNullOrForbidden(IngredientInd);
            this.FailOnDestroyedNullOrForbidden(StoveInd);
            this.FailOnBurningImmobile(StoveInd);
            this.FailOn(() => StoveComp == null || !FlickUtility.WantsToBeOn(TargetB.Thing));

            yield return Toils_Goto.GotoThing(IngredientInd, PathEndMode.ClosestTouch);
            yield return Toils_Haul.StartCarryThing(IngredientInd, putRemainderInQueue: false, subtractNumTakenFromJobCount: true);
            yield return Toils_Goto.GotoThing(StoveInd, PathEndMode.ClosestTouch);

            Toil deposit = ToilMaker.MakeToil("DepositArcaneStoveIngredient");
            deposit.defaultCompleteMode = ToilCompleteMode.Instant;
            deposit.initAction = () =>
            {
                CompArcaneStove stove = StoveComp;
                Thing carried = pawn.carryTracker?.CarriedThing;
                if (stove == null || carried == null) return;

                int accept = stove.NeededCountForStack(carried);
                if (accept <= 0)
                {
                    // Recipe changed or buffer filled mid-haul; drop cleanly at the stove.
                    pawn.carryTracker.TryDropCarriedThing(TargetB.Thing.Position, ThingPlaceMode.Near, out _);
                    return;
                }

                int take = Math.Min(carried.stackCount, accept);
                pawn.carryTracker.innerContainer.TryTransferToContainer(carried, stove.IngredientContainer, take, out _, canMergeWithExistingStacks: true);
                if (pawn.carryTracker.CarriedThing != null)
                {
                    pawn.carryTracker.TryDropCarriedThing(TargetB.Thing.Position, ThingPlaceMode.Near, out _);
                }
            };
            yield return deposit;
        }
    }

    public sealed class CompProperties_EnchantedBroomStand : CompProperties
    {
        public CompProperties_EnchantedBroomStand() => compClass = typeof(CompEnchantedBroomStand);
    }

    public sealed class CompEnchantedBroomStand : CompArcaneAppliance
    {
        private const float Radius = 9f;
        private float lastSweepRealtime = -1f;

        protected override int WorkInterval => 180; // 3s at 1x speed, 1s at 3x speed

        [StaticConstructorOnStartup]
        private static class BroomAssets
        {
            private static bool floatingMatChecked;
            private static Material floatingBroomMat;

            public static Material FloatingBroomMaterial
            {
                get
                {
                    if (!floatingMatChecked)
                    {
                        floatingMatChecked = true;
                        Texture2D tex = ContentFinder<Texture2D>.Get("Items/ArcaneHousehold/EnchantedBroomFloating", reportFailure: false);
                        if (tex != null)
                            floatingBroomMat = MaterialPool.MatFrom(tex, ShaderDatabase.Transparent, Color.white);
                    }
                    return floatingBroomMat;
                }
            }
        }

        private static Material FloatingBroomMaterial => BroomAssets.FloatingBroomMaterial;

        public override void PostDrawExtraSelectionOverlays()
            => GenDraw.DrawRadiusRing(parent.Position, Radius);

        public override void PostDraw()
        {
            base.PostDraw();
            if (parent == null || !parent.Spawned) return;
            Material mat = FloatingBroomMaterial;
            if (mat == null) return;

            bool active = parent.Faction == Faction.OfPlayer && FlickUtility.WantsToBeOn(parent) && !parent.IsBurning();
            float t = Time.realtimeSinceStartup;
            float phase = (parent.thingIDNumber & 1023) * 0.37f;

            float bob = active ? Mathf.Sin(t * 2.3f + phase) * 0.055f : -0.05f;
            float swayX = active ? Mathf.Sin(t * 1.2f + phase * 1.3f) * 0.025f : 0f;
            float rockDeg = active ? Mathf.Sin(t * 1.7f + phase * 0.7f) * 5.5f : 0f;

            if (active && lastSweepRealtime > 0f)
            {
                float dt = t - lastSweepRealtime;
                if (dt >= 0f && dt < 0.65f)
                {
                    float k = 1f - dt / 0.65f;
                    float env = k * k;
                    rockDeg += Mathf.Sin(dt * 26f) * 14f * env;
                    bob += Mathf.Sin(dt * 10f) * 0.04f * env;
                }
            }

            Vector3 pos = parent.DrawPos;
            pos.x += swayX;
            pos.y = AltitudeLayer.BuildingOnTop.AltitudeFor() + 0.02f;
            pos.z += 0.36f + bob;

            Matrix4x4 matrix = Matrix4x4.TRS(pos, Quaternion.AngleAxis(rockDeg, Vector3.up), new Vector3(0.84f, 1f, 0.84f));
            Graphics.DrawMesh(MeshPool.plane10, matrix, mat, 0);
        }

        private bool CanSweepFilth(Map map, Room standRoom, Thing dirt)
        {
            if (dirt is not Filth filth || !filth.Spawned) return false;
            if (!map.areaManager.Home[filth.Position]) return false;
            if (!parent.Position.InHorDistOf(filth.Position, Radius)) return false;
            if (map.reservationManager.IsReserved(filth)) return false;
            if (standRoom != null && !standRoom.UsesOutdoorTemperature && filth.Position.GetRoom(map) == standRoom)
                return true;
            return GenSight.LineOfSight(parent.Position, filth.Position, map, skipFirstCell: true);
        }

        private Filth FindClosestSweepableFilth(Map map, out int totalInRange)
        {
            totalInRange = 0;
            List<Thing> homeFilth = map.listerFilthInHomeArea?.FilthInHomeArea;
            if (homeFilth == null || homeFilth.Count == 0) return null;

            Room standRoom = parent.Position.GetRoom(map);
            Filth best = null;
            int bestDistSq = int.MaxValue;
            for (int i = 0; i < homeFilth.Count; i++)
            {
                Thing t = homeFilth[i];
                if (!CanSweepFilth(map, standRoom, t)) continue;
                totalInRange++;
                int dSq = (t.Position - parent.Position).LengthHorizontalSquared;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = (Filth)t;
                }
            }
            return best;
        }

        protected override void Work(Map map)
        {
            Filth filth = FindClosestSweepableFilth(map, out _);
            if (filth == null) return;
            Vector3 position = filth.DrawPos;
            filth.Destroy(DestroyMode.Vanish);
            lastSweepRealtime = Time.realtimeSinceStartup;
            FleckMaker.ThrowDustPuff(position, map, 0.7f);
            FleckMaker.ThrowMicroSparks(parent.DrawPos + new Vector3(0f, 0f, 0.15f), map);
        }

        public override string CompInspectStringExtra()
        {
            if (!parent.Spawned || parent.Map == null) return null;
            FindClosestSweepableFilth(parent.Map, out int count);
            return "TM_EnchantedBroomStandStatus".Translate(count, Radius.ToString("0"));
        }
    }
}
