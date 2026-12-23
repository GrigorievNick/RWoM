using System;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.AetherFlow
{
    /// <summary>
    /// Vanilla Designator_Dropdown.GetDesignatorSelectAction calls Find.DesignatorManager.Select(des)
    /// directly without invoking des.ProcessInput(ev), which skips the material (stuff) picker FloatMenu
    /// for stuffable buildings grouped in a dropdown (such as TM_AetherConductingWall, TM_AetherBlockingWall,
    /// TM_AetherFilteringWall, and their matching doors).
    ///
    /// Scoped strictly to RWoM dropdown entries (TM_DD_*) that are MadeFromStuff.
    /// </summary>
    [HarmonyPatch(typeof(Designator_Dropdown), "GetDesignatorSelectAction")]
    internal static class DesignatorDropdownStuffPatch
    {
        internal static bool ShouldOpenStuffPicker(Designator des)
        {
            if (des is not Designator_Build build)
                return false;

            if (build.PlacingDef is not ThingDef td || !td.MadeFromStuff)
                return false;

            string ddName = td.designatorDropdown?.defName;
            return !string.IsNullOrEmpty(ddName) && ddName.StartsWith("TM_DD_", StringComparison.Ordinal);
        }

        static bool Prefix(Designator_Dropdown __instance, Event ev, Designator des, ref Action __result)
        {
            if (!ShouldOpenStuffPicker(des))
                return true;

            Designator_Dropdown capturedDropdown = __instance;
            Event capturedEvent = ev;
            Designator capturedDes = des;
            __result = () =>
            {
                capturedDropdown.SetActiveDesignator(capturedDes, explicitySet: true);
                capturedDes.ProcessInput(capturedEvent);
            };
            return false;
        }
    }
}
