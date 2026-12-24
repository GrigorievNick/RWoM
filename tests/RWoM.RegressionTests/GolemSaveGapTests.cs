using System.Reflection;
using System.Runtime.CompilerServices;
using RimWorld;
using TorannMagic;
using TorannMagic.Golems;
using Verse;

namespace RWoM.RegressionTests;

// The game can save after any tick. A golem that has just lain down, or has just
// woken, must be in that save exactly once and still belong to its workstation.
internal static class GolemSaveGapTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("GolemSaveGap.EveryTickFromLyingDown", LieDown);
        yield return new("GolemSaveGap.NewWorkstationMakesNoSecondGolem", NewWorkstation);
        yield return new("GolemSaveGap.JustWokenGolemKeepsItsWorkstation", JustWoken);
    }

    private static void LieDown(RuntimeFixture fixture)
    {
        const int Slowest = 15; // the game calls TickInterval at least this often
        using var world = new World();
        world.Comp.DeSpawnGolem();
        Check.Equal(false, world.Golem.Spawned, "the golem left the map");
        for (int tick = 0; tick <= Slowest; tick++)
        {
            if (tick == Slowest) world.TickStation(Slowest);
            string when = $" {tick} ticks after lying down";
            Check.Equal(1, world.Station.GetDirectlyHeldThings().Count, "one golem in the workstation" + when);
            Check.Same(world.Golem, world.Station.GolemPawn, "the same golem" + when);
            Check.Equal(0, world.Comp.GetDirectlyHeldThings().Count, "the golem no longer carries the workstation" + when);
            var saved = world.SaveAndLoad();
            Check.Equal(1, saved.Station.GetDirectlyHeldThings().Count, "exactly one golem in a save made" + when);
            Check.Equal(World.GolemId, saved.Station.GetDirectlyHeldThings()[0].thingIDNumber, "it is the golem that lay down" + when);
        }
    }

    private static void NewWorkstation(RuntimeFixture fixture)
    {
        using var world = new World();
        // What DeSpawnGolem does with a workstation made on the spot, which has not run Initialize() yet
        world.Golem.DeSpawn();
        world.Station.TakeGolem(world.Golem);
        world.Station.Initialize();
        Check.Equal(1, world.Station.GetDirectlyHeldThings().Count, "Initialize() adds no second golem");
        Check.Same(world.Golem, world.Station.GolemPawn, "the golem that lay down stays");
    }

    private static void JustWoken(RuntimeFixture fixture)
    {
        using var world = new World();
        world.Comp.GetDirectlyHeldThings().Clear();
        World.Spawn(world.Station);
        world.Comp.dormantThing = world.Station;
        var saved = world.SaveAndLoad();
        Check.Same(saved.Station, saved.Comp.InnerWorkstation, "the golem still finds its workstation after loading");
    }

    // Only what the hand-over needs of a pawn and a building; the real ones save a whole colony's worth of trackers
    public sealed class StubGolem : TMPawnGolem
    {
        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish) => FleshStatTests.Set(this, "mapIndexOrState", (sbyte)-1);
        public override void ExposeData()
        {
            def ??= Def("GapGolem"); // when loading
            Scribe_Values.Look(ref thingIDNumber, "id");
        }
    }

    public sealed class StubStation : Building_TMGolemBase
    {
        public void Tick(int delta) => TickInterval(delta);
        public override void ExposeData()
        {
            def ??= Def("GapStation"); // when loading
            Scribe_Values.Look(ref thingIDNumber, "id");
            var field = typeof(Building_TMGolemBase).GetField("innerContainer", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var container = (ThingOwner)field.GetValue(this)!;
            Scribe_Deep.Look(ref container, "innerContainer", this);
            field.SetValue(this, container);
        }
    }

    public sealed class Save : IExposable
    {
        public StubStation Station = null!;
        public CompGolem Comp = new();
        public void ExposeData()
        {
            Scribe_Deep.Look(ref Station, "station");
            Comp.PostExposeData();
        }
    }

    private sealed class World : IDisposable
    {
        public const int GolemId = 4711;
        public readonly StubGolem Golem;
        public readonly StubStation Station;
        public readonly CompGolem Comp;
        private readonly Game oldGame = Current.Game;
        private readonly NeedDef oldNeed = TorannMagicDefOf.TM_GolemEnergy;
        private readonly TorannMagic.ModOptions.Settings oldSettings = TorannMagic.ModOptions.Settings.Instance;
        private readonly object harmony;
        private readonly string id = "rwom.golem-save-gap." + Guid.NewGuid();

        public World()
        {
            var game = Blank<Game>();
            FleshStatTests.Set(game, "tickManager", new TickManager());
            var map = Blank<Map>();
            map.info = new MapInfo { Size = new IntVec3(24, 1, 24) };
            map.designationManager = Blank<DesignationManager>();
            FleshStatTests.Set(game, "maps", new List<Map> { map });
            Current.Game = game;
            TorannMagic.ModOptions.Settings.Instance = Blank<TorannMagic.ModOptions.Settings>(); // no screen shake

            Station = new StubStation { def = Def("GapStation"), thingIDNumber = 4712 };
            var energy = new CompGolemEnergyHandler { parent = Station, props = new CompProperties_GolemEnergyHandler { storedEnergyMax = 100f } };
            FleshStatTests.Set(Station, "comps", new List<ThingComp> { energy });
            FleshStatTests.Set(Station, "cachedEnergy", energy);
            FleshStatTests.Set(Station, "initialized", true);

            Golem = new StubGolem { def = Def("GapGolem"), thingIDNumber = GolemId };
            Golem.health = new Pawn_HealthTracker(Golem);
            Golem.needs = new Pawn_NeedsTracker(Golem);
            var need = Blank<Need_GolemEnergy>();
            need.def = TorannMagicDefOf.TM_GolemEnergy = new NeedDef { defName = "TM_GolemEnergy", needClass = typeof(Need_GolemEnergy) };
            need.maxEnergy = 100f;
            FleshStatTests.Set(need, "curLevelInt", 50f);
            Golem.needs.AllNeeds.Add(need);
            Comp = new CompGolem { parent = Golem, Golem = new TM_Golem() };
            FleshStatTests.Set(Golem, "comps", new List<ThingComp> { Comp });
            FleshStatTests.Set(Golem, "cachedCompGolem", Comp);
            Spawn(Golem);

            var harmonyAssembly = Assembly.Load("0Harmony");
            harmony = Activator.CreateInstance(harmonyAssembly.GetType("HarmonyLib.Harmony")!, id)!;
            Hook(typeof(CompGolem).GetMethod("SafeCollapseCell", BindingFlags.Instance | BindingFlags.NonPublic)!, nameof(Cell));
            Hook(typeof(GenPlace).GetMethods().Single(m => m.Name == "TryPlaceThing" && m.GetParameters()[3].ParameterType == typeof(ThingPlaceMode)
                && !m.GetParameters().Any(p => p.IsOut)), nameof(Place));
            Hook(typeof(FleckMaker).GetMethod("ThrowSmoke")!, nameof(Skip));
            Hook(typeof(Find).GetProperty("Selector")!.GetMethod!, nameof(NoSelection));
            Hook(typeof(DesignationManager).GetMethod("RemoveAllDesignationsOn")!, nameof(Skip));
            Comp.GetDirectlyHeldThings().TryAdd(Station);
        }

        private void Hook(MethodBase target, string prefix)
        {
            var hook = Activator.CreateInstance(Assembly.Load("0Harmony").GetType("HarmonyLib.HarmonyMethod")!,
                typeof(World).GetMethod(prefix, BindingFlags.Static | BindingFlags.NonPublic)!)!;
            harmony.GetType().GetMethod("Patch")!.Invoke(harmony, [target, hook, null, null, null]);
        }

        private static bool Skip() => false;
        private static bool NoSelection(ref Selector __result) { __result = new Selector(); return false; }
        private static bool Cell(ref IntVec3 __result) { __result = new IntVec3(5, 0, 5); return false; }
        private static bool Place(Thing __0, ref bool __result)
        {
            __0.holdingOwner?.Remove(__0);
            Spawn(__0);
            __result = true;
            return false;
        }

        public static void Spawn(Thing thing)
        {
            FleshStatTests.Set(thing, "positionInt", new IntVec3(5, 0, 5));
            FleshStatTests.Set(thing, "mapIndexOrState", (sbyte)0);
        }

        public void TickStation(int delta)
        {
            Station.pauseFor = 300; // only the hand-over is under test, not the resting golem's own work
            var flickable = new CompFlickable { parent = Station };
            FleshStatTests.Set(Station, "cachedFlickable", flickable);
            Station.Tick(delta);
        }

        public Save SaveAndLoad()
        {
            string path = Path.Combine(Path.GetTempPath(), id + ".xml");
            var saved = new Save { Station = Station, Comp = Comp };
            Save loaded = null!;
            try
            {
                Scribe.saver.InitSaving(path, "regression");
                Scribe_Deep.Look(ref saved, "save");
                Scribe.saver.FinalizeSaving();
                Scribe.ForceStop();
                Scribe.loader.InitLoading(path);
                Scribe_Deep.Look(ref loaded, "save");
                Scribe.loader.FinalizeLoading();
            }
            finally { Scribe.ForceStop(); File.Delete(path); }
            return loaded;
        }

        public void Dispose()
        {
            harmony.GetType().GetMethod("UnpatchAll")!.Invoke(harmony, [id]);
            TorannMagicDefOf.TM_GolemEnergy = oldNeed;
            TorannMagic.ModOptions.Settings.Instance = oldSettings;
            Current.Game = oldGame;
        }
    }

    private static ThingDef Def(string name)
    {
        var def = Blank<ThingDef>();
        def.defName = name;
        def.size = new IntVec2(1, 1);
        def.race = new RaceProperties();
        return def;
    }

    private static T Blank<T>() => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
}
