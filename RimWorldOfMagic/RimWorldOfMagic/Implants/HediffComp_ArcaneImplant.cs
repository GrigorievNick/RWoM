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
        public float arcaneWeaknessClearPerDay = 0f;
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
        public const int DefaultOverchargeTicks = 420000; // 7.0 RimWorld days
        public const float OverchargePartEfficiencyBonus = 0.15f; // +15% (+1 quality tier jump)
        public const float OverchargeStatMultiplier = 1.25f; // +25% to implant passive & stat bonuses

        private int overchargeTicksRemaining;

        public HediffCompProperties_ArcaneImplant Props => (HediffCompProperties_ArcaneImplant)props;
        public bool IsOvercharged => overchargeTicksRemaining > 0;
        public int OverchargeTicksRemaining => overchargeTicksRemaining;
        public float OverchargeDaysRemaining => overchargeTicksRemaining / 60000f;
        public float ActiveStatMultiplier => IsOvercharged ? OverchargeStatMultiplier : 1f;

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref overchargeTicksRemaining, "tmCrystalOverchargeTicks", 0);
        }

        private void DirtyHediffCacheSafe()
        {
            if (Pawn?.RaceProps?.body != null)
            {
                Pawn.health?.hediffSet?.DirtyCache();
            }
        }

        public void ActivateCrystalOvercharge(int durationTicks = DefaultOverchargeTicks)
        {
            if (durationTicks <= 0) durationTicks = DefaultOverchargeTicks;
            overchargeTicksRemaining = Mathf.Max(overchargeTicksRemaining, durationTicks);
            DirtyHediffCacheSafe();
        }

        public int ConsumeOverchargeTicks(int extraTicks)
        {
            if (extraTicks <= 0 || overchargeTicksRemaining <= 0) return 0;
            int consumed = Mathf.Min(overchargeTicksRemaining, extraTicks);
            overchargeTicksRemaining -= consumed;
            if (overchargeTicksRemaining == 0)
                DirtyHediffCacheSafe();
            return consumed;
        }

        public override string CompLabelInBracketsExtra
        {
            get
            {
                if (!IsOvercharged) return null;
                return Tr("TM_ImplantOvercharge_Bracket", "Crystal · {0}d", OverchargeDaysRemaining.ToString("0.0"));
            }
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);

            if (overchargeTicksRemaining > 0)
            {
                overchargeTicksRemaining--;
                if (overchargeTicksRemaining == 0)
                    DirtyHediffCacheSafe();
            }

            Pawn p = Pawn;
            if (p == null || p.Dead || !p.IsHashIntervalTick(250)) return;

            HediffCompProperties_ArcaneImplant pr = Props;
            float mult = ActiveStatMultiplier;
            if (pr.manaSicknessClearPerDay > 0f && p.health?.hediffSet != null)
            {
                float step = pr.manaSicknessClearPerDay * mult * (250f / 60000f);
                ReduceHediffByName(p, "TM_ManaSickness", step);
            }

            if (pr.arcaneWeaknessClearPerDay > 0f && p.health?.hediffSet != null)
            {
                float step = pr.arcaneWeaknessClearPerDay * mult * (250f / 60000f);
                ReduceHediffByName(p, "TM_ArcaneWeakness", step);
            }

            if (pr.chemicalToleranceClearPerDay > 0f && p.health?.hediffSet != null)
            {
                float step = pr.chemicalToleranceClearPerDay * mult * (250f / 60000f);
                ReduceHediffByName(p, "ManaPotionTolerance", step);
                ReduceHediffByName(p, "TM_SyrriumTolerance", step);
            }

            if (pr.revealHiddenRadius > 0f && p.Spawned && p.Map?.mapPawns?.AllPawnsSpawned != null && p.Faction != null)
            {
                RevealNearbyInvisibleHostiles(p, pr.revealHiddenRadius * mult);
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
                float mult = ActiveStatMultiplier;
                var sb = new StringBuilder();

                if (IsOvercharged)
                {
                    sb.AppendLine(Tr(
                        "TM_ImplantOvercharge_TipHeader",
                        "Mana Crystal Overcharge (+1 Quality Tier, {0}d left): +{1}% part efficiency, +25% implant stats",
                        OverchargeDaysRemaining.ToString("0.0"),
                        Mathf.RoundToInt(OverchargePartEfficiencyBonus * 100f)));
                }

                if (RunicAetherModulation.TryGetPartRunicResonance(Pawn, parent?.Part, out int runeRank, out float extraPartEff, out float resPower, out float resCooldown))
                {
                    sb.AppendLine(Tr(
                        "TM_RunicSynergy_ImplantTip",
                        "Golemancer Runic Resonance ({0}): +{1}% part efficiency, +{2}% power, -{3}% cooldown",
                        RuneCarvingSurgeryGuard.RankRoman(runeRank),
                        Mathf.RoundToInt(extraPartEff * 100f),
                        Mathf.RoundToInt(resPower * 100f),
                        Mathf.RoundToInt(Mathf.Abs(resCooldown) * 100f)));
                }

                AppendSignedPct(sb, "TM_ImplantStat_MaxMP", "Max Mana", pr.maxMP * mult);
                AppendSignedPct(sb, "TM_ImplantStat_MPRegen", "Mana Regen", pr.mpRegenRate * mult);
                AppendSignedPct(sb, "TM_ImplantStat_MaxSP", "Max Stamina", pr.maxSP * mult);
                AppendSignedPct(sb, "TM_ImplantStat_SPRegen", "Stamina Regen", pr.spRegenRate * mult);
                AppendSignedPct(sb, "TM_ImplantStat_Cooldown", "Ability Cooldown", pr.coolDown * mult);
                AppendSignedPct(sb, "TM_ImplantStat_MPCost", "Mana Cost", pr.mpCost * mult);
                AppendSignedPct(sb, "TM_ImplantStat_SPCost", "Stamina Cost", pr.spCost * mult);
                AppendSignedPct(sb, "TM_ImplantStat_ArcaneDmg", "Arcane / Martial Power", pr.arcaneDmg * mult);
                AppendSignedPct(sb, "TM_ImplantStat_ArcaneRes", "Arcane Resistance", pr.arcaneRes * mult);
                AppendSignedPct(sb, "TM_ImplantStat_XPGain", "Class XP Gain", pr.xpGain * mult);
                if (Mathf.Abs(pr.arcalleumCooldown) > 0.001f)
                    sb.AppendLine($"{Tr("TM_ImplantStat_ArcalleumReset", "Cooldown Nullification Chance")}: +{pr.arcalleumCooldown * mult * 100f:F0}%");
                if (pr.revealHiddenRadius > 0f)
                    sb.AppendLine(Tr("TM_ImplantStat_RevealHidden", "Reveals invisible enemies within {0} cells", (pr.revealHiddenRadius * mult).ToString("F0")));
                if (pr.manaSicknessClearPerDay > 0f)
                    sb.AppendLine(Tr("TM_ImplantStat_PurgeManaSicknessOnly", "Purges Mana Sickness ({0} severity/day)", (pr.manaSicknessClearPerDay * mult).ToString("0.##")));
                if (pr.arcaneWeaknessClearPerDay > 0f)
                    sb.AppendLine(Tr("TM_ImplantStat_PurgeArcaneWeakness", "Purges Arcane Weakness (-{0} severity/day, on top of natural recovery)", (pr.arcaneWeaknessClearPerDay * mult).ToString("0.#")));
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
                Hediff hd = hediffs[i];
                HediffComp_ArcaneImplant comp = hd.TryGetComp<HediffComp_ArcaneImplant>();
                if (comp == null) continue;
                HediffCompProperties_ArcaneImplant pr = comp.Props;
                float mult = comp.ActiveStatMultiplier;
                maxMP += pr.maxMP * mult;
                mpRegenRate += pr.mpRegenRate * mult;
                coolDown += pr.coolDown * mult;
                mpCost += pr.mpCost * mult;
                arcaneRes += pr.arcaneRes * mult;
                arcaneDmg += pr.arcaneDmg * mult;
                xpGain += pr.xpGain * mult;
                arcalleumCooldown += pr.arcalleumCooldown * mult;

                if (RunicAetherModulation.TryGetPartRunicResonance(pawn, hd.Part, out _, out _, out float resPower, out float resCd))
                {
                    arcaneDmg += resPower;
                    coolDown += resCd;
                }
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
                Hediff hd = hediffs[i];
                HediffComp_ArcaneImplant comp = hd.TryGetComp<HediffComp_ArcaneImplant>();
                if (comp == null) continue;
                HediffCompProperties_ArcaneImplant pr = comp.Props;
                float mult = comp.ActiveStatMultiplier;
                maxSP += pr.maxSP * mult;
                spRegenRate += pr.spRegenRate * mult;
                coolDown += pr.coolDown * mult;
                spCost += pr.spCost * mult;
                arcaneRes += pr.arcaneRes * mult;
                arcaneDmg += pr.arcaneDmg * mult;
                xpGain += pr.xpGain * mult;
                arcalleumCooldown += pr.arcalleumCooldown * mult;

                if (RunicAetherModulation.TryGetPartRunicResonance(pawn, hd.Part, out _, out _, out float resPower, out float resCd))
                {
                    arcaneDmg += resPower;
                    coolDown += resCd;
                }
            }
        }

        public static bool HasOverchargedImplant(Pawn pawn)
        {
            List<Hediff> hediffs = pawn?.health?.hediffSet?.hediffs;
            if (hediffs == null || hediffs.Count == 0) return false;
            for (int i = 0; i < hediffs.Count; i++)
            {
                HediffComp_ArcaneImplant comp = hediffs[i]?.TryGetComp<HediffComp_ArcaneImplant>();
                if (comp != null && comp.IsOvercharged)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// In poor ambient mana (&lt; 50%), a Pure Mana Crystal-overcharged implant feeds the mage's mana
        /// autonomously (+50% pure crystal efficiency, preventing poor-zone mana drain) at the cost of
        /// accelerated consumption of its remaining 7-day crystal charge.
        /// </summary>
        public static bool TryConsumeOverchargedImplantForPoorMana(Pawn pawn, float cellDensity, bool activelyRefillingMana, out int burnedExtraTicks)
        {
            burnedExtraTicks = 0;
            List<Hediff> hediffs = pawn?.health?.hediffSet?.hediffs;
            if (hediffs == null || hediffs.Count == 0) return false;

            HediffComp_ArcaneImplant best = null;
            for (int i = 0; i < hediffs.Count; i++)
            {
                HediffComp_ArcaneImplant comp = hediffs[i]?.TryGetComp<HediffComp_ArcaneImplant>();
                if (comp != null && comp.IsOvercharged)
                {
                    if (best == null || comp.OverchargeTicksRemaining > best.OverchargeTicksRemaining)
                        best = comp;
                }
            }
            if (best == null) return false;

            float deficit01 = Mathf.Clamp01((0.50f - cellDensity) / 0.50f);
            int targetExtraTicks = activelyRefillingMana
                ? Mathf.RoundToInt(Mathf.Lerp(240f, 750f, deficit01))
                : Mathf.RoundToInt(Mathf.Lerp(90f, 240f, deficit01));

            int remainingToBurn = targetExtraTicks;
            burnedExtraTicks += best.ConsumeOverchargeTicks(remainingToBurn);
            remainingToBurn -= burnedExtraTicks;

            if (remainingToBurn > 0)
            {
                for (int i = 0; i < hediffs.Count && remainingToBurn > 0; i++)
                {
                    HediffComp_ArcaneImplant comp = hediffs[i]?.TryGetComp<HediffComp_ArcaneImplant>();
                    if (comp != null && comp.IsOvercharged)
                    {
                        int c = comp.ConsumeOverchargeTicks(remainingToBurn);
                        burnedExtraTicks += c;
                        remainingToBurn -= c;
                    }
                }
            }

            return burnedExtraTicks > 0;
        }
    }
}
