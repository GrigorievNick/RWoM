using System;
using System.Collections.Generic;
using System.Linq;
using AbilityUser;
using RimWorld;
using UnityEngine;
using Verse;
using AbilityDef = AbilityUser.AbilityDef;

namespace TorannMagic.ClassProgression
{
    /// <summary>
    /// Exact, non-destructive skill point redistribution ("Respec") for both Classic and
    /// Class Progression pawns. Refunds all points spent on spell/skill upgrades, variant
    /// ranks, global stats, finite skill trees, Spirit work branches, and career upgrades
    /// while preserving pawn level, XP, class initiation stages, completed trials, and
    /// unlocked/scroll-learned abilities (plus any active ability cooldowns).
    /// </summary>
    public static class TM_SkillPointRespec
    {
        public static bool CanRespec(Pawn pawn, bool magic, out int refundablePoints, out string disableReasonKey)
        {
            refundablePoints = 0;
            disableReasonKey = null;

            if (pawn == null || pawn.Dead || pawn.Destroyed)
            {
                disableReasonKey = "TM_Respec_UnavailableCombat";
                return false;
            }

            if (magic)
            {
                var compMagic = pawn.GetCompAbilityUserMagic();
                if (compMagic == null || (!compMagic.IsMagicUser && !SpiritProgression.HasGrimoire(pawn)) || compMagic.ExistingMagicData == null)
                {
                    disableReasonKey = "TM_Respec_NothingToRefund";
                    return false;
                }
            }
            else
            {
                var compMight = pawn.GetCompAbilityUserMight();
                if (compMight == null || !compMight.IsMightUser || compMight.ExistingMightData == null)
                {
                    disableReasonKey = "TM_Respec_NothingToRefund";
                    return false;
                }
            }

            refundablePoints = CalculateRefundablePoints(pawn, magic);
            if (refundablePoints <= 0)
            {
                disableReasonKey = "TM_Respec_NothingToRefund";
                return false;
            }

            Pawn activeBody = SpiritRebirthState.TryGet(pawn, out var spirit) && spirit.HasValidHost(pawn)
                ? spirit.Host
                : pawn;
            if (activeBody == null || activeBody.Dead
                || activeBody.health?.Downed == true
                || activeBody.drafter?.Drafted == true
                || activeBody.mindState?.mentalStateHandler?.InMentalState == true
                || activeBody.stances?.curStance is Stance_Busy
                || ClassIdentity.Component(pawn)?.SpiritRitual is { Completed: false })
            {
                disableReasonKey = "TM_Respec_UnavailableCombat";
                return false;
            }

            return true;
        }

        public static int CalculateRefundablePoints(Pawn pawn, bool magic)
        {
            if (pawn == null) return 0;
            return magic ? CalculateMagicRefund(pawn) : CalculateMightRefund(pawn);
        }

        private static int CalculateMagicRefund(Pawn pawn)
        {
            var comp = pawn.GetCompAbilityUserMagic();
            var data = comp?.ExistingMagicData;
            if (data == null) return 0;

            int total = 0;

            var distinctSkills = new HashSet<MagicPowerSkill>();
            foreach (var sk in data.AllMagicPowerSkills)
            {
                if (sk != null && distinctSkills.Add(sk) && sk.level > 0)
                    total += sk.level * Math.Max(1, sk.costToLevel);
            }
            if (SpiritProgression.HasGrimoire(pawn) && data.SpiritEnergyCapacity != null && distinctSkills.Add(data.SpiritEnergyCapacity) && data.SpiritEnergyCapacity.level > 0)
            {
                total += data.SpiritEnergyCapacity.level * Math.Max(1, data.SpiritEnergyCapacity.costToLevel);
            }

            foreach (var group in data.AllMagicPowers
                .Where(p => p?.TMabilityDefs != null && p.TMabilityDefs.Count > 0 && p.TMabilityDefs[0] != null)
                .GroupBy(p => p.TMabilityDefs[0]))
            {
                int familyRefund = group.Max(p => Math.Max(0, p.level) * Math.Max(0, p.costToLevel));
                total += familyRefund;
            }

            total += ClassIdentity.Component(pawn)?.FiniteSkills?.Spent(might: false) ?? 0;

            if (SpiritRebirthState.TryGet(pawn, out var spirit))
            {
                for (int b = 0; b < SpiritProgression.WorkGroupCount; b++)
                    total += spirit.WorkRank(b);
            }

            total += CalculateMissingMagicBaselinePoints(pawn, data, total);
            return total;
        }

