using System;
using System.Collections.Generic;
using RimWorld;
using TorannMagic.AetherFlow;
using TorannMagic.Factions;
using UnityEngine;
using Verse;

namespace TorannMagic
{
    /// <summary>
    /// Centralized, easy-to-understand resistance and layered defense resolution for RWoM.
    ///
    /// Core rules:
    /// - TM_ArcaneResistance (real RimWorld StatDef) works on ANY pawn, animal, creature, golem, or apparel.
    ///   50% Arcane Resistance => -50% spell effect hit chance AND -50% magic/elemental damage taken.
    /// - ArmorRating_Alignment ("Armor - Harmony") handles Light/Dark armor rolls via vanilla RimWorld armor.
    /// - PsychicSensitivity affects only spell-effect resist (up to +/-25%), never magic damage reduction.
    /// - Optional AetherFlow modifiers strictly no-op when Settings.Instance.enableAetherFlow is false.
    /// - Defense pipeline order is deterministic:
    ///     Layer 0: Immunities & reflection
    ///     Layer 1: Damage multipliers (vulnerabilities, Burning Fury, Arcane Resistance & Aether)
    ///     Layer 2: Free evasions / blocks / deflections (never waste a charge/resource shield first)
    ///     Layer 3: Flat reductions & charge/resource shields
    /// </summary>
    public static class DefenseResolution
    {
        public const string ArcaneResistanceStatDefName = "TM_ArcaneResistance";
        public const float MinArcaneResMultiplier = 0.10f;
        public const float MaxArcaneResMultiplier = 5.00f;
        public const float MinSpellSuccessChance = 0.10f;
        public const float MaxSpellSuccessChance = 1.00f;
        public const float MinDamageResistance = -0.50f;
        public const float MaxDamageResistance = 0.80f;
        public const float MinEffectResistance = -0.50f;
        public const float MaxEffectResistance = 0.90f;
        public const float MinAetherResOffset = -0.12f;
        public const float MaxAetherResOffset = 0.15f;

        private static StatDef cachedArcaneResStat;
        private static int cachedStatDefCount = -1;

        private static readonly HashSet<string> ExplicitPhysicalDamageDefs = new HashSet<string>(StringComparer.Ordinal)
        {
            "TM_Headshot",
            "TM_Cleave",
            "TM_Whirlwind",
            "TM_Arrow",
            "TM_Shrapnel",
            "TM_CQC",
            "TM_BreachingCharge",
            "TM_GrapplingHook",
            "TM_DisablingShot",
            "TM_Tranquilizer",
            "TM_PhaseStrike",
            "TM_DisablingBlow",
            "TM_PersonnelBombDD",
            "TM_Dismember",
            "TM_PartRemoval",
            "TM_ChiFist",
            "TM_DragonStrike",
            "TM_TigerStrike"
        };

        private static readonly HashSet<string> ExplicitMagicDamageDefs = new HashSet<string>(StringComparer.Ordinal)
        {
            "TM_Arcane",
            "TM_BlazingPower",
            "TM_Holy",
            "TM_Shadow",
            "TM_ChiBurn",
            "TM_PsionicInjury",
            "TM_Spirit",
            "TM_Death",
            "TM_Torment",
            "TM_DeathBolt",
            "TM_CorpseExplosion",
            "TM_Overwhelm",
            "TM_MagicMissile",
            "TM_MagicMissile_Weak",
            "TM_ManaMine",
            "TM_Fireball_I",
            "TM_Fireball_II",
            "TM_Fireball_III",
            "TM_Firestorm_Tiny",
            "TM_Firestorm_Small",
            "TM_Firestorm_Large",
            "TM_HailDD",
            "TM_Blizzard_Small",
            "TM_Blizzard_Large",
            "TM_Lightning",
            "TM_LightningCloud",
            "FrostRay",
            "Snowball",
            "Iceshard",
            "Firebolt",
            "TM_ArcaneSpectre",
            "TM_ElectricalBurn",
            "TM_BloodyCut",
            "TM_BloodBurn",
            "TM_Enchanted_Fire",
            "TM_Enchanted_Ice",
            "TM_BurningLight",
            "TM_PainDD",
            "TM_DistortionDD",
            "TM_DecayDD",
            "TM_SymbiosisDD",
            "TM_FreezingWindsDD",
            "TM_Poison",
            "TM_Toxin"
        };

