using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using TorannMagic.Core.Atlas;
using UnityEngine;
using Verse;

namespace TorannMagic.ColonyAtlas
{
    public enum AtlasStatApplyMode
    {
        FactorAdd,       // val *= (1 + bonus)
        FactorInverse,   // val /= (1 + bonus)  (e.g. AimingDelayFactor, RangedCooldownFactor)
        OffsetAdd,       // val += bonus        (e.g. Armor, CarryingCapacity, HeatTolerance)
        OffsetSubtract   // val -= bonus        (e.g. ColdTolerance, MentalBreakThreshold)
    }

    public sealed class StatPart_ColonyAtlas : StatPart
    {
        public static float ArmorSharpScale = 1f;
        public static float ArmorBluntScale = 1f;

        public AtlasStatType atlasStat;
        public AtlasStatApplyMode mode;

        public StatPart_ColonyAtlas() { }

        public StatPart_ColonyAtlas(AtlasStatType stat, AtlasStatApplyMode applyMode)
        {
            atlasStat = stat;
            mode = applyMode;
        }

        private float EffectiveScale()
            => atlasStat == AtlasStatType.ArmorSharp ? ArmorSharpScale
                : atlasStat == AtlasStatType.ArmorBlunt ? ArmorBluntScale
                : 1f;

        internal static bool IsEligibleColonist(Pawn p)
        {
            return p != null
                && p.Faction != null
                && p.Faction.IsPlayer
                && p.RaceProps != null
                && p.RaceProps.Humanlike
                && !p.IsPrisoner
                && (Current.Game?.questManager == null || !p.IsQuestLodger());
        }

        internal static bool IsEligibleTamedAnimal(Pawn p)
        {
            return p != null
                && p.Faction != null
                && p.Faction.IsPlayer
                && p.RaceProps != null
                && p.RaceProps.Animal;
        }

        internal static bool MatchesTarget(Pawn p, AtlasExternalStatTarget target)
        {
            switch (target)
            {
                case AtlasExternalStatTarget.Colonists:
                    return IsEligibleColonist(p);
                case AtlasExternalStatTarget.TamedAnimals:
                    return IsEligibleTamedAnimal(p);
                case AtlasExternalStatTarget.ColonistsAndTamedAnimals:
                    return IsEligibleColonist(p) || IsEligibleTamedAnimal(p);
                default:
                    return false;
            }
        }

        private static bool AppliesTo(StatRequest req)
        {
            return req.HasThing && req.Thing is Pawn p && IsEligibleColonist(p);
        }

        public override void TransformValue(StatRequest req, ref float val)
        {
            if (!req.HasThing || !(req.Thing is Pawn p)) return;
            var atlas = GameComponent_ColonyAtlas.Current;
            if (atlas == null || atlas.UnlockedCount == 0) return;
            float scale = EffectiveScale();
            float bonus = atlas.GetBonus(atlasStat) * scale;
            if (bonus <= 0.0001f || !IsEligibleColonist(p)) return;

            switch (mode)
            {
                case AtlasStatApplyMode.FactorAdd:
                    val *= (1f + bonus);
                    break;
                case AtlasStatApplyMode.FactorInverse:
                    val /= (1f + bonus);
                    break;
                case AtlasStatApplyMode.OffsetAdd:
                    val += bonus;
                    break;
                case AtlasStatApplyMode.OffsetSubtract:
                    val -= bonus;
                    break;
            }
        }

