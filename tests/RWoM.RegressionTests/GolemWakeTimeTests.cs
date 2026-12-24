using System.Reflection;
using System.Runtime.CompilerServices;
using RimWorld;
using TorannMagic;
using TorannMagic.Golems;
using Verse;

namespace RWoM.RegressionTests;

// The game calls TickInterval(delta) every 1 to 15 ticks, depending on the camera
internal static class GolemWakeTimeTests
{
    private const int ActivationTicks = 450;

    public static IEnumerable<TestCase> Cases()
    {
        yield return new("GolemWakeTime.ActivationTakesTheSameTicks", SameActivation);
        yield return new("GolemWakeTime.PauseTakesTheSameTicks", SamePause);
        yield return new("GolemWakeTime.OrderBetweenCallsIsNotEarly", NotEarly);
        yield return new("GolemWakeTime.ImpossibleActivationStops", StopsWhenImpossible);
        yield return new("GolemWakeTime.PeriodsAreNotSkipped", PeriodsNotSkipped);
        yield return new("GolemWakeTime.SavedActivationContinues", SavedActivation);
        yield return new("GolemWakeTime.SalvoHasTheSameShots", SameSalvo);
    }

    private static void SameActivation(RuntimeFixture fixture)
    {
        // chance of the extra step: always, never
        foreach (var (extra, expected) in new[] { (0f, 225), (-1f, 450) })
        {
            foreach (int delta in new[] { 1, 6, 15 })
            {
                using var world = new Station(extra);
                world.Building.activating = true;
                world.Run(1); // the call after the order
                int ticks = 1 + world.RunUntilAwake(delta);
                Check.Equal(true, ticks >= expected && ticks < expected + delta, $"{ticks} ticks at delta {delta}, expected {expected}");
            }
        }
    }

    private static void SamePause(RuntimeFixture fixture)
    {
        foreach (int delta in new[] { 1, 7, 15 })
        {
            using var world = new Station(-1f);
            world.Building.pauseFor = 300;
            world.Building.activating = true;
            world.Run(delta);
            int ticks = delta + world.RunUntilAwake(delta);
            // the 300th tick already counts
            int expected = 299 + ActivationTicks;
            Check.Equal(true, ticks >= expected && ticks < expected + delta, $"{ticks} ticks at delta {delta}, expected {expected}");
            Check.Equal(0, world.Building.pauseFor, "the pause is over");
        }
    }

    private static void NotEarly(RuntimeFixture fixture)
    {
        using var world = new Station(-1f);
        world.Run(15);
        world.Building.activating = true; // ordered just before the next call
        world.Run(15);
        Check.Equal(1, world.Age, "ticks before the order do not count");
        world.Run(15);
        Check.Equal(16, world.Age, "later ticks all count");
    }

    private static void StopsWhenImpossible(RuntimeFixture fixture)
    {
        using var world = new Station(0f);
        world.Building.activating = true;
        world.Run(15);
        world.Run(15);
        world.Block();
        // the check runs every 5% of the activation
        world.Run(15);
        world.Run(15);
        Check.Equal(false, world.Building.activating, "an activation that is no longer possible stops");
        Check.Equal(0, world.Age, "nothing is left over for the next activation");
        Check.Equal(0, world.Building.Woken, "the golem stays asleep");
    }

    private static void PeriodsNotSkipped(RuntimeFixture fixture)
    {
        foreach (int delta in new[] { 1, 4, 7, 15 })
        {
            using var world = new Station(0f);
            int passed = 0, ticks = 0;
            while (ticks < 41 * 4 * 7 * 15)
            {
                world.Run(delta);
                ticks += delta;
                passed += world.Building.PeriodsPassed(4);
            }
            Check.Equal(ticks / 4, passed, $"every period counts once at delta {delta}");
        }
    }

    private static void SavedActivation(RuntimeFixture fixture)
    {
        using var world = new Station(-1f);
        FleshStatTests.Set(world.Building, "activationAge", 400);
        world.Building.activating = true;
        world.Run(15); // first call after a load
        int ticks = 15 + world.RunUntilAwake(15);
        Check.Equal(true, ticks >= 50 && ticks <= 75, $"{ticks} ticks for the last 50");
    }

