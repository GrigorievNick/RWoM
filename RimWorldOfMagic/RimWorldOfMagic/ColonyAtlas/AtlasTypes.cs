using System;
using System.Collections.Generic;
using RimWorld;
using TorannMagic.Core.Atlas;
using UnityEngine;
using Verse;

namespace TorannMagic.ColonyAtlas
{
    public enum AtlasBranch
    {
        Origin = -1,
        Warfare = 0,
        Craft = 1,
        Arcane = 2,
        Vitality = 3,
        Nature = 4,
        Medicine = 5
    }

    public enum AtlasNodeTier
    {
        Origin = 0,
        Minor = 1,
        Notable = 2,
        Keystone = 3
    }

    public enum AtlasStatType
    {
        // Warfare
        MeleeDamage = 0,
        RangedDamage,
        MeleeHitChance,
        MeleeDodgeChance,
        ShootingAccuracy,
        AimingSpeed,
        RangedCooldown,
        ArmorSharp,
        ArmorBlunt,

        // Craft & Industry
        WorkSpeedGlobal,
        GeneralLaborSpeed,
        ConstructionSpeed,
        ConstructSuccessChance,
        MiningSpeed,
        MiningYield,
        SmeltingSpeed,
        TailoringSpeed,

        // Arcane & Science (includes RWoM mechanics)
        ResearchSpeed,
        GlobalLearningFactor,
        ManaRegen,
        MaxMana,
        StaminaRegen,
        MaxStamina,
        ClassXpGain,
        PsychicSensitivity,

        // Vitality & Sustenance
        SleepFallReduction,
        SleepRecoverySpeed,
        HungerRateReduction,
        MoveSpeed,
        CarryingCapacity,
        ColdTolerance,
        HeatTolerance,

        // Nature & Harvest
        PlantGrowthSpeed,
        PlantWorkSpeed,
        PlantHarvestYield,
        TameAnimalChance,
        TrainAnimalChance,
        AnimalGatherYield,
        ButcheryEfficiency,

        // Medicine & Sanctuary
        MedicalTendSpeed,
        MedicalTendQuality,
        ImmunityGainSpeed,
        InjuryHealingFactor,
        SurgerySuccessChance,
        MentalBreakThreshold,
        ToxicResistance,

        Count
    }

    public readonly struct AtlasModifier
    {
        public readonly AtlasStatType Stat;
        public readonly float Value; // fractional bonus (e.g. 0.02f = +2%) or flat for temperature/capacity

        public AtlasModifier(AtlasStatType stat, float value)
        {
            Stat = stat;
            Value = value;
        }

        public string FormatLine()
        {
            string label = AtlasLocalization.StatLabel(Stat);
            if (Stat == AtlasStatType.ColdTolerance || Stat == AtlasStatType.HeatTolerance)
                return $"+{Value:0.#}°C {label}";
            if (Stat == AtlasStatType.CarryingCapacity)
                return $"+{Value:0.#} {label}";
            float pct = Value * 100f;
            return $"+{pct:0.#}% {label}";
        }
    }

    public sealed class AtlasClusterPlacement
    {
        public AtlasClusterSpec Spec;
        public Vector2 CenterPos;
        public Vector2 TitlePos;
        public float OrbitAngleDeg;
        public string AnchorNodeId;
        public string EntryNodeId;

        public string Label => AtlasLocalization.SafeCanTranslate(Spec?.LabelKey)
            ? Spec.LabelKey.Translate().Resolve()
            : (Spec?.FallbackLabel ?? Spec?.Id ?? string.Empty);
    }

    public sealed class AtlasNode
    {
        public string Id;
        public AtlasBranch Branch;
        public AtlasNodeTier Tier;
        public string LabelKey;
        public string FallbackLabel;
        public Vector2 Pos;
        public int Cost;
        public string ClusterId;
        public Color? CustomColor;
        public bool IsStandaloneEntry;
        public readonly List<AtlasModifier> Modifiers = new List<AtlasModifier>();
        public readonly List<AtlasExternalStatMod> ExternalStatModifiers = new List<AtlasExternalStatMod>();
        public readonly List<AtlasCustomEffectMod> CustomModifiers = new List<AtlasCustomEffectMod>();
        public readonly List<string> Neighbors = new List<string>();

