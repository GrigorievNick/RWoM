using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.Golems.Extended
{
    // Arcane Brand: spell power + brander's Intellectual level x 1% x (2 + Branding intensity), at most +100%.
    // Mages: added to arcaneDmg in ResolveEnchantments. Spell-casting golems: GolemSpellPower.Multiplier.
    public static class ArcaneBrand
    {
        private static HediffDef def;
        private static bool resolved;
        public static HediffDef Def
        {
            get
            {
                if (!resolved) { resolved = true; def = DefDatabase<HediffDef>.GetNamedSilentFail("TM_ArcaneBrandHD"); }
                return def;
            }
        }

        // Current bonus on this pawn; 0 without an active arcane brand
        public static float Bonus(Pawn p)
        {
            try
            {
                HediffDef d = Def;
                if (d == null || p?.health?.hediffSet == null) return 0f;
                Pawn brander = BrandMath.ActiveBrander(p.health.hediffSet.GetFirstHediffOfDef(d));
                ModOptions.ExtendedSettings s = ModOptions.ExtendedSettings.Get;
                if (brander == null || !s.arcaneBrand) return 0f;
                return Mathf.Min(s.arcaneBrandCap, BrandMath.RawBonus(brander, SkillDefOf.Intellectual) * s.arcaneBrandStrength);
            }
            catch (Exception e)
            {
                GolemLog.ErrorOnce("arcane-brand-bonus", "Arcane Brand bonus failed; no bonus applied.", e);
                return 0f;
            }
        }

        public static float Multiplier(Pawn p) => 1f + Bonus(p);
    }

    // RoM's HediffComp_BrandingBase (XML) does link, upkeep and dormancy; this only shows the bonus
    public class Hediff_ArcaneBrand : HediffWithComps
    {
        public override string LabelInBrackets
        {
            get
            {
                string b = base.LabelInBrackets;
                float v = ArcaneBrand.Bonus(pawn);
                if (v <= 0f) return b;
                string s = "TM_ArcaneBrandBonus".Translate(v.ToStringPercent());
                return string.IsNullOrEmpty(b) ? s : b + ", " + s;
            }
        }
    }

    public class Verb_BrandArcane : Verb_Brand
    {
        protected override HediffDef Effect => ArcaneBrand.Def;

        public override bool ValidateTarget(LocalTargetInfo target, bool showMessages = true)
            => GolemFeatureToggles.BrandAllowed(ModOptions.ExtendedSettings.Get.arcaneBrand, showMessages) && base.ValidateTarget(target, showMessages);
    }
}
