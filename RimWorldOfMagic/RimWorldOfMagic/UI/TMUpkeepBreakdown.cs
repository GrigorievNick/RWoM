using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using Verse;

namespace TorannMagic.Hud
{
    public readonly struct TMUpkeepLine
    {
        public readonly string Label;
        public readonly float ReservedMaxPoints;
        public readonly float RegenDeltaPointsPerDay;

        public TMUpkeepLine(string label, float reservedMaxPoints, float regenDeltaPointsPerDay)
        {
            Label = label ?? string.Empty;
            ReservedMaxPoints = reservedMaxPoints;
            RegenDeltaPointsPerDay = regenDeltaPointsPerDay;
        }
    }

    public sealed class TMResourceBreakdown
    {
        public string ResourceLabel = string.Empty;
        public float CurrentPoints;
        public float EffectiveMaxPoints;
        public float ReservedMaxPoints;
        public float NetPointsPerDay;
        public float BaseRegenPointsPerDay;
        public readonly List<TMUpkeepLine> Lines = new List<TMUpkeepLine>();

        public float UnreservedMaxPoints => EffectiveMaxPoints + Mathf.Max(0f, ReservedMaxPoints);

        public float ReservedCapFraction
        {
            get
            {
                float total = UnreservedMaxPoints;
                return total > 0.01f && ReservedMaxPoints > 0.25f
                    ? Mathf.Clamp(ReservedMaxPoints / total, 0f, 0.85f)
                    : 0f;
            }
        }
    }

    /// <summary>
    /// Computes itemized max-capacity reservations and per-day regeneration/upkeep
    /// breakdowns for Mana and Stamina across HUD gizmos, Needs tooltips, and Grimoire.
    /// </summary>
    public static class TMUpkeepBreakdown
    {
        // NeedInterval runs every 150 ticks => 400 intervals per 60,000-tick RimWorld day.
        // Display resource scale is 1.0 internal = 100 display points.
        private const float IntervalsPerDay = 400f;
        private const float DisplayScale = 100f;
        private const float BaseManaGainPerInterval = 0.0012f;
        private const float BaseStaminaGainPerInterval = 0.015f;

        private static string Tr(string key, string fallback)
            => LanguageDatabase.activeLanguage != null && key.CanTranslate() ? key.Translate().ToString() : fallback;

        private static string SafeDefLabel(Def def, string fallback)
            => !string.IsNullOrEmpty(def?.label) ? def.label.CapitalizeFirst() : fallback;