        public override string ExplanationPart(StatRequest req)
        {
            if (!req.HasThing || !(req.Thing is Pawn p)) return null;
            var atlas = GameComponent_ColonyAtlas.Current;
            if (atlas == null || atlas.UnlockedCount == 0) return null;
            float scale = EffectiveScale();
            float bonus = atlas.GetBonus(atlasStat) * scale;
            if (bonus <= 0.0001f || !IsEligibleColonist(p)) return null;

            string title = "TM_Atlas_StatPartLabel".CanTranslate()
                ? "TM_Atlas_StatPartLabel".Translate().Resolve()
                : "Colony Atlas";

            switch (mode)
            {
                case AtlasStatApplyMode.FactorAdd:
                    return $"{title}: x{(1f + bonus):P0}";
                case AtlasStatApplyMode.FactorInverse:
                    return $"{title}: x{(1f / (1f + bonus)):P0}";
                case AtlasStatApplyMode.OffsetAdd:
                    if (atlasStat == AtlasStatType.HeatTolerance)
                        return $"{title}: +{bonus:0.#}°C";
                    if (atlasStat == AtlasStatType.CarryingCapacity)
                        return $"{title}: +{bonus:0.#}";
                    if ((atlasStat == AtlasStatType.ArmorSharp || atlasStat == AtlasStatType.ArmorBlunt) && scale > 1.01f)
                        return $"{title}: +{bonus:0.##} mm RHA";
                    return $"{title}: +{bonus:P1}";
                case AtlasStatApplyMode.OffsetSubtract:
                    if (atlasStat == AtlasStatType.ColdTolerance)
                        return $"{title}: -{bonus:0.#}°C";
                    return $"{title}: -{bonus:P1}";
                default:
                    return null;
            }
        }
    }

    public sealed class StatPart_ColonyAtlasWealth : StatPart
    {
        public const float SilverPerNoteSpent = 3f;
        public const float MaxWealthPerColonist = 450f;

        internal static bool IsEligibleForAtlasWealth(Pawn p, float currentVal)
        {
            if (currentVal <= 1f || !StatPart_ColonyAtlas.IsEligibleColonist(p))
                return false;
            if (TM_Calc.IsUndead(p) || p is TMPawnSummoned || p is Golems.TMPawnGolem)
                return false;
            if (p.IsShambler || p.IsGhoul)
                return false;
            if (ClassProgression.SpiritRebirthFormPolicy.IsEthereal(p))
                return false;
            var poly = p.GetComp<CompPolymorph>();
            if (poly != null && poly.Original != null)
                return false;
            return true;
        }

        public static float ComputeWealthOffset(int totalNotesSpent)
        {
            if (totalNotesSpent <= 0) return 0f;
            // Soft-capped diminishing curve so exponential multi-level Atlas node costs
            // never cause quadratic raid-wealth runaway across large colonies.
            int tier1 = Math.Min(totalNotesSpent, 60);
            int tier2 = Math.Min(Math.Max(0, totalNotesSpent - 60), 170);
            int tier3 = Math.Max(0, totalNotesSpent - 230);
            float offset = tier1 * SilverPerNoteSpent + tier2 * 1f + tier3 * 0.25f;
            return Mathf.Min(MaxWealthPerColonist, offset);
        }

        public override void TransformValue(StatRequest req, ref float val)
        {
            if (!req.HasThing || !(req.Thing is Pawn p)) return;
            var atlas = GameComponent_ColonyAtlas.Current;
            int totalInvestedUnits = atlas != null ? (atlas.TotalNotesSpent + atlas.TotalCodicesSpent * 2) : 0;
            if (atlas == null || totalInvestedUnits <= 0 || !IsEligibleForAtlasWealth(p, val)) return;
            val += ComputeWealthOffset(totalInvestedUnits);
        }

        public override string ExplanationPart(StatRequest req)
        {
            if (!req.HasThing || !(req.Thing is Pawn p)) return null;
            var atlas = GameComponent_ColonyAtlas.Current;
            int totalInvestedUnits = atlas != null ? (atlas.TotalNotesSpent + atlas.TotalCodicesSpent * 2) : 0;
            if (atlas == null || totalInvestedUnits <= 0) return null;
            float baseVal = p.def?.statBases != null && StatDefOf.MarketValue != null
                ? p.def.statBases.GetStatValueFromList(StatDefOf.MarketValue, 100f)
                : 100f;
            if (!IsEligibleForAtlasWealth(p, baseVal)) return null;
            float offset = ComputeWealthOffset(totalInvestedUnits);
            if (offset <= 0.5f) return null;
            string title = "TM_Atlas_StatPartLabel".CanTranslate()
                ? "TM_Atlas_StatPartLabel".Translate().Resolve()
                : "Colony Atlas";
            return $"{title}: +{offset:0}";
        }
    }

    public sealed class StatPart_ColonyAtlasExternal : StatPart
    {
        public string statDefName;
        public AtlasExternalStatMode mode;
        public AtlasExternalStatTarget target;
        public bool isFlat;

