using System;
using System.Collections.Generic;
using Verse;
using RimWorld;
using AbilityUser;
using System.Linq;
using UnityEngine;

namespace TorannMagic.Weapon
{
    public class Projectile_BlazingPower : Projectile_AbilityBase
    {
        private float arcaneDmg = 1;

        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Thing launcherThing = this.launcher;
            Pawn pawn = launcherThing as Pawn;
            Map map = base.Map;
            IntVec3 impactPos = MageWeaponExplosionUtility.ResolveImpactCell(this, hitThing, map);
            if (pawn != null)
            {
                CompAbilityUserMagic comp = pawn.GetCompAbilityUserMagic();
                if (comp != null && comp.IsMagicUser)
                {
                    this.arcaneDmg = comp.arcaneDmg;
                }
            }
            base.Impact(hitThing, blockedByShield);
            if (blockedByShield || pawn == null || map == null || !impactPos.IsValid || !impactPos.InBounds(map)
                || MageWeaponExplosionUtility.IsShooterSelfCell(this, launcherThing, impactPos))
            {
                return;
            }
            ThingDef def = this.def;
            try
            {
                float radius = this.def.projectile.explosionRadius;
                var ignored = MageWeaponExplosionUtility.BuildSafeWeaponIgnoreList(this, launcherThing, map, impactPos, radius);
                GenExplosion.DoExplosion(impactPos, map, radius, TMDamageDefOf.DamageDefOf.TM_BlazingPower, launcherThing, Mathf.RoundToInt(this.def.projectile.GetDamageAmount(1, null) * this.arcaneDmg), 2, SoundDefOf.Crunch, def, this.equipmentDef, this.intendedTarget.Thing, null, 0f, 1, null, null, 0, false, null, 0f, 1, 0.0f, true, ignoredThings: ignored);
            }
            catch
            {
                //don't care
            }
        }
    }
}