        private static int CalculateMightRefund(Pawn pawn)
        {
            var comp = pawn.GetCompAbilityUserMight();
            var data = comp?.ExistingMightData;
            if (data == null) return 0;

            int total = 0;

            var distinctSkills = new HashSet<MightPowerSkill>();
            foreach (var sk in data.AllMightPowerSkills)
            {
                if (sk != null && distinctSkills.Add(sk) && sk.level > 0)
                    total += sk.level * Math.Max(1, sk.costToLevel);
            }

            foreach (var group in data.AllMightPowers
                .Where(p => p?.TMabilityDefs != null && p.TMabilityDefs.Count > 0 && p.TMabilityDefs[0] != null)
                .GroupBy(p => p.TMabilityDefs[0]))
            {
                int familyRefund = group.Max(p => Math.Max(0, p.level) * Math.Max(0, p.costToLevel));
                total += familyRefund;
            }

            total += ClassIdentity.Component(pawn)?.FiniteSkills?.Spent(might: true) ?? 0;

            if (ClassIdentity.TryGetState(pawn, out var state))
            {
                if (state.Find(BladeCareer.Id) is DisciplineProgress bladePath)
                    total += Mathf.Clamp(bladePath.BladePassageUpgrades, 0, 2);

                if (state.Find(SniperFoundation.Id) is DisciplineProgress sniperPath)
                    total += Mathf.Clamp(sniperPath.AimedUpgrades, 0, 2) + Mathf.Clamp(sniperPath.BreachUpgrades, 0, 2);

                if (state.Find(CommanderMartialPath.PathId)?.MartialData is CommanderData cmdData)
                {
                    total += Mathf.Clamp(cmdData.SignalsRank - 1, 0, 4)
                           + Mathf.Clamp(cmdData.CrewRank - 1, 0, 2)
                           + Mathf.Clamp(cmdData.RallyRank - 1, 0, 2);
                }

                if (state.Find(MonkMartialPath.ClassId)?.MartialData is MonkDisciplineData monkData)
                    total += Mathf.Clamp(monkData.SealUpgrades, 0, 2);
            }

            total += CalculateMissingMightBaselinePoints(pawn, data, total);
            return total;
        }

