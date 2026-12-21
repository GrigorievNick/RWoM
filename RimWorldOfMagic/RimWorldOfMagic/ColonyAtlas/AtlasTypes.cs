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

        public string FormatLine(float multiplier = 1f)
        {
            string label = AtlasLocalization.StatLabel(Stat);
            float scaled = Value * multiplier;
            if (Stat == AtlasStatType.ColdTolerance || Stat == AtlasStatType.HeatTolerance)
                return $"+{scaled:0.##}°C {label}";
            if (Stat == AtlasStatType.CarryingCapacity)
                return $"+{scaled:0.##} {label}";
            float pct = scaled * 100f;
            return $"+{pct:0.##}% {label}";
        }

        public string FormatTransitionLine(float currentMultiplier, float nextMultiplier)
        {
            string label = AtlasLocalization.StatLabel(Stat);
            float cur = Value * currentMultiplier;
            float nxt = Value * nextMultiplier;
            if (Stat == AtlasStatType.ColdTolerance || Stat == AtlasStatType.HeatTolerance)
                return $"+{cur:0.##}°C → +{nxt:0.##}°C {label}";
            if (Stat == AtlasStatType.CarryingCapacity)
                return $"+{cur:0.##} → +{nxt:0.##} {label}";
            return $"+{cur * 100f:0.##}% → +{nxt * 100f:0.##}% {label}";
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
        public int RingTier;
        public string SubBranchId;
        public string ClusterId;
        public Color? CustomColor;
        public bool IsStandaloneEntry;
        public readonly List<AtlasModifier> Modifiers = new List<AtlasModifier>();
        public readonly List<AtlasExternalStatMod> ExternalStatModifiers = new List<AtlasExternalStatMod>();
        public readonly List<AtlasCustomEffectMod> CustomModifiers = new List<AtlasCustomEffectMod>();
        public readonly List<string> Neighbors = new List<string>();

        public bool RequiresAetherCodexForStep(int currentLevel)
            => Tier != AtlasNodeTier.Origin && (currentLevel >= 1 || RingTier >= 2 || !string.IsNullOrEmpty(ClusterId));

        public bool RequiresSubCore => !string.IsNullOrEmpty(SubBranchId);

        public int HeartLoadPerLevel
        {
            get
            {
                switch (Tier)
                {
                    case AtlasNodeTier.Minor:    return 1;
                    case AtlasNodeTier.Notable:  return 3;
                    case AtlasNodeTier.Keystone: return 8;
                    default:                     return 0;
                }
            }
        }

        public string Label => AtlasLocalization.SafeCanTranslate(LabelKey)
            ? LabelKey.Translate().Resolve()
            : FallbackLabel;

        public Color DisplayColor => CustomColor ?? AtlasLocalization.BranchColor(Branch);

        public const float AdditionalLevelBonusStep = 0.5f;

        public static int MaxAdditionalLevelsForTier(AtlasNodeTier tier)
        {
            switch (tier)
            {
                case AtlasNodeTier.Minor:    return 5;
                case AtlasNodeTier.Notable:  return 4;
                case AtlasNodeTier.Keystone: return 3;
                default:                     return 0;
            }
        }

        public static int MaxLevelForTier(AtlasNodeTier tier)
            => 1 + MaxAdditionalLevelsForTier(tier);

        public static float BonusMultiplierForLevel(int level)
            => level <= 0 ? 0f : 1f + AdditionalLevelBonusStep * (level - 1);

        public int MaxAdditionalLevels => MaxAdditionalLevelsForTier(Tier);
        public int MaxLevel => MaxLevelForTier(Tier);

        public int GetCostForNextLevel(int currentLevel)
        {
            if (Tier == AtlasNodeTier.Origin || currentLevel < 0 || currentLevel >= MaxLevel)
                return 0;
            int baseCost = Math.Max(1, Cost);
            return baseCost * (1 << currentLevel);
        }

        public int GetCumulativeCostForLevel(int targetLevel)
        {
            if (Tier == AtlasNodeTier.Origin || targetLevel <= 0)
                return 0;
            int clamped = Math.Min(targetLevel, MaxLevel);
            int baseCost = Math.Max(1, Cost);
            return baseCost * ((1 << clamped) - 1);
        }

        public float Radius => Tier == AtlasNodeTier.Origin ? 34f
            : Tier == AtlasNodeTier.Keystone ? 27f
            : Tier == AtlasNodeTier.Notable ? 20f
            : 13f;

        public IEnumerable<string> FormatAllModifierLines(float multiplier = 1f)
        {
            for (int i = 0; i < Modifiers.Count; i++)
                yield return Modifiers[i].FormatLine(multiplier);
            for (int i = 0; i < ExternalStatModifiers.Count; i++)
                yield return AtlasLocalization.FormatExternalStatLine(ExternalStatModifiers[i], multiplier);
            for (int i = 0; i < CustomModifiers.Count; i++)
                yield return AtlasLocalization.FormatCustomEffectLine(CustomModifiers[i], multiplier);
        }

        public IEnumerable<string> FormatModifierTransitionLines(int currentLevel, int nextLevel)
        {
            float curMult = BonusMultiplierForLevel(currentLevel);
            float nxtMult = BonusMultiplierForLevel(nextLevel);
            for (int i = 0; i < Modifiers.Count; i++)
                yield return Modifiers[i].FormatTransitionLine(curMult, nxtMult);
            for (int i = 0; i < ExternalStatModifiers.Count; i++)
                yield return AtlasLocalization.FormatExternalStatTransitionLine(ExternalStatModifiers[i], curMult, nxtMult);
            for (int i = 0; i < CustomModifiers.Count; i++)
                yield return AtlasLocalization.FormatCustomEffectTransitionLine(CustomModifiers[i], curMult, nxtMult);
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

        public static string SubBranchLabel(string subBranchId)
        {
            if (string.IsNullOrEmpty(subBranchId)) return string.Empty;
            int sep = subBranchId.IndexOf('_');
            if (sep <= 0) return subBranchId;
            string prefix = subBranchId.Substring(0, sep);
            string wing = subBranchId.Substring(sep + 1);
            AtlasBranch br = PrefixToBranch(prefix);
            string wingKey = wing == "left" ? "TM_Atlas_SubBranch_Left"
                : wing == "right" ? "TM_Atlas_SubBranch_Right"
                : "TM_Atlas_SubBranch_Center";
            string wingFallback = wing == "left" ? "Left Sub-Branch"
                : wing == "right" ? "Right Sub-Branch"
                : "Central Sub-Branch";
            string wingText = SafeCanTranslate(wingKey) ? wingKey.Translate().Resolve() : wingFallback;
            return $"{BranchLabel(br)} — {wingText}";
        }

        public static AtlasBranch PrefixToBranch(string prefix)
        {
            switch (prefix)
            {
                case "war": return AtlasBranch.Warfare;
                case "crf": return AtlasBranch.Craft;
                case "arc": return AtlasBranch.Arcane;
                case "vit": return AtlasBranch.Vitality;
                case "nat": return AtlasBranch.Nature;
                case "med": return AtlasBranch.Medicine;
                default:    return AtlasBranch.Origin;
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

        public static string FormatExternalStatLine(AtlasExternalStatMod mod, float multiplier = 1f)
        {
            string label = ExternalStatLabel(mod);
            float scaled = mod.Value * multiplier;
            if (mod.IsFlat)
                return $"+{scaled:0.##} {label}";
            return $"+{scaled * 100f:0.##}% {label}";
        }

        public static string FormatExternalStatTransitionLine(AtlasExternalStatMod mod, float currentMultiplier, float nextMultiplier)
        {
            string label = ExternalStatLabel(mod);
            float cur = mod.Value * currentMultiplier;
            float nxt = mod.Value * nextMultiplier;
            if (mod.IsFlat)
                return $"+{cur:0.##} → +{nxt:0.##} {label}";
            return $"+{cur * 100f:0.##}% → +{nxt * 100f:0.##}% {label}";
        }

        public static string CustomEffectLabel(AtlasCustomEffectMod mod)
        {
            if (SafeCanTranslate(mod.LabelKey))
                return mod.LabelKey.Translate().Resolve();
            return !string.IsNullOrEmpty(mod.FallbackLabel) ? mod.FallbackLabel : (mod.EffectId ?? string.Empty);
        }

        public static string FormatCustomEffectLine(AtlasCustomEffectMod mod, float multiplier = 1f)
        {
            string label = CustomEffectLabel(mod);
            float scaled = mod.Value * multiplier;
            if (mod.IsFlat)
                return $"+{scaled:0.##} {label}";
            return $"+{scaled * 100f:0.##}% {label}";
        }

        public static string FormatCustomEffectTransitionLine(AtlasCustomEffectMod mod, float currentMultiplier, float nextMultiplier)
        {
            string label = CustomEffectLabel(mod);
            float cur = mod.Value * currentMultiplier;
            float nxt = mod.Value * nextMultiplier;
            if (mod.IsFlat)
                return $"+{cur:0.##} → +{nxt:0.##} {label}";
            return $"+{cur * 100f:0.##}% → +{nxt * 100f:0.##}% {label}";
        }
    }
}
