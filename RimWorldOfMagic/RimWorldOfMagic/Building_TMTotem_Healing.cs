using Verse;
using UnityEngine;
using RimWorld;
using System.Collections.Generic;
using System;
using System.Linq;
using System.Threading;

namespace TorannMagic
{
    [StaticConstructorOnStartup]
    public class Building_TMTotem_Healing : Building
    {

        private int nextSearch = 0;
        private float range => 20 + 3 * Mathf.Clamp(pwrVal, 0, 5);
        private bool initialized = false;
        public int pwrVal = 0;
        public int verVal = 0;
        public float arcanePwr = 1f;
        Pawn target = null;
        public Pawn trialCaster;
        public string trialAbilityId;
        internal MagicPower trialOwner;

        protected override void Tick()
        {
            if(!initialized)
            {
                this.nextSearch = Find.TickManager.TicksGame + Rand.Range(30, 40);
                initialized = true;
            }
            else if(Find.TickManager.TicksGame >= this.nextSearch)
            {
                this.nextSearch = Find.TickManager.TicksGame + Rand.Range(60, 70);

                target = TM_Calc.FindNearbyInjuredPawn(this.Position, this.Map, this.Faction, (int)range, 0f, true);
                if (target != null)
                {
                    var trial = ClassProgression.ShamanTrials.CaptureHealing(this, target);
                    TM_Action.DoAction_HealPawn(null, target, 1, Rand.Range(1f, 3f) * arcanePwr * (1f + (.12f * Mathf.Clamp(pwrVal, 0, 5))));
                    ClassProgression.ShamanTrials.CompleteHealing(trial);
                    Vector3 totemPos = this.DrawPos;
                    totemPos.z += 1.3f;
                    TM_MoteMaker.ThrowGenericMote(TorannMagicDefOf.Mote_Healing_Small, totemPos, this.Map, 1.5f, .6f, .1f, 1f, 0, 0, 0, 0);
                    Visuals.TM_GpuSkillVfxDirector.SpawnBeam(
                        this.Map, this.DrawPos, target.DrawPos, 0.42f, 0.44f, Visuals.TM_VisualSchool.Nature, 1,
                        new Color(0.26f, 0.94f, 0.56f), new Color(0.88f, 1.00f, 0.58f),
                        trackStart: this, trackEnd: target, soulTether: true);
                    Visuals.TM_GpuSkillVfxDirector.SpawnPlume(
                        this.Map, target.DrawPos, 1.15f, 0.78f, Visuals.TM_VisualSchool.Nature,
                        new Color(0.26f, 0.94f, 0.56f), new Color(0.88f, 1.00f, 0.58f),
                        alphaScale: 0.92f, impactMode: Visuals.TM_GpuImpactMode.RadiantLotusBloom, symmetry: 6f, twist: 1.0f);
                    for (int i = 0; i < 2; i++)
                    {
                        Vector3 pos = target.DrawPos;
                        pos.x += Rand.Range(-.3f, .3f);
                        pos.z += Rand.Range(-.25f, .5f);
                        TM_MoteMaker.ThrowGenericMote(TorannMagicDefOf.Mote_Healing_Small, pos, this.Map, (.2f * (1f + (i*.5f))), Rand.Range(.05f, .15f), Rand.Range(.05f, .25f), Rand.Range(.1f, .3f), 0, 0, 0, 0);
                    }                    
                }                               
            }
            base.Tick();
        }

        public override void ExposeData()
        {
            Scribe_Values.Look<int>(ref this.pwrVal, "pwrVal", 0, false);
            Scribe_Values.Look<int>(ref this.verVal, "verVal", 0, false);
            Scribe_Values.Look<float>(ref this.arcanePwr, "arcanePwr", 1f, false);
            base.ExposeData();
            Scribe_Values.Look(ref nextSearch,"TM_totemNextPulse");
            Scribe_Values.Look(ref initialized,"TM_totemPulseStarted");
            Scribe_References.Look(ref trialCaster, "rwomShamanTrialCaster");
            Scribe_Values.Look(ref trialAbilityId, "rwomShamanTrialAbility");
        }
    }
}
