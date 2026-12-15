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
    public class TMJobDriver_CastAbilityVerb : JobDriver_CastAbilityVerb
    { 

        private int duration;
        public AbilityContext context => job.count == 1 ? AbilityContext.Player : AbilityContext.AI;
        public Verb_UseAbility verb = null;
        private bool wildCheck = false;
        bool cooldownFlag = false;
        bool energyFlag = false;
        bool validCastFlag = false;
        private bool castStarted;
        private bool approachEvaluated;
        private bool hasApproachToil;
#if RW17
        internal bool WaitingForLoadedToils;
        private bool rebuildingLoadedToils;
#endif

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref castStarted, "tmCastStarted", false);
            Scribe_Values.Look(ref duration, "tmCastDuration", 0);
            Scribe_Values.Look(ref wildCheck, "tmCastWildChecked", false);
            Scribe_Values.Look(ref approachEvaluated, "tmApproachEvaluated", false);
            Scribe_Values.Look(ref hasApproachToil, "tmHasApproachToil", false);
        }

#if RW17
        internal void RestoreLoadedToils()
        {
            WaitingForLoadedToils = false;
            if (pawn?.jobs?.curDriver != this || pawn.CurJob != job) return;
            var restored = job.verbToUse as Verb_UseAbility;
            var ability = restored?.Ability;
            if (ability == null || ability.Pawn != pawn ||
                !ability.AbilityUser.AbilityData.Powers.Contains(ability) ||
                !ReferenceEquals(ability.Verb, restored) || pawn.Dead || !pawn.Spawned)
            {
                castStarted = false;
                pawn.stances?.SetStance(new Stance_Mobile());
                EndJobWith(JobCondition.Incompletable);
                return;
            }
            // Build delegates only. Preserve the loaded toil index, warmup stance,
            // remaining duration and verb state; do not execute initAction again.
            int savedDuration = duration;
            rebuildingLoadedToils = true;
            try { HarmonyLib.AccessTools.Method(typeof(JobDriver), "SetupToils").Invoke(this, null); }
            finally { duration = savedDuration; rebuildingLoadedToils = false; }
        }
