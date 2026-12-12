using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using RimWorld;
using TorannMagic.ColonyAtlas;
using TorannMagic.Core.Atlas;
using UnityEngine;
using Verse;

namespace RWoM.RegressionTests;

internal static class ColonyAtlasClusterTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("ColonyAtlasCluster.CoreApiRegisterLayoutAndUnregister", CoreApiRegisterLayoutAndUnregister);
        yield return new("ColonyAtlasCluster.All8IntegrationClustersReachableAndNonOverlapping", All8IntegrationClustersReachableAndNonOverlapping);
        yield return new("ColonyAtlasCluster.UnlockBonusBridgeAndSaveSafety", UnlockBonusBridgeAndSaveSafety);
        yield return new("ColonyAtlasCluster.StandaloneCoreAndCanAccessGate", StandaloneCoreAndCanAccessGate);
        yield return new("ColonyAtlasCluster.MultiLevelUpgradeCostScalingSaveAndNoRefund", MultiLevelUpgradeCostScalingSaveAndNoRefund);
    }

    private static void CoreApiRegisterLayoutAndUnregister(RuntimeFixture f)
    {
        const string cid = "test_mod_cluster";
        AtlasClusterRegistry.UnregisterCluster(cid);
        try
        {
            int baseCount = ColonyAtlasGraph.AllNodes.Count;
            Check.Equal(325, baseCount, "baseline Colony Atlas has 325 nodes");

            var spec = AtlasClusterBuilder.Create(
                    cid, "TM_Test_Cluster", "Test Satellite", "Test Mod",
                    AtlasAnchorBranch.Arcane, new Color(0.5f, 0.8f, 1f))
                .AddNode("gate", AtlasClusterNodeTier.Minor, null, "Gate", 0f, 0f, 1,
                    statMods: [new AtlasExternalStatMod("ResearchSpeed", 0.04f)])
                .AddNode("apex", AtlasClusterNodeTier.Keystone, null, "Apex", 120f, 0f, 5,
                    customMods: [new AtlasCustomEffectMod("test.custom.power", 0.25f, fallbackLabel: "Custom Power")])
                .Link("gate", "apex")
                .Register();

            Check.Equal(baseCount + 2, ColonyAtlasGraph.AllNodes.Count, "registering a 2-node cluster expands graph dynamically");
            Check.Equal(1, ColonyAtlasGraph.Clusters.Count, "cluster placement recorded");

            var gate = ColonyAtlasGraph.Get(spec.FullNodeId("gate"));
            var apex = ColonyAtlasGraph.Get(spec.FullNodeId("apex"));
            Check.Equal(true, gate != null && apex != null, "satellite nodes present in graph");
            Check.Equal(true, gate!.Neighbors.Contains("arc_t4_k2"), "single cluster on Arcane attaches to arc_t4_k2");
            Check.Equal(true, gate.Neighbors.Contains(apex!.Id), "internal link connects gate to apex");
            Check.Equal(true, Vector2.Distance(gate.Pos, apex.Pos) > 100f, "local radial offset projects into world space");

            Check.Equal(true, AtlasClusterRegistry.UnregisterCluster(cid), "unregister returns true");
            Check.Equal(baseCount, ColonyAtlasGraph.AllNodes.Count, "graph shrinks back cleanly on unregister");
        }
        finally
        {
            AtlasClusterRegistry.UnregisterCluster(cid);
        }
    }

    private static void All8IntegrationClustersReachableAndNonOverlapping(RuntimeFixture f)
    {
        var asm = Assembly.LoadFrom(Environment.GetEnvironmentVariable("RWOM_INTEGRATIONS_ASSEMBLY")!);
        var type = asm.GetType("TorannMagic.Integrations.ColonyAtlasClusters", true)!;

        string[] methods =
        [
            "RegisterCombatExtended",
            "RegisterVanillaPsycastsExpanded",
            "RegisterGravshipOdyssey",
            "RegisterKureClassExpansion",
            "RegisterRoyalty",
            "RegisterGiddyUp",
            "RegisterSimpleSidearms",
            "RegisterJewelry",
        ];
        string[] ids = ["ce", "vpe", "vge", "kure", "royalty", "giddyup", "sidearms", "jewelry"];

        foreach (var id in ids) AtlasClusterRegistry.UnregisterCluster(id);
        try
        {
            foreach (var m in methods)
                type.GetMethod(m, BindingFlags.Public | BindingFlags.Static)!.Invoke(null, null);

            Check.Equal(8, ColonyAtlasGraph.Clusters.Count, "all 8 integration clusters registered");
            Check.Equal(325 + 7 * 9 + 13, ColonyAtlasGraph.AllNodes.Count, "all 76 integration cluster nodes added (7x9 + 13 Royalty)");

            // Verify standalone vs anchored split
            string[] standaloneIds = ["ce", "vpe", "vge", "royalty", "jewelry"];
            string[] anchoredIds = ["kure", "giddyup", "sidearms"];
            foreach (var sid in standaloneIds)
            {
                var cl = ColonyAtlasGraph.GetCluster(sid)!;
                Check.Equal(AtlasClusterAccessMode.Standalone, cl.Spec.AccessMode, $"{sid} is Standalone");
                Check.Equal(true, ColonyAtlasGraph.Get(cl.EntryNodeId)!.IsStandaloneEntry, $"{sid} entry marked IsStandaloneEntry");
            }
            foreach (var aid in anchoredIds)
            {
                var cl = ColonyAtlasGraph.GetCluster(aid)!;
                Check.Equal(AtlasClusterAccessMode.AnchoredToBranch, cl.Spec.AccessMode, $"{aid} is AnchoredToBranch");
                Check.Equal(false, ColonyAtlasGraph.Get(cl.EntryNodeId)!.IsStandaloneEntry, $"{aid} entry is not standalone");
            }

            // BFS reachability from origin + all standalone cores
            var visited = new HashSet<string>(StringComparer.Ordinal) { ColonyAtlasGraph.OriginId };
            var queue = new Queue<string>();
            queue.Enqueue(ColonyAtlasGraph.OriginId);
            foreach (var cl in ColonyAtlasGraph.Clusters)
            {
                if (cl.Spec.AccessMode == AtlasClusterAccessMode.Standalone && visited.Add(cl.EntryNodeId))
                    queue.Enqueue(cl.EntryNodeId);
            }
            while (queue.Count > 0)
            {
                var cur = ColonyAtlasGraph.Get(queue.Dequeue());
                if (cur == null) continue;
                foreach (var nId in cur.Neighbors)
                {
                    if (visited.Add(nId))
                        queue.Enqueue(nId);
                }
            }
            Check.Equal(ColonyAtlasGraph.AllNodes.Count, visited.Count, "every core and satellite node is reachable from origin or its standalone core");

            // Check no two satellite nodes overlap
            var satNodes = ColonyAtlasGraph.AllNodes.Where(n => !string.IsNullOrEmpty(n.ClusterId)).ToList();
            float minDist = float.MaxValue;
            for (int i = 0; i < satNodes.Count; i++)
            {
                for (int j = i + 1; j < satNodes.Count; j++)
                {
                    float d = Vector2.Distance(satNodes[i].Pos, satNodes[j].Pos);
                    if (d < minDist) minDist = d;
                }
            }
            Check.Equal(true, minDist >= 45f, $"satellite nodes must not overlap (minDist={minDist:0.0})");
        }
        finally
        {
            foreach (var id in ids) AtlasClusterRegistry.UnregisterCluster(id);
        }
    }

    private static void UnlockBonusBridgeAndSaveSafety(RuntimeFixture f)
    {
        const string cid = "bridge_test";
        AtlasClusterRegistry.UnregisterCluster(cid);
        var oldGame = Current.Game;
        int stateEvents = 0;
        Action onChanged = () => stateEvents++;
        AtlasClusterRegistry.OnAtlasStateChanged += onChanged;
        try
        {
            var spec = AtlasClusterBuilder.Create(
                    cid, null, "Bridge Test", "Test Mod",
                    AtlasAnchorBranch.Craft, Color.cyan)
                .AddNode("gate", AtlasClusterNodeTier.Minor, null, "Gate", 0f, 0f, 1,
                    statMods: [new AtlasExternalStatMod("WorkSpeedGlobal", 0.05f)],
                    customMods: [new AtlasCustomEffectMod("bridge.eff", 0.12f, fallbackLabel: "Bridge Eff")])
                .Register();

            var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            game.components = new List<GameComponent>();
            var atlas = new GameComponent_ColonyAtlas(game);
            game.components.Add(atlas);
            Current.Game = game;

            // Unlock shortest path from origin to crf_t4_k2 -> ext_bridge_test_gate
            string targetId = spec.FullNodeId("gate");
            var parent = new Dictionary<string, string>(StringComparer.Ordinal);
            var q = new Queue<string>();
            q.Enqueue(ColonyAtlasGraph.OriginId);
            parent[ColonyAtlasGraph.OriginId] = "";
            while (q.Count > 0)
            {
                string cur = q.Dequeue();
                if (cur == targetId) break;
                foreach (var nId in ColonyAtlasGraph.Get(cur)!.Neighbors)
                {
                    if (parent.ContainsKey(nId)) continue;
                    parent[nId] = cur;
                    q.Enqueue(nId);
                }
            }
            var path = new List<string>();
            for (string c = targetId; !string.IsNullOrEmpty(c); c = parent[c])
                path.Add(c);
            path.Reverse();

            foreach (var nodeId in path.Skip(1))
                Check.Equal(true, atlas.TryUnlock(nodeId, freeGodMode: true), $"unlock {nodeId}");

            Check.Equal(true, AtlasClusterRegistry.IsClusterNodeUnlocked(cid, "gate"), "Core bridge reports satellite node unlocked");
            Check.Equal(true, Mathf.Approximately(AtlasClusterRegistry.GetCustomBonus("bridge.eff"), 0.12f), "Core bridge reports custom bonus");
            Check.Equal(true, Mathf.Approximately(atlas.GetExternalStatBonus("WorkSpeedGlobal", AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists), 0.05f), "External StatDef bonus cached");
            Check.Equal(true, stateEvents > 0, "OnAtlasStateChanged fired on unlock");

            // Simulate third-party mod removal: unregistering cluster must not crash GetBonus / RebuildCache
            AtlasClusterRegistry.UnregisterCluster(cid);
            Check.Equal(true, Mathf.Approximately(AtlasClusterRegistry.GetCustomBonus("bridge.eff"), 0f), "removed cluster bonus drops cleanly to 0");
            Check.Equal(true, atlas.GetBonus(AtlasStatType.WorkSpeedGlobal) >= 0f, "core bonuses remain intact after mod removal");
        }
        finally
        {
            AtlasClusterRegistry.OnAtlasStateChanged -= onChanged;
            AtlasClusterRegistry.UnregisterCluster(cid);
            Current.Game = oldGame;
        }
    }

    private static void StandaloneCoreAndCanAccessGate(RuntimeFixture f)
    {
        const string cid = "standalone_gate_test";
        AtlasClusterRegistry.UnregisterCluster(cid);
        var oldGame = Current.Game;
        bool gateOpen = false;
        try
        {
            var spec = AtlasClusterBuilder.Create(
                    cid, null, "Gated Core", "ThirdPartyMod",
                    AtlasAnchorBranch.Medicine, Color.green)
                .AsStandalone(() => gateOpen, null, "Requires custom research")
                .AddNode("gate", AtlasClusterNodeTier.Minor, null, "Core Entry", 0f, 0f, 1,
                    customMods: [new AtlasCustomEffectMod("thirdparty.boost", 0.20f, fallbackLabel: "Mod Boost")])
                .AddNode("leaf", AtlasClusterNodeTier.Notable, null, "Core Leaf", 90f, 0f, 2,
                    customMods: [new AtlasCustomEffectMod("thirdparty.boost", 0.30f, fallbackLabel: "Mod Boost")])
                .Link("gate", "leaf")
                .Register();

            var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            game.components = new List<GameComponent>();
            var atlas = new GameComponent_ColonyAtlas(game);
            game.components.Add(atlas);
            Current.Game = game;

            string gateId = spec.FullNodeId("gate");
            string leafId = spec.FullNodeId("leaf");

            // While CanAccess returns false, standalone entry is locked
            Check.Equal(false, atlas.IsAvailable(gateId), "standalone gate respects CanAccess=false");
            Check.Equal(false, atlas.TryUnlock(gateId, freeGodMode: true), "cannot unlock while CanAccess=false");

            // Once CanAccess returns true, standalone entry can be unlocked immediately without touching any core nodes
            gateOpen = true;
            Check.Equal(true, atlas.IsAvailable(gateId), "standalone gate available immediately when CanAccess=true");
            Check.Equal(true, atlas.TryUnlock(gateId, freeGodMode: true), "unlock standalone gate directly");
            Check.Equal(true, atlas.IsAvailable(leafId), "leaf becomes available after standalone gate");
            Check.Equal(true, atlas.TryUnlock(leafId, freeGodMode: true), "unlock standalone leaf");
            Check.Equal(true, Mathf.Approximately(AtlasClusterRegistry.GetCustomBonus("thirdparty.boost"), 0.50f), "stacked custom bonus from standalone core");
        }
        finally
        {
            AtlasClusterRegistry.UnregisterCluster(cid);
            Current.Game = oldGame;
        }
    }

    private sealed class TestNoteStack : Thing
    {
        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            stackCount = 0;
            typeof(Thing).GetField("mapIndexOrState", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(this, (sbyte)-2);
        }

        public override Thing SplitOff(int count)
        {
            stackCount -= count;
            return new TestNoteStack { def = def, stackCount = count };
        }
    }

    private static void MultiLevelUpgradeCostScalingSaveAndNoRefund(RuntimeFixture f)
    {
        const string cid = "multilevel_sat_test";
        AtlasClusterRegistry.UnregisterCluster(cid);
        var oldGame = Current.Game;
        string tempDir = Path.Combine(Path.GetTempPath(), "rwom-atlas-multilevel-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        ThingDef? addedNoteDef = null;
        try
        {
            // 1. Verify No-Refund contract & 7-language localization keys
            Check.Equal<object?>(null, typeof(GameComponent_ColonyAtlas).GetMethod("CanRefundNode", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic),
                "CanRefundNode is removed per design decision");
            Check.Equal<object?>(null, typeof(GameComponent_ColonyAtlas).GetMethod("TryRefundNode", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic),
                "TryRefundNode is removed per design decision");
            Check.Equal<object?>(null, typeof(GameComponent_ColonyAtlas).GetMethod("ResetAll", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic),
                "ResetAll is removed per design decision");

            string[] langs = ["English", "Russian", "Ukrainian", "Spanish", "Portuguese", "PortugueseBrazilian", "ChineseSimplified"];
            foreach (string lang in langs)
            {
                var doc = System.Xml.Linq.XDocument.Load(Path.Combine(f.Repository, "v1.7/Languages", lang, "Keyed/TM_ColonyAtlas.xml"));
                var root = doc.Root!;
                Check.NotNull(root.Element("TM_Atlas_ClickUpgrade"), $"{lang} defines TM_Atlas_ClickUpgrade");
                Check.NotNull(root.Element("TM_Atlas_Status_Maxed"), $"{lang} defines TM_Atlas_Status_Maxed");
                Check.NotNull(root.Element("TM_Atlas_LevelShort"), $"{lang} defines TM_Atlas_LevelShort");
                Check.NotNull(root.Element("TM_Atlas_MaxScalingHint"), $"{lang} defines TM_Atlas_MaxScalingHint");
                Check.Equal<object?>(null, root.Element("TM_Atlas_Status_RefundHint"), $"{lang} has no refund hint key");
            }

            // 2. Verify Tier MaxLevels (+5 Minor = 6, +4 Notable = 5, +3 Keystone = 4, Origin = 1) and 2x Cost Doubling
            var origin = ColonyAtlasGraph.Get(ColonyAtlasGraph.OriginId)!;
            var minor = ColonyAtlasGraph.Get("arc_t1_0")!;     // Minor, Cost = 1, ResearchSpeed +0.02
            var notable = ColonyAtlasGraph.Get("arc_t1_n0")!;  // Notable, Cost = 3
            var keystone7 = ColonyAtlasGraph.Get("arc_t4_k0")!; // Keystone, Cost = 7
            var keystone10 = ColonyAtlasGraph.Get("arc_t4_k2")!; // Grand Keystone, Cost = 10

            Check.Equal(1, origin.MaxLevel, "Origin MaxLevel is 1");
            Check.Equal(0, origin.MaxAdditionalLevels, "Origin has 0 additional levels");
            Check.Equal(6, minor.MaxLevel, "Minor MaxLevel is 1 + 5 = 6");
            Check.Equal(5, minor.MaxAdditionalLevels, "Minor has 5 additional levels");
            Check.Equal(5, notable.MaxLevel, "Notable MaxLevel is 1 + 4 = 5");
            Check.Equal(4, notable.MaxAdditionalLevels, "Notable has 4 additional levels");
            Check.Equal(4, keystone7.MaxLevel, "Keystone MaxLevel is 1 + 3 = 4");
            Check.Equal(3, keystone7.MaxAdditionalLevels, "Keystone has 3 additional levels");

            int[] expectedMinorCosts = [1, 2, 4, 8, 16, 32];
            for (int lv = 0; lv < expectedMinorCosts.Length; lv++)
                Check.Equal(expectedMinorCosts[lv], minor.GetCostForNextLevel(lv), $"Minor cost step {lv}->{lv + 1}");
            Check.Equal(0, minor.GetCostForNextLevel(6), "Minor cost at max level 6 is 0");
            Check.Equal(63, minor.GetCumulativeCostForLevel(6), "Minor cumulative cost to Lv 6 is 63");

            int[] expectedNotableCosts = [3, 6, 12, 24, 48];
            for (int lv = 0; lv < expectedNotableCosts.Length; lv++)
                Check.Equal(expectedNotableCosts[lv], notable.GetCostForNextLevel(lv), $"Notable cost step {lv}->{lv + 1}");
            Check.Equal(0, notable.GetCostForNextLevel(5), "Notable cost at max level 5 is 0");
            Check.Equal(93, notable.GetCumulativeCostForLevel(5), "Notable cumulative cost to Lv 5 is 93");

            int[] expectedKey7Costs = [7, 14, 28, 56];
            for (int lv = 0; lv < expectedKey7Costs.Length; lv++)
                Check.Equal(expectedKey7Costs[lv], keystone7.GetCostForNextLevel(lv), $"Keystone(7) cost step {lv}->{lv + 1}");
            Check.Equal(0, keystone7.GetCostForNextLevel(4), "Keystone cost at max level 4 is 0");
            Check.Equal(150, keystone10.GetCumulativeCostForLevel(4), "Keystone(10) cumulative cost to Lv 4 is 150 (10+20+40+80)");

            // 3. Verify physical Development Notes payment, doubling cost gates, +50% bonus scaling, and adjacency at Lv 1
            var spec = AtlasClusterBuilder.Create(
                    cid, null, "MultiLevel Core", "TestMod",
                    AtlasAnchorBranch.Arcane, Color.magenta)
                .AsStandalone()
                .AddNode("gate", AtlasClusterNodeTier.Keystone, null, "Sat Keystone", 0f, 0f, 4,
                    statMods: [new AtlasExternalStatMod("ResearchSpeed", 0.10f)],
                    customMods: [new AtlasCustomEffectMod("ml.sat.power", 0.20f, fallbackLabel: "Sat Power")])
                .Register();
            string satGateId = spec.FullNodeId("gate");

            var noteDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_DevelopmentNotes");
            if (noteDef == null)
            {
                noteDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
                noteDef.defName = "TM_DevelopmentNotes";
                noteDef.label = "development notes";
                noteDef.thingClass = typeof(ThingWithComps);
                noteDef.comps = new List<CompProperties>();
                noteDef.category = ThingCategory.Item;
                noteDef.destroyable = true;
                noteDef.stackLimit = 500;
                noteDef.drawerType = DrawerType.RealtimeOnly;
                DefDatabase<ThingDef>.Add(noteDef);
                addedNoteDef = noteDef;
            }

            var game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            var playerFaction = new Faction { def = new FactionDef { isPlayer = true } };
            var world = (RimWorld.Planet.World)RuntimeHelpers.GetUninitializedObject(typeof(RimWorld.Planet.World));
            world.factionManager = new FactionManager();
            world.factionManager.AllFactionsListForReading.Add(playerFaction);
            GrimoireProgressionTests.Set(world.factionManager, "ofPlayer", playerFaction);
            GrimoireProgressionTests.Set(game, "worldInt", world);

            var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
            map.info = new MapInfo { Size = new IntVec3(20, 1, 20) };
            map.wasSpawnedViaGravShipLanding = true;
            map.listerThings = new ListerThings(ListerThingsUse.Global);
            var listsByDef = new Dictionary<ThingDef, List<Thing>>();
            GrimoireProgressionTests.Set(map.listerThings, "listsByDef", listsByDef);

            var notesStack = new TestNoteStack { def = noteDef, stackCount = 200 };
            GrimoireProgressionTests.Set(notesStack, "positionInt", new IntVec3(5, 0, 5));
            GrimoireProgressionTests.Set(notesStack, "mapIndexOrState", (sbyte)0);
            listsByDef[noteDef] = [notesStack];
            map.listerThings.AllThings.Add(notesStack);
            GrimoireProgressionTests.Set(game, "maps", new List<Map> { map });

            var atlas = new GameComponent_ColonyAtlas(game);
            var comps = new List<GameComponent> { atlas };
            game.components = comps;
            Current.Game = game;

            // Unlock Minor arc_t1_0 at Level 1 (cost 1) -> opens neighbors immediately!
            float baseMinorVal = minor.Modifiers[0].Value; // 0.02f ResearchSpeed
            Check.Equal(true, atlas.TryAdvanceNode(minor.Id, freeGodMode: false), "unlock Minor Lv 1");
            Check.Equal(1, atlas.GetNodeLevel(minor.Id), "Minor at Lv 1");
            Check.Equal(199, notesStack.stackCount, "1 Note spent for Minor Lv 1");
            Check.Equal(true, atlas.IsAvailable("arc_t1_1") && atlas.IsAvailable("arc_t1_2"), "Lv 1 unlock immediately opens neighbor pathing");
            Check.Equal(true, Mathf.Approximately(atlas.GetBonus(AtlasStatType.ResearchSpeed), baseMinorVal * 1.0f), "Minor Lv 1 grants 1.0x base bonus");

            // Upgrade Minor through Lv 2..6 (costs 2, 4, 8, 16, 32; multipliers 1.5x, 2.0x, 2.5x, 3.0x, 3.5x)
            for (int targetLv = 2; targetLv <= 6; targetLv++)
            {
                int before = notesStack.stackCount;
                int expectedStepCost = 1 << (targetLv - 1);
                Check.Equal(expectedStepCost, atlas.GetNextLevelCost(minor.Id), $"Minor next cost before Lv {targetLv}");
                Check.Equal(true, atlas.TryAdvanceNode(minor.Id, freeGodMode: false), $"upgrade Minor to Lv {targetLv}");
                Check.Equal(before - expectedStepCost, notesStack.stackCount, $"exact doubled cost {expectedStepCost} deducted at Lv {targetLv}");
                float expectedMult = 1f + 0.5f * (targetLv - 1);
                Check.Equal(true, Mathf.Approximately(atlas.GetBonus(AtlasStatType.ResearchSpeed), baseMinorVal * expectedMult),
                    $"Minor Lv {targetLv} grants {expectedMult:0.0}x base bonus");
            }
            Check.Equal(true, atlas.IsMaxLevel(minor.Id) && !atlas.CanUpgrade(minor.Id), "Minor maxed at Lv 6");
            Check.Equal(false, atlas.TryAdvanceNode(minor.Id, freeGodMode: true), "cannot advance Minor past Lv 6 even in godMode");
            Check.Equal(1, atlas.UnlockedCount, "UnlockedCount still counts 1 distinct unlocked node");
            Check.Equal(5, atlas.AdditionalLevelsInvested, "AdditionalLevelsInvested counts +5 extra ranks");
            Check.Equal(63, atlas.TotalNotesSpent, "TotalNotesSpent is 63 after maxing cost-1 Minor");

            // Unlock & upgrade Standalone Satellite Keystone (Cost = 4 -> 4, 8, 16, 32 = 60 total; MaxLevel = 4 -> 2.5x)
            for (int targetLv = 1; targetLv <= 4; targetLv++)
            {
                int expectedStepCost = 4 * (1 << (targetLv - 1));
                Check.Equal(expectedStepCost, atlas.GetNextLevelCost(satGateId), $"Sat Keystone cost before Lv {targetLv}");
                Check.Equal(true, atlas.TryAdvanceNode(satGateId, freeGodMode: false), $"advance Sat Keystone to Lv {targetLv}");
            }
            Check.Equal(4, atlas.GetNodeLevel(satGateId), "Sat Keystone reached max Lv 4");
            Check.Equal(true, Mathf.Approximately(AtlasClusterRegistry.GetCustomBonus("ml.sat.power"), 0.20f * 2.5f),
                "Core GetCustomBonus reflects 2.5x Keystone max multiplier (0.50)");
            Check.Equal(true, Mathf.Approximately(atlas.GetExternalStatBonus("ResearchSpeed", AtlasExternalStatMode.FactorAdd, AtlasExternalStatTarget.Colonists), 0.10f * 2.5f),
                "External StatDef bonus reflects 2.5x Keystone max multiplier (0.25)");

            // Verify insufficient notes blocks upgrade without mutating level or stack
            notesStack.stackCount = 1; // arc_t1_1 Lv 1 costs 1, Lv 2 costs 2
            Check.Equal(true, atlas.TryAdvanceNode("arc_t1_1", freeGodMode: false), "unlock arc_t1_1 Lv 1 with last 1 Note");
            Check.Equal(0, notesStack.stackCount, "0 Notes remaining");
            Check.Equal(false, atlas.TryAdvanceNode("arc_t1_1", freeGodMode: false), "upgrade to Lv 2 (cost 2) blocked with 0 Notes");
            Check.Equal(1, atlas.GetNodeLevel("arc_t1_1"), "failed upgrade leaves node at Lv 1");

            // 4. Save/Load persistence: late-registered satellite cluster keeps Lv 4, and legacy save without TM_atlasNodeLevels loads as Lv 1
            string savePath = Path.Combine(tempDir, "multilevel.rws");
            Scribe.saver.InitSaving(savePath, "savegame");
            Scribe_Collections.Look(ref comps, "components", LookMode.Deep, game);
            Scribe.saver.FinalizeSaving();
            Scribe.ForceStop();

            // Unregister satellite cluster before cold load to prove level 4 isn't clamped down to 1 while cluster is absent
            AtlasClusterRegistry.UnregisterCluster(cid);

            var loadedGame = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            var loadedComps = new List<GameComponent> { new GameComponent_ColonyAtlas(loadedGame) };
            loadedGame.components = loadedComps;
            Current.Game = loadedGame;

            Scribe.loader.InitLoading(savePath);
            Scribe_Collections.Look(ref loadedComps, "components", LookMode.Deep, loadedGame);
            loadedGame.components = loadedComps;
            Scribe.loader.FinalizeLoading();
            Scribe.ForceStop();

            // Re-register satellite cluster after load
            AtlasClusterRegistry.RegisterCluster(spec);
            var loadedAtlas = GameComponent_ColonyAtlas.Current!;
            Check.Equal(6, loadedAtlas.GetNodeLevel(minor.Id), "Minor Lv 6 survives save/load");
            Check.Equal(4, loadedAtlas.GetNodeLevel(satGateId), "Late-registered satellite Keystone Lv 4 survives cold-boot save/load");
            Check.Equal(true, Mathf.Approximately(AtlasClusterRegistry.GetCustomBonus("ml.sat.power"), 0.50f),
                "Late-registered satellite 2.5x custom bonus restored after registration");

            // Legacy save test: strip <TM_atlasNodeLevels> from XML and confirm unlocked nodes load at Level 1
            var legacyXml = System.Xml.Linq.XDocument.Load(savePath);
            legacyXml.Descendants("TM_atlasNodeLevels").Remove();
            string legacyPath = Path.Combine(tempDir, "legacy.rws");
            legacyXml.Save(legacyPath);

            var legacyGame = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            var legacyComps = new List<GameComponent> { new GameComponent_ColonyAtlas(legacyGame) };
            legacyGame.components = legacyComps;
            Current.Game = legacyGame;

            Scribe.loader.InitLoading(legacyPath);
            Scribe_Collections.Look(ref legacyComps, "components", LookMode.Deep, legacyGame);
            legacyGame.components = legacyComps;
            Scribe.loader.FinalizeLoading();
            Scribe.ForceStop();

            var legacyAtlas = GameComponent_ColonyAtlas.Current!;
            Check.Equal(1, legacyAtlas.GetNodeLevel(minor.Id), "Legacy save without TM_atlasNodeLevels defaults unlocked Minor to Lv 1");
            Check.Equal(1, legacyAtlas.GetNodeLevel(satGateId), "Legacy save without TM_atlasNodeLevels defaults unlocked satellite node to Lv 1");
        }
        finally
        {
            Scribe.ForceStop();
            AtlasClusterRegistry.UnregisterCluster(cid);
            if (addedNoteDef != null)
                typeof(DefDatabase<ThingDef>).GetMethod("Remove", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, [addedNoteDef]);
            Current.Game = oldGame;
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }
}
