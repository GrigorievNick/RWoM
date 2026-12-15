using RimWorld;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace TorannMagic
{
    [StaticConstructorOnStartup]
    public class HediffComp_Shield : HediffComp
    {
        private static readonly Color shieldColor = new Color(160f, 160f, 160f);
        private static readonly Material shieldNS = MaterialPool.MatFrom("Other/angelwings3", ShaderDatabase.Transparent, HediffComp_Shield.shieldColor);
        private static readonly Material shieldE = MaterialPool.MatFrom("Other/angelwings_east", ShaderDatabase.Transparent, HediffComp_Shield.shieldColor);
        private static readonly Material shieldW = MaterialPool.MatFrom("Other/angelwings_west", ShaderDatabase.Transparent, HediffComp_Shield.shieldColor);

        private int shieldFade;
        public int ShieldFade
        {
            get
            {
                return this.shieldFade;
            }
            set
            {
                this.shieldFade = value;
            }
        }

        private float sevChange;
        public float SevChange
        {
            get
            {
                return this.sevChange;
            }
            set
            {
                this.sevChange = value;
            }
        }

        private float lastSev = 0;

        private float energy;

        private bool initializing = true;

        private bool broken = false;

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

        private float EnergyLossPerTick  
        {
            get
            {
                return 0.000166667f;
            }
        }

        public float Energy
        {
            get
            {
                return this.energy;
            }
        }

        private void Initialize()
        {
            bool spawned = base.Pawn.Spawned;
            if (spawned)
            {
                SoundDefOf.EnergyShield_Reset.PlayOneShot(new TargetInfo(base.Pawn.Position, base.Pawn.Map, false));
                FleckMaker.ThrowLightningGlow(base.Pawn.TrueCenter(), base.Pawn.Map, 3f);
            }
            this.energy = 0.5f; //lasts for x * 600 ticks; 3000ticks = 50s
        }

        public override void CompPostTick(ref float severityAdjustment) 
        {
            base.CompPostTick(ref severityAdjustment);
            bool flag = base.Pawn != null;
            if (flag)
            {
                if (initializing)
                {
                    initializing = false;
                    this.Initialize();
                }
                if (ShieldFade > 0)
                {
                    DrawShieldFade(base.Pawn, ShieldFade);
                    ShieldFade--;
                }
                ResolveSeverityChange();
                if (SevChange > 0.005f)
                {
                    ShieldFade += (int)(1000 * SevChange);
                }
                this.energy -= this.EnergyLossPerTick;
                bool flag5 = this.energy <= 0;
                if (flag5)
                {
                    severityAdjustment = -10f;
                    this.Break();
                }

            }
        }

        private void ResolveSeverityChange()
        {
            if (this.parent != null)
            {
                SevChange = lastSev - this.parent.Severity;
                lastSev = this.parent.Severity;
            }
        }


        private void DrawShieldFade(Pawn shieldedPawn, int magnitude)
        {
            bool flag = !shieldedPawn.Dead && !shieldedPawn.Downed;
            if (flag)
            {
                float num = Mathf.Lerp(1.2f, 1.55f, magnitude);
                Vector3 vector = shieldedPawn.Drawer.DrawPos;
                if (Visuals.TM_GpuSkillVfxDirector.TryDrawImmediateShieldDome(
                    vector,
                    Mathf.Lerp(1.55f, 1.95f, magnitude),
                    new Color(0.32f, 0.78f, 1.00f),
                    new Color(0.76f, 0.95f, 1.00f),
                    alpha: 0.72f))
                {
                    return;
                }
                vector.y = Altitudes.AltitudeFor(AltitudeLayer.MoteOverhead);
                float angle = (float)Rand.Range(0, 360);
                Vector3 s = new Vector3(3f, 3f, 3f);
                Matrix4x4 matrix = default(Matrix4x4);
                matrix.SetTRS(vector, Quaternion.AngleAxis(0f, Vector3.up), s);
                if (shieldedPawn.Rotation == Rot4.South || shieldedPawn.Rotation == Rot4.North )
                {
                    Graphics.DrawMesh(MeshPool.plane10, matrix, HediffComp_Shield.shieldNS, 0);
                }
                if (shieldedPawn.Rotation == Rot4.East)
                {
                    Graphics.DrawMesh(MeshPool.plane10, matrix, HediffComp_Shield.shieldE, 0);
                }
                if (shieldedPawn.Rotation == Rot4.West)
                {
                    Graphics.DrawMesh(MeshPool.plane10, matrix, HediffComp_Shield.shieldW, 0);
                }
            }
        }

        private void Break()
        {
            if (!broken && base.Pawn.Map != null)
            {
                TorannMagicDefOf.EnergyShield_Broken.PlayOneShot(new TargetInfo(base.Pawn.Position, base.Pawn.Map, false));
                FleckMaker.Static(base.Pawn.TrueCenter(), base.Pawn.Map, FleckDefOf.ExplosionFlash, 12f);
                for (int i = 0; i < 6; i++)
                {
                    Vector3 loc = base.Pawn.TrueCenter() + Vector3Utility.HorizontalVectorFromAngle((float)Rand.Range(0, 360)) * Rand.Range(0.3f, 0.6f);
                    FleckMaker.ThrowDustPuff(loc, base.Pawn.Map, Rand.Range(0.8f, 1.2f));
                }
                this.energy = 0f;
                broken = true;
            }
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look<float>(ref this.energy, "energy", 0f, false);
            // Old saves already contain the remaining timer. Only a new shield
            // saved before its first tick should initialize after loading.
            Scribe_Values.Look(ref initializing, "TM_shieldInitializing", false, true);
        }
    }
}
