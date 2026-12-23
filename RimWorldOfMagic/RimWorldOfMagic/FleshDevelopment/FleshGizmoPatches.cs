using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.FleshDevelopment
{
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class FleshGizmoPatches
    {
        public static void Postfix(Pawn __instance, ref IEnumerable<Gizmo> __result)
        {
            __result = Append(__instance, __result);
        }

        private static IEnumerable<Gizmo> Append(Pawn pawn, IEnumerable<Gizmo> original)
        {
            var compMagic = (pawn != null && pawn.Faction?.IsPlayer == true && !pawn.Dead) ? pawn.GetCompAbilityUserMagic() : null;
            bool isUndeadOwner = compMagic != null && compMagic.IsMagicUser && FleshRepository.HasAnyAliveOwnedConstruct(pawn);
            string ownerSummary = isUndeadOwner ? FleshPresentation.OwnerUndeadSummary(pawn) : null;
            string dismissLabel = isUndeadOwner && TorannMagicDefOf.TM_DismissUndead != null ? TorannMagicDefOf.TM_DismissUndead.label : null;
            string dismissBaseDesc = isUndeadOwner && TorannMagicDefOf.TM_DismissUndead != null ? (TorannMagicDefOf.TM_DismissUndead.description ?? string.Empty) : null;

            foreach (var gizmo in original)
            {
                if (isUndeadOwner && !string.IsNullOrEmpty(ownerSummary) && gizmo is Command cmd
                    && !string.IsNullOrEmpty(dismissLabel) && cmd.defaultLabel == dismissLabel)
                {
                    // Command_PawnAbility is cached on PawnAbility across frames; replace from canonical base
                    // description instead of appending so changing mana regen never duplicates or flickers sections.
                    cmd.defaultDesc = string.IsNullOrEmpty(dismissBaseDesc)
                        ? ownerSummary
                        : (dismissBaseDesc + "\n\n" + ownerSummary);
                }
                yield return gizmo;
            }
            if (pawn == null || pawn.Faction?.IsPlayer != true || pawn.Dead) yield break;
            if (FleshPresentation.Eligible(pawn)) {
                yield return new Gizmo_FleshThirst(pawn);
                foreach (var skill in FleshPresentation.ActiveSkills(pawn)) {
                    var command = new Command_Action {
                        defaultLabel = FleshPresentation.SkillLabel(skill), defaultDesc = ("TM_Flesh_" + skill + "Desc").Translate(),
                        icon = Icon(FleshPresentation.ActiveIcon(skill)), action = () => FleshPresentation.Activate(pawn, skill)
                    };
                    string rejection = FleshActions.Rejection(pawn, skill);
                    if (rejection != null) command.Disable(rejection.Translate());
                    yield return command;
                    if (skill == FleshSkill.Devour)
                    {
                        var progress = FleshRepository.TryGet(pawn);
                        yield return new Command_Toggle
                        {
                            defaultLabel = "TM_Flesh_AutoDevour".Translate(),
                            defaultDesc = "TM_Flesh_AutoDevourDesc".Translate(),
                            icon = command.icon,
                            isActive = () => progress.AutoDevour,
                            toggleAction = () => FleshActions.SetAutoDevour(pawn, !progress.AutoDevour),
                            activateIfAmbiguous = false
                        };
                        yield return new Command_Toggle
                        {
                            defaultLabel = "TM_Flesh_ProtectValuable".Translate(),
                            defaultDesc = "TM_Flesh_ProtectValuableDesc".Translate(),
                            icon = Icon("04-harden-skin"),
                            isActive = () => progress.ProtectValuableCorpses,
                            toggleAction = () => FleshActions.SetProtectValuable(pawn, !progress.ProtectValuableCorpses),
                            activateIfAmbiguous = false
                        };
                        if (pawn.RaceProps.Humanlike && pawn.equipment != null)
                        {
                            yield return new Command_Toggle
                            {
                                defaultLabel = "TM_Flesh_AutoEquip".Translate(),
                                defaultDesc = "TM_Flesh_AutoEquipDesc".Translate(),
                                icon = Icon("07-mighty-flesh"),
                                isActive = () => progress.AutoEquip,
                                toggleAction = () => FleshActions.SetAutoEquip(pawn, !progress.AutoEquip),
                                activateIfAmbiguous = false
                            };
                        }
                    }
                }
            }
            if (FleshPresentation.ShowOnBar(pawn))
                yield return new Command_Action {
                    defaultLabel = "TM_Flesh_Title".Translate(), defaultDesc = "TM_Flesh_Open".Translate(),
                    icon = Icon("10-flesh-grimoire"), action = () => FleshPresentation.Open(pawn)
                };
            if (isUndeadOwner)
            {
                var ownedList = Hud.Window_NecroUndead.GetOwnedUndead(pawn);
                string summarySuffix = string.IsNullOrEmpty(ownerSummary) ? string.Empty : ("\n\n" + ownerSummary);
                Texture2D undeadIcon = NecroUndeadIcon();
                yield return new Command_Action
                {
                    defaultLabel = "TM_NecroUndeadTab".Translate(ownedList.Count),
                    defaultDesc = "TM_NecroUndeadTabDesc".Translate() + summarySuffix,
                    icon = undeadIcon,
                    action = () => Find.WindowStack?.Add(new Hud.Window_NecroUndead(pawn))
                };
                yield return new Command_Toggle
                {
                    defaultLabel = "TM_Flesh_OwnerAutoDevour".Translate(),
                    defaultDesc = "TM_Flesh_OwnerAutoDevourDesc".Translate() + summarySuffix,
                    icon = Icon("01-devour-flesh"),
                    isActive = () => FleshActions.AnyOwnedAutoDevour(pawn),
                    toggleAction = () => FleshActions.SetAllAutoDevour(pawn, !FleshActions.AnyOwnedAutoDevour(pawn)),
                    activateIfAmbiguous = false
                };
                yield return new Command_Toggle
                {
                    defaultLabel = "TM_Flesh_ProtectValuable".Translate(),
                    defaultDesc = "TM_Flesh_ProtectValuableDesc".Translate() + summarySuffix,
                    icon = Icon("04-harden-skin"),
                    isActive = () => FleshActions.AnyOwnedProtectValuable(pawn),
                    toggleAction = () => FleshActions.SetAllProtectValuable(pawn, !FleshActions.AnyOwnedProtectValuable(pawn)),
                    activateIfAmbiguous = false
                };
                var stopCmd = new Command_Action
                {
                    defaultLabel = "TM_Flesh_StopAll".Translate(),
                    defaultDesc = "TM_Flesh_StopAllDesc".Translate() + summarySuffix,
                    icon = Icon("11-stop-feast"),
                    action = () => FleshActions.StopAll(pawn)
                };
                if (!FleshActions.HasActiveOwnedFeastOrDevour(pawn))
                    stopCmd.Disable("TM_Flesh_NoActiveFeast".Translate());
                yield return stopCmd;
            }
        }

        private static readonly Dictionary<string, Texture2D> IconCache = new Dictionary<string, Texture2D>(System.StringComparer.Ordinal);

        internal static void ClearIconCache() => IconCache.Clear();

        internal static Texture2D NecroUndeadIcon()
        {
            const string cacheKey = "UI/TM_NecroUndead";
            if (!IconCache.TryGetValue(cacheKey, out Texture2D tex) || tex == null)
            {
                if (UnityData.IsInMainThread)
                {
                    tex = ContentFinder<Texture2D>.Get(cacheKey, false);
                }
                if (tex == null)
                {
                    return Icon("01-devour-flesh");
                }
                IconCache[cacheKey] = tex;
            }
            return tex;
        }

        internal static Texture2D Icon(string name)
        {
            if (!IconCache.TryGetValue(name, out Texture2D tex) || tex == null)
            {
                tex = TMAbilityIconTheme.GetUiTexture("UI/FleshDevelopment/" + name, true);
                IconCache[name] = tex;
            }
            return tex;
        }
    }
}
