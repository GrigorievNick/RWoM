using System.Collections.Generic;
using AbilityUser;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.Weapon
{
    public static class MageWeaponExplosionUtility
    {
        public static IntVec3 ResolveImpactCell(Projectile proj, Thing hitThing, Map map)
        {
            if (proj == null)
                return IntVec3.Invalid;

            Vector3 exact = proj.ExactPosition;
            IntVec3 exactCell = exact.ToIntVec3();

            if (hitThing != null && hitThing.Position.IsValid && (map == null || hitThing.Map == map || !hitThing.Spawned))
            {
                if (hitThing.def != null && (hitThing.def.size.x > 1 || hitThing.def.size.z > 1))
                {
                    CellRect rect = GenAdj.OccupiedRect(hitThing);
                    if (exactCell.IsValid)
                    {
                        IntVec3 closest = rect.ClosestCellTo(exactCell);
                        if (map == null || closest.InBounds(map))
                            return closest;
                    }
                }
                if (map == null || hitThing.Position.InBounds(map))
                    return hitThing.Position;
            }

            if (exactCell.IsValid && (map == null || exactCell.InBounds(map)))
                return exactCell;

            return proj.Position;
        }

        public static bool IsShooterSelfCell(Projectile proj, Thing launcher, IntVec3 cell)
        {
            if (!cell.IsValid)
                return true;
            if (launcher == null || !launcher.Spawned || !launcher.Position.IsValid)
                return false;
            if (proj != null && proj.intendedTarget.HasThing && proj.intendedTarget.Thing == launcher)
                return false;
            return cell == launcher.Position;
        }

        private static bool IsFriendlyOrNonHostile(Pawn candidate, Pawn shooter)
        {
            if (candidate == null || shooter == null)
                return false;
            if (candidate.Faction != null && shooter.Faction != null)
            {
                if (candidate.Faction == shooter.Faction)
                {
                    bool candidateAggro = candidate.mindState?.mentalStateHandler != null && candidate.InMentalState && candidate.MentalStateDef?.IsAggro == true;
                    bool shooterAggro = shooter.mindState?.mentalStateHandler != null && shooter.InMentalState && shooter.MentalStateDef?.IsAggro == true;
                    return !candidateAggro && !shooterAggro;
                }
                return !candidate.Faction.HostileTo(shooter.Faction);
            }
            try
            {
                return !candidate.HostileTo(shooter);
            }
            catch
            {
                return false;
            }
        }

        public static List<Thing> BuildSafeWeaponIgnoreList(Projectile proj, Thing launcher, Map map, IntVec3 center, float radius)
        {
            List<Thing> ignored = null;
            void AddUnique(Thing t)
            {
                if (t == null) return;
                if (ignored == null) ignored = new List<Thing>(4);
                if (!ignored.Contains(t)) ignored.Add(t);
            }

            Thing effectiveLauncher = launcher ?? proj?.Launcher;
            AddUnique(effectiveLauncher);

            if (effectiveLauncher is Pawn shooter && map != null && center.IsValid && center.InBounds(map))
            {
                Thing intendedThing = proj != null && proj.intendedTarget.HasThing ? proj.intendedTarget.Thing : null;
                bool nonTargetPawnsProtected = proj != null && (proj.HitFlags & ProjectileHitFlags.NonTargetPawns) == 0;
                bool shooterPosValid = shooter.Spawned && shooter.Map == map && shooter.Position.IsValid;

                float scanRadius = Mathf.Clamp(radius + 1f, 1f, 6f);
                int cellCount = GenRadial.NumCellsInRadius(scanRadius);
                for (int i = 0; i < cellCount; i++)
                {
                    IntVec3 c = center + GenRadial.RadialPattern[i];
                    if (!c.InBounds(map))
                        continue;
                    List<Thing> things = map.thingGrid?.ThingsListAt(c);
                    if (things == null)
                        continue;
                    for (int j = 0; j < things.Count; j++)
                    {
                        if (things[j] is Pawn pawn && pawn != shooter && pawn != intendedThing && IsFriendlyOrNonHostile(pawn, shooter))
                        {
                            bool closeFiringLineAlly = shooterPosValid && (pawn.Position - shooter.Position).LengthHorizontalSquared <= 4;
                            if (closeFiringLineAlly || (nonTargetPawnsProtected && c == center))
                            {
                                AddUnique(pawn);
                            }
                        }
                    }
                }
            }

            return ignored;
        }
    }

    // RimWorld 1.7 ticks off-camera / zoomed-out projectiles in 15-tick intervals (TickInterval(15))
    // and calls CheckForFreeInterceptBetween -> Impact(thing) BEFORE updating Projectile.Position.
    // Without syncing Position before Impact runs, base.Position remains at the shooter's tile on
    // first-interval intercepts, causing explosive ability/wand projectiles to detonate on the caster.
    [HarmonyPatch(typeof(Projectile_AbilityBase), "Impact", new[] { typeof(Thing), typeof(bool) })]
    public static class ProjectileAbilityImpactPositionSyncPatch
    {
        private static readonly AccessTools.FieldRef<Thing, IntVec3> PositionField =
            AccessTools.FieldRefAccess<Thing, IntVec3>("positionInt");

        public static void Prefix(Projectile_AbilityBase __instance, Thing hitThing, bool blockedByShield)
        {
            if (__instance == null || __instance.Destroyed || !__instance.Spawned)
                return;
            Map map = __instance.Map;
            if (map == null)
                return;
            IntVec3 resolved = MageWeaponExplosionUtility.ResolveImpactCell(__instance, hitThing, map);
            if (!resolved.IsValid || !resolved.InBounds(map) || __instance.Position == resolved)
                return;

            if (map.mapDrawer != null && map.thingGrid != null)
            {
                __instance.Position = resolved;
            }
            else
            {
                map.thingGrid?.Deregister(__instance);
                PositionField(__instance) = resolved;
                map.thingGrid?.Register(__instance);
            }
        }
    }
}