        /// <summary>
        /// Recovers skill points orphaned during legacy RoM -> RWoM save migration (e.g. old RoM
        /// learnCost deductions or pre-migration common/novice skill resets) up to the pawn's
        /// earned level baseline, while accounting for legitimate retained non-resettable costs
        /// (CorpseChild foundation ranks and retained learnCost of Grimoire-bought spells) so
        /// Learn -> Respec can never be exploited for free unlocks.
        /// </summary>
        private static int CalculateMissingMagicBaselinePoints(Pawn pawn, MagicData data, int rawSpentRefund)
        {
            if (pawn == null || data == null || data.MagicUserLevel <= 0) return 0;

            int permanentRetainedCost = 0;
            bool enrolled = ClassIdentity.TryGetState(pawn, out var state);

            if (CorpseChild.Path(pawn) is DisciplineProgress cc && cc.CorpseChildRank > 0 && (cc.Domain & DisciplineDomain.Magic) != 0)
                permanentRetainedCost += cc.CorpseChildRank * 5;

            var freeDefs = new HashSet<string>(StringComparer.Ordinal);
            if (enrolled && state != null)
            {
                if (state.NoviceSpells != null)
                {
                    foreach (var n in state.NoviceSpells)
                        if (!string.IsNullOrEmpty(n)) freeDefs.Add(n);
                }
                foreach (var d in state.Disciplines)
                {
                    if (d == null || (d.Domain & DisciplineDomain.Magic) == 0) continue;
                    bool isCustom = CustomClassProgression.IsCustomProfileId(d.ClassId);
                    var prof = ClassIdentity.Profile(d.ClassId);
                    if (prof?.spells != null)
                    {
                        foreach (var sp in prof.spells)
                        {
                            if (sp?.ability == null) continue;
                            if (isCustom || sp.stage == InitiationStage.Foundation)
                                freeDefs.Add(sp.ability.defName);
                        }
                    }
                    var ult = isCustom ? null : ClassAscension.Ultimate(d.ClassId);
                    if (ult != null) freeDefs.Add(ult.defName);
                }
            }

            foreach (var group in data.AllMagicPowers
                .Where(p => p?.TMabilityDefs != null && p.TMabilityDefs.Count > 0 && p.TMabilityDefs[0] != null)
                .GroupBy(p => p.TMabilityDefs[0]))
            {
                if (!group.Any(p => p.learned)) continue;
                var root = group.Key as TMAbilityDef;
                if (root != null && (freeDefs.Contains(root.defName) || (enrolled && PortableClassPassives.IsPortableFor(pawn, root))))
                    continue;
                int learnCost = group
                    .Where(p => p.learned && !p.requiresScroll && p.learnCost > 0)
                    .Select(p => p.learnCost)
                    .DefaultIfEmpty(0)
                    .Min();
                permanentRetainedCost += Math.Max(0, learnCost);
            }

            int expectedMinPool = Math.Max(0, data.MagicUserLevel - permanentRetainedCost);
            int currentAccounted = Math.Max(0, data.MagicAbilityPoints) + Math.Max(0, rawSpentRefund);
            return Math.Max(0, expectedMinPool - currentAccounted);
        }

        private static int CalculateMissingMightBaselinePoints(Pawn pawn, MightData data, int rawSpentRefund)
        {
            if (pawn == null || data == null || data.MightUserLevel <= 0) return 0;

            int permanentRetainedCost = 0;
            bool enrolled = ClassIdentity.TryGetState(pawn, out _);

            if (CorpseChild.Path(pawn) is DisciplineProgress cc && cc.CorpseChildRank > 0 && (cc.Domain & DisciplineDomain.Might) != 0)
                permanentRetainedCost += cc.CorpseChildRank * 5;

            if (!enrolled)
            {
                foreach (var group in data.AllMightPowers
                    .Where(p => p?.TMabilityDefs != null && p.TMabilityDefs.Count > 0 && p.TMabilityDefs[0] != null)
                    .GroupBy(p => p.TMabilityDefs[0]))
                {
                    if (!group.Any(p => p.learned)) continue;
                    bool isScroll = (group.Key as TMAbilityDef)?.learnItem != null
                        || data.MightPowersStandalone.Any(sp => group.Contains(sp))
                        || data.MightPowersCustomStandalone.Any(sp => group.Contains(sp));
                    if (isScroll) continue;
                    int learnCost = group
                        .Where(p => p.learned && p.learnCost > 0)
                        .Select(p => p.learnCost)
                        .DefaultIfEmpty(0)
                        .Min();
                    permanentRetainedCost += Math.Max(0, learnCost);
                }
            }

            int expectedMinPool = Math.Max(0, data.MightUserLevel - permanentRetainedCost);
            int currentAccounted = Math.Max(0, data.MightAbilityPoints) + Math.Max(0, rawSpentRefund);
            return Math.Max(0, expectedMinPool - currentAccounted);
        }

        public static bool TryRespec(Pawn pawn, bool magic, out int refundedPoints)
        {
            refundedPoints = 0;
            if (!CanRespec(pawn, magic, out int expectedRefund, out _))
                return false;

            refundedPoints = magic ? ExecuteMagicRespec(pawn) : ExecuteMightRespec(pawn);
            return refundedPoints > 0;
        }

