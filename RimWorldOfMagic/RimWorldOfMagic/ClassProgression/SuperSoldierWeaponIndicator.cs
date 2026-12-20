using System;
using System.Text;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TorannMagic.ClassProgression
{
    // Super Soldier specialization was previously only visible deep inside the
    // weapon stat breakdown. Surface it where players actually look: a star on the
    // equipped weapon's label and one status line in the pawn inspect pane, which
    // also explains why a (modded) weapon is not receiving the bonuses.
    internal static class SuperSoldierWeaponIndicator
    {
        internal const string ActiveMarker = " \u2605";

        internal enum Status { None, Active, NotRecognized, NotRanged }

        internal static Status Evaluate(Pawn pawn, out ThingWithComps weapon, out string school, out int rank)
        {
            weapon = pawn?.equipment?.Primary;
            school = null;
            rank = 0;
            if (weapon == null) return Status.None;
            if (SuperSoldierWeaponProfile.TryGet(weapon, out school, out rank)) return Status.Active;
            // TryGet resolves the pawn's school before rejecting the weapon; a null
            // school means this pawn is simply not a Super Soldier.
            if (string.IsNullOrEmpty(school)) return Status.None;
            if (!SuperSoldierWeapons.IsRangedWeapon(weapon.def)) return Status.NotRanged;
            return Status.NotRecognized;
        }

        internal static string SchoolLabel(string school)
            => DefDatabase<TMAbilityDef>.GetNamedSilentFail(school ?? string.Empty)?.LabelCap.ToString() ?? school ?? string.Empty;

        internal static string InspectLine(Pawn pawn)
        {
            Status status = Evaluate(pawn, out ThingWithComps weapon, out string school, out int rank);
            string schoolLabel = SchoolLabel(school);
            switch (status)
            {
                case Status.Active:
                    return Tr("TM_SuperSoldierSpec_InspectActive", "Weapon specialization active: {0} rank {1} ({2})",
                        schoolLabel, rank.ToString(), weapon.LabelShortCap);
                case Status.NotRecognized:
                    return Tr("TM_SuperSoldierSpec_InspectNotRecognized", "Weapon specialization inactive: {0} is not recognized as a {1} weapon",
                        weapon.LabelShortCap, schoolLabel);
                case Status.NotRanged:
                    return Tr("TM_SuperSoldierSpec_InspectNotRanged", "Weapon specialization inactive: {0} requires a ranged weapon",
                        schoolLabel);
                default:
                    return null;
            }
        }

        private static string Tr(string key, string fallback, params NamedArgument[] args)
        {
            if (LanguageDatabase.activeLanguage != null && key.CanTranslate())
                return key.Translate(args).Resolve();
            object[] raw = new object[args.Length];
            for (int i = 0; i < args.Length; i++) raw[i] = args[i].arg;
            return string.Format(fallback, raw);
        }
    }

    [HarmonyPatch(typeof(ThingWithComps), nameof(ThingWithComps.LabelNoCount), MethodType.Getter)]
    internal static class SuperSoldierWeaponLabelPatch
    {
        private static void Postfix(Thing __instance, ref string __result)
        {
            if (__result == null || __instance is not ThingWithComps weapon) return;
            if (weapon.ParentHolder is not Pawn_EquipmentTracker tracker || tracker.Primary != weapon) return;
            try
            {
                if (SuperSoldierWeaponProfile.TryGet(weapon, out _, out _) && !__result.EndsWith(SuperSoldierWeaponIndicator.ActiveMarker, StringComparison.Ordinal))
                    __result += SuperSoldierWeaponIndicator.ActiveMarker;
            }
            catch
            {
                // Labels are read from UI code everywhere; never let a stale state break them.
            }
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetInspectString))]
    internal static class SuperSoldierWeaponInspectPatch
    {
        private static void Postfix(Pawn __instance, ref string __result)
        {
            if (__instance?.equipment?.Primary == null) return;
            string line;
            try { line = SuperSoldierWeaponIndicator.InspectLine(__instance); }
            catch { return; }
            if (string.IsNullOrEmpty(line)) return;
            __result = string.IsNullOrEmpty(__result) ? line : __result + "\n" + line;
        }
    }
}
