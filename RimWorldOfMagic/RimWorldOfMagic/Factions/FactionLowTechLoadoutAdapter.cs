using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using TorannMagic.Enchantment;
using TorannMagic.ModOptions;
using Verse;

namespace TorannMagic.Factions
{
    /// <summary>
    /// Dynamically adapts RWoM faction PawnKind loadouts, class roles (e.g. Guild Stalker Sniper -> Ranger),
    /// trader caravan/settlement/visitor stocks, and raid loot whenever a faction's effective tech level
    /// drops below Industrial (Medieval / Neolithic), and restores exact XML defaults when returning to Industrial+.
    /// Also bridges live with m00nl1ght's World Tech Level mod (WorldTechLevel.Current &amp; TechLevelDatabase)
    /// without any hard assembly dependency.
    /// </summary>
    public static class FactionLowTechLoadoutAdapter
    {
        private sealed class FactionSnapshot
        {
            public ThingSetMakerDef RaidLootMaker;
            public List<ThingDef> AllowedStuffDefs;
            public List<(PawnGroupMaker Maker, List<PawnGenOption> Options, List<PawnGenOption> Guards)> Groups;
        }

        private sealed class PawnKindSnapshot
        {
            public List<string> WeaponTags;
            public List<string> ApparelTags;
            public List<ThingDef> ApparelRequired;
            public List<SpecificApparelRequirement> SpecificApparelRequirements;
            public string RoleProfileId;
            public List<string> TechHediffsTags;
            public float TechHediffsChance;
            public FloatRange TechHediffsMoney;
            public IntRange CombatDrugsCount;
            public float CombatDrugsChance;
            public List<(PawnInventoryOption Option, ThingDef ThingDef, IntRange CountRange)> InventoryOptions;
        }

        private sealed class TraderKindSnapshot
        {
            public List<(StockGenerator_SingleDef Gen, ThingDef ThingDef, IntRange CountRange)> SingleDefs;
        }

        private static readonly Dictionary<string, FactionSnapshot> factionSnapshots = new Dictionary<string, FactionSnapshot>();
        private static readonly Dictionary<string, PawnKindSnapshot> pawnKindSnapshots = new Dictionary<string, PawnKindSnapshot>();
        private static readonly Dictionary<string, TraderKindSnapshot> traderSnapshots = new Dictionary<string, TraderKindSnapshot>();
        private static List<ThingDef> seerLootSnapshot;

