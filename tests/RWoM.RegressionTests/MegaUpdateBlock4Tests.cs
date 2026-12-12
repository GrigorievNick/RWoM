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
        string texRoot = Path.Combine(f.Repository, "Textures");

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
            string fullPng = Path.Combine(texRoot, texPath!.Replace('/', Path.DirectorySeparatorChar) + ".png");
            Check.Equal(true, File.Exists(fullPng), $"Texture exists on disk for {id}: {fullPng}");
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
}
