using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using AbilityUser;
using HarmonyLib;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace TorannMagic.Compatibility
{
    /// <summary>
    /// Unified reflection-bound compatibility layer for RimWorld 1.7 / 1.6 Z-Level and Multi-Floor mods
    /// (zero compile-time dependency on any external mod assembly; zero runtime cost when none are active):
    /// <list type="bullet">
    ///   <item>True Levels (3827919030, <c>TrueLevels.Mod</c>) — Single-map Z-bands</item>
    ///   <item>RimLayers (3823557965, <c>rimlayers.core</c>) — Single-map Z-bands</item>
    ///   <item>dd.Logical Floors (3813239016, <c>moont.dd.logicalfloors</c>) — Single-map logical floor tags</item>
    ///   <item>DeepRim Z-Levels (3836028077, <c>DeepRim.ZLevels</c>) — Single-map Z-bands</item>
    ///   <item>As above, So below II (3776015553, <c>astryl.AsAboveSoBelow2</c>) — Single-map Z-bands</item>
    ///   <item>MultiFloors (3384660931, <c>telardo.MultiFloors</c>) — Multi-map linked floors</item>
    ///   <item>Z-Levels: Living World (3664235563, <c>elvlin.zlevelselvlin</c>) — Multi-map linked floors</item>
    /// </list>
    /// </summary>
    [StaticConstructorOnStartup]
    public static class TrueLevelsCompat
    {
        private const string HarmonyId = "rimworld.torann.tmagic.truelevels";
        private const string TrueLevelsHarmonyId = "TrueLevels.Mod";

        private static bool bindingsEvaluated;
        private static bool patchesApplied;

        // 1. True Levels (3827919030)
        private static bool trueLevelsAvailable;
        private static Func<Map, bool> tlHasLevelsFunc;
        private static Func<IntVec3, Map, int> tlLevelOfFunc;
        private static Func<IntVec3, Map, IntVec3, IntVec3> tlProjectedOntoLevelOfFunc;
        private static Func<IntVec3, Map, IntVec3> tlSeenThroughOpenAirFunc;
        private static Func<Map, IntVec3, IntVec3, float> tlPlanDistanceFunc;
        private static Func<Map, IntVec3, IntVec3, bool> tlCrossLevelLoSFunc;

        // 2. RimLayers (3823557965)
        private static bool rimLayersAvailable;
        private static MethodInfo rlForMethod;
        private static PropertyInfo rlManagedProp;
        private static PropertyInfo rlCombatProp;
        private static PropertyInfo rlStructureProp;
        private static MethodInfo rlTryDecodeMethod;
        private static MethodInfo rlToStorageMethod;
        private static MethodInfo rlElevationMethod;
        private static MethodInfo rlAdjacentMethod;
        private static MethodInfo rlHasSurfaceMethod;
        private static MethodInfo rlSolveWeaponMethod;
        private static MethodInfo rlSolveMethod;
        private static ConstructorInfo rlLayerCellCtor;
        private static PropertyInfo rlLayerCellLayerIdProp;
        private static PropertyInfo rlLayerCellXProp;
        private static PropertyInfo rlLayerCellZProp;
        private static PropertyInfo rlFireSolutionPossibleProp;

        // 3. dd.Logical Floors (3813239016)
        private static bool ddLogicalFloorsAvailable;
        private static Func<Map, bool> ddlfHasUpperFunc;
        private static Func<Thing, int> ddlfFloorOfThingFunc;
        private static Action<Thing, int> ddlfSetThingFloorAction;
        private static Func<Map, IntVec3, int> ddlfTopAtFunc;
        private static Func<Map, int, IntVec3, int> ddlfCellFloorFunc;
        private static Func<int, bool> ddlfIsAboveGroundFunc;
        private static Func<Map, int> ddlfFloorContextAtFunc;
        private static Func<Thing, IDisposable> ddlfEnterThingScopeFunc;
        private static Func<Projectile, bool> ddlfFlightsContainsFunc;
        private static MethodInfo ddlfFlightsFloorsOfMethod;
        private static Action<Thing, int> ddlfFlightsMoveAction;
        private static FieldInfo ddlfProjectileUsedTargetField;

        // 4. DeepRim Z-Levels (3836028077)
        private static bool deepRimAvailable;
        private static MethodInfo drLayoutOfMethod;
        private static MethodInfo drIsolationForMethod;
        private static PropertyInfo drIsoReadyProp;
        private static PropertyInfo drIsoLayoutProp;
        private static MethodInfo drLevelOfCellMethod;
        private static MethodInfo drLocalOfCellMethod;
        private static MethodInfo drProjectionMethod;
        private static MethodInfo drRayTryCreateMethod;
        private static MethodInfo drGeometryClearMethod;
        private static ConstructorInfo drLevelCellCtor;
        private static PropertyInfo drLevelCellXProp;
        private static PropertyInfo drLevelCellZProp;
        private static MethodInfo drCombatForMethod;
        private static PropertyInfo drCombatReadyProp;
        private static PropertyInfo drCombatProjectilesProp;
        private static MethodInfo drProjectilesFindMethod;

        // 5. As above, So below II (3776015553)
        private static bool asAboveAvailable;
        private static Func<Map, bool> abBandedFunc;
        private static MethodInfo abCompOfMethod;
        private static Func<Map, IntVec3, int> abLevelOfFunc;
        private static Func<Map, IntVec3, bool> abInGutterFunc;
        private static MethodInfo abBandOfMethod;
        private static MethodInfo abTranslateMethod;
        private static MethodInfo abTryResolveVisibleBelowMethod;
        private static MethodInfo abShaftTrySolveMethod;
        private static Type abStairsType;
        private static PropertyInfo abStairsCounterpartsProp;

        // 6. MultiFloors (3384660931)
        private static bool multiFloorsAvailable;
        private static MethodInfo mfGroundMapMethod;
        private static MethodInfo mfLevelMethod;
        private static MethodInfo mfLevelMapCompMethod;
        private static MethodInfo mfGetAllLevelMapsMethod;
        private static FieldInfo mfUpperLevelSettingsField;
        private static MethodInfo mfIsTransparentTerrainMethod;

        // 7. Z-Levels: Living World (3664235563)
        private static bool zLevelsLivingWorldAvailable;
        private static PropertyInfo zllwTrackerProp;
        private static MethodInfo zllwGetMainMapGroupIdMethod;
        private static MethodInfo zllwGetZIndexForMethod;
        private static MethodInfo zllwGetAllMapsMethod;

        private static readonly HashSet<string> DisallowedOpenAirOrVoidTerrainNames = new HashSet<string>(StringComparer.Ordinal)
        {
            // True Levels
            "TL_OpenAir",
            "TL_Void",
            "TL_SolidRock",
            // RimLayers
            "RL_OpenAir",
            "RL_SpaceAir",
            "RL_Isolation",
            // DeepRim Z-Levels
            "ZL_OpenAir",
            // As above, So below II (AB_MountainTop is Standable + buildable per AB_Terrain.xml; only air/wall tops are disallowed)
            "AB_OpenAir",
            "AB_WallTop",
            // MultiFloors
            "MF_TransparentFoundation",
            // Z-Levels: Living World
            "ZL_OutsideTerrain",
            "ZL_OutsideTerrainTwo"
        };

        private static readonly HashSet<string> SeeThroughOpenAirTerrainNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "TL_OpenAir",
            "RL_OpenAir",
            "RL_SpaceAir",
            "ZL_OpenAir",
            "AB_OpenAir",
            "AB_WallTop"
        };

        static TrueLevelsCompat()
        {
            RefreshBindingsAndPatch();
        }

        /// <summary>True when True Levels (3827919030) is loaded.</summary>
        public static bool IsAvailable
        {
            get
            {
                EnsureInitialized();
                return trueLevelsAvailable;
            }
        }

        /// <summary>True when any supported single-map or multi-map Z-level mod is loaded.</summary>
        public static bool IsAnyMultiFloorModAvailable
        {
            get
            {
                EnsureInitialized();
                return trueLevelsAvailable
                    || rimLayersAvailable
                    || ddLogicalFloorsAvailable
                    || deepRimAvailable
                    || asAboveAvailable
                    || multiFloorsAvailable
                    || zLevelsLivingWorldAvailable;
            }
        }

        public static bool IsRimLayersAvailable { get { EnsureInitialized(); return rimLayersAvailable; } }
        public static bool IsDdLogicalFloorsAvailable { get { EnsureInitialized(); return ddLogicalFloorsAvailable; } }
        public static bool IsDeepRimZLevelsAvailable { get { EnsureInitialized(); return deepRimAvailable; } }
        public static bool IsAsAboveSoBelowAvailable { get { EnsureInitialized(); return asAboveAvailable; } }
        public static bool IsMultiFloorsAvailable { get { EnsureInitialized(); return multiFloorsAvailable; } }
        public static bool IsZLevelsLivingWorldAvailable { get { EnsureInitialized(); return zLevelsLivingWorldAvailable; } }

        public static bool PatchesApplied => patchesApplied;

        private static void EnsureInitialized()
        {
            if (!bindingsEvaluated)
                RefreshBindingsAndPatch();
        }

        public static void RefreshBindingsAndPatch()
        {
            bindingsEvaluated = true;

            BindTrueLevels();
            BindRimLayers();
            BindDdLogicalFloors();
            BindDeepRimZLevels();
            BindAsAboveSoBelow();
            BindMultiFloors();
            BindZLevelsLivingWorld();

            ApplyHarmonyGuards();
        }

        private static void BindTrueLevels()
        {
            try
            {
                Type mapLevelsType = AccessTools.TypeByName("TrueLevels.MapLevels");
                Type levelCellsType = AccessTools.TypeByName("TrueLevels.LevelCells");
                Type levelSightType = AccessTools.TypeByName("TrueLevels.LevelSight");
                if (mapLevelsType == null || levelCellsType == null || levelSightType == null)
                {
                    trueLevelsAvailable = false;
                    return;
                }

                tlHasLevelsFunc = CreateStaticDelegate<Func<Map, bool>>(mapLevelsType, "HasLevels", typeof(Map));
                tlLevelOfFunc = CreateStaticDelegate<Func<IntVec3, Map, int>>(mapLevelsType, "LevelOf", typeof(IntVec3), typeof(Map));
                tlProjectedOntoLevelOfFunc = CreateStaticDelegate<Func<IntVec3, Map, IntVec3, IntVec3>>(
                    levelCellsType, "ProjectedOntoLevelOf", typeof(IntVec3), typeof(Map), typeof(IntVec3));
                tlSeenThroughOpenAirFunc = CreateStaticDelegate<Func<IntVec3, Map, IntVec3>>(
                    levelCellsType, "SeenThroughOpenAir", typeof(IntVec3), typeof(Map));
                tlPlanDistanceFunc = CreateStaticDelegate<Func<Map, IntVec3, IntVec3, float>>(
                    levelSightType, "PlanDistance", typeof(Map), typeof(IntVec3), typeof(IntVec3));
                tlCrossLevelLoSFunc = CreateStaticDelegate<Func<Map, IntVec3, IntVec3, bool>>(
                    levelSightType, "LineOfSight", typeof(Map), typeof(IntVec3), typeof(IntVec3));

                trueLevelsAvailable = tlHasLevelsFunc != null
                    && tlLevelOfFunc != null
                    && tlProjectedOntoLevelOfFunc != null
                    && tlSeenThroughOpenAirFunc != null;
            }
            catch (Exception ex)
            {
                trueLevelsAvailable = false;
                TM_Log.Warning("ZLevels", $"[TM] True Levels reflection binding skipped: {ex.Message}");
            }
        }

        private static void BindRimLayers()
        {
            try
            {
                Type compType = AccessTools.TypeByName("RimLayers.Core.LayerMapComponent");
                Type layerCellType = AccessTools.TypeByName("RimLayers.Layout.LayerCell");
                if (compType == null || layerCellType == null)
                {
                    rimLayersAvailable = false;
                    return;
                }

                rlForMethod = AccessTools.Method(compType, "For", new[] { typeof(Map) });
                rlManagedProp = AccessTools.Property(compType, "Managed");
                rlCombatProp = AccessTools.Property(compType, "Combat");
                rlStructureProp = AccessTools.Property(compType, "Structure");
                rlTryDecodeMethod = AccessTools.Method(compType, "TryDecode", new[] { typeof(IntVec3), layerCellType.MakeByRefType() });
                rlToStorageMethod = AccessTools.Method(compType, "ToStorage", new[] { layerCellType });
                rlElevationMethod = AccessTools.Method(compType, "Elevation", new[] { typeof(int) });
                rlAdjacentMethod = AccessTools.Method(compType, "Adjacent", new[] { typeof(IntVec3), typeof(int) });

                rlLayerCellCtor = AccessTools.Constructor(layerCellType, new[] { typeof(int), typeof(int), typeof(int) });
                rlLayerCellLayerIdProp = AccessTools.Property(layerCellType, "LayerId");
                rlLayerCellXProp = AccessTools.Property(layerCellType, "X");
                rlLayerCellZProp = AccessTools.Property(layerCellType, "Z");

                if (rlStructureProp != null)
                {
                    rlHasSurfaceMethod = AccessTools.Method(rlStructureProp.PropertyType, "HasSurface", new[] { typeof(IntVec3) });
                }
                if (rlCombatProp != null)
                {
                    rlSolveWeaponMethod = AccessTools.Method(
                        rlCombatProp.PropertyType,
                        "SolveWeapon",
                        new[] { typeof(Thing), typeof(IntVec3), typeof(LocalTargetInfo), typeof(Verb), typeof(bool) });
                    rlSolveMethod = AccessTools.Method(
                        rlCombatProp.PropertyType,
                        "Solve",
                        new[]
                        {
                            typeof(Thing), typeof(IntVec3), typeof(LocalTargetInfo),
                            typeof(float), typeof(float), typeof(bool),
                            typeof(ThingDef), typeof(bool), typeof(Thing)
                        });
                    if (rlSolveWeaponMethod != null)
                    {
                        rlFireSolutionPossibleProp = AccessTools.Property(rlSolveWeaponMethod.ReturnType, "GeometricallyPossible");
                    }
                }

                rimLayersAvailable = rlForMethod != null
                    && rlManagedProp != null
                    && rlTryDecodeMethod != null
                    && rlToStorageMethod != null
                    && rlLayerCellCtor != null
                    && rlLayerCellLayerIdProp != null
                    && rlLayerCellXProp != null
                    && rlLayerCellZProp != null;
            }
            catch (Exception ex)
            {
                rimLayersAvailable = false;
                TM_Log.Warning("ZLevels", $"[TM] RimLayers reflection binding skipped: {ex.Message}");
            }
        }

        private static void BindDdLogicalFloors()
        {
            try
            {
                Type floorsType = AccessTools.TypeByName("LogicalFloors.Floors");
                Type combatType = AccessTools.TypeByName("LogicalFloors.CrossFloorCombat");
                Type flightsType = AccessTools.TypeByName("LogicalFloors.ProjectileFlights");
                Type contextType = AccessTools.TypeByName("LogicalFloors.FloorContext");
                if (floorsType == null)
                {
                    ddLogicalFloorsAvailable = false;
                    return;
                }

                ddlfHasUpperFunc = CreateStaticDelegate<Func<Map, bool>>(floorsType, "HasUpper", typeof(Map));
                ddlfFloorOfThingFunc = CreateStaticDelegate<Func<Thing, int>>(floorsType, "Of", typeof(Thing));
                ddlfSetThingFloorAction = CreateStaticDelegate<Action<Thing, int>>(floorsType, "Set", typeof(Thing), typeof(int));
                ddlfTopAtFunc = CreateStaticDelegate<Func<Map, IntVec3, int>>(floorsType, "TopAt", typeof(Map), typeof(IntVec3));
                ddlfCellFloorFunc = CreateStaticDelegate<Func<Map, int, IntVec3, int>>(floorsType, "CellFloor", typeof(Map), typeof(int), typeof(IntVec3));
                ddlfIsAboveGroundFunc = CreateStaticDelegate<Func<int, bool>>(floorsType, "IsAboveGround", typeof(int));
                if (contextType != null)
                    ddlfFloorContextAtFunc = CreateStaticDelegate<Func<Map, int>>(contextType, "At", typeof(Map));

                MethodInfo enterMethod = AccessTools.Method(floorsType, "Enter", new[] { typeof(Thing) });
                if (enterMethod != null && typeof(IDisposable).IsAssignableFrom(enterMethod.ReturnType))
                {
                    ddlfEnterThingScopeFunc = t => enterMethod.Invoke(null, new object[] { t }) as IDisposable;
                }

                if (flightsType != null)
                {
                    ddlfFlightsContainsFunc = CreateStaticDelegate<Func<Projectile, bool>>(flightsType, "Contains", typeof(Projectile));
                    ddlfFlightsFloorsOfMethod = AccessTools.Method(flightsType, "FloorsOf", new[] { typeof(Projectile), typeof(int).MakeByRefType(), typeof(int).MakeByRefType() });
                    ddlfFlightsMoveAction = CreateStaticDelegate<Action<Thing, int>>(flightsType, "Move", typeof(Thing), typeof(int));
                }

                ddlfProjectileUsedTargetField = AccessTools.Field(typeof(Projectile), "usedTarget");

                // Register JecsTools / RWoM Verb_UseAbility as a valid direct-fire cross-floor ability verb in dd.Logical Floors
                // (mirrors LogicalFloors.VanillaExpandedAbilities registration).
                if (combatType != null)
                {
                    FieldInfo modDirectFireField = AccessTools.Field(combatType, "ModDirectFire");
                    if (modDirectFireField != null)
                    {
                        var previous = modDirectFireField.GetValue(null) as Func<Verb, bool>;
                        Func<Verb, bool> combined = v =>
                            (v is Verb_UseAbility && v.verbProps != null && v.verbProps.requireLineOfSight)
                            || (previous != null && previous(v));
                        modDirectFireField.SetValue(null, combined);
                    }
                }

                ddLogicalFloorsAvailable = ddlfHasUpperFunc != null && ddlfFloorOfThingFunc != null;
            }
            catch (Exception ex)
            {
                ddLogicalFloorsAvailable = false;
                TM_Log.Warning("ZLevels", $"[TM] dd.Logical Floors reflection binding skipped: {ex.Message}");
            }
        }

        private static void BindDeepRimZLevels()
        {
            try
            {
                Type isolationType = AccessTools.TypeByName("ZLevels.ZIsolation");
                Type layoutType = AccessTools.TypeByName("ZLevels.Core.V1LevelLayout");
                Type levelCellType = AccessTools.TypeByName("ZLevels.Core.LevelCell");
                Type geometryType = AccessTools.TypeByName("ZLevels.ZCombatGeometry");
                Type rayType = AccessTools.TypeByName("ZLevels.Core.ZCombatRay");
                if (isolationType == null || layoutType == null || levelCellType == null)
                {
                    deepRimAvailable = false;
                    return;
                }

                drLayoutOfMethod = AccessTools.Method(isolationType, "LayoutOf", new[] { typeof(Map) });
                drIsolationForMethod = AccessTools.Method(isolationType, "For", new[] { typeof(Map) });
                Type isoCompType = AccessTools.TypeByName("ZLevels.ZIsolationMapComponent");
                if (isoCompType != null)
                {
                    drIsoReadyProp = AccessTools.Property(isoCompType, "Ready");
                    drIsoLayoutProp = AccessTools.Property(isoCompType, "Layout");
                }
                drLevelCellCtor = AccessTools.Constructor(levelCellType, new[] { typeof(int), typeof(int) });
                drLevelCellXProp = AccessTools.Property(levelCellType, "X");
                drLevelCellZProp = AccessTools.Property(levelCellType, "Z");
                drLevelOfCellMethod = AccessTools.Method(layoutType, "LevelOf", new[] { levelCellType });
                drLocalOfCellMethod = AccessTools.Method(layoutType, "LocalOf", new[] { levelCellType });

                if (geometryType != null)
                {
                    drProjectionMethod = AccessTools.Method(geometryType, "Projection", new[] { layoutType, typeof(IntVec3), typeof(int) });
                    if (rayType != null)
                    {
                        drRayTryCreateMethod = AccessTools.Method(
                            rayType,
                            "TryCreate",
                            new[] { layoutType, levelCellType, levelCellType, rayType.MakeByRefType() });
                        drGeometryClearMethod = AccessTools.Method(
                            geometryType,
                            "Clear",
                            new[] { typeof(Map), layoutType, rayType, typeof(Thing), typeof(Thing), typeof(Func<IntVec3, bool>) });
                    }
                }

                Type combatCompType = AccessTools.TypeByName("ZLevels.ZCombatMapComponent");
                if (combatCompType != null)
                {
                    drCombatForMethod = AccessTools.Method(combatCompType, "For", new[] { typeof(Map) });
                    drCombatReadyProp = AccessTools.Property(combatCompType, "Ready");
                    drCombatProjectilesProp = AccessTools.Property(combatCompType, "Projectiles");
                    if (drCombatProjectilesProp != null)
                    {
                        drProjectilesFindMethod = AccessTools.Method(drCombatProjectilesProp.PropertyType, "Find", new[] { typeof(Projectile) });
                    }
                }

                deepRimAvailable = drLayoutOfMethod != null
                    && drLevelCellCtor != null
                    && drLevelOfCellMethod != null;
            }
            catch (Exception ex)
            {
                deepRimAvailable = false;
                TM_Log.Warning("ZLevels", $"[TM] DeepRim Z-Levels reflection binding skipped: {ex.Message}");
            }
        }

        private static void BindAsAboveSoBelow()
        {
            try
            {
                Type bandsType = AccessTools.TypeByName("AsAboveSoBelow.ABBands");
                Type bandMapType = AccessTools.TypeByName("AsAboveSoBelow.ABBandMap");
                Type shaftType = AccessTools.TypeByName("AsAboveSoBelow.ABShaft");
                Type solType = AccessTools.TypeByName("AsAboveSoBelow.ABShotSolution");
                if (bandsType == null || bandMapType == null)
                {
                    asAboveAvailable = false;
                    return;
                }

                abBandedFunc = CreateStaticDelegate<Func<Map, bool>>(bandsType, "Banded", typeof(Map));
                abCompOfMethod = AccessTools.Method(bandsType, "CompOf", new[] { typeof(Map) });
                abLevelOfFunc = CreateStaticDelegate<Func<Map, IntVec3, int>>(bandsType, "LevelOf", typeof(Map), typeof(IntVec3));
                abInGutterFunc = CreateStaticDelegate<Func<Map, IntVec3, bool>>(bandsType, "InGutter", typeof(Map), typeof(IntVec3));
                abBandOfMethod = AccessTools.Method(bandMapType, "BandOf", new[] { typeof(IntVec3) });
                abTranslateMethod = AccessTools.Method(bandMapType, "Translate", new[] { typeof(IntVec3), typeof(int) });
                abTryResolveVisibleBelowMethod = AccessTools.Method(
                    bandsType,
                    "TryResolveVisibleBelow",
                    new[] { typeof(Map), bandMapType, typeof(IntVec3), typeof(IntVec3).MakeByRefType(), typeof(int).MakeByRefType() });

                if (shaftType != null && solType != null)
                {
                    abShaftTrySolveMethod = AccessTools.Method(
                        shaftType,
                        "TrySolve",
                        new[] { typeof(Map), typeof(IntVec3), typeof(IntVec3), typeof(float), typeof(float), typeof(bool), solType.MakeByRefType() });
                }

                abStairsType = AccessTools.TypeByName("AsAboveSoBelow.Building_ABStairs2");
                abStairsCounterpartsProp = abStairsType != null ? AccessTools.Property(abStairsType, "Counterparts") : null;

                asAboveAvailable = abBandedFunc != null && abCompOfMethod != null && abLevelOfFunc != null;
            }
            catch (Exception ex)
            {
                asAboveAvailable = false;
                TM_Log.Warning("ZLevels", $"[TM] As above, So below II reflection binding skipped: {ex.Message}");
            }
        }

        private static void BindMultiFloors()
        {
            try
            {
                Type prepatcherFieldsType = AccessTools.TypeByName("MultiFloors.PrepatcherFields");
                Type levelCompType = AccessTools.TypeByName("MultiFloors.MF_LevelMapComp");
                Type miscDefOfsType = AccessTools.TypeByName("MultiFloors.MiscDefOfs");
                if (prepatcherFieldsType == null || levelCompType == null)
                {
                    multiFloorsAvailable = false;
                    return;
                }

                mfGroundMapMethod = AccessTools.Method(prepatcherFieldsType, "GroundMap", new[] { typeof(Map) });
                mfLevelMethod = AccessTools.Method(prepatcherFieldsType, "Level", new[] { typeof(Map) });
                mfLevelMapCompMethod = AccessTools.Method(prepatcherFieldsType, "LevelMapComp", new[] { typeof(Map) });
                mfGetAllLevelMapsMethod = AccessTools.Method(levelCompType, "GetAllLevelMaps", new[] { typeof(Map) });

                if (miscDefOfsType != null)
                {
                    mfUpperLevelSettingsField = AccessTools.Field(miscDefOfsType, "MF_UpperLevelSettings");
                    if (mfUpperLevelSettingsField != null)
                    {
                        mfIsTransparentTerrainMethod = AccessTools.Method(
                            mfUpperLevelSettingsField.FieldType,
                            "IsTransparentTerrain",
                            new[] { typeof(TerrainDef) });
                    }
                }

                multiFloorsAvailable = mfGroundMapMethod != null;
            }
            catch (Exception ex)
            {
                multiFloorsAvailable = false;
                TM_Log.Warning("ZLevels", $"[TM] MultiFloors reflection binding skipped: {ex.Message}");
            }
        }

        private static void BindZLevelsLivingWorld()
        {
            try
            {
                Type zUtilsType = AccessTools.TypeByName("ZLevels.ZUtils");
                Type zManagerType = AccessTools.TypeByName("ZLevels.ZLevelsManager");
                if (zUtilsType == null || zManagerType == null)
                {
                    zLevelsLivingWorldAvailable = false;
                    return;
                }

                zllwTrackerProp = AccessTools.Property(zUtilsType, "ZTracker");
                zllwGetMainMapGroupIdMethod = AccessTools.Method(zManagerType, "GetMainMapGroupId", new[] { typeof(Map) });
                zllwGetZIndexForMethod = AccessTools.Method(zManagerType, "GetZIndexFor", new[] { typeof(Map) });
                zllwGetAllMapsMethod = AccessTools.Method(zManagerType, "GetAllMaps", new[] { typeof(PlanetTile) })
                    ?? AccessTools.Method(zManagerType, "GetAllMaps", new[] { typeof(int) });

                zLevelsLivingWorldAvailable = zllwTrackerProp != null && zllwGetMainMapGroupIdMethod != null;
            }
            catch (Exception ex)
            {
                zLevelsLivingWorldAvailable = false;
                TM_Log.Warning("ZLevels", $"[TM] Z-Levels: Living World reflection binding skipped: {ex.Message}");
            }
        }

        private static TDelegate CreateStaticDelegate<TDelegate>(Type owner, string methodName, params Type[] paramTypes)
            where TDelegate : Delegate
        {
            MethodInfo method = AccessTools.Method(owner, methodName, paramTypes);
            return method != null ? (TDelegate)Delegate.CreateDelegate(typeof(TDelegate), method, throwOnBindFailure: false) : null;
        }

        // ==================== Harmony Guard Application ====================

        private static readonly HashSet<string> AppliedPatchKeys = new HashSet<string>(StringComparer.Ordinal);

        [ThreadStatic]
        private static bool savedLaunchTargetActive;
        [ThreadStatic]
        private static Vector3 savedLaunchOrigin;
        [ThreadStatic]
        private static LocalTargetInfo savedLaunchTarget;

        private static void ApplyHarmonyGuards()
        {
            var harmony = new Harmony(HarmonyId);
            int patchedCount = 0;

            // 1. True Levels (3827919030)
            if (trueLevelsAvailable)
            {
                Type topFloorPatchType = AccessTools.TypeByName("TrueLevels.ShellsFromAbove+AShellIsSentToTheTopFloor");
                MethodInfo topFloorPrefix = topFloorPatchType != null ? AccessTools.Method(topFloorPatchType, "Prefix") : null;
                if (PatchOnce(harmony, "TL_ShellsFromAbove", topFloorPrefix, prefix: nameof(ShellsFromAbove_GuardPrefix)))
                    patchedCount++;

                MethodInfo projLaunch = AccessTools.Method(typeof(Projectile), "Launch", new[]
                {
                    typeof(Thing), typeof(Vector3), typeof(LocalTargetInfo), typeof(LocalTargetInfo),
                    typeof(ProjectileHitFlags), typeof(bool), typeof(Thing), typeof(ThingDef)
                });
                if (projLaunch != null && AppliedPatchKeys.Add("TL_ProjectileLaunchBracket"))
                {
                    var beforeTl = new HarmonyMethod(typeof(TrueLevelsCompat), nameof(ProjectileLaunch_CaptureBeforeTrueLevels_Prefix))
                    {
                        priority = Priority.First,
                        before = new[] { TrueLevelsHarmonyId }
                    };
                    var afterTl = new HarmonyMethod(typeof(TrueLevelsCompat), nameof(ProjectileLaunch_RestoreAfterTrueLevels_Prefix))
                    {
                        priority = Priority.Last,
                        after = new[] { TrueLevelsHarmonyId }
                    };
                    harmony.Patch(projLaunch, prefix: beforeTl);
                    harmony.Patch(projLaunch, prefix: afterTl);
                    patchedCount++;
                }

                Type breakRoofPatchType = AccessTools.TypeByName("TrueLevels.ShellsBreakRoofs+AShellBreaksTheRoofItLandsOn");
                MethodInfo breakRoofPrefix = breakRoofPatchType != null ? AccessTools.Method(breakRoofPatchType, "Prefix") : null;
                if (PatchOnce(harmony, "TL_ShellsBreakRoofs", breakRoofPrefix, prefix: nameof(ShellsBreakRoofs_GuardPrefix)))
                    patchedCount++;
            }

            // 2. RimLayers (3823557965)
            if (rimLayersAvailable)
            {
                Type shotProfilesType = AccessTools.TypeByName("RimLayers.Combat.ShotProfiles");
                if (shotProfilesType != null)
                {
                    MethodInfo curvedDefMethod = AccessTools.Method(shotProfilesType, "Curved", new[] { typeof(ThingDef) });
                    if (PatchOnce(harmony, "RL_ShotProfiles_CurvedDef", curvedDefMethod, prefix: nameof(RimLayers_ShotProfilesCurvedDef_Prefix)))
                        patchedCount++;

                    MethodInfo overheadVerbMethod = AccessTools.Method(shotProfilesType, "Overhead", new[] { typeof(Verb) });
                    if (PatchOnce(harmony, "RL_ShotProfiles_OverheadVerb", overheadVerbMethod, prefix: nameof(RimLayers_ShotProfilesOverheadVerb_Prefix)))
                        patchedCount++;
                }

                Type shootLinePatchType = AccessTools.TypeByName("RimLayers.Combat.LayerShootLinePatch");
                MethodInfo rlShootLinePrefix = shootLinePatchType != null ? AccessTools.Method(shootLinePatchType, "Prefix") : null;
                if (PatchOnce(harmony, "RL_LayerShootLinePatch", rlShootLinePrefix, prefix: nameof(RimLayers_LayerShootLinePatch_GuardPrefix)))
                    patchedCount++;
            }

            // 3. dd.Logical Floors (3813239016)
            if (ddLogicalFloorsAvailable)
            {
                Type crossImpactType = AccessTools.TypeByName("LogicalFloors.CrossFlightImpact");
                MethodInfo crossImpactPrefix = crossImpactType != null ? AccessTools.Method(crossImpactType, "Prefix") : null;
                if (PatchOnce(harmony, "DDLF_CrossFlightImpact", crossImpactPrefix, prefix: nameof(DdLogicalFloors_CrossFlightImpact_GuardPrefix)))
                    patchedCount++;

                Type crossShootLineType = AccessTools.TypeByName("LogicalFloors.CrossFloorShootLine");
                MethodInfo crossShootLinePrefix = crossShootLineType != null ? AccessTools.Method(crossShootLineType, "Prefix") : null;
                if (PatchOnce(harmony, "DDLF_CrossFloorShootLine", crossShootLinePrefix, prefix: nameof(DdLogicalFloors_CrossFloorShootLine_GuardPrefix)))
                    patchedCount++;

                MethodInfo impactSomething = AccessTools.Method(typeof(Projectile), "ImpactSomething");
                if (impactSomething != null && AppliedPatchKeys.Add("DDLF_ImpactSomethingScope"))
                {
                    harmony.Patch(
                        impactSomething,
                        prefix: new HarmonyMethod(typeof(TrueLevelsCompat), nameof(DdLogicalFloors_ImpactSomethingScope_Prefix)) { priority = Priority.Low },
                        finalizer: new HarmonyMethod(typeof(TrueLevelsCompat), nameof(DdLogicalFloors_ImpactSomethingScope_Finalizer)));
                    patchedCount++;
                }
            }

            // 4. DeepRim Z-Levels (3836028077)
            if (deepRimAvailable)
            {
                Type drLaunchPatchType = AccessTools.TypeByName("ZLevels.Patch_Projectile_Launch");
                MethodInfo drLaunchPostfix = drLaunchPatchType != null ? AccessTools.Method(drLaunchPatchType, "Postfix") : null;
                if (PatchOnce(harmony, "DR_PatchProjectileLaunch", drLaunchPostfix, prefix: nameof(DeepRim_PatchProjectileLaunch_GuardPrefix)))
                    patchedCount++;

                Type drPolicyType = AccessTools.TypeByName("ZLevels.ZDownShotPolicy");
                MethodInfo drWeaponProblem = drPolicyType != null ? AccessTools.Method(drPolicyType, "WeaponProblem", new[] { typeof(Verb) }) : null;
                if (PatchOnce(harmony, "DR_WeaponProblem", drWeaponProblem, prefix: nameof(DeepRim_WeaponProblem_GuardPrefix)))
                    patchedCount++;
            }

            // 5. As above, So below II (3776015553)
            if (asAboveAvailable)
            {
                Type abShaftType = AccessTools.TypeByName("AsAboveSoBelow.ABShaft");
                MethodInfo abIsOverhead = abShaftType != null ? AccessTools.Method(abShaftType, "IsOverheadFire", new[] { typeof(Verb) }) : null;
                if (PatchOnce(harmony, "AB2_IsOverheadFire", abIsOverhead, prefix: nameof(AsAbove_IsOverheadFire_GuardPrefix)))
                    patchedCount++;

                if (abStairsType != null)
                {
                    MethodInfo abStairsSpawn = AccessTools.Method(abStairsType, "SpawnSetup", new[] { typeof(Map), typeof(bool) });
                    if (PatchOnce(harmony, "AB2_StairsSpawn", abStairsSpawn, postfix: nameof(AsAbove_StairsChanged_Postfix)))
                        patchedCount++;

                    MethodInfo abStairsDespawn = AccessTools.Method(abStairsType, "DeSpawn", new[] { typeof(DestroyMode) });
                    if (PatchOnce(harmony, "AB2_StairsDespawn", abStairsDespawn, prefix: nameof(AsAbove_StairsDeSpawn_Prefix)))
                        patchedCount++;
                }
            }

            if (patchedCount > 0 || AppliedPatchKeys.Count > 0)
            {
                patchesApplied = true;
            }
        }

        private static bool PatchOnce(Harmony harmony, string key, MethodInfo target, string prefix = null, string postfix = null)
        {
            if (target == null || !AppliedPatchKeys.Add(key))
                return false;
            try
            {
                HarmonyMethod pre = prefix != null ? new HarmonyMethod(typeof(TrueLevelsCompat), prefix) : null;
                HarmonyMethod post = postfix != null ? new HarmonyMethod(typeof(TrueLevelsCompat), postfix) : null;
                harmony.Patch(target, prefix: pre, postfix: post);
                return true;
            }
            catch (Exception ex)
            {
                AppliedPatchKeys.Remove(key);
                TM_Log.Warning("ZLevels", $"[TM] Z-Level guard {key} skipped: {ex.Message}");
                return false;
            }
        }

        // ==================== Classification Helpers ====================

        /// <summary>
        /// Returns true for local/caster-aimed ability carriers and flying pawn leaps that use
        /// <c>flyOverhead = true</c> solely to bypass mid-flight obstacle collision on the active floor.
        /// Returns false for genuine mortar shells (including RWoM Aether / 60mm mortar shells) and
        /// sky-only orbital/storm strikes (<see cref="AbilityImpactRoofPolicy.IsSkyOnlyTypeOrDef"/>).
        /// </summary>
        public static bool ShouldBypassSkyShellRedirect(Projectile projectile)
        {
            if (projectile == null)
                return false;

            if (projectile is AetherFlow.Projectile_AetherShell)
                return false;

            Type projType = projectile.GetType();
            string defName = projectile.def?.defName;

            if (AbilityImpactRoofPolicy.IsSkyOnlyTypeOrDef(projType, defName))
                return false;

            if (projectile is Projectile_AbilityBase)
                return true;

            if (projectile.def is ProjectileDef_Ability)
                return true;

            if (projectile is FlyingObject)
                return true;

            string ns = projType.Namespace;
            if (!string.IsNullOrEmpty(ns) && (ns == "TorannMagic" || ns.StartsWith("TorannMagic.", StringComparison.Ordinal)))
            {
                if (string.IsNullOrEmpty(defName) || !defName.StartsWith("Bullet_Shell_", StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        public static bool ShouldBypassSkyShellRedirectDef(ThingDef projectileDef)
        {
            if (projectileDef == null)
                return false;

            Type projType = projectileDef.thingClass;
            string defName = projectileDef.defName;

            if (projType != null && typeof(AetherFlow.Projectile_AetherShell).IsAssignableFrom(projType))
                return false;

            if (AbilityImpactRoofPolicy.IsSkyOnlyTypeOrDef(projType, defName))
                return false;

            if (projectileDef is ProjectileDef_Ability)
                return true;

            if (projType != null)
            {
                if (typeof(Projectile_AbilityBase).IsAssignableFrom(projType) || typeof(FlyingObject).IsAssignableFrom(projType))
                    return true;

                string ns = projType.Namespace;
                if (!string.IsNullOrEmpty(ns) && (ns == "TorannMagic" || ns.StartsWith("TorannMagic.", StringComparison.Ordinal)))
                {
                    if (string.IsNullOrEmpty(defName) || !defName.StartsWith("Bullet_Shell_", StringComparison.Ordinal))
                        return true;
                }
            }

            return false;
        }

        public static bool IsLocalMagicAbilityVerb(Verb verb)
        {
            if (verb == null)
                return false;
            if (verb is Verb_UseAbility)
            {
                ThingDef proj = verb.verbProps?.defaultProjectile;
                return proj == null || ShouldBypassSkyShellRedirectDef(proj);
            }
            return verb.verbProps?.defaultProjectile != null && ShouldBypassSkyShellRedirectDef(verb.verbProps.defaultProjectile);
        }

        // ==================== 1. True Levels Guard Callbacks ====================

        public static void ProjectileLaunch_CaptureBeforeTrueLevels_Prefix(Projectile __instance, Vector3 origin, LocalTargetInfo usedTarget)
        {
            if (ShouldBypassSkyShellRedirect(__instance))
            {
                savedLaunchTargetActive = true;
                savedLaunchOrigin = origin;
                savedLaunchTarget = usedTarget;
            }
            else
            {
                savedLaunchTargetActive = false;
            }
        }

        public static void ProjectileLaunch_RestoreAfterTrueLevels_Prefix(Projectile __instance, ref Vector3 origin, ref LocalTargetInfo usedTarget)
        {
            if (!savedLaunchTargetActive)
                return;
            savedLaunchTargetActive = false;
            origin = savedLaunchOrigin;
            usedTarget = savedLaunchTarget;
            TryHandleAbilityProjectileLaunch(__instance, ref origin, ref usedTarget);
        }

        // Static target methods: bind 0th argument via __0, NEVER __instance!
        public static bool ShellsFromAbove_GuardPrefix(Projectile __0, ref Vector3 origin, ref LocalTargetInfo usedTarget)
        {
            if (TryHandleAbilityProjectileLaunch(__0, ref origin, ref usedTarget))
                return false;
            return true;
        }

        public static bool ShellsBreakRoofs_GuardPrefix(Projectile __0)
        {
            if (ShouldBypassSkyShellRedirect(__0))
                return false;
            return true;
        }

        public static bool TryHandleAbilityProjectileLaunch(Projectile projectile, ref Vector3 origin, ref LocalTargetInfo usedTarget)
        {
            if (!ShouldBypassSkyShellRedirect(projectile))
                return false;

            Map map = projectile.Map;
            if (map != null && usedTarget.IsValid && HasMapLevels(map))
            {
                if (!usedTarget.HasThing && usedTarget.Cell.InBounds(map) && IsOpenAirTerrain(map, usedTarget.Cell))
                {
                    IntVec3 below = SeenThroughOpenAir(map, usedTarget.Cell);
                    if (below.IsValid && below != usedTarget.Cell && below.InBounds(map))
                    {
                        usedTarget = new LocalTargetInfo(below);
                    }
                }

                IntVec3 originCell = origin.ToIntVec3();
                IntVec3 targetCell = usedTarget.Cell;
                if (originCell.InBounds(map) && targetCell.InBounds(map)
                    && AreOnDifferentLevels(map, originCell, targetCell, out _, out _))
                {
                    IntVec3 projectedOrigin = ProjectedOntoLevelOf(map, originCell, targetCell);
                    origin.z += projectedOrigin.z - originCell.z;
                }
            }

            return true;
        }

        // ==================== 2. RimLayers Guard Callbacks ====================

        public static bool RimLayers_ShotProfilesCurvedDef_Prefix(ThingDef __0, ref bool __result)
        {
            if (ShouldBypassSkyShellRedirectDef(__0))
            {
                __result = false;
                return false;
            }
            return true;
        }

        public static bool RimLayers_ShotProfilesOverheadVerb_Prefix(Verb __0, ref bool __result)
        {
            if (IsLocalMagicAbilityVerb(__0))
            {
                __result = false;
                return false;
            }
            return true;
        }

        // RimLayers.Combat.LayerShootLinePatch.Prefix(Verb __instance, IntVec3 root, LocalTargetInfo targ, bool ignoreRange, ref ShootLine resultingLine, ref bool __result)
        public static bool RimLayers_LayerShootLinePatch_GuardPrefix(
            Verb __0,
            IntVec3 __1,
            LocalTargetInfo __2,
            bool __3,
            ref ShootLine __4,
            ref bool __5,
            ref bool __result)
        {
            if (!(__0 is Verb_UseAbility) || __0.verbProps == null || __0.verbProps.IsMeleeAttack || __0.EffectiveRange <= 1.42f)
                return true;

            Map map = __0.caster?.Map;
            if (map == null || !TryGetRimLayersComp(map, out object rlComp))
                return true;

            if (!TryDecodeRimLayersCell(rlComp, __1, out int layerA, out _, out _)
                || !TryDecodeRimLayersCell(rlComp, __2.Cell, out int layerB, out _, out _)
                || layerA == layerB)
            {
                // Same-layer cast: let vanilla TryFindShootLineFromTo run directly without RimLayers' Verb_LaunchProjectile rejection!
                __result = true;
                return false;
            }

            if (__0.verbProps.mustCastOnOpenGround
                && (!__2.Cell.Standable(map) || map.thingGrid.CellContains(__2.Cell, ThingCategory.Pawn)))
            {
                __5 = false;
                __result = false;
                return false;
            }

            if (rlCombatProp != null && rlSolveWeaponMethod != null && rlFireSolutionPossibleProp != null)
            {
                try
                {
                    object combat = rlCombatProp.GetValue(rlComp);
                    if (combat != null)
                    {
                        object fireSol = rlSolveWeaponMethod.Invoke(combat, new object[] { __0.caster, __1, __2, __0, __3 });
                        bool possible = fireSol != null && (bool)rlFireSolutionPossibleProp.GetValue(fireSol);
                        __4 = new ShootLine(__1, __2.Cell);
                        __5 = possible;
                        __result = false;
                        return false;
                    }
                }
                catch
                {
                }
            }

            return true;
        }

        // ==================== 3. dd.Logical Floors Guard Callbacks ====================

        // LogicalFloors.CrossFlightImpact.Prefix(Projectile __instance)
        public static bool DdLogicalFloors_CrossFlightImpact_GuardPrefix(Projectile __0, ref bool __result)
        {
            if (!ShouldBypassSkyShellRedirect(__0))
                return true;

            try
            {
                Map map = __0.Map;
                if (map != null && ddlfHasUpperFunc != null && ddlfHasUpperFunc(map))
                {
                    int destFloor = ddlfFloorOfThingFunc != null ? ddlfFloorOfThingFunc(__0) : 0;
                    if (ddlfFlightsContainsFunc != null && ddlfFlightsContainsFunc(__0) && ddlfFlightsFloorsOfMethod != null)
                    {
                        object[] args = { __0, 0, 0 };
                        ddlfFlightsFloorsOfMethod.Invoke(null, args);
                        destFloor = (int)args[2];
                    }
                    else if (ddlfFloorOfThingFunc != null)
                    {
                        try
                        {
                            Thing launcher = __0.Launcher;
                            if (launcher != null && launcher.Map == map)
                                destFloor = ddlfFloorOfThingFunc(launcher);
                        }
                        catch
                        {
                        }
                    }

                    if (ddlfFlightsMoveAction != null)
                        ddlfFlightsMoveAction(__0, destFloor);
                    else
                        ddlfSetThingFloorAction?.Invoke(__0, destFloor);

                    if (ddlfProjectileUsedTargetField != null && ddlfFloorOfThingFunc != null)
                    {
                        try
                        {
                            var used = (LocalTargetInfo)ddlfProjectileUsedTargetField.GetValue(__0);
                            if (used.HasThing && used.Thing.Spawned && ddlfFloorOfThingFunc(used.Thing) != destFloor)
                            {
                                ddlfProjectileUsedTargetField.SetValue(__0, new LocalTargetInfo(used.Cell));
                            }
                        }
                        catch
                        {
                        }
                    }
                }
            }
            catch
            {
            }

            __result = true;
            return false;
        }

        public static void DdLogicalFloors_ImpactSomethingScope_Prefix(Projectile __instance, out IDisposable __state)
        {
            __state = null;
            if (!ddLogicalFloorsAvailable || __instance?.Map == null || ddlfEnterThingScopeFunc == null)
                return;
            if (!ShouldBypassSkyShellRedirect(__instance))
                return;
            try
            {
                if (ddlfHasUpperFunc != null && ddlfHasUpperFunc(__instance.Map))
                {
                    __state = ddlfEnterThingScopeFunc(__instance);
                }
            }
            catch
            {
                __state = null;
            }
        }

        public static Exception DdLogicalFloors_ImpactSomethingScope_Finalizer(Exception __exception, IDisposable __state)
        {
            try
            {
                __state?.Dispose();
            }
            catch
            {
            }
            return __exception;
        }

        // LogicalFloors.CrossFloorShootLine.Prefix(Verb __instance, IntVec3 root, LocalTargetInfo targ, ...)
        public static bool DdLogicalFloors_CrossFloorShootLine_GuardPrefix(Verb __0, LocalTargetInfo __2, ref bool __result)
        {
            // Prevent dd.Logical Floors from treating indoor no-LoS RWoM spells (flyOverhead=true) as blocked indoor mortars!
            if (IsLocalMagicAbilityVerb(__0) && __0?.verbProps != null && !__0.verbProps.requireLineOfSight)
            {
                Thing caster = __0.caster;
                Map map = caster?.Map;
                if (map != null && ddlfHasUpperFunc != null && ddlfHasUpperFunc(map) && ddlfFloorOfThingFunc != null)
                {
                    int casterFloor = ddlfFloorOfThingFunc(caster);
                    int targetFloor = __2.HasThing
                        ? ddlfFloorOfThingFunc(__2.Thing)
                        : (ddlfCellFloorFunc != null ? ddlfCellFloorFunc(map, casterFloor, __2.Cell) : casterFloor);
                    if (casterFloor == targetFloor)
                    {
                        // Run vanilla TryFindShootLineFromTo on the caster's floor without indoor-mortar rejection.
                        __result = true;
                        return false;
                    }
                }
            }
            return true;
        }

        // ==================== 4. DeepRim Z-Levels Guard Callbacks ====================

        // ZLevels.Patch_Projectile_Launch.Postfix(Projectile __instance, LocalTargetInfo usedTarget, LocalTargetInfo intendedTarget, ProjectileHitFlags hitFlags, ref Vector3 ___origin, ref Vector3 ___destination, ...)
        // Note: on a static target method, ___origin / ___destination are positional parameters __4 and __5 (NOT fields on Patch_Projectile_Launch)!
        public static bool DeepRim_PatchProjectileLaunch_GuardPrefix(
            Projectile __0,
            ref Vector3 __4,
            ref Vector3 __5)
        {
            if (!ShouldBypassSkyShellRedirect(__0))
                return true;

            Map map = __0?.Map;
            if (map == null || !TryGetDeepRimLayout(map, out object layout))
                return true;

            try
            {
                // If DeepRim already registered a 3D ballistic ZCombatFlight for this projectile, let DeepRim finish setting it up.
                if (drCombatForMethod != null && drCombatReadyProp != null && drCombatProjectilesProp != null && drProjectilesFindMethod != null)
                {
                    object combatComp = drCombatForMethod.Invoke(null, new object[] { map });
                    if (combatComp != null && (bool)drCombatReadyProp.GetValue(combatComp))
                    {
                        object projRegistry = drCombatProjectilesProp.GetValue(combatComp);
                        if (projRegistry != null && drProjectilesFindMethod.Invoke(projRegistry, new object[] { __0 }) != null)
                        {
                            return true;
                        }
                    }
                }

                // Local / ability carrier without a pre-registered ballistic flight: do NOT redirect to TryTop (the top roof)!
                // If origin and destination sit on different Z-bands, project origin onto destination's band so it never crosses VoidGap.
                IntVec3 origCell = new IntVec3(__4);
                IntVec3 destCell = new IntVec3(__5);
                if (TryGetDeepRimLevel(layout, origCell, out int origLevel)
                    && TryGetDeepRimLevel(layout, destCell, out int destLevel)
                    && origLevel != destLevel
                    && drProjectionMethod != null)
                {
                    IntVec3 projected = (IntVec3)drProjectionMethod.Invoke(null, new object[] { layout, origCell, destLevel });
                    if (projected.IsValid && projected.InBounds(map))
                    {
                        __4.z += projected.z - origCell.z;
                    }
                }

                return false;
            }
            catch
            {
                return true;
            }
        }

        // ZLevels.ZDownShotPolicy.WeaponProblem(Verb verb)
        public static bool DeepRim_WeaponProblem_GuardPrefix(Verb __0, ref string __result)
        {
            if (__0 is Verb_UseAbility && __0.Caster != null && __0.Caster.Spawned && __0.verbProps != null && !__0.verbProps.IsMeleeAttack)
            {
                __result = null;
                return false;
            }
            return true;
        }

        // ==================== 5. As above, So below II Guard Callbacks ====================

        // AsAboveSoBelow.ABShaft.IsOverheadFire(Verb verb)
        public static bool AsAbove_IsOverheadFire_GuardPrefix(Verb __0, ref bool __result)
        {
            if (IsLocalMagicAbilityVerb(__0) && __0?.verbProps != null && __0.verbProps.requireLineOfSight)
            {
                __result = false;
                return false;
            }
            return true;
        }

        // AsAboveSoBelow.Building_ABStairs2.SpawnSetup(Map, bool) / DeSpawn(DestroyMode)
        public static void AsAbove_StairsChanged_Postfix(Building __instance)
        {
            Map map = __instance?.Map;
            if (map != null)
            {
                AetherFlow.MapComponent_AetherFlow.For(map)?.MarkPipeNetworksDirty();
            }
        }

        public static void AsAbove_StairsDeSpawn_Prefix(Building __instance)
        {
            Map map = __instance?.Map;
            if (map != null)
            {
                AetherFlow.MapComponent_AetherFlow.For(map)?.MarkPipeNetworksDirty();
            }
        }

        /// <summary>
        /// Appends occupied cells of any linked cross-floor riser endpoints (currently
        /// As above, So below II <c>Building_ABStairs2.Counterparts</c>) connected to <paramref name="cell"/>.
        /// </summary>
        public static bool TryAppendCrossFloorRiserCells(Map map, IntVec3 cell, List<IntVec3> destination)
        {
            if (map == null || destination == null || !cell.IsValid || !cell.InBounds(map))
                return false;
            EnsureInitialized();
            if (!HasAsAboveBands(map) || abStairsType == null || abStairsCounterpartsProp == null || map.thingGrid == null)
                return false;

            bool added = false;
            try
            {
                List<Thing> things = map.thingGrid.ThingsListAtFast(cell);
                if (things == null) return false;
                for (int i = 0; i < things.Count; i++)
                {
                    Thing t = things[i];
                    if (t == null || !abStairsType.IsInstanceOfType(t)) continue;
                    if (abStairsCounterpartsProp.GetValue(t) is not IEnumerable counterparts) continue;
                    foreach (object cpObj in counterparts)
                    {
                        if (cpObj is not Building cp || !cp.Spawned || cp.Destroyed || cp.Map != map) continue;
                        CellRect rect = cp.OccupiedRect();
                        for (int z = rect.minZ; z <= rect.maxZ; z++)
                        {
                            for (int x = rect.minX; x <= rect.maxX; x++)
                            {
                                IntVec3 rc = new IntVec3(x, 0, z);
                                if (rc != cell && rc.InBounds(map))
                                {
                                    destination.Add(rc);
                                    added = true;
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
            }
            return added;
        }

        // ==================== Unified Single-Map Z-Level Queries ====================

        private static bool HasTrueLevelsOnMap(Map map)
        {
            return map != null && trueLevelsAvailable && tlHasLevelsFunc != null && tlHasLevelsFunc(map);
        }

        private static bool TryGetRimLayersComp(Map map, out object comp)
        {
            comp = null;
            if (map == null || !rimLayersAvailable || rlForMethod == null || rlManagedProp == null)
                return false;
            try
            {
                object c = rlForMethod.Invoke(null, new object[] { map });
                if (c != null && (bool)rlManagedProp.GetValue(c))
                {
                    comp = c;
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }

        private static bool TryDecodeRimLayersCell(object rlComp, IntVec3 cell, out int layerId, out int localX, out int localZ)
        {
            layerId = 0;
            localX = cell.x;
            localZ = cell.z;
            if (rlComp == null || rlTryDecodeMethod == null)
                return false;
            try
            {
                object[] args = { cell, null };
                if ((bool)rlTryDecodeMethod.Invoke(rlComp, args) && args[1] != null)
                {
                    object lc = args[1];
                    layerId = (int)rlLayerCellLayerIdProp.GetValue(lc);
                    localX = (int)rlLayerCellXProp.GetValue(lc);
                    localZ = (int)rlLayerCellZProp.GetValue(lc);
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }

        private static bool TryGetDeepRimLayout(Map map, out object layout)
        {
            layout = null;
            if (map == null || !deepRimAvailable || drLayoutOfMethod == null)
                return false;
            try
            {
                layout = drLayoutOfMethod.Invoke(null, new object[] { map });
                return layout != null;
            }
            catch
            {
                // Fallback if Current.Game.components is uninitialized in headless/transitional states:
                // inspect map.GetComponent<ZIsolationMapComponent>() directly via ZIsolation.For(map).
                if (drIsolationForMethod != null && drIsoReadyProp != null && drIsoLayoutProp != null)
                {
                    try
                    {
                        object isoComp = drIsolationForMethod.Invoke(null, new object[] { map });
                        if (isoComp != null && (bool)drIsoReadyProp.GetValue(isoComp))
                        {
                            layout = drIsoLayoutProp.GetValue(isoComp);
                            return layout != null;
                        }
                    }
                    catch
                    {
                    }
                }
                layout = null;
                return false;
            }
        }

        private static bool TryGetDeepRimLevel(object layout, IntVec3 cell, out int level)
        {
            level = int.MinValue;
            if (layout == null || drLevelCellCtor == null || drLevelOfCellMethod == null)
                return false;
            try
            {
                object lc = drLevelCellCtor.Invoke(new object[] { cell.x, cell.z });
                object boxedNullable = drLevelOfCellMethod.Invoke(layout, new object[] { lc });
                if (boxedNullable is int lvl)
                {
                    level = lvl;
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }

        private static bool HasAsAboveBands(Map map)
        {
            return map != null && asAboveAvailable && abBandedFunc != null && abBandedFunc(map);
        }

        /// <summary>
        /// True when <paramref name="map"/> uses Z-band coordinate partitioning across multiple vertical levels
        /// (True Levels, RimLayers, DeepRim Z-Levels, or As above, So below II).
        /// </summary>
        public static bool HasMapLevels(Map map)
        {
            if (map == null)
                return false;
            EnsureInitialized();
            return HasTrueLevelsOnMap(map)
                || TryGetRimLayersComp(map, out _)
                || TryGetDeepRimLayout(map, out _)
                || HasAsAboveBands(map);
        }

        /// <summary>
        /// Returns the vertical level index of <paramref name="cell"/> on a Z-band map, or <c>int.MinValue</c>
        /// if <paramref name="cell"/> lies inside an invalid inter-band gutter/void strip.
        /// </summary>
        public static int LevelOf(Map map, IntVec3 cell)
        {
            if (map == null)
                return 0;
            EnsureInitialized();

            if (HasTrueLevelsOnMap(map))
                return tlLevelOfFunc(cell, map);

            if (TryGetRimLayersComp(map, out object rlComp))
            {
                if (!TryDecodeRimLayersCell(rlComp, cell, out int layerId, out _, out _))
                    return int.MinValue;
                if (rlElevationMethod != null)
                {
                    try { return (int)rlElevationMethod.Invoke(rlComp, new object[] { layerId }); }
                    catch { }
                }
                return layerId;
            }

            if (TryGetDeepRimLayout(map, out object drLayout))
            {
                return TryGetDeepRimLevel(drLayout, cell, out int drLvl) ? drLvl : int.MinValue;
            }

            if (HasAsAboveBands(map))
            {
                if (abInGutterFunc != null && abInGutterFunc(map, cell))
                    return int.MinValue;
                return abLevelOfFunc(map, cell);
            }

            return 0;
        }

        public static bool AreOnDifferentLevels(Map map, IntVec3 a, IntVec3 b, out int levelA, out int levelB)
        {
            levelA = 0;
            levelB = 0;
            if (map == null || !a.IsValid || !b.IsValid || !a.InBounds(map) || !b.InBounds(map) || !HasMapLevels(map))
                return false;

            levelA = LevelOf(map, a);
            levelB = LevelOf(map, b);
            if (levelA == int.MinValue || levelB == int.MinValue)
                return false;
            return levelA != levelB;
        }

        /// <summary>
        /// Checks whether two spawned <see cref="Thing"/>s occupy different floors on the same <see cref="Map"/>,
        /// covering both Z-band mods and <c>dd.Logical Floors</c> (where <c>Position</c> shares <c>(x, z)</c>).
        /// </summary>
        public static bool AreThingsOnDifferentLevels(Thing a, Thing b)
        {
            if (a == null || b == null || a.Map == null || a.Map != b.Map)
                return false;
            EnsureInitialized();
            Map map = a.Map;

            if (ddLogicalFloorsAvailable && ddlfHasUpperFunc != null && ddlfFloorOfThingFunc != null)
            {
                try
                {
                    if (ddlfHasUpperFunc(map))
                        return ddlfFloorOfThingFunc(a) != ddlfFloorOfThingFunc(b);
                }
                catch
                {
                }
            }

            return AreOnDifferentLevels(map, a.Position, b.Position, out _, out _);
        }

        public static bool AreOnSameValidLevel(Map map, IntVec3 a, IntVec3 b)
        {
            if (map == null || !HasMapLevels(map))
                return true;
            if (!a.IsValid || !b.IsValid || !a.InBounds(map) || !b.InBounds(map))
                return false;
            int levelA = LevelOf(map, a);
            int levelB = LevelOf(map, b);
            return levelA != int.MinValue && levelA == levelB;
        }

        public static IntVec3 ProjectedOntoLevelOf(Map map, IntVec3 cell, IntVec3 reference)
        {
            if (map == null)
                return cell;
            EnsureInitialized();

            if (HasTrueLevelsOnMap(map) && tlProjectedOntoLevelOfFunc != null)
                return tlProjectedOntoLevelOfFunc(cell, map, reference);

            if (TryGetRimLayersComp(map, out object rlComp))
            {
                if (TryDecodeRimLayersCell(rlComp, cell, out _, out int x, out int z)
                    && TryDecodeRimLayersCell(rlComp, reference, out int refLayerId, out _, out _))
                {
                    try
                    {
                        object targetLc = rlLayerCellCtor.Invoke(new object[] { refLayerId, x, z });
                        return (IntVec3)rlToStorageMethod.Invoke(rlComp, new object[] { targetLc });
                    }
                    catch
                    {
                    }
                }
                return cell;
            }

            if (TryGetDeepRimLayout(map, out object drLayout) && drProjectionMethod != null)
            {
                if (TryGetDeepRimLevel(drLayout, reference, out int refLevel))
                {
                    try
                    {
                        IntVec3 proj = (IntVec3)drProjectionMethod.Invoke(null, new object[] { drLayout, cell, refLevel });
                        if (proj.IsValid)
                            return proj;
                    }
                    catch
                    {
                    }
                }
                return cell;
            }

            if (HasAsAboveBands(map) && abCompOfMethod != null && abBandOfMethod != null && abTranslateMethod != null)
            {
                try
                {
                    object bandMap = abCompOfMethod.Invoke(null, new object[] { map });
                    if (bandMap != null)
                    {
                        int refBand = (int)abBandOfMethod.Invoke(bandMap, new object[] { reference });
                        return (IntVec3)abTranslateMethod.Invoke(bandMap, new object[] { cell, refBand });
                    }
                }
                catch
                {
                }
            }

            return cell;
        }

        public static IntVec3 SeenThroughOpenAir(Map map, IntVec3 cell)
        {
            if (map == null || !cell.IsValid || !cell.InBounds(map))
                return cell;
            EnsureInitialized();

            if (HasTrueLevelsOnMap(map) && tlSeenThroughOpenAirFunc != null)
                return tlSeenThroughOpenAirFunc(cell, map);

            if (TryGetRimLayersComp(map, out object rlComp) && rlAdjacentMethod != null && rlStructureProp != null && rlHasSurfaceMethod != null)
            {
                try
                {
                    object structure = rlStructureProp.GetValue(rlComp);
                    if (structure != null)
                    {
                        IntVec3 cur = cell;
                        for (int step = 0; step < 8; step++)
                        {
                            if ((bool)rlHasSurfaceMethod.Invoke(structure, new object[] { cur }))
                                return cur;
                            IntVec3 below = (IntVec3)rlAdjacentMethod.Invoke(rlComp, new object[] { cur, -1 });
                            if (!below.IsValid || !below.InBounds(map) || below == cur)
                                break;
                            cur = below;
                        }
                        return cur;
                    }
                }
                catch
                {
                }
            }

            if (TryGetDeepRimLayout(map, out object drLayout) && drProjectionMethod != null)
            {
                if (TryGetDeepRimLevel(drLayout, cell, out int startLvl))
                {
                    try
                    {
                        for (int lvl = startLvl - 1; lvl >= -4; lvl--)
                        {
                            IntVec3 below = (IntVec3)drProjectionMethod.Invoke(null, new object[] { drLayout, cell, lvl });
                            if (!below.IsValid || !below.InBounds(map))
                                continue;
                            if (!IsOpenAirTerrain(map, below))
                                return below;
                        }
                    }
                    catch
                    {
                    }
                }
            }

            if (HasAsAboveBands(map) && abCompOfMethod != null && abTryResolveVisibleBelowMethod != null)
            {
                try
                {
                    object bandMap = abCompOfMethod.Invoke(null, new object[] { map });
                    if (bandMap != null)
                    {
                        object[] args = { map, bandMap, cell, cell, 0 };
                        if ((bool)abTryResolveVisibleBelowMethod.Invoke(null, args))
                        {
                            IntVec3 below = (IntVec3)args[3];
                            if (below.IsValid && below.InBounds(map))
                                return below;
                        }
                    }
                }
                catch
                {
                }
            }

            return cell;
        }

        public static bool IsOpenAirTerrain(Map map, IntVec3 cell)
        {
            if (map?.terrainGrid?.topGrid == null || map.cellIndices.NumGridCells <= 0 || !cell.IsValid || !cell.InBounds(map))
                return false;
            TerrainDef terrain = map.terrainGrid.TerrainAt(cell);
            return terrain != null && SeeThroughOpenAirTerrainNames.Contains(terrain.defName);
        }

        public static bool IsDisallowedDeployCell(Map map, IntVec3 cell)
        {
            if (map == null || !cell.IsValid || !cell.InBounds(map))
                return true;

            EnsureInitialized();

            if (HasMapLevels(map) && LevelOf(map, cell) == int.MinValue)
                return true;

            if (map.terrainGrid?.topGrid != null && map.cellIndices.NumGridCells > 0)
            {
                TerrainDef terrain = map.terrainGrid.TerrainAt(cell);
                if (terrain != null)
                {
                    if (DisallowedOpenAirOrVoidTerrainNames.Contains(terrain.defName))
                        return true;

                    // MultiFloors custom planet-layer transparent void terrains
                    if (multiFloorsAvailable && mfUpperLevelSettingsField != null && mfIsTransparentTerrainMethod != null)
                    {
                        try
                        {
                            object settingsDef = mfUpperLevelSettingsField.GetValue(null);
                            if (settingsDef != null && (bool)mfIsTransparentTerrainMethod.Invoke(settingsDef, new object[] { terrain }))
                                return true;
                        }
                        catch
                        {
                        }
                    }
                }
            }

            // dd.Logical Floors: when casting on an above-ground floor (2F/3F/4F), reject unbuilt empty air outside the floor footprint
            if (ddLogicalFloorsAvailable && ddlfHasUpperFunc != null && ddlfFloorContextAtFunc != null
                && ddlfIsAboveGroundFunc != null && ddlfCellFloorFunc != null)
            {
                try
                {
                    if (ddlfHasUpperFunc(map))
                    {
                        int activeFloor = ddlfFloorContextAtFunc(map);
                        if (ddlfIsAboveGroundFunc(activeFloor) && ddlfCellFloorFunc(map, activeFloor, cell) != activeFloor)
                            return true;
                    }
                }
                catch
                {
                }
            }

            return false;
        }

        public static LocalTargetInfo ResolveLocationThroughOpenAir(Map map, LocalTargetInfo target)
        {
            if (map == null || !target.IsValid || target.HasThing || !HasMapLevels(map))
                return target;
            IntVec3 cell = target.Cell;
            if (!cell.InBounds(map) || !IsOpenAirTerrain(map, cell))
                return target;
            IntVec3 below = SeenThroughOpenAir(map, cell);
            return (below.IsValid && below != cell && below.InBounds(map)) ? new LocalTargetInfo(below) : target;
        }

        public static float HorizontalPlanDistance(Map map, IntVec3 a, IntVec3 b)
        {
            if (map != null && AreOnDifferentLevels(map, a, b, out _, out _))
            {
                if (HasTrueLevelsOnMap(map) && tlPlanDistanceFunc != null)
                    return tlPlanDistanceFunc(map, a, b);
                return (ProjectedOntoLevelOf(map, b, a) - a).LengthHorizontal;
            }
            return (a - b).LengthHorizontal;
        }

        public static float HorizontalPlanDistanceSquared(Map map, IntVec3 a, IntVec3 b)
        {
            if (map != null && AreOnDifferentLevels(map, a, b, out _, out _))
            {
                return (ProjectedOntoLevelOf(map, b, a) - a).LengthHorizontalSquared;
            }
            return (a - b).LengthHorizontalSquared;
        }

        public static bool HasCrossLevelLineOfSight(Map map, IntVec3 from, IntVec3 to)
        {
            if (map == null || !HasMapLevels(map))
                return false;

            if (HasTrueLevelsOnMap(map) && tlCrossLevelLoSFunc != null)
                return tlCrossLevelLoSFunc(map, from, to);

            if (TryGetRimLayersComp(map, out object rlComp) && rlCombatProp != null && rlSolveMethod != null && rlFireSolutionPossibleProp != null)
            {
                try
                {
                    Thing probe = FindAnySpawnedThingForProbe(map, from);
                    if (probe != null)
                    {
                        object combat = rlCombatProp.GetValue(rlComp);
                        if (combat != null)
                        {
                            object sol = rlSolveMethod.Invoke(combat, new object[]
                            {
                                probe, from, new LocalTargetInfo(to),
                                float.PositiveInfinity, 0f, true,
                                null, false, null
                            });
                            return sol != null && (bool)rlFireSolutionPossibleProp.GetValue(sol);
                        }
                    }
                }
                catch
                {
                }
            }

            if (TryGetDeepRimLayout(map, out object drLayout)
                && drLevelCellCtor != null && drRayTryCreateMethod != null && drGeometryClearMethod != null)
            {
                try
                {
                    object lcFrom = drLevelCellCtor.Invoke(new object[] { from.x, from.z });
                    object lcTo = drLevelCellCtor.Invoke(new object[] { to.x, to.z });
                    object[] rayArgs = { drLayout, lcFrom, lcTo, null };
                    if ((bool)drRayTryCreateMethod.Invoke(null, rayArgs) && rayArgs[3] != null)
                    {
                        return (bool)drGeometryClearMethod.Invoke(null, new object[] { map, drLayout, rayArgs[3], null, null, null });
                    }
                }
                catch
                {
                }
            }

            if (HasAsAboveBands(map) && abShaftTrySolveMethod != null)
            {
                try
                {
                    object[] args = { map, from, to, float.MaxValue, 0f, false, null };
                    return (bool)abShaftTrySolveMethod.Invoke(null, args);
                }
                catch
                {
                }
            }

            return false;
        }

        private static Thing FindAnySpawnedThingForProbe(Map map, IntVec3 preferredCell)
        {
            if (map.thingGrid != null && preferredCell.InBounds(map))
            {
                List<Thing> atCell = map.thingGrid.ThingsListAtFast(preferredCell);
                if (atCell != null)
                {
                    for (int i = 0; i < atCell.Count; i++)
                    {
                        if (atCell[i] != null && atCell[i].Spawned && atCell[i].Map == map)
                            return atCell[i];
                    }
                }
            }
            var pawns = map.mapPawns?.AllPawnsSpawned;
            if (pawns != null && pawns.Count > 0)
                return pawns[0];
            var allThings = map.listerThings?.AllThings;
            if (allThings != null)
            {
                for (int i = 0; i < allThings.Count; i++)
                {
                    if (allThings[i] != null && allThings[i].Spawned && allThings[i].Map == map)
                        return allThings[i];
                }
            }
            return null;
        }

        public static bool CanReachRange(Map map, IntVec3 root, IntVec3 targetCell, float maxRange, bool verbChecksLoSSeparately)
        {
            if (map != null && AreOnDifferentLevels(map, root, targetCell, out _, out _))
            {
                if (HorizontalPlanDistance(map, root, targetCell) >= maxRange)
                    return false;
                return verbChecksLoSSeparately || HasCrossLevelLineOfSight(map, root, targetCell);
            }
            return (root - targetCell).LengthHorizontal < maxRange;
        }

        public static bool CanBlinkFromTo(Map map, IntVec3 root, IntVec3 targetCell, float maxRange)
        {
            if (map != null && AreOnDifferentLevels(map, root, targetCell, out int levelA, out int levelB))
            {
                return Math.Abs(levelB - levelA) <= 1
                    && HorizontalPlanDistance(map, root, targetCell) < maxRange
                    && HasCrossLevelLineOfSight(map, root, targetCell);
            }
            return (root - targetCell).LengthHorizontal < maxRange;
        }

        // ==================== Multi-Map Floor Grouping (MultiFloors & Z-Levels: Living World) ====================

        public static Map TryGetMultiFloorsGroundMap(Map map)
        {
            if (map == null || !multiFloorsAvailable || mfGroundMapMethod == null)
                return null;
            try
            {
                return mfGroundMapMethod.Invoke(null, new object[] { map }) as Map;
            }
            catch
            {
                return null;
            }
        }

        public static bool AreSameColonyMultiFloorMaps(Map a, Map b)
        {
            if (a == null || b == null)
                return false;
            if (a == b)
                return true;

            EnsureInitialized();

            if (multiFloorsAvailable && mfGroundMapMethod != null)
            {
                try
                {
                    Map ga = (mfGroundMapMethod.Invoke(null, new object[] { a }) as Map) ?? a;
                    Map gb = (mfGroundMapMethod.Invoke(null, new object[] { b }) as Map) ?? b;
                    if (ga == gb)
                        return true;
                }
                catch
                {
                }
            }

            if (zLevelsLivingWorldAvailable && zllwTrackerProp != null && zllwGetMainMapGroupIdMethod != null)
            {
                try
                {
                    if (a.Tile == b.Tile)
                    {
                        object tracker = zllwTrackerProp.GetValue(null);
                        if (tracker != null)
                        {
                            object gidA = zllwGetMainMapGroupIdMethod.Invoke(tracker, new object[] { a });
                            object gidB = zllwGetMainMapGroupIdMethod.Invoke(tracker, new object[] { b });
                            if (gidA != null && gidA.Equals(gidB))
                                return true;
                        }
                    }
                }
                catch
                {
                }
            }

            return false;
        }

        public static IEnumerable<Map> GetLinkedColonyMaps(Map map)
        {
            if (map == null)
                yield break;

            EnsureInitialized();
            var yielded = new HashSet<Map> { map };

            if (multiFloorsAvailable && mfGroundMapMethod != null && mfLevelMapCompMethod != null && mfGetAllLevelMapsMethod != null)
            {
                IEnumerable<Map> mfMaps = null;
                try
                {
                    Map ground = (mfGroundMapMethod.Invoke(null, new object[] { map }) as Map) ?? map;
                    object comp = mfLevelMapCompMethod.Invoke(null, new object[] { ground });
                    mfMaps = comp != null ? mfGetAllLevelMapsMethod.Invoke(comp, new object[] { map }) as IEnumerable<Map> : null;
                }
                catch
                {
                }

                if (mfMaps != null)
                {
                    foreach (Map other in mfMaps)
                    {
                        if (other != null && yielded.Add(other))
                            yield return other;
                    }
                }
            }

            if (zLevelsLivingWorldAvailable && zllwTrackerProp != null && zllwGetAllMapsMethod != null)
            {
                IEnumerable allMaps = null;
                try
                {
                    object tracker = zllwTrackerProp.GetValue(null);
                    if (tracker != null && map.Tile.Valid)
                    {
                        ParameterInfo[] ps = zllwGetAllMapsMethod.GetParameters();
                        object arg = ps.Length == 1 && ps[0].ParameterType == typeof(int) ? (object)map.Tile.tileId : map.Tile;
                        allMaps = zllwGetAllMapsMethod.Invoke(tracker, new[] { arg }) as IEnumerable;
                    }
                }
                catch
                {
                }

                if (allMaps != null)
                {
                    foreach (object item in allMaps)
                    {
                        if (item is Map other && AreSameColonyMultiFloorMaps(map, other) && yielded.Add(other))
                            yield return other;
                    }
                }
            }
        }

        /// <summary>
        /// Resolves the planetary world tile and vertical floor offset (<c>&lt; 0</c> = underground/basement,
        /// <c>0</c> = ground surface, <c>&gt; 0</c> = upper floor) for multi-map floor mods.
        /// </summary>
        public static PlanetTile ResolveColonyGroundTile(Map map, out int relativeFloorLevel)
        {
            relativeFloorLevel = 0;
            if (map == null)
                return PlanetTile.Invalid;

            EnsureInitialized();
            PlanetTile tile = map.Tile;

            if (multiFloorsAvailable)
            {
                try
                {
                    if (mfLevelMethod != null)
                    {
                        object lvlObj = mfLevelMethod.Invoke(null, new object[] { map });
                        if (lvlObj is int mfLvl)
                            relativeFloorLevel = mfLvl;
                    }
                    if (!tile.Valid && mfGroundMapMethod != null)
                    {
                        Map ground = mfGroundMapMethod.Invoke(null, new object[] { map }) as Map;
                        if (ground != null && ground.Tile.Valid)
                            tile = ground.Tile;
                    }
                }
                catch
                {
                }
            }

            if (zLevelsLivingWorldAvailable && relativeFloorLevel == 0 && zllwTrackerProp != null && zllwGetZIndexForMethod != null)
            {
                try
                {
                    object tracker = zllwTrackerProp.GetValue(null);
                    if (tracker != null)
                    {
                        object zIdx = zllwGetZIndexForMethod.Invoke(tracker, new object[] { map });
                        if (zIdx is int zLvl)
                            relativeFloorLevel = zLvl;
                    }
                }
                catch
                {
                }
            }

            return tile;
        }
    }
}
