using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.AetherFlow
{
    // ==================== 1. Aether Grate / Filter Valve ====================

    public class CompProperties_AetherGrate : CompProperties
    {
        public CompProperties_AetherGrate()
        {
            compClass = typeof(CompAetherGrate);
        }
    }

    public sealed class CompAetherGrate : ThingComp
    {
        private bool isOpen = true;
        private bool filterHarmfulImpurities = true;

        public bool IsOpen
        {
            get => isOpen;
            set
            {
                if (isOpen == value) return;
                isOpen = value;
                NotifyTopology();
            }
        }

        public bool FilterHarmfulImpurities
        {
            get => filterHarmfulImpurities;
            set
            {
                if (filterHarmfulImpurities == value) return;
                filterHarmfulImpurities = value;
                NotifyTopology();
            }
        }

        private void NotifyTopology()
        {
            if (parent?.Map != null)
                MapComponent_AetherFlow.For(parent.Map)?.MarkRectDirty(parent.OccupiedRect());
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra())
                yield return g;

            yield return new Command_Toggle
            {
                defaultLabel = "TM_AetherGrate_ToggleOpen".Translate(),
                defaultDesc = "TM_AetherGrate_ToggleOpenDesc".Translate(),
                icon = AetherOverlayUI.OverlayIcon,
                isActive = () => isOpen,
                toggleAction = () => IsOpen = !IsOpen
            };

            yield return new Command_Toggle
            {
                defaultLabel = "TM_AetherGrate_ToggleFilter".Translate(),
                defaultDesc = "TM_AetherGrate_ToggleFilterDesc".Translate(),
                icon = TexCommand.ForbidOff,
                isActive = () => filterHarmfulImpurities,
                toggleAction = () => FilterHarmfulImpurities = !FilterHarmfulImpurities
            };
        }

        public override string CompInspectStringExtra()
        {
            string state = isOpen
                ? "TM_AetherGrate_StatusOpen".TranslateSimple()
                : "TM_AetherGrate_StatusClosed".TranslateSimple();
            string filt = filterHarmfulImpurities
                ? "TM_AetherGrate_FilterOn".TranslateSimple()
                : "TM_AetherGrate_FilterOff".TranslateSimple();
            return $"{state} · {filt}";
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref isOpen, "TM_aetherGrateOpen", true);
            Scribe_Values.Look(ref filterHarmfulImpurities, "TM_aetherGrateFilter", true);
        }
    }

    // ==================== 2. Selective Aether & Miasma Pump (#4) ====================

    public enum AetherPumpMode : byte
    {
        PressurizeForward = 0,
        VacuumBehind = 1
    }

    public class CompProperties_AetherPump : CompProperties
    {
        public float transferRatePerStep = 0.22f;
        public float maxTargetDensity = 2.45f;

        public CompProperties_AetherPump()
        {
            compClass = typeof(CompAetherPump);
        }
    }

    public sealed class CompAetherPump : ThingComp
    {
        private AetherPumpMode mode = AetherPumpMode.PressurizeForward;
        private AetherFluidSelection selectedFluid = AetherFluidSelection.Any;
        private float lastStepTransferred;

        public AetherPumpMode Mode
        {
            get => mode;
            set => mode = value;
        }

        public AetherFluidSelection SelectedFluid
        {
            get => selectedFluid;
            set => selectedFluid = value;
        }

        public CompProperties_AetherPump Props => (CompProperties_AetherPump)props;

        public IntVec3 IntakeCell => parent.Position - parent.Rotation.FacingCell;
        public IntVec3 OutputCell => parent.Position + parent.Rotation.FacingCell;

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

        public void TickFluidStep(MapComponent_AetherFlow comp, ViscousAetherSolver solver)
        {
            lastStepTransferred = 0f;
            if (!IsActive || solver == null) return;

            // 1. Pipe-Network Mode: when connected to TM_AetherConduit (or adjacent pipe endpoint) with active consumers,
            // selectively extract the chosen mana or impurity fraction from surrounding air and route it into the pipeline!
            AetherPipeNetwork net = comp?.GetPipeNetworkFor(parent);
            if (net != null && net.HasDownstreamConsumers(parent))
            {
                TickPipedExtraction(net, solver);
                return;
            }

            // 2. Unpiped Standalone Threshold Mode (backward-compatible PressurizeForward / VacuumBehind)
            IntVec3 inCell = IntakeCell;
            IntVec3 outCell = OutputCell;
            if (!solver.InBounds(inCell.x, inCell.z) || !solver.InBounds(outCell.x, outCell.z))
                return;

            int inIdx = solver.CellToIndex(inCell.x, inCell.z);
            int outIdx = solver.CellToIndex(outCell.x, outCell.z);

            bool outConducts = solver.Permeability[outIdx] > 0.01f || solver.DuctMask[outIdx] != 0;
            bool inConducts = solver.Permeability[inIdx] > 0.01f || solver.DuctMask[inIdx] != 0;
            if (!inConducts || !outConducts) return;

            LocalAetherCellSample inS = solver.SampleIndex(inIdx);
            LocalAetherCellSample outS = solver.SampleIndex(outIdx);

            if (mode == AetherPumpMode.VacuumBehind)
            {
                float movedTotal = 0f;
                movedTotal += solver.ConsumeDensityImmediate(inIdx, Props.transferRatePerStep * 1.45f);
                foreach (IntVec3 adj in GenAdj.CardinalDirections)
                {
                    IntVec3 rc = inCell + adj;
                    if (rc == parent.Position || !solver.InBounds(rc.x, rc.z)) continue;
                    int rIdx = solver.CellToIndex(rc.x, rc.z);
                    if (solver.Permeability[rIdx] > 0.25f)
                        movedTotal += solver.ConsumeDensityImmediate(rIdx, Props.transferRatePerStep * 0.45f);
                }

                if (movedTotal > 0f && outS.Density < ViscousAetherSolver.MaxDensity)
                {
                    solver.AddDensityImmediate(outIdx, movedTotal);
                }
                lastStepTransferred = movedTotal;
            }
            else
            {
                // Selective impurity-only threshold pumping if an impurity filter is selected
                if (selectedFluid != AetherFluidSelection.Any && selectedFluid != AetherFluidSelection.PureManaOnly)
                {
                    if (solver.FilterGrateMask[outIdx] == 0)
                    {
                        for (int c = 0; c < TMAetherImpurityRegistry.ChannelCount; c++)
                        {
                            if (!AetherFluidUtility.MatchesSlot(selectedFluid, c)) continue;
                            float takenImp = solver.ConsumeImpurityImmediate(inIdx, c, Props.transferRatePerStep);
                            if (takenImp > 0f)
                            {
                                solver.AddImpurityImmediate(outIdx, c, takenImp);
                                lastStepTransferred += takenImp;
                            }
                        }
                    }
                    return;
                }

                if (outS.Density >= Props.maxTargetDensity) return;
                float want = Mathf.Min(Props.transferRatePerStep, Props.maxTargetDensity - outS.Density);
                float taken = solver.ConsumeDensityImmediate(inIdx, want);
                if (taken > 0f)
                {
                    solver.AddDensityImmediate(outIdx, taken);
                    lastStepTransferred = taken;
                    if (selectedFluid == AetherFluidSelection.Any && solver.FilterGrateMask[outIdx] == 0 && inS.Density > 0.02f)
                    {
                        float frac = Mathf.Clamp01(taken / Mathf.Max(0.1f, inS.Density)) * 0.6f;
                        for (int c = 0; c < TMAetherImpurityRegistry.ChannelCount; c++)
                        {
                            float imp = inS.GetImpurity(c);
                            if (imp > 0.01f)
                            {
                                solver.AddImpurityImmediate(inIdx, c, -imp * frac);
                                solver.AddImpurityImmediate(outIdx, c, imp * frac);
                            }
                        }
                    }
                }
            }

            IntVec3 dir = parent.Rotation.FacingCell;
            solver.AddVelocityImmediate(outIdx, dir.x * 0.16f, dir.z * 0.16f);
        }

        private static readonly IntVec3[] IntakeOffsets =
        {
            IntVec3.Zero,
            IntVec3.North,
            IntVec3.East,
            IntVec3.South,
            IntVec3.West
        };

        private void TickPipedExtraction(AetherPipeNetwork net, ViscousAetherSolver solver)
        {
            IntVec3 origin = parent.Position;
            // Sustained pipe throughput (~0.06..0.24 pipe units/step depending on ambient supply)
            float pipeBudget = Props.transferRatePerStep * 1.25f;

            // A. Extract selected impurities first if filter permits impurities
            if (selectedFluid != AetherFluidSelection.PureManaOnly)
            {
                for (int slot = 0; slot < TMAetherImpurityRegistry.ChannelCount && pipeBudget > 0.001f; slot++)
                {
                    if (!AetherFluidUtility.MatchesSlot(selectedFluid, slot)) continue;

                    for (int k = 0; k < IntakeOffsets.Length && pipeBudget > 0.001f; k++)
                    {
                        IntVec3 ic = origin + IntakeOffsets[k];
                        if (!solver.InBounds(ic.x, ic.z)) continue;
                        int idx = solver.CellToIndex(ic.x, ic.z);
                        if (k > 0 && solver.Permeability[idx] <= 0.10f && solver.DuctMask[idx] == 0)
                            continue;

                        float availConc = solver.SampleIndex(idx).GetImpurity(slot);
                        if (availConc <= 0.003f) continue;

                        float maxPullConc = Mathf.Min(availConc * 0.55f, pipeBudget / AetherFluidUtility.ImpurityToPipeUnits);
                        float offeredPipe = maxPullConc * AetherFluidUtility.ImpurityToPipeUnits;
                        if (offeredPipe <= 0.0005f) continue;

                        float acceptedPipe = net.PushFluid(solver, slot, offeredPipe, parent);
                        if (acceptedPipe > 0.0001f)
                        {
                            solver.ConsumeImpurityImmediate(idx, slot, acceptedPipe / AetherFluidUtility.ImpurityToPipeUnits);
                            pipeBudget -= acceptedPipe;
                            lastStepTransferred += acceptedPipe;
                        }
                    }
                }
            }

            // B. Extract pure mana if filter is PureManaOnly or Any
            if ((selectedFluid == AetherFluidSelection.PureManaOnly || selectedFluid == AetherFluidSelection.Any) && pipeBudget > 0.001f)
            {
                // Cap per-step pure mana draw so 1 pump + 1 crystallizer produces ~1.8–2.2 crystals/day in normal 100% air
                float pureBudget = Mathf.Min(pipeBudget, 0.065f);
                for (int k = 0; k < IntakeOffsets.Length && pureBudget > 0.001f; k++)
                {
                    IntVec3 ic = origin + IntakeOffsets[k];
                    if (!solver.InBounds(ic.x, ic.z)) continue;
                    int idx = solver.CellToIndex(ic.x, ic.z);
                    if (k > 0 && solver.Permeability[idx] <= 0.10f && solver.DuctMask[idx] == 0)
                        continue;

                    float availRho = solver.SampleIndex(idx).Density;
                    if (availRho <= 0.03f) continue;

                    float offered = Mathf.Min(availRho * 0.35f, pureBudget);
                    float accepted = net.PushFluid(solver, -1, offered, parent);
                    if (accepted > 0.0001f)
                    {
                        solver.ConsumeDensityImmediate(idx, accepted);
                        pureBudget -= accepted;
                        lastStepTransferred += accepted;
                    }
                }
            }
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra())
                yield return g;

            yield return new Command_Action
            {
                defaultLabel = "TM_AetherPump_FilterBtn".Translate(AetherFluidUtility.GetSelectionLabel(selectedFluid)),
                defaultDesc = "TM_AetherPump_FilterDesc".Translate(),
                icon = AetherOverlayUI.OverlayIcon,
                action = () =>
                {
                    var opts = new List<FloatMenuOption>();
                    foreach (AetherFluidSelection sel in Enum.GetValues(typeof(AetherFluidSelection)))
                    {
                        AetherFluidSelection localSel = sel;
                        opts.Add(new FloatMenuOption(AetherFluidUtility.GetSelectionLabel(localSel), () => selectedFluid = localSel));
                    }
                    Find.WindowStack?.Add(new FloatMenu(opts));
                }
            };

            // Keep standalone directional mode button available when unpiped
            bool hasPipe = parent?.Map != null && MapComponent_AetherFlow.For(parent.Map)?.GetPipeNetworkFor(parent)?.HasDownstreamConsumers(parent) == true;
            if (!hasPipe)
            {
                yield return new Command_Action
                {
                    defaultLabel = mode == AetherPumpMode.PressurizeForward
                        ? "TM_AetherPump_ModePressurize".Translate()
                        : "TM_AetherPump_ModeVacuum".Translate(),
                    defaultDesc = "TM_AetherPump_ModeDesc".Translate(),
                    icon = AetherOverlayUI.OverlayIcon,
                    action = () =>
                    {
                        mode = mode == AetherPumpMode.PressurizeForward
                            ? AetherPumpMode.VacuumBehind
                            : AetherPumpMode.PressurizeForward;
                    }
                };
            }
        }

        public override string CompInspectStringExtra()
        {
            string filt = AetherFluidUtility.GetSelectionLabel(selectedFluid);
            if (parent?.Map != null)
            {
                var flow = MapComponent_AetherFlow.For(parent.Map);
                AetherPipeNetwork net = flow?.GetPipeNetworkFor(parent);
                if (net != null && net.HasDownstreamConsumers(parent))
                {
                    return "TM_AetherPump_PipedInspect".Translate(
                        filt,
                        (lastStepTransferred * 4f).ToString("F2"),
                        net.Crystallizers.Count + net.Reservoirs.Count + net.Outlets.Count);
                }

                if (flow != null)
                {
                    string m = mode == AetherPumpMode.PressurizeForward
                        ? "TM_AetherPump_ModePressurize".TranslateSimple()
                        : "TM_AetherPump_ModeVacuum".TranslateSimple();
                    int inPct = Mathf.RoundToInt(flow.SampleCell(IntakeCell).Density * 100f);
                    int outPct = Mathf.RoundToInt(flow.SampleCell(OutputCell).Density * 100f);
                    return "TM_AetherPump_Inspect".Translate(m, inPct, outPct) + "\n" + "TM_AetherPump_FilterLine".Translate(filt);
                }
            }
            return "TM_AetherPump_FilterLine".Translate(filt);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref mode, "TM_aetherPumpMode", AetherPumpMode.PressurizeForward);
            Scribe_Values.Look(ref selectedFluid, "TM_pumpFluidSelection", AetherFluidSelection.Any);
        }
    }

    // ==================== 3. Aether Reservoir (Spherical Tank #7 — Pipe & Room Buffer) ====================

    public enum AetherReservoirMode : byte
    {
        AutoBuffer = 0,
        SiphonIn = 1,
        VentOut = 2
    }

    public class CompProperties_AetherReservoir : CompProperties
    {
        public float maxStoredAether = 150f;
        public float transferPerStep = 0.35f;

        public CompProperties_AetherReservoir()
        {
            compClass = typeof(CompAetherReservoir);
        }
    }

    public sealed class CompAetherReservoir : ThingComp
    {
        private float storedAether;
        private int storedImpuritySlot = -1;
        private float storedImpurityUnits;
        private AetherReservoirMode mode = AetherReservoirMode.AutoBuffer;
        private AetherFluidSelection targetFilter = AetherFluidSelection.Any;

        public CompProperties_AetherReservoir Props => (CompProperties_AetherReservoir)props;
        public float StoredAether => storedAether;
        public float TotalStoredUnits => Mathf.Max(storedAether, storedImpurityUnits);
        public float StoredFillPercent => Props.maxStoredAether > 0f ? Mathf.Clamp01(TotalStoredUnits / Props.maxStoredAether) : 0f;
        public int StoredImpuritySlot => storedImpurityUnits > 0.05f ? storedImpuritySlot : -1;
        public float StoredImpurityUnits => storedImpurityUnits;

        public AetherReservoirMode Mode
        {
            get => mode;
            set => mode = value;
        }

        public AetherFluidSelection TargetFilter
        {
            get => targetFilter;
            set => targetFilter = value;
        }

        public bool CanAcceptFromPipe =>
            parent != null
            && parent.Spawned
            && !parent.IsBrokenDown()
            && FlickUtility.WantsToBeOn(parent)
            && mode != AetherReservoirMode.VentOut
            && TotalStoredUnits < Props.maxStoredAether - 0.01f;

        public float AcceptFluidFromPipe(int impuritySlot, float offeredPipeUnits)
        {
            if (!CanAcceptFromPipe || offeredPipeUnits <= 0.0001f) return 0f;
            if (!AetherFluidUtility.MatchesSlot(targetFilter, impuritySlot)) return 0f;

            if (impuritySlot < 0)
            {
                // Pure mana: reject if tank currently holds concentrated miasma
                if (storedImpurityUnits > 0.05f) return 0f;
                float space = Mathf.Max(0f, Props.maxStoredAether - storedAether);
                float take = Mathf.Min(offeredPipeUnits, space);
                storedAether += take;
                return take;
            }
            else
            {
                // Impurity: reject if tank currently holds pure mana or a different impurity
                if (storedAether > 0.05f) return 0f;
                if (storedImpurityUnits > 0.05f && storedImpuritySlot >= 0 && storedImpuritySlot != impuritySlot)
                    return 0f;
                float space = Mathf.Max(0f, Props.maxStoredAether - storedImpurityUnits);
                float take = Mathf.Min(offeredPipeUnits, space);
                storedImpuritySlot = impuritySlot;
                storedImpurityUnits += take;
                return take;
            }
        }

        public void SetStoredForTesting(float aether, int impSlot = -1, float impUnits = 0f)
        {
            storedAether = Mathf.Clamp(aether, 0f, Props.maxStoredAether);
            storedImpuritySlot = impSlot;
            storedImpurityUnits = Mathf.Clamp(impUnits, 0f, Props.maxStoredAether);
        }

        public void PurgeTank()
        {
            storedAether = 0f;
            storedImpurityUnits = 0f;
            storedImpuritySlot = -1;
        }

        public void TickFluidStep(MapComponent_AetherFlow comp, ViscousAetherSolver solver)
        {
            if (parent == null || !parent.Spawned || parent.IsBrokenDown() || !FlickUtility.WantsToBeOn(parent))
                return;

            // 1. Feed connected Pipe Network consumers (Crystallizers in AutoBuffer/VentOut, Outlets in VentOut)
            AetherPipeNetwork net = comp?.GetPipeNetworkFor(parent);
            if (net != null)
            {
                if (mode == AetherReservoirMode.AutoBuffer && (net.Crystallizers.Count > 0 || net.Turrets.Count > 0))
                {
                    PushStoredToNetwork(net, solver, allowOutlets: false);
                }
                else if (mode == AetherReservoirMode.VentOut && (net.Crystallizers.Count > 0 || net.Turrets.Count > 0 || net.Outlets.Count > 0))
                {
                    if (PushStoredToNetwork(net, solver, allowOutlets: true) > 0.0001f)
                        return;
                }
            }

            // 2. Local Room Ambient Exchange (Buffer / SiphonIn / VentOut)
            IntVec3 pos = parent.Position;
            if (solver == null || !solver.InBounds(pos.x, pos.z)) return;
            int idx = solver.CellToIndex(pos.x, pos.z);
            LocalAetherCellSample s = solver.SampleIndex(idx);

            bool doAbsorb = false;
            bool doRelease = false;

            if (mode == AetherReservoirMode.SiphonIn)
            {
                doAbsorb = s.Density > 0.06f && storedAether < Props.maxStoredAether;
            }
            else if (mode == AetherReservoirMode.VentOut)
            {
                doRelease = (storedAether > 0.01f || storedImpurityUnits > 0.01f) && s.Density < 2.65f;
            }
            else
            {
                if (storedImpurityUnits < 0.05f)
                {
                    if (s.Density > 1.30f && storedAether < Props.maxStoredAether)
                        doAbsorb = true;
                    else if (s.Density < 0.88f && storedAether > 0.02f)
                        doRelease = true;
                }
            }

            if (doAbsorb)
            {
                float space = Props.maxStoredAether - storedAether;
                float want = Mathf.Min(Props.transferPerStep, space);
                if (mode == AetherReservoirMode.AutoBuffer)
                    want = Mathf.Min(want, (s.Density - 1.25f) * 0.6f);

                float taken = solver.ConsumeDensityImmediate(idx, Mathf.Max(0f, want));
                storedAether = Mathf.Min(Props.maxStoredAether, storedAether + taken);

                if (mode == AetherReservoirMode.SiphonIn)
                {
                    int dom = s.DominantImpurity(out float impStr);
                    if (dom >= 0 && impStr > 0.04f && (storedImpuritySlot < 0 || storedImpuritySlot == dom || storedImpurityUnits < 0.05f))
                    {
                        float pull = Mathf.Min(impStr * 0.35f, 0.14f);
                        solver.AddImpurityImmediate(idx, dom, -pull);
                        storedImpuritySlot = dom;
                        storedImpurityUnits = Mathf.Min(Props.maxStoredAether, storedImpurityUnits + pull * AetherFluidUtility.ImpurityToPipeUnits);
                    }
                }
            }
            else if (doRelease)
            {
                float emit = Mathf.Min(Props.transferPerStep, storedAether);
                if (mode == AetherReservoirMode.AutoBuffer)
                    emit = Mathf.Min(emit, (0.95f - s.Density) * 0.65f);

                if (emit > 0f)
                {
                    storedAether = Mathf.Max(0f, storedAether - emit);
                    solver.AddDensityImmediate(idx, emit);
                    foreach (IntVec3 adj in GenAdj.CardinalDirections)
                    {
                        IntVec3 nc = pos + adj;
                        if (!solver.InBounds(nc.x, nc.z) || storedAether <= 0.01f) continue;
                        int nIdx = solver.CellToIndex(nc.x, nc.z);
                        if (solver.Permeability[nIdx] <= 0.05f && solver.DuctMask[nIdx] == 0) continue;
                        float side = Mathf.Min(emit * 0.35f, storedAether);
                        storedAether -= side;
                        solver.AddDensityImmediate(nIdx, side);
                    }
                }

                if (mode == AetherReservoirMode.VentOut && storedImpuritySlot >= 0 && storedImpurityUnits > 0.01f)
                {
                    float pipeOut = Mathf.Min(Props.transferPerStep * 1.4f, storedImpurityUnits);
                    storedImpurityUnits = Mathf.Max(0f, storedImpurityUnits - pipeOut);
                    solver.AddImpurityImmediate(idx, storedImpuritySlot, pipeOut / AetherFluidUtility.ImpurityToPipeUnits);
                    if (storedImpurityUnits <= 0.01f)
                    {
                        storedImpurityUnits = 0f;
                        storedImpuritySlot = -1;
                    }
                }
            }
        }

        private float PushStoredToNetwork(AetherPipeNetwork net, ViscousAetherSolver solver, bool allowOutlets)
        {
            float stepRate = Props.transferPerStep * 2.2f;
            if (storedImpurityUnits > 0.01f && storedImpuritySlot >= 0)
            {
                float offer = Mathf.Min(stepRate, storedImpurityUnits);
                float sent = net.PushFluid(solver, storedImpuritySlot, offer, parent, allowReservoirs: false, allowOutlets: allowOutlets);
                if (sent > 0f)
                {
                    storedImpurityUnits = Mathf.Max(0f, storedImpurityUnits - sent);
                    if (storedImpurityUnits <= 0.01f)
                    {
                        storedImpurityUnits = 0f;
                        storedImpuritySlot = -1;
                    }
                }
                return sent;
            }
            if (storedAether > 0.01f)
            {
                float offer = Mathf.Min(stepRate, storedAether);
                float sent = net.PushFluid(solver, -1, offer, parent, allowReservoirs: false, allowOutlets: allowOutlets);
                if (sent > 0f)
                    storedAether = Mathf.Max(0f, storedAether - sent);
                return sent;
            }
            return 0f;
        }

        public override void PostDraw()
        {
            base.PostDraw();
            if (parent == null || !parent.Spawned || TotalStoredUnits <= 0.2f) return;

            Color barCol = AetherFluidUtility.GetFluidColor(StoredImpuritySlot);
            GenDraw.FillableBarRequest r = default;
            r.center = parent.DrawPos + Vector3.up * 0.1f + new Vector3(0f, 0f, -0.42f);
            r.size = new Vector2(0.72f, 0.11f);
            r.fillPercent = StoredFillPercent;
            r.filledMat = SolidColorMaterials.SimpleSolidColorMaterial(barCol);
            r.unfilledMat = SolidColorMaterials.SimpleSolidColorMaterial(new Color(0.12f, 0.14f, 0.18f));
            r.margin = 0.02f;
            GenDraw.DrawFillableBar(r);
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra())
                yield return g;

            string modeLabel = mode switch
            {
                AetherReservoirMode.SiphonIn => "TM_AetherReservoir_ModeSiphon".TranslateSimple(),
                AetherReservoirMode.VentOut => "TM_AetherReservoir_ModeVent".TranslateSimple(),
                _ => "TM_AetherReservoir_ModeBuffer".TranslateSimple()
            };

            yield return new Command_Action
            {
                defaultLabel = modeLabel,
                defaultDesc = "TM_AetherReservoir_ModeDesc".Translate(),
                icon = AetherOverlayUI.OverlayIcon,
                action = () =>
                {
                    mode = (AetherReservoirMode)(((int)mode + 1) % 3);
                }
            };

            yield return new Command_Action
            {
                defaultLabel = "TM_AetherCrystallizer_FilterBtn".Translate(AetherFluidUtility.GetSelectionLabel(targetFilter)),
                defaultDesc = "TM_AetherReservoir_FilterDesc".Translate(),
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

            if (TotalStoredUnits > 0.1f)
            {
                yield return new Command_Action
                {
                    defaultLabel = "TM_AetherReservoir_PurgeBtn".Translate(),
                    defaultDesc = "TM_AetherReservoir_PurgeDesc".Translate(),
                    icon = TexCommand.ForbidOn,
                    action = PurgeTank
                };
            }
        }

        public override string CompInspectStringExtra()
        {
            string modeLabel = mode switch
            {
                AetherReservoirMode.SiphonIn => "TM_AetherReservoir_ModeSiphon".TranslateSimple(),
                AetherReservoirMode.VentOut => "TM_AetherReservoir_ModeVent".TranslateSimple(),
                _ => "TM_AetherReservoir_ModeBuffer".TranslateSimple()
            };
            string baseLine = "TM_AetherReservoir_Inspect".Translate(
                TotalStoredUnits.ToString("F1"),
                Props.maxStoredAether.ToString("F0"),
                Mathf.RoundToInt(StoredFillPercent * 100f),
                modeLabel);

            if (StoredImpuritySlot >= 0)
            {
                string impName = TMAetherImpurityRegistry.GetSlot(StoredImpuritySlot)?.LabelCap ?? "Miasma";
                baseLine += "\n" + "TM_AetherReservoir_ImpurityInspect".Translate(impName, storedImpurityUnits.ToString("F1"));
            }
            return baseLine;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref storedAether, "TM_storedAether", 0f);
            Scribe_Values.Look(ref storedImpuritySlot, "TM_storedImpSlot", -1);
            Scribe_Values.Look(ref storedImpurityUnits, "TM_storedImpUnits", 0f);
            Scribe_Values.Look(ref mode, "TM_reservoirMode", AetherReservoirMode.AutoBuffer);
            Scribe_Values.Look(ref targetFilter, "TM_reservoirFilter", AetherFluidSelection.Any);
        }
    }

    // ==================== 4. Aether Astrolabe (Planetary Leyline & Storm Forecast #8) ====================

    public class CompProperties_AetherAstrolabe : CompProperties
    {
        public CompProperties_AetherAstrolabe()
        {
            compClass = typeof(CompAetherAstrolabe);
        }
    }

    public sealed class CompAetherAstrolabe : ThingComp
    {
        public override string CompInspectStringExtra()
        {
            if (parent?.Map == null) return null;
            RimWorld.Planet.PlanetTile tile = Compatibility.TrueLevelsCompat.ResolveColonyGroundTile(parent.Map, out _);
            if (!tile.Valid) return null;
            var wc = WorldComponent_AetherCurrents.Current;
            if (wc == null) return null;

            WorldAetherSample nowS = wc.SampleTile(tile, 0);
            WorldAetherSample h24 = wc.SampleTile(tile, 60000);  // +24h
            WorldAetherSample h48 = wc.SampleTile(tile, 120000); // +48h

            string f24 = FormatFrontShort(h24.DominantFront);
            string f48 = FormatFrontShort(h48.DominantFront);
            return "TM_AetherAstrolabe_Inspect".Translate(
                Mathf.RoundToInt(nowS.EffectiveDensity * 100f),
                Mathf.RoundToInt(h24.EffectiveDensity * 100f),
                f24,
                Mathf.RoundToInt(h48.EffectiveDensity * 100f),
                f48);
        }

        private static string FormatFrontShort(AetherFrontKind kind)
        {
            return kind switch
            {
                AetherFrontKind.Surge => "TM_AetherFront_Surge".TranslateSimple(),
                AetherFrontKind.Drain => "TM_AetherFront_Drain".TranslateSimple(),
                AetherFrontKind.Storm => "TM_AetherFront_Storm".TranslateSimple(),
                AetherFrontKind.ImpurityPlume => "TM_AetherFront_Plume".TranslateSimple(),
                _ => "TM_AetherFront_Calm".TranslateSimple()
            };
        }
    }

    /// <summary>
    /// PlaceWorker that automatically shows the live Mana Flow overlay AND highlights connected
    /// Pump Conduits while placing Aether walls, pipes, pumps, outlets, reservoirs, or crystallizers.
    /// </summary>
    public sealed class PlaceWorker_ShowAetherFlow : PlaceWorker
    {
        public override void DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing thing = null)
        {
            Map map = Find.CurrentMap;
            if (map == null) return;

            var flow = MapComponent_AetherFlow.For(map);
            flow?.RequestPlacementOverlayPreview();
            flow?.DrawPipeConduitHighlights();
        }
    }
}
