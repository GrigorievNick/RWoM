using Verse;
using RimWorld;
using AbilityUser;
using System.Linq;
using System.Collections.Generic;
using System;
using UnityEngine;

namespace TorannMagic
{
    public class Projectile_FertileLands : Projectile_AbilityBase
    {
        bool initialized = false;
        Pawn caster;

        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Map map = base.Map;
            base.Impact(hitThing);
            ThingDef def = this.def;
            this.caster = this.launcher as Pawn;

            if(!this.initialized)
            {
                this.initialized = true;
            }

            CompAbilityUserMagic comp = this.caster.GetCompAbilityUserMagic();
            comp.fertileLands = new List<IntVec3>();
            comp.fertileLands.Clear();
            List<IntVec3> affectedCells = new List<IntVec3>();
            affectedCells.Clear();
            affectedCells = ModOptions.Constants.GetGrowthCells();
            var existing = new HashSet<IntVec3>(affectedCells);
            comp.fertileLands.AddRange(ClassProgression.FiniteSkillEffects.Area(Position, 6, map,
                ClassProgression.FiniteSkillTrees.Rank(caster, "TM_FertileLands", 0), cell => !existing.Contains(cell)));
            TM_MoteMaker.ThrowTwinkle(base.Position.ToVector3Shifted(), map, 1f);
            
            ModOptions.Constants.SetGrowthCells(comp.fertileLands);
            DLC.DeepDlcExpansions.CleanseBiotechPollutionCells(map, comp.fertileLands);
            DLC.TM_EcosystemHooks.NotifyWaterOrRainMagic(map, this.caster, base.Position, 6f);
            comp.RemovePawnAbility(TorannMagicDefOf.TM_FertileLands);
            comp.AddPawnAbility(TorannMagicDefOf.TM_DismissFertileLands);
        }       
    }
}


