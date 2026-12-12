using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AbilityUser;
using Verse;
using RimWorld;
using Verse.AI;
using UnityEngine;
using TorannMagic.TMDefs;

namespace TorannMagic.Golems
{
    public class GolemAbilityWorker
    {
        public static List<TM_GolemAbilityDef> JobAbilities(Pawn p)
        {
            List<TM_GolemAbilityDef> tmpJobs = new List<TM_GolemAbilityDef>();
            tmpJobs.Clear();
            CompGolem cg = p.TryGetComp<CompGolem>();
            if(cg != null)
            {
                foreach(TM_GolemUpgrade gu in cg.Upgrades)
                {
                    if(gu.golemUpgradeDef.ability != null && gu.currentLevel > 0 && gu.golemUpgradeDef.ability.jobDef != null)
                    {
                        tmpJobs.Add(gu.golemUpgradeDef.ability);
                    }
                }
            }
            return tmpJobs;
        }

        public static IEnumerable<Thing> PotentialAvailableWorkThingsForJob(Pawn p, JobDef job)
        {
            Map map = p?.Map;
            if (map == null) return null;
            if (job == TorannMagicDefOf.JobDriver_MechaMine)
            {
                List<Thing> mineThings = new List<Thing>();
                foreach (Designation des in map.designationManager.SpawnedDesignationsOfDef(DesignationDefOf.Mine))
                {
                    IntVec3 cell = des.target.Cell;
                    if (!cell.InBounds(map) || cell.Fogged(map)) continue;
                    Thing mineable = cell.GetFirstMineable(map);
                    if (mineable != null && mineable.def.mineable && !mineable.IsForbidden(p))
                    {
                        mineThings.Add(mineable);
                    }
                }
                return mineThings;
            }
            if (job == TorannMagicDefOf.JobDriver_FleshHarvest)
            {
                List<Thing> plantThings = new List<Thing>();
                List<Thing> mapPlants = map.listerThings.ThingsInGroup(ThingRequestGroup.Plant);
                for (int i = 0; i < mapPlants.Count; i++)
                {
                    Thing t = mapPlants[i];
                    if (t?.def?.plant == null || !t.def.plant.Harvestable || t.Fogged() || t.IsForbidden(p))
                        continue;
                    if (map.designationManager.DesignationOn(t, DesignationDefOf.HarvestPlant) != null)
                    {
                        plantThings.Add(t);
                    }
                    else if (t is Plant plant && !plant.Blighted && plant.Growth >= 1 && plant.HarvestableNow && plant.DeliberatelyCultivated())
                    {
                        plantThings.Add(plant);
                    }
                }
                return plantThings;
            }
            if (job == TorannMagicDefOf.JobDriver_FleshChop)
            {
                List<Thing> chopThings = new List<Thing>();
                foreach (Designation des in map.designationManager.SpawnedDesignationsOfDef(DesignationDefOf.CutPlant))
                {
                    Thing t = des.target.Thing;
                    if (t != null && t.Spawned && t.Map == map && t.def.plant != null && !t.Fogged() && !t.IsForbidden(p))
                    {
                        chopThings.Add(t);
                    }
                }
                return chopThings;
            }
            return null;
        }

        //public static IEnumerable<LocalTargetInfo> PotentialAvailableWorkTargetForJob(Pawn p, JobDef job)
        //{            
        //    if (job == TorannMagicDefOf.JobDriver_GolemPlant)
        //    {
        //        IEnumerable<Zone_Growing> tmpTargets = from t in p.Map.zoneManager.AllZones.OfType<Zone_Growing>() //.AllZones((Zone_Growing x) => x.allowSow && x.CanAcceptSowNow() && x.PlantDefToGrow.plant.sowMinSkill <= 10)
        //                                              where (t != null && t.Map == p.Map && t.allowSow && t.CanAcceptSowNow() && t.PlantDefToGrow?.plant?.sowMinSkill <= 10)
        //                                              select t;
        //        if (tmpTargets == null) return null;
        //        if (tmpTargets.Count() <= 0) return null;
        //        List<LocalTargetInfo> targetList = new List<LocalTargetInfo>();
        //        foreach (Zone_Growing z in tmpTargets)
        //        {
        //            foreach(IntVec3 cell in z.Cells)
        //            {                        
        //                targetList.Add(cell);
        //            }
        //        }
        //        return targetList.AsEnumerable();
        //    }
        //    return null;
        //}