        public static TMResourceBreakdown BuildMana(Pawn pawn)
        {
            var result = new TMResourceBreakdown
            {
                ResourceLabel = SafeDefLabel(TorannMagicDefOf.TM_Mana, Tr("TM_Resource_Mana", "Mana"))
            };
            var comp = pawn?.GetCompAbilityUserMagic();
            var mana = comp?.Mana;
            if (comp == null || mana == null) return result;

            result.CurrentPoints = mana.CurInstantLevel * DisplayScale;
            result.EffectiveMaxPoints = Mathf.Max(0f, mana.MaxLevel) * DisplayScale;
            float needMult = ModOptions.Settings.Instance?.needMultiplier ?? 1f;
            float basePerInterval = BaseManaGainPerInterval * needMult;
            result.BaseRegenPointsPerDay = basePerInterval * comp.mpRegenRate * IntervalsPerDay * DisplayScale;
            result.NetPointsPerDay = mana.lastGainPct * IntervalsPerDay * DisplayScale;

            float cantripScale = 1f;
            if (comp.MagicData?.MagicPowerSkill_Cantrips != null)
            {
                var cEff = comp.MagicData.MagicPowerSkill_Cantrips.FirstOrDefault(x => x.label == "TM_Cantrips_eff");
                if (cEff != null) cantripScale = Mathf.Max(0f, 1f - 0.03f * cEff.level);
            }

            float computedReserve = 0f;
            void AddReserve(string label, float rawReserve, float rawRegenUpkeep = 0f)
            {
                float resPts = Mathf.Max(0f, rawReserve * cantripScale) * DisplayScale;
                float regenPtsDay = -Mathf.Max(0f, rawRegenUpkeep * cantripScale) * basePerInterval * IntervalsPerDay * DisplayScale;
                if (resPts > 0.05f || Mathf.Abs(regenPtsDay) > 0.05f)
                {
                    computedReserve += resPts;
                    result.Lines.Add(new TMUpkeepLine(label, resPts, regenPtsDay));
                }
            }

            if (comp.SoL != null && TorannMagicDefOf.TM_SpiritOfLight != null)
            {
                int eff = comp.MagicData?.MagicPowerSkill_SpiritOfLight?.FirstOrDefault(x => x.label == "TM_SpiritOfLight_eff")?.level ?? 0;
                float mult = 1f - TorannMagicDefOf.TM_SpiritOfLight.upkeepEfficiencyPercent * eff;
                AddReserve(SafeDefLabel(TorannMagicDefOf.TM_SpiritOfLight, "Spirit of Light"), TorannMagicDefOf.TM_SpiritOfLight.upkeepEnergyCost * mult,
                    TorannMagicDefOf.TM_SpiritOfLight.upkeepRegenCost * mult);
            }
            if (comp.summonedLights != null && comp.summonedLights.Count > 0 && TorannMagicDefOf.TM_Sunlight != null)
            {
                AddReserve($"{SafeDefLabel(TorannMagicDefOf.TM_Sunlight, "Sunlight")} ×{comp.summonedLights.Count}",
                    comp.summonedLights.Count * TorannMagicDefOf.TM_Sunlight.upkeepEnergyCost,
                    comp.summonedLights.Count * TorannMagicDefOf.TM_Sunlight.upkeepRegenCost);
            }
            if (comp.summonedHeaters != null && comp.summonedHeaters.Count > 0 && TorannMagicDefOf.TM_Heater != null)
            {
                int eff = comp.MagicData?.GetSkill_Efficiency(TorannMagicDefOf.TM_Heater)?.level ?? 0;
                float mult = Mathf.Max(0f, 1f - TorannMagicDefOf.TM_Heater.upkeepEfficiencyPercent * eff);
                AddReserve($"{SafeDefLabel(TorannMagicDefOf.TM_Heater, "Heater")} ×{comp.summonedHeaters.Count}",
                    comp.summonedHeaters.Count * TorannMagicDefOf.TM_Heater.upkeepEnergyCost * mult,
                    comp.summonedHeaters.Count * TorannMagicDefOf.TM_Heater.upkeepRegenCost * mult);
            }
            if (comp.summonedAetherBreezes != null && comp.summonedAetherBreezes.Count > 0 && TorannMagicDefOf.TM_AetherBreeze != null)
            {
                AddReserve($"{SafeDefLabel(TorannMagicDefOf.TM_AetherBreeze, "Aether Breeze")} ×{comp.summonedAetherBreezes.Count}",
                    comp.summonedAetherBreezes.Count * TorannMagicDefOf.TM_AetherBreeze.upkeepEnergyCost);
            }
            if (comp.summonedCoolers != null && comp.summonedCoolers.Count > 0 && TorannMagicDefOf.TM_Cooler != null)
            {
                int eff = comp.MagicData?.GetSkill_Efficiency(TorannMagicDefOf.TM_Cooler)?.level ?? 0;
                float mult = 1f - TorannMagicDefOf.TM_Cooler.upkeepEfficiencyPercent * eff;
                AddReserve($"{SafeDefLabel(TorannMagicDefOf.TM_Cooler, "Cooler")} ×{comp.summonedCoolers.Count}",
                    comp.summonedCoolers.Count * TorannMagicDefOf.TM_Cooler.upkeepEnergyCost * mult,
                    comp.summonedCoolers.Count * TorannMagicDefOf.TM_Cooler.upkeepRegenCost * mult);
            }
            if (comp.summonedPowerNodes != null && comp.summonedPowerNodes.Count > 0 && TorannMagicDefOf.TM_PowerNode != null)
            {
                AddReserve($"{SafeDefLabel(TorannMagicDefOf.TM_PowerNode, "Power Node")} ×{comp.summonedPowerNodes.Count}",
                    comp.summonedPowerNodes.Count * TorannMagicDefOf.TM_PowerNode.upkeepEnergyCost,
                    comp.summonedPowerNodes.Count * TorannMagicDefOf.TM_PowerNode.upkeepRegenCost);
            }
            if (comp.weaponEnchants != null && comp.weaponEnchants.Count > 0 && TorannMagicDefOf.TM_EnchantWeapon != null)
            {
                AddReserve($"{SafeDefLabel(TorannMagicDefOf.TM_EnchantWeapon, "Enchant Weapon")} ×{comp.weaponEnchants.Count}",
                    comp.weaponEnchants.Count * comp.ActualManaCost(TorannMagicDefOf.TM_EnchantWeapon));
            }
            if (comp.stoneskinPawns != null && comp.stoneskinPawns.Count > 0 && TorannMagicDefOf.TM_Stoneskin != null)
            {
                int eff = comp.MagicData?.GetSkill_Efficiency(TorannMagicDefOf.TM_Stoneskin)?.level ?? 0;
                AddReserve($"{SafeDefLabel(TorannMagicDefOf.TM_Stoneskin, "Stoneskin")} ×{comp.stoneskinPawns.Count}",
                    comp.stoneskinPawns.Count * Mathf.Max(0f, TorannMagicDefOf.TM_Stoneskin.upkeepEnergyCost - 0.02f * eff));
            }
            if (comp.summonedSentinels != null && comp.summonedSentinels.Count > 0)
            {
                int eff = comp.MagicData?.MagicPowerSkill_Sentinel?.FirstOrDefault(x => x.label == "TM_Sentinel_eff")?.level ?? 0;
                float per = eff == 3 ? 0.15f : (0.20f - 0.02f * eff);
                string sentLabel = SafeDefLabel(TorannMagicDefOf.TM_Sentinel, "Sentinel");
                AddReserve($"{sentLabel} ×{comp.summonedSentinels.Count}", per * comp.summonedSentinels.Count);
            }
            if (comp.livingWall?.Spawned == true && comp.livingWall.CasterPawn == pawn && TorannMagicDefOf.TM_LivingWall != null)
            {
                int eff = comp.MagicData?.GetSkill_Efficiency(TorannMagicDefOf.TM_LivingWall)?.level ?? 0;
                float mult = 1f - TorannMagicDefOf.TM_LivingWall.upkeepEfficiencyPercent * eff;
                AddReserve(SafeDefLabel(TorannMagicDefOf.TM_LivingWall, "Living Wall"), TorannMagicDefOf.TM_LivingWall.upkeepEnergyCost * mult);
            }
            if (comp.bondedSpirit != null && !comp.bondedSpirit.Destroyed && !comp.bondedSpirit.Dead && TorannMagicDefOf.TM_GuardianSpirit != null)
            {
                int eff = comp.MagicData?.GetSkill_Efficiency(TorannMagicDefOf.TM_GuardianSpirit)?.level ?? 0;
                float mult = 1f - TorannMagicDefOf.TM_GuardianSpirit.upkeepEfficiencyPercent * eff;
                AddReserve(SafeDefLabel(TorannMagicDefOf.TM_GuardianSpirit, "Guardian Spirit"),
                    TorannMagicDefOf.TM_GuardianSpirit.upkeepEnergyCost * mult,
                    TorannMagicDefOf.TM_GuardianSpirit.upkeepRegenCost * mult);
            }
            if (comp.enchanterStones != null && comp.enchanterStones.Count > 0 && TorannMagicDefOf.TM_EnchanterStone != null)
            {
                int eff = comp.MagicData?.MagicPowerSkill_EnchanterStone?.FirstOrDefault(x => x.label == "TM_EnchanterStone_eff")?.level ?? 0;
                float mult = 1f - TorannMagicDefOf.TM_EnchanterStone.upkeepEfficiencyPercent * eff;
                AddReserve($"{SafeDefLabel(TorannMagicDefOf.TM_EnchanterStone, "Enchanter Stone")} ×{comp.enchanterStones.Count}",
                    comp.enchanterStones.Count * TorannMagicDefOf.TM_EnchanterStone.upkeepEnergyCost * mult);
            }
            if (comp.recallSet && TorannMagicDefOf.TM_Recall != null)
            {
                int eff = comp.MagicData?.MagicPowerSkill_Recall?.FirstOrDefault(x => x.label == "TM_Recall_eff")?.level ?? 0;
                float mult = 1f - TorannMagicDefOf.TM_Recall.upkeepEfficiencyPercent * eff;
                AddReserve(SafeDefLabel(TorannMagicDefOf.TM_Recall, "Recall"),
                    TorannMagicDefOf.TM_Recall.upkeepEnergyCost * mult,
                    TorannMagicDefOf.TM_Recall.upkeepRegenCost * mult);
            }
            if (pawn.health?.hediffSet?.hediffs != null && comp.MagicData != null)
            {
                var hediffs = pawn.health.hediffSet.hediffs;
                for (int i = 0; i < hediffs.Count; i++)
                {
                    Hediff rec = hediffs[i];
                    if (rec == null) continue;
                    if (rec.TryGetComp<HediffComp_EnchanterAspect>()?.projectedOwner != null) continue;
                    if (rec.def == TorannMagicDefOf.TM_PredictionHD && rec.TryGetComp<HediffComp_Prediction>()?.projectedOwner != null) continue;
                    TMAbilityDef ability = comp.MagicData.GetHediffAbility(rec);
                    if (ability == null) continue;
                    int eff = comp.MagicData.GetSkill_Efficiency(ability)?.level ?? 0;
                    float mult = 1f - ability.upkeepEfficiencyPercent * eff;
                    float energy = ability.upkeepEnergyCost * mult * ClassProgression.FiniteSkillEffects.Reserve(pawn, ability.defName);
                    float regen = ability.upkeepRegenCost * mult;
                    if (ability == TorannMagicDefOf.TM_EnchantedAura || ability == TorannMagicDefOf.TM_EnchantedBody)
                    {
                        int ver = comp.MagicData.GetSkill_Versatility(TorannMagicDefOf.TM_EnchantedBody)?.level ?? 0;
                        regen = ability.upkeepRegenCost * (1f - ability.upkeepEfficiencyPercent * ver);
                    }
                    AddReserve(SafeDefLabel(ability, ability.defName), energy, regen);
                }
            }

            // Direct per-interval Need_Mana drains & bonuses
            void AddDrain(string label, float perIntervalDelta)
            {
                float perDay = perIntervalDelta * IntervalsPerDay * DisplayScale;
                if (Mathf.Abs(perDay) > 0.05f)
                    result.Lines.Add(new TMUpkeepLine(label, 0f, perDay));
            }

            int liveUndeadCount = 0;
            if (comp.supportedUndead != null)
            {
                for (int u = 0; u < comp.supportedUndead.Count; u++)
                {
                    if (comp.supportedUndead[u] is Pawn up && !up.Destroyed && !up.Dead)
                        liveUndeadCount++;
                }
            }
            bool undeadUpkeepEnabled = (ModOptions.Settings.Instance?.undeadUpkeepMultiplier ?? 1f) > 0f;
            if ((liveUndeadCount > 0 && undeadUpkeepEnabled) || mana.drainUndead > 0f || mana.drainUndeadAetherCovered > 1e-6f)
            {
                int cnt = Mathf.Max(liveUndeadCount, comp.supportedUndead?.Count ?? 0);
                float necroDrain = mana.drainUndead;
                float aetherCovered = mana.drainUndeadAetherCovered;

                bool aetherOn = AetherFlow.AetherFlowToggleUtility.IsEnabled;

                // Right after raising the first undead (before the next 150-tick NeedInterval),
                // estimate steady upkeep & Aether coverage immediately so the Mana breakdown never flickers in late.
                if (necroDrain <= 1e-7f && aetherCovered <= 1e-7f && liveUndeadCount > 0 && comp.supportedUndead != null)
                {
                    int eff = comp.MagicData?.MagicPowerSkill_RaiseUndead?.FirstOrDefault(x => x.label == "TM_RaiseUndead_eff")?.level ?? 0;
                    float mult = ModOptions.Settings.Instance?.undeadUpkeepMultiplier ?? 1f;
                    float perUnit = 0.0012f * (0.15f - 0.015f * eff) * mult;
                    for (int u = 0; u < comp.supportedUndead.Count; u++)
                    {
                        if (!(comp.supportedUndead[u] is Pawn up) || up.Destroyed || up.Dead) continue;
                        float w = Mathf.Max(1f, Need_Mana.GetSingleUndeadUpkeepWeight(up));
                        float cost = w * perUnit;
                        var flow = (aetherOn && up.Spawned && up.Map != null) ? AetherFlow.MapComponent_AetherFlow.For(up.Map) : null;
                        if (flow != null && flow.PreviewUndeadAmbientUpkeepCoverage(up, out _, out float covPct) && covPct > 0f)
                        {
                            float share = Mathf.Clamp01(covPct * 0.01f);
                            aetherCovered += cost * share;
                            necroDrain += cost * (1f - share);
                        }
                        else
                        {
                            necroDrain += cost;
                        }
                    }
                    bool slotLimitOn = aetherOn && (ModOptions.Settings.Instance?.enableUndeadSlotLimit ?? true);
                    if (slotLimitOn)
                    {
                        int pUsed = AetherFlow.NecroControlUtility.GetTotalUsedUndeadSlots(comp);
                        int pCap = AetherFlow.NecroControlUtility.GetEffectiveUndeadCap(pawn, out _);
                        necroDrain *= AetherFlow.NecroControlUtility.GetControlTaxMultiplier(pUsed, pCap);
                    }
                }

                string ctrlTag = string.Empty;
                if (aetherOn && (ModOptions.Settings.Instance?.enableUndeadSlotLimit ?? true))
                {
                    int usedCtrl = mana.undeadControlUsedSlots > 0 ? mana.undeadControlUsedSlots : AetherFlow.NecroControlUtility.GetTotalUsedUndeadSlots(comp);
                    int capCtrl = mana.undeadControlCapSlots > 0 ? mana.undeadControlCapSlots : AetherFlow.NecroControlUtility.GetEffectiveUndeadCap(pawn, out _);
                    float taxCtrl = AetherFlow.NecroControlUtility.GetControlTaxMultiplier(usedCtrl, capCtrl);
                    ctrlTag = taxCtrl > 1.01f
                        ? $" · {usedCtrl}/{capCtrl} (×{taxCtrl:0.#})"
                        : $" · {usedCtrl}/{capCtrl}";
                }

                if (aetherCovered > 1e-6f || aetherOn)
                {
                    float denom = necroDrain + aetherCovered;
                    int aetherPct = denom > 1e-6f ? Mathf.RoundToInt(100f * aetherCovered / denom) : 0;
                    string lbl = $"{Tr("TM_Upkeep_Undead", "Undead upkeep")} ({cnt}{ctrlTag}, {Tr("TM_Upkeep_AetherFed", "Aether")}: {aetherPct}%)";
                    float perDay = -necroDrain * IntervalsPerDay * DisplayScale;
                    result.Lines.Add(new TMUpkeepLine(lbl, 0f, perDay));
                }
                else
                {
                    float perDay = -necroDrain * IntervalsPerDay * DisplayScale;
                    result.Lines.Add(new TMUpkeepLine($"{Tr("TM_Upkeep_Undead", "Undead upkeep")} ({cnt}{ctrlTag})", 0f, perDay));
                }
            }
            if (mana.drainMinion > 0f)
            {
                int cnt = comp.summonedMinions?.Count ?? 0;
                AddDrain($"{Tr("TM_Upkeep_Minions", "Summoned minions")} ({cnt})", -mana.drainMinion);
            }
            if (mana.drainSprites > 0f)
                AddDrain(Tr("TM_Upkeep_EarthSprites", "Earth sprites"), -mana.drainSprites);
            if (mana.drainSigils > 0f)
                AddDrain(Tr("TM_Upkeep_Sigils", "Golemancer brands"), -mana.drainSigils * basePerInterval);
            if (mana.paracyteCountReduction > 0f)
                AddDrain(Tr("TM_Upkeep_Paracyte", "Paracyte / arcane density"), -mana.paracyteCountReduction);
            if (mana.drainManaWeakness > 0f)
                AddDrain(SafeDefLabel(TorannMagicDefOf.TM_ArcaneWeakness, "Arcane weakness"), -mana.drainManaWeakness);
            if (mana.drainManaSickness > 0f)
                AddDrain(SafeDefLabel(TorannMagicDefOf.TM_ArcaneSickness, "Arcane sickness"), -mana.drainManaSickness);
            if (mana.drainManaDrain > 0f)
                AddDrain(SafeDefLabel(TorannMagicDefOf.ManaDrain, "Mana drain"), -mana.drainManaDrain);
            if (mana.drainManaSurge > 0f)
                AddDrain(SafeDefLabel(TorannMagicDefOf.ManaSurge, "Mana surge"), mana.drainManaSurge);
            if (mana.drainSyrrium > 0f)
                AddDrain(Tr("TM_Upkeep_Syrrium", "Syrrium / Pomana focus"), mana.drainSyrrium);
            if (Mathf.Abs(mana.drainEnergyHD) > 0.00001f)
                AddDrain(SafeDefLabel(TorannMagicDefOf.TM_EnergyRegenHD, "Energy regeneration"), mana.drainEnergyHD);

            result.ReservedMaxPoints = Mathf.Max(comp.lastMaxMPUpkeep * DisplayScale, computedReserve);
            return result;
        }

