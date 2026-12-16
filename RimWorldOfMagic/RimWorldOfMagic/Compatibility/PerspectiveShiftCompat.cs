using System;
using System.Collections.Generic;
using System.Reflection;
using AbilityUser;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace TorannMagic.Compatibility
{
    /// <summary>
    /// Optional compatibility bridge for ferny's Perspective Shift mod (ferny.PerspectiveShift).
    /// Perspective Shift keeps the controlled avatar pawn deselected in Find.Selector while
    /// drawing and invoking its gizmos at the end of UIRootOnGUI. Without this bridge:
    ///   1. AbilityUserMod.ConfirmStillValid ignores allowNonSelectedTargetingSource / requiresCastedSelected
    ///      and calls StopTargeting() on the very next GUI event because !Find.Selector.IsSelected(caster).
    ///   2. Command_PawnAbility.BeginTargetingWithVerb leaves targetingSourceAdditionalPawns == null, which
    ///      throws NullReferenceException inside RimWorld 1.7 Targeter.ConfirmStillValid() once selection checks pass.
    ///   3. PerspectiveShift.Avatar.IsAbilityCastJob() only recognizes vanilla RimWorld.Ability and VEF abilities,
    ///      allowing hold-to-fire weapon attacks to overwrite RWoM cast jobs before warmup completes.
    /// </summary>
    public static class PerspectiveShiftCompat
    {
        private static bool reflectionInitialized;
        private static Type stateType;
        private static MemberInfo isActiveMember;
        private static MemberInfo avatarMember;
        private static Type avatarType;
        private static MemberInfo avatarPawnMember;

        // Deterministic unit-test hook for simulating an unselected Perspective Shift avatar without the external DLL.
        public static Pawn TestOverrideAvatarPawn;

        public static readonly AccessTools.FieldRef<Targeter, bool> TargeterRequiresCastedSelectedField =
            AccessTools.FieldRefAccess<Targeter, bool>("requiresCastedSelected");

        public static readonly AccessTools.FieldRef<Targeter, bool> TargeterAllowNonSelectedField =
            AccessTools.FieldRefAccess<Targeter, bool>("allowNonSelectedTargetingSource");

        public static readonly AccessTools.FieldRef<Targeter, bool> TargeterNeedsStopTargetingField =
            AccessTools.FieldRefAccess<Targeter, bool>("needsStopTargetingCall");

        public static bool GetTargeterRequiresCastedSelected(Targeter targeter)
        {
            return targeter != null && TargeterRequiresCastedSelectedField != null && TargeterRequiresCastedSelectedField(targeter);
        }

        public static bool GetTargeterAllowNonSelected(Targeter targeter)
        {
            return targeter != null && TargeterAllowNonSelectedField != null && TargeterAllowNonSelectedField(targeter);
        }

        public static void SetTargeterCaster(Targeter targeter, Pawn caster)
        {
            if (targeter != null && AbilityTargeting.TargeterCasterField != null)
                AbilityTargeting.TargeterCasterField(targeter) = caster;
        }

        public static bool RunConfirmStillValidPrefix(Targeter targeter, Pawn caster)
        {
            return Targeter_ConfirmStillValid_PerspectiveShiftPatch.Prefix(targeter, caster);
        }

        private static void EnsureReflectionInitialized()
        {
            if (reflectionInitialized)
                return;
            reflectionInitialized = true;

            try
            {
                stateType = GenTypes.GetTypeInAnyAssembly("PerspectiveShift.State")
                    ?? AccessTools.TypeByName("PerspectiveShift.State");
                if (stateType == null)
                    return;

                isActiveMember = (MemberInfo)AccessTools.Property(stateType, "IsActive")
                    ?? AccessTools.Field(stateType, "IsActive");
                avatarMember = (MemberInfo)AccessTools.Property(stateType, "Avatar")
                    ?? AccessTools.Field(stateType, "Avatar")
                    ?? (MemberInfo)AccessTools.Property(stateType, "CurrentAvatar")
                    ?? AccessTools.Field(stateType, "CurrentAvatar");

                avatarType = GenTypes.GetTypeInAnyAssembly("PerspectiveShift.Avatar")
                    ?? AccessTools.TypeByName("PerspectiveShift.Avatar");
                if (avatarType != null)
                {
                    avatarPawnMember = (MemberInfo)AccessTools.Field(avatarType, "pawn")
                        ?? AccessTools.Property(avatarType, "pawn")
                        ?? (MemberInfo)AccessTools.Property(avatarType, "Pawn")
                        ?? AccessTools.Field(avatarType, "Pawn");
                }
            }
            catch
            {
                stateType = null;
            }
        }

        private static object ReadMemberValue(MemberInfo member, object instance)
        {
            if (member == null)
                return null;
            if (member is PropertyInfo prop)
                return prop.GetValue(instance, null);
            if (member is FieldInfo field)
                return field.GetValue(instance);
            return null;
        }

        public static bool TryGetActiveAvatarPawn(out Pawn avatarPawn)
        {
            if (TestOverrideAvatarPawn != null && !TestOverrideAvatarPawn.Destroyed)
            {
                avatarPawn = TestOverrideAvatarPawn;
                return true;
            }

            avatarPawn = null;
            EnsureReflectionInitialized();
            if (stateType == null || avatarMember == null)
                return false;

            try
            {
                if (isActiveMember != null)
                {
                    object activeObj = ReadMemberValue(isActiveMember, null);
                    if (!(activeObj is bool isActive) || !isActive)
                        return false;
                }

                object avatarObj = ReadMemberValue(avatarMember, null);
                if (avatarObj == null)
                    return false;

                if (avatarPawnMember == null)
                {
                    Type runtimeAvatarType = avatarObj.GetType();
                    avatarPawnMember = (MemberInfo)AccessTools.Field(runtimeAvatarType, "pawn")
                        ?? AccessTools.Property(runtimeAvatarType, "pawn")
                        ?? (MemberInfo)AccessTools.Property(runtimeAvatarType, "Pawn")
                        ?? AccessTools.Field(runtimeAvatarType, "Pawn");
                }

                avatarPawn = ReadMemberValue(avatarPawnMember, avatarObj) as Pawn;
                return avatarPawn != null && !avatarPawn.Destroyed;
            }
            catch
            {
                avatarPawn = null;
                return false;
            }
        }

        public static bool MatchesAvatar(Pawn avatarPawn, Thing candidate)
        {
            if (avatarPawn == null || candidate == null)
                return false;
            if (ReferenceEquals(avatarPawn, candidate))
                return true;
            if (candidate is Pawn candidatePawn)
            {
                if (ClassProgression.SpiritRebirthState.TryGetPossessingSpirit(avatarPawn, out Pawn avatarSoul)
                    && ReferenceEquals(avatarSoul, candidatePawn))
                    return true;
                if (ClassProgression.SpiritRebirthState.TryGetPossessingSpirit(candidatePawn, out Pawn candidateSoul)
                    && ReferenceEquals(candidateSoul, avatarPawn))
                    return true;
            }
            return false;
        }

        public static bool MatchesActiveAvatar(Thing candidate)
        {
            return candidate != null
                && TryGetActiveAvatarPawn(out Pawn avatarPawn)
                && MatchesAvatar(avatarPawn, candidate);
        }

        internal static Selector SafeSelector => (Current.Root?.uiRoot as UIRoot_Play)?.mapUI?.selector;
        internal static Targeter SafeTargeter => (Current.Root?.uiRoot as UIRoot_Play)?.mapUI?.targeter;

        public static bool IsSingleSelectedOrActiveAvatar(Pawn pawn)
        {
            if (pawn == null)
                return false;
            Selector selector = SafeSelector;
            if (selector != null && selector.NumSelected == 1 && selector.SingleSelectedThing == pawn)
                return true;
            return TryGetActiveAvatarPawn(out Pawn avatarPawn) && MatchesAvatar(avatarPawn, pawn);
        }

        public static void PrepareTargeterForAvatar(Targeter targeter, Thing explicitCaster = null, bool resetNeedsStop = false)
        {
            if (targeter == null)
                return;

            // Command_PawnAbility.BeginTargetingWithVerb and the 5-arg Targeter.BeginTargeting overload
            // leave targetingSourceAdditionalPawns == null while setting targetingSource != null, which
            // throws NullReferenceException inside RimWorld 1.7 Targeter.ConfirmStillValid().
            if (targeter.targetingSource != null && targeter.targetingSourceAdditionalPawns == null)
                targeter.targetingSourceAdditionalPawns = new List<Pawn>();

            if (resetNeedsStop && TargeterNeedsStopTargetingField != null)
                TargeterNeedsStopTargetingField(targeter) = false;

            if (!TryGetActiveAvatarPawn(out Pawn avatarPawn))
                return;

            Pawn targeterCaster = AbilityTargeting.TargeterCasterField != null
                ? AbilityTargeting.TargeterCasterField(targeter)
                : null;
            Thing sourceCaster = explicitCaster ?? targeter.targetingSource?.Caster ?? targeterCaster;
            bool forAvatar = sourceCaster != null
                ? MatchesAvatar(avatarPawn, sourceCaster)
                : targeter.IsTargeting;

            if (forAvatar)
            {
                if (TargeterRequiresCastedSelectedField != null)
                    TargeterRequiresCastedSelectedField(targeter) = false;
                if (TargeterAllowNonSelectedField != null)
                    TargeterAllowNonSelectedField(targeter) = true;
            }
        }

        internal static void ResetNonSelectedFlag(Targeter targeter)
        {
            if (targeter != null && TargeterAllowNonSelectedField != null)
                TargeterAllowNonSelectedField(targeter) = false;
        }

        internal static void ConfirmAbilityVerbValidForAvatar(Targeter targeter, Verb_UseAbility verb, Pawn caster)
        {
            if (targeter == null || verb == null)
                return;

            if (caster != null)
            {
                if (caster.MapHeld != Find.CurrentMap
                    || caster.Destroyed
                    || caster.Dead
                    || caster.Downed
                    || caster.Faction?.IsPlayer != true)
                {
                    targeter.StopTargeting();
                    return;
                }
            }

            Thing verbCaster = verb.Caster;
            if (verbCaster == null
                || verbCaster.MapHeld != Find.CurrentMap
                || verbCaster.Destroyed
                || (verbCaster is Pawn cp && (cp.Dead || cp.Downed))
                || (verb.GetVerb != null && !verb.GetVerb.Available()))
            {
                targeter.StopTargeting();
                return;
            }

            Selector selector = SafeSelector;
            if (targeter.targetingSourceAdditionalPawns != null && selector != null)
            {
                for (int i = 0; i < targeter.targetingSourceAdditionalPawns.Count; i++)
                {
                    Pawn extra = targeter.targetingSourceAdditionalPawns[i];
                    if (extra == null || extra.Destroyed || (!selector.IsSelected(extra) && !MatchesActiveAvatar(extra)))
                    {
                        targeter.StopTargeting();
                        break;
                    }
                }
            }
        }

        public static bool IsPawnPerformingRWoMAbilityCast(Pawn pawn)
        {
            if (pawn == null)
                return false;

            Job curJob = pawn.CurJob;
            if (curJob != null)
            {
                if (AutoCast.TM_AutocastCombat.IsAbilityJob(curJob))
                    return true;
                if (TorannMagicDefOf.JobDriver_GotoAndCast != null && curJob.def == TorannMagicDefOf.JobDriver_GotoAndCast)
                    return true;
                if (curJob.verbToUse is Verb_UseAbility)
                    return true;
            }

            if (pawn.stances?.curStance is Stance_Warmup warmup && warmup.verb is Verb_UseAbility)
                return true;

            return false;
        }

        internal static void AvatarIsAbilityCastJobPostfix(Pawn ___pawn, ref bool __result)
        {
            if (!__result && IsPawnPerformingRWoMAbilityCast(___pawn))
                __result = true;
        }
    }

    [HarmonyPatch(typeof(Command_PawnAbility), nameof(Command_PawnAbility.BeginTargetingWithVerb))]
    internal static class CommandPawnAbility_PerspectiveShiftTargeterPatch
    {
        public static void Postfix(Verb_UseAbility verbToAdd, Pawn caster)
        {
            Targeter targeter = PerspectiveShiftCompat.SafeTargeter;
            if (targeter == null)
                return;
            PerspectiveShiftCompat.PrepareTargeterForAvatar(
                targeter,
                (Thing)caster ?? verbToAdd?.Caster,
                resetNeedsStop: true);
        }
    }

    [HarmonyPatch(typeof(Targeter), "ConfirmStillValid")]
    internal static class Targeter_ConfirmStillValid_PerspectiveShiftPatch
    {
        [HarmonyPriority(Priority.First)]
        [HarmonyBefore("jecstools.jecrell.abilityuser")]
        public static bool Prefix(Targeter __instance, Pawn ___caster)
        {
            if (__instance == null)
                return true;

            PerspectiveShiftCompat.PrepareTargeterForAvatar(__instance, ___caster);

            if (__instance.targetingSource is Verb_UseAbility verb
                && (PerspectiveShiftCompat.MatchesActiveAvatar(___caster)
                    || PerspectiveShiftCompat.MatchesActiveAvatar(verb.Caster)))
            {
                PerspectiveShiftCompat.ConfirmAbilityVerbValidForAvatar(__instance, verb, ___caster);
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(Targeter), nameof(Targeter.StopTargeting))]
    internal static class Targeter_StopTargeting_PerspectiveShiftCleanupPatch
    {
        public static void Postfix(Targeter __instance)
        {
            PerspectiveShiftCompat.ResetNonSelectedFlag(__instance);
        }
    }

    [StaticConstructorOnStartup]
    internal static class PerspectiveShiftStartupPatch
    {
        static PerspectiveShiftStartupPatch()
        {
            try
            {
                MethodInfo method = AccessTools.Method("PerspectiveShift.Avatar:IsAbilityCastJob");
                if (method != null)
                {
                    var harmony = new Harmony("rimworld.torann.tmagic.perspectiveshift");
                    harmony.Patch(
                        method,
                        postfix: new HarmonyMethod(typeof(PerspectiveShiftCompat), nameof(PerspectiveShiftCompat.AvatarIsAbilityCastJobPostfix)));
                }
            }
            catch (Exception ex)
            {
                TM_Log.Warning("Compatibility", "Optional Perspective Shift compatibility hook skipped: " + ex.Message);
            }
        }
    }
}
