using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace TorannMagic.ClassProgression
{
    internal static class SpiritProgression
    {
        internal const int WorkGroupCount = 15;
        internal static bool HasGrimoire(Pawn pawn) => SpiritRebirthState.TryGet(pawn, out _)
            && pawn.GetCompAbilityUserMagic()?.ExistingMagicData != null;
        internal static int Rank(Pawn pawn, int branch) => SpiritRebirthState.TryGet(pawn, out var state)
            ? state.WorkRank(branch) : 0;
        internal static bool Buy(Pawn pawn, int branch)
        {
            var data = pawn?.GetCompAbilityUserMagic()?.ExistingMagicData;
            if (!SpiritRebirthState.TryGet(pawn, out var state) || data == null || data.MagicAbilityPoints < 1
                || branch < 0 || branch >= WorkGroupCount || state.WorkRank(branch) >= 3) return false;
            state.IncreaseWorkRank(branch);
            data.MagicAbilityPoints--;
            state.MarkHealthFormDirty();
            pawn.health?.capacities?.Notify_CapacityLevelsDirty();
            return true;
        }
        internal static float PassiveLossFactor(Pawn pawn) => 1f - .15f * Math.Max(0, Math.Min(3,
            SpiritRebirthRuntime.SavedRank(pawn?.GetCompAbilityUserMagic()?.ExistingMagicData, "TM_SpiritPossession_eff")));
        internal static int Branch(Job job) => WorkBranch(WorkName(job), job?.workGiverDef?.workType);

        private static int WorkBranch(string name, WorkTypeDef definition) => name switch
        {
            null => -1,
            "Hauling" or "Cleaning" => 0,
            "Growing" or "PlantCutting" => 1,
            "Mining" => 2,
            "Construction" => 3,
            "Doctor" => 4,
            "Handling" => 5,
            "Cooking" => 6,
            "Hunting" => 7,
            "Smithing" or "Tailoring" or "Crafting" => 8,
            "Art" => 9,
            "Warden" => 10,
            "Research" => 11,
            "TM_Magic" => 12,
            "Firefighter" or "Patient" or "PatientBedRest" or "BasicWorker" => 13,
            _ => GroupForSkill(definition?.relevantSkills?.FirstOrDefault()?.defName)
        };

        private static int GroupForSkill(string skill) => skill switch
        {
            "Plants" => 1, "Mining" => 2, "Construction" => 3, "Medicine" => 4,
            "Animals" => 5, "Cooking" => 6, "Shooting" or "Melee" => 7,
            "Crafting" => 8, "Artistic" => 9, "Social" => 10, "Intellectual" => 11,
            _ => 14
        };

        internal static int WorkBranch(WorkTypeDef definition) => WorkBranch(definition?.defName, definition);
        internal static bool WasAvailable(string name) => name is "BasicWorker" or "PatientBedRest" or "TM_Magic"
            or "Warden" or "Research" or "Firefighter" or "Patient";

        internal static string WorkName(Job job) => job?.workGiverDef?.workType?.defName ?? (job?.def?.defName switch
        {
            "Flick" or "Open" or "EjectFuel" or "ReleasePrisoner" => "BasicWorker",
            "BeatFire" => "Firefighter",
            "LayDown" or "LayDownAwake" or "LayDownResting" => "PatientBedRest",
            "Research" => "Research",
            "PrisonerAttemptRecruit" or "PrisonerReduceResistance" or "PrisonerConvert" => "Warden",
            "ChargePortal" => "TM_Magic",
            "HaulToCell" or "HaulToContainer" => "Hauling",
            "Clean" => "Cleaning",
            "CutPlant" => "PlantCutting",
            "Sow" or "Harvest" => "Growing",
            "Mine" => "Mining",
            "FinishFrame" or "Repair" or "PlaceNoCostFrame" or "Deconstruct" or "Uninstall" => "Construction",
            "TendPatient" or "FeedPatient" or "Rescue" => "Doctor",
            "Hunt" => "Hunting",
            "DoBill" when job.targetA.Thing?.def == TorannMagicDefOf.TableArcaneForge => "TM_Magic",
            "DoBill" when job.bill != null => job.bill.recipe.workSkill?.defName switch
            {
                "Cooking" => "Cooking", "Medicine" => "Doctor", "Artistic" => "Art",
                "Construction" => "Construction", _ => "Crafting"
            },
            _ => null
        });

        internal static int Penalty(int rank) => Math.Clamp(rank, 0, 3) switch
        {
            0 => 20, 1 => 14, 2 => 7, _ => 0
        };

        internal static int EffectiveLevel(int level, bool wasAvailable, int rank)
            => wasAvailable ? level : Math.Max(0, level - Penalty(rank));

        internal static float CostPerTick(int rank) => (5 - Math.Clamp(rank, 0, 3)) * .0002f;

        internal static bool AllowsWork(Pawn pawn, Job job)
        {
            string name = WorkName(job);
            if (name == null || !SpiritRebirthFormPolicy.IsSpawnedEthereal(pawn) || !SpiritRebirthEnergy.CanCast(pawn))
                return false;
            var type = job.workGiverDef?.workType ?? DefDatabase<WorkTypeDef>.GetNamedSilentFail(name);
            return type == null || !pawn.WorkTypeIsDisabled(type);
        }

        internal static void TickWork(Pawn pawn)
        {
            var job = pawn.CurJob;
            int group = Branch(job);
            if (group < 0 || !SpiritRebirthFormPolicy.IsSpawnedEthereal(pawn)) return;
            if (!AllowsWork(pawn, job))
            {
                pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);
                return;
            }
            // Travelling to the work site does not spend energy. Hauling itself is travel.
            if (group >= 4 || group != 0 && job.def.defName != "HaulToContainer" && pawn.pather?.Moving == true) return;
            SpiritRebirthEnergy.Need(pawn).SpendSpirit(CostPerTick(Rank(pawn, group)));
        }
        internal static void AdvanceExperience(CompAbilityUserMagic comp)
        {
            if (comp.ExistingMagicData != null && comp.MagicUserXP > comp.MagicUserXPTillNextLevel)
                comp.LevelUp();
        }
        internal static void AdvanceMightExperience(CompAbilityUserMight comp)
        {
            if (comp?.ExistingMightData != null && comp.MightUserXP > comp.MightUserXPTillNextLevel)
                comp.LevelUp();
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetDisabledWorkTypes))]
    internal static class SpiritWorkTypesPatch
    {
        static void Postfix(Pawn __instance, bool permanentOnly, ref List<WorkTypeDef> __result)
        {
            if (permanentOnly || !SpiritRebirthActionPolicy.Marked(__instance) || SpiritRebirthFormPolicy.IsEthereal(__instance)) return;
            var disabled = new List<WorkTypeDef>(__result);
            foreach (var type in DefDatabase<WorkTypeDef>.AllDefsListForReading)
                if (!disabled.Contains(type)) disabled.Add(type);
            __result = disabled;
        }
    }

    [HarmonyPatch]
    internal static class SpiritGrimoireTabPatch
    {
        static System.Reflection.MethodBase TargetMethod() => AccessTools.Method(typeof(Pawn), nameof(Pawn.GetInspectTabs));
        static void Postfix(Thing __instance, ref IEnumerable<InspectTabBase> __result)
        {
            if (!(__instance is Pawn pawn) || pawn.Destroyed || !SpiritProgression.HasGrimoire(pawn)
                || pawn.story?.traits?.HasTrait(TorannMagicDefOf.Faceless) == true) return;
            var tabs = TorannMagic.FleshDevelopment.FleshInspectTabsPatch.MaterializeTabsSafely(__result, pawn);
            if (!tabs.Any(t => t is ITab_Pawn_Magic)) tabs.Add(InspectTabManager.GetSharedInstance(typeof(ITab_Pawn_Magic)));
            __result = tabs;
        }
    }
}
