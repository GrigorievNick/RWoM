using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace TorannMagic.ClassProgression
{
    internal static class SpiritWorkContext
    {
        internal readonly struct Work
        {
            internal readonly Pawn Pawn;
            internal readonly string Name;
            internal readonly WorkTypeDef Type;
            internal readonly int Rank;

            internal Work(Pawn pawn, string name, WorkTypeDef type, int rank)
            {
                Pawn = pawn;
                Name = name;
                Type = type;
                Rank = rank;
            }
        }

        [ThreadStatic] internal static Work Current;

        internal static Work Enter(Pawn pawn, string name, WorkTypeDef type, int group)
        {
            var previous = Current;
            Current = group >= 0 && SpiritRebirthActionPolicy.Marked(pawn) && SpiritRebirthFormPolicy.IsSpawnedEthereal(pawn)
                ? new Work(pawn, name, type, SpiritProgression.Rank(pawn, group)) : default;
            return previous;
        }

        internal static IEnumerable<MethodBase> GiverMethods(bool returnsJob)
        {
            foreach (var type in typeof(WorkGiver).AllSubclasses().Prepend(typeof(WorkGiver)))
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (method.IsAbstract || method.ContainsGenericParameters || (method.ReturnType == typeof(Job)) != returnsJob) continue;
                if (method.Name is not ("ShouldSkip" or "HasJobOnThing" or "HasJobOnCell" or "JobOnThing" or "JobOnCell" or "NonScanJob")) continue;
                var parameters = method.GetParameters();
                if (parameters.Length > 0 && parameters[0].ParameterType == typeof(Pawn)) yield return method;
            }
        }

        internal static Work EnterGiver(Pawn pawn, WorkGiver giver)
        {
            if (!SpiritRebirthActionPolicy.Marked(pawn) || !SpiritRebirthFormPolicy.IsSpawnedEthereal(pawn))
            {
                var previous = Current;
                Current = default;
                return previous;
            }
            var workType = giver.def?.workType;
            return Enter(pawn, workType?.defName, workType, SpiritProgression.WorkBranch(workType));
        }
    }

    [HarmonyPatch(typeof(WidgetsWork), nameof(WidgetsWork.TipForPawnWorker))]
    internal static class SpiritWorkTooltipPatch
    {
        static void Prefix(Pawn p, WorkTypeDef wDef, out SpiritWorkContext.Work __state)
            => __state = SpiritWorkContext.Enter(p, wDef.defName, wDef, SpiritProgression.WorkBranch(wDef));

        static void Finalizer(SpiritWorkContext.Work __state) => SpiritWorkContext.Current = __state;
    }

    [HarmonyPatch]
    internal static class SpiritWorkGiverCheckPatch
    {
        static IEnumerable<MethodBase> TargetMethods() => SpiritWorkContext.GiverMethods(false);
        static void Prefix(WorkGiver __instance, Pawn __0, out SpiritWorkContext.Work __state)
            => __state = SpiritWorkContext.EnterGiver(__0, __instance);
        static void Finalizer(SpiritWorkContext.Work __state) => SpiritWorkContext.Current = __state;
    }

    [HarmonyPatch]
    internal static class SpiritWorkGiverJobPatch
    {
        static IEnumerable<MethodBase> TargetMethods() => SpiritWorkContext.GiverMethods(true);
        static void Prefix(WorkGiver __instance, Pawn __0, out SpiritWorkContext.Work __state)
            => __state = SpiritWorkContext.EnterGiver(__0, __instance);
        static void Postfix(WorkGiver __instance, Job __result)
        {
            if (__result != null && SpiritWorkContext.Current.Pawn != null)
                __result.workGiverDef ??= __instance.def;
        }
        static void Finalizer(SpiritWorkContext.Work __state) => SpiritWorkContext.Current = __state;
    }

    [HarmonyPatch]
    internal static class SpiritWorkDriverPatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(JobDriver), nameof(JobDriver.DriverTick));
            yield return AccessTools.Method(typeof(JobDriver), nameof(JobDriver.DriverTickInterval));
            yield return AccessTools.Method(typeof(JobDriver), "TryActuallyStartNextToil");
        }

        static void Prefix(JobDriver __instance, out SpiritWorkContext.Work __state)
        {
            var pawn = __instance.pawn;
            if (!SpiritRebirthActionPolicy.Marked(pawn) || !SpiritRebirthFormPolicy.IsSpawnedEthereal(pawn))
            {
                __state = SpiritWorkContext.Current;
                SpiritWorkContext.Current = default;
                return;
            }
            var job = __instance.job;
            __state = SpiritWorkContext.Enter(pawn, SpiritProgression.WorkName(job),
                job?.workGiverDef?.workType, SpiritProgression.Branch(job));
        }
        static void Finalizer(SpiritWorkContext.Work __state) => SpiritWorkContext.Current = __state;
    }

    [HarmonyPatch(typeof(SkillRecord), nameof(SkillRecord.GetLevel))]
    internal static class SpiritWorkSkillPatch
    {
        static void Postfix(SkillRecord __instance, ref int __result)
        {
            var work = SpiritWorkContext.Current;
            if (work.Pawn != null && work.Pawn == __instance.Pawn)
                __result = SpiritProgression.EffectiveLevel(__result, SpiritProgression.WasAvailable(work.Name), work.Rank);
        }
    }

    [HarmonyPatch(typeof(StatExtension), nameof(StatExtension.GetStatValue), new[] { typeof(Thing), typeof(StatDef), typeof(bool), typeof(int) })]
    internal static class SpiritWorkSpeedPatch
    {
        static void Prefix(Thing thing, ref int cacheStaleAfterTicks)
        {
            if (SpiritWorkContext.Current.Pawn == thing && thing != null) cacheStaleAfterTicks = -1;
        }

        static void Postfix(Thing thing, StatDef stat, ref float __result)
        {
            var work = SpiritWorkContext.Current;
            if (work.Pawn == null || thing != work.Pawn) return;
            if (stat == StatDefOf.CarryingCapacity && work.Name is "Hauling" or "Construction")
                __result *= .5f + work.Rank / 6f;
            if (stat?.defName != "WorkSpeedGlobal") return;
            if (SpiritProgression.WasAvailable(work.Name))
                __result *= 1f + .1f * work.Rank;
            else if (work.Name is "Hauling" or "Cleaning" || work.Type?.relevantSkills is { Count: 0 })
                __result *= .5f + work.Rank / 6f;
        }
    }
}
