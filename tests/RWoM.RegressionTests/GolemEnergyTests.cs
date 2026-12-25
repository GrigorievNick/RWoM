using System.Reflection;
using System.Runtime.CompilerServices;
using RimWorld;
using TorannMagic;
using TorannMagic.Golems;
using Verse;
using Verse.AI;

namespace RWoM.RegressionTests;

internal static class GolemEnergyTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("GolemEnergy.UpgradedBatterySurvivesSaveLoad", SaveLoad);
        yield return new("GolemEnergy.ActivationUsesUpgradedCapacity", Activate);
        yield return new("GolemEnergy.LoadKeepsAwakeGolemsOwnEnergy", LoadKeepsEnergy);
        yield return new("GolemEnergy.LoadKeepsVesselEnergyAboveMaximum", LoadKeepsVesselEnergy);
        yield return new("GolemEnergy.WakingAfterLoadUsesWorkstationEnergy", WakeAfterLoad);
        yield return new("GolemLoad.KeepsWorkPrioritiesAndSkills", LoadKeepsWork);
        yield return new("GolemLoad.KeepsThreatResponse", LoadKeepsResponse);
        yield return new("GolemLoad.KeepsOrderToRest", LoadKeepsRestOrder);
        yield return new("GolemLoad.KeepsValidThreatTarget", LoadKeepsTarget);
        yield return new("GolemWake.FirstWakingAppliesDefaults", FirstWakingAppliesDefaults);
        yield return new("GolemWake.LaterWakingKeepsPlayerSettings", LaterWakingKeepsSettings);
        yield return new("GolemWake.WakingAddsOnlyNewWork", WakingAddsNewWork);
        yield return new("GolemWake.OlderSaveIsNotTreatedAsNew", OlderSaveKeepsSettings);
        yield return new("GolemWake.OlderSaveNeverAwakeGetsDefaults", OlderSaveNeverAwake);
        yield return new("GolemWindow.ShowsAndSetsThisGolemsWork", WindowSetsOwnWork);
        yield return new("GolemWindow.WorksBeforeFirstWaking", WindowBeforeFirstWaking);
        yield return new("GolemWindow.OlderLoadTurnsNothingOn", WindowAfterOlderLoad);
        yield return new("GolemWindow.OlderSaveNeverAwakeShowsDefaults", WindowOlderNeverAwake);
        yield return new("GolemWorkColumns.OneColumnPerWorkType", OneColumnPerWorkType);
        yield return new("GolemWorkColumns.WorkAndSettingsTabs", WorkAndSettingsTabs);
        yield return new("GolemWorkColumns.BlankWithoutTheWork", BlankWithoutWork);
        yield return new("GolemWorkColumns.NeverAwakeGolemKeepsPriority", ColumnBeforeFirstWaking);
        yield return new("GolemWorkColumns.HeaderChangesOnlyGolemsWithTheWork", HeaderChangesOnlyOwnWork);
        yield return new("GolemWorkColumns.PriorityDecidesWhatComesFirst", PriorityDecidesOrder);
        yield return new("GolemEnergy.LowPowerGolemKeepsWalkingHome", LowPowerWalking);
        yield return new("GolemEnergy.LowPowerUnreachableHomeKeepsGolemIntact", LowPowerUnreachable);
        yield return new("GolemEnergy.ImpossibleHomeKeepsEmergencyFlag", ImpossibleHome);
        yield return new("GolemEnergy.EmergencyCollapseAvoidsCrushingFurniture", CollapseCell);
        yield return new("GolemEnergy.ArrivalAtRestSpotStillDespawns", Arrival);
        foreach (TestCase test in GolemRechargeWakeTests.Cases()) yield return test;
    }

    // --- workshop #44: an out-of-energy golem must walk home, never collapse on
    // top of storage or furniture ---------------------------------------------

    private static int reachResult;
    private static bool InterceptCanReach(Pawn pawn, ref bool __result)
    {
        __result = reachResult == 0;
        return false;
    }

    private static void LowPowerWalking(RuntimeFixture fixture)
    {
        var despawnDef = new JobDef { defName = "JobDriver_GolemDespawn" };
        JobDef oldDespawn = TorannMagicDefOf.JobDriver_GolemDespawn;
        TorannMagicDefOf.JobDriver_GolemDespawn = despawnDef;
        try
        {
            using var world = new GolemWorld(fixture);
            var job = new Job { def = despawnDef, targetA = new IntVec3(10, 0, 10) };
            FleshStatTests.Set(world.Golem.jobs, "curJob", job);
            world.Comp.CompTick();
            Check.Equal(true, world.Golem.Spawned, "a walking low-power golem is not despawned mid-route");
            Check.Equal(true, world.Comp.shouldDespawn, "low power keeps the despawn intention");
            Check.Equal(false, world.Comp.despawnNow, "a reachable home never flags an emergency collapse");
            Check.Same(job, world.Golem.CurJob, "the in-progress walk home is not interrupted");
        }
        finally { TorannMagicDefOf.JobDriver_GolemDespawn = oldDespawn; }
    }

    private static void LowPowerUnreachable(RuntimeFixture fixture)
    {
        using var world = new GolemWorld(fixture);
        world.WithReachPatch(() =>
        {
            reachResult = 1; // no path to the rest spot exists right now
            world.Comp.CompTick();
        });
        Check.Equal(true, world.Golem.Spawned, "a blocked path never collapses the golem");
        Check.Equal(true, world.Comp.shouldDespawn, "the despawn intention survives while the home is blocked");
        Check.Equal(false, world.Comp.despawnNow, "a temporarily blocked home is not an emergency");
        Check.Equal(null, world.Golem.CurJob, "no forced job churn while the home is unreachable");
    }

    private static void ImpossibleHome(RuntimeFixture fixture)
    {
        using var world = new GolemWorld(fixture);
        world.Comp.dormantMap = null; // the rest spot lives on a forgotten map
        CallPrivate(world.Comp, "ShutdownGolemLowPower");
        Check.Equal(true, world.Comp.despawnNow, "a home that can never be reached still flags the emergency shutdown");
        Check.Equal(false, world.Comp.shouldDespawn, "no walk-home intention without a reachable home");
    }

    private static void CollapseCell(RuntimeFixture fixture)
    {
        using var world = new GolemWorld(fixture);
        var station = Blank<ThingDef>();
        station.category = ThingCategory.Building; station.size = new IntVec2(1, 1);
        IntVec3 Spot() => (IntVec3)CallPrivate(world.Comp, "SafeCollapseCell", world.Map, station);
        Check.Equal(new IntVec3(5, 0, 5), Spot(), "a clear cell collapses the golem exactly where it stands");
        world.PlaceEdifice(new IntVec3(5, 0, 5));
        var alternative = Spot();
        Check.Equal(true, alternative.IsValid, "a blocked cell redirects the emergency collapse");
        Check.Equal(true, alternative != new IntVec3(5, 0, 5), "the collapse never lands on the occupied cell");
        Check.Equal(true, alternative.Standable(world.Map), "the redirected collapse lands on a standable cell");
        Check.Equal(true, world.Map.edificeGrid[alternative] == null, "the redirected collapse lands on a clear cell");
        for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
                if (dx != 0 || dz != 0)
                    world.PlaceEdifice(new IntVec3(5 + dx, 0, 5 + dz));
        Check.Equal(IntVec3.Invalid, Spot(), "a surrounded golem has no safe placement");
    }

    private static void Arrival(RuntimeFixture fixture)
    {
        using var world = new GolemWorld(fixture);
        world.Comp.shouldDespawn = true;
        world.Comp.dormantPosition = new IntVec3(5, 0, 5); // the golem's own cell
        Check.Equal(true, (bool)CallPrivate(world.Comp, "ShouldDespawnNow")!, "arrival at the rest spot still triggers the shutdown");
        world.Comp.dormantPosition = new IntVec3(10, 0, 10);
        Check.Equal(false, (bool)CallPrivate(world.Comp, "ShouldDespawnNow")!, "the shutdown waits until the golem arrives");
    }

    private static object CallPrivate(object target, string name, params object[] args)
    {
        var type = typeof(CompGolem);
        var method = type.GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);
        if (method != null) return method.Invoke(target, args)!;
        return type.GetProperty(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(target)!;
    }

    private static T Blank<T>() => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    private sealed class GolemPawnComp : ThingComp { }

    private sealed class GolemWorld : IDisposable
    {
        private static readonly MethodInfo Headless = typeof(SpellItemEffectTests).GetMethod("HeadlessDefOf",
            BindingFlags.Static | BindingFlags.NonPublic)!;

        public readonly Map Map;
        public readonly Pawn Golem;
        public readonly CompGolem Comp;
        public readonly Need_GolemEnergy Need;
        private readonly Game game, oldGame;
        private readonly NeedDef needDef, oldNeed;
        private readonly PawnCapacityDef oldMoving, oldConsciousness;
        private readonly CapacityScope movingScope, consciousnessScope;

        public GolemWorld(RuntimeFixture fixture)
        {
            oldGame = Current.Game;
            // HeadlessDefOf must run before any DefOf static is read, or its class
            // constructor logs an "uninitialized DefOf" warning into the clean log.
            Headless.Invoke(null, [typeof(PawnCapacityDefOf)]);
            oldMoving = PawnCapacityDefOf.Moving;
            oldConsciousness = PawnCapacityDefOf.Consciousness;
            movingScope = new CapacityScope(new PawnCapacityDef { defName = "GolemEnergyMoving", minForCapable = .1f });
            consciousnessScope = new CapacityScope(new PawnCapacityDef { defName = "GolemEnergyConsciousness", minForCapable = .1f });
            PawnCapacityDefOf.Moving = movingScope.Definition;
            PawnCapacityDefOf.Consciousness = consciousnessScope.Definition;
            game = Blank<Game>();
            FleshStatTests.Set(game, "tickManager", new TickManager());
            FleshStatTests.Set(game, "uniqueIDsManager", new UniqueIDsManager());
            Current.Game = game;
            Map = Blank<Map>();
            Map.info = new MapInfo { Size = new IntVec3(24, 1, 24) };
            FleshStatTests.Set(game, "maps", new List<Map> { Map });
            Map.cellIndices = new CellIndices(Map);
            Map.thingGrid = new ThingGrid(Map);
            Map.edificeGrid = new EdificeGrid(Map);
            // Real native path storage, initially zero-cost; Standable/Walkable run
            // against it without any terrain or path-definition registration.
            var pathGrid = new PathGrid(Map, new PathGridDef { defName = "GolemEnergyFixturePath" });
            Map.pathing = Blank<Pathing>();
            var context = new PathingContext(Map, pathGrid);
            FleshStatTests.Set(Map.pathing, "normal", context);
            FleshStatTests.Set(Map.pathing, "fenceBlocked", context);
            var race = Blank<ThingDef>();
            race.defName = "GolemEnergyPawn"; race.category = ThingCategory.Pawn;
            race.size = new IntVec2(1, 1); race.passability = Traversability.Standable;
            race.race = new RaceProperties { intelligence = Intelligence.Humanlike };
            Golem = new Pawn { def = race, kindDef = new PawnKindDef { defName = "GolemEnergyPawn", race = race } };
            Golem.health = new Pawn_HealthTracker(Golem);
            Golem.jobs = new Pawn_JobTracker(Golem);
            Golem.needs = new Pawn_NeedsTracker(Golem);
            // 1.7 GetComp unconditionally indexes comps[0]; a real dummy keeps
            // attachment checks (IsBurning) from throwing on an empty list.
            FleshStatTests.Set(Golem, "comps", new List<ThingComp> { new GolemPawnComp() });
            FleshStatTests.Set(Golem, "positionInt", new IntVec3(5, 0, 5));
            FleshStatTests.Set(Golem, "mapIndexOrState", (sbyte)0);
            Map.thingGrid.Register(Golem);
            CacheCapacities();
            needDef = new NeedDef { defName = "TM_GolemEnergy", needClass = typeof(Need_GolemEnergy) };
            Need = (Need_GolemEnergy)RuntimeHelpers.GetUninitializedObject(typeof(Need_GolemEnergy));
            Need.def = needDef; Need.maxEnergy = 1000f; Need.energyEfficiency = .5f;
            Golem.needs.AllNeeds.Add(Need);
            oldNeed = TorannMagicDefOf.TM_GolemEnergy;
            TorannMagicDefOf.TM_GolemEnergy = needDef;
            Comp = new CompGolem { parent = Golem };
            Comp.age = 1;
            FleshStatTests.Set(Comp, "initialized", true);
            FleshStatTests.Set(Comp, "nextActionTick", int.MaxValue);
            Comp.dormantMap = Map;
            Comp.dormantPosition = new IntVec3(10, 0, 10);
        }

        public void WithReachPatch(Action body)
        {
            var harmonyType = Assembly.Load("0Harmony").GetType("HarmonyLib.Harmony")!;
            var hookType = Assembly.Load("0Harmony").GetType("HarmonyLib.HarmonyMethod")!;
            string id = "rwom.golem-energy." + Guid.NewGuid();
            var harmony = Activator.CreateInstance(harmonyType, id)!;
            var hook = Activator.CreateInstance(hookType,
                typeof(GolemEnergyTests).GetMethod(nameof(InterceptCanReach), BindingFlags.NonPublic | BindingFlags.Static)!)!;
            var method = typeof(ReachabilityUtility).GetMethods().Single(m => m.Name == "CanReach"
                && m.GetParameters().Length == 7 && m.GetParameters()[3].ParameterType == typeof(Danger));
            harmony.GetType().GetMethod("Patch")!.Invoke(harmony, [method, hook, null, null, null]);
            try { body(); }
            finally { harmony.GetType().GetMethod("UnpatchAll")!.Invoke(harmony, [id]); }
        }

        public void PlaceEdifice(IntVec3 cell)
        {
            var def = Blank<ThingDef>();
            def.defName = "GolemEnergyFurniture"; def.size = new IntVec2(1, 1); def.fillPercent = 1f;
            def.passability = Traversability.Impassable; def.category = ThingCategory.Building;
            var building = new Building { def = def };
            FleshStatTests.Set(building, "positionInt", cell);
            FleshStatTests.Set(building, "mapIndexOrState", (sbyte)0);
            Map.thingGrid.Register(building);
            Map.edificeGrid.Register(building);
        }

        private void CacheCapacities()
        {
            var cache = Activator.CreateInstance(CapacityCacheField.FieldType)!;
            foreach (var capacity in new[] { PawnCapacityDefOf.Moving, PawnCapacityDefOf.Consciousness })
            {
                var entry = CapacityCacheField.FieldType.GetProperty("Item", [typeof(PawnCapacityDef)])!
                    .GetValue(cache, [capacity])!;
                FleshStatTests.Set(entry, "status", Enum.Parse(entry.GetType().GetField("status")!.FieldType, "Cached"));
                FleshStatTests.Set(entry, "value", 1f);
            }
            CapacityCacheField.SetValue(Golem.health.capacities, cache);
        }

        public void Dispose()
        {
            TorannMagicDefOf.TM_GolemEnergy = oldNeed;
            PawnCapacityDefOf.Moving = oldMoving;
            PawnCapacityDefOf.Consciousness = oldConsciousness;
            consciousnessScope.Dispose();
            movingScope.Dispose();
            Current.Game = oldGame;
        }

        // DefMap's constructor throws on an empty database, so the capacity defs the
        // health cache needs must live in DefDatabase for the fixture's lifetime.
        private sealed class CapacityScope : IDisposable
        {
            public PawnCapacityDef Definition { get; }
            private readonly PawnCapacityDef[] old;
            public CapacityScope(PawnCapacityDef definition)
            {
                Definition = definition;
                old = DefDatabase<PawnCapacityDef>.AllDefsListForReading.Where(d => d.defName != definition.defName).ToArray();
                DefDatabase<PawnCapacityDef>.Clear();
                foreach (var item in old) DefDatabase<PawnCapacityDef>.Add(item);
                DefDatabase<PawnCapacityDef>.Add(Definition);
            }
            public void Dispose()
            {
                DefDatabase<PawnCapacityDef>.Clear();
                foreach (var item in old) DefDatabase<PawnCapacityDef>.Add(item);
            }
        }

        private static readonly FieldInfo CapacityCacheField = typeof(PawnCapacitiesHandler).GetField("cachedCapacityLevels",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
    }

    private static void SaveLoad(RuntimeFixture fixture)
    {
        var original = new BatterySave();
        original.Energy.Upgrade_StoredEnergy(3);
        original.Energy.SetEnergy(2200f);
        string path = Path.Combine(fixture.WorkingDirectory, "golem-energy.xml");
        try
        {
            Scribe.saver.InitSaving(path, "regression");
            Scribe_Deep.Look(ref original, "battery");
            Scribe.saver.FinalizeSaving();
        }
        finally { Scribe.ForceStop(); }
        Check.Equal(2200f, original.Energy.StoredEnergy, "saving preserves live energy");
        BatterySave loaded = null!;
        try
        {
            Scribe.loader.InitLoading(path);
            Scribe_Deep.Look(ref loaded, "battery");
            Scribe.loader.FinalizeLoading();
        }
        finally { Scribe.ForceStop(); }
        Check.Equal(2500f, loaded.Energy.StoredEnergyMax, "capacity upgrades survive load");
        Check.Equal(2200f, loaded.Energy.StoredEnergy, "energy above base capacity survives every load pass");
        Check.Equal(1000f, ((CompProperties_Battery)loaded.Energy.props).storedEnergyMax, "shared battery properties stay unchanged");
    }

    private static void Activate(RuntimeFixture fixture)
    {
        var pawn = new Pawn();
        typeof(ThingWithComps).GetField("comps", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(pawn, new List<ThingComp>());
        pawn.needs = new Pawn_NeedsTracker(pawn);
        var definition = new NeedDef { defName = "TM_GolemEnergy", needClass = typeof(Need_GolemEnergy) };
        var need = (Need_GolemEnergy)RuntimeHelpers.GetUninitializedObject(typeof(Need_GolemEnergy));
        need.def = definition;
        need.maxEnergy = 1000f;
        need.energyEfficiency = .5f;
        pawn.needs.AllNeeds.Add(need);
        NeedDef previous = TorannMagicDefOf.TM_GolemEnergy;
        TorannMagicDefOf.TM_GolemEnergy = definition;
        try
        {
            var station = (Building_TMGolemBase)RuntimeHelpers.GetUninitializedObject(typeof(Building_TMGolemBase));
            var energy = new BatterySave().Energy;
            energy.Upgrade_StoredEnergy(3);
            energy.SetEnergy(2200f);
            energy.parent = station;
            typeof(ThingWithComps).GetField("comps", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(station, new List<ThingComp> { energy });
            var golem = new CompGolem { parent = pawn };
            typeof(CompGolem).GetField("dormantThing", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.SetValue(golem, station);
            typeof(CompGolem).GetMethod("ApplyNeeds", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(golem, null);
            Check.Equal(2500f, need.MaxLevel, "active golem receives upgraded capacity");
            Check.Equal(2200f, need.CurLevel, "activation does not clamp charge to constructor capacity");
        }
        finally { TorannMagicDefOf.TM_GolemEnergy = previous; }
    }

    // The workstation inside an awake golem still holds the 2200 energy of the last wake-up.
    private static void LoadKeepsEnergy(RuntimeFixture fixture)
    {
        using var world = new AwakeGolem();
        world.Need.CurLevel = 1200f;
        world.Load(carriesWorkstation: true);
        world.ApplyNeeds();
        Check.Equal(1200f, world.Need.CurLevel, "a load does not refill the golem to its wake-up energy");
        Check.Equal(2500f, world.Need.MaxLevel, "the upgraded maximum is still applied on load");

        world.Need.CurLevel = 2400f;
        world.Load(carriesWorkstation: true);
        world.ApplyNeeds();
        Check.Equal(2400f, world.Need.CurLevel, "energy above the wake-up and base values survives a second load");

        // In a caravan the golem is not initialized until it reaches a map
        world.Load(carriesWorkstation: true);
        world.Need.CurLevel = 900f;
        world.ApplyNeeds();
        Check.Equal(900f, world.Need.CurLevel, "energy spent between the load and the first tick stays spent");
    }

    private static void LoadKeepsVesselEnergy(RuntimeFixture fixture)
    {
        using var world = new AwakeGolem();
        var rune = new TorannMagic.Golems.Extended.Hediff_RuneVessel { stored = 100f };
        world.Golem.health.hediffSet.hediffs.Add(rune);
        world.ApplyNeeds();
        Check.Equal(2750f, world.Need.MaxLevel, "the rune raises the maximum on waking");
        Check.Equal(2300f, world.Need.CurLevel, "waking adds the rune's stored energy");
        Check.Equal(0f, rune.stored, "waking empties the rune");

        world.Need.CurLevel = 2700f;
        world.Load(carriesWorkstation: true);
        world.ApplyNeeds();
        Check.Equal(2750f, world.Need.MaxLevel, "the rune still raises the maximum on load");
        Check.Equal(2700f, world.Need.CurLevel, "energy above the normal maximum survives a load");
    }

    private static void WakeAfterLoad(RuntimeFixture fixture)
    {
        using var world = new AwakeGolem();
        world.Need.CurLevel = 300f;
        world.Load(carriesWorkstation: false); // resting: the golem is inside the workstation
        world.Comp.dormantThing = world.Station;
        world.ApplyNeeds();
        Check.Equal(2200f, world.Need.CurLevel, "a golem loaded at rest wakes with the workstation's energy");

        world.Need.CurLevel = 300f;
        world.Load(carriesWorkstation: true);
        world.ApplyNeeds();
        Check.Equal(300f, world.Need.CurLevel, "the load keeps the golem's energy");
        world.Load(carriesWorkstation: false);
        world.Comp.dormantThing = world.Station;
        world.ApplyNeeds();
        Check.Equal(2200f, world.Need.CurLevel, "the next waking uses the workstation again");
    }

    private sealed class AwakeGolem : IDisposable
    {
        public readonly Pawn Golem = new();
        public readonly CompGolem Comp;
        public readonly Need_GolemEnergy Need = Blank<Need_GolemEnergy>();
        public readonly Building_TMGolemBase Station = Blank<Building_TMGolemBase>();
        private readonly NeedDef previous = TorannMagicDefOf.TM_GolemEnergy;

        public AwakeGolem()
        {
            var race = Blank<ThingDef>();
            race.defName = "GolemEnergyAwake"; race.race = new RaceProperties();
            Golem.def = race;
            FleshStatTests.Set(Golem, "comps", new List<ThingComp>());
            Golem.health = new Pawn_HealthTracker(Golem);
            Golem.needs = new Pawn_NeedsTracker(Golem);
            Need.def = new NeedDef { defName = "TM_GolemEnergy", needClass = typeof(Need_GolemEnergy) };
            Need.maxEnergy = 2750f;
            Need.energyEfficiency = .5f;
            Golem.needs.AllNeeds.Add(Need);
            TorannMagicDefOf.TM_GolemEnergy = Need.def;
            var energy = new BatterySave().Energy;
            energy.Upgrade_StoredEnergy(3);
            energy.SetEnergy(2200f);
            energy.parent = Station;
            FleshStatTests.Set(Station, "comps", new List<ThingComp> { energy });
            Comp = new CompGolem { parent = Golem, dormantThing = Station };
        }

        // The last load pass. The link to the workstation is not saved, only the workstation the golem carries.
        public void Load(bool carriesWorkstation)
        {
            Comp.dormantThing = null;
            var carried = new ThingOwner<Thing>(Comp);
            if (carriesWorkstation) FleshStatTests.Set(carried, "innerList", new List<Thing> { Station });
            FleshStatTests.Set(Comp, "innerContainer", carried);
            Scribe.mode = LoadSaveMode.PostLoadInit;
            try { Comp.PostExposeData(); }
            finally { Scribe.mode = LoadSaveMode.Inactive; }
        }

        public void ApplyNeeds() => CallPrivate(Comp, "ApplyNeeds");

        public void Dispose() => TorannMagicDefOf.TM_GolemEnergy = previous;
    }

    private static void LoadKeepsWork(RuntimeFixture fixture)
    {
        using var world = new LoadedGolem();
        world.Load();
        world.Initialize();
        Check.Equal(1, world.Priorities[world.Hauling], "a load keeps the priority the player set");
        Check.Equal(0, world.Priorities[world.Cleaning], "a load turns off work the golem type does not have");
        Check.Equal(9, world.Golem.skills.GetSkill(world.Skill).levelInt, "a load keeps the saved skill level");
    }

    private static void LoadKeepsResponse(RuntimeFixture fixture)
    {
        using var world = new LoadedGolem();
        world.Load();
        world.Initialize();
        Check.Equal(HostilityResponseMode.Flee, world.Golem.playerSettings.hostilityResponse, "a load keeps the threat response the player set");
    }

    private static void LoadKeepsRestOrder(RuntimeFixture fixture)
    {
        using var world = new LoadedGolem();
        world.Comp.shouldDespawn = true;
        world.Load();
        world.Initialize();
        Check.Equal(true, world.Comp.shouldDespawn, "a golem walking home still goes to rest after a load");

        world.Comp.dormantMap = world.OtherMap;
        world.Load();
        world.Initialize();
        Check.Equal(false, world.Comp.shouldDespawn, "a rest place on another map drops the order");
    }

    private static void LoadKeepsTarget(RuntimeFixture fixture)
    {
        using var world = new LoadedGolem();
        var target = new Thing { def = Blank<ThingDef>() };
        FleshStatTests.Set(target, "mapIndexOrState", (sbyte)0);
        world.Comp.threatTarget = target;
        world.Load();
        world.Initialize();
        Check.Same(target, world.Comp.threatTarget, "a target on the golem's map survives a load");

        FleshStatTests.Set(target, "mapIndexOrState", (sbyte)1);
        world.Load();
        world.Initialize();
        Check.Equal(null, world.Comp.threatTarget, "a target on another map is dropped");

        world.Comp.threatTarget = target;
        FleshStatTests.Set(target, "mapIndexOrState", (sbyte)-2);
        world.Load();
        world.Initialize();
        Check.Equal(null, world.Comp.threatTarget, "a destroyed target is dropped");
    }

    private static void FirstWakingAppliesDefaults(RuntimeFixture fixture)
    {
        using var world = new LoadedGolem();
        world.Golem.workSettings = null; // never awake: the game gives a golem no work settings
        world.Golem.skills = null;
        world.Comp.shouldDespawn = true;
        world.Comp.threatTarget = world.Station;
        world.Wake();
        Check.Equal(3, world.Priority(world.Hauling), "the first waking applies the golem's own priority");
        Check.Equal(0, world.Priority(world.Cleaning), "the first waking turns other work off");
        Check.Equal(6, world.Golem.skills!.GetSkill(world.Skill).levelInt, "the first waking applies the golem's own skill");
        Check.Equal(HostilityResponseMode.Attack, world.Golem.playerSettings.hostilityResponse, "the first waking sets the response to attack");
        Check.Equal(false, world.Comp.shouldDespawn, "waking clears the order to rest");
        Check.Equal(null, world.Comp.threatTarget, "waking takes the target from the workstation");
    }

    private static void LaterWakingKeepsSettings(RuntimeFixture fixture)
    {
        using var world = new LoadedGolem();
        world.Wake();
        Check.Equal(1, world.Priority(world.Hauling), "waking keeps the priority the player set");
        Check.Equal(0, world.Priority(world.Cleaning), "waking turns off work the golem type does not have");
        Check.Equal(HostilityResponseMode.Flee, world.Golem.playerSettings.hostilityResponse, "waking keeps the threat response");
        Check.Equal(9, world.Golem.skills.GetSkill(world.Skill).levelInt, "waking does not lower a skill the golem earned");
        world.Golem.skills.GetSkill(world.Skill).levelInt = 2;
        world.Wake();
        Check.Equal(6, world.Golem.skills.GetSkill(world.Skill).levelInt, "waking raises a skill to the golem's own level");
    }

    private static void WakingAddsNewWork(RuntimeFixture fixture)
    {
        using var world = new LoadedGolem();
        world.Golem.workSettings = null;
        var axe = world.AddLockedWork();
        world.Wake();
        Check.Equal(0, world.Priority(world.Cutting), "work without its tool stays off");
        world.Golem.workSettings!.SetPriority(world.Hauling, 0);
        axe.currentLevel = 1;
        world.Wake();
        Check.Equal(2, world.Priority(world.Cutting), "work unlocked at rest is on at the next waking");
        Check.Equal(0, world.Priority(world.Hauling), "work the player turned off stays off");
        world.Golem.workSettings.SetPriority(world.Cutting, 0);
        world.Wake();
        Check.Equal(0, world.Priority(world.Cutting), "unlocked work counts as new only once");
        world.Golem.workSettings.SetPriority(world.Cutting, 4);
        axe.currentLevel = 0;
        world.Wake();
        Check.Equal(0, world.Priority(world.Cutting), "work whose tool is lost goes off");
    }

    // An older save has work settings but no list of known work types
    private static void OlderSaveKeepsSettings(RuntimeFixture fixture)
    {
        using var world = new LoadedGolem();
        var axe = world.AddLockedWork();
        axe.currentLevel = 1;
        world.Priorities[world.Hauling] = 0;
        world.Wake();
        Check.Equal(0, world.Priority(world.Hauling), "work turned off in an older save stays off");
        Check.Equal(0, world.Priority(world.Cleaning), "work the golem type does not have goes off");
        Check.Equal(2, world.Priority(world.Cutting), "an upgrade made at rest before the update still unlocks its work");

        using var awake = new LoadedGolem();
        awake.AddLockedWork().currentLevel = 1;
        awake.Load();
        awake.Initialize();
        awake.Wake();
        Check.Equal(0, awake.Priority(awake.Cutting), "an awake golem's work turned off in an older save stays off");
    }

    // Older versions saved a colonist's work list for golems that were never awake
    private static void OlderSaveNeverAwake(RuntimeFixture fixture)
    {
        using var world = new LoadedGolem();
        world.Priorities[world.Hauling] = 0;
        world.LoadResting(age: 0);
        world.Wake();
        Check.Equal(3, world.Priority(world.Hauling), "the first waking turns the golem's own work on");
        Check.Equal(0, world.Priority(world.Cleaning), "and a colonist's work off");
        Check.Equal(HostilityResponseMode.Attack, world.Golem.playerSettings.hostilityResponse, "it gets the default response");
        world.Golem.workSettings.SetPriority(world.Hauling, 0);
        world.LoadResting(age: 0);
        world.Wake();
        Check.Equal(0, world.Priority(world.Hauling), "settings made since the update stay");

        using var used = new LoadedGolem();
        used.Priorities[used.Hauling] = 0;
        used.LoadResting(age: 2);
        used.Wake();
        Check.Equal(0, used.Priority(used.Hauling), "a golem that was awake even once keeps its settings");
    }

    private static void WindowSetsOwnWork(RuntimeFixture fixture)
    {
        using var world = new LoadedGolem();
        var work = world.Golem.GolemDef.golemWorkTypes[0];
        var other = new TMPawnGolem { def = world.Golem.def, workSettings = new Pawn_WorkSettings(world.Golem) };
        FleshStatTests.Set(other.workSettings, "priorities", new DefMap<WorkTypeDef, int>());
        world.Golem.RefreshWork();
        Check.Equal(1, world.Priority(world.Hauling), "opening the window keeps the priority");
        Check.Equal(true, world.Golem.IsWorkOn(work), "the window shows this golem's work as on");
        Check.Equal(false, other.IsWorkOn(work), "another golem of the type shows its own state");
        world.Golem.SetWorkOn(work, true);
        Check.Equal(1, world.Priority(world.Hauling), "turning on work that is on keeps the priority");
        world.Golem.SetWorkOn(work, false);
        Check.Equal(0, world.Priority(world.Hauling), "turning work off stops it");
        Check.Equal(0, world.Priority(world.Cleaning), "work the golem type does not have is off");
        Check.Equal(true, work.enabled, "the golem type is not changed");
        world.Wake();
        Check.Equal(false, world.Golem.IsWorkOn(work), "the work stays off after a rest");
        world.Golem.SetWorkOn(work, true);
        Check.Equal(3, world.Priority(world.Hauling), "turning work on uses the golem's own priority");
    }

    private static void WindowBeforeFirstWaking(RuntimeFixture fixture)
    {
        using var world = new LoadedGolem();
        var work = world.Golem.GolemDef.golemWorkTypes[0];
        world.Golem.workSettings = null;
        world.Golem.skills = null;
        var axe = world.AddLockedWork();
        world.Golem.RefreshWork();
        Check.Equal(3, world.Priority(world.Hauling), "a new golem shows its defaults before the first waking");
        world.Golem.SetWorkOn(work, false);
        axe.currentLevel = 1;
        world.Golem.RefreshWork();
        Check.Equal(2, world.Priority(world.Cutting), "work unlocked at rest shows as on");
        world.Golem.SetWorkOn(world.Golem.GolemDef.golemWorkTypes[1], false);
        world.Wake();
        Check.Equal(0, world.Priority(world.Hauling), "work turned off before the first waking stays off");
        Check.Equal(0, world.Priority(world.Cutting), "new work turned off before the waking stays off");
        Check.Equal(HostilityResponseMode.Attack, world.Golem.playerSettings.hostilityResponse, "the first defaults still apply");
    }

    private static void WindowOlderNeverAwake(RuntimeFixture fixture)
    {
        using var world = new LoadedGolem();
        world.Priorities[world.Hauling] = 0;
        world.LoadResting(age: 0);
        world.Golem.RefreshWork();
        Check.Equal(3, world.Priority(world.Hauling), "the window shows the defaults, not the older save's colonist work");
        Check.Equal(0, world.Priority(world.Cleaning), "a colonist's work is off");
        world.Golem.SetWorkOn(world.Golem.GolemDef.golemWorkTypes[0], false);
        world.LoadResting(age: 0);
        world.Wake();
        Check.Equal(0, world.Priority(world.Hauling), "work turned off in the window stays off after a load and the first waking");
    }

    private static void WindowAfterOlderLoad(RuntimeFixture fixture)
    {
        using var world = new LoadedGolem();
        world.AddLockedWork().currentLevel = 1;
        world.Load();
        world.Golem.RefreshWork(); // opened while the game is still paused after the load
        Check.Equal(0, world.Priority(world.Cutting), "opening the window right after loading an older save turns nothing on");
    }

    private static void OneColumnPerWorkType(RuntimeFixture fixture)
    {
        using var world = new LoadedGolem();
        world.Hauling.naturalPriority = 1; world.Cutting.naturalPriority = 3; world.Cleaning.naturalPriority = 2;
        world.AddLockedWork();
        var otherMod = Blank<TorannMagic.TMDefs.TM_GolemDef>();
        otherMod.golemWorkTypes = [new() { workTypeDef = world.Cleaning }, new() { workTypeDef = world.Hauling }, new()];
        var noWork = Blank<TorannMagic.TMDefs.TM_GolemDef>();
        var columns = PawnColumnWorker_GolemWork.MakeColumns([world.Golem.GolemDef, otherMod, noWork]);
        Check.Equal("GolemLoadCutting,GolemLoadCleaning,GolemLoadHauling", string.Join(",", columns.Select(c => c.workType.defName)),
            "one column per work type, in the order of the Work tab");
        world.Join();
        world.Golem.RefreshWork();
        PawnColumnWorker_GolemWork.Refresh(columns, [world.Golem]);
        Check.Equal("GolemLoadHauling", string.Join(",", columns.Where(c => c.Worker.VisibleCurrently).Select(c => c.workType.defName)),
            "only work of the golems in the list is shown");
        PawnColumnWorker_GolemWork.Refresh(columns, []);
        Check.Equal(0, columns.Count(c => c.Worker.VisibleCurrently), "no golems, no work columns");
    }

    private static void WorkAndSettingsTabs(RuntimeFixture fixture)
    {
        using var world = new LoadedGolem();
        PawnColumnDef Column(string name) => new() { defName = name, workerClass = typeof(PawnColumnWorker_Gap) };
        List<PawnColumnDef> all = [Column("Label"), Column("TM_GolemGrimoire"), Column("GapTiny"), Column("TM_GolemAge"), Column("GapSmall"), Column("TM_GolemNeeds"), Column("GapTiny"),
            Column("TM_GolemMaster"), Column("GapTiny"), .. PawnColumnWorker_GolemWork.MakeColumns([world.Golem.GolemDef]), Column("OtherMod"), Column("RemainingSpace")];
        string Names(bool work) => string.Join(",", MainTabWindow_Golems.TabColumns(all, work).Select(c => c.defName));
        Check.Equal("Label,TM_GolemGrimoire,GapTiny,TM_GolemNeeds,GapTiny,TM_GolemWork_GolemLoadHauling,RemainingSpace", Names(true), "work tab: name, grimoire, energy and work");
        Check.Equal("Label,TM_GolemGrimoire,GapTiny,TM_GolemAge,GapSmall,TM_GolemNeeds,GapTiny,TM_GolemMaster,GapTiny,OtherMod,RemainingSpace", Names(false),
            "settings tab: everything but work, columns of other mods included");
    }

    private static void BlankWithoutWork(RuntimeFixture fixture)
    {
        using var world = new LoadedGolem();
        var axe = world.AddLockedWork();
        world.Golem.RefreshWork();
        Check.Equal(false, PawnColumnWorker_GolemWork.HasWork(world.Golem, world.Hauling), "a golem of no colony is blank");
        world.Join();
        Check.Equal(true, PawnColumnWorker_GolemWork.HasWork(world.Golem, world.Hauling), "the golem's own work is shown");
        Check.Equal(false, PawnColumnWorker_GolemWork.HasWork(world.Golem, world.Cleaning), "work the golem cannot do is blank");
        Check.Equal(false, PawnColumnWorker_GolemWork.HasWork(world.Golem, world.Cutting), "locked work is blank");
        axe.currentLevel = 1;
        world.Golem.RefreshWork();
        Check.Equal(true, PawnColumnWorker_GolemWork.HasWork(world.Golem, world.Cutting), "unlocked work is shown");
        axe.currentLevel = 0;
        world.Golem.RefreshWork();
        Check.Equal(false, PawnColumnWorker_GolemWork.HasWork(world.Golem, world.Cutting), "work of a removed tool is blank again");
        Check.Equal(false, PawnColumnWorker_GolemWork.HasWork(null, world.Hauling), "a workstation without a golem is blank");
    }

    private static void ColumnBeforeFirstWaking(RuntimeFixture fixture)
    {
        using var world = new LoadedGolem();
        world.Join();
        world.Golem.workSettings = null;
        world.Golem.skills = null;
        Check.Equal(false, PawnColumnWorker_GolemWork.HasWork(world.Golem, world.Hauling), "nothing to click before the refresh");
        world.Golem.RefreshWork();
        Check.Equal(true, PawnColumnWorker_GolemWork.HasWork(world.Golem, world.Hauling), "a golem that was never awake has its column");
        world.Golem.workSettings.SetPriority(world.Hauling, 2);
        Check.Equal(true, world.Golem.IsWorkOn(world.Golem.GolemDef.golemWorkTypes[0]), "the Abilities window shows the same value");
        world.Wake();
        Check.Equal(2, world.Priority(world.Hauling), "the priority survives the first waking");
        world.Load();
        world.Golem.RefreshWork();
        Check.Equal(2, world.Priority(world.Hauling), "the priority survives a load");
    }

    private static void HeaderChangesOnlyOwnWork(RuntimeFixture fixture)
    {
        using var world = new LoadedGolem();
        world.Join();
        world.Golem.RefreshWork();
        world.Golem.workSettings.SetPriority(world.Cleaning, 4);
        List<Pawn> pawns = [world.Golem];
        PawnColumnWorker_GolemWork.ChangeAll(pawns, world.Cleaning, true, true);
        Check.Equal(4, world.Priority(world.Cleaning), "work the golem does not have is not changed");
        var seen = new List<int>();
        for (int i = 0; i < 5; i++)
        {
            PawnColumnWorker_GolemWork.ChangeAll(pawns, world.Hauling, true, true);
            seen.Add(world.Priority(world.Hauling));
        }
        Check.Equal("0,4,3,2,1", string.Join(",", seen), "a left click raises the priority");
        PawnColumnWorker_GolemWork.ChangeAll(pawns, world.Hauling, false, true);
        Check.Equal(2, world.Priority(world.Hauling), "a right click lowers it");
        PawnColumnWorker_GolemWork.ChangeAll(pawns, world.Hauling, true, false);
        Check.Equal(2, world.Priority(world.Hauling), "turning on work that is on keeps the priority");
        PawnColumnWorker_GolemWork.ChangeAll(pawns, world.Hauling, false, false);
        Check.Equal(0, world.Priority(world.Hauling), "a right click turns the work off");
        PawnColumnWorker_GolemWork.ChangeAll(pawns, world.Hauling, true, false);
        Check.Equal(3, world.Priority(world.Hauling), "a left click turns it on");
    }

    // Golems choose their next job from this list, first entry first
    private static void PriorityDecidesOrder(RuntimeFixture fixture)
    {
        using var world = new LoadedGolem();
        foreach (var work in new[] { world.Hauling, world.Cleaning })
            work.workGiversByPriority = [new WorkGiverDef { defName = work.defName, workType = work, giverClass = typeof(IdleWorkGiver) }];
        world.Hauling.naturalPriority = 1; world.Cleaning.naturalPriority = 2;
        string First() => world.Golem.workSettings.WorkGiversInOrderNormal[0].def.defName;
        world.Golem.workSettings.SetPriority(world.Hauling, 3);
        world.Golem.workSettings.SetPriority(world.Cleaning, 3);
        Check.Equal("GolemLoadCleaning", First(), "equal priorities follow the order of the Work tab");
        world.Golem.workSettings.SetPriority(world.Hauling, 1);
        Check.Equal("GolemLoadHauling", First(), "a higher priority comes first");
    }

    private sealed class IdleWorkGiver : WorkGiver
    {
    }

    // Leaves out the steps that need a real body and a placed workstation
    private sealed class BodilessGolemComp : CompGolem
    {
        protected override void ClearHediffs() { }
        protected override void ApplyNeeds() { }
        protected override void ApplyUpgrades() { }
        protected override void DeSpawnGolemWorkstation() { }
    }

    // An awake golem whose player changed the work, the response and the skill
    private sealed class LoadedGolem : IDisposable
    {
        public readonly TMPawnGolem Golem = new();
        public readonly CompGolem Comp;
        public readonly Building_TMGolemBase Station = Blank<Building_TMGolemBase>();
        public readonly Map OtherMap = Blank<Map>();
        public readonly WorkTypeDef Hauling = new() { defName = "GolemLoadHauling" }, Cleaning = new() { defName = "GolemLoadCleaning" },
            Cutting = new() { defName = "GolemLoadCutting" };
        public readonly SkillDef Skill = new() { defName = "GolemLoadSkill" };
        public readonly DefMap<WorkTypeDef, int> Priorities;
        private readonly Game oldGame = Current.Game;
        private readonly WorkTypeDef[] oldWork = DefDatabase<WorkTypeDef>.AllDefs.ToArray();
        private readonly SkillDef[] oldSkills = DefDatabase<SkillDef>.AllDefs.ToArray();

        public LoadedGolem()
        {
            Fill([Hauling, Cleaning, Cutting]);
            Fill([Skill]);
            var game = Blank<Game>();
            var map = Blank<Map>();
            FleshStatTests.Set(game, "tickManager", new TickManager());
            FleshStatTests.Set(game, "maps", new List<Map> { map, OtherMap });
            Current.Game = game;
            var race = Blank<ThingDef>();
            race.defName = "GolemLoadPawn"; race.race = new RaceProperties { intelligence = Intelligence.ToolUser };
            Golem.def = race;
            Golem.kindDef = new PawnKindDef { defName = "GolemLoadPawn", race = race };
            FleshStatTests.Set(Golem, "mapIndexOrState", (sbyte)0);
            FleshStatTests.Set(Golem, "cachedDisabledWorkTypes", new List<WorkTypeDef>());
            FleshStatTests.Set(Golem, "cachedDisabledWorkTypesPermanent", new List<WorkTypeDef>());
            Golem.health = new Pawn_HealthTracker(Golem);
            Golem.playerSettings = Blank<Pawn_PlayerSettings>();
            Golem.playerSettings.hostilityResponse = HostilityResponseMode.Flee;
            Golem.skills = new Pawn_SkillTracker(Golem);
            Golem.skills.GetSkill(Skill).levelInt = 9;
            Golem.workSettings = new Pawn_WorkSettings(Golem);
            Priorities = new DefMap<WorkTypeDef, int>();
            FleshStatTests.Set(Golem.workSettings, "priorities", Priorities);
            Priorities[Hauling] = 1;
            Priorities[Cleaning] = 4;
            var definition = Blank<TorannMagic.TMDefs.TM_GolemDef>();
            definition.defName = "GolemLoad";
            definition.golemWorkTypes = [];
            definition.golemWorkTypes.Add(new() { workTypeDef = Hauling, priority = 3, upgradedSkill = Skill, initialSkillLevel = 6 });
            FleshStatTests.Set(Golem, "golemDef", definition);
            Comp = new BodilessGolemComp { parent = Golem, dormantMap = map, Golem = new TM_Golem { golemDef = definition } };
            FleshStatTests.Set(Golem, "comps", new List<ThingComp> { Comp });
            FleshStatTests.Set(Golem, "cachedCompGolem", Comp);
        }

        public void Load()
        {
            Comp.dormantThing = null;
            var carried = new ThingOwner<Thing>(Comp);
            FleshStatTests.Set(carried, "innerList", new List<Thing> { Station });
            FleshStatTests.Set(Comp, "innerContainer", carried);
            Scribe.mode = LoadSaveMode.PostLoadInit;
            try { Comp.PostExposeData(); }
            finally { Scribe.mode = LoadSaveMode.Inactive; }
        }

        // What its workstation does at the end of a load
        public void LoadResting(int age)
        {
            Comp.age = age;
            Golem.ForgetWorkFromBeforeFirstWaking();
        }

        public void Initialize() => CallPrivate(Comp, "Initialize");

        // A real waking: the workstation stands on the map
        public void Wake()
        {
            Comp.dormantThing = Station;
            Initialize();
        }

        // Makes the golem the player's
        public void Join()
        {
            var colony = Blank<Faction>();
            colony.def = new FactionDef { isPlayer = true };
            FleshStatTests.Set(Golem, "factionInt", colony);
        }

        public int Priority(WorkTypeDef work) => Golem.workSettings.GetPriority(work);

        public TM_GolemUpgrade AddLockedWork()
        {
            var definition = Blank<TorannMagic.TMDefs.TM_GolemUpgradeDef>();
            definition.defName = "GolemLoadAxe";
            var axe = Blank<TM_GolemUpgrade>();
            axe.golemUpgradeDef = definition;
            Comp.Golem.upgrades.Add(axe);
            Golem.GolemDef.golemWorkTypes.Add(new() { workTypeDef = Cutting, priority = 2, requiresUpgrade = true, golemUpgradeDef = definition });
            return axe;
        }

        public void Dispose()
        {
            Current.Game = oldGame;
            Fill(oldWork);
            Fill(oldSkills);
        }

        private static void Fill<T>(T[] definitions) where T : Def, new()
        {
            DefDatabase<T>.Clear();
            foreach (var definition in definitions) DefDatabase<T>.Add(definition);
        }
    }

    public sealed class BatterySave : IExposable
    {
        public CompGolemEnergyHandler Energy = new() { props = new CompProperties_GolemEnergyHandler { storedEnergyMax = 1000f, storedEnergyMaxUpgradeIncrease = 500f } };
        public void ExposeData() => Energy.PostExposeData();
    }
}
