using System;
using System.Collections.Generic;
using System.Linq;
using Verse;
using RimWorld;
using UnityEngine;
using Verse.AI;
using Verse.AI.Group;
using AbilityUser;
using TorannMagic.TMDefs;
using HarmonyLib;

namespace TorannMagic.Golems
{
    public class CompGolem : ThingComp, IThingHolder
	{
        //saved
        public int age = 0;
        private int nextActionTick = 0;
        public int actionTickAverage80 = 300;
        public IntVec3 dormantPosition = IntVec3.Zero;
        public Map dormantMap = null;
        public Building_TMGolemBase dormantThing;
        public Rot4 dormantRotation;        

        public Thing threatTarget = null;
        public float threatRange = 40f;
        public Pawn pawnMaster = null;
        public bool followsMaster = true;
        public bool followsMasterDrafted = false;
        public bool remainDormantWhenUpgrading = true;
        public bool useAbilitiesWhenDormant = true;
        public bool checkThreatPath = false;

        public float minEnergyPctForAbilities = .2f;
        public float energyPctShouldRest = .1f;
        public float energyPctShouldAwaken = 1f;
        private Name golemName = NameTriple.FromString("Blank");
        public Name GolemName
        {
            get
            {
                if(golemName == null)
                {
                    golemName = NameTriple.FromString("Blank");
                }
                if(golemName.ToString() == "")
                {
                    golemName = NameTriple.FromString("Blank");
                }
                return golemName;
            }
            set
            {
                golemName = value;
            }
        }

        public List<TM_GolemAbility> abilityList = new List<TM_GolemAbility>();

        ThingOwner innerContainer;

        private TM_Golem golem;  

        public Thing ActiveThreat
        {
            get
            {
                if(threatTarget != null)
                {
                    if (threatTarget is Pawn p)
                    {
                        if(p.DestroyedOrNull() || p.Dead || p.Downed || p.Map == null)
                        {
                            threatTarget = null;
                        }
                    }
                }
                return threatTarget;
            }
        }

        public bool TargetIsValid(Thing source, LocalTargetInfo target)
        {
            if (target == null)
            {
                return false;
            }
            if (target.HasThing)
            {
                Thing targetThing = target.Thing;
                if (targetThing.DestroyedOrNull())
                {
                    return false;
                }
                if (!targetThing.Spawned)
                {
                    return false;
                }
                if (target.Thing.Map != source.Map)
                {
                    return false;
                }
                if (targetThing is Pawn p)
                {
                    if (p.Dead || p.Downed)
                    {
                        return false;
                    }
                    if (!GenHostility.HostileTo(source, targetThing))
                    {
                        return false;
                    }
                    if (!target.Cell.InAllowedArea(Pawn))
                    {
                        return false;
                    }
                    if (!p.CanReach(source, PathEndMode.ClosestTouch, Danger.Deadly, false, false, TraverseMode.ByPawn))
                    {
                        return false;
                    }
                    return true;
                }
            }
            return false;
        }

        //unsaved variables
        private bool initialized = false;
        // Just woken: the energy need is still an old value until Initialize copies the workstation's energy
        public bool WaitsForEnergy => !initialized && InnerWorkstation != null;
        public bool shouldDespawn = false;
        public bool despawnNow = false;
        private int nextCollapseAttempt;
        private int abilityTick = 0;
        private int abilityBurstTick = 0;
        private int abilityMaxTicks = 0;
        private LocalTargetInfo abilityTarget = null;
        private TM_GolemAbility activeAbility = null;
        private AbilityTargetType abilityTargetType = AbilityTargetType.None;
        private Effecter effecter;
        private bool loadedAwake = false; // set by a load, used up by the next Initialize
        public bool JustLoaded => loadedAwake;

