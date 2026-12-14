using System;
using System.Collections.Generic;
using System.Linq;
using Verse;
using Verse.AI;
using System.Diagnostics;
using UnityEngine;
using RimWorld;


namespace TorannMagic
{
    [StaticConstructorOnStartup]
    public class Building_TMArcaneCapacitor : Building
    {

        public static float effectRadius = 12f;
        private static List<IntVec3> portableCells = new List<IntVec3>();

        public override void ExposeData()
        {
            base.ExposeData();
        }

        public IEnumerable<IntVec3> PortableCells
        {
            get
            {
                return Building_TMArcaneCapacitor.PortableCellsAround(base.InteractionCell, base.Map);
            }
        }

        public bool CapacitorIsOn
        {
            get
            {
                return this.TryGetComp<CompFlickable>().SwitchIsOn;
            }
        }

        public float ArcaneEnergyCur
        {
            get
            {
                return this.TryGetComp<CompRefuelable>()?.FuelPercentOfMax ?? 0f;
            }
            set
            {
                this.TryGetComp<CompRefuelable>()?.Refuel(value);
            }
        }

        public void AddEnergy(float fuelAmount)
        {
            if (fuelAmount > 0f)
                this.TryGetComp<CompRefuelable>()?.Refuel(fuelAmount);
        }

        public void ConsumeEnergy(float fuelAmount)
        {
            if (fuelAmount > 0f)
                this.TryGetComp<CompRefuelable>()?.ConsumeFuel(fuelAmount);
        }

        public float TargetArcaneEnergyPct
        {
            get
            {
                return this.TryGetComp<CompRefuelable>().TargetFuelLevel / this.TryGetComp<CompRefuelable>().Props.fuelCapacity;
            }
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
        }

        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn myPawn)
        {
            List<FloatMenuOption> list = new List<FloatMenuOption>();
            CompAbilityUserMagic comp = myPawn.GetCompAbilityUserMagic();
            if (!myPawn.CanReach(this, PathEndMode.InteractionCell, Danger.Some, false, false, TraverseMode.ByPawn))
            {
                list.Add(new FloatMenuOption("CannotUseNoPath".Translate(), null, MenuOptionPriority.Default, null, null, 0f, null, null));
            }
            else
            {                
                if (comp != null && comp.IsMagicUser && this.CapacitorIsOn)
                {
                    list.Add(new FloatMenuOption("TM_ChargeManaStorage".Translate(
                            Mathf.RoundToInt(this.ArcaneEnergyCur * 100f)
                        ), delegate
                    {
                        Job job = new Job(TorannMagicDefOf.ChargePortal, this);
                        myPawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
                    }, MenuOptionPriority.Default, null, null, 0f, null, null));
                }
            }
            return list;
        }

        public static List<IntVec3> PortableCellsAround(IntVec3 pos, Map map)
        {
            Building_TMArcaneCapacitor.portableCells.Clear();
            if (!pos.InBoundsWithNullCheck(map))
            {
                return Building_TMArcaneCapacitor.portableCells;

            }
            Region region = pos.GetRegion(map, RegionType.Set_All);
            if (region == null)
            {
                return Building_TMArcaneCapacitor.portableCells;
            }
            RegionTraverser.BreadthFirstTraverse(region, (Region from, Region r) => r.door == null, delegate (Region r)
            {
                foreach (IntVec3 current in r.Cells)
                {
                    if (current.InHorDistOf(pos, Building_TMArcaneCapacitor.effectRadius))
                    {
                        Building_TMArcaneCapacitor.portableCells.Add(current);
                    }
                }
                return false;
            }, 13, RegionType.Set_Passable);
            return Building_TMArcaneCapacitor.portableCells;
        }

