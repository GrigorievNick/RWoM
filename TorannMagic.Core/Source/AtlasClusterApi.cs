using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace TorannMagic.Core.Atlas
{
    public enum AtlasAnchorBranch
    {
        Warfare = 0,
        Craft = 1,
        Arcane = 2,
        Vitality = 3,
        Nature = 4,
        Medicine = 5
    }

    public enum AtlasClusterNodeTier
    {
        Minor = 1,
        Notable = 2,
        Keystone = 3
    }

    public enum AtlasClusterAccessMode
    {
        /// <summary>Tethered to the parent branch's outer Keystone; requires reaching the branch rim.</summary>
        AnchoredToBranch = 0,
        /// <summary>Independent neighboring core on the outer orbit; entry gate can be unlocked directly (optionally gated by CanAccess).</summary>
        Standalone = 1
    }

    public enum AtlasExternalStatMode
    {
        FactorAdd = 0,       // val *= (1 + bonus)
        FactorInverse = 1,   // val /= (1 + bonus)
        OffsetAdd = 2,       // val += bonus
        OffsetSubtract = 3   // val -= bonus
    }

    public enum AtlasExternalStatTarget
    {
        Colonists = 0,
        TamedAnimals = 1,
        ColonistsAndTamedAnimals = 2
    }

    public readonly struct AtlasExternalStatMod
    {
        public readonly string StatDefName;
        public readonly float Value;
        public readonly AtlasExternalStatMode Mode;
        public readonly AtlasExternalStatTarget Target;
        public readonly string LabelKey;
        public readonly string FallbackLabel;
        public readonly bool IsFlat;

        public AtlasExternalStatMod(
            string statDefName,
            float value,
            AtlasExternalStatMode mode = AtlasExternalStatMode.FactorAdd,
            AtlasExternalStatTarget target = AtlasExternalStatTarget.Colonists,
            string labelKey = null,
            string fallbackLabel = null,
            bool isFlat = false)
        {
            StatDefName = statDefName ?? string.Empty;
            Value = value;
            Mode = mode;
            Target = target;
            LabelKey = labelKey;
            FallbackLabel = fallbackLabel;
            IsFlat = isFlat;
        }
    }

    public readonly struct AtlasCustomEffectMod
    {
        public readonly string EffectId;
        public readonly float Value;
        public readonly string LabelKey;
        public readonly string FallbackLabel;
        public readonly bool IsFlat;

        public AtlasCustomEffectMod(
            string effectId,
            float value,
            string labelKey = null,
            string fallbackLabel = null,
            bool isFlat = false)
        {
            EffectId = effectId ?? string.Empty;
            Value = value;
            LabelKey = labelKey;
            FallbackLabel = fallbackLabel;
            IsFlat = isFlat;
        }
    }

    public sealed class AtlasClusterNodeSpec
    {
        public string LocalId;
        public AtlasClusterNodeTier Tier;
        public string LabelKey;
        public string FallbackLabel;
        /// <summary>
        /// Local polar-aligned offset from the cluster gate node:
        /// x = radial outward distance, y = tangential offset.
        /// Automatically rotated to match the cluster's orbital angle.
        /// </summary>
        public Vector2 LocalOffset;
        public int Cost;
        public readonly List<AtlasExternalStatMod> StatModifiers = new();
        public readonly List<AtlasCustomEffectMod> CustomModifiers = new();
    }

    public sealed class AtlasClusterSpec
    {
        public string Id;
        public string LabelKey;
        public string FallbackLabel;
        public string SourceModName;
        public AtlasAnchorBranch AnchorBranch;
        public Color AccentColor;
        public AtlasClusterAccessMode AccessMode = AtlasClusterAccessMode.AnchoredToBranch;
        public Func<bool> CanAccess;
        public string LockedReasonKey;
        public string LockedReasonFallback;
        public string EntryLocalId;
        public readonly List<AtlasClusterNodeSpec> Nodes = new();
        public readonly List<(string FromLocalId, string ToLocalId)> Links = new();

        public string FullNodeId(string localId) => $"ext_{Id}_{localId}";
        public bool IsAccessAllowed() => CanAccess == null || CanAccess();
    }

    /// <summary>
    /// Fluent builder for third-party mods and RWoM Integrations to register
    /// satellite sub-constellations attached to the outer rim of the Colony Atlas.
    /// </summary>
    public sealed class AtlasClusterBuilder
    {
        private readonly AtlasClusterSpec spec;

        private AtlasClusterBuilder(AtlasClusterSpec spec)
        {
            this.spec = spec;
        }

        public static AtlasClusterBuilder Create(
            string id,
            string labelKey,
            string fallbackLabel,
            string sourceModName,
            AtlasAnchorBranch anchorBranch,
            Color accentColor)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("Cluster id cannot be empty.", nameof(id));

            return new AtlasClusterBuilder(new AtlasClusterSpec
            {
                Id = id.Trim(),
                LabelKey = labelKey,
                FallbackLabel = fallbackLabel ?? id,
                SourceModName = sourceModName ?? fallbackLabel ?? id,
                AnchorBranch = anchorBranch,
                AccentColor = accentColor
            });
        }

        public AtlasClusterBuilder SetEntry(string localId)
        {
            spec.EntryLocalId = localId;
            return this;
        }

        public AtlasClusterBuilder WithAccessMode(AtlasClusterAccessMode mode)
        {
            spec.AccessMode = mode;
            return this;
        }

        public AtlasClusterBuilder AsStandalone(
            Func<bool> canAccess = null,
            string lockedReasonKey = null,
            string lockedReasonFallback = null)
        {
            spec.AccessMode = AtlasClusterAccessMode.Standalone;
            spec.CanAccess = canAccess;
            spec.LockedReasonKey = lockedReasonKey;
            spec.LockedReasonFallback = lockedReasonFallback;
            return this;
        }

        public AtlasClusterBuilder AddNode(
            string localId,
            AtlasClusterNodeTier tier,
            string labelKey,
            string fallbackLabel,
            float radialOut,
            float tangential,
            int cost,
            AtlasExternalStatMod[] statMods = null,
            AtlasCustomEffectMod[] customMods = null)
        {
            var node = new AtlasClusterNodeSpec
            {
                LocalId = localId,
                Tier = tier,
                LabelKey = labelKey,
                FallbackLabel = fallbackLabel ?? localId,
                LocalOffset = new Vector2(radialOut, tangential),
                Cost = Math.Max(1, cost)
            };
            if (statMods != null)
            {
                for (int i = 0; i < statMods.Length; i++)
                    node.StatModifiers.Add(statMods[i]);
            }
            if (customMods != null)
            {
                for (int i = 0; i < customMods.Length; i++)
                    node.CustomModifiers.Add(customMods[i]);
            }
            spec.Nodes.Add(node);
            if (string.IsNullOrEmpty(spec.EntryLocalId))
                spec.EntryLocalId = localId;
            return this;
        }

        public AtlasClusterBuilder Link(string fromLocalId, string toLocalId)
        {
            if (!string.IsNullOrEmpty(fromLocalId) && !string.IsNullOrEmpty(toLocalId))
                spec.Links.Add((fromLocalId, toLocalId));
            return this;
        }

        public AtlasClusterSpec Build() => spec;

        public AtlasClusterSpec Register()
        {
            AtlasClusterRegistry.RegisterCluster(spec);
            return spec;
        }
    }

    /// <summary>
    /// Public Core registry and runtime query bridge for Colony Atlas satellite clusters.
    /// Third-party mods only need to reference TorannMagic.Core.dll.
    /// </summary>
    public static class AtlasClusterRegistry
    {
        private static readonly List<AtlasClusterSpec> clusters = new();
        private static readonly Dictionary<string, AtlasClusterSpec> byId = new(StringComparer.Ordinal);
        private static int version;

        public static int Version => version;
        public static IReadOnlyList<AtlasClusterSpec> Clusters => clusters;

        public static event Action OnClustersChanged;
        public static event Action OnAtlasStateChanged;

        // Wired by GameComponent_ColonyAtlas in TorannMagic.dll
        public static Func<string, bool> NodeUnlockedProvider;
        public static Func<string, float> CustomBonusProvider;

        public static void RegisterCluster(AtlasClusterSpec spec)
        {
            if (spec == null || string.IsNullOrWhiteSpace(spec.Id) || spec.Nodes.Count == 0)
                return;

            if (byId.TryGetValue(spec.Id, out var existing))
            {
                int idx = clusters.IndexOf(existing);
                if (idx >= 0) clusters[idx] = spec;
                else clusters.Add(spec);
            }
            else
            {
                clusters.Add(spec);
            }
            byId[spec.Id] = spec;
            version++;
            try { OnClustersChanged?.Invoke(); }
            catch (Exception ex) { Log.Error($"[RWoM Core.Atlas] OnClustersChanged handler failed: {ex}"); }
        }

        public static bool UnregisterCluster(string clusterId)
        {
            if (string.IsNullOrWhiteSpace(clusterId) || !byId.TryGetValue(clusterId, out var existing))
                return false;
            byId.Remove(clusterId);
            clusters.Remove(existing);
            version++;
            try { OnClustersChanged?.Invoke(); }
            catch (Exception ex) { Log.Error($"[RWoM Core.Atlas] OnClustersChanged handler failed: {ex}"); }
            return true;
        }

        public static AtlasClusterSpec GetCluster(string clusterId)
            => !string.IsNullOrEmpty(clusterId) && byId.TryGetValue(clusterId, out var spec) ? spec : null;

        public static bool IsNodeUnlocked(string fullNodeId)
        {
            if (string.IsNullOrEmpty(fullNodeId)) return false;
            var provider = NodeUnlockedProvider;
            return provider != null && provider(fullNodeId);
        }

        public static bool IsClusterNodeUnlocked(string clusterId, string localId)
            => !string.IsNullOrEmpty(clusterId) && !string.IsNullOrEmpty(localId)
               && IsNodeUnlocked($"ext_{clusterId}_{localId}");

        public static float GetCustomBonus(string effectId)
        {
            if (string.IsNullOrEmpty(effectId)) return 0f;
            var provider = CustomBonusProvider;
            return provider != null ? provider(effectId) : 0f;
        }

        public static void NotifyAtlasStateChanged()
        {
            try { OnAtlasStateChanged?.Invoke(); }
            catch (Exception ex) { Log.Error($"[RWoM Core.Atlas] OnAtlasStateChanged handler failed: {ex}"); }
        }
    }
}