        public StatPart_ColonyAtlasExternal() { }

        public StatPart_ColonyAtlasExternal(string statDefName, AtlasExternalStatMode mode, AtlasExternalStatTarget target, bool isFlat)
        {
            this.statDefName = statDefName;
            this.mode = mode;
            this.target = target;
            this.isFlat = isFlat;
        }

        private bool AppliesTo(StatRequest req)
            => req.HasThing && req.Thing is Pawn p && StatPart_ColonyAtlas.MatchesTarget(p, target);

        public override void TransformValue(StatRequest req, ref float val)
        {
            if (!req.HasThing || !(req.Thing is Pawn p)) return;
            var atlas = GameComponent_ColonyAtlas.Current;
            if (atlas == null || atlas.UnlockedCount == 0) return;
            float bonus = atlas.GetExternalStatBonus(statDefName, mode, target);
            if (bonus <= 0.0001f || !StatPart_ColonyAtlas.MatchesTarget(p, target)) return;

            switch (mode)
            {
                case AtlasExternalStatMode.FactorAdd:
                    val *= (1f + bonus);
                    break;
                case AtlasExternalStatMode.FactorInverse:
                    val /= (1f + bonus);
                    break;
                case AtlasExternalStatMode.OffsetAdd:
                    val += bonus;
                    break;
                case AtlasExternalStatMode.OffsetSubtract:
                    val -= bonus;
                    break;
            }
        }

        public override string ExplanationPart(StatRequest req)
        {
            if (!req.HasThing || !(req.Thing is Pawn p)) return null;
            var atlas = GameComponent_ColonyAtlas.Current;
            if (atlas == null || atlas.UnlockedCount == 0) return null;
            float bonus = atlas.GetExternalStatBonus(statDefName, mode, target);
            if (bonus <= 0.0001f || !StatPart_ColonyAtlas.MatchesTarget(p, target)) return null;

            string title = "TM_Atlas_StatPartLabel".CanTranslate()
                ? "TM_Atlas_StatPartLabel".Translate().Resolve()
                : "Colony Atlas";

            switch (mode)
            {
                case AtlasExternalStatMode.FactorAdd:
                    return $"{title}: x{(1f + bonus):P0}";
                case AtlasExternalStatMode.FactorInverse:
                    return $"{title}: x{(1f / (1f + bonus)):P0}";
                case AtlasExternalStatMode.OffsetAdd:
                    return isFlat ? $"{title}: +{bonus:0.#}" : $"{title}: +{bonus:P1}";
                case AtlasExternalStatMode.OffsetSubtract:
                    return isFlat ? $"{title}: -{bonus:0.#}" : $"{title}: -{bonus:P1}";
                default:
                    return null;
            }
        }
    }

    [StaticConstructorOnStartup]
    public static class ColonyAtlasStartup
    {
        private static readonly HashSet<StatDef> PatchedStats = new HashSet<StatDef>();

        static ColonyAtlasStartup()
        {
            try
            {
                GameComponent_ColonyAtlas.WireCoreBridge();
                ColonyAtlasGraph.EnsureInitialized();
                InjectStatParts();
                InjectExternalClusterStatParts();
                AtlasClusterRegistry.OnClustersChanged += InjectExternalClusterStatParts;
                AtlasClusterRegistry.OnAtlasStateChanged += InvalidatePatchedStatCaches;
                ApplyHarmonyPatches();
            }
            catch (Exception ex)
            {
                Log.Error($"[RWoM ColonyAtlas] Initialization failed: {ex}");
            }
        }

        private static void RegisterPatchedStat(StatDef statDef, StatPart part)
        {
            part.parentStat = statDef;
            statDef.parts.Add(part);
            PatchedStats.Add(statDef);
            if (statDef.immutable)
            {
                statDef.immutable = false;
                if (statDef.workerClass != null)
                    statDef.Worker?.SetCacheability(false);
            }
        }

        public static void InvalidatePatchedStatCaches()
        {
            foreach (var statDef in PatchedStats)
            {
                if (statDef != null && statDef.workerClass != null)
                    statDef.Worker?.TryClearCache();
            }
        }

