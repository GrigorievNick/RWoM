using Verse;
using AbilityUser;
using System.Collections.Generic;
using RimWorld;

namespace TorannMagic
{    
    public class Effect_DeathBolt : Verb_UseAbility
    {
        bool validTarg;

        public override bool CanHitTargetFrom(IntVec3 root, LocalTargetInfo targ)
        {
            if (CasterPawn?.Map == null || !targ.IsValid) return false;
            if (targ.CenterVector3.InBoundsWithNullCheck(base.CasterPawn.Map) && !targ.Cell.Fogged(base.CasterPawn.Map))
            {
                if ((root - targ.Cell).LengthHorizontal < Compatibility.AbilityTargeting.EffectiveRange(this))
                {
                    if (Compatibility.AbilityTargeting.RequiresLineOfSight(this) && !this.TryFindShootLineFromTo(root, targ, out _))
                    {
                        return false;
                    }
                    if (this.CasterIsPawn && this.CasterPawn.apparel != null)
                    {
                        List<Apparel> wornApparel = this.CasterPawn.apparel.WornApparel;
                        for (int i = 0; i < wornApparel.Count; i++)
                        {
                            if (!wornApparel[i].AllowVerbCast(this))
                            {
                                return false;
                            }
                        }
                        validTarg = true;
                    }
                    else
                    {
                        validTarg = true;
                    }                    
                }
                else
                {
                    //out of range
                    validTarg = false;
                }
            }
            else
            {
                validTarg = false;
            }
            return validTarg;
        }

        public virtual void Effect()
        {
            LocalTargetInfo target = TargetsAoE != null && TargetsAoE.Count > 0 ? TargetsAoE[0] : currentTarget;
            if (target.IsValid) SpawnOrb(CasterPawn, CasterPawn, target);
        }

        internal static void SpawnOrb(Pawn body, Pawn owner, LocalTargetInfo target)
        {
            if (!target.IsValid) return;
            var orb = (FlyingObject_DeathBolt)GenSpawn.Spawn(TorannMagicDefOf.FlyingObject_DeathBolt, body.Position, body.Map);
            orb.LaunchFromCaster(body, owner, target);
        }

        public override void PostCastShot(bool inResult, out bool outResult)
        {
            if (inResult)
            {
                this.Effect();
                outResult = true;
            }
            outResult = inResult;
        }
    }    
}
