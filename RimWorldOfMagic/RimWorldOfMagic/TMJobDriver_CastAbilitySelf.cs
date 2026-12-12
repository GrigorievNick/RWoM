using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using Verse;
using Verse.AI;
using AbilityUser;
using UnityEngine;


namespace TorannMagic
{
    public class TMJobDriver_CastAbilitySelf : JobDriver_CastAbilityVerb
    {
        public Verb_UseAbility verb = new Verb_UseAbility();
        bool cooldownFlag = false;
        bool energyFlag = false;
        bool validCastFlag = false;
        private bool wildCheck = false;
        private int duration;
        private bool castStarted;
        // Some self abilities replace their own job after explicitly paying.
        // Their finish action must not charge the same cast again.
        internal void NotifyPaymentCompleted() { castStarted=false; }
#if RW17
        internal bool RebuildingLoadedToils;
        internal void CancelLoadedCast() { castStarted=false; }
#endif
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref castStarted, "tmCastStarted", false);
            Scribe_Values.Look(ref duration, "tmCastDuration", 0);
            Scribe_Values.Look(ref wildCheck, "tmCastWildChecked", false);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            yield return Toils_Misc.ThrowColonistAttackingMote(TargetIndex.A);
            verb = this.pawn.CurJob.verbToUse as Verb_UseAbility;
            cooldownFlag = this.verb?.Ability != null && this.verb.Ability.CooldownTicksLeft > 0;
            if (this.verb != null && this.verb.Ability != null && this.verb.Ability.Def is TMAbilityDef tmAbility)
            {
                CompAbilityUserMight compMight = this.pawn.GetCompAbilityUserMight();
                CompAbilityUserMagic compMagic = this.pawn.GetCompAbilityUserMagic();
                if (tmAbility.manaCost > 0 && pawn.story != null && pawn.story.traits != null && !pawn.story.traits.HasTrait(TorannMagicDefOf.Faceless))
                {
                    if (compMagic != null && compMagic.Mana != null)
                    {
                        if (compMagic.ActualManaCost(tmAbility) > compMagic.Mana.CurLevel)
                        {
                            energyFlag = true;
                        }
                    }
                    else
                    {
                        energyFlag = true;
                    }
                }
                if (tmAbility.staminaCost > 0)
                {
                    if (compMight != null && compMight.Stamina != null)
                    {
                        if (compMight.ActualStaminaCost(tmAbility) > compMight.Stamina.CurLevel)
                        {
                            energyFlag = true;
                        }
                    }
                    else
                    {
                        energyFlag = true;
                    }
                }
            }
            validCastFlag = cooldownFlag || energyFlag;
            //yield return Toils_Combat.CastVerb(TargetIndex.A, false);
            Toil toil1 = new Toil()
            {
                initAction = () => {
                    pawn.pather.StopDead();
                },
                defaultCompleteMode = ToilCompleteMode.Instant                
            };
            yield return toil1;
            //
            Toil combatToil = new Toil();
            combatToil.initAction = delegate
            {
                this.verb = combatToil.actor.jobs.curJob.verbToUse as Verb_UseAbility;
                if (verb != null && verb.verbProps != null)
                {
                    try
                    {
                        this.duration = (int)((this.verb.verbProps.warmupTime * Compatibility.AbilityTiming.WarmupFor(this.verb) * 60) * this.pawn.GetStatValue(StatDefOf.AimingDelayFactor, false));
                    }
                    catch
                    {
                        this.duration = (int)(this.verb.verbProps.warmupTime * Compatibility.AbilityTiming.WarmupFor(this.verb) * 60);
                    }
                    LocalTargetInfo target = combatToil.actor.jobs.curJob.GetTarget(TargetIndex.A);
                    // The engine must initialize currentTarget before WarmupComplete.
                    // Bypassing it for AI leaves a default cell or a previous cast's target.
                    if (target.IsValid && !validCastFlag)
                    {
                        castStarted = verb.TryStartCastOn(target, false, true);
                        if (castStarted)
                        {
                            duration = Compatibility.AbilityTiming.ActiveWarmupDuration(pawn, verb, duration);
                            if (verb.Ability?.Def is TMAbilityDef stormAbility && stormAbility.manaCost > 0 &&
                                pawn.story?.traits != null && !pawn.story.traits.HasTrait(TorannMagicDefOf.Faceless) &&
                                pawn.Map?.gameConditionManager != null &&
                                pawn.Map.gameConditionManager.ConditionIsActive(TorannMagicDefOf.TM_ManaStorm))
                            {
                                var compMagic = pawn.GetCompAbilityUserMagic();
                                if (compMagic != null)
                                {
                                    int amt = Mathf.RoundToInt(compMagic.ActualManaCost(stormAbility) * 100f);
                                    if (amt > 5)
                                    {
                                        pawn.Map.weatherManager.eventHandler.AddEvent(new TM_WeatherEvent_MeshFlash(this.Map, pawn.Position, TM_MatPool.blackLightning, TMDamageDefOf.DamageDefOf.TM_Arcane, pawn, amt, Mathf.Clamp((float)amt / 5f, 1f, 5f)));
                                    }
                                }
                            }
                        }
                    }
                    if (!castStarted)
                    {
                        if (validCastFlag && job?.count == 1 && verb.Ability?.Def != null)
                        {
                            Compatibility.AbilityTargeting.RejectKey("TM_InvalidAbility", this.pawn, this.pawn.LabelShort, verb.Ability.Def.label);
                        }
                        this.EndJobWith(JobCondition.Incompletable);
                    }
                }
                else
                {
                    this.EndJobWith(JobCondition.Errored);
                }
            };
            combatToil.tickAction = delegate
            {
                if (this.pawn.Downed)
                {
                    EndJobWith(JobCondition.InterruptForced);
                }
                if (Find.TickManager.TicksGame % 12 == 0)
                {
                    TM_MoteMaker.ThrowCastingMote(pawn.DrawPos, pawn.Map, Rand.Range(1.2f, 2f));                    
                }

                this.duration--;
                if (!wildCheck && this.duration <= 6)
                {
                    wildCheck = true;
                    if (this.pawn.story != null && this.pawn.story.traits != null && TorannMagic.ClassProgression.ClassIdentity.IsChaosMage(this.pawn) && Rand.Chance(.1f))
                    {
                        verb.Ability.PostAbilityAttempt();
                        TM_Action.DoWildSurge(this.pawn, this.pawn.GetCompAbilityUserMagic(), (MagicAbility)verb.Ability, (TMAbilityDef)verb.Ability.Def, TargetA);
                        EndJobWith(JobCondition.InterruptForced);
                    }
                }
            };
            combatToil.AddFinishAction(delegate
            {
                // verb can be null when the job arrived over Multiplayer with an
                // unresolved verbToUse reference (or was interrupted before init) —
                // cleanup must not throw on top of that.
                if (castStarted && verb != null && verb.Ability != null && this.duration <= 5 && !this.pawn.DestroyedOrNull() && !this.pawn.Dead && !this.pawn.Downed)
                {
                    verb.Ability.PostAbilityAttempt();
                    this.pawn.ClearReservationsForJob(this.job);
                }
            });
            combatToil.defaultCompleteMode = ToilCompleteMode.FinishedBusy;
            this.pawn.ClearReservationsForJob(this.job);
            yield return combatToil;
            //
            //Toil toil = new Toil()
            //{
            //    initAction = () => verb.Ability.PostAbilityAttempt(),
            //    defaultCompleteMode = ToilCompleteMode.Instant
            //};
            //yield return toil;
            
        }
        
    }
}