        protected override void Tick()
        {
            base.Tick();
            if (Find.TickManager.TicksGame % 120 == 0 && this.CapacitorIsOn)
            {
                // Passively harvest surplus ambient mana when placed on a Leyline river, windward crest, or pressurized sanctum!
                var flow = AetherFlow.MapComponent_AetherFlow.For(this.Map);
                if (flow != null && this.ArcaneEnergyCur < this.TargetArcaneEnergyPct)
                {
                    var sample = flow.SampleCell(this.Position);
                    if (sample.Density > 1.16f)
                    {
                        float excess = sample.Density - 1.15f;
                        if (ModOptions.Settings.Instance != null && ModOptions.Settings.Instance.hardcoreAetherConservation)
                        {
                            float siphoned = flow.TryConsumeAetherAt(this.Position, Mathf.Min(0.18f, excess * 0.35f));
                            if (siphoned > 0f)
                                this.AddEnergy(siphoned * 2.4f);
                        }
                        else
                        {
                            this.AddEnergy(Mathf.Min(0.65f, excess * 0.55f));
                        }
                    }
                }

                List<Pawn> mapPawns = this.Map.mapPawns.AllPawnsSpawned.ToList();
                Pawn pawn = null;
                for(int i = 0; i < mapPawns.Count; i++)
                {
                    pawn = mapPawns[i];
                    if(!pawn.DestroyedOrNull() && !pawn.Dead && !pawn.Downed && pawn.RaceProps.Humanlike && pawn.Faction != null && pawn.Faction == this.Faction)
                    {
                        CompAbilityUserMagic comp = pawn.GetCompAbilityUserMagic();
                        float rangeToTarget = (pawn.Position - this.Position).LengthHorizontal;
                        if (pawn.drafter != null && TM_Calc.IsMagicUser(pawn) &&  rangeToTarget <= effectRadius && comp != null && comp.Mana != null)
                        {
                            if( pawn.Drafted && comp.Mana.CurLevelPercentage <= .9f && this.ArcaneEnergyCur > .05f)
                            {
                                TransferMana(comp, rangeToTarget * .4f);
                            }

                            if(!pawn.Drafted && (2.5f*comp.Mana.CurLevelPercentage < this.ArcaneEnergyCur))
                            {
                                TransferMana(comp, rangeToTarget * .4f);
                            }
                        }
                    }
                }
            }
        }

        private void TransferMana(CompAbilityUserMagic comp, float magnitude)
        {
            this.ConsumeEnergy(7f);
            float manaBefore = comp.Mana.CurLevel;
            comp.Mana.CurLevel += .05f;
            this.GetComp<Visuals.CompLegacyBuildingEffects>()?.NotifyTransfer(comp.Mana.CurLevel - manaBefore, Find.TickManager.TicksGame);
            for (int i = 0; i < 4; i++)
            {
                Vector3 moteDirection = TM_Calc.GetVector(this.Position, comp.Pawn.Position);
                TM_MoteMaker.ThrowGenericMote(TorannMagicDefOf.Mote_ArcaneStream, this.DrawPos, this.Map, Rand.Range(.4f, .8f), 0.15f, .02f + (.08f * i), .3f - (.04f * i), Rand.Range(-10, 10), magnitude + magnitude*i, (Quaternion.AngleAxis(90, Vector3.up) * moteDirection).ToAngleFlat(), Rand.Chance(.5f) ? (Quaternion.AngleAxis(90, Vector3.up) * moteDirection).ToAngleFlat() : (Quaternion.AngleAxis(-90, Vector3.up) * moteDirection).ToAngleFlat());                           
            }
            for (int i = 0; i < 10; i++)
            {
                float direction = Rand.Range(0, 360);
                TM_MoteMaker.ThrowGenericMote(TorannMagicDefOf.Mote_Psi_Arcane, this.DrawPos, this.Map, Rand.Range(.3f, .5f), 0.1f, .02f, .1f, 0, Rand.Range(5, 7), direction, direction);
            }
            TM_MoteMaker.ThrowManaPuff(comp.Pawn.DrawPos, comp.Pawn.Map, 1f);
        }

        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString();
            if (Spawned && Map != null)
            {
                var flow = AetherFlow.MapComponent_AetherFlow.For(Map);
                if (flow != null && flow.PreviewStructureAetherFactor(Position, out int pct, out float eff))
                {
                    string line = "TM_AetherStructureInspect".Translate(pct, eff.ToString("F2"));
                    return string.IsNullOrEmpty(baseStr) ? line : (baseStr + "\n" + line);
                }
            }
            return baseStr;
        }
    }
}
