using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using AbilityUser;
using Verse;
using UnityEngine;
using HarmonyLib;

namespace TorannMagic
{
    [StaticConstructorOnStartup]
    public class HediffComp_Undead : HediffComp
    {
        private bool necroValid = true;
        private int lichStrike = 0;
        private bool initialized = false;
        private bool collapsingForDeadOwner;

        // Hidden internal mana buffer with two-stage hysteresis:
        //   1) Buffer hysteresis (100% -> 50% silent coast, then 50% -> 100% active recharge)
        //   2) Ambient starvation hysteresis (< 50% cuts off air draw & latches Necromancer fallback;
        //      >= 58% recovery deadband unlatches so 49%..55% diffusion trickles never chatter on/off).
        public const float BufferCapacityPerUnitWeight = 0.012f; // 2-weight humanoid = 0.024 internal (2.4 MP; ~83s coast)
        public const float BufferLowTriggerPct = 0.50f;
        public const float BufferFullTargetPct = 1.00f;
        public const float AmbientAetherMinThreshold = 0.50f;
        public const float AmbientAetherResumeThreshold = 0.58f;
        public const float AmbientClusterDrawFloor = 0.47f;

        public float internalManaBufferPct = BufferLowTriggerPct;
        public bool rechargingAmbientBuffer = true;
        public bool ambientStarvedFallback = false;

        public override void CompPostPostAdd(DamageInfo? dinfo)
        {
            base.CompPostPostAdd(dinfo);
            if (parent?.pawn != null)
                UndeadInternalManaBuffer.NotifyCompAttached(parent.pawn, this);
            FleshDevelopment.FleshRepository.Ensure(Pawn);
        }

        public override void CompPostTickInterval(ref float severityAdjustment, int delta)
        {
            base.CompPostTickInterval(ref severityAdjustment, delta);
            if (CollapseForDeadOwner()) return;
            FleshDevelopment.FleshActions.Tick(Pawn);
        }

        private bool CollapseForDeadOwner()
        {
            var pawn = Pawn;
            if (pawn == null || pawn.Dead || collapsingForDeadOwner) return true;
            // A reference can be unresolved while loading/raising: keep the existing
            // maintenance grace for that case. A confirmed death needs no grace.
            if (linkedPawn == null || !linkedPawn.Dead
                || pawn.def == TorannMagicDefOf.TM_SkeletonR
                || pawn.def == TorannMagicDefOf.TM_GiantSkeletonR) return false;
            collapsingForDeadOwner = true;
            try { pawn.Kill(null, null); }
            finally { collapsingForDeadOwner = false; }
            return true;
        }