        public static void InjectExternalClusterStatParts()
        {
            var clusters = AtlasClusterRegistry.Clusters;
            if (clusters == null || clusters.Count == 0) return;

            for (int c = 0; c < clusters.Count; c++)
            {
                var spec = clusters[c];
                if (spec == null) continue;
                for (int n = 0; n < spec.Nodes.Count; n++)
                {
                    var node = spec.Nodes[n];
                    if (node == null) continue;
                    for (int m = 0; m < node.StatModifiers.Count; m++)
                    {
                        var mod = node.StatModifiers[m];
                        if (string.IsNullOrEmpty(mod.StatDefName)) continue;
                        var statDef = DefDatabase<StatDef>.GetNamedSilentFail(mod.StatDefName);
                        if (statDef == null) continue;
                        if (statDef.parts == null) statDef.parts = new List<StatPart>();
                        bool exists = false;
                        for (int i = 0; i < statDef.parts.Count; i++)
                        {
                            if (statDef.parts[i] is StatPart_ColonyAtlasExternal ex
                                && string.Equals(ex.statDefName, mod.StatDefName, StringComparison.Ordinal)
                                && ex.mode == mod.Mode
                                && ex.target == mod.Target)
                            {
                                exists = true;
                                break;
                            }
                        }
                        if (!exists)
                            RegisterPatchedStat(statDef, new StatPart_ColonyAtlasExternal(mod.StatDefName, mod.Mode, mod.Target, mod.IsFlat));
                    }
                }
            }
        }

        private static void AddPart(StatDef statDef, AtlasStatType atlasStat, AtlasStatApplyMode mode)
        {
            if (statDef == null) return;
            if (statDef.parts == null) statDef.parts = new List<StatPart>();
            for (int i = 0; i < statDef.parts.Count; i++)
            {
                if (statDef.parts[i] is StatPart_ColonyAtlas existing && existing.atlasStat == atlasStat)
                {
                    PatchedStats.Add(statDef);
                    return;
                }
            }
            RegisterPatchedStat(statDef, new StatPart_ColonyAtlas(atlasStat, mode));
        }

