using System;
using AbilityUser;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace TorannMagic.Compatibility
{
    public static class AbilityTiming
    {
        [ThreadStatic] private static Verb scaledWarmupVerb;
        [ThreadStatic] private static int castStartDepth;

        public static float SafeMultiplier(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 1f : Mathf.Clamp(value, .1f, 5f);
        public static float WarmupMultiplier => SafeMultiplier(ModOptions.Settings.Instance?.abilityWarmupMultiplier ?? 1f);
        public static float CooldownMultiplier => SafeMultiplier(ModOptions.Settings.Instance?.abilityCooldownMultiplier ?? 1f);
        public static float WarmupFor(Verb verb) => verb is Verb_UseAbility ability && ability.Ability?.Def is TMAbilityDef def ? WarmupMultiplier * ClassProgression.FiniteSkillEffects.Warmup(ability.Ability.Pawn, def.defName) : 1f;
        public static int Cooldown(int ticks) => Mathf.RoundToInt(ticks * CooldownMultiplier);

        public static int MaxCastingTicks(PawnAbility ability)
        {
            if (ability?.Def?.MainVerb == null) return 0;
            int raw = (int)(ability.Def.MainVerb.SecondsToRecharge * GenTicks.TicksPerRealSecond);
            return ability.Def is TMAbilityDef ? Cooldown(raw) : raw;
        }

        internal static int ActiveWarmupDuration(Pawn caster, Verb verb, int fallback)
            => caster?.stances?.curStance is Stance_Warmup actual && ReferenceEquals(actual.verb, verb)
                ? actual.ticksLeft
                : ClassProgression.InfiniteAbilityPreparation.Duration(caster, verb, fallback);

        internal static void EnterCastStart()
        {
            if (castStartDepth == 0) scaledWarmupVerb = null;
            castStartDepth++;
        }

        internal static void ExitCastStart()
        {
            if (castStartDepth > 0) castStartDepth--;
            if (castStartDepth == 0) scaledWarmupVerb = null;
        }

        internal static void RecordWarmupGetterScaled(Verb verb)
        {
            if (castStartDepth > 0) scaledWarmupVerb = verb;
        }

        internal static bool ConsumeWarmupGetterScaled(Verb verb)
        {
            if (castStartDepth <= 0 || !ReferenceEquals(scaledWarmupVerb, verb)) return false;
            scaledWarmupVerb = null;
            return true;
        }
    }

    [HarmonyPatch(typeof(PawnAbility), nameof(PawnAbility.MaxCastingTicks), MethodType.Getter)]
    public static class AbilityCooldownSettingPatch
    {
        public static void Postfix(PawnAbility __instance, ref int __result)
        {
            if (__instance.Def is TMAbilityDef) __result = AbilityTiming.Cooldown(__result);
        }
    }

    [HarmonyPatch(typeof(Verb), nameof(Verb.WarmupTime), MethodType.Getter)]
    public static class AbilityWarmupSettingPatch
    {
        public static void Postfix(Verb __instance, ref float __result)
        {
            if (__instance is Verb_UseAbility ability && ability.Ability?.Def is TMAbilityDef)
            {
                __result *= AbilityTiming.WarmupFor(__instance);
                AbilityTiming.RecordWarmupGetterScaled(__instance);
            }
        }
    }

    [HarmonyPatch(typeof(Verb), nameof(Verb.TryStartCastOn), new[] {
        typeof(LocalTargetInfo), typeof(LocalTargetInfo), typeof(bool), typeof(bool), typeof(bool), typeof(bool)
    })]
    public static class AbilityWarmupTryStartCastPatch
    {
        public static void Prefix() => AbilityTiming.EnterCastStart();
        public static void Finalizer() => AbilityTiming.ExitCastStart();
    }

    [HarmonyPatch(typeof(Verb_UseAbility), nameof(Verb_UseAbility.PreCastShotCheck))]
    public static class AbilityWarmupPreCastShotCheckPatch
    {
        public static void Prefix() => AbilityTiming.EnterCastStart();
        public static void Finalizer() => AbilityTiming.ExitCastStart();
    }

    [HarmonyPatch(typeof(Pawn_StanceTracker), nameof(Pawn_StanceTracker.SetStance))]
    public static class AbilityWarmupSetStancePatch
    {
        [HarmonyPriority(Priority.High)]
        public static void Prefix(Stance newStance)
        {
            if (newStance is Stance_Warmup stance
                && stance.verb is Verb_UseAbility ability
                && ability.Ability?.Def is TMAbilityDef)
            {
                if (AbilityTiming.ConsumeWarmupGetterScaled(ability)) return;
                if (stance.ticksLeft <= 0) return;
                float factor = AbilityTiming.WarmupFor(ability);
                if (Mathf.Approximately(factor, 1f)) return;
                stance.ticksLeft = Mathf.Max(1, Mathf.RoundToInt(stance.ticksLeft * factor));
            }
        }
    }
}
