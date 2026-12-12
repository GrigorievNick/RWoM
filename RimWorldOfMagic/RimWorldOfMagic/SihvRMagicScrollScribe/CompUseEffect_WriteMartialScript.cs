using RimWorld;
using Verse;
using System.Collections.Generic;
using UnityEngine;
using TorannMagic.TMDefs;


namespace TorannMagic.SihvRMagicScrollScribe
{
    public class CompUseEffect_WriteMartialScript : CompUseEffect
    {

        public override void DoEffect(Pawn user)
        {
            ThingDef tempPod = null;
            IntVec3 currentPos = parent.PositionHeld;
            Map map = parent.Map;
            List<TMDefs.TM_CustomClass> cFighters = TM_ClassUtility.CustomFighterClasses;
            
            CompAbilityUserMight comp = user.GetCompAbilityUserMight();
            if (parent.def != null && comp != null && user.IsSlave && !ModOptions.Settings.Instance.SlavesCanScribe)
            {
                Messages.Message("TM_SlaveScribeFail".Translate(
                        parent.def.label
                    ), MessageTypeDefOf.RejectInput);
                tempPod = null;
            }
            else if (parent.def != null && comp != null && ClassProgression.ClassIdentity.HasShadowWritingDiscipline(user, ClassProgression.DisciplineDomain.Might))
            {
                tempPod = TorannMagicDefOf.BookOfShadow;
                this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
            }
            else if (parent.def != null && TryResolveBetaMartialBook(user, out var betaMartialBook))
            {
                tempPod = betaMartialBook;
                this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
            }
            else if(parent.def != null && comp != null && comp.customClass != null)
            {
                tempPod = comp.customClass.fullScript;
                this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
            }
            else if (parent.def != null && user.story.traits.HasTrait(TorannMagicDefOf.Gladiator))
            {
                tempPod = ThingDef.Named("BookOfGladiator");
                this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
            }
            else if (parent.def != null && user.story.traits.HasTrait(TorannMagicDefOf.TM_Sniper))
            {
                tempPod = ThingDef.Named("BookOfSniper");
                this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
            }
            else if (parent.def != null && user.story.traits.HasTrait(TorannMagicDefOf.Bladedancer))
            {
                tempPod = ThingDef.Named("BookOfBladedancer");
                this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
            }
            else if (parent.def != null && user.story.traits.HasTrait(TorannMagicDefOf.Ranger))
            {
                tempPod = ThingDef.Named("BookOfRanger");
                this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
            }
            else if (parent.def != null && user.story.traits.HasTrait(TorannMagicDefOf.Faceless))
            {
                tempPod = ThingDef.Named("BookOfFaceless");
                this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
            }
            else if (parent.def != null && user.story.traits.HasTrait(TorannMagicDefOf.TM_Psionic))
            {
                tempPod = ThingDef.Named("BookOfPsionic");
                this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
            }
            else if (parent.def != null && user.story.traits.HasTrait(TorannMagicDefOf.DeathKnight))
            {
                tempPod = ThingDef.Named("BookOfDeathKnight");
                this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
            }
            else if (parent.def != null && user.story.traits.HasTrait(TorannMagicDefOf.TM_Monk))
            {
                tempPod = ThingDef.Named("BookOfMonk");
                this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
            }
            else if (parent.def != null && user.story.traits.HasTrait(TorannMagicDefOf.TM_Commander))
            {
                tempPod = ThingDef.Named("BookOfCommander");
                this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
            }
            else if (parent.def != null && (user.story.traits.HasTrait(TorannMagicDefOf.PhysicalProdigy) || user.story.traits.HasTrait(TorannMagicDefOf.TM_Wayfarer) || user.story.traits.HasTrait(TorannMagicDefOf.TM_SuperSoldier) || IsBetaRandomMartialScribe(user)))
            {
                int attempt = 0;
                
                RetryWrite:;
                if (attempt < 20)
                {
                    float rnd = Rand.Range(0, 9 + cFighters.Count);
                    if (rnd < 1)
                    {
                        if (ModOptions.Settings.Instance.Gladiator)
                        {
                            tempPod = ThingDef.Named("BookOfGladiator");
                        }
                        else
                        {
                            attempt++;
                            goto RetryWrite;
                        }
                    }
                    else if (rnd < 2)
                    {
                        
                        if (ModOptions.Settings.Instance.Sniper)
                        {
                            tempPod = ThingDef.Named("BookOfSniper");
                        }
                        else
                        {
                            attempt++;
                            goto RetryWrite;
                        }
                    }
                    else if (rnd < 3)
                    {                       
                        if (ModOptions.Settings.Instance.Bladedancer)
                        {
                            tempPod = ThingDef.Named("BookOfBladedancer");
                        }
                        else
                        {
                            attempt++;
                            goto RetryWrite;
                        }
                    }
                    else if (rnd < 4)
                    {                        
                        if (ModOptions.Settings.Instance.Ranger)
                        {
                            tempPod = ThingDef.Named("BookOfRanger");
                        }
                        else
                        {
                            attempt++;
                            goto RetryWrite;
                        }
                    }
                    else if (rnd < 5)
                    {                        
                        if (ModOptions.Settings.Instance.Psionic)
                        {
                            tempPod = ThingDef.Named("BookOfPsionic");
                        }
                        else
                        {
                            attempt++;
                            goto RetryWrite;
                        }
                    }
                    else if (rnd < 6)
                    {
                        if (ModOptions.Settings.Instance.DeathKnight)
                        {
                            tempPod = ThingDef.Named("BookOfDeathKnight");
                        }
                        else
                        {
                            attempt++;
                            goto RetryWrite;
                        }
                    }
                    else if (rnd < 7)
                    {
                        if (ModOptions.Settings.Instance.Monk)
                        {
                            tempPod = TorannMagicDefOf.BookOfMonk;
                        }
                        else
                        {
                            attempt++;
                            goto RetryWrite;
                        }
                    }
                    else if (rnd < 8)
                    {
                        if (ModOptions.Settings.Instance.Commander)
                        {
                            tempPod = TorannMagicDefOf.BookOfCommander;
                        }
                        else
                        {
                            attempt++;
                            goto RetryWrite;
                        }
                    }
                    else if(rnd < 9)
                    {                        
                        if (ModOptions.Settings.Instance.Faceless)
                        {
                            tempPod = ThingDef.Named("BookOfFaceless");
                        }
                        else
                        {
                            attempt++;
                            goto RetryWrite;
                        }
                    }
                    else
                    {
                        if (cFighters.Count > 0)
                        {
                            tempPod = TM_ClassUtility.GetRandomCustomFighter().fullScript;
                        }
                        else
                        {
                            attempt++;
                            goto RetryWrite;
                        }
                    }
                    this.parent.SplitOff(1).Destroy(DestroyMode.Vanish);
                }
                else
                {
                    Messages.Message("Unable to find a valid combat book type to write - ending attempt.", MessageTypeDefOf.RejectInput);
                }
            }
            else
            {
                Messages.Message("NotPhyAdeptPawn".Translate(), MessageTypeDefOf.RejectInput);
            }
            
            if (tempPod != null)
            {
                SihvSpawnThings.SpawnThingDefOfCountAt(tempPod, 1, new TargetInfo(currentPos, map));
            }
        }

