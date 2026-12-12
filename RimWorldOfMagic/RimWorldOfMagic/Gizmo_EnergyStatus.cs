using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Verse;
using UnityEngine;
using RimWorld;

namespace TorannMagic
{
    internal static class EnergyStatusMetrics
    {
        public static Rect ShellRect(Vector2 topLeft, float width)
            => new Rect(topLeft.x, topLeft.y, width, 75f);

        public static float Contraction(float barCount)
            => barCount >= 2f ? Mathf.Max(2f, 6f - barCount) : 6f;

        public static float FillPercent(float current, float max)
            => Mathf.Clamp01(current / Mathf.Max(0.01f, max));

        public static string FormatBarLabel(float current, float max)
            => current.ToString("F0") + " / " + max.ToString("F0");

        public static (float fillPercent, string label) ManaBar(CompAbilityUserMagic compMagic)
        {
            float cur = compMagic.Mana.CurInstantLevel;
            float max = Mathf.Max(0.01f, compMagic.Mana.MaxLevel);
            return (FillPercent(cur, max), FormatBarLabel(cur * 100f, max * 100f));
        }

        public static (float fillPercent, string label) StaminaBar(CompAbilityUserMight compMight)
        {
            float cur = compMight.Stamina.CurInstantLevel;
            float max = Mathf.Max(0.01f, compMight.Stamina.MaxLevel);
            return (FillPercent(cur, max), FormatBarLabel(cur * 100f, max * 100f));
        }

        public static Need_Spirit ResolveSpiritNeed(Pawn p)
        {
            if (p == null) return null;
            if (p.needs?.TryGetNeed(TorannMagicDefOf.TM_SpiritND) is Need_Spirit direct)
                return direct;
            if (ClassProgression.SpiritRebirthState.TryGetPossessingSpirit(p, out Pawn soul)
                && soul?.needs?.TryGetNeed(TorannMagicDefOf.TM_SpiritND) is Need_Spirit hosted)
                return hosted;
            return null;
        }
    }

    [StaticConstructorOnStartup]
    internal class Gizmo_EnergyStatus : Gizmo
    {
        //public HediffComp_Shield shield;

