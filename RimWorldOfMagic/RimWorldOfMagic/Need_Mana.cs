using System;
using RimWorld;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Verse;
using RimWorld.Planet;

namespace TorannMagic
{
    public class Need_Mana : Need  
    {
        public const float BaseGainPerTickRate = 150f;

        public const float BaseFallPerTick = 1E-05f;

        public const float ThreshVeryLow = 0.1f;

        public const float ThreshLow = 0.3f;

        public const float ThreshSatisfied = 0.5f;

        public const float ThreshHigh = 0.7f;

        public const float ThreshVeryHigh = 0.9f;

        public float lastNeed;
        private float lastCast = 0;

        public float drainMinion;
        public float drainUndead;
        public float drainUndeadAetherCovered;
        public int undeadControlUsedSlots;
        public int undeadControlCapSlots = AetherFlow.NecroControlUtility.BaseUndeadSlotCap;
        public float undeadControlTaxMult = 1f;
        public float drainManaWeakness; //arcane weakness
        public float drainManaSickness;
        public float drainManaDrain;
        public float drainManaSurge;
        public float drainSyrrium;
        public float drainSprites;
        public float drainSustainers; //not used
        public float drainStructures; //not used
        public float drainEnchantments; //not used
        public float drainEnergyHD;
        public float drainSigils;
        public float modifiedManaGain;
        public float baseManaGain;

        private static int cachedSenseDefCount = -1;
        private static HediffDef cachedSyrriumSenseDef;
        private static HediffDef cachedPomanaSenseDef;

        private static void EnsureSenseDefs()
        {
            int count = DefDatabase<HediffDef>.DefCount;
            if (count == cachedSenseDefCount) return;
            cachedSenseDefCount = count;
            cachedSyrriumSenseDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_SyrriumSenseHD");
            cachedPomanaSenseDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_PomanaSenseHD");
        }

        public float lastGainPct;

        public int ticksUntilBaseSet = 500;

        private int lastGainTick;
        private int lastSpiritIntervalTick = -1;
        private float dailyManaSpent = 0f;
        private int lastDailyManaDecayTick = -1;

        public float paracyteCountReduction = 0;
        private int lastParacyteCheck = 0;
        private int lastParacyteMapId = -1;
        private float lastThreshMaxLevel = -1f;

        protected new float curLevelInt;

        private float EffectiveUpperClamp(CompAbilityUserMagic comp)
        {
            float baseSurgeCap = comp != null ? 2f * comp.maxMP : 2f;
            return this.pawn?.ageTracker != null ? Mathf.Max(baseSurgeCap, this.MaxLevel) : baseSurgeCap;
        }

        public override float CurLevel
        {            
            get => curLevelInt;
            set
            {
                // the comp is added to pawns at runtime — early need construction
                // can outrun it, and a null here would throw from the clamp
                CompAbilityUserMagic comp = this.pawn?.GetCompAbilityUserMagic();
                curLevelInt = Mathf.Clamp(value, 0f, EffectiveUpperClamp(comp));
            }
        }

        public override float MaxLevel
        {
            get
            {
                CompAbilityUserMagic comp = this.pawn?.GetCompAbilityUserMagic();
                float maxMP = comp != null ? comp.maxMP : 1f;
                if (this.pawn?.ageTracker != null && this.pawn.ageTracker.AgeBiologicalYears < 13)
                {
                    maxMP -= (12f - this.pawn.ageTracker.AgeBiologicalYearsFloat) / 12f;
                }
                return maxMP;
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref curLevelInt, "curLevelInt", 1f);
            Scribe_Values.Look(ref lastSpiritIntervalTick, "TM_spiritIntervalTick", -1);
            Scribe_Values.Look(ref dailyManaSpent, "TM_dailyManaSpent", 0f);
            Scribe_Values.Look(ref lastDailyManaDecayTick, "TM_lastDailyManaDecayTick", -1);
        }

        public ManaPoolCategory CurCategory
        {
            get
            {
                bool flag = this.CurLevel < 0.1f;
                ManaPoolCategory result;
                if (flag)
                {
                    result = ManaPoolCategory.Drained;
                }
                else
                {
                    bool flag2 = this.CurLevel < 0.3f;
                    if (flag2)
                    {
                        result = ManaPoolCategory.Weakened;
                    }
                    else
                    {
                        bool flag3 = this.CurLevel < 0.5f;
                        if (flag3)
                        {
                            result = ManaPoolCategory.Steady;
                        }
                        else
                        {
                            bool flag4 = this.CurLevel < 0.7f;
                            if (flag4)
                            {
                                result = ManaPoolCategory.Flowing;
                            }
                            else
                            {
                                result = ManaPoolCategory.Surging;
                            }
                        }
                    }
                }
                return result;
            }
        }

        public override int GUIChangeArrow
        {
            get
            {
                if (this.CurLevel >= this.MaxLevel - 0.002f && this.lastGainPct >= -1e-5f)
                    return 0;
                if (this.lastGainPct > 1e-5f)
                    return 1;
                if (this.lastGainPct < -1e-5f)
                    return -1;
                return 0;
            }
        }

        public override float CurInstantLevel
        {
            get
            {
                return this.CurLevel;
            }
        }

        static Need_Mana()
        {
        }

        public Need_Mana(Pawn pawn) : base(pawn)
		{
            this.lastGainTick = -999;
            this.threshPercents = new List<float>();
            this.threshPercents.Add((0.25f / this.MaxLevel));
            this.threshPercents.Add((0.5f / this.MaxLevel));
            this.threshPercents.Add((0.75f / this.MaxLevel));         
        }