#endif

        private void TriggerManaStormFeedbackIfActive()
        {
            if (verb?.Ability?.Def is TMAbilityDef tmAbility &&
                tmAbility.manaCost > 0 &&
                pawn?.story?.traits != null &&
                !pawn.story.traits.HasTrait(TorannMagicDefOf.Faceless) &&
                pawn.Map?.gameConditionManager != null &&
                pawn.Map.gameConditionManager.ConditionIsActive(TorannMagicDefOf.TM_ManaStorm))
            {
                CompAbilityUserMagic compMagic = pawn.GetCompAbilityUserMagic();
                if (compMagic != null)
                {
                    int amt = Mathf.RoundToInt(compMagic.ActualManaCost(tmAbility) * 100f);
                    if (amt > 5)
                    {
                        pawn.Map.weatherManager.eventHandler.AddEvent(
                            new TM_WeatherEvent_MeshFlash(this.Map, pawn.Position, TM_MatPool.blackLightning,
                                TMDamageDefOf.DamageDefOf.TM_Arcane, pawn, amt, Mathf.Clamp((float)amt / 5f, 1f, 5f)));
                    }
                }
            }
        }

        private void ReportManualCastStartRejection(Verb_UseAbility activeVerb, LocalTargetInfo target)
        {
            if (context != AbilityContext.Player || pawn?.Spawned != true || activeVerb == null) return;
            if (!Compatibility.AbilityTargeting.CanEmitRejectMessage) return;
            float effRange = Compatibility.AbilityTargeting.EffectiveRange(activeVerb);
            bool inclusive = activeVerb is Verb_BreachSeal || activeVerb is ClassProgression.Verb_CommanderCoordination;
            if (!Compatibility.AbilityTargeting.IsWithinRange(pawn.Position, target, effRange, activeVerb.verbProps?.minRange ?? 0f, inclusive, pawn.Map))
            {
                Compatibility.AbilityTargeting.RejectKey("TM_OutOfRange", pawn);
                return;
            }
            if (Compatibility.AbilityTargeting.RequiresLineOfSight(activeVerb) &&
                !Compatibility.AbilityTargeting.HasLineOfSightFrom(pawn.Position, activeVerb, target))
            {
                Compatibility.AbilityTargeting.RejectKey("TM_OutOfLOS", pawn, pawn.LabelShort);
                return;
            }
            Compatibility.AbilityTargeting.RejectKey("TM_InvalidTarget", pawn, pawn.LabelShort, activeVerb.Ability?.Def?.label ?? activeVerb.ReportLabel);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            Pawn targetPawn = null;

            verb = this.pawn.CurJob.verbToUse as Verb_UseAbility;
#if RW17
            // Reject forbidden/stale automatic targets before resource-dependent
            // setup (including Mana Storm side effects). Manual casts may still
            // walk into range through the positioning toil below.
            if (verb != null && !Compatibility.AbilityCastSafety.AllowsStart(verb, TargetA))
            {
                this.EndJobWith(JobCondition.Incompletable);
                yield break;
            }
#endif
            bool isManualPlayerOrder = this.context == AbilityContext.Player;
            bool manualNonSelfTarget = isManualPlayerOrder && (!this.TargetA.HasThing || this.TargetA.Thing != this.pawn)
                && (verb == null || !Compatibility.AbilityTargeting.IsNoApproachTravelVerb(verb));

            if (this.verb != null)
            {
                float effRange = Compatibility.AbilityTargeting.EffectiveRange(this.verb);
                bool requiresLos = Compatibility.AbilityTargeting.RequiresLineOfSight(this.verb);

                if (isManualPlayerOrder)
                {
                    if (!approachEvaluated
#if RW17
                        && !rebuildingLoadedToils
#endif
                    )
                    {
                        approachEvaluated = true;
                        hasApproachToil = manualNonSelfTarget &&
                            (!Compatibility.AbilityTargeting.CanCastImmediatelyFrom(pawn.Position, this.verb, this.TargetA)
                             || (!Verb.UseAbilityProps.canCastInMelee && pawn.Position.AdjacentTo8WayOrInside(this.TargetA.Cell)));
                    }

                    if (hasApproachToil)
                    {
                        yield return Compatibility.AbilityTargeting.MakeApproachCastPositionToil(
                            () => this.pawn.CurJob?.verbToUse as Verb_UseAbility ?? this.verb,
                            () => this.pawn.CurJob != null ? this.pawn.CurJob.GetTarget(TargetIndex.A) : this.TargetA,
                            () => this.context == AbilityContext.Player);
                    }
                }
                else
                {
                    bool aiNeedsCastPos = !pawn.Position.InHorDistOf(this.TargetA.Cell, effRange)
                        || !Verb.UseAbilityProps.canCastInMelee
                        || (requiresLos && !this.verb.TryFindShootLineFromTo(pawn.Position, this.TargetA, out _));
                    if (this.TargetA.HasThing && this.TargetA.Thing is Pawn && aiNeedsCastPos)
                    {
                        Toil toil = Toils_Combat.GotoCastPosition(TargetIndex.A);
                        yield return toil;
                    }
                }

                if (this.TargetThingA != null)
                {
                    targetPawn = TargetThingA as Pawn;
                }

                cooldownFlag = this.verb.Ability != null && this.verb.Ability.CooldownTicksLeft > 0;

                if (this.verb.Ability?.Def is TMAbilityDef tmAbility)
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
            }
            validCastFlag = cooldownFlag || energyFlag;

            if ((targetPawn != null || isManualPlayerOrder) && (verb != null || this.pawn.CurJob.verbToUse != null))
            {
                Toil combatToil = new Toil();

                combatToil.initAction = delegate
                {
                    castStarted = false;
                    if (combatToil.actor.jobs.curJob.verbToUse == null) { this.EndJobWith(JobCondition.Errored); return; }
                    this.verb = combatToil.actor.jobs.curJob.verbToUse as Verb_UseAbility;

                    if (verb != null && verb.verbProps != null)
                    {
                        LocalTargetInfo target = combatToil.actor.jobs.curJob.GetTarget(TargetIndex.A);
#if RW17
                        if (!Compatibility.AbilityCastSafety.CanBeginJobCast(verb, target))
                        {
                            ReportManualCastStartRejection(verb, target);
                            this.EndJobWith(JobCondition.Incompletable);
                            return;
                        }
#endif

                        try
                        {
                            this.duration = (int)((this.verb.verbProps.warmupTime * Compatibility.AbilityTiming.WarmupFor(this.verb) * 60) * this.pawn.GetStatValue(StatDefOf.AimingDelayFactor, false));
                        }
                        catch
                        {
                            this.duration = (int)(this.verb.verbProps.warmupTime * Compatibility.AbilityTiming.WarmupFor(this.verb) * 60);
                        }

                        if (this.pawn.RaceProps.Humanlike)
                        {
                            if (this.pawn.story.traits.HasTrait(TorannMagicDefOf.TM_Psionic) && !validCastFlag)
                            {
                                PsionicEnergyCost(verb);
                            }

                            // Staged Spite pays when the projectile is successfully fired.
                            if (!validCastFlag && this.pawn.story.traits.HasTrait(TorannMagicDefOf.DeathKnight) &&
                                ClassProgression.DeathKnightMartialPath.Path(this.pawn) == null)
                            {
                                HateCost(verb);
                            }
                            if (validCastFlag)
                            {
                                if (context == AbilityContext.Player)
                                    Messages.Message("TM_InvalidAbility".Translate(this.pawn.LabelShort, this.verb.Ability.Def.label), MessageTypeDefOf.RejectInput, false);
                                this.EndJobWith(JobCondition.Incompletable);
                                return;
                            }
                        }

                        if (target.IsValid && !validCastFlag)
                        {
                            bool canFreeIntercept = target.HasThing;
                            castStarted = verb.TryStartCastOn(target, false, canFreeIntercept);
                            if (castStarted)
                            {
                                duration = Compatibility.AbilityTiming.ActiveWarmupDuration(pawn, verb, duration);
                                TriggerManaStormFeedbackIfActive();
                            }
                        }
                        if (!castStarted)
                        {
                            ReportManualCastStartRejection(verb, target);
                            this.EndJobWith(JobCondition.Incompletable);
                            return;
                        }
                        using (IEnumerator<Hediff> enumerator = this.pawn.health.hediffSet.hediffs.GetEnumerator())
                        {
                            while (enumerator.MoveNext())
                            {
                                Hediff rec = enumerator.Current;
                                if (rec.def == TorannMagicDefOf.TM_PossessionHD || rec.def == TorannMagicDefOf.TM_DisguiseHD || rec.def == TorannMagicDefOf.TM_DisguiseHD_I || rec.def == TorannMagicDefOf.TM_DisguiseHD_II || rec.def == TorannMagicDefOf.TM_DisguiseHD_III)
                                {
                                    this.pawn.health.RemoveHediff(rec);
                                }
                            }
                        }
                    }
                    else
                    {
                        this.EndJobWith(JobCondition.Errored);
                    }
                };
                combatToil.tickAction = delegate
                {
                    if (this.pawn.Downed) EndJobWith(JobCondition.InterruptForced);
                    if (combatToil.actor.jobs.curJob.verbToUse == null) this.EndJobWith(JobCondition.Errored);
#if RW17
                    // A target destroyed or despawned mid-warmup leaves the vanilla
                    // warmup stance aiming at nothing (Stance_Warmup.AimDir NRE spam)
                    // and a cast job that never completes. End both immediately.
                    LocalTargetInfo warmupTarget = combatToil.actor.jobs.curJob.GetTarget(TargetIndex.A);
                    if (castStarted && warmupTarget.HasThing && (warmupTarget.Thing.Destroyed || !warmupTarget.Thing.Spawned))
                    {
                        this.pawn.stances?.SetStance(new Stance_Mobile());
                        this.EndJobWith(JobCondition.Incompletable);
                        return;
                    }
#endif
                    if (Find.TickManager.TicksGame % 12 == 0)
                    {
                        if (verb.Ability?.Def == TorannMagicDefOf.TM_Artifact_TraitThief || verb.Ability?.Def == TorannMagicDefOf.TM_Artifact_TraitInfuse)
                        {
                            float direction = Rand.Range(0, 360);
                            TM_MoteMaker.ThrowGenericMote(TorannMagicDefOf.Mote_Psi_Arcane, pawn.DrawPos, pawn.Map, Rand.Range(.1f, .4f), 0.2f, .02f, .1f, 0, Rand.Range(8, 10), direction, direction);
                        }
                        else
                        {
                            TM_MoteMaker.ThrowCastingMote(pawn.DrawPos, pawn.Map, Rand.Range(1.2f, 2f));
                        }
                    }

                    this.duration--;
                    if (!wildCheck && this.duration <= 6)
                    {
                        wildCheck = true;
                        if (this.pawn.story != null && this.pawn.story.traits != null && TorannMagic.ClassProgression.ClassIdentity.IsChaosMage(this.pawn) && Rand.Chance(.1f))
                        {
                            if (TargetA.HasThing)
                            {
                                verb.Ability.PostAbilityAttempt();
                                TM_Action.DoWildSurge(this.pawn, this.pawn.GetCompAbilityUserMagic(), (MagicAbility)verb.Ability, (TMAbilityDef)verb.Ability.Def, TargetA);
                                EndJobWith(JobCondition.InterruptForced);
                            }
                            else
                            {
                                bool completeJob = TM_Action.DoWildSurge(this.pawn, this.pawn.GetCompAbilityUserMagic(), (MagicAbility)verb.Ability, (TMAbilityDef)verb.Ability.Def, TargetA);
                                if (!completeJob)
                                {
                                    verb.Ability.PostAbilityAttempt();
                                    EndJobWith(JobCondition.InterruptForced);
                                }
                            }
                        }
                    }
#if RW17
                    // Watchdog: a cast still running 30 in-game seconds past its
                    // intended duration is stuck (verb jammed, target unreachable).
                    // Free the pawn instead of freezing it in the casting stance.
                    if (castStarted && this.duration <= -1800)
                    {
                        this.pawn.stances?.SetStance(new Stance_Mobile());
                        this.EndJobWith(JobCondition.Incompletable);
                    }
#endif
                };
                combatToil.AddFinishAction(delegate
                {
                    if (castStarted && this.duration <= 5 && !this.pawn.DestroyedOrNull() && !this.pawn.Dead && !this.pawn.Downed)
                    {
                        if (verb != null && verb.Ability != null && verb.Ability.Def is TMAbilityDef)
                        {
                            TMAbilityDef tmad = (TMAbilityDef)(verb.Ability.Def);
                            if (tmad != null && tmad.relationsAdjustment != 0 && targetPawn != null && targetPawn.Faction != null && targetPawn.Faction != this.pawn.Faction && !targetPawn.Faction.HostileTo(this.pawn.Faction))
                            {
                                targetPawn.Faction.TryAffectGoodwillWith(this.pawn.Faction, tmad.relationsAdjustment, true, false, TorannMagicDefOf.TM_OffensiveMagic, null);
                            }
                        }
                        verb?.Ability?.PostAbilityAttempt();
                        this.pawn.ClearReservationsForJob(this.job);
                    }
                    else
                    {
                        this.pawn?.ClearReservationsForJob(this.job);
                    }
                });
                combatToil.defaultCompleteMode = ToilCompleteMode.FinishedBusy;
                this.pawn.ClearReservationsForJob(this.job);
                yield return combatToil;
            }
            else
            {
                // AI non-Pawn / cell target branch (quiet on automatic rejection)
                if (verb != null && verb.verbProps != null &&
                    (pawn.Position - TargetLocA).LengthHorizontal < Compatibility.AbilityTargeting.EffectiveRange(verb))
                {
                    if (TargetLocA.IsValid && TargetLocA.InBoundsWithNullCheck(pawn.Map) && !TargetLocA.Fogged(pawn.Map))
                    {
                        bool validTarg = !Compatibility.AbilityTargeting.RequiresLineOfSight(verb) ||
                                         verb.TryFindShootLineFromTo(pawn.Position, TargetLocA, out _);
                        if (validTarg)
                        {
                            try
                            {
                                this.duration = (int)((this.verb.verbProps.warmupTime * Compatibility.AbilityTiming.WarmupFor(this.verb) * 60) * this.pawn.GetStatValue(StatDefOf.AimingDelayFactor, false));
                            }
                            catch
                            {
                                this.duration = (int)(this.verb.verbProps.warmupTime * Compatibility.AbilityTiming.WarmupFor(this.verb) * 60);
                            }
                            LocalTargetInfo target = base.TargetLocA;
                            Toil toil = new Toil();
                            toil.initAction = delegate
                            {
                                castStarted = false;

                                if (toil.actor.jobs.curJob.verbToUse == null) { this.EndJobWith(JobCondition.Errored); return; }
                                this.verb = toil.actor.jobs.curJob.verbToUse as Verb_UseAbility;
#if RW17
                                if (verb == null || !Compatibility.AbilityCastSafety.CanBeginJobCast(verb, target))
                                { this.EndJobWith(JobCondition.Incompletable); return; }
#endif
                                if (this.pawn.RaceProps.Humanlike)
                                {
                                    if (this.pawn.story.traits.HasTrait(TorannMagicDefOf.TM_Psionic) && !validCastFlag)
                                    {
                                        PsionicEnergyCost(verb);
                                    }
                                    if (!validCastFlag && this.pawn.story.traits.HasTrait(TorannMagicDefOf.DeathKnight) &&
                                        ClassProgression.DeathKnightMartialPath.Path(this.pawn) == null)
                                    {
                                        HateCost(verb);
                                    }
                                    if (validCastFlag)
                                    {
                                        this.EndJobWith(JobCondition.Incompletable);
                                        return;
                                    }
                                }

                                if (target.IsValid && !validCastFlag)
                                {
                                    castStarted = verb.TryStartCastOn(target, false, false);
                                    if (castStarted)
                                    {
                                        duration = Compatibility.AbilityTiming.ActiveWarmupDuration(pawn, verb, duration);
                                        TriggerManaStormFeedbackIfActive();
                                    }
                                }
                                if (!castStarted) { this.EndJobWith(JobCondition.Incompletable); return; }
                                using (IEnumerator<Hediff> enumerator = this.pawn.health.hediffSet.hediffs.GetEnumerator())
                                {
                                    while (enumerator.MoveNext())
                                    {
                                        Hediff rec = enumerator.Current;
                                        if (rec.def == TorannMagicDefOf.TM_PossessionHD || rec.def == TorannMagicDefOf.TM_DisguiseHD || rec.def == TorannMagicDefOf.TM_DisguiseHD_I || rec.def == TorannMagicDefOf.TM_DisguiseHD_II || rec.def == TorannMagicDefOf.TM_DisguiseHD_III)
                                        {
                                            this.pawn.health.RemoveHediff(rec);
                                        }
                                    }
                                }
                            };
                            toil.tickAction = delegate
                            {
                                if (toil.actor.jobs.curJob.verbToUse == null) this.EndJobWith(JobCondition.Errored);
#if RW17
                                if (castStarted && target.HasThing && (target.Thing.Destroyed || !target.Thing.Spawned))
                                {
                                    this.pawn.stances?.SetStance(new Stance_Mobile());
                                    this.EndJobWith(JobCondition.Incompletable);
                                    return;
                                }
#endif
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
                                        bool completeJob = TM_Action.DoWildSurge(this.pawn, this.pawn.GetCompAbilityUserMagic(), (MagicAbility)verb.Ability, (TMAbilityDef)verb.Ability.Def, TargetA);
                                        if (!completeJob)
                                        {
                                            verb.Ability.PostAbilityAttempt();
                                            EndJobWith(JobCondition.InterruptForced);
                                        }
                                    }
                                }
#if RW17
                                if (castStarted && this.duration <= -1800)
                                {
                                    this.pawn.stances?.SetStance(new Stance_Mobile());
                                    this.EndJobWith(JobCondition.Incompletable);
                                }
#endif
                            };
                            toil.AddFinishAction(delegate
                            {
                                if (castStarted && this.duration <= 5 && !this.pawn.DestroyedOrNull() && !this.pawn.Dead && !this.pawn.Downed)
                                {
                                    verb?.Ability?.PostAbilityAttempt();
                                }
                                this.pawn?.ClearReservationsForJob(this.job);
                            });
                            toil.defaultCompleteMode = ToilCompleteMode.FinishedBusy;
                            yield return toil;
                        }
                        else
                        {
                            pawn.ClearAllReservations(false);
                        }
                    }
                    else
                    {
                        pawn.ClearAllReservations(false);
                    }
                }
                else
                {
                    if (verb == null)
                    {
                        pawn.jobs.EndCurrentJob(JobCondition.Errored, false, true);
                    }
                }
            }
        }

        private void PsionicEnergyCost(Verb_UseAbility verbCast)
        {
            string projName = verbCast?.AbilityProjectileDef?.defName;
            if (projName == "TM_Projectile_PsionicBlast")
            {
                HealthUtility.AdjustSeverity(this.pawn, HediffDef.Named("TM_PsionicHD"), -20f);
            }
            else if (projName == "Projectile_PsionicDash")
            {
                float sevReduct = ClassProgression.PsionicDashCast.PsiCost(this.pawn, TorannMagicDefOf.TM_PsionicDash);
                HealthUtility.AdjustSeverity(this.pawn, HediffDef.Named("TM_PsionicHD"), -sevReduct);
            }
            else if (projName == "Projectile_PsionicStorm")
            {
                float sevReduct = ClassProgression.PsionicDashCast.PsiCost(this.pawn, TorannMagicDefOf.TM_PsionicStorm);
                HealthUtility.AdjustSeverity(this.pawn, HediffDef.Named("TM_PsionicHD"), -sevReduct);
            }
        }

        private void HateCost(Verb_UseAbility verbCast)
        {
            Hediff hediff = null;
            for (int h = 0; h < this.pawn.health.hediffSet.hediffs.Count; h++)
            {
                if (this.pawn.health.hediffSet.hediffs[h].def.defName.Contains("TM_HateHD"))
                {
                    hediff = this.pawn.health.hediffSet.hediffs[h];
                }
            }
            if (hediff != null && verbCast.AbilityProjectileDef?.defName == "Projectile_Spite")
            {
                HealthUtility.AdjustSeverity(this.pawn, hediff.def, -20f);
            }
        }

        private void RemoveMimicAbility(Verb_UseAbility verbCast)
        {
            CompAbilityUserMight mightComp = this.pawn.GetCompAbilityUserMight();
            CompAbilityUserMagic magicComp = this.pawn.GetCompAbilityUserMagic();
            if (mightComp.mimicAbility != null && mightComp.mimicAbility.MainVerb.verbClass == verbCast.verbProps.verbClass)
            {
                mightComp.RemovePawnAbility(mightComp.mimicAbility);
            }
            if (magicComp.mimicAbility != null && magicComp.mimicAbility.MainVerb.verbClass == verbCast.verbProps.verbClass)
            {
                magicComp.RemovePawnAbility(magicComp.mimicAbility);
            }
        }
    }
}
