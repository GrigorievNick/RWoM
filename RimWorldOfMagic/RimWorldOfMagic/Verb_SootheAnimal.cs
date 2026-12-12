using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using AbilityUser;
using Verse;
using Verse.AI;


namespace TorannMagic
{
    public class Verb_SootheAnimal : ClassProgression.Verb_SpiritTargetable
    {

        private int verVal;
        private int pwrVal;

        bool validTarg;
        public override bool CanHitTargetFrom(IntVec3 root, LocalTargetInfo targ)
        {
            if (targ.IsValid && targ.CenterVector3.InBoundsWithNullCheck(base.CasterPawn.Map) && !targ.Cell.Fogged(base.CasterPawn.Map))
            {
                if ((root - targ.Cell).LengthHorizontal < this.verbProps.range)
                {
                    validTarg = true;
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

        protected override bool ApplyHostedEffect()
        {
            // This verb returns false to the projectile system even on a successful direct cast.
            TryCastShot();
            return true;
        }

        protected override bool TryCastShot()
        {
            bool flag = false;
            this.TargetsAoE.Clear();
            this.FindTargets();
            var owner = ClassProgression.SpiritRebirthCasting.SkillOwner(CasterPawn, Ability);
            if (owner == null) return false;
            pwrVal = TM_Calc.GetSkillPowerLevel(owner, this.Ability.Def as TMAbilityDef);
            bool flag2 = this.UseAbilityProps.AbilityTargetCategory != AbilityTargetCategory.TargetAoE && this.TargetsAoE.Count > 1;
            if (flag2)
            {
                this.TargetsAoE.RemoveRange(0, this.TargetsAoE.Count - 1);
            }
            for (int i = 0; i < this.TargetsAoE.Count; i++)
            {
                if (this.TargetsAoE[i].Thing.Faction != this.CasterPawn.Faction)
                {
                    Pawn newPawn = this.TargetsAoE[i].Thing as Pawn;

                    bool flag1 = (newPawn.mindState.mentalStateHandler.CurStateDef == MentalStateDefOf.ManhunterPermanent) || (newPawn.mindState.mentalStateHandler.CurStateDef == MentalStateDefOf.Manhunter);
                    if (flag1)
                    {
                        if (newPawn.kindDef.RaceProps.Animal)
                        {
                            var druidTrial = ClassProgression.DruidTrials.CaptureAnimal(this.Ability, newPawn);
                            newPawn.mindState.mentalStateHandler.Reset();
                            ClassProgression.DruidTrials.Complete(druidTrial);
                            newPawn.jobs.StopAll();
                            FleckMaker.ThrowMicroSparks(newPawn.Position.ToVector3().normalized, newPawn.Map);
                            float sev = Rand.Range(pwrVal, 2 * pwrVal);
                            HealthUtility.AdjustSeverity(newPawn, TorannMagicDefOf.TM_AntiManipulation, sev);
                            sev = Rand.Range(pwrVal, 2 * pwrVal);
                            HealthUtility.AdjustSeverity(newPawn, TorannMagicDefOf.TM_AntiMovement, sev);
                            sev = Rand.Range(pwrVal, 2 * pwrVal);
                            HealthUtility.AdjustSeverity(newPawn, TorannMagicDefOf.TM_AntiBreathing, sev);
                            sev = Rand.Range(pwrVal, 2 * pwrVal);
                            HealthUtility.AdjustSeverity(newPawn, TorannMagicDefOf.TM_AntiSight, sev);
                            if (pwrVal > 0)
                            {
                                TM_MoteMaker.ThrowSiphonMote(newPawn.Position.ToVector3(), newPawn.Map, 1f);
                            }
                        }
                    }
                    if (!flag1)
                    {
                        if (newPawn.kindDef.RaceProps.Animal && (this.TargetsAoE[i].Thing.Faction == null || this.TargetsAoE[i].Thing.HostileTo(base.CasterPawn.Faction)))
                        {
                            newPawn.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent, null, true, false, false, null);
                            float sev = Rand.Range(pwrVal, 2 * pwrVal);
                            HealthUtility.AdjustSeverity(newPawn, TorannMagicDefOf.TM_Manipulation, sev);
                            sev = Rand.Range(pwrVal, 2 * pwrVal);
                            HealthUtility.AdjustSeverity(newPawn, TorannMagicDefOf.TM_Movement, sev);
                            sev = Rand.Range(pwrVal, 2 * pwrVal);
                            HealthUtility.AdjustSeverity(newPawn, TorannMagicDefOf.TM_Breathing, sev);
                            sev = Rand.Range(pwrVal, 2 * pwrVal);
                            HealthUtility.AdjustSeverity(newPawn, TorannMagicDefOf.TM_Sight, sev);
                            FleckMaker.ThrowMicroSparks(newPawn.Position.ToVector3().normalized, newPawn.Map);
                            if (pwrVal > 0)
                            {
                                TM_MoteMaker.ThrowManaPuff(newPawn.Position.ToVector3(), newPawn.Map, 1f);
                            }
                            List<Pawn> potentialHostiles = new List<Pawn>();
                            IReadOnlyList<Pawn> spawnedPawns = newPawn.Map.mapPawns.AllPawnsSpawned;
                            for (int j = 0; j < spawnedPawns.Count; j++)
                            {
                                Pawn hostile = spawnedPawns[j];
                                if (hostile.Faction?.HostileTo(Faction.OfPlayerSilentFail) == true)
                                {
                                    potentialHostiles.AddDistinct(hostile);
                                }
                            }
                            if (potentialHostiles.Count > 0)
                            {
                                Job job = new Job(JobDefOf.AttackMelee, potentialHostiles.RandomElement());
                                newPawn.jobs.TryTakeOrderedJob(job, JobTag.InMentalState);
                            }
                        }
                    }
                }
            }
            this.PostCastShot(flag, out flag);
            return flag;
        }

        private void FindTargets()
        {
            bool flag = this.UseAbilityProps.AbilityTargetCategory == AbilityTargetCategory.TargetAoE;
            if (flag)
            {
                bool flag2 = this.UseAbilityProps.TargetAoEProperties == null;
                if (flag2)
                {
                    Log.Error("Tried to Cast AoE-Ability without defining a target class");
                }
                List<Thing> list = new List<Thing>();
                IntVec3 aoeStartPosition = this.caster.PositionHeld;
                bool flag3 = !this.UseAbilityProps.TargetAoEProperties.startsFromCaster;
                if (flag3)
                {
                    aoeStartPosition = this.currentTarget.Cell;
                }
                float aoeRange = (float)this.UseAbilityProps.TargetAoEProperties.range;
                Type targetClass = this.UseAbilityProps.TargetAoEProperties.targetClass;
                bool flag4 = !this.UseAbilityProps.TargetAoEProperties.friendlyFire;
                if (flag4)
                {
                    TM_Calc.CollectThingsInRadius(this.caster.Map, aoeStartPosition, aoeRange, list,
                        x => targetClass.IsAssignableFrom(x.GetType()) && x.Faction != Faction.OfPlayer);
                }
                else
                {
                    bool flag5 = targetClass == typeof(Plant) || targetClass == typeof(Building);
                    if (flag5)
                    {
                        TM_Calc.CollectThingsInRadius(this.caster.Map, aoeStartPosition, aoeRange, list,
                            x => targetClass.IsAssignableFrom(x.GetType()));
                        for (int i = 0; i < list.Count; i++)
                        {
                            this.TargetsAoE.Add(new LocalTargetInfo(list[i]));
                        }
                        return;
                    }
                    bool allowFriendly = this.UseAbilityProps.TargetAoEProperties.friendlyFire;
                    TM_Calc.CollectThingsInRadius(this.caster.Map, aoeStartPosition, aoeRange, list,
                        x => targetClass.IsAssignableFrom(x.GetType()) && (allowFriendly || x.HostileTo(Faction.OfPlayer)));
                }
                int maxTargets = this.UseAbilityProps.abilityDef.MainVerb.TargetAoEProperties.maxTargets;
                List<Thing> list2 = new List<Thing>(list.InRandomOrder(null));
                int num = 0;
                while (num < maxTargets && num < list2.Count<Thing>())
                {
                    TargetInfo targ = new TargetInfo(list2[num]);
                    bool flag6 = this.UseAbilityProps.targetParams.CanTarget(targ);
                    if (flag6)
                    {
                        this.TargetsAoE.Add(new LocalTargetInfo(list2[num]));
                    }
                    num++;
                }
            }
            else
            {
                this.TargetsAoE.Clear();
                this.TargetsAoE.Add(this.currentTarget);
            }
        }
    }
}
