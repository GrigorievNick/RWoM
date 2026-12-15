using Verse;
using AbilityUser;

namespace TorannMagic
{
    public class Verb_BLOS : ClassProgression.Verb_SpiritTargetable
    {
        bool validTarg;
        //Used specifically for non-unique verbs that ignore LOS (can be used with shield belt)
        public override bool CanHitTargetFrom(IntVec3 root, LocalTargetInfo targ)
        {
            if (CasterPawn?.Spawned != true || CasterPawn.Map.Disposed || !targ.IsValid) return false;
            targ = Compatibility.TrueLevelsCompat.ResolveLocationThroughOpenAir(CasterPawn.Map, targ);
            Compatibility.AbilityTargeting.EnsureVerbTracker(this, CasterPawn);
            if (Compatibility.AbilityTargeting.TryGetSpawnedStructureDef(verbProps, Ability?.Def, out ThingDef structureDef) &&
                !Compatibility.AbilityTargeting.CanDeployStructure(CasterPawn.Map, targ.Cell, structureDef))
                return false;
            if (targ.Thing != null && targ.Thing == this.caster)
                return this.verbProps.targetParams.canTargetSelf;

            if (targ.CenterVector3.InBoundsWithNullCheck(base.CasterPawn.Map) && !targ.Cell.Fogged(base.CasterPawn.Map))
            {
                bool requiresLos = Compatibility.AbilityTargeting.RequiresLineOfSight(this);
                if (Compatibility.TrueLevelsCompat.CanReachRange(
                    CasterPawn.Map, root, targ.Cell, Compatibility.AbilityTargeting.EffectiveRange(this), requiresLos))
                {
                    validTarg = !requiresLos
                        || this.TryFindShootLineFromTo(root, targ, out _);
                }
                else
                {
                    //out of range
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
