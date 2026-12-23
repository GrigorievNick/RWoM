using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.AetherFlow
{
    public enum AetherFluidSelection : byte
    {
        Any = 0,
        PureManaOnly = 1,
        AllImpurities = 2,
        NecroticMiasma = 3,
        WildSurge = 4,
        AnimaGrace = 5,
        VoidHaze = 6
    }

    public enum AetherCrucibleFuelMode : byte
    {
        Pure = 0,
        Anima = 1,
        Wild = 2,
        Necrotic = 3,
        Void = 4
    }

    public static class AetherFluidUtility
    {
        /// <summary>
        /// Conversion ratio between solver cell impurity concentration (0..1) and pipe/crystal condensation units.
        /// Pure mana uses 1.0:1.0 (100 pipe units = 1 Pure Mana Crystal).
        /// Impurities use 2.5 pipe units per 1.0 raw concentration so air -> pipe -> outlet -> air is 100% conserved,
        /// and 1 day of Mana Crucible exhaust (~30 raw Wild Surge) condenses into ~0.75 Wild Surge Crystals (no perpetual motion).
        /// </summary>
        public const float ImpurityToPipeUnits = 2.5f;

        public static bool MatchesSlot(AetherFluidSelection sel, int impuritySlot)
        {
            return sel switch
            {
                AetherFluidSelection.Any => true,
                AetherFluidSelection.PureManaOnly => impuritySlot < 0,
                AetherFluidSelection.AllImpurities => impuritySlot >= 0,
                AetherFluidSelection.NecroticMiasma => impuritySlot == TMAetherImpurityRegistry.SlotNecrotic,
                AetherFluidSelection.WildSurge => impuritySlot == TMAetherImpurityRegistry.SlotWildSurge,
                AetherFluidSelection.AnimaGrace => impuritySlot == TMAetherImpurityRegistry.SlotAnimaGrace,
                AetherFluidSelection.VoidHaze => impuritySlot == TMAetherImpurityRegistry.SlotVoidHaze,
                _ => true
            };
        }

        public static int SpecificImpuritySlot(AetherFluidSelection sel)
        {
            return sel switch
            {
                AetherFluidSelection.NecroticMiasma => TMAetherImpurityRegistry.SlotNecrotic,
                AetherFluidSelection.WildSurge => TMAetherImpurityRegistry.SlotWildSurge,
                AetherFluidSelection.AnimaGrace => TMAetherImpurityRegistry.SlotAnimaGrace,
                AetherFluidSelection.VoidHaze => TMAetherImpurityRegistry.SlotVoidHaze,
                _ => -1
            };
        }

        public static string GetSelectionLabel(AetherFluidSelection sel)
        {
            return sel switch
            {
                AetherFluidSelection.PureManaOnly => "TM_AetherFilter_PureMana".TranslateSimple(),
                AetherFluidSelection.AllImpurities => "TM_AetherFilter_AllImpurities".TranslateSimple(),
                AetherFluidSelection.NecroticMiasma => "TM_AetherFilter_Necrotic".TranslateSimple(),
                AetherFluidSelection.WildSurge => "TM_AetherFilter_Wild".TranslateSimple(),
                AetherFluidSelection.AnimaGrace => "TM_AetherFilter_Anima".TranslateSimple(),
                AetherFluidSelection.VoidHaze => "TM_AetherFilter_Void".TranslateSimple(),
                _ => "TM_AetherFilter_Any".TranslateSimple()
            };
        }

        public static string GetSlotLabel(int impuritySlot)
        {
            if (impuritySlot < 0)
                return "TM_AetherFluid_PureMana".TranslateSimple();
            return TMAetherImpurityRegistry.GetSlot(impuritySlot)?.LabelCap ?? "Miasma";
        }

        public static Color GetFluidColor(int impuritySlot)
        {
            return impuritySlot switch
            {
                0 => new Color(0.28f, 0.86f, 0.52f),
                1 => new Color(0.82f, 0.36f, 1.00f),
                2 => new Color(0.38f, 0.94f, 0.84f),
                3 => new Color(0.88f, 0.24f, 0.38f),
                _ => new Color(0.32f, 0.88f, 1.00f)
            };
        }

        public static string GetCrystalDefNameForSlot(int impuritySlot)
        {
            return impuritySlot switch
            {
                0 => "TM_ManaCrystal_Necrotic",
                1 => "TM_ManaCrystal_Wild",
                2 => "TM_ManaCrystal_Anima",
                3 => "TM_ManaCrystal_Void",
                _ => "TM_ManaCrystal_Pure"
            };
        }

        public static string GetCrystalDefNameForFuelMode(AetherCrucibleFuelMode mode)
        {
            return mode switch
            {
                AetherCrucibleFuelMode.Anima => "TM_ManaCrystal_Anima",
                AetherCrucibleFuelMode.Wild => "TM_ManaCrystal_Wild",
                AetherCrucibleFuelMode.Necrotic => "TM_ManaCrystal_Necrotic",
                AetherCrucibleFuelMode.Void => "TM_ManaCrystal_Void",
                _ => "TM_ManaCrystal_Pure"
            };
        }

        public static bool TryGetFuelModeForCrystalDef(string defName, out AetherCrucibleFuelMode mode)
        {
            switch (defName)
            {
                case "TM_ManaCrystal_Pure":
                    mode = AetherCrucibleFuelMode.Pure;
                    return true;
                case "TM_ManaCrystal_Anima":
                    mode = AetherCrucibleFuelMode.Anima;
                    return true;
                case "TM_ManaCrystal_Wild":
                    mode = AetherCrucibleFuelMode.Wild;
                    return true;
                case "TM_ManaCrystal_Necrotic":
                    mode = AetherCrucibleFuelMode.Necrotic;
                    return true;
                case "TM_ManaCrystal_Void":
                    mode = AetherCrucibleFuelMode.Void;
                    return true;
                default:
                    mode = AetherCrucibleFuelMode.Pure;
                    return false;
            }
        }
    }

    // ==================== 1. Pressurized Pump Conduit Network ====================

    /// <summary>
    /// Public extension point for add-on buildings that connect to an <see cref="AetherPipeNetwork"/>
    /// and consume pressurized Pure Mana (-1) or dissolved impurities (0..3) directly from pipes.
    /// </summary>
    public interface IAetherPipeConsumer
    {
        bool CanAcceptFromPipe { get; }
        float AcceptFluidFromPipe(int impuritySlot, float offeredPipeUnits);
    }

    /// <summary>
    /// Connected graph of TM_AetherConduit pipes, Selective Pumps, Pump Outlets, Reservoirs, and Crystallizers.
    /// Routes pumped mana or specific miasmas conservatively from sources to downstream consumers.
    /// </summary>
    public sealed class AetherPipeNetwork
    {
        public int NetworkId;
        public readonly HashSet<IntVec3> ConduitCells = new HashSet<IntVec3>();
        public readonly List<CompAetherPump> Pumps = new List<CompAetherPump>();
        public readonly List<CompAetherOutlet> Outlets = new List<CompAetherOutlet>();
        public readonly List<CompAetherReservoir> Reservoirs = new List<CompAetherReservoir>();
        public readonly List<CompAetherCrystallizer> Crystallizers = new List<CompAetherCrystallizer>();
        public readonly List<CompAetherTurretFeed> Turrets = new List<CompAetherTurretFeed>();
        public readonly List<ColonyAtlas.CompColonyHeart> ColonyHearts = new List<ColonyAtlas.CompColonyHeart>();
        public readonly List<IAetherPipeConsumer> ExternalConsumers = new List<IAetherPipeConsumer>();

        public bool HasDownstreamConsumers(Thing sender)
        {
            for (int i = 0; i < Turrets.Count; i++)
            {
                if (Turrets[i]?.parent != sender && Turrets[i].CanAcceptFromPipe)
                    return true;
            }
            for (int i = 0; i < ColonyHearts.Count; i++)
            {
                if (ColonyHearts[i]?.parent != sender && ColonyHearts[i].CanAcceptPureManaFromPipe)
                    return true;
            }
            for (int i = 0; i < Crystallizers.Count; i++)
            {
                if (Crystallizers[i]?.parent != sender && Crystallizers[i].IsActive)
                    return true;
            }
            for (int i = 0; i < ExternalConsumers.Count; i++)
            {
                IAetherPipeConsumer ext = ExternalConsumers[i];
                if (ext != null && (sender == null || (ext as ThingComp)?.parent != sender) && ext.CanAcceptFromPipe)
                    return true;
            }
            for (int i = 0; i < Reservoirs.Count; i++)
            {
                if (Reservoirs[i]?.parent != sender && Reservoirs[i].CanAcceptFromPipe)
                    return true;
            }
            for (int i = 0; i < Outlets.Count; i++)
            {
                if (Outlets[i]?.parent != sender && Outlets[i].IsValveOpen)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Routes pipeUnits of fluid (impuritySlot == -1 for Pure Mana, 0..3 for Impurities) into connected
        /// Turrets -> Colony Hearts -> Crystallizers -> External Consumers -> Reservoirs -> open Pump Outlets.
        /// Returns the exact amount accepted/discharged.
        /// </summary>
        public float PushFluid(
            ViscousAetherSolver solver,
            int impuritySlot,
            float pipeUnits,
            Thing sender,
            bool allowReservoirs = true,
            bool allowOutlets = true)
        {
            if (pipeUnits <= 0.0001f) return 0f;
            float remaining = pipeUnits;

            // 0. Feed active Aether Arc Turrets first so tactical defenses stay pressurized
            for (int i = 0; i < Turrets.Count && remaining > 0.0001f; i++)
            {
                CompAetherTurretFeed turr = Turrets[i];
                if (turr == null || turr.parent == sender || !turr.CanAcceptFromPipe) continue;
                float taken = turr.AcceptFluidFromPipe(impuritySlot, remaining);
                remaining -= taken;
            }

            // 0b. Feed connected Heart of the Colony with Pure Mana so Colony Atlas resonance stays pressurized
            if (impuritySlot < 0)
            {
                for (int i = 0; i < ColonyHearts.Count && remaining > 0.0001f; i++)
                {
                    ColonyAtlas.CompColonyHeart heart = ColonyHearts[i];
                    if (heart == null || heart.parent == sender || !heart.CanAcceptPureManaFromPipe) continue;
                    float taken = heart.AcceptFluidFromPipe(impuritySlot, remaining);
                    remaining -= taken;
                }
            }

            // 1. Feed active Crystallizers next
            for (int i = 0; i < Crystallizers.Count && remaining > 0.0001f; i++)
            {
                CompAetherCrystallizer cryst = Crystallizers[i];
                if (cryst == null || cryst.parent == sender || !cryst.IsActive) continue;
                float taken = cryst.AcceptFluidFromPipe(impuritySlot, remaining);
                remaining -= taken;
            }

            // 1b. Feed external add-on pipe consumers (e.g., Aether Appliances & Generators)
            for (int i = 0; i < ExternalConsumers.Count && remaining > 0.0001f; i++)
            {
                IAetherPipeConsumer ext = ExternalConsumers[i];
                if (ext == null || (sender != null && (ext as ThingComp)?.parent == sender) || !ext.CanAcceptFromPipe) continue;
                float taken = ext.AcceptFluidFromPipe(impuritySlot, remaining);
                remaining -= taken;
            }

            // 2. Buffer into connected Reservoirs
            if (allowReservoirs && remaining > 0.0001f)
            {
                for (int i = 0; i < Reservoirs.Count && remaining > 0.0001f; i++)
                {
                    CompAetherReservoir res = Reservoirs[i];
                    if (res == null || res.parent == sender || !res.CanAcceptFromPipe) continue;
                    float taken = res.AcceptFluidFromPipe(impuritySlot, remaining);
                    remaining -= taken;
                }
            }

            // 3. Discharge remaining fluid across open Pump Outlets
            if (allowOutlets && remaining > 0.0001f && solver != null)
            {
                int openCount = 0;
                for (int i = 0; i < Outlets.Count; i++)
                {
                    if (Outlets[i] != null && Outlets[i].parent != sender && Outlets[i].IsValveOpen)
                        openCount++;
                }
                if (openCount > 0)
                {
                    float share = remaining / openCount;
                    float dischargedTotal = 0f;
                    for (int i = 0; i < Outlets.Count; i++)
                    {
                        CompAetherOutlet outlet = Outlets[i];
                        if (outlet == null || outlet.parent == sender || !outlet.IsValveOpen) continue;
                        dischargedTotal += outlet.DischargeFluidToAir(solver, impuritySlot, share);
                    }
                    remaining = Mathf.Max(0f, remaining - dischargedTotal);
                }
            }

            return Mathf.Clamp(pipeUnits - remaining, 0f, pipeUnits);
        }
    }

    // ==================== 2. Pump Outlet / Discharge Bollard (#6) ====================

    public class CompProperties_AetherOutlet : CompProperties
    {
        public float maxDischargePerStep = 1.60f;

        public CompProperties_AetherOutlet()
        {
            compClass = typeof(CompAetherOutlet);
        }
    }

    public sealed class CompAetherOutlet : ThingComp
    {
        public const float DefaultMaxTargetDensity = 2.00f;
        public const float DefaultMaxTargetImpurity = 0.20f;

        private int lastDischargedSlot = -2; // -2 = none, -1 = pure, 0..3 = impurity
        private float recentDischargeAmount;
        private int lastDischargeTick = -9999;

        // Pressure & concentration regulator thresholds
        private bool enableDensityLimit = true;
        private float maxTargetDensity = DefaultMaxTargetDensity;
        private bool enableImpurityLimit;
        private float maxTargetImpurity = DefaultMaxTargetImpurity;
        private bool densityPaused;
        private bool impurityPaused;

        public CompProperties_AetherOutlet Props => (CompProperties_AetherOutlet)props;

        public bool EnableDensityLimit
        {
            get => enableDensityLimit;
            set => enableDensityLimit = value;
        }

        public float MaxTargetDensity
        {
            get => maxTargetDensity;
            set => maxTargetDensity = Mathf.Clamp(value, 0.50f, ViscousAetherSolver.MaxDensity);
        }

        public bool EnableImpurityLimit
        {
            get => enableImpurityLimit;
            set => enableImpurityLimit = value;
        }

        public float MaxTargetImpurity
        {
            get => maxTargetImpurity;
            set => maxTargetImpurity = Mathf.Clamp(value, 0.05f, 1.00f);
        }

        public bool IsPausedByDensityLimit => densityPaused;
        public bool IsPausedByImpurityLimit => impurityPaused;

        public bool IsValveOpen =>
            parent != null
            && parent.Spawned
            && !parent.IsBrokenDown()
            && FlickUtility.WantsToBeOn(parent);

        public void ResetToSafePresets()
        {
            enableDensityLimit = true;
            maxTargetDensity = DefaultMaxTargetDensity;
            enableImpurityLimit = false;
            maxTargetImpurity = DefaultMaxTargetImpurity;
            densityPaused = false;
            impurityPaused = false;
        }

        public void DisableAllThresholds()
        {
            enableDensityLimit = false;
            enableImpurityLimit = false;
            densityPaused = false;
            impurityPaused = false;
        }

        public float DischargeFluidToAir(ViscousAetherSolver solver, int impuritySlot, float pipeUnits)
        {
            if (!IsValveOpen || solver == null || pipeUnits <= 0.0001f) return 0f;
            IntVec3 pos = parent.Position;
            if (!solver.InBounds(pos.x, pos.z)) return 0f;

            float allowed = Mathf.Min(pipeUnits, Props.maxDischargePerStep);
            int centerIdx = solver.CellToIndex(pos.x, pos.z);

            if (impuritySlot < 0)
            {
                LocalAetherCellSample s = solver.SampleIndex(centerIdx);
                float effectiveCap = enableDensityLimit
                    ? Mathf.Min(maxTargetDensity, ViscousAetherSolver.MaxDensity)
                    : ViscousAetherSolver.MaxDensity;

                if (enableDensityLimit)
                {
                    float resumeBelow = Mathf.Max(0.05f, effectiveCap - 0.05f);
                    if (!densityPaused && s.Density >= effectiveCap - 0.001f)
                        densityPaused = true;
                    else if (densityPaused && s.Density <= resumeBelow + 0.001f)
                        densityPaused = false;

                    if (densityPaused)
                        return 0f;
                }
                else
                {
                    densityPaused = false;
                }

                float roomHeadroom = Mathf.Max(0f, effectiveCap - s.Density);
                float centerPut = Mathf.Min(allowed, roomHeadroom);
                if (centerPut > 0f)
                    solver.AddDensityImmediate(centerIdx, centerPut);

                float spill = allowed - centerPut;
                if (spill > 0.001f)
                {
                    foreach (IntVec3 adj in GenAdj.CardinalDirections)
                    {
                        if (spill <= 0.001f) break;
                        IntVec3 nc = pos + adj;
                        if (!solver.InBounds(nc.x, nc.z)) continue;
                        int nIdx = solver.CellToIndex(nc.x, nc.z);
                        if (solver.Permeability[nIdx] <= 0.05f && solver.DuctMask[nIdx] == 0) continue;
                        float nHead = Mathf.Max(0f, effectiveCap - solver.SampleIndex(nIdx).Density);
                        float put = Mathf.Min(spill, Mathf.Min(allowed * 0.35f, nHead));
                        if (put > 0f)
                        {
                            solver.AddDensityImmediate(nIdx, put);
                            solver.AddVelocityImmediate(nIdx, adj.x * 0.12f, adj.z * 0.12f);
                            spill -= put;
                        }
                    }
                }
                float actual = allowed - spill;
                if (actual > 0.0005f)
                    RecordDischarge(-1, actual);
                return actual;
            }
            else
            {
                float rawConc = allowed / AetherFluidUtility.ImpurityToPipeUnits;
                LocalAetherCellSample s = solver.SampleIndex(centerIdx);
                float cur = s.GetImpurity(impuritySlot);
                float impCap = enableImpurityLimit ? Mathf.Clamp01(maxTargetImpurity) : 1.0f;

                if (enableImpurityLimit)
                {
                    float resumeBelow = Mathf.Max(0.01f, impCap - 0.05f);
                    if (!impurityPaused && cur >= impCap - 0.0005f)
                        impurityPaused = true;
                    else if (impurityPaused && cur <= resumeBelow + 0.0005f)
                        impurityPaused = false;

                    if (impurityPaused)
                        return 0f;
                }
                else
                {
                    impurityPaused = false;
                }

                float putCenter = Mathf.Min(rawConc, Mathf.Max(0f, impCap - cur));
                if (putCenter > 0f)
                    solver.AddImpurityImmediate(centerIdx, impuritySlot, putCenter);

                float spillConc = rawConc - putCenter;
                if (spillConc > 0.0005f)
                {
                    foreach (IntVec3 adj in GenAdj.CardinalDirections)
                    {
                        if (spillConc <= 0.0005f) break;
                        IntVec3 nc = pos + adj;
                        if (!solver.InBounds(nc.x, nc.z)) continue;
                        int nIdx = solver.CellToIndex(nc.x, nc.z);
                        if (solver.Permeability[nIdx] <= 0.05f || solver.FilterGrateMask[nIdx] != 0) continue;
                        float nHead = Mathf.Max(0f, impCap - solver.SampleIndex(nIdx).GetImpurity(impuritySlot));
                        float put = Mathf.Min(spillConc, nHead);
                        if (put > 0f)
                        {
                            solver.AddImpurityImmediate(nIdx, impuritySlot, put);
                            solver.AddVelocityImmediate(nIdx, adj.x * 0.10f, adj.z * 0.10f);
                            spillConc -= put;
                        }
                    }
                }
                float actualPipe = (rawConc - spillConc) * AetherFluidUtility.ImpurityToPipeUnits;
                if (actualPipe > 0.0005f)
                    RecordDischarge(impuritySlot, actualPipe);
                return actualPipe;
            }
        }

        private void RecordDischarge(int slot, float pipeUnits)
        {
            lastDischargedSlot = slot;
            recentDischargeAmount = pipeUnits;
            lastDischargeTick = Find.TickManager?.TicksGame ?? 0;
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra())
                yield return g;

            yield return new Command_Action
            {
                defaultLabel = "TM_AetherAuto_Btn".Translate(),
                defaultDesc = "TM_AetherOutlet_AutoDesc".Translate(),
                icon = AetherAutomationClipboard.ThresholdsIcon,
                action = () => Find.WindowStack?.Add(new Dialog_AetherAutomationThresholds(this))
            };

            yield return new Command_Action
            {
                defaultLabel = "CommandCopyZoneSettingsLabel".Translate(),
                defaultDesc = "TM_AetherAuto_CopyDesc".Translate(),
                icon = AetherAutomationClipboard.CopyIcon,
                action = () => AetherAutomationClipboard.CopyFrom(this)
            };

            if (AetherAutomationClipboard.HasOutletSettings)
            {
                yield return new Command_Action
                {
                    defaultLabel = "CommandPasteZoneSettingsLabel".Translate(),
                    defaultDesc = "TM_AetherAuto_PasteDesc".Translate(),
                    icon = AetherAutomationClipboard.PasteIcon,
                    action = () => AetherAutomationClipboard.PasteInto(this)
                };
            }
        }

        public override void PostDrawExtraSelectionOverlays()
        {
            base.PostDrawExtraSelectionOverlays();
            if (parent?.Map != null)
                MapComponent_AetherFlow.For(parent.Map)?.DrawPipeConduitHighlights();
        }

        public override string CompInspectStringExtra()
        {
            if (!IsValveOpen)
                return "TM_AetherOutlet_Closed".TranslateSimple();

            if (densityPaused && enableDensityLimit)
            {
                int capPct = Mathf.RoundToInt(maxTargetDensity * 100f);
                int resPct = Mathf.RoundToInt(Mathf.Max(0.05f, maxTargetDensity - 0.05f) * 100f);
                return "TM_AetherOutlet_PausedDensity".Translate(capPct, resPct);
            }
            if (impurityPaused && enableImpurityLimit)
            {
                int capPct = Mathf.RoundToInt(maxTargetImpurity * 100f);
                int resPct = Mathf.RoundToInt(Mathf.Max(0.01f, maxTargetImpurity - 0.05f) * 100f);
                return "TM_AetherOutlet_PausedImpurity".Translate(capPct, resPct);
            }

            int now = Find.TickManager?.TicksGame ?? 0;
            bool connected = parent?.Map != null && MapComponent_AetherFlow.For(parent.Map)?.GetPipeNetworkFor(parent) != null;
            if (lastDischargedSlot >= -1 && now - lastDischargeTick <= 120)
            {
                return "TM_AetherOutlet_Active".Translate(
                    AetherFluidUtility.GetSlotLabel(lastDischargedSlot),
                    (recentDischargeAmount * 4f).ToString("F2"));
            }
            return connected
                ? "TM_AetherOutlet_IdleConnected".TranslateSimple()
                : "TM_AetherOutlet_NoPipe".TranslateSimple();
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref enableDensityLimit, "TM_outletEnableRhoCap", true);
            Scribe_Values.Look(ref maxTargetDensity, "TM_outletMaxRho", DefaultMaxTargetDensity);
            Scribe_Values.Look(ref enableImpurityLimit, "TM_outletEnableImpCap", false);
            Scribe_Values.Look(ref maxTargetImpurity, "TM_outletMaxImp", DefaultMaxTargetImpurity);
            Scribe_Values.Look(ref densityPaused, "TM_outletRhoPaused", false);
            Scribe_Values.Look(ref impurityPaused, "TM_outletImpPaused", false);
        }
    }

    // ==================== 3. Mana & Miasma Crystallizer (#9) ====================

    public class CompProperties_AetherCrystallizer : CompProperties
    {
        public float unitsPerCrystal = 500f;
        public float maxAcceptPerStep = 2.40f;
        public int formationTicks = 60000; // 1 in-game day (60,000 ticks)

        public CompProperties_AetherCrystallizer()
        {
            compClass = typeof(CompAetherCrystallizer);
        }
    }

    public sealed class CompAetherCrystallizer : ThingComp
    {
        private float accumulatedUnits;
        private int activeBatchSlot = -2; // -2 = empty chamber, -1 = pure mana, 0..3 = impurity
        private bool isFormingCrystal;
        private int formationTicksRemaining;
        private int formationFluidSlot = -2;
        private AetherFluidSelection targetFilter = AetherFluidSelection.Any;
        private int totalCrystalsProduced;
        private string lastProducedCrystalDefName;

        public CompProperties_AetherCrystallizer Props => (CompProperties_AetherCrystallizer)props;
        public float AccumulatedUnits => accumulatedUnits;
        public int ActiveBatchSlot => activeBatchSlot;
        public bool IsFormingCrystal => isFormingCrystal;
        public int FormationTicksRemaining => formationTicksRemaining;
        public int FormationFluidSlot => formationFluidSlot;
        public int TotalCrystalsProduced => totalCrystalsProduced;
        public string LastProducedCrystalDefName => lastProducedCrystalDefName;
        public float Progress01 => Props.unitsPerCrystal > 0f ? Mathf.Clamp01(accumulatedUnits / Props.unitsPerCrystal) : 0f;
        public float FormationProgress01
        {
            get
            {
                if (!isFormingCrystal || Props.formationTicks <= 0) return 0f;
                return Mathf.Clamp01(1f - (float)formationTicksRemaining / Props.formationTicks);
            }
        }

        public AetherFluidSelection TargetFilter
        {
            get => targetFilter;
            set => targetFilter = value;
        }

        public bool IsActive
        {
            get
            {
                if (parent == null || !parent.Spawned || parent.IsBrokenDown()) return false;
                if (!FlickUtility.WantsToBeOn(parent)) return false;
                var pwr = parent.GetComp<CompPowerTrader>();
                return pwr == null || pwr.PowerOn;
            }
        }

        public override void CompTick()
        {
            base.CompTick();
            if (isFormingCrystal)
                StepFormation(1);
        }

        public void StepFormation(int ticks)
        {
            if (!isFormingCrystal || !IsActive || ticks <= 0) return;
            formationTicksRemaining -= ticks;
            if (formationTicksRemaining <= 0)
            {
                int slot = formationFluidSlot;
                isFormingCrystal = false;
                formationTicksRemaining = 0;
                formationFluidSlot = -2;
                SpawnCondensedCrystal(slot);
            }
        }

        public float AcceptFluidFromPipe(int impuritySlot, float offeredPipeUnits)
        {
            if (!IsActive || offeredPipeUnits <= 0.0001f) return 0f;
            if (isFormingCrystal) return 0f;
            if (!AetherFluidUtility.MatchesSlot(targetFilter, impuritySlot))
                return 0f;

            if (activeBatchSlot != -2 && activeBatchSlot != impuritySlot && accumulatedUnits > 0.01f)
                return 0f;

            float space = Mathf.Max(0f, Props.unitsPerCrystal - accumulatedUnits);
            float accepted = Mathf.Min(offeredPipeUnits, Mathf.Min(Props.maxAcceptPerStep, space));
            if (accepted <= 0.0001f) return 0f;

            activeBatchSlot = impuritySlot;
            accumulatedUnits += accepted;

            if (accumulatedUnits >= Props.unitsPerCrystal - 0.0001f)
            {
                int slot = activeBatchSlot;
                accumulatedUnits = 0f;
                activeBatchSlot = -2;
                if (Props.formationTicks <= 0)
                {
                    SpawnCondensedCrystal(slot);
                }
                else
                {
                    isFormingCrystal = true;
                    formationFluidSlot = slot;
                    formationTicksRemaining = Props.formationTicks;
                }
            }

            return accepted;
        }

        private void SpawnCondensedCrystal(int impuritySlot)
        {
            string defName = AetherFluidUtility.GetCrystalDefNameForSlot(impuritySlot);
            totalCrystalsProduced++;
            lastProducedCrystalDefName = defName;

            if (parent?.Map?.terrainGrid == null) return;
            ThingDef crystalDef = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (crystalDef == null) return;

            Thing crystal = ThingMaker.MakeThing(crystalDef);
            crystal.stackCount = 1;

            IntVec3 dropCell = parent.InteractionCell.InBounds(parent.Map) ? parent.InteractionCell : parent.Position;
            GenPlace.TryPlaceThing(crystal, dropCell, parent.Map, ThingPlaceMode.Near);
        }

        public void PurgeChamber()
        {
            accumulatedUnits = 0f;
            activeBatchSlot = -2;
            isFormingCrystal = false;
            formationTicksRemaining = 0;
            formationFluidSlot = -2;
        }

        public override void PostDraw()
        {
            base.PostDraw();
            if (parent == null || !parent.Spawned || (!isFormingCrystal && accumulatedUnits <= 0.5f)) return;

            int colorSlot = isFormingCrystal ? formationFluidSlot : activeBatchSlot;
            Color barCol = AetherFluidUtility.GetFluidColor(colorSlot == -2 ? -1 : colorSlot);
            GenDraw.FillableBarRequest r = default;
            r.center = parent.DrawPos + Vector3.up * 0.1f + new Vector3(0f, 0f, -0.55f);
            r.size = new Vector2(1.10f, 0.14f);
            r.fillPercent = isFormingCrystal ? FormationProgress01 : Progress01;
            r.filledMat = SolidColorMaterials.SimpleSolidColorMaterial(barCol);
            r.unfilledMat = SolidColorMaterials.SimpleSolidColorMaterial(new Color(0.12f, 0.14f, 0.18f));
            r.margin = 0.03f;
            GenDraw.DrawFillableBar(r);
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra())
                yield return g;

            yield return new Command_Action
            {
                defaultLabel = "TM_AetherCrystallizer_FilterBtn".Translate(AetherFluidUtility.GetSelectionLabel(targetFilter)),
                defaultDesc = "TM_AetherCrystallizer_FilterDesc".Translate(),
                icon = AetherOverlayUI.OverlayIcon,
                action = () =>
                {
                    var opts = new List<FloatMenuOption>();
                    foreach (AetherFluidSelection sel in Enum.GetValues(typeof(AetherFluidSelection)))
                    {
                        AetherFluidSelection localSel = sel;
                        opts.Add(new FloatMenuOption(AetherFluidUtility.GetSelectionLabel(localSel), () => targetFilter = localSel));
                    }
                    Find.WindowStack?.Add(new FloatMenu(opts));
                }
            };

            if (accumulatedUnits > 0.1f || isFormingCrystal)
            {
                yield return new Command_Action
                {
                    defaultLabel = "TM_AetherCrystallizer_PurgeBtn".Translate(),
                    defaultDesc = "TM_AetherCrystallizer_PurgeDesc".Translate(),
                    icon = TexCommand.ForbidOn,
                    action = PurgeChamber
                };
            }
        }

        public override void PostDrawExtraSelectionOverlays()
        {
            base.PostDrawExtraSelectionOverlays();
            if (parent?.Map != null)
                MapComponent_AetherFlow.For(parent.Map)?.DrawPipeConduitHighlights();
        }

        public override string CompInspectStringExtra()
        {
            string filt = AetherFluidUtility.GetSelectionLabel(targetFilter);
            if (isFormingCrystal)
            {
                string formName = AetherFluidUtility.GetSlotLabel(formationFluidSlot);
                int formPct = Mathf.RoundToInt(FormationProgress01 * 100f);
                float hoursLeft = Mathf.Max(0f, formationTicksRemaining / 2500f);
                return "TM_AetherCrystallizer_InspectForming".Translate(
                    formName,
                    formPct,
                    hoursLeft.ToString("F1"),
                    filt);
            }
            if (activeBatchSlot == -2 || accumulatedUnits < 0.05f)
                return "TM_AetherCrystallizer_InspectEmpty".Translate(filt);

            string batchName = AetherFluidUtility.GetSlotLabel(activeBatchSlot);
            int pct = Mathf.RoundToInt(Progress01 * 100f);
            return "TM_AetherCrystallizer_InspectProgress".Translate(
                batchName,
                pct,
                accumulatedUnits.ToString("F1"),
                Props.unitsPerCrystal.ToString("F0"),
                filt);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref accumulatedUnits, "TM_crystAccumUnits", 0f);
            Scribe_Values.Look(ref activeBatchSlot, "TM_crystBatchSlot", -2);
            Scribe_Values.Look(ref isFormingCrystal, "TM_crystIsForming", false);
            Scribe_Values.Look(ref formationTicksRemaining, "TM_crystFormTicksRem", 0);
            Scribe_Values.Look(ref formationFluidSlot, "TM_crystFormSlot", -2);
            Scribe_Values.Look(ref targetFilter, "TM_crystTargetFilter", AetherFluidSelection.Any);
            Scribe_Values.Look(ref totalCrystalsProduced, "TM_crystProducedTotal", 0);
        }
    }

    // ==================== 4. Mana Crucible (#11, 11-A Wild Surge Exhaust, 12-1 Alt Crystal Fuels) ====================

    public class CompProperties_ManaCrucible : CompProperties
    {
        public float effectRadius = 5.9f;
        public float pureSpeedOffset = 3.00f;     // +300% production workbench speed
        public float animaSpeedOffset = 1.80f;    // +180% speed + comfort/healing aura
        public float wildSpeedOffset = 4.00f;     // +400% overclock speed (2 crystals/day)
        public float necroticSpeedOffset = 3.50f; // +350% speed + undead repair
        public float voidSpeedOffset = 3.00f;     // +300% speed + arcane structure boost

        public CompProperties_ManaCrucible()
        {
            compClass = typeof(CompManaCrucible);
        }
    }

    public sealed class CompManaCrucible : ThingComp
    {
        public const float DefaultMaxImpurityCutoff = 0.20f;
        public const float DefaultMaxDensityCutoff = 2.00f;
        public const int CrafterGraceTicks = 90;

        private AetherCrucibleFuelMode desiredFuelMode = AetherCrucibleFuelMode.Pure;
        private AetherCrucibleFuelMode loadedFuelMode = AetherCrucibleFuelMode.Pure;
        private float standaloneFuelBuffer; // Fallback fuel storage when tested headlessly without CompRefuelable
        private string lastEjectedCrystalDefName;
        private int lastEjectedCrystalCount;

        // Safety cutoffs (safe presets enabled by default) & smart demand mode
        private bool enableImpurityCutoff = true;
        private float maxImpurityCutoff = DefaultMaxImpurityCutoff;
        private bool enableDensityCutoff = true;
        private float maxDensityCutoff = DefaultMaxDensityCutoff;
        private bool burnOnlyWhenCrafting;

        // Hysteresis latches & live crafter activity tracking
        private bool pausedByImpurity;
        private bool pausedByDensity;
        private int crafterGraceRemaining;
        private bool cachedPawnCraftingNearby;
        private int pawnScanCounter;

        public CompProperties_ManaCrucible Props => (CompProperties_ManaCrucible)props;
        public AetherCrucibleFuelMode DesiredFuelMode => desiredFuelMode;
        public AetherCrucibleFuelMode LoadedFuelMode => loadedFuelMode;
        public string LastEjectedCrystalDefName => lastEjectedCrystalDefName;
        public int LastEjectedCrystalCount => lastEjectedCrystalCount;

        public bool EnableImpurityCutoff
        {
            get => enableImpurityCutoff;
            set
            {
                enableImpurityCutoff = value;
                if (!value) pausedByImpurity = false;
            }
        }

        public float MaxImpurityCutoff
        {
            get => maxImpurityCutoff;
            set => maxImpurityCutoff = Mathf.Clamp(value, 0.05f, 0.95f);
        }

        public bool EnableDensityCutoff
        {
            get => enableDensityCutoff;
            set
            {
                enableDensityCutoff = value;
                if (!value) pausedByDensity = false;
            }
        }

        public float MaxDensityCutoff
        {
            get => maxDensityCutoff;
            set => maxDensityCutoff = Mathf.Clamp(value, 1.00f, ViscousAetherSolver.MaxDensity);
        }

        public bool BurnOnlyWhenCrafting
        {
            get => burnOnlyWhenCrafting;
            set => burnOnlyWhenCrafting = value;
        }

        public bool IsPausedByImpurity => pausedByImpurity;
        public bool IsPausedByDensity => pausedByDensity;
        public bool IsPausedByThreshold => pausedByImpurity || pausedByDensity;

        public ThingDef DesiredCrystalDef =>
            DefDatabase<ThingDef>.GetNamedSilentFail(AetherFluidUtility.GetCrystalDefNameForFuelMode(desiredFuelMode));

        public ThingDef LoadedCrystalDef =>
            DefDatabase<ThingDef>.GetNamedSilentFail(AetherFluidUtility.GetCrystalDefNameForFuelMode(loadedFuelMode));

        public float RemainingCrystals
        {
            get
            {
                var refuel = parent?.GetComp<CompRefuelable>();
                return refuel != null ? refuel.Fuel : standaloneFuelBuffer;
            }
        }

        public bool HasFuelAndSwitchedOn
        {
            get
            {
                if (!AetherFlowToggleUtility.IsEnabled) return false;
                if (parent == null || !parent.Spawned || parent.IsBrokenDown()) return false;
                if (!FlickUtility.WantsToBeOn(parent)) return false;
                return RemainingCrystals > 0.0001f;
            }
        }

        public bool IsWaitingForCrafter =>
            HasFuelAndSwitchedOn
            && !IsPausedByThreshold
            && burnOnlyWhenCrafting
            && !IsCrafterActiveNearby();

        /// <summary>
        /// True whenever the crucible is fueled, switched on, and not tripped by a safety pollution/density cutoff.
        /// Keeps WorkTableWorkSpeedFactor ready immediately when a colonist starts crafting in Eco Mode without stat-cache lag.
        /// </summary>
        public bool ProvidesWorkbenchSpeedBonus =>
            HasFuelAndSwitchedOn && !IsPausedByThreshold;

        /// <summary>
        /// True only while the crucible is actively consuming crystal fuel and emitting workshop exhaust.
        /// Freezes crystal consumption completely during safety threshold pauses and Eco Mode idle periods.
        /// </summary>
        public bool IsBurningCrystal =>
            HasFuelAndSwitchedOn
            && !IsPausedByThreshold
            && (!burnOnlyWhenCrafting || IsCrafterActiveNearby());

        public float CurrentWorkSpeedOffset
        {
            get
            {
                if (!ProvidesWorkbenchSpeedBonus) return 0f;
                return loadedFuelMode switch
                {
                    AetherCrucibleFuelMode.Anima => Props.animaSpeedOffset,
                    AetherCrucibleFuelMode.Wild => Props.wildSpeedOffset,
                    AetherCrucibleFuelMode.Necrotic => Props.necroticSpeedOffset,
                    AetherCrucibleFuelMode.Void => Props.voidSpeedOffset,
                    _ => Props.pureSpeedOffset
                };
            }
        }

        public float DailyCrystalConsumption =>
            loadedFuelMode == AetherCrucibleFuelMode.Wild ? 2.0f : 1.0f;

        public void ResetToSafePresets()
        {
            enableImpurityCutoff = true;
            maxImpurityCutoff = DefaultMaxImpurityCutoff;
            enableDensityCutoff = true;
            maxDensityCutoff = DefaultMaxDensityCutoff;
            burnOnlyWhenCrafting = false;
            pausedByImpurity = false;
            pausedByDensity = false;
        }

        public void DisableAllThresholds()
        {
            enableImpurityCutoff = false;
            enableDensityCutoff = false;
            burnOnlyWhenCrafting = false;
            pausedByImpurity = false;
            pausedByDensity = false;
        }

        public void NotifyNearbyWorkbenchUsed()
        {
            crafterGraceRemaining = CrafterGraceTicks;
        }

        public bool IsCrafterActiveNearby()
        {
            if (crafterGraceRemaining > 0)
                return true;
            return cachedPawnCraftingNearby;
        }

        public void RefreshCrafterActivityNow()
        {
            cachedPawnCraftingNearby = ScanForActivePawnAtNearbyWorkTable();
        }

        private bool ScanForActivePawnAtNearbyWorkTable()
        {
            var pawns = parent?.Map?.mapPawns?.AllPawnsSpawned;
            if (pawns == null || pawns.Count == 0) return false;
            float radSq = Props.effectRadius * Props.effectRadius;
            float pawnSearchRadSq = (Props.effectRadius + 3.5f) * (Props.effectRadius + 3.5f);
            IntVec3 center = parent.Position;

            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || p.Downed || !p.Spawned) continue;
                if (p.Position.DistanceToSquared(center) > pawnSearchRadSq) continue;
                if (!Compatibility.TrueLevelsCompat.AreOnSameValidLevel(parent.Map, center, p.Position)) continue;
                if (p.pather != null && p.pather.Moving) continue;

                Thing target = p.CurJob?.targetA.Thing;
                if (target is not Building b || !b.Spawned) continue;
                if (!(b is Building_WorkTable || b.def?.IsWorkTable == true)) continue;
                if (b.Position.DistanceToSquared(center) > radSq) continue;
                if (!Compatibility.TrueLevelsCompat.AreOnSameValidLevel(parent.Map, center, b.Position)) continue;

                if (p.Position == b.InteractionCell || p.Position.AdjacentTo8WayOrInside(b))
                    return true;
            }
            return false;
        }

        public static float SampleHarmfulImpurity(LocalAetherCellSample s)
        {
            // Exclude beneficial Anima Grace (Impurity2) so Anima crystals & Mana-Wood sculptures never trip safety shutdown
            return Mathf.Max(s.Impurity0, Mathf.Max(s.Impurity1, s.Impurity3));
        }

        public void EvaluateThresholds(ViscousAetherSolver solver)
        {
            if (!HasFuelAndSwitchedOn || solver == null || parent == null)
            {
                pausedByImpurity = false;
                pausedByDensity = false;
                return;
            }

            IntVec3 pos = parent.Position;
            if (!solver.InBounds(pos.x, pos.z)) return;
            LocalAetherCellSample s = solver.SampleIndex(solver.CellToIndex(pos.x, pos.z));

            if (enableImpurityCutoff)
            {
                float harmfulImp = SampleHarmfulImpurity(s);
                float resumeImp = Mathf.Max(0.01f, maxImpurityCutoff - 0.05f);
                if (!pausedByImpurity && harmfulImp >= maxImpurityCutoff - 0.0005f)
                    pausedByImpurity = true;
                else if (pausedByImpurity && harmfulImp <= resumeImp + 0.0005f)
                    pausedByImpurity = false;
            }
            else
            {
                pausedByImpurity = false;
            }

            if (enableDensityCutoff)
            {
                float resumeRho = Mathf.Max(0.10f, maxDensityCutoff - 0.10f);
                if (!pausedByDensity && s.Density >= maxDensityCutoff - 0.001f)
                    pausedByDensity = true;
                else if (pausedByDensity && s.Density <= resumeRho + 0.001f)
                    pausedByDensity = false;
            }
            else
            {
                pausedByDensity = false;
            }
        }

        public void SetFuelMode(AetherCrucibleFuelMode newMode, bool ejectMismatchedWholeCrystals = true)
        {
            if (desiredFuelMode == newMode) return;
            desiredFuelMode = newMode;

            if (ejectMismatchedWholeCrystals && RemainingCrystals > 0.001f && loadedFuelMode != newMode)
            {
                EjectLoadedCrystals();
            }
            if (RemainingCrystals <= 0.001f)
            {
                loadedFuelMode = newMode;
            }
        }

        public void LoadCrystalsDirect(AetherCrucibleFuelMode mode, float count)
        {
            if (count <= 0f) return;
            desiredFuelMode = mode;
            loadedFuelMode = mode;
            var refuel = parent?.GetComp<CompRefuelable>();
            if (refuel != null)
            {
                refuel.Refuel(count);
            }
            else
            {
                standaloneFuelBuffer = Mathf.Clamp(standaloneFuelBuffer + count, 0f, 5f);
            }
        }

        public void NotifyRefueledWithThings(List<Thing> fuelThings)
        {
            if (fuelThings == null || fuelThings.Count == 0) return;
            for (int i = 0; i < fuelThings.Count; i++)
            {
                string dn = fuelThings[i]?.def?.defName;
                if (!string.IsNullOrEmpty(dn) && AetherFluidUtility.TryGetFuelModeForCrystalDef(dn, out AetherCrucibleFuelMode m))
                {
                    loadedFuelMode = m;
                    return;
                }
            }
        }

        public bool EjectLoadedCrystals()
        {
            float rem = RemainingCrystals;
            if (rem <= 0.001f) return false;

            int wholeToSpawn = Mathf.FloorToInt(rem + 0.001f);
            string ejectedDefName = AetherFluidUtility.GetCrystalDefNameForFuelMode(loadedFuelMode);
            lastEjectedCrystalDefName = ejectedDefName;
            lastEjectedCrystalCount = wholeToSpawn;
            ThingDef cDef = DefDatabase<ThingDef>.GetNamedSilentFail(ejectedDefName);

            var refuel = parent?.GetComp<CompRefuelable>();
            if (refuel != null)
            {
                refuel.ConsumeFuel(refuel.Fuel);
            }
            standaloneFuelBuffer = 0f;

            if (wholeToSpawn > 0 && cDef != null && parent?.Map?.terrainGrid != null && parent.Spawned)
            {
                while (wholeToSpawn > 0)
                {
                    Thing t = ThingMaker.MakeThing(cDef);
                    t.stackCount = Mathf.Min(wholeToSpawn, cDef.stackLimit);
                    wholeToSpawn -= t.stackCount;
                    GenPlace.TryPlaceThing(t, parent.Position, parent.Map, ThingPlaceMode.Near);
                }
            }

            loadedFuelMode = desiredFuelMode;
            return true;
        }

        public override void CompTick()
        {
            base.CompTick();
            if (crafterGraceRemaining > 0)
                crafterGraceRemaining--;

            if (burnOnlyWhenCrafting && crafterGraceRemaining <= 0)
            {
                pawnScanCounter++;
                if (pawnScanCounter >= 15)
                {
                    pawnScanCounter = 0;
                    cachedPawnCraftingNearby = ScanForActivePawnAtNearbyWorkTable();
                }
            }

            if (!IsBurningCrystal) return;

            var refuel = parent.GetComp<CompRefuelable>();
            if (refuel != null)
            {
                // CompRefuelable natively burns 1.0 crystal / 60000 ticks when consumeFuelOnlyWhenUsed=false.
                // In Wild Surge overclock (+400%), burn an extra 1.0 crystal / day (total 2.0 / day = 12h per crystal).
                if (loadedFuelMode == AetherCrucibleFuelMode.Wild)
                {
                    refuel.ConsumeFuel(1.0f / 60000f);
                }
            }
            else
            {
                standaloneFuelBuffer = Mathf.Max(0f, standaloneFuelBuffer - (DailyCrystalConsumption / 60000f));
            }
        }

        /// <summary>
        /// Called every FluidStepIntervalTicks (15 ticks) by MapComponent_AetherFlow to evaluate safety thresholds,
        /// emit crucible exhaust into the workshop atmosphere (Option 11-A: burning Pure Mana Crystal emits polluted Wild Surge!),
        /// and apply special 12-1 impurity crystal aura effects.
        /// </summary>
        public void TickFluidStep(MapComponent_AetherFlow comp, ViscousAetherSolver solver, int currentTick)
        {
            if (solver == null || parent == null) return;
            EvaluateThresholds(solver);
            if (burnOnlyWhenCrafting && crafterGraceRemaining <= 0)
            {
                cachedPawnCraftingNearby = ScanForActivePawnAtNearbyWorkTable();
            }

            if (!IsBurningCrystal) return;

            IntVec3 pos = parent.Position;
            if (!solver.InBounds(pos.x, pos.z)) return;
            int idx = solver.CellToIndex(pos.x, pos.z);

            int exhaustSlot;
            float exhaustPerStep;
            float aetherRipple;

            switch (loadedFuelMode)
            {
                case AetherCrucibleFuelMode.Anima:
                    exhaustSlot = TMAetherImpurityRegistry.SlotAnimaGrace;
                    exhaustPerStep = 0.0050f;
                    aetherRipple = 0.008f;
                    break;
                case AetherCrucibleFuelMode.Wild:
                    exhaustSlot = TMAetherImpurityRegistry.SlotWildSurge;
                    exhaustPerStep = 0.0135f; // Heavy volatile Wild Surge exhaust
                    aetherRipple = 0.014f;
                    break;
                case AetherCrucibleFuelMode.Necrotic:
                    exhaustSlot = TMAetherImpurityRegistry.SlotNecrotic;
                    exhaustPerStep = 0.0080f;
                    aetherRipple = 0.006f;
                    break;
                case AetherCrucibleFuelMode.Void:
                    exhaustSlot = TMAetherImpurityRegistry.SlotVoidHaze;
                    exhaustPerStep = 0.0075f;
                    aetherRipple = 0.008f;
                    break;
                default: // Pure Mana Crystal (Approved 11-A: emits polluted Wild Surge slag into workshop!)
                    exhaustSlot = TMAetherImpurityRegistry.SlotWildSurge;
                    exhaustPerStep = 0.0075f;
                    aetherRipple = 0.006f;
                    break;
            }

            solver.AddDensityImmediate(idx, aetherRipple);
            solver.AddImpurityImmediate(idx, exhaustSlot, exhaustPerStep);
            foreach (IntVec3 adj in GenAdj.CardinalDirections)
            {
                IntVec3 nc = pos + adj;
                if (!solver.InBounds(nc.x, nc.z)) continue;
                int nIdx = solver.CellToIndex(nc.x, nc.z);
                if (solver.Permeability[nIdx] <= 0.05f || solver.FilterGrateMask[nIdx] != 0) continue;
                solver.AddImpurityImmediate(nIdx, exhaustSlot, exhaustPerStep * 0.35f);
            }

            // Apply 12-1 special pawn auras every 180 ticks (~3s)
            if (currentTick % 180 == 0 && (loadedFuelMode == AetherCrucibleFuelMode.Anima || loadedFuelMode == AetherCrucibleFuelMode.Necrotic))
            {
                ApplySpecialCruciblePawnAura();
            }
        }

        public void ApplySpecialCruciblePawnAura()
        {
            if (!IsBurningCrystal || parent?.Map?.mapPawns?.AllPawnsSpawned == null) return;
            float radSq = Props.effectRadius * Props.effectRadius;
            IntVec3 center = parent.Position;
            HediffDef animaBuff = DefDatabase<HediffDef>.GetNamedSilentFail("TM_CrucibleAnimaAuraHD");

            var pawns = parent.Map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || !p.Spawned || p.health?.hediffSet == null) continue;
                if (p.Position.DistanceToSquared(center) > radSq) continue;
                if (!Compatibility.TrueLevelsCompat.AreOnSameValidLevel(parent.Map, center, p.Position)) continue;

                bool isUndead = TM_Calc.IsUndead(p);
                if (loadedFuelMode == AetherCrucibleFuelMode.Anima && !isUndead && p.RaceProps.Humanlike && animaBuff != null)
                {
                    HealthUtility.AdjustSeverity(p, animaBuff, 0.35f);
                }
                else if (loadedFuelMode == AetherCrucibleFuelMode.Necrotic && isUndead)
                {
                    var hediffs = p.health.hediffSet.hediffs;
                    for (int h = 0; h < hediffs.Count; h++)
                    {
                        if (hediffs[h] is Hediff_Injury hi && !hi.IsPermanent())
                        {
                            hi.Heal(1.5f);
                            break;
                        }
                    }
                }
            }
        }

        public override void PostDrawExtraSelectionOverlays()
        {
            base.PostDrawExtraSelectionOverlays();
            if (parent?.Map == null) return;
            ManaCrucibleOverlayHelper.DrawCrucibleRadiusAndLinks(parent.Map, parent.Position, Props.effectRadius);
        }

        public static string GetFuelModeLabel(AetherCrucibleFuelMode mode)
        {
            return mode switch
            {
                AetherCrucibleFuelMode.Anima => "TM_CrucibleFuel_Anima".TranslateSimple(),
                AetherCrucibleFuelMode.Wild => "TM_CrucibleFuel_Wild".TranslateSimple(),
                AetherCrucibleFuelMode.Necrotic => "TM_CrucibleFuel_Necrotic".TranslateSimple(),
                AetherCrucibleFuelMode.Void => "TM_CrucibleFuel_Void".TranslateSimple(),
                _ => "TM_CrucibleFuel_Pure".TranslateSimple()
            };
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra())
                yield return g;

            yield return new Command_Action
            {
                defaultLabel = "TM_ManaCrucible_FuelBtn".Translate(GetFuelModeLabel(desiredFuelMode)),
                defaultDesc = "TM_ManaCrucible_FuelDesc".Translate(),
                icon = DesiredCrystalDef?.uiIcon ?? AetherOverlayUI.OverlayIcon,
                action = () =>
                {
                    var opts = new List<FloatMenuOption>();
                    foreach (AetherCrucibleFuelMode m in Enum.GetValues(typeof(AetherCrucibleFuelMode)))
                    {
                        AetherCrucibleFuelMode localM = m;
                        opts.Add(new FloatMenuOption(GetFuelModeLabel(localM), () => SetFuelMode(localM)));
                    }
                    Find.WindowStack?.Add(new FloatMenu(opts));
                }
            };

            yield return new Command_Toggle
            {
                defaultLabel = "TM_ManaCrucible_EcoBtn".Translate(),
                defaultDesc = "TM_ManaCrucible_EcoDesc".Translate(),
                icon = AetherOverlayUI.OverlayIcon,
                isActive = () => burnOnlyWhenCrafting,
                toggleAction = () =>
                {
                    burnOnlyWhenCrafting = !burnOnlyWhenCrafting;
                    if (burnOnlyWhenCrafting)
                        RefreshCrafterActivityNow();
                }
            };

            yield return new Command_Action
            {
                defaultLabel = "TM_AetherAuto_Btn".Translate(),
                defaultDesc = "TM_ManaCrucible_AutoDesc".Translate(),
                icon = AetherAutomationClipboard.ThresholdsIcon,
                action = () => Find.WindowStack?.Add(new Dialog_AetherAutomationThresholds(this))
            };

            yield return new Command_Action
            {
                defaultLabel = "CommandCopyZoneSettingsLabel".Translate(),
                defaultDesc = "TM_AetherAuto_CopyDesc".Translate(),
                icon = AetherAutomationClipboard.CopyIcon,
                action = () => AetherAutomationClipboard.CopyFrom(this)
            };

            if (AetherAutomationClipboard.HasCrucibleSettings)
            {
                yield return new Command_Action
                {
                    defaultLabel = "CommandPasteZoneSettingsLabel".Translate(),
                    defaultDesc = "TM_AetherAuto_PasteDesc".Translate(),
                    icon = AetherAutomationClipboard.PasteIcon,
                    action = () => AetherAutomationClipboard.PasteInto(this)
                };
            }
        }

        public override string CompInspectStringExtra()
        {
            string targetStr = GetFuelModeLabel(desiredFuelMode);
            if (!HasFuelAndSwitchedOn)
                return "TM_ManaCrucible_InspectIdle".Translate(targetStr);

            float daysLeft = DailyCrystalConsumption > 0f ? (RemainingCrystals / DailyCrystalConsumption) : 0f;
            if (pausedByImpurity)
            {
                int limPct = Mathf.RoundToInt(maxImpurityCutoff * 100f);
                int resPct = Mathf.RoundToInt(Mathf.Max(0.01f, maxImpurityCutoff - 0.05f) * 100f);
                return "TM_ManaCrucible_PausedImpurity".Translate(limPct, resPct, daysLeft.ToString("F1"));
            }
            if (pausedByDensity)
            {
                int limPct = Mathf.RoundToInt(maxDensityCutoff * 100f);
                int resPct = Mathf.RoundToInt(Mathf.Max(0.10f, maxDensityCutoff - 0.10f) * 100f);
                return "TM_ManaCrucible_PausedDensity".Translate(limPct, resPct, daysLeft.ToString("F1"));
            }

            int bonusPct = Mathf.RoundToInt(CurrentWorkSpeedOffset * 100f);
            if (IsWaitingForCrafter)
            {
                return "TM_ManaCrucible_WaitingCrafter".Translate(
                    GetFuelModeLabel(loadedFuelMode),
                    bonusPct,
                    daysLeft.ToString("F1"));
            }

            return "TM_ManaCrucible_InspectActive".Translate(
                GetFuelModeLabel(loadedFuelMode),
                bonusPct,
                daysLeft.ToString("F1"));
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref desiredFuelMode, "TM_crucibleDesiredFuel", AetherCrucibleFuelMode.Pure);
            Scribe_Values.Look(ref loadedFuelMode, "TM_crucibleLoadedFuel", AetherCrucibleFuelMode.Pure);
            Scribe_Values.Look(ref standaloneFuelBuffer, "TM_crucibleStandaloneFuel", 0f);
            Scribe_Values.Look(ref enableImpurityCutoff, "TM_crucibleEnableImpCutoff", true);
            Scribe_Values.Look(ref maxImpurityCutoff, "TM_crucibleMaxImpCutoff", DefaultMaxImpurityCutoff);
            Scribe_Values.Look(ref enableDensityCutoff, "TM_crucibleEnableRhoCutoff", true);
            Scribe_Values.Look(ref maxDensityCutoff, "TM_crucibleMaxRhoCutoff", DefaultMaxDensityCutoff);
            Scribe_Values.Look(ref burnOnlyWhenCrafting, "TM_crucibleBurnOnlyWhenCrafting", false);
            Scribe_Values.Look(ref pausedByImpurity, "TM_cruciblePausedImp", false);
            Scribe_Values.Look(ref pausedByDensity, "TM_cruciblePausedRho", false);
        }
    }

    public static class ManaCrucibleOverlayHelper
    {
        public static void DrawCrucibleRadiusAndLinks(Map map, IntVec3 center, float radius)
        {
            GenDraw.DrawRadiusRing(center, radius);
            var buildings = map?.listerBuildings?.allBuildingsColonist;
            if (buildings == null) return;
            float radSq = radius * radius;
            Vector3 cPos = center.ToVector3Shifted();
            for (int i = 0; i < buildings.Count; i++)
            {
                Building b = buildings[i];
                if (b == null || !b.Spawned || !(b is Building_WorkTable || b.def?.IsWorkTable == true)) continue;
                if (b.Position.DistanceToSquared(center) <= radSq
                    && Compatibility.TrueLevelsCompat.AreOnSameValidLevel(map, center, b.Position))
                {
                    GenDraw.DrawLineBetween(cPos, b.TrueCenter(), SimpleColor.Cyan);
                }
            }
        }
    }

    public sealed class PlaceWorker_ShowManaCrucibleRadius : PlaceWorker
    {
        public override void DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing thing = null)
        {
            Map map = Find.CurrentMap;
            if (map == null) return;
            MapComponent_AetherFlow.For(map)?.RequestPlacementOverlayPreview();
            var props = def.GetCompProperties<CompProperties_ManaCrucible>();
            float radius = props?.effectRadius ?? 5.9f;
            ManaCrucibleOverlayHelper.DrawCrucibleRadiusAndLinks(map, center, radius);
        }
    }

    /// <summary>
    /// Universal StatPart attached to StatDefOf.WorkTableWorkSpeedFactor so every vanilla and modded
    /// production workbench within range of an active Mana Crucible receives its non-stacking +300% (or alt-crystal) speed bonus.
    /// </summary>
    [StaticConstructorOnStartup]
    public sealed class StatPart_ManaCrucible : StatPart
    {
        static StatPart_ManaCrucible()
        {
            EnsureRegistered();
        }

        public static void EnsureRegistered()
        {
            StatDef stat = StatDefOf.WorkTableWorkSpeedFactor;
            if (stat == null) return;
            stat.parts ??= new List<StatPart>();
            for (int i = 0; i < stat.parts.Count; i++)
            {
                if (stat.parts[i] is StatPart_ManaCrucible)
                    return;
            }
            stat.parts.Add(new StatPart_ManaCrucible { parentStat = stat });
        }

        public override void TransformValue(StatRequest req, ref float val)
        {
            if (!TryGetActiveBonus(req, out _, out float offset)) return;
            val += offset;
        }

        public override string ExplanationPart(StatRequest req)
        {
            if (!TryGetActiveBonus(req, out CompManaCrucible crucible, out float offset))
                return null;
            int pct = Mathf.RoundToInt(offset * 100f);
            return $"{crucible.parent.LabelCap} ({CompManaCrucible.GetFuelModeLabel(crucible.LoadedFuelMode)}): +{pct}%";
        }

        private static bool TryGetActiveBonus(StatRequest req, out CompManaCrucible bestCrucible, out float offset)
        {
            bestCrucible = null;
            offset = 0f;
            if (!req.HasThing || req.Thing is not Building b || !b.Spawned || b.Map == null)
                return false;
            if (!(b is Building_WorkTable || b.def?.IsWorkTable == true))
                return false;

            var flow = MapComponent_AetherFlow.For(b.Map);
            if (flow == null) return false;
            return flow.TryGetBestActiveManaCrucibleBonus(b.Position, out bestCrucible, out offset);
        }
    }

    // ==================== 5. Harmony Patches for Per-Crucible Crystal Fuel Selection & Safe Ejection ====================

    [HarmonyPatch(typeof(RefuelWorkGiverUtility), "FindBestFuel")]
    public static class ManaCrucible_FindBestFuel_Patch
    {
        public static bool Prefix(Pawn pawn, Thing refuelable, ref Thing __result)
        {
            var crucible = (refuelable as ThingWithComps)?.GetComp<CompManaCrucible>();
            if (crucible == null) return true;

            ThingDef desired = crucible.DesiredCrystalDef;
            if (desired == null) return true;

            __result = GenClosest.ClosestThingReachable(
                pawn.Position,
                pawn.Map,
                ThingRequest.ForDef(desired),
                Verse.AI.PathEndMode.ClosestTouch,
                TraverseParms.For(pawn),
                9999f,
                x => !x.IsForbidden(pawn) && Verse.AI.ReservationUtility.CanReserve(pawn, x));
            return false;
        }
    }

    [HarmonyPatch(typeof(RefuelWorkGiverUtility), "FindAllFuel")]
    public static class ManaCrucible_FindAllFuel_Patch
    {
        public static bool Prefix(Pawn pawn, Thing refuelable, ref List<Thing> __result)
        {
            var crucible = (refuelable as ThingWithComps)?.GetComp<CompManaCrucible>();
            var refuelComp = (refuelable as ThingWithComps)?.GetComp<CompRefuelable>();
            if (crucible == null || refuelComp == null) return true;

            ThingDef desired = crucible.DesiredCrystalDef;
            if (desired == null) return true;

            int count = refuelComp.GetFuelCountToFullyRefuel();
            __result = RefuelWorkGiverUtility.FindEnoughReservableThings(
                pawn,
                refuelable.Position,
                new IntRange(1, Mathf.Max(1, count)),
                x => x.def == desired);
            return false;
        }
    }

    [HarmonyPatch(typeof(CompRefuelable), nameof(CompRefuelable.Refuel), new Type[] { typeof(List<Thing>) })]
    public static class ManaCrucible_RefuelThings_Patch
    {
        public static void Prefix(CompRefuelable __instance, List<Thing> fuelThings)
        {
            var crucible = __instance?.parent?.GetComp<CompManaCrucible>();
            crucible?.NotifyRefueledWithThings(fuelThings);
            var supp = __instance?.parent?.GetComp<CompAetherFieldSuppressor>();
            supp?.NotifyRefueledWithThings(fuelThings);
        }
    }

    [HarmonyPatch(typeof(CompRefuelable), nameof(CompRefuelable.EjectFuel))]
    public static class ManaCrucible_EjectFuel_Patch
    {
        public static bool Prefix(CompRefuelable __instance)
        {
            var crucible = __instance?.parent?.GetComp<CompManaCrucible>();
            if (crucible != null)
            {
                crucible.EjectLoadedCrystals();
                return false;
            }
            var supp = __instance?.parent?.GetComp<CompAetherFieldSuppressor>();
            if (supp != null && supp.UsesCrystalLoader)
            {
                supp.EjectLoadedCrystals();
                return false;
            }
            return true;
        }
    }

    // ==================== 6. Aether Mortar Shells & Miasma Detonation (#12-2) ====================

    public class AetherShellModExtension : DefModExtension
    {
        public int impuritySlot = 0;
        public float cloudRadius = 4.2f;
        public float centerConcentration = 0.88f;
    }

    public static class AetherShellUtility
    {
        public static void DetonateAetherPayload(Map map, IntVec3 center, int impuritySlot, float radius, float centerConc = 0.88f)
        {
            if (map == null || !center.InBounds(map)) return;

            var flow = MapComponent_AetherFlow.For(map);
            var solver = flow?.Solver;
            int rInt = Mathf.CeilToInt(radius);

            // 1. Inject billowing 1:1 viscous miasma / Anima cloud into local Aether Flow simulation
            if (solver != null)
            {
                for (int dz = -rInt; dz <= rInt; dz++)
                {
                    for (int dx = -rInt; dx <= rInt; dx++)
                    {
                        IntVec3 c = new IntVec3(center.x + dx, 0, center.z + dz);
                        if (!solver.InBounds(c.x, c.z)) continue;
                        float dist = Mathf.Sqrt(dx * dx + dz * dz);
                        if (dist > radius) continue;

                        int idx = solver.CellToIndex(c.x, c.z);
                        if (solver.Permeability[idx] <= 0.02f) continue;

                        float falloff = 1f - (dist / (radius + 0.5f));
                        float vx = dist > 0.3f ? (dx / dist) * 0.22f * falloff : 0f;
                        float vz = dist > 0.3f ? (dz / dist) * 0.22f * falloff : 0f;

                        if (impuritySlot == TMAetherImpurityRegistry.SlotAnimaGrace)
                        {
                            // Anima Grace shell scrubs hostile miasmas (Necrotic, Wild, Void) from the blast zone!
                            solver.ConsumeImpurityImmediate(idx, TMAetherImpurityRegistry.SlotNecrotic, 0.85f * falloff);
                            solver.ConsumeImpurityImmediate(idx, TMAetherImpurityRegistry.SlotWildSurge, 0.70f * falloff);
                            solver.ConsumeImpurityImmediate(idx, TMAetherImpurityRegistry.SlotVoidHaze, 0.80f * falloff);
                            solver.AddDensityImmediate(idx, 0.35f * falloff);
                        }
                        else
                        {
                            solver.AddDensityImmediate(idx, 0.18f * falloff);
                        }

                        solver.AddImpurityImmediate(idx, impuritySlot, centerConc * falloff);
                        solver.AddVelocityImmediate(idx, vx, vz);
                    }
                }
            }

            // 2. Apply immediate tactical combat effect to pawns inside blast radius
            var pawns = map.mapPawns?.AllPawnsSpawned;
            if (pawns == null) return;
            float radSq = radius * radius;

            HediffDef necroHd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AetherNecroticChillHD");
            HediffDef overloadHd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AetherOverloadHD");
            HediffDef animaHd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AetherAnimaGraceHD");
            HediffDef voidHd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AetherVoidDreadHD");

            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || !p.Spawned || p.Position.DistanceToSquared(center) > radSq)
                    continue;
                if (!Compatibility.TrueLevelsCompat.AreOnSameValidLevel(map, center, p.Position))
                    continue;

                bool isUndead = TM_Calc.IsUndead(p);

                switch (impuritySlot)
                {
                    case TMAetherImpurityRegistry.SlotNecrotic:
                        if (isUndead)
                        {
                            HealPawnInjuries(p, 16f);
                        }
                        else if (!TM_Calc.IsNecromancer(p) && p.health?.hediffSet != null && necroHd != null)
                        {
                            HealthUtility.AdjustSeverity(p, necroHd, 0.52f);
                        }
                        break;

                    case TMAetherImpurityRegistry.SlotWildSurge:
                        if (!isUndead && p.health?.hediffSet != null && overloadHd != null)
                        {
                            HealthUtility.AdjustSeverity(p, overloadHd, 0.55f);
                        }
                        p.stances?.stunner?.StunFor(180, null, addBattleLog: false);
                        break;

                    case TMAetherImpurityRegistry.SlotAnimaGrace:
                        if (isUndead)
                        {
                            p.TakeDamage(new DamageInfo(DamageDefOf.Burn, 22f));
                        }
                        else
                        {
                            HealPawnInjuries(p, 12f);
                            if (p.health?.hediffSet != null && animaHd != null)
                                HealthUtility.AdjustSeverity(p, animaHd, 0.65f);
                        }
                        break;

                    case TMAetherImpurityRegistry.SlotVoidHaze:
                        if (!isUndead && !MapComponent_AetherFlow.IsDarkDisciplineCaster(p))
                        {
                            if (p.health?.hediffSet != null && voidHd != null)
                                HealthUtility.AdjustSeverity(p, voidHd, 0.60f);
                            var mana = p.GetCompAbilityUserMagic()?.Mana;
                            if (mana != null)
                                mana.CurLevel = Mathf.Max(0f, mana.CurLevel - 0.30f);
                        }
                        break;
                }
            }
        }

        private static void HealPawnInjuries(Pawn p, float totalHealBudget)
        {
            var hediffs = p?.health?.hediffSet?.hediffs;
            if (hediffs == null) return;
            float left = totalHealBudget;
            for (int h = hediffs.Count - 1; h >= 0 && left > 0.1f; h--)
            {
                if (hediffs[h] is Hediff_Injury hi && !hi.IsPermanent())
                {
                    float amt = Mathf.Min(left, hi.Severity);
                    hi.Heal(amt);
                    left -= amt;
                }
            }
        }
    }

    public sealed class Projectile_AetherShell : Projectile_Explosive
    {
        protected override void Explode()
        {
            Map map = Map;
            IntVec3 pos = Position;
            var ext = def?.GetModExtension<AetherShellModExtension>();
            base.Explode();
            if (ext != null && map != null)
            {
                AetherShellUtility.DetonateAetherPayload(map, pos, ext.impuritySlot, ext.cloudRadius, ext.centerConcentration);
            }
        }
    }

    public class CompProperties_AetherShellExplosive : CompProperties_Explosive
    {
        public int impuritySlot = 0;
        public float cloudRadius = 4.2f;

        public CompProperties_AetherShellExplosive()
        {
            compClass = typeof(CompAetherShellExplosive);
        }
    }

    public sealed class CompAetherShellExplosive : CompExplosive
    {
    }

    [HarmonyPatch(typeof(CompExplosive), "Detonate")]
    public static class AetherShell_CompExplosiveDetonate_Patch
    {
        public static void Prefix(CompExplosive __instance, out IntVec3 __state)
        {
            __state = __instance?.parent?.Position ?? IntVec3.Invalid;
        }

        public static void Postfix(CompExplosive __instance, Map map, IntVec3 __state)
        {
            if (!AetherFlowToggleUtility.IsEnabled) return;
            if (__instance is not CompAetherShellExplosive || map == null || !__state.IsValid)
                return;
            if (__instance.props is CompProperties_AetherShellExplosive aProps)
            {
                AetherShellUtility.DetonateAetherPayload(map, __state, aProps.impuritySlot, aProps.cloudRadius);
            }
        }
    }

    // ==================== 7. Master Disable Switch (Hides Aether Flow System, Buildings, Recipes & Research) ====================

    public static class AetherFlowToggleUtility
    {
        private static bool? lastAppliedEnabledState;

        private static readonly HashSet<string> AetherResearchDefNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "TM_AetherEngineering"
        };

        private static readonly HashSet<string> AetherAllDefNames = new HashSet<string>(StringComparer.Ordinal)
        {
            // Research
            "TM_AetherEngineering",
            // Buildings
            "TM_AetherConductingWall",
            "TM_AetherBlockingWall",
            "TM_AetherFilteringWall",
            "TM_AetherConductingDoor",
            "TM_AetherBlockingDoor",
            "TM_AetherFilteringDoor",
            "TM_AetherPump",
            "TM_AetherPump_Medieval",
            "TM_AetherPump_Neolithic",
            "TM_AetherConduit",
            "TM_AetherConduit_Medieval",
            "TM_AetherConduit_Neolithic",
            "TM_AetherOutlet",
            "TM_AetherOutlet_Medieval",
            "TM_AetherOutlet_Neolithic",
            "TM_AetherReservoir",
            "TM_AetherAstrolabe",
            "TM_AetherAstrolabe_Medieval",
            "TM_AetherAstrolabe_Neolithic",
            "TM_AetherCrystallizer",
            "TM_AetherCrystallizer_Medieval",
            "TM_AetherCrystallizer_Neolithic",
            "TM_ManaCrucible",
            "TM_ManaCrucible_Medieval",
            "TM_ManaCrucible_Neolithic",
            "TM_AetherFieldSuppressor",
            "TM_AetherFieldSuppressor_Medieval",
            "TM_AetherFieldSuppressor_Neolithic",
            "TM_AetherTrap",
            "TM_AetherArcTurret",
            "TM_Gun_AetherArcTurret",
            "TM_Bullet_AetherArcTurret",
            "TM_ArcaneDuct",
            "TM_AetherGrate",
            "TM_AetherWeathervane",
            "TM_AetherDraftBrazier",
            "TM_GeomanticLeyTap",
            "TM_AetherWindmill",
            "TM_NecroControlObelisk",
            // Crystals, Mortar Shells, Grenades & Non-Mage Belt
            "TM_ManaCrystal_Pure",
            "TM_ManaCrystal_Necrotic",
            "TM_ManaCrystal_Wild",
            "TM_ManaCrystal_Anima",
            "TM_ManaCrystal_Void",
            "TM_Shell_NecroticMiasma",
            "TM_Shell_WildSurge",
            "TM_Shell_AnimaGrace",
            "TM_Shell_VoidHaze",
            "TM_Bullet_Shell_NecroticMiasma",
            "TM_Bullet_Shell_WildSurge",
            "TM_Bullet_Shell_AnimaGrace",
            "TM_Bullet_Shell_VoidHaze",
            "TM_Weapon_GrenadeNecroMute",
            "TM_Proj_GrenadeNecroMute",
            "TM_Weapon_GrenadeVoidMute",
            "TM_Proj_GrenadeVoidMute",
            "TM_Apparel_AetherModularBelt",
            // Recipes
            "TM_MakeShell_NecroticMiasma",
            "TM_MakeShell_WildSurge",
            "TM_MakeShell_AnimaGrace",
            "TM_MakeShell_VoidHaze",
            "TM_NeutralizeNecroticAnimaCrystals",
            "TM_NeutralizeWildVoidCrystals",
            "TM_DistillSlagToPureCrystal",
            "Make_TM_Weapon_GrenadeNecroMute",
            "Make_TM_Weapon_GrenadeVoidMute",
            "Make_TM_Apparel_AetherModularBelt",
            "TM_CondenseMemoryWood_Crystal",
        };

        private static readonly System.Reflection.FieldInfo ResearchCachedUnlockedField =
            AccessTools.Field(typeof(ResearchProjectDef), "cachedUnlockedDefs");
        private static readonly System.Reflection.FieldInfo ResearchCachedHyperlinksField =
            AccessTools.Field(typeof(ResearchProjectDef), "cachedHyperlinks");
        private static readonly System.Reflection.FieldInfo ResearchCachedDescField =
            AccessTools.Field(typeof(ResearchProjectDef), "cachedDescription");

        private static readonly System.Reflection.FieldInfo TabCachedVisibleProjectsField =
            AccessTools.Field(typeof(MainTabWindow_Research), "cachedVisibleResearchProjects");
        private static readonly System.Reflection.FieldInfo TabCachedGroupedUnlocksField =
            AccessTools.Field(typeof(MainTabWindow_Research), "cachedUnlockedDefsGroupedByPrerequisites");
        private static readonly System.Reflection.FieldInfo TabSelectedProjectField =
            AccessTools.Field(typeof(MainTabWindow_Research), "selectedProject");

        public static bool IsEnabled =>
            ModOptions.Settings.Instance == null || ModOptions.Settings.Instance.enableAetherFlow;

        public static bool IsAetherFlowResearch(ResearchProjectDef def) =>
            def?.defName != null && AetherResearchDefNames.Contains(def.defName);

        public static bool IsAetherFlowDef(Def def) =>
            def?.defName != null && AetherAllDefNames.Contains(def.defName);

        public static void RegisterExternalAetherDef(string defName)
        {
            if (!string.IsNullOrEmpty(defName))
                AetherAllDefNames.Add(defName);
        }

        public static void NotifySettingSyncIfNeeded(bool force = false)
        {
            bool enabled = IsEnabled;
            if (!force && lastAppliedEnabledState.HasValue && lastAppliedEnabledState.Value == enabled)
                return;
            lastAppliedEnabledState = enabled;

            if (!enabled)
            {
                MapComponent_AetherFlow.ShowManaFlowOverlay = false;
                MapComponent_AetherFlow.ShowWorldManaOverlay = false;

                var dm = (Find.UIRoot as UIRoot_Play)?.mapUI?.designatorManager;
                if (dm?.SelectedDesignator is Designator_Build db && IsAetherFlowDef(db.PlacingDef))
                {
                    dm.Deselect();
                }

                ResearchManager rm = Current.Game?.researchManager;
                if (rm != null)
                {
                    foreach (string rName in AetherResearchDefNames)
                    {
                        ResearchProjectDef rp = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(rName);
                        if (rp != null && rm.IsCurrentProject(rp))
                            rm.StopProject(rp);
                    }
                }
            }

            // Toggle tradeability on crystals & shells so traders/loot never spawn them while disabled
            foreach (string itemDefName in new[]
            {
                "TM_ManaCrystal_Pure", "TM_ManaCrystal_Necrotic", "TM_ManaCrystal_Wild", "TM_ManaCrystal_Anima", "TM_ManaCrystal_Void",
                "TM_Shell_NecroticMiasma", "TM_Shell_WildSurge", "TM_Shell_AnimaGrace", "TM_Shell_VoidHaze",
                "TM_Weapon_GrenadeNecroMute", "TM_Weapon_GrenadeVoidMute", "TM_Apparel_AetherModularBelt"
            })
            {
                ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail(itemDefName);
                if (td != null)
                    td.tradeability = enabled ? Tradeability.All : Tradeability.None;
            }

            // Invalidate ResearchProjectDef unlock caches so Aether buildings appear/disappear cleanly
            ColonyAtlas.ColonyAtlasEconomyAndDefSync.SyncAetherModeCosts(enabled);
            foreach (string parentRes in new[] { "TM_ArcaneConstruction", "TM_ManaStorage", "TM_AetherEngineering" })
            {
                ResearchProjectDef rp = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(parentRes);
                if (rp == null) continue;
                ResearchCachedUnlockedField?.SetValue(rp, null);
                ResearchCachedHyperlinksField?.SetValue(rp, null);
                ResearchCachedDescField?.SetValue(rp, null);
            }

            if (Find.UIRoot != null)
            {
                MainButtonDef resBtn = DefDatabase<MainButtonDef>.GetNamedSilentFail("Research");
                InvalidateResearchTabWindow(resBtn?.TabWindow as MainTabWindow_Research, enabled);
                if (Find.UIRoot.windows?.Windows != null)
                {
                    var wins = Find.UIRoot.windows.Windows;
                    for (int i = 0; i < wins.Count; i++)
                    {
                        if (wins[i] is MainTabWindow_Research rw)
                            InvalidateResearchTabWindow(rw, enabled);
                    }
                }
            }
        }

        internal static void InvalidateResearchTabWindow(MainTabWindow_Research rw, bool enabled)
        {
            if (rw == null) return;
            TabCachedVisibleProjectsField?.SetValue(rw, null);
            if (TabCachedGroupedUnlocksField?.GetValue(rw) is System.Collections.IDictionary dict)
                dict.Clear();
            if (!enabled && TabSelectedProjectField?.GetValue(rw) is ResearchProjectDef sel && IsAetherFlowResearch(sel))
                TabSelectedProjectField.SetValue(rw, null);
        }
    }

    [HarmonyPatch(typeof(MainTabWindow_Research), "get_VisibleResearchProjects")]
    public static class AetherFlow_VisibleResearchProjects_Patch
    {
        private sealed class WindowStateBox { public bool Enabled; }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<MainTabWindow_Research, WindowStateBox> SeenWindows =
            new System.Runtime.CompilerServices.ConditionalWeakTable<MainTabWindow_Research, WindowStateBox>();

        public static void Prefix(MainTabWindow_Research __instance)
        {
            AetherFlowToggleUtility.NotifySettingSyncIfNeeded();
            if (__instance == null) return;
            bool enabled = AetherFlowToggleUtility.IsEnabled;
            if (!SeenWindows.TryGetValue(__instance, out WindowStateBox box))
            {
                SeenWindows.Add(__instance, new WindowStateBox { Enabled = enabled });
            }
            else if (box.Enabled != enabled)
            {
                box.Enabled = enabled;
                AetherFlowToggleUtility.InvalidateResearchTabWindow(__instance, enabled);
            }
        }

        public static void Postfix(ref List<ResearchProjectDef> __result)
        {
            if (!AetherFlowToggleUtility.IsEnabled && __result != null)
            {
                __result.RemoveAll(AetherFlowToggleUtility.IsAetherFlowResearch);
            }
        }
    }

    [HarmonyPatch(typeof(ResearchProjectDef), "get_CanStartNow")]
    public static class AetherFlow_ResearchCanStartNow_Patch
    {
        public static void Postfix(ResearchProjectDef __instance, ref bool __result)
        {
            if (__result && !AetherFlowToggleUtility.IsEnabled && AetherFlowToggleUtility.IsAetherFlowResearch(__instance))
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(ResearchProjectDef), "get_UnlockedDefs")]
    public static class AetherFlow_ResearchUnlockedDefs_Patch
    {
        public static void Prefix()
        {
            AetherFlowToggleUtility.NotifySettingSyncIfNeeded();
        }

        public static void Postfix(ref List<Def> __result)
        {
            if (!AetherFlowToggleUtility.IsEnabled && __result != null)
            {
                __result.RemoveAll(AetherFlowToggleUtility.IsAetherFlowDef);
            }
        }
    }

    [HarmonyPatch(typeof(Designator_Build), "get_Visible")]
    public static class AetherFlow_DesignatorBuildVisible_Patch
    {
        public static void Postfix(Designator_Build __instance, ref bool __result)
        {
            if (__result && !AetherFlowToggleUtility.IsEnabled && AetherFlowToggleUtility.IsAetherFlowDef(__instance?.PlacingDef))
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(RecipeDef), "get_AvailableNow")]
    public static class AetherFlow_RecipeAvailableNow_Patch
    {
        public static void Postfix(RecipeDef __instance, ref bool __result)
        {
            if (__result && !AetherFlowToggleUtility.IsEnabled && AetherFlowToggleUtility.IsAetherFlowDef(__instance))
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(CompRefuelable), nameof(CompRefuelable.CompTick))]
    public static class ManaCrucible_PauseRefuelTickWhenDisabled_Patch
    {
        public static bool Prefix(CompRefuelable __instance)
        {
            string dn = __instance?.parent?.def?.defName;
            if (dn == "TM_AetherTrap")
            {
                if (!AetherFlowToggleUtility.IsEnabled)
                    return false;
                var trap = __instance.parent.GetComp<CompAetherTrap>();
                if (trap != null && !trap.IsPoweredAndEnabled)
                    return false;
                return true;
            }
            if (dn != "TM_ManaCrucible" && dn != "TM_ManaCrucible_Medieval" && dn != "TM_ManaCrucible_Neolithic")
                return true;
            if (!AetherFlowToggleUtility.IsEnabled)
                return false;
            var crucible = __instance.parent.GetComp<CompManaCrucible>();
            if (crucible != null && !crucible.IsBurningCrystal)
                return false;
            return true;
        }
    }

    [HarmonyPatch(typeof(Building_WorkTable), nameof(Building_WorkTable.UsedThisTick))]
    public static class ManaCrucible_WorkTableUsedThisTick_Patch
    {
        public static void Postfix(Building_WorkTable __instance)
        {
            if (!AetherFlowToggleUtility.IsEnabled || __instance == null || !__instance.Spawned || __instance.Map == null)
                return;
            MapComponent_AetherFlow.For(__instance.Map)?.NotifyWorkTableUsed(__instance);
        }
    }
}
