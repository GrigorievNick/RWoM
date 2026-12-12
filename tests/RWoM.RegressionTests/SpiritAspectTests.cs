using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using TorannMagic.ClassProgression;
using Verse;

namespace RWoM.RegressionTests;

internal static class SpiritAspectTests
{
    public static IEnumerable<TestCase> Cases()
    {
        yield return new("SpiritAspect.LegacyDefaultConversionAndCapacity", LegacyDefaultConversionAndCapacity);
        yield return new("SpiritAspect.OriginWeightedRollAndAvoidDuplicates", OriginWeightedRollAndAvoidDuplicates);
        yield return new("SpiritAspect.ReconcileHediffAndVisualPalettes", ReconcileHediffAndVisualPalettes);
        yield return new("SpiritAspect.AuraTexturesAre32BitRgbaOnly", AuraTexturesAre32BitRgbaOnly);
    }

    private static void EnsureAspectHediffDefs()
    {
        foreach (SpiritAspect aspect in System.Enum.GetValues(typeof(SpiritAspect)))
        {
            string name = SpiritAspectSystem.HediffDefName(aspect);
            if (DefDatabase<HediffDef>.GetNamedSilentFail(name) == null)
            {
                DefDatabase<HediffDef>.Add(new HediffDef
                {
                    defName = name,
                    label = name,
                    hediffClass = typeof(HediffWithComps),
                    initialSeverity = 1f,
                    maxSeverity = 1f
                });
            }
        }
    }

