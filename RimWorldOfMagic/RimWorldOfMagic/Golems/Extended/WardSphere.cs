using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace TorannMagic.Golems.Extended
{
    // Ward sphere: shoots down hostile projectiles headed into its ward. One roll per projectile; every roll,
    // hit or miss, starts the cooldown. Intercepts cost no energy. Focus raises the chance, reflex shortens the cooldown.
    public class CompProperties_WardSphere : CompProperties
    {
        public float radius = 6f;
        public float baseChance = 0.6f;
        public float chancePerLevel = 0.07f;
        public float maxChance = 0.95f;
        public int baseCooldownTicks = 60;
        public int cooldownPerLevel = 10;
        public int minCooldownTicks = 20;
        public string chanceUpgrade;
        public string cooldownUpgrade;

        public CompProperties_WardSphere() { compClass = typeof(CompWardSphere); }
    }

    public class CompWardSphere : ThingComp
    {
        internal static readonly List<CompWardSphere> Active = new List<CompWardSphere>();

        private int readyTick;
        private int intercepted;

        public CompProperties_WardSphere Props => (CompProperties_WardSphere)props;
        public Pawn Sphere => parent as Pawn;

        public float Chance => Mathf.Min(Props.maxChance, Props.baseChance + Props.chancePerLevel * SphereUtil.UpgradeLevel(Sphere, Props.chanceUpgrade));
        public int Cooldown => Math.Max(10, Mathf.RoundToInt(Math.Max(Props.minCooldownTicks, Props.baseCooldownTicks - Props.cooldownPerLevel * SphereUtil.UpgradeLevel(Sphere, Props.cooldownUpgrade)) / CompCrabCarrier.WingSpeedFactor(Sphere)));

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            // drop entries left over from a previous game (their maps are gone)
            Active.RemoveAll(w => w == null || w.parent?.Map == null || !Find.Maps.Contains(w.parent.Map));
            if (!Active.Contains(this)) Active.Add(this);
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish) => Active.Remove(this);

        public override void PostExposeData()
        {
            Scribe_Values.Look(ref intercepted, "wardIntercepted", 0);
        }

        public bool Ready(int now) => now >= readyTick;

        public bool CanGuard()
        {
            Pawn p = Sphere;
            return p != null && p.Spawned && !p.Dead && !p.Downed && p.Faction != null;
        }

        private static SoundDef cachedBlockSound;
        private static bool blockSoundResolved;

        // Roll once against this projectile; starts the cooldown either way
        public bool Roll(Vector3 at, int now)
        {
            readyTick = now + Cooldown;
            Pawn p = Sphere;
            Map map = p.Map;
            if (!Rand.Chance(Chance))
            {
                FleckMaker.ConnectingLine(p.DrawPos, at, FleckDefOf.LineEMP, map, 0.4f);
                return false;
            }
            FleckMaker.ConnectingLine(p.DrawPos, at, FleckDefOf.LineEMP, map, 1f);
            FleckMaker.Static(at, map, FleckDefOf.ExplosionFlash, 1.2f);
            FleckMaker.ThrowMicroSparks(at, map);
            if (!blockSoundResolved)
            {
                cachedBlockSound = DefDatabase<SoundDef>.GetNamedSilentFail("Interceptor_BlockProjectile");
                blockSoundResolved = true;
            }
            cachedBlockSound?.PlayOneShot(new TargetInfo(at.ToIntVec3(), map));
            intercepted++;
            return true;
        }

        public override string CompInspectStringExtra()
        {
            string s = "TM_WardInspect".Translate(Chance.ToStringPercent(), (Cooldown / 60f).ToString("0.##"), Props.radius.ToString("0"));
            if (intercepted > 0) s += "\n" + "TM_WardCount".Translate(intercepted);
            return s;
        }
    }

    // Prefix on Projectile.CheckForFreeInterceptBetween (vanilla's per-tick shield check)
    public static class WardSpherePatch
    {
        // projectiles already rolled against (one roll per projectile per sphere)
        private static readonly HashSet<long> rolled = new HashSet<long>();

        public static bool Prefix(Projectile __instance, Vector3 __1, Vector3 ___destination, ref bool __result)
        {
            if (CompWardSphere.Active.Count == 0) return true;
            try
            {
                Thing launcher = __instance.Launcher;
                Map map = __instance.Map;
                if (launcher == null || map == null) return true;
                int now = Find.TickManager.TicksGame;
                IntVec3 dest = ___destination.ToIntVec3();
                Vector3 at = __1;

                for (int i = 0; i < CompWardSphere.Active.Count; i++)
                {
                    CompWardSphere w = CompWardSphere.Active[i];
                    if (w == null || !w.CanGuard()) continue;
                    Pawn s = w.Sphere;
                    if (s.Map != map || !w.Ready(now)) continue;
                    if (!launcher.HostileTo(s.Faction)) continue;
                    float r = w.Props.radius;
                    // only shots landing in the ward, and only once they are inside it
                    if (dest.DistanceTo(s.Position) > r + 1.5f) continue;
                    Vector3 sp = s.DrawPos;
                    if (new Vector2(at.x - sp.x, at.z - sp.z).sqrMagnitude > r * r) continue;

                    long key = ((long)__instance.thingIDNumber << 32) | (uint)s.thingIDNumber;
                    if (!rolled.Add(key)) continue;
                    if (rolled.Count > 4000) { rolled.Clear(); rolled.Add(key); }

                    if (w.Roll(at, now))
                    {
                        __instance.Destroy(DestroyMode.Vanish);
                        __result = true;
                        return false;
                    }
                }
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("ward-sphere", "Ward sphere intercept failed; projectiles fly normally.", e);
            }
            return true;
        }
    }
}
