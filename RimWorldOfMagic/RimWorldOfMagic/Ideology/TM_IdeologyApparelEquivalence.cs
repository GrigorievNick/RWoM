using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TorannMagic.Ideology
{
    /// <summary>
    /// Allows RWoM magic hoods, robes, and cloaks to satisfy vanilla Ideology role apparel requirements,
    /// Ideology desired-apparel precepts ("Hood", "Robe", "Cape"), and Royalty title cape requirements,
    /// including in existing saves where <see cref="ApparelRequirement"/> instances are already serialized.
    /// </summary>
    public static class TM_IdeologyApparelEquivalence
    {
        public const string VanillaHoodDefName = "Apparel_HatHood";
        public const string VanillaRobeDefName = "Apparel_Robe";
        public const string VanillaCapeDefName = "Apparel_Cape";

        private static readonly HashSet<string> MagicHoodDefNames = new HashSet<string>
        {
            "ArcaneHood",
            "TM_HoodOfProtection",
            "TM_DiscipleHood",
            "HoodOfMadness",
            "TM_Necromancer_Hood",
            "TM_DreamcatcherCoronet"
        };

        private static readonly HashSet<string> MagicRobeDefNames = new HashSet<string>
        {
            "DarkRobe",
            "TM_DiscipleRobe",
            "ArchMageRobe",
            "TM_DreamcatcherBuckskin",
            "TM_Necromancer_Body"
        };

        private static readonly HashSet<string> MagicCloakDefNames = new HashSet<string>
        {
            "TM_MantleOfProtection",
            "TM_MaestersCloak",
            "DemonLordCloak"
        };

        public static bool IsMagicHood(ThingDef def) =>
            def?.defName != null && MagicHoodDefNames.Contains(def.defName);

        public static bool IsMagicRobe(ThingDef def) =>
            def?.defName != null && MagicRobeDefNames.Contains(def.defName);

        public static bool IsMagicCloak(ThingDef def) =>
            def?.defName != null && MagicCloakDefNames.Contains(def.defName);

        public static bool IsAnyEquivalentMagicApparel(ThingDef def)
        {
            string name = def?.defName;
            if (name == null) return false;
            return MagicHoodDefNames.Contains(name)
                || MagicRobeDefNames.Contains(name)
                || MagicCloakDefNames.Contains(name);
        }

        public static bool IsSupportedVanillaTargetDef(ThingDef targetDef)
        {
            string name = targetDef?.defName;
            return name == VanillaHoodDefName
                || name == VanillaRobeDefName
                || name == VanillaCapeDefName;
        }

        public static bool CountsAsApparelDef(ThingDef wornOrCandidateDef, ThingDef targetDef)
        {
            if (wornOrCandidateDef == null || targetDef == null)
                return false;
            if (wornOrCandidateDef == targetDef)
                return true;

            string targetName = targetDef.defName;
            if (targetName == VanillaHoodDefName)
                return IsMagicHood(wornOrCandidateDef);
            if (targetName == VanillaRobeDefName)
                return IsMagicRobe(wornOrCandidateDef);
            if (targetName == VanillaCapeDefName)
                return IsMagicCloak(wornOrCandidateDef);

            return false;
        }

        public static bool PawnWearsEquivalentApparel(Pawn pawn, ThingDef targetDef)
        {
            if (pawn?.apparel?.WornApparel == null || !IsSupportedVanillaTargetDef(targetDef))
                return false;

            List<Apparel> worn = pawn.apparel.WornApparel;
            for (int i = 0; i < worn.Count; i++)
            {
                Apparel ap = worn[i];
                if (ap != null && CountsAsApparelDef(ap.def, targetDef))
                    return true;
            }
            return false;
        }

        public static bool MatchesBodyPartGroupsDirectly(ApparelRequirement req, ThingDef candidateDef)
        {
            List<BodyPartGroupDef> reqGroups = req?.bodyPartGroupsMatchAny;
            List<BodyPartGroupDef> itemGroups = candidateDef?.apparel?.bodyPartGroups;
            if (reqGroups == null || itemGroups == null)
                return false;

            for (int i = 0; i < reqGroups.Count; i++)
            {
                if (itemGroups.Contains(reqGroups[i]))
                    return true;
            }
            return false;
        }

        public static bool MatchesBodyPartGroupsWithEquivalence(ApparelRequirement req, ThingDef candidateDef)
        {
            if (MatchesBodyPartGroupsDirectly(req, candidateDef))
                return true;

            List<BodyPartGroupDef> reqGroups = req?.bodyPartGroupsMatchAny;
            if (reqGroups == null || reqGroups.Count == 0)
                return false;

            // Specialist role hood requirements list only UpperHead, whereas RWoM hoods cover FullHead.
            if (IsMagicHood(candidateDef))
            {
                for (int i = 0; i < reqGroups.Count; i++)
                {
                    string groupName = reqGroups[i]?.defName;
                    if (groupName == "UpperHead" || groupName == "FullHead")
                        return true;
                }
            }

            // Ideology and Royalty cape requirements list Torso, whereas RWoM cloaks use TM_Cloak on Shoulders/Neck/Waist.
            if (IsMagicCloak(candidateDef))
            {
                for (int i = 0; i < reqGroups.Count; i++)
                {
                    if (reqGroups[i]?.defName == "Torso")
                        return true;
                }
            }

            return false;
        }

        public static bool SatisfiesRequirement(ApparelRequirement req, ThingDef candidateDef, bool allowAllowedTags)
        {
            if (req == null || candidateDef?.apparel == null || !IsAnyEquivalentMagicApparel(candidateDef))
                return false;

            if (!MatchesBodyPartGroupsWithEquivalence(req, candidateDef))
                return false;

            if (req.requiredDefs != null)
            {
                for (int i = 0; i < req.requiredDefs.Count; i++)
                {
                    if (CountsAsApparelDef(candidateDef, req.requiredDefs[i]))
                        return true;
                }
            }

            List<string> itemTags = candidateDef.apparel.tags;
            if (itemTags != null)
            {
                if (req.requiredTags != null)
                {
                    for (int i = 0; i < req.requiredTags.Count; i++)
                    {
                        if (itemTags.Contains(req.requiredTags[i]))
                            return true;
                    }
                }

                if (allowAllowedTags && req.allowedTags != null)
                {
                    for (int i = 0; i < req.allowedTags.Count; i++)
                    {
                        if (itemTags.Contains(req.allowedTags[i]))
                            return true;
                    }
                }
            }

            return false;
        }

        internal static bool CanPawnWearCandidate(Pawn pawn, ThingDef apparel, bool ignoreGender)
        {
            if (pawn == null || apparel?.apparel == null || !apparel.IsApparel)
                return false;
            if (apparel.apparel.tags == null)
                return false;
            return apparel.apparel.PawnCanWear(pawn, ignoreGender);
        }
    }

    [HarmonyPatch(typeof(ApparelRequirement), nameof(ApparelRequirement.IsMet))]
    internal static class Patch_ApparelRequirement_IsMet
    {
        public static void Postfix(ApparelRequirement __instance, Pawn p, ref bool __result)
        {
            if (__result || p?.apparel?.WornApparel == null)
                return;

            List<Apparel> worn = p.apparel.WornApparel;
            for (int i = 0; i < worn.Count; i++)
            {
                Apparel item = worn[i];
                if (item != null && TM_IdeologyApparelEquivalence.SatisfiesRequirement(__instance, item.def, allowAllowedTags: true))
                {
                    __result = true;
                    return;
                }
            }
        }
    }

    [HarmonyPatch(typeof(ApparelRequirement), nameof(ApparelRequirement.ApparelMeetsRequirement))]
    internal static class Patch_ApparelRequirement_ApparelMeetsRequirement
    {
        public static void Postfix(ApparelRequirement __instance, ThingDef thingDef, ref bool __result)
        {
            if (!__result && TM_IdeologyApparelEquivalence.SatisfiesRequirement(__instance, thingDef, allowAllowedTags: true))
            {
                __result = true;
            }
        }
    }

    [HarmonyPatch(typeof(ApparelRequirement), nameof(ApparelRequirement.AllowedForPawn))]
    internal static class Patch_ApparelRequirement_AllowedForPawn
    {
        public static void Postfix(ApparelRequirement __instance, Pawn p, ThingDef apparel, bool ignoreGender, ref bool __result)
        {
            if (__result)
                return;
            if (TM_IdeologyApparelEquivalence.IsAnyEquivalentMagicApparel(apparel)
                && TM_IdeologyApparelEquivalence.CanPawnWearCandidate(p, apparel, ignoreGender)
                && TM_IdeologyApparelEquivalence.SatisfiesRequirement(__instance, apparel, allowAllowedTags: true))
            {
                __result = true;
            }
        }
    }

    [HarmonyPatch(typeof(ApparelRequirement), nameof(ApparelRequirement.RequiredForPawn))]
    internal static class Patch_ApparelRequirement_RequiredForPawn
    {
        public static void Postfix(ApparelRequirement __instance, Pawn p, ThingDef apparel, bool ignoreGender, ref bool __result)
        {
            if (__result)
                return;
            if (TM_IdeologyApparelEquivalence.IsAnyEquivalentMagicApparel(apparel)
                && TM_IdeologyApparelEquivalence.CanPawnWearCandidate(p, apparel, ignoreGender)
                && TM_IdeologyApparelEquivalence.SatisfiesRequirement(__instance, apparel, allowAllowedTags: false))
            {
                __result = true;
            }
        }
    }

    [HarmonyPatch(typeof(JobGiver_OptimizeApparel), nameof(JobGiver_OptimizeApparel.ApparelScoreRaw))]
    internal static class Patch_JobGiver_OptimizeApparel_ApparelScoreRaw
    {
        public static void Postfix(Pawn pawn, Apparel ap, ref float __result)
        {
            if (__result <= 0f || pawn?.apparel == null || ap?.def == null)
                return;
            if (!TM_IdeologyApparelEquivalence.IsAnyEquivalentMagicApparel(ap.def))
                return;

            List<ApparelRequirementWithSource> allReqs = pawn.apparel.AllRequirements;
            if (allReqs == null || allReqs.Count == 0)
                return;

            // Vanilla ApparelScoreRaw only enters its RequiredForPawn / AllowedForPawn multiplier block
            // when at least one requirement directly overlaps ap.def.apparel.bodyPartGroups.
            // Only apply the multiplier here when vanilla skipped that block due to UpperHead vs FullHead
            // (Specialist hoods) or Torso vs Shoulders/Neck/Waist (RWoM cloaks).
            for (int i = 0; i < allReqs.Count; i++)
            {
                if (TM_IdeologyApparelEquivalence.MatchesBodyPartGroupsDirectly(allReqs[i].requirement, ap.def))
                    return;
            }

            bool isRequired = false;
            bool isAllowed = false;
            for (int i = 0; i < allReqs.Count; i++)
            {
                ApparelRequirement req = allReqs[i].requirement;
                if (req.RequiredForPawn(pawn, ap.def))
                    isRequired = true;
                if (req.AllowedForPawn(pawn, ap.def))
                    isAllowed = true;
            }

            if (isRequired)
                __result *= 25f;
            else if (isAllowed)
                __result *= 10f;
        }
    }

    [HarmonyPatch(typeof(Thought_Situational_WearingDesiredApparel), "HasApparel")]
    internal static class Patch_Thought_Situational_WearingDesiredApparel_HasApparel
    {
        public static void Postfix(Pawn ___pawn, ThingDef thingDef, ref bool __result)
        {
            if (!__result && TM_IdeologyApparelEquivalence.PawnWearsEquivalentApparel(___pawn, thingDef))
            {
                __result = true;
            }
        }
    }

    [HarmonyPatch(typeof(PreceptComp_Apparel), "AppliesToPawn")]
    internal static class Patch_PreceptComp_Apparel_AppliesToPawn
    {
        public static void Postfix(Pawn pawn, Precept precept, ref bool __result)
        {
            if (__result && precept is Precept_Apparel preceptApparel
                && TM_IdeologyApparelEquivalence.PawnWearsEquivalentApparel(pawn, preceptApparel.apparelDef))
            {
                __result = false;
            }
        }
    }
}
