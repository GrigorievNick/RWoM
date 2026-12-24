using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using RimWorld;
using Verse;

using Verse.Sound;
using TorannMagic.TMDefs;

namespace TorannMagic.Golems
{
    public class GolemWorkstationEffect_LaunchThing : GolemWorkstationEffect
    {
        public ThingDef thing = null;
        public int ticksBetweenBursts;
        public float missRadius;
        public float hitChance;
        public float maxRange;
        public float minRange;
        public bool requiresLoS;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look<bool>(ref this.requiresLoS, "requiresLoS");
            Scribe_Values.Look<int>(ref this.ticksBetweenBursts, "ticksBetweenBursts");
            Scribe_Values.Look<float>(ref this.missRadius, "missRadius");
            Scribe_Values.Look<float>(ref this.hitChance, "hitChance");
            Scribe_Values.Look<float>(ref this.maxRange, "maxRange");
            Scribe_Values.Look<float>(ref this.minRange, "minRange");            
            Scribe_Defs.Look<ThingDef>(ref this.thing, "thing");
        }

        public override bool HasTicksLeft(int intervalTicks) => startTick + effectDuration - 1 > Find.TickManager.TicksGame - intervalTicks;

        // One shot at the start and one per ticksBetweenBursts after it. Ticks before the start or after the end do not count.
        private int ShotsSinceLastCall(int intervalTicks)
        {
            int now = Find.TickManager.TicksGame - startTick;
            int before = now - intervalTicks;
            int shotsBefore = before < 0 ? 0 : before / ticksBetweenBursts + 1;
            return Math.Min(now, effectDuration - 1) / ticksBetweenBursts + 1 - shotsBefore;
        }

        public override void ContinueEffect(Building_TMGolemBase golem_building)
        {
            base.ContinueEffect(golem_building);
            for (int shots = ShotsSinceLastCall(golem_building.IntervalTicks); shots > 0; shots--)
            {
                Shoot(golem_building);
            }
        }

        protected virtual void Shoot(Building_TMGolemBase golem_building)
        {
            if (Rand.Chance(hitChance * LevelModifier))
            {
                TM_CopyAndLaunchProjectile.CopyAndLaunchThing(thing, golem_building, target, target, ProjectileHitFlags.IntendedTarget);
            }
            else
            {
                LocalTargetInfo newCell = TM_Calc.FindValidCellWithinRange(target.Cell, golem_building.Map, missRadius);
                TM_CopyAndLaunchProjectile.CopyAndLaunchThing(thing, golem_building, newCell, target, ProjectileHitFlags.All);
            }
        }

        public override bool CanDoEffect(Building_TMGolemBase golem_building)
        {
            if (target != null && target.HasThing && !golem_building.holdFire && golem_building.GolemComp.TargetIsValid(golem_building, target.Thing) && (target.Cell - golem_building.Position).LengthHorizontal <= maxRange && (target.Cell - golem_building.Position).LengthHorizontal >= minRange)
            {
                if(requiresLoS && !TM_Calc.HasLoSFromTo(golem_building.Position, target, golem_building, minRange, maxRange))
                {
                    return false;
                }
                return base.CanDoEffect(golem_building);
            }
            return false;
        }
    }
}
