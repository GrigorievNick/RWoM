using System.Collections.Generic;
using System.Linq;
using AbilityUser;
using UnityEngine;
using RimWorld;
using Verse;

namespace TorannMagic
{
    // Ф1 (Waylith адаптация): purge stale spell versions left in saved pawns by
    // older mod builds. Removed/renamed spell defs come back from the save as
    // null entries (LookMode.Def) and as runtime wrappers with a dead Def — the
    // source of the "red bugs autocasting healing" NRE family. Learned flags,
    // levels and points of surviving spells are never touched.
    public static class SpellSanitizer
    {
        public static void Sanitize(MagicPower power)
        {
            if (power?.TMabilityDefs == null) return;
            CompactRanks(power.TMabilityDefs, ref power.level, ref power.maxLevel, ref power.learned, ref power.autocast);
            var config = power.autocasting;
            // Only the exact old stock self-buff policy is replaced. Deliberate
            // player targeting, conditions, timing and the enabled flag survive.
            if (power.abilityDef is TMAbilityDef shield && TM_Calc.BaseAbilityDefName(shield.defName) == "TM_BloodShield"
                && config != null && config.type == TMDefs.AutocastType.OnSelf
                && config.magicUser && !config.mightUser && config.drafted && !config.undrafted
                && config.targetType == "Pawn" && config.minRange == 0f && config.maxRange == 0f
                && !config.targetFriendly && config.targetNeutral && !config.targetEnemy && config.targetNoFaction
                && !config.includeSelf && config.requiresLoS && config.AIUsable && !config.hostileCasterOnly
                && (config.advancedConditionDefs == null || config.advancedConditionDefs.Count == 0))
                power.autocasting = TMDefs.TM_AutocastDefaults.For(shield, false).CopyForOwner();
            if (power.abilityDef is TMAbilityDef psychic && TM_Calc.BaseAbilityDefName(psychic.defName) == "TM_PsychicShock"
                && config != null && config.type == TMDefs.AutocastType.OnTarget
                && config.magicUser && !config.mightUser && config.drafted && !config.undrafted
                && config.targetType == "Pawn" && config.minRange == 0f && config.maxRange == 0f
                && !config.targetFriendly && !config.targetNeutral && config.targetEnemy && (!config.targetNoFaction || config.legacyMissingNoFaction)
                && !config.includeSelf && config.requiresLoS && config.AIUsable && !config.hostileCasterOnly
                && (config.advancedConditionDefs == null || config.advancedConditionDefs.Count == 0))
                power.autocasting = TMDefs.TM_AutocastDefaults.For(psychic, false).CopyForOwner();
            // Repair only the exact old non-violent fallback. Keep customized
            // targeting intact; the automatic admission gate still protects allies.
            if (power.abilityDef is TMAbilityDef def && TM_Calc.BaseAbilityDefName(def.defName) == "TM_Lullaby"
                && config != null && config.type == TMDefs.AutocastType.OnSelf
                && config.magicUser && !config.mightUser && config.drafted && config.undrafted
                && config.targetType == "Pawn" && config.minRange == 0f && config.maxRange == 0f
                && !config.targetFriendly && config.targetNeutral && !config.targetEnemy && config.targetNoFaction
                && !config.includeSelf && config.requiresLoS && !config.AIUsable && !config.hostileCasterOnly
                && (config.advancedConditionDefs == null || config.advancedConditionDefs.Count == 0))
                power.autocasting = TMDefs.TM_AutocastDefaults.For(def, false).CopyForOwner();
            if (power.abilityDef is TMAbilityDef extinguish && TM_Calc.BaseAbilityDefName(extinguish.defName) == "TM_Extinguish"
                && config != null && config.type == TMDefs.AutocastType.OnSelf
                && config.magicUser && !config.mightUser && config.drafted && config.undrafted
                && config.targetType == "Pawn" && config.minRange == 0f && config.maxRange == 0f
                && !config.targetFriendly && config.targetNeutral && !config.targetEnemy && config.targetNoFaction
                && !config.includeSelf && config.requiresLoS && !config.AIUsable && !config.hostileCasterOnly
                && (config.advancedConditionDefs == null || config.advancedConditionDefs.Count == 0))
                power.autocasting = TMDefs.TM_AutocastDefaults.For(extinguish, false).CopyForOwner();
            if (power.abilityDef is TMAbilityDef magicAbil)
                power.autocasting = TMDefs.TM_AutocastDefaults.RepairIfDescriptionPromisesAutocast(magicAbil, power.autocasting, mightUser: false);
        }

        public static void Sanitize(MightPower power)
        {
            if (power?.TMabilityDefs == null) return;
            CompactRanks(power.TMabilityDefs, ref power.level, ref power.maxLevel, ref power.learned, ref power.autocast);
            if (power.abilityDef is TMAbilityDef mightAbil)
                power.autocasting = TMDefs.TM_AutocastDefaults.RepairIfDescriptionPromisesAutocast(mightAbil, power.autocasting, mightUser: true);
        }

        private static void CompactRanks(List<AbilityUser.AbilityDef> defs, ref int level, ref int maxLevel,
            ref bool learned, ref bool autocast)
        {
            int retained = 0;
            int selected = Mathf.Clamp(level, 0, defs.Count - 1);
            for (int i = 0; i < defs.Count && i <= selected; i++)
                if (defs[i] != null) retained++;
            defs.RemoveAll(def => def == null);
            maxLevel = System.Math.Max(0, defs.Count - 1);
            level = System.Math.Max(0, retained - 1);
            if (retained == 0) { learned = false; autocast = false; }
        }

        // Runtime wrappers whose spell def died with an old version: dropped so
        // the autocast dispatch and UI never dereference them.
        public static void Sanitize(List<PawnAbility> powers)
        {
            if (powers == null) return;
            powers.RemoveAll(p => p == null || p.Def == null);
        }

        // Missing skill-label entries resolve to a default level instead of the
        // unguarded FirstOrDefault(...).level NRE pattern.
        public static int SkillLevelOrDefault(List<MagicPowerSkill> skills, string label, int defaultLevel = 0)
        {
            var skill = skills?.FirstOrDefault(x => x != null && x.label == label);
            return skill?.level ?? defaultLevel;
        }
    }
}
