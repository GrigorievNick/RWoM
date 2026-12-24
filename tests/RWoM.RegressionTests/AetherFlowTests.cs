using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using RimWorld;
using RimWorld.Planet;
using TorannMagic;
using TorannMagic.AetherFlow;
using TorannMagic.ModOptions;
using TorannMagic.TMDefs;
using UnityEngine;
using Verse;
using static RWoM.RegressionTests.GrimoireProgressionTests;

namespace RWoM.RegressionTests;

internal static class AetherFlowTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("AetherFlow.XmlDefsTexturesPatchesAndMagicyteSculptureStuffProps", XmlDefsTexturesPatchesAndMagicyteSculptureStuffProps);
        yield return new("AetherFlow.PlanetaryLeylinesDeterminismFrontAdvectionForecastAndScribe", PlanetaryLeylinesDeterminismFrontAdvectionForecastAndScribe);
        yield return new("AetherFlow.Viscous1To1SolverWallsDuctsFilterGratesAndAnimaNecroticAnnihilation", Viscous1To1SolverWallsDuctsFilterGratesAndAnimaNecroticAnnihilation);
        yield return new("AetherFlow.DefaultTacticalScalingVsHardcore1To1DepletionAndSettingsScribe", DefaultTacticalScalingVsHardcore1To1DepletionAndSettingsScribe);
        yield return new("AetherFlow.MagicalSculpturesManaWoodMagicyteArcalleumAndEngineeringPumpsReservoirs", MagicalSculpturesManaWoodMagicyteArcalleumAndEngineeringPumpsReservoirs);
        yield return new("AetherFlow.WindwardCrestLeewardWakeMicroLeylinesAndStructureCoupling", WindwardCrestLeewardWakeMicroLeylinesAndStructureCoupling);
        yield return new("AetherFlow.VanillaWalls1x1ConductingBlockingFilteringAnd8LanguageParity", VanillaWalls1x1ConductingBlockingFilteringAnd8LanguageParity);
        yield return new("AetherFlow.SelectivePumpConduitNetworkOutletReservoirCrystallizerAndScribe", SelectivePumpConduitNetworkOutletReservoirCrystallizerAndScribe);
        yield return new("AetherFlow.ManaCrucibleSpeedBonusNonStackingExhaustAltCrystalsSafeEjectAndMortarShells", ManaCrucibleSpeedBonusNonStackingExhaustAltCrystalsSafeEjectAndMortarShells);
        yield return new("AetherFlow.MassSpellcastingSquadVortexInflowWallOcclusionAndHardcoreRoomDepletion", MassSpellcastingSquadVortexInflowWallOcclusionAndHardcoreRoomDepletion);
        yield return new("AetherFlow.TacticalPocketDepletionStarvationAndAiMageReposition", TacticalPocketDepletionStarvationAndAiMageReposition);
        yield return new("AetherFlow.CombatCooldownScalingAndNonCombatPreservation", CombatCooldownScalingAndNonCombatPreservation);
        yield return new("AetherFlow.NonLethalSilenceGrenadesModularBeltClarityTurretAndAiTargeting", NonLethalSilenceGrenadesModularBeltClarityTurretAndAiTargeting);
        yield return new("AetherFlow.AllTorannMagicAttributeHarmonyPatchesApplyCleanlyIncludingManaCrucibleEjectFuel", AllTorannMagicAttributeHarmonyPatchesApplyCleanlyIncludingManaCrucibleEjectFuel);
        yield return new("AetherFlow.ColorblindPaletteMonotonicLuminanceOkabeItoScribeAnd8LanguageParity", ColorblindPaletteMonotonicLuminanceOkabeItoScribeAnd8LanguageParity);
        yield return new("AetherFlow.PumpOutletCrucibleThresholdAutomationHysteresisStandbyPowerAndEcoMode", PumpOutletCrucibleThresholdAutomationHysteresisStandbyPowerAndEcoMode);
        yield return new("AetherFlow.GrimoireAdvanceAutoLevelPlannerZeroSpQueueFifoSavingScribeAndRespec", GrimoireAdvanceAutoLevelPlannerZeroSpQueueFifoSavingScribeAndRespec);
        yield return new("AetherFlow.PartialPlanetCoverageFrontsStayOnPlayableMapAndMigrateLegacySaves", PartialPlanetCoverageFrontsStayOnPlayableMapAndMigrateLegacySaves);
        yield return new("AetherFlow.AmbientAetherHediffLiveReadoutStatEffectsAnd8LanguageParity", AmbientAetherHediffLiveReadoutStatEffectsAnd8LanguageParity);
        yield return new("AetherFlow.DynamicGlobalAndLocalWindEvolutionAndVoidMonolithSeepage", DynamicGlobalAndLocalWindEvolutionAndVoidMonolithSeepage);
        yield return new("AetherFlow.AmbientManaDrain50ThresholdAirDrawCrystalImplantGolemSiphonDeathNecroAndEssenceMultipliers", AmbientManaDrain50ThresholdAirDrawCrystalImplantGolemSiphonDeathNecroAndEssenceMultipliers);
        yield return new("AetherFlow.WildManaBloomHighCapacityGrowthImpurityCrustLayeredReverseDissolutionLossyHarvestAnd20Sprites", WildManaBloomHighCapacityGrowthImpurityCrustLayeredReverseDissolutionLossyHarvestAnd20Sprites);
        yield return new("AetherFlow.WildManaBloomSettingsCapSpacingAndLocalization", WildManaBloomSettingsCapSpacingAndLocalization);
        yield return new("AetherFlow.PassiveWindCatcherFunnelCompresses100PercentWindAbove200WhileFlatWallAndOpenPlainStaySafe", PassiveWindCatcherFunnelCompresses100PercentWindAbove200WhileFlatWallAndOpenPlainStaySafe);
        yield return new("AetherFlow.UniversalSourceUIReadoutsInspectAndSpecialDisplayStatsAcrossAllEmitters", UniversalSourceUIReadoutsInspectAndSpecialDisplayStatsAcrossAllEmitters);
        yield return new("AetherFlow.MedievalMountainCirculationWeathervaneDraftBrazierBreezeCantripLeyTapAndCarouselWindmill", MedievalMountainCirculationWeathervaneDraftBrazierBreezeCantripLeyTapAndCarouselWindmill);
        yield return new("AetherFlow.AetherTrapAndCrystallizer5xCost", AetherTrapAndCrystallizer5xCost);
        yield return new("AetherFlow.ExternalPipeConsumerAndToggleRegistration", ExternalPipeConsumerAndToggleRegistration);
        yield return new("AetherFlow.ParacyteAcceleratorTiersReservoir1500AndPumpRadius", ParacyteAcceleratorTiersReservoir1500AndPumpRadius);
    }

    private sealed class AetherSandbox : IDisposable
    {
        private readonly Game? previousGame = Current.Game;
        private readonly bool prevEnable;
        private readonly bool prevHardcore;
        private readonly float prevViscosity;
        private readonly Func<Map, IntVec3, Vector2?>? prevWindHook = MapComponent_AetherFlow.ExternalWindProvider;
        private readonly Action<Pawn, IntVec3, TMAbilityDef, float>? prevSpellHook = MapComponent_AetherFlow.ExternalSpellAtmosphereHook;

        public readonly Game Game;
        public readonly World World;
        public readonly Map Map;
        public readonly MapComponent_AetherFlow Flow;

        public AetherSandbox(int mapWidth = 20, int mapHeight = 20)
        {
            Settings.Instance ??= new Settings();
            prevEnable = Settings.Instance.enableAetherFlow;
            prevHardcore = Settings.Instance.hardcoreAetherConservation;
            prevViscosity = Settings.Instance.aetherViscosity;

            Settings.Instance.enableAetherFlow = true;
            Settings.Instance.hardcoreAetherConservation = false;
            Settings.Instance.aetherViscosity = 1.0f;

            Game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
            Set(Game, "tickManager", new TickManager());
            Set(Game, "uniqueIDsManager", new UniqueIDsManager());
            Set(Game, "maps", new List<Map>());
            Set(Game.tickManager, "ticksGameInt", 2000);
            Game.tickManager.gameStartAbsTick = 2000;

            World = (World)RuntimeHelpers.GetUninitializedObject(typeof(World));
            World.info = new WorldInfo { seedString = "aether-test-seed" };
            World.worldPawns = new WorldPawns();
            World.components = new List<WorldComponent>();
            var worldCurr = new WorldComponent_AetherCurrents(World);
            World.components.Add(worldCurr);
            Set(Game, "worldInt", World);
            Current.Game = Game;

            Map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
            Map.uniqueID = 77;
            Map.info = new MapInfo { Size = new IntVec3(mapWidth, 1, mapHeight) };
            Map.cellIndices = new CellIndices(Map);
            Map.thingGrid = new ThingGrid(Map);
            Map.roofGrid = new RoofGrid(Map);
            Map.fogGrid = new FogGrid(Map);
            Map.edificeGrid = new EdificeGrid(Map);
            Map.coverGrid = new CoverGrid(Map);
            Map.listerThings = new ListerThings(ListerThingsUse.Region);
            Map.listerBuildings = new ListerBuildings();
            Map.mapPawns = new MapPawns(Map);
            Map.gameConditionManager = new GameConditionManager(Map);
            Map.components = new List<MapComponent>();

            Flow = new MapComponent_AetherFlow(Map);
            Map.components.Add(Flow);
            Game.Maps.Add(Map);
            Flow.FinalizeInit();
        }

        public void Dispose()
        {
            MapComponent_AetherFlow.ExternalWindProvider = prevWindHook;
            MapComponent_AetherFlow.ExternalSpellAtmosphereHook = prevSpellHook;
            if (Settings.Instance != null)
            {
                Settings.Instance.enableAetherFlow = prevEnable;
                Settings.Instance.hardcoreAetherConservation = prevHardcore;
                Settings.Instance.aetherViscosity = prevViscosity;
            }
            Current.Game = previousGame;
        }
    }

    private static void XmlDefsTexturesPatchesAndMagicyteSculptureStuffProps(RuntimeFixture f)
    {
        string defsPath = Path.Combine(f.Repository, "v1.7", "Defs", "AetherFlow", "TM_AetherFlow_Defs.xml");
        Check.Equal(true, File.Exists(defsPath), "TM_AetherFlow_Defs.xml exists");
        XDocument doc = XDocument.Load(defsPath);
        Check.NotNull(doc.Root, "TM_AetherFlow_Defs.xml root");

        var impurities = doc.Root!.Elements("TorannMagic.AetherFlow.TMAetherImpurityDef")
            .Select(e => e.Element("defName")?.Value)
            .Where(s => !string.IsNullOrEmpty(s))
            .ToHashSet();
        foreach (string expected in new[] { "TM_Impurity_NecroticMiasma", "TM_Impurity_WildSurge", "TM_Impurity_AnimaGrace", "TM_Impurity_VoidHaze" })
            Check.Equal(true, impurities.Contains(expected), "Defined TMAetherImpurityDef " + expected);

        var buildings = doc.Root.Elements("ThingDef")
            .Select(e => e.Element("defName")?.Value)
            .Where(s => !string.IsNullOrEmpty(s))
            .ToHashSet();
        foreach (string b in new[] { "TM_ArcaneDuct", "TM_AetherGrate", "TM_AetherPump", "TM_AetherReservoir", "TM_AetherAstrolabe" })
            Check.Equal(true, buildings.Contains(b), "Defined Aether Engineering building " + b);

        var hediffs = doc.Root.Elements("HediffDef")
            .Select(e => e.Element("defName")?.Value)
            .Where(s => !string.IsNullOrEmpty(s))
            .ToHashSet();
        foreach (string h in new[] { "TM_AetherOverloadHD", "TM_AetherSilenceHD", "TM_AetherNecroticChillHD", "TM_AetherAnimaGraceHD", "TM_AetherVoidDreadHD" })
            Check.Equal(true, hediffs.Contains(h), "Defined Aether exposure HediffDef " + h);

        // Verify all 9 generated PNG textures exist and have PNG magic bytes
        string texRoot = Path.Combine(f.Repository, "v1.7", "Textures");
        string[] relPngs =
        [
            Path.Combine("UI", "tm_overlay_manaflow.png"),
            Path.Combine("Buildings", "AetherFlow", "ArcaneDuct.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherGrate.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherPump_north.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherPump_east.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherPump_south.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherPump_west.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherReservoir.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherAstrolabe.png"),
        ];
        foreach (string rel in relPngs)
        {
            string full = Path.Combine(texRoot, rel);
            Check.Equal(true, File.Exists(full), "Texture exists: " + rel);
            byte[] bytes = File.ReadAllBytes(full);
            Check.Equal(true, bytes.Length > 200 && bytes[0] == 0x89 && bytes[1] == 0x50, "Valid PNG header: " + rel);
        }

        // Verify PlanetLayerDef Surface & OrbitLayer patches
        string patchPath = Path.Combine(f.Repository, "v1.7", "Patches", "World_AetherCurrentsLayer.xml");
        Check.Equal(true, File.Exists(patchPath), "World_AetherCurrentsLayer.xml exists");
        string patchXml = File.ReadAllText(patchPath);
        Check.Equal(true, patchXml.Contains("PlanetLayerDef[defName=\"Surface\"]/worldDrawLayers", StringComparison.Ordinal), "Surface worldDrawLayers XPath");
        Check.Equal(true, patchXml.Contains("PlanetLayerDef[@Name=\"OrbitLayer\"]/worldDrawLayers", StringComparison.Ordinal), "OrbitLayer worldDrawLayers XPath");
        Check.Equal(true, patchXml.Contains("TorannMagic.AetherFlow.WorldLayer_AetherCurrents", StringComparison.Ordinal), "WorldLayer_AetherCurrents patched");

        // Verify orbital attenuation produces weaker currents than planetary surface
        var surfaceSample = new WorldAetherSample
        {
            BaseLeylineStrength = 1.10f,
            EffectiveDensity = 1.45f,
            LocalWind2D = new Vector2(0.20f, 0.10f),
            SphereTangent3D = new Vector3(0.20f, 0.0f, 0.10f),
            DominantImpuritySlot = TMAetherImpurityRegistry.SlotVoidHaze,
            DominantImpurityStrength = 0.60f
        };
        var orbitSample = WorldComponent_AetherCurrents.ApplyOrbitAttenuation(surfaceSample);
        Check.Equal(true, orbitSample.EffectiveDensity < surfaceSample.EffectiveDensity, "Orbit density strictly weaker than surface");
        Check.Equal(true, orbitSample.EffectiveDensity >= WorldComponent_AetherCurrents.OrbitMinDensity && orbitSample.EffectiveDensity <= WorldComponent_AetherCurrents.OrbitMaxDensity, "Orbit density within orbital clamp bounds");
        Check.Equal(true, orbitSample.LocalWind2D.magnitude < surfaceSample.LocalWind2D.magnitude, "Orbit wind strictly weaker than surface");
        Check.Equal(true, orbitSample.DominantImpurityStrength < surfaceSample.DominantImpurityStrength, "Orbit impurity strength attenuated");
        Check.Equal(false, orbitSample.IsConfluence, "Orbit currents never report surface confluences");
        var orbitDef = new PlanetLayerDef { defName = "Orbit", isSpace = true };
        var surfaceDef = new PlanetLayerDef { defName = "Surface", isSpace = false };
        var orbitLayer = (PlanetLayer)RuntimeHelpers.GetUninitializedObject(typeof(PlanetLayer));
        Set(orbitLayer, "def", orbitDef);
        var surfaceLayer = (PlanetLayer)RuntimeHelpers.GetUninitializedObject(typeof(PlanetLayer));
        Set(surfaceLayer, "def", surfaceDef);
        Check.Equal(true, WorldComponent_AetherCurrents.IsOrbitLayer(orbitLayer), "IsOrbitLayer detects isSpace=true");
        Check.Equal(false, WorldComponent_AetherCurrents.IsOrbitLayer(surfaceLayer), "IsOrbitLayer rejects surface layer");

        // Verify RawMagicyte now has Stony stuffProps for carving Magicyte sculptures while keeping deep mining values
        string stonesPath = Path.Combine(f.Repository, "v1.7", "Defs", "ThingDefs", "Item_EnchantmentStones.xml");
        XDocument stonesDoc = XDocument.Load(stonesPath);
        XElement? rawMag = stonesDoc.Root!.Elements("ThingDef")
            .FirstOrDefault(e => e.Element("defName")?.Value == "RawMagicyte");
        Check.NotNull(rawMag, "RawMagicyte ThingDef exists");
        Check.Equal("0.35", rawMag!.Element("deepCommonality")?.Value, "RawMagicyte deepCommonality preserved");
        Check.Equal("18", rawMag.Element("deepCountPerPortion")?.Value, "RawMagicyte deepCountPerPortion preserved");
        XElement? stuffProps = rawMag.Element("stuffProps");
        Check.NotNull(stuffProps, "RawMagicyte has stuffProps enabled for carving sculptures");
        Check.Equal("false", stuffProps!.Element("canSuggestUseDefaultStuff")?.Value, "RawMagicyte excluded from default wall auto-stuff");
        var cats = stuffProps.Element("categories")?.Elements("li").Select(x => x.Value).ToList() ?? [];
        Check.Equal(true, cats.Contains("Stony"), "RawMagicyte stuffProps includes Stony category for Sculptor's Table");
    }

    private static void PlanetaryLeylinesDeterminismFrontAdvectionForecastAndScribe(RuntimeFixture f)
    {
        using var sb = new AetherSandbox();
        var wc = WorldComponent_AetherCurrents.Current!;
        Check.NotNull(wc, "WorldComponent_AetherCurrents attached");
        wc.FinalizeInit(fromLoad: false);
        Check.Equal(true, wc.ActiveFronts.Count >= 6, "Initial planetary Aether Fronts seeded");

        // Determinism check: second world with same seed produces identical base leyline strength at any direction
        var world2 = (World)RuntimeHelpers.GetUninitializedObject(typeof(World));
        world2.info = new WorldInfo { seedString = "aether-test-seed" };
        var wc2 = new WorldComponent_AetherCurrents(world2);
        Vector3 probeDir = new Vector3(0.42f, 0.61f, -0.67f).normalized;
        float ley1 = wc.SampleDirection(probeDir, 0).BaseLeylineStrength;
        float ley2 = wc2.SampleDirection(probeDir, 0).BaseLeylineStrength;
        Check.Equal(true, Mathf.Abs(ley1 - ley2) < 1e-5f, "Deterministic planetary leyline topography from world seed");

        // Forecast +24h reflects moving front drift
        AetherFrontSystem firstFront = wc.ActiveFronts[0];
        Vector3 nowCenter = firstFront.DirectionAtOffsetTicks(0);
        Vector3 futureCenter = firstFront.DirectionAtOffsetTicks(60000);
        Check.Equal(true, Vector3.Distance(nowCenter, futureCenter) > 0.05f, "Front drifts across planet sphere over 24h forecast");

        // Scribe round-trip of WorldComponent_AetherCurrents
        var prevCulture = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        try
        {
            string tmpFile = Path.Combine(f.WorkingDirectory, "aether_world_scribe.xml");
            try
            {
                Scribe.saver.InitSaving(tmpFile, "WorldTest");
                wc.ExposeData();
                Scribe.saver.FinalizeSaving();
            }
            finally { Scribe.ForceStop(); }

            var wcLoaded = new WorldComponent_AetherCurrents(world2);
            try
            {
                Scribe.loader.InitLoading(tmpFile);
                wcLoaded.ExposeData();
                Scribe.loader.FinalizeLoading();
            }
            finally { Scribe.ForceStop(); }

            Check.Equal(wc.ActiveFronts.Count, wcLoaded.ActiveFronts.Count, "Loaded front count matches saved");
            Check.Equal(firstFront.Kind, wcLoaded.ActiveFronts[0].Kind, "Loaded front kind matches saved");
            Check.Equal(true, Vector3.Distance(firstFront.CenterDir, wcLoaded.ActiveFronts[0].CenterDir) < 1e-4f, "Loaded front position matches saved");
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = prevCulture;
        }
    }

    private static void Viscous1To1SolverWallsDuctsFilterGratesAndAnimaNecroticAnnihilation(RuntimeFixture fixture)
    {
        _ = fixture;
        TMAetherImpurityRegistry.EnsureInitialized();
        var solver = new ViscousAetherSolver(24, 24, initialDensity: 1.40f);

        // Build a 100% shielded roofed Plasteel box from (8,8) to (14,14) with 0% vacuum inside
        for (int z = 8; z <= 14; z++)
        {
            for (int x = 8; x <= 14; x++)
            {
                int idx = solver.CellToIndex(x, z);
                solver.RoofMask[idx] = 1;
                bool isWall = x == 8 || x == 14 || z == 8 || z == 14;
                if (isWall)
                {
                    solver.Permeability[idx] = 0.00f;
                    solver.ConsumeDensityImmediate(idx, 10f);
                }
                else
                {
                    solver.ConsumeDensityImmediate(idx, 10f); // 0% interior vacuum
                }
            }
        }

        Vector2 wind = new Vector2(0.18f, 0.05f);
        for (int step = 0; step < 35; step++)
            solver.StepSimulation(1.40f, wind, -1, 0f, 1.0f);

        float sealedInterior = solver.SampleIndex(solver.CellToIndex(11, 11)).Density;
        Check.Equal(true, sealedInterior < 0.01f, $"0% Plasteel/Mountain shield blocks viscous mana completely (got {sealedInterior:F4})");

        // Now lay an Arcane Duct straight through the west wall (8,11) and (9,11)!
        solver.DuctMask[solver.CellToIndex(8, 11)] = 1;
        solver.DuctMask[solver.CellToIndex(9, 11)] = 1;
        for (int step = 0; step < 90; step++)
            solver.StepSimulation(1.40f, wind, -1, 0f, 1.0f);

        float ductFedInterior = solver.SampleIndex(solver.CellToIndex(11, 11)).Density;
        Check.Equal(true, ductFedInterior > 0.38f, $"Arcane Duct conducts viscous mana through 0% wall into sanctum (got {ductFedInterior:F3})");

        // Test Filter Grate blocking Necrotic Miasma while allowing pure mana & Anima Grace
        var filterSolver = new ViscousAetherSolver(12, 12, initialDensity: 1.0f);
        for (int z = 0; z < 12; z++)
            filterSolver.Permeability[filterSolver.CellToIndex(6, z)] = 0f;
        int grateIdx = filterSolver.CellToIndex(6, 6);
        filterSolver.Permeability[grateIdx] = 0.96f;
        filterSolver.FilterGrateMask[grateIdx] = 1;

        int westIdx = filterSolver.CellToIndex(5, 6);
        int eastIdx = filterSolver.CellToIndex(7, 6);
        for (int step = 0; step < 25; step++)
        {
            filterSolver.AddImpurityImmediate(westIdx, TMAetherImpurityRegistry.SlotNecrotic, 0.90f);
            filterSolver.AddDensityImmediate(westIdx, 0.40f);
            filterSolver.StepSimulation(1.0f, new Vector2(0.22f, 0f), -1, 0f, 1.0f);
        }
        Check.Equal(true, filterSolver.SampleIndex(eastIdx).Impurity0 < 0.005f, "Aether Filter Grate blocks Necrotic Miasma");

        for (int step = 0; step < 25; step++)
        {
            filterSolver.AddImpurityImmediate(westIdx, TMAetherImpurityRegistry.SlotAnimaGrace, 0.90f);
            filterSolver.AddDensityImmediate(westIdx, 0.40f);
            filterSolver.StepSimulation(1.0f, new Vector2(0.22f, 0f), -1, 0f, 1.0f);
        }
        Check.Equal(true, filterSolver.SampleIndex(eastIdx).Impurity2 > 0.12f, "Aether Filter Grate allows purifying Anima Grace through");

        // Mutual Annihilation: Anima Grace (Slot 2) annihilates Necrotic Miasma (Slot 0) on collision!
        var clashSolver = new ViscousAetherSolver(10, 10, initialDensity: 1.0f);
        int cIdx = clashSolver.CellToIndex(5, 5);
        clashSolver.AddImpurityImmediate(cIdx, TMAetherImpurityRegistry.SlotNecrotic, 0.80f);
        clashSolver.AddImpurityImmediate(cIdx, TMAetherImpurityRegistry.SlotAnimaGrace, 0.80f);
        for (int step = 0; step < 8; step++)
            clashSolver.StepSimulation(1.0f, Vector2.zero, -1, 0f, 1.0f);
        Check.Equal(true, clashSolver.SampleIndex(cIdx).Impurity0 < 0.15f, "Anima Grace annihilates Necrotic Miasma on colliding front");

        // Coherent Drifting Cloud Conservation: a Wild Aether cloud must drift downwind preserving >75% total mass!
        TMAetherImpurityRegistry.ResetCache();
        var cloudSolver = new ViscousAetherSolver(48, 24, initialDensity: 1.0f);
        cloudSolver.EnableNaturalStreamFilaments = false;
        for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
                cloudSolver.AddImpurityImmediate(cloudSolver.CellToIndex(8 + dx, 12 + dz), TMAetherImpurityRegistry.SlotWildSurge, 0.80f);
        float initialCloudMass = 0f;
        for (int i = 0; i < cloudSolver.CellCount; i++) initialCloudMass += cloudSolver.SampleIndex(i).Impurity1;
        for (int step = 0; step < 120; step++)
            cloudSolver.StepSimulation(1.0f, new Vector2(0.18f, 0f), -1, 0f, 1.0f);
        float finalCloudMass = 0f;
        float weightedX = 0f;
        for (int z = 0; z < 24; z++)
            for (int x = 0; x < 48; x++)
            {
                float v = cloudSolver.SampleIndex(cloudSolver.CellToIndex(x, z)).Impurity1;
                finalCloudMass += v;
                weightedX += v * x;
            }
        float centerOfMassX = finalCloudMass > 0.001f ? weightedX / finalCloudMass : 0f;
        Check.Equal(true, finalCloudMass > initialCloudMass * 0.75f,
            $"Wild Aether cloud preserves >75% mass while drifting 120 steps (ratio={finalCloudMass / initialCloudMass:F3})");
        Check.Equal(true, centerOfMassX > 16f,
            $"Wild Aether cloud center of mass drifts clearly downwind from x=8 (got x={centerOfMassX:F2})");

        // Quantized stride-2 Scribe byte[] round-trip
        int saveProbe = solver.CellToIndex(4, 4);
        solver.AddDensityImmediate(saveProbe, 1.10f);
        float beforeSave = solver.SampleIndex(saveProbe).Density;
        byte[] payload = solver.ExportQuantizedDensityBytes(stride: 2);
        var restored = new ViscousAetherSolver(24, 24, initialDensity: 0.20f);
        restored.ImportQuantizedDensityBytes(payload, stride: 2);
        Check.Equal(true, Mathf.Abs(restored.SampleIndex(saveProbe).Density - beforeSave) < 0.08f, "Quantized stride-2 save/load preserves local aether field");
    }

    private static void DefaultTacticalScalingVsHardcore1To1DepletionAndSettingsScribe(RuntimeFixture f)
    {
        using var sb = new AetherSandbox(16, 16);
        var created = PawnWithComps(true, false);
        Pawn mage = created.pawn;
        mage.thingIDNumber = 88101;
        mage.SetPositionDirect(new IntVec3(8, 0, 8));
        Set(mage, "mapIndexOrState", (sbyte)0);

        int cellIdx = sb.Flow.Solver.CellToIndex(8, 8);

        // 1. Default Tactical Ecology (hardcoreAetherConservation = false): <50% drains mana, >=50% draws air & Pure Aether grants +50% (1.50x)
        Settings.Instance.hardcoreAetherConservation = false;
        sb.Flow.Solver.ConsumeDensityImmediate(cellIdx, 10f); // 0% vacuum (<50% poor mana)
        float vacFactor = sb.Flow.EvaluateOrConsumeMageRegenFactor(mage, 0.15f, out _);
        Check.Equal(true, vacFactor < -1.10f, $"0% vacuum yields negative poor-mana dissipation (got {vacFactor:F3})");

        sb.Flow.Solver.SetDensityImmediate(cellIdx, 1.00f);
        foreach (IntVec3 adj in GenAdj.CardinalDirections)
            sb.Flow.Solver.SetDensityImmediate(sb.Flow.Solver.CellToIndex(8 + adj.x, 8 + adj.z), 1.00f);
        float baseFactor = sb.Flow.EvaluateOrConsumeMageRegenFactor(mage, 0.08f, out _);
        Check.Equal(true, Mathf.Abs(baseFactor - 1.50f) < 0.03f, $"100% Pure Aether yields 1.50x (+50%) regen (got {baseFactor:F3})");
        Check.Equal(true, sb.Flow.SampleCell(mage.Position).Density < 0.99f, "Replenishing mana physically draws ambient aether from air");

        sb.Flow.Solver.SetDensityImmediate(cellIdx, 2.25f);
        foreach (IntVec3 adj in GenAdj.CardinalDirections)
            sb.Flow.Solver.SetDensityImmediate(sb.Flow.Solver.CellToIndex(8 + adj.x, 8 + adj.z), 2.25f);
        float surgeFactor = sb.Flow.EvaluateOrConsumeMageRegenFactor(mage, 0.08f, out _);
        Check.Equal(true, surgeFactor > 2.40f, $"225% Pure Aether surge node yields ~2.62x regen (got {surgeFactor:F3})");

        // 2. Hardcore Conservation Mode (hardcoreAetherConservation = true): steeper 1:1 air consumption drops marginal pocket into <50% drain!
        Settings.Instance.hardcoreAetherConservation = true;
        sb.Flow.Solver.SetDensityImmediate(cellIdx, 0.56f);
        foreach (IntVec3 adj in GenAdj.CardinalDirections)
            sb.Flow.Solver.SetDensityImmediate(sb.Flow.Solver.CellToIndex(8 + adj.x, 8 + adj.z), 0.52f);
        float draw1 = sb.Flow.EvaluateOrConsumeMageRegenFactor(mage, 0.15f, out _);
        Check.Equal(true, draw1 > 0.20f, $"First draw satisfied above 50% threshold (got {draw1:F3})");
        Check.Equal(true, sb.Flow.SampleCell(mage.Position).Density < 0.50f, "Hardcore mode physically depleted cell below 50% threshold");

        float draw2 = sb.Flow.EvaluateOrConsumeMageRegenFactor(mage, 0.15f, out _);
        Check.Equal(true, draw2 < 0f, $"Depleted <50% cell switches mage into poor-mana dissipation (got {draw2:F3})");
        sb.Flow.Solver.ConsumeDensityImmediate(cellIdx, 10f);
        float draw3 = sb.Flow.EvaluateOrConsumeMageRegenFactor(mage, 0.15f, out _);
        Check.Equal(true, draw3 < -1.10f, $"0% vacuum imposes maximum poor-mana dissipation (got {draw3:F3})");

        // 3. Settings independence & Scribe persistence (completely separate from AIHardMode / hardModeHealing / Challenge preset!)
        Settings.Instance.hardcoreAetherConservation = false;
        Settings.Instance.AIHardMode = true;
        Settings.Instance.hardModeHealing = true;
        SettingsHubDrawer.ApplyChallengePreset(Settings.Instance);
        Check.Equal(true, Settings.Instance.AIHardMode, "Challenge preset toggles AIHardMode");
        Check.Equal(false, Settings.Instance.hardcoreAetherConservation, "Mana depletion toggle remains independent from mod Hard Mode / Challenge preset");
        SettingsHubDrawer.ApplyDefaultPreset(Settings.Instance);
        Check.Equal(false, Settings.Instance.hardcoreAetherConservation, "Default preset keeps tactical non-depleting mode");

        var prevCulture = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        try
        {
            Settings toSave = Settings.Instance;
            toSave.hardcoreAetherConservation = true;
            toSave.aetherViscosity = 1.45f;
            string setFile = Path.Combine(f.WorkingDirectory, "aether_settings_scribe.xml");
            try
            {
                Scribe.saver.InitSaving(setFile, "SettingsTest");
                Scribe_Deep.Look(ref toSave, "settings");
                Scribe.saver.FinalizeSaving();
            }
            finally { Scribe.ForceStop(); }

            var prevInstance = Settings.Instance;
            Settings? loadedSettings = null;
            try
            {
                Scribe.loader.InitLoading(setFile);
                Scribe_Deep.Look(ref loadedSettings, "settings");
                Scribe.loader.FinalizeLoading();
            }
            finally { Scribe.ForceStop(); }
            Check.NotNull(loadedSettings, "Settings loaded via Scribe");
            Check.Equal(true, loadedSettings!.hardcoreAetherConservation, "hardcoreAetherConservation persisted via Scribe");
            Check.Equal(true, Mathf.Abs(loadedSettings.aetherViscosity - 1.45f) < 0.01f, "aetherViscosity persisted via Scribe");
            Settings.Instance = prevInstance;
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = prevCulture;
        }
    }

    private static ThingDef MakeHeadlessThingDef(string name, Type? thingClass = null, int sizeX = 1, int sizeZ = 1)
    {
        var d = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
        d.defName = name;
        d.label = name;
        d.thingClass = thingClass ?? typeof(ThingWithComps);
        d.category = ThingCategory.Building;
        d.size = new IntVec2(sizeX, sizeZ);
        d.comps = [];
        return d;
    }

    private static void MagicalSculpturesManaWoodMagicyteArcalleumAndEngineeringPumpsReservoirs(RuntimeFixture fixture)
    {
        using var sb = new AetherSandbox(20, 20);

        ThingDef smallSculptDef = MakeHeadlessThingDef("SculptureSmall", typeof(Building_Art), 1, 1);
        smallSculptDef.comps.Add(new CompProperties { compClass = typeof(CompQuality) });
        ThingDef grandSculptDef = MakeHeadlessThingDef("SculptureGrand", typeof(Building_Art), 3, 3);
        grandSculptDef.comps.Add(new CompProperties { compClass = typeof(CompQuality) });

        ThingDef manaWood = MakeHeadlessThingDef("TM_KnowledgeWood");
        ThingDef rawMagicyte = MakeHeadlessThingDef("RawMagicyte");
        ThingDef arcalleum = MakeHeadlessThingDef("TM_Arcalleum");
        ThingDef plainSteel = MakeHeadlessThingDef("Steel");

        static Building_Art MakeSculpture(ThingDef def, ThingDef stuff, QualityCategory qc, IntVec3 pos)
        {
            var art = (Building_Art)Activator.CreateInstance(typeof(Building_Art))!;
            art.def = def;
            art.SetStuffDirect(stuff);
            art.InitializeComps();
            var qComp = art.GetComp<CompQuality>();
            Set(qComp, "qualityInt", qc);
            art.SetPositionDirect(pos);
            Set(art, "mapIndexOrState", (sbyte)0);
            return art;
        }

        var steelArt = MakeSculpture(smallSculptDef, plainSteel, QualityCategory.Normal, new IntVec3(3, 0, 3));
        Check.Equal(false, MapComponent_AetherFlow.TryGetSculptureManaEmission(steelArt, out _, out _, out _), "Ordinary Steel sculpture does not emit mana");

        var manaWoodSmall = MakeSculpture(smallSculptDef, manaWood, QualityCategory.Normal, new IntVec3(6, 0, 6));
        Check.Equal(true, MapComponent_AetherFlow.TryGetSculptureManaEmission(manaWoodSmall, out float mwEmit, out int mwImp, out float mwGrace), "Mana-Wood sculpture emits mana");
        Check.Equal(TMAetherImpurityRegistry.SlotAnimaGrace, mwImp, "Mana-Wood sculpture also radiates purifying Anima Grace");
        Check.Equal(true, mwEmit > 0.03f && mwGrace > 0.02f, "Mana-Wood emission positive");

        var magicyteSmall = MakeSculpture(smallSculptDef, rawMagicyte, QualityCategory.Normal, new IntVec3(8, 0, 6));
        Check.Equal(true, MapComponent_AetherFlow.TryGetSculptureManaEmission(magicyteSmall, out float magEmit, out int magImp, out _), "Magicyte sculpture emits mana");
        Check.Equal(-1, magImp, "Magicyte sculpture emits pure mana without impurity");
        Check.Equal(true, magEmit > mwEmit, "Magicyte pure mana output exceeds Mana-Wood base mana output");

        var arcalleumGrandLeg = MakeSculpture(grandSculptDef, arcalleum, QualityCategory.Legendary, new IntVec3(10, 0, 10));
        Check.Equal(true, MapComponent_AetherFlow.TryGetSculptureManaEmission(arcalleumGrandLeg, out float arcGrandEmit, out _, out _), "Arcalleum Grand Legendary sculpture emits mana");
        Check.Equal(true, arcGrandEmit > magEmit * 6.5f, "Grand Legendary Arcalleum sculpture scales strongly by size (4x) and quality (2x)");

        // Register Mana-Wood sculpture in a 0% depleted cell and step simulation -> verifies live emission into world!
        int artIdx = sb.Flow.Solver.CellToIndex(6, 6);
        sb.Flow.Solver.ConsumeDensityImmediate(artIdx, 10f);
        sb.Flow.RegisterThing(manaWoodSmall);
        sb.Flow.StepNowSynchronously(4);
        LocalAetherCellSample afterArt = sb.Flow.SampleCell(new IntVec3(6, 0, 6));
        Check.Equal(true, afterArt.Density > 0.10f && afterArt.Impurity2 > 0.04f, "Registered Mana-Wood sculpture actively charges surrounding world with mana & Anima Grace");

        // Engineering Pump: PressurizeForward vs VacuumBehind
        ThingDef pumpDef = MakeHeadlessThingDef("TM_AetherPump", typeof(Building), 1, 1);
        pumpDef.passability = Traversability.Impassable;
        pumpDef.fillPercent = 1f;
        pumpDef.comps.Add(new CompProperties_AetherPump { transferRatePerStep = 0.25f, maxTargetDensity = 2.40f });
        var pumpBldg = new Building { def = pumpDef };
        pumpBldg.SetPositionDirect(new IntVec3(14, 0, 10));
        pumpBldg.Rotation = Rot4.East; // Intake = (13,10), Output = (15,10)
        Set(pumpBldg, "mapIndexOrState", (sbyte)0);
        var pumpComp = new CompAetherPump { parent = pumpBldg, props = pumpDef.comps[0] };
        Set(pumpBldg, "comps", new List<ThingComp> { pumpComp });

        // PressurizeForward pumps from (13,10) into (15,10)
        pumpComp.Mode = AetherPumpMode.PressurizeForward;
        for (int i = 0; i < 12; i++)
        {
            sb.Flow.Solver.AddDensityImmediate(sb.Flow.Solver.CellToIndex(13, 10), 0.30f);
            pumpComp.TickFluidStep(sb.Flow, sb.Flow.Solver);
        }
        Check.Equal(true, sb.Flow.SampleCell(new IntVec3(15, 0, 10)).Density > 1.85f, "Aether Pump in Pressurize mode builds high-density sanctum (>185%)");

        // VacuumBehind evacuates (13,10) down to <5% anti-magic vacuum!
        pumpComp.Mode = AetherPumpMode.VacuumBehind;
        for (int i = 0; i < 12; i++)
            pumpComp.TickFluidStep(sb.Flow, sb.Flow.Solver);
        Check.Equal(true, sb.Flow.SampleCell(new IntVec3(13, 0, 10)).Density < 0.05f, "Aether Pump in Vacuum mode evacuates intake room to <5% anti-magic silence");

        // Engineering Reservoir: SiphonIn captures miasma, VentOut releases stored mana + miasma
        var resProps = new CompProperties_AetherReservoir { maxStoredAether = 120f, transferPerStep = 0.35f };
        var resBldg = new Building { def = MakeHeadlessThingDef("TM_AetherReservoir", typeof(Building)) };
        resBldg.SetPositionDirect(new IntVec3(12, 0, 15));
        Set(resBldg, "mapIndexOrState", (sbyte)0);
        var resComp = new CompAetherReservoir { parent = resBldg, props = resProps };
        Set(resBldg, "comps", new List<ThingComp> { resComp });

        int resIdx = sb.Flow.Solver.CellToIndex(12, 15);
        sb.Flow.Solver.AddDensityImmediate(resIdx, 1.20f);
        sb.Flow.Solver.AddImpurityImmediate(resIdx, TMAetherImpurityRegistry.SlotNecrotic, 0.85f);
        resComp.Mode = AetherReservoirMode.SiphonIn;
        for (int i = 0; i < 8; i++)
            resComp.TickFluidStep(sb.Flow, sb.Flow.Solver);
        Check.Equal(true, resComp.StoredAether > 1.5f && resComp.StoredImpuritySlot == TMAetherImpurityRegistry.SlotNecrotic,
            "Aether Reservoir in Siphon mode stores aether and captures Necrotic Miasma");

        sb.Flow.Solver.ConsumeDensityImmediate(resIdx, 10f);
        resComp.Mode = AetherReservoirMode.VentOut;
        for (int i = 0; i < 6; i++)
            resComp.TickFluidStep(sb.Flow, sb.Flow.Solver);
        Check.Equal(true, sb.Flow.SampleCell(new IntVec3(12, 0, 15)).Density > 0.40f, "Aether Reservoir in Vent mode releases stored aether into room");

        // Optional ExternalWindProvider & ExternalSpellAtmosphereHook delegation
        bool windQueried = false;
        bool spellNotified = false;
        MapComponent_AetherFlow.ExternalWindProvider = (_, _) => { windQueried = true; return new Vector2(8.0f, -4.0f); };
        MapComponent_AetherFlow.ExternalSpellAtmosphereHook = (_, _, _, _) => { spellNotified = true; };

        var caster = PawnWithComps(true, false).pawn;
        caster.SetPositionDirect(new IntVec3(10, 0, 10));
        Set(caster, "mapIndexOrState", (sbyte)0);
        TMAbilityDef windDef = fixture.AddAbility("TM_WindBlast_Test");
        windDef.manaCost = 0.45f;
        sb.Flow.RecordSpellCastRipple(caster, new IntVec3(13, 0, 10), 0.45f, windDef);
        sb.Flow.StepNowSynchronously(1);
        Check.Equal(true, windQueried && spellNotified, "Atmosphere Overhaul external wind & spell hooks execute cleanly");
    }

    private static void WindwardCrestLeewardWakeMicroLeylinesAndStructureCoupling(RuntimeFixture fixture)
    {
        _ = fixture;
        // 1. Finite-volume windward compression crest, leeward wake shadow, and corner deflection around a cliff barrier
        var cliffSolver = new ViscousAetherSolver(28, 22, initialDensity: 1.00f);
        for (int z = 6; z <= 15; z++)
        {
            int wallIdx = cliffSolver.CellToIndex(13, z);
            cliffSolver.Permeability[wallIdx] = 0.00f;
            cliffSolver.SetDensityImmediate(wallIdx, 0f);
        }

        Vector2 eastFlow = new Vector2(0.32f, 0.00f);
        for (int s = 0; s < 32; s++)
            cliffSolver.StepSimulation(1.00f, eastFlow, -1, 0f, 1.0f);

        LocalAetherCellSample windward = cliffSolver.SampleIndex(cliffSolver.CellToIndex(12, 10));
        LocalAetherCellSample leeward = cliffSolver.SampleIndex(cliffSolver.CellToIndex(14, 10));
        LocalAetherCellSample northCorner = cliffSolver.SampleIndex(cliffSolver.CellToIndex(12, 15));

        Check.Equal(true, windward.Density > 1.12f,
            $"Eastward flow compresses windward mana crest against cliff (>112%, got {windward.Density * 100f:F1}%)");
        Check.Equal(true, leeward.Density < 0.86f,
            $"Obstacle casts lower-density leeward aerodynamic shadow (<86%, got {leeward.Density * 100f:F1}%)");
        Check.Equal(true, windward.Density - leeward.Density > 0.30f,
            $"Strong windward-to-leeward contrast across obstacle (>30%, got {(windward.Density - leeward.Density) * 100f:F1}%)");
        Check.Equal(true, Mathf.Abs(northCorner.VelocityZ) > 0.03f,
            $"Tangential corner deflection steers current laterally around cliff edge (vz={northCorner.VelocityZ:F3})");

        // 2. Natural micro-leyline channels sculpt open terrain immediately on FinalizeInit (no flat constant map!)
        using var openMap = new AetherSandbox(64, 64);
        float minOpen = 99f, maxOpen = 0f, maxSpeed = 0f;
        for (int z = 6; z < 58; z += 2)
        {
            for (int x = 6; x < 58; x += 2)
            {
                LocalAetherCellSample s = openMap.Flow.SampleCell(new IntVec3(x, 0, z));
                if (s.Density < minOpen) minOpen = s.Density;
                if (s.Density > maxOpen) maxOpen = s.Density;
                if (s.Speed > maxSpeed) maxSpeed = s.Speed;
            }
        }
        Check.Equal(true, (maxOpen - minOpen) > 0.25f,
            $"Open terrain exhibits pronounced micro-leyline rivers and troughs (spread={(maxOpen - minOpen) * 100f:F1}%)");
        Check.Equal(true, maxSpeed > 0.10f,
            $"Open terrain maintains brisk directional mana flow (maxSpeed={maxSpeed:F3} cells/step)");

        // 3. Magical structure efficiency scaling & hardcore physical depletion (Golems / Circles / Capacitors)
        IntVec3 structCell = new IntVec3(20, 0, 20);
        int structIdx = openMap.Flow.Solver.CellToIndex(20, 20);

        Settings.Instance.hardcoreAetherConservation = false;
        openMap.Flow.Solver.SetDensityImmediate(structIdx, 0.00f);
        float vacEff = openMap.Flow.EvaluateOrConsumeStructureAetherFactor(structCell, 0.10f);
        Check.Equal(true, Mathf.Abs(vacEff - 0.25f) < 0.02f, $"0% vacuum yields 0.25x structure efficiency (got {vacEff:F3})");

        openMap.Flow.Solver.SetDensityImmediate(structIdx, 2.25f);
        float surgeEff = openMap.Flow.EvaluateOrConsumeStructureAetherFactor(structCell, 0.10f);
        Check.Equal(true, surgeEff > 1.70f, $"225% pressurized sanctum yields ~1.75x structure efficiency (got {surgeEff:F3})");
        Check.Equal(true, Mathf.Abs(openMap.Flow.SampleCell(structCell).Density - 2.25f) < 0.01f,
            "Default mode does not deplete cell mana for structure operation");

        Settings.Instance.hardcoreAetherConservation = true;
        openMap.Flow.Solver.SetDensityImmediate(structIdx, 0.30f);
        float hc1 = openMap.Flow.EvaluateOrConsumeStructureAetherFactor(structCell, 0.20f);
        Check.Equal(true, hc1 >= 0.99f && openMap.Flow.SampleCell(structCell).Density < 0.12f,
            "Standalone hardcore depletion physically consumes cell mana during structure charging");
        float hc2 = openMap.Flow.EvaluateOrConsumeStructureAetherFactor(structCell, 0.20f);
        Check.Equal(true, hc2 < 0.60f, "Depleted cell throttles hardcore structure charging");
    }

    private static Building SpawnSandboxBuilding(AetherSandbox sb, ThingDef def, IntVec3 pos, List<ThingComp>? comps = null)
    {
        var b = (Building)Activator.CreateInstance(def.thingClass ?? typeof(Building))!;
        b.def = def;
        b.SetPositionDirect(pos);
        Set(b, "mapIndexOrState", (sbyte)0);
        if (comps != null)
        {
            foreach (ThingComp tc in comps)
                tc.parent = b;
            Set(b, "comps", comps);
        }
        sb.Map.thingGrid.Register(b);
        sb.Flow.RegisterThing(b);
        return b;
    }

    private static void VanillaWalls1x1ConductingBlockingFilteringAnd8LanguageParity(RuntimeFixture f)
    {
        string defsPath = Path.Combine(f.Repository, "v1.7", "Defs", "AetherFlow", "TM_AetherFlow_Defs.xml");
        XDocument doc = XDocument.Load(defsPath);
        var thingDefs = doc.Root!.Elements("ThingDef")
            .Select(e => e.Element("defName")?.Value)
            .Where(s => !string.IsNullOrEmpty(s))
            .ToHashSet();

        string[] expectedThingDefs =
        [
            "TM_AetherConductingWall",
            "TM_AetherBlockingWall",
            "TM_AetherFilteringWall",
            "TM_AetherConductingDoor",
            "TM_AetherBlockingDoor",
            "TM_AetherFilteringDoor",
            "TM_AetherPump",
            "TM_AetherConduit",
            "TM_AetherOutlet",
            "TM_AetherReservoir",
            "TM_AetherAstrolabe",
            "TM_AetherCrystallizer",
            "TM_ManaCrucible",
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
        ];
        foreach (string td in expectedThingDefs)
            Check.Equal(true, thingDefs.Contains(td), "Defined ThingDef: " + td);

        var recipeDefs = doc.Root.Elements("RecipeDef")
            .Select(e => e.Element("defName")?.Value)
            .Where(s => !string.IsNullOrEmpty(s))
            .ToHashSet();
        foreach (string rd in new[]
        {
            "TM_MakeShell_NecroticMiasma",
            "TM_MakeShell_WildSurge",
            "TM_MakeShell_AnimaGrace",
            "TM_MakeShell_VoidHaze",
            "TM_NeutralizeNecroticAnimaCrystals",
            "TM_NeutralizeWildVoidCrystals",
            "TM_DistillSlagToPureCrystal",
        })
        {
            Check.Equal(true, recipeDefs.Contains(rd), "Defined RecipeDef: " + rd);
        }

        // Verify dedicated TM_AetherEngineering research project depending on Electricity + TM_ManaStorage
        XElement? aetherEngResearch = doc.Root.Elements("ResearchProjectDef")
            .FirstOrDefault(e => e.Element("defName")?.Value == "TM_AetherEngineering");
        Check.NotNull(aetherEngResearch, "Defined ResearchProjectDef TM_AetherEngineering");
        var engPrereqs = aetherEngResearch!.Element("prerequisites")!.Elements("li").Select(x => x.Value).ToHashSet();
        Check.Equal(true, engPrereqs.Contains("Electricity") && engPrereqs.Contains("TM_ManaStorage"),
            "TM_AetherEngineering requires both Electricity and TM_ManaStorage");

        foreach (string elecBldg in new[]
        {
            "TM_AetherPump", "TM_AetherConduit", "TM_AetherOutlet",
            "TM_AetherAstrolabe", "TM_AetherCrystallizer", "TM_ManaCrucible"
        })
        {
            XElement bNode = doc.Root.Elements("ThingDef").Single(e => e.Element("defName")?.Value == elecBldg);
            var reqs = bNode.Element("researchPrerequisites")!.Elements("li").Select(x => x.Value).ToHashSet();
            Check.Equal(true, reqs.Contains("TM_AetherEngineering"), $"{elecBldg} requires TM_AetherEngineering");
        }
        XElement resNode = doc.Root.Elements("ThingDef").Single(e => e.Element("defName")?.Value == "TM_AetherReservoir");
        Check.Equal(true, resNode.Element("researchPrerequisites")!.Elements("li").Any(x => x.Value == "TM_ManaStorage"),
            "Non-electric TM_AetherReservoir stays on TM_ManaStorage");

        // Verify all new production PNG textures (4x4 Linked Wall Atlases + CutoutComplex _m masks + MenuIcons + Conduit + Buildings + Crystals + Shells)
        string texRoot = Path.Combine(f.Repository, "v1.7", "Textures");
        string[] pngs =
        [
            Path.Combine("Buildings", "AetherFlow", "AetherConductingWall_Atlas.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherConductingWall_Atlas_m.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherConductingWall_MenuIcon.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherBlockingWall_Atlas.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherBlockingWall_Atlas_m.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherBlockingWall_MenuIcon.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherFilteringWall_Atlas.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherFilteringWall_Atlas_m.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherFilteringWall_MenuIcon.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherConductingDoor_Mover.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherConductingDoor_Mover_m.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherConductingDoor_MenuIcon.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherBlockingDoor_Mover.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherBlockingDoor_Mover_m.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherBlockingDoor_MenuIcon.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherFilteringDoor_Mover.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherFilteringDoor_Mover_m.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherFilteringDoor_MenuIcon.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherWall_Blueprint_Atlas.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherConduit_Atlas.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherConduit_Blueprint_Atlas.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherConduit_MenuIcon.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherPump.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherOutlet.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherReservoir.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherAstrolabe.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherCrystallizer.png"),
            Path.Combine("Buildings", "AetherFlow", "ManaCrucible.png"),
            Path.Combine("Items", "AetherFlow", "ManaCrystal_Pure.png"),
            Path.Combine("Items", "AetherFlow", "ManaCrystal_Necrotic.png"),
            Path.Combine("Items", "AetherFlow", "ManaCrystal_Wild.png"),
            Path.Combine("Items", "AetherFlow", "ManaCrystal_Anima.png"),
            Path.Combine("Items", "AetherFlow", "ManaCrystal_Void.png"),
            Path.Combine("Items", "AetherFlow", "AetherShell_Necrotic.png"),
            Path.Combine("Items", "AetherFlow", "AetherShell_Wild.png"),
            Path.Combine("Items", "AetherFlow", "AetherShell_Anima.png"),
            Path.Combine("Items", "AetherFlow", "AetherShell_Void.png"),
            Path.Combine("Items", "AetherFlow", "Projectile_AetherShell.png"),
        ];
        foreach (string rel in pngs)
        {
            string full = Path.Combine(texRoot, rel);
            Check.Equal(true, File.Exists(full), "Production PNG exists: " + rel);
            byte[] b = File.ReadAllBytes(full);
            Check.Equal(true, b.Length > 150 && b[0] == 0x89 && b[1] == 0x50, "Valid PNG header: " + rel);
        }

        // Verify 8-language Keyed & 7-language DefInjected completeness
        string langRoot = Path.Combine(f.Repository, "v1.7", "Languages");
        string[] allLangs = ["English", "Russian", "ChineseSimplified", "Japanese", "Spanish", "Portuguese", "PortugueseBrazilian", "Ukrainian"];
        int enKeyCount = XDocument.Load(Path.Combine(langRoot, "English", "Keyed", "TM_AetherFlow.xml")).Root!.Elements().Count();
        Check.Equal(true, enKeyCount >= 100, $"English Keyed has >=100 entries (got {enKeyCount})");
        foreach (string lang in allLangs)
        {
            XDocument kd = XDocument.Load(Path.Combine(langRoot, lang, "Keyed", "TM_AetherFlow.xml"));
            Check.Equal(enKeyCount, kd.Root!.Elements().Count(), $"Keyed count parity for {lang}");
            if (lang != "English")
            {
                foreach (string dt in new[] { "ThingDef", "RecipeDef", "HediffDef", "ThoughtDef", "ResearchProjectDef" })
                {
                    string diPath = Path.Combine(langRoot, lang, "DefInjected", dt, "TM_AetherFlow_Defs.xml");
                    Check.Equal(true, File.Exists(diPath), $"{lang} DefInjected/{dt} exists");
                    Check.Equal(true, XDocument.Load(diPath).Root!.Elements().Any(), $"{lang} DefInjected/{dt} non-empty");
                }
            }
        }

        // Physics verification of the 3 walls (#1 Conducting, #2 Blocking, #3 Filtering pure-mana-only)
        using var sb = new AetherSandbox(18, 16);
        sb.Flow.Solver.EnableNaturalStreamFilaments = false;

        ThingDef blockWallDef = MakeHeadlessThingDef("TM_AetherBlockingWall", typeof(Building), 1, 1);
        blockWallDef.passability = Traversability.Impassable;
        blockWallDef.fillPercent = 1f;
        blockWallDef.building = new BuildingProperties { isWall = true, isAirtight = true };
        ThingDef condWallDef = MakeHeadlessThingDef("TM_AetherConductingWall", typeof(Building), 1, 1);
        condWallDef.passability = Traversability.Impassable;
        condWallDef.fillPercent = 1f;
        condWallDef.building = new BuildingProperties { isWall = true, isAirtight = true };
        ThingDef filtWallDef = MakeHeadlessThingDef("TM_AetherFilteringWall", typeof(Building), 1, 1);
        filtWallDef.passability = Traversability.Impassable;
        filtWallDef.fillPercent = 1f;
        filtWallDef.building = new BuildingProperties { isWall = true, isAirtight = true };
        Check.Equal(false, MapComponent_AetherFlow.IsOdysseyShipHullWall(condWallDef),
            "TM_AetherConductingWall with isAirtight=true is NOT classified as an Odyssey ship hull barrier");
        Check.Equal(false, MapComponent_AetherFlow.IsOdysseyShipHullWall(filtWallDef),
            "TM_AetherFilteringWall with isAirtight=true is NOT classified as an Odyssey ship hull barrier");

        // Build enclosed roofed 7x7 room (9,5)..(15,11) using Blocking Wall (#2)
        var roofArr = (RoofDef[])typeof(RoofGrid).GetField("roofGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(sb.Map.roofGrid)!;
        var constructedRoof = new RoofDef { defName = "RoofConstructed_Test", isThickRoof = false };
        Building? gateTile = null;
        for (int z = 5; z <= 11; z++)
        {
            for (int x = 9; x <= 15; x++)
            {
                roofArr[sb.Map.cellIndices.CellToIndex(x, z)] = constructedRoof;
                sb.Flow.Solver.SetDensityImmediate(sb.Flow.Solver.CellToIndex(x, z), 0f);
                if (x == 9 || x == 15 || z == 5 || z == 11)
                {
                    Building wb = SpawnSandboxBuilding(sb, blockWallDef, new IntVec3(x, 0, z));
                    if (x == 9 && z == 8) gateTile = wb;
                }
            }
        }

        sb.Flow.MarkFullTopologyDirty();
        for (int step = 0; step < 25; step++)
        {
            int wIdx = sb.Flow.Solver.CellToIndex(8, 8);
            sb.Flow.Solver.SetDensityImmediate(wIdx, 1.50f);
            sb.Flow.Solver.AddImpurityImmediate(wIdx, TMAetherImpurityRegistry.SlotNecrotic, 0.90f);
            sb.Flow.Solver.AddImpurityImmediate(wIdx, TMAetherImpurityRegistry.SlotAnimaGrace, 0.90f);
            sb.Flow.Solver.AddVelocityImmediate(wIdx, 0.30f, 0f);
            sb.Flow.StepNowSynchronously(1);
        }
        LocalAetherCellSample eastBlocked = sb.Flow.SampleCell(new IntVec3(10, 0, 8));
        Check.Equal(true, eastBlocked.Density < 0.005f && eastBlocked.Impurity0 < 0.002f,
            $"#2 Blocking Wall blocks 100% of mana and miasmas (density={eastBlocked.Density:F4})");

        // Replace (9,8) with Filtering Wall (#3): passes pure mana, blocks ALL 4 impurities (even Anima Grace!)
        sb.Map.thingGrid.Deregister(gateTile!);
        sb.Flow.UnregisterThing(gateTile!, gateTile!.OccupiedRect());
        Building filtTile = SpawnSandboxBuilding(sb, filtWallDef, new IntVec3(9, 0, 8));
        for (int step = 0; step < 35; step++)
        {
            int wIdx = sb.Flow.Solver.CellToIndex(8, 8);
            sb.Flow.Solver.SetDensityImmediate(wIdx, 1.60f);
            sb.Flow.Solver.AddImpurityImmediate(wIdx, TMAetherImpurityRegistry.SlotWildSurge, 0.95f);
            sb.Flow.Solver.AddImpurityImmediate(wIdx, TMAetherImpurityRegistry.SlotAnimaGrace, 0.95f);
            sb.Flow.Solver.AddVelocityImmediate(wIdx, 0.30f, 0f);
            sb.Flow.StepNowSynchronously(1);
        }
        LocalAetherCellSample filtCell = sb.Flow.SampleCell(new IntVec3(9, 0, 8));
        Check.Equal(true, Mathf.Abs(filtCell.Permeability - 0.90f) < 0.01f && filtCell.FilterGrateLevel == 2,
            $"#3 Filtering Wall cell reports perm=0.90 & FilterGrateLevel=2 (got perm={filtCell.Permeability:F2}, level={filtCell.FilterGrateLevel})");
        LocalAetherCellSample eastFiltered = sb.Flow.SampleCell(new IntVec3(10, 0, 8));
        Check.Equal(true, eastFiltered.Density > 0.30f,
            $"#3 Filtering Wall allows normal pure mana through (got {eastFiltered.Density:F3})");
        Check.Equal(true, eastFiltered.Impurity1 < 0.005f && eastFiltered.Impurity2 < 0.005f,
            $"#3 Filtering Wall blocks ALL impurities including Wild & Anima (i1={eastFiltered.Impurity1:F4}, i2={eastFiltered.Impurity2:F4})");

        // Replace (9,8) with Conducting Wall (#1): freely conducts both mana and dissolved impurities!
        sb.Map.thingGrid.Deregister(filtTile);
        sb.Flow.UnregisterThing(filtTile, filtTile.OccupiedRect());
        Building condTile = SpawnSandboxBuilding(sb, condWallDef, new IntVec3(9, 0, 8));
        for (int step = 0; step < 30; step++)
        {
            int wIdx = sb.Flow.Solver.CellToIndex(8, 8);
            sb.Flow.Solver.SetDensityImmediate(wIdx, 1.60f);
            sb.Flow.Solver.AddImpurityImmediate(wIdx, TMAetherImpurityRegistry.SlotWildSurge, 0.95f);
            sb.Flow.Solver.AddVelocityImmediate(wIdx, 0.30f, 0f);
            sb.Flow.StepNowSynchronously(1);
        }
        LocalAetherCellSample eastConducted = sb.Flow.SampleCell(new IntVec3(10, 0, 8));
        Check.Equal(true, eastConducted.Density > 0.50f && eastConducted.Impurity1 > 0.08f,
            $"#1 Conducting Wall freely passes mana and dissolved currents (rho={eastConducted.Density:F3}, i1={eastConducted.Impurity1:F3})");

        // Verify matching 3 Aether Doors (Conducting, Blocking Faraday, Filtering Honeycomb) in closed & open states!
        sb.Map.thingGrid.Deregister(condTile);
        sb.Flow.UnregisterThing(condTile, condTile.OccupiedRect());
        int doorIdx = sb.Flow.Solver.CellToIndex(9, 8);

        ThingDef blockDoorDef = MakeHeadlessThingDef("TM_AetherBlockingDoor", typeof(Building_Door), 1, 1);
        var blockDoor = (Building_Door)SpawnSandboxBuilding(sb, blockDoorDef, new IntVec3(9, 0, 8));
        Set(blockDoor, "openInt", false);
        sb.Flow.MarkRectDirty(blockDoor.OccupiedRect());
        sb.Flow.StepNowSynchronously(1);
        Check.Equal(true, sb.Flow.Solver.Permeability[doorIdx] == 0f, "Closed TM_AetherBlockingDoor seals 0% permeability");
        Set(blockDoor, "openInt", true);
        sb.Flow.MarkRectDirty(blockDoor.OccupiedRect());
        sb.Flow.StepNowSynchronously(1);
        Check.Equal(true, sb.Flow.Solver.Permeability[doorIdx] > 0.90f, "Open TM_AetherBlockingDoor allows air while pawn steps through");
        sb.Map.thingGrid.Deregister(blockDoor);
        sb.Flow.UnregisterThing(blockDoor, blockDoor.OccupiedRect());

        ThingDef filtDoorDef = MakeHeadlessThingDef("TM_AetherFilteringDoor", typeof(Building_Door), 1, 1);
        var filtDoor = (Building_Door)SpawnSandboxBuilding(sb, filtDoorDef, new IntVec3(9, 0, 8));
        Set(filtDoor, "openInt", false);
        sb.Flow.MarkRectDirty(filtDoor.OccupiedRect());
        sb.Flow.StepNowSynchronously(1);
        Check.Equal(true, Mathf.Abs(sb.Flow.Solver.Permeability[doorIdx] - 0.90f) < 0.01f && sb.Flow.Solver.FilterGrateMask[doorIdx] == 2,
            "Closed TM_AetherFilteringDoor passes pure mana (90%) and blocks 100% of all 4 impurities (mask=2)");
        sb.Map.thingGrid.Deregister(filtDoor);
        sb.Flow.UnregisterThing(filtDoor, filtDoor.OccupiedRect());

        ThingDef condDoorDef = MakeHeadlessThingDef("TM_AetherConductingDoor", typeof(Building_Door), 1, 1);
        var condDoor = (Building_Door)SpawnSandboxBuilding(sb, condDoorDef, new IntVec3(9, 0, 8));
        Set(condDoor, "openInt", false);
        sb.Flow.MarkRectDirty(condDoor.OccupiedRect());
        sb.Flow.StepNowSynchronously(1);
        Check.Equal(true, sb.Flow.Solver.Permeability[doorIdx] >= 0.95f && sb.Flow.Solver.FilterGrateMask[doorIdx] == 0,
            "Closed TM_AetherConductingDoor freely conducts mana currents (96% permeability)");
        sb.Map.thingGrid.Deregister(condDoor);
        sb.Flow.UnregisterThing(condDoor, condDoor.OccupiedRect());

        // Verify Odyssey Ship Hull Walls (GravshipHull, TM_BreachSealWall, OrbitalAncientFortifiedWall, and modded airtight walls)
        // have strict 0% mana permeability regardless of metallic stuff (even superconducting TM_Arcalleum), while ordinary vanilla walls do not!
        ThingDef arcalleumStuff = MakeHeadlessThingDef("TM_Arcalleum");
        ThingDef gravHullDef = MakeHeadlessThingDef("GravshipHull", typeof(Building), 1, 1);
        gravHullDef.passability = Traversability.Impassable;
        gravHullDef.fillPercent = 1f;
        gravHullDef.building = new BuildingProperties { isWall = true, isAirtight = true };

        Building arcHull = SpawnSandboxBuilding(sb, gravHullDef, new IntVec3(9, 0, 8));
        Set(arcHull, "stuffInt", arcalleumStuff);
        sb.Flow.MarkRectDirty(arcHull.OccupiedRect());
        sb.Flow.StepNowSynchronously(1);
        Check.Equal(0f, sb.Flow.Solver.Permeability[doorIdx],
            "Odyssey GravshipHull has 0% mana permeability even when crafted from superconducting TM_Arcalleum");
        sb.Map.thingGrid.Deregister(arcHull);
        sb.Flow.UnregisterThing(arcHull, arcHull.OccupiedRect());

        ThingDef breachSealDef = MakeHeadlessThingDef("TM_BreachSealWall", typeof(Building), 1, 1);
        breachSealDef.passability = Traversability.Impassable;
        breachSealDef.fillPercent = 1f;
        Building breachWall = SpawnSandboxBuilding(sb, breachSealDef, new IntVec3(9, 0, 8));
        sb.Flow.MarkRectDirty(breachWall.OccupiedRect());
        sb.Flow.StepNowSynchronously(1);
        Check.Equal(0f, sb.Flow.Solver.Permeability[doorIdx],
            "RWoM Odyssey TM_BreachSealWall has 0% mana permeability");
        sb.Map.thingGrid.Deregister(breachWall);
        sb.Flow.UnregisterThing(breachWall, breachWall.OccupiedRect());

        ThingDef moddedShipWallDef = MakeHeadlessThingDef("ModdedArmoredShipHull", typeof(Building), 1, 1);
        moddedShipWallDef.passability = Traversability.Impassable;
        moddedShipWallDef.fillPercent = 1f;
        moddedShipWallDef.building = new BuildingProperties { isWall = true, isAirtight = true };
        Check.Equal(true, MapComponent_AetherFlow.IsOdysseyShipHullWall(moddedShipWallDef),
            "Modded airtight ship wall (isWall=true, isAirtight=true) is recognized as 0% mana-impermeable");

        ThingDef vanillaWallDef = MakeHeadlessThingDef("Wall", typeof(Building), 1, 1);
        vanillaWallDef.passability = Traversability.Impassable;
        vanillaWallDef.fillPercent = 1f;
        vanillaWallDef.building = new BuildingProperties { isWall = true, isStuffableAirtight = true, isAirtight = false };
        Check.Equal(false, MapComponent_AetherFlow.IsOdysseyShipHullWall(vanillaWallDef),
            "Ordinary vanilla Wall (isStuffableAirtight=true, isAirtight=false) preserves material-dependent permeability");

        // Verify Odyssey VacBarrier (Building_VacBarrier, AlwaysOpen == true!) & AncientBlastDoor / airtight ship airlocks:
        ThingDef vacBarrierDef = MakeHeadlessThingDef("VacBarrier", typeof(Building_VacBarrier), 1, 1);
        vacBarrierDef.building = new BuildingProperties { isAirtight = true };
        var vacPwr = new CompPowerTrader { props = new CompProperties_Power { compClass = typeof(CompPowerTrader) } };
        var vacBarrier = (Building_VacBarrier)SpawnSandboxBuilding(sb, vacBarrierDef, new IntVec3(9, 0, 8), [vacPwr]);
        Set(vacPwr, "powerOnInt", true);
        Set(vacBarrier, "openInt", true); // VacBarrier is AlwaysOpen == true for free pawn passage!
        sb.Flow.MarkRectDirty(vacBarrier.OccupiedRect());
        sb.Flow.StepNowSynchronously(1);
        Check.Equal(0f, sb.Flow.Solver.Permeability[doorIdx],
            "Powered Odyssey VacBarrier has 0% mana permeability even while AlwaysOpen == true for pawn passage");

        Set(vacPwr, "powerOnInt", false);
        AetherTopology_DoorSignal_Patch.Postfix(vacBarrier, "PowerTurnedOff");
        sb.Flow.StepNowSynchronously(1);
        Check.Equal(true, sb.Flow.Solver.Permeability[doorIdx] > 0.90f,
            "Unpowered Odyssey VacBarrier drops ultrasonic field and vents mana (94% permeability)");

        Set(vacPwr, "powerOnInt", true);
        AetherTopology_DoorSignal_Patch.Postfix(vacBarrier, "PowerTurnedOn");
        sb.Flow.StepNowSynchronously(1);
        Check.Equal(0f, sb.Flow.Solver.Permeability[doorIdx],
            "Re-powered Odyssey VacBarrier immediately re-seals to 0% mana permeability");
        sb.Map.thingGrid.Deregister(vacBarrier);
        sb.Flow.UnregisterThing(vacBarrier, vacBarrier.OccupiedRect());

        ThingDef blastDoorDef = MakeHeadlessThingDef("AncientBlastDoor", typeof(Building_Door), 1, 1);
        blastDoorDef.building = new BuildingProperties { isAirtight = true };
        var blastDoor = (Building_Door)SpawnSandboxBuilding(sb, blastDoorDef, new IntVec3(9, 0, 8));
        Set(blastDoor, "openInt", false);
        sb.Flow.MarkRectDirty(blastDoor.OccupiedRect());
        sb.Flow.StepNowSynchronously(1);
        Check.Equal(0f, sb.Flow.Solver.Permeability[doorIdx],
            "Closed Odyssey AncientBlastDoor / airtight ship airlock has 0% mana permeability");
        Set(blastDoor, "openInt", true);
        sb.Flow.MarkRectDirty(blastDoor.OccupiedRect());
        sb.Flow.StepNowSynchronously(1);
        Check.Equal(true, sb.Flow.Solver.Permeability[doorIdx] > 0.90f,
            "Open Odyssey AncientBlastDoor vents while doorway is open");
        sb.Map.thingGrid.Deregister(blastDoor);
        sb.Flow.UnregisterThing(blastDoor, blastDoor.OccupiedRect());

        ThingDef vanillaDoorDef = MakeHeadlessThingDef("Door", typeof(Building_Door), 1, 1);
        vanillaDoorDef.building = new BuildingProperties { isStuffableAirtight = true, isAirtight = false };
        Check.Equal(false, MapComponent_AetherFlow.IsOdysseyAirtightAirlockDoor(vanillaDoorDef),
            "Ordinary vanilla Door (isStuffableAirtight=true, isAirtight=false) is not treated as a 0% orbital airlock");

        // Verify Combat Extended double-walled embrasures (2-wide granite CE_Embrasure) pass strong aether currents
        // while a solid 2-wide granite wall continues to attenuate flow.
        ThingDef graniteStuff = MakeHeadlessThingDef("BlocksGranite");
        graniteStuff.stuffProps = new StuffProperties { categories = [new StuffCategoryDef { defName = "Stony" }] };
        ThingDef embrasureDef = MakeHeadlessThingDef("CE_Embrasure", typeof(Building), 1, 1);
        embrasureDef.passability = Traversability.Impassable;
        embrasureDef.fillPercent = 0.75f;
        embrasureDef.building = new BuildingProperties { isWall = true, isAirtight = false };
        Check.Equal(true, MapComponent_AetherFlow.IsPermeableEmbrasure(embrasureDef),
            "Combat Extended CE_Embrasure recognized as permeable firing-slit wall");

        var embA = SpawnSandboxBuilding(sb, embrasureDef, new IntVec3(9, 0, 8));
        var embB = SpawnSandboxBuilding(sb, embrasureDef, new IntVec3(10, 0, 8));
        Set(embA, "stuffInt", graniteStuff);
        Set(embB, "stuffInt", graniteStuff);
        sb.Flow.MarkRectDirty(embA.OccupiedRect());
        sb.Flow.MarkRectDirty(embB.OccupiedRect());
        sb.Flow.StepNowSynchronously(1);
        int embIdxA = sb.Flow.Solver.CellToIndex(9, 8);
        int embIdxB = sb.Flow.Solver.CellToIndex(10, 8);
        Check.Equal(true, Mathf.Abs(sb.Flow.Solver.Permeability[embIdxA] - 0.82f) < 0.01f
            && Mathf.Abs(sb.Flow.Solver.Permeability[embIdxB] - 0.82f) < 0.01f,
            $"Granite CE_Embrasure reports 82% permeability (got {sb.Flow.Solver.Permeability[embIdxA]:F2}, {sb.Flow.Solver.Permeability[embIdxB]:F2})");
        for (int step = 0; step < 35; step++)
        {
            int wIdx = sb.Flow.Solver.CellToIndex(8, 8);
            sb.Flow.Solver.SetDensityImmediate(wIdx, 1.60f);
            sb.Flow.Solver.AddVelocityImmediate(wIdx, 0.30f, 0f);
            sb.Flow.StepNowSynchronously(1);
        }
        LocalAetherCellSample eastDoubleEmb = sb.Flow.SampleCell(new IntVec3(11, 0, 8));
        Check.Equal(true, eastDoubleEmb.Density > 0.30f,
            $"Double-walled 2-wide CE_Embrasure passes strong aether flow (got {eastDoubleEmb.Density:F3})");
        sb.Map.thingGrid.Deregister(embA);
        sb.Map.thingGrid.Deregister(embB);
        sb.Flow.UnregisterThing(embA, embA.OccupiedRect());
        sb.Flow.UnregisterThing(embB, embB.OccupiedRect());

        // Double-check solid granite wall stays non-embrasure with low permeability.
        ThingDef solidStoneWall = MakeHeadlessThingDef("Wall", typeof(Building), 1, 1);
        solidStoneWall.passability = Traversability.Impassable;
        solidStoneWall.fillPercent = 1.0f;
        solidStoneWall.holdsRoof = true;
        solidStoneWall.building = new BuildingProperties { isWall = true, isAirtight = false };
        Check.Equal(false, MapComponent_AetherFlow.IsPermeableEmbrasure(solidStoneWall),
            "Solid Wall is not treated as a permeable embrasure");

        // Build a sealed 5x5 GravshipHull cabin (11..15, 2..6) with a powered AlwaysOpen VacBarrier entrance at (11, 0, 4)
        // and verify 0% mana loss into 15% outer space vacuum & 0% Void Haze ingress!
        var hullRoofArr = (RoofDef[])typeof(RoofGrid).GetField("roofGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(sb.Map.roofGrid)!;
        var shipRoof = new RoofDef { defName = "RoofConstructed_Gravship", isThickRoof = false };
        for (int z = 2; z <= 6; z++)
        {
            for (int x = 11; x <= 15; x++)
            {
                hullRoofArr[sb.Map.cellIndices.CellToIndex(x, z)] = shipRoof;
                if (x == 11 && z == 4)
                {
                    var cabinVacPwr = new CompPowerTrader { props = new CompProperties_Power { compClass = typeof(CompPowerTrader) } };
                    var cabinVac = (Building_VacBarrier)SpawnSandboxBuilding(sb, vacBarrierDef, new IntVec3(x, 0, z), [cabinVacPwr]);
                    Set(cabinVacPwr, "powerOnInt", true);
                    Set(cabinVac, "openInt", true);
                }
                else if (x == 11 || x == 15 || z == 2 || z == 6)
                {
                    Building hw = SpawnSandboxBuilding(sb, gravHullDef, new IntVec3(x, 0, z));
                    Set(hw, "stuffInt", arcalleumStuff);
                }
                else
                {
                    int inIdx = sb.Flow.Solver.CellToIndex(x, z);
                    sb.Flow.Solver.SetDensityImmediate(inIdx, 1.10f);
                    for (int s = 0; s < 4; s++) sb.Flow.Solver.ConsumeImpurityImmediate(inIdx, s, 10f);
                }
            }
        }
        sb.Flow.MarkFullTopologyDirty();
        for (int step = 0; step < 20; step++)
        {
            for (int z = 1; z <= 7; z++)
            {
                int outIdx = sb.Flow.Solver.CellToIndex(10, z);
                sb.Flow.Solver.SetDensityImmediate(outIdx, 0.15f); // 15% cosmic vacuum outside hull
                sb.Flow.Solver.AddImpurityImmediate(outIdx, TMAetherImpurityRegistry.SlotVoidHaze, 0.90f);
                sb.Flow.Solver.AddVelocityImmediate(outIdx, 0.35f, 0f);
            }
            sb.Flow.StepNowSynchronously(1);
        }
        LocalAetherCellSample shipCabinSample = sb.Flow.SampleCell(new IntVec3(13, 0, 4));
        Check.Equal(true, shipCabinSample.Density > 1.08f && shipCabinSample.Impurity3 < 0.0001f,
            $"GravshipHull cabin retains 110% internal mana in 15% space vacuum and blocks 100% of external Void Haze (rho={shipCabinSample.Density:F3}, void={shipCabinSample.Impurity3:F5})");

        // Verify distinct streamline color bands across density regimes, conduits, and all 4 impurities
        Check.Equal(AetherStreamlineRenderer.BandVacuumIndigo,
            AetherStreamlineRenderer.EvaluateLocalStreamBand(new LocalAetherCellSample { Density = 0.20f }, AetherOverlaySubMode.FlowAndDensity),
            "Depleted <45% stream uses Vacuum Indigo band");
        Check.Equal(AetherStreamlineRenderer.BandLowSapphire,
            AetherStreamlineRenderer.EvaluateLocalStreamBand(new LocalAetherCellSample { Density = 0.65f }, AetherOverlaySubMode.FlowAndDensity),
            "Calm 45-80% stream uses Low Sapphire band");
        Check.Equal(AetherStreamlineRenderer.BandPureCyan,
            AetherStreamlineRenderer.EvaluateLocalStreamBand(new LocalAetherCellSample { Density = 1.00f }, AetherOverlaySubMode.FlowAndDensity),
            "Normal pure mana stream uses Pure Cyan band");
        Check.Equal(AetherStreamlineRenderer.BandLeylineViolet,
            AetherStreamlineRenderer.EvaluateLocalStreamBand(new LocalAetherCellSample { Density = 1.35f }, AetherOverlaySubMode.FlowAndDensity),
            "Concentrated leyline crest uses Leyline Violet band");
        Check.Equal(AetherStreamlineRenderer.BandSurgeSolarGold,
            AetherStreamlineRenderer.EvaluateLocalStreamBand(new LocalAetherCellSample { Density = 1.85f }, AetherOverlaySubMode.FlowAndDensity),
            "Overcharged sanctum surge uses Solar Gold band");
        Check.Equal(AetherStreamlineRenderer.BandNecroticEmerald,
            AetherStreamlineRenderer.EvaluateLocalStreamBand(new LocalAetherCellSample { Density = 1.0f, Impurity0 = 0.22f }, AetherOverlaySubMode.FlowAndDensity),
            "Necrotic miasma stream uses Toxic Emerald band");
        Check.Equal(AetherStreamlineRenderer.BandWildMagenta,
            AetherStreamlineRenderer.EvaluateLocalStreamBand(new LocalAetherCellSample { Density = 1.0f, Impurity1 = 0.18f }, AetherOverlaySubMode.FlowAndDensity),
            "Wild Surge / Crucible exhaust stream uses Electric Magenta band");
        Check.Equal(AetherStreamlineRenderer.BandAnimaTealGold,
            AetherStreamlineRenderer.EvaluateLocalStreamBand(new LocalAetherCellSample { Density = 1.2f, Impurity2 = 0.16f }, AetherOverlaySubMode.FlowAndDensity),
            "Anima Grace stream uses Mint-Gold band");
        Check.Equal(AetherStreamlineRenderer.BandVoidCrimson,
            AetherStreamlineRenderer.EvaluateLocalStreamBand(new LocalAetherCellSample { Density = 1.0f, Impurity3 = 0.20f }, AetherOverlaySubMode.FlowAndDensity),
            "Void Haze stream uses Crimson band");
        Check.Equal(AetherStreamlineRenderer.BandDuctAmber,
            AetherStreamlineRenderer.EvaluateLocalStreamBand(new LocalAetherCellSample { Density = 1.0f, HasPipeConduit = true }, AetherOverlaySubMode.FlowAndDensity),
            "Pure pipe conduit / duct cell uses Amber-Copper band");
    }

    private static void SelectivePumpConduitNetworkOutletReservoirCrystallizerAndScribe(RuntimeFixture f)
    {
        using var sb = new AetherSandbox(24, 20);
        sb.Flow.Solver.EnableNaturalStreamFilaments = false;

        ThingDef conduitDef = MakeHeadlessThingDef("TM_AetherConduit", typeof(Building), 1, 1);
        ThingDef pumpDef = MakeHeadlessThingDef("TM_AetherPump", typeof(Building), 1, 1);
        var pumpProps = new CompProperties_AetherPump { transferRatePerStep = 0.45f, maxTargetDensity = 2.45f };
        ThingDef outletDef = MakeHeadlessThingDef("TM_AetherOutlet", typeof(Building), 1, 1);
        var outletProps = new CompProperties_AetherOutlet { maxDischargePerStep = 1.60f };
        ThingDef crystDef = MakeHeadlessThingDef("TM_AetherCrystallizer", typeof(Building), 2, 2);
        var crystProps = new CompProperties_AetherCrystallizer { unitsPerCrystal = 2.0f, maxAcceptPerStep = 1.50f };
        ThingDef resDef = MakeHeadlessThingDef("TM_AetherReservoir", typeof(Building), 1, 1);
        var resProps = new CompProperties_AetherReservoir { maxStoredAether = 50f, transferPerStep = 0.40f };

        // 1.Selective Pump (#4) at (4,10) -> Conduit (#5) (5,10)..(9,10) -> Crystallizer (#9, 2x2) at (10,10)
        var pumpComp = new CompAetherPump { props = pumpProps };
        Building pumpBldg = SpawnSandboxBuilding(sb, pumpDef, new IntVec3(4, 0, 10), [pumpComp]);
        pumpComp.parent = pumpBldg;

        for (int x = 5; x <= 9; x++)
            SpawnSandboxBuilding(sb, conduitDef, new IntVec3(x, 0, 10));

        var crystComp = new CompAetherCrystallizer { props = crystProps };
        Building crystBldg = SpawnSandboxBuilding(sb, crystDef, new IntVec3(10, 0, 10), [crystComp]);
        crystComp.parent = crystBldg;

        AetherPipeNetwork? net = sb.Flow.GetPipeNetworkFor(pumpBldg);
        Check.NotNull(net, "Pump connected to AetherPipeNetwork");
        Check.Equal(net, sb.Flow.GetPipeNetworkFor(crystBldg), "2x2 Crystallizer shares same AetherPipeNetwork via conduit chain");

        // Pollute intake cell (4,10) with BOTH Necrotic Miasma (0.80) AND Wild Surge (0.85), select WildSurge ONLY on Pump!
        pumpComp.SelectedFluid = AetherFluidSelection.WildSurge;
        int intakeIdx = sb.Flow.Solver.CellToIndex(4, 10);
        sb.Flow.Solver.AddImpurityImmediate(intakeIdx, TMAetherImpurityRegistry.SlotNecrotic, 0.80f);
        sb.Flow.Solver.AddImpurityImmediate(intakeIdx, TMAetherImpurityRegistry.SlotWildSurge, 0.90f);
        float necroBefore = sb.Flow.SampleCell(new IntVec3(4, 0, 10)).Impurity0;

        for (int i = 0; i < 6; i++)
            pumpComp.TickFluidStep(sb.Flow, sb.Flow.Solver);

        LocalAetherCellSample afterPump = sb.Flow.SampleCell(new IntVec3(4, 0, 10));
        Check.Equal(true, Mathf.Abs(afterPump.Impurity0 - necroBefore) < 0.001f, "Selective Pump set to WildSurge ignores Necrotic Miasma");
        Check.Equal(true, afterPump.Impurity1 < 0.35f, "Selective Pump extracted Wild Surge from workshop air");
        Check.Equal(true, crystComp.IsFormingCrystal, "Crystallizer starts 1-day crystal formation instead of spawning instantaneously");
        Check.Equal(0, crystComp.TotalCrystalsProduced, "Crystallizer has not spawned crystal before 1-day timer finishes");
        Check.Equal(0f, crystComp.AcceptFluidFromPipe(TMAetherImpurityRegistry.SlotWildSurge, 1f), "Crystallizer rejects extra fluid while forming crystal");

        crystComp.StepFormation(30000);
        Check.Equal(0, crystComp.TotalCrystalsProduced, "Crystal still forming at 12 hours");
        Check.Equal(true, Mathf.Abs(crystComp.FormationProgress01 - 0.5f) < 0.01f, "Formation progress is 50% at 30,000 ticks");

        crystComp.StepFormation(30000);
        Check.Equal(false, crystComp.IsFormingCrystal, "Crystallizer exits forming state after 60,000 ticks");
        Check.Equal(1, crystComp.TotalCrystalsProduced, "Crystallizer condensed pumped Wild Surge into solid crystal after 1 in-game day");
        Check.Equal("TM_ManaCrystal_Wild", crystComp.LastProducedCrystalDefName, "Crystallizer produced TM_ManaCrystal_Wild");

        // 2. Connect Reservoir (#7) at (8,11) & Outlet (#6) at (9,11) to the same conduit line, test PureManaOnly routing to Outlet
        crystComp.TargetFilter = AetherFluidSelection.NecroticMiasma; // Crystallizer won't take pure mana now
        var resComp = new CompAetherReservoir { props = resProps, Mode = AetherReservoirMode.VentOut }; // Reservoir won't absorb
        Building resBldg = SpawnSandboxBuilding(sb, resDef, new IntVec3(8, 0, 11), [resComp]);
        resComp.parent = resBldg;

        var outletComp = new CompAetherOutlet { props = outletProps };
        Building outletBldg = SpawnSandboxBuilding(sb, outletDef, new IntVec3(15, 0, 10), [outletComp]);
        outletComp.parent = outletBldg;
        for (int x = 12; x <= 14; x++)
            SpawnSandboxBuilding(sb, conduitDef, new IntVec3(x, 0, 10));

        sb.Flow.Solver.SetDensityImmediate(sb.Flow.Solver.CellToIndex(15, 10), 0.10f);
        sb.Flow.Solver.SetDensityImmediate(intakeIdx, 2.00f);
        pumpComp.SelectedFluid = AetherFluidSelection.PureManaOnly;
        for (int i = 0; i < 6; i++)
            pumpComp.TickFluidStep(sb.Flow, sb.Flow.Solver);

        Check.Equal(true, sb.Flow.SampleCell(new IntVec3(15, 0, 10)).Density > 0.30f,
            "Pump -> Conduit -> Outlet discharges pure mana at remote outlet cell");

        // 3. Scribe persistence of Pump, Reservoir & Crystallizer state
        var prevCulture = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        try
        {
            crystComp.PurgeChamber();
            crystComp.TargetFilter = AetherFluidSelection.AnimaGrace;
            crystComp.AcceptFluidFromPipe(TMAetherImpurityRegistry.SlotAnimaGrace, 1.25f);

            string tmpFile = Path.Combine(f.WorkingDirectory, "aether_pipe_comps_scribe.xml");
            try
            {
                Scribe.saver.InitSaving(tmpFile, "PipeCompsTest");
                pumpComp.PostExposeData();
                crystComp.PostExposeData();
                Scribe.saver.FinalizeSaving();
            }
            finally { Scribe.ForceStop(); }

            var loadedPump = new CompAetherPump { props = pumpProps };
            var loadedCryst = new CompAetherCrystallizer { props = crystProps };
            try
            {
                Scribe.loader.InitLoading(tmpFile);
                loadedPump.PostExposeData();
                loadedCryst.PostExposeData();
                Scribe.loader.FinalizeLoading();
            }
            finally { Scribe.ForceStop(); }

            Check.Equal(AetherFluidSelection.PureManaOnly, loadedPump.SelectedFluid, "Pump SelectedFluid persisted via Scribe");
            Check.Equal(AetherFluidSelection.AnimaGrace, loadedCryst.TargetFilter, "Crystallizer TargetFilter persisted via Scribe");
            Check.Equal(TMAetherImpurityRegistry.SlotAnimaGrace, loadedCryst.ActiveBatchSlot, "Crystallizer ActiveBatchSlot persisted via Scribe");
            Check.Equal(true, Mathf.Abs(loadedCryst.AccumulatedUnits - 1.25f) < 0.01f, "Crystallizer AccumulatedUnits persisted via Scribe");

            // Also verify 1-day formation state persists across Scribe save/load
            crystComp.PurgeChamber();
            crystComp.TargetFilter = AetherFluidSelection.Any;
            crystComp.AcceptFluidFromPipe(TMAetherImpurityRegistry.SlotVoidHaze, 2.0f);
            crystComp.AcceptFluidFromPipe(TMAetherImpurityRegistry.SlotVoidHaze, 1.0f);
            Check.Equal(true, crystComp.IsFormingCrystal, "Void Haze crystallizer entered forming state");
            crystComp.StepFormation(20000);
            string tmpFormFile = Path.Combine(f.WorkingDirectory, "aether_cryst_forming_scribe.xml");
            try
            {
                Scribe.saver.InitSaving(tmpFormFile, "CrystFormTest");
                crystComp.PostExposeData();
                Scribe.saver.FinalizeSaving();
            }
            finally { Scribe.ForceStop(); }
            var loadedFormCryst = new CompAetherCrystallizer { props = crystProps };
            try
            {
                Scribe.loader.InitLoading(tmpFormFile);
                loadedFormCryst.PostExposeData();
                Scribe.loader.FinalizeLoading();
            }
            finally { Scribe.ForceStop(); }
            Check.Equal(true, loadedFormCryst.IsFormingCrystal, "IsFormingCrystal persisted via Scribe");
            Check.Equal(40000, loadedFormCryst.FormationTicksRemaining, "FormationTicksRemaining persisted via Scribe");
            Check.Equal(TMAetherImpurityRegistry.SlotVoidHaze, loadedFormCryst.FormationFluidSlot, "FormationFluidSlot persisted via Scribe");
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = prevCulture;
        }
    }

    private static void ManaCrucibleSpeedBonusNonStackingExhaustAltCrystalsSafeEjectAndMortarShells(RuntimeFixture f)
    {
        _ = f;
        StatDef? prevStat = StatDefOf.WorkTableWorkSpeedFactor;
        StatDefOf.WorkTableWorkSpeedFactor ??= new StatDef { defName = "WorkTableWorkSpeedFactor", parts = new List<StatPart>() };
        try
        {
        StatPart_ManaCrucible.EnsureRegistered();
        using var sb = new AetherSandbox(22, 22);
        sb.Flow.Solver.EnableNaturalStreamFilaments = false;

        ThingDef benchDef = MakeHeadlessThingDef("ElectricSmithy_Test", typeof(Building_WorkTable), 2, 1);
        benchDef.building = new BuildingProperties();
        Building nearBench = SpawnSandboxBuilding(sb, benchDef, new IntVec3(10, 0, 12));
        Building farBench = SpawnSandboxBuilding(sb, benchDef, new IntVec3(20, 0, 20));

        ThingDef crucDef = MakeHeadlessThingDef("TM_ManaCrucible", typeof(Building), 1, 1);
        var crucProps = new CompProperties_ManaCrucible { effectRadius = 5.9f };
        var cruc1 = new CompManaCrucible { props = crucProps };
        Building crucBldg1 = SpawnSandboxBuilding(sb, crucDef, new IntVec3(10, 0, 10), [cruc1]);
        cruc1.parent = crucBldg1;

        var part = StatDefOf.WorkTableWorkSpeedFactor?.parts?.OfType<StatPart_ManaCrucible>().FirstOrDefault();
        Check.NotNull(part, "StatPart_ManaCrucible registered on WorkTableWorkSpeedFactor");

        // 1. Unfueled Crucible gives +0%
        float valUnfueled = 1.0f;
        part!.TransformValue(StatRequest.For(nearBench), ref valUnfueled);
        Check.Equal(true, Mathf.Abs(valUnfueled - 1.0f) < 0.001f, "Unfueled Mana Crucible grants +0% speed");

        // 2. Pure Mana Crystal grants +300% (+3.00f -> 4.00f total) to nearby bench, +0% to far bench, and does NOT stack with 2nd crucible!
        cruc1.LoadCrystalsDirect(AetherCrucibleFuelMode.Pure, 1.0f);
        float valNear = 1.0f;
        part.TransformValue(StatRequest.For(nearBench), ref valNear);
        Check.Equal(true, Mathf.Abs(valNear - 4.0f) < 0.01f, $"Pure Mana Crucible grants +300% speed (1.0 -> 4.0, got {valNear:F2})");

        float valFar = 1.0f;
        part.TransformValue(StatRequest.For(farBench), ref valFar);
        Check.Equal(true, Mathf.Abs(valFar - 1.0f) < 0.01f, "Workbench outside 5.9 radius unaffected");

        var cruc2 = new CompManaCrucible { props = crucProps };
        Building crucBldg2 = SpawnSandboxBuilding(sb, crucDef, new IntVec3(11, 0, 10), [cruc2]);
        cruc2.parent = crucBldg2;
        cruc2.LoadCrystalsDirect(AetherCrucibleFuelMode.Pure, 1.0f);

        float valTwoCrucibles = 1.0f;
        part.TransformValue(StatRequest.For(nearBench), ref valTwoCrucibles);
        Check.Equal(true, Mathf.Abs(valTwoCrucibles - 4.0f) < 0.01f, "Two Pure Mana Crucibles do NOT stack (+300% cap)");

        // 3. Approved 11-A Exhaust: Pure Mana Crucible emits Wild Surge slag into workshop air & burns 1 crystal / 60,000 ticks!
        sb.Flow.StepNowSynchronously(10);
        Check.Equal(true, sb.Flow.SampleCell(new IntVec3(10, 0, 10)).Impurity1 > 0.04f,
            "11-A: Pure Mana Crucible emits polluted Wild Surge exhaust while operating");

        for (int t = 0; t < 30000; t++)
            cruc1.CompTick(); // 0.5 day = 0.5 crystal consumed
        Check.Equal(true, Mathf.Abs(cruc1.RemainingCrystals - 0.50f) < 0.02f, "Pure Mana Crucible consumes 1.0 crystal per 60,000 ticks");

        // 4. Approved 12-1 Alternative Fuels & Strict Anti-Transmutation Ejection Check!
        cruc2.SetFuelMode(AetherCrucibleFuelMode.Wild, ejectMismatchedWholeCrystals: true);
        Check.Equal("TM_ManaCrystal_Pure", cruc2.LastEjectedCrystalDefName, "Switching away from Pure ejects Pure crystal");
        Check.Equal(1, cruc2.LastEjectedCrystalCount, "Exact whole crystal count ejected");

        cruc2.LoadCrystalsDirect(AetherCrucibleFuelMode.Wild, 2.0f);
        float valOverclock = 1.0f;
        part.TransformValue(StatRequest.For(nearBench), ref valOverclock);
        Check.Equal(true, Mathf.Abs(valOverclock - 5.0f) < 0.01f, "12-1: Wild Crystal overclock grants +400% speed (1.0 -> 5.0)");

        // Switching from Wild (2 crystals) back to Pure MUST eject TM_ManaCrystal_Wild (NOT Pure!)
        cruc2.SetFuelMode(AetherCrucibleFuelMode.Pure, ejectMismatchedWholeCrystals: true);
        Check.Equal("TM_ManaCrystal_Wild", cruc2.LastEjectedCrystalDefName, "Anti-transmutation: ejecting Wild fuel returns TM_ManaCrystal_Wild, never Pure");
        Check.Equal(2, cruc2.LastEjectedCrystalCount, "Ejected exact 2 Wild crystals");
        Check.Equal(true, cruc2.RemainingCrystals < 0.001f, "Crucible fuel emptied after eject");

        // Void crystal boosts nearby magical structure efficiency by +35%
        Settings.Instance!.hardcoreAetherConservation = false;
        sb.Flow.Solver.SetDensityImmediate(sb.Flow.Solver.CellToIndex(11, 11), 1.00f);
        float baseStructEff = sb.Flow.EvaluateOrConsumeStructureAetherFactor(new IntVec3(11, 0, 11), 0.1f);
        cruc2.LoadCrystalsDirect(AetherCrucibleFuelMode.Void, 1.0f);
        float voidStructEff = sb.Flow.EvaluateOrConsumeStructureAetherFactor(new IntVec3(11, 0, 11), 0.1f);
        Check.Equal(true, Mathf.Abs((voidStructEff - baseStructEff) - 0.35f) < 0.02f, "12-1: Void Crystal boosts nearby arcane circle/golem efficiency by +35%");

        // 5. Approved 12-2 Aether Mortar Shell Detonation (Necrotic cloud + Anima purifying blast)
        IntVec3 blastPos = new IntVec3(16, 0, 16);
        AetherShellUtility.DetonateAetherPayload(sb.Map, blastPos, TMAetherImpurityRegistry.SlotNecrotic, 4.2f, 0.90f);
        Check.Equal(true, sb.Flow.SampleCell(blastPos).Impurity0 > 0.70f, "12-2: Necrotic Miasma shell blankets target zone in Necrotic Miasma");

        AetherShellUtility.DetonateAetherPayload(sb.Map, blastPos, TMAetherImpurityRegistry.SlotAnimaGrace, 4.6f, 0.92f);
        LocalAetherCellSample purified = sb.Flow.SampleCell(blastPos);
        Check.Equal(true, purified.Impurity0 < 0.15f && purified.Impurity2 > 0.70f,
            "12-2: Anima Purifying shell scrubs Necrotic Miasma and saturates impact zone with Anima Grace");

        // 6. Master Disable Switch (enableAetherFlow = false): shuts down Crucible, Research, Build Designators, and Recipes!
        var mockEngResearch = new ResearchProjectDef { defName = "TM_AetherEngineering" };
        var mockRecipe = new RecipeDef { defName = "TM_MakeShell_WildSurge" };
        Settings.Instance.enableAetherFlow = false;
        AetherFlowToggleUtility.NotifySettingSyncIfNeeded();
        Check.Equal(false, AetherFlowToggleUtility.IsEnabled, "Master switch disables AetherFlowToggleUtility.IsEnabled");
        Check.Equal(false, cruc1.IsBurningCrystal, "Disabled Aether Flow pauses Mana Crucible burning");

        float valDisabled = 1.0f;
        part.TransformValue(StatRequest.For(nearBench), ref valDisabled);
        Check.Equal(true, Mathf.Abs(valDisabled - 1.0f) < 0.001f, "Disabled Aether Flow removes Mana Crucible speed bonus");

        bool canStart = true;
        AetherFlow_ResearchCanStartNow_Patch.Postfix(mockEngResearch, ref canStart);
        Check.Equal(false, canStart, "Disabled Aether Flow blocks TM_AetherEngineering CanStartNow");

        var visibleList = new List<ResearchProjectDef> { mockEngResearch };
        AetherFlow_VisibleResearchProjects_Patch.Postfix(ref visibleList);
        Check.Equal(0, visibleList.Count, "Disabled Aether Flow hides TM_AetherEngineering from VisibleResearchProjects");

        var unlockedList = new List<Def> { crucDef, benchDef };
        AetherFlow_ResearchUnlockedDefs_Patch.Postfix(ref unlockedList);
        Check.Equal(1, unlockedList.Count, "Disabled Aether Flow strips Aether defs from ResearchProjectDef.UnlockedDefs");

        bool recAvail = true;
        AetherFlow_RecipeAvailableNow_Patch.Postfix(mockRecipe, ref recAvail);
        Check.Equal(false, recAvail, "Disabled Aether Flow disables Aether recipes via AvailableNow");

        Settings.Instance.enableAetherFlow = true;
        AetherFlowToggleUtility.NotifySettingSyncIfNeeded();
        float valReenabled = 1.0f;
        part.TransformValue(StatRequest.For(nearBench), ref valReenabled);
        Check.Equal(true, valReenabled > 3.9f, "Re-enabling Aether Flow immediately restores Mana Crucible bonus");
        }
        finally
        {
            StatDefOf.WorkTableWorkSpeedFactor = prevStat;
        }
    }

    private static void MassSpellcastingSquadVortexInflowWallOcclusionAndHardcoreRoomDepletion(RuntimeFixture f)
    {
        using var sb = new AetherSandbox(28, 24);
        sb.Flow.Solver.EnableNaturalStreamFilaments = false;

        // Uniform 1.00f calm baseline across the 28x24 battlefield so mass-casting flow dynamics are measured cleanly
        MapComponent_AetherFlow.ExternalWindProvider = (_, _) => Vector2.zero;
        for (int i = 0; i < sb.Flow.Solver.CellCount; i++)
        {
            sb.Flow.Solver.SetDensityImmediate(i, 1.00f);
        }

        // Build a sealed roofed Blocking Wall (#2:D2) vault at (4,7)..(8,14) RIGHT NEXT TO the mage squad at x=10!
        ThingDef blockWallDef = MakeHeadlessThingDef("TM_AetherBlockingWall", typeof(Building), 1, 1);
        blockWallDef.passability = Traversability.Impassable;
        blockWallDef.fillPercent = 1f;
        var roofArr = (RoofDef[])typeof(RoofGrid).GetField("roofGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(sb.Map.roofGrid)!;
        var constructedRoof = new RoofDef { defName = "RoofConstructed_MassTest", isThickRoof = false };

        for (int z = 7; z <= 14; z++)
        {
            for (int x = 4; x <= 8; x++)
            {
                roofArr[sb.Map.cellIndices.CellToIndex(x, z)] = constructedRoof;
                if (x == 4 || x == 8 || z == 7 || z == 14)
                    SpawnSandboxBuilding(sb, blockWallDef, new IntVec3(x, 0, z));
            }
        }
        sb.Flow.MarkFullTopologyDirty();

        // Create a squad of 6 mage pawns lined up at x=10, z=8..13 firing eastward toward enemy cluster at (20, 10)
        var squad = new List<Pawn>(6);
        for (int m = 0; m < 6; m++)
        {
            Pawn p = PawnWithComps(true, false).pawn;
            p.SetPositionDirect(new IntVec3(10, 0, 8 + m));
            Set(p, "mapIndexOrState", (sbyte)0);
            squad.Add(p);
        }

        TMAbilityDef fireball = f.AddAbility("TM_Fireball_MassTest");
        fireball.manaCost = 0.32f;
        TMAbilityDef lightning = f.AddAbility("TM_LightningBolt_MassTest");
        lightning.manaCost = 0.28f;
        TMAbilityDef deathBolt = f.AddAbility("TM_DeathBolt_MassTest");
        deathBolt.manaCost = 0.30f;
        TMAbilityDef shadowBolt = f.AddAbility("TM_ShadowBolt_MassTest");
        shadowBolt.manaCost = 0.25f;
        TMAbilityDef[] spellRotation = [fireball, lightning, fireball, deathBolt, shadowBolt, lightning];

        float vaultDensityBefore = sb.Flow.SampleCell(new IntVec3(6, 0, 10)).Density;

        // 1. Mass Salvo: 6 mages x 5 volleys = 30 combat spells cast with interleaved fluid steps!
        IntVec3 enemyTarget = new IntVec3(20, 0, 10);
        for (int volley = 0; volley < 5; volley++)
        {
            for (int m = 0; m < squad.Count; m++)
            {
                sb.Flow.RecordSpellCastRipple(squad[m], enemyTarget + new IntVec3(0, 0, (m % 3) - 1), spellRotation[m].manaCost, spellRotation[m]);
            }
            sb.Flow.StepNowSynchronously(1);
        }

        // Verify A: Firing line (10, 10) experienced deep local ambient mana depletion crater (< 0.28f)!
        LocalAetherCellSample crater = sb.Flow.SampleCell(new IntVec3(10, 0, 10));
        Check.Equal(true, crater.Density < 0.28f,
            $"Mass spellcasting by 6-mage squad craters local ambient mana (<28%, got {crater.Density:F3})");

        // Verify B: Surrounding mana physically rushes INWARD toward the depleted firing line (east of casters at x=13 flows west: VelocityX < -0.025f)!
        LocalAetherCellSample eastInflow = sb.Flow.SampleCell(new IntVec3(13, 0, 10));
        Check.Equal(true, eastInflow.VelocityX < -0.025f,
            $"Surrounding ambient mana flows inward toward mass-casting crater (vx={eastInflow.VelocityX:F4})");

        // Verify C: Cumulative Wild Aether (> 25%) + Necrotic/Void residue built up across firing line AND target impact zone!
        Check.Equal(true, crater.Impurity1 > 0.25f,
            $"Mass combat spellcasting (<0.45 MP spells) accumulates crackling Wild Aether turbulence (got {crater.Impurity1:F3})");
        LocalAetherCellSample impactSample = sb.Flow.SampleCell(enemyTarget);
        Check.Equal(true, impactSample.Impurity1 > 0.18f && impactSample.Impurity0 > 0.12f,
            $"Target impact zone accumulates multi-school spell shockwave residue (wild={impactSample.Impurity1:F3}, necro={impactSample.Impurity0:F3})");

        // Verify D: Sealed Blocking Wall (#2:D2) vault 2 cells away at (6, 10) suffered ZERO mana drain and ZERO miasma leakage!
        LocalAetherCellSample vaultAfter = sb.Flow.SampleCell(new IntVec3(6, 0, 10));
        Check.Equal(true, vaultAfter.Density >= vaultDensityBefore - 0.01f
            && vaultAfter.Impurity0 < 0.0001f && vaultAfter.Impurity1 < 0.0001f && vaultAfter.Impurity3 < 0.0001f,
            $"Blocking Wall vault right beside 30-spell mass battle has 0 drain & 0 miasma leak (rho={vaultAfter.Density:F3}, i1={vaultAfter.Impurity1:F4})");

        // Verify E: Default Tactical mode scales post-battle mana regen down in the depleted crater (< 0.45x)!
        Settings.Instance!.hardcoreAetherConservation = false;
        float craterRegenMult = sb.Flow.EvaluateOrConsumeMageRegenFactor(squad[2], 0.05f, out _);
        Check.Equal(true, craterRegenMult < 0.45f,
            $"Default mode throttles post-salvo mana regen inside depleted firing line crater (got {craterRegenMult:F2}x)");

        // 2. Hardcore 1:1 Depletion Mode: move all 6 mages INSIDE the sealed 3x6 vault interior (5..7, 8..13) and regenerate mana!
        Settings.Instance.hardcoreAetherConservation = true;
        for (int m = 0; m < squad.Count; m++)
        {
            squad[m].SetPositionDirect(new IntVec3(6, 0, 8 + m));
        }
        // Run 25 squad regen ticks + viscous fluid diffusion inside the sealed unventilated 18-cell room
        float lastSquadFactor = 1f;
        for (int tick = 0; tick < 25; tick++)
        {
            float sum = 0f;
            for (int m = 0; m < squad.Count; m++)
                sum += sb.Flow.EvaluateOrConsumeMageRegenFactor(squad[m], 0.08f, out _);
            lastSquadFactor = sum / squad.Count;
            sb.Flow.StepNowSynchronously(1);
        }
        float drainedVaultRho = sb.Flow.SampleCell(new IntVec3(6, 0, 10)).Density;
        Check.Equal(true, drainedVaultRho < 0.50f && lastSquadFactor < 0f,
            $"Hardcore 1:1 mode: 6 mages regenerating inside sealed room drain ambient mana below 50% threshold into dissipation (rho={drainedVaultRho:F3}, regen={lastSquadFactor:F2}x)");

        // Now connect an external Selective Pump (#4:B) -> Conduit (#5:A) under the Blocking Wall -> Pump Outlet (#6:C) inside the vault!
        ThingDef pumpDef = MakeHeadlessThingDef("TM_AetherPump", typeof(Building), 1, 1);
        var pumpComp = new CompAetherPump { props = new CompProperties_AetherPump { transferRatePerStep = 0.65f, maxTargetDensity = 2.40f }, SelectedFluid = AetherFluidSelection.PureManaOnly };
        SpawnSandboxBuilding(sb, pumpDef, new IntVec3(2, 0, 10), [pumpComp]);

        ThingDef conduitDef = MakeHeadlessThingDef("TM_AetherConduit", typeof(Building), 1, 1);
        for (int x = 3; x <= 5; x++)
            SpawnSandboxBuilding(sb, conduitDef, new IntVec3(x, 0, 10));

        ThingDef outletDef = MakeHeadlessThingDef("TM_AetherOutlet", typeof(Building), 1, 1);
        var outletComp = new CompAetherOutlet { props = new CompProperties_AetherOutlet { maxDischargePerStep = 1.80f } };
        SpawnSandboxBuilding(sb, outletDef, new IntVec3(6, 0, 10), [outletComp]);

        for (int step = 0; step < 16; step++)
        {
            sb.Flow.Solver.SetDensityImmediate(sb.Flow.Solver.CellToIndex(2, 10), 1.80f);
            sb.Flow.StepNowSynchronously(1);
        }
        float refilledVaultRho = sb.Flow.SampleCell(new IntVec3(6, 0, 10)).Density;
        float restoredMageRegen = sb.Flow.EvaluateOrConsumeMageRegenFactor(squad[2], 0.08f, out _);
        Check.Equal(true, refilledVaultRho > 0.60f && restoredMageRegen > 0.60f,
            $"Pump -> Conduit -> Outlet replenishes sealed squad room above 50% & restores positive mana regen (rho={refilledVaultRho:F2}, regen={restoredMageRegen:F2}x)");
    }

    private static void TacticalPocketDepletionStarvationAndAiMageReposition(RuntimeFixture f)
    {
        LoadBaseDefinitions(f);
        using var sb = new AetherSandbox(24, 24);
        for (int i = 0; i < sb.Flow.Solver.CellCount; i++)
            sb.Flow.Solver.SetDensityImmediate(i, 1.00f);

        var (mage, magicComp, _) = PawnWithComps(true, false);
        mage.SetPositionDirect(new IntVec3(12, 0, 12));
        Set(mage, "mapIndexOrState", (sbyte)0);

        TMAbilityDef bolt = f.AddAbility("TM_PocketStarve_Bolt");
        bolt.manaCost = 0.28f;
        MagicAbility abil = new MagicAbility(magicComp) { Def = bolt };

        // Baseline at 100% ambient density: 1.0x cost, 1.0x warmup, not blocked
        Check.Equal(1.0f, AetherTacticalCombatUtility.GetMageCellManaCostFactor(mage, bolt), "100% density gives 1.0x MP cost");
        Check.Equal(1.0f, AetherTacticalCombatUtility.GetMageCellWarmupFactor(mage, bolt), "100% density gives 1.0x warmup");
        Check.Equal(false, AetherTacticalCombatUtility.BlocksSpellCast(mage, abil, out _), "100% density allows heavy spell");

        // Cast #1 drains center + 3x3 neighbors noticeably
        sb.Flow.RecordSpellCastRipple(mage, new IntVec3(18, 0, 12), 0.28f, bolt);
        float after1Center = sb.Flow.SampleCell(new IntVec3(12, 0, 12)).Density;
        float after1Neighbor = sb.Flow.SampleCell(new IntVec3(13, 0, 12)).Density;
        Check.Equal(true, after1Center < 0.55f && after1Neighbor < 0.70f,
            $"First spell sucks center ({after1Center:F2}) and 3x3 neighbors ({after1Neighbor:F2})");

        // Cast #2 hollows out the 3x3 pocket into Aether Starvation (<30%) and center into Deep Vacuum (<12%)!
        sb.Flow.RecordSpellCastRipple(mage, new IntVec3(18, 0, 12), 0.28f, bolt);
        float after2Center = sb.Flow.SampleCell(new IntVec3(12, 0, 12)).Density;
        float after2Neighbor = sb.Flow.SampleCell(new IntVec3(13, 0, 12)).Density;
        Check.Equal(true, after2Center < 0.12f && after2Neighbor < 0.30f,
            $"Second spell hollows 3x3 pocket forcing reposition (center={after2Center:F2}, neighbor={after2Neighbor:F2})");

        // Verify Deep Vacuum blocks heavy (>=0.20 MP) spell while Aether Starvation cell (13,12) penalizes MP cost & warmup!
        Check.Equal(true, AetherTacticalCombatUtility.BlocksSpellCast(mage, abil, out string vacReason) && !string.IsNullOrEmpty(vacReason),
            "Deep Aether Vacuum (<12%) blocks heavy combat spells until mage steps aside");

        mage.SetPositionDirect(new IntVec3(13, 0, 12)); // ~16-24% Starvation ring
        Check.Equal(false, AetherTacticalCombatUtility.BlocksSpellCast(mage, abil, out _), "12..30% Starvation ring still allows cast at penalty");
        Check.Equal(true, AetherTacticalCombatUtility.GetMageCellManaCostFactor(mage, bolt) > 1.45f, "Starvation ring increases MP cost (>1.45x)");
        Check.Equal(1.50f, AetherTacticalCombatUtility.GetMageCellWarmupFactor(mage, bolt), "Starvation ring slows cast warmup (+50%)");

        // Stepping 4 cells sideways into fresh 100% mana restores normal casting; 160% leyline crest grants bonus!
        mage.SetPositionDirect(new IntVec3(16, 0, 12));
        Check.Equal(1.0f, AetherTacticalCombatUtility.GetMageCellManaCostFactor(mage, bolt), "Stepping 4 cells sideways restores 1.0x MP cost");
        sb.Flow.Solver.SetDensityImmediate(sb.Flow.Solver.CellToIndex(16, 12), 1.65f);
        Check.Equal(true, AetherTacticalCombatUtility.GetMageCellManaCostFactor(mage, bolt) < 0.90f
            && AetherTacticalCombatUtility.GetMageCellWarmupFactor(mage, bolt) < 0.90f,
            "Leyline crest (>=135%) rewards tactical positioning with faster & cheaper casts");

        // AI Mage Reposition cell finder picks a fresh cell (>=50% density) outside the drained 3x3 pocket!
        mage.SetPositionDirect(new IntVec3(12, 0, 12));
        bool foundRepo = AetherTacticalCombatUtility.TryFindBestNearbyAetherCombatCell(mage, null, sb.Flow, after2Center, out IntVec3 repoCell);
        Check.Equal(true, foundRepo && repoCell.IsValid && repoCell.DistanceTo(new IntVec3(12, 0, 12)) >= 2.1f
            && sb.Flow.SampleCell(repoCell).Density >= 0.50f,
            $"AI mage finds fresh mana combat cell outside depleted 3x3 pocket (cell={repoCell}, rho={sb.Flow.SampleCell(repoCell).Density:F2})");
    }

    private static void CombatCooldownScalingAndNonCombatPreservation(RuntimeFixture f)
    {
        LoadBaseDefinitions(f);
        var saved = Settings.Instance;
        try
        {
            Settings.Instance = new Settings
            {
                abilityCooldownMultiplier = 1.0f,
                combatAbilityCooldownMultiplier = 0.50f
            };

            static TMAbilityDef GetOrAdd(RuntimeFixture fix, string name, float recharge)
            {
                var d = DefDatabase<TMAbilityDef>.GetNamedSilentFail(name) ?? fix.AddAbility(name);
                d.MainVerb = new AbilityUser.VerbProperties_Ability { SecondsToRecharge = recharge };
                return d;
            }

            TMAbilityDef combatSpell = GetOrAdd(f, "TM_Firebolt", 10f);
            TMAbilityDef combatMartial = GetOrAdd(f, "TM_Whirlwind", 16f);
            TMAbilityDef combatBlink = GetOrAdd(f, "TM_Blink", 12f);
            TMAbilityDef utilityRitual = GetOrAdd(f, "TM_Resurrection", 300f);
            TMAbilityDef toggleStance = GetOrAdd(f, "TM_ManaShield", 10f);

            Check.Equal(true, TorannMagic.Compatibility.AbilityTiming.IsCombatAbility(combatSpell), "Firebolt classified as combat ability");
            Check.Equal(true, TorannMagic.Compatibility.AbilityTiming.IsCombatAbility(combatMartial), "Whirlwind classified as combat ability");
            Check.Equal(true, TorannMagic.Compatibility.AbilityTiming.IsCombatAbility(combatBlink), "Blink classified as tactical combat mobility");
            Check.Equal(false, TorannMagic.Compatibility.AbilityTiming.IsCombatAbility(utilityRitual),
                $"Resurrection excluded from combat CD cut (defName={utilityRitual.defName}, nonCombat={TM_AutocastDefaults.IsNonCombatForCooldown(utilityRitual)})");
            Check.Equal(false, TorannMagic.Compatibility.AbilityTiming.IsCombatAbility(toggleStance), "Maintained toggle aura excluded from combat CD cut");

            Check.Equal(300, TorannMagic.Compatibility.AbilityTiming.CooldownFor(combatSpell, 600), "Combat spell 10s (600t) reduced 50% to 5s (300t)");
            Check.Equal(480, TorannMagic.Compatibility.AbilityTiming.CooldownFor(combatMartial, 960), "Combat martial 16s (960t) reduced 50% to 8s (480t)");
            Check.Equal(18000, TorannMagic.Compatibility.AbilityTiming.CooldownFor(utilityRitual, 18000), "Non-combat ritual preserves full 300s (18000t)");
        }
        finally
        {
            Settings.Instance = saved;
        }
    }

    private static void NonLethalSilenceGrenadesModularBeltClarityTurretAndAiTargeting(RuntimeFixture f)
    {
        LoadBaseDefinitions(f);
        using var sb = new AetherSandbox(28, 28);
        for (int i = 0; i < sb.Flow.Solver.CellCount; i++)
            sb.Flow.Solver.SetDensityImmediate(i, 1.00f);

        // Register tactical combat HediffDefs & ThingDefs from XML if not yet in headless fixture DB
        string defsPath = Path.Combine(f.Repository, "v1.7", "Defs", "AetherFlow", "TM_AetherFlow_Defs.xml");
        XDocument doc = XDocument.Load(defsPath);
        foreach (string hName in new[] { "TM_AetherMuteHD", "TM_AntimagicClarityHD", "TM_AetherBeltWildOverclockHD", "TM_AetherBeltInquisitorHD", "TM_AetherBeltAnimaRegenHD" })
        {
            Check.Equal(true, doc.Root!.Elements("HediffDef").Any(e => (string?)e.Element("defName") == hName), $"{hName} present in XML");
            if (DefDatabase<HediffDef>.GetNamedSilentFail(hName) == null)
                DefDatabase<HediffDef>.Add(new HediffDef { defName = hName, hediffClass = typeof(HediffWithComps), initialSeverity = 0.4f, maxSeverity = 1.0f });
        }
        foreach (string tName in new[] { "TM_Weapon_GrenadeNecroMute", "TM_Weapon_GrenadeVoidMute", "TM_Apparel_AetherModularBelt", "TM_AetherFieldSuppressor", "TM_AetherArcTurret" })
        {
            Check.Equal(true, doc.Root!.Elements("ThingDef").Any(e => (string?)e.Element("defName") == tName), $"{tName} present in XML");
        }

        // 1. Verify DamageWorker_AetherSilenceBlast deals strictly 0.0 physical HP damage!
        TorannMagicDefOf.TM_Mana ??= new NeedDef { defName = "TM_Mana", needClass = typeof(Need_Mana) };
        static void AttachManaNeed(Pawn p, float level = 1.0f)
        {
            var mana = new Need_Mana(p) { def = TorannMagicDefOf.TM_Mana };
            ((IList<Need>)p.needs.AllNeeds).Add(mana);
            mana.CurLevel = level;
        }

        var (enemyMage, enemyMagic, _) = PawnWithComps(true, false);
        AttachManaNeed(enemyMage, 1.0f);
        enemyMage.SetPositionDirect(new IntVec3(14, 0, 14));
        Set(enemyMage, "mapIndexOrState", (sbyte)0);
        ((IList<Pawn>)sb.Map.mapPawns.AllPawnsSpawned).Add(enemyMage);

        var ordinarySoldier = PawnWithComps(false, false).pawn;
        ordinarySoldier.SetPositionDirect(new IntVec3(15, 0, 14));
        Set(ordinarySoldier, "mapIndexOrState", (sbyte)0);
        ((IList<Pawn>)sb.Map.mapPawns.AllPawnsSpawned).Add(ordinarySoldier);
        Check.Equal(true, AetherTacticalCombatUtility.IsNonGiftedPawn(ordinarySoldier), "Ordinary pawn without classes recognized as non-gifted");
        Check.Equal(false, AetherTacticalCombatUtility.IsNonGiftedPawn(enemyMage), "Mage is not classified as non-gifted");

        var silenceWorker = new DamageWorker_AetherSilenceBlast();
        var dmgRes = silenceWorker.Apply(new DamageInfo(DamageDefOf.Bomb, 50f), enemyMage);
        Check.Equal(0f, dmgRes.totalDamageDealt, "Silence blast DamageWorker deals 0 physical HP damage");

        // 2. Detonate Void Silence Grenade at (14,14): mutes mage, burns 40% mana, collapses cell to 0% vacuum, grants Antimagic Clarity to ordinary soldier!
        TorannMagic.Core.AetherSilenceDetonatedEvent? capturedSilence = null;
        void OnSilence(TorannMagic.Core.AetherSilenceDetonatedEvent ev) => capturedSilence = ev;
        TorannMagic.Core.RWoMEvents.AetherSilenceDetonated += OnSilence;
        int silenced;
        try
        {
            silenced = Projectile_AetherSilenceGrenade.DetonateSilenceGrenade(sb.Map, new IntVec3(14, 0, 14), isVoidCollapse: true, radius: 3.8f, muteSeverity: 1.0f, manaBurnFraction: 0.40f);
        }
        finally
        {
            TorannMagic.Core.RWoMEvents.AetherSilenceDetonated -= OnSilence;
        }
        Check.Equal(1, silenced, "Void Silence Grenade silences the mage in radius");
        Check.Equal(true, capturedSilence.HasValue, "Core RWoMEvents.AetherSilenceDetonated fires on detonation");
        Check.Same(sb.Map, capturedSilence!.Value.Map, "Event reports detonation map");
        Check.Equal(new IntVec3(14, 0, 14), capturedSilence.Value.Center, "Event reports detonation center");
        Check.Equal(true, capturedSilence.Value.IsVoidCollapse, "Event reports void collapse flag");
        Check.Equal(1, capturedSilence.Value.SilencedCount, "Event reports silenced mage count");
        Check.Equal(true, capturedSilence.Value.AffectedPawns.Contains(enemyMage) && capturedSilence.Value.AffectedPawns.Contains(ordinarySoldier),
            "Event reports affected pawns inside blast radius");
        Check.Equal(true, AetherTacticalCombatUtility.IsAetherMuted(enemyMage), "Mage receives TM_AetherMuteHD");
        Check.Equal(true, enemyMagic.Mana.CurLevel <= 0.61f, $"Void Silence Grenade burns 40% mana (left={enemyMagic.Mana.CurLevel:F2})");
        Check.Equal(true, sb.Flow.SampleCell(new IntVec3(14, 0, 14)).Density < 0.05f, "Void Silence Grenade collapses ambient mana to 0% vacuum");
        Check.Equal(true, ordinarySoldier.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamedSilentFail("TM_AntimagicClarityHD")),
            "Non-gifted soldier inside Void grenade crater gains Antimagic Clarity");

        TMAbilityDef testSpell = f.AddAbility("TM_MutedTestSpell");
        testSpell.manaCost = 0.05f; // Even cheap spells are blocked by Aether Mute!
        MagicAbility mageAbil = new MagicAbility(enemyMagic) { Def = testSpell };
        Check.Equal(true, AetherTacticalCombatUtility.BlocksSpellCast(enemyMage, mageAbil, out _), "TM_AetherMuteHD blocks all spellcasting");

        // 3. Antimagic Clarity reduces incoming magical damage on non-gifted pawn by -40%!
        DamageDef magicDmgDef = new DamageDef { defName = "TM_ShadowBoltDmg", harmsHealth = true };
        DamageInfo incomingSpellDmg = new DamageInfo(magicDmgDef, 50f, 0f, -1f, enemyMage);
        AetherCombat_PawnPreApplyDamage_Patch.Prefix(ordinarySoldier, ref incomingSpellDmg);
        Check.Equal(true, Mathf.Abs(incomingSpellDmg.Amount - 30f) < 0.1f,
            $"Antimagic Clarity reduces 50 magical damage by 40% to 30 (got {incomingSpellDmg.Amount:F1})");

        // 4. Non-Mage Modular Aether Belt: Pure shield absorbs damage, Inquisitor mutes mage on bullet hit, Mage wearer is rejected!
        ThingDef beltDef = MakeHeadlessThingDef("TM_Apparel_AetherModularBelt", typeof(Apparel_AetherModularBelt));
        var beltProps = new CompProperties_AetherModularBelt { maxShieldEnergy = 1.10f, baseShieldRechargePerTick = 0.0022f };
        var belt = new Apparel_AetherModularBelt { def = beltDef, thingIDNumber = 88990 };
        var beltComp = new CompAetherModularBelt { parent = belt, props = beltProps };
        Set(belt, "comps", new List<ThingComp> { beltComp });
        ordinarySoldier.apparel ??= new Pawn_ApparelTracker(ordinarySoldier);
        ordinarySoldier.apparel.WornApparel.Add(belt);
        Set(belt, "holdingOwner", ordinarySoldier.apparel.GetDirectlyHeldThings());

        DamageDef bulletDmgDef = DamageDefOf.Bullet ?? new DamageDef { defName = "Bullet", isRanged = true, harmsHealth = true };
        beltComp.ConfigureForTestingOrRaider(AetherCrucibleFuelMode.Pure, 1.5f);
        Check.Equal(true, beltComp.WearerEligibleNonMage, "Non-gifted soldier eligible for Modular Aether Belt");
        Check.Equal(true, belt.CheckPreAbsorbDamage(new DamageInfo(bulletDmgDef, 25f)), "Pure Aether Belt absorbs incoming bullet while allowing wearer to shoot");
        float energyAfterHit = beltComp.ShieldEnergy;
        Check.Equal(true, energyAfterHit < 1.10f, "Absorbing 25 damage drains Pure Belt shield energy");
        beltComp.CompTick();
        Check.Equal(true, Mathf.Abs(beltComp.ShieldEnergy - energyAfterHit) < 0.0001f,
            "Pure Aether Belt pauses shield regeneration during post-hit recharge delay under active gunfire");

        // Verify Anomaly Horax Cultists never receive random Modular Aether Belts
        var cultistPawn = PawnWithComps(false, false).pawn;
        cultistPawn.kindDef = new PawnKindDef { defName = "Horaxian_Cultist", isFighter = true, combatPower = 90f };
        cultistPawn.apparel = new Pawn_ApparelTracker(cultistPawn);
        Faction cultFac = new Faction { def = new FactionDef { defName = "HoraxCult", techLevel = TechLevel.Industrial }, loadID = 99 };
        Set(cultistPawn, "factionInt", cultFac);
        AetherRaiderCombatAI.TryEquipGeneratedNonMageRaider(cultistPawn);
        Check.Equal(0, cultistPawn.apparel.WornApparelCount, "Horax Cultist is excluded from random Modular Aether Belt spawns");

        // Switch belt to Void Inquisitor mode and shoot an unsilenced mage!
        var (freshEnemyMage, freshEnemyMagic, _) = PawnWithComps(true, false);
        AttachManaNeed(freshEnemyMage, 1.0f);
        freshEnemyMage.SetPositionDirect(new IntVec3(20, 0, 14));
        Set(freshEnemyMage, "mapIndexOrState", (sbyte)0);
        ((IList<Pawn>)sb.Map.mapPawns.AllPawnsSpawned).Add(freshEnemyMage);

        beltComp.ConfigureForTestingOrRaider(AetherCrucibleFuelMode.Void, 1.5f);
        DamageInfo rifleHit = new DamageInfo(bulletDmgDef, 18f, 0.2f, -1f, ordinarySoldier);
        AetherCombat_PawnPreApplyDamage_Patch.Prefix(freshEnemyMage, ref rifleHit);
        Check.Equal(true, AetherTacticalCombatUtility.IsAetherMuted(freshEnemyMage) && freshEnemyMagic.Mana.CurLevel < 0.90f,
            "Inquisitor Belt rifle hit silences enemy mage and burns mana");

        // 5. Smart AI Grenadier Target Prioritization: picks unsilenced enemy mage over already-muted mage!
        Faction playerFac = new Faction { def = new FactionDef { defName = "TestPlayer", isPlayer = true }, loadID = 1 };
        Faction raiderFac = new Faction { def = new FactionDef { defName = "TestPirates", techLevel = TechLevel.Industrial }, loadID = 2 };
        Set(playerFac, "relations", new List<FactionRelation> { new() { other = raiderFac, kind = FactionRelationKind.Hostile } });
        Set(raiderFac, "relations", new List<FactionRelation> { new() { other = playerFac, kind = FactionRelationKind.Hostile } });
        Set(enemyMage, "factionInt", playerFac);       // At (14,14), ALREADY muted!
        Set(freshEnemyMage, "factionInt", playerFac);  // At (20,14), clear mute to test AI choice!
        freshEnemyMage.health.hediffSet.hediffs.RemoveAll(h => h.def.defName == "TM_AetherMuteHD");

        var aiGrenadier = PawnWithComps(false, false).pawn;
        aiGrenadier.SetPositionDirect(new IntVec3(17, 0, 10));
        Set(aiGrenadier, "mapIndexOrState", (sbyte)0);
        Set(aiGrenadier, "factionInt", raiderFac);
        ((IList<Pawn>)sb.Map.mapPawns.AllPawnsSpawned).Add(aiGrenadier);

        ThingDef voidGrenDef = MakeHeadlessThingDef("TM_Weapon_GrenadeVoidMute", typeof(ThingWithComps));
        voidGrenDef.equipmentType = EquipmentType.Primary;
        if (DefDatabase<ThingDef>.GetNamedSilentFail("TM_Weapon_GrenadeVoidMute") == null)
            DefDatabase<ThingDef>.Add(voidGrenDef);
        else
            DefDatabase<ThingDef>.GetNamed("TM_Weapon_GrenadeVoidMute").equipmentType = EquipmentType.Primary;
        aiGrenadier.equipment = new Pawn_EquipmentTracker(aiGrenadier);
        aiGrenadier.equipment.AllEquipmentListForReading.Add(new ThingWithComps { def = DefDatabase<ThingDef>.GetNamed("TM_Weapon_GrenadeVoidMute"), thingIDNumber = 88991 });

        Pawn? chosenAiTarget = AetherRaiderCombatAI.FindBestUnsilencedEnemyMageTarget(aiGrenadier);
        Check.Same(freshEnemyMage, chosenAiTarget, "AI Silence Grenadier prioritizes unsilenced enemy mage over already-silenced mage");

        // 6. Field Aether Suppressor -> Conduit -> Piped Aether Arc Turret harvests battlefield mana into turret shots!
        sb.Flow.Solver.SetDensityImmediate(sb.Flow.Solver.CellToIndex(6, 20), 1.40f);
        ThingDef suppDef = MakeHeadlessThingDef("TM_AetherFieldSuppressor", typeof(Building), 1, 1);
        var suppComp = new CompAetherFieldSuppressor { props = new CompProperties_AetherFieldSuppressor { suppressRadius = 4.5f, drainPerCellStep = 0.80f } };
        SpawnSandboxBuilding(sb, suppDef, new IntVec3(6, 0, 20), [suppComp]);

        ThingDef condDef = MakeHeadlessThingDef("TM_AetherConduit", typeof(Building), 1, 1);
        SpawnSandboxBuilding(sb, condDef, new IntVec3(7, 0, 20));

        ThingDef turrDef = MakeHeadlessThingDef("TM_AetherArcTurret", typeof(Building), 1, 1);
        var turrComp = new CompAetherTurretFeed { props = new CompProperties_AetherTurretFeed { maxBufferUnits = 30f, unitsPerBurst = 0.8f } };
        turrComp.SetChargeForTesting(2.0f, -1);
        SpawnSandboxBuilding(sb, turrDef, new IntVec3(8, 0, 20), [turrComp]);

        sb.Flow.StepNowSynchronously(2);
        Check.Equal(true, sb.Flow.SampleCell(new IntVec3(6, 0, 20)).Density < 0.25f, "Field Aether Suppressor creates anti-magic vacuum dome");
        Check.Equal(true, turrComp.BufferedUnits > 3.0f, $"Field Suppressor routes harvested battlefield mana down conduit into Aether Arc Turret (buf={turrComp.BufferedUnits:F2})");
    }

    private static void AllTorannMagicAttributeHarmonyPatchesApplyCleanlyIncludingManaCrucibleEjectFuel(RuntimeFixture fx)
    {
        Type? harmonyType = Type.GetType("HarmonyLib.Harmony, 0Harmony", throwOnError: false);
        Type? harmonyPatchAttrType = Type.GetType("HarmonyLib.HarmonyPatch, 0Harmony", throwOnError: false);
        Check.NotNull(harmonyType, "0Harmony HarmonyLib.Harmony loaded in test runtime");
        Check.NotNull(harmonyPatchAttrType, "0Harmony HarmonyLib.HarmonyPatch loaded in test runtime");

        const string testHarmonyId = "rwom.regression.attribute_patch_audit";
        object harmony = Activator.CreateInstance(harmonyType!, testHarmonyId)!;
        MethodInfo createProcessor = harmonyType!.GetMethod("CreateClassProcessor", [typeof(Type)])!;
        MethodInfo unpatchAll = harmonyType.GetMethod("UnpatchAll", [typeof(string)])!;

        var failures = new List<string>();
        int patchedCount = 0;
        try
        {
            Type[] allTypes;
            try
            {
                allTypes = typeof(TorannMagicMod).Assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException rtle)
            {
                allTypes = rtle.Types.Where(t => t != null).ToArray()!;
            }

            var patchClasses = allTypes
                .Where(t => t != null && t.IsClass && t.GetCustomAttributes(harmonyPatchAttrType!, inherit: false).Length > 0)
                .ToList();

            Check.Equal(true, patchClasses.Contains(typeof(ManaCrucible_EjectFuel_Patch)),
                "ManaCrucible_EjectFuel_Patch discovered in TorannMagic assembly");

            foreach (Type patchClass in patchClasses)
            {
                try
                {
                    object processor = createProcessor.Invoke(harmony, [patchClass])!;
                    processor.GetType().GetMethod("Patch", Type.EmptyTypes)!.Invoke(processor, null);
                    patchedCount++;
                }
                catch (TargetInvocationException tie) when (tie.InnerException != null)
                {
                    failures.Add($"{patchClass.FullName}: {tie.InnerException.GetType().Name}: {tie.InnerException.Message}");
                }
                catch (Exception ex)
                {
                    failures.Add($"{patchClass.FullName}: {ex.GetType().Name}: {ex.Message}");
                }
            }

            Check.Equal(true, failures.Count == 0,
                failures.Count == 0
                    ? $"All {patchedCount} [HarmonyPatch] classes applied cleanly"
                    : "Harmony patch failures:\n" + string.Join("\n", failures));

            // Verify live patched CompRefuelable.EjectFuel() intercepts Mana Crucible and ejects loaded crystal type!
            using var sb = new AetherSandbox(8, 8);
            var refuelComp = new CompRefuelable { props = new CompProperties_Refuelable { fuelCapacity = 5f } };
            var crucibleComp = new CompManaCrucible { props = new CompProperties_ManaCrucible() };
            SpawnSandboxBuilding(sb, MakeHeadlessThingDef("TM_ManaCrucible", typeof(Building), 1, 1), new IntVec3(4, 0, 4), [refuelComp, crucibleComp]);

            crucibleComp.LoadCrystalsDirect(AetherCrucibleFuelMode.Wild, 3.0f);
            Check.Equal(true, crucibleComp.RemainingCrystals > 2.9f, "Mana Crucible loaded with 3 Wild Crystals");

            refuelComp.EjectFuel();
            Check.Equal(true, crucibleComp.RemainingCrystals < 0.01f, "CompRefuelable.EjectFuel() intercepted by ManaCrucible_EjectFuel_Patch");
            Check.Equal("TM_ManaCrystal_Wild", crucibleComp.LastEjectedCrystalDefName, "EjectFuel() ejected exact Wild Crystal fuel type");
            Check.Equal(3, crucibleComp.LastEjectedCrystalCount, "EjectFuel() ejected all 3 whole Wild Crystals");
        }
        finally
        {
            unpatchAll.Invoke(harmony, [testHarmonyId]);
        }
    }

    private static void ColorblindPaletteMonotonicLuminanceOkabeItoScribeAnd8LanguageParity(RuntimeFixture f)
    {
        static float Lum(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        // 1. Monotonic perceptual luminance across Cividis-inspired colorblind density stops (0% -> 210%)
        float[] stops = [0.00f, 0.48f, 0.82f, 1.02f, 1.32f, 2.10f];
        float prevL = -1f;
        foreach (float rho in stops)
        {
            Color c = AetherOverlayDrawer.EvaluateDensityColor(rho, colorblind: true);
            float lum = Lum(c);
            Check.Equal(true, lum > prevL + 0.04f, $"Colorblind density stop {rho:F2} strictly increases luminance ({prevL:F3} -> {lum:F3})");
            prevL = lum;
        }

        // 2. Okabe-Ito colorblind impurity separation (Necrotic Vermilion vs Anima Sky-Ice vs Wild Indigo vs Void Ochre)
        Color necroCb = TMAetherImpurityRegistry.GetEffectiveOverlayColor(TMAetherImpurityRegistry.SlotNecrotic, colorblindOverride: true);
        Color animaCb = TMAetherImpurityRegistry.GetEffectiveOverlayColor(TMAetherImpurityRegistry.SlotAnimaGrace, colorblindOverride: true);
        Color wildCb = TMAetherImpurityRegistry.GetEffectiveOverlayColor(TMAetherImpurityRegistry.SlotWildSurge, colorblindOverride: true);
        Color voidCb = TMAetherImpurityRegistry.GetEffectiveOverlayColor(TMAetherImpurityRegistry.SlotVoidHaze, colorblindOverride: true);

        Check.Equal(true, necroCb.r > 0.80f && necroCb.b < 0.15f, "Necrotic Miasma uses Okabe-Ito Vermilion-Orange in Colorblind Mode");
        Check.Equal(true, animaCb.b > 0.90f && animaCb.b - necroCb.b > 0.75f, "Anima Grace Ice-White Sky strongly separates from Necrotic on blue axis");
        Check.Equal(true, wildCb.b > 0.85f && Lum(animaCb) - Lum(wildCb) > 0.25f, "Wild Surge Periwinkle separates cleanly in luminance from Anima Grace and in blue from Necrotic");
        Check.Equal(true, Lum(necroCb) - Lum(voidCb) > 0.28f && Lum(animaCb) - Lum(voidCb) > 0.55f, "Void Haze Deep Obsidian separates strongly in luminance from Necrotic, Wild, and Anima");

        // 3. Semantic nature classification tags (no color guessing!)
        Check.Equal("Beneficial", AetherOverlayUI.FormatImpurityNatureTag(TMAetherImpurityRegistry.SlotAnimaGrace), "Anima Grace nature tag");
        Check.Equal("Volatile", AetherOverlayUI.FormatImpurityNatureTag(TMAetherImpurityRegistry.SlotWildSurge), "Wild Surge nature tag");
        Check.Equal("Harmful · Filterable", AetherOverlayUI.FormatImpurityNatureTag(TMAetherImpurityRegistry.SlotNecrotic), "Necrotic nature tag");
        Check.Equal("Harmful · Filterable", AetherOverlayUI.FormatImpurityNatureTag(TMAetherImpurityRegistry.SlotVoidHaze), "Void Haze nature tag");

        // 4. Settings Scribe round-trip for aetherColorblindPalette
        var prevCulture = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        try
        {
            string xmlPath = Path.Combine(f.WorkingDirectory, "aether_cb_settings.xml");
            var sSave = new Settings { aetherColorblindPalette = true };
            try
            {
                Scribe.saver.InitSaving(xmlPath, "Settings");
                sSave.ExposeData();
                Scribe.saver.FinalizeSaving();
            }
            finally { Scribe.ForceStop(); }

            var sLoad = new Settings();
            Check.Equal(false, sLoad.aetherColorblindPalette, "aetherColorblindPalette defaults to false");
            try
            {
                Scribe.loader.InitLoading(xmlPath);
                sLoad.ExposeData();
                Scribe.loader.FinalizeLoading();
            }
            finally { Scribe.ForceStop(); }
            Check.Equal(true, sLoad.aetherColorblindPalette, "aetherColorblindPalette round-trips true via Scribe");
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = prevCulture;
        }

        // 5. Shader & 8-Language XML key parity
        string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "RWoM"));
        if (!Directory.Exists(Path.Combine(repoRoot, "v1.7")))
            repoRoot = @"D:\golang\RWoM\RWoM";

        string shaderText = File.ReadAllText(Path.Combine(repoRoot, "v1.7", "Shaders", "TM_AetherField.frag.glsl"));
        Check.Equal(true, shaderText.Contains("evalDensityColor(density, cb)") && shaderText.Contains("evalImpurityPattern("),
            "TM_AetherField.frag.glsl implements colorblind density ramp and hazard hatching");

        string[] languages =
        [
            "English", "Russian", "ChineseSimplified", "Japanese",
            "Spanish", "Portuguese", "PortugueseBrazilian", "Ukrainian"
        ];
        string[] requiredKeys =
        [
            "TM_AetherColorblindPalette",
            "TM_AetherColorblindPaletteDesc",
            "TM_AetherBtn_CB",
            "TM_AetherNature_Beneficial",
            "TM_AetherNature_Volatile",
            "TM_AetherNature_Harmful",
            "TM_AetherBadge_Storm",
            "TM_AetherBadge_Surge",
            "TM_AetherBadge_Drain",
            "TM_AetherWorld_MarkerTooltip",
            "TM_AetherFront_MovingTag",
            "TM_AetherWorld_EssenceReadout",
            "TM_AetherWorld_PureEssence"
        ];

        foreach (string lang in languages)
        {
            string xmlFile = Path.Combine(repoRoot, "v1.7", "Languages", lang, "Keyed", "TM_AetherFlow.xml");
            Check.Equal(true, File.Exists(xmlFile), $"{lang} TM_AetherFlow.xml exists");
            XDocument doc = XDocument.Load(xmlFile);
            var keys = doc.Root!.Elements().ToDictionary(e => e.Name.LocalName, e => e.Value);
            foreach (string key in requiredKeys)
            {
                Check.Equal(true, keys.TryGetValue(key, out string? val) && !string.IsNullOrWhiteSpace(val),
                    $"{lang} TM_AetherFlow.xml defines non-empty <{key}>");
            }
        }
    }

    private static void PumpOutletCrucibleThresholdAutomationHysteresisStandbyPowerAndEcoMode(RuntimeFixture f)
    {
        StatDef? prevStat = StatDefOf.WorkTableWorkSpeedFactor;
        StatDefOf.WorkTableWorkSpeedFactor ??= new StatDef { defName = "WorkTableWorkSpeedFactor", parts = new List<StatPart>() };
        try
        {
            StatPart_ManaCrucible.EnsureRegistered();
            var statPart = StatDefOf.WorkTableWorkSpeedFactor?.parts?.OfType<StatPart_ManaCrucible>().FirstOrDefault();
            Check.NotNull(statPart, "StatPart_ManaCrucible available");

            using var sb = new AetherSandbox(26, 22);
            sb.Flow.Solver.EnableNaturalStreamFilaments = false;

            ThingDef pumpDef = MakeHeadlessThingDef("TM_AetherPump", typeof(Building), 1, 1);
            var pumpProps = new CompProperties_AetherPump { transferRatePerStep = 0.45f, maxTargetDensity = 2.45f };
            var pwrProps = new CompProperties_Power { compClass = typeof(CompPowerTrader) };
            Set(pwrProps, "basePowerConsumption", 150f);

            var pwrComp = new CompPowerTrader { props = pwrProps };
            var pumpComp = new CompAetherPump { props = pumpProps };
            Building pumpBldg = SpawnSandboxBuilding(sb, pumpDef, new IntVec3(4, 0, 10), [pwrComp, pumpComp]);
            pwrComp.parent = pumpBldg;
            Set(pwrComp, "powerOnInt", true);

            ThingDef conduitDef = MakeHeadlessThingDef("TM_AetherConduit", typeof(Building), 1, 1);
            for (int x = 5; x <= 9; x++)
                SpawnSandboxBuilding(sb, conduitDef, new IntVec3(x, 0, 10));

            ThingDef outletDef = MakeHeadlessThingDef("TM_AetherOutlet", typeof(Building), 1, 1);
            var outletComp = new CompAetherOutlet { props = new CompProperties_AetherOutlet { maxDischargePerStep = 1.60f } };
            SpawnSandboxBuilding(sb, outletDef, new IntVec3(10, 0, 10), [outletComp]);

            // 1. Safe Presets verified out-of-the-box
            Check.Equal(true, pumpComp.EnableImpurityThreshold && Mathf.Abs(pumpComp.ImpurityStartThreshold - 0.15f) < 0.001f && Mathf.Abs(pumpComp.ImpurityStopThreshold - 0.03f) < 0.001f,
                "Pump safe preset defaults to 15% -> 3% impurity scrubber sensor");
            Check.Equal(true, pumpComp.EnableOutputDensityLimit && Mathf.Abs(pumpComp.MaxOutputManaDensity - 2.00f) < 0.001f,
                "Pump safe preset defaults to 200% output density cap");
            Check.Equal(true, outletComp.EnableDensityLimit && Mathf.Abs(outletComp.MaxTargetDensity - 2.00f) < 0.001f,
                "Outlet safe preset defaults to 200% room density cap");

            // 2. Impurity Scrubber Hysteresis + 10% Standby Power (15W vs 150W)
            pumpComp.SelectedFluid = AetherFluidSelection.WildSurge;
            int inIdx = sb.Flow.Solver.CellToIndex(4, 10);
            sb.Flow.Solver.AddImpurityImmediate(inIdx, TMAetherImpurityRegistry.SlotWildSurge, 0.10f); // 10% < 15% trigger!
            pumpComp.TickFluidStep(sb.Flow, sb.Flow.Solver);
            Check.Equal(true, pumpComp.IsStandbyIdle && !pumpComp.IsImpurityScrubbingLatched,
                "Pump stays in standby when room impurity (10%) is below 15% start threshold");
            Check.Equal(true, Mathf.Abs(pwrComp.PowerOutput - (-15f)) < 0.1f,
                $"Standby pump draws 10% sensor power (-15W, got {pwrComp.PowerOutput:F1}W)");
            Check.Equal(true, Mathf.Abs(sb.Flow.SampleCell(new IntVec3(4, 0, 10)).Impurity1 - 0.10f) < 0.001f,
                "Standby pump does not extract impurity below trigger");

            // Push Wild Surge to 22% (>= 15%): pump wakes up to full 150W, scrubs down through 8% (hysteresis keeps running!), stops at <= 3%!
            sb.Flow.Solver.AddImpurityImmediate(inIdx, TMAetherImpurityRegistry.SlotWildSurge, 0.12f); // 22%
            pumpComp.TickFluidStep(sb.Flow, sb.Flow.Solver);
            Check.Equal(true, !pumpComp.IsStandbyIdle && pumpComp.IsImpurityScrubbingLatched,
                "Pump latches active when impurity reaches >= 15%");
            Check.Equal(true, Mathf.Abs(pwrComp.PowerOutput - (-150f)) < 0.1f,
                $"Active pump draws full 150W power (got {pwrComp.PowerOutput:F1}W)");
            float midImp = sb.Flow.SampleCell(new IntVec3(4, 0, 10)).Impurity1;
            Check.Equal(true, midImp < 0.15f && midImp > 0.03f, $"After 1 step, impurity ({midImp:F3}) is inside hysteresis band (3%..15%)");

            // Next step inside hysteresis band MUST continue scrubbing instead of chattering off at 14%!
            pumpComp.TickFluidStep(sb.Flow, sb.Flow.Solver);
            Check.Equal(true, sb.Flow.SampleCell(new IntVec3(4, 0, 10)).Impurity1 < midImp - 0.02f,
                "Hysteresis latch keeps pump scrubbing below 15% until <= 3% stop threshold");

            for (int s = 0; s < 12; s++)
                pumpComp.TickFluidStep(sb.Flow, sb.Flow.Solver);
            Check.Equal(true, sb.Flow.SampleCell(new IntVec3(4, 0, 10)).Impurity1 <= 0.031f && pumpComp.IsStandbyIdle && Mathf.Abs(pwrComp.PowerOutput - (-15f)) < 0.1f,
                "Once scrubbed <= 3%, pump unlatches back into 15W standby");

            // 3. Pure Mana Minimum Intake Reserve (80%) & Outlet 200% Pressure Cutoff (preventing 215% Arcane Overload!)
            pumpComp.SelectedFluid = AetherFluidSelection.PureManaOnly;
            pumpComp.MinIntakeManaDensity = 0.80f;
            sb.Flow.Solver.SetDensityImmediate(sb.Flow.Solver.CellToIndex(10, 10), 0.10f);
            for (int dz = -2; dz <= 2; dz++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    if (dx * dx + dz * dz > 4) continue;
                    int distSq = dx * dx + dz * dz;
                    sb.Flow.Solver.SetDensityImmediate(sb.Flow.Solver.CellToIndex(4 + dx, 10 + dz), distSq <= 1 ? 1.10f : 0.75f);
                }
            }
            for (int s = 0; s < 28; s++)
                pumpComp.TickFluidStep(sb.Flow, sb.Flow.Solver);

            float intakeAfterReserve = sb.Flow.SampleCell(new IntVec3(4, 0, 10)).Density;
            Check.Equal(true, intakeAfterReserve >= 0.795f && pumpComp.IsIntakeReservePaused && pumpComp.IsStandbyIdle,
                $"Pump respects 80% minimum intake reserve without starving mages (rho={intakeAfterReserve:F3})");

            // Test Outlet 200% room density cap + 5% hysteresis
            pumpComp.MinIntakeManaDensity = 0.00f;
            int outIdx = sb.Flow.Solver.CellToIndex(10, 10);
            sb.Flow.Solver.SetDensityImmediate(outIdx, 1.92f);
            for (int k = 0; k < 4; k++)
            {
                IntVec3 nc = new IntVec3(10, 0, 10) + GenAdj.CardinalDirections[k];
                sb.Flow.Solver.SetDensityImmediate(sb.Flow.Solver.CellToIndex(nc.x, nc.z), 1.98f);
            }
            for (int s = 0; s < 10; s++)
            {
                sb.Flow.Solver.SetDensityImmediate(inIdx, 1.80f);
                pumpComp.TickFluidStep(sb.Flow, sb.Flow.Solver);
            }
            float cappedOutletRho = sb.Flow.SampleCell(new IntVec3(10, 0, 10)).Density;
            Check.Equal(true, cappedOutletRho <= 2.005f && outletComp.IsPausedByDensityLimit && pumpComp.IsStandbyIdle,
                $"Pump Outlet throttles at 200% density cap (below 215% Arcane Overload, rho={cappedOutletRho:F3}) and drops upstream pump to 15W standby");

            // At 197% (inside 195%..200% hysteresis band), Outlet stays paused; at 193% (<= 195%), Outlet re-opens!
            sb.Flow.Solver.SetDensityImmediate(outIdx, 1.97f);
            Check.Equal(0f, outletComp.DischargeFluidToAir(sb.Flow.Solver, -1, 0.25f), "Outlet stays closed at 197% inside 5% hysteresis band");
            sb.Flow.Solver.SetDensityImmediate(outIdx, 1.93f);
            Check.Equal(true, outletComp.DischargeFluidToAir(sb.Flow.Solver, -1, 0.25f) > 0.04f && !outletComp.IsPausedByDensityLimit,
                "Outlet re-opens cleanly once room density drops <= 195%");

            // 4. Mana Crucible Safety Cutoffs (20% harmful miasma / 200% density, fuel freeze, Anima exemption) & Eco Active-Crafter Mode!
            ThingDef benchDef = MakeHeadlessThingDef("ElectricSmithy_AutoTest", typeof(Building_WorkTable), 2, 1);
            benchDef.building = new BuildingProperties();
            var smithy = (Building_WorkTable)RuntimeHelpers.GetUninitializedObject(typeof(Building_WorkTable));
            smithy.def = benchDef;
            smithy.SetPositionDirect(new IntVec3(18, 0, 12));
            Set(smithy, "mapIndexOrState", (sbyte)0);
            sb.Map.thingGrid.Register(smithy);

            ThingDef crucDef = MakeHeadlessThingDef("TM_ManaCrucible", typeof(Building), 1, 1);
            var crucComp = new CompManaCrucible { props = new CompProperties_ManaCrucible { effectRadius = 5.9f } };
            var refuelComp = new CompRefuelable
            {
                props = new CompProperties_Refuelable
                {
                    fuelCapacity = 5.0f,
                    fuelConsumptionRate = 1.0f,
                    consumeFuelOnlyWhenUsed = false
                }
            };
            Building crucBldg = SpawnSandboxBuilding(sb, crucDef, new IntVec3(18, 0, 10), [refuelComp, crucComp]);
            crucComp.LoadCrystalsDirect(AetherCrucibleFuelMode.Pure, 2.0f);

            int crucIdx = sb.Flow.Solver.CellToIndex(18, 10);
            sb.Flow.Solver.SetDensityImmediate(crucIdx, 1.00f);

            // 4a. Beneficial Anima Grace at 70% MUST NOT trip safety miasma shutdown!
            sb.Flow.Solver.AddImpurityImmediate(crucIdx, TMAetherImpurityRegistry.SlotAnimaGrace, 0.70f);
            crucComp.TickFluidStep(sb.Flow, sb.Flow.Solver, 15);
            Check.Equal(true, !crucComp.IsPausedByThreshold && crucComp.IsBurningCrystal,
                "Beneficial Anima Grace (70%) never false-trips Mana Crucible harmful miasma cutoff");

            // 4b. Harmful Wild Surge reaching 22% (>= 20% default preset) trips auto-pause, removes speed bonus, and FREEZES crystal burn!
            sb.Flow.Solver.AddImpurityImmediate(crucIdx, TMAetherImpurityRegistry.SlotWildSurge, 0.22f);
            crucComp.TickFluidStep(sb.Flow, sb.Flow.Solver, 30);
            Check.Equal(true, crucComp.IsPausedByImpurity && !crucComp.IsBurningCrystal && !crucComp.ProvidesWorkbenchSpeedBonus,
                "Mana Crucible auto-pauses when workshop Wild Surge reaches >= 20%");

            float benchSpeedPaused = 1.0f;
            statPart!.TransformValue(StatRequest.For(smithy), ref benchSpeedPaused);
            Check.Equal(1.0f, benchSpeedPaused, "Auto-paused Mana Crucible suspends workbench speed bonus");

            float fuelBeforeFreeze = crucComp.RemainingCrystals;
            for (int t = 0; t < 15000; t++)
            {
                if (ManaCrucible_PauseRefuelTickWhenDisabled_Patch.Prefix(refuelComp))
                    refuelComp.CompTick();
                crucComp.CompTick();
            }
            Check.Equal(true, Mathf.Abs(crucComp.RemainingCrystals - fuelBeforeFreeze) < 0.0001f,
                "Auto-paused Mana Crucible freezes CompRefuelable crystal consumption completely (0.000 burned over 15,000 ticks)");

            // Venting down to 17% keeps pause (hysteresis); venting down to 14% (<= 15%) auto-resumes!
            sb.Flow.Solver.ConsumeImpurityImmediate(crucIdx, TMAetherImpurityRegistry.SlotWildSurge, 0.05f); // 17%
            crucComp.TickFluidStep(sb.Flow, sb.Flow.Solver, 45);
            Check.Equal(true, crucComp.IsPausedByImpurity, "Mana Crucible stays paused at 17% inside 5% hysteresis band");

            sb.Flow.Solver.ConsumeImpurityImmediate(crucIdx, TMAetherImpurityRegistry.SlotWildSurge, 0.04f); // 13% <= 15%
            crucComp.TickFluidStep(sb.Flow, sb.Flow.Solver, 60);
            Check.Equal(true, !crucComp.IsPausedByThreshold && crucComp.IsBurningCrystal && crucComp.ProvidesWorkbenchSpeedBonus,
                "Mana Crucible automatically resumes combustion once workshop ventilates <= 15%");

            // 4c. Smart Demand / Eco Mode (BurnOnlyWhenCrafting = true): 0 crystal burned overnight, instant wakeup on UsedThisTick!
            crucComp.BurnOnlyWhenCrafting = true;
            Check.Equal(true, crucComp.IsWaitingForCrafter && !crucComp.IsBurningCrystal && crucComp.ProvidesWorkbenchSpeedBonus,
                "Eco mode waits for crafter (0 fuel burn) while keeping workbench +300% stat ready without cache lag");

            float fuelEcoIdle = crucComp.RemainingCrystals;
            for (int t = 0; t < 10000; t++)
            {
                if (ManaCrucible_PauseRefuelTickWhenDisabled_Patch.Prefix(refuelComp))
                    refuelComp.CompTick();
                crucComp.CompTick();
            }
            Check.Equal(true, Mathf.Abs(crucComp.RemainingCrystals - fuelEcoIdle) < 0.0001f,
                "Eco mode burns 0.000 crystals overnight when no crafter is working at linked workbenches");

            // Simulate colonist crafting tick via ManaCrucible_WorkTableUsedThisTick_Patch!
            ManaCrucible_WorkTableUsedThisTick_Patch.Postfix(smithy);
            Check.Equal(true, !crucComp.IsWaitingForCrafter && crucComp.IsBurningCrystal,
                "Building_WorkTable.UsedThisTick immediately wakes Mana Crucible in Eco mode on tick 1");
            for (int t = 0; t < 120; t++)
                crucComp.CompTick();
            Check.Equal(true, crucComp.IsWaitingForCrafter && !crucComp.IsBurningCrystal,
                "After 90-tick grace window with no crafting, Mana Crucible returns to Eco standby");

            // 5. Copy/Paste Clipboard & Scribe Round-Trip
            pumpComp.ImpurityStartThreshold = 0.28f;
            pumpComp.ImpurityStopThreshold = 0.06f;
            pumpComp.MinIntakeManaDensity = 0.65f;
            pumpComp.MaxOutputManaDensity = 1.85f;
            AetherAutomationClipboard.CopyFrom(pumpComp);
            var pumpClone = new CompAetherPump { props = pumpProps };
            AetherAutomationClipboard.PasteInto(pumpClone);
            Check.Equal(true, Mathf.Abs(pumpClone.ImpurityStartThreshold - 0.28f) < 0.001f
                && Mathf.Abs(pumpClone.ImpurityStopThreshold - 0.06f) < 0.001f
                && Mathf.Abs(pumpClone.MinIntakeManaDensity - 0.65f) < 0.001f
                && Mathf.Abs(pumpClone.MaxOutputManaDensity - 1.85f) < 0.001f,
                "AetherAutomationClipboard copies & pastes Pump thresholds");

            var prevCulture = System.Globalization.CultureInfo.CurrentCulture;
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
            try
            {
                string xmlFile = Path.Combine(f.WorkingDirectory, "aether_auto_thresholds_scribe.xml");
                outletComp.MaxTargetDensity = 1.75f;
                outletComp.EnableImpurityLimit = true;
                outletComp.MaxTargetImpurity = 0.30f;
                crucComp.MaxImpurityCutoff = 0.18f;
                crucComp.MaxDensityCutoff = 1.95f;
                try
                {
                    Scribe.saver.InitSaving(xmlFile, "AutoThresh");
                    pumpComp.PostExposeData();
                    outletComp.PostExposeData();
                    crucComp.PostExposeData();
                    Scribe.saver.FinalizeSaving();
                }
                finally { Scribe.ForceStop(); }

                var lPump = new CompAetherPump { props = pumpProps };
                var lOutlet = new CompAetherOutlet { props = outletComp.Props };
                var lCruc = new CompManaCrucible { props = crucComp.Props };
                try
                {
                    Scribe.loader.InitLoading(xmlFile);
                    lPump.PostExposeData();
                    lOutlet.PostExposeData();
                    lCruc.PostExposeData();
                    Scribe.loader.FinalizeLoading();
                }
                finally { Scribe.ForceStop(); }

                Check.Equal(true, Mathf.Abs(lPump.MinIntakeManaDensity - 0.65f) < 0.001f && Mathf.Abs(lPump.MaxOutputManaDensity - 1.85f) < 0.001f,
                    "Pump automation thresholds round-trip via Scribe");
                Check.Equal(true, lOutlet.EnableImpurityLimit && Mathf.Abs(lOutlet.MaxTargetImpurity - 0.30f) < 0.001f && Mathf.Abs(lOutlet.MaxTargetDensity - 1.75f) < 0.001f,
                    "Outlet automation thresholds round-trip via Scribe");
                Check.Equal(true, lCruc.BurnOnlyWhenCrafting && Mathf.Abs(lCruc.MaxImpurityCutoff - 0.18f) < 0.001f && Mathf.Abs(lCruc.MaxDensityCutoff - 1.95f) < 0.001f,
                    "Crucible automation thresholds & Eco mode round-trip via Scribe");
            }
            finally
            {
                System.Globalization.CultureInfo.CurrentCulture = prevCulture;
            }
        }
        finally
        {
            StatDefOf.WorkTableWorkSpeedFactor = prevStat!;
        }
    }

    private static void GrimoireAdvanceAutoLevelPlannerZeroSpQueueFifoSavingScribeAndRespec(RuntimeFixture f)
    {
        LoadBaseDefinitions(f);
        var (pawn, magic, might) = PawnWithComps(true, true);
        magic.MagicData.MagicUserLevel = 1;
        magic.MagicData.MagicAbilityPoints = 0; // ZERO SP currently available!
        might.MightData.MightUserLevel = 1;
        might.MightData.MightAbilityPoints = 0; // ZERO Might SP currently available!

        var firebolt = TorannMagicDefOf.TM_Firebolt ?? f.AddAbility("TM_Firebolt");
        firebolt.label ??= "firebolt";
        MagicPower fbPower = magic.MagicData.MagicPowersIF.First(p => p.abilityDef?.defName == "TM_Firebolt" || p.TMabilityDefs.Any(d => d.defName == "TM_Firebolt"));
        fbPower.learned = false;
        fbPower.learnCost = 1;
        MagicPowerSkill fbPwrSkill = magic.MagicData.GetSkill_Power((TMAbilityDef)fbPower.abilityDef);
        fbPwrSkill.level = 0;
        fbPwrSkill.costToLevel = 2; // 2-SP upgrade to verify strict FIFO multi-level saving!

        MagicPowerSkill regenStat = magic.MagicData.MagicPowerSkill_global_regen[0];
        int baseRegen = regenStat.level;
        MightPowerSkill strStat = might.MightData.MightPowerSkill_global_strength[0];
        int baseStr = strStat.level;

        // 1. Open Grimoire at 0 SP, enable Plan SP mode, and queue a 4-SP Magic build + 2-SP Might build in advance!
        var grimoire = Build(pawn);
        grimoire.PlanModeActive = true;
        Check.Equal(true, grimoire.RemainingMagicPlanBudget >= 150, "Plan SP unlocks future level budget even when current SP == 0");

        // Queue Magic FIFO: Step 1 = Learn Firebolt (1 SP), Step 2 = Firebolt Power +1 (2 SP!), Step 3 = Global Regen +1 (1 SP)
        grimoire.StageMagicLearn(fbPower);
        grimoire.StageMagicSkill((TMAbilityDef)fbPower.abilityDef, fbPower, fbPwrSkill);
        grimoire.StageMagicStat(regenStat);

        // Queue Might FIFO: Step 1 & 2 = Strength +2 (2 SP)
        grimoire.StageMightStat(strStat);
        grimoire.StageMightStat(strStat);

        Check.Equal(5, grimoire.TotalStagedActionsCount, "5 future actions staged at 0 current SP");
        grimoire.CommitStagedPlan();

        // At 0 SP, nothing was purchased yet, and all 3 Magic + 2 Might steps are persisted in AutoSkillPlanQueue!
        Check.Equal(false, fbPower.learned, "At 0 SP, queued spell not yet learned");
        Check.Equal(3, magic.MagicData.AutoSkillPlanQueue.Count, "3 future Magic steps saved in MagicData.AutoSkillPlanQueue");
        Check.Equal(2, might.MightData.AutoSkillPlanQueue.Count, "2 future Might steps saved in MightData.AutoSkillPlanQueue");
        Check.Equal(4, TorannMagic.ClassProgression.TM_GrimoireAutoPlan.CalculateQueuedTotalCost(pawn, magic: true), "Queued Magic plan costs 4 SP total");

        // 2. Verify Scribe save/load persistence of AutoSkillPlanQueue
        var prevCulture = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        try
        {
            string planXml = Path.Combine(f.WorkingDirectory, "grimoire_auto_plan_scribe.xml");
            List<string> savedQ = magic.MagicData.AutoSkillPlanQueue.ToList();
            try
            {
                Scribe.saver.InitSaving(planXml, "PlanScribe");
                Scribe_Collections.Look(ref savedQ, "autoSkillPlanQueue", LookMode.Value);
                Scribe.saver.FinalizeSaving();
            }
            finally { Scribe.ForceStop(); }

            List<string>? loadedQ = null;
            try
            {
                Scribe.loader.InitLoading(planXml);
                Scribe_Collections.Look(ref loadedQ, "autoSkillPlanQueue", LookMode.Value);
                Scribe.loader.FinalizeLoading();
            }
            finally { Scribe.ForceStop(); }
            Check.Equal(3, loadedQ?.Count ?? 0, "AutoSkillPlanQueue persists ordered steps across Scribe");
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = prevCulture;
        }

        // 3. Level-Up #1 (+1 SP): automatically learns Firebolt (Step 1, 1 SP) and suppresses pop-up!
        magic.MagicData.MagicAbilityPoints++;
        bool handled1 = TorannMagic.ClassProgression.TM_GrimoireAutoPlan.OnPawnLeveledUp(pawn, magic: true);
        Check.Equal(true, handled1, "Level-up #1 absorbed by active auto-plan (pop-up suppressed)");
        Check.Equal(true, fbPower.learned && magic.MagicData.MagicAbilityPoints == 0, "Step 1 (Learn Firebolt, 1 SP) auto-purchased on Level-up #1");
        Check.Equal(2, magic.MagicData.AutoSkillPlanQueue.Count, "2 steps remain in queue");

        // 4. Level-Up #2 (+1 SP): next step costs 2 SP (Firebolt Power) — strict FIFO holds 1 SP without skipping ahead to Regen!
        magic.MagicData.MagicAbilityPoints++;
        bool handled2 = TorannMagic.ClassProgression.TM_GrimoireAutoPlan.OnPawnLeveledUp(pawn, magic: true);
        Check.Equal(true, handled2, "Level-up #2 suppressed pop-up while saving 1/2 SP toward 2-SP queued upgrade");
        Check.Equal(0, fbPwrSkill.level, "2-SP skill waits for 2nd point");
        Check.Equal(baseRegen, regenStat.level, "Strict FIFO did not skip ahead to spend 1 SP on later Regen step");
        Check.Equal(1, magic.MagicData.MagicAbilityPoints, "1 SP banked toward 2-SP step");

        // 5. Level-Up #3 (+1 SP -> 2 SP total): automatically buys Firebolt Power (+1, 2 SP)!
        magic.MagicData.MagicAbilityPoints++;
        bool handled3 = TorannMagic.ClassProgression.TM_GrimoireAutoPlan.OnPawnLeveledUp(pawn, magic: true);
        Check.Equal(true, handled3 && fbPwrSkill.level == 1 && magic.MagicData.MagicAbilityPoints == 0,
            "Level-up #3 completes 2-SP Firebolt Power upgrade automatically");

        // 6. Level-Up #4 (+1 SP): automatically buys Global Regen (+1, 1 SP) — completing the Magic plan!
        magic.MagicData.MagicAbilityPoints++;
        bool handled4 = TorannMagic.ClassProgression.TM_GrimoireAutoPlan.OnPawnLeveledUp(pawn, magic: true);
        Check.Equal(true, handled4 && regenStat.level == baseRegen + 1 && magic.MagicData.AutoSkillPlanQueue.Count == 0,
            "Level-up #4 completes final planned Magic upgrade and empties queue");

        // 7. Level-Up #5 (+1 SP with empty queue): returns false so normal level-up notification resumes!
        magic.MagicData.MagicAbilityPoints++;
        bool handled5 = TorannMagic.ClassProgression.TM_GrimoireAutoPlan.OnPawnLeveledUp(pawn, magic: true);
        Check.Equal(false, handled5, "Once auto-plan finishes, subsequent level-up resumes normal notification");

        // 8. Live CompAbilityUserMight.LevelUp() integration test + Respec clears remaining plan queue!
        might.LevelUp(hideNotification: true);
        Check.Equal(baseStr + 1, strStat.level, "CompAbilityUserMight.LevelUp() auto-applies Might plan step #1");
        Check.Equal(1, might.MightData.AutoSkillPlanQueue.Count, "1 Might step still queued before Respec");
        Check.Equal(true, TorannMagic.ClassProgression.TM_SkillPointRespec.TryRespec(pawn, magic: false, out int mightRefund) && mightRefund >= 1,
            "Might Respec refunds auto-spent point");
        Check.Equal(0, might.MightData.AutoSkillPlanQueue.Count, "Respec clears remaining AutoSkillPlanQueue so refunded SP stay unspent");

        // 9. Verify 8-Language Localization Parity for all new Automation & Planner keys!
        string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "RWoM"));
        if (!Directory.Exists(Path.Combine(repoRoot, "v1.7")))
            repoRoot = @"D:\golang\RWoM\RWoM";

        string[] langs = ["English", "Russian", "ChineseSimplified", "Japanese", "Spanish", "Portuguese", "PortugueseBrazilian", "Ukrainian"];
        string[] aetherAutoKeys =
        [
            "TM_AetherAuto_Btn", "TM_AetherAuto_Title", "TM_AetherAuto_SafePresetsBtn", "TM_AetherAuto_DisableAllBtn",
            "TM_AetherPump_StandbyImpurity", "TM_AetherPump_StandbyReserve", "TM_AetherPump_OutCapSlider",
            "TM_AetherOutlet_PausedDensity", "TM_AetherOutlet_RhoCapSlider",
            "TM_ManaCrucible_EcoBtn", "TM_ManaCrucible_EcoToggle", "TM_ManaCrucible_PausedImpurity",
            "TM_ManaCrucible_PausedDensity", "TM_ManaCrucible_WaitingCrafter"
        ];
        string[] plannerKeys = ["TM_Grimoire_PlanModeTip", "TM_Grimoire_PlanClearSaved", "TM_Grimoire_QueuedSpShort"];

        foreach (string lang in langs)
        {
            XDocument aDoc = XDocument.Load(Path.Combine(repoRoot, "v1.7", "Languages", lang, "Keyed", "TM_AetherFlow.xml"));
            var aMap = aDoc.Root!.Elements().ToDictionary(e => e.Name.LocalName, e => e.Value);
            foreach (string k in aetherAutoKeys)
                Check.Equal(true, aMap.TryGetValue(k, out string? v) && !string.IsNullOrWhiteSpace(v), $"{lang} TM_AetherFlow.xml has <{k}>");

            XDocument uDoc = XDocument.Load(Path.Combine(repoRoot, "v1.7", "Languages", lang, "Keyed", "TM_MegaUpdateUX.xml"));
            var uMap = uDoc.Root!.Elements().ToDictionary(e => e.Name.LocalName, e => e.Value);
            foreach (string k in plannerKeys)
                Check.Equal(true, uMap.TryGetValue(k, out string? v) && !string.IsNullOrWhiteSpace(v), $"{lang} TM_MegaUpdateUX.xml has <{k}>");
        }
    }

    private static void PartialPlanetCoverageFrontsStayOnPlayableMapAndMigrateLegacySaves(RuntimeFixture f)
    {
        // 1. Standard 30% planetCoverage world (54 deg spherical cap)
        var world30 = (World)RuntimeHelpers.GetUninitializedObject(typeof(World));
        world30.info = new WorldInfo { seedString = "partial-30-seed", planetCoverage = 0.30f };
        var wc30 = new WorldComponent_AetherCurrents(world30);
        Check.Equal(true, wc30.TryGetPlayableCap(out Vector3 capCenter30, out float capAngle30),
            "30% planetCoverage resolves partial playable spherical cap");
        Check.Equal(true, Mathf.Abs(capAngle30 - 54f) < 0.01f, $"30% planetCoverage cap half-angle is 54 deg: actual {capAngle30}");

        wc30.FinalizeInit(fromLoad: false);
        Check.Equal(6, wc30.ActiveFronts.Count, "30% world seeds 6 active weather fronts");
        Check.Equal(true, wc30.ActiveFronts.Any(fr => fr.Kind == AetherFrontKind.Storm),
            "30% world guarantees at least one active Arcane Cyclone (Storm) on the playable map");
        foreach (var fr in wc30.ActiveFronts)
        {
            Check.Equal(true, wc30.IsDirectionInPlayableWorld(fr.CenterDir, marginDeg: 0.5f),
                $"Initial front {fr.Id} ({fr.Kind}) spawns strictly inside 30% playable map (angle={Vector3.Angle(capCenter30, fr.CenterDir):F1})");
        }

        // 2. Simulate 8 full in-game days of 10-minute steps (8 * 60000 / 600 = 800 steps):
        // Every active front must remain inside the playable continent and >= 1 Cyclone must always be present!
        for (int step = 1; step <= 800; step++)
        {
            wc30.AdvanceGlobalFronts(step * 600, 600);
            if (step % 50 == 0)
            {
                Check.Equal(6, wc30.ActiveFronts.Count, $"Step {step}: playable front count remains refilled at 6");
                Check.Equal(true, wc30.ActiveFronts.Any(fr => fr.Kind == AetherFrontKind.Storm),
                    $"Step {step}: at least one Cyclone (Storm) remains active on the playable map");
                foreach (var fr in wc30.ActiveFronts)
                {
                    Check.Equal(true, wc30.IsDirectionInPlayableWorld(fr.CenterDir, marginDeg: 1.5f),
                        $"Step {step}: front {fr.Id} never wanders into the ungenerated 70% dark void");
                }
            }
        }

        // 3. Legacy Save Migration: fronts saved on the ungenerated back hemisphere (-capCenter30) are purged & replaced on load!
        var frontListField = typeof(WorldComponent_AetherCurrents).GetField("activeFronts", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var legacyList = (List<AetherFrontSystem>)frontListField.GetValue(wc30)!;
        legacyList.Clear();
        for (int i = 0; i < 9; i++)
        {
            legacyList.Add(new AetherFrontSystem
            {
                Id = 900 + i,
                Kind = AetherFrontKind.Storm,
                CenterDir = (-capCenter30).normalized, // Opposite dark ungenerated side of the planet!
                DriftAxis = Vector3.up,
                AngularSpeedRadPerHour = 0.018f,
                RadiusRad = 0.28f,
                Intensity = 0.75f,
                SpawnTick = 0,
                ExpiryTick = 999999
            });
        }
        wc30.FinalizeInit(fromLoad: true);
        Check.Equal(6, wc30.ActiveFronts.Count, "Loading legacy save purges all 9 void-stranded fronts and refills 6 playable fronts");
        Check.Equal(true, wc30.ActiveFronts.All(fr => fr.Id < 900 && wc30.IsDirectionInPlayableWorld(fr.CenterDir, marginDeg: 0.5f)),
            "Every migrated front now sits inside the playable 30% map");

        // 4. Tiny 5% dev world (9 deg cap) scales front count and radius proportionally
        var world5 = (World)RuntimeHelpers.GetUninitializedObject(typeof(World));
        world5.info = new WorldInfo { seedString = "dev-5-seed", planetCoverage = 0.05f };
        var wc5 = new WorldComponent_AetherCurrents(world5);
        wc5.FinalizeInit(fromLoad: false);
        Check.Equal(4, wc5.ActiveFronts.Count, "5% dev world scales target front count to 4");
        Check.Equal(true, wc5.ActiveFronts.All(fr => wc5.IsDirectionInPlayableWorld(fr.CenterDir, marginDeg: 0.5f) && fr.RadiusRad <= 0.08f),
            "5% dev world scales front radii down proportionally and keeps all 4 inside the 9-deg cap");
    }

    private static void AmbientAetherHediffLiveReadoutStatEffectsAnd8LanguageParity(RuntimeFixture f)
    {
        using var sb = new AetherSandbox(20, 20);
        var ambientDef = DefDatabase<HediffDef>.GetNamedSilentFail(AmbientAetherInfluenceUtility.HediffDefName);
        if (ambientDef == null)
        {
            ambientDef = new HediffDef
            {
                defName = AmbientAetherInfluenceUtility.HediffDefName,
                hediffClass = typeof(Hediff_AmbientAether),
                label = "aether flow",
                isBad = false,
                tendable = false,
                makesSickThought = false,
                everCurableByItem = false,
                initialSeverity = 0.5f,
                maxSeverity = 1.0f,
                stages = [new HediffStage { becomeVisible = true }]
            };
            DefDatabase<HediffDef>.Add(ambientDef);
        }
        Check.Equal(typeof(Hediff_AmbientAether), ambientDef.hediffClass, "TM_AmbientAetherInfluenceHD uses Hediff_AmbientAether");
        Check.Equal(false, ambientDef.isBad || ambientDef.tendable || ambientDef.makesSickThought,
            "TM_AmbientAetherInfluenceHD never triggers medical tending or sickness alerts");

        AmbientAetherStatPartRegistrar.Register();

        // 1. Reproduce user screenshot scenario: Colonist & Mage standing on 123% Mana + 9% Wild Aether!
        var (colonist, _, _) = PawnWithComps(false, false);
        var (mage, compMagic, _) = PawnWithComps(true, false);
        IntVec3 wildCell = new(8, 0, 8);
        Set(colonist, "mapIndexOrState", (sbyte)0);
        Set(colonist, "positionInt", wildCell);
        Set(mage, "mapIndexOrState", (sbyte)0);
        Set(mage, "positionInt", wildCell);

        int wildIdx = sb.Flow.Solver!.CellToIndex(wildCell.x, wildCell.z);
        sb.Flow.Solver.ReadDensity[wildIdx] = 1.23f;
        sb.Flow.Solver.ReadImpurity(TMAetherImpurityRegistry.SlotWildSurge)[wildIdx] = 0.09f;

        AmbientAetherInfluenceUtility.EnsureOnPawn(colonist);
        AmbientAetherInfluenceUtility.EnsureOnPawn(mage);
        var colHd = colonist.health.hediffSet.GetFirstHediffOfDef(ambientDef) as Hediff_AmbientAether;
        var mageHd = mage.health.hediffSet.GetFirstHediffOfDef(ambientDef) as Hediff_AmbientAether;
        Check.NotNull(colHd, "Ambient Aether Hediff attached to non-mage colonist");
        Check.NotNull(mageHd, "Ambient Aether Hediff attached to mage colonist");
        Check.Equal(true, colHd!.Visible && mageHd!.Visible, "Ambient Aether Hediff is visible on both pawns");

        // Non-mage at 123% Mana + 9% Wild Aether gets live WorkSpeedGlobal stimulation (+1.44%) & crisp readout
        Check.Equal(true, colHd.LabelInBrackets.Contains("123%") && colHd.LabelInBrackets.Contains("9%"),
            $"Colonist LabelInBrackets reflects 123% mana and 9% Wild Aether: '{colHd.LabelInBrackets}'");
        var workPart = new StatPart_AmbientAether { parentStat = StatDefOf.WorkSpeedGlobal ?? new StatDef { defName = "WorkSpeedGlobal" } };
        float workVal = 1.00f;
        workPart.TransformValue(StatRequest.For(colonist), ref workVal);
        Check.Equal(true, workVal > 1.01f && workVal < 1.03f, $"9% Wild Aether grants live WorkSpeedGlobal micro-boost: {workVal:F4}");
        Check.Equal(true, !string.IsNullOrEmpty(workPart.ExplanationPart(StatRequest.For(colonist))),
            "StatPart_AmbientAether provides vanilla Stat Info Card breakdown");

        // Mage at 123% Mana + 9% Wild Aether (Pure +50% blended toward Wild 100% baseline * 123% density curve = ~1.47x) AND +3.15% Spell Power!
        Check.Equal(true, AmbientAetherInfluenceUtility.Evaluate(mage, out var mageRep), "Evaluate succeeds for mage");
        Check.Equal(true, mageRep.ManaRegenMultiplier > 1.44f && mageRep.ManaRegenMultiplier < 1.51f,
            $"123% Mana + 9% Wild Aether gives ~1.47x Mana Regen: actual {mageRep.ManaRegenMultiplier:F3}");
        Check.Equal(true, Mathf.Abs(mageRep.SpellPowerOffset - 0.0315f) < 0.001f,
            $"9% Wild Aether gives +3.15% live Spell Power: actual {mageRep.SpellPowerOffset:F4}");
        Check.Equal(true, mageHd.LabelInBrackets.Contains("123%") && mageHd.LabelInBrackets.Contains("9%"),
            $"Mage LabelInBrackets shows density, Wild Aether %, regen & power: '{mageHd.LabelInBrackets}'");
        string tip = mageHd.TipStringExtra;
        Check.Equal(true, tip.Contains("123%") && tip.Contains("9%") && tip.Contains("215%") && tip.Contains("25%"),
            $"Mage TipStringExtra breaks down cell mana, dissolved essence, effects, and overload thresholds:\n{tip}");

        // 2. Anima Grace (12%) boosts Natural Healing & Immunity Gain on living pawn
        sb.Flow.Solver.ReadImpurity(TMAetherImpurityRegistry.SlotWildSurge)[wildIdx] = 0f;
        sb.Flow.Solver.ReadImpurity(TMAetherImpurityRegistry.SlotAnimaGrace)[wildIdx] = 0.12f;
        Check.Equal(true, AmbientAetherInfluenceUtility.Evaluate(colonist, out var animaRep)
            && animaRep.InjuryHealingOffset > 0.02f && animaRep.ImmunityGainOffset > 0.01f,
            $"12% Anima Grace grants live natural healing (+{animaRep.InjuryHealingOffset:P1}) and immunity (+{animaRep.ImmunityGainOffset:P1})");

        // 3. Disabling Aether Flow in Mod Settings immediately flags Hediff_AmbientAether for removal
        Settings.Instance!.enableAetherFlow = false;
        Check.Equal(false, colHd.Visible, "Hediff hides immediately when Aether Flow is disabled");
        Check.Equal(true, colHd.ShouldRemove, "Hediff auto-removes when Aether Flow is disabled");
        Settings.Instance.enableAetherFlow = true;

        // 4. Verify 8-language parity for all 33 TM_AmbientHd_* keys + DefInjected HediffDef
        string repoRoot = f.Repository;
        string[] langs = ["English", "Russian", "Ukrainian", "ChineseSimplified", "Japanese", "Spanish", "Portuguese", "PortugueseBrazilian"];
        XDocument enDoc = XDocument.Load(Path.Combine(repoRoot, "v1.7", "Languages", "English", "Keyed", "TM_AetherFlow.xml"));
        var expectedAmbientKeys = enDoc.Root!.Elements()
            .Select(e => e.Name.LocalName)
            .Where(n => n.StartsWith("TM_AmbientHd_", StringComparison.Ordinal))
            .ToList();
        Check.Equal(33, expectedAmbientKeys.Count, "33 TM_AmbientHd_* keys defined in English");

        foreach (string lang in langs)
        {
            XDocument lDoc = XDocument.Load(Path.Combine(repoRoot, "v1.7", "Languages", lang, "Keyed", "TM_AetherFlow.xml"));
            var lMap = lDoc.Root!.Elements().ToDictionary(e => e.Name.LocalName, e => e.Value);
            foreach (string k in expectedAmbientKeys)
                Check.Equal(true, lMap.TryGetValue(k, out string? val) && !string.IsNullOrWhiteSpace(val), $"{lang} TM_AetherFlow.xml has <{k}>");

            if (lang != "English")
            {
                XDocument hdDoc = XDocument.Load(Path.Combine(repoRoot, "v1.7", "Languages", lang, "DefInjected", "HediffDef", "TM_AetherFlow_Defs.xml"));
                var hdMap = hdDoc.Root!.Elements().ToDictionary(e => e.Name.LocalName, e => e.Value);
                Check.Equal(true, hdMap.ContainsKey("TM_AmbientAetherInfluenceHD.label") && hdMap.ContainsKey("TM_AmbientAetherInfluenceHD.description"),
                    $"{lang} DefInjected HediffDef has TM_AmbientAetherInfluenceHD");
            }
        }
    }

    private static void DynamicGlobalAndLocalWindEvolutionAndVoidMonolithSeepage(RuntimeFixture f)
    {
        _ = f;
        // 1. Global Planetary Leyline Rossby-Wave Meanders & Barometric Surge/Drain Wind Circulation
        using var sb = new AetherSandbox(26, 26);
        var world = (World)RuntimeHelpers.GetUninitializedObject(typeof(World));
        world.info = new WorldInfo { seedString = "rwom-dynamic-wind-seed" };
        var wc = new WorldComponent_AetherCurrents(world);
        wc.FinalizeInit(fromLoad: false);
        var frontList = (List<AetherFrontSystem>)typeof(WorldComponent_AetherCurrents)
            .GetField("activeFronts", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(wc)!;
        frontList.Clear();

        Vector3 probeDir = new Vector3(0.45f, 0.35f, 0.82f).normalized;
        Set(sb.Game.tickManager, "ticksGameInt", 2000);
        WorldAetherSample g0 = wc.SampleDirection(probeDir, 0);

        Set(sb.Game.tickManager, "ticksGameInt", 26000);
        WorldAetherSample g1 = wc.SampleDirection(probeDir, 0);

        Set(sb.Game.tickManager, "ticksGameInt", 52000);
        WorldAetherSample g2 = wc.SampleDirection(probeDir, 0);

        float worldShift01 = Vector2.Angle(g0.LocalWind2D, g1.LocalWind2D) + Mathf.Abs(g0.BaseLeylineStrength - g1.BaseLeylineStrength) * 40f;
        float worldShift02 = Vector2.Angle(g0.LocalWind2D, g2.LocalWind2D) + Mathf.Abs(g0.BaseLeylineStrength - g2.BaseLeylineStrength) * 40f;
        Check.Equal(true, Mathf.Max(worldShift01, worldShift02) > 4.0f,
            $"Planetary leyline Rossby waves evolve wind bearing & meander strength over time (shift01={worldShift01:F2}, shift02={worldShift02:F2})");

        // Verify Surge (anticyclonic outward breeze) vs Drain (inward low-pressure draft) deflect regional wind!
        Vector3 frontNeighbor = Vector3.Slerp(probeDir, Vector3.up, 0.12f).normalized;
        frontList.Add(new AetherFrontSystem
        {
            Id = 901,
            Kind = AetherFrontKind.Surge,
            CenterDir = frontNeighbor,
            DriftAxis = Vector3.right,
            AngularSpeedRadPerHour = 0.025f,
            RadiusRad = 0.28f,
            Intensity = 1.0f,
            SpawnTick = 52000,
            ExpiryTick = 140000
        });
        WorldAetherSample withSurge = wc.SampleDirection(probeDir, 0);
        frontList[0].Kind = AetherFrontKind.Drain;
        WorldAetherSample withDrain = wc.SampleDirection(probeDir, 0);
        Check.Equal(true, (withSurge.LocalWind2D - withDrain.LocalWind2D).magnitude > 0.08f,
            $"Passing global Surge vs Drain fronts generate distinct barometric regional wind shifts (delta={(withSurge.LocalWind2D - withDrain.LocalWind2D).magnitude:F3})");

        // 2. Local Map Diurnal/Synoptic Wind-Veer Rotation, Weather Coupling & Drifting Micro-Leyline Ribbons
        Vector2 baseWind = new Vector2(0.14f, 0.04f);
        float minAng = 999f, maxAng = -999f;
        for (int t = 0; t <= 60000; t += 3750)
        {
            Vector2 w = sb.Flow.EvaluateLocalWeatherModulatedWind(baseWind, t);
            float ang = Mathf.Atan2(w.y, w.x) * Mathf.Rad2Deg;
            if (ang < minAng) minAng = ang;
            if (ang > maxAng) maxAng = ang;
        }
        Check.Equal(true, (maxAng - minAng) > 45f,
            $"Local mana wind rotates smoothly across >45 deg over a 24h cycle (span={maxAng - minAng:F1} deg)");

        // Weather coupling: Thunderstorm accelerates & veers vs Fog calms
        var weatherMgr = (WeatherManager)RuntimeHelpers.GetUninitializedObject(typeof(WeatherManager));
        weatherMgr.curWeather = new WeatherDef { defName = "Fog" };
        Set(sb.Map, "weatherManager", weatherMgr);
        Vector2 fogWind = sb.Flow.EvaluateLocalWeatherModulatedWind(baseWind, 12000);
        weatherMgr.curWeather = new WeatherDef { defName = "RainyThunderstorm" };
        Vector2 stormWind = sb.Flow.EvaluateLocalWeatherModulatedWind(baseWind, 12000);
        Check.Equal(true, stormWind.magnitude > fogWind.magnitude * 1.45f,
            $"Stormy weather drives significantly stronger local mana flow than fog (storm={stormWind.magnitude:F3}, fog={fogWind.magnitude:F3})");
        weatherMgr.curWeather = new WeatherDef { defName = "Clear" };

        // Drifting micro-leyline ribbons: NaturalResonance shifts across hours instead of staying frozen!
        float[] snapRes0 = (float[])sb.Flow.Solver!.NaturalResonance.Clone();
        sb.Flow.RefreshDynamicNaturalResonance(2000, new Vector2(0.15f, 0.02f));
        Array.Copy(sb.Flow.Solver.NaturalResonance, snapRes0, snapRes0.Length);
        sb.Flow.RefreshDynamicNaturalResonance(22000, new Vector2(0.03f, 0.15f));
        float meanResDelta = 0f;
        for (int i = 0; i < snapRes0.Length; i++)
            meanResDelta += Mathf.Abs(sb.Flow.Solver.NaturalResonance[i] - snapRes0[i]);
        meanResDelta /= snapRes0.Length;
        Check.Equal(true, meanResDelta > 0.04f,
            $"Micro-leyline NaturalResonance ribbons drift and pivot across the colony over time (meanDelta={meanResDelta:F4})");

        // 3. Indestructible 3x3 Anomaly VoidMonolith Void Haze Seepage & Containment Wall Sealing!
        ThingDef monolithDef = MakeHeadlessThingDef("VoidMonolith", typeof(Building), 3, 3);
        monolithDef.category = ThingCategory.Building;
        monolithDef.passability = Traversability.Impassable;
        monolithDef.fillPercent = 1.0f;
        var priorDef = DefDatabase<ThingDef>.GetNamedSilentFail("VoidMonolith");
        if (priorDef == null) DefDatabase<ThingDef>.Add(monolithDef);
        else monolithDef = priorDef;

        try
        {
            Building monolith = SpawnSandboxBuilding(sb, monolithDef, new IntVec3(12, 0, 12));
            sb.Map.listerThings.Add(monolith);
            sb.Flow.RegisterThing(monolith);
            Check.Equal(true, monolith.OccupiedRect().Width == 3 && monolith.OccupiedRect().Height == 3,
                "VoidMonolith occupies 3x3 footprint centered at (12,0,12)");

            sb.Flow.StepNowSynchronously(24);

            // Check open cells outside the 3x3 monolith (which spans x=11..13, z=11..13):
            float openPerimeterMax = 0f;
            float openMidRangeMax = 0f;
            foreach (IntVec3 adj in monolith.OccupiedRect().ExpandedBy(1).EdgeCells)
            {
                if (sb.Flow.Solver.InBounds(adj.x, adj.z))
                    openPerimeterMax = Mathf.Max(openPerimeterMax, sb.Flow.SampleCell(adj).Impurity3);
            }
            foreach (IntVec3 mid in monolith.OccupiedRect().ExpandedBy(3).EdgeCells)
            {
                if (sb.Flow.Solver.InBounds(mid.x, mid.z))
                    openMidRangeMax = Mathf.Max(openMidRangeMax, sb.Flow.SampleCell(mid).Impurity3);
            }
            Check.Equal(true, openPerimeterMax > 0.25f && openMidRangeMax > 0.04f,
                $"3x3 VoidMonolith actively seeps Void Haze out into surrounding air and downwind (perim={openPerimeterMax:F3}, range3={openMidRangeMax:F3})");

            // Now build a flush 5x5 Faraday Blocking Wall containment chamber around the indestructible 3x3 VoidMonolith!
            ThingDef blockWallDef = MakeHeadlessThingDef("TM_AetherBlockingWall", typeof(Building), 1, 1);
            blockWallDef.passability = Traversability.Impassable;
            blockWallDef.fillPercent = 1.0f;
            foreach (IntVec3 wallCell in monolith.OccupiedRect().ExpandedBy(1).EdgeCells)
            {
                SpawnSandboxBuilding(sb, blockWallDef, wallCell);
            }
            // Purge pre-existing outdoor Void Haze outside the 5x5 containment chamber, then run 24 steps
            CellRect chamber = monolith.OccupiedRect().ExpandedBy(1);
            for (int z = 0; z < sb.Flow.Solver.Height; z++)
            {
                for (int x = 0; x < sb.Flow.Solver.Width; x++)
                {
                    if (!chamber.Contains(new IntVec3(x, 0, z)))
                        sb.Flow.Solver.ConsumeImpurityImmediate(sb.Flow.Solver.CellToIndex(x, z), TMAetherImpurityRegistry.SlotVoidHaze, 1f);
                }
            }
            sb.Flow.StepNowSynchronously(24);

            float outsideLeakMax = 0f;
            foreach (IntVec3 outside in chamber.ExpandedBy(1).EdgeCells)
            {
                if (sb.Flow.Solver.InBounds(outside.x, outside.z))
                    outsideLeakMax = Mathf.Max(outsideLeakMax, sb.Flow.SampleCell(outside).Impurity3);
            }
            Check.Equal(true, outsideLeakMax < 0.002f,
                $"Faraday Blocking Wall chamber around VoidMonolith seals 100% of Void Haze inside (leak={outsideLeakMax:F5})");
        }
        finally
        {
            if (priorDef == null)
            {
                var keep = DefDatabase<ThingDef>.AllDefsListForReading.Where(d => d != monolithDef).ToList();
                DefDatabase<ThingDef>.Clear();
                foreach (var d in keep) DefDatabase<ThingDef>.Add(d);
            }
        }
    }

    private static void AmbientManaDrain50ThresholdAirDrawCrystalImplantGolemSiphonDeathNecroAndEssenceMultipliers(RuntimeFixture f)
    {
        LoadBaseDefinitions(f);
        using var sb = new AetherSandbox(24, 24);
        var solver = sb.Flow.Solver!;

        HediffDef? muteDef = DefDatabase<HediffDef>.GetNamedSilentFail("TM_AetherMuteHD");
        if (muteDef == null)
        {
            muteDef = new HediffDef
            {
                defName = "TM_AetherMuteHD",
                label = "aether mute",
                hediffClass = typeof(HediffWithComps),
                initialSeverity = 0.35f,
                maxSeverity = 1.0f
            };
            DefDatabase<HediffDef>.Add(muteDef);
        }

        // Helper to set a uniform 3x3 cluster density & single impurity slot around a test cell
        void SetupCluster(IntVec3 center, float density, int impSlot = -1, float impStrength = 0f)
        {
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    IntVec3 c = new(center.x + dx, 0, center.z + dz);
                    if (!solver.InBounds(c.x, c.z)) continue;
                    int idx = solver.CellToIndex(c.x, c.z);
                    solver.SetDensityImmediate(idx, density);
                    for (int s = 0; s < 4; s++)
                        solver.ConsumeImpurityImmediate(idx, s, 10f);
                    if (impSlot >= 0 && impStrength > 0f)
                        solver.AddImpurityImmediate(idx, impSlot, impStrength);
                }
            }
        }

        var (mage, compMagic, _) = PawnWithComps(true, false);
        mage.thingIDNumber = 99401;
        IntVec3 magePos = new(10, 0, 10);
        mage.SetPositionDirect(magePos);
        Set(mage, "mapIndexOrState", (sbyte)0);
        Set(mage, "factionInt", new Faction { def = new FactionDef { defName = "TestPlayerColony", isPlayer = true } });
        mage.ageTracker = new Pawn_AgeTracker(mage);
        Set(mage.ageTracker, "ageBiologicalTicksInt", 20L * 3600000);
        mage.apparel ??= new Pawn_ApparelTracker(mage);
        sb.Map.gameConditionManager ??= new GameConditionManager(sb.Map);
        compMagic!.mpRegenRate = 1f;
        compMagic.maxMP = 1f;
        TorannMagicDefOf.TM_Mana ??= new NeedDef { defName = "TM_Mana", needClass = typeof(Need_Mana) };
        var mana = new Need_Mana(mage) { def = TorannMagicDefOf.TM_Mana, ticksUntilBaseSet = 0 };
        Set(mana, "lastParacyteCheck", int.MaxValue);
        mage.needs.AllNeeds.RemoveAll(n => n is Need_Mana);
        mage.needs.AllNeeds.Add(mana);
        mana.CurLevel = 0.50f;

        // 0. When Aether Flow is DISABLED in settings, mana recovery, golem drain, and death work 100% classically!
        Settings.Instance!.enableAetherFlow = false;
        SetupCluster(magePos, 0.00f); // 0% vacuum should NOT drain when Aether is disabled
        float beforeClassic = mana.CurLevel;
        mana.GainNeed(1.0f);
        Check.Equal(true, mana.CurLevel > beforeClassic,
            $"With enableAetherFlow=false, mage recovers mana normally even at 0% solver density ({beforeClassic:F3} -> {mana.CurLevel:F3})");

        var (golemPawn, _, _) = PawnWithComps(false, false);
        golemPawn.thingIDNumber = 99402;
        IntVec3 golemPos = new(14, 0, 14);
        golemPawn.SetPositionDirect(golemPos);
        Set(golemPawn, "mapIndexOrState", (sbyte)0);
        var golemEnergy = new TorannMagic.Golems.Need_GolemEnergy(golemPawn)
        {
            def = new NeedDef { defName = "TM_GolemEnergy", needClass = typeof(TorannMagic.Golems.Need_GolemEnergy) }
        };
        golemEnergy.CurLevel = 500f;
        SetupCluster(golemPos, 1.80f);
        golemEnergy.NeedInterval();
        Check.Equal(true, Mathf.Abs(golemEnergy.CurLevel - 499f) < 0.01f,
            $"With enableAetherFlow=false, golem drains classic 1.0 upkeep without ambient siphon (got {golemEnergy.CurLevel:F2})");

        Settings.Instance.enableAetherFlow = true;

        // 1. Poor Mana (<50%): mages lose mana even from 100% full, clamping cleanly at 0 without TM_ManaSickness!
        SetupCluster(magePos, 0.15f);
        mana.CurLevel = mana.MaxLevel;
        mana.GainNeed(1.0f);
        Check.Equal(true, mana.CurLevel < mana.MaxLevel,
            $"In poor mana (<50%), mage loses mana from full ({mana.MaxLevel:F3} -> {mana.CurLevel:F3})");
        mana.CurLevel = 0.001f;
        for (int i = 0; i < 6; i++)
            mana.GainNeed(1.0f);
        Check.Equal(true, Mathf.Abs(mana.CurLevel) < 1e-5f, "Poor-mana dissipation clamps cleanly at 0 MP");
        bool hasSickness = TorannMagicDefOf.TM_ManaSickness != null
            && mage.health.hediffSet.HasHediff(TorannMagicDefOf.TM_ManaSickness);
        Check.Equal(false, hasSickness, "Ambient poor-mana dissipation to 0 MP does NOT inflict undead-debt Mana Sickness");

        // 2 & 3. 50%+ Pure Mana replenishes at +50% (1.50x) AND physically draws mana from surrounding air!
        SetupCluster(magePos, 1.00f);
        float airBefore = sb.Flow.SampleCell(magePos).Density;
        mana.CurLevel = 0.40f;
        float multPure = sb.Flow.EvaluateOrConsumeMageRegenFactor(mage, 0.06f, out _);
        float airAfter = sb.Flow.SampleCell(magePos).Density;
        Check.Equal(true, Mathf.Abs(multPure - 1.50f) < 0.03f, $"100% Pure Aether grants +50% (1.50x) recovery (got {multPure:F3})");
        Check.Equal(true, airAfter < airBefore - 0.01f, $"Mana replenishment physically draws ambient mana from air ({airBefore:F3} -> {airAfter:F3})");

        // Crystal-overcharged Magical Implant protects & feeds mage at 1.50x inside <50% poor mana by burning crystal ticks!
        var impHdDef = new HediffDef
        {
            defName = "TM_TestCrystalImplantHD",
            label = "test arcane implant",
            hediffClass = typeof(HediffWithComps),
            comps = [new TorannMagic.Implants.HediffCompProperties_ArcaneImplant { mpRegenRate = 0.10f }]
        };
        var impHd = new HediffWithComps { def = impHdDef, pawn = mage };
        var impComp = new TorannMagic.Implants.HediffComp_ArcaneImplant
        {
            parent = impHd,
            props = impHdDef.comps[0]
        };
        impHd.comps = [impComp];
        mage.health.hediffSet.hediffs.Add(impHd);
        impComp.ActivateCrystalOvercharge(TorannMagic.Implants.HediffComp_ArcaneImplant.DefaultOverchargeTicks);

        SetupCluster(magePos, 0.15f); // 15% poor mana
        float poorAirBefore = sb.Flow.SampleCell(magePos).Density;
        int ticksBefore = impComp.OverchargeTicksRemaining;
        float crystalProtectedMult = sb.Flow.EvaluateOrConsumeMageRegenFactor(mage, 0.06f, out _);
        int ticksAfter = impComp.OverchargeTicksRemaining;
        float poorAirAfter = sb.Flow.SampleCell(magePos).Density;
        Check.Equal(true, Mathf.Abs(crystalProtectedMult - 1.50f) < 0.02f,
            $"Crystal-overcharged implant feeds mage at 1.50x even in 15% poor mana (got {crystalProtectedMult:F2}x)");
        Check.Equal(true, ticksAfter < ticksBefore - 200,
            $"Overcharged implant accelerates crystal tick burn in <50% poor mana ({ticksBefore} -> {ticksAfter})");
        Check.Equal(true, Mathf.Abs(poorAirAfter - poorAirBefore) < 0.0001f,
            "Crystal-overcharged implant feeds from internal crystal without drawing poor ambient air");
        mage.health.hediffSet.hediffs.Remove(impHd);

        // 6. Essence Multipliers: Anima (+50%), Wild (100%), Necrotic (-50% vs Necromancer/Lich immune), Void (25% + Silence)!
        SetupCluster(magePos, 1.00f, TMAetherImpurityRegistry.SlotAnimaGrace, 0.35f);
        float multAnima = sb.Flow.EvaluateOrConsumeMageRegenFactor(mage, 0.04f, out _);
        Check.Equal(true, Mathf.Abs(multAnima - 1.50f) < 0.03f, $"Anima Grace grants +50% (1.50x) mana recovery (got {multAnima:F3})");

        SetupCluster(magePos, 1.00f, TMAetherImpurityRegistry.SlotWildSurge, 0.35f);
        float multWild = sb.Flow.EvaluateOrConsumeMageRegenFactor(mage, 0.04f, out _);
        Check.Equal(true, Mathf.Abs(multWild - 1.00f) < 0.03f, $"Wild Aether grants 100% (1.00x) baseline mana recovery (got {multWild:F3})");

        SetupCluster(magePos, 1.00f, TMAetherImpurityRegistry.SlotNecrotic, 0.35f);
        float multNecroNormal = sb.Flow.EvaluateOrConsumeMageRegenFactor(mage, 0.04f, out _);
        Check.Equal(true, Mathf.Abs(multNecroNormal - 0.50f) < 0.03f, $"Necrotic mana imposes -50% (0.50x) on ordinary mages (got {multNecroNormal:F3})");

        // Grant Necromancer trait -> immune to Necrotic -50% penalty!
        TraitDef necroTraitDef = TorannMagicDefOf.Necromancer ?? new TraitDef { defName = "Necromancer", degreeDatas = [new TraitDegreeData { label = "necromancer", degree = 4 }] };
        TorannMagicDefOf.Necromancer ??= necroTraitDef;
        var necroTrait = new Trait(necroTraitDef, necroTraitDef.degreeDatas.FirstOrDefault()?.degree ?? 0);
        mage.story.traits.allTraits.Add(necroTrait);
        SetupCluster(magePos, 1.00f, TMAetherImpurityRegistry.SlotNecrotic, 0.35f);
        float multNecroImmune = sb.Flow.EvaluateOrConsumeMageRegenFactor(mage, 0.04f, out _);
        Check.Equal(true, multNecroImmune >= 1.05f, $"Necromancer is immune to Necrotic mana penalty (got {multNecroImmune:F3}x)");

        // Void Haze (>=20%): 25% (0.25x) recovery AND applies TM_AetherMuteHD silence to ALL mages (including Necromancer/Lich)!
        Check.Equal(false, AetherTacticalCombatUtility.IsAetherMuted(mage), "Mage starts unsilenced");
        SetupCluster(magePos, 1.00f, TMAetherImpurityRegistry.SlotVoidHaze, 0.30f);
        float multVoid = sb.Flow.EvaluateOrConsumeMageRegenFactor(mage, 0.04f, out _);
        Check.Equal(true, Mathf.Abs(multVoid - 0.25f) < 0.03f, $"Void mana reduces recovery to 25% (0.25x) (got {multVoid:F3})");
        Check.Equal(true, AetherTacticalCombatUtility.IsAetherMuted(mage), "Replenishing mana in Void Haze (>=20%) applies Aether Silence (TM_AetherMuteHD)!");

        // Also verify Lich (Undead) immunity to Necrotic AND vulnerability to Void Silence!
        mage.story.traits.allTraits.Remove(necroTrait);
        mage.health.hediffSet.hediffs.Clear();
        HediffDef lichHdDef = TorannMagicDefOf.TM_LichHD ?? new HediffDef { defName = "TM_LichHD", hediffClass = typeof(Hediff) };
        TorannMagicDefOf.TM_LichHD ??= lichHdDef;
        mage.health.hediffSet.hediffs.Add(new Hediff { def = lichHdDef, pawn = mage, Severity = 1f });
        SetupCluster(magePos, 1.00f, TMAetherImpurityRegistry.SlotNecrotic, 0.35f);
        float multLichNecro = sb.Flow.EvaluateOrConsumeMageRegenFactor(mage, 0.04f, out _);
        Check.Equal(true, multLichNecro >= 1.05f, $"Lich is immune to Necrotic mana penalty (got {multLichNecro:F3}x)");
        SetupCluster(magePos, 1.00f, TMAetherImpurityRegistry.SlotVoidHaze, 0.30f);
        _ = sb.Flow.EvaluateOrConsumeMageRegenFactor(mage, 0.04f, out _);
        Check.Equal(true, AetherTacticalCombatUtility.IsAetherMuted(mage), "Void Haze silences Liches too per design!");
        mage.health.hediffSet.hediffs.Clear();

        // 4. Golems: Standby workstation draws air; active moving golem siphons air & roams forever in >=125% rich mana!
        ThingDef stationDef = MakeHeadlessThingDef("TM_TestDormantGolemStation", typeof(Building), 1, 1);
        var stationComp = new TorannMagic.Golems.CompGolemEnergyHandler
        {
            props = new TorannMagic.Golems.CompProperties_GolemEnergyHandler
            {
                storedEnergyMax = 1000f,
                selfChargePerHour = 2500f, // 1.0 per RegenPowerSelf tick
                efficiency = 0.5f
            }
        };
        IntVec3 stationPos = new(5, 0, 5);
        SpawnSandboxBuilding(sb, stationDef, stationPos, [stationComp]);
        SetupCluster(stationPos, 1.10f);
        float stationAirBefore = sb.Flow.SampleCell(stationPos).Density;
        for (int t = 0; t < 20; t++)
            stationComp.RegenPowerSelf();
        float stationAirAfter = sb.Flow.SampleCell(stationPos).Density;
        Check.Equal(true, stationComp.StoredEnergy > 5f && stationAirAfter < stationAirBefore - 0.05f,
            $"Dormant golem standby charges energy ({stationComp.StoredEnergy:F1}) while drawing ambient mana from air ({stationAirBefore:F3} -> {stationAirAfter:F3})");

        // Active Golem in <50% poor mana loses full upkeep; in >=125% rich mana roams indefinitely at 100% energy!
        SetupCluster(golemPos, 0.25f);
        golemEnergy.CurLevel = 800f;
        golemEnergy.NeedInterval();
        Check.Equal(true, Mathf.Abs(golemEnergy.CurLevel - 799f) < 0.01f, "Active golem in <50% poor mana gets 0 ambient siphon");

        golemEnergy.CurLevel = 995f;
        for (int step = 0; step < 15; step++)
        {
            SetupCluster(golemPos, 1.45f); // Rich 145% mana region
            golemEnergy.NeedInterval();
        }
        float richGolemAir = sb.Flow.SampleCell(golemPos).Density;
        Check.Equal(true, golemEnergy.CurLevel > 996.5f && richGolemAir < 1.45f,
            $"Active golem in 145% rich mana siphons >100% upkeep from air, climbing from 995.0 to {golemEnergy.CurLevel:F1}/1000 for perpetual roaming!");

        // 5. Death Release: Mechanoid = 0, Animal = small necrotic puff, Humanlike = standard necrotic, Full Mage = massive corrupted necrotic burst + 0 MP!
        IntVec3 deathPos = new(18, 0, 18);
        SetupCluster(deathPos, 0.80f);
        var (mechPawn, _, _) = PawnWithComps(false, false);
        FleshTypeDefOf.Mechanoid ??= new FleshTypeDef { defName = "Mechanoid" };
        Set(mechPawn.def.race, "fleshType", FleshTypeDefOf.Mechanoid);
        Check.Equal(false, AetherDeathReleaseUtility.ShouldEmitDeathNecrotic(mechPawn), "Mechanoids never emit necrotic mana on death");

        SetupCluster(deathPos, 0.80f);
        AetherDeathReleaseUtility.EmitDeathNecroticBurst(sb.Map, deathPos, isMage: false, storedMana: 0f, isAnimal: true, bodySize: 0.55f);
        float animalNecro = sb.Flow.SampleCell(deathPos).Impurity0;
        float animalRhoDelta = sb.Flow.SampleCell(deathPos).Density - 0.80f;

        SetupCluster(deathPos, 0.80f);
        AetherDeathReleaseUtility.EmitDeathNecroticBurst(sb.Map, deathPos, isMage: false, storedMana: 0f, isAnimal: false, bodySize: 1.0f);
        float humanNecro = sb.Flow.SampleCell(deathPos).Impurity0;
        float humanRhoDelta = sb.Flow.SampleCell(deathPos).Density - 0.80f;

        // End-to-end PreDeathSnapshot + PostDeathRelease on a full-mana Mage (1.0f MP)
        SetupCluster(deathPos, 0.80f);
        mage.SetPositionDirect(deathPos);
        mana.CurLevel = 1.00f;
        var preSnap = AetherDeathReleaseUtility.CapturePreDeathSnapshot(mage);
        Check.Equal(true, preSnap.Valid && preSnap.IsMage && Mathf.Abs(preSnap.StoredMana - 1.00f) < 0.01f,
            "CapturePreDeathSnapshot captures live mage stored mana before death");
        // Simulate Pawn.Kill transitioning healthState to Dead
        Set(mage.health, "healthState", PawnHealthState.Dead);
        int burstCells = AetherDeathReleaseUtility.ProcessPostDeathRelease(mage, preSnap);
        float mageNecro = sb.Flow.SampleCell(deathPos).Impurity0;
        float mageRhoDelta = sb.Flow.SampleCell(deathPos).Density - 0.80f;
        float outerRingNecro = sb.Flow.SampleCell(new IntVec3(deathPos.x + 3, 0, deathPos.z)).Impurity0;

        Check.Equal(true, animalNecro > 0.08f && humanNecro > animalNecro * 1.8f,
            $"Animals release less necrotic mana than humans (animal={animalNecro:F3}, human={humanNecro:F3})");
        Check.Equal(true, mageNecro > humanNecro * 1.5f && mageRhoDelta > humanRhoDelta * 2.5f && outerRingNecro > 0.15f && burstCells >= 25,
            $"Dying mage corrupts all stored mana into a large Necrotic Miasma burst (necro={mageNecro:F3}, dRho=+{mageRhoDelta:F3}, r3={outerRingNecro:F3}, cells={burstCells})");
        Check.Equal(true, Mathf.Abs(mana.CurLevel) < 1e-5f, "Dying mage's stored mana is completely released (0 MP remaining)");
    }

    private static void WildManaBloomHighCapacityGrowthImpurityCrustLayeredReverseDissolutionLossyHarvestAnd20Sprites(RuntimeFixture f)
    {
        // 1. Verify XML ThingDef (1x1), all 20 128x128 RGBA stage & impurity-crust PNGs, and 8-language localization parity
        string defsPath = Path.Combine(f.Repository, "v1.7", "Defs", "AetherFlow", "TM_AetherFlow_Defs.xml");
        XDocument doc = XDocument.Load(defsPath);
        var bloomEl = doc.Root!.Elements("ThingDef").FirstOrDefault(e => e.Element("defName")?.Value == "TM_WildManaBloom");
        Check.NotNull(bloomEl, "TM_WildManaBloom ThingDef exists in TM_AetherFlow_Defs.xml");
        Check.Equal("(1,1)", bloomEl!.Element("size")?.Value, "TM_WildManaBloom is 1x1 cell");
        Check.Equal("TorannMagic.AetherFlow.Building_WildManaBloom", bloomEl.Element("thingClass")?.Value, "TM_WildManaBloom thingClass");

        // Verify rebalanced self-growing Mana Crystal bar economy (lower MarketValue + 0.35 SellPriceFactor)
        var crystalBaseEl = doc.Root.Elements("ThingDef").FirstOrDefault(e => e.Attribute("Name")?.Value == "TM_AetherCrystalBase");
        Check.NotNull(crystalBaseEl, "TM_AetherCrystalBase exists");
        Check.Equal("0.35", crystalBaseEl!.Element("statBases")?.Element("SellPriceFactor")?.Value,
            "TM_AetherCrystalBase sets SellPriceFactor=0.35 so raw purple crystal bars are arcane fuel rather than a cash-crop exploit");
        var wildCrystalXml = doc.Root.Elements("ThingDef").FirstOrDefault(e => e.Element("defName")?.Value == "TM_ManaCrystal_Wild");
        Check.Equal("18", wildCrystalXml?.Element("statBases")?.Element("MarketValue")?.Value,
            "TM_ManaCrystal_Wild MarketValue rebalanced from 52 to 18");

        string texDir = Path.Combine(f.Repository, "v1.7", "Textures", "Buildings", "AetherFlow", "WildManaBloom");
        for (int st = 1; st <= 5; st++)
        {
            foreach (string suffix in new[] { "", "_necrotic", "_void", "_anima" })
            {
                string png = Path.Combine(texDir, $"WildManaBloom_Stage{st}{suffix}.png");
                Check.Equal(true, File.Exists(png), $"Sprite exists: WildManaBloom_Stage{st}{suffix}.png");
                byte[] hdr = File.ReadAllBytes(png);
                int w = (hdr[16] << 24) | (hdr[17] << 16) | (hdr[18] << 8) | hdr[19];
                int h = (hdr[20] << 24) | (hdr[21] << 16) | (hdr[22] << 8) | hdr[23];
                Check.Equal(128, w, $"Stage{st}{suffix} width 128");
                Check.Equal(128, h, $"Stage{st}{suffix} height 128");
            }
        }

        string[] allLangs = { "English", "Russian", "ChineseSimplified", "Japanese", "Spanish", "Portuguese", "PortugueseBrazilian", "Ukrainian" };
        foreach (string lang in allLangs)
        {
            string keyedFile = Path.Combine(f.Repository, "v1.7", "Languages", lang, "Keyed", "TM_AetherFlow.xml");
            XDocument kDoc = XDocument.Load(keyedFile);
            Check.NotNull(kDoc.Root!.Element("TM_WildManaBloom_HarvestLabel"), $"{lang} has TM_WildManaBloom_HarvestLabel");
            Check.NotNull(kDoc.Root.Element("TM_WildManaBloom_StateDissolvingCrust"), $"{lang} has TM_WildManaBloom_StateDissolvingCrust");
            Check.NotNull(kDoc.Root.Element("TM_WildManaBloom_StateDissolvingWild"), $"{lang} has TM_WildManaBloom_StateDissolvingWild");
            if (lang != "English")
            {
                string defInjFile = Path.Combine(f.Repository, "v1.7", "Languages", lang, "DefInjected", "ThingDef", "TM_AetherFlow_Defs.xml");
                XDocument dDoc = XDocument.Load(defInjFile);
                Check.NotNull(dDoc.Root!.Element("TM_WildManaBloom.label"), $"{lang} has TM_WildManaBloom.label");
            }
        }

        // 2. Nucleation (> 200%), Anti-Spam Spacing (MinBloomSpacing = 9), High-Capacity Growth, Impurity Crust, & Reverse Dissolution (< 50%)
        using var sb = new AetherSandbox(24, 24);
        var solver = sb.Flow.Solver!;

        var oldDefs = DefDatabase<ThingDef>.AllDefsListForReading.ToArray();
        try
        {
            ThingDef? bloomDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_WildManaBloom");
            if (bloomDef == null)
            {
                bloomDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
                bloomDef.defName = "TM_WildManaBloom";
                bloomDef.thingClass = typeof(Building_WildManaBloom);
                bloomDef.category = ThingCategory.Building;
                bloomDef.size = new IntVec2(1, 1);
                bloomDef.passability = Traversability.PassThroughOnly;
                bloomDef.comps = new List<CompProperties>();
                DefDatabase<ThingDef>.Add(bloomDef);
            }

            IntVec3 c1 = new(6, 0, 6);
            IntVec3 cNear = new(10, 0, 6); // 4 cells away (< 9f anti-spam spacing)
            IntVec3 cFar = new(18, 0, 18); // > 9f away

            int idx1 = solver.CellToIndex(c1.x, c1.z);
            int idxNear = solver.CellToIndex(cNear.x, cNear.z);
            int idxFar = solver.CellToIndex(cFar.x, cFar.z);

            solver.SetDensityImmediate(idx1, 1.95f); // 195% <= 200%
            Check.Equal(false, WildManaBloomEcology.CanNucleateOnCell(sb.Map, solver, c1), "Does not nucleate at or below 200%");

            solver.SetDensityImmediate(idx1, 2.65f); // 265% > 200%
            solver.AddImpurityImmediate(idx1, TMAetherImpurityRegistry.SlotVoidHaze, 0.55f);
            solver.AddImpurityImmediate(idx1, TMAetherImpurityRegistry.SlotNecrotic, 0.20f);
            Check.Equal(true, WildManaBloomEcology.CanNucleateOnCell(sb.Map, solver, c1), "Can nucleate above 200% on open surface");

            Building_WildManaBloom? bloom = WildManaBloomEcology.TryNucleateAt(sb.Map, solver, c1);
            Check.NotNull(bloom, "TryNucleateAt creates Stage 1 bloom above 200%");
            Set(bloom!, "positionInt", c1);
            Set(bloom!, "mapIndexOrState", (sbyte)0);
            WildManaBloomEcology.Register(sb.Map, bloom!);

            Check.Equal(1, bloom!.GrowthStage, "Freshly nucleated bloom starts at Stage 1");
            Check.Equal(true, bloom.StoredVoidCrust > 0.1f && bloom.StoredNecroticCrust > 0.05f && bloom.StoredWildCore > 0.1f,
                "Nucleation absorbs cell impurities into outer crust alongside Wild core");

            // Anti-spam spacing: nearby >200% cell (4 tiles away) is blocked while existing bloom within 9 tiles can absorb
            solver.SetDensityImmediate(idxNear, 2.70f);
            solver.SetDensityImmediate(idxFar, 2.70f);
            Check.Equal(false, WildManaBloomEcology.CanNucleateOnCell(sb.Map, solver, cNear), "Anti-spam spacing prevents adjacent bloom within 9 cells");
            Check.Equal(true, WildManaBloomEcology.CanNucleateOnCell(sb.Map, solver, cFar), "Distant hotspot (>9 cells) is allowed to nucleate");

            // Feed sustained > 200% contaminated surge until bloom reaches Stage 5 (near 300.0 high capacity!)
            var seenStages = new HashSet<int> { bloom.GrowthStage };
            for (int step = 0; step < 160 && bloom.GrowthStage < 5; step++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int ni = solver.CellToIndex(c1.x + dx, c1.z + dz);
                        solver.SetDensityImmediate(ni, 2.80f);
                        solver.AddImpurityImmediate(ni, TMAetherImpurityRegistry.SlotVoidHaze, 0.45f);
                        solver.AddImpurityImmediate(ni, TMAetherImpurityRegistry.SlotNecrotic, 0.15f);
                    }
                }
                bloom.TickFluidStep(solver, c1);
                seenStages.Add(bloom.GrowthStage);
            }

            Check.Equal(5, bloom.GrowthStage, $"Bloom grows to Stage 5 high capacity ({bloom.TotalStoredAether:F1}/{Building_WildManaBloom.MaxStoredAether:F0})");
            Check.Equal(true, seenStages.SetEquals(new[] { 1, 2, 3, 4, 5 }), "Bloom progressed cleanly through all 5 stages (1->2->3->4->5)");
            Check.Equal("void", bloom.CrustVisualKey, "Dominant Void impurity colors outer crystal crust");
            Check.Equal("Buildings/AetherFlow/WildManaBloom/WildManaBloom_Stage5_void", bloom.CurrentTexturePath, "Stage 5 Void-crust texture selected");
            Check.Equal(true, bloom.TotalStoredAether >= 285f, "High-capacity accumulator holds ~285-300 Aether units");

            // Scribe Save/Load round-trip check (RimWorld runs under InvariantCulture; OS locale uses comma decimals)
            var prevCulture = System.Globalization.CultureInfo.CurrentCulture;
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
            var reloaded = new Building_WildManaBloom { def = bloomDef };
            float preWild = bloom.StoredWildCore;
            float preVoid = bloom.StoredVoidCrust;
            try
            {
                string saveFile = Path.Combine(f.WorkingDirectory, "wild-mana-bloom-scribe.xml");
                try
                {
                    Scribe.saver.InitSaving(saveFile, "bloomTest");
                    bloom.ExposeData();
                    Scribe.saver.FinalizeSaving();
                }
                finally { Scribe.ForceStop(); }

                try
                {
                    Scribe.loader.InitLoading(saveFile);
                    reloaded.ExposeData();
                    Scribe.loader.FinalizeLoading();
                }
                finally { Scribe.ForceStop(); }
            }
            finally
            {
                System.Globalization.CultureInfo.CurrentCulture = prevCulture;
            }
            Check.Equal(true, Mathf.Abs(reloaded.StoredWildCore - preWild) < 0.01f && Mathf.Abs(reloaded.StoredVoidCrust - preVoid) < 0.01f,
                "ExposeData preserves layered Wild core and Impurity crust across save/load");

            // Equilibrium band (50%..200%): dormant, zero change
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                    solver.SetDensityImmediate(solver.CellToIndex(c1.x + dx, c1.z + dz), 1.25f);
            float eqBefore = bloom.TotalStoredAether;
            bloom.TickFluidStep(solver, c1);
            Check.Equal(WildBloomActivityMode.Dormant, bloom.ActivityMode, "Dormant between 50% and 200%");
            Check.Equal(true, Mathf.Abs(bloom.TotalStoredAether - eqBefore) < 1e-4f, "No growth or dissolution in 50%-200% equilibrium");

            // 3. Reverse Dissolution (< 50%): MUST release unpleasant outer crust (Void & Necrotic) FIRST while Wild core stays untouched,
            //    and ONLY release Wild core at the end!
            float initialWildCore = bloom.StoredWildCore;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int ni = solver.CellToIndex(c1.x + dx, c1.z + dz);
                    solver.SetDensityImmediate(ni, 0.18f);
                    solver.ConsumeImpurityImmediate(ni, 0, 1f);
                    solver.ConsumeImpurityImmediate(ni, 1, 1f);
                    solver.ConsumeImpurityImmediate(ni, 2, 1f);
                    solver.ConsumeImpurityImmediate(ni, 3, 1f);
                }

            bloom.TickFluidStep(solver, c1);
            Check.Equal(WildBloomActivityMode.DissolvingUnpleasantCrust, bloom.ActivityMode, "First <50% dissolution step releases unpleasant outer crust");
            Check.Equal(true, Mathf.Abs(bloom.StoredWildCore - initialWildCore) < 1e-4f, "Wild core is untouched while unpleasant outer crust is still dissolving!");
            Check.Equal(true, solver.ReadImpurity(TMAetherImpurityRegistry.SlotVoidHaze)[idx1] > 0.05f
                && solver.ReadImpurity(TMAetherImpurityRegistry.SlotNecrotic)[idx1] > 0.01f
                && solver.ReadImpurity(TMAetherImpurityRegistry.SlotWildSurge)[idx1] < 1e-5f,
                "Air receives unpleasant Void/Necrotic impurities first and ZERO Wild Surge while crust remains!");
            Check.Equal(true, solver.ReadDensity[idx1] > 0.18f, "Reverse dissolution replenishes depleted <50% ambient mana");

            // Keep draining cell < 50% until unpleasant crust finishes and Wild core begins dissolving backward down to Stage 1 -> vanish
            bool sawCrustClearedWithFullWildCore = false;
            bool sawWildCoreReleaseAtEnd = false;
            bool finishedSublimation = false;
            var reverseStages = new List<int> { bloom.GrowthStage };

            for (int step = 0; step < 320 && !finishedSublimation; step++)
            {
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int ni = solver.CellToIndex(c1.x + dx, c1.z + dz);
                        solver.SetDensityImmediate(ni, 0.15f);
                        solver.ConsumeImpurityImmediate(ni, 0, 1f);
                        solver.ConsumeImpurityImmediate(ni, 1, 1f);
                        solver.ConsumeImpurityImmediate(ni, 3, 1f);
                    }

                finishedSublimation = bloom.TickFluidStep(solver, c1);
                if (reverseStages[^1] != bloom.GrowthStage)
                    reverseStages.Add(bloom.GrowthStage);

                if (!sawCrustClearedWithFullWildCore && bloom.StoredUnpleasantCrust <= 0.001f && bloom.StoredWildCore >= initialWildCore - 2.0f)
                {
                    sawCrustClearedWithFullWildCore = true;
                    Check.Equal("wild", bloom.CrustVisualKey, "Once unpleasant crust finishes evaporating, sprite reverts to pure Wild core");
                }
                if (bloom.ActivityMode == WildBloomActivityMode.DissolvingWildCore && solver.ReadImpurity(TMAetherImpurityRegistry.SlotWildSurge)[idx1] > 0.05f)
                {
                    sawWildCoreReleaseAtEnd = true;
                }
            }

            Check.Equal(true, sawCrustClearedWithFullWildCore, "Unpleasant outer crust completely evaporated before Wild core began dissolving");
            Check.Equal(true, sawWildCoreReleaseAtEnd, "Wild Aether core dissolved at the end of reverse sublimation");
            Check.Equal(true, finishedSublimation && bloom.TotalStoredAether <= 0.02f, "Bloom completely sublimated back into the field");
            Check.Equal(true, reverseStages.Contains(4) && reverseStages.Contains(3) && reverseStages.Contains(2) && reverseStages.Contains(1),
                "Reverse dissolution stepped backward through intermediate crystal stages (5->4->3->2->1)");

            // 4. Lossy Harvest: ONLY Mana Crystals (TM_ManaCrystal_Wild + Impurity Crystals) ever drop — NEVER RawMagicyte!
            //    - Stage 1 unripe sprout (< 45 u): 0 crystals, 100% vents back into surrounding air.
            //    - Stage 2 mixed bloom (46 u: 20 Necrotic + 26 Wild): 1 crystal of dominant layer, zero RawMagicyte.
            //    - Stage 5 full bloom (280 u: 200 Wild + 80 Void): 6 Mana Crystals (4 Wild + 2 Void), zero RawMagicyte, exact energy conservation.
            var sproutBloom = new Building_WildManaBloom { def = bloomDef };
            sproutBloom.InitializeReserves(wildCore: 25f);
            var sproutYields = sproutBloom.ComputeHarvestYieldAndRelease(true, out float sproutVent, out _, out _, out _, out _);
            Check.Equal(0, sproutYields.Count, "Stage 1 unripe sprout (<15% / <45u) drops 0 crystals and 0 RawMagicyte");
            Check.Equal(true, Mathf.Abs(sproutVent - 25f) < 0.01f, "Unripe sprout vents 100% of stored mana back into surrounding air");

            var stage2Mixed = new Building_WildManaBloom { def = bloomDef };
            stage2Mixed.InitializeReserves(wildCore: 26f, necroticCrust: 20f);
            var stage2Yields = stage2Mixed.ComputeHarvestYieldAndRelease(true, out float s2Vent, out _, out _, out _, out _);
            Check.Equal(true, stage2Yields.Sum(y => y.count) == 1 && stage2Yields.All(y => y.defName.StartsWith("TM_ManaCrystal_")),
                "Stage 2 mixed bloom (46u) reliably yields 1 Mana Crystal and never RawMagicyte");
            Check.Equal(true, Mathf.Abs(s2Vent + Building_WildManaBloom.CondensedUnitsPerCrystal - 46f) < 0.05f,
                "Stage 2 harvest conserves 100% of mana between condensed crystal and air vent");

            var harvestBloom = new Building_WildManaBloom { def = bloomDef };
            harvestBloom.InitializeReserves(wildCore: 200f, necroticCrust: 0f, voidCrust: 80f, animaCrust: 0f);
            var yields = harvestBloom.ComputeHarvestYieldAndRelease(
                carefulHarvest: true,
                out float ventRho,
                out float ventVoid,
                out _,
                out _,
                out float ventWild);

            int totalDroppedCrystals = yields.Sum(y => y.count);
            Check.Equal(false, yields.Any(y => y.defName == "RawMagicyte"),
                "Wild Mana Bloom NEVER drops RawMagicyte shards — only condensed Mana Crystals!");
            Check.Equal(true, totalDroppedCrystals == 6
                && yields.Any(y => y.defName == "TM_ManaCrystal_Wild" && y.count == 4)
                && yields.Any(y => y.defName == "TM_ManaCrystal_Void" && y.count == 2),
                "Stage 5 mixed bloom (200 Wild + 80 Void) condenses 4 Wild Mana Crystals + 2 Void Haze Crystals");
            Check.Equal(true, Mathf.Abs(ventRho + totalDroppedCrystals * Building_WildManaBloom.CondensedUnitsPerCrystal - 280f) < 0.1f
                && ventVoid > 35f && ventWild > 90f,
                $"Lossy harvest vents ~47% ({ventRho:F1} u) of uncondensed Wild & Void energy back into air");

            // 5. Post-harvest 1-day site cooldown scar prevents vented mana from instantly re-nucleating a new bloom on the same spot
            WildManaBloomEcology.Unregister(sb.Map, bloom);
            solver.SetDensityImmediate(idx1, 2.75f);
            WildManaBloomEcology.RecordHarvestCooldown(sb.Map, c1);
            Check.Equal(false, WildManaBloomEcology.CanNucleateOnCell(sb.Map, solver, c1),
                "Harvested bloom site enters 1-day exhaustion cooldown so vented mana cannot immediately re-nucleate");
            WildManaBloomEcology.ClearHarvestCooldowns(sb.Map);
            Check.Equal(true, WildManaBloomEcology.CanNucleateOnCell(sb.Map, solver, c1),
                "Once post-harvest cooldown clears, site can nucleate again above 200%");
        }
        finally
        {
            WildManaBloomEcology.Unregister(sb.Map, new Building_WildManaBloom());
            DefDatabase<ThingDef>.Clear();
            foreach (var d in oldDefs) DefDatabase<ThingDef>.Add(d);
        }
    }

    private static void WildManaBloomSettingsCapSpacingAndLocalization(RuntimeFixture f)
    {
        // 1. All 9 languages define the 6 new Wild Mana Bloom settings keys
        string[] langs = ["English", "Russian", "Ukrainian", "ChineseSimplified", "Japanese", "Portuguese", "PortugueseBrazilian", "Spanish", "Turkish"];
        string[] keys =
        [
            "TM_WildManaBloomMaxPerMap", "TM_WildManaBloomMaxPerMapDesc",
            "TM_WildManaBloomMinSpacing", "TM_WildManaBloomMinSpacingDesc",
            "TM_WildManaBloomMinFullSpacing", "TM_WildManaBloomMinFullSpacingDesc"
        ];
        foreach (string lang in langs)
        {
            string xmlPath = Path.Combine(f.Repository, "v1.7", "Languages", lang, "Keyed", "TM_AetherFlow.xml");
            var doc = XDocument.Load(xmlPath);
            foreach (string key in keys)
                Check.NotNull(doc.Root?.Element(key), $"{lang} TM_AetherFlow.xml has {key}");
        }

        // 2. Defaults, clamps, and preset reset
        var settings = TorannMagic.ModOptions.Settings.Instance;
        int prevMax = settings.wildManaBloomMaxPerMap;
        int prevGrow = settings.wildManaBloomMinSpacing;
        int prevFull = settings.wildManaBloomMinFullSpacing;
        var oldDefs = DefDatabase<ThingDef>.AllDefsListForReading.ToList();

        Check.Equal(0, TorannMagic.ModOptions.Settings.ClampWildManaBloomMaxPerMap(-5), "Max blooms clamps low to 0");
        Check.Equal(64, TorannMagic.ModOptions.Settings.ClampWildManaBloomMaxPerMap(999), "Max blooms clamps high to 64");
        Check.Equal(1, TorannMagic.ModOptions.Settings.ClampWildManaBloomMinSpacing(0), "Growing spacing clamps low to 1");
        Check.Equal(30, TorannMagic.ModOptions.Settings.ClampWildManaBloomMinSpacing(99), "Growing spacing clamps high to 30");
        Check.Equal(1, TorannMagic.ModOptions.Settings.ClampWildManaBloomMinFullSpacing(-2), "Full spacing clamps low to 1");
        Check.Equal(30, TorannMagic.ModOptions.Settings.ClampWildManaBloomMinFullSpacing(50), "Full spacing clamps high to 30");

        var presetTest = new TorannMagic.ModOptions.Settings
        {
            wildManaBloomMaxPerMap = 24,
            wildManaBloomMinSpacing = 6,
            wildManaBloomMinFullSpacing = 4
        };
        TorannMagic.ModOptions.SettingsHubDrawer.ApplyDefaultPreset(presetTest);
        TorannMagic.ModOptions.Settings.Instance = settings;
        Check.Equal(8, presetTest.wildManaBloomMaxPerMap, "Default preset resets max blooms to 8");
        Check.Equal(14, presetTest.wildManaBloomMinSpacing, "Default preset resets growing spacing to 14");
        Check.Equal(11, presetTest.wildManaBloomMinFullSpacing, "Default preset resets full spacing to 11");

        // 3. Runtime enforcement of configurable cap, growing spacing, and full spacing
        using var sb = new AetherSandbox(32, 32);
        var solver = sb.Flow.Solver!;
        var registered = new List<Building_WildManaBloom>();
        try
        {
            ThingDef? bloomDef = DefDatabase<ThingDef>.GetNamedSilentFail("TM_WildManaBloom");
            if (bloomDef == null)
            {
                bloomDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
                bloomDef.defName = "TM_WildManaBloom";
                bloomDef.thingClass = typeof(Building_WildManaBloom);
                bloomDef.category = ThingCategory.Building;
                bloomDef.size = new IntVec2(1, 1);
                bloomDef.passability = Traversability.PassThroughOnly;
                bloomDef.comps = new List<CompProperties>();
                DefDatabase<ThingDef>.Add(bloomDef);
            }

            // Fill entire field above 200% so only cap and spacing govern CanNucleateOnCell
            for (int i = 0; i < solver.CellCount; i++)
                solver.SetDensityImmediate(i, 2.50f);

            var origin = new IntVec3(10, 0, 10);
            var nearCell = new IntVec3(15, 0, 10); // distance 5

            settings.wildManaBloomMaxPerMap = 0;
            settings.wildManaBloomMinSpacing = 14;
            settings.wildManaBloomMinFullSpacing = 11;
            Check.Equal(false, WildManaBloomEcology.CanNucleateOnCell(sb.Map, solver, origin), "Max blooms = 0 blocks nucleation");

            // Real neighbor spacing enforcement for growing vs full bloom
            settings.wildManaBloomMaxPerMap = 10;
            settings.wildManaBloomMinSpacing = 8;
            settings.wildManaBloomMinFullSpacing = 4;
            var neighbor = new Building_WildManaBloom { def = bloomDef };
            neighbor.InitializeReserves(20f); // growing (RemainingCapacity > 1)
            Set(neighbor, "positionInt", origin);
            Set(neighbor, "mapIndexOrState", (sbyte)0);
            WildManaBloomEcology.Register(sb.Map, neighbor);
            registered.Add(neighbor);

            Check.Equal(10, WildManaBloomEcology.EffectiveMaxBloomsPerMap, "EffectiveMaxBloomsPerMap honors setting 10");
            Check.Equal(8f, WildManaBloomEcology.EffectiveMinBloomSpacing, "EffectiveMinBloomSpacing honors setting 8");
            Check.Equal(4f, WildManaBloomEcology.EffectiveMinFullBloomSpacing, "EffectiveMinFullBloomSpacing honors setting 4");
            Check.Equal(false, WildManaBloomEcology.CanNucleateOnCell(sb.Map, solver, nearCell), "Growing bloom blocks dist 5 when growing spacing is 8");

            // Once full (300/300), full spacing (4) applies so dist 5 is allowed even while growing spacing is 8
            neighbor.InitializeReserves(Building_WildManaBloom.MaxStoredAether);
            Check.Equal(true, WildManaBloomEcology.CanNucleateOnCell(sb.Map, solver, nearCell), "Full bloom allows dist 5 when full spacing is 4");

            // Lowering growing below full caps EffectiveMinFullBloomSpacing cleanly
            settings.wildManaBloomMinSpacing = 3;
            settings.wildManaBloomMinFullSpacing = 12;
            Check.Equal(3f, WildManaBloomEcology.EffectiveMinFullBloomSpacing, "EffectiveMinFullBloomSpacing never exceeds growing spacing");
            Check.Equal(true, WildManaBloomEcology.CanNucleateOnCell(sb.Map, solver, nearCell), "Full bloom dist 5 allowed when capped to growing spacing 3");

            // Raise cap above 8 and verify 9 blooms still allow a 10th candidate
            settings.wildManaBloomMaxPerMap = 10;
            settings.wildManaBloomMinSpacing = 1;
            settings.wildManaBloomMinFullSpacing = 1;
            for (int i = 0; i < 8; i++)
            {
                var b = new Building_WildManaBloom { def = bloomDef };
                b.InitializeReserves(20f);
                WildManaBloomEcology.Register(sb.Map, b);
                registered.Add(b);
            }
            Check.Equal(true, WildManaBloomEcology.CanNucleateOnCell(sb.Map, solver, nearCell), "Cap=10 allows 10th bloom past legacy cap of 8");

            settings.wildManaBloomMaxPerMap = 8;
            Check.Equal(false, WildManaBloomEcology.CanNucleateOnCell(sb.Map, solver, nearCell), "Cap=8 blocks 10th bloom when 9 exist");
        }
        finally
        {
            foreach (var b in registered)
                WildManaBloomEcology.Unregister(sb.Map, b);
            settings.wildManaBloomMaxPerMap = prevMax;
            settings.wildManaBloomMinSpacing = prevGrow;
            settings.wildManaBloomMinFullSpacing = prevFull;
            TorannMagic.ModOptions.Settings.Instance = settings;
            DefDatabase<ThingDef>.Clear();
            foreach (var d in oldDefs) DefDatabase<ThingDef>.Add(d);
        }
    }

    private static void PassiveWindCatcherFunnelCompresses100PercentWindAbove200WhileFlatWallAndOpenPlainStaySafe(RuntimeFixture f)
    {
        _ = f;
        Vector2 eastWind = new(0.32f, 0.00f);

        // 1. Plain straight house wall (1x10) in 100% ambient wind: builds a realistic crest (>115%)
        //    but NEVER crosses 200% (no unwanted crystal flower spam on ordinary rectangular colony rooms!)
        var flatWallSolver = new ViscousAetherSolver(28, 24, initialDensity: 1.00f);
        for (int z = 7; z <= 16; z++)
        {
            int wi = flatWallSolver.CellToIndex(15, z);
            flatWallSolver.Permeability[wi] = 0f;
            flatWallSolver.SetDensityImmediate(wi, 0f);
        }
        for (int step = 0; step < 90; step++)
            flatWallSolver.StepSimulation(1.00f, eastWind, -1, 0f, 1.0f);

        float flatWallCrest = flatWallSolver.SampleIndex(flatWallSolver.CellToIndex(14, 11)).Density;
        Check.Equal(true, flatWallCrest > 1.15f && flatWallCrest < 1.85f,
            $"Straight house wall in 100% wind compresses moderately without crossing 200% (got {flatWallCrest * 100f:F1}%)");

        // 2. Passive V-shaped Wind-Catcher Funnel ("ветроуловитель маны") built out of 0%-permeability Blocking Walls
        //    facing West into the exact same 100% normal wind (zero pumps, zero electricity, zero emitters!):
        //      (x=13,z=8)  \
        //        (x=14,z=9) \
        //          (x=15,z=10) \___(x=17,z=11) [Back Wall]
        //                      focal pocket: (16,11) & throat (15,11)
        //          (x=15,z=12) /
        //        (x=14,z=13) /
        //      (x=13,z=14) /
        using var sb = new AetherSandbox(28, 24);
        var funnelSolver = sb.Flow.Solver!;
        for (int i = 0; i < funnelSolver.CellCount; i++)
        {
            funnelSolver.NaturalResonance[i] = 1.0f;
            funnelSolver.SetDensityImmediate(i, 1.00f);
        }

        (int x, int z)[] funnelWalls =
        {
            (12, 7), (13, 8), (14, 9), (15, 10), (16, 10),   // South stepped funnel wing + pocket side
            (12, 15), (13, 14), (14, 13), (15, 12), (16, 12), // North stepped funnel wing + pocket side
            (17, 10), (17, 11), (17, 12)                      // Back blocking wall of focal pocket (16, 11)
        };
        foreach (var (wx, wz) in funnelWalls)
        {
            int wi = funnelSolver.CellToIndex(wx, wz);
            funnelSolver.Permeability[wi] = 0f;
            funnelSolver.SetDensityImmediate(wi, 0f);
        }

        for (int step = 0; step < 110; step++)
            funnelSolver.StepSimulation(1.00f, eastWind, -1, 0f, 1.0f);

        IntVec3 focusCell = new(16, 0, 11);
        int focusIdx = funnelSolver.CellToIndex(focusCell.x, focusCell.z);
        float funnelFocusRho = funnelSolver.ReadDensity[focusIdx];
        Check.Equal(true, funnelFocusRho > 2.02f,
            $"Passive V-shaped Blocking-Wall funnel naturally compresses 100% wind above 200% (got {funnelFocusRho * 100f:F1}%)!");

        // Verify a Wild Mana Crystal Bloom naturally nucleates and grows inside the passive wind-catcher funnel!
        var oldDefs = DefDatabase<ThingDef>.AllDefsListForReading.ToArray();
        try
        {
            var bloomDef = (ThingDef)RuntimeHelpers.GetUninitializedObject(typeof(ThingDef));
            bloomDef.defName = "TM_WildManaBloom";
            bloomDef.thingClass = typeof(Building_WildManaBloom);
            bloomDef.category = ThingCategory.Building;
            bloomDef.size = new IntVec2(1, 1);
            bloomDef.passability = Traversability.PassThroughOnly;
            bloomDef.comps = new List<CompProperties>();
            DefDatabase<ThingDef>.Add(bloomDef);

            Check.Equal(true, WildManaBloomEcology.CanNucleateOnCell(sb.Map, funnelSolver, focusCell),
                "Wild Mana Crystal Bloom can nucleate naturally inside the passive funnel's >200% focal pocket");
            var bloom = WildManaBloomEcology.TryNucleateAt(sb.Map, funnelSolver, focusCell);
            Check.NotNull(bloom, "Bloom nucleates inside passive wind-catcher funnel from 100% natural wind");
            float seedStored = bloom!.TotalStoredAether;

            for (int step = 0; step < 40; step++)
            {
                funnelSolver.StepSimulation(1.00f, eastWind, -1, 0f, 1.0f);
                bloom.TickFluidStep(funnelSolver, focusCell);
            }
            Check.Equal(true, bloom.TotalStoredAether > seedStored + 1.0f,
                $"Passive wind-catcher funnel continuously feeds natural wind mana into the growing crystal bloom ({seedStored:F1} -> {bloom.TotalStoredAether:F1} u)");
        }
        finally
        {
            DefDatabase<ThingDef>.Clear();
            foreach (var d in oldDefs) DefDatabase<ThingDef>.Add(d);
        }

        // 3. Unobstructed open plain during a planetary Surge (bndRho = 2.04f):
        //    Resonant leyline veins cross 200% (so wild blooms can form on Surge crests) while staying safely < 215% Arcane Overload!
        var surgePlainSolver = new ViscousAetherSolver(24, 24, initialDensity: 1.85f)
        {
            EnableNaturalStreamFilaments = true
        };
        for (int i = 0; i < surgePlainSolver.CellCount; i++)
            surgePlainSolver.NaturalResonance[i] = 1.22f;
        for (int step = 0; step < 60; step++)
            surgePlainSolver.StepSimulation(2.04f, eastWind, -1, 0f, 1.0f);

        float maxOpenPlainSurge = 0f;
        for (int z = 2; z < 22; z++)
            for (int x = 2; x < 22; x++)
                maxOpenPlainSurge = Mathf.Max(maxOpenPlainSurge, surgePlainSolver.ReadDensity[surgePlainSolver.CellToIndex(x, z)]);

        Check.Equal(true, maxOpenPlainSurge > 2.01f && maxOpenPlainSurge < 2.14f,
            $"Open plain Surge leyline crosses 200% for wild crystal growth while staying <215% Arcane Overload (got {maxOpenPlainSurge * 100f:F1}%)");
    }

    private static void UniversalSourceUIReadoutsInspectAndSpecialDisplayStatsAcrossAllEmitters(RuntimeFixture f)
    {
        using var sb = new AetherSandbox(18, 18);
        bool addedBasicsCat = false;
        if (DefDatabase<StatCategoryDef>.GetNamedSilentFail("Basics") == null)
        {
            DefDatabase<StatCategoryDef>.Add(new StatCategoryDef { defName = "Basics", label = "basics" });
            addedBasicsCat = true;
        }
        try
        {
            ThingDef smallSculptDef = MakeHeadlessThingDef("SculptureSmall", typeof(Building_Art), 1, 1);
            smallSculptDef.stackLimit = 1;
            smallSculptDef.comps.Add(new CompProperties { compClass = typeof(CompQuality) });
            ThingDef grandSculptDef = MakeHeadlessThingDef("SculptureGrand", typeof(Building_Art), 3, 3);
            grandSculptDef.stackLimit = 1;
            grandSculptDef.comps.Add(new CompProperties { compClass = typeof(CompQuality) });

            ThingDef manaWood = MakeHeadlessThingDef("TM_KnowledgeWood");
            manaWood.category = ThingCategory.Item;
            ThingDef rawMagicyte = MakeHeadlessThingDef("RawMagicyte");
            rawMagicyte.category = ThingCategory.Item;
            ThingDef arcalleum = MakeHeadlessThingDef("TM_Arcalleum");
            arcalleum.category = ThingCategory.Item;
            ThingDef plainSteel = MakeHeadlessThingDef("Steel");
            plainSteel.category = ThingCategory.Item;

            static Building_Art MakeSpawnedArt(AetherSandbox sandbox, ThingDef def, ThingDef stuff, QualityCategory qc, IntVec3 pos)
            {
                var art = (Building_Art)Activator.CreateInstance(typeof(Building_Art))!;
                art.def = def;
                art.SetStuffDirect(stuff);
                art.InitializeComps();
                var qComp = art.GetComp<CompQuality>();
                Set(qComp, "qualityInt", qc);
                art.SetPositionDirect(pos);
                Set(art, "mapIndexOrState", (sbyte)0);
                sandbox.Map.thingGrid.Register(art);
                return art;
            }

            // 1. Plain steel sculpture is NOT an Aether source
            Building_Art steelArt = MakeSpawnedArt(sb, smallSculptDef, plainSteel, QualityCategory.Normal, new IntVec3(2, 0, 2));
            Check.Equal(false, AetherSourceUIUtility.TryDescribeSource(smallSculptDef, steelArt, plainSteel, out _),
                "Plain Steel sculpture does not report Aether emission");

            // 2. Mana-Wood Normal vs Grand Masterwork sculpture scaling + Anima Grace + Inspect deduplication + SpecialDisplayStats
            Building_Art woodSmall = MakeSpawnedArt(sb, smallSculptDef, manaWood, QualityCategory.Normal, new IntVec3(4, 0, 2));
            Check.Equal(true, AetherSourceUIUtility.TryDescribeSource(smallSculptDef, woodSmall, manaWood, out var woodSmallDesc),
                "Wood of Knowledge sculpture reports Aether & Anima Grace source");
            Check.Equal(true, woodSmallDesc.ShortSummary.Contains("+17%/s", StringComparison.Ordinal)
                && woodSmallDesc.ShortSummary.Contains("+10%/s", StringComparison.Ordinal),
                $"Small Normal Mana-Wood sculpture reports +17%/s Aether & +10%/s Anima Grace (got: {woodSmallDesc.ShortSummary})");

            string inspectText = "Beauty: 50";
            AetherSourceUIUtility.AppendInspectReadout(woodSmall, ref inspectText);
            string afterFirstAppend = inspectText;
            AetherSourceUIUtility.AppendInspectReadout(woodSmall, ref inspectText);
            Check.Equal(afterFirstAppend, inspectText,
                "AppendInspectReadout deduplicates cleanly when both ThingWithComps and Building_Art/Building_Bed postfixes run");

            IEnumerable<StatDrawEntry> statEntries = Array.Empty<StatDrawEntry>();
            AetherSource_SpecialDisplayStats_Patch.Postfix(smallSculptDef, StatRequest.For(woodSmall), ref statEntries);
            var statList = statEntries.ToList();
            Check.Equal(1, statList.Count, "SpecialDisplayStats adds Aether output entry for Mana-Wood sculpture");
            Check.Equal(woodSmallDesc.ShortSummary, statList[0].ValueString, "SpecialDisplayStats matches exact ShortSummary");

            // Architect build preview (no live Thing, only ThingDef + req.StuffDef!)
            IEnumerable<StatDrawEntry> buildPreviewStats = Array.Empty<StatDrawEntry>();
            AetherSource_SpecialDisplayStats_Patch.Postfix(grandSculptDef, StatRequest.For(grandSculptDef, arcalleum), ref buildPreviewStats);
            var previewList = buildPreviewStats.ToList();
            Check.Equal(1, previewList.Count, "Architect build preview for Grand Arcalleum Sculpture shows Aether output");
            Check.Equal(true, previewList[0].ValueString.Contains("+125%/s", StringComparison.Ordinal),
                $"Grand Normal Arcalleum build preview shows +125%/s Pure Aether (got: {previewList[0].ValueString})");

            // Packaged MinifiedThing unwraps InnerThing so uninstalled sculptures show their exact Aether output!
            ThingDef minifiedDef = MakeHeadlessThingDef("MinifiedThing", typeof(MinifiedThing), 1, 1);
            minifiedDef.stackLimit = 1;
            var minified = (MinifiedThing)RuntimeHelpers.GetUninitializedObject(typeof(MinifiedThing));
            minified.def = minifiedDef;
            var innerOwner = new ThingOwner<Thing>(minified, oneStackOnly: true);
            Set(innerOwner, "innerList", new List<Thing> { woodSmall });
            Set(minified, "innerContainer", innerOwner);
            minified.SetPositionDirect(new IntVec3(5, 0, 2));
            Set(minified, "mapIndexOrState", (sbyte)0);
            Check.NotNull(minified.InnerThing, "MinifiedThing holds packaged Mana-Wood sculpture");
            Check.Equal(true, AetherSourceUIUtility.TryDescribeSource(minifiedDef, minified, null, out var minifiedDesc)
                && minifiedDesc.ShortSummary == woodSmallDesc.ShortSummary,
                "MinifiedThing unwraps packaged Mana-Wood sculpture and displays its exact Aether & Anima Grace rate");

            // 3. Natural Flora, Veins, Trees of Knowledge, Blooms, Corpses, Anomaly Void Structures, Materials & Crystals
            ThingDef animaTreeDef = MakeHeadlessThingDef("Plant_TreeAnima", typeof(Plant), 1, 1);
            Check.Equal(true, AetherSourceUIUtility.TryDescribeSource(animaTreeDef, null, null, out var animaPDesc)
                && animaPDesc.ShortSummary.Contains("+34%/s", StringComparison.Ordinal)
                && animaPDesc.ShortSummary.Contains("+26%/s", StringComparison.Ordinal),
                $"Plant_TreeAnima reports +34%/s Aether (up to 175%) and +26%/s Anima Grace (got: {animaPDesc.ShortSummary})");

            ThingDef pomanaDef = MakeHeadlessThingDef("TM_Plant_Pomanasyrrium", typeof(Plant), 1, 1);
            Check.Equal(true, AetherSourceUIUtility.TryDescribeSource(pomanaDef, null, null, out var pomanaPDesc)
                && pomanaPDesc.ShortSummary.Contains("+1.6%/s", StringComparison.Ordinal)
                && pomanaPDesc.ShortSummary.Contains("115%", StringComparison.Ordinal)
                && pomanaPDesc.ShortSummary.Contains("+1.2%/s", StringComparison.Ordinal),
                $"TM_Plant_Pomanasyrrium reports Option A +1.6%/s Aether (up to 115%) and +1.2%/s Anima Grace (got: {pomanaPDesc.ShortSummary})");

            ThingDef veinDef = MakeHeadlessThingDef("TM_MineableMagicyte", typeof(Building), 1, 1);
            Check.Equal(true, AetherSourceUIUtility.TryDescribeSource(veinDef, null, null, out var veinDesc)
                && veinDesc.ShortSummary.Contains("+16%/s", StringComparison.Ordinal)
                && veinDesc.ShortSummary.Contains("72%", StringComparison.Ordinal),
                $"TM_MineableMagicyte reports +16%/s Pure Aether & 72% permeability (got: {veinDesc.ShortSummary})");

            ThingDef treeDef = MakeHeadlessThingDef("TM_TreeOfKnowledge", typeof(TorannMagic.ColonyAtlas.Plant_TreeOfKnowledge), 1, 1);
            Check.Equal(true, AetherSourceUIUtility.TryDescribeSource(treeDef, null, null, out var treeDesc)
                && treeDesc.ShortSummary.Contains("-30%/s", StringComparison.Ordinal),
                $"TM_TreeOfKnowledge reports -30%/s ambient Aether siphon (got: {treeDesc.ShortSummary})");

            ThingDef bloomDef = MakeHeadlessThingDef("TM_WildManaBloom", typeof(Building_WildManaBloom), 1, 1);
            Check.Equal(true, AetherSourceUIUtility.TryDescribeSource(bloomDef, null, null, out var bloomDesc)
                && bloomDesc.ShortSummary.Contains(">200%", StringComparison.Ordinal)
                && bloomDesc.ShortSummary.Contains("<50%", StringComparison.Ordinal),
                $"TM_WildManaBloom reports >200% / <50% stabilizer thresholds (got: {bloomDesc.ShortSummary})");

            // Corpse: Fresh emits nothing; Rotting emits +19%/s Necrotic Miasma
            ThingDef corpseDef = MakeHeadlessThingDef("Corpse_Human", typeof(Corpse), 1, 1);
            corpseDef.category = ThingCategory.Item;
            corpseDef.comps.Add(new CompProperties_Rottable { daysToRotStart = 1f, daysToDessicated = 5f });

            var freshCorpse = (Corpse)RuntimeHelpers.GetUninitializedObject(typeof(Corpse));
            freshCorpse.def = corpseDef;
            freshCorpse.InitializeComps();
            Check.Equal(false, AetherSourceUIUtility.TryDescribeSource(corpseDef, freshCorpse, null, out _),
                "Fresh corpse emits no Necrotic Miasma");

            var rotCorpse = (Corpse)RuntimeHelpers.GetUninitializedObject(typeof(Corpse));
            rotCorpse.def = corpseDef;
            rotCorpse.InitializeComps();
            var rotComp = rotCorpse.GetComp<CompRottable>();
            Set(rotComp, "rotProgressInt", 80000f); // RotStage.Rotting (> 60,000 ticks)
            Check.Equal(true, AetherSourceUIUtility.TryDescribeSource(corpseDef, rotCorpse, null, out var rotDesc)
                && rotDesc.ShortSummary.Contains("+19%/s", StringComparison.Ordinal),
                $"Rotting corpse reports +19%/s Necrotic Miasma emission (got: {rotDesc.ShortSummary})");

            // Anomaly Void Monolith & Infernal Rift
            foreach (string voidDefName in new[] { "VoidMonolith", "TM_InfernalRift" })
            {
                ThingDef vDef = MakeHeadlessThingDef(voidDefName, typeof(Building), 2, 2);
                Check.Equal(true, AetherSourceUIUtility.TryDescribeSource(vDef, null, null, out var vDesc)
                    && vDesc.ShortSummary.Contains("+22%/s", StringComparison.Ordinal),
                    $"{voidDefName} reports +22%/s Void Haze core emission (got: {vDesc.ShortSummary})");
            }

            // Raw Magical Materials & Condensed Mana Crystals
            Check.Equal(true, AetherSourceUIUtility.TryDescribeSource(manaWood, null, null, out var matDesc)
                && matDesc.IsMaterialPotentialOnly
                && matDesc.ShortSummary.Contains("72%", StringComparison.Ordinal),
                $"Raw TM_KnowledgeWood reports potential art emission & 72% wall permeability (got: {matDesc.ShortSummary})");

            ThingDef wildCrystalDef = MakeHeadlessThingDef("TM_ManaCrystal_Wild", typeof(ThingWithComps), 1, 1);
            Check.Equal(true, AetherSourceUIUtility.TryDescribeSource(wildCrystalDef, null, null, out var crDesc)
                && crDesc.IsMaterialPotentialOnly
                && crDesc.ShortSummary.Contains("+400%", StringComparison.Ordinal),
                $"TM_ManaCrystal_Wild reports 100 u payload & +400% Crucible bonus + exhaust (got: {crDesc.ShortSummary})");

            // Turning enableAetherFlow OFF cleanly suppresses all UI source readouts
            Settings.Instance!.enableAetherFlow = false;
            Check.Equal(false, AetherSourceUIUtility.TryDescribeSource(smallSculptDef, woodSmall, manaWood, out _),
                "Disabling enableAetherFlow suppresses AetherSourceUIUtility readouts completely");
            Settings.Instance.enableAetherFlow = true;
        }
        finally
        {
            if (addedBasicsCat)
                DefDatabase<StatCategoryDef>.Clear();
        }
    }

    private static void MedievalMountainCirculationWeathervaneDraftBrazierBreezeCantripLeyTapAndCarouselWindmill(RuntimeFixture f)
    {
        // 1. Verify XML definitions, MapMeshAndRealTime drawerType, 22 new PNG textures, Toggle Registry & 8-Language Parity
        string aetherDefsPath = Path.Combine(f.Repository, "v1.7", "Defs", "AetherFlow", "TM_AetherFlow_Defs.xml");
        XDocument aetherDoc = XDocument.Load(aetherDefsPath);
        string[] newMedievalBuildings = ["TM_AetherWeathervane", "TM_AetherDraftBrazier", "TM_GeomanticLeyTap", "TM_AetherWindmill"];
        foreach (string bName in newMedievalBuildings)
        {
            XElement el = Check.NotNull(
                aetherDoc.Root!.Elements("ThingDef").FirstOrDefault(e => e.Element("defName")?.Value == bName),
                $"TM_AetherFlow_Defs.xml defines {bName}");
            Check.Equal("MapMeshAndRealTime", el.Element("drawerType")?.Value,
                $"{bName} uses MapMeshAndRealTime so PostDraw renders live 60-FPS animations");
            Check.Equal(true, AetherFlowToggleUtility.IsAetherFlowDef(MakeHeadlessThingDef(bName)),
                $"AetherFlowToggleUtility recognizes {bName} for clean master-toggle hiding");
        }

        XDocument sumDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7", "Defs", "ThingDefs", "Buildings_Summonable.xml"));
        XElement breezeNodeXml = Check.NotNull(
            sumDoc.Root!.Elements("ThingDef").FirstOrDefault(e => e.Element("defName")?.Value == "TM_AetherBreezeNode"),
            "Buildings_Summonable.xml defines TM_AetherBreezeNode");
        Check.Equal("MapMeshAndRealTime", breezeNodeXml.Element("drawerType")?.Value,
            "TM_AetherBreezeNode uses MapMeshAndRealTime for swirling vortex shader");

        XDocument standaloneDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7", "Defs", "AbilityDefs", "Abilities_TMagic_Standalone.xml"));
        Check.NotNull(standaloneDoc.Root!.Elements("TorannMagic.TMAbilityDef").FirstOrDefault(e => e.Element("defName")?.Value == "TM_AetherBreeze"),
            "Abilities_TMagic_Standalone.xml defines TM_AetherBreeze");
        Check.NotNull(standaloneDoc.Root.Elements("TorannMagic.TMAbilityDef").FirstOrDefault(e => e.Element("defName")?.Value == "TM_DismissAetherBreeze"),
            "Abilities_TMagic_Standalone.xml defines TM_DismissAetherBreeze");

        XDocument learnDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7", "Defs", "ThingDefs", "LearnAbility_Item.xml"));
        Check.NotNull(learnDoc.Root!.Elements("ThingDef").FirstOrDefault(e => e.Element("defName")?.Value == "SpellOf_AetherBreeze"),
            "LearnAbility_Item.xml defines SpellOf_AetherBreeze");

        string texRoot = Path.Combine(f.Repository, "v1.7", "Textures");
        string[] medievalPngs =
        [
            Path.Combine("Buildings", "AetherFlow", "AetherWeathervane_Base.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherWeathervane_Base_m.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherWeathervane_Crystal.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherWeathervane_CrystalGlow.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherWeathervane_MenuIcon.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherDraftBrazier_south.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherDraftBrazier_south_m.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherDraftBrazier_north.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherDraftBrazier_north_m.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherDraftBrazier_east.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherDraftBrazier_east_m.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherDraftBrazier_west.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherDraftBrazier_west_m.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherDraftBrazier_MenuIcon.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherBrazier_FlameGlow.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherBreezeNode.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherBreeze_SwirlGlow.png"),
            Path.Combine("Buildings", "AetherFlow", "GeomanticLeyTap.png"),
            Path.Combine("Buildings", "AetherFlow", "GeomanticLeyTap_m.png"),
            Path.Combine("Buildings", "AetherFlow", "GeomanticLeyTap_MenuIcon.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherWindmill_Base.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherWindmill_Base_m.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherWindmill_Rotor.png"),
            Path.Combine("Buildings", "AetherFlow", "AetherWindmill_MenuIcon.png"),
            Path.Combine("UI", "tm_aetherbreeze.png"),
            Path.Combine("UI", "dismissaetherbreeze.png"),
        ];
        foreach (string rel in medievalPngs)
        {
            string full = Path.Combine(texRoot, rel);
            Check.Equal(true, File.Exists(full), "Medieval Aether PNG exists: " + rel);
            byte[] b = File.ReadAllBytes(full);
            Check.Equal(true, b.Length > 150 && b[0] == 0x89 && b[1] == 0x50, "Valid PNG header: " + rel);
        }

        // Verify 7 non-English DefInjected translations cover all new ThingDefs and TMAbilityDefs
        string langRoot = Path.Combine(f.Repository, "v1.7", "Languages");
        foreach (string lang in new[] { "Russian", "Ukrainian", "Spanish", "Portuguese", "PortugueseBrazilian", "ChineseSimplified", "Japanese" })
        {
            XDocument tdInj = XDocument.Load(Path.Combine(langRoot, lang, "DefInjected", "ThingDef", "TM_AetherFlow_Defs.xml"));
            foreach (string dn in new[] { "TM_AetherWeathervane", "TM_AetherDraftBrazier", "TM_GeomanticLeyTap", "TM_AetherWindmill", "TM_AetherBreezeNode", "SpellOf_AetherBreeze" })
            {
                Check.NotNull(tdInj.Root!.Element(dn + ".label"), $"{lang} translates {dn}.label");
                Check.NotNull(tdInj.Root.Element(dn + ".description"), $"{lang} translates {dn}.description");
            }
            XDocument abInj = XDocument.Load(Path.Combine(langRoot, lang, "DefInjected", "TorannMagic.TMAbilityDef", "TM_AetherFlow_Defs.xml"));
            Check.NotNull(abInj.Root!.Element("TM_AetherBreeze.label"), $"{lang} translates TM_AetherBreeze.label");
            Check.NotNull(abInj.Root.Element("TM_DismissAetherBreeze.label"), $"{lang} translates TM_DismissAetherBreeze.label");
        }

        // ==================== Runtime Physics Verification in 28x24 Cave Sandbox ====================
        using var sb = new AetherSandbox(28, 24);
        sb.Flow.Solver.EnableNaturalStreamFilaments = false;

        // 2. Test 1.4 Aether Weathervane: Compass Bearing Angle + Essence Color Tinting + Inspect Readout
        ThingDef wvDef = MakeHeadlessThingDef("TM_AetherWeathervane", typeof(Building), 1, 1);
        var wvComp = new CompAetherWeathervane { props = new CompProperties_AetherWeathervane() };
        Building wvBldg = SpawnSandboxBuilding(sb, wvDef, new IntVec3(3, 0, 3), [wvComp]);

        Check.Equal(true, Mathf.Abs(wvComp.ComputeTargetAngleDeg(new LocalAetherCellSample { Density = 1f, VelocityX = 0f, VelocityZ = 0.25f }, 0f) - 0f) < 0.5f,
            "Weathervane points 0° for North (+Z) Aether current");
        Check.Equal(true, Mathf.Abs(wvComp.ComputeTargetAngleDeg(new LocalAetherCellSample { Density = 1f, VelocityX = 0.25f, VelocityZ = 0f }, 0f) - 90f) < 0.5f,
            "Weathervane points 90° for East (+X) Aether current");
        Check.Equal(true, Mathf.Abs(wvComp.ComputeTargetAngleDeg(new LocalAetherCellSample { Density = 1f, VelocityX = 0f, VelocityZ = -0.25f }, 0f) - 180f) < 0.5f,
            "Weathervane points 180° for South (-Z) Aether current");
        Check.Equal(true, Mathf.Abs(wvComp.ComputeTargetAngleDeg(new LocalAetherCellSample { Density = 1f, VelocityX = -0.25f, VelocityZ = 0f }, 0f) - 270f) < 0.5f,
            "Weathervane points 270° for West (-X) Aether current");

        _ = CompAetherWeathervane.EvaluateWeathervaneEssenceColor(new LocalAetherCellSample { Density = 0.10f }, out float vacGlow, out int vacDom);
        Check.Equal(-1, vacDom, "Vacuum sample has no dominant impurity");
        Check.Equal(true, vacGlow < 0.30f, "Vacuum sample dims crystal glow");

        Color voidCol = CompAetherWeathervane.EvaluateWeathervaneEssenceColor(
            new LocalAetherCellSample { Density = 1.0f, Impurity3 = 0.65f }, out _, out int voidDom);
        Check.Equal(TMAetherImpurityRegistry.SlotVoidHaze, voidDom, "Void Haze switches Weathervane crystal to slot 3");
        Check.Equal(true, voidCol.r > 0.90f && voidCol.g < 0.35f, "Void Haze tints Weathervane crystal deep crimson");

        int wvIdx = sb.Flow.Solver.CellToIndex(3, 3);
        sb.Flow.Solver.SetDensityImmediate(wvIdx, 1.25f);
        sb.Flow.Solver.AddVelocityImmediate(wvIdx, 0.20f, 0f);
        sb.Flow.Solver.AddImpurityImmediate(wvIdx, TMAetherImpurityRegistry.SlotAnimaGrace, 0.55f);
        wvComp.SyncImmediateForTest();
        string? wvInspect = wvComp.CompInspectStringExtra();
        Check.Equal(true, !string.IsNullOrEmpty(wvInspect) && wvInspect!.Contains("125%", StringComparison.Ordinal) && wvInspect.Contains("(E)", StringComparison.Ordinal),
            $"Weathervane Inspect reports local density & East compass bearing (got: {wvInspect})");

        // 3. Test 2.3 Directional Aether Draft Brazier: 5-Tile Tunnel Draft + Blocking Wall Occlusion + Mana-Wood Anima Grace
        var roofArr = (RoofDef[])typeof(RoofGrid).GetField("roofGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(sb.Map.roofGrid)!;
        var thickMountainRoof = new RoofDef { defName = "RoofRockThick", isThickRoof = true };
        var thinRoof = new RoofDef { defName = "RoofConstructed", isThickRoof = false };

        // Carve a sealed subterranean 1-tile-wide East-West tunnel at z=8 from x=4..12 with a 0% Blocking Wall at x=9
        ThingDef blockWallDef = MakeHeadlessThingDef("TM_AetherBlockingWall", typeof(Building), 1, 1);
        blockWallDef.passability = Traversability.Impassable;
        blockWallDef.fillPercent = 1f;
        for (int x = 3; x <= 13; x++)
        {
            for (int z = 7; z <= 9; z++)
            {
                roofArr[sb.Map.cellIndices.CellToIndex(x, z)] = thickMountainRoof;
                sb.Flow.Solver.SetDensityImmediate(sb.Flow.Solver.CellToIndex(x, z), 0.60f);
                if (z == 7 || z == 9 || x == 3 || x == 13 || (x == 9 && z == 8))
                    SpawnSandboxBuilding(sb, blockWallDef, new IntVec3(x, 0, z));
            }
        }
        sb.Flow.MarkFullTopologyDirty();

        ThingDef brzDef = MakeHeadlessThingDef("TM_AetherDraftBrazier", typeof(Building), 1, 1);
        var brzComp = new CompAetherDraftBrazier
        {
            props = new CompProperties_AetherDraftBrazier { draftCorridorLength = 5, draftVelocityPerStep = 0.22f }
        };
        Building brzBldg = SpawnSandboxBuilding(sb, brzDef, new IntVec3(4, 0, 8), [brzComp]);
        brzBldg.Rotation = Rot4.East;

        Check.Equal(false, brzComp.IsLit, "Unfueled Draft Brazier starts unlit");
        brzComp.LoadFuelForTesting(20f, isManaWood: true);
        Check.Equal(true, brzComp.IsLit && brzComp.BurningManaWood, "Draft Brazier lights with Wood of Knowledge fuel");

        for (int s = 0; s < 25; s++)
            sb.Flow.StepNowSynchronously(1);

        LocalAetherCellSample tunnelMid = sb.Flow.SampleCell(new IntVec3(6, 0, 8));
        LocalAetherCellSample behindWall = sb.Flow.SampleCell(new IntVec3(10, 0, 8));
        Check.Equal(true, tunnelMid.Density > 0.72f && tunnelMid.VelocityX > 0.08f,
            $"Lit Draft Brazier enriches & propels Eastward Aether draft down mountain tunnel (rho={tunnelMid.Density:F3}, vx={tunnelMid.VelocityX:F3})");
        Check.Equal(true, tunnelMid.Impurity2 > 0.02f,
            $"Draft Brazier fueled with Wood of Knowledge infuses Anima Grace down the tunnel (mid={tunnelMid.Impurity2:F4}, src={sb.Flow.SampleCell(new IntVec3(4, 0, 8)).Impurity2:F4})");
        Check.Equal(true, Mathf.Abs(behindWall.VelocityX) < 0.005f,
            $"Draft Brazier stream stops cleanly at 0% Blocking Wall (behind wall vx={behindWall.VelocityX:F4})");

        // 4. Test 3.4 Aether Breeze Cantrip Node + Upkeep Reservation + Rotation + Scribe Cleanup
        ThingDef breezeDef = MakeHeadlessThingDef("TM_AetherBreezeNode", typeof(Building_TMAetherBreeze), 1, 1);
        var breezeNode = (Building_TMAetherBreeze)SpawnSandboxBuilding(sb, breezeDef, new IntVec3(5, 0, 14));
        breezeNode.FlowRotation = Rot4.East;
        for (int x = 4; x <= 12; x++)
            sb.Flow.Solver.SetDensityImmediate(sb.Flow.Solver.CellToIndex(x, 14), 0.45f);

        for (int s = 0; s < 16; s++)
            sb.Flow.StepNowSynchronously(1);

        LocalAetherCellSample breezeDownstream = sb.Flow.SampleCell(new IntVec3(8, 0, 14));
        Check.Equal(true, breezeDownstream.VelocityX > 0.10f,
            $"Aether Breeze cantrip node drives directional Eastward flow across 6 tiles (vx={breezeDownstream.VelocityX:F3})");
        Check.Equal(true, sb.Flow.SampleCell(new IntVec3(5, 0, 14)).Density > 0.50f,
            "Aether Breeze cantrip stabilizes depleted <100% air pocket");

        // Verify mage upkeep reservation & TMUpkeepBreakdown integration
        var oldBreezeAbil = TorannMagicDefOf.TM_AetherBreeze;
        var oldManaDef = TorannMagicDefOf.TM_Mana;
        try
        {
            var headlessBreezeAbil = (TMAbilityDef)RuntimeHelpers.GetUninitializedObject(typeof(TMAbilityDef));
            headlessBreezeAbil.defName = "TM_AetherBreeze";
            headlessBreezeAbil.label = "Aether breeze";
            headlessBreezeAbil.upkeepEnergyCost = 0.15f;
            TorannMagicDefOf.TM_AetherBreeze = headlessBreezeAbil;
            TorannMagicDefOf.TM_Mana ??= new NeedDef { defName = "TM_Mana", needClass = typeof(Need_Mana) };
            var mageTuple = PawnWithComps(true, false);
            var manaNeed = new Need_Mana(mageTuple.pawn) { def = TorannMagicDefOf.TM_Mana };
            Set(manaNeed, "curLevelInt", 1.0f);
            mageTuple.pawn.needs ??= (Pawn_NeedsTracker)RuntimeHelpers.GetUninitializedObject(typeof(Pawn_NeedsTracker));
            Set(mageTuple.pawn.needs, "pawn", mageTuple.pawn);
            Set(mageTuple.pawn.needs, "needs", new List<Need> { manaNeed });
            mageTuple.magic.summonedAetherBreezes = [breezeNode];

            var breakdown = TorannMagic.Hud.TMUpkeepBreakdown.BuildMana(mageTuple.pawn);
            Check.Equal(true, breakdown.Lines.Any(e => Mathf.Abs(e.ReservedMaxPoints - 15f) < 0.1f),
                "Sustained Aether Breeze reserves 15 MP (0.15) max mana in TMUpkeepBreakdown");
        }
        finally
        {
            TorannMagicDefOf.TM_AetherBreeze = oldBreezeAbil;
            TorannMagicDefOf.TM_Mana = oldManaDef;
        }

        // 5. Test 4.1 Mountain's Heart (TM_GeomanticLeyTap): Overhead Mountain Requirement, 16-Tile Spacing & Subterranean Generation
        ThingDef tapDef = MakeHeadlessThingDef("TM_GeomanticLeyTap", typeof(Building), 2, 2);
        tapDef.comps.Add(new CompProperties_GeomanticLeyTap { minTapSpacing = 16.0f });
        var tapPlaceWorker = new PlaceWorker_GeomanticLeyTap();

        // Surface / thin roof cell (18, 4) -> REJECTED!
        for (int z = 3; z <= 6; z++)
            for (int x = 17; x <= 20; x++)
                roofArr[sb.Map.cellIndices.CellToIndex(x, z)] = thinRoof;
        Check.Equal(false, tapPlaceWorker.AllowsPlacing(tapDef, new IntVec3(18, 0, 4), Rot4.North, sb.Map).Accepted,
            "PlaceWorker_GeomanticLeyTap rejects thin constructed roof / surface placement");

        // Carve subterranean cave hall (15..25, 13..21) under Overhead Mountain (isThickRoof = true)
        for (int z = 13; z <= 21; z++)
        {
            for (int x = 15; x <= 25; x++)
            {
                roofArr[sb.Map.cellIndices.CellToIndex(x, z)] = thickMountainRoof;
                sb.Flow.Solver.SetDensityImmediate(sb.Flow.Solver.CellToIndex(x, z), 0.52f);
            }
        }
        Check.Equal(true, tapPlaceWorker.AllowsPlacing(tapDef, new IntVec3(19, 0, 17), Rot4.North, sb.Map).Accepted,
            "PlaceWorker_GeomanticLeyTap accepts 2x2 footprint completely under Overhead Mountain");

        var tapComp = new CompGeomanticLeyTap { props = new CompProperties_GeomanticLeyTap { minTapSpacing = 16.0f } };
        Building tapBldg = SpawnSandboxBuilding(sb, tapDef, new IntVec3(19, 0, 17), [tapComp]);
        sb.Map.listerThings.Add(tapBldg);

        // Second tap 6 tiles away under thick roof -> REJECTED (< 16 tiles)!
        Check.Equal(false, tapPlaceWorker.AllowsPlacing(tapDef, new IntVec3(22, 0, 17), Rot4.North, sb.Map).Accepted,
            "PlaceWorker_GeomanticLeyTap enforces 16-tile minimum spacing between Mountain's Heart wells");
        // Second tap 17 tiles away under thick roof at (4, 8) -> expand thick roof to 2x2 (4..5, 8..9) and verify ACCEPTED!
        for (int z = 8; z <= 9; z++)
            for (int x = 4; x <= 5; x++)
                roofArr[sb.Map.cellIndices.CellToIndex(x, z)] = thickMountainRoof;
        Check.Equal(true, tapPlaceWorker.AllowsPlacing(tapDef, new IntVec3(4, 0, 8), Rot4.North, sb.Map).Accepted,
            "PlaceWorker_GeomanticLeyTap allows second Mountain's Heart well >= 16 tiles away");

        Check.Equal(true, tapComp.IsActive, "Subterranean Mountain's Heart ley-tap is active");
        for (int s = 0; s < 56; s++)
            sb.Flow.StepNowSynchronously(1);

        LocalAetherCellSample tapCore = sb.Flow.SampleCell(new IntVec3(19, 0, 17));
        LocalAetherCellSample tapEastRing = sb.Flow.SampleCell(new IntVec3(21, 0, 17));
        Check.Equal(true, tapCore.Density > 1.00f && tapCore.Density <= 1.36f,
            $"Mountain's Heart replenishes subterranean cave from 52% up above 100% toward 135% Pure Aether (got {tapCore.Density * 100f:F1}%)");
        Check.Equal(true, tapEastRing.VelocityX > 0.04f,
            $"Mountain's Heart pulses outward radial circulation into surrounding cave hall (east vx={tapEastRing.VelocityX:F3})");

        // 6. Test 5.1 Aether Carousel Windmill: Becalmed vs Spinning Rotor + Up to +35% Workbench Speed + Non-Stacking + Crucible Yield
        StatDef workStat = StatDefOf.WorkTableWorkSpeedFactor ?? new StatDef { defName = "WorkTableWorkSpeedFactor", defaultBaseValue = 1f };
        var oldWorkStat = StatDefOf.WorkTableWorkSpeedFactor;
        StatDefOf.WorkTableWorkSpeedFactor = workStat;
        try
        {
            StatPart_AetherWindmill.EnsureRegistered();
            var wmStatPart = workStat.parts.OfType<StatPart_AetherWindmill>().Single();

            ThingDef wmDef = MakeHeadlessThingDef("TM_AetherWindmill", typeof(Building), 2, 2);
            var wmProps = new CompProperties_AetherWindmill { effectRadius = 4.9f, maxWorkbenchSpeedOffset = 0.35f, rotorDrawSize = 2.04f };
            var wmComp = new CompAetherWindmill { props = wmProps };
            IntVec3 wmPos = new(10, 0, 19);

            // Make area around (10, 19) completely stagnant (0 c/s, 100% density)
            for (int z = 17; z <= 22; z++)
            {
                for (int x = 8; x <= 14; x++)
                {
                    int idx = sb.Flow.Solver.CellToIndex(x, z);
                    sb.Flow.Solver.SetDensityImmediate(idx, 1.00f);
                    sb.Flow.Solver.ReadVelX[idx] = 0f;
                    sb.Flow.Solver.ReadVelZ[idx] = 0f;
                }
            }

            SpawnSandboxBuilding(sb, wmDef, wmPos, [wmComp]);
            ThingDef benchDef = MakeHeadlessThingDef("TableSculpting_Test", typeof(Building_WorkTable), 2, 1);
            benchDef.thingClass = typeof(Building_WorkTable);
            Building bench = SpawnSandboxBuilding(sb, benchDef, new IntVec3(12, 0, 19));

            wmComp.AdvanceRotorForTest(1.0f);
            Check.Equal(0f, wmComp.RotorAngleDeg, "Becalmed Aether Windmill rotor stays stationary in 0 c/s stagnant air");
            Check.Equal(0f, wmComp.CurrentWorkSpeedOffset, "Becalmed Aether Windmill grants 0% workbench bonus");

            float valBecalmed = 1.0f;
            wmStatPart.TransformValue(StatRequest.For(bench), ref valBecalmed);
            Check.Equal(1.0f, valBecalmed, "StatPart_AetherWindmill adds +0% when windmill is becalmed");

            // Now drive a brisk Eastward Aether stream across the Windmill!
            for (int z = 18; z <= 21; z++)
            {
                for (int x = 9; x <= 12; x++)
                {
                    int idx = sb.Flow.Solver.CellToIndex(x, z);
                    sb.Flow.Solver.SetDensityImmediate(idx, 1.15f);
                    sb.Flow.Solver.AddVelocityImmediate(idx, 0.28f, 0f);
                }
            }
            wmComp.AdvanceRotorForTest(0.5f);
            Check.Equal(true, wmComp.RotorAngleDeg > 20f,
                $"Spinning Aether Windmill advances 90° top-down rotor angle in moving Aether current (angle={wmComp.RotorAngleDeg:F1}°)");
            Check.Equal(true, Mathf.Abs(wmComp.CurrentWorkSpeedOffset - 0.35f) < 0.02f,
                $"Full Aether stream drives Windmill to +35% workbench speed bonus (got +{wmComp.CurrentWorkSpeedOffset * 100f:F1}%)");

            // Second Windmill right next to the same bench MUST NOT stack past +35%!
            var wmComp2 = new CompAetherWindmill { props = wmProps };
            SpawnSandboxBuilding(sb, wmDef, new IntVec3(10, 0, 17), [wmComp2]);
            for (int z = 16; z <= 18; z++)
                for (int x = 9; x <= 12; x++)
                    sb.Flow.Solver.AddVelocityImmediate(sb.Flow.Solver.CellToIndex(x, z), 0.28f, 0f);
            wmComp2.RefreshSampleNow();

            float valSpinning = 1.0f;
            wmStatPart.TransformValue(StatRequest.For(bench), ref valSpinning);
            Check.Equal(true, valSpinning > 1.33f && valSpinning <= 1.351f,
                $"Multiple Aether Windmills do not stack beyond +35% workbench speed (got {valSpinning:F3}x)");

            // Place an active crystal-burning Mana Crucible next to the bench -> Windmill yields cleanly so bonuses don't double-dip!
            ThingDef crucDef = MakeHeadlessThingDef("TM_ManaCrucible", typeof(Building), 1, 1);
            var crucRefuel = new CompRefuelable { props = new CompProperties_Refuelable { fuelCapacity = 5.0f } };
            var crucComp = new CompManaCrucible
            {
                props = new CompProperties_ManaCrucible { effectRadius = 6.0f }
            };
            SpawnSandboxBuilding(sb, crucDef, new IntVec3(13, 0, 19), [crucRefuel, crucComp]);
            crucComp.LoadCrystalsDirect(AetherCrucibleFuelMode.Pure, 1.0f);

            float valWithCrucible = 1.0f;
            wmStatPart.TransformValue(StatRequest.For(bench), ref valWithCrucible);
            Check.Equal(1.0f, valWithCrucible,
                "StatPart_AetherWindmill yields cleanly when an active Mana Crucible already accelerates the workbench");
        }
        finally
        {
            StatDefOf.WorkTableWorkSpeedFactor = oldWorkStat;
        }
    }

    private static void AetherTrapAndCrystallizer5xCost(RuntimeFixture f)
    {
        string xmlPath = Path.Combine(f.Repository, "v1.7/Defs/AetherFlow/TM_AetherFlow_Defs.xml");
        var doc = XDocument.Load(xmlPath);
        var defsByName = doc.Descendants("ThingDef")
            .Where(e => e.Element("defName") != null)
            .ToDictionary(e => e.Element("defName")!.Value, e => e, StringComparer.Ordinal);

        float GetCryst(string dn, string field) =>
            float.Parse(defsByName[dn].Element("comps")!.Elements("li")
                .First(li => li.Attribute("Class")?.Value == "TorannMagic.AetherFlow.CompProperties_AetherCrystallizer")
                .Element(field)!.Value, System.Globalization.CultureInfo.InvariantCulture);

        Check.Equal(500f, GetCryst("TM_AetherCrystallizer", "unitsPerCrystal"), "Industrial crystallizer needs 500 units");
        Check.Equal(600f, GetCryst("TM_AetherCrystallizer_Medieval", "unitsPerCrystal"), "Medieval crystallizer needs 600 units");
        Check.Equal(700f, GetCryst("TM_AetherCrystallizer_Neolithic", "unitsPerCrystal"), "Neolithic crystallizer needs 700 units");
        Check.Equal(22500f, GetCryst("TM_AetherCrystallizer", "formationTicks"), "Industrial crystallizer forms in 9 hours (~1.0/day with 1 pump)");
        Check.Equal(60000f, GetCryst("TM_AetherCrystallizer_Medieval", "formationTicks"), "Medieval crystallizer forms in 1 day");
        Check.Equal(60000f, GetCryst("TM_AetherCrystallizer_Neolithic", "formationTicks"), "Neolithic crystallizer forms in 1 day");

        Check.Equal(true, defsByName.ContainsKey("TM_AetherTrap"), "TM_AetherTrap exists");
        var trapDefXml = defsByName["TM_AetherTrap"];
        Check.Equal(true, File.Exists(Path.Combine(f.Repository, "v1.7/Textures/Buildings/AetherFlow/AetherTrap.png")), "AetherTrap.png exists");
        var reqs = trapDefXml.Element("researchPrerequisites")?.Elements("li").Select(x => x.Value).ToList() ?? new List<string>();
        Check.Equal(true, reqs.Contains("TM_AetherEngineering"), "TM_AetherTrap requires TM_AetherEngineering");

        using var sb = new AetherSandbox(25, 25);
        ThingDef trapDef = MakeHeadlessThingDef("TM_AetherTrap", typeof(Building), 2, 2);
        var trapProps = new CompProperties_AetherTrap { trapRadius = 7.9f, windRetentionFactor = 0.85f, pullStrengthPerStep = 0.08f, targetDensityCap = 1.65f };
        var trapComp = new CompAetherTrap { props = trapProps };
        SpawnSandboxBuilding(sb, trapDef, new IntVec3(12, 0, 12), [trapComp]);

        int insideIdx = sb.Flow.Solver.CellToIndex(12, 12);
        int rimIdx = sb.Flow.Solver.CellToIndex(18, 12);
        int outsideIdx = sb.Flow.Solver.CellToIndex(21, 12);
        sb.Flow.Solver.SetDensityImmediate(insideIdx, 1.0f);
        sb.Flow.Solver.SetDensityImmediate(rimIdx, 0.9f);
        sb.Flow.Solver.SetDensityImmediate(outsideIdx, 1.4f);
        sb.Flow.Solver.AddVelocityImmediate(insideIdx, 2.0f, 0f);
        sb.Flow.Solver.AddVelocityImmediate(rimIdx, 2.0f, 0f);

        Check.Equal(true, trapComp.IsActive, "Sandbox Aether Trap is active");
        float velBefore = sb.Flow.Solver.ReadVelX[rimIdx];
        float outBefore = sb.Flow.Solver.ReadDensity[outsideIdx];
        trapComp.TickFluidStep(sb.Flow, sb.Flow.Solver);
        Check.Equal(true, sb.Flow.Solver.ReadVelX[rimIdx] < velBefore * 0.5f, "Trap strongly dampens wind velocity inside radius");
        Check.Equal(true, sb.Flow.Solver.ReadDensity[outsideIdx] < outBefore, "Trap draws passing aether inward from outer band");
        Check.Equal(true, trapComp.LastPulledPerStep > 0f, "Trap records pulled aether");

        foreach (string lang in new[] { "English", "Russian", "Ukrainian", "ChineseSimplified", "Japanese", "Spanish", "Portuguese", "PortugueseBrazilian", "Turkish" })
        {
            var kdoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Languages", lang, "Keyed/TM_AetherFlow.xml"));
            foreach (string k in new[] {
                "TM_AetherCrystallizer_InspectForming",
                "TM_AetherTrap_InspectOffline", "TM_AetherTrap_InspectNoFuel", "TM_AetherTrap_InspectActive",
                "TM_AetherSuppressor_CrystalBtn", "TM_AetherSuppressor_CrystalDesc",
                "TM_AetherSuppressor_InspectNoCrystal", "TM_AetherSuppressor_InspectCrystalActive",
                "TM_AetherSource_PomanaPlantDesc"
            })
                Check.Equal(true, !string.IsNullOrWhiteSpace(kdoc.Root!.Element(k)?.Value), $"{lang} defines {k}");
            if (lang != "English")
            {
                var ddoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Languages", lang, "DefInjected/ThingDef/TM_AetherFlow_TierVariants.xml"));
                Check.Equal(true, !string.IsNullOrWhiteSpace(ddoc.Root!.Element("TM_AetherTrap.label")?.Value), $"{lang} defines TM_AetherTrap.label");
                Check.Equal(true, !string.IsNullOrWhiteSpace(ddoc.Root!.Element("TM_AetherTrap.description")?.Value), $"{lang} defines TM_AetherTrap.description");
            }
        }

        // Balance pass: exact RawMagicyte costs
        int GetCost(string dn, string item) =>
            int.Parse(defsByName[dn].Element("costList")!.Element(item)!.Value, System.Globalization.CultureInfo.InvariantCulture);
        Check.Equal(25, GetCost("TM_AetherPump_Neolithic", "RawMagicyte"), "Stone siphon magicyte");
        Check.Equal(25, GetCost("TM_AetherPump_Medieval", "RawMagicyte"), "Steam pump magicyte");
        Check.Equal(25, GetCost("TM_AetherPump", "RawMagicyte"), "Industrial pump magicyte");
        Check.Equal(15, GetCost("TM_AetherOutlet_Neolithic", "RawMagicyte"), "Rune outlet magicyte");
        Check.Equal(15, GetCost("TM_AetherOutlet_Medieval", "RawMagicyte"), "Copper outlet magicyte");
        Check.Equal(15, GetCost("TM_AetherOutlet", "RawMagicyte"), "Industrial outlet magicyte");
        Check.Equal(30, GetCost("TM_AetherAstrolabe_Neolithic", "RawMagicyte"), "Bone observatory magicyte");
        Check.Equal(30, GetCost("TM_AetherAstrolabe_Medieval", "RawMagicyte"), "Armillary table magicyte");
        Check.Equal(30, GetCost("TM_AetherAstrolabe", "RawMagicyte"), "Astrolabe magicyte");
        Check.Equal(25, GetCost("TM_AetherCrystallizer_Neolithic", "RawMagicyte"), "Neolithic crystallizer magicyte");
        Check.Equal(40, GetCost("TM_AetherCrystallizer_Medieval", "RawMagicyte"), "Medieval crystallizer magicyte");
        Check.Equal(25, GetCost("TM_ManaCrucible_Neolithic", "RawMagicyte"), "Neolithic crucible magicyte");
        Check.Equal(40, GetCost("TM_ManaCrucible_Medieval", "RawMagicyte"), "Medieval crucible magicyte");
        Check.Equal(25, GetCost("TM_AetherFieldSuppressor_Neolithic", "RawMagicyte"), "Ward disk magicyte");
        Check.Equal(null, defsByName["TM_AetherFieldSuppressor_Medieval"].Element("costList")!.Element("TM_ManaCrystal_Void"), "Bell dampener no longer costs Void crystal upfront");
        Check.Equal(4, GetCost("TM_AetherTrap", "ComponentIndustrial"), "Aether Trap uses basic vanilla ComponentIndustrial");

        // Medieval Bell Dampener post-build 4-crystal loader & dynamic type scaling
        var bellDef = MakeHeadlessThingDef("TM_AetherFieldSuppressor_Medieval", typeof(Building), 1, 1);
        var bellRefuelProps = new CompProperties_Refuelable { fuelCapacity = 4f, fuelConsumptionRate = 0f, consumeFuelOnlyWhenUsed = true };
        var bellRefuel = new CompRefuelable { props = bellRefuelProps };
        var bellSuppProps = new CompProperties_AetherFieldSuppressor { suppressRadius = 4.9f, drainPerCellStep = 0.45f };
        var bellSupp = new CompAetherFieldSuppressor { props = bellSuppProps };
        SpawnSandboxBuilding(sb, bellDef, new IntVec3(6, 0, 6), [bellRefuel, bellSupp]);
        bellSupp.PostSpawnSetup(false);
        Check.Equal(false, bellSupp.IsActive, "Bell dampener inactive with 0 crystals loaded");

        bellSupp.SetDesiredCrystalMode(AetherCrucibleFuelMode.Void);
        bellRefuel.Refuel(4f);
        Check.Equal(true, bellSupp.IsActive, "Bell dampener active with 4 Void crystals");
        float voidDrain = bellSupp.EffectiveDrainPerCellStep;
        float voidRadius = bellSupp.EffectiveRadius;
        Check.Equal(true, Mathf.Abs(voidRadius - 5.9f) < 0.01f, $"Void crystal grants +1.0r (got {voidRadius})");

        bellSupp.SetDesiredCrystalMode(AetherCrucibleFuelMode.Anima, ejectMismatched: false);
        bellSupp.NotifyRefueledWithThings(new List<Thing>());
        // Simulate switching to Pure (1.00x) and Anima (0.70x)
        var loadedFld = typeof(CompAetherFieldSuppressor).GetField("loadedCrystalMode", BindingFlags.Instance | BindingFlags.NonPublic)!;
        loadedFld.SetValue(bellSupp, AetherCrucibleFuelMode.Pure);
        float pureDrain = bellSupp.EffectiveDrainPerCellStep;
        loadedFld.SetValue(bellSupp, AetherCrucibleFuelMode.Anima);
        float animaDrain = bellSupp.EffectiveDrainPerCellStep;
        Check.Equal(true, voidDrain > pureDrain && pureDrain > animaDrain, "Void > Pure > Anima suppression efficiency");

        // Medieval Overhaul conditional patch & zero electricity on Neolithic/Medieval tiers
        var moPatchPath = Path.Combine(f.Repository, "v1.7/Patches/MO_AetherFlow_Patch.xml");
        Check.Equal(true, File.Exists(moPatchPath), "MO_AetherFlow_Patch.xml exists");
        string moPatchText = File.ReadAllText(moPatchPath);
        Check.Equal(true, moPatchText.Contains("DankPyon.Medieval.Overhaul"), "MO patch targets DankPyon.Medieval.Overhaul");
        Check.Equal(true, moPatchText.Contains("DankPyon_IronIngot"), "MO patch swaps Steel to DankPyon_IronIngot");
        Check.Equal(true, moPatchText.Contains("DankPyon_RawWood"), "MO patch swaps Neolithic WoodLog to DankPyon_RawWood");
        Check.Equal(true, moPatchText.Contains("DankPyon_Engineering") && moPatchText.Contains("DankPyon_Alchemy"), "MO patch links medieval research");
        Check.Equal(true, moPatchText.Contains("/designationCategory"), "MO patch hides Neolithic/Medieval build buttons without MO");
        Check.Equal(true, moPatchText.Contains("/researchPrerequisites"), "MO patch removes Neolithic/Medieval research unlock entries without MO");
        string[] tierDefs = [
            "TM_AetherPump_Medieval", "TM_AetherPump_Neolithic",
            "TM_AetherConduit_Medieval", "TM_AetherConduit_Neolithic",
            "TM_AetherOutlet_Medieval", "TM_AetherOutlet_Neolithic",
            "TM_AetherAstrolabe_Medieval", "TM_AetherAstrolabe_Neolithic",
            "TM_AetherCrystallizer_Medieval", "TM_AetherCrystallizer_Neolithic",
            "TM_ManaCrucible_Medieval", "TM_ManaCrucible_Neolithic",
            "TM_AetherFieldSuppressor_Medieval", "TM_AetherFieldSuppressor_Neolithic"
        ];
        foreach (string td in tierDefs)
        {
            Check.Equal(true, moPatchText.Contains($"defName=\"{td}\""), $"MO patch covers {td}");
            var defXml = defsByName[td];
            var compsXml = defXml.Element("comps");
            bool hasPower = compsXml != null && compsXml.Elements("li").Any(li => li.Attribute("Class")?.Value == "CompProperties_Power");
            Check.Equal(false, hasPower, $"{td} requires no electricity");
            bool hasElecReq = defXml.Element("researchPrerequisites")?.Elements("li").Any(li => li.Value == "Electricity") ?? false;
            Check.Equal(false, hasElecReq, $"{td} has no Electricity research prerequisite");
        }

        // Pomana bush Option A weak emission constants (vastly below unique Anima Tree)
        Check.Equal(true, MapComponent_AetherFlow.PomanaMaxAetherPerStep > 0f && MapComponent_AetherFlow.PomanaMaxAetherPerStep < 0.01f, "Pomana pure Aether rate is weak (<0.01/step)");
        Check.Equal(true, MapComponent_AetherFlow.PomanaMaxAnimaGracePerStep > 0f && MapComponent_AetherFlow.PomanaMaxAnimaGracePerStep < 0.01f, "Pomana Anima Grace rate is weak (<0.01/step)");
        Check.Equal(true, MapComponent_AetherFlow.PomanaAetherCeiling <= 1.20f, "Pomana pure Aether ceiling capped conservatively");

        // Verify AetherSourceUIUtility reports Pomana separately from Anima Tree
        var animaDef = MakeHeadlessThingDef("Plant_TreeAnima", typeof(Plant), 1, 1);
        var pomanaDef = MakeHeadlessThingDef("TM_Plant_Pomanasyrrium", typeof(Plant), 1, 1);
        Check.Equal(true, AetherSourceUIUtility.TryDescribeSource(animaDef, null, null, out var animaDesc), "Anima Tree described");
        Check.Equal(true, AetherSourceUIUtility.TryDescribeSource(pomanaDef, null, null, out var pomanaDesc), "Pomana bush described");
        Check.Equal(true, animaDesc.ShortSummary != pomanaDesc.ShortSummary, "Pomana tooltip differs from Anima Tree");
        Check.Equal(true, pomanaDesc.ShortSummary.Contains("115%"), $"Pomana tooltip shows 115% ceiling (got: {pomanaDesc.ShortSummary})");

        // Necromantic Control Obelisk XML, 9-language parity, progressive tax curve & slot weights
        var obXml = defsByName["TM_NecroControlObelisk"];
        Check.Equal("80", obXml.Element("costStuffCount")!.Value, "Control Obelisk costs 80 stone");
        Check.Equal(40, GetCost("TM_NecroControlObelisk", "RawMagicyte"), "Control Obelisk costs 40 RawMagicyte");
        Check.Equal(1, GetCost("TM_NecroControlObelisk", "TM_ManaCrystal_Necrotic"), "Control Obelisk costs 1 Necrotic crystal");
        Check.Equal(null, obXml.Element("costList")!.Element("Steel"), "Control Obelisk requires no Steel (MO friendly)");
        var obRefuelXml = obXml.Element("comps")!.Elements("li").First(li => li.Attribute("Class")?.Value == "CompProperties_Refuelable");
        Check.Equal("0.5", obRefuelXml.Element("fuelConsumptionRate")!.Value, "Control Obelisk consumes 1 crystal / 2 days");
        Check.Equal("5.0", obRefuelXml.Element("fuelCapacity")!.Value, "Control Obelisk stores max 5 crystals");
        Check.Equal(true, File.Exists(Path.Combine(f.Repository, "v1.7/Textures/Buildings/AetherFlow/NecroControlObelisk.png")), "NecroControlObelisk.png exists");

        // Bell Dampener v6 top-down sprite drawSize check
        Check.Equal("(1.18,1.18)", defsByName["TM_AetherFieldSuppressor_Medieval"].Element("graphicData")!.Element("drawSize")!.Value, "Bell Dampener v6 drawSize is (1.18,1.18)");

        // Progressive tax multiplier curve: 0..5 => 1x, 6..10 => 2x, 11..15 => 2.5x, 16..20 => 3x, 21..25 => 3.5x
        Check.Equal(1.0f, NecroControlUtility.GetControlTaxMultiplier(0, 5), "Tax 0/5 = 1.0x");
        Check.Equal(1.0f, NecroControlUtility.GetControlTaxMultiplier(5, 5), "Tax 5/5 = 1.0x");
        Check.Equal(2.0f, NecroControlUtility.GetControlTaxMultiplier(6, 5), "Tax 6/5 = 2.0x");
        Check.Equal(2.0f, NecroControlUtility.GetControlTaxMultiplier(10, 5), "Tax 10/5 = 2.0x");
        Check.Equal(2.5f, NecroControlUtility.GetControlTaxMultiplier(11, 5), "Tax 11/5 = 2.5x");
        Check.Equal(2.5f, NecroControlUtility.GetControlTaxMultiplier(15, 5), "Tax 15/5 = 2.5x");
        Check.Equal(3.0f, NecroControlUtility.GetControlTaxMultiplier(16, 5), "Tax 16/5 = 3.0x");
        Check.Equal(3.5f, NecroControlUtility.GetControlTaxMultiplier(21, 5), "Tax 21/5 = 3.5x");
        // With 4 active obelisks (cap = 25):
        Check.Equal(1.0f, NecroControlUtility.GetControlTaxMultiplier(25, 25), "Tax 25/25 = 1.0x");
        Check.Equal(2.0f, NecroControlUtility.GetControlTaxMultiplier(26, 25), "Tax 26/25 = 2.0x");

        // Slot weight check: human (1.0) => 1 slot, monster (1.5+) => 2 slots
        var humanRace = MakeHeadlessThingDef("TM_TestHumanRace", typeof(Pawn), 1, 1);
        humanRace.race = new RaceProperties { baseBodySize = 1.0f };
        var humanPawn = new Pawn { def = humanRace };
        var monsterRace = MakeHeadlessThingDef("TM_TestMonsterRace", typeof(Pawn), 1, 1);
        monsterRace.race = new RaceProperties { baseBodySize = 1.8f };
        var monsterPawn = new Pawn { def = monsterRace };
        Check.Equal(1, NecroControlUtility.GetUndeadControlSlots(humanPawn), "Human undead = 1 slot");
        Check.Equal(2, NecroControlUtility.GetUndeadControlSlots(monsterPawn), "Monster undead (BodySize 1.8) = 2 slots");

        // 9-language parity for Necro Control Obelisk
        foreach (string lang in new[] { "English", "Russian", "Ukrainian", "ChineseSimplified", "Japanese", "Spanish", "Portuguese", "PortugueseBrazilian", "Turkish" })
        {
            var kdoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Languages", lang, "Keyed/TM_AetherFlow.xml"));
            foreach (string k in new[] {
                "TM_NecroObelisk_BindBtn", "TM_NecroObelisk_BindDesc", "TM_NecroObelisk_InspectActive",
                "TM_NecroObelisk_InspectHeartLinked", "TM_NecroObelisk_InspectHeartMissing", "TM_NecroObelisk_CapReached"
            })
                Check.Equal(true, !string.IsNullOrWhiteSpace(kdoc.Root!.Element(k)?.Value), $"{lang} defines {k}");
            if (lang != "English")
            {
                var ddoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Languages", lang, "DefInjected/ThingDef/TM_AetherFlow_TierVariants.xml"));
                Check.Equal(true, !string.IsNullOrWhiteSpace(ddoc.Root!.Element("TM_NecroControlObelisk.label")?.Value), $"{lang} defines TM_NecroControlObelisk.label");
                Check.Equal(true, !string.IsNullOrWhiteSpace(ddoc.Root!.Element("TM_NecroControlObelisk.description")?.Value), $"{lang} defines TM_NecroControlObelisk.description");
            }
        }
    }

    private sealed class FakeExternalPipeConsumer : ThingComp, IAetherPipeConsumer
    {
        public bool Accepting = true;
        public float Capacity = 20f;
        public float Accepted;
        public int LastSlot = -99;

        public bool CanAcceptFromPipe => Accepting && Accepted < Capacity - 0.001f;

        public float AcceptFluidFromPipe(int impuritySlot, float offeredPipeUnits)
        {
            if (!CanAcceptFromPipe || offeredPipeUnits <= 0f) return 0f;
            float take = Mathf.Min(offeredPipeUnits, Capacity - Accepted);
            Accepted += take;
            LastSlot = impuritySlot;
            return take;
        }
    }

    private static void ExternalPipeConsumerAndToggleRegistration(RuntimeFixture f)
    {
        var consumer = new FakeExternalPipeConsumer();
        var net = new AetherPipeNetwork { NetworkId = 42 };
        net.ExternalConsumers.Add(consumer);

        Check.Equal(true, net.HasDownstreamConsumers(null), "External consumer marks network as having downstream consumers");

        float taken1 = net.PushFluid(null, TMAetherImpurityRegistry.SlotAnimaGrace, 12.5f, null);
        Check.Equal(true, Mathf.Abs(taken1 - 12.5f) < 0.001f, $"PushFluid routes 12.5 Anima Grace units to external consumer (got {taken1})");
        Check.Equal(TMAetherImpurityRegistry.SlotAnimaGrace, consumer.LastSlot, "External consumer receives exact impurity slot");

        float taken2 = net.PushFluid(null, TMAetherImpurityRegistry.SlotAnimaGrace, 15.0f, null);
        Check.Equal(true, Mathf.Abs(taken2 - 7.5f) < 0.001f, $"External consumer accepts only remaining capacity 7.5 (got {taken2})");
        Check.Equal(false, net.HasDownstreamConsumers(null), "Full external consumer no longer reports downstream capacity");

        var testDef = MakeHeadlessThingDef("TM_AA_TestUnitProbe", typeof(Building), 1, 1);
        Check.Equal(false, AetherFlowToggleUtility.IsAetherFlowDef(testDef), "Unregistered external def is not in AetherFlow set");
        AetherFlowToggleUtility.RegisterExternalAetherDef(testDef.defName);
        Check.Equal(true, AetherFlowToggleUtility.IsAetherFlowDef(testDef), "Registered external def participates in enableAetherFlow toggling");
    }

    private static void ParacyteAcceleratorTiersReservoir1500AndPumpRadius(RuntimeFixture f)
    {
        // 1. Paracyte yield = 10
        var plantsDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/ThingDefs/TM_Plants.xml"));
        var paracyteDef = plantsDoc.Descendants("ThingDef").Single(e => e.Element("defName")?.Value == "TM_Plant_Paracyte");
        Check.Equal("10", paracyteDef.Element("plant")?.Element("harvestYield")?.Value, "TM_Plant_Paracyte harvestYield buffed to 10");

        // 2. Reservoir 1500, pumps buffed, Industrial crystallizer 9h (22500t)
        var afDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Defs/AetherFlow/TM_AetherFlow_Defs.xml"));
        var defs = afDoc.Descendants("ThingDef")
            .Where(e => e.Element("defName") != null)
            .ToDictionary(e => e.Element("defName")!.Value, e => e, StringComparer.Ordinal);

        float GetCompFloat(string dn, string compClass, string field) =>
            float.Parse(defs[dn].Element("comps")!.Elements("li")
                .First(li => li.Attribute("Class")?.Value == compClass)
                .Element(field)!.Value, System.Globalization.CultureInfo.InvariantCulture);

        Check.Equal(1500f, GetCompFloat("TM_AetherReservoir", "TorannMagic.AetherFlow.CompProperties_AetherReservoir", "maxStoredAether"), "Reservoir XML capacity is 1500");
        Check.Equal(1500f, new CompProperties_AetherReservoir().maxStoredAether, "Reservoir C# default capacity is 1500");

        Check.Equal(0.28f, GetCompFloat("TM_AetherPump", "TorannMagic.AetherFlow.CompProperties_AetherPump", "transferRatePerStep"), "Industrial pump rate is 0.28");
        Check.Equal(0.18f, GetCompFloat("TM_AetherPump_Medieval", "TorannMagic.AetherFlow.CompProperties_AetherPump", "transferRatePerStep"), "Medieval pump rate is 0.18");
        Check.Equal(0.11f, GetCompFloat("TM_AetherPump_Neolithic", "TorannMagic.AetherFlow.CompProperties_AetherPump", "transferRatePerStep"), "Neolithic pump rate is 0.11");
        Check.Equal(0.28f, new CompProperties_AetherPump().transferRatePerStep, "Pump C# default rate is 0.28");

        Check.Equal(22500f, GetCompFloat("TM_AetherCrystallizer", "TorannMagic.AetherFlow.CompProperties_AetherCrystallizer", "formationTicks"), "Industrial crystallizer forms in 22500 ticks");

        // 3. Paracyte Accelerator tiers XML + textures + toggle registration + 9-language parity
        var specs = new (string defName, int halfExtent, float mult, float fuelRate, string tex)[]
        {
            ("TM_ParacyteAccelerator", 5, 2.0f, 4.0f, "ParacyteAccelerator.png"),
            ("TM_ParacyteAccelerator_Medieval", 4, 1.6f, 2.5f, "ParacyteAccelerator_Medieval.png"),
            ("TM_ParacyteAccelerator_Neolithic", 3, 1.35f, 1.5f, "ParacyteAccelerator_Neolithic.png"),
        };

        foreach (var s in specs)
        {
            Check.Equal(true, defs.ContainsKey(s.defName), $"{s.defName} exists in XML");
            Check.Equal("TM_DD_ParacyteAccelerators", defs[s.defName].Element("designatorDropdown")?.Value, $"{s.defName} grouped in TM_DD_ParacyteAccelerators");
            Check.Equal((float)s.halfExtent, GetCompFloat(s.defName, "TorannMagic.AetherFlow.CompProperties_ParacyteAccelerator", "halfExtent"), $"{s.defName} halfExtent");
            Check.Equal(s.mult, GetCompFloat(s.defName, "TorannMagic.AetherFlow.CompProperties_ParacyteAccelerator", "growthMultiplier"), $"{s.defName} growthMultiplier");
            Check.Equal(s.fuelRate, GetCompFloat(s.defName, "CompProperties_Refuelable", "fuelConsumptionRate"), $"{s.defName} fuelConsumptionRate");
            Check.Equal("false", defs[s.defName].Element("comps")!.Elements("li")
                .First(li => li.Attribute("Class")?.Value == "CompProperties_Refuelable")
                .Element("consumeFuelOnlyWhenUsed")!.Value, $"{s.defName} consumes continuously when active (anti-exploit)");
            Check.Equal(true, File.Exists(Path.Combine(f.Repository, "v1.7/Textures/Buildings/AetherFlow", s.tex)), $"{s.tex} exists");
            Check.Equal(true, AetherFlowToggleUtility.IsAetherFlowDef(MakeHeadlessThingDef(s.defName, typeof(Building), 2, 2)), $"{s.defName} registered in AetherFlowToggleUtility");
        }

        string[] langs = ["ChineseSimplified", "English", "Japanese", "Portuguese", "PortugueseBrazilian", "Russian", "Spanish", "Turkish", "Ukrainian"];
        string[] keyedKeys = ["TM_ParacyteAccelerator_InspectActive", "TM_ParacyteAccelerator_InspectNoFuel", "TM_ParacyteAccelerator_InspectOffline", "TM_ParacyteAccelerator_InspectBroken", "TM_ParacyteAccelerator_PlantBoosted"];
        foreach (string lang in langs)
        {
            var kDoc = XDocument.Load(Path.Combine(f.Repository, "v1.7/Languages", lang, "Keyed/TM_AetherFlow.xml"));
            foreach (string k in keyedKeys)
                Check.Equal(true, !string.IsNullOrWhiteSpace(kDoc.Root!.Element(k)?.Value), $"{lang} has keyed {k}");
            string tPath = Path.Combine(f.Repository, "v1.7/Languages", lang, "DefInjected/ThingDef/TM_AetherFlow_Defs.xml");
            if (lang != "English")
            {
                var tDoc = XDocument.Load(tPath);
                foreach (var s in specs)
                {
                    Check.Equal(true, !string.IsNullOrWhiteSpace(tDoc.Root!.Element(s.defName + ".label")?.Value), $"{lang} has {s.defName}.label");
                    Check.Equal(true, !string.IsNullOrWhiteSpace(tDoc.Root!.Element(s.defName + ".description")?.Value), $"{lang} has {s.defName}.description");
                }
            }
        }

        // 4. Runtime r=2 pump intake respects blocking walls + Accelerator exact 12x12/10x10/8x8 non-stacking & fuel gating
        using var sb = new AetherSandbox(25, 25);
        ThingDef pumpDef = MakeHeadlessThingDef("TM_AetherPump", typeof(Building), 1, 1);
        var pumpComp = new CompAetherPump { props = new CompProperties_AetherPump { transferRatePerStep = 0.28f }, SelectedFluid = AetherFluidSelection.PureManaOnly };
        SpawnSandboxBuilding(sb, pumpDef, new IntVec3(12, 0, 12), [pumpComp]);

        int r2Cell = sb.Flow.Solver.CellToIndex(14, 12);
        int midCell = sb.Flow.Solver.CellToIndex(13, 12);
        sb.Flow.Solver.SetDensityImmediate(r2Cell, 1.85f);
        sb.Flow.Solver.Permeability[midCell] = 1f;
        sb.Flow.Solver.Permeability[r2Cell] = 1f;
        float sampleOpen = pumpComp.SampleLocalIntakeDensity(sb.Flow.Solver);
        Check.Equal(true, Mathf.Abs(sampleOpen - 1.85f) < 0.01f, $"Pump samples open r=2 cell (got {sampleOpen:F2})");

        sb.Flow.Solver.Permeability[midCell] = 0f; // Blocking wall between pump and r=2 cell
        sb.Flow.Solver.DuctMask[midCell] = 0;
        float sampleBlocked = pumpComp.SampleLocalIntakeDensity(sb.Flow.Solver);
        Check.Equal(true, sampleBlocked < 1.0f, $"Pump does NOT sample r=2 cell through blocking wall (got {sampleBlocked:F2})");

        // Accelerator areas and non-stacking multiplier + instant drop on 0 fuel
        ThingDef accDef = MakeHeadlessThingDef("TM_ParacyteAccelerator", typeof(Building), 2, 2);
        var accRefuel = new CompRefuelable { props = new CompProperties_Refuelable { fuelConsumptionRate = 4.0f, fuelCapacity = 20.0f } };
        var accComp = new CompParacyteAccelerator { props = new CompProperties_ParacyteAccelerator { halfExtent = 5, growthMultiplier = 2.0f } };
        SpawnSandboxBuilding(sb, accDef, new IntVec3(10, 0, 10), [accRefuel, accComp]);
        Check.Equal(12, accComp.EffectRect.Width, "Industrial accelerator width is exact 12");
        Check.Equal(12, accComp.EffectRect.Height, "Industrial accelerator height is exact 12");

        ThingDef medDef = MakeHeadlessThingDef("TM_ParacyteAccelerator_Medieval", typeof(Building), 2, 2);
        var medRefuel = new CompRefuelable { props = new CompProperties_Refuelable { fuelConsumptionRate = 2.5f, fuelCapacity = 15.0f } };
        var medComp = new CompParacyteAccelerator { props = new CompProperties_ParacyteAccelerator { halfExtent = 4, growthMultiplier = 1.6f } };
        SpawnSandboxBuilding(sb, medDef, new IntVec3(10, 0, 10), [medRefuel, medComp]);
        Check.Equal(10, medComp.EffectRect.Width, "Medieval accelerator width is exact 10");

        ThingDef neoDef = MakeHeadlessThingDef("TM_ParacyteAccelerator_Neolithic", typeof(Building), 2, 2);
        var neoRefuel = new CompRefuelable { props = new CompProperties_Refuelable { fuelConsumptionRate = 1.5f, fuelCapacity = 10.0f } };
        var neoComp = new CompParacyteAccelerator { props = new CompProperties_ParacyteAccelerator { halfExtent = 3, growthMultiplier = 1.35f } };
        SpawnSandboxBuilding(sb, neoDef, new IntVec3(10, 0, 10), [neoRefuel, neoComp]);
        Check.Equal(8, neoComp.EffectRect.Width, "Neolithic accelerator width is exact 8");

        ParacyteAcceleratorRegistry.Register(sb.Map, accComp);
        ParacyteAcceleratorRegistry.Register(sb.Map, medComp);
        ParacyteAcceleratorRegistry.Register(sb.Map, neoComp);

        // Unfueled -> inactive (1x)
        Check.Equal(false, ParacyteAcceleratorRegistry.IsCellBoosted(sb.Map, new IntVec3(12, 0, 12), out float m0), "Unfueled accelerators do not boost");
        Check.Equal(1.0f, m0, "Unfueled multiplier stays 1.0x");

        // Fueled overlapping -> non-stacking best (2.0x, NOT 2.0 * 1.6 * 1.35!)
        accRefuel.Refuel(4f);
        medRefuel.Refuel(4f);
        neoRefuel.Refuel(4f);
        Check.Equal(true, ParacyteAcceleratorRegistry.IsCellBoosted(sb.Map, new IntVec3(5, 0, 5), out float mIn), "Edge cell inside 12x12 boosted");
        Check.Equal(2.0f, mIn, "Overlapping accelerators pick best 2.0x without stacking");
        Check.Equal(false, ParacyteAcceleratorRegistry.IsCellBoosted(sb.Map, new IntVec3(4, 0, 5), out _), "Cell just outside 12x12 is NOT boosted");

        // Empty industrial -> cleanly falls back to Medieval 1.6x
        accRefuel.ConsumeFuel(4f);
        Check.Equal(true, ParacyteAcceleratorRegistry.IsCellBoosted(sb.Map, new IntVec3(12, 0, 12), out float mMed), "Falls back to Medieval 1.6x when industrial runs out");
        Check.Equal(1.6f, mMed, "Fallback multiplier is exact 1.6x");

        // Plant.GrowthRate postfix applies ONLY to TM_Plant_Paracyte
        var plantDef = MakeHeadlessThingDef("TM_Plant_Paracyte", typeof(Plant), 1, 1);
        var plant = (Plant)RuntimeHelpers.GetUninitializedObject(typeof(Plant));
        plant.def = plantDef;
        plant.SetPositionDirect(new IntVec3(12, 0, 12));
        Set(plant, "mapIndexOrState", (sbyte)0);
        float rate = 0.5f;
        ParacyteAccelerator_PlantGrowthRate_Patch.Postfix(plant, ref rate);
        Check.Equal(true, Mathf.Abs(rate - 0.8f) < 0.001f, $"Plant.GrowthRate postfix scales Paracyte by 1.6x (got {rate:F3})");

        var otherPlant = (Plant)RuntimeHelpers.GetUninitializedObject(typeof(Plant));
        otherPlant.def = MakeHeadlessThingDef("Plant_Rice", typeof(Plant), 1, 1);
        otherPlant.SetPositionDirect(new IntVec3(12, 0, 12));
        Set(otherPlant, "mapIndexOrState", (sbyte)0);
        float riceRate = 0.5f;
        ParacyteAccelerator_PlantGrowthRate_Patch.Postfix(otherPlant, ref riceRate);
        Check.Equal(0.5f, riceRate, "Non-Paracyte plant is untouched");

        ParacyteAcceleratorRegistry.Unregister(sb.Map, accComp);
        ParacyteAcceleratorRegistry.Unregister(sb.Map, medComp);
        ParacyteAcceleratorRegistry.Unregister(sb.Map, neoComp);
    }
}