        private static int ExecuteMagicRespec(Pawn pawn)
        {
            var comp = pawn.GetCompAbilityUserMagic();
            var data = comp.ExistingMagicData;
            int refunded = 0;

            var distinctSkills = new HashSet<MagicPowerSkill>();
            foreach (var sk in data.AllMagicPowerSkills)
            {
                if (sk != null && distinctSkills.Add(sk) && sk.level > 0)
                {
                    refunded += sk.level * Math.Max(1, sk.costToLevel);
                    sk.level = 0;
                }
            }
            if (SpiritProgression.HasGrimoire(pawn) && data.SpiritEnergyCapacity != null && distinctSkills.Add(data.SpiritEnergyCapacity) && data.SpiritEnergyCapacity.level > 0)
            {
                refunded += data.SpiritEnergyCapacity.level * Math.Max(1, data.SpiritEnergyCapacity.costToLevel);
                data.SpiritEnergyCapacity.level = 0;
            }

            // Preserve active cooldowns per ability family so respec cannot reset spell cooldowns.
            var familyCooldowns = CaptureFamilyCooldowns(comp, data.AllMagicPowers.Select(p => p?.TMabilityDefs));
            var higherRankDefsToRemove = new HashSet<AbilityDef>();

            var knowledge = AbilityKnowledgeComp.FromPawn(pawn);
            foreach (var group in data.AllMagicPowers
                .Where(p => p?.TMabilityDefs != null && p.TMabilityDefs.Count > 0 && p.TMabilityDefs[0] != null)
                .GroupBy(p => p.TMabilityDefs[0]))
            {
                int familyRefund = group.Max(p => Math.Max(0, p.level) * Math.Max(0, p.costToLevel));
                refunded += familyRefund;

                foreach (var p in group)
                {
                    var prevDef = p.abilityDef;
                    if (p.level > 0)
                    {
                        for (int i = 1; i < p.TMabilityDefs.Count; i++)
                        {
                            if (p.TMabilityDefs[i] != null)
                                higherRankDefsToRemove.Add(p.TMabilityDefs[i]);
                        }
                        p.level = 0;
                        if (p.learned)
                            GrimoireKnowledge.ChangeTier(pawn, prevDef, p.abilityDef, 0, p.learned, p.autocast);
                    }
                    if (knowledge != null)
                    {
                        foreach (var def in p.TMabilityDefs)
                        {
                            if (def == null) continue;
                            var entry = knowledge.Find(SpellIds.Of(def));
                            if (entry != null)
                            {
                                entry.tier = 0;
                                entry.pwr = 0;
                                entry.eff = 0;
                                entry.ver = 0;
                            }
                        }
                    }
                }
            }
            if (knowledge != null) knowledge.BridgeDirty = true;

            var progComp = ClassIdentity.Component(pawn);
            if (progComp?.FiniteSkills != null)
            {
                int finiteRefund = progComp.FiniteSkills.Reset(might: false);
                refunded += finiteRefund;
                if (finiteRefund > 0)
                    progComp.State?.NotifyFinitePurchase();
            }

            if (SpiritRebirthState.TryGet(pawn, out var spirit))
            {
                int spiritWorkRefund = spirit.ResetWorkRanks();
                refunded += spiritWorkRefund;
                spirit.MarkHealthFormDirty();
            }

            // Revoke purely skill-rank-gated child powers until their parent skill ranks are repurchased.
            var massSkip = data.MagicPowersStandalone?.FirstOrDefault(p => p?.TMabilityDefs?.Contains(TorannMagicDefOf.TM_LightSkipMass) == true);
            if (massSkip != null && massSkip.learned)
            {
                massSkip.learned = false;
                if (TorannMagicDefOf.TM_LightSkipMass != null) higherRankDefsToRemove.Add(TorannMagicDefOf.TM_LightSkipMass);
            }
            var globalSkip = data.MagicPowersStandalone?.FirstOrDefault(p => p?.TMabilityDefs?.Contains(TorannMagicDefOf.TM_LightSkipGlobal) == true);
            if (globalSkip != null && globalSkip.learned)
            {
                globalSkip.learned = false;
                if (TorannMagicDefOf.TM_LightSkipGlobal != null) higherRankDefsToRemove.Add(TorannMagicDefOf.TM_LightSkipGlobal);
            }
            var direWolf = data.MagicPowersStandalone?.FirstOrDefault(p => p?.TMabilityDefs?.Contains(TorannMagicDefOf.TM_ShapeshiftDW) == true);
            if (direWolf != null && direWolf.learned)
            {
                direWolf.learned = false;
                comp.spell_ShapeshiftDW = false;
                if (TorannMagicDefOf.TM_ShapeshiftDW != null) higherRankDefsToRemove.Add(TorannMagicDefOf.TM_ShapeshiftDW);
            }

            if (higherRankDefsToRemove.Count > 0 && comp.AbilityData?.Powers != null)
            {
                comp.AbilityData.Powers.RemoveAll(a => a != null && higherRankDefsToRemove.Contains(a.Def));
                comp.AbilityData.AllPowers = null;
            }

            refunded += CalculateMissingMagicBaselinePoints(pawn, data, refunded);
            data.MagicAbilityPoints += refunded;
            data.AutoSkillPlanQueue?.Clear();

            TM_ClassState.RestoreCurrentMagicRuntime(comp);
            RestoreFamilyCooldowns(comp, familyCooldowns);
            comp.UpdateAbilities();

            RefreshPostRespecPawnState(pawn);

            return refunded;
        }

