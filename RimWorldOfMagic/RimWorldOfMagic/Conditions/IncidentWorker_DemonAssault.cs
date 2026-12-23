using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.Conditions
{
    public class IncidentWorker_DemonAssault : IncidentWorker
    {
        public static Faction ResolveDemonFaction()
        {
            FactionDef demonDef = DefDatabase<FactionDef>.GetNamedSilentFail("TM_DemonFaction");
            if (demonDef != null)
            {
                Faction demonFaction = Find.FactionManager?.FirstFactionOfDef(demonDef);
                if (demonFaction != null) return demonFaction;
            }
            // Fallback for older saves created before TM_DemonFaction existed:
            // never drag TM_SkeletalFaction into demon raids.
            if (TorannMagicDefOf.TM_SummonedFaction != null)
            {
                Faction summoned = Find.FactionManager?.FirstFactionOfDef(TorannMagicDefOf.TM_SummonedFaction);
                if (summoned != null) return summoned;
            }
            return Find.FactionManager?.RandomEnemyFaction(true, true, true, TechLevel.Undefined);
        }

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            MagicMapComponent mmc = map?.GetComponent<MagicMapComponent>();
            bool tempAllow = mmc != null && mmc.allowAllIncidents;

            if (ModOptions.Settings.Instance.demonAssaultChallenge <= 0f && !tempAllow)
            {
                return false;
            }

            Faction faction = ResolveDemonFaction();
            if (faction == null)
            {
                return false;
            }
            if (faction.def != null && !faction.HostileTo(Faction.OfPlayer))
            {
                Faction.OfPlayer.TryAffectGoodwillWith(faction, -200, false, false, null, null);
            }
            if (faction.def != null)
            {
                TM_Action.ForceFactionDiscoveryAndRelation(faction.def);
            }

            int duration = Mathf.RoundToInt(this.def.durationDays.RandomInRange * 60000f);
            GameCondition_DemonAssault condition = (GameCondition_DemonAssault)GameConditionMaker.MakeCondition(GameConditionDef.Named("DemonAssault"), duration);
            map.gameConditionManager.RegisterCondition(condition);
            base.SendStandardLetter(parms, condition.lookTarget, "");
            return true;
        }
    }
}