        public static TMResourceBreakdown BuildStamina(Pawn pawn)
        {
            var result = new TMResourceBreakdown
            {
                ResourceLabel = SafeDefLabel(TorannMagicDefOf.TM_Stamina, Tr("TM_Resource_Stamina", "Stamina"))
            };
            var comp = pawn?.GetCompAbilityUserMight();
            var stamina = comp?.Stamina;
            if (comp == null || stamina == null) return result;

            result.CurrentPoints = stamina.CurInstantLevel * DisplayScale;
            result.EffectiveMaxPoints = Mathf.Max(0f, stamina.MaxLevel) * DisplayScale;
            float needMult = ModOptions.Settings.Instance?.needMultiplier ?? 1f;
            // Need_Stamina applies curLevelInt += 2f * amount per 150-tick interval.
            float basePerInterval = BaseStaminaGainPerInterval * 2f * needMult;
            result.BaseRegenPointsPerDay = basePerInterval * comp.spRegenRate * IntervalsPerDay * DisplayScale;
            result.NetPointsPerDay = stamina.lastGainPct * 2f * IntervalsPerDay * DisplayScale;

            int fieldEff = 0;
            if (comp.MightData?.MightPowerSkill_FieldTraining != null)
            {
                for (int i = 0; i < comp.MightData.MightPowerSkill_FieldTraining.Count; i++)
                {
                    if (comp.MightData.MightPowerSkill_FieldTraining[i].label == "TM_FieldTraining_eff")
                    {
                        fieldEff = comp.MightData.MightPowerSkill_FieldTraining[i].level;
                        break;
                    }
                }
            }
            float fieldScale = Mathf.Max(0f, 1f - 0.03f * fieldEff);

            float computedReserve = 0f;
            void AddReserve(string label, float rawReserve, float rawRegenUpkeep = 0f)
            {
                float resPts = Mathf.Max(0f, rawReserve * fieldScale) * DisplayScale;
                float regenPtsDay = -Mathf.Max(0f, rawRegenUpkeep * fieldScale) * basePerInterval * IntervalsPerDay * DisplayScale;
                if (resPts > 0.05f || Mathf.Abs(regenPtsDay) > 0.05f)
                {
                    computedReserve += resPts;
                    result.Lines.Add(new TMUpkeepLine(label, resPts, regenPtsDay));
                }
            }

            if (pawn.health?.hediffSet?.hediffs != null && comp.MightData != null)
            {
                var hediffs = pawn.health.hediffSet.hediffs;
                for (int i = 0; i < hediffs.Count; i++)
                {
                    Hediff rec = hediffs[i];
                    if (rec == null || ClassProgression.SpiritHostedStance.Projected(rec)) continue;
                    TMAbilityDef ability = comp.MightData.GetHediffAbility(rec);
                    if (ability == null) continue;
                    int lvl = comp.MightData.GetSkill_Efficiency(ability)?.level ?? 0;
                    float mult = 1f - ability.upkeepEfficiencyPercent * lvl;
                    AddReserve(SafeDefLabel(ability, ability.defName),
                        ability.upkeepEnergyCost * mult * ClassProgression.FiniteSkillEffects.Reserve(pawn, ability.defName),
                        ability.upkeepRegenCost * mult);
                }
            }
            if (comp.bondedPet != null && !comp.bondedPet.Destroyed && !comp.bondedPet.Dead && TorannMagicDefOf.TM_AnimalFriend != null)
            {
                int lvl = comp.MightData?.GetSkill_Efficiency(TorannMagicDefOf.TM_AnimalFriend)?.level ?? 0;
                float mult = 1f - TorannMagicDefOf.TM_AnimalFriend.upkeepEfficiencyPercent * lvl;
                AddReserve($"{SafeDefLabel(TorannMagicDefOf.TM_AnimalFriend, "Animal Friend")} ({comp.bondedPet.LabelShort})",
                    TorannMagicDefOf.TM_AnimalFriend.upkeepEnergyCost * mult);
            }
            float hostedCapCost = ClassProgression.SpiritHostedStance.Cost(pawn, regen: false);
            float hostedRegenCost = ClassProgression.SpiritHostedStance.Cost(pawn, regen: true);
            if (hostedCapCost > 0.001f || hostedRegenCost > 0.001f)
            {
                float resPts = hostedCapCost * DisplayScale;
                computedReserve += resPts;
                result.Lines.Add(new TMUpkeepLine(
                    Tr("TM_Upkeep_SpiritStance", "Spirit-projected martial stance"),
                    resPts,
                    -hostedRegenCost * basePerInterval * IntervalsPerDay * DisplayScale));
            }

            result.ReservedMaxPoints = Mathf.Max(comp.lastMaxSPUpkeep * DisplayScale + hostedCapCost * DisplayScale, computedReserve);
            return result;
        }

