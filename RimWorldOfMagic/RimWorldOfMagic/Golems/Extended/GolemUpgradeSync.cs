using System;
using System.Collections.Generic;
using TorannMagic.Golems;
using TorannMagic.TMDefs;
using Verse;

namespace TorannMagic.Golems.Extended
{
    // Golems save their upgrade list, so upgrades added to the def later never reach them. Add missing ones on load.
    public static class GolemUpgradeSync
    {
        public static void AddMissingUpgrades(TM_Golem golem)
        {
            if (Scribe.mode != LoadSaveMode.PostLoadInit) return;
            try
            {
                TM_GolemDef def = golem?.golemDef;
                if (def?.upgrades == null) return;
                if (golem.upgrades == null) golem.upgrades = new List<TM_GolemUpgrade>();
                foreach (TM_GolemUpgradeDef ud in def.upgrades)
                {
                    if (ud == null) continue;
                    bool have = false;
                    for (int i = 0; i < golem.upgrades.Count; i++)
                        if (golem.upgrades[i]?.golemUpgradeDef == ud) { have = true; break; }
                    if (!have) golem.upgrades.Add(new TM_GolemUpgrade(ud));
                }
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("golem-upgrade-sync", "Adding new upgrades to an older golem failed; it keeps its old list.", e);
            }
        }
    }
}