        private static void InjectStatParts()
        {
            // Warfare
            AddPart(StatDefOf.MeleeHitChance, AtlasStatType.MeleeHitChance, AtlasStatApplyMode.FactorAdd);
            AddPart(StatDefOf.MeleeDodgeChance, AtlasStatType.MeleeDodgeChance, AtlasStatApplyMode.FactorAdd);
            AddPart(StatDefOf.ShootingAccuracyPawn, AtlasStatType.ShootingAccuracy, AtlasStatApplyMode.FactorAdd);
            AddPart(StatDefOf.AimingDelayFactor, AtlasStatType.AimingSpeed, AtlasStatApplyMode.FactorInverse);
            AddPart(StatDefOf.RangedCooldownFactor, AtlasStatType.RangedCooldown, AtlasStatApplyMode.FactorInverse);
            AddPart(StatDefOf.ArmorRating_Sharp, AtlasStatType.ArmorSharp, AtlasStatApplyMode.OffsetAdd);
            AddPart(StatDefOf.ArmorRating_Blunt, AtlasStatType.ArmorBlunt, AtlasStatApplyMode.OffsetAdd);

            // Craft & Industry
            AddPart(StatDefOf.WorkSpeedGlobal, AtlasStatType.WorkSpeedGlobal, AtlasStatApplyMode.FactorAdd);
            AddPart(StatDefOf.GeneralLaborSpeed, AtlasStatType.GeneralLaborSpeed, AtlasStatApplyMode.FactorAdd);
            AddPart(StatDefOf.ConstructionSpeed, AtlasStatType.ConstructionSpeed, AtlasStatApplyMode.FactorAdd);
            AddPart(StatDefOf.ConstructSuccessChance, AtlasStatType.ConstructSuccessChance, AtlasStatApplyMode.OffsetAdd);
            AddPart(StatDefOf.MiningSpeed, AtlasStatType.MiningSpeed, AtlasStatApplyMode.FactorAdd);
            AddPart(StatDefOf.MiningYield, AtlasStatType.MiningYield, AtlasStatApplyMode.FactorAdd);
            AddPart(DefDatabase<StatDef>.GetNamedSilentFail("SmeltingSpeed") ?? StatDefOf.GeneralLaborSpeed, AtlasStatType.SmeltingSpeed, AtlasStatApplyMode.FactorAdd);
            var tailoring = DefDatabase<StatDef>.GetNamedSilentFail("TailoringSpeed") ?? StatDefOf.GeneralLaborSpeed;
            AddPart(tailoring, AtlasStatType.TailoringSpeed, AtlasStatApplyMode.FactorAdd);

            // Arcane & Science
            AddPart(StatDefOf.ResearchSpeed, AtlasStatType.ResearchSpeed, AtlasStatApplyMode.FactorAdd);
            AddPart(StatDefOf.GlobalLearningFactor, AtlasStatType.GlobalLearningFactor, AtlasStatApplyMode.FactorAdd);
            AddPart(StatDefOf.PsychicSensitivity, AtlasStatType.PsychicSensitivity, AtlasStatApplyMode.FactorAdd);

            // Vitality & Sustenance
            AddPart(StatDefOf.RestRateMultiplier, AtlasStatType.SleepRecoverySpeed, AtlasStatApplyMode.FactorAdd);
            AddPart(StatDefOf.MoveSpeed, AtlasStatType.MoveSpeed, AtlasStatApplyMode.FactorAdd);
            AddPart(StatDefOf.CarryingCapacity, AtlasStatType.CarryingCapacity, AtlasStatApplyMode.OffsetAdd);
            AddPart(StatDefOf.ComfyTemperatureMin, AtlasStatType.ColdTolerance, AtlasStatApplyMode.OffsetSubtract);
            AddPart(StatDefOf.ComfyTemperatureMax, AtlasStatType.HeatTolerance, AtlasStatApplyMode.OffsetAdd);

            // Nature & Harvest
            AddPart(StatDefOf.PlantWorkSpeed, AtlasStatType.PlantWorkSpeed, AtlasStatApplyMode.FactorAdd);
            AddPart(StatDefOf.PlantHarvestYield, AtlasStatType.PlantHarvestYield, AtlasStatApplyMode.FactorAdd);
            AddPart(StatDefOf.TameAnimalChance, AtlasStatType.TameAnimalChance, AtlasStatApplyMode.FactorAdd);
            AddPart(StatDefOf.TrainAnimalChance, AtlasStatType.TrainAnimalChance, AtlasStatApplyMode.FactorAdd);
            AddPart(StatDefOf.AnimalGatherYield, AtlasStatType.AnimalGatherYield, AtlasStatApplyMode.FactorAdd);
            AddPart(DefDatabase<StatDef>.GetNamedSilentFail("ButcheryFleshEfficiency"), AtlasStatType.ButcheryEfficiency, AtlasStatApplyMode.FactorAdd);

            // Medicine & Sanctuary
            AddPart(StatDefOf.MedicalTendSpeed, AtlasStatType.MedicalTendSpeed, AtlasStatApplyMode.FactorAdd);
            AddPart(StatDefOf.MedicalTendQuality, AtlasStatType.MedicalTendQuality, AtlasStatApplyMode.FactorAdd);
            AddPart(StatDefOf.ImmunityGainSpeed, AtlasStatType.ImmunityGainSpeed, AtlasStatApplyMode.FactorAdd);
            AddPart(StatDefOf.InjuryHealingFactor, AtlasStatType.InjuryHealingFactor, AtlasStatApplyMode.FactorAdd);
            AddPart(StatDefOf.MedicalSurgerySuccessChance, AtlasStatType.SurgerySuccessChance, AtlasStatApplyMode.FactorAdd);
            AddPart(StatDefOf.MentalBreakThreshold, AtlasStatType.MentalBreakThreshold, AtlasStatApplyMode.OffsetSubtract);
            AddPart(StatDefOf.ToxicResistance, AtlasStatType.ToxicResistance, AtlasStatApplyMode.OffsetAdd);

            // Colony Wealth contribution via colonist MarketValue
            if (StatDefOf.MarketValue != null)
            {
                if (StatDefOf.MarketValue.parts == null) StatDefOf.MarketValue.parts = new List<StatPart>();
                if (!StatDefOf.MarketValue.parts.Exists(p => p is StatPart_ColonyAtlasWealth))
                    RegisterPatchedStat(StatDefOf.MarketValue, new StatPart_ColonyAtlasWealth());
                else
                    PatchedStats.Add(StatDefOf.MarketValue);
            }
        }