        private void AdjustThresh()
        {
            float max = this.MaxLevel;
            if (max == lastThreshMaxLevel && this.threshPercents.Count > 0) return;
            lastThreshMaxLevel = max;
            this.threshPercents.Clear();
            this.threshPercents.Add((0.25f / max));
            this.threshPercents.Add((0.5f / max));
            this.threshPercents.Add((0.75f / max));
            if (max > 1f) this.threshPercents.Add((1f / max));
            if (max > 1.25f) this.threshPercents.Add((1.25f / max));
            if (max > 1.5f) this.threshPercents.Add((1.5f / max));
            if (max > 1.75f) this.threshPercents.Add((1.75f / max));
            if (max > 2f) this.threshPercents.Add((2f / max));
            if (max > 2.5f) this.threshPercents.Add((2.5f / max));
            if (max > 3f) this.threshPercents.Add((3f / max));
            if (max > 4f) this.threshPercents.Add((4f / max));
            if (max > 5f) this.threshPercents.Add((5f / max));
        }

        // Need's constructor calls SetInitialLevel before the tracker assigns def.
        // Visibility belongs to this pawn, never to the shared NeedDef.
        public override bool ShowOnNeedList => base.ShowOnNeedList &&
            !(this.pawn.story?.traits?.HasTrait(TorannMagicDefOf.Faceless) ?? false);

        public override void SetInitialLevel()
        {
            this.CurLevel = 0.8f;
        }

        public void GainNeed(float amount)
        {            
            bool spiritOwner = ClassProgression.SpiritRebirthBody.RetainsNeeds(base.pawn);
            if (ClassProgression.SpiritRebirthEnergy.Marked(base.pawn) && !spiritOwner) return;
            DecayDailyManaStrain();
            PurgeDisabledArcaneWeaknessIfNeeded();
            if (!base.pawn.DestroyedOrNull() && !base.pawn.Dead && base.pawn.story != null && base.pawn.story.traits != null && (spiritOwner || !base.pawn.story.traits.HasTrait(TorannMagicDefOf.Faceless)))
            {                
                Pawn pawn = base.pawn;
                CompAbilityUserMagic comp = pawn.GetCompAbilityUserMagic();
                if (spiritOwner && comp?.ExistingMagicData == null) return;
                if (comp != null && (spiritOwner ? comp.ExistingMagicData != null : comp.MagicData != null) && (spiritOwner || comp.IsMagicUser) && pawn.Faction != null)
                {                    
                    if (!pawn.Faction.IsPlayer && pawn.Map != null)
                    {
                        amount *= (0.025f);
                        amount = RoyaltyResourceRecovery.Gain(pawn, amount, mana: true);
                        bool aetherOnNpc = ModOptions.Settings.Instance == null || ModOptions.Settings.Instance.enableAetherFlow;
                        if (aetherOnNpc && pawn.Spawned)
                        {
                            var npcFlow = AetherFlow.MapComponent_AetherFlow.For(pawn.Map);
                            if (npcFlow != null)
                            {
                                float npcMissing = Mathf.Max(0f, this.MaxLevel - this.CurLevel);
                                float npcReq = Mathf.Min(Mathf.Max(0f, amount), Mathf.Min(npcMissing, 0.005f));
                                float npcFactor = npcFlow.EvaluateOrConsumeMageRegenFactor(pawn, npcReq, out _);
                                if (npcFactor < 0f)
                                {
                                    amount = 0.0025f * npcFactor;
                                }
                                else
                                {
                                    amount *= npcFactor;
                                }
                            }
                        }
                        if (amount >= 0f)
                            amount = Mathf.Min(amount, Mathf.Max(0f, this.MaxLevel - this.CurLevel));
                        this.curLevelInt = Mathf.Max(0f, this.curLevelInt + amount);
                    }
                    else
                    {
                                                
                        int manaRegen = spiritOwner ? ClassProgression.SpiritRebirthRuntime.SavedRank(comp.MagicData, "TM_global_regen_pwr") : pawn.GetCompAbilityUserMagic().MagicData.MagicPowerSkill_global_regen.FirstOrDefault((MagicPowerSkill x) => x.label == "TM_global_regen_pwr").level;
                        this.baseManaGain = (amount * (0.0012f) * ModOptions.Settings.Instance.needMultiplier);
                        amount *= (((0.0012f * comp.mpRegenRate)) * ModOptions.Settings.Instance.needMultiplier);
                        amount = RoyaltyResourceRecovery.Gain(pawn, amount, mana: true);
                        this.modifiedManaGain = amount - this.baseManaGain;

                        if (pawn.health != null && pawn.health.hediffSet != null)
                        {
                            if(comp.BrandPawns != null && comp.BrandPawns.Count > 0)
                            {
                                drainSigils = comp.BrandPawns.Count * (TorannMagicDefOf.TM_Branding.upkeepRegenCost * (1f - (TorannMagicDefOf.TM_Branding.upkeepEfficiencyPercent * (spiritOwner ? ClassProgression.SpiritRebirthRuntime.SavedRank(comp.MagicData, TorannMagicDefOf.TM_Branding, "_eff") : comp.MagicData.GetSkill_Efficiency(TorannMagicDefOf.TM_Branding).level))));
                                if(comp.sigilSurging)
                                {
                                    drainSigils *= 3f;
                                }
                            }
                            else
                            {
                                drainSigils = 0;
                            }

                            Hediff hdRegen = pawn.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_EnergyRegenHD);
                            if (hdRegen != null)
                            {
                                drainEnergyHD = (amount * hdRegen.Severity) - amount;
                                amount *= hdRegen.Severity;
                            }
                            else
                            {
                                drainEnergyHD = 0;
                            }
                        
                            //Syrrium modifier
                            EnsureSenseDefs();
                            if (cachedSyrriumSenseDef != null && this.pawn.health.hediffSet.HasHediff(cachedSyrriumSenseDef, false))
                            {
                                this.drainSyrrium = this.baseManaGain * .5f;
                                amount += this.drainSyrrium;                            
                            }
                            else if(cachedPomanaSenseDef != null && this.pawn.health.hediffSet.HasHediff(cachedPomanaSenseDef, false))
                            {
                                this.drainSyrrium = this.baseManaGain * .2f;
                                amount += this.drainSyrrium;
                            }
                            else
                            {
                                this.drainSyrrium = 0;
                            }

                            //Mana drain modifier
                            if (pawn.Map != null && pawn.Map.GameConditionManager.ConditionIsActive(TorannMagicDefOf.ManaDrain))
                            {
                                this.drainManaDrain = 2*amount;
                                //Arcane weakness modifier
                                if (pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_ArcaneWeakness))
                                {
                                    this.drainManaWeakness = .75f * this.modifiedManaGain;
                                }
                                else
                                {
                                    this.drainManaWeakness = 0;
                                }
                                amount = (-1 * amount) - this.drainManaWeakness;                            
                                this.drainManaSurge = 0f;
                            }
                            else if (pawn.Map != null && pawn.Map.GameConditionManager.ConditionIsActive(TorannMagicDefOf.ManaSurge))
                            {
                                //Arcane weakness modifier
                                this.drainManaSurge = (2.25f * amount) - amount;
                                amount = (2.25f * amount);
                                if (pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_ArcaneWeakness))
                                {
                                    this.drainManaWeakness = .75f * this.baseManaGain;
                                }
                                else
                                {
                                    this.drainManaWeakness = 0;
                                }
                                amount -= this.drainManaWeakness;
                                this.drainManaDrain = 0;                            
                            }
                            else
                            {
                                //Arcane weakness modifier (75% penalty on positive natural gain; never pushes net regen negative on its own)
                                if (pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_ArcaneWeakness))
                                {
                                    this.drainManaWeakness = amount > 0f ? Mathf.Min(amount, .75f * this.baseManaGain) : 0f;
                                }
                                else
                                {
                                    this.drainManaWeakness = 0;
                                }
                                amount -= this.drainManaWeakness;
                                this.drainManaDrain = 0;
                                this.drainManaSurge = 0;
                            }
                        }
                        else
                        {
                            drainManaWeakness = 0;
                            drainManaSurge = 0;
                            drainManaDrain = 0;
                            drainEnergyHD = 0;
                            drainSyrrium = 0;
                            drainSigils = 0;
                        }

