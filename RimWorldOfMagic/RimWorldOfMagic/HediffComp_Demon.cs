using RimWorld;
using System.Collections.Generic;
using System.Linq;
using Verse;
using UnityEngine;

namespace TorannMagic
{
    [StaticConstructorOnStartup]
    class HediffComp_Demon : HediffComp
    {
        private int ticksUntilDestruction = 6660;

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look<int>(ref this.ticksUntilDestruction, "ticksUntilDestruction", 6660, false);
        }

        public string labelCap
        {
            get
            {
                return base.Def.LabelCap;
            }
        }

        public string label
        {
            get
            {
                return base.Def.label;
            }
        }


        private void Initialize()
        {
            bool spawned = base.Pawn.Spawned;
            if (spawned)
            {

            }
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            bool flag = base.Pawn.DestroyedOrNull();
            this.ticksUntilDestruction--;
            if (!flag)
            {
                if (base.Pawn.Spawned && !base.Pawn.Dead && !base.Pawn.Downed)
                {
                    int tick = Find.TickManager.TicksGame;
                    if (tick % 6 == 0)
                    {
                        DrawEffects();
                    }
                    if (tick % 20 == 0)
                    {
                        Hediff hd = this.Pawn.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_NightshadeToxinHD);
                        if (hd != null)
                        {
                            hd.Severity -= .04f;
                        }
                        if (this.Pawn.Map.weatherManager != null && this.Pawn.Map.weatherManager.RainRate > 0.2f && !this.Pawn.Position.Roofed(this.Pawn.Map))
                        {
                            severityAdjustment -= 0.008f;
                        }
                    }
                    if (tick % 300 == 0)
                    {
                        int injuryCount = 0;
                        var hediffs = this.Pawn.health.hediffSet.hediffs;
                        for (int i = 0; i < hediffs.Count; i++)
                        {
                            if (hediffs[i] is Hediff_Injury) injuryCount++;
                        }
                        if (injuryCount > 25 && this.parent.Severity < 1f)
                        {
                            this.parent.Severity = 1.25f;
                        }
                        else if (injuryCount > 50 && this.parent.Severity < 2f)
                        {
                            this.parent.Severity = 2.25f;
                        }
                    }
                    if (ticksUntilDestruction <= 0)
                    {
                        this.Pawn.Map.weatherManager.eventHandler.AddEvent(new TM_WeatherEvent_MeshFlash(base.Pawn.Map, base.Pawn.Position, TM_MatPool.redLightning));
                        base.Pawn.Destroy();
                    }
                }
            }
        }

        public void DrawEffects()
        {
            Vector3 headOffset = this.Pawn.DrawPos;
            float sizeOffset = this.Pawn.RaceProps.lifeStageAges.FirstOrDefault().def.bodySizeFactor;
            if (this.Pawn.Rotation == Rot4.East)
            {
                headOffset.z += .65f * sizeOffset;
                headOffset.x += .4f * sizeOffset;
                float throwAngle = Rand.Range(-5, -20);
                TM_MoteMaker.ThrowGenericMote(TorannMagicDefOf.Mote_Demon_Flame, headOffset, this.Pawn.Map, Rand.Range(.5f, .8f) * sizeOffset, Rand.Range(.12f, .18f), .01f, Rand.Range(.1f, .15f), 0, Rand.Range(2.4f, 2.8f) * sizeOffset, throwAngle, Rand.Range(0, 360));
            }
            else if (this.Pawn.Rotation == Rot4.West)
            {

                headOffset.z += .65f * sizeOffset;
                headOffset.x += -.4f * sizeOffset;
                float throwAngle = Rand.Range(5, 20);
                TM_MoteMaker.ThrowGenericMote(TorannMagicDefOf.Mote_Demon_Flame, headOffset, this.Pawn.Map, Rand.Range(.5f, .8f) * sizeOffset, Rand.Range(.12f, .18f), .01f, Rand.Range(.1f, .15f), 0, Rand.Range(2.4f, 2.8f) * sizeOffset, throwAngle, Rand.Range(0, 360));
            }
            else if (this.Pawn.Rotation == Rot4.South)
            {
                headOffset.z += .75f * sizeOffset;
                TM_MoteMaker.ThrowGenericMote(TorannMagicDefOf.Mote_Demon_Flame, headOffset, this.Pawn.Map, Rand.Range(.5f, .8f) * sizeOffset, Rand.Range(.12f, .18f), .01f, Rand.Range(.1f, .15f), 0, Rand.Range(2.4f, 2.8f) * sizeOffset, Rand.Range(-30, 30), Rand.Range(0, 360));
            }
            else
            {
                headOffset.z += .75f * sizeOffset;
                TM_MoteMaker.ThrowGenericMote(TorannMagicDefOf.Mote_Demon_Flame, headOffset, this.Pawn.Map, Rand.Range(.5f, .8f) * sizeOffset, Rand.Range(.12f, .18f), .01f, Rand.Range(.1f, .15f), 0, Rand.Range(2.4f, 2.8f) * sizeOffset, Rand.Range(-30, 30), Rand.Range(0, 360));
            }
        }

    }
}
