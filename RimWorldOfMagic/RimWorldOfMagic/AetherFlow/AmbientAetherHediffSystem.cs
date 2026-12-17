using System;
using System.Collections.Generic;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.AetherFlow
{
    public struct PawnAmbientAetherReport
    {
        public LocalAetherCellSample Sample;
        public int DensityPct;
        public float CellsPerSec;
        public string CompassDir;

        public int DominantSlot;          // -1 = Pure Mana, 0 = Necrotic, 1 = Wild, 2 = Anima, 3 = Void
        public float DominantStrength;    // 0..1f

        public bool IsMage;
        public bool IsUndead;
        public bool IsNecromancer;
        public bool IsDarkCaster;
        public bool IsNonGifted;
        public bool HasManaAllergy;
        public bool HasAnimaBelt;
        public bool HasClarityImmunity;

        // Live Magic modifiers
        public float ManaRegenMultiplier;   // e.g. 1.17f = +17%
        public float SpellPowerOffset;      // e.g. +0.0315f = +3%
        public float ManaCostMultiplier;    // e.g. 0.85f = -15% or 1.50f = +50%
        public float CastWarmupMultiplier;  // e.g. 0.85f = -15% or 1.50f = +50%

        // Live All-Pawn continuous stat offsets
        public float WorkSpeedOffset;       // Wild Aether (+1..+6%) / unprotected Necrotic (-1..-6%)
        public float InjuryHealingOffset;   // Anima Grace (+2..+18%)
        public float ImmunityGainOffset;    // Anima Grace (+1..+8%)
        public float MentalBreakOffset;     // Void Haze (+0.5..+4%) / Anima Grace (-0.5..-3%)
        public float UndeadHealPerInterval; // Necrotic Miasma on Undead (+HP / 3s)

        // Safety thresholds & overload state
        public int SafeDensityLimitPct;     // 215% + Golemancer Runic Modulation
        public int RunicMitigationPct;      // 0..65%
        public bool IsBuildingOverload;
    }

    public static class AmbientAetherInfluenceUtility
    {
        public const string HediffDefName = "TM_AmbientAetherInfluenceHD";
        private static HediffDef cachedDef;
        private static int cachedDefCount = -1;

        public static HediffDef GetHediffDef()
        {
            int count = DefDatabase<HediffDef>.DefCount;
            if (cachedDef == null || cachedDefCount != count)
            {
                cachedDefCount = count;
                cachedDef = DefDatabase<HediffDef>.GetNamedSilentFail(HediffDefName);
            }
            return cachedDef;
        }

        public static string Tr(string key, string fallback, params NamedArgument[] args)
        {
            if (LanguageDatabase.activeLanguage != null && key.CanTranslate())
                return args != null && args.Length > 0 ? key.Translate(args).Resolve() : key.TranslateSimple();
            if (args != null && args.Length > 0)
            {
                object[] raw = new object[args.Length];
                for (int i = 0; i < args.Length; i++) raw[i] = args[i].arg;
                try { return string.Format(fallback, raw); } catch { return fallback; }
            }
            return fallback;
        }

        public static bool ShouldTrackPawn(Pawn p)
        {
            if (p == null || p.Dead || !p.Spawned || p.Map == null || p.health?.hediffSet == null)
                return false;
            if (!AetherFlowToggleUtility.IsEnabled)
                return false;
            return p.RaceProps?.Humanlike == true || TM_Calc.IsUndead(p);
        }

        public static void EnsureOnPawn(Pawn p)
        {
            if (!ShouldTrackPawn(p)) return;
            HediffDef def = GetHediffDef();
            if (def == null) return;
            if (!p.health.hediffSet.HasHediff(def))
            {
                AetherTacticalCombatUtility.AddOrAdjustHediffSafe(p, def, 0.5f, takeMaxWithExisting: true);
            }
        }

        public static float GetMageSpellPowerOffset(Pawn pawn)
        {
            if (!ShouldTrackPawn(pawn)) return 0f;
            var flow = MapComponent_AetherFlow.For(pawn.Map);
            if (flow == null) return 0f;

            LocalAetherCellSample s = flow.SampleCell(pawn.Position);
            float bonus = 0f;
            if (s.Impurity1 >= 0.02f)
                bonus += Mathf.Clamp(s.Impurity1 * 0.35f, 0f, 0.35f);
            if (s.Impurity3 >= 0.02f && MapComponent_AetherFlow.IsDarkDisciplineCaster(pawn))
                bonus += Mathf.Clamp(s.Impurity3 * 0.25f, 0f, 0.25f);
            return bonus;
        }

        public static bool TryEvaluateStatOffsets(
            Pawn pawn,
            out float workSpeedOffset,
            out float healingOffset,
            out float immunityOffset,
            out float mentalBreakOffset,
            out int activeImpuritySlot,
            out int activeImpurityPct)
        {
            workSpeedOffset = 0f;
            healingOffset = 0f;
            immunityOffset = 0f;
            mentalBreakOffset = 0f;
            activeImpuritySlot = -1;
            activeImpurityPct = 0;

            if (!ShouldTrackPawn(pawn) || TM_Calc.IsUndead(pawn))
                return false;

            var flow = MapComponent_AetherFlow.For(pawn.Map);
            if (flow == null) return false;

            LocalAetherCellSample s = flow.SampleCell(pawn.Position);
            bool hasAnimaBelt = AetherTacticalCombatUtility.HasAnimaBeltProtection(pawn);
            HediffDef clarityDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AntimagicClarityHD");
            bool hasClarity = clarityDef != null && pawn.health.hediffSet.HasHediff(clarityDef);
            bool protectedFromHarmful = hasAnimaBelt || hasClarity;

            // 1. Wild Aether (Slot 1): crackles through reflexes (+1%..+6% work speed right from 2%!)
            if (s.Impurity1 >= 0.02f)
            {
                workSpeedOffset += Mathf.Clamp(s.Impurity1 * 0.16f, 0.005f, 0.06f);
            }

            // 2. Necrotic Miasma (Slot 0): bone-chilling drag on unprotected living non-Necromancers (-1%..-6% work speed)
            if (s.Impurity0 >= 0.03f && !protectedFromHarmful && !TM_Calc.IsNecromancer(pawn))
            {
                workSpeedOffset -= Mathf.Clamp(s.Impurity0 * 0.08f, 0.005f, 0.06f);
            }

            // 3. Anima Grace (Slot 2): gentle natural wound mending (+2%..+18%), immunity (+1%..+8%), calm (-0.5%..-3% break threshold)
            if (s.Impurity2 >= 0.02f)
            {
                healingOffset += Mathf.Clamp(s.Impurity2 * 0.22f, 0.01f, 0.18f);
                immunityOffset += Mathf.Clamp(s.Impurity2 * 0.10f, 0.005f, 0.08f);
                if (s.Impurity2 >= 0.03f)
                    mentalBreakOffset -= Mathf.Clamp(s.Impurity2 * 0.04f, 0.004f, 0.03f);
            }

            // 4. Void Haze (Slot 3): creeping mental tension on unprotected non-dark-discipline mortals (+0.5%..+4% break threshold)
            if (s.Impurity3 >= 0.03f && !protectedFromHarmful && !MapComponent_AetherFlow.IsDarkDisciplineCaster(pawn))
            {
                mentalBreakOffset += Mathf.Clamp(s.Impurity3 * 0.05f, 0.004f, 0.04f);
            }

            int domSlot = s.DominantImpurity(out float domStr);
            if (domSlot >= 0 && domStr >= 0.02f)
            {
                activeImpuritySlot = domSlot;
                activeImpurityPct = Mathf.Max(1, Mathf.RoundToInt(domStr * 100f));
            }

            return Mathf.Abs(workSpeedOffset) > 0.001f
                || Mathf.Abs(healingOffset) > 0.001f
                || Mathf.Abs(immunityOffset) > 0.001f
                || Mathf.Abs(mentalBreakOffset) > 0.001f;
        }

        public static bool Evaluate(Pawn pawn, out PawnAmbientAetherReport r)
        {
            r = default;
            if (!ShouldTrackPawn(pawn))
                return false;

            var flow = MapComponent_AetherFlow.For(pawn.Map);
            if (flow == null) return false;

            LocalAetherCellSample s = flow.SampleCell(pawn.Position);
            r.Sample = s;
            r.DensityPct = Mathf.RoundToInt(s.Density * 100f);
            float stepsPerSec = 60f / MapComponent_AetherFlow.FluidStepIntervalTicks;
            r.CellsPerSec = s.Speed * stepsPerSec;
            r.CompassDir = LanguageDatabase.activeLanguage != null
                ? AetherOverlayUI.FormatCompassDirection(s.VelocityX, s.VelocityZ)
                : "N";

            int domSlot = s.DominantImpurity(out float domStr);
            if (domSlot >= 0 && domStr >= 0.02f)
            {
                r.DominantSlot = domSlot;
                r.DominantStrength = domStr;
            }
            else
            {
                r.DominantSlot = -1;
                r.DominantStrength = 0f;
            }

            var compMagic = pawn.GetCompAbilityUserMagic();
            r.IsMage = compMagic != null && compMagic.IsMagicUser;
            r.IsUndead = TM_Calc.IsUndead(pawn);
            r.IsNecromancer = TM_Calc.IsNecromancer(pawn);
            r.IsDarkCaster = MapComponent_AetherFlow.IsDarkDisciplineCaster(pawn);
            r.IsNonGifted = !r.IsUndead && AetherTacticalCombatUtility.IsNonGiftedPawn(pawn);
            r.HasManaAllergy = !r.IsUndead && ManaAllergy.HasManaAllergy(pawn);
            r.HasAnimaBelt = AetherTacticalCombatUtility.HasAnimaBeltProtection(pawn);
            HediffDef clarityDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AntimagicClarityHD");
            r.HasClarityImmunity = r.IsNonGifted && clarityDef != null && pawn.health.hediffSet.HasHediff(clarityDef);

            // Magic live modifiers
            if (r.IsMage)
            {
                flow.PreviewMageRegenFactor(pawn, out _, out float regenMult);
                r.ManaRegenMultiplier = regenMult;
                r.SpellPowerOffset = GetMageSpellPowerOffset(pawn);
                if (s.Density < 0.30f)
                {
                    r.ManaCostMultiplier = Mathf.Lerp(1.85f, 1.35f, Mathf.Clamp01((s.Density - 0.10f) / 0.20f));
                    r.CastWarmupMultiplier = 1.50f;
                }
                else if (s.Density >= 1.35f)
                {
                    r.ManaCostMultiplier = Mathf.Lerp(0.90f, 0.82f, Mathf.Clamp01((s.Density - 1.35f) / 0.65f));
                    r.CastWarmupMultiplier = 0.85f;
                }
                else
                {
                    r.ManaCostMultiplier = 1f;
                    r.CastWarmupMultiplier = 1f;
                }
            }
            else
            {
                r.ManaRegenMultiplier = 1f;
                r.ManaCostMultiplier = 1f;
                r.CastWarmupMultiplier = 1f;
            }

            TryEvaluateStatOffsets(
                pawn,
                out r.WorkSpeedOffset,
                out r.InjuryHealingOffset,
                out r.ImmunityGainOffset,
                out r.MentalBreakOffset,
                out _,
                out _);

            if (r.IsUndead && s.Impurity0 >= 0.05f)
            {
                r.UndeadHealPerInterval = s.Impurity0 < 0.20f
                    ? s.Impurity0 * 3.5f
                    : (0.65f + s.Impurity0 * 1.2f);
            }

            Implants.RunicAetherModulation.Evaluate(pawn, out float runicDensityBonus, out float runicMitigation);
            float safeLimit = 2.15f + runicDensityBonus;
            r.SafeDensityLimitPct = Mathf.RoundToInt(safeLimit * 100f);
            r.RunicMitigationPct = Mathf.RoundToInt(runicMitigation * 100f);

            bool wildOver = !r.HasAnimaBelt && !r.HasClarityImmunity && s.Impurity1 > 0.25f;
            bool pressOver = s.Density > safeLimit;
            r.IsBuildingOverload = !r.IsUndead && (wildOver || pressOver);
            return true;
        }
    }

    public sealed class Hediff_AmbientAether : HediffWithComps
    {
        public override bool ShouldRemove
        {
            get
            {
                if (base.ShouldRemove || !AetherFlowToggleUtility.IsEnabled)
                    return true;
                if (pawn != null && !pawn.Spawned)
                {
                    Faction playerFac = Verse.Current.Game?.World != null ? Find.FactionManager?.OfPlayer : null;
                    if (playerFac == null || pawn.Faction != playerFac)
                        return true;
                }
                return false;
            }
        }

        public override bool Visible =>
            AetherFlowToggleUtility.IsEnabled
            && pawn != null
            && pawn.Spawned
            && AmbientAetherInfluenceUtility.Evaluate(pawn, out _);

        public override Color LabelColor
        {
            get
            {
                if (!AmbientAetherInfluenceUtility.Evaluate(pawn, out PawnAmbientAetherReport r))
                    return base.LabelColor;

                if (r.DominantSlot >= 0 && r.DominantStrength >= 0.02f)
                {
                    Color impCol = TMAetherImpurityRegistry.GetEffectiveStreamlineColor(r.DominantSlot);
                    return Color.Lerp(impCol, Color.white, 0.18f);
                }

                Color rhoCol = AetherOverlayDrawer.EvaluateDensityColor(r.Sample.Density);
                return Color.Lerp(rhoCol, Color.white, 0.30f);
            }
        }

        public override string LabelBase
        {
            get
            {
                if (!AmbientAetherInfluenceUtility.Evaluate(pawn, out PawnAmbientAetherReport r))
                    return base.LabelBase;

                string stateName;
                if (r.DominantSlot >= 0 && r.DominantStrength >= 0.02f)
                {
                    stateName = TMAetherImpurityRegistry.GetSlot(r.DominantSlot)?.LabelCap ?? "Essence";
                }
                else if (r.DensityPct < 22)
                {
                    stateName = AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_StateVacuum", "Aether Vacuum");
                }
                else if (r.DensityPct < 85)
                {
                    stateName = AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_StateThin", "Thin Mana");
                }
                else if (r.DensityPct >= 120)
                {
                    stateName = AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_StateDense", "Dense Mana");
                }
                else
                {
                    stateName = AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_StatePure", "Pure Mana");
                }

                return AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_LabelFormat", "Aether Flow: {0}", stateName);
            }
        }

        public override string LabelInBrackets
        {
            get
            {
                if (!AmbientAetherInfluenceUtility.Evaluate(pawn, out PawnAmbientAetherReport r))
                    return null;

                var parts = new List<string>(3)
                {
                    r.DensityPct + "%"
                };

                if (r.DominantSlot >= 0 && r.DominantStrength >= 0.02f)
                {
                    parts.Add(Mathf.Max(1, Mathf.RoundToInt(r.DominantStrength * 100f)) + "%");
                }

                // Most relevant live effect summary for instant glance in Health tab
                if (r.IsBuildingOverload)
                {
                    parts.Add(AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_ShortOverload", "Overload!"));
                }
                else if (r.IsMage)
                {
                    string regenTag;
                    if (r.ManaRegenMultiplier < 0f)
                    {
                        int drainPct = Mathf.RoundToInt(Mathf.Abs(r.ManaRegenMultiplier) * 100f);
                        regenTag = "-" + drainPct + "%";
                    }
                    else
                    {
                        int regenDelta = Mathf.RoundToInt((r.ManaRegenMultiplier - 1f) * 100f);
                        regenTag = regenDelta >= 0 ? ("+" + regenDelta + "%") : (regenDelta + "%");
                    }
                    string eff = AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_ShortRegen", "MP {0}", regenTag);
                    int pwrPct = Mathf.RoundToInt(r.SpellPowerOffset * 100f);
                    if (pwrPct >= 1)
                        eff += ", " + AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_ShortPower", "Pwr +{0}%", pwrPct);
                    parts.Add(eff);
                }
                else if (r.IsUndead && r.UndeadHealPerInterval > 0.01f)
                {
                    parts.Add(AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_ShortUndeadMend", "Mending"));
                }
                else if (Mathf.Abs(r.InjuryHealingOffset) >= 0.01f)
                {
                    parts.Add(AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_ShortHeal", "Heal +{0}%", Mathf.RoundToInt(r.InjuryHealingOffset * 100f)));
                }
                else if (Mathf.Abs(r.WorkSpeedOffset) >= 0.005f)
                {
                    int wPct = Mathf.RoundToInt(r.WorkSpeedOffset * 100f);
                    if (wPct == 0) wPct = r.WorkSpeedOffset > 0f ? 1 : -1;
                    string wStr = wPct > 0 ? ("+" + wPct + "%") : (wPct + "%");
                    parts.Add(AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_ShortWork", "Work {0}", wStr));
                }
                else if (Mathf.Abs(r.MentalBreakOffset) >= 0.004f)
                {
                    int mPct = Mathf.RoundToInt(r.MentalBreakOffset * 100f);
                    if (mPct == 0) mPct = r.MentalBreakOffset > 0f ? 1 : -1;
                    string mStr = mPct > 0 ? ("+" + mPct + "%") : (mPct + "%");
                    parts.Add(AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_ShortStress", "Stress {0}", mStr));
                }
                else if (r.DominantSlot >= 0 && (r.HasAnimaBelt || r.HasClarityImmunity))
                {
                    parts.Add(AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_ShortProtected", "Shielded"));
                }

                return string.Join(" · ", parts);
            }
        }

        public override string TipStringExtra
        {
            get
            {
                if (!AmbientAetherInfluenceUtility.Evaluate(pawn, out PawnAmbientAetherReport r))
                    return base.TipStringExtra;

                var sb = new StringBuilder(384);
                sb.AppendLine(AmbientAetherInfluenceUtility.Tr(
                    "TM_AmbientHd_TipCellHeader",
                    "Local cell mana: {0}% · Flow: {1} c/s ({2})",
                    r.DensityPct,
                    r.CellsPerSec.ToString("F2"),
                    r.CompassDir));

                // List ALL dissolved mana essences >= 1% on this cell!
                bool anyImp = false;
                for (int slot = 0; slot < 4; slot++)
                {
                    float str = r.Sample.GetImpurity(slot);
                    if (str < 0.01f) continue;
                    if (!anyImp)
                    {
                        sb.AppendLine(AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_TipEssencesHeader", "Dissolved mana essences:"));
                        anyImp = true;
                    }
                    string impName = TMAetherImpurityRegistry.GetSlot(slot)?.LabelCap ?? ("Slot " + slot);
                    string nature = AetherOverlayUI.FormatImpurityNatureTag(slot);
                    int pct = Mathf.Max(1, Mathf.RoundToInt(str * 100f));
                    sb.AppendLine($"  • {impName}: {pct}% [{nature}]");
                }
                if (!anyImp)
                {
                    sb.AppendLine(AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_TipPureOnly", "Dissolved essences: Pure Mana (no impurities)"));
                }

                // Current live gameplay effects on THIS pawn
                sb.AppendLine();
                sb.AppendLine(AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_TipEffectsHeader", "Current influence on this pawn:"));
                bool anyEffect = false;

                if (r.IsMage)
                {
                    if (r.ManaRegenMultiplier < 0f)
                    {
                        int drainPct = Mathf.RoundToInt(Mathf.Abs(r.ManaRegenMultiplier) * 100f);
                        sb.AppendLine("  • " + AmbientAetherInfluenceUtility.Tr(
                            "TM_AetherEco_ManaDrain",
                            "Mana dissipation (poor mana <50%): -{0}% of base recovery",
                            drainPct));
                    }
                    else
                    {
                        int regenPct = Mathf.RoundToInt(r.ManaRegenMultiplier * 100f);
                        int regenDelta = regenPct - 100;
                        string sign = regenDelta >= 0 ? "+" : "";
                        sb.AppendLine("  • " + AmbientAetherInfluenceUtility.Tr(
                            "TM_AmbientHd_EffManaRegen",
                            "Mana recovery: x{0} ({1}{2}%)",
                            r.ManaRegenMultiplier.ToString("F2"),
                            sign,
                            regenDelta));
                    }
                    if (r.DensityPct >= 50 && r.Sample.Impurity3 >= 0.20f)
                    {
                        sb.AppendLine("  • " + AmbientAetherInfluenceUtility.Tr(
                            "TM_AetherEco_VoidMuteWarn",
                            "Void contamination: absorbing mana inflicts Aether Silence!"));
                    }
                    anyEffect = true;

                    if (r.SpellPowerOffset >= 0.005f)
                    {
                        sb.AppendLine("  • " + AmbientAetherInfluenceUtility.Tr(
                            "TM_AmbientHd_EffSpellPower",
                            "Spell power: +{0}%",
                            (r.SpellPowerOffset * 100f).ToString("F1")));
                    }

                    if (Mathf.Abs(r.ManaCostMultiplier - 1f) >= 0.01f || Mathf.Abs(r.CastWarmupMultiplier - 1f) >= 0.01f)
                    {
                        int costDelta = Mathf.RoundToInt((r.ManaCostMultiplier - 1f) * 100f);
                        int warmDelta = Mathf.RoundToInt((r.CastWarmupMultiplier - 1f) * 100f);
                        string cs = costDelta >= 0 ? ("+" + costDelta + "%") : (costDelta + "%");
                        string ws = warmDelta >= 0 ? ("+" + warmDelta + "%") : (warmDelta + "%");
                        sb.AppendLine("  • " + AmbientAetherInfluenceUtility.Tr(
                            "TM_AmbientHd_EffCastCostWarmup",
                            "Spell mana cost: {0} · Cast time: {1}",
                            cs,
                            ws));
                    }
                }

                if (r.IsUndead && pawn != null && TM_Calc.IsUndeadNotVamp(pawn)
                    && (TorannMagicDefOf.TM_LichHD == null || !pawn.health.hediffSet.HasHediff(TorannMagicDefOf.TM_LichHD)))
                {
                    var flow = pawn.Map != null ? MapComponent_AetherFlow.For(pawn.Map) : null;
                    if (flow != null && flow.PreviewUndeadAmbientUpkeepCoverage(pawn, out _, out float covPct))
                    {
                        int aetherPct = Mathf.Clamp(Mathf.RoundToInt(covPct), 0, 100);
                        int necroPct = 100 - aetherPct;
                        sb.AppendLine("  • " + AmbientAetherInfluenceUtility.Tr(
                            "TM_AmbientHd_EffUndeadUpkeep",
                            "Undead upkeep from ambient Aether: {0}% (Necromancer fallback: {1}%)",
                            aetherPct,
                            necroPct));
                        anyEffect = true;
                    }
                }

                if (r.IsUndead && r.UndeadHealPerInterval > 0.01f)
                {
                    sb.AppendLine("  • " + AmbientAetherInfluenceUtility.Tr(
                        "TM_AmbientHd_EffUndeadHeal",
                        "Necrotic wound mending: +{0} HP / 3s",
                        r.UndeadHealPerInterval.ToString("F2")));
                    anyEffect = true;
                }

                if (Mathf.Abs(r.WorkSpeedOffset) >= 0.005f)
                {
                    string ws = (r.WorkSpeedOffset >= 0f ? "+" : "") + (r.WorkSpeedOffset * 100f).ToString("F1") + "%";
                    sb.AppendLine("  • " + AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_EffWorkSpeed", "Global work speed: {0}", ws));
                    anyEffect = true;
                }

                if (r.InjuryHealingOffset >= 0.01f)
                {
                    sb.AppendLine("  • " + AmbientAetherInfluenceUtility.Tr(
                        "TM_AmbientHd_EffAnimaHealing",
                        "Natural healing: +{0}% · Immunity gain: +{1}%",
                        Mathf.RoundToInt(r.InjuryHealingOffset * 100f),
                        Mathf.RoundToInt(r.ImmunityGainOffset * 100f)));
                    anyEffect = true;
                }

                if (Mathf.Abs(r.MentalBreakOffset) >= 0.004f)
                {
                    string ms = (r.MentalBreakOffset >= 0f ? "+" : "") + (r.MentalBreakOffset * 100f).ToString("F1") + "%";
                    sb.AppendLine("  • " + AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_EffMentalBreak", "Mental break threshold: {0}", ms));
                    anyEffect = true;
                }

                if (r.IsNonGifted && r.DensityPct < 20)
                {
                    sb.AppendLine("  • " + AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_EffVacuumClarity", "Anti-magic vacuum (<20%): grants Antimagic Clarity"));
                    anyEffect = true;
                }

                if (r.HasManaAllergy && r.DensityPct < 18)
                {
                    sb.AppendLine("  • " + AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_EffAllergyRelief", "Anti-magic sanctuary (<18%): soothes Mana Allergy"));
                    anyEffect = true;
                }

                if (!anyEffect)
                {
                    sb.AppendLine("  • " + AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_EffNeutral", "Balanced ambient pressure (no active strain or penalty)"));
                }

                // Protections & Overload safety thresholds
                if (r.HasAnimaBelt || r.HasClarityImmunity || r.RunicMitigationPct > 0)
                {
                    var prots = new List<string>(3);
                    if (r.HasAnimaBelt) prots.Add(AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_ProtBelt", "Anima Belt"));
                    if (r.HasClarityImmunity) prots.Add(AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_ProtClarity", "Antimagic Clarity"));
                    if (r.RunicMitigationPct > 0) prots.Add(AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_ProtRunes", "Runes (-{0}% overload)", r.RunicMitigationPct));
                    sb.AppendLine("  • " + AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_ProtLine", "Active protection: {0}", string.Join(", ", prots)));
                }

                if (!r.IsUndead)
                {
                    sb.Append(AmbientAetherInfluenceUtility.Tr(
                        "TM_AmbientHd_TipSafetyLimits",
                        "Overload thresholds — Density: >{0}% · Wild Aether: >25%",
                        r.SafeDensityLimitPct));
                }

                return sb.ToString().TrimEnd();
            }
        }
    }

    public sealed class StatPart_AmbientAether : StatPart
    {
        public override void TransformValue(StatRequest req, ref float val)
        {
            if (req.Thing is not Pawn pawn || parentStat == null) return;
            float delta = GetOffsetForStat(pawn, parentStat);
            if (Mathf.Abs(delta) > 0.0005f)
                val += delta;
        }

        public override string ExplanationPart(StatRequest req)
        {
            if (req.Thing is not Pawn pawn || parentStat == null) return null;
            float delta = GetOffsetForStat(pawn, parentStat);
            if (Mathf.Abs(delta) <= 0.0005f) return null;

            string sign = delta >= 0f ? "+" : "";
            string label = AmbientAetherInfluenceUtility.Tr("TM_AmbientHd_StatPartLabel", "Ambient Aether Flow");
            return $"{label}: {sign}{delta.ToStringPercent()}";
        }

        private static float GetOffsetForStat(Pawn pawn, StatDef stat)
        {
            if (!AmbientAetherInfluenceUtility.TryEvaluateStatOffsets(
                    pawn,
                    out float work,
                    out float heal,
                    out float imm,
                    out float breakThresh,
                    out _,
                    out _))
                return 0f;

            return stat.defName switch
            {
                "WorkSpeedGlobal" => work,
                "ImmunityGainSpeed" => imm,
                "MentalBreakThreshold" => breakThresh,
                "InjuryHealingFactor" => heal,
                _ => 0f
            };
        }
    }

    [StaticConstructorOnStartup]
    public static class AmbientAetherStatPartRegistrar
    {
        static AmbientAetherStatPartRegistrar()
        {
            Register();
        }

        public static void Register()
        {
            string[] targetStats =
            {
                "WorkSpeedGlobal",
                "ImmunityGainSpeed",
                "InjuryHealingFactor",
                "MentalBreakThreshold"
            };

            for (int i = 0; i < targetStats.Length; i++)
            {
                StatDef sd = DefDatabase<StatDef>.GetNamedSilentFail(targetStats[i]);
                if (sd == null) continue;
                sd.parts ??= new List<StatPart>();
                bool exists = false;
                for (int p = 0; p < sd.parts.Count; p++)
                {
                    if (sd.parts[p] is StatPart_AmbientAether)
                    {
                        exists = true;
                        break;
                    }
                }
                if (!exists)
                    sd.parts.Add(new StatPart_AmbientAether { parentStat = sd });
            }
        }
    }
}