        public static bool CanUseAbility(Pawn p, TM_GolemAbilityDef ability)
        {
            if(p.DestroyedOrNull() || ability == null)
            {
                return false;
            }
            if(p.Dead || p.Downed)
            {
                return false;
            }
            if(p.Map == null)
            {
                return false;
            }
            if(ability.interruptsJob && p.jobs != null && p.CurJob.playerForced)
            {
                return false;
            }
            //if(ability.autocasting == null)
            //{
            //    return false;
            //}
            CompGolem cg = p.TryGetComp<CompGolem>();
            if (ability.requiredNeed != null)
            {
                float eff = 1f;
                if (p.needs != null)
                {
                    Need n = p.needs.TryGetNeed(ability.requiredNeed);
                    Need_GolemEnergy n_ge = p.needs.TryGetNeed(ability.requiredNeed) as Need_GolemEnergy;
                    
                    if(n_ge != null)
                    {
                        eff = n_ge.energyEfficiency;
                    }
                    if(n != null && n.CurLevel >= ((ability.needCost * cg.EnergyCostModifier)/eff))
                    {
                        return true;                        
                    }
                    return false;
                }
                return false;
            }
            if(ability.requiredHediff != null)
            {
                if(p.health != null && p.health.hediffSet != null && p.health.hediffSet.HasHediff(ability.requiredHediff))
                {
                    Hediff hd = p.health.hediffSet.GetFirstHediffOfDef(ability.requiredHediff);
                    if(hd != null && hd.Severity >= (ability.hediffCost * cg.EnergyCostModifier))
                    {
                        return true;
                    }
                    return false;
                }
                return false;
            }
            return true;
        }

