using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.FleshDevelopment
{
    public static class FleshPresentation
    {
        public static readonly Color Border = new Color(.60f, .18f, .20f, .9f);
        public static readonly Color Corner = new Color(.95f, .35f, .38f, .95f);
        public static bool Eligible(Pawn pawn) => pawn != null && !pawn.Destroyed && !pawn.Dead && pawn.Faction?.IsPlayer == true && FleshRepository.IsRaisedUndead(pawn) && FleshRepository.TryGet(pawn) != null;
        public static bool ShowOnBar(Pawn pawn) => Eligible(pawn) && ModOptions.Settings.Instance.grimoireOnAbilityBar;
        public static bool ShowTab(Pawn pawn) => Eligible(pawn) && !ModOptions.Settings.Instance.grimoireOnAbilityBar;
        public static bool IsActive(FleshSkill skill) => skill >= FleshSkill.Devour && skill <= FleshSkill.Feast;
        public static string SkillKindKey(FleshSkill skill) => IsActive(skill) ? "TM_Flesh_ActiveKind" : "TM_Flesh_PassiveKind";
        public static string SkillLabel(FleshSkill skill) => ("TM_Flesh_" + skill).Translate() + " (" + SkillKindKey(skill).Translate() + ")";
        public static string UpgradeLabelKey(FleshProgress data, FleshSkill skill) => data.GetRank(skill) >= FleshProgress.MaxRank(skill) ? "TM_Flesh_MaxRank" : data.SkillPoints <= 0 ? "TM_Flesh_NoPoints" : "TM_Flesh_Upgrade";
        public static float ThirstFraction(FleshProgress data) => data == null ? 0f : Mathf.Clamp01(data.Thirst / data.MaxThirst);
        public static IEnumerable<FleshSkill> ActiveSkills(Pawn pawn)
        {
            if (!Eligible(pawn)) yield break;
            var data = FleshRepository.TryGet(pawn);
            for (FleshSkill skill = FleshSkill.Devour; skill <= FleshSkill.Feast; skill++)
                if (data.GetRank(skill) > 0) yield return skill;
        }
        public static void Open(Pawn pawn) => Open(pawn, false);
        public static void Open(Pawn pawn, bool startInPlanMode)
        {
            if (!Eligible(pawn)) return;
            Find.WindowStack.Windows.OfType<Window_FleshGrimoire>().FirstOrDefault()?.Close();
            Find.WindowStack.Add(new Window_FleshGrimoire(pawn, startInPlanMode));
        }
        public static void Activate(Pawn pawn, FleshSkill skill)
        {
            if (!Eligible(pawn) || !FleshActions.CanActivate(pawn, skill)) return;
            if (skill == FleshSkill.Devour)
                Find.Targeter.BeginTargeting(new TargetingParameters {
                    canTargetPawns = true, canTargetCorpses = true, canTargetItems = false,
                    canTargetBuildings = false, canTargetLocations = false,
                    mapObjectTargetsMustBeAutoAttackable = false,
                    validator = target => FleshActions.ValidTarget(pawn, target.Thing)
                }, target => FleshActions.TryDevour(pawn, target.Thing));
            else if (JobDriver_FleshCast.PreparationTicks(skill) > 0) JobDriver_FleshCast.TryStart(pawn, skill);
            else FleshActions.TryActivate(pawn, skill);
        }
        public static string ActiveIcon(FleshSkill skill)
        {
            switch (skill) {
                case FleshSkill.Devour: return "01-devour-flesh";
                case FleshSkill.Restore: return "02-restore-flesh";
                case FleshSkill.Empower: return "03-empower-flesh";
                case FleshSkill.Harden: return "04-harden-skin";
                default: return "05-feast-of-flesh";
            }
        }

        public static (int total, int humanoids, int animals, int activeFeedingOrFeast, int moreHumanoids, int maxHumanoids, int moreAnimalCombatPower, int overByHumanoids, bool upkeepFree) CalculateUndeadCapacity(Pawn owner)
        {
            var owned = FleshRepository.AliveOwnedConstructs(owner, false);
            int total = owned.Count, humanoids = 0, animals = 0, active = 0;
            int now = FleshActions.Now;
            for (int i = 0; i < owned.Count; i++)
            {
                Pawn u = owned[i];
                if (u.RaceProps?.Animal == true) animals++;
                else humanoids++;

                var p = FleshRepository.TryGet(u);
                var curJob = u.jobs?.curJob;
                string jobName = curJob?.def?.defName;
                if ((p != null && (p.FeastUntil > now || p.FeastRage))
                    || (jobName == "TM_FleshDevour" && !curJob.playerForced)
                    || (jobName == "TM_FleshCast" && curJob.count == (int)FleshSkill.Feast))
                {
                    active++;
                }
            }

            var comp = owner?.GetCompAbilityUserMagic();
            var mana = comp?.Mana;
            float upkeepMult = ModOptions.Settings.Instance?.undeadUpkeepMultiplier ?? 1f;
            if (comp == null || mana == null || upkeepMult <= 0f)
                return (total, humanoids, animals, active, 0, total, 0, 0, true);

            bool spiritOwner = ClassProgression.SpiritRebirthFormPolicy.IsEthereal(owner);
            int eff = spiritOwner
                ? ClassProgression.SpiritRebirthRuntime.SavedRank(comp.MagicData, "TM_RaiseUndead_eff")
                : (comp.MagicData?.MagicPowerSkill_RaiseUndead?.FirstOrDefault(x => x.label == "TM_RaiseUndead_eff")?.level ?? 0);

            float orbReduction = 1f;
            Apparel orb = TM_Calc.GetNecroticOrb(owner);
            if (orb != null)
            {
                var orbComp = orb.GetComp<Enchantment.CompEnchantedItem>();
                if (orbComp != null && orbComp.NecroticEnergy > 0f) orbReduction = 0.75f;
            }

            float shroudMultiplier = 1f;
            if (TorannMagicDefOf.TM_ShroudOfUndeathHD != null
                && owner.health?.hediffSet?.HasHediff(TorannMagicDefOf.TM_ShroudOfUndeathHD) == true)
            {
                Hediff hd = owner.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_ShroudOfUndeathHD);
                if (hd != null) shroudMultiplier = Mathf.Max(0f, 1f - hd.Severity);
            }

            float costPerUnit = 0.0012f * (0.15f - (0.15f * (0.1f * eff))) * orbReduction * upkeepMult * shroudMultiplier;
            float costPerHumanoid = 2f * costPerUnit;
            if (costPerHumanoid <= 1e-7f)
                return (total, humanoids, animals, active, 0, total, 0, 0, true);

            float regenScale = Mathf.Max(1f, ClassProgression.InfiniteAttributeEffects.Regeneration(owner, true, 1f));
            float rawSpare = mana.lastGainPct > 0f ? (mana.lastGainPct / regenScale) : mana.lastGainPct;
            float totalRawBudget = rawSpare + mana.drainUndead;

            if (rawSpare >= 0f)
            {
                int moreHum = Mathf.FloorToInt((rawSpare + 1e-6f) / costPerHumanoid);
                int maxHum = Mathf.Max(humanoids, Mathf.FloorToInt((Mathf.Max(0f, totalRawBudget) + 1e-6f) / costPerHumanoid));
                int moreAnimalCp = Mathf.FloorToInt(((rawSpare + 1e-6f) / costPerUnit) * 100f);
                return (total, humanoids, animals, active, moreHum, maxHum, moreAnimalCp, 0, false);
            }
            else
            {
                int overBy = Mathf.Max(1, Mathf.CeilToInt((-rawSpare - 1e-6f) / costPerHumanoid));
                int maxHum = Mathf.Max(0, Mathf.FloorToInt((Mathf.Max(0f, totalRawBudget) + 1e-6f) / costPerHumanoid));
                return (total, humanoids, animals, active, 0, maxHum, 0, overBy, false);
            }
        }

        private static string SafeSummaryTr(string key, string fallbackTemplate, params object[] args)
        {
            var lang = LanguageDatabase.activeLanguage;
            if (lang != null)
            {
                try
                {
                    if (lang.HaveTextForKey(key) && lang.Worker != null)
                    {
                        NamedArgument[] named = new NamedArgument[args.Length];
                        for (int i = 0; i < args.Length; i++)
                            named[i] = args[i].Named(i.ToString());
                        return key.Translate(named).ToString();
                    }
                    if (lang.keyedReplacements != null && lang.keyedReplacements.TryGetValue(key, out var entry) && !string.IsNullOrEmpty(entry.value))
                    {
                        return args.Length > 0 ? string.Format(entry.value, args) : entry.value;
                    }
                }
                catch
                {
                    // Headless language without initialized LanguageWorker: fall through to string.Format
                }
            }
            return args.Length > 0 ? string.Format(fallbackTemplate, args) : fallbackTemplate;
        }

        public static string OwnerUndeadSummary(Pawn owner)
        {
            if (owner == null) return string.Empty;
            var info = CalculateUndeadCapacity(owner);
            string countsLine = SafeSummaryTr(
                "TM_Flesh_SummaryCounts",
                "Controlled undead: {0} ({1} humanoid, {2} animal; {3} feeding or in Feast)",
                info.total, info.humanoids, info.animals, info.activeFeedingOrFeast);
            var comp = owner.GetCompAbilityUserMagic();
            var mana = comp?.Mana;
            string controlSuffix = string.Empty;
            if (comp != null && AetherFlow.AetherFlowToggleUtility.IsEnabled && (ModOptions.Settings.Instance?.enableUndeadSlotLimit ?? true) && info.total > 0)
            {
                int usedSlots = AetherFlow.NecroControlUtility.GetTotalUsedUndeadSlots(comp);
                int capSlots = AetherFlow.NecroControlUtility.GetEffectiveUndeadCap(owner, out _);
                float taxMult = AetherFlow.NecroControlUtility.GetControlTaxMultiplier(usedSlots, capSlots);
                string taxTag = taxMult > 1.01f ? $" (×{taxMult:0.#})" : string.Empty;
                controlSuffix = "\n" + SafeSummaryTr(
                    "TM_Flesh_SummaryControl",
                    "Control slots (Obelisk): {0}/{1}{2}",
                    usedSlots, capSlots, taxTag);
            }
            if (info.upkeepFree || mana == null)
                return countsLine + controlSuffix + "\n" + SafeSummaryTr("TM_Flesh_SummaryFree", "Undead mana upkeep: disabled or free.");

            string upkeepStr = (200f * mana.drainUndead).ToString("0.00");
            string netStr = (200f * mana.lastGainPct).ToString("0.00");
            if (info.overByHumanoids > 0)
                return countsLine + controlSuffix + "\n" + SafeSummaryTr(
                    "TM_Flesh_SummaryOverload",
                    "Mana upkeep: {0} (net regen: {1}) — over sustainable regen by ~{2} humanoid undead (mana is draining).",
                    upkeepStr, netStr, info.overByHumanoids);
            return countsLine + controlSuffix + "\n" + SafeSummaryTr(
                "TM_Flesh_SummaryCapacity",
                "Mana upkeep: {0} (net regen: +{1}) — can sustain ~{2} more humanoid undead (~{3} total, or ~{4} animal combat power).",
                upkeepStr, netStr, info.moreHumanoids, info.maxHumanoids, info.moreAnimalCombatPower);
        }
    }
}
