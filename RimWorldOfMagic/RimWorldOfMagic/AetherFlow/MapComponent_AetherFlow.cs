using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using RimWorld;
using UnityEngine;
using Verse;

namespace TorannMagic.AetherFlow
{
    public enum AetherOverlaySubMode : byte
    {
        FlowAndDensity = 0,
        Impurities = 1,
        PermeabilityAndDucts = 2
    }

    /// <summary>
    /// Per-map manager for the 1:1 viscous ("кисельная") Aether Flow &amp; Impurity simulation,
    /// magical statuettes/sculptures emission, engineering ducts/pumps/reservoirs, and pawn exposure.
    /// </summary>
    public sealed class MapComponent_AetherFlow : MapComponent
    {
        public const int FluidStepIntervalTicks = 15;      // 4 steps/sec lively fluid cadence
        public const int EmitterScanIntervalTicks = 300;   // 5s refresh for plants/corpses
        public const int PawnExposureIntervalTicks = 180;  // 3s pawn exposure check

        // Global UI overlay toggle (shared across maps like vanilla ShowBeauty / ShowTemperatureOverlay)
        public static bool ShowManaFlowOverlay;
        public static bool ShowWorldManaOverlay;
        public static AetherOverlaySubMode OverlaySubMode = AetherOverlaySubMode.FlowAndDensity;

        /// <summary>
        /// Optional bridge registered by TorannMagic.Integrations when Atmosphere_Overhaul is active.
        /// Returns physical wind (vx, vz) in m/s at a sample cell.
        /// </summary>
        public static Func<Map, IntVec3, Vector2?> ExternalWindProvider;

        /// <summary>
        /// Optional bridge registered by TorannMagic.Integrations to push physical wind/temperature
        /// impulses into Atmosphere_Overhaul when Wind, Fire, or Ice spells are cast.
        /// </summary>
        public static Action<Pawn, IntVec3, TMAbilityDef, float> ExternalSpellAtmosphereHook;

        private struct PendingImpulse
        {
            public int CellIndex;
            public float DensityDelta;
            public float VelXDelta;
            public float VelZDelta;
            public int ImpuritySlot;
            public float ImpurityDelta;
        }

        private ViscousAetherSolver solver;
        private Task activeStepTask;
        private bool fullTopologyDirty = true;
        private readonly HashSet<int> dirtyCells = new HashSet<int>();
        private readonly List<PendingImpulse> pendingImpulses = new List<PendingImpulse>(64);

        // Registered buildings & magical art emitters (event-maintained + periodic lightweight validation)
        private readonly HashSet<Thing> magicalArtEmitters = new HashSet<Thing>();
        private readonly HashSet<Thing> arcaneDucts = new HashSet<Thing>();
        private readonly HashSet<Thing> aetherConduits = new HashSet<Thing>();
        private readonly HashSet<CompAetherGrate> aetherGrates = new HashSet<CompAetherGrate>();
        private readonly HashSet<CompAetherPump> aetherPumps = new HashSet<CompAetherPump>();
        private readonly HashSet<CompAetherOutlet> aetherOutlets = new HashSet<CompAetherOutlet>();
        private readonly HashSet<CompAetherReservoir> aetherReservoirs = new HashSet<CompAetherReservoir>();
        private readonly HashSet<CompAetherCrystallizer> aetherCrystallizers = new HashSet<CompAetherCrystallizer>();
        private readonly HashSet<CompManaCrucible> manaCrucibles = new HashSet<CompManaCrucible>();
        private readonly HashSet<CompAetherFieldSuppressor> aetherSuppressors = new HashSet<CompAetherFieldSuppressor>();
        private readonly HashSet<CompAetherTrap> aetherTraps = new HashSet<CompAetherTrap>();
        private readonly HashSet<CompAetherTurretFeed> aetherTurrets = new HashSet<CompAetherTurretFeed>();
        private readonly HashSet<ColonyAtlas.CompColonyHeart> colonyHearts = new HashSet<ColonyAtlas.CompColonyHeart>();
        private readonly HashSet<IAetherPipeConsumer> externalPipeConsumers = new HashSet<IAetherPipeConsumer>();
        private readonly HashSet<Thing> astrolabesAndObservatories = new HashSet<Thing>();
        private readonly HashSet<CompAetherDraftBrazier> draftBraziers = new HashSet<CompAetherDraftBrazier>();
        private readonly HashSet<Building_TMAetherBreeze> aetherBreezeNodes = new HashSet<Building_TMAetherBreeze>();
        private readonly HashSet<CompGeomanticLeyTap> geomanticLeyTaps = new HashSet<CompGeomanticLeyTap>();
        private readonly HashSet<CompAetherWindmill> aetherWindmills = new HashSet<CompAetherWindmill>();

        // Pressurized Pump Conduit network cache
        private bool pipeNetworksDirty = true;
        private readonly List<AetherPipeNetwork> pipeNetworks = new List<AetherPipeNetwork>();
        private readonly Dictionary<Thing, AetherPipeNetwork> thingPipeNetwork = new Dictionary<Thing, AetherPipeNetwork>();
        private readonly List<IntVec3> tmpConduitHighlightCells = new List<IntVec3>();

        // Cached natural emitters refreshed every 300 ticks
        private readonly List<IntVec3> cachedAnimaCells = new List<IntVec3>();
        private readonly List<PomanaEmitter> cachedPomanaEmitters = new List<PomanaEmitter>();
        private readonly List<IntVec3> cachedMagicyteCells = new List<IntVec3>();
        private readonly List<IntVec3> cachedRottingCorpseCells = new List<IntVec3>();
        private readonly List<IntVec3> cachedVoidCoreCells = new List<IntVec3>();
        private readonly List<IntVec3> cachedVoidPerimeterCells = new List<IntVec3>();
        private int lastNaturalScanTick = -9999;

        private struct PomanaEmitter
        {
            public IntVec3 Cell;
            public float Growth;
        }

        public const float PomanaMaxAetherPerStep = 0.004f;
        public const float PomanaMaxAnimaGracePerStep = 0.003f;
        public const float PomanaAetherCeiling = 1.15f;

        // Scribe buffer
        private byte[] savedQuantizedDensity;
        private bool loadedFromQuantizedSave;
        private bool migratedSovereignImplantStockpiles;
        private Vector2 cachedVeinDir = new Vector2(0.86f, 0.50f);
        private int cachedMapSalt = 1337;
        private float[] cachedTerrainResonanceOffset;
        private int lastResonanceDriftTick = -99999;

        // Lazy per-map overlay renderers
        private AetherOverlayDrawer overlayDrawer;
        private AetherStreamlineRenderer streamlineRenderer;
        private int lastOverlayVersion = -1;
        private AetherOverlaySubMode lastRenderedSubMode = AetherOverlaySubMode.FlowAndDensity;
        private int lastPlacementPreviewFrame = -999;
        public static bool PlacementOverlayMuted;

        public bool IsPlacementPreviewRequestedNow => Time.frameCount - lastPlacementPreviewFrame <= 2;

        public bool IsOverlayEffectivelyVisible =>
            ShowManaFlowOverlay || (IsPlacementPreviewRequestedNow && !PlacementOverlayMuted);

        public void RequestPlacementOverlayPreview()
        {
            int frame = Time.frameCount;
            if (frame - lastPlacementPreviewFrame > 8)
            {
                // Fresh build-designator selection: initialize mute flag from Mod Settings preference
                PlacementOverlayMuted = !(ModOptions.Settings.Instance?.autoShowAetherOverlayOnBuild ?? true);
            }
            lastPlacementPreviewFrame = frame;
        }

        public static void ToggleLocalOverlayOrPlacementPreview(Map map)
        {
            var comp = For(map);
            if (comp != null && comp.IsPlacementPreviewRequestedNow)
            {
                if (comp.IsOverlayEffectivelyVisible)
                {
                    ShowManaFlowOverlay = false;
                    PlacementOverlayMuted = true;
                }
                else
                {
                    PlacementOverlayMuted = false;
                }
                return;
            }
            ShowManaFlowOverlay = !ShowManaFlowOverlay;
        }

        public ViscousAetherSolver Solver
        {
            get
            {
                EnsureSolverInitialized();
                return solver;
            }
        }

        public MapComponent_AetherFlow(Map map) : base(map)
        {
        }

        public static MapComponent_AetherFlow For(Map map) =>
            map?.components != null ? map.GetComponent<MapComponent_AetherFlow>() : null;

        public override void FinalizeInit()
        {
            base.FinalizeInit();
            if (!migratedSovereignImplantStockpiles)
            {
                Implants.ArcaneImplanterCatalog.RepairLegacySovereignStockpileFilters(map);
                migratedSovereignImplantStockpiles = true;
            }
            AetherFlowToggleUtility.NotifySettingSyncIfNeeded();
            if (!AetherFlowToggleUtility.IsEnabled)
                return;
            EnsureSolverInitialized();
            RebuildRegisteredThingsFromMap();
            RebuildFullTopology();
            ScanNaturalEmitters();

            // Pre-sculpt micro-leyline rivers, windward cliff crests, and leeward mountain wakes immediately on fresh maps
            // (or pre-Aether saves) so the overlay never starts as a flat uniform sheet!
            if (solver != null && !loadedFromQuantizedSave)
            {
                WorldAetherSample ws = EvaluateAmbientWorldSample();
                Vector2 wind = ApplyMapConditionsAndExternalBridge(ws, out float bndRho, out int impSlot, out float impStr);
                int initTick = Verse.Current.Game?.tickManager?.TicksGame ?? 0;
                lastResonanceDriftTick = initTick;
                RefreshDynamicNaturalResonance(initTick, wind);
                for (int i = 0; i < solver.CellCount; i++)
                {
                    if (solver.Permeability[i] <= 0.001f && solver.DuctMask[i] == 0)
                    {
                        solver.SetDensityImmediate(i, 0f);
                    }
                    else if (solver.RoofMask[i] == 2)
                    {
                        // Deep overhead mountain caves hold dimmer natural ambient mana unless fed by veins/ducts
                        solver.SetDensityImmediate(i, bndRho * 0.62f);
                    }
                    else
                    {
                        solver.SetDensityImmediate(i, Mathf.Clamp(bndRho * solver.NaturalResonance[i], 0.10f, ViscousAetherSolver.MaxDensity));
                    }
                }
                float visc = ModOptions.Settings.Instance != null ? ModOptions.Settings.Instance.aetherViscosity : 1.0f;
                int warmupSteps = (solver.Width >= 60 && solver.Height >= 60) ? 18 : 6;
                for (int s = 0; s < warmupSteps; s++)
                {
                    solver.StepSimulation(bndRho, wind, impSlot, impStr, visc);
                }
            }
        }

        private void EnsureSolverInitialized()
        {
            if (map == null) return;
            if (solver != null && (solver.Width != map.Size.x || solver.Height != map.Size.z))
            {
                solver = null;
            }
            if (solver != null) return;
            WorldAetherSample ws = EvaluateAmbientWorldSample();
            float initRho = ws.EffectiveDensity;
            cachedMapSalt = (map.uniqueID * 7919) ^ (Find.World?.info != null ? GenText.StableStringHash(Find.World.info.seedString ?? "rwom") : 4242);
            if (ws.LocalWind2D.sqrMagnitude > 1e-5f)
                cachedVeinDir = ws.LocalWind2D.normalized;
            else
                cachedVeinDir = new Vector2(0.86f, 0.50f);

            solver = new ViscousAetherSolver(map.Size.x, map.Size.z, initRho)
            {
                EnableNaturalStreamFilaments = true,
                MapSeedSalt = cachedMapSalt
            };
            cachedTerrainResonanceOffset = new float[solver.CellCount];
            if (savedQuantizedDensity != null && savedQuantizedDensity.Length > 0)
            {
                solver.ImportQuantizedDensityBytes(savedQuantizedDensity, stride: 2);
                savedQuantizedDensity = null;
                loadedFromQuantizedSave = true;
            }
        }

        public void RegisterThing(Thing t)
        {
            if (t == null) return;
            string dn = t.def?.defName ?? string.Empty;
            if (dn == "TM_ArcaneDuct")
            {
                arcaneDucts.Add(t);
                MarkCellDirty(t.Position);
            }
            if (dn == "TM_AetherConduit" || dn == "TM_AetherConduit_Medieval" || dn == "TM_AetherConduit_Neolithic")
            {
                aetherConduits.Add(t);
                pipeNetworksDirty = true;
                MarkCellDirty(t.Position);
            }
            if (dn == "TM_AetherAstrolabe" || dn == "TM_AetherAstrolabe_Medieval" || dn == "TM_AetherAstrolabe_Neolithic" || dn == "TM_StellarObservatory")
            {
                astrolabesAndObservatories.Add(t);
            }
            if (IsMagicalManaEmittingArt(t))
            {
                magicalArtEmitters.Add(t);
            }
            if (IsAnomalyVoidEmitterDef(dn) || dn == "TM_MineableMagicyte"
                || dn == "Plant_TreeAnima" || dn == "TM_TreeOfKnowledge" || dn == "TM_Plant_Pomanasyrrium")
            {
                lastNaturalScanTick = -99999;
                MarkRectDirty(t.OccupiedRect());
            }
            if (t is Building b)
            {
                var grate = b.GetComp<CompAetherGrate>();
                if (grate != null) aetherGrates.Add(grate);
                var pump = b.GetComp<CompAetherPump>();
                if (pump != null) { aetherPumps.Add(pump); pipeNetworksDirty = true; }
                var outlet = b.GetComp<CompAetherOutlet>();
                if (outlet != null) { aetherOutlets.Add(outlet); pipeNetworksDirty = true; }
                var res = b.GetComp<CompAetherReservoir>();
                if (res != null) { aetherReservoirs.Add(res); pipeNetworksDirty = true; }
                var cryst = b.GetComp<CompAetherCrystallizer>();
                if (cryst != null) { aetherCrystallizers.Add(cryst); pipeNetworksDirty = true; }
                var crucible = b.GetComp<CompManaCrucible>();
                if (crucible != null) manaCrucibles.Add(crucible);
                var supp = b.GetComp<CompAetherFieldSuppressor>();
                if (supp != null) { aetherSuppressors.Add(supp); pipeNetworksDirty = true; }
                var trap = b.GetComp<CompAetherTrap>();
                if (trap != null) aetherTraps.Add(trap);
                var turr = b.GetComp<CompAetherTurretFeed>();
                if (turr != null) { aetherTurrets.Add(turr); pipeNetworksDirty = true; }
                var heart = b.GetComp<ColonyAtlas.CompColonyHeart>();
                if (heart != null) { colonyHearts.Add(heart); pipeNetworksDirty = true; }
                var allComps = b.AllComps;
                if (allComps != null)
                {
                    for (int i = 0; i < allComps.Count; i++)
                    {
                        if (allComps[i] is IAetherPipeConsumer extConsumer)
                        {
                            externalPipeConsumers.Add(extConsumer);
                            pipeNetworksDirty = true;
                        }
                    }
                }
                var brz = b.GetComp<CompAetherDraftBrazier>();
                if (brz != null) draftBraziers.Add(brz);
                var leyTap = b.GetComp<CompGeomanticLeyTap>();
                if (leyTap != null) geomanticLeyTaps.Add(leyTap);
                var wm = b.GetComp<CompAetherWindmill>();
                if (wm != null) { aetherWindmills.Add(wm); pipeNetworksDirty = true; }
                if (b is Building_TMAetherBreeze breezeNode)
                    aetherBreezeNodes.Add(breezeNode);

                if (t.def.fillPercent >= 0.2f || t is Building_Door || grate != null
                    || dn == "TM_ArcaneDuct" || dn == "TM_AetherConduit" || dn == "TM_AetherConduit_Medieval" || dn == "TM_AetherConduit_Neolithic"
                    || dn == "TM_AetherConductingWall" || dn == "TM_AetherBlockingWall" || dn == "TM_AetherFilteringWall"
                    || IsOdysseyShipHullWall(t.def))
                {
                    MarkRectDirty(t.OccupiedRect());
                }
            }
        }

