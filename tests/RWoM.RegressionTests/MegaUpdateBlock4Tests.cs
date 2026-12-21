using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using RimWorld;
using TorannMagic;
using TorannMagic.Golems;
using TorannMagic.Implants;
using TorannMagic.TMDefs;
using UnityEngine;
using Verse;

namespace RWoM.RegressionTests;

internal static class MegaUpdateBlock4Tests
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    public static IEnumerable<TestCase> Cases()
    {
        yield return new("MegaUpdateBlock4.GolemComponentOrderPlannerAndBillQueue", GolemComponentOrderPlannerAndBillQueue);
        yield return new("MegaUpdateBlock4.GolemGrimoireLayeredMiniViewAndToggleSync", GolemGrimoireLayeredMiniViewAndToggleSync);
        yield return new("MegaUpdateBlock4.MagicalImplantsDefsAndAttributePipeline", MagicalImplantsDefsAndAttributePipeline);
        yield return new("MegaUpdateBlock4.UniversalArcaneImplanterZeroSurgeryFusion", UniversalArcaneImplanterZeroSurgeryFusion);
        yield return new("MegaUpdateBlock4.MagicCirclePortalUXAnd7LanguageParity", MagicCirclePortalUXAnd7LanguageParity);
        yield return new("MegaUpdateBlock4.GolemancerRuneReworkUpgradeGuardAndCrystalOvercharge", GolemancerRuneReworkUpgradeGuardAndCrystalOvercharge);
    }

    private static bool SkipCheckForStateChange() => false;

    private sealed class HeadlessHealthGameScope : IDisposable
    {
        private readonly Game? oldGame;
        private readonly object harmony;
        private readonly string patchId = "rwom.block4.health." + Guid.NewGuid();
        public readonly Game Game;

        public HeadlessHealthGameScope(List<Map>? maps = null)
        {
            oldGame = Current.Game;
            Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            GrimoireProgressionTests.Set(Game, "tickManager", new TickManager());
            GrimoireProgressionTests.Set(Game, "uniqueIDsManager", new UniqueIDsManager());
            GrimoireProgressionTests.Set(Game, "maps", maps ?? new List<Map>());
            Current.Game = Game;

            var assembly = Assembly.Load("0Harmony");
            harmony = Activator.CreateInstance(assembly.GetType("HarmonyLib.Harmony")!, patchId)!;
            var hook = Activator.CreateInstance(
                assembly.GetType("HarmonyLib.HarmonyMethod")!,
                typeof(MegaUpdateBlock4Tests).GetMethod(nameof(SkipCheckForStateChange), Flags)!)!;
            harmony.GetType().GetMethod("Patch")!.Invoke(
                harmony,
                [typeof(Pawn_HealthTracker).GetMethod("CheckForStateChange")!, hook, null, null, null]);
        }

        public void Dispose()
        {
            harmony.GetType().GetMethod("UnpatchAll")!.Invoke(harmony, [patchId]);
            Current.Game = oldGame;
        }
    }

    private static ThingDef MakeThingDef(
        string defName,
        string? label = null,
        ThingCategory category = ThingCategory.Item,
        Type? thingClass = null,
        TechLevel techLevel = TechLevel.Medieval,
        int stackLimit = 1,
        float marketValue = 0f)
    {
        var existing = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
        if (existing != null)
        {
            existing.comps ??= new List<CompProperties>();
            existing.thingCategories ??= new List<ThingCategoryDef>();
            existing.recipes ??= new List<RecipeDef>();
            existing.statBases ??= new List<StatModifier>();
            if (thingClass != null && existing.thingClass == null)
                existing.thingClass = thingClass;
            if (marketValue > 0f)
            {
                StatDef mv = StatDefOf.MarketValue ?? EnsureStatDef("MarketValue", 1f);
                StatDefOf.MarketValue ??= mv;
                if (!existing.statBases.Any(s => s?.stat == mv))
                    existing.statBases.Add(new StatModifier { stat = mv, value = marketValue });
            }
            return existing;
        }

        var td = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        td.defName = defName;
        td.label = label ?? defName;
        td.category = category;
        td.thingClass = thingClass ?? typeof(ThingWithComps);
        td.techLevel = techLevel;
        td.stackLimit = stackLimit;
        td.destroyable = true;
        td.selectable = true;
        td.comps = new List<CompProperties>();
        td.thingCategories = new List<ThingCategoryDef>();
        td.recipes = new List<RecipeDef>();
        td.statBases = new List<StatModifier>();
        if (marketValue > 0f)
        {
            StatDef mv = StatDefOf.MarketValue ?? EnsureStatDef("MarketValue", 1f);
            StatDefOf.MarketValue ??= mv;
            td.statBases.Add(new StatModifier { stat = mv, value = marketValue });
        }
        DefDatabase<ThingDef>.Add(td);
        return td;
    }

    private static TM_GolemDef MakeGolemDef(string defName, List<TM_GolemUpgradeDef> upgrades, string? framePath = null)
    {
        var gd = (TM_GolemDef)RuntimeHelpers.GetUninitializedObject(typeof(TM_GolemDef));
        gd.defName = defName;
        gd.label = defName;
        gd.upgrades = upgrades;
        gd.golemFramePath = framePath;
        gd.needs = new List<NeedDef>();
        gd.hediffs = new List<HediffDef>();
        gd.golemWorkTypes = new List<TM_GolemDef.GolemWorkTypes>();
        return gd;
    }

    private static ThingCategoryDef EnsureThingCategory(string defName)
    {
        var existing = DefDatabase<ThingCategoryDef>.GetNamedSilentFail(defName);
        if (existing != null) return existing;
        var cat = (ThingCategoryDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingCategoryDef));
        cat.defName = defName;
        cat.label = defName;
        cat.childCategories = new List<ThingCategoryDef>();
        cat.childThingDefs = new List<ThingDef>();
        cat.childSpecialFilters = new List<SpecialThingFilterDef>();
        GrimoireProgressionTests.Set(cat, "allChildThingDefsCached", new HashSet<ThingDef>());
        DefDatabase<ThingCategoryDef>.Add(cat);
        return cat;
    }

    private static void AllowThingInFilter(ThingFilter filter, params ThingDef[] defs)
    {
        var set = new HashSet<ThingDef>(defs.Where(d => d != null));
        GrimoireProgressionTests.Set(filter, "allowedDefs", set);
    }

    private static StatDef EnsureStatDef(string defName, float defaultBase)
    {
        var existing = DefDatabase<StatDef>.GetNamedSilentFail(defName);
        if (existing != null) return existing;
        var st = new StatDef { defName = defName, label = defName, defaultBaseValue = defaultBase };
        DefDatabase<StatDef>.Add(st);
        return st;
    }

    private static BodyPartDef EnsureBodyPartDef(string defName)
    {
        var existing = DefDatabase<BodyPartDef>.GetNamedSilentFail(defName);
        if (existing != null) return existing;
        var bp = new BodyPartDef { defName = defName, label = defName.ToLowerInvariant(), hitPoints = 30 };
        DefDatabase<BodyPartDef>.Add(bp);
        return bp;
    }

    private static void EnsureBlock4BaseDefs(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);

        if (DefDatabase<PawnCapacityDef>.DefCount == 0)
        {
            RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(PawnCapacityDefOf));
            var cap = new PawnCapacityDef { defName = "Consciousness", label = "consciousness" };
            DefDatabase<PawnCapacityDef>.Add(cap);
            InitPawnCapacityDefOf(cap);
        }

        EnsureThingCategory("Root");
        EnsureThingCategory("BodyParts");
        EnsureThingCategory("Medicine");
        EnsureThingCategory("BuildingsProduction");

        EnsureStatDef("AimingDelayFactor", 1f);
        EnsureStatDef("MoveSpeed", 4.6f);
        EnsureStatDef("MeleeDodgeChance", 0f);
        EnsureStatDef("ShootingAccuracyPawn", 0f);
        EnsureStatDef("CarryingCapacity", 75f);
        EnsureStatDef("PsychicSensitivity", 1f);
        EnsureStatDef("ImmunityGainSpeed", 1f);
        EnsureStatDef("ToxicResistance", 0f);
        EnsureStatDef("GeneralLaborSpeed", 1f);
        EnsureStatDef("WorkTableWorkSpeedFactor", 1f);

        EnsureBodyPartDef("Shoulder");
        EnsureBodyPartDef("Arm");
        EnsureBodyPartDef("Leg");
        EnsureBodyPartDef("Eye");
        EnsureBodyPartDef("Spine");
        EnsureBodyPartDef("Heart");
        EnsureBodyPartDef("Lung");
        EnsureBodyPartDef("Liver");
        EnsureBodyPartDef("Kidney");

        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(BillRepeatModeDefOf));
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(BillStoreModeDefOf));
        InitBillModeDefOfs();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void InitPawnCapacityDefOf(PawnCapacityDef cap)
    {
        PawnCapacityDefOf.Consciousness ??= cap;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void InitBillModeDefOfs()
    {
        BillRepeatModeDefOf.RepeatCount ??= new BillRepeatModeDef { defName = "RepeatCount", label = "do X times" };
        BillRepeatModeDefOf.TargetCount ??= new BillRepeatModeDef { defName = "TargetCount", label = "do until X" };
        BillRepeatModeDefOf.Forever ??= new BillRepeatModeDef { defName = "Forever", label = "do forever" };
        if (DefDatabase<BillRepeatModeDef>.GetNamedSilentFail("RepeatCount") == null)
            DefDatabase<BillRepeatModeDef>.Add(BillRepeatModeDefOf.RepeatCount);
        if (DefDatabase<BillStoreModeDef>.GetNamedSilentFail("BestStockpile") == null)
        {
            BillStoreModeDefOf.BestStockpile ??= new BillStoreModeDef { defName = "BestStockpile", label = "take to best stockpile" };
            DefDatabase<BillStoreModeDef>.Add(BillStoreModeDefOf.BestStockpile);
        }
        else
        {
            BillStoreModeDefOf.BestStockpile ??= DefDatabase<BillStoreModeDef>.GetNamed("BestStockpile");
        }
    }

    private static void GolemComponentOrderPlannerAndBillQueue(RuntimeFixture f)
    {
        EnsureBlock4BaseDefs(f);
        typeof(GolemComponentOrderPlanner).GetField("cachedWorktableDefs", Flags)?.SetValue(null, null);

        ThingDef steelDef = MakeThingDef("Steel", "steel", ThingCategory.Item, typeof(ThingWithComps), TechLevel.Industrial, 75);
        ThingDef axeDef = MakeThingDef("TM_ThrumboAxe", "thrumbo axe", ThingCategory.Item, typeof(ThingWithComps), TechLevel.Medieval, 1);
        ThingDef forgeDef = MakeThingDef("TableArcaneForge", "arcane forge", ThingCategory.Building, typeof(Building_TMArcaneForge));
        forgeDef.thingClass = typeof(Building_TMArcaneForge);
        forgeDef.recipes ??= new List<RecipeDef>();

        var makeAxeRecipe = DefDatabase<RecipeDef>.GetNamedSilentFail("Make_TM_ThrumboAxe_Test") ?? new RecipeDef
        {
            defName = "Make_TM_ThrumboAxe_Test",
            label = "forge thrumbo axe",
            products = new List<ThingDefCountClass> { new ThingDefCountClass(axeDef, 1) },
            recipeUsers = new List<ThingDef> { forgeDef },
            fixedIngredientFilter = new ThingFilter(),
            defaultIngredientFilter = new ThingFilter()
        };
        makeAxeRecipe.fixedIngredientFilter ??= new ThingFilter();
        makeAxeRecipe.defaultIngredientFilter ??= new ThingFilter();
        if (!forgeDef.recipes.Contains(makeAxeRecipe)) forgeDef.recipes.Add(makeAxeRecipe);
        if (DefDatabase<RecipeDef>.GetNamedSilentFail(makeAxeRecipe.defName) == null) DefDatabase<RecipeDef>.Add(makeAxeRecipe);
        GrimoireProgressionTests.Set(forgeDef, "allRecipesCached", null);

        var hollowAxeIng1 = new IngredientCount();
        hollowAxeIng1.SetBaseCount(50);
        AllowThingInFilter(hollowAxeIng1.filter, steelDef);

        var hollowAxeIng2 = new IngredientCount();
        hollowAxeIng2.SetBaseCount(1);
        AllowThingInFilter(hollowAxeIng2.filter, axeDef);

        var hollowAxeUpgRecipe = new RecipeDef
        {
            defName = "TM_HollowGolem_Axe_Test",
            label = "Hollowed Axe",
            ingredients = new List<IngredientCount> { hollowAxeIng1, hollowAxeIng2 },
            fixedIngredientFilter = new ThingFilter(),
            defaultIngredientFilter = new ThingFilter()
        };
        if (DefDatabase<RecipeDef>.GetNamedSilentFail(hollowAxeUpgRecipe.defName) == null)
            DefDatabase<RecipeDef>.Add(hollowAxeUpgRecipe);

        var prodBlockRecipe = new RecipeDef
        {
            defName = "TM_StonecutterRepeatable_Test",
            label = "make stone blocks",
            fixedIngredientFilter = new ThingFilter(),
            defaultIngredientFilter = new ThingFilter()
        };
        if (DefDatabase<RecipeDef>.GetNamedSilentFail(prodBlockRecipe.defName) == null)
            DefDatabase<RecipeDef>.Add(prodBlockRecipe);

        // 1. Pure DefDatabase producer resolution
        RecipeDef resolvedProd = GolemComponentOrderPlanner.FindBestProducerRecipe(hollowAxeIng2, out ThingDef reqBench, out ResearchProjectDef unmetRes);
        Check.Equal(makeAxeRecipe.defName, resolvedProd?.defName, "Hollow Axe intermediate Thrumbo Axe resolves to Arcane Forge recipe");
        Check.Equal("TableArcaneForge", reqBench?.defName, "Preferred workbench is TableArcaneForge");
        Check.Equal(true, unmetRes == null, "No unmet research on unlocked test recipe");

        // 2. Map + Worktable + Golem Workstation 1-click component order & priority upgrade bill queueing
        var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
        map.info = new MapInfo { Size = new IntVec3(30, 1, 30) };
        map.listerThings = new ListerThings(ListerThingsUse.Global);
        map.listerBuildings = new ListerBuildings();

        using var scope = new HeadlessHealthGameScope(new List<Map> { map });
        try
        {
            var forge = (Building_WorkTable)RuntimeHelpers.GetUninitializedObject(typeof(Building_TMArcaneForge));
            forge.def = forgeDef;
            forge.billStack = new BillStack(forge);
            GrimoireProgressionTests.Set(forge, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(forge, "positionInt", new IntVec3(8, 0, 8));
            map.listerBuildings.allBuildingsColonist.Add(forge);

            var upgDef = new TM_GolemUpgradeDef
            {
                defName = "TM_Golem_HollowAxe_Test",
                label = "hollow axe",
                recipe = hollowAxeUpgRecipe,
                maxLevel = 1
            };
            var upgInstance = new TM_GolemUpgrade(upgDef);

            ThingDef golemStationDef = MakeThingDef("TM_HollowGolem_Workstation_Test", "hollow workstation", ThingCategory.Building, typeof(Building_TMGolemBase));
            var workstation = (Building_TMGolemBase)RuntimeHelpers.GetUninitializedObject(typeof(Building_TMGolemBase));
            workstation.def = golemStationDef;
            workstation.billStack = new BillStack(workstation);
            GrimoireProgressionTests.Set(workstation, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(workstation, "positionInt", new IntVec3(10, 0, 10));

            var golemPawn = (TMPawnGolem)RuntimeHelpers.GetUninitializedObject(typeof(TMPawnGolem));
            var compGolem = new CompGolem { parent = golemPawn };
            var tmGolem = new TM_Golem
            {
                upgrades = new List<TM_GolemUpgrade> { upgInstance },
                golemDef = MakeGolemDef("TM_Golem_Hollow_Test", new List<TM_GolemUpgradeDef> { upgDef })
            };
            compGolem.Golem = tmGolem;
            GrimoireProgressionTests.Set(golemPawn, "comps", new List<ThingComp> { compGolem });

            var holder = new ThingOwner<Thing>(workstation);
            GrimoireProgressionTests.Set(workstation, "innerContainer", holder);
            GrimoireProgressionTests.Set(holder, "innerList", new List<Thing> { golemPawn });

            var steelStack = new Thing { def = steelDef, stackCount = 50 };
            GrimoireProgressionTests.Set(steelStack, "mapIndexOrState", (sbyte)0);
            GrimoireProgressionTests.Set(steelStack, "positionInt", new IntVec3(9, 0, 9));
            GrimoireProgressionTests.Set(map.listerThings, "listsByDef",
                new Dictionary<ThingDef, List<Thing>> { { steelDef, [steelStack] } });

            var prodBill = new Bill_Production(prodBlockRecipe) { repeatMode = BillRepeatModeDefOf.Forever };
            workstation.BillStack.AddBill(prodBill);

            List<GolemIngredientOrderPlan> plans = GolemComponentOrderPlanner.BuildIngredientPlans(workstation, hollowAxeUpgRecipe);
            Check.Equal(2, plans.Count, "Two ingredient plans built");
            Check.Equal(true, plans[0].IsSatisfied, "Steel (50/50) is satisfied");
            Check.Equal(1, plans[1].MissingCount, "1x TM_ThrumboAxe is missing");
            Check.Equal(true, plans[1].CanOrderNow, "TM_ThrumboAxe can be ordered immediately on built Arcane Forge");

            int ordered = GolemComponentOrderPlanner.OrderAllMissingAndQueueUpgrade(workstation, upgDef, out bool upgQueued);
            Check.Equal(1, ordered, "Ordered 1x TM_ThrumboAxe on TableArcaneForge");
            Check.Equal(true, upgQueued, "Queued Hollow Axe upgrade bill on Golem Workstation");
            Check.Equal(1, forge.BillStack.Count, "Arcane Forge received 1 bill");
            Check.Equal(1, ((Bill_Production)forge.BillStack[0]).repeatCount, "Bill repeatCount is 1");

            int duplicateOrder = GolemComponentOrderPlanner.QueueComponentOrder(forge, makeAxeRecipe, 1);
            Check.Equal(0, duplicateOrder, "Already-queued component is not double-ordered");
            Check.Equal(hollowAxeUpgRecipe, workstation.BillStack[0].recipe, "Upgrade bill inserted ahead of forever production bill");
        }
        finally
        {
            typeof(GolemComponentOrderPlanner).GetField("cachedWorktableDefs", Flags)?.SetValue(null, null);
        }
    }

    private static void GolemGrimoireLayeredMiniViewAndToggleSync(RuntimeFixture f)
    {
        EnsureBlock4BaseDefs(f);

        var helmDef = new TM_GolemUpgradeDef
        {
            defName = "TM_Golem_HollowHelm_ViewTest",
            label = "hollow helm",
            maxLevel = 1,
            graphicsPath = "Hollow/Hollow_Helm",
            drawUndrafted = true,
            drawSize = 2.2f
        };
        var axeDef = new TM_GolemUpgradeDef
        {
            defName = "TM_Golem_HollowAxe_ViewTest",
            label = "hollow axe",
            maxLevel = 1,
            graphicsPath = "Hollow/Hollow_Axe",
            drawUndrafted = false,
            drawSize = 1.8f
        };
        var staffDef = new TM_GolemUpgradeDef
        {
            defName = "TM_Golem_HollowStaff_ViewTest",
            label = "hollow staff",
            maxLevel = 1,
            graphicsPath = "Hollow/Hollow_Staff",
            drawUndrafted = false,
            drawSize = 2.0f
        };
        if (DefDatabase<TM_GolemUpgradeDef>.GetNamedSilentFail(helmDef.defName) == null) DefDatabase<TM_GolemUpgradeDef>.Add(helmDef);
        if (DefDatabase<TM_GolemUpgradeDef>.GetNamedSilentFail(axeDef.defName) == null) DefDatabase<TM_GolemUpgradeDef>.Add(axeDef);
        if (DefDatabase<TM_GolemUpgradeDef>.GetNamedSilentFail(staffDef.defName) == null) DefDatabase<TM_GolemUpgradeDef>.Add(staffDef);

        var helmUpg = new TM_GolemUpgrade(helmDef) { currentLevel = 1, enabled = true };
        var axeUpg = new TM_GolemUpgrade(axeDef) { currentLevel = 1, enabled = true };
        var staffUpg = new TM_GolemUpgrade(staffDef) { currentLevel = 0, enabled = true };

        var golemPawn = (TMPawnGolem)RuntimeHelpers.GetUninitializedObject(typeof(TMPawnGolem));
        golemPawn.def = MakeThingDef("TM_HollowGolem_ViewTest", "hollow golem", ThingCategory.Pawn, typeof(TMPawnGolem));
        var compGolem = new CompGolem { parent = golemPawn };
        compGolem.Golem = new TM_Golem
        {
            golemDef = MakeGolemDef(
                "TM_Golem_Hollow_ViewDef",
                new List<TM_GolemUpgradeDef> { helmDef, axeDef, staffDef },
                "Golems/Hollow/Hollow_Workstation_Frame"),
            upgrades = new List<TM_GolemUpgrade> { helmUpg, axeUpg, staffUpg }
        };
        GrimoireProgressionTests.Set(golemPawn, "comps", new List<ThingComp> { compGolem });

        var win = new Window_GolemGrimoire(golemPawn);
        List<string> southCombat = win.GetResolvedMiniViewTexturePaths(Rot4.South, combatPose: true);
        Check.Equal(true, southCombat.Contains("Golems/Hollow/Hollow_Helm_south"), "Installed helm layer resolves South texture");
        Check.Equal(true, southCombat.Contains("Golems/Hollow/Hollow_Axe_south"), "Combat pose includes installed Hollow Axe");
        Check.Equal(false, southCombat.Contains("Golems/Hollow/Hollow_Staff_south"), "Uninstalled Hollow Staff excluded without hover preview");

        List<string> eastPeace = win.GetResolvedMiniViewTexturePaths(Rot4.East, combatPose: false);
        Check.Equal(true, eastPeace.Contains("Golems/Hollow/Hollow_Helm_east"), "East rotation resolves _east layer");
        Check.Equal(false, eastPeace.Contains("Golems/Hollow/Hollow_Axe_east"), "Non-combat pose hides drawUndrafted=false weapon");

        List<string> staffPreview = win.GetResolvedMiniViewTexturePaths(Rot4.West, combatPose: true, previewCandidate: staffUpg);
        Check.Equal(true, staffPreview.Contains("Golems/Hollow/Hollow_Staff_west"), "Hovering uninstalled Hollow Staff adds live dressing-room preview layer");

        TM_SyncedCommands.GolemSetUpgradeEnabled(golemPawn, helmDef.defName, false);
        Check.Equal(false, helmUpg.enabled, "TM_SyncedCommands.GolemSetUpgradeEnabled disables upgrade layer");
        List<string> afterDisable = win.GetResolvedMiniViewTexturePaths(Rot4.South, combatPose: true);
        Check.Equal(false, afterDisable.Contains("Golems/Hollow/Hollow_Helm_south"), "Disabled upgrade layer no longer drawn in mini-view");
    }

    private static void MagicalImplantsDefsAndAttributePipeline(RuntimeFixture f)
    {
        EnsureBlock4BaseDefs(f);
        using var scope = new HeadlessHealthGameScope();

        string defsRoot = Path.Combine(f.Repository, "v1.7", "Defs");
        string texRootLegacy = Path.Combine(f.Repository, "Textures");
        string texRootV17 = Path.Combine(f.Repository, "v1.7", "Textures");

        var itemsDoc = XDocument.Load(Path.Combine(defsRoot, "ThingDefs", "Items_MagicalImplants.xml"));
        var recipesDoc = XDocument.Load(Path.Combine(defsRoot, "RecipeDefs", "Recipes_MagicalImplants.xml"));
        var researchDoc = XDocument.Load(Path.Combine(defsRoot, "ResearchDefs", "ResearchProjects_Magic.xml"));

        string[] expectedItems =
        {
            "TM_ArcaneImplanter_Lesser", "TM_ArcaneImplanter",
            "TM_RunicMageArm", "TM_AetherMageArm", "TM_SovereignMageArm",
            "TM_RunicStriderLeg", "TM_AetherStriderLeg", "TM_SovereignStriderLeg",
            "TM_ArcaneOculus", "TM_SovereignOculus",
            "TM_RunicSpine", "TM_SovereignSpine",
            "TM_RunicHeart", "TM_LeylineHeart",
            "TM_AetherLung", "TM_AlchemicalLiver", "TM_PurifierKidney"
        };

        var itemDefs = itemsDoc.Root!.Elements("ThingDef")
            .Where(e => e.Element("defName") != null)
            .ToDictionary(e => e.Element("defName")!.Value);

        foreach (string id in expectedItems)
        {
            Check.Equal(true, itemDefs.TryGetValue(id, out XElement? el), $"Items_MagicalImplants.xml defines {id}");
            string? texPath = el!.Element("graphicData")?.Element("texPath")?.Value;
            Check.Equal(true, !string.IsNullOrEmpty(texPath), $"{id} specifies graphicData.texPath");
            string relPng = texPath!.Replace('/', Path.DirectorySeparatorChar) + ".png";
            string fullPngV17 = Path.Combine(texRootV17, relPng);
            string fullPngLegacy = Path.Combine(texRootLegacy, relPng);
            Check.Equal(true, File.Exists(fullPngV17) || File.Exists(fullPngLegacy),
                $"Texture exists on disk for {id}: {fullPngV17} (or {fullPngLegacy})");
            Check.Equal(true, texPath.StartsWith("Items/Implants/"),
                $"{id} uses canonical Vanilla+RWoM implant sprite under Items/Implants/ ({texPath})");
            Check.Equal(null, el.Element("graphicData")?.Element("color"),
                $"{id} does not wash out canonical implant art with legacy RGB <color> tint");
        }

        var researchNames = researchDoc.Root!.Elements("ResearchProjectDef")
            .Select(e => e.Element("defName")?.Value)
            .ToHashSet();
        Check.Equal(true, researchNames.Contains("TM_ArcaneProstheticsRD"), "TM_ArcaneProstheticsRD defined");
        Check.Equal(true, researchNames.Contains("TM_SovereignImplantsRD"), "TM_SovereignImplantsRD defined");
        Check.Equal(15, recipesDoc.Root!.Elements("RecipeDef").Count(e => e.Element("defName") != null), "15 surgical installation recipes defined");

        var (pawn, _, _) = GrimoireProgressionTests.PawnWithComps(true, true);
        var armHdDef = new HediffDef
        {
            defName = "TM_SovereignMageArmHD_PipeTest",
            label = "sovereign arcalleum arm",
            hediffClass = typeof(HediffWithComps),
            comps = new List<HediffCompProperties>
            {
                new HediffCompProperties_ArcaneImplant
                {
                    coolDown = -0.12f,
                    arcaneDmg = 0.15f,
                    arcalleumCooldown = 0.08f
                }
            }
        };
        var heartHdDef = new HediffDef
        {
            defName = "TM_LeylineHeartHD_PipeTest",
            label = "leyline mana-heart",
            hediffClass = typeof(HediffWithComps),
            comps = new List<HediffCompProperties>
            {
                new HediffCompProperties_ArcaneImplant
                {
                    maxMP = 0.25f,
                    mpRegenRate = 0.30f,
                    mpCost = -0.08f
                }
            }
        };
        var spineHdDef = new HediffDef
        {
            defName = "TM_SovereignSpineHD_PipeTest",
            label = "sovereign ley-spine",
            hediffClass = typeof(HediffWithComps),
            comps = new List<HediffCompProperties>
            {
                new HediffCompProperties_ArcaneImplant
                {
                    maxSP = 0.25f,
                    spRegenRate = 0.25f,
                    maxMP = 0.10f
                }
            }
        };

        pawn.health.hediffSet.hediffs.Add(HediffMaker.MakeHediff(armHdDef, pawn));
        pawn.health.hediffSet.hediffs.Add(HediffMaker.MakeHediff(heartHdDef, pawn));
        pawn.health.hediffSet.hediffs.Add(HediffMaker.MakeHediff(spineHdDef, pawn));

        float maxMP = 0f, mpRegen = 0f, cd = 0f, mpCost = 0f, res = 0f, dmg = 0f, xp = 0f, arcCd = 0f;
        ArcaneImplantUtility.ApplyMagicBonuses(pawn, ref maxMP, ref mpRegen, ref cd, ref mpCost, ref res, ref dmg, ref xp, ref arcCd);
        Check.Equal(true, Mathf.Abs(maxMP - 0.35f) < 0.001f, "Leyline Heart + Sovereign Spine grant +35% Max MP");
        Check.Equal(true, Mathf.Abs(mpRegen - 0.30f) < 0.001f, "Leyline Heart grants +30% MP Regen");
        Check.Equal(true, Mathf.Abs(cd - (-0.12f)) < 0.001f, "Sovereign Arm grants -12% Cooldown");
        Check.Equal(true, Mathf.Abs(dmg - 0.15f) < 0.001f, "Sovereign Arm grants +15% Arcane Power");
        Check.Equal(true, Mathf.Abs(arcCd - 0.08f) < 0.001f, "Sovereign Arm grants +8% Arcalleum Cooldown reset");

        float maxSP = 0f, spRegen = 0f, mCd = 0f, spCost = 0f, mRes = 0f, mDmg = 0f, mXp = 0f, mArcCd = 0f;
        ArcaneImplantUtility.ApplyMightBonuses(pawn, ref maxSP, ref spRegen, ref mCd, ref spCost, ref mRes, ref mDmg, ref mXp, ref mArcCd);
        Check.Equal(true, Mathf.Abs(maxSP - 0.25f) < 0.001f, "Sovereign Spine grants +25% Max SP");
        Check.Equal(true, Mathf.Abs(spRegen - 0.25f) < 0.001f, "Sovereign Spine grants +25% SP Regen");
        Check.Equal(true, Mathf.Abs(mDmg - 0.15f) < 0.001f, "Sovereign Arm also boosts martial power by +15%");
    }

    private static void UniversalArcaneImplanterZeroSurgeryFusion(RuntimeFixture f)
    {
        EnsureBlock4BaseDefs(f);
        ArcaneImplanterCatalog.InvalidateCache();
        using var scope = new HeadlessHealthGameScope();

        BodyPartDef shoulderDef = EnsureBodyPartDef("Shoulder");
        BodyPartDef torsoDef = EnsureBodyPartDef("Torso");
        ThingCategoryDef medCat = EnsureThingCategory("Medicine");

        ThingDef medDef = MakeThingDef("MedicineIndustrial", "medicine", ThingCategory.Item, typeof(ThingWithComps), TechLevel.Industrial, 25);
        if (!medDef.thingCategories.Contains(medCat)) medDef.thingCategories.Add(medCat);

        ThingDef runicArmItemDef = MakeThingDef("TM_RunicMageArm_ImpTest", "runic mage-arm", ThingCategory.Item, typeof(ThingWithComps), TechLevel.Medieval, 5, marketValue: 420f);
        ThingDef archotechArmItemDef = MakeThingDef("ArchotechArm_ModdedTest", "archotech arm", ThingCategory.Item, typeof(ThingWithComps), TechLevel.Archotech, 5, marketValue: 2800f);

        var runicArmHd = new HediffDef
        {
            defName = "TM_RunicMageArmHD_ImpTest",
            label = "runic mage-arm",
            hediffClass = typeof(Hediff_AddedPart),
            spawnThingOnRemoved = runicArmItemDef,
            addedPartProps = new AddedBodyPartProps { partEfficiency = 1.05f, solid = true }
        };
        var archotechArmHd = new HediffDef
        {
            defName = "ArchotechArmHD_ModdedTest",
            label = "archotech arm",
            hediffClass = typeof(Hediff_AddedPart),
            spawnThingOnRemoved = archotechArmItemDef,
            addedPartProps = new AddedBodyPartProps { partEfficiency = 1.50f, solid = true }
        };
        var adaptHd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_ArcaneImplantAdaptationHD") ?? new HediffDef
        {
            defName = "TM_ArcaneImplantAdaptationHD",
            label = "arcane fusion adaptation",
            hediffClass = typeof(HediffWithComps),
            initialSeverity = 0.17f
        };
        if (DefDatabase<HediffDef>.GetNamedSilentFail(runicArmHd.defName) == null) DefDatabase<HediffDef>.Add(runicArmHd);
        if (DefDatabase<HediffDef>.GetNamedSilentFail(archotechArmHd.defName) == null) DefDatabase<HediffDef>.Add(archotechArmHd);
        if (DefDatabase<HediffDef>.GetNamedSilentFail("TM_ArcaneImplantAdaptationHD") == null) DefDatabase<HediffDef>.Add(adaptHd);

        RecipeDef BuildInstallRecipe(string name, ThingDef item, HediffDef hd)
        {
            var medIng = new IngredientCount();
            medIng.SetBaseCount(2);
            AllowThingInFilter(medIng.filter, medDef);

            var impIng = new IngredientCount();
            impIng.SetBaseCount(1);
            AllowThingInFilter(impIng.filter, item);
            typeof(IngredientCount).GetField("fixedIngredient", Flags)?.SetValue(impIng, item);

            return new RecipeDef
            {
                defName = name,
                label = name,
                workerClass = typeof(Recipe_InstallArtificialBodyPart),
                addsHediff = hd,
                appliedOnFixedBodyParts = new List<BodyPartDef> { shoulderDef },
                ingredients = new List<IngredientCount> { medIng, impIng }
            };
        }

        RecipeDef r1 = BuildInstallRecipe("Install_RunicArm_ImpTest", runicArmItemDef, runicArmHd);
        RecipeDef r2 = BuildInstallRecipe("Install_ArchotechArm_ImpTest", archotechArmItemDef, archotechArmHd);
        if (DefDatabase<RecipeDef>.GetNamedSilentFail(r1.defName) == null) DefDatabase<RecipeDef>.Add(r1);
        if (DefDatabase<RecipeDef>.GetNamedSilentFail(r2.defName) == null) DefDatabase<RecipeDef>.Add(r2);
        ArcaneImplanterCatalog.InvalidateCache();

        Check.Equal(true, ArcaneImplanterCatalog.TryGetEntries(runicArmItemDef, allowHighTier: false, out _), "Lesser Arcane Implanter accepts Tier I Runic Mage-Arm");
        Check.Equal(false, ArcaneImplanterCatalog.TryGetEntries(archotechArmItemDef, allowHighTier: false, out _), "Lesser Arcane Implanter rejects Archotech implant");
        Check.Equal(true, ArcaneImplanterCatalog.TryGetEntries(archotechArmItemDef, allowHighTier: true, out _), "Greater Arcane Implanter accepts Archotech/modded implant");

        var (caster, _, _) = GrimoireProgressionTests.PawnWithComps(true, false);
        caster.inventory = new Pawn_InventoryTracker(caster);
        var (patient, _, _) = GrimoireProgressionTests.PawnWithComps(false, true);
        patient.inventory = new Pawn_InventoryTracker(patient);
        patient.def.race.baseHealthScale = 1f;
        patient.def.race.lifeStageAges ??= new List<LifeStageAge>();
        if (patient.def.race.lifeStageAges.Count == 0)
        {
            patient.def.race.lifeStageAges.Add(new LifeStageAge
            {
                def = new LifeStageDef { defName = "HumanAdult_ImpTest", healthScaleFactor = 1f },
                minAge = 0f
            });
        }
        patient.ageTracker ??= (Pawn_AgeTracker)RuntimeHelpers.GetUninitializedObject(typeof(Pawn_AgeTracker));
        GrimoireProgressionTests.Set(patient.ageTracker, "pawn", patient);
        GrimoireProgressionTests.Set(patient.ageTracker, "cachedLifeStageIndex", 0);

        // Ensure patient body has Torso -> Shoulder hierarchy
        BodyPartRecord? leftShoulder = patient.RaceProps?.body?.AllParts?.FirstOrDefault(p => p.def == shoulderDef);
        if (leftShoulder == null)
        {
            var core = new BodyPartRecord { def = torsoDef, parts = new List<BodyPartRecord>() };
            leftShoulder = new BodyPartRecord { def = shoulderDef, parent = core, parts = new List<BodyPartRecord>() };
            core.parts.Add(leftShoulder);
            var body = new BodyDef { defName = "Human_ImpTestBody", corePart = core };
            FieldInfo? partsField = typeof(BodyDef).GetFields(Flags).FirstOrDefault(fi => fi.FieldType == typeof(List<BodyPartRecord>));
            partsField?.SetValue(body, new List<BodyPartRecord> { core, leftShoulder });
            patient.def.race.body = body;
        }

        HediffDef missingDef = HediffDefOf.MissingBodyPart ?? new HediffDef { defName = "MissingBodyPart", hediffClass = typeof(Hediff_MissingPart) };
        HediffDefOf.MissingBodyPart ??= missingDef;
        var missing = (Hediff_MissingPart)HediffMaker.MakeHediff(missingDef, patient, leftShoulder);
        patient.health.AddHediff(missing, leftShoulder);
        Check.Equal(true, patient.health.hediffSet.PartIsMissing(leftShoulder), "Patient's shoulder is severed before magical implantation");

        ThingDef lesserImpDef = MakeThingDef("TM_ArcaneImplanter_Lesser_Test", "lesser implanter", ThingCategory.Item, typeof(ThingWithComps), TechLevel.Medieval, 10);
        ThingDef greaterImpDef = MakeThingDef("TM_ArcaneImplanter_Greater_Test", "greater implanter", ThingCategory.Item, typeof(ThingWithComps), TechLevel.Spacer, 10);

        var lesserImplanter = new ThingWithComps { def = lesserImpDef, stackCount = 2 };
        var runicArmStack = new ThingWithComps { def = runicArmItemDef, stackCount = 1 };

        bool step1 = ArcaneImplanterCatalog.ApplyMagicalImplantation(
            caster, patient, lesserImplanter, runicArmStack, leftShoulder, allowHighTier: false);
        Check.Equal(true, step1, "Lesser Arcane Implanter restores missing shoulder with Runic Mage-Arm");
        Check.Equal(false, patient.health.hediffSet.PartIsMissing(leftShoulder), "Amputation sealed and part restored");
        Check.Equal(true, patient.health.hediffSet.HasHediff(runicArmHd), "Runic Mage-Arm hediff applied");
        Check.Equal(true, patient.health.hediffSet.HasHediff(adaptHd), "Non-incapacitating Arcane Adaptation applied");
        Check.Equal(false, patient.health.hediffSet.hediffs.Any(h => h.def.defName == "Anesthetic"), "Zero surgical Anesthetic coma applied");
        Check.Equal(1, lesserImplanter.stackCount, "Exactly 1 Implanter consumed from stack of 2");
        Check.Equal(true, runicArmStack.Destroyed, "1x Runic Mage-Arm item consumed");

        var greaterImplanter = new ThingWithComps { def = greaterImpDef, stackCount = 1 };
        var archoArmStack = new ThingWithComps { def = archotechArmItemDef, stackCount = 1 };

        bool step2 = ArcaneImplanterCatalog.ApplyMagicalImplantation(
            caster, patient, greaterImplanter, archoArmStack, leftShoulder, allowHighTier: true);
        Check.Equal(true, step2, "Greater Arcane Implanter upgrades Runic Mage-Arm to Archotech Arm");
        Check.Equal(true, patient.health.hediffSet.HasHediff(archotechArmHd), "Archotech Arm hediff applied");
        Check.Equal(false, patient.health.hediffSet.HasHediff(runicArmHd), "Old Runic Mage-Arm hediff replaced");
        Check.Equal(true, caster.inventory.innerContainer.Any(t => t.def == runicArmItemDef), "Previous Runic Mage-Arm refunded cleanly into inventory");
    }

    private static void MagicCirclePortalUXAnd7LanguageParity(RuntimeFixture f)
    {
        EnsureBlock4BaseDefs(f);

        string prodXml = Path.Combine(f.Repository, "v1.7", "Defs", "ThingDefs", "Buildings_Magic_Production.xml");
        var prodDoc = XDocument.Load(prodXml);
        foreach (string circleDefName in new[] { "TableMagicCircle", "TableSmallMagicCircle" })
        {
            XElement? circleEl = prodDoc.Root!.Elements("ThingDef")
                .FirstOrDefault(e => e.Element("defName")?.Value == circleDefName);
            Check.Equal(true, circleEl != null, $"{circleDefName} present in Buildings_Magic_Production.xml");
            Check.Equal("true", circleEl!.Element("drawPlaceWorkersWhileSelected")?.Value, $"{circleDefName} draws PlaceWorker while selected");
            Check.Equal(true, circleEl.Element("placeWorkers")?.Elements("li").Any(li => li.Value == "TorannMagic.PlaceWorker_ShowMagicCircleLayout") == true,
                $"{circleDefName} registers PlaceWorker_ShowMagicCircleLayout");
        }

        var portal = (Building_TMPortal)RuntimeHelpers.GetUninitializedObject(typeof(Building_TMPortal));
        portal.def = MakeThingDef("TM_Portal_Test", "Portal", ThingCategory.Building, typeof(Building_TMPortal));
        portal.ArcaneEnergyCur = 0.35f;
        portal.IsPaired = false;
        string portalInspect = portal.GetInspectString();
        Check.Equal(true, portalInspect.Contains("35%") && portalInspect.Contains("7"), $"Portal inspect reports 35% charge and 7 ready trips: {portalInspect}");

        string mpFile = Path.Combine(f.Repository, "TorannMagic.Integrations", "Source", "TorannMagic.Multiplayer", "TMPCompat.cs");
        string mpSource = File.ReadAllText(mpFile);
        foreach (string method in new[]
        {
            nameof(TM_SyncedCommands.GolemToggleActiveState),
            nameof(TM_SyncedCommands.GolemSetUpgradeEnabled),
            nameof(TM_SyncedCommands.GolemOrderComponentOnTable),
            nameof(TM_SyncedCommands.GolemQueueUpgrade),
            nameof(TM_SyncedCommands.GolemOrderAllAndQueueUpgrade),
            nameof(TM_SyncedCommands.OrderArcaneImplanterJob),
            nameof(TM_SyncedCommands.PortalDispatchJob)
        })
        {
            Check.Equal(true, mpSource.Contains(method, StringComparison.Ordinal), $"TMPCompat registers {method}");
        }

        string langRoot = Path.Combine(f.Repository, "v1.7", "Languages");
        string[] languages =
        {
            "English", "Russian", "Ukrainian", "Spanish",
            "Portuguese", "PortugueseBrazilian", "ChineseSimplified"
        };
        var enDoc = XDocument.Load(Path.Combine(langRoot, "English", "Keyed", "TM_MegaUpdateBlock4.xml"));
        var enKeys = enDoc.Root!.Elements().Select(e => e.Name.LocalName).ToHashSet();
        Check.Equal(true, enKeys.Count >= 85, $"English Block 4 localization has >= 85 keys (actual {enKeys.Count})");

        foreach (string lang in languages)
        {
            string file = Path.Combine(langRoot, lang, "Keyed", "TM_MegaUpdateBlock4.xml");
            Check.Equal(true, File.Exists(file), $"Block 4 localization exists for {lang}");
            var doc = XDocument.Load(file);
            var keys = doc.Root!.Elements().Select(e => e.Name.LocalName).ToHashSet();
            var missing = enKeys.Except(keys).ToList();
            Check.Equal(0, missing.Count, $"{lang} has 100% key parity for TM_MegaUpdateBlock4.xml (missing: {string.Join(", ", missing)})");
        }
    }

    private static void GolemancerRuneReworkUpgradeGuardAndCrystalOvercharge(RuntimeFixture f)
    {
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(SkillDefOf));
        if (DefDatabase<PawnCapacityDef>.DefCount == 0)
        {
            RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(PawnCapacityDefOf));
            var cap = new PawnCapacityDef { defName = "Consciousness", label = "consciousness" };
            DefDatabase<PawnCapacityDef>.Add(cap);
            InitPawnCapacityDefOf(cap);
        }
        RuntimeLog.Clear();
        using var scope = new HeadlessHealthGameScope();
        string defsRoot = Path.Combine(f.Repository, "v1.7", "Defs");

        // 1. Verify XML economy & definitions
        var runeRecipesDoc = XDocument.Load(Path.Combine(defsRoot, "RecipeDefs", "Recipes_RuneCarving.xml")).Root!;
        var carveRec = runeRecipesDoc.Elements("RecipeDef").Single(e => e.Element("defName")?.Value == "TM_RuneCarveBodyPart");
        var upgradeRec = runeRecipesDoc.Elements("RecipeDef").Single(e => e.Element("defName")?.Value == "TM_UpgradeRuneCarvedPart");

        string CarveIngCount(XElement rec, string thingDef) =>
            rec.Element("ingredients")!.Elements("li")
                .Single(li => li.Element("filter")?.Element("thingDefs")?.Elements("li").Any(x => x.Value == thingDef) == true)
                .Element("count")!.Value;

        Check.Equal("100", CarveIngCount(carveRec, "RawMagicyte"), "Rune carving reduced from 225 to 100 RawMagicyte");
        Check.Equal("1", CarveIngCount(carveRec, "ManaPotion"), "Rune carving reduced from 2 to 1 ManaPotion");
        Check.Equal("40", CarveIngCount(upgradeRec, "RawMagicyte"), "Rune upgrade costs 40 RawMagicyte (40%)");
        Check.Equal("1", CarveIngCount(upgradeRec, "ManaPotion"), "Rune upgrade costs 1 ManaPotion");
        Check.Equal("TorannMagic.Recipe_UpgradeRuneCarving", upgradeRec.Element("workerClass")?.Value, "Upgrade recipe uses Recipe_UpgradeRuneCarving");

        var implantHediffsDoc = XDocument.Load(Path.Combine(defsRoot, "HediffDefs", "Hediffs_MagicalImplants.xml")).Root!;
        var addedPartHediffs = implantHediffsDoc.Elements("HediffDef")
            .Where(e => e.Attribute("ParentName")?.Value == "TM_ArcaneAddedPartBase")
            .ToList();
        Check.Equal(15, addedPartHediffs.Count, "15 magical implant HediffDefs inherit TM_ArcaneAddedPartBase");
        foreach (var hdEl in addedPartHediffs)
        {
            string hdName = hdEl.Element("defName")!.Value;
            bool hasComp = hdEl.Element("comps")?.Elements("li")
                .Any(li => li.Attribute("Class")?.Value == "TorannMagic.Implants.HediffCompProperties_ArcaneImplant") == true;
            Check.Equal(true, hasComp, $"{hdName} carries HediffCompProperties_ArcaneImplant for 7-day crystal overcharge & runic synergy");
        }

        var golemHediffsDoc = XDocument.Load(Path.Combine(defsRoot, "HediffDefs", "Hediffs_Golemancer.xml")).Root!;
        var runeHdXml = golemHediffsDoc.Elements("HediffDef").Single(e => e.Element("defName")?.Value == "TM_RuneCarvedPartHD");
        var runeStageOffsets = runeHdXml.Element("stages")!.Elements("li")
            .Select(li => float.Parse(li.Element("partEfficiencyOffset")!.Value, System.Globalization.CultureInfo.InvariantCulture))
            .ToArray();
        Check.Equal(0.20f, runeStageOffsets[0], "Rune I partEfficiencyOffset 20%");
        Check.Equal(0.24f, runeStageOffsets[1], "Rune II partEfficiencyOffset 24%");
        Check.Equal(0.28f, runeStageOffsets[2], "Rune III partEfficiencyOffset 28%");
        Check.Equal(0.32f, runeStageOffsets[3], "Rune IV partEfficiencyOffset 32%");

        var aetherDoc = XDocument.Load(Path.Combine(defsRoot, "AetherFlow", "TM_AetherFlow_Defs.xml")).Root!;
        var pureCrystalXml = aetherDoc.Elements("ThingDef").Single(e => e.Element("defName")?.Value == "TM_ManaCrystal_Pure");
        var chargerLi = pureCrystalXml.Element("comps")?.Elements("li")
            .FirstOrDefault(li => li.Attribute("Class")?.Value == "TorannMagic.Implants.CompProperties_ManaCrystalImplantCharger");
        Check.Equal(true, chargerLi != null, "TM_ManaCrystal_Pure carries CompProperties_ManaCrystalImplantCharger");
        Check.Equal("420000", chargerLi!.Element("durationTicks")?.Value, "Pure Mana Crystal overcharge lasts 420,000 ticks (7 days)");

        // 2. Runtime Crystal Overcharge + Runic Resonance + Aether Modulation + Scribe Persistence
        var (pawn, magicComp, _) = GrimoireProgressionTests.PawnWithComps(true, true);
        var armPartDef = new BodyPartDef { defName = "Shoulder_CrystalRuneTest", label = "shoulder" };
        var corePartDef = new BodyPartDef { defName = "Torso_CrystalRuneTest", label = "torso" };
        var bodyDef = new BodyDef { defName = "Human_CrystalRuneTest" };
        var corePart = new BodyPartRecord { def = corePartDef, body = bodyDef, depth = BodyPartDepth.Outside, height = BodyPartHeight.Middle, coverage = 1f };
        var armPart = new BodyPartRecord { def = armPartDef, body = bodyDef, parent = corePart, depth = BodyPartDepth.Outside, height = BodyPartHeight.Top, coverage = 0.12f };
        corePart.parts = new List<BodyPartRecord> { armPart };
        armPart.parts = new List<BodyPartRecord>();
        bodyDef.corePart = corePart;
        FieldInfo? partsField = typeof(BodyDef).GetFields(Flags).FirstOrDefault(fi => fi.FieldType == typeof(List<BodyPartRecord>));
        partsField?.SetValue(bodyDef, new List<BodyPartRecord> { corePart, armPart });
        pawn.def.race.body = bodyDef;
        pawn.health = new Pawn_HealthTracker(pawn);

        var moveStat = new StatDef { defName = "MoveSpeed_CrystalTest", label = "move speed" };
        var implantDef = new HediffDef
        {
            defName = "TM_AetherMageArmHD_SynergyTest",
            label = "aether mage-arm",
            hediffClass = typeof(Hediff_AddedPart),
            addedPartProps = new AddedBodyPartProps { solid = true, partEfficiency = 1.20f, betterThanNatural = true },
            stages = new List<HediffStage>
            {
                new HediffStage
                {
                    statOffsets = new List<StatModifier> { new StatModifier { stat = moveStat, value = 0.40f } }
                }
            },
            comps = new List<HediffCompProperties>
            {
                new HediffCompProperties_ArcaneImplant
                {
                    coolDown = -0.08f,
                    arcaneDmg = 0.08f
                }
            }
        };

        var runeDef = new HediffDef
        {
            defName = "TM_RuneCarvedPartHD_SynergyTest",
            label = "Rune carved",
            hediffClass = typeof(HediffWithComps),
            minSeverity = 0.001f,
            maxSeverity = 4.0f,
            initialSeverity = 0.5f,
            stages = new List<HediffStage>
            {
                new HediffStage { label = "Runic (I)", minSeverity = 0.001f, partEfficiencyOffset = 0.20f },
                new HediffStage { label = "Runic (II)", minSeverity = 1.0f, partEfficiencyOffset = 0.24f },
                new HediffStage { label = "Runic (III)", minSeverity = 2.0f, partEfficiencyOffset = 0.28f },
                new HediffStage { label = "Runic (IV)", minSeverity = 3.0f, partEfficiencyOffset = 0.32f }
            },
            comps = new List<HediffCompProperties> { new HediffCompProperties_RunicSynergy() }
        };
        var tattooDef = new HediffDef
        {
            defName = "TM_ArcaneTatooPartHD_SynergyTest",
            label = "runic body",
            hediffClass = typeof(HediffWithComps),
            minSeverity = 0.001f,
            maxSeverity = 4.0f,
            initialSeverity = 0.5f,
            comps = new List<HediffCompProperties> { new HediffCompProperties_RunicSynergy() }
        };

        var prevRuneDef = TorannMagicDefOf.TM_RuneCarvedPartHD;
        var prevTattooDef = TorannMagicDefOf.TM_ArcaneTatooPartHD;
        var prevRuneSpellDef = TorannMagicDefOf.TM_RuneCarving;
        try
        {
            TorannMagicDefOf.TM_RuneCarvedPartHD = runeDef;
            TorannMagicDefOf.TM_ArcaneTatooPartHD = tattooDef;
            TorannMagicDefOf.TM_RuneCarving ??= new TMAbilityDef { defName = "TM_RuneCarving", manaCost = 0.8f, efficiencyReductionPercent = 0.1f };

            var impHd = (Hediff_AddedPart)HediffMaker.MakeHediff(implantDef, pawn, armPart);
            pawn.health.hediffSet.hediffs.Add(impHd);
            var impComp = impHd.TryGetComp<HediffComp_ArcaneImplant>()!;
            Check.Equal(false, impComp.IsOvercharged, "Implant starts un-overcharged");

            // Activate 7-day crystal overcharge
            impComp.ActivateCrystalOvercharge(420000);
            Check.Equal(true, impComp.IsOvercharged, "Implant enters crystal overcharge");
            Check.Equal(7.0f, impComp.OverchargeDaysRemaining, "7.0 days remaining");

            float eff = 1.20f;
            PawnCapacityUtility_ArcanePartEfficiency_Patch.Postfix(pawn.health.hediffSet, armPart, false, ref eff);
            Check.Equal(true, Mathf.Abs(eff - 1.35f) < 0.001f, $"Crystal overcharge elevates 120% implant to 135% (+1 tier): actual {eff}");

            float statBonus = StatPart_OverchargedArcaneImplants.CalculateBonusOffset(pawn, moveStat);
            Check.Equal(true, Mathf.Abs(statBonus - 0.10f) < 0.001f, $"Overcharged stage stat offset gains +25% (+0.10 on 0.40): actual {statBonus}");

            // Scribe round-trip preserves remaining ticks
            string savePath = Path.Combine(f.WorkingDirectory, "crystal-overcharge-scribe.xml");
            try
            {
                Scribe.saver.InitSaving(savePath, "overcharge");
                impComp.CompExposeData();
                Scribe.saver.FinalizeSaving();
            }
            finally { Scribe.ForceStop(); }

            var reloadedHd = (Hediff_AddedPart)HediffMaker.MakeHediff(implantDef, pawn, armPart);
            var reloadedComp = reloadedHd.TryGetComp<HediffComp_ArcaneImplant>()!;
            try
            {
                Scribe.loader.InitLoading(savePath);
                reloadedComp.CompExposeData();
                Scribe.loader.FinalizeLoading();
            }
            finally { Scribe.ForceStop(); }
            Check.Equal(420000, reloadedComp.OverchargeTicksRemaining, "Crystal overcharge ticks survive Scribe save/load");

            // Add Rank I Rune on arm + Rank III Tattoo on torso, then test resonance & in-place upgrade to Rank IV
            var runeHd = HediffMaker.MakeHediff(runeDef, pawn, armPart);
            runeHd.Severity = 0.5f; // Rank I
            pawn.health.hediffSet.hediffs.Add(runeHd);

            var tattooHd = HediffMaker.MakeHediff(tattooDef, pawn, corePart);
            tattooHd.Severity = 2.5f; // Rank III
            pawn.health.hediffSet.hediffs.Add(tattooHd);

            Check.Equal(true, RunicAetherModulation.TryGetPartRunicResonance(pawn, armPart, out int rRank1, out float extraEff1, out float pwr1, out float cd1),
                "Rank I rune resonates with Arcane Prosthetic on same part");
            Check.Equal(0, rRank1, "Rank I index 0");
            Check.Equal(true, Mathf.Abs(extraEff1 - 0.10f) < 0.001f, "Rank I resonance adds +10% extra part efficiency (+50% of 20%)");

            // Simulate Golemancer leveling TM_RuneCarving_pwr to 3 (Rank IV) and upgrading in-place
            var (carver, carverMagic, _) = GrimoireProgressionTests.PawnWithComps(true, false);
            carver.skills = new Pawn_SkillTracker(carver);
            carverMagic.MagicData.MagicPowersGolemancer.Clear();
            var runePower = new MagicPower(new List<AbilityUser.AbilityDef> { TorannMagicDefOf.TM_RuneCarving }) { learned = true };
            carverMagic.MagicData.MagicPowersGolemancer.Add(runePower);
            carverMagic.MagicData.MagicPowerSkill_RuneCarving.Clear();
            carverMagic.MagicData.MagicPowerSkill_RuneCarving.Add(new MagicPowerSkill("TM_RuneCarving_pwr", "desc") { level = 3 });
            carverMagic.MagicData.MagicPowerSkill_RuneCarving.Add(new MagicPowerSkill("TM_RuneCarving_eff", "desc") { level = 0 });
            carverMagic.MagicData.MagicPowerSkill_RuneCarving.Add(new MagicPowerSkill("TM_RuneCarving_ver", "desc") { level = 2 });
            if (carverMagic.Mana != null) carverMagic.Mana.CurLevel = 1.0f;

            var upgradeWorker = new Recipe_UpgradeRuneCarving();
            upgradeWorker.RunePart(pawn, carver, armPart);
            Check.Equal(1, pawn.health.hediffSet.hediffs.Count(h => h.Part == armPart && h.def == runeDef), "In-place rune upgrade creates no duplicate hediff");
            Check.Equal(3.5f, runeHd.Severity, "Rune upgraded in-place from Rank I (0.5) to Rank IV (3.5)");

            float combinedEff = 1.20f + 0.32f; // base addedPart + vanilla stage offset
            PawnCapacityUtility_ArcanePartEfficiency_Patch.Postfix(pawn.health.hediffSet, armPart, false, ref combinedEff);
            // +0.15 overcharge + 0.16 resonance = 1.83
            Check.Equal(true, Mathf.Abs(combinedEff - 1.83f) < 0.001f, $"Overcharged + Rank IV Resonant arm reaches 183% efficiency: actual {combinedEff}");

            float maxMP = 0f, mpRegen = 0f, cd = 0f, mpCost = 0f, res = 0f, dmg = 0f, xp = 0f, arcReset = 0f;
            ArcaneImplantUtility.ApplyMagicBonuses(pawn, ref maxMP, ref mpRegen, ref cd, ref mpCost, ref res, ref dmg, ref xp, ref arcReset);
            // Overcharged Aether Arm: dmg = 0.08 * 1.25 = 0.10 + Rank IV Resonance 0.06 = 0.16; cd = -0.08 * 1.25 = -0.10 + Rank IV Resonance -0.04 = -0.14
            Check.Equal(true, Mathf.Abs(dmg - 0.16f) < 0.001f, $"Overcharged + Resonant arcaneDmg = +16%: actual {dmg}");
            Check.Equal(true, Mathf.Abs(cd - (-0.14f)) < 0.001f, $"Overcharged + Resonant coolDown = -14%: actual {cd}");

            RunicAetherModulation.Evaluate(pawn, out float threshBonus, out float mitigation);
            Check.Equal(true, threshBonus >= 0.45f && mitigation >= 0.35f, $"Runes + tattoo modulate Aether Overload (thresh=+{threshBonus:F2}, mit={mitigation:F2})");

            // 3. Strict Surgery Guard blocks non-Golemancers even when forced=true!
            var (otherMage, _, _) = GrimoireProgressionTests.PawnWithComps(true, false);
            otherMage.skills = new Pawn_SkillTracker(otherMage);
            var carveRecipeDef = new RecipeDef { defName = "TM_RuneCarveBodyPart", workerClass = typeof(Recipe_RuneCarving), surgerySuccessChanceFactor = 0.7f, defaultIngredientFilter = new ThingFilter(), fixedIngredientFilter = new ThingFilter() };
            var upgradeRecipeDef = new RecipeDef { defName = "TM_UpgradeRuneCarvedPart", workerClass = typeof(Recipe_UpgradeRuneCarving), surgerySuccessChanceFactor = 0.75f, defaultIngredientFilter = new ThingFilter(), fixedIngredientFilter = new ThingFilter() };
            var medBill = new Bill_Medical(upgradeRecipeDef, null) { Part = armPart, billStack = pawn.BillStack };

            Check.Equal(false, RuneCarvingSurgeryGuard.CanPawnPerformRuneSurgery(otherMage, carveRecipeDef, medBill, forced: true, out string nonGolReason),
                "Non-Golemancer mage is blocked from Rune Carving even when forced via right-click");
            Check.Equal(true, !string.IsNullOrEmpty(nonGolReason), "Forced non-Golemancer block provides player-facing reason");

            Check.Equal(false, RuneCarvingSurgeryGuard.CanPawnPerformRuneSurgery(carver, upgradeRecipeDef, medBill, forced: true, out string maxRankReason),
                "Golemancer cannot re-upgrade a rune already at Rank IV (equal to carver's rank)");
            Check.Equal(true, !string.IsNullOrEmpty(maxRankReason), "Rank-already-matched block provides player-facing reason");

            // 4. Forced right-click vs autonomous (!forced) Doctor-work gate and failReason reporting
            RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(WorkTypeDefOf));
            var prevDocWorkType = WorkTypeDefOf.Doctor;
            var prevManaDef = TorannMagicDefOf.TM_Mana;
            Need_Mana? addedMana = null;
            try
            {
                WorkTypeDefOf.Doctor ??= new WorkTypeDef { defName = "Doctor", labelShort = "doctor" };
                TorannMagicDefOf.TM_Mana ??= new NeedDef { defName = "TM_Mana", needClass = typeof(Need_Mana) };
                if (carverMagic.Mana == null)
                {
                    addedMana = new Need_Mana(carver) { def = TorannMagicDefOf.TM_Mana, CurLevel = 1.0f };
                    carver.needs.AllNeeds.Add(addedMana);
                }
                else
                {
                    carverMagic.Mana.CurLevel = 1.0f;
                }

                Check.Equal(false, RuneCarvingSurgeryGuard.CanPawnPerformRuneSurgery(carver, carveRecipeDef, medBill, forced: false, out string docOffReason),
                    "Autonomous rune carving is blocked when Doctor work is inactive");
                Check.Equal(true, !string.IsNullOrEmpty(docOffReason), "Inactive Doctor work emits a player-facing failReason instead of null");

                float prevManaCost = TorannMagicDefOf.TM_RuneCarving.manaCost;
                try
                {
                    TorannMagicDefOf.TM_RuneCarving.manaCost = 0.8f;
                    Check.Equal(true, RuneCarvingSurgeryGuard.CanPawnPerformRuneSurgery(carver, carveRecipeDef, medBill, forced: true, out string forcedOkReason),
                        $"Forced right-click rune carving bypasses Doctor-work-active gate for eligible Golemancer (failReason={forcedOkReason})");

                    float savedMana = carverMagic.Mana!.CurLevel;
                    carverMagic.Mana.CurLevel = 0.5f;
                    Check.Equal(false, RuneCarvingSurgeryGuard.CanPawnPerformRuneSurgery(carver, carveRecipeDef, medBill, forced: true, out string manaReason),
                        "Forced rune carving still blocks when mana is insufficient");
                    Check.Equal(true, !string.IsNullOrEmpty(manaReason), "Insufficient mana block provides player-facing reason");
                    carverMagic.Mana.CurLevel = savedMana;
                }
                finally
                {
                    TorannMagicDefOf.TM_RuneCarving.manaCost = prevManaCost;
                }

                // Forced bill thread-local context handles nesting and restores cleanly
                var prevFloatMakingFor = FloatMenuMakerMap.makingFor;
                try
                {
                    FloatMenuMakerMap.makingFor = null;
                    Check.Equal(false, RuneCarvingSurgeryGuard.IsForcedFor(carver), "Not forced outside float menu or JobOnThing(forced:true)");

                    FloatMenuMakerMap.makingFor = carver;
                    Check.Equal(true, RuneCarvingSurgeryGuard.IsForcedFor(carver), "Forced while FloatMenuMakerMap.makingFor matches pawn");
                    Check.Equal(false, RuneCarvingSurgeryGuard.IsForcedFor(otherMage), "Not forced for other pawn during float menu");
                    FloatMenuMakerMap.makingFor = null;

                    var outerPrev = RuneCarvingSurgeryGuard.EnterForcedBill(carver);
                    Check.Equal(true, RuneCarvingSurgeryGuard.IsForcedFor(carver), "Forced inside JobOnThing(forced:true) context");
                    var innerPrev = RuneCarvingSurgeryGuard.EnterForcedBill(otherMage);
                    Check.Equal(true, RuneCarvingSurgeryGuard.IsForcedFor(otherMage), "Nested forced context tracks inner pawn");
                    Check.Equal(false, RuneCarvingSurgeryGuard.IsForcedFor(carver), "Nested forced context overrides outer pawn until exit");
                    RuneCarvingSurgeryGuard.ExitForcedBill(innerPrev);
                    Check.Equal(true, RuneCarvingSurgeryGuard.IsForcedFor(carver), "Exiting nested context restores outer pawn");
                    RuneCarvingSurgeryGuard.ExitForcedBill(outerPrev);
                    Check.Equal(false, RuneCarvingSurgeryGuard.IsForcedFor(carver), "Exiting outer context clears forced state");
                }
                finally
                {
                    FloatMenuMakerMap.makingFor = prevFloatMakingFor;
                }
            }
            finally
            {
                if (addedMana != null) carver.needs.AllNeeds.Remove(addedMana);
                TorannMagicDefOf.TM_Mana = prevManaDef;
                WorkTypeDefOf.Doctor = prevDocWorkType;
            }
        }
        finally
        {
            TorannMagicDefOf.TM_RuneCarvedPartHD = prevRuneDef;
            TorannMagicDefOf.TM_ArcaneTatooPartHD = prevTattooDef;
            TorannMagicDefOf.TM_RuneCarving = prevRuneSpellDef;
        }
    }
}
