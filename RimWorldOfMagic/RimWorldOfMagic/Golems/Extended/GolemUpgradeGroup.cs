using System;
using System.Collections.Generic;
using Verse;

namespace TorannMagic.Golems.Extended
{
    // On a TM_GolemUpgradeDef: only one upgrade of the same group can be installed on a golem
    public class GolemUpgradeGroupExtension : DefModExtension
    {
        public string group;
    }

    public static class GolemUpgradeGroup
    {
        private static string GroupOf(TM_GolemUpgrade u) => u?.golemUpgradeDef?.GetModExtension<GolemUpgradeGroupExtension>()?.group;

        // True when another upgrade of this recipe's group is already installed
        public static bool Blocked(List<TM_GolemUpgrade> ups, RecipeDef recipe)
        {
            try
            {
                if (ups == null || recipe == null) return false;
                TM_GolemUpgrade target = null;
                foreach (TM_GolemUpgrade u in ups)
                    if (u?.golemUpgradeDef?.recipe == recipe) { target = u; break; }
                string group = GroupOf(target);
                if (group == null) return false;
                foreach (TM_GolemUpgrade u in ups)
                    if (u != target && u != null && u.currentLevel > 0 && GroupOf(u) == group) return true;
                return false;
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("upgrade-group", "Golem upgrade group check failed; upgrades are not limited.", e);
                return false;
            }
        }

        // Postfix on RecipeDef.AvailableNow: hides a blocked upgrade bill on the selected golem workstation
        public static void AvailableNow_Postfix(RecipeDef __instance, ref bool __result)
        {
            if (!__result || Current.Game == null) return;
            try
            {
                if (Find.Selector?.SingleSelectedThing is Building_TMGolemBase ws && Blocked(ws.Upgrades, __instance))
                    __result = false;
            }
            catch (Exception e) { GolemLog.ErrorOnce("upgrade-group-bills", "Golem upgrade group check (bill list) failed.", e); }
        }
    }
}
