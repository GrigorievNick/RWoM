using RimWorld;
using Verse;
using AbilityUser;

namespace TorannMagic
{
    public class Verb_SB : ClassProgression.Verb_SpiritTargetable
    {
        bool validTarg;

        public override bool ValidateTarget(LocalTargetInfo target, bool showMessages = true)
        {
            target = Compatibility.TrueLevelsCompat.ResolveLocationThroughOpenAir(CasterPawn?.Map, target);
            if (Compatibility.AbilityTargeting.TryGetSpawnedStructureDef(verbProps, Ability?.Def, out ThingDef structureDef))
            {
                if (!target.IsValid || !Compatibility.AbilityTargeting.CanDeployStructure(CasterPawn?.Map, target.Cell, structureDef))
                {
                    if (showMessages)
                        Compatibility.AbilityTargeting.RejectKey("InvalidSummon", CasterPawn);
                    return false;
                }
            }
            else if (verbProps?.defaultProjectile?.thingClass == typeof(Projectile_Sentinel))
            {
                string rejectKey = null;
                if (!target.IsValid || !Compatibility.AbilityTargeting.CanTargetSentinelCell(CasterPawn, CasterPawn?.Map, target.Cell, out rejectKey))
                {
                    if (showMessages)
                    {
                        if (rejectKey == "TM_NoSpawnSentinelOnBuilding" && CasterPawn != null)
                            Compatibility.AbilityTargeting.RejectKey("TM_NoSpawnSentinelOnBuilding", CasterPawn, CasterPawn.LabelShort);
                        else
                            Compatibility.AbilityTargeting.RejectKey("InvalidSummon", CasterPawn);
                    }
                    return false;
                }
            }
            return base.ValidateTarget(target, showMessages);
        }

        //Used for non-unique abilities that can be used with shieldbelt
        public override bool CanHitTargetFrom(IntVec3 root, LocalTargetInfo targ)
        {
            if (CasterPawn?.Spawned != true || CasterPawn.Map.Disposed || !targ.IsValid) return false;
            targ = Compatibility.TrueLevelsCompat.ResolveLocationThroughOpenAir(CasterPawn.Map, targ);
            Compatibility.AbilityTargeting.EnsureVerbTracker(this, CasterPawn);
            if (Ability?.Def == TorannMagicDefOf.TM_AccelerateTime && targ.Thing?.def.category == ThingCategory.Item && !Projectile_AccelerateTime.CanAgeItem(targ.Thing)) return false;

            if (Compatibility.AbilityTargeting.TryGetSpawnedStructureDef(verbProps, Ability?.Def, out ThingDef structureDef) &&
                !Compatibility.AbilityTargeting.CanDeployStructure(CasterPawn.Map, targ.Cell, structureDef))
                return false;
            if (verbProps?.defaultProjectile?.thingClass == typeof(Projectile_Sentinel) &&
                !Compatibility.AbilityTargeting.CanTargetSentinelCell(CasterPawn, CasterPawn.Map, targ.Cell, out _))
                return false;

            if (targ.Thing != null && targ.Thing == this.caster)
            {
                return this.verbProps.targetParams.canTargetSelf;
            }
            if (targ.IsValid && targ.CenterVector3.InBoundsWithNullCheck(base.CasterPawn.Map) && !targ.Cell.Fogged(base.CasterPawn.Map))
            {
                // Blood Moon's overhead carrier cannot reach through thick rock.
                // Reject before the ordinary or projected cast can spend blood.
                if (verbProps.defaultProjectile?.thingClass == typeof(Projectile_BloodMoon) &&
                    CasterPawn.Map.roofGrid.RoofAt(targ.Cell)?.isThickRoof == true) return false;
                bool requiresLos = Compatibility.AbilityTargeting.RequiresLineOfSight(this);
                if (Compatibility.TrueLevelsCompat.CanReachRange(
                    CasterPawn.Map, root, targ.Cell, Compatibility.AbilityTargeting.EffectiveRange(this), requiresLos))
                {
                    if (!requiresLos)
                    {
                        validTarg = true;
                    }
                    else
                    {
                        ShootLine shootLine;
                        validTarg = this.TryFindShootLineFromTo(root, targ, out shootLine);
                    }
                }
                else
                {
                    validTarg = false;
                }
            }
            else
            {
                validTarg = false;
            }
            return validTarg;
        }
    }
}
