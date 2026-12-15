using System.Reflection;
using System.Runtime.CompilerServices;
using AbilityUser;
using RimWorld;
using RimWorld.Planet;
using TorannMagic;
using TorannMagic.AutoCast;
using TorannMagic.ClassProgression;
using TorannMagic.TMDefs;
using UnityEngine;
using Verse;
using Verse.AI;
using static RWoM.RegressionTests.GrimoireProgressionTests;

namespace RWoM.RegressionTests;

internal static class PreReleaseUserBugfixBatchTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("PreReleaseBugfix.ExtinguishAutocastRequiresRealFireAndMigratesLegacyOnSelf", ExtinguishAutocastRequiresRealFireAndMigratesLegacyOnSelf);
        yield return new("PreReleaseBugfix.FertileRainAndFactionSelfRelationEmitZeroErrors", FertileRainAndFactionSelfRelationEmitZeroErrors);
        yield return new("PreReleaseBugfix.WarmFrontAndSovereignSkyColdTileTemperatureCacheNoStackOverflow", WarmFrontAndSovereignSkyColdTileTemperatureCacheNoStackOverflow);
        yield return new("PreReleaseBugfix.TroubadourWarriorMageStaminaLockPitchPerfectUnlockAndMagesBalladManaRestore", TroubadourWarriorMageStaminaLockPitchPerfectUnlockAndMagesBalladManaRestore);
        yield return new("PreReleaseBugfix.SpiritThreeSpiritsAspectAbilitiesAndGotoWanderAdmission", SpiritThreeSpiritsAspectAbilitiesAndGotoWanderAdmission);
        yield return new("PreReleaseBugfix.KureArchitectAndMinerSpawnAbilitiesUnderThickRockWithoutIntegrations", KureArchitectAndMinerSpawnAbilitiesUnderThickRockWithoutIntegrations);
        yield return new("PreReleaseBugfix.FireclawNeverHitsOrSplashesCasterCell", FireclawNeverHitsOrSplashesCasterCell);
    }

    private static T Blank<T>() => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    private static ThingDef BlankThingDef(string defName, Type? thingClass = null, ThingCategory category = ThingCategory.Item)
    {
        var def = Blank<ThingDef>();
        def.defName = defName;
        def.label = defName;
        def.thingClass = thingClass ?? typeof(ThingWithComps);
        def.category = category;
        def.size = new IntVec2(1, 1);
        def.comps = [];
        def.statBases = [];
        return def;
    }

    private static ProjectileDef_Ability BlankProjectileDef(string defName, Type? thingClass = null, bool flyOverhead = true, float speed = 999f)
    {
        var def = Blank<ProjectileDef_Ability>();
        def.defName = defName;
        def.label = defName;
        def.thingClass = thingClass ?? typeof(Projectile_Ability);
        def.category = ThingCategory.Projectile;
        def.size = new IntVec2(1, 1);
        def.destroyable = true;
        def.comps = [];
        def.statBases = [];
        def.projectile = new ProjectileProperties { flyOverhead = flyOverhead, speed = speed };
        return def;
    }

    private static RimWorld.AbilityDef BlankVanillaAbilityDef(string defName)
    {
        var def = Blank<RimWorld.AbilityDef>();
        def.defName = defName;
        def.label = defName;
        def.abilityClass = typeof(RimWorld.Ability);
        def.comps = [];
        def.statBases = [];
        return def;
    }

    private static bool StubSkipGraphics() => false;

    private static void EnsureHeadlessProjectileInitialized()
    {
        using var mainThread = new MainThreadScope();
        var harmonyAsm = Assembly.Load("0Harmony");
        var harmonyType = harmonyAsm.GetType("HarmonyLib.Harmony")!;
        var harmonyMethodType = harmonyAsm.GetType("HarmonyLib.HarmonyMethod")!;
        string harmonyId = "rwom.test.headless-projectile-cctor." + Guid.NewGuid();
        var harmony = Activator.CreateInstance(harmonyType, harmonyId)!;
        var packs = LoadedModManager.RunningModsListForReading.ToArray();
        try
        {
            var patchMethod = harmonyType.GetMethod("Patch")!;
            var skip = Activator.CreateInstance(harmonyMethodType, typeof(PreReleaseUserBugfixBatchTests).GetMethod(nameof(StubSkipGraphics), BindingFlags.Static | BindingFlags.NonPublic)!);
            patchMethod.Invoke(harmony, [typeof(ShaderDatabase).GetMethod("LoadShader", [typeof(string)])!, skip, null, null, null]);
            patchMethod.Invoke(harmony, [typeof(ShaderUtility).GetMethod("SupportsMaskTex", [typeof(Shader)])!, skip, null, null, null]);
            patchMethod.Invoke(harmony, [typeof(ContentFinder<Texture2D>).GetMethod("Get", [typeof(string), typeof(bool)])!, skip, null, null, null]);
            patchMethod.Invoke(harmony, [typeof(SolidColorMaterials).GetMethod("NewSolidColorTexture", [typeof(Color)])!, skip, null, null, null]);
            patchMethod.Invoke(harmony, [typeof(SolidColorMaterials).GetMethod("SimpleSolidColorMaterial", [typeof(Color), typeof(bool)])!, skip, null, null, null]);
            foreach (var matFrom in typeof(MaterialPool).GetMethods().Where(m => m.Name == nameof(MaterialPool.MatFrom)))
                patchMethod.Invoke(harmony, [matFrom, skip, null, null, null]);

            LoadedModManager.RunningModsListForReading.Clear();
            RuntimeHelpers.RunClassConstructor(typeof(ShaderDatabase).TypeHandle);
            RuntimeHelpers.RunClassConstructor(typeof(BaseContent).TypeHandle);
            RuntimeHelpers.RunClassConstructor(typeof(Projectile).TypeHandle);
        }
        finally
        {
            LoadedModManager.RunningModsListForReading.Clear();
            LoadedModManager.RunningModsListForReading.AddRange(packs);
            harmonyType.GetMethod("UnpatchAll", [typeof(string)])!.Invoke(harmony, [harmonyId]);
        }
    }

    private static TNeed AttachNeed<TNeed>(Pawn pawn, NeedDef? existingDef, string defName) where TNeed : Need
    {
        var needDef = existingDef ?? new NeedDef { defName = defName, needClass = typeof(TNeed) };
        pawn.needs ??= new Pawn_NeedsTracker(pawn);
        var need = (TNeed)Activator.CreateInstance(typeof(TNeed), pawn)!;
        need.def = needDef;
        var needsListField = typeof(Pawn_NeedsTracker).GetField("needs", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var needsList = (List<Need>)(needsListField.GetValue(pawn.needs) ?? new List<Need>());
        needsList.RemoveAll(n => n.def == needDef || n is TNeed);
        needsList.Add(need);
        needsListField.SetValue(pawn.needs, needsList);
        return need;
    }

    private sealed class MainThreadScope : IDisposable
    {
        private readonly FieldInfo field = typeof(UnityData).GetField("mainThreadId", BindingFlags.Static | BindingFlags.NonPublic)!;
        private readonly object? previous;
        public MainThreadScope()
        {
            previous = field.GetValue(null);
            field.SetValue(null, Environment.CurrentManagedThreadId);
        }
        public void Dispose() => field.SetValue(null, previous);
    }

    private static bool StubLongLatOf(ref Vector2 __result)
    {
        __result = new Vector2(10f, 30f);
        return false;
    }

    private static bool StubDistanceFromEquator(ref float __result)
    {
        __result = 0.33f;
        return false;
    }

    private static bool StubCheckForStateChange(Pawn_HealthTracker __instance)
    {
        __instance.hediffSet.hediffs.RemoveAll(h => h.ShouldRemove);
        return false;
    }

    private static bool StubZeroDrawPos(ref Vector3 __result)
    {
        __result = Vector3.zero;
        return false;
    }

    private static bool StubSkipMessage() => false;

    private static void ExtinguishAutocastRequiresRealFireAndMigratesLegacyOnSelf(RuntimeFixture f)
    {
        LoadBaseDefinitions(f);
        using var mainThread = new MainThreadScope();
        var oldGame = Current.Game;
        var oldFire = RimWorld.ThingDefOf.Fire;
        try
        {
            var fireDef = DefDatabase<ThingDef>.GetNamedSilentFail("Fire");
            if (fireDef == null)
            {
                fireDef = BlankThingDef("Fire", typeof(RimWorld.Fire), ThingCategory.Attachment);
                fireDef.tickerType = TickerType.Normal;
                DefDatabase<ThingDef>.Add(fireDef);
            }
            fireDef.thingClass ??= typeof(RimWorld.Fire);
            fireDef.comps ??= [];
            RimWorld.ThingDefOf.Fire = fireDef;

            var extinguishDef = DefDatabase<TMAbilityDef>.GetNamedSilentFail("TM_Extinguish") ?? f.AddAbility("TM_Extinguish");
            extinguishDef.manaCost = 0.07f;
            extinguishDef.MainVerb ??= new VerbProperties_Ability();
            extinguishDef.MainVerb.verbClass = typeof(Verb_SB);
            extinguishDef.MainVerb.range = 35f;
            extinguishDef.MainVerb.requireLineOfSight = false;
            extinguishDef.MainVerb.requiresLineOfSight = false;
            extinguishDef.MainVerb.isViolent = false;
            extinguishDef.MainVerb.targetParams = new TargetingParameters
            {
                canTargetLocations = true,
                canTargetPawns = true,
                canTargetBuildings = true,
                canTargetSelf = true
            };

            var cacheField = typeof(TM_AutocastDefaults).GetField("cache", BindingFlags.Static | BindingFlags.NonPublic)!;
            ((System.Collections.IDictionary)cacheField.GetValue(null)!).Clear();

            var stockAc = TM_AutocastDefaults.For(extinguishDef, false);
            Check.Equal(AutocastType.OnCell, stockAc.type, "Extinguish default autocast type is OnCell");
            Check.Equal("LocalTargetInfo", stockAc.targetType, "Extinguish default targetType accepts cell/fire targets");
            Check.Equal(false, stockAc.AIUsable, "Extinguish stays player utility (AIUsable=false)");
            Check.Equal(true, stockAc.drafted && stockAc.undrafted, "Extinguish toggle works drafted and undrafted");

            // Legacy OnSelf saved config must migrate cleanly in SpellSanitizer.
            var legacyPower = new MagicPower(new List<AbilityUser.AbilityDef> { extinguishDef })
            {
                learned = true,
                autocast = true,
                autocasting = new TM_Autocast
                {
                    type = AutocastType.OnSelf,
                    magicUser = true,
                    mightUser = false,
                    drafted = true,
                    undrafted = true,
                    targetType = "Pawn",
                    minRange = 0f,
                    maxRange = 0f,
                    targetFriendly = false,
                    targetNeutral = true,
                    targetEnemy = false,
                    targetNoFaction = true,
                    includeSelf = false,
                    requiresLoS = true,
                    AIUsable = false,
                    hostileCasterOnly = false
                }
            };
            SpellSanitizer.Sanitize(legacyPower);
            Check.Equal(AutocastType.OnCell, legacyPower.autocasting.type, "Legacy stock OnSelf Extinguish config migrated to OnCell");
            Check.Equal("LocalTargetInfo", legacyPower.autocasting.targetType, "Legacy stock Extinguish targetType migrated to LocalTargetInfo");

            var game = Blank<Game>();
            game.Scenario = new Scenario();
            Set(game, "tickManager", new TickManager());
            Set(game, "uniqueIDsManager", new UniqueIDsManager());
            var map = Blank<Map>();
            map.info = new MapInfo { Size = new IntVec3(24, 1, 24) };
            Set(game, "maps", new List<Map> { map });
            Current.Game = game;

            map.cellIndices = new CellIndices(map);
            map.thingGrid = new ThingGrid(map);
            map.roofGrid = new RoofGrid(map);
            map.fogGrid = new FogGrid(map);
            map.edificeGrid = new EdificeGrid(map);
            map.coverGrid = new CoverGrid(map);
            map.listerThings = new ListerThings(ListerThingsUse.Global);
            map.mapPawns = new MapPawns(map);
            map.areaManager = new AreaManager(map);
            var home = new Area_Home(map.areaManager);
            map.areaManager.AllAreas.Add(home);

            var (caster, _, _) = PawnWithComps(true, false);
            Set(caster, "mapIndexOrState", (sbyte)0);
            Set(caster, "positionInt", new IntVec3(5, 0, 5));
            map.thingGrid.Register(caster);
            ((IList<Pawn>)map.mapPawns.AllPawnsSpawned).Add(caster);

            var copyForOwner = typeof(TM_Autocast).GetMethod("CopyForOwner", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var ac = (TM_Autocast)copyForOwner.Invoke(stockAc, null)!;
            ac.requiresLoS = false;

            // 1. No fire anywhere -> must NOT target self or any cell!
            var noFireTarget = TM_Calc.GetAutocastTarget(caster, ac, LocalTargetInfo.Invalid, extinguishDef, null);
            Check.Equal(false, noFireTarget.IsValid, "Extinguish autocast returns Invalid when no fire exists");
            Check.Equal(false, TM_AutocastCombat.UsefulTarget(caster, extinguishDef, caster), "UsefulTarget rejects self when no fire is near");

            var forcedSelfAc = (TM_Autocast)copyForOwner.Invoke(ac, null)!;
            forcedSelfAc.type = AutocastType.OnSelf;
            Check.Equal(false, TM_Calc.GetAutocastTarget(caster, forcedSelfAc, caster, extinguishDef, null).IsValid,
                "Even customized OnSelf Extinguish refuses to spam foam when no fire is near caster");

            // 2. Spawn an actual Fire inside Home area -> autocast targets that fire's cell!
            IntVec3 fireCell = new IntVec3(12, 0, 5);
            var homeInnerGrid = (BoolGrid)typeof(Area).GetField("innerGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(home)!;
            homeInnerGrid[fireCell] = true;
            var fire = new RimWorld.Fire { def = fireDef, fireSize = 0.8f };
            Set(fire, "mapIndexOrState", (sbyte)0);
            Set(fire, "positionInt", fireCell);
            map.thingGrid.Register(fire);
            map.listerThings.Add(fire);

            var foundFire = TM_Calc.GetAutocastTarget(caster, ac, LocalTargetInfo.Invalid, extinguishDef, null);
            Check.Equal(true, foundFire.IsValid, "Extinguish autocast finds active fire in Home area");
            Check.Equal(fireCell, foundFire.Cell, "Extinguish autocast aims at the fire cell, not caster's feet");
            Check.Equal(true, ac.ValidType(ac.GetTargetType, foundFire), "OnCell ValidType accepts resolved fire cell");
            Check.Equal(true, TM_AutocastCombat.UsefulTarget(caster, extinguishDef, foundFire), "UsefulTarget accepts cell containing active fire");
        }
        finally
        {
            RimWorld.ThingDefOf.Fire = oldFire;
            Current.Game = oldGame;
        }
    }

    private static void FertileRainAndFactionSelfRelationEmitZeroErrors(RuntimeFixture f)
    {
        LoadBaseDefinitions(f);
        using var mainThread = new MainThreadScope();
        var oldGame = Current.Game;
        try
        {
            var game = Blank<Game>();
            game.Scenario = new Scenario();
            Set(game, "tickManager", new TickManager());
            Set(game, "uniqueIDsManager", new UniqueIDsManager());
            var world = Blank<World>();
            var facMgr = new FactionManager();
            world.factionManager = facMgr;
            Set(game, "worldInt", world);
            var map = Blank<Map>();
            map.info = new MapInfo { Size = new IntVec3(16, 1, 16) };
            Set(game, "maps", new List<Map> { map });
            Current.Game = game;

            map.cellIndices = new CellIndices(map);
            map.thingGrid = new ThingGrid(map);
            map.mapPawns = new MapPawns(map);

            var playerFactionDef = new FactionDef { defName = "PlayerColony", isPlayer = true, label = "Player Colony" };
            var playerFaction = new Faction { def = playerFactionDef, Name = "PlayerColony", loadID = 1 };
            Set(facMgr, "allFactions", new List<Faction> { playerFaction });
            Set(facMgr, "ofPlayer", playerFaction);

            var (caster, _, _) = PawnWithComps(true, false);
            AttachNeed<Need_Mana>(caster, null, "TM_Mana");
            Set(caster, "factionInt", playerFaction);
            caster.mindState = new Pawn_MindState(caster);
            Set(caster, "mapIndexOrState", (sbyte)0);
            Set(caster, "positionInt", new IntVec3(6, 0, 6));
            map.thingGrid.Register(caster);
            ((IList<Pawn>)map.mapPawns.AllPawnsSpawned).Add(caster);

            string integrationsPath = Environment.GetEnvironmentVariable("RWOM_INTEGRATIONS_ASSEMBLY")!;
            Check.Equal(true, !string.IsNullOrEmpty(integrationsPath) && File.Exists(integrationsPath), "Integrations DLL available");
            var ecoType = Assembly.LoadFrom(integrationsPath).GetType("TorannMagic.Integrations.EcosystemIntegrations", true)!;
            var safeIsHostile = ecoType.GetMethod("SafeIsHostile", BindingFlags.Static | BindingFlags.NonPublic)!;
            var onRainApplied = ecoType.GetMethod("OnWaterOrRainMagicApplied", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;

            bool hostile = (bool)safeIsHostile.Invoke(null, [caster, playerFaction])!;
            Check.Equal(false, hostile, "Player pawn is not hostile to own PlayerColony faction");
            onRainApplied.Invoke(null, [map, caster, caster.Position, 8f]);

            var occupierPatch = typeof(TMAbilityDef).Assembly.GetType("TorannMagic.Factions.AcademyOccupierRelations", true)!;
            var prefix = occupierPatch.GetMethod("Prefix", BindingFlags.Static | BindingFlags.NonPublic)!;
            object?[] prefixArgs = [playerFaction, playerFaction, false];
            prefix.Invoke(null, prefixArgs);
            Check.Equal(false, (bool)prefixArgs[2]!, "AcademyOccupierRelations ignores self-faction comparison without calling RelationWith");

            RuntimeLog.AssertClean();
        }
        finally
        {
            Current.Game = oldGame;
        }
    }

    private static void WarmFrontAndSovereignSkyColdTileTemperatureCacheNoStackOverflow(RuntimeFixture f)
    {
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(PlanetLayerDefOf));
        var oldGame = Current.Game;
        var oldSurface = PlanetLayerDefOf.Surface;
        var harmonyAsm = Assembly.Load("0Harmony");
        var harmonyType = harmonyAsm.GetType("HarmonyLib.Harmony")!;
        var harmonyMethodType = harmonyAsm.GetType("HarmonyLib.HarmonyMethod")!;
        string harmonyId = "rwom.test.weather-sanctuary-coldcache." + Guid.NewGuid();
        var harmony = Activator.CreateInstance(harmonyType, harmonyId)!;
        try
        {
            var patchMethod = harmonyType.GetMethod("Patch")!;
            patchMethod.Invoke(harmony, [
                typeof(WorldGrid).GetMethod("LongLatOf", [typeof(PlanetTile)])!,
                Activator.CreateInstance(harmonyMethodType, typeof(PreReleaseUserBugfixBatchTests).GetMethod(nameof(StubLongLatOf), BindingFlags.Static | BindingFlags.NonPublic)!),
                null, null, null
            ]);
            patchMethod.Invoke(harmony, [
                typeof(WorldGrid).GetMethod("DistanceFromEquatorNormalized", [typeof(PlanetTile)])!,
                Activator.CreateInstance(harmonyMethodType, typeof(PreReleaseUserBugfixBatchTests).GetMethod(nameof(StubDistanceFromEquator), BindingFlags.Static | BindingFlags.NonPublic)!),
                null, null, null
            ]);

            var game = Blank<Game>();
            game.Scenario = new Scenario();
            var tickMgr = new TickManager();
            Set(tickMgr, "ticksGameInt", 5000);
            tickMgr.gameStartAbsTick = 100000;
            Set(game, "tickManager", tickMgr);
            Set(game, "uniqueIDsManager", new UniqueIDsManager());

            var world = Blank<World>();
            world.info = new WorldInfo { seedString = "weather-sanctuary-recursion" };
            world.components = new List<WorldComponent>();

            var grid = Blank<WorldGrid>();
            var layerDef = new PlanetLayerDef { defName = "Surface", label = "surface" };
            PlanetLayerDefOf.Surface = layerDef;
            var layer = Blank<SurfaceLayer>();
            Set(layer, "def", layerDef);
            Set(layer, "layerId", 0);
            using var neighborOffsets = new Unity.Collections.NativeArray<int>(1, Unity.Collections.Allocator.Persistent);
            Set(layer, "tileIDToNeighbors_offsets", neighborOffsets);
            var tile0 = new SurfaceTile(new PlanetTile(0, 0))
            {
                temperature = 15f,
                PrimaryBiome = new BiomeDef { defName = "TemperateForest", label = "temperate forest" }
            };
            Set(layer, "tiles", new List<Tile> { tile0 });
            Set(grid, "planetLayers", new Dictionary<int, PlanetLayer> { { 0, layer } });
            Set(grid, "surface", layer);
            world.grid = grid;

            Set(game, "worldInt", world);
            Current.Game = game;

            world.gameConditionManager = new GameConditionManager(world);
            var tileTemps = new TileTemperaturesComp(world);
            world.tileTemperatures = tileTemps;
            world.components.Add(tileTemps);

            var map = Blank<Map>();
            map.uniqueID = 42;
            var mapParent = Blank<MapParent>();
            mapParent.Tile = new PlanetTile(0, 0);
            map.info = new MapInfo { Size = new IntVec3(16, 1, 16), parent = mapParent };
            map.generatorDef = new MapGeneratorDef { defName = "Encounter" };
            map.cellIndices = new CellIndices(map);
            map.events = new MapEvents(map);
            map.gameConditionManager = new GameConditionManager(map);
            map.mapTemperature = new MapTemperature(map);
            Set(game, "maps", new List<Map> { map });

            var warmDef = new GameConditionDef { defName = "TM_WeatherWarmCondition", conditionClass = typeof(GameCondition_WeatherFront) };
            var sanctDef = new GameConditionDef { defName = "TM_WeatherSanctuaryCondition", conditionClass = typeof(GameCondition_WeatherSanctuary) };

            var warmCond = (GameCondition_WeatherFront)GameConditionMaker.MakeCondition(warmDef, 30000);
            warmCond.powerRank = 2; // +12 C (step 2 = 4*(2+1) = 12, or default step = powerRank+1 = 3 -> +16 C)
            map.gameConditionManager.RegisterCondition(warmCond);

            var sanctCond = (GameCondition_WeatherSanctuary)GameConditionMaker.MakeCondition(sanctDef, 30000);
            sanctCond.powerRank = 1; // maxStabilize = 9 C
            map.gameConditionManager.RegisterCondition(sanctCond);

            // Cold-cache call into MapTemperature.SeasonalTemp & TileTemperaturesComp.GetOutdoorTemp
            // previously caused infinite CachedTileTemperatureData..ctor -> CheckCache -> AggregateTemperatureOffset -> SeasonalTemp recursion!
            float seasonal = map.mapTemperature.SeasonalTemp;
            float outdoor = world.tileTemperatures.GetOutdoorTemp(map.Tile);
            float warmOffset = warmCond.TemperatureOffset();
            float sanctOffset = sanctCond.TemperatureOffset();
            var aggMethod = typeof(GameConditionManager).GetMethod("AggregateTemperatureOffset", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
            float totalOffset = (float)aggMethod.Invoke(map.gameConditionManager, null)!;

            Check.Equal(true, warmOffset > 0f, $"Warm Front contributes positive temperature offset ({warmOffset})");
            float expectedSanctuary = Mathf.Clamp(21f - (seasonal + warmOffset), -9f, 9f);
            Check.Equal(true, Mathf.Abs(expectedSanctuary - sanctOffset) < 0.05f,
                $"Sovereign Sky computes stabilized offset without recursion (expected {expectedSanctuary}, got {sanctOffset})");
            Check.Equal(true, Mathf.Abs((warmOffset + sanctOffset) - totalOffset) < 0.05f,
                "AggregateTemperatureOffset sums Warm Front and Sovereign Sky cleanly");
            Check.Equal(true, !float.IsNaN(outdoor) && !float.IsInfinity(outdoor), "Cold-cache OutdoorTemp resolves cleanly");
        }
        finally
        {
            harmonyType.GetMethod("UnpatchAll", [typeof(string)])!.Invoke(harmony, [harmonyId]);
            PlanetLayerDefOf.Surface = oldSurface;
            Current.Game = oldGame;
        }
    }

    private static void TroubadourWarriorMageStaminaLockPitchPerfectUnlockAndMagesBalladManaRestore(RuntimeFixture f)
    {
        LoadBaseDefinitions(f);
        var savedCustomClasses = DefDatabase<TM_CustomClassDef>.AllDefsListForReading.ToList();
        var savedUtilityCustomClasses = TM_ClassUtility.CustomClasses.ToList();
        var savedCustomPowers = DefDatabase<TM_CustomPowerDef>.AllDefsListForReading.ToList();
        var savedTraits = DefDatabase<TraitDef>.AllDefsListForReading.ToList();
        var savedHediffs = DefDatabase<HediffDef>.AllDefsListForReading.ToList();
        var savedDisciplines = DefDatabase<ClassDisciplineDef>.AllDefsListForReading.ToList();
        var savedCapacities = DefDatabase<PawnCapacityDef>.AllDefsListForReading.ToList();
        var oldPsychic = StatDefOf.PsychicSensitivity;
        var oldGame = Current.Game;
        bool oldProgressionEnabled = ClassProgressionFeature.Enabled;
        var harmonyAsm = Assembly.Load("0Harmony");
        var harmonyType = harmonyAsm.GetType("HarmonyLib.Harmony")!;
        var harmonyMethodType = harmonyAsm.GetType("HarmonyLib.HarmonyMethod")!;
        string harmonyId = "rwom.test.troubadour-health." + Guid.NewGuid();
        var harmony = Activator.CreateInstance(harmonyType, harmonyId)!;
        try
        {
            var patchMethod = harmonyType.GetMethod("Patch")!;
            patchMethod.Invoke(harmony, [
                typeof(Pawn_HealthTracker).GetMethod("CheckForStateChange")!,
                Activator.CreateInstance(harmonyMethodType, typeof(PreReleaseUserBugfixBatchTests).GetMethod(nameof(StubCheckForStateChange), BindingFlags.Static | BindingFlags.NonPublic)!),
                null, null, null
            ]);
            patchMethod.Invoke(harmony, [
                typeof(Messages).GetMethod("Message", [typeof(string), typeof(LookTargets), typeof(MessageTypeDef), typeof(bool)])!,
                Activator.CreateInstance(harmonyMethodType, typeof(PreReleaseUserBugfixBatchTests).GetMethod(nameof(StubSkipMessage), BindingFlags.Static | BindingFlags.NonPublic)!),
                null, null, null
            ]);
            var game = Blank<Game>();
            game.Scenario = new Scenario();
            Set(game, "tickManager", new TickManager());
            Set(game, "uniqueIDsManager", new UniqueIDsManager());
            Set(game, "maps", new List<Map>());
            Current.Game = game;
            ClassProgressionFeature.Enabled = true;
            RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(PawnCapacityDefOf));
            if (DefDatabase<PawnCapacityDef>.DefCount == 0)
                DefDatabase<PawnCapacityDef>.Add(PawnCapacityDefOf.Moving ?? new PawnCapacityDef { defName = "Moving" });
            StatDefOf.PsychicSensitivity = new StatDef { defName = "TroubadourPsychicSensitivity", defaultBaseValue = 1f, workerClass = typeof(StatWorker) };
            foreach (string suffix in new[] { "maxEnergy", "energyRegen", "coolDown", "xpGain", "energyCost", "dmgResistance", "dmgBonus", "arcalleumCooldown", "arcaneSpectre", "phantomShift" })
            {
                if (DefDatabase<HediffDef>.GetNamedSilentFail("TM_HediffEnchantment_" + suffix) == null)
                    DefDatabase<HediffDef>.Add(new HediffDef { defName = "TM_HediffEnchantment_" + suffix, hediffClass = typeof(Hediff), initialSeverity = .5f });
            }
            var troubadourTrait = new TraitDef
            {
                defName = "TM_Troubadour",
                degreeDatas = [new TraitDegreeData { label = "Troubadour", degree = 4 }],
                modExtensions = [new DefModExtension_TraitEnchantments { maxSP = -20.0f }]
            };
            DefDatabase<TraitDef>.Clear();
            foreach (var existingTrait in savedTraits.Where(t => t.defName != "TM_Troubadour"))
                DefDatabase<TraitDef>.Add(existingTrait);
            DefDatabase<TraitDef>.Add(troubadourTrait);

            var pitchPerfectHd = new HediffDef
            {
                defName = "TM_PitchPerfectHD",
                label = "Pitch Perfect",
                hediffClass = typeof(HediffWithComps),
                initialSeverity = 10f,
                maxSeverity = 20f
            };
            if (DefDatabase<HediffDef>.GetNamedSilentFail("TM_PitchPerfectHD") != null)
            {
                var remainingHediffs = DefDatabase<HediffDef>.AllDefsListForReading.Where(h => h.defName != "TM_PitchPerfectHD").ToList();
                DefDatabase<HediffDef>.Clear();
                foreach (var h in remainingHediffs) DefDatabase<HediffDef>.Add(h);
            }
            DefDatabase<HediffDef>.Add(pitchPerfectHd);

            // Real Kure pattern: invisible BaseMightAbility TM_PitchPerfectHediff links abilityHediff -> upkeepEnergyCost = -20.0f.
            var pitchPerfectHediffAb = DefDatabase<TMAbilityDef>.GetNamedSilentFail("TM_PitchPerfectHediff") ?? f.AddAbility("TM_PitchPerfectHediff");
            pitchPerfectHediffAb.abilityClass = typeof(MightAbility);
            pitchPerfectHediffAb.upkeepEnergyCost = -20.0f;
            pitchPerfectHediffAb.abilityHediff = pitchPerfectHd;
            DefDatabase<TM_CustomPowerDef>.Add(new TM_CustomPowerDef
            {
                defName = "TM_TestCustomPower_PitchPerfectHediff",
                customPower = new TM_CustomPower
                {
                    forFighter = true,
                    abilityDefs = [pitchPerfectHediffAb],
                    skills = [new TM_CustomSkill { label = null, description = null, levelMax = 3, costToLevel = 1 }]
                }
            });

            var pitchPerfectAb = DefDatabase<TMAbilityDef>.GetNamedSilentFail("TM_PitchPerfect") ?? f.AddAbility("TM_PitchPerfect");
            pitchPerfectAb.abilityClass = typeof(MagicAbility);
            pitchPerfectAb.manaCost = 0.25f;
            pitchPerfectAb.MainVerb ??= new VerbProperties_Ability();
            pitchPerfectAb.MainVerb.verbClass = typeof(Verb_SniperShot);
            pitchPerfectAb.MainVerb.AbilityTargetCategory = AbilityTargetCategory.TargetThing;
            pitchPerfectAb.MainVerb.hediffsToApply = [new ApplyHediffs { hediffDef = pitchPerfectHd, applyChance = 1f, severity = 10f }];

            var magesBalladAb = DefDatabase<TMAbilityDef>.GetNamedSilentFail("TM_MagesBallad") ?? f.AddAbility("TM_MagesBallad");
            magesBalladAb.abilityClass = typeof(MightAbility);
            magesBalladAb.staminaCost = 1.0f;

            var customCls = new TM_CustomClass
            {
                classTrait = troubadourTrait,
                traitDegree = 4,
                isMage = true,
                isFighter = true,
                maxMageLevel = 50,
                maxFighterLevel = 50,
                classMageAbilities = [pitchPerfectAb],
                classFighterAbilities = [magesBalladAb]
            };
            var customHolder = new TM_CustomClassDef
            {
                defName = "TM_TestCustomTroubadourHolder",
                customClasses = [customCls]
            };
            DefDatabase<TM_CustomClassDef>.Add(customHolder);
            TM_ClassUtility.CustomClasses.Add(customCls);
            typeof(CustomClassProgression).GetMethod("InvalidateCache", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, null);

            var (troubadour, tMagic, tMight) = PawnWithComps(true, true);
            troubadour.apparel = new Pawn_ApparelTracker(troubadour);
            troubadour.equipment = new Pawn_EquipmentTracker(troubadour);
            troubadour.ageTracker = new Pawn_AgeTracker(troubadour);
            troubadour.def.race.lifeStageAges = [new LifeStageAge { minAge = 0, def = new LifeStageDef { defName = "TroubadourAdult", developmentalStage = DevelopmentalStage.Adult } }];
            troubadour.def.race.body = new BodyDef { defName = "TroubadourBody", corePart = new BodyPartRecord { def = new BodyPartDef { defName = "TroubadourCore", hitPoints = 40 } } };
            troubadour.def.race.body.ResolveReferences();
            Set(troubadour.ageTracker, "ageBiologicalTicksInt", 72000000L);
            var staminaNeed = AttachNeed<Need_Stamina>(troubadour, null, "TM_Stamina");
            AttachNeed<Need_Mana>(troubadour, null, "TM_Mana");

            var prog = new CompClassProgression { parent = troubadour };
            troubadour.AllComps.Add(prog);
            Check.Equal(true, prog.BeginNewProgression(Vocation.Mage | Vocation.Warrior), "Enroll WarriorMage vocation");
            string profileId = CustomClassProgression.ProfileIdFor(troubadourTrait)!;
            Check.Equal(true, prog.State.TryAddFoundation(profileId, DisciplineDomain.WarriorMage), "Add dual custom Troubadour discipline");

            // Ensure pawn does NOT hold legacy TM_Troubadour trait natively (Progression 2.0 replaces it with TM_VocationWarriorMage).
            troubadour.story.traits.allTraits.RemoveAll(t => t.def == troubadourTrait);
            tMight.maxSP = 1f;
            Set(staminaNeed, "curLevelInt", 0.8f);

            EnsureHeadlessProjectileInitialized();
            var resolveSkills = typeof(CompAbilityUserMight).GetMethod("ResolveSustainedSkills", BindingFlags.Instance | BindingFlags.NonPublic)!;
            resolveSkills.Invoke(tMight, [true]);

            Check.Equal(0f, tMight.maxSP, "Troubadour WarriorMage custom discipline applies -20 maxSP lock outside Pitch Perfect");
            Check.Equal(0f, tMight.Stamina.CurLevel, "Stamina CurLevel immediately clamps to 0 when maxSP is 0");

            // Verify Verb_SniperShot (Mpdef == null, weapon arrow ThingDef) applies TM_PitchPerfectHD to caster on enemy impact.
            var (enemy, _, _) = PawnWithComps(false, false);
            var arrowDef = BlankThingDef("Arrow_Short_Test", typeof(Projectile_Ability), ThingCategory.Projectile);
            arrowDef.projectile = new ProjectileProperties { flyOverhead = false, speed = 50f };
            var shot = new Projectile_Ability
            {
                def = arrowDef,
                localAbilityDef = pitchPerfectAb,
                localApplyHediffs = pitchPerfectAb.MainVerb.hediffsToApply,
                usedTarget = enemy,
                intendedTarget = enemy
            };
            Set(shot, "launcher", troubadour);
            Check.Equal<ProjectileDef_Ability?>(null, shot.Mpdef, "Verb_SniperShot reuses weapon round ThingDef (Mpdef == null)");

            var applyImpact = typeof(TMAbilityDef).Assembly.GetType("TorannMagic.Compatibility.AbilityProjectileTargeting", true)!
                .GetMethod("ApplyImpactEffects", BindingFlags.Static | BindingFlags.Public)!;
            using (var lang = new FleshStatTests.LanguageScope(f.Repository))
            {
                LanguageDatabase.activeLanguage.keyedReplacements["AU_CastSuccess"] = new LoadedLanguage.KeyedReplacement { key = "AU_CastSuccess", value = "Success" };
                applyImpact.Invoke(null, [shot, troubadour, troubadour, null, pitchPerfectAb]);
            }
            Check.Equal(true, troubadour.health.hediffSet.HasHediff(pitchPerfectHd),
                "Verb_SniperShot stance buff TM_PitchPerfectHD applies to caster despite enemy intendedTarget");

            resolveSkills.Invoke(tMight, [true]);
            Check.Equal(true, tMight.maxSP > 0.6f, $"Active TM_PitchPerfectHD unlocks Troubadour maxSP (got {tMight.maxSP})");

            // Verify Projectile_MagesBallad (Projectile_TransferMana carrier without PayAtLaunch) restores ally mana!
            var (allyMage, allyMagic, _) = PawnWithComps(true, false);
            AttachNeed<Need_Mana>(allyMage, null, "TM_Mana");
            allyMagic.maxMP = 1f;
            allyMagic.Mana.CurLevel = 0.20f;
            var balladProjDef = BlankProjectileDef("Projectile_MagesBallad", typeof(Projectile_TransferMana), flyOverhead: true, speed: 40f);
            var balladProj = new Projectile_TransferMana { def = balladProjDef, localAbilityDef = magesBalladAb };
            Set(balladProj, "launcher", troubadour);
            typeof(Projectile_TransferMana).GetMethod("Impact", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(balladProj, [allyMage, false]);
            Check.Equal(true, allyMagic.Mana.CurLevel > 0.35f,
                $"Projectile_MagesBallad restores ally mana from 0.20 (got {allyMagic.Mana.CurLevel})");

            // Stock unpaid TM_TransferMana projectile must STILL restore 0f mana.
            float beforeUnpaid = allyMagic.Mana.CurLevel;
            var stockTransferDef = BlankProjectileDef("Projectile_TransferMana", typeof(Projectile_TransferMana));
            var unpaidStock = new Projectile_TransferMana { def = stockTransferDef };
            Set(unpaidStock, "launcher", troubadour);
            typeof(Projectile_TransferMana).GetMethod("Impact", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(unpaidStock, [allyMage, false]);
            Check.Equal(true, Mathf.Abs(allyMagic.Mana.CurLevel - beforeUnpaid) < 0.0001f,
                "Stock unpaid Projectile_TransferMana remains strictly gated by manaPaid");
        }
        finally
        {
            harmonyType.GetMethod("UnpatchAll", [typeof(string)])!.Invoke(harmony, [harmonyId]);
            Current.Game = oldGame;
            ClassProgressionFeature.Enabled = oldProgressionEnabled;
            StatDefOf.PsychicSensitivity = oldPsychic;
            DefDatabase<TM_CustomClassDef>.Clear();
            foreach (var d in savedCustomClasses) DefDatabase<TM_CustomClassDef>.Add(d);
            TM_ClassUtility.CustomClasses.Clear();
            TM_ClassUtility.CustomClasses.AddRange(savedUtilityCustomClasses);
            typeof(CustomClassProgression).GetMethod("InvalidateCache", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);

            DefDatabase<TM_CustomPowerDef>.Clear();
            foreach (var d in savedCustomPowers) DefDatabase<TM_CustomPowerDef>.Add(d);

            DefDatabase<TraitDef>.Clear();
            foreach (var d in savedTraits) DefDatabase<TraitDef>.Add(d);

            DefDatabase<HediffDef>.Clear();
            foreach (var d in savedHediffs) DefDatabase<HediffDef>.Add(d);

            DefDatabase<ClassDisciplineDef>.Clear();
            foreach (var d in savedDisciplines) DefDatabase<ClassDisciplineDef>.Add(d);

            DefDatabase<PawnCapacityDef>.Clear();
            foreach (var d in savedCapacities) DefDatabase<PawnCapacityDef>.Add(d);
        }
    }

    private static void SpiritThreeSpiritsAspectAbilitiesAndGotoWanderAdmission(RuntimeFixture f)
    {
        LoadBaseDefinitions(f);
        var savedCapacities = DefDatabase<PawnCapacityDef>.AllDefsListForReading.ToList();
        var oldGoto = JobDefOf.Goto;
        var oldWait = JobDefOf.Wait;
        var oldWaitPosture = JobDefOf.Wait_MaintainPosture;
        var oldWaitWander = JobDefOf.Wait_Wander;
        var oldGotoWander = JobDefOf.GotoWander;
        var oldWaitCombat = JobDefOf.Wait_Combat;
        var oldCastOnThing = JobDefOf.CastAbilityOnThing;
        var oldPainShock = StatDefOf.PainShockThreshold;
        var oldGame = Current.Game;
        bool oldProgressionEnabled = ClassProgressionFeature.Enabled;
        var harmonyAsm = Assembly.Load("0Harmony");
        var harmonyType = harmonyAsm.GetType("HarmonyLib.Harmony")!;
        var harmonyMethodType = harmonyAsm.GetType("HarmonyLib.HarmonyMethod")!;
        string harmonyId = "rwom.test.spirit-aspect-mend." + Guid.NewGuid();
        var harmony = Activator.CreateInstance(harmonyType, harmonyId)!;
        try
        {
            var game = Blank<Game>();
            game.Scenario = new Scenario();
            Set(game, "tickManager", new TickManager());
            Set(game, "uniqueIDsManager", new UniqueIDsManager());
            Set(game, "maps", new List<Map>());
            Current.Game = game;
            var patchMethod = harmonyType.GetMethod("Patch")!;
            patchMethod.Invoke(harmony, [
                typeof(Pawn_HealthTracker).GetMethod("CheckForStateChange")!,
                Activator.CreateInstance(harmonyMethodType, typeof(PreReleaseUserBugfixBatchTests).GetMethod(nameof(StubCheckForStateChange), BindingFlags.Static | BindingFlags.NonPublic)!),
                null, null, null
            ]);
            patchMethod.Invoke(harmony, [
                typeof(Pawn_DrawTracker).GetProperty("DrawPos")!.GetMethod!,
                Activator.CreateInstance(harmonyMethodType, typeof(PreReleaseUserBugfixBatchTests).GetMethod(nameof(StubZeroDrawPos), BindingFlags.Static | BindingFlags.NonPublic)!),
                null, null, null
            ]);
            patchMethod.Invoke(harmony, [
                typeof(Messages).GetMethod("Message", [typeof(string), typeof(LookTargets), typeof(MessageTypeDef), typeof(bool)])!,
                Activator.CreateInstance(harmonyMethodType, typeof(PreReleaseUserBugfixBatchTests).GetMethod(nameof(StubSkipMessage), BindingFlags.Static | BindingFlags.NonPublic)!),
                null, null, null
            ]);
            ClassProgressionFeature.Enabled = true;
            StatDefOf.PainShockThreshold = new StatDef { defName = "SpiritPainShockThreshold", defaultBaseValue = 0.8f, workerClass = typeof(StatWorker) };
            RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(PawnCapacityDefOf));
            if (DefDatabase<PawnCapacityDef>.DefCount == 0)
                DefDatabase<PawnCapacityDef>.Add(PawnCapacityDefOf.Moving ?? new PawnCapacityDef { defName = "Moving" });
            JobDefOf.Goto ??= new JobDef { defName = "Goto" };
            JobDefOf.Wait ??= new JobDef { defName = "Wait" };
            JobDefOf.Wait_MaintainPosture ??= new JobDef { defName = "Wait_MaintainPosture" };
            JobDefOf.Wait_Wander ??= new JobDef { defName = "Wait_Wander" };
            JobDefOf.GotoWander ??= new JobDef { defName = "GotoWander" };
            JobDefOf.Wait_Combat ??= new JobDef { defName = "Wait_Combat" };
            JobDefOf.CastAbilityOnThing ??= new JobDef { defName = "CastAbilityOnThing", driverClass = typeof(JobDriver_CastAbility) };

            var (spirit, _, _) = PawnWithComps(true, false);
            spirit.kindDef = new PawnKindDef { race = spirit.def, ignoresPainShock = true };
            typeof(RaceProperties).GetField("fleshType", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(spirit.def.race, new FleshTypeDef { defName = "Normal", isOrganic = true });
            spirit.def.race.baseHealthScale = 1f;
            spirit.def.race.lifeStageAges = [new LifeStageAge { def = new LifeStageDef { defName = "Adult", healthScaleFactor = 1f }, minAge = 0f }];
            spirit.ageTracker = new Pawn_AgeTracker(spirit);
            spirit.def.race.body = new BodyDef { corePart = new BodyPartRecord { def = new BodyPartDef { defName = "SpiritAspectBody", hitPoints = 40 } } };

            TorannMagicDefOf.TM_SpiritND ??= new NeedDef { defName = "TM_SpiritND", needClass = typeof(Need_Spirit) };
            var spiritNeed = AttachNeed<Need_Spirit>(spirit, TorannMagicDefOf.TM_SpiritND, "TM_SpiritND");

            var prog = new CompClassProgression { parent = spirit };
            spirit.AllComps.Add(prog);
            var begin = typeof(CompClassProgression).GetMethod("BeginSpiritRebirth", BindingFlags.Instance | BindingFlags.NonPublic)!;
            Check.Equal(true, (bool)begin.Invoke(prog, null)!, "BeginSpiritRebirth marks active ethereal Spirit");
            var marker = prog.SpiritRebirth;
            marker.Aspect = SpiritAspect.WildSpirit;
            spiritNeed.CurLevel = 90f;

            var policyType = typeof(TMAbilityDef).Assembly.GetType("TorannMagic.ClassProgression.SpiritRebirthActionPolicy", true)!;
            var allowsMethod = policyType.GetMethod("Allows", BindingFlags.Static | BindingFlags.NonPublic)!;
            bool Allows(Pawn p, Job j) => (bool)allowsMethod.Invoke(null, [p, j])!;

            // 1. GotoWander must be allowed so Spirits don't freeze in perpetual Wait(60) after casting or undrafting,
            // while Wait_Combat remains blocked so drafted Spirits never auto-attack physically.
            Check.Equal(true, Allows(spirit, new Job(JobDefOf.GotoWander)), "Ethereal Spirit is allowed JobDefOf.GotoWander");
            Check.Equal(false, Allows(spirit, new Job(JobDefOf.Wait_Combat)), "Ethereal Spirit still blocks JobDefOf.Wait_Combat");

            // 2. Owned Spirit Aspect vanilla RimWorld.Ability (CallWolf on cell, EtherealMend on wounded ally) must be allowed!
            spirit.abilities = new Pawn_AbilityTracker(spirit);
            var callWolfDef = BlankVanillaAbilityDef("TM_SpiritAbility_CallWolf");
            callWolfDef.jobDef = JobDefOf.CastAbilityOnThing;
            callWolfDef.verbProperties = new VerbProperties
            {
                verbClass = typeof(Verb_CastAbility),
                range = 6.9f,
                targetParams = new TargetingParameters { canTargetLocations = true }
            };
            callWolfDef.comps =
            [
                new CompProperties_AbilitySpiritAspect
                {
                    compClass = typeof(CompAbilityEffect_SpiritAspect),
                    effectKind = SpiritAspectEffectKind.CallWolf,
                    spiritEnergyCost = 40f
                }
            ];

            var mendDef = BlankVanillaAbilityDef("TM_SpiritAbility_EtherealMend");
            mendDef.jobDef = JobDefOf.CastAbilityOnThing;
            mendDef.verbProperties = new VerbProperties
            {
                verbClass = typeof(Verb_CastAbility),
                range = 5.9f,
                targetParams = new TargetingParameters { canTargetPawns = true, canTargetSelf = true }
            };
            mendDef.comps =
            [
                new CompProperties_AbilitySpiritAspect
                {
                    compClass = typeof(CompAbilityEffect_SpiritAspect),
                    effectKind = SpiritAspectEffectKind.EtherealMend,
                    spiritEnergyCost = 45f
                }
            ];

            spirit.abilities.GainAbility(callWolfDef);
            spirit.abilities.GainAbility(mendDef);
            var callWolfAb = spirit.abilities.GetAbility(callWolfDef);
            var mendAb = spirit.abilities.GetAbility(mendDef);

            var wolfJob = callWolfAb.GetJob(new LocalTargetInfo(new IntVec3(4, 0, 4)), new LocalTargetInfo(new IntVec3(4, 0, 4)));
            var mendJob = mendAb.GetJob(new LocalTargetInfo(spirit), new LocalTargetInfo(spirit));

            Check.Equal(true, Allows(spirit, wolfJob), "Owned Wild Spirit CallWolf cell-targeted job is admitted");
            Check.Equal(true, Allows(spirit, mendJob), "Owned Guardian Echo EtherealMend pawn-targeted job is admitted");

            // Unrelated non-SpiritAspect vanilla ability job must remain blocked.
            var foreignDef = BlankVanillaAbilityDef("UnrelatedPsycast");
            foreignDef.jobDef = JobDefOf.CastAbilityOnThing;
            foreignDef.verbProperties = new VerbProperties { verbClass = typeof(Verb_CastAbility), range = 5f };
            spirit.abilities.GainAbility(foreignDef);
            var foreignAb = spirit.abilities.GetAbility(foreignDef);
            var foreignJob = foreignAb.GetJob(new LocalTargetInfo(spirit), new LocalTargetInfo(spirit));
            Check.Equal(false, Allows(spirit, foreignJob), "Non-SpiritAspect vanilla RimWorld.Ability remains blocked in ethereal form");

            // Zero Spirit Energy blocks Spirit Aspect casts.
            spiritNeed.CurLevel = 0f;
            Check.Equal(false, Allows(spirit, wolfJob), "Zero Spirit Energy denies Spirit Aspect ability job");

            // Restoring energy and applying EtherealMend heals injury and deducts 45 Spirit Energy.
            spiritNeed.CurLevel = 90f;
            var cutDef = new HediffDef
            {
                defName = "TM_TestSpiritMendCut",
                label = "cut",
                hediffClass = typeof(Hediff_Injury),
                injuryProps = new InjuryProps { bleedRate = 0.2f }
            };
            var injury = (Hediff_Injury)HediffMaker.MakeHediff(cutDef, spirit);
            injury.Severity = 8f;
            spirit.health.hediffSet.hediffs.Add(injury);

            var mendComp = mendAb.CompOfType<CompAbilityEffect_SpiritAspect>();
            using (var lang = new FleshStatTests.LanguageScope(f.Repository))
            {
                mendComp.Apply(new LocalTargetInfo(spirit), LocalTargetInfo.Invalid);
            }
            Check.Equal(45f, spiritNeed.CurLevel, "EtherealMend spends 45 Spirit Energy");
            Check.Equal(0, spirit.health.hediffSet.hediffs.OfType<Hediff_Injury>().Count(), "EtherealMend removes healed injury");
        }
        finally
        {
            harmonyType.GetMethod("UnpatchAll", [typeof(string)])!.Invoke(harmony, [harmonyId]);
            Current.Game = oldGame;
            JobDefOf.Goto = oldGoto;
            JobDefOf.Wait = oldWait;
            JobDefOf.Wait_MaintainPosture = oldWaitPosture;
            JobDefOf.Wait_Wander = oldWaitWander;
            JobDefOf.GotoWander = oldGotoWander;
            JobDefOf.Wait_Combat = oldWaitCombat;
            JobDefOf.CastAbilityOnThing = oldCastOnThing;
            StatDefOf.PainShockThreshold = oldPainShock;
            ClassProgressionFeature.Enabled = oldProgressionEnabled;
            DefDatabase<PawnCapacityDef>.Clear();
            foreach (var d in savedCapacities) DefDatabase<PawnCapacityDef>.Add(d);
        }
    }

    private static void KureArchitectAndMinerSpawnAbilitiesUnderThickRockWithoutIntegrations(RuntimeFixture f)
    {
        EnsureHeadlessProjectileInitialized();
        LoadBaseDefinitions(f);
        using var mainThread = new MainThreadScope();
        RuntimeLog.EnsureHeadlessDefOfInitialized(typeof(FactionDefOf));
        var savedDesignations = DefDatabase<DesignationDef>.AllDefsListForReading.ToList();
        var oldGame = Current.Game;
        var oldPlayerColony = FactionDefOf.PlayerColony;
        var modField = typeof(ModsConfig).GetField("activeModsHashSet", BindingFlags.NonPublic | BindingFlags.Static)!;
        var prevMods = modField.GetValue(null);
        try
        {
            if (DefDatabase<DesignationDef>.DefCount == 0)
                DefDatabase<DesignationDef>.Add(new DesignationDef { defName = "Deconstruct" });
            modField.SetValue(null, new HashSet<string> { "kure.arom" });

            var game = Blank<Game>();
            game.Scenario = new Scenario();
            Set(game, "tickManager", new TickManager());
            Set(game, "uniqueIDsManager", new UniqueIDsManager());
            Set(game, "questManager", new QuestManager());
            Set(game, "playSettings", new PlaySettings());
            Set(game, "storyWatcher", new StoryWatcher());
            Set(game, "hiddenItemsManager", new HiddenItemsManager());
            var world = Blank<World>();
            var facMgr = new FactionManager();
            world.factionManager = facMgr;
            Set(game, "worldInt", world);
            var playerFacDef = FactionDefOf.PlayerColony ?? new FactionDef { defName = "PlayerColony", isPlayer = true };
            FactionDefOf.PlayerColony = playerFacDef;
            var playerFac = new Faction { def = playerFacDef, Name = "PlayerColony", loadID = 1 };
            Set(facMgr, "allFactions", new List<Faction> { playerFac });
            Set(facMgr, "ofPlayer", playerFac);

            var map = Blank<Map>();
            map.info = new MapInfo { Size = new IntVec3(20, 1, 20) };
            Set(game, "maps", new List<Map> { map });
            Current.Game = game;

            map.cellIndices = new CellIndices(map);
            map.events = new MapEvents(map);
            map.spawnedThings = new ThingOwner<Thing>(map);
            map.thingGrid = new ThingGrid(map);
            map.roofGrid = new RoofGrid(map);
            map.fogGrid = new FogGrid(map);
            map.edificeGrid = new EdificeGrid(map);
            map.coverGrid = new CoverGrid(map);
            map.gasGrid = new GasGrid(map);
            map.mapTemperature = new MapTemperature(map);
            map.tooltipGiverList = new TooltipGiverList();
            map.zoneManager = new ZoneManager(map);
            map.designationManager = new DesignationManager(map);
            map.listerHaulables = new ListerHaulables(map);
            map.listerMergeables = new ListerMergeables(map);
            map.listerThings = new ListerThings(ListerThingsUse.Global);
            map.listerBuildings = new ListerBuildings();
            map.attackTargetsCache = new AttackTargetsCache(map);
            map.haulDestinationManager = new HaulDestinationManager(map);
            map.dynamicDrawManager = new DynamicDrawManager(map);
            map.regionGrid = new RegionGrid(map);
            map.regionDirtyer = new RegionDirtyer(map);
            map.regionAndRoomUpdater = new RegionAndRoomUpdater(map);
            map.regionAndRoomUpdater.Enabled = false;
            Set(map.regionAndRoomUpdater, "initialized", true);
            var pathGrid = new PathGrid(map, new PathGridDef { defName = "KureSpawnPath" });
            var pathCtx = new PathingContext(map, pathGrid);
            map.pathing = Blank<Pathing>();
            Set(map.pathing, "normal", pathCtx);
            Set(map.pathing, "fenceBlocked", pathCtx);
            map.reachability = new Reachability(map);
            map.mapPawns = new MapPawns(map);

            // Fill entire underground test area with ThickRock roof!
            var roofs = new RoofDef[400];
            var thickRock = new RoofDef { defName = "RoofRockThick", isThickRoof = true, isNatural = true };
            for (int i = 0; i < roofs.Length; i++) roofs[i] = thickRock;
            Set(map.roofGrid, "roofGrid", roofs);

            var (caster, _, _) = PawnWithComps(true, true);
            Set(caster, "factionInt", playerFac);
            Set(caster, "mapIndexOrState", (sbyte)0);
            Set(caster, "positionInt", new IntVec3(4, 0, 4));
            map.thingGrid.Register(caster);

            var policy = typeof(TMAbilityDef).Assembly.GetType("TorannMagic.Compatibility.AbilityImpactRoofPolicy", true)!
                .GetMethod("IsIndoorEffect", BindingFlags.Static | BindingFlags.NonPublic)!;
            var roofBlocks = typeof(TMAbilityDef).Assembly.GetType("TorannMagic.Compatibility.AbilityProjectileTargeting", true)!
                .GetMethod("RoofBlocksImpact", BindingFlags.Static | BindingFlags.Public)!;

            var projDefaultDef = BlankProjectileDef("Projectile_Default", typeof(Projectile_Ability), flyOverhead: true, speed: 999f);

            var kureModPack = Blank<ModContentPack>();
            typeof(ModContentPack).GetField("packageIdPlayerFacing", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(kureModPack, "Kure.AROM");
            typeof(ModContentPack).GetField("packageIdLowerCase", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(kureModPack, "kure.arom");
            typeof(ModContentPack).GetField("packageId", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(kureModPack, "kure.arom");

            (string AbilityName, AbilityTargetCategory Cat, string SpawnedDefName, IntVec3 TargetCell)[] spawnCases =
            [
                ("TM_CreateWall", AbilityTargetCategory.TargetThing, "TM_ArchitectWallBD", new IntVec3(8, 0, 4)),
                ("TM_CreateLight", AbilityTargetCategory.TargetThing, "TM_ArchitectLightBD", new IntVec3(9, 0, 4)),
                ("TM_CreateSupplies", AbilityTargetCategory.TargetSelf, "TM_CreateSuppliesBD", new IntVec3(4, 0, 4)),
                ("TM_MiningExplosive", AbilityTargetCategory.TargetSelf, "TM_MiningExplosiveBD", new IntVec3(5, 0, 4)),
                ("TM_LuckyLantern", AbilityTargetCategory.TargetSelf, "TM_LuckyLanternBD", new IntVec3(6, 0, 4)),
            ];

            // Note: KureChefRoofPatch is NOT patched in here — TorannMagic.dll alone must support these indoors!
            foreach (var sc in spawnCases)
            {
                var spawnedThingDef = BlankThingDef(sc.SpawnedDefName, typeof(ThingWithComps), ThingCategory.Building);
                spawnedThingDef.stackLimit = 1;
                spawnedThingDef.selectable = false;
                spawnedThingDef.drawerType = DrawerType.RealtimeOnly;
                spawnedThingDef.useHitPoints = false;

                var ab = f.AddAbility(sc.AbilityName);
                ab.modContentPack = kureModPack;
                ab.MainVerb ??= new VerbProperties_Ability();
                ab.MainVerb.AbilityTargetCategory = sc.Cat;
                ab.MainVerb.defaultProjectile = projDefaultDef;
                var spawnList = new List<SpawnThings> { new SpawnThings { def = spawnedThingDef, spawnCount = 1 } };
                ab.MainVerb.thingsToSpawn = spawnList;

                var carrier = new Projectile_Ability
                {
                    def = projDefaultDef,
                    localAbilityDef = ab,
                    localSpawnThings = spawnList,
                    usedTarget = sc.TargetCell,
                    intendedTarget = sc.TargetCell
                };
                Set(carrier, "launcher", caster);
                Set(carrier, "mapIndexOrState", (sbyte)0);
                Set(carrier, "positionInt", sc.TargetCell);

                Check.Equal(true, (bool)policy.Invoke(null, [carrier])!, $"{sc.AbilityName} is recognized as an indoor effect without RWoM Integrations");
                Check.Equal(false, (bool)roofBlocks.Invoke(null, [thickRock, carrier])!, $"{sc.AbilityName} is NOT blocked by ThickRock");

                carrier.Impact_Override(null);
                var spawnedThing = map.thingGrid.ThingsListAt(sc.TargetCell).FirstOrDefault(t => t.def == spawnedThingDef);
                Check.Equal(true, spawnedThing != null,
                    $"{sc.AbilityName} actually spawns {sc.SpawnedDefName} under ThickRock");
                Check.Same(playerFac, spawnedThing!.Faction,
                    $"{sc.AbilityName} assigns caster faction to spawned {sc.SpawnedDefName}");
            }

            // Projectile_FireSuppressionFlask (Kure Supply Drop / Caltrops / Apothecary Flask) also works under ThickRock.
            var flaskDef = BlankProjectileDef("Projectile_SupplyDrop", typeof(Projectile_FireSuppressionFlask), flyOverhead: true, speed: 40f);
            var flask = new Projectile_FireSuppressionFlask { def = flaskDef, localAbilityDef = f.AddAbility("TM_SupplyDropTest") };
            Check.Equal(true, (bool)policy.Invoke(null, [flask])!, "Projectile_FireSuppressionFlask is allowed indoors");

            // Sky-only Kure bombardment carriers MUST remain blocked by ThickRock even with Kure modContentPack!
            foreach (string skyDefName in new[] { "Projectile_WallDrop", "Projectile_Daybreak", "Projectile_SlowCooker" })
            {
                var skyProjDef = BlankProjectileDef(skyDefName, typeof(Projectile_Ability), flyOverhead: true, speed: 40f);
                skyProjDef.modContentPack = kureModPack;
                var skyAb = f.AddAbility("TM_SkyTest_" + skyDefName);
                skyAb.modContentPack = kureModPack;
                var skyProj = new Projectile_Ability { def = skyProjDef, localAbilityDef = skyAb };
                Check.Equal(false, (bool)policy.Invoke(null, [skyProj])!, $"Sky-only carrier {skyDefName} remains blocked under ThickRock");
            }
        }
        finally
        {
            DefDatabase<DesignationDef>.Clear();
            foreach (var d in savedDesignations) DefDatabase<DesignationDef>.Add(d);
            FactionDefOf.PlayerColony = oldPlayerColony;
            modField.SetValue(null, prevMods);
            Current.Game = oldGame;
        }
    }

    private static void FireclawNeverHitsOrSplashesCasterCell(RuntimeFixture f)
    {
        EnsureHeadlessProjectileInitialized();
        var oldGame = Current.Game;
        try
        {
            var game = Blank<Game>();
            var map = Blank<Map>();
            map.info = new MapInfo { Size = new IntVec3(20, 1, 20) };
            Set(game, "maps", new List<Map> { map });
            Current.Game = game;

            var (caster, _, _) = PawnWithComps(true, false);
            var (spiritOwner, _, _) = PawnWithComps(true, false);

            // Caster stands at (5, 0, 5) behind cover while leaning out to fire from origin (6, 0, 5)
            IntVec3 casterCell = new(5, 0, 5);
            IntVec3 leanOrigin = new(6, 0, 5);
            Set(caster, "mapIndexOrState", (sbyte)0);
            Set(caster, "positionInt", casterCell);

            var projDef = BlankProjectileDef("Projectile_Fireclaw", typeof(Projectile_Fireclaw), flyOverhead: true, speed: 200f);
            var claw = new Projectile_Fireclaw { def = projDef };
            Set(claw, "launcher", caster);
            Set(claw, "origin", leanOrigin.ToVector3Shifted());
            Set(claw, "mapIndexOrState", (sbyte)0);

            // 1. Direct strike on projectile origin cell or on caster's cover cell is completely suppressed
            float rOrigin = 1.2f;
            Check.Equal(false, claw.TryResolveSafeTendrilRadius(leanOrigin, map, ref rOrigin),
                "Fireclaw never detonates on its launch origin cell (including tendrils 3..5)");

            float rCover = 1.2f;
            Check.Equal(false, claw.TryResolveSafeTendrilRadius(casterCell, map, ref rCover),
                "Fireclaw never detonates on the caster's actual cell when leaning out of cover or stepping forward");

            // 2. Step-1 strike 1 cell ahead of origin (7, 0, 5) at Versatility III (radius 1.2f) clamps to 0.4f
            // so melee enemies on (7, 0, 5) are still hit, while blast radius never splashes backward onto (6, 0, 5)!
            float rStep1 = 1.2f;
            Check.Equal(true, claw.TryResolveSafeTendrilRadius(new IntVec3(7, 0, 5), map, ref rStep1),
                "Step-1 cell ahead of caster still detonates to hit melee attackers");
            Check.Equal(true, Mathf.Abs(rStep1 - 0.4f) < 0.001f,
                $"Versatility III step-1 radius clamps from 1.2f to 0.4f so it cannot splash back onto origin: actual {rStep1}");

            float rAdjToCasterDiag = 1.0f;
            Check.Equal(true, claw.TryResolveSafeTendrilRadius(new IntVec3(6, 0, 6), map, ref rAdjToCasterDiag),
                "Diagonal neighbor of caster still detonates on its own tile");
            Check.Equal(true, Mathf.Abs(rAdjToCasterDiag - 0.4f) < 0.001f,
                $"Diagonal neighbor radius clamps to 0.4f so it cannot splash onto caster: actual {rAdjToCasterDiag}");

            // 3. Once >= 2 tiles clear of both origin and caster (e.g. (8, 0, 5)), Versatility III keeps full 1.2f width!
            float rFar = 1.2f;
            Check.Equal(true, claw.TryResolveSafeTendrilRadius(new IntVec3(8, 0, 5), map, ref rFar),
                "Far tendril cell detonates normally");
            Check.Equal(true, Mathf.Abs(rFar - 1.2f) < 0.001f,
                $"Far tendril cell preserves full Versatility III 1.2f blast radius: actual {rFar}");

            // 4. BuildCasterIgnoreList includes both physical launcher body and Spirit projected owner
            Set(claw, "projectedOwner", spiritOwner);
            Set(claw, "projected", true);
            var ignored = claw.BuildCasterIgnoreList(spiritOwner);
            Check.Equal(true, ignored != null && ignored.Contains(caster) && ignored.Contains(spiritOwner),
                "Fireclaw Explosion ignore list protects both physical host launcher and possessing Spirit instigator");
        }
        finally
        {
            Current.Game = oldGame;
        }
    }
}
