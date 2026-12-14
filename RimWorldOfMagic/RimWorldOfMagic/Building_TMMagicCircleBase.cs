using System;
using System.Collections.Generic;
using System.Linq;
using Verse;
using Verse.AI;
using System.Diagnostics;
using UnityEngine;
using RimWorld;
using AbilityUser;


namespace TorannMagic
{
    public class Building_TMMagicCircleBase : Building_WorkTable
    {

        private static readonly Vector2 BarSize = new Vector2(1.2f, 0.2f);

        private bool hasPendingJob = false;
        private bool isActive = false;
        private int activeDuration = 0;
        private int matRng = 0;
        private float matMagnitude = 5.2f;

        private int nextCircleEffect = 0;
        private int circleRotation = 0;

        private List<int> resetBills = new List<int>();
        private List<Thing> launchableThings = new List<Thing>();

        private bool suspendReset = false;
        private int resetDelay = 0;

        private List<Thing> recipeIngredients = new List<Thing>();

        public Job activeJob = null;
        public MagicRecipeDef magicRecipeDef = null;

        public float manaReq = 0;

        private List<Pawn> RandomPosIndexMages = new List<Pawn>();
        private List<IntVec3> RandomPosIndexPosition = new List<IntVec3>();

        private List<Pawn> mageList = new List<Pawn>();
        public List<Pawn> MageList
        {
            get
            {
                if(mageList == null)
                {
                    mageList = new List<Pawn>();
                    mageList.Clear();
                }
                return mageList;
            }
            set
            {
                if(mageList == null)
                {
                    mageList = new List<Pawn>();
                    mageList.Clear();
                }
                mageList = value;
            }
        }

        public virtual IntVec3 GetCircleCenter
        {
            get
            {
                IntVec3 center = this.InteractionCell;
                if (this.Rotation == Rot4.North)
                {
                    center.z -= 2;
                }
                else if (this.Rotation == Rot4.South)
                {
                    center.z += 2;
                }
                else if (this.Rotation == Rot4.West)
                {
                    center.x += 2;
                }
                else
                {
                    center.x -= 2;
                }
                return center;
            }
        }

        public Job ActiveJob
        {
            get
            {
                if(MageList.Count > 0)
                {
                    return this.MageList[0].CurJob;
                }
                else
                {
                    return null;
                }
            }
        }

        public virtual float SpellSuccessModifier
        {
            get
            {
                if(Stuff != null)
                {
                    if (TM_CircleMaterialExtension.HasJadeSpellBonus(this.Stuff))
                    {
                        return .2f;
                    }
                    else if (this.Stuff == ThingDef.Named("Uranium"))
                    {
                        return .15f;
                    }      
                    else if(this.Stuff == TorannMagicDefOf.TM_Arcalleum)
                    {
                        return .1f;
                    }
                }
                return 0f;
            }
        }

        public virtual float MaterialCostModifier
        {
            get
            {
                if (Stuff != null)
                {
                    if (this.Stuff == ThingDef.Named("Silver"))
                    {
                        return .2f;
                    }
                }
                return 0f;
            }
        }

        public virtual float DurationModifier
        {
            get
            {
                if (Stuff != null)
                {
                    if (this.Stuff == ThingDef.Named("Gold"))
                    {
                        return .2f;
                    }
                    else if(this.Stuff == ThingDef.Named("Uranium"))
                    {
                        return .15f;
                    }
                }
                return 0f;
            }
        }

        public virtual float ManaCostModifer
        {
            get
            {
                if (Stuff != null)
                {
                    if (this.Stuff == TorannMagicDefOf.TM_Arcalleum)
                    {
                        return .2f;
                    }
                }
                return 0f;
            }
        }