        public static StatDef ArcaneResistanceStat
        {
            get
            {
                int count = DefDatabase<StatDef>.DefCount;
                if (cachedArcaneResStat == null || cachedStatDefCount != count)
                {
                    cachedStatDefCount = count;
                    cachedArcaneResStat = DefDatabase<StatDef>.GetNamedSilentFail(ArcaneResistanceStatDefName);
                }
                return cachedArcaneResStat;
            }
        }

        public static float ClampArcaneResMultiplier(float raw)
        {
            return Mathf.Clamp(raw, MinArcaneResMultiplier, MaxArcaneResMultiplier);
        }

        /// <summary>
        /// Returns true only for magical, elemental, or alignment damage that Arcane Resistance should mitigate.
        /// Explicitly excludes physical martial/ranged skills even when their defName starts with "TM_".
        /// </summary>
        public static bool IsMagicDamageForResistance(DamageDef def)
        {
            if (def == null || string.IsNullOrEmpty(def.defName))
                return false;

            if (ExplicitPhysicalDamageDefs.Contains(def.defName))
                return false;

            if (def.armorCategory != null &&
                (def.armorCategory == TorannMagicDefOf.Dark || def.armorCategory == TorannMagicDefOf.Light))
            {
                return true;
            }

            return ExplicitMagicDamageDefs.Contains(def.defName);
        }

        /// <summary>
        /// Reads the patchable TM_ArcaneResistance StatDef from any pawn, animal, creature, or apparel.
        /// </summary>
        public static float GetArcaneResistanceStatValue(Pawn pawn)
        {
            if (pawn?.def == null)
                return 0f;

            StatDef stat = ArcaneResistanceStat;
            if (stat == null)
                return 0f;

            try
            {
                if (stat.workerClass != null && stat.Worker != null)
                {
                    return pawn.GetStatValue(stat, true);
                }
            }
            catch
            {
                // Headless or partially initialized mock pawn fallback: read raw statBases directly.
            }

            return pawn.def.statBases != null ? pawn.def.statBases.GetStatValueFromList(stat, 0f) : 0f;
        }

        /// <summary>
        /// Reads the legacy/comp arcaneRes bonus (enchantments, implants, serum, class passives).
        /// Does not include PsychicSensitivity (handled separately for spell effects only).
        /// </summary>
        public static float GetCompArcaneResistanceBonus(Pawn pawn)
        {
            if (pawn == null)
                return 0f;

            float bonus = 0f;
            CompAbilityUserMagic compMagic = pawn.GetCompAbilityUserMagic();
            if (compMagic != null)
            {
                bonus = compMagic.arcaneRes - 1f;
            }

            CompAbilityUserMight compMight = pawn.GetCompAbilityUserMight();
            if (compMight != null && Mathf.Approximately(bonus, 0f))
            {
                bonus = compMight.arcaneRes - 1f;
            }

            return bonus;
        }

        /// <summary>
        /// Psychic Sensitivity contributes up to +/-25% to spell-effect resistance (never to damage reduction).
        /// </summary>
        public static float GetPsychicEffectResistanceOffset(Pawn pawn)
        {
            if (pawn?.def == null || StatDefOf.PsychicSensitivity == null)
                return 0f;

            float psych = 1f;
            try
            {
                if (StatDefOf.PsychicSensitivity.workerClass != null && StatDefOf.PsychicSensitivity.Worker != null)
                    psych = pawn.GetStatValue(StatDefOf.PsychicSensitivity, false);
                else if (pawn.def.statBases != null)
                    psych = pawn.def.statBases.GetStatValueFromList(StatDefOf.PsychicSensitivity, 1f);
            }
            catch
            {
                psych = pawn.def.statBases != null
                    ? pawn.def.statBases.GetStatValueFromList(StatDefOf.PsychicSensitivity, 1f)
                    : 1f;
            }

            return Mathf.Clamp((1f - psych) * 0.25f, -0.25f, 0.25f);
        }

