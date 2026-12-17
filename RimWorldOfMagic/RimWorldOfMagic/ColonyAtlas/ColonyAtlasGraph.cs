using System;
using System.Collections.Generic;
using TorannMagic.Core.Atlas;
using UnityEngine;

namespace TorannMagic.ColonyAtlas
{
    // Deterministic 325-node Path-of-Exile-style radial constellation graph:
    // 1 central Colony Heart + 6 major branches x 54 nodes = 325 nodes,
    // connected by inner and mid inter-branch rings.
    public static class ColonyAtlasGraph
    {
        public const string OriginId = "origin";

        private static readonly List<AtlasNode> allNodes = new List<AtlasNode>(420);
        private static readonly Dictionary<string, AtlasNode> byId = new Dictionary<string, AtlasNode>(420, StringComparer.Ordinal);
        private static readonly List<(AtlasNode A, AtlasNode B)> edges = new List<(AtlasNode, AtlasNode)>(560);
        private static readonly Dictionary<AtlasBranch, Vector2> branchFocusPoints = new Dictionary<AtlasBranch, Vector2>();
        private static readonly List<AtlasClusterPlacement> clusterPlacements = new List<AtlasClusterPlacement>();
        private static readonly Dictionary<string, AtlasClusterPlacement> clusterById = new Dictionary<string, AtlasClusterPlacement>(StringComparer.Ordinal);
        private static readonly List<string> allSubBranchIds = new List<string>(18);
        private static bool initialized;
        private static int lastRegistryVersion = -1;

        public static int GraphVersion { get { EnsureInitialized(); return lastRegistryVersion; } }
        public static IReadOnlyList<AtlasNode> AllNodes { get { EnsureInitialized(); return allNodes; } }
        public static IReadOnlyList<(AtlasNode A, AtlasNode B)> Edges { get { EnsureInitialized(); return edges; } }
        public static IReadOnlyList<AtlasClusterPlacement> Clusters { get { EnsureInitialized(); return clusterPlacements; } }
        public static IReadOnlyList<string> AllSubBranchIds { get { EnsureInitialized(); return allSubBranchIds; } }

        public static AtlasClusterPlacement GetCluster(string clusterId)
        {
            EnsureInitialized();
            return clusterId != null && clusterById.TryGetValue(clusterId, out var c) ? c : null;
        }

        public static AtlasNode Get(string id)
        {
            EnsureInitialized();
            return id != null && byId.TryGetValue(id, out var node) ? node : null;
        }

        public static Vector2 BranchFocus(AtlasBranch branch)
        {
            EnsureInitialized();
            return branchFocusPoints.TryGetValue(branch, out var pt) ? pt : Vector2.zero;
        }

        public static void EnsureInitialized()
        {
            int regVersion = AtlasClusterRegistry.Version;
            if (initialized && lastRegistryVersion == regVersion) return;
            initialized = true;
            lastRegistryVersion = regVersion;
            BuildGraph();
        }