    private static void SameSalvo(RuntimeFixture fixture)
    {
        foreach (int delta in new[] { 1, 7, 15 })
        {
            for (int offset = 0; offset < 4; offset++)
            {
                using var world = new Station(0f);
                world.Run(20 + offset);
                var cannon = new CountingCannon { ticksBetweenBursts = 4, effectDuration = 48 };
                cannon.startTick = Find.TickManager.TicksGame + delta; // the workstation starts it during its next call
                FleshStatTests.Set(world.Building, "activeEffects", new List<GolemWorkstationEffect> { cannon });
                world.Run(delta);
                Check.Equal(1, cannon.Shots, $"the first shot comes at the start, delta {delta}, offset {offset}");
                for (int ticks = 0; ticks < 90; ticks += delta) world.Run(delta);
                Check.Equal(12, cannon.Shots, $"shots per salvo at delta {delta}, offset {offset}");
            }
        }
    }

    private sealed class CountingCannon : GolemWorkstationEffect_LaunchThing
    {
        public int Shots;
        protected override void Shoot(Building_TMGolemBase golem_building) => Shots++;
    }

    private sealed class TestStation : Building_TMGolemBase
    {
        public int Woken;

        public override TMPawnSummoned SpawnGolem()
        {
            Woken++;
            return null!;
        }

        public void Interval(int delta) => TickInterval(delta);
    }

    private sealed class Station : IDisposable
    {
        public readonly TestStation Building = new();
        private readonly Game oldGame = Current.Game;
        private readonly TorannMagic.ModOptions.Settings oldSettings = TorannMagic.ModOptions.Settings.Instance;
        private readonly Map map = Blank<Map>();

        public Station(float extraChance)
        {
            var game = Blank<Game>();
            FleshStatTests.Set(game, "tickManager", new TickManager());
            FleshStatTests.Set(game, "maps", new List<Map> { map });
            FleshStatTests.Set(game, "currentMapIndex", (sbyte)-1);
            Current.Game = game;
            map.info = new MapInfo { Size = new IntVec3(24, 1, 24) };
            map.cellIndices = new CellIndices(map);
            map.thingGrid = new ThingGrid(map);
            TorannMagic.ModOptions.Settings.Instance = new TorannMagic.ModOptions.Settings { golemScreenShake = false };

            var definition = Blank<TorannMagic.TMDefs.TM_GolemDef>();
            // ProcessingModifier is 1 plus this
            var upgrade = Blank<TM_GolemUpgrade>();
            upgrade.currentLevel = 1;
            upgrade.golemUpgradeDef = Blank<TorannMagic.TMDefs.TM_GolemUpgradeDef>();
            upgrade.golemUpgradeDef.abilityModifiers = new() { processingModifier = extraChance };
            var golem = new TMPawnGolem { def = Blank<ThingDef>() };
            var comp = new CompGolem { parent = golem, Golem = new TM_Golem { golemDef = definition, activationTicks = ActivationTicks } };
            comp.Golem.upgrades = [upgrade];
            FleshStatTests.Set(golem, "comps", new List<ThingComp> { comp });
            FleshStatTests.Set(golem, "cachedCompGolem", comp);

            var def = Blank<ThingDef>();
            def.size = new IntVec2(1, 1);
            Building.def = def;
            var flickable = new CompFlickable { parent = Building };
            FleshStatTests.Set(flickable, "switchOnInt", true);
            FleshStatTests.Set(Building, "cachedFlickable", flickable);
            FleshStatTests.Set(Building, "comps", new List<ThingComp> { flickable });
            FleshStatTests.Set(Building, "initialized", true);
            FleshStatTests.Set(Building, "nextEvaluationTick", int.MaxValue);
            FleshStatTests.Set(Building, "positionInt", new IntVec3(5, 0, 5));
            FleshStatTests.Set(Building, "mapIndexOrState", (sbyte)0);
            FleshStatTests.Set(Building.GetDirectlyHeldThings(), "innerList", new List<Thing> { golem });
        }

        public int Age => (int)typeof(Building_TMGolemBase).GetField("activationAge", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(Building)!;

        public void Run(int delta)
        {
            Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + delta);
            Building.Interval(delta);
        }

        public int RunUntilAwake(int delta)
        {
            int ticks = 0;
            while (Building.Woken == 0 && ticks < 5000)
            {
                Run(delta);
                ticks += delta;
            }
            return ticks;
        }

        // An unfinished upgrade on the same cell
        public void Block()
        {
            var unfinished = new UnfinishedNoProductThing { def = Blank<ThingDef>() };
            unfinished.def.size = new IntVec2(1, 1);
            FleshStatTests.Set(unfinished, "positionInt", new IntVec3(5, 0, 5));
            FleshStatTests.Set(unfinished, "mapIndexOrState", (sbyte)0);
            map.thingGrid.Register(unfinished);
        }

        public void Dispose()
        {
            Current.Game = oldGame;
            TorannMagic.ModOptions.Settings.Instance = oldSettings;
        }
    }

    private static T Blank<T>() => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
}