        /// <summary>
        /// Pure calculation for optional local AetherFlow arcane resistance offset.
        /// </summary>
        public static float ComputeAetherResistanceOffset(LocalAetherCellSample sample)
        {
            float densityOffset = 0f;
            if (sample.Density > 1f)
            {
                densityOffset = Mathf.Clamp((sample.Density - 1f) * 0.06f, 0f, 0.08f);
            }
            else if (sample.Density < 0.6f)
            {
                densityOffset = Mathf.Clamp((sample.Density - 0.6f) * 0.12f, -0.08f, 0f);
            }

            int dominant = sample.DominantImpurity(out float strength);
            float impurityOffset = 0f;
            switch (dominant)
            {
                case -1: // Pure mana
                    if (sample.Density >= 1.1f)
                        impurityOffset = 0.04f;
                    break;
                case 0: // Necrotic miasma (handled via Light/Dark damage multiplier)
                    impurityOffset = 0f;
                    break;
                case 1: // Wild surge disrupts wards slightly
                    impurityOffset = -0.06f * strength;
                    break;
                case 2: // Anima grace reinforces natural wards
                    impurityOffset = 0.08f * strength;
                    break;
                case 3: // Void haze dampens arcane effects
                    impurityOffset = 0.10f * strength;
                    break;
            }

            return Mathf.Clamp(densityOffset + impurityOffset, MinAetherResOffset, MaxAetherResOffset);
        }

        /// <summary>
        /// Pure calculation for optional local AetherFlow Light/Dark damage multiplier.
        /// </summary>
        public static float ComputeAetherDamageMultiplier(LocalAetherCellSample sample, DamageDef def)
        {
            if (def == null || !IsMagicDamageForResistance(def))
                return 1f;

            bool isDark = def.armorCategory != null && def.armorCategory == TorannMagicDefOf.Dark;
            bool isLight = def.armorCategory != null && def.armorCategory == TorannMagicDefOf.Light;
            if (!isDark && !isLight)
                return 1f;

            int dominant = sample.DominantImpurity(out float strength);
            float mult = 1f;
            switch (dominant)
            {
                case -1: // Pure mana slightly favors Light resistance over Dark
                    if (sample.Density >= 1.1f)
                        mult = isLight ? 0.95f : 1.05f;
                    break;
                case 0: // Necrotic miasma dampens Dark, weakens vs Light
                    mult = isDark ? (1f - (0.12f * strength)) : (1f + (0.08f * strength));
                    break;
                case 3: // Void haze dampens Dark magic
                    if (isDark)
                        mult = 1f - (0.12f * strength);
                    break;
            }

            return Mathf.Clamp(mult, 0.85f, 1.15f);
        }

        /// <summary>
        /// Returns 0 when AetherFlow is disabled or unavailable.
        /// </summary>
        public static float GetAetherResistanceOffset(Pawn pawn)
        {
            if (!AetherFlowToggleUtility.IsEnabled || pawn?.Map == null || !pawn.Spawned)
                return 0f;

            MapComponent_AetherFlow flow = MapComponent_AetherFlow.For(pawn.Map);
            if (flow == null)
                return 0f;

            return ComputeAetherResistanceOffset(flow.SampleCell(pawn.Position));
        }

        /// <summary>
        /// Returns 1 when AetherFlow is disabled or unavailable.
        /// </summary>
        public static float GetAetherDamageMultiplier(Pawn pawn, DamageDef def)
        {
            if (!AetherFlowToggleUtility.IsEnabled || pawn?.Map == null || !pawn.Spawned || def == null)
                return 1f;

            MapComponent_AetherFlow flow = MapComponent_AetherFlow.For(pawn.Map);
            if (flow == null)
                return 1f;

            return ComputeAetherDamageMultiplier(flow.SampleCell(pawn.Position), def);
        }

