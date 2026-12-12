using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.ClassProgression
{
    public enum SpiritAspectEffectKind
    {
        SereneTouch,
        EtherealMend,
        CallWolf,
        Haunt
    }

    public static class SpiritAspectSystem
    {
        private static readonly (SpiritAspect aspect, float weight)[] ScenarioWeights =
        {
            (SpiritAspect.LucidEcho, 0.25f),
            (SpiritAspect.Dreamer, 0.25f),
            (SpiritAspect.Guardian, 0.20f),
            (SpiritAspect.WildSpirit, 0.20f),
            (SpiritAspect.RestlessWraith, 0.10f)
        };

        private static readonly (SpiritAspect aspect, float weight)[] NecromancerWeights =
        {
            (SpiritAspect.RestlessWraith, 0.35f),
            (SpiritAspect.LucidEcho, 0.20f),
            (SpiritAspect.Dreamer, 0.15f),
            (SpiritAspect.Guardian, 0.15f),
            (SpiritAspect.WildSpirit, 0.15f)
        };

        public static string HediffDefName(SpiritAspect aspect) => aspect switch
        {
            SpiritAspect.Dreamer => "TM_SpiritAspect_Dreamer",
            SpiritAspect.Guardian => "TM_SpiritAspect_Guardian",
            SpiritAspect.WildSpirit => "TM_SpiritAspect_WildSpirit",
            SpiritAspect.RestlessWraith => "TM_SpiritAspect_RestlessWraith",
            _ => "TM_SpiritAspect_LucidEcho"
        };

        public static float BonusSpiritCapacity(Pawn pawn)
            => pawn != null && SpiritRebirthState.TryGet(pawn, out var state) && state.Aspect == SpiritAspect.LucidEcho
                ? 15f
                : 0f;

        public static SpiritAspect RollForOrigin(bool fromNecromancerRitual, HashSet<SpiritAspect> avoid = null)
        {
            var table = fromNecromancerRitual ? NecromancerWeights : ScenarioWeights;
            var candidates = avoid != null && avoid.Count > 0
                ? table.Where(e => !avoid.Contains(e.aspect)).ToArray()
                : table;
            if (candidates.Length == 0) candidates = table;

            float total = 0f;
            for (int i = 0; i < candidates.Length; i++) total += candidates[i].weight;
            float roll = Rand.Value * total;
            float acc = 0f;
            for (int i = 0; i < candidates.Length; i++)
            {
                acc += candidates[i].weight;
                if (roll <= acc) return candidates[i].aspect;
            }
            return candidates[candidates.Length - 1].aspect;
        }

        public static bool ReconcileAspectHediff(Pawn pawn)
        {
            var health = pawn?.health;
            if (health?.hediffSet == null) return false;

            bool hasSpirit = SpiritRebirthState.TryGet(pawn, out var state);
            string desiredDefName = hasSpirit ? HediffDefName(state.Aspect) : null;
            HediffDef desiredDef = desiredDefName != null ? DefDatabase<HediffDef>.GetNamedSilentFail(desiredDefName) : null;

            bool changed = false;
            Hediff kept = null;
            var list = health.hediffSet.hediffs;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var h = list[i];
                if (h?.def?.defName == null || !h.def.defName.StartsWith("TM_SpiritAspect_", StringComparison.Ordinal))
                    continue;
                if (desiredDef != null && h.def == desiredDef && kept == null)
                {
                    kept = h;
                }
                else
                {
                    health.RemoveHediff(h);
                    changed = true;
                }
            }

            if (desiredDef != null && kept == null)
            {
                health.AddHediff(HediffMaker.MakeHediff(desiredDef, pawn));
                changed = true;
            }

            if (changed && UnityData.IsInMainThread && pawn.Spawned)
                pawn.Drawer?.renderer?.SetAllGraphicsDirty();

            return changed;
        }
    }

    public sealed class CompProperties_AbilitySpiritAspect : CompProperties_AbilityEffect
    {
        public SpiritAspectEffectKind effectKind;
        public float spiritEnergyCost = 25f;
    }

    public sealed class CompAbilityEffect_SpiritAspect : CompAbilityEffect
    {
        public new CompProperties_AbilitySpiritAspect Props => (CompProperties_AbilitySpiritAspect)props;

        private Need SpiritEnergy => parent?.pawn?.needs?.TryGetNeed(TorannMagicDefOf.TM_SpiritND);

        public override bool GizmoDisabled(out string reason)
        {
            reason = null;
            if (Props.spiritEnergyCost > 0f)
            {
                var need = SpiritEnergy;
                if (need == null || need.CurLevel < Props.spiritEnergyCost)
                {
                    reason = "TM_SpiritAspectLowEnergy".Translate(Mathf.CeilToInt(Props.spiritEnergyCost));
                    return true;
                }
            }
            return base.GizmoDisabled(out reason);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            if (Props.spiritEnergyCost > 0f)
            {
                var need = SpiritEnergy;
                if (need == null || need.CurLevel < Props.spiritEnergyCost)
                {
                    if (throwMessages)
                        Messages.Message("TM_SpiritAspectLowEnergy".Translate(Mathf.CeilToInt(Props.spiritEnergyCost)), parent.pawn, MessageTypeDefOf.RejectInput, false);
                    return false;
                }
            }

            if (Props.effectKind == SpiritAspectEffectKind.SereneTouch)
            {
                var p = target.Pawn;
                if (p == null || !p.InMentalState)
                {
                    if (throwMessages)
                        Messages.Message("TM_SpiritAspectNeedMentalBreak".Translate(), parent.pawn, MessageTypeDefOf.RejectInput, false);
                    return false;
                }
            }
            else if (Props.effectKind == SpiritAspectEffectKind.Haunt)
            {
                var p = target.Pawn;
                if (p == null || p.Dead || p.Downed || p.RaceProps?.Humanlike != true)
                    return false;
            }
            else if (Props.effectKind == SpiritAspectEffectKind.CallWolf)
            {
                var map = parent?.pawn?.Map;
                if (map == null || !target.Cell.InBounds(map) || !target.Cell.Standable(map))
                    return false;
            }

            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            var caster = parent?.pawn;
            if (caster == null) return;

            var need = SpiritEnergy;
            if (Props.spiritEnergyCost > 0f)
            {
                if (need == null || need.CurLevel < Props.spiritEnergyCost) return;
                need.CurLevel = Mathf.Max(0f, need.CurLevel - Props.spiritEnergyCost);
            }

            var aspect = SpiritEtherealVisuals.AspectOf(caster);
            var map = caster.Map;

            switch (Props.effectKind)
            {
                case SpiritAspectEffectKind.SereneTouch:
                {
                    var p = target.Pawn;
                    if (p != null && p.InMentalState)
                    {
                        p.mindState?.mentalStateHandler?.Reset();
                        SpiritEtherealVisuals.EmitBurst(map, p.DrawPos, aspect, 6);
                        Messages.Message("TM_SpiritAspectSereneTouchApplied".Translate(caster.LabelShort, p.LabelShort), p, MessageTypeDefOf.PositiveEvent);
                    }
                    break;
                }
                case SpiritAspectEffectKind.EtherealMend:
                {
                    var p = target.Pawn;
                    if (p?.health?.hediffSet != null)
                    {
                        int healed = 0;
                        var injuries = p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(h => h.CanHealNaturally() || h.Bleeding).OrderByDescending(h => h.BleedRate).ThenByDescending(h => h.Severity).ToList();
                        for (int i = 0; i < injuries.Count && healed < 3; i++)
                        {
                            injuries[i].Heal(Mathf.Max(8f, injuries[i].Severity * 0.65f));
                            healed++;
                        }
                        foreach (var bleeding in p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(h => h.Bleeding).ToList())
                            bleeding.Tended(0.85f, 1.0f);

                        SpiritEtherealVisuals.EmitBurst(map, p.DrawPos, aspect, 6);
                        Messages.Message("TM_SpiritAspectEtherealMendApplied".Translate(caster.LabelShort, p.LabelShort), p, MessageTypeDefOf.PositiveEvent);
                    }
                    break;
                }
                case SpiritAspectEffectKind.CallWolf:
                {
                    var wolfKind = DefDatabase<PawnKindDef>.GetNamedSilentFail("TM_SpiritWolf");
                    if (wolfKind != null && map != null && target.Cell.InBounds(map))
                    {
                        var req = new PawnGenerationRequest(wolfKind, caster.Faction ?? Faction.OfPlayer, PawnGenerationContext.NonPlayer, map.Tile, forceGenerateNewPawn: true);
                        var wolf = PawnGenerator.GeneratePawn(req);
                        GenSpawn.Spawn(wolf, target.Cell, map, Rot4.South);
                        if (wolf is TMPawnSummoned summoned)
                        {
                            summoned.Spawner = caster;
                            summoned.Temporary = true;
                            summoned.TicksToDestroy = 60000; // 1 in-game day
                        }
                        SpiritEtherealVisuals.EmitBurst(map, target.Cell.ToVector3Shifted(), aspect, 7);
                    }
                    break;
                }
                case SpiritAspectEffectKind.Haunt:
                {
                    var p = target.Pawn;
                    if (p != null && !p.Dead && !p.Downed && p.mindState?.mentalStateHandler != null)
                    {
                        p.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.PanicFlee, "TM_SpiritAspectHauntReason".Translate(caster.LabelShort), forced: true);
                        SpiritEtherealVisuals.EmitBurst(map, p.DrawPos, aspect, 6);
                    }
                    break;
                }
            }
        }
    }
}
