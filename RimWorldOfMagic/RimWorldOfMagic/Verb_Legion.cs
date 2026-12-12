using RimWorld;
using System;
using Verse;
using AbilityUser;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;

namespace TorannMagic
{
    class Verb_Legion : Verb_UseAbility  
    {
        private bool validTarg = false;

        public override bool CanHitTargetFrom(IntVec3 root, LocalTargetInfo targ)
        {            
            if ( targ.IsValid && targ.CenterVector3.InBoundsWithNullCheck(base.CasterPawn.Map) && !targ.Cell.Fogged(base.CasterPawn.Map))
            {
                if ((root - targ.Cell).LengthHorizontal < this.verbProps.range)
                {
                    Pawn targetPawn = targ.Thing as Pawn;
                    if(targ.Thing is Pawn)
                    {
                        if(targetPawn.RaceProps.Humanlike)
                        {
                            ShootLine shootLine;
                            validTarg = this.TryFindShootLineFromTo(root, targ, out shootLine);
                        }
                        else
                        {
                            validTarg = false;
                            //Log.Message("Target was not humanlike or did not have traits");
                        }
                    }
                    else
                    {
                        //target is not a pawn
                        validTarg = false;
                        //Log.Message("Target was not a valid pawn to mimic.");
                    }
                    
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

            if (this.currentTarget != null && base.CasterPawn != null && this.currentTarget.Thing is Pawn targetPawn)
            {
                if (targetPawn.RaceProps.Humanlike)
                {
                    CompAbilityUserMight mightPawn = targetPawn.GetCompAbilityUserMight();
                    CompAbilityUserMight mightComp = this.CasterPawn.GetCompAbilityUserMight();
                    
                    if (mightPawn != null && mightPawn.IsMightUser)
                    {
                        TraitDef casterTrait = TM_Calc.GetMightTrait(this.CasterPawn);
                        bool sameClassicClass = casterTrait != null && targetPawn.story?.traits?.HasTrait(casterTrait) == true;
                        bool targetOnlyBetaWanderer = ClassProgression.ClassIdentity.TryGetState(this.CasterPawn, out _)
                            && ClassProgression.ClassIdentity.TryGetState(targetPawn, out var targetState)
                            && targetState.Disciplines.Count == 1
                            && targetState.Disciplines[0]?.ClassId == "rwom.wanderer";
                        if (!sameClassicClass && !targetOnlyBetaWanderer)
                        {
                            TMAbilityDef tempAbility = TM_Calc.GetCopiedMightAbility(targetPawn, base.CasterPawn);

                            if (tempAbility != null)
                            {
                                if (mightComp.mimicAbility != null)
                                {
                                    TMAbilityDef oldMimic = mightComp.mimicAbility;
                                    if (oldMimic.staminaCost > 0)
                                    {
                                        MightPower mp = mightComp.MightData.AllMightPowers.FirstOrDefault((MightPower x) => x.abilityDef == oldMimic);
                                        if (mp != null)
                                        {
                                            mp.autocast = false;
                                        }
                                    }
                                    mightComp.RemovePawnAbility(oldMimic);
                                    bool nativelyKnown = mightComp.MightData.AllMightPowers.Any(p => p?.learned == true && p.TMabilityDefs.Contains(oldMimic));
                                    if (!nativelyKnown)
                                    {
                                        AbilityKnowledgeComp.FromPawn(this.CasterPawn)?.Remove(SpellIds.Of(oldMimic));
                                    }
                                }
                                mightComp.mimicAbility = tempAbility;
                                TM_ClassState.AddRuntimeAbility(mightComp, tempAbility);
                                ClassProgression.WandererLessons.RestoreMartialResource(mightComp, tempAbility);
                                GrimoireKnowledge.SyncEntry(this.CasterPawn, tempAbility, 0, true);
                                VanillaBridgeSync.Sync(this.CasterPawn);
                                result = true;
                            }
                            else
                            {
                                //invalid target
                                Messages.Message("TM_MimicFailed".Translate(
                                        this.CasterPawn.LabelShort
                                    ), MessageTypeDefOf.RejectInput);
                            }
                        }
                        else
                        {
                            //invalid target
                            Messages.Message("TM_MimicFailed".Translate(
                                    this.CasterPawn.LabelShort
                                ), MessageTypeDefOf.RejectInput);
                        }
                    }
                    else
                    {
                        //invalid target
                        Messages.Message("TM_MimicFailed".Translate(
                                this.CasterPawn.LabelShort
                            ), MessageTypeDefOf.RejectInput);
                    }
                }
                else
                {
                    //invalid target
                    Messages.Message("TM_MimicFailed".Translate(
                            this.CasterPawn.LabelShort
                        ), MessageTypeDefOf.RejectInput);
                }
            }
            else
            {
                Log.Warning("failed to TryCastShot");
            }
            this.burstShotsLeft = 0;
            return result;
        }
    }
}
