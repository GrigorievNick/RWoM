using System;
using System.Collections.Generic;
using RimWorld;
using TorannMagic.Core.Atlas;
using UnityEngine;
using Verse;

namespace TorannMagic.ColonyAtlas
{
    public readonly struct ExternalStatCacheKey : IEquatable<ExternalStatCacheKey>
    {
        public readonly string StatDefName;
        public readonly AtlasExternalStatMode Mode;
        public readonly AtlasExternalStatTarget Target;

        public ExternalStatCacheKey(string statDefName, AtlasExternalStatMode mode, AtlasExternalStatTarget target)
        {
            StatDefName = statDefName ?? string.Empty;
            Mode = mode;
            Target = target;
        }

        public bool Equals(ExternalStatCacheKey other)
            => Mode == other.Mode && Target == other.Target && string.Equals(StatDefName, other.StatDefName, StringComparison.Ordinal);

        public override bool Equals(object obj) => obj is ExternalStatCacheKey other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int h = StringComparer.Ordinal.GetHashCode(StatDefName);
                h = (h * 397) ^ (int)Mode;
                h = (h * 397) ^ (int)Target;
                return h;
            }
        }
    }

    public sealed class GameComponent_ColonyAtlas : GameComponent
    {
        private const string DevelopmentNotesDefName = "TM_DevelopmentNotes";
        public const int AbsoluteMaxNodeLevel = 6;

        /// <summary>
        /// Enabled automatically whenever ColonyAtlas_Defs.xml is loaded (all real game sessions),
        /// or explicitly in headless unit tests via ForceHeartSystemForTesting.
        /// Keeps bare synthetic graph unit tests without loaded ThingDefs backward-compatible.
        /// </summary>
        public static bool ForceHeartSystemForTesting;

        public bool IsHeartSystemEnforced =>
            ForceHeartSystemForTesting
            || DefDatabase<ThingDef>.GetNamedSilentFail(ColonyAtlasDefs.ColonyHeartDefName) != null;

        private HashSet<string> unlockedNodes = new HashSet<string>(StringComparer.Ordinal);
        private Dictionary<string, int> nodeLevels = new Dictionary<string, int>(StringComparer.Ordinal);
        private HashSet<AtlasBranch> unsealedBranches = new HashSet<AtlasBranch>();
        private HashSet<string> unsealedStandaloneClusters = new HashSet<string>(StringComparer.Ordinal);
        private List<string> boundSubBranches = new List<string>();

        private int maxUnlockedNodeLevel = 1;
        private int coreShardsDecoded;
        private int totalNotesSpent;
        private int totalCodicesSpent;
        private int totalSealsSpent;

        private readonly float[] cachedTotals = new float[(int)AtlasStatType.Count];
        private readonly Dictionary<ExternalStatCacheKey, float> cachedExternalStats = new Dictionary<ExternalStatCacheKey, float>();
        private readonly Dictionary<ExternalStatCacheKey, AtlasExternalStatMod> cachedExternalMeta = new Dictionary<ExternalStatCacheKey, AtlasExternalStatMod>();
        private readonly Dictionary<string, float> cachedCustomBonuses = new Dictionary<string, float>(StringComparer.Ordinal);
        private readonly Dictionary<string, AtlasCustomEffectMod> cachedCustomMeta = new Dictionary<string, AtlasCustomEffectMod>(StringComparer.Ordinal);
        private readonly Game ownerGame;
        private bool cacheDirty = true;
        private int cachedGraphVersion = -1;

        public GameComponent_ColonyAtlas(Game game)
        {
            ownerGame = game;
            unlockedNodes.Add(ColonyAtlasGraph.OriginId);
            nodeLevels[ColonyAtlasGraph.OriginId] = 1;
            WireCoreBridge();
        }

        public override void StartedNewGame()
        {
            base.StartedNewGame();
            BindAsCurrent();
            WireCoreBridge();
            AtlasClusterRegistry.NotifyAtlasStateChanged();
        }

        public override void LoadedGame()
        {
            base.LoadedGame();
            BindAsCurrent();
            WireCoreBridge();
            SyncLegacyBoundSubBranches();
            cacheDirty = true;
            AtlasClusterRegistry.NotifyAtlasStateChanged();
        }

        internal static void WireCoreBridge()
        {
            AtlasClusterRegistry.NodeUnlockedProvider = id =>
            {
                var cur = Current;
                if (cur == null) return false;
                if (!cur.IsUnlocked(id)) return false;
                if (!cur.IsHeartSystemEnforced) return true;
                return !cur.IsNodeDormant(id, out _);
            };
            AtlasClusterRegistry.CustomBonusProvider = effectId => Current?.GetCustomBonus(effectId) ?? 0f;
        }

        private static Game cachedGame;
        private static int cachedComponentIndex = -1;
        private static GameComponent_ColonyAtlas cachedCurrent;

        private void BindAsCurrent()
        {
            if (ownerGame == null || !ReferenceEquals(Verse.Current.Game, ownerGame)) return;
            var comps = ownerGame.components;
            int idx = comps?.IndexOf(this) ?? -1;
            if (idx >= 0)
            {
                cachedGame = ownerGame;
                cachedCurrent = this;
                cachedComponentIndex = idx;
            }
            else if (ReferenceEquals(cachedGame, ownerGame) && !ReferenceEquals(cachedCurrent, this))
            {
                cachedGame = null;
                cachedCurrent = null;
                cachedComponentIndex = -1;
            }
        }

        public static GameComponent_ColonyAtlas Current
        {
            get
            {
                var game = Verse.Current.Game;
                var comps = game?.components;
                if (game == null || comps == null)
                {
                    cachedGame = null;
                    cachedCurrent = null;
                    cachedComponentIndex = -1;
                    return null;
                }
                bool canCache = Scribe.mode != LoadSaveMode.LoadingVars;
                if (canCache
                    && ReferenceEquals(game, cachedGame)
                    && cachedCurrent != null
                    && cachedComponentIndex >= 0
                    && cachedComponentIndex < comps.Count
                    && ReferenceEquals(comps[cachedComponentIndex], cachedCurrent))
                {
                    return cachedCurrent;
                }
                GameComponent_ColonyAtlas found = null;
                int foundIdx = -1;
                for (int i = 0; i < comps.Count; i++)
                {
                    if (comps[i] is GameComponent_ColonyAtlas atlas)
                    {
                        found = atlas;
                        foundIdx = i;
                        break;
                    }
                }
                if (canCache)
                {
                    cachedGame = game;
                    cachedCurrent = found;
                    cachedComponentIndex = foundIdx;
                }
                else
                {
                    cachedGame = null;
                    cachedCurrent = null;
                    cachedComponentIndex = -1;
                }
                return found;
            }
        }

        internal static Building_GravEngine TryGetPlayerGravEngineOnMap(Map map)
        {
            if (map == null || !ModsConfig.OdysseyActive) return null;
            var magicEngine = Odyssey.Building_MagicalGravEngine.FindPlayerEngineOnMap(map);
            if (magicEngine != null) return magicEngine;
            if (ThingDefOf.GravEngine == null || map.listerThings == null) return null;
            if (Find.TickManager != null)
            {
                var cached = GravshipUtility.GetPlayerGravEngine_NewTemp(map);
                return cached != null && cached.Faction != null && cached.Faction.IsPlayer ? cached : null;
            }
            var things = map.listerThings.ThingsOfDef(ThingDefOf.GravEngine);
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i] is Building_GravEngine engine && engine.Faction != null && engine.Faction.IsPlayer)
                    return engine;
            }
            return null;
        }

        public static bool IsPlayerColonyOrGravshipMap(Map map)
        {
            if (map == null) return false;
            if (map.wasSpawnedViaGravShipLanding) return true;
            var parent = map.info?.parent;
            if (parent != null && parent.Faction != null && parent.Faction.IsPlayer && parent.def != null && parent.def.canBePlayerHome)
                return true;
            return TryGetPlayerGravEngineOnMap(map) != null;
        }

        // ==================== Counts & Infrastructure Status ====================

        public int UnlockedCount => Math.Max(0, unlockedNodes.Count - 1); // exclude Origin
        public int TotalUnlockableNodes => ColonyAtlasGraph.AllNodes.Count - 1;
        public int TotalNotesSpent => totalNotesSpent;
        public int TotalCodicesSpent => totalCodicesSpent;
        public int TotalSealsSpent => totalSealsSpent;
        public int MaxUnlockedNodeLevel => IsHeartSystemEnforced ? Mathf.Clamp(maxUnlockedNodeLevel, 1, AbsoluteMaxNodeLevel) : AbsoluteMaxNodeLevel;
        public int CoreShardsDecoded => Mathf.Clamp(coreShardsDecoded, 0, ColonyAtlasDefs.MaxCoreShards);
        public int BoundSubBranchCount => boundSubBranches?.Count ?? 0;
        public IReadOnlyList<string> BoundSubBranches => boundSubBranches;

        public void NotifyInfrastructureChanged()
        {
            cacheDirty = true;
            AtlasClusterRegistry.NotifyAtlasStateChanged();
        }

        public int RegisterDecodedCoreShard()
        {
            coreShardsDecoded = Mathf.Clamp(coreShardsDecoded + 1, 0, ColonyAtlasDefs.MaxCoreShards);
            cacheDirty = true;
            return coreShardsDecoded;
        }

        public void SetCoreShardsDecodedForTesting(int count)
        {
            coreShardsDecoded = Mathf.Clamp(count, 0, ColonyAtlasDefs.MaxCoreShards);
            cacheDirty = true;
        }

        public float GetHeartDrainFactor()
        {
            var rm = ownerGame?.researchManager ?? Verse.Current.Game?.researchManager;
            if (rm == null) return 1f;

            ResearchProjectDef r3 = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(ColonyAtlasDefs.HeartStabilization3DefName);
            if (r3 != null && rm.GetProgress(r3) >= r3.baseCost)
                return 0.40f; // -60% drain

            ResearchProjectDef r2 = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(ColonyAtlasDefs.HeartStabilization2DefName);
            if (r2 != null && rm.GetProgress(r2) >= r2.baseCost)
                return 0.60f; // -40% drain

            ResearchProjectDef r1 = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(ColonyAtlasDefs.HeartStabilization1DefName);
            if (r1 != null && rm.GetProgress(r1) >= r1.baseCost)
                return 0.80f; // -20% drain

            return 1.00f;
        }

        public CompColonyHeart FindBestOperationalHeart(out int totalOperationalSubCores)
        {
            totalOperationalSubCores = 0;
            var maps = ownerGame?.Maps ?? Find.Maps;
            if (maps == null) return null;

            ThingDef heartDef = DefDatabase<ThingDef>.GetNamedSilentFail(ColonyAtlasDefs.ColonyHeartDefName);
            ThingDef subDef = DefDatabase<ThingDef>.GetNamedSilentFail(ColonyAtlasDefs.ColonySubCoreDefName);
            if (heartDef == null) return null;

            CompColonyHeart best = null;
            float bestEff = -1f;

            for (int m = 0; m < maps.Count; m++)
            {
                Map map = maps[m];
                if (!IsPlayerColonyOrGravshipMap(map) || map.listerThings == null)
                    continue;

                var hearts = map.listerThings.ThingsOfDef(heartDef);
                if (hearts != null)
                {
                    for (int i = 0; i < hearts.Count; i++)
                    {
                        var comp = (hearts[i] as ThingWithComps)?.GetComp<CompColonyHeart>();
                        if (comp == null || !comp.IsSwitchedOn) continue;
                        if (comp.Efficiency01 > bestEff)
                        {
                            bestEff = comp.Efficiency01;
                            best = comp;
                        }
                    }
                }

                if (subDef != null)
                {
                    var subs = map.listerThings.ThingsOfDef(subDef);
                    if (subs != null)
                    {
                        for (int i = 0; i < subs.Count; i++)
                        {
                            var sc = (subs[i] as ThingWithComps)?.GetComp<CompColonySubCore>();
                            if (sc != null && sc.IsOperationalSlot)
                                totalOperationalSubCores++;
                        }
                    }
                }
            }
            return best;
        }

        public List<CompColonySubCore> GetOrderedOperationalSubCores()
        {
            var result = new List<CompColonySubCore>();
            var maps = ownerGame?.Maps ?? Find.Maps;
            ThingDef subDef = DefDatabase<ThingDef>.GetNamedSilentFail(ColonyAtlasDefs.ColonySubCoreDefName);
            if (maps == null || subDef == null) return result;

            for (int m = 0; m < maps.Count; m++)
            {
                Map map = maps[m];
                if (!IsPlayerColonyOrGravshipMap(map) || map.listerThings == null)
                    continue;
                var subs = map.listerThings.ThingsOfDef(subDef);
                if (subs == null) continue;
                for (int i = 0; i < subs.Count; i++)
                {
                    var sc = (subs[i] as ThingWithComps)?.GetComp<CompColonySubCore>();
                    if (sc != null && sc.IsOperationalSlot)
                        result.Add(sc);
                }
            }
            result.Sort((a, b) => a.parent.thingIDNumber.CompareTo(b.parent.thingIDNumber));
            return result;
        }

        public string GetBoundSubBranchLabelForSubCore(CompColonySubCore subCore)
        {
            if (subCore == null || boundSubBranches == null || boundSubBranches.Count == 0)
                return null;
            var ordered = GetOrderedOperationalSubCores();
            int idx = ordered.IndexOf(subCore);
            if (idx < 0 || idx >= boundSubBranches.Count)
                return null;
            return AtlasLocalization.SubBranchLabel(boundSubBranches[idx]);
        }

        public float GetGlobalHeartEfficiency(out bool hasOperationalHeart, out int operationalSubCores)
        {
            if (!IsHeartSystemEnforced)
            {
                hasOperationalHeart = true;
                operationalSubCores = 99;
                return 1f;
            }
            CompColonyHeart heart = FindBestOperationalHeart(out operationalSubCores);
            hasOperationalHeart = heart != null;
            return heart != null ? heart.Efficiency01 : 0f;
        }

        public int FreeSubCoreSlots
        {
            get
            {
                FindBestOperationalHeart(out int totalSubCores);
                return Math.Max(0, totalSubCores - BoundSubBranchCount);
            }
        }

        public bool IsBranchTier2Unsealed(AtlasBranch branch)
            => !IsHeartSystemEnforced || branch == AtlasBranch.Origin || unsealedBranches.Contains(branch);

        public bool IsStandaloneClusterUnsealed(string clusterId)
            => !IsHeartSystemEnforced || string.IsNullOrEmpty(clusterId) || unsealedStandaloneClusters.Contains(clusterId);

        public bool IsSubBranchBound(string subBranchId)
            => string.IsNullOrEmpty(subBranchId) || (boundSubBranches != null && boundSubBranches.Contains(subBranchId));

        public bool IsSubBranchPowered(string subBranchId, int operationalSubCores)
        {
            if (!IsHeartSystemEnforced || string.IsNullOrEmpty(subBranchId))
                return true;
            if (boundSubBranches == null)
                return false;
            int idx = boundSubBranches.IndexOf(subBranchId);
            return idx >= 0 && idx < operationalSubCores;
        }

        /// <summary>
        /// Computes active Atlas load points demanded from the Heart of the Colony
        /// (sum of HeartLoadPerLevel * effectiveLevel over structurally unsealed &amp; Sub-Core-backed nodes).
        /// </summary>
        public int ComputeRequestedHeartLoadPoints()
        {
            SyncLegacyBoundSubBranches();
            FindBestOperationalHeart(out int operationalSubCores);
            int cap = MaxUnlockedNodeLevel;
            int load = 0;

            foreach (string id in unlockedNodes)
            {
                if (id == ColonyAtlasGraph.OriginId) continue;
                var node = ColonyAtlasGraph.Get(id);
                if (node == null) continue;
                if (!IsNodeStructurallyAwake(node, operationalSubCores, out _))
                    continue;

                int effLvl = Math.Min(GetNodeLevel(id), cap);
                if (effLvl > 0)
                    load += node.HeartLoadPerLevel * effLvl;
            }
            return load;
        }

        private bool IsNodeStructurallyAwake(AtlasNode node, int operationalSubCores, out string dormantReason)
        {
            dormantReason = null;
            if (!IsHeartSystemEnforced || node == null || node.Tier == AtlasNodeTier.Origin)
                return true;

            if (!string.IsNullOrEmpty(node.ClusterId))
            {
                var cl = ColonyAtlasGraph.GetCluster(node.ClusterId);
                bool isStandalone = cl?.Spec != null && cl.Spec.AccessMode == AtlasClusterAccessMode.Standalone;
                if (isStandalone)
                {
                    if (!IsStandaloneClusterUnsealed(node.ClusterId))
                    {
                        dormantReason = AtlasLocalization.SafeCanTranslate("TM_Atlas_Dormant_NeedClusterSeal")
                            ? "TM_Atlas_Dormant_NeedClusterSeal".Translate().Resolve()
                            : "Dormant: requires 1 Seal of Knowledge to unseal this cluster";
                        return false;
                    }
                    return true;
                }
            }

            if (node.RingTier >= 2 && !IsBranchTier2Unsealed(node.Branch))
            {
                dormantReason = AtlasLocalization.SafeCanTranslate("TM_Atlas_Dormant_NeedBranchSeal")
                    ? "TM_Atlas_Dormant_NeedBranchSeal".Translate(AtlasLocalization.BranchLabel(node.Branch)).Resolve()
                    : $"Dormant: unseal {AtlasLocalization.BranchLabel(node.Branch)} Tier 2 (1 Seal of Knowledge)";
                return false;
            }

            if (!string.IsNullOrEmpty(node.SubBranchId) && !IsSubBranchPowered(node.SubBranchId, operationalSubCores))
            {
                dormantReason = AtlasLocalization.SafeCanTranslate("TM_Atlas_Dormant_NeedSubCore")
                    ? "TM_Atlas_Dormant_NeedSubCore".Translate(AtlasLocalization.SubBranchLabel(node.SubBranchId)).Resolve()
                    : $"Dormant: build/activate an Atlas Sub-Core for {AtlasLocalization.SubBranchLabel(node.SubBranchId)}";
                return false;
            }

            return true;
        }

        public bool IsNodeDormant(string nodeId, out string dormantReason)
        {
            dormantReason = null;
            if (string.IsNullOrEmpty(nodeId) || nodeId == ColonyAtlasGraph.OriginId || !IsUnlocked(nodeId) || !IsHeartSystemEnforced)
                return false;

            var node = ColonyAtlasGraph.Get(nodeId);
            if (node == null) return false;

            float eff = GetGlobalHeartEfficiency(out bool hasHeart, out int operationalSubCores);
            if (!hasHeart)
            {
                dormantReason = AtlasLocalization.SafeCanTranslate("TM_Atlas_Dormant_NoHeart")
                    ? "TM_Atlas_Dormant_NoHeart".Translate().Resolve()
                    : "Dormant: construct an active Heart of the Colony";
                return true;
            }
            if (eff <= 0.005f)
            {
                dormantReason = AtlasLocalization.SafeCanTranslate("TM_Atlas_Dormant_StarvedHeart")
                    ? "TM_Atlas_Dormant_StarvedHeart".Translate().Resolve()
                    : "Dormant: Heart of the Colony is starved of mana (0% resonance)";
                return true;
            }

            if (!IsNodeStructurallyAwake(node, operationalSubCores, out dormantReason))
                return true;

            return false;
        }

        public int GetEffectiveNodeLevel(string nodeId)
        {
            int raw = GetNodeLevel(nodeId);
            if (raw <= 0 || nodeId == ColonyAtlasGraph.OriginId || !IsHeartSystemEnforced)
                return raw;
            if (IsNodeDormant(nodeId, out _))
                return 0;
            return Math.Min(raw, MaxUnlockedNodeLevel);
        }

        public int AdditionalLevelsInvested
        {
            get
            {
                int extra = 0;
                foreach (string id in unlockedNodes)
                {
                    if (id == ColonyAtlasGraph.OriginId) continue;
                    int lvl = GetNodeLevel(id);
                    if (lvl > 1) extra += lvl - 1;
                }
                return extra;
            }
        }

        public int TotalLevelsInvested
        {
            get
            {
                int sum = 0;
                foreach (string id in unlockedNodes)
                {
                    if (id == ColonyAtlasGraph.OriginId) continue;
                    var node = ColonyAtlasGraph.Get(id);
                    if (node != null)
                        sum += GetNodeLevel(id);
                }
                return sum;
            }
        }

        public int TotalMaxLevels
        {
            get
            {
                int sum = 0;
                var all = ColonyAtlasGraph.AllNodes;
                for (int i = 0; i < all.Count; i++)
                {
                    if (all[i].Tier != AtlasNodeTier.Origin)
                        sum += all[i].MaxLevel;
                }
                return sum;
            }
        }

        public int GetNodeLevel(string nodeId)
        {
            if (string.IsNullOrEmpty(nodeId)) return 0;
            if (nodeId == ColonyAtlasGraph.OriginId) return 1;
            if (!unlockedNodes.Contains(nodeId)) return 0;
            int raw = nodeLevels != null && nodeLevels.TryGetValue(nodeId, out int v) && v >= 1 ? v : 1;
            var node = ColonyAtlasGraph.Get(nodeId);
            return node != null ? Math.Min(raw, node.MaxLevel) : raw;
        }

        public bool IsUnlocked(string nodeId)
            => !string.IsNullOrEmpty(nodeId) && (nodeId == ColonyAtlasGraph.OriginId || unlockedNodes.Contains(nodeId));

        public bool IsMaxLevel(string nodeId)
        {
            if (string.IsNullOrEmpty(nodeId)) return false;
            if (nodeId == ColonyAtlasGraph.OriginId) return true;
            var node = ColonyAtlasGraph.Get(nodeId);
            return node != null && GetNodeLevel(nodeId) >= node.MaxLevel;
        }

        public bool IsCappedByMasterySeal(string nodeId)
        {
            if (!IsHeartSystemEnforced || string.IsNullOrEmpty(nodeId) || nodeId == ColonyAtlasGraph.OriginId || !IsUnlocked(nodeId))
                return false;
            var node = ColonyAtlasGraph.Get(nodeId);
            if (node == null) return false;
            int cur = GetNodeLevel(nodeId);
            return cur < node.MaxLevel && cur >= MaxUnlockedNodeLevel;
        }

        public bool CanUpgrade(string nodeId)
        {
            if (string.IsNullOrEmpty(nodeId) || nodeId == ColonyAtlasGraph.OriginId || !IsUnlocked(nodeId))
                return false;
            var node = ColonyAtlasGraph.Get(nodeId);
            if (node == null) return false;
            int cur = GetNodeLevel(nodeId);
            if (cur >= node.MaxLevel) return false;
            if (IsHeartSystemEnforced)
            {
                if (IsNodeDormant(nodeId, out _))
                    return false;
                if (cur >= MaxUnlockedNodeLevel)
                    return false;
            }
            return true;
        }

        public int GetNextLevelCost(string nodeId)
        {
            var node = ColonyAtlasGraph.Get(nodeId);
            if (node == null) return 0;
            return node.GetCostForNextLevel(GetNodeLevel(nodeId));
        }

        public bool IsGraphAdjacentAvailable(string nodeId, bool allowDormantNeighbors = false)
        {
            if (string.IsNullOrEmpty(nodeId) || IsUnlocked(nodeId)) return false;
            var node = ColonyAtlasGraph.Get(nodeId);
            if (node == null) return false;
            if (node.IsStandaloneEntry)
            {
                var cl = ColonyAtlasGraph.GetCluster(node.ClusterId);
                return cl?.Spec == null || cl.Spec.IsAccessAllowed();
            }
            for (int i = 0; i < node.Neighbors.Count; i++)
            {
                string nb = node.Neighbors[i];
                if (!IsUnlocked(nb))
                    continue;
                if (!allowDormantNeighbors && IsHeartSystemEnforced && IsNodeDormant(nb, out _))
                    continue;
                return true;
            }
            return false;
        }

        public bool CheckInfrastructureGateForUnlock(AtlasNode node, out string gateBlockReason)
        {
            gateBlockReason = null;
            if (!IsHeartSystemEnforced || node == null || node.Tier == AtlasNodeTier.Origin)
                return true;

            float eff = GetGlobalHeartEfficiency(out bool hasHeart, out int operationalSubCores);
            if (!hasHeart)
            {
                gateBlockReason = AtlasLocalization.SafeCanTranslate("TM_Atlas_Gate_NeedHeart")
                    ? "TM_Atlas_Gate_NeedHeart".Translate().Resolve()
                    : "Requires Heart of the Colony";
                return false;
            }
            if (eff <= 0.01f)
            {
                gateBlockReason = AtlasLocalization.SafeCanTranslate("TM_Atlas_Gate_HeartNoMana")
                    ? "TM_Atlas_Gate_HeartNoMana".Translate().Resolve()
                    : "Heart of the Colony has 0% mana resonance";
                return false;
            }

            if (!string.IsNullOrEmpty(node.ClusterId))
            {
                var cl = ColonyAtlasGraph.GetCluster(node.ClusterId);
                bool isStandalone = cl?.Spec != null && cl.Spec.AccessMode == AtlasClusterAccessMode.Standalone;
                if (isStandalone)
                {
                    if (!IsStandaloneClusterUnsealed(node.ClusterId))
                    {
                        gateBlockReason = AtlasLocalization.SafeCanTranslate("TM_Atlas_Gate_NeedClusterSeal")
                            ? "TM_Atlas_Gate_NeedClusterSeal".Translate().Resolve()
                            : "Requires 1 Seal of Knowledge to unseal cluster";
                        return false;
                    }
                    return true;
                }
            }

            if (node.RingTier >= 2 && !IsBranchTier2Unsealed(node.Branch))
            {
                gateBlockReason = AtlasLocalization.SafeCanTranslate("TM_Atlas_Gate_NeedBranchSeal")
                    ? "TM_Atlas_Gate_NeedBranchSeal".Translate(AtlasLocalization.BranchLabel(node.Branch)).Resolve()
                    : $"Requires 1 Seal of Knowledge to unseal {AtlasLocalization.BranchLabel(node.Branch)} Tier 2";
                return false;
            }

            if (!string.IsNullOrEmpty(node.SubBranchId))
            {
                SyncLegacyBoundSubBranches();
                if (!IsSubBranchPowered(node.SubBranchId, operationalSubCores))
                {
                    bool alreadyListed = IsSubBranchBound(node.SubBranchId);
                    int freeSlots = Math.Max(0, operationalSubCores - BoundSubBranchCount);
                    if (alreadyListed || freeSlots <= 0)
                    {
                        gateBlockReason = AtlasLocalization.SafeCanTranslate("TM_Atlas_Gate_NeedSubCore")
                            ? "TM_Atlas_Gate_NeedSubCore".Translate(AtlasLocalization.SubBranchLabel(node.SubBranchId)).Resolve()
                            : $"Requires an unbound Atlas Sub-Core near the Heart ({AtlasLocalization.SubBranchLabel(node.SubBranchId)})";
                        return false;
                    }
                }
            }

            return true;
        }

        public bool IsAvailable(string nodeId)
        {
            if (!IsGraphAdjacentAvailable(nodeId))
                return false;
            if (!IsHeartSystemEnforced)
                return true;
            var node = ColonyAtlasGraph.Get(nodeId);
            return CheckInfrastructureGateForUnlock(node, out _);
        }

        private void EnsureCacheFresh()
        {
            if (cacheDirty || cachedGraphVersion != ColonyAtlasGraph.GraphVersion)
                RebuildCache();
        }

        public float GetBonus(AtlasStatType stat)
        {
            if (!(ModOptions.Settings.Instance?.enableColonyAtlas ?? true)) return 0f;
            EnsureCacheFresh();
            int idx = (int)stat;
            return idx >= 0 && idx < cachedTotals.Length ? cachedTotals[idx] : 0f;
        }

        public float GetExternalStatBonus(string statDefName, AtlasExternalStatMode mode, AtlasExternalStatTarget target)
        {
            if (!(ModOptions.Settings.Instance?.enableColonyAtlas ?? true)) return 0f;
            if (string.IsNullOrEmpty(statDefName)) return 0f;
            EnsureCacheFresh();
            return cachedExternalStats.TryGetValue(new ExternalStatCacheKey(statDefName, mode, target), out float val) ? val : 0f;
        }

        public float GetCustomBonus(string effectId)
        {
            if (!(ModOptions.Settings.Instance?.enableColonyAtlas ?? true)) return 0f;
            if (string.IsNullOrEmpty(effectId)) return 0f;
            EnsureCacheFresh();
            return cachedCustomBonuses.TryGetValue(effectId, out float val) ? val : 0f;
        }

        public IEnumerable<(AtlasExternalStatMod Meta, float Total)> GetActiveExternalStatBonuses()
        {
            EnsureCacheFresh();
            foreach (var kv in cachedExternalStats)
            {
                if (kv.Value > 0.0001f && cachedExternalMeta.TryGetValue(kv.Key, out var meta))
                    yield return (meta, kv.Value);
            }
        }

        public IEnumerable<(AtlasCustomEffectMod Meta, float Total)> GetActiveCustomBonuses()
        {
            EnsureCacheFresh();
            foreach (var kv in cachedCustomBonuses)
            {
                if (kv.Value > 0.0001f && cachedCustomMeta.TryGetValue(kv.Key, out var meta))
                    yield return (meta, kv.Value);
            }
        }

        public void RebuildCache()
        {
            Array.Clear(cachedTotals, 0, cachedTotals.Length);
            cachedExternalStats.Clear();
            cachedExternalMeta.Clear();
            cachedCustomBonuses.Clear();
            cachedCustomMeta.Clear();

            cachedGraphVersion = ColonyAtlasGraph.GraphVersion;
            SyncLegacyBoundSubBranches();

            float heartEfficiency = 1f;
            int operationalSubCores = 99;
            int levelCap = AbsoluteMaxNodeLevel;

            if (IsHeartSystemEnforced)
            {
                heartEfficiency = GetGlobalHeartEfficiency(out bool hasHeart, out operationalSubCores);
                if (!hasHeart || heartEfficiency <= 0.005f)
                {
                    cacheDirty = false;
                    return;
                }
                levelCap = MaxUnlockedNodeLevel;
            }

            foreach (string id in unlockedNodes)
            {
                var node = ColonyAtlasGraph.Get(id);
                if (node == null || node.Tier == AtlasNodeTier.Origin) continue;

                if (IsHeartSystemEnforced && !IsNodeStructurallyAwake(node, operationalSubCores, out _))
                    continue;

                int rawLevel = GetNodeLevel(id);
                int effectiveLevel = Math.Min(rawLevel, levelCap);
                if (effectiveLevel <= 0) continue;

                float mult = AtlasNode.BonusMultiplierForLevel(effectiveLevel) * heartEfficiency;
                for (int i = 0; i < node.Modifiers.Count; i++)
                {
                    var mod = node.Modifiers[i];
                    int idx = (int)mod.Stat;
                    if (idx >= 0 && idx < cachedTotals.Length)
                        cachedTotals[idx] += mod.Value * mult;
                }
                for (int i = 0; i < node.ExternalStatModifiers.Count; i++)
                {
                    var mod = node.ExternalStatModifiers[i];
                    if (string.IsNullOrEmpty(mod.StatDefName)) continue;
                    var key = new ExternalStatCacheKey(mod.StatDefName, mod.Mode, mod.Target);
                    cachedExternalStats.TryGetValue(key, out float cur);
                    cachedExternalStats[key] = cur + mod.Value * mult;
                    if (!cachedExternalMeta.ContainsKey(key))
                        cachedExternalMeta[key] = mod;
                }
                for (int i = 0; i < node.CustomModifiers.Count; i++)
                {
                    var mod = node.CustomModifiers[i];
                    if (string.IsNullOrEmpty(mod.EffectId)) continue;
                    cachedCustomBonuses.TryGetValue(mod.EffectId, out float cur);
                    cachedCustomBonuses[mod.EffectId] = cur + mod.Value * mult;
                    if (!cachedCustomMeta.ContainsKey(mod.EffectId))
                        cachedCustomMeta[mod.EffectId] = mod;
                }
            }
            cacheDirty = false;
        }

        // ==================== Currency Counting, Consumption & Seal Assembly ====================

        public int CountAvailableCurrencyByDefName(string defName)
        {
            var playerFaction = Faction.OfPlayerSilentFail;
            var itemDef = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            var maps = ownerGame?.Maps ?? Find.Maps;
            if (playerFaction == null || itemDef == null || maps == null) return 0;

            int total = 0;
            for (int m = 0; m < maps.Count; m++)
            {
                var map = maps[m];
                if (!IsPlayerColonyOrGravshipMap(map) || map.listerThings == null) continue;
                var things = map.listerThings.ThingsOfDef(itemDef);
                if (things == null) continue;
                for (int i = 0; i < things.Count; i++)
                {
                    var t = things[i];
                    if (t != null && !t.Destroyed && t.Spawned && !t.IsForbidden(playerFaction))
                        total += t.stackCount;
                }
            }
            return total;
        }

        private bool TryConsumeCurrencyByDefName(string defName, int amount, out Map firstConsumedMap, out IntVec3 firstConsumedPos)
        {
            firstConsumedMap = null;
            firstConsumedPos = IntVec3.Invalid;
            if (amount <= 0) return true;
            if (CountAvailableCurrencyByDefName(defName) < amount) return false;

            var playerFaction = Faction.OfPlayerSilentFail;
            var itemDef = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            var maps = ownerGame?.Maps ?? Find.Maps;
            if (playerFaction == null || itemDef == null || maps == null) return false;

            int remaining = amount;
            for (int m = 0; m < maps.Count && remaining > 0; m++)
            {
                var map = maps[m];
                if (!IsPlayerColonyOrGravshipMap(map) || map.listerThings == null) continue;
                var things = new List<Thing>(map.listerThings.ThingsOfDef(itemDef));
                for (int i = 0; i < things.Count && remaining > 0; i++)
                {
                    var t = things[i];
                    if (t == null || t.Destroyed || !t.Spawned || t.IsForbidden(playerFaction)) continue;
                    if (firstConsumedMap == null)
                    {
                        firstConsumedMap = map;
                        firstConsumedPos = t.Position;
                    }
                    int take = Math.Min(t.stackCount, remaining);
                    if (take >= t.stackCount)
                    {
                        map.listerThings.AllThings.Remove(t);
                        map.listerThings.ThingsOfDef(itemDef)?.Remove(t);
                        t.Destroy(DestroyMode.Vanish);
                    }
                    else
                    {
                        t.SplitOff(take).Destroy(DestroyMode.Vanish);
                    }
                    remaining -= take;
                }
            }
            return remaining == 0;
        }

        public int CountAvailableNotes() => CountAvailableCurrencyByDefName(DevelopmentNotesDefName);
        public int CountAvailableCodices() => CountAvailableCurrencyByDefName(ColonyAtlasDefs.AetherCodexDefName);
        public int CountAvailableSeals() => CountAvailableCurrencyByDefName(ColonyAtlasDefs.KnowledgeSealDefName);
        public int CountAvailableFragments() => CountAvailableCurrencyByDefName(ColonyAtlasDefs.AxiomFragmentDefName);

        public int CountAvailableCurrencyForStep(AtlasNode node, int currentLevel)
        {
            if (node == null) return 0;
            bool useCodex = IsHeartSystemEnforced && node.RequiresAetherCodexForStep(currentLevel);
            return useCodex ? CountAvailableCodices() : CountAvailableNotes();
        }

        public bool UsesAetherCodexForStep(AtlasNode node, int currentLevel)
            => IsHeartSystemEnforced && node != null && node.RequiresAetherCodexForStep(currentLevel);

        public bool TryAssembleKnowledgeSeal(bool freeGodMode = false)
        {
            ThingDef sealDef = DefDatabase<ThingDef>.GetNamedSilentFail(ColonyAtlasDefs.KnowledgeSealDefName);
            if (sealDef == null) return false;

            Map dropMap = null;
            IntVec3 dropPos = IntVec3.Invalid;

            if (!freeGodMode)
            {
                if (!TryConsumeCurrencyByDefName(ColonyAtlasDefs.AxiomFragmentDefName, ColonyAtlasDefs.FragmentsPerKnowledgeSeal, out dropMap, out dropPos))
                    return false;
            }

            if (dropMap == null)
            {
                var maps = ownerGame?.Maps ?? Find.Maps;
                if (maps != null)
                {
                    for (int i = 0; i < maps.Count; i++)
                    {
                        if (IsPlayerColonyOrGravshipMap(maps[i]))
                        {
                            dropMap = maps[i];
                            dropPos = ResolveItemDropSpot(dropMap, sealDef);
                            break;
                        }
                    }
                }
            }
            if (dropMap == null) return false;

            Thing seal = Verse.Current.Game?.uniqueIDsManager != null
                ? ThingMaker.MakeThing(sealDef)
                : (Thing)Activator.CreateInstance(sealDef.thingClass ?? typeof(ThingWithComps));
            seal.def = sealDef;
            seal.stackCount = 1;
            if (dropMap.terrainGrid != null && dropPos.InBounds(dropMap))
            {
                GenPlace.TryPlaceThing(seal, dropPos, dropMap, ThingPlaceMode.Near);
            }
            else if (dropMap.listerThings != null)
            {
                // Headless unit test map without terrainGrid
                typeof(Thing).GetField("positionInt", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(seal, dropPos.IsValid ? dropPos : new IntVec3(1, 0, 1));
                typeof(Thing).GetField("mapIndexOrState", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(seal, (sbyte)(ownerGame?.Maps?.IndexOf(dropMap) ?? 0));
                dropMap.listerThings.Add(seal);
            }
            return true;
        }

        private bool TryConsumeOneSealOrTenFragments(bool freeGodMode)
        {
            if (freeGodMode) return true;
            if (TryConsumeCurrencyByDefName(ColonyAtlasDefs.KnowledgeSealDefName, 1, out _, out _))
            {
                totalSealsSpent++;
                return true;
            }
            if (TryConsumeCurrencyByDefName(ColonyAtlasDefs.AxiomFragmentDefName, ColonyAtlasDefs.FragmentsPerKnowledgeSeal, out _, out _))
            {
                totalSealsSpent++;
                return true;
            }
            return false;
        }

        public bool CanAffordOneSeal(bool freeGodMode = false)
            => freeGodMode || CountAvailableSeals() >= 1 || CountAvailableFragments() >= ColonyAtlasDefs.FragmentsPerKnowledgeSeal;

        public bool TryUnsealBranchTier2(AtlasBranch branch, bool freeGodMode = false)
        {
            if (branch == AtlasBranch.Origin || unsealedBranches.Contains(branch))
                return false;
            if (!TryConsumeOneSealOrTenFragments(freeGodMode))
                return false;

            unsealedBranches.Add(branch);
            cacheDirty = true;
            AtlasClusterRegistry.NotifyAtlasStateChanged();
            return true;
        }

        public bool TryUnsealStandaloneCluster(string clusterId, bool freeGodMode = false)
        {
            if (string.IsNullOrEmpty(clusterId) || unsealedStandaloneClusters.Contains(clusterId))
                return false;
            if (!TryConsumeOneSealOrTenFragments(freeGodMode))
                return false;

            unsealedStandaloneClusters.Add(clusterId);
            cacheDirty = true;
            AtlasClusterRegistry.NotifyAtlasStateChanged();
            return true;
        }

        public bool TryRaiseMasteryLevelCap(bool freeGodMode = false)
        {
            int cur = Mathf.Clamp(maxUnlockedNodeLevel, 1, AbsoluteMaxNodeLevel);
            if (cur >= AbsoluteMaxNodeLevel)
                return false;
            if (!TryConsumeOneSealOrTenFragments(freeGodMode))
                return false;

            maxUnlockedNodeLevel = cur + 1;
            cacheDirty = true;
            AtlasClusterRegistry.NotifyAtlasStateChanged();
            return true;
        }

        // ==================== Node Unlock & Upgrade ====================

        public bool TryUnlock(string nodeId, bool freeGodMode = false)
        {
            var node = ColonyAtlasGraph.Get(nodeId);
            if (node == null || IsUnlocked(nodeId)) return false;

            if (freeGodMode)
            {
                if (!IsGraphAdjacentAvailable(nodeId, allowDormantNeighbors: true)) return false;
            }
            else
            {
                if (!IsAvailable(nodeId)) return false;
            }

            int cost = node.GetCostForNextLevel(0);
            bool useCodex = UsesAetherCodexForStep(node, 0);
            if (!freeGodMode)
            {
                string currencyDef = useCodex ? ColonyAtlasDefs.AetherCodexDefName : DevelopmentNotesDefName;
                if (!TryConsumeCurrencyByDefName(currencyDef, cost, out _, out _))
                    return false;
                if (useCodex) totalCodicesSpent += cost;
                else totalNotesSpent += cost;
            }

            if (IsHeartSystemEnforced && !string.IsNullOrEmpty(node.SubBranchId))
            {
                if (!boundSubBranches.Contains(node.SubBranchId))
                    boundSubBranches.Add(node.SubBranchId);
                if (freeGodMode)
                    unsealedBranches.Add(node.Branch);
            }
            else if (IsHeartSystemEnforced && freeGodMode && node.RingTier >= 2)
            {
                if (!string.IsNullOrEmpty(node.ClusterId))
                    unsealedStandaloneClusters.Add(node.ClusterId);
                else
                    unsealedBranches.Add(node.Branch);
            }

            unlockedNodes.Add(nodeId);
            nodeLevels[nodeId] = 1;
            cacheDirty = true;
            AtlasClusterRegistry.NotifyAtlasStateChanged();
            CoreBridge.NotifyAtlasNodeChanged(nodeId, 0, 1, freeGodMode ? 0 : cost);
            return true;
        }

        public bool TryUpgrade(string nodeId, bool freeGodMode = false)
        {
            var node = ColonyAtlasGraph.Get(nodeId);
            if (node == null || !IsUnlocked(nodeId) || nodeId == ColonyAtlasGraph.OriginId)
                return false;

            int curLevel = GetNodeLevel(nodeId);
            if (curLevel >= node.MaxLevel) return false;
            if (!freeGodMode && !CanUpgrade(nodeId)) return false;

            int cost = node.GetCostForNextLevel(curLevel);
            if (cost <= 0) return false;

            bool useCodex = UsesAetherCodexForStep(node, curLevel);
            if (!freeGodMode)
            {
                string currencyDef = useCodex ? ColonyAtlasDefs.AetherCodexDefName : DevelopmentNotesDefName;
                if (!TryConsumeCurrencyByDefName(currencyDef, cost, out _, out _))
                    return false;
                if (useCodex) totalCodicesSpent += cost;
                else totalNotesSpent += cost;
            }
            else if (IsHeartSystemEnforced && curLevel + 1 > maxUnlockedNodeLevel)
            {
                maxUnlockedNodeLevel = Math.Min(AbsoluteMaxNodeLevel, curLevel + 1);
            }

            unlockedNodes.Add(nodeId);
            nodeLevels[nodeId] = curLevel + 1;
            cacheDirty = true;
            AtlasClusterRegistry.NotifyAtlasStateChanged();
            CoreBridge.NotifyAtlasNodeChanged(nodeId, curLevel, curLevel + 1, freeGodMode ? 0 : cost);
            return true;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static void AdvanceNodeSynced(string nodeId, bool freeGodMode)
        {
            Current?.TryAdvanceNode(nodeId, freeGodMode);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static void UnlockPathSynced(string targetNodeId, bool freeGodMode)
        {
            Current?.TryUnlockPath(targetNodeId, freeGodMode);
        }

        public bool TryAdvanceNode(string nodeId, bool freeGodMode = false)
            => IsUnlocked(nodeId) ? TryUpgrade(nodeId, freeGodMode) : TryUnlock(nodeId, freeGodMode);

        public (List<string> Path, int TotalNotesCost, int TotalCodexCost) FindShortestLockedPathDetailed(string targetNodeId)
        {
            var empty = (new List<string>(), 0, 0);
            if (string.IsNullOrEmpty(targetNodeId) || IsUnlocked(targetNodeId)) return empty;
            var target = ColonyAtlasGraph.Get(targetNodeId);
            if (target == null) return empty;

            if (IsHeartSystemEnforced)
            {
                float eff = GetGlobalHeartEfficiency(out bool hasHeart, out _);
                if (!hasHeart || eff <= 0.01f)
                    return empty;
            }

            var dist = new Dictionary<string, int>(StringComparer.Ordinal);
            var prev = new Dictionary<string, string>(StringComparer.Ordinal);
            var visited = new HashSet<string>(StringComparer.Ordinal);
            var all = ColonyAtlasGraph.AllNodes;

            for (int i = 0; i < all.Count; i++)
            {
                var n = all[i];
                if (n == null || IsUnlocked(n.Id)) continue;
                if (IsAvailable(n.Id))
                {
                    dist[n.Id] = Math.Max(1, n.GetCostForNextLevel(0));
                    prev[n.Id] = null;
                }
            }

            while (true)
            {
                string bestId = null;
                int bestDist = int.MaxValue;
                foreach (var kv in dist)
                {
                    if (!visited.Contains(kv.Key) && kv.Value < bestDist)
                    {
                        bestDist = kv.Value;
                        bestId = kv.Key;
                    }
                }
                if (bestId == null) break;
                if (bestId == targetNodeId)
                {
                    var path = new List<string>();
                    string cur = targetNodeId;
                    while (!string.IsNullOrEmpty(cur))
                    {
                        path.Add(cur);
                        prev.TryGetValue(cur, out cur);
                    }
                    path.Reverse();

                    // Validate multi-subbranch capacity along the candidate path when Heart system is active
                    if (IsHeartSystemEnforced)
                    {
                        FindBestOperationalHeart(out int opSubs);
                        int freeSlots = Math.Max(0, opSubs - BoundSubBranchCount);
                        var newSubsNeeded = new HashSet<string>(StringComparer.Ordinal);
                        for (int p = 0; p < path.Count; p++)
                        {
                            var pn = ColonyAtlasGraph.Get(path[p]);
                            if (pn != null && !string.IsNullOrEmpty(pn.SubBranchId) && !IsSubBranchPowered(pn.SubBranchId, opSubs))
                                newSubsNeeded.Add(pn.SubBranchId);
                        }
                        if (newSubsNeeded.Count > freeSlots)
                            return empty;
                    }

                    int notesCost = 0;
                    int codexCost = 0;
                    for (int p = 0; p < path.Count; p++)
                    {
                        var pn = ColonyAtlasGraph.Get(path[p]);
                        if (pn == null) continue;
                        int step = Math.Max(1, pn.GetCostForNextLevel(0));
                        if (UsesAetherCodexForStep(pn, 0)) codexCost += step;
                        else notesCost += step;
                    }
                    return (path, notesCost, codexCost);
                }

                visited.Add(bestId);
                var u = ColonyAtlasGraph.Get(bestId);
                if (u?.Neighbors == null) continue;
                for (int i = 0; i < u.Neighbors.Count; i++)
                {
                    string nbId = u.Neighbors[i];
                    if (string.IsNullOrEmpty(nbId) || IsUnlocked(nbId) || visited.Contains(nbId)) continue;
                    var nbNode = ColonyAtlasGraph.Get(nbId);
                    if (nbNode == null) continue;
                    if (IsHeartSystemEnforced && !CheckInfrastructureGateForUnlock(nbNode, out _))
                        continue;

                    int w = Math.Max(1, nbNode.GetCostForNextLevel(0));
                    int cand = bestDist + w;
                    if (!dist.TryGetValue(nbId, out int curDist) || cand < curDist)
                    {
                        dist[nbId] = cand;
                        prev[nbId] = bestId;
                    }
                }
            }

            return empty;
        }

        public (List<string> Path, int TotalCost) FindShortestLockedPath(string targetNodeId)
        {
            var (path, notesCost, codexCost) = FindShortestLockedPathDetailed(targetNodeId);
            return (path, notesCost + codexCost);
        }

        public bool CanAffordPath(int notesCost, int codexCost, bool freeGodMode = false)
        {
            if (freeGodMode) return true;
            return CountAvailableNotes() >= notesCost && CountAvailableCodices() >= codexCost;
        }

        public bool TryUnlockPath(string targetNodeId, bool freeGodMode = false)
        {
            var (path, notesCost, codexCost) = FindShortestLockedPathDetailed(targetNodeId);
            if (path.Count == 0) return false;
            if (!CanAffordPath(notesCost, codexCost, freeGodMode)) return false;
            for (int i = 0; i < path.Count; i++)
            {
                if (!TryUnlock(path[i], freeGodMode))
                    return false;
            }
            return true;
        }

        private static IntVec3 ResolveRefundDropSpot(Map map, ThingDef noteDef)
            => ResolveItemDropSpot(map, noteDef);

        private static IntVec3 ResolveItemDropSpot(Map map, ThingDef preferredStackDef)
        {
            var playerFaction = Faction.OfPlayerSilentFail;
            if (preferredStackDef != null && playerFaction != null && map.listerThings != null)
            {
                var existing = map.listerThings.ThingsOfDef(preferredStackDef);
                if (existing != null)
                {
                    for (int i = 0; i < existing.Count; i++)
                    {
                        var t = existing[i];
                        if (t != null && !t.Destroyed && t.Spawned && !t.IsForbidden(playerFaction) && t.Position.InBounds(map))
                            return t.Position;
                    }
                }
            }

            ThingDef heartDef = DefDatabase<ThingDef>.GetNamedSilentFail(ColonyAtlasDefs.ColonyHeartDefName);
            if (heartDef != null && map.listerThings != null)
            {
                var hearts = map.listerThings.ThingsOfDef(heartDef);
                if (hearts != null && hearts.Count > 0 && hearts[0] != null && hearts[0].Spawned)
                    return hearts[0].Position;
            }

            var engine = TryGetPlayerGravEngineOnMap(map);
            if (engine != null && engine.Spawned && engine.Position.InBounds(map))
                return engine.Position;

            var colonists = map.mapPawns?.FreeColonistsSpawned;
            if (colonists != null && colonists.Count > 0 && colonists[0] != null && colonists[0].Position.InBounds(map))
                return colonists[0].Position;

            if (map.terrainGrid == null)
                return map.Center;
            IntVec3 tradeSpot = DropCellFinder.TradeDropSpot(map);
            return tradeSpot.IsValid ? tradeSpot : map.Center;
        }

        private void SyncLegacyBoundSubBranches()
        {
            boundSubBranches ??= new List<string>();
            if (unlockedNodes == null || unlockedNodes.Count <= 1)
            {
                boundSubBranches.Clear();
                return;
            }

            var orderedSubIds = ColonyAtlasGraph.AllSubBranchIds;
            var presentInUnlocked = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in unlockedNodes)
            {
                if (id == ColonyAtlasGraph.OriginId) continue;
                var node = ColonyAtlasGraph.Get(id);
                if (node != null && !string.IsNullOrEmpty(node.SubBranchId))
                    presentInUnlocked.Add(node.SubBranchId);
            }
            boundSubBranches.RemoveAll(sb => !presentInUnlocked.Contains(sb));
            if (presentInUnlocked.Count == 0)
                return;

            for (int i = 0; i < orderedSubIds.Count; i++)
            {
                string sb = orderedSubIds[i];
                if (presentInUnlocked.Contains(sb) && !boundSubBranches.Contains(sb))
                    boundSubBranches.Add(sb);
            }
            foreach (string sb in presentInUnlocked)
            {
                if (!boundSubBranches.Contains(sb))
                    boundSubBranches.Add(sb);
            }
        }

        private void NormalizeUnlockedNodes()
        {
            var normalizedSet = new HashSet<string>(StringComparer.Ordinal) { ColonyAtlasGraph.OriginId };
            var normalizedLevels = new Dictionary<string, int>(StringComparer.Ordinal)
            {
                [ColonyAtlasGraph.OriginId] = 1
            };

            if (unlockedNodes != null)
            {
                foreach (string id in unlockedNodes)
                {
                    if (!string.IsNullOrWhiteSpace(id))
                    {
                        normalizedSet.Add(id);
                        normalizedLevels[id] = 1;
                    }
                }
            }

            if (nodeLevels != null)
            {
                foreach (var kv in nodeLevels)
                {
                    if (string.IsNullOrWhiteSpace(kv.Key) || kv.Value < 1)
                        continue;
                    normalizedSet.Add(kv.Key);
                    normalizedLevels[kv.Key] = kv.Key == ColonyAtlasGraph.OriginId ? 1 : kv.Value;
                }
            }

            unlockedNodes = normalizedSet;
            nodeLevels = normalizedLevels;
            unsealedBranches ??= new HashSet<AtlasBranch>();
            unsealedStandaloneClusters ??= new HashSet<string>(StringComparer.Ordinal);
            boundSubBranches ??= new List<string>();
            maxUnlockedNodeLevel = Mathf.Clamp(maxUnlockedNodeLevel < 1 ? 1 : maxUnlockedNodeLevel, 1, AbsoluteMaxNodeLevel);
            coreShardsDecoded = Mathf.Clamp(coreShardsDecoded, 0, ColonyAtlasDefs.MaxCoreShards);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref unlockedNodes, "TM_atlasUnlockedNodes", LookMode.Value);
            Scribe_Collections.Look(ref nodeLevels, "TM_atlasNodeLevels", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref unsealedBranches, "TM_atlasUnsealedBranches", LookMode.Value);
            Scribe_Collections.Look(ref unsealedStandaloneClusters, "TM_atlasUnsealedClusters", LookMode.Value);
            Scribe_Collections.Look(ref boundSubBranches, "TM_atlasBoundSubBranches", LookMode.Value);
            Scribe_Values.Look(ref maxUnlockedNodeLevel, "TM_atlasMaxUnlockedLevel", 1);
            Scribe_Values.Look(ref coreShardsDecoded, "TM_atlasCoreShardsDecoded", 0);
            Scribe_Values.Look(ref totalNotesSpent, "TM_atlasTotalNotesSpent", 0);
            Scribe_Values.Look(ref totalCodicesSpent, "TM_atlasTotalCodicesSpent", 0);
            Scribe_Values.Look(ref totalSealsSpent, "TM_atlasTotalSealsSpent", 0);

            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                NormalizeUnlockedNodes();
                cacheDirty = true;
                if (ReferenceEquals(cachedGame, ownerGame) && !ReferenceEquals(cachedCurrent, this))
                {
                    cachedGame = null;
                    cachedCurrent = null;
                    cachedComponentIndex = -1;
                }
            }
            else if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                NormalizeUnlockedNodes();
                SyncLegacyBoundSubBranches();
                cacheDirty = true;
                BindAsCurrent();
                WireCoreBridge();
                AtlasClusterRegistry.NotifyAtlasStateChanged();
            }
        }
    }
}