        private static void ApplyHarmonyPatches()
        {
            var harmony = new Harmony("torann.rwom.colonyatlas");

            TryPatch(harmony, AccessTools.PropertyGetter(typeof(Need_Rest), "RestFallPerTick"),
                postfix: new HarmonyMethod(typeof(ColonyAtlasPatches), nameof(ColonyAtlasPatches.RestFallPerTick_Postfix)));

            TryPatch(harmony, AccessTools.Method(typeof(Need_Food), nameof(Need_Food.FoodFallPerTickAssumingCategory)),
                postfix: new HarmonyMethod(typeof(ColonyAtlasPatches), nameof(ColonyAtlasPatches.FoodFallPerTick_Postfix)));

            TryPatch(harmony, AccessTools.PropertyGetter(typeof(Plant), nameof(Plant.GrowthRate)),
                postfix: new HarmonyMethod(typeof(ColonyAtlasPatches), nameof(ColonyAtlasPatches.PlantGrowthRate_Postfix)));

            TryPatch(harmony, AccessTools.PropertySetter(typeof(Plant), nameof(Plant.Growth)),
                prefix: new HarmonyMethod(typeof(TreeOfKnowledgePatches), nameof(TreeOfKnowledgePatches.PlantGrowthSetter_Prefix)));

            TryPatch(harmony, AccessTools.Method(typeof(WorkGiver_GrowerSow), nameof(WorkGiver_GrowerSow.JobOnCell)),
                prefix: new HarmonyMethod(typeof(TreeOfKnowledgePatches), nameof(TreeOfKnowledgePatches.GrowerSow_JobOnCell_Prefix)));

            TryPatch(harmony, AccessTools.Method(typeof(VerbProperties), nameof(VerbProperties.GetDamageFactorFor),
                    new[] { typeof(Tool), typeof(Pawn), typeof(HediffComp_VerbGiver) }),
                postfix: new HarmonyMethod(typeof(ColonyAtlasPatches), nameof(ColonyAtlasPatches.MeleeDamageFactor_Postfix)));

            TryPatch(harmony, AccessTools.PropertyGetter(typeof(Projectile), nameof(Projectile.DamageAmount)),
                postfix: new HarmonyMethod(typeof(ColonyAtlasPatches), nameof(ColonyAtlasPatches.RangedDamageAmount_Postfix)));

            // RWoM Mana, Stamina & Class XP hooks
            TryPatch(harmony, AccessTools.PropertyGetter(typeof(Need_Mana), nameof(Need_Mana.MaxLevel)),
                postfix: new HarmonyMethod(typeof(ColonyAtlasPatches), nameof(ColonyAtlasPatches.MaxMana_Postfix)));

            TryPatch(harmony, AccessTools.Method(typeof(Need_Mana), nameof(Need_Mana.GainNeed), new[] { typeof(float) }),
                prefix: new HarmonyMethod(typeof(ColonyAtlasPatches), nameof(ColonyAtlasPatches.ManaGainNeed_Prefix)));

            TryPatch(harmony, AccessTools.PropertyGetter(typeof(Need_Stamina), nameof(Need_Stamina.MaxLevel)),
                postfix: new HarmonyMethod(typeof(ColonyAtlasPatches), nameof(ColonyAtlasPatches.MaxStamina_Postfix)));

            TryPatch(harmony, AccessTools.Method(typeof(Need_Stamina), nameof(Need_Stamina.GainNeed), new[] { typeof(float) }),
                prefix: new HarmonyMethod(typeof(ColonyAtlasPatches), nameof(ColonyAtlasPatches.StaminaGainNeed_Prefix)));

            TryPatch(harmony, AccessTools.PropertySetter(typeof(CompAbilityUserMagic), nameof(CompAbilityUserMagic.MagicUserXP)),
                prefix: new HarmonyMethod(typeof(ColonyAtlasPatches), nameof(ColonyAtlasPatches.MagicXp_Prefix)));

            TryPatch(harmony, AccessTools.PropertySetter(typeof(CompAbilityUserMight), nameof(CompAbilityUserMight.MightUserXP)),
                prefix: new HarmonyMethod(typeof(ColonyAtlasPatches), nameof(ColonyAtlasPatches.MightXp_Prefix)));
        }

