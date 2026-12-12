using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace TorannMagic.Odyssey
{
    // Hauls chemfuel from ground/stockpile stacks into the magofuel reservoir's
    // synthesis hopper through the "Magic" work type. The hopper feeds the
    // auto-synthesis conversion (mana + chemfuel -> magofuel, 50/day).
    public class WorkGiver_LoadSynthChemfuel : WorkGiver_Scanner
    {
        public override PathEndMode PathEndMode => PathEndMode.ClosestTouch;
        public override Danger MaxPathDanger(Pawn pawn) => Danger.Deadly;

        private const float HopperLowThreshold = 50f;
        private const float HopperCapacity = 100f;

        private static int cachedThingDefCount = -1;
        private static ThingDef cachedReservoirDef;
        private static int cachedJobDefCount = -1;
        private static JobDef cachedLoadJobDef;

        private static ThingDef ReservoirDef()
        {
            int count = DefDatabase<ThingDef>.DefCount;
            if (count != cachedThingDefCount)
            {
                cachedThingDefCount = count;
                cachedReservoirDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_MagofuelReservoir");
            }
            return cachedReservoirDef;
        }

        private static JobDef LoadJobDef()
        {
            int count = DefDatabase<JobDef>.DefCount;
            if (count != cachedJobDefCount)
            {
                cachedJobDefCount = count;
                cachedLoadJobDef = DefDatabase<JobDef>.GetNamedSilentFail("TM_LoadSynthChemfuel");
            }
            return cachedLoadJobDef;
        }

        public override bool ShouldSkip(Pawn pawn, bool forced = false)
        {
            if (pawn?.Map == null) return true;
            var resDef = ReservoirDef();
            return resDef == null
                || pawn.Map.listerThings.ThingsOfDef(resDef).Count == 0
                || pawn.Map.listerThings.ThingsOfDef(ThingDefOf.Chemfuel).Count == 0;
        }

        public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn)
        {
            if (pawn?.Map == null) return Enumerable.Empty<Thing>();
            var resDef = ReservoirDef();
            if (resDef == null) return Enumerable.Empty<Thing>();
            List<Thing> things = pawn.Map.listerThings.ThingsOfDef(resDef);
            List<Thing> result = new List<Thing>(things.Count);
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i].Faction == pawn.Faction)
                    result.Add(things[i]);
            }
            return result;
        }

        public override bool HasJobOnThing(Pawn pawn, Thing thing, bool forced = false)
        {
            if (thing.IsForbidden(pawn) || !pawn.CanReserve(thing, 1, -1, null, forced)) return false;
            var bank = (thing as ThingWithComps)?.GetComp<CompMagofuelReservoir>();
            if (bank == null || !MagofuelReserve.IsStorage(bank) || bank.ChemfuelHopper >= HopperCapacity) return false;
            if (bank.ChemfuelHopper > HopperLowThreshold && !forced) return false;
            return FindNearbyChemfuelStack(pawn, thing.Position) != null
                && pawn.CanReserveAndReach(thing, PathEndMode.ClosestTouch, Danger.Deadly);
        }

        public override Job JobOnThing(Pawn pawn, Thing thing, bool forced = false)
        {
            var stack = FindNearbyChemfuelStack(pawn, thing.Position);
            if (stack == null) return null;
            var jobDef = LoadJobDef() ?? DefDatabase<JobDef>.GetNamed("TM_LoadSynthChemfuel");
            var job = JobMaker.MakeJob(jobDef, stack, thing);
            job.count = Math.Min(stack.stackCount, (int)(HopperCapacity - HopperLowThreshold));
            return job;
        }

        private static Thing FindNearbyChemfuelStack(Pawn pawn, IntVec3 near)
        {
            Thing best = null;
            float bestDist = float.MaxValue;
            foreach (var stack in pawn.Map.listerThings.ThingsOfDef(ThingDefOf.Chemfuel))
            {
                if (stack.IsForbidden(pawn) || !pawn.CanReserve(stack, 1, -1, null, false)) continue;
                if (!pawn.Map.reachability.CanReach(pawn.Position, stack, PathEndMode.ClosestTouch, TraverseParms.For(pawn, Danger.Deadly))) continue;
                float dist = (stack.Position - near).LengthHorizontalSquared;
                if (dist < bestDist) { bestDist = dist; best = stack; }
            }
            return best;
        }
    }
}
