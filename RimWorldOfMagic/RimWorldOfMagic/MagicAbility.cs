using AbilityUser;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Verse;
using UnityEngine;
using TorannMagic.Ideology;

namespace TorannMagic
{
    public class MagicAbility : PawnAbility
    {
        public override Verse.AI.Job UseAbility(AbilityContext context, LocalTargetInfo target)
        {
            if (magicDef == TorannMagicDefOf.TM_Scorn && magicDef != null)
                return Verb_Scorn.Order(this, context, target);
            if (ClassProgression.DemonBondTravel.Applies(this))
                return ClassProgression.DemonBondTravel.Order(this, context, target);
            if (Odyssey.ManualTravelSafety.IsTravel(this))
                return Odyssey.ManualTravelSafety.UseAbility(this, context, target);
            if (context == AbilityContext.Player && Verb != null)
            {
                target = Compatibility.AbilityTargeting.NormalizeOrderTarget(Verb, target);
            }
            return base.UseAbility(context, target);
        }

       
        public CompAbilityUserMagic MagicUser
        {
            get
            {
                return MagicUserUtility.GetMagicUser(base.Pawn);
            }
        }

        public TMAbilityDef magicDef
        {
            get
            {
                return base.Def as TMAbilityDef;
            }
        }

        public float ActualBloodCost
        {
            get
            {
                float num = 1;
                if(magicDef != null)
                {
                    num *= 1f - (magicDef.efficiencyReductionPercent * this.MagicUser.MagicData.GetSkill_Efficiency(magicDef).level);
                    num *= (1f - (TorannMagicDefOf.TM_BloodGift.efficiencyReductionPercent /2f) * this.MagicUser.MagicData.MagicPowerSkill_BloodGift.FirstOrDefault((MagicPowerSkill x) => x.label == "TM_BloodGift_eff").level);
                }
                return magicDef.bloodCost * num;
            }
        }

        public static float ActualNeedCost (TMAbilityDef magicDef, CompAbilityUserMagic magicUser)
        {
            float num = 1f;
            if (magicDef != null && magicUser.MagicData.GetSkill_Efficiency(magicDef) != null)
            {
                num = 1f - (magicDef.efficiencyReductionPercent * magicUser.MagicData.GetSkill_Efficiency(magicDef).level);
            }
            return magicDef.needCost * num;            
        }

        public static float ActualHediffCost(TMAbilityDef magicDef, CompAbilityUserMagic magicUser)
        {
            float num = 1f;
            if (magicDef != null && magicUser.MagicData.GetSkill_Efficiency(magicDef) != null)
            {
                num = 1f - (magicDef.efficiencyReductionPercent * magicUser.MagicData.GetSkill_Efficiency(magicDef).level);
            }
            return magicDef.hediffCost * num;            
        }

        private float ActualManaCost
        {
            get
            {
                if (magicDef != null)
                {
                    return this.MagicUser.ActualManaCost(magicDef);
                }
                return magicDef.manaCost;         
            }
        }

        public MagicAbility()
        {
        }

        public MagicAbility(CompAbilityUser abilityUser) : base(abilityUser)
		{
            this.AbilityUser = (abilityUser as CompAbilityUserMagic);
        }

        public MagicAbility(Pawn user, AbilityUser.AbilityDef pdef) : base(user, pdef)
		{

        }

        private float EffectiveCooldownMultiplier
        {
            get
            {
                float multiplier = MagicUser.coolDown;
                if (magicDef == TorannMagicDefOf.TM_SpiritDrain && Verb_SpiritDrain.UsesTimedExhaustion)
                    multiplier *= 1f - .1f * Mathf.Clamp(TM_Calc.GetSkillPowerLevel(Pawn, magicDef), 0, 3);
                if (magicDef == TorannMagicDefOf.TM_MageLight || magicDef == TorannMagicDefOf.TM_Cooler)
                    multiplier *= 1f - .1f * Mathf.Clamp(MagicUser.MagicData.GetSkill_Versatility(magicDef)?.level ?? 0, 0, 3);
                if (magicDef == TorannMagicDefOf.TM_FoldReality)
                    multiplier *= 1f - .05f * Mathf.Clamp(MagicUser.MagicData.GetSkill_Versatility(magicDef)?.level ?? 0, 0, 5);
                if (ClassProgression.WeatherMageProgression.IsWeatherSpell(magicDef?.defName))
                    multiplier *= 1f - .1f * Mathf.Clamp(MagicUser.MagicData.GetSkill_Efficiency(magicDef)?.level ?? 0, 0, 3);
                multiplier *= ClassProgression.SpellMastery.GetCooldownFactor(Pawn, this);
                return multiplier;
            }
        }

