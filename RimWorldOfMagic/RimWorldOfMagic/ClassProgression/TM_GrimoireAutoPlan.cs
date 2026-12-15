using System;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace TorannMagic.ClassProgression
{
    /// <summary>
    /// Persistent FIFO skill-point build planner for Magic and Might Grimoires.
    /// Allows queuing stats, spell unlocks, spell tier ranks, classic pwr/eff/ver upgrades,
    /// and Class Progression finite skill lines in advance (even at 0 current SP),
    /// automatically spending points in order as the pawn levels up and suppressing
    /// repetitive "unspent skill points" level-up notifications while a plan is active.
    /// </summary>
    public static class TM_GrimoireAutoPlan
    {
        public const string PrefixStat = "STAT|";
        public const string PrefixLearn = "LEARN|";
        public const string PrefixPowerLevel = "PWRLVL|";
        public const string PrefixSkill = "SKILL|";
        public const string PrefixFinite = "FINITE|";

        public static string CanonicalMagicRootId(MagicPower power)
        {
            if (power?.TMabilityDefs != null && power.TMabilityDefs.Count > 0 && power.TMabilityDefs[0] != null)
                return power.TMabilityDefs[0].defName;
            return power?.abilityDef?.defName;
        }

        public static string CanonicalMightRootId(MightPower power)
        {
            if (power?.TMabilityDefs != null && power.TMabilityDefs.Count > 0 && power.TMabilityDefs[0] != null)
                return power.TMabilityDefs[0].defName;
            return power?.abilityDef?.defName;
        }

        public static MagicPower FindMagicPower(MagicData data, string rootOrTierDefName)
        {
            if (data?.AllMagicPowers == null || string.IsNullOrEmpty(rootOrTierDefName)) return null;
            return data.AllMagicPowers.FirstOrDefault(p =>
                p != null && (p.abilityDef?.defName == rootOrTierDefName
                    || (p.TMabilityDefs != null && p.TMabilityDefs.Any(d => d?.defName == rootOrTierDefName))));
        }

        public static MightPower FindMightPower(MightData data, string rootOrTierDefName)
        {
            if (data?.AllMightPowers == null || string.IsNullOrEmpty(rootOrTierDefName)) return null;
            return data.AllMightPowers.FirstOrDefault(p =>
                p != null && (p.abilityDef?.defName == rootOrTierDefName
                    || (p.TMabilityDefs != null && p.TMabilityDefs.Any(d => d?.defName == rootOrTierDefName))));
        }

        public static MagicPowerSkill FindMagicStat(MagicData data, string statLabel)
        {
            if (data == null || string.IsNullOrEmpty(statLabel)) return null;
            if (data.SpiritEnergyCapacity?.label == statLabel) return data.SpiritEnergyCapacity;
            return data.MagicPowerSkill_global_regen?.FirstOrDefault(s => s?.label == statLabel)
                ?? data.MagicPowerSkill_global_eff?.FirstOrDefault(s => s?.label == statLabel)
                ?? data.MagicPowerSkill_global_spirit?.FirstOrDefault(s => s?.label == statLabel)
                ?? data.MagicPowerSkill_Cantrips?.FirstOrDefault(s => s?.label == statLabel)
                ?? data.MagicPowerSkill_WandererCraft?.FirstOrDefault(s => s?.label == statLabel);
        }

        public static MightPowerSkill FindMightStat(MightData data, string statLabel)
        {
            if (data == null || string.IsNullOrEmpty(statLabel)) return null;
            return data.MightPowerSkill_global_refresh?.FirstOrDefault(s => s?.label == statLabel)
                ?? data.MightPowerSkill_global_seff?.FirstOrDefault(s => s?.label == statLabel)
                ?? data.MightPowerSkill_global_strength?.FirstOrDefault(s => s?.label == statLabel)
                ?? data.MightPowerSkill_global_endurance?.FirstOrDefault(s => s?.label == statLabel)
                ?? data.MightPowerSkill_FieldTraining?.FirstOrDefault(s => s?.label == statLabel)
                ?? data.MightPowerSkill_WayfarerCraft?.FirstOrDefault(s => s?.label == statLabel);
        }

        public static MagicPowerSkill FindMagicAbilitySkill(MagicData data, TMAbilityDef ability, string skillLabel)
        {
            if (data == null || ability == null || string.IsNullOrEmpty(skillLabel)) return null;
            if (data.GetSkill_Power(ability)?.label == skillLabel) return data.GetSkill_Power(ability);
            if (data.GetSkill_Efficiency(ability)?.label == skillLabel) return data.GetSkill_Efficiency(ability);
            if (data.GetSkill_Versatility(ability)?.label == skillLabel) return data.GetSkill_Versatility(ability);
            return data.AllMagicPowerSkills?.FirstOrDefault(s => s?.label == skillLabel);
        }

        public static MightPowerSkill FindMightAbilitySkill(MightData data, TMAbilityDef ability, string skillLabel)
        {
            if (data == null || ability == null || string.IsNullOrEmpty(skillLabel)) return null;
            if (data.GetSkill_Power(ability)?.label == skillLabel) return data.GetSkill_Power(ability);
            if (data.GetSkill_Efficiency(ability)?.label == skillLabel) return data.GetSkill_Efficiency(ability);
            if (data.GetSkill_Versatility(ability)?.label == skillLabel) return data.GetSkill_Versatility(ability);
            return data.AllMightPowerSkills?.FirstOrDefault(s => s?.label == skillLabel);
        }

        public static List<string> GetQueue(Pawn pawn, bool magic)
        {
            if (pawn == null) return null;
            return magic
                ? pawn.GetCompAbilityUserMagic()?.ExistingMagicData?.AutoSkillPlanQueue
                : pawn.GetCompAbilityUserMight()?.ExistingMightData?.AutoSkillPlanQueue;
        }

        public static void ClearQueue(Pawn pawn, bool magic)
        {
            GetQueue(pawn, magic)?.Clear();
        }

        public static int CalculateQueuedTotalCost(Pawn pawn, bool magic)
        {
            var queue = GetQueue(pawn, magic);
            if (queue == null || queue.Count == 0) return 0;
            int total = 0;
            for (int i = 0; i < queue.Count; i++)
            {
                total += EstimateStepCost(pawn, magic, queue[i]);
            }
            return total;
        }

        public static int EstimateStepCost(Pawn pawn, bool magic, string token)
        {
            if (string.IsNullOrEmpty(token) || pawn == null) return 0;
            if (token.StartsWith(PrefixStat, StringComparison.Ordinal) || token.StartsWith(PrefixFinite, StringComparison.Ordinal))
                return 1;

            if (magic)
            {
                var data = pawn.GetCompAbilityUserMagic()?.ExistingMagicData;
                if (data == null) return 1;
                if (token.StartsWith(PrefixLearn, StringComparison.Ordinal))
                {
                    var p = FindMagicPower(data, token.Substring(PrefixLearn.Length));
                    return p != null ? Math.Max(0, p.learnCost) : 1;
                }
                if (token.StartsWith(PrefixPowerLevel, StringComparison.Ordinal))
                {
                    var p = FindMagicPower(data, token.Substring(PrefixPowerLevel.Length));
                    return p != null ? Math.Max(1, p.costToLevel) : 1;
                }
                if (token.StartsWith(PrefixSkill, StringComparison.Ordinal))
                {
                    string rest = token.Substring(PrefixSkill.Length);
                    int sep = rest.IndexOf('|');
                    if (sep > 0)
                    {
                        var p = FindMagicPower(data, rest.Substring(0, sep));
                        var ab = (p?.abilityDef as TMAbilityDef) ?? DefDatabase<TMAbilityDef>.GetNamedSilentFail(rest.Substring(0, sep));
                        var sk = FindMagicAbilitySkill(data, ab, rest.Substring(sep + 1));
                        if (sk != null) return Math.Max(1, sk.costToLevel);
                    }
                    return 1;
                }
            }
            else
            {
                var data = pawn.GetCompAbilityUserMight()?.ExistingMightData;
                if (data == null) return 1;
                if (token.StartsWith(PrefixLearn, StringComparison.Ordinal))
                {
                    var p = FindMightPower(data, token.Substring(PrefixLearn.Length));
                    return p != null ? Math.Max(0, p.learnCost) : 1;
                }
                if (token.StartsWith(PrefixPowerLevel, StringComparison.Ordinal))
                {
                    var p = FindMightPower(data, token.Substring(PrefixPowerLevel.Length));
                    return p != null ? Math.Max(1, p.costToLevel) : 1;
                }
                if (token.StartsWith(PrefixSkill, StringComparison.Ordinal))
                {
                    string rest = token.Substring(PrefixSkill.Length);
                    int sep = rest.IndexOf('|');
                    if (sep > 0)
                    {
                        var p = FindMightPower(data, rest.Substring(0, sep));
                        var ab = (p?.abilityDef as TMAbilityDef) ?? DefDatabase<TMAbilityDef>.GetNamedSilentFail(rest.Substring(0, sep));
                        var sk = FindMightAbilitySkill(data, ab, rest.Substring(sep + 1));
                        if (sk != null) return Math.Max(1, sk.costToLevel);
                    }
                    return 1;
                }
            }
            return 1;
        }

        /// <summary>
        /// Called inside CompAbilityUserMagic.LevelUp and CompAbilityUserMight.LevelUp right after
        /// the pawn receives +1 skill point. Spends points along the saved FIFO queue and returns true
        /// if the level-up was absorbed by an active plan (suppressing the unspent-points pop-up).
        /// </summary>
        public static bool OnPawnLeveledUp(Pawn pawn, bool magic)
        {
            var queue = GetQueue(pawn, magic);
            if (queue == null || queue.Count == 0)
                return false;

            int applied = DrainAffordableQueue(pawn, magic);
            // Suppress level-up "assign points" notification if we auto-applied at least 1 upgrade
            // OR if the queue still holds a valid multi-point upgrade that we are actively saving toward.
            return applied > 0 || queue.Count > 0;
        }

        private enum StepEvalResult : byte
        {
            Applied = 0,
            RedundantOrInvalid = 1,
            WaitInsufficientPointsOrLocked = 2
        }

        public static int DrainAffordableQueue(Pawn pawn, bool magic)
        {
            var queue = GetQueue(pawn, magic);
            if (queue == null || queue.Count == 0) return 0;

            int appliedCount = 0;
            int safetyGuard = queue.Count + 8;
            while (queue.Count > 0 && safetyGuard-- > 0)
            {
                string step = queue[0];
                StepEvalResult res = TryExecuteSingleStep(pawn, magic, step);
                if (res == StepEvalResult.Applied)
                {
                    queue.RemoveAt(0);
                    appliedCount++;
                }
                else if (res == StepEvalResult.RedundantOrInvalid)
                {
                    queue.RemoveAt(0);
                }
                else
                {
                    // Strict FIFO: wait and save points until the next planned step is affordable / unlocked
                    break;
                }
            }
            return appliedCount;
        }

        private static StepEvalResult TryExecuteSingleStep(Pawn pawn, bool magic, string token)
        {
            if (string.IsNullOrEmpty(token) || pawn == null)
                return StepEvalResult.RedundantOrInvalid;

            return magic
                ? TryExecuteMagicStep(pawn, token)
                : TryExecuteMightStep(pawn, token);
        }

        private static StepEvalResult TryExecuteMagicStep(Pawn pawn, string token)
        {
            var comp = pawn.GetCompAbilityUserMagic();
            var data = comp?.MagicData;
            if (data == null) return StepEvalResult.RedundantOrInvalid;

            if (token.StartsWith(PrefixStat, StringComparison.Ordinal))
            {
                string label = token.Substring(PrefixStat.Length);
                MagicPowerSkill stat = FindMagicStat(data, label);
                if (stat == null || stat.level >= stat.levelMax)
                    return StepEvalResult.RedundantOrInvalid;
                if (data.MagicAbilityPoints < 1)
                    return StepEvalResult.WaitInsufficientPointsOrLocked;

                int before = stat.level;
                TM_SyncedCommands.BuyMagicStat(pawn, stat.label, before);
                return stat.level > before ? StepEvalResult.Applied : StepEvalResult.RedundantOrInvalid;
            }

            if (token.StartsWith(PrefixLearn, StringComparison.Ordinal))
            {
                string id = token.Substring(PrefixLearn.Length);
                MagicPower power = FindMagicPower(data, id);
                if (power == null || power.learned)
                    return StepEvalResult.RedundantOrInvalid;
                if (!ClassSpellAccess.CanLearn(pawn, power) || data.MagicAbilityPoints < power.learnCost)
                    return StepEvalResult.WaitInsufficientPointsOrLocked;

                string curDefName = power.abilityDef?.defName;
                TM_SyncedCommands.LearnMagicPower(pawn, curDefName);
                return power.learned ? StepEvalResult.Applied : StepEvalResult.WaitInsufficientPointsOrLocked;
            }

            if (token.StartsWith(PrefixPowerLevel, StringComparison.Ordinal))
            {
                string id = token.Substring(PrefixPowerLevel.Length);
                MagicPower power = FindMagicPower(data, id);
                if (power == null || power.maxLevel <= 0 || power.level >= power.maxLevel)
                    return StepEvalResult.RedundantOrInvalid;
                if (!power.learned || data.MagicAbilityPoints < power.costToLevel)
                    return StepEvalResult.WaitInsufficientPointsOrLocked;

                int before = power.level;
                TM_SyncedCommands.LevelUpMagicPower(pawn, power.abilityDef?.defName, before);
                return power.level > before ? StepEvalResult.Applied : StepEvalResult.WaitInsufficientPointsOrLocked;
            }

            if (token.StartsWith(PrefixSkill, StringComparison.Ordinal))
            {
                string rest = token.Substring(PrefixSkill.Length);
                int sep = rest.IndexOf('|');
                if (sep <= 0) return StepEvalResult.RedundantOrInvalid;
                string id = rest.Substring(0, sep);
                string skillLabel = rest.Substring(sep + 1);

                MagicPower power = FindMagicPower(data, id);
                TMAbilityDef ab = (power?.abilityDef as TMAbilityDef) ?? DefDatabase<TMAbilityDef>.GetNamedSilentFail(id);
                MagicPowerSkill skill = FindMagicAbilitySkill(data, ab, skillLabel);
                if (skill == null || skill.level >= skill.levelMax)
                    return StepEvalResult.RedundantOrInvalid;
                if ((power != null && !power.learned) || data.MagicAbilityPoints < skill.costToLevel)
                    return StepEvalResult.WaitInsufficientPointsOrLocked;

                int before = skill.level;
                TM_SyncedCommands.UpgradeMagicSkill(pawn, ab?.defName, skill.label, before);
                return skill.level > before ? StepEvalResult.Applied : StepEvalResult.WaitInsufficientPointsOrLocked;
            }

            if (token.StartsWith(PrefixFinite, StringComparison.Ordinal))
            {
                string rest = token.Substring(PrefixFinite.Length);
                int sep = rest.IndexOf('|');
                if (sep <= 0 || !int.TryParse(rest.Substring(sep + 1), out int line))
                    return StepEvalResult.RedundantOrInvalid;
                string finiteId = rest.Substring(0, sep);
                if (!FiniteSkillTrees.HasLine(finiteId, line))
                    return StepEvalResult.RedundantOrInvalid;

                int rank = FiniteSkillTrees.Rank(pawn, finiteId, line);
                if (rank >= 3)
                    return StepEvalResult.RedundantOrInvalid;
                if (!FiniteSkillTrees.Owns(pawn, finiteId) || data.MagicAbilityPoints < 1)
                    return StepEvalResult.WaitInsufficientPointsOrLocked;

                ProgressionCommands.BuySkill(pawn, finiteId, line, rank);
                return FiniteSkillTrees.Rank(pawn, finiteId, line) > rank
                    ? StepEvalResult.Applied
                    : StepEvalResult.WaitInsufficientPointsOrLocked;
            }

            return StepEvalResult.RedundantOrInvalid;
        }

        private static StepEvalResult TryExecuteMightStep(Pawn pawn, string token)
        {
            var comp = pawn.GetCompAbilityUserMight();
            var data = comp?.MightData;
            if (data == null) return StepEvalResult.RedundantOrInvalid;

            if (token.StartsWith(PrefixStat, StringComparison.Ordinal))
            {
                string label = token.Substring(PrefixStat.Length);
                MightPowerSkill stat = FindMightStat(data, label);
                if (stat == null || stat.level >= stat.levelMax)
                    return StepEvalResult.RedundantOrInvalid;
                if (data.MightAbilityPoints < 1)
                    return StepEvalResult.WaitInsufficientPointsOrLocked;

                int before = stat.level;
                TM_SyncedCommands.BuyMightStat(pawn, stat.label, before);
                return stat.level > before ? StepEvalResult.Applied : StepEvalResult.RedundantOrInvalid;
            }

            if (token.StartsWith(PrefixLearn, StringComparison.Ordinal))
            {
                string id = token.Substring(PrefixLearn.Length);
                MightPower power = FindMightPower(data, id);
                if (power == null || power.learned)
                    return StepEvalResult.RedundantOrInvalid;
                if (data.MightAbilityPoints < power.learnCost)
                    return StepEvalResult.WaitInsufficientPointsOrLocked;

                TM_SyncedCommands.LearnMightPower(pawn, power.abilityDef?.defName);
                return power.learned ? StepEvalResult.Applied : StepEvalResult.WaitInsufficientPointsOrLocked;
            }

            if (token.StartsWith(PrefixPowerLevel, StringComparison.Ordinal))
            {
                string id = token.Substring(PrefixPowerLevel.Length);
                MightPower power = FindMightPower(data, id);
                if (power == null || power.maxLevel <= 0 || power.level >= power.maxLevel)
                    return StepEvalResult.RedundantOrInvalid;
                if (!power.learned || data.MightAbilityPoints < power.costToLevel)
                    return StepEvalResult.WaitInsufficientPointsOrLocked;

                int before = power.level;
                TM_SyncedCommands.LevelUpMightPower(pawn, power.abilityDef?.defName, before);
                return power.level > before ? StepEvalResult.Applied : StepEvalResult.WaitInsufficientPointsOrLocked;
            }

            if (token.StartsWith(PrefixSkill, StringComparison.Ordinal))
            {
                string rest = token.Substring(PrefixSkill.Length);
                int sep = rest.IndexOf('|');
                if (sep <= 0) return StepEvalResult.RedundantOrInvalid;
                string id = rest.Substring(0, sep);
                string skillLabel = rest.Substring(sep + 1);

                MightPower power = FindMightPower(data, id);
                TMAbilityDef ab = (power?.abilityDef as TMAbilityDef) ?? DefDatabase<TMAbilityDef>.GetNamedSilentFail(id);
                MightPowerSkill skill = FindMightAbilitySkill(data, ab, skillLabel);
                if (skill == null || skill.level >= skill.levelMax)
                    return StepEvalResult.RedundantOrInvalid;
                if ((power != null && !power.learned) || data.MightAbilityPoints < skill.costToLevel)
                    return StepEvalResult.WaitInsufficientPointsOrLocked;

                int before = skill.level;
                TM_SyncedCommands.UpgradeMightSkill(pawn, ab?.defName, skill.label, before);
                return skill.level > before ? StepEvalResult.Applied : StepEvalResult.WaitInsufficientPointsOrLocked;
            }

            if (token.StartsWith(PrefixFinite, StringComparison.Ordinal))
            {
                string rest = token.Substring(PrefixFinite.Length);
                int sep = rest.IndexOf('|');
                if (sep <= 0 || !int.TryParse(rest.Substring(sep + 1), out int line))
                    return StepEvalResult.RedundantOrInvalid;
                string finiteId = rest.Substring(0, sep);
                if (!FiniteSkillTrees.HasLine(finiteId, line))
                    return StepEvalResult.RedundantOrInvalid;

                int rank = FiniteSkillTrees.Rank(pawn, finiteId, line);
                if (rank >= 3)
                    return StepEvalResult.RedundantOrInvalid;
                if (!FiniteSkillTrees.Owns(pawn, finiteId) || data.MightAbilityPoints < 1)
                    return StepEvalResult.WaitInsufficientPointsOrLocked;

                ProgressionCommands.BuySkill(pawn, finiteId, line, rank);
                return FiniteSkillTrees.Rank(pawn, finiteId, line) > rank
                    ? StepEvalResult.Applied
                    : StepEvalResult.WaitInsufficientPointsOrLocked;
            }

            return StepEvalResult.RedundantOrInvalid;
        }
    }
}