        internal static bool TryResolveBetaMartialBook(Pawn user, out ThingDef book)
        {
            book = null;
            if (!ClassProgression.ClassProgressionFeature.Enabled || user == null ||
                !ClassProgression.ClassIdentity.TryGetState(user, out var state))
            {
                return false;
            }

            foreach (var discipline in state.Disciplines)
            {
                if (discipline == null || discipline.Domain != ClassProgression.DisciplineDomain.Might)
                {
                    continue;
                }

                string defName = discipline.ClassId switch
                {
                    "rwom.gladiator" => "BookOfGladiator",
                    "rwom.sniper" => "BookOfSniper",
                    "rwom.bladedancer" => "BookOfBladedancer",
                    "rwom.ranger" => "BookOfRanger",
                    "rwom.faceless" => "BookOfFaceless",
                    "rwom.psionic" => "BookOfPsionic",
                    "rwom.deathknight" => "BookOfDeathKnight",
                    "rwom.monk" => "BookOfMonk",
                    "rwom.commander" => "BookOfCommander",
                    "rwom.apothecary" => "BookOfApothecary",
                    _ => null
                };

                if (defName != null)
                {
                    book = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                }
                else if (ClassProgression.CustomClassProgression.IsCustomProfileId(discipline.ClassId))
                {
                    book = ClassProgression.CustomClassProgression.FindClassByProfileId(discipline.ClassId)?.fullScript;
                }

                if (book != null)
                {
                    return true;
                }
            }

            return false;
        }

        internal static bool IsBetaRandomMartialScribe(Pawn user) =>
            ClassProgression.ClassProgressionFeature.Enabled && user != null &&
            ClassProgression.ClassIdentity.TryGetState(user, out var state) &&
            (state.Vocation & ClassProgression.Vocation.Warrior) != 0;
    }
}