        private static int ExecuteMightRespec(Pawn pawn)
        {
            var comp = pawn.GetCompAbilityUserMight();
            var data = comp.ExistingMightData;
            int refunded = 0;

            var distinctSkills = new HashSet<MightPowerSkill>();
            foreach (var sk in data.AllMightPowerSkills)
            {
                if (sk != null && distinctSkills.Add(sk) && sk.level > 0)
                {
                    refunded += sk.level * Math.Max(1, sk.costToLevel);
                    sk.level = 0;
                }
            }

            var familyCooldowns = CaptureFamilyCooldowns(comp, data.AllMightPowers.Select(p => p?.TMabilityDefs));
            var higherRankDefsToRemove = new HashSet<AbilityDef>();

            var knowledge = AbilityKnowledgeComp.FromPawn(pawn);
            foreach (var group in data.AllMightPowers
                .Where(p => p?.TMabilityDefs != null && p.TMabilityDefs.Count > 0 && p.TMabilityDefs[0] != null)
                .GroupBy(p => p.TMabilityDefs[0]))
            {
                int familyRefund = group.Max(p => Math.Max(0, p.level) * Math.Max(0, p.costToLevel));
                refunded += familyRefund;

                foreach (var p in group)
                {
                    var prevDef = p.abilityDef;
                    if (p.level > 0)
                    {
                        for (int i = 1; i < p.TMabilityDefs.Count; i++)
                        {
                            if (p.TMabilityDefs[i] != null)
                                higherRankDefsToRemove.Add(p.TMabilityDefs[i]);
                        }
                        p.level = 0;
                        if (p.learned)
                            GrimoireKnowledge.ChangeTier(pawn, prevDef, p.abilityDef, 0, p.learned, p.autocast);
                    }
                    if (knowledge != null)
                    {
                        foreach (var def in p.TMabilityDefs)
                        {
                            if (def == null) continue;
                            var entry = knowledge.Find(SpellIds.Of(def));
                            if (entry != null)
                            {
                                entry.tier = 0;
                                entry.pwr = 0;
                                entry.eff = 0;
                                entry.ver = 0;
                            }
                        }
                    }
                }
            }
            if (knowledge != null) knowledge.BridgeDirty = true;

            var progComp = ClassIdentity.Component(pawn);
            if (progComp?.FiniteSkills != null)
            {
                int finiteRefund = progComp.FiniteSkills.Reset(might: true);
                refunded += finiteRefund;
                if (finiteRefund > 0)
                    progComp.State?.NotifyFinitePurchase();
            }

            if (ClassIdentity.TryGetState(pawn, out var state))
            {
                if (state.Find(BladeCareer.Id) is DisciplineProgress bladePath && bladePath.BladePassageUpgrades > 0)
                {
                    refunded += Mathf.Clamp(bladePath.BladePassageUpgrades, 0, 2);
                    bladePath.BladePassageUpgrades = 0;
                }

                if (state.Find(SniperFoundation.Id) is DisciplineProgress sniperPath)
                {
                    refunded += Mathf.Clamp(sniperPath.AimedUpgrades, 0, 2) + Mathf.Clamp(sniperPath.BreachUpgrades, 0, 2);
                    sniperPath.AimedUpgrades = 0;
                    sniperPath.BreachUpgrades = 0;
                }

                if (state.Find(CommanderMartialPath.PathId)?.MartialData is CommanderData cmdData)
                {
                    refunded += Mathf.Clamp(cmdData.SignalsRank - 1, 0, 4)
                              + Mathf.Clamp(cmdData.CrewRank - 1, 0, 2)
                              + Mathf.Clamp(cmdData.RallyRank - 1, 0, 2);
                    cmdData.SignalsRank = 1;
                    cmdData.CrewRank = 1;
                    cmdData.RallyRank = 1;
                }

                if (state.Find(MonkMartialPath.ClassId)?.MartialData is MonkDisciplineData monkData)
                {
                    refunded += Mathf.Clamp(monkData.SealUpgrades, 0, 2);
                    monkData.SealUpgrades = 0;
                    MonkMartialPath.RefreshTraining(pawn);
                }
            }

            if (higherRankDefsToRemove.Count > 0 && comp.AbilityData?.Powers != null)
            {
                comp.AbilityData.Powers.RemoveAll(a => a != null && higherRankDefsToRemove.Contains(a.Def));
                comp.AbilityData.AllPowers = null;
            }

            refunded += CalculateMissingMightBaselinePoints(pawn, data, refunded);
            data.MightAbilityPoints += refunded;
            data.AutoSkillPlanQueue?.Clear();

            TM_ClassState.RestoreCurrentMightRuntime(comp);
            RestoreFamilyCooldowns(comp, familyCooldowns);
            comp.UpdateAbilities();

            RefreshPostRespecPawnState(pawn);

            return refunded;
        }

