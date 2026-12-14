using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace TorannMagic
{
    /// <summary>
    /// Preserves vanilla apparel/drug/food/reading/work policies, dropped weapon pickup state,
    /// and third-party modded weapon/loadout/assign policies (Weapon Policies, Manage Weapon Policies,
    /// Combat Extended LoadoutManager, Compositable Loadouts, Loadout Policies, AutoArm,
    /// Better Pawn Control, Simple Sidearms, etc.) when an Undead servant or player colonist
    /// dies and is later re-animated or resurrected.
    /// </summary>
    public static class UndeadPolicyRetention
    {
        public enum ModDictKeyKind
        {
            PawnRef = 0,
            PawnThingId = 1,
            PawnUniqueLoadId = 2
        }

        public sealed class ModPolicyDictRecord : IExposable
        {
            public string ManagerTypeName;
            public bool IsStaticField;
            public string FieldName;
            public ModDictKeyKind KeyKind;
            public string PolicyUniqueLoadId;
            public int PolicyIntId = -1;
            public string PolicyLabel;

            [Unsaved(false)]
            public object LiveManager;
            [Unsaved(false)]
            public IDictionary LiveDict;
            [Unsaved(false)]
            public object LiveValue;

            public void ExposeData()
            {
                Scribe_Values.Look(ref ManagerTypeName, "managerType");
                Scribe_Values.Look(ref IsStaticField, "isStatic", false);
                Scribe_Values.Look(ref FieldName, "field");
                Scribe_Values.Look(ref KeyKind, "keyKind", ModDictKeyKind.PawnRef);
                Scribe_Values.Look(ref PolicyUniqueLoadId, "policyLoadId");
                Scribe_Values.Look(ref PolicyIntId, "policyId", -1);
                Scribe_Values.Look(ref PolicyLabel, "policyLabel");
            }
        }

        public sealed class ModLinkListRecord
        {
            public IList LiveList;
            public FieldInfo PawnField;
            public PropertyInfo PawnProp;
            public object ClonedLink;
        }

        public sealed class ModThingCompRecord : IExposable
        {
            public string CompTypeName;
            public Dictionary<string, string> PersistedPolicyLoadIds = new Dictionary<string, string>();
            public Dictionary<string, int> PersistedPolicyIntIds = new Dictionary<string, int>();
            public Dictionary<string, string> PersistedPolicyLabels = new Dictionary<string, string>();

            [Unsaved(false)]
            public Dictionary<FieldInfo, object> LiveFieldSnapshots = new Dictionary<FieldInfo, object>();

            public void ExposeData()
            {
                Scribe_Values.Look(ref CompTypeName, "compType");
                Scribe_Collections.Look(ref PersistedPolicyLoadIds, "loadIds", LookMode.Value, LookMode.Value);
                Scribe_Collections.Look(ref PersistedPolicyIntIds, "intIds", LookMode.Value, LookMode.Value);
                Scribe_Collections.Look(ref PersistedPolicyLabels, "labels", LookMode.Value, LookMode.Value);
                if (Scribe.mode == LoadSaveMode.PostLoadInit)
                {
                    PersistedPolicyLoadIds ??= new Dictionary<string, string>();
                    PersistedPolicyIntIds ??= new Dictionary<string, int>();
                    PersistedPolicyLabels ??= new Dictionary<string, string>();
                }
            }
        }

        public sealed class PawnPolicySnapshot : IExposable
        {
            public Pawn Pawn;
            public bool WasUndead;
            public bool WasPlayerFaction;
            public bool HadExplicitOutfit;
            public ApparelPolicy SavedOutfit;
            public int SavedOutfitId = -1;
            public string SavedOutfitLabel;

            public DrugPolicy SavedDrugPolicy;
            public FoodPolicy SavedFoodPolicy;
            public ReadingPolicy SavedReadingPolicy;
            public Area SavedAreaRestriction;
            public bool HadHostilityResponse;
            public HostilityResponseMode SavedHostilityResponse = HostilityResponseMode.Attack;

            public Dictionary<string, int> WorkPriorities = new Dictionary<string, int>();
            public ThingWithComps LastPrimaryWeapon;
            public List<ThingWithComps> LastCarriedWeapons = new List<ThingWithComps>();

            public List<ModPolicyDictRecord> ModDictRecords = new List<ModPolicyDictRecord>();
            public List<ModThingCompRecord> ModCompRecords = new List<ModThingCompRecord>();

            [Unsaved(false)]
            public List<ModLinkListRecord> LiveLinkRecords = new List<ModLinkListRecord>();

            public void ExposeData()
            {
                Scribe_References.Look(ref Pawn, "pawn", saveDestroyedThings: true);
                Scribe_Values.Look(ref WasUndead, "wasUndead", false);
                Scribe_Values.Look(ref WasPlayerFaction, "wasPlayerFaction", false);
                Scribe_Values.Look(ref HadExplicitOutfit, "hadExplicitOutfit", false);
                Scribe_References.Look(ref SavedOutfit, "savedOutfit");
                Scribe_Values.Look(ref SavedOutfitId, "savedOutfitId", -1);
                Scribe_Values.Look(ref SavedOutfitLabel, "savedOutfitLabel");

                Scribe_References.Look(ref SavedDrugPolicy, "savedDrugPolicy");
                Scribe_References.Look(ref SavedFoodPolicy, "savedFoodPolicy");
                Scribe_References.Look(ref SavedReadingPolicy, "savedReadingPolicy");
                Scribe_References.Look(ref SavedAreaRestriction, "savedArea");
                Scribe_Values.Look(ref HadHostilityResponse, "hadHostility", false);
                Scribe_Values.Look(ref SavedHostilityResponse, "savedHostility", HostilityResponseMode.Attack);

                Scribe_Collections.Look(ref WorkPriorities, "workPriorities", LookMode.Value, LookMode.Value);
                Scribe_References.Look(ref LastPrimaryWeapon, "lastPrimaryWeapon");
                Scribe_Collections.Look(ref LastCarriedWeapons, "lastCarriedWeapons", LookMode.Reference);
                Scribe_Collections.Look(ref ModDictRecords, "modDictRecords", LookMode.Deep);
                Scribe_Collections.Look(ref ModCompRecords, "modCompRecords", LookMode.Deep);

                if (Scribe.mode == LoadSaveMode.PostLoadInit)
                {
                    WorkPriorities ??= new Dictionary<string, int>();
                    LastCarriedWeapons ??= new List<ThingWithComps>();
                    LastCarriedWeapons.RemoveAll(w => w == null);
                    ModDictRecords ??= new List<ModPolicyDictRecord>();
                    ModCompRecords ??= new List<ModThingCompRecord>();
                    LiveLinkRecords ??= new List<ModLinkListRecord>();
                }
            }
        }

        private static readonly string[] PolicyAssemblyOrTypeKeywords =
        {
            "Weapon", "Policy", "Policies", "Loadout", "Sidearm", "AutoArm",
            "BetterPawnControl", "Assign", "Armor", "Outfit", "Gear",
            "Inventory", "CombatExtended", "Compositable", "PocketSand"
        };

        private static List<Type> cachedStaticPolicyTypes;
        private static int cachedAssemblyCount = -1;

        private static readonly Dictionary<Pawn, PawnPolicySnapshot> fallbackSnapshots = new Dictionary<Pawn, PawnPolicySnapshot>();

        private static Dictionary<Pawn, PawnPolicySnapshot> ActiveStore()
        {
            var gc = Current.Game?.GetComponent<GameComponent_UndeadPolicyRetention>();
            return gc != null ? gc.SnapshotsByPawn : fallbackSnapshots;
        }

        public static void ClearFallbackStore() => fallbackSnapshots.Clear();

        private static bool IsPlayerLikeFaction(Faction faction)
        {
            if (faction == null) return false;
            if (faction.def?.isPlayer == true) return true;
            return Current.Game?.World?.factionManager != null && faction == Faction.OfPlayer;
        }

        public static bool ShouldTrackPawn(Pawn pawn)
        {
            if (pawn == null || pawn.Discarded || pawn.RaceProps?.Humanlike != true)
                return false;
            if (IsPlayerLikeFaction(pawn.Faction))
                return true;
            if (TM_Calc.IsUndead(pawn))
                return true;
            if (TorannMagicDefOf.Undead != null && pawn.story?.traits?.HasTrait(TorannMagicDefOf.Undead) == true)
                return true;
            return false;
        }

        public static void CapturePreDeath(Pawn pawn)
        {
            if (!ShouldTrackPawn(pawn))
                return;

            try
            {
                var snap = BuildSnapshot(pawn);
                ActiveStore()[pawn] = snap;
            }
            catch (Exception ex)
            {
                Compatibility.TM_Log.Warning("UndeadPolicy", $"[TM] Failed to snapshot policies before death for {pawn.LabelShort}: {ex.Message}");
            }
        }

        public static void CaptureIfMissingBeforeResurrect(Pawn pawn)
        {
            if (pawn == null || pawn.RaceProps?.Humanlike != true)
                return;
            var store = ActiveStore();
            if (store.ContainsKey(pawn))
                return;
            if (!ShouldTrackPawn(pawn))
                return;

            try
            {
                store[pawn] = BuildSnapshot(pawn);
            }
            catch
            {
            }
        }

        public static PawnPolicySnapshot TryGetSnapshot(Pawn pawn)
        {
            if (pawn == null) return null;
            return ActiveStore().TryGetValue(pawn, out var snap) ? snap : null;
        }

        public static void RestoreAfterResurrect(Pawn pawn)
        {
            if (pawn == null || pawn.Dead) return;
            if (!ActiveStore().TryGetValue(pawn, out var snap) || snap == null)
                return;

            try
            {
                bool isUndeadNow = TM_Calc.IsUndead(pawn)
                    || (TorannMagicDefOf.Undead != null && pawn.story?.traits?.HasTrait(TorannMagicDefOf.Undead) == true);
                ApplySnapshot(pawn, snap, preserveUndeadOutfitAndWork: snap.WasUndead || !isUndeadNow);
            }
            catch (Exception ex)
            {
                Compatibility.TM_Log.Warning("UndeadPolicy", $"[TM] Failed to restore policies on resurrection for {pawn.LabelShort}: {ex.Message}");
            }
        }

        public static void RestoreOnReanimate(Pawn undeadPawn, bool alreadyUndead)
        {
            if (undeadPawn == null || undeadPawn.Dead) return;
            if (!ActiveStore().TryGetValue(undeadPawn, out var snap) || snap == null)
                return;

            try
            {
                ApplySnapshot(undeadPawn, snap, preserveUndeadOutfitAndWork: alreadyUndead || snap.WasUndead);
            }
            catch (Exception ex)
            {
                Compatibility.TM_Log.Warning("UndeadPolicy", $"[TM] Failed to restore undead policies on reanimation for {undeadPawn.LabelShort}: {ex.Message}");
            }
        }

        private static PawnPolicySnapshot BuildSnapshot(Pawn pawn)
        {
            bool wasUndead = TM_Calc.IsUndead(pawn)
                || (TorannMagicDefOf.Undead != null && pawn.story?.traits?.HasTrait(TorannMagicDefOf.Undead) == true);

            var snap = new PawnPolicySnapshot
            {
                Pawn = pawn,
                WasUndead = wasUndead,
                WasPlayerFaction = IsPlayerLikeFaction(pawn.Faction)
            };

            if (pawn.outfits != null)
            {
                var curOutfit = pawn.outfits.CurrentApparelPolicy;
                if (curOutfit != null)
                {
                    snap.HadExplicitOutfit = true;
                    snap.SavedOutfit = curOutfit;
                    snap.SavedOutfitId = curOutfit.id;
                    snap.SavedOutfitLabel = curOutfit.label;
                }
            }

            if (pawn.drugs != null)
                snap.SavedDrugPolicy = pawn.drugs.CurrentPolicy;
            if (pawn.foodRestriction != null)
                snap.SavedFoodPolicy = pawn.foodRestriction.CurrentFoodPolicy;
            if (pawn.reading != null)
                snap.SavedReadingPolicy = pawn.reading.CurrentPolicy;

            if (pawn.playerSettings != null)
            {
                snap.HadHostilityResponse = true;
                snap.SavedHostilityResponse = pawn.playerSettings.hostilityResponse;
                if (pawn.Spawned && pawn.Map != null)
                {
                    try { snap.SavedAreaRestriction = pawn.playerSettings.AreaRestrictionInPawnCurrentMap; }
                    catch { }
                }
            }

            if (pawn.workSettings != null && pawn.workSettings.EverWork)
            {
                foreach (WorkTypeDef wt in DefDatabase<WorkTypeDef>.AllDefsListForReading)
                {
                    if (wt == null || string.IsNullOrEmpty(wt.defName)) continue;
                    snap.WorkPriorities[wt.defName] = pawn.workSettings.GetPriority(wt);
                }
            }

            if (pawn.equipment != null)
            {
                snap.LastPrimaryWeapon = pawn.equipment.Primary;
                foreach (ThingWithComps eq in pawn.equipment.AllEquipmentListForReading)
                {
                    if (eq != null && !snap.LastCarriedWeapons.Contains(eq))
                        snap.LastCarriedWeapons.Add(eq);
                }
            }
            if (pawn.inventory?.innerContainer != null)
            {
                foreach (Thing item in pawn.inventory.innerContainer)
                {
                    if (item is ThingWithComps twc && twc.def?.IsWeapon == true && !snap.LastCarriedWeapons.Contains(twc))
                        snap.LastCarriedWeapons.Add(twc);
                }
            }

            CaptureModThingComps(pawn, snap);
            CaptureModManagers(pawn, snap);
            return snap;
        }

        private static void ApplySnapshot(Pawn pawn, PawnPolicySnapshot snap, bool preserveUndeadOutfitAndWork)
        {
            if (!IsPlayerLikeFaction(pawn.Faction))
                return;

            // 1. Restore modded manager dictionaries & link lists FIRST (e.g. Better Pawn Control, Weapon Policies, CE LoadoutManager)
            // so any manager sync sees the restored link, then re-assert the pawn's direct ApparelPolicy right after.
            RestoreModManagers(pawn, snap);
            RestoreModThingComps(pawn, snap);

            // 2. Restore Apparel Policy
            if (preserveUndeadOutfitAndWork && snap.HadExplicitOutfit && pawn.outfits != null)
            {
                ApparelPolicy targetOutfit = ResolveValidOutfit(snap);
                if (targetOutfit != null)
                    pawn.outfits.CurrentApparelPolicy = targetOutfit;
            }

            // 3. Restore Drug, Food, Reading & Area policies
            if (snap.SavedDrugPolicy != null && pawn.drugs != null
                && Current.Game?.drugPolicyDatabase?.AllPolicies?.Contains(snap.SavedDrugPolicy) == true)
            {
                pawn.drugs.CurrentPolicy = snap.SavedDrugPolicy;
            }
            if (snap.SavedFoodPolicy != null && pawn.foodRestriction != null
                && Current.Game?.foodRestrictionDatabase?.AllFoodRestrictions?.Contains(snap.SavedFoodPolicy) == true)
            {
                pawn.foodRestriction.CurrentFoodPolicy = snap.SavedFoodPolicy;
            }
            if (snap.SavedReadingPolicy != null && pawn.reading != null
                && Current.Game?.readingPolicyDatabase?.AllReadingPolicies?.Contains(snap.SavedReadingPolicy) == true)
            {
                pawn.reading.CurrentPolicy = snap.SavedReadingPolicy;
            }

            if (pawn.playerSettings != null)
            {
                if (preserveUndeadOutfitAndWork && snap.HadHostilityResponse)
                    pawn.playerSettings.hostilityResponse = snap.SavedHostilityResponse;
                if (snap.SavedAreaRestriction != null && pawn.Spawned && pawn.Map != null
                    && pawn.Map.areaManager?.AllAreas?.Contains(snap.SavedAreaRestriction) == true)
                {
                    try { pawn.playerSettings.AreaRestrictionInPawnCurrentMap = snap.SavedAreaRestriction; }
                    catch { }
                }
            }

            // 4. Restore custom Work Priorities (wiped on death when RemoveComponentsOnKilled sets workSettings = null)
            if (preserveUndeadOutfitAndWork && snap.WorkPriorities != null && snap.WorkPriorities.Count > 0 && pawn.workSettings != null)
            {
                pawn.workSettings.EnableAndInitializeIfNotAlreadyInitialized();
                foreach (var kv in snap.WorkPriorities)
                {
                    WorkTypeDef wt = DefDatabase<WorkTypeDef>.GetNamedSilentFail(kv.Key);
                    if (wt == null) continue;
                    if (kv.Value > 0 && pawn.WorkTypeIsDisabled(wt)) continue;
                    pawn.workSettings.SetPriority(wt, kv.Value);
                }
            }

            // 5. Un-forbid the pawn's own dropped weapons on the same map & restore mindState.droppedWeapon so
            // vanilla, Flesh AutoEquip, Simple Sidearms, AutoArm, and Weapon Policies can immediately reclaim them!
            RestoreDroppedWeaponClaimability(pawn, snap);
        }

        private static ApparelPolicy ResolveValidOutfit(PawnPolicySnapshot snap)
        {
            var db = Current.Game?.outfitDatabase;
            if (db?.AllOutfits == null)
                return snap.SavedOutfit;

            if (snap.SavedOutfit != null && db.AllOutfits.Contains(snap.SavedOutfit))
                return snap.SavedOutfit;

            if (snap.SavedOutfitId >= 0)
            {
                var byId = db.AllOutfits.FirstOrDefault(o => o != null && o.id == snap.SavedOutfitId);
                if (byId != null) return byId;
            }
            if (!string.IsNullOrEmpty(snap.SavedOutfitLabel))
            {
                var byLabel = db.AllOutfits.FirstOrDefault(o => o != null && string.Equals(o.label, snap.SavedOutfitLabel, StringComparison.Ordinal));
                if (byLabel != null) return byLabel;
            }
            return null;
        }

        private static void RestoreDroppedWeaponClaimability(Pawn pawn, PawnPolicySnapshot snap)
        {
            if (pawn.Map == null) return;

            if (snap.LastCarriedWeapons != null)
            {
                for (int i = 0; i < snap.LastCarriedWeapons.Count; i++)
                {
                    ThingWithComps w = snap.LastCarriedWeapons[i];
                    if (w != null && !w.Destroyed && w.Spawned && w.Map == pawn.Map && w.IsForbidden(pawn))
                        w.SetForbidden(false, warnOnFail: false);
                }
            }

            ThingWithComps primary = snap.LastPrimaryWeapon;
            if (primary != null && !primary.Destroyed && primary.Spawned && primary.Map == pawn.Map)
            {
                if (primary.IsForbidden(pawn))
                    primary.SetForbidden(false, warnOnFail: false);
                if (pawn.mindState != null && pawn.equipment?.Primary == null)
                    pawn.mindState.droppedWeapon = primary;
            }
        }

        private static bool IsRelevantModType(Type type)
        {
            if (type == null) return false;
            Assembly asm = type.Assembly;
            if (asm == typeof(Pawn).Assembly || asm == typeof(UndeadPolicyRetention).Assembly)
                return false;
            string asmName = asm.GetName().Name ?? string.Empty;
            if (asmName.StartsWith("System", StringComparison.Ordinal)
                || asmName.StartsWith("UnityEngine", StringComparison.Ordinal)
                || asmName.StartsWith("mscorlib", StringComparison.Ordinal)
                || asmName.StartsWith("0Harmony", StringComparison.Ordinal)
                || asmName.StartsWith("TorannMagic", StringComparison.Ordinal)
                || asmName.StartsWith("AbilityUser", StringComparison.Ordinal)
                || asmName.StartsWith("CompDeflector", StringComparison.Ordinal))
            {
                return false;
            }

            string fullName = type.FullName ?? type.Name;
            for (int i = 0; i < PolicyAssemblyOrTypeKeywords.Length; i++)
            {
                string kw = PolicyAssemblyOrTypeKeywords[i];
                if (fullName.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0
                    || asmName.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static void CaptureModThingComps(Pawn pawn, PawnPolicySnapshot snap)
        {
            var comps = pawn.AllComps;
            if (comps == null) return;

            for (int i = 0; i < comps.Count; i++)
            {
                ThingComp comp = comps[i];
                if (comp == null) continue;
                Type compType = comp.GetType();
                if (!IsRelevantModType(compType)) continue;

                var rec = new ModThingCompRecord { CompTypeName = compType.FullName };
                foreach (FieldInfo fi in AccessTools.GetDeclaredFields(compType))
                {
                    if (fi.IsStatic || fi.IsInitOnly) continue;
                    if (fi.FieldType == typeof(Pawn) || fi.FieldType == typeof(ThingWithComps) || typeof(Verse.AI.Job).IsAssignableFrom(fi.FieldType) || typeof(Verse.AI.Toil).IsAssignableFrom(fi.FieldType))
                        continue;

                    object val;
                    try { val = fi.GetValue(comp); }
                    catch { continue; }

                    if (val is IList listVal && fi.FieldType.IsGenericType)
                    {
                        try
                        {
                            var clonedList = (IList)Activator.CreateInstance(fi.FieldType);
                            foreach (object elem in listVal)
                                clonedList.Add(elem);
                            rec.LiveFieldSnapshots[fi] = clonedList;
                        }
                        catch { }
                    }
                    else
                    {
                        rec.LiveFieldSnapshots[fi] = val;
                        if (val != null && !fi.FieldType.IsPrimitive && fi.FieldType != typeof(string) && !fi.FieldType.IsEnum)
                        {
                            if (TryExtractPolicyIdentity(val, out string loadId, out int intId, out string label))
                            {
                                if (!string.IsNullOrEmpty(loadId)) rec.PersistedPolicyLoadIds[fi.Name] = loadId;
                                if (intId >= 0) rec.PersistedPolicyIntIds[fi.Name] = intId;
                                if (!string.IsNullOrEmpty(label)) rec.PersistedPolicyLabels[fi.Name] = label;
                            }
                        }
                    }
                }

                if (rec.LiveFieldSnapshots.Count > 0 || rec.PersistedPolicyLoadIds.Count > 0 || rec.PersistedPolicyIntIds.Count > 0 || rec.PersistedPolicyLabels.Count > 0)
                    snap.ModCompRecords.Add(rec);
            }
        }

        private static void RestoreModThingComps(Pawn pawn, PawnPolicySnapshot snap)
        {
            if (snap.ModCompRecords == null || snap.ModCompRecords.Count == 0 || pawn.AllComps == null)
                return;

            foreach (var rec in snap.ModCompRecords)
            {
                var comp = pawn.AllComps.FirstOrDefault(c => c != null && c.GetType().FullName == rec.CompTypeName);
                if (comp == null) continue;
                Type compType = comp.GetType();

                if (rec.LiveFieldSnapshots != null && rec.LiveFieldSnapshots.Count > 0)
                {
                    foreach (var kv in rec.LiveFieldSnapshots)
                    {
                        FieldInfo fi = kv.Key;
                        object savedVal = kv.Value;
                        try
                        {
                            if (savedVal is IList savedList)
                            {
                                if (fi.GetValue(comp) is IList curList)
                                {
                                    if (curList.Count == 0 && savedList.Count > 0)
                                    {
                                        foreach (object elem in savedList)
                                            curList.Add(elem);
                                    }
                                }
                                else
                                {
                                    var fresh = (IList)Activator.CreateInstance(fi.FieldType);
                                    foreach (object elem in savedList)
                                        fresh.Add(elem);
                                    fi.SetValue(comp, fresh);
                                }
                            }
                            else if (savedVal != null)
                            {
                                fi.SetValue(comp, savedVal);
                            }
                        }
                        catch { }
                    }
                }
                else
                {
                    // Post-save/load fallback resolution for ThingComp policy references
                    foreach (FieldInfo fi in AccessTools.GetDeclaredFields(compType))
                    {
                        if (fi.IsStatic || fi.IsInitOnly) continue;
                        rec.PersistedPolicyLoadIds.TryGetValue(fi.Name, out string loadId);
                        int intId = rec.PersistedPolicyIntIds.TryGetValue(fi.Name, out int idVal) ? idVal : -1;
                        rec.PersistedPolicyLabels.TryGetValue(fi.Name, out string label);
                        if (string.IsNullOrEmpty(loadId) && intId < 0 && string.IsNullOrEmpty(label))
                            continue;
                        object resolved = ResolvePolicyInAllManagers(fi.FieldType, loadId, intId, label);
                        if (resolved != null)
                        {
                            try { fi.SetValue(comp, resolved); }
                            catch { }
                        }
                    }
                }

                // Re-register Simple Sidearms _cache[pawn.thingIDNumber] = comp if applicable
                if (compType.FullName == "SimpleSidearms.rimworld.CompSidearmMemory"
                    || compType.FullName == "Dreadarm.SimpleSidearms.Rimworld.CompSidearmMemory")
                {
                    try
                    {
                        FieldInfo cacheFi = AccessTools.Field(compType, "_cache");
                        if (cacheFi?.GetValue(null) is IDictionary cacheDict)
                            cacheDict[pawn.thingIDNumber] = comp;
                    }
                    catch { }
                }
            }
        }

        private static List<Type> GetStaticPolicyManagerTypes()
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            if (cachedStaticPolicyTypes != null && cachedAssemblyCount == assemblies.Length)
                return cachedStaticPolicyTypes;

            var list = new List<Type>();
            for (int a = 0; a < assemblies.Length; a++)
            {
                Assembly asm = assemblies[a];
                string asmName = asm.GetName().Name ?? string.Empty;
                if (asm == typeof(Pawn).Assembly || asm == typeof(UndeadPolicyRetention).Assembly
                    || asmName.StartsWith("System", StringComparison.Ordinal)
                    || asmName.StartsWith("UnityEngine", StringComparison.Ordinal)
                    || asmName.StartsWith("mscorlib", StringComparison.Ordinal)
                    || asmName.StartsWith("0Harmony", StringComparison.Ordinal)
                    || asmName.StartsWith("TorannMagic", StringComparison.Ordinal)
                    || asmName.StartsWith("AbilityUser", StringComparison.Ordinal))
                {
                    continue;
                }

                Type[] types;
                try { types = asm.GetTypes(); }
                catch (ReflectionTypeLoadException rtle) { types = rtle.Types; }
                catch { continue; }

                if (types == null) continue;
                for (int t = 0; t < types.Length; t++)
                {
                    Type tp = types[t];
                    if (tp == null || !tp.IsClass || tp.IsGenericTypeDefinition) continue;
                    if (!IsRelevantModType(tp)) continue;
                    bool hasStaticDictOrList = false;
                    try
                    {
                        foreach (FieldInfo fi in tp.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
                        {
                            if (typeof(IDictionary).IsAssignableFrom(fi.FieldType) || typeof(IList).IsAssignableFrom(fi.FieldType))
                            {
                                hasStaticDictOrList = true;
                                break;
                            }
                        }
                    }
                    catch { }
                    if (hasStaticDictOrList)
                        list.Add(tp);
                }
            }
            cachedStaticPolicyTypes = list;
            cachedAssemblyCount = assemblies.Length;
            return list;
        }

        private static IEnumerable<(object instance, Type type)> EnumerateActiveModManagers()
        {
            if (Current.Game?.components != null)
            {
                for (int i = 0; i < Current.Game.components.Count; i++)
                {
                    GameComponent gc = Current.Game.components[i];
                    if (gc != null && IsRelevantModType(gc.GetType()))
                        yield return (gc, gc.GetType());
                }
            }
            if (Find.World?.components != null)
            {
                for (int i = 0; i < Find.World.components.Count; i++)
                {
                    WorldComponent wc = Find.World.components[i];
                    if (wc != null && IsRelevantModType(wc.GetType()))
                        yield return (wc, wc.GetType());
                }
            }
            foreach (Type st in GetStaticPolicyManagerTypes())
            {
                yield return (null, st);
            }
        }

        private static void CaptureModManagers(Pawn pawn, PawnPolicySnapshot snap)
        {
            string uniqueLoadId = null;
            try { uniqueLoadId = pawn.GetUniqueLoadID(); } catch { }

            foreach (var (instance, type) in EnumerateActiveModManagers())
            {
                BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic
                    | (instance == null ? BindingFlags.Static : BindingFlags.Instance);

                FieldInfo[] fields;
                try { fields = type.GetFields(flags); }
                catch { continue; }

                for (int f = 0; f < fields.Length; f++)
                {
                    FieldInfo fi = fields[f];
                    object fieldVal;
                    try { fieldVal = fi.GetValue(instance); }
                    catch { continue; }
                    if (fieldVal == null) continue;

                    if (fieldVal is IDictionary dict && fi.FieldType.IsGenericType)
                    {
                        Type[] gArgs = fi.FieldType.GetGenericArguments();
                        if (gArgs.Length != 2) continue;
                        Type keyType = gArgs[0];
                        Type valType = gArgs[1];

                        // Skip caches of CompSidearmMemory (handled cleanly by CaptureModThingComps)
                        if (typeof(ThingComp).IsAssignableFrom(valType) || typeof(Pawn).IsAssignableFrom(valType))
                            continue;

                        object matchedVal = null;
                        ModDictKeyKind keyKind = ModDictKeyKind.PawnRef;
                        bool found = false;

                        try
                        {
                            if (keyType == typeof(Pawn) && dict.Contains(pawn))
                            {
                                matchedVal = dict[pawn];
                                keyKind = ModDictKeyKind.PawnRef;
                                found = true;
                            }
                            else if (keyType == typeof(int) && pawn.thingIDNumber > 0 && dict.Contains(pawn.thingIDNumber))
                            {
                                matchedVal = dict[pawn.thingIDNumber];
                                keyKind = ModDictKeyKind.PawnThingId;
                                found = true;
                            }
                            else if (keyType == typeof(string) && !string.IsNullOrEmpty(uniqueLoadId) && dict.Contains(uniqueLoadId))
                            {
                                matchedVal = dict[uniqueLoadId];
                                keyKind = ModDictKeyKind.PawnUniqueLoadId;
                                found = true;
                            }
                        }
                        catch { found = false; }

                        if (found && matchedVal != null)
                        {
                            TryExtractPolicyIdentity(matchedVal, out string pLoadId, out int pIntId, out string pLabel);
                            snap.ModDictRecords.Add(new ModPolicyDictRecord
                            {
                                ManagerTypeName = type.FullName,
                                IsStaticField = instance == null,
                                FieldName = fi.Name,
                                KeyKind = keyKind,
                                PolicyUniqueLoadId = pLoadId,
                                PolicyIntId = pIntId,
                                PolicyLabel = pLabel,
                                LiveManager = instance,
                                LiveDict = dict,
                                LiveValue = matchedVal
                            });
                        }
                    }
                    else if (fieldVal is IList list && fi.FieldType.IsGenericType)
                    {
                        // Better Pawn Control style List<AssignLink> / List<ArmorLink> where each element has a Pawn field/property
                        Type elemType = fi.FieldType.GetGenericArguments()[0];
                        if (elemType == null || elemType == typeof(Pawn) || elemType.IsPrimitive || elemType == typeof(string))
                            continue;

                        FieldInfo pawnFi = elemType.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                            .FirstOrDefault(x => x.FieldType == typeof(Pawn));
                        PropertyInfo pawnPi = pawnFi == null
                            ? elemType.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                                .FirstOrDefault(x => x.PropertyType == typeof(Pawn) && x.CanRead)
                            : null;
                        if (pawnFi == null && pawnPi == null)
                            continue;

                        MethodInfo cloneMethod = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);
                        for (int idx = 0; idx < list.Count; idx++)
                        {
                            object item = list[idx];
                            if (item == null) continue;
                            Pawn itemPawn = null;
                            try { itemPawn = (Pawn)(pawnFi != null ? pawnFi.GetValue(item) : pawnPi.GetValue(item)); }
                            catch { }
                            if (itemPawn == pawn && cloneMethod != null)
                            {
                                try
                                {
                                    object cloned = cloneMethod.Invoke(item, null);
                                    snap.LiveLinkRecords.Add(new ModLinkListRecord
                                    {
                                        LiveList = list,
                                        PawnField = pawnFi,
                                        PawnProp = pawnPi,
                                        ClonedLink = cloned
                                    });
                                }
                                catch { }
                            }
                        }
                    }
                }
            }
        }

        private static void RestoreModManagers(Pawn pawn, PawnPolicySnapshot snap)
        {
            string uniqueLoadId = null;
            try { uniqueLoadId = pawn.GetUniqueLoadID(); } catch { }

            if (snap.ModDictRecords != null)
            {
                for (int i = 0; i < snap.ModDictRecords.Count; i++)
                {
                    ModPolicyDictRecord rec = snap.ModDictRecords[i];
                    if (rec == null) continue;
                    try
                    {
                        IDictionary targetDict = rec.LiveDict;
                        object managerObj = rec.LiveManager;
                        Type managerType = null;

                        if (targetDict == null)
                        {
                            foreach (var (inst, tp) in EnumerateActiveModManagers())
                            {
                                if (tp.FullName == rec.ManagerTypeName && (inst == null) == rec.IsStaticField)
                                {
                                    managerObj = inst;
                                    managerType = tp;
                                    FieldInfo fi = tp.GetField(rec.FieldName, BindingFlags.Public | BindingFlags.NonPublic | (rec.IsStaticField ? BindingFlags.Static : BindingFlags.Instance));
                                    targetDict = fi?.GetValue(inst) as IDictionary;
                                    if (targetDict != null) break;
                                }
                            }
                        }
                        else
                        {
                            managerType = managerObj?.GetType() ?? AccessTools.TypeByName(rec.ManagerTypeName);
                        }

                        if (targetDict == null) continue;

                        object valToRestore = rec.LiveValue;
                        Type dictType = targetDict.GetType();
                        Type expectedValType = dictType.IsGenericType && dictType.GetGenericArguments().Length == 2
                            ? dictType.GetGenericArguments()[1]
                            : null;

                        // Validate live policy object hasn't been deleted by user while zombie was dead, or resolve post-load
                        if (valToRestore == null && expectedValType != null)
                        {
                            valToRestore = ResolvePolicyFromManager(managerObj, managerType, expectedValType, rec.PolicyUniqueLoadId, rec.PolicyIntId, rec.PolicyLabel)
                                ?? ResolvePolicyInAllManagers(expectedValType, rec.PolicyUniqueLoadId, rec.PolicyIntId, rec.PolicyLabel);
                        }

                        if (valToRestore == null) continue;
                        if (expectedValType != null && !expectedValType.IsInstanceOfType(valToRestore)) continue;

                        object keyObj = rec.KeyKind switch
                        {
                            ModDictKeyKind.PawnThingId => pawn.thingIDNumber,
                            ModDictKeyKind.PawnUniqueLoadId => uniqueLoadId,
                            _ => pawn
                        };
                        if (keyObj != null)
                            targetDict[keyObj] = valToRestore;
                    }
                    catch { }
                }
            }

            if (snap.LiveLinkRecords != null && snap.LiveLinkRecords.Count > 0)
            {
                // Group by target list so we replace or re-add all zone links cleanly
                foreach (var group in snap.LiveLinkRecords.Where(r => r?.LiveList != null && r.ClonedLink != null).GroupBy(r => r.LiveList))
                {
                    IList list = group.Key;
                    try
                    {
                        for (int idx = list.Count - 1; idx >= 0; idx--)
                        {
                            object existing = list[idx];
                            if (existing == null) continue;
                            var firstRec = group.First();
                            Pawn p = (Pawn)(firstRec.PawnField != null ? firstRec.PawnField.GetValue(existing) : firstRec.PawnProp?.GetValue(existing));
                            if (p == pawn)
                                list.RemoveAt(idx);
                        }
                        MethodInfo cloneMethod = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);
                        foreach (var rec in group)
                        {
                            object copy = cloneMethod != null ? cloneMethod.Invoke(rec.ClonedLink, null) : rec.ClonedLink;
                            list.Add(copy);
                        }
                    }
                    catch { }
                }
            }
        }

        private static bool TryExtractPolicyIdentity(object obj, out string uniqueLoadId, out int intId, out string label)
        {
            uniqueLoadId = null;
            intId = -1;
            label = null;
            if (obj == null) return false;

            try
            {
                if (obj is ILoadReferenceable lr)
                    uniqueLoadId = lr.GetUniqueLoadID();
            }
            catch { }

            Type t = obj.GetType();
            foreach (string idName in new[] { "id", "Id", "uniqueID", "uniqueId", "loadoutId" })
            {
                FieldInfo fi = AccessTools.Field(t, idName);
                if (fi != null && fi.FieldType == typeof(int))
                {
                    try { intId = (int)fi.GetValue(obj); break; } catch { }
                }
                PropertyInfo pi = AccessTools.Property(t, idName);
                if (pi != null && pi.PropertyType == typeof(int) && pi.CanRead)
                {
                    try { intId = (int)pi.GetValue(obj); break; } catch { }
                }
            }

            foreach (string lblName in new[] { "label", "Label", "name", "Name" })
            {
                FieldInfo fi = AccessTools.Field(t, lblName);
                if (fi != null && fi.FieldType == typeof(string))
                {
                    try { label = fi.GetValue(obj) as string; break; } catch { }
                }
                PropertyInfo pi = AccessTools.Property(t, lblName);
                if (pi != null && pi.PropertyType == typeof(string) && pi.CanRead)
                {
                    try { label = pi.GetValue(obj) as string; break; } catch { }
                }
            }

            return !string.IsNullOrEmpty(uniqueLoadId) || intId >= 0 || !string.IsNullOrEmpty(label);
        }

        private static object ResolvePolicyInAllManagers(Type policyType, string loadId, int intId, string label)
        {
            if (policyType == null) return null;
            foreach (var (inst, tp) in EnumerateActiveModManagers())
            {
                object found = ResolvePolicyFromManager(inst, tp, policyType, loadId, intId, label);
                if (found != null) return found;
            }
            return null;
        }

        private static object ResolvePolicyFromManager(object managerInst, Type managerType, Type policyType, string loadId, int intId, string label)
        {
            if (managerType == null || policyType == null) return null;
            BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static
                | (managerInst != null ? BindingFlags.Instance : 0);

            foreach (FieldInfo fi in managerType.GetFields(flags))
            {
                if (!typeof(IEnumerable).IsAssignableFrom(fi.FieldType) || typeof(IDictionary).IsAssignableFrom(fi.FieldType) || fi.FieldType == typeof(string))
                    continue;
                IEnumerable seq;
                try { seq = fi.GetValue(fi.IsStatic ? null : managerInst) as IEnumerable; }
                catch { continue; }
                if (seq == null) continue;

                object byLabelFallback = null;
                foreach (object candidate in seq)
                {
                    if (candidate == null || !policyType.IsInstanceOfType(candidate)) continue;
                    TryExtractPolicyIdentity(candidate, out string cLoadId, out int cIntId, out string cLabel);
                    if (!string.IsNullOrEmpty(loadId) && string.Equals(cLoadId, loadId, StringComparison.Ordinal))
                        return candidate;
                    if (intId >= 0 && cIntId == intId)
                        return candidate;
                    if (!string.IsNullOrEmpty(label) && string.Equals(cLabel, label, StringComparison.Ordinal))
                        byLabelFallback = candidate;
                }
                if (byLabelFallback != null)
                    return byLabelFallback;
            }
            return null;
        }
    }

    public sealed class GameComponent_UndeadPolicyRetention : GameComponent
    {
        public Dictionary<Pawn, UndeadPolicyRetention.PawnPolicySnapshot> SnapshotsByPawn
            = new Dictionary<Pawn, UndeadPolicyRetention.PawnPolicySnapshot>();

        private List<UndeadPolicyRetention.PawnPolicySnapshot> scribedSnapshots;

        public GameComponent_UndeadPolicyRetention(Game game)
        {
        }

        public override void ExposeData()
        {
            base.ExposeData();
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                scribedSnapshots = SnapshotsByPawn.Values
                    .Where(s => s?.Pawn != null && !s.Pawn.Discarded)
                    .ToList();
            }
            Scribe_Collections.Look(ref scribedSnapshots, "undeadPolicySnapshots", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                SnapshotsByPawn.Clear();
                if (scribedSnapshots != null)
                {
                    for (int i = 0; i < scribedSnapshots.Count; i++)
                    {
                        var s = scribedSnapshots[i];
                        if (s?.Pawn != null && !s.Pawn.Discarded)
                            SnapshotsByPawn[s.Pawn] = s;
                    }
                }
                scribedSnapshots = null;
            }
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class UndeadPolicyRetention_PawnKill_Patch
    {
        [HarmonyPriority(Priority.First)]
        public static void Prefix(Pawn __instance)
        {
            UndeadPolicyRetention.CapturePreDeath(__instance);
        }
    }

    [HarmonyPatch(typeof(ResurrectionUtility), nameof(ResurrectionUtility.TryResurrect))]
    public static class UndeadPolicyRetention_TryResurrect_Patch
    {
        [HarmonyPriority(Priority.First)]
        public static void Prefix(Pawn pawn)
        {
            UndeadPolicyRetention.CaptureIfMissingBeforeResurrect(pawn);
        }

        [HarmonyPriority(Priority.Last)]
        public static void Postfix(Pawn pawn, bool __result)
        {
            if (__result)
                UndeadPolicyRetention.RestoreAfterResurrect(pawn);
        }
    }
}
