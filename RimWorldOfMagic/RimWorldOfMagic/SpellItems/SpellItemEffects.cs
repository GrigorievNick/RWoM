using System;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.SpellItems
{
    public static partial class SpellItemEffects
    {
        public static string IntrinsicTargetRejection(Pawn pawn, LocalTargetInfo target, CompProperties_SpellItem props)
        {
            if (pawn == null || pawn.Dead || !pawn.Spawned || pawn.Map == null || props == null || !target.IsValid)
                return "TM_SpellItem_InvalidTarget";
            Map map = pawn.Map;
            if (target.HasThing && (target.Thing.Destroyed || !target.Thing.Spawned || target.Thing.Map != map))
                return "TM_SpellItem_InvalidTarget";
            IntVec3 cell = target.Cell;
            if (!cell.InBounds(map) || cell.Fogged(map)) return "TM_SpellItem_InvalidTarget";
            return IntrinsicTargetRejectionCore(pawn, target, props);
        }

        public static string TargetRejection(Pawn pawn, LocalTargetInfo target, CompProperties_SpellItem props)
        {
            if (pawn == null || pawn.Dead || !pawn.Spawned || pawn.Map == null || props == null || !target.IsValid)
                return "TM_SpellItem_InvalidTarget";
            Map map = pawn.Map;
            if (target.HasThing && (target.Thing.Destroyed || !target.Thing.Spawned || target.Thing.Map != map))
                return "TM_SpellItem_InvalidTarget";
            IntVec3 cell = target.Cell;
            if (!cell.InBounds(map) || cell.Fogged(map)) return "TM_SpellItem_InvalidTarget";
            if (!((pawn.Position - cell).LengthHorizontal <= props.range)) return "TM_SpellItem_OutOfRange";
            // Blink, like the existing ability, can cross a wall to a revealed destination.
            if (props.spell != SpellItemKind.Blink && !GenSight.LineOfSight(pawn.Position, cell, map, skipFirstCell: true))
                return "TM_SpellItem_NoLineOfSight";

            return IntrinsicTargetRejectionCore(pawn, target, props);
        }

        private static string IntrinsicTargetRejectionCore(Pawn pawn, LocalTargetInfo target, CompProperties_SpellItem props)
        {
            Map map = pawn.Map;
            IntVec3 cell = target.Cell;
            switch (props.spell)
            {
                case SpellItemKind.EtherShell:
                    return Odyssey.EtherShell.TargetRejection(pawn, target.Thing as Pawn);
                case SpellItemKind.BreachSeal:
                    return Odyssey.BreachSeal.TargetRejection(pawn, target.Cell);
                case SpellItemKind.Fireball:
                case SpellItemKind.Lightning:
                    return null;
                case SpellItemKind.Heal:
                    Pawn patient = target.Thing as Pawn;
                    if (patient == null || patient.Dead || patient.RaceProps?.IsFlesh != true || TM_Calc.IsUndead(patient))
                        return "TM_SpellItem_InvalidTarget";
                    if (patient.HostileTo(pawn)) return "TM_SpellItem_HostileTarget";
                    return HealingTargets(patient).Length == 0 ? "TM_SpellItem_NoInjuries" : null;
                case SpellItemKind.Blink:
                    if (cell == pawn.Position) return "TM_SpellItem_SameCell";
                    if (!cell.Standable(map)) return "TM_SpellItem_InvalidTarget";
                    if (cell.GetThingList(map).Any(thing => thing is Pawn && thing != pawn)) return "TM_SpellItem_Occupied";
                    return null;
                default:
                    return ExtendedRejection(pawn, target, props.spell);
            }
        }

        public static bool TryApply(Pawn pawn, LocalTargetInfo target, CompProperties_SpellItem props)
        {
            // Revalidate on completion: a target can move or become invalid during warmup.
            if (TargetRejection(pawn, target, props) != null) return false;
            switch (props.spell)
            {
                case SpellItemKind.EtherShell:
                    bool shellOk = Odyssey.EtherShell.TryApply(pawn, target.Thing as Pawn);
                    if (shellOk && target.Thing != null && pawn?.Map?.flecks != null)
                        Cosmetic(() => Visuals.TM_GpuSkillVfxDirector.SpawnPersistentZone(
                            pawn.Map, Visuals.TM_GpuSkillVfxDirector.SafeDrawPos(target.Thing), 1.32f, 2.4f, Visuals.TM_GpuZoneMode.ShieldDome, 2.0f,
                            new Color(0.38f, 0.82f, 1.00f), new Color(0.88f, 0.97f, 1.00f),
                            alphaScale: 0.90f, trackAnchor: target.Thing, endWhenAnchorVanishes: true, keyId: target.Thing.thingIDNumber ^ 0xE74E));
                    return shellOk;
                case SpellItemKind.BreachSeal:
                    bool breachOk = Odyssey.BreachSeal.TryApply(pawn, target.Cell);
                    if (breachOk && pawn?.Map?.flecks != null)
                        Cosmetic(() => Visuals.TM_GpuSkillVfxDirector.SpawnPlume(
                            pawn.Map, target.Cell.ToVector3Shifted(), 1.65f, 0.72f, Visuals.TM_VisualSchool.Arcane,
                            new Color(0.96f, 0.62f, 0.24f), new Color(1.00f, 0.90f, 0.56f),
                            alphaScale: 0.96f, impactMode: Visuals.TM_GpuImpactMode.CrystalEarthSpikes, symmetry: 6f, twist: 1.1f));
                    return breachOk;
                case SpellItemKind.Fireball:
                case SpellItemKind.Lightning:
                    ThingDef projectileDef = DefDatabase<ThingDef>.GetNamedSilentFail(props.spell == SpellItemKind.Fireball ? "TM_ItemFireballProjectile" : "TM_ItemLightningProjectile");
                    if (projectileDef?.projectile == null || projectileDef.thingClass == null || !typeof(Projectile).IsAssignableFrom(projectileDef.thingClass))
                        return false;
                    Projectile projectile = (Projectile)GenSpawn.Spawn(projectileDef, pawn.Position, pawn.Map);
                    projectile.Launch(pawn, pawn.DrawPos, target, target, ProjectileHitFlags.All);
                    // Payment belongs to the successful launch, not a later hit or miss.
                    return true;
                case SpellItemKind.Heal:
                    Pawn patient = target.Thing as Pawn;
                    Hediff_Injury[] injuries = HealingTargets(patient);
                    if (injuries.Length == 0) return false;
                    float[] severities = injuries.Select(injury => injury.Severity).ToArray();
                    float healAmount = HardModeHealing.AdjustHealAmount(patient, 8f, 0.2f);
                    try
                    {
                        foreach (Hediff_Injury injury in injuries) injury.Heal(healAmount);
                    }
                    catch (Exception exception)
                    {
                        Compatibility.TM_Log.Warning("SpellItems", "Item healing interrupted: " + exception.Message);
                        if (!injuries.Where((injury, index) => injury.Severity < severities[index]).Any()) return false;
                    }
                    Cosmetic(() => EmitHeal(patient));
                    return true;
                case SpellItemKind.Blink:
                    IntVec3 origin = pawn.Position;
                    if (!Odyssey.ManualTravelSafety.CanComplete(pawn, pawn.Map, target.Cell)) return false;
                    try
                    {
                        pawn.Position = target.Cell;
                        pawn.Notify_Teleported(endCurrentJob: false);
                    }
                    catch (Exception exception)
                    {
                        Compatibility.TM_Log.Warning("SpellItems", "Item teleport interrupted: " + exception.Message);
                        if (pawn.Position != target.Cell) return false;
                    }
                    Cosmetic(() => EmitBlink(pawn, origin));
                    return true;
                default:
                    return ApplyExtended(pawn, target, props.spell);
            }
        }

        // Rendering must not turn an already-applied effect into a free cast.
        private static void Cosmetic(Action draw)
        {
            try { draw(); }
            catch (Exception exception) { Compatibility.TM_Log.Warning("SpellItems", "Spell item visual failed: " + exception.Message); }
        }

        // Materialize before healing: Heal can remove injuries from the live hediff list.
        // Stable list order, one wound per part, and no spillover from a smaller wound.
        public static Hediff_Injury[] HealingTargets(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.RaceProps?.IsFlesh != true || pawn.health?.hediffSet == null || TM_Calc.IsUndead(pawn))
                return new Hediff_Injury[0];
            return pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>()
                .Where(injury => injury.Part != null && injury.Severity > 0f && injury.CanHealNaturally())
                .GroupBy(injury => injury.Part).Select(group => group.First()).Take(3).ToArray();
        }

        // Rendering boundaries are separate from gameplay so headless tests can stub them.
        public static void EmitHeal(Pawn pawn)
        {
            if (pawn?.Map?.flecks == null) return;
            Rand.PushState();
            try { FleckMaker.ThrowMetaIcon(pawn.Position, pawn.Map, FleckDefOf.HealingCross); }
            finally { Rand.PopState(); }
            Visuals.TM_GpuSkillVfxDirector.SpawnPlume(
                pawn.Map, Visuals.TM_GpuSkillVfxDirector.SafeDrawPos(pawn), 1.25f, 0.82f, Visuals.TM_VisualSchool.Holy,
                new Color(1.00f, 0.88f, 0.42f), new Color(0.94f, 1.00f, 0.78f),
                alphaScale: 0.94f, impactMode: Visuals.TM_GpuImpactMode.RadiantLotusBloom, symmetry: 6f, twist: 1.0f);
        }

        public static void EmitBlink(Pawn pawn, IntVec3 origin)
        {
            if (pawn?.Map?.flecks == null) return;
            Rand.PushState();
            try
            {
                FleckMaker.Static(origin, pawn.Map, FleckDefOf.ExplosionFlash, .6f);
                FleckMaker.Static(pawn.Position, pawn.Map, FleckDefOf.ExplosionFlash, .6f);
            }
            finally { Rand.PopState(); }
            Vector3 start = origin.ToVector3Shifted();
            Vector3 end = Visuals.TM_GpuSkillVfxDirector.SafeDrawPos(pawn);
            Vector3 diff = end - start;
            float aimDeg = diff.sqrMagnitude > 0.01f ? UnityEngine.Mathf.Atan2(diff.x, diff.z) * UnityEngine.Mathf.Rad2Deg : 0f;
            Visuals.TM_GpuSkillVfxDirector.SpawnPlume(
                pawn.Map, start, 1.10f, 0.48f, Visuals.TM_VisualSchool.Arcane,
                new Color(0.54f, 0.34f, 1.00f), new Color(0.86f, 0.66f, 1.00f),
                alphaScale: 0.92f, impactMode: Visuals.TM_GpuImpactMode.DimensionalRift, dirDeg: aimDeg, symmetry: 4f, twist: -1.2f);
            Visuals.TM_GpuSkillVfxDirector.SpawnBeam(
                pawn.Map, start, end, 0.14f, 0.30f, Visuals.TM_VisualSchool.Arcane, 1,
                new Color(0.54f, 0.34f, 1.00f), new Color(0.86f, 0.66f, 1.00f), soulTether: true);
            Visuals.TM_GpuSkillVfxDirector.SpawnPlume(
                pawn.Map, end, 1.25f, 0.56f, Visuals.TM_VisualSchool.Arcane,
                new Color(0.54f, 0.34f, 1.00f), new Color(0.86f, 0.66f, 1.00f),
                alphaScale: 0.98f, impactMode: Visuals.TM_GpuImpactMode.DimensionalRift, dirDeg: aimDeg, symmetry: 4f, twist: 1.2f);
        }
    }
}
