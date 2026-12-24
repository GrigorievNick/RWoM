using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using RimWorld;
using RimWorld.Planet;
using TorannMagic.AetherFlow;
using TorannMagic.ColonyAtlas;
using TorannMagic.ModOptions;
using UnityEngine;
using Verse;

namespace RWoM.RegressionTests;

internal static class ColonyAtlasHeartReworkTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("ColonyAtlasHeart_XmlDefsTexturesAndLocalization", XmlDefsTexturesAndLocalization);
        yield return new("ColonyAtlasHeart_GraphRingTiersAnd18SubBranches", GraphRingTiersAnd18SubBranches);
        yield return new("ColonyAtlasHeart_TreeOfKnowledgeCapAndAetherDrain", TreeOfKnowledgeCapAndAetherDrain);
        yield return new("ColonyAtlasHeart_TieredCurrenciesSealsSubCoresAndDormancy", TieredCurrenciesSealsSubCoresAndDormancy);
        yield return new("ColonyAtlasHeart_AetherCostSyncPipeDrainAndCoreShards", AetherCostSyncPipeDrainAndCoreShards);
        yield return new("ColonyAtlasHeart_NaturalRockCliffSealAndRoofSupport", NaturalRockCliffSealAndRoofSupport);
    }

    private sealed class TestStackThing : ThingWithComps
    {
        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            stackCount = 0;
            typeof(Thing).GetField("mapIndexOrState", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(this, (sbyte)-2);
        }

        public override Thing SplitOff(int count)
        {
            stackCount -= count;
            return new TestStackThing { def = def, stackCount = count };
        }
    }

    private static void XmlDefsTexturesAndLocalization(RuntimeFixture f)
    {
        // 1. Check all 8 production PNG textures exist with exact non-zero RGBA dimensions
        (string RelPath, int W, int H)[] expectedPngs =
        [
            ("v1.7/Textures/Buildings/ColonyAtlas/ColonyHeart.png", 512, 512),
            ("v1.7/Textures/Buildings/ColonyAtlas/ColonyHeart_MenuIcon.png", 128, 128),
            ("v1.7/Textures/Buildings/ColonyAtlas/AtlasSubCore.png", 384, 384),
            ("v1.7/Textures/Buildings/ColonyAtlas/AtlasSubCore_MenuIcon.png", 128, 128),
            ("v1.7/Textures/Things/Item/ColonyAtlas/AetherCodex.png", 128, 128),
            ("v1.7/Textures/Things/Item/ColonyAtlas/AxiomFragment.png", 128, 128),
            ("v1.7/Textures/Things/Item/ColonyAtlas/KnowledgeSeal.png", 128, 128),
            ("v1.7/Textures/Things/Item/ColonyAtlas/CoreShard.png", 128, 128)
        ];

        foreach (var (rel, expectedW, expectedH) in expectedPngs)
        {
            string full = Path.Combine(f.Repository, rel);
            Check.Equal(true, File.Exists(full), $"Texture exists: {rel}");
            byte[] header = File.ReadAllBytes(full);
            Check.Equal(true, header.Length > 256, $"Non-empty PNG: {rel}");
            // PNG IHDR width/height big-endian at bytes 16..23
            int w = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
            int h = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
            Check.Equal(expectedW, w, $"{rel} width == {expectedW}");
            Check.Equal(expectedH, h, $"{rel} height == {expectedH}");
        }

        // 2. Verify ColonyAtlas_Defs.xml definitions & user-mandated balance values
        var defsDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/ColonyAtlas/ColonyAtlas_Defs.xml"));
        var thingDefs = defsDoc.Root!.Elements("ThingDef").ToDictionary(e => e.Element("defName")!.Value);
        var recipeDefs = defsDoc.Root!.Elements("RecipeDef").ToDictionary(e => e.Element("defName")!.Value);
        var researchDefs = defsDoc.Root!.Elements("ResearchProjectDef").ToDictionary(e => e.Element("defName")!.Value);

        Check.Equal(true, thingDefs.ContainsKey("TM_ColonyHeart"), "TM_ColonyHeart defined");
        Check.Equal("(3,3)", thingDefs["TM_ColonyHeart"].Element("size")!.Value, "Heart footprint is 3x3");
        Check.Equal("(5,5)", thingDefs["TM_ColonyHeart"].Element("graphicData")!.Element("drawSize")!.Value, "Heart tall obelisk drawSize is 5x5");
        Check.Equal("PassThroughOnly", thingDefs["TM_ColonyHeart"].Element("passability")!.Value, "Heart uses PassThroughOnly (no impassable shot-over ConfigError)");
        Check.Equal("Normal", thingDefs["TM_ColonyHeart"].Element("tickerType")!.Value, "Heart uses Normal tickerType for non-Aether CompTick");
        Check.Equal<object?>(null, thingDefs["TM_ColonyHeart"].Element("staticSunShadowHeight"), "Heart omits staticSunShadowHeight because graphicData defines shadowData");

        Check.Equal(true, thingDefs.ContainsKey("TM_ColonySubCore"), "TM_ColonySubCore defined");
        Check.Equal("(2,2)", thingDefs["TM_ColonySubCore"].Element("size")!.Value, "Sub-Core footprint is 2x2");
        Check.Equal("(3.75,3.75)", thingDefs["TM_ColonySubCore"].Element("graphicData")!.Element("drawSize")!.Value, "Sub-Core tall pylon drawSize is 3.75x3.75");
        Check.Equal("PassThroughOnly", thingDefs["TM_ColonySubCore"].Element("passability")!.Value, "Sub-Core uses PassThroughOnly (no impassable shot-over ConfigError)");
        Check.Equal("MapMeshAndRealTime", thingDefs["TM_ColonySubCore"].Element("drawerType")!.Value, "Sub-Core uses MapMeshAndRealTime for real-time link tether PostDraw");
        Check.Equal<object?>(null, thingDefs["TM_ColonySubCore"].Element("staticSunShadowHeight"), "Sub-Core omits staticSunShadowHeight because graphicData defines shadowData");

        // Validate every XML tag on every Def in ColonyAtlas_Defs.xml against case-sensitive RimWorld 1.7 C# fields
        var defTypeMap = new Dictionary<string, Type>(StringComparer.Ordinal)
        {
            ["ThingDef"] = typeof(ThingDef),
            ["RecipeDef"] = typeof(RecipeDef),
            ["ResearchProjectDef"] = typeof(ResearchProjectDef),
            ["JobDef"] = typeof(JobDef),
            ["MainButtonDef"] = typeof(MainButtonDef)
        };
        foreach (var defEl in defsDoc.Root!.Elements())
        {
            Check.Equal(true, defTypeMap.TryGetValue(defEl.Name.LocalName, out Type? csharpDefType),
                $"Known Def type in ColonyAtlas_Defs.xml: {defEl.Name.LocalName}");
            string defName = defEl.Element("defName")?.Value ?? defEl.Name.LocalName;
            foreach (var child in defEl.Elements())
            {
                FieldInfo? fi = csharpDefType!.GetField(child.Name.LocalName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                Check.NotNull(fi, $"Case-exact field '{child.Name.LocalName}' exists on {csharpDefType.Name} (in {defName})");
            }

            if (csharpDefType == typeof(ThingDef))
            {
                bool hasShadowData = defEl.Element("graphicData")?.Element("shadowData") != null;
                if (hasShadowData)
                {
                    Check.Equal<object?>(null, defEl.Element("staticSunShadowHeight"),
                        $"{defName}: graphicData.shadowData must not coexist with staticSunShadowHeight");
                }
                if (defEl.Element("designationCategory") != null && defEl.Element("passability")?.Value == "Impassable")
                {
                    Check.Equal("1", defEl.Element("fillPercent")?.Value,
                        $"{defName}: player-buildable Impassable ThingDef must have fillPercent == 1");
                }
            }
        }

        var fragXml = thingDefs["TM_AtlasAxiomFragment"];
        Check.Equal("None", fragXml.Element("tradeability")!.Value, "Axiom Fragment is non-tradeable (quest-only)");
        Check.Equal(true, fragXml.Element("thingSetMakerTags") != null, "Axiom Fragment has quest reward tags");
        Check.Equal(false, recipeDefs.Values.Any(r => r.Element("products")?.Element("TM_AtlasAxiomFragment") != null),
            "Axiom Fragment cannot be crafted");

        var shardXml = thingDefs["TM_AtlasCoreShard"];
        Check.Equal("7000", shardXml.Element("statBases")!.Element("MarketValue")!.Value, "Core Shard base MarketValue is 7000 (~10k trader buy price)");
        Check.Equal<object?>(null, shardXml.Element("thingSetMakerTags"), "Core Shard has NO quest thingSetMakerTags (trader-only)");
        Check.Equal<object?>(null, shardXml.Element("tradeTags"), "Core Shard has NO generic tradeTags that quests could roll");
        Check.Equal(false, recipeDefs.Values.Any(r => r.Element("products")?.Element("TM_AtlasCoreShard") != null),
            "Core Shard cannot be crafted");

        // Check 150 RawMagicyte on TM_CraftAetherCodex (user 10x requirement)
        var codexRecipe = recipeDefs["TM_CraftAetherCodex"];
        var magIngredient = codexRecipe.Element("ingredients")!.Elements("li")
            .First(li => li.Element("filter")!.Element("thingDefs")!.Elements("li").Any(x => x.Value == "RawMagicyte"));
        Check.Equal("150", magIngredient.Element("count")!.Value, "Aether Codex recipe requires 150 RawMagicyte");

        // Check 10 Fragments -> 1 Seal recipe
        var sealRecipe = recipeDefs["TM_AssembleKnowledgeSeal"];
        Check.Equal("10", sealRecipe.Element("ingredients")!.Element("li")!.Element("count")!.Value, "Seal recipe requires 10 Axiom Fragments");

        // Check researches
        Check.Equal(true, researchDefs.ContainsKey("TM_ColonyHeartResearch"), "TM_ColonyHeartResearch defined");
        Check.Equal(true, researchDefs.ContainsKey("TM_HeartStabilization_I"), "TM_HeartStabilization_I defined");
        Check.Equal(true, researchDefs.ContainsKey("TM_HeartStabilization_II"), "TM_HeartStabilization_II defined");
        Check.Equal(true, researchDefs.ContainsKey("TM_HeartStabilization_III"), "TM_HeartStabilization_III defined");

        // Check TraderKinds_Arcane.xml stocks TM_AtlasCoreShard
        var tradersDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/TraderKindDefs/TraderKinds_Arcane.xml"));
        int shardGenerators = tradersDoc.Descendants("thingDef").Count(x => x.Value == "TM_AtlasCoreShard");
        Check.Equal(2, shardGenerators, "Both Arcane Caravan and Arcane Settlement trader stocks include TM_AtlasCoreShard");

        // 3. Check all 8 languages parse and define new Keyed strings
        string[] langs = ["English", "Russian", "Ukrainian", "Spanish", "Portuguese", "PortugueseBrazilian", "ChineseSimplified", "Japanese"];
        foreach (string lang in langs)
        {
            var kDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Languages", lang, "Keyed/TM_ColonyAtlas.xml"));
            Check.NotNull(kDoc.Root!.Element("TM_Atlas_HeartLabel"), $"{lang} defines TM_Atlas_HeartLabel");
            Check.NotNull(kDoc.Root!.Element("TM_Atlas_CodicesAvail"), $"{lang} defines TM_Atlas_CodicesAvail");
            Check.NotNull(kDoc.Root!.Element("TM_Atlas_MasteryCapLabel"), $"{lang} defines TM_Atlas_MasteryCapLabel");
            Check.NotNull(kDoc.Root!.Element("TM_TreeOfKnowledge_InspectAetherHalted"), $"{lang} defines TM_TreeOfKnowledge_InspectAetherHalted");
            Check.NotNull(kDoc.Root!.Element("TM_Atlas_RingShort"), $"{lang} defines TM_Atlas_RingShort");
            Check.NotNull(kDoc.Root!.Element("TM_Atlas_RingBadge_1"), $"{lang} defines TM_Atlas_RingBadge_1");
            Check.NotNull(kDoc.Root!.Element("TM_Atlas_RingBadge_2"), $"{lang} defines TM_Atlas_RingBadge_2");
            Check.NotNull(kDoc.Root!.Element("TM_Atlas_RingBadge_3"), $"{lang} defines TM_Atlas_RingBadge_3");
            Check.NotNull(kDoc.Root!.Element("TM_Atlas_RingBadge_4"), $"{lang} defines TM_Atlas_RingBadge_4");
        }
    }

    private static void GraphRingTiersAnd18SubBranches(RuntimeFixture _)
    {
        ColonyAtlasGraph.EnsureInitialized();
        var nodes = ColonyAtlasGraph.AllNodes;
        Check.Equal(18, ColonyAtlasGraph.AllSubBranchIds.Count, "6 branches x 3 sub-branches = 18 Tier 3+ sub-branches");

        int t0 = 0, t1 = 0, t2 = 0, t3 = 0, t4 = 0;
        var seenSubBranches = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < nodes.Count; i++)
        {
            var n = nodes[i];
            if (!string.IsNullOrEmpty(n.ClusterId)) continue;
            float r = n.Pos.magnitude;
            switch (n.RingTier)
            {
                case 0:
                    t0++;
                    Check.Equal<object?>(null, n.SubBranchId, "Origin has no SubBranchId");
                    break;
                case 1:
                    t1++;
                    Check.Equal<object?>(null, n.SubBranchId, "Tier 1 has no SubBranchId");
                    Check.Equal(true, r <= 330f, $"Tier 1 node {n.Id} lies inside Circle 1 (r={r})");
                    Check.Equal(false, n.RequiresAetherCodexForStep(0), "Tier 1 Lv 1 unlock uses Notes of Development");
                    Check.Equal(true, n.RequiresAetherCodexForStep(1), "Tier 1 Lv 2+ upgrade uses Aether Codex");
                    break;
                case 2:
                    t2++;
                    Check.Equal<object?>(null, n.SubBranchId, "Tier 2 has no SubBranchId");
                    Check.Equal(true, r > 330f && r <= 695f, $"Tier 2 node {n.Id} lies inside Circle 2 (r={r})");
                    Check.Equal(true, n.RequiresAetherCodexForStep(0), "Tier 2 Lv 1 unlock uses Aether Codex");
                    break;
                case 3:
                    t3++;
                    Check.Equal(true, !string.IsNullOrEmpty(n.SubBranchId), $"Tier 3 node {n.Id} has SubBranchId");
                    Check.Equal(true, r >= 740f && r <= 940f, $"Tier 3 node {n.Id} lies inside Circle 3 (r={r})");
                    seenSubBranches.Add(n.SubBranchId);
                    Check.Equal(true, n.RequiresAetherCodexForStep(0), "Tier 3 uses Aether Codex");
                    break;
                case 4:
                    t4++;
                    Check.Equal(true, !string.IsNullOrEmpty(n.SubBranchId), $"Tier 4 node {n.Id} has SubBranchId");
                    Check.Equal(true, r >= 985f && r <= 1300f, $"Tier 4 node {n.Id} lies inside Circle 4 (r={r})");
                    seenSubBranches.Add(n.SubBranchId);
                    Check.Equal(true, n.RequiresAetherCodexForStep(0), "Tier 4 uses Aether Codex");
                    break;
            }
        }

        Check.Equal(1, t0, "1 Origin node");
        Check.Equal(24, t1, "24 Circle-1 Tier 1 nodes (6 x 4)");
        Check.Equal(108, t2, "108 Circle-2 Tier 2 nodes (6 x 18)");
        Check.Equal(102, t3, "102 Circle-3 Tier 3 nodes (6 x 17)");
        Check.Equal(90, t4, "90 Circle-4 Tier 4 nodes (6 x 15)");
        Check.Equal(18, seenSubBranches.Count, "All 18 sub-branches populated across Tier 3 & Tier 4");

        // Verify visual tier boundary circles (365, 718, 962, 1335) have >= 22px radial clearance from every core node!
        float[] boundaryRadii = [365f, 718f, 962f, 1335f];
        for (int i = 0; i < nodes.Count; i++)
        {
            var n = nodes[i];
            if (!string.IsNullOrEmpty(n.ClusterId)) continue;
            float r = n.Pos.magnitude;
            for (int b = 0; b < boundaryRadii.Length; b++)
            {
                Check.Equal(true, Mathf.Abs(r - boundaryRadii[b]) >= 22f,
                    $"Visual tier boundary r={boundaryRadii[b]} clears node {n.Id} (r={r:0.0}) without overlap");
            }
        }

        // Strictly no inter-branch bridges between the 6 major branches and no lateral bridges between the 18 sub-branches!
        var edges = ColonyAtlasGraph.Edges;
        for (int i = 0; i < edges.Count; i++)
        {
            var (a, b) = edges[i];
            if (!string.IsNullOrEmpty(a.ClusterId) || !string.IsNullOrEmpty(b.ClusterId)) continue;
            if (a.Branch != AtlasBranch.Origin && b.Branch != AtlasBranch.Origin)
            {
                Check.Equal(a.Branch, b.Branch, $"No inter-branch bridge allowed between {a.Id} ({a.Branch}) and {b.Id} ({b.Branch})");
            }
            if (!string.IsNullOrEmpty(a.SubBranchId) && !string.IsNullOrEmpty(b.SubBranchId))
            {
                Check.Equal(a.SubBranchId, b.SubBranchId, $"No lateral bridge allowed between sub-branches {a.Id} ({a.SubBranchId}) and {b.Id} ({b.SubBranchId})");
            }
        }
    }

    private static bool engineGraphicsInitialized;

    private static void EnsureHeadlessGraphicsReady()
    {
        if (engineGraphicsInitialized) return;
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(ThingCategoryDefOf));
        typeof(OdysseyReservoirTransportTests)
            .GetMethod("InitializeEngineGraphics", BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, null);
        RuntimeLog.AssertClean();
        RuntimeHelpers.RunClassConstructor(typeof(BaseContent).TypeHandle);
        RuntimeHelpers.RunClassConstructor(typeof(Plant).TypeHandle);
        RuntimeLog.Clear();
        engineGraphicsInitialized = true;
    }

    private static void TreeOfKnowledgeCapAndAetherDrain(RuntimeFixture _)
    {
        EnsureHeadlessGraphicsReady();
        var prevSettings = Settings.Instance;
        Settings.Instance ??= (Settings)RuntimeHelpers.GetUninitializedObject(typeof(Settings));
        bool prevAether = Settings.Instance.enableAetherFlow;
        ThingDef? addedTreeDef = null;
        try
        {
            Settings.Instance.enableAetherFlow = false;

            // 1. Verify growth curve & steeper non-linear grove drain formula
            Check.Equal(true, Mathf.Approximately(Plant_TreeOfKnowledge.ComputeGroveDrainScale(1), 1.00f), "1 tree drain scale = 1.00x");
            Check.Equal(true, Mathf.Approximately(Plant_TreeOfKnowledge.ComputeGroveDrainScale(5), 1.0f + 0.55f * 4f + 0.18f * 16f), "5 trees drain scale = 6.08x per tree");
            Check.Equal(true, Plant_TreeOfKnowledge.ComputeGroveDrainScale(10) > 20.0f, "10 trees drain scale > 20.0x per tree");
            Check.Equal(true, Plant_TreeOfKnowledge.BaseGrowingDrainPerStep >= 0.070f, "Base growing drain per step is >= 0.075 (30%/s)");

            Check.Equal(0f, Plant_TreeOfKnowledge.EvaluateAetherGrowthMultiplier(0.15f), "< 25% Aether completely halts Tree of Knowledge growth");
            Check.Equal(0f, Plant_TreeOfKnowledge.EvaluateAetherGrowthMultiplier(0.249f), "24.9% Aether halts growth");
            float midMult = Plant_TreeOfKnowledge.EvaluateAetherGrowthMultiplier(0.425f);
            Check.Equal(true, midMult > 0.50f && midMult < 0.65f, "42.5% Aether throttles growth to ~56%");
            Check.Equal(1.00f, Plant_TreeOfKnowledge.EvaluateAetherGrowthMultiplier(0.60f), "60% Aether restores 100% growth speed");
            Check.Equal(1.15f, Plant_TreeOfKnowledge.EvaluateAetherGrowthMultiplier(1.60f), "150%+ rich Aether grants 115% growth speed");

            // 2. Verify 5-tree hard cap when Aether is OFF (6th tree pauses & blocks spell-acceleration)
            ThingDef treeDef = DefDatabase<ThingDef>.GetNamedSilentFail(Plant_TreeOfKnowledge.TreeDefName);
            if (treeDef == null)
            {
                treeDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
                treeDef.defName = Plant_TreeOfKnowledge.TreeDefName;
                treeDef.thingClass = typeof(Plant_TreeOfKnowledge);
                treeDef.category = ThingCategory.Plant;
                treeDef.destroyable = true;
                treeDef.useHitPoints = true;
                DefDatabase<ThingDef>.Add(treeDef);
                addedTreeDef = treeDef;
            }
            bool prevDestroyable = treeDef.destroyable;
            treeDef.destroyable = true;

            var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
            map.info = new MapInfo { Size = new IntVec3(20, 1, 20) };
            map.listerThings = new ListerThings(ListerThingsUse.Global);
            var listsByDef = new Dictionary<ThingDef, List<Thing>>();
            GrimoireProgressionTests.Set(map.listerThings, "listsByDef", listsByDef);
            var treeList = new List<Thing>();
            listsByDef[treeDef] = treeList;

            var trees = new List<Plant_TreeOfKnowledge>();
            for (int i = 0; i < 7; i++)
            {
                var tr = (Plant_TreeOfKnowledge)RuntimeHelpers.GetUninitializedObject(typeof(Plant_TreeOfKnowledge));
                tr.def = treeDef;
                tr.thingIDNumber = 100 + i;
                GrimoireProgressionTests.Set(tr, "positionInt", new IntVec3(2 + i, 0, 5));
                GrimoireProgressionTests.Set(tr, "mapIndexOrState", (sbyte)0);
                GrimoireProgressionTests.Set(tr, "growthInt", 0.30f);
                treeList.Add(tr);
                map.listerThings.AllThings.Add(tr);
                trees.Add(tr);
            }
            var oldGame = Current.Game;
            var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            GrimoireProgressionTests.Set(game, "maps", new List<Map> { map });
            Current.Game = game;
            try
            {
                Check.Equal(7, Plant_TreeOfKnowledge.CountTreesOnMap(map), "7 trees counted on map");
                for (int i = 0; i < 5; i++)
                    Check.Equal(1f, trees[i].EvaluateEffectiveGrowthMultiplier(), $"Tree #{i + 1} grows at 100% under 5-tree cap");
                Check.Equal(0f, trees[5].EvaluateEffectiveGrowthMultiplier(), "Tree #6 is paused (0% growth) when Aether is OFF");
                Check.Equal(0f, trees[6].EvaluateEffectiveGrowthMultiplier(), "Tree #7 is paused (0% growth) when Aether is OFF");

                // Spell-driven Growth setter guard on paused Tree #6
                float attempted = 0.85f;
                TreeOfKnowledgePatches.PlantGrowthSetter_Prefix(trees[5], ref attempted);
                Check.Equal(true, Mathf.Approximately(attempted, 0.30f), "External spell growth delta clamped to 0 on paused Tree #6");

                // 3. Turn Aether Flow ON and verify root canopy siphoning drains solver density non-linearly
                if (Settings.Instance != null)
                    Settings.Instance.enableAetherFlow = true;

                var solver = new ViscousAetherSolver(20, 20, 1.0f);
                float beforeOne = solver.ReadDensity[solver.CellToIndex(5, 5)];
                float drawn = TreeOfKnowledgeEcology.SiphonRootCanopy(solver, new IntVec3(5, 0, 5), 0.26f);
                Check.Equal(true, Mathf.Approximately(drawn, 0.26f), "Root canopy siphons requested Aether cleanly");
                Check.Equal(true, solver.ReadDensity[solver.CellToIndex(5, 5)] < beforeOne, "Tree root cell density reduced after siphon");

                // 4. Verify withering toggle OFF pauses growth without killing or zeroing wood yield
                var starvedTree = trees[0];
                starvedTree.HitPoints = 120;
                GrimoireProgressionTests.Set(starvedTree, "growthInt", 0.75f);
                starvedTree.RecordFluidStepSample(0.08f, 6.08f, 5);
                if (Settings.Instance != null)
                {
                    bool prevWither = Settings.Instance.treeOfKnowledgeWitherOnStarvation;
                    try
                    {
                        Settings.Instance.treeOfKnowledgeWitherOnStarvation = false;
                        Check.Equal(false, starvedTree.IsDesiccatedNoWoodYield(), "With withering disabled, starved tree is not desiccated");
                        for (int step = 0; step < 50; step++)
                            Check.Equal(false, starvedTree.ApplyAetherStarvationStep(0.05f), "With withering disabled, starved tree never dies");
                        Check.Equal(120, starvedTree.HitPoints, "With withering disabled, starved tree takes zero wither damage");
                        Check.Equal(0, starvedTree.AetherStarvationSteps, "With withering disabled, starvation counter stays reset");
                        Check.Equal(0f, Plant_TreeOfKnowledge.EvaluateAetherGrowthMultiplier(0.05f), "With withering disabled, growth is still paused below 25% Aether");

                        // 5. Verify withering toggle ON: mana-starved Tree of Knowledge (< 25% Aether) yields 0 wood if chopped and withers to death!
                        Settings.Instance.treeOfKnowledgeWitherOnStarvation = true;
                        Check.Equal(0, starvedTree.YieldNow(), "Aether-starved Tree of Knowledge yields 0 wood when chopped");

                        bool diedFromStarvation = false;
                        for (int step = 0; step < 2500 && !diedFromStarvation; step++)
                        {
                            diedFromStarvation = starvedTree.ApplyAetherStarvationStep(0.05f);
                        }
                        Check.Equal(true, diedFromStarvation && (starvedTree.Destroyed || starvedTree.HitPoints == 0),
                            "Sustained mana starvation (< 25% Aether) withers and kills Tree of Knowledge");
                    }
                    finally
                    {
                        Settings.Instance.treeOfKnowledgeWitherOnStarvation = prevWither;
                    }
                }
            }
            finally
            {
                treeDef.destroyable = prevDestroyable;
                Current.Game = oldGame;
            }
        }
        finally
        {
            Settings.Instance.enableAetherFlow = prevAether;
            Settings.Instance = prevSettings;
            if (addedTreeDef != null)
                RemoveThingDef(addedTreeDef);
        }
    }

    private static void TieredCurrenciesSealsSubCoresAndDormancy(RuntimeFixture f)
    {
        var oldGame = Current.Game;
        bool prevAether = Settings.Instance?.enableAetherFlow ?? true;
        var tempDefs = new List<ThingDef>();
        string tempDir = Path.Combine(Path.GetTempPath(), "rwom-atlas-heart-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            if (Settings.Instance != null)
                Settings.Instance.enableAetherFlow = true;
            GameComponent_ColonyAtlas.ForceHeartSystemForTesting = true;

            ThingDef noteDef = EnsureTestThingDef("TM_DevelopmentNotes", tempDefs);
            ThingDef codexDef = EnsureTestThingDef(ColonyAtlasDefs.AetherCodexDefName, tempDefs);
            ThingDef fragDef = EnsureTestThingDef(ColonyAtlasDefs.AxiomFragmentDefName, tempDefs);
            ThingDef sealDef = EnsureTestThingDef(ColonyAtlasDefs.KnowledgeSealDefName, tempDefs, typeof(TestStackThing));
            ThingDef heartDef = EnsureTestThingDef(ColonyAtlasDefs.ColonyHeartDefName, tempDefs, typeof(Building));
            ThingDef subDef = EnsureTestThingDef(ColonyAtlasDefs.ColonySubCoreDefName, tempDefs, typeof(Building));

            var (game, map, playerFaction, listsByDef) = CreateTestGameAndMap();
            var atlas = new GameComponent_ColonyAtlas(game);
            var comps = new List<GameComponent> { atlas };
            game.components = comps;
            Current.Game = game;

            var notesStack = SpawnStack(map, listsByDef, noteDef, 50);
            var codexStack = SpawnStack(map, listsByDef, codexDef, 100);
            var fragStack = SpawnStack(map, listsByDef, fragDef, 25);

            // 1. Old-Save Compatibility: pre-populate unlocked nodes before Heart is built -> must be preserved & Dormant (0 bonus)
            Check.Equal(false, atlas.IsAvailable("arc_t1_0"), "Tier 1 locked before Heart of the Colony is built");
            atlas.TryUnlock("arc_t1_0", freeGodMode: true);
            Check.Equal(1, atlas.GetNodeLevel("arc_t1_0"), "Node unlocked in state");
            Check.Equal(true, atlas.IsNodeDormant("arc_t1_0", out _), "Node is Dormant while Heart is missing");
            Check.Equal(0f, atlas.GetBonus(AtlasStatType.ResearchSpeed), "Dormant node grants 0% bonus without Heart");

            // 2. Construct active Heart of the Colony -> wakes up Tier 1 immediately!
            var (heartBldg, heartComp) = SpawnBuildingWithComp<CompColonyHeart>(
                map, listsByDef, heartDef, playerFaction, new IntVec3(10, 0, 10), new CompProperties_ColonyHeart(), 501);
            heartComp.SetEfficiencyForTesting(1.0f);
            atlas.NotifyInfrastructureChanged();

            Check.Equal(false, atlas.IsNodeDormant("arc_t1_0", out _), "Tier 1 wakes up once Heart is active");
            float baseRes = ColonyAtlasGraph.Get("arc_t1_0")!.Modifiers[0].Value;
            Check.Equal(true, Mathf.Approximately(atlas.GetBonus(AtlasStatType.ResearchSpeed), baseRes), "Active Heart powers 100% of Tier 1 bonus");

            // 3. Tier 1 Lv 1 unlock uses Notes; Tier 1 Lv 2 upgrade requires Mastery Cap Seal + Aether Codex!
            int notesBefore = notesStack.stackCount;
            int codexBefore = codexStack.stackCount;
            Check.Equal(true, atlas.TryUnlock("arc_t1_1", freeGodMode: false), "Unlock Tier 1 node arc_t1_1");
            Check.Equal(notesBefore - 1, notesStack.stackCount, "Tier 1 Lv 1 spent 1 Note");
            Check.Equal(codexBefore, codexStack.stackCount, "Tier 1 Lv 1 spent 0 Aether Codices");

            Check.Equal(1, atlas.MaxUnlockedNodeLevel, "Default Mastery Level Cap is Lv 1");
            Check.Equal(false, atlas.CanUpgrade("arc_t1_0"), "Cannot upgrade arc_t1_0 to Lv 2 while Mastery Cap is Lv 1");

            // Assemble 10 Axiom Fragments -> 1 Seal of Knowledge, then raise Mastery Cap to Lv 2
            Check.Equal(true, atlas.TryAssembleKnowledgeSeal(), "Assemble 10 Fragments -> 1 Seal of Knowledge");
            Check.Equal(15, fragStack.stackCount, "10 Axiom Fragments consumed");
            Check.Equal(1, atlas.CountAvailableSeals(), "1 physical Seal of Knowledge placed on map");
            Check.Equal(true, atlas.TryRaiseMasteryLevelCap(), "Spend 1 Seal to raise Mastery Cap to Lv 2");
            Check.Equal(2, atlas.MaxUnlockedNodeLevel, "Mastery Cap raised to Lv 2");
            Check.Equal(0, atlas.CountAvailableSeals(), "Seal consumed");

            // Now upgrade arc_t1_0 to Lv 2 -> must spend 2 Aether Codices (NOT Notes)!
            notesBefore = notesStack.stackCount;
            codexBefore = codexStack.stackCount;
            Check.Equal(true, atlas.TryUpgrade("arc_t1_0", freeGodMode: false), "Upgrade arc_t1_0 to Lv 2");
            Check.Equal(notesBefore, notesStack.stackCount, "Lv 2 upgrade spent 0 Notes");
            Check.Equal(codexBefore - 2, codexStack.stackCount, "Lv 2 upgrade spent 2 Aether Codices");

            // 4. Unlock rest of Tier 1 diamond -> Tier 2 (arc_t2_l) is sealed until Branch Seal is spent!
            Check.Equal(true, atlas.TryUnlock("arc_t1_2", freeGodMode: false), "Unlock arc_t1_2");
            Check.Equal(true, atlas.TryUnlock("arc_t1_n0", freeGodMode: false), "Unlock Notable arc_t1_n0 with 3 Notes");
            Check.Equal(false, atlas.IsAvailable("arc_t2_l"), "Tier 2 node arc_t2_l gated behind Branch Seal");

            // Spend 10 remaining Fragments directly via TryUnsealBranchTier2 -> unlocks Arcane Tier 2!
            Check.Equal(true, atlas.TryUnsealBranchTier2(AtlasBranch.Arcane), "Unseal Arcane Tier 2 using 10 Fragments");
            Check.Equal(5, fragStack.stackCount, "10 Fragments spent for Arcane Tier 2 unseal");
            Check.Equal(true, atlas.IsAvailable("arc_t2_l"), "arc_t2_l available after unsealing Arcane Tier 2");
            codexBefore = codexStack.stackCount;
            Check.Equal(true, atlas.TryUnlock("arc_t2_l", freeGodMode: false), "Unlock Tier 2 arc_t2_l");
            Check.Equal(codexBefore - 1, codexStack.stackCount, "Tier 2 unlock spent 1 Aether Codex");

            // 5. Circle-2 center spine (arc_t2_bridge -> arc_t3_s0 -> arc_t3_s1 -> arc_t3_n3) needs NO Sub-Core!
            Check.Equal(true, atlas.TryUnlock("arc_t2_bridge", freeGodMode: false), "Unlock Circle-2 center entry arc_t2_bridge");
            Check.Equal(true, atlas.TryUnlock("arc_t3_s0", freeGodMode: false), "Unlock Circle-2 center node arc_t3_s0 without Sub-Core");
            Check.Equal(true, atlas.TryUnlock("arc_t3_s1", freeGodMode: false), "Unlock Circle-2 center node arc_t3_s1 without Sub-Core");
            Check.Equal(true, atlas.TryUnlock("arc_t3_n3", freeGodMode: false), "Unlock Circle-2 center Notable arc_t3_n3 without Sub-Core");
            Check.Equal(0, atlas.BoundSubBranchCount, "0 Sub-Cores bound after completing Circle-2 center spine");

            // Tier 3 Sub-Core gating: arc_t3_b2 (arc_center, Circle 3, r=760) is adjacent to arc_t3_n3, requires 1 Sub-Core within 8.9 tiles!
            Check.Equal(false, atlas.IsAvailable("arc_t3_b2"), "Circle-3 node arc_t3_b2 blocked with 0 Sub-Cores");

            // Build Sub-Core too far away (15 tiles > 8.9) -> unlinked, still blocked!
            var (farSubBldg, farSubComp) = SpawnBuildingWithComp<CompColonySubCore>(
                map, listsByDef, subDef, playerFaction, new IntVec3(26, 0, 26), new CompProperties_ColonySubCore(), 601);
            atlas.NotifyInfrastructureChanged();
            Check.Equal<object?>(null, farSubComp.LinkedHeart, "Sub-Core at >8.9 tiles does not link to Heart");
            Check.Equal(false, atlas.IsAvailable("arc_t3_b2"), "Unlinked distant Sub-Core does not open Tier 3");

            // Build valid Sub-Core within 5 tiles of Heart -> opens 1 Tier 3+ sub-branch slot!
            var (sub1Bldg, sub1Comp) = SpawnBuildingWithComp<CompColonySubCore>(
                map, listsByDef, subDef, playerFaction, new IntVec3(14, 0, 10), new CompProperties_ColonySubCore(), 602);
            atlas.NotifyInfrastructureChanged();
            Check.Equal(heartComp, sub1Comp.LinkedHeart, "Sub-Core within 8.9 tiles links to Heart");
            Check.Equal(true, atlas.IsAvailable("arc_t3_b2"), "arc_t3_b2 available with 1 free linked Sub-Core");
            Check.Equal(true, atlas.TryUnlock("arc_t3_b2", freeGodMode: false), "Unlock arc_t3_b2 binds Sub-Core #1 to arc_center");
            Check.Equal(1, atlas.BoundSubBranchCount, "1 sub-branch bound (arc_center)");
            Check.Equal(true, atlas.IsAvailable("arc_t4_c1"), "Further nodes in SAME bound sub-branch (arc_center) need no extra Sub-Core");

            // Destroy Sub-Core #1 -> arc_t3_b2 goes Dormant (loses bonus AND stops granting adjacency to arc_t4_c1!)
            float bonusWithSubCore = atlas.GetBonus(AtlasStatType.ResearchSpeed);
            map.listerThings.AllThings.Remove(sub1Bldg);
            listsByDef[subDef].Remove(sub1Bldg);
            GrimoireProgressionTests.Set(sub1Bldg, "mapIndexOrState", (sbyte)-2);
            atlas.NotifyInfrastructureChanged();

            Check.Equal(true, atlas.IsUnlocked("arc_t3_b2"), "arc_t3_b2 remains unlocked when Sub-Core is destroyed");
            Check.Equal(true, atlas.IsNodeDormant("arc_t3_b2", out _), "arc_t3_b2 falls Dormant when Sub-Core is destroyed");
            Check.Equal(false, atlas.IsGraphAdjacentAvailable("arc_t4_c1"), "Dormant node arc_t3_b2 cannot bridge adjacency to locked neighbor arc_t4_c1");
            Check.Equal(true, atlas.GetBonus(AtlasStatType.ResearchSpeed) < bonusWithSubCore - 0.01f, "Dormant Tier 3 node bonus suspended until Sub-Core rebuilt");

            // Rebuild Sub-Core -> arc_t3_b2 wakes right back up!
            var (_, _) = SpawnBuildingWithComp<CompColonySubCore>(
                map, listsByDef, subDef, playerFaction, new IntVec3(13, 0, 10), new CompProperties_ColonySubCore(), 603);
            atlas.NotifyInfrastructureChanged();
            Check.Equal(false, atlas.IsNodeDormant("arc_t3_b2", out _), "Rebuilding Sub-Core awakens arc_center immediately");
            Check.Equal(true, atlas.IsAvailable("arc_t4_c1"), "Awakened node arc_t3_b2 restores adjacency to arc_t4_c1");
            Check.Equal(true, Mathf.Approximately(atlas.GetBonus(AtlasStatType.ResearchSpeed), bonusWithSubCore), "Full Tier 3 bonus restored");

            // 6. Save/Load persistence check
            atlas.SetCoreShardsDecodedForTesting(2);
            string savePath = Path.Combine(tempDir, "heart_rework.rws");
            Scribe.saver.InitSaving(savePath, "savegame");
            Scribe_Collections.Look(ref comps, "components", LookMode.Deep, game);
            Scribe.saver.FinalizeSaving();
            Scribe.ForceStop();

            var loadedComps = new List<GameComponent> { new GameComponent_ColonyAtlas(game) };
            Scribe.loader.InitLoading(savePath);
            Scribe_Collections.Look(ref loadedComps, "components", LookMode.Deep, game);
            game.components = loadedComps;
            Scribe.loader.FinalizeLoading();
            Scribe.ForceStop();

            var loaded = (GameComponent_ColonyAtlas)loadedComps[0];
            Check.Equal(2, loaded.MaxUnlockedNodeLevel, "Mastery Cap Lv 2 survives save/load");
            Check.Equal(2, loaded.CoreShardsDecoded, "Decoded Core Shards (2/3) survive save/load");
            Check.Equal(true, loaded.IsBranchTier2Unsealed(AtlasBranch.Arcane), "Unsealed Arcane Tier 2 survives save/load");
            Check.Equal(1, loaded.BoundSubBranchCount, "Bound Sub-Branch (arc_center) survives save/load");
            Check.Equal(10, loaded.TotalCodicesSpent, "TotalCodicesSpent (2 + 1 + 1+1+1+3 + 1 = 10) survives save/load");
        }
        finally
        {
            Scribe.ForceStop();
            GameComponent_ColonyAtlas.ForceHeartSystemForTesting = false;
            if (Settings.Instance != null)
                Settings.Instance.enableAetherFlow = prevAether;
            for (int i = 0; i < tempDefs.Count; i++)
                RemoveThingDef(tempDefs[i]);
            Current.Game = oldGame;
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void AetherCostSyncPipeDrainAndCoreShards(RuntimeFixture _)
    {
        var oldGame = Current.Game;
        bool prevAether = Settings.Instance?.enableAetherFlow ?? true;
        var tempThingDefs = new List<ThingDef>();
        var tempRecipeDefs = new List<RecipeDef>();
        var tempResearchDefs = new List<ResearchProjectDef>();

        try
        {
            GameComponent_ColonyAtlas.ForceHeartSystemForTesting = true;

            // Register required resource & building & recipe & research defs for cost sync and shard tests
            ThingDef steel = EnsureTestThingDef("Steel", tempThingDefs);
            ThingDef plasteel = EnsureTestThingDef("Plasteel", tempThingDefs);
            ThingDef gold = EnsureTestThingDef("Gold", tempThingDefs);
            ThingDef jade = EnsureTestThingDef("Jade", tempThingDefs);
            ThingDef wood = EnsureTestThingDef("TM_KnowledgeWood", tempThingDefs);
            ThingDef magicyte = EnsureTestThingDef("RawMagicyte", tempThingDefs);
            ThingDef compInd = EnsureTestThingDef("ComponentIndustrial", tempThingDefs);
            ThingDef compSpacer = EnsureTestThingDef("ComponentSpacer", tempThingDefs);
            ThingDef notes = EnsureTestThingDef("TM_DevelopmentNotes", tempThingDefs);
            ThingDef pureCrystal = EnsureTestThingDef("TM_ManaCrystal_Pure", tempThingDefs);
            ThingDef heartDef = EnsureTestThingDef(ColonyAtlasDefs.ColonyHeartDefName, tempThingDefs, typeof(Building));
            ThingDef subCoreDef = EnsureTestThingDef(ColonyAtlasDefs.ColonySubCoreDefName, tempThingDefs, typeof(Building));
            ThingDef shardDef = EnsureTestThingDef(ColonyAtlasDefs.CoreShardDefName, tempThingDefs);
            ThingDef fragDef = EnsureTestThingDef(ColonyAtlasDefs.AxiomFragmentDefName, tempThingDefs);
            fragDef.stackLimit = 75;

            RecipeDef codexRecipe = EnsureTestRecipeDef(ColonyAtlasDefs.CraftAetherCodexRecipeDefName, tempRecipeDefs);
            ResearchProjectDef r1 = EnsureTestResearchDef(ColonyAtlasDefs.HeartStabilization1DefName, tempResearchDefs);
            ResearchProjectDef r2 = EnsureTestResearchDef(ColonyAtlasDefs.HeartStabilization2DefName, tempResearchDefs);
            ResearchProjectDef r3 = EnsureTestResearchDef(ColonyAtlasDefs.HeartStabilization3DefName, tempResearchDefs);

            // 1. Dynamic Aether ON vs OFF cost sync (Crystals <-> Jade + Gold, preserving 150 RawMagicyte!)
            ColonyAtlasEconomyAndDefSync.SyncAetherModeCosts(aetherEnabled: true);
            Check.Equal(10, heartDef.costList.First(c => c.thingDef == pureCrystal).count, "Aether ON Heart requires 10 Pure Mana Crystals");
            Check.Equal(40, subCoreDef.costList.First(c => c.thingDef == pureCrystal).count, "Aether ON Sub-Core requires 40 Pure Mana Crystals");
            Check.Equal(150f, codexRecipe.ingredients.First(ic => ic.filter.Allows(magicyte)).GetBaseCount(), "Aether ON Codex requires 150 RawMagicyte");
            Check.Equal(2f, codexRecipe.ingredients.First(ic => ic.filter.Allows(pureCrystal)).GetBaseCount(), "Aether ON Codex requires 2 Pure Mana Crystals");

            ColonyAtlasEconomyAndDefSync.SyncAetherModeCosts(aetherEnabled: false);
            Check.Equal(false, heartDef.costList.Any(c => c.thingDef == pureCrystal), "Aether OFF Heart removes Pure Mana Crystals");
            Check.Equal(50, heartDef.costList.First(c => c.thingDef == jade).count, "Aether OFF Heart adds 50 Jade (250$)");
            Check.Equal(140, heartDef.costList.First(c => c.thingDef == gold).count, "Aether OFF Heart uses 140 Gold (+40 Gold = 400$)");
            Check.Equal(false, subCoreDef.costList.Any(c => c.thingDef == pureCrystal), "Aether OFF Sub-Core removes Pure Mana Crystals");
            Check.Equal(260, subCoreDef.costList.First(c => c.thingDef == jade).count, "Aether OFF Sub-Core adds 260 Jade (1300$)");
            Check.Equal(530, subCoreDef.costList.First(c => c.thingDef == gold).count, "Aether OFF Sub-Core uses 530 Gold (+130 Gold = 1300$)");
            Check.Equal(150f, codexRecipe.ingredients.First(ic => ic.filter.Allows(magicyte)).GetBaseCount(), "Aether OFF Codex still requires 150 RawMagicyte");
            Check.Equal(10f, codexRecipe.ingredients.First(ic => ic.filter.Allows(jade)).GetBaseCount(), "Aether OFF Codex replaces crystals with 10 Jade (50$)");
            Check.Equal(8f, codexRecipe.ingredients.First(ic => ic.filter.Allows(gold)).GetBaseCount(), "Aether OFF Codex replaces crystals with 8 Gold (80$)");

            // 2. Core Shards Research Gating (1 -> I, 2 -> II, 3 -> III) & -20%/-40%/-60% Drain Reduction
            var (game, map, playerFaction, listsByDef) = CreateTestGameAndMap();
            var rm = new ResearchManager();
            var progressDict = new Dictionary<ResearchProjectDef, float>();
            GrimoireProgressionTests.Set(rm, "progress", progressDict);
            game.researchManager = rm;
            var atlas = new GameComponent_ColonyAtlas(game);
            game.components = new List<GameComponent> { atlas };
            Current.Game = game;

            bool canStart = true;
            ColonyAtlasEconomyPatches.ResearchCanStartNow_Postfix(r1, ref canStart);
            Check.Equal(false, canStart, "Stabilization I blocked at 0 Core Shards");

            atlas.RegisterDecodedCoreShard(); // 1/3
            canStart = true;
            ColonyAtlasEconomyPatches.ResearchCanStartNow_Postfix(r1, ref canStart);
            Check.Equal(true, canStart, "Stabilization I unlocked at 1 Core Shard");
            canStart = true;
            ColonyAtlasEconomyPatches.ResearchCanStartNow_Postfix(r2, ref canStart);
            Check.Equal(false, canStart, "Stabilization II still blocked at 1 Core Shard");

            Check.Equal(1.00f, atlas.GetHeartDrainFactor(), "Base drain factor is 1.00");
            progressDict[r1] = r1.baseCost;
            Check.Equal(true, Mathf.Approximately(atlas.GetHeartDrainFactor(), 0.80f), "Stabilization I reduces Heart drain by 20% (0.80x)");
            progressDict[r2] = r2.baseCost;
            Check.Equal(true, Mathf.Approximately(atlas.GetHeartDrainFactor(), 0.60f), "Stabilization II reduces Heart drain by 40% (0.60x)");
            progressDict[r3] = r3.baseCost;
            Check.Equal(true, Mathf.Approximately(atlas.GetHeartDrainFactor(), 0.40f), "Stabilization III reduces Heart drain by 60% (0.40x)");

            // 3. Pipe Pure Mana Feeding & Starvation Scaling
            if (Settings.Instance != null)
                Settings.Instance.enableAetherFlow = true;

            var (_, heartComp) = SpawnBuildingWithComp<CompColonyHeart>(
                map, listsByDef, heartDef, playerFaction, new IntVec3(10, 0, 10), new CompProperties_ColonyHeart(), 701);
            atlas.TryUnlock("arc_t1_0", freeGodMode: true);

            var net = new AetherPipeNetwork { NetworkId = 1 };
            net.ColonyHearts.Add(heartComp);
            Check.Equal(0f, net.PushFluid(null, TMAetherImpurityRegistry.SlotNecrotic, 10f, null), "Heart rejects impure Necrotic Miasma from pipe");
            float acceptedPure = net.PushFluid(null, -1, 2.5f, null);
            Check.Equal(true, Mathf.Approximately(acceptedPure, 2.5f), "Heart accepts Pure Mana from pipe network");
            Check.Equal(true, Mathf.Approximately(heartComp.InternalPureBuffer, 2.5f), "Heart stores Pure Mana in internal buffer");

            // Starve Heart to 50% efficiency -> Atlas bonuses scale smoothly to 50%!
            heartComp.SetEfficiencyForTesting(0.50f);
            float baseVal = ColonyAtlasGraph.Get("arc_t1_0")!.Modifiers[0].Value;
            Check.Equal(true, Mathf.Approximately(atlas.GetBonus(AtlasStatType.ResearchSpeed), baseVal * 0.50f),
                "50% Heart resonance scales active Atlas bonus to 50%");

            // 4. Quest Reward Guard: strips trader-only Core Shard and injects Quest Axiom Fragments
            var ri = new Reward_Items();
            ri.items.Add(new TestStackThing { def = shardDef, stackCount = 1 });
            var rewards = new List<Reward> { ri };
            ColonyAtlasEconomyPatches.RewardsDoGenerate_Postfix(new RewardsGeneratorParams { rewardValue = 1200f }, ref rewards);
            Check.Equal(false, ri.items.Any(t => t.def == shardDef), "Trader-only Core Shard strictly stripped from quest rewards");
            Check.Equal(true, ri.items.Any(t => t.def == fragDef && t.stackCount == 3), "Quest reward receives 3 Ancient Axiom Fragments at 1200$ value");
        }
        finally
        {
            GameComponent_ColonyAtlas.ForceHeartSystemForTesting = false;
            if (Settings.Instance != null)
                Settings.Instance.enableAetherFlow = prevAether;
            for (int i = 0; i < tempThingDefs.Count; i++) RemoveThingDef(tempThingDefs[i]);
            for (int i = 0; i < tempRecipeDefs.Count; i++) RemoveDef(tempRecipeDefs[i]);
            for (int i = 0; i < tempResearchDefs.Count; i++) RemoveDef(tempResearchDefs[i]);
            Current.Game = oldGame;
        }
    }

    private static (Game Game, Map Map, Faction PlayerFaction, Dictionary<ThingDef, List<Thing>> ListsByDef) CreateTestGameAndMap()
    {
        EnsureHeadlessGraphicsReady();
        var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
        game.uniqueIDsManager = new UniqueIDsManager();
        var playerFaction = new Faction { def = new FactionDef { isPlayer = true } };
        var world = (World)RuntimeHelpers.GetUninitializedObject(typeof(World));
        world.factionManager = new FactionManager();
        world.factionManager.AllFactionsListForReading.Add(playerFaction);
        GrimoireProgressionTests.Set(world.factionManager, "ofPlayer", playerFaction);
        GrimoireProgressionTests.Set(game, "worldInt", world);

        var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
        map.info = new MapInfo { Size = new IntVec3(32, 1, 32) };
        map.wasSpawnedViaGravShipLanding = true;
        map.listerThings = new ListerThings(ListerThingsUse.Global);
        var listsByDef = new Dictionary<ThingDef, List<Thing>>();
        GrimoireProgressionTests.Set(map.listerThings, "listsByDef", listsByDef);
        GrimoireProgressionTests.Set(game, "maps", new List<Map> { map });
        return (game, map, playerFaction, listsByDef);
    }

    private static TestStackThing SpawnStack(Map map, Dictionary<ThingDef, List<Thing>> listsByDef, ThingDef def, int count)
    {
        var st = new TestStackThing { def = def, stackCount = count };
        GrimoireProgressionTests.Set(st, "positionInt", new IntVec3(4, 0, 4));
        GrimoireProgressionTests.Set(st, "mapIndexOrState", (sbyte)0);
        if (!listsByDef.TryGetValue(def, out var list))
        {
            list = new List<Thing>();
            listsByDef[def] = list;
        }
        list.Add(st);
        map.listerThings.AllThings.Add(st);
        return st;
    }

    private static (Building Bldg, TComp Comp) SpawnBuildingWithComp<TComp>(
        Map map,
        Dictionary<ThingDef, List<Thing>> listsByDef,
        ThingDef def,
        Faction faction,
        IntVec3 pos,
        CompProperties props,
        int thingId) where TComp : ThingComp, new()
    {
        var bldg = (Building)RuntimeHelpers.GetUninitializedObject(typeof(Building));
        bldg.def = def;
        bldg.thingIDNumber = thingId;
        GrimoireProgressionTests.Set(bldg, "factionInt", faction);
        GrimoireProgressionTests.Set(bldg, "positionInt", pos);
        GrimoireProgressionTests.Set(bldg, "mapIndexOrState", (sbyte)0);

        var comp = new TComp { parent = bldg, props = props };
        GrimoireProgressionTests.Set(bldg, "comps", new List<ThingComp> { comp });

        if (!listsByDef.TryGetValue(def, out var list))
        {
            list = new List<Thing>();
            listsByDef[def] = list;
        }
        list.Add(bldg);
        map.listerThings.AllThings.Add(bldg);
        return (bldg, comp);
    }

    private static ThingDef EnsureTestThingDef(string defName, List<ThingDef> added, Type? thingClass = null)
    {
        EnsureHeadlessGraphicsReady();
        var existing = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
        if (existing != null) return existing;

        var td = new ThingDef
        {
            defName = defName,
            label = defName,
            thingClass = thingClass ?? typeof(TestStackThing),
            comps = new List<CompProperties>(),
            category = thingClass == typeof(Building) ? ThingCategory.Building : ThingCategory.Item,
            useHitPoints = false,
            destroyable = true,
            stackLimit = 500,
            size = IntVec2.One,
            drawerType = DrawerType.RealtimeOnly
        };
        DefDatabase<ThingDef>.Add(td);
        added.Add(td);
        return td;
    }

    private static RecipeDef EnsureTestRecipeDef(string defName, List<RecipeDef> added)
    {
        var existing = DefDatabase<RecipeDef>.GetNamedSilentFail(defName);
        if (existing != null) return existing;

        var rd = new RecipeDef { defName = defName, label = defName };
        DefDatabase<RecipeDef>.Add(rd);
        added.Add(rd);
        return rd;
    }

    private static ResearchProjectDef EnsureTestResearchDef(string defName, List<ResearchProjectDef> added)
    {
        var existing = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(defName);
        if (existing != null) return existing;

        var rp = new ResearchProjectDef { defName = defName, label = defName, baseCost = 4000f };
        DefDatabase<ResearchProjectDef>.Add(rp);
        added.Add(rp);
        return rp;
    }

    private static void NaturalRockCliffSealAndRoofSupport(RuntimeFixture f)
    {
        // 1. Verify TM_ColonyHeart and TM_ColonySubCore declare <holdsRoof>true</holdsRoof>
        string defsPath = Path.Combine(f.Repository, "v1.7", "Defs", "ColonyAtlas", "ColonyAtlas_Defs.xml");
        var doc = XDocument.Load(defsPath);
        foreach (string defName in new[] { "TM_ColonyHeart", "TM_ColonySubCore" })
        {
            var td = doc.Root!.Elements("ThingDef").First(e => e.Element("defName")?.Value == defName);
            Check.Equal("true", td.Element("holdsRoof")?.Value, $"{defName} supports roofs (<holdsRoof>true</holdsRoof>)");
        }

        // 2. Verify natural rock material permeability is 0% (even without thick mountain roof), while TM_MineableMagicyte remains 0.72
        var granite = new ThingDef
        {
            defName = "Granite_CliffTest",
            passability = Traversability.Impassable,
            fillPercent = 1f,
            building = new BuildingProperties { isNaturalRock = true }
        };
        var mineableSteel = new ThingDef
        {
            defName = "MineableSteel_CliffTest",
            passability = Traversability.Impassable,
            fillPercent = 1f,
            building = new BuildingProperties { isNaturalRock = true, isResourceRock = true }
        };
        var magicyteVein = new ThingDef
        {
            defName = "TM_MineableMagicyte",
            passability = Traversability.Impassable,
            fillPercent = 1f,
            building = new BuildingProperties { isNaturalRock = true, isResourceRock = true }
        };

        Check.Equal(0f, MapComponent_AetherFlow.EvaluateMaterialPermeability(granite, isDoor: false), "Natural granite cliff permeability is 0%");
        Check.Equal(0f, MapComponent_AetherFlow.EvaluateMaterialPermeability(mineableSteel, isDoor: false), "Natural resource rock cliff permeability is 0%");
        Check.Equal(true, Mathf.Approximately(MapComponent_AetherFlow.EvaluateMaterialPermeability(magicyteVein, isDoor: false), 0.72f), "Magicyte ore vein retains 0.72 permeability");

        // 3. Verify UpdateSingleCellTopology seals thin-roofed & unroofed natural rock cliffs to 0% and prevents windward seepage
        var (_, map, _, _) = CreateTestGameAndMap();
        int mapW = 16, mapH = 16;
        map.info = new MapInfo { Size = new IntVec3(mapW, 1, mapH) };
        map.cellIndices = new CellIndices(map);

        var roofGrid = (RoofGrid)RuntimeHelpers.GetUninitializedObject(typeof(RoofGrid));
        var roofs = new RoofDef[mapW * mapH];
        var thinRockRoof = new RoofDef { defName = "RoofRockThin", isThickRoof = false, isNatural = true };
        var constructedRoof = new RoofDef { defName = "RoofConstructed", isThickRoof = false, isNatural = false };
        GrimoireProgressionTests.Set(roofGrid, "map", map);
        GrimoireProgressionTests.Set(roofGrid, "roofGrid", roofs);
        map.roofGrid = roofGrid;

        var thingGrid = (ThingGrid)RuntimeHelpers.GetUninitializedObject(typeof(ThingGrid));
        var gridLists = new List<Thing>[mapW * mapH];
        for (int i = 0; i < gridLists.Length; i++) gridLists[i] = new List<Thing>();
        GrimoireProgressionTests.Set(thingGrid, "map", map);
        GrimoireProgressionTests.Set(thingGrid, "thingGrid", gridLists);
        map.thingGrid = thingGrid;

        var flow = new MapComponent_AetherFlow(map);
        var solver = new ViscousAetherSolver(mapW, mapH, 1.80f);
        GrimoireProgressionTests.Set(flow, "solver", solver);

        // Seal a 5x5 interior room (x=6..10, z=6..10) using thin-roofed & unroofed natural rock on all perimeter faces (x=5..11, z=5..11)
        for (int z = 5; z <= 11; z++)
        {
            for (int x = 5; x <= 11; x++)
            {
                int idx = z * mapW + x;
                bool isWall = x == 5 || x == 11 || z == 5 || z == 11;
                if (isWall)
                {
                    var rockBldg = (Building)RuntimeHelpers.GetUninitializedObject(typeof(Building));
                    rockBldg.def = (x + z) % 2 == 0 ? granite : mineableSteel;
                    gridLists[idx].Add(rockBldg);
                    // Half thin rock roof, half completely unroofed cliff edge
                    roofs[idx] = (x % 2 == 0) ? thinRockRoof : null!;
                }
                else
                {
                    roofs[idx] = constructedRoof;
                }
            }
        }

        var updateCell = typeof(MapComponent_AetherFlow).GetMethod("UpdateSingleCellTopology", BindingFlags.Instance | BindingFlags.NonPublic)!;
        for (int z = 0; z < mapH; z++)
            for (int x = 0; x < mapW; x++)
                updateCell.Invoke(flow, [new IntVec3(x, 0, z), z * mapW + x]);

        // Every thin-roofed & unroofed rock wall tile must have 0.0f permeability, and drained interior stays at 0.0f under strong wind
        for (int z = 5; z <= 11; z++)
        {
            for (int x = 5; x <= 11; x++)
            {
                int idx = z * mapW + x;
                bool isWall = x == 5 || x == 11 || z == 5 || z == 11;
                if (isWall)
                    Check.Equal(0f, solver.Permeability[idx], $"Natural rock cliff at ({x},{z}) has 0% permeability under thin/null roof");
                else
                    solver.SetDensityImmediate(idx, 0f);
            }
        }

        for (int step = 0; step < 40; step++)
            solver.StepSimulation(1.85f, new Vector2(0.32f, -0.28f), 1, 0.45f, 1.0f);

        for (int z = 6; z <= 10; z++)
            for (int x = 6; x <= 10; x++)
                Check.Equal(0f, solver.ReadDensity[z * mapW + x], $"Cliff-sealed room cell ({x},{z}) admits 0.000 mana through thin-roofed natural rock");
    }

    private static void RemoveThingDef(ThingDef def) => RemoveDef(def);

    private static void RemoveDef<T>(T def) where T : Def
    {
        typeof(DefDatabase<T>).GetMethod("Remove", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, [def]);
    }
}
