using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace TorannMagic.Core
{
    public delegate bool ResourceQueryDelegate(Pawn pawn, string resourceId, out float current, out float max);
    public delegate bool ResourceMutateDelegate(Pawn pawn, string resourceId, float delta);

    // Unified resource API for querying and consuming pawn energies (mana,
    // stamina, chi, blood, psionic, hate, light, herbs, spirit, and add-on
    // resources) without referencing RWoM-internal Need or Hediff subclasses.
    public static class TMResource
    {
        public static readonly string Mana = "TM_Mana";
        public static readonly string Stamina = "TM_Stamina";
        public static readonly string Chi = "TM_ChiHD";
        public static readonly string Blood = "TM_BloodHD";
        public static readonly string Psionic = "TM_PsionicHD";
        public static readonly string Hate = "TM_HateHD";
        public static readonly string Light = "TM_LightCapacitanceHD";
        public static readonly string Herbs = "TM_ApothecaryHerbsHD";
        public static readonly string Spirit = "TM_Spirit";

        private static readonly string[] BuiltInResourceIds =
        {
            Mana, Stamina, Chi, Blood, Psionic, Hate, Light, Herbs, Spirit
        };

        private readonly struct ProviderEntry
        {
            public readonly string Id;
            public readonly ResourceQueryDelegate Query;
            public readonly ResourceMutateDelegate Mutate;

            public ProviderEntry(string id, ResourceQueryDelegate query, ResourceMutateDelegate mutate)
            {
                Id = id;
                Query = query;
                Mutate = mutate;
            }
        }

        private static readonly Dictionary<string, ProviderEntry> providers =
            new Dictionary<string, ProviderEntry>(StringComparer.Ordinal);
        private static ProviderEntry[] snapshot = Array.Empty<ProviderEntry>();
        private static readonly HashSet<string> customResourceIds = new HashSet<string>(StringComparer.Ordinal);

        internal static Func<Pawn, string, (bool ok, float cur, float max)> HostQuery { private get; set; }
        internal static Func<Pawn, string, float, bool> HostMutate { private get; set; }

        private static void RebuildSnapshot()
        {
            if (providers.Count == 0)
            {
                snapshot = Array.Empty<ProviderEntry>();
                return;
            }
            var next = new ProviderEntry[providers.Count];
            int i = 0;
            foreach (var kv in providers)
            {
                next[i++] = kv.Value;
            }
            snapshot = next;
        }

        public static bool RegisterProvider(
            string providerId,
            ResourceQueryDelegate query,
            ResourceMutateDelegate mutate = null,
            IEnumerable<string> resourceIds = null)
        {
            if (string.IsNullOrWhiteSpace(providerId) || query == null) return false;
            providers[providerId] = new ProviderEntry(providerId, query, mutate);
            if (resourceIds != null)
            {
                foreach (string rid in resourceIds)
                {
                    if (!string.IsNullOrWhiteSpace(rid))
                        customResourceIds.Add(rid);
                }
            }
            RebuildSnapshot();
            return true;
        }

        public static bool UnregisterProvider(string providerId)
        {
            if (string.IsNullOrWhiteSpace(providerId)) return false;
            bool removed = providers.Remove(providerId);
            if (removed) RebuildSnapshot();
            return removed;
        }

        public static Need FindNeed(Pawn pawn, string resourceDefName)
        {
            if (pawn?.needs == null || string.IsNullOrEmpty(resourceDefName)) return null;
            var def = DefDatabase<NeedDef>.GetNamedSilentFail(resourceDefName);
            return def == null ? null : pawn.needs.TryGetNeed(def);
        }

        public static bool TryGetLevel(Pawn pawn, string resourceDefName, out float current, out float max)
        {
            current = 0f;
            max = 0f;
            if (pawn == null || string.IsNullOrEmpty(resourceDefName)) return false;

            var need = FindNeed(pawn, resourceDefName);
            if (need != null)
            {
                current = float.IsFinite(need.CurLevel) ? need.CurLevel : 0f;
                max = float.IsFinite(need.MaxLevel) ? need.MaxLevel : 0f;
                return true;
            }

            if (HostQuery != null)
            {
                try
                {
                    var res = HostQuery(pawn, resourceDefName);
                    if (res.ok)
                    {
                        current = float.IsFinite(res.cur) ? res.cur : 0f;
                        max = float.IsFinite(res.max) ? res.max : 0f;
                        return true;
                    }
                }
                catch (Exception e)
                {
                    Log.ErrorOnce("RWoM Core host resource query failed: " + e,
                        GenText.StableStringHash("rwom.core.resource.host.query"));
                }
            }

            var currentProviders = snapshot;
            for (int i = 0; i < currentProviders.Length; i++)
            {
                var p = currentProviders[i];
                try
                {
                    if (p.Query != null && p.Query(pawn, resourceDefName, out float c, out float m))
                    {
                        current = float.IsFinite(c) ? c : 0f;
                        max = float.IsFinite(m) ? m : 0f;
                        return true;
                    }
                }
                catch (Exception e)
                {
                    Log.ErrorOnce("RWoM Core resource provider query failed (" + p.Id + "): " + e,
                        GenText.StableStringHash("rwom.core.resource.query." + p.Id));
                }
            }
            return false;
        }

        public static bool TryConsume(Pawn pawn, string resourceDefName, float amount)
        {
            if (!float.IsFinite(amount) || amount < 0f || pawn == null || string.IsNullOrEmpty(resourceDefName)) return false;
            var need = FindNeed(pawn, resourceDefName);
            if (need != null)
            {
                if (!float.IsFinite(need.CurLevel) || need.CurLevel < amount) return false;
                if (amount > 0f) need.CurLevel -= amount;
                return true;
            }

            if (HostQuery != null && HostMutate != null)
            {
                try
                {
                    var res = HostQuery(pawn, resourceDefName);
                    if (res.ok)
                    {
                        if (!float.IsFinite(res.cur) || res.cur < amount) return false;
                        return amount == 0f || HostMutate(pawn, resourceDefName, -amount);
                    }
                }
                catch (Exception e)
                {
                    Log.ErrorOnce("RWoM Core host resource consume failed: " + e,
                        GenText.StableStringHash("rwom.core.resource.host.consume"));
                    return false;
                }
            }

            var currentProviders = snapshot;
            for (int i = 0; i < currentProviders.Length; i++)
            {
                var p = currentProviders[i];
                if (p.Query == null || p.Mutate == null) continue;
                try
                {
                    if (p.Query(pawn, resourceDefName, out float cur, out _))
                    {
                        if (!float.IsFinite(cur) || cur < amount) return false;
                        return amount == 0f || p.Mutate(pawn, resourceDefName, -amount);
                    }
                }
                catch (Exception e)
                {
                    Log.ErrorOnce("RWoM Core resource provider consume failed (" + p.Id + "): " + e,
                        GenText.StableStringHash("rwom.core.resource.consume." + p.Id));
                    return false;
                }
            }
            return false;
        }

        public static void TryAdd(Pawn pawn, string resourceDefName, float amount)
        {
            if (!float.IsFinite(amount) || amount <= 0f || pawn == null || string.IsNullOrEmpty(resourceDefName)) return;
            var need = FindNeed(pawn, resourceDefName);
            if (need != null)
            {
                if (float.IsFinite(need.CurLevel)) need.CurLevel += amount;
                return;
            }

            if (HostMutate != null)
            {
                try
                {
                    if (HostMutate(pawn, resourceDefName, amount)) return;
                }
                catch (Exception e)
                {
                    Log.ErrorOnce("RWoM Core host resource credit failed: " + e,
                        GenText.StableStringHash("rwom.core.resource.host.add"));
                    return;
                }
            }

            var currentProviders = snapshot;
            for (int i = 0; i < currentProviders.Length; i++)
            {
                var p = currentProviders[i];
                if (p.Mutate == null) continue;
                try
                {
                    if (p.Mutate(pawn, resourceDefName, amount)) return;
                }
                catch (Exception e)
                {
                    Log.ErrorOnce("RWoM Core resource provider credit failed (" + p.Id + "): " + e,
                        GenText.StableStringHash("rwom.core.resource.add." + p.Id));
                    return;
                }
            }
        }

        public static IReadOnlyList<(string ResourceId, float Current, float Max)> GetAllResources(Pawn pawn)
        {
            if (pawn == null) return Array.Empty<(string, float, float)>();
            List<(string, float, float)> result = null;
            for (int i = 0; i < BuiltInResourceIds.Length; i++)
            {
                string id = BuiltInResourceIds[i];
                if (TryGetLevel(pawn, id, out float cur, out float max) && max > 0f)
                {
                    result ??= new List<(string, float, float)>(4);
                    result.Add((id, cur, max));
                }
            }
            foreach (string id in customResourceIds)
            {
                if (TryGetLevel(pawn, id, out float cur, out float max) && max > 0f)
                {
                    result ??= new List<(string, float, float)>(4);
                    result.Add((id, cur, max));
                }
            }
            return result != null ? result.AsReadOnly() : Array.Empty<(string, float, float)>();
        }

        public static bool IsMagicUser(Pawn pawn) => FindNeed(pawn, Mana) != null;

        public static bool IsMightUser(Pawn pawn) => FindNeed(pawn, Stamina) != null;
    }
}