        public string Label => AtlasLocalization.SafeCanTranslate(LabelKey)
            ? LabelKey.Translate().Resolve()
            : FallbackLabel;

        public Color DisplayColor => CustomColor ?? AtlasLocalization.BranchColor(Branch);

        public float Radius => Tier == AtlasNodeTier.Origin ? 34f
            : Tier == AtlasNodeTier.Keystone ? 27f
            : Tier == AtlasNodeTier.Notable ? 20f
            : 13f;

        public IEnumerable<string> FormatAllModifierLines()
        {
            for (int i = 0; i < Modifiers.Count; i++)
                yield return Modifiers[i].FormatLine();
            for (int i = 0; i < ExternalStatModifiers.Count; i++)
                yield return AtlasLocalization.FormatExternalStatLine(ExternalStatModifiers[i]);
            for (int i = 0; i < CustomModifiers.Count; i++)
                yield return AtlasLocalization.FormatCustomEffectLine(CustomModifiers[i]);
        }
    }

    public static class AtlasLocalization
    {
        internal static bool SafeCanTranslate(string key)
            => !string.IsNullOrEmpty(key) && LanguageDatabase.activeLanguage != null && key.CanTranslate();

        public static Color BranchColor(AtlasBranch branch)
        {
            switch (branch)
            {
                case AtlasBranch.Warfare:  return new Color(0.88f, 0.32f, 0.32f);
                case AtlasBranch.Craft:    return new Color(0.90f, 0.64f, 0.24f);
                case AtlasBranch.Arcane:   return new Color(0.64f, 0.44f, 0.98f);
                case AtlasBranch.Vitality: return new Color(0.24f, 0.80f, 0.72f);
                case AtlasBranch.Nature:   return new Color(0.34f, 0.80f, 0.40f);
                case AtlasBranch.Medicine: return new Color(0.34f, 0.68f, 0.94f);
                default:                   return new Color(0.95f, 0.86f, 0.56f);
            }
        }

        public static string BranchLabel(AtlasBranch branch)
        {
            string key = "TM_Atlas_Branch_" + branch;
            if (SafeCanTranslate(key)) return key.Translate().Resolve();
            switch (branch)
            {
                case AtlasBranch.Warfare:  return "Warfare";
                case AtlasBranch.Craft:    return "Craft";
                case AtlasBranch.Arcane:   return "Arcane & Science";
                case AtlasBranch.Vitality: return "Vitality";
                case AtlasBranch.Nature:   return "Nature";
                case AtlasBranch.Medicine: return "Medicine";
                default:                   return "Colony Heart";
            }
        }

