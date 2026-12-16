using System;
using TorannMagic;
using TorannMagic.Golems;
using Verse;

namespace TorannMagic.Golems.Extended
{
    // RoM never saves remainDormantWhenUpgrading nor copies it to the woken golem, so it resets to ON.
    public static class GolemUpgradeFlag
    {
        private const string SaveKey = "remainDormantWhenUpgrading";

        // Called from CompGolem.PostExposeData
        public static void Expose(CompGolem __instance)
        {
            try
            {
                if (__instance == null) return;
                bool value = __instance.remainDormantWhenUpgrading;
                Scribe_Values.Look(ref value, SaveKey, true);
                __instance.remainDormantWhenUpgrading = value;
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("upgrade-flag-save", "Saving 'remain dormant when upgrading' failed; it resets as in RoM.", e);
            }
        }

        // Called from Building_TMGolemBase.SpawnGolem: the woken golem gets the workstation's setting
        public static void CopyToWokenGolem(Building_TMGolemBase __instance, TMPawnSummoned __result)
        {
            try
            {
                CompGolem from = __instance?.GolemComp;
                CompGolem to = (__result as Verse.Pawn)?.TryGetComp<CompGolem>();
                if (from != null && to != null) to.remainDormantWhenUpgrading = from.remainDormantWhenUpgrading;
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("upgrade-flag-copy", "Copying 'remain dormant when upgrading' to the woken golem failed.", e);
            }
        }
    }
}
