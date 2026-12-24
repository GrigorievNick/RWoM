using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace TorannMagic.Golems.Extended
{
    // Harmony patches on vanilla methods only; each patch is applied on its own, so a failure turns off only that feature
    [StaticConstructorOnStartup]
    public static class GolemExtendedStartup
    {
        static GolemExtendedStartup()
        {
            Harmony harmony;
            try { harmony = new Harmony("rimworld.torann.tmagic.golems"); }
            catch (Exception e) { GolemLog.ErrorOnce("harmony", "Harmony unavailable; extended golem patches are off.", e); return; }

            // One block per feature. New features add their own block below.

            TryPatch(harmony, "sleeping golems don't run AI (tick)",
                AccessTools.Method(typeof(Pawn_JobTracker), "JobTrackerTick"),
                prefix: M(typeof(DormantGolemAI), nameof(DormantGolemAI.JobTick_Prefix)));
            TryPatch(harmony, "sleeping golems don't run AI (interval)",
                AccessTools.Method(typeof(Pawn_JobTracker), "JobTrackerTickInterval"),
                prefix: M(typeof(DormantGolemAI), nameof(DormantGolemAI.JobTick_Prefix)));

            TryPatch(harmony, "golem parry",
                AccessTools.Method(typeof(Pawn), "PreApplyDamage"),
                prefix: M(typeof(GolemParry), nameof(GolemParry.PreApplyDamage_Prefix)));

            // Runeplate set
            TryPatch(harmony, "runeplate golem damage",
                AccessTools.Method(typeof(Thing), nameof(Thing.TakeDamage)),
                prefix: M(typeof(GolemRuneplate), nameof(GolemRuneplate.TakeDamage_Prefix)),
                finalizer: M(typeof(GolemRuneplate), nameof(GolemRuneplate.TakeDamage_Finalizer)));
            Run("runeplate golem work speed", StatPart_GolemRuneplate.Install);
            TryPatch(harmony, "runeplate golem work speed (jobs with a fixed time)",
                AccessTools.Method(typeof(JobDriver), "TryActuallyStartNextToil"),
                prefix: M(typeof(GolemRuneplateJobs), nameof(GolemRuneplateJobs.StartToil_Prefix)),
                postfix: M(typeof(GolemRuneplateJobs), nameof(GolemRuneplateJobs.StartToil_Postfix)));

            // Golem energy core
            Run("golem energy core comps", GolemEnergyCore.AddComps);
            TryPatch(harmony, "energy core bill only once",
                AccessTools.Method(typeof(Bill_Production), "ShouldDoNow"),
                postfix: M(typeof(GolemEnergyCore), nameof(GolemEnergyCore.ShouldDoNow_Postfix)));
            bool coreDroppers = false;
            try
            {
                coreDroppers = GolemEnergyCore.AnyDropper();
            }
            catch
            {
            }
            if (coreDroppers)
                TryPatch(harmony, "wild golems drop energy cores",
                    AccessTools.Method(typeof(Pawn), "Kill"),
                    prefix: M(typeof(GolemEnergyCore), nameof(GolemEnergyCore.Kill_Prefix)),
                    postfix: M(typeof(GolemEnergyCore), nameof(GolemEnergyCore.Kill_Postfix)));

            TryPatch(harmony, "wake sleeping golems for Form/Reform caravan",
                AccessTools.Method(typeof(Dialog_FormCaravan), "PostOpen"),
                prefix: M(typeof(GolemCaravanWake), nameof(GolemCaravanWake.PostOpen_Prefix)));
            TryPatch(harmony, "woken golems go back to sleep after the caravan window",
                AccessTools.Method(typeof(Dialog_FormCaravan), "PostClose"),
                postfix: M(typeof(GolemCaravanWake), nameof(GolemCaravanWake.PostClose_Postfix)));
            TryPatch(harmony, "wake sleeping golems for Enter Portal",
                AccessTools.Method(typeof(Dialog_EnterPortal), "PostOpen"),
                prefix: M(typeof(GolemCaravanWake), nameof(GolemCaravanWake.PortalPostOpen_Prefix)));
            TryPatch(harmony, "woken golems go back to sleep after the portal window",
                AccessTools.Method(typeof(Window), "PostClose"),
                postfix: M(typeof(GolemCaravanWake), nameof(GolemCaravanWake.PortalPostClose_Postfix)));

            // Golem runes
            TryPatch(harmony, "golem rune bills need a rune carver",
                AccessTools.Method(typeof(Bill), "PawnAllowedToStartAnew", new[] { typeof(Pawn) }),
                postfix: M(typeof(GolemRunePatches), nameof(GolemRunePatches.PawnAllowed_Postfix)));

            // Magic sphere
            TryPatch(harmony, "magic sphere attunement",
                AccessTools.Method(typeof(GenRecipe), "MakeRecipeProducts"),
                prefix: M(typeof(SphereAttunePatch), nameof(SphereAttunePatch.Prefix)));

            // Crab hauler
            TryPatch(harmony, "crab hauler caravan capacity",
                AccessTools.Method(typeof(MassUtility), "Capacity"),
                postfix: M(typeof(CarrierCapacity), nameof(CarrierCapacity.Capacity_Postfix)));

            // Crab carrier
            TryPatch(harmony, "crab carrier holds its docked spheres",
                AccessTools.Method(typeof(Pawn), nameof(Pawn.GetChildHolders)),
                postfix: M(typeof(CarrierHolderPatch), nameof(CarrierHolderPatch.ChildHolders_Postfix)));

            // Ward sphere
            TryPatch(harmony, "ward sphere intercepts projectiles",
                AccessTools.Method(typeof(Projectile), "CheckForFreeInterceptBetween"),
                prefix: M(typeof(WardSpherePatch), nameof(WardSpherePatch.Prefix)));

            // Bone golem, gem enchanting, upgrade groups, Arcane Brand
            TryPatch(harmony, "bone golem: ugly where it stands",
                AccessTools.Method(typeof(BeautyUtility), nameof(BeautyUtility.CellBeauty)),
                postfix: M(typeof(BoneGolem), nameof(BoneGolem.CellBeauty_Postfix)));
            TryPatch(harmony, "bone golem: never tames",
                AccessTools.Method(typeof(WorkGiver_Tame), nameof(WorkGiver_Tame.ShouldSkip)),
                postfix: M(typeof(BoneGolem), nameof(BoneGolem.TameSkip_Postfix)));
            TryPatch(harmony, "golem upgrade groups (bill list)",
                AccessTools.PropertyGetter(typeof(RecipeDef), nameof(RecipeDef.AvailableNow)),
                postfix: M(typeof(GolemUpgradeGroup), nameof(GolemUpgradeGroup.AvailableNow_Postfix)));
            Run("golem gem slots", GolemEnchant.AddComps);
            Run("arcane brand golem spell power", () => GolemSpellPower.Multiplier = ArcaneBrand.Multiplier);

            Run("work columns in the Golems window", PawnColumnWorker_GolemWork.AddColumns);

            // Mod-setting switches (hide bills and build menu entries of switched-off features)
            Run("feature switches", GolemFeatureToggles.Init);
            TryPatch(harmony, "feature switches (bill list)",
                AccessTools.PropertyGetter(typeof(RecipeDef), nameof(RecipeDef.AvailableNow)),
                postfix: M(typeof(GolemFeatureToggles), nameof(GolemFeatureToggles.AvailableNow_Postfix)));
            TryPatch(harmony, "feature switches (queued bills)",
                AccessTools.Method(typeof(Bill_Production), "ShouldDoNow"),
                postfix: M(typeof(GolemFeatureToggles), nameof(GolemFeatureToggles.ShouldDoNow_Postfix)));
            TryPatch(harmony, "feature switches (build menu)",
                AccessTools.PropertyGetter(typeof(Designator_Build), nameof(Designator_Build.Visible)),
                postfix: M(typeof(GolemFeatureToggles), nameof(GolemFeatureToggles.DesignatorVisible_Postfix)));
            TryPatch(harmony, "feature switches (scenario start)",
                AccessTools.Method(typeof(ScenPart_StartingThing_Defined), nameof(ScenPart_StartingThing_Defined.PlayerStartingThings)),
                postfix: M(typeof(GolemFeatureToggles), nameof(GolemFeatureToggles.StartingThings_Postfix)));
        }

        // Startup step that is not a patch; a failure turns off only that feature
        internal static void Run(string feature, Action a)
        {
            try { a(); }
            catch (Exception e) { GolemLog.ErrorOnce("startup-" + feature, "Could not set up '" + feature + "'. That feature is off.", e); }
        }

        private static HarmonyMethod M(Type t, string name) => new HarmonyMethod(AccessTools.Method(t, name));

        private static void TryPatch(Harmony harmony, string feature, MethodInfo target,
            HarmonyMethod prefix = null, HarmonyMethod postfix = null, HarmonyMethod finalizer = null)
        {
            try
            {
                if (target == null)
                {
                    GolemLog.WarnOnce("missing-" + feature, "Method for '" + feature + "' not found. That feature is off.");
                    return;
                }
                harmony.Patch(target, prefix: prefix, postfix: postfix, finalizer: finalizer);
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("patch-" + feature, "Could not apply '" + feature + "'. That feature is off; the rest of the game is unaffected.", e);
            }
        }
    }
}