        public virtual float PointModifer
        {
            get
            {
                if (Stuff != null)
                {
                    if (this.Stuff == ThingDef.Named("Gold"))
                    {
                        return .1f;
                    }
                    else if(this.Stuff == ThingDefOf.Plasteel)
                    {
                        return .15f;
                    }
                }
                return 0f;
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look<float>(ref this.manaReq, "manaReq", 0f, false);
            Scribe_Collections.Look<Pawn>(ref this.mageList, "mageList", LookMode.Reference);
            Scribe_Values.Look<bool>(ref this.isActive, "isActive", false);
            Scribe_Values.Look<int>(ref this.activeDuration, "activeDuration");
            Scribe_Values.Look<int>(ref this.circleRotation, "circleRotation");
            Scribe_Defs.Look<MagicRecipeDef>(ref this.magicRecipeDef, "magicRecipeDef");
        }

        public bool IsPending
        {
            get
            {
                return this.hasPendingJob;
            }
            set
            {
                this.hasPendingJob = value;
            }
        }

        public bool IsActive
        {
            get
            {
                return this.isActive;
            }
        }

        public float PercentComplete
        {
            get
            {
                if(IsActive)
                {
                    return 1 - (this.activeDuration / (this.magicRecipeDef.workAmount / 100f));
                }
                else
                {
                    return 0f;
                }
            }
        }

        public int ExactRotation
        {
            get
            {
                return Mathf.RoundToInt((this.magicRecipeDef.workAmount/3000)*360*(this.PercentComplete*this.PercentComplete));
            }
        }

        public virtual IEnumerable<ThingDef> PotentiallyMissingIngredients(MagicRecipeDef mrDef, bool launch = false)
        {
            if (this.launchableThings == null)
            {
                this.launchableThings = new List<Thing>();
            }
            else
            {
                this.launchableThings.Clear();
            }
            IntVec3 interactionCell = this.InteractionCell;
            Map map = this.Map;
            int haulCells = GenRadial.NumCellsInRadius(4f);
            List<IngredientCount> ingredients = mrDef.ingredients;
            for (int i = 0; i < ingredients.Count; i++)
            {
                IngredientCount ing = ingredients[i];
                bool foundIng = false;
                int totalStackCount = 0;
                for (int cIdx = 0; cIdx < haulCells && !foundIng; cIdx++)
                {
                    IntVec3 c = interactionCell + GenRadial.RadialPattern[cIdx];
                    if (!c.InBounds(map) || (c - interactionCell).LengthHorizontal >= 4f)
                    {
                        continue;
                    }
                    List<Thing> cellThings = c.GetThingList(map);
                    for (int j = 0; j < cellThings.Count; j++)
                    {
                        Thing thing = cellThings[j];
                        if (thing.Position == c && thing.def.EverHaulable && (ing.IsFixedIngredient || mrDef.fixedIngredientFilter.Allows(thing)) && ing.filter.Allows(thing))
                        {
                            this.launchableThings.Add(thing);
                            totalStackCount += thing.stackCount;
                            if (ing.IsFixedIngredient && totalStackCount >= ing.GetBaseCount())
                            {
                                foundIng = true;
                                break;
                            }
                        }
                    }
                }
                if (foundIng)
                {
                    continue;
                }
                if (ing.IsFixedIngredient)
                {
                    yield return ing.filter.AllowedThingDefs.First();
                    continue;
                }
                ThingDef def = (from x in ing.filter.AllowedThingDefs.InRandomOrder()
                                select x).FirstOrDefault((ThingDef x) => mrDef.fixedIngredientFilter.Allows(x));
                if (def != null)
                {
                    if (def.IsCorpse)
                    {
                        bool hasCorpses = false;
                        int corpseCells = GenRadial.NumCellsInRadius(3f);
                        for (int u = 0; u < ActiveJob.RecipeDef.ingredients.Count; u++)
                        {
                            if (ActiveJob.RecipeDef.ingredients[u].filter.AllowedThingDefs.Any())
                            {
                                int corpseCount = 0;
                                float reqCount = ActiveJob.RecipeDef.ingredients[i].GetBaseCount();
                                for (int j = 0; j < corpseCells; j++)
                                {
                                    IntVec3 c = interactionCell + GenRadial.RadialPattern[j];
                                    if (!c.InBounds(map)) continue;
                                    List<Thing> cellThings = c.GetThingList(map);
                                    for (int k = 0; k < cellThings.Count; k++)
                                    {
                                        if (cellThings[k].Position == c && cellThings[k].def.IsCorpse)
                                        {
                                            corpseCount++;
                                        }
                                    }
                                    if (reqCount <= corpseCount)
                                    {
                                        hasCorpses = true;
                                        break;
                                    }
                                }
                                if (hasCorpses) break;
                            }
                        }
                        if (hasCorpses)
                        {
                            continue;
                        }
                        else
                        {
                            yield return def;
                        }
                    }
                    else
                    {
                        yield return def;
                    }
                }
            }
        }

        public virtual bool HasIngredients
        {
            get
            {
                bool result = false;
                if (ActiveJob != null && IsPending)
                {
                    if (ActiveJob.RecipeDef != null && ActiveJob.RecipeDef.ingredients != null)
                    {
                        //Log.Message("ingredients " + PotentiallyMissingIngredients(ActiveJob.RecipeDef as MagicRecipeDef).FirstOrDefault());
                        ThingDef missingThing = PotentiallyMissingIngredients(ActiveJob.RecipeDef as MagicRecipeDef).FirstOrDefault();
                        if (missingThing == null)
                        {
                            result = true;
                        }                        
                    }
                }
                return result;                       
            }
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            //LessonAutoActivator.TeachOpportunity(ConceptDef.Named("TM_Portals"), OpportunityType.GoodToKnow);
        }

        protected override void Tick()
        { 
            bool billsActionable = false;
            if (this.suspendReset)
            {
                if(this.resetDelay < Find.TickManager.TicksGame)
                {
                    this.suspendReset = false;
                }
            }
            else if(IsActive)
            {
                //rotate magic circle (draw) and do effects until job is complete
                this.activeDuration--;
                if (this.Map != null && (Find.TickManager.TicksGame % 15 == 0))
                {
                    var flow = AetherFlow.MapComponent_AetherFlow.For(this.Map);
                    if (flow != null)
                    {
                        IntVec3 cCenter = GetCircleCenter;
                        float eff = flow.EvaluateOrConsumeStructureAetherFactor(cCenter, 0.04f);
                        if (eff >= 1.25f && this.activeDuration > 2)
                        {
                            // High-aether sanctums & Leyline Confluences accelerate active circle ritual channeling!
                            int bonusTicks = eff >= 1.55f ? 3 : 2;
                            this.activeDuration = Mathf.Max(1, this.activeDuration - bonusTicks);
                        }
                        // Swirl ambient mana currents inward toward the active ritual center
                        foreach (IntVec3 adj in GenAdj.CardinalDirections)
                        {
                            flow.InjectAetherAt(cCenter + adj * 2, 0f, -1, 0f, -adj.x * 0.14f, -adj.z * 0.14f);
                        }
                    }
                }
                if(this.nextCircleEffect <= Find.TickManager.TicksGame)
                {
                    Vector3 rndPos = GetCircleCenter.ToVector3Shifted();
                    rndPos.x += Rand.Range(-3, 3);
                    rndPos.z += Rand.Range(-3, 3);
                    FleckMaker.ThrowSmoke(rndPos, this.Map, Rand.Range(.8f, 1.5f));
                    this.circleRotation = Mathf.Max(this.circleRotation - 2, 8);
                    this.nextCircleEffect = Find.TickManager.TicksGame + Mathf.Clamp(this.circleRotation, 8, 300);
                }
                if(this.activeDuration <= 0)
                {
                    ModOptions.Constants.SetBypassPrediction(true);
                    if (Rand.Chance(Mathf.Clamp01(this.magicRecipeDef.failChance - SpellSuccessModifier))) //- clamp on 0 and look for circle construction material for fail chance reduction
                    {
                        //do spell failure actions
                        DoFailActions();
                    }
                    else
                    {
                        //do spell success actions
                        DoSuccessActions();
                    }
                    DoActiveEffecter();
                    this.isActive = false;
                    this.magicRecipeDef = null;
                    ClearAllJobs();
                    ModOptions.Constants.SetBypassPrediction(false);
                }
            }
            else
            {
                if (Find.TickManager.TicksGame % 51 == 0)
                {
                    billsActionable = false;
                    for (int i = 0; i < this.BillStack.Bills.Count; i++)
                    {
                        Bill bill = this.BillStack.Bills[i];
                        if (bill == null || bill.suspended || !bill.ShouldDoNow())
                            continue;
                        List<Pawn> billDoers = new List<Pawn>();
                        if (CanEverDoBill(bill, out billDoers))
                        {
                            billsActionable = true;
                        }
                    }
                    if (billsActionable)
                    {
                        this.GetComp<CompRefuelable>().Refuel(1);
                        if(this.MageList.Count == 0)
                        {
                            ScanForRepeatJob();
                        }
                    }
                    else
                    {
                        this.GetComp<CompRefuelable>().ConsumeFuel(1);
                        if(this.hasPendingJob)
                        {
                            ClearAllJobs();
                        }
                    }
                }

                if (this.IsPending)
                {
                    if (Find.TickManager.TicksGame % 81 == 0 && !this.Map.gameConditionManager.ConditionIsActive(TorannMagicDefOf.TM_ManaStorm))
                    {
                        if(this.magicRecipeDef == null && this.ActiveJob != null)
                        {
                            this.magicRecipeDef = this.ActiveJob.RecipeDef as MagicRecipeDef;
                        }
                        if (this.magicRecipeDef != null)
                        {
                            bool magesAvailable = false;
                            if (this.MageList.Count > 0)
                            {
                                magesAvailable = PendingMagesStillAvailable(this.MageList);
                            }
                            bool ingredientsAvailable = HasIngredients;
                            bool magesReady = false;
                            if (magesAvailable)
                            {                                
                                magesReady = MagesReadyToAssist(this.MageList);
                            }
                            else
                            {
                                ClearAllJobs();
                            }
                            //Log.Message("mages available " + magesAvailable + " ready: " + magesReady + " ingredients " + ingredientsAvailable);
                            if (magesAvailable && ingredientsAvailable && magesReady)
                            {
                                this.ActiveJob.bill.Notify_IterationCompleted(mageList[0], null);
                                this.isActive = true;
                                this.activeDuration = Mathf.RoundToInt(this.magicRecipeDef.workAmount / 100);
                                this.circleRotation = (int)(this.magicRecipeDef.workAmount / (1000));
                                this.nextCircleEffect = Find.TickManager.TicksGame + this.circleRotation;
                                LaunchJobPawns();
                                LaunchIngredients();
                            }
                        }
                    }
                }
            }
        }

        public virtual void DoActiveEffecter()
        {
        }

        public virtual void DoFailActions()
        {
            if(this.mageList != null && this.mageList.Count > 0 && this.magicRecipeDef != null)
            {
                for(int i =0; i < this.mageList.Count; i++)
                {
                    TM_Action.ConsumeManaXP(mageList[i], (this.magicRecipeDef.manaCost/this.mageList.Count) * (this.magicRecipeDef.failManaConsumed * (1f - ManaCostModifer)), .75f, true);
                    if(this.magicRecipeDef.failDamageApplied != 0)
                    {
                        TM_Action.DamageEntities(this.mageList[i], null, Rand.Range(this.magicRecipeDef.failDamageApplied * .75f, this.magicRecipeDef.failDamageApplied * 1.25f), TMDamageDefOf.DamageDefOf.TM_Arcane, this.mageList[i]);
                    }
                }
            }            
            string letterLabel = "LetterLabelRitualFail".Translate();
            if (this.magicRecipeDef.failDamageApplied > 0)
            {
                Find.LetterStack.ReceiveLetter(letterLabel, "LetterRitualFailDamage".Translate(this.magicRecipeDef.label, ((1f - this.magicRecipeDef.failChance) * 100), this.magicRecipeDef.failDamageApplied), LetterDefOf.NegativeEvent);
            }
            else
            {
                Find.LetterStack.ReceiveLetter(letterLabel, "LetterRitualFail".Translate(this.magicRecipeDef.label, (1f - this.magicRecipeDef.failChance) * 100f), LetterDefOf.NegativeEvent);
            }
        }

        public virtual void DoSuccessActions()
        {
            if (this.mageList != null && this.mageList.Count > 0 && this.magicRecipeDef != null)
            {
                for (int i = 0; i < this.mageList.Count; i++)
                {                    
                    TM_Action.ConsumeManaXP(mageList[i], (this.magicRecipeDef.manaCost/this.mageList.Count)*(1f-ManaCostModifer), 1f + ManaCostModifer, true);
                }

                if (this.magicRecipeDef.resultMapComponentConditions != null && this.magicRecipeDef.resultMapComponentConditions.Count > 0)
                {
                    for (int i = 0; i < this.magicRecipeDef.resultMapComponentConditions.Count; i++)
                    {
                        MagicMapComponent mmc = this.Map.GetComponent<MagicMapComponent>();
                        if (mmc != null)
                        {
                            mmc.ApplyComponentConditions(this.magicRecipeDef.resultMapComponentConditions[i]);
                        }
                    }
                }
                if (this.magicRecipeDef.resultConditions != null && this.magicRecipeDef.resultConditions.Count > 0)
                {
                    for (int i = 0; i < this.magicRecipeDef.resultConditions.Count; i++)
                    {                        
                        TMDefs.TM_Condition con = this.magicRecipeDef.resultConditions[i];
                        if (con.resultCondition != null || con.conditionRandom)
                        {
                            int range = con.countRange.RandomInRange;
                            for (int j = 0; j < range; j++)
                            {
                                TryGenerateMapCondition(con.resultCondition, this.Map, Mathf.RoundToInt(con.conditionDuration * (1+DurationModifier)), con.conditionPermanent, con.conditionRemove, con.conditionAdd, con.conditionReduceByDuration, con.conditionIncreaseByDuration, con.conditionRandom);
                            }
                        }
                        if(con.resultWeather != null)
                        {
                            TryGenerateWeatherEvent(con.resultWeather, this.Map);
                        }
                    }
                }
                if(this.magicRecipeDef.resultIncidents != null && this.magicRecipeDef.resultIncidents.Count > 0)
                {
                    int incidentCount = 0;
                    if (this.magicRecipeDef.selectRandomIncident)
                    {
                        incidentCount = this.magicRecipeDef.selectRandomIncidentCount;
                    }
                    else
                    {
                        incidentCount = this.magicRecipeDef.resultIncidents.Count;
                    }
                    for (int i = 0; i < incidentCount; i++)
                    {
                        TMDefs.TM_Incident inc = this.magicRecipeDef.resultIncidents[i];
                        if (this.magicRecipeDef.selectRandomIncident)
                        {
                            inc = this.magicRecipeDef.resultIncidents[Rand.RangeInclusive(0, this.magicRecipeDef.resultIncidents.Count - 1)];
                        }                        
                        if (inc.resultIncident != null)
                        {
                            int range = inc.countRange.RandomInRange;
                            for (int j = 0; j < range; j++)
                            {
                                TryGenerateIncident(inc.resultIncident, this.Map, Mathf.RoundToInt(inc.incidentPoints * (1f+PointModifer)), inc.incidentHostile, this.Position);
                            }
                        }
                    }
                }
                if (this.magicRecipeDef.resultHediffs != null && this.magicRecipeDef.resultHediffs.Count > 0)
                {
                    for (int i = 0; i < this.magicRecipeDef.resultHediffs.Count; i++)
                    {
                        TMDefs.TM_Hediff hd = this.magicRecipeDef.resultHediffs[i];
                        if (hd.resultHediff != null)
                        {
                            int range = hd.countRange.RandomInRange;
                            for (int j = 0; j < range; j++)
                            {
                                TryApplyHediff(hd.resultHediff, this.Faction, this.Map, this.MageList[0], (hd.hediffSeverity * (1f+ DurationModifier)), Mathf.RoundToInt(hd.maxHediffCount * (1f + PointModifer)), hd.checkResistance, hd.applyFriendly, hd.applyEnemy, hd.applyNeutral, hd.applyNullFaction, hd.moteDef);
                            }
                        }
                    }
                }
                if (this.magicRecipeDef.resultSpawnThings != null && this.magicRecipeDef.resultSpawnThings.Count > 0)
                {
                    for (int i = 0; i < this.magicRecipeDef.resultSpawnThings.Count; i++)
                    {
                        TMDefs.TM_SpawnThings st = this.magicRecipeDef.resultSpawnThings[i];
                        if (st.resultSpawnThing != null)
                        {
                            int range = st.countRange.RandomInRange;
                            for (int j = 0; j < range; j++)
                            {
                                IntVec3 spawnPos = GetCircleCenter;
                                spawnPos.x += Rand.Range(-(range - 1), (range - 1));
                                spawnPos.z += Rand.Range(-(range - 1), (range - 1));
                                TrySpawnThing(this.MageList.RandomElement(), st.resultSpawnThing, st.resultPawnKindDef, spawnPos, Mathf.RoundToInt(st.summonDuration * (1f+ DurationModifier)), st.summonTemporary, Mathf.RoundToInt(st.spawnThingCount * (1f + PointModifer)), Mathf.RoundToInt(st.spawnThingStackCount * (1f+ PointModifer)), st.spawnHostile);
                            }
                        }
                    }
                }                
            }            
        }

        public virtual bool InteractionCellOccupied()
        {
            List<Thing> thingList = this.InteractionCell.GetThingList(this.Map);
            for(int i = 0; i < thingList.Count; i++)
            {
                if(thingList[i] != this && thingList[i].def.EverHaulable)
                {
                    //Log.Message("ic occupied by " + thingList[i].LabelShort);
                    return true;
                }
            }
            return false;
        }

        public virtual bool CanEverDoBill(Bill bill, out List<Pawn> pawnsAble, MagicRecipeDef mrDefIn = null)
        {
            MagicRecipeDef mrDef = null;
            if (bill != null)
            {
                mrDef = bill.recipe as MagicRecipeDef;
            }
            if (mrDefIn != null)
            {
                mrDef = mrDefIn;
            }            
            pawnsAble = new List<Pawn>();
            pawnsAble.Clear();
            if (mrDef != null && mrDef is MagicRecipeDef)
            {
                float manaReq = mrDef.manaCost;
                if (mrDef.mageCount > 0)
                {
                    manaReq = mrDef.manaCost / mrDef.mageCount;
                }
                List<Pawn> magePawnsInRange = TM_Calc.FindNearbyMages(this.Position, this.Map, this.Faction, 50, true);
                if (magePawnsInRange != null && magePawnsInRange.Count > 0)
                {
                    for (int i =0; i < magePawnsInRange.Count; i++)
                    {
                        Pawn p = magePawnsInRange[i];
                        CompAbilityUserMagic comp = p.GetCompAbilityUserMagic();
                        if (p.Spawned && !p.Drafted && !p.InMentalState && p.GetPosture() == PawnPosture.Standing && p.workSettings.WorkIsActive(TorannMagicDefOf.TM_Magic) && comp != null && comp.Mana != null && comp.Mana.CurLevel >= manaReq)
                        {
                            pawnsAble.Add(p);
                            if(pawnsAble.Count >= mrDef.mageCount)
                            {
                                return true;
                            }
                        }
                    }
                }
            }
            return false;
        }


        public virtual void IssueAssistJob(Pawn pawn)
        {
            Job job = new Job(TorannMagicDefOf.JobDriver_AssistMagicCircle, GetMageIndexPosition(this.MageList, pawn), this);
            pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
        }

        public virtual void ClearAllJobs()
        {            
            for (int i = 0; i < MageList.Count; i++)
            {
                //MageList[i].jobs.curDriver.EndJobWith(JobCondition.InterruptForced);
                if (MageList[i].jobs != null)
                {
                    MageList[i].jobs.EndCurrentJob(JobCondition.InterruptForced, false);
                    MageList[i].jobs.StopAll(true);
                }
            }
            MageList.Clear();
            this.activeJob = null;
            this.hasPendingJob = false;
            this.suspendReset = true;
            this.resetDelay = Find.TickManager.TicksGame + 301;
            this.TryGetComp<CompRefuelable>().ConsumeFuel(1);
            //this.resetBills = new List<int>();
            //resetBills.Clear();
            //for (int i = 0; i < this.billStack.Bills.Count; i++)
            //{
            //    resetBills.Add(this.billStack.Bills[i].billStac);
            //}
            //this.BillStack.Clear();
            //for (int i = 0; i < this.InteractionCell.GetThingList(this.Map).Count; i++)
            //{
            //    Thing icThing = this.InteractionCell.GetThingList(this.Map)[i];
            //    if (icThing != this && !(icThing is Pawn))
            //    {
            //        icThing.DeSpawn(DestroyMode.Vanish);
            //        GenPlace.TryPlaceThing(icThing, this.Position, this.Map, ThingPlaceMode.Near);
            //    }
            //}
        }

        public virtual void ScanForRepeatJob()
        {
            IReadOnlyList<Pawn> allPawns = this.Map?.mapPawns?.AllPawnsSpawned;
            if (allPawns != null && allPawns.Count > 0)
            {
                for (int i = 0; i < allPawns.Count; i++)
                {
                    var p = allPawns[i];
                    if (p?.jobs != null && p.CurJobDef == TorannMagicDefOf.JobDriver_DoMagicBill
                        && p.CurJob?.targetA.Thing == this && p.CurJob.bill != null)
                    {
                        this.MageList.Clear();
                        this.MageList.Add(p);
                        this.hasPendingJob = true;
                        this.magicRecipeDef = p.CurJob.bill.recipe as MagicRecipeDef;
                        break;
                    }
                }
            }
        }

        public virtual bool PendingMagesStillAvailable(List<Pawn> mages)
        {
            //Log.Message("checking mages available " + mages.Count);
            for (int i = 0; i < mages.Count; i++)
            {
                //Log.Message("pawn " + i + " " + mages[i].LabelShort + " with job " + mages[i].CurJob);
                CompAbilityUserMagic comp = mages[i].GetCompAbilityUserMagic();
                if (comp != null && comp.Mana != null )
                {
                    //Log.Message("" + comp.Pawn.LabelShort + " is ready");
                    if (i == 0 && !((comp.Pawn.CurJobDef == TorannMagicDefOf.JobDriver_DoMagicBill || comp.Pawn.CurJobDef == JobDefOf.HaulToCell) && comp.Mana.CurLevel >= this.manaReq && !comp.Pawn.Drafted && !comp.Pawn.Destroyed && comp.Pawn.Spawned && !comp.Pawn.Downed && !comp.Pawn.InMentalState))
                    {
                        //pawn working recipe is no longer doing the job
                        //Log.Message("job pawn no longer available: " + mageList[i].LabelShort + " doing job  " + comp.Pawn.CurJobDef.defName);
                        return false;                        
                    }
                    if (i > 0 && !((comp.Pawn.CurJobDef == TorannMagicDefOf.JobDriver_AssistMagicCircle) && comp.Mana.CurLevel >= this.manaReq && !comp.Pawn.Drafted && !comp.Pawn.Destroyed && comp.Pawn.Spawned && !comp.Pawn.Downed && !comp.Pawn.InMentalState))
                    {
                        //Log.Message("" + comp.Pawn.LabelShort + " had job " + comp.Pawn.CurJobDef.defName + ";; searching for new pawn");
                        List<Pawn> replacementList = new List<Pawn>();
                        replacementList.Clear();
                        if(CanEverDoBill(null, out replacementList, this.ActiveJob.RecipeDef as MagicRecipeDef))
                        {
                            for(int j = 0; j < replacementList.Count; j++)
                            {
                                if(!mages.Contains(replacementList[j]))
                                {
                                    this.MageList.Remove(mages[i]);
                                    this.MageList.Insert(i, replacementList[j]);
                                    IssueAssistJob(replacementList[j]);
                                    //Log.Message("can still do bill");
                                    return true;
                                }
                            }
                            return false;
                        }
                        else
                        {
                            return false;
                        }
                        //IssueAssistJob(comp.Pawn);
                        //try to give a new job
                        //return false;
                    }
                }
                else
                {
                    //Log.Message("returning mages NOT available");
                    return false;
                }
            }
            if (this.ActiveJob != null && this.ActiveJob.RecipeDef is MagicRecipeDef)
            {
                if (mages.Count() < (this.ActiveJob.RecipeDef as MagicRecipeDef).mageCount)
                {
                    List<Pawn> replacementList = new List<Pawn>();
                    replacementList.Clear();
                    if (CanEverDoBill(null, out replacementList, this.ActiveJob.RecipeDef as MagicRecipeDef))
                    {
                        int itCount = (this.ActiveJob.RecipeDef as MagicRecipeDef).mageCount - mages.Count();
                        for (int i = 0; i < replacementList.Count; i++)
                        {
                            if (!this.MageList.Contains(replacementList[i]))
                            {
                                this.MageList.Add(replacementList[i]);
                                IssueAssistJob(replacementList[i]);
                                itCount--;
                                if (itCount <= 0)
                                {
                                    break;
                                }
                            }
                        }
                    }
                }
            }
            return true;
        }

        public virtual void TryAssignAssistJobs(Pawn leadPawn)
        {
            List<Pawn> outPawns = new List<Pawn>();
            this.mageList.Clear();
            this.mageList.Add(leadPawn);
            if (CanEverDoBill(null, out outPawns, this.magicRecipeDef))
            {
                for(int i = 0; i < outPawns.Count; i++)
                {
                    if (outPawns[i] != leadPawn)
                    {
                        this.mageList.Add(outPawns[i]);
                        IssueAssistJob(outPawns[i]);
                    }
                }
            }
        }

        public bool MagesReadyToAssist(List<Pawn> mages)
        {
            for(int i =0; i < mages.Count; i++)
            {
                if(mages[i].Position != GetMageIndexPosition(mages, mages[i]))
                {
                    //Log.Message("" + mages[i] + " out of position");
                    return false;
                }
            }
            return true;
        }

        //[DebuggerHidden]
        //public override IEnumerable<Gizmo> GetGizmos()
        //{
        //    foreach (Gizmo g in base.GetGizmos())
        //    {
        //        yield return g;
        //    }
        //    if (DesignatorUtility.FindAllowedDesignator<Designator_ZoneAddStockpile_Resources>() != null)
        //    {
        //        yield return new Command_Action
        //        {
        //            action = new Action(this.MakeMatchingStockpile),
        //            hotKey = KeyBindingDefOf.Misc3,
        //            defaultDesc = "TM_CommandMakePortalStockpileDesc".Translate(),
        //            icon = ContentFinder<Texture2D>.Get("UI/Designators/ZoneCreate_Stockpile", true),
        //            defaultLabel = "TM_CommandMakePortalStockpileLabel".Translate()
        //        };
        //    }
        //}

        //public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn myPawn)
        //{
        //    List<FloatMenuOption> list = new List<FloatMenuOption>();
           
        //    return list;
        //}       

        public virtual void LaunchJobPawns()
        {
            if(this.MageList != null && this.MageList.Count > 0)
            {
                for (int i = 0; i < mageList.Count; i++)
                {
                    Pawn pawn = mageList[i];
                    if (pawn != null && pawn.Position.IsValid && pawn.Spawned && pawn.Map != null && !pawn.Downed && !pawn.Dead)
                    {
                        if (ModCheck.Validate.GiddyUp.Core_IsInitialized())
                        {
                            ModCheck.GiddyUp.ForceDismount(pawn);
                        }
                        FlyingObject_TimeDelay flyingObject = (FlyingObject_TimeDelay)GenSpawn.Spawn(TorannMagicDefOf.FlyingObject_TimeDelay, pawn.Position, pawn.Map);
                        flyingObject.speed = 10f;
                        flyingObject.duration = this.activeDuration - 10;
                        flyingObject.solidTime = .2f;
                        flyingObject.fadeInTime = 0;
                        flyingObject.fadeOutTime = .45f;
                        flyingObject.moteScale = 1.5f;
                        flyingObject.LaunchVaryPosition(this, pawn.Position, pawn, 0, .2f, .5f, TorannMagicDefOf.Mote_Casting, 5);
                    }
                }
            }
        }

        public virtual void LaunchIngredients()
        {
            if (this.launchableThings == null || this.launchableThings.Count == 0) return;

            var recipeIngs = this.magicRecipeDef?.ingredients ?? this.ActiveJob?.RecipeDef?.ingredients;
            float costFactor = Mathf.Clamp01(1f - MaterialCostModifier);

            if (recipeIngs != null && recipeIngs.Count > 0)
            {
                for (int r = 0; r < recipeIngs.Count; r++)
                {
                    var ing = recipeIngs[r];
                    if (ing == null) continue;
                    int remainingNeeded = Mathf.Max(1, Mathf.RoundToInt(ing.GetBaseCount() * costFactor));
                    for (int i = 0; i < this.launchableThings.Count && remainingNeeded > 0; i++)
                    {
                        Thing stack = this.launchableThings[i];
                        if (stack == null || stack.Destroyed || stack.stackCount <= 0) continue;
                        if (!ing.filter.Allows(stack)) continue;
                        if (!ing.IsFixedIngredient && this.magicRecipeDef?.fixedIngredientFilter != null && !this.magicRecipeDef.fixedIngredientFilter.Allows(stack))
                            continue;

                        int take = Math.Min(stack.stackCount, remainingNeeded);
                        if (take <= 0) continue;
                        remainingNeeded -= take;

                        Thing split = stack.SplitOff(take);
                        GenPlace.TryPlaceThing(split, GetCircleCenter, this.Map, ThingPlaceMode.Direct);
                        FlyingObject_TimeDelay flyingObject = (FlyingObject_TimeDelay)GenSpawn.Spawn(TorannMagicDefOf.FlyingObject_TimeDelay, GetCircleCenter, this.Map);
                        flyingObject.speed = 10f;
                        flyingObject.duration = this.activeDuration - 10;
                        flyingObject.stackCount = take;
                        flyingObject.LaunchVaryPosition(this, split.Position, split, 0, .8f, .8f, null, 0, 1f);
                    }
                }
                return;
            }

            for (int i = 0; i < this.launchableThings.Count; i++)
            {
                Thing stack = this.launchableThings[i];
                if (stack == null || stack.Destroyed || stack.stackCount <= 0) continue;
                int launchCount = Mathf.Max(1, Mathf.RoundToInt(stack.stackCount * costFactor));
                Thing thing = stack.SplitOff(Math.Min(stack.stackCount, launchCount));
                GenPlace.TryPlaceThing(thing, GetCircleCenter, this.Map, ThingPlaceMode.Direct);
                FlyingObject_TimeDelay flyingObject = (FlyingObject_TimeDelay)GenSpawn.Spawn(TorannMagicDefOf.FlyingObject_TimeDelay, GetCircleCenter, this.Map);
                flyingObject.speed = 10f;
                flyingObject.duration = this.activeDuration - 10;
                flyingObject.stackCount = thing.stackCount;
                flyingObject.LaunchVaryPosition(this, thing.Position, thing, 0, .8f, .8f, null, 0, 1f);
            }
        }

        private static void ConsumeIngredients(List<Thing> ingredients, RecipeDef recipe, Map map)
        {
            for (int i = 0; i < ingredients.Count; i++)
            {
                recipe.Worker.ConsumeIngredient(ingredients[i], recipe, map);
            }
        }

        public virtual IntVec3 GetMageIndexPosition(List<Pawn> allMages, Pawn mage)
        {
            IntVec3 magePosition = default(IntVec3);
            for (int i = 0; i < allMages.Count; i++)
            {
                if (allMages[i] == mage)
                {
                    IntVec3 ic = this.InteractionCell;
                    if (i == 0)
                    {
                        //always interaction cell
                    }
                    else
                    {
                        ic = GetRandomStaticIndexPositionFor(mage);                        
                    }
                    magePosition = ic;
                }
            }
            return magePosition;
        }

        public IntVec3 GetRandomStaticIndexPositionFor(Pawn p)
        {
            if(this.RandomPosIndexMages == null || this.RandomPosIndexPosition == null)
            {
                this.RandomPosIndexPosition = new List<IntVec3>();
                this.RandomPosIndexPosition.Clear();
                this.RandomPosIndexMages = new List<Pawn>();
                this.RandomPosIndexMages.Clear();
            }
            for(int i = 0; i < this.RandomPosIndexMages.Count; i++)
            {
                if(p == this.RandomPosIndexMages[i])
                {
                    return this.RandomPosIndexPosition[i];
                }
            }
            IntVec3 ic = GetCircleCenter;
            ic.x += Rand.Range(Mathf.RoundToInt(-this.def.Size.x/2f), Mathf.RoundToInt(this.def.Size.x/2f));
            ic.z += Rand.Range(Mathf.RoundToInt(-this.def.Size.z / 2f), Mathf.RoundToInt(this.def.Size.z/2f));
            this.RandomPosIndexMages.Add(p);
            this.RandomPosIndexPosition.Add(ic);
            return ic;
        }

        public static void TryGenerateMapCondition(GameConditionDef gameCondition, Map map, int duration = -1, bool permanent = false, bool remove = false, bool add = false, bool reduce = false, bool increase = false, bool random = false)
        {
            GameCondition gc = null;
            List<GameCondition> gcList = new List<GameCondition>();
            map.GameConditionManager.GetAllGameConditionsAffectingMap(map, gcList);
            if (random && !add && gcList != null && gcList.Count > 0)
            {
                gc = map.GameConditionManager.GetActiveCondition(gcList.RandomElement().def);
            }
            else if(gameCondition != null && map.GameConditionManager.ConditionIsActive(gameCondition))
            {
                gc = map.GameConditionManager.GetActiveCondition(gameCondition);
            }
            else if(gameCondition != null)
            {
                gc = GameConditionMaker.MakeCondition(gameCondition, duration); 
            }
            else if(gameCondition == null && random && add)
            {
                IEnumerable<GameConditionDef> enumerable = from def in DefDatabase<GameConditionDef>.AllDefs
                                                   where (true)
                                                   select def;
                gc = GameConditionMaker.MakeCondition(enumerable.RandomElement());
            }

            if (gc != null)
            {
                if (permanent)
                {
                    gc.Permanent = true;
                }
                else if (remove)
                {
                    gc.End();
                }
                else if (duration != -1)
                {
                    if (reduce)
                    {
                        gc.Duration -= duration;
                        if (gc.Duration < 0)
                        {
                            gc.End();
                        }
                    }
                    else if(increase)
                    {
                        gc.Duration += duration;
                    }
                    else
                    {
                        gc.Duration = duration;
                    }
                }
                map.gameConditionManager.RegisterCondition(gc);
            }
            else
            {
                Messages.Message("No game condition found.", MessageTypeDefOf.RejectInput);
            }
        }

        public static void TryGenerateWeatherEvent(WeatherDef wd, Map map)
        {
            map.weatherManager.TransitionTo(wd);
        }

        public static void TryGenerateIncident(IncidentDef id, Map map, float points = 0f, bool hostile = false, IntVec3 centerSpawn = default(IntVec3))
        {
            IncidentParms parms = StorytellerUtility.DefaultParmsNow(id.category, map);
            if (points != 0)
            {
                parms.points = points;
            }
            if(hostile)
            {
                parms.faction = Find.FactionManager.RandomEnemyFaction();
            }
            id.Worker.TryExecute(parms);
        }

        public static void TryApplyHediff(HediffDef hediff, Faction faction, Map map, Pawn caster, float sev, int count = 0, bool checkResistance = false, bool friendly = false, bool enemy = false, bool neutral = false, bool nullFaction = false, ThingDef mote = null)
        {
            List<Pawn> allPawns = map.mapPawns.AllPawnsSpawned.ToList();
            allPawns.Shuffle();
            if (allPawns != null && allPawns.Count > 0)
            {
                int maxCount = allPawns.Count;
                if (count != 0)
                {
                    maxCount = Mathf.Clamp(count, 0, allPawns.Count);
                }
                for (int i = 0; i < allPawns.Count; i++)
                {
                    Pawn p = allPawns[i];
                    if (p.Faction != null)
                    {
                        if (friendly && p.Faction == faction)
                        {
                            if (checkResistance && Rand.Chance(TM_Calc.GetSpellSuccessChance(caster, p, true)))
                            {
                                HealthUtility.AdjustSeverity(p, hediff, sev);
                            }
                            else
                            {
                                HealthUtility.AdjustSeverity(p, hediff, sev);
                            }
                            maxCount--;
                        }
                        if (enemy && p.Faction.HostileTo(faction))
                        {
                            if (checkResistance && Rand.Chance(TM_Calc.GetSpellSuccessChance(caster, p, true)))
                            {
                                HealthUtility.AdjustSeverity(p, hediff, sev);
                            }
                            else
                            {
                                HealthUtility.AdjustSeverity(p, hediff, sev);
                            }
                            maxCount--;
                        }
                        if (neutral && !p.Faction.HostileTo(faction))
                        {
                            if (checkResistance && Rand.Chance(TM_Calc.GetSpellSuccessChance(caster, p, true)))
                            {
                                HealthUtility.AdjustSeverity(p, hediff, sev);
                            }
                            else
                            {
                                HealthUtility.AdjustSeverity(p, hediff, sev);
                            }
                            maxCount--;
                        }
                    }
                    else if (nullFaction && p.Faction == null)
                    {
                        HealthUtility.AdjustSeverity(p, hediff, sev);
                        maxCount--;
                    }
                    
                    if(mote != null)
                    {
                        TM_MoteMaker.ThrowGenericMote(mote, p.DrawPos, p.Map, Rand.Range(.75f, 1.25f), .25f, .05f, .25f, Rand.Range(-100, 100), Rand.Range(0, 1), Rand.Range(0, 360), Rand.Range(0, 360));
                    }
                    if(maxCount <= 0)
                    {
                        break;
                    }
                }
            }
        }

        public static void TrySpawnThing(Pawn caster, ThingDef thingDef, PawnKindDef kindDef, IntVec3 position, int duration, bool temporary, int count = 1, int stackCount = 1, bool hostile = false)
        {
            AbilityUser.SpawnThings spawnables = new SpawnThings();
            spawnables.def = thingDef;
            spawnables.kindDef = kindDef;
            spawnables.spawnCount = stackCount;
            spawnables.temporary = temporary;

            for (int i = 0; i < count; i++)
            {
                if (thingDef == TorannMagicDefOf.TM_SpiritTD)
                {
                    Pawn spiritPawn = TM_Action.GenerateSpiritPawn(position, caster.Faction);
                    GenSpawn.Spawn(spiritPawn, position, caster.Map);
                }
                else
                {
                    Thing thing = TM_Action.SingleSpawnLoop(caster, spawnables, position, caster.Map, duration, temporary, hostile, caster.Faction);
                }
            }
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            List<Gizmo> gizmoList = base.GetGizmos().ToList();
            Command command = BuildCopyCommandUtility.BuildCopyCommand(def, base.Stuff, base.StyleSourcePrecept as Precept_Building, base.StyleDef, true, null);
            if (command != null)
            {
                gizmoList.Add((Gizmo)command);
            }
            if (base.Faction == Faction.OfPlayer)
            {
                foreach (Command item in BuildRelatedCommandUtility.RelatedBuildCommands(def))
                {
                    gizmoList.Add((Gizmo)item);
                }
            }
            return gizmoList;
        }

        public virtual int MaxCircleMageCapacity => this is Building_TMSmallMagicCircle ? 2 : 6;

        public override IEnumerable<StatDrawEntry> SpecialDisplayStats()
        {
            foreach (StatDrawEntry s in base.SpecialDisplayStats())
                yield return s;

            if (SpellSuccessModifier > 0f)
            {
                yield return new StatDrawEntry(
                    StatCategoryDefOf.Building,
                    Golems.GolemComponentOrderPlanner.Tr("TM_CircleStat_SuccessBonus", "Ritual success bonus"),
                    "+" + SpellSuccessModifier.ToStringPercent(),
                    Golems.GolemComponentOrderPlanner.Tr("TM_CircleStat_SuccessBonusDesc", "Material resonance bonus to magic circle ritual success chance."),
                    4200);
            }
            if (MaterialCostModifier > 0f)
            {
                yield return new StatDrawEntry(
                    StatCategoryDefOf.Building,
                    Golems.GolemComponentOrderPlanner.Tr("TM_CircleStat_MaterialRefund", "Reagent cost refund"),
                    MaterialCostModifier.ToStringPercent(),
                    Golems.GolemComponentOrderPlanner.Tr("TM_CircleStat_MaterialRefundDesc", "Fraction of ritual ingredients preserved by the circle's conductive inlay."),
                    4201);
            }
            if (DurationModifier > 0f)
            {
                yield return new StatDrawEntry(
                    StatCategoryDefOf.Building,
                    Golems.GolemComponentOrderPlanner.Tr("TM_CircleStat_DurationBonus", "Ritual duration bonus"),
                    "+" + DurationModifier.ToStringPercent(),
                    Golems.GolemComponentOrderPlanner.Tr("TM_CircleStat_DurationBonusDesc", "Increases duration of weather and world conditions invoked through this circle."),
                    4202);
            }
            if (ManaCostModifer > 0f)
            {
                yield return new StatDrawEntry(
                    StatCategoryDefOf.Building,
                    Golems.GolemComponentOrderPlanner.Tr("TM_CircleStat_ManaRefund", "Mana cost reduction"),
                    ManaCostModifer.ToStringPercent(),
                    Golems.GolemComponentOrderPlanner.Tr("TM_CircleStat_ManaRefundDesc", "Reduces total mana drained from participating mages."),
                    4203);
            }
            if (PointModifer > 0f)
            {
                yield return new StatDrawEntry(
                    StatCategoryDefOf.Building,
                    Golems.GolemComponentOrderPlanner.Tr("TM_CircleStat_EventPower", "Ritual magnitude bonus"),
                    "+" + PointModifer.ToStringPercent(),
                    Golems.GolemComponentOrderPlanner.Tr("TM_CircleStat_EventPowerDesc", "Amplifies event points and magnitude of rituals cast on this circle."),
                    4204);
            }
        }

        public override string GetInspectString()
        {
            var sb = new System.Text.StringBuilder();
            string baseStr = Current.Game?.questManager != null ? base.GetInspectString() : InspectStringPartsFromComps();
            if (!string.IsNullOrEmpty(baseStr))
                sb.AppendLine(baseStr);

            if (Spawned && Map?.mapPawns?.FreeColonistsSpawned != null)
            {
                int readyMages = 0;
                float pooledMana = 0f;
                List<Pawn> colonists = Map.mapPawns.FreeColonistsSpawned;
                for (int i = 0; i < colonists.Count; i++)
                {
                    Pawn p = colonists[i];
                    if (p == null || p.Dead || p.Downed) continue;
                    CompAbilityUserMagic mc = p.GetCompAbilityUserMagic();
                    if (mc != null && mc.IsMagicUser && mc.Mana != null)
                    {
                        readyMages++;
                        pooledMana += mc.Mana.CurLevel * 100f;
                    }
                }
                sb.AppendLine(Golems.GolemComponentOrderPlanner.Tr(
                    "TM_CircleInspect_MagesReady",
                    "Circle capacity: up to {0} mages · Colony mages ready: {1} ({2} MP)",
                    MaxCircleMageCapacity, readyMages, pooledMana.ToString("F0")));
            }

            var bonuses = new List<string>();
            if (SpellSuccessModifier > 0f) bonuses.Add($"+{SpellSuccessModifier:P0} {Golems.GolemComponentOrderPlanner.Tr("TM_CircleBonus_Success", "success")}");
            if (MaterialCostModifier > 0f) bonuses.Add($"-{MaterialCostModifier:P0} {Golems.GolemComponentOrderPlanner.Tr("TM_CircleBonus_Reagents", "reagents")}");
            if (DurationModifier > 0f) bonuses.Add($"+{DurationModifier:P0} {Golems.GolemComponentOrderPlanner.Tr("TM_CircleBonus_Duration", "duration")}");
            if (ManaCostModifer > 0f) bonuses.Add($"-{ManaCostModifer:P0} MP");
            if (PointModifer > 0f) bonuses.Add($"+{PointModifer:P0} {Golems.GolemComponentOrderPlanner.Tr("TM_CircleBonus_Power", "power")}");
            if (bonuses.Count > 0)
            {
                sb.AppendLine($"{Golems.GolemComponentOrderPlanner.Tr("TM_CircleInspect_MaterialBonus", "Material resonance")}: {string.Join(", ", bonuses)}");
            }

            if (Spawned && Map != null)
            {
                var flow = AetherFlow.MapComponent_AetherFlow.For(Map);
                if (flow != null && flow.PreviewStructureAetherFactor(GetCircleCenter, out int aetherPct, out float aetherEff))
                {
                    sb.AppendLine("TM_AetherStructureInspect".Translate(aetherPct, aetherEff.ToString("F2")));
                }
            }

            if (BillStack != null && BillStack.Count > 0)
            {
                int activeBills = 0;
                int pausedBills = 0;
                foreach (Bill b in BillStack)
                {
                    if (b == null || b.DeletedOrDereferenced) continue;
                    if (b.suspended) pausedBills++;
                    else activeBills++;
                }
                if (pausedBills > 0 && activeBills == 0)
                {
                    sb.AppendLine(Golems.GolemComponentOrderPlanner.Tr("TM_CircleInspect_Paused", "Ritual queue paused by player ({0})", pausedBills));
                }
            }

            return GenText.TrimEndNewlines(sb.ToString());
        }
    }
}