                        //Paracyte modifier
                        if (TorannMagicDefOf.TM_Plant_Paracyte != null && pawn.Map?.listerThings != null && pawn.Map.mapPawns != null)
                        {
                            int nowTick = Find.TickManager.TicksGame;
                            int curMapId = pawn.Map.uniqueID;
                            if (nowTick >= this.lastParacyteCheck || (this.lastParacyteMapId >= 0 && curMapId != this.lastParacyteMapId))
                            {
                                this.lastParacyteCheck = nowTick + 3000;
                                this.lastParacyteMapId = curMapId;
                                List<Thing> paracyteBushes = this.pawn.Map.listerThings.ThingsOfDef(TorannMagicDefOf.TM_Plant_Paracyte);
                                int paracyteCount = paracyteBushes.Count;
                                int mageCount = 0;
                                if (ModOptions.Settings.Instance.paracyteMagesCount)
                                {
                                    IReadOnlyList<Pawn> mapPawns = this.pawn.Map.mapPawns.AllPawnsSpawned;
                                    for (int i = 0; i < mapPawns.Count; i++)
                                    {
                                        Pawn mapPawn = mapPawns[i];
                                        if (mapPawn != null && mapPawn.Spawned && !mapPawn.Dead && !mapPawn.AnimalOrWildMan())
                                        {
                                            CompAbilityUserMagic mageCheck = mapPawn.GetCompAbilityUserMagic();
                                            if (mageCheck != null && mageCheck.IsMagicUser && mapPawn.story?.traits != null && !mapPawn.story.traits.HasTrait(TorannMagicDefOf.Faceless))
                                            {
                                                mageCount++;
                                            }
                                        }
                                    }
                                }

                                int mapManaDrainerCount = paracyteCount + (2 * mageCount);
                                if (mapManaDrainerCount > ModOptions.Settings.Instance.paracyteSoftCap)
                                {
                                    mapManaDrainerCount -= Mathf.RoundToInt(ModOptions.Settings.Instance.paracyteSoftCap);
                                }
                                else
                                {
                                    mapManaDrainerCount = 0;
                                }
                                this.paracyteCountReduction = 0.000005f * mapManaDrainerCount;
                            }
                            amount -= this.paracyteCountReduction;
                        }
                        else
                        {
                            this.paracyteCountReduction = 0f;
                        }

                        //Summoned minion modifier
                        if (comp.summonedMinions.Count > 0)
                        {
                            int summonerEff = spiritOwner ? ClassProgression.SpiritRebirthRuntime.SavedRank(comp.MagicData, "TM_SummonMinion_eff") : pawn.GetCompAbilityUserMagic().MagicData.MagicPowerSkill_SummonMinion.FirstOrDefault((MagicPowerSkill x) => x.label == "TM_SummonMinion_eff").level;
                            this.drainMinion = (0.0012f * (comp.summonedMinions.Count * (.2f - (.01f * summonerEff))));
                            amount -= this.drainMinion;
                        }
                        else
                        {
                            this.drainMinion = 0;
                        }

                        //Earth sprite modifier
                        if(comp.earthSpriteType != 0)
                        {
                            int manaDeviant = spiritOwner ? ClassProgression.SpiritRebirthRuntime.SavedRank(comp.MagicData, "TM_EarthSprites_ver") : pawn.GetCompAbilityUserMagic().MagicData.MagicPowerSkill_EarthSprites.FirstOrDefault((MagicPowerSkill x) => x.label == "TM_EarthSprites_ver").level;
                            this.drainSprites = (0.0012f * (.6f - (.07f * manaDeviant)));
                            amount -= this.drainSprites;
                        }
                        else
                        {
                            this.drainSprites = 0;
                        }

