using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace TorannMagic.Golems.Extended
{
    // Constant think tree of non-casting spheres (ward, mana): when something targets the sphere, slip to the safest
    // reachable cell near the golemancer (furthest from threats, out of their sight if possible)
    public class JobGiver_SphereEvade : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn)
        {
            try
            {
                if (!pawn.Spawned || pawn.Downed || pawn.Drafted || pawn.Map == null) return null;
                if (pawn.CurJobDef == JobDefOf.Flee) return null;   // already slipping away
                List<Thing> threats = Threats(pawn);
                if (threats.Count == 0) return null;
                SphereUtil.MarkThreatened(pawn);

                Map map = pawn.Map;
                Pawn m = SphereUtil.MasterHere(pawn);
                IntVec3 anchor = m?.Position ?? pawn.Position;
                float leash = m != null ? SphereUtil.AlertLeash : 6f;

                float here = pawn.Position.DistanceTo(anchor) <= leash ? Score(pawn.Position, threats, anchor, map) : float.MinValue;
                IntVec3 best = IntVec3.Invalid;
                float bestScore = here + 1.5f;   // only move for a clearly better spot
                int n = GenRadial.NumCellsInRadius(leash);
                for (int i = 0; i < n; i++)
                {
                    IntVec3 c = anchor + GenRadial.RadialPattern[i];
                    if (!c.InBounds(map) || !c.Standable(map) || c == pawn.Position) continue;
                    Pawn occ = c.GetFirstPawn(map);
                    if (occ != null && occ != pawn) continue;
                    float s = Score(c, threats, anchor, map);
                    if (s <= bestScore) continue;
                    if (!pawn.CanReach(c, PathEndMode.OnCell, Danger.Deadly)) continue;
                    bestScore = s;
                    best = c;
                }
                if (!best.IsValid) return null;

                Job flee = JobMaker.MakeJob(JobDefOf.Flee, best, threats[0]);
                flee.locomotionUrgency = LocomotionUrgency.Sprint;
                flee.expiryInterval = 240;
                flee.checkOverrideOnExpire = true;
                return flee;
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("sphere-evade", "Sphere evasion AI failed; it skips dodging for that check.", e);
                return null;
            }
        }

        private static float Score(IntVec3 c, List<Thing> threats, IntVec3 anchor, Map map)
        {
            float minDist = float.MaxValue;
            int seenBy = 0;
            for (int i = 0; i < threats.Count; i++)
            {
                IntVec3 tp = threats[i].Position;
                float dd = c.DistanceTo(tp);
                if (dd < minDist) minDist = dd;
                if (GenSight.LineOfSight(tp, c, map, true)) seenBy++;
            }
            return Mathf.Min(minDist, 30f) - 4f * seenBy - 0.2f * c.DistanceTo(anchor);
        }

        // Hostiles aiming at, attacking or chasing the sphere, or right next to it (or near it right after a hit)
        private static List<Thing> Threats(Pawn sphere)
        {
            var result = new List<Thing>();
            Map map = sphere.Map;
            if (map == null || sphere.Faction == null) return result;
            bool justHurt = sphere.mindState != null && Find.TickManager.TicksGame - sphere.mindState.lastHarmTick < 90;
            foreach (IAttackTarget at in map.attackTargetsCache.TargetsHostileToFaction(sphere.Faction))
            {
                Thing t = at?.Thing;
                if (t == null || !t.Spawned || t.Map != map || at.ThreatDisabled(null)) continue;
                if (t is Pawn p && (p.Dead || p.Downed)) continue;
                float dist = t.Position.DistanceTo(sphere.Position);
                if (dist > 60f) continue;
                bool targeting = at.TargetCurrentlyAimingAt.Thing == sphere;
                if (!targeting && t is Pawn hp)
                {
                    Job j = hp.CurJob;
                    targeting = (j != null && j.targetA.Thing == sphere) || hp.mindState?.enemyTarget == sphere;
                }
                if (!targeting && t is Building_Turret tur) targeting = tur.CurrentTarget.Thing == sphere;
                if (targeting || dist <= 2.5f || (justHurt && dist <= 25f)) result.Add(t);
            }
            return result;
        }
    }
}