        private static void TryPatch(Harmony harmony, MethodBase target, HarmonyMethod prefix = null, HarmonyMethod postfix = null)
        {
            if (target == null) return;
            try { harmony.Patch(target, prefix: prefix, postfix: postfix); }
            catch (Exception ex) { Log.Warning($"[RWoM ColonyAtlas] Failed to patch {target.DeclaringType?.Name}.{target.Name}: {ex.Message}"); }
        }
    }

    internal static class ColonyAtlasPatches
    {
        private static readonly AccessTools.FieldRef<Need, Pawn> NeedPawnRef = AccessTools.FieldRefAccess<Need, Pawn>("pawn");
        private static readonly AccessTools.FieldRef<Projectile, Thing> ProjectileLauncherRef = AccessTools.FieldRefAccess<Projectile, Thing>("launcher");

        private static bool IsPlayerColonist(Pawn p)
            => StatPart_ColonyAtlas.IsEligibleColonist(p);

        public static void RestFallPerTick_Postfix(Need_Rest __instance, ref float __result)
        {
            if (__result <= 0f || __instance == null) return;
            var atlas = GameComponent_ColonyAtlas.Current;
            if (atlas == null || atlas.UnlockedCount == 0) return;
            float red = atlas.GetBonus(AtlasStatType.SleepFallReduction);
            if (red <= 0.0001f) return;
            if (IsPlayerColonist(NeedPawnRef(__instance)))
                __result *= Mathf.Max(0.25f, 1f - red);
        }

        public static void FoodFallPerTick_Postfix(Need_Food __instance, ref float __result)
        {
            if (__result <= 0f || __instance == null) return;
            var atlas = GameComponent_ColonyAtlas.Current;
            if (atlas == null || atlas.UnlockedCount == 0) return;
            float red = atlas.GetBonus(AtlasStatType.HungerRateReduction);
            if (red <= 0.0001f) return;
            if (IsPlayerColonist(NeedPawnRef(__instance)))
                __result *= Mathf.Max(0.25f, 1f - red);
        }

        public static void PlantGrowthRate_Postfix(Plant __instance, ref float __result)
        {
            if (__result <= 0f || __instance == null || !__instance.Spawned) return;
            if (__instance is Plant_TreeOfKnowledge tok)
            {
                float tokMult = tok.EvaluateEffectiveGrowthMultiplier();
                __result *= tokMult;
                if (__result <= 0f) return;
            }
            var atlas = GameComponent_ColonyAtlas.Current;
            if (atlas == null || atlas.UnlockedCount == 0) return;
            float bonus = atlas.GetBonus(AtlasStatType.PlantGrowthSpeed);
            if (bonus <= 0.0001f) return;
            var map = __instance.Map;
            if (!GameComponent_ColonyAtlas.IsPlayerColonyOrGravshipMap(map)) return;

            bool isColonyPlant = __instance.sown
                || map.zoneManager?.ZoneAt(__instance.Position) is Zone_Growing
                || __instance.Position.GetEdifice(map) is Building_PlantGrower;
            if (isColonyPlant)
                __result *= (1f + bonus);
        }

        public static void MeleeDamageFactor_Postfix(Pawn attacker, ref float __result)
        {
            var atlas = GameComponent_ColonyAtlas.Current;
            if (atlas == null || atlas.UnlockedCount == 0) return;
            float bonus = atlas.GetBonus(AtlasStatType.MeleeDamage);
            if (bonus <= 0.0001f) return;
            if (IsPlayerColonist(attacker))
                __result *= (1f + bonus);
        }

