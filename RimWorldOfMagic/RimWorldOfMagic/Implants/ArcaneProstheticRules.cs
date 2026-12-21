using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace TorannMagic.Implants
{
    /// <summary>
    /// Shared rules for RWoM crafted magical prosthetics &amp; implants:
    /// 1. Synchronizes countsAsAddedPartOrImplant with the Mod Settings toggle
    ///    (Body Modder / Transhumanist / Body Purist / Ideology precepts).
    ///    Druid Regrowth hediffs are intentionally excluded and remain natural tissue.
    /// 2. Allows rings, orbs, and hand artifacts to be worn on (and not vanish from)
    ///    articulated RWoM Mage-Arms (Runic, Aether, Sovereign).
    /// </summary>
    [StaticConstructorOnStartup]
    public static class ArcaneProstheticRules
    {
        private static readonly HashSet<string> ArticulatedMagicArmDefNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "TM_RunicMageArmHD",
            "TM_AetherMageArmHD",
            "TM_SovereignMageArmHD"
        };

        private static readonly HashSet<string> HandGroupDefNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "LeftHand",
            "RightHand",
            "Hands"
        };

        static ArcaneProstheticRules()
        {
            ApplyArtificialPartSetting();
        }

        public static bool IsCraftedArcaneProsthetic(HediffDef def)
        {
            if (def?.comps == null) return false;
            for (int i = 0; i < def.comps.Count; i++)
            {
                if (def.comps[i] is HediffCompProperties_ArcaneImplant)
                    return true;
            }
            return false;
        }

        public static int ApplyArtificialPartSetting(bool? overrideValue = null)
        {
            bool countAsArtificial = overrideValue ?? ModOptions.Settings.Instance?.magicalProstheticsCountAsArtificial ?? true;
            List<HediffDef> allDefs = DefDatabase<HediffDef>.AllDefsListForReading;
            if (allDefs == null) return 0;

            int updated = 0;
            for (int i = 0; i < allDefs.Count; i++)
            {
                HediffDef hd = allDefs[i];
                if (!IsCraftedArcaneProsthetic(hd)) continue;
                hd.countsAsAddedPartOrImplant = countAsArtificial;
                updated++;
            }
            return updated;
        }

        public static bool IsArticulatedMagicArm(Hediff hediff)
        {
            string defName = hediff?.def?.defName;
            return defName != null && ArticulatedMagicArmDefNames.Contains(defName);
        }

        public static bool IsHandBodyPartGroup(BodyPartGroupDef group)
        {
            return group?.defName != null && HandGroupDefNames.Contains(group.defName);
        }

        public static bool ShouldAllowHandArtifactWear(Pawn pawn, ThingDef apparel)
        {
            if (pawn?.health?.hediffSet == null || apparel?.apparel?.bodyPartGroups == null)
                return false;

            List<BodyPartGroupDef> groups = apparel.apparel.bodyPartGroups;
            for (int i = 0; i < groups.Count; i++)
            {
                BodyPartGroupDef g = groups[i];
                if (g == null || !IsHandBodyPartGroup(g)) continue;
                if (HasFunctionalMagicHand(pawn, g))
                    return true;
            }
            return false;
        }

        public static bool HasFunctionalMagicHand(Pawn pawn, BodyPartGroupDef targetGroup)
        {
            if (pawn?.health?.hediffSet?.hediffs == null || targetGroup == null)
                return false;

            HediffSet set = pawn.health.hediffSet;
            List<Hediff> hediffs = set.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff h = hediffs[i];
                if (h?.Part == null || !IsArticulatedMagicArm(h)) continue;
                // Ensure the shoulder/arm host itself is intact (not missing or replaced higher up).
                if (set.PartIsMissing(h.Part) || set.AncestorHasDirectlyAddedParts(h.Part))
                    continue;
                if (PartOrDescendantHasGroup(h.Part, targetGroup))
                    return true;
            }
            return false;
        }

        private static bool PartOrDescendantHasGroup(BodyPartRecord part, BodyPartGroupDef targetGroup)
        {
            if (part == null || targetGroup == null) return false;
            if (part.groups != null)
            {
                for (int i = 0; i < part.groups.Count; i++)
                {
                    if (part.groups[i] == targetGroup)
                        return true;
                }
            }
            if (part.parts != null)
            {
                for (int i = 0; i < part.parts.Count; i++)
                {
                    if (PartOrDescendantHasGroup(part.parts[i], targetGroup))
                        return true;
                }
            }
            return false;
        }
    }
}
