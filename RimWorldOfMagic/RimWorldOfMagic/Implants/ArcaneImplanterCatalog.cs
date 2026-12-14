using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.Implants
{
    public sealed class ArcaneImplantEntry
    {
        public ThingDef ImplantThingDef;
        public HediffDef HediffDef;
        public RecipeDef SourceRecipe;
        public List<BodyPartDef> TargetParts = new List<BodyPartDef>();
        public List<BodyPartGroupDef> TargetPartGroups = new List<BodyPartGroupDef>();
        public bool RestoresMissingPart;
        public bool CanUpgradeLevel;

        public bool IsHighTier
        {
            get
            {
                if (ImplantThingDef == null) return false;
                if (ImplantThingDef.techLevel >= TechLevel.Spacer) return true;
                float rawMarketVal = ImplantThingDef.statBases != null && StatDefOf.MarketValue != null
                    ? ImplantThingDef.statBases.GetStatValueFromList(StatDefOf.MarketValue, 0f)
                    : 0f;
                if (rawMarketVal >= 1450f) return true;
                if (ImplantThingDef.defName != null && ImplantThingDef.defName.IndexOf("Sovereign", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
                if (string.Equals(ImplantThingDef.defName, "TM_LeylineHeart", StringComparison.Ordinal))
                    return true;
                if (ImplantThingDef.defName != null && ImplantThingDef.defName.IndexOf("Archotech", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
                return false;
            }
        }
    }

    public static class ArcaneImplanterCatalog
    {
        private static Dictionary<ThingDef, List<ArcaneImplantEntry>> cachedByThing;
        private static int cachedRecipeCount = -1;
        private static int cachedThingCount = -1;

        public static void InvalidateCache()
        {
            cachedByThing = null;
            cachedRecipeCount = -1;
            cachedThingCount = -1;
        }

        private static Dictionary<ThingDef, List<ArcaneImplantEntry>> EnsureCatalog()
        {
            int curRecipes = DefDatabase<RecipeDef>.DefCount;
            int curThings = DefDatabase<ThingDef>.DefCount;
            if (cachedByThing != null && curRecipes == cachedRecipeCount && curThings == cachedThingCount)
                return cachedByThing;

            cachedRecipeCount = curRecipes;
            cachedThingCount = curThings;
            var map = new Dictionary<ThingDef, List<ArcaneImplantEntry>>();

            // 1. Index all surgery recipes installing prosthetics, bionics, implants, or natural organs
            List<RecipeDef> recipes = DefDatabase<RecipeDef>.AllDefsListForReading;
            for (int i = 0; i < recipes.Count; i++)
            {
                RecipeDef r = recipes[i];
                if (r?.addsHediff == null || r.ingredients == null || r.ingredients.Count == 0) continue;
                if (r.workerClass != null
                    && !typeof(Recipe_Surgery).IsAssignableFrom(r.workerClass))
                    continue;

                bool hasTargetParts = (r.appliedOnFixedBodyParts != null && r.appliedOnFixedBodyParts.Count > 0)
                    || (r.appliedOnFixedBodyPartGroups != null && r.appliedOnFixedBodyPartGroups.Count > 0);
                if (!hasTargetParts && !r.targetsBodyPart) continue;

                ThingDef implantDef = ExtractImplantThingDef(r);
                if (implantDef == null) continue;

                bool restoresPart = r.addsHediff.hediffClass != null
                    && typeof(Hediff_AddedPart).IsAssignableFrom(r.addsHediff.hediffClass);
                bool canUpgradeLevel = r.addsHediff.hediffClass != null
                    && typeof(Hediff_Level).IsAssignableFrom(r.addsHediff.hediffClass);

                var entry = new ArcaneImplantEntry
                {
                    ImplantThingDef = implantDef,
                    HediffDef = r.addsHediff,
                    SourceRecipe = r,
                    RestoresMissingPart = restoresPart,
                    CanUpgradeLevel = canUpgradeLevel
                };
                if (r.appliedOnFixedBodyParts != null)
                    entry.TargetParts.AddRange(r.appliedOnFixedBodyParts.Where(p => p != null));
                if (r.appliedOnFixedBodyPartGroups != null)
                    entry.TargetPartGroups.AddRange(r.appliedOnFixedBodyPartGroups.Where(g => g != null));

                AddEntry(map, entry);
            }

            // 2. Index all CompProperties_UseEffectInstallImplant items (e.g. Royalty neuroformers / psychic/mechlink style implants)
            List<ThingDef> things = DefDatabase<ThingDef>.AllDefsListForReading;
            for (int i = 0; i < things.Count; i++)
            {
                ThingDef td = things[i];
                if (td?.comps == null) continue;
                for (int c = 0; c < td.comps.Count; c++)
                {
                    if (!(td.comps[c] is CompProperties_UseEffectInstallImplant compProps) || compProps.hediffDef == null || compProps.bodyPart == null)
                        continue;

                    bool restoresPart = compProps.hediffDef.hediffClass != null
                        && typeof(Hediff_AddedPart).IsAssignableFrom(compProps.hediffDef.hediffClass);
                    var entry = new ArcaneImplantEntry
                    {
                        ImplantThingDef = td,
                        HediffDef = compProps.hediffDef,
                        SourceRecipe = null,
                        RestoresMissingPart = restoresPart,
                        CanUpgradeLevel = compProps.canUpgrade
                    };
                    entry.TargetParts.Add(compProps.bodyPart);
                    AddEntry(map, entry);
                }
            }

            cachedByThing = map;
            return cachedByThing;
        }

        private static ThingDef ExtractImplantThingDef(RecipeDef surgeryRecipe)
        {
            for (int i = 0; i < surgeryRecipe.ingredients.Count; i++)
            {
                IngredientCount ing = surgeryRecipe.ingredients[i];
                if (ing == null) continue;
                if (ing.IsFixedIngredient && ing.FixedIngredient != null && !IsMedicineOrHerb(ing.FixedIngredient))
                    return ing.FixedIngredient;

                if (ing.filter != null)
                {
                    List<ThingDef> candidates = ing.filter.AllowedThingDefs
                        .Where(td => td != null && !IsMedicineOrHerb(td))
                        .ToList();
                    if (candidates.Count == 1)
                        return candidates[0];
                }
            }
            return null;
        }

        private static bool IsMedicineOrHerb(ThingDef td)
        {
            if (td == null) return true;
            if (td.IsMedicine) return true;
            if (td.defName == "SeedofRegrowth") return true;
            if (td.thingCategories != null && td.thingCategories.Any(c => c?.defName == "Medicine"))
                return true;
            return false;
        }

        private static void AddEntry(Dictionary<ThingDef, List<ArcaneImplantEntry>> map, ArcaneImplantEntry entry)
        {
            if (!map.TryGetValue(entry.ImplantThingDef, out List<ArcaneImplantEntry> list))
            {
                list = new List<ArcaneImplantEntry>();
                map[entry.ImplantThingDef] = list;
            }
            if (!list.Any(e => e.HediffDef == entry.HediffDef))
                list.Add(entry);
        }

        public static bool TryGetEntries(ThingDef implantThingDef, bool allowHighTier, out List<ArcaneImplantEntry> entries)
        {
            entries = null;
            if (implantThingDef == null) return false;
            var catalog = EnsureCatalog();
            if (!catalog.TryGetValue(implantThingDef, out List<ArcaneImplantEntry> all) || all.Count == 0)
                return false;

            entries = allowHighTier
                ? all.ToList()
                : all.Where(e => !e.IsHighTier).ToList();
            return entries.Count > 0;
        }

        public static List<Thing> FindAvailableImplantItems(Map map, Pawn caster, bool allowHighTier)
        {
            var found = new List<Thing>();
            var seenDefs = new HashSet<ThingDef>();
            var catalog = EnsureCatalog();

            // Check caster inventory first
            if (caster?.inventory?.innerContainer != null)
            {
                for (int i = 0; i < caster.inventory.innerContainer.Count; i++)
                {
                    Thing t = caster.inventory.innerContainer[i];
                    if (t == null || t.Destroyed || t.stackCount <= 0) continue;
                    if (TryGetEntries(t.def, allowHighTier, out _) && seenDefs.Add(t.def))
                        found.Add(t);
                }
            }

            if (map?.listerThings != null)
            {
                foreach (ThingDef implantDef in catalog.Keys)
                {
                    if (!TryGetEntries(implantDef, allowHighTier, out _)) continue;
                    List<Thing> onMap = map.listerThings.ThingsOfDef(implantDef);
                    if (onMap == null) continue;
                    for (int i = 0; i < onMap.Count; i++)
                    {
                        Thing t = onMap[i];
                        if (t == null || t.Destroyed || !t.Spawned || t.stackCount <= 0) continue;
                        if (Faction.OfPlayer != null && t.IsForbidden(Faction.OfPlayer)) continue;
                        if (t.Position.IsValid && map.fogGrid != null && t.Position.Fogged(map)) continue;
                        if (seenDefs.Add(t.def))
                        {
                            found.Add(t);
                            break;
                        }
                    }
                }
            }

            found.Sort((a, b) => string.Compare(a.LabelCap, b.LabelCap, StringComparison.OrdinalIgnoreCase));
            return found;
        }

        public static List<BodyPartRecord> GetValidTargetParts(Pawn targetPawn, ArcaneImplantEntry entry)
        {
            var result = new List<BodyPartRecord>();
            if (targetPawn?.RaceProps?.body == null || targetPawn.health?.hediffSet == null || entry?.HediffDef == null)
                return result;

            List<BodyPartRecord> allParts = targetPawn.RaceProps.body.AllParts;
            for (int i = 0; i < allParts.Count; i++)
            {
                BodyPartRecord part = allParts[i];
                if (part == null) continue;

                bool matchesDef = entry.TargetParts.Contains(part.def)
                    || (part.groups != null && part.groups.Any(g => entry.TargetPartGroups.Contains(g)));
                if (!matchesDef) continue;

                // Parent part cannot be missing (e.g., cannot put a hand on a missing shoulder/arm)
                if (part.parent != null && targetPawn.health.hediffSet.PartIsMissing(part.parent))
                    continue;

                bool partMissing = targetPawn.health.hediffSet.PartIsMissing(part);
                if (partMissing && !entry.RestoresMissingPart)
                    continue;

                // Check duplicate non-leveling hediff on the same part
                Hediff existingSame = targetPawn.health.hediffSet.hediffs
                    .FirstOrDefault(h => h.Part == part && h.def == entry.HediffDef);
                if (existingSame != null)
                {
                    if (!entry.CanUpgradeLevel) continue;
                    if (existingSame is Hediff_Level hl && hl.level >= (int)entry.HediffDef.maxSeverity)
                        continue;
                }

                result.Add(part);
            }
            return result;
        }

        public static bool ApplyMagicalImplantation(
            Pawn caster,
            Pawn targetPawn,
            Thing implanterThing,
            Thing implantThing,
            BodyPartRecord targetPart,
            bool allowHighTier)
        {
            if (targetPawn == null || targetPawn.Dead || targetPawn.health?.hediffSet == null)
                return false;
            if (implanterThing == null || implanterThing.Destroyed || implanterThing.stackCount <= 0)
                return false;
            if (implantThing == null || implantThing.Destroyed || implantThing.stackCount <= 0)
                return false;
            if (targetPart == null)
                return false;

            if (!TryGetEntries(implantThing.def, allowHighTier, out List<ArcaneImplantEntry> entries))
                return false;

            ArcaneImplantEntry entry = entries.FirstOrDefault(e => GetValidTargetParts(targetPawn, e).Contains(targetPart));
            if (entry == null)
                return false;

            // 1. Return previously installed removable prosthetics/bionics on this part before replacing
            Map dropMap = targetPawn.MapHeld ?? caster?.MapHeld;
            IntVec3 dropPos = targetPawn.PositionHeld.IsValid ? targetPawn.PositionHeld : (caster?.PositionHeld ?? IntVec3.Invalid);
            if (dropMap != null && dropPos.IsValid)
            {
                MedicalRecipesUtility.SpawnThingsFromHediffs(targetPawn, targetPart, dropPos, dropMap);
            }
            else
            {
                RefundExistingArtificialPartsToInventory(targetPawn, caster, targetPart);
            }

            // 2. Apply implant / added part with 100% arcane fusion success and zero surgical trauma
            if (entry.RestoresMissingPart)
            {
                targetPawn.health.RestorePart(targetPart);
                targetPawn.health.AddHediff(entry.HediffDef, targetPart);
            }
            else if (entry.CanUpgradeLevel)
            {
                Hediff existing = targetPawn.health.hediffSet.hediffs
                    .FirstOrDefault(h => h.Part == targetPart && h.def == entry.HediffDef);
                if (existing is Hediff_Level hl)
                {
                    hl.ChangeLevel(1);
                }
                else
                {
                    targetPawn.health.AddHediff(entry.HediffDef, targetPart);
                }
            }
            else
            {
                // Remove conflicting pure implants if source recipe specifies removesHediff
                if (entry.SourceRecipe?.removesHediff != null)
                {
                    Hediff rem = targetPawn.health.hediffSet.hediffs
                        .FirstOrDefault(h => h.Part == targetPart && h.def == entry.SourceRecipe.removesHediff);
                    if (rem != null) targetPawn.health.RemoveHediff(rem);
                }
                targetPawn.health.AddHediff(entry.HediffDef, targetPart);
            }

            // 3. Apply mild, non-incapacitating Arcane Adaptation instead of 24-hour Anesthetic coma
            HediffDef adaptDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_ArcaneImplantAdaptationHD");
            if (adaptDef != null)
            {
                Hediff adapt = HediffMaker.MakeHediff(adaptDef, targetPawn);
                targetPawn.health.AddHediff(adapt);
            }

            // 4. Consume 1x single-use Arcane Implanter and 1x Implant item
            Thing consumedImplanter = implanterThing.stackCount > 1 ? implanterThing.SplitOff(1) : implanterThing;
            consumedImplanter.Destroy(DestroyMode.Vanish);

            Thing consumedImplant = implantThing.stackCount > 1 ? implantThing.SplitOff(1) : implantThing;
            consumedImplant.Destroy(DestroyMode.Vanish);

            // 5. Grant magic XP & visual feedback
            CompAbilityUserMagic casterMagic = caster?.GetCompAbilityUserMagic();
            if (casterMagic != null && casterMagic.IsMagicUser && casterMagic.MagicData != null)
            {
                casterMagic.MagicUserXP += 35;
            }

            if (dropMap != null && dropPos.IsValid)
            {
                FleckMaker.ThrowLightningGlow(targetPawn.DrawPos, dropMap, 1.3f);
                TM_MoteMaker.ThrowCastingMote(targetPawn.DrawPos, dropMap, 1.4f);
            }

            return true;
        }

        private static void RefundExistingArtificialPartsToInventory(Pawn targetPawn, Pawn caster, BodyPartRecord part)
        {
            Pawn receiver = caster?.inventory?.innerContainer != null ? caster : targetPawn;
            if (receiver?.inventory?.innerContainer == null) return;

            List<Hediff> hediffs = targetPawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff h = hediffs[i];
                if (h?.Part == part && h.def?.spawnThingOnRemoved != null)
                {
                    Thing refunded = ThingMaker.MakeThing(h.def.spawnThingOnRemoved);
                    receiver.inventory.innerContainer.TryAdd(refunded);
                }
            }
        }

        private static readonly string[] SovereignImplantDefNames =
        {
            "TM_SovereignMageArm",
            "TM_SovereignStriderLeg",
            "TM_SovereignOculus",
            "TM_SovereignSpine",
            "TM_LeylineHeart"
        };

        private static readonly string[] NonSovereignImplantDefNames =
        {
            "TM_RunicMageArm",
            "TM_AetherMageArm",
            "TM_RunicStriderLeg",
            "TM_AetherStriderLeg",
            "TM_ArcaneOculus",
            "TM_RunicSpine",
            "TM_RunicHeart",
            "TM_AetherLung",
            "TM_AlchemicalLiver",
            "TM_PurifierKidney"
        };

        public static bool TryRepairLegacySovereignFilter(ThingFilter filter)
        {
            if (filter == null) return false;
            ThingDef arcaneOculus = DefDatabase<ThingDef>.GetNamedSilentFail("TM_ArcaneOculus");
            if (arcaneOculus == null || !filter.Allows(arcaneOculus))
                return false;

            var nonSovereign = new List<ThingDef>();
            for (int i = 0; i < NonSovereignImplantDefNames.Length; i++)
            {
                ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail(NonSovereignImplantDefNames[i]);
                if (td != null) nonSovereign.Add(td);
            }
            if (nonSovereign.Count == 0 || !nonSovereign.All(filter.Allows))
                return false;

            var sovereign = new List<ThingDef>();
            for (int i = 0; i < SovereignImplantDefNames.Length; i++)
            {
                ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail(SovereignImplantDefNames[i]);
                if (td != null) sovereign.Add(td);
            }
            if (sovereign.Count == 0 || sovereign.Any(filter.Allows))
                return false;

            for (int i = 0; i < sovereign.Count; i++)
                filter.SetAllow(sovereign[i], true);
            return true;
        }

        public static int RepairLegacySovereignStockpileFilters(Map map)
        {
            if (map == null) return 0;
            int repaired = 0;
            var seen = new HashSet<ThingFilter>();

            var groups = map.haulDestinationManager?.AllGroupsListForReading;
            if (groups != null)
            {
                for (int i = 0; i < groups.Count; i++)
                {
                    SlotGroup sg = groups[i];
                    ThingFilter f = (sg?.parent as IStoreSettingsParent)?.GetStoreSettings()?.filter ?? sg?.Settings?.filter;
                    if (f != null && seen.Add(f) && TryRepairLegacySovereignFilter(f))
                        repaired++;
                }
            }

            var zones = map.zoneManager?.AllZones;
            if (zones != null)
            {
                for (int i = 0; i < zones.Count; i++)
                {
                    if (zones[i] is IStoreSettingsParent sp)
                    {
                        ThingFilter f = sp.GetStoreSettings()?.filter;
                        if (f != null && seen.Add(f) && TryRepairLegacySovereignFilter(f))
                            repaired++;
                    }
                }
            }

            return repaired;
        }
    }
}