        private static Vector2 Polar(float radius, float angleDeg)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(rad) * radius, Mathf.Sin(rad) * radius);
        }

        private static void ClassifyBranchSuffix(string prefix, string suffix, out int ringTier, out string subBranchId)
        {
            ringTier = 0;
            subBranchId = null;
            if (string.IsNullOrEmpty(suffix)) return;

            if (suffix.StartsWith("t1_", StringComparison.Ordinal))
            {
                ringTier = 1;
                return;
            }
            // Circle 2 (325 < r <= 690): includes left/right Tier 2 clusters AND the center Circle-2 spine (t3_s0, t3_s1, t3_n3)
            if (suffix.StartsWith("t2_", StringComparison.Ordinal)
                || suffix == "t3_s0" || suffix == "t3_s1" || suffix == "t3_n3")
            {
                ringTier = 2;
                return;
            }
            // Circle 3 (745 <= r <= 935): 3 independent Sub-Core sub-branches (left, center, right)
            if (suffix.StartsWith("t3_", StringComparison.Ordinal)
                || suffix == "t4_c0" || suffix == "t4_c1" || suffix == "t4_n6")
            {
                ringTier = 3;
                if (suffix.StartsWith("t3_wl", StringComparison.Ordinal) || suffix == "t3_n4")
                    subBranchId = $"{prefix}_left";
                else if (suffix.StartsWith("t3_wr", StringComparison.Ordinal) || suffix == "t3_n5")
                    subBranchId = $"{prefix}_right";
                else
                    subBranchId = $"{prefix}_center";
                return;
            }
            // Circle 4 (990 <= r <= 1295): outer wings & Keystones continuing the 3 independent sub-branches
            if (suffix.StartsWith("t4_", StringComparison.Ordinal))
            {
                ringTier = 4;
                if (suffix.StartsWith("t4_l", StringComparison.Ordinal) || suffix == "t4_n7" || suffix == "t4_k0")
                    subBranchId = $"{prefix}_left";
                else if (suffix.StartsWith("t4_r", StringComparison.Ordinal) || suffix == "t4_n8" || suffix == "t4_k1")
                    subBranchId = $"{prefix}_right";
                else
                    subBranchId = $"{prefix}_center";
            }
        }

        private static AtlasNode AddBranchNode(string prefix, string suffix, AtlasBranch branch, AtlasNodeTier tier,
            string labelKey, string fallbackLabel, Vector2 pos, int cost, params AtlasModifier[] mods)
        {
            var node = AddNode($"{prefix}_{suffix}", branch, tier, labelKey, fallbackLabel, pos, cost, mods);
            ClassifyBranchSuffix(prefix, suffix, out int ringTier, out string subBranchId);
            node.RingTier = ringTier;
            node.SubBranchId = subBranchId;
            return node;
        }

        private static AtlasNode AddNode(string id, AtlasBranch branch, AtlasNodeTier tier,
            string labelKey, string fallbackLabel, Vector2 pos, int cost, params AtlasModifier[] mods)
        {
            var node = new AtlasNode
            {
                Id = id,
                Branch = branch,
                Tier = tier,
                LabelKey = labelKey,
                FallbackLabel = fallbackLabel,
                Pos = pos,
                Cost = cost
            };
            if (mods != null)
                for (int i = 0; i < mods.Length; i++)
                    node.Modifiers.Add(mods[i]);
            allNodes.Add(node);
            byId[id] = node;
            return node;
        }

        private static void Link(string aId, string bId)
        {
            if (!byId.TryGetValue(aId, out var a) || !byId.TryGetValue(bId, out var b)) return;
            if (!a.Neighbors.Contains(bId)) a.Neighbors.Add(bId);
            if (!b.Neighbors.Contains(aId)) b.Neighbors.Add(aId);
            edges.Add((a, b));
        }

        private struct BranchTemplate
        {
            public AtlasBranch Branch;
            public string Prefix;
            public float BaseAngle;
            // Core stat pairs for Minor/Notable/Keystone distribution
            public AtlasStatType PrimaryA, PrimaryB;
            public AtlasStatType LeftA, LeftB;
            public AtlasStatType RightA, RightB;
            public AtlasStatType OuterA, OuterB, OuterC;
            public float MinorValA, MinorValB, MinorLeftA, MinorLeftB, MinorRightA, MinorRightB, MinorOuterA, MinorOuterB, MinorOuterC;
            public string[] NotableNames;  // 9 names
            public string[] KeystoneNames; // 3 names: Left, Right, Apex
        }

        private static void BuildGraph()
        {
            allNodes.Clear();
            byId.Clear();
            edges.Clear();
            branchFocusPoints.Clear();
            clusterPlacements.Clear();
            clusterById.Clear();
            allSubBranchIds.Clear();

            AddNode(OriginId, AtlasBranch.Origin, AtlasNodeTier.Origin,
                "TM_Atlas_Origin", "Colony Heart", Vector2.zero, 0);
            branchFocusPoints[AtlasBranch.Origin] = Vector2.zero;

            var templates = CreateBranchTemplates();

            // Build all 6 independent major branches (54 nodes each = 324 unlockable nodes; no inter-branch bridges)
            for (int i = 0; i < templates.Length; i++)
            {
                string p = templates[i].Prefix;
                allSubBranchIds.Add($"{p}_left");
                allSubBranchIds.Add($"{p}_center");
                allSubBranchIds.Add($"{p}_right");
                BuildBranch(templates[i]);
            }

            // Build satellite clusters registered via TorannMagic.Core.Atlas.AtlasClusterRegistry
            BuildSatelliteClusters(templates);
        }

        private static void BuildSatelliteClusters(BranchTemplate[] templates)
        {
            var registered = AtlasClusterRegistry.Clusters;
            if (registered == null || registered.Count == 0) return;

            var byBranch = new Dictionary<int, List<AtlasClusterSpec>>();
            for (int i = 0; i < registered.Count; i++)
            {
                var spec = registered[i];
                if (spec == null || spec.Nodes.Count == 0) continue;
                int bIdx = (int)spec.AnchorBranch;
                if (bIdx < 0 || bIdx >= templates.Length) bIdx = 0;
                if (!byBranch.TryGetValue(bIdx, out var list))
                {
                    list = new List<AtlasClusterSpec>();
                    byBranch[bIdx] = list;
                }
                list.Add(spec);
            }

            foreach (var kv in byBranch)
            {
                var tmpl = templates[kv.Key];
                var list = kv.Value;
                int count = list.Count;

                for (int idx = 0; idx < count; idx++)
                {
                    var spec = list[idx];
                    float da;
                    float gateRadius;
                    string anchorSuffix;

                    if (count == 1)
                    {
                        da = 0f;
                        gateRadius = 1510f;
                        anchorSuffix = "t4_k2";
                    }
                    else if (count == 2)
                    {
                        da = idx == 0 ? -18f : +18f;
                        gateRadius = 1480f;
                        anchorSuffix = idx == 0 ? "t4_k0" : "t4_k1";
                    }
                    else
                    {
                        float t = count > 1 ? (float)idx / (count - 1) : 0.5f;
                        da = Mathf.Lerp(-24f, +24f, t);
                        gateRadius = (count > 3 && idx % 2 == 1) ? 1620f : 1500f;
                        anchorSuffix = da < -6f ? "t4_k0" : (da > 6f ? "t4_k1" : "t4_k2");
                    }

                    float orbitAngleDeg = tmpl.BaseAngle + da;
                    float rad = orbitAngleDeg * Mathf.Deg2Rad;
                    Vector2 radDir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                    Vector2 tanDir = new Vector2(-Mathf.Sin(rad), Mathf.Cos(rad));
                    Vector2 gatePos = radDir * gateRadius;

                    string anchorNodeId = $"{tmpl.Prefix}_{anchorSuffix}";
                    string entryLocal = !string.IsNullOrEmpty(spec.EntryLocalId) ? spec.EntryLocalId : spec.Nodes[0].LocalId;
                    string entryFullId = spec.FullNodeId(entryLocal);

                    Vector2 sumPos = Vector2.zero;
                    float maxLocalX = 0f;
                    int addedCount = 0;

                    for (int n = 0; n < spec.Nodes.Count; n++)
                    {
                        var ns = spec.Nodes[n];
                        if (ns == null || string.IsNullOrEmpty(ns.LocalId)) continue;
                        string fullId = spec.FullNodeId(ns.LocalId);
                        if (byId.ContainsKey(fullId)) continue;

                        Vector2 worldPos = gatePos + radDir * ns.LocalOffset.x + tanDir * ns.LocalOffset.y;
                        var tier = ns.Tier == AtlasClusterNodeTier.Keystone ? AtlasNodeTier.Keystone
                            : ns.Tier == AtlasClusterNodeTier.Notable ? AtlasNodeTier.Notable
                            : AtlasNodeTier.Minor;

                        string inheritedSubBranch = null;
                        if (spec.AccessMode == AtlasClusterAccessMode.AnchoredToBranch
                            && byId.TryGetValue(anchorNodeId, out var anchorNode))
                        {
                            inheritedSubBranch = anchorNode.SubBranchId;
                        }

                        var node = new AtlasNode
                        {
                            Id = fullId,
                            Branch = tmpl.Branch,
                            Tier = tier,
                            RingTier = 4,
                            SubBranchId = inheritedSubBranch,
                            LabelKey = ns.LabelKey,
                            FallbackLabel = ns.FallbackLabel,
                            Pos = worldPos,
                            Cost = Math.Max(1, ns.Cost),
                            ClusterId = spec.Id,
                            CustomColor = spec.AccentColor
                        };
                        for (int m = 0; m < ns.StatModifiers.Count; m++)
                            node.ExternalStatModifiers.Add(ns.StatModifiers[m]);
                        for (int m = 0; m < ns.CustomModifiers.Count; m++)
                            node.CustomModifiers.Add(ns.CustomModifiers[m]);

                        allNodes.Add(node);
                        byId[fullId] = node;
                        sumPos += worldPos;
                        if (ns.LocalOffset.x > maxLocalX) maxLocalX = ns.LocalOffset.x;
                        addedCount++;
                    }

                    if (addedCount == 0) continue;

                    // Connect parent branch outer Keystone to cluster Entry Gate only when AnchoredToBranch
                    if (spec.AccessMode == AtlasClusterAccessMode.AnchoredToBranch)
                    {
                        Link(anchorNodeId, entryFullId);
                    }
                    else if (byId.TryGetValue(entryFullId, out var entryNode))
                    {
                        entryNode.IsStandaloneEntry = true;
                    }

                    // Connect internal cluster edges
                    for (int e = 0; e < spec.Links.Count; e++)
                    {
                        var (fromL, toL) = spec.Links[e];
                        Link(spec.FullNodeId(fromL), spec.FullNodeId(toL));
                    }

                    var placement = new AtlasClusterPlacement
                    {
                        Spec = spec,
                        CenterPos = sumPos / addedCount,
                        TitlePos = gatePos + radDir * (maxLocalX + 58f),
                        OrbitAngleDeg = orbitAngleDeg,
                        AnchorNodeId = anchorNodeId,
                        EntryNodeId = entryFullId
                    };
                    clusterPlacements.Add(placement);
                    clusterById[spec.Id] = placement;
                }
            }
        }

        private static void BuildBranch(BranchTemplate t)
        {
            string p = t.Prefix;
            float a = t.BaseAngle;
            AtlasBranch b = t.Branch;

            branchFocusPoints[b] = Polar(680f, a);

            // Helper for concise Minor node creation
            AtlasNode Minor(string suffix, float r, float da, AtlasStatType stat, float val)
                => AddBranchNode(p, suffix, b, AtlasNodeTier.Minor,
                    "TM_Atlas_Minor_" + stat, AtlasLocalization.StatLabel(stat),
                    Polar(r, a + da), 1, new AtlasModifier(stat, val));

            AtlasNode Notable(string suffix, float r, float da, int idx, params AtlasModifier[] mods)
                => AddBranchNode(p, suffix, b, AtlasNodeTier.Notable,
                    $"TM_Atlas_Notable_{p}_{idx}", t.NotableNames[idx],
                    Polar(r, a + da), 3, mods);

            AtlasNode Keystone(string suffix, float r, float da, int idx, int cost, params AtlasModifier[] mods)
                => AddBranchNode(p, suffix, b, AtlasNodeTier.Keystone,
                    $"TM_Atlas_Keystone_{p}_{idx}", t.KeystoneNames[idx],
                    Polar(r, a + da), cost, mods);

            // === TIER 1: Entry Diamond (4 nodes) ===
            Minor("t1_0", 145f, 0f, t.PrimaryA, t.MinorValA);
            Minor("t1_1", 235f, -9f, t.LeftA, t.MinorLeftA);
            Minor("t1_2", 235f, +9f, t.RightA, t.MinorRightA);
            Notable("t1_n0", 325f, 0f, 0,
                new AtlasModifier(t.PrimaryA, t.MinorValA * 2.5f),
                new AtlasModifier(t.PrimaryB, t.MinorValB * 2.0f));

            Link(OriginId, $"{p}_t1_0");
            Link($"{p}_t1_0", $"{p}_t1_1");
            Link($"{p}_t1_0", $"{p}_t1_2");
            Link($"{p}_t1_1", $"{p}_t1_n0");
            Link($"{p}_t1_2", $"{p}_t1_n0");

            // === TIER 2 (Circle 2, 325 < r <= 690): Left/Center/Right Sub-Clusters (18 nodes) ===
            Minor("t2_l", 425f, -15f, t.LeftA, t.MinorLeftA);
            Minor("t2_r", 425f, +15f, t.RightA, t.MinorRightA);
            Minor("t2_bridge", 405f, 0f, t.PrimaryB, t.MinorValB);

            Link($"{p}_t1_n0", $"{p}_t2_l");
            Link($"{p}_t1_n0", $"{p}_t2_r");
            Link($"{p}_t1_n0", $"{p}_t2_bridge");

            // Left Cluster A (6 nodes: 5 minor + 1 notable)
            Minor("t2_la0", 500f, -22f, t.LeftA, t.MinorLeftA);
            Minor("t2_la1", 515f, -10f, t.LeftB, t.MinorLeftB);
            Minor("t2_la2", 590f, -24f, t.LeftB, t.MinorLeftB);
            Minor("t2_la3", 595f, -12f, t.LeftA, t.MinorLeftA);
            Minor("t2_la4", 550f, -17f, t.PrimaryA, t.MinorValA);
            Notable("t2_n1", 650f, -18f, 1,
                new AtlasModifier(t.LeftA, t.MinorLeftA * 2.5f),
                new AtlasModifier(t.LeftB, t.MinorLeftB * 2.5f));

            Link($"{p}_t2_l", $"{p}_t2_la0");
            Link($"{p}_t2_l", $"{p}_t2_la1");
            Link($"{p}_t2_la0", $"{p}_t2_la2");
            Link($"{p}_t2_la0", $"{p}_t2_la4");
            Link($"{p}_t2_la1", $"{p}_t2_la3");
            Link($"{p}_t2_la1", $"{p}_t2_la4");
            Link($"{p}_t2_la2", $"{p}_t2_n1");
            Link($"{p}_t2_la3", $"{p}_t2_n1");
            Link($"{p}_t2_la4", $"{p}_t2_n1");

            // Right Cluster B (6 nodes: 5 minor + 1 notable)
            Minor("t2_rb0", 500f, +22f, t.RightA, t.MinorRightA);
            Minor("t2_rb1", 515f, +10f, t.RightB, t.MinorRightB);
            Minor("t2_rb2", 590f, +24f, t.RightB, t.MinorRightB);
            Minor("t2_rb3", 595f, +12f, t.RightA, t.MinorRightA);
            Minor("t2_rb4", 550f, +17f, t.PrimaryB, t.MinorValB);
            Notable("t2_n2", 650f, +18f, 2,
                new AtlasModifier(t.RightA, t.MinorRightA * 2.5f),
                new AtlasModifier(t.RightB, t.MinorRightB * 2.5f));

            Link($"{p}_t2_r", $"{p}_t2_rb0");
            Link($"{p}_t2_r", $"{p}_t2_rb1");
            Link($"{p}_t2_rb0", $"{p}_t2_rb2");
            Link($"{p}_t2_rb0", $"{p}_t2_rb4");
            Link($"{p}_t2_rb1", $"{p}_t2_rb3");
            Link($"{p}_t2_rb1", $"{p}_t2_rb4");
            Link($"{p}_t2_rb2", $"{p}_t2_n2");
            Link($"{p}_t2_rb3", $"{p}_t2_n2");
            Link($"{p}_t2_rb4", $"{p}_t2_n2");

            // Center Circle-2 Spine (3 additional nodes: 2 minor + 1 notable at r=690)
            Minor("t3_s0", 495f, 0f, t.PrimaryA, t.MinorValA);
            Minor("t3_s1", 590f, 0f, t.PrimaryB, t.MinorValB);
            Notable("t3_n3", 690f, 0f, 3,
                new AtlasModifier(t.PrimaryA, t.MinorValA * 2.5f),
                new AtlasModifier(t.OuterA, t.MinorOuterA * 2.0f));

            Link($"{p}_t2_bridge", $"{p}_t3_s0");
            Link($"{p}_t3_s0", $"{p}_t3_s1");
            Link($"{p}_t3_s1", $"{p}_t3_n3");
            Link($"{p}_t2_la3", $"{p}_t3_s1");
            Link($"{p}_t2_rb3", $"{p}_t3_s1");

            // === TIER 3 & 4 (Circles 3 & 4, r >= 745): 3 Independent Sub-Core Sub-Branches (Left / Center / Right) ===

            // 1. Left Sub-Branch ({p}_left — 6 Circle-3 nodes + 5 Circle-4 nodes = 11 nodes, no lateral bridges)
            Minor("t3_wl0", 745f, -24f, t.LeftA, t.MinorLeftA);
            Minor("t3_wl1", 755f, -13f, t.OuterA, t.MinorOuterA);
            Minor("t3_wl2", 830f, -25f, t.LeftB, t.MinorLeftB);
            Minor("t3_wl3", 835f, -14f, t.OuterB, t.MinorOuterB);
            Minor("t3_wl4", 795f, -19f, t.PrimaryA, t.MinorValA);
            Notable("t3_n4", 900f, -19f, 4,
                new AtlasModifier(t.LeftA, t.MinorLeftA * 2.5f),
                new AtlasModifier(t.OuterA, t.MinorOuterA * 2.5f));

            Link($"{p}_t2_n1", $"{p}_t3_wl0");
            Link($"{p}_t2_n1", $"{p}_t3_wl1");
            Link($"{p}_t3_wl0", $"{p}_t3_wl2");
            Link($"{p}_t3_wl0", $"{p}_t3_wl4");
            Link($"{p}_t3_wl1", $"{p}_t3_wl3");
            Link($"{p}_t3_wl1", $"{p}_t3_wl4");
            Link($"{p}_t3_wl2", $"{p}_t3_n4");
            Link($"{p}_t3_wl3", $"{p}_t3_n4");
            Link($"{p}_t3_wl4", $"{p}_t3_n4");

            // 2. Right Sub-Branch ({p}_right — 6 Circle-3 nodes + 5 Circle-4 nodes = 11 nodes, no lateral bridges)
            Minor("t3_wr0", 745f, +24f, t.RightA, t.MinorRightA);
            Minor("t3_wr1", 755f, +13f, t.OuterB, t.MinorOuterB);
            Minor("t3_wr2", 830f, +25f, t.RightB, t.MinorRightB);
            Minor("t3_wr3", 835f, +14f, t.OuterC, t.MinorOuterC);
            Minor("t3_wr4", 795f, +19f, t.PrimaryB, t.MinorValB);
            Notable("t3_n5", 900f, +19f, 5,
                new AtlasModifier(t.RightA, t.MinorRightA * 2.5f),
                new AtlasModifier(t.OuterB, t.MinorOuterB * 2.5f));

            Link($"{p}_t2_n2", $"{p}_t3_wr0");
            Link($"{p}_t2_n2", $"{p}_t3_wr1");
            Link($"{p}_t3_wr0", $"{p}_t3_wr2");
            Link($"{p}_t3_wr0", $"{p}_t3_wr4");
            Link($"{p}_t3_wr1", $"{p}_t3_wr3");
            Link($"{p}_t3_wr1", $"{p}_t3_wr4");
            Link($"{p}_t3_wr2", $"{p}_t3_n5");
            Link($"{p}_t3_wr3", $"{p}_t3_n5");
            Link($"{p}_t3_wr4", $"{p}_t3_n5");

            // 3. Center Sub-Branch ({p}_center — 5 Circle-3 nodes + 5 Circle-4 nodes = 10 nodes, no lateral bridges)
            Minor("t3_b1", 760f, -5.5f, t.OuterC, t.MinorOuterC);
            Minor("t3_b2", 760f, +5.5f, t.PrimaryA, t.MinorValA);
            Minor("t4_c0", 845f, -6f, t.OuterA, t.MinorOuterA);
            Minor("t4_c1", 845f, +6f, t.OuterB, t.MinorOuterB);
            Notable("t4_n6", 935f, 0f, 6,
                new AtlasModifier(t.PrimaryA, t.MinorValA * 3.0f),
                new AtlasModifier(t.PrimaryB, t.MinorValB * 3.0f));

            Link($"{p}_t3_n3", $"{p}_t3_b1");
            Link($"{p}_t3_n3", $"{p}_t3_b2");
            Link($"{p}_t3_b1", $"{p}_t4_c0");
            Link($"{p}_t3_b2", $"{p}_t4_c1");
            Link($"{p}_t4_c0", $"{p}_t4_n6");
            Link($"{p}_t4_c1", $"{p}_t4_n6");

            // Left Outer Wing -> Left Keystone (5 Circle-4 nodes)
            Minor("t4_l0", 990f, -23f, t.LeftA, t.MinorLeftA);
            Minor("t4_l1", 1005f, -14f, t.OuterA, t.MinorOuterA);
            Minor("t4_l2", 1085f, -22f, t.LeftB, t.MinorLeftB);
            Notable("t4_n7", 1095f, -14f, 7,
                new AtlasModifier(t.LeftB, t.MinorLeftB * 3.0f),
                new AtlasModifier(t.OuterA, t.MinorOuterA * 2.5f));
            Keystone("t4_k0", 1210f, -18f, 0, 7,
                new AtlasModifier(t.LeftA, t.MinorLeftA * 5.0f),
                new AtlasModifier(t.LeftB, t.MinorLeftB * 5.0f),
                new AtlasModifier(t.OuterA, t.MinorOuterA * 3.0f));

            Link($"{p}_t3_n4", $"{p}_t4_l0");
            Link($"{p}_t3_n4", $"{p}_t4_l1");
            Link($"{p}_t4_l0", $"{p}_t4_l2");
            Link($"{p}_t4_l1", $"{p}_t4_n7");
            Link($"{p}_t4_l2", $"{p}_t4_k0");
            Link($"{p}_t4_n7", $"{p}_t4_k0");

            // Right Outer Wing -> Right Keystone (5 Circle-4 nodes)
            Minor("t4_r0", 990f, +23f, t.RightA, t.MinorRightA);
            Minor("t4_r1", 1005f, +14f, t.OuterB, t.MinorOuterB);
            Minor("t4_r2", 1085f, +22f, t.RightB, t.MinorRightB);
            Notable("t4_n8", 1095f, +14f, 8,
                new AtlasModifier(t.RightB, t.MinorRightB * 3.0f),
                new AtlasModifier(t.OuterC, t.MinorOuterC * 2.5f));
            Keystone("t4_k1", 1210f, +18f, 1, 7,
                new AtlasModifier(t.RightA, t.MinorRightA * 5.0f),
                new AtlasModifier(t.RightB, t.MinorRightB * 5.0f),
                new AtlasModifier(t.OuterC, t.MinorOuterC * 3.0f));

            Link($"{p}_t3_n5", $"{p}_t4_r0");
            Link($"{p}_t3_n5", $"{p}_t4_r1");
            Link($"{p}_t4_r0", $"{p}_t4_r2");
            Link($"{p}_t4_r1", $"{p}_t4_n8");
            Link($"{p}_t4_r2", $"{p}_t4_k1");
            Link($"{p}_t4_n8", $"{p}_t4_k1");

            // Apex Crown -> Grand Keystone (5 Circle-4 nodes)
            Minor("t4_a0", 1045f, -5f, t.PrimaryA, t.MinorValA);
            Minor("t4_a1", 1045f, +5f, t.PrimaryB, t.MinorValB);
            Minor("t4_a2", 1150f, -4f, t.OuterA, t.MinorOuterA);
            Minor("t4_a3", 1150f, +4f, t.OuterC, t.MinorOuterC);
            Keystone("t4_k2", 1295f, 0f, 2, 10,
                new AtlasModifier(t.PrimaryA, t.MinorValA * 6.0f),
                new AtlasModifier(t.PrimaryB, t.MinorValB * 6.0f),
                new AtlasModifier(t.OuterC, t.MinorOuterC * 4.0f));

            Link($"{p}_t4_n6", $"{p}_t4_a0");
            Link($"{p}_t4_n6", $"{p}_t4_a1");
            Link($"{p}_t4_a0", $"{p}_t4_a2");
            Link($"{p}_t4_a1", $"{p}_t4_a3");
            Link($"{p}_t4_a2", $"{p}_t4_k2");
            Link($"{p}_t4_a3", $"{p}_t4_k2");
        }

        private static BranchTemplate[] CreateBranchTemplates()
        {
            return new[]
            {
                new BranchTemplate
                {
                    Branch = AtlasBranch.Warfare, Prefix = "war", BaseAngle = 0f,
                    PrimaryA = AtlasStatType.MeleeDamage,      MinorValA = 0.015f,
                    PrimaryB = AtlasStatType.RangedDamage,     MinorValB = 0.015f,
                    LeftA = AtlasStatType.MeleeHitChance,      MinorLeftA = 0.015f,
                    LeftB = AtlasStatType.MeleeDodgeChance,    MinorLeftB = 0.015f,
                    RightA = AtlasStatType.ShootingAccuracy,   MinorRightA = 0.015f,
                    RightB = AtlasStatType.AimingSpeed,        MinorRightB = 0.015f,
                    OuterA = AtlasStatType.ArmorSharp,         MinorOuterA = 0.015f,
                    OuterB = AtlasStatType.ArmorBlunt,         MinorOuterB = 0.015f,
                    OuterC = AtlasStatType.RangedCooldown,     MinorOuterC = 0.015f,
                    NotableNames = new[]
                    {
                        "Militia Drills", "Steel Footwork", "Eagle Sight", "Battle Hardened",
                        "Vanguard Stance", "Rapid Volley", "Warlord's Doctrine", "Iron Phalanx", "Deadeye Cadence"
                    },
                    KeystoneNames = new[] { "Blade Sovereign", "Arcane Ballistics", "Citadel of War" }
                },
                new BranchTemplate
                {
                    Branch = AtlasBranch.Craft, Prefix = "crf", BaseAngle = 60f,
                    PrimaryA = AtlasStatType.WorkSpeedGlobal,        MinorValA = 0.015f,
                    PrimaryB = AtlasStatType.GeneralLaborSpeed,      MinorValB = 0.02f,
                    LeftA = AtlasStatType.ConstructionSpeed,         MinorLeftA = 0.02f,
                    LeftB = AtlasStatType.ConstructSuccessChance,    MinorLeftB = 0.015f,
                    RightA = AtlasStatType.MiningSpeed,              MinorRightA = 0.02f,
                    RightB = AtlasStatType.MiningYield,              MinorRightB = 0.015f,
                    OuterA = AtlasStatType.SmeltingSpeed,            MinorOuterA = 0.02f,
                    OuterB = AtlasStatType.TailoringSpeed,           MinorOuterB = 0.02f,
                    OuterC = AtlasStatType.GeneralLaborSpeed,        MinorOuterC = 0.02f,
                    NotableNames = new[]
                    {
                        "Apprentice Guild", "Master Masons", "Deep Delvers", "Industrious Rhythm",
                        "Architect's Blueprint", "Rich Veins", "Grand Foundry", "Runeforged Looms", "Endless Industry"
                    },
                    KeystoneNames = new[] { "Titans of Stone", "Heart of the Forge", "Golden Manufactory" }
                },
                new BranchTemplate
                {
                    Branch = AtlasBranch.Arcane, Prefix = "arc", BaseAngle = 120f,
                    PrimaryA = AtlasStatType.ResearchSpeed,        MinorValA = 0.02f,
                    PrimaryB = AtlasStatType.GlobalLearningFactor, MinorValB = 0.015f,
                    LeftA = AtlasStatType.ManaRegen,               MinorLeftA = 0.02f,
                    LeftB = AtlasStatType.MaxMana,                 MinorLeftB = 0.02f,
                    RightA = AtlasStatType.StaminaRegen,           MinorRightA = 0.02f,
                    RightB = AtlasStatType.MaxStamina,             MinorRightB = 0.02f,
                    OuterA = AtlasStatType.ClassXpGain,            MinorOuterA = 0.02f,
                    OuterB = AtlasStatType.PsychicSensitivity,     MinorOuterB = 0.015f,
                    OuterC = AtlasStatType.ResearchSpeed,          MinorOuterC = 0.02f,
                    NotableNames = new[]
                    {
                        "Scholar's Lamp", "Aether Conduit", "Martial Focus", "Collegium Archives",
                        "Leyline Wellspring", "Relentless Discipline", "Grand Scriptorium", "Astral Insight", "Prodigy's Path"
                    },
                    KeystoneNames = new[] { "Font of Eternity", "Paragon of Might", "Omniscient Archive" }
                },
                new BranchTemplate
                {
                    Branch = AtlasBranch.Vitality, Prefix = "vit", BaseAngle = 180f,
                    PrimaryA = AtlasStatType.SleepFallReduction,  MinorValA = 0.012f,
                    PrimaryB = AtlasStatType.HungerRateReduction, MinorValB = 0.012f,
                    LeftA = AtlasStatType.SleepRecoverySpeed,     MinorLeftA = 0.02f,
                    LeftB = AtlasStatType.SleepFallReduction,     MinorLeftB = 0.012f,
                    RightA = AtlasStatType.MoveSpeed,             MinorRightA = 0.012f,
                    RightB = AtlasStatType.CarryingCapacity,      MinorRightB = 2.5f,
                    OuterA = AtlasStatType.ColdTolerance,         MinorOuterA = 1.5f,
                    OuterB = AtlasStatType.HeatTolerance,         MinorOuterB = 1.5f,
                    OuterC = AtlasStatType.HungerRateReduction,   MinorOuterC = 0.012f,
                    NotableNames = new[]
                    {
                        "Steady Pace", "Deep Slumber", "Swift Stride", "Enduring Spirit",
                        "Dreamless Rest", "Packbearer's Might", "Hardy Constitution", "Winterborn", "Sunforged"
                    },
                    KeystoneNames = new[] { "Sleepless Vigil", "Windrunner's Caravan", "Ascetic Mastery" }
                },
                new BranchTemplate
                {
                    Branch = AtlasBranch.Nature, Prefix = "nat", BaseAngle = 240f,
                    PrimaryA = AtlasStatType.PlantGrowthSpeed,    MinorValA = 0.015f,
                    PrimaryB = AtlasStatType.TameAnimalChance,    MinorValB = 0.02f,
                    LeftA = AtlasStatType.PlantWorkSpeed,         MinorLeftA = 0.02f,
                    LeftB = AtlasStatType.PlantHarvestYield,      MinorLeftB = 0.015f,
                    RightA = AtlasStatType.TrainAnimalChance,     MinorRightA = 0.02f,
                    RightB = AtlasStatType.AnimalGatherYield,     MinorRightB = 0.015f,
                    OuterA = AtlasStatType.PlantGrowthSpeed,      MinorOuterA = 0.015f,
                    OuterB = AtlasStatType.ButcheryEfficiency,    MinorOuterB = 0.015f,
                    OuterC = AtlasStatType.TameAnimalChance,      MinorOuterC = 0.02f,
                    NotableNames = new[]
                    {
                        "Green Thumb", "Fertile Furrows", "Gentle Hand", "Bloom of Plenty",
                        "Golden Harvest", "Wild Kinship", "Grovekeepers", "Bountiful Pastures", "Hunter's Bounty"
                    },
                    KeystoneNames = new[] { "Verdant Miracle", "Beastmaster's Covenant", "Heart of the Wilds" }
                },
                new BranchTemplate
                {
                    Branch = AtlasBranch.Medicine, Prefix = "med", BaseAngle = 300f,
                    PrimaryA = AtlasStatType.MedicalTendSpeed,     MinorValA = 0.02f,
                    PrimaryB = AtlasStatType.ImmunityGainSpeed,    MinorValB = 0.015f,
                    LeftA = AtlasStatType.MedicalTendQuality,      MinorLeftA = 0.015f,
                    LeftB = AtlasStatType.SurgerySuccessChance,    MinorLeftB = 0.015f,
                    RightA = AtlasStatType.InjuryHealingFactor,    MinorRightA = 0.02f,
                    RightB = AtlasStatType.ToxicResistance,        MinorRightB = 0.015f,
                    OuterA = AtlasStatType.MentalBreakThreshold,   MinorOuterA = 0.01f,
                    OuterB = AtlasStatType.ImmunityGainSpeed,      MinorOuterB = 0.015f,
                    OuterC = AtlasStatType.MedicalTendQuality,     MinorOuterC = 0.015f,
                    NotableNames = new[]
                    {
                        "Field Triage", "Steady Hands", "Rapid Recovery", "Apothecary's Creed",
                        "Master Surgeon", "Purified Blood", "Sanctuary Ward", "Unbroken Mind", "Miracle Cure"
                    },
                    KeystoneNames = new[] { "Arch-Healer's Grace", "Immortal Vitality", "Bastion of Serenity" }
                }
            };
        }
    }
}
