using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using AbilityUser;
using Verse;
using UnityEngine;

namespace TorannMagic
{
    public class Verb_GearRepair : Verb_UseAbility
    {
        protected override bool TryCastShot()
        {
            Pawn caster = base.CasterPawn;
            if (caster == null || caster.Dead) return true;
            Pawn pawn = (this.currentTarget.Thing as Pawn) ?? caster;

            ClassProgression.SpiritHostedStance.DiscardProjection(pawn, TorannMagicDefOf.TM_HediffGearRepair);
            if (pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_HediffGearRepair))
            {
                Hediff hd = pawn.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_HediffGearRepair);
                pawn.health.RemoveHediff(hd);
            }
            else
            {
                HealthUtility.AdjustSeverity(pawn, TorannMagicDefOf.TM_HediffGearRepair, .5f);
                if (caster.Map != null)
                {
                    FleckMaker.ThrowDustPuff(caster.Position, caster.Map, 1f);
                }
            }

            return true;
        }
    }
}