        public float EnergyCostModifier
        {
            get
            {
                float mod = 1f;
                foreach(TM_GolemUpgrade gu in Upgrades)
                {
                    if(gu.golemUpgradeDef.abilityModifiers != null)
                    {
                        mod += (gu.golemUpgradeDef.abilityModifiers.energyCostModifier * gu.currentLevel);
                    }
                }
                mod *= Extended.GolemEnchant.EnergyCostFactor(this);
                return mod;
            }
        }
        public float DurationModifier
        {
            get
            {
                float mod = 1f;
                foreach (TM_GolemUpgrade gu in Upgrades)
                {
                    if (gu.golemUpgradeDef.abilityModifiers != null)
                    {
                        mod += (gu.golemUpgradeDef.abilityModifiers.durationModifier * gu.currentLevel);
                    }
                }
                mod *= Extended.GolemEnchant.DurationFactor(this);
                return mod;
            }
        }
        public float DamageModifier
        {
            get
            {
                float mod = 1f;
                foreach (TM_GolemUpgrade gu in Upgrades)
                {
                    if (gu.golemUpgradeDef.abilityModifiers != null)
                    {
                        mod += (gu.golemUpgradeDef.abilityModifiers.damageModifier * gu.currentLevel);
                    }
                }
                mod *= Extended.GolemEnchant.DamageFactor(this);
                return mod;
            }
        }
        public float CooldownModifier
        {
            get
            {
                float mod = 1f;
                foreach (TM_GolemUpgrade gu in Upgrades)
                {
                    if (gu.golemUpgradeDef.abilityModifiers != null)
                    {
                        mod += (gu.golemUpgradeDef.abilityModifiers.cooldownModifier * gu.currentLevel);
                    }
                }
                mod *= Extended.GolemEnchant.CooldownFactor(this);
                return mod;
            }
        }
        public float ProcessingModifier
        {
            get
            {
                float mod = 1f;
                foreach (TM_GolemUpgrade gu in Upgrades)
                {
                    if (gu.golemUpgradeDef.abilityModifiers != null)
                    {
                        mod += (gu.golemUpgradeDef.abilityModifiers.processingModifier * gu.currentLevel);
                    }
                }
                return mod;
            }
        }
        public float HealingModifier
        {
            get
            {
                float mod = 1f;
                foreach (TM_GolemUpgrade gu in Upgrades)
                {
                    if (gu.golemUpgradeDef.abilityModifiers != null)
                    {
                        mod += (gu.golemUpgradeDef.abilityModifiers.healingModifier * gu.currentLevel);
                    }
                }
                return mod;
            }
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look<bool>(ref this.shouldDespawn, "shouldDespawn", false);
            Scribe_Values.Look<int>(ref this.age, "age", 0);
            Scribe_Deep.Look<TM_Golem>(ref this.golem, "golem");
            Scribe_Deep.Look(ref innerContainer, "innerContainer", this);
            // A golem that has just woken picks its workstation up on its next tick.
            // Until then only this reference connects the two.
            Scribe_References.Look<Building_TMGolemBase>(ref this.dormantThing, "dormantThing");
            Scribe_Values.Look<int>(ref this.actionTickAverage80, "actionTickAverage80", 300);
            Scribe_Values.Look<Rot4>(ref this.dormantRotation, "dormantRotation", Rot4.South, false);
            Scribe_Values.Look<IntVec3>(ref this.dormantPosition, "dormantPosition", default(IntVec3));
            Scribe_References.Look<Map>(ref this.dormantMap, "dormantMap");
            Scribe_References.Look<Pawn>(ref this.pawnMaster, "pawnMaster");
            Scribe_Values.Look<bool>(ref this.followsMaster, "followsMaster", false);
            Scribe_Values.Look<bool>(ref this.followsMasterDrafted, "followsMasterDrafted", false);
            Scribe_Values.Look<float>(ref this.threatRange, "threatRange", 40f);
            Scribe_References.Look<Thing>(ref this.threatTarget, "threatTarget");
            Scribe_Values.Look<float>(ref this.energyPctShouldRest, "energyPctShouldRest", .1f);
            Scribe_Values.Look<float>(ref this.minEnergyPctForAbilities, "minEnergyForAbilities", .2f);
            Scribe_Values.Look<float>(ref this.energyPctShouldAwaken, "energyPctShouldAwaken", 1f);
            Scribe_Deep.Look<Name>(ref this.golemName, "golemName");
            Extended.GolemUpgradeFlag.Expose(this);
            // Only an awake golem carries its workstation; a resting one is inside it
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                loadedAwake = innerContainer != null && InnerWorkstation != null;
            }
        }

        public override string CompInspectStringExtra() => Extended.GolemRuneplate.InspectLine(this, parent);

        public bool AbilityActive => abilityTick <= abilityMaxTicks;