        public override void PostAbilityAttempt()
        {
            // Engineer Weapon pays when the copy is created, since hauling can remove its source during warmup.
            if (magicDef != TorannMagicDefOf.TM_TechnoWeapon
                && !ClassProgression.WeatherMageProgression.IsWeatherSpell(magicDef?.defName)) PayForAttempt(Pawn);
        }

        internal void PayForAttempt(Pawn body)
        {
            if (body == null || !ReferenceEquals(ClassProgression.SpiritRebirthCasting.SkillOwner(body, this), Pawn)) return;
            if (!Odyssey.ManualTravelSafety.TakePayment(this)) return;
            //base.PostAbilityAttempt();
            
            
            int maxCastingTicks = Compatibility.AbilityTiming.MaxCastingTicks(this);
            if (!this.Pawn.IsColonist && ModOptions.Settings.Instance.AIAggressiveCasting)// for AI
            {
                float aiFactor = Compatibility.AbilityTiming.IsCombatAbility(this.magicDef) && Compatibility.AbilityTiming.CombatCooldownMultiplier < 0.75f
                    ? 0.78f
                    : 0.50f;
                this.CooldownTicksLeft = Mathf.Max(60, Mathf.RoundToInt(maxCastingTicks * aiFactor));
            }
            else
            {
                this.CooldownTicksLeft = Mathf.RoundToInt(maxCastingTicks * EffectiveCooldownMultiplier);
            }
            if(Rand.Chance(MagicUser.arcalleumCooldown))
            {
                this.CooldownTicksLeft = Compatibility.AbilityTiming.Cooldown(4);
            }
            if (this.magicDef != null)
            {
                if (this.Pawn.IsColonist)
                {
                    Find.HistoryEventsManager.RecordEvent(new HistoryEvent(TorannMagicDefOf.TM_UsedMagic, this.Pawn.Named(HistoryEventArgsNames.Doer), this.Pawn.Named(HistoryEventArgsNames.Subject), this.Pawn.Named(HistoryEventArgsNames.AffectedFaction), this.Pawn.Named(HistoryEventArgsNames.Victim)), true);
                }
                if (this.MagicUser.Mana != null)
                {
                    // Transfer stores the actual debit on its successfully launched projectile.
                    if (magicDef != TorannMagicDefOf.TM_TransferMana)
                    {
                        float price = MagicUser.ActualManaCost(magicDef);
                        float unstarvedPrice = MagicUser.ActualManaCostWithoutAetherPocketSurcharge(magicDef);
                        if (!Pawn.IsColonist && ModOptions.Settings.Instance.AIAggressiveCasting)
                        {
                            price *= .5f;
                            unstarvedPrice *= .5f;
                        }
                        MagicUser.Mana.UseMagicPower(price, Mathf.Min(price, unstarvedPrice));
                    }
                                       
                    if (magicDef != TorannMagicDefOf.TM_TransferMana && magicDef.abilityHediff == null &&
                        ClassProgression.FiniteSkillEffects.AllowsActivationExperience(Pawn, body, magicDef))
                    {                        
                        int castXp = Mathf.Clamp((int)((magicDef.manaCost * 300) * this.MagicUser.xpGain * ModOptions.Settings.Instance.xpMultiplier), 0, 9999);
                        this.MagicUser.MagicUserXP += castXp;
                        ClassProgression.InfiniteActionExperience.Cast(body, this, castXp, false);
                    }

                    TM_EventRecords er = new TM_EventRecords();
                    er.eventPower = this.magicDef.manaCost;
                    er.eventTick = Find.TickManager.TicksGame;
                    this.MagicUser.MagicUsed.Add(er);      
                    
                    if(this.magicDef == TorannMagicDefOf.TM_TechnoWeapon && (this.Pawn.Downed || this.Pawn.Dead) && this.Pawn.Map != null)
                    {
                        foreach(Thing t in this.Pawn.Position.GetThingList(this.Pawn.Map))
                        {
                            if(t.def.defName.StartsWith("TM_TechnoWeapon"))
                            {
                                t.Destroy(DestroyMode.Vanish);
                                break;
                            }
                        }
                    }
                }
                else if (this.MagicUser.Pawn.story.traits.HasTrait(TorannMagicDefOf.Faceless))
                {
                    CompAbilityUserMight mightComp = this.MagicUser.Pawn.GetCompAbilityUserMight();
                    mightComp.Stamina.UseMightPower(magicDef.manaCost);
                    mightComp.MightUserXP += Mathf.Clamp((int)((magicDef.manaCost * 180) * mightComp.xpGain * ModOptions.Settings.Instance.xpMultiplier),0,9999);
                }
                if (this.magicDef.staminaCost != 0)
                {
                    CompAbilityUserMight mightComp = this.Pawn.GetCompAbilityUserMight();
                    if (mightComp != null && mightComp.Stamina != null)
                    {
                        mightComp.Stamina.UseMightPower(magicDef.staminaCost);
                        //this.MagicUser.Mana.UseMagicPower(this.MagicUser.ActualManaCost(magicDef)
                    }
                }
                if (this.magicDef.bloodCost != 0)
                {
                    HealthUtility.AdjustSeverity(body, HediffDef.Named("TM_BloodHD"), -100 * this.ActualBloodCost);
                }
                if (magicDef.requiredHediff != null)
                {
                    Hediff reqHediff = TM_Calc.GetLinkedHediff(this.Pawn, magicDef.requiredHediff);
                    if (reqHediff != null)
                    {
                        reqHediff.Severity -= ActualHediffCost(magicDef, this.MagicUser);
                        this.MagicUser.MagicUserXP += Mathf.Clamp((int)((magicDef.hediffXPFactor * this.MagicUser.xpGain * ModOptions.Settings.Instance.xpMultiplier) * magicDef.hediffCost),0,9999);
                    }
                    else
                    {
                        Log.Warning("" + this.Pawn.LabelShort + " attempted to use an ability requiring the hediff " + magicDef.requiredHediff.label + " but does not have the hediff; should never happen since we required the hediff to use the ability.");
                    }
                }
                if (magicDef.requiredNeed != null)
                {
                    var nd = body.needs?.TryGetNeed(magicDef.requiredNeed);
                    if (nd != null)
                    {
                        if (nd is Need_Spirit spirit && ClassProgression.SpiritRebirthEnergy.Marked(this.Pawn))
                            spirit.SpendSpirit(ActualNeedCost(magicDef, this.MagicUser), deferCollapse: true);
                        else nd.CurLevel -= ActualNeedCost(magicDef, this.MagicUser);
                        this.MagicUser.MagicUserXP += Mathf.Clamp((int)((magicDef.needXPFactor * this.MagicUser.xpGain * ModOptions.Settings.Instance.xpMultiplier) * magicDef.needCost),0,9999);
                    }
                    else
                    {
                        Log.Warning("" + this.Pawn.LabelShort + " attempted to use an ability requiring the need " + magicDef.requiredNeed.label + " but does not have the need; should never happen since we required the need to use the ability.");
                    }
                }
                if((magicDef.requiredInspiration != null || magicDef.requiresAnyInspiration) && magicDef.consumesInspiration)
                {
                    if (body.mindState?.inspirationHandler != null && body.Inspiration != null)
                    {
                        body.mindState.inspirationHandler.EndInspiration(body.Inspiration);
                    }
                }
                bool isFacelessStamina = this.MagicUser?.Mana == null
                    && this.Pawn?.story?.traits != null
                    && TorannMagicDefOf.Faceless != null
                    && this.Pawn.story.traits.HasTrait(TorannMagicDefOf.Faceless);
                string castResId = magicDef.bloodCost != 0 ? "TM_BloodHD"
                    : magicDef.requiredHediff != null ? magicDef.requiredHediff.defName
                    : magicDef.requiredNeed != null ? magicDef.requiredNeed.defName
                    : isFacelessStamina ? "TM_Stamina"
                    : "TM_Mana";
                float castResCost = magicDef.bloodCost != 0 ? (100f * this.ActualBloodCost)
                    : magicDef.requiredHediff != null ? ActualHediffCost(magicDef, this.MagicUser)
                    : magicDef.requiredNeed != null ? ActualNeedCost(magicDef, this.MagicUser)
                    : isFacelessStamina ? magicDef.manaCost
                    : (this.MagicUser != null ? this.MagicUser.ActualManaCost(magicDef) : magicDef.manaCost);
                LocalTargetInfo castTarget = CoreBridge.ResolveAbilityTarget(this, this.Pawn);
                CoreBridge.NotifySpellCast(this.Pawn, this.magicDef, castTarget, castResId, castResCost);
                TMCastHistory.Record(
                    this.Pawn,
                    this.magicDef,
                    castTarget,
                    castResId,
                    castResCost,
                    TMCastHistory.IsAbilityAutocastExecution(this),
                    body);
                if (body != null && body.Spawned && body.Map != null)
                {
                    float aetherRippleCost = ComputeSpellAetherRippleStrength(this.Pawn, this.MagicUser, this.magicDef, castResCost);
                    AetherFlow.MapComponent_AetherFlow.For(body.Map)?.RecordSpellCastRipple(
                        body, castTarget.IsValid ? castTarget.Cell : body.Position, aetherRippleCost, this.magicDef);
                    AetherFlow.AetherTacticalCombatUtility.NotifyMageSpellCastInPocket(body, this.magicDef);
                    Visuals.TM_GpuSkillVfxDirector.NotifyAbilityActivated(body, this.magicDef, castTarget);
                }
                if(magicDef.chainedAbility != null)
                {
                    if (magicDef.chainedAbilityTraitRequirements != null && magicDef.chainedAbilityTraitRequirements.Count > 0)
                    {
                        foreach (TraitDef reqTrait in magicDef.chainedAbilityTraitRequirements)
                        {
                            if (Pawn.story.traits.allTraits.Any(t => t.def == reqTrait))
                            {
                                AddChainedAbility(magicDef);
                                break;
                            }
                        }
                    }
                    else
                    {
                        AddChainedAbility(magicDef);
                    }                    
                }
                if(magicDef.removeAbilityAfterUse)
                {
                    MagicUser.RemovePawnAbility(magicDef);
                }
                if(magicDef.abilitiesRemovedWhenUsed != null && magicDef.abilitiesRemovedWhenUsed.Count > 0)
                {
                    foreach(TMAbilityDef rem in magicDef.abilitiesRemovedWhenUsed)
                    {
                        this.MagicUser.RemovePawnAbility(rem);
                    }
                }
            }                       
            ClassProgression.ChaosDiscipline.RecordUse(this);
        }

