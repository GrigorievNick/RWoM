using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using HarmonyLib;
using RimWorld;
using TorannMagic.ColonyAtlas;
using UnityEngine;
using Verse;

namespace TorannMagic.AetherFlow
{
    public readonly struct AetherSourceDescriptor
    {
        public readonly bool IsValid;
        public readonly bool IsMaterialPotentialOnly;
        public readonly string ShortSummary;
        public readonly string DetailedExplanation;
        public readonly int DisplayPriority;

        public AetherSourceDescriptor(
            bool isValid,
            bool isMaterialPotentialOnly,
            string shortSummary,
            string detailedExplanation,
            int displayPriority = 2484)
        {
            IsValid = isValid;
            IsMaterialPotentialOnly = isMaterialPotentialOnly;
            ShortSummary = shortSummary ?? string.Empty;
            DetailedExplanation = detailedExplanation ?? string.Empty;
            DisplayPriority = displayPriority;
        }
    }

    /// <summary>
    /// Universal Aether &amp; Impurity generation/siphon UI readout engine for both:
    ///   1. Bottom-left Inspect Panel (GetInspectString across ThingWithComps, Building_Art, Building_Bed, Plant, Corpse, MinifiedThing)
    ///   2. "i" Info Card (ThingDef.SpecialDisplayStats covering spawned things, minified things, item stacks, and Architect build previews).
    /// </summary>
    public static class AetherSourceUIUtility
    {
        public const float StepsPerSecond = 60f / MapComponent_AetherFlow.FluidStepIntervalTicks; // 4.0 steps/s

        private static string Tr(string key, string fallback)
        {
            if (LanguageDatabase.activeLanguage != null && !string.IsNullOrEmpty(key) && key.CanTranslate())
                return key.Translate().Resolve();
            return fallback;
        }

        private static string TrFmt(string key, string fallbackFmt, params NamedArgument[] args)
        {
            if (LanguageDatabase.activeLanguage != null && !string.IsNullOrEmpty(key) && key.CanTranslate())
                return key.Translate(args).Resolve();
            object[] rawArgs = new object[args.Length];
            for (int i = 0; i < args.Length; i++)
                rawArgs[i] = args[i].arg;
            return string.Format(fallbackFmt, rawArgs);
        }

        private static string ImpurityName(int slot)
        {
            return slot switch
            {
                0 => TMAetherImpurityRegistry.GetSlot(0)?.LabelCap ?? Tr("TM_AetherFilter_Necrotic", "Necrotic miasma"),
                1 => TMAetherImpurityRegistry.GetSlot(1)?.LabelCap ?? Tr("TM_AetherFilter_Wild", "Wild aether"),
                2 => TMAetherImpurityRegistry.GetSlot(2)?.LabelCap ?? Tr("TM_AetherFilter_Anima", "Anima grace"),
                3 => TMAetherImpurityRegistry.GetSlot(3)?.LabelCap ?? Tr("TM_AetherFilter_Void", "Void haze"),
                _ => Tr("TM_AetherFluid_PureMana", "Pure Mana")
            };
        }

        private static string FormatPctRate(float perStep)
        {
            float pctPerSec = perStep * StepsPerSecond * 100f;
            float abs = Mathf.Abs(pctPerSec);
            string sign = pctPerSec >= 0f ? "+" : "-";
            return abs >= 9.95f
                ? $"{sign}{Mathf.RoundToInt(abs)}%/s"
                : $"{sign}{abs.ToString("F1", CultureInfo.InvariantCulture)}%/s";
        }

