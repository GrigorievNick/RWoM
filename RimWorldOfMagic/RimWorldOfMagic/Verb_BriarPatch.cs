using RimWorld;
using Verse;
using AbilityUser;
using UnityEngine;
using System.Linq;
using System;
using System.Collections.Generic;

namespace TorannMagic
{
    [StaticConstructorOnStartup]
    class Verb_BriarPatch : Verb_UseAbility  
    {
        bool validTarg;

        public override bool CanHitTargetFrom(IntVec3 root, LocalTargetInfo targ)
        {
            if (CasterPawn?.Map == null || !targ.IsValid) return false;
            if (targ.CenterVector3.InBoundsWithNullCheck(base.CasterPawn.Map) && !targ.Cell.Fogged(base.CasterPawn.Map))
            {
                if ((root - targ.Cell).LengthHorizontal < Compatibility.AbilityTargeting.EffectiveRange(this))
                {
                    validTarg = !Compatibility.AbilityTargeting.RequiresLineOfSight(this) || this.TryFindShootLineFromTo(root, targ, out _);
                }
                else
                {
                    validTarg = false;
                }
            }
            else
            {
                validTarg = false;
            }
            return validTarg;
        }

        protected override bool TryCastShot()
        {
            bool result = false;
            Pawn p = this.CasterPawn;
            Pawn hitPawn = this.currentTarget.Thing as Pawn;
            CompAbilityUserMagic comp = this.CasterPawn.GetCompAbilityUserMagic();
            Faction hitPawnFaction = null;

            if (this.currentTarget != null && p != null)
            {                
                Map map = this.CasterPawn.Map;
                bool hostileAction = false;
                List<IntVec3> cells = ClassProgression.FiniteSkillEffects.Area(currentTarget.Cell, verbProps.defaultProjectile.projectile.explosionRadius, map, ClassProgression.FiniteSkillTrees.Rank(p, "TM_BriarPatch", 1), cell => cell.Walkable(map));
                for(int i = 0; i < cells.Count; i++)
                {
                    Thing briar = ThingMaker.MakeThing(TorannMagicDefOf.TM_Plant_Briar, null);
                    briar.TryGetComp<CompPlantHazard>().thornDamageFactor = ClassProgression.FiniteSkillEffects.Factor(p, "TM_BriarPatch", 0, .03f);
                    GenPlace.TryPlaceThing(briar, cells[i], this.CasterPawn.Map, ThingPlaceMode.Near);
                    Pawn aPawn = cells[i].GetFirstPawn(p.Map);
                    if (aPawn != null && aPawn.Faction != null && aPawn.Faction != p.Faction && !aPawn.Faction.HostileTo(p.Faction))
                    {
                        hitPawnFaction = aPawn.Faction;
                        hostileAction = true;
                    }
                }
                if(hostileAction)
                {
                    hitPawnFaction.TryAffectGoodwillWith(p.Faction, -20, true, false, null, null);
                }
                result = true;
            }

            this.burstShotsLeft = 0;
            return result;
        }        
    }
}