        public static float ComputeSpellAetherRippleStrength(
            Pawn caster,
            CompAbilityUserMagic magicUser,
            TMAbilityDef magicDef,
            float fallbackResourceCost = 0f)
        {
            float baseStrength = magicDef != null && magicDef.manaCost > 0f
                ? Mathf.Max(magicDef.manaCost, magicUser != null ? magicUser.ActualManaCost(magicDef) : magicDef.manaCost)
                : Mathf.Clamp(fallbackResourceCost * 0.01f, 0.08f, 0.65f);

            if (caster != null
                && ClassProgression.ClassIdentity.TryGetState(caster, out var progState)
                && progState != null
                && progState.HasAscendedDiscipline)
            {
                baseStrength *= 1.20f;
            }

            return Mathf.Clamp(baseStrength, 0.05f, 0.90f);
        }

        private void AddChainedAbility(TMAbilityDef magicDef)
        {
            this.MagicUser.TryAddPawnAbility(magicDef.chainedAbility);
            bool expires = false;
            int expireTicks = -1;
            if (magicDef.chainedAbilityExpiresAfterTicks >= 0)
            {
                expires = true;
                expireTicks = magicDef.chainedAbilityExpiresAfterTicks;
            }
            else if (magicDef.chainedAbilityExpiresAfterCooldown)
            {
                expires = true;
                expireTicks = this.CooldownTicksLeft;
            }
            if (expires)
            {
                CompAbilityUserMagic.ChainedMagicAbility cab = new CompAbilityUserMagic.ChainedMagicAbility(magicDef.chainedAbility, expireTicks, expires);
                this.MagicUser.chainedAbilitiesList.Add(cab);
            }
        }

