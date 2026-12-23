using System;
using Verse;
using Verse.AI;
using RimWorld;
using System.Collections.Generic;
using System.Linq;

namespace TorannMagic
{
    public class JobGiver_AIClearPollution : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn)
        {
            if (pawn?.Map == null) return null;
            Area area = pawn.Map.areaManager?.PollutionClear;
            if (area == null || area.TrueCount == 0) return null;

            IntVec3 root = pawn.Position;
            Map map = pawn.Map;
            Room rootRoom = root.GetRoom(map);
            IntVec3 closestCell = IntVec3.Invalid;
            int remaining = 6;
            int count = GenRadial.NumCellsInRadius(10f);
            for (int i = 0; i < count; i++)
            {
                IntVec3 c = root + GenRadial.RadialPattern[i];
                if (!c.InBounds(map) || c.DistanceToSquared(root) >= 100 || !area[c]) continue;
                if (!closestCell.IsValid) closestCell = c;
                if (remaining > 0 && CanUnpollute(pawn, root, rootRoom, map, c))
                {
                    c.Unpollute(map);
                    remaining--;
                    if (remaining <= 0) break;
                }
            }
            if (closestCell.IsValid && pawn.CanReserve(closestCell))
            {
                Job job = new Job(JobDefOf.ClearPollution);
                job.AddQueuedTarget(TargetIndex.A, closestCell);
                return job;
            }
            return null;
        }

        private bool CanUnpollute(Pawn pawn, IntVec3 root, Room rootRoom, Map map, IntVec3 c, bool ignoreOtherPawnsCleaningCell = false)
        {
            if (!c.IsPolluted(map))
            {
                return false;
            }
            if (!ignoreOtherPawnsCleaningCell && AnyOtherPawnCleaning(pawn, c))
            {
                return false;
            }
            if (rootRoom != c.GetRoom(map))
            {
                return false;
            }
            if (c.DistanceToSquared(root) > 100)
            {
                return false;
            }
            return true;
        }

        private bool AnyOtherPawnCleaning(Pawn pawn, IntVec3 cell)
        {
            List<Pawn> freeColonistsSpawned = pawn.Map.mapPawns.FreeColonistsSpawned;
            for (int i = 0; i < freeColonistsSpawned.Count; i++)
            {
                if (freeColonistsSpawned[i] != pawn && freeColonistsSpawned[i].CurJobDef == JobDefOf.ClearPollution)
                {
                    LocalTargetInfo target = freeColonistsSpawned[i].CurJob.GetTarget(TargetIndex.A);
                    if (target.IsValid && target.Cell == cell)
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
