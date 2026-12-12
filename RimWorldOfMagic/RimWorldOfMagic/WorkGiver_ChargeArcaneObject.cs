using System;
using Verse;
using Verse.AI;
using RimWorld;
using System.Collections.Generic;
using System.Linq;


namespace TorannMagic
{
    public class WorkGiver_ChargeArcaneObject : WorkGiver_Scanner
    {
        public override PathEndMode PathEndMode
        {
            get
            {
                return PathEndMode.InteractionCell;
            }
        }

        public override Danger MaxPathDanger(Pawn pawn)
        {
            return Danger.Deadly;
        }

        public override bool ShouldSkip(Pawn pawn, bool forced = false)
        {
            if (pawn?.Map == null || pawn.Drafted || pawn.Downed)
                return true;
            CompAbilityUserMagic comp = pawn.GetCompAbilityUserMagic();
            if (comp?.Mana == null || comp.Mana.CurLevelPercentage < .7f)
                return true;
            bool freeSpirit = ClassProgression.SpiritRebirthEnergy.CanCast(pawn);
            return !(freeSpirit || (!TM_Calc.IsSpirit(pawn) && comp.IsMagicUser));
        }

        public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn)
        {
            List<Building> buildings = pawn.Map.listerBuildings.allBuildingsColonist;
            for (int i = 0; i < buildings.Count; i++)
            {
                Building b = buildings[i];
                ThingDef d = b.def;
                if (d == TorannMagicDefOf.TM_Portal || d == TorannMagicDefOf.TM_ArcaneCapacitor || d == TorannMagicDefOf.TM_DimensionalManaPocket)
                {
                    yield return b;
                }
            }
        }

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            Building_TMPortal portal = t as Building_TMPortal;
            Building_TMArcaneCapacitor arcaneCapacitor = t as Building_TMArcaneCapacitor;
            Building_TM_DMP dmp = t as Building_TM_DMP;
            CompAbilityUserMagic comp = pawn.GetCompAbilityUserMagic();
            bool freeSpirit = ClassProgression.SpiritRebirthEnergy.CanCast(pawn);
            if (comp?.Mana != null && (freeSpirit || !TM_Calc.IsSpirit(pawn) && comp.IsMagicUser))
            {
                if (comp != null && portal != null && comp.Mana.CurLevelPercentage >= .7f && portal.IsPaired && portal.ArcaneEnergyCur < .7f)
                {
                    if (pawn != null && pawn.RaceProps.Humanlike && pawn.workSettings.WorkIsActive(TorannMagicDefOf.TM_Magic) && pawn.health.capacities.GetLevel(TorannMagicDefOf.MagicManipulation) > 0 && pawn.IsColonist && pawn.Awake() && !pawn.Drafted && !pawn.Downed && pawn.CanReserveAndReach(portal, PathEndMode.InteractionCell, Danger.Some))
                    {
                        return true;
                    }
                }
                if (comp != null && arcaneCapacitor != null && comp.Mana.CurLevelPercentage >= .9f && arcaneCapacitor.ArcaneEnergyCur < arcaneCapacitor.TargetArcaneEnergyPct && arcaneCapacitor.CapacitorIsOn)
                {
                    if (pawn != null && pawn.RaceProps.Humanlike && pawn.workSettings.WorkIsActive(TorannMagicDefOf.TM_Magic) && pawn.health.capacities.GetLevel(TorannMagicDefOf.MagicManipulation) > 0 && pawn.IsColonist && pawn.Awake() && !pawn.Drafted && !pawn.Downed && pawn.CanReserveAndReach(arcaneCapacitor, PathEndMode.InteractionCell, Danger.Some))
                    {
                        return true;
                    }
                }
                if (comp != null && dmp != null && comp.Mana.CurLevelPercentage >= .9f && dmp.ArcaneEnergyCur < dmp.TargetArcaneEnergyPct && dmp.IsOn)
                {
                    if (pawn != null && pawn.RaceProps.Humanlike && pawn.workSettings.WorkIsActive(TorannMagicDefOf.TM_Magic) && pawn.health.capacities.GetLevel(TorannMagicDefOf.MagicManipulation) > 0 && pawn.IsColonist && pawn.Awake() && !pawn.Drafted && !pawn.Downed && pawn.CanReserveAndReach(dmp, PathEndMode.InteractionCell, Danger.Some))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            return new Job(TorannMagicDefOf.ChargePortal, t);        
        }
    }
}
