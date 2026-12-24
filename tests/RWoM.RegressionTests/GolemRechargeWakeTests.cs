using System.Reflection;
using System.Runtime.CompilerServices;
using RimWorld;
using TorannMagic;
using TorannMagic.Golems;
using TorannMagic.Golems.Extended;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace RWoM.RegressionTests;

// "Rest when idle": a golem that leaves its drafted golemancer to recharge is not woken by the same draft at once
internal static class GolemRechargeWakeTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("GolemRechargeWake.StaysAsleepUntilRecharged", StaysAsleep);
        yield return new("GolemRechargeWake.OtherLowGolemsStillAnswer", OthersAnswer);
        yield return new("GolemRechargeWake.RestLevelLimits", RestLevelLimits);
    }

    private static void StaysAsleep(RuntimeFixture fixture)
    {
        using var world = new World();
        world.Master.drafter.SetDrafted(true);
        world.GoRecharge(.2f);
        Check.Equal(false, world.WakesAt(.2f), "the draft does not wake it at 20%");
        Check.Equal(false, world.WakesAt(.39f), "nor below its rest level plus 10%");
        Check.Equal(true, world.WakesAt(.41f), "it answers again after that");
        Check.Equal(true, world.WakesAt(.2f), "recharging is over");
    }

    private static void OthersAnswer(RuntimeFixture fixture)
    {
        using var world = new World();
        world.GoRecharge(.2f); // while the golemancer was not drafted
        world.Master.drafter.SetDrafted(true);
        Check.Equal(true, world.WakesAt(.2f), "a new draft wakes a golem below its rest level");
        Check.Equal(false, world.WakesAt(.05f), "the minimum to activate still counts");
    }

    private static void RestLevelLimits(RuntimeFixture fixture)
    {
        using var world = new World();
        world.Comp.energyPctShouldRest = .95f;
        world.Master.drafter.SetDrafted(true);
        world.GoRecharge(.5f);
        Check.Equal(false, world.WakesAt(.9f), "still recharging");
        Check.Equal(true, world.WakesAt(.9999f), "a golem that is almost full answers");

        world.Comp.energyPctShouldRest = 1f;
        world.GoRecharge(.9f);
        Check.Equal(false, world.WakesAt(1f), "a golem that always wants to rest is not called back and forth");

        using var never = new World();
        never.Comp.energyPctShouldRest = 0f;
        never.Master.drafter.SetDrafted(true);
        Check.Equal(true, never.WakesAt(.11f), "rest level 0: only the minimum to activate counts");
    }

    private sealed class RechargeGiver : JobGiver_GolemGetEnergy
    {
        public Job Give(Pawn pawn) => TryGiveJob(pawn);
    }

    private static void SetDrafted(this Pawn_DraftController drafter, bool value) => FleshStatTests.Set(drafter, "draftedInt", value);

    private sealed class World : IDisposable
    {
        public readonly Pawn Master;
        public readonly CompGolem Comp;
        private readonly TMPawnGolem golem;
        private readonly Building_TMGolemBase station = new();
        private readonly CompGolemEnergyHandler energy;
        private readonly Need_GolemEnergy need;
        private readonly GolemStandbyState state;
        private readonly Map map = Blank<Map>();
        private readonly Game oldGame = Current.Game;
        private readonly NeedDef oldNeed;
        private static readonly FieldInfo MainThread = typeof(UnityData).GetField("mainThreadId", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!;
        private readonly object? oldThread = MainThread.GetValue(null);

        public World()
        {
            MainThread.SetValue(null, Environment.CurrentManagedThreadId); // the map's pawn lists check it
            var game = Blank<Game>();
            FleshStatTests.Set(game, "tickManager", new TickManager());
            FleshStatTests.Set(game, "maps", new List<Map> { map });
            FleshStatTests.Set(game, "currentMapIndex", (sbyte)-1);
            state = new GolemStandbyState(game);
            FleshStatTests.Set(game, "components", new List<GameComponent> { state });
            Current.Game = game;
            var player = new Faction { def = new FactionDef { isPlayer = true } };
            var factions = Blank<FactionManager>();
            FleshStatTests.Set(factions, "allFactions", new List<Faction> { player });
            FleshStatTests.Set(factions, "ofPlayer", player);
            var planet = Blank<RimWorld.Planet.World>();
            planet.factionManager = factions;
            FleshStatTests.Set(game, "worldInt", planet);
            map.info = new MapInfo { Size = new IntVec3(24, 1, 24) };
            map.cellIndices = new CellIndices(map);
            map.thingGrid = new ThingGrid(map);
            map.listerBuildings = new ListerBuildings();
            map.mapPawns = new MapPawns(map);
            map.lordManager = Blank<LordManager>();
            map.lordManager.lords = [];

            Master = new Pawn { def = Race() };
            Master.health = new Pawn_HealthTracker(Master);
            Master.drafter = new Pawn_DraftController(Master);
            Spawn(Master, 2);

            oldNeed = TorannMagicDefOf.TM_GolemEnergy;
            var needDef = new NeedDef { defName = "TM_GolemEnergy", needClass = typeof(Need_GolemEnergy) };
            TorannMagicDefOf.TM_GolemEnergy = needDef;
            golem = new TMPawnGolem { def = Race(), thingIDNumber = 7 };
            golem.def.defName = "RechargeGolem";
            golem.health = new Pawn_HealthTracker(golem);
            golem.needs = new Pawn_NeedsTracker(golem);
            need = Blank<Need_GolemEnergy>();
            need.def = needDef;
            need.maxEnergy = 100f;
            golem.needs.AllNeeds.Add(need);
            Comp = new CompGolem { parent = golem, Golem = new TM_Golem { golemDef = Blank<TorannMagic.TMDefs.TM_GolemDef>(), minimumEnergyPctToActivate = .1f } };
            Comp.pawnMaster = Master;
            Comp.followsMaster = Comp.followsMasterDrafted = true;
            Comp.energyPctShouldRest = .3f;
            FleshStatTests.Set(golem, "comps", new List<ThingComp> { Comp });
            FleshStatTests.Set(golem, "cachedCompGolem", Comp);
            state.Set(golem, true, Comp);

            station.def = Blank<ThingDef>();
            var flickable = new CompFlickable { parent = station };
            FleshStatTests.Set(flickable, "switchOnInt", true);
            FleshStatTests.Set(station, "cachedFlickable", flickable);
            energy = new CompGolemEnergyHandler { parent = station, props = new CompProperties_GolemEnergyHandler { storedEnergyMax = 100f } };
            FleshStatTests.Set(station, "cachedEnergy", energy);
            FleshStatTests.Set(station, "comps", new List<ThingComp> { flickable, energy });
            FleshStatTests.Set(station.GetDirectlyHeldThings(), "innerList", new List<Thing> { golem });
            Spawn(station, 5);
            map.listerBuildings.allBuildingsColonist.Add(station);
        }

        private static ThingDef Race()
        {
            var def = Blank<ThingDef>();
            def.race = new RaceProperties();
            return def;
        }

        private static void Spawn(Thing thing, int x)
        {
            FleshStatTests.Set(thing, "positionInt", new IntVec3(x, 0, 5));
            FleshStatTests.Set(thing, "mapIndexOrState", (sbyte)0);
        }

        // The awake golem's AI sends it to sleep
        public void GoRecharge(float level)
        {
            Spawn(golem, 5);
            FleshStatTests.Set(need, "curLevelInt", level * 100f);
            new RechargeGiver().Give(golem);
            Check.Equal(true, Comp.shouldDespawn, "the golem goes to recharge");
            FleshStatTests.Set(golem, "mapIndexOrState", (sbyte)-1);
        }

        public bool WakesAt(float level)
        {
            FleshStatTests.Set(energy, "storedEnergy", level * 100f);
            station.activating = false;
            typeof(GolemStandbyState).GetMethod("CheckMap", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(state, [map]);
            return station.activating;
        }

        public void Dispose()
        {
            MainThread.SetValue(null, oldThread);
            Current.Game = oldGame;
            TorannMagicDefOf.TM_GolemEnergy = oldNeed;
        }
    }

    private static T Blank<T>() => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
}
