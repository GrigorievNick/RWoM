using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.Golems.Extended
{
    // On the Melee Brand hediff: the stats it raises, each with its own cap. Add-ons can append stats (e.g. parry).
    public class MeleeBrandExtension : DefModExtension
    {
        public List<MeleeBrandStat> stats = new List<MeleeBrandStat>();
    }

    public class MeleeBrandStat
    {
        public StatDef stat;
        public float cap = 9999f;
    }

    // Shared brand math: bonus = brander's skill level x 1% x (2 + Branding intensity); intensity 0..3 gives x2..x5
    public static class BrandMath
    {
        public const float PerLevel = 0.01f;
        public const int BaseMultiplier = 2;

        public static int IntensityLevel(Pawn brander)
        {
            var skill = brander?.TryGetComp<CompAbilityUserMagic>()?.MagicData?.MagicPowerSkill_Branding?
                .FirstOrDefault(s => s != null && s.label == "TM_Branding_pwr");
            if (skill == null) return 0;
            return Mathf.Clamp(skill.level, 0, Math.Max(0, skill.levelMax));
        }

        public static float RawBonus(Pawn brander, SkillDef skill)
        {
            if (brander == null || brander.Dead || brander.Destroyed) return 0f;
            SkillRecord rec = brander.skills?.GetSkill(skill);
            int lvl = rec == null || rec.TotallyDisabled ? 0 : rec.Level;
            return lvl * PerLevel * (BaseMultiplier + IntensityLevel(brander));
        }

        // Brander of an active brand; null while the brand is dormant (stage 0) or missing
        public static Pawn ActiveBrander(Hediff h) =>
            h == null || h.CurStageIndex <= 0 ? null : h.TryGetComp<HediffComp_BrandingBase>()?.BranderPawn;
    }

    // Melee Brand: RoM's HediffComp_BrandingBase (XML) handles the brander link, mana upkeep and dormancy.
    // This class only swaps in live stat offsets (brander's Melee) for the active stage, recomputed every 250 ticks.
    public class Hediff_MeleeBrand : HediffWithComps
    {
        private const int RecalcInterval = 250;

        [Unsaved] private HediffStage cachedStage;
        [Unsaved] private HediffStage cachedBase;
        [Unsaved] private int nextRecalcTick = -1;

        public override HediffStage CurStage
        {
            get
            {
                HediffStage baseStage = base.CurStage;
                if (baseStage == null) return null;
                try
                {
                    // stage 0 is "dormant": no bonus
                    if (def.stages == null || def.stages.IndexOf(baseStage) <= 0) return baseStage;

                    int now = Find.TickManager?.TicksGame ?? 0;
                    if (cachedStage == null || cachedBase != baseStage || now >= nextRecalcTick)
                    {
                        cachedBase = baseStage;
                        nextRecalcTick = now + RecalcInterval;
                        Pawn brander = this.TryGetComp<HediffComp_BrandingBase>()?.BranderPawn;
                        ModOptions.ExtendedSettings s = ModOptions.ExtendedSettings.Get;
                        float raw = s.meleeBrand ? BrandMath.RawBonus(brander, SkillDefOf.Melee) * s.meleeBrandStrength : 0f;
                        cachedStage = BuildStage(baseStage, raw);
                    }
                    return cachedStage;
                }
                catch (Exception e)
                {
                    GolemLog.ErrorOnce("melee-brand-stage", "Melee Brand bonus failed; the brand gives no bonus.", e);
                    return baseStage;
                }
            }
        }

        // Cap from the mod settings (replaces the def's cap): hit, dodge, any other stat (e.g. VMM parry, counter)
        private static float Cap(MeleeBrandStat s)
        {
            ModOptions.ExtendedSettings set = ModOptions.ExtendedSettings.Get;
            if (s.stat == StatDefOf.MeleeHitChance) return set.meleeBrandHitCap;
            if (s.stat == StatDefOf.MeleeDodgeChance) return set.meleeBrandDodgeCap;
            return set.meleeBrandOtherCap;
        }

        // Copy of the def's stage with live stat offsets; the def itself is never changed
        private HediffStage BuildStage(HediffStage baseStage, float raw)
        {
            var offsets = new List<StatModifier>();
            List<MeleeBrandStat> stats = def.GetModExtension<MeleeBrandExtension>()?.stats;
            if (raw > 0f && stats != null)
                foreach (MeleeBrandStat s in stats)
                    if (s?.stat != null) offsets.Add(new StatModifier { stat = s.stat, value = Mathf.Min(raw, Cap(s)) });
            return new HediffStage
            {
                label = baseStage.label,
                minSeverity = baseStage.minSeverity,
                becomeVisible = baseStage.becomeVisible,
                statOffsets = offsets
            };
        }
    }

    // Same cast flow as RoM's brands; any living pawn on the map is a valid target (golems, animals, humans)
    public class Verb_BrandMelee : Verb_Brand
    {
        private static HediffDef def;
        protected override HediffDef Effect => def ??= DefDatabase<HediffDef>.GetNamed("TM_MeleeBrandHD");

        public override bool ValidateTarget(LocalTargetInfo target, bool showMessages = true)
            => GolemFeatureToggles.BrandAllowed(ModOptions.ExtendedSettings.Get.meleeBrand, showMessages) && base.ValidateTarget(target, showMessages);
    }
}