        public override string PostAbilityVerbCompDesc(VerbProperties_Ability verbDef)
        {
            string result = "";
            StringBuilder stringBuilder = new StringBuilder();
            TMAbilityDef magicAbilityDef = (TMAbilityDef)verbDef.abilityDef;
            bool flag = magicAbilityDef != null;
            if (flag)
            {
                string text = "";
                string text2 = "";
                string text3 = "";
                float num = 0;
                float num2 = 0;
                
               
                if (magicAbilityDef == TorannMagicDefOf.TM_Teleport)
                {
                    num = this.MagicUser.ActualManaCost(magicDef)*100;
                    MagicPowerSkill mps2 = this.MagicUser.MagicData.MagicPowerSkill_Teleport.FirstOrDefault((MagicPowerSkill x) => x.label == "TM_Teleport_ver");
                    MagicPowerSkill mps1 = this.MagicUser.MagicData.MagicPowerSkill_Teleport.FirstOrDefault((MagicPowerSkill x) => x.label == "TM_Teleport_pwr");
                    int pwrVal = mps1?.level ?? 0;
                    int verVal = mps2?.level ?? 0;
                    if (TM_Calc.HasCantrips(this.Pawn, this.MagicUser))
                    {
                        var cantrips = this.MagicUser.MagicData.MagicPowerSkill_Cantrips;
                        pwrVal = Mathf.Max(pwrVal, (cantrips.FirstOrDefault(s => s.label == "TM_Cantrips_pwr")?.level ?? 0) / 5);
                        verVal = Mathf.Max(verVal, (cantrips.FirstOrDefault(s => s.label == "TM_Cantrips_ver")?.level ?? 0) / 5);
                    }
                    num2 = 80 + (pwrVal * 20) + (verVal * 20);
                    text2 = "TM_AbilityDescPortalTime".Translate(
                        num2.ToString()
                    );
                }
                else if (magicAbilityDef == TorannMagicDefOf.TM_SummonMinion)
                {
                    num = this.MagicUser.ActualManaCost(magicDef)*100;
                    MagicPowerSkill mps1 = this.MagicUser.MagicData.MagicPowerSkill_SummonMinion.FirstOrDefault((MagicPowerSkill x) => x.label == "TM_SummonMinion_ver");
                    int verVal = mps1?.level ?? 0;
                    if (TM_Calc.HasCantrips(this.Pawn, this.MagicUser))
                    {
                        var cantrips = this.MagicUser.MagicData.MagicPowerSkill_Cantrips;
                        verVal = Mathf.Max(verVal, (cantrips.FirstOrDefault(s => s.label == "TM_Cantrips_ver")?.level ?? 0) / 5);
                    }
                    num2 = 1200 + (600 * verVal);
                    text2 = "TM_AbilityDescSummonDuration".Translate(
                        num2.ToString()
                    );
                }
                else if (magicAbilityDef == TorannMagicDefOf.TM_SummonPylon)
                {
                    num = this.MagicUser.ActualManaCost(magicDef)*100;
                    MagicPowerSkill mps1 = this.MagicUser.MagicData.MagicPowerSkill_SummonPylon.FirstOrDefault((MagicPowerSkill x) => x.label == "TM_SummonPylon_ver");
                    num2 = 240 + (120 * mps1.level);
                    text2 = "TM_AbilityDescSummonDuration".Translate(
                        num2.ToString()
                    );
                }
                else if (magicAbilityDef == TorannMagicDefOf.TM_SummonExplosive)
                {
                    num = this.MagicUser.ActualManaCost(magicDef) * 100;
                    MagicPowerSkill mps1 = this.MagicUser.MagicData.MagicPowerSkill_SummonExplosive.FirstOrDefault((MagicPowerSkill x) => x.label == "TM_SummonExplosive_ver");
                    num2 = 240 + (120 * mps1.level);
                    text2 = "TM_AbilityDescSummonDuration".Translate(
                        num2.ToString()
                    );
                }
                else if (magicAbilityDef == TorannMagicDefOf.TM_SummonElemental)
                {
                    num = this.MagicUser.ActualManaCost(magicDef) * 100;
                    MagicPowerSkill mps1 = this.MagicUser.MagicData.MagicPowerSkill_SummonElemental.FirstOrDefault((MagicPowerSkill x) => x.label == "TM_SummonElemental_ver");
                    num2 = 30 + (15 * mps1.level);
                    text2 = "TM_AbilityDescSummonDuration".Translate(
                        num2.ToString()
                    );
                }
                else if (magicAbilityDef == TorannMagicDefOf.TM_PsychicShock)
                {
                    num = this.MagicUser.ActualManaCost(magicDef) * 100;
                    num2 = this.MagicUser.Pawn.GetStatValue(StatDefOf.PsychicSensitivity, false);
                    text3 = "TM_PsychicSensitivity".Translate(
                        num2.ToString()
                    );
                }
                else
                {
                    num = this.MagicUser.ActualManaCost(magicDef) * 100;
                }

                if (this.Pawn.story.traits.HasTrait(TorannMagicDefOf.Faceless))
                {                    
                    text = "TM_AbilityDescBaseStaminaCost".Translate(
                        (magicAbilityDef.manaCost * 100).ToString("n1")
                    ) + "\n" + "TM_AbilityDescAdjustedStaminaCost".Translate(
                        (magicDef.manaCost * 100).ToString("n1")
                    );
                }
                else if (magicAbilityDef.requiredHediff != null)
                {
                    text = "TM_AbilityDescBaseResourceCost".Translate(magicAbilityDef.requiredHediff.label,
                        ((magicAbilityDef.hediffCost).ToString("n2"))
                    ) + "\n" + "TM_AbilityDescAdjustedResourceCost".Translate(magicAbilityDef.requiredHediff.label,
                        (ActualHediffCost(magicAbilityDef, this.MagicUser).ToString("n2"))
                    );
                }
                else if (magicAbilityDef.requiredNeed != null)
                {
                    text = "TM_AbilityDescBaseResourceCost".Translate(magicAbilityDef.requiredNeed.label,
                        (magicAbilityDef.needCost).ToString("n2")
                    ) + "\n" + "TM_AbilityDescAdjustedResourceCost".Translate(magicAbilityDef.requiredNeed.label,
                        (ActualNeedCost(magicAbilityDef, MagicUser).ToString("n2"))
                    );
                }
                else
                {
                    text = "TM_AbilityDescBaseManaCost".Translate(
                        (magicAbilityDef.manaCost * 100).ToString("n1")
                    ) + "\n" + "TM_AbilityDescAdjustedManaCost".Translate(
                        num.ToString("n1")
                    );
                }

                if(magicAbilityDef == TorannMagicDefOf.TM_IgniteBlood || magicAbilityDef == TorannMagicDefOf.TM_BloodShield || magicAbilityDef == TorannMagicDefOf.TM_BloodForBlood || 
                    magicAbilityDef == TorannMagicDefOf.TM_Rend || magicAbilityDef == TorannMagicDefOf.TM_Rend_I || magicAbilityDef == TorannMagicDefOf.TM_Rend_II || magicAbilityDef == TorannMagicDefOf.TM_Rend_III ||
                    magicAbilityDef == TorannMagicDefOf.TM_BloodMoon || magicAbilityDef == TorannMagicDefOf.TM_BloodMoon_I || magicAbilityDef == TorannMagicDefOf.TM_BloodMoon_II || magicAbilityDef == TorannMagicDefOf.TM_BloodMoon_III)
                {
                    num = this.ActualBloodCost * 100;
                    text = "TM_AbilityDescBaseBloodCost".Translate(
                    (magicAbilityDef.bloodCost * 100).ToString("n1")
                    ) + "\n" + "TM_AbilityDescAdjustedBloodCost".Translate(
                        num.ToString("n1")
                    );
                }

                int maxCastingTicks = Compatibility.AbilityTiming.MaxCastingTicks(this);
                int rawCastingTicks = (int)((magicAbilityDef.MainVerb?.SecondsToRecharge ?? 0f) * GenTicks.TicksPerRealSecond);
                float cooldownMultiplier = EffectiveCooldownMultiplier;
                if(cooldownMultiplier != 1f || maxCastingTicks != rawCastingTicks)
                {
                    string cdLine = "TM_AdjustedCooldown".Translate(
                        ((maxCastingTicks * cooldownMultiplier)/60f).ToString("0.00")
                    );
                    text3 = string.IsNullOrEmpty(text3) ? cdLine : (text3 + "\n" + cdLine);
                }
                if (magicAbilityDef.MainVerb != null && magicAbilityDef.MainVerb.warmupTime > 0f)
                {
                    float warmupFactor = Compatibility.AbilityTiming.WarmupMultiplier
                        * ClassProgression.FiniteSkillEffects.Warmup(this.Pawn, magicAbilityDef.defName);
                    float effWarmup = magicAbilityDef.MainVerb.warmupTime * warmupFactor;
                    string wuLabel = "TM_WikiStat_Warmup".CanTranslate() ? "TM_WikiStat_Warmup".Translate().ToString() : "Warmup";
                    string wuVal = "TM_WikiSeconds".CanTranslate() ? "TM_WikiSeconds".Translate(effWarmup.ToString("0.00")).ToString() : (effWarmup.ToString("0.00") + "s");
                    string wuLine = wuLabel + ": " + wuVal;
                    text3 = string.IsNullOrEmpty(text3) ? wuLine : (text3 + "\n" + wuLine);
                }

                if(magicAbilityDef == TorannMagicDefOf.TM_Firebolt)
                {
                    text2 = "TM_BonusDamage".Translate(
                        Mathf.RoundToInt((float)magicAbilityDef.MainVerb.defaultProjectile.projectile.GetDamageAmount(1, null) / 3f * (float)this.MagicUser.MagicData.MagicPowerSkill_Firebolt.FirstOrDefault((MagicPowerSkill x) => x.label == "TM_Firebolt_pwr").level)
                    );
                }

                bool flag2 = text != "";
                if (flag2)
                {
                    stringBuilder.AppendLine(text);
                }
                bool flag3 = text2 != "";
                if (flag3)
                {
                    stringBuilder.AppendLine(text2);
                }
                bool flag4 = text3 != "";
                if(flag4)
                {
                    stringBuilder.AppendLine(text3);
                }
                result = stringBuilder.ToString();
            }
            return result;
        }