        public static string StatLabel(AtlasStatType stat)
        {
            string key = "TM_Atlas_Stat_" + stat;
            if (SafeCanTranslate(key)) return key.Translate().Resolve();
            switch (stat)
            {
                case AtlasStatType.MeleeDamage:           return "Melee Damage";
                case AtlasStatType.RangedDamage:          return "Ranged Damage";
                case AtlasStatType.MeleeHitChance:        return "Melee Hit Chance";
                case AtlasStatType.MeleeDodgeChance:      return "Melee Dodge Chance";
                case AtlasStatType.ShootingAccuracy:      return "Shooting Accuracy";
                case AtlasStatType.AimingSpeed:           return "Aiming Speed";
                case AtlasStatType.RangedCooldown:        return "Ranged Cooldown Speed";
                case AtlasStatType.ArmorSharp:            return "Sharp Armor";
                case AtlasStatType.ArmorBlunt:            return "Blunt Armor";
                case AtlasStatType.WorkSpeedGlobal:       return "Global Work Speed";
                case AtlasStatType.GeneralLaborSpeed:     return "Crafting & Labor Speed";
                case AtlasStatType.ConstructionSpeed:     return "Construction Speed";
                case AtlasStatType.ConstructSuccessChance:return "Construction Success";
                case AtlasStatType.MiningSpeed:           return "Mining Speed";
                case AtlasStatType.MiningYield:           return "Mining Yield";
                case AtlasStatType.SmeltingSpeed:         return "Smelting Speed";
                case AtlasStatType.TailoringSpeed:        return "Tailoring Speed";
                case AtlasStatType.ResearchSpeed:         return "Research Speed";
                case AtlasStatType.GlobalLearningFactor:  return "Learning Speed";
                case AtlasStatType.ManaRegen:             return "Mana Regeneration";
                case AtlasStatType.MaxMana:               return "Maximum Mana";
                case AtlasStatType.StaminaRegen:          return "Stamina Regeneration";
                case AtlasStatType.MaxStamina:            return "Maximum Stamina";
                case AtlasStatType.ClassXpGain:           return "Class Experience Gain";
                case AtlasStatType.PsychicSensitivity:    return "Psychic Resonance";
                case AtlasStatType.SleepFallReduction:    return "Slower Sleep Drain";
                case AtlasStatType.SleepRecoverySpeed:    return "Faster Sleep Recovery";
                case AtlasStatType.HungerRateReduction:   return "Slower Hunger Drain";
                case AtlasStatType.MoveSpeed:             return "Movement Speed";
                case AtlasStatType.CarryingCapacity:      return "Carry Capacity";
                case AtlasStatType.ColdTolerance:         return "Cold Tolerance";
                case AtlasStatType.HeatTolerance:         return "Heat Tolerance";
                case AtlasStatType.PlantGrowthSpeed:      return "Colony Plant Growth Speed";
                case AtlasStatType.PlantWorkSpeed:        return "Plant Work Speed";
                case AtlasStatType.PlantHarvestYield:     return "Plant Harvest Yield";
                case AtlasStatType.TameAnimalChance:      return "Animal Taming Chance";
                case AtlasStatType.TrainAnimalChance:     return "Animal Training Chance";
                case AtlasStatType.AnimalGatherYield:     return "Animal Gather Yield";
                case AtlasStatType.ButcheryEfficiency:    return "Butchery Yield";
                case AtlasStatType.MedicalTendSpeed:      return "Medical Tend Speed";
                case AtlasStatType.MedicalTendQuality:    return "Medical Tend Quality";
                case AtlasStatType.ImmunityGainSpeed:     return "Immunity Gain Speed";
                case AtlasStatType.InjuryHealingFactor:   return "Natural Healing Speed";
                case AtlasStatType.SurgerySuccessChance:  return "Surgery Success Chance";
                case AtlasStatType.MentalBreakThreshold:  return "Mental Composure";
                case AtlasStatType.ToxicResistance:       return "Toxic Resistance";
                default:                                  return stat.ToString();
            }
        }

        public static string ExternalStatLabel(AtlasExternalStatMod mod)
        {
            if (SafeCanTranslate(mod.LabelKey))
                return mod.LabelKey.Translate().Resolve();
            if (!string.IsNullOrEmpty(mod.FallbackLabel))
                return mod.FallbackLabel;
            var statDef = DefDatabase<StatDef>.GetNamedSilentFail(mod.StatDefName);
            if (statDef != null && !string.IsNullOrEmpty(statDef.label))
                return statDef.LabelCap.Resolve();
            return mod.StatDefName ?? string.Empty;
        }

        public static string FormatExternalStatLine(AtlasExternalStatMod mod)
        {
            string label = ExternalStatLabel(mod);
            if (mod.IsFlat)
                return $"+{mod.Value:0.#} {label}";
            return $"+{mod.Value * 100f:0.#}% {label}";
        }

        public static string CustomEffectLabel(AtlasCustomEffectMod mod)
        {
            if (SafeCanTranslate(mod.LabelKey))
                return mod.LabelKey.Translate().Resolve();
            return !string.IsNullOrEmpty(mod.FallbackLabel) ? mod.FallbackLabel : (mod.EffectId ?? string.Empty);
        }

        public static string FormatCustomEffectLine(AtlasCustomEffectMod mod)
        {
            string label = CustomEffectLabel(mod);
            if (mod.IsFlat)
                return $"+{mod.Value:0.#} {label}";
            return $"+{mod.Value * 100f:0.#}% {label}";
        }
    }
}