                        //Undead modifier
                        float necroReduction = 0f;
                        float undeadCount = 0f;

                        if (ModOptions.Settings.Instance.undeadUpkeepMultiplier > 0f && comp.supportedUndead != null && comp.supportedUndead.Count > 0)
                        {
                            comp.supportedUndead.RemoveAll(t => !(t is Pawn p) || p.Destroyed || p.Dead);
                            if (comp.supportedUndead.Count == 0)
                            {
                                comp.ResolveUndead();
                            }
                        }

                        if (ModOptions.Settings.Instance.undeadUpkeepMultiplier > 0f && comp.supportedUndead != null && comp.supportedUndead.Count > 0)
                        {
                            Apparel orb = TM_Calc.GetNecroticOrb(this.pawn);
                            float orbEnergy = 0f;
                            float orbCount = 0f;
                            if (orb != null)
                            {
                                Enchantment.CompEnchantedItem orbComp = orb.GetComp<Enchantment.CompEnchantedItem>();
                                if (orbComp != null && orbComp.NecroticEnergy > 0f)
                                {
                                    orbEnergy = orbComp.NecroticEnergy;
                                    orbCount++;
                                }
                            }

                            int eff = spiritOwner
                                ? ClassProgression.SpiritRebirthRuntime.SavedRank(comp.MagicData, "TM_RaiseUndead_eff")
                                : (comp.MagicData.MagicPowerSkill_RaiseUndead.FirstOrDefault((MagicPowerSkill x) => x.label == "TM_RaiseUndead_eff")?.level ?? 0);
                            float orbReduction = (orb != null && orbEnergy > 0f) ? .75f : 1f;
                            float shroudMultiplier = 1f;
                            if (pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_ShroudOfUndeathHD))
                            {
                                Hediff hd = pawn.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_ShroudOfUndeathHD);
                                shroudMultiplier = Mathf.Max(0f, 1f - hd.Severity);
                            }

                            float perUnitManaCost = (((0.0012f * (.15f - (.15f * (.1f * eff)))) * orbReduction) * ModOptions.Settings.Instance.undeadUpkeepMultiplier * shroudMultiplier);
                            bool aetherUndeadUpkeep = ModOptions.Settings.Instance == null || ModOptions.Settings.Instance.enableAetherFlow;

                            float aetherCoveredMana = 0f;
                            float fallbackMana = 0f;
                            List<Pawn> underfedUndead = null;

                            for (int u = 0; u < comp.supportedUndead.Count; u++)
                            {
                                if (!(comp.supportedUndead[u] is Pawn current) || current.Destroyed || current.Dead || current.health?.hediffSet == null)
                                    continue;
                                float unitWeight = GetSingleUndeadUpkeepWeight(current);
                                if (unitWeight <= 0f)
                                    continue;

                                undeadCount += unitWeight;
                                float maxAetherShare = ModOptions.Settings.ClampUndeadAetherCoverageShare(
                                    ModOptions.Settings.Instance?.undeadAetherCoverageShare ?? 0.50f);
                                float costMult = 1.0f;
                                if (aetherUndeadUpkeep && current.Spawned && current.Map != null)
                                {
                                    var uFlow = AetherFlow.MapComponent_AetherFlow.For(current.Map);
                                    if (uFlow != null)
                                        uFlow.SampleUndeadUpkeepModifiers(current, out _, out maxAetherShare, out costMult);
                                }
                                float pawnManaNeeded = unitWeight * perUnitManaCost * costMult;
                                UndeadInternalManaBuffer.StepUpkeep(
                                    current,
                                    unitWeight,
                                    pawnManaNeeded,
                                    aetherUndeadUpkeep,
                                    out float aetherPaid,
                                    out float unmet,
                                    out _,
                                    maxAetherShare);
                                aetherCoveredMana += aetherPaid;
                                fallbackMana += unmet;
                                if (unmet > 1e-6f)
                                {
                                    underfedUndead ??= new List<Pawn>();
                                    underfedUndead.Add(current);
                                }
                            }

                            float fallbackUnits = perUnitManaCost > 1e-7f ? (fallbackMana / perUnitManaCost) : 0f;

                            if (comp.Mana != null && comp.Mana.CurLevel < 0.01f)
                            {
                                if (fallbackUnits > 0.01f)
                                {
                                    if (orbEnergy > 0f)
                                    {
                                        Enchantment.CompEnchantedItem itemComp = orb.GetComp<Enchantment.CompEnchantedItem>();
                                        if (itemComp != null)
                                        {
                                            itemComp.NecroticEnergy -= (0.12f * .15f * fallbackUnits);
                                            fallbackUnits = 0f;
                                            fallbackMana = 0f;
                                        }
                                    }
                                    else if (this.CurLevel < 0.01f)
                                    {
                                        // Only collapse an undead that could not be sustained by ambient Aether or the Necromancer.
                                        Pawn current = (underfedUndead != null && underfedUndead.Count > 0)
                                            ? underfedUndead.RandomElementWithFallback()
                                            : comp.supportedUndead.OfType<Pawn>().Where(p => p != null && !p.Destroyed && !p.Dead).RandomElementWithFallback();
                                        if (current != null)
                                        {
                                            float collapsedWeight = Mathf.Max(1f, GetSingleUndeadUpkeepWeight(current));
                                            Messages.Message("TM_UndeadCollapsed".Translate(
                                                pawn.LabelShort,
                                                current.LabelShort
                                            ), MessageTypeDefOf.NegativeEvent);
                                            comp.supportedUndead.Remove(current);
                                            Map dropMap = current.Map ?? current.MapHeld;
                                            IntVec3 dropPos = current.Spawned ? current.Position : current.PositionHeld;
                                            if (dropMap != null && dropPos.IsValid && dropPos.InBounds(dropMap))
                                            {
                                                if (!current.RaceProps.Animal)
                                                {
                                                    current.inventory?.DropAllNearPawn(dropPos, false, true);
                                                    current.equipment?.DropAllEquipment(dropPos, false);
                                                    current.apparel?.DropAll(dropPos, false);
                                                }
                                                if (current.Spawned && current.Map != null)
                                                {
                                                    TM_MoteMaker.ThrowBloodSquirt(dropPos.ToVector3Shifted(), current.Map, 2.5f);
                                                }
                                            }
                                            else if (current.ParentHolder != null && current.ParentHolder is Caravan van)
                                            {
                                                van.RemovePawn(current);
                                            }
                                            TorannMagicMod.ReleaseAndDestroyUndead(current, comp);
                                            fallbackUnits = Mathf.Max(0f, fallbackUnits - collapsedWeight);
                                            fallbackMana = Mathf.Max(0f, fallbackMana - collapsedWeight * perUnitManaCost);
                                            this.curLevelInt = .12f + (.025f * manaRegen);
                                        }
                                    }
                                }
                            }
                            else
                            {
                                if (orb != null && orbEnergy <= 100f)
                                {
                                    fallbackMana += (orbCount * 2f) * perUnitManaCost;
                                    Enchantment.CompEnchantedItem itemComp = orb.GetComp<Enchantment.CompEnchantedItem>();
                                    if (itemComp != null)
                                    {
                                        itemComp.NecroticEnergy += 0.036f;
                                    }
                                }
                            }

