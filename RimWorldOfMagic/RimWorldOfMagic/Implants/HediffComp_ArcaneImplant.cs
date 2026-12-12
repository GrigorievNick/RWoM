using System;
using System.Collections.Generic;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.Implants
{
    public class HediffCompProperties_ArcaneImplant : HediffCompProperties
    {
        public float maxMP = 0f;
        public float mpRegenRate = 0f;
        public float coolDown = 0f;
        public float mpCost = 0f;
        public float arcaneRes = 0f;
        public float arcaneDmg = 0f;
        public float xpGain = 0f;
        public float arcalleumCooldown = 0f;

        public float maxSP = 0f;
        public float spRegenRate = 0f;
        public float spCost = 0f;

        public float manaSicknessClearPerDay = 0f;
        public float chemicalToleranceClearPerDay = 0f;
        public float revealHiddenRadius = 0f;
        public bool incompatibleWithManaAllergy = false;

        public HediffCompProperties_ArcaneImplant()
        {
            compClass = typeof(HediffComp_ArcaneImplant);
        }
    }

    public class HediffComp_ArcaneImplant : HediffComp
    {
        public HediffCompProperties_ArcaneImplant Props => (HediffCompProperties_ArcaneImplant)props;

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn p = Pawn;
            if (p == null || p.Dead || !p.IsHashIntervalTick(250)) return;

            HediffCompProperties_ArcaneImplant pr = Props;
            if (pr.manaSicknessClearPerDay > 0f && p.health?.hediffSet != null)
            {
                float step = pr.manaSicknessClearPerDay * (250f / 60000f);
                ReduceHediffByName(p, "TM_ManaSickness", step);
                ReduceHediffByName(p, "TM_ArcaneWeakness", step);
            }

            if (pr.chemicalToleranceClearPerDay > 0f && p.health?.hediffSet != null)
            {
                float step = pr.chemicalToleranceClearPerDay * (250f / 60000f);
                ReduceHediffByName(p, "ManaPotionTolerance", step);
                ReduceHediffByName(p, "TM_SyrriumTolerance", step);
            }

            if (pr.revealHiddenRadius > 0f && p.Spawned && p.Map?.mapPawns?.AllPawnsSpawned != null && p.Faction != null)
            {
                RevealNearbyInvisibleHostiles(p, pr.revealHiddenRadius);
            }
        }

        private static void ReduceHediffByName(Pawn p, string defName, float delta)
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(defName);
            if (def == null) return;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(def);
            if (h != null)
            {
                h.Severity = Mathf.Max(0f, h.Severity - delta);
                if (h.Severity <= 0.001f)
                    p.health.RemoveHediff(h);
            }
        }

        private static void RevealNearbyInvisibleHostiles(Pawn observer, float radius)
        {
            IReadOnlyList<Pawn> pawns = observer.Map.mapPawns.AllPawnsSpawned;
            float radSq = radius * radius;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn target = pawns[i];
                if (target == null || target == observer || target.Dead || !target.HostileTo(observer)) continue;
                if ((target.Position - observer.Position).LengthHorizontalSquared > radSq) continue;
                if (target.health?.hediffSet == null) continue;

                Hediff invis = target.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_InvisibilityHD)
                    ?? target.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_DisguiseHD)
                    ?? target.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_DisguiseHD_I)
                    ?? target.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_DisguiseHD_II)
                    ?? target.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_DisguiseHD_III);
                if (invis != null)
                {
                    target.health.RemoveHediff(invis);
                    FleckMaker.ThrowLightningGlow(target.DrawPos, observer.Map, 0.9f);
                }
            }
        }

        public override string CompTipStringExtra
        {
            get
            {
                HediffCompProperties_ArcaneImplant pr = Props;
                var sb = new StringBuilder();
                AppendSignedPct(sb, "TM_ImplantStat_MaxMP", "Max Mana", pr.maxMP);
                AppendSignedPct(sb, "TM_ImplantStat_MPRegen", "Mana Regen", pr.mpRegenRate);
                AppendSignedPct(sb, "TM_ImplantStat_MaxSP", "Max Stamina", pr.maxSP);
                AppendSignedPct(sb, "TM_ImplantStat_SPRegen", "Stamina Regen", pr.spRegenRate);
                AppendSignedPct(sb, "TM_ImplantStat_Cooldown", "Ability Cooldown", pr.coolDown);
                AppendSignedPct(sb, "TM_ImplantStat_MPCost", "Mana Cost", pr.mpCost);
                AppendSignedPct(sb, "TM_ImplantStat_SPCost", "Stamina Cost", pr.spCost);
                AppendSignedPct(sb, "TM_ImplantStat_ArcaneDmg", "Arcane / Martial Power", pr.arcaneDmg);
                AppendSignedPct(sb, "TM_ImplantStat_ArcaneRes", "Arcane Resistance", pr.arcaneRes);
                AppendSignedPct(sb, "TM_ImplantStat_XPGain", "Class XP Gain", pr.xpGain);
                if (Mathf.Abs(pr.arcalleumCooldown) > 0.001f)
                    sb.AppendLine($"{Tr("TM_ImplantStat_ArcalleumReset", "Cooldown Nullification Chance")}: +{pr.arcalleumCooldown * 100f:F0}%");
                if (pr.revealHiddenRadius > 0f)
                    sb.AppendLine(Tr("TM_ImplantStat_RevealHidden", "Reveals invisible enemies within {0} cells", pr.revealHiddenRadius.ToString("F0")));
                if (pr.manaSicknessClearPerDay > 0f)
                    sb.AppendLine(Tr("TM_ImplantStat_PurgeManaSickness", "Purges Mana Sickness & Arcane Weakness"));
                if (pr.chemicalToleranceClearPerDay > 0f)
                    sb.AppendLine(Tr("TM_ImplantStat_PurgeTolerance", "Accelerates potion & Syrrium tolerance recovery"));
                return sb.Length > 0 ? sb.ToString().TrimEnd() : null;
            }
        }

        private static void AppendSignedPct(StringBuilder sb, string key, string fallback, float val)
        {
            if (Mathf.Abs(val) < 0.001f) return;
            string sign = val > 0f ? "+" : "";
            sb.AppendLine($"{Tr(key, fallback)}: {sign}{val * 100f:F0}%");
        }

        private static string Tr(string key, string fallback, params NamedArgument[] args)
            => Golems.GolemComponentOrderPlanner.Tr(key, fallback, args);
    }

    public static class ArcaneImplantUtility
    {
        public static void ApplyMagicBonuses(
            Pawn pawn,
            ref float maxMP,
            ref float mpRegenRate,
            ref float coolDown,
            ref float mpCost,
            ref float arcaneRes,
            ref float arcaneDmg,
            ref float xpGain,
            ref float arcalleumCooldown)
        {
            List<Hediff> hediffs = pawn?.health?.hediffSet?.hediffs;
            if (hediffs == null || hediffs.Count == 0) return;

            for (int i = 0; i < hediffs.Count; i++)
            {
                HediffComp_ArcaneImplant comp = hediffs[i].TryGetComp<HediffComp_ArcaneImplant>();
                if (comp == null) continue;
                HediffCompProperties_ArcaneImplant pr = comp.Props;
                maxMP += pr.maxMP;
                mpRegenRate += pr.mpRegenRate;
                coolDown += pr.coolDown;
                mpCost += pr.mpCost;
                arcaneRes += pr.arcaneRes;
                arcaneDmg += pr.arcaneDmg;
                xpGain += pr.xpGain;
                arcalleumCooldown += pr.arcalleumCooldown;
            }
        }

        public static void ApplyMightBonuses(
            Pawn pawn,
            ref float maxSP,
            ref float spRegenRate,
            ref float coolDown,
            ref float spCost,
            ref float arcaneRes,
            ref float arcaneDmg,
            ref float xpGain,
            ref float arcalleumCooldown)
        {
            List<Hediff> hediffs = pawn?.health?.hediffSet?.hediffs;
            if (hediffs == null || hediffs.Count == 0) return;

            for (int i = 0; i < hediffs.Count; i++)
            {
                HediffComp_ArcaneImplant comp = hediffs[i].TryGetComp<HediffComp_ArcaneImplant>();
                if (comp == null) continue;
                HediffCompProperties_ArcaneImplant pr = comp.Props;
                maxSP += pr.maxSP;
                spRegenRate += pr.spRegenRate;
                coolDown += pr.coolDown;
                spCost += pr.spCost;
                arcaneRes += pr.arcaneRes;
                arcaneDmg += pr.arcaneDmg;
                xpGain += pr.xpGain;
                arcalleumCooldown += pr.arcalleumCooldown;
            }
        }
    }
}