        public static void RangedDamageAmount_Postfix(Projectile __instance, ref int __result)
        {
            if (__result <= 0 || __instance == null) return;
            var atlas = GameComponent_ColonyAtlas.Current;
            if (atlas == null || atlas.UnlockedCount == 0) return;
            float bonus = atlas.GetBonus(AtlasStatType.RangedDamage);
            if (bonus <= 0.0001f) return;
            var launcher = ProjectileLauncherRef(__instance) as Pawn;
            if (IsPlayerColonist(launcher))
                __result = Mathf.Max(1, Mathf.RoundToInt(__result * (1f + bonus)));
        }

        public static void MaxMana_Postfix(Need_Mana __instance, ref float __result)
        {
            if (__instance == null) return;
            var atlas = GameComponent_ColonyAtlas.Current;
            if (atlas == null || atlas.UnlockedCount == 0) return;
            float bonus = atlas.GetBonus(AtlasStatType.MaxMana) + atlas.GetCustomBonus("rwom.maxMana");
            if (bonus <= 0.0001f) return;
            if (IsPlayerColonist(NeedPawnRef(__instance)))
                __result *= (1f + bonus);
        }

        public static void ManaGainNeed_Prefix(Need_Mana __instance, ref float amount)
        {
            if (amount <= 0f || __instance == null) return;
            var atlas = GameComponent_ColonyAtlas.Current;
            if (atlas == null || atlas.UnlockedCount == 0) return;
            float bonus = atlas.GetBonus(AtlasStatType.ManaRegen) + atlas.GetCustomBonus("rwom.manaRegen");
            if (bonus <= 0.0001f) return;
            if (IsPlayerColonist(NeedPawnRef(__instance)))
                amount *= (1f + bonus);
        }

        public static void MaxStamina_Postfix(Need_Stamina __instance, ref float __result)
        {
            if (__instance == null) return;
            var atlas = GameComponent_ColonyAtlas.Current;
            if (atlas == null || atlas.UnlockedCount == 0) return;
            float bonus = atlas.GetBonus(AtlasStatType.MaxStamina) + atlas.GetCustomBonus("rwom.maxStamina");
            if (bonus <= 0.0001f) return;
            if (IsPlayerColonist(NeedPawnRef(__instance)))
                __result *= (1f + bonus);
        }

        public static void StaminaGainNeed_Prefix(Need_Stamina __instance, ref float amount)
        {
            if (amount <= 0f || __instance == null) return;
            var atlas = GameComponent_ColonyAtlas.Current;
            if (atlas == null || atlas.UnlockedCount == 0) return;
            float bonus = atlas.GetBonus(AtlasStatType.StaminaRegen) + atlas.GetCustomBonus("rwom.staminaRegen");
            if (bonus <= 0.0001f) return;
            if (IsPlayerColonist(NeedPawnRef(__instance)))
                amount *= (1f + bonus);
        }

        public static void MagicXp_Prefix(CompAbilityUserMagic __instance, ref int value)
        {
            if (__instance?.MagicData == null) return;
            int delta = value - __instance.MagicData.MagicUserXP;
            if (delta <= 0) return;
            var atlas = GameComponent_ColonyAtlas.Current;
            if (atlas == null || atlas.UnlockedCount == 0) return;
            float bonus = atlas.GetBonus(AtlasStatType.ClassXpGain) + atlas.GetCustomBonus("rwom.classXp");
            if (bonus <= 0.0001f) return;
            if (IsPlayerColonist(__instance.Pawn))
                value = __instance.MagicData.MagicUserXP + Mathf.Max(delta, Mathf.RoundToInt(delta * (1f + bonus)));
        }

        public static void MightXp_Prefix(CompAbilityUserMight __instance, ref int value)
        {
            if (__instance?.MightData == null) return;
            int delta = value - __instance.MightData.MightUserXP;
            if (delta <= 0) return;
            var atlas = GameComponent_ColonyAtlas.Current;
            if (atlas == null || atlas.UnlockedCount == 0) return;
            float bonus = atlas.GetBonus(AtlasStatType.ClassXpGain) + atlas.GetCustomBonus("rwom.classXp");
            if (bonus <= 0.0001f) return;
            if (IsPlayerColonist(__instance.Pawn))
                value = __instance.MightData.MightUserXP + Mathf.Max(delta, Mathf.RoundToInt(delta * (1f + bonus)));
        }
    }
}
