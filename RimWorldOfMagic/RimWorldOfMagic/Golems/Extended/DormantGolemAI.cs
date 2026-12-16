using System;
using TorannMagic.Golems;
using Verse;

namespace TorannMagic.Golems.Extended
{
    // The workstation ticks its contents, so a dormant golem kept running its job AI off-map
    // ("started 10 jobs in 10 ticks"). Skip only its job tracker; health still ticks.
    public static class DormantGolemAI
    {
        public static bool IsAsleepInWorkstation(Pawn p)
        {
            if (!(p is TMPawnGolem) || p.Spawned) return false;
            IThingHolder h = p.ParentHolder;
            return h is Building_TMGolemBase || (h as ThingOwner)?.Owner is Building_TMGolemBase;
        }

        public static bool JobTick_Prefix(Pawn ___pawn)
        {
            try { return !IsAsleepInWorkstation(___pawn); }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("dormant-golem-ai", "Sleeping golem AI guard failed; vanilla behaviour kept.", e);
                return true;
            }
        }
    }
}
