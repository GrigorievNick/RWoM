using System;
using Verse;
using Verse.AI;
using RimWorld;
using System.Collections.Generic;

namespace TorannMagic
{
    public class JobGiver_AIClean : ThinkNode_JobGiver //Code by Mehni from Penguin Mod
    {
        protected override Job TryGiveJob(Pawn pawn)
        {
            if (pawn?.Map == null)
                return null;

            List<Thing> filthList = pawn.Map.listerFilthInHomeArea?.FilthInHomeArea;
            if (filthList == null || filthList.Count == 0)
                return null;

            IntVec3 pawnPos = pawn.Position;
            Thing closestThing = null;
            int closestDistSq = int.MaxValue;
            for (int i = 0; i < filthList.Count; i++)
            {
                Thing thing = filthList[i];
                if (thing == null) continue;
                int distSq = (thing.Position - pawnPos).LengthHorizontalSquared;
                if (distSq >= closestDistSq) continue;
                if (!thing.Position.IsForbidden(pawn)
                    && pawn.CanReserve(thing, 1, -1, ReservationLayerDefOf.Floor, false)
                    && pawn.CanReach(thing, PathEndMode.Touch, Danger.Deadly, false, false, TraverseMode.ByPawn))
                {
                    closestThing = thing;
                    closestDistSq = distSq;
                }
            }
            if (closestThing != null && pawn.CanReserve(closestThing))
            {
                Job job = new Job(JobDefOf.Clean);
                job.AddQueuedTarget(TargetIndex.A, closestThing);
                return job;
            }
            return null;
        }
    }
}
