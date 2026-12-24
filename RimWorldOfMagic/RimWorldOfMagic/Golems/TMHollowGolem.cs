using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;
using Verse.AI;
using TorannMagic.TMDefs;

namespace TorannMagic.Golems
{
    public class TMHollowGolem : TMPawnGolem
    {


        public TMHollowGolem()
        {

        }

        public override Vector3 EyeVector
        {
            get
            {
                Vector3 startVec = this.DrawPos;
                if(this.Rotation == Rot4.East)
                {
                    startVec.x += .1f;
                }
                else if(this.Rotation == Rot4.West)
                {
                    startVec.x -= .1f;
                }
                startVec.z += .13f;
                return startVec;
            }
        }

        public Vector3 MoteDrawPos
        {
            get
            {
                Vector3 drawPos = this.DrawPos;
                drawPos.z -= .54f;
                if (this.Rotation == Rot4.East)
                {
                    drawPos.x += Rand.Range(-.2f, 0f);
                }
                else if(this.Rotation == Rot4.West)
                {
                    drawPos.x += Rand.Range(0f, .2f);
                }
                return drawPos;
            }
        }

        public bool shouldDrawHoverMote = true;
        public bool hasSlipStreamUpgrade = false;
        public bool hasDeathCloakUpgrade = false;
        public bool doomFieldHediffEnabled = true;
        public bool deathFieldHediffEnabled = true;
        public override void PostGolemActivate()
        {
            foreach(TM_GolemUpgrade gu in Golem.Upgrades)
            {
                if(gu.golemUpgradeDef.defName == "TM_Golem_HollowCloak" && gu.currentLevel > 0)
                {
                    shouldDrawHoverMote = false;
                }
                if(gu.golemUpgradeDef.defName == "TM_Golem_HollowPGIce" && gu.currentLevel > 0)
                {
                    hasSlipStreamUpgrade = gu.enabled;
                }
                if(gu.golemUpgradeDef.defName == "TM_Golem_HollowPGDeath" && gu.currentLevel > 0)
                {
                    hasDeathCloakUpgrade = gu.enabled;
                }
                if (gu.golemUpgradeDef.defName == "TM_Golem_HollowPGDoom" && gu.currentLevel > 0)
                {
                    doomFieldHediffEnabled = gu.enabled;
                }
                if (gu.golemUpgradeDef.defName == "TM_Golem_HollowFGDeath" && gu.currentLevel > 0)
                {
                    deathFieldHediffEnabled = gu.enabled;
                }
            }
        }

        protected override void Tick()
        {
            base.Tick();
            if(shouldDrawHoverMote && this.Map != null)
            {
                if (Find.TickManager.TicksGame % 4 == 0 && (this.Rotation == Rot4.West || this.Rotation == Rot4.East) && this.Map.flecks != null)
                {
                    Vector3 basePos = MoteDrawPos;
                    FleckCreationData f1 = FleckMaker.GetDataStatic(basePos, this.Map, FleckDefOf.Smoke, Rand.Range(0.38f, 0.72f));
                    f1.rotationRate = Rand.Range(-40, 40);
                    f1.velocityAngle = Rand.Range(150, 180);
                    f1.velocitySpeed = Rand.Range(0.2f, 0.3f);
                    f1.rotation = Rand.Range(0, 360);
                    f1.solidTimeOverride = Rand.Range(0.1f, 0.2f);
                    f1.instanceColor = new Color(0.08f, 0.08f, 0.11f, 0.75f);
                    this.Map.flecks.CreateFleck(f1);

                    FleckCreationData f2 = f1;
                    f2.spawnPosition = MoteDrawPos;
                    f2.scale = Rand.Range(0.38f, 0.72f);
                    f2.rotationRate = Rand.Range(-40, 40);
                    f2.velocityAngle = Rand.Range(180, 210);
                    f2.velocitySpeed = Rand.Range(0.2f, 0.3f);
                    f2.rotation = Rand.Range(0, 360);
                    f2.solidTimeOverride = Rand.Range(0.1f, 0.2f);
                    this.Map.flecks.CreateFleck(f2);
                }
            }
            if (this.IsHashIntervalTick(360))
            {
                if (hasDeathCloakUpgrade && this.Golem.Energy.CurEnergyPercent > this.Golem.minEnergyPctForAbilities)
                {
                    bool reduceEnergy = false;
                    var cache = this.Map?.attackTargetsCache;
                    if (cache != null && this.Faction != null)
                    {
                        HashSet<Verse.AI.IAttackTarget> targets = cache.TargetsHostileToFaction(this.Faction);
                        if (targets != null)
                        {
                            foreach (Verse.AI.IAttackTarget target in targets)
                            {
                                Pawn p = target?.Thing as Pawn;
                                if (p != null && !p.Dead && !p.Downed && p.HostileTo(this.Faction) && (p.Position - this.Position).LengthHorizontalSquared <= 100)
                                {
                                    HealthUtility.AdjustSeverity(p, TorannMagicDefOf.TM_DeathMarkCurse, Rand.Range(1f, 2f));
                                    TM_MoteMaker.ThrowDiseaseMote(p.DrawPos, p.Map, 1f, .5f, .2f, .4f);
                                    reduceEnergy = true;
                                }
                            }
                        }
                    }
                    else if (this.Map != null)
                    {
                        IReadOnlyList<Pawn> allPawns = this.Map.mapPawns.AllPawnsSpawned;
                        for (int i = 0; i < allPawns.Count; i++)
                        {
                            Pawn p = allPawns[i];
                            if (!p.Dead && !p.Downed && p.HostileTo(this.Faction) && (p.Position - this.Position).LengthHorizontalSquared <= 100)
                            {
                                HealthUtility.AdjustSeverity(p, TorannMagicDefOf.TM_DeathMarkCurse, Rand.Range(1f, 2f));
                                TM_MoteMaker.ThrowDiseaseMote(p.DrawPos, p.Map, 1f, .5f, .2f, .4f);
                                reduceEnergy = true;
                            }
                        }
                    }
                    if (reduceEnergy)
                    {
                        this.Golem.Energy.SubtractEnergy(10);
                    }
                }
            }
        }