        public static void ResolveAbilityUse(TMPawnGolem golem, CompGolem comp, TM_GolemAbility ability, out bool success)
        {
            
            success = false;
            if (CanUseAbility(golem, ability.golemAbilityDef))
            {
                LocalTargetInfo currentTarget = golem.TargetCurrentlyAimingAt != null ? golem.TargetCurrentlyAimingAt : golem.CurJob.targetA;
                if (ability.golemAbilityDef.autocasting != null)
                {
                    if (ability.golemAbilityDef.autocasting.type == TMDefs.AutocastType.OnTarget && currentTarget != null)
                    {
                        LocalTargetInfo localTarget = TM_Calc.GetAutocastTarget(golem, ability.golemAbilityDef.autocasting, currentTarget);
                        if (localTarget != null && localTarget.IsValid)
                        {
                            Thing targetThing = localTarget.Thing;
                            if (!ability.golemAbilityDef.autocasting.ValidType(ability.golemAbilityDef.autocasting.GetTargetType, localTarget))
                            {
                                return;
                            }
                            if (ability.golemAbilityDef.autocasting.requiresLoS && !TM_Calc.HasLoSFromTo(golem.Position, targetThing, golem, ability.golemAbilityDef.autocasting.minRange, ability.golemAbilityDef.autocasting.maxRange) && targetThing != golem)
                            {
                                return;
                            }
                            if (ability.golemAbilityDef.autocasting.maxRange != 0f && ability.golemAbilityDef.autocasting.maxRange < (golem.Position - targetThing.Position).LengthHorizontal)
                            {
                                return;
                            }
                            bool TE = ability.golemAbilityDef.autocasting.targetEnemy && targetThing.Faction != null && targetThing.Faction.HostileTo(golem.Faction);
                            if (TE && targetThing is Pawn)
                            {
                                Pawn targetPawn = targetThing as Pawn;
                                if (targetPawn.Downed || targetPawn.IsPrisoner)
                                {
                                    return;
                                }
                            }
                            bool TN = ability.golemAbilityDef.autocasting.targetNeutral && (targetThing.Faction == null || !targetThing.Faction.HostileTo(golem.Faction));
                            if (TN && targetThing is Pawn)
                            {
                                Pawn targetPawn = targetThing as Pawn;
                                if (targetPawn.Downed || targetPawn.IsPrisoner)
                                {
                                    return;
                                }
                                if (ability.golemAbilityDef.isViolent && targetThing.Faction != null && !targetPawn.InMentalState)
                                {
                                    return;
                                }
                            }
                            bool TF = ability.golemAbilityDef.autocasting.targetFriendly && targetThing.Faction == golem.Faction;
                            if (!(TE || TN || TF))
                            {
                                return;
                            }
                            if (!ability.golemAbilityDef.autocasting.ValidConditions(golem, targetThing))
                            {
                                return;
                            }
                            comp.StartAbility(ability, targetThing);
                        }
                    }
                    if (ability.golemAbilityDef.autocasting.type == TMDefs.AutocastType.OnSelf)
                    {
                        LocalTargetInfo localTarget = TM_Calc.GetAutocastTarget(golem, ability.golemAbilityDef.autocasting, golem);
                        if (localTarget != null && localTarget.IsValid)
                        {
                            Pawn targetThing = localTarget.Pawn;
                            if (!ability.golemAbilityDef.autocasting.ValidType(ability.golemAbilityDef.autocasting.GetTargetType, localTarget))
                            {
                                return;
                            }
                            if (!ability.golemAbilityDef.autocasting.ValidConditions(golem, targetThing))
                            {
                                return;
                            }
                            comp.StartAbility(ability, targetThing);
                        }
                    }
                    if (ability.golemAbilityDef.autocasting.type == TMDefs.AutocastType.OnCell && currentTarget != null)
                    {
                        LocalTargetInfo localTarget = TM_Calc.GetAutocastTarget(golem, ability.golemAbilityDef.autocasting, currentTarget);
                        if (localTarget != null && localTarget.IsValid)
                        {
                            IntVec3 targetThing = localTarget.Cell;
                            if (!ability.golemAbilityDef.autocasting.ValidType(ability.golemAbilityDef.autocasting.GetTargetType, localTarget))
                            {
                                return;
                            }
                            if (ability.golemAbilityDef.autocasting.requiresLoS && !TM_Calc.HasLoSFromTo(golem.Position, targetThing, golem, ability.golemAbilityDef.autocasting.minRange, ability.golemAbilityDef.autocasting.maxRange))
                            {
                                return;
                            }
                            if (ability.golemAbilityDef.autocasting.maxRange != 0f && ability.golemAbilityDef.autocasting.maxRange < (golem.Position - targetThing).LengthHorizontal)
                            {
                                return;
                            }
                            if (!ability.golemAbilityDef.autocasting.ValidConditions(golem, targetThing))
                            {
                                return;
                            }
                            comp.StartAbility(ability, targetThing);
                        }
                    }
                    if (ability.golemAbilityDef.autocasting.type == TMDefs.AutocastType.OnNearby)
                    {
                        LocalTargetInfo localTarget = TM_Calc.GetAutocastTarget(golem, ability.golemAbilityDef.autocasting, currentTarget);
                        if (localTarget != null && localTarget.IsValid)
                        {
                            Thing targetThing = localTarget.Thing;
                            if (!ability.golemAbilityDef.autocasting.ValidType(ability.golemAbilityDef.autocasting.GetTargetType, localTarget))
                            {
                                return;
                            }
                            if (ability.golemAbilityDef.autocasting.requiresLoS && !TM_Calc.HasLoSFromTo(golem.Position, targetThing, golem, ability.golemAbilityDef.autocasting.minRange, ability.golemAbilityDef.autocasting.maxRange))
                            {
                                return;
                            }
                            if (ability.golemAbilityDef.autocasting.maxRange != 0f && ability.golemAbilityDef.autocasting.maxRange < (golem.Position - targetThing.Position).LengthHorizontal)
                            {
                                return;
                            }
                            bool TE = ability.golemAbilityDef.autocasting.targetEnemy && targetThing.Faction != null && targetThing.Faction.HostileTo(golem.Faction);
                            if (TE && targetThing is Pawn)
                            {
                                Pawn targetPawn = targetThing as Pawn;
                                if (targetPawn.Downed || targetPawn.IsPrisoner)
                                {
                                    return;
                                }
                            }
                            bool TN = ability.golemAbilityDef.autocasting.targetNeutral && (targetThing.Faction == null || !targetThing.Faction.HostileTo(golem.Faction));
                            if (TN && targetThing is Pawn)
                            {
                                Pawn targetPawn = targetThing as Pawn;
                                if (targetPawn.Downed || targetPawn.IsPrisoner)
                                {
                                    return;
                                }
                                if (ability.golemAbilityDef.isViolent && targetThing.Faction != null && !targetPawn.InMentalState)
                                {
                                    return;
                                }
                            }
                            bool TF = ability.golemAbilityDef.autocasting.targetFriendly && targetThing.Faction == golem.Faction;
                            if (!(TE || TN || TF))
                            {
                                return;
                            }
                            if (!ability.golemAbilityDef.autocasting.ValidConditions(golem, targetThing))
                            {
                                return;
                            }
                            comp.StartAbility(ability, targetThing);
                        }
                    }
                }
                else
                {
                    foreach (CompProperties_GolemAbilityEffect effectDef in ability.golemAbilityDef.effects)
                    {
                        if (effectDef.CanApplyOn(currentTarget, golem, ability.golemAbilityDef))
                        {
                            comp.StartAbility(ability, currentTarget);
                            break;
                        }
                    }
                }
            }
        }
    }
}
