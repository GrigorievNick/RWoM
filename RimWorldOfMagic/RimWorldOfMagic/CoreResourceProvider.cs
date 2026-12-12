using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic
{
    internal static class CoreResourceProvider
    {
        private static bool IsHateDef(HediffDef def)
            => def != null && (def == TorannMagicDefOf.TM_HateHD
                || def == TorannMagicDefOf.TM_HateHD_I
                || def == TorannMagicDefOf.TM_HateHD_II
                || def == TorannMagicDefOf.TM_HateHD_III
                || def == TorannMagicDefOf.TM_HateHD_IV
                || def == TorannMagicDefOf.TM_HateHD_V
                || def.defName == "TM_HateHD"
                || def.defName?.StartsWith("TM_HateHD_", StringComparison.Ordinal) == true);

        private static Hediff FindHateHediff(Pawn pawn)
        {
            var hediffs = pawn?.health?.hediffSet?.hediffs;
            if (hediffs == null) return null;
            Hediff found = null;
            for (int i = 0; i < hediffs.Count; i++)
            {
                if (IsHateDef(hediffs[i]?.def))
                    found = hediffs[i];
            }
            return found;
        }

        internal static (bool ok, float cur, float max) Query(Pawn pawn, string resourceId)
        {
            if (pawn == null || string.IsNullOrEmpty(resourceId)) return (false, 0f, 0f);

            if (resourceId == "TM_Spirit" || resourceId == "TM_SpiritND" || resourceId == "TM_SpiritPossessorHD")
            {
                Need_Spirit spiritNeed = EnergyStatusMetrics.ResolveSpiritNeed(pawn);
                if (spiritNeed != null)
                {
                    return (true, spiritNeed.CurLevel, spiritNeed.MaxLevel);
                }
                return (false, 0f, 0f);
            }

            var hediffSet = pawn.health?.hediffSet;
            if (hediffSet == null) return (false, 0f, 0f);

            if (resourceId == "TM_HateHD")
            {
                Hediff hate = FindHateHediff(pawn);
                if (hate == null) return (false, 0f, 0f);
                float maxHate = 100f + (TorannMagicDefOf.TM_Artifact_HateBoostHD != null
                    ? (hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_Artifact_HateBoostHD)?.Severity ?? 0f)
                    : 0f);
                return (true, hate.Severity, maxHate);
            }

            if (resourceId == "TM_ChiHD" && TorannMagicDefOf.TM_ChiHD != null)
            {
                Hediff chi = hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_ChiHD);
                if (chi == null) return (false, 0f, 0f);
                float maxChi = chi.TryGetComp<HediffComp_Chi>()?.maxSev
                    ?? (chi as HediffWithCompsExtra)?.MaxSeverity
                    ?? 100f;
                return (true, chi.Severity, maxChi);
            }

            if (resourceId == "TM_BloodHD" && TorannMagicDefOf.TM_BloodHD != null)
            {
                Hediff blood = hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_BloodHD);
                if (blood == null) return (false, 0f, 0f);
                float maxBlood = 100f + (TorannMagicDefOf.TM_Artifact_BloodBoostHD != null
                    ? (hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_Artifact_BloodBoostHD)?.Severity ?? 0f)
                    : 0f);
                return (true, blood.Severity, maxBlood);
            }

            if (resourceId == "TM_PsionicHD" && TorannMagicDefOf.TM_PsionicHD != null)
            {
                Hediff psi = hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_PsionicHD);
                if (psi == null) return (false, 0f, 0f);
                float maxPsi = 100f + (TorannMagicDefOf.TM_Artifact_PsionicBoostHD != null
                    ? (hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_Artifact_PsionicBoostHD)?.Severity ?? 0f)
                    : 0f);
                return (true, psi.Severity, maxPsi);
            }

            if (resourceId == "TM_LightCapacitanceHD" && TorannMagicDefOf.TM_LightCapacitanceHD != null)
            {
                Hediff light = hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_LightCapacitanceHD);
                var comp = light?.TryGetComp<HediffComp_LightCapacitance>();
                if (comp == null) return (false, 0f, 0f);
                return (true, comp.LightEnergy, comp.LightEnergyMax);
            }

            HediffDef customDef = DefDatabase<HediffDef>.GetNamedSilentFail(resourceId);
            if (customDef != null)
            {
                Hediff hd = hediffSet.GetFirstHediffOfDef(customDef);
                if (hd is HediffWithCompsExtra extra)
                {
                    return (true, extra.Severity, extra.MaxSeverity);
                }
                if (hd != null)
                {
                    float max = hd.def.maxSeverity > 0f && hd.def.maxSeverity < 1e6f ? hd.def.maxSeverity : 100f;
                    return (true, hd.Severity, max);
                }
            }
            return (false, 0f, 0f);
        }

        internal static bool Mutate(Pawn pawn, string resourceId, float delta)
        {
            if (pawn == null || string.IsNullOrEmpty(resourceId) || !float.IsFinite(delta)) return false;

            if (resourceId == "TM_Spirit" || resourceId == "TM_SpiritND" || resourceId == "TM_SpiritPossessorHD")
            {
                Need_Spirit spiritNeed = EnergyStatusMetrics.ResolveSpiritNeed(pawn);
                if (spiritNeed == null) return false;
                if (delta < 0f && spiritNeed.CurLevel < -delta) return false;
                spiritNeed.CurLevel = Mathf.Clamp(spiritNeed.CurLevel + delta, 0f, spiritNeed.MaxLevel);
                return true;
            }

            var hediffSet = pawn.health?.hediffSet;
            if (hediffSet == null) return false;

            if (resourceId == "TM_LightCapacitanceHD" && TorannMagicDefOf.TM_LightCapacitanceHD != null)
            {
                var comp = hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_LightCapacitanceHD)?.TryGetComp<HediffComp_LightCapacitance>();
                if (comp == null) return false;
                if (delta < 0f && comp.LightEnergy < -delta) return false;
                comp.LightEnergy = Mathf.Clamp(comp.LightEnergy + delta, 0f, comp.LightEnergyMax);
                return true;
            }

            Hediff target = null;
            float maxCap = 100f;
            if (resourceId == "TM_HateHD")
            {
                var q = Query(pawn, resourceId);
                if (!q.ok) return false;
                target = FindHateHediff(pawn);
                maxCap = q.max;
            }
            else
            {
                var q = Query(pawn, resourceId);
                if (!q.ok) return false;
                maxCap = q.max;
                HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(resourceId);
                if (def != null) target = hediffSet.GetFirstHediffOfDef(def);
            }

            if (target == null) return false;
            if (delta < 0f && target.Severity < -delta) return false;
            target.Severity = Mathf.Clamp(target.Severity + delta, 0.001f, Mathf.Max(0.001f, maxCap));
            return true;
        }
    }
}