        /// <summary>
        /// Unified arcane resistance used for spell-effect checks (TM_Calc.GetArcaneResistance).
        /// </summary>
        public static float GetTotalArcaneResistance(
            Pawn pawn,
            bool includePsychicSensitivity,
            bool includeConsciousness = true,
            bool includeAether = true)
        {
            if (pawn == null)
                return 0f;

            float res = GetArcaneResistanceStatValue(pawn);
            res += GetCompArcaneResistanceBonus(pawn);

            if (includePsychicSensitivity)
                res += GetPsychicEffectResistanceOffset(pawn);

            if (includeConsciousness && pawn.health?.capacities != null)
                res += pawn.health.capacities.GetLevel(PawnCapacityDefOf.Consciousness) - 1f;

            res += MageHunterSuppression.EquipmentResistance(pawn);

            if (includeAether)
                res += GetAetherResistanceOffset(pawn);

            return Mathf.Clamp(res, MinEffectResistance, MaxEffectResistance);
        }

        /// <summary>
        /// Unified arcane resistance used for incoming magic damage reduction.
        /// Excludes PsychicSensitivity and Consciousness so physical foil helmets and injuries do not distort Fireball damage.
        /// </summary>
        public static float GetArcaneResistanceForDamage(Pawn pawn, bool includeAether = true)
        {
            if (pawn == null)
                return 0f;

            float res = GetArcaneResistanceStatValue(pawn);
            res += GetCompArcaneResistanceBonus(pawn);
            res += MageHunterSuppression.EquipmentResistance(pawn);

            if (includeAether)
                res += GetAetherResistanceOffset(pawn);

            return Mathf.Clamp(res, MinDamageResistance, MaxDamageResistance);
        }

        /// <summary>
        /// Spell Hit Chance = 100% - Target Arcane Resistance + 50% of Caster Spell Power Bonus (clamped 10%..100%).
        /// Ensures ordinary resistances meaningfully reduce spell hit rates instead of being instantly negated by spell power.
        /// </summary>
        public static float ComputeSpellSuccessChance(float penetration, float resistance)
        {
            float penFactor = penetration * 0.5f;
            return Mathf.Clamp(1f + penFactor - resistance, MinSpellSuccessChance, MaxSpellSuccessChance);
        }

        /// <summary>
        /// Pure damage scaling helper for unit testing and runtime mitigation.
        /// </summary>
        public static float ComputeMagicDamageMultiplier(float damageResistance, float aetherDamageMultiplier)
        {
            float clampedRes = Mathf.Clamp(damageResistance, MinDamageResistance, MaxDamageResistance);
            float clampedAether = Mathf.Clamp(aetherDamageMultiplier, 0.85f, 1.15f);
            return Mathf.Clamp((1f - clampedRes) * clampedAether, 0.15f, 1.50f);
        }

        /// <summary>
        /// Applies Arcane Resistance and optional AetherFlow Light/Dark modifiers to incoming magical damage.
        /// Works for ALL pawns, animals, creatures, demons, elementals, and golems without requiring magic/might comps or hediffs.
        /// Returns true if damage was reduced to 0 (fully absorbed).
        /// </summary>
        public static bool ApplyArcaneResistanceToDamage(Pawn target, ref DamageInfo dinfo)
        {
            if (target == null || dinfo.Def == null || dinfo.Amount <= 0f)
                return false;

            if (!IsMagicDamageForResistance(dinfo.Def))
                return false;

            float res = GetArcaneResistanceForDamage(target, includeAether: true);
            float aetherMult = GetAetherDamageMultiplier(target, dinfo.Def);
            float totalMult = ComputeMagicDamageMultiplier(res, aetherMult);

            if (Mathf.Approximately(totalMult, 1f))
                return false;

            float actualDmg = dinfo.Amount * totalMult;
            if (actualDmg <= 0f)
            {
                dinfo.SetAmount(0f);
                return true;
            }

            dinfo.SetAmount(actualDmg);
            return false;
        }
    }
}