        public void UnregisterThing(Thing t, CellRect occupiedBeforeDespawn)
        {
            if (t == null) return;
            arcaneDucts.Remove(t);
            if (aetherConduits.Remove(t))
                pipeNetworksDirty = true;
            magicalArtEmitters.Remove(t);
            astrolabesAndObservatories.Remove(t);
            if (t is Building b)
            {
                var grate = b.GetComp<CompAetherGrate>();
                if (grate != null) aetherGrates.Remove(grate);
                var pump = b.GetComp<CompAetherPump>();
                if (pump != null && aetherPumps.Remove(pump)) pipeNetworksDirty = true;
                var outlet = b.GetComp<CompAetherOutlet>();
                if (outlet != null && aetherOutlets.Remove(outlet)) pipeNetworksDirty = true;
                var res = b.GetComp<CompAetherReservoir>();
                if (res != null && aetherReservoirs.Remove(res)) pipeNetworksDirty = true;
                var cryst = b.GetComp<CompAetherCrystallizer>();
                if (cryst != null && aetherCrystallizers.Remove(cryst)) pipeNetworksDirty = true;
                var crucible = b.GetComp<CompManaCrucible>();
                if (crucible != null) manaCrucibles.Remove(crucible);
                var supp = b.GetComp<CompAetherFieldSuppressor>();
                if (supp != null && aetherSuppressors.Remove(supp)) pipeNetworksDirty = true;
                var trap = b.GetComp<CompAetherTrap>();
                if (trap != null) aetherTraps.Remove(trap);
                var turr = b.GetComp<CompAetherTurretFeed>();
                if (turr != null && aetherTurrets.Remove(turr)) pipeNetworksDirty = true;
                var heart = b.GetComp<ColonyAtlas.CompColonyHeart>();
                if (heart != null && colonyHearts.Remove(heart)) pipeNetworksDirty = true;
                var allComps = b.AllComps;
                if (allComps != null)
                {
                    for (int i = 0; i < allComps.Count; i++)
                    {
                        if (allComps[i] is IAetherPipeConsumer extConsumer && externalPipeConsumers.Remove(extConsumer))
                            pipeNetworksDirty = true;
                    }
                }
                var brz = b.GetComp<CompAetherDraftBrazier>();
                if (brz != null) draftBraziers.Remove(brz);
                var leyTap = b.GetComp<CompGeomanticLeyTap>();
                if (leyTap != null) geomanticLeyTaps.Remove(leyTap);
                var wm = b.GetComp<CompAetherWindmill>();
                if (wm != null && aetherWindmills.Remove(wm)) pipeNetworksDirty = true;
                if (b is Building_TMAetherBreeze breezeNode)
                    aetherBreezeNodes.Remove(breezeNode);
            }
            MarkRectDirty(occupiedBeforeDespawn);
        }

        public AetherPipeNetwork GetPipeNetworkFor(Thing thing)
        {
            if (thing == null) return null;
            EnsurePipeNetworksBuilt();
            return thingPipeNetwork.TryGetValue(thing, out AetherPipeNetwork net) ? net : null;
        }

        public void DrawPipeConduitHighlights()
        {
            EnsurePipeNetworksBuilt();
            tmpConduitHighlightCells.Clear();
            foreach (Thing c in aetherConduits)
            {
                if (c != null && c.Spawned && !c.Destroyed)
                    tmpConduitHighlightCells.Add(c.Position);
            }
            if (tmpConduitHighlightCells.Count > 0)
            {
                GenDraw.DrawFieldEdges(tmpConduitHighlightCells, new Color(0.32f, 0.90f, 1.00f));
            }
        }

        public void MarkPipeNetworksDirty()
        {
            pipeNetworksDirty = true;
        }

        private void EnsurePipeNetworksBuilt()
        {
            if (!pipeNetworksDirty) return;
            pipeNetworksDirty = false;
            pipeNetworks.Clear();
            thingPipeNetwork.Clear();

            var cellThings = new Dictionary<IntVec3, List<Thing>>();
            void AddNode(Thing t)
            {
                if (t == null || !t.Spawned || t.Destroyed || t.Map != map) return;
                CellRect rect = t.OccupiedRect();
                for (int z = rect.minZ; z <= rect.maxZ; z++)
                {
                    for (int x = rect.minX; x <= rect.maxX; x++)
                    {
                        IntVec3 c = new IntVec3(x, 0, z);
                        if (!cellThings.TryGetValue(c, out List<Thing> list))
                        {
                            list = new List<Thing>(2);
                            cellThings[c] = list;
                        }
                        if (!list.Contains(t))
                            list.Add(t);
                    }
                }
            }

            foreach (Thing c in aetherConduits) AddNode(c);
            foreach (CompAetherPump p in aetherPumps) AddNode(p?.parent);
            foreach (CompAetherOutlet o in aetherOutlets) AddNode(o?.parent);
            foreach (CompAetherReservoir r in aetherReservoirs) AddNode(r?.parent);
            foreach (CompAetherCrystallizer cr in aetherCrystallizers) AddNode(cr?.parent);
            foreach (CompAetherFieldSuppressor sp in aetherSuppressors) AddNode(sp?.parent);
            foreach (CompAetherTurretFeed tf in aetherTurrets) AddNode(tf?.parent);
            foreach (ColonyAtlas.CompColonyHeart ch in colonyHearts) AddNode(ch?.parent);
            foreach (IAetherPipeConsumer ext in externalPipeConsumers) AddNode((ext as ThingComp)?.parent);
            foreach (CompAetherWindmill wm in aetherWindmills) AddNode(wm?.parent);

            if (cellThings.Count == 0) return;

            var visitedCells = new HashSet<IntVec3>();
            var queue = new Queue<IntVec3>();
            int nextId = 1;

            foreach (IntVec3 startCell in cellThings.Keys)
            {
                if (!visitedCells.Add(startCell)) continue;

                var net = new AetherPipeNetwork { NetworkId = nextId++ };
                var seenThings = new HashSet<Thing>();
                queue.Clear();
                queue.Enqueue(startCell);

                while (queue.Count > 0)
                {
                    IntVec3 cur = queue.Dequeue();
                    List<Thing> here = cellThings[cur];
                    for (int i = 0; i < here.Count; i++)
                    {
                        Thing t = here[i];
                        if (t.def?.defName == "TM_AetherConduit")
                            net.ConduitCells.Add(cur);

                        if (!seenThings.Add(t)) continue;
                        thingPipeNetwork[t] = net;
                        if (t is Building b)
                        {
                            var pump = b.GetComp<CompAetherPump>();
                            if (pump != null) net.Pumps.Add(pump);
                            var outlet = b.GetComp<CompAetherOutlet>();
                            if (outlet != null) net.Outlets.Add(outlet);
                            var res = b.GetComp<CompAetherReservoir>();
                            if (res != null) net.Reservoirs.Add(res);
                            var cryst = b.GetComp<CompAetherCrystallizer>();
                            if (cryst != null) net.Crystallizers.Add(cryst);
                            var turr = b.GetComp<CompAetherTurretFeed>();
                            if (turr != null) net.Turrets.Add(turr);
                            var heart = b.GetComp<ColonyAtlas.CompColonyHeart>();
                            if (heart != null) net.ColonyHearts.Add(heart);
                            var allComps = b.AllComps;
                            if (allComps != null)
                            {
                                for (int ci = 0; ci < allComps.Count; ci++)
                                {
                                    if (allComps[ci] is IAetherPipeConsumer extConsumer)
                                        net.ExternalConsumers.Add(extConsumer);
                                }
                            }
                        }
                    }

                    foreach (IntVec3 adj in GenAdj.CardinalDirections)
                    {
                        IntVec3 nc = cur + adj;
                        if (cellThings.ContainsKey(nc)
                            && Compatibility.TrueLevelsCompat.AreOnSameValidLevel(map, cur, nc)
                            && visitedCells.Add(nc))
                        {
                            queue.Enqueue(nc);
                        }
                    }

                    if (Compatibility.TrueLevelsCompat.HasMapLevels(map))
                    {
                        riserCellsBuffer.Clear();
                        if (Compatibility.TrueLevelsCompat.TryAppendCrossFloorRiserCells(map, cur, riserCellsBuffer))
                        {
                            for (int ri = 0; ri < riserCellsBuffer.Count; ri++)
                            {
                                IntVec3 rc = riserCellsBuffer[ri];
                                if (cellThings.ContainsKey(rc) && visitedCells.Add(rc))
                                {
                                    queue.Enqueue(rc);
                                }
                            }
                        }
                    }
                }

                pipeNetworks.Add(net);
            }
        }

        private readonly List<IntVec3> riserCellsBuffer = new List<IntVec3>();

        public bool TryGetBestActiveManaCrucibleBonus(IntVec3 workTablePos, out CompManaCrucible bestCrucible, out float speedOffset)
        {
            bestCrucible = null;
            speedOffset = 0f;
            if (!AetherFlowToggleUtility.IsEnabled) return false;
            foreach (CompManaCrucible c in manaCrucibles)
            {
                if (c?.parent == null || !c.parent.Spawned || c.parent.Destroyed || c.parent.Map != map) continue;
                if (!c.ProvidesWorkbenchSpeedBonus) continue;
                float r = c.Props.effectRadius;
                if (workTablePos.DistanceToSquared(c.parent.Position) > r * r) continue;
                if (!Compatibility.TrueLevelsCompat.AreOnSameValidLevel(map, workTablePos, c.parent.Position)) continue;
                float off = c.CurrentWorkSpeedOffset;
                if (off > speedOffset)
                {
                    speedOffset = off;
                    bestCrucible = c;
                }
            }
            return bestCrucible != null && speedOffset > 0f;
        }

        public bool TryGetBestActiveAetherWindmillBonus(IntVec3 workTablePos, out CompAetherWindmill bestWindmill, out float speedOffset)
        {
            bestWindmill = null;
            speedOffset = 0f;
            if (!AetherFlowToggleUtility.IsEnabled || aetherWindmills.Count == 0) return false;
            foreach (CompAetherWindmill wm in aetherWindmills)
            {
                if (wm?.parent == null || !wm.parent.Spawned || wm.parent.Destroyed || wm.parent.Map != map) continue;
                if (!wm.IsOperating) continue;
                float r = wm.Props.effectRadius;
                if (workTablePos.DistanceToSquared(wm.parent.Position) > r * r) continue;
                if (!Compatibility.TrueLevelsCompat.AreOnSameValidLevel(map, workTablePos, wm.parent.Position)) continue;
                float off = wm.CurrentWorkSpeedOffset;
                if (off > speedOffset)
                {
                    speedOffset = off;
                    bestWindmill = wm;
                }
            }
            return bestWindmill != null && speedOffset > 0f;
        }

        public void NotifyWorkTableUsed(Building_WorkTable workTable)
        {
            if (workTable == null || manaCrucibles.Count == 0 || !AetherFlowToggleUtility.IsEnabled) return;
            IntVec3 wtPos = workTable.Position;
            foreach (CompManaCrucible c in manaCrucibles)
            {
                if (c?.parent == null || !c.parent.Spawned || c.parent.Destroyed || c.parent.Map != map) continue;
                float r = c.Props.effectRadius;
                if (wtPos.DistanceToSquared(c.parent.Position) <= r * r
                    && Compatibility.TrueLevelsCompat.AreOnSameValidLevel(map, wtPos, c.parent.Position))
                {
                    c.NotifyNearbyWorkbenchUsed();
                }
            }
        }

        private float GetVoidCrucibleStructureBonusAt(IntVec3 pos)
        {
            foreach (CompManaCrucible c in manaCrucibles)
            {
                if (c?.parent == null || !c.parent.Spawned || c.parent.Destroyed || c.parent.Map != map) continue;
                if (!c.IsBurningCrystal || c.LoadedFuelMode != AetherCrucibleFuelMode.Void) continue;
                float r = c.Props.effectRadius;
                if (pos.DistanceToSquared(c.parent.Position) <= r * r
                    && Compatibility.TrueLevelsCompat.AreOnSameValidLevel(map, pos, c.parent.Position))
                    return 0.35f; // +35% efficiency for Magic Circles, Capacitors & Golem workstations (12-1 Void crystal)
            }
            return 0f;
        }

        public void MarkCellDirty(IntVec3 c)
        {
            if (solver == null || !solver.InBounds(c.x, c.z)) return;
            dirtyCells.Add(solver.CellToIndex(c.x, c.z));
        }

        public void MarkRectDirty(CellRect rect)
        {
            if (solver == null) { fullTopologyDirty = true; return; }
            for (int z = Mathf.Max(0, rect.minZ); z <= Mathf.Min(solver.Height - 1, rect.maxZ); z++)
            {
                for (int x = Mathf.Max(0, rect.minX); x <= Mathf.Min(solver.Width - 1, rect.maxX); x++)
                {
                    dirtyCells.Add(solver.CellToIndex(x, z));
                }
            }
        }

        public void MarkFullTopologyDirty() => fullTopologyDirty = true;

