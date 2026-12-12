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

        private HashSet<string> unlockedNodes = new HashSet<string>(StringComparer.Ordinal);
        private Dictionary<string, int> nodeLevels = new Dictionary<string, int>(StringComparer.Ordinal);
        private int totalNotesSpent;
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
            AtlasClusterRegistry.NotifyAtlasStateChanged();
        }

        internal static void WireCoreBridge()
        {
            AtlasClusterRegistry.NodeUnlockedProvider = id => Current?.IsUnlocked(id) == true;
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

        public int UnlockedCount => Math.Max(0, unlockedNodes.Count - 1); // exclude Origin
        public int TotalUnlockableNodes => ColonyAtlasGraph.AllNodes.Count - 1;
        public int TotalNotesSpent => totalNotesSpent;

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

        public bool CanUpgrade(string nodeId)
        {
            if (string.IsNullOrEmpty(nodeId) || nodeId == ColonyAtlasGraph.OriginId || !IsUnlocked(nodeId))
                return false;
            var node = ColonyAtlasGraph.Get(nodeId);
            return node != null && GetNodeLevel(nodeId) < node.MaxLevel;
        }

        public int GetNextLevelCost(string nodeId)
        {
            var node = ColonyAtlasGraph.Get(nodeId);
            if (node == null) return 0;
            return node.GetCostForNextLevel(GetNodeLevel(nodeId));
        }

        public bool IsAvailable(string nodeId)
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
                if (IsUnlocked(node.Neighbors[i]))
                    return true;
            return false;
        }

        private void EnsureCacheFresh()
        {
            if (cacheDirty || cachedGraphVersion != ColonyAtlasGraph.GraphVersion)
                RebuildCache();
        }

        public float GetBonus(AtlasStatType stat)
        {
            EnsureCacheFresh();
            int idx = (int)stat;
            return idx >= 0 && idx < cachedTotals.Length ? cachedTotals[idx] : 0f;
        }

        public float GetExternalStatBonus(string statDefName, AtlasExternalStatMode mode, AtlasExternalStatTarget target)
        {
            if (string.IsNullOrEmpty(statDefName)) return 0f;
            EnsureCacheFresh();
            return cachedExternalStats.TryGetValue(new ExternalStatCacheKey(statDefName, mode, target), out float val) ? val : 0f;
        }

        public float GetCustomBonus(string effectId)
        {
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
            foreach (string id in unlockedNodes)
            {
                var node = ColonyAtlasGraph.Get(id);
                if (node == null) continue;
                int level = GetNodeLevel(id);
                if (level <= 0) continue;
                float mult = AtlasNode.BonusMultiplierForLevel(level);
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

        public int CountAvailableNotes()
        {
            var playerFaction = Faction.OfPlayerSilentFail;
            var noteDef = DefDatabase<ThingDef>.GetNamedSilentFail(DevelopmentNotesDefName);
            if (playerFaction == null || noteDef == null || Find.Maps == null) return 0;
            int total = 0;
            var maps = Find.Maps;
            for (int m = 0; m < maps.Count; m++)
            {
                var map = maps[m];
                if (!IsPlayerColonyOrGravshipMap(map)) continue;
                var things = map.listerThings.ThingsOfDef(noteDef);
                for (int i = 0; i < things.Count; i++)
                {
                    var t = things[i];
                    if (t != null && !t.Destroyed && t.Spawned && !t.IsForbidden(playerFaction))
                        total += t.stackCount;
                }
            }
            return total;
        }

        private bool TryConsumeNotes(int amount)
        {
            if (amount <= 0) return true;
            if (CountAvailableNotes() < amount) return false;

            var playerFaction = Faction.OfPlayerSilentFail;
            var noteDef = DefDatabase<ThingDef>.GetNamedSilentFail(DevelopmentNotesDefName);
            if (playerFaction == null || noteDef == null) return false;

            int remaining = amount;
            var maps = Find.Maps;
            for (int m = 0; m < maps.Count && remaining > 0; m++)
            {
                var map = maps[m];
                if (!IsPlayerColonyOrGravshipMap(map)) continue;
                var things = new List<Thing>(map.listerThings.ThingsOfDef(noteDef));
                for (int i = 0; i < things.Count && remaining > 0; i++)
                {
                    var t = things[i];
                    if (t == null || t.Destroyed || !t.Spawned || t.IsForbidden(playerFaction)) continue;
                    int take = Math.Min(t.stackCount, remaining);
                    if (take >= t.stackCount)
                        t.Destroy(DestroyMode.Vanish);
                    else
                        t.SplitOff(take).Destroy(DestroyMode.Vanish);
                    remaining -= take;
                }
            }
            return remaining == 0;
        }

        public bool TryUnlock(string nodeId, bool freeGodMode = false)
        {
            var node = ColonyAtlasGraph.Get(nodeId);
            if (node == null || IsUnlocked(nodeId) || !IsAvailable(nodeId)) return false;

            int cost = node.GetCostForNextLevel(0);
            if (!freeGodMode)
            {
                if (!TryConsumeNotes(cost)) return false;
                totalNotesSpent += cost;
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
            if (node == null || !CanUpgrade(nodeId)) return false;

            int curLevel = GetNodeLevel(nodeId);
            int cost = node.GetCostForNextLevel(curLevel);
            if (cost <= 0) return false;

            if (!freeGodMode)
            {
                if (!TryConsumeNotes(cost)) return false;
                totalNotesSpent += cost;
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

        /// <summary>
        /// Computes the minimum-Notes-cost unlock sequence of currently locked nodes from any
        /// currently available entry point to <paramref name="targetNodeId"/>.
        /// </summary>
        public (List<string> Path, int TotalCost) FindShortestLockedPath(string targetNodeId)
        {
            var empty = (new List<string>(), 0);
            if (string.IsNullOrEmpty(targetNodeId) || IsUnlocked(targetNodeId)) return empty;
            var target = ColonyAtlasGraph.Get(targetNodeId);
            if (target == null) return empty;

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
                    return (path, bestDist);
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

        public bool TryUnlockPath(string targetNodeId, bool freeGodMode = false)
        {
            var (path, totalCost) = FindShortestLockedPath(targetNodeId);
            if (path.Count == 0) return false;
            if (!freeGodMode && CountAvailableNotes() < totalCost) return false;
            for (int i = 0; i < path.Count; i++)
            {
                if (!TryUnlock(path[i], freeGodMode))
                    return false;
            }
            return true;
        }

        private static IntVec3 ResolveRefundDropSpot(Map map, ThingDef noteDef)
        {
            var playerFaction = Faction.OfPlayerSilentFail;
            if (noteDef != null && playerFaction != null && map.listerThings != null)
            {
                var existingNotes = map.listerThings.ThingsOfDef(noteDef);
                for (int i = 0; i < existingNotes.Count; i++)
                {
                    var t = existingNotes[i];
                    if (t != null && !t.Destroyed && t.Spawned && !t.IsForbidden(playerFaction) && t.Position.InBounds(map))
                        return t.Position;
                }
            }

            var engine = TryGetPlayerGravEngineOnMap(map);
            if (engine != null && engine.Spawned && engine.Position.InBounds(map))
                return engine.Position;

            var colonists = map.mapPawns?.FreeColonistsSpawned;
            if (colonists != null && colonists.Count > 0 && colonists[0] != null && colonists[0].Position.InBounds(map))
                return colonists[0].Position;

            IntVec3 tradeSpot = DropCellFinder.TradeDropSpot(map);
            return tradeSpot.IsValid ? tradeSpot : map.Center;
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
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref unlockedNodes, "TM_atlasUnlockedNodes", LookMode.Value);
            Scribe_Collections.Look(ref nodeLevels, "TM_atlasNodeLevels", LookMode.Value, LookMode.Value);
            Scribe_Values.Look(ref totalNotesSpent, "TM_atlasTotalNotesSpent", 0);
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
                cacheDirty = true;
                BindAsCurrent();
                WireCoreBridge();
                AtlasClusterRegistry.NotifyAtlasStateChanged();
            }
        }
    }
}