        public override void DrawGolemTick()
        {
            if(Find.TickManager.TicksGame % 7 == 0)
            {
                TM_MoteMaker.ThrowGenericMote(TorannMagicDefOf.Mote_Casting, this.DrawPos, this.Map, 2.2f, TorannMagicDefOf.Mote_Casting.mote.solidTime, TorannMagicDefOf.Mote_Casting.mote.fadeInTime,
                        TorannMagicDefOf.Mote_Casting.mote.fadeOutTime, Rand.Range(-50, 50),0, 0, Rand.Range(0, 360));
            }
        }

        [StaticConstructorOnStartup]
        private static class HollowLifeStageMaterials
        {
            internal static readonly Material South = MaterialPool.MatFrom("Golems/Hollow/Hollow_LS_south", ShaderDatabase.Transparent, Color.white);
            internal static readonly Material West = MaterialPool.MatFrom("Golems/Hollow/Hollow_LS_west", ShaderDatabase.Transparent, Color.white);
            internal static readonly Material East = MaterialPool.MatFrom("Golems/Hollow/Hollow_LS_east", ShaderDatabase.Transparent, Color.white);
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            base.DrawAt(drawLoc, flip);

            var lifeStages = this.RaceProps.lifeStageAges;
            if(this.Rotation != Rot4.North && lifeStages != null && lifeStages.Count > 0 && lifeStages[0].def == TorannMagicDefOf.TM_HollowGolemLS)
            {
                Material mat;
                if (this.Rotation == Rot4.West)
                {
                    mat = HollowLifeStageMaterials.West;
                }
                else if (this.Rotation == Rot4.East)
                {
                    mat = HollowLifeStageMaterials.East;
                }
                else
                {
                    mat = HollowLifeStageMaterials.South;
                }

                Vector3 vector = this.DrawPos;
                vector.y = Altitudes.AltitudeFor(AltitudeLayer.Pawn);
                vector += new Vector3(0, -.11f, 0);

                Vector2 drawSize = TorannMagicDefOf.TM_HollowGolemK.lifeStages[0].bodyGraphicData.drawSize;
                Vector3 s = new Vector3(drawSize.x, this.DrawPos.y, drawSize.y);
                Matrix4x4 matrix = default(Matrix4x4);
                Quaternion q = Quaternion.AngleAxis(0, Vector3.up);

                matrix.SetTRS(vector, q, s);
                Graphics.DrawMesh(MeshPool.plane10, matrix, mat, 0);
            }
        }

        
        public override void PreApplyDamage(ref DamageInfo dinfo, out bool absorbed)
        {
            if(hasSlipStreamUpgrade && Rand.Chance(this.Golem.Energy.CurEnergyPercent) && dinfo.Instigator != null)
            {                
                absorbed = true;
                this.Golem.Energy.SubtractEnergy(5);
                Vector3 dir = TM_Calc.GetVector(dinfo.Instigator.DrawPos, this.DrawPos);
                Vector3 rndPos = this.DrawPos;
                rndPos.x += Rand.Range(-.2f, .2f);
                rndPos.z += Rand.Range(-.2f, .2f);
                TM_MoteMaker.ThrowGenericMote(TorannMagicDefOf.Mote_Ice, rndPos, this.Map, Rand.Range(.2f, .3f), 0.3f, Rand.Range(.1f, .2f), Rand.Range(.2f, .5f), Rand.Range(-300, 300), Rand.Range(1.2f, 2f), (Quaternion.AngleAxis(-90, Vector3.up) * dir).ToAngleFlat(), Rand.Range(0, 360));
                TM_MoteMaker.ThrowGenericMote(TorannMagicDefOf.Mote_Ice, rndPos, this.Map, Rand.Range(.1f, .2f), 0.3f, Rand.Range(.1f, .2f), Rand.Range(.2f, .5f), Rand.Range(-300, 300), Rand.Range(.8f, 1.2f), (Quaternion.AngleAxis(-90, Vector3.up) * dir).ToAngleFlat(), Rand.Range(0, 360));
                TM_MoteMaker.ThrowGenericMote(TorannMagicDefOf.Mote_Ice, rndPos, this.Map, Rand.Range(.1f, .2f), 0.3f, Rand.Range(.1f, .2f), Rand.Range(.2f, .5f), Rand.Range(-300, 300), Rand.Range(.8f, 1.2f), (Quaternion.AngleAxis(-90, Vector3.up) * dir).ToAngleFlat(), Rand.Range(0, 360));
                TM_MoteMaker.ThrowGenericFleck(FleckDefOf.LightningGlow, rndPos, this.Map, dinfo.Amount / 6f, .2f, .1f, .3f, 0, 0, 0, Rand.Range(0, 360));
                TM_MoteMaker.ThrowGenericMote(TorannMagicDefOf.Mote_Shadow, rndPos, this.Map, Rand.Range(.1f, .3f), 0.3f, Rand.Range(.1f, .2f), Rand.Range(.2f, .5f), Rand.Range(-300, 300), Rand.Range(.6f, 1f), (Quaternion.AngleAxis(-90, Vector3.up) * dir).ToAngleFlat(), Rand.Range(0, 360));
            }
            base.PreApplyDamage(ref dinfo, out absorbed);
        }
    }
}
