using Verse;
using UnityEngine;

namespace TorannMagic
{
    public class Building_TMBarrier : Building
    {

        internal float strength = 1f;
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref strength, "finiteBarrierStrength", 1f);
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            //LessonAutoActivator.TeachOpportunity(ConceptDef.Named("TM_Portals"), OpportunityType.GoodToKnow);
        }

        //protected override void Tick()
        //{
        //    if(!initialized)
        //    {
        //        initialized = true;
        //    }
        //    if(Find.TickManager.TicksGame % 4 == 0)
        //    {
        //        TM_MoteMaker.ThrowBarrierMote(this.DrawPos, this.Map, .7f);
        //    }
        //    base.Tick();
        //}

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            base.DrawAt(drawLoc, flip);

            Vector3 vector = base.DrawPos;
            if (Visuals.TM_GpuSkillVfxDirector.TryDrawImmediateShieldDome(
                vector,
                1.65f,
                new Color(0.56f, 0.38f, 1.00f),
                new Color(0.86f, 0.74f, 1.00f),
                alpha: 0.75f))
            {
                return;
            }
            float size = Rand.Range(1.60f, 1.70f);
            vector.y = Altitudes.AltitudeFor(AltitudeLayer.MoteOverhead);
            Vector3 s = new Vector3(size,size, size);
            Matrix4x4 matrix = default(Matrix4x4);
            float angle = Rand.Range(0, 360);
            matrix.SetTRS(vector, Quaternion.AngleAxis(angle, Vector3.up), s);
            Graphics.DrawMesh(MeshPool.plane10, matrix, TM_MatPool.barrier_Mote_Mat, 0);            
        }
    }
}