        private static void RefreshPostRespecPawnState(Pawn pawn)
        {
            if (pawn == null) return;
            Utils.TM_PawnTracker.ResolveComps(pawn);
            TM_ClassGenes.SyncClassGenes(pawn);
            if (DefDatabase<NeedDef>.DefCount > 0)
                pawn.needs?.AddOrRemoveNeedsAsAppropriate();
            if (DefDatabase<PawnCapacityDef>.DefCount > 0)
                pawn.health?.capacities?.Notify_CapacityLevelsDirty();
            VanillaBridgeSync.Sync(pawn);
        }

        private static Dictionary<AbilityDef, int> CaptureFamilyCooldowns(CompAbilityUser comp, IEnumerable<List<AbilityDef>> families)
        {
            var result = new Dictionary<AbilityDef, int>();
            if (comp?.AbilityData?.Powers == null || families == null) return result;
            foreach (var fam in families)
            {
                if (fam == null || fam.Count == 0 || fam[0] == null) continue;
                int maxCd = 0;
                for (int i = 0; i < comp.AbilityData.Powers.Count; i++)
                {
                    var pa = comp.AbilityData.Powers[i];
                    if (pa?.Def != null && fam.Contains(pa.Def) && pa.CooldownTicksLeft > maxCd)
                        maxCd = pa.CooldownTicksLeft;
                }
                if (maxCd > 0)
                {
                    if (!result.TryGetValue(fam[0], out int existing) || maxCd > existing)
                        result[fam[0]] = maxCd;
                }
            }
            return result;
        }

        private static void RestoreFamilyCooldowns(CompAbilityUser comp, Dictionary<AbilityDef, int> familyCooldowns)
        {
            if (comp?.AbilityData?.Powers == null || familyCooldowns == null || familyCooldowns.Count == 0) return;
            foreach (var kv in familyCooldowns)
            {
                var runtime = comp.AbilityData.Powers.FirstOrDefault(a => a?.Def == kv.Key);
                if (runtime != null && kv.Value > runtime.CooldownTicksLeft)
                    runtime.CooldownTicksLeft = kv.Value;
            }
        }
    }
}
