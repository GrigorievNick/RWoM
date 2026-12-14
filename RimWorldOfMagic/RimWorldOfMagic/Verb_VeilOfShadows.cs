using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using AbilityUser;
using Verse;
using UnityEngine;


namespace TorannMagic
{
    public class Verb_VeilOfShadows : Verb_UseAbility
    {
        private int verVal = 0;
        private int pwrVal = 0;

        protected override bool TryCastShot()
        {
            Pawn caster = base.CasterPawn;

            bool flag = caster != null && !caster.Dead;
            if (flag)
            {
                CompAbilityUserMight comp = caster.GetCompAbilityUserMight();
                float mightPwr = comp != null ? comp.mightPwr : 1f;
                verVal = TM_Calc.GetSkillVersatilityLevel(caster, this.Ability?.Def as TMAbilityDef);
                pwrVal = TM_Calc.GetSkillPowerLevel(caster, this.Ability?.Def as TMAbilityDef);

                HealthUtility.AdjustSeverity(caster, TorannMagicDefOf.TM_ShadowCloakHD, .2f + (mightPwr * verVal));
                Hediff cloakHediff = caster.health?.hediffSet?.GetFirstHediffOfDef(TorannMagicDefOf.TM_ShadowCloakHD);
                HediffComp_Disappears hdComp = cloakHediff?.TryGetComp<HediffComp_Disappears>();
                if(hdComp != null)
                {
                    hdComp.ticksToDisappear = ClassProgression.ShadowWalkerMartialPath.VeilTicks(caster, 600 + (60 * pwrVal));
                }
                TorannMagicMod.RefreshPawnInvisibility(caster, cloakHediff);

                if (caster.Map != null)
                {
                    float cloudRadius = 3f + (.3f * verVal);
                    ThingDef fog = TorannMagicDefOf.Fog_Shadows;
                    if (fog?.gas != null)
                    {
                        fog.gas.expireSeconds.min = 10 + pwrVal;
                        fog.gas.expireSeconds.max = 11 + pwrVal;
                    }
                    GenExplosion.DoExplosion(caster.Position, caster.Map, cloudRadius, TMDamageDefOf.DamageDefOf.TM_Toxin, caster, 0, 0, TMDamageDefOf.DamageDefOf.TM_Toxin.soundExplosion, null, null, null, fog, 1f, 1, GasType.BlindSmoke, null, 255, false, null, 0f, 0, 0.0f, false);

                    for (int i = 0; i < 6; i++)
                    {
                        Vector3 rndPos = caster.DrawPos;
                        rndPos.x += Rand.Range(-1.5f, 1.5f);
                        rndPos.z += Rand.Range(-1.5f, 1.5f);
                        TM_MoteMaker.ThrowGenericMote(TorannMagicDefOf.Mote_ShadowCloud, rndPos, caster.Map, Rand.Range(1f, 1.8f), .6f, .05f, Rand.Range(.6f, .8f), Rand.Range(-40, 40), Rand.Range(2, 3f), Rand.Range(0, 360), Rand.Range(0, 360));
                    }
                }
            }
            return true;
        }
    }
}