    private static void LegacyDefaultConversionAndCapacity(RuntimeFixture f)
    {
        GrimoireProgressionTests.LoadBaseDefinitions(f);
        EnsureAspectHediffDefs();
        bool prev = ClassProgressionFeature.Enabled;
        ClassProgressionFeature.Enabled = true;
        try
        {
            var p = GrimoireProgressionTests.PawnWithComps(true, false);
            typeof(RaceProperties).GetField("fleshType", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(p.pawn.def.race, new FleshTypeDef { defName = "Normal", isOrganic = true });
            p.pawn.def.race.baseHealthScale = 1f;
            p.pawn.def.race.lifeStageAges = [new LifeStageAge { def = new LifeStageDef { defName = "Adult", healthScaleFactor = 1f }, minAge = 0f }];
            p.pawn.ageTracker = new Pawn_AgeTracker(p.pawn);
            p.pawn.def.race.body = new BodyDef { corePart = new BodyPartRecord { def = new BodyPartDef { defName = "SpiritAspectBody", hitPoints = 40 } } };
            var prog = new CompClassProgression { parent = p.pawn };
            p.pawn.AllComps.Add(prog);
            var begin = typeof(CompClassProgression).GetMethod("BeginSpiritRebirth", BindingFlags.Instance | BindingFlags.NonPublic)!;
            Check.Equal(true, (bool)begin.Invoke(prog, null)!, "BeginSpiritRebirth succeeds");

            // Default aspect for existing/converted spirits must be neutral LucidEcho
            Check.Equal(SpiritAspect.LucidEcho, prog.SpiritRebirth.Aspect, "default aspect is neutral LucidEcho");
            Check.Equal(15f, SpiritAspectSystem.BonusSpiritCapacity(p.pawn), "LucidEcho grants +15 spirit energy capacity");

            // Changing to another aspect removes the +15 LucidEcho capacity bonus
            prog.SpiritRebirth.Aspect = SpiritAspect.Dreamer;
            Check.Equal(0f, SpiritAspectSystem.BonusSpiritCapacity(p.pawn), "Dreamer has no LucidEcho capacity bonus");
        }
        finally
        {
            ClassProgressionFeature.Enabled = prev;
        }
    }

    private static void OriginWeightedRollAndAvoidDuplicates(RuntimeFixture f)
    {
        // Starting trio with avoid set should yield 3 distinct aspects
        var seen = new HashSet<SpiritAspect>();
        for (int i = 0; i < 3; i++)
        {
            var rolled = SpiritAspectSystem.RollForOrigin(fromNecromancerRitual: false, avoid: seen);
            Check.Equal(true, seen.Add(rolled), "avoid set prevents duplicate starting aspect #" + i);
        }

        // Necromancer ritual must be biased toward RestlessWraith compared to scenario rolls
        int necroWraiths = 0;
        int scenarioWraiths = 0;
        for (int i = 0; i < 400; i++)
        {
            if (SpiritAspectSystem.RollForOrigin(true) == SpiritAspect.RestlessWraith) necroWraiths++;
            if (SpiritAspectSystem.RollForOrigin(false) == SpiritAspect.RestlessWraith) scenarioWraiths++;
        }
        Check.Equal(true, necroWraiths > scenarioWraiths, $"necromancer ritual yields more RestlessWraith ({necroWraiths}) than scenario ({scenarioWraiths})");
    }

    private static void ReconcileHediffAndVisualPalettes(RuntimeFixture f)
    {
        CorpseChildBugFixesTests.WithHealthBoundary(() =>
        {
            using var caps = (System.IDisposable)System.Activator.CreateInstance(typeof(SpiritNativeResurrectionTests).GetNestedType("CapacityDefinitions", BindingFlags.NonPublic)!, true)!;
            GrimoireProgressionTests.LoadBaseDefinitions(f);
            EnsureAspectHediffDefs();
            var prevGame = Current.Game;
            if (Current.Game == null)
                Current.Game = (Game)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Game));
            var uidField = typeof(Game).GetField("uniqueIDsManager", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
            var tickField = typeof(Game).GetField("tickManager", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
            var prevUid = uidField.GetValue(Current.Game);
            var prevTick = tickField.GetValue(Current.Game);
            if (prevUid == null) uidField.SetValue(Current.Game, new UniqueIDsManager());
            if (prevTick == null) tickField.SetValue(Current.Game, new TickManager());
            bool prev = ClassProgressionFeature.Enabled;
            ClassProgressionFeature.Enabled = true;
            try
            {
                var p = GrimoireProgressionTests.PawnWithComps(true, false);
                typeof(RaceProperties).GetField("fleshType", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(p.pawn.def.race, new FleshTypeDef { defName = "Normal", isOrganic = true });
                p.pawn.def.race.baseHealthScale = 1f;
                p.pawn.def.race.lifeStageAges = [new LifeStageAge { def = new LifeStageDef { defName = "Adult", healthScaleFactor = 1f }, minAge = 0f }];
                p.pawn.ageTracker = new Pawn_AgeTracker(p.pawn);
                p.pawn.def.race.body = new BodyDef { corePart = new BodyPartRecord { def = new BodyPartDef { defName = "SpiritAspectBody", hitPoints = 40 } } };
                var prog = new CompClassProgression { parent = p.pawn };
                p.pawn.AllComps.Add(prog);
                var begin = typeof(CompClassProgression).GetMethod("BeginSpiritRebirth", BindingFlags.Instance | BindingFlags.NonPublic)!;
                begin.Invoke(prog, null);

                prog.SpiritRebirth.Aspect = SpiritAspect.Guardian;
                Check.Equal(true, SpiritAspectSystem.ReconcileAspectHediff(p.pawn), "adds Guardian aspect hediff");
                Check.Equal(true, p.pawn.health.hediffSet.hediffs.Any(h => h.def.defName == "TM_SpiritAspect_Guardian"), "Guardian hediff present");

                prog.SpiritRebirth.Aspect = SpiritAspect.RestlessWraith;
                Check.Equal(true, SpiritAspectSystem.ReconcileAspectHediff(p.pawn), "switches hediff when aspect changes");
                Check.Equal(false, p.pawn.health.hediffSet.hediffs.Any(h => h.def.defName == "TM_SpiritAspect_Guardian"), "old Guardian hediff removed");
                Check.Equal(true, p.pawn.health.hediffSet.hediffs.Any(h => h.def.defName == "TM_SpiritAspect_RestlessWraith"), "Wraith hediff present");

                // All 5 aspects must have translucent body & trail colors
                foreach (SpiritAspect a in System.Enum.GetValues(typeof(SpiritAspect)))
                {
                    var bc = SpiritEtherealVisuals.BodyColor(a);
                    var tc = SpiritEtherealVisuals.TrailColor(a);
                    Check.Equal(true, bc.a > 0.3f && bc.a < 0.6f, $"{a} body alpha translucent ({bc.a})");
                    Check.Equal(true, tc.a > 0.15f && tc.a < 0.5f, $"{a} trail alpha subtle ({tc.a})");
                }
            }
            finally
            {
                ClassProgressionFeature.Enabled = prev;
                if (Current.Game != null)
                {
                    uidField.SetValue(Current.Game, prevUid);
                    tickField.SetValue(Current.Game, prevTick);
                }
                Current.Game = prevGame;
            }
        });
    }

    private static void AuraTexturesAre32BitRgbaOnly(RuntimeFixture f)
    {
        string spiritTexDir = System.IO.Path.Combine(f.Repository, "v1.7", "Textures", "Things", "Pawn", "Spirit");
        Check.Equal(true, System.IO.Directory.Exists(spiritTexDir), "Spirit texture directory exists");
        var pngs = System.IO.Directory.GetFiles(spiritTexDir, "*.png");
        Check.Equal(true, pngs.Length >= 1, "At least TM_SpiritAura_Swirl.png exists");
        foreach (string png in pngs)
        {
            byte[] header = new byte[29];
            using (var fs = System.IO.File.OpenRead(png))
            {
                int read = fs.Read(header, 0, header.Length);
                Check.Equal(29, read, "PNG IHDR header readable for " + System.IO.Path.GetFileName(png));
            }
            // PNG IHDR: byte 24 = bit depth (8), byte 25 = color type (6 = Truecolor with alpha RGBA)
            Check.Equal((byte)8, header[24], "PNG 8-bit depth for " + System.IO.Path.GetFileName(png));
            Check.Equal((byte)6, header[25], "PNG RGBA colorType=6 (never 24bpp RGB=2) for " + System.IO.Path.GetFileName(png));
        }
        foreach (string suffix in new[] { "_north.png", "_east.png", "_south.png", "_west.png" })
        {
            string directional = System.IO.Path.Combine(spiritTexDir, "TM_SpiritAura_Swirl" + suffix);
            Check.Equal(false, System.IO.File.Exists(directional), "No stale directional aura copy: " + suffix);
        }
    }
}