        public LocalTargetInfo AbilityTarget => abilityTarget;
        public TM_GolemAbility ActiveAbility => activeAbility;
        public Need_GolemEnergy Energy => Pawn.needs.TryGetNeed(TorannMagicDefOf.TM_GolemEnergy) as Need_GolemEnergy;
        public bool HasEnergyForAbilities => Energy.CurEnergyPercent > minEnergyPctForAbilities;

        public ThingOwner GetDirectlyHeldThings()
        {
            return innerContainer;
        }

        public void GetChildHolders(List<IThingHolder> outChildren)
        {
            ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, GetDirectlyHeldThings());
        }

        public TM_Golem Golem
        {
            get
            {
                if (golem == null)
                {
                    golem = new TM_Golem(Pawn);
                }
                return golem;                
            }
            set => golem = value;
        }

        public List<TM_GolemUpgrade> Upgrades => Golem.upgrades;

        public CompProperties_Golem Props
        {
            get
            {
                return (CompProperties_Golem)this.props;
            }
        }

        public CompGolem()
        {
            innerContainer = new ThingOwner<Thing>(this);
        }

        private Pawn Pawn
        {
            get
            {
                Pawn pawn = this.parent as Pawn;
                bool flag = pawn == null;
                if (flag)
                {
                    Log.Error("pawn is null");
                }
                return pawn;
            }
        }

        public TMPawnGolem PawnGolem => Pawn as TMPawnGolem;

        public Building_TMGolemBase InnerWorkstation
        {
            get
            {
                if(dormantThing == null)
                {
                    foreach(Thing t in innerContainer)
                    {
                        if(t is Building_TMGolemBase tmGolemBase)
                        {
                            dormantThing = tmGolemBase;
                        }
                    }
                }
                return dormantThing;
            }
        }

        private bool ShouldDespawnNow
        {
            get
            {
                if(despawnNow)
                {
                    return true;
                }
                if(this.shouldDespawn)
                {
                    if(Pawn.Position == dormantPosition)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        protected virtual void Initialize()
        {
            PawnGolem.EnsureWorkSettings();
            // After a load the golem keeps its saved orders and settings
            if (loadedAwake)
            {
                if (dormantMap != Pawn.Map)
                {
                    this.shouldDespawn = false;
                }
                if (ActiveThreat == null || !threatTarget.Spawned || threatTarget.Map != Pawn.Map)
                {
                    threatTarget = null;
                }
            }
            else
            {
                this.shouldDespawn = false;
            }
            this.despawnNow = false;
            foreach(HediffDef hd in Golem.hediffs)
            {
                HealthUtility.AdjustSeverity(Pawn, hd, hd.initialSeverity);
            }
            if (Pawn.playerSettings != null && !loadedAwake)
            {
                if (InnerWorkstation.ThreatTarget != null && (InnerWorkstation.ThreatTarget.Position - Pawn.Position).LengthHorizontal <= threatRange)
                {
                    threatTarget = InnerWorkstation.ThreatTarget;
                }
                else
                {
                    threatTarget = null;
                }
            }
            actionTickAverage80 = 3 * Golem.processorEvaluationTicks;
            ClearHediffs();
            ApplyNeeds();
            ApplyUpgrades();
            ApplyDamages();            
            DeSpawnGolemWorkstation();             
            PawnGolem.PostGolemActivate();
            loadedAwake = false;
        }

        protected virtual void ClearHediffs()
        {
            foreach(TM_GolemUpgrade gu in Upgrades)
            {
                if(gu.golemUpgradeDef.hediff != null)
                {
                    Hediff hd = Pawn.health.hediffSet.GetFirstHediffOfDef(gu.golemUpgradeDef.hediff);
                    if (hd != null)
                    {
                        Pawn.health.RemoveHediff(hd);
                    }
                }
            }
        }

        protected virtual void ApplyNeeds()
        {
            Need_GolemEnergy need_ge = null;
            float savedLevel = 0f;
            if (Pawn.needs != null)
            {
                need_ge = Pawn.needs.TryGetNeed(TorannMagicDefOf.TM_GolemEnergy) as Need_GolemEnergy;
                if (need_ge != null)
                {
                    savedLevel = need_ge.CurLevel;
                    CompGolemEnergyHandler cgeh = InnerWorkstation.Energy;
                    if (cgeh != null)
                    {
                        need_ge.maxEnergy = cgeh.StoredEnergyMax;
                        need_ge.CurLevel = cgeh.StoredEnergy;
                        need_ge.energyEfficiency = cgeh.ConversionEfficiency;
                    }
                }
            }
            Extended.VesselUtil.OnApplyNeeds(this);
            // The workstation holds the energy from the last wake-up: after a load keep the golem's own
            if (loadedAwake && need_ge != null)
            {
                need_ge.CurLevel = Mathf.Min(savedLevel, need_ge.MaxLevel);
            }
        }

        protected virtual void ApplyUpgrades()
        {
            ApplyUpgradeParts();
            ApplyUpgradeHediffs();
            UpdateGolemStatus(true);
        }

        protected virtual void ApplyUpgradeParts()
        {
            List<BodyPartDef> potentialPartsToRemove = new List<BodyPartDef>();
            potentialPartsToRemove.Clear();
            List<BodyPartRecord> partsToRemove = Pawn.health.hediffSet.GetNotMissingParts().ToList();
            foreach(TM_GolemUpgrade gu in Upgrades)
            {
                if(gu.golemUpgradeDef.bodypart != null && gu.golemUpgradeDef.partRequiresUpgrade && !potentialPartsToRemove.Contains(gu.golemUpgradeDef.bodypart))
                {
                    potentialPartsToRemove.Add(gu.golemUpgradeDef.bodypart);                                       
                }
            }

            foreach (TM_GolemUpgrade gu in Upgrades)
            {
                if (gu.golemUpgradeDef.bodypart != null && gu.golemUpgradeDef.partRequiresUpgrade && potentialPartsToRemove.Contains(gu.golemUpgradeDef.bodypart) && gu.currentLevel > 0)
                {
                    potentialPartsToRemove.Remove(gu.golemUpgradeDef.bodypart);
                }
            }

            foreach (BodyPartRecord bpr in partsToRemove)
            {
                if (potentialPartsToRemove.Contains(bpr.def) && !Pawn.health.hediffSet.PartIsMissing(bpr))
                {
                    TM_Action.RemoveBodypart(Pawn, bpr);
                }
            }
            foreach (Hediff h in Pawn.health.hediffSet.hediffs)
            {
                if (h.Bleeding && h is Hediff_MissingPart)
                {
                    Traverse.Create(root: h).Field(name: "isFreshInt").SetValue(false);
                }
            }
        }

        protected virtual void ApplyUpgradeHediffs()
        {
            List<BodyPartRecord> bodyParts = Pawn.health.hediffSet.GetNotMissingParts().ToList();
            if(bodyParts != null)
            {
                foreach (BodyPartRecord record in bodyParts)
                {
                    foreach(TM_GolemUpgrade gu in Upgrades)
                    {
                        if(gu.currentLevel > 0 && gu.golemUpgradeDef.bodypart == record.def && gu.golemUpgradeDef.hediff != null)
                        {
                            Hediff hd = HediffMaker.MakeHediff(gu.golemUpgradeDef.hediff, Pawn, record);
                            hd.Severity = gu.golemUpgradeDef.hediff.initialSeverity + (gu.golemUpgradeDef.hediffSeverityPerLevel * gu.currentLevel);
                            Pawn.health.AddHediff(hd, record);
                        }
                    }
                }
            }
        }

        protected virtual void UpdateGolemStatus(bool forceClear = false)
        {
            bool abilitiesChanged = false;
            if(abilityList == null || forceClear)
            {
                abilityList = new List<TM_GolemAbility>();
                abilityList.Clear();
                abilitiesChanged = true;
            }

            (Pawn as TMPawnGolem).ValidRangedVerbs(forceClear);
            
            foreach(TM_GolemUpgrade gu in Upgrades)
            {
                if(gu.currentLevel > 0)
                {
                    if (gu.golemUpgradeDef.bodypart != null && Pawn.health.hediffSet.PartIsMissing(Pawn.def.race.body.AllParts.FirstOrDefault<BodyPartRecord>((BodyPartRecord x) => x.def == gu.golemUpgradeDef.bodypart)))
                    {
                        if (gu.golemUpgradeDef.ability != null)
                        {
                            TM_GolemAbility abilityToRemove = null;
                            foreach (TM_GolemAbility ability in abilityList)
                            {
                                if (ability.golemAbilityDef.defName == gu.golemUpgradeDef.ability.defName)
                                {
                                    abilityToRemove = ability;
                                }
                            }
                            if (abilityToRemove != null)
                            {
                                abilityList.Remove(abilityToRemove);
                                abilitiesChanged = true;
                            }
                        }
                        gu.currentLevel = 0;
                    } 
                    else
                    {
                        if (gu.golemUpgradeDef.ability != null)
                        {
                            TM_GolemAbility abilityToRemove = null;
                            bool abilityInList = false;
                            foreach (TM_GolemAbility ability in abilityList)
                            {
                                if (ability.golemAbilityDef.defName == gu.golemUpgradeDef.ability.defName)
                                {
                                    abilityToRemove = ability;
                                    abilityInList = true;
                                }
                            }
                            if (!abilityInList && gu.enabled)
                            {
                                abilityList.Add(new TM_GolemAbility(gu.golemUpgradeDef.ability, gu.currentLevel));
                                abilitiesChanged = true;
                            }
                            else if(abilityInList && !gu.enabled)
                            {
                                abilityList.Remove(abilityToRemove);
                                abilitiesChanged = true;
                            }
                        }
                    }
                }
            }
            if (abilitiesChanged && abilityList.Count > 1)
            {
                //sort by priority, lowest priority listed first
                abilityList.Sort((a, b) => a.golemAbilityDef.priority.CompareTo(b.golemAbilityDef.priority));
            }
        }

        protected virtual void ApplyDamages()
        {
            
        }

        protected virtual void DeSpawnGolemWorkstation()
        {
            if (!dormantThing.DestroyedOrNull() && dormantThing.Spawned)
            {
                if (Pawn.kindDef?.canMeleeAttack != false && dormantThing.ThreatTarget != null && (dormantThing.ThreatTarget.Position - Pawn.Position).LengthHorizontal <= threatRange)
                {
                    Job job = new Job(JobDefOf.AttackMelee, dormantThing.ThreatTarget);
                    Pawn.jobs.StartJob(job, JobCondition.InterruptForced);
                }
                innerContainer.TryAddOrTransfer(dormantThing.SplitOff(1), false);
            }
        }

        public override void CompTick()
        {
            // A gravship flight destroys the old ship map, and a rest place bound
            // to it cannot survive the trip (player report: the assigned rest spot
            // reset after landing). Re-point the rest place to the golem's current
            // spot; an assignment on a live map — e.g. the home base — is kept.
            if (this.dormantMap != null && this.dormantMap != Pawn.Map && !Find.Maps.Contains(this.dormantMap))
            {
                this.dormantMap = Pawn.Map;
                this.dormantPosition = Pawn.Position;
                this.dormantRotation = Pawn.Rotation;
            }
            if (this.age > 0)
            {
                if (!this.initialized && InnerWorkstation != null)
                {
                    Initialize();
                    this.initialized = true;
                }

                if (this.Pawn.Spawned && Pawn.Map != null)
                {
                    if (!this.Pawn.Downed)
                    {                       
                        if(AbilityActive && this.activeAbility != null)
                        {
                            UseAbility();
                        }
                        else if (Find.TickManager.TicksGame >= nextActionTick)
                        {
                            nextActionTick = Find.TickManager.TicksGame + Mathf.RoundToInt(Rand.Range(.8f, 1.2f) * actionTickAverage80 * ProcessingModifier);
                            UpdateGolemStatus();
                            TryUseAbilities();
                        }

                        if (Pawn.IsHashIntervalTick(605))
                        {
                            UpdateGolemancerStatus();
                        }

                        if (this.ShouldDespawnNow && !Pawn.IsBurning())
                        {
                            DeSpawnGolem();
                            this.shouldDespawn = false;
                        }
                        else if (Energy.CurLevel <= .1f && !Pawn.IsBurning())
                        {
                            ShutdownGolemLowPower();
                        }
                    }
                }                
            }
            age++;            
        }        

        public void UpdateGolemancerStatus()
        {
            if (pawnMaster.DestroyedOrNull() || pawnMaster.Dead) pawnMaster = null;
            var body = ClassProgression.GolemancerLifecycle.MasterBody(pawnMaster);
            var magic = body != null && ClassProgression.GolemancerLifecycle.KnowsGolemancy(pawnMaster)
                ? pawnMaster.GetCompAbilityUserMagic() : null;
            var ability = TorannMagicDefOf.TM_Golemancy;
            UpdateAugment(TorannMagicDefOf.TM_GolemancyPowerHD, magic?.MagicData.GetSkill_Power(ability));
            UpdateAugment(TorannMagicDefOf.TM_GolemancyEfficiencyHD, magic?.MagicData.GetSkill_Efficiency(ability));
            if (magic != null)
            {
                var link = body.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_GolemancyVersatilityHD);
                if (link == null)
                {
                    link = HediffMaker.MakeHediff(TorannMagicDefOf.TM_GolemancyVersatilityHD, body);
                    body.health.AddHediff(link);
                }
                link.TryGetComp<HediffComp_GolemBond>()?.Register(Pawn);
            }
        }

        private void UpdateAugment(HediffDef def, MagicPowerSkill rank)
        {
            var effect = Pawn.health.hediffSet.GetFirstHediffOfDef(def);
            if (rank == null)
            {
                if (effect != null) Pawn.health.RemoveHediff(effect);
            }
            else if (effect == null) HealthUtility.AdjustSeverity(Pawn, def, .5f + rank.level);
            else if (effect.Severity != .5f + rank.level) effect.Severity = .5f + rank.level;
        }

        public void UseAbility()
        {
            bool flag4 = this.effecter == null;
            if (flag4)
            {
                EffecterDef progressBar = EffecterDefOf.ProgressBar;
                this.effecter = progressBar.Spawn();
            }
            else
            {
                LocalTargetInfo localTargetInfo = Pawn;
                bool spawned2 = Pawn.Spawned;
                if (spawned2)
                {
                    this.effecter.EffectTick(Pawn, TargetInfo.Invalid);
                }
                MoteProgressBar mote = ((SubEffecter_ProgressBar)this.effecter.children[0]).mote;
                bool flag5 = mote != null;
                if (flag5)
                {
                    float value = (float)(this.abilityTick) / (float)this.abilityMaxTicks;
                    mote.progress = Mathf.Clamp01(value);
                    mote.offsetZ = -0.5f;                    
                }
            }
            if(this.activeAbility.golemAbilityDef.tickMote != null && Find.TickManager.TicksGame % this.activeAbility.golemAbilityDef.tickMoteFrequency == 0)
            {
                float angle = Rand.Range(0f, 360f);
                if(this.activeAbility.golemAbilityDef.tickMoteVelocityTowardsTarget != 0)
                {
                    angle = (Quaternion.AngleAxis(90, Vector3.up) * TM_Calc.GetVector(Pawn.DrawPos, abilityTarget.CenterVector3)).ToAngleFlat();
                }
                TM_MoteMaker.ThrowGenericMote(this.activeAbility.golemAbilityDef.tickMote, Pawn.DrawPos, Pawn.Map, this.activeAbility.golemAbilityDef.tickMoteSize,
                    this.activeAbility.golemAbilityDef.tickMote.mote.solidTime,
                    this.activeAbility.golemAbilityDef.tickMote.mote.fadeInTime,
                    this.activeAbility.golemAbilityDef.tickMote.mote.fadeOutTime,
                    Rand.Range(-50, 50),
                    this.activeAbility.golemAbilityDef.tickMoteVelocityTowardsTarget,
                    angle,
                    Rand.Range(0, 360));
            }
            if(this.abilityTick >= activeAbility.golemAbilityDef.warmupTicks)
            {
                if(abilityBurstTick <= 0)
                {
                    abilityBurstTick = Mathf.RoundToInt((float)activeAbility.golemAbilityDef.ticksBetweenBurstShots/DamageModifier);
                    if (activeAbility.golemAbilityDef.effects != null)
                    {
                        foreach (CompProperties_GolemAbilityEffect effectDef in activeAbility.golemAbilityDef.effects)
                        {
                            if (effectDef.CanApplyOn(abilityTarget, Pawn, activeAbility.golemAbilityDef))
                            {                               
                                effectDef.Apply(abilityTarget, Pawn, activeAbility.golemAbilityDef, activeAbility.currentLevel, DamageModifier);
                            }
                            else
                            {
                                this.abilityTick = this.abilityMaxTicks;
                            }                            
                        }
                    }
                }
                abilityBurstTick--;
            }
            this.abilityTick++;
            if(this.abilityTick > this.abilityMaxTicks)
            {
                EndActiveAbility();
            }
        }

        public void EndActiveAbility()
        {            
            this.abilityMaxTicks = 0;
            this.abilityTick = 0;
            this.activeAbility = null;
            this.abilityBurstTick = 0;            
            this.effecter?.Cleanup();
        }

        // A golem that ran out of energy must walk to its rest spot before shutting
        // down; collapsing wherever it stands crushes any storage or furniture
        // underfoot (workshop report). Only a home that can never be reached falls
        // back to an on-the-spot shutdown, which places the dormant golem on a
        // clear cell instead of wiping the one it stands on.
        private void ShutdownGolemLowPower()
        {
            if (this.despawnNow)
            {
                return;
            }
            Map map = Pawn.Map;
            if (map == null || !this.dormantPosition.IsValid || this.dormantMap != map
                || !this.dormantPosition.Walkable(map) || !this.dormantPosition.Standable(map))
            {
                this.despawnNow = true;
                return;
            }
            this.shouldDespawn = true;
            Job cur = Pawn.CurJob;
            if (cur != null && (cur.def == TorannMagicDefOf.JobDriver_GolemDespawn
                || (cur.def == JobDefOf.Goto && cur.targetA.Cell == this.dormantPosition)))
            {
                return;
            }
            if (Pawn.Drafted || !Pawn.CanReach(this.dormantPosition, PathEndMode.ClosestTouch, Danger.Deadly))
            {
                // Player orders win, and the despawn job giver retries on its own
                // once a path to the rest spot opens.
                return;
            }
            Job job = JobMaker.MakeJob(TorannMagicDefOf.JobDriver_GolemDespawn, this.dormantPosition);
            job.locomotionUrgency = LocomotionUrgency.Sprint;
            Pawn.jobs.StartJob(job, JobCondition.InterruptForced);
        }

        public void DeSpawnGolem()
        {
            int now = Find.TickManager.TicksGame;
            if (now < nextCollapseAttempt) return;
            var map = Pawn.Map;
            var station = InnerWorkstation;
            var defToPlace = station?.def ?? TM_GolemUtility.GetGolemDefFromThing(Pawn)?.golemWorkstationDef;
            if (map == null || defToPlace == null) return;
            var despawnPos = SafeCollapseCell(map, defToPlace);
            if (!despawnPos.IsValid)
            {
                despawnNow = true;
                nextCollapseAttempt = now + 60;
                return;
            }
            Extended.VesselUtil.OnDeSpawnGolem(this);
            Extended.CompCrabCarrier.Notify_GoingDormant(Pawn);
            for(int i =0; i < 4; i++)
            {
                Vector3 rndPos = dormantPosition.ToVector3Shifted();
                rndPos.x += Rand.Range(-1f, 1f);
                rndPos.z += Rand.Range(-1f, 1f);
                FleckMaker.ThrowSmoke(rndPos, Pawn.Map, Rand.Range(.6f, 1.2f));
            }
            if (ModOptions.Settings.Instance.golemScreenShake)
            {
                Find.CameraDriver.shaker.DoShake(.25f);
            }
            Building_TMGolemBase spawnedThing = null;
            if (station != null)
            {
                if (!GenPlace.TryPlaceThing(station, despawnPos, map, ThingPlaceMode.Direct, null, null, dormantRotation)) return;
                spawnedThing = station;
            }
            else
            {
                ThingDef stuff = null;
                if (defToPlace.MadeFromStuff)
                {
                    var rawStuff = TM_GolemUtility.GetGolemDefFromThing(Pawn)?.golemStuff;
                    bool validStuff = rawStuff != null
                        && rawStuff.IsStuff
                        && (defToPlace.stuffCategories == null
                            || rawStuff.stuffProps?.categories?.Any(c => defToPlace.stuffCategories.Contains(c)) == true);
                    stuff = validStuff ? rawStuff : GenStuff.DefaultStuffFor(defToPlace);
                }
                spawnedThing = (Building_TMGolemBase)ThingMaker.MakeThing(defToPlace, stuff);
                spawnedThing.SetFaction(Pawn.Faction);
                GenSpawn.Spawn(spawnedThing, despawnPos, map, dormantRotation, WipeMode.Vanish, false);
            }
            if (Find.Selector.SingleSelectedThing == this.parent)
            {
                Find.Selector.ClearSelection();
            }
            spawnedThing.Energy.SetEnergy(Energy.CurLevel);
            spawnedThing.pauseFor = 300;
            spawnedThing.ToggleGlowing();
            this.initialized = false;
            this.loadedAwake = false;
            this.parent.DeSpawn(DestroyMode.Vanish);
            spawnedThing.TakeGolem(Pawn);
            PawnGolem.PostGolemDeActivate();
        }

        // Emergency shutdown away from the rest spot: pick a cell where placing the
        // dormant golem will not destroy whatever furniture or storage is underfoot.
        private IntVec3 SafeCollapseCell(Map map, ThingDef station)
        {
            bool Clear(IntVec3 position)
            {
                foreach (var cell in GenAdj.OccupiedRect(position, dormantRotation, station.Size))
                    if (!cell.InBounds(map) || cell.GetEdifice(map) != null || !cell.Standable(map)) return false;
                return !GenSpawn.WouldWipeAnythingWith(position, dormantRotation, station, map, _ => true);
            }
            if (dormantMap == map && dormantPosition.IsValid &&
                (dormantPosition - Pawn.Position).LengthHorizontal <= 1.4f && Clear(dormantPosition)) return dormantPosition;
            if (Clear(Pawn.Position)) return Pawn.Position;
            foreach (IntVec3 cell in GenAdj.CellsAdjacent8Way(Pawn))
                if (Clear(cell)) return cell;
            return IntVec3.Invalid;
        }

        public override void PostDestroy(DestroyMode mode, Map previousMap)
        {
            base.PostDestroy(mode, previousMap);
        }

        public override void PostPreApplyDamage(ref DamageInfo dinfo, out bool absorbed)
        {
            base.PostPreApplyDamage(ref dinfo, out absorbed);
        }

        public void TryUseAbilities()
        {
            if (HasEnergyForAbilities && Pawn.CurJobDef != TorannMagicDefOf.JobDriver_GolemAbilityJob)
            {
                if (abilityList != null && abilityList.Count > 0)
                {
                    foreach (TM_GolemAbility ga in abilityList)
                    {                        
                        bool success = false;
                        if (!ga.AbilityReady)
                        {
                            continue;
                        }
                        if (Pawn.drafter != null && ga.golemAbilityDef.autocasting != null)
                        {
                            if (Pawn.Drafted && !ga.golemAbilityDef.autocasting.drafted)
                            {
                                continue;
                            }
                            if (!Pawn.Drafted && !ga.golemAbilityDef.autocasting.undrafted)
                            {
                                continue;
                            }
                        }
                        GolemAbilityWorker.ResolveAbilityUse(Pawn as TMPawnGolem, this, ga, out success);
                        if (success) break;
                    }
                }
            }
        }

        public void StartAbility(TM_GolemAbility ability, LocalTargetInfo target)
        {
            this.activeAbility = ability;
            this.abilityTarget = target;
            this.abilityMaxTicks = ability.golemAbilityDef.warmupTicks + (Mathf.RoundToInt(ability.golemAbilityDef.burstCount * DurationModifier * ability.golemAbilityDef.ticksBetweenBurstShots));
            ability.lastUsedTick = Find.TickManager.TicksGame + Mathf.RoundToInt((float)this.abilityMaxTicks * CooldownModifier);
            if(ability.golemAbilityDef.requiredNeed != null)
            {
                DecreaseNeed(ability.golemAbilityDef.requiredNeed, ability.golemAbilityDef.needCost);
            }
            if(ability.golemAbilityDef.requiredHediff != null)
            {
                DecreaseHediff(ability.golemAbilityDef.requiredHediff, ability.golemAbilityDef.hediffCost);
            }
            this.abilityTick = 0;
            this.abilityBurstTick = 0;
        }

        public void DecreaseNeed(NeedDef need, float amount)
        {
            Need_GolemEnergy n = Pawn.needs.TryGetNeed(need) as Need_GolemEnergy;
            if(n != null)
            {
                n.CurLevel -= (n.ActualNeedCost(amount) * EnergyCostModifier);
            }
        }

        public void DecreaseHediff(HediffDef hediff, float amount)
        {
            Hediff h = Pawn.health.hediffSet.GetFirstHediffOfDef(hediff, false);
            if (h != null)
            {
                h.Severity -= (amount * EnergyCostModifier);
            }
        }
    }

    public enum AbilityTargetType
    {
        None,
        Multi,
        Single,
        Cell,
        Area
    }

}
