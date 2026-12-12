using RimWorld;
using Verse;

namespace TorannMagic
{
    public class CompProperties_MarkIVStats : CompProperties
    {
        public CompProperties_MarkIVStats() => compClass = typeof(CompMarkIVStats);
    }

    public class CompMarkIVStats : ThingComp
    {
        public override float GetStatOffset(StatDef stat)
        {
            if (parent is Building_TechnoTurret turret)
                return stat == StatDefOf.MaxHitPoints ? 30f * UnityEngine.Mathf.Clamp(turret.SkillEfficiency, 0, 5) : 0f;
            if (stat != StatDefOf.AccuracyTouch && stat != StatDefOf.AccuracyShort &&
                stat != StatDefOf.AccuracyMedium && stat != StatDefOf.AccuracyLong) return 0f;
            return parent.TryGetComp<CompEquippable>()?.PrimaryVerb?.caster is Building_TechnoTurret source
                ? .03f * UnityEngine.Mathf.Clamp(source.SkillPower, 0, 5) : 0f;
        }
    }
}
