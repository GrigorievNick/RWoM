using System;
using Verse;
using Verse.AI;
using RimWorld;
using System.Collections.Generic;
using System.Linq;

namespace TorannMagic
{
    public class JobGiver_AIClearSnow : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn)
        {
            if (pawn?.Map == null) return null;
            Area area = pawn.Map.areaManager?.SnowOrSandClear;
            if (area == null || area.TrueCount == 0) return null;

            IntVec3 root = pawn.Position;
            Map map = pawn.Map;
            int count = GenRadial.NumCellsInRadius(10f);
            for (int i = 0; i < count; i++)
            {
                IntVec3 c = root + GenRadial.RadialPattern[i];
                if (!c.InBounds(map) || c.DistanceToSquared(root) >= 100 || !area[c]) continue;
                LocalTargetInfo closestThing = c;
                if (pawn.CanReserve(closestThing))
                {
                    Job job = new Job(JobDefOf.ClearSnow);
                    job.AddQueuedTarget(TargetIndex.A, closestThing);
                    return job;
                }
                return null;
            }
            return null;
        }
    }
}