        public override bool CanCastPowerCheck(AbilityContext context, out string reason)
        {
            if (!ClassProgression.WeatherMageProgression.AllowsCast(Pawn, this))
            {
                reason = "TM_ProgressionWeatherUnavailable".Translate();
                return false;
            }
            if (!ClassProgression.SpiritRebirthCasting.Allows(Pawn, Def))
            {
                reason = "TM_SpiritRebirthCastUnavailable".Translate();
                return false;
            }
            if (ClassProgression.SpiritRebirthEnergy.Marked(Pawn) && magicDef?.requiredNeed == TorannMagicDefOf.TM_SpiritND)
            {
                var spirit = ClassProgression.SpiritRebirthEnergy.Need(Pawn);
                float cost = ActualNeedCost(magicDef, MagicUser);
                if (spirit == null || float.IsNaN(cost) || float.IsInfinity(cost) || cost < 0f || spirit.CurLevel < cost)
                {
                    reason = "TM_SpiritRebirthCastUnavailable".Translate();
                    return false;
                }
            }
            // Independent legacy NPC profiles also enter here, even when their
            // subsequent UseAbility call uses Player context. Manual checks stay unchanged.
            if (!TMDefs.TM_AutocastDefaults.AllowsContext(base.Def as TMAbilityDef, context))
            {
                reason = "Manual cast only";
                return false;
            }
            bool flag = base.CanCastPowerCheck(context, out reason);
            bool result;
            if (flag)
            {
                if (AetherFlow.AetherTacticalCombatUtility.BlocksSpellCast(base.Pawn, this, out string aetherBlockReason))
                {
                    reason = aetherBlockReason;
                    return false;
                }
                reason = "";
                TMAbilityDef tmAbilityDef;
                bool flag1 = base.Def != null && (tmAbilityDef = (base.Def as TMAbilityDef)) != null;
                if (flag1)
                {
                    bool flag4 = this.MagicUser.Mana != null;
                    if (flag4)
                    {
                        bool flag5 = magicDef.manaCost > 0f && this.ActualManaCost > this.MagicUser.Mana.CurLevel;
                        if (flag5)
                        {
                            reason = "TM_NotEnoughMana".Translate(
                                base.Pawn.LabelShort
                            );
                            result = false;
                            return result;
                        }
                        if (magicDef.staminaCost > 0f)
                        {
                            CompAbilityUserMight compMight = base.Pawn.GetCompAbilityUserMight();
                            if(compMight != null && compMight.Stamina != null)
                            {
                                if(magicDef.staminaCost > compMight.Stamina.CurLevel)
                                {
                                    reason = "TM_NotEnoughStamina".Translate(
                                    base.Pawn.LabelShort
                                    );
                                    result = false;
                                    return result;
                                }
                            }
                        }
                        if (magicDef.bloodCost > 0f)
                        {
                            bool flag6 = this.MagicUser.Pawn.health.hediffSet.HasHediff(HediffDef.Named("TM_BloodHD"), false) ? (this.ActualBloodCost * 100) > this.MagicUser.Pawn.health.hediffSet.GetFirstHediffOfDef(HediffDef.Named("TM_BloodHD"), false).Severity : true;
                            if (flag6)
                            {
                                reason = "TM_NotEnoughBlood".Translate(
                                    base.Pawn.LabelShort
                                );
                                result = false;
                                return result;
                            }
                        }
                        bool flagMute = this.MagicUser.Pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_MuteHD);
                        if(flagMute)
                        {
                            reason = "TM_CasterMute".Translate(
                                base.Pawn.LabelShort
                            );
                            result = false;
                            return result;
                        }
                        bool flagNeed = magicDef.requiredNeed != null; ;
                        if(flagNeed)
                        {
                            if (this.MagicUser.Pawn.needs.TryGetNeed(magicDef.requiredNeed) != null)
                            {
                                if(this.MagicUser.Pawn.needs.TryGetNeed(magicDef.requiredNeed).CurLevel < ActualNeedCost(magicDef, MagicUser))
                                {
                                    reason = "TM_NotEnoughEnergy".Translate(
                                        base.Pawn.LabelShort,
                                        magicDef.requiredNeed.label
                                    );
                                    result = false;
                                    return result;
                                }
                                //passes need requirements
                            }
                            else
                            {
                                reason = "TM_NoRequiredNeed".Translate(
                                    base.Pawn.LabelShort,
                                    magicDef.requiredNeed.label
                                );
                                result = false;
                                return result;
                            }
                        }

                        bool flagHediff = magicDef.requiredHediff != null;
                        if (flagHediff)
                        {
                            Hediff reqHediff = TM_Calc.GetLinkedHediff(base.Pawn, magicDef.requiredHediff);
                            if (reqHediff != null)
                            {
                                if (reqHediff.Severity < ActualHediffCost(magicDef, MagicUser))
                                {
                                    reason = "TM_NotEnoughEnergy".Translate(
                                        base.Pawn.LabelShort,
                                        magicDef.requiredHediff.label
                                    );
                                    result = false;
                                    return result;
                                }
                                //passes hediff requirements
                            }
                            else
                            {
                                reason = "TM_NoRequiredHediff".Translate(
                                    base.Pawn.LabelShort,
                                    magicDef.requiredHediff.label
                                );
                                result = false;
                                return result;
                            }                            
                        }

                        bool flagInspiration = magicDef.requiredInspiration != null;
                        if (flagInspiration)
                        {
                            if (base.Pawn.mindState != null && base.Pawn.mindState.inspirationHandler != null && base.Pawn.InspirationDef != null && base.Pawn.mindState.inspirationHandler.CurStateDef == magicDef.requiredInspiration)
                            {
                                //passes hediff requirements
                            }
                            else
                            {
                                reason = "TM_NoRequiredInspiration".Translate(
                                        base.Pawn.LabelShort,
                                        magicDef.requiredInspiration.label
                                    );
                                result = false;
                                return result;
                            }
                        }

                        if (magicDef.requiresAnyInspiration)
                        {
                            if (!base.Pawn.Inspired)
                            {
                                reason = "TM_NotInspired".Translate(
                                        base.Pawn.LabelShort
                                    );
                                result = false;
                                return result;
                            }
                        }
                    }
                    else if (this.Pawn.story.traits.HasTrait(TorannMagicDefOf.Faceless))
                    {
                        CompAbilityUserMight mightComp = this.Pawn.GetCompAbilityUserMight();
                        bool flag7 = mightComp != null && mightComp.Stamina != null && magicDef.manaCost > 0f && this.magicDef.manaCost > mightComp.Stamina.CurLevel;
                        if (flag7)
                        {
                            reason = "TM_NotEnoughStamina".Translate(
                            base.Pawn.LabelShort
                            );
                            result = false;
                            return result;
                        }
                    }
                    TMAbilityDef tmad = this.magicDef;
                    if (tmad != null && tmad.requiredWeaponsOrCategories != null && tmad.IsRestrictedByEquipment(this.Pawn))
                    {
                        reason = "TM_IncompatibleWeaponType".Translate(
                            base.Pawn.LabelShort,
                            tmad.label);
                        return false;
                    }
                    //if (magicDef == TorannMagicDefOf.TM_HarvestPassion && !Pawn.Inspired)
                    //{
                    //    reason = "TM_MustHaveInspiration".Translate(
                    //            base.Pawn.LabelShort,
                    //            magicDef.label
                    //        );
                    //    result = false;
                    //    return result;
                    //}
                }
                List<Apparel> wornApparel = base.Pawn.apparel.WornApparel;
                for (int i = 0; i < wornApparel.Count; i++)
                {
                    if (!wornApparel[i].AllowVerbCast(this.Verb) &&
                        (this.magicDef.defName == "TM_LightningCloud" || this.magicDef.defName == "Laser_LightningBolt" || this.magicDef.defName == "TM_LightningStorm" || this.magicDef.defName == "TM_EyeOfTheStorm" ||
                        this.magicDef.defName.Contains("Laser_FrostRay") || this.magicDef.defName == "TM_Blizzard" || this.magicDef.defName == "TM_Snowball" || this.magicDef.defName == "TM_Icebolt" ||
                        this.magicDef.defName == "TM_Firestorm" || this.magicDef.defName == "TM_Fireball" || this.magicDef.defName == "TM_Fireclaw" || this.magicDef.defName == "TM_Firebolt" ||
                        this.magicDef.defName.Contains("TM_MagicMissile") ||
                        this.magicDef.defName.Contains("TM_DeathBolt") ||
                        this.magicDef.defName.Contains("TM_ShadowBolt") ||
                        this.magicDef.defName == "TM_BloodForBlood" || this.magicDef.defName == "TM_IgniteBlood" ||
                        this.magicDef.defName == "TM_Poison" ||
                        this.magicDef == TorannMagicDefOf.TM_ChainLightning ||
                        this.magicDef == TorannMagicDefOf.TM_ArcaneBolt ||
                        this.magicDef == TorannMagicDefOf.TM_LightLance ||
                        this.magicDef.defName == "TM_LightLance") )
                    {
                        reason = "TM_ShieldBlockingPowers".Translate(
                            base.Pawn.Label,
                            wornApparel[i].Label
                        );
                        return false;
                    }
                }
                result = true;
                
            }
            else
            {
                result = false;
            }
            return result;

        }