        public static bool TryEvaluateSculptureEmissionBySpec(
            ThingDef def,
            ThingDef stuff,
            QualityCategory quality,
            bool hasQuality,
            out float aetherPerStep,
            out int impuritySlot,
            out float impurityPerStep,
            out float passiveCeiling)
        {
            aetherPerStep = 0f;
            impuritySlot = -1;
            impurityPerStep = 0f;
            passiveCeiling = 1.42f;

            if (def == null) return false;
            bool isArt = (def.thingClass != null && typeof(Building_Art).IsAssignableFrom(def.thingClass))
                         || def.HasComp(typeof(CompArt))
                         || (def.thingCategories != null && def.thingCategories.Contains(ThingCategoryDefOf.BuildingsArt));
            if (!isArt) return false;

            string stuffName = stuff?.defName;
            string defName = def.defName ?? string.Empty;

            float baseAether;
            if (stuffName == "TM_KnowledgeWood" || defName.IndexOf("ManaWood", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                baseAether = 0.042f;
                impuritySlot = TMAetherImpurityRegistry.SlotAnimaGrace;
                impurityPerStep = 0.026f;
            }
            else if (stuffName == "RawMagicyte" || defName.IndexOf("MagicyteSculpture", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                baseAether = 0.060f;
            }
            else if (stuffName == "TM_Arcalleum")
            {
                baseAether = 0.078f;
            }
            else
            {
                return false;
            }

            int area = Mathf.Max(1, def.size.x * def.size.z);
            float sizeMult = area <= 1 ? 1.0f : (area <= 4 ? 2.2f : 4.0f);

            float qualMult = 1.0f;
            if (hasQuality)
            {
                qualMult = quality switch
                {
                    QualityCategory.Awful => 0.60f,
                    QualityCategory.Poor => 0.80f,
                    QualityCategory.Normal => 1.00f,
                    QualityCategory.Good => 1.18f,
                    QualityCategory.Excellent => 1.35f,
                    QualityCategory.Masterwork => 1.60f,
                    QualityCategory.Legendary => 2.00f,
                    _ => 1.00f
                };
            }

            aetherPerStep = baseAether * sizeMult * qualMult;
            if (impurityPerStep > 0f)
                impurityPerStep *= sizeMult * qualMult;
            passiveCeiling = Mathf.Clamp(1.38f + aetherPerStep * 0.72f, 1.42f, 1.88f);
            return true;
        }

        public static bool TryDescribeSource(ThingDef def, Thing thing, ThingDef stuffOverride, out AetherSourceDescriptor desc)
        {
            desc = default;
            if (!AetherFlowToggleUtility.IsEnabled)
                return false;

            // Unwrap MinifiedThing so packaged sculptures & minified Aether devices display their true output!
            if (thing is MinifiedThing minified && minified.InnerThing != null)
            {
                thing = minified.InnerThing;
                def = thing.def;
            }

            def ??= thing?.def;
            if (def == null)
                return false;

            ThingDef stuff = thing?.Stuff ?? stuffOverride;
            string dn = def.defName ?? string.Empty;

            // 1. Magical Sculptures & CompArt Furniture (Mana Wood, Raw Magicyte, Arcalleum)
            QualityCategory qc = QualityCategory.Normal;
            bool hasQual = thing != null && thing.TryGetQuality(out qc);
            if (TryEvaluateSculptureEmissionBySpec(def, stuff, qc, hasQual, out float artAether, out int artImpSlot, out float artImp, out float artCeil))
            {
                string aRate = FormatPctRate(artAether);
                int ceilPct = Mathf.RoundToInt(artCeil * 100f);
                string shortStr;
                string detailStr;
                if (artImpSlot == TMAetherImpurityRegistry.SlotAnimaGrace && artImp > 0f)
                {
                    string gRate = FormatPctRate(artImp);
                    string impLabel = ImpurityName(artImpSlot);
                    shortStr = TrFmt(
                        "TM_AetherSource_ArtWithImpurity",
                        "{0} Aether (up to {1}%) · {2} {3}",
                        aRate, ceilPct, gRate, impLabel);
                    detailStr = TrFmt(
                        "TM_AetherSource_ArtWithImpurityDesc",
                        "Crafted from resonant arcane material. Passively radiates {0} Pure Aether (plus 42% aura to cardinal neighbor tiles) up to a safe {1}% sanctum equilibrium, while infusing the air with {2} {3}.",
                        aRate, ceilPct, gRate, impLabel);
                }
                else
                {
                    shortStr = TrFmt(
                        "TM_AetherSource_PureUpTo",
                        "{0} Pure Aether (up to {1}%)",
                        aRate, ceilPct);
                    detailStr = TrFmt(
                        "TM_AetherSource_ArtPureDesc",
                        "Crafted from resonant arcane material. Passively radiates {0} clean Pure Aether (plus 42% aura to cardinal neighbor tiles) up to a safe {1}% sanctum equilibrium without over-pressurizing enclosed rooms.",
                        aRate, ceilPct);
                }
                desc = new AetherSourceDescriptor(true, false, shortStr, detailStr);
                return true;
            }

            // 2. Anima Tree
            if (dn == "Plant_TreeAnima")
            {
                string aRate = FormatPctRate(0.085f);
                string gRate = FormatPctRate(0.065f);
                string gName = ImpurityName(TMAetherImpurityRegistry.SlotAnimaGrace);
                string shortStr = TrFmt(
                    "TM_AetherSource_ArtWithImpurity",
                    "{0} Aether (up to {1}%) · {2} {3}",
                    aRate, 175, gRate, gName);
                string detailStr = TrFmt(
                    "TM_AetherSource_AnimaPlantDesc",
                    "Living Anima conduit (active at all growth stages). Continuously radiates {0} ambient Aether up to 175% local density and {1} purifying {2}, which boosts mage recovery by +50% and neutralizes Necrotic Miasma.",
                    aRate, gRate, gName);
                desc = new AetherSourceDescriptor(true, false, shortStr, detailStr);
                return true;
            }

            // 2b. Pomana Bush (weak growth-scaled Option A emitter)
            if (dn == "TM_Plant_Pomanasyrrium")
            {
                string aRate = FormatPctRate(MapComponent_AetherFlow.PomanaMaxAetherPerStep);
                string gRate = FormatPctRate(MapComponent_AetherFlow.PomanaMaxAnimaGracePerStep);
                int ceilPct = Mathf.RoundToInt(MapComponent_AetherFlow.PomanaAetherCeiling * 100f);
                string gName = ImpurityName(TMAetherImpurityRegistry.SlotAnimaGrace);
                string shortStr = TrFmt(
                    "TM_AetherSource_ArtWithImpurity",
                    "{0} Aether (up to {1}%) · {2} {3}",
                    aRate, ceilPct, gRate, gName);
                string detailStr = TrFmt(
                    "TM_AetherSource_PomanaPlantDesc",
                    "Cultivated arcane bush (scales with growth; values shown at 100% maturity). Gently radiates up to {0} ambient Aether (capped at {1}% density) and {2} purifying {3}.",
                    aRate, ceilPct, gRate, gName);
                desc = new AetherSourceDescriptor(true, false, shortStr, detailStr);
                return true;
            }

            // 3. Magicyte Ore Vein
            if (dn == "TM_MineableMagicyte")
            {
                string aRate = FormatPctRate(0.040f);
                string shortStr = TrFmt(
                    "TM_AetherSource_MagicyteVein",
                    "{0} Pure Aether (up to 150%) · 72% vein permeability",
                    aRate);
                string detailStr = TrFmt(
                    "TM_AetherSource_MagicyteVeinDesc",
                    "Natural crystalline ley-ore embedded in rock. Passively seeps {0} Pure Aether up to 150% density and conducts ambient mana currents through mountain rock walls at 72% permeability while unmined.",
                    aRate);
                desc = new AetherSourceDescriptor(true, false, shortStr, detailStr);
                return true;
            }

            // 4. Tree of Knowledge (ambient Aether siphon)
            if (dn == Plant_TreeOfKnowledge.TreeDefName)
            {
                float treeDrainSetting = ModOptions.Settings.Instance != null
                    ? ModOptions.Settings.ClampTreeOfKnowledgeAetherDrainMultiplier(ModOptions.Settings.Instance.treeOfKnowledgeAetherDrainMultiplier)
                    : 1.0f;
                float drainStep = -Plant_TreeOfKnowledge.BaseGrowingDrainPerStep * treeDrainSetting;
                if (thing is Plant_TreeOfKnowledge liveTree && liveTree.Spawned)
                {
                    float matureFactor = liveTree.Growth >= 0.99f ? Plant_TreeOfKnowledge.MatureMaintenanceDrainFactor : 1.0f;
                    float groveScale = Mathf.Max(1f, liveTree.LastGroveDrainScale);
                    drainStep = -Plant_TreeOfKnowledge.BaseGrowingDrainPerStep * matureFactor * groveScale * treeDrainSetting;
                }
                string dRate = FormatPctRate(drainStep);
                string shortStr = TrFmt(
                    "TM_AetherSource_KnowledgeTree",
                    "{0} ambient Aether siphon (grove-scaled)",
                    dRate);
                string detailStr = TrFmt(
                    "TM_AetherSource_KnowledgeTreeDesc",
                    "Draws {0} ambient Aether from surrounding cells (radius 2.2) to nourish arcane wood and Knowledge progression. Mature trees consume 65% maintenance; multiple trees on the same map increase per-tree appetite non-linearly, and trees starved below 25% Aether wither and die without yielding wood.",
                    dRate);
                desc = new AetherSourceDescriptor(true, false, shortStr, detailStr);
                return true;
            }

            // 5. Wild Mana Crystal Bloom
            if (dn == Building_WildManaBloom.DefName)
            {
                string absMax = FormatPctRate(-Building_WildManaBloom.MaxAbsorbPerStep);
                string relMax = FormatPctRate(Building_WildManaBloom.MaxDissolvePerStep);
                string shortStr = TrFmt(
                    "TM_AetherSource_WildBloom",
                    "Stabilizer: absorbs >200% ({0}) · releases <50% (up to {1})",
                    absMax, relMax);
                string detailStr = Tr(
                    "TM_AetherSource_WildBloomDesc",
                    "Natural crystal geode stabilizer (capacity 300 Aether units). Absorbs surplus ambient mana and local impurities whenever density exceeds 200%, and sublimates stored essence back into the air whenever density falls below 50% (releasing harmful outer crusts first and Wild Aether last).");
                desc = new AetherSourceDescriptor(true, false, shortStr, detailStr);
                return true;
            }

            // 6. Paracyte Bush
            if (dn == "TM_Plant_Paracyte")
            {
                string shortStr = Tr(
                    "TM_AetherSource_Paracyte",
                    "Parasitic mana sink (counts toward map Paracyte soft cap)");
                string detailStr = Tr(
                    "TM_AetherSource_ParacyteDesc",
                    "Arcane-parasitic shrub. Large concentrations of Paracyte bushes and active mages exceeding the map's Paracyte soft cap dampen global mage mana regeneration.");
                desc = new AetherSourceDescriptor(true, false, shortStr, detailStr);
                return true;
            }

            // 7. Corpses (Rotting / Dessicated emit Necrotic Miasma)
            if (thing is Corpse corpse)
            {
                if (corpse.GetRotStage() == RotStage.Fresh)
                    return false;
                string nRate = FormatPctRate(0.048f);
                string nName = ImpurityName(TMAetherImpurityRegistry.SlotNecrotic);
                string shortStr = TrFmt("TM_AetherSource_ImpurityOnly", "{0} {1}", nRate, nName);
                string detailStr = TrFmt(
                    "TM_AetherSource_CorpseDesc",
                    "Decaying remains exhale {0} {1} into the local Aether field, chilling living mortals (-50% mage mana recovery) while mending Undead injuries.",
                    nRate, nName);
                desc = new AetherSourceDescriptor(true, false, shortStr, detailStr);
                return true;
            }
            if (def.IsCorpse)
            {
                string nRate = FormatPctRate(0.048f);
                string nName = ImpurityName(TMAetherImpurityRegistry.SlotNecrotic);
                string shortStr = TrFmt("TM_AetherSource_CorpseWhenRotting", "{0} {1} (when rotting)", nRate, nName);
                string detailStr = TrFmt(
                    "TM_AetherSource_CorpseDesc",
                    "Decaying remains exhale {0} {1} into the local Aether field, chilling living mortals (-50% mage mana recovery) while mending Undead injuries.",
                    nRate, nName);
                desc = new AetherSourceDescriptor(true, true, shortStr, detailStr);
                return true;
            }

            // 8. Anomaly Void Structures & Demon Portals
            if (MapComponent_AetherFlow.IsAnomalyVoidEmitterDef(dn))
            {
                string coreRate = FormatPctRate(0.055f);
                string perimRate = FormatPctRate(0.036f);
                string vName = ImpurityName(TMAetherImpurityRegistry.SlotVoidHaze);
                string shortStr = TrFmt(
                    "TM_AetherSource_VoidEmitter",
                    "{0} {1} (up to 85% core / {2} perimeter)",
                    coreRate, vName, perimRate);
                string detailStr = TrFmt(
                    "TM_AetherSource_VoidEmitterDesc",
                    "Otherworldly rift seeping {0} {1} across its footprint (up to 85%) and {2} into adjacent tiles (up to 65% unless contained by Aether Blocking or Filtering Walls).",
                    coreRate, vName, perimRate);
                desc = new AetherSourceDescriptor(true, false, shortStr, detailStr);
                return true;
            }

            // 9. Mana Crucible (live / selected crystal exhaust readout)
            if (dn == "TM_ManaCrucible" || dn == "TM_ManaCrucible_Medieval" || dn == "TM_ManaCrucible_Neolithic")
            {
                var cruc = (thing as ThingWithComps)?.GetComp<CompManaCrucible>();
                AetherCrucibleFuelMode mode = cruc != null
                    ? (cruc.RemainingCrystals > 0.001f ? cruc.LoadedFuelMode : cruc.DesiredFuelMode)
                    : AetherCrucibleFuelMode.Pure;
                GetCrucibleEmissionSpec(mode, out float cAether, out int cSlot, out float cImp);
                string aRate = FormatPctRate(cAether);
                string iRate = FormatPctRate(cImp);
                string iName = ImpurityName(cSlot);
                bool activeNow = cruc != null && cruc.IsBurningCrystal;
                string shortStr = cruc == null || activeNow
                    ? TrFmt("TM_AetherSource_CrucibleExhaust", "{0} Aether · {1} {2} exhaust", aRate, iRate, iName)
                    : TrFmt("TM_AetherSource_CrucibleExhaustIdle", "Idle (when burning: {0} Aether · {1} {2})", aRate, iRate, iName);
                string detailStr = Tr(
                    "TM_AetherSource_CrucibleExhaustDesc",
                    "While burning Mana Crystals to accelerate nearby workbenches, the Mana Crucible vents dissolved essence exhaust into the room (plus 35% to cardinal neighbors):\n" +
                    "• Pure Crystal: +2.4%/s Aether · +3.0%/s Wild Aether slag\n" +
                    "• Anima Crystal: +3.2%/s Aether · +2.0%/s Anima Grace\n" +
                    "• Wild Crystal: +5.6%/s Aether · +5.4%/s Wild Aether\n" +
                    "• Necrotic Crystal: +2.4%/s Aether · +3.2%/s Necrotic Miasma\n" +
                    "• Void Crystal: +3.2%/s Aether · +3.0%/s Void Haze");
                desc = new AetherSourceDescriptor(true, false, shortStr, detailStr);
                return true;
            }

            // 10. New Medieval / Mountain-Base Aether Buildings & Cantrip Node
            if (dn == "TM_AetherDraftBrazier")
            {
                var brz = (thing as ThingWithComps)?.GetComp<CompAetherDraftBrazier>();
                bool manaWood = brz != null && brz.BurningManaWood;
                string aRate = FormatPctRate(CompAetherDraftBrazier.AetherPerStep);
                string shortStr = manaWood
                    ? TrFmt("TM_AetherSource_DraftBrazierWood", "{0} Pure Aether (up to 115%) · +0.8%/s {1} · 5-tile draft",
                        aRate, ImpurityName(TMAetherImpurityRegistry.SlotAnimaGrace))
                    : TrFmt("TM_AetherSource_DraftBrazier", "{0} Pure Aether (up to 115%) · 5-tile directional draft", aRate);
                string detailStr = Tr(
                    "TM_AetherSource_DraftBrazierDesc",
                    "Low-tech directional Aether cresset fueled by Raw Magicyte or Wood of Knowledge. Warms and illuminates corridors while radiating +4.0%/s Pure Aether (up to 115%) and pushing a steady 5-tile directional draft stream down mountain tunnels and conducting doors.");
                desc = new AetherSourceDescriptor(true, false, shortStr, detailStr);
                return true;
            }

            if (dn == "TM_AetherBreezeNode")
            {
                string aRate = FormatPctRate(Building_TMAetherBreeze.PocketRefreshPerStep);
                string shortStr = TrFmt(
                    "TM_AetherSource_BreezeCantrip",
                    "{0} pocket stabilization (up to 100%) · 6-tile directional breeze",
                    aRate);
                string detailStr = Tr(
                    "TM_AetherSource_BreezeCantripDesc",
                    "Mage-sustained arcane circulation node. Drives a clean 6-tile directional Aether breeze down tunnels or workshops without fuel or electricity, and gently stabilizes depleted pockets (<100%) at +2.4%/s.");
                desc = new AetherSourceDescriptor(true, false, shortStr, detailStr);
                return true;
            }

            if (dn == "TM_GeomanticLeyTap")
            {
                string aRate = FormatPctRate(CompGeomanticLeyTap.CoreAetherPerStep);
                string shortStr = TrFmt(
                    "TM_AetherSource_GeomanticTap",
                    "{0} subterranean Pure Aether (up to 135%) · radial pulse",
                    aRate);
                string detailStr = Tr(
                    "TM_AetherSource_GeomanticTapDesc",
                    "Subterranean geomantic well ('Mountain's Heart') anchored beneath Overhead Mountain or underground floors. Continuously draws +18%/s clean Earth Aether from deep bedrock up to 135% density and pulses radial circulation outward through cave halls.");
                desc = new AetherSourceDescriptor(true, false, shortStr, detailStr);
                return true;
            }

            if (dn == "TM_AetherWindmill")
            {
                var wm = (thing as ThingWithComps)?.GetComp<CompAetherWindmill>();
                int liveBonus = wm != null ? Mathf.RoundToInt(wm.CurrentWorkSpeedOffset * 100f) : 35;
                string shortStr = wm != null && thing != null && thing.Spawned
                    ? TrFmt("TM_AetherSource_WindmillLive", "Flow rotor: +{0}% nearby workbench speed (up to +35%)", liveBonus)
                    : Tr("TM_AetherSource_WindmillSpec", "Harnesses moving Aether currents: up to +35% workbench speed & flow relay");
                string detailStr = Tr(
                    "TM_AetherSource_WindmillDesc",
                    "Unpowered medieval vertical-axis Aether rotor. Spins in proportion to local Aether drift speed (from natural winds, Draft Braziers, Aether Breeze cantrips, or Mountain's Heart pulses), accelerating nearby workbenches within 4.9 tiles by up to +35% and relaying flow momentum forward.");
                desc = new AetherSourceDescriptor(true, false, shortStr, detailStr);
                return true;
            }

            // 11. Raw Magical Materials (potential emission when crafted into art/furniture + wall permeability)
            if (dn == "TM_KnowledgeWood" || dn == "RawMagicyte" || dn == "TM_Arcalleum")
            {
                float baseStep = dn == "TM_KnowledgeWood" ? 0.042f : (dn == "RawMagicyte" ? 0.060f : 0.078f);
                string smallNormal = FormatPctRate(baseStep);
                string grandLegend = FormatPctRate(baseStep * 4.0f * 2.0f);
                string shortStr;
                if (dn == "TM_KnowledgeWood")
                {
                    string gSmall = FormatPctRate(0.026f);
                    shortStr = TrFmt(
                        "TM_AetherSource_MatManaWood",
                        "In art/furniture: {0}..{1} Aether + {2} {3} · 72% wall perm.",
                        smallNormal, grandLegend, gSmall, ImpurityName(TMAetherImpurityRegistry.SlotAnimaGrace));
                }
                else
                {
                    shortStr = TrFmt(
                        "TM_AetherSource_MatPure",
                        "In art/furniture: {0}..{1} Pure Aether · 72% wall perm.",
                        smallNormal, grandLegend);
                }
                string detailStr = Tr(
                    "TM_AetherSource_MaterialDesc",
                    "Loose raw stacks do not emit Aether on their own. When sculpted into art pieces or quality furniture with artistic engravings (CompArt), this material continuously radiates ambient Aether (scaled by footprint size and quality). Walls and doors built from it conduct 72% / 85% of ambient Aether.");
                desc = new AetherSourceDescriptor(true, true, shortStr, detailStr);
                return true;
            }

            // 12. Condensed Mana & Miasma Crystals (Crucible fuel & condensed payload info)
            if (AetherFluidUtility.TryGetFuelModeForCrystalDef(dn, out AetherCrucibleFuelMode crystalMode))
            {
                GetCrucibleEmissionSpec(crystalMode, out float crAether, out int crSlot, out float crImp);
                int speedBonus = crystalMode switch
                {
                    AetherCrucibleFuelMode.Anima => 180,
                    AetherCrucibleFuelMode.Wild => 400,
                    AetherCrucibleFuelMode.Necrotic => 350,
                    _ => 300
                };
                string shortStr = TrFmt(
                    "TM_AetherSource_CrystalSpec",
                    "100 Aether u · Crucible: +{0}% work speed ({1} {2} exhaust)",
                    speedBonus, FormatPctRate(crImp), ImpurityName(crSlot));
                string detailStr = TrFmt(
                    "TM_AetherSource_CrystalDesc",
                    "Condensed from 100 pipe units in an Aether Crystallizer (or harvested from Wild Mana Blooms). Burning in a Mana Crucible grants +{0}% workbench speed while venting {1} Aether and {2} {3}.",
                    speedBonus, FormatPctRate(crAether), FormatPctRate(crImp), ImpurityName(crSlot));
                desc = new AetherSourceDescriptor(true, true, shortStr, detailStr);
                return true;
            }

            return false;
        }

        private static void GetCrucibleEmissionSpec(AetherCrucibleFuelMode mode, out float aetherStep, out int impSlot, out float impStep)
        {
            switch (mode)
            {
                case AetherCrucibleFuelMode.Anima:
                    impSlot = TMAetherImpurityRegistry.SlotAnimaGrace;
                    impStep = 0.0050f;
                    aetherStep = 0.008f;
                    break;
                case AetherCrucibleFuelMode.Wild:
                    impSlot = TMAetherImpurityRegistry.SlotWildSurge;
                    impStep = 0.0135f;
                    aetherStep = 0.014f;
                    break;
                case AetherCrucibleFuelMode.Necrotic:
                    impSlot = TMAetherImpurityRegistry.SlotNecrotic;
                    impStep = 0.0080f;
                    aetherStep = 0.006f;
                    break;
                case AetherCrucibleFuelMode.Void:
                    impSlot = TMAetherImpurityRegistry.SlotVoidHaze;
                    impStep = 0.0075f;
                    aetherStep = 0.008f;
                    break;
                default:
                    impSlot = TMAetherImpurityRegistry.SlotWildSurge;
                    impStep = 0.0075f;
                    aetherStep = 0.006f;
                    break;
            }
        }

        public static void AppendInspectReadout(Thing instance, ref string result)
        {
            if (instance == null || !AetherFlowToggleUtility.IsEnabled)
                return;

            // Only show on spawned things (including spawned MinifiedThings / item stacks / corpses / plants / buildings)
            if (!instance.Spawned)
                return;

            // Skip buildings whose own CompInspectStringExtra already prints a rich primary status line to avoid clutter,
            // EXCEPT Mana Crucible (which lacked its exhaust emission rate in Inspect) and natural/art/material emitters!
            string dn = (instance is MinifiedThing mf && mf.InnerThing != null ? mf.InnerThing.def?.defName : instance.def?.defName) ?? string.Empty;
            if (dn == "TM_WildManaBloom" || dn == "TM_AetherWindmill" || dn == "TM_GeomanticLeyTap"
                || dn == "TM_AetherDraftBrazier" || dn == "TM_AetherBreezeNode")
            {
                // Handled directly inside their own CompInspectStringExtra / GetInspectString when spawned,
                // unless packaged inside a MinifiedThing!
                if (instance is not MinifiedThing)
                    return;
            }

            if (!TryDescribeSource(instance.def, instance, instance.Stuff, out AetherSourceDescriptor desc) || !desc.IsValid)
                return;

            string prefix = desc.IsMaterialPotentialOnly
                ? Tr("TM_AetherSource_InspectMaterialPrefix", "Aether property")
                : Tr("TM_AetherSource_InspectPrefix", "Aether source");
            string line = $"{prefix}: {desc.ShortSummary}";

            if (!string.IsNullOrEmpty(result) && result.IndexOf(desc.ShortSummary, StringComparison.Ordinal) >= 0)
                return;

            result = string.IsNullOrEmpty(result) ? line : (result + "\n" + line);
        }
    }

    // ==================== Harmony Patches for Universal Inspect Panel & "i" Info Card ====================

    [HarmonyPatch(typeof(ThingWithComps), nameof(ThingWithComps.GetInspectString))]
    public static class AetherSource_ThingWithComps_Inspect_Patch
    {
        public static void Postfix(ThingWithComps __instance, ref string __result)
        {
            AetherSourceUIUtility.AppendInspectReadout(__instance, ref __result);
        }
    }

    [HarmonyPatch(typeof(Building_Art), nameof(Building_Art.GetInspectString))]
    public static class AetherSource_BuildingArt_Inspect_Patch
    {
        public static void Postfix(Building_Art __instance, ref string __result)
        {
            AetherSourceUIUtility.AppendInspectReadout(__instance, ref __result);
        }
    }

    [HarmonyPatch(typeof(Building_Bed), nameof(Building_Bed.GetInspectString))]
    public static class AetherSource_BuildingBed_Inspect_Patch
    {
        public static void Postfix(Building_Bed __instance, ref string __result)
        {
            AetherSourceUIUtility.AppendInspectReadout(__instance, ref __result);
        }
    }

    [HarmonyPatch(typeof(Plant), nameof(Plant.GetInspectString))]
    public static class AetherSource_Plant_Inspect_Patch
    {
        public static void Postfix(Plant __instance, ref string __result)
        {
            AetherSourceUIUtility.AppendInspectReadout(__instance, ref __result);
        }
    }

    [HarmonyPatch(typeof(Corpse), nameof(Corpse.GetInspectString))]
    public static class AetherSource_Corpse_Inspect_Patch
    {
        public static void Postfix(Corpse __instance, ref string __result)
        {
            AetherSourceUIUtility.AppendInspectReadout(__instance, ref __result);
        }
    }

    [HarmonyPatch(typeof(MinifiedThing), nameof(MinifiedThing.GetInspectString))]
    public static class AetherSource_MinifiedThing_Inspect_Patch
    {
        public static void Postfix(MinifiedThing __instance, ref string __result)
        {
            AetherSourceUIUtility.AppendInspectReadout(__instance, ref __result);
        }
    }

    [HarmonyPatch(typeof(ThingDef), nameof(ThingDef.SpecialDisplayStats))]
    public static class AetherSource_SpecialDisplayStats_Patch
    {
        public static void Postfix(ThingDef __instance, StatRequest req, ref IEnumerable<StatDrawEntry> __result)
        {
            if (__instance == null || !AetherFlowToggleUtility.IsEnabled)
                return;

            Thing targetThing = req.HasThing ? req.Thing : null;
            ThingDef stuff = req.StuffDef ?? targetThing?.Stuff;
            if (!AetherSourceUIUtility.TryDescribeSource(__instance, targetThing, stuff, out AetherSourceDescriptor desc) || !desc.IsValid)
                return;

            StatCategoryDef cat = DefDatabase<StatCategoryDef>.GetNamedSilentFail("Basics")
                                  ?? DefDatabase<StatCategoryDef>.GetNamedSilentFail("Building");
            if (cat == null)
            {
                var allCats = DefDatabase<StatCategoryDef>.AllDefsListForReading;
                if (allCats != null && allCats.Count > 0)
                    cat = allCats[0];
            }
            if (cat == null)
                return;

            string statLabel = desc.IsMaterialPotentialOnly
                ? (LanguageDatabase.activeLanguage != null && "TM_AetherSource_StatMaterialLabel".CanTranslate()
                    ? "TM_AetherSource_StatMaterialLabel".Translate().Resolve()
                    : "Aether resonance")
                : (LanguageDatabase.activeLanguage != null && "TM_AetherSource_StatLabel".CanTranslate()
                    ? "TM_AetherSource_StatLabel".Translate().Resolve()
                    : "Aether output");

            var entry = new StatDrawEntry(
                cat,
                statLabel,
                desc.ShortSummary,
                desc.DetailedExplanation,
                desc.DisplayPriority);

            __result = AppendStatEntry(__result, entry);
        }

        private static IEnumerable<StatDrawEntry> AppendStatEntry(IEnumerable<StatDrawEntry> original, StatDrawEntry extra)
        {
            if (original != null)
            {
                foreach (StatDrawEntry e in original)
                    yield return e;
            }
            yield return extra;
        }
    }
}