        public bool TryGetActiveAstrolabeOrObservatory(out Building provider)
        {
            provider = null;
            foreach (Thing t in astrolabesAndObservatories)
            {
                if (t is Building b && b.Spawned && !b.Destroyed && b.Map == map && b.Faction == Faction.OfPlayer)
                {
                    var pwr = b.GetComp<CompPowerTrader>();
                    if (pwr != null && !pwr.PowerOn) continue;
                    if (!FlickUtility.WantsToBeOn(b) || b.IsBrokenDown()) continue;
                    provider = b;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Checks whether an art piece / statuette / sculpture is crafted from Mana Wood (Wood of Knowledge),
        /// Unrefined Magicyte, or Arcalleum, and computes its per-step aether &amp; Anima Grace emission!
        /// </summary>
        public static bool TryGetSculptureManaEmission(
            Thing thing,
            out float aetherPerStep,
            out int impuritySlot,
            out float impurityPerStep)
        {
            aetherPerStep = 0f;
            impuritySlot = -1;
            impurityPerStep = 0f;

            if (thing?.def == null) return false;
            bool isArt = thing is Building_Art
                         || thing.TryGetComp<CompArt>() != null
                         || (thing.def.thingCategories != null && thing.def.thingCategories.Contains(ThingCategoryDefOf.BuildingsArt));
            if (!isArt) return false;

            string stuffName = thing.Stuff?.defName;
            string defName = thing.def.defName ?? string.Empty;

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

            // Scale by sculpture footprint (1x1 Small = 1.0x, 2x2 Large = 2.2x, 3x3+ Grand = 4.0x)
            int area = Mathf.Max(1, thing.def.size.x * thing.def.size.z);
            float sizeMult = area <= 1 ? 1.0f : (area <= 4 ? 2.2f : 4.0f);

            // Scale by artistic quality (Awful 0.6x -> Normal 1.0x -> Masterwork 1.55x -> Legendary 2.0x)
            float qualMult = 1.0f;
            if (thing.TryGetQuality(out QualityCategory qc))
            {
                qualMult = qc switch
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
            return true;
        }

        public static bool IsMagicalManaEmittingArt(Thing t) => TryGetSculptureManaEmission(t, out _, out _, out _);

        public LocalAetherCellSample SampleCell(IntVec3 cell)
        {
            EnsureSolverInitialized();
            if (solver == null || !solver.InBounds(cell.x, cell.z))
                return new LocalAetherCellSample { Density = 1.0f, Permeability = 1.0f };
            return solver.SampleIndex(solver.CellToIndex(cell.x, cell.z));
        }

        /// <summary>
        /// Evaluates essence purity/type multiplier for mage mana replenishment:
        ///   - Pure Aether (no significant impurities) or Anima Grace: +50% (1.50x)
        ///   - Wild Aether: 100% baseline (1.00x)
        ///   - Necrotic Miasma: -50% (0.50x), except Necromancer/Lich/Undead who are immune (>= 1.00x)
        ///   - Void Haze: 25% of normal (0.25x) and triggers Aether Silence at >= 20% concentration.
        /// </summary>
        public static float ComputeEssenceManaRegenMultiplier(Pawn pawn, LocalAetherCellSample s, out bool triggersVoidSilence)
        {
            float necro = s.Impurity0;
            float wild = s.Impurity1;
            float anima = s.Impurity2;
            float voidHaze = s.Impurity3;

            triggersVoidSilence = voidHaze >= 0.20f;

            // 1. Void Haze overrides with 25% efficiency + Aether Silence (>= 20%)
            if (voidHaze >= 0.15f && voidHaze >= necro)
            {
                return Mathf.Lerp(1.00f, 0.25f, Mathf.Clamp01((voidHaze - 0.08f) / 0.22f));
            }

            // 2. Necrotic Miasma: -50% (0.50x) for regular mages; Necromancer & Lich are immune (1.00..1.20x)
            if (necro >= 0.15f)
            {
                if (pawn != null && (TM_Calc.IsNecromancer(pawn) || TM_Calc.IsUndead(pawn)))
                {
                    return 1.00f + Mathf.Clamp01(necro) * 0.20f;
                }
                return Mathf.Lerp(1.00f, 0.50f, Mathf.Clamp01((necro - 0.08f) / 0.22f));
            }

            // 3. Pure Aether or Anima Grace = +50% (1.50x); Wild Aether = 100% baseline (1.00x)
            float wildDominance = Mathf.Max(0f, wild - anima);
            float basePurityMult = Mathf.Lerp(1.50f, 1.00f, Mathf.Clamp01(wildDominance / 0.22f));

            // Minor trace necrotic/void (< 15%) gently tapers the +50% pure bonus toward 1.00x
            bool necroImmune = pawn != null && (TM_Calc.IsNecromancer(pawn) || TM_Calc.IsUndead(pawn));
            float traceHarm = voidHaze + (necroImmune ? 0f : necro);
            if (traceHarm > 0.03f && basePurityMult > 1.00f)
            {
                basePurityMult = Mathf.Lerp(basePurityMult, 1.00f, Mathf.Clamp01((traceHarm - 0.03f) / 0.12f));
            }

            return basePurityMult;
        }

        private float ConsumeAboveFloor(int cellIdx, float requested, float minFloorDensity)
        {
            if (requested <= 1e-6f) return 0f;
            float avail = Mathf.Max(0f, solver.ReadDensity[cellIdx] - minFloorDensity);
            if (avail <= 1e-6f) return 0f;
            return solver.ConsumeDensityImmediate(cellIdx, Mathf.Min(requested, avail));
        }

        /// <summary>
        /// Physically draws ambient aether from a cell and its permeable cardinal neighbors
        /// so living mages and moving golems sip smoothly from the surrounding air pocket.
        /// </summary>
        public float ConsumeAmbientAetherCluster(IntVec3 center, float requestedAether, float minFloorDensity = 0f)
        {
            EnsureSolverInitialized();
            if (solver == null || !solver.InBounds(center.x, center.z) || requestedAether <= 1e-6f)
                return 0f;

            if (activeStepTask != null && !activeStepTask.IsCompleted)
                activeStepTask.Wait(20);

            int centerIdx = solver.CellToIndex(center.x, center.z);
            float drawn = ConsumeAboveFloor(centerIdx, requestedAether * 0.65f, minFloorDensity);
            float rem = requestedAether - drawn;
            if (rem <= 1e-6f) return drawn;

            IntVec3[] card = GenAdj.CardinalDirections;
            int openNeighbors = 0;
            for (int d = 0; d < 4; d++)
            {
                IntVec3 nc = center + card[d];
                if (solver.InBounds(nc.x, nc.z) && solver.Permeability[solver.CellToIndex(nc.x, nc.z)] > 0.05f)
                    openNeighbors++;
            }

            if (openNeighbors > 0)
            {
                float share = rem / openNeighbors;
                for (int d = 0; d < 4; d++)
                {
                    IntVec3 nc = center + card[d];
                    if (!solver.InBounds(nc.x, nc.z)) continue;
                    int nIdx = solver.CellToIndex(nc.x, nc.z);
                    if (solver.Permeability[nIdx] <= 0.05f) continue;
                    drawn += ConsumeAboveFloor(nIdx, share, minFloorDensity);
                }
            }

            rem = requestedAether - drawn;
            if (rem > 1e-6f)
            {
                drawn += ConsumeAboveFloor(centerIdx, rem, minFloorDensity);
                rem = requestedAether - drawn;
                for (int d = 0; d < 4 && rem > 1e-6f; d++)
                {
                    IntVec3 nc = center + card[d];
                    if (!solver.InBounds(nc.x, nc.z)) continue;
                    int nIdx = solver.CellToIndex(nc.x, nc.z);
                    if (solver.Permeability[nIdx] <= 0.05f) continue;
                    float extra = ConsumeAboveFloor(nIdx, rem, minFloorDensity);
                    drawn += extra;
                    rem -= extra;
                }
            }

            return drawn;
        }

        private static float ComputePositiveDensityRegenCurve(float density)
        {
            // Starts gradually at 50% (0.20x), reaches 1.00x at 100%, and climbs to 1.75x in 225% rich surges
            if (density <= 1.00f)
                return Mathf.Lerp(0.20f, 1.00f, Mathf.Clamp01((density - 0.50f) / 0.50f));
            return Mathf.Lerp(1.00f, 1.75f, Mathf.Clamp01((density - 1.00f) / 1.25f));
        }

        /// <summary>
        /// Evaluates and applies ambient Aether mana ecology for a mage:
        ///   - If Aether Flow is disabled: returns 1.0f (classic regeneration).
        ///   - Below 50% density: drains mana (returns negative factor), UNLESS the mage has a
        ///     Pure Mana Crystal-overcharged implant, which feeds +1.50x while burning extra crystal ticks.
        ///   - At 50%+ density: physically draws mana from the surrounding air and applies essence multipliers
        ///     (Pure / Anima +50%, Wild 100%, Necrotic -50% [immune for Necro/Lich], Void 25% + Aether Silence).
        /// </summary>
        public float EvaluateOrConsumeMageRegenFactor(Pawn pawn, float requestedManaDelta, out float impurityRegenOffset)
        {
            impurityRegenOffset = 0f;
            if (pawn == null || !pawn.Spawned || pawn.Map != map) return 1f;
            var settings = ModOptions.Settings.Instance;
            if (settings != null && !settings.enableAetherFlow) return 1f;

            EnsureSolverInitialized();
            if (solver == null || !solver.InBounds(pawn.Position.x, pawn.Position.z)) return 1f;

            int idx = solver.CellToIndex(pawn.Position.x, pawn.Position.z);
            LocalAetherCellSample s = solver.SampleIndex(idx);

            // 1. Poor Mana Zone (< 50%): lose mana unless sustained by a crystal-overcharged arcane implant!
            if (s.Density < 0.50f)
            {
                bool activelyRefilling = requestedManaDelta > 0.0001f;
                if (Implants.ArcaneImplantUtility.TryConsumeOverchargedImplantForPoorMana(pawn, s.Density, activelyRefilling, out _))
                {
                    return 1.50f;
                }

                float deficit01 = Mathf.Clamp01((0.50f - s.Density) / 0.50f);
                return -Mathf.Lerp(0.15f, 1.20f, deficit01);
            }

            // 2. Replenishment Zone (50%+): draw mana from surrounding air + apply essence type rules!
            float densityMult = ComputePositiveDensityRegenCurve(s.Density);
            float essenceMult = ComputeEssenceManaRegenMultiplier(pawn, s, out bool triggersVoidSilence);

            if (triggersVoidSilence && requestedManaDelta > 0.0001f && pawn.health?.hediffSet != null)
            {
                bool showSilenceMote = !AetherTacticalCombatUtility.IsAetherMuted(pawn);
                AetherTacticalCombatUtility.ApplyAetherMute(pawn, severity: 0.35f, manaBurnFraction: 0f, showMote: showSilenceMote);
            }

            float fulfillRatio = 1f;
            if (requestedManaDelta > 0.0001f)
            {
                bool hardcore = settings != null && settings.hardcoreAetherConservation;
                float aetherPerMana = hardcore ? 24.0f : 15.0f;
                float maxIntervalDraw = hardcore ? 0.35f : 0.22f;
                float aetherCost = Mathf.Min(requestedManaDelta * densityMult * aetherPerMana, maxIntervalDraw);
                float drawn = ConsumeAmbientAetherCluster(pawn.Position, aetherCost, minFloorDensity: 0.46f);
                fulfillRatio = aetherCost > 1e-5f ? Mathf.Clamp01(drawn / aetherCost) : 1f;
            }

            return densityMult * fulfillRatio * essenceMult;
        }

        public bool PreviewMageRegenFactor(Pawn pawn, out int densityPct, out float totalMultiplier)
        {
            densityPct = 100;
            totalMultiplier = 1f;
            if (pawn == null || !pawn.Spawned || pawn.Map != map) return false;
            var settings = ModOptions.Settings.Instance;
            if (settings != null && !settings.enableAetherFlow) return false;
            EnsureSolverInitialized();
            if (solver == null || !solver.InBounds(pawn.Position.x, pawn.Position.z)) return false;

            LocalAetherCellSample s = solver.SampleIndex(solver.CellToIndex(pawn.Position.x, pawn.Position.z));
            densityPct = Mathf.RoundToInt(s.Density * 100f);

            if (s.Density < 0.50f)
            {
                if (Implants.ArcaneImplantUtility.HasOverchargedImplant(pawn))
                {
                    totalMultiplier = 1.50f;
                }
                else
                {
                    float deficit01 = Mathf.Clamp01((0.50f - s.Density) / 0.50f);
                    totalMultiplier = -Mathf.Lerp(0.15f, 1.20f, deficit01);
                }
                return true;
            }

            float densityMult = ComputePositiveDensityRegenCurve(s.Density);
            float essenceMult = ComputeEssenceManaRegenMultiplier(pawn, s, out _);
            totalMultiplier = densityMult * essenceMult;
            return true;
        }

        /// <summary>
        /// Standby Golem Workstation ambient mana collection: physically draws mana from surrounding air.
        /// </summary>
        public float ConsumeGolemStandbyAetherFactor(IntVec3 stationCell, float baseEnergyStep)
        {
            var settings = ModOptions.Settings.Instance;
            if (settings != null && !settings.enableAetherFlow) return 1f;

            EnsureSolverInitialized();
            if (solver == null || !solver.InBounds(stationCell.x, stationCell.z)) return 1f;

            LocalAetherCellSample s = solver.SampleIndex(solver.CellToIndex(stationCell.x, stationCell.z));
            if (s.Density < 0.15f) return 0f;

            float voidBonus = GetVoidCrucibleStructureBonusAt(stationCell);
            float densityMult = s.Density <= 1.00f
                ? Mathf.Lerp(0.15f, 1.00f, Mathf.Clamp01((s.Density - 0.15f) / 0.85f))
                : Mathf.Lerp(1.00f, 1.80f, Mathf.Clamp01((s.Density - 1.00f) / 1.25f));

            float aetherNeeded = Mathf.Max(0f, baseEnergyStep * densityMult * 0.015f);
            float drawn = aetherNeeded > 1e-6f ? ConsumeAmbientAetherCluster(stationCell, aetherNeeded) : 0f;
            float fulfill = aetherNeeded > 1e-6f ? Mathf.Clamp01(drawn / aetherNeeded) : 1f;
            return fulfill * (densityMult + voidBonus);
        }

        /// <summary>
        /// Active / moving Golem ambient mana siphon:
        ///   - Below 50% density: 0 energy siphoned (golem runs on internal battery).
        ///   - 50%..125% density: siphons 0%..100% of upkeep from surrounding air (extends active runtime).
        ///   - >= 125% rich mana region: siphons >= 100% (up to 145%) of upkeep from surrounding air so
        ///     the golem never loses energy and can walk/work indefinitely without returning to standby!
        /// </summary>
        public float SiphonActiveGolemAmbientEnergy(IntVec3 golemCell, float baseUpkeepEnergy, float missingEnergy)
        {
            var settings = ModOptions.Settings.Instance;
            if (settings != null && !settings.enableAetherFlow) return 0f;
            if (baseUpkeepEnergy <= 0f) return 0f;

            EnsureSolverInitialized();
            if (solver == null || !solver.InBounds(golemCell.x, golemCell.z)) return 0f;

            LocalAetherCellSample s = solver.SampleIndex(solver.CellToIndex(golemCell.x, golemCell.z));
            if (s.Density < 0.50f) return 0f;

            float siphonRatio = s.Density <= 1.25f
                ? Mathf.Lerp(0.10f, 1.00f, (s.Density - 0.50f) / 0.75f)
                : Mathf.Lerp(1.00f, 1.45f, Mathf.Clamp01((s.Density - 1.25f) / 0.75f));

            float maxUsefulEnergy = baseUpkeepEnergy + Mathf.Max(0f, missingEnergy);
            float targetSiphonEnergy = Mathf.Min(baseUpkeepEnergy * siphonRatio, maxUsefulEnergy);
            if (targetSiphonEnergy <= 1e-5f) return 0f;

            float aetherCost = targetSiphonEnergy * 0.0032f;
            float drawn = ConsumeAmbientAetherCluster(golemCell, aetherCost);
            float fulfill = aetherCost > 1e-6f ? Mathf.Clamp01(drawn / aetherCost) : 1f;
            return targetSiphonEnergy * fulfill;
        }

        public bool PreviewActiveGolemSiphonRatio(IntVec3 golemCell, out int densityPct, out float upkeepCoveragePct)
        {
            densityPct = 100;
            upkeepCoveragePct = 0f;
            var settings = ModOptions.Settings.Instance;
            if (settings != null && !settings.enableAetherFlow) return false;
            EnsureSolverInitialized();
            if (solver == null || !solver.InBounds(golemCell.x, golemCell.z)) return false;

            LocalAetherCellSample s = solver.SampleIndex(solver.CellToIndex(golemCell.x, golemCell.z));
            densityPct = Mathf.RoundToInt(s.Density * 100f);
            if (s.Density < 0.50f)
            {
                upkeepCoveragePct = 0f;
                return true;
            }
            float ratio = s.Density <= 1.25f
                ? Mathf.Lerp(0.10f, 1.00f, (s.Density - 0.50f) / 0.75f)
                : Mathf.Lerp(1.00f, 1.45f, Mathf.Clamp01((s.Density - 1.25f) / 0.75f));
            upkeepCoveragePct = ratio * 100f;
            return true;
        }

        /// <summary>
        /// Sustains Necromancer-raised undead (and refills their 50%->100% internal mana buffer)
        /// from surrounding ambient Aether before falling back to the Necromancer's personal mana pool:
        ///   - Disabled Aether Flow: returns 0f (100% classic Necromancer mana upkeep).
        ///   - >= 50% ambient density: undead actively siphon local Aether down to the 50% floor.
        ///   - < 50% depleted pocket: returns 0f so undead immediately switch to the Necromancer's mana.
        ///   - Necrotic Miasma nourishes undead with up to +40% ambient extraction efficiency.
        /// </summary>
        public bool TrySampleLocalCellDensityFast(IntVec3 cell, out float density)
        {
            density = 1.0f;
            var settings = ModOptions.Settings.Instance;
            if (settings != null && !settings.enableAetherFlow)
                return false;
            EnsureSolverInitialized();
            if (solver == null || !solver.InBounds(cell.x, cell.z))
                return false;
            density = solver.ReadDensity[solver.CellToIndex(cell.x, cell.z)];
            return true;
        }

        public static void EvaluateUndeadAetherModifiers(
            float density,
            float necroticMiasma,
            float wildSurge,
            float animaGrace,
            float baseCoverageShare,
            out float maxAetherCoverageShare,
            out float upkeepCostMultiplier)
        {
            float baseShare = ModOptions.Settings.ClampUndeadAetherCoverageShare(baseCoverageShare);
            float necrotic = Mathf.Clamp01(necroticMiasma);
            float wild = Mathf.Clamp01(wildSurge);
            float anima = Mathf.Clamp01(animaGrace);

            // Option A: normal Aether covers up to baseShare (default 50%).
            // Necrotic miasma expands Aether coverage by up to +30% (default -> 80%).
            maxAetherCoverageShare = Mathf.Clamp01(baseShare + 0.30f * necrotic);

            // Low (<50%) or high/pure (>150%) Aether, Wild Surge, and Anima Grace strain undeath.
            float costMult = 1.0f;
            if (density < 0.50f)
                costMult += 0.25f * Mathf.Clamp01((0.50f - density) / 0.50f);
            else if (density > 1.50f)
                costMult += 0.50f * Mathf.Clamp01((density - 1.50f) / 1.00f);
            costMult += 0.25f * wild;
            costMult += 0.50f * anima;
            upkeepCostMultiplier = costMult;
        }

        public bool SampleUndeadUpkeepModifiers(
            Pawn undead,
            out float density,
            out float maxAetherCoverageShare,
            out float upkeepCostMultiplier)
        {
            density = 1.0f;
            var settings = ModOptions.Settings.Instance;
            float baseShare = settings != null ? settings.undeadAetherCoverageShare : 0.50f;
            maxAetherCoverageShare = ModOptions.Settings.ClampUndeadAetherCoverageShare(baseShare);
            upkeepCostMultiplier = 1.0f;
            if (undead == null || !undead.Spawned || undead.Map != map)
                return false;
            if (settings != null && !settings.enableAetherFlow)
            {
                maxAetherCoverageShare = 0f;
                return false;
            }
            EnsureSolverInitialized();
            if (solver == null || !solver.InBounds(undead.Position.x, undead.Position.z))
                return false;
            LocalAetherCellSample s = solver.SampleIndex(solver.CellToIndex(undead.Position.x, undead.Position.z));
            density = s.Density;
            EvaluateUndeadAetherModifiers(
                s.Density,
                s.Impurity0,
                s.Impurity1,
                s.Impurity2,
                baseShare,
                out maxAetherCoverageShare,
                out upkeepCostMultiplier);
            return true;
        }

        public float ConsumeUndeadAmbientUpkeepMana(Pawn undead, float requestedMana)
        {
            if (undead == null || !undead.Spawned || undead.Map != map || requestedMana <= 1e-7f)
                return 0f;
            var settings = ModOptions.Settings.Instance;
            if (settings != null && !settings.enableAetherFlow)
                return 0f;

            EnsureSolverInitialized();
            if (solver == null || !solver.InBounds(undead.Position.x, undead.Position.z))
                return 0f;

            LocalAetherCellSample s = solver.SampleIndex(solver.CellToIndex(undead.Position.x, undead.Position.z));
            if (s.Density < HediffComp_Undead.AmbientAetherMinThreshold)
                return 0f;

            bool hardcore = settings != null && settings.hardcoreAetherConservation;
            float drainMult = settings != null
                ? ModOptions.Settings.ClampUndeadAetherDrainMultiplier(settings.undeadAetherDrainMultiplier)
                : 1.0f;
            float aetherPerMana = (hardcore ? 260.0f : 185.0f) * drainMult;
            float necroticAffinity = 1.00f + 0.40f * Mathf.Clamp01(s.Impurity0);
            float aetherNeeded = (requestedMana * aetherPerMana) / necroticAffinity;
            if (aetherNeeded <= 1e-7f)
                return requestedMana;

            float drawn = ConsumeAmbientAetherCluster(
                undead.Position,
                aetherNeeded,
                minFloorDensity: HediffComp_Undead.AmbientClusterDrawFloor);
            float fulfill = Mathf.Clamp01(drawn / aetherNeeded);
            return Mathf.Clamp(requestedMana * fulfill, 0f, requestedMana);
        }

        public bool PreviewUndeadAmbientUpkeepCoverage(Pawn undead, out int densityPct, out float coveragePct)
        {
            densityPct = 100;
            coveragePct = 0f;
            if (undead == null || !undead.Spawned || undead.Map != map) return false;
            var settings = ModOptions.Settings.Instance;
            if (settings != null && !settings.enableAetherFlow) return false;

            EnsureSolverInitialized();
            if (solver == null || !solver.InBounds(undead.Position.x, undead.Position.z)) return false;

            LocalAetherCellSample s = solver.SampleIndex(solver.CellToIndex(undead.Position.x, undead.Position.z));
            densityPct = Mathf.RoundToInt(s.Density * 100f);
            float baseShare = settings != null ? settings.undeadAetherCoverageShare : 0.50f;
            EvaluateUndeadAetherModifiers(s.Density, s.Impurity0, s.Impurity1, s.Impurity2, baseShare, out float maxShare, out _);

            UndeadInternalManaBuffer.GetFullState(undead, out float bufPct, out bool recharging, out bool ambientStarved);
            if (!recharging && bufPct > HediffComp_Undead.BufferLowTriggerPct)
            {
                coveragePct = maxShare * 100f;
                return true;
            }

            float requiredThreshold = ambientStarved
                ? HediffComp_Undead.AmbientAetherResumeThreshold
                : HediffComp_Undead.AmbientAetherMinThreshold;
            coveragePct = s.Density >= requiredThreshold ? (maxShare * 100f) : 0f;
            return true;
        }

        /// <summary>
        /// Evaluates (or physically consumes in standalone 1:1 Hardcore Depletion mode) ambient aether
        /// for magical buildings: Dormant Golem Workstations, Magic Circles, and Arcane Capacitors.
        /// </summary>
        public float EvaluateOrConsumeStructureAetherFactor(IntVec3 sampleCell, float hardcoreAetherDraw)
        {
            var settings = ModOptions.Settings.Instance;
            if (settings != null && !settings.enableAetherFlow) return 1f;

            EnsureSolverInitialized();
            if (solver == null || !solver.InBounds(sampleCell.x, sampleCell.z)) return 1f;

            int idx = solver.CellToIndex(sampleCell.x, sampleCell.z);
            LocalAetherCellSample s = solver.SampleIndex(idx);

            float voidBonus = GetVoidCrucibleStructureBonusAt(sampleCell);

            if (settings != null && settings.hardcoreAetherConservation && hardcoreAetherDraw > 1e-6f)
            {
                if (activeStepTask != null && !activeStepTask.IsCompleted)
                    activeStepTask.Wait(25);

                float drawn = solver.ConsumeDensityImmediate(idx, hardcoreAetherDraw);
                float fulfill = Mathf.Clamp01(drawn / hardcoreAetherDraw);
                float surgeMult = s.Density > 1.08f
                    ? Mathf.Lerp(1.0f, 1.65f, Mathf.Clamp01((s.Density - 1.08f) / 1.35f))
                    : 1.0f;
                return fulfill * (surgeMult + voidBonus);
            }

            if (s.Density <= 1.0f)
                return Mathf.Lerp(0.25f, 1.00f, Mathf.Clamp01(s.Density)) + voidBonus;
            return Mathf.Lerp(1.00f, 1.75f, Mathf.Clamp01((s.Density - 1.0f) / 1.25f)) + voidBonus;
        }

        public bool PreviewStructureAetherFactor(IntVec3 sampleCell, out int densityPct, out float efficiencyFactor)
        {
            densityPct = 100;
            efficiencyFactor = 1f;
            var settings = ModOptions.Settings.Instance;
            if (settings != null && !settings.enableAetherFlow) return false;

            EnsureSolverInitialized();
            if (solver == null || !solver.InBounds(sampleCell.x, sampleCell.z)) return false;

            LocalAetherCellSample s = solver.SampleIndex(solver.CellToIndex(sampleCell.x, sampleCell.z));
            densityPct = Mathf.RoundToInt(s.Density * 100f);
            float voidBonus = GetVoidCrucibleStructureBonusAt(sampleCell);
            if (settings != null && settings.hardcoreAetherConservation)
            {
                efficiencyFactor = s.Density < 0.04f
                    ? 0f
                    : (s.Density > 1.08f ? Mathf.Lerp(1.0f, 1.65f, Mathf.Clamp01((s.Density - 1.08f) / 1.35f)) : 1.0f) + voidBonus;
            }
            else
            {
                efficiencyFactor = (s.Density <= 1.0f
                    ? Mathf.Lerp(0.25f, 1.00f, Mathf.Clamp01(s.Density))
                    : Mathf.Lerp(1.00f, 1.75f, Mathf.Clamp01((s.Density - 1.0f) / 1.25f))) + voidBonus;
            }
            return true;
        }

        public float TryConsumeAetherAt(IntVec3 cell, float requestedAether)
        {
            EnsureSolverInitialized();
            if (solver == null || !solver.InBounds(cell.x, cell.z) || requestedAether <= 0f) return 0f;
            if (activeStepTask != null && !activeStepTask.IsCompleted)
                activeStepTask.Wait(15);
            return solver.ConsumeDensityImmediate(solver.CellToIndex(cell.x, cell.z), requestedAether);
        }

        public void InjectAetherAt(IntVec3 cell, float densityDelta, int impuritySlot = -1, float impurityDelta = 0f, float vxDelta = 0f, float vzDelta = 0f)
        {
            EnsureSolverInitialized();
            if (solver == null || !solver.InBounds(cell.x, cell.z)) return;
            pendingImpulses.Add(new PendingImpulse
            {
                CellIndex = solver.CellToIndex(cell.x, cell.z),
                DensityDelta = densityDelta,
                VelXDelta = vxDelta,
                VelZDelta = vzDelta,
                ImpuritySlot = impuritySlot,
                ImpurityDelta = impurityDelta
            });
        }

        /// <summary>
        /// Creates a syrupy inward mana vortex around a spellcaster (and school-specific miasma / wind ripple!)
        /// whenever a spell is cast.
        /// </summary>
        public void RecordSpellCastRipple(Pawn caster, IntVec3 targetCell, float manaCost, TMAbilityDef abilityDef)
        {
            if (caster == null || !caster.Spawned || caster.Map != map) return;
            var settings = ModOptions.Settings.Instance;
            if (settings != null && !settings.enableAetherFlow) return;

            EnsureSolverInitialized();
            if (solver == null) return;
            if (activeStepTask != null && !activeStepTask.IsCompleted)
                activeStepTask.Wait(15);
            FlushPendingTopologyUpdates();

            float strength = Mathf.Clamp(manaCost, 0.05f, 0.90f);
            IntVec3 origin = caster.Position;
            int radius = strength >= 0.45f ? 4 : 3;
            // Core suction hollows out the caster's cell + 3x3 neighbor pocket so 1 heavy or 2 normal spells
            // create a genuine tactical Aether Pocket (<25% density) requiring repositioning!
            float coreSuction = Mathf.Clamp(0.32f + strength * 0.95f, 0.34f, 0.86f);

            int impSlot = ClassifySpellImpurity(caster, abilityDef, out float impAmount);
            bool isWindPush = abilityDef != null && (abilityDef.defName.IndexOf("Wind", StringComparison.OrdinalIgnoreCase) >= 0
                || abilityDef.defName.IndexOf("Storm", StringComparison.OrdinalIgnoreCase) >= 0
                || abilityDef.defName.IndexOf("Cyclone", StringComparison.OrdinalIgnoreCase) >= 0
                || abilityDef.defName.IndexOf("Weather", StringComparison.OrdinalIgnoreCase) >= 0);

            Vector2 pushDir = Vector2.zero;
            if (isWindPush && targetCell.IsValid && targetCell != origin)
            {
                Vector2 diff = new Vector2(targetCell.x - origin.x, targetCell.z - origin.z);
                if (diff.sqrMagnitude > 0.1f) pushDir = diff.normalized * 0.28f;
            }

            for (int dz = -radius; dz <= radius; dz++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    IntVec3 c = new IntVec3(origin.x + dx, 0, origin.z + dz);
                    if (!solver.InBounds(c.x, c.z)) continue;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);
                    if (dist > radius + 0.3f) continue;

                    if (!TryTraceAetherRay(origin, c, out bool impurityBlockedByFilter))
                        continue;

                    float falloff = 1f - (dist / (radius + 0.6f));
                    int cIdx = solver.CellToIndex(c.x, c.z);

                    // Immediate tactical pocket suction on center + 3x3 neighbor ring (dist <= 1.5),
                    // plus outer feeder suction so streamlines visibly rush inward from neighboring cells!
                    float immediateDrain;
                    if (dist < 0.25f)
                        immediateDrain = coreSuction;
                    else if (dist <= 1.05f)
                        immediateDrain = coreSuction * 0.66f;
                    else if (dist <= 1.50f)
                        immediateDrain = coreSuction * 0.58f;
                    else
                        immediateDrain = strength * 0.30f * falloff;

                    solver.ConsumeDensityImmediate(cIdx, immediateDrain);

                    float ivx = 0f, ivz = 0f;
                    if (dist > 0.5f)
                    {
                        ivx = (-dx / dist) * (0.28f * strength * falloff) + pushDir.x * falloff;
                        ivz = (-dz / dist) * (0.28f * strength * falloff) + pushDir.y * falloff;
                    }
                    else if (isWindPush)
                    {
                        ivx = pushDir.x;
                        ivz = pushDir.y;
                    }

                    int cellImpSlot = impurityBlockedByFilter ? -1 : impSlot;
                    float cellImpAmt = impurityBlockedByFilter ? 0f : (impAmount * falloff);
                    InjectAetherAt(c, 0f, cellImpSlot, cellImpAmt, ivx, ivz);
                }
            }

            // Target impact ripple for combat / AoE / explosive spells
            if (targetCell.IsValid && targetCell != origin && solver.InBounds(targetCell.x, targetCell.z) && strength >= 0.15f)
            {
                int impRadius = strength >= 0.35f ? 2 : 1;
                float maxR = impRadius + 0.45f;
                for (int dz = -impRadius; dz <= impRadius; dz++)
                {
                    for (int dx = -impRadius; dx <= impRadius; dx++)
                    {
                        IntVec3 tc = new IntVec3(targetCell.x + dx, 0, targetCell.z + dz);
                        if (!solver.InBounds(tc.x, tc.z)) continue;
                        float dist = Mathf.Sqrt(dx * dx + dz * dz);
                        if (dist > maxR) continue;

                        if (!TryTraceAetherRay(targetCell, tc, out bool impFiltered))
                            continue;

                        float f = 1f - dist / (maxR + 0.25f);
                        float ovx = dist > 0.4f ? (dx / dist) * 0.20f * f : 0f;
                        float ovz = dist > 0.4f ? (dz / dist) * 0.20f * f : 0f;
                        int tImpSlot = impFiltered ? -1 : impSlot;
                        float tImpAmt = impFiltered ? 0f : (impAmount * 1.15f * f);
                        InjectAetherAt(tc, 0.08f * strength * f, tImpSlot, tImpAmt, ovx, ovz);
                    }
                }
            }

            if (ExternalSpellAtmosphereHook != null)
            {
                try
                {
                    ExternalSpellAtmosphereHook(caster, targetCell, abilityDef, strength);
                }
                catch
                {
                }
            }
        }

        public override void MapComponentTick()
        {
            var settings = ModOptions.Settings.Instance;
            if (settings != null && !settings.enableAetherFlow)
                return;

            EnsureSolverInitialized();
            if (solver == null) return;
            if (activeStepTask == null || activeStepTask.IsCompleted)
                FlushPendingTopologyUpdates();

            int now = Find.TickManager?.TicksGame ?? 0;

            if (now - lastNaturalScanTick >= EmitterScanIntervalTicks)
            {
                lastNaturalScanTick = now;
                ScanNaturalEmitters();
            }

            if (now % PawnExposureIntervalTicks == 0)
            {
                ApplyPawnAetherAndImpurityExposure();
            }

            if (now % FluidStepIntervalTicks == 0)
            {
                if (activeStepTask == null || activeStepTask.IsCompleted)
                {
                    PrepareMainThreadPreStep();
                    WorldAetherSample worldSample = EvaluateAmbientWorldSample();
                    Vector2 wind = ApplyMapConditionsAndExternalBridge(worldSample, out float boundaryDensity, out int impSlot, out float impStr);
                    if (Mathf.Abs(now - lastResonanceDriftTick) >= 180)
                    {
                        lastResonanceDriftTick = now;
                        RefreshDynamicNaturalResonance(now, wind);
                    }
                    float visc = settings != null ? settings.aetherViscosity : 1.0f;

                    activeStepTask = Task.Run(() =>
                        solver.StepSimulation(boundaryDensity, wind, impSlot, impStr, visc));
                }
            }
        }

        /// <summary>
        /// Deterministic synchronous step for headless regression tests.
        /// </summary>
        public void StepNowSynchronously(int steps = 1)
        {
            EnsureSolverInitialized();
            if (solver == null) return;
            if (activeStepTask == null || activeStepTask.IsCompleted)
                FlushPendingTopologyUpdates();
            if (activeStepTask != null && !activeStepTask.IsCompleted)
                activeStepTask.Wait(200);
            if (lastNaturalScanTick < 0)
            {
                lastNaturalScanTick = Verse.Current.Game?.tickManager?.TicksGame ?? 0;
                ScanNaturalEmitters();
            }

            float visc = ModOptions.Settings.Instance != null ? ModOptions.Settings.Instance.aetherViscosity : 1.0f;
            for (int s = 0; s < steps; s++)
            {
                PrepareMainThreadPreStep();
                WorldAetherSample ws = EvaluateAmbientWorldSample();
                Vector2 wind = ApplyMapConditionsAndExternalBridge(ws, out float bndRho, out int impSlot, out float impStr);
                int nowTick = Verse.Current.Game?.tickManager?.TicksGame ?? 0;
                if (Mathf.Abs(nowTick - lastResonanceDriftTick) >= 180)
                {
                    lastResonanceDriftTick = nowTick;
                    RefreshDynamicNaturalResonance(nowTick, wind);
                }
                solver.StepSimulation(bndRho, wind, impSlot, impStr, visc);
            }
        }

        public override void MapComponentUpdate()
        {
            bool showNow = IsOverlayEffectivelyVisible;
            if (!showNow || Find.CurrentMap != map || WorldRendererUtility_IsWorldRendered())
                return;
            if (ModOptions.Settings.Instance != null && !ModOptions.Settings.Instance.enableAetherFlow)
                return;

            EnsureSolverInitialized();
            if (solver == null) return;
            if (activeStepTask == null || activeStepTask.IsCompleted)
                FlushPendingTopologyUpdates();

            overlayDrawer ??= new AetherOverlayDrawer(map, this);
            if (lastOverlayVersion != solver.CompletedSteps || lastRenderedSubMode != OverlaySubMode)
            {
                lastOverlayVersion = solver.CompletedSteps;
                lastRenderedSubMode = OverlaySubMode;
                overlayDrawer.SetDirty();
            }
            overlayDrawer.MarkForDraw();
            overlayDrawer.Update();

            if (OverlaySubMode != AetherOverlaySubMode.PermeabilityAndDucts)
            {
                streamlineRenderer ??= new AetherStreamlineRenderer(solver.Width, solver.Height);
                streamlineRenderer.Draw(this, Find.CameraDriver.CurrentViewRect);
            }
        }

        private static bool WorldRendererUtility_IsWorldRendered()
        {
            try
            {
                return RimWorld.Planet.WorldRendererUtility.CurrentWorldRenderMode == RimWorld.Planet.WorldRenderMode.Planet;
            }
            catch
            {
                return false;
            }
        }

        private void FlushPendingTopologyUpdates()
        {
            if (solver == null) return;
            if (fullTopologyDirty)
            {
                RebuildFullTopology();
            }
            else if (dirtyCells.Count > 0)
            {
                foreach (int idx in dirtyCells)
                {
                    IntVec3 c = new IntVec3(idx % solver.Width, 0, idx / solver.Width);
                    UpdateSingleCellTopology(c, idx);
                }
                dirtyCells.Clear();
            }
        }

        private void PrepareMainThreadPreStep()
        {
            FlushPendingTopologyUpdates();

            // 1. Apply queued spell/explosion impulses
            for (int i = 0; i < pendingImpulses.Count; i++)
            {
                PendingImpulse imp = pendingImpulses[i];
                if (imp.DensityDelta != 0f) solver.AddDensityImmediate(imp.CellIndex, imp.DensityDelta);
                if (imp.VelXDelta != 0f || imp.VelZDelta != 0f) solver.AddVelocityImmediate(imp.CellIndex, imp.VelXDelta, imp.VelZDelta);
                if (imp.ImpuritySlot >= 0 && imp.ImpurityDelta != 0f) solver.AddImpurityImmediate(imp.CellIndex, imp.ImpuritySlot, imp.ImpurityDelta);
            }
            pendingImpulses.Clear();

            // 2. Magical Statuettes & Sculptures (Wood of Knowledge, Unrefined Magicyte, Arcalleum)!
            // Passive art pieces enrich depleted sanctums rapidly up to a safe aura equilibrium (142%..188% by size/quality)
            // without over-pressurizing enclosed roofed bedrooms above the 215% Arcane Overload hazard threshold.
            foreach (Thing art in magicalArtEmitters)
            {
                if (art == null || !art.Spawned || art.Destroyed || art.Map != map) continue;
                if (!TryGetSculptureManaEmission(art, out float aetherEmit, out int impSlot, out float impEmit))
                    continue;

                IntVec3 pos = art.Position;
                if (!solver.InBounds(pos.x, pos.z)) continue;
                int idx = solver.CellToIndex(pos.x, pos.z);
                float passiveCeiling = Mathf.Clamp(1.38f + aetherEmit * 0.72f, 1.42f, 1.88f);
                AddPassiveDensityUpToCeiling(solver, idx, aetherEmit, passiveCeiling);
                if (impSlot >= 0 && impEmit > 0f)
                    solver.AddImpurityImmediate(idx, impSlot, impEmit);

                // Spread gentle aura to 4 cardinal neighbors so sculptures fill a sanctum/bedroom smoothly
                foreach (IntVec3 adj in GenAdj.CardinalDirections)
                {
                    IntVec3 nc = pos + adj;
                    if (!solver.InBounds(nc.x, nc.z)) continue;
                    int nIdx = solver.CellToIndex(nc.x, nc.z);
                    AddPassiveDensityUpToCeiling(solver, nIdx, aetherEmit * 0.42f, passiveCeiling);
                    if (impSlot >= 0 && impEmit > 0f)
                        solver.AddImpurityImmediate(nIdx, impSlot, impEmit * 0.35f);
                }
            }

            // 3. Natural emitters (Anima Trees, Pomana bushes, Magicyte veins, Rotting Corpses, Void Anomalies)
            for (int i = 0; i < cachedAnimaCells.Count; i++)
            {
                IntVec3 c = cachedAnimaCells[i];
                int idx = solver.CellToIndex(c.x, c.z);
                AddPassiveDensityUpToCeiling(solver, idx, 0.085f, 1.75f);
                solver.AddImpurityImmediate(idx, TMAetherImpurityRegistry.SlotAnimaGrace, 0.065f);
            }
            for (int i = 0; i < cachedPomanaEmitters.Count; i++)
            {
                PomanaEmitter pe = cachedPomanaEmitters[i];
                float g = pe.Growth;
                if (g <= 0.01f) continue;
                int idx = solver.CellToIndex(pe.Cell.x, pe.Cell.z);
                AddPassiveDensityUpToCeiling(solver, idx, PomanaMaxAetherPerStep * g, PomanaAetherCeiling);
                solver.AddImpurityImmediate(idx, TMAetherImpurityRegistry.SlotAnimaGrace, PomanaMaxAnimaGracePerStep * g);
            }
            for (int i = 0; i < cachedMagicyteCells.Count; i++)
            {
                IntVec3 c = cachedMagicyteCells[i];
                AddPassiveDensityUpToCeiling(solver, solver.CellToIndex(c.x, c.z), 0.040f, 1.50f);
            }
            for (int i = 0; i < cachedRottingCorpseCells.Count; i++)
            {
                IntVec3 c = cachedRottingCorpseCells[i];
                solver.AddImpurityImmediate(solver.CellToIndex(c.x, c.z), TMAetherImpurityRegistry.SlotNecrotic, 0.048f);
            }
            for (int i = 0; i < cachedVoidCoreCells.Count; i++)
            {
                IntVec3 c = cachedVoidCoreCells[i];
                int idx = solver.CellToIndex(c.x, c.z);
                float curImp = solver.SampleIndex(idx).Impurity3;
                if (curImp < 0.85f)
                    solver.AddImpurityImmediate(idx, TMAetherImpurityRegistry.SlotVoidHaze, Mathf.Min(0.055f, 0.85f - curImp));
            }
            for (int i = 0; i < cachedVoidPerimeterCells.Count; i++)
            {
                IntVec3 c = cachedVoidPerimeterCells[i];
                int idx = solver.CellToIndex(c.x, c.z);
                // Respect player-built Faraday/Bioferrite Blocking Walls (Permeability <= 0.12) & Filtering Walls (FilterGrateMask != 0)
                if (solver.Permeability[idx] <= 0.12f || solver.FilterGrateMask[idx] != 0)
                    continue;
                float curImp = solver.SampleIndex(idx).Impurity3;
                if (curImp < 0.65f)
                    solver.AddImpurityImmediate(idx, TMAetherImpurityRegistry.SlotVoidHaze, Mathf.Min(0.036f, 0.65f - curImp));
            }

            // 4. Mana Crucibles (exhaust emission + special 12-1 aura), Pipe Network sync, Pumps & Reservoirs
            EnsurePipeNetworksBuilt();
            int curTick = Find.TickManager?.TicksGame ?? 0;
            foreach (CompManaCrucible crucible in manaCrucibles)
            {
                if (crucible?.parent != null && crucible.parent.Spawned && crucible.parent.Map == map)
                    crucible.TickFluidStep(this, solver, curTick);
            }
            foreach (CompAetherPump pump in aetherPumps)
            {
                if (pump?.parent != null && pump.parent.Spawned && pump.parent.Map == map)
                    pump.TickFluidStep(this, solver);
            }
            foreach (CompAetherReservoir res in aetherReservoirs)
            {
                if (res?.parent != null && res.parent.Spawned && res.parent.Map == map)
                    res.TickFluidStep(this, solver);
            }
            foreach (CompAetherFieldSuppressor supp in aetherSuppressors)
            {
                if (supp?.parent != null && supp.parent.Spawned && supp.parent.Map == map)
                    supp.TickFluidStep(this, solver);
            }
            foreach (CompAetherTrap trap in aetherTraps)
            {
                if (trap?.parent != null && trap.parent.Spawned && trap.parent.Map == map)
                    trap.TickFluidStep(this, solver);
            }
            foreach (CompAetherTurretFeed turr in aetherTurrets)
            {
                if (turr?.parent != null && turr.parent.Spawned && turr.parent.Map == map)
                    turr.TickFluidStep(this);
            }
            foreach (ColonyAtlas.CompColonyHeart heart in colonyHearts)
            {
                if (heart?.parent != null && heart.parent.Spawned && heart.parent.Map == map)
                    heart.TickFluidStep(this, solver);
            }
            foreach (CompAetherDraftBrazier brz in draftBraziers)
            {
                if (brz?.parent != null && brz.parent.Spawned && brz.parent.Map == map)
                    brz.TickFluidStep(solver);
            }
            foreach (Building_TMAetherBreeze bn in aetherBreezeNodes)
            {
                if (bn != null && bn.Spawned && !bn.Destroyed && bn.Map == map)
                    bn.TickFluidStep(solver);
            }
            foreach (CompGeomanticLeyTap tap in geomanticLeyTaps)
            {
                if (tap?.parent != null && tap.parent.Spawned && tap.parent.Map == map)
                    tap.TickFluidStep(solver);
            }
            foreach (CompAetherWindmill wm in aetherWindmills)
            {
                if (wm?.parent != null && wm.parent.Spawned && wm.parent.Map == map)
                    wm.TickFluidStep(this, solver);
            }

            // 5. Trees of Knowledge non-linear grove Aether drain & growth nourishment
            ColonyAtlas.TreeOfKnowledgeEcology.TickFluidStep(this, map, solver);

            // 6. Natural Wild Mana Crystal Blooms (1x1 high-capacity ambient stabilizers: grow > 200%, dissolve < 50%)
            WildManaBloomEcology.TickFluidStep(this, map, solver);
        }

        private static bool SafeIsVacuumMap(Map m)
        {
            if (m?.info == null || Find.World?.grid == null || !m.Tile.Valid)
                return false;
            try
            {
                return m.Biome?.inVacuum == true;
            }
            catch
            {
                return false;
            }
        }

        private static void AddPassiveDensityUpToCeiling(ViscousAetherSolver s, int idx, float amount, float ceiling)
        {
            if (s == null || amount <= 0f || (uint)idx >= (uint)s.CellCount) return;
            float cur = s.ReadDensity[idx];
            if (cur >= ceiling) return;
            s.AddDensityImmediate(idx, Mathf.Min(amount, ceiling - cur));
        }

        private WorldAetherSample EvaluateAmbientWorldSample()
        {
            var wc = WorldComponent_AetherCurrents.Current;
            if (wc != null && map != null && Find.World?.grid != null)
            {
                RimWorld.Planet.PlanetTile tile = Compatibility.TrueLevelsCompat.ResolveColonyGroundTile(map, out int relativeFloor);
                if (tile.Valid)
                {
                    WorldAetherSample sample = wc.SampleTile(tile, 0);
                    if (SafeIsVacuumMap(map) && !WorldComponent_AetherCurrents.IsOrbitTile(tile))
                        sample = WorldComponent_AetherCurrents.ApplyOrbitAttenuation(sample);
                    if (relativeFloor < 0)
                    {
                        // MultiFloors / Z-Levels: Living World subterranean floor maps are naturally sheltered from surface gales
                        sample.LocalWind2D *= 0.35f;
                    }
                    return sample;
                }
            }
            return new WorldAetherSample
            {
                BaseLeylineStrength = 0.65f,
                EffectiveDensity = SafeIsVacuumMap(map) ? 0.15f : 1.00f,
                LocalWind2D = new Vector2(0.11f, 0.06f),
                DominantImpuritySlot = -1
            };
        }

        public Vector2 EvaluateLocalWeatherModulatedWind(Vector2 baseWorldWind, int ticksGame)
        {
            if (baseWorldWind.sqrMagnitude < 1e-6f)
                baseWorldWind = new Vector2(0.11f, 0.06f);

            float saltPhase1 = ((cachedMapSalt & 0xFF) / 255f) * Mathf.PI * 2f;
            float saltPhase2 = (((cachedMapSalt >> 8) & 0xFF) / 255f) * Mathf.PI * 2f;
            float saltPhase3 = (((cachedMapSalt >> 16) & 0xFF) / 255f) * Mathf.PI * 2f;

            // 1. Diurnal thermal valley/ridge breeze (24h = 60,000 ticks)
            // 2. Multi-day synoptic barometric veer (42h = 105,000 ticks)
            // 3. Mesoscale squall/gust oscillation (4.5h = 11,250 ticks + 1.9h = 4,800 ticks)
            // Leylines preserve the prevailing regional trade-wind bearing while local wind smoothly rotates ±40°..±85°!
            float twoPi = Mathf.PI * 2f;
            float diurnalDeg = 28f * Mathf.Sin((ticksGame / 60000f) * twoPi + saltPhase1);
            float synopticDeg = 34f * Mathf.Sin((ticksGame / 105000f) * twoPi + saltPhase2);
            float mesoDeg = 20f * Mathf.Sin((ticksGame / 11250f) * twoPi + saltPhase3)
                          + 9f * Mathf.Cos((ticksGame / 4800f) * twoPi + saltPhase1 * 1.7f);

            float speedFactor = 1.0f
                + 0.22f * Mathf.Sin((ticksGame / 14000f) * twoPi + saltPhase2)
                + 0.12f * Mathf.Cos((ticksGame / 5600f) * twoPi + saltPhase3);

            // Couple directly to RimWorld's live WindManager & WeatherManager when available!
            if (map?.windManager != null)
            {
                float rwWind = Mathf.Clamp(map.windManager.WindSpeed, 0.15f, 2.15f);
                speedFactor *= Mathf.Lerp(0.68f, 1.48f, Mathf.InverseLerp(0.15f, 1.85f, rwWind));
            }

            string weatherDefName = map?.weatherManager?.curWeather?.defName;
            if (!string.IsNullOrEmpty(weatherDefName))
            {
                if (weatherDefName.IndexOf("Thunderstorm", StringComparison.OrdinalIgnoreCase) >= 0
                    || weatherDefName.IndexOf("SnowHard", StringComparison.OrdinalIgnoreCase) >= 0
                    || weatherDefName.IndexOf("Blizzard", StringComparison.OrdinalIgnoreCase) >= 0
                    || weatherDefName.IndexOf("Windy", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    speedFactor *= 1.28f;
                    mesoDeg += 24f * Mathf.Sin((ticksGame / 3200f) * twoPi + saltPhase1);
                }
                else if (weatherDefName.IndexOf("Rain", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    speedFactor *= 1.12f;
                    mesoDeg += 11f * Mathf.Cos((ticksGame / 4200f) * twoPi + saltPhase2);
                }
                else if (weatherDefName.IndexOf("Fog", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    speedFactor *= 0.78f;
                }
            }

            float angleRad = (diurnalDeg + synopticDeg + mesoDeg) * Mathf.Deg2Rad;
            float ca = Mathf.Cos(angleRad);
            float sa = Mathf.Sin(angleRad);
            Vector2 rotated = new Vector2(
                baseWorldWind.x * ca - baseWorldWind.y * sa,
                baseWorldWind.x * sa + baseWorldWind.y * ca);
            return rotated * Mathf.Clamp(speedFactor, 0.50f, 2.25f);
        }

        private Vector2 ApplyMapConditionsAndExternalBridge(
            WorldAetherSample ws,
            out float boundaryDensity,
            out int impSlot,
            out float impStr)
        {
            boundaryDensity = ws.EffectiveDensity;
            impSlot = ws.DominantImpuritySlot;
            impStr = ws.DominantImpurityStrength;
            bool isVacuum = SafeIsVacuumMap(map);
            int nowTicks = Verse.Current.Game?.tickManager?.TicksGame ?? 0;
            Vector2 wind = isVacuum ? ws.LocalWind2D : EvaluateLocalWeatherModulatedWind(ws.LocalWind2D, nowTicks);

            if (isVacuum)
                boundaryDensity = Mathf.Min(boundaryDensity, 0.15f);

            var gcm = map?.gameConditionManager;
            if (gcm != null)
            {
                if (TorannMagicDefOf.ManaSurge != null && gcm.ConditionIsActive(TorannMagicDefOf.ManaSurge))
                    boundaryDensity = Mathf.Clamp(Mathf.Max(boundaryDensity + 0.58f, 1.72f), 0.12f, 2.06f);
                if (TorannMagicDefOf.ManaDrain != null && gcm.ConditionIsActive(TorannMagicDefOf.ManaDrain))
                    boundaryDensity = Mathf.Min(boundaryDensity * 0.35f, 0.30f);

                GameConditionDef manaStormDef = DefDatabase<GameConditionDef>.GetNamedSilentFail("TM_ManaStorm");
                if (manaStormDef != null && gcm.ConditionIsActive(manaStormDef))
                {
                    boundaryDensity = Mathf.Clamp(Mathf.Max(boundaryDensity + 0.45f, 1.56f), 0.12f, 2.04f);
                    impSlot = TMAetherImpurityRegistry.SlotWildSurge;
                    impStr = Mathf.Max(impStr, 0.72f);
                    wind *= 1.65f;
                }

                GameConditionDef darkCloudsDef = DefDatabase<GameConditionDef>.GetNamedSilentFail("DarkClouds");
                if (darkCloudsDef != null && gcm.ConditionIsActive(darkCloudsDef))
                {
                    impSlot = TMAetherImpurityRegistry.SlotVoidHaze;
                    impStr = Mathf.Max(impStr, 0.55f);
                }
            }

            // Optional Atmosphere_Overhaul physical wind coupling (viscous high-inertia blend!)
            if (ExternalWindProvider != null && map != null)
            {
                try
                {
                    Vector2? aoWind = ExternalWindProvider(map, map.Center);
                    if (aoWind.HasValue)
                    {
                        // Scale physical m/s down to syrupy mana drift speed and blend gently
                        Vector2 scaledAo = Vector2.ClampMagnitude(aoWind.Value * 0.025f, 0.28f);
                        wind = Vector2.Lerp(wind, wind * 0.45f + scaledAo, 0.55f);
                    }
                }
                catch
                {
                }
            }

            return wind;
        }

        private void RebuildRegisteredThingsFromMap()
        {
            magicalArtEmitters.Clear();
            arcaneDucts.Clear();
            aetherConduits.Clear();
            aetherGrates.Clear();
            aetherPumps.Clear();
            aetherOutlets.Clear();
            aetherReservoirs.Clear();
            aetherCrystallizers.Clear();
            manaCrucibles.Clear();
            aetherSuppressors.Clear();
            aetherTraps.Clear();
            aetherTurrets.Clear();
            colonyHearts.Clear();
            astrolabesAndObservatories.Clear();
            draftBraziers.Clear();
            aetherBreezeNodes.Clear();
            geomanticLeyTaps.Clear();
            aetherWindmills.Clear();
            pipeNetworksDirty = true;

            var buildings = map?.listerBuildings?.allBuildingsColonist;
            if (buildings == null) return;
            for (int i = 0; i < buildings.Count; i++)
            {
                RegisterThing(buildings[i]);
            }
        }

        private void RebuildFullTopology()
        {
            if (solver == null || map == null) return;
            fullTopologyDirty = false;
            dirtyCells.Clear();
            int w = solver.Width;
            int h = solver.Height;
            for (int z = 0; z < h; z++)
            {
                int row = z * w;
                for (int x = 0; x < w; x++)
                {
                    UpdateSingleCellTopology(new IntVec3(x, 0, z), row + x);
                }
            }
        }

        private void UpdateSingleCellTopology(IntVec3 c, int idx)
        {
            RoofDef roof = map.roofGrid?.RoofAt(c);
            solver.RoofMask[idx] = roof == null ? (byte)0 : (roof.isThickRoof ? (byte)2 : (byte)1);

            byte hasDuct = 0;
            byte hasPipeConduit = 0;
            byte hasFilterGrate = 0;
            bool forceSealAll = false;
            float perm = 1.0f;

            List<Thing> list = map.thingGrid?.ThingsListAtFast(c);
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    Thing t = list[i];
                    if (t?.def == null) continue;
                    string dn = t.def.defName ?? string.Empty;

                    if (dn == "TM_ArcaneDuct")
                    {
                        hasDuct = 1;
                        continue;
                    }

                    if (dn == "TM_AetherConduit")
                    {
                        hasPipeConduit = 1;
                        continue;
                    }

                    if (t is Building b)
                    {
                        // 1. Conducting Wall (1:A3) & Open Aether Wells/Rotors: freely pass ambient mana & dissolved currents
                        if (dn == "TM_AetherConductingWall" || dn == "TM_GeomanticLeyTap" || dn == "TM_AetherWindmill")
                        {
                            perm = Mathf.Min(perm, 0.98f);
                            continue;
                        }

                        // 2. Blocking Faraday Wall (2:D2) & Odyssey Ship Hull Walls: 0% mana & 0% impurity permeability
                        if (dn == "TM_AetherBlockingWall" || dn == "TM_ArcaneInsulationWall" || IsOdysseyShipHullWall(b.def))
                        {
                            perm = 0f;
                            forceSealAll = true;
                            continue;
                        }

                        // 3. Filtering Honeycomb Wall (3:C2): passes normal pure mana (~90%), blocks ALL 4 impurities (FilterGrateMask=2)
                        if (dn == "TM_AetherFilteringWall")
                        {
                            perm = Mathf.Min(perm, 0.90f);
                            hasFilterGrate = 2;
                            continue;
                        }

                        var grate = b.GetComp<CompAetherGrate>();
                        if (grate != null)
                        {
                            perm = grate.IsOpen ? 0.96f : 0.00f;
                            if (grate.IsOpen && grate.FilterHarmfulImpurities && hasFilterGrate < 1)
                                hasFilterGrate = 1;
                            continue;
                        }

                        if (b is Building_Door door)
                        {
                            if (dn == "TM_AetherConductingDoor")
                            {
                                perm = Mathf.Min(perm, door.Open ? 0.98f : 0.96f);
                            }
                            else if (dn == "TM_AetherBlockingDoor")
                            {
                                if (door.Open)
                                {
                                    perm = Mathf.Min(perm, 0.94f);
                                }
                                else
                                {
                                    perm = 0f;
                                    forceSealAll = true;
                                }
                            }
                            else if (dn == "TM_AetherFilteringDoor")
                            {
                                perm = Mathf.Min(perm, door.Open ? 0.95f : 0.90f);
                                hasFilterGrate = 2;
                            }
                            else if (IsOdysseyVacBarrier(door))
                            {
                                // Odyssey VacBarrier has AlwaysOpen == true so pawns walk freely through it,
                                // while its powered ultrasonic field seals 100% of vacuum, ambient mana, and impurities!
                                if (IsVacBarrierFieldActive(door))
                                {
                                    perm = 0f;
                                    forceSealAll = true;
                                }
                                else
                                {
                                    perm = Mathf.Min(perm, 0.94f);
                                }
                            }
                            else if (IsOdysseyAirtightAirlockDoor(door.def))
                            {
                                // Odyssey AncientBlastDoor and modded airtight ship airlocks seal 100% when closed
                                if (door.Open)
                                {
                                    perm = Mathf.Min(perm, 0.94f);
                                }
                                else
                                {
                                    perm = 0f;
                                    forceSealAll = true;
                                }
                            }
                            else if (door.Open)
                            {
                                perm = Mathf.Min(perm, 0.94f);
                            }
                            else
                            {
                                perm = Mathf.Min(perm, EvaluateMaterialPermeability(b.Stuff ?? b.def, isDoor: true));
                            }
                            continue;
                        }

                        if (IsAnomalyVoidEmitterDef(dn))
                        {
                            // Indestructible multi-cell Anomaly void structures (e.g. 3x3 VoidMonolith) are porous to void aether
                            // so Void Haze seeps outward into the surrounding air unless sealed by a containment wall!
                            perm = Mathf.Min(perm, 0.68f);
                            continue;
                        }

                        if (b.def.building?.isNaturalRock == true && dn != "TM_MineableMagicyte")
                        {
                            // Solid natural rock cliffs and mountain walls block ambient aether & impurities 100%,
                            // including outer cliff faces under thin rock roof or open sky.
                            perm = 0f;
                            forceSealAll = true;
                            continue;
                        }

                        if (IsPermeableEmbrasure(b.def))
                        {
                            // Embrasures (e.g. Combat Extended CE_Embrasure, VE Extra Embrasures) have open firing slits
                            // so ambient mana & impurities stream freely through both single- and double-walled lines.
                            perm = Mathf.Min(perm, 0.82f);
                            continue;
                        }

                        if (b.def.passability == Traversability.Impassable || b.def.fillPercent >= 0.95f)
                        {
                            float matPerm = EvaluateMaterialPermeability(b.Stuff ?? b.def, isDoor: false);
                            perm = Mathf.Min(perm, matPerm);
                        }
                    }
                }
            }

            // Seal inter-band gutter rows on single-map Z-level mods (e.g. As above, So below II)
            // so ambient aether, pressure, wind, and miasmas never leak between vertical floors.
            if (Compatibility.TrueLevelsCompat.HasMapLevels(map) && Compatibility.TrueLevelsCompat.LevelOf(map, c) == int.MinValue)
            {
                forceSealAll = true;
            }

            if (forceSealAll)
            {
                perm = 0f;
                hasDuct = 0;
            }

            solver.DuctMask[idx] = hasDuct;
            solver.PipeConduitMask[idx] = hasPipeConduit;
            solver.FilterGrateMask[idx] = hasFilterGrate;
            solver.Permeability[idx] = perm;

            float terrOffset = ComputeTerrainResonanceOffset(map.terrainGrid?.TerrainAt(c));
            if (cachedTerrainResonanceOffset == null || cachedTerrainResonanceOffset.Length != solver.CellCount)
                cachedTerrainResonanceOffset = new float[solver.CellCount];
            cachedTerrainResonanceOffset[idx] = terrOffset;

            int nowTicks = Verse.Current.Game?.tickManager?.TicksGame ?? 0;
            solver.NaturalResonance[idx] = EvaluateCellNaturalResonance(c.x, c.z, terrOffset, nowTicks);
        }

        private static float ComputeTerrainResonanceOffset(TerrainDef terr)
        {
            if (terr == null) return 0f;
            if (terr.IsRiver) return 0.22f;
            if (terr.IsWater) return 0.14f;
            if (terr.fertility >= 1.25f) return 0.12f;
            if (terr.fertility > 0f && terr.fertility < 0.30f) return -0.07f;
            return 0f;
        }

        public void RefreshDynamicNaturalResonance(int ticksGame, Vector2 currentWind)
        {
            if (solver == null) return;
            if (currentWind.sqrMagnitude > 1e-5f)
            {
                Vector2 targetDir = currentWind.normalized;
                Vector2 blended = Vector2.Lerp(cachedVeinDir, targetDir, 0.24f);
                if (blended.sqrMagnitude > 1e-5f)
                    cachedVeinDir = blended.normalized;
            }

            int w = solver.Width;
            int h = solver.Height;
            float[] terrBuf = cachedTerrainResonanceOffset;
            bool hasTerr = terrBuf != null && terrBuf.Length == solver.CellCount;
            float[] resBuf = solver.NaturalResonance;

            for (int z = 0; z < h; z++)
            {
                int row = z * w;
                for (int x = 0; x < w; x++)
                {
                    int idx = row + x;
                    float terrOff = hasTerr ? terrBuf[idx] : 0f;
                    resBuf[idx] = EvaluateCellNaturalResonance(x, z, terrOff, ticksGame);
                }
            }
        }

        private float EvaluateCellNaturalResonance(int cellX, int cellZ, float terrainOffset, int ticksGame)
        {
            // Sinuous local micro-leyline streams crossing the colony map along the current drift axis,
            // slowly snaking and migrating laterally over in-game hours!
            float cx = cellX - solver.Width * 0.5f;
            float cz = cellZ - solver.Height * 0.5f;
            float along = cx * cachedVeinDir.x + cz * cachedVeinDir.y;
            float perp = cx * (-cachedVeinDir.y) + cz * cachedVeinDir.x;

            float hours = ticksGame / 2500f;
            float p1 = ((cachedMapSalt & 0xFF) / 255f) * Mathf.PI * 2f;
            float p2 = (((cachedMapSalt >> 8) & 0xFF) / 255f) * Mathf.PI * 2f;
            float dynAlongPhase1 = p1 + hours * 0.42f;
            float dynAlongPhase2 = p2 - hours * 0.27f;
            float dynLateralDrift = p2 + hours * 0.22f + Mathf.Sin(hours * 0.31f + p1) * 0.65f;

            float meander = 9.5f * Mathf.Sin(along * 0.055f + dynAlongPhase1)
                          + 4.8f * Mathf.Cos(along * 0.115f + dynAlongPhase2);

            // Primary & secondary micro-leyline channels + subtle hollows between veins
            float streamBand = Mathf.Sin((perp + meander) * 0.125f + dynLateralDrift);
            float ridge = streamBand > 0f
                ? streamBand * streamBand * 0.36f          // +0..+36% glowing micro-leyline river
                : -(-streamBand) * 0.20f;                  // -0..-20% calmer trough between rivers
            float crossEddy = 0.08f * Mathf.Sin(cellX * 0.09f - cellZ * 0.08f + p1 + hours * 0.35f);
            float res = 1.00f + ridge + crossEddy + terrainOffset;

            return Mathf.Clamp(res, 0.62f, 1.52f);
        }

        public static bool IsAnomalyVoidEmitterDef(string defName)
        {
            if (string.IsNullOrEmpty(defName)) return false;
            return defName == "VoidMonolith"
                || defName == "PitGate"
                || defName == "FleshmassHeart"
                || defName == "VoidStructure"
                || defName == "VoidNode"
                || defName == "WarpedObelisk_Mutator"
                || defName == "WarpedObelisk_Duplicator"
                || defName == "WarpedObelisk_Abductor"
                || defName == "WarpedObelisk_Labyrinth"
                || defName == "TM_InfernalRift";
        }

        /// <summary>
        /// Returns true for Odyssey ship hull walls (GravshipHull, RWoM's TM_BreachSealWall,
        /// orbital fortified hull walls, and modded airtight ship walls), which act as 0%
        /// mana-impermeable barriers regardless of their metallic stuff material.
        /// </summary>
        public static bool IsOdysseyShipHullWall(ThingDef def)
        {
            if (def == null) return false;
            string dn = def.defName ?? string.Empty;
            if (dn == "TM_AetherConductingWall" || dn == "TM_AetherFilteringWall")
                return false;

            if (dn == "GravshipHull"
                || dn == "TM_BreachSealWall"
                || dn == "AncientFortifiedWall"
                || dn == "OrbitalAncientFortifiedWall")
            {
                return true;
            }

            // Catch modded Odyssey ship hull walls (explicitly airtight walls, excluding ordinary vanilla
            // walls which use isStuffableAirtight instead of isAirtight, natural rock, doors, and over-wall vents).
            var bp = def.building;
            if (bp != null
                && bp.isWall
                && bp.isAirtight
                && !bp.isNaturalRock
                && !bp.canPlaceOverWall
                && (def.thingClass == null || !typeof(Building_Door).IsAssignableFrom(def.thingClass)))
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// Returns true for Odyssey ultrasonic vacuum barriers / airlocks (VacBarrier / Building_VacBarrier),
        /// which keep door.Open == true for free pawn passage while sealing air and mana when powered.
        /// </summary>
        public static bool IsOdysseyVacBarrier(Building_Door door)
        {
            if (door == null) return false;
            if (door is Building_VacBarrier) return true;
            return IsOdysseyVacBarrierDef(door.def);
        }

        public static bool IsOdysseyVacBarrierDef(ThingDef def)
        {
            if (def == null) return false;
            string dn = def.defName ?? string.Empty;
            if (dn == "VacBarrier") return true;
            return def.thingClass != null && typeof(Building_VacBarrier).IsAssignableFrom(def.thingClass);
        }

        public static bool IsVacBarrierFieldActive(Building_Door door)
        {
            if (door == null || door.IsBrokenDown() || !FlickUtility.WantsToBeOn(door))
                return false;
            var pwr = door.GetComp<CompPowerTrader>();
            return pwr == null || pwr.PowerOn;
        }

        /// <summary>
        /// Returns true for Odyssey mechanical airtight blast/airlock doors (AncientBlastDoor and modded
        /// airtight ship airlock doors with building.isAirtight == true; excludes vanilla Door/Autodoor
        /// which use isStuffableAirtight instead of isAirtight).
        /// </summary>
        public static bool IsOdysseyAirtightAirlockDoor(ThingDef def)
        {
            if (def == null || IsOdysseyVacBarrierDef(def)) return false;
            string dn = def.defName ?? string.Empty;
            if (dn == "TM_AetherConductingDoor" || dn == "TM_AetherFilteringDoor") return false;
            if (dn == "AncientBlastDoor") return true;

            var bp = def.building;
            return bp != null
                && bp.isAirtight
                && def.thingClass != null
                && typeof(Building_Door).IsAssignableFrom(def.thingClass);
        }

        public static bool IsPermeableEmbrasure(ThingDef def)
        {
            if (def == null || def.building == null) return false;
            if (def.building.isNaturalRock || def.building.isAirtight || IsOdysseyShipHullWall(def)) return false;

            string dn = def.defName ?? string.Empty;
            string label = def.label ?? string.Empty;
            if (dn.IndexOf("Embrasure", StringComparison.OrdinalIgnoreCase) >= 0
                || label.IndexOf("embrasure", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            // Honor modded firing-slit walls (including Combat Extended, MO, and VE embrasures)
            // that are impassable, non-airtight, partial-fill, and roof-supporting.
            return def.passability == Traversability.Impassable
                && def.Fillage != FillCategory.Full
                && def.fillPercent > 0.20f
                && def.fillPercent < 0.95f
                && def.holdsRoof
                && (def.disableImpassableShotOverConfigError
                    || (def.graphicData?.linkFlags.HasFlag(LinkFlags.Wall) == true));
        }

        public static float EvaluateMaterialPermeability(ThingDef stuffOrDef, bool isDoor)
        {
            if (stuffOrDef == null) return isDoor ? 0.08f : 0.04f;
            if (!isDoor && IsOdysseyShipHullWall(stuffOrDef)) return 0.00f;
            string n = stuffOrDef.defName ?? string.Empty;
            if (!isDoor && stuffOrDef.building?.isNaturalRock == true && n != "TM_MineableMagicyte")
                return 0.00f;

            // 100% Anti-magic shielding materials
            if (n == "Plasteel" || n == "Uranium" || n == "TM_ArcaneInsulationWall" || n == "Bioferrite" || n == "VoidmetalWall")
                return 0.00f;

            // Superconducting magical materials (including Magicyte veins & Jewelry gem materials with jadeSpellSuccess)!
            if (n == "RawMagicyte" || n == "TM_MineableMagicyte" || n == "TM_Arcalleum"
                || n == "TM_KnowledgeWood" || n == "TM_Manaweave" || n == "Jade"
                || stuffOrDef.GetModExtension<TM_CircleMaterialExtension>()?.jadeSpellSuccess == true)
                return isDoor ? 0.85f : 0.72f;

            var cats = stuffOrDef.stuffProps?.categories;
            if (cats != null)
            {
                if (cats.Contains(StuffCategoryDefOf.Woody) || cats.Contains(StuffCategoryDefOf.Fabric) || cats.Contains(StuffCategoryDefOf.Leathery))
                    return isDoor ? 0.30f : 0.24f;
                if (cats.Contains(StuffCategoryDefOf.Metallic))
                    return isDoor ? 0.05f : 0.03f;
                if (cats.Contains(StuffCategoryDefOf.Stony))
                    return isDoor ? 0.06f : 0.035f;
            }

            return isDoor ? 0.06f : 0.03f;
        }

        private static readonly string[] AnomalyVoidEmitterDefNames =
        {
            "VoidMonolith",
            "PitGate",
            "FleshmassHeart",
            "VoidStructure",
            "VoidNode",
            "WarpedObelisk_Mutator",
            "WarpedObelisk_Duplicator",
            "WarpedObelisk_Abductor",
            "WarpedObelisk_Labyrinth",
            "TM_InfernalRift"
        };

        private void ScanNaturalEmitters()
        {
            cachedAnimaCells.Clear();
            cachedPomanaEmitters.Clear();
            cachedMagicyteCells.Clear();
            cachedRottingCorpseCells.Clear();
            cachedVoidCoreCells.Clear();
            cachedVoidPerimeterCells.Clear();
            if (map?.listerThings == null || solver == null) return;

            // Anima Trees (unique map-wide emitters)
            ThingDef animaTreeDef = DefDatabase<ThingDef>.GetNamedSilentFail("Plant_TreeAnima");
            if (animaTreeDef != null)
            {
                var trees = map.listerThings.ThingsOfDef(animaTreeDef);
                for (int i = 0; i < trees.Count; i++)
                {
                    if (trees[i].Spawned && solver.InBounds(trees[i].Position.x, trees[i].Position.z))
                        cachedAnimaCells.Add(trees[i].Position);
                }
            }

            // Pomana bushes (farmable; modest growth-scaled emission so fields cannot replace Anima Trees)
            ThingDef pomanaDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_Plant_Pomanasyrrium");
            if (pomanaDef != null)
            {
                var bushes = map.listerThings.ThingsOfDef(pomanaDef);
                for (int i = 0; i < bushes.Count; i++)
                {
                    if (bushes[i].Spawned && solver.InBounds(bushes[i].Position.x, bushes[i].Position.z))
                    {
                        float growth = bushes[i] is Plant p ? Mathf.Clamp01(p.Growth) : 1f;
                        cachedPomanaEmitters.Add(new PomanaEmitter { Cell = bushes[i].Position, Growth = growth });
                    }
                }
            }

            // Magicyte ore veins
            ThingDef magOre = DefDatabase<ThingDef>.GetNamedSilentFail("TM_MineableMagicyte");
            if (magOre != null)
            {
                var ores = map.listerThings.ThingsOfDef(magOre);
                for (int i = 0; i < ores.Count; i++)
                {
                    if (ores[i].Spawned && solver.InBounds(ores[i].Position.x, ores[i].Position.z))
                        cachedMagicyteCells.Add(ores[i].Position);
                }
            }

            // Rotting corpses -> Necrotic Miasma
            var corpses = map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse);
            for (int i = 0; i < corpses.Count; i++)
            {
                if (corpses[i] is Corpse corpse && corpse.Spawned && corpse.GetRotStage() != RotStage.Fresh
                    && solver.InBounds(corpse.Position.x, corpse.Position.z))
                {
                    cachedRottingCorpseCells.Add(corpse.Position);
                }
            }

            // Anomaly Void structures (e.g. 3x3 VoidMonolith) & Demon portals -> Void Haze across occupied footprint + surrounding air!
            HashSet<int> seenCore = null;
            HashSet<int> seenPerim = null;
            for (int d = 0; d < AnomalyVoidEmitterDefNames.Length; d++)
            {
                ThingDef vd = DefDatabase<ThingDef>.GetNamedSilentFail(AnomalyVoidEmitterDefNames[d]);
                if (vd == null) continue;
                var vlist = map.listerThings.ThingsOfDef(vd);
                if (vlist == null || vlist.Count == 0) continue;

                seenCore ??= new HashSet<int>();
                seenPerim ??= new HashSet<int>();
                for (int i = 0; i < vlist.Count; i++)
                {
                    Thing v = vlist[i];
                    if (v == null || !v.Spawned) continue;

                    CellRect rect = v.OccupiedRect();
                    for (int z = rect.minZ; z <= rect.maxZ; z++)
                    {
                        for (int x = rect.minX; x <= rect.maxX; x++)
                        {
                            if (!solver.InBounds(x, z)) continue;
                            int idx = solver.CellToIndex(x, z);
                            if (seenCore.Add(idx))
                                cachedVoidCoreCells.Add(new IntVec3(x, 0, z));
                        }
                    }

                    CellRect expanded = rect.ExpandedBy(1);
                    for (int z = expanded.minZ; z <= expanded.maxZ; z++)
                    {
                        for (int x = expanded.minX; x <= expanded.maxX; x++)
                        {
                            if (rect.Contains(new IntVec3(x, 0, z)) || !solver.InBounds(x, z)) continue;
                            int idx = solver.CellToIndex(x, z);
                            if (seenPerim.Add(idx))
                                cachedVoidPerimeterCells.Add(new IntVec3(x, 0, z));
                        }
                    }
                }
            }
        }

        private bool exposureHediffsCached;
        private HediffDef cachedOverloadHd;
        private HediffDef cachedVacuumSilenceHd;
        private HediffDef cachedAntimagicClarityHd;
        private HediffDef cachedNecroChillHd;
        private HediffDef cachedAnimaGraceHd;
        private HediffDef cachedVoidDreadHd;

        private void ApplyPawnAetherAndImpurityExposure()
        {
            var pawns = map?.mapPawns?.AllPawnsSpawned;
            if (pawns == null || solver == null) return;

            if (!exposureHediffsCached)
            {
                cachedOverloadHd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AetherOverloadHD");
                cachedVacuumSilenceHd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AetherSilenceHD");
                cachedAntimagicClarityHd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AntimagicClarityHD");
                cachedNecroChillHd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AetherNecroticChillHD");
                cachedAnimaGraceHd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AetherAnimaGraceHD");
                cachedVoidDreadHd = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AetherVoidDreadHD");
                exposureHediffsCached = true;
            }
            HediffDef overloadHd = cachedOverloadHd;
            HediffDef vacuumSilenceHd = cachedVacuumSilenceHd;
            HediffDef antimagicClarityHd = cachedAntimagicClarityHd;
            HediffDef necroChillHd = cachedNecroChillHd;
            HediffDef animaGraceHd = cachedAnimaGraceHd;
            HediffDef voidDreadHd = cachedVoidDreadHd;

            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || !p.Spawned || p.health?.hediffSet == null) continue;
                if (!p.RaceProps.Humanlike && !TM_Calc.IsUndead(p)) continue;
                if (!solver.InBounds(p.Position.x, p.Position.z)) continue;

                LocalAetherCellSample s = solver.SampleIndex(solver.CellToIndex(p.Position.x, p.Position.z));
                bool isUndead = TM_Calc.IsUndead(p);

                Faction playerFac = Verse.Current.Game?.World != null ? Find.FactionManager?.OfPlayer : null;
                if ((playerFac != null && (p.Faction == playerFac || p.HostFaction == playerFac)) || isUndead)
                {
                    AmbientAetherInfluenceUtility.EnsureOnPawn(p);
                }

                // Fast-skip completely neutral air (no vacuum, overload, or active impurity) unless the
                // pawn already carries an overload hediff that Runic Modulation can decay.
                bool neutralAir = s.Density >= 0.20f && s.Density <= 2.15f
                    && (isUndead ? s.Impurity0 < 0.05f : s.Impurity0 < 0.20f)
                    && s.Impurity1 <= 0.25f && s.Impurity2 < 0.18f && s.Impurity3 < 0.22f;
                if (neutralAir && (isUndead || overloadHd == null || !p.health.hediffSet.HasHediff(overloadHd)))
                {
                    continue;
                }

                bool isNonGiftedOrdinaryPawn = !isUndead && AetherTacticalCombatUtility.IsNonGiftedPawn(p);

                // 1. Anti-Magic Vacuum (< 20% density):
                //    - Grants Aether Silence relief to Mana Allergy pawns!
                //    - Grants "Antimagic Clarity" (+accuracy, +speed, -40% incoming magic damage, miasma immunity) to non-gifted ordinary pawns!
                if (!isUndead && s.Density < 0.20f)
                {
                    if (vacuumSilenceHd != null && s.Density < 0.18f && ManaAllergy.HasManaAllergy(p))
                    {
                        HealthUtility.AdjustSeverity(p, vacuumSilenceHd, 0.25f);
                    }
                    if (isNonGiftedOrdinaryPawn && antimagicClarityHd != null)
                    {
                        HealthUtility.AdjustSeverity(p, antimagicClarityHd, 0.38f);
                        if (necroChillHd != null)
                        {
                            Hediff hNec = p.health.hediffSet.GetFirstHediffOfDef(necroChillHd);
                            if (hNec != null) hNec.Severity = Mathf.Max(0f, hNec.Severity - 0.15f);
                        }
                        if (voidDreadHd != null)
                        {
                            Hediff hVoid = p.health.hediffSet.GetFirstHediffOfDef(voidDreadHd);
                            if (hVoid != null) hVoid.Severity = Mathf.Max(0f, hVoid.Severity - 0.15f);
                        }
                    }
                }

                bool hasClarityImmunity = isNonGiftedOrdinaryPawn && antimagicClarityHd != null && p.health.hediffSet.HasHediff(antimagicClarityHd);
                bool hasAnimaBelt = AetherTacticalCombatUtility.HasAnimaBeltProtection(p);

                // 2. Extreme Aether Overload (> 215% density, raised by Golemancer Runic Modulation) or Wild Surge (> 25%)
                Implants.RunicAetherModulation.Evaluate(p, out float runicDensityBonus, out float runicOverloadMitigation);
                float safeOverloadThreshold = 2.15f + runicDensityBonus;
                float wildOverloadTerm = (!hasAnimaBelt && !hasClarityImmunity && s.Impurity1 > 0.25f)
                    ? Mathf.Max(0f, s.Impurity1 - 0.20f) * 0.08f
                    : 0f;
                float pressureOverloadTerm = s.Density > safeOverloadThreshold
                    ? Mathf.Max(0f, s.Density - safeOverloadThreshold) * 0.05f
                    : 0f;
                if (!isUndead && overloadHd != null)
                {
                    if (pressureOverloadTerm > 0f || wildOverloadTerm > 0f)
                    {
                        float sev = (pressureOverloadTerm + wildOverloadTerm) * (1f - runicOverloadMitigation);
                        if (sev > 0.001f)
                            HealthUtility.AdjustSeverity(p, overloadHd, sev);
                    }
                    else if (runicOverloadMitigation > 0f)
                    {
                        Hediff existingOverload = p.health.hediffSet.GetFirstHediffOfDef(overloadHd);
                        if (existingOverload != null)
                            existingOverload.Severity = Mathf.Max(0f, existingOverload.Severity - 0.03f * runicOverloadMitigation);
                    }
                }

                // 3. Necrotic Miasma (Channel 0): heals Undead wounds right from 5%, chills living non-Necromancers above 20%!
                if (isUndead && s.Impurity0 >= 0.05f)
                {
                    Hediff_Injury inj = null;
                    var hediffs = p.health.hediffSet.hediffs;
                    for (int h = 0; h < hediffs.Count; h++)
                    {
                        if (hediffs[h] is Hediff_Injury hi && !hi.IsPermanent()) { inj = hi; break; }
                    }
                    float healAmt = s.Impurity0 < 0.20f ? (s.Impurity0 * 3.5f) : (0.65f + s.Impurity0 * 1.2f);
                    inj?.Heal(healAmt);
                }
                else if (!isUndead && s.Impurity0 >= 0.20f)
                {
                    if (!hasClarityImmunity && necroChillHd != null && !TM_Calc.IsNecromancer(p) && !AetherTacticalCombatUtility.HasAnimaBeltProtection(p))
                    {
                        HealthUtility.AdjustSeverity(p, necroChillHd, s.Impurity0 * 0.045f);
                    }
                }

                // 4. Anima Grace (Channel 2): gentle natural healing & calm on living pawns
                if (!isUndead && animaGraceHd != null && s.Impurity2 >= 0.18f)
                {
                    HealthUtility.AdjustSeverity(p, animaGraceHd, s.Impurity2 * 0.06f);
                }

                // 5. Void Haze (Channel 3): empowers dark casters, unsettles ordinary minds (unless protected by Antimagic Clarity or Anima Belt)
                if (!isUndead && !hasClarityImmunity && voidDreadHd != null && s.Impurity3 >= 0.22f && !IsDarkDisciplineCaster(p) && !AetherTacticalCombatUtility.HasAnimaBeltProtection(p))
                {
                    HealthUtility.AdjustSeverity(p, voidDreadHd, s.Impurity3 * 0.045f);
                }
            }
        }

        public static bool IsDarkDisciplineCaster(Pawn p)
        {
            if (p?.story?.traits == null) return false;
            return p.story.traits.HasTrait(TorannMagicDefOf.Warlock)
                || p.story.traits.HasTrait(TorannMagicDefOf.Succubus)
                || p.story.traits.HasTrait(TorannMagicDefOf.BloodMage)
                || p.story.traits.HasTrait(TorannMagicDefOf.ChaosMage)
                || p.story.traits.HasTrait(TorannMagicDefOf.DeathKnight)
                || p.story.traits.allTraits.Any(tr => tr?.def?.defName == "TM_Shadow")
                || TM_Calc.IsNecromancer(p);
        }

        /// <summary>
        /// Traces a short 2D grid ray (radius <= 4) from origin to target so spell-cast suction &amp; miasma ripples
        /// never leak through 0% Blocking Walls, and Filter Walls strip impurities along the ray.
        /// </summary>
        private bool TryTraceAetherRay(IntVec3 from, IntVec3 to, out bool impurityBlockedByFilter)
        {
            impurityBlockedByFilter = false;
            if (solver == null) return false;
            if (from == to)
            {
                int selfIdx = solver.CellToIndex(from.x, from.z);
                return solver.Permeability[selfIdx] > 0.02f || solver.DuctMask[selfIdx] != 0;
            }

            int x0 = from.x, z0 = from.z;
            int x1 = to.x, z1 = to.z;
            int dx = Mathf.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
            int dz = -Mathf.Abs(z1 - z0), sz = z0 < z1 ? 1 : -1;
            int err = dx + dz;

            while (true)
            {
                if (!solver.InBounds(x0, z0)) return false;
                if (x0 != from.x || z0 != from.z)
                {
                    int idx = solver.CellToIndex(x0, z0);
                    if (solver.Permeability[idx] <= 0.02f && solver.DuctMask[idx] == 0)
                        return false;
                    byte fg = solver.FilterGrateMask[idx];
                    if (fg == 2)
                        impurityBlockedByFilter = true;
                }
                if (x0 == x1 && z0 == z1) break;
                int e2 = 2 * err;
                bool stepX = e2 >= dz;
                bool stepZ = e2 <= dx;
                if (stepX && stepZ)
                {
                    // Prevent diagonal ray from squeezing across a sealed 0% wall corner
                    bool openX = solver.InBounds(x0 + sx, z0) && (solver.Permeability[solver.CellToIndex(x0 + sx, z0)] > 0.02f || solver.DuctMask[solver.CellToIndex(x0 + sx, z0)] != 0);
                    bool openZ = solver.InBounds(x0, z0 + sz) && (solver.Permeability[solver.CellToIndex(x0, z0 + sz)] > 0.02f || solver.DuctMask[solver.CellToIndex(x0, z0 + sz)] != 0);
                    if (!openX && !openZ)
                        return false;
                }
                if (stepX) { err += dz; x0 += sx; }
                if (stepZ) { err += dx; z0 += sz; }
            }
            return true;
        }

        private static int ClassifySpellImpurity(Pawn caster, TMAbilityDef def, out float amount)
        {
            amount = 0f;
            if (def == null) return -1;
            string n = def.defName ?? string.Empty;

            if (n.IndexOf("Corpse", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Death", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Undead", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Atrophy", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Lich", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Torment", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Grave", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                amount = 0.24f;
                return TMAetherImpurityRegistry.SlotNecrotic;
            }
            if (n.IndexOf("Heal", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Fertile", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Regen", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Purify", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Soothe", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Bloom", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                amount = 0.20f;
                return TMAetherImpurityRegistry.SlotAnimaGrace;
            }
            if (n.IndexOf("Blood", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Shadow", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Demon", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Scorn", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Nightshade", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                amount = 0.20f;
                return TMAetherImpurityRegistry.SlotVoidHaze;
            }
            if (def.manaCost >= 0.12f)
            {
                // Proportional Wild Aether turbulence: negligible (3-5%) for a lone bolt,
                // but builds up into vivid crackling Wild Aether (>30%) under mass battle spellcasting!
                amount = Mathf.Clamp(def.manaCost * 0.28f, 0.03f, 0.20f);
                return TMAetherImpurityRegistry.SlotWildSurge;
            }
            return -1;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            if (Scribe.mode == LoadSaveMode.Saving && solver != null)
            {
                if (activeStepTask != null && !activeStepTask.IsCompleted)
                    activeStepTask.Wait(100);
                savedQuantizedDensity = solver.ExportQuantizedDensityBytes(stride: 2);
            }
            DataExposeUtility.LookByteArray(ref savedQuantizedDensity, "TM_aetherDensityGridQ2");
            Scribe_Values.Look(ref migratedSovereignImplantStockpiles, "TM_migratedSovereignImplantStockpiles", false);
        }
    }
}