        public Pawn linkedPawn = null;
        public override void Notify_Spawned()
        {
            base.Notify_Spawned();
            if (parent?.pawn != null)
                UndeadInternalManaBuffer.NotifyCompAttached(parent.pawn, this);
            ClassProgression.NecromancerControlTrial.ServantLifecycle(linkedPawn, Pawn, false);
        }
        public override void CompPostPostRemoved()
        {
            base.CompPostPostRemoved();
            if (parent?.pawn != null)
                UndeadInternalManaBuffer.NotifyCompRemoved(parent.pawn);
            ClassProgression.NecromancerControlTrial.ServantLifecycle(linkedPawn, Pawn, true);
        }
        public override void Notify_PawnDied(DamageInfo? dinfo, Hediff culprit = null)
        {
            base.Notify_PawnDied(dinfo, culprit);
            ClassProgression.NecromancerControlTrial.ServantLifecycle(linkedPawn, Pawn, true);
        }
        private static readonly string[] nonStandardNeedsToAutoFulfill = new[] {
            "Mood",
            "Suppression",
            "Bladder", //Dubs Bad Hygiene
            "Hygiene", //Dubs Bad Hygiene
            "DBHThirst" //Dubs Bad Hygiene
        };

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_References.Look<Pawn>(ref linkedPawn, "linkedPawn", false);
            Scribe_Values.Look(ref internalManaBufferPct, "TM_undeadManaBufferPct", BufferLowTriggerPct);
            Scribe_Values.Look(ref rechargingAmbientBuffer, "TM_undeadRechargingBuffer", true);
            Scribe_Values.Look(ref ambientStarvedFallback, "TM_undeadAmbientStarvedFallback", false);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (float.IsNaN(internalManaBufferPct))
                    internalManaBufferPct = BufferLowTriggerPct;
                internalManaBufferPct = Mathf.Clamp01(internalManaBufferPct);
                Pawn ownerPawn = parent?.pawn;
                if (ownerPawn != null)
                    UndeadInternalManaBuffer.NotifyCompAttached(ownerPawn, this);
            }
        }

        public override string CompLabelInBracketsExtra => linkedPawn != null ? linkedPawn.LabelShort + base.CompLabelInBracketsExtra : base.CompLabelInBracketsExtra;

        public string labelCap
        {
            get
            {
                if (this.linkedPawn != null)
                {
                    return base.Def.LabelCap + "(" + this.linkedPawn.LabelShort + ")";
                }
                return base.Def.LabelCap;
            }
        }

        public string label
        {
            get
            {
                if (this.linkedPawn != null)
                {
                    return base.Def.label + "(" + this.linkedPawn.LabelShort + ")";
                }
                return base.Def.label;
            }
        }

        private void Initialize()
        {
            bool spawned = base.Pawn.Spawned;
            if(this.Pawn.IsSlave)
            {
                ApparelPolicy savedOutfit = this.Pawn.outfits?.CurrentApparelPolicy;
                this.Pawn.guest.SetGuestStatus(null);
                if (savedOutfit != null && this.Pawn.outfits != null && this.Pawn.outfits.CurrentApparelPolicy != savedOutfit)
                {
                    this.Pawn.outfits.CurrentApparelPolicy = savedOutfit;
                }
            }
            if (spawned)
            {
                //FleckMaker.ThrowLightningGlow(base.Pawn.TrueCenter(), base.Pawn.Map, 3f);
            }            
        }

        private void UpdateHediff()
        {
            if(this.linkedPawn != null)
            {
                CompAbilityUserMagic comp = linkedPawn.GetCompAbilityUserMagic();
                try
                {
                    if (comp != null)
                    {
                        //int ver = TM_Calc.GetMagicSkillLevel(linkedPawn, comp.MagicData.MagicPowerSkill_RaiseUndead, "TM_RaiseUndead", "_ver");
                        int ver = TM_Calc.GetSkillVersatilityLevel(linkedPawn, TorannMagicDefOf.TM_RaiseUndead, false);
                        if (this.parent.Severity != ver + .5f)
                        {
                            this.parent.Severity = .5f + ver;
                        }
                        if(this.Pawn.IsPrisoner || this.Pawn.Faction != linkedPawn.Faction)
                        {
                            base.Pawn.Kill(null, null);
                        }
                    }
                }
                catch
                {
                    base.Pawn.Kill(null, null);
                }

            }
        }

        private static int cachedHypoxiaDefCount = -1;
        private static HediffDef cachedSpaceHypoxiaDef;

        private static HediffDef SpaceHypoxiaDef()
        {
            int count = DefDatabase<HediffDef>.DefCount;
            if (count != cachedHypoxiaDefCount)
            {
                cachedHypoxiaDefCount = count;
                cachedSpaceHypoxiaDef = DefDatabase<HediffDef>.GetNamedSilentFail("SpaceHypoxia");
            }
            return cachedSpaceHypoxiaDef;
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            if (CollapseForDeadOwner()) return;
            FleshDevelopment.FleshActions.Tick(Pawn);
            bool flag = base.Pawn != null;
            if (flag)
            {
                if (!initialized)
                {
                    initialized = true;
                    this.Initialize();
                }
            }
            if (!Pawn.Spawned) return;
            if (Find.TickManager.TicksGame % 16 == 0)
            {
                HediffDef hypoxiaDef = SpaceHypoxiaDef();
                if (hypoxiaDef != null)
                {
                    Hediff hd = Pawn.health?.hediffSet?.GetFirstHediffOfDef(hypoxiaDef);
                    if (hd != null)
                    {
                        this.Pawn.health.RemoveHediff(hd);
                    }
                }
            }
            if (Find.TickManager.TicksGame % 6000 == 0 && linkedPawn != null)
            {
                Find.HistoryEventsManager.RecordEvent(new HistoryEvent(TorannMagicDefOf.TM_UsedMagic, linkedPawn.Named(HistoryEventArgsNames.Doer), linkedPawn.Named(HistoryEventArgsNames.Subject), linkedPawn.Named(HistoryEventArgsNames.AffectedFaction), linkedPawn.Named(HistoryEventArgsNames.Victim)), true);
                TM_Action.UpdateAnimalTraining(base.Pawn);                
            }
            bool flag4 = Find.TickManager.TicksGame % 600 == 0 && this.Pawn.def != TorannMagicDefOf.TM_SkeletonR && this.Pawn.def != TorannMagicDefOf.TM_GiantSkeletonR;
            if (flag4 && !this.Pawn.Dead)
            {                
                UpdateHediff();
                Pawn pawn = base.Pawn;
                necroValid = false;
                if (base.Pawn != null && !linkedPawn.DestroyedOrNull())
                {
                    necroValid = true;
                    lichStrike = 0;

                    if (ModsConfig.IdeologyActive && !this.Pawn.Downed && this.Pawn.guest != null && this.Pawn.IsColonist)
                    {
                        TM_Action.TryCopyIdeo(linkedPawn, this.Pawn);
                    }                    
                }
                else
                {
                    lichStrike++;
                }   
                
                if (!necroValid && !Pawn.Dead && ((pawn.IsColonist && lichStrike > 2) || (!pawn.IsColonist && lichStrike >= 1)))
                {
                    if (base.Pawn.Map != null)
                    {
                        TM_MoteMaker.ThrowScreamMote(base.Pawn.Position.ToVector3(), base.Pawn.Map, .8f, 255, 255, 255);
                    }
                    base.Pawn.Kill(null, null);
                }
                else
                {
                    List<Need> needs = base.Pawn?.needs?.AllNeeds;
                    if (needs != null && needs.Count > 0)
                    { 
                        for (int i = 0; i < needs.Count; i++)
                        {
                            if (needs[i]?.def == NeedDefOf.Food || nonStandardNeedsToAutoFulfill.Contains(needs[i]?.def?.defName))
                            {
                                needs[i].CurLevel = needs[i].MaxLevel;
                            }
                        }
                    }
                    
                    //if (base.Pawn.needs.food != null)
                    //{
                    //    base.Pawn.needs.food.CurLevel = base.Pawn.needs.food.MaxLevel;
                    //}
                    //if (base.Pawn.needs.rest != null)
                    //{
                    //    base.Pawn.needs.rest.CurLevel = base.Pawn.needs.rest.MaxLevel;
                    //}

                    //if (base.Pawn.IsColonist)
                    //{
                    //    base.Pawn.needs.beauty.CurLevel = .5f;
                    //    base.Pawn.needs.comfort.CurLevel = .5f;
                    //    base.Pawn.needs.joy.CurLevel = .5f;
                    //    base.Pawn.needs.mood.CurLevel = .5f;
                    //    base.Pawn.needs.space.CurLevel = .5f;
                    //}

                    Hediff_Injury injuryToHeal = Pawn.health.hediffSet.hediffs
                        .OfType<Hediff_Injury>()
                        .FirstOrDefault();
                    injuryToHeal?.Heal(injuryToHeal.CanHealNaturally() ? 2.0f : 1.0f);


                    foreach (Hediff hediff in pawn.health.hediffSet.GetHediffsTendable())
                    {
                        if (hediff.Bleeding && hediff is Hediff_MissingPart)
                            Traverse.Create(root: hediff).Field(name: "isFreshInt").SetValue(false);
                        else
                            TM_Action.TendWithoutNotice(hediff, 1f, 1f);
                    }

                    List<Hediff> removeHDList = new List<Hediff>();
                    removeHDList.Clear();

                    using (IEnumerator<Hediff> enumerator = pawn.health.hediffSet.hediffs.GetEnumerator())
                    {                        
                        while (enumerator.MoveNext())
                        {
                            Hediff rec = enumerator.Current;
                            if (rec.def.makesSickThought)
                            {
                                removeHDList.Add(rec);
                            }
                            else if (!rec.IsPermanent())
                            {
                                if (rec.def.defName == "Cataract"
                                    || rec.def.defName == "HearingLoss"
                                    || rec.def.defName.Contains("ToxicBuildup")
                                    || rec.def.defName == "Blindness"
                                    || rec.def.defName.Contains("Asthma")
                                    || rec.def.defName == "Abasia" 
                                    || rec.def.defName == "BloodRot"
                                    || rec.def.defName == "Scaria"
                                    || rec.def.defName == "Cirrhosis"
                                    || rec.def.defName == "ChemicalDamageModerate"
                                    || rec.def.defName == "Frail"
                                    || rec.def.defName == "BadBack"
                                    || rec.def.defName.Contains("Carcinoma")
                                    || rec.def.defName == "ChemicalDamageSevere"
                                    || rec.def.defName.Contains("Alzheimers")
                                    || rec.def.defName == "Dementia"
                                    || rec.def.defName.Contains("HeartArteryBlockage")
                                    || rec.def.defName == "CatatonicBreakdown"
                                    || rec.def.defName.Contains("Pregnant")
                                    || rec.def.defName == "DrugOverdose"
                                    || rec.def.defName == "GeneticDrugNeed"
                                    || rec.def.defName == "HeartAttack")
                                {
                                    removeHDList.Add(rec);
                                }

                            }
                        }
                    }

                    foreach (Hediff hd in removeHDList)
                    {
                        pawn.health.RemoveHediff(hd);
                    }

                    CompHatcher cp_h = this.Pawn.TryGetComp<CompHatcher>();
                    if (cp_h != null)
                    {
                        Traverse.Create(root: cp_h).Field(name: "gestateProgress").SetValue(0);
                    }
                    CompMilkable cp_m = this.Pawn.TryGetComp<CompMilkable>();
                    if (cp_m != null)
                    {
                        Traverse.Create(root: cp_m).Field(name: "fullness").SetValue(0);
                    }

                }
                
            }
            
        }
    }

    /// <summary>
    /// Manages each raised undead's hidden internal mana buffer with two-stage hysteresis:
    ///   - Above 50% buffer (while not recharging): undead silently consumes its own internal buffer
    ///     down to 50% without polling surrounding air or the Necromancer (~83s silent coast).
    ///   - At &lt;= 50% buffer: latches into active ambient recharge mode, pumping surrounding Aether
    ///     (provided local cell Aether &gt;= 50%) until the internal buffer refills to 100%, then stops
    ///     and coasts back down to 50%.
    ///   - Ambient starvation deadband (&lt; 50% cut-off, &gt;= 58% resume): once local Aether drops below 50%
    ///     (or cannot cover current interval upkeep), latches Necromancer fallback and stops touching
    ///     the Aether solver until local cell Aether recovers to &gt;= 58%, preventing 50% boundary chatter.
    /// </summary>
    public static class UndeadInternalManaBuffer
    {
        private sealed class FallbackState
        {
            public float BufferPct = HediffComp_Undead.BufferLowTriggerPct;
            public bool Recharging = true;
            public bool AmbientStarved = false;
        }

        private sealed class CompCacheBox
        {
            public HediffComp_Undead Comp;
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Pawn, FallbackState> FallbackStates =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Pawn, FallbackState>();

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Pawn, CompCacheBox> CachedComps =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Pawn, CompCacheBox>();

        public static void NotifyCompAttached(Pawn undead, HediffComp_Undead comp)
        {
            if (undead == null || comp == null) return;
            var box = CachedComps.GetOrCreateValue(undead);
            box.Comp = comp;
        }

        public static void NotifyCompRemoved(Pawn undead)
        {
            if (undead == null) return;
            if (CachedComps.TryGetValue(undead, out var box))
                box.Comp = null;
        }

        public static HediffComp_Undead TryGetComp(Pawn undead)
        {
            if (undead == null) return null;
            var hediffs = undead.health?.hediffSet?.hediffs;
            if (hediffs == null) return null;

            if (CachedComps.TryGetValue(undead, out var box) && box.Comp != null)
            {
                var c = box.Comp;
                if (c.parent != null && c.parent.pawn == undead && hediffs.Contains(c.parent))
                    return c;
                box.Comp = null;
            }

            for (int i = 0; i < hediffs.Count; i++)
            {
                if (hediffs[i] is HediffWithComps hwc && hwc.comps != null)
                {
                    for (int c = 0; c < hwc.comps.Count; c++)
                    {
                        if (hwc.comps[c] is HediffComp_Undead uComp)
                        {
                            CachedComps.GetOrCreateValue(undead).Comp = uComp;
                            return uComp;
                        }
                    }
                }
            }
            return null;
        }

        public static void GetState(Pawn undead, out float bufferPct, out bool recharging)
        {
            GetFullState(undead, out bufferPct, out recharging, out _);
        }

        public static void GetFullState(Pawn undead, out float bufferPct, out bool recharging, out bool ambientStarved)
        {
            bufferPct = HediffComp_Undead.BufferLowTriggerPct;
            recharging = true;
            ambientStarved = false;
            if (undead == null) return;

            var comp = TryGetComp(undead);
            if (comp != null)
            {
                bufferPct = Mathf.Clamp01(comp.internalManaBufferPct);
                recharging = comp.rechargingAmbientBuffer;
                ambientStarved = comp.ambientStarvedFallback;
                return;
            }

            var fb = FallbackStates.GetOrCreateValue(undead);
            bufferPct = Mathf.Clamp01(fb.BufferPct);
            recharging = fb.Recharging;
            ambientStarved = fb.AmbientStarved;
        }

        public static void SetState(Pawn undead, float bufferPct, bool recharging)
        {
            SetFullState(undead, bufferPct, recharging, ambientStarved: false);
        }

        public static void SetFullState(Pawn undead, float bufferPct, bool recharging, bool ambientStarved)
        {
            if (undead == null) return;
            float clamped = Mathf.Clamp01(bufferPct);
            var comp = TryGetComp(undead);
            if (comp != null)
            {
                comp.internalManaBufferPct = clamped;
                comp.rechargingAmbientBuffer = recharging;
                comp.ambientStarvedFallback = ambientStarved;
                return;
            }

            var fb = FallbackStates.GetOrCreateValue(undead);
            fb.BufferPct = clamped;
            fb.Recharging = recharging;
            fb.AmbientStarved = ambientStarved;
        }

        public static float GetBufferCapacityMana(float unitWeight)
            => Mathf.Max(0.004f, Mathf.Max(0.5f, unitWeight) * HediffComp_Undead.BufferCapacityPerUnitWeight);

        public static void StepUpkeep(
            Pawn undead,
            float unitWeight,
            float pawnManaNeeded,
            bool aetherEnabled,
            out float aetherCoveredMana,
            out float necroFallbackMana,
            out bool activelyPumpedAir,
            float maxAetherShare = 1f)
        {
            aetherCoveredMana = 0f;
            necroFallbackMana = 0f;
            activelyPumpedAir = false;

            if (pawnManaNeeded <= 1e-7f)
                return;

            float share = Mathf.Clamp01(maxAetherShare);
            if (!aetherEnabled || undead == null || share <= 1e-5f)
            {
                necroFallbackMana = pawnManaNeeded;
                return;
            }

            // Necromancer always bears (1 - maxAetherShare); the remaining share is drawn
            // smoothly from the undead's internal Aether buffer (50% -> 100% hysteresis).
            float mandatoryNecroMana = pawnManaNeeded * (1f - share);
            float remNeed = pawnManaNeeded - mandatoryNecroMana;
            necroFallbackMana = mandatoryNecroMana;

            GetFullState(undead, out float bufferPct, out bool recharging, out bool ambientStarved);
            float capacity = GetBufferCapacityMana(unitWeight);
            float curMana = bufferPct * capacity;
            float halfMana = HediffComp_Undead.BufferLowTriggerPct * capacity;

            // Phase 1: Coasting from 100% down to 50% without touching air or Necromancer
            if (!recharging && curMana > halfMana)
            {
                ambientStarved = false;
                float aboveHalf = curMana - halfMana;
                if (aboveHalf >= remNeed)
                {
                    curMana -= remNeed;
                    bufferPct = Mathf.Clamp01(curMana / capacity);
                    if (bufferPct <= HediffComp_Undead.BufferLowTriggerPct + 0.0005f)
                    {
                        bufferPct = HediffComp_Undead.BufferLowTriggerPct;
                        recharging = true;
                    }
                    SetFullState(undead, bufferPct, recharging, ambientStarved);
                    aetherCoveredMana = remNeed;
                    return;
                }

                // Crossed the 50% trigger mid-step: spend down to 50% and latch active recharge
                curMana = halfMana;
                bufferPct = HediffComp_Undead.BufferLowTriggerPct;
                remNeed -= aboveHalf;
                aetherCoveredMana += aboveHalf;
                recharging = true;
            }
            else if (bufferPct <= HediffComp_Undead.BufferLowTriggerPct + 0.0005f)
            {
                recharging = true;
            }

            // Phase 2: Active ambient Aether recharge (50% -> 100%) with 50%..58% starvation deadband
            float drawnMana = 0f;
            if (recharging && undead.Spawned && undead.Map != null)
            {
                var undeadFlow = AetherFlow.MapComponent_AetherFlow.For(undead.Map);
                if (undeadFlow != null && undeadFlow.TrySampleLocalCellDensityFast(undead.Position, out float localDensity))
                {
                    if (ambientStarved)
                    {
                        if (localDensity >= HediffComp_Undead.AmbientAetherResumeThreshold)
                            ambientStarved = false;
                    }
                    else if (localDensity < HediffComp_Undead.AmbientAetherMinThreshold)
                    {
                        ambientStarved = true;
                    }

                    if (!ambientStarved)
                    {
                        float missingToFull = Mathf.Max(0f, capacity - curMana);
                        float refillChunk = Mathf.Min(missingToFull, Mathf.Max(pawnManaNeeded * 4.0f, capacity * 0.125f));
                        float totalRequest = remNeed + refillChunk;
                        drawnMana = undeadFlow.ConsumeUndeadAmbientUpkeepMana(undead, totalRequest);
                        if (drawnMana > 1e-7f)
                            activelyPumpedAir = true;
                        if (drawnMana + 1e-6f < remNeed)
                            ambientStarved = true; // Cluster depleted to floor: latch Necromancer fallback cleanly
                    }
                }
            }

            float coveredCurrent = Mathf.Min(remNeed, drawnMana);
            aetherCoveredMana += coveredCurrent;
            remNeed -= coveredCurrent;

            float surplusForBuffer = Mathf.Max(0f, drawnMana - coveredCurrent);
            if (surplusForBuffer > 1e-7f)
            {
                curMana = Mathf.Min(capacity, curMana + surplusForBuffer);
                bufferPct = Mathf.Clamp01(curMana / capacity);
                if (bufferPct >= HediffComp_Undead.BufferFullTargetPct - 0.001f)
                {
                    bufferPct = HediffComp_Undead.BufferFullTargetPct;
                    recharging = false; // Reached 100%: stop pumping air and coast down to 50% again!
                    ambientStarved = false;
                }
            }

            // Phase 3: Surrounding Aether < 50% (or latched until >= 58% recovery) -> fallback to Necromancer!
            necroFallbackMana = mandatoryNecroMana + Mathf.Max(0f, remNeed);
            SetFullState(undead, bufferPct, recharging, ambientStarved);
        }
    }
}
