using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace TorannMagic.Golems.Extended
{
    // On a TM_GolemUpgradeDef: only one upgrade of the same group can be installed on a golem
    public class GolemUpgradeGroupExtension : DefModExtension
    {
        public string group;
    }

    // On a bill at a golem workstation: offered only while the golem has this upgrade
    public class GolemUpgradeNeededExtension : DefModExtension
    {
        public string upgrade;
    }

    // On a bill at a golem workstation: takes this upgrade off the golem again
    public class GolemUpgradeRemoveExtension : DefModExtension
    {
        public string upgrade;
        public string message;
    }

    public static class GolemUpgradeGroup
    {
        private static TM_GolemUpgrade OnGolem(List<TM_GolemUpgrade> ups, string defName)
        {
            for (int i = 0; i < ups.Count; i++)
                if (ups[i]?.golemUpgradeDef?.defName == defName) return ups[i];
            return null;
        }

        private static bool NeedsMissingUpgrade(List<TM_GolemUpgrade> ups, RecipeDef recipe)
        {
            string needed = recipe.GetModExtension<GolemUpgradeNeededExtension>()?.upgrade;
            return needed != null && (OnGolem(ups, needed)?.currentLevel ?? 0) <= 0;
        }

        // A queued bill whose upgrade is gone does not start
        public static bool NeedsMissingUpgrade(Bill bill)
        {
            if (bill?.recipe == null || !bill.recipe.HasModExtension<GolemUpgradeNeededExtension>()) return false;
            List<TM_GolemUpgrade> ups = (bill.billStack?.billGiver as Building_TMGolemBase)?.Upgrades;
            return ups != null && NeedsMissingUpgrade(ups, bill.recipe);
        }

        // True when the finished bill took an upgrade off
        public static bool TryRemove(Building_TMGolemBase station, RecipeDef recipe)
        {
            GolemUpgradeRemoveExtension ext = recipe?.GetModExtension<GolemUpgradeRemoveExtension>();
            if (ext == null) return false;
            TM_GolemUpgrade up = OnGolem(station.Upgrades, ext.upgrade);
            if (up != null) up.currentLevel = 0;
            if (ext.message != null) Messages.Message(ext.message.Translate(), station, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        private static string GroupOf(TM_GolemUpgrade u) => u?.golemUpgradeDef?.GetModExtension<GolemUpgradeGroupExtension>()?.group;

        // True when another upgrade of this recipe's group is already installed, or the upgrade it needs is not
        public static bool Blocked(List<TM_GolemUpgrade> ups, RecipeDef recipe)
        {
            try
            {
                if (ups == null || recipe == null) return false;
                if (NeedsMissingUpgrade(ups, recipe)) return true;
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
