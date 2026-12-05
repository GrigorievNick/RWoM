using System.Reflection;
using System.Runtime.CompilerServices;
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
}
