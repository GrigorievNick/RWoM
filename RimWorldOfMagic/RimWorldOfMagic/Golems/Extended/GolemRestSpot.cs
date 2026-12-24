using RimWorld;
using Verse;
using Verse.AI;

namespace TorannMagic.Golems.Extended
{
    // A free cell for a golem to sleep in, for example next to its golemancer. It keeps clear of furniture, items,
    // stockpiles and the cells where people stand to use a building.
    public static class GolemRestSpot
    {
        private static JobDef restJob;
        public static JobDef RestJob => restJob ??= DefDatabase<JobDef>.GetNamedSilentFail("TM_GolemRestHere");

        // Nearest free cell between min and max cells from the center. The golem must be able to walk there from
        // "from"; pass an invalid cell to skip that check, for example when the golem comes from another map.
        public static bool TryFind(Map map, IntVec3 center, float min, float max, IntVec3 from, Pawn walker,
            ThingDef station, Rot4 rot, out IntVec3 cell)
        {
            cell = IntVec3.Invalid;
            if (map == null || station == null || !center.IsValid) return false;
            TraverseParms how = walker != null && walker.Spawned
                ? TraverseParms.For(walker, Danger.Some)
                : TraverseParms.For(TraverseMode.PassDoors, Danger.Some);
            int last = GenRadial.NumCellsInRadius(max);
            for (int i = min > 0f ? GenRadial.NumCellsInRadius(min) : 0; i < last; i++)
            {
                IntVec3 c = center + GenRadial.RadialPattern[i];
                if (!Free(map, c, station, rot)) continue;
                if (from.IsValid && c != from && !map.reachability.CanReach(from, c, PathEndMode.OnCell, how)) continue;
                cell = c;
                return true;
            }
            return false;
        }

        public static bool Free(Map map, IntVec3 at, ThingDef station, Rot4 rot)
        {
            foreach (IntVec3 c in GenAdj.OccupiedRect(at, rot, station.Size))
            {
                if (!c.InBounds(map) || c.Fogged(map) || !c.Standable(map) || c.GetEdifice(map) != null) return false;
                if (c.GetSlotGroup(map) != null || UsedByBuilding(map, c)) return false;
            }
            return !GenSpawn.WouldWipeAnythingWith(at, rot, station, map, AnyThing);
        }

        private static readonly System.Predicate<Thing> AnyThing = t => true;

        private static bool UsedByBuilding(Map map, IntVec3 c)
        {
            for (int i = 0; i < 4; i++)
            {
                IntVec3 n = c + GenAdj.CardinalDirections[i];
                if (!n.InBounds(map)) continue;
                Building b = n.GetEdifice(map);
                if (b != null && b.def.hasInteractionCell && b.InteractionCell == c) return true;
            }
            return false;
        }
    }

    // Walk to a cell and sleep there. The golem's own rest place stays as it was.
    public class JobDriver_GolemRestHere : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed) =>
            pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);

        protected override System.Collections.Generic.IEnumerable<Toil> MakeNewToils()
        {
            yield return Toils_Goto.GotoCell(TargetIndex.A, PathEndMode.OnCell);
            Toil sleep = ToilMaker.MakeToil("TM_GolemRestHere");
            sleep.initAction = () =>
            {
                CompGolem comp = pawn.TryGetComp<CompGolem>();
                if (comp != null) comp.despawnNow = true;
            };
            sleep.defaultCompleteMode = ToilCompleteMode.Delay;
            sleep.defaultDuration = 60;
            yield return sleep;
        }
    }
}