        private static readonly Texture2D FullStaminaTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.0f, 0.5f, 0.0f));
        private static readonly Texture2D FullManaTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.55f, 0.03f, 1f));
        private static readonly Texture2D FullPsionicTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.0f, 0.5f, 1f));
        private static readonly Texture2D FullDeathKnightTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.6f, 0.0f, 0f));
        private static readonly Texture2D FullBloodMageTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.4f, 0.0f, 0f));
        private static readonly Texture2D FullChiTex = SolidColorMaterials.NewSolidColorTexture(new Color(1, .75f, 0));
        private static readonly Texture2D FullCountTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.2f, 0.2f, 0.24f));
        private static readonly Texture2D FullNecroticTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.32f, 0.4f, 0.0f));
        private static readonly Texture2D FullBrightmageTex = SolidColorMaterials.NewSolidColorTexture(new Color(1f, .95f, .9f));
        private static readonly Texture2D FullSoLTex = SolidColorMaterials.NewSolidColorTexture(new Color(.9f, .8f, .2f));
        private static readonly Texture2D FullSpiritTex = SolidColorMaterials.NewSolidColorTexture(new Color(0f, 0.5f, .5f));
        private static readonly Texture2D FullHerbsTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.25f, 0.72f, 0.25f));

        private static readonly Dictionary<Color32, Texture2D> CustomColorTextures = new Dictionary<Color32, Texture2D>();
        private Texture2D customTex;

        private static Texture2D GetCustomColorTexture(Color color)
        {
            Color32 key = color;
            if (!CustomColorTextures.TryGetValue(key, out Texture2D tex) || tex == null)
            {
                tex = SolidColorMaterials.NewSolidColorTexture(color);
                CustomColorTextures[key] = tex;
            }
            return tex;
        }

        private static bool IsHateHediff(HediffDef def)
            => def != null && (def == TorannMagicDefOf.TM_HateHD
                || def == TorannMagicDefOf.TM_HateHD_I
                || def == TorannMagicDefOf.TM_HateHD_II
                || def == TorannMagicDefOf.TM_HateHD_III
                || def == TorannMagicDefOf.TM_HateHD_IV
                || def == TorannMagicDefOf.TM_HateHD_V);

        private static readonly Texture2D EmptyShieldBarTex = SolidColorMaterials.NewSolidColorTexture(Color.clear);

        public Pawn pawn;
        public Enchantment.CompEnchantedItem iComp = null;
        HediffWithCompsExtra customHediff = null;           //must use custom hediff

        private static Need_Spirit ResolveSpiritNeed(Pawn p) => EnergyStatusMetrics.ResolveSpiritNeed(p);

        private HediffWithCompsExtra ResolveCustomHediff(CompAbilityUserMagic compMagic, CompAbilityUserMight compMight, bool isMage, bool isFighter)
        {
            List<Hediff> pawnHediffs = pawn?.health?.hediffSet?.hediffs;
            if (pawnHediffs == null) return null;
            if (customHediff != null && !pawnHediffs.Contains(customHediff))
            {
                customHediff = null;
            }
            if (customHediff == null || (Find.TickManager != null && Find.TickManager.TicksGame % 303 == 0))
            {
                if (isMage && compMagic?.customClass?.classHediff != null && compMagic.customClass.showHediffOnGizmo)
                {
                    customHediff = pawn.health.hediffSet.GetFirstHediffOfDef(compMagic.customClass.classHediff) as HediffWithCompsExtra;
                    customTex = GetCustomColorTexture(compMagic.customClass.classIconColor);
                }
                else if (isFighter && compMight?.customClass?.classHediff != null && compMight.customClass.showHediffOnGizmo)
                {
                    customHediff = pawn.health.hediffSet.GetFirstHediffOfDef(compMight.customClass.classHediff) as HediffWithCompsExtra;
                    customTex = GetCustomColorTexture(compMight.customClass.classIconColor);
                }
                else if (isFighter && TorannMagicDefOf.TM_ApothecaryHerbsHD != null
                    && pawn.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_ApothecaryHerbsHD) is HediffWithCompsExtra herbs)
                {
                    customHediff = herbs;
                    customTex = FullHerbsTex;
                }
            }
            return customHediff;
        }

        public override bool Visible
        {
            get
            {
                if (pawn.DestroyedOrNull() || pawn.Dead || pawn.health?.hediffSet == null) return false;
                CompAbilityUserMagic compMagic = pawn.GetCompAbilityUserMagic();
                CompAbilityUserMight compMight = pawn.GetCompAbilityUserMight();
                bool isMage = compMagic != null && compMagic.IsMagicUser && pawn.story?.traits?.HasTrait(TorannMagicDefOf.Faceless) != true;
                bool isFighter = compMight != null && compMight.IsMightUser;
                if (isMage && compMagic.Mana != null) return true;
                if (isFighter && compMight.Stamina != null) return true;
                if (iComp != null && iComp.NecroticEnergy > 0f) return true;
                if (TM_Calc.IsPossessedByOrIsSpirit(pawn) && ResolveSpiritNeed(pawn) != null) return true;
                if (ResolveCustomHediff(compMagic, compMight, isMage, isFighter) != null) return true;
                List<Hediff> pawnHediffs = pawn.health.hediffSet.hediffs;
                for (int h = 0; h < pawnHediffs.Count; h++)
                {
                    HediffDef def = pawnHediffs[h]?.def;
                    if (def == TorannMagicDefOf.TM_PsionicHD
                        || def == TorannMagicDefOf.TM_BloodHD
                        || def == TorannMagicDefOf.TM_ChiHD
                        || def == TorannMagicDefOf.TM_LightCapacitanceHD
                        || IsHateHediff(def))
                        return true;
                }
                return false;
            }
        }

        public override float GetWidth(float maxWidth)
        {
            return 100f;
        }

        public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms parms)
        {
            if (!pawn.DestroyedOrNull() && !pawn.Dead && pawn.health?.hediffSet != null)
            {
                CompAbilityUserMagic compMagic = pawn.GetCompAbilityUserMagic();
                CompAbilityUserMight compMight = pawn.GetCompAbilityUserMight();

                bool isMage = compMagic != null && compMagic.IsMagicUser && pawn.story?.traits?.HasTrait(TorannMagicDefOf.Faceless) != true;
                bool isFighter = compMight != null && compMight.IsMightUser;
                bool hasMana = isMage && compMagic.Mana != null;
                bool hasStamina = isFighter && compMight.Stamina != null;
                Hediff psionicHediff = null;
                Hediff bloodHediff = null;
                Hediff chiHediff = null;
                Hediff hateHediff = null;
                Hediff lightHediff = null;
                List<Hediff> pawnHediffs = pawn.health.hediffSet.hediffs;
                for (int h = 0; h < pawnHediffs.Count; h++)
                {
                    Hediff hd = pawnHediffs[h];
                    HediffDef def = hd.def;
                    if (def == TorannMagicDefOf.TM_PsionicHD) psionicHediff ??= hd;
                    else if (def == TorannMagicDefOf.TM_BloodHD) bloodHediff ??= hd;
                    else if (def == TorannMagicDefOf.TM_ChiHD) chiHediff ??= hd;
                    else if (def == TorannMagicDefOf.TM_LightCapacitanceHD) lightHediff ??= hd;
                    else if (IsHateHediff(def)) hateHediff = hd;
                }
                bool isPsionic = psionicHediff != null;
                bool isBloodMage = bloodHediff != null;
                bool isMonk = chiHediff != null;
                bool isBrightmage = lightHediff != null;
                Need_Spirit spiritNeed = TM_Calc.IsPossessedByOrIsSpirit(pawn) ? ResolveSpiritNeed(pawn) : null;
                bool isSpirit = spiritNeed != null;
                bool isEnchantedItem = this.iComp != null && this.iComp.NecroticEnergy > 0f;
                bool isCustom = ResolveCustomHediff(compMagic, compMight, isMage, isFighter) != null;

                Hediff hediff = hateHediff;
                bool isDeathKnight = hediff != null;
                float barCount = 0;
                float boostPsiSev = 100f;
                float boostHateSev = 100f;
                float boostBloodSev = 100f;
                float boostChiSev = chiHediff?.TryGetComp<HediffComp_Chi>()?.maxSev ?? (chiHediff as HediffWithCompsExtra)?.MaxSeverity ?? 100f;
                if (hasStamina)
                {
                    barCount++;
                }
                if (hasMana)
                {
                    barCount++;
                }
                if (isPsionic)
                {
                    barCount++;
                    Hediff hediffBoost = pawn.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_Artifact_PsionicBoostHD);
                    if (hediffBoost != null)
                    {
                        boostPsiSev += hediffBoost.Severity;
                    }
                }
                if (isDeathKnight)
                {
                    barCount++;
                    Hediff hediffBoost = pawn.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_Artifact_HateBoostHD);
                    if (hediffBoost != null)
                    {
                        boostHateSev += hediffBoost.Severity;
                    }
                }
                if (isBloodMage)
                {
                    barCount++;
                    Hediff hediffBoost = pawn.health.hediffSet.GetFirstHediffOfDef(TorannMagicDefOf.TM_Artifact_BloodBoostHD);
                    if (hediffBoost != null)
                    {
                        boostBloodSev += hediffBoost.Severity;
                    }
                }
                if (isSpirit)
                {
                    barCount++;
                }
                if (isBrightmage)
                {
                    barCount++;
                }
                if (isMonk)
                {
                    barCount++;
                }
                if (isEnchantedItem)
                {
                    barCount++;
                }
                if (isCustom)
                {
                    barCount++;
                }

                float barHeight;
                float initialShift = 0f;
                float barSpacing = 0f;
                float contractionAmount = 6f;
                if (barCount == 1)
                {
                    initialShift = 15f;
                }
                else if (barCount >= 2)
                {
                    initialShift = 5f;
                    barSpacing = 2f;
                    contractionAmount = EnergyStatusMetrics.Contraction(barCount);
                }
                if (barCount > 0)
                {
                    // Render inline inside GizmoOnGUI (matching vanilla RimWorld 1.7 Gizmo_EnergyShieldStatus)
                    // instead of registering a deferred WindowLayer.GameUI ImmediateWindow that escapes
                    // scroll/group transforms and casts a 9px window shadow onto adjacent shield belt gizmos.
                    Rect overRect = EnergyStatusMetrics.ShellRect(topLeft, this.GetWidth(maxWidth));
                    if (parms.highLight)
                    {
                        Widgets.DrawStrongHighlight(overRect.ExpandedBy(12f));
                    }
                    Widgets.DrawWindowBackground(overRect);
                    GameFont prevFont = Text.Font;
                    TextAnchor prevAnchor = Text.Anchor;
                    Color prevColor = GUI.color;
                    GUI.BeginGroup(overRect);
                    try
                    {
                        barHeight = (((75f - (2f * contractionAmount)) - (2f * initialShift) - (barSpacing * (barCount - 1f))) / barCount);
                        Rect rect = overRect.AtZero().ContractedBy(contractionAmount);
                        rect.height = barHeight;
                        Rect rect2 = rect;
                        Text.Font = GameFont.Tiny;
                        float fillPercent = 0f;
                        float yShift = initialShift;
                        Text.Anchor = TextAnchor.MiddleCenter;
                        if (isCustom && customHediff != null)
                        {
                            rect2.y = rect.y + yShift;
                            try
                            {
                                float maxCustom = Mathf.Max(0.01f, customHediff.MaxSeverity);
                                fillPercent = Mathf.Clamp01(customHediff.Severity / maxCustom);
                                Widgets.FillableBar(rect2, fillPercent, customTex, Gizmo_EnergyStatus.EmptyShieldBarTex, false);
                                Widgets.Label(rect2, customHediff.Severity.ToString("F0") + " / " + customHediff.MaxSeverity.ToString("F0"));
                            }
                            catch
                            {
                                Widgets.FillableBar(rect2, 0f, customTex, Gizmo_EnergyStatus.EmptyShieldBarTex, false);
                                Widgets.Label(rect2, "");
                            }
                            yShift += barHeight + barSpacing;
                        }
                        if (isPsionic)
                        {
                            rect2.y = rect.y + yShift;
                            try
                            {
                                fillPercent = Mathf.Clamp01(psionicHediff.Severity / Mathf.Max(0.01f, boostPsiSev));
                                Widgets.FillableBar(rect2, fillPercent, Gizmo_EnergyStatus.FullPsionicTex, Gizmo_EnergyStatus.EmptyShieldBarTex, false);
                                Widgets.Label(rect2, psionicHediff.Severity.ToString("F0") + " / " + boostPsiSev.ToString("F0"));
                            }
                            catch
                            {
                                Widgets.FillableBar(rect2, 0f, Gizmo_EnergyStatus.FullPsionicTex, Gizmo_EnergyStatus.EmptyShieldBarTex, false);
                                Widgets.Label(rect2, "");
                            }
                            yShift += barHeight + barSpacing;
                        }
                        if (isDeathKnight)
                        {
                            rect2.y = rect.y + yShift;
                            try
                            {
                                fillPercent = Mathf.Clamp01(hediff.Severity / Mathf.Max(0.01f, boostHateSev));
                                Widgets.FillableBar(rect2, fillPercent, Gizmo_EnergyStatus.FullDeathKnightTex, Gizmo_EnergyStatus.EmptyShieldBarTex, false);
                                Widgets.Label(rect2, hediff.Severity.ToString("F0") + " / " + boostHateSev.ToString("F0"));
                            }
                            catch
                            {
                                Widgets.FillableBar(rect2, 0f, Gizmo_EnergyStatus.FullDeathKnightTex, Gizmo_EnergyStatus.EmptyShieldBarTex, false);
                                Widgets.Label(rect2, "");
                            }
                            yShift += barHeight + barSpacing;
                        }
                        if (isMonk)
                        {
                            rect2.y = rect.y + yShift;
                            try
                            {
                                fillPercent = Mathf.Clamp01(chiHediff.Severity / Mathf.Max(0.01f, boostChiSev));
                                Widgets.FillableBar(rect2, fillPercent, Gizmo_EnergyStatus.FullChiTex, Gizmo_EnergyStatus.EmptyShieldBarTex, false);
                                Widgets.Label(rect2, chiHediff.Severity.ToString("F0") + " / " + boostChiSev.ToString("F0"));
                            }
                            catch
                            {
                                Widgets.FillableBar(rect2, 0f, Gizmo_EnergyStatus.FullChiTex, Gizmo_EnergyStatus.EmptyShieldBarTex, false);
                                Widgets.Label(rect2, "");
                            }
                            yShift += barHeight + barSpacing;
                        }
                        if (hasStamina)
                        {
                            rect2.y = rect.y + yShift;
                            try
                            {
                                var (staminaFill, staminaLabel) = EnergyStatusMetrics.StaminaBar(compMight);
                                fillPercent = staminaFill;
                                Widgets.FillableBar(rect2, fillPercent, Gizmo_EnergyStatus.FullStaminaTex, Gizmo_EnergyStatus.EmptyShieldBarTex, false);
                                Widgets.Label(rect2, staminaLabel);
                            }
                            catch
                            {
                                Widgets.FillableBar(rect2, 0f, Gizmo_EnergyStatus.FullStaminaTex, Gizmo_EnergyStatus.EmptyShieldBarTex, false);
                                Widgets.Label(rect2, "");
                            }
                            yShift += barHeight + barSpacing;
                        }
                        if (isBloodMage)
                        {
                            rect2.y = rect.y + yShift;
                            try
                            {
                                fillPercent = Mathf.Clamp01(bloodHediff.Severity / Mathf.Max(0.01f, boostBloodSev));
                                Widgets.FillableBar(rect2, fillPercent, Gizmo_EnergyStatus.FullBloodMageTex, Gizmo_EnergyStatus.EmptyShieldBarTex, false);
                                Widgets.Label(rect2, bloodHediff.Severity.ToString("F0") + " / " + boostBloodSev.ToString("F0"));
                            }
                            catch
                            {
                                Widgets.FillableBar(rect2, 0f, Gizmo_EnergyStatus.FullBloodMageTex, Gizmo_EnergyStatus.EmptyShieldBarTex, false);
                                Widgets.Label(rect2, "");
                            }
                            yShift += barHeight + barSpacing;
                        }
                        if (isBrightmage)
                        {
                            rect2.y = rect.y + yShift;
                            try
                            {
                                if (compMagic?.SoL != null && compMagic.SoL.LightEnergyMax > 0f)
                                {
                                    fillPercent = Mathf.Clamp01(compMagic.SoL.LightEnergy / compMagic.SoL.LightEnergyMax);
                                    Widgets.FillableBar(rect2, fillPercent, Gizmo_EnergyStatus.FullSoLTex, Gizmo_EnergyStatus.EmptyShieldBarTex, false);
                                }
                                HediffComp_LightCapacitance hdlc = lightHediff.TryGetComp<HediffComp_LightCapacitance>();
                                fillPercent = Mathf.Clamp01(hdlc.LightEnergy / Mathf.Max(0.01f, hdlc.LightEnergyMax));
                                Widgets.FillableBar(rect2, fillPercent, Gizmo_EnergyStatus.FullBrightmageTex, Gizmo_EnergyStatus.EmptyShieldBarTex, false);
                                Widgets.Label(rect2, hdlc.LightEnergy.ToString("F0") + " / " + hdlc.LightEnergyMax.ToString("F0"));
                            }
                            catch
                            {
                                Widgets.FillableBar(rect2, 0f, Gizmo_EnergyStatus.FullBrightmageTex, Gizmo_EnergyStatus.EmptyShieldBarTex, false);
                                Widgets.Label(rect2, "");
                            }
                            yShift += barHeight + barSpacing;
                        }
                        if (hasMana)
                        {
                            rect2.y = rect.y + yShift;
                            try
                            {
                                var (manaFill, manaLabel) = EnergyStatusMetrics.ManaBar(compMagic);
                                fillPercent = manaFill;
                                Widgets.FillableBar(rect2, fillPercent, Gizmo_EnergyStatus.FullManaTex, Gizmo_EnergyStatus.EmptyShieldBarTex, false);
                                Widgets.Label(rect2, manaLabel);
                            }
                            catch
                            {
                                Widgets.FillableBar(rect2, 0f, Gizmo_EnergyStatus.FullManaTex, Gizmo_EnergyStatus.EmptyShieldBarTex, false);
                                Widgets.Label(rect2, "");
                            }
                            yShift += barHeight + barSpacing;
                        }
                        if (isSpirit)
                        {
                            rect2.y = rect.y + yShift;
                            try
                            {
                                float maxSpirit = Mathf.Max(0.01f, spiritNeed.MaxLevel);
                                fillPercent = Mathf.Clamp01(spiritNeed.CurLevel / maxSpirit);
                                Widgets.FillableBar(rect2, fillPercent, Gizmo_EnergyStatus.FullSpiritTex, Gizmo_EnergyStatus.EmptyShieldBarTex, false);
                                Widgets.Label(rect2, spiritNeed.CurLevel.ToString("F0") + " / " + spiritNeed.MaxLevel.ToString("F0"));
                            }
                            catch
                            {
                                Widgets.FillableBar(rect2, 0f, Gizmo_EnergyStatus.FullSpiritTex, Gizmo_EnergyStatus.EmptyShieldBarTex, false);
                                Widgets.Label(rect2, "");
                            }
                            yShift += barHeight + barSpacing;
                        }
                        if (isEnchantedItem)
                        {
                            rect2.y = rect.y + yShift;
                            try
                            {
                                fillPercent = Mathf.Clamp01(iComp.NecroticEnergy / 100f);
                                Widgets.FillableBar(rect2, fillPercent, Gizmo_EnergyStatus.FullNecroticTex, Gizmo_EnergyStatus.EmptyShieldBarTex, false);
                                Widgets.Label(rect2, iComp.NecroticEnergy.ToString("F0") + " / " + 100.ToString("F0"));
                            }
                            catch
                            {
                                Widgets.FillableBar(rect2, 0f, Gizmo_EnergyStatus.FullNecroticTex, Gizmo_EnergyStatus.EmptyShieldBarTex, false);
                                Widgets.Label(rect2, "");
                            }
                            yShift += barHeight + barSpacing;
                        }
                    }
                    finally
                    {
                        Text.Font = prevFont;
                        Text.Anchor = prevAnchor;
                        GUI.color = prevColor;
                        GUI.EndGroup();
                    }
                }
            }
            return new GizmoResult(GizmoState.Clear);
        }
    }
}