                            if (AetherFlow.AetherFlowToggleUtility.IsEnabled && (ModOptions.Settings.Instance?.enableUndeadSlotLimit ?? true))
                            {
                                int usedSlots = AetherFlow.NecroControlUtility.GetTotalUsedUndeadSlots(comp);
                                int capSlots = AetherFlow.NecroControlUtility.GetEffectiveUndeadCap(pawn, out _);
                                float taxMult = AetherFlow.NecroControlUtility.GetControlTaxMultiplier(usedSlots, capSlots);
                                this.undeadControlUsedSlots = usedSlots;
                                this.undeadControlCapSlots = capSlots;
                                this.undeadControlTaxMult = taxMult;
                                necroReduction = fallbackMana * taxMult;
                            }
                            else
                            {
                                this.undeadControlUsedSlots = 0;
                                this.undeadControlCapSlots = AetherFlow.NecroControlUtility.BaseUndeadSlotCap;
                                this.undeadControlTaxMult = 1f;
                                necroReduction = fallbackMana;
                            }
                            this.drainUndeadAetherCovered = aetherCoveredMana;
                            this.drainUndead = necroReduction;
                            amount -= necroReduction;
                        }
                        else
                        {
                            this.drainUndead = 0f;
                            this.drainUndeadAetherCovered = 0f;
                            this.undeadControlUsedSlots = 0;
                            this.undeadControlCapSlots = AetherFlow.NecroControlUtility.GetEffectiveUndeadCap(pawn, out _);
                            this.undeadControlTaxMult = 1f;
                        }

                        if (!spiritOwner && this.CurLevel < .01f && amount < 0 && pawn.Map != null && pawn.Spawned)
                        {
                            float pain = pawn.health.hediffSet.PainTotal;
                            float con = pawn.health.capacities.GetLevel(PawnCapacityDefOf.Consciousness);
                            float sev = (.015f * (1 + (3 * pain) + (1 - con)));
                            HealthUtility.AdjustSeverity(pawn, TorannMagicDefOf.TM_ManaSickness, sev);
                        }

                        if (pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_ArcaneSickness))
                        {
                            this.drainManaSickness = amount;
                            amount = 0;
                            //no mana gain
                        }
                        else
                        {
                            this.drainManaSickness = 0;
                        }

                        amount = ClassProgression.InfiniteAttributeEffects.Regeneration(pawn,true,amount);
                        bool aetherOn = ModOptions.Settings.Instance == null || ModOptions.Settings.Instance.enableAetherFlow;
                        if (aetherOn && pawn.Spawned && pawn.Map != null)
                        {
                            var aetherFlow = AetherFlow.MapComponent_AetherFlow.For(pawn.Map);
                            if (aetherFlow != null)
                            {
                                float missing = Mathf.Max(0f, MaxLevel - comp.Mana.CurLevel);
                                float needed = amount > 0f ? Mathf.Min(amount, missing) : 0f;
                                float aetherFactor = aetherFlow.EvaluateOrConsumeMageRegenFactor(pawn, needed, out float impOffset);
                                float signedMult = aetherFactor + impOffset;
                                if (signedMult < 0f)
                                {
                                    float drainBase = amount > 0.0002f ? amount : 0.0018f;
                                    amount = (amount < 0f ? amount : 0f) + drainBase * signedMult;
                                }
                                else if (amount > 0f)
                                {
                                    amount *= signedMult;
                                }
                            }
                        }
                        this.lastGainPct = amount;

                        if (comp.Mana.CurLevel < MaxLevel || amount < 0f)
                        {
                            comp.Mana.CurLevel = Mathf.Max(comp.Mana.CurLevel + amount, 0f);
                        }
                        //comp.Mana.curLevelInt = Mathf.Clamp(comp.Mana.curLevelInt += amount, 0f, this.MaxLevel);

                        lastNeed = this.CurLevel;
                        this.lastGainTick = Find.TickManager.TicksGame;
                    }

                    if (CurLevel < 0)
                    {
                        CurLevel = 0;
                    }
                    else if (CurLevel > (MaxLevel + .01f))
                    {
                        CurLevel -= .005f;
                    }
                    else if (CurLevel > (MaxLevel))
                    {
                        CurLevel = MaxLevel;
                    }
                }
                else
                {
                    this.curLevelInt = 0;
                }
                AdjustThresh();
            }
            //else
            //{                
            //    Pawn pawn = base.pawn;
            //    CompAbilityUserMagic comp = pawn.GetCompAbilityUserMagic();
            //    if (comp != null)
            //    {
            //        if (comp.IsMagicUser && comp.Mana != null)
            //        {
            //            
            //            MagicPowerSkill manaRegen = comp.MagicData.MagicPowerSkill_global_regen.FirstOrDefault((MagicPowerSkill x) => x.label == "TM_global_regen_pwr");
            //            amount *= ((0.0012f + 0.00006f * manaRegen.level) * comp.mpRegenRate * ModOptions.Settings.Instance.needMultiplier);
            //            amount = Mathf.Min(amount, this.MaxLevel - this.CurLevel);
            //            comp.Mana.CurLevel = Mathf.Max(comp.Mana.CurLevel += amount, 0f);
            //        }
            //    }
            //}
            
        }        

        public static bool IsArcaneWeaknessEnabled
            => ModOptions.Settings.Instance == null || ModOptions.Settings.Instance.enableArcaneWeakness;

        public float DailyManaThresholdDisplay
            => ModOptions.Settings.ClampArcaneWeaknessDailyManaLimit(ModOptions.Settings.Instance?.arcaneWeaknessDailyManaLimit ?? 300f);

        private float DailyManaThresholdInternal
            => DailyManaThresholdDisplay * 0.01f;

        public float DailyManaSpentDisplay
        {
            get
            {
                DecayDailyManaStrain();
                return dailyManaSpent * 100f;
            }
        }

        private static bool IsPlayerAutocastSubject(Pawn physicalBody, Pawn owner)
        {
            Pawn actor = physicalBody ?? owner;
            if (actor == null) return false;
            if (actor.Faction != null && actor.Faction.def == null)
                return true;
            if (Current.Game?.World?.factionManager == null || Faction.OfPlayerSilentFail == null)
                return actor.Faction == null || !AutoCast.TM_AutocastCombat.RequiresCombat(actor);
            return !AutoCast.TM_AutocastCombat.RequiresCombat(actor);
        }

        public static bool AllowsAutocastManaSpend(Pawn caster, TMAbilityDef ability, bool? draftedOverride = null)
        {
            if (caster == null || ability == null)
                return true;
            if (!IsArcaneWeaknessEnabled)
                return true;

            var s = ModOptions.Settings.Instance;
            if (s != null && !s.autocastRespectDailyManaLimit)
                return true;

            Pawn owner = ClassProgression.SpiritRebirthState.TryGetPossessingSpirit(caster, out Pawn soul) && soul != null
                ? soul
                : caster;
            if (!IsPlayerAutocastSubject(caster, owner))
                return true;

            if (HasCurseDrivenWeakness(owner) || HasCurseDrivenWeakness(caster))
                return true;

            if (!ability.consumeEnergy)
                return true;

            CompAbilityUserMagic comp = owner.GetCompAbilityUserMagic();
            Need_Mana mana = comp?.Mana;
            if (comp == null || mana == null)
                return true;

            float costInternal = comp.ActualManaCost(ability);
            if (!float.IsFinite(costInternal) || costInternal <= 0.0001f)
                return true;

            float limitDisplay = mana.DailyManaThresholdDisplay;
            float reserveDisplay = s != null
                ? ModOptions.Settings.ClampAutocastDailyManaReserve(s.autocastDailyManaReserve)
                : 60f;
            bool isDrafted = draftedOverride ?? (caster.Drafted || owner.Drafted);
            float allowedMaxDisplay = isDrafted
                ? limitDisplay
                : Mathf.Max(0f, limitDisplay - reserveDisplay);

            float projectedDisplay = mana.DailyManaSpentDisplay + (costInternal * 100f);
            return projectedDisplay <= (allowedMaxDisplay + 0.01f);
        }

        public static bool HasCurseDrivenWeakness(Pawn p)
        {
            if (p == null) return false;
            if (TorannMagicDefOf.TM_CursedTD != null && p.story?.traits?.HasTrait(TorannMagicDefOf.TM_CursedTD) == true)
                return true;
            var hediffs = p.health?.hediffSet?.hediffs;
            if (hediffs != null)
            {
                for (int i = 0; i < hediffs.Count; i++)
                {
                    string dn = hediffs[i]?.def?.defName;
                    if (dn == "TM_CursedHD" || dn == "TM_SpiritDistortionHD")
                        return true;
                }
            }
            return false;
        }

        private void PurgeDisabledArcaneWeaknessIfNeeded()
        {
            if (IsArcaneWeaknessEnabled) return;
            dailyManaSpent = 0f;
            if (pawn?.health?.hediffSet == null || TorannMagicDefOf.TM_ArcaneWeakness == null || HasCurseDrivenWeakness(pawn))
                return;
            Hediff existing = pawn.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_ArcaneWeakness);
            if (existing != null)
            {
                pawn.health.RemoveHediff(existing);
            }
        }

        private void DecayDailyManaStrain()
        {
            if (!IsArcaneWeaknessEnabled)
            {
                dailyManaSpent = 0f;
                return;
            }
            int now = Find.TickManager?.TicksGame ?? -1;
            if (now < 0) return;
            if (lastDailyManaDecayTick < 0 || now < lastDailyManaDecayTick)
            {
                lastDailyManaDecayTick = now;
                return;
            }
            int elapsed = now - lastDailyManaDecayTick;
            if (elapsed <= 0) return;
            lastDailyManaDecayTick = now;
            if (dailyManaSpent <= 0f)
            {
                dailyManaSpent = 0f;
                return;
            }
            float decayPerDay = DailyManaThresholdInternal;
            dailyManaSpent = Mathf.Max(0f, dailyManaSpent - decayPerDay * (elapsed / 60000f));
        }

        private static float CumulativeOverexertionSeverity(float overInternal)
        {
            if (overInternal <= 0f) return 0f;
            return 2.5f * overInternal + 0.75f * overInternal * overInternal;
        }

        public void RecordManaStrain(float amount)
        {
            if (amount <= 0f || pawn?.health?.hediffSet == null || TorannMagicDefOf.TM_ArcaneWeakness == null)
                return;

            // Cursed mages continue receiving immediate curse relief on every >25-mana cast.
            if (TorannMagicDefOf.TM_CursedTD != null && pawn.story?.traits?.HasTrait(TorannMagicDefOf.TM_CursedTD) == true)
            {
                float relief = 0f;
                if (amount > .25f && amount < .45f)
                {
                    relief = (amount - .25f) * 10f;
                }
                else if (amount >= .45f && amount < .79f)
                {
                    relief = 2f + (amount - .45f) * 30f;
                }
                else if (amount >= .79f && amount < 5f)
                {
                    int curTick = Find.TickManager?.TicksGame ?? -1;
                    if (curTick < 0 || lastCast != curTick)
                    {
                        if (curTick >= 0) this.lastCast = curTick;
                        relief = 12.5f + (amount - .79f) * 75f;
                    }
                }
                if (relief > 0f)
                {
                    HealthUtility.AdjustSeverity(pawn, TorannMagicDefOf.TM_ArcaneWeakness, -relief);
                }
                return;
            }

            if (!IsArcaneWeaknessEnabled)
            {
                PurgeDisabledArcaneWeaknessIfNeeded();
                return;
            }

            DecayDailyManaStrain();
            float threshold = DailyManaThresholdInternal;
            float prevSpent = dailyManaSpent;
            float nextSpent = Mathf.Min(threshold + 12f, prevSpent + amount);
            dailyManaSpent = nextSpent;

            if (nextSpent <= threshold)
                return;

            float prevOver = Mathf.Max(0f, prevSpent - threshold);
            float nextOver = nextSpent - threshold;
            float sev = CumulativeOverexertionSeverity(nextOver) - CumulativeOverexertionSeverity(prevOver);
            if (sev <= 0f) return;

            if (TorannMagicDefOf.TM_EnlightenedTD != null && pawn.story?.traits?.HasTrait(TorannMagicDefOf.TM_EnlightenedTD) == true)
            {
                sev *= .5f;
            }
            HealthUtility.AdjustSeverity(pawn, TorannMagicDefOf.TM_ArcaneWeakness, sev);
        }

        public static float GetSingleUndeadUpkeepWeight(Pawn current)
        {
            if (current == null || current.Destroyed || current.Dead || current.health?.hediffSet == null)
                return 0f;
            float weight = 0f;
            if (current.RaceProps.Humanlike && current.health.hediffSet.HasHediff(TorannMagicDefOf.TM_UndeadHD))
            {
                weight += 2f;
                if (current.health.hediffSet.HasHediff(TorannMagicDefOf.TM_BrittleBonesHD)
                    || current.health.hediffSet.HasHediff(TorannMagicDefOf.TM_SlaggedHD))
                {
                    weight += 1f;
                }
            }
            if (current.RaceProps.Animal && current.health.hediffSet.HasHediff(TorannMagicDefOf.TM_UndeadAnimalHD))
            {
                if (current.kindDef != null && current.kindDef.combatPower != 0f)
                {
                    weight += current.kindDef.combatPower / 100f;
                }
                else
                {
                    weight += 1f;
                }
            }
            return weight;
        }

        public void UseMagicPower(float amount)
        {
            this.curLevelInt = Mathf.Clamp(this.curLevelInt - amount, 0f, EffectiveUpperClamp(this.pawn?.GetCompAbilityUserMagic()));
            RecordManaStrain(amount);
        }

        public void UseMagicPower(float amount, float strainAmount)
        {
            this.curLevelInt = Mathf.Clamp(this.curLevelInt - amount, 0f, EffectiveUpperClamp(this.pawn?.GetCompAbilityUserMagic()));
            RecordManaStrain(Mathf.Min(amount, Mathf.Max(0f, strainAmount)));
        }

        public override void NeedInterval()
        {
            if (ClassProgression.SpiritRebirthEnergy.Marked(pawn))
            {
                if (!ClassProgression.SpiritRebirthBody.RetainsNeeds(pawn)) return;
                int now = Find.TickManager.TicksGame;
                if (lastSpiritIntervalTick >= 0 && now - lastSpiritIntervalTick < 150) return;
                lastSpiritIntervalTick = now;
            }
            this.GainNeed(1f);
        }

        public static string FormatDailyManaTooltipLines(Pawn pawn)
            => FormatDailyManaTooltipLines(pawn, pawn?.GetCompAbilityUserMagic()?.Mana);

        internal static string FormatDailyManaTooltipLines(Pawn pawn, Need_Mana mana)
        {
            if (pawn == null || mana == null || !IsArcaneWeaknessEnabled || HasCurseDrivenWeakness(pawn))
                return string.Empty;
            int spentDisp = Mathf.RoundToInt(mana.DailyManaSpentDisplay);
            int limitDisp = Mathf.RoundToInt(mana.DailyManaThresholdDisplay);
            string strainLine = LanguageDatabase.activeLanguage != null && "TM_DailyManaStrainTooltipLine".CanTranslate()
                ? "TM_DailyManaStrainTooltipLine".Translate(spentDisp, limitDisp).Resolve()
                : $"Daily mana expenditure: {spentDisp} / {limitDisp} (Arcane Weakness threshold)";
            var s = ModOptions.Settings.Instance;
            if (s == null || s.autocastRespectDailyManaLimit)
            {
                int resDisp = Mathf.RoundToInt(s != null ? ModOptions.Settings.ClampAutocastDailyManaReserve(s.autocastDailyManaReserve) : 60f);
                int capDisp = Mathf.Max(0, limitDisp - resDisp);
                string capLine = LanguageDatabase.activeLanguage != null && "TM_DailyManaAutocastCapTooltipLine".CanTranslate()
                    ? "TM_DailyManaAutocastCapTooltipLine".Translate(capDisp, limitDisp, resDisp).Resolve()
                    : $"Undrafted autocast daily cap: {capDisp} / {limitDisp} ({resDisp} reserved)";
                return strainLine + "\n" + capLine;
            }
            return strainLine;
        }

        public override string GetTipString()
        {
            string header = string.Concat(new string[]
            {
                this.LabelCap,
                ": ",
                (this.CurLevel / .01f).ToString("n2"),
                "\n",
                this.def?.description ?? string.Empty
            });
            var bd = Hud.TMUpkeepBreakdown.BuildMana(this.pawn);
            string detail = Hud.TMUpkeepBreakdown.FormatTooltipSection(bd);
            string dailyLines = FormatDailyManaTooltipLines(this.pawn, this);
            if (!string.IsNullOrEmpty(dailyLines))
            {
                detail = string.IsNullOrEmpty(detail) ? dailyLines : (detail + "\n" + dailyLines);
            }
            if (this.pawn != null && this.pawn.Spawned && this.pawn.Map != null)
            {
                var aetherFlow = AetherFlow.MapComponent_AetherFlow.For(this.pawn.Map);
                if (aetherFlow != null && aetherFlow.PreviewMageRegenFactor(this.pawn, out int aetherPct, out float aetherMult))
                {
                    string aetherLine = "TM_AetherManaTooltipLine".CanTranslate()
                        ? "TM_AetherManaTooltipLine".Translate(aetherPct, aetherMult.ToString("0.00")).Resolve()
                        : $"Local Aether density: {aetherPct}% (×{aetherMult:0.00} mana recovery)";
                    detail = string.IsNullOrEmpty(detail) ? aetherLine : (detail + "\n" + aetherLine);
                }
            }
            return string.IsNullOrEmpty(detail) ? header : header + "\n\n" + detail;
        }

        public override void DrawOnGUI(Rect rect, int maxThresholdMarkers = int.MaxValue, float customMargin = -1, bool drawArrows = true, bool doTooltip = true, Rect? rectForTooltip = null, bool drawLabel = true)
        {
            bool flag = rect.height > 70f;
            if (flag)
            {
                float num = (rect.height - 70f) / 2f;
                rect.height = 70f;
                rect.y += num;
            }
            Rect rect2 = rectForTooltip ?? rect;
            if (Mouse.IsOver(rect2))
            {
                Widgets.DrawHighlight(rect2);
            }
            if (doTooltip && Mouse.IsOver(rect2))
            {
                TooltipHandler.TipRegion(rect2, new TipSignal(() => GetTipString(), rect2.GetHashCode()));
            }
            float num2 = 14f;
            float num3 = num2 + 15f;
            bool flag3 = rect.height < 50f;
            if (flag3)
            {
                num2 *= Mathf.InverseLerp(0f, 50f, rect.height);
            }
            Text.Font = ((rect.height <= 55f) ? GameFont.Tiny : GameFont.Small);
            Text.Anchor = TextAnchor.LowerLeft;
            Rect _rect2 = new Rect(rect.x + num3 + rect.width * 0.1f, rect.y, rect.width - num3 - rect.width * 0.1f, rect.height / 2f);
            Widgets.Label(_rect2, base.LabelCap);
            Text.Anchor = TextAnchor.UpperLeft;
            Rect rect3 = new Rect(rect.x, rect.y + rect.height / 2f, rect.width, rect.height / 2f);
            rect3 = new Rect(rect3.x + num3, rect3.y, rect3.width - num3 * 2f, rect3.height - num2);
            GUI.color = Hud.TMResourcePalette.Mana;
            Widgets.FillableBar(rect3, base.CurLevelPercentage);
            GUI.color = Color.white;
            var manaBd = Hud.TMUpkeepBreakdown.BuildMana(this.pawn);
            Hud.TMUpkeepBreakdown.DrawReservedCapOverlay(rect3, manaBd.ReservedCapFraction);
            bool flag4 = this.threshPercents != null;
            if (flag4)
            {
                for (int i = 0; i < this.threshPercents.Count; i++)
                {
                    this.DrawBarThreshold(rect3, this.threshPercents[i]);
                }
            }
            float curInstantLevelPercentage = Mathf.Clamp(this.CurLevel / this.MaxLevel, 0f, 1f); // base.CurInstantLevelPercentage;
            bool flag5 = curInstantLevelPercentage >= 0f;
            if (flag5)
            {
                base.DrawBarInstantMarkerAt(rect3, curInstantLevelPercentage);
            }
            bool flag6 = !this.def.tutorHighlightTag.NullOrEmpty();
            if (flag6)
            {
                UIHighlighter.HighlightOpportunity(rect, this.def.tutorHighlightTag);
            }
            Text.Font = GameFont.Small;            
        }

        private void DrawBarThreshold(Rect barRect, float threshPct)
        {
            float num = (float)((barRect.width <= 60f) ? 1 : 2);
            Rect position = new Rect(barRect.x + barRect.width * threshPct - (num - 1f), barRect.y + barRect.height / 2f, num, barRect.height / 2f);
            bool flag = threshPct < base.CurLevelPercentage;
            Texture2D image;
            if (flag)
            {
                image = BaseContent.BlackTex;
                GUI.color = new Color(1f, 1f, 1f, 0.9f);
            }
            else
            {
                image = BaseContent.GreyTex;
                GUI.color = new Color(1f, 1f, 1f, 0.5f);
            }
            GUI.DrawTexture(position, image);
            GUI.color = Color.white;            
        }
    }
}