        private static readonly FieldInfo StockSingleThingDefField =
            typeof(StockGenerator_SingleDef).GetField("thingDef", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        private static readonly FieldInfo PageFactionsField =
            typeof(Page_CreateWorldParams).GetField("factions", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        // Zero-dependency World Tech Level reflection bridge
        private static bool wtlSearched;
        private static bool wtlHookAttempted;
        private static Type wtlModType;
        private static PropertyInfo wtlCurrentProp;
        private static FieldInfo wtlFactionLevelsField;
        private static FieldInfo wtlPawnKindLevelsField;
        private static FieldInfo wtlRemovedFactionsField;
        private static TechLevel lastObservedWorldCap = TechLevel.Undefined;

        internal static TechLevel? SimulatedWorldTechLevelForTests;

        public static readonly string[] MedievalRangedTags =
        {
            "MedievalRanged",
            "MedievalRangedHeavy",
            "MedievalRangedDecent",
            "Crossbow",
            "NeolithicRangedHeavy",
            "NeolithicRangedChief",
            "NeolithicRangedDecent"
        };

        public static readonly string[] NeolithicRangedTags =
        {
            "NeolithicRangedHeavy",
            "NeolithicRangedChief",
            "NeolithicRangedDecent"
        };

        public static bool TryGetActiveWorldTechLevelCap(out TechLevel worldCap)
        {
            if (SimulatedWorldTechLevelForTests.HasValue)
            {
                worldCap = SimulatedWorldTechLevelForTests.Value;
                return worldCap != TechLevel.Undefined;
            }

            EnsureWorldTechLevelReflection();
            if (wtlCurrentProp != null)
            {
                try
                {
                    object val = wtlCurrentProp.GetValue(null, null);
                    if (val is TechLevel tl && tl != TechLevel.Undefined)
                    {
                        worldCap = tl;
                        return true;
                    }
                }
                catch
                {
                    // Ignore external mod reflection mismatch
                }
            }

            worldCap = TechLevel.Undefined;
            return false;
        }

        private static void EnsureWorldTechLevelReflection()
        {
            if (!wtlSearched)
            {
                wtlSearched = true;
                try
                {
                    wtlModType = GenTypes.GetTypeInAnyAssembly("WorldTechLevel.WorldTechLevel");
                    if (wtlModType != null)
                    {
                        wtlCurrentProp = wtlModType.GetProperty("Current", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                        Type dbOpen = wtlModType.Assembly.GetType("WorldTechLevel.TechLevelDatabase`1");
                        if (dbOpen != null)
                        {
                            wtlFactionLevelsField = dbOpen.MakeGenericType(typeof(FactionDef))
                                .GetField("Levels", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                            wtlPawnKindLevelsField = dbOpen.MakeGenericType(typeof(PawnKindDef))
                                .GetField("Levels", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                        }

                        Type pagePatch = wtlModType.Assembly.GetType("WorldTechLevel.Patches.Patch_Page_CreateWorldParams");
                        if (pagePatch != null)
                        {
                            wtlRemovedFactionsField = pagePatch.GetField("_removedFactions", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                        }
                    }
                }
                catch
                {
                    wtlModType = null;
                    wtlCurrentProp = null;
                }
            }

            if (!wtlHookAttempted && wtlCurrentProp != null)
            {
                wtlHookAttempted = true;
                try
                {
                    MethodInfo setter = wtlCurrentProp.GetSetMethod(true);
                    if (setter != null)
                    {
                        var harmony = new Harmony("rimworld.torann.tmagic.worldtechlevel.bridge");
                        harmony.Patch(
                            setter,
                            postfix: new HarmonyMethod(typeof(FactionLowTechLoadoutAdapter), nameof(OnWorldTechLevelCurrentChangedPostfix)));
                    }
                }
                catch
                {
                    // Safe fallback: Page_CreateWorldParams & FactionGenerator prefixes also poll RefreshIfWorldTechCapChanged()
                }
            }
        }

        private static void OnWorldTechLevelCurrentChangedPostfix()
        {
            RefreshIfWorldTechCapChanged(force: true);
        }

        public static void RefreshIfWorldTechCapChanged(bool force = false, Page_CreateWorldParams activePage = null)
        {
            if (!TryGetActiveWorldTechLevelCap(out TechLevel cap))
            {
                if (lastObservedWorldCap != TechLevel.Undefined)
                {
                    lastObservedWorldCap = TechLevel.Undefined;
                    ModFactionTechSettings.ApplyAll();
                }
                return;
            }

            if (force || cap != lastObservedWorldCap)
            {
                lastObservedWorldCap = cap;
                ModFactionTechSettings.ApplyAll();
            }

            if (activePage != null && Settings.Instance?.AutoAdaptFactionsToWorldTechLevel != false)
            {
                RestoreAutoAdaptedFactionsOnCreateWorldPage(activePage, cap);
            }
        }

        private static void RestoreAutoAdaptedFactionsOnCreateWorldPage(Page_CreateWorldParams page, TechLevel cap)
        {
            if (PageFactionsField == null) return;
            try
            {
                if (PageFactionsField.GetValue(page) is not List<FactionDef> pageFactions)
                    return;

                HashSet<FactionDef> wtlRemoved = wtlRemovedFactionsField?.GetValue(null) as HashSet<FactionDef>;
                if (wtlRemoved == null || wtlRemoved.Count == 0)
                    return;

                var modFactions = ModFactionTechSettings.GetModFactions();
                for (int i = 0; i < modFactions.Count; i++)
                {
                    FactionDef f = modFactions[i];
                    if (f == null || f.hidden || f.techLevel > cap) continue;
                    if (wtlRemoved.Remove(f) && !pageFactions.Contains(f))
                    {
                        int count = Math.Max(1, f.startingCountAtWorldCreation > 0 ? f.startingCountAtWorldCreation : f.requiredCountAtGameStart);
                        for (int c = 0; c < count; c++)
                            pageFactions.Add(f);
                    }
                }
            }
            catch
            {
                // Ignore UI reflection discrepancy
            }
        }

        public static void SyncExternalTechLevelCaches(FactionDef factionDef, List<PawnKindDef> factionKinds)
        {
            if (factionDef == null) return;
            EnsureWorldTechLevelReflection();

            try
            {
                if (wtlFactionLevelsField?.GetValue(null) is TechLevel[] fLevels
                    && factionDef.index < fLevels.Length)
                {
                    fLevels[factionDef.index] = factionDef.techLevel;
                }

                if (factionKinds != null && wtlPawnKindLevelsField?.GetValue(null) is TechLevel[] kLevels)
                {
                    for (int i = 0; i < factionKinds.Count; i++)
                    {
                        PawnKindDef kd = factionKinds[i];
                        if (kd != null && kd.index < kLevels.Length)
                        {
                            kLevels[kd.index] = factionDef.techLevel;
                        }
                    }
                }
            }
            catch
            {
                // Ignore external array resize/state differences
            }
        }

        public static void ApplyForFaction(FactionDef factionDef, bool hasExplicitOrWorldLowTechCap)
        {
            if (factionDef == null || string.IsNullOrEmpty(factionDef.defName)) return;

            CaptureFactionSnapshot(factionDef);
            List<PawnKindDef> kinds = GetPawnKindsForFaction(factionDef);
            for (int i = 0; i < kinds.Count; i++)
                CapturePawnKindSnapshot(kinds[i]);

            List<TraderKindDef> traders = GetTraderKindsForFaction(factionDef);
            for (int i = 0; i < traders.Count; i++)
                CaptureTraderSnapshot(traders[i]);

            // First restore clean baseline XML state before applying era rules so switching
            // Industrial <-> Medieval <-> Neolithic is 100% idempotent and reversible.
            RestoreFactionBaseline(factionDef, kinds, traders);

            TechLevel era = factionDef.techLevel;
            bool shouldAdapt;
            if (factionDef.defName == "Seers")
            {
                // Seers has techLevel=Neolithic in XML even in normal Archotech games;
                // only scrub its Mercenary/Bionic/Industrial loot when a low-tech world cap or explicit override is active.
                shouldAdapt = hasExplicitOrWorldLowTechCap && era < TechLevel.Industrial;
            }
            else
            {
                shouldAdapt = era != TechLevel.Undefined && era < TechLevel.Industrial;
            }

            if (shouldAdapt)
            {
                AdaptFactionDef(factionDef, era);
                for (int i = 0; i < kinds.Count; i++)
                    AdaptPawnKind(kinds[i], factionDef, era);
                for (int i = 0; i < traders.Count; i++)
                    AdaptTraderKind(traders[i], era);
            }

            SyncExternalTechLevelCaches(factionDef, kinds);
        }

        private static List<PawnKindDef> GetPawnKindsForFaction(FactionDef factionDef)
        {
            var list = new List<PawnKindDef>();
            var seen = new HashSet<string>();
            var allKinds = DefDatabase<PawnKindDef>.AllDefsListForReading;
            for (int i = 0; i < allKinds.Count; i++)
            {
                PawnKindDef kd = allKinds[i];
                if (kd == null || string.IsNullOrEmpty(kd.defName)) continue;
                if (kd.defaultFactionDef == factionDef)
                {
                    if (seen.Add(kd.defName))
                        list.Add(kd);
                }
            }
            return list;
        }

        private static List<TraderKindDef> GetTraderKindsForFaction(FactionDef factionDef)
        {
            var list = new List<TraderKindDef>();
            var seen = new HashSet<string>();

            void AddFrom(List<TraderKindDef> src)
            {
                if (src == null) return;
                for (int i = 0; i < src.Count; i++)
                {
                    TraderKindDef td = src[i];
                    if (td != null && !string.IsNullOrEmpty(td.defName) && td.defName.StartsWith("TM_") && seen.Add(td.defName))
                        list.Add(td);
                }
            }

            AddFrom(factionDef.caravanTraderKinds);
            AddFrom(factionDef.visitorTraderKinds);
            AddFrom(factionDef.baseTraderKinds);
            return list;
        }

        private static void CaptureFactionSnapshot(FactionDef def)
        {
            if (factionSnapshots.ContainsKey(def.defName)) return;

            var snap = new FactionSnapshot
            {
                RaidLootMaker = def.raidLootMaker
            };

            if (def.apparelStuffFilter != null)
            {
                snap.AllowedStuffDefs = def.apparelStuffFilter.AllowedThingDefs.ToList();
            }

            if (def.pawnGroupMakers != null)
            {
                snap.Groups = new List<(PawnGroupMaker, List<PawnGenOption>, List<PawnGenOption>)>(def.pawnGroupMakers.Count);
                for (int i = 0; i < def.pawnGroupMakers.Count; i++)
                {
                    PawnGroupMaker gm = def.pawnGroupMakers[i];
                    if (gm == null) continue;
                    snap.Groups.Add((
                        gm,
                        gm.options != null ? new List<PawnGenOption>(gm.options) : null,
                        gm.guards != null ? new List<PawnGenOption>(gm.guards) : null));
                }
            }

            factionSnapshots[def.defName] = snap;

            if (def.defName == "Seers" && seerLootSnapshot == null)
            {
                ThingSetMakerDef seerLoot = DefDatabase<ThingSetMakerDef>.GetNamedSilentFail("TM_SeerRaidLootMaker");
                if (seerLoot?.root is ThingSetMaker_MarketValue mv && mv.fixedParams.filter != null)
                {
                    seerLootSnapshot = mv.fixedParams.filter.AllowedThingDefs.ToList();
                }
            }
        }

        private static void CapturePawnKindSnapshot(PawnKindDef kd)
        {
            if (kd == null || string.IsNullOrEmpty(kd.defName) || pawnKindSnapshots.ContainsKey(kd.defName)) return;

            var role = kd.GetModExtension<FactionClassRole>();
            var invList = new List<(PawnInventoryOption, ThingDef, IntRange)>();
            CaptureInventoryRecursive(kd.inventoryOptions, invList);

            pawnKindSnapshots[kd.defName] = new PawnKindSnapshot
            {
                WeaponTags = kd.weaponTags != null ? new List<string>(kd.weaponTags) : null,
                ApparelTags = kd.apparelTags != null ? new List<string>(kd.apparelTags) : null,
                ApparelRequired = kd.apparelRequired != null ? new List<ThingDef>(kd.apparelRequired) : null,
                SpecificApparelRequirements = kd.specificApparelRequirements != null
                    ? new List<SpecificApparelRequirement>(kd.specificApparelRequirements)
                    : null,
                RoleProfileId = role?.profileId,
                TechHediffsTags = kd.techHediffsTags != null ? new List<string>(kd.techHediffsTags) : null,
                TechHediffsChance = kd.techHediffsChance,
                TechHediffsMoney = kd.techHediffsMoney,
                CombatDrugsCount = kd.combatEnhancingDrugsCount,
                CombatDrugsChance = kd.combatEnhancingDrugsChance,
                InventoryOptions = invList
            };
        }

        private static void CaptureInventoryRecursive(PawnInventoryOption opt, List<(PawnInventoryOption, ThingDef, IntRange)> sink)
        {
            if (opt == null) return;
            sink.Add((opt, opt.thingDef, opt.countRange));
            if (opt.subOptionsTakeAll != null)
                for (int i = 0; i < opt.subOptionsTakeAll.Count; i++)
                    CaptureInventoryRecursive(opt.subOptionsTakeAll[i], sink);
            if (opt.subOptionsChooseOne != null)
                for (int i = 0; i < opt.subOptionsChooseOne.Count; i++)
                    CaptureInventoryRecursive(opt.subOptionsChooseOne[i], sink);
        }

        private static void CaptureTraderSnapshot(TraderKindDef td)
        {
            if (td == null || string.IsNullOrEmpty(td.defName) || traderSnapshots.ContainsKey(td.defName)) return;

            var singles = new List<(StockGenerator_SingleDef, ThingDef, IntRange)>();
            if (td.stockGenerators != null && StockSingleThingDefField != null)
            {
                for (int i = 0; i < td.stockGenerators.Count; i++)
                {
                    if (td.stockGenerators[i] is StockGenerator_SingleDef sg)
                    {
                        ThingDef item = StockSingleThingDefField.GetValue(sg) as ThingDef;
                        singles.Add((sg, item, sg.countRange));
                    }
                }
            }

            traderSnapshots[td.defName] = new TraderKindSnapshot { SingleDefs = singles };
        }

        private static void RestoreFactionBaseline(FactionDef factionDef, List<PawnKindDef> kinds, List<TraderKindDef> traders)
        {
            if (factionSnapshots.TryGetValue(factionDef.defName, out FactionSnapshot fSnap))
            {
                factionDef.raidLootMaker = fSnap.RaidLootMaker;

                if (factionDef.apparelStuffFilter != null && fSnap.AllowedStuffDefs != null)
                {
                    factionDef.apparelStuffFilter.SetDisallowAll();
                    for (int i = 0; i < fSnap.AllowedStuffDefs.Count; i++)
                    {
                        if (fSnap.AllowedStuffDefs[i] != null)
                            factionDef.apparelStuffFilter.SetAllow(fSnap.AllowedStuffDefs[i], true);
                    }
                }

                if (fSnap.Groups != null)
                {
                    for (int i = 0; i < fSnap.Groups.Count; i++)
                    {
                        var g = fSnap.Groups[i];
                        if (g.Options != null) g.Maker.options = new List<PawnGenOption>(g.Options);
                        if (g.Guards != null) g.Maker.guards = new List<PawnGenOption>(g.Guards);
                    }
                }
            }

            if (factionDef.defName == "Seers" && seerLootSnapshot != null)
            {
                ThingSetMakerDef seerLoot = DefDatabase<ThingSetMakerDef>.GetNamedSilentFail("TM_SeerRaidLootMaker");
                if (seerLoot?.root is ThingSetMaker_MarketValue mv && mv.fixedParams.filter != null)
                {
                    mv.fixedParams.filter.SetDisallowAll();
                    for (int i = 0; i < seerLootSnapshot.Count; i++)
                        if (seerLootSnapshot[i] != null)
                            mv.fixedParams.filter.SetAllow(seerLootSnapshot[i], true);
                }
            }

            for (int i = 0; i < kinds.Count; i++)
            {
                PawnKindDef kd = kinds[i];
                if (kd == null || !pawnKindSnapshots.TryGetValue(kd.defName, out PawnKindSnapshot kSnap)) continue;

                kd.weaponTags = kSnap.WeaponTags != null ? new List<string>(kSnap.WeaponTags) : null;
                kd.apparelTags = kSnap.ApparelTags != null ? new List<string>(kSnap.ApparelTags) : null;
                kd.apparelRequired = kSnap.ApparelRequired != null ? new List<ThingDef>(kSnap.ApparelRequired) : null;
                kd.specificApparelRequirements = kSnap.SpecificApparelRequirements != null
                    ? new List<SpecificApparelRequirement>(kSnap.SpecificApparelRequirements)
                    : null;

                var role = kd.GetModExtension<FactionClassRole>();
                if (role != null && kSnap.RoleProfileId != null)
                    role.profileId = kSnap.RoleProfileId;

                kd.techHediffsTags = kSnap.TechHediffsTags != null ? new List<string>(kSnap.TechHediffsTags) : null;
                kd.techHediffsChance = kSnap.TechHediffsChance;
                kd.techHediffsMoney = kSnap.TechHediffsMoney;
                kd.combatEnhancingDrugsCount = kSnap.CombatDrugsCount;
                kd.combatEnhancingDrugsChance = kSnap.CombatDrugsChance;

                if (kSnap.InventoryOptions != null)
                {
                    for (int j = 0; j < kSnap.InventoryOptions.Count; j++)
                    {
                        var io = kSnap.InventoryOptions[j];
                        io.Option.thingDef = io.ThingDef;
                        io.Option.countRange = io.CountRange;
                    }
                }
            }

            if (StockSingleThingDefField != null)
            {
                for (int i = 0; i < traders.Count; i++)
                {
                    TraderKindDef td = traders[i];
                    if (td == null || !traderSnapshots.TryGetValue(td.defName, out TraderKindSnapshot tSnap)) continue;
                    for (int j = 0; j < tSnap.SingleDefs.Count; j++)
                    {
                        var entry = tSnap.SingleDefs[j];
                        StockSingleThingDefField.SetValue(entry.Gen, entry.ThingDef);
                        entry.Gen.countRange = entry.CountRange;
                    }
                }
            }
        }

        private static void AdaptFactionDef(FactionDef factionDef, TechLevel era)
        {
            ThingSetMakerDef tribeLoot = DefDatabase<ThingSetMakerDef>.GetNamedSilentFail("TribeRaidLootMaker");
            if (tribeLoot != null && factionDef.raidLootMaker?.defName == "OutlanderRaidLootMaker")
            {
                factionDef.raidLootMaker = tribeLoot;
            }

            if (era <= TechLevel.Neolithic && factionDef.apparelStuffFilter != null)
            {
                ThingDef wood = DefDatabase<ThingDef>.GetNamedSilentFail("WoodLog");
                ThingDef cloth = DefDatabase<ThingDef>.GetNamedSilentFail("Cloth");
                if (wood != null) factionDef.apparelStuffFilter.SetAllow(wood, true);
                if (cloth != null) factionDef.apparelStuffFilter.SetAllow(cloth, true);
            }

            if (factionDef.defName == "Seers")
            {
                if (factionDef.pawnGroupMakers != null)
                {
                    for (int i = 0; i < factionDef.pawnGroupMakers.Count; i++)
                    {
                        PawnGroupMaker gm = factionDef.pawnGroupMakers[i];
                        if (gm == null) continue;
                        FilterHighTechSeerGroupOptions(gm.options);
                        FilterHighTechSeerGroupOptions(gm.guards);
                    }
                }

                ThingSetMakerDef seerLoot = DefDatabase<ThingSetMakerDef>.GetNamedSilentFail("TM_SeerRaidLootMaker");
                ThingDef neutro = DefDatabase<ThingDef>.GetNamedSilentFail("Neutroamine");
                if (seerLoot?.root is ThingSetMaker_MarketValue mv && mv.fixedParams.filter != null && neutro != null)
                {
                    mv.fixedParams.filter.SetAllow(neutro, false);
                }
            }
        }

        private static void FilterHighTechSeerGroupOptions(List<PawnGenOption> options)
        {
            if (options == null || options.Count <= 1) return;
            var filtered = options
                .Where(o => o?.kind != null
                    && o.kind.defName != "Mercenary_Slasher"
                    && o.kind.defName != "Mercenary_Elite"
                    && o.kind.defName != "AncientSoldier")
                .ToList();
            if (filtered.Count > 0)
            {
                options.Clear();
                options.AddRange(filtered);
            }
        }

        private static void AdaptPawnKind(PawnKindDef kd, FactionDef factionDef, TechLevel era)
        {
            if (kd == null) return;
            bool isNeolithic = era <= TechLevel.Neolithic;

            // 1. Strip high-tech bionics, combat stims, smokepop belts, and industrial medicine from inventory
            if (kd.apparelTags != null)
            {
                kd.apparelTags.Remove("BeltDefensePop");
                kd.apparelTags.Remove("Military");
                kd.apparelTags.Remove("Outlander");

                if (isNeolithic)
                {
                    kd.apparelTags.Remove("IndustrialBasic");
                    kd.apparelTags.Remove("IndustrialAdvanced");
                    AddUnique(kd.apparelTags, "Neolithic");
                }
                else
                {
                    // At Medieval, keep IndustrialBasic because vanilla Pants/Shirts are TechLevel.Medieval
                    // and tagged IndustrialBasic; also add Medieval clothing tags for Medieval Overhaul / VFEM2!
                    AddUnique(kd.apparelTags, "Medieval");
                    AddUnique(kd.apparelTags, "MedievalBasic");
                }
            }

            if (kd.techHediffsChance > 0f && kd.techHediffsTags != null && kd.techHediffsTags.Contains("Advanced"))
            {
                kd.techHediffsChance = 0f;
                kd.techHediffsTags.Clear();
            }

            if (kd.combatEnhancingDrugsChance > 0f)
            {
                kd.combatEnhancingDrugsChance = 0f;
                kd.combatEnhancingDrugsCount = IntRange.Zero;
            }

            ReplaceInventoryIndustrialItemsRecursive(kd.inventoryOptions);

            if (isNeolithic && kd.specificApparelRequirements != null)
            {
                kd.specificApparelRequirements = kd.specificApparelRequirements
                    .Where(r => r == null || r.RequiredTag != "IndustrialBasic")
                    .ToList();
            }

            // 2. Role-specific Weapon, Apparel & Class adaptations for Medieval and Neolithic eras
            switch (kd.defName)
            {
                case "TM_GuildStalker":
                {
                    // Swap firearm SniperRifle + Sniper class -> Bows/Crossbows + Ranger class!
                    kd.weaponTags = new List<string>(isNeolithic ? NeolithicRangedTags : MedievalRangedTags);
                    var role = kd.GetModExtension<FactionClassRole>();
                    if (role != null)
                        role.profileId = "rwom.ranger";

                    kd.apparelRequired = BuildThingDefList(isNeolithic
                        ? new[] { "Apparel_TribalA", "Apparel_WarVeil" }
                        : new[] { "Apparel_Cape", "Apparel_HatHood" }, kd.apparelRequired);
                    break;
                }

                case "TM_MageHunterSuppressor":
                {
                    // Swap IndustrialGunAdvanced + FlakVest -> Bows/Crossbows + Medieval Plate/Mail or Tribal armor
                    kd.weaponTags = new List<string>(isNeolithic ? NeolithicRangedTags : MedievalRangedTags);
                    kd.apparelRequired = BuildThingDefList(isNeolithic
                        ? new[] { "Apparel_TribalA", "Apparel_WarMask" }
                        : new[] { "Apparel_PlateArmor" }, kd.apparelRequired);
                    break;
                }

                case "TM_MageHunterTracker":
                {
                    if (isNeolithic)
                        kd.weaponTags = new List<string> { "NeolithicMeleeDecent", "NeolithicMeleeBasic" };
                    kd.apparelRequired = BuildThingDefList(isNeolithic
                        ? new[] { "Apparel_TribalA" }
                        : new[] { "Apparel_Cape" }, kd.apparelRequired);
                    break;
                }

                case "TM_MageHunterVanguard":
                {
                    if (isNeolithic)
                    {
                        kd.weaponTags = new List<string> { "NeolithicMeleeAdvanced", "NeolithicMeleeDecent" };
                        kd.apparelRequired = BuildThingDefList(new[] { "Apparel_TribalA", "Apparel_WarMask" }, kd.apparelRequired);
                    }
                    else
                    {
                        // Replace Industrial Apparel_SimpleHelmet with a non-artifact Medieval helmet or Hood
                        string helm = ResolveMedievalHelmetDefName(allowLeatheryOrFabricFallback: true);
                        kd.apparelRequired = BuildThingDefList(new[] { "Apparel_PlateArmor", helm }, kd.apparelRequired);
                    }
                    break;
                }

                case "TM_OrderRecruit":
                {
                    // Replace Industrial Apparel_FlakVest with leather/cloth gambeson jacket + medieval military tags
                    if (isNeolithic)
                    {
                        kd.weaponTags = new List<string> { "NeolithicMeleeDecent", "NeolithicMeleeBasic" };
                        kd.apparelRequired = BuildThingDefList(new[] { "Apparel_TribalA" }, kd.apparelRequired);
                    }
                    else
                    {
                        kd.apparelRequired = BuildThingDefList(new[] { "Apparel_Jacket" }, kd.apparelRequired);
                        kd.apparelTags ??= new List<string>();
                        AddUnique(kd.apparelTags, "MedievalArmorBasic");
                        AddUnique(kd.apparelTags, "MedievalMilitary");
                    }
                    break;
                }

                case "TM_OrderKnight":
                {
                    if (isNeolithic)
                    {
                        kd.weaponTags = new List<string> { "NeolithicMeleeAdvanced", "NeolithicMeleeDecent" };
                        kd.apparelRequired = BuildThingDefList(new[] { "Apparel_TribalA", "Apparel_WarMask" }, kd.apparelRequired);
                    }
                    else
                    {
                        kd.apparelTags ??= new List<string>();
                        AddUnique(kd.apparelTags, "MedievalMilitary");
                    }
                    break;
                }

                case "TM_OrderChampion":
                {
                    if (isNeolithic)
                    {
                        kd.weaponTags = new List<string> { "NeolithicMeleeAdvanced", "NeolithicMeleeDecent" };
                        kd.apparelRequired = BuildThingDefList(new[] { "Apparel_TribalA", "Apparel_WarMask" }, kd.apparelRequired);
                    }
                    else
                    {
                        string helm = ResolveMedievalHelmetDefName(allowLeatheryOrFabricFallback: false);
                        kd.apparelRequired = BuildThingDefList(new[] { "AncientMail", helm }, kd.apparelRequired);
                    }
                    break;
                }

                case "TM_CovenArchmage":
                {
                    if (isNeolithic)
                        kd.apparelRequired = BuildThingDefList(new[] { "Apparel_TribalA", "Apparel_TribalHeaddress" }, kd.apparelRequired);
                    break;
                }

                case "TM_GuildShadowmage":
                {
                    if (isNeolithic)
                        kd.apparelRequired = BuildThingDefList(new[] { "Apparel_TribalA", "Apparel_WarVeil" }, kd.apparelRequired);
                    break;
                }

                case "TM_GuildSpellblade":
                {
                    if (isNeolithic)
                    {
                        kd.weaponTags = new List<string> { "NeolithicMeleeAdvanced", "NeolithicMeleeDecent" };
                        kd.apparelRequired = BuildThingDefList(new[] { "Apparel_TribalA", "Apparel_WarVeil" }, kd.apparelRequired);
                    }
                    break;
                }

                default:
                {
                    // Generic safety sweep for any other custom RWoM faction PawnKind lowered below Industrial
                    if (kd.apparelRequired != null)
                    {
                        for (int i = kd.apparelRequired.Count - 1; i >= 0; i--)
                        {
                            ThingDef req = kd.apparelRequired[i];
                            if (req == null || req.techLevel <= era) continue;
                            ThingDef repl = ResolveFallbackApparelForDef(req.defName, isNeolithic);
                            if (repl != null) kd.apparelRequired[i] = repl;
                            else kd.apparelRequired.RemoveAt(i);
                        }
                    }

                    if (kd.weaponTags != null)
                    {
                        bool hadFirearm = false;
                        for (int i = kd.weaponTags.Count - 1; i >= 0; i--)
                        {
                            string wt = kd.weaponTags[i];
                            if (wt != null && (wt.IndexOf("Gun", StringComparison.OrdinalIgnoreCase) >= 0
                                || wt.IndexOf("Rifle", StringComparison.OrdinalIgnoreCase) >= 0
                                || wt.IndexOf("Industrial", StringComparison.OrdinalIgnoreCase) >= 0
                                || wt.IndexOf("Spacer", StringComparison.OrdinalIgnoreCase) >= 0))
                            {
                                kd.weaponTags.RemoveAt(i);
                                hadFirearm = true;
                            }
                        }
                        if (hadFirearm && kd.weaponTags.Count == 0)
                        {
                            kd.weaponTags.AddRange(isNeolithic ? NeolithicRangedTags : MedievalRangedTags);
                        }
                    }
                    break;
                }
            }
        }

        private static void ReplaceInventoryIndustrialItemsRecursive(PawnInventoryOption opt)
        {
            if (opt == null) return;
            if (opt.thingDef != null && opt.thingDef.defName == "MedicineIndustrial")
            {
                ThingDef herbal = DefDatabase<ThingDef>.GetNamedSilentFail("MedicineHerbal");
                if (herbal != null)
                {
                    opt.thingDef = herbal;
                    opt.countRange = new IntRange(Math.Max(1, opt.countRange.min * 2), Math.Max(2, opt.countRange.max * 2));
                }
            }
            if (opt.subOptionsTakeAll != null)
                for (int i = 0; i < opt.subOptionsTakeAll.Count; i++)
                    ReplaceInventoryIndustrialItemsRecursive(opt.subOptionsTakeAll[i]);
            if (opt.subOptionsChooseOne != null)
                for (int i = 0; i < opt.subOptionsChooseOne.Count; i++)
                    ReplaceInventoryIndustrialItemsRecursive(opt.subOptionsChooseOne[i]);
        }

        private static void AdaptTraderKind(TraderKindDef td, TechLevel era)
        {
            if (td?.stockGenerators == null || StockSingleThingDefField == null) return;
            bool isNeolithic = era <= TechLevel.Neolithic;

            for (int i = 0; i < td.stockGenerators.Count; i++)
            {
                if (td.stockGenerators[i] is not StockGenerator_SingleDef sg) continue;
                ThingDef item = StockSingleThingDefField.GetValue(sg) as ThingDef;
                if (item == null) continue;

                ThingDef repl = null;
                IntRange newRange = sg.countRange;

                switch (item.defName)
                {
                    case "MealSurvivalPack":
                        repl = DefDatabase<ThingDef>.GetNamedSilentFail("Pemmican");
                        newRange = new IntRange(sg.countRange.min * 4, sg.countRange.max * 4);
                        break;
                    case "MedicineIndustrial":
                        repl = DefDatabase<ThingDef>.GetNamedSilentFail("MedicineHerbal");
                        newRange = new IntRange(sg.countRange.min * 2, Math.Max(2, sg.countRange.max * 2));
                        break;
                    case "ComponentIndustrial":
                        repl = DefDatabase<ThingDef>.GetNamedSilentFail("RawMagicyte");
                        newRange = new IntRange(Math.Max(5, sg.countRange.min * 4), Math.Max(15, sg.countRange.max * 6));
                        break;
                    case "Neutroamine":
                        repl = DefDatabase<ThingDef>.GetNamedSilentFail("Jade");
                        break;
                    case "Gun_SniperRifle":
                        repl = ResolveMedievalRangedWeaponDef(isNeolithic);
                        break;
                    case "Apparel_Duster":
                        repl = DefDatabase<ThingDef>.GetNamedSilentFail(isNeolithic ? "Apparel_TribalA" : "Apparel_Cape");
                        break;
                    case "Apparel_SimpleHelmet":
                        repl = DefDatabase<ThingDef>.GetNamedSilentFail(
                            isNeolithic ? "Apparel_WarMask" : ResolveMedievalHelmetDefName(allowLeatheryOrFabricFallback: false));
                        break;
                    case "Apparel_PlateArmor":
                        if (isNeolithic)
                            repl = DefDatabase<ThingDef>.GetNamedSilentFail("Apparel_TribalA");
                        break;
                    case "MeleeWeapon_LongSword":
                        if (isNeolithic)
                            repl = DefDatabase<ThingDef>.GetNamedSilentFail("MeleeWeapon_Spear");
                        break;
                }

                if (repl == null && item.techLevel > era)
                {
                    repl = DefDatabase<ThingDef>.GetNamedSilentFail("RawMagicyte");
                }

                if (repl != null)
                {
                    StockSingleThingDefField.SetValue(sg, repl);
                    sg.countRange = newRange;
                }
            }
        }

        private static string ResolveMedievalHelmetDefName(bool allowLeatheryOrFabricFallback)
        {
            // Prefer a non-enchanted Medieval metallic Overhead helmet from Medieval Overhaul / VFE Medieval 2 if loaded
            var allDefs = DefDatabase<ThingDef>.AllDefsListForReading;
            for (int i = 0; i < allDefs.Count; i++)
            {
                ThingDef d = allDefs[i];
                if (d == null || !d.IsApparel || d.techLevel != TechLevel.Medieval || d.apparel?.layers == null) continue;
                if (!d.apparel.layers.Any(l => l != null && l.defName == "Overhead")) continue;
                if (d.GetCompProperties<CompProperties_EnchantedItem>() != null) continue;
                if (d.stuffCategories != null && d.stuffCategories.Any(sc => sc?.defName == "Metallic"))
                    return d.defName;
            }

            if (allowLeatheryOrFabricFallback && DefDatabase<ThingDef>.GetNamedSilentFail("Apparel_HatHood") != null)
                return "Apparel_HatHood";

            return DefDatabase<ThingDef>.GetNamedSilentFail("Apparel_WarMask") != null
                ? "Apparel_WarMask"
                : "Apparel_HatHood";
        }

        private static ThingDef ResolveMedievalRangedWeaponDef(bool isNeolithic)
        {
            if (!isNeolithic)
            {
                var allDefs = DefDatabase<ThingDef>.AllDefsListForReading;
                for (int i = 0; i < allDefs.Count; i++)
                {
                    ThingDef d = allDefs[i];
                    if (d == null || !d.IsRangedWeapon || d.techLevel != TechLevel.Medieval || d.weaponTags == null) continue;
                    if (d.GetCompProperties<CompProperties_EnchantedItem>() != null) continue;
                    if (d.weaponTags.Any(t => t != null && (t.IndexOf("Crossbow", StringComparison.OrdinalIgnoreCase) >= 0
                        || t.IndexOf("MedievalRanged", StringComparison.OrdinalIgnoreCase) >= 0)))
                    {
                        return d;
                    }
                }
            }

            return DefDatabase<ThingDef>.GetNamedSilentFail("Bow_Great")
                ?? DefDatabase<ThingDef>.GetNamedSilentFail("Bow_Recurve");
        }

        private static ThingDef ResolveFallbackApparelForDef(string defName, bool isNeolithic)
        {
            if (isNeolithic)
            {
                if (defName != null && defName.IndexOf("Helmet", StringComparison.OrdinalIgnoreCase) >= 0)
                    return DefDatabase<ThingDef>.GetNamedSilentFail("Apparel_WarMask");
                return DefDatabase<ThingDef>.GetNamedSilentFail("Apparel_TribalA");
            }

            return defName switch
            {
                "Apparel_FlakVest" => DefDatabase<ThingDef>.GetNamedSilentFail("Apparel_Jacket"),
                "Apparel_SimpleHelmet" => DefDatabase<ThingDef>.GetNamedSilentFail(ResolveMedievalHelmetDefName(true)),
                _ => DefDatabase<ThingDef>.GetNamedSilentFail("Apparel_Cape")
                     ?? DefDatabase<ThingDef>.GetNamedSilentFail("Apparel_Jacket")
            };
        }

        private static List<ThingDef> BuildThingDefList(string[] defNames, List<ThingDef> fallbackIfMissingInHeadless)
        {
            var list = new List<ThingDef>(defNames.Length);
            for (int i = 0; i < defNames.Length; i++)
            {
                if (string.IsNullOrEmpty(defNames[i])) continue;
                ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail(defNames[i]);
                if (td != null)
                    list.Add(td);
            }

            if (list.Count > 0)
                return list;

            // Headless unit-test fallback when core ThingDefs aren't loaded: strip any Industrial+ items
            if (fallbackIfMissingInHeadless != null)
                return fallbackIfMissingInHeadless.Where(t => t != null && t.techLevel < TechLevel.Industrial).ToList();

            return list;
        }

        private static void AddUnique(List<string> list, string item)
        {
            if (list != null && !list.Contains(item))
                list.Add(item);
        }

        internal static void ResetSnapshotsForTests()
        {
            foreach (var kv in factionSnapshots)
            {
                FactionDef f = DefDatabase<FactionDef>.GetNamedSilentFail(kv.Key);
                if (f != null)
                {
                    RestoreFactionBaseline(f, GetPawnKindsForFaction(f), GetTraderKindsForFaction(f));
                }
            }
            factionSnapshots.Clear();
            pawnKindSnapshots.Clear();
            traderSnapshots.Clear();
            seerLootSnapshot = null;
            SimulatedWorldTechLevelForTests = null;
            lastObservedWorldCap = TechLevel.Undefined;
        }
    }

    [HarmonyPatch(typeof(FactionGenerator), nameof(FactionGenerator.ConfigurableFactions), MethodType.Getter)]
    internal static class FactionGenerator_ConfigurableFactions_LowTechSync_Patch
    {
        [HarmonyPriority(Priority.High)]
        private static void Prefix()
        {
            FactionLowTechLoadoutAdapter.RefreshIfWorldTechCapChanged();
        }
    }

    [HarmonyPatch(typeof(Page_CreateWorldParams), nameof(Page_CreateWorldParams.DoWindowContents))]
    internal static class Page_CreateWorldParams_LowTechSync_Patch
    {
        private static void Postfix(Page_CreateWorldParams __instance)
        {
            FactionLowTechLoadoutAdapter.RefreshIfWorldTechCapChanged(force: false, activePage: __instance);
        }
    }
}
