using System;
using Verse;
using RimWorld;
using AbilityUser;
using System.Linq;

namespace TorannMagic.Weapon
{
    public class SeerRing_Fire : Projectile_AbilityBase
    {
        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Map map = base.Map;
            IntVec3 impactPos = MageWeaponExplosionUtility.ResolveImpactCell(this, hitThing, map);
            Thing launcherThing = this.launcher;
            base.Impact(hitThing, blockedByShield);
            if (blockedByShield || map == null || !impactPos.IsValid || !impactPos.InBounds(map))
                return;
            ThingDef def = this.def;
            if (!MageWeaponExplosionUtility.IsShooterSelfCell(this, launcherThing, impactPos))
            {
                try
                {
                    float radius = this.def.projectile.explosionRadius;
                    var ignored = MageWeaponExplosionUtility.BuildSafeWeaponIgnoreList(this, launcherThing, map, impactPos, radius);
                    GenExplosion.DoExplosion(impactPos, map, radius, DamageDefOf.Bomb, launcherThing, this.def.projectile.GetDamageAmount(1, null), 2, SoundDefOf.Crunch, def, this.equipmentDef, this.intendedTarget.Thing, null, 0f, 1, null, null, 0, false, null, 0f, 1, 0.1f, false, ignoredThings: ignored);
                }
                catch
                {
                    //don't care
                }
            }
            CellRect cellRect = CellRect.CenteredOn(impactPos, 2);
            cellRect.ClipInsideMap(map);

            for (int i = 0; i < 3; i++)
            {
                try
                {
                    IntVec3 randomCell = cellRect.RandomCell;
                    if (randomCell.IsValid && randomCell.InBoundsWithNullCheck(map)
                        && !MageWeaponExplosionUtility.IsShooterSelfCell(this, launcherThing, randomCell))
                    {
                        this.FireExplosion(randomCell, map, 1f);
                    }
                }
                catch
                {
                    //don't care
                }

            }
        }

        protected void FireExplosion(IntVec3 pos, Map map, float radius)
        {
            ThingDef def = this.def;
            var ignored = MageWeaponExplosionUtility.BuildSafeWeaponIgnoreList(this, this.launcher, map, pos, radius);
            Explosion(pos, map, radius, DamageDefOf.Flame, this.launcher, null, def, this.equipmentDef, null, 0.6f, 1, false, null, 0f, 1, ignored);
        }

        public static void Explosion(IntVec3 center, Map map, float radius, DamageDef damType, Thing instigator, SoundDef explosionSound = null, ThingDef projectile = null, ThingDef source = null, ThingDef postExplosionSpawnThingDef = null, float postExplosionSpawnChance = 0f, int postExplosionSpawnThingCount = 1, bool applyDamageToExplosionCellsNeighbors = false, ThingDef preExplosionSpawnThingDef = null, float preExplosionSpawnChance = 0f, int preExplosionSpawnThingCount = 1, System.Collections.Generic.List<Thing> ignoredThings = null)
        {
            System.Random rnd = new System.Random();
            int modDamAmountRand = (int)GenMath.RoundRandom(rnd.Next(3, projectile.projectile.GetDamageAmount(1,null)/2));
            if (map == null)
            {
                Log.Warning("Tried to do explosion in a null map.");
                return;
            }
            Explosion explosion = (Explosion)GenSpawn.Spawn(ThingDefOf.Explosion, center, map);
            explosion.Position = center;
            explosion.radius = radius;
            explosion.damType = damType;
            explosion.instigator = instigator;
            explosion.damAmount = ((projectile == null) ? GenMath.RoundRandom((float)damType.defaultDamage) : modDamAmountRand);
            explosion.weapon = source;
            explosion.armorPenetration = 2;
            explosion.preExplosionSpawnThingDef = preExplosionSpawnThingDef;
            explosion.preExplosionSpawnChance = preExplosionSpawnChance;
            explosion.preExplosionSpawnThingCount = preExplosionSpawnThingCount;
            explosion.postExplosionSpawnThingDef = postExplosionSpawnThingDef;
            explosion.postExplosionSpawnChance = postExplosionSpawnChance;
            explosion.postExplosionSpawnThingCount = postExplosionSpawnThingCount;
            explosion.applyDamageToExplosionCellsNeighbors = applyDamageToExplosionCellsNeighbors;
            explosion.damageFalloff = true;
            explosion.chanceToStartFire = 0.05f;
            explosion.StartExplosion(explosionSound, ignoredThings);

        }
    }
}