        public static string FormatTooltipSection(TMResourceBreakdown bd)
        {
            if (bd == null) return string.Empty;
            var sb = new StringBuilder();
            string capLine = bd.ReservedMaxPoints > 0.25f
                ? $"{bd.CurrentPoints:F0} / {bd.EffectiveMaxPoints:F0}  ({Tr("TM_Upkeep_ReservedMax", "Reserved max")}: -{bd.ReservedMaxPoints:F0} / {bd.UnreservedMaxPoints:F0})"
                : $"{bd.CurrentPoints:F0} / {bd.EffectiveMaxPoints:F0}";
            sb.AppendLine($"{bd.ResourceLabel}: {capLine}");

            string sign = bd.NetPointsPerDay >= 0f ? "+" : "";
            sb.Append($"{Tr("TM_Upkeep_NetRate", "Net recovery")}: {sign}{bd.NetPointsPerDay:F1} / {Tr("TM_Upkeep_Day", "day")}");

            if (bd.Lines.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine(Tr("TM_Upkeep_Header", "Active reservations & modifiers:"));
                for (int i = 0; i < bd.Lines.Count; i++)
                {
                    var line = bd.Lines[i];
                    var parts = new List<string>(2);
                    if (line.ReservedMaxPoints > 0.05f)
                        parts.Add($"-{line.ReservedMaxPoints:F0} {Tr("TM_Upkeep_MaxShort", "max")}");
                    if (Mathf.Abs(line.RegenDeltaPointsPerDay) > 0.05f)
                    {
                        string rs = line.RegenDeltaPointsPerDay >= 0f ? "+" : "";
                        parts.Add($"{rs}{line.RegenDeltaPointsPerDay:F1}/{Tr("TM_Upkeep_DayShort", "d")}");
                    }
                    else if (parts.Count == 0)
                    {
                        parts.Add($"0.0/{Tr("TM_Upkeep_DayShort", "d")}");
                    }
                    sb.Append("  • ").Append(line.Label).Append(": ").Append(string.Join(", ", parts));
                    if (i < bd.Lines.Count - 1) sb.AppendLine();
                }
            }
            return sb.ToString();
        }

        public static void DrawReservedCapOverlay(Rect barRect, float reservedFraction)
        {
            if (reservedFraction <= 0.005f || barRect.width < 8f) return;
            float w = Mathf.Clamp(Mathf.Round(barRect.width * reservedFraction), 2f, barRect.width - 4f);
            Rect resRect = new Rect(barRect.xMax - w, barRect.y + 1f, w, Mathf.Max(2f, barRect.height - 2f));
            Widgets.DrawBoxSolid(resRect, TMResourcePalette.ReservedCap);
            Widgets.DrawBoxSolid(new Rect(resRect.x, resRect.y, 1.5f, resRect.height), TMResourcePalette.ReservedCapBorder);
        }
    }
}