        public new Command_PawnAbility GetGizmo()
        {
            Command_PawnAbility command_PawnAbility = new Command_PawnAbility(AbilityUser, this, CooldownTicksLeft)
            {
                verb = Verb,
                defaultLabel = this.magicDef.LabelCap,
                Order = 9999
            };
            command_PawnAbility.curTicks = CooldownTicksLeft;
            StringBuilder stringBuilder = new StringBuilder();
            stringBuilder.AppendLine(magicDef.GetDescription());
            stringBuilder.AppendLine(PostAbilityVerbCompDesc(Verb.UseAbilityProps));
            command_PawnAbility.defaultDesc = stringBuilder.ToString();
            stringBuilder = null;
            command_PawnAbility.targetingParams = magicDef.MainVerb.targetParams;
            command_PawnAbility.icon = magicDef.uiIcon;
            command_PawnAbility.action = delegate (LocalTargetInfo target)
            {
                LocalTargetInfo target2 = GenCollection.FirstOrFallback<LocalTargetInfo>(GenUI.TargetsAt(UI.MouseMapPosition(), Verb.verbProps.targetParams, false, null), target);
                TryCastAbility(AbilityContext.Player, target2);
            };
            string reason = "";
            if (!CanCastPowerCheck(AbilityContext.Player, out reason))
            {
                command_PawnAbility.Disable(reason);
            }
            return command_PawnAbility;
        }
    }
}
